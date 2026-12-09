"""Typed generated-application build/test commands and local artifact receipts."""
import hashlib
import json
import os
import tempfile
import time
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path
from typing import Literal, cast

from cli_project_tool import ProjectToolRunner
from contracts.git_cli import TestProfile, ToolArtifact, ToolReport, ToolStatus, ToolStep

MAX_CONTEXT_FILES = 25_000
MAX_CONTEXT_BYTES = 512 * 1024 * 1024
MAX_BINLOG_BYTES = 200 * 1024 * 1024
BUILD_ROOTS = {"src", "frontend", "tests"}
BUILD_IGNORED = {".git", "bin", "obj", "node_modules", "dist", "coverage", "TestResults", ".vite"}


def generated_app_root(path: Path) -> Path:
    root = Path(path)
    if root.is_symlink() or not root.is_dir():
        raise ValueError("Expected an existing, non-symlink generated directory")
    return root.resolve(strict=True)


def is_root_build_input(name: str) -> bool:
    lowered = name.lower()
    return lowered.endswith((".sln", ".slnx", ".props", ".targets", ".csproj", ".fsproj", ".vbproj", ".proj")) or (
        lowered in {"global.json", "nuget.config", "nuget.lock.json", "package.json", "package-lock.json", ".npmrc"})


def context_digest(app: Path) -> str:
    """Digest declared build-context files before running tools, not the host toolchain or runtime environment."""
    hashes = {}
    count = total_bytes = 0

    def scan(directory: Path, depth=0):
        nonlocal count, total_bytes
        if depth > 64:
            raise ValueError("Build context exceeds the directory depth limit")
        for path in directory.iterdir():
            root_child = directory == app
            if root_child and path.name not in BUILD_ROOTS and not is_root_build_input(path.name):
                continue
            if path.name in BUILD_IGNORED:
                continue
            count += 1
            if count > MAX_CONTEXT_FILES:
                raise ValueError("Build context exceeds the path count limit")
            if path.is_symlink():
                raise ValueError("Build context must not contain symbolic links")
            if path.is_dir():
                scan(path, depth + 1)
                continue
            if not path.is_file():
                raise ValueError("Build context must contain only regular files")
            with path.open("rb") as stream:
                digest = hashlib.sha256()
                while chunk := stream.read(1024 * 1024):
                    total_bytes += len(chunk)
                    if total_bytes > MAX_CONTEXT_BYTES:
                        raise ValueError("Build context exceeds the byte limit")
                    digest.update(chunk)
            hashes[path.relative_to(app).as_posix()] = digest.hexdigest()

    scan(app)
    encoded = json.dumps(hashes, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode()
    return hashlib.sha256(encoded).hexdigest()


def validate_new_output(path: Path | None) -> Path | None:
    if path is None:
        return None
    path = Path(path)
    parent = path.parent.resolve(strict=True)
    target = parent / path.name
    if not parent.is_dir() or target.exists() or target.is_symlink():
        raise ValueError("Choose a new artifact file in an existing directory")
    return target


def write_new_output(path: Path, chunks, *, limit: int) -> tuple[str, int]:
    """Publish a complete mode-0600 file without overwriting a racing/existing destination."""
    temporary = None
    digest = hashlib.sha256()
    size = 0
    try:
        with tempfile.NamedTemporaryFile(dir=path.parent, prefix=".bf-evidence-", delete=False) as stream:
            temporary = Path(stream.name)
            for chunk in chunks:
                size += len(chunk)
                if size > limit:
                    raise ValueError("Artifact exceeds the byte limit")
                stream.write(chunk)
                digest.update(chunk)
        os.link(temporary, path)
        return digest.hexdigest(), size
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


def collect_binlog(staged: Path, target: Path) -> ToolArtifact | None:
    if not staged.exists() and not staged.is_symlink():
        return None
    if staged.is_symlink() or not staged.is_file() or staged.stat().st_size == 0:
        raise ValueError("MSBuild binlog is not a nonempty regular file")
    with staged.open("rb") as stream:
        digest, size = write_new_output(target, iter(lambda: stream.read(1024 * 1024), b""), limit=MAX_BINLOG_BYTES)
    return {"kind": "msbuild-binlog", "path": str(target), "sha256": digest, "sizeBytes": size}


def successful_test_counts(trx):
    if trx.is_symlink() or not trx.is_file():
        raise ValueError("Required suite produced no TRX result")
    try:
        root = ET.parse(trx).getroot()
        counters = root.find("./{*}ResultSummary/{*}Counters")
        total = int(counters.attrib["total"])
        executed = int(counters.attrib["executed"])
        passed = int(counters.attrib["passed"])
    except (ET.ParseError, AttributeError, ValueError, KeyError) as error:
        raise ValueError("Required suite produced an invalid TRX result") from error
    if total < 1 or executed != total or passed != total:
        raise ValueError(f"Required suite did not pass every test (total={total}, executed={executed}, passed={passed})")
    return {"total": total, "executed": executed, "passed": passed}


class GeneratedAppBuildTestCommands:
    """Concrete BuildTestCommands implementation used by build and test."""

    def __init__(self, runner_factory=ProjectToolRunner):
        self._runner_factory = runner_factory

    def build(self, application: Path, *, report: Path | None = None,
              binlog: Path | None = None) -> ToolReport:
        return self._run("build", application, "all", report, binlog)

    def test(self, application: Path, *, profile: TestProfile = "all",
             report: Path | None = None) -> ToolReport:
        if profile not in ("all", "unit", "integration"):
            raise ValueError("Unsupported test profile")
        return self._run("test", application, profile, report, None)

    def _run(self, command: Literal["build", "test"], application: Path, profile: TestProfile,
             report: Path | None, binlog: Path | None) -> ToolReport:
        app = generated_app_root(application)
        report, binlog = validate_new_output(report), validate_new_output(binlog)
        if binlog is not None and (binlog == report or binlog.suffix.lower() != ".binlog"):
            raise ValueError("MSBuild binlog must be a distinct new .binlog file")
        started = time.monotonic()
        utc = datetime.now(timezone.utc).isoformat()
        source_digest = context_digest(app)
        runner = self._runner_factory()
        steps: list[ToolStep] = []
        artifacts: list[ToolArtifact] = []

        def execute(name, tool, arguments, cwd=app):
            begin = time.monotonic()
            result = runner.run(tool, arguments, cwd=cwd, workspace=app)
            steps.append({
                "name": name, "command": [tool, *arguments], "exitCode": result["exitCode"],
                "status": outcome_status(result), "durationMs": round((time.monotonic() - begin) * 1000),
                "stdout": result["stdout"], "stderr": result["stderr"],
            })
            return result

        if command == "build":
            result = self._build(app, execute, binlog, artifacts)
        else:
            result = self._test(app, execute, profile, steps)
        receipt: ToolReport = {
            "status": outcome_status(result), "command": command, "configuration": "Release", "startedUtc": utc,
            "sourceSha256": source_digest, "sourceScope": "build-context-files-v1",
            "durationMs": round((time.monotonic() - started) * 1000), "exitCode": result["exitCode"],
            "stdout": result["stdout"], "stderr": result["stderr"], "steps": steps, "artifacts": artifacts,
        }
        if command == "test":
            receipt["profile"] = profile
        if report is not None:
            body = (json.dumps(receipt, ensure_ascii=False, indent=2) + "\n").encode()
            write_new_output(report, [body], limit=192 * 1024 * 1024)
        return receipt

    @staticmethod
    def _build(app, execute, binlog, artifacts):
        arguments = ["build", "App.slnx", "--configuration", "Release"]
        if binlog is None:
            result = execute("backend-release-build", "dotnet", arguments)
        else:
            with tempfile.TemporaryDirectory(prefix="bf-msbuild-") as scratch:
                staged = Path(scratch) / "build.binlog"
                if ";" in str(staged):
                    raise ValueError("Temporary directory is incompatible with the MSBuild logger")
                result = execute("backend-release-build", "dotnet",
                                 [*arguments, f"-bl:{staged};ProjectImports=None"])
                if outcome_status(result) in ("Blocked", "TimedOut", "Cancelled"):
                    return result
                try:
                    artifact = collect_binlog(staged, binlog)
                    if artifact is not None:
                        artifacts.append(artifact)
                    elif result["exitCode"] == 0:
                        raise ValueError("MSBuild produced no requested binlog")
                except (OSError, ValueError) as error:
                    if result["exitCode"] == 0:
                        return {"exitCode": 2, "stdout": result["stdout"], "stderr": str(error)}
                    result = {**result, "stderr": f'{result["stderr"]}\nBinlog not published: {error}'.strip()}
        if result["exitCode"] != 0:
            return result

        frontend = app / "frontend"
        if (frontend / "package.json").is_file():
            result = execute("frontend-dependencies", "npm", ["ci"], cwd=frontend)
            if result["exitCode"] != 0:
                return result
            return execute("frontend-release-build", "npm", ["run", "build"], cwd=frontend)
        return result

    @staticmethod
    def _test(app, execute, profile, steps):
        test_root = app / "tests"
        tests = sorted(test_root.rglob("*.csproj")) if test_root.is_dir() else []
        if not tests:
            return {"exitCode": 2, "stdout": "", "stderr": "No generated test project is available; test gate cannot pass"}
        with tempfile.TemporaryDirectory(prefix="bf-cli-trx-") as logs:
            for index, test in enumerate(tests):
                item = test.relative_to(app).as_posix()
                log = f"required-{index}.trx"
                arguments = ["test", item, "--configuration", "Release",
                             "--results-directory", logs, "--logger", f"trx;LogFileName={log}"]
                if profile != "all":
                    arguments.extend(["--filter", "Category=" + profile.capitalize()])
                result = execute("release-tests:" + item, "dotnet", arguments)
                if result["exitCode"] != 0:
                    return result
                try:
                    steps[-1]["tests"] = successful_test_counts(Path(logs) / log)
                except ValueError as error:
                    result = {"exitCode": 2, "stdout": result["stdout"], "stderr": str(error) + ": " + item}
                    steps[-1].update(exitCode=2, status="Failed", stderr=result["stderr"])
                    return result
        return {"exitCode": 0, "stdout": "\n".join(step["stdout"] for step in steps), "stderr": ""}


def outcome_status(result: dict) -> ToolStatus:
    return cast(ToolStatus, result.get("status", "Passed" if result["exitCode"] == 0 else "Failed"))
