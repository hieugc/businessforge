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

public sealed class WorkspaceEndpointsTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public WorkspaceEndpointsTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-workspacetests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var config = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Metadata"] = "",
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "PrimaryWorkspace",
        };

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:Metadata", "");
                builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(config));
            });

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

    private string CreateToken(string role, string userId, Guid workspaceId)
    {
        var token = new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim("workspace_id", workspaceId.ToString("D")),
                new Claim(ClaimTypes.Role, role),
                new Claim("role", role),
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task Workspaces_List_Create_And_Switch_Enforce_Membership_And_Admin_Policy()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var admin = (await identity.CreateUserAsync("ws-admin", "Pass123!", _workspaceId, Role.Admin, CancellationToken.None)).User!;
        var editor = (await identity.CreateUserAsync("ws-editor", "Pass123!", _workspaceId, Role.Editor, CancellationToken.None)).User!;

        var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Admin", admin.Id, _workspaceId));

        var editorClient = _factory.CreateClient();
        editorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Editor", editor.Id, _workspaceId));

        var listResp = await editorClient.GetAsync("/api/workspaces");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await listResp.Content.ReadFromJsonAsync<JsonElement>();
        list.EnumerateArray().Should().Contain(w => w.GetProperty("id").GetGuid() == _workspaceId);

        var editorCreate = await editorClient.PostAsJsonAsync("/api/workspaces", new
        {
            name = "Denied Workspace",
            slug = "denied-ws",
            region = "ap-southeast-1",
            defaultTargetStack = ".NET 10 + React + PostgreSQL",
        });
        editorCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var createResp = await adminClient.PostAsJsonAsync("/api/workspaces", new
        {
            name = "APAC Operations",
            slug = "apac-ops",
            region = "ap-southeast-1",
            defaultTargetStack = ".NET 10 + React + PostgreSQL",
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var createdId = created.GetProperty("id").GetGuid();

        var dupResp = await adminClient.PostAsJsonAsync("/api/workspaces", new
        {
            name = "APAC Duplicate",
            slug = "apac-ops",
            region = "ap-southeast-1",
            defaultTargetStack = ".NET 10 + React + PostgreSQL",
        });
        dupResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var switchDenied = await editorClient.PostAsync($"/api/workspaces/{createdId:D}/switch", null);
        switchDenied.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var switchOk = await adminClient.PostAsync($"/api/workspaces/{createdId:D}/switch", null);
        switchOk.StatusCode.Should().Be(HttpStatusCode.OK);
        var switched = await switchOk.Content.ReadFromJsonAsync<JsonElement>();
        switched.GetProperty("workspaceId").GetGuid().Should().Be(createdId);
        switched.GetProperty("token").GetString().Should().NotBeNullOrWhiteSpace();
    }
}
