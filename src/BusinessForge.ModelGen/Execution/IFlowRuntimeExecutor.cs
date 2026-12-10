namespace BusinessForge.ModelGen.Execution;

public sealed record FlowNodeInput(string Id, string Kind, string Label, string? Condition);
public sealed record FlowEdgeInput(string Id, string Source, string Target, string? Branch);
public sealed record FlowGraphInput(IReadOnlyList<FlowNodeInput> Nodes, IReadOnlyList<FlowEdgeInput> Edges);
public sealed record FlowSimulationResult(
    string Status,
    IReadOnlyList<string> Trace,
    string? BranchTaken,
    string? ErrorCode);

public interface IFlowRuntimeExecutor
{
    FlowSimulationResult Simulate(
        FlowGraphInput graph,
        IReadOnlyDictionary<string, object?> input,
        int maxIterations = 50,
        CancellationToken ct = default);
}

public sealed class FlowRuntimeExecutor : IFlowRuntimeExecutor
{
    private static readonly HashSet<string> SupportedKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Start", "End", "Task", "Action", "If", "Switch", "While", "DoWhile"
    };

    public FlowSimulationResult Simulate(
        FlowGraphInput graph,
        IReadOnlyDictionary<string, object?> input,
        int maxIterations = 50,
        CancellationToken ct = default)
    {
        var start = graph.Nodes.FirstOrDefault(n => string.Equals(n.Kind, "Start", StringComparison.OrdinalIgnoreCase));
        if (start is null)
        {
            return new FlowSimulationResult("Invalid", ["Flow requires exactly one Start node."], null, "MISSING_START");
        }

        var trace = new List<string> { start.Id };
        var current = start;
        string? branchTaken = null;
        var loopCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var step = 0; step < maxIterations * 4 && !string.Equals(current.Kind, "End", StringComparison.OrdinalIgnoreCase); step++)
        {
            ct.ThrowIfCancellationRequested();
            if (!SupportedKinds.Contains(current.Kind))
            {
                return new FlowSimulationResult("Blocked", trace, branchTaken, "UNSUPPORTED_OPERATOR");
            }
            if (IsLoopNode(current.Kind))
            {
                loopCounts[current.Id] = loopCounts.GetValueOrDefault(current.Id) + 1;
                if (loopCounts[current.Id] > maxIterations)
                {
                    return new FlowSimulationResult("Failed", trace, branchTaken, "LOOP_LIMIT_EXCEEDED");
                }
            }

            var outgoing = graph.Edges.Where(e => e.Source == current.Id).ToList();
            if (outgoing.Count == 0) break;

            var chosen = outgoing[0];
            if ((IsBranchNode(current.Kind) || IsLoopNode(current.Kind)) && !string.IsNullOrWhiteSpace(current.Condition))
            {
                var condVal = EvaluateCondition(current.Condition, input);
                branchTaken = condVal ? "true" : "false";
                chosen = outgoing.FirstOrDefault(e => string.Equals(e.Branch, branchTaken, StringComparison.OrdinalIgnoreCase))
                    ?? outgoing[0];
            }

            trace.Add(chosen.Target);
            var next = graph.Nodes.FirstOrDefault(n => n.Id == chosen.Target);
            if (next is null) break;
            current = next;
        }

        return new FlowSimulationResult("Completed", trace, branchTaken, null);
    }

    private static bool IsBranchNode(string kind) =>
        string.Equals(kind, "If", StringComparison.OrdinalIgnoreCase)
        || string.Equals(kind, "Switch", StringComparison.OrdinalIgnoreCase);

    private static bool IsLoopNode(string kind) =>
        string.Equals(kind, "While", StringComparison.OrdinalIgnoreCase)
        || string.Equals(kind, "DoWhile", StringComparison.OrdinalIgnoreCase);

    private static bool EvaluateCondition(string condition, IReadOnlyDictionary<string, object?> input)
    {
        var parts = condition.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
        {
            return input.TryGetValue(parts[0], out var raw)
                && (raw is true || (raw is System.Text.Json.JsonElement el && el.ValueKind == System.Text.Json.JsonValueKind.True));
        }

        if (parts.Length >= 3 && input.TryGetValue(parts[0], out var leftRaw) && leftRaw is not null)
        {
            var leftStr = leftRaw is System.Text.Json.JsonElement jel ? jel.ToString() : leftRaw.ToString() ?? "";
            var rightStr = parts[2];
            if (decimal.TryParse(leftStr, out var lNum) && decimal.TryParse(rightStr, out var rNum))
            {
                return parts[1] switch
                {
                    ">" => lNum > rNum,
                    "<" => lNum < rNum,
                    ">=" => lNum >= rNum,
                    "<=" => lNum <= rNum,
                    "==" => lNum == rNum,
                    "!=" => lNum != rNum,
                    _ => false
                };
            }
            return parts[1] switch
            {
                "==" => string.Equals(leftStr, rightStr, StringComparison.Ordinal),
                "!=" => !string.Equals(leftStr, rightStr, StringComparison.Ordinal),
                "contains" => leftStr.Contains(rightStr, StringComparison.Ordinal),
                "startsWith" => leftStr.StartsWith(rightStr, StringComparison.Ordinal),
                "endsWith" => leftStr.EndsWith(rightStr, StringComparison.Ordinal),
                _ => false
            };
        }
        return false;
    }
}
