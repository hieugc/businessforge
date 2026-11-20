using System.Text.RegularExpressions;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace BusinessForge.ControlApi.Auth.Endpoints;

/// <summary>
/// Request body for POST /api/auth/register.
/// </summary>
public sealed record RegisterRequest(string? Username, string? Password, string? Role);

/// <summary>
/// Response body for POST /api/auth/register.
/// </summary>
public sealed record RegisterResponse(string Id, string Username, string WorkspaceId, string Role);

/// <summary>
/// Request body for POST /api/auth/login.
/// </summary>
public sealed record LoginRequest(string Username, string Password);

/// <summary>
/// Response body for POST /api/auth/login.
/// </summary>
public sealed record LoginUserResponse(string Id, string? UserName, Guid WorkspaceId, string Role, DateTimeOffset CreatedAt, bool IsActive);

/// <summary>
/// Response body for POST /api/auth/login.
/// </summary>
public sealed record LoginResponse(string Token, LoginUserResponse User);

public static class AuthEndpoints
{
    private static readonly Regex UsernamePattern = new(@"^[a-zA-Z0-9_-]+$", RegexOptions.Compiled);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/auth/register", async (
            RegisterRequest request,
            IdentityService identityService,
            WorkspaceAccessor workspaceAccessor,
            CancellationToken cancellationToken) =>
        {
            // --- Validation ---
            if (string.IsNullOrWhiteSpace(request.Username)
                || request.Username.Length < 2
                || request.Username.Length > 64
                || !UsernamePattern.IsMatch(request.Username))
            {
                return Results.BadRequest(new
                {
                    error = "Username must be 2-64 characters and contain only letters, digits, underscores and hyphens."
                });
            }

            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            {
                return Results.BadRequest(new { error = "Password must be at least 6 characters." });
            }

            Role role;
            if (string.IsNullOrWhiteSpace(request.Role))
            {
                role = Role.Viewer;
            }
            else if (!int.TryParse(request.Role, out _)
                && Enum.TryParse(request.Role, ignoreCase: true, out Role parsed)
                && Enum.IsDefined(parsed))
            {
                role = parsed;
            }
            else
            {
                return Results.BadRequest(new { error = "Invalid role. Must be Viewer, Editor, or Admin." });
            }

            var workspaceId = workspaceAccessor.GetWorkspaceId();
            if (workspaceId is null)
            {
                return Results.BadRequest(new { error = "Cannot determine workspace for the calling user." });
            }

            var result = await identityService.CreateUserAsync(
                request.Username,
                request.Password,
                workspaceId.Value,
                role,
                cancellationToken);

            if (!result.Result.Succeeded)
            {
                var duplicate = result.Result.Errors.FirstOrDefault(e => e.Code == "DuplicateUserName");
                if (duplicate is not null)
                    return Results.Conflict(new { error = duplicate.Description });

                return Results.BadRequest(new
                {
                    error = result.Result.Errors.FirstOrDefault()?.Description ?? "Validation failed."
                });
            }

            var user = result.User!;
            var response = new RegisterResponse(
                user.Id,
                user.UserName ?? string.Empty,
                user.WorkspaceId.ToString(),
                Enum.GetName(typeof(Role), user.Role) ?? string.Empty);

            return Results.Created($"/api/auth/users/{user.Id}", response);
        })
        .RequireAuthorization(BusinessForge.ControlApi.Auth.Authorization.PolicyClaims.RequireAdmin);

        routes.MapPost("/api/auth/login", async (
            LoginRequest request,
            IdentityService identityService,
            TokenService tokenService,
            CancellationToken cancellationToken) =>
        {
            // --- Validation ---
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.Unauthorized();
            }

            // Find user by username (case-insensitive as per IdentityService)
            var normalizedUsername = request.Username.ToUpperInvariant();
            var user = await GetExistingUserAsync(identityService, normalizedUsername, cancellationToken);

            // Validate user exists and is active
            if (user is null || !user.IsActive)
            {
                return Results.Unauthorized();
            }

            // Verify password hash using FileUserPasswordStore
            var passwordStore = identityService.PasswordStore;
            var passwordResult = passwordStore.VerifyHashedPassword(user, request.Password);
            if (passwordResult == PasswordVerificationResult.Failed)
            {
                return Results.Unauthorized();
            }

            // Generate JWT token
            var token = await tokenService.GenerateTokenAsync(user, cancellationToken);

            // Return token and user info (without password hash)
            var response = new LoginResponse(token, new LoginUserResponse(
                user.Id,
                user.UserName,
                user.WorkspaceId,
                Enum.GetName(typeof(Role), user.Role) ?? string.Empty,
                user.CreatedAt,
                user.IsActive));
            return Results.Ok(response);
        });
    }

    private static async Task<User?> GetExistingUserAsync(
        IdentityService identityService,
        string normalizedUsername,
        CancellationToken cancellationToken)
    {
        // Find user by normalized username to get their ID
        var userStore = identityService.UserStore;
        return await userStore.FindByNameAsync(normalizedUsername, cancellationToken);
    }
}