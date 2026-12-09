"""Local push plans should be specific without hiding shared inputs."""
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "quality"))
from local_scope import CASES, classify, choose


class LocalScopeTests(unittest.TestCase):
    def test_docs_dont_compile_or_touch_postgresql(self):
        mode, features, _ = classify(["docs/contracts/backend-generation.md", "tasks/tasks.json"])
        self.assertEqual(mode, "docs")
        self.assertFalse(features)
        self.assertTrue(CASES[mode])

    def test_crm_slice_and_docs_use_acceptance(self):
        mode, features, _ = classify(["scripts/crm_lead_crud_binding.py", "docs/contracts/crm-lead-crud.md"])
        self.assertEqual((mode, features), ("crm-lead", ()))

    def test_actual_studio_group_and_docs(self):
        mode, features, _ = classify(["docs/README.md", "src/BusinessForge.Studio/src/features/generation/x.ts"])
        self.assertEqual((mode, features), ("studio", ("studio-generation",)))

    def test_quality_receipts_and_unknown_paths(self):
        self.assertEqual(classify([".githooks/pre-push", "tests/Unit/test_local_scope.py"])[0], "quality")
        for path in ("scripts/generate_application.py", "Directory.Packages.props", ".github/workflows/ci.yml"):
            self.assertEqual(classify(["docs/test.md", path])[0], "full")
        self.assertEqual(choose("0" * 40, "a" * 40)[0], "full")


if __name__ == "__main__":
    unittest.main()
