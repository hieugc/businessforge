using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authorization.Integration;

/// <summary>
/// Integration tests for role‑based authorization (US 2).
/// Verifies that Viewer can read projects, Editor can create projects, and Admin can manage users.
/// </summary>
public sealed class RoleBasedAuthorizationTest : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly JwtSecurityTokenHandler _tokenHandler;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public RoleBasedAuthorizationTest()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-us2-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var bootstrapConfig = new System.Collections.Generic.Dictionary<string, string>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "TestWorkspace",
        };

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((ctx, cfg) => cfg.AddInMemoryCollection(bootstrapConfig));
            });

        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(TestSecret)),
            SecurityAlgorithms.HmacSha256);
        _tokenHandler = new JwtSecurityTokenHandler();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_tempRoot, true);
    }

    private string CreateToken(Guid workspaceId, string role, string userId = "test-user")
    {
        var token = new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims: new[]
            {
                new System.Security.Claims.Claim(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, userId),
                new System.Security.Claims.Claim("workspace_id", workspaceId.ToString()),
                new System.Security.Claims.Claim("role", role),
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);
        return _tokenHandler.WriteToken(token);
    }

    [Fact]
    public async Task Viewer_CanReadProjects_EditorCannotCreate_ViewerCannotCreate_AdminCanManageUsers()
    {
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        // Seed users for each role
        var viewer = await identityService.CreateUserAsync("viewer", "Pass123!", _workspaceId, Role.Viewer, default);
        var editor = await identityService.CreateUserAsync("editor", "Pass123!", _workspaceId, Role.Editor, default);
        var admin = await identityService.CreateUserAsync("adminuser", "Pass123!", _workspaceId, Role.Admin, default);
        viewer.Result.Succeeded.Should().BeTrue();
        editor.Result.Succeeded.Should().BeTrue();
        admin.Result.Succeeded.Should().BeTrue();

        var client = _factory.CreateClient();

        // Viewer token – should succeed on GET /api/projects, fail on POST /api/projects, fail on user mgmt
        var viewerToken = CreateToken(_workspaceId, "Viewer", viewer.User!.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", viewerToken);
        var getResp = await client.GetAsync("/api/projects");
        getResp.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var postResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj", Name = "proj" });
        postResp.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        var usersResp = await client.GetAsync("/api/users");
        usersResp.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);

        // Editor token – GET ok, POST ok, user mgmt still forbidden
        var editorToken = CreateToken(_workspaceId, "Editor", editor.User!.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", editorToken);
        var get2 = await client.GetAsync("/api/projects");
        get2.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var post2 = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj2", Name = "proj2" });
        post2.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        var usersResp2 = await client.GetAsync("/api/users");
        usersResp2.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);

        // Admin token – all endpoints should succeed
        var adminToken = CreateToken(_workspaceId, "Admin", admin.User!.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
        var get3 = await client.GetAsync("/api/projects");
        get3.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var post3 = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj3", Name = "proj3" });
        post3.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        var usersResp3 = await client.GetAsync("/api/users");
        usersResp3.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }
}
