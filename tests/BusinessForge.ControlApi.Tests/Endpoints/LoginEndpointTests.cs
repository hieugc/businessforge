using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Net.Http.Json;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Xunit;
using FluentAssertions;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class LoginEndpointTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public LoginEndpointTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-logintests-" + Guid.NewGuid().ToString("N"));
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

        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret)),
            SecurityAlgorithms.HmacSha256);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_tempRoot, recursive: true);
    }

    private string CreateToken(Guid workspaceId, string role, string userId = "admin-user")
    {
        var token = new JwtSecurityToken(
            issuer: "BusinessForge.ControlApi",
            audience: "BusinessForge.ControlApi",
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim("workspace_id", workspaceId.ToString()),
                new Claim("role", role),
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static HttpRequestMessage CreateLoginRequest(string username, string password)
    {
        return new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new { username, password }), System.Text.Encoding.UTF8, "application/json")
        };
    }

    [Fact]
    public async Task Login_WithValidCredentials_Returns200AndToken()
    {
        var client = _factory.CreateClient();
        // Seed a user
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var seed = await identityService.CreateUserAsync("user1", "Password123!", _workspaceId, Role.Admin, CancellationToken.None);
        seed.Result.Succeeded.Should().BeTrue();
        // Attempt login
        var response = await client.SendAsync(CreateLoginRequest("user1", "Password123!"));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var root = document.RootElement;
        root.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("token", "user");
        root.GetProperty("token").GetString().Should().NotBeNullOrEmpty();
        var user = root.GetProperty("user");
        user.EnumerateObject().Select(property => property.Name).Should()
            .BeEquivalentTo("id", "userName", "workspaceId", "role", "createdAt", "isActive");
        user.GetProperty("userName").GetString().Should().Be("user1");
        user.GetProperty("role").GetString().Should().Be("Admin");
        json.ToLowerInvariant().Should().NotContain("passwordhash");
        json.ToLowerInvariant().Should().NotContain("securitystamp");
        json.ToLowerInvariant().Should().NotContain("concurrencystamp");
    }

    [Fact]
    public async Task Login_WithInvalidPassword_Returns401()
    {
        var client = _factory.CreateClient();
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        await identityService.CreateUserAsync("user2", "Password123!", _workspaceId, Role.Admin, CancellationToken.None);
        var response = await client.SendAsync(CreateLoginRequest("user2", "WrongPass"));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WhenUserInactive_Returns401()
    {
        var client = _factory.CreateClient();
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var seed = await identityService.CreateUserAsync("user3", "Password123!", _workspaceId, Role.Admin, CancellationToken.None);
        // Mark user inactive manually via user store (simulate revoke)
        var userStore = _factory.Services.GetRequiredService<FileUserStore>();
        var user = await userStore.FindByIdAsync(seed.User!.Id, CancellationToken.None);
        if(user is not null) {
            user.IsActive = false;
            await userStore.UpdateAsync(user, CancellationToken.None);
        }
        var response = await client.SendAsync(CreateLoginRequest("user3", "Password123!"));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }
}
