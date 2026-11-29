#!/usr/bin/env python3
"""Create an initial EF migration and reviewable SQL from trusted generated starter source.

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

EF_VERSION = "10.0.3"

def migration_commands(context, infrastructure, web):
    flags = ["--project",str(infrastructure),"--startup-project",str(web),
             "--context",context,"--configuration","Release","--no-build"]
    return [["dotnet","build","App.slnx","--configuration","Release"],
            ["dotnet","ef","migrations","add","InitialBusinessSchema",*flags,"--output-dir","Persistence/Migrations"],
            ["dotnet","build","App.slnx","--configuration","Release"],
            ["dotnet","ef","migrations","script",*flags,"--idempotent","--output","initial.sql"]]

def validate_sql(sql):
    if not sql.strip():
        raise ValueError("EF generated empty SQL")
    return {"status":"ReviewRequired","sqlSha256":hashlib.sha256(sql).hexdigest(),
            "canApply":False,"baseMigrationId":None,"scope":"initial-migration-only",
            "provider":"Npgsql","toolVersion":EF_VERSION}

def run(command, cwd):
    return subprocess.run(command,cwd=cwd,check=True,text=True,capture_output=True,timeout=600).stdout

def prepare(source, output):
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
            raise ValueError("Initial migration requires an empty migration history")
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
        for command in migration_commands(context,infra,web):
            run(command,app)
        sql = (app/"initial.sql").read_bytes()
        receipt = validate_sql(sql)
        receipt["projectId"] = project
        receipt["manifestDigest"] = plan["manifestDigest"]
        shutil.copytree(migration_dir,bundle/"Migrations")
        (bundle/"initial.sql").write_bytes(sql)
        (bundle/"migration-review.json").write_text(json.dumps(receipt,indent=2)+"\n",encoding="utf-8")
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
    args=parser.parse_args()
    print(prepare(args.trusted_starter.resolve(),args.output.absolute()))
