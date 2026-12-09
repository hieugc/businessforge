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
using App.Application.Validation;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
await postgres.StartAsync();
var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
var negativeId = Guid.NewGuid();
var zeroId = Guid.NewGuid();
var owner = Guid.NewGuid();
await using (var db = new CrmDbContext(options))
{
    await db.Database.EnsureCreatedAsync();
    db.Add(new CrmLead { Id = negativeId, Name = "Legacy", Source = "web", Amount = -1m });
    db.Add(new CrmLead { Id = zeroId, Name = "Eligible", Source = "web", Amount = 0m });
    await db.SaveChangesAsync();
}

async Task<IReadOnlyList<BusinessValidationFailure>> FixtureAssignAsync(Guid id)
{
    await using var db = new CrmDbContext(options);
    // Use serializable isolation so validation and mutation share one database transaction.
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var entity = await db.Set<CrmLead>().SingleAsync(record => record.Id == id);
    Check(BusinessValidation.ValidateLead(entity).All(item => item.Code != "AMOUNT_MIN"),
        "A feature-only amount policy leaked into unrelated validation.");
    var failures = StoredBusinessActionValidation.ValidateAssignLead(entity);
    if (failures.Count != 0) return failures;
    entity.OwnerId = owner;
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return failures;
}

var rejected = (await FixtureAssignAsync(negativeId)).Single();
Check(rejected.RuleId == "LEAD_AMOUNT_MIN" && rejected.Field == "Amount" &&
    rejected.Code == "AMOUNT_MIN", "Stored negative amount did not reject with the pinned rule ID.");
Check((await FixtureAssignAsync(zeroId)).Count == 0, "Zero amount must be accepted.");
await using (var db = new CrmDbContext(options))
{
    var records = await db.Set<CrmLead>().AsNoTracking().ToDictionaryAsync(item => item.Id);
    Check(records[negativeId].OwnerId != owner && records[zeroId].OwnerId == owner,
        "Ineligible action mutated a record or accepted change was not committed.");
}
Console.WriteLine("PASS: action-scoped stored CRM amount rule and PostgreSQL no-write on rejection.");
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
        probe = root / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(PROJECT)
        (probe / "Program.cs").write_text(PROBE)
        subprocess.run(["dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj"],
                       cwd=probe, check=True, timeout=180, env=dict(os.environ, MSBUILDDISABLENODEREUSE="1"))


if __name__ == "__main__":
    main()
