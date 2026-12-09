#!/usr/bin/env python3
"""Check the canonical Flow schema, binding, compatibility and bounded simulator."""
import copy
import json
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DLL = ROOT / "src/BusinessForge.ModelGen/bin/Release/net10.0/BusinessForge.ModelGen.dll"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"
EXAMPLE = ROOT / "business/examples/flows/crm_flow.json"
SCENARIO = ROOT / "business/examples/crm-flow-simulation.json"
BASELINE = {
    "crm": "db1495a567f6f4fda31eb5245372e80edd82d70622d5dc715bf7514d0076a2cb",
    "hrm": "efd0ad35987a72615d11256cc32e8d985feff38871b78800c1777b187506810f",
    "inventory": "d55689c836cf47cecac1c3278c5ce8ecfb654c78c6eb217d81709c46e1cc0eab",
}


def invoke(directory, mode="--ir-preview", operand="true"):
    return subprocess.run(
        ["dotnet", str(DLL), "--input", str(directory), "--schema", str(SCHEMA),
         "--validate-only", "true", mode, str(operand)],
        cwd=ROOT, capture_output=True, text=True, timeout=30)


class FlowTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="bf-flow-test-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.input = self.root / "input"
        self.input.mkdir()
        self.manifest = json.loads(EXAMPLE.read_text())
        self.request = json.loads(SCENARIO.read_text())

    def run_flow(self, mode="--ir-preview", operand="true", error=None):
        (self.input / "crm_flow.json").write_text(json.dumps(self.manifest))
        result = invoke(self.input, mode, operand)
        if error:
            self.assertNotEqual(result.returncode, 0)
            self.assertIn(error, result.stderr)
            return None
        self.assertEqual(result.returncode, 0, result.stderr)
        return json.loads(result.stdout)

    def scenario(self, **kwargs):
        self.request.update(kwargs)
        path = self.root / "scenario.json"
        path.write_text(json.dumps(self.request))
        return self.run_flow("--flow-simulate", path)

    def test_legacy_digests_and_omitted_flows(self):
        result = invoke(ROOT / "business/projects")
        self.assertEqual(result.returncode, 0, result.stderr)
        snapshots = json.loads(result.stdout)
        self.assertEqual({s["ir"]["projectId"]: s["digest"] for s in snapshots}, BASELINE)
        self.assertTrue(all("businessFlows" not in s["ir"] for s in snapshots))
        original = self.manifest.pop("businessFlows")
        absent = self.run_flow()[0]
        self.manifest["businessFlows"] = []
        self.assertEqual(self.run_flow()[0], absent)
        self.manifest["businessFlows"] = original
        self.assertNotEqual(self.run_flow()[0]["digest"], absent["digest"])

    def test_branch_cases_and_step_bounds(self):
        for eligible, channel, final in [(False, "web", "reject"), (True, "web", "auto"), (True, "manual", "manual")]:
            with self.subTest(eligible=eligible, channel=channel):
                trace = self.scenario(inputs={"eligible": eligible, "channel": channel})
                self.assertEqual(trace["status"], "Completed")
                self.assertEqual(trace["trace"][-1]["nodeId"], final)
        self.assertEqual(self.scenario(maxSteps=1)["status"], "StepLimitReached")

    def test_unknown_fixture_input_fails(self):
        self.request["inputs"]["eligible"] = "yes"
        scenario_path = self.root / "scenario.json"
        scenario_path.write_text(json.dumps(self.request))
        self.run_flow("--flow-simulate", scenario_path, error="invalid fixture input")

    def test_rejects_invalid_nodes_edges_selector_and_versions(self):
        original = copy.deepcopy(self.manifest)
        for case, modify, error in [
            ("missing", lambda f: f["edges"][0].update(to="absent"), "missing node"),
            ("types", lambda f: f["inputs"][0].update(type="string"), "bool Flow input"),
            ("version", lambda f: f.update(version="9.0"), "schema invalid"),
            ("branches", lambda f: f["edges"][1].update(branch="false"), "Invalid outgoing branches"),
            ("loop", lambda f: f["edges"][3].update(to="eligible"), "Dependency cycle"),
            ("hidden", lambda f: f["nodes"].append({"id": "hidden", "operator": "end"}), "unreachable"),
            ("unsupported", lambda f: f["nodes"][1].update(operator="while"), "schema invalid"),
            ("extra", lambda f: f["nodes"][1].update(expression="x()"), "schema invalid"),
        ]:
            with self.subTest(case=case):
                self.manifest = copy.deepcopy(original)
                modify(self.manifest["businessFlows"][0])
                self.run_flow(error=error)

    def test_callable_binds_existing_feature_and_method_without_executing(self):
        flow = self.manifest["businessFlows"][0]
        flow["nodes"].extend([
            {"id": "feature", "operator": "executeFeature", "callable": {"id": "CRM.LEADS.ASSIGN", "version": "1.0.0"}},
            {"id": "method", "operator": "executeMethod", "callable": {"id": "EnsureLeadAssignable", "version": "1.0.0"}},
        ])
        flow["edges"][0]["to"] = "feature"
        flow["edges"].extend([
            {"id": "feature-to-method", "from": "feature", "to": "method", "branch": "next"},
            {"id": "method-to-eligible", "from": "method", "to": "eligible", "branch": "next"},
        ])
        ir = self.run_flow()[0]["ir"]
        callables = {n["id"]: n["callable"] for n in ir["businessFlows"][0]["nodes"] if n["callable"]}
        self.assertEqual(callables["method"]["kind"], "method")
        self.assertTrue(callables["method"]["input"])
        self.assertEqual(self.scenario()["status"], "CallableNotExecuted")
        flow["nodes"][-1]["callable"]["version"] = "9.0.0"
        self.run_flow(error="Unknown method callable")

    def test_ir_diff_reports_flow_addition(self):
        old = copy.deepcopy(self.manifest)
        old.pop("businessFlows")
        previous = self.root / "previous"
        previous.mkdir()
        (previous / "crm_flow.json").write_text(json.dumps(old))
        result = self.run_flow("--ir-diff", previous)
        self.assertEqual(result[0]["changes"][0]["kind"], "BusinessFlowContractAdded")


if __name__ == "__main__":
    unittest.main()
