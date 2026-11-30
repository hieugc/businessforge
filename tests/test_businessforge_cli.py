"""C-01/C-02: project manifest CLI and guarded snapshot publication."""
import contextlib
import hashlib
import io
import json
import sys
import tempfile
import unittest
from unittest.mock import patch
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from businessforge_cli import create_project_manifest, import_manifest, list_projects, diff_sources, apply_snapshot, run_project_tool, main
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


class ProjectToolReceiptTests(unittest.TestCase):
    class FakeRunner:
        def __init__(self, results):
            self.results = list(results)
            self.calls = []

        def run(self, command, arguments, *, cwd, workspace):
            self.calls.append((command, list(arguments), Path(cwd), Path(workspace)))
            return self.results.pop(0)

    @staticmethod
    def result(exit_code=0, stdout="ok", stderr=""):
        return {"exitCode": exit_code, "stdout": stdout, "stderr": stderr}

    def test_build_returns_machine_readable_success_receipt_and_builds_frontend(self):
        with tempfile.TemporaryDirectory(prefix="bf app with spaces ") as tmp:
            app = Path(tmp).resolve()
            (app / "App.slnx").write_text("<Solution />")
            (app / "frontend").mkdir()
            (app / "frontend/package.json").write_text("{}")
            runner = self.FakeRunner([self.result(), self.result(), self.result()])
            with patch("businessforge_cli.ProcessRunner", return_value=runner):
                receipt = run_project_tool("build", app)

            self.assertEqual(receipt["status"], "Passed")
            self.assertEqual(receipt["exitCode"], 0)
            self.assertEqual([call[1][0] for call in runner.calls], [
                "build", "ci", "run"
            ])
            self.assertEqual(runner.calls[0][2], app)
            self.assertEqual(runner.calls[1][2], app / "frontend")
            self.assertEqual(runner.calls[2][2], app / "frontend")
            self.assertTrue(all(call[3] == app for call in runner.calls))

    def test_build_failure_preserves_exit_code_and_stops_before_frontend(self):
        with tempfile.TemporaryDirectory(prefix="bf-build-failure-") as tmp:
            app = Path(tmp).resolve()
            (app / "frontend").mkdir()
            (app / "frontend/package.json").write_text("{}")
            runner = self.FakeRunner([self.result(7, "", "compiler failed")])
            output = io.StringIO()
            with patch("businessforge_cli.ProcessRunner", return_value=runner), contextlib.redirect_stdout(output):
                exit_code = main(["build", str(app)])

            self.assertEqual(exit_code, 7)
            self.assertEqual(len(runner.calls), 1)
            receipt = json.loads(output.getvalue())
            self.assertEqual(receipt["status"], "Failed")
            self.assertEqual(receipt["stderr"], "compiler failed")

    def test_test_command_fails_closed_when_no_test_project_exists(self):
        with tempfile.TemporaryDirectory(prefix="bf-no-tests-") as tmp:
            app = Path(tmp)
            runner = self.FakeRunner([])
            with patch("businessforge_cli.ProcessRunner", return_value=runner):
                receipt = run_project_tool("test", app)
            self.assertEqual(receipt["status"], "Failed")
            self.assertEqual(receipt["exitCode"], 2)
            self.assertIn("No generated test project", receipt["stderr"])
            self.assertEqual(runner.calls, [])

    def test_test_command_preserves_failure_receipt_for_paths_with_spaces(self):
        with tempfile.TemporaryDirectory(prefix="bf generated app ") as tmp:
            app = Path(tmp).resolve()
            tests = app / "tests"
            tests.mkdir()
            (tests / "Generated.Tests.csproj").write_text("<Project />")
            runner = self.FakeRunner([self.result(1, "test output", "assertion failed")])
            with patch("businessforge_cli.ProcessRunner", return_value=runner):
                receipt = run_project_tool("test", app)
            self.assertEqual(receipt["status"], "Failed")
            self.assertEqual(receipt["exitCode"], 1)
            self.assertEqual(receipt["stderr"], "assertion failed")
            self.assertEqual(runner.calls[0][1], ["test", "App.slnx", "--configuration", "Release"])


if __name__ == "__main__":
    unittest.main()
