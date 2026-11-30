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
            models = folder / "Models"
            models_repeat = folder / "ModelsRepeat"
            run(*command, "--csharp", str(models), "--typescript", str(folder / "ts"))
            run(*command, "--csharp", str(models_repeat), "--typescript", str(folder / "ts-repeat"))
            for project in previews:
                prefix = project[0].upper() + project[1:]
                if (models / (prefix + ".g.cs")).read_bytes() != (models_repeat / (prefix + ".g.cs")).read_bytes():
                    raise AssertionError("Generated model bytes changed on an unchanged input: " + project)

            # Each manifest compiles to an independent application persistence assembly.
            # The host references all of them and instantiates their DbContexts in one process.
            project_files = []
            for project, preview in previews.items():
                prefix = project[0].upper() + project[1:]
                assembly = folder / (prefix + "Persistence")
                assembly.mkdir()
                project_file = assembly / (prefix + "Persistence.csproj")
                project_file.write_text(
                    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                    '<TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>'
                    '<Nullable>enable</Nullable><AssemblyName>' + prefix + '.Generated.Persistence</AssemblyName>'
                    '</PropertyGroup><ItemGroup>'
                    '<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />'
                    '</ItemGroup></Project>', encoding="utf-8")
                (assembly / (prefix + ".g.cs")).write_bytes((models / (prefix + ".g.cs")).read_bytes())
                (assembly / (prefix + "DbContext.g.cs")).write_text(preview["source"], encoding="utf-8")
                project_files.append(project_file)

            host = folder / "Host"
            host.mkdir()
            references = "".join(
                '<ProjectReference Include="../' + project.parent.name + '/' + project.name + '" />'
                for project in project_files
            )
            (host / "Host.csproj").write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                '<TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>'
                '<Nullable>enable</Nullable></PropertyGroup><ItemGroup>' + references +
                '<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />'
                '</ItemGroup></Project>', encoding="utf-8")
            (host / "Program.cs").write_text("""
using Microsoft.EntityFrameworkCore;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
Check(typeof(CrmDbContext).Assembly != typeof(InventoryDbContext).Assembly,
    "CRM and Inventory contexts must be in separate assemblies");
Check(typeof(CrmDbContext).Assembly != typeof(HrmDbContext).Assembly,
    "CRM and HRM contexts must be in separate assemblies");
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
            run("dotnet", "run", "--configuration", "Release", "--project", str(host / "Host.csproj"), cwd=folder)

    def test_one_to_one_and_many_to_many_constraints_are_compiled(self):
        with tempfile.TemporaryDirectory(prefix="bf-ef-relations-") as tmp:
            root = Path(tmp)
            inputs = root / "input"
            inputs.mkdir()
            manifest = {
                "schemaVersion": "1.0",
                "project": "d02",
                "entities": [
                    {"name": "Author", "fields": [
                        {"name": "Id", "type": "uuid", "required": True}]},
                    {"name": "Profile", "fields": [
                        {"name": "Id", "type": "uuid", "required": True},
                        {"name": "AuthorId", "type": "uuid", "required": True, "unique": True}]},
                    {"name": "Post", "fields": [
                        {"name": "Id", "type": "uuid", "required": True}]},
                    {"name": "Tag", "fields": [
                        {"name": "Id", "type": "uuid", "required": True}]},
                ],
                "relationships": [
                    {"name": "Profile", "from": "Author", "to": "Profile",
                     "cardinality": "oneToOne", "foreignKey": "AuthorId", "inverseName": "Author"},
                    {"name": "Tags", "from": "Post", "to": "Tag",
                     "cardinality": "manyToMany", "joinTable": "PostTags", "inverseName": "Posts"},
                ],
            }
            (inputs / "d02.json").write_text(json.dumps(manifest), encoding="utf-8")
            preview = json.loads(run(
                "dotnet", "run", "--no-build", "--configuration", "Release", "--project", str(GEN), "--",
                "--input", str(inputs), "--schema", str(SCHEMA),
                "--validate-only", "true", "--ef-preview", "true"
            ))[0]["source"]

            models, typescript = root / "models", root / "typescript"
            run("dotnet", "run", "--no-build", "--configuration", "Release", "--project", str(GEN), "--",
                "--input", str(inputs), "--schema", str(SCHEMA),
                "--csharp", str(models), "--typescript", str(typescript))
            probe = root / "probe"
            probe.mkdir()
            (probe / "D02.g.cs").write_text((models / "D02.g.cs").read_text(encoding="utf-8"), encoding="utf-8")
            (probe / "D02DbContext.g.cs").write_text(preview, encoding="utf-8")
            (probe / "Probe.csproj").write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                '<TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>'
                '<Nullable>enable</Nullable></PropertyGroup><ItemGroup>'
                '<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />'
                '</ItemGroup></Project>', encoding="utf-8")
            (probe / "Program.cs").write_text("""
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
using var db = new D02DbContext(new DbContextOptionsBuilder<D02DbContext>()
    .UseNpgsql("Host=localhost;Database=unused").Options);
var profile = db.Model.FindEntityType(typeof(D02Profile))!;
var oneToOne = profile.GetForeignKeys().Single();
Check(oneToOne.IsUnique, "one-to-one FK must be unique");
Check(oneToOne.Properties.Single().Name == "AuthorId", "one-to-one FK property");
var post = db.Model.FindEntityType(typeof(D02Post))!;
var skip = post.GetSkipNavigations().Single();
var join = skip.JoinEntityType;
Check(join.GetTableName() == "PostTags", "many-to-many join table");
Check(join.FindPrimaryKey()!.Properties.Count == 2, "many-to-many composite primary key");
Check(join.GetForeignKeys().Count() == 2, "many-to-many two foreign keys");
""", encoding="utf-8")
            run("dotnet", "run", "--configuration", "Release", "--project", str(probe / "Probe.csproj"), cwd=probe)

if __name__ == "__main__":
    unittest.main()
