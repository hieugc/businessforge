"""AR-02/AR-03/EX-02: deterministic plan DAG, adapter registry and safe process runner."""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from execution_graph import topological_order, validate_generation_plan, AdapterRegistry, ProcessRunner


def step(identifier, dependencies=(), outputs=(), implemented=True, adapter="test"):
    return {"id":identifier,"adapterId":adapter,"adapterVersion":"1.0.0",
            "dependsOn":list(dependencies),"outputRefs":list(outputs),
            "deterministicKey":"digest-"+identifier,"implemented":implemented}


class GraphTests(unittest.TestCase):
    def test_topological_order_is_stable_for_independent_nodes(self):
        steps = [step("c",["a"]),step("b",["a"]),step("a")]
        self.assertEqual([x["id"] for x in topological_order(steps)],["a","b","c"])

    def test_missing_dependency_and_cycles_are_rejected(self):
        with self.assertRaisesRegex(ValueError,"(?i)missing dependency"):
            topological_order([step("a",["unknown"])])
        with self.assertRaisesRegex(ValueError,"cycle"):
            topological_order([step("a",["b"]),step("b",["a"])])

    def test_duplicate_step_and_dependency_ids_are_rejected(self):
        with self.assertRaisesRegex(ValueError,"(?i)duplicate step"):
            topological_order([step("a"),step("a")])
        with self.assertRaisesRegex(ValueError,"(?i)duplicate dependency"):
            topological_order([step("a"),step("b",["a","a"])])


class PlanValidationTests(unittest.TestCase):
    def test_plan_rejects_traversal_and_duplicate_output_ownership(self):
        plan={"steps":[step("models",outputs=["src/A.cs"])],
              "outputs":[{"relativePath":"src/A.cs","required":True}]}
        self.assertEqual(validate_generation_plan(plan),["models"])
        plan["outputs"].append({"relativePath":"../outside.cs","required":True})
        with self.assertRaisesRegex(ValueError,"(?i)unsafe output"):
            validate_generation_plan(plan)
        plan["outputs"]=[{"relativePath":"src/A.cs"},{"relativePath":"src/a.cs"}]
        with self.assertRaisesRegex(ValueError,"(?i)duplicate output"):
            validate_generation_plan(plan)

    def test_step_outputs_must_be_declared(self):
        plan={"steps":[step("models",outputs=["src/Missing.cs"])],
              "outputs":[{"relativePath":"src/Other.cs"}]}
        with self.assertRaisesRegex(ValueError,"undeclared output"):
            validate_generation_plan(plan)


class AdapterTests(unittest.TestCase):
    def test_registry_requires_exact_adapter_version_and_rejects_duplicate(self):
        registry=AdapterRegistry()
        callback=lambda context: None
        registry.register("modelgen","1.0.0",callback)
        self.assertIs(registry.resolve("modelgen","1.0.0"),callback)
        with self.assertRaisesRegex(ValueError,"(?i)duplicate adapter"):
            registry.register("modelgen","1.0.0",callback)
        with self.assertRaisesRegex(ValueError,"(?i)unavailable adapter"):
            registry.resolve("modelgen","2.0.0")

    def test_orchestrator_executes_registered_adapters_in_dependency_order(self):
        from execution_graph import GenerationOrchestrator
        registry = AdapterRegistry()
        calls = []

        def scaffold(context):
            calls.append("scaffold")
            target = context["workspace"] / "src" / "App.Domain.csproj"
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text("<Project />")
            return {"created": "domain-project"}

        def model(context):
            calls.append("models")
            target = context["workspace"] / "src" / "Domain.g.cs"
            target.write_text("public sealed class Domain;")
            return {"created": "domain-model"}

        registry.register("scaffold", "1.0.0", scaffold)
        registry.register("modelgen", "1.0.0", model)
        plan = {
            "steps": [
                step("scaffold", outputs=["src/App.Domain.csproj"], adapter="scaffold"),
                step("models", ["scaffold"], outputs=["src/Domain.g.cs"], adapter="modelgen")
            ],
            "outputs": [
                {"relativePath": "src/App.Domain.csproj", "required": True},
                {"relativePath": "src/Domain.g.cs", "required": True}
            ]
        }
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            results = GenerationOrchestrator(registry).execute(plan, root)
            self.assertEqual(calls, ["scaffold", "models"])
            self.assertEqual([item["stepId"] for item in results], ["scaffold", "models"])
            self.assertEqual((root / "src/Domain.g.cs").read_text(), "public sealed class Domain;")

    def test_orchestrator_rejects_adapter_that_does_not_create_its_declared_output(self):
        from execution_graph import GenerationOrchestrator
        registry = AdapterRegistry()
        registry.register("empty", "1.0.0", lambda context: {"status": "done"})
        plan = {
            "steps": [step("models", outputs=["src/Missing.g.cs"], adapter="empty")],
            "outputs": [{"relativePath": "src/Missing.g.cs", "required": True}]
        }
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaisesRegex(ValueError, "(?i)did not produce declared output"):
                GenerationOrchestrator(registry).execute(plan, Path(tmp))

    def test_orchestrator_preflights_all_adapters_before_first_write(self):
        from execution_graph import GenerationOrchestrator
        registry=AdapterRegistry()
        called=[]
        registry.register("first","1.0.0",lambda context: called.append("first"))
        plan={"steps":[step("a",adapter="first"),step("b",["a"],adapter="missing")],
              "outputs":[]}
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaisesRegex(ValueError,"(?i)unavailable adapter"):
                GenerationOrchestrator(registry).execute(plan,Path(tmp))
        self.assertEqual(called,[])


class ProcessRunnerTests(unittest.TestCase):
    def test_metacharacters_are_passed_as_literal_arguments(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            result=ProcessRunner().run("python3",["-c","import sys;print(sys.argv[1])","x; touch should-not-exist"],
                                      cwd=root,workspace=root)
            self.assertEqual(result["exitCode"],0)
            self.assertEqual(result["stdout"].strip(),"x; touch should-not-exist")
            self.assertFalse((root/"should-not-exist").exists())

    def test_process_runner_rejects_unknown_command_and_outside_cwd(self):
        with tempfile.TemporaryDirectory() as tmp, tempfile.TemporaryDirectory() as outside:
            root=Path(tmp)
            with self.assertRaisesRegex(ValueError,"not allowlisted"):
                ProcessRunner().run("bash",["-c","echo unsafe"],cwd=root,workspace=root)
            with self.assertRaisesRegex(ValueError,"outside workspace"):
                ProcessRunner().run("python3",["--version"],cwd=Path(outside),workspace=root)


if __name__ == "__main__":
    unittest.main()
