#!/usr/bin/env python3
"""Build generated action interfaces, then exercise strict async gate via scoped DI."""
import json
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

FEATURE = "CRM.LEADS.VERIFYOWNERSHIP"
PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <ProjectReference Include="../app/src/App.Web/App.Web.csproj" />
  </ItemGroup>
</Project>
"""
CUSTOM_PATH = Path("src/App.Application/Custom/CarriedVerifyOwnershipHandler.cs")
CUSTOM_HANDLER = """using App.Application.Features.Actions;
using BusinessForge.Generated.Models;
namespace App.Application.Custom;

public sealed class CarriedVerifyOwnershipHandler : IVerifyOwnershipHandler
{
    public Task<CrmLead> HandleAsync(VerifyOwnershipRequest request, BusinessActionContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new CrmLead { Id = request.LeadId, Name = "Carried custom handler" });
    }
}
"""

PROBE = r"""
using App.Application.Features.Actions;
using App.Application.Custom;
using App.Web.Generated;
using BusinessForge.Generated.Models;
using Microsoft.Extensions.DependencyInjection;

const string feature = "CRM.LEADS.VERIFYOWNERSHIP";
var workspace = Guid.NewGuid();
var actor = Guid.NewGuid();
var allowed = Guid.NewGuid();
var disallowed = Guid.NewGuid();
var context = new BusinessActionContext(workspace, actor, "test", null);
var log = new EffectLog(workspace, actor, allowed);
var input = new VerifyOwnershipRequest(Guid.NewGuid(), allowed);

void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

ServiceProvider Build(Action<IServiceCollection> register)
{
    var services = new ServiceCollection();
    services.AddSingleton(log);
    services.AddBusinessActionHandlers().AddVerifyOwnershipHandler<VerifyOwnershipHandler>().AddQualifyHandler<QualifyHandler>();
    register(services);
    return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
}

async Task RejectAsync<TError>(Func<Task> run, Action<TError>? inspect = null) where TError : Exception
{
    try { await run(); }
    catch (TError error) { inspect?.Invoke(error); return; }
    throw new InvalidOperationException("Expected " + typeof(TError).Name);
}

async Task RejectRegistration(Action<IServiceCollection> registration)
{
    await using var provider = Build(registration);
    await using var scope = provider.CreateAsyncScope();
    await RejectAsync<InvalidOperationException>(async () =>
    {
        var registry = scope.ServiceProvider.GetRequiredService<IBusinessActionHandlerRegistry>();
        await registry.GetRequired<VerifyOwnershipRequest, CrmLead>(feature).HandleAsync(input, context, default);
    });
}

await RejectRegistration(services => services.AddVerifyOwnershipInvariant<AllowedOwner>());
await RejectRegistration(services => services.AddVerifyOwnershipInvariant<AllowedOwner>()
    .AddVerifyOwnershipInvariant<AllowedOwner>().AddVerifyOwnershipInvariant<ActiveOwner>());
await RejectRegistration(services => services.AddVerifyOwnershipInvariant<AllowedOwner>().AddVerifyOwnershipInvariant<UnexpectedRule>());
await RejectRegistration(services => services.AddVerifyOwnershipInvariant<AllowedOwner>().AddVerifyOwnershipInvariant<ActiveOwner>()
    .AddVerifyOwnershipInvariant<UnexpectedRule>());
await RejectRegistration(services => services.AddVerifyOwnershipInvariant<AllowedOwner>()
    .AddVerifyOwnershipInvariant<ActiveOwner>().AddVerifyOwnershipHandler<CarriedVerifyOwnershipHandler>());
Assert(log.Changed.Count == 0 && log.Checks.Count == 0, "Invalid registrations reached runtime checks/handler");

await using var good = Build(services => services.AddVerifyOwnershipInvariant<ActiveOwner>().AddVerifyOwnershipInvariant<AllowedOwner>());
await using var scope = good.CreateAsyncScope();
var registry = scope.ServiceProvider.GetRequiredService<IBusinessActionHandlerRegistry>();
good.DemandVerifyOwnershipHandler();
await RejectAsync<InvalidOperationException>(() =>
{
    good.DemandAssignLeadHandler();
    return Task.CompletedTask;
});
Assert(scope.ServiceProvider.GetService<IVerifyOwnershipHandler>() is null, "Raw handler is registered as a public bypass");
var action = registry.GetRequired<VerifyOwnershipRequest, CrmLead>(feature);
await RejectAsync<BusinessActionValidationException>(
    () => action.HandleAsync(input with { OwnerId = disallowed }, context, default),
    error =>
    {
        var violation = error.Violations.Single();
        Assert(violation.RuleId == "CRM.ASSIGN.OWNER_ALLOWED" && violation.Field == "OwnerId" &&
            violation.Code == "OWNER_NOT_ALLOWED" && violation.Message == "Owner is not permitted",
            "Canonical rule identity or message was lost");
    });
Assert(log.Checks.SequenceEqual(["active", "allowed"]) && log.Changed.Count == 0,
    "Validation did not run in stable order or a rejected action mutated state");

using var cancelled = new CancellationTokenSource();
cancelled.Cancel();
await RejectAsync<OperationCanceledException>(() => action.HandleAsync(input, context, cancelled.Token));
Assert(log.Changed.Count == 0 && log.Checks.Count == 2, "Cancelled action ran checks or changed state");
var result = await action.HandleAsync(input, context, default);
Assert(result.Id == input.LeadId && log.Changed.SequenceEqual([input.LeadId]),
    "Valid action must execute the custom handler exactly once");
await RejectAsync<InvalidOperationException>(async () =>
    await registry.GetRequired<QualifyRequest, CrmLead>("CRM.LEADS.QUALIFY")
        .HandleAsync(new QualifyRequest(input.LeadId), context, default));
Assert(log.Changed.Count == 1, "Unimplemented policy ran a handler");
await RejectAsync<BusinessActionValidationException>(() =>
    action.HandleAsync(input, context with { WorkspaceId = Guid.NewGuid() }, default));
Assert(log.Changed.Count == 1, "A foreign-workspace invocation reached the custom handler.");

var carriedServices = new ServiceCollection();
carriedServices.AddSingleton(log);
carriedServices.AddBusinessActionHandlers().AddVerifyOwnershipHandler<CarriedVerifyOwnershipHandler>()
    .AddVerifyOwnershipInvariant<AllowedOwner>().AddVerifyOwnershipInvariant<ActiveOwner>();
await using var carriedProvider = carriedServices.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
await using var carriedScope = carriedProvider.CreateAsyncScope();
var carried = carriedScope.ServiceProvider.GetRequiredService<IBusinessActionHandlerRegistry>()
    .GetRequired<VerifyOwnershipRequest, CrmLead>(feature);
var proof = await carried.HandleAsync(input, context, default);
Assert(proof.Name == "Carried custom handler", "Regenerated app did not execute the developer-owned handler.");
Console.WriteLine("PASS: generated async action interfaces, scoped DI, rejection without side effects, and carried custom handler.");

sealed record EffectLog(Guid Workspace, Guid Actor, Guid AllowedOwner)
{
    public List<string> Checks { get; } = [];
    public List<Guid> Changed { get; } = [];
}

sealed class AllowedOwner(EffectLog log) : IVerifyOwnershipInvariant
{
    public string RuleId => "CRM.ASSIGN.OWNER_ALLOWED";
    public async Task<bool> IsSatisfiedAsync(VerifyOwnershipRequest input, BusinessActionContext context, CancellationToken ct)
    {
        await Task.Yield();
        ct.ThrowIfCancellationRequested();
        log.Checks.Add("allowed");
        return context.WorkspaceId == log.Workspace && context.ActorId == log.Actor && input.OwnerId == log.AllowedOwner;
    }
}

sealed class ActiveOwner(EffectLog log) : IVerifyOwnershipInvariant
{
    public string RuleId => "CRM.ASSIGN.OWNER_ACTIVE";
    public async Task<bool> IsSatisfiedAsync(VerifyOwnershipRequest input, BusinessActionContext context, CancellationToken ct)
    {
        await Task.Yield();
        ct.ThrowIfCancellationRequested();
        log.Checks.Add("active");
        return input.OwnerId != Guid.Empty;
    }
}

sealed class UnexpectedRule : IVerifyOwnershipInvariant
{
    public string RuleId => "unexpected";
    public Task<bool> IsSatisfiedAsync(VerifyOwnershipRequest input, BusinessActionContext context, CancellationToken ct) =>
        throw new InvalidOperationException("Unexpected rules must never execute");
}

sealed class VerifyOwnershipHandler(EffectLog log) : IVerifyOwnershipHandler
{
    public Task<CrmLead> HandleAsync(VerifyOwnershipRequest input, BusinessActionContext context, CancellationToken ct)
    {
        log.Changed.Add(input.LeadId);
        return Task.FromResult(new CrmLead { Id = input.LeadId, Name = "Assigned", OwnerId = input.OwnerId });
    }
}

sealed class QualifyHandler : IQualifyHandler
{
    public Task<CrmLead> HandleAsync(QualifyRequest input, BusinessActionContext context, CancellationToken ct) =>
        throw new ApplicationException("Unconfigured qualification must never execute");
}
"""


def main():
    with tempfile.TemporaryDirectory(prefix="bf-action-invariant-") as directory:
        root = Path(directory).resolve()
        manifest = json.loads((ROOT / "business/projects/crm.json").read_text())
        # A distinct fixture action must not remove CRM AssignLead's existing amount rule.
        original = next(item for item in manifest["features"] if item["id"] == "CRM.LEADS.ASSIGN")
        manifest["features"].append({
            **original, "id": FEATURE, "name": "VerifyOwnership",
            "steps": ["authorize", "validate", "save"],
            "api": {"method": "POST", "path": "/api/leads/{leadId}/verify-ownership",
                    "operationId": "crm_leads_verify_ownership"},
        })
        for suffix, code, message in (("ALLOWED", "OWNER_NOT_ALLOWED", "Owner is not permitted"),
                                      ("ACTIVE", "OWNER_NOT_ACTIVE", "Owner is not active")):
            manifest["rules"].append({
                "id": "CRM.ASSIGN.OWNER_" + suffix, "featureId": FEATURE, "entityId": "Lead",
                "fieldId": "lead-owner-id", "kind": "custom", "isAsync": True,
                "fixtureId": "assign-owner-" + suffix.lower(), "errorCode": code, "message": message,
            })
        definition = root / "crm.json"
        definition.write_text(json.dumps(manifest))
        app = generate(definition, root / "app")
        info = json.loads((app / "reports/runtime-capabilities.json").read_text())
        policy = next(action for action in info["customActions"] if action["featureId"] == FEATURE)
        blocked = next(action for action in info["customActions"] if action["featureId"] == "CRM.LEADS.ASSIGN")
        assert "LEAD_AMOUNT_MIN" in blocked["unsupportedInvariantRuleIds"]
        assert policy["invariantGateRequired"] and not policy["unsupportedInvariantRuleIds"], policy
        assert [rule["id"] for rule in policy["invariantRules"]] == ["CRM.ASSIGN.OWNER_ACTIVE", "CRM.ASSIGN.OWNER_ALLOWED"]
        assert policy["endpointEnabled"] is False and info["releaseReady"] is False
        assert "/api/leads/{leadId}/verify-ownership" not in json.loads((app / "reports/openapi.json").read_text())["paths"]
        custom = app / CUSTOM_PATH
        custom.parent.mkdir(parents=True)
        custom.write_bytes(CUSTOM_HANDLER.encode("utf-8"))
        regenerated = generate(definition, root / "regenerated", previous=app)
        assert (regenerated / CUSTOM_PATH).read_bytes() == custom.read_bytes()
        probe = root / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(PROJECT.replace("../app/", "../regenerated/"))
        (probe / "Program.cs").write_text(PROBE)
        subprocess.run(["dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj"],
                       cwd=probe, check=True, timeout=180)


if __name__ == "__main__":
    main()
