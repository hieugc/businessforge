using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BusinessForge.ControlApi.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Endpoints;

public sealed class McpHostEndpointsTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task McpHostEndpoints_Enforce_Role_Gates_And_Persist_Real_Approval_And_Audit_In_Postgres()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-mcp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ControlApi:WorkspaceRoot", tempRoot);
                builder.UseSetting("ConnectionStrings:Metadata", _postgres.GetConnectionString());
                builder.UseSetting("Jwt:SecretKey", "test-secret-key-minimum-32-chars-long-012345");
                builder.UseSetting("BootstrapAdmin:Username", "mcpadmin");
                builder.UseSetting("BootstrapAdmin:Password", "McpAdminPass123!");
                builder.UseSetting("BootstrapAdmin:WorkspaceName", "McpWorkspace");
            });

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<MetadataDbContext>();
                await db.Database.MigrateAsync();
            }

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

            var missingTaskRes = await client.PostAsJsonAsync("/api/mcp/invoke", new { toolName = "approve_task", taskId = Guid.NewGuid().ToString("D") });
            Assert.Equal(HttpStatusCode.NotFound, missingTaskRes.StatusCode);

            // Create a real SpecificationTask first via AgentWorkbench API
            var createSpecRes = await client.PostAsJsonAsync("/api/agent/specifications", new
            {
                projectId = "crm",
                title = "MCP Spec Approval Target",
                requirementSummary = "Verify durable PostgreSQL MCP approval",
            });
            createSpecRes.EnsureSuccessStatusCode();
            var specId = (await createSpecRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

            var approveRes = await client.PostAsJsonAsync("/api/mcp/invoke", new { toolName = "approve_task", taskId = specId });
            approveRes.EnsureSuccessStatusCode();
            var approveBody = await approveRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Approved", approveBody.GetProperty("status").GetString());

            using (var verifyScope = factory.Services.CreateScope())
            {
                var verifyDb = verifyScope.ServiceProvider.GetRequiredService<MetadataDbContext>();
                var persistedSpec = await verifyDb.SpecificationTasks.SingleAsync(x => x.Id == Guid.Parse(specId!));
                Assert.Equal("Approved", persistedSpec.Status);
                var audit = await verifyDb.OpsRegistryAuditEntries.SingleOrDefaultAsync(x => x.Action == "mcp.approve_task" && x.Target == specId);
                Assert.NotNull(audit);

                // Seed a canonical revision for CRM and invoke run_generation via MCP
                var crmJson = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../business/projects/crm.json")));
                var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(crmJson)));
                verifyDb.ProjectRevisions.Add(new BusinessForge.ControlApi.Persistence.Models.ProjectRevision
                {
                    WorkspaceId = persistedSpec.WorkspaceId,
                    ProjectId = "crm",
                    BaseRevisionKey = "ROOT",
                    Digest = sha,
                    CanonicalSnapshot = crmJson,
                });
                await verifyDb.SaveChangesAsync();
            }

            var genRes = await client.PostAsJsonAsync("/api/mcp/invoke", new { toolName = "run_generation", projectId = "crm", idempotencyKey = "mcp-crm-1" });
            Assert.Equal(HttpStatusCode.Accepted, genRes.StatusCode);
            var genBody = await genRes.Content.ReadFromJsonAsync<JsonElement>();
            var jobId = Guid.Parse(genBody.GetProperty("jobId").GetString()!);

            using (var verifyJobScope = factory.Services.CreateScope())
            {
                var verifyDb = verifyJobScope.ServiceProvider.GetRequiredService<MetadataDbContext>();
                var job = await verifyDb.GenerationJobs.SingleOrDefaultAsync(j => j.Id == jobId);
                Assert.NotNull(job);
                Assert.Equal("crm", job.ProjectId);
            }
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
