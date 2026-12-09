#!/usr/bin/env python3
"""D-04: exercise generated seed application, idempotency and atomic rollback on PostgreSQL."""
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate


def write_probe(app, mode):
    probe = app / "tests" / "SeedProbe"
    probe.mkdir(parents=True)
    project = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/App.Domain/App.Domain.csproj" />
    <ProjectReference Include="../../src/App.Infrastructure/App.Infrastructure.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore" Version="10.0.4" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />
    <PackageReference Include="SSH.NET" Version="2026.0.1" />
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.10.0" />
  </ItemGroup>
</Project>
"""
    (probe / "SeedProbe.csproj").write_text(project, encoding="utf-8")
    common = """using App.Infrastructure.Seeding;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static CrmDbContext CreateDb(string connectionString) =>
    new(new DbContextOptionsBuilder<CrmDbContext>()
        .UseNpgsql(connectionString).Options);

await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
await postgres.StartAsync();
var connectionString = postgres.GetConnectionString();
await using (var create = CreateDb(connectionString))
    await create.Database.EnsureCreatedAsync();
"""
    if mode == "valid":
        body = """
SeedApplyResult reference;
await using (var db = CreateDb(connectionString))
    reference = await SeedFixtureApplier.ApplyAsync(db, "reference", CancellationToken.None);
Check(reference.Profile == "reference", "Reference profile result is incorrect.");
await using (var read = CreateDb(connectionString))
    Check(await read.Set<CrmLead>().CountAsync() == 0,
        "Reference profile must not create demo leads.");

SeedApplyResult first;
await using (var db = CreateDb(connectionString))
    first = await SeedFixtureApplier.ApplyAsync(db, "demo", CancellationToken.None);
Check(first.TotalRows > 0 && first.Inserted == first.TotalRows,
    "First demo seed must insert every fixture row.");

SeedApplyResult second;
await using (var db = CreateDb(connectionString))
    second = await SeedFixtureApplier.ApplyAsync(db, "demo", CancellationToken.None);
Check(second.Inserted == 0 && second.Updated == 0 && second.Skipped == first.TotalRows,
    "Repeated demo seed must be idempotent.");

await using (var read = CreateDb(connectionString))
{
    Check(await read.Set<CrmLead>().AnyAsync(), "Demo leads were not inserted.");
    Check(await read.Set<CrmContact>().AnyAsync(), "Demo contacts were not inserted.");
}
Console.WriteLine("PASS: reference isolation and idempotent demo seed");
"""
    else:
        body = """
try
{
    await using var db = CreateDb(connectionString);
    await SeedFixtureApplier.ApplyAsync(db, "demo", CancellationToken.None);
    throw new Exception("Invalid foreign key fixture unexpectedly succeeded.");
}
catch (InvalidOperationException error) when (
    error.Message.Contains("All changes in this profile were rolled back.", StringComparison.Ordinal))
{
}

await using (var read = CreateDb(connectionString))
{
    Check(await read.Set<CrmLead>().CountAsync() == 0,
        "Lead rows survived a failed profile transaction.");
    Check(await read.Set<CrmContact>().CountAsync() == 0,
        "Contact rows survived a failed profile transaction.");
}
Console.WriteLine("PASS: failed fixture profile rolls back all batches");
"""
    (probe / "Program.cs").write_text(common + body, encoding="utf-8")
    result = subprocess.run(
        ["dotnet", "run", "--configuration", "Release", "--project", str(probe / "SeedProbe.csproj")],
        cwd=app, check=True, capture_output=True, text=True, timeout=600,
    )
    return result.stdout


def main():
    with tempfile.TemporaryDirectory(prefix="bf-seed-apply-") as directory:
        root = Path(directory)
        manifest = root / "crm.json"
        shutil.copyfile(ROOT / "business/projects/crm.json", manifest)
        valid = root / "valid"
        generate(manifest, valid, seed_fixture=ROOT / "business/fixtures/crm.json")
        generated_applier = valid / "src/App.Infrastructure/SeedFixtureApplier.g.cs"
        assert generated_applier.read_text(encoding="utf-8").startswith("#nullable enable\n"), "Generated seed applier must declare its nullable annotation context"

        invalid = root / "invalid"
        # Clone the pristine starter before either probe writes/builds under tests/.
        shutil.copytree(valid, invalid)
        valid_output = write_probe(valid, "valid")
        fixture_path = invalid / "src/App.Infrastructure/SeedFixtures/seed-fixtures.json"
        document = json.loads(fixture_path.read_text(encoding="utf-8"))
        demo = document["profiles"]["demo"]
        contact = next(
            row
            for batch in demo["batches"]
            for row in batch["rows"]
            if row["entityName"] == "Contact"
        )
        contact["fields"]["LeadId"] = "00000000-0000-4000-8000-000000009999"
        fixture_path.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
        invalid_output = write_probe(invalid, "invalid")
        print(valid_output, end="")
        print(invalid_output, end="")


if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        print(error.stdout or "", file=sys.stderr)
        print(error.stderr or "", file=sys.stderr)
        raise
