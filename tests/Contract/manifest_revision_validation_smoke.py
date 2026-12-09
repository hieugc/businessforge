#!/usr/bin/env python3
"""Publish a tiny consumer and exercise the embedded ModelGen revision validation facade."""
import subprocess
import tempfile
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[2]
MODEL_GEN = ROOT / "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj"
PROGRAM = r'''
using BusinessForge.ModelGen.Compilation;
using System.Text.Json.Nodes;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static string Draft(string projectId, string fields) =>
    $$"""{"schemaVersion":"1.0","project":"{{projectId}}","entities":[{"name":"Ticket","fields":{{fields}}}]}""";
const string fields = """[{"name":"Id","type":"uuid","required":true}]""";
var appSchema = typeof(ManifestRevisionValidation).Assembly
    .GetManifestResourceStream("BusinessForge.ModelGen.ProjectManifestV1")
    ?? throw new Exception("No canonical schema in deployed assembly");
using (appSchema)
using (var hash = System.Security.Cryptography.SHA256.Create())
    Check(Convert.ToHexString(hash.ComputeHash(appSchema)) == args[0], "Embedded schema differs from source");

foreach (var id in new[] { "crm", "customer-help", "24crm", "namespace" })
    Check((await ManifestRevisionValidation.ValidateAsync(id, Draft(id, fields))).Count == 0,
        "Expected valid raw project " + id);

var mismatch = await ManifestRevisionValidation.ValidateAsync("customer-help", Draft("crm", fields));
Check(mismatch.Single().Code == "MANIFEST_PROJECT_MISMATCH", "Projected names cannot bypass identity checks");
var duplicate = await ManifestRevisionValidation.ValidateAsync("crm",
    """{"schemaVersion":"1.0","project":"wrong","project":"crm","entities":[]}""");
Check(duplicate.Single().Code == "MANIFEST_DUPLICATE_PROPERTY", "Ambiguous identity accepted");
var schema = await ManifestRevisionValidation.ValidateAsync("customer-help",
    """{"schemaVersion":"1.0","project":"customer-help"}""");
Check(schema.Any(item => item.Code.StartsWith("MANIFEST_SCHEMA_")), "Required entities missing");
var semantics = await ManifestRevisionValidation.ValidateAsync("customer-help",
    Draft("customer-help", """[{"name":"Id","type":"unknown","required":true}]"""));
Check(semantics.Single().Code == "MANIFEST_SEMANTICS" &&
      semantics.Single().Message.Contains("Unknown field type") &&
      semantics.Single().Message.Contains("customer-help") &&
      !semantics.Single().Message.Contains("revision_validation"), "Expected real binder diagnostics");
var malformed = await ManifestRevisionValidation.ValidateAsync("crm", "{");
Check(malformed.Single().Code == "MANIFEST_JSON", "Malformed JSON should be rejected");
var cancelled = new CancellationToken(true);
try
{
    await ManifestRevisionValidation.ValidateAsync("crm", Draft("crm", fields), cancelled);
    throw new Exception("Cancellation was ignored");
}
catch (OperationCanceledException) {}
const string permissions = """
{
  "schemaVersion":"1.0",
  "project":"customer-help",
  "entities":[{"name":"Ticket","fields":[
    {"name":"Id","type":"uuid","required":true},
    {"id":"ticket-owner","name":"OwnerId","type":"uuid","required":true}
  ]}],
  "features":[{
    "id":"HELP.TICKET.LIST","name":"ListTickets","entityId":"Ticket","kind":"query",
    "implementation":"generated","input":[],
    "output":{"id":"ticket-list","name":"Tickets","typeRef":"Ticket","required":true,"collection":true},
    "api":{"method":"GET","path":"/api/tickets","operationId":"help_ticket_list"},
    "steps":["authorize","query"]
  }],
  "roles":[{"id":"Viewer","parents":[]},{"id":"Editor","parents":["Viewer"]}],
  "grants":[{"roleId":"Viewer","featureId":"HELP.TICKET.LIST","action":"List","scopeKind":"workspace"}]
}
""";
var owner = JsonNode.Parse(permissions)!;
owner["grants"]![0]!["scopeKind"] = "owner";
owner["grants"]![0]!["scopeFieldId"] = "ticket-owner";
var narrowed = await ManifestPermissionReview.CompareAsync("customer-help", permissions, owner.ToJsonString());
Check(narrowed.Diagnostics.Count == 0, "Expected permission review without diagnostics");
Check(narrowed.Changes.Select(change => change.RoleId).SequenceEqual(new[] {"Editor", "Viewer"}),
      "Canonical binder must propagate a scope change to inherited Editor and sort rows");
Check(narrowed.Changes.All(change => change.Kind == "ScopeChanged" && change.FeatureId == "HELP.TICKET.LIST" &&
    change.Action == "List" && change.Before == new ManifestPermissionScope("workspace", null) &&
    change.After == new ManifestPermissionScope("owner", "ticket-owner")),
    "Unexpected scope delta");
var firstRevision = await ManifestPermissionReview.CompareAsync("customer-help", null, permissions);
Check(firstRevision.Changes.Count == 2 && firstRevision.Changes.All(change => change.Kind == "Added" &&
      change.Before is null), "No parent means deny-by-default for both roles");
var noGrant = JsonNode.Parse(permissions)!;
noGrant["grants"] = new JsonArray();
var removed = await ManifestPermissionReview.CompareAsync("customer-help", permissions, noGrant.ToJsonString());
Check(removed.Changes.Count == 2 && removed.Changes.All(change => change.Kind == "Removed" && change.After is null),
      "Removing a direct grant also removes its inherited effective right");
var reparented = JsonNode.Parse(permissions)!;
reparented["roles"]![1]!["parents"] = new JsonArray();
var duplicatedGrant = reparented["grants"]![0]!.DeepClone();
duplicatedGrant["roleId"] = "Editor";
reparented["grants"]!.AsArray().Add(duplicatedGrant);
var unchanged = await ManifestPermissionReview.CompareAsync("customer-help", permissions, reparented.ToJsonString());
Check(unchanged.Diagnostics.Count == 0 && unchanged.Changes.Count == 0,
      "Direct vs inherited spelling must not invent an effective access change");
var invalidRole = JsonNode.Parse(permissions)!;
invalidRole["roles"]![1]!["parents"] = new JsonArray("missing");
var rejectedReview = await ManifestPermissionReview.CompareAsync("customer-help", "{", invalidRole.ToJsonString());
Check(rejectedReview.Changes.Count == 0 && rejectedReview.Diagnostics.Select(item => item.Snapshot)
      .SequenceEqual(new[] {"parent", "revision"}) &&
      rejectedReview.Diagnostics.Any(item => item.Code == "MANIFEST_SEMANTICS"),
      "No partial permission delta if either stored revision cannot be evaluated");
Console.WriteLine("PASS: published ModelGen facade validates literal identities, canonical schema business semantics and effective permission deltas");
'''


def main():
    import hashlib

    schema = ROOT / "business/schema/project-manifest-v1.schema.json"
    digest = hashlib.sha256(schema.read_bytes()).hexdigest().upper()
    with tempfile.TemporaryDirectory(prefix="bf-manifest-revision-validation-") as workspace:
        root = Path(workspace)
        project = root / "ManifestValidationProbe.csproj"
        project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="{escape(str(MODEL_GEN))}" /></ItemGroup>
</Project>""", encoding="utf-8")
        (root / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        staging = root / "publish"
        subprocess.run(["dotnet", "publish", str(project), "--configuration", "Release",
                        "--output", str(staging)], cwd=ROOT, check=True, timeout=120)
        subprocess.run(["dotnet", str(staging / "ManifestValidationProbe.dll"), digest],
                       cwd=staging, check=True, timeout=30)


if __name__ == "__main__":
    main()
