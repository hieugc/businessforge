using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using BusinessForge.ModelGen.Execution;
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
            .RequireAuthorization(PolicyClaims.RequireEditor);

        group.MapPost("/validate", async Task<IResult> (
            string projectId, FlowDraftRequest request, ProjectRegistry projects, WorkspaceAccessor workspace, CancellationToken ct) =>
        {
            if (await CheckProjectAsync(projectId, projects, workspace, ct) is { } error)
                return error;

            var diagnostics = Validate(request.Nodes, request.Edges);
            if (diagnostics.Count > 0)
            {
                return Results.UnprocessableEntity(new { valid = false, projectId, diagnostics });
            }
            return Results.Ok(new { valid = true, projectId, diagnostics });
        });

        group.MapPost("/simulate", async Task<IResult> (
            string projectId, FlowSimulateRequest request, ProjectRegistry projects, WorkspaceAccessor workspace,
            IFlowRuntimeExecutor executor, CancellationToken ct) =>
        {
            if (await CheckProjectAsync(projectId, projects, workspace, ct) is { } error)
                return error;

            var diagnostics = Validate(request.Nodes, request.Edges);
            if (diagnostics.Count > 0)
            {
                return Results.UnprocessableEntity(new { status = "Invalid", projectId, trace = diagnostics, branchTaken = (string?)null });
            }

            var graph = new FlowGraphInput(
                request.Nodes.Select(n => new FlowNodeInput(n.Id, n.Kind, n.Label, n.Condition)).ToList(),
                request.Edges.Select(e => new FlowEdgeInput(e.Id, e.Source, e.Target, e.Branch)).ToList());
            var result = executor.Simulate(graph, request.Input ?? new Dictionary<string, object?>(), ct: ct);
            return Results.Ok(new { status = result.Status, projectId, trace = result.Trace, branchTaken = result.BranchTaken, errorCode = result.ErrorCode });
        });

        return endpoints;
    }

    private static async Task<IResult?> CheckProjectAsync(
        string projectId, ProjectRegistry projects, WorkspaceAccessor workspace, CancellationToken ct)
    {
        try
        {
            var project = await projects.GetAsync(workspace.GetRequiredWorkspaceId(), projectId, ct);
            return project is null ? Results.NotFound() : null;
        }
        catch (ArgumentException exception)
        {
            return Results.BadRequest(new { error = exception.Message });
        }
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
                || string.Equals(node.Kind, "Switch", StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.Kind, "While", StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.Kind, "DoWhile", StringComparison.OrdinalIgnoreCase))
                && string.IsNullOrWhiteSpace(node.Condition))
            {
                diagnostics.Add(new { nodeId = node.Id, message = $"{node.Kind} node requires a condition." });
            }
        }
        return diagnostics;
    }
}
