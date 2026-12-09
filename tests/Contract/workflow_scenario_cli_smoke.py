"""Run after dotnet build src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj -c Release."""
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
CLI = ["dotnet", str(ROOT / "src/BusinessForge.ModelGen/bin/Release/net10.0/BusinessForge.ModelGen.dll"),
       "--input", str(ROOT / "business/projects"),
       "--schema", str(ROOT / "business/schema/project-manifest-v1.schema.json")]


def run(*args):
    return subprocess.run([*CLI, *args], capture_output=True, text=True, check=False)


class WorkflowScenarioCliTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="businessforge-workflow-scenario-")
        self.addCleanup(temporary.cleanup)
        self.path = Path(temporary.name) / "scenario.json"
        ir = run("--validate-only", "true", "--ir-preview", "true")
        self.assertEqual(ir.returncode, 0, ir.stderr)
        digest = next(item["digest"] for item in json.loads(ir.stdout) if item["ir"]["projectId"] == "crm")
        self.scenario = {
            "id": "crm-converted-assignment",
            "irDigest": digest,
            "workflowId": "CRM.LEADS.LIFECYCLE",
            "featureId": "CRM.LEADS.ASSIGN",
            "givenState": "Converted",
            "input": {"lead-id": "11111111-1111-4111-8111-111111111111",
                      "owner-id": "22222222-2222-4222-8222-222222222222"},
            "expected": {"state": "Converted", "errorCode": "LEAD_TERMINAL"},
            "fixtures": [],
        }

    def preview(self, *args):
        return run("--validate-only", "true", "--workflow-scenario", str(self.path), *args)

    def test_pass_mismatch_and_stale_revision_are_visible(self):
        for expected_status in ["passed", "failed", "unsupported"]:
            with self.subTest(expected_status=expected_status):
                if expected_status == "failed":
                    self.scenario["expected"]["errorCode"] = "NOT_THE_ACTUAL_CODE"
                if expected_status == "unsupported":
                    self.scenario["irDigest"] = "0" * 64
                self.path.write_text(json.dumps(self.scenario), encoding="utf-8")
                result = self.preview()
                self.assertEqual(result.returncode, 0, result.stderr)
                payload = json.loads(result.stdout)
                self.assertEqual(expected_status, payload["status"])
                self.assertEqual("fixture-only-workflow-preview", payload["mode"])
                self.assertEqual(result.stdout, self.preview().stdout)
                if expected_status == "unsupported":
                    self.assertEqual("IR_REVISION_MISMATCH", payload["reason"])
                    self.assertIsNone(payload["actual"])
                else:
                    self.assertEqual("LEAD_TERMINAL", payload["actual"]["errorCode"])
                    self.assertEqual(self.scenario["expected"], payload["expected"])

    def test_rule_scenario_runs_crm_numeric_rule_and_preserves_expected(self):
        scenario = {
            "caseId": "crm-amount",
            "featureId": self.scenario["featureId"],
            "irDigest": self.scenario["irDigest"],
            "ruleIds": ["LEAD_AMOUNT_MIN"],
            "given": {},
            "input": {"lead-amount": -1},
            "expected": {"LEAD_AMOUNT_MIN": "AMOUNT_MIN"},
            "fixtureRefs": [],
            "profile": "fixture-only",
        }

        def preview():
            self.path.write_text(json.dumps({"project": "crm", "scenario": scenario, "fixtures": {}}), encoding="utf-8")
            result = run("--validate-only", "true", "--rule-scenario", str(self.path))
            self.assertEqual(result.returncode, 0, result.stderr)
            return json.loads(result.stdout)

        observed = preview()
        self.assertEqual("fixture-only-rule-preview", observed["mode"])
        self.assertEqual("passed", observed["status"])
        self.assertEqual("AMOUNT_MIN", observed["trace"][0]["actual"])
        scenario["input"]["lead-amount"] = 0
        mismatch = preview()
        self.assertEqual("failed", mismatch["status"])
        self.assertIsNone(mismatch["trace"][0]["actual"])
        self.assertEqual("AMOUNT_MIN", mismatch["trace"][0]["expected"])
        scenario["input"]["lead-amount"] = "0"
        unsupported = preview()
        self.assertEqual("unsupported", unsupported["status"])
        self.assertEqual("UNSUPPORTED_RULE_VALUE", unsupported["diagnostics"][0]["code"])
        self.assertEqual([], unsupported["trace"])

    def test_preview_is_exclusive_and_rejects_invalid_or_oversize_documents(self):
        self.path.write_text(json.dumps(self.scenario), encoding="utf-8")
        result = run("--workflow-scenario", str(self.path))
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("require --validate-only true", result.stderr)
        result = self.preview("--workflow-preview", "CRM.LEADS.LIFECYCLE", "--state", "Converted")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Choose only one preview operation", result.stderr)
        valid = json.dumps(self.scenario)
        invalid_documents = [
            valid.replace('"id":', '"id":"duplicate","id":', 1),
            valid.replace('"expected":', '"unexpected":', 1),
            valid.replace('"fixtures": []', '"fixtures": [null]', 1),
            valid + " " * (64 * 1024),
        ]
        for document in invalid_documents:
            with self.subTest(length=len(document)):
                self.path.write_text(document, encoding="utf-8")
                result = self.preview()
                self.assertNotEqual(result.returncode, 0)
                self.assertEqual("", result.stdout)
                self.assertIn("BusinessForge.ModelGen:", result.stderr)


if __name__ == "__main__":
    unittest.main()
