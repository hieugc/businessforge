#!/usr/bin/env python3
"""Exercise emitted detail/PUT validation and atomic ETags on disposable PostgreSQL."""
import argparse
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from template_catalog_runtime_smoke import PROGRAM, PROJECT

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from generate_application import generate


UPDATE_PROBE = """
const string detailPath = "/api/templates/00000000-0000-4000-8000-000000004002";
async Task<HttpResponseMessage> Edit(string? actor, string? tag, object payload)
{
    using var request = new HttpRequestMessage(HttpMethod.Put, detailPath);
    if (actor is not null) request.Headers.Add("X-Probe-Auth", actor);
    if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
    request.Content = JsonContent.Create(payload);
    return await client.SendAsync(request);
}
async Task<HttpResponseMessage> GetDetail()
{
    using var request = new HttpRequestMessage(HttpMethod.Get, detailPath);
    request.Headers.Add("X-Probe-Auth", "editor");
    return await client.SendAsync(request);
}
using var initial = await GetDetail();
var etag = initial.Headers.ETag?.Tag;
Check(initial.StatusCode == HttpStatusCode.OK && etag is not null && !initial.Headers.ETag!.IsWeak,
    "Detail GET needs a strong ETag");
using (var anonymousEdit = await Edit(null, etag, new {name="Unauthorized", version="1.0.0"}))
    Check(anonymousEdit.StatusCode == HttpStatusCode.Unauthorized, "Anonymous PUT must return 401");
using (var viewerEdit = await Edit("viewer", etag, new {name="Unauthorized", version="1.0.0"}))
    Check(viewerEdit.StatusCode == HttpStatusCode.Forbidden, "Viewer PUT must return 403");
using (var otherWorkspace = await Edit("wrong-workspace", etag, new {name="Unauthorized", version="1.0.0"}))
    Check(otherWorkspace.StatusCode == HttpStatusCode.Forbidden, "Other workspace must return 403");
using (var missingTag = await Edit("editor", null, new {name="No precondition", version="1.0.0"}))
    Check((int)missingTag.StatusCode == 428, "PUT without If-Match must return 428");
using (var wildcard = await Edit("editor", "*", new {name="Wildcard", version="1.0.0"}))
    Check(wildcard.StatusCode == HttpStatusCode.PreconditionFailed, "Wildcard must not bypass optimistic update");
using (var invalid = await Edit("editor", etag, new {name="   ", version="1.0.0"}))
    Check(invalid.StatusCode == HttpStatusCode.BadRequest, "Blank name must return 400");
using (var stillInitial = await GetDetail())
    Check(stillInitial.Headers.ETag?.Tag == etag, "Rejected updates changed the record");
var concurrent = await Task.WhenAll(
    Edit("editor", etag, new {name="Concurrent A", version="2.0.0"}),
    Edit("editor", etag, new {name="Concurrent B", version="2.0.0"}));
try
{
    Check(concurrent.Count(result => result.StatusCode == HttpStatusCode.OK) == 1, "Only one concurrent PUT may win");
    Check(concurrent.Count(result => result.StatusCode == HttpStatusCode.PreconditionFailed) == 1, "One PUT must report a stale ETag");
    var winner = concurrent.Single(result => result.StatusCode == HttpStatusCode.OK);
    using var winnerBody = JsonDocument.Parse(await winner.Content.ReadAsStringAsync());
    using var final = await GetDetail();
    using var finalBody = JsonDocument.Parse(await final.Content.ReadAsStringAsync());
    Check(finalBody.RootElement.GetProperty("name").GetString() == winnerBody.RootElement.GetProperty("name").GetString(),
        "Read did not reflect confirmed winner");
    Check(final.Headers.ETag?.Tag == winner.Headers.ETag?.Tag && final.Headers.ETag?.Tag != etag,
        "Updated ETag must match subsequent reads and differ from old ETag");
}
finally
{
    foreach (var result in concurrent) result.Dispose();
}
Console.WriteLine("PASS: generated detail/PUT auth and validation; exactly one concurrent write and one 412.");
"""


def verify(source, probe_code=UPDATE_PROBE, *, expect_delete=False):
    contract = json.loads((source / "reports/openapi.json").read_text())
    detail = contract["paths"]["/api/templates/{templateId}"]
    assert ({"get", "put", "delete"} if expect_delete else {"get", "put"}) == set(detail)
    assert "ETag" in detail["get"]["responses"]["200"]["headers"]
    assert any(p["name"] == "If-Match" and p["required"] for p in detail["put"]["parameters"])
    program = "using System.Net.Http.Json;\n" + PROGRAM.replace(
        "Forge_template_catalogDbContext", "Forge_template_validationDbContext")
    program = program.replace('or "wrong-workspace"))', 'or "wrong-workspace" or "editor"))')
    program = program.replace('mode == "wrong-role" ? "Editor" : "Viewer"',
                              'mode is "editor" or "wrong-workspace" ? "Editor" : mode == "wrong-role" ? "Other" : "Viewer"')
    marker = "sealed class ProbeAuth("
    assert program.count(marker) == 1
    program = program.replace(marker, probe_code + "\n" + marker)
    with tempfile.TemporaryDirectory(prefix="bf-template-edit-smoke-") as directory:
        root = Path(directory).resolve()
        shutil.copytree(source, root / "app", ignore=shutil.ignore_patterns("bin", "obj", "node_modules"))
        probe = root / "probe"
        probe.mkdir()
        ref = '    <ProjectReference Include="../app/src/App.Application/App.Application.csproj" />'
        project = PROJECT.replace("    <Compile Include=", ref + "\n    <Compile Include=", 1)
        (probe / "CatalogProbe.csproj").write_text(project)
        (probe / "Program.cs").write_text(program)
        subprocess.run(["dotnet", "run", "--project", str(probe / "CatalogProbe.csproj"), "-c", "Release"],
                       cwd=probe, check=True, timeout=180)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("application", type=Path, nargs="?")
    source = parser.parse_args().application
    if source is not None:
        verify(source.resolve(strict=True))
        return
    with tempfile.TemporaryDirectory(prefix="bf-generate-edit-pilot-") as directory:
        target = Path(directory).resolve() / "app"
        generate(ROOT / "business/internal/forge_template_validation.json", target)
        verify(target)


if __name__ == "__main__":
    main()
