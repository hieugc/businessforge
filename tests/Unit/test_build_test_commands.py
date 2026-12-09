"""C-03 typed build/test evidence and exclusive artifact publication."""
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from build_test_commands import GeneratedAppBuildTestCommands, context_digest
from contracts.git_cli import BuildTestCommands


class BuildTestAdapterTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory(prefix="bf-build-adapter-")
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name).resolve()
        self.app = self.root / "app"
        self.app.mkdir()
        (self.app / "App.slnx").write_text("<Solution />")
        (self.app / "src").mkdir()
        self.source = self.app / "src/App.cs"
        self.source.write_text("public class App {}")

    def test_digest_binds_sources_but_not_build_products(self):
        before = context_digest(self.app)
        (self.app / "src/bin").mkdir()
        (self.app / "src/bin/output").write_bytes(b"compiled")
        self.assertEqual(before, context_digest(self.app))
        self.source.write_text("public class App { public int Id { get; init; } }")
        self.assertNotEqual(before, context_digest(self.app))

    def test_writes_typed_timeout_receipt_without_fabricated_binlog(self):
        class TimedOutRunner:
            def run(self, *args, **kwargs):
                return {"status": "TimedOut", "exitCode": 124, "stdout": "", "stderr": "deadline"}

        report, log = self.root / "report.json", self.root / "build.binlog"
        adapter: BuildTestCommands = GeneratedAppBuildTestCommands(TimedOutRunner)
        result = adapter.build(self.app, report=report, binlog=log)
        self.assertEqual(result["status"], "TimedOut")
        self.assertEqual(result["steps"][0]["status"], "TimedOut")
        self.assertEqual(result["sourceSha256"], context_digest(self.app))
        self.assertEqual(result["artifacts"], [])
        self.assertFalse(log.exists())
        self.assertEqual(json.loads(report.read_bytes()), result)

    def test_no_overwrite_or_same_target_and_requested_log_really_required(self):
        class BuildRunner:
            calls = 0

            def run(self, *args, **kwargs):
                self.calls += 1
                return {"exitCode": 0, "stdout": "build succeeded", "stderr": ""}

        runner = BuildRunner()
        adapter = GeneratedAppBuildTestCommands(lambda: runner)
        occupied = self.root / "existing.binlog"
        occupied.write_bytes(b"do not change")
        with self.assertRaisesRegex(ValueError, "new artifact"):
            adapter.build(self.app, binlog=occupied)
        requested = self.root / "new.binlog"
        with self.assertRaisesRegex(ValueError, "distinct"):
            adapter.build(self.app, report=requested, binlog=requested)
        self.assertEqual(runner.calls, 0)
        self.assertEqual(occupied.read_bytes(), b"do not change")
        no_artifact = adapter.build(self.app, binlog=requested)
        self.assertEqual(no_artifact["status"], "Failed")
        self.assertIn("no requested binlog", no_artifact["stderr"])
        self.assertFalse(requested.exists())

    def test_artifact_receipt_hashes_exact_bytes_and_does_not_inject_user_path(self):
        class BuildRunner:
            def run(self, tool, argv, **kwargs):
                assert tool == "dotnet"
                logger, = [arg for arg in argv if arg.startswith("-bl:")]
                path, imports = logger[4:].split(";")
                assert "caller" not in path and imports == "ProjectImports=None"
                Path(path).write_bytes(b"fake fixture log content")
                return {"exitCode": 0, "stdout": "ok", "stderr": ""}

        log = self.root / "caller selected;has spaces.binlog"
        receipt = GeneratedAppBuildTestCommands(BuildRunner).build(self.app, binlog=log)
        artifact, = receipt["artifacts"]
        self.assertEqual(artifact["sha256"], hashlib.sha256(log.read_bytes()).hexdigest())
        self.assertEqual(artifact["sizeBytes"], log.stat().st_size)
        self.assertEqual(log.stat().st_mode & 0o777, 0o600)


if __name__ == "__main__":
    unittest.main()
