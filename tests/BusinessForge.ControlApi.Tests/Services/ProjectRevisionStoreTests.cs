using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class ProjectRevisionStoreTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Concurrent_writers_from_same_base_commit_exactly_one_child_revision()
    {
        var workspaceId = Guid.NewGuid();
        const string projectId = "crm";
        const string rootSnapshot = "{\"project\":\"crm\",\"entities\":[]}";
        var rootDigest = Digest(rootSnapshot);

        await using (var seed = CreateDbContext())
        {
            var root = await new ProjectRevisionStore(seed).CommitAsync(
                workspaceId, projectId, null, rootSnapshot, rootDigest);
            var baseRevisionId = root.Id;

            var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(async index =>
            {
                await using var db = CreateDbContext();
                try
                {
                    var snapshot = $"{{\"project\":\"crm\",\"writer\":{index}}}";
                    var revision = await new ProjectRevisionStore(db).CommitAsync(
                        workspaceId, projectId, baseRevisionId, snapshot, Digest(snapshot));
                    return (Revision: revision, Conflict: false);
                }
                catch (RevisionConflictException)
                {
                    return (Revision: (ProjectRevision?)null, Conflict: true);
                }
            }));

            Assert.Single(attempts.Where(item => item.Revision is not null));
            Assert.Single(attempts.Where(item => item.Conflict));

            await using var read = CreateDbContext();
            var head = await new ProjectRevisionStore(read).GetHeadAsync(workspaceId, projectId);
            Assert.NotNull(head);
            Assert.Contains(attempts, item => item.Revision?.Id == head.Id);
        }
    }

    [Fact]
    public async Task Stale_base_and_wrong_digest_are_rejected()
    {
        var workspaceId = Guid.NewGuid();
        const string projectId = "crm";
        const string first = "{\"project\":\"crm\",\"version\":1}";
        await using var db = CreateDbContext();
        var store = new ProjectRevisionStore(db);
        var root = await store.CommitAsync(workspaceId, projectId, null, first, Digest(first));
        const string second = "{\"project\":\"crm\",\"version\":2}";
        await store.CommitAsync(workspaceId, projectId, root.Id, second, Digest(second));

        await using var staleDb = CreateDbContext();
        await Assert.ThrowsAsync<RevisionConflictException>(() =>
            new ProjectRevisionStore(staleDb).CommitAsync(workspaceId, projectId, root.Id, first, Digest(first)));

        await using var invalidDb = CreateDbContext();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new ProjectRevisionStore(invalidDb).CommitAsync(workspaceId, projectId, null, first, new string('a', 64)));
    }

    [Fact]
    public async Task Revisions_are_append_only_and_cannot_be_updated_or_deleted()
    {
        var workspaceId = Guid.NewGuid();
        const string projectId = "crm";
        const string snapshot = """{"project":"crm","version":1}""";

        await using var seed = CreateDbContext();
        var revision = await new ProjectRevisionStore(seed).CommitAsync(
            workspaceId, projectId, null, snapshot, Digest(snapshot));

        await using var updateDb = CreateDbContext();
        var updateError = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            updateDb.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE project_revisions SET canonical_snapshot = {snapshot} WHERE id = {revision.Id}"));
        Assert.Equal("55000", updateError.SqlState);

        await using var deleteDb = CreateDbContext();
        var deleteError = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            deleteDb.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM project_revisions WHERE id = {revision.Id}"));
        Assert.Equal("55000", deleteError.SqlState);

        await using var truncateDb = CreateDbContext();
        var truncateError = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            truncateDb.Database.ExecuteSqlRawAsync("TRUNCATE TABLE project_revisions"));
        // PostgreSQL rejects the single-table TRUNCATE before triggers
        // because approvals reference revisions. Including both hits the guard.
        Assert.Equal("0A000", truncateError.SqlState);
        var truncateBothError = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            truncateDb.Database.ExecuteSqlRawAsync("TRUNCATE TABLE project_revisions, project_revision_approvals"));
        Assert.Equal("55000", truncateBothError.SqlState);

        await using var readDb = CreateDbContext();
        var stored = await new ProjectRevisionStore(readDb).GetAsync(workspaceId, projectId, revision.Id);
        Assert.NotNull(stored);
        Assert.Equal(snapshot, stored.CanonicalSnapshot);
    }

    [Fact]
    public async Task Revision_heads_are_isolated_by_workspace()
    {
        var workspaceId = Guid.NewGuid();
        const string snapshot = "{\"project\":\"crm\"}";
        await using var db = CreateDbContext();
        await new ProjectRevisionStore(db).CommitAsync(
            workspaceId, "crm", null, snapshot, Digest(snapshot));

        await using var otherDb = CreateDbContext();
        var otherHead = await new ProjectRevisionStore(otherDb).GetHeadAsync(Guid.NewGuid(), "crm");
        Assert.Null(otherHead);
    }

    private MetadataDbContext CreateDbContext() => new(new DbContextOptionsBuilder<MetadataDbContext>()
        .UseNpgsql(_postgres.GetConnectionString())
        .Options);

    private static string Digest(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
}
