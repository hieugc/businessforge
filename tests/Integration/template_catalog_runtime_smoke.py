#!/usr/bin/env python3
"""Run the generated catalog endpoint against disposable PostgreSQL and test-only auth."""
import argparse
import shutil
import subprocess
import tempfile
from pathlib import Path

PROJECT = """<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../app/src/App.Domain/App.Domain.csproj" />
    <ProjectReference Include="../app/src/App.Infrastructure/App.Infrastructure.csproj" />
    <Compile Include="../app/src/App.Web/BusinessQueryEndpoints.g.cs" Link="BusinessQueryEndpoints.g.cs" />
    <PackageReference Include="Microsoft.EntityFrameworkCore" Version="10.0.4" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />
    <PackageReference Include="SSH.NET" Version="2026.0.1" />
    <PackageReference Include="Testcontainers.PostgreSql" Version="4.10.0" />
  </ItemGroup>
</Project>
"""

PROGRAM = """using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using App.Infrastructure.Seeding;
using App.Web;
using BusinessForge.Generated.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;

await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
await postgres.StartAsync();
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Services.AddDbContext<Forge_template_catalogDbContext>(options =>
    options.UseNpgsql(postgres.GetConnectionString()));
builder.Services.AddAuthentication("Probe").AddScheme<AuthenticationSchemeOptions, ProbeAuth>("Probe", _ => {});
builder.Services.AddAuthorization();
await using var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Forge_template_catalogDbContext>();
    await db.Database.EnsureCreatedAsync();
    await SeedFixtureApplier.ApplyAsync(db, "demo", CancellationToken.None);
}
app.UseAuthentication();
app.UseAuthorization();
app.MapBusinessQueries(ProbeAuth.Workspace);
await app.StartAsync();
using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

async Task<HttpResponseMessage> Read(string? mode)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, "/api/templates");
    if (mode is not null) request.Headers.Add("X-Probe-Auth", mode);
    return await client.SendAsync(request);
}
static void Check(bool test, string reason)
{
    if (!test) throw new InvalidOperationException(reason);
}
using var anonymous = await Read(null);
Check(anonymous.StatusCode == HttpStatusCode.Unauthorized, "Anonymous request must return 401");
using var wrongRole = await Read("wrong-role");
Check(wrongRole.StatusCode == HttpStatusCode.Forbidden, "Unlisted role must return 403");
using var wrongWorkspace = await Read("wrong-workspace");
Check(wrongWorkspace.StatusCode == HttpStatusCode.Forbidden, "Other workspace must return 403");
using var viewer = await Read("viewer");
Check(viewer.StatusCode == HttpStatusCode.OK, "Workspace Viewer must return 200");
using var response = JsonDocument.Parse(await viewer.Content.ReadAsStringAsync());
var rows = response.RootElement.GetProperty("items");
Check(response.RootElement.GetProperty("total").GetInt32() == 1 && rows.GetArrayLength() == 1,
    "Exactly one demo template is expected");
Check(rows[0].GetProperty("name").GetString() == "Read-only lookup" &&
      rows[0].GetProperty("version").GetString() == "1.0.0", "Unexpected demo template");
Console.WriteLine("PASS: HTTP 401 anonymous; 403 wrong role and workspace; 200 Viewer with demo template");

sealed class ProbeAuth(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal static readonly Guid Workspace = Guid.Parse("5f62c995-90c8-4e76-b1fb-28bf512028ac");

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var mode = Request.Headers["X-Probe-Auth"].ToString();
        if (mode is not ("viewer" or "wrong-role" or "wrong-workspace"))
            return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, mode == "wrong-role" ? "Editor" : "Viewer"),
             new Claim("workspace_id", (mode == "wrong-workspace" ? Guid.NewGuid() : Workspace).ToString())],
            Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("application", type=Path, help="Previously verified Template Catalog artifact")
    app = parser.parse_args().application.resolve(strict=True)
    with tempfile.TemporaryDirectory(prefix="bf-template-catalog-runtime-") as directory:
        root = Path(directory)
        # Compile the original generated endpoint without editing the published app or its inventory.
        shutil.copytree(app, root / "app")
        probe = root / "probe"
        probe.mkdir()
        project = probe / "CatalogProbe.csproj"
        project.write_text(PROJECT)
        (probe / "Program.cs").write_text(PROGRAM)
        subprocess.run(["dotnet", "run", "--project", str(project), "--configuration", "Release"],
                       cwd=probe, check=True, timeout=180)


if __name__ == "__main__":
    main()
