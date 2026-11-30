#!/usr/bin/env python3
"""Generate an isolated, independent starter from the versioned GenerationPlan.

Uses official .NET SDK project templates and the repository's already-pinned React/Vite
dependencies. Supports explicitly granted collection and detail queries only; no mutations or GitHub publication.
The CleanArchitecture upstream template's excluded runtime dependencies are not imported.
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path, PurePosixPath
from execution_graph import validate_generation_plan

ROOT = Path(__file__).resolve().parents[1]
GEN = ROOT / "tools/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"
PROFILE = ROOT / "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json"
TOOLCHAIN_SNAPSHOT = "dotnet-sdk:10.0.100;sdk-starter:1.1.0;njsonschema:11.6.1;npgsql-ef:10.0.3;jwt-bearer:10.0.0;node-major:22"

def run(*args, cwd=ROOT):
    completed = subprocess.run(list(map(str, args)), cwd=cwd, check=True,
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, timeout=600)
    return completed.stdout

def safe_path(root, relative):
    if not isinstance(relative, str) or "\\" in relative:
        raise ValueError("Invalid output path")
    parts = PurePosixPath(relative)
    if parts.is_absolute() or not parts.parts or ".." in parts.parts:
        raise ValueError("Output path must remain inside staging")
    result = root
    for part in parts.parts:
        result = result / part
        if result.is_symlink():
            raise ValueError("Symlink in output path")
    return result

def create_solution_file(stage):
    """Create a minimal SDK-supported .slnx document without version-specific template options."""
    solution = stage / "App.slnx"
    if solution.exists() or solution.is_symlink():
        raise FileExistsError("Refusing to overwrite generated solution: " + str(solution))
    ET.ElementTree(ET.Element("Solution")).write(
        solution, encoding="utf-8", xml_declaration=True, short_empty_elements=True)
    return solution


def validate_target(target):
    if target.exists() or target.is_symlink():
        raise FileExistsError("Refusing to overwrite: " + str(target))

def validate_graph(projects, refs):
    ids = [p["projectId"] for p in projects]
    if len(set(ids)) != len(ids):
        raise ValueError("Duplicate project")
    allowed = {("Application", "Domain"), ("Infrastructure", "Domain"),
               ("Infrastructure", "Application"), ("Web", "Application"),
               ("Web", "Infrastructure")}
    pairs = [(r["fromProject"], r["toProject"]) for r in refs]
    if len(set(pairs)) != len(pairs) or any(a not in ids or b not in ids or (a, b) not in allowed for a, b in pairs):
        raise ValueError("Invalid architecture project reference")
    if set(pairs) != allowed:
        raise ValueError("Missing mandatory architecture project reference")

def write(root, path, content):
    target = safe_path(root, path)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(content, encoding="utf-8")
    return target

def add_package(project, name, version):
    tree = ET.parse(project)
    group = ET.SubElement(tree.getroot(), "ItemGroup")
    ET.SubElement(group, "PackageReference", Include=name, Version=version)
    ET.indent(tree, space="  ")
    tree.write(project, encoding="utf-8", xml_declaration=False)

def add_embedded_resource(project, include, logical_name):
    tree = ET.parse(project)
    root = tree.getroot()
    existing = [item for item in root.findall(".//EmbeddedResource") if item.get("Include") == include]
    if existing:
        raise ValueError("Embedded seed resource already declared: " + include)
    group = ET.SubElement(root, "ItemGroup")
    ET.SubElement(group, "EmbeddedResource", Include=include, LogicalName=logical_name)
    ET.indent(tree, space="  ")
    tree.write(project, encoding="utf-8", xml_declaration=False)


def generator(input_dir, *options):
    return run("dotnet", "run", "--no-build", "--configuration", "Release", "--project", GEN, "--",
               "--input", input_dir, "--schema", SCHEMA, *options)

def frontend(stage, ir, project_root, queries, details=()):
    folder = safe_path(stage, project_root)
    folder.mkdir(parents=True, exist_ok=True)
    # Reuse pinned, reviewed versions and lockfile; no network resolution until explicit verify.
    package = json.loads((ROOT / "studio/package.json").read_text())
    lock = json.loads((ROOT / "studio/package-lock.json").read_text())
    package["name"] = "generated-" + ir["projectId"]
    lock["name"] = package["name"]
    lock["packages"][""]["name"] = package["name"]
    write(stage, project_root + "/package.json", json.dumps(package, indent=2) + "\n")
    write(stage, project_root + "/package-lock.json", json.dumps(lock, indent=2) + "\n")
    shutil.copyfile(ROOT / "studio/tsconfig.json", folder / "tsconfig.json")
    write(stage, project_root + "/vite.config.ts",
          "import { defineConfig } from 'vite';\nimport react from '@vitejs/plugin-react';\nexport default defineConfig({plugins:[react()],server:{proxy:{'/api':'http://127.0.0.1:5071'}}});\n")
    write(stage, project_root + "/index.html",
          '<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Generated application</title><div id="root"></div><script type="module" src="/src/main.tsx"></script></html>\n')
    resources = [{"id": e["stableId"], "name": e["name"], "fields": [f["name"] for f in e["fields"]]} for e in ir["entities"]]
    write(stage, project_root + "/src/generated/resources.json", json.dumps(resources, indent=2) + "\n")
    # JSON metadata is generated as TypeScript too, so no resolveJsonModule setting is necessary.
    write(stage, project_root + "/src/generated/resources.ts",
          "export const resources: readonly {id:string; name:string; fields:readonly string[]}[] = " + json.dumps(resources, ensure_ascii=True) + ";\n")
    public_queries = [{k:q[k] for k in ("featureId","name","path","fields","entity","primaryKey")} for q in queries]
    write(stage, project_root + "/src/generated/queries.ts",
          "export const queries: readonly {featureId:string;name:string;path:string;fields:readonly string[];entity:string;primaryKey:string}[] = " + json.dumps(public_queries) + ";\n")
    public_details = [{k:d[k] for k in ("featureId","name","entity","path","routeParameter","primaryKey","fields")} for d in details]
    write(stage, project_root + "/src/generated/details.ts",
          "export const details: readonly {featureId:string;name:string;entity:string;path:string;routeParameter:string;primaryKey:string;fields:readonly string[]}[] = " + json.dumps(public_details) + ";\n")
    from runtime_generation import emit_openapi_spec, emit_typescript_client
    write(stage, "reports/openapi.json", json.dumps(emit_openapi_spec(ir, queries, details), indent=2) + "\n")
    write(stage, project_root + "/src/generated/api-client.ts", emit_typescript_client(ir, queries, details))
    write(stage, project_root + "/src/main.tsx", (ROOT / "tools/BusinessForge.ModelGen/templates/frontend/QueryShell.tsx").read_text(encoding="utf-8"))

def generate(manifest, target, verify=False, previous=None, profile=PROFILE):
    from runtime_generation import compile_queries, compile_details, emit_query_endpoints, emit_program, compile_actions, emit_action_contracts, emit_action_registration, emit_validation_code, emit_workflow_code
    from generation_artifacts import reference_seeds, inventory, check_layout, carry_custom_source
    validate_target(target)
    if previous is not None and (target.resolve() == previous.resolve() or target.resolve().is_relative_to(previous.resolve())):
        raise ValueError("Output must be outside previous source")
    profile = Path(profile).resolve(strict=True)
    profile_snapshot = profile.read_text(encoding="utf-8")
    raw = json.loads(manifest.read_text(encoding="utf-8"))
    project_id = raw["project"]
    if not re.fullmatch(r"[a-z][a-z0-9_]*", project_id) or manifest.stem != project_id:
        raise ValueError("Manifest filename must equal a supported project identifier")
    target.parent.mkdir(parents=True, exist_ok=True)
    run("dotnet", "build", GEN, "--configuration", "Release")
    with tempfile.TemporaryDirectory(prefix=".bf-stage-", dir=target.parent) as temporary:
        temp = Path(temporary)
        inputs, stage, cs, ts = (temp / name for name in ("input", "app", "cs", "ts"))
        inputs.mkdir()
        stage.mkdir()
        shutil.copyfile(manifest, inputs / manifest.name)
        preview = json.loads(generator(inputs, "--validate-only", "true", "--plan-preview", profile))[0]
        plan = preview["plan"]
        execution_order = validate_generation_plan(plan)
        ir = json.loads(generator(inputs, "--validate-only", "true", "--ir-preview", "true"))[0]["ir"]
        ef = json.loads(generator(inputs, "--validate-only", "true", "--ef-preview", "true"))[0]["source"]
        inspection = json.loads(generator(inputs, "--validate-only", "true", "--inspection-preview", "true"))[0]
        seed_previews = json.loads(generator(inputs, "--validate-only", "true", "--seed-preview", ROOT / "business/fixtures"))
        if len(seed_previews) != 1 or seed_previews[0]["projectId"] != project_id:
            raise ValueError("Seed fixture preview project mismatch")
        seed_preview = seed_previews[0]
        seed_json = json.dumps(seed_preview, indent=2) + "\n"
        write(stage, "reports/business-inspection.json", json.dumps(inspection, indent=2) + "\n")
        write(stage, "reports/seed-fixtures.json", seed_json)
        validate_graph(plan["projects"], plan["projectReferences"])
        if plan["projectId"] != project_id or ir["projectId"] != project_id:
            raise ValueError("Plan project mismatch")
        write(stage, "generation-plan.json", json.dumps(preview, indent=2) + "\n")
        write(stage, "architecture-profile.json", profile_snapshot)
        write(stage, "toolchain.lock", TOOLCHAIN_SNAPSHOT)
        write(stage, "reports/execution-graph.json", json.dumps({
              "stepOrder": execution_order, "steps": plan["steps"]}, indent=2) + "\n")
        write(stage, "global.json", (ROOT / "global.json").read_text())
        solution = create_solution_file(stage)
        projects = {}
        for p in plan["projects"]:
            if p["projectKind"] not in ("Library", "Web"):
                continue
            project = safe_path(stage, p["relativeRoot"])
            template = "web" if p["projectKind"] == "Web" else "classlib"
            name = p["namespaceRoot"]
            run("dotnet", "new", template, "--name", name, "--framework", "net10.0",
                "--no-restore", "--output", project, cwd=stage)
            csproj = project / (name + ".csproj")
            projects[p["projectId"]] = csproj
            run("dotnet", "sln", solution, "add", csproj, cwd=stage)
            starter = project / "Class1.cs"
            if starter.is_file():
                starter.unlink()
        for ref in plan["projectReferences"]:
            run("dotnet", "add", projects[ref["fromProject"]], "reference", projects[ref["toProject"]], cwd=stage)
        add_package(projects["Infrastructure"], "Npgsql.EntityFrameworkCore.PostgreSQL", "10.0.3")
        write(stage, "src/App.Infrastructure/SeedFixtureApplier.g.cs",
              (ROOT / "tools/BusinessForge.ModelGen/templates/backend/SeedFixtureApplier.g.cs").read_text(encoding="utf-8"))
        write(stage, "src/App.Infrastructure/SeedFixtures/seed-fixtures.json", seed_json)
        add_embedded_resource(projects["Infrastructure"], "SeedFixtures/seed-fixtures.json",
                              "App.Infrastructure.SeedFixtures.seed-fixtures.json")
        generator(inputs, "--csharp", cs, "--typescript", ts)
        prefix = project_id[0].upper() + project_id[1:]
        for output in plan["outputs"]:
            path = output["relativePath"]
            if output["generatorId"] == "models":
                source = cs / (prefix + ".g.cs") if output["contentKind"] == "CSharp" else ts / (project_id + ".generated.ts")
                write(stage, path, source.read_text(encoding="utf-8"))
            elif (output["generatorId"] == "database" and
                  output["contentKind"] == "CSharp" and path.endswith("DbContext.g.cs")):
                write(stage, path, ef)
        actions, action_skipped = compile_actions(ir)
        validation = emit_validation_code(ir)
        workflows = emit_workflow_code(ir)
        if actions:
            write(stage, "src/App.Application/Features/Actions/BusinessActionContracts.g.cs",
                  emit_action_contracts(ir, actions))
            write(stage, "src/App.Web/BusinessActionHandlerRegistration.g.cs", emit_action_registration(actions))
        if validation["source"]:
            write(stage, "src/App.Application/Validation/BusinessValidation.g.cs", validation["source"])
        for workflow, source in zip(workflows["workflows"], workflows["sources"]):
            write(stage, "src/App.Domain/Workflows/" + workflow["className"] + ".g.cs", source)
        queries, skipped = compile_queries(ir)
        details, detail_skipped = compile_details(ir, queries)
        detail_ids = {d['featureId'] for d in details + detail_skipped}
        skipped = [f for f in skipped if f['featureId'] not in detail_ids] + detail_skipped
        if queries or details:
            add_package(projects["Web"], "Microsoft.AspNetCore.Authentication.JwtBearer", "10.0.0")
        web = projects["Web"].parent
        (web / "BusinessQueryEndpoints.g.cs").write_text(emit_query_endpoints(ir, queries, details), encoding="utf-8")
        (web / "Program.cs").write_text(emit_program(project_id, bool(queries or details), bool(actions)), encoding="utf-8")
        write(stage, "reports/runtime-capabilities.json", json.dumps({
              "queries": queries, "details": details, "unsupported": skipped,
              "customActions": actions, "unsupportedActions": action_skipped,
              "validation": {k: validation[k] for k in ("implementedRuleIds", "unresolvedRuleIds", "databaseConstraintRuleIds")},
              "workflows": workflows["workflows"], "unsupportedWorkflows": workflows["unsupported"],
              "scope": "dedicated-workspace-database", "mutationsEnabled": False,
              "releaseReady": not actions and not validation["unresolvedRuleIds"] and not workflows["unsupported"]}, indent=2) + "\n")
        front = next(p["relativeRoot"] for p in plan["projects"] if p["projectId"] == "Frontend")
        frontend(stage, ir, front, queries, details)
        write(stage, "reports/reference-seeds.json", json.dumps(reference_seeds(ir), indent=2) + "\n")
        architecture = check_layout(stage, projects, plan["projectReferences"])
        architecture.update({
            "planDigest": preview["digest"],
            "profileId": plan["profileId"],
            "profileVersion": plan["profileVersion"],
            "toolchainDigest": plan["toolchainDigest"]
        })
        write(stage, "reports/architecture-report.json", json.dumps(architecture, indent=2) + "\n")
        if architecture["status"] != "Passed":
            raise ValueError("Architecture conformance failed: " + str(architecture["diagnostics"]))
        write(stage, "README.md", "# Generated starter: " + project_id +
              "\n\nIndependent .NET/React source. Not a production application. Explicitly granted collection and detail query endpoints are emitted when supported. "
              "Mutations, migrations and business actions remain pending. Query deployments require a dedicated database, ConnectionStrings__Application, Auth__Authority (HTTPS), Auth__Audience and Auth__WorkspaceId. Use a trusted issuer with role, sub and workspace_id claims. Never share the database across workspaces. See reports/runtime-capabilities.json.\n")
        if previous is not None:
            carry_custom_source(previous, stage, project_id)
        if verify:
            run("dotnet", "build", solution, "--configuration", "Release", cwd=stage)
            run("npm", "ci", cwd=safe_path(stage, front))
            run("npm", "run", "build", cwd=safe_path(stage, front))
            write(stage, "reports/release-build.json", json.dumps({"configuration":"Release","backend":"passed","frontend":"passed","scope":"starter"}, indent=2) + "\n")
            shutil.rmtree(safe_path(stage, front) / "node_modules")
            shutil.rmtree(safe_path(stage, front) / "dist")
            for project in projects.values():
                for name in ("bin", "obj"):
                    path = project.parent / name
                    if path.is_dir():
                        shutil.rmtree(path)
        write(stage, ".gitignore", "bin/\nobj/\nnode_modules/\ndist/\n.env\n")
        write(stage, "reports/source-inventory.json", json.dumps(inventory(stage), indent=2) + "\n")
        for output in plan["outputs"]:
            if output["required"] and not safe_path(stage, output["relativePath"]).is_file():
                raise ValueError("Required planned output missing: " + output["relativePath"])
        # Claim an absent destination before publication; never replace pre-existing files.
        target.mkdir()
        try:
            os.replace(stage, target)
        except OSError:
            if target.is_dir() and not any(target.iterdir()):
                target.rmdir()
            raise
    return target

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--verify", action="store_true", help="Build the generated starter locally")
    parser.add_argument("--profile", type=Path, default=PROFILE, help="Exact versioned architecture profile snapshot")
    parser.add_argument("--previous-source", type=Path, help="Trusted previous starter; carry developer-owned C# Custom directories into fresh output")
    args = parser.parse_args()
    try:
        print(generate(args.manifest.resolve(), args.output.absolute(), args.verify, args.previous_source, args.profile))
    except subprocess.CalledProcessError as error:
        raise SystemExit(error.stdout + error.stderr) from error

if __name__ == "__main__":
    main()
