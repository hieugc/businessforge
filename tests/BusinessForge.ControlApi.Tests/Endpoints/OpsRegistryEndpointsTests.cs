using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class OpsRegistryEndpointsTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public OpsRegistryEndpointsTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-opsregistry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var config = new Dictionary<string, string?>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "OpsWorkspace",
        };

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(config)));

        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret)),
            SecurityAlgorithms.HmacSha256);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _factory.Dispose();
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, true);
        }
        return Task.CompletedTask;
    }

    private string CreateToken(string role, string userId)
    {
        var token = new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim("workspace_id", _workspaceId.ToString("D")),
                new Claim(ClaimTypes.Role, role),
                new Claim("role", role),
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task OpsRegistry_Enforces_Skills_Tools_MemoryConcurrency_And_AuditEvents()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var admin = (await identity.CreateUserAsync("ops-admin", "Pass123!", _workspaceId, Role.Admin, CancellationToken.None)).User!;
        var editor = (await identity.CreateUserAsync("ops-editor", "Pass123!", _workspaceId, Role.Editor, CancellationToken.None)).User!;
        var viewer = (await identity.CreateUserAsync("ops-viewer", "Pass123!", _workspaceId, Role.Viewer, CancellationToken.None)).User!;

        var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Admin", admin.Id));
        var editorClient = _factory.CreateClient();
        editorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Editor", editor.Id));
        var viewerClient = _factory.CreateClient();
        viewerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Viewer", viewer.Id));

        // AW-06: Skills CRUD + Viewer 403
        var viewerSkill = await viewerClient.PostAsJsonAsync("/api/agent/skills", new { skillKey = "s1", name = "S1", version = "1.0.0", description = "d", category = "c", enabled = true });
        viewerSkill.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var createSkill = await editorClient.PostAsJsonAsync("/api/agent/skills", new { skillKey = "triage-helper", name = "Triage Helper", version = "1.0.0", description = "Triage", category = "Pipeline", enabled = true });
        createSkill.StatusCode.Should().Be(HttpStatusCode.Created);

        // AW-07: Tools Admin CRUD + Editor 403
        var editorTool = await editorClient.PostAsJsonAsync("/api/operations/tools", new { toolName = "git_status", kind = "CLI", description = "Git status", schemaJson = "{}" });
        editorTool.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var createTool = await adminClient.PostAsJsonAsync("/api/operations/tools", new { toolName = "git_status", kind = "CLI", description = "Git status", schemaJson = "{}" });
        createTool.StatusCode.Should().Be(HttpStatusCode.Created);

        // AW-08: Memory optimistic concurrency
        var putMem1 = await editorClient.PutAsJsonAsync("/api/operations/memory-entries/release-notes", new { scope = "workspace", valueJson = "{\"note\":\"v1\"}", expectedVersion = (long?)null });
        putMem1.StatusCode.Should().Be(HttpStatusCode.OK);
        (await putMem1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetInt64().Should().Be(1);

        var putMemStale = await editorClient.PutAsJsonAsync("/api/operations/memory-entries/release-notes", new { scope = "workspace", valueJson = "{\"note\":\"v2\"}", expectedVersion = 0L });
        putMemStale.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // ST-24: Security Audit Feed contains events for all 3 mutations
        var auditResp = await viewerClient.GetAsync("/api/operations/audit-events");
        auditResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auditBody = await auditResp.Content.ReadFromJsonAsync<JsonElement>();
        auditBody.GetProperty("items").GetArrayLength().Should().BeGreaterThanOrEqualTo(3);
    }
}
