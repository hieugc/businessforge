"""C-01/C-02: project manifest CLI and guarded snapshot publication."""
import contextlib
import hashlib
import io
import json
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from businessforge_cli import create_project_manifest, import_manifest, list_projects, diff_sources, apply_snapshot, inspect_checkout, write_diff_receipt, run_project_tool, main
from generation_artifacts import inventory


class ProjectCommandTests(unittest.TestCase):
    def test_create_and_list_multiple_projects_without_overwrite(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            create_project_manifest(root, "crm", "CRM", "Customer management")
            create_project_manifest(root, "hrm", "HRM", "People management")
            self.assertEqual([item["project"] for item in list_projects(root)], ["crm", "hrm"])
            self.assertEqual(json.loads((root / "crm.json").read_text())["name"], "CRM")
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


    def test_checkout_preview_import_does_not_modify_git_source_and_detects_drift(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            checkout, catalog = root / "source repo", root / "catalog"
            subprocess.run(["git", "init", "-q", str(checkout)], check=True)
            manifest = checkout / "business.json"
            raw = b'{"schemaVersion":"1.0","project":"local_app","entities":[]}\n'
            manifest.write_bytes(raw)
            custom = checkout / "custom.cs"
            custom.write_bytes(b"// developer-owned\n")
            original = inventory(checkout)
            preview = inspect_checkout(checkout, catalog, "business.json")
            self.assertEqual(preview["status"], "Preview")
            self.assertFalse(catalog.exists())
            self.assertEqual(inventory(checkout), original)
            manifest.write_bytes(raw + b" ")
            with self.assertRaisesRegex(ValueError, "changed before apply"):
                inspect_checkout(checkout, catalog, "business.json", preview["manifestSha256"])
            self.assertFalse(catalog.exists())
            manifest.write_bytes(raw)
            result = inspect_checkout(checkout, catalog, "business.json", preview["manifestSha256"])
            self.assertEqual(result["status"], "Imported")
            self.assertEqual((catalog / "local_app.json").read_bytes(), raw)
            self.assertEqual(inventory(checkout), original)
            self.assertEqual(inspect_checkout(checkout, catalog, "business.json")["status"], "Conflict")
            with self.assertRaises(FileExistsError):
                inspect_checkout(checkout, catalog, "business.json", preview["manifestSha256"])

    def test_checkout_import_refuses_traversal_symlinks_and_writes_inside_checkout(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            checkout = root / "repo"
            subprocess.run(["git", "init", "-q", str(checkout)], check=True)
            external = root / "external.json"
            external.write_text('{"schemaVersion":"1.0","project":"local_app","entities":[]}')
            (checkout / "business.json").symlink_to(external)
            with self.assertRaisesRegex(ValueError, "relative manifest"):
                inspect_checkout(checkout, root / "catalog", "../external.json")
            with self.assertRaisesRegex(ValueError, "Symbolic links"):
                inspect_checkout(checkout, root / "catalog", "business.json")
            with self.assertRaises(ValueError):
                inspect_checkout(checkout, checkout / "catalog", "business.json")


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


    def test_diff_rejects_absent_directory_and_apply_rejects_symlink_or_drift(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "original"
            (source / "reports").mkdir(parents=True)
            asset = source / "custom.cs"
            asset.write_text("reviewed")
            record = source / "reports/source-inventory.json"
            record.write_text(json.dumps(inventory(source)))
            digest = hashlib.sha256(record.read_bytes()).hexdigest()
            alias = root / "linked"
            alias.symlink_to(source, target_is_directory=True)
            target = root / "publish"
            with self.assertRaisesRegex(ValueError, "non-symlink"):
                apply_snapshot(alias, target, digest)
            with self.assertRaisesRegex(ValueError, "existing"):
                diff_sources(source, root / "missing")
            asset.write_text("changed after review")
            with self.assertRaisesRegex(ValueError, "modified:custom"):
                apply_snapshot(source, target, digest)
            self.assertFalse(target.exists())


    def test_reviewed_apply_rejects_base_and_candidate_drift_with_no_partial_output(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            before, candidate, output = [root / item for item in ("previous", "new", "published")]
            before.mkdir()
            (before / "custom.cs").write_text("original")
            (candidate / "reports").mkdir(parents=True)
            (candidate / "generated.cs").write_text("generated")
            record = candidate / "reports/source-inventory.json"
            record.write_text(json.dumps(inventory(candidate)))
            digest = hashlib.sha256(record.read_bytes()).hexdigest()
            receipt = root / "review.json"
            with self.assertRaisesRegex(ValueError, "outside both"):
                write_diff_receipt(before, candidate, before / "review.json")
            review = write_diff_receipt(before, candidate, receipt)
            self.assertEqual(review["added"], ["generated.cs"])
            original_before = inventory(before)
            original_candidate = inventory(candidate)
            with self.assertRaises(FileExistsError):
                write_diff_receipt(before, candidate, receipt)
            kwargs = dict(previous=before, review=receipt, review_sha256=review["reviewSha256"])
            (before / "custom.cs").write_text("changed while reviewing")
            with self.assertRaisesRegex(ValueError, "Conflict in base: modified:custom.cs"):
                apply_snapshot(candidate, output, digest, **kwargs)
            self.assertFalse(output.exists())
            (before / "custom.cs").write_text("original")
            (candidate / "generated.cs").write_text("changed while reviewing")
            with self.assertRaisesRegex(ValueError, "Conflict in candidate: modified:generated.cs"):
                apply_snapshot(candidate, output, digest, **kwargs)
            self.assertFalse(output.exists())
            (candidate / "generated.cs").write_text("generated")
            self.assertEqual(apply_snapshot(candidate, output, digest, **kwargs), output)
            self.assertEqual(inventory(before), original_before)
            self.assertEqual(inventory(candidate), original_candidate)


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
            self.assertEqual(runner.calls[0][1][:4], ["test", "tests/Generated.Tests.csproj", "--configuration", "Release"])

    def test_successful_dotnet_exit_with_skipped_required_suite_fails_and_writes_receipt(self):
        with tempfile.TemporaryDirectory(prefix="bf test app ") as tmp:
            app = Path(tmp)
            (app / "tests").mkdir()
            (app / "tests/Required.csproj").write_text("<Project />")
            report = app / "diagnostic.json"

            def fake_runner(_command, args, **_):
                self.assertEqual(args[-2:], ["--filter", "Category=Integration"])
                output = Path(args[args.index("--results-directory") + 1])
                (output / "required-0.trx").write_text(
                    '<TestRun xmlns="urn:fixture"><ResultSummary><Counters total="2" executed="1" passed="1" />'
                    '</ResultSummary></TestRun>')
                return self.result()

            with patch("businessforge_cli.ProcessRunner") as runner, contextlib.redirect_stdout(io.StringIO()):
                runner.return_value.run.side_effect = fake_runner
                self.assertEqual(main(["test", str(app), "--profile", "integration", "--report", str(report)]), 2)
            receipt = json.loads(report.read_text())
            self.assertIn("did not pass every test", receipt["stderr"])
            self.assertIn("tests/Required.csproj", receipt["stderr"])

    def test_actual_test_project_requires_nonempty_results_for_success(self):
        with tempfile.TemporaryDirectory() as tmp:
            app = Path(tmp)
            (app / "tests").mkdir()
            (app / "tests/Test.csproj").write_text("<Project />")
            for total in (0, 1):
                with self.subTest(total=total):
                    def fake_runner(_command, args, **_):
                        output = Path(args[args.index("--results-directory") + 1])
                        (output / "required-0.trx").write_text(
                            f'<TestRun><ResultSummary><Counters total="{total}" executed="{total}" passed="{total}"/>'
                            '</ResultSummary></TestRun>')
                        return self.result()

                    with patch("businessforge_cli.ProcessRunner") as runner:
                        runner.return_value.run.side_effect = fake_runner
                        receipt = run_project_tool("test", app)
                    self.assertEqual(receipt["status"], "Passed" if total else "Failed")
                    if total:
                        self.assertEqual(receipt["steps"][0]["tests"]["passed"], 1)


if __name__ == "__main__":
    unittest.main()
