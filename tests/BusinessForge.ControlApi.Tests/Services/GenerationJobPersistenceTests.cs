using BusinessForge.Domain.ArchitectureProfiles;
using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class GenerationJobPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .Build();
    private readonly string _artifactRoot = Path.Combine(Path.GetTempPath(), "bf-generation-artifacts-" + Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Directory.CreateDirectory(_artifactRoot);
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        var available = db.Database.GetMigrations().ToArray();
        Assert.NotEmpty(available);
        Assert.Equal(available, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
        await db.Database.MigrateAsync();
        Assert.Equal(available, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        Directory.Delete(_artifactRoot, recursive: true);
    }

    [Fact]
    public async Task Concurrent_same_key_returns_one_job_and_changed_input_conflicts()
    {
        var workspaceId = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var db = CreateDbContext();
            return await CreateRegistry(db).CreateAsync(workspaceId, "request-1", "crm", "1.0", Digest("{\"schemaVersion\":\"1.0\"}"), "{\"schemaVersion\":\"1.0\"}");
        }));

        Assert.Equal(results[0].Job.Id, results[1].Job.Id);
        Assert.Single(results, item => item.Created);

        await using var changedInputDb = CreateDbContext();
        await Assert.ThrowsAsync<IdempotencyConflictException>(() =>
            CreateRegistry(changedInputDb).CreateAsync(workspaceId, "request-1", "billing", "1.0", Digest("{}"), "{}"));
        await using var changedVersionDb = CreateDbContext();
        await Assert.ThrowsAsync<IdempotencyConflictException>(() =>
            CreateRegistry(changedVersionDb).CreateAsync(workspaceId, "request-1", "crm", "2.0", Digest("{}"), "{}"));
    }

    [Fact]
    public async Task Same_idempotency_key_is_independent_in_each_workspace()
    {
        var firstWorkspace = Guid.NewGuid();
        var secondWorkspace = Guid.NewGuid();
        const string key = "shared-key";

        var jobs = await Task.WhenAll(new[] { firstWorkspace, secondWorkspace }.Select(async workspace =>
        {
            await using var db = CreateDbContext();
            return await CreateRegistry(db).CreateAsync(workspace, key, "crm", "1.0", Digest("{}"), "{}");
        }));

        Assert.All(jobs, job => Assert.True(job.Created));
        Assert.NotEqual(jobs[0].Job.Id, jobs[1].Job.Id);

        await using var readDb = CreateDbContext();
        var persisted = await readDb.GenerationJobs.Where(job => job.IdempotencyKey == key)
            .Select(job => job.WorkspaceId).ToArrayAsync();
        Assert.Equal(new[] { firstWorkspace, secondWorkspace }.Order(), persisted.Order());
        Assert.Null(await CreateRegistry(readDb).GetAsync(firstWorkspace, jobs[1].Job.Id));
        Assert.Null(await CreateRegistry(readDb).GetAsync(secondWorkspace, jobs[0].Job.Id));
    }

    [Fact]
    public async Task Artifacts_are_visible_only_through_their_workspace_job()
    {
        var workspaceId = Guid.NewGuid();
        await using var createDb = CreateDbContext();
        var created = await CreateRegistry(createDb).CreateAsync(workspaceId, "artifact-job", "crm", "1.0", Digest("{}"), "{}");
        var jobId = created.Job.Id;

        await using var claimDb = CreateDbContext();
        var claimed = await CreateRegistry(claimDb).ClaimNextAsync("worker-a");
        Assert.Equal(jobId, claimed!.Id);

        var input = await new GenerationArtifactStore(_artifactRoot).WriteAsync(workspaceId, jobId, "source", "src/Generated.cs",
            new MemoryStream(Encoding.UTF8.GetBytes("public sealed class Generated;")));
        await using var completeDb = CreateDbContext();
        await CreateRegistry(completeDb).CompleteAsync(jobId, "worker-a", claimed.AttemptCount, [input]);

        await using var readDb = CreateDbContext();
        var registry = CreateRegistry(readDb);
        var visible = await registry.GetAsync(workspaceId, jobId);
        var hidden = await registry.GetAsync(Guid.NewGuid(), jobId);
        var storedArtifact = Assert.Single(visible!.Artifacts);
        Assert.Null(hidden);
        Assert.Equal("Completed", visible.Status);

        var store = new GenerationArtifactStore(_artifactRoot);
        var verified = await store.OpenVerifiedReadAsync(workspaceId, storedArtifact);
        await using (verified.Content)
        using (var reader = new StreamReader(verified.Content))
            Assert.Equal("public sealed class Generated;", await reader.ReadToEndAsync());

        var artifactPath = Path.Combine(_artifactRoot, ".businessforge", "generation-artifacts", workspaceId.ToString("D"), jobId.ToString("D"), "src", "Generated.cs");
        await File.WriteAllTextAsync(artifactPath, "tampered");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.OpenVerifiedReadAsync(workspaceId, storedArtifact));
    }

    [Fact]
    public async Task Concurrent_claims_assign_each_pending_job_once()
    {
        await using var seed = CreateDbContext();
        var registry = CreateRegistry(seed);
        var workspaceId = Guid.NewGuid();
        var seeded = new List<Guid>();
        for (var i = 0; i < 8; i++)
        {
            var job = await registry.CreateAsync(workspaceId, $"request-{i}", "crm", "1.0", Digest("{}"), "{}");
            seeded.Add(job.Job.Id);
        }

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = CreateDbContext();
            return await CreateRegistry(db).ClaimNextAsync("worker");
        }));

        Assert.Equal(8, claims.Count(job => job is not null));
        Assert.Equal(seeded.Order(), claims.Select(job => job!.Id).Order());
        await using var verify = CreateDbContext();
        Assert.Null(await CreateRegistry(verify).ClaimNextAsync("worker"));
    }

    [Fact]
    public async Task Generation_job_pins_profile_and_toolchain_and_includes_them_in_idempotency()
    {
        var profile = new ArchitectureProfileCatalog().Resolve(
            ArchitectureProfileCatalog.SupportedProfileId,
            ArchitectureProfileCatalog.SupportedProfileVersion);
        var workspaceId = Guid.NewGuid();
        const string manifest = "{\"schemaVersion\":\"1.0\",\"project\":\"crm\"}";

        await using (var createDb = CreateDbContext())
        {
            var created = await CreateRegistry(createDb).CreateAsync(
                workspaceId, "profile-key", "crm", "1.0", Digest(manifest), manifest, profile);
            Assert.True(created.Created);
            Assert.Equal(profile.Id, created.Job.ArchitectureProfileId);
            Assert.Equal(profile.Version, created.Job.ArchitectureProfileVersion);
            Assert.Equal(profile.Snapshot, created.Job.ArchitectureProfileSnapshot);
            Assert.Equal(profile.Sha256, created.Job.ArchitectureProfileSha256);
            Assert.Equal(profile.ToolchainSnapshot, created.Job.ToolchainSnapshot);
            Assert.Equal(profile.ToolchainSha256, created.Job.ToolchainSha256);
        }

        await using (var replayDb = CreateDbContext())
        {
            var replay = await CreateRegistry(replayDb).CreateAsync(
                workspaceId, "profile-key", "crm", "1.0", Digest(manifest), manifest, profile);
            Assert.False(replay.Created);
        }

        var changedSnapshot = profile.ToolchainSnapshot + ";compiler-patch:2";
        var changedToolchain = profile with
        {
            ToolchainSnapshot = changedSnapshot,
            ToolchainSha256 = Digest(changedSnapshot)
        };
        await using var changedDb = CreateDbContext();
        await Assert.ThrowsAsync<IdempotencyConflictException>(() =>
            CreateRegistry(changedDb).CreateAsync(
                workspaceId, "profile-key", "crm", "1.0", Digest(manifest), manifest, changedToolchain));
    }

    private static string Digest(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

    [Fact]
    public async Task Rejects_manifest_snapshot_with_wrong_digest()
    {
        await using var db = CreateDbContext();
        await Assert.ThrowsAsync<ArgumentException>(() => CreateRegistry(db)
            .CreateAsync(Guid.NewGuid(), "bad-snapshot", "crm", "1.0", new string('a', 64), "{}"));
    }

    private GenerationJobRegistry CreateRegistry(MetadataDbContext db) =>
        new(db, new GenerationArtifactStore(_artifactRoot));

    private MetadataDbContext CreateDbContext() => new(new DbContextOptionsBuilder<MetadataDbContext>()
        .UseNpgsql(_postgres.GetConnectionString())
        .Options);
}
