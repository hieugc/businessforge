using BusinessForge.Application.Features.Projects.Validate;
using BusinessForge.Infrastructure.Validation;
using BusinessForge.ControlApi.Composition;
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
using BusinessForge.ControlApi.Endpoints;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using BusinessForge.Infrastructure.Persistence.Testing;
using BusinessForge.Infrastructure.Persistence.Projects.Migrations;
using BusinessForge.Application.Abstractions.Git;
using BusinessForge.ControlApi.GitHub;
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
builder.Services.AddSingleton<BusinessForge.ModelGen.Execution.IFlowRuntimeExecutor, BusinessForge.ModelGen.Execution.FlowRuntimeExecutor>();
builder.Services.AddSingleton(new FileUserStore(workspaceRoot));
builder.Services.AddSingleton<IdentityService>();
builder.Services.AddSingleton<FileUserPasswordStore>();
builder.Services.AddSingleton(new FileWorkspaceMembershipStore(workspaceRoot));
    builder.Services.AddSingleton<WorkspaceMembershipService>();
    builder.Services.AddSingleton<IWorkspaceAssignmentEligibility, WorkspaceAssignmentEligibility>();
builder.Services.AddSingleton<WorkspaceAccessor>();
builder.Services.AddSingleton(new ProjectRegistry(workspaceRoot));
builder.Services.AddSingleton(new ProjectRepositoryBindingStore(workspaceRoot));
builder.Services.AddSingleton(GitHubAppOptions.FromConfiguration(builder.Configuration));
builder.Services.AddHttpClient<GitHubAppHttpClient>();
builder.Services.AddSingleton<IGitHubInstallationClient>(sp => sp.GetRequiredService<GitHubAppHttpClient>());
builder.Services.AddSingleton<IGitHubRepositoryClient>(sp => sp.GetRequiredService<GitHubAppHttpClient>());
builder.Services.AddSingleton<IInstallationConnectionPort, InstallationConnectionService>();
builder.Services.AddSingleton<IRepositoryBindingPort, RepositoryBindingService>();
builder.Services.AddSingleton(new WorkspaceDirectoryStore(workspaceRoot));
builder.Services.AddSingleton(new ProjectReleaseStore(workspaceRoot));
builder.Services.AddSingleton(new OpsRegistryStore(workspaceRoot));
builder.Services.AddSingleton<ArchitectureProfileCatalog>();
builder.Services.AddSingleton(new WorkspaceMigrationWizard(workspaceRoot));
builder.Services.AddSingleton(new GenerationArtifactStore(workspaceRoot));
builder.Services.AddControlApiSecurityHardening(builder.Configuration);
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
    builder.Services.AddScoped<AgentWorkbenchStore>();
    builder.Services.AddScoped<AgentEvaluationStore>();
    builder.Services.AddScoped<OperationsEcosystemStore>();
    builder.Services.AddScoped<ControlApiAdminPostgresStore>();
    builder.Services.AddScoped<ControlApiOpsAndRepoPostgresStore>();
    builder.Services.AddHttpClient<BusinessForge.ControlApi.Services.ILlmProviderClient, BusinessForge.ControlApi.Services.HttpLlmProviderClient>();
    builder.Services.AddScoped<BusinessForge.ControlApi.Services.LiveBenchmarkRunner>();
    builder.Services.AddScoped<IAcceptanceRevisionResolver, StoredAcceptanceRevisionResolver>();
    builder.Services.AddScoped<AcceptanceCaseService>();
    builder.Services.AddSingleton(new AcceptanceCaseDirectory(Path.Combine(workspaceRoot, ".businessforge", "acceptance-cases")));
    builder.Services.AddScoped<IRevisionApprovalWriter, ProjectRevisionApprovalStore>();
    builder.Services.AddSingleton<IRevisionPermissionReader, ModelGenRevisionPermissionReader>();
    builder.Services.AddSingleton<IProjectRevisionValidator, ModelGenProjectRevisionValidator>();
    if (builder.Configuration.GetValue<bool>("Generation:EnableStarterExecutor"))
    {
        var generatorRoot = builder.Configuration["Generation:TrustedRepositoryRoot"]
            ?? throw new InvalidOperationException("Generation:TrustedRepositoryRoot is required.");
        builder.Services.AddSingleton<IGenerationExecutor>(services =>
            new ApplicationStarterGenerationExecutor(
                services.GetRequiredService<GenerationArtifactStore>(), generatorRoot));
    }
    else
    {
        builder.Services.AddSingleton<IGenerationExecutor, PinnedManifestGenerationExecutor>();
    }
    builder.Services.AddHostedService<GenerationWorker>();
}

// ---- Application ----------------------------------------------------------
builder.AddNativeTemplateCatalog();
builder.AddDevelopmentApiDocs();
var migrateDomainJobs = args.Contains(DomainJobComposition.MigrationArgument, StringComparer.Ordinal);
builder.AddDomainJobRuntime(migrateDomainJobs);
var app = builder.Build();

if (migrateDomainJobs)
{
    await app.MigrateDomainJobRuntimeAsync();
    return;
}

if (args.Contains(TemplateCatalogModule.MigrationArgument, StringComparer.Ordinal))
{
    await app.MigrateSharedTemplateCatalogAsync();
    return;
}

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

app.UseAuthProblemResponses();
app.UseAuthentication();
app.UseAuthorization();
app.UseControlApiSecurityHardening();
app.MapControlApiRoutes();
app.MapFlowEndpoints();
app.UseDevelopmentApiDocs();
app.Run();
