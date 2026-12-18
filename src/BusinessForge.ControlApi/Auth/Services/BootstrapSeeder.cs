using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.Extensions.Options;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
    /// Seeds bootstrap admin user and workspace at startup from configuration.
    /// Idempotent: skips creation if user already exists.
    /// </summary>
    public static class BootstrapSeeder
    {
        /// <summary>
        /// Seeds the bootstrap admin user and workspace if they do not already exist.
        /// Fails fast if required configuration is missing.
        /// </summary>
        public static async Task SeedBootstrapAdminAsync(IServiceProvider serviceProvider, ILogger logger = null)
        {
            var config = serviceProvider.GetRequiredService<IConfiguration>();
            var options = serviceProvider.GetRequiredService<IOptions<BootstrapAdminOptions>>().Value;
            var identityService = serviceProvider.GetRequiredService<IdentityService>();

            // Fail fast if any required field is missing
            if (string.IsNullOrWhiteSpace(options.Username) ||
                string.IsNullOrWhiteSpace(options.Password) ||
                string.IsNullOrWhiteSpace(options.WorkspaceName))
            {
                throw new InvalidOperationException(
                    "BootstrapAdmin configuration is incomplete. " +
                    "Please provide Username, Password, and WorkspaceName in the BootstrapAdmin section of appsettings.json.");
            }

            logger?.LogInformation("Checking for existing bootstrap admin user '{0} ...", options.Username);

            // Check if admin user already exists (case-insensitive lookup across all workspaces)
            var existing = await identityService.UserStore.FindByNameAsync(options.Username, CancellationToken.None);
            if (existing is not null)
            {
                await SyncBootstrapToPostgresAsync(serviceProvider, existing, options.WorkspaceName, logger);
                logger?.LogInformation("Bootstrap admin user '{0}' already exists. Skipping seeding.", options.Username);
                return;
            }

            logger?.LogInformation("Creating bootstrap admin user '{0}' with workspace '{1} ...", options.Username, options.WorkspaceName);

            try
            {
                // Resolve workspace ID from configuration or generate a new one
                Guid workspaceId;
                if (!string.IsNullOrWhiteSpace(options.WorkspaceId) && Guid.TryParse(options.WorkspaceId, out var parsedId))
                {
                    workspaceId = parsedId;
                }
                else
                {
                    // Generate a new GUID for the workspace. This is safe because seeding is idempotent –
                    // if the admin already exists, this block is skipped.
                    workspaceId = Guid.NewGuid();
                }

                // Ensure the workspace directory exists for future project storage
                var workspaceRoot = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT")
                    ?? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".."));
                var workspaceDir = Path.Combine(workspaceRoot, ".businessforge", "workspaces", workspaceId.ToString("D"));
                Directory.CreateDirectory(workspaceDir);

                // Persist workspace metadata so the workspace name is discoverable
                var workspaceMetaPath = Path.Combine(workspaceDir, "workspace.json");
                var workspaceMeta = new
                {
                    id = workspaceId,
                    name = options.WorkspaceName,
                    created_at = DateTimeOffset.UtcNow
                };
                await File.WriteAllTextAsync(
                    workspaceMetaPath,
                    JsonSerializer.Serialize(workspaceMeta, new JsonSerializerOptions { WriteIndented = true }),
                    CancellationToken.None);

                logger?.LogInformation("Bootstrap workspace '{0}' (ID: {1}) ensured.", options.WorkspaceName, workspaceId);

                // Create the admin user (this also creates the workspace membership)
                var created = await identityService.CreateUserAsync(
                    username: options.Username,
                    password: options.Password,
                    workspaceId: workspaceId,
                    role: Role.Admin,
                    cancellationToken: CancellationToken.None);

                if (created.User is not null)
                {
                    await SyncBootstrapToPostgresAsync(serviceProvider, created.User, options.WorkspaceName, logger);
                }

                logger?.LogInformation("Bootstrap admin user '{0}' created successfully.", options.Username);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to create bootstrap admin user '{0}'.", options.Username);
                throw new InvalidOperationException($"Failed to create bootstrap admin user: {ex.Message}", ex);
            }
        }

        private static async Task SyncBootstrapToPostgresAsync(
            IServiceProvider serviceProvider,
            User adminUser,
            string workspaceName,
            ILogger? logger)
        {
            await using var scope = serviceProvider.CreateAsyncScope();
            var pgAdmin = scope.ServiceProvider.GetService<ControlApiAdminPostgresStore>();
            var pgOps = scope.ServiceProvider.GetService<ControlApiOpsAndRepoPostgresStore>();
            if (pgAdmin is null || pgOps is null) return;

            try
            {
                await pgAdmin.UpsertUserAsync(new ControlUserRecord
                {
                    Id = adminUser.Id,
                    Username = adminUser.UserName ?? "admin",
                    NormalizedUsername = adminUser.NormalizedUserName ?? "ADMIN",
                    PasswordHash = adminUser.PasswordHash ?? string.Empty,
                    Role = adminUser.Role.ToString(),
                    DefaultWorkspaceId = adminUser.WorkspaceId,
                    CreatedAt = adminUser.CreatedAt,
                }, CancellationToken.None);
                await pgAdmin.UpsertWorkspaceAsync(new WorkspaceDirectoryRecord
                {
                    Id = adminUser.WorkspaceId,
                    Slug = workspaceName.Trim().ToLowerInvariant().Replace(' ', '-'),
                    Name = workspaceName,
                    Region = "local",
                    DefaultTargetStack = "dotnet10-react",
                    OwnerUserId = adminUser.Id,
                    CreatedAt = adminUser.CreatedAt,
                }, CancellationToken.None);
                await pgOps.UpsertMembershipAsync(adminUser.WorkspaceId, adminUser.Id, adminUser.Role.ToString(), CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Skipping PostgreSQL bootstrap sync because Metadata database is not yet migrated.");
            }
        }
    }
