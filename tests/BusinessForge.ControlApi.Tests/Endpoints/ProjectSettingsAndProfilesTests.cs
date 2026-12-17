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

public sealed class ProjectSettingsAndProfilesTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public ProjectSettingsAndProfilesTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-profiletests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var config = new Dictionary<string, string?>
        {
            ["BootstrapAdmin:Username"] = "admin",
            ["BootstrapAdmin:Password"] = "AdminPass123!",
            ["BootstrapAdmin:WorkspaceName"] = "ProfileWorkspace",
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
    public async Task GetArchitectureProfiles_ReturnsCatalog_And_PutSettingsRejectsUnknownProfile()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var editor = (await identity.CreateUserAsync("prof-editor", "Pass123!", _workspaceId, Role.Editor, CancellationToken.None)).User!;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken("Editor", editor.Id));

        var createProj = await client.PostAsJsonAsync("/api/projects", new { Slug = "prof-app", Name = "Profile App" });
        createProj.StatusCode.Should().Be(HttpStatusCode.Created);

        var profilesResp = await client.GetAsync("/api/architecture-profiles");
        profilesResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var profilesJson = await profilesResp.Content.ReadFromJsonAsync<JsonElement>();
        profilesJson.EnumerateArray().Should().Contain(p =>
            p.GetProperty("id").GetString() == "modular-monolith-clean-ddd-vslice" &&
            p.GetProperty("version").GetString() == "1.0.0");

        var invalidPut = await client.PutAsJsonAsync("/api/projects/prof-app/settings", new
        {
            architectureProfileId = "unknown-profile",
            architectureProfileVersion = "9.9.9",
        });
        invalidPut.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
