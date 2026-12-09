using BusinessForge.Application.Features.Projects;
using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authorization.Integration;

/// <summary>
/// Integration tests that ensure cross-workspace isolation:
/// - Viewer cannot read projects from another workspace (404)
/// - Viewer cannot write to another workspace (403)
/// - Editor can write within own workspace (201)
/// </summary>
public sealed class CrossWorkspaceIsolationTest : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly JwtSecurityTokenHandler _tokenHandler;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceA = Guid.NewGuid();
    private readonly Guid _workspaceB = Guid.NewGuid();

    public CrossWorkspaceIsolationTest()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-crossws-tests-" + Guid.NewGuid().ToString("N"));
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

    private async Task<User> SeedUserAsync(string username, string password, Role role, Guid workspaceId)
    {
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var result = await identityService.CreateUserAsync(username, password, workspaceId, role, default);
        result.Result.Succeeded.Should().BeTrue();
        return result.User!;
    }

    [Fact]
    public async Task Viewer_CannotReadProjectFromAnotherWorkspace_Returns404()
    {
        // Seed a project in workspace A as Editor
        var editorA = await SeedUserAsync("editorA", "Pass123!", Role.Editor, _workspaceA);
        var editorAToken = CreateToken(_workspaceA, "Editor", editorA.Id);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", editorAToken);

        var createResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj-a", Name = "Project A" });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = await createResp.Content.ReadFromJsonAsync<ProjectSummary>();
        project.Should().NotBeNull();

        // Now try to read it from workspace B as Viewer
        var viewerB = await SeedUserAsync("viewerB", "Pass123!", Role.Viewer, _workspaceB);
        var viewerBToken = CreateToken(_workspaceB, "Viewer", viewerB.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", viewerBToken);

        var getResp = await client.GetAsync($"/api/projects/{project!.Id}");
        getResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var settingsResp = await client.GetAsync($"/api/projects/{project.Id}/settings");
        settingsResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Anonymous_CannotReadProjectOrSettings()
    {
        var client = _factory.CreateClient();

        (await client.GetAsync("/api/projects/proj-a")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/projects/proj-a/settings")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Viewer_CannotCreateProjectInAnotherWorkspace_Returns403()
    {
        // Viewer in workspace B tries to create a project
        var viewerB = await SeedUserAsync("viewerB", "Pass123!", Role.Viewer, _workspaceB);
        var viewerBToken = CreateToken(_workspaceB, "Viewer", viewerB.Id);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", viewerBToken);

        var postResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj-b", Name = "Project B" });
        postResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Editor_CanCreateProjectInOwnWorkspace_Returns201()
    {
        // Editor in workspace A creates a project
        var editorA = await SeedUserAsync("editorA", "Pass123!", Role.Editor, _workspaceA);
        var editorAToken = CreateToken(_workspaceA, "Editor", editorA.Id);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", editorAToken);

        var postResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj-a", Name = "Project A" });
        postResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var project = await postResp.Content.ReadFromJsonAsync<ProjectSummary>();
        project.Should().NotBeNull();
        project!.Name.Should().Be("Project A");
    }

    [Fact]
    public async Task Editor_CanReadOwnWorkspaceProjects_Returns200()
    {
        // Editor in workspace A creates and reads projects
        var editorA = await SeedUserAsync("editorA", "Pass123!", Role.Editor, _workspaceA);
        var editorAToken = CreateToken(_workspaceA, "Editor", editorA.Id);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", editorAToken);

        var createResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj-a", Name = "Project A" });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = await createResp.Content.ReadFromJsonAsync<ProjectSummary>();
        project.Should().NotBeNull();

        var getResp = await client.GetAsync($"/api/projects/{project!.Id}");
        getResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var readProject = await getResp.Content.ReadFromJsonAsync<ProjectSummary>();
        readProject.Should().NotBeNull();
        readProject!.Id.Should().Be(project.Id);
    }

    [Fact]
    public async Task Viewer_CanReadOwnWorkspaceProjects_Returns200()
    {
        // Seed project in workspace B as Editor first
        var editorB = await SeedUserAsync("editorB", "Pass123!", Role.Editor, _workspaceB);
        var editorBToken = CreateToken(_workspaceB, "Editor", editorB.Id);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", editorBToken);

        var createResp = await client.PostAsJsonAsync("/api/projects", new { Slug = "proj-b", Name = "Project B" });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = await createResp.Content.ReadFromJsonAsync<ProjectSummary>();
        project.Should().NotBeNull();

        // Now Viewer in workspace B reads it
        var viewerB = await SeedUserAsync("viewerB", "Pass123!", Role.Viewer, _workspaceB);
        var viewerBToken = CreateToken(_workspaceB, "Viewer", viewerB.Id);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", viewerBToken);

        var getResp = await client.GetAsync($"/api/projects/{project!.Id}");
        getResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var readProject = await getResp.Content.ReadFromJsonAsync<ProjectSummary>();
        readProject.Should().NotBeNull();
        readProject!.Id.Should().Be(project.Id);
    }
}