#!/usr/bin/env python3
"""Exercise generated write validation with a declared unique string field."""
import json
import tempfile
from pathlib import Path

from template_update_smoke import ROOT, generate, verify


PROBE = """
async Task<HttpResponseMessage> Create(object payload)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "/api/templates");
    request.Headers.Add("X-Probe-Auth", "editor");
    request.Content = JsonContent.Create(payload);
    return await client.SendAsync(request);
}

async Task AssertValidation(HttpResponseMessage response, IReadOnlyDictionary<string, string> expected)
{
    Check(response.StatusCode == HttpStatusCode.BadRequest, "Expected 400 validation problem");
    using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    var errors = problem.RootElement.GetProperty("errors");
    var codes = problem.RootElement.GetProperty("errorCodes");
    Check(errors.EnumerateObject().Count() == expected.Count && codes.EnumerateObject().Count() == expected.Count,
        "Validation problem did not contain the expected number of field errors");
    foreach (var (field, code) in expected)
    {
        Check(errors.GetProperty(field).GetArrayLength() == 1, "Expected one error for " + field);
        Check(codes.GetProperty(field).EnumerateArray().Single().GetString() == code, "Unexpected code for " + field);
    }
}

using (var invalid = await Create(new { name=" ", version="" }))
    await AssertValidation(invalid, new Dictionary<string, string>
    {
        ["name"]="Template_Name_REQUIRED", ["version"]="Template_Version_REQUIRED"
    });

const string uniqueValue = "Exactly once";
var duplicates = await Task.WhenAll(
    Create(new { name=uniqueValue, version="1.0.0" }),
    Create(new { name=uniqueValue, version="1.0.0" }));
try
{
    Check(duplicates.Count(response => response.StatusCode == HttpStatusCode.Created) == 1,
        "Exactly one simultaneous duplicate may be stored");
    var duplicateError = duplicates.Single(response => response.StatusCode != HttpStatusCode.Created);
    await AssertValidation(duplicateError, new Dictionary<string, string> { ["name"]="Template_Name_DUPLICATE" });
}
finally
{
    foreach (var duplicate in duplicates) duplicate.Dispose();
}

const string detail = "/api/templates/00000000-0000-4000-8000-000000004002";
using (var get = new HttpRequestMessage(HttpMethod.Get, detail))
{
    get.Headers.Add("X-Probe-Auth", "editor");
    using var initial = await client.SendAsync(get);
    Check(initial.IsSuccessStatusCode && initial.Headers.ETag is not null, "Expected the seeded record and ETag");
    using var edit = new HttpRequestMessage(HttpMethod.Put, detail);
    edit.Headers.Add("X-Probe-Auth", "editor");
    edit.Headers.IfMatch.Add(initial.Headers.ETag!);
    edit.Content = JsonContent.Create(new { name=uniqueValue, version="1.0.0" });
    using var updated = await client.SendAsync(edit);
    await AssertValidation(updated, new Dictionary<string, string> { ["name"]="Template_Name_DUPLICATE" });
}
using (var after = await Read("editor"))
{
    using var body = JsonDocument.Parse(await after.Content.ReadAsStringAsync());
    var persisted = body.RootElement.GetProperty("items").EnumerateArray().ToArray();
    Check(persisted.Length == 2 && persisted.Count(row => row.GetProperty("name").GetString() == uniqueValue) == 1,
        "Invalid or conflicting requests changed persisted rows");
    Check(persisted.Any(row => row.GetProperty("name").GetString() == "Read-only lookup"),
        "Conflicting update corrupted the prior record");
}
Console.WriteLine("PASS: two stable required-field errors, concurrent PostgreSQL duplicate, PUT duplicate, no invalid writes.");
"""


def main():
    manifest = json.loads((ROOT / "business/internal/forge_template_validation.json").read_text())
    entity = next(entity for entity in manifest["entities"] if entity["name"] == "Template")
    next(field for field in entity["fields"] if field["name"] == "Name")["unique"] = True
    with tempfile.TemporaryDirectory(prefix="bf-unique-validation-") as directory:
        root = Path(directory).resolve()
        definition = root / "forge_template_validation.json"
        definition.write_text(json.dumps(manifest))
        # Generate the tested EF and HTTP contracts from the same canonical inputs.
        application = generate(definition, root / "app",
                               seed_fixture=ROOT / "business/fixtures/forge_template_validation.json")
        verify(Path(application), PROBE)


if __name__ == "__main__":
    main()
