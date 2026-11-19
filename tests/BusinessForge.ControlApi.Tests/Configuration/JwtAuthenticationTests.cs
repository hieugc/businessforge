using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.IO;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace BusinessForge.ControlApi.Tests.Configuration;

public class JwtAuthenticationTests : IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly JwtSecurityTokenHandler _tokenHandler;
    private readonly SigningCredentials _signingCredentials;
    private string _testUserId = string.Empty;
    private string _testWorkspaceId = string.Empty;

    public JwtAuthenticationTests()
    {
        // Use the JWT_SECRET environment variable so Program.cs can read it
        // during startup, since WebApplicationFactory doesn't forward
        // ConfigureAppConfiguration to the host builder's configuration in
        // time for Program.cs to see it.
        const string testSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
        Environment.SetEnvironmentVariable("JWT_SECRET", testSecret);

        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-jwt-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _tempRoot);

        var bootstrapConfig = new Dictionary<string, string>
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

        var secret = Encoding.UTF8.GetBytes(testSecret);
        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(secret),
            SecurityAlgorithms.HmacSha256);

        _tokenHandler = new JwtSecurityTokenHandler();
    }

    private string CreateToken(string userId, string workspaceId, string role)
    {
        var token = new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims: new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim("workspace_id", workspaceId),
                new Claim(ClaimTypes.Role, role),
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);

        return _tokenHandler.WriteToken(token);
    }

    [Fact]
    public async Task AuthEndpoint_WithoutToken_Returns401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/auth/me");
        response.StatusCode.Should().BeOneOf(System.Net.HttpStatusCode.Unauthorized, System.Net.HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AuthEndpoint_WithValidToken_Returns200()
    {
        var client = _factory.CreateClient();
        var token = CreateToken(_testUserId, _testWorkspaceId, "Editor");
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/auth/me");
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, "a valid JWT signed with the configured secret should be accepted");
    }

    [Fact]
    public async Task AuthEndpoint_WithExpiredToken_Returns401()
    {
        var handler = new JwtSecurityTokenHandler();
        var expiredToken = new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims: new[] { new Claim(ClaimTypes.NameIdentifier, "user-123") },
            expires: DateTime.UtcNow.AddSeconds(-1),
            signingCredentials: _signingCredentials);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", handler.WriteToken(expiredToken));

        var response = await client.GetAsync("/api/auth/me");
        response.StatusCode.Should().BeOneOf(System.Net.HttpStatusCode.Unauthorized, System.Net.HttpStatusCode.Forbidden);
    }

    public async Task InitializeAsync()
    {
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        _testWorkspaceId = Guid.NewGuid().ToString();
        var seed = await identityService.CreateUserAsync(
            "testuser",
            "TestPass123!",
            Guid.Parse(_testWorkspaceId),
            Role.Editor,
            CancellationToken.None);

        if (!seed.Result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to seed test user: {string.Join("; ", seed.Result.Errors.Select(error => error.Description))}");
        }

        _testUserId = seed.User!.Id;
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }
}