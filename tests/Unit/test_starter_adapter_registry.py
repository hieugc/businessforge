import hashlib
import sys
import tempfile
import unittest
from pathlib import Path
from threading import Event

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from starter_adapter_registry import StarterAdapters, execute_starter_plan, verify_starter_ownership


class StarterAdapterRegistryTests(unittest.TestCase):
    PROFILE = {"id": "modular-monolith", "version": "1.0.0"}
    TOOLCHAIN = "dotnet-sdk:10.0.404;npgsql-ef:10.0.3;node:22"

    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.calls = []
        self.cancelled = Event()
        self.plan = {
            "profileId": self.PROFILE["id"], "profileVersion": self.PROFILE["version"],
            "toolchainDigest": hashlib.sha256(self.TOOLCHAIN.encode()).hexdigest(),
            "steps": [
                {"id": "models", "adapterId": "modelgen", "adapterVersion": "1.0.0",
                 "dependsOn": ["scaffold"], "implemented": True, "outputRefs": ["Model.g.cs"]},
                {"id": "scaffold", "adapterId": "dotnet-sdk-template", "adapterVersion": "10.0.404",
                 "dependsOn": [], "implemented": True, "outputRefs": ["App.csproj"]},
            ],
            "outputs": [
                {"relativePath": "App.csproj", "generatorId": "scaffold", "required": True, "owner": "Generated"},
                {"relativePath": "Model.g.cs", "generatorId": "models", "required": True, "owner": "Generated"},
                {"relativePath": "Optional.g.cs", "generatorId": "models", "required": False, "owner": "Generated"},
            ],
        }

    def test_profile_plan_and_artifact_receipts_are_deterministic(self):
        result = self.execute()
        self.assertEqual(self.calls, ["scaffold", "models"])
        self.assertEqual(result[1]["result"]["verifiedOutputs"], [
            {"relativePath": "Model.g.cs", "sha256": hashlib.sha256(b"models").hexdigest(), "sizeBytes": 6},
        ])
        self.assertEqual(result, self.execute())

    def test_profile_toolchain_and_missing_adapter_fail_before_first_write(self):
        with self.assertRaisesRegex(ValueError, "profile version"):
            self.execute(profile={**self.PROFILE, "version": "2.0.0"})
        with self.assertRaisesRegex(ValueError, "pinned toolchain"):
            self.execute(toolchain=self.TOOLCHAIN + ";node:24")
        self.plan["steps"][0]["adapterVersion"] = "9.0.0"
        with self.assertRaisesRegex(ValueError, "Unavailable adapter modelgen@9.0.0"):
            self.execute()
        self.assertEqual(self.calls, [])
        self.assertEqual(list(self.root.iterdir()), [])

    def test_step_cannot_claim_another_adapters_output_or_custom_file(self):
        self.plan["steps"][0]["outputRefs"] = ["App.csproj"]
        with self.assertRaisesRegex(ValueError, "does not own declared output"):
            self.execute()
        self.plan["outputs"][0]["owner"] = "Custom"
        with self.assertRaisesRegex(ValueError, "only claim generator-owned outputs"):
            self.execute()
        self.assertEqual(self.calls, [])

    def test_missing_bootstrap_or_unselected_owner_fails_before_running(self):
        self.plan["outputs"].append({"relativePath": "plan.json", "generatorId": "bootstrap",
                                     "required": True, "owner": "Generated"})
        with self.assertRaisesRegex(ValueError, "Required bootstrap output is missing"):
            self.execute()
        (self.root / "plan.json").write_text("{}")
        self.plan["outputs"].append({"relativePath": "Frontend.ts", "generatorId": "frontend",
                                     "required": True, "owner": "Generated"})
        with self.assertRaisesRegex(ValueError, "has no selected step"):
            self.execute()
        self.assertEqual(self.calls, [])

    def test_cancellation_and_symlink_output_stop_before_dependent_adapter(self):
        def stop(context):
            self.emit(context)
            self.cancelled.set()
            return {}

        with self.assertRaisesRegex(InterruptedError, "before publication"):
            self.execute(scaffold=stop)
        self.assertEqual(self.calls, ["scaffold"])
        self.cancelled.clear()
        (self.root / "App.csproj").unlink()

        def link(context):
            (context["workspace"] / "App.csproj").symlink_to("absent")
            return {}

        with self.assertRaisesRegex(ValueError, "Symlink"):
            self.execute(scaffold=link)
        self.assertEqual(self.calls, ["scaffold"])

    def test_publish_rejects_unclaimed_outputs_and_does_not_infer_custom(self):
        self.execute()
        path = "src/App.Application/Custom/Team.cs"
        custom = self.root / path
        custom.parent.mkdir(parents=True)
        custom.write_text("developer source", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Undeclared starter output"):
            verify_starter_ownership(self.plan, self.root)
        verify_starter_ownership(self.plan, self.root, [path])
        self.plan["outputs"].append({"relativePath": path, "generatorId": "models", "owner": "Generated"})
        with self.assertRaisesRegex(ValueError, "Carried custom source"):
            verify_starter_ownership(self.plan, self.root, [path])

    def execute(self, *, profile=None, toolchain=None, scaffold=None):
        return execute_starter_plan(self.plan, self.root, profile=profile or self.PROFILE,
            toolchain=toolchain or self.TOOLCHAIN, cancelled=self.cancelled,
            adapters=StarterAdapters(scaffold or self.emit, self.emit, self.emit,
                                     self.emit, self.emit, self.emit, self.emit))

    def emit(self, context):
        step_id = context["step"]["id"]
        self.calls.append(step_id)
        for relative in context["declaredOutputs"]:
            (context["workspace"] / relative).write_bytes(step_id.encode())
        return {"step": step_id}
