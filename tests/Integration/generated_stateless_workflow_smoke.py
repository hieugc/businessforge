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


GUARDED_PROBE = """using App.Domain.Workflows;
using BusinessForge.Generated.Models;

const string trigger = "CRM.LEADS.QUALIFY";
const string first = "CRM.LEADS.ASSIGN";
const string second = "CRM.LEADS.LIST";
var allow = new Guard(true);
var deny = new Guard(false);
var ok = new Guard(true);
var incomplete = new Dictionary<string, ILeadLifecycleGuard> { [first] = allow };
var blocked = await LeadLifecycle.TryFireAsync(CrmLeadStatus.New, trigger, incomplete);
if (blocked.Allowed || blocked.NextState != CrmLeadStatus.New || blocked.ErrorCode != "WORKFLOW_GUARD_NOT_REGISTERED" || allow.Calls != 0)
    throw new InvalidOperationException("An incomplete registry invoked a guard.");
var registered = new Dictionary<string, ILeadLifecycleGuard> { [first] = allow, [second] = deny };
var rejected = await LeadLifecycle.TryFireAsync(CrmLeadStatus.New, trigger, registered);
if (rejected.Allowed || rejected.ErrorCode != "LEAD_GUARD_FAILED" || rejected.NextState != CrmLeadStatus.New ||
    allow.Calls != 1 || deny.Calls != 1)
    throw new InvalidOperationException("Guard rejection did not preserve the declared failure and state.");
registered[second] = ok;
var accepted = await LeadLifecycle.TryFireAsync(CrmLeadStatus.New, trigger, registered);
if (!accepted.Allowed || accepted.NextState != CrmLeadStatus.Qualified || allow.Calls != 2 || ok.Calls != 1)
    throw new InvalidOperationException("Stateless evaluated a registered async guard more than once.");
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try
{
    await LeadLifecycle.TryFireAsync(CrmLeadStatus.New, trigger, registered, cancellation.Token);
    throw new InvalidOperationException("Expected cancellation.");
}
catch (OperationCanceledException) { }
if (allow.Calls != 2 || ok.Calls != 1 ||
    LeadLifecycle.TryFire(CrmLeadStatus.New, trigger).ErrorCode != "WORKFLOW_GUARD_REQUIRED" ||
    !LeadLifecycle.ExportDot().Contains(first))
    throw new InvalidOperationException("Cancellation, synchronous safety, or guard graph export failed.");
Console.WriteLine("PASS: generated workflow guard registry, fail-closed behavior, and once-only async checks.");

sealed class Guard(bool allowed) : ILeadLifecycleGuard
{
    public int Calls { get; private set; }
    public async ValueTask<bool> AllowsAsync(CrmLeadStatus state, string triggerId, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (state != CrmLeadStatus.New || triggerId != "CRM.LEADS.QUALIFY")
            throw new InvalidOperationException("Unexpected guard input.");
        Calls++;
        await Task.Yield();
        return allowed;
    }
}
"""


def run_probe(path, manifest, source):
    path.mkdir()
    app = generate(manifest, path / "app")
    check = path / "probe"
    check.mkdir()
    (check / "Probe.csproj").write_text(PROJECT, encoding="utf-8")
    (check / "Program.cs").write_text(source, encoding="utf-8")
    subprocess.run(["dotnet", "run", "--project", str(check / "Probe.csproj"), "-c", "Release"],
                   cwd=path, timeout=170, check=True)
    domain = app / "src/App.Domain"
    assets = json.loads((domain / "obj/project.assets.json").read_text(encoding="utf-8"))
    assert "Stateless/5.21.0" in assets["libraries"]
    target = next(iter(assets["targets"].values()))
    assert not target["Stateless/5.21.0"].get("dependencies")
    return app


def main():
    with tempfile.TemporaryDirectory(prefix="bf-stateless-workflow-") as directory:
        path = Path(directory).resolve()
        manifest = ROOT / "business/projects/crm.json"
        run_probe(path / "plain", manifest, PROBE)
        variant = json.loads(manifest.read_text(encoding="utf-8"))
        qualify = next(item for item in variant["workflows"][0]["transitions"] if item["id"] == "QUALIFY")
        qualify.update(guardIds=["CRM.LEADS.ASSIGN", "CRM.LEADS.LIST"], errorCode="LEAD_GUARD_FAILED")
        custom = path / "crm.json"
        custom.write_text(json.dumps(variant), encoding="utf-8")
        app = run_probe(path / "guarded", custom, GUARDED_PROBE)
        report = json.loads((app / "reports/runtime-capabilities.json").read_text(encoding="utf-8"))
        assert report["unsupportedWorkflows"][0]["reason"] == "WORKFLOW_GUARD_REGISTRY_NOT_WIRED"


if __name__ == "__main__":
    main()
