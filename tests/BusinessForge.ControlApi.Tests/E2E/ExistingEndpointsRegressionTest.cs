using BusinessForge.Application.Features.Projects;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace BusinessForge.ControlApi.Tests.E2E;

public sealed class ExistingEndpointsRegressionTest : IAsyncLifetime
{
    private const string Secret = "regression-test-secret-key-that-is-at-least-32-chars";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-regression-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _workspaceId = Guid.NewGuid();
    private WebApplicationFactory<Program> _factory = null!;

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_root);
        Environment.SetEnvironmentVariable("JWT_SECRET", Secret);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _root);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["BootstrapAdmin:Username"] = "regression-admin",
                    ["BootstrapAdmin:Password"] = "RegressionPass123!",
                    ["BootstrapAdmin:WorkspaceId"] = _workspaceId.ToString(),
                    ["BootstrapAdmin:WorkspaceName"] = "Regression Workspace"
                })));
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Project_list_get_and_settings_remain_available_to_workspace_viewer()
    {
        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var created = await identity.CreateUserAsync("regression-editor", "RegressionPass123!", _workspaceId, Role.Editor, default);
        Assert.True(created.Result.Succeeded);
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, created.User!.Id),
                new Claim("workspace_id", _workspaceId.ToString()),
                new Claim("role", "Editor")
            },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256)));
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var create = await client.PostAsJsonAsync("/api/projects", new { Slug = "regression-project", Name = "Regression Project" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var project = await create.Content.ReadFromJsonAsync<ProjectSummary>();
        Assert.NotNull(project);

        var list = await client.GetFromJsonAsync<ProjectSummary[]>("/api/projects");
        Assert.Contains(list!, item => item.Id == project!.Id);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/projects/{project!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/projects/{project.Id}/settings")).StatusCode);
    }
}
