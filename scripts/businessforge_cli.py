#!/usr/bin/env python3
"""BusinessForge project and generated-source CLI; all commands are explicit and non-destructive."""
import argparse
import hashlib
import hmac
import json
import os
import re
import shutil
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
from pathlib import Path

from cli_project_tool import ProjectToolRunner as ProcessRunner
from execution_graph import ProcessRunner as GenerationProcessRunner
from generation_artifacts import inventory, verify_inventory
from contracts.git_cli import CheckoutImportRequest, MetadataSelection, ProjectCatalogCommands
from project_catalog_cli import (LocalProjectCatalog, LoopbackProjectCatalog, create_project_manifest,
                                 import_manifest, inspect_checkout, list_projects, validate_slug)

ROOT = Path(__file__).resolve().parents[1]


def generated_directory(path):
    root = Path(path)
    if root.is_symlink() or not root.is_dir():
        raise ValueError("Expected an existing, non-symlink generated directory")
    return root.resolve(strict=True)


def diff_inventories(old, new):
    return {
        "added": sorted(new.keys() - old.keys()),
        "removed": sorted(old.keys() - new.keys()),
        "modified": sorted(path for path in old.keys() & new.keys() if old[path] != new[path]),
        "unchanged": sorted(path for path in old.keys() & new.keys() if old[path] == new[path])
    }


def diff_sources(previous, current):
    return diff_inventories(inventory(generated_directory(previous))["files"],
                            inventory(generated_directory(current))["files"])


def optional_inventory_digest(root):
    path = root / "reports/source-inventory.json"
    if path.is_symlink():
        raise ValueError("Reviewed inventory must not be a symbolic link")
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.is_file() else None


def write_diff_receipt(previous, current, receipt):
    previous, current = generated_directory(previous), generated_directory(current)
    receipt = Path(receipt).absolute()
    if any(receipt.resolve().is_relative_to(root) for root in (previous, current)):
        raise ValueError("Write diff receipts outside both reviewed source trees")
    base = inventory(previous)["files"]
    candidate = inventory(current)["files"]
    payload = {"version": 1, "base": base, "candidate": candidate,
               "baseInventorySha256": optional_inventory_digest(previous),
               "candidateInventorySha256": optional_inventory_digest(current)}
    raw = (json.dumps(payload, sort_keys=True, separators=(",", ":")) + "\n").encode("utf-8")
    with receipt.open("xb") as stream:
        stream.write(raw)
    return {**diff_inventories(base, candidate), "review": str(receipt),
            "reviewSha256": hashlib.sha256(raw).hexdigest()}


def verify_review(previous, source, review, expected_hash, expected_inventory_sha256):
    review = Path(review)
    if review.is_symlink() or not review.is_file():
        raise ValueError("Reviewed diff receipt must be a regular file")
    if not re.fullmatch(r"[0-9a-f]{64}", expected_hash or ""):
        raise ValueError("Expected review SHA-256 is invalid")
    raw = review.read_bytes()
    if not hmac.compare_digest(hashlib.sha256(raw).hexdigest(), expected_hash):
        raise ValueError("Reviewed diff receipt SHA-256 mismatch")
    payload = json.loads(raw.decode("utf-8"))
    if (not isinstance(payload, dict) or payload.get("version") != 1
        or not isinstance(payload.get("base"), dict) or not isinstance(payload.get("candidate"), dict)):
        raise ValueError("Invalid diff receipt")
    if payload.get("candidateInventorySha256") != expected_inventory_sha256:
        raise ValueError("Diff receipt is not bound to this candidate inventory")
    for name, root in [("base", previous), ("candidate", source)]:
        if optional_inventory_digest(root) != payload.get(name + "InventorySha256"):
            raise ValueError(f"Conflict in {name}: reports/source-inventory.json changed")
        changes = verify_inventory(root, {"files": payload[name]})
        if changes:
            raise ValueError(f"Conflict in {name}: " + ", ".join(changes[:5]))


def apply_snapshot(source, target, expected_inventory_sha256, *, previous=None, review=None, review_sha256=None):
    """Publish a verified snapshot to a new directory; existing targets are never updated."""
    source, target = generated_directory(source), Path(target).absolute()
    review_args = (previous, review, review_sha256)
    reviewing = any(item is not None for item in review_args)
    if reviewing:
        if not all(item is not None for item in review_args):
            raise ValueError("Review-based apply requires previous, review and expected review SHA-256")
        previous = generated_directory(previous)
        if target.resolve().is_relative_to(previous):
            raise ValueError("Apply target must be outside the previous source tree")
        verify_review(previous, source, review, review_sha256, expected_inventory_sha256)
    if target.exists() or target.is_symlink():
        raise FileExistsError("Apply target already exists")
    if target.resolve().is_relative_to(source):
        raise ValueError("Apply target must be outside the source")
    record_path = source / "reports/source-inventory.json"
    if record_path.is_symlink() or not record_path.is_file():
        raise ValueError("Source inventory is missing")
    raw_record = record_path.read_bytes()
    digest = hashlib.sha256(raw_record).hexdigest()
    if not isinstance(expected_inventory_sha256, str) or not re.fullmatch(r"[0-9a-f]{64}", expected_inventory_sha256):
        raise ValueError("Expected inventory SHA-256 is invalid")
    if not hmac.compare_digest(digest, expected_inventory_sha256):
        raise ValueError("Expected inventory digest does not match")
    record = json.loads(raw_record.decode("utf-8"))
    if not isinstance(record, dict) or record.get("version") != 1 or not isinstance(record.get("files"), dict):
        raise ValueError("Invalid source inventory contract")
    changes = verify_inventory(source, record)
    if changes:
        raise ValueError("Generated source differs from its inventory: " + str(changes[:5]))
    target.parent.mkdir(parents=True, exist_ok=True)
    lock = target.parent / ("." + target.name + ".businessforge.lock")
    try:
        descriptor = os.open(lock, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    except FileExistsError as error:
        raise FileExistsError("Another apply operation owns the target lock") from error
    stage_root = None
    try:
        with os.fdopen(descriptor, "w") as stream:
            stream.write(digest)
        if target.exists() or target.is_symlink():
            raise FileExistsError("Apply target already exists")
        stage_root = Path(tempfile.mkdtemp(prefix=".bf-apply-", dir=target.parent))
        staged = stage_root / "snapshot"
        shutil.copytree(source, staged, symlinks=True)
        if (staged / "reports/source-inventory.json").read_bytes() != raw_record or verify_inventory(staged, record):
            raise ValueError("Staged snapshot changed during copy")
        if reviewing:
            verify_review(previous, source, review, review_sha256, expected_inventory_sha256)
        if target.exists() or target.is_symlink():
            raise FileExistsError("Apply target already exists")
        os.rename(staged, target)
        return target
    finally:
        if stage_root is not None:
            shutil.rmtree(stage_root, ignore_errors=True)
        lock.unlink(missing_ok=True)


def run_generate(manifest, output, previous=None, verify=False, *, seed_fixture=None):
    arguments = [str(ROOT / "scripts/generate_application.py"), str(Path(manifest).resolve()),
                 "--output", str(Path(output).absolute())]
    if previous:
        arguments.extend(["--previous-source", str(Path(previous).resolve())])
    if seed_fixture is not None:
        arguments.extend(["--seed-fixture", str(Path(seed_fixture).absolute())])
    if verify:
        arguments.append("--verify")
    result = GenerationProcessRunner().run("python3", arguments, cwd=ROOT, workspace=ROOT)
    if result["exitCode"] != 0:
        raise RuntimeError(result["stderr"] or result["stdout"] or "Generation failed")
    return {"status":"Generated","output":str(Path(output).absolute()),"stdout":result["stdout"]}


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


def run_project_tool(command, app, *, profile="all"):
    app = generated_directory(app)
    runner = ProcessRunner()
    steps = []
    started = time.monotonic()

    def execute(step_name, executable, arguments, cwd=app):
        beginning = time.monotonic()
        result = runner.run(executable, arguments, cwd=cwd, workspace=app)
        step = {
            "name": step_name,
            "command": [executable, *arguments],
            "exitCode": result["exitCode"],
            "status": result.get("status", "Passed" if result["exitCode"] == 0 else "Failed"),
            "durationMs": round((time.monotonic() - beginning) * 1000),
            "stdout": result["stdout"],
            "stderr": result["stderr"],
        }
        steps.append(step)
        return result

    def receipt(result):
        return {
            "status": result.get("status", "Passed" if result["exitCode"] == 0 else "Failed"),
            "command": command,
            "configuration": "Release",
            **({"profile": profile} if command == "test" else {}),
            "durationMs": round((time.monotonic() - started) * 1000),
            "exitCode": result["exitCode"],
            "stdout": result["stdout"],
            "stderr": result["stderr"],
            "steps": steps,
        }

    if command == "build":
        result = execute("backend-release-build", "dotnet",
                         ["build", "App.slnx", "--configuration", "Release"])
        if result["exitCode"] != 0:
            return receipt(result)

        frontend = app / "frontend"
        if (frontend / "package.json").is_file():
            result = execute("frontend-dependencies", "npm", ["ci"], cwd=frontend)
            if result["exitCode"] != 0:
                return receipt(result)
            result = execute("frontend-release-build", "npm", ["run", "build"], cwd=frontend)
            if result["exitCode"] != 0:
                return receipt(result)
    else:
        if profile not in ("all", "unit", "integration"):
            raise ValueError("Unsupported test profile")
        test_root = app / "tests"
        if test_root.is_symlink():
            raise ValueError("Test directory must be inside the generated application")
        tests = sorted(test_root.rglob("*.csproj")) if test_root.is_dir() else []
        if not tests:
            return receipt({
                "exitCode": 2,
                "stdout": "",
                "stderr": "No generated test project is available; test gate cannot pass",
            })
        with tempfile.TemporaryDirectory(prefix="bf-cli-trx-") as logs:
            for index, test in enumerate(tests):
                if test.is_symlink() or not test.resolve(strict=True).is_relative_to(test_root):
                    raise ValueError("A test project is outside the application")
                item = test.relative_to(app).as_posix()
                log_name = f"required-{index}.trx"
                arguments = ["test", item, "--configuration", "Release",
                             "--results-directory", logs, "--logger", f"trx;LogFileName={log_name}"]
                if profile != "all":
                    arguments.extend(["--filter", "Category=" + profile.capitalize()])
                result = execute("release-tests:" + item, "dotnet", arguments)
                if result["exitCode"] != 0:
                    return receipt(result)
                try:
                    steps[-1]["tests"] = successful_test_counts(Path(logs) / log_name)
                except ValueError as error:
                    result = {"exitCode": 2, "stdout": result["stdout"], "stderr": str(error) + ": " + item}
                    steps[-1].update(exitCode=2, status="Failed", stderr=result["stderr"])
                    return receipt(result)

    return receipt({
        "exitCode": 0, "stdout": "\n".join(step["stdout"] for step in steps), "stderr": "",
    })


def build_parser():
    parser = argparse.ArgumentParser(prog="businessforge", description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    projects = commands.add_parser("projects")
    project_commands = projects.add_subparsers(dest="project_command", required=True)
    listing = project_commands.add_parser("list")
    create = project_commands.add_parser("create")
    for catalog_command in (listing, create):
        store = catalog_command.add_mutually_exclusive_group()
        store.add_argument("--root", type=Path)
        store.add_argument("--api-origin", help="Use an explicit trusted Control API at http://127.0.0.1:<port>")
    create.add_argument("--slug", required=True)
    create.add_argument("--name", required=True)
    create.add_argument("--description", default="")
    importing = project_commands.add_parser("import")
    importing.add_argument("source", type=Path)
    importing.add_argument("--root", type=Path, default=ROOT/"business/projects")
    importing.add_argument("--manifest-relative", type=Path, default=Path("business.json"),
                           help="Canonical manifest for a local Git checkout")
    importing.add_argument("--apply-sha256", help="Apply a checkout preview using its reviewed manifest or projection hash")
    importing.add_argument("--slug", help="Project slug for a metadata projection")
    metadata = importing.add_mutually_exclusive_group()
    metadata.add_argument("--openapi-relative", type=Path, help="Explicit local OpenAPI JSON for a metadata projection")
    metadata.add_argument("--typescript-relative", type=Path, help="Explicit local TypeScript interface declarations")

    metadata.add_argument("--ef-metadata-relative", type=Path, help="Explicit local JSON exported from a trusted EF Core model")

    generate = commands.add_parser("generate")
    generate.add_argument("manifest", type=Path)
    generate.add_argument("--output", type=Path, required=True)
    generate.add_argument("--previous-source", type=Path)
    generate.add_argument("--seed-fixture", type=Path, help="Optional project fixture JSON for demo and test data")
    generate.add_argument("--verify", action="store_true")

    diff = commands.add_parser("diff")
    diff.add_argument("previous", type=Path)
    diff.add_argument("current", type=Path)
    diff.add_argument("--receipt", type=Path, help="Create a reviewed diff receipt outside both source trees")

    apply = commands.add_parser("apply")
    apply.add_argument("source", type=Path)
    apply.add_argument("target", type=Path)
    apply.add_argument("--expected-inventory-sha256", required=True)
    apply.add_argument("--previous", type=Path)
    apply.add_argument("--review", type=Path)
    apply.add_argument("--expected-review-sha256")

    for name in ("build", "test"):
        item = commands.add_parser(name)
        item.add_argument("application", type=Path)
        item.add_argument("--report", type=Path, help="Write JSON diagnostics to a new file (never overwrite)")
        if name == "test":
            item.add_argument("--profile", choices=("all", "unit", "integration"), default="all")
    return parser


def main(argv=None):
    args = build_parser().parse_args(argv)
    if args.command == "projects":
        catalog: ProjectCatalogCommands = LocalProjectCatalog()
        if api_origin := getattr(args, "api_origin", None):
            catalog = LoopbackProjectCatalog(api_origin, os.getenv("BF_CONTROL_API_TOKEN"))
        root = args.root if args.root is not None else ROOT / "business/projects"
        if args.project_command == "list":
            result = catalog.list_projects(root)
        elif args.project_command == "create":
            result = catalog.create_project(root, args.slug, args.name, args.description)
        else:
            selected = next((MetadataSelection(kind, relative) for kind, relative in (
                ("openapi", args.openapi_relative), ("typescript", args.typescript_relative),
                ("ef-metadata", args.ef_metadata_relative)) if relative is not None), None)
            request = CheckoutImportRequest(args.source, args.root, args.manifest_relative,
                                            args.slug, selected, args.apply_sha256)
            if args.source.is_dir():
                result = catalog.inspect_checkout(request)
            else:
                if any(item is not None for item in (request.reviewed_sha256, request.metadata_slug, selected)):
                    raise ValueError("Review and metadata options apply only to checkout imports")
                result = catalog.import_manifest(args.source, args.root)
    elif args.command == "generate":
        result = run_generate(args.manifest, args.output, args.previous_source, args.verify,
                              seed_fixture=args.seed_fixture)
    elif args.command == "diff":
        result = (write_diff_receipt(args.previous, args.current, args.receipt) if args.receipt
                  else diff_sources(args.previous, args.current))
    elif args.command == "apply":
        result = {"path": str(apply_snapshot(args.source, args.target, args.expected_inventory_sha256,
                                            previous=args.previous, review=args.review,
                                            review_sha256=args.expected_review_sha256))}
    else:
        result = run_project_tool(args.command, args.application, profile=getattr(args, "profile", "all"))
    receipt = json.dumps(result, ensure_ascii=False, indent=2)
    if args.command in ("build", "test") and args.report:
        with args.report.open("x", encoding="utf-8") as report:
            report.write(receipt + "\n")
    print(receipt)
    if args.command == "projects" and isinstance(result, dict) and result.get("status") == "Conflict":
        return 2
    return int(result.get("exitCode", 0)) if args.command in ("build", "test") else 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, RuntimeError) as error:
        print(str(error),file=sys.stderr)
        raise SystemExit(1)
