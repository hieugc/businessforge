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

public sealed class RepositoryBindingEndpointsTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public RepositoryBindingEndpointsTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-repobinding-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var config = new Dictionary<string, string?>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "RepoWorkspace",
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
    public async Task RepositoryBinding_Lifecycle_EnforcesConcurrency_And_Permissions()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var admin = (await identity.CreateUserAsync("repo-admin", "Pass123!", _workspaceId, Role.Admin, CancellationToken.None)).User!;
        var editor = (await identity.CreateUserAsync("repo-editor", "Pass123!", _workspaceId, Role.Editor, CancellationToken.None)).User!;
        var viewer = (await identity.CreateUserAsync("repo-viewer", "Pass123!", _workspaceId, Role.Viewer, CancellationToken.None)).User!;

        var editorClient = _factory.CreateClient();
        editorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Editor", editor.Id));

        var viewerClient = _factory.CreateClient();
        viewerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Viewer", viewer.Id));

        var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Admin", admin.Id));

        var createProj = await editorClient.PostAsJsonAsync("/api/projects", new { Slug = "repo-app", Name = "Repo App" });
        createProj.StatusCode.Should().Be(HttpStatusCode.Created);

        var initialGet = await viewerClient.GetAsync("/api/projects/repo-app/repository-binding");
        initialGet.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var viewerPut = await viewerClient.PutAsJsonAsync("/api/projects/repo-app/repository-binding", new
        {
            remoteUrl = "https://github.com/hieugc/sample-app.git",
            branch = "main",
            projectRoot = "generated-apps/repo-app",
            expectedVersion = (long?)null,
        });
        viewerPut.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var createPut = await editorClient.PutAsJsonAsync("/api/projects/repo-app/repository-binding", new
        {
            remoteUrl = "https://github.com/hieugc/sample-app.git",
            branch = "main",
            projectRoot = "generated-apps/repo-app",
            expectedVersion = (long?)null,
        });
        createPut.StatusCode.Should().Be(HttpStatusCode.OK);
        var created = await createPut.Content.ReadFromJsonAsync<JsonElement>();
        created.GetProperty("version").GetInt64().Should().Be(1);
        created.GetProperty("origin").GetString().Should().Be("https://github.com/hieugc/sample-app.git");

        var stalePut = await editorClient.PutAsJsonAsync("/api/projects/repo-app/repository-binding", new
        {
            remoteUrl = "https://github.com/hieugc/other.git",
            branch = "main",
            projectRoot = "generated-apps/repo-app",
            expectedVersion = 0L,
        });
        stalePut.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var deleteResp = await adminClient.DeleteAsync("/api/projects/repo-app/repository-binding");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
