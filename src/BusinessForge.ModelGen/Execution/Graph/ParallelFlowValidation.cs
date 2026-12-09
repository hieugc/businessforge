using BusinessForge.ModelGen.Execution.Contracts;

namespace BusinessForge.ModelGen.Execution.Graph;

/// <summary>Checks structured forks before the graph is eligible for later lowering to a runtime.</summary>
internal static class ParallelFlowValidation
{
    internal static CompilerDiagnostic? Check(
        IReadOnlyList<FlowNode> nodes, IReadOnlyDictionary<string, FlowNode> byId, ILookup<string, FlowEdge> outgoing,
        IReadOnlyDictionary<string, IReadOnlyList<string>> incoming, IReadOnlyDictionary<string, IReadOnlySet<string>> writes,
        IReadOnlySet<string> accesses)
    {
        var joins = new HashSet<string>(StringComparer.Ordinal);
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fork in nodes.Where(node => node.Operator == "parallel"))
        {
            CompilerDiagnostic Error(string code, string detail) => new(code, fork.Id, null, detail);
            var join = fork.JoinNodeId!;
            if (!byId.TryGetValue(join, out var boundary) || boundary.Operator != "join" || !joins.Add(join))
                return Error("FLOW_INVALID_PARALLEL_JOIN", $"Parallel node {fork.Id} needs a unique join node: {join}.");

            var branches = new List<(string Entry, HashSet<string> Nodes)>();
            foreach (var edge in outgoing[fork.Id])
            {
                if (edge.To == join)
                    return Error("FLOW_EMPTY_PARALLEL_BRANCH", $"Parallel node {fork.Id} has an empty branch at {edge.Id}.");
                var branch = new HashSet<string>(StringComparer.Ordinal);
                var pending = new Stack<string>();
                pending.Push(edge.To);
                while (pending.TryPop(out var id))
                {
                    if (id == join || !branch.Add(id)) continue;
                    if (byId[id].Operator is "parallel" or "join")
                        return Error("FLOW_NESTED_PARALLEL", $"Branch {edge.To} crosses a second parallel boundary at {id}.");
                    if (!outgoing[id].Any())
                        return Error("FLOW_BRANCH_MISSES_JOIN", $"Branch {edge.To} can end at {id} without reaching {join}.");
                    foreach (var next in outgoing[id]) pending.Push(next.To);
                }
                foreach (var id in branch.Order(StringComparer.Ordinal))
                {
                    if (incoming[id].Any(parent => !branch.Contains(parent) && (id != edge.To || parent != fork.Id)))
                        return Error("FLOW_PARALLEL_INGRESS", $"Branch {edge.To} has an incoming path outside the branch at {id}.");
                    if (!claimed.Add(id))
                        return Error("FLOW_PARALLEL_OVERLAP", $"Parallel branches share {id} before their declared join.");
                }
                branches.Add((edge.To, branch));
            }

            if (incoming[join].Any(parent => !branches.Any(branch => branch.Nodes.Contains(parent))))
                return Error("FLOW_JOIN_INGRESS", $"Join {join} can be entered outside the branches of {fork.Id}.");

            // Flow 1.1 does not declare trustworthy resource keys for data access.
            // If one branch may write, another data access cannot prove independence.
            for (var i = 0; i < branches.Count; i++)
                for (var j = i + 1; j < branches.Count; j++)
                {
                    var left = branches[i];
                    var right = branches[j];
                    if ((left.Nodes.Any(id => writes[id].Count != 0) && right.Nodes.Any(accesses.Contains)) ||
                        (right.Nodes.Any(id => writes[id].Count != 0) && left.Nodes.Any(accesses.Contains)))
                        return Error("FLOW_PARALLEL_WRITE_CONFLICT",
                            $"Parallel write conflict in {fork.Id}: {left.Entry} and {right.Entry} may access the same resource.");
                }
        }

        var unused = nodes.FirstOrDefault(node => node.Operator == "join" && !joins.Contains(node.Id));
        return unused is null ? null : new("FLOW_ORPHAN_JOIN", unused.Id, null, $"Join {unused.Id} has no parallel owner.");
    }
}
