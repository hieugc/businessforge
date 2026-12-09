#!/usr/bin/env python3
"""Collect real release evidence; never turn fixture-only coverage into a release verdict."""
import argparse
from contextlib import redirect_stdout
import hashlib
import io
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import GEN, generate, generator, run
from generation_artifacts import inventory
from generated_domain_validator_tests_smoke import CASES, TOOL, emit, run_test

PROJECTS = ("crm", "hrm", "inventory")
ASSEMBLIES = ["App.Application", "App.Domain", "App.Infrastructure", "App.Web"]


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def digest(data):
    return hashlib.sha256(data).hexdigest()


def hex_digest(value):
    return isinstance(value, str) and len(value) == 64 and all(ch in "0123456789abcdef" for ch in value)


def verdict(status, code, **evidence):
    return {"status": status, "code": code, **evidence}


def verified_artifacts(app, project, ir_digest):
    plan = read_json(app / "generation-plan.json")
    generation = read_json(app / "reports/generation-result.json")
    architecture = read_json(app / "reports/architecture-report.json")
    build = read_json(app / "reports/release-build.json")
    expected = read_json(app / "reports/source-inventory.json")
    if expected != inventory(app):
        raise ValueError("Source inventory does not match isolated artifact")
    if not hex_digest(plan["digest"]) or not hex_digest(plan["plan"]["toolchainDigest"]):
        raise ValueError("Invalid plan/toolchain digest")
    if plan["plan"]["projectId"] != project or generation["projectId"] != project:
        raise ValueError("Project mismatch")
    for report in (generation, architecture):
        if report["planDigest"] != plan["digest"] or report["toolchainDigest"] != plan["plan"]["toolchainDigest"]:
            raise ValueError("Report was not bound to this plan and toolchain")
    if generation["profileId"] != plan["plan"]["profileId"] or generation["profileVersion"] != plan["plan"]["profileVersion"]:
        raise ValueError("Report was not bound to this profile")
    if (generation["status"] != "StarterVerified" or generation["releaseBuild"] != "Passed" or
            build["configuration"] != "Release" or build["backend"] != "passed" or build["frontend"] != "passed"):
        raise ValueError("No actual successful Release build report")
    semantic = architecture.get("semanticAnalysis", {})
    if architecture["status"] != "Passed" or semantic.get("status") != "Passed" or             sorted(semantic.get("checkedProjects", [])) != ASSEMBLIES:
        raise ValueError("Required semantic architecture analyzer evidence is missing")
    if plan["plan"]["manifestDigest"] != ir_digest:
        raise ValueError("Staged plan does not match independently compiled canonical IR")
    if digest(plan["canonicalJson"].encode("utf-8")) != plan["digest"]:
        raise ValueError("Stored plan does not match its canonical digest")
    if digest((app / "toolchain.lock").read_bytes()) != plan["plan"]["toolchainDigest"]:
        raise ValueError("Stored toolchain does not match its digest")
    return {
        "planDigest": plan["digest"],
        "toolchainDigest": plan["plan"]["toolchainDigest"],
        "profileId": plan["plan"]["profileId"],
        "profileVersion": plan["plan"]["profileVersion"],
        "sourceCount": len(expected["files"]),
        "inventorySha256": digest((app / "reports/source-inventory.json").read_bytes()),
        "reports": {name: digest((app / name).read_bytes()) for name in (
            "generation-plan.json", "reports/architecture-report.json", "reports/release-build.json",
        )},
        "semanticAnalysis": semantic,
    }


def collect_project(project, temp, *, crm_testgen_ready):
    manifest = ROOT / "business/projects" / (project + ".json")
    raw = manifest.read_bytes()
    sha = digest(raw)
    source = json.loads(raw)
    feature_ids = sorted(item["id"] for item in source.get("features", []))
    row = {"project": project, "manifestSha256": sha, "featureIds": feature_ids, "gates": {}}
    gates = row["gates"]
    for gate in ("manifestValid", "diffApply", "releaseBuild", "architecture", "businessTests", "crudJourney"):
        gates[gate] = verdict("NotRun", "PREREQUISITE_NOT_MET")
    gates["diffApply"] = verdict("NotRun", "REAL_STARTER_DIFF_APPLY_NOT_RUN")
    if project == "crm":
        required_crud = {"CRM.LEADS.DETAIL", "CRM.LEADS.CREATE", "CRM.LEADS.UPDATE", "CRM.LEADS.DELETE"}
        missing = sorted(required_crud - set(feature_ids))
        gates["crudJourney"] = (verdict("NotRun", "CANONICAL_CRUD_FEATURES_NOT_DECLARED", missingFeatures=missing)
                                if missing else verdict("NotRun", "NO_CANONICAL_DOMAIN_CRUD_DRIVER"))
        gates["businessTests"] = verdict("NotRun", "FULL_CANONICAL_CRM_BUSINESS_SUITE_NOT_RUN")
    elif not feature_ids:
        gates["businessTests"] = verdict("NotRun", "NO_DOMAIN_FEATURES_DECLARED")
        gates["crudJourney"] = verdict("NotRun", "NO_DOMAIN_FEATURES_DECLARED")
    else:
        gates["businessTests"] = verdict("NotRun", "NO_CANONICAL_DOMAIN_TEST_DRIVER")
        gates["crudJourney"] = verdict("NotRun", "NO_CANONICAL_DOMAIN_CRUD_DRIVER")

    input_dir = temp / "input"
    input_dir.mkdir(parents=True)
    (input_dir / manifest.name).write_bytes(raw)
    try:
        snapshot = json.loads(generator(input_dir, "--validate-only", "true", "--ir-preview", "true"))
        if len(snapshot) != 1 or snapshot[0]["ir"]["projectId"] != project or not hex_digest(snapshot[0]["digest"]):
            raise ValueError("Invalid canonical Business IR")
    except (ValueError, KeyError, subprocess.CalledProcessError, subprocess.TimeoutExpired, OSError) as exc:
        gates["manifestValid"] = verdict("Failed", "MODELGEN_VALIDATION_FAILED", failure=type(exc).__name__)
        return row
    gates["manifestValid"] = verdict("Passed", "CANONICAL_MANIFEST_VALIDATED", irDigest=snapshot[0]["digest"])

    app = temp / "app"
    canonical_fixture = ROOT / "business/fixtures" / manifest.name
    try:
        generate(input_dir / manifest.name, app, verify=True,
                 seed_fixture=canonical_fixture if canonical_fixture.is_file() else None)
        row["artifact"] = verified_artifacts(app, project, snapshot[0]["digest"])
    except (ValueError, KeyError, subprocess.CalledProcessError, subprocess.TimeoutExpired, OSError) as exc:
        gates["releaseBuild"] = verdict("Failed", "VERIFIED_STARTER_GENERATION_FAILED", failure=type(exc).__name__)
        return row
    gates["releaseBuild"] = verdict("Passed", "DOTNET_AND_FRONTEND_RELEASE_BUILD")
    gates["architecture"] = verdict("Passed", "STRUCTURAL_AND_SEMANTIC_CONFORMANCE")

    if project != "crm":
        return row
    if not crm_testgen_ready:
        gates["businessTests"]["steps"] = {"leadAmountValidator": verdict("NotRun", "TESTGEN_NOT_AVAILABLE")}
        return row
    if manifest.read_bytes() != raw:
        gates["businessTests"]["steps"] = {"leadAmountValidator": verdict("Blocked", "CANONICAL_MANIFEST_CHANGED")}
        return row
    # The emitted test compiles and invokes the real generated validator; its build artifacts must not
    # change the inventoried candidate source. The independent probe is strictly a subset of C-06.
    probe = temp / "business-test"
    probe.mkdir()
    copy = probe / "app"
    shutil.copytree(app, copy)
    try:
        with redirect_stdout(io.StringIO()):
            tests = emit(copy, probe / "LeadAmount.g.cs", "nunit")
            run_test(probe, "baseline", copy, tests, "nunit", {case: "Passed" for case in CASES})
        if inventory(app)["files"] != read_json(app / "reports/source-inventory.json")["files"]:
            raise AssertionError("Original generated source changed during test")
        step = verdict("Passed", "REAL_GENERATED_NUNIT_VALIDATOR", caseIds=list(CASES), sourceSha256=digest(tests))
    except (AssertionError, ValueError, KeyError, subprocess.CalledProcessError, subprocess.TimeoutExpired, OSError) as exc:
        gates["businessTests"] = verdict("Failed", "CANONICAL_CRM_BUSINESS_SUBTEST_FAILED")
        step = verdict("Failed", "GENERATED_VALIDATOR_PROBE_FAILED", failure=type(exc).__name__)
    gates["businessTests"]["steps"] = {
        "leadAmountValidator": step,
        "contactEmailCustomHandler": verdict("NotRun", "CANONICAL_HANDLER_NOT_PROVEN"),
        "workspaceAssignmentJourney": verdict("NotRun", "CANONICAL_ACTION_JOURNEY_NOT_RUN"),
    }
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", type=Path, help="Write into a new file outside the project")
    args = parser.parse_args()
    if args.report and args.report.resolve().is_relative_to(ROOT):
        parser.error("Report must be outside the repository")
    run("dotnet", "build", GEN, "--configuration", "Release")
    try:
        run("dotnet", "build", TOOL, "--configuration", "Release")
        testgen_ready = True
    except (subprocess.CalledProcessError, subprocess.TimeoutExpired, OSError):
        testgen_ready = False
    with tempfile.TemporaryDirectory(prefix="bf-canonical-c06-") as directory:
        root = Path(directory).resolve()
        rows = [collect_project(project, root / project, crm_testgen_ready=testgen_ready) for project in PROJECTS]
    report = {
        "schemaVersion": 1,
        "scope": "canonical-working-tree-evidence-only",
        "eligibleToRelease": False,
        "rows": rows,
    }
    encoded = json.dumps(report, indent=2, sort_keys=True) + "\n"
    if args.report:
        with args.report.open("x", encoding="utf-8") as output:
            output.write(encoded)
    else:
        sys.stdout.write(encoded)
    # A valid report is not a release pass. Match the CLI non-release exit 2 for incomplete evidence.
    attempted_failed = any(result["status"] == "Failed" for row in rows for result in row["gates"].values())
    return 1 if attempted_failed else 2


if __name__ == "__main__":
    raise SystemExit(main())
