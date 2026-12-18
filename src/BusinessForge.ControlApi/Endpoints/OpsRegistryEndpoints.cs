using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.Infrastructure.Persistence.Projects;

namespace BusinessForge.ControlApi.Endpoints;

internal static class OpsRegistryEndpoints
{
    internal sealed record UpsertSkillRequest(string SkillKey, string Name, string? Version, string? Description, string? Category, bool Enabled = true);
    internal sealed record UpdateSkillRequest(string Name, string? Version, string? Description, string? Category, bool Enabled = true);
    internal sealed record UpsertToolRequest(string ToolName, string? Kind, string? Description, string? SchemaJson);
    internal sealed record UpdateToolRequest(string? Kind, string? Description, string? SchemaJson);
    internal sealed record UpsertMemoryRequest(string? Scope, string? ProjectId, string ValueJson, long? ExpectedVersion);

    private static string ActorId(ClaimsPrincipal user) =>
        user.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
        ?? "unknown";

    internal static void MapOpsRegistryEndpoints(this WebApplication app)
    {
        app.MapGet("/api/operations/audit-events", async (
            string? actor, string? action, int? limit,
            OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
            var items = pg is not null
                ? await pg.ListAuditEventsAsync(ws, actor, action, limit ?? 50, ct)
                : await store.ListAuditEventsAsync(ws, actor, action, limit ?? 50, ct);
            return Results.Ok(new { items });
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapGet("/api/agent/skills", async (
            OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
            return Results.Ok(pg is not null ? await pg.ListSkillsAsync(ws, ct) : await store.ListSkillsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/agent/skills", async (
            UpsertSkillRequest req, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
                var created = pg is not null
                    ? await pg.UpsertSkillAsync(ws, ActorId(user), req.SkillKey, req.Name, req.Version ?? "1.0.0", req.Description ?? "", req.Category ?? "General", req.Enabled, createOnly: true, ct)
                    : await store.UpsertSkillAsync(ws, ActorId(user), req.SkillKey, req.Name, req.Version ?? "1.0.0", req.Description ?? "", req.Category ?? "General", req.Enabled, createOnly: true, ct);
                return Results.Created($"/api/agent/skills/{Uri.EscapeDataString(created.SkillKey)}", created);
            }
            catch (OpsRegistryConflictException ex) { return Results.Conflict(new { code = ex.Code, error = ex.Message }); }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapPut("/api/agent/skills/{skillKey}", async (
            string skillKey, UpdateSkillRequest req, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
                var updated = pg is not null
                    ? await pg.UpsertSkillAsync(ws, ActorId(user), skillKey, req.Name, req.Version ?? "1.0.0", req.Description ?? "", req.Category ?? "General", req.Enabled, createOnly: false, ct)
                    : await store.UpsertSkillAsync(ws, ActorId(user), skillKey, req.Name, req.Version ?? "1.0.0", req.Description ?? "", req.Category ?? "General", req.Enabled, createOnly: false, ct);
                return Results.Ok(updated);
            }
            catch (KeyNotFoundException) { return Results.NotFound(); }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapDelete("/api/agent/skills/{skillKey}", async (
            string skillKey, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
            var deleted = pg is not null
                ? await pg.DeleteSkillAsync(ws, ActorId(user), skillKey, ct)
                : await store.DeleteSkillAsync(ws, ActorId(user), skillKey, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapGet("/api/operations/tools", async (
            OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
            return Results.Ok(pg is not null ? await pg.ListToolsAsync(ws, ct) : await store.ListToolsAsync(ws, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPost("/api/operations/tools", async (
            UpsertToolRequest req, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
                var created = pg is not null
                    ? await pg.UpsertToolAsync(ws, ActorId(user), req.ToolName, req.Kind ?? "CLI", req.Description ?? "", req.SchemaJson ?? "{}", createOnly: true, ct)
                    : await store.UpsertToolAsync(ws, ActorId(user), req.ToolName, req.Kind ?? "CLI", req.Description ?? "", req.SchemaJson ?? "{}", createOnly: true, ct);
                return Results.Created($"/api/operations/tools/{Uri.EscapeDataString(created.ToolName)}", created);
            }
            catch (OpsRegistryConflictException ex) { return Results.Conflict(new { code = ex.Code, error = ex.Message }); }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapPut("/api/operations/tools/{toolName}", async (
            string toolName, UpdateToolRequest req, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
                var updated = pg is not null
                    ? await pg.UpsertToolAsync(ws, ActorId(user), toolName, req.Kind ?? "CLI", req.Description ?? "", req.SchemaJson ?? "{}", createOnly: false, ct)
                    : await store.UpsertToolAsync(ws, ActorId(user), toolName, req.Kind ?? "CLI", req.Description ?? "", req.SchemaJson ?? "{}", createOnly: false, ct);
                return Results.Ok(updated);
            }
            catch (KeyNotFoundException) { return Results.NotFound(); }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapGet("/api/operations/memory-entries", async (
            string? scope, string? projectId, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
            return Results.Ok(pg is not null ? await pg.ListMemoryAsync(ws, scope, projectId, ct) : await store.ListMemoryAsync(ws, scope, projectId, ct));
        }).RequireAuthorization(PolicyClaims.RequireViewer);

        app.MapPut("/api/operations/memory-entries/{entryKey}", async (
            string entryKey, UpsertMemoryRequest req, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            try
            {
                var ws = workspaceAccessor.GetRequiredWorkspaceId();
                var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
                var updated = pg is not null
                    ? await pg.UpsertMemoryAsync(ws, ActorId(user), entryKey, req.Scope ?? "workspace", req.ProjectId, req.ValueJson, req.ExpectedVersion, ct)
                    : await store.UpsertMemoryAsync(ws, ActorId(user), entryKey, req.Scope ?? "workspace", req.ProjectId, req.ValueJson, req.ExpectedVersion, ct);
                return Results.Ok(updated);
            }
            catch (OpsRegistryConflictException ex) { return Results.Conflict(new { code = ex.Code, error = ex.Message }); }
            catch (Exception ex) when (ex is ArgumentException or JsonException) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization(PolicyClaims.RequireEditor);

        app.MapDelete("/api/operations/memory-entries/{entryKey}", async (
            string entryKey, ClaimsPrincipal user, OpsRegistryStore store, WorkspaceAccessor workspaceAccessor, IServiceProvider services, CancellationToken ct) =>
        {
            var ws = workspaceAccessor.GetRequiredWorkspaceId();
            var pg = services.GetService<ControlApiOpsAndRepoPostgresStore>();
            var deleted = pg is not null
                ? await pg.DeleteMemoryAsync(ws, ActorId(user), entryKey, ct)
                : await store.DeleteMemoryAsync(ws, ActorId(user), entryKey, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(PolicyClaims.RequireAdmin);
    }
}
