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
    "crm": "8de01e2339ba1731d5b15c3b170b55db1978894b32a305b7c3cba5cff46165cc",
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

    def add_bound_methods(self):
        flow = self.manifest["businessFlows"][0]
        flow["inputs"].extend([{"id": "lead", "type": "uuid"}, {"id": "owner", "type": "uuid"}])
        self.request["inputs"].update(lead="a0975404-c153-41d4-bffc-dee7854311db",
                                      owner="c04ad68f-4300-4253-a3e0-ffe543082205")
        self.manifest["methods"].append({
            "id": "ObserveAssignment", "version": "1.0.0", "isAsync": False,
            "sideEffect": "pure", "scope": "workspace", "implementation": "custom",
            "handlerKey": "methods.ObserveAssignment", "sourcePath": "src/Custom/ObserveAssignment.cs",
            "input": [{"id": "decision", "name": "Decision", "typeRef": "bool", "required": True}],
            "output": {"id": "observed", "name": "Observed", "typeRef": "bool", "required": True}
        })
        flow["nodes"].extend([
            {"id": "assignability", "operator": "executeMethod",
             "callable": {"id": "EnsureLeadAssignable", "version": "1.0.0"},
             "bindings": [{"input": "lead-id", "port": "lead"}, {"input": "owner-id", "port": "owner"}]},
            {"id": "observe", "operator": "executeMethod",
             "callable": {"id": "ObserveAssignment", "version": "1.0.0"},
             "bindings": [{"input": "decision", "node": "assignability", "port": "assignment-allowed"}]},
        ])
        flow["edges"][0]["to"] = "assignability"
        flow["edges"].extend([
            {"id": "next-observe", "from": "assignability", "to": "observe", "branch": "next"},
            {"id": "next-eligible", "from": "observe", "to": "eligible", "branch": "next"},
        ])
        self.request["callableFixtures"] = {
            "assignability": {"inputs": {"lead-id": self.request["inputs"]["lead"],
                                         "owner-id": self.request["inputs"]["owner"]},
                              "outputs": {"assignment-allowed": False}},
            "observe": {"inputs": {"decision": False}, "outputs": {"observed": True}},
        }
        return flow

    def test_fixture_simulates_typed_callable_ports_without_side_effects(self):
        flow = self.add_bound_methods()
        preview = self.run_flow()[0]
        flow["nodes"][-2]["bindings"].reverse()
        self.assertEqual(self.run_flow()[0], preview)
        scenario = self.scenario()
        self.assertEqual(scenario["status"], "Completed")
        self.assertEqual([step["nodeId"] for step in scenario["trace"]],
                         ["start", "assignability", "observe", "eligible", "channel", "auto"])
        self.assertEqual(self.scenario(maxSteps=2)["status"], "StepLimitReached")

    def test_branch_can_follow_a_required_typed_callable_output(self):
        flow = self.add_bound_methods()
        node = next(node for node in flow["nodes"] if node["id"] == "eligible")
        node.update(inputNode="assignability", input="assignment-allowed")
        self.assertTrue(self.request["inputs"]["eligible"])
        self.assertEqual(self.scenario()["trace"][-1]["nodeId"], "reject")
        node.update(inputNode="observe", input="unknown")
        self.run_flow(error="required scalar bool output on every path")

    def test_fixture_rejects_wrong_shape_port_and_input_values(self):
        self.add_bound_methods()
        original = copy.deepcopy(self.request)
        for name, mutator, error in [
            ("different input", lambda f: f["observe"]["inputs"].update(decision=True), "fixture input mismatch"),
            ("wrong output", lambda f: f["assignability"]["outputs"].update({"assignment-allowed": "false"}), "invalid or unsupported"),
            ("unknown node", lambda f: f.update(unknown={}), "Unknown callable fixture node"),
        ]:
            with self.subTest(name=name):
                self.request = copy.deepcopy(original)
                mutator(self.request["callableFixtures"])
                path = self.root / "scenario.json"
                path.write_text(json.dumps(self.request))
                self.run_flow("--flow-simulate", path, error=error)

    def test_binding_rejects_incompatible_and_path_dependent_outputs(self):
        flow = self.add_bound_methods()
        original = copy.deepcopy(self.manifest)
        flow["nodes"][-2]["bindings"][0]["port"] = "channel"
        self.run_flow(error="incompatible Flow input")
        self.manifest = original
        flow = self.manifest["businessFlows"][0]
        flow["nodes"] = [node for node in flow["nodes"] if node["id"] != "reject"]
        next(edge for edge in flow["edges"] if edge["id"] == "enter")["to"] = "eligible"
        next(edge for edge in flow["edges"] if edge["branch"] == "true")["to"] = "assignability"
        next(edge for edge in flow["edges"] if edge["branch"] == "false")["to"] = "observe"
        next(edge for edge in flow["edges"] if edge["id"] == "next-eligible")["to"] = "channel"
        self.run_flow(error="compatible output on every path")

    def add_legacy_assign_lead(self):
        flow = {"id": "legacy-assign-lead", "version": "1.0",
                "legacyFeature": {"id": "CRM.LEADS.ASSIGN", "version": "1.0.0", "aliases": [
                    {"step": "external-api:HRM", "id": "LookupOwnerInHrm", "version": "1.0.0"},
                    {"step": "background:Notify", "id": "NotifyOwner", "version": "1.0.0"},
                ]}}
        self.manifest["businessFlows"] = [flow]
        for callable_id, effect in [("LookupOwnerInHrm", "external"), ("NotifyOwner", "background")]:
            self.manifest["methods"].append({
                "id": callable_id, "version": "1.0.0", "isAsync": True, "sideEffect": effect,
                "scope": "workspace", "implementation": "custom", "handlerKey": "methods." + callable_id,
                "sourcePath": "src/Custom/" + callable_id + ".cs",
                "input": [{"id": "owner-id", "name": "ownerId", "typeRef": "uuid", "required": True}],
                "output": {"id": "accepted", "name": "Accepted", "typeRef": "bool", "required": True},
            })
        return flow

    def test_legacy_assign_lead_normalizes_exact_order_with_typed_references(self):
        declaration = self.add_legacy_assign_lead()
        snapshot = self.run_flow()[0]
        flow = snapshot["ir"]["businessFlows"][0]
        self.assertEqual(flow["legacySource"],
                         {"featureId": "CRM.LEADS.ASSIGN", "version": "1.0.0", "scope": "workspace"})
        self.assertEqual([node["operator"] for node in flow["nodes"]],
                         ["start", "authorize", "validate", "executeMethod", "externalCall", "save", "enqueueBackground", "end"])
        self.assertEqual([node["legacyStep"] for node in flow["nodes"] if "legacyStep" in node],
                         ["authorize", "validate", "call-feature:EnsureLeadAssignable",
                          "external-api:HRM", "save", "background:Notify"])
        self.assertEqual(flow["nodes"][4]["callable"]["id"], "LookupOwnerInHrm")
        self.assertEqual(flow["nodes"][4]["bindings"], [{"input": "owner-id", "port": "owner-id"}])
        self.assertEqual([(edge["from"], edge["to"]) for edge in flow["edges"]],
                         list(zip([n["id"] for n in flow["nodes"][:-1]], [n["id"] for n in flow["nodes"][1:]])))
        declaration["legacyFeature"]["aliases"].reverse()
        self.assertEqual(self.run_flow()[0], snapshot)
        preview = self.scenario(flowId=flow["id"], inputs={
            "lead-id": "a0975404-c153-41d4-bffc-dee7854311db",
            "owner-id": "c04ad68f-4300-4253-a3e0-ffe543082205"})
        self.assertEqual(preview["status"], "LegacyFlowPreviewOnly")
        self.assertEqual(preview["trace"], [])

    def test_legacy_graph_fails_closed_for_hrm_alias_and_scope(self):
        self.add_legacy_assign_lead()
        original = copy.deepcopy(self.manifest)
        for case, alter, error in [
            ("missing", lambda aliases: aliases.pop(0), "unresolved external-api:HRM at step-004"),
            ("unknown version", lambda aliases: aliases[0].update(version="9.0.0"), "LookupOwnerInHrm@9.0.0 does not exist"),
            ("wrong effect", lambda aliases: aliases[0].update(id="NotifyOwner"), "check scope, async behavior, kind and side effect"),
            ("duplicate", lambda aliases: aliases.append(aliases[0]), "duplicate alias"),
        ]:
            with self.subTest(case=case):
                self.manifest = copy.deepcopy(original)
                alter(self.manifest["businessFlows"][0]["legacyFeature"]["aliases"])
                self.run_flow(error=error)
        self.manifest = copy.deepcopy(original)
        next(method for method in self.manifest["methods"] if method["id"] == "LookupOwnerInHrm")["scope"] = "global"
        self.run_flow(error="check scope, async behavior, kind and side effect")
        self.manifest = copy.deepcopy(original)
        next(method for method in self.manifest["methods"] if method["id"] == "LookupOwnerInHrm")["input"][0]["typeRef"] = "string"
        self.run_flow(error="no compatible source parameter for external-api:HRM")

    def test_cycle_diagnostic_lists_each_node_on_cycle(self):
        flow = self.manifest["businessFlows"][0]
        next(edge for edge in flow["edges"] if edge["from"] == "channel" and edge["branch"] == "case")["to"] = "eligible"
        self.run_flow(error="eligible -> channel -> eligible")

    def parallel_fixture(self):
        flow = self.manifest["businessFlows"][0]
        flow.update(version="1.1", inputs=[{"id": "lead", "type": "uuid"}, {"id": "owner", "type": "uuid"}])
        self.request["inputs"] = {
            "lead": "11111111-1111-4111-8111-111111111111",
            "owner": "22222222-2222-4222-8222-222222222222",
        }
        def call(node):
            return {"id": node, "operator": "executeMethod",
                    "callable": {"id": "EnsureLeadAssignable", "version": "1.0.0"},
                    "bindings": [{"input": "lead-id", "port": "lead"}, {"input": "owner-id", "port": "owner"}]}
        def edge(edge_id, source, target, branch="next"):
            return {"id": edge_id, "from": source, "to": target, "branch": branch}
        flow["nodes"] = [
            {"id": "entry", "operator": "start"}, {"id": "fork", "operator": "parallel", "join": "merge"},
            call("left"), call("right"), {"id": "merge", "operator": "join"}, {"id": "end", "operator": "end"},
        ]
        flow["edges"] = [edge("a", "entry", "fork"), edge("b", "fork", "left", "parallel"),
                         edge("c", "fork", "right", "parallel"), edge("d", "left", "merge"),
                         edge("e", "right", "merge"), edge("f", "merge", "end")]
        return flow

    def test_parallel_graph_binds_repeatably_but_does_not_execute(self):
        flow = self.parallel_fixture()
        first = self.run_flow()
        flow["nodes"].reverse()
        flow["edges"].reverse()
        self.assertEqual(first, self.run_flow())
        trace = self.scenario()
        self.assertEqual(trace["status"], "ParallelExecutionNotSupported")
        self.assertEqual([step["nodeId"] for step in trace["trace"]], ["entry", "fork"])
        flow["version"] = "1.0"
        self.run_flow(error="Parallel groups require Flow 1.1")

    def test_parallel_branches_with_two_writes_fail_closed(self):
        self.parallel_fixture()
        target = next(method for method in self.manifest["methods"] if method["id"] == "EnsureLeadAssignable")
        target["sideEffect"] = "write"
        self.run_flow(error="Parallel write conflict in fork: left and right")

    def test_parallel_graph_cannot_bypass_declared_join(self):
        flow = self.parallel_fixture()
        flow["edges"][4]["to"] = "end"
        self.run_flow(error="Branch right can end at end without reaching merge")

    def test_parallel_graph_cannot_enter_branch_before_fork(self):
        flow = self.parallel_fixture()
        flow["inputs"].append({"id": "eligible", "type": "bool"})
        flow["nodes"].append({"id": "bypass", "operator": "if", "input": "eligible"})
        flow["edges"][0]["to"] = "bypass"
        flow["edges"].extend([
            {"id": "g", "from": "bypass", "to": "fork", "branch": "true"},
            {"id": "h", "from": "bypass", "to": "left", "branch": "false"},
        ])
        self.run_flow(error="incoming path outside the branch at left")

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
