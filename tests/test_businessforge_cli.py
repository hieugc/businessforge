"""C-01/C-02: project manifest CLI and guarded snapshot publication."""
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from businessforge_cli import create_project_manifest, import_manifest, list_projects, diff_sources, apply_snapshot
from generation_artifacts import inventory


class ProjectCommandTests(unittest.TestCase):
    def test_create_and_list_multiple_projects_without_overwrite(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            create_project_manifest(root, "crm", "CRM", "Customer management")
            create_project_manifest(root, "hrm", "HRM", "People management")
            self.assertEqual([item["project"] for item in list_projects(root)], ["crm", "hrm"])
            with self.assertRaises(FileExistsError):
                create_project_manifest(root, "crm", "CRM", "")
            with self.assertRaises(ValueError):
                create_project_manifest(root, "../escape", "Invalid", "")

    def test_import_preserves_source_bytes_and_rejects_duplicate_slug(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "external.json"
            original = b'{\n  "schemaVersion": "1.0", "project": "inventory", "entities": []\n}\n'
            source.write_bytes(original)
            imported = import_manifest(source, root / "workspace")
            self.assertEqual(imported.name, "inventory.json")
            self.assertEqual(source.read_bytes(), original)
            self.assertEqual(imported.read_bytes(), original)
            with self.assertRaises(FileExistsError):
                import_manifest(source, root / "workspace")

    def test_import_rejects_project_filename_mismatch_and_invalid_manifest(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "bad.json"
            source.write_text(json.dumps({"schemaVersion":"1.0","project":"../escape","entities":[]}))
            with self.assertRaises(ValueError):
                import_manifest(source, root / "workspace")


class GenerationCommandsTests(unittest.TestCase):
    def test_diff_reports_added_removed_and_modified_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            previous, current = root/"previous", root/"current"
            previous.mkdir()
            current.mkdir()
            (previous/"same.txt").write_text("same")
            (previous/"changed.txt").write_text("old")
            (previous/"removed.txt").write_text("gone")
            (current/"same.txt").write_text("same")
            (current/"changed.txt").write_text("new")
            (current/"added.txt").write_text("new")
            result = diff_sources(previous, current)
            self.assertEqual(result["added"], ["added.txt"])
            self.assertEqual(result["removed"], ["removed.txt"])
            self.assertEqual(result["modified"], ["changed.txt"])

    def test_apply_requires_expected_inventory_digest_and_absent_target(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root/"source"
            source.mkdir()
            (source/"App.slnx").write_text("<Solution />")
            (source/"reports").mkdir()
            record = inventory(source)
            inventory_file = source/"reports/source-inventory.json"
            inventory_file.write_text(json.dumps(record,indent=2)+"\n")
            digest = hashlib.sha256(inventory_file.read_bytes()).hexdigest()
            target = root/"published"
            with self.assertRaisesRegex(ValueError,"digest"):
                apply_snapshot(source,target,"0"*64)
            result = apply_snapshot(source,target,digest)
            self.assertEqual(result,target)
            self.assertEqual((target/"App.slnx").read_text(),"<Solution />")
            with self.assertRaises(FileExistsError):
                apply_snapshot(source,target,digest)


if __name__ == "__main__":
    unittest.main()
