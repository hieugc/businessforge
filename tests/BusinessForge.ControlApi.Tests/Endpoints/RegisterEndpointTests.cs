using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Net.Http.Json;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class RegisterEndpointTests : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly string _tempRoot;
    private readonly JwtSecurityTokenHandler _tokenHandler;
    private readonly SigningCredentials _signingCredentials;
    private readonly Guid _workspaceId = Guid.NewGuid();
    private string _adminUserId = string.Empty;

    public RegisterEndpointTests()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        _tempRoot = Path.Combine(Path.GetTempPath(), "bf-reg-tests-" + Guid.NewGuid().ToString("N"));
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

        // Seed a test admin user in the test workspace so we can obtain a valid admin token.
        // Note: bootstrap seeder creates "admin" user, so we use a different username.
        var identityService = _factory.Services.GetRequiredService<IdentityService>();
        var seed = identityService.CreateUserAsync("testadmin", "TestAdminPass123!", _workspaceId, Role.Admin,
            CancellationToken.None).GetAwaiter().GetResult();
        if (!seed.Result.Succeeded)
            throw new InvalidOperationException($"Failed to seed test admin user: {string.Join("; ", seed.Result.Errors.Select(e => e.Description))}");
        _adminUserId = seed.User!.Id;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_tempRoot, recursive: true);
    }

    private string CreateToken(Guid workspaceId, string role, string userId)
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
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: _signingCredentials);
        return _tokenHandler.WriteToken(token);
    }

    private static HttpRequestMessage CreateRegisterRequest(
        string username, string password, string? role, string? bearerToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register")
        {
            Content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { username, password, role }),
                Encoding.UTF8, "application/json")
        };
        if (bearerToken is not null)
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearerToken);
        return request;
    }

    [Fact]
    public async Task Register_ValidAdminRequest_Returns201WithUser()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(
            CreateRegisterRequest("newuser", "NewPass123!", "Editor", null));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("newuser");
        body.Should().Contain("Editor");
    }

    [Fact]
    public async Task Register_DuplicateUsername_Returns409()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        // First registration succeeds.
        (await client.SendAsync(CreateRegisterRequest("dupuser", "Pass12345!", "Viewer", null)))
            .StatusCode.Should().Be(System.Net.HttpStatusCode.Created);

        // Second registration with the same username conflicts (case-insensitive).
        var response = await client.SendAsync(CreateRegisterRequest("DUPUSER", "Pass12345!", "Viewer", null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("Viewer", System.Net.HttpStatusCode.Forbidden)]
    [InlineData("Editor", System.Net.HttpStatusCode.Forbidden)]
    public async Task Register_NonAdminRole_ReturnsForbiddenWithoutCreatingMembership(
        string role, System.Net.HttpStatusCode expectedStatus)
    {
        var user = await _factory.Services.GetRequiredService<IdentityService>()
            .CreateUserAsync("ordinaryuser", "Pass12345!", _workspaceId, Enum.Parse<Role>(role), CancellationToken.None);
        user.Result.Succeeded.Should().BeTrue();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, role, user.User!.Id));

        var response = await client.SendAsync(CreateRegisterRequest("mustnotexist", "Pass12345!", "Viewer", null));

        response.StatusCode.Should().Be(expectedStatus);
        (await _factory.Services.GetRequiredService<IdentityService>().UserStore
            .FindByNameAsync("MUSTNOTEXIST", CancellationToken.None)).Should().BeNull();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("42")]
    public async Task Register_NumericRole_Returns400(string role)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(CreateRegisterRequest("numericrole", "Pass12345!", role, null));

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_WithoutToken_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.SendAsync(CreateRegisterRequest("noauth", "Pass12345!", "Viewer", null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Register_UsernameTooShort_Returns400()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(CreateRegisterRequest("a", "Pass12345!", "Viewer", null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_UsernameWithInvalidCharacters_Returns400()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(CreateRegisterRequest("bad username!", "Pass12345!", "Viewer", null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_ShortPassword_Returns400()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(CreateRegisterRequest("shortpw", "abc", "Viewer", null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_InvalidRole_Returns400()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(CreateRegisterRequest("badrole", "Pass12345!", "SuperUser", null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_MissingRole_DefaultsToViewer()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CreateToken(_workspaceId, "Admin", _adminUserId));

        var response = await client.SendAsync(CreateRegisterRequest("defaultrole", "Pass12345!", null, null));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Viewer");
    }
}
