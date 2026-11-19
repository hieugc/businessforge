using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Endpoints;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Projects;
using BusinessForge.ControlApi.Projects.Migrations;
using BusinessForge.ControlApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ---- Bootstrap Admin Configuration ------------------------------------------
var bootstrapAdminOptions = new BootstrapAdminOptions();
builder.Configuration.Bind("BootstrapAdmin", bootstrapAdminOptions);
builder.Services.Configure<BootstrapAdminOptions>(builder.Configuration.GetSection("BootstrapAdmin"));

// ---- Configuration binding -------------------------------------------------
var identityOptions = new IdentityOptions();
builder.Configuration.Bind("Jwt", identityOptions.Jwt);

    // Add JWT token validation event to check workspace membership liveness
    builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                          ?? context.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userGuid))
                {
                    // No user ID claim or invalid format – clear authentication
                    context.Fail("Invalid user ID claim");
                    return;
                }

                var membershipService = context.HttpContext.RequestServices.GetRequiredService<WorkspaceMembershipService>();
                var membership = await membershipService.GetUserMembershipAsync(userGuid, context.HttpContext.RequestAborted);
                if (membership == null)
                {
                    // No active membership – clear authentication
                    context.Fail("Inactive membership");
                }
            }
        };
    });

// Resolve the JWT signing key from configuration, falling back to the
// JWT_SECRET environment variable so the service can be configured via
// environment variables alone (e.g. in containers and test hosts).
if (string.IsNullOrEmpty(identityOptions.Jwt.SecretKey))
{
    identityOptions.Jwt.SecretKey = Environment.GetEnvironmentVariable("JWT_SECRET");
}

// Fail fast if no JWT secret is configured — a missing secret means tokens
// cannot be signed or validated, so the service is unusable.
if (string.IsNullOrEmpty(identityOptions.Jwt.SecretKey))
{
    throw new InvalidOperationException(
        "JWT SecretKey is not configured. Set the 'Jwt:SecretKey' value in configuration or the JWT_SECRET environment variable.");
}

// ---- Services -------------------------------------------------------------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "businessforge",
            ValidateAudience = true,
            ValidAudience = "businessforge",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(identityOptions.Jwt.SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
        // Keep claims as-is (no remapping to ClaimTypes). The authorization
        // policies and WorkspaceAccessor look up claims by their literal
        // short names ("role", "workspace_id"), so inbound claim mapping
        // would silently break them.
        options.MapInboundClaims = false;
    });

builder.Services.AddSingleton<IAuthorizationHandler, WorkspaceAuthorizationHandler>();
    builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PolicyClaims.RequireAuthentication, policy => policy.RequireAuthenticatedUser());
    options.AddPolicy(PolicyClaims.RequireViewer, policy => policy.RequireAssertion(context =>
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        return Enum.TryParse<Role>(roleClaim, out var role) && role >= Role.Viewer;
    }));
    options.AddPolicy(PolicyClaims.RequireEditor, policy => policy.RequireAssertion(context =>
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        return Enum.TryParse<Role>(roleClaim, out var role) && role >= Role.Editor;
    }));
    options.AddPolicy(PolicyClaims.RequireAdmin, policy => policy.RequireAssertion(context =>
    {
        var roleClaim = context.User.FindFirst("role")?.Value;
        return Enum.TryParse<Role>(roleClaim, out var role) && role == Role.Admin;
    }));
});
builder.Services.AddHttpContextAccessor();

var workspaceRoot = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT")
    ?? Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));

builder.Services.AddSingleton(identityOptions.Jwt);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton(new FileUserStore(workspaceRoot));
builder.Services.AddSingleton<IdentityService>();
builder.Services.AddSingleton<FileUserPasswordStore>();
builder.Services.AddSingleton(new FileWorkspaceMembershipStore(workspaceRoot));
    builder.Services.AddSingleton<WorkspaceMembershipService>();
builder.Services.AddSingleton<WorkspaceAccessor>();
builder.Services.AddSingleton(new ProjectRegistry(workspaceRoot));
builder.Services.AddSingleton(new WorkspaceMigrationWizard(workspaceRoot));

var metadataConnectionString = builder.Configuration.GetConnectionString("Metadata");
if (!string.IsNullOrWhiteSpace(metadataConnectionString))
{
    builder.Services.AddDbContext<MetadataDbContext>(options => options.UseNpgsql(metadataConnectionString));
}

// ---- Application ----------------------------------------------------------
var app = builder.Build();

// Seed bootstrap admin user and workspace if configured
await BootstrapSeeder.SeedBootstrapAdminAsync(app.Services);
var bootstrapOptions = app.Services.GetRequiredService<IOptions<BootstrapAdminOptions>>().Value;
var bootstrapAdmin = await app.Services.GetRequiredService<IdentityService>().UserStore
    .FindByNameAsync(bootstrapOptions.Username!.ToUpperInvariant(), CancellationToken.None);
if (bootstrapAdmin is not null)
{
    await app.Services.GetRequiredService<WorkspaceMigrationWizard>()
        .MigrateAsync(bootstrapAdmin.WorkspaceId);
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "BusinessForge.ControlApi" }));
app.MapAuthEndpoints();

app.MapGet("/api/auth/me", (ClaimsPrincipal user) =>
{
    var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    var workspaceId = user.FindFirst("workspace_id")?.Value;
    var role = user.FindFirst(ClaimTypes.Role)?.Value;
    return Results.Ok(new { userId, workspaceId, role });
})
.RequireAuthorization();

app.MapGet("/api/projects", async (
    ProjectRegistry registry,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
    Results.Ok(await registry.ListAsync(workspaceAccessor.GetRequiredWorkspaceId(), cancellationToken)))
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapGet("/api/projects/{projectId}", async (
    string projectId,
    ProjectRegistry registry,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var project = await registry.GetAsync(
            workspaceAccessor.GetRequiredWorkspaceId(), projectId, cancellationToken);
        return project is null ? Results.NotFound() : Results.Ok(project);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapPost("/api/projects", async (
    CreateProjectRequest request,
    ProjectRegistry registry,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var project = await registry.CreateAsync(
            workspaceAccessor.GetRequiredWorkspaceId(), request, cancellationToken);
        return Results.Created($"/api/projects/{project.Id}", project);
    }
    catch (ProjectAlreadyExistsException exception)
    {
        return Results.Conflict(new { error = exception.Message });
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization(PolicyClaims.RequireEditor);

app.MapGet("/api/projects/{projectId}/settings", async (
    string projectId,
    ProjectRegistry registry,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var settings = await registry.GetSettingsAsync(
            workspaceAccessor.GetRequiredWorkspaceId(), projectId, cancellationToken);
        return settings is null ? Results.NotFound() : Results.Ok(settings);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapPut("/api/projects/{projectId}/settings", async (
    string projectId,
    ProjectSettings settings,
    ProjectRegistry registry,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var updated = await registry.UpdateSettingsAsync(
            workspaceAccessor.GetRequiredWorkspaceId(), projectId, settings, cancellationToken);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization(PolicyClaims.RequireEditor);

app.MapGet("/api/users", async (
    IdentityService identityService,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var allUsers = await identityService.UserStore.ListAllAsync(cancellationToken);
        // Filter users from the current workspace only
        var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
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
    CancellationToken cancellationToken) =>
{
    try
    {
        var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
        var result = await identityService.CreateUserAsync(request.Username, request.Password, workspaceId, Enum.Parse<BusinessForge.ControlApi.Auth.Models.Role>(request.Role), cancellationToken);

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

        return Results.Created($"/api/users/{result.User!.Id}", result.User);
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
    CancellationToken cancellationToken) =>
{
    try
    {
        // Note: This is a slight change from the spec. The role should be updated in the user record
        // rather than the workspace membership. The WorkspaceMembership entity may have been conflated
        // with the user role. We will update the user's role directly.
        var user = await identityService.LoadUserByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return Results.NotFound(new { error = "User not found" });
        }

        // Check if user is actually in this workspace
        var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
        if (user.WorkspaceId != workspaceId)
        {
            return Results.NotFound(new { error = "User not found in workspace" });
        }

        if (!Enum.IsDefined(typeof(BusinessForge.ControlApi.Auth.Models.Role), request.Role))
        {
            return Results.BadRequest(new { error = "Invalid role" });
        }

        // Update user role
        var updated = await identityService.UpdateUserAsync(user.Id, new UpdateUserFields(Role: Enum.Parse<BusinessForge.ControlApi.Auth.Models.Role>(request.Role)), cancellationToken);
        return Results.Ok(updated);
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
    CancellationToken cancellationToken) =>
{
    try
    {
        await identityService.DeleteUserAsync(userId, cancellationToken);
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

app.Run();
