#!/usr/bin/env python3
"""Exercise AR-03 with the actual starter callbacks before the generator switch."""

import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

import generate_application as starter
from generation_artifacts import INVENTORY_PATH, verify_inventory
from starter_adapter_registry import StarterAdapters, execute_starter_plan


class StarterAdapterRegistrySmoke(unittest.TestCase):
    def test_inventory_starter_matches_baseline_and_reports_owned_outputs(self):
        manifest = ROOT / "business/projects/inventory.json"
        profile = json.loads(starter.PROFILE.read_text(encoding="utf-8"))
        runs = []

        class RegistryHandoff:
            # Exercise the agreed call site without changing the generator's registrations.
            def __init__(self, registry):
                self.registry = registry

            def execute(self, plan, stage):
                adapters = StarterAdapters(**{
                    step["id"]: self.registry.resolve(step["adapterId"], step["adapterVersion"])
                    for step in plan["steps"]
                })
                receipts = execute_starter_plan(plan, stage, profile=profile,
                                                toolchain=starter.TOOLCHAIN_SNAPSHOT, adapters=adapters)
                runs.append(receipts)
                return receipts

        with tempfile.TemporaryDirectory(prefix="bf-starter-registry-") as directory:
            root = Path(directory)
            baseline = starter.generate(manifest, root / "baseline", verify=True)
            with patch.object(starter, "GenerationOrchestrator", RegistryHandoff):
                first = starter.generate(manifest, root / "first", verify=True)
                second = starter.generate(manifest, root / "second", verify=True)

            baseline_inventory = self.read_json(baseline / INVENTORY_PATH)
            for path in (first, second):
                self.assertEqual(self.read_json(path / INVENTORY_PATH), baseline_inventory)
                self.assertEqual(verify_inventory(path, baseline_inventory), [])
                self.assertEqual(self.read_json(path / "reports/architecture-report.json")["status"], "Passed")
                self.assertEqual(self.read_json(path / "reports/release-build.json"), {
                    "configuration": "Release", "backend": "passed", "frontend": "passed", "scope": "starter",
                })
                self.assertEqual(self.read_json(path / "reports/test-report.json")["status"], "NotRun")

            expected_steps = ["scaffold", "models", "database", "backend", "frontend", "inspection", "verify"]
            self.assertEqual(len(runs), 2)
            self.assertEqual([step["stepId"] for step in runs[0]], expected_steps)
            self.assertEqual(runs[0], runs[1])
            plan = self.read_json(first / "generation-plan.json")["plan"]
            for receipt in runs[0]:
                step_id = receipt["stepId"]
                verified = receipt["result"]["verifiedOutputs"]
                required = {output["relativePath"] for output in plan["outputs"]
                            if output["required"] and output["generatorId"] == step_id}
                self.assertTrue(required <= {file["relativePath"] for file in verified}, step_id)

            # Project files can be enriched by later adapters. The final inventory covers their final bytes.
            build = (first / "reports/release-build.json").read_bytes()
            self.assertIn({"relativePath": "reports/release-build.json", "sizeBytes": len(build),
                           "sha256": hashlib.sha256(build).hexdigest()},
                          runs[0][-1]["result"]["verifiedOutputs"])

    @staticmethod
    def read_json(path):
        return json.loads(path.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
