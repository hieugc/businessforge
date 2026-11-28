"""D-01/D-02: generated EF Core model metadata, without connecting to a database."""
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GEN = ROOT / "tools/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"
INPUT = ROOT / "business/projects"

def run(*args, cwd=ROOT):
    result = subprocess.run(list(args), cwd=cwd, capture_output=True, text=True, timeout=180)
    if result.returncode:
        raise AssertionError(result.stdout + result.stderr)
    return result.stdout

class EfModelContracts(unittest.TestCase):
    def test_emitted_contexts_are_deterministic_and_have_real_ef_metadata(self):
        command = ("dotnet", "run", "--no-build", "--configuration", "Release", "--project",
                   str(GEN), "--", "--input", str(INPUT), "--schema", str(SCHEMA))
        first = run(*command, "--validate-only", "true", "--ef-preview", "true")
        self.assertEqual(first, run(*command, "--validate-only", "true", "--ef-preview", "true"))
        previews = {x["projectId"]: x for x in json.loads(first)}
        self.assertEqual(set(previews), {"crm", "hrm", "inventory"})
        with tempfile.TemporaryDirectory(prefix="bf-ef-contract-") as tmp:
            folder = Path(tmp)
            run(*command, "--csharp", str(folder / "Models"), "--typescript", str(folder / "ts"))
            for project, preview in previews.items():
                (folder / (project + ".Context.g.cs")).write_text(preview["source"], encoding="utf-8")
            (folder / "Probe.csproj").write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                '<TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>'
                '<Nullable>enable</Nullable></PropertyGroup><ItemGroup>'
                '<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />'
                '</ItemGroup></Project>', encoding="utf-8")
            (folder / "Program.cs").write_text("""
using Microsoft.EntityFrameworkCore;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
using var crm = new CrmDbContext(new DbContextOptionsBuilder<CrmDbContext>()
    .UseNpgsql("Host=localhost;Database=unused").Options);
using var inventory = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>()
    .UseNpgsql("Host=localhost;Database=unused").Options);
using var hrm = new HrmDbContext(new DbContextOptionsBuilder<HrmDbContext>()
    .UseNpgsql("Host=localhost;Database=unused").Options);
var lead = crm.Model.FindEntityType(typeof(CrmLead))!;
var contact = crm.Model.FindEntityType(typeof(CrmContact))!;
Check(lead.FindProperty("Amount")!.GetPrecision() == 18, "precision");
Check(lead.FindProperty("Amount")!.GetScale() == 2, "scale");
Check(contact.FindProperty("LeadId")!.IsNullable, "nullable FK");
Check(contact.GetForeignKeys().Single().DeleteBehavior == DeleteBehavior.SetNull, "delete policy");
Check(contact.GetIndexes().Any(i => i.IsUnique && i.Properties.Single().Name == "Email"), "unique");
Check(inventory.Model.FindEntityType(typeof(InventoryProduct)) != null, "inventory model");
Check(hrm.Model.FindEntityType(typeof(HrmEmployee)) != null, "hrm model");
Check(crm.Model.FindEntityType(typeof(InventoryProduct)) == null, "project isolation");
""", encoding="utf-8")
            run("dotnet", "run", "--configuration", "Release", "--project", str(folder / "Probe.csproj"), cwd=folder)

if __name__ == "__main__":
    unittest.main()
