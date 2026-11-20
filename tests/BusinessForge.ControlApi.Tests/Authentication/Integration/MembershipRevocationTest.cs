using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authentication.Integration;

public sealed class MembershipRevocationTest : IAsyncLifetime
{
    private const string TestSecret = "test-secret-key-that-is-at-least-32-chars-long!!";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-membership-revoke-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _workspaceId = Guid.NewGuid();
    private WebApplicationFactory<Program> _factory = null!;

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_root);
        Environment.SetEnvironmentVariable("JWT_SECRET", TestSecret);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _root);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["BootstrapAdmin:Username"] = "admin",
                    ["BootstrapAdmin:Password"] = "AdminPass123!",
                    ["BootstrapAdmin:WorkspaceName"] = "TestWorkspace"
                })));
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_root, true);
    }

    [Fact]
    public async Task RevokedMembership_InvalidatesExistingToken()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var created = await identity.CreateUserAsync("member", "MemberPass123!", _workspaceId, Role.Editor, default);
        created.Result.Succeeded.Should().BeTrue();
        var userId = created.User!.Id;
        var memberships = _factory.Services.GetRequiredService<WorkspaceMembershipService>();
        (await memberships.GetUserMembershipAsync(Guid.Parse(userId), default)).Should().NotBeNull();

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
        var token = new JwtSecurityToken("businessforge", "businessforge",
            new[] { new Claim(JwtRegisteredClaimNames.Sub, userId), new Claim("workspace_id", _workspaceId.ToString()), new Claim("role", "Editor") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        (await client.GetAsync("/api/projects")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        var user = await identity.LoadUserByIdAsync(userId, default);
        user!.Role = Role.Viewer;
        (await identity.UserStore.UpdateAsync(user, default)).Succeeded.Should().BeTrue();
        (await memberships.UpdateRoleAsync(Guid.Parse(userId), Role.Viewer, default)).Succeeded.Should().BeTrue();
        (await client.GetAsync("/api/projects")).StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);

        var refreshedToken = new JwtSecurityToken("businessforge", "businessforge",
            new[] { new Claim(JwtRegisteredClaimNames.Sub, userId), new Claim("workspace_id", _workspaceId.ToString()), new Claim("role", "Viewer") },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", new JwtSecurityTokenHandler().WriteToken(refreshedToken));
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        (await client.GetAsync("/api/projects")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);

        (await memberships.RemoveUserMembershipAsync(Guid.Parse(userId), default)).Succeeded.Should().BeTrue();
        (await memberships.GetUserMembershipAsync(Guid.Parse(userId), default)).Should().BeNull();
        (await client.GetAsync("/api/projects")).StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }
}
