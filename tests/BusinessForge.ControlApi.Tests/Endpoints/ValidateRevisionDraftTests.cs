using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
            var headAfter = await editor.GetFromJsonAsync<ProjectRevision>(Path + "/head");
            Assert.Equal(before.Id, headAfter!.Id);
            Assert.Equal(before.Digest, headAfter.Digest);
            Assert.Equal(before.CanonicalSnapshot, headAfter.CanonicalSnapshot);
            Assert.Equal(1, await metadata.ProjectRevisions.CountAsync());
        }
        finally
        {
            Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", previousRoot);
            Environment.SetEnvironmentVariable("JWT_SECRET", previousSecret);
            Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", previousMetadata);
            root.Delete(recursive: true);
        }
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
