using System.Collections.Concurrent;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.SourceAnalysis;

namespace BusinessForge.SymbolIndex;

public sealed class BusinessGraphBuilder : IBusinessCodeGraph, ICodeGraphProjection
{
    private readonly ConcurrentDictionary<(Guid WorkspaceId, string ProjectId, string CommitSha), BusinessCodeGraph> _graphs = new();

    public Task<ContractResult<BusinessCodeGraph>> MergeAsync(
        MergeBusinessGraphRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Project.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.Project.ProjectId))
            return Task.FromResult(Fail<BusinessCodeGraph>(ContractStatus.Forbidden, "FORBIDDEN", "Invalid workspace project scope."));

        if (!MatchesRevision(request.Revision, request.BusinessIr.Revision)
            || !MatchesRevision(request.Revision, request.CSharpIndex.Revision)
            || (request.PersistenceMapping is { } pm && !MatchesRevision(request.Revision, pm.Revision))
            || (request.TypeScriptIndex is { } ts && !MatchesRevision(request.Revision, ts.Revision))
            || request.RuntimeTraces.Any(t => !MatchesRevision(request.Revision, t.Revision)))
        {
            return Task.FromResult(Fail<BusinessCodeGraph>(
                ContractStatus.Conflict, "REVISION_MISMATCH",
                "Producer artifacts belong to different revisions and cannot be silently merged."));
        }

        var ns = request.Project.ProjectId.Trim();
        var nodes = new Dictionary<string, AnalysisGraphNode>(StringComparer.Ordinal);
        var edges = new Dictionary<string, AnalysisGraphEdge>(StringComparer.Ordinal);
        var missingInputs = new List<string>();
        var diagnostics = new List<ContractDiagnostic>();

        IngestBusinessIr(ns, request.BusinessIr.Payload, nodes, edges);
        IngestCSharpIndex(ns, request.CSharpIndex, nodes, edges);

        if (request.TypeScriptIndex is { } tsIndex)
        {
            IngestTypeScriptIndex(ns, tsIndex, nodes, edges);
        }
        else
        {
            missingInputs.Add("typescript-index");
            diagnostics.Add(new("PARTIAL_MISSING_TS_INDEX", "TypeScript symbol index was omitted; frontend edges are partial.", "typeScriptIndex"));
        }

        foreach (var trace in request.RuntimeTraces)
            IngestRuntimeTrace(ns, trace, nodes, edges);

        var partial = missingInputs.Count > 0 || request.CSharpIndex.Partial || (request.TypeScriptIndex?.Partial ?? false);
        var graph = new BusinessCodeGraph(
            "1.0", request.Revision, partial, missingInputs,
            nodes.Values.OrderBy(n => n.Id, StringComparer.Ordinal).ToList(),
            edges.Values.OrderBy(e => e.Id, StringComparer.Ordinal).ToList(),
            diagnostics);

        _graphs[(request.Project.WorkspaceId, ns, request.Revision.CommitSha)] = graph;
        return Task.FromResult(new ContractResult<BusinessCodeGraph>(ContractStatus.Success, graph, diagnostics));
    }

    public Task<ContractResult<GraphSlice>> GetSliceAsync(GraphSliceRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ns = request.Project.ProjectId.Trim();
        if (!_graphs.TryGetValue((request.Project.WorkspaceId, ns, request.Revision.CommitSha), out var graph))
            return Task.FromResult(Fail<GraphSlice>(ContractStatus.NotFound, "GRAPH_NOT_FOUND", "Unified graph not found for revision."));

        var qualifiedRoot = graph.Nodes.FirstOrDefault(n => n.Id == request.RootId || n.StableBusinessId == request.RootId)?.Id;
        if (qualifiedRoot is null)
            return Task.FromResult(Fail<GraphSlice>(ContractStatus.NotFound, "UNKNOWN_ROOT", $"Root '{request.RootId}' not found."));

        var maxDepth = Math.Max(1, request.MaxDepth);
        var maxNodes = Math.Max(1, request.MaxNodes);
        var nodeMap = graph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal) { qualifiedRoot };
        var selectedEdges = new List<AnalysisGraphEdge>();
        var queue = new Queue<(string NodeId, int Depth)>();
        queue.Enqueue((qualifiedRoot, 0));
        var truncated = false;

        while (queue.Count > 0)
        {
            var (nodeId, depth) = queue.Dequeue();
            if (depth >= maxDepth) continue;
            foreach (var edge in graph.Edges)
            {
                string? neighbor = request.Direction switch
                {
                    GraphDirection.Outbound when edge.FromId == nodeId => edge.ToId,
                    GraphDirection.Inbound when edge.ToId == nodeId => edge.FromId,
                    GraphDirection.Both when edge.FromId == nodeId => edge.ToId,
                    GraphDirection.Both when edge.ToId == nodeId => edge.FromId,
                    _ => null,
                };
                if (neighbor is null || !nodeMap.ContainsKey(neighbor)) continue;
                if (!visited.Contains(neighbor) && visited.Count >= maxNodes)
                {
                    truncated = true;
                    continue;
                }
                if (visited.Add(neighbor))
                    queue.Enqueue((neighbor, depth + 1));
                if (!selectedEdges.Any(e => e.Id == edge.Id))
                    selectedEdges.Add(edge);
            }
        }

        var nodes = visited.Select(id => nodeMap[id]).OrderBy(n => n.Id, StringComparer.Ordinal).ToList();
        var filteredEdges = selectedEdges.Where(e => visited.Contains(e.FromId) && visited.Contains(e.ToId))
            .OrderBy(e => e.Id, StringComparer.Ordinal).ToList();

        return Task.FromResult(new ContractResult<GraphSlice>(
            ContractStatus.Success,
            new GraphSlice(request.Revision, nodes, filteredEdges, graph.Partial, truncated),
            graph.Diagnostics));
    }

    public Task<ContractResult<GraphProjection>> ProjectAsync(GraphProjectionRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ns = request.Project.ProjectId.Trim();
        if (!_graphs.TryGetValue((request.Project.WorkspaceId, ns, request.Revision.CommitSha), out var graph))
            return Task.FromResult(Fail<GraphProjection>(ContractStatus.NotFound, "GRAPH_NOT_FOUND", "Unified graph not found for revision."));

        var selectedNodes = graph.Nodes.Take(Math.Max(1, request.MaxNodes)).ToList();
        var truncated = graph.Nodes.Count > selectedNodes.Count;
        var included = selectedNodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        var projectedEdges = graph.Edges
            .Where(e => included.Contains(e.FromId) && included.Contains(e.ToId))
            .Where(e => request.View != CodeGraphView.EntityRelationship || e.Kind.StartsWith("rel:", StringComparison.Ordinal))
            .Select(e => new ProjectedGraphEdge(e, ParseCardinality(e.Kind), []))
            .ToList();

        var sequence = request.View == CodeGraphView.Sequence
            ? projectedEdges.Select(pe => new SequenceMessage(
                pe.Edge.Id, pe.Edge.FromId, pe.Edge.ToId, pe.Edge.Kind, pe.Edge.Evidence,
                pe.Edge.Kind.Contains("background", StringComparison.OrdinalIgnoreCase) ? "bg" : null)).ToList()
            : [];

        return Task.FromResult(new ContractResult<GraphProjection>(
            ContractStatus.Success,
            new GraphProjection(request.Revision, request.View, request.SelectedNodeId, selectedNodes, projectedEdges, sequence, graph.Partial, truncated),
            graph.Diagnostics));
    }

    private static bool MatchesRevision(SourceRevision expected, SourceRevision actual) =>
        expected.RepositoryId == actual.RepositoryId
        && expected.CommitSha == actual.CommitSha
        && expected.ManifestRevision.ManifestSha256 == actual.ManifestRevision.ManifestSha256;

    private static string NodeKey(string ns, string kind, string id) => $"{ns}::{kind}:{id}";

    private static void AddNode(Dictionary<string, AnalysisGraphNode> nodes, AnalysisGraphNode node)
    {
        if (!nodes.TryGetValue(node.Id, out var existing))
        {
            nodes[node.Id] = node;
            return;
        }
        var mergedLocs = existing.SourceLocations.Concat(node.SourceLocations).Distinct().ToList();
        nodes[node.Id] = existing with { SourceLocations = mergedLocs };
    }

    private static void AddEdge(
        Dictionary<string, AnalysisGraphEdge> edges, string fromId, string toId, string kind, GraphEvidence evidence, string evidenceRef)
    {
        var edgeId = $"{evidence}:{fromId}->{toId}:{kind}";
        edges.TryAdd(edgeId, new AnalysisGraphEdge(edgeId, fromId, toId, kind, evidence, evidenceRef));
    }

    private static void IngestBusinessIr(
        string ns, JsonElement payload, Dictionary<string, AnalysisGraphNode> nodes, Dictionary<string, AnalysisGraphEdge> edges)
    {
        if (payload.ValueKind != JsonValueKind.Object) return;

        if (payload.TryGetProperty("entities", out var entities) && entities.ValueKind == JsonValueKind.Array)
        {
            foreach (var entity in entities.EnumerateArray())
            {
                var name = GetString(entity, "name") ?? GetString(entity, "id");
                if (string.IsNullOrWhiteSpace(name)) continue;
                AddNode(nodes, new AnalysisGraphNode(NodeKey(ns, "entity", name), AnalysisNodeKind.Entity, name, name, []));
            }
        }

        var ruleMeta = new List<(string NodeId, string? FeatureId, string? EntityId)>();
        if (payload.TryGetProperty("rules", out var rules) && rules.ValueKind == JsonValueKind.Array)
        {
            foreach (var rule in rules.EnumerateArray())
            {
                var id = GetString(rule, "id");
                if (string.IsNullOrWhiteSpace(id)) continue;
                var ruleNodeId = NodeKey(ns, "rule", id);
                var ruleEntityId = GetString(rule, "entityId");
                var ruleFeatureId = GetString(rule, "featureId");
                ruleMeta.Add((ruleNodeId, ruleFeatureId, ruleEntityId));
                AddNode(nodes, new AnalysisGraphNode(ruleNodeId, AnalysisNodeKind.Rule, GetString(rule, "errorCode") ?? id, id, []));
                if (!string.IsNullOrWhiteSpace(ruleEntityId))
                {
                    var eKey = NodeKey(ns, "entity", ruleEntityId);
                    AddEdge(edges, eKey, ruleNodeId, "validated-by", GraphEvidence.Declared, $"rule:{id}");
                }
            }
        }

        if (payload.TryGetProperty("features", out var features) && features.ValueKind == JsonValueKind.Array)
        {
            var featureNodeByRef = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var feature in features.EnumerateArray())
            {
                var id = GetString(feature, "id") ?? GetString(feature, "name");
                if (string.IsNullOrWhiteSpace(id)) continue;
                var fNodeId = NodeKey(ns, "feature", id);
                featureNodeByRef.TryAdd(id, fNodeId);
                if (GetString(feature, "name") is { } fName && !string.IsNullOrWhiteSpace(fName))
                    featureNodeByRef.TryAdd(fName, fNodeId);
            }

            foreach (var feature in features.EnumerateArray())
            {
                var id = GetString(feature, "id") ?? GetString(feature, "name");
                if (string.IsNullOrWhiteSpace(id)) continue;
                var fNodeId = NodeKey(ns, "feature", id);
                var label = GetString(feature, "name") ?? id;
                AddNode(nodes, new AnalysisGraphNode(fNodeId, AnalysisNodeKind.Feature, label, id, []));

                var featureEntityId = GetString(feature, "entityId");
                if (!string.IsNullOrWhiteSpace(featureEntityId))
                {
                    var eNodeId = NodeKey(ns, "entity", featureEntityId);
                    AddNode(nodes, new AnalysisGraphNode(eNodeId, AnalysisNodeKind.Entity, featureEntityId, featureEntityId, []));
                    AddEdge(edges, fNodeId, eNodeId, "persists", GraphEvidence.Declared, $"feature:{id}");
                }

                if (feature.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
                {
                    foreach (var step in steps.EnumerateArray())
                    {
                        var text = step.GetString();
                        if (string.IsNullOrWhiteSpace(text)) continue;
                        if (text.StartsWith("external-api:", StringComparison.Ordinal) || text.StartsWith("background:", StringComparison.Ordinal))
                        {
                            var extId = NodeKey(ns, "integration", text);
                            AddNode(nodes, new AnalysisGraphNode(extId, AnalysisNodeKind.Integration, text, text, []));
                            AddEdge(edges, fNodeId, extId, text.StartsWith("background:", StringComparison.Ordinal) ? "background" : "external-api",
                                GraphEvidence.Declared, $"feature:{id}");
                        }
                        else if (text.StartsWith("call-feature:", StringComparison.Ordinal))
                        {
                            var target = text["call-feature:".Length..].Trim();
                            if (!string.IsNullOrWhiteSpace(target))
                            {
                                var targetNodeId = featureNodeByRef.GetValueOrDefault(target) ?? NodeKey(ns, "feature", target);
                                AddNode(nodes, new AnalysisGraphNode(targetNodeId, AnalysisNodeKind.Feature, target, target, []));
                                AddEdge(edges, fNodeId, targetNodeId, "calls", GraphEvidence.Declared, $"feature:{id}");
                            }
                        }
                        else if (text == "validate")
                        {
                            foreach (var rule in ruleMeta)
                            {
                                var matchesFeature = string.Equals(rule.FeatureId, id, StringComparison.Ordinal);
                                var matchesEntity = string.IsNullOrWhiteSpace(rule.FeatureId)
                                    && !string.IsNullOrWhiteSpace(featureEntityId)
                                    && string.Equals(rule.EntityId, featureEntityId, StringComparison.Ordinal);
                                if (matchesFeature || matchesEntity)
                                    AddEdge(edges, fNodeId, rule.NodeId, "validate", GraphEvidence.Declared, $"feature:{id}");
                            }
                        }
                    }
                }
            }
        }

        if (payload.TryGetProperty("relationships", out var rels) && rels.ValueKind == JsonValueKind.Array)
        {
            foreach (var rel in rels.EnumerateArray())
            {
                var from = GetString(rel, "from");
                var to = GetString(rel, "to");
                var card = GetString(rel, "cardinality") ?? "oneToMany";
                if (!string.IsNullOrWhiteSpace(from) && !string.IsNullOrWhiteSpace(to))
                    AddEdge(edges, NodeKey(ns, "entity", from), NodeKey(ns, "entity", to), $"rel:{card}", GraphEvidence.Declared, $"rel:{from}->{to}");
            }
        }
    }

    private static void IngestCSharpIndex(
        string ns, CSharpSymbolIndex csIndex, Dictionary<string, AnalysisGraphNode> nodes, Dictionary<string, AnalysisGraphEdge> edges)
    {
        foreach (var symbol in csIndex.Symbols)
        {
            var id = NodeKey(ns, "symbol", symbol.Id);
            AddNode(nodes, new AnalysisGraphNode(id, AnalysisNodeKind.Method, symbol.CanonicalSignature, null, symbol.Declarations));
        }
        foreach (var binding in csIndex.Bindings)
        {
            var fKey = NodeKey(ns, "feature", binding.StableFeatureId);
            var sKey = NodeKey(ns, "symbol", binding.SymbolId);
            if (nodes.ContainsKey(fKey) && nodes.ContainsKey(sKey))
                AddEdge(edges, fKey, sKey, "implemented-by", GraphEvidence.Static, binding.MetadataPath);
        }
        foreach (var call in csIndex.Calls)
        {
            if (call.ToId is null) continue;
            var fromKey = NodeKey(ns, "symbol", call.FromId);
            var toKey = NodeKey(ns, "symbol", call.ToId);
            if (nodes.ContainsKey(fromKey) && nodes.ContainsKey(toKey))
                AddEdge(edges, fromKey, toKey, "calls", GraphEvidence.Static, call.At.Range.Path);
        }
    }

    private static void IngestTypeScriptIndex(
        string ns, TypeScriptSymbolIndex tsIndex, Dictionary<string, AnalysisGraphNode> nodes, Dictionary<string, AnalysisGraphEdge> edges)
    {
        foreach (var symbol in tsIndex.Symbols)
        {
            var id = NodeKey(ns, "ui", symbol.Id);
            AddNode(nodes, new AnalysisGraphNode(id, AnalysisNodeKind.Component, symbol.ExportName ?? symbol.CanonicalSignature, null, symbol.Declarations));
        }
        foreach (var binding in tsIndex.Bindings)
        {
            var cKey = NodeKey(ns, "ui", binding.ComponentId);
            var fKey = NodeKey(ns, "feature", binding.ResourceId);
            if (nodes.ContainsKey(cKey) && nodes.ContainsKey(fKey))
                AddEdge(edges, cKey, fKey, "invokes", GraphEvidence.Static, $"ui:{binding.Action}");
        }
    }

    private static void IngestRuntimeTrace(
        string ns, PinnedAnalysisInput trace, Dictionary<string, AnalysisGraphNode> nodes, Dictionary<string, AnalysisGraphEdge> edges)
    {
        if (trace.Payload.ValueKind != JsonValueKind.Object) return;
        if (!trace.Payload.TryGetProperty("edges", out var items) || items.ValueKind != JsonValueKind.Array) return;
        foreach (var item in items.EnumerateArray())
        {
            var from = GetString(item, "fromId");
            var to = GetString(item, "toId");
            var kind = GetString(item, "kind") ?? "runtime-call";
            if (from is not null && to is not null && nodes.ContainsKey(from) && nodes.ContainsKey(to))
                AddEdge(edges, from, to, kind, GraphEvidence.Runtime, trace.ArtifactId);
        }
    }

    private static RelationshipCardinality? ParseCardinality(string kind) => kind switch
    {
        "rel:oneToOne" => RelationshipCardinality.OneToOne,
        "rel:oneToMany" => RelationshipCardinality.OneToMany,
        "rel:manyToOne" => RelationshipCardinality.ManyToOne,
        "rel:manyToMany" => RelationshipCardinality.ManyToMany,
        _ => null,
    };

    private static string? GetString(JsonElement elem, string prop) =>
        elem.TryGetProperty(prop, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new(code, message)]);
}
