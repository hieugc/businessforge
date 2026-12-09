#!/usr/bin/env python3
"""Verify emitted resource scopes with localhost JWT, EF Core and disposable PostgreSQL."""
import json
import subprocess
import sys
import tempfile
from pathlib import Path

from template_catalog_runtime_smoke import PROJECT

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate

PROGRAM = """using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using App.Web;
using BusinessForge.Generated.Models;
using BusinessForge.Generated.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.PostgreSql;

var workspace = Guid.NewGuid();
var self = Guid.NewGuid();
var other = Guid.NewGuid();
var allowed = Guid.Parse("00000000-0000-4000-8000-000000009002");
var denied = Guid.Parse("00000000-0000-4000-8000-000000009001");
var issuer = "businessforge-resource-smoke";
var audience = "generated-catalog";
var signingKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
await postgres.StartAsync();
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Services.AddDbContext<Forge_template_catalogDbContext>(options => options.UseNpgsql(postgres.GetConnectionString()));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => {
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters {
        ValidateIssuer = true, ValidIssuer = issuer,
        ValidateAudience = true, ValidAudience = audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey,
        ValidateLifetime = true, RoleClaimType = "role"
    };
});
builder.Services.AddAuthorization();
await using var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope()) {
    var db = scope.ServiceProvider.GetRequiredService<Forge_template_catalogDbContext>();
    await db.Database.EnsureCreatedAsync();
    db.AddRange(new Forge_template_catalogTemplate { Id = denied, OwnerId = other, Name = "Other actor", Version = "1.0.0" },
                new Forge_template_catalogTemplate { Id = allowed, OwnerId = self, Name = "Allowed actor", Version = "1.0.0" });
    await db.SaveChangesAsync();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapBusinessQueries(workspace);
await app.StartAsync();
using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

string Token(Guid actor, Guid actorWorkspace, string role, bool forged = false) {
    var key = forged ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) : signingKey;
    return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer, audience, [
        new Claim("sub", actor.ToString()), new Claim("workspace_id", actorWorkspace.ToString()), new Claim("role", role)],
        expires: DateTime.UtcNow.AddMinutes(2), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));
}
async Task<HttpResponseMessage> Read(string path, string? token = null) {
    using var request = new HttpRequestMessage(HttpMethod.Get, path);
    if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    return await client.SendAsync(request);
}
static void Check(bool result, string reason) {
    if (!result) throw new InvalidOperationException(reason);
}
var viewer = Token(self, workspace, "Viewer");
using (var page = await Read("/api/templates?page=1&pageSize=1", viewer)) {
    Check(page.StatusCode == HttpStatusCode.OK, "Owner list is not available");
    using var json = JsonDocument.Parse(await page.Content.ReadAsStringAsync());
    Check(json.RootElement.GetProperty("total").GetInt32() == 1, "Owner count leaked unrelated rows");
    Check(json.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid() == allowed, "Scope filter did not run before pagination");
}
using (var detail = await Read($"/api/templates/{allowed}", viewer))
    Check(detail.StatusCode == HttpStatusCode.OK, "Owner detail is not available");
using (var excluded = await Read($"/api/templates/{denied}", viewer))
    Check(excluded.StatusCode == HttpStatusCode.NotFound, "Other actor's row was not hidden");
using (var tenant = await Read("/api/templates", Token(self, Guid.NewGuid(), "Viewer")))
    Check(tenant.StatusCode == HttpStatusCode.Forbidden, "Other workspace was not denied");
using (var deniedRole = await Read("/api/templates", Token(self, workspace, "NoGrant")))
    Check(deniedRole.StatusCode == HttpStatusCode.Forbidden, "Unlisted role was not denied");
using (var invalid = await Read("/api/templates", Token(self, workspace, "Viewer", forged: true)))
    Check(invalid.StatusCode == HttpStatusCode.Unauthorized, "Invalid signature was not rejected");
using (var anonymous = await Read("/api/templates"))
    Check(anonymous.StatusCode == HttpStatusCode.Unauthorized, "Anonymous list not denied");
Console.WriteLine("PASS: JWT validation, owner list and count before paging, out-of-owner 404, cross-workspace and role 403.");
"""


def owner_manifest():
    manifest = json.loads((ROOT / "business/internal/forge_template_catalog.json").read_text())
    manifest["entities"][0]["fields"].append({
        "id": "template-owner", "name": "OwnerId", "type": "uuid", "required": True})
    manifest["features"].append({
        "id": "FORGE.TEMPLATES.READ", "name": "ReadTemplate", "kind": "query", "entityId": "Template",
        "implementation": "generated", "steps": ["authorize", "query"],
        "input": [{"id": "template-id", "name": "templateId", "typeRef": "uuid", "required": True}],
        "output": {"id": "template-result", "name": "Template", "typeRef": "Template", "required": True},
        "api": {"method": "GET", "path": "/api/templates/{templateId}", "operationId": "forge_templates_read"},
    })
    manifest["grants"][0].update(scopeKind="owner", scopeFieldId="template-owner")
    manifest["grants"].append({
        "roleId": "Viewer", "featureId": "FORGE.TEMPLATES.READ", "action": "Read",
        "scopeKind": "owner", "scopeFieldId": "template-owner",
    })
    return manifest


def main():
    with tempfile.TemporaryDirectory(prefix="bf-generated-resource-policy-") as name:
        root = Path(name)
        manifest = root / "forge_template_catalog.json"
        manifest.write_text(json.dumps(owner_manifest()))
        generate(manifest, root / "app")
        project = PROJECT.replace('    <PackageReference Include="Testcontainers.PostgreSql"',
                                  '    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="10.0.0" />\n'
                                  '    <PackageReference Include="Testcontainers.PostgreSql"', 1)
        probe = root / "probe"
        probe.mkdir()
        (probe / "PolicySmoke.csproj").write_text(project)
        (probe / "Program.cs").write_text(PROGRAM)
        subprocess.run(["dotnet", "run", "--project", str(probe / "PolicySmoke.csproj"),
                        "--configuration", "Release"], cwd=probe, check=True, timeout=180)


if __name__ == "__main__":
    main()
