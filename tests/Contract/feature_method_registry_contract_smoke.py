"""EX-01: manifest methods resolve once and shared feature calls are type-checked."""
import copy
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GEN = ROOT / "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"


def manifest_with_reused_method():
    manifest = json.loads((ROOT / "business/projects/crm.json").read_text(encoding="utf-8"))
    assign = next(item for item in manifest["features"] if item["id"] == "CRM.LEADS.ASSIGN")
    assign["steps"] = ["call-feature:EnsureLeadAssignable" if step == "check-workspace-membership" else step
                       for step in assign["steps"]]
    manifest["methods"] = [{
        "id": "EnsureLeadAssignable",
        "version": "1.0.0",
        "input": copy.deepcopy(assign["input"]),
        "output": {
            "id": "allowed",
            "name": "Allowed",
            "typeRef": "bool",
            "required": True
        },
        "isAsync": True,
        "sideEffect": "read",
        "scope": "workspace",
        "implementation": "custom",
        "handlerKey": "methods.EnsureLeadAssignable",
        "sourcePath": "src/Custom/EnsureLeadAssignable.cs"
    }]
    second = copy.deepcopy(assign)
    second["id"] = "CRM.LEADS.REASSIGN"
    second["name"] = "ReassignLead"
    second["api"] = {
        "method": "POST",
        "path": "/api/leads/{leadId}/reassign",
        "operationId": "crm_leads_reassign"
    }
    manifest["features"].append(second)
    return manifest


class FeatureMethodRegistryContracts(unittest.TestCase):
    def invoke(self, manifest):
        with tempfile.TemporaryDirectory(prefix="bf-ex01-contract-") as tmp:
            folder = Path(tmp)
            (folder / "crm.json").write_text(json.dumps(manifest), encoding="utf-8")
            return subprocess.run(
                [
                    "dotnet", "run", "--no-build", "--configuration", "Release",
                    "--project", str(GEN), "--",
                    "--input", str(folder), "--schema", str(SCHEMA),
                    "--validate-only", "true", "--ir-preview", "true"
                ],
                cwd=ROOT, capture_output=True, text=True, timeout=90
            )

    def test_two_features_resolve_the_same_versioned_method_descriptor(self):
        result = self.invoke(manifest_with_reused_method())
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        snapshots = json.loads(result.stdout)
        self.assertEqual(len(snapshots), 1)
        ir = snapshots[0]["ir"]
        method = next(item for item in ir["callables"] if item["id"] == "EnsureLeadAssignable")
        self.assertEqual(method["kind"], "method")
        self.assertEqual(method["version"], "1.0.0")
        self.assertEqual(method["input"][0]["typeRef"], "uuid")
        references = [
            step
            for feature in ir["features"]
            for step in feature["steps"]
            if step == "call-feature:EnsureLeadAssignable"
        ]
        self.assertEqual(len(references), 2)

    def test_call_site_guid_string_mismatch_fails_before_ir_emission(self):
        manifest = manifest_with_reused_method()
        second = next(item for item in manifest["features"] if item["id"] == "CRM.LEADS.REASSIGN")
        second["input"][0]["typeRef"] = "string"
        result = self.invoke(manifest)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Callable input signature mismatch", result.stdout + result.stderr)

    def test_unknown_method_reference_fails_before_ir_emission(self):
        manifest = manifest_with_reused_method()
        manifest["methods"] = []
        result = self.invoke(manifest)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Unknown callable", result.stdout + result.stderr)

    def test_duplicate_method_id_and_version_is_rejected(self):
        manifest = manifest_with_reused_method()
        manifest["methods"].append(copy.deepcopy(manifest["methods"][0]))
        result = self.invoke(manifest)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Duplicate callable ID/version", result.stdout + result.stderr)

    def test_semver_prerelease_and_build_metadata_are_accepted_by_manifest(self):
        manifest = manifest_with_reused_method()
        version = "1.0.0-alpha.1+build.5"
        manifest["features"][0]["version"] = version
        manifest["methods"][0]["version"] = version
        for feature in manifest["features"]:
            feature["steps"] = [
                f"call-feature:EnsureLeadAssignable@{version}"
                if step == "call-feature:EnsureLeadAssignable"
                else step
                for step in feature["steps"]
            ]

        result = self.invoke(manifest)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        snapshots = json.loads(result.stdout)
        method = next(
            item for item in snapshots[0]["ir"]["callables"]
            if item["id"] == "EnsureLeadAssignable"
        )
        self.assertEqual(method["version"], version)

    def test_manifest_rejects_semver_core_with_leading_zero(self):
        manifest = manifest_with_reused_method()
        manifest["methods"][0]["version"] = "01.0.0"
        result = self.invoke(manifest)
        self.assertNotEqual(result.returncode, 0)


if __name__ == "__main__":
    unittest.main()
