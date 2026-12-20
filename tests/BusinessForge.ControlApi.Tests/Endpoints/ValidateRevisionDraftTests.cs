using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.Endpoints;

[Collection("MetadataEnv")]
public sealed class ValidateRevisionDraftTests
{
    private const string Slug = "revision-validation";
    private const string Path = "/api/projects/" + Slug + "/revisions";
    private const string Password = "DraftValidationFixture!123";
    private const string Snapshot = """
        {"schemaVersion":"1.0","project":"revision-validation","entities":[{"name":"Lead","fields":[{"name":"Id","type":"uuid","required":true}]}]}
        """;

    [Fact]
    public async Task ValidateDraft_IsReadOnlyAndChecksRoleWorkspaceDigestAndBase()
    {
        await using var db = new PostgreSqlBuilder("postgres:17-alpine").WithPassword(Guid.NewGuid().ToString("N")).Build();
        await db.StartAsync();
        var previousRoot = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT");
        var previousSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
        var previousMetadata = Environment.GetEnvironmentVariable("ConnectionStrings__Metadata");
        var root = Directory.CreateTempSubdirectory("bf-validate-draft-");
        var workspace = Guid.NewGuid();
        try
        {
            Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", root.FullName);
            Environment.SetEnvironmentVariable("JWT_SECRET", "validate-draft-test-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", db.GetConnectionString());
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Metadata"] = db.GetConnectionString(),
                        ["BootstrapAdmin:Username"] = "validate-draft-admin",
                        ["BootstrapAdmin:Password"] = Password,
                        ["BootstrapAdmin:WorkspaceId"] = workspace.ToString(),
                        ["BootstrapAdmin:WorkspaceName"] = "Disposable validation"
                    })));
            await using var scope = factory.Services.CreateAsyncScope();
            var metadata = scope.ServiceProvider.GetRequiredService<MetadataDbContext>();
            await metadata.Database.MigrateAsync();
            using var anonymous = factory.CreateClient();
            using var editor = await ClientForAsync(factory, workspace, Role.Editor);
            using var viewer = await ClientForAsync(factory, workspace, Role.Viewer);
            using var otherEditor = await ClientForAsync(factory, Guid.NewGuid(), Role.Editor);

            var create = await editor.PostAsJsonAsync("/api/projects", new { name = "Draft Validation Test", slug = Slug });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var initial = Request(null, Snapshot);
            await AssertStatusAsync(anonymous, initial, HttpStatusCode.Unauthorized);
            await AssertStatusAsync(viewer, initial, HttpStatusCode.Forbidden);
            await AssertStatusAsync(otherEditor, initial, HttpStatusCode.NotFound);
            await AssertStatusAsync(editor, initial, HttpStatusCode.OK, status: "accepted");
            Assert.Equal(HttpStatusCode.NoContent, (await editor.GetAsync(Path + "/head")).StatusCode);
            Assert.Equal(0, await metadata.ProjectRevisions.CountAsync());

            using var committed = await editor.PostAsJsonAsync(Path, initial);
            Assert.Equal(HttpStatusCode.Created, committed.StatusCode);
            var before = await committed.Content.ReadFromJsonAsync<ProjectRevision>();
            Assert.NotNull(before);

            await AssertStatusAsync(editor, Request(before.Id, Snapshot), HttpStatusCode.OK, status: "accepted");
            await AssertStatusAsync(editor, initial, HttpStatusCode.Conflict, code: "REVISION_CONFLICT");
            await AssertStatusAsync(editor, Request(Guid.NewGuid(), Snapshot), HttpStatusCode.Conflict, code: "REVISION_CONFLICT");
            await AssertStatusAsync(editor, Request(before.Id, Snapshot) with { Digest = new string('0', 64) },
                HttpStatusCode.BadRequest, diagnostic: "REVISION_DIGEST_MISMATCH", diagnosticPath: "digest");
            await AssertStatusAsync(editor, Request(before.Id, "{not-json"), HttpStatusCode.BadRequest,
                diagnostic: "INVALID_MANIFEST", diagnosticPath: "canonicalSnapshot");

            var invalidType = Snapshot.Replace("\"uuid\"", "\"NonexistentType\"", StringComparison.Ordinal);
            await AssertStatusAsync(editor, Request(before.Id, invalidType), HttpStatusCode.UnprocessableEntity,
                code: "MANIFEST_SEMANTIC_INVALID", status: "rejected");
            await AssertUiDesignFieldReferencesAsync(editor, before.Id);
            var headAfter = await editor.GetFromJsonAsync<ProjectRevision>(Path + "/head");
            Assert.Equal(before.Id, headAfter!.Id);
            Assert.Equal(before.Digest, headAfter.Digest);
            Assert.Equal(before.CanonicalSnapshot, headAfter.CanonicalSnapshot);
            Assert.Equal(1, await metadata.ProjectRevisions.CountAsync());

            var flowSnapshot = JsonNode.Parse(Snapshot)!.AsObject();
            flowSnapshot["businessFlows"] = JsonNode.Parse("""
                [{
                    "id":"lead-review", "version":"1.0", "inputs":[],
                    "nodes":[{"id":"start", "operator":"start"}, {"id":"end", "operator":"end"}],
                    "edges":[{"id":"next", "from":"start", "to":"end", "branch":"next"}]
                }]
                """);
            var flow = Request(before.Id, flowSnapshot.ToJsonString());
            await AssertStatusAsync(editor, flow, HttpStatusCode.OK, status: "accepted");
            Assert.Equal(1, await metadata.ProjectRevisions.CountAsync());
            var invalidFlow = Request(before.Id, flow.CanonicalSnapshot.Replace("\"to\":\"end\"", "\"to\":\"missing\"", StringComparison.Ordinal));
            await AssertStatusAsync(editor, invalidFlow, HttpStatusCode.UnprocessableEntity,
                code: "MANIFEST_SEMANTIC_INVALID", status: "rejected");
            using var invalidCommit = await editor.PostAsJsonAsync(Path, invalidFlow);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidCommit.StatusCode);
            using var forbidden = await viewer.PostAsJsonAsync(Path, flow);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            using var foreign = await otherEditor.PostAsJsonAsync(Path, flow);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(1, await metadata.ProjectRevisions.CountAsync());

            using var savedFlow = await editor.PostAsJsonAsync(Path, flow);
            Assert.Equal(HttpStatusCode.Created, savedFlow.StatusCode);
            var newHead = await viewer.GetFromJsonAsync<ProjectRevision>(Path + "/head");
            Assert.NotNull(newHead);
            Assert.Equal(before.Id, newHead.ParentRevisionId);
            Assert.Equal(flow.Digest, newHead.Digest);
            Assert.Equal(flow.CanonicalSnapshot, newHead.CanonicalSnapshot);
            var storedFlow = await metadata.ProjectRevisions.AsNoTracking().SingleAsync(row => row.Id == newHead.Id);
            Assert.Equal(flow.CanonicalSnapshot, storedFlow.CanonicalSnapshot);
            using var staleFlow = await editor.PostAsJsonAsync(Path, flow);
            Assert.Equal(HttpStatusCode.Conflict, staleFlow.StatusCode);
            Assert.Equal(2, await metadata.ProjectRevisions.CountAsync());
        }
        finally
        {
            Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", previousRoot);
            Environment.SetEnvironmentVariable("JWT_SECRET", previousSecret);
            Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", previousMetadata);
            root.Delete(recursive: true);
        }
    }

    private static async Task AssertUiDesignFieldReferencesAsync(HttpClient editor, Guid baseId)
    {
        var manifest = JsonNode.Parse(Snapshot)!.AsObject();
        var lead = manifest["entities"]![0]!;
        lead["id"] = "lead-resource";
        lead["fields"]![0]!["id"] = "lead-identifier";
        manifest["uiDesign"] = JsonNode.Parse("""
            {
              "tableColumns": [{"id":"lead-id-column","resourceId":"lead-resource","fieldKey":"lead-identifier"}],
              "formFields": [{"id":"lead-id-field","resourceId":"Lead","fieldKey":"Id"}]
            }
            """);
        await AssertStatusAsync(editor, Request(baseId, manifest.ToJsonString()), HttpStatusCode.OK);

        var sameAlias = manifest.DeepClone();
        sameAlias["entities"]![0]!["id"] = "Lead";
        sameAlias["entities"]![0]!["fields"]![0]!["id"] = "Id";
        sameAlias["uiDesign"]!["tableColumns"]![0]!["resourceId"] = "Lead";
        sameAlias["uiDesign"]!["tableColumns"]![0]!["fieldKey"] = "Id";
        await AssertStatusAsync(editor, Request(baseId, sameAlias.ToJsonString()), HttpStatusCode.OK);

        var entities = (JsonArray)manifest["entities"]!;
        entities.Add(JsonNode.Parse("""
            {"id":"Lead","name":"Account","fields":[{"id":"account-identifier","name":"Id","type":"uuid","required":true}]}
            """));
        await AssertStatusAsync(editor, Request(baseId, manifest.ToJsonString()), HttpStatusCode.UnprocessableEntity,
            diagnostic: "UI_DESIGN_FIELD_REFERENCE_AMBIGUOUS", diagnosticPath: "#/uiDesign/formFields/0/resourceId");
        entities.RemoveAt(1);

        var fields = (JsonArray)lead["fields"]!;
        fields.Add(JsonNode.Parse("""{"id":"Id","name":"Email","type":"string","required":false}"""));
        await AssertStatusAsync(editor, Request(baseId, manifest.ToJsonString()), HttpStatusCode.UnprocessableEntity,
            diagnostic: "UI_DESIGN_FIELD_REFERENCE_AMBIGUOUS", diagnosticPath: "#/uiDesign/formFields/0/fieldKey");
        fields.RemoveAt(1);

        var column = manifest["uiDesign"]!["tableColumns"]![0]!;
        column["fieldKey"] = "removed-field";
        var broken = Request(baseId, manifest.ToJsonString());
        await AssertStatusAsync(editor, broken, HttpStatusCode.UnprocessableEntity,
            code: "MANIFEST_SEMANTIC_INVALID", diagnostic: "UI_DESIGN_FIELD_REFERENCE_MISSING",
            diagnosticPath: "#/uiDesign/tableColumns/0/fieldKey");
        using var rejectedCommit = await editor.PostAsJsonAsync(Path, broken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejectedCommit.StatusCode);

        column["fieldKey"] = "lead-identifier";
        manifest["uiDesign"]!["formFields"]![0]!["resourceId"] = "removed-resource";
        await AssertStatusAsync(editor, Request(baseId, manifest.ToJsonString()), HttpStatusCode.UnprocessableEntity,
            diagnostic: "UI_DESIGN_FIELD_REFERENCE_MISSING", diagnosticPath: "#/uiDesign/formFields/0/resourceId");
    }

    private static CommitProjectRevisionRequest Request(Guid? baseId, string snapshot) =>
        new(baseId, snapshot, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot))));

    private static async Task AssertStatusAsync(HttpClient client, CommitProjectRevisionRequest request, HttpStatusCode expected,
        string? code = null, string? status = null, string? diagnostic = null, string? diagnosticPath = null)
    {
        using var response = await client.PostAsJsonAsync(Path + "/validate", request);
        Assert.Equal(expected, response.StatusCode);
        if (code is null && status is null && diagnostic is null)
            return;
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (code is not null)
            Assert.Equal(code, payload.GetProperty("code").GetString());
        if (status is not null)
            Assert.Equal(status, payload.GetProperty("status").GetString());
        if (diagnostic is not null)
        {
            var item = Assert.Single(payload.GetProperty("diagnostics").EnumerateArray());
            Assert.Equal(diagnostic, item.GetProperty("code").GetString());
            Assert.Equal(diagnosticPath, item.GetProperty("path").GetString());
        }
    }

    private static async Task<HttpClient> ClientForAsync(WebApplicationFactory<Program> factory, Guid workspace, Role role)
    {
        var identity = factory.Services.GetRequiredService<IdentityService>();
        var (result, user) = await identity.CreateUserAsync("validate-" + Guid.NewGuid().ToString("N"),
            Password, workspace, role, default);
        Assert.True(result.Succeeded);
        var token = await factory.Services.GetRequiredService<TokenService>().GenerateTokenAsync(user!, default);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
