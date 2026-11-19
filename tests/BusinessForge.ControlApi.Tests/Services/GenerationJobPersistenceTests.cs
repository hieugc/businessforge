using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class GenerationJobPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Create_is_idempotent_per_workspace_and_key()
    {
        await using var db = CreateDbContext();
        var registry = new GenerationJobRegistry(db);
        var workspaceId = Guid.NewGuid();
        var first = await registry.CreateAsync(workspaceId, "request-1", "crm", "v1");
        var repeated = await registry.CreateAsync(workspaceId, "request-1", "crm", "v1");
        var otherWorkspace = await registry.CreateAsync(Guid.NewGuid(), "request-1", "crm", "v1");

        Assert.Equal(first.Id, repeated.Id);
        Assert.NotEqual(first.Id, otherWorkspace.Id);
    }

    [Fact]
    public async Task Concurrent_claims_assign_each_pending_job_once()
    {
        await using var seed = CreateDbContext();
        var registry = new GenerationJobRegistry(seed);
        var workspaceId = Guid.NewGuid();
        for (var i = 0; i < 8; i++)
            await registry.CreateAsync(workspaceId, $"request-{i}", "crm", "v1");

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var db = CreateDbContext();
            return await new GenerationJobRegistry(db).ClaimNextAsync("worker");
        }));

        Assert.Equal(8, claims.Count(job => job is not null));
        Assert.Equal(8, claims.Select(job => job!.Id).Distinct().Count());
    }

    private MetadataDbContext CreateDbContext() => new(new DbContextOptionsBuilder<MetadataDbContext>()
        .UseNpgsql(_postgres.GetConnectionString())
        .Options);
}
