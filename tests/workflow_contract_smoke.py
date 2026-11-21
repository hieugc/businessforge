"""B-05 workflow transition contract tests. Run after the .NET FullBuild target."""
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


def valid_workflow():
    data = json.loads(CRM.read_text(encoding="utf-8"))
    trigger_features = [
        {
            "id": "CRM.LEADS.QUALIFY",
            "name": "Qualify",
            "entityId": "Lead",
            "kind": "action",
            "implementation": "custom",
            "input": [{"id": "lead-id", "name": "leadId", "typeRef": "uuid", "required": True}],
            "output": {"id": "lead-result", "name": "Lead", "typeRef": "Lead", "required": True},
            "steps": ["authorize", "validate", "save"],
        },
        {
            "id": "CRM.LEADS.REOPEN",
            "name": "Reopen",
            "entityId": "Lead",
            "kind": "action",
            "implementation": "custom",
            "input": [{"id": "lead-id", "name": "leadId", "typeRef": "uuid", "required": True}],
            "output": {"id": "lead-result", "name": "Lead", "typeRef": "Lead", "required": True},
            "steps": ["authorize", "validate", "save"],
        },
    ]
    existing_feature_ids = {feature["id"] for feature in data["features"]}
    data["features"].extend(feature for feature in trigger_features if feature["id"] not in existing_feature_ids)
    data["workflows"] = [{
        "id": "CRM.LEADS.LIFECYCLE",
        "name": "LeadLifecycle",
        "entityId": "Lead",
        "statusType": "LeadStatus",
        "stateField": "Status",
        "initialStateId": "New",
        "states": [
            {"id": "New", "terminal": False},
            {"id": "Qualified", "terminal": False},
            {"id": "Converted", "terminal": True, "terminalErrorCode": "LEAD_TERMINAL"},
        ],
        "transitions": [
            {"id": "QUALIFY", "fromStateId": "New", "toStateId": "Qualified",
             "triggerId": "CRM.LEADS.QUALIFY", "guardIds": []},
            {"id": "CONVERT", "fromStateId": "Qualified", "toStateId": "Converted",
             "triggerId": "CRM.LEADS.ASSIGN", "guardIds": []},
        ],
    }]
    return data


class WorkflowContracts(unittest.TestCase):
    def invoke(self, data, *, preview_state=None, generate=False):
        with tempfile.TemporaryDirectory(prefix="bf-workflow-contract-") as temp:
            root = Path(temp)
            source = root / "manifests"
            source.mkdir()
            (source / "crm.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
            command = [
                "dotnet", "run", "--no-build", "--configuration", "Release", "--project", str(GENERATOR), "--",
                "--input", str(source), "--schema", str(SCHEMA),
            ]
            if generate:
                command += ["--csharp", str(root / "output-cs"), "--typescript", str(root / "output-ts")]
            else:
                command += ["--validate-only", "true"]
            if preview_state is not None:
                command += ["--workflow-preview", "CRM.LEADS.LIFECYCLE", "--state", preview_state]
            result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True)
            return result.returncode, result.stdout + result.stderr, (
                (root / "output-cs").exists() or (root / "output-ts").exists()
            )

    def test_new_to_qualified_is_available_via_qualify(self):
        code, output, _ = self.invoke(valid_workflow(), preview_state="New")
        self.assertEqual(code, 0, output)
        self.assertIn('"id":"QUALIFY"', output)
        self.assertIn('"triggerId":"CRM.LEADS.QUALIFY"', output)
        self.assertIn('"triggerName":"Qualify"', output)

    def test_terminal_state_returns_stable_error_code(self):
        code, output, _ = self.invoke(valid_workflow(), preview_state="Converted")
        self.assertEqual(code, 0, output)
        self.assertIn('"errorCode":"LEAD_TERMINAL"', output)
        self.assertIn('"transitions":[]', output)

    def test_unknown_state_is_rejected_before_output(self):
        data = valid_workflow()
        data["workflows"][0]["transitions"][0]["fromStateId"] = "MissingState"
        code, output, created = self.invoke(data, generate=True)
        self.assertNotEqual(code, 0)
        self.assertIn("Unknown workflow state", output)
        self.assertFalse(created)

    def test_unknown_trigger_feature_is_rejected_before_output(self):
        data = valid_workflow()
        data["workflows"][0]["transitions"][0]["triggerId"] = "CRM.LEADS.MISSING"
        code, output, created = self.invoke(data, generate=True)
        self.assertNotEqual(code, 0)
        self.assertIn("Unknown workflow trigger", output)
        self.assertFalse(created)

    def test_allowed_cycle_is_not_rejected(self):
        data = valid_workflow()
        data["workflows"][0]["transitions"].append({
            "id": "REOPEN",
            "fromStateId": "Qualified",
            "toStateId": "New",
            "triggerId": "CRM.LEADS.REOPEN",
            "guardIds": [],
        })
        code, output, _ = self.invoke(data)
        self.assertEqual(code, 0, output)



    def test_schema_rejects_non_boolean_terminal_flag(self):
        data = valid_workflow()
        data["workflows"][0]["states"][0]["terminal"] = "false"
        code, output, created = self.invoke(data)
        self.assertNotEqual(code, 0)
        self.assertIn("schema invalid", output)
        self.assertFalse(created)

if __name__ == "__main__":
    unittest.main()
