using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BusinessForge.ControlApi.Tests;

public sealed class SecurityHardeningTests
{
    [Fact]
    public async Task ControlApi_Enforces_SecurityHeaders_And_RateLimit_ProblemDetails()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-sec-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ControlApi:WorkspaceRoot", tempRoot);
                builder.UseSetting("Jwt:SecretKey", "test-secret-key-minimum-32-chars-long-012345");
                builder.UseSetting("BootstrapAdmin:Username", "secadmin");
                builder.UseSetting("BootstrapAdmin:Password", "SecAdminPass123!");
                builder.UseSetting("BootstrapAdmin:WorkspaceName", "SecWorkspace");
                builder.UseSetting("Security:RateLimitPerMinute", "2");
            });

            using var client = factory.CreateClient();
            var r1 = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
            Assert.True(r1.Headers.TryGetValues("X-Content-Type-Options", out var nosniff));
            Assert.Contains("nosniff", nosniff);
            Assert.True(r1.Headers.TryGetValues("X-Frame-Options", out var frame));
            Assert.Contains("DENY", frame);

            var r2 = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, r2.StatusCode);

            var r3 = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);
            var body = await r3.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("RateLimitExceeded", body.GetProperty("code").GetString());
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
