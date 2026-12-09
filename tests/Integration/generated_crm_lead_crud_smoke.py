#!/usr/bin/env python3
"""Regression for real EF/PostgreSQL CRM CRUD in an explicitly granted disposable fixture."""
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from crm_lead_crud_binding import SPECS, LEAD_WRITE
from generate_application import generate

CS = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App"/>
    <PackageReference Include="Microsoft.AspNetCore.TestHost" Version="10.0.0"/>
    <PackageReference Include="SSH.NET" Version="2026.0.1"/>
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.10.0"/>
    <ProjectReference Include="../app/src/App.Infrastructure/App.Infrastructure.csproj"/>
    <Compile Include="../app/src/App.Web/CrmLeadCrudEndpoints.g.cs"/>
    <Compile Include="../app/src/App.Web/BusinessQueryEndpoints.g.cs"/>
    <Using Include="Microsoft.AspNetCore.Builder"/>
    <Using Include="Microsoft.AspNetCore.Http"/>
  </ItemGroup>
</Project>"""

PROGRAM = r"""
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using App.Web;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;

static void Check(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
await using var pg = new PostgreSqlBuilder("postgres:17-alpine").Build();
await pg.StartAsync();
var ws = Guid.NewGuid();
var options = new DbContextOptionsBuilder<CrmDbContext>().UseNpgsql(pg.GetConnectionString()).Options;
await using (var db = new CrmDbContext(options)) await db.Database.EnsureCreatedAsync();
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseTestServer();
builder.Services.AddDbContext<CrmDbContext>(cfg => cfg.UseNpgsql(pg.GetConnectionString()));
builder.Services.AddSingleton(new ProbeScope(ws));
builder.Services.ConfigureHttpJsonOptions(config => config.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddAuthentication("Mock").AddScheme<AuthenticationSchemeOptions, ProbeAuth>("Mock", null);
builder.Services.AddAuthorization();
await using var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapBusinessQueries(ws);
await app.StartAsync();
using var client = app.GetTestClient();

async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? actor, string? tag = null, object? body = null)
{
    using var request = new HttpRequestMessage(method, path);
    if (actor is not null) request.Headers.Add("X-Test-Auth", actor);
    if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
    if (body is not null) request.Content = JsonContent.Create(body);
    return await client.SendAsync(request);
}
const string list = "/api/leads";
var input = new {name="First", source="Website", amount=5.25m};
using var unauthorized = await Send(HttpMethod.Post, list, "Viewer", body:input);
Check(unauthorized.StatusCode == HttpStatusCode.Forbidden, "Viewer cannot create");
using var foreign = await Send(HttpMethod.Post, list, "Foreign", body:input);
Check(foreign.StatusCode == HttpStatusCode.Forbidden, "Foreign workspace cannot create");
using var invalid = await Send(HttpMethod.Post, list, "Editor", body:new {name=" ",source="Bogus",amount=1.001m});
Check(invalid.StatusCode == HttpStatusCode.BadRequest, "Invalid body was accepted");
using var overpost = await Send(HttpMethod.Post, list, "Editor",
    body:new {name="Invalid",source="Website",amount=0,ownerId=Guid.NewGuid()});
Check(overpost.StatusCode == HttpStatusCode.BadRequest, "Owner can be mutated through CRUD");
using var created = await Send(HttpMethod.Post, list, "Editor", body:input);
Check(created.StatusCode == HttpStatusCode.Created, "Lead not created");
var location = created.Headers.Location?.ToString() ?? throw new InvalidOperationException("Missing Location");
var id = Guid.Parse(location.Split('/').Last());
var tag = created.Headers.ETag?.Tag ?? throw new InvalidOperationException("Missing ETag");
using var another = await Send(HttpMethod.Post, list, "Editor", body:input with {name="Second"});
Check(another.StatusCode == HttpStatusCode.Created, "Second sample is needed to check page ordering");
using var p1 = await Send(HttpMethod.Get, list + "?page=1&pageSize=1", "Viewer");
using var p2 = await Send(HttpMethod.Get, list + "?page=2&pageSize=1", "Viewer");
using var page1 = JsonDocument.Parse(await p1.Content.ReadAsStringAsync());
using var page2 = JsonDocument.Parse(await p2.Content.ReadAsStringAsync());
string IdAt(JsonDocument page) => page.RootElement.GetProperty("items").EnumerateArray().Single().GetProperty("id").GetString()!;
Check(page1.RootElement.GetProperty("total").GetInt64() == 2 &&
    page2.RootElement.GetProperty("total").GetInt64() == 2 &&
    string.CompareOrdinal(IdAt(page1), IdAt(page2)) < 0 && !page1.RootElement.GetProperty("canCreate").GetBoolean(),
    "List must be stable and cannot grant create to Viewer");
using var foreignList = await Send(HttpMethod.Get, list, "Foreign");
Check(foreignList.StatusCode == HttpStatusCode.Forbidden, "Foreign workspace could list Leads");

using var presented = await Send(HttpMethod.Get, location, "Viewer");
Check(presented.StatusCode == HttpStatusCode.OK && presented.Headers.ETag?.Tag == tag, "Read tag mismatch");
using var read = JsonDocument.Parse(await presented.Content.ReadAsStringAsync());
Check(read.RootElement.GetProperty("status").GetString() == "New" &&
    read.RootElement.GetProperty("ownerId").ValueKind == JsonValueKind.Null, "Wrong initial state");
using var missingTag = await Send(HttpMethod.Put, location, "Editor", body:input);
Check((int)missingTag.StatusCode == 428, "No If-Match must reject");
var race = await Task.WhenAll(
    Send(HttpMethod.Put, location, "Editor", tag, input with {name="A"}),
    Send(HttpMethod.Put, location, "Editor", tag, input with {name="B"}));
Check(race.Count(r=>r.StatusCode == HttpStatusCode.OK) == 1 &&
    race.Count(r=>r.StatusCode == HttpStatusCode.PreconditionFailed) == 1, "Only one PUT can use xmin");
var current = race.Single(r=>r.StatusCode == HttpStatusCode.OK).Headers.ETag?.Tag
    ?? throw new InvalidOperationException("Missing updated ETag");
foreach (var response in race) response.Dispose();
Check(current != tag, "xmin did not advance");
using var staleDelete = await Send(HttpMethod.Delete, location, "Editor", tag);
Check(staleDelete.StatusCode == HttpStatusCode.PreconditionFailed, "Stale delete accepted");

var contact = Guid.NewGuid();
await using (var db = new CrmDbContext(options))
{
    db.Add(new CrmContact { Id = contact, Email = "fixture@example.test", LeadId = id });
    await db.SaveChangesAsync();
}
using var linked = await Send(HttpMethod.Delete, location, "Editor", current);
Check(linked.StatusCode == HttpStatusCode.Conflict, "Delete with a related contact must reject");
await using (var db = new CrmDbContext(options))
{
    Check(await db.Set<CrmContact>().AnyAsync(item => item.Id == contact && item.LeadId == id),
        "Rejected delete detached Contact");
    await db.Set<CrmContact>().Where(item => item.Id == contact).ExecuteDeleteAsync();
}
using var deleted = await Send(HttpMethod.Delete, location, "Editor", current);
Check(deleted.StatusCode == HttpStatusCode.NoContent, "Exact version failed to delete eligible Lead");
using var absent = await Send(HttpMethod.Get, location, "Viewer");
Check(absent.StatusCode == HttpStatusCode.NotFound, "Deleted Lead still visible");
Console.WriteLine("PASS: CRM Lead HTTP + PostgreSQL create/read/update/delete, xmin race, no Contact cascade.");

sealed record ProbeScope(Guid Workspace);
sealed class ProbeAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    ProbeScope scope) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Auth", out var header)) return Task.FromResult(AuthenticateResult.NoResult());
        var actor = header.ToString();
        var claims = new Claim[] {new(ClaimTypes.Role, actor == "Foreign" ? "Editor" : actor),
            new("workspace_id", (actor == "Foreign" ? Guid.NewGuid() : scope.Workspace).ToString())};
        var identity = new ClaimsIdentity(claims, "Mock");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Mock")));
    }
}
"""


def build_fixture():
    manifest = json.loads((ROOT / "business/projects/crm.json").read_text())
    for fid, (method, path, operation, grant, steps) in SPECS.items():
        inputs = ({"leadId": "uuid"} if method != "POST" else {}) | (
            LEAD_WRITE if method in ("POST", "PUT") else {})
        manifest["features"].append({
            "id": fid, "name": grant + "CrmLead", "entityId": "Lead",
            "kind": "query" if method == "GET" else "crud", "implementation": "generated",
            "sideEffect": "read" if method == "GET" else "write", "scope": "workspace",
            "steps": steps, "api": {"method": method, "path": path, "operationId": operation},
            "input": [{"id": name, "name": name, "typeRef": typ, "required": True} for name,typ in inputs.items()],
            "output": [] if method == "DELETE" else {"id": "lead", "name": "Lead", "typeRef": "Lead", "required": True},
        })
        manifest["grants"].append({"featureId": fid, "roleId": "Viewer" if method == "GET" else "Editor",
                                   "scopeKind": "workspace", "action": grant})
    return manifest


def main():
    with tempfile.TemporaryDirectory(prefix="bf-crm-lead-crud-") as directory:
        root = Path(directory).resolve()
        manifest = root / "crm.json"
        manifest.write_text(json.dumps(build_fixture()))
        source = generate(manifest, root / "app")
        spec = json.loads((source / "reports/openapi.json").read_text())
        assert set(spec["paths"]["/api/leads/{leadId}"]) == {"get", "put", "delete"}
        probe = root / "probe"
        probe.mkdir()
        (probe / "Probe.csproj").write_text(CS)
        (probe / "Program.cs").write_text(PROGRAM)
        subprocess.run(["dotnet", "run", "-c", "Release", "--project", "Probe.csproj"], cwd=probe,
                       env=dict(os.environ, MSBUILDDISABLENODEREUSE="1"), check=True, timeout=160)


if __name__ == "__main__":
    main()
