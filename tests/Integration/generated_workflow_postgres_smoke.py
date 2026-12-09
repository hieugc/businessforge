#!/usr/bin/env python3
"""Verify the generated CRM workflow owns one PostgreSQL state change and audit event."""
import json
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../app/src/App.Infrastructure/App.Infrastructure.csproj" />
    <PackageReference Include="SSH.NET" Version="2026.0.1" />
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.10.0" />
  </ItemGroup>
</Project>
"""

PROBE = r'''using App.Domain.Workflows;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

const string trigger = "CRM.LEADS.QUALIFY";
const string versionName = "BusinessForgeWorkflowVersion";
var workspace = Guid.NewGuid();
var actor = Guid.NewGuid();
var leadId = Guid.NewGuid();
var rollbackId = Guid.Parse("11111111-1111-4111-8111-111111111111");
await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
await postgres.StartAsync();
var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
var factory = new ContextFactory(options);
uint version, rollbackVersion;
await using (var seed = factory.CreateDbContext())
{
    await seed.Database.EnsureCreatedAsync();
    var first = new CrmLead { Id = leadId, Name = "Race", Source = "web", Status = CrmLeadStatus.New };
    var second = new CrmLead { Id = rollbackId, Name = "Rollback", Source = "web", Status = CrmLeadStatus.New };
    seed.AddRange(first, second);
    await seed.SaveChangesAsync();
    version = seed.Entry(first).Property<uint>(versionName).CurrentValue;
    rollbackVersion = seed.Entry(second).Property<uint>(versionName).CurrentValue;
}

var authorization = new Authorizer(actor);
var race = new RaceGuard();
var registrations = new Dictionary<string, ILeadLifecycleGuard> { ["CRM.LEADS.ASSIGN"] = race };
var store = new LeadLifecyclePostgresStore(workspace, factory, authorization, registrations);
var callsBefore = factory.Calls;
var denied = await store.TryApplyAsync(Guid.NewGuid(), actor, leadId, trigger, version);
var unauthorized = await store.TryApplyAsync(workspace, Guid.NewGuid(), leadId, trigger, version);
Check(denied.Status == LeadLifecycleStoreStatus.Forbidden && unauthorized.Status == LeadLifecycleStoreStatus.Forbidden &&
    factory.Calls == callsBefore, "A forbidden actor or tenant reached persistence.");
var missing = new LeadLifecyclePostgresStore(workspace, factory, authorization,
    new Dictionary<string, ILeadLifecycleGuard>());
var guardMissing = await missing.TryApplyAsync(workspace, actor, leadId, trigger, version);
Check(guardMissing.ErrorCode == "WORKFLOW_GUARD_NOT_REGISTERED", "Missing guard did not reject.");

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
var pair = await Task.WhenAll(
    store.TryApplyAsync(workspace, actor, leadId, trigger, version, timeout.Token),
    store.TryApplyAsync(workspace, actor, leadId, trigger, version, timeout.Token));
var applied = pair.Single(item => item.Status == LeadLifecycleStoreStatus.Applied);
Check(pair.Count(item => item.Status == LeadLifecycleStoreStatus.Conflict) == 1 && race.Calls == 2,
    "Both concurrent calls must see the same row, but only one may commit.");
Check(applied.State == CrmLeadStatus.Qualified && applied.Version != version && applied.EventId is not null,
    "The winning response does not contain the new state, version and event.");
var replay = await store.TryApplyAsync(workspace, actor, leadId, trigger, version);
Check(replay.Status == LeadLifecycleStoreStatus.Conflict && race.Calls == 2, "Stale replay invoked a guard.");

await using (var check = factory.CreateDbContext())
{
    var record = await check.Set<CrmWorkflowTransitionRecord>().SingleAsync();
    Check(record.Id == applied.EventId && record.WorkspaceId == workspace && record.ActorId == actor &&
          record.EntityId == leadId && record.PreviousVersion == version && record.CurrentVersion == applied.Version &&
          record.PreviousState == "New" && record.CurrentState == "Qualified", "Persisted audit does not match the winner.");
    Check((await check.Set<CrmLead>().SingleAsync(item => item.Id == leadId)).Status == CrmLeadStatus.Qualified,
        "The winning update was not persisted.");
    await check.Database.ExecuteSqlRawAsync("""
        ALTER TABLE "__BusinessForgeWorkflowTransitions"
        ADD CONSTRAINT "workflow_test_reject_insert" CHECK ("EntityId" <> '11111111-1111-4111-8111-111111111111'::uuid);
        """);
}

try
{
    await store.TryApplyAsync(workspace, actor, rollbackId, trigger, rollbackVersion);
    throw new InvalidOperationException("Expected the audit save to fail.");
}
catch (DbUpdateException) { }
await using (var read = factory.CreateDbContext())
{
    var original = await read.Set<CrmLead>().SingleAsync(item => item.Id == rollbackId);
    Check(original.Status == CrmLeadStatus.New && read.Entry(original).Property<uint>(versionName).CurrentValue == rollbackVersion,
        "State write survived a failed audit insert.");
    Check(await read.Set<CrmWorkflowTransitionRecord>().CountAsync() == 1, "A second audit row was persisted.");
}
Console.WriteLine("PASS: generated CRM version race, scoped authorization, and one atomic PostgreSQL audit event.");

sealed class Authorizer(Guid actor) : ILeadLifecycleTransitionAuthorization
{
    public ValueTask<bool> AllowsAsync(Guid workspaceId, Guid actorId, Guid entityId, string trigger, CancellationToken ct) =>
        ValueTask.FromResult(actorId == actor);
}

sealed class ContextFactory(DbContextOptions<CrmDbContext> options) : IDbContextFactory<CrmDbContext>
{
    private int _calls;
    public int Calls => Volatile.Read(ref _calls);
    public CrmDbContext CreateDbContext()
    {
        Interlocked.Increment(ref _calls);
        return new(options);
    }
}

sealed class RaceGuard : ILeadLifecycleGuard
{
    private int _calls;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int Calls => Volatile.Read(ref _calls);
    public async ValueTask<bool> AllowsAsync(CrmLeadStatus state, string trigger, CancellationToken ct)
    {
        if (Interlocked.Increment(ref _calls) >= 2) _ready.TrySetResult();
        await _ready.Task.WaitAsync(ct);
        return true;
    }
}
'''


def main():
    with tempfile.TemporaryDirectory(prefix="bf-workflow-postgres-") as directory:
        scratch = Path(directory).resolve()
        manifest = scratch / "crm.json"
        source = json.loads((ROOT / "business/projects/crm.json").read_text(encoding="utf-8"))
        qualify = next(item for item in source["workflows"][0]["transitions"] if item["id"] == "QUALIFY")
        qualify["guardIds"] = ["CRM.LEADS.ASSIGN"]
        manifest.write_text(json.dumps(source), encoding="utf-8")
        generate(manifest, scratch / "app")
        probe = scratch / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(PROJECT, encoding="utf-8")
        (probe / "Program.cs").write_text(PROBE, encoding="utf-8")
        subprocess.run(["dotnet", "run", "--project", str(probe / "Probe.csproj"), "-c", "Release"],
                       cwd=scratch, check=True, timeout=180)


if __name__ == "__main__":
    main()
