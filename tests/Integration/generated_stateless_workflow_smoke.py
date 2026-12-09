#!/usr/bin/env python3
"""Run the canonical CRM Workflow in the freshly generated .NET Domain."""
import json
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="../app/src/App.Domain/App.Domain.csproj" /></ItemGroup>
</Project>
"""

PROBE = """using App.Domain.Workflows;
using BusinessForge.Generated.Models;

var qualified = LeadLifecycle.TryFire(CrmLeadStatus.New, "CRM.LEADS.QUALIFY");
var terminal = LeadLifecycle.TryFire(CrmLeadStatus.Converted, "CRM.LEADS.QUALIFY");
var invalid = LeadLifecycle.TryFire(CrmLeadStatus.New, "unknown");
var graph = LeadLifecycle.ExportDot();
if (!qualified.Allowed || qualified.NextState != CrmLeadStatus.Qualified || qualified.ErrorCode != null ||
    terminal.Allowed || terminal.NextState != CrmLeadStatus.Converted || terminal.ErrorCode != "LEAD_TERMINAL" ||
    invalid.Allowed || invalid.NextState != CrmLeadStatus.New || invalid.ErrorCode != "WORKFLOW_TRANSITION_INVALID" ||
    !graph.Contains("digraph") || !graph.Contains("CRM.LEADS.QUALIFY") || !graph.Contains("Qualified"))
    throw new InvalidOperationException("Generated CRM workflow or DOT disagrees with the manifest.");
Parallel.For(0, 32, _ =>
{
    if (LeadLifecycle.TryFire(CrmLeadStatus.New, "CRM.LEADS.QUALIFY").NextState != CrmLeadStatus.Qualified)
        throw new InvalidOperationException("Independent workflow preview leaked state.");
});
Console.WriteLine("PASS: generated Stateless CRM transition, terminal error, and DOT graph.");
"""


def main():
    with tempfile.TemporaryDirectory(prefix="bf-stateless-workflow-") as directory:
        path = Path(directory).resolve()
        app = generate(ROOT / "business/projects/crm.json", path / "app")
        check = path / "probe"
        check.mkdir()
        (check / "Probe.csproj").write_text(PROJECT, encoding="utf-8")
        (check / "Program.cs").write_text(PROBE, encoding="utf-8")
        subprocess.run(["dotnet", "run", "--project", str(check / "Probe.csproj"), "-c", "Release"],
                       cwd=path, timeout=170, check=True)
        domain = app / "src/App.Domain"
        assets = json.loads((domain / "obj/project.assets.json").read_text(encoding="utf-8"))
        assert "Stateless/5.21.0" in assets["libraries"]
        target = next(iter(assets["targets"].values()))
        assert not target["Stateless/5.21.0"].get("dependencies")


if __name__ == "__main__":
    main()
