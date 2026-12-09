#!/usr/bin/env python3
"""Verify explicit workspace DELETE with the same ETag as the generated detail GET."""
import json
import tempfile
from pathlib import Path

from template_update_smoke import ROOT, generate, verify

PROBE = r"""
const string detailPath = "/api/templates/00000000-0000-4000-8000-000000004002";
async Task<HttpResponseMessage> Send(HttpMethod method, string? actor, string? tag = null)
{
    using var request = new HttpRequestMessage(method, detailPath);
    if (actor is not null) request.Headers.Add("X-Probe-Auth", actor);
    if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
    return await client.SendAsync(request);
}

using var initial = await Send(HttpMethod.Get, "editor");
var tag = initial.Headers.ETag?.Tag ?? throw new InvalidOperationException("Missing strong ETag");
using (var anonymousDelete = await Send(HttpMethod.Delete, null, tag))
    Check(anonymousDelete.StatusCode == HttpStatusCode.Unauthorized, "Anonymous DELETE was not rejected");
using (var viewerDelete = await Send(HttpMethod.Delete, "viewer", tag))
    Check(viewerDelete.StatusCode == HttpStatusCode.Forbidden, "Read permission granted delete");
using (var foreign = await Send(HttpMethod.Delete, "wrong-workspace", tag))
    Check(foreign.StatusCode == HttpStatusCode.Forbidden, "Foreign workspace could delete");
using (var absent = await Send(HttpMethod.Delete, "editor"))
    Check((int)absent.StatusCode == 428, "Missing If-Match did not reject");
using (var stale = await Send(HttpMethod.Delete, "editor", "\"stale\""))
    Check(stale.StatusCode == HttpStatusCode.PreconditionFailed, "Stale ETag did not reject");
using (var still = await Send(HttpMethod.Get, "editor"))
    Check(still.StatusCode == HttpStatusCode.OK && still.Headers.ETag?.Tag == tag, "Rejected DELETE changed the entity");
var race = await Task.WhenAll(Send(HttpMethod.Delete, "editor", tag), Send(HttpMethod.Delete, "editor", tag));
try
{
    Check(race.Count(r => r.StatusCode == HttpStatusCode.NoContent) == 1, "Exactly one DELETE may commit");
    Check(race.Any(r => r.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.PreconditionFailed),
        "Losing DELETE must not succeed");
}
finally
{
    foreach (var item in race) item.Dispose();
}
using (var after = await Send(HttpMethod.Get, "editor"))
    Check(after.StatusCode == HttpStatusCode.NotFound, "Deleted record is still visible");
Console.WriteLine("PASS: generated DELETE explicit grant, isolated workspace, ETag and one commit on PostgreSQL.");
"""


def main():
    manifest = json.loads((ROOT / "business/internal/forge_template_validation.json").read_text())
    update = next(item for item in manifest["features"] if item["id"] == "FORGE.TEMPLATES.UPDATE")
    delete_id = "FORGE.TEMPLATES.DELETE"
    manifest["features"].append({
        **update, "id": delete_id, "name": "DeleteTemplate", "input": update["input"][:1], "output": [],
        "api": {**update["api"], "method": "DELETE", "operationId": "forge_templates_delete"},
        "steps": ["authorize", "delete"],
    })
    manifest["grants"].append({"roleId": "Editor", "featureId": delete_id, "action": "Delete", "scopeKind": "workspace"})
    with tempfile.TemporaryDirectory(prefix="bf-generated-delete-") as directory:
        root = Path(directory).resolve()
        definition = root / "forge_template_validation.json"
        definition.write_text(json.dumps(manifest))
        output = generate(definition, root / "app", seed_fixture=ROOT / "business/fixtures/forge_template_validation.json")
        report = json.loads((output / "reports/openapi.json").read_text())
        operation = report["paths"]["/api/templates/{templateId}"]["delete"]
        assert any(p["name"] == "If-Match" and p["required"] for p in operation["parameters"])
        assert "204" in operation["responses"]
        verify(output, PROBE, expect_delete=True)


if __name__ == "__main__":
    main()
