"""BE-01 / FE-01: isolated application scaffold planning and output safety."""
import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
SPEC = importlib.util.spec_from_file_location("application_scaffold", ROOT / "scripts/generate_application.py")
scaffold = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(scaffold)

class ApplicationScaffoldTests(unittest.TestCase):
    def test_solution_file_uses_supported_slnx_document_without_template_format_flag(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            solution = scaffold.create_solution_file(root)
            self.assertEqual(solution.name, "App.slnx")
            self.assertTrue(solution.is_file())
            import xml.etree.ElementTree as ET
            self.assertEqual(ET.parse(solution).getroot().tag, "Solution")

    def test_rejects_absolute_and_traversal_output_paths(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for path in ("/tmp/outside", "../outside", "src/../../outside", "src\\escape"):
                with self.subTest(path=path), self.assertRaises(ValueError):
                    scaffold.safe_path(root, path)

    def test_rejects_existing_target_without_overwriting(self):
        with tempfile.TemporaryDirectory() as tmp:
            target = Path(tmp) / "crm"
            target.mkdir()
            owned = target / "custom.cs"
            owned.write_text("custom", encoding="utf-8")
            with self.assertRaises(FileExistsError):
                scaffold.validate_target(target)
            self.assertEqual(owned.read_text(), "custom")

    def test_rejects_symlink_path_inside_stage(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "stage"
            outside = Path(tmp) / "outside"
            root.mkdir()
            outside.mkdir()
            (root / "link").symlink_to(outside, target_is_directory=True)
            with self.assertRaises(ValueError):
                scaffold.safe_path(root, "link/file.cs")

    def test_project_reference_plan_rejects_cycle_or_unknown_project(self):
        projects = [{"projectId": x} for x in ("Domain", "Application", "Infrastructure", "Web")]
        with self.assertRaises(ValueError):
            scaffold.validate_graph(projects, [{"fromProject": "Domain", "toProject": "Web"}])
        with self.assertRaises(ValueError):
            scaffold.validate_graph(projects, [{"fromProject": "Web", "toProject": "Unknown"}])

if __name__ == "__main__":
    unittest.main()
