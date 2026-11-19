using System;
using System.Security.Claims;
using System.Text;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Endpoints;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Projects;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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
builder.Services.AddSingleton<WorkspaceAccessor>();
builder.Services.AddSingleton(new ProjectRegistry(workspaceRoot));

// ---- Application ----------------------------------------------------------
var app = builder.Build();

// Seed bootstrap admin user and workspace if configured
await BootstrapSeeder.SeedBootstrapAdminAsync(app.Services);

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
});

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
});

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
});

app.Run();
