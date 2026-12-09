"""P3: explicit detail grants and non-destructive custom source carry-forward."""
import copy
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from runtime_generation import compile_queries, compile_details, emit_query_endpoints
from generation_artifacts import inventory, carry_custom_source
from .test_runtime_generation import fixture


def detail_ir():
    ir = fixture()
    ir["features"].append({
        "id": "CRM.READ", "name": "ReadLead", "entityId": "Lead", "kind": "query",
        "implementation": "generated", "steps": ["authorize", "query"],
        "input": [{"name": "leadId", "typeRef": "uuid", "required": True, "collection": False}],
        "output": [{"typeRef": "Lead", "collection": False}],
        "api": {"method": "GET", "path": "/api/leads/{leadId}", "operationId": "crm_read"}
    })
    ir["permissions"][0]["grants"].append({
        "featureId": "CRM.READ", "action": "Read", "scopeKind": "owner", "scopeFieldId": "lead-owner"
    })
    return ir


class DetailTests(unittest.TestCase):
    def test_explicit_read_is_scoped_before_lookup_and_not_a_list(self):
        ir = detail_ir()
        queries, _ = compile_queries(ir)
        details, skipped = compile_details(ir, queries)
        self.assertEqual(len(queries), 1)
        self.assertEqual(skipped, [])
        self.assertEqual(details[0]["workspaceRoles"], [])
        self.assertEqual(details[0]["ownerRoles"], [{"role": "Viewer", "field": "OwnerId"}])
        source = emit_query_endpoints(ir, queries, details)
        detail = source[source.index('/api/leads/{leadId:guid}'):]
        self.assertIn('workspace_id', detail)
        self.assertIn('FindFirst("sub")', detail)
        self.assertLess(detail.index("e.OwnerId == actorId"), detail.index("e.Id == businessKey"))
        self.assertIn("Results.NotFound()", detail)
        self.assertIn("RequireAuthorization()", detail)
        self.assertNotIn("SaveChanges", detail)

    def test_read_requires_its_own_grant_and_no_global_access(self):
        ir = detail_ir()
        grant = ir["permissions"][0]["grants"][-1]
        for action, scope in [("List", "workspace"), ("Read", "global")]:
            grant.update(action=action, scopeKind=scope)
            self.assertEqual(compile_details(ir)[0], [])

    def test_unsupported_contract_never_exposes_route(self):
        ir = detail_ir()
        feature = ir["features"][-1]
        feature["api"]["path"] = "/api/leads/{other}"
        self.assertEqual(compile_details(ir)[0], [])
        feature["api"]["path"] = "/api/leads/{leadId}"
        feature["steps"].append("save")
        self.assertEqual(compile_details(ir)[0], [])

    def test_operation_ids_cannot_collide_with_lists(self):
        ir = detail_ir()
        ir["features"][-1]["api"]["operationId"] = "CRM_LIST"
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            compile_details(ir, compile_queries(ir)[0])

    def test_parameter_names_do_not_create_ambiguous_route(self):
        ir = detail_ir()
        duplicate = copy.deepcopy(ir["features"][-1])
        duplicate["id"] = "CRM.READ2"
        duplicate["input"][0]["name"] = "other"
        duplicate["api"].update(path="/api/leads/{other}", operationId="read2")
        ir["features"].append(duplicate)
        ir["permissions"][0]["grants"].append({"featureId":"CRM.READ2","action":"Read","scopeKind":"workspace"})
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            compile_details(ir)


class OwnershipTests(unittest.TestCase):
    def create_previous(self, root):
        (root / "reports").mkdir(parents=True)
        (root / "generation-plan.json").write_text(json.dumps({"plan":{"projectId":"crm"}}))
        (root / "Generated.cs").write_text("original")
        custom = root / "src/App.Application/Custom/Handler.cs"
        custom.parent.mkdir(parents=True)
        custom.write_bytes(b"custom v1\n")
        (root / "reports/source-inventory.json").write_text(json.dumps(inventory(root)))
        return custom

    def test_custom_changes_preserved_without_modifying_previous(self):
        with tempfile.TemporaryDirectory() as tmp:
            previous, stage = Path(tmp)/"previous", Path(tmp)/"stage"
            custom = self.create_previous(previous)
            custom.write_bytes(b"custom v2\r\n")
            extra = custom.parent / "New.cs"
            extra.write_bytes(b"new\n")
            stage.mkdir()
            (stage/"Generated.cs").write_text("generated v2")
            paths = carry_custom_source(previous, stage, "crm")
            self.assertEqual(paths, ["src/App.Application/Custom/Handler.cs", "src/App.Application/Custom/New.cs"])
            self.assertEqual((stage/custom.relative_to(previous)).read_bytes(), custom.read_bytes())
            self.assertEqual((stage/extra.relative_to(previous)).read_bytes(), extra.read_bytes())
            self.assertEqual((previous/"Generated.cs").read_text(), "original")

    def test_generated_drift_and_wrong_project_fail_closed(self):
        with tempfile.TemporaryDirectory() as tmp:
            previous, stage = Path(tmp)/"previous", Path(tmp)/"stage"
            self.create_previous(previous)
            stage.mkdir()
            with self.assertRaisesRegex(ValueError, "project"):
                carry_custom_source(previous, stage, "hrm")
            (previous/"Generated.cs").write_text("local edit")
            with self.assertRaisesRegex(ValueError, "generated"):
                carry_custom_source(previous, stage, "crm")
            self.assertEqual(list(stage.iterdir()), [])

    def test_custom_conflict_and_unsafe_files_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            previous, stage = Path(tmp)/"previous", Path(tmp)/"stage"
            custom = self.create_previous(previous)
            collision = stage/custom.relative_to(previous)
            collision.parent.mkdir(parents=True)
            collision.write_text("already exists")
            with self.assertRaisesRegex(ValueError, "collision"):
                carry_custom_source(previous, stage, "crm")
            self.assertEqual(collision.read_text(), "already exists")
            collision.unlink()
            (custom.parent/"Bad.g.cs").write_text("generated")
            with self.assertRaises(ValueError):
                carry_custom_source(previous, stage, "crm")

    def test_declared_generated_file_in_custom_root_cannot_be_carried_forward(self):
        with tempfile.TemporaryDirectory() as tmp:
            previous, stage = Path(tmp) / "previous", Path(tmp) / "stage"
            custom = self.create_previous(previous)
            relative = custom.relative_to(previous).as_posix()
            (previous / "generation-plan.json").write_text(json.dumps({
                "plan": {"projectId": "crm", "outputs": [{"relativePath": relative, "owner": "Generated"}]},
            }))
            (previous / "reports/source-inventory.json").write_text(json.dumps(inventory(previous)))
            stage.mkdir()
            self.assertEqual(carry_custom_source(previous, stage, "crm"), [])
            custom.write_text("unsigned change")
            with self.assertRaisesRegex(ValueError, "generated source differs"):
                carry_custom_source(previous, stage, "crm")

    def test_nested_custom_path_collision_is_rejected_before_copying_any_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            previous, stage = Path(tmp) / "previous", Path(tmp) / "stage"
            custom = self.create_previous(previous)
            nested = custom.parent / "Templates" / "Formatter.cs"
            nested.parent.mkdir()
            nested.write_text("custom")
            blocker = stage / nested.parent.relative_to(previous)
            blocker.parent.mkdir(parents=True)
            blocker.write_text("generated")

            with self.assertRaisesRegex(ValueError, "collision"):
                carry_custom_source(previous, stage, "crm")
            self.assertFalse((stage / custom.relative_to(previous)).exists())
            self.assertEqual(blocker.read_text(), "generated")


if __name__ == "__main__":
    unittest.main()
