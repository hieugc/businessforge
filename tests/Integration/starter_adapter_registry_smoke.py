#!/usr/bin/env python3
"""Generate Inventory twice through the official AR-03 starter registry in Release."""

import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

from generate_application import frontend, generate
from generation_artifacts import INVENTORY_PATH, verify_inventory


class StarterAdapterRegistrySmoke(unittest.TestCase):
    def test_official_inventory_generation_has_deterministic_source_and_owned_receipts(self):
        manifest = ROOT / "business/projects/inventory.json"

        with tempfile.TemporaryDirectory(prefix="bf-starter-registry-") as directory:
            root = Path(directory)
            first_steps, second_steps = [], []
            first = generate(manifest, root / "first", verify=True, step_receipts=first_steps)
            second = generate(manifest, root / "second", verify=True, step_receipts=second_steps)

            first_inventory = self.read_json(first / INVENTORY_PATH)
            self.assertEqual(self.read_json(second / INVENTORY_PATH), first_inventory)
            for path in (first, second):
                self.assertEqual(verify_inventory(path, first_inventory), [])
                architecture = self.read_json(path / "reports/architecture-report.json")
                self.assertEqual(architecture["status"], "Passed")
                self.assertEqual(architecture["semanticAnalysis"], {
                    "status": "Passed",
                    "checkedProjects": ["App.Application", "App.Domain", "App.Infrastructure", "App.Web"],
                    "checkedRules": ["roslyn-layer-symbol-dependencies", "roslyn-web-dbcontext-construction"],
                })
                self.assertEqual(self.read_json(path / "reports/release-build.json"), {
                    "configuration": "Release", "backend": "passed", "frontend": "passed", "scope": "starter",
                })
                self.assertEqual(self.read_json(path / "reports/test-report.json")["status"], "NotRun")
                self.assertFalse(self.read_json(path / "reports/generation-result.json")["productionReady"])

            expected_steps = ["scaffold", "models", "database", "backend", "frontend", "inspection", "verify"]
            self.assertEqual([step["stepId"] for step in first_steps], expected_steps)
            self.assertEqual(first_steps, second_steps)
            plan = self.read_json(first / "generation-plan.json")["plan"]
            outputs = {output["relativePath"]: output for output in plan["outputs"]}
            self.assertLessEqual(set(first_inventory["files"]), outputs.keys())
            for receipt in first_steps:
                step_id = receipt["stepId"]
                verified = receipt["result"]["verifiedOutputs"]
                observed = {file["relativePath"] for file in verified}
                self.assertEqual(len(observed), len(verified), step_id)
                owned = {path for path, output in outputs.items()
                         if output["generatorId"] == step_id and output["owner"] == "Generated"}
                required = {path for path in owned if outputs[path]["required"]}
                self.assertTrue(required <= observed <= owned, step_id)
                for file in verified:
                    self.assertRegex(file["sha256"], r"^[0-9a-f]{64}$")
                    self.assertGreaterEqual(file["sizeBytes"], 0)

            # The last adapter's bytes are still final; earlier project files can be enriched by later adapters.
            verify = first_steps[-1]["result"]["verifiedOutputs"]
            for file in verify:
                payload = (first / file["relativePath"]).read_bytes()
                self.assertEqual(file["sha256"], hashlib.sha256(payload).hexdigest())
                self.assertEqual(file["sizeBytes"], len(payload))

    def test_undeclared_adapter_output_stops_official_publication(self):
        manifest = ROOT / "business/projects/inventory.json"

        def emit_extra(stage, *args, **kwargs):
            frontend(stage, *args, **kwargs)
            (stage / "reports/unplanned.json").write_text("{}", encoding="utf-8")

        with tempfile.TemporaryDirectory(prefix="bf-undeclared-starter-") as directory:
            target = Path(directory).resolve() / "blocked"
            receipts = []
            with patch("generate_application.frontend", side_effect=emit_extra):
                with self.assertRaisesRegex(ValueError, r"Undeclared starter output: reports/unplanned.json"):
                    generate(manifest, target, step_receipts=receipts)
            self.assertFalse(target.exists())
            self.assertEqual(receipts, [])

    @staticmethod
    def read_json(path):
        return json.loads(path.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
