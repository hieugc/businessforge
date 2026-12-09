"""C-03 generated-app receipts and process-group lifecycle."""
import json
import os
import signal
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / "scripts"
sys.path.insert(0, str(SCRIPTS))
from cli_project_tool import ProjectToolRunner


@unittest.skipUnless(os.name == "posix", "managed process groups require POSIX")
class CliProjectToolTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory(prefix="bf tool supervision ")
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name).resolve()

    def test_missing_required_tool_writes_blocked_receipt(self):
        report = self.root / "report.json"
        subprocess_result = subprocess.run(
            [sys.executable, str(SCRIPTS / "businessforge_cli.py"), "build", str(self.root), "--report", str(report)],
            env={**os.environ, "PATH": ""}, capture_output=True, text=True, check=False)
        self.assertEqual(subprocess_result.returncode, 127, subprocess_result.stderr)
        receipt = json.loads(report.read_text())
        self.assertEqual(receipt["status"], "Blocked")
        self.assertEqual(receipt["configuration"], "Release")
        self.assertEqual(receipt["steps"][0]["status"], "Blocked")
        self.assertIn("dotnet", receipt["stderr"])
        self.assertEqual(receipt, json.loads(subprocess_result.stdout))

    def test_timeout_kills_child_process_and_refuses_arbitrary_command(self):
        child_marker = self.root / "child survived"
        ready_marker = self.root / "child launched"
        child = (
            "from pathlib import Path; import time, sys; "
            "Path(sys.argv[1]).touch(); time.sleep(0.8); Path(sys.argv[2]).touch()"
        )
        launcher = (
            "import subprocess,sys,time; subprocess.Popen([sys.executable, '-c', *sys.argv[1:]]); time.sleep(8)"
        )
        runner = ProjectToolRunner(timeout=0.4)
        runner.commands["dotnet"] = sys.executable  # Controlled real subprocess fixture.
        arguments = ["-c", launcher, child, str(ready_marker), str(child_marker)]
        self.assertEqual(runner.run("bash", arguments, cwd=self.root, workspace=self.root)["status"], "Blocked")
        outcome = runner.run("dotnet", arguments, cwd=self.root, workspace=self.root)
        self.assertEqual((outcome["status"], outcome["exitCode"]), ("TimedOut", 124))
        self.assertTrue(ready_marker.exists(), "the descendant never started")
        time.sleep(0.85)
        self.assertFalse(child_marker.exists(), "the descendant survived the group timeout")

    def test_interrupt_returns_cancelled_and_stops_the_job_group(self):
        ready = self.root / "child launched"
        marker = self.root / "child survived"
        harness = """
import json, subprocess, sys
from pathlib import Path
from cli_project_tool import ProjectToolRunner
root = Path(sys.argv[1])
launcher = 'import subprocess, sys, time; subprocess.Popen([sys.executable, "-c", sys.argv[1], *sys.argv[2:]]); time.sleep(8)'
child = 'import time, sys; from pathlib import Path; Path(sys.argv[1]).touch(); time.sleep(.9); Path(sys.argv[2]).touch()'
runner = ProjectToolRunner(timeout=6)
runner.commands["dotnet"] = sys.executable
print(json.dumps(runner.run("dotnet", ["-c", launcher, child, *sys.argv[2:]], cwd=root, workspace=root)), flush=True)
"""
        process = subprocess.Popen(
            [sys.executable, "-c", harness, str(self.root), str(ready), str(marker)],
            env={**os.environ, "PYTHONPATH": str(SCRIPTS)}, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
            text=True)
        try:
            for _ in range(100):
                if ready.exists() or process.poll() is not None:
                    break
                time.sleep(0.02)
            self.assertTrue(ready.exists(), "the descendant never started")
            process.send_signal(signal.SIGINT)
            stdout, stderr = process.communicate(timeout=3)
            self.assertEqual(process.returncode, 0, stderr)
            receipt = json.loads(stdout)
            self.assertEqual((receipt["status"], receipt["exitCode"]), ("Cancelled", 130))
            time.sleep(1)
            self.assertFalse(marker.exists(), "the descendant survived cancellation")
        finally:
            if process.poll() is None:
                process.kill()
                process.communicate()


if __name__ == "__main__":
    unittest.main()
