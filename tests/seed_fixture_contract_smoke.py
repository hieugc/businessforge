"""D-04: deterministic seed profiles, FK ordering, lookup isolation and fail-closed validation."""
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GEN = ROOT / "tools/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
PROJECTS = ROOT / "business/projects"
FIXTURES = ROOT / "business/fixtures"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"


def invoke(input_dir=PROJECTS, fixture_dir=FIXTURES):
    return subprocess.run(
        [
            "dotnet", "run", "--configuration", "Release", "--project", str(GEN), "--",
            "--input", str(input_dir), "--schema", str(SCHEMA),
            "--validate-only", "true", "--seed-preview", str(fixture_dir),
        ],
        cwd=ROOT,
        capture_output=True,
        text=True,
        timeout=180,
    )


class SeedFixtureContracts(unittest.TestCase):
    def test_profiles_are_deterministic_and_reference_never_contains_demo_leads(self):
        first = invoke()
        self.assertEqual(first.returncode, 0, first.stdout + first.stderr)
        second = invoke()
        self.assertEqual(second.returncode, 0, second.stdout + second.stderr)
        self.assertEqual(first.stdout, second.stdout)

        previews = {item["projectId"]: item for item in json.loads(first.stdout)}
        self.assertEqual(set(previews), {"crm", "hrm", "inventory"})

        crm = previews["crm"]["profiles"]
        reference_rows = [row for batch in crm["reference"]["batches"] for row in batch["rows"]]
        demo_rows = [row for batch in crm["demo"]["batches"] for row in batch["rows"]]
        test_rows = [row for batch in crm["test"]["batches"] for row in batch["rows"]]
        self.assertFalse(any(row["entityName"] == "Lead" for row in reference_rows))
        self.assertEqual({row["entityName"] for row in demo_rows}, {"Lead", "Contact"})
        self.assertEqual({row["entityName"] for row in test_rows}, {"Lead", "Contact"})
        self.assertEqual(crm["reference"]["rowCount"], len(reference_rows))
        self.assertEqual(crm["demo"]["rowCount"], len(demo_rows))

        demo_batches = [batch["entityName"] for batch in crm["demo"]["batches"]]
        self.assertLess(demo_batches.index("Lead"), demo_batches.index("Contact"))
        for project_id, parent, child in (
            ("hrm", "Employee", "LeaveRequest"),
            ("inventory", "Product", "StockItem"),
        ):
            batches = [batch["entityName"] for batch in previews[project_id]["profiles"]["demo"]["batches"]]
            self.assertLess(batches.index(parent), batches.index(child))

    def test_unresolved_foreign_key_is_rejected_before_generation(self):
        with tempfile.TemporaryDirectory() as tmp:
            fixture_dir = Path(tmp) / "fixtures"
            shutil.copytree(FIXTURES, fixture_dir)
            path = fixture_dir / "crm.json"
            document = json.loads(path.read_text())
            contact = next(row for row in document["fixtures"] if row["stableKey"] == "crm-demo-contact-001")
            contact["fields"]["LeadId"] = "00000000-0000-4000-8000-000000009999"
            path.write_text(json.dumps(document))
            result = invoke(fixture_dir=fixture_dir)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Unresolved fixture FK", result.stdout + result.stderr)

    def test_duplicate_stable_key_is_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            fixture_dir = Path(tmp) / "fixtures"
            shutil.copytree(FIXTURES, fixture_dir)
            path = fixture_dir / "crm.json"
            document = json.loads(path.read_text())
            duplicate = dict(document["fixtures"][0])
            document["fixtures"].append(duplicate)
            path.write_text(json.dumps(document))
            result = invoke(fixture_dir=fixture_dir)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Duplicate seed stableKey", result.stdout + result.stderr)

    def test_reference_lookup_seed_is_emitted_only_in_reference_profile(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            inputs = root / "projects"
            fixtures = root / "fixtures"
            inputs.mkdir()
            fixtures.mkdir()
            manifest = {
                "schemaVersion": "1.0",
                "project": "lookup",
                "types": [{
                    "name": "Status",
                    "kind": "lookup",
                    "lookupEntityId": "StatusRow",
                    "keyField": "Id",
                    "labelField": "Name",
                    "seed": [{"id": "active", "wireValue": "1", "label": "Active"}],
                }],
                "entities": [{
                    "name": "StatusRow",
                    "fields": [
                        {"name": "Id", "type": "int", "required": True},
                        {"name": "Name", "type": "string", "required": True},
                    ],
                }],
            }
            (inputs / "lookup.json").write_text(json.dumps(manifest))
            (fixtures / "lookup.json").write_text(json.dumps({
                "schemaVersion": "1.0", "project": "lookup", "fixtures": []
            }))
            result = invoke(inputs, fixtures)
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            preview = json.loads(result.stdout)[0]["profiles"]
            reference_rows = [row for batch in preview["reference"]["batches"] for row in batch["rows"]]
            self.assertEqual(len(reference_rows), 1)
            self.assertEqual(reference_rows[0]["fields"], {"Id": 1, "Name": "Active"})
            self.assertEqual(preview["demo"]["rowCount"], 0)
            self.assertEqual(preview["test"]["rowCount"], 0)

    def test_relationship_cycle_is_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            inputs = root / "projects"
            fixtures = root / "fixtures"
            inputs.mkdir()
            fixtures.mkdir()
            manifest = {
                "schemaVersion": "1.0",
                "project": "cycle",
                "entities": [
                    {"name": "A", "fields": [
                        {"name": "Id", "type": "uuid", "required": True},
                        {"name": "BId", "type": "uuid", "required": True},
                    ]},
                    {"name": "B", "fields": [
                        {"name": "Id", "type": "uuid", "required": True},
                        {"name": "AId", "type": "uuid", "required": True},
                    ]},
                ],
                "relationships": [
                    {"name": "Bs", "from": "A", "to": "B", "cardinality": "oneToMany", "foreignKey": "AId", "inverseName": "A"},
                    {"name": "As", "from": "B", "to": "A", "cardinality": "oneToMany", "foreignKey": "BId", "inverseName": "B"},
                ],
            }
            (inputs / "cycle.json").write_text(json.dumps(manifest))
            fixtures_document = {
                "schemaVersion": "1.0",
                "project": "cycle",
                "fixtures": [
                    {"entityId": "A", "stableKey": "a-1", "profile": "demo", "fields": {
                        "Id": "00000000-0000-4000-8000-000000000001",
                        "BId": "00000000-0000-4000-8000-000000000002",
                    }},
                    {"entityId": "B", "stableKey": "b-1", "profile": "demo", "fields": {
                        "Id": "00000000-0000-4000-8000-000000000002",
                        "AId": "00000000-0000-4000-8000-000000000001",
                    }},
                ],
            }
            (fixtures / "cycle.json").write_text(json.dumps(fixtures_document))
            result = invoke(inputs, fixtures)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("relationship cycle detected", result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
