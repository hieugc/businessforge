"""B-08 canonical Business IR and stable-ID diff acceptance tests."""
import copy
import hashlib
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



    def test_reference_projects_retain_relationship_delete_behavior(self):
        result = self.run_generator(CRM.parent, "--ir-preview", "true")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        snapshots = {s["ir"]["projectId"]: s for s in json.loads(result.stdout)}
        self.assertEqual(set(snapshots), {"crm", "hrm", "inventory"})
        for project, expected in (("crm", "setNull"), ("hrm", "restrict"), ("inventory", "restrict")):
            with self.subTest(project=project):
                snapshot = snapshots[project]
                self.assertEqual(snapshot["ir"]["relationships"][0]["onDelete"], expected)
                self.assertEqual(json.loads(snapshot["canonicalJson"]), snapshot["ir"])
                self.assertEqual(hashlib.sha256(snapshot["canonicalJson"].encode("utf-8")).hexdigest(), snapshot["digest"])

    def test_relationship_delete_policy_change_updates_digest_and_diff(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        new["relationships"][0]["onDelete"] = "cascade"
        with tempfile.TemporaryDirectory(prefix="bf-ir-delete-policy-") as temp:
            previous, current = Path(temp) / "previous", Path(temp) / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            diff = json.loads(result.stdout)[0]
            self.assertNotEqual(diff["baseDigest"], diff["headDigest"])
            change = next(c for c in diff["changes"] if c["kind"] == "DeleteBehaviorChanged")
            self.assertEqual((change["before"], change["after"], change["risk"]),
                             ("setNull", "cascade", "Breaking"))

    def test_many_to_many_join_table_is_preserved_and_diffed(self):
        old = crm_with_stable_name_id()
        old["relationships"] = [{
            "id": "lead-contacts", "name": "Contacts", "from": "Lead", "to": "Contact",
            "cardinality": "manyToMany", "inverseName": "Leads", "joinTable": "lead_contacts"
        }]
        new = copy.deepcopy(old)
        new["relationships"][0]["joinTable"] = "lead_contact_links"
        with tempfile.TemporaryDirectory(prefix="bf-ir-join-table-") as temp:
            previous, current = Path(temp) / "previous", Path(temp) / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            preview = self.run_generator(current, "--ir-preview", "true")
            self.assertEqual(preview.returncode, 0, preview.stdout + preview.stderr)
            self.assertEqual(json.loads(preview.stdout)[0]["ir"]["relationships"][0]["joinTable"], "lead_contact_links")
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            diff = json.loads(result.stdout)[0]
            self.assertNotEqual(diff["baseDigest"], diff["headDigest"])
            change = next(c for c in diff["changes"] if c["kind"] == "JoinTableChanged")
            self.assertEqual((change["stableId"], change["before"], change["after"], change["risk"]),
                             ("lead-contacts", "lead_contacts", "lead_contact_links", "Breaking"))



    def test_feature_execution_steps_preserve_order_and_change_digest(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        feature = next(f for f in new["features"] if f["id"] == "CRM.LEADS.ASSIGN")
        steps = feature["steps"]
        steps[2], steps[3] = steps[3], steps[2]
        with tempfile.TemporaryDirectory(prefix="bf-ir-feature-steps-") as temp:
            previous, current = Path(temp) / "previous", Path(temp) / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            preview = self.run_generator(current, "--ir-preview", "true")
            self.assertEqual(preview.returncode, 0, preview.stdout + preview.stderr)
            ir = json.loads(preview.stdout)[0]["ir"]
            actual = next(f for f in ir["features"] if f["id"] == feature["id"])
            self.assertEqual(actual["steps"], steps)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            diff = json.loads(result.stdout)[0]
            self.assertNotEqual(diff["baseDigest"], diff["headDigest"])
            change = next(c for c in diff["changes"] if c["kind"] == "ExecutionStepsChanged")
            self.assertEqual(change["stableId"], feature["id"])
            self.assertEqual(change["risk"], "Breaking")
            self.assertEqual(json.loads(change["after"]), steps)

    def test_reusable_method_signature_changes_are_diffed_by_id_and_version(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        new["methods"][0]["output"]["typeRef"] = "string"

        with tempfile.TemporaryDirectory(prefix="bf-ir-callable-") as temp:
            previous, current = Path(temp) / "previous", Path(temp) / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            diff = json.loads(result.stdout)[0]
            self.assertNotEqual(diff["baseDigest"], diff["headDigest"])
            change = next(c for c in diff["changes"] if c["kind"] == "CallableContractChanged")
            self.assertEqual(change["stableId"], "EnsureLeadAssignable@1.0.0")
            self.assertEqual(change["risk"], "Breaking")

    def test_duplicate_field_stable_ids_are_rejected_before_generation(self):
        data = crm_with_stable_name_id()
        contact = next(e for e in data["entities"] if e["name"] == "Contact")
        next(f for f in contact["fields"] if f["name"] == "CustomerCode")["id"] = "lead-name"
        with tempfile.TemporaryDirectory(prefix="bf-ir-duplicate-field-") as temp:
            current = Path(temp)
            self.write_manifest(current, data)
            result = self.run_generator(current, "--ir-preview", "true")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Duplicate field stable ID: lead-name", result.stderr + result.stdout)

    def test_duplicate_entity_stable_ids_are_rejected_before_generation(self):
        data = crm_with_stable_name_id()
        for entity in data["entities"]:
            entity["id"] = "duplicate-entity"
        with tempfile.TemporaryDirectory(prefix="bf-ir-duplicate-entity-") as temp:
            current = Path(temp)
            self.write_manifest(current, data)
            result = self.run_generator(current, "--ir-preview", "true")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Duplicate entity stable ID: duplicate-entity", result.stderr + result.stdout)



    def test_stable_entity_rename_does_not_move_its_fields(self):
        old = {"schemaVersion":"1.0", "project":"crm", "types":[],
               "entities":[{"id":"record-1","name":"OldRecord",
                            "fields":[{"name":"Id","type":"uuid","required":True},
                                      {"id":"record-label","name":"Label","type":"string","required":False}]}]}
        new = copy.deepcopy(old)
        new["entities"][0]["name"] = "NewRecord"
        with tempfile.TemporaryDirectory(prefix="bf-ir-entity-rename-") as temp:
            previous, current = Path(temp) / "previous", Path(temp) / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            changes = json.loads(result.stdout)[0]["changes"]
            self.assertTrue(any(c["kind"] == "EntityRenamed" and c["stableId"] == "record-1" for c in changes))
            self.assertFalse(any(c["kind"] in ("Added", "Deleted", "OwnerChanged") for c in changes))

    def test_migration_review_requires_backfill_for_new_required_field(self):
        old = crm_with_stable_name_id()
        new = copy.deepcopy(old)
        lead = next(e for e in new["entities"] if e["name"] == "Lead")
        lead["fields"].extend([{"name":"RequiredCode","type":"string","required":True},
                               {"name":"OptionalCode","type":"string","required":False}])
        with tempfile.TemporaryDirectory(prefix="bf-migration-review-") as temp:
            previous, current = Path(temp) / "previous", Path(temp) / "current"
            self.write_manifest(previous, old)
            self.write_manifest(current, new)
            result = self.run_generator(current, "--ir-diff", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            diff = json.loads(result.stdout)[0]
            changes = {c["stableId"]:c for c in diff["changes"] if c["kind"] == "Added"}
            self.assertEqual(changes["Lead.RequiredCode"]["risk"], "Breaking")
            self.assertEqual(changes["Lead.OptionalCode"]["risk"], "NonBreaking")
            result = self.run_generator(current, "--migration-review", str(previous))
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            report = json.loads(result.stdout)[0]
            self.assertEqual(report["status"], "ApprovalRequired")
            self.assertFalse(report["sqlGenerated"])
            self.assertTrue(any(i["stableId"] == "Lead.RequiredCode" and i["code"] == "BACKFILL_REQUIRED" for i in report["risks"]))


if __name__ == "__main__":
    unittest.main()
