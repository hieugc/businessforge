#!/usr/bin/env python3
"""Prove a generated feature-scoped invariant on a stored CRM entity in a fixture transaction."""
import json
import os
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
    <ProjectReference Include="../app/src/App.Application/App.Application.csproj" />
    <ProjectReference Include="../app/src/App.Infrastructure/App.Infrastructure.csproj" />
    <PackageReference Include="SSH.NET" Version="2026.0.1" />
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.10.0" />
  </ItemGroup>
</Project>
"""

PROBE = r"""
using App.Application.Features.Actions;
using App.Application.Validation;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using Testcontainers.PostgreSql;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
await postgres.StartAsync();
var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
var factory = new CrmFactory(options);
var workspace = Guid.NewGuid();
var actor = Guid.NewGuid();
var owner = Guid.NewGuid();
var context = new BusinessActionContext(workspace, actor, "fixture", null);
var negative = new CrmLead { Id = Guid.NewGuid(), Name = "Legacy", Source = "web", Amount = -1m };
var eligible = new CrmLead { Id = Guid.NewGuid(), Name = "Eligible", Source = "web", Amount = 0m };
await using (var db = factory.CreateDbContext())
{
    await db.Database.EnsureCreatedAsync();
    // This disposable table is only a transaction probe, not the production EX-07 outbox.
    await db.Database.ExecuteSqlRawAsync("CREATE TABLE fixture_notify (lead_id uuid NOT NULL)");
    db.AddRange(negative, eligible);
    await db.SaveChangesAsync();
}
async Task<(CrmLead Row, uint Version)> ReadAsync(Guid id)
{
    await using var db = factory.CreateDbContext();
    var row = await db.Set<CrmLead>().SingleAsync(record => record.Id == id);
    return (row, db.Entry(row).Property<uint>("BusinessForgeWorkflowVersion").OriginalValue);
}
var auth = new FixtureAuthorization(actor);
var continuation = new FixtureContinuation();
var store = new AssignLeadPostgresStore(workspace, factory, auth, continuation);
var invalidStored = await ReadAsync(negative.Id);
var validStored = await ReadAsync(eligible.Id);
var requested = new AssignLeadRequest(eligible.Id, owner);

Check((await store.TryAssignAsync(context with { WorkspaceId = Guid.NewGuid() }, requested,
    validStored.Version)).Status == AssignLeadStoreStatus.Forbidden && auth.Calls == 0,
    "Wrong workspace must not reach the workspace authorizer.");
Check((await store.TryAssignAsync(context with { ActorId = Guid.NewGuid() }, requested,
    validStored.Version)).Status == AssignLeadStoreStatus.Forbidden, "Unapproved actor was not rejected.");
Check((await store.TryAssignAsync(context, requested, validStored.Version ^ 1)).Status ==
    AssignLeadStoreStatus.Conflict, "Stale xmin unexpectedly authorized a write.");
Check((await store.TryAssignAsync(context, requested with { LeadId = Guid.NewGuid() },
    validStored.Version)).Status == AssignLeadStoreStatus.NotFound, "Unknown lead was not rejected.");
Check(BusinessValidation.ValidateLead(invalidStored.Row).All(item => item.Code != "AMOUNT_MIN"),
    "A feature-only amount policy leaked into unrelated validation.");
var rejected = await store.TryAssignAsync(context, new(negative.Id, owner), invalidStored.Version);
var violation = rejected.Failures.Single();
Check(rejected.Status == AssignLeadStoreStatus.ValidationFailed &&
    violation is { RuleId: "LEAD_AMOUNT_MIN", Field: "Amount", Code: "AMOUNT_MIN" },
    "Stored negative amount did not return the original rule metadata.");
Check(continuation.EligibilityCalls == 0 && continuation.NotifyCalls == 0, "A rejected input reached a continuation.");

continuation.Allow = false;
Check((await store.TryAssignAsync(context, requested, validStored.Version)).Status ==
    AssignLeadStoreStatus.Ineligible && continuation.NotifyCalls == 0, "Ineligible assignment staged Notify.");
continuation.Allow = true;
continuation.BeforeReturn = async () =>
{
    await using var competitor = factory.CreateDbContext();
    var row = await competitor.Set<CrmLead>().SingleAsync(item => item.Id == eligible.Id);
    row.Name = "Changed concurrently";
    await competitor.SaveChangesAsync();
};
Check((await store.TryAssignAsync(context, requested, validStored.Version)).Status ==
    AssignLeadStoreStatus.Conflict && continuation.NotifyCalls == 0, "Concurrent edit escaped xmin protection.");
continuation.BeforeReturn = null;
validStored = await ReadAsync(eligible.Id);

continuation.FailAfterStage = true;
try
{
    await store.TryAssignAsync(context, requested, validStored.Version);
    throw new Exception("Notification fixture must fail.");
}
catch (InvalidOperationException e) when (e.Message == FixtureContinuation.StageFailure) { }
Check((await ReadAsync(eligible.Id)).Row.OwnerId != owner, "Failed notification did not roll assignment back.");
await using (var db = factory.CreateDbContext())
{
    var count = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*)::integer AS \"Value\" FROM fixture_notify").SingleAsync();
    Check(count == 0, "Notification insert did not roll back.");
}

continuation.FailAfterStage = false;
var applied = await store.TryAssignAsync(context, requested, validStored.Version);
var final = await ReadAsync(eligible.Id);
Check(applied.Status == AssignLeadStoreStatus.Applied && applied.Version == final.Version &&
    final.Version != validStored.Version && final.Row.OwnerId == owner &&
    (await ReadAsync(negative.Id)).Row.OwnerId != owner, "Accepted assignment or new version did not persist.");
await using (var db = factory.CreateDbContext())
{
    var outbox = await db.Database.SqlQueryRaw<Guid>("SELECT lead_id AS \"Value\" FROM fixture_notify").SingleAsync();
    Check(outbox == eligible.Id, "Assignment and notification were not committed together.");
}
Console.WriteLine("PASS: generated AssignLead transaction (authorization, validation, xmin, rollback and commit).");

sealed class CrmFactory(DbContextOptions<CrmDbContext> options) : IDbContextFactory<CrmDbContext>
{
    public CrmDbContext CreateDbContext() => new(options);
}

sealed class FixtureAuthorization(Guid allowedActor) : IAssignLeadAuthorization
{
    public int Calls { get; private set; }
    public ValueTask<bool> CanExecuteAsync(BusinessActionContext context, AssignLeadRequest request, CancellationToken ct)
    {
        Calls++;
        return ValueTask.FromResult(context.ActorId == allowedActor);
    }
}

sealed class FixtureContinuation : IAssignLeadContinuation
{
    public const string StageFailure = "Fixture stage failed";
    public int EligibilityCalls { get; private set; }
    public int NotifyCalls { get; private set; }
    public bool Allow { get; set; } = true;
    public bool FailAfterStage { get; set; }
    public Func<Task>? BeforeReturn { get; set; }

    public async ValueTask<bool> AllowsAsync(BusinessActionContext context, AssignLeadRequest request, CancellationToken ct)
    {
        EligibilityCalls++;
        if (BeforeReturn is not null) await BeforeReturn();
        return Allow;
    }

    public async ValueTask StageNotificationAsync(DbTransaction transaction, BusinessActionContext context,
        AssignLeadRequest request, CancellationToken ct)
    {
        NotifyCalls++;
        await using var insert = transaction.Connection!.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO fixture_notify (lead_id) VALUES (@id)";
        var id = insert.CreateParameter();
        id.ParameterName = "id";
        id.Value = request.LeadId;
        insert.Parameters.Add(id);
        await insert.ExecuteNonQueryAsync(ct);
        if (FailAfterStage) throw new InvalidOperationException(StageFailure);
    }
}
"""


def main():
    with tempfile.TemporaryDirectory(prefix="bf-stored-action-") as directory:
        root = Path(directory).resolve()
        app = generate(ROOT / "business/projects/crm.json", root / "app")
        report = json.loads((app / "reports/runtime-capabilities.json").read_text())
        validation = report["validation"]
        assert validation["storedActionValidators"] == [{
            "featureId": "CRM.LEADS.ASSIGN", "type": "StoredBusinessActionValidation",
            "method": "ValidateAssignLead", "ruleIds": ["LEAD_AMOUNT_MIN"],
        }], validation
        assert "LEAD_AMOUNT_MIN" in validation["unresolvedRuleIds"] and not report["releaseReady"]
        action = next(entry for entry in report["customActions"] if entry["featureId"] == "CRM.LEADS.ASSIGN")
        assert action["endpointEnabled"] is False
        probe = root / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(PROJECT)
        (probe / "Program.cs").write_text(PROBE)
        subprocess.run(["dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj"],
                       cwd=probe, check=True, timeout=180, env=dict(os.environ, MSBUILDDISABLENODEREUSE="1"))


if __name__ == "__main__":
    main()
