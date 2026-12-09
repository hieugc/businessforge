import copy
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GENERATOR = ROOT / "src" / "BusinessForge.ModelGen" / "BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business" / "schema" / "project-manifest-v1.schema.json"
TSC = ROOT / "src" / "BusinessForge.Studio" / "node_modules" / ".bin" / "tsc"

VALID = {
    "schemaVersion": "1.0",
    "project": "sales",
    "types": [
        {
            "name": "LeadStatus",
            "kind": "enum",
            "members": [
                {"id": "New", "wireValue": "NEW", "label": "New lead"},
                {"id": "Qualified", "wireValue": "QUALIFIED", "label": "Qualified"},
            ],
        },
        {
            "name": "LeadSource",
            "kind": "constants",
            "members": [
                {"id": "Website", "wireValue": "WEB", "label": "Website"},
                {"id": "Referral", "wireValue": "REFERRAL", "label": "Referral"},
            ],
        },
        {"name": "CustomerCode", "kind": "recordStruct", "baseType": "string"},
        {"name": "ExternalId", "kind": "class", "baseType": "uuid"},
        {
            "name": "LeadPriority",
            "kind": "lookup",
            "lookupEntityId": "Priority",
            "keyField": "Code",
            "labelField": "Label",
            "seed": [
                {"id": "priority-high", "wireValue": "HIGH", "label": "High"},
                {"id": "priority-low", "wireValue": "LOW", "label": "Low"},
            ],
        },
    ],
    "entities": [
        {
            "name": "Priority",
            "primaryKey": "Code",
            "fields": [
                {"name": "Id", "type": "uuid", "required": True},
                {"name": "Code", "type": "string", "required": True, "unique": True},
                {"name": "Label", "type": "string", "required": True},
            ],
        },
        {
            "name": "Lead",
            "fields": [
                {"name": "Id", "type": "uuid", "required": True},
                {"name": "Status", "type": "LeadStatus", "required": True},
                {"name": "Source", "type": "LeadSource", "required": True},
                {"name": "CustomerCode", "type": "CustomerCode", "required": False},
                {"name": "ExternalId", "type": "ExternalId", "required": False},
                {"name": "Priority", "type": "LeadPriority", "required": False},
            ],
        },
    ],
    "relationships": [
        {
            "name": "PriorityRecord",
            "from": "Lead",
            "to": "Priority",
            "cardinality": "manyToOne",
            "foreignKey": "Priority",
            "inverseName": "Leads",
            "onDelete": "setNull",
        }
    ],
}


def write_manifest(root: Path, data: dict) -> Path:
    source = root / "manifests"
    source.mkdir(parents=True, exist_ok=True)
    (source / "sales.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
    return source


def run_generator(root: Path, data: dict):
    source = write_manifest(root, data)
    csharp = root / "output-cs"
    typescript = root / "output-ts"
    command = [
        "dotnet", "run", "--no-build", "--project", str(GENERATOR), "--",
        "--input", str(source), "--schema", str(SCHEMA),
        "--csharp", str(csharp), "--typescript", str(typescript),
    ]
    result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
    return result, csharp, typescript


def compile_and_run_csharp(root: Path, generated_file: Path, expected_label: str):
    project = root / "generated-compile"
    project.mkdir(parents=True, exist_ok=True)
    shutil.copy2(generated_file, project / "Generated.cs")
    program = f"""using System.Text.Json;
using System.Text.Json.Serialization;
using BusinessForge.Generated.Models;

var options = new JsonSerializerOptions();
options.Converters.Add(new JsonStringEnumConverter());
var status = JsonSerializer.Deserialize<SalesLeadStatus>("\\\"NEW\\\"", options);
if (status != SalesLeadStatus.New)
    throw new InvalidOperationException("Stable wire value did not deserialize to the expected enum member.");
if (SalesLeadStatusLabels.GetLabel(status) != {json.dumps(expected_label)})
    throw new InvalidOperationException("Display label did not match the generated label.");
Console.WriteLine("Stable wire value deserialized.");
"""
    (project / "Program.cs").write_text(program, encoding="utf-8")
    (project / "GeneratedCompile.csproj").write_text(
        """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
""",
        encoding="utf-8",
    )
    return subprocess.run(
        ["dotnet", "run", "--configuration", "Release", "--project", str(project / "GeneratedCompile.csproj")],
        cwd=ROOT,
        capture_output=True,
        text=True,
    )


class StatusRepresentationContracts(unittest.TestCase):
    def test_five_representations_compile_for_csharp_and_typescript(self):
        with tempfile.TemporaryDirectory(prefix="bf-status-contract-") as temp:
            root = Path(temp)
            result, csharp, typescript = run_generator(root, copy.deepcopy(VALID))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

            generated_cs = csharp / "Sales.g.cs"
            generated_ts = typescript / "sales.generated.ts"
            self.assertTrue(generated_cs.is_file())
            self.assertTrue(generated_ts.is_file())

            cs = generated_cs.read_text(encoding="utf-8")
            ts = generated_ts.read_text(encoding="utf-8")
            self.assertIn("public enum SalesLeadStatus", cs)
            self.assertIn("SalesLeadStatus.New", cs)
            self.assertIn("JsonStringEnumMemberName", cs)
            self.assertIn("public static class SalesLeadSource", cs)
            self.assertIn("public readonly record struct SalesCustomerCode", cs)
            self.assertIn("public sealed record class SalesExternalId", cs)
            self.assertIn("SalesLeadPriorityCatalog", cs)
            self.assertIn("export type SalesExternalId", ts)
            self.assertIn("SalesLeadPriorityCatalog", ts)

            csharp_result = compile_and_run_csharp(root / "csharp-check", generated_cs, "New lead")
            self.assertEqual(csharp_result.returncode, 0, csharp_result.stdout + csharp_result.stderr)

            tsc_result = subprocess.run(
                [str(TSC), "--noEmit", "--strict", "--target", "ES2022", str(generated_ts)],
                cwd=ROOT,
                capture_output=True,
                text=True,
            )
            self.assertEqual(tsc_result.returncode, 0, tsc_result.stdout + tsc_result.stderr)

    def test_display_label_can_change_without_changing_wire_value(self):
        with tempfile.TemporaryDirectory(prefix="bf-status-label-") as temp:
            root = Path(temp)
            manifest = copy.deepcopy(VALID)
            manifest["types"][0]["members"][0]["label"] = "New prospect"
            result, csharp, _ = run_generator(root, manifest)
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

            generated_cs = csharp / "Sales.g.cs"
            source = generated_cs.read_text(encoding="utf-8")
            self.assertIn('JsonStringEnumMemberName("NEW")', source)
            self.assertIn('SalesLeadStatus.New => "New prospect"', source)
            csharp_result = compile_and_run_csharp(root / "compile-label-change", generated_cs, "New prospect")
            self.assertEqual(csharp_result.returncode, 0, csharp_result.stdout + csharp_result.stderr)

    def test_lookup_requires_a_unique_required_key(self):
        with tempfile.TemporaryDirectory(prefix="bf-status-lookup-key-") as temp:
            root = Path(temp)
            manifest = copy.deepcopy(VALID)
            manifest["entities"][0].pop("primaryKey")
            manifest["entities"][0]["fields"][1]["unique"] = False
            result, csharp, typescript = run_generator(root, manifest)
            output = result.stdout + result.stderr
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("must be required and unique", output)
            self.assertFalse(csharp.exists())
            self.assertFalse(typescript.exists())

    def test_duplicate_wire_values_are_rejected_before_output(self):
        with tempfile.TemporaryDirectory(prefix="bf-status-duplicate-") as temp:
            root = Path(temp)
            manifest = copy.deepcopy(VALID)
            manifest["types"][0]["members"][1]["wireValue"] = "NEW"
            result, csharp, typescript = run_generator(root, manifest)
            output = result.stdout + result.stderr
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Duplicate wireValue", output)
            self.assertFalse(csharp.exists())
            self.assertFalse(typescript.exists())


if __name__ == "__main__":
    unittest.main()
