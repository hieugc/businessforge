using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.E2E;

[Collection("MetadataEnv")]
public sealed class ProductionReadinessTests : IAsyncLifetime
{
    private const string Secret = "prod-readiness-test-secret-key-at-least-32-chars";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-prod-ready-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _workspaceA = Guid.NewGuid();
    private readonly Guid _workspaceB = Guid.NewGuid();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _adminA = null!;
    private HttpClient _editorA = null!;
    private HttpClient _viewerA = null!;
    private HttpClient _adminB = null!;
    private string _adminAId = string.Empty;
    private string _editorAId = string.Empty;
    private readonly string? _previousMetadataConnection = Environment.GetEnvironmentVariable("ConnectionStrings__Metadata");

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Directory.CreateDirectory(_root);
        Environment.SetEnvironmentVariable("JWT_SECRET", Secret);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _root);
        Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", _postgres.GetConnectionString());

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["BootstrapAdmin:Username"] = "pr-bootstrap",
                    ["BootstrapAdmin:Password"] = "ReadyPass123!",
                    ["BootstrapAdmin:WorkspaceId"] = _workspaceA.ToString(),
                    ["BootstrapAdmin:WorkspaceName"] = "Readiness Workspace A",
                    ["ConnectionStrings:Metadata"] = _postgres.GetConnectionString()
                })));

        await using (var scope = _factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<MetadataDbContext>().Database.MigrateAsync();

        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var adminA = await identity.CreateUserAsync("pr-admin-a", "ReadyPass123!", _workspaceA, Role.Admin, default);
        var editorA = await identity.CreateUserAsync("pr-editor-a", "ReadyPass123!", _workspaceA, Role.Editor, default);
        var viewerA = await identity.CreateUserAsync("pr-viewer-a", "ReadyPass123!", _workspaceA, Role.Viewer, default);
        var adminB = await identity.CreateUserAsync("pr-admin-b", "ReadyPass123!", _workspaceB, Role.Admin, default);
        Assert.True(adminA.Result.Succeeded && editorA.Result.Succeeded && viewerA.Result.Succeeded && adminB.Result.Succeeded);

        _adminAId = adminA.User!.Id;
        _editorAId = editorA.User!.Id;
        _adminA = ClientFor(_adminAId, _workspaceA, Role.Admin);
        _editorA = ClientFor(_editorAId, _workspaceA, Role.Editor);
        _viewerA = ClientFor(viewerA.User!.Id, _workspaceA, Role.Viewer);
        _adminB = ClientFor(adminB.User!.Id, _workspaceB, Role.Admin);
    }

    public async Task DisposeAsync()
    {
        _adminA.Dispose();
        _editorA.Dispose();
        _viewerA.Dispose();
        _adminB.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", _previousMetadataConnection);
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Phase2_full_workbench_lifecycle_persists_dag_retries_and_history_in_postgres()
    {
        var createSpec = await _editorA.PostAsJsonAsync("/api/agent/specifications", new
        {
            projectId = "customer-mgmt",
            title = "Order Audit Trail",
            requirementSummary = "Persist immutable order audit events",
            modelId = "gemini-pro",
            skills = new[] { "businessforge-spec", "businessforge-data-engineering" }
        });
        Assert.Equal(HttpStatusCode.Created, createSpec.StatusCode);
        var specId = (await createSpec.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        foreach (var action in new[] { "analyze", "research", "arena", "prototype", "review", "validate", "version" })
        {
            var r = await _editorA.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new
            {
                action,
                agentId = _editorAId,
                specContent = "# Order Audit Trail v2\n## Acceptance\n- Immutable audit rows",
                researchNotes = "Verified PostgreSQL append-only table",
                architectureCandidatesJson = "[{\"id\":\"c1\",\"score\":94}]"
            });
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }

        var approved = await _adminA.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new
        {
            action = "approve",
            reviewNotes = "Approved v2"
        });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var approvedBody = await approved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, approvedBody.GetProperty("version").GetInt32());
        Assert.Equal("Approved", approvedBody.GetProperty("status").GetString());

        var handoff = await _editorA.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "handoff" });
        Assert.Equal(HttpStatusCode.OK, handoff.StatusCode);

        var t1Res = await _editorA.PostAsJsonAsync("/api/agent/implementations", new
        {
            specTaskId = specId,
            title = "DB Schema & Store",
            dependsOn = Array.Empty<Guid>(),
            assignedAgentId = "coder-1",
            worktreePath = "/tmp/wt-audit-db"
        });
        Assert.Equal(HttpStatusCode.Created, t1Res.StatusCode);
        var t1Id = (await t1Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var t2Res = await _editorA.PostAsJsonAsync("/api/agent/implementations", new
        {
            specTaskId = specId,
            title = "UI Timeline",
            dependsOn = new[] { t1Id },
            assignedAgentId = "coder-2",
            worktreePath = "/tmp/wt-audit-ui"
        });
        Assert.Equal(HttpStatusCode.Created, t2Res.StatusCode);

        foreach (var act in new[] { "assign", "start", "pause", "resume", "fail", "retry", "submit-review" })
        {
            var r = await _editorA.PostAsJsonAsync($"/api/agent/implementations/{t1Id:D}/transition", new
            {
                action = act,
                changedFilesJson = "[\"AuditStore.cs\"]",
                testSummaryJson = "{\"passed\":5,\"failed\":0}"
            });
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }

        var accept = await _adminA.PostAsJsonAsync($"/api/agent/implementations/{t1Id:D}/transition", new
        {
            action = "accept",
            codeReviewNotes = "Clean diff",
            acceptanceEvidenceJson = "{\"postgresVerified\":true}"
        });
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        var release = await _adminA.PostAsJsonAsync($"/api/agent/implementations/{t1Id:D}/transition", new { action = "release" });
        Assert.Equal(HttpStatusCode.OK, release.StatusCode);
        var relJson = await release.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Released", relJson.GetProperty("status").GetString());
        Assert.Equal(1, relJson.GetProperty("retryCount").GetInt32());

        var history = await _editorA.GetFromJsonAsync<JsonElement[]>("/api/agent/agents/coder-1/history");
        Assert.NotNull(history);
        Assert.True(history!.Length >= 8);
    }

    [Fact]
    public async Task Phase4_checkpoint_recovery_expired_rejection_and_concurrent_execution()
    {
        var saveCp = await _editorA.PostAsJsonAsync("/api/operations/checkpoints", new
        {
            taskId = "task-crash-1",
            agentKey = "coder-1",
            workflowStage = "Implementation",
            revisionSha = "a948871",
            decisions = new[] { "Use Npgsql store" },
            artifacts = new[] { "AuditStore.cs" },
            ttlHours = 24
        });
        Assert.Equal(HttpStatusCode.Created, saveCp.StatusCode);
        var cpId = (await saveCp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Simulate fresh worker client resuming checkpoint
        using var freshWorker = ClientFor(_editorAId, _workspaceA, Role.Editor);
        var resume = await freshWorker.PostAsync($"/api/operations/checkpoints/{cpId:D}/resume", null);
        Assert.Equal(HttpStatusCode.OK, resume.StatusCode);
        Assert.True((await resume.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resumed").GetBoolean());

        // Expired checkpoint must be rejected with 422 CheckpointExpired
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MetadataDbContext>();
            var cp = await db.WorkflowCheckpoints.SingleAsync(x => x.Id == cpId);
            cp.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }
        var expiredRes = await freshWorker.PostAsync($"/api/operations/checkpoints/{cpId:D}/resume", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, expiredRes.StatusCode);
        var errBody = await expiredRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CheckpointExpired", errBody.GetProperty("code").GetString());

        // Concurrent spec creation across 6 workers
        var concurrent = await Task.WhenAll(Enumerable.Range(1, 6).Select(i =>
            _editorA.PostAsJsonAsync("/api/agent/specifications", new
            {
                projectId = "concurrent-proj",
                title = $"Concurrent Spec {i}",
                requirementSummary = "Concurrency test"
            })));
        Assert.All(concurrent, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
    }

    [Fact]
    public async Task Phase6_enforces_workspace_isolation_rbac_and_self_approval_prevention()
    {
        // Admin A creates spec and assigns themselves as AssignedAgentId -> self-approval must return 409 Conflict
        var create = await _adminA.PostAsJsonAsync("/api/agent/specifications", new
        {
            projectId = "sec-proj",
            title = "Security Audit Spec",
            requirementSummary = "Test RBAC & isolation"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var specId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var assignSelf = await _adminA.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new
        {
            action = "validate",
            agentId = _adminAId,
            specContent = "# Validated"
        });
        Assert.Equal(HttpStatusCode.OK, assignSelf.StatusCode);

        var selfApprove = await _adminA.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "approve" });
        Assert.Equal(HttpStatusCode.Conflict, selfApprove.StatusCode);

        // Viewer cannot write
        var viewerWrite = await _viewerA.PostAsJsonAsync("/api/agent/specifications", new
        {
            projectId = "sec-proj",
            title = "Unauthorized",
            requirementSummary = "Should fail"
        });
        Assert.Equal(HttpStatusCode.Forbidden, viewerWrite.StatusCode);

        // Editor cannot approve or update tool policies
        var editorApprove = await _editorA.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "approve" });
        Assert.Equal(HttpStatusCode.Forbidden, editorApprove.StatusCode);
        var editorPolicy = await _editorA.PutAsJsonAsync("/api/operations/policies", new
        {
            toolName = "run_command",
            allowedRoles = new[] { "Admin" },
            requiresWorktreeIsolation = true,
            rateLimitPerMinute = 10,
            enabled = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, editorPolicy.StatusCode);

        // Cross-workspace isolation: Admin B cannot see or mutate Workspace A's spec
        var listB = await _adminB.GetFromJsonAsync<JsonElement[]>("/api/agent/specifications");
        Assert.NotNull(listB);
        Assert.Empty(listB!);

        var mutateB = await _adminB.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "approve" });
        Assert.Equal(HttpStatusCode.NotFound, mutateB.StatusCode);
    }

    private HttpClient ClientFor(string userId, Guid workspaceId, Role role)
    {
        var client = _factory.CreateClient();
        var tokens = _factory.Services.GetRequiredService<TokenService>();
        var token = tokens.GenerateTokenAsync(new User
        {
            Id = userId, UserName = userId, WorkspaceId = workspaceId, Role = role, IsActive = true
        }, CancellationToken.None).GetAwaiter().GetResult();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
