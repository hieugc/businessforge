using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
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

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new { username = "admin", password = "AdminPass123!" });
        loginResp.EnsureSuccessStatusCode();
        var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var accessToken = loginJson.GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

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
}
