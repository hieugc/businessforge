"""B-08 canonical Business IR and stable-ID diff acceptance tests."""
import copy
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GENERATOR = ROOT / "tools" / "BusinessForge.ModelGen" / "BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business" / "schema" / "project-manifest-v1.schema.json"
CRM = ROOT / "business" / "projects" / "crm.json"


def reverse_object_keys(value):
    if isinstance(value, dict):
        return {key: reverse_object_keys(value[key]) for key in reversed(list(value))}
    if isinstance(value, list):
        return [reverse_object_keys(item) for item in value]
    return value


def crm_with_stable_name_id():
    data = json.loads(CRM.read_text(encoding="utf-8"))
    lead = next(entity for entity in data["entities"] if entity["name"] == "Lead")
    name = next(field for field in lead["fields"] if field["name"] == "Name")
    name["id"] = "lead-name"
    return data


class BusinessIrContracts(unittest.TestCase):
    def run_generator(self, current, *extra):
        command = [
            "dotnet", "run", "--no-build", "--configuration", "Release",
            "--project", str(GENERATOR), "--",
            "--input", str(current), "--schema", str(SCHEMA),
            "--validate-only", "true", *extra,
        ]
        return subprocess.run(command, cwd=ROOT, capture_output=True, text=True)

    def write_manifest(self, folder, data):
        folder.mkdir(parents=True, exist_ok=True)
        (folder / "crm.json").write_text(json.dumps(data, indent=2), encoding="utf-8")

    def test_canonical_digest_is_invariant_to_json_object_key_order(self):
        data = crm_with_stable_name_id()
        with tempfile.TemporaryDirectory(prefix="bf-ir-order-") as temp:
            root = Path(temp)
            first = root / "first"
            second = root / "second"
            self.write_manifest(first, data)
            self.write_manifest(second, reverse_object_keys(data))

            first_result = self.run_generator(first, "--ir-preview", "true")
            second_result = self.run_generator(second, "--ir-preview", "true")
            self.assertEqual(first_result.returncode, 0, first_result.stdout + first_result.stderr)
            self.assertEqual(second_result.returncode, 0, second_result.stdout + second_result.stderr)
            first_ir = json.loads(first_result.stdout)[0]
            second_ir = json.loads(second_result.stdout)[0]
            self.assertEqual(first_ir["digest"], second_ir["digest"])
            self.assertEqual(first_ir["canonicalJson"], second_ir["canonicalJson"])

    def test_same_stable_id_rename_is_not_delete_plus_add(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        lead = next(entity for entity in new["entities"] if entity["name"] == "Lead")
        name = next(field for field in lead["fields"] if field.get("id") == "lead-name")
        name["name"] = "DisplayName"

        with tempfile.TemporaryDirectory(prefix="bf-ir-rename-") as temp:
            root = Path(temp)
            previous = root / "previous"
            current = root / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            changes = json.loads(result.stdout)[0]["changes"]
            rename = next(change for change in changes if change["stableId"] == "lead-name")
            self.assertEqual(rename["kind"], "Renamed")
            self.assertEqual(rename["before"], "Name")
            self.assertEqual(rename["after"], "DisplayName")
            self.assertFalse(any(change["kind"] in ("Added", "Deleted") for change in changes))

    def test_type_and_nullability_changes_have_explicit_risk(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        lead = next(entity for entity in new["entities"] if entity["name"] == "Lead")
        name = next(field for field in lead["fields"] if field.get("id") == "lead-name")
        name["type"] = "int"
        name["required"] = False

        with tempfile.TemporaryDirectory(prefix="bf-ir-breaking-") as temp:
            root = Path(temp)
            previous = root / "previous"
            current = root / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            changes = json.loads(result.stdout)[0]["changes"]
            by_kind = {change["kind"]: change for change in changes if change["stableId"] == "lead-name"}
            self.assertEqual(by_kind["TypeChanged"]["risk"], "Breaking")
            self.assertEqual(by_kind["NullabilityRelaxed"]["risk"], "NonBreaking")

    def test_changing_stable_id_is_delete_plus_add(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        lead = next(entity for entity in new["entities"] if entity["name"] == "Lead")
        name = next(field for field in lead["fields"] if field.get("id") == "lead-name")
        name["id"] = "lead-title"
        name["name"] = "Title"

        with tempfile.TemporaryDirectory(prefix="bf-ir-identity-") as temp:
            root = Path(temp)
            previous = root / "previous"
            current = root / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            changes = json.loads(result.stdout)[0]["changes"]
            self.assertTrue(any(c["stableId"] == "lead-name" and c["kind"] == "Deleted" for c in changes))
            self.assertTrue(any(c["stableId"] == "lead-title" and c["kind"] == "Added" for c in changes))


if __name__ == "__main__":
    unittest.main()
