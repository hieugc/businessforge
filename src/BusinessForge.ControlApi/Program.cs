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
using BusinessForge.ControlApi.Projects;
using BusinessForge.ControlApi.Projects.Migrations;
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

                var workspaceClaim = context.Principal.FindFirst("workspace_id")?.Value;
                var roleClaim = context.Principal.FindFirst(ClaimTypes.Role)?.Value
                    ?? context.Principal.FindFirst("role")?.Value;
                if (!Guid.TryParse(workspaceClaim, out var workspaceGuid)
                    || !Enum.TryParse<Role>(roleClaim, out var tokenRole)
                    || !Enum.IsDefined(tokenRole))
                {
                    context.Fail("Invalid workspace or role claim");
                    return;
                }

                var membershipService = context.HttpContext.RequestServices.GetRequiredService<WorkspaceMembershipService>();
                var membership = await membershipService.GetUserMembershipAsync(userGuid, context.HttpContext.RequestAborted);
                var userStore = context.HttpContext.RequestServices.GetRequiredService<FileUserStore>();
                var user = await userStore.FindByIdAsync(userGuid.ToString(), context.HttpContext.RequestAborted);
                if (membership is null
                    || user is null
                    || !user.IsActive
                    || membership.WorkspaceId != workspaceGuid
                    || user.WorkspaceId != workspaceGuid
                    || membership.Role != tokenRole
                    || user.Role != tokenRole)
                {
                    context.Fail("User, workspace, or role is no longer active");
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
builder.Services.AddSingleton<ArchitectureProfileCatalog>();
builder.Services.AddSingleton(new WorkspaceMigrationWizard(workspaceRoot));
builder.Services.AddSingleton(new GenerationArtifactStore(workspaceRoot));
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource(GenerationWorker.ActivitySource.Name)
        .AddOtlpExporter());

var metadataConnectionString = builder.Configuration.GetConnectionString("Metadata");
if (!string.IsNullOrWhiteSpace(metadataConnectionString))
{
    builder.Services.AddDbContext<MetadataDbContext>(options => options.UseNpgsql(metadataConnectionString));
    builder.Services.AddScoped<GenerationJobRegistry>();
    builder.Services.AddScoped<ProjectRevisionStore>();
    if (builder.Configuration.GetValue<bool>("Generation:EnableStarterExecutor"))
    {
        var generatorRoot = builder.Configuration["Generation:TrustedRepositoryRoot"]
            ?? throw new InvalidOperationException("Generation:TrustedRepositoryRoot is required.");
        var pythonExecutable = builder.Configuration["Generation:PythonExecutable"]
            ?? throw new InvalidOperationException("Generation:PythonExecutable is required.");
        builder.Services.AddSingleton<IGenerationExecutor>(services =>
            new ApplicationStarterGenerationExecutor(
                services.GetRequiredService<GenerationArtifactStore>(), generatorRoot, pythonExecutable));
    }
    else
    {
        builder.Services.AddSingleton<IGenerationExecutor, PinnedManifestGenerationExecutor>();
    }
    builder.Services.AddHostedService<GenerationWorker>();
}

// ---- Application ----------------------------------------------------------
var app = builder.Build();

if (args.Contains("--migrate-metadata", StringComparer.Ordinal))
{
    if (string.IsNullOrWhiteSpace(metadataConnectionString))
        throw new InvalidOperationException("ConnectionStrings:Metadata is required for --migrate-metadata.");
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<MetadataDbContext>().Database.MigrateAsync();
    return;
}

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

app.MapPost("/api/projects/{projectId}/generation-jobs", async (
    string projectId,
    HttpRequest request,
    CreateGenerationJobRequest body,
    ProjectRegistry projects,
    ArchitectureProfileCatalog profileCatalog,
    [FromServices] ProjectRevisionStore revisions,
    [FromServices] GenerationJobRegistry jobs,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
    try
    {
        var settings = await projects.GetSettingsForGenerationAsync(workspaceId, projectId, cancellationToken);
        if (settings is null)
            return Results.NotFound();
        var profile = profileCatalog.Resolve(settings.ArchitectureProfileId, settings.ArchitectureProfileVersion);
        var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
        ManifestSnapshot? snapshot;
        if (head is null)
        {
            snapshot = await projects.GetManifestSnapshotAsync(workspaceId, projectId, cancellationToken);
        }
        else
        {
            ProjectRegistry.ValidateManifestSnapshot(projectId, head.CanonicalSnapshot);
            using var revisionDocument = JsonDocument.Parse(head.CanonicalSnapshot);
            snapshot = new ManifestSnapshot(
                revisionDocument.RootElement.GetProperty("schemaVersion").GetString()!,
                head.Digest,
                head.CanonicalSnapshot);
        }
        if (snapshot is null)
            return Results.NotFound();
        if (!string.Equals(snapshot.Version, body.ManifestVersion, StringComparison.Ordinal)
            || !string.Equals(snapshot.Sha256, body.ManifestSha256, StringComparison.OrdinalIgnoreCase))
            return Results.UnprocessableEntity(new { error = "Manifest version or digest does not match the current project artifact." });
        if (!request.Headers.TryGetValue("Idempotency-Key", out var key) || key.Count != 1)
            return Results.BadRequest(new { error = "A single Idempotency-Key header is required." });
        var (job, created) = await jobs.CreateAsync(workspaceId, key[0]!, projectId, snapshot.Version, snapshot.Sha256, snapshot.Content, profile, cancellationToken);
        var location = $"/api/generation-jobs/{job.Id:D}";
        return created
            ? Results.Accepted(location, GenerationJobResponse.From(job))
            : Results.Ok(GenerationJobResponse.From(job));
    }
    catch (IdempotencyConflictException)
    {
        return Results.Conflict(new { error = "Idempotency-Key was already used for a different request." });
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
    catch (InvalidOperationException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
})
.RequireAuthorization(PolicyClaims.RequireEditor);

app.MapGet("/api/generation-jobs/{jobId:guid}", async (
    Guid jobId,
    [FromServices] GenerationJobRegistry jobs,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    var job = await jobs.GetAsync(workspaceAccessor.GetRequiredWorkspaceId(), jobId, cancellationToken);
    return job is null ? Results.NotFound() : Results.Ok(GenerationJobResponse.From(job));
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapGet("/api/generation-jobs/{jobId:guid}/artifacts/{artifactId:guid}", async (
    Guid jobId,
    Guid artifactId,
    [FromServices] GenerationJobRegistry jobs,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    var artifact = await jobs.GetArtifactAsync(
        workspaceAccessor.GetRequiredWorkspaceId(), jobId, artifactId, cancellationToken);
    return artifact is null
        ? Results.NotFound()
        : Results.Ok(new GenerationArtifactResponse(artifact.Id, artifact.Kind, artifact.RelativePath, artifact.Sha256, artifact.SizeBytes));
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapGet("/api/generation-jobs/{jobId:guid}/artifacts/{artifactId:guid}/content", async (
    Guid jobId,
    Guid artifactId,
    [FromServices] GenerationJobRegistry jobs,
    GenerationArtifactStore artifactStore,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
    var artifact = await jobs.GetArtifactAsync(workspaceId, jobId, artifactId, cancellationToken);
    if (artifact is null)
        return Results.NotFound();
    try
    {
        var file = await artifactStore.OpenVerifiedReadAsync(workspaceId, artifact, cancellationToken);
        return Results.File(file.Content, file.ContentType, fileDownloadName: Path.GetFileName(artifact.RelativePath));
    }
    catch (IOException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
    catch (InvalidDataException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapGet("/api/auth/me",
 (ClaimsPrincipal user) =>
{
    var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
    var workspaceId = user.FindFirst("workspace_id")?.Value;
    var role = user.FindFirst(ClaimTypes.Role)?.Value
        ?? user.FindFirst("role")?.Value;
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

app.MapGet("/api/projects/{projectId}/manifest", async (
    string projectId,
    ProjectRegistry projects,
    [FromServices] ProjectRevisionStore revisions,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
        if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
            return Results.NotFound();
        var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
        if (head is not null)
        {
            ProjectRegistry.ValidateManifestSnapshot(projectId, head.CanonicalSnapshot);
            using var document = JsonDocument.Parse(head.CanonicalSnapshot);
            return Results.Ok(new ProjectManifestResponse(
                projectId, document.RootElement.GetProperty("schemaVersion").GetString()!,
                head.Id, head.Digest, head.CanonicalSnapshot));
        }
        var snapshot = await projects.GetManifestSnapshotAsync(workspaceId, projectId, cancellationToken);
        return snapshot is null
            ? Results.NotFound()
            : Results.Ok(new ProjectManifestResponse(projectId, snapshot.Version, null, snapshot.Sha256, snapshot.Content));
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapGet("/api/projects/{projectId}/revisions/head", async (
    string projectId,
    ProjectRegistry projects,
    [FromServices] ProjectRevisionStore revisions,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
        if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
            return Results.NotFound();
        var head = await revisions.GetHeadAsync(workspaceId, projectId, cancellationToken);
        return head is null ? Results.NoContent() : Results.Ok(head);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization(PolicyClaims.RequireViewer);

app.MapPost("/api/projects/{projectId}/revisions", async (
    string projectId,
    CommitProjectRevisionRequest request,
    ProjectRegistry projects,
    [FromServices] ProjectRevisionStore revisions,
    WorkspaceAccessor workspaceAccessor,
    CancellationToken cancellationToken) =>
{
    try
    {
        var workspaceId = workspaceAccessor.GetRequiredWorkspaceId();
        if (await projects.GetAsync(workspaceId, projectId, cancellationToken) is null)
            return Results.NotFound();
        ProjectRegistry.ValidateManifestSnapshot(projectId, request.CanonicalSnapshot);
        var revision = await revisions.CommitAsync(
            workspaceId,
            projectId,
            request.BaseRevisionId,
            request.CanonicalSnapshot,
            request.Digest,
            cancellationToken);
        return Results.Created($"/api/projects/{projectId}/revisions/{revision.Id}", revision);
    }
    catch (RevisionConflictException exception)
    {
        return Results.Conflict(new { code = "REVISION_CONFLICT", error = exception.Message });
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
    WorkspaceMembershipService membershipService,
    CancellationToken cancellationToken) =>
{
    try
    {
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

        var newRole = Enum.Parse<BusinessForge.ControlApi.Auth.Models.Role>(request.Role);
        var updated = await identityService.UpdateUserAsync(user.Id, new UpdateUserFields(Role: newRole), cancellationToken);
        var membershipUpdate = await membershipService.UpdateRoleAsync(Guid.Parse(user.Id), newRole, cancellationToken);
        if (!membershipUpdate.Succeeded)
        {
            return Results.Problem("The user's workspace membership could not be updated.");
        }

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

public sealed record CreateGenerationJobRequest(string ManifestVersion, string ManifestSha256);
public sealed record ProjectManifestResponse(
    string ProjectId, string SchemaVersion, Guid? RevisionId, string Digest, string CanonicalSnapshot);

public sealed record GenerationArtifactResponse(Guid Id, string Kind, string RelativePath, string Sha256, long SizeBytes);
public sealed record GenerationJobResponse(Guid Id, string Status, string ProjectId, string ManifestVersion, string ManifestSha256,
    int AttemptCount, DateTimeOffset CreatedAt, DateTimeOffset? ClaimedAt, DateTimeOffset? CompletedAt,
    IReadOnlyList<GenerationArtifactResponse> ArtifactRefs)
{
    public string? ArchitectureProfileId { get; init; }
    public string? ArchitectureProfileVersion { get; init; }
    public string? ArchitectureProfileSha256 { get; init; }
    public string? ToolchainSha256 { get; init; }

    public static GenerationJobResponse From(BusinessForge.ControlApi.Persistence.Models.GenerationJob job) => new(
        job.Id, job.Status, job.ProjectId, job.ManifestVersion, job.ManifestSha256, job.AttemptCount, job.CreatedAt,
        job.ClaimedAt, job.CompletedAt,
        job.Artifacts.Select(item => new GenerationArtifactResponse(item.Id, item.Kind, item.RelativePath, item.Sha256, item.SizeBytes)).ToList())
    {
        ArchitectureProfileId = job.ArchitectureProfileId,
        ArchitectureProfileVersion = job.ArchitectureProfileVersion,
        ArchitectureProfileSha256 = job.ArchitectureProfileSha256,
        ToolchainSha256 = job.ToolchainSha256
    };
}
