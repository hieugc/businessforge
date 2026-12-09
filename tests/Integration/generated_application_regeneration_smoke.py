#!/usr/bin/env python3
"""Generate real starters, race publication, and recover after a killed staging process."""
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLI = ROOT / "tools/BusinessForge.Cli/BusinessForge.Cli.csproj"
PROJECTS = ROOT / "business/projects"
CUSTOM = "src/App.Application/Custom/T06Handoff.cs"
CUSTOM_BYTES = b"// T-06 developer-owned \xc3\xa9 marker\r\nnamespace App.Application.Custom;\r\npublic sealed class T06Handoff;\r\n"
REQUIRED_CHANGED = {
    "src/App.Application/Validation/BusinessValidation.g.cs",
    "reports/business-inspection.json",
    "reports/source-inventory.json",
}
ALLOWED_CHANGED = REQUIRED_CHANGED | {
    "generation-plan.json",
    "reports/architecture-report.json",
    "reports/execution-graph.json",
    "reports/generation-result.json",
}


def inventory(root):
    files = {}
    for path in sorted(root.rglob("*")):
        assert not path.is_symlink(), path
        if path.is_file():
            files[path.relative_to(root).as_posix()] = hashlib.sha256(path.read_bytes()).hexdigest()
    return files


def until(predicate, message, timeout=150):
    deadline = time.monotonic() + timeout
    while not predicate():
        if time.monotonic() >= deadline:
            raise TimeoutError(message)
        time.sleep(0.03)


def worker(manifest, target, previous, marker, release):
    # Yield on the last pre-publication operation. The real generator and actual
    # mkdir/atomic rename are unchanged; only timing is controlled for the test.
    sys.path.insert(0, str(ROOT / "scripts"))
    from generate_application import generate
    original_mkdir = Path.mkdir

    def gated_mkdir(path, *args, **kwargs):
        if marker != "-" and path == target:
            Path(marker).touch(exist_ok=False)
            until(lambda: Path(release).is_file(), "Parent did not release the publication gate")
        return original_mkdir(path, *args, **kwargs)

    Path.mkdir = gated_mkdir
    try:
        fixture = ROOT / "business/fixtures" / manifest.name
        generate(manifest, target, previous=None if previous == "-" else Path(previous),
                 seed_fixture=fixture if fixture.is_file() else None)
    except FileExistsError as error:
        if Path(error.filename) != target:
            raise
        print("CONFLICT: PRESENT_DESTINATION", flush=True)
        return 73
    finally:
        Path.mkdir = original_mkdir
    return 0


class Process:
    def __init__(self, logs, name, manifest, target, previous=None, gate=None):
        self.file = logs / f"{name}.log"
        args = [sys.executable, str(Path(__file__).resolve()), "worker", str(manifest), str(target), str(previous or "-")]
        args += [str(gate[0]), str(gate[1])] if gate else ["-", "-"]
        with self.file.open("wb") as log:
            self.process = subprocess.Popen(args, cwd=ROOT, stdout=log, stderr=subprocess.STDOUT)

    def outcome(self):
        code = self.process.wait(timeout=220)
        return code, self.file.read_text(errors="replace")

    def expect_success(self):
        code, output = self.outcome()
        assert code == 0, output

    def stop(self):
        if self.process.poll() is None:
            self.process.kill()
            self.process.wait(timeout=10)


def wait_ready(process_markers, message):
    def ready():
        for process, marker in process_markers:
            if not marker.is_file() and process.process.poll() is not None:
                raise AssertionError(process.outcome())
        return all(marker.is_file() for _, marker in process_markers)

    until(ready, message)


def assert_project(target, name, alien):
    generation = json.loads((target / "generation-plan.json").read_bytes())
    assert generation["plan"]["projectId"] == name
    result = json.loads((target / "reports/generation-result.json").read_bytes())
    assert result["projectId"] == name and result["productionReady"] is False
    files = inventory(target)
    for part, suffix in (("App.Domain/Generated/", ".g.cs"), ("App.Infrastructure/Persistence/", "DbContext.g.cs")):
        own = "src/" + part + name.capitalize() + suffix
        foreign = "src/" + part + alien.capitalize() + suffix
        assert own in files and foreign not in files, (own, foreign)
    return files


def canonical_mutant(root):
    value = json.loads((PROJECTS / "crm.json").read_bytes())
    rule = next(rule for rule in value["rules"] if rule["id"] == "LEAD_AMOUNT_MIN")
    assert rule["operand"] == 0
    rule["operand"] = 1
    definition = root / "mutation" / "crm.json"
    definition.parent.mkdir(exist_ok=True)
    definition.write_text(json.dumps(value))
    return definition


def verify_approved_revision(root, first, changed, no_custom):
    live = root / "approved" / "crm"
    live.parent.mkdir()
    first.rename(live)
    plans = root / "plans"
    binary = CLI.parent / "bin/Release/net10.0/BusinessForge.Cli.dll"

    def invoke(*args, ok=True):
        result = subprocess.run(["dotnet", str(binary), *map(str, args)], cwd=ROOT,
                                text=True, capture_output=True, timeout=30)
        assert (result.returncode == 0) == ok, result.stdout + result.stderr
        return json.loads(result.stdout) if ok else result.stderr

    def diff(candidate, **kwargs):
        return invoke("diff-starter", "crm", candidate, live.parent, plans, **kwargs)

    original = inventory(live)
    rejection = diff(no_custom, ok=False)
    assert CUSTOM in rejection and inventory(live) == original, rejection
    approved = diff(changed)
    assert approved["baseDigest"] != approved["targetDigest"]
    keys = (approved["changeSetId"], approved["baseDigest"], "be07-real-crm")
    assert invoke("apply", plans, *keys)["status"] == "Applied"
    assert invoke("apply", plans, *keys)["status"] == "AlreadyApplied"
    actual = inventory(live)
    assert {path: digest for path, digest in actual.items() if path in original} == inventory(changed), actual
    assert (live / CUSTOM).read_bytes() == CUSTOM_BYTES
    receipt = json.loads((live / "reports/source-inventory.json").read_bytes())
    assert receipt["files"] == {path: digest for path, digest in actual.items()
                                 if path != "reports/source-inventory.json" and not path.startswith(".bf-applied-")}
    print("BE-07 official CRM starter: omitted Custom rejected; atomic apply and replay preserved exact source.")
    return live

def exercise(root):
    logs = root / "logs"
    logs.mkdir()
    running = []

    def start(*args, **kwargs):
        process = Process(logs, *args, **kwargs)
        running.append(process)
        return process

    try:
        crm, hrm = root / "prior-crm", root / "isolated-hrm"
        original = PROJECTS / "crm.json"
        generate_crm = start("prior-crm", original, crm)
        generate_hrm = start("isolated-hrm", PROJECTS / "hrm.json", hrm)
        generate_crm.expect_success()
        generate_hrm.expect_success()
        assert_project(crm, "crm", "hrm")
        hrm_snapshot = assert_project(hrm, "hrm", "crm")
        pristine = root / "pristine"
        shutil.copytree(crm, pristine)
        (crm / CUSTOM).parent.mkdir()
        (crm / CUSTOM).write_bytes(CUSTOM_BYTES)
        previous = inventory(crm)

        first = root / "first"
        markers = (logs / "race-a.ready", logs / "race-b.ready")
        go = logs / "race.release"
        contenders = [start(f"race-{i}", original, first, crm, (marker, go))
                      for i, marker in enumerate(markers)]
        wait_ready(tuple(zip(contenders, markers)), "Both real generators did not reach publication")
        assert not first.exists()
        go.touch()
        outcomes = [process.outcome() for process in contenders]
        assert sorted(code for code, _ in outcomes) == [0, 73], outcomes
        assert any("CONFLICT: PRESENT_DESTINATION" in output for code, output in outcomes if code == 73)
        first_snapshot = assert_project(first, "crm", "hrm")
        assert (first / CUSTOM).read_bytes() == CUSTOM_BYTES

        interrupted = root / "repeat"
        crashed = logs / "killed.ready"
        process = start("killed", original, interrupted, first, (crashed, logs / "never.release"))
        wait_ready([(process, crashed)], "Generation did not produce its pre-publication candidate")
        candidate = next(root.glob(".bf-stage-*/app"))
        assert (candidate / CUSTOM).read_bytes() == CUSTOM_BYTES and not interrupted.exists()
        process.stop()
        assert process.process.returncode != 0
        assert inventory(first) == first_snapshot and not interrupted.exists()
        assert (candidate / CUSTOM).read_bytes() == CUSTOM_BYTES

        mutated = root / "mutated"
        retry = start("retry", original, interrupted, first)
        change = start("mutation", canonical_mutant(root), mutated, first)
        retry.expect_success()
        change.expect_success()
        repeat_snapshot = assert_project(interrupted, "crm", "hrm")
        mutated_snapshot = assert_project(mutated, "crm", "hrm")
        assert repeat_snapshot == first_snapshot, sorted(
            path for path in first_snapshot.keys() | repeat_snapshot.keys()
            if first_snapshot.get(path) != repeat_snapshot.get(path)
        )
        assert mutated_snapshot.keys() == first_snapshot.keys()
        changed = {path for path, digest in first_snapshot.items() if mutated_snapshot[path] != digest}
        assert REQUIRED_CHANGED <= changed <= ALLOWED_CHANGED, sorted(changed)
        # Both jobs pin the same independent fixture input; changing a rule may not
        # silently drop the demo/test rows when a staged manifest has a different path.
        for seed in ("reports/seed-fixtures.json", "src/App.Infrastructure/SeedFixtures/seed-fixtures.json"):
            assert json.loads((first / seed).read_bytes())["profiles"] == json.loads((mutated / seed).read_bytes())["profiles"]
        validator = "src/App.Application/Validation/BusinessValidation.g.cs"
        assert b"GreaterThanOrEqualTo(0m)" in (first / validator).read_bytes()
        assert b"GreaterThanOrEqualTo(1m)" in (mutated / validator).read_bytes()
        assert (mutated / CUSTOM).read_bytes() == CUSTOM_BYTES
        assert inventory(crm) == previous and inventory(hrm) == hrm_snapshot
        applied = verify_approved_revision(root, first, mutated, pristine)
        reapplied = root / "from-approved"
        start("from-approved", canonical_mutant(root), reapplied, applied).expect_success()
        assert inventory(reapplied) == mutated_snapshot
        print(json.dumps({"identicalFiles": len(first_snapshot), "changed": sorted(changed),
                          "parallelProjects": ["crm", "hrm"], "sameTarget": "one success, one explicit conflict",
                          "interruptedRetry": "unchanged previous; retry deterministic"}, indent=2))
    finally:
        for process in running:
            process.stop()


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "worker":
        manifest, target = map(Path, sys.argv[2:4])
        return worker(manifest, target, *sys.argv[4:7])
    result = subprocess.run(["dotnet", "run", "-c", "Release", "--project", str(CLI), "--", "--verify"],
                            cwd=ROOT, check=True, text=True, capture_output=True, timeout=180)
    assert "BE-07 atomic publication verification passed." in result.stdout, result.stdout
    print(result.stdout, end="")
    with tempfile.TemporaryDirectory(prefix="bf-t06-real-") as directory:
        exercise(Path(directory).resolve())
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
