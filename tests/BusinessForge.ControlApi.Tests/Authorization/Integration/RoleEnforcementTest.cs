using System;
using System.Net;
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
/// Integration tests that ensure role‑based policies correctly reject
/// unauthorized operations with HTTP 403 Forbidden.
/// Covers the cases required by US 2 where a Viewer must not be able to
/// create projects or manage users, and an Editor must not be able to
/// manage users.
/// </summary>
public sealed class RoleEnforcementTest : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly JwtSecurityTokenHandler _tokenHandler;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public RoleEnforcementTest()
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

    private async Task<User> SeedUserAsync(string username, string password, Role role)
    {
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var result = await identityService.CreateUserAsync(username, password, _workspaceId, role, default);
        result.Result.Succeeded.Should().BeTrue();
        return result.User!;
    }

    [Fact]
    public async Task Viewer_CannotCreateProject_Or_ManageUsers()
    {
        var viewer = await SeedUserAsync("viewer", "Pass123!", Role.Viewer);
        var client = _factory.CreateClient();
        var viewerToken = CreateToken(_workspaceId, "Viewer", viewer.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", viewerToken);

        // Attempt to create a project – should be forbidden
        var postProjectResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj", Name = "proj" });
        postProjectResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Attempt to list users – should be forbidden
        var getUsersResp = await client.GetAsync("/api/users");
        getUsersResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Attempt to create a user – should be forbidden
        var postUserResp = await client.PostAsJsonAsync("/api/users", new CreateUserRequest("newuser", "Pass123!", "Viewer"));
        postUserResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Editor_CannotManageUsers()
    {
        var editor = await SeedUserAsync("editor", "Pass123!", Role.Editor);
        var client = _factory.CreateClient();
        var editorToken = CreateToken(_workspaceId, "Editor", editor.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", editorToken);

        // Editor can create a project – sanity check (should be OK)
        var postProjectResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj2", Name = "proj2" });
        postProjectResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // Attempt to list users – forbidden
        var getUsersResp = await client.GetAsync("/api/users");
        getUsersResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Attempt to create a user – forbidden
        var postUserResp = await client.PostAsJsonAsync("/api/users", new CreateUserRequest("newuser2", "Pass123!", "Viewer"));
        postUserResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_CannotDeleteUserInOtherWorkspace()
    {
        var adminA = await SeedUserAsync("admin-ws-a", "Pass123!", Role.Admin);
        var otherWorkspaceId = Guid.NewGuid();
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var createdB = await identityService.CreateUserAsync("user-ws-b", "Pass123!", otherWorkspaceId, Role.Viewer, CancellationToken.None);
        createdB.Result.Succeeded.Should().BeTrue();
        var userB = createdB.User!;

        var client = _factory.CreateClient();
        var adminToken = CreateToken(_workspaceId, "Admin", adminA.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);

        var deleteResp = await client.DeleteAsync($"/api/users/{userB.Id}");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var reloadedB = await identityService.LoadUserByIdAsync(userB.Id, CancellationToken.None);
        reloadedB.Should().NotBeNull();
    }
}
