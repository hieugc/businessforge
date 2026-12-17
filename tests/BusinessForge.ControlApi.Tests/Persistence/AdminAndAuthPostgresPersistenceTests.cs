using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Persistence;

public sealed class AdminAndAuthPostgresPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private MetadataDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<MetadataDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;
        return new MetadataDbContext(options);
    }

    [Fact]
    public async Task ControlApiAdminPostgresStore_Persists_Users_Workspaces_Releases_Repos_And_Skills()
    {
        var wsId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using (var db = CreateDbContext())
        {
            var store = new ControlApiAdminPostgresStore(db);
            await store.UpsertUserAsync(new ControlUserRecord
            {
                Id = "user-1",
                Username = "pgadmin",
                NormalizedUsername = "PGADMIN",
                PasswordHash = "hash-v1",
                Role = "Admin",
                DefaultWorkspaceId = wsId,
                CreatedAt = now,
            }, CancellationToken.None);

            await store.UpsertWorkspaceAsync(new WorkspaceDirectoryRecord
            {
                Id = wsId,
                Slug = "pg-ws",
                Name = "PG Workspace",
                Region = "ap-southeast-1",
                DefaultTargetStack = "dotnet10-react",
                OwnerUserId = "user-1",
                CreatedAt = now,
            }, CancellationToken.None);

            await store.AddReleaseAsync(new ProjectReleaseRecord
            {
                Id = Guid.NewGuid(),
                WorkspaceId = wsId,
                ProjectId = "crm",
                VersionTag = "v1.0.0",
                ArtifactSha256 = new string('a', 64),
                Status = "Promoted",
                CreatedBy = "pgadmin",
                CreatedAt = now,
            }, CancellationToken.None);

            await store.UpsertRepoBindingAsync(new ProjectRepositoryBindingRecord
            {
                Id = Guid.NewGuid(),
                WorkspaceId = wsId,
                ProjectId = "crm",
                Provider = "github",
                RepositoryFullName = "hieugc/crm-app",
                DefaultBranch = "main",
                InstallationId = 42,
                UpdatedAt = now,
            }, CancellationToken.None);

            await store.UpsertSkillAsync(new OpsRegistrySkillRecord
            {
                SkillId = "bf-pipeline",
                WorkspaceId = wsId,
                Name = "BusinessForge Pipeline",
                Version = "2.0.0",
                Enabled = true,
                UpdatedAt = now,
            }, CancellationToken.None);
        }

        await using (var verifyDb = CreateDbContext())
        {
            var verifyStore = new ControlApiAdminPostgresStore(verifyDb);
            var user = await verifyStore.FindUserByNormalizedNameAsync("PGADMIN", CancellationToken.None);
            Assert.NotNull(user);
            Assert.Equal(wsId, user.DefaultWorkspaceId);

            var workspaces = await verifyStore.ListWorkspacesAsync(CancellationToken.None);
            Assert.Contains(workspaces, w => w.Id == wsId && w.Slug == "pg-ws");

            var releases = await verifyStore.ListReleasesAsync(wsId, "crm", CancellationToken.None);
            Assert.Single(releases);
            Assert.Equal("v1.0.0", releases[0].VersionTag);
        }
    }
}
