using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Endpoints;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using BusinessForge.Infrastructure.Persistence.Projects.Migrations;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Trace;

namespace BusinessForge.ControlApi.Endpoints;

internal static class UserEndpoints
{
    internal static void MapUserEndpoints(this WebApplication app)
    {
        app.MapGet("/api/users", async (
            IdentityService identityService,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (services.GetService<ControlApiOpsAndRepoPostgresStore>() is { } pgOps)
                {
                    var pgUsers = await pgOps.ListUsersByWorkspaceAsync(workspaceId, cancellationToken);
                    if (pgUsers.Count > 0)
                    {
                        return Results.Ok(pgUsers.Select(u => new
                        {
                            u.Id,
                            UserName = u.Username,
                            NormalizedUserName = u.NormalizedUsername,
                            WorkspaceId = u.DefaultWorkspaceId,
                            Role = u.Role,
                            u.CreatedAt,
                            IsActive = true,
                        }));
                    }
                }
                var allUsers = await identityService.UserStore.ListAllAsync(cancellationToken);
                // Filter users from the current workspace only
                var users = allUsers.Where(u => u.WorkspaceId == workspaceId).ToList();
                return Results.Ok(users);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException)
            {
                return Results.NotFound(new { error = "No active workspace. Configure workspace in .businessforge/workspaces/{workspaceId}/workspace.json" });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapPost("/api/users", async (
            CreateUserRequest request,
            IdentityService identityService,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                var role = Enum.Parse<BusinessForge.ControlApi.Auth.Models.Role>(request.Role);
                var result = await identityService.CreateUserAsync(request.Username, request.Password, workspaceId, role, cancellationToken);

                if (!result.Result.Succeeded)
                {
                    if (result.Result.Errors is not null)
                    {
                        if (result.Result.Errors.Any(e => e.Description.Equals("A user with that username already exists", StringComparison.OrdinalIgnoreCase)))
                        {
                            return Results.Conflict(result.Result.Errors.Select(e => e.Description).ToList());
                        }
                        return Results.BadRequest(result.Result.Errors.Select(e => e.Description).ToList());
                    }
                    return Results.BadRequest(new { error = "Failed to create user" });
                }

                if (services.GetService<ControlApiAdminPostgresStore>() is { } pgAdmin
                    && services.GetService<ControlApiOpsAndRepoPostgresStore>() is { } pgOps)
                {
                    var u = result.User!;
                    await pgAdmin.UpsertUserAsync(new BusinessForge.ControlApi.Persistence.Models.ControlUserRecord
                    {
                        Id = u.Id,
                        Username = u.UserName ?? request.Username,
                        NormalizedUsername = u.NormalizedUserName ?? request.Username.ToUpperInvariant(),
                        PasswordHash = u.PasswordHash ?? string.Empty,
                        Role = role.ToString(),
                        DefaultWorkspaceId = workspaceId,
                        CreatedAt = u.CreatedAt,
                    }, cancellationToken);
                    await pgOps.UpsertMembershipAsync(workspaceId, u.Id, role.ToString(), cancellationToken);
                }

                var createdUser = result.User!;
                return Results.Created($"/api/users/{createdUser.Id}", new
                {
                    createdUser.Id,
                    createdUser.UserName,
                    createdUser.WorkspaceId,
                    Role = createdUser.Role.ToString(),
                    createdUser.CreatedAt,
                    createdUser.IsActive,
                });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException)
            {
                return Results.BadRequest(new { error = "Workspace not available" });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapPut("/api/users/{userId}/role", async (
            string userId,
            RoleRequest request,
            IdentityService identityService,
            WorkspaceAccessor workspaceAccessor,
            WorkspaceMembershipService membershipService,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                if (!Enum.IsDefined(typeof(BusinessForge.ControlApi.Auth.Models.Role), request.Role))
                {
                    return Results.BadRequest(new { error = "Invalid role" });
                }

                var newRole = Enum.Parse<BusinessForge.ControlApi.Auth.Models.Role>(request.Role);
                var pgAdmin = services.GetService<BusinessForge.ControlApi.Persistence.ControlApiAdminPostgresStore>();
                var pgUpdated = pgAdmin is not null
                    ? await pgAdmin.UpdateUserRoleAsync(workspaceId, userId, newRole.ToString(), cancellationToken)
                    : null;

                var user = await identityService.LoadUserByIdAsync(userId, cancellationToken);
                if (pgUpdated is null && (user is null || user.WorkspaceId != workspaceId))
                {
                    return Results.NotFound(new { error = "User not found in workspace" });
                }

                if (user is not null && user.WorkspaceId == workspaceId)
                {
                    await identityService.UpdateUserAsync(user.Id, new UpdateUserFields(Role: newRole), cancellationToken);
                    var membershipUpdate = await membershipService.UpdateRoleAsync(Guid.Parse(user.Id), newRole, cancellationToken);
                    if (!membershipUpdate.Succeeded)
                    {
                        return Results.Problem("The user's workspace membership could not be updated.");
                    }
                }

                return Results.Ok(new
                {
                    Id = pgUpdated?.Id ?? user!.Id,
                    UserName = pgUpdated?.Username ?? user!.UserName,
                    WorkspaceId = workspaceId,
                    Role = newRole.ToString(),
                    CreatedAt = pgUpdated?.CreatedAt ?? user!.CreatedAt,
                    IsActive = true,
                });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException)
            {
                return Results.NotFound(new { error = "User not found" });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);

        app.MapDelete("/api/users/{userId}", async (
            string userId,
            IdentityService identityService,
            WorkspaceAccessor workspaceAccessor,
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
                var pgAdmin = services.GetService<BusinessForge.ControlApi.Persistence.ControlApiAdminPostgresStore>();
                var pgDeleted = pgAdmin is not null && await pgAdmin.DeleteUserAsync(workspaceId, userId, cancellationToken);
                var user = await identityService.LoadUserByIdAsync(userId, cancellationToken);
                if (user is not null && user.WorkspaceId == workspaceId)
                {
                    await identityService.DeleteUserAsync(userId, cancellationToken);
                }
                else if (!pgDeleted)
                {
                    return Results.NotFound(new { error = "User not found in workspace" });
                }

                return Results.Ok(new { message = "User deleted" });
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException)
            {
                return Results.NotFound(new { error = "User not found" });
            }
        })
        .RequireAuthorization(PolicyClaims.RequireAdmin);
    }
}
