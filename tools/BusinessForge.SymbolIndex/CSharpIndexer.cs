using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.SourceAnalysis;

namespace BusinessForge.SymbolIndex;

public sealed partial class CSharpIndexer : ICSharpSourceIndexer
{
    private readonly string _repositoryRoot;

    public CSharpIndexer(string repositoryRoot)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot))
            throw new ArgumentException("Repository root is required.", nameof(repositoryRoot));
        _repositoryRoot = Path.GetFullPath(repositoryRoot);
    }

    public async Task<ContractResult<CSharpSymbolIndex>> IndexAsync(
        SourceIndexRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.Project.ProjectId))
        {
            return new ContractResult<CSharpSymbolIndex>(
                ContractStatus.Forbidden, null, [new("FORBIDDEN", "Invalid workspace project scope.")]);
        }

        var buildPath = ResolveSafePath(request.RelativeBuildDefinition);
        if (buildPath is null || !File.Exists(buildPath))
        {
            return new ContractResult<CSharpSymbolIndex>(
                ContractStatus.NotFound, null,
                [new("BUILD_DEFINITION_NOT_FOUND", "Solution or project file was not found.", request.RelativeBuildDefinition)]);
        }

        var diagnostics = new List<ContractDiagnostic>();
        var projectFiles = CollectProjects(buildPath, diagnostics);
        var sourceFiles = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var partial = diagnostics.Count > 0;

        foreach (var projectFile in projectFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(projectFile))
            {
                partial = true;
                diagnostics.Add(new("MISSING_PROJECT", "Referenced project file is missing.", ToRelative(projectFile)));
                continue;
            }
            var projectDir = Path.GetDirectoryName(projectFile)!;
            foreach (var cs in Directory.EnumerateFiles(projectDir, "*.cs", SearchOption.AllDirectories))
            {
                var rel = ToRelative(cs);
                if (rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase) || rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase))
                    continue;
                sourceFiles[rel] = cs;
            }
        }

        var symbols = new List<CodeSymbol>();
        var bindings = new List<FeatureSymbolBinding>();
        var rawCalls = new List<(string CallerId, string MethodName, SourceLocation At)>();
        var parsedMethodsByName = new Dictionary<string, List<CodeSymbol>>(StringComparer.Ordinal);

        foreach (var (relativePath, fullPath) in sourceFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var content = await File.ReadAllTextAsync(fullPath, Encoding.UTF8, cancellationToken);
            var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
            var ownership = ClassifyOwnership(relativePath, content);
            IndexFile(request, relativePath, content, sha, ownership, symbols, bindings, rawCalls, parsedMethodsByName);
        }

        var edges = ResolveCalls(rawCalls, parsedMethodsByName, diagnostics, ref partial);
        var result = new CSharpSymbolIndex(
            "1.0", request.Revision, "BusinessForge.SymbolIndex/net10.0", partial,
            symbols.OrderBy(s => s.Id, StringComparer.Ordinal).ToList(),
            edges.OrderBy(e => e.FromId, StringComparer.Ordinal).ThenBy(e => e.ToId, StringComparer.Ordinal).ToList(),
            bindings.OrderBy(b => b.StableFeatureId, StringComparer.Ordinal).ThenBy(b => b.SymbolId, StringComparer.Ordinal).ToList(),
            diagnostics);

        return new ContractResult<CSharpSymbolIndex>(ContractStatus.Success, result, diagnostics);
    }

    public static FeatureSymbolBinding? MapFeature(CodeSymbol symbol, SourceOwnership ownership, string? stableFeatureId, string? operationId = null)
    {
        if (string.IsNullOrWhiteSpace(stableFeatureId)) return null;
        var metadataPath = ownership == SourceOwnership.Generated ? $"generated:{symbol.CanonicalSignature}" : $"custom:{symbol.CanonicalSignature}";
        return new FeatureSymbolBinding(symbol.Id, stableFeatureId.Trim(), operationId, metadataPath);
    }

    private string? ResolveSafePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath)) return null;
        var full = Path.GetFullPath(Path.Combine(_repositoryRoot, relativePath));
        var rootWithSep = _repositoryRoot.EndsWith(Path.DirectorySeparatorChar) ? _repositoryRoot : _repositoryRoot + Path.DirectorySeparatorChar;
        return full.StartsWith(rootWithSep, StringComparison.Ordinal) ? full : null;
    }

    private string ToRelative(string fullPath) =>
        Path.GetRelativePath(_repositoryRoot, fullPath).Replace(Path.DirectorySeparatorChar, '/');

    private IReadOnlyList<string> CollectProjects(string buildPath, List<ContractDiagnostic> diagnostics)
    {
        var ext = Path.GetExtension(buildPath).ToLowerInvariant();
        if (ext == ".csproj") return [buildPath];
        var baseDir = Path.GetDirectoryName(buildPath)!;
        var projects = new List<string>();
        if (ext == ".slnx")
        {
            var doc = XDocument.Load(buildPath);
            foreach (var elem in doc.Descendants("Project"))
            {
                var rel = elem.Attribute("Path")?.Value;
                if (!string.IsNullOrWhiteSpace(rel))
                    projects.Add(Path.GetFullPath(Path.Combine(baseDir, rel)));
            }
            return projects;
        }
        var text = File.ReadAllText(buildPath, Encoding.UTF8);
        foreach (Match match in SlnProjectRegex().Matches(text))
        {
            var rel = match.Groups["path"].Value.Replace('\\', '/');
            if (rel.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                projects.Add(Path.GetFullPath(Path.Combine(baseDir, rel)));
        }
        if (projects.Count == 0)
            diagnostics.Add(new("EMPTY_SOLUTION", "No projects discovered in solution.", ToRelative(buildPath)));
        return projects;
    }

    private static SourceOwnership ClassifyOwnership(string relativePath, string content)
    {
        if (relativePath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || relativePath.Contains("/Generated/", StringComparison.OrdinalIgnoreCase)
            || content.Contains("<auto-generated", StringComparison.OrdinalIgnoreCase)
            || content.Contains("[GeneratedCode", StringComparison.Ordinal))
        {
            return SourceOwnership.Generated;
        }
        return SourceOwnership.CustomOwned;
    }

    private static void IndexFile(
        SourceIndexRequest request, string relativePath, string content, string sha, SourceOwnership ownership,
        List<CodeSymbol> symbols, List<FeatureSymbolBinding> bindings,
        List<(string CallerId, string MethodName, SourceLocation At)> rawCalls,
        Dictionary<string, List<CodeSymbol>> parsedMethodsByName)
    {
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var ns = NamespaceRegex().Match(content) is { Success: true } nsMatch ? nsMatch.Groups["ns"].Value : "Global";
        var currentType = Path.GetFileNameWithoutExtension(relativePath);
        string? pendingFeatureId = null;
        string? currentMethodId = null;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var lineNo = i + 1;

            if (FeatureAttrRegex().Match(line) is { Success: true } fMatch)
                pendingFeatureId = fMatch.Groups["id"].Value;

            if (TypeDeclRegex().Match(line) is { Success: true } tMatch)
            {
                currentType = tMatch.Groups["name"].Value;
                var fqType = $"{ns}.{currentType}";
                var typeLoc = new SourceLocation(request.Revision, sha, new SourceRange(relativePath, lineNo, 1, lineNo, Math.Max(2, line.Length + 1)), ownership);
                var typeSym = new CodeSymbol(
                    $"{request.Project.ProjectId}::{fqType}", request.Project.ProjectId,
                    SymbolKind.Type, fqType, relativePath, currentType, [typeLoc]);
                symbols.Add(typeSym);
                if (pendingFeatureId is not null)
                {
                    if (MapFeature(typeSym, ownership, pendingFeatureId) is { } binding) bindings.Add(binding);
                    pendingFeatureId = null;
                }
                continue;
            }

            if (MethodDeclRegex().Match(line) is { Success: true } mMatch)
            {
                var methodName = mMatch.Groups["name"].Value;
                var normalizedParams = NormalizeParams(mMatch.Groups["params"].Value);
                var signature = $"{ns}.{currentType}.{methodName}({normalizedParams})";
                var methodId = $"{request.Project.ProjectId}::{signature}";
                var loc = new SourceLocation(request.Revision, sha, new SourceRange(relativePath, lineNo, 1, lineNo, Math.Max(2, line.Length + 1)), ownership);
                var sym = new CodeSymbol(methodId, request.Project.ProjectId, SymbolKind.Method, signature, relativePath, methodName, [loc]);
                symbols.Add(sym);
                if (!parsedMethodsByName.TryGetValue(methodName, out var list))
                {
                    list = [];
                    parsedMethodsByName[methodName] = list;
                }
                list.Add(sym);
                currentMethodId = methodId;
                if (pendingFeatureId is not null)
                {
                    if (MapFeature(sym, ownership, pendingFeatureId) is { } binding) bindings.Add(binding);
                    pendingFeatureId = null;
                }
                continue;
            }

            if (currentMethodId is not null)
            {
                foreach (Match callMatch in CallRegex().Matches(line))
                {
                    var calleeName = callMatch.Groups["callee"].Value;
                    if (calleeName is "if" or "for" or "foreach" or "while" or "switch" or "return" or "nameof" or "typeof") continue;
                    var col = callMatch.Index + 1;
                    var loc = new SourceLocation(request.Revision, sha, new SourceRange(relativePath, lineNo, col, lineNo, col + calleeName.Length), ownership);
                    rawCalls.Add((currentMethodId, calleeName, loc));
                }
            }
        }
    }

    private static string NormalizeParams(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var types = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            var tokens = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            types.Add(tokens.Length >= 2 ? string.Join(' ', tokens[..^1]) : tokens[0]);
        }
        return string.Join(", ", types);
    }

    private static List<SymbolEdge> ResolveCalls(
        List<(string CallerId, string MethodName, SourceLocation At)> rawCalls,
        Dictionary<string, List<CodeSymbol>> parsedMethodsByName,
        List<ContractDiagnostic> diagnostics,
        ref bool partial)
    {
        var edges = new List<SymbolEdge>();
        foreach (var (callerId, methodName, at) in rawCalls)
        {
            if (!parsedMethodsByName.TryGetValue(methodName, out var candidates))
            {
                partial = true;
                diagnostics.Add(new("UNRESOLVED_CALL", $"Unresolved symbol '{methodName}'.", at.Range.Path));
                edges.Add(new SymbolEdge(callerId, null, CodeRelation.Calls, at, SymbolResolution.Unresolved));
                continue;
            }
            if (candidates.Count == 1)
            {
                edges.Add(new SymbolEdge(callerId, candidates[0].Id, CodeRelation.Calls, at, SymbolResolution.Resolved));
                continue;
            }
            edges.Add(new SymbolEdge(callerId, candidates[0].Id, CodeRelation.Calls, at, SymbolResolution.Ambiguous));
        }
        return edges;
    }

    [GeneratedRegex(@"Project\([^)]+\)\s*=\s*""[^""]+"",\s*""(?<path>[^""]+)""")]
    private static partial Regex SlnProjectRegex();

    [GeneratedRegex(@"^\s*namespace\s+(?<ns>[A-Za-z0-9_.]+)", RegexOptions.Multiline)]
    private static partial Regex NamespaceRegex();

    [GeneratedRegex(@"\[BusinessFeature\(\s*""(?<id>[^""]+)""\s*\)\]")]
    private static partial Regex FeatureAttrRegex();

    [GeneratedRegex(@"^\s*(?:public|internal|private|protected)?\s*(?:sealed|abstract|static|partial)?\s*(?:class|record|struct|interface)\s+(?<name>[A-Za-z0-9_]+)")]
    private static partial Regex TypeDeclRegex();

    [GeneratedRegex(@"^\s*(?:public|internal|private|protected)\s+(?:static\s+|async\s+|virtual\s+|override\s+|sealed\s+)*(?:[A-Za-z0-9_<>,.?\[\]]+\s+)+(?<name>[A-Za-z0-9_]+)\s*\((?<params>[^)]*)\)")]
    private static partial Regex MethodDeclRegex();

    [GeneratedRegex(@"(?:\.|\b)(?<callee>[A-Za-z_][A-Za-z0-9_]*)\s*\(")]
    private static partial Regex CallRegex();
}
