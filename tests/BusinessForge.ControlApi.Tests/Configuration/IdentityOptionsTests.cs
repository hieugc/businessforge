using BusinessForge.ControlApi.Auth.Configuration;
using FluentAssertions;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Configuration;

public class IdentityOptionsTests
{
    [Fact]
    public void JwtOptions_ShouldHaveDefaultValues()
    {
        var options = new JwtOptions();

        options.SecretKey.Should().BeEmpty();
        options.TokenLifetime.Should().Be(TimeSpan.FromHours(1));
    }

    [Fact]
    public void IdentityOptions_ShouldContainJwtOptions()
    {
        var identityOptions = new IdentityOptions
        {
            Jwt = new JwtOptions
            {
                SecretKey = "test-secret",
                TokenLifetime = TimeSpan.FromMinutes(30)
            }
        };

        identityOptions.Jwt.SecretKey.Should().Be("test-secret");
        identityOptions.Jwt.TokenLifetime.Should().Be(TimeSpan.FromMinutes(30));
    }
}