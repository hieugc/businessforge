#!/usr/bin/env python3
"""Run the generated assignment API against an isolated schema and the real ControlApi membership endpoint."""
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App"/>
    <PackageReference Include="Microsoft.AspNetCore.TestHost" Version="10.0.0"/>
    <PackageReference Include="SSH.NET" Version="2026.0.1"/>
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.10.0"/>
    <ProjectReference Include="../app/src/App.Web/App.Web.csproj"/>
    <ProjectReference Include="../app/src/App.Domain/App.Domain.csproj" Aliases="StarterDomain"/>
    <ProjectReference Include="../app/src/App.Infrastructure/App.Infrastructure.csproj" Aliases="StarterData"/>
    <ProjectReference Include="@@CONTROL@@"/>
  </ItemGroup>
</Project>
"""


def main():
    with tempfile.TemporaryDirectory(prefix="bf-crm-assignment-") as directory:
        root = Path(directory).resolve()
        generate(ROOT / "business/projects/crm.json", root / "app", http_action_ids=["CRM.LEADS.ASSIGN"])
        spec = json.loads((root / "app/reports/openapi.json").read_text())
        assert spec["paths"]["/api/leads/{leadId}/assign"]["post"]["operationId"] == "crm_leads_assign"
        assert "ETag" in spec["paths"]["/api/leads/{leadId}/assignment-version"]["get"]["responses"]["204"]["headers"]
        probe = root / "probe"
        probe.mkdir()
        project = ROOT / "src/BusinessForge.ControlApi/BusinessForge.ControlApi.csproj"
        (probe / "Probe.csproj").write_text(PROJECT.replace("@@CONTROL@@", str(project)))
        shutil.copy(ROOT / "tests/Integration/fixtures/CrmWorkspaceAssignmentProbe.cs", probe / "Program.cs")
        shutil.copy(ROOT / "src/BusinessForge.Infrastructure/Persistence/Outbox/Migrations/001_execution_outbox.sql",
                    probe / "outbox.sql")
        subprocess.run(["dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj"],
                       cwd=probe, check=True, timeout=240)
        startup_env = dict(os.environ, Auth__Authority="https://fixture.invalid", Auth__Audience="crm",
                           Auth__WorkspaceId="00000000-0000-0000-0000-000000000001",
                           Auth__ControlApiBaseUrl="https://fixture.invalid/",
                           ConnectionStrings__Application="Host=127.0.0.1;Database=not_used")
        startup = subprocess.run(["dotnet", "run", "--no-build", "--configuration", "Release",
                                  "--project", "src/App.Web", "--", "--verify-actions"],
                                 cwd=root / "app", env=startup_env, capture_output=True, text=True, timeout=45)
        assert startup.returncode == 0 and "Verified configured business actions." in startup.stdout, startup
        print("PASS: opt-in production-shaped Program maps workspace assignment without opening a port.")


if __name__ == "__main__":
    main()
