using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using FluentAssertions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public class TokenServiceTests
{
    private readonly TokenService _tokenService;

    public TokenServiceTests()
    {
        var jwtOptions = new JwtOptions
        {
            SecretKey = "test-secret-key-that-is-at-least-32-chars-long!!",
            TokenLifetime = TimeSpan.FromHours(1)
        };
        _tokenService = new TokenService(jwtOptions);
    }

    [Fact]
    public async Task GenerateTokenAsync_ShouldReturnValidJwt()
    {
        var user = new User
        {
            Id = "11111111-1111-1111-1111-111111111111",
            UserName = "testuser",
            NormalizedUserName = "TESTUSER",
            WorkspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Role = Role.Editor,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true
        };

        var tokenString = await _tokenService.GenerateTokenAsync(user, CancellationToken.None);

        tokenString.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GenerateTokenAsync_ShouldIncludeRequiredClaims()
    {
        var userId = "33333333-3333-3333-3333-333333333333";
        var workspaceId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var user = new User
        {
            Id = userId,
            UserName = "testuser",
            NormalizedUserName = "TESTUSER",
            WorkspaceId = workspaceId,
            Role = Role.Admin,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true
        };

        var tokenString = await _tokenService.GenerateTokenAsync(user, CancellationToken.None);

        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenString);

        token.Claims.Should().ContainSingle(c => c.Type == "sub" && c.Value == userId);
        token.Claims.Should().ContainSingle(c => c.Type == "unique_name" && c.Value == "testuser");
        token.Claims.Should().ContainSingle(c => c.Type == "workspace_id" && c.Value == workspaceId.ToString());
        token.Claims.Should().ContainSingle(c => c.Type == "role" && c.Value == "Admin");
        token.Claims.Should().ContainSingle(c => c.Type == "iss" && c.Value == "BusinessForge.ControlApi");
        token.Claims.Should().ContainSingle(c => c.Type == "aud" && c.Value == "BusinessForge.ControlApi");
    }

    [Fact]
    public async Task GenerateTokenAsync_ShouldSetExpirationToOneHour()
    {
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "testuser",
            WorkspaceId = Guid.NewGuid(),
            Role = Role.Viewer
        };

        var tokenString = await _tokenService.GenerateTokenAsync(user, CancellationToken.None);

        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenString);

        token.ValidTo.Should().BeCloseTo(DateTime.UtcNow.AddHours(1), TimeSpan.FromSeconds(5));
    }
}
