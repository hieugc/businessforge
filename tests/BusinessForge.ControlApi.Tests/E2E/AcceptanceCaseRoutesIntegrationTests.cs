using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Application.Features.Projects;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.Extensions.DependencyInjection;

namespace BusinessForge.ControlApi.Tests.E2E;

public sealed partial class GenerationJobRoutesIntegrationTests
{
    [Fact]
    public async Task Acceptance_case_uses_immutable_expectation_with_explicit_repin_and_isolated_permissions()
    {
        var projects = _factory.Services.GetRequiredService<ProjectRegistry>();
        await projects.CreateAsync(_workspaceId, new CreateProjectRequest("crm", "CRM", null));
        var root = await CommitCaseRevisionAsync(null, await File.ReadAllTextAsync(ScenarioManifestPath()));
        var oldPath = $"/api/projects/crm/revisions/{root.Id}/acceptance-cases/converted-assignment";
        var draft = new ScenarioDraft("converted-assignment", "CRM.LEADS.ASSIGN", [], Json(""" "Converted" """),
            Json("""{"lead-id":"11111111-1111-4111-8111-111111111111","owner-id":"22222222-2222-4222-8222-222222222222"}"""),
            Json("""{"state":"Converted","errorCode":"LEAD_TERMINAL"}"""), [], "fixture-only", "CRM.LEADS.LIFECYCLE");
        object Save(ProjectRevision revision, ScenarioDraft value) => new { manifestSha256 = revision.Digest, draft = value };
        Assert.Equal(HttpStatusCode.NotFound, (await _editor.PostAsJsonAsync(oldPath + "/run", new { fixtures = new { } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _viewer.PutAsJsonAsync(oldPath, Save(root, draft))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _editor.PutAsJsonAsync(oldPath,
            Save(root, draft with { WorkflowId = "NOT_A_WORKFLOW" }))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _editor.PutAsJsonAsync(oldPath, Save(root, draft))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _editor.PutAsJsonAsync(oldPath, Save(root, draft))).StatusCode);
        using var foreign = ClientFor(_otherEditorId!, _otherWorkspaceId, Role.Editor);
        Assert.Equal(HttpStatusCode.NotFound, (await foreign.GetAsync(oldPath)).StatusCode);

        var original = await RunCaseAsync(oldPath);
        Assert.Equal("passed", original.GetProperty("status").GetString());
        Assert.Equal("LEAD_TERMINAL", original.GetProperty("trace")[0].GetProperty("actual").GetProperty("errorCode").GetString());

        var modified = JsonNode.Parse(root.CanonicalSnapshot)!;
        modified["workflows"]![0]!["states"]![2]!["terminalErrorCode"] = "LEAD_NOW_CLOSED";
        var minimum = modified["rules"]![0]!.AsObject();
        minimum["kind"] = "custom";
        minimum["fixtureId"] = "amount-fixture";
        minimum.Remove("operand");
        minimum.Remove("examples");
        var head = await CommitCaseRevisionAsync(root.Id, modified.ToJsonString());
        Assert.Equal("passed", (await RunCaseAsync(oldPath)).GetProperty("status").GetString());
        var newPath = $"/api/projects/crm/revisions/{head.Id}/acceptance-cases/converted-assignment";
        Assert.Equal(HttpStatusCode.NotFound, (await _editor.GetAsync(newPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _editor.PutAsJsonAsync(newPath, Save(root, draft))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _editor.PutAsJsonAsync(newPath, Save(head, draft))).StatusCode);
        var repinned = await RunCaseAsync(newPath);
        Assert.Equal("failed", repinned.GetProperty("status").GetString());
        var comparison = repinned.GetProperty("trace")[0];
        Assert.Equal("LEAD_TERMINAL", comparison.GetProperty("expected").GetProperty("errorCode").GetString());
        Assert.Equal("LEAD_NOW_CLOSED", comparison.GetProperty("actual").GetProperty("errorCode").GetString());
        var saved = await _editor.GetFromJsonAsync<VersionedAcceptanceCase>(newPath);
        Assert.NotNull(saved);
        Assert.Equal(head.Id, saved.Revision.RevisionId);
        Assert.Equal(HttpStatusCode.Conflict, (await _editor.PutAsJsonAsync(newPath, Save(head, draft with
        {
            Expected = Json("""{"state":"Converted","errorCode":"LEAD_NOW_CLOSED"}""")
        }))).StatusCode);

        var fixturePath = $"/api/projects/crm/revisions/{head.Id}/acceptance-cases/minimum-with-fixture";
        var fixture = new ScenarioDraft("minimum-with-fixture", "CRM.LEADS.ASSIGN", ["LEAD_AMOUNT_MIN"], Json("{}"),
            Json("""{"lead-amount":-1}"""), Json("""{"LEAD_AMOUNT_MIN":"AMOUNT_MIN"}"""),
            ["amount-fixture"], "fixture-only");
        Assert.Equal(HttpStatusCode.OK, (await _editor.PutAsJsonAsync(fixturePath, Save(head, fixture))).StatusCode);
        Assert.Equal("unsupported", (await RunCaseAsync(fixturePath)).GetProperty("status").GetString());
        var supplied = new Dictionary<string, JsonElement> { ["amount-fixture"] = Json("""{"given":-1,"valid":false}""") };
        Assert.Equal("passed", (await RunCaseAsync(fixturePath, supplied)).GetProperty("status").GetString());
    }

    private async Task<ProjectRevision> CommitCaseRevisionAsync(Guid? parent, string source)
    {
        using var response = await _editor.PostAsJsonAsync("/api/projects/crm/revisions",
            new CommitProjectRevisionRequest(parent, source, Digest(source)));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ProjectRevision>())!;
    }

    private async Task<JsonElement> RunCaseAsync(string path, Dictionary<string, JsonElement>? fixtures = null)
    {
        using var response = await _editor.PostAsJsonAsync(path + "/run", new { fixtures = fixtures ?? [] });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static JsonElement Json(string source) => JsonSerializer.Deserialize<JsonElement>(source);

    private static string ScenarioManifestPath()
    {
        for (var current = new DirectoryInfo(AppContext.BaseDirectory); current is not null; current = current.Parent)
        {
            var path = Path.Combine(current.FullName, "business", "projects", "crm.json");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("The canonical CRM scenario fixture is missing.");
    }
}
