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
from pathlib import Path
from execution_graph import ProcessRunner, validate_generation_plan
from starter_adapter_registry import StarterAdapters, execute_starter_plan, verify_starter_ownership
from starter_release_conformance import build_with_conformance
from frontend_generation import frontend, write_frontend_extension_bindings
from stateless_workflow_emitter import STATELESS_VERSION
from action_http_bindings import emit_action_web
from assign_lead_store_emitter import append_assign_lead_store
from workflow_postgres_store_emitter import append_workflow_stores
from generation_artifacts import (
    add_embedded_resource, add_package, carry_custom_source, check_layout,
    create_solution_file, inventory, planned_output, reference_seeds,
    safe_path, validate_graph, validate_target, write
)

ROOT = Path(__file__).resolve().parents[1]
GEN = ROOT / "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
SCHEMA = ROOT / "business/schema/project-manifest-v1.schema.json"
PROFILE = ROOT / "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json"
TOOLCHAIN_SNAPSHOT = (ROOT / "business/architecture/toolchain.lock").read_text(encoding="utf-8").strip()
SDK_CONFIG = ROOT / "global.json"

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

def generator(input_dir, *options):
    return run("dotnet", "run", "--no-build", "--configuration", "Release", "--project", GEN, "--",
               "--input", input_dir, "--schema", SCHEMA, *options)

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


def generate(manifest, target, verify=False, previous=None, profile=PROFILE, *,
             seed_fixture=None, normalized_cleanarchitecture=False, http_action_ids=(), step_receipts=None):
    from runtime_generation import (
        compile_queries, compile_details, emit_query_endpoints,
        compile_actions, emit_action_contracts,
        emit_validation_code, emit_workflow_code
    )

    sdk_config = SDK_CONFIG.read_text(encoding="utf-8")
    sdk_version = json.loads(sdk_config)["sdk"]["version"]
    if TOOLCHAIN_SNAPSHOT.split(";")[0] != f"dotnet-sdk:{sdk_version}":
        raise ValueError("global.json SDK does not match the generation toolchain")
    validate_target(target)
    if previous is not None and (target.resolve() == previous.resolve() or target.resolve().is_relative_to(previous.resolve())):
        raise ValueError("Output must be outside previous source")
    profile_snapshot = Path(profile).resolve(strict=True).read_text(encoding="utf-8")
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

        write(stage, "architecture-profile.json", profile_snapshot)
        preview = json.loads(generator(inputs, "--validate-only", "true", "--plan-preview", stage / "architecture-profile.json"))[0]
        plan = preview["plan"]
        execution_order = validate_generation_plan(plan)
        ir = json.loads(generator(inputs, "--validate-only", "true", "--ir-preview", "true"))[0]["ir"]
        async_flow = None
        if ir.get("businessFlows"):
            from standalone_async_flow import preview_standalone_flows, write_standalone_flows
            async_flow = preview_standalone_flows(generator, inputs, ir, plan)
        ef_args = ("--workflow-store", "true") if ir.get("workflows") else ()
        ef_preview = json.loads(generator(inputs, "--validate-only", "true", "--ef-preview", "true", *ef_args))[0]
        ef = append_assign_lead_store(append_workflow_stores(ef_preview), ir, ef_preview)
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
        write(stage, "toolchain.lock", TOOLCHAIN_SNAPSHOT)
        write(stage, "reports/execution-graph.json", json.dumps({
            "stepOrder": execution_order, "steps": plan["steps"]
        }, indent=2) + "\n")
        write(stage, "global.json", sdk_config)

        state = {}
        scaffold_evidence = None
        prepared_projects = {}
        if normalized_cleanarchitecture:
            from scaffold_core_projection import project_files, upstream_projects
            verify = True
            pin, upstream = upstream_projects()
            prepared_projects, receipt = project_files(plan, upstream)
            scaffold_evidence = {"origin": "normalized-cleanarchitecture", "template": pin, "projects": receipt}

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
                csproj = project / (name + ".csproj")
                if prepared_projects:
                    relative = csproj.relative_to(stage).as_posix()
                    write(stage, relative, prepared_projects[relative])
                else:
                    run("dotnet", "new", template, "--name", name, "--framework", "net10.0",
                        "--no-restore", "--output", project, *template_args, cwd=stage, workspace=stage)
                projects[project_plan["projectId"]] = csproj
                run("dotnet", "sln", solution, "add", csproj, cwd=stage, workspace=stage)
                starter = project / "Class1.cs"
                if starter.is_file():
                    starter.unlink()
            if not prepared_projects:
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
            if validation["requiresFluentValidation"]:
                from fluent_validation_emitter import FLUENTVALIDATION_VERSION
                add_package(projects["Application"], "FluentValidation", FLUENTVALIDATION_VERSION)
            if validation["source"]:
                write(stage, "src/App.Application/Validation/BusinessValidation.g.cs", validation["source"])
            if workflows["sources"]:
                add_package(projects["Domain"], "Stateless", STATELESS_VERSION)
            for workflow, source in zip(workflows["workflows"], workflows["sources"]):
                write(stage, "src/App.Domain/Workflows/" + workflow["className"] + ".g.cs", source)

            from crm_lead_crud_binding import SPECS as LEAD_CRUD_SPECS, bind as bind_lead_crud, emit as emit_lead_crud
            lead_crud = bind_lead_crud(ir, ef_preview.get("workflowStores") or [])
            if lead_crud:
                write(stage, "src/App.Web/CrmLeadCrudEndpoints.g.cs", emit_lead_crud(lead_crud))
            standard_ir = ({**ir, "features": [f for f in ir["features"] if f["id"] not in LEAD_CRUD_SPECS]}
                           if lead_crud else ir)
            queries, skipped = compile_queries(standard_ir)
            details, detail_skipped = compile_details(standard_ir, queries)
            from validated_creation import compile_creates
            creates = compile_creates(standard_ir, queries, details)
            from validated_update import compile_updates
            updates = compile_updates(standard_ir, queries, details, creates)
            from validated_deletion import compile_deletes
            deletes = compile_deletes(standard_ir, queries, details, creates, updates)
            detail_ids = {detail["featureId"] for detail in details + detail_skipped}
            supported_ids = detail_ids | {item["featureId"] for item in [*creates, *updates, *deletes]}
            skipped = [feature for feature in skipped if feature["featureId"] not in supported_ids] + detail_skipped
            mapping_source = ""
            if scaffold_evidence:
                from scaffold_mapster import MAPSTER_VERSION, emit_projection
                mapping_source = emit_projection(ir, queries, details)
                if mapping_source:
                    add_package(projects["Application"], "Mapster", MAPSTER_VERSION)
                    write(stage, "src/App.Application/Projections/NormalizedReadProjection.g.cs", mapping_source)
                    scaffold_evidence["readDtoMapper"] = {"name": "Mapster", "version": MAPSTER_VERSION}
            write(stage, "src/App.Web/BusinessQueryEndpoints.g.cs",
                  emit_query_endpoints(ir, queries, details, creates, updates, deletes,
                                       normalized_projections=bool(mapping_source), crm_lead_crud=bool(lead_crud)))
            action_routes = emit_action_web(stage, projects["Web"], ir, actions, http_action_ids,
                [*queries, *details, *creates, *updates, *deletes], LEAD_CRUD_SPECS.values() if lead_crud else (),
                has_queries=bool(queries or details), ef_source=ef)
            write(stage, "reports/runtime-capabilities.json", json.dumps({
                "queries": queries, "details": details, "unsupported": skipped,
                "customActions": actions, "unsupportedActions": action_skipped,
                **({"customActionHttpAdapters": {"bindings": action_routes, "mappedOnStartup": True}} if action_routes else {}),
                "validation": {key: validation[key] for key in (
                    "implementedRuleIds", "unresolvedRuleIds", "databaseConstraintRuleIds"
                )} | ({"storedActionValidators": validation["storedActionValidators"]}
                      if validation["storedActionValidators"] else {}),
                "workflows": workflows["workflows"], "unsupportedWorkflows": workflows["unsupported"],
                **({"workflowPersistence": {"mode": "postgres-xmin", "stores": ef_preview["workflowStores"],
                                                "automaticMigrations": False, "httpRoutesGenerated": False}}
                   if ef_preview.get("workflowStores") else {}),
                **({"creates": creates} if creates else {}),
                **({"updates": updates} if updates else {}),
                **({"deletes": deletes} if deletes else {}),
                **({"crmLeadCrud": {"featureIds": sorted(LEAD_CRUD_SPECS), "rowVersion": "xmin"}}
                   if lead_crud else {}),
                "scope": "dedicated-workspace-database", "mutationsEnabled": bool(creates or lead_crud or action_routes),
                "releaseReady": not actions and not validation["unresolvedRuleIds"] and not workflows["unsupported"] and async_flow is None
            }, indent=2) + "\n")
            state["queries"] = queries
            state["details"] = details
            state["creates"] = creates
            state["updates"] = updates
            state["deletes"] = deletes
            state["leadCrud"], state["actionRoutes"] = lead_crud, action_routes
            if async_flow is not None:
                write_standalone_flows(stage, async_flow)
            return {"queryCount": len(queries), "detailCount": len(details), "actionCount": len(actions)}

        def frontend_adapter(context):
            frontend_root = next(item["relativeRoot"] for item in plan["projects"] if item["projectId"] == "Frontend")
            frontend(stage, ir, frontend_root, state["queries"], state["details"], state["creates"], state["updates"], state["deletes"],
                     lead_crud_manifest=manifest.read_bytes() if state["leadCrud"] else None, action_routes=state["actionRoutes"])
            return {"frontendRoot": frontend_root}

        def inspection_adapter(context):
            write(stage, "reports/business-inspection.json", json.dumps(inspection, indent=2) + "\n")
            return {"projectId": project_id}

        def verify_adapter(context):
            carried = carry_custom_source(previous, stage, project_id) if previous is not None else ()
            state["carriedCustom"] = carried
            frontend_root = next(item["relativeRoot"] for item in plan["projects"] if item["projectId"] == "Frontend")
            write_frontend_extension_bindings(stage, frontend_root, verify)
            architecture = check_layout(stage, state["projects"], plan["projectReferences"])
            architecture.update({
                "planDigest": preview["digest"],
                "profileId": plan["profileId"],
                "profileVersion": plan["profileVersion"],
                "toolchainDigest": plan["toolchainDigest"]
            })
            if architecture["status"] != "Passed":
                raise ValueError("Architecture conformance failed: " + str(architecture["diagnostics"]))

            architecture.update(status="Passed" if verify else "NotRun", structuralStatus="Passed", semanticAnalysis={"status": "NotRun"})
            write(stage, "README.md", "# Generated starter: " + project_id +
                  "\n\nIndependent .NET/React source. Not a production application. Explicitly granted collection and detail query endpoints are emitted when supported. "
                  "Only explicitly generated routes are supported. Production migrations and remaining business actions are not enabled. Query deployments require a dedicated database, ConnectionStrings__Application, Auth__Authority (HTTPS), Auth__Audience and Auth__WorkspaceId. Use a trusted issuer with role, sub and workspace_id claims. Never share the database across workspaces. See reports/runtime-capabilities.json.\n")
            if verify:
                args = ["dotnet", "build", "App.slnx", "--configuration", "Release"]
                if scaffold_evidence:
                    from scaffold_release_checks import audit_licenses, audit_npm_licenses, smoke_health
                    run("dotnet", "restore", "App.slnx", "--use-lock-file", cwd=stage, workspace=stage)
                    run("dotnet", "restore", "App.slnx", "--locked-mode", cwd=stage, workspace=stage)
                    scaffold_evidence.update(lockedRestore="Passed", nugetPackagesAudited=len(audit_licenses(stage)))
                    args.append("--no-restore")
                architecture["semanticAnalysis"] = build_with_conformance(run, args, stage, temp, state["projects"])
                frontend_path = safe_path(stage, frontend_root)
                if scaffold_evidence:
                    run("npm", "ci", "--ignore-scripts", "--no-audit", "--no-fund", cwd=frontend_path, workspace=stage)
                    scaffold_evidence["npmPackagesAudited"] = audit_npm_licenses(frontend_path)
                    run("npm", "rebuild", "esbuild", cwd=frontend_path, workspace=stage)
                else:
                    run("npm", "ci", cwd=frontend_path, workspace=stage)
                run("npm", "run", "build", cwd=frontend_path, workspace=stage)
                if scaffold_evidence:
                    smoke_health(stage)
                    scaffold_evidence.update(backendRelease="Passed", frontendRelease="Passed", health="Passed")
                    architecture["scaffold"] = scaffold_evidence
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
            write(stage, "reports/architecture-report.json", json.dumps(architecture, indent=2) + "\n")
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
                "architectureConformance": architecture["status"] if verify else "NotRun",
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
            return {"architecture": architecture["status"], "releaseBuild": bool(verify)}

        receipts = execute_starter_plan(plan, stage, profile=json.loads(profile_snapshot), toolchain=TOOLCHAIN_SNAPSHOT,
            adapters=StarterAdapters(scaffold_adapter, models_adapter, database_adapter, backend_adapter,
                                     frontend_adapter, inspection_adapter, verify_adapter))

        verify_starter_ownership(plan, stage, state["carriedCustom"])

        # Claim an absent destination before publication; never replace pre-existing files.
        target.mkdir()
        try:
            os.replace(stage, target)
        except OSError:
            if target.is_dir() and not any(target.iterdir()):
                target.rmdir()
            raise
        # Expose receipts only after publication; embedding them would hash the inventory back into itself.
        if step_receipts is not None:
            step_receipts.extend(receipts)
    return target

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--verify", action="store_true", help="Build the generated starter locally")
    parser.add_argument("--profile", type=Path, default=PROFILE, help="Exact versioned architecture profile snapshot")
    parser.add_argument("--previous-source", type=Path, help="Trusted previous starter; carry developer-owned C# Custom directories into fresh output")
    parser.add_argument("--normalized-cleanarchitecture", action="store_true",
                        help="Use the pinned, dependency-normalized Clean Architecture core; requires verification")
    parser.add_argument("--seed-fixture", type=Path, help="Optional project fixture JSON for demo and test data")
    parser.add_argument("--enable-http-action", action="append", default=[], help="Opt in one prepared action feature ID")
    args = parser.parse_args()
    try:
        print(generate(args.manifest.resolve(), args.output.absolute(), args.verify, args.previous_source, args.profile,
                       seed_fixture=args.seed_fixture, normalized_cleanarchitecture=args.normalized_cleanarchitecture,
                       http_action_ids=args.enable_http_action))
    except subprocess.CalledProcessError as error:
        raise SystemExit(error.stdout + error.stderr) from error

if __name__ == "__main__":
    main()
