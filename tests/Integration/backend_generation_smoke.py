#!/usr/bin/env python3
"""Compile generated read endpoints and carry-forward custom source in a fresh revision."""
import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

def main():
    with tempfile.TemporaryDirectory(prefix="bf-backend-smoke-") as directory:
        root = Path(directory)
        manifest = json.loads((ROOT / "business/projects/crm.json").read_text())
        manifest["features"].append({
            "id": "CRM.LEADS.READ", "name": "ReadLead", "entityId": "Lead",
            "kind": "query", "implementation": "generated",
            "input": [{"id": "lead-id", "name": "leadId", "typeRef": "uuid", "required": True}],
            "output": {"id": "lead-result", "name": "Lead", "typeRef": "Lead", "required": True},
            "api": {"method": "GET", "path": "/api/leads/{leadId}", "operationId": "crm_leads_read"},
            "steps": ["authorize", "query"]
        })
        manifest["grants"].append({"roleId":"Viewer","featureId":"CRM.LEADS.READ",
                                   "action":"Read","scopeKind":"owner","scopeFieldId":"lead-owner-id"})
        source = root / "crm.json"
        source.write_text(json.dumps(manifest))
        initial = generate(source, root / "initial")
        assert (initial / "architecture-profile.json").read_bytes() == (
            ROOT / "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json"
        ).read_bytes()
        assert (initial / "toolchain.lock").read_text() == (
            ROOT / "business/architecture/toolchain.lock"
        ).read_text(encoding="utf-8").rstrip("\r\n")
        assert (initial / "global.json").read_bytes() == (ROOT / "global.json").read_bytes()
        custom = initial / "src/App.Application/Custom/LeadPolicy.cs"
        custom.parent.mkdir(parents=True)
        custom.write_bytes(b"namespace App.Application.Custom;\npublic static class LeadPolicy { public const int Version = 1; }\n")
        updated = generate(source, root / "updated", previous=initial)
        assert (updated / custom.relative_to(initial)).read_bytes() == custom.read_bytes()
        capabilities = json.loads((updated / "reports/runtime-capabilities.json").read_text())
        detail = next(item for item in capabilities["details"] if item["featureId"] == "CRM.LEADS.READ")
        assert detail["ownerRoles"] and not detail["workspaceRoles"]
        assert capabilities["mutationsEnabled"] is False
        assert capabilities["releaseReady"] is False
        assert (updated / "src/App.Application/Features/Actions/BusinessActionContracts.g.cs").is_file()
        assert (updated / "src/App.Web/BusinessActionHandlerRegistration.g.cs").is_file()
        openapi = json.loads((updated / "reports/openapi.json").read_text())
        assert openapi["openapi"] == "3.1.0"
        assert "/api/leads" in openapi["paths"]
        assert "/api/leads/{leadId}" in openapi["paths"]
        assert (updated / "frontend/src/generated/api-client.ts").is_file()
        assert (updated / "frontend/src/generated/details.ts").is_file()
        execution = json.loads((updated / "reports/execution-graph.json").read_text())
        self_plan = json.loads((updated / "generation-plan.json").read_text())["plan"]
        toolchain_lock = (updated / "toolchain.lock").read_bytes()
        assert hashlib.sha256(toolchain_lock).hexdigest() == self_plan["toolchainDigest"]
        self_ids = [step["id"] for step in self_plan["steps"]]
        assert execution["stepOrder"] == self_ids
        assert all(step["implemented"] for step in self_plan["steps"])
        architecture = json.loads((updated / "reports/architecture-report.json").read_text())
        # Generation without --verify checked layout but did not run Roslyn.
        assert architecture["structuralStatus"] == "Passed"
        assert architecture["status"] == "NotRun"
        assert architecture["semanticAnalysis"]["status"] == "NotRun"
        test_report = json.loads((updated / "reports/test-report.json").read_text())
        assert test_report["status"] == "NotRun" and test_report["executed"] is False
        generation_result = json.loads((updated / "reports/generation-result.json").read_text())
        assert generation_result["status"] == "GeneratedUnverified"
        assert generation_result["architectureConformance"] == generation_result["releaseBuild"] == "NotRun"
        assert generation_result["productionReady"] is False
        assert architecture["profileId"] == "modular-monolith-clean-ddd-vslice"
        assert len(architecture["planDigest"]) == 64
        assert len(architecture["toolchainDigest"]) == 64
        program = (updated / "src/App.Web/Program.cs").read_text()
        assert "AddBusinessActionHandlers()" in program
        assert (updated / "src/App.Application/Validation/BusinessValidation.g.cs").is_file()
        assert (updated / "src/App.Domain/Workflows/LeadLifecycle.g.cs").is_file()
        seed_applier = (updated / "src/App.Infrastructure/SeedFixtureApplier.g.cs").read_text()
        assert "public static class SeedFixtureApplier" in seed_applier
        assert "class CrmDbContext" not in seed_applier
        seeds = json.loads((updated / "reports/seed-fixtures.json").read_text())
        assert seeds["profiles"]["demo"]["rowCount"] == 0
        assert seeds["profiles"]["test"]["rowCount"] == 0
        assert (updated / "src/App.Infrastructure/Persistence/CrmDbContext.g.cs").is_file()
        subprocess.run(["dotnet", "build", "App.slnx", "--configuration", "Release"], cwd=updated, check=True)
        print(json.dumps({"status":"Passed","operationId":detail["operationId"],
                          "customSourcePreserved":True,"databaseApplied":False}, indent=2))

if __name__ == "__main__":
    try:
        main()
    except subprocess.CalledProcessError as error:
        print(error.stdout or "", file=sys.stderr)
        print(error.stderr or "", file=sys.stderr)
        raise
