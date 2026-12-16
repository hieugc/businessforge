using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class FlowEndpointsTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;

    public FlowEndpointsTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-flowtests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration((_, cfg) =>
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Identity:Jwt:SecretKey"] = TestSecret,
                    ["BootstrapAdmin:Username"] = "admin",
                    ["BootstrapAdmin:Password"] = "AdminPass123!",
                    ["BootstrapAdmin:WorkspaceName"] = "Default"
                })));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
    }

    [Fact]
    public async Task ValidateAndSimulate_RequireAuthentication_AndReturnTraceForValidFlow()
    {
        using var client = _factory.CreateClient();
        var payload = new
        {
            nodes = new object[]
            {
                new { id = "node-start", kind = "Start", label = "Start", condition = (string?)null },
                new { id = "node-if-2", kind = "If", label = "Check", condition = "isQualified" },
                new { id = "node-end-3", kind = "End", label = "Approved", condition = (string?)null },
                new { id = "node-end-4", kind = "End", label = "Rejected", condition = (string?)null }
            },
            edges = new object[]
            {
                new { id = "e1", source = "node-start", target = "node-if-2", branch = (string?)null },
                new { id = "e2", source = "node-if-2", target = "node-end-3", branch = "true" },
                new { id = "e3", source = "node-if-2", target = "node-end-4", branch = "false" }
            },
            input = new Dictionary<string, object?> { ["isQualified"] = true }
        };

        var unauth = await client.PostAsJsonAsync("/api/projects/crm/flows/validate", payload);
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        await AuthenticateAsync(client, "admin");
        await CreateProjectAsync(client, "crm");

        var validateResp = await client.PostAsJsonAsync("/api/projects/crm/flows/validate", payload);
        Assert.Equal(HttpStatusCode.OK, validateResp.StatusCode);

        var simResp = await client.PostAsJsonAsync("/api/projects/crm/flows/simulate", payload);
        Assert.Equal(HttpStatusCode.OK, simResp.StatusCode);
        var simJson = await simResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Completed", simJson.GetProperty("status").GetString());
        Assert.Equal("true", simJson.GetProperty("branchTaken").GetString());

        var exprPayload = new
        {
            nodes = new object[]
            {
                new { id = "node-start", kind = "Start", label = "Start", condition = (string?)null },
                new { id = "node-if-2", kind = "If", label = "Check Amount", condition = "TongTien > 10000000" },
                new { id = "node-end-3", kind = "End", label = "High", condition = (string?)null },
                new { id = "node-end-4", kind = "End", label = "Normal", condition = (string?)null }
            },
            edges = new object[]
            {
                new { id = "e1", source = "node-start", target = "node-if-2", branch = (string?)null },
                new { id = "e2", source = "node-if-2", target = "node-end-3", branch = "true" },
                new { id = "e3", source = "node-if-2", target = "node-end-4", branch = "false" }
            },
            input = new Dictionary<string, object?> { ["TongTien"] = 15000000 }
        };
        var exprResp = await client.PostAsJsonAsync("/api/projects/crm/flows/simulate", exprPayload);
        Assert.Equal(HttpStatusCode.OK, exprResp.StatusCode);
        var exprJson = await exprResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("true", exprJson.GetProperty("branchTaken").GetString());
    }

    [Theory]
    [InlineData("validate")]
    [InlineData("simulate")]
    public async Task Draft_routes_require_an_existing_project_in_the_callers_workspace(string operation)
    {
        using var owner = _factory.CreateClient();
        using var editor = _factory.CreateClient();
        using var viewer = _factory.CreateClient();
        await AuthenticateAsync(owner, "admin");
        await CreateProjectAsync(owner, "owner-project");
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var other = Guid.NewGuid();
        Assert.True((await identity.CreateUserAsync("other-editor", "AdminPass123!", other, Role.Editor, default)).Result.Succeeded);
        Assert.True((await identity.CreateUserAsync("other-viewer", "AdminPass123!", other, Role.Viewer, default)).Result.Succeeded);
        await AuthenticateAsync(editor, "other-editor");
        await AuthenticateAsync(viewer, "other-viewer");
        await CreateProjectAsync(editor, "editor-project");

        var draft = new
        {
            nodes = new[] { new { id = "start", kind = "Start", label = "Start" }, new { id = "end", kind = "End", label = "End" } },
            edges = new[] { new { id = "finish", source = "start", target = "end" } }
        };
        Task<HttpResponseMessage> Send(HttpClient client, string project) =>
            client.PostAsJsonAsync($"/api/projects/{project}/flows/{operation}", draft);

        Assert.Equal(HttpStatusCode.OK, (await Send(owner, "owner-project")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(editor, "editor-project")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(viewer, "editor-project")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(editor, "owner-project")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(editor, "unknown-project")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(editor, "Invalid-Slug")).StatusCode);
    }

    private static async Task AuthenticateAsync(HttpClient client, string username)
    {
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { username, password = "AdminPass123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
    }

    private static async Task CreateProjectAsync(HttpClient client, string slug)
    {
        using var response = await client.PostAsJsonAsync("/api/projects", new { slug, name = slug });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
