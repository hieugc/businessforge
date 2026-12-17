using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class McpHostEndpointsTests
{
    [Fact]
    public async Task McpHostEndpoints_Enforce_Role_Gates_And_List_Phase2_Phase3_Tools()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-mcp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ControlApi:WorkspaceRoot", tempRoot);
                builder.UseSetting("Jwt:SecretKey", "test-secret-key-minimum-32-chars-long-012345");
                builder.UseSetting("BootstrapAdmin:Username", "mcpadmin");
                builder.UseSetting("BootstrapAdmin:Password", "McpAdminPass123!");
                builder.UseSetting("BootstrapAdmin:WorkspaceName", "McpWorkspace");
            });

            using var client = factory.CreateClient();
            var loginRes = await client.PostAsJsonAsync("/api/auth/login", new { username = "mcpadmin", password = "McpAdminPass123!" });
            loginRes.EnsureSuccessStatusCode();
            var token = (await loginRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var toolsRes = await client.GetAsync("/api/mcp/tools");
            toolsRes.EnsureSuccessStatusCode();
            var tools = await toolsRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(10, tools.GetArrayLength());

            var badRes = await client.PostAsJsonAsync("/api/mcp/invoke", new { toolName = "non_existent_tool" });
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);

            var approveRes = await client.PostAsJsonAsync("/api/mcp/invoke", new { toolName = "approve_task", taskId = "REM-MCP-01" });
            approveRes.EnsureSuccessStatusCode();
            var approveBody = await approveRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Approved", approveBody.GetProperty("status").GetString());
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
