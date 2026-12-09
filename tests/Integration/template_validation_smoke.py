#!/usr/bin/env python3
"""Validate the generated create endpoint and constraints on a disposable local DB."""
import argparse
import json
import shutil
import subprocess
import tempfile
from pathlib import Path

from template_catalog_runtime_smoke import PROJECT, PROGRAM

PROBE = """
async Task<HttpResponseMessage> Create(string? auth, object values)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "/api/templates");
    if (auth is not null) request.Headers.Add("X-Probe-Auth", auth);
    request.Content = JsonContent.Create(values);
    return await client.SendAsync(request);
}
using (var anonymousCreate = await Create(null, new { name="Denied", version="1.0.0" }))
    Check(anonymousCreate.StatusCode == HttpStatusCode.Unauthorized, "Anonymous POST must return 401");
using (var viewerCreate = await Create("viewer", new { name="Denied", version="1.0.0" }))
    Check(viewerCreate.StatusCode == HttpStatusCode.Forbidden, "Viewer POST must return 403");
using (var wrongWorkspaceCreate = await Create("wrong-workspace", new { name="Denied", version="1.0.0" }))
    Check(wrongWorkspaceCreate.StatusCode == HttpStatusCode.Forbidden, "Other workspace POST must return 403");
using (var invalid = await Create("editor", new { name="  ", version="1.0.0" }))
{
    Check(invalid.StatusCode == HttpStatusCode.BadRequest, "Blank name must return 400");
    using var body = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
    Check(body.RootElement.GetProperty("errors").TryGetProperty("name", out _), "Missing field error");
}
using (var missing = await Create("editor", new { name="Missing version" }))
    Check(missing.StatusCode == HttpStatusCode.BadRequest, "Missing version must return 400");
using (var extra = await Create("editor", new { name="Server-owned ID", version="1.0.0", id=Guid.NewGuid() }))
    Check(extra.StatusCode == HttpStatusCode.BadRequest, "Server-owned ID cannot be set by request");
using (var before = await Read("editor"))
{
    using var body = JsonDocument.Parse(await before.Content.ReadAsStringAsync());
    Check(body.RootElement.GetProperty("total").GetInt32() == 1, "Invalid/forbidden requests wrote to DB");
    Check(body.RootElement.GetProperty("canCreate").GetBoolean(), "Editor capability missing");
}
using (var created = await Create("editor", new { name="  Approved  ", version="2.0.0" }))
{
    Check(created.StatusCode == HttpStatusCode.Created, "Valid POST must return 201");
    using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
    Check(body.RootElement.GetProperty("name").GetString() == "Approved", "Name must be trimmed");
    Check(body.RootElement.GetProperty("id").GetGuid() != Guid.Empty, "API must assign ID");
}
using (var after = await Read("viewer"))
{
    using var body = JsonDocument.Parse(await after.Content.ReadAsStringAsync());
    Check(body.RootElement.GetProperty("total").GetInt32() == 2, "Exactly one record should have been added");
    Check(!body.RootElement.GetProperty("canCreate").GetBoolean(), "Viewer must not get create capability");
}
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Forge_template_validationDbContext>();
    try
    {
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO \\"Template\\" (\\"Id\\", \\"Name\\", \\"Version\\") VALUES ('00000000-0000-4000-8000-000000000099', NULL, '1.0.0')");
        throw new InvalidOperationException("PostgreSQL accepted a null required name");
    }
    catch (Npgsql.PostgresException error) when (error.SqlState == Npgsql.PostgresErrorCodes.NotNullViolation) { }
}
Console.WriteLine("PASS: 401/403, field-level 400 without write, 201, and PostgreSQL NOT NULL constraint.");
"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("application", type=Path)
    source = parser.parse_args().application.resolve(strict=True)
    contract = json.loads((source / "reports/openapi.json").read_text())
    assert set(contract["paths"]["/api/templates"]) == {"get", "post"}
    assert set(contract["components"]["schemas"]["CreateTemplateRequest"]["required"]) == {"name", "version"}
    assert contract["paths"]["/api/templates"]["post"]["security"]
    program = PROGRAM.replace("Forge_template_catalogDbContext", "Forge_template_validationDbContext")
    program = "using System.Net.Http.Json;\n" + program
    program = program.replace('or "wrong-workspace"))', 'or "wrong-workspace" or "editor"))')
    program = program.replace('mode == "wrong-role" ? "Editor" : "Viewer"',
                              'mode is "editor" or "wrong-workspace" ? "Editor" : mode == "wrong-role" ? "Other" : "Viewer"')
    marker = "sealed class ProbeAuth("
    assert program.count(marker) == 1
    program = program.replace(marker, PROBE + "\n" + marker)
    with tempfile.TemporaryDirectory(prefix="bf-validation-probe-") as directory:
        root = Path(directory)
        shutil.copytree(source, root / "app")
        probe = root / "probe"
        probe.mkdir()
        app_reference = '    <ProjectReference Include="../app/src/App.Application/App.Application.csproj" />'
        project = PROJECT.replace("    <Compile Include=", app_reference + "\n    <Compile Include=", 1)
        (probe / "CatalogProbe.csproj").write_text(project)
        (probe / "Program.cs").write_text(program)
        subprocess.run(["dotnet", "run", "--project", str(probe / "CatalogProbe.csproj"),
                        "--configuration", "Release"], cwd=probe, check=True, timeout=180)


if __name__ == "__main__":
    main()
