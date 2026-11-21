"""B-06 role, permission and scope contract tests. Run after Release FullBuild."""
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


def permission_manifest():
    data = json.loads(CRM.read_text(encoding="utf-8"))
    data["roles"] = [
        {"id": "Viewer", "parents": []},
        {"id": "Editor", "parents": ["Viewer"]},
    ]
    data["grants"] = [
        {"roleId": "Viewer", "featureId": "CRM.LEADS.LIST", "action": "List", "scopeKind": "workspace"},
        {"roleId": "Editor", "featureId": "CRM.LEADS.ASSIGN", "action": "Update", "scopeKind": "workspace"},
    ]
    return data


class PermissionContracts(unittest.TestCase):
    def invoke(self, data, *, role="crm.Editor"):
        with tempfile.TemporaryDirectory(prefix="bf-permission-contract-") as temp:
            root = Path(temp)
            source = root / "manifests"
            source.mkdir()
            (source / "crm.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
            command = [
                "dotnet", "run", "--no-build", "--configuration", "Release",
                "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA),
                "--validate-only", "true", "--permissions-preview", role,
            ]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            return result.returncode, result.stdout + result.stderr

    def test_viewer_receives_only_list_permission(self):
        code, output = self.invoke(permission_manifest(), role="crm.Viewer")
        self.assertEqual(code, 0, output)
        self.assertIn('"action":"List"', output)
        self.assertNotIn('"action":"Update"', output)

    def test_editor_inherits_viewer_list_and_gets_workspace_update(self):
        code, output = self.invoke(permission_manifest(), role="Editor")
        self.assertEqual(code, 0, output)
        self.assertIn('"action":"List"', output)
        self.assertIn('"action":"Update"', output)
        self.assertIn('"scopeKind":"workspace"', output)

    def test_owner_scope_requires_a_real_owner_field_id(self):
        data = permission_manifest()
        data["grants"].append({
            "roleId": "Editor", "featureId": "CRM.LEADS.ASSIGN",
            "action": "Update", "scopeKind": "owner", "scopeFieldId": "missing-owner-field",
        })
        code, output = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Unknown permission scope field", output)

    def test_owner_scope_resolves_uuid_field_by_stable_id(self):
        data = permission_manifest()
        data["grants"].append({
            "roleId": "Editor", "featureId": "CRM.LEADS.ASSIGN",
            "action": "Read", "scopeKind": "owner", "scopeFieldId": "lead-owner-id",
        })
        code, output = self.invoke(data)
        self.assertEqual(code, 0, output)
        self.assertIn('"scopeFieldId":"lead-owner-id"', output)

    def test_permission_matrix_is_independent_of_role_and_grant_order(self):
        data = permission_manifest()
        code_a, output_a = self.invoke(data)
        data["roles"].reverse()
        data["grants"].reverse()
        code_b, output_b = self.invoke(data)
        self.assertEqual(code_a, 0, output_a)
        self.assertEqual(code_b, 0, output_b)
        self.assertEqual(json.loads(output_a), json.loads(output_b))

    def test_role_inheritance_cycle_is_rejected(self):
        data = permission_manifest()
        data["roles"][0]["parents"] = ["Editor"]
        code, output = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("Role inheritance cycle", output)



    def test_required_policy_is_resolved_for_editor_update(self):
        data = permission_manifest()
        with tempfile.TemporaryDirectory(prefix="bf-permission-policy-") as temp:
            root = Path(temp)
            source = root / "manifests"
            source.mkdir()
            (source / "crm.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
            command = [
                "dotnet", "run", "--no-build", "--configuration", "Release",
                "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA),
                "--validate-only", "true",
                "--permission-role", "crm.Editor",
                "--permission-feature", "CRM.LEADS.ASSIGN",
                "--permission-action", "Update",
            ]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            self.assertIn('"scopeKind":"workspace"', result.stdout)

    def test_required_policy_denies_missing_viewer_update(self):
        data = permission_manifest()
        with tempfile.TemporaryDirectory(prefix="bf-permission-deny-") as temp:
            root = Path(temp)
            source = root / "manifests"
            source.mkdir()
            (source / "crm.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
            command = [
                "dotnet", "run", "--no-build", "--configuration", "Release",
                "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA),
                "--validate-only", "true",
                "--permission-role", "crm.Viewer",
                "--permission-feature", "CRM.LEADS.ASSIGN",
                "--permission-action", "Update",
            ]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("Permission denied", result.stdout + result.stderr)

if __name__ == "__main__":
    unittest.main()
