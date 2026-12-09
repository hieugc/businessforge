using System.Security.Cryptography;
using System.Text;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.SourceAnalysis;
using BusinessForge.ControlApi.GitHub;

namespace BusinessForge.ControlApi.SourceAnalysis;

public sealed class CodeImpactAndPreviewService : ICodeImpactReader, ISourcePreviewReader
{
    private const int MaxPreviewBytes = 512 * 1024;

    private readonly IReadOnlyDictionary<(Guid WorkspaceId, string ProjectId, string CommitSha), BusinessCodeGraph> _graphs;
    private readonly Func<string, string?> _repositoryPathResolver;

    public CodeImpactAndPreviewService(
        IReadOnlyDictionary<(Guid WorkspaceId, string ProjectId, string CommitSha), BusinessCodeGraph> graphs,
        Func<string, string?> repositoryPathResolver)
    {
        _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
        _repositoryPathResolver = repositoryPathResolver ?? throw new ArgumentNullException(nameof(repositoryPathResolver));
    }

    public Task<ContractResult<CodeImpactSet>> GetImpactAsync(CodeImpactRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.Project.ProjectId))
            return Task.FromResult(Fail<CodeImpactSet>(ContractStatus.Forbidden, "FORBIDDEN", "Phạm vi project không hợp lệ."));
        if (request.MaxDepth <= 0 || request.MaxNodes <= 0 || request.MaxPathsPerFeature <= 0)
            return Task.FromResult(Fail<CodeImpactSet>(ContractStatus.Rejected, "INVALID_BOUNDS", "Giới hạn duyệt impact phải dương."));

        var key = (request.Project.WorkspaceId, request.Project.ProjectId.Trim(), request.Revision.CommitSha);
        if (!_graphs.TryGetValue(key, out var graph))
            return Task.FromResult(Fail<CodeImpactSet>(ContractStatus.NotFound, "GRAPH_NOT_FOUND", "Không tìm thấy graph của revision này trong workspace."));

        var nodeById = graph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        if (!nodeById.ContainsKey(request.RootId))
            return Task.FromResult(Fail<CodeImpactSet>(ContractStatus.NotFound, "UNKNOWN_ROOT", "Không tìm thấy node gốc trong graph."));

        // Reverse-impact traversal (inbound edges show dependents affected by changes to RootId).
        var inbound = graph.Edges
            .OrderBy(e => e.Id, StringComparer.Ordinal)
            .GroupBy(e => e.ToId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);

        var visitedNodes = new HashSet<string>(StringComparer.Ordinal) { request.RootId };
        var pathsByFeature = new Dictionary<string, List<ImpactPath>>(StringComparer.Ordinal);
        var queue = new Queue<(string NodeId, List<string> Nodes, List<string> Edges, List<GraphEvidence> Evidence, int Depth)>();
        queue.Enqueue((request.RootId, [request.RootId], [], [], 0));
        var truncated = false;

        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = queue.Dequeue();
            if (current.Depth >= request.MaxDepth)
            {
                if (inbound.ContainsKey(current.NodeId)) truncated = true;
                continue;
            }
            if (!inbound.TryGetValue(current.NodeId, out var edges)) continue;

            foreach (var edge in edges)
            {
                var nextNodes = new List<string>(current.Nodes) { edge.FromId };
                var nextEdges = new List<string>(current.Edges) { edge.Id };
                var nextEvidence = new List<GraphEvidence>(current.Evidence) { edge.Evidence };

                if (nodeById.TryGetValue(edge.FromId, out var targetNode) &&
                    targetNode.Kind == AnalysisNodeKind.Feature &&
                    !string.IsNullOrWhiteSpace(targetNode.StableBusinessId))
                {
                    var list = pathsByFeature.TryGetValue(targetNode.StableBusinessId, out var existing)
                        ? existing
                        : pathsByFeature[targetNode.StableBusinessId] = new List<ImpactPath>();
                    if (list.Count < request.MaxPathsPerFeature)
                        list.Add(new ImpactPath(nextNodes, nextEdges, nextEvidence));
                    else
                        truncated = true;
                }

                if (current.Nodes.Contains(edge.FromId, StringComparer.Ordinal))
                    continue; // Prevent infinite cycles while retaining shortest paths.

                if (visitedNodes.Count >= request.MaxNodes)
                {
                    truncated = true;
                    continue;
                }
                visitedNodes.Add(edge.FromId);
                queue.Enqueue((edge.FromId, nextNodes, nextEdges, nextEvidence, current.Depth + 1));
            }
        }

        var affected = pathsByFeature
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new AffectedFeature(kv.Key, kv.Value))
            .ToArray();
        return Task.FromResult(Success(new CodeImpactSet(
            request.Revision, request.RootId, affected, graph.Partial, truncated)));
    }

    public async Task<ContractResult<SourcePreview>> OpenSpanAsync(SourcePreviewRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.Project.ProjectId))
            return Fail<SourcePreview>(ContractStatus.Forbidden, "FORBIDDEN", "Phạm vi project không hợp lệ.");

        var rev = request.Source.Revision;
        var key = (request.Project.WorkspaceId, request.Project.ProjectId.Trim(), rev.CommitSha);
        if (!_graphs.TryGetValue(key, out _))
            return Fail<SourcePreview>(ContractStatus.NotFound, "NOT_FOUND", "Revision không thuộc workspace hoặc chưa được index.");

        var relPath = request.Source.Range.Path;
        if (!IsSafeRelativePath(relPath))
            return Fail<SourcePreview>(ContractStatus.Rejected, "UNSAFE_PATH", "Đường dẫn source không hợp lệ.");

        var repoDir = _repositoryPathResolver(rev.RepositoryId);
        if (string.IsNullOrWhiteSpace(repoDir) || !Directory.Exists(repoDir))
            return Fail<SourcePreview>(ContractStatus.NotFound, "SOURCE_UNAVAILABLE", "Không tìm thấy immutable repository store.");

        // Read strictly from pinned Git commit object, never from the mutable working tree.
        var entryType = await GitProcessRunner.RunAsync(repoDir, cancellationToken, "cat-file", "-t", $"{rev.CommitSha}:{relPath}");
        if (entryType.ExitCode != 0 || !string.Equals(entryType.StdOut.Trim(), "blob", StringComparison.Ordinal))
            return Fail<SourcePreview>(ContractStatus.NotFound, "SOURCE_UNAVAILABLE", "Không tìm thấy blob ở đúng revision đã ghim.");

        var blobBytes = await GitProcessRunner.RunBytesAsync(repoDir, cancellationToken, "cat-file", "-p", $"{rev.CommitSha}:{relPath}");
        if (blobBytes.Length > MaxPreviewBytes || Array.IndexOf(blobBytes, (byte)0) >= 0)
            return Fail<SourcePreview>(ContractStatus.Rejected, "PREVIEW_UNSUPPORTED", "File nhị phân hoặc vượt ngưỡng xem trực tiếp.");

        var actualSha = Convert.ToHexString(SHA256.HashData(blobBytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, request.Source.SourceSha256, StringComparison.OrdinalIgnoreCase))
            return Fail<SourcePreview>(ContractStatus.Conflict, "REINDEX_REQUIRED", "Hash nguồn đã lệch khỏi index của revision.");

        var text = Encoding.UTF8.GetString(blobBytes);
        var language = relPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? "csharp"
            : relPath.EndsWith(".ts", StringComparison.OrdinalIgnoreCase) || relPath.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase) ? "typescript"
            : "text";
        return Success(new SourcePreview(request.Source, text, language));
    }

    private static bool IsSafeRelativePath(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        !Path.IsPathRooted(path) &&
        !path.Contains('\\') &&
        path.Split('/', StringSplitOptions.None).All(s => s is not ("" or "." or "..")) &&
        !path.Split('/', StringSplitOptions.None).Contains(".git", StringComparer.OrdinalIgnoreCase);

    private static ContractResult<T> Success<T>(T value) => new(ContractStatus.Success, value, Array.Empty<ContractDiagnostic>());
    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);
}
