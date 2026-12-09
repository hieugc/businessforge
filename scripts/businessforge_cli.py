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
import xml.etree.ElementTree as ET
from pathlib import Path

from execution_graph import ProcessRunner
from generation_artifacts import inventory, verify_inventory
from repository_import import analyze_openapi, detect_metadata

ROOT = Path(__file__).resolve().parents[1]
SLUG = re.compile(r"\A[a-z][a-z0-9_]{0,62}\Z")


def validate_slug(value):
    if not isinstance(value, str) or not SLUG.fullmatch(value):
        raise ValueError("Project slug must match [a-z][a-z0-9_]{0,62}")
    return value


def create_project_manifest(root, slug, name, description=""):
    slug = validate_slug(slug)
    name = (name or "").strip()
    description = (description or "").strip()
    if len(name) < 2 or len(name) > 80 or any(ord(c) < 32 for c in name):
        raise ValueError("Project name must contain 2–80 printable characters")
    if len(description) > 500:
        raise ValueError("Project description cannot exceed 500 characters")
    root = Path(root).resolve()
    root.mkdir(parents=True, exist_ok=True)
    target = root / (slug + ".json")
    if target.exists() or target.is_symlink():
        raise FileExistsError("Project manifest already exists: " + str(target))
    manifest = {
        "schemaVersion": "1.0", "project": slug, "name": name, "description": description,
        "types": [], "entities": [], "relationships": [],
        "features": [], "workflows": [], "rules": [], "permissions": []
    }
    data = (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL
    descriptor = os.open(target, flags, 0o600)
    with os.fdopen(descriptor, "wb") as stream:
        stream.write(data)
    return target


def read_manifest_for_import(source):
    source = Path(source)
    if source.is_symlink() or not source.is_file():
        raise ValueError("Import source must be a regular manifest file")
    with source.open("rb") as stream:
        raw = stream.read(4 * 1024 * 1024 + 1)
    if len(raw) > 4 * 1024 * 1024:
        raise ValueError("Manifest exceeds the 4 MiB import limit")
    try:
        manifest = json.loads(raw.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ValueError("Import source is not valid UTF-8 JSON") from error
    if not isinstance(manifest, dict) or manifest.get("schemaVersion") != "1.0":
        raise ValueError("Unsupported manifest schema version")
    slug = validate_slug(manifest.get("project"))
    if not isinstance(manifest.get("entities"), list):
        raise ValueError("Manifest entities must be an array")
    return raw, slug, manifest


def import_manifest(source, root, *, expected_sha256=None):
    raw, slug, _ = read_manifest_for_import(source)
    if expected_sha256 is not None and not hmac.compare_digest(
            hashlib.sha256(raw).hexdigest(), expected_sha256):
        raise ValueError("Reviewed manifest changed before apply")
    return save_import_bytes(root, slug, raw)


def save_import_bytes(root, slug, raw):
    root = Path(root).resolve()
    root.mkdir(parents=True, exist_ok=True)
    target = root / (slug + ".json")
    if target.exists() or target.is_symlink():
        raise FileExistsError("Project manifest already exists: " + str(target))
    descriptor = os.open(target, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    try:
        with os.fdopen(descriptor, "wb") as stream:
            stream.write(raw)
    except Exception:
        target.unlink(missing_ok=True)
        raise
    return target


def inspect_checkout(source, root, candidate, apply_sha256=None, *, metadata_slug=None, openapi_relative=None):
    source = Path(source)
    if source.is_symlink() or not source.is_dir():
        raise ValueError("Checkout source must be a real directory")
    source = source.resolve(strict=True)
    if not (source / ".git").exists():
        raise ValueError("Checkout source must have a local Git working tree")
    candidate = Path(candidate)
    if candidate.is_absolute() or not candidate.parts or ".." in candidate.parts or candidate.suffix != ".json":
        raise ValueError("Select a relative manifest JSON path within the checkout")
    manifest_path = source
    for part in candidate.parts:
        manifest_path /= part
        if manifest_path.is_symlink():
            raise ValueError("Symbolic links are not allowed in checkout manifest paths")
    root = Path(root).resolve()
    if root.is_relative_to(source):
        raise ValueError("Choose a separate project catalog; the source checkout stays read-only")
    if openapi_relative is not None or (metadata_slug is not None and not manifest_path.exists()):
        return inspect_repository_metadata(source, root, validate_slug(metadata_slug),
                                           openapi_relative, apply_sha256)
    raw, slug, manifest = read_manifest_for_import(manifest_path)
    digest = hashlib.sha256(raw).hexdigest()
    target = root / (slug + ".json")
    if apply_sha256 is not None:
        if not re.fullmatch(r"[0-9a-f]{64}", apply_sha256):
            raise ValueError("Expected manifest SHA-256 is invalid")
        target = import_manifest(manifest_path, root, expected_sha256=apply_sha256)
        status = "Imported"
    else:
        status = "Conflict" if target.exists() or target.is_symlink() else "Preview"
    return {"status": status, "source": candidate.as_posix(), "project": slug,
            "entityCount": len(manifest["entities"]), "manifestSha256": digest, "path": str(target)}


def inspect_repository_metadata(source, root, slug, openapi_relative, apply_sha256):
    detected, truncated = detect_metadata(source)
    candidates = detected["openApi"]
    if openapi_relative is None and (truncated or len(candidates) != 1):
        if apply_sha256 is not None:
            raise ValueError("Specify one OpenAPI JSON document before applying metadata import")
        return {"status": "MetadataSelectionRequired", "detected": detected, "scanTruncated": truncated,
                "diagnostic": "Select --openapi-relative; EF and TypeScript candidates are not converted"}
    spec = openapi_relative or candidates[0]
    review = analyze_openapi(source, spec, slug)
    raw = (json.dumps(review, ensure_ascii=False, sort_keys=True, separators=(",", ":")) + "\n").encode("utf-8")
    digest = hashlib.sha256(raw).hexdigest()
    target = root / (slug + ".json")
    status = ("Conflict" if target.exists() or target.is_symlink() else "MetadataPreview")
    if not review["manifest"]["entities"]:
        status = "NoSupportedEntities"
    if apply_sha256 is not None:
        if not re.fullmatch(r"[0-9a-f]{64}", apply_sha256) or not hmac.compare_digest(digest, apply_sha256):
            raise ValueError("Reviewed OpenAPI projection changed before apply")
        if not review["manifest"]["entities"]:
            raise ValueError("No supported entity can be imported")
        manifest = (json.dumps(review["manifest"], ensure_ascii=False, indent=2) + "\n").encode("utf-8")
        target = save_import_bytes(root, slug, manifest)
        status = "Imported"
    return {**review, "status": status, "reviewSha256": digest, "detected": detected,
            "scanTruncated": truncated, "path": str(target)}


def list_projects(root):
    root = Path(root).resolve()
    if not root.exists():
        return []
    results = []
    for path in sorted(root.glob("*.json"), key=lambda item: item.stem):
        if path.is_symlink() or not path.is_file():
            raise ValueError("Project catalog contains an unsafe file: " + path.name)
        manifest = json.loads(path.read_text(encoding="utf-8"))
        slug = validate_slug(manifest.get("project"))
        if slug != path.stem:
            raise ValueError("Manifest filename does not match project slug: " + path.name)
        results.append({"project":slug,"description":manifest.get("description",""),
                        "entityCount":len(manifest.get("entities",[])),"path":str(path)})
    return results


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
    result = ProcessRunner().run("python3", arguments, cwd=ROOT, workspace=ROOT)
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

    def execute(step_name, executable, arguments, cwd=app):
        result = runner.run(executable, arguments, cwd=cwd, workspace=app)
        step = {
            "name": step_name,
            "command": [executable, *arguments],
            "exitCode": result["exitCode"],
            "stdout": result["stdout"],
            "stderr": result["stderr"],
        }
        steps.append(step)
        return result

    def failed(result):
        return {
            "status": "Failed",
            "command": command,
            "exitCode": result["exitCode"],
            "stdout": result["stdout"],
            "stderr": result["stderr"],
            "steps": steps,
        }

    if command == "build":
        result = execute("backend-release-build", "dotnet",
                         ["build", "App.slnx", "--configuration", "Release"])
        if result["exitCode"] != 0:
            return failed(result)

        frontend = app / "frontend"
        if (frontend / "package.json").is_file():
            result = execute("frontend-dependencies", "npm", ["ci"], cwd=frontend)
            if result["exitCode"] != 0:
                return failed(result)
            result = execute("frontend-release-build", "npm", ["run", "build"], cwd=frontend)
            if result["exitCode"] != 0:
                return failed(result)
    else:
        if profile not in ("all", "unit", "integration"):
            raise ValueError("Unsupported test profile")
        test_root = app / "tests"
        if test_root.is_symlink():
            raise ValueError("Test directory must be inside the generated application")
        tests = sorted(test_root.rglob("*.csproj")) if test_root.is_dir() else []
        if not tests:
            return {
                "status": "Failed",
                "command": command,
                "exitCode": 2,
                "stdout": "",
                "stderr": "No generated test project is available; test gate cannot pass",
                "steps": [],
            }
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
                    return failed(result)
                try:
                    steps[-1]["tests"] = successful_test_counts(Path(logs) / log_name)
                except ValueError as error:
                    result = {"exitCode": 2, "stdout": result["stdout"], "stderr": str(error) + ": " + item}
                    steps[-1].update(exitCode=2, stderr=result["stderr"])
                    return failed(result)

    return {
        "status": "Passed",
        "command": command,
        "exitCode": 0,
        "stdout": "\n".join(step["stdout"] for step in steps),
        "stderr": "",
        "steps": steps,
    }


def build_parser():
    parser = argparse.ArgumentParser(prog="businessforge", description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    projects = commands.add_parser("projects")
    project_commands = projects.add_subparsers(dest="project_command", required=True)
    listing = project_commands.add_parser("list")
    listing.add_argument("--root", type=Path, default=ROOT/"business/projects")
    create = project_commands.add_parser("create")
    create.add_argument("--root", type=Path, default=ROOT/"business/projects")
    create.add_argument("--slug", required=True)
    create.add_argument("--name", required=True)
    create.add_argument("--description", default="")
    importing = project_commands.add_parser("import")
    importing.add_argument("source", type=Path)
    importing.add_argument("--root", type=Path, default=ROOT/"business/projects")
    importing.add_argument("--manifest-relative", type=Path, default=Path("business.json"),
                           help="Canonical manifest for a local Git checkout")
    importing.add_argument("--apply-sha256", help="Apply a checkout preview using its reviewed manifest or projection hash")
    importing.add_argument("--slug", help="Project slug for an OpenAPI metadata projection")
    importing.add_argument("--openapi-relative", type=Path, help="Explicit local OpenAPI JSON for a metadata projection")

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
        if args.project_command == "list":
            result = list_projects(args.root)
        elif args.project_command == "create":
            result = {"path":str(create_project_manifest(args.root,args.slug,args.name,args.description))}
        else:
            if args.source.is_dir():
                result = inspect_checkout(args.source, args.root, args.manifest_relative, args.apply_sha256,
                                          metadata_slug=args.slug, openapi_relative=args.openapi_relative)
            else:
                if any(item is not None for item in (args.apply_sha256, args.slug, args.openapi_relative)):
                    raise ValueError("Review and metadata options apply only to checkout imports")
                result = {"path":str(import_manifest(args.source,args.root))}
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
    if args.command == "projects" and result.get("status") == "Conflict":
        return 2
    return int(result.get("exitCode", 0)) if args.command in ("build", "test") else 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, RuntimeError) as error:
        print(str(error),file=sys.stderr)
        raise SystemExit(1)
