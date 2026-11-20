using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.ControlApi.Workers;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class GenerationWorkerRuntimeTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-worker-" + Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Directory.CreateDirectory(_root);
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Expired_lease_is_reclaimed_and_stale_worker_cannot_finish()
    {
        var workspaceId = Guid.NewGuid();
        var options = new GenerationLeaseOptions(TimeSpan.FromMilliseconds(30), 3);
        await using (var createDb = CreateDb())
            await CreateRegistry(createDb, options).CreateAsync(workspaceId, "lease-job", "crm", "1.0", Digest("{}"), "{}");

        await using var firstDb = CreateDb();
        var first = await CreateRegistry(firstDb, options).ClaimNextAsync("worker-first");
        Assert.NotNull(first);
        await Task.Delay(60);

        await using var secondDb = CreateDb();
        var second = await CreateRegistry(secondDb, options).ClaimNextAsync("worker-second");
        Assert.NotNull(second);
        Assert.Equal(first!.Id, second!.Id);
        Assert.Equal(2, second.AttemptCount);

        await using var staleDb = CreateDb();
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateRegistry(staleDb, options)
            .CompleteAsync(first.Id, "worker-first", first.AttemptCount, []));

        await using var failDb = CreateDb();
        await CreateRegistry(failDb, options).FailAsync(second.Id, "worker-second", second.AttemptCount, "generation\u0000failure", "token=top-secret\u0000", default);
        var stored = await failDb.GenerationJobs.SingleAsync(item => item.Id == second.Id);
        Assert.Equal("Pending", stored.Status);
        Assert.Equal("generationfailure", stored.FailureCode);
        Assert.DoesNotContain("top-secret", stored.FailureDetail, StringComparison.Ordinal);

        await using var thirdDb = CreateDb();
        var third = await CreateRegistry(thirdDb, options).ClaimNextAsync("worker-third");
        Assert.NotNull(third);
        await using var finalDb = CreateDb();
        await CreateRegistry(finalDb, options).FailAsync(third!.Id, "worker-third", third.AttemptCount, "failure", "sensitive", default);
        var final = await finalDb.GenerationJobs.SingleAsync(item => item.Id == third.Id);
        Assert.Equal("Failed", final.Status);
        Assert.Equal("Generation attempt failed; see structured logs for the exception type.", final.FailureDetail);
    }

    [Fact]
    public async Task Expired_lease_at_attempt_limit_becomes_terminal_failure()
    {
        var workspaceId = Guid.NewGuid();
        var options = new GenerationLeaseOptions(TimeSpan.FromMilliseconds(30), 1);
        await using (var createDb = CreateDb())
            await CreateRegistry(createDb, options).CreateAsync(workspaceId, "exhausted-job", "crm", "1.0", Digest("{}"), "{}");

        await using (var claimDb = CreateDb())
            Assert.NotNull(await CreateRegistry(claimDb, options).ClaimNextAsync("worker-last"));
        await Task.Delay(60);

        await using var recoveryDb = CreateDb();
        Assert.Null(await CreateRegistry(recoveryDb, options).ClaimNextAsync("worker-recovery"));
        var job = await recoveryDb.GenerationJobs.SingleAsync(item => item.WorkspaceId == workspaceId);
        Assert.Equal("Failed", job.Status);
        Assert.Equal("LeaseExpired", job.FailureCode);
    }

    [Fact]
    public async Task Worker_activity_contains_job_identifiers_not_manifest_content()
    {
        var job = new GenerationJob
        {
            Id = Guid.NewGuid(),
            WorkspaceId = Guid.NewGuid(),
            AttemptCount = 1,
            ManifestSnapshot = "{\"secret\":\"never-tag-this\"}"
        };
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "BusinessForge.GenerationWorker",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                Assert.Equal(job.Id.ToString("D"), activity.GetTagItem("generation.job_id"));
                Assert.Equal(job.WorkspaceId.ToString("D"), activity.GetTagItem("generation.workspace_id"));
                Assert.Equal(1, activity.GetTagItem("generation.attempt"));
                Assert.DoesNotContain(activity.Tags, tag => tag.Value?.Contains("never-tag-this", StringComparison.Ordinal) == true);
            }
        };
        ActivitySource.AddActivityListener(listener);
        using var activity = GenerationWorker.StartJobActivity(job);
        Assert.NotNull(activity);
    }

    private GenerationJobRegistry CreateRegistry(MetadataDbContext db, GenerationLeaseOptions options) =>
        new(db, new GenerationArtifactStore(_root), options);

    private MetadataDbContext CreateDb() => new(new DbContextOptionsBuilder<MetadataDbContext>()
        .UseNpgsql(_postgres.GetConnectionString()).Options);

    private static string Digest(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
}
