using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;

namespace BusinessForge.ControlApi.Endpoints;

internal static class WorkspaceEndpoints
{
    internal sealed record CreateWorkspaceRequest(
        string Name,
        string Slug,
        string? Region,
        string? DefaultTargetStack);

    internal static void MapWorkspaceEndpoints(this WebApplication app)
    {
        app.MapGet("/api/workspaces", async (
            ClaimsPrincipal user,
            WorkspaceDirectoryStore store,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken ct) =>
        {
            var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? string.Empty;
            var role = user.FindFirst(ClaimTypes.Role)?.Value
                ?? user.FindFirst("role")?.Value
                ?? "Viewer";
            var currentWs = workspaceAccessor.GetRequiredWorkspaceId();
            var list = await store.ListForUserAsync(userId, currentWs, role, ct);
            if (services.GetService<ControlApiAdminPostgresStore>() is { } pgStore)
            {
                var pgRows = await pgStore.ListAuthorizedWorkspacesAsync(userId, currentWs, role, ct);
                var existingIds = list.Select(x => x.Id).ToHashSet();
                var merged = list.ToList();
                foreach (var (row, effectiveRole) in pgRows)
                {
                    if (existingIds.Add(row.Id))
                    {
                        merged.Add(new WorkspaceDirectoryEntry(
                            row.Id, row.Name, row.Slug, row.Region, row.DefaultTargetStack, "Active", effectiveRole, row.CreatedAt));
                    }
                }
                return Results.Ok(merged);
            }
            return Results.Ok(list);
        })
        .RequireAuthorization();

        app.MapPost("/api/workspaces", async (
            CreateWorkspaceRequest request,
            ClaimsPrincipal user,
            WorkspaceDirectoryStore store,
            IServiceProvider services,
            CancellationToken ct) =>
        {
            var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? string.Empty;
            try
            {
                var created = await store.CreateAsync(
                    request.Name,
                    request.Slug,
                    request.Region ?? "ap-southeast-1",
                    request.DefaultTargetStack ?? ".NET 10 + React + PostgreSQL",
                    userId,
                    ct);
                if (services.GetService<ControlApiAdminPostgresStore>() is { } pgStore)
                {
                    await pgStore.UpsertWorkspaceAsync(new WorkspaceDirectoryRecord
                    {
                        Id = created.Id,
                        Slug = created.Slug,
                        Name = created.Name,
                        Region = created.Region,
                        DefaultTargetStack = created.DefaultTargetStack,
                        OwnerUserId = userId,
                        CreatedAt = DateTimeOffset.UtcNow,
                    }, ct);
                }
                return Results.Created($"/api/workspaces/{created.Id:D}", created);
            }
            catch (WorkspaceSlugConflictException exception)
            {
                return Results.Conflict(new { code = "WORKSPACE_SLUG_CONFLICT", error = exception.Message });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapPost("/api/workspaces/{workspaceId:guid}/switch", async (
            Guid workspaceId,
            ClaimsPrincipal user,
            WorkspaceDirectoryStore store,
            WorkspaceAccessor workspaceAccessor,
            IdentityService identityService,
            TokenService tokenService,
            CancellationToken ct) =>
        {
            var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? string.Empty;
            var currentRole = user.FindFirst(ClaimTypes.Role)?.Value
                ?? user.FindFirst("role")?.Value
                ?? "Viewer";
            var currentWs = workspaceAccessor.GetRequiredWorkspaceId();

            var (exists, memberRole) = await store.CheckMembershipAsync(workspaceId, userId, currentWs, currentRole, ct);
            if (!exists)
                return Results.NotFound(new { error = "Workspace not found." });
            if (memberRole is null)
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var loadedUser = await identityService.LoadUserByIdAsync(userId, ct);
            var parsedRole = Enum.TryParse<Role>(memberRole, true, out var r) ? r : Role.Viewer;
            var scopedUser = new User
            {
                Id = userId,
                UserName = loadedUser?.UserName ?? user.Identity?.Name ?? userId,
                WorkspaceId = workspaceId,
                Role = parsedRole,
                IsActive = true,
            };
            var token = await tokenService.GenerateTokenAsync(scopedUser, ct);
            return Results.Ok(new { token, workspaceId, role = parsedRole.ToString() });
        })
        .RequireAuthorization();
    }
}
