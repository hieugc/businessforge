using System.Security.Claims;
using BusinessForge.ControlApi.Auth;
using BusinessForge.ControlApi.Auth.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BusinessForge.ControlApi.Endpoints;

public static class FlowEndpoints
{
    public sealed record FlowNodeDto(string Id, string Kind, string Label, string? Condition);
    public sealed record FlowEdgeDto(string Id, string Source, string Target, string? Branch);
    public sealed record FlowDraftRequest(IReadOnlyList<FlowNodeDto> Nodes, IReadOnlyList<FlowEdgeDto> Edges);
    public sealed record FlowSimulateRequest(
        IReadOnlyList<FlowNodeDto> Nodes,
        IReadOnlyList<FlowEdgeDto> Edges,
        Dictionary<string, object?>? Input);

    public static IEndpointRouteBuilder MapFlowEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/projects/{projectId}/flows")
            .RequireAuthorization("RequireEditor");

        group.MapPost("/validate", IResult (string projectId, FlowDraftRequest request) =>
        {
            var diagnostics = Validate(request.Nodes, request.Edges);
            if (diagnostics.Count > 0)
            {
                return Results.UnprocessableEntity(new { valid = false, projectId, diagnostics });
            }
            return Results.Ok(new { valid = true, projectId, diagnostics });
        });

        group.MapPost("/simulate", IResult (string projectId, FlowSimulateRequest request) =>
        {
            var diagnostics = Validate(request.Nodes, request.Edges);
            if (diagnostics.Count > 0)
            {
                return Results.UnprocessableEntity(new { status = "Invalid", projectId, trace = diagnostics, branchTaken = (string?)null });
            }

            var start = request.Nodes.First(n => string.Equals(n.Kind, "Start", StringComparison.OrdinalIgnoreCase));
            var trace = new List<string> { start.Id };
            var current = start;
            string? branchTaken = null;
            var input = request.Input ?? new Dictionary<string, object?>();

            for (var step = 0; step < 50 && !string.Equals(current.Kind, "End", StringComparison.OrdinalIgnoreCase); step++)
            {
                var outgoing = request.Edges.Where(e => e.Source == current.Id).ToList();
                if (outgoing.Count == 0) break;

                var chosen = outgoing[0];
                if (string.Equals(current.Kind, "If", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(current.Condition))
                {
                    var condVal = input.TryGetValue(current.Condition, out var raw)
                        && (raw is true || (raw is System.Text.Json.JsonElement el && el.ValueKind == System.Text.Json.JsonValueKind.True));
                    branchTaken = condVal ? "true" : "false";
                    chosen = outgoing.FirstOrDefault(e => string.Equals(e.Branch, branchTaken, StringComparison.OrdinalIgnoreCase)) ?? outgoing[0];
                }

                trace.Add(chosen.Target);
                var next = request.Nodes.FirstOrDefault(n => n.Id == chosen.Target);
                if (next is null) break;
                current = next;
            }

            return Results.Ok(new { status = "Completed", projectId, trace, branchTaken });
        });

        return endpoints;
    }

    private static List<object> Validate(IReadOnlyList<FlowNodeDto> nodes, IReadOnlyList<FlowEdgeDto> edges)
    {
        var diagnostics = new List<object>();
        if (nodes.Count(n => string.Equals(n.Kind, "Start", StringComparison.OrdinalIgnoreCase)) != 1)
            diagnostics.Add(new { nodeId = (string?)null, message = "Flow requires exactly one Start node." });
        if (!nodes.Any(n => string.Equals(n.Kind, "End", StringComparison.OrdinalIgnoreCase)))
            diagnostics.Add(new { nodeId = (string?)null, message = "Flow requires at least one End node." });

        foreach (var node in nodes)
        {
            if ((string.Equals(node.Kind, "If", StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.Kind, "Switch", StringComparison.OrdinalIgnoreCase))
                && string.IsNullOrWhiteSpace(node.Condition))
            {
                diagnostics.Add(new { nodeId = node.Id, message = $"{node.Kind} node requires a condition." });
            }
        }
        return diagnostics;
    }
}
