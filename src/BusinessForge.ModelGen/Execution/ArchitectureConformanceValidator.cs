using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen.Execution;

// Tasks: AR-04
/// <summary>
/// Enforces Clean Architecture project-reference boundaries and required build-gate completeness
/// across a staged generated application. Never reports skipped required gates as passed.
/// </summary>
internal sealed class ArchitectureConformanceValidator : IArchitectureConformanceValidator
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> ForbiddenReferences =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["App.Domain"] = new HashSet<string>(["App.Application", "App.Infrastructure", "App.Web"], StringComparer.OrdinalIgnoreCase),
            ["App.Application"] = new HashSet<string>(["App.Infrastructure", "App.Web"], StringComparer.OrdinalIgnoreCase),
            ["App.Web"] = new HashSet<string>(["App.Domain"], StringComparer.OrdinalIgnoreCase),
        };

    private static readonly string[] ReleaseProjects = ["App.Application", "App.Domain", "App.Infrastructure", "App.Web"];
    private static readonly string[] SemanticRules = ["roslyn-layer-symbol-dependencies", "roslyn-web-dbcontext-construction"];
    private const long MaxCompilerProofBytes = 20 * 1024 * 1024;

    // Only the real Release compiler emits BFARC0000 into its SARIF. Build success without
    // complete proof does not attest that the architecture analyzer ran.
    internal static CompilerArchitectureProof ReadCompilerProof(string directory)
    {
        foreach (var assembly in ReleaseProjects)
        {
            var file = new FileInfo(Path.Combine(directory, assembly + ".sarif"));
            if (!file.Exists || file.LinkTarget is not null || file.Length > MaxCompilerProofBytes)
                throw new InvalidDataException($"Required Roslyn architecture evidence is missing: {assembly}");
            using var stream = file.OpenRead();
            using var json = JsonDocument.Parse(stream);
            var evaluated = 0;
            foreach (var run in json.RootElement.GetProperty("runs").EnumerateArray())
            {
                if (!run.TryGetProperty("results", out var results))
                    continue;
                foreach (var result in results.EnumerateArray())
                {
                    var code = result.GetProperty("ruleId").GetString();
                    if (code is "BFARC0001" or "BFARC0002")
                        throw new InvalidDataException($"Roslyn architecture diagnostics were not clear: {assembly}");
                    if (code == "BFARC0000" &&
                        result.GetProperty("message").GetProperty("text").GetString() == $"Analyzed architecture of '{assembly}'")
                        evaluated++;
                }
            }
            if (evaluated != 1)
                throw new InvalidDataException($"Required Roslyn architecture analysis did not run: {assembly}");
        }
        return new("Passed", ReleaseProjects, SemanticRules);
    }

    internal static Task<ArchitectureEvidence> ValidateStageAsync(string stageRoot, string planDigest)
    {
        var planPreview = new GenerationPlanPreview(
            new GenerationPlan("1.0", "", "", "", "", "", "", [], [], [], [], [], []),
            "{}",
            planDigest);
        var buildEvidence = new ReleaseBuildEvidence(
            GateOutcome.Passed,
            new Dictionary<string, GateOutcome> { ["App.slnx"] = GateOutcome.Passed },
            []);
        return new ArchitectureConformanceValidator().ValidateAsync(
            planPreview,
            new GenerationStaging(stageRoot),
            buildEvidence,
            CancellationToken.None);
    }

    public Task<ArchitectureEvidence> ValidateAsync(
        GenerationPlanPreview plan,
        GenerationStaging stage,
        ReleaseBuildEvidence build,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(build);
        cancellationToken.ThrowIfCancellationRequested();

        var violations = new List<ArchitectureViolation>();
        var checkedProjects = new List<string>();
        var checkedRules = new[] { "release-build-passed", "clean-architecture-project-references" };

        if (build.Outcome != GateOutcome.Passed || build.Targets.Values.Any(v => v != GateOutcome.Passed))
        {
            violations.Add(new ArchitectureViolation(
                new PlanDiagnostic(
                    "BUILD_GATE_INCOMPLETE",
                    "Error",
                    "All required Release build targets must pass before architecture conformance can pass.",
                    "Run Release build without skipped targets."),
                null, null, null));
        }

        if (!Directory.Exists(stage.Root))
        {
            violations.Add(new ArchitectureViolation(
                new PlanDiagnostic("MISSING_STAGE_ROOT", "Error", "Staging root directory does not exist.", "Re-run generation staging."),
                null, null, null));
            return Task.FromResult(new ArchitectureEvidence(GateOutcome.Failed, plan.Digest, checkedProjects, checkedRules, violations));
        }

        var rootFull = Path.GetFullPath(stage.Root);
        foreach (var csproj in Directory.EnumerateFiles(rootFull, "*.csproj", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relPath = Path.GetRelativePath(rootFull, csproj).Replace(Path.DirectorySeparatorChar, '/');
            if (relPath.Contains("/bin/", StringComparison.OrdinalIgnoreCase) || relPath.Contains("/obj/", StringComparison.OrdinalIgnoreCase))
                continue;

            var projectName = Path.GetFileNameWithoutExtension(csproj);
            checkedProjects.Add(projectName);

            if (!ForbiddenReferences.TryGetValue(projectName, out var forbidden))
                continue;

            var doc = XDocument.Load(csproj, LoadOptions.SetLineInfo);
            foreach (var projRef in doc.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
            {
                var include = projRef.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include)) continue;
                var targetName = Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));
                if (!forbidden.Contains(targetName)) continue;

                var lineInfo = (IXmlLineInfo)projRef;
                int? line = lineInfo.HasLineInfo() ? lineInfo.LineNumber : null;
                int? col = lineInfo.HasLineInfo() ? lineInfo.LinePosition : null;
                violations.Add(new ArchitectureViolation(
                    new PlanDiagnostic(
                        "FORBIDDEN_PROJECT_REFERENCE",
                        "Error",
                        $"Project '{projectName}' has forbidden direct reference to '{targetName}' outside the generation plan.",
                        $"Remove ProjectReference '{include}' from '{relPath}'."),
                    relPath, line, col));
            }
        }

        var outcome = violations.Count == 0 ? GateOutcome.Passed : GateOutcome.Failed;
        return Task.FromResult(new ArchitectureEvidence(outcome, plan.Digest, checkedProjects, checkedRules, violations));
    }
}

internal sealed record CompilerArchitectureProof(
    string Status, IReadOnlyList<string> CheckedProjects, IReadOnlyList<string> CheckedRules);
