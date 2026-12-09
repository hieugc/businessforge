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
from pathlib import Path

from execution_graph import ProcessRunner
from generation_artifacts import inventory, verify_inventory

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
        "schemaVersion": "1.0", "project": slug, "description": description,
        "types": [], "entities": [], "relationships": [],
        "features": [], "workflows": [], "rules": [], "permissions": []
    }
    data = (json.dumps(manifest, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL
    descriptor = os.open(target, flags, 0o600)
    with os.fdopen(descriptor, "wb") as stream:
        stream.write(data)
    return target


def import_manifest(source, root):
    source = Path(source)
    if source.is_symlink() or not source.is_file():
        raise ValueError("Import source must be a regular manifest file")
    raw = source.read_bytes()
    if len(raw) > 4 * 1024 * 1024:
        raise ValueError("Manifest exceeds the 4 MiB import limit")
    try:
        manifest = json.loads(raw)
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ValueError("Import source is not valid UTF-8 JSON") from error
    if not isinstance(manifest, dict) or manifest.get("schemaVersion") != "1.0":
        raise ValueError("Unsupported manifest schema version")
    slug = validate_slug(manifest.get("project"))
    if not isinstance(manifest.get("entities"), list):
        raise ValueError("Manifest entities must be an array")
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


def diff_sources(previous, current):
    old = inventory(Path(previous))["files"]
    new = inventory(Path(current))["files"]
    return {
        "added": sorted(new.keys() - old.keys()),
        "removed": sorted(old.keys() - new.keys()),
        "modified": sorted(path for path in old.keys() & new.keys() if old[path] != new[path]),
        "unchanged": sorted(path for path in old.keys() & new.keys() if old[path] == new[path])
    }


def apply_snapshot(source, target, expected_inventory_sha256):
    """Publish a verified snapshot to a new directory; existing targets are never updated."""
    source, target = Path(source).resolve(strict=True), Path(target).absolute()
    if source.is_symlink() or not source.is_dir():
        raise ValueError("Source must be a regular generated directory")
    if target.exists() or target.is_symlink():
        raise FileExistsError("Apply target already exists")
    if target.resolve().is_relative_to(source):
        raise ValueError("Apply target must be outside the source")
    record_path = source / "reports/source-inventory.json"
    if record_path.is_symlink() or not record_path.is_file():
        raise ValueError("Source inventory is missing")
    digest = hashlib.sha256(record_path.read_bytes()).hexdigest()
    if not isinstance(expected_inventory_sha256, str) or not re.fullmatch(r"[0-9a-f]{64}", expected_inventory_sha256):
        raise ValueError("Expected inventory SHA-256 is invalid")
    if not hmac.compare_digest(digest, expected_inventory_sha256):
        raise ValueError("Expected inventory digest does not match")
    record = json.loads(record_path.read_text(encoding="utf-8"))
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
        if verify_inventory(staged, record):
            raise ValueError("Staged snapshot changed during copy")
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


def run_project_tool(command, app):
    app = Path(app).resolve(strict=True)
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
        tests = list((app / "tests").rglob("*.csproj")) if (app / "tests").is_dir() else []
        if not tests:
            return {
                "status": "Failed",
                "command": command,
                "exitCode": 2,
                "stdout": "",
                "stderr": "No generated test project is available; test gate cannot pass",
                "steps": [],
            }
        result = execute("release-tests", "dotnet",
                         ["test", "App.slnx", "--configuration", "Release"])
        if result["exitCode"] != 0:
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

    generate = commands.add_parser("generate")
    generate.add_argument("manifest", type=Path)
    generate.add_argument("--output", type=Path, required=True)
    generate.add_argument("--previous-source", type=Path)
    generate.add_argument("--seed-fixture", type=Path, help="Optional project fixture JSON for demo and test data")
    generate.add_argument("--verify", action="store_true")

    diff = commands.add_parser("diff")
    diff.add_argument("previous", type=Path)
    diff.add_argument("current", type=Path)

    apply = commands.add_parser("apply")
    apply.add_argument("source", type=Path)
    apply.add_argument("target", type=Path)
    apply.add_argument("--expected-inventory-sha256", required=True)

    for name in ("build", "test"):
        item = commands.add_parser(name)
        item.add_argument("application", type=Path)
    return parser


def main(argv=None):
    args = build_parser().parse_args(argv)
    if args.command == "projects":
        if args.project_command == "list":
            result = list_projects(args.root)
        elif args.project_command == "create":
            result = {"path":str(create_project_manifest(args.root,args.slug,args.name,args.description))}
        else:
            result = {"path":str(import_manifest(args.source,args.root))}
    elif args.command == "generate":
        result = run_generate(args.manifest, args.output, args.previous_source, args.verify,
                              seed_fixture=args.seed_fixture)
    elif args.command == "diff":
        result = diff_sources(args.previous,args.current)
    elif args.command == "apply":
        result = {"path":str(apply_snapshot(args.source,args.target,args.expected_inventory_sha256))}
    else:
        result = run_project_tool(args.command,args.application)
    print(json.dumps(result,ensure_ascii=False,indent=2))
    return int(result.get("exitCode", 0)) if args.command in ("build", "test") else 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, RuntimeError) as error:
        print(str(error),file=sys.stderr)
        raise SystemExit(1)
