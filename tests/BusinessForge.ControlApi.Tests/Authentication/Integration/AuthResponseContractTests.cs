using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Composition;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Authentication.Integration;

public sealed class AuthResponseContractTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bf-auth-contract-").FullName;
    private readonly string? _previousRoot = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT");
    private readonly string? _previousSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
    private const string Password = "FixturePass123!";

    private WebApplicationFactory<Program> CreateFactory()
    {
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _root);
        Environment.SetEnvironmentVariable("JWT_SECRET", "fixture-signing-key-with-enough-bytes-for-hs256");
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:SecretKey"] = "fixture-signing-key-with-enough-bytes-for-hs256",
                    ["BootstrapAdmin:Username"] = "fixture-admin",
                    ["BootstrapAdmin:Password"] = Password,
                    ["BootstrapAdmin:WorkspaceName"] = "Test workspace",
                    ["ConnectionStrings:Metadata"] = "",
                    ["ConnectionStrings:TemplateCatalog"] = ""
                })).ConfigureTestServices(services => services.PostConfigure<BootstrapAdminOptions>(options =>
                {
                    options.Username = "fixture-admin";
                    options.Password = Password;
                    options.WorkspaceName = "Test workspace";
                })));
    }

    [Theory]
    [InlineData("POST", "/api/auth/login", "{", 400, "VALIDATION_FAILED")]
    [InlineData("POST", "/api/auth/login", "{}", 400, "VALIDATION_FAILED")]
    [InlineData("POST", "/api/auth/login", "{\"username\":\"fixture-admin\",\"password\":\"incorrect\"}", 401, "INVALID_CREDENTIALS")]
    [InlineData("POST", "/api/auth/login", "{\"username\":\"unknown\",\"password\":\"incorrect\"}", 401, "INVALID_CREDENTIALS")]
    [InlineData("GET", "/api/auth/me", null, 401, "UNAUTHENTICATED")]
    [InlineData("GET", "/api/auth/not-mapped", null, 404, "ROUTE_NOT_FOUND")]
    [InlineData("GET", "/api/auth/login", null, 405, "METHOD_NOT_ALLOWED")]
    public async Task Error_UsesProblemDetailsWithoutChangingHttpStatus(string method, string route, string? body, int status, string code)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), route);
        if (body is not null) request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(status, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
        if (route.EndsWith("/me", StringComparison.Ordinal)) Assert.NotEmpty(response.Headers.WwwAuthenticate);
        if (status == 405) Assert.Contains("POST", response.Content.Headers.Allow);
        Assert.DoesNotContain("incorrect", problem.RootElement.GetRawText());
    }

    [Fact]
    public async Task SuccessfulSignIn_KeepsExistingWorkspaceContract()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { username = "fixture-admin", password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = body.RootElement.GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var identity = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal("Admin", identity.RootElement.GetProperty("role").GetString());
        Assert.Equal(body.RootElement.GetProperty("user").GetProperty("workspaceId").GetString(),
            identity.RootElement.GetProperty("workspaceId").GetString());
    }

    [Fact]
    public async Task Exception_ReturnsSafe500DistinctFromGatewayOutage()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();
        app.UseAuthProblemResponses();
        app.MapGet("/api/auth/test-exception", (HttpContext _) => ThrowTestException());
        await app.StartAsync();
        using var response = await app.GetTestClient().GetAsync("/api/auth/test-exception");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("INTERNAL_ERROR", body.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("fixture-sensitive-value", body.RootElement.GetRawText());
    }

    private static IResult ThrowTestException() => throw new InvalidOperationException("fixture-sensitive-value");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _previousRoot);
        Environment.SetEnvironmentVariable("JWT_SECRET", _previousSecret);
        Directory.Delete(_root, recursive: true);
    }
}
