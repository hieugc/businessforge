#!/usr/bin/env python3
"""Create initial or incremental EF migrations and reviewable SQL from trusted generated starter source.

This is an explicit local operator command, not a worker step. No database update or
production connection is performed. Requires dotnet-ef 10.0.3 installed by the operator.
Never run this command against untrusted source code.
"""
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path
from generation_artifacts import verify_inventory
from migration_safety import classify_sql_risks

EF_VERSION = "10.0.3"

def ef_flags(context, infrastructure, web):
    return ["--project", str(infrastructure), "--startup-project", str(web),
            "--context", context, "--configuration", "Release", "--no-build"]

def script_command(flags, base, target, output):
    return ["dotnet", "ef", "migrations", "script", base or "0", target,
            *flags, "--idempotent", "--output", str(output)]

def migration_commands(context, infrastructure, web):
    flags = ef_flags(context, infrastructure, web)
    return [["dotnet", "build", "App.slnx", "--configuration", "Release"],
            ["dotnet", "ef", "migrations", "add", "InitialBusinessSchema",
             *flags, "--output-dir", "Persistence/Migrations"],
            ["dotnet", "build", "App.slnx", "--configuration", "Release"],
            ["dotnet", "ef", "migrations", "script", *flags,
             "--idempotent", "--output", "initial.sql"]]

def validate_sql(sql):
    if not sql.strip():
        raise ValueError("EF generated empty SQL")
    return {"status": "ReviewRequired", "sqlSha256": hashlib.sha256(sql).hexdigest(),
            "canApply": False, "baseMigrationId": None, "scope": "initial-migration-only",
            "provider": "Npgsql", "toolVersion": EF_VERSION,
            "risks": classify_sql_risks(sql.decode("utf-8-sig"))}

def migration_inventory(folder):
    if folder.is_symlink() or not folder.is_dir():
        raise ValueError("Missing or unsafe migration directory")
    files = {}
    for path in sorted(folder.iterdir()):
        if path.is_symlink() or not path.is_file() or path.suffix != ".cs":
            raise ValueError("Migration directory must contain only regular C# files")
        files[path.name] = hashlib.sha256(path.read_bytes()).hexdigest()
    return files

def migration_ids(folder):
    files = migration_inventory(folder)
    snapshots = [name for name in files if name.endswith("ModelSnapshot.cs")]
    if len(snapshots) != 1:
        raise ValueError("Expected exactly one EF model snapshot")
    ids = []
    for name in files:
        if name.endswith(".Designer.cs"):
            match = re.fullmatch(r"(\d{14}_[A-Za-z0-9_]+)\.Designer\.cs", name)
            if not match or match[1] + ".cs" not in files:
                raise ValueError("Invalid EF migration source/designer pair")
            migration_id = match[1]
            source = (folder / name).read_text(encoding="utf-8-sig")
            if re.findall(r'\[Migration\(\s*"([^"]+)"\s*\)\]', source) != [migration_id]:
                raise ValueError("EF migration designer ID mismatch")
            ids.append(migration_id)
    expected = set(snapshots) | {i + suffix for i in ids for suffix in (".cs", ".Designer.cs")}
    if not ids or set(files) != expected:
        raise ValueError("Unexpected or missing migration source files")
    return sorted(ids)

def load_baseline(bundle, project):
    if bundle.is_symlink() or not bundle.is_dir():
        raise ValueError("Baseline must be a regular bundle directory")
    for name in ("migration-review.json", "initial.sql", "Migrations"):
        if (bundle / name).is_symlink():
            raise ValueError("Baseline symlinks are forbidden")
    receipt = json.loads((bundle / "migration-review.json").read_text())
    if receipt.get("projectId") != project:
        raise ValueError("Baseline project mismatch")
    if (receipt.get("status") != "ReviewRequired" or receipt.get("canApply") is not False
            or receipt.get("provider") != "Npgsql" or receipt.get("toolVersion") != EF_VERSION):
        raise ValueError("Unsupported baseline receipt")
    if hashlib.sha256((bundle / "initial.sql").read_bytes()).hexdigest() != receipt.get("sqlSha256"):
        raise ValueError("Baseline SQL checksum mismatch")
    folder = bundle / "Migrations"
    if migration_inventory(folder) != receipt.get("migrationFiles"):
        raise ValueError("Baseline migration inventory mismatch (regenerate legacy bundles)")
    ids = migration_ids(folder)
    if ids != receipt.get("migrationIds") or ids[-1] != receipt.get("migrationId"):
        raise ValueError("Baseline migration lineage mismatch")
    if receipt.get("baseMigrationId") != (ids[-2] if len(ids) > 1 else None):
        raise ValueError("Baseline migration predecessor mismatch")
    if not isinstance(receipt.get("manifestDigest"), str) or not receipt["manifestDigest"]:
        raise ValueError("Baseline revision missing")
    return receipt

def pending_model_changes(flags, cwd):
    try:
        run(["dotnet", "ef", "migrations", "has-pending-model-changes", *flags], cwd)
        return False
    except subprocess.CalledProcessError as exc:
        message = (exc.stdout or "") + "\n" + (exc.stderr or "")
        if exc.returncode == 1 and "Changes have been made to the model since the last migration. Add a new migration." in message:
            return True
        raise

def run(command, cwd):
    env = os.environ.copy()
    # dotnet-ef 10.0.3 is packaged against the .NET 8 tool host. The self-hosted
    # Apple Silicon runner also has a legacy x64 .NET 8 runtime; force the ARM64
    # .NET 10 host rather than attempting to load that incompatible runtime.
    if command[:2] == ["dotnet", "ef"]:
        env["DOTNET_ROLL_FORWARD"] = "Major"
    return subprocess.run(command,cwd=cwd,check=True,text=True,capture_output=True,
                          timeout=600,env=env).stdout

def prepare(source, output, baseline=None):
    if output.exists() or output.is_symlink():
        raise FileExistsError("Refusing to replace migration output")
    if output.resolve().is_relative_to(source.resolve()):
        raise ValueError("Output must be outside source tree")
    record = json.loads((source/"reports/source-inventory.json").read_text())
    changes = verify_inventory(source,record)
    if changes:
        raise ValueError("Starter source differs from its inventory: "+str(changes[:5]))
    plan = json.loads((source/"generation-plan.json").read_text())["plan"]
    project = plan["projectId"]
    if not re.fullmatch(r"[a-z][a-z0-9_]*",project):
        raise ValueError("Unsupported project identifier")
    previous = load_baseline(baseline, project) if baseline is not None else None
    if baseline is not None and output.resolve().is_relative_to(baseline.resolve()):
        raise ValueError("Output must be outside the baseline bundle")
    prefix = project[0].upper()+project[1:]
    context = prefix+"DbContext"
    output.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".bf-migration-",dir=output.parent) as tmp:
        root = Path(tmp)
        app = root/"app"
        bundle = root/"bundle"
        shutil.copytree(source,app)
        bundle.mkdir()
        infra = Path("src/App.Infrastructure/App.Infrastructure.csproj")
        web = Path("src/App.Web/App.Web.csproj")
        migration_dir = app/infra.parent/"Persistence/Migrations"
        if migration_dir.exists():
            raise ValueError("Starter must not contain migration history; supply --baseline separately")
        if previous:
            shutil.copytree(baseline / "Migrations", migration_dir)
            if migration_inventory(migration_dir) != previous["migrationFiles"]:
                raise ValueError("Baseline changed while staging")
        version = run(["dotnet","ef","--version"],app)
        if EF_VERSION not in version.split():
            raise ValueError("Install the pinned dotnet-ef "+EF_VERSION+" tool first")
        tree = ET.parse(app/web)
        group = ET.SubElement(tree.getroot(),"ItemGroup")
        design = ET.SubElement(group,"PackageReference",Include="Microsoft.EntityFrameworkCore.Design",Version=EF_VERSION)
        ET.SubElement(design,"PrivateAssets").text="all"
        ET.indent(tree,space="  ")
        tree.write(app/web,encoding="utf-8")
        factory = app/web.parent/"MigrationDesignFactory.cs"
        factory.write_text(f"""using BusinessForge.Generated.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace App.Web;
public sealed class MigrationDesignFactory : IDesignTimeDbContextFactory<{context}>
{{
    public {context} CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<{context}>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=design_only;Username=design_only;Timeout=1").Options);
}}
""",encoding="utf-8")
        flags = ef_flags(context, infra, web)
        build = ["dotnet", "build", "App.slnx", "--configuration", "Release"]
        run(build, app)
        base = previous["migrationId"] if previous else None
        if previous and not pending_model_changes(flags, app):
            receipt = {"status": "NoChanges", "canApply": False, "projectId": project,
                       "provider": "Npgsql", "toolVersion": EF_VERSION,
                       "baseMigrationId": base, "migrationId": None,
                       "manifestDigest": plan["manifestDigest"],
                       "baseManifestDigest": previous["manifestDigest"],
                       "migrationIds": previous["migrationIds"], "risks": []}
        else:
            name = "BusinessSchema" + str(len(previous["migrationIds"]) + 1) if previous else "InitialBusinessSchema"
            run(["dotnet", "ef", "migrations", "add", name, *flags,
                 "--output-dir", "Persistence/Migrations"], app)
            ids = migration_ids(migration_dir)
            old_ids = previous["migrationIds"] if previous else []
            if ids[:-1] != old_ids or len(ids) != len(old_ids) + 1:
                raise ValueError("EF did not append exactly one migration")
            files = migration_inventory(migration_dir)
            if previous and any(files.get(path) != digest
                                for path, digest in previous["migrationFiles"].items()
                                if not path.endswith("ModelSnapshot.cs")):
                raise ValueError("EF modified historical migration source")
            run(build, app)
            run(script_command(flags, base, ids[-1], "initial.sql"), app)
            sql = (app / "initial.sql").read_bytes()
            receipt = validate_sql(sql)
            receipt.update(projectId=project, manifestDigest=plan["manifestDigest"],
                           migrationId=ids[-1], migrationIds=ids, migrationFiles=files,
                           baseMigrationId=base,
                           baseManifestDigest=previous["manifestDigest"] if previous else None,
                           scope="incremental-migration" if previous else "initial-migration-only")
            shutil.copytree(migration_dir, bundle / "Migrations")
            (bundle / "initial.sql").write_bytes(sql)
        (bundle / "migration-review.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        # Reserve a fresh destination; never edit the source starter in place.
        output.mkdir()
        try:
            os.replace(bundle,output)
        except OSError:
            if output.is_dir() and not any(output.iterdir()):
                output.rmdir()
            raise
    return output

if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("trusted_starter",type=Path)
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--baseline", type=Path, help="Prior trusted migration bundle (not a NoChanges receipt)")
    args=parser.parse_args()
    try:
        print(prepare(args.trusted_starter.resolve(), args.output.absolute(), args.baseline))
    except subprocess.CalledProcessError as exc:
        raise SystemExit((exc.stdout or "") + "\n" + (exc.stderr or "")) from exc
