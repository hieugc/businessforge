using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class RevisionToGenerationProvenanceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly string _artifactRoot = Path.Combine(Path.GetTempPath(), "bf-provenance-" + Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Directory.CreateDirectory(_artifactRoot);
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        Directory.Delete(_artifactRoot, recursive: true);
    }

    [Fact]
    public async Task Job_pins_revision_id_and_ignores_subsequent_revision_edits()
    {
        var workspaceId = Guid.NewGuid();
        const string rev1Snapshot = "{\"schemaVersion\":\"1.0\",\"project\":\"cust\",\"version\":1}";
        const string rev2Snapshot = "{\"schemaVersion\":\"1.0\",\"project\":\"cust\",\"version\":2}";

        Guid rev1Id;
        Guid jobId;
        await using (var db = CreateDbContext())
        {
            var rev1 = new ProjectRevision
            {
                WorkspaceId = workspaceId,
                ProjectId = "cust",
                BaseRevisionKey = "ROOT",
                Digest = Digest(rev1Snapshot),
                CanonicalSnapshot = rev1Snapshot
            };
            db.ProjectRevisions.Add(rev1);
            await db.SaveChangesAsync();
            rev1Id = rev1.Id;

            var registry = CreateRegistry(db);
            var (job, created) = await registry.CreateAsync(
                workspaceId, "rev-job-1", "cust", "1.0", rev1.Digest, rev1Snapshot, rev1.Id);
            Assert.True(created);
            jobId = job.Id;
            Assert.Equal(rev1Id, job.RevisionId);

            // Save a second revision after enqueueing job 1
            var rev2 = new ProjectRevision
            {
                WorkspaceId = workspaceId,
                ProjectId = "cust",
                ParentRevisionId = rev1Id,
                BaseRevisionKey = rev1Id.ToString("N"),
                Digest = Digest(rev2Snapshot),
                CanonicalSnapshot = rev2Snapshot
            };
            db.ProjectRevisions.Add(rev2);
            await db.SaveChangesAsync();
        }

        await using var verifyDb = CreateDbContext();
        var stored = await CreateRegistry(verifyDb).GetAsync(workspaceId, jobId);
        Assert.NotNull(stored);
        Assert.Equal(rev1Id, stored!.RevisionId);
        Assert.Equal(Digest(rev1Snapshot), stored.ManifestSha256);
        Assert.Equal(rev1Snapshot, stored.ManifestSnapshot);
    }

    [Fact]
    public async Task Retry_and_crash_recovery_record_execution_history_without_duplicate_artifacts()
    {
        var workspaceId = Guid.NewGuid();
        var options = new GenerationLeaseOptions(TimeSpan.FromMilliseconds(40), 3);
        const string snapshot = "{\"schemaVersion\":\"1.0\",\"project\":\"cust\"}";

        Guid jobId;
        await using (var db = CreateDbContext())
        {
            var rev = new ProjectRevision
            {
                WorkspaceId = workspaceId,
                ProjectId = "cust",
                BaseRevisionKey = "ROOT",
                Digest = Digest(snapshot),
                CanonicalSnapshot = snapshot
            };
            db.ProjectRevisions.Add(rev);
            await db.SaveChangesAsync();

            var (job, _) = await CreateRegistry(db, options).CreateAsync(
                workspaceId, "retry-job", "cust", "1.0", rev.Digest, snapshot, rev.Id);
            jobId = job.Id;
        }

        // Attempt 1: claimed by worker-1, fails explicitly
        await using (var db1 = CreateDbContext())
        {
            var reg1 = CreateRegistry(db1, options);
            var claim1 = await reg1.ClaimNextAsync("worker-1");
            Assert.NotNull(claim1);
            Assert.Equal(1, claim1!.AttemptCount);
            await reg1.FailAsync(jobId, "worker-1", 1, "TransientError", "detail", default);
        }

        // Attempt 2: claimed by worker-2, crashes (lease expires)
        await using (var db2 = CreateDbContext())
        {
            var claim2 = await CreateRegistry(db2, options).ClaimNextAsync("worker-2");
            Assert.NotNull(claim2);
            Assert.Equal(2, claim2!.AttemptCount);
        }
        await Task.Delay(70);

        // Attempt 3: reclaimed by worker-3, completes with artifact
        var store = new GenerationArtifactStore(_artifactRoot);
        var artifactInput = await store.WriteAsync(
            workspaceId, jobId, "starter-source", "attempt-000003/generated-source.zip",
            new MemoryStream(Encoding.UTF8.GetBytes("zip-bytes")));

        await using (var db3 = CreateDbContext())
        {
            var reg3 = CreateRegistry(db3, options);
            var claim3 = await reg3.ClaimNextAsync("worker-3");
            Assert.NotNull(claim3);
            Assert.Equal(3, claim3!.AttemptCount);

            // Stale worker-2 cannot complete
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                reg3.CompleteAsync(jobId, "worker-2", 2, [artifactInput]));

            await reg3.CompleteAsync(jobId, "worker-3", 3, [artifactInput]);
        }

        await using var readDb = CreateDbContext();
        var loaded = await CreateRegistry(readDb, options).GetAsync(workspaceId, jobId);
        Assert.NotNull(loaded);
        Assert.Equal("Completed", loaded!.Status);
        Assert.Single(loaded.Artifacts);
        Assert.Equal(3, loaded.Executions.Count);

        var ordered = loaded.Executions.OrderBy(e => e.AttemptNumber).ToArray();
        Assert.Equal(["Failed", "LeaseExpired", "Completed"], ordered.Select(e => e.Status).ToArray());
        Assert.Equal(["worker-1", "worker-2", "worker-3"], ordered.Select(e => e.WorkerId).ToArray());
        Assert.All(ordered, e => Assert.NotNull(e.FinishedAt));
    }

    [Fact]
    public async Task Cancel_transitions_pending_and_running_jobs_and_rejects_terminal_jobs()
    {
        var workspaceId = Guid.NewGuid();
        Guid pendingJobId;
        Guid runningJobId;
        Guid completedJobId;

        await using (var db = CreateDbContext())
        {
            var reg = CreateRegistry(db);
            pendingJobId = (await reg.CreateAsync(workspaceId, "cancel-pending", "cust", "1.0", Digest("{}"), "{}")).Job.Id;
            runningJobId = (await reg.CreateAsync(workspaceId, "cancel-running", "cust", "1.0", Digest("{}"), "{}")).Job.Id;
            completedJobId = (await reg.CreateAsync(workspaceId, "cancel-done", "cust", "1.0", Digest("{}"), "{}")).Job.Id;

            var c1 = await reg.ClaimNextAsync("worker-a");
            Assert.Equal(pendingJobId, c1!.Id); // pendingJobId claimed first; let's use c1 as running and keep another pending
        }

        // Re-arrange cleanly: claim runningJobId and completedJobId
        await using (var db = CreateDbContext())
        {
            var reg = CreateRegistry(db);
            var c2 = await reg.ClaimNextAsync("worker-b");
            Assert.Equal(runningJobId, c2!.Id);
            var c3 = await reg.ClaimNextAsync("worker-c");
            Assert.Equal(completedJobId, c3!.Id);
            await reg.CompleteAsync(completedJobId, "worker-c", c3.AttemptCount, []);

            // Create a fresh pending job
            var freshPending = (await reg.CreateAsync(workspaceId, "cancel-fresh", "cust", "1.0", Digest("{}"), "{}")).Job.Id;

            Assert.True(await reg.CancelAsync(workspaceId, freshPending));
            Assert.True(await reg.CancelAsync(workspaceId, runningJobId));
            Assert.False(await reg.CancelAsync(workspaceId, completedJobId));

            var cancelledPending = await reg.GetAsync(workspaceId, freshPending);
            var cancelledRunning = await reg.GetAsync(workspaceId, runningJobId);
            Assert.Equal("Cancelled", cancelledPending!.Status);
            Assert.Equal("Cancelled", cancelledRunning!.Status);
            var exec = Assert.Single(cancelledRunning.Executions);
            Assert.Equal("Cancelled", exec.Status);
            Assert.NotNull(exec.FinishedAt);
        }
    }

    [Fact]
    public async Task Foreign_key_prevents_orphaned_job_revision_reference()
    {
        await using var db = CreateDbContext();
        var job = new GenerationJob
        {
            WorkspaceId = Guid.NewGuid(),
            IdempotencyKey = "fk-test",
            ProjectId = "cust",
            RevisionId = Guid.NewGuid(),
            ManifestVersion = "1.0",
            ManifestSha256 = Digest("{}"),
            ManifestSnapshot = "{}",
            RequestFingerprint = Digest("fk-test")
        };
        db.GenerationJobs.Add(job);
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.IsType<PostgresException>(ex.InnerException);
    }

    private GenerationJobRegistry CreateRegistry(MetadataDbContext db, GenerationLeaseOptions? options = null) =>
        new(db, new GenerationArtifactStore(_artifactRoot), options);

    private MetadataDbContext CreateDbContext() => new(new DbContextOptionsBuilder<MetadataDbContext>()
        .UseNpgsql(_postgres.GetConnectionString()).Options);

    private static string Digest(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
}
