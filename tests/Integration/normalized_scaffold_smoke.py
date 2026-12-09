#!/usr/bin/env python3
"""Verify opt-in normalized official scaffolding, locked restore, health and no overwrite."""
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "scripts/generate_application.py"
MODE = "--normalized-cleanarchitecture"
EXPECTED_ROLES = {"Domain", "Application", "Infrastructure", "Web"}


def command(target):
    return [sys.executable, str(SCRIPT), str(ROOT / "business/projects/crm.json"),
            "--output", str(target), MODE]


def verify_read_projection(parent, env):
    probe = parent / "mapper"
    probe.mkdir()
    (probe / "Probe.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType>
        <ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
      <ItemGroup><ProjectReference Include="../first/src/App.Application/App.Application.csproj" /></ItemGroup>
    </Project>""")
    (probe / "Program.cs").write_text("""using App.Application.Projections;
using BusinessForge.Generated.Models;
var lead = new CrmLead { Id = Guid.NewGuid(), Name = "Typed read", Amount = 12m, OwnerId = null };
var dto = CrmLeadReadProjection.Project(new[] { lead }.AsQueryable()).Single();
if (dto.Id != lead.Id || dto.Name != lead.Name || dto.Amount != lead.Amount || dto.OwnerId != null ||
    typeof(CrmLeadReadDto).GetProperty(nameof(CrmLead.Contacts)) is not null)
    throw new InvalidOperationException("Read projection did not preserve the allow-listed fields");
""")
    subprocess.run(["dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj"],
                   cwd=probe, env=env, check=True, timeout=110)


def main():
    env = dict(os.environ, MSBUILDDISABLENODEREUSE="1")
    with tempfile.TemporaryDirectory(prefix="bf-normalized-scaffold-") as directory:
        temp = Path(directory).resolve()
        first, second = (temp / item for item in ("first", "second"))
        for output in (first, second):
            subprocess.run(command(output), env=env, check=True, timeout=180)
        graph = json.loads((first / "reports/architecture-report.json").read_text())
        receipt = graph["scaffold"]
        assert graph["status"] == "Passed"
        assert receipt["origin"] == "normalized-cleanarchitecture"
        assert receipt["template"]["version"] == "10.8.0"
        assert {p["role"] for p in receipt["projects"]} == EXPECTED_ROLES
        for gate in ("lockedRestore", "backendRelease", "frontendRelease", "health"):
            assert receipt[gate] == "Passed", receipt
        assert receipt["nugetPackagesAudited"] and receipt["npmPackagesAudited"]
        assert receipt["readDtoMapper"] == {"name": "Mapster", "version": "10.0.14"}
        verify_read_projection(temp, env)
        for project in receipt["projects"]:
            path = Path(project["path"])
            original = (first / path).read_bytes()
            assert original == (second / path).read_bytes()
            assert b"AutoMapper" not in original and b"MediatR" not in original
            assert (first / path.parent / "packages.lock.json").is_file()
        sentinel = first / "Custom.cs"
        sentinel.write_bytes(b"// Preserve the developer-owned file")
        rejected = subprocess.run(command(first), env=env, capture_output=True, text=True, timeout=15)
        assert rejected.returncode != 0 and "Refusing to overwrite" in rejected.stderr, rejected.stderr
        assert sentinel.read_bytes() == b"// Preserve the developer-owned file"
        print(json.dumps(receipt, indent=2))


if __name__ == "__main__":
    main()
