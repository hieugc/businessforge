"""Bounded process adapter for the generated-app build and test commands."""
import os
import signal
import subprocess
import tempfile
import time
from pathlib import Path

from execution_graph import ProcessRunner as AllowlistedProcessRunner


class ProjectToolRunner(AllowlistedProcessRunner):
    """Run fixed tool IDs and terminate the POSIX job group on interruption."""

    COMMANDS = ("dotnet", "npm")

    def __init__(self, max_output_bytes=2_000_000, timeout=600):
        super().__init__(max_output_bytes)
        self.timeout = timeout

    def run(self, command_id, arguments, *, cwd, workspace):
        executable = self.commands.get(command_id)
        if not executable:
            return result("Blocked", 127, f"Required tool unavailable: {command_id}")
        root, working = (Path(item).resolve(strict=True) for item in (workspace, cwd))
        if not working.is_relative_to(root):
            raise ValueError("Process working directory is outside workspace")
        if not isinstance(arguments, (list, tuple)) or any(
                not isinstance(item, str) or "\x00" in item for item in arguments):
            raise ValueError("Process arguments must be a string array without NUL")
        if os.name != "posix":
            return result("Blocked", 2, "Managed build/test process groups require a POSIX host")

        with tempfile.TemporaryFile() as stdout, tempfile.TemporaryFile() as stderr:
            process = subprocess.Popen(
                [executable, *arguments], cwd=working, stdout=stdout, stderr=stderr,
                start_new_session=True, shell=False)
            deadline = time.monotonic() + self.timeout
            outcome = None
            try:
                while process.poll() is None:
                    if byte_count(stdout, stderr) > self.max_output_bytes:
                        outcome = result("Failed", 2, "Tool output exceeded configured byte limit")
                        break
                    if time.monotonic() >= deadline:
                        outcome = result("TimedOut", 124, f"Tool timed out after {self.timeout} seconds")
                        break
                    time.sleep(0.05)
            except KeyboardInterrupt:
                outcome = result("Cancelled", 130, "Interrupted while running tool")
            finally:
                # Clean the private group even if its leader exited and left children behind.
                terminate_group(process, immediate=bool(outcome and outcome["status"] == "Cancelled"))

            if byte_count(stdout, stderr) > self.max_output_bytes and outcome is None:
                outcome = result("Failed", 2, "Tool output exceeded configured byte limit")
            if outcome is None:
                code = process.returncode
                # Python Popen reports termination by signal as a negative number.
                code = 128 - code if code < 0 else code
                outcome = result("Passed" if code == 0 else "Failed", code, "")
            stdout.seek(0)
            stderr.seek(0)
            output = stdout.read(self.max_output_bytes)
            errors = stderr.read(self.max_output_bytes - len(output))
            outcome["stdout"] = output.decode("utf-8", errors="replace")
            if errors:
                reason = outcome["stderr"]
                outcome["stderr"] = (reason + "\n" if reason else "") + errors.decode("utf-8", errors="replace")
            return outcome


def byte_count(*files):
    return sum(os.fstat(stream.fileno()).st_size for stream in files)


def terminate_group(process, *, immediate=False):
    try:
        os.killpg(process.pid, signal.SIGKILL if immediate else signal.SIGTERM)
    except ProcessLookupError:
        pass
    if not immediate:
        try:
            process.wait(timeout=0.5)
        except subprocess.TimeoutExpired:
            pass
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
    process.wait()


def result(status, code, diagnostic):
    return {"status": status, "exitCode": code, "stdout": "", "stderr": diagnostic}
