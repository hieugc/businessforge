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
from execution_graph import AdapterRegistry, GenerationOrchestrator, ProcessRunner, validate_generation_plan

ROOT = Path(__file__).resolve().parents[1]
GEN = ROOT / "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"
PROFILE = ROOT / "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json"
TOOLCHAIN_SNAPSHOT = "dotnet-sdk:10.0.100;sdk-starter:1.1.0;njsonschema:11.6.1;npgsql-ef:10.0.3;jwt-bearer:10.0.0;node-major:22"

PROCESS_RUNNER = ProcessRunner()

def run(*args, cwd=ROOT, workspace=None):
    if not args:
        raise ValueError("A process command is required")
    command = Path(str(args[0])).name
    arguments = [str(value) for value in args[1:]]
    result = PROCESS_RUNNER.run(
        command, arguments, cwd=cwd, workspace=workspace or cwd, timeout=600
    )
    if result["exitCode"] != 0:
        raise subprocess.CalledProcessError(
            result["exitCode"], [command, *arguments],
            output=result["stdout"], stderr=result["stderr"]
        )
    return result["stdout"]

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

def planned_output(plan, generator_id, path_suffix):
    """Resolve one required output owned by a generator step from the compiled plan."""
    if not isinstance(path_suffix, str) or not path_suffix or "\\" in path_suffix:
        raise ValueError("Invalid planned output suffix")
    suffix = PurePosixPath(path_suffix)
    if suffix.is_absolute() or ".." in suffix.parts:
        raise ValueError("Invalid planned output suffix")
    matches = []
    for output in plan.get("outputs", []):
        if output.get("generatorId") != generator_id or output.get("required") is not True:
            continue
        relative = output.get("relativePath")
        if not isinstance(relative, str) or "\\" in relative:
            raise ValueError("Invalid planned output path")
        parts = PurePosixPath(relative)
        if parts.is_absolute() or not parts.parts or ".." in parts.parts:
            raise ValueError("Unsafe planned output path")
        if len(parts.parts) >= len(suffix.parts) and parts.parts[-len(suffix.parts):] == suffix.parts:
            matches.append(relative)
    if not matches:
        raise ValueError("Missing planned output: " + generator_id + "/" + path_suffix)
    if len(matches) != 1:
        raise ValueError("Ambiguous planned output: " + generator_id + "/" + path_suffix)
    return matches[0]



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

def frontend(stage, ir, project_root, queries, details=(), creates=(), updates=()):
    folder = safe_path(stage, project_root)
    folder.mkdir(parents=True, exist_ok=True)
    # Reuse pinned, reviewed versions and lockfile; no network resolution until explicit verify.
    package = json.loads((ROOT / "src/BusinessForge.Studio/package.json").read_text())
    lock = json.loads((ROOT / "src/BusinessForge.Studio/package-lock.json").read_text())
    package["name"] = "generated-" + ir["projectId"]
    lock["name"] = package["name"]
    lock["packages"][""]["name"] = package["name"]
    write(stage, project_root + "/package.json", json.dumps(package, indent=2) + "\n")
    write(stage, project_root + "/package-lock.json", json.dumps(lock, indent=2) + "\n")
    shutil.copyfile(ROOT / "src/BusinessForge.Studio/tsconfig.json", folder / "tsconfig.json")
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
    from validated_creation import add_create_openapi
    from validated_update import add_update_openapi
    spec = add_update_openapi(add_create_openapi(emit_openapi_spec(ir, queries, details), ir, creates), ir, updates)
    write(stage, "reports/openapi.json", json.dumps(spec, indent=2) + "\n")
    write(stage, project_root + "/src/generated/api-client.ts", emit_typescript_client(ir, queries, details, creates, updates))
    templates = ROOT / "src/BusinessForge.ModelGen/templates/frontend"
    for template in ("extensionRegistry.tsx", "extension-contracts.ts"):
        write(stage, project_root + "/src/" + template, (templates / template).read_text(encoding="utf-8"))
    slots = {q["featureId"] + ".list": "list" for q in queries}
    slots.update({d["featureId"] + ".detail": "detail" for d in details})
    if len(slots) != len(queries) + len(details):
        raise ValueError("Duplicate generated frontend extension slots")
    write(stage, project_root + "/src/generated/extension-slots.ts",
          "export const extensionSlotKinds = " + json.dumps(slots, sort_keys=True, ensure_ascii=True) + " as const;\n")
    shell = (templates / "QueryShell.tsx").read_text(encoding="utf-8")
    if creates:
        write(stage, project_root + "/src/generated/creates.ts", "export const creates = " +
              json.dumps(creates, ensure_ascii=True) + " as const;\n")
        write(stage, project_root + "/src/CreateForm.tsx", (templates / "CreateForm.tsx").read_text(encoding="utf-8"))
        anchor = "type Page ="
        shell = shell.replace(anchor, "import { CreateForm } from './CreateForm';\n\n" + anchor, 1)
        shell = shell.replace("  const [page,setPage] = useState(1);", "  const [page,setPage] = useState(1);\n  const [reload, setReload] = useState(0);", 1)
        shell = shell.replace("},[token,query,page,id]);", "},[token,query,page,id,reload]);", 1)
        shell = shell.replace("      {busy &&", "      {token && query && id === undefined && data?.canCreate && <CreateForm key={query.featureId} route={query.path} token={token} onCreated={()=>setReload(n=>n+1)} />}\n      {busy &&", 1)
        shell = shell.replace("Read-only business query starter. Mutations are not enabled.", "Business starter with explicitly granted creation.", 1)
    write(stage, project_root + "/src/main.tsx", shell)

def write_frontend_extension_bindings(stage, frontend_root, verify):
    # Inspect the staged, ownership-checked copy, never execute or rewrite the
    # previous project's custom source. A single canonical file owns bindings.
    directory = safe_path(stage, frontend_root + "/src/Custom")
    allowed = {"extensions.ts", "extensions.tsx"}
    matches = sorted(p.name for p in directory.iterdir() if p.name.casefold() in allowed) if directory.is_dir() else []
    if len(matches) > 1 or any(name not in allowed for name in matches):
        raise ValueError("Custom UI extension entrypoint must be exactly extensions.ts or extensions.tsx")
    if matches and not verify:
        raise ValueError("Custom UI extension bindings require generation with --verify")
    if matches:
        source = (
            "import { extensions } from '../Custom/extensions';\n"
            "import { defineExtensions } from '../extension-contracts';\n"
            "export const extensionBindings = defineExtensions(extensions);\n"
        )
    else:
        source = (
            "import type { ExtensionRegistry } from '../extension-contracts';\n"
            "export const extensionBindings: ExtensionRegistry = {};\n"
        )
    write(stage, frontend_root + "/src/generated/extension-bindings.ts", source)


def stage_seed_fixture(manifest, directory, seed_fixture=None):
    if seed_fixture is None and manifest.resolve().parent in (ROOT / "business/projects", ROOT / "business/internal"):
        bundled_fixture = ROOT / "business/fixtures" / manifest.name
        if bundled_fixture.exists() or bundled_fixture.is_symlink():
            seed_fixture = bundled_fixture

    if seed_fixture is not None and (seed_fixture.is_symlink() or not seed_fixture.is_file()):
        raise FileNotFoundError("Seed fixture must be a regular file: " + str(seed_fixture))

    directory.mkdir()
    target = directory / manifest.name
    if seed_fixture is None:
        # ModelGen still derives reference seeds from lookup contracts in the manifest.
        target.write_text(json.dumps({"schemaVersion": "1.0", "project": manifest.stem, "fixtures": []}),
                          encoding="utf-8")
    else:
        shutil.copyfile(seed_fixture, target)


def generate(manifest, target, verify=False, previous=None, profile=PROFILE, *, seed_fixture=None):
    from runtime_generation import (
        compile_queries, compile_details, emit_query_endpoints, emit_program,
        compile_actions, emit_action_contracts, emit_action_registration,
        emit_validation_code, emit_workflow_code
    )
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
        fixtures = temp / "fixtures"
        stage_seed_fixture(manifest, fixtures, seed_fixture=seed_fixture)

        preview = json.loads(generator(inputs, "--validate-only", "true", "--plan-preview", profile))[0]
        plan = preview["plan"]
        execution_order = validate_generation_plan(plan)
        ir = json.loads(generator(inputs, "--validate-only", "true", "--ir-preview", "true"))[0]["ir"]
        if ir.get("businessFlows"):
            raise ValueError("Executable Business Flow emission is not supported; use ModelGen Flow simulation for preview.")
        ef = json.loads(generator(inputs, "--validate-only", "true", "--ef-preview", "true"))[0]["source"]
        inspection = json.loads(generator(inputs, "--validate-only", "true", "--inspection-preview", "true"))[0]
        seed_previews = json.loads(generator(inputs, "--validate-only", "true", "--seed-preview", fixtures))
        if len(seed_previews) != 1 or seed_previews[0]["projectId"] != project_id:
            raise ValueError("Seed fixture preview project mismatch")
        seed_preview = seed_previews[0]
        seed_json = json.dumps(seed_preview, indent=2) + "\n"
        validate_graph(plan["projects"], plan["projectReferences"])
        if plan["projectId"] != project_id or ir["projectId"] != project_id:
            raise ValueError("Plan project mismatch")

        # Bootstrap inputs are immutable for this staging run and exist before adapters start.
        write(stage, "generation-plan.json", json.dumps(preview, indent=2) + "\n")
        write(stage, "architecture-profile.json", profile_snapshot)
        write(stage, "toolchain.lock", TOOLCHAIN_SNAPSHOT)
        write(stage, "reports/execution-graph.json", json.dumps({
            "stepOrder": execution_order, "steps": plan["steps"]
        }, indent=2) + "\n")
        write(stage, "global.json", (ROOT / "global.json").read_text(encoding="utf-8"))

        state = {}

        def scaffold_adapter(context):
            solution = create_solution_file(stage)
            projects = {}
            for project_plan in plan["projects"]:
                if project_plan["projectKind"] not in ("Library", "Web"):
                    continue
                project = safe_path(stage, project_plan["relativeRoot"])
                template = "web" if project_plan["projectKind"] == "Web" else "classlib"
                name = project_plan["namespaceRoot"]
                # The SDK Web template otherwise writes randomly selected local ports.
                template_args = ["--exclude-launch-settings"] if template == "web" else []
                run("dotnet", "new", template, "--name", name, "--framework", "net10.0",
                    "--no-restore", "--output", project, *template_args, cwd=stage, workspace=stage)
                csproj = project / (name + ".csproj")
                projects[project_plan["projectId"]] = csproj
                run("dotnet", "sln", solution, "add", csproj, cwd=stage, workspace=stage)
                starter = project / "Class1.cs"
                if starter.is_file():
                    starter.unlink()
            for reference in plan["projectReferences"]:
                run("dotnet", "add", projects[reference["fromProject"]], "reference",
                    projects[reference["toProject"]], cwd=stage, workspace=stage)
            state["projects"] = projects
            return {"solution": "App.slnx", "projects": sorted(projects)}

        def models_adapter(context):
            generator(inputs, "--csharp", cs, "--typescript", ts)
            prefix = project_id[0].upper() + project_id[1:]
            for output in plan["outputs"]:
                if output["generatorId"] != "models":
                    continue
                path = output["relativePath"]
                source = cs / (prefix + ".g.cs") if output["contentKind"] == "CSharp" else ts / (project_id + ".generated.ts")
                write(stage, path, source.read_text(encoding="utf-8"))
            return {"projectId": project_id, "outputs": list(context["declaredOutputs"])}

        def database_adapter(context):
            projects = state["projects"]
            prefix = project_id[0].upper() + project_id[1:]
            output_paths = {
                "db_context": planned_output(plan, "database", prefix + "DbContext.g.cs"),
                "seed_applier": planned_output(plan, "database", "SeedFixtureApplier.g.cs"),
                "seed_resource": planned_output(plan, "database", "SeedFixtures/seed-fixtures.json"),
                "seed_report": planned_output(plan, "database", "reports/seed-fixtures.json"),
                "reference_report": planned_output(plan, "database", "reports/reference-seeds.json"),
            }
            declared = set(context["declaredOutputs"])
            if any(path not in declared for path in output_paths.values()):
                raise ValueError("Database adapter attempted to write an undeclared plan output")

            infrastructure_root = projects["Infrastructure"].parent
            db_context_file = safe_path(stage, output_paths["db_context"])
            seed_applier_file = safe_path(stage, output_paths["seed_applier"])
            seed_resource_file = safe_path(stage, output_paths["seed_resource"])
            if any(not path.is_relative_to(infrastructure_root)
                   for path in (db_context_file, seed_applier_file, seed_resource_file)):
                raise ValueError("Database source and embedded resource outputs must belong to Infrastructure")

            toolchain = dict(item.split(":", 1) for item in TOOLCHAIN_SNAPSHOT.split(";"))
            provider_version = toolchain.get("npgsql-ef")
            if not provider_version:
                raise ValueError("Pinned Npgsql provider version is missing from toolchain snapshot")
            add_package(projects["Infrastructure"], "Npgsql.EntityFrameworkCore.PostgreSQL", provider_version)

            seed_template = (ROOT / "src/BusinessForge.ModelGen/templates/backend/SeedFixtureApplier.g.cs").read_text(encoding="utf-8")
            write(stage, output_paths["seed_applier"], seed_template)
            write(stage, output_paths["seed_resource"], seed_json)
            resource_include = seed_resource_file.relative_to(infrastructure_root).as_posix()
            infrastructure_plan = next(
                item for item in plan["projects"] if item["projectId"] == "Infrastructure"
            )
            logical_name = infrastructure_plan["namespaceRoot"] + "." + resource_include.replace("/", ".")
            add_embedded_resource(projects["Infrastructure"], resource_include, logical_name)

            write(stage, output_paths["seed_report"], seed_json)
            write(stage, output_paths["reference_report"],
                  json.dumps(reference_seeds(ir), indent=2) + "\n")
            write(stage, output_paths["db_context"], ef)
            return {
                "projectId": project_id,
                "fixtureProfile": seed_preview.get("profile", "demo"),
                "outputs": list(output_paths.values()),
            }

        def backend_adapter(context):
            projects = state["projects"]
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
            from validated_creation import compile_creates
            creates = compile_creates(ir, queries, details)
            from validated_update import compile_updates
            updates = compile_updates(ir, queries, details, creates)
            detail_ids = {detail["featureId"] for detail in details + detail_skipped}
            supported_ids = detail_ids | {item["featureId"] for item in [*creates, *updates]}
            skipped = [feature for feature in skipped if feature["featureId"] not in supported_ids] + detail_skipped
            if queries or details:
                add_package(projects["Web"], "Microsoft.AspNetCore.Authentication.JwtBearer", "10.0.0")
            write(stage, "src/App.Web/BusinessQueryEndpoints.g.cs",
                  emit_query_endpoints(ir, queries, details, creates, updates))
            write(stage, "src/App.Web/Program.cs",
                  emit_program(project_id, bool(queries or details), bool(actions)))
            write(stage, "reports/runtime-capabilities.json", json.dumps({
                "queries": queries, "details": details, "unsupported": skipped,
                "customActions": actions, "unsupportedActions": action_skipped,
                "validation": {key: validation[key] for key in (
                    "implementedRuleIds", "unresolvedRuleIds", "databaseConstraintRuleIds"
                )},
                "workflows": workflows["workflows"], "unsupportedWorkflows": workflows["unsupported"],
                **({"creates": creates} if creates else {}),
                **({"updates": updates} if updates else {}),
                "scope": "dedicated-workspace-database", "mutationsEnabled": bool(creates),
                "releaseReady": not actions and not validation["unresolvedRuleIds"] and not workflows["unsupported"]
            }, indent=2) + "\n")
            state["queries"] = queries
            state["details"] = details
            state["creates"] = creates
            state["updates"] = updates
            return {"queryCount": len(queries), "detailCount": len(details), "actionCount": len(actions)}

        def frontend_adapter(context):
            frontend_root = next(item["relativeRoot"] for item in plan["projects"] if item["projectId"] == "Frontend")
            frontend(stage, ir, frontend_root, state["queries"], state["details"], state["creates"], state["updates"])
            return {"frontendRoot": frontend_root}

        def inspection_adapter(context):
            write(stage, "reports/business-inspection.json", json.dumps(inspection, indent=2) + "\n")
            return {"projectId": project_id}

        def verify_adapter(context):
            if previous is not None:
                carry_custom_source(previous, stage, project_id)
            frontend_root = next(item["relativeRoot"] for item in plan["projects"] if item["projectId"] == "Frontend")
            write_frontend_extension_bindings(stage, frontend_root, verify)
            architecture = check_layout(stage, state["projects"], plan["projectReferences"])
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
                  "Only explicitly generated routes are supported. Production migrations and remaining business actions are not enabled. Query deployments require a dedicated database, ConnectionStrings__Application, Auth__Authority (HTTPS), Auth__Audience and Auth__WorkspaceId. Use a trusted issuer with role, sub and workspace_id claims. Never share the database across workspaces. See reports/runtime-capabilities.json.\n")
            if verify:
                run("dotnet", "build", "App.slnx", "--configuration", "Release", cwd=stage, workspace=stage)
                frontend_path = safe_path(stage, frontend_root)
                run("npm", "ci", cwd=frontend_path, workspace=stage)
                run("npm", "run", "build", cwd=frontend_path, workspace=stage)
                write(stage, "reports/release-build.json", json.dumps({
                    "configuration": "Release", "backend": "passed", "frontend": "passed", "scope": "starter"
                }, indent=2) + "\n")
                shutil.rmtree(frontend_path / "node_modules")
                shutil.rmtree(frontend_path / "dist")
                for project in state["projects"].values():
                    for name in ("bin", "obj"):
                        path = project.parent / name
                        if path.is_dir():
                            shutil.rmtree(path)
            # No generated test project exists yet; report this gap explicitly instead of claiming tests passed.
            write(stage, "reports/test-report.json", json.dumps({
                "status": "NotRun",
                "reason": "Generated test project and executable test adapter are not implemented.",
                "executed": False,
                "passed": 0,
                "failed": 0
            }, indent=2) + "\n")
            write(stage, "reports/generation-result.json", json.dumps({
                "status": "StarterVerified" if verify else "GeneratedUnverified",
                "releaseBuild": "Passed" if verify else "NotRun",
                "architectureConformance": architecture["status"],
                "tests": "NotRun",
                "productionReady": False,
                "projectId": project_id,
                "planDigest": preview["digest"],
                "profileId": plan["profileId"],
                "profileVersion": plan["profileVersion"],
                "toolchainDigest": plan["toolchainDigest"]
            }, indent=2) + "\n")
            write(stage, ".gitignore", "bin/\nobj/\nnode_modules/\ndist/\n.env\n")
            write(stage, "reports/source-inventory.json", json.dumps(inventory(stage), indent=2) + "\n")
            missing = [
                output["relativePath"] for output in plan["outputs"]
                if output["required"] and not safe_path(stage, output["relativePath"]).is_file()
            ]
            if missing:
                raise ValueError("Required planned output missing: " + ", ".join(missing))
            return {"architecture": architecture["status"], "releaseBuild": bool(verify)}

        registry = AdapterRegistry()
        registry.register("dotnet-sdk-template", "10.0.100", scaffold_adapter)
        registry.register("modelgen", "1.0.0", models_adapter)
        registry.register("ef-model-emitter", "1.0.0", database_adapter)
        registry.register("minimal-api", "1.0.0", backend_adapter)
        registry.register("react", "1.0.0", frontend_adapter)
        registry.register("business-inspection-emitter", "1.0.0", inspection_adapter)
        registry.register("release-verifier", "1.0.0", verify_adapter)

        GenerationOrchestrator(registry).execute(plan, stage)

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
    parser.add_argument("--seed-fixture", type=Path, help="Optional project fixture JSON for demo and test data")
    args = parser.parse_args()
    try:
        print(generate(args.manifest.resolve(), args.output.absolute(), args.verify, args.previous_source, args.profile,
                       seed_fixture=args.seed_fixture))
    except subprocess.CalledProcessError as error:
        raise SystemExit(error.stdout + error.stderr) from error

if __name__ == "__main__":
    main()
