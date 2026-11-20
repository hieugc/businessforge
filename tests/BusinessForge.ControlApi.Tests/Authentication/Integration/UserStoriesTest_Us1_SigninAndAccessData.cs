using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using FluentAssertions;

namespace BusinessForge.ControlApi.Tests.Authentication.Integration;

/// <summary>
/// Integration test for User Story 1: Sign in and access own workspace data.
/// Covers registration flow, login → token, token used to GET projects,
/// unauthenticated → 401, expired token → 401 (per FR-001, FR-003, FR-011).
/// </summary>
public sealed class UserStoriesTest_Us1_SigninAndAccessData : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly JwtSecurityTokenHandler _tokenHandler;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();

    public UserStoriesTest_Us1_SigninAndAccessData()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-us1-tests-" + Guid.NewGuid().ToString("N"));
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
        _tokenHandler = new JwtSecurityTokenHandler();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_tempRoot, recursive: true);
    }

    private string CreateToken(Guid workspaceId, string role, string userId = "test-user", DateTime? expires = null)
    {
        var token = new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim("workspace_id", workspaceId.ToString()),
                new Claim("role", role),
            },
            expires: expires ?? DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);
        return _tokenHandler.WriteToken(token);
    }

    private string CreateExpiredToken(Guid workspaceId, string role, string userId = "test-user")
    {
        return CreateToken(workspaceId, role, userId, DateTime.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task Us1_RegisterAndLogin_ThenAccessProjects_Success()
    {
        // Arrange - seed a test admin user (bootstrap seeder creates "admin" user)
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var adminSeed = await identityService.CreateUserAsync(
            "testadmin", "TestAdminPass123!", _workspaceId, Role.Admin, CancellationToken.None);
        adminSeed.Result.Succeeded.Should().BeTrue();

        var client = _factory.CreateClient();
        var adminToken = CreateToken(_workspaceId, "Admin", adminSeed.User!.Id);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);

        // Act 1: Register a new user (as admin)
        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "testuser",
            password = "Password123!",
            role = "Editor"
        });

        // Assert 1: Registration succeeds
        registerResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        var registerBody = await registerResponse.Content.ReadFromJsonAsync<RegisterResponse>();
        registerBody.Should().NotBeNull();
        registerBody!.Username.Should().Be("testuser");
        registerBody.Role.Should().Be("Editor");

        // Act 2: Login with the new user's credentials
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "testuser",
            password = "Password123!"
        });

        // Assert 2: Login succeeds and returns token + user
        loginResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var loginBody = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        loginBody.Should().NotBeNull();
        loginBody!.Token.Should().NotBeNullOrEmpty();
        loginBody.User.UserName.Should().Be("testuser");
        loginBody.User.Role.Should().Be("Editor");

        // Act 3: Use token to access GET /api/projects
        var userClient = _factory.CreateClient();
        userClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginBody.Token);

        var projectsResponse = await userClient.GetAsync("/api/projects");

        // Assert 3: Authenticated user can access projects endpoint
        projectsResponse.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var projects = await projectsResponse.Content.ReadFromJsonAsync<List<ProjectDto>>();
        projects.Should().NotBeNull(); // Empty list is valid
    }

    [Fact]
    public async Task Us1_UnauthenticatedRequest_Returns401()
    {
        var client = _factory.CreateClient();
        // No authorization header

        var response = await client.GetAsync("/api/projects");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Us1_ExpiredToken_Returns401()
    {
        var client = _factory.CreateClient();
        var expiredToken = CreateExpiredToken(_workspaceId, "Editor");
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", expiredToken);

        var response = await client.GetAsync("/api/projects");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Us1_InvalidToken_Returns401()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "invalid.token.here");

        var response = await client.GetAsync("/api/projects");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Us1_LoginWithInvalidCredentials_Returns401()
    {
        // Arrange - seed a user
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        await identityService.CreateUserAsync("existinguser", "CorrectPass123!", _workspaceId, Role.Viewer, CancellationToken.None);

        var client = _factory.CreateClient();

        // Act - login with wrong password
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "existinguser",
            password = "WrongPassword"
        });

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Us1_LoginWithInactiveUser_Returns401()
    {
        // Arrange - seed a user
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var seed = await identityService.CreateUserAsync("inactiveuser", "Pass12345!", _workspaceId, Role.Viewer, CancellationToken.None);
        seed.Result.Succeeded.Should().BeTrue();

        // Mark user inactive
        var userStore = _factory.Services.GetRequiredService<FileUserStore>();
        var user = await userStore.FindByIdAsync(seed.User!.Id, CancellationToken.None);
        user.Should().NotBeNull();
        user!.IsActive = false;
        await userStore.UpdateAsync(user, CancellationToken.None);

        var client = _factory.CreateClient();

        // Act - login with inactive user
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "inactiveuser",
            password = "Pass12345!"
        });

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    public sealed record RegisterResponse(string Id, string Username, string WorkspaceId, string Role);
    public sealed record LoginUserResponse(string Id, string? UserName, Guid WorkspaceId, string Role, DateTimeOffset CreatedAt, bool IsActive);
    public sealed record LoginResponse(string Token, LoginUserResponse User);
    public sealed record ProjectDto(string Id, string Name, string Slug, string WorkspaceId);
}