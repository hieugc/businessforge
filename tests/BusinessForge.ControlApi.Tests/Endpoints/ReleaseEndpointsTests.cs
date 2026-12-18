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

public sealed class ReleaseEndpointsTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public ReleaseEndpointsTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-releasetests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var config = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Metadata"] = "",
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "ReleaseWorkspace",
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
    public async Task Releases_Enforce_CandidateCreation_Rbac_And_FailClosedPublish()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var admin = (await identity.CreateUserAsync("rel-admin", "Pass123!", _workspaceId, Role.Admin, CancellationToken.None)).User!;
        var editor = (await identity.CreateUserAsync("rel-editor", "Pass123!", _workspaceId, Role.Editor, CancellationToken.None)).User!;
        var viewer = (await identity.CreateUserAsync("rel-viewer", "Pass123!", _workspaceId, Role.Viewer, CancellationToken.None)).User!;

        var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Admin", admin.Id));
        var editorClient = _factory.CreateClient();
        editorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Editor", editor.Id));
        var viewerClient = _factory.CreateClient();
        viewerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Viewer", viewer.Id));

        var projResp = await editorClient.PostAsJsonAsync("/api/projects", new { Slug = "rel-app", Name = "Release App" });
        projResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var listResp = await viewerClient.GetAsync("/api/projects/rel-app/releases");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await listResp.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().Should().Be(0);

        var jobId = Guid.NewGuid();
        var artifactId = Guid.NewGuid();
        var sha = new string('a', 64);

        var viewerCreate = await viewerClient.PostAsJsonAsync("/api/projects/rel-app/releases", new
        {
            versionTag = "v1.0.0",
            generationJobId = jobId,
            artifactId,
            artifactSha256 = sha,
        });
        viewerCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var createResp = await editorClient.PostAsJsonAsync("/api/projects/rel-app/releases", new
        {
            versionTag = "v1.0.0",
            generationJobId = jobId,
            artifactId,
            artifactSha256 = sha,
            notes = "Initial candidate",
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var releaseId = created.GetProperty("id").GetGuid();
        created.GetProperty("status").GetString().Should().Be("Candidate");

        var dupResp = await editorClient.PostAsJsonAsync("/api/projects/rel-app/releases", new
        {
            versionTag = "v1.0.0",
            generationJobId = jobId,
            artifactId,
            artifactSha256 = sha,
        });
        dupResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var editorPublish = await editorClient.PostAsJsonAsync($"/api/projects/rel-app/releases/{releaseId:D}/publish", new { expectedVersion = 1L });
        editorPublish.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var adminPublishNoBinding = await adminClient.PostAsJsonAsync($"/api/projects/rel-app/releases/{releaseId:D}/publish", new { expectedVersion = 1L });
        adminPublishNoBinding.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
