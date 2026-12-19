using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.E2E;

[CollectionDefinition("MetadataEnv", DisableParallelization = true)]
public sealed class MetadataEnvCollection;

[Collection("MetadataEnv")]
public sealed class AgentPlatformIntegrationTests : IAsyncLifetime
{
    private const string Secret = "agent-platform-test-secret-key-at-least-32-chars";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-agent-platform-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _workspaceId = Guid.NewGuid();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _editor = null!;
    private string _editorId = string.Empty;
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
                    ["BootstrapAdmin:Username"] = "agent-admin",
                    ["BootstrapAdmin:Password"] = "AgentPass123!",
                    ["BootstrapAdmin:WorkspaceId"] = _workspaceId.ToString(),
                    ["BootstrapAdmin:WorkspaceName"] = "Agent Platform Workspace",
                    ["ConnectionStrings:Metadata"] = _postgres.GetConnectionString()
                })));

        await using (var scope = _factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<MetadataDbContext>().Database.MigrateAsync();

        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var admin = await identity.CreateUserAsync("ap-admin", "AgentPass123!", _workspaceId, Role.Admin, default);
        var editor = await identity.CreateUserAsync("ap-editor", "AgentPass123!", _workspaceId, Role.Editor, default);
        Assert.True(admin.Result.Succeeded && editor.Result.Succeeded);
        _editorId = editor.User!.Id;
        _admin = ClientFor(admin.User!.Id, Role.Admin);
        _editor = ClientFor(editor.User.Id, Role.Editor);
    }

    public async Task DisposeAsync()
    {
        _admin.Dispose();
        _editor.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", _previousMetadataConnection);
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Specification_to_implementation_workbench_enforces_approval_and_tracks_retries()
    {
        var createSpec = await _editor.PostAsJsonAsync("/api/agent/specifications", new
        {
            projectId = "customermgmt",
            title = "Customer Export Spec",
            requirementSummary = "Export customers as CSV",
            modelId = "gemini-hydrogen-medium",
            skills = new[] { "businessforge-spec" }
        });
        Assert.Equal(HttpStatusCode.Created, createSpec.StatusCode);
        var spec = await createSpec.Content.ReadFromJsonAsync<JsonElement>();
        var specId = spec.GetProperty("id").GetGuid();

        foreach (var action in new[] { "analyze", "research", "arena", "prototype", "review", "validate" })
        {
            var res = await _editor.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new
            {
                action,
                agentId = _editorId,
                specContent = "# Customer Export Spec\n## Acceptance\n- CSV export works"
            });
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }

        // Editor cannot approve; Admin cannot self-approve when assignedAgentId == actorId
        var editorApprove = await _editor.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "approve" });
        Assert.Equal(HttpStatusCode.Forbidden, editorApprove.StatusCode);

        var adminApprove = await _admin.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "approve", reviewNotes = "LGTM" });
        Assert.Equal(HttpStatusCode.OK, adminApprove.StatusCode);

        var handoff = await _editor.PostAsJsonAsync($"/api/agent/specifications/{specId:D}/transition", new { action = "handoff" });
        Assert.Equal(HttpStatusCode.OK, handoff.StatusCode);

        var createImpl = await _editor.PostAsJsonAsync("/api/agent/implementations", new
        {
            specTaskId = specId,
            title = "Implement CSV endpoint",
            dependsOn = Array.Empty<Guid>(),
            assignedAgentId = "coder-1",
            worktreePath = "/tmp/wt-csv"
        });
        Assert.Equal(HttpStatusCode.Created, createImpl.StatusCode);
        var implId = (await createImpl.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        foreach (var act in new[] { "assign", "start", "pause", "resume", "fail", "retry", "submit-review" })
        {
            var tr = await _editor.PostAsJsonAsync($"/api/agent/implementations/{implId:D}/transition", new { action = act });
            Assert.Equal(HttpStatusCode.OK, tr.StatusCode);
            if (act == "retry")
            {
                var retry = await tr.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Running", retry.GetProperty("status").GetString());
                Assert.Equal(1, retry.GetProperty("retryCount").GetInt32());

                var tasks = await _editor.GetFromJsonAsync<JsonElement>("/api/agent/implementations");
                var stored = Assert.Single(tasks.EnumerateArray(), item => item.GetProperty("id").GetGuid() == implId);
                Assert.Equal("Running", stored.GetProperty("status").GetString());
                Assert.Equal(1, stored.GetProperty("retryCount").GetInt32());
            }
        }
        var accept = await _admin.PostAsJsonAsync($"/api/agent/implementations/{implId:D}/transition", new
        {
            action = "accept",
            codeReviewNotes = "Verified implementation and retry counter.",
            testSummaryJson = "{\"passed\":1,\"failed\":0}",
            acceptanceEvidenceJson = "{\"receipt\":\"verified\"}",
        });
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var released = await _admin.PostAsJsonAsync($"/api/agent/implementations/{implId:D}/transition", new { action = "release" });
        var releasedBody = await released.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Released", releasedBody.GetProperty("status").GetString());
        Assert.Equal(1, releasedBody.GetProperty("retryCount").GetInt32());

        var upsertAgent = await _editor.PostAsJsonAsync("/api/agent/agents", new
        {
            agentKey = "coder-1",
            role = "Backend Implementer",
            modelId = "gemini-hydrogen-medium",
            currentWorkflow = "ImplementationFactory",
            currentTaskId = implId.ToString("D"),
            status = "Idle",
            loadedSkills = new[] { "businessforge-senior-dotnet" },
            availableTools = new[] { "run_command", "edit_file" },
            contextTokensUsed = 12000,
            contextTokenBudget = 128000,
            currentCheckpoint = "cp-1",
            lastCompletedAction = "release",
            nextAction = "await-next"
        });
        Assert.Equal(HttpStatusCode.OK, upsertAgent.StatusCode);
    }

    [Fact]
    public async Task Evaluation_scoring_and_fair_comparison_reject_critical_failures_and_compare_skills()
    {
        await _editor.PostAsJsonAsync("/api/evaluation/models", new
        {
            modelId = "strong-model", provider = "Google", displayName = "Strong Model", tier = "Pro",
            inputCostPer1K = 0.003m, outputCostPer1K = 0.012m, maxContextTokens = 256000
        });
        await _editor.PostAsJsonAsync("/api/evaluation/models", new
        {
            modelId = "weak-model", provider = "Google", displayName = "Weak Model", tier = "Lite",
            inputCostPer1K = 0.0002m, outputCostPer1K = 0.0008m, maxContextTokens = 128000
        });
        var scRes = await _editor.PostAsJsonAsync("/api/evaluation/scenarios", new
        {
            code = "EVAL-CUST-01", title = "Customer CRUD", description = "Fair benchmark",
            inputRequirement = "Build Customer CRUD", approvedSpecRef = "docs/specs/BF-APPLICATION-FACTORY-01/README.md",
            expectedChecks = new[] { "dotnet-test", "studio-tests" }
        });
        var scenarioId = (await scRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Critical security failure (< 50) must NOT be accepted even if other dimensions are 100
        var criticalScore = new EvaluationDimensionScores(100, 100, 100, 100, 100, 100, 100, 30, 100, 100, 100, 100, 100, 100, 100);
        var critRun = await _editor.PostAsJsonAsync("/api/evaluation/runs", new
        {
            scenarioId, modelId = "weak-model", skillMode = "None", loadedSkills = Array.Empty<string>(),
            worktreeId = "wt-weak-none", scores = criticalScore, explicitCriticalFailure = false,
            promptTokens = 4000, completionTokens = 1200, tokenSource = "Estimated",
            durationMs = 8000, retryCount = 1, regressionCount = 0
        });
        Assert.Equal(HttpStatusCode.Created, critRun.StatusCode);
        var critBody = await critRun.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(critBody.GetProperty("criticalFailure").GetBoolean());
        Assert.False(critBody.GetProperty("accepted").GetBoolean());

        // Weak model WITH relevant skill passes
        var passingScore = new EvaluationDimensionScores(90, 88, 92, 90, 95, 88, 90, 95, 94, 85, 92, 90, 88, 90, 95);
        var skillRun = await _editor.PostAsJsonAsync("/api/evaluation/runs", new
        {
            scenarioId, modelId = "weak-model", skillMode = "SingleRelevant", loadedSkills = new[] { "businessforge-senior-dotnet" },
            worktreeId = "wt-weak-skill", scores = passingScore, explicitCriticalFailure = false,
            promptTokens = 4500, completionTokens = 1100, tokenSource = "ProviderReported",
            durationMs = 6200, retryCount = 0, regressionCount = 0
        });
        Assert.Equal(HttpStatusCode.Created, skillRun.StatusCode);
        Assert.True((await skillRun.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accepted").GetBoolean());

        var comparison = await _editor.GetFromJsonAsync<JsonElement[]>("/api/evaluation/comparison");
        Assert.Single(comparison!);
        var skills = await _editor.GetFromJsonAsync<JsonElement[]>("/api/evaluation/skills");
        Assert.Equal(2, skills!.Length);

        var groqReg = await _editor.PostAsJsonAsync("/api/evaluation/models", new
        {
            modelId = "llama-3.3-70b-versatile", provider = "Groq", displayName = "Groq Llama 3.3 70B", tier = "Standard",
            inputCostPer1K = 0.00059m, outputCostPer1K = 0.00079m, maxContextTokens = 131072
        });
        Assert.Equal(HttpStatusCode.Created, groqReg.StatusCode);

        var liveMissing = await _editor.PostAsJsonAsync("/api/evaluation/runs/execute-live", new
        {
            scenarioId, modelId = "llama-3.3-70b-versatile", skillMode = "None",
            loadedSkills = Array.Empty<string>(), worktreeId = "wt-groq-missing"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, liveMissing.StatusCode);
        var liveBody = await liveMissing.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("MissingCredentials", liveBody.GetProperty("code").GetString());

        var comparisonAfter = await _editor.GetFromJsonAsync<JsonElement[]>("/api/evaluation/comparison");
        Assert.Single(comparisonAfter!);
    }

    [Fact]
    public async Task Operations_checkpoints_policies_and_health_enforce_permissions_and_recovery()
    {
        var cpRes = await _editor.PostAsJsonAsync("/api/operations/checkpoints", new
        {
            taskId = "BF-AGENT-WORKBENCH-01", agentKey = "coder-1", workflowStage = "Implementation",
            revisionSha = "a9ccf4b52eec16668c0c1b73173cc0150192b549",
            decisions = new[] { "Use MetadataDbContext" }, artifacts = new[] { "AgentWorkbenchEndpoints.cs" }, ttlHours = 24
        });
        Assert.Equal(HttpStatusCode.Created, cpRes.StatusCode);
        var cpId = (await cpRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var resume = await _editor.PostAsync($"/api/operations/checkpoints/{cpId:D}/resume", null);
        Assert.Equal(HttpStatusCode.OK, resume.StatusCode);
        Assert.True((await resume.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resumed").GetBoolean());

        var editorPolicy = await _editor.PutAsJsonAsync("/api/operations/policies", new
        {
            toolName = "run_command", allowedRoles = new[] { "Editor", "Admin" },
            requiresWorktreeIsolation = true, rateLimitPerMinute = 30, enabled = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, editorPolicy.StatusCode);

        var adminPolicy = await _admin.PutAsJsonAsync("/api/operations/policies", new
        {
            toolName = "run_command", allowedRoles = new[] { "Editor", "Admin" },
            requiresWorktreeIsolation = true, rateLimitPerMinute = 30, enabled = true
        });
        Assert.Equal(HttpStatusCode.OK, adminPolicy.StatusCode);

        var health = await _editor.GetFromJsonAsync<JsonElement>("/api/operations/health");
        Assert.Equal("Healthy", health.GetProperty("status").GetString());
        Assert.True(health.GetProperty("databaseReachable").GetBoolean());
    }

    [Fact]
    public async Task Dispatch_locks_the_current_approved_spec_version_and_content()
    {
        const string implementations = "/api/agent/implementations";
        const string original = "# Reviewed spec\n- Xuất khách hàng đúng phạm vi\n";
        const string replacement = "# Second approved revision\n- Export leads only\n";
        var originalSha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(original)));
        var updatedSha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(replacement)));
        using var created = await _editor.PostAsJsonAsync("/api/agent/specifications", new { projectId = "crm", title = "Pinned approval" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var transition = $"/api/agent/specifications/{id:D}/transition";

        Task<HttpResponseMessage> Approve(string content) =>
            _admin.PostAsJsonAsync(transition, new { action = "approve", specContent = content });
        Task<HttpResponseMessage> Dispatch(int version, string sha) => _editor.PostAsJsonAsync(implementations,
            new { specTaskId = id, title = "Implement pinned spec", expectedSpecVersion = version, expectedSpecSha256 = sha });

        using var approved = await Approve(original);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        using var wrong = await Dispatch(1, new string('0', 64));
        Assert.Equal(HttpStatusCode.Conflict, wrong.StatusCode);
        Assert.Equal("SPEC_APPROVAL_CONFLICT", (await wrong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        using var incomplete = await _editor.PostAsJsonAsync(implementations, new { specTaskId = id, title = "Incomplete", expectedSpecVersion = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        using var unknown = await _editor.PostAsJsonAsync(implementations,
            new { specTaskId = Guid.NewGuid(), title = "Unknown", expectedSpecVersion = 1, expectedSpecSha256 = originalSha });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Empty(await _editor.GetFromJsonAsync<JsonElement[]>(implementations) ?? []);

        using var pinned = await Dispatch(1, originalSha.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.Created, pinned.StatusCode);
        var result = await pinned.Content.ReadFromJsonAsync<JsonElement>();
        var firstId = result.GetProperty("id").GetGuid();
        Assert.Equal(1, result.GetProperty("specVersion").GetInt32());
        Assert.Equal(originalSha, result.GetProperty("specSha256").GetString());
        Assert.Equal(original, result.GetProperty("specContentSnapshot").GetString());

        using var edited = await _editor.PostAsJsonAsync(transition, new { action = "handoff", specContent = replacement });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        using var changedWithoutApproval = await Dispatch(1, updatedSha);
        Assert.Equal(HttpStatusCode.Conflict, changedWithoutApproval.StatusCode);
        using var revision = await _editor.PostAsJsonAsync(transition, new { action = "version", specContent = replacement });
        Assert.Equal(HttpStatusCode.OK, revision.StatusCode);
        using var approvedAgain = await Approve(replacement);
        Assert.Equal(HttpStatusCode.OK, approvedAgain.StatusCode);
        using var stale = await Dispatch(1, originalSha);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var second = await Dispatch(2, updatedSha);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var tasks = await _editor.GetFromJsonAsync<JsonElement[]>(implementations) ?? [];
        Assert.Equal(2, tasks.Length);
        var first = Assert.Single(tasks, item => item.GetProperty("id").GetGuid() == firstId);
        Assert.Equal(originalSha, first.GetProperty("specSha256").GetString());
        Assert.Equal(original, first.GetProperty("specContentSnapshot").GetString());

        // Serialize dispatch against a spec version change that already holds the row lock.
        await using var changingScope = _factory.Services.CreateAsyncScope();
        var changingDb = changingScope.ServiceProvider.GetRequiredService<MetadataDbContext>();
        await using var revisionChange = await changingDb.Database.BeginTransactionAsync();
        Assert.Equal(1, await changingDb.SpecificationTasks.Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Version, row => row.Version + 1)
                .SetProperty(row => row.ApprovedSpecVersion, (int?)null).SetProperty(row => row.ApprovedSpecSha256, (string?)null)));
        var concurrentDispatch = Dispatch(2, updatedSha);
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<MetadataDbContext>();
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM pg_stat_activity
            WHERE datname = current_database() AND pid <> pg_backend_pid() AND wait_event_type = 'Lock'
              AND query LIKE '%specification_tasks%' AND query LIKE '%FOR SHARE%'
            """).SingleAsync(wait.Token) == 0)
            await Task.Delay(25, wait.Token);
        await revisionChange.CommitAsync();
        using var afterVersionChange = await concurrentDispatch;
        Assert.Equal(HttpStatusCode.Conflict, afterVersionChange.StatusCode);
        Assert.Equal(2, await database.ImplementationTasks.CountAsync(row => row.WorkspaceId == _workspaceId));
        Assert.Equal(2, await database.AgentExecutionEvents.CountAsync(row => row.WorkspaceId == _workspaceId && row.EventType == "Planned"));
    }

    [Fact]
    public async Task Operations_health_returns_unavailable_metrics_when_postgres_stops()
    {
        const string path = "/api/operations/health";
        using var anonymous = _factory.CreateClient();
        using var healthy = await _editor.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, healthy.StatusCode);
        var report = await healthy.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", report.GetProperty("status").GetString());
        Assert.Equal(0, report.GetProperty("pendingGenerationJobs").GetInt32());

        await _postgres.StopAsync();

        using var denied = await anonymous.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var response = await _editor.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        report = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Degraded", report.GetProperty("status").GetString());
        Assert.False(report.GetProperty("databaseReachable").GetBoolean());
        foreach (var metric in new[] { "pendingGenerationJobs", "runningGenerationJobs", "activeAgents", "resumableCheckpoints" })
            Assert.Equal(JsonValueKind.Null, report.GetProperty(metric).ValueKind);
    }

    private HttpClient ClientFor(string userId, Role role)
    {
        var client = _factory.CreateClient();
        var tokens = _factory.Services.GetRequiredService<TokenService>();
        var token = tokens.GenerateTokenAsync(new User
        {
            Id = userId, UserName = userId, WorkspaceId = _workspaceId, Role = role, IsActive = true
        }, CancellationToken.None).GetAwaiter().GetResult();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
