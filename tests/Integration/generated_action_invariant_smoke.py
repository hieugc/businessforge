#!/usr/bin/env python3
"""Build generated action interfaces, then exercise strict async gate via scoped DI."""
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

FEATURE = "CRM.LEADS.VERIFYOWNERSHIP"
SECOND = "CRM.LEADS.CONFIRMOWNERSHIP"
PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <PackageReference Include="Microsoft.AspNetCore.TestHost" Version="10.0.0" />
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

STARTUP_CUSTOM = 'using App.Application.Custom;\nusing App.Application.Features.Actions;\nusing BusinessForge.Generated.Models;\nusing Microsoft.Extensions.DependencyInjection;\n\nnamespace App.Web.Generated;\n\npublic static partial class BusinessActionEndpoints\n{\n    static partial void RegisterCustomHandlers(IServiceCollection services) =>\n        services.AddVerifyOwnershipHandler<CarriedVerifyOwnershipHandler>()\n            .AddConfirmOwnershipHandler<StartupConfirm>()\n            .AddVerifyOwnershipInvariant<StartupActive>()\n            .AddVerifyOwnershipInvariant<StartupAllowed>();\n}\n\ninternal sealed class StartupConfirm : IConfirmOwnershipHandler\n{\n    public Task<CrmLead> HandleAsync(ConfirmOwnershipRequest request, BusinessActionContext context, CancellationToken ct)\n        => throw new InvalidOperationException("Startup cannot run a business action.");\n}\n\ninternal sealed class StartupAllowed : IVerifyOwnershipInvariant\n{\n    public string RuleId => "CRM.ASSIGN.OWNER_ALLOWED";\n    public Task<bool> IsSatisfiedAsync(VerifyOwnershipRequest request, BusinessActionContext context, CancellationToken ct)\n        => throw new InvalidOperationException("Startup cannot evaluate a business invariant.");\n}\n\ninternal sealed class StartupActive : IVerifyOwnershipInvariant\n{\n    public string RuleId => "CRM.ASSIGN.OWNER_ACTIVE";\n    public Task<bool> IsSatisfiedAsync(VerifyOwnershipRequest request, BusinessActionContext context, CancellationToken ct)\n        => throw new InvalidOperationException("Startup cannot evaluate a business invariant.");\n}\n'

PROBE = r'''
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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

var builder = WebApplication.CreateBuilder();
builder.WebHost.UseTestServer();
builder.Services.AddSingleton(log);
builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions, FixtureAuth>("Fixture", null);
builder.Services.AddAuthorization();
builder.Services.AddSingleton<FixtureOwnershipService>();
builder.Services.AddBusinessActionHandlers().AddVerifyOwnershipHandler<VerifyHttpHandler>()
    .AddConfirmOwnershipHandler<ConfirmHttpHandler>()
    .AddVerifyOwnershipInvariant<ActiveOwner>().AddVerifyOwnershipInvariant<AllowedOwner>();
await using var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapConfiguredBusinessActions(workspace);
await app.StartAsync();

var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).ToArray();
Assert(routes.Count(endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ==
    "crm_leads_verify_ownership") == 1 &&
    routes.Count(endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ==
    "crm_leads_confirm_ownership") == 1, "Generated operation names are not distinct.");
using var client = app.GetTestClient();
using var bare = await client.PostAsJsonAsync($"/api/leads/{input.LeadId}/verify-ownership", new { ownerId = allowed });
Assert((int)bare.StatusCode == 401, "Anonymous action was accepted.");
async Task<HttpResponseMessage> PostAsync(string auth, string payload, string action = "verify-ownership")
{
    using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/leads/{input.LeadId}/{action}");
    request.Headers.Add("X-Test-Auth", auth);
    request.Content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
    return await client.SendAsync(request);
}
var expected = $$"""{"ownerId":"{{allowed}}"}""";
var checkCount = log.Checks.Count;
using var foreign = await PostAsync("foreign", expected);
using var viewer = await PostAsync("viewer", expected);
using var ambiguous = await PostAsync("ambiguous", expected);
using var overpost = await PostAsync("editor", $$"""{"ownerId":"{{allowed}}","leadId":"{{Guid.NewGuid()}}"}""");
using var duplicate = await PostAsync("editor", $$"""{"ownerId":"{{allowed}}","ownerId":"{{allowed}}"}""");
using var missingField = await PostAsync("editor", "{}");
using var unmapped = await PostAsync("editor", expected, "assign");
Assert((int)foreign.StatusCode == 403 && (int)viewer.StatusCode == 403 && (int)ambiguous.StatusCode == 403 &&
    (int)overpost.StatusCode == 400 && (int)duplicate.StatusCode == 400 && (int)missingField.StatusCode == 400 &&
    (int)unmapped.StatusCode == 404 && checkCount == log.Checks.Count,
    "An unauthorized, malformed or unbound request reached the action.");
using var ruleRejection = await PostAsync("editor", $$"""{"ownerId":"{{disallowed}}"}""");
Assert((int)ruleRejection.StatusCode == 400 &&
    (await ruleRejection.Content.ReadAsStringAsync()).Contains("OWNER_NOT_ALLOWED"), "HTTP rule code was lost.");
using var accepted = await PostAsync("editor", expected);
using var response = System.Text.Json.JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
Assert((int)accepted.StatusCode == 200 && response.RootElement.GetProperty("id").GetGuid() == input.LeadId,
    "HTTP adapter did not pass the URL key into the typed action.");
using var second = await PostAsync("editor", expected, "confirm-ownership");
var service = app.Services.GetRequiredService<FixtureOwnershipService>();
Assert((int)second.StatusCode == 200 &&
    service.Operations.SequenceEqual(["verify", "confirm"]), "Two typed actions did not use the shared service.");
Console.WriteLine("PASS: two named opt-in HTTP actions, shared service, permission, strict request, stable error, AssignLead stays off.");

var missingBuilder = WebApplication.CreateBuilder();
missingBuilder.Services.AddSingleton(log);
missingBuilder.Services.AddBusinessActionHandlers().AddVerifyOwnershipHandler<CarriedVerifyOwnershipHandler>()
    .AddVerifyOwnershipInvariant<ActiveOwner>().AddVerifyOwnershipInvariant<AllowedOwner>();
await using var missing = missingBuilder.Build();
await RejectAsync<InvalidOperationException>(() =>
{
    missing.MapConfiguredBusinessActions(workspace);
    return Task.CompletedTask;
});
Assert(!((IEndpointRouteBuilder)missing).DataSources.SelectMany(source => source.Endpoints).Any(),
    "Preflight failure left a partially mapped endpoint.");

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
sealed class FixtureOwnershipService
{
    public List<string> Operations { get; } = [];
    public Task<CrmLead> Execute(string operation, Guid leadId)
    {
        Operations.Add(operation);
        return Task.FromResult(new CrmLead { Id = leadId, Name = operation });
    }
}

sealed class VerifyHttpHandler(FixtureOwnershipService service) : IVerifyOwnershipHandler
{
    public Task<CrmLead> HandleAsync(VerifyOwnershipRequest request, BusinessActionContext context, CancellationToken ct)
        => service.Execute("verify", request.LeadId);
}

sealed class ConfirmHttpHandler(FixtureOwnershipService service) : IConfirmOwnershipHandler
{
    public Task<CrmLead> HandleAsync(ConfirmOwnershipRequest request, BusinessActionContext context, CancellationToken ct)
        => service.Execute("confirm", request.LeadId);
}

sealed class FixtureAuth(IOptionsMonitor<AuthenticationSchemeOptions> opts, ILoggerFactory logger,
    UrlEncoder encoder, EffectLog log) : AuthenticationHandler<AuthenticationSchemeOptions>(opts, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var mode = Request.Headers["X-Test-Auth"].ToString();
        if (mode.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
        var claims = new List<Claim>
        {
            new("workspace_id", (mode == "foreign" ? Guid.NewGuid() : log.Workspace).ToString()),
            new("sub", log.Actor.ToString()), new("role", mode == "viewer" ? "Viewer" : "Editor"),
        };
        if (mode == "ambiguous") claims.Add(new("workspace_id", log.Workspace.ToString()));
        var identity = new ClaimsIdentity(claims, Scheme.Name, "sub", "role");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}

'''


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
        manifest["features"].append({
            **original, "id": SECOND, "name": "ConfirmOwnership",
            "steps": ["authorize", "save"],
            "api": {"method": "POST", "path": "/api/leads/{leadId}/confirm-ownership",
                    "operationId": "crm_leads_confirm_ownership"},
        })
        for action_id in (FEATURE, SECOND):
            manifest["grants"].append({"roleId": "Editor", "featureId": action_id,
                                       "action": "Execute", "scopeKind": "workspace"})
        definition = root / "crm.json"
        definition.write_text(json.dumps(manifest))
        app = generate(definition, root / "app", http_action_ids=[FEATURE, SECOND])
        info = json.loads((app / "reports/runtime-capabilities.json").read_text())
        policy = next(action for action in info["customActions"] if action["featureId"] == FEATURE)
        blocked = next(action for action in info["customActions"] if action["featureId"] == "CRM.LEADS.ASSIGN")
        assert "LEAD_AMOUNT_MIN" in blocked["unsupportedInvariantRuleIds"]
        assert policy["invariantGateRequired"] and not policy["unsupportedInvariantRuleIds"], policy
        assert [rule["id"] for rule in policy["invariantRules"]] == ["CRM.ASSIGN.OWNER_ACTIVE", "CRM.ASSIGN.OWNER_ALLOWED"]
        assert policy["endpointEnabled"] is False and info["releaseReady"] is False
        adapter = info["customActionHttpAdapters"]
        assert adapter["mappedOnStartup"] is True and {route["featureId"] for route in adapter["bindings"]} == {FEATURE, SECOND}
        assert "/api/leads/{leadId}/verify-ownership" not in json.loads((app / "reports/openapi.json").read_text())["paths"]
        custom = app / CUSTOM_PATH
        custom.parent.mkdir(parents=True)
        custom.write_bytes(CUSTOM_HANDLER.encode("utf-8"))
        env = dict(os.environ, Auth__Authority="https://auth.invalid", Auth__Audience="BusinessForge.Test",
                   Auth__WorkspaceId="00000000-0000-0000-0000-000000000001",
                   ConnectionStrings__Application="Host=127.0.0.1;Database=not_used")
        command = ["dotnet", "run", "--configuration", "Release", "--project", "src/App.Web", "--", "--verify-actions"]
        # A build may add files to the starter; test the failure in a disposable copy.
        startup_without_handlers = root / "unregistered"
        shutil.copytree(app, startup_without_handlers)
        missing = subprocess.run(command, cwd=startup_without_handlers, env=env, text=True, capture_output=True, timeout=180)
        assert missing.returncode != 0 and "No action handler registered for" in missing.stderr, missing
        startup = app / "src/App.Web/Custom/BusinessActionHandlers.cs"
        startup.parent.mkdir(parents=True)
        startup.write_text(STARTUP_CUSTOM)
        regenerated = generate(definition, root / "regenerated", previous=app, http_action_ids=[FEATURE, SECOND])
        assert (regenerated / CUSTOM_PATH).read_bytes() == custom.read_bytes()
        assert (regenerated / startup.relative_to(app)).read_bytes() == startup.read_bytes()
        ready = subprocess.run(command, cwd=regenerated, env=env, text=True, capture_output=True, timeout=180)
        assert ready.returncode == 0 and "Verified configured business actions." in ready.stdout, ready
        print("PASS: generated Program blocks missing registration and activates explicitly configured handlers.")
        probe = root / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(PROJECT.replace("../app/", "../regenerated/"))
        (probe / "Program.cs").write_text(PROBE)
        subprocess.run(["dotnet", "run", "--configuration", "Release", "--project", "Probe.csproj"],
                       cwd=probe, check=True, timeout=180)


if __name__ == "__main__":
    main()
