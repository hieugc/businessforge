using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.PostgreSql;

namespace BusinessForge.ControlApi.Tests.E2E;

[Collection("MetadataEnv")]
public sealed partial class GenerationJobRoutesIntegrationTests : IAsyncLifetime
{
    private const string Secret = "generation-route-test-secret-key-at-least-32-chars";
    private readonly string? _previousJwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
    private readonly string? _previousRoot = Environment.GetEnvironmentVariable("BUSINESSFORGE_ROOT");
    private readonly string? _previousMetadataConnection = Environment.GetEnvironmentVariable("ConnectionStrings__Metadata");
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bf-generation-routes-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _workspaceId = Guid.NewGuid();
    private readonly Guid _otherWorkspaceId = Guid.NewGuid();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private Guid _adminId;
    private HttpClient _editor = null!;
    private HttpClient _viewer = null!;
    private HttpClient _otherWorkspaceViewer = null!;
    private string? _otherEditorId;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Directory.CreateDirectory(_root);
        Environment.SetEnvironmentVariable("JWT_SECRET", Secret);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _root);
        Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", _postgres.GetConnectionString());
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["BootstrapAdmin:Username"] = "generation-admin",
                    ["BootstrapAdmin:Password"] = "GenerationPass123!",
                    ["BootstrapAdmin:WorkspaceId"] = _workspaceId.ToString(),
                    ["BootstrapAdmin:WorkspaceName"] = "Generation Workspace",
                    ["ConnectionStrings:Metadata"] = _postgres.GetConnectionString()
                })));

        await using (var scope = _factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<MetadataDbContext>().Database.MigrateAsync();

        var identity = _factory.Services.GetRequiredService<IdentityService>();
        var editor = await identity.CreateUserAsync("generation-editor", "GenerationPass123!", _workspaceId, Role.Editor, default);
        var viewer = await identity.CreateUserAsync("generation-viewer", "GenerationPass123!", _workspaceId, Role.Viewer, default);
        var other = await identity.CreateUserAsync("other-viewer", "GenerationPass123!", _otherWorkspaceId, Role.Viewer, default);
        Assert.True(editor.Result.Succeeded);
        Assert.True(viewer.Result.Succeeded);
        Assert.True(other.Result.Succeeded);
        var otherEditor = await identity.CreateUserAsync("other-editor", "GenerationPass123!", _otherWorkspaceId, Role.Editor, default);
        Assert.True(otherEditor.Result.Succeeded);
        _otherEditorId = otherEditor.User!.Id;
        var admin = await identity.CreateUserAsync("revision-review-admin", "GenerationPass123!", _workspaceId, Role.Admin, default);
        Assert.True(admin.Result.Succeeded);
        _adminId = Guid.Parse(admin.User!.Id);
        _admin = ClientFor(admin.User.Id, _workspaceId, Role.Admin);
        _editor = ClientFor(editor.User!.Id, _workspaceId, Role.Editor);
        _viewer = ClientFor(viewer.User!.Id, _workspaceId, Role.Viewer);
        _otherWorkspaceViewer = ClientFor(other.User!.Id, _otherWorkspaceId, Role.Viewer);
    }

    public async Task DisposeAsync()
    {
        _admin.Dispose();
        _editor.Dispose();
        _viewer.Dispose();
        _otherWorkspaceViewer.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        Directory.Delete(_root, recursive: true);
        Environment.SetEnvironmentVariable("JWT_SECRET", _previousJwtSecret);
        Environment.SetEnvironmentVariable("BUSINESSFORGE_ROOT", _previousRoot);
        Environment.SetEnvironmentVariable("ConnectionStrings__Metadata", _previousMetadataConnection);
    }

    [Fact]
    public async Task Artifact_content_is_authorized_and_hash_verified_over_http()
    {
        var projects = _factory.Services.GetRequiredService<ProjectRegistry>();
        var project = await projects.CreateAsync(_workspaceId, new CreateProjectRequest("artifact-project", "Artifact Project", null));
        var snapshot = (await projects.GetManifestSnapshotAsync(_workspaceId, project.Id))!;
        Guid jobId;
        int attemptCount;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var jobs = scope.ServiceProvider.GetRequiredService<GenerationJobRegistry>();
            var created = await jobs.CreateAsync(_workspaceId, "artifact-route-key", project.Id, snapshot.Version, snapshot.Sha256, snapshot.Content);
            jobId = created.Job.Id;
            var claimed = await jobs.ClaimNextAsync("route-worker");
            attemptCount = claimed!.AttemptCount;
        }

        var store = _factory.Services.GetRequiredService<GenerationArtifactStore>();
        var input = await store.WriteAsync(_workspaceId, jobId, "source", "src/Generated.cs",
            new MemoryStream(Encoding.UTF8.GetBytes("public sealed class Generated;")));
        await using (var scope = _factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<GenerationJobRegistry>()
                .CompleteAsync(jobId, "route-worker", attemptCount, [input]);

        await using var readScope = _factory.Services.CreateAsyncScope();
        var job = (await readScope.ServiceProvider.GetRequiredService<GenerationJobRegistry>().GetAsync(_workspaceId, jobId))!;
        var artifact = Assert.Single(job.Artifacts);
        var contentPath = $"/api/generation-jobs/{jobId}/artifacts/{artifact.Id}/content";
        var response = await _viewer.GetAsync(contentPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public sealed class Generated;", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _otherWorkspaceViewer.GetAsync(contentPath)).StatusCode);

        var file = Path.Combine(_root, ".businessforge", "generation-artifacts", _workspaceId.ToString("D"), jobId.ToString("D"), "src", "Generated.cs");
        await File.WriteAllTextAsync(file, "tampered");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _viewer.GetAsync(contentPath)).StatusCode);
    }

    [Fact]
    public async Task Create_replay_conflict_and_workspace_scoped_reads_work_over_http()
    {
        var projects = _factory.Services.GetRequiredService<ProjectRegistry>();
        var project = await projects.CreateAsync(_workspaceId, new CreateProjectRequest("generation-project", "Generation Project", null));
        var snapshot = (await projects.GetManifestSnapshotAsync(_workspaceId, project.Id))!;
        var path = $"/api/projects/{project.Id}/generation-jobs";
        var payload = new { ManifestVersion = snapshot.Version, ManifestSha256 = snapshot.Sha256 };

        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
        request.Headers.Add("Idempotency-Key", "route-key-1");
        var created = await _editor.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<GenerationJobResponse>();
        Assert.NotNull(body);
        Assert.Equal(snapshot.Sha256, body.ManifestSha256);
        Assert.Equal(ArchitectureProfileCatalog.SupportedProfileId, body.ArchitectureProfileId);
        Assert.Equal(ArchitectureProfileCatalog.SupportedProfileVersion, body.ArchitectureProfileVersion);
        Assert.Equal(64, body.ArchitectureProfileSha256!.Length);
        Assert.Equal(64, body.ToolchainSha256!.Length);
        Assert.Equal(64, body.GenerationOptionsSha256!.Length);
        Assert.Equal("manifest-only", body.GenerationOptions!.Value.GetProperty("mode").GetString());

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var pinned = await scope.ServiceProvider.GetRequiredService<GenerationJobRegistry>()
                .GetAsync(_workspaceId, body.Id);
            Assert.NotNull(pinned);
            Assert.NotNull(pinned!.ArchitectureProfileSnapshot);
            Assert.NotNull(pinned.ToolchainSnapshot);
            Assert.Equal(body.GenerationOptionsSha256, pinned.GenerationOptionsSha256);
            Assert.Equal(body.GenerationOptions.Value.GetRawText(), pinned.GenerationOptionsSnapshot);
        }

        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
        replayRequest.Headers.Add("Idempotency-Key", "route-key-1");
        var replay = await _editor.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(body.Id, (await replay.Content.ReadFromJsonAsync<GenerationJobResponse>())!.Id);

        using var changedRequest = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { ManifestVersion = snapshot.Version, ManifestSha256 = new string('a', 64) })
        };
        changedRequest.Headers.Add("Idempotency-Key", "route-key-1");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _editor.SendAsync(changedRequest)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _viewer.GetAsync($"/api/generation-jobs/{body.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _otherWorkspaceViewer.GetAsync($"/api/generation-jobs/{body.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _viewer.PostAsJsonAsync(path, payload)).StatusCode);

        await projects.UpdateSettingsAsync(_workspaceId, project.Id, new ProjectSettings { BuildConfiguration = "Release" });
        using var changedOptions = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
        changedOptions.Headers.Add("Idempotency-Key", "route-key-1");
        Assert.Equal(HttpStatusCode.Conflict, (await _editor.SendAsync(changedOptions)).StatusCode);
        var stillPinned = await _viewer.GetFromJsonAsync<GenerationJobResponse>($"/api/generation-jobs/{body.Id}");
        Assert.Equal("Debug", stillPinned!.GenerationOptions!.Value.GetProperty("requestedBuildConfiguration").GetString());
        Assert.Equal(body.GenerationOptionsSha256, stillPinned.GenerationOptionsSha256);

        await projects.UpdateSettingsAsync(_workspaceId, project.Id, new ProjectSettings { DatabaseProvider = "SQLite" });
        using var unsupported = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
        unsupported.Headers.Add("Idempotency-Key", "route-unsupported-options");
        var rejected = await _editor.SendAsync(unsupported);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        var diagnostic = await rejected.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("UnsupportedGenerationOptions", diagnostic.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Generation_uses_the_latest_workspace_project_revision_snapshot()
    {
        var projects = _factory.Services.GetRequiredService<ProjectRegistry>();
        var project = await projects.CreateAsync(
            _workspaceId, new CreateProjectRequest("revision-generation", "Revision Generation", null));

        var initialResponse = await _viewer.GetAsync($"/api/projects/{project.Id}/manifest");
        Assert.Equal(HttpStatusCode.OK, initialResponse.StatusCode);
        var initial = await initialResponse.Content.ReadFromJsonAsync<ProjectManifestResponse>();
        Assert.NotNull(initial);
        Assert.Null(initial.RevisionId);

        const string updated = "{\"schemaVersion\":\"1.0\",\"project\":\"revision-generation\",\"description\":\"Updated\",\"types\":[],\"entities\":[{\"name\":\"Lead\",\"fields\":[{\"name\":\"Id\",\"type\":\"uuid\",\"required\":true}]}]}";
        var digest = Digest(updated);
        var revisionResponse = await _editor.PostAsJsonAsync(
            $"/api/projects/{project.Id}/revisions",
            new CommitProjectRevisionRequest(initial.RevisionId, updated, digest));
        Assert.Equal(HttpStatusCode.Created, revisionResponse.StatusCode);
        var revision = await revisionResponse.Content.ReadFromJsonAsync<ProjectRevision>();
        Assert.NotNull(revision);

        var latestResponse = await _viewer.GetAsync($"/api/projects/{project.Id}/manifest");
        var latest = await latestResponse.Content.ReadFromJsonAsync<ProjectManifestResponse>();
        Assert.Equal(revision.Id, latest!.RevisionId);
        Assert.Equal(digest, latest.Digest);
        Assert.Equal(updated, latest.CanonicalSnapshot);

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/projects/{project.Id}/generation-jobs")
        {
            Content = JsonContent.Create(new { ManifestVersion = "1.0", ManifestSha256 = digest })
        };
        request.Headers.Add("Idempotency-Key", "revision-generation-key");
        var enqueue = await _editor.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, enqueue.StatusCode);
        var job = await enqueue.Content.ReadFromJsonAsync<GenerationJobResponse>();
        Assert.NotNull(job);
        Assert.Equal(digest, job.ManifestSha256);

        await using var scope = _factory.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<GenerationJobRegistry>()
            .GetAsync(_workspaceId, job.Id);
        Assert.Equal(updated, stored!.ManifestSnapshot);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _otherWorkspaceViewer.GetAsync($"/api/projects/{project.Id}/manifest")).StatusCode);
    }

    [Fact]
    public async Task Project_revision_commit_is_workspace_scoped_and_conflicts_on_same_base()
    {
        var projects = _factory.Services.GetRequiredService<ProjectRegistry>();
        var project = await projects.CreateAsync(
            _workspaceId, new CreateProjectRequest("revision-project", "Revision Project", null));
        var path = $"/api/projects/{project.Id}/revisions";
        const string rootSnapshot = "{\"schemaVersion\":\"1.0\",\"project\":\"revision-project\",\"entities\":[],\"description\":\"Root\"}";
        var rootResponse = await _editor.PostAsJsonAsync(path,
            new CommitProjectRevisionRequest(null, rootSnapshot, Digest(rootSnapshot)));
        Assert.Equal(HttpStatusCode.Created, rootResponse.StatusCode);
        var root = await rootResponse.Content.ReadFromJsonAsync<ProjectRevision>();
        Assert.NotNull(root);

        const string invalid = """
            {"schemaVersion":"1.0","project":"revision-project","entities":[{"name":"Lead","fields":[{"name":"Id","type":"NoSuchType","required":true}]}]}
            """;
        var rejected = await _editor.PostAsJsonAsync(path,
            new CommitProjectRevisionRequest(root.Id, invalid, Digest(invalid)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        var diagnostics = await rejected.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("MANIFEST_SEMANTIC_INVALID", diagnostics.GetProperty("code").GetString());
        Assert.NotEmpty(diagnostics.GetProperty("diagnostics").EnumerateArray().ToArray());
        var headAfterRejection = await _viewer.GetFromJsonAsync<ProjectRevision>($"/api/projects/{project.Id}/revisions/head");
        Assert.Equal(root.Id, headAfterRejection!.Id);
        Assert.Equal(rootSnapshot, headAfterRejection.CanonicalSnapshot);

        const string writerOne = "{\"schemaVersion\":\"1.0\",\"project\":\"revision-project\",\"entities\":[],\"description\":\"First writer\"}";
        const string writerTwo = "{\"schemaVersion\":\"1.0\",\"project\":\"revision-project\",\"entities\":[],\"description\":\"Second writer\"}";
        var responses = await Task.WhenAll(
            _editor.PostAsJsonAsync(path,
                new CommitProjectRevisionRequest(root.Id, writerOne, Digest(writerOne))),
            _editor.PostAsJsonAsync(path,
                new CommitProjectRevisionRequest(root.Id, writerTwo, Digest(writerTwo))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

        var headResponse = await _viewer.GetAsync($"/api/projects/{project.Id}/revisions/head");
        Assert.Equal(HttpStatusCode.OK, headResponse.StatusCode);
        var head = await headResponse.Content.ReadFromJsonAsync<ProjectRevision>();
        Assert.NotNull(head);
        Assert.Contains(responses, response =>
            response.StatusCode == HttpStatusCode.Created &&
            response.Headers.Location?.ToString().EndsWith(head.Id.ToString(), StringComparison.OrdinalIgnoreCase) == true);

        Assert.Equal(HttpStatusCode.NotFound,
            (await _otherWorkspaceViewer.GetAsync($"/api/projects/{project.Id}/revisions/head")).StatusCode);

        var historyPath = $"/api/projects/{project.Id}/revisions/{root.Id}";
        var original = await _editor.GetFromJsonAsync<ProjectRevision>(historyPath);
        Assert.Equal(root.Id, original!.Id);
        Assert.Equal(rootSnapshot, original.CanonicalSnapshot);
        Assert.Equal(HttpStatusCode.Forbidden, (await _viewer.GetAsync(historyPath)).StatusCode);
        using var foreignEditor = ClientFor(_otherEditorId!, _otherWorkspaceId, Role.Editor);
        Assert.Equal(HttpStatusCode.NotFound, (await foreignEditor.GetAsync(historyPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _editor.GetAsync($"/api/projects/{project.Id}/revisions/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Revision_approval_rejects_stale_or_non_admin_and_keeps_one_append_only_receipt()
    {
        var projects = _factory.Services.GetRequiredService<ProjectRegistry>();
        var project = await projects.CreateAsync(
            _workspaceId, new CreateProjectRequest("approval-project", "Approval Project", null));
        var revisions = $"/api/projects/{project.Id}/revisions";
        var approvals = $"/api/projects/{project.Id}/revision-approvals";
        const string first = """
            {"schemaVersion":"1.0","project":"approval-project","entities":[],"description":"First"}
            """;
        const string second = """
            {"schemaVersion":"1.0","project":"approval-project","entities":[],"description":"Second"}
            """;
        var created = await _editor.PostAsJsonAsync(revisions, new CommitProjectRevisionRequest(null, first, Digest(first)));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var root = await created.Content.ReadFromJsonAsync<ProjectRevision>();
        Assert.NotNull(root);
        var advanced = await _editor.PostAsJsonAsync(revisions, new CommitProjectRevisionRequest(root.Id, second, Digest(second)));
        Assert.Equal(HttpStatusCode.Created, advanced.StatusCode);
        var head = await advanced.Content.ReadFromJsonAsync<ProjectRevision>();
        Assert.NotNull(head);

        var reviewPath = $"{revisions}/{head.Id}/permission-review";
        Assert.Equal(HttpStatusCode.Forbidden, (await _viewer.GetAsync(reviewPath)).StatusCode);
        using var reviewResponse = await _editor.GetAsync(reviewPath);
        Assert.Equal(HttpStatusCode.OK, reviewResponse.StatusCode);
        var review = await reviewResponse.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(head.Id, review.GetProperty("revisionId").GetGuid());
        Assert.Equal(root.Id, review.GetProperty("parentRevisionId").GetGuid());
        Assert.Equal(head.Id, review.GetProperty("headRevisionId").GetGuid());
        Assert.Equal(head.Digest, review.GetProperty("digest").GetString());
        Assert.Equal(0, review.GetProperty("changes").GetArrayLength());

        static object Approval(ProjectRevision item, string? digest=null) =>
            new { RevisionId=item.Id, ExpectedHeadRevisionId=item.Id, Digest=digest??item.Digest };

        Assert.Equal(HttpStatusCode.Forbidden, (await _editor.PostAsJsonAsync(approvals, Approval(head))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync(approvals, Approval(root))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync(approvals, Approval(head,Digest(first)))).StatusCode);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MetadataDbContext>();
        Assert.False(await db.ProjectRevisionApprovals.AnyAsync());

        var approved = await _admin.PostAsJsonAsync(approvals, Approval(head));
        var replay = await _admin.PostAsJsonAsync(approvals, Approval(head));
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var receipt = await approved.Content.ReadFromJsonAsync<
            BusinessForge.Application.Features.Projects.Validate.RevisionApprovalReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(receipt, await replay.Content.ReadFromJsonAsync<
            BusinessForge.Application.Features.Projects.Validate.RevisionApprovalReceipt>());
        Assert.Equal(head.Id, receipt.RevisionId);
        Assert.Equal(head.Digest, receipt.Digest);
        Assert.Equal(_adminId, receipt.ApprovedBy);
        Assert.Equal(1, await db.ProjectRevisionApprovals.CountAsync());

        var immutable = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("DELETE FROM project_revision_approvals"));
        Assert.Equal("55000", immutable.SqlState);
    }

    private static string Digest(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

    private HttpClient ClientFor(string userId, Guid workspaceId, Role role)
    {
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "businessforge",
            audience: "businessforge",
            claims:
            [
                new(JwtRegisteredClaimNames.Sub, userId),
                new("workspace_id", workspaceId.ToString()),
                new("role", role.ToString())
            ],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256)));
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
