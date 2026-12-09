using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Features.Projects;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Infrastructure.Persistence.Projects;

namespace BusinessForge.Mcp;

public sealed record McpSessionContext(Guid WorkspaceId, Guid ActorId, string Role);

public sealed record McpProjectDescriptor(
    string ProjectId,
    Guid WorkspaceId,
    Guid? RevisionId,
    string ManifestSha256,
    int EntityCount,
    IReadOnlyList<string> TaskIds);

public sealed record McpRunGenerationRequest(
    string ProjectId,
    string Operation,
    Guid? RevisionId,
    string ManifestSha256,
    string IdempotencyKey,
    string? ProfileId = null,
    string? ProfileVersion = null);

public sealed record McpToolResult(
    Guid? JobId,
    string Status,
    string Summary,
    IReadOnlyList<GenerationArtifactResponse> ArtifactRefs);

public sealed class FactoryTools(
    ProjectRegistry projects,
    ProjectRevisionStore revisions,
    GenerationJobRegistry jobs,
    ArchitectureProfileCatalog profileCatalog,
    IReadOnlyList<string>? knownTaskIds = null)
{
    private static readonly HashSet<string> AllowedOperations = new(StringComparer.Ordinal)
    {
        "describe_project", "run_generation", "review_diff", "apply_reviewed"
    };

    private readonly IReadOnlyList<string> _knownTaskIds = knownTaskIds ?? Array.Empty<string>();

    public async Task<ContractResult<McpProjectDescriptor>> DescribeProjectAsync(
        string projectId, McpSessionContext ctx, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ctx.WorkspaceId == Guid.Empty || ctx.ActorId == Guid.Empty)
            return Fail<McpProjectDescriptor>(ContractStatus.Forbidden, "FORBIDDEN", "Phiên MCP thiếu workspace hoặc actor hợp lệ.");
        if (string.IsNullOrWhiteSpace(projectId))
            return Fail<McpProjectDescriptor>(ContractStatus.Rejected, "INVALID_ARGUMENTS", "projectId không được để trống.");

        ProjectSummary? summary;
        try
        {
            summary = await projects.GetAsync(ctx.WorkspaceId, projectId.Trim(), cancellationToken);
        }
        catch (ArgumentException ex)
        {
            return Fail<McpProjectDescriptor>(ContractStatus.Rejected, "INVALID_ARGUMENTS", ex.Message);
        }

        if (summary is null)
            return Fail<McpProjectDescriptor>(ContractStatus.NotFound, "NOT_FOUND", "Không tìm thấy project trong workspace hiện tại.");

        var head = await revisions.GetHeadAsync(ctx.WorkspaceId, summary.Id, cancellationToken);
        string digest;
        if (head is not null)
        {
            digest = head.Digest;
        }
        else
        {
            var snapshot = await projects.GetManifestSnapshotAsync(ctx.WorkspaceId, summary.Id, cancellationToken);
            if (snapshot is null)
                return Fail<McpProjectDescriptor>(ContractStatus.NotFound, "NOT_FOUND", "Project chưa có manifest snapshot.");
            digest = snapshot.Sha256;
        }

        return new(ContractStatus.Success, new McpProjectDescriptor(
            summary.Id, ctx.WorkspaceId, head?.Id, digest, summary.EntityCount, _knownTaskIds), Array.Empty<ContractDiagnostic>());
    }

    public async Task<ContractResult<McpToolResult>> RunGenerationAsync(
        McpRunGenerationRequest request, McpSessionContext ctx, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ctx.WorkspaceId == Guid.Empty || ctx.ActorId == Guid.Empty)
            return Fail<McpToolResult>(ContractStatus.Forbidden, "FORBIDDEN", "Phiên MCP thiếu workspace hoặc actor hợp lệ.");
        if (!AllowedOperations.Contains(request.Operation) || request.Operation == "describe_project")
            return Fail<McpToolResult>(ContractStatus.Rejected, "UNSUPPORTED_OPERATION", "Thao tác không nằm trong danh sách allowlist của MCP.");
        if (!string.Equals(ctx.Role, "Editor", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(ctx.Role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Fail<McpToolResult>(ContractStatus.Forbidden, "FORBIDDEN", "Tài khoản không có quyền chạy generation.");
        }
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 200)
            return Fail<McpToolResult>(ContractStatus.Rejected, "INVALID_ARGUMENTS", "IdempotencyKey không hợp lệ.");

        ProjectSettings? settings;
        try
        {
            settings = await projects.GetSettingsForGenerationAsync(ctx.WorkspaceId, request.ProjectId.Trim(), cancellationToken);
        }
        catch (ArgumentException ex)
        {
            return Fail<McpToolResult>(ContractStatus.Rejected, "INVALID_ARGUMENTS", ex.Message);
        }

        if (settings is null)
            return Fail<McpToolResult>(ContractStatus.NotFound, "NOT_FOUND", "Không tìm thấy project trong workspace hiện tại.");

        var head = await revisions.GetHeadAsync(ctx.WorkspaceId, request.ProjectId.Trim(), cancellationToken);
        ManifestSnapshot? snapshot;
        if (head is not null)
        {
            if (request.RevisionId.HasValue && request.RevisionId.Value != head.Id)
                return Fail<McpToolResult>(ContractStatus.Conflict, "REVISION_MISMATCH", "RevisionId không khớp head hiện tại.");
            using var doc = JsonDocument.Parse(head.CanonicalSnapshot);
            snapshot = new ManifestSnapshot(doc.RootElement.GetProperty("schemaVersion").GetString()!, head.Digest, head.CanonicalSnapshot);
        }
        else
        {
            snapshot = await projects.GetManifestSnapshotAsync(ctx.WorkspaceId, request.ProjectId.Trim(), cancellationToken);
        }

        if (snapshot is null)
            return Fail<McpToolResult>(ContractStatus.NotFound, "NOT_FOUND", "Project chưa có manifest snapshot.");
        if (!string.Equals(snapshot.Sha256, request.ManifestSha256, StringComparison.OrdinalIgnoreCase))
            return Fail<McpToolResult>(ContractStatus.Rejected, "DIGEST_MISMATCH", "ManifestSha256 không khớp bản hiện hành.");

        var profile = profileCatalog.Resolve(
            request.ProfileId ?? settings.ArchitectureProfileId,
            request.ProfileVersion ?? settings.ArchitectureProfileVersion);
        var options = PinnedGenerationOptions.From(settings, starterEnabled: false);

        try
        {
            var (job, _) = await jobs.CreateAsync(
                ctx.WorkspaceId, request.IdempotencyKey, request.ProjectId.Trim(),
                snapshot.Version, snapshot.Sha256, snapshot.Content, profile, options, cancellationToken);
            var response = GenerationJobResponse.From(job);
            return new(ContractStatus.Success,
                new McpToolResult(response.Id, response.Status, $"Enqueued {request.Operation} for {response.ProjectId}", response.ArtifactRefs),
                Array.Empty<ContractDiagnostic>());
        }
        catch (IdempotencyConflictException)
        {
            return Fail<McpToolResult>(ContractStatus.Conflict, "IDEMPOTENCY_CONFLICT", "IdempotencyKey đã dùng cho yêu cầu khác.");
        }
        catch (ArgumentException ex)
        {
            return Fail<McpToolResult>(ContractStatus.Rejected, "INVALID_ARGUMENTS", ex.Message);
        }
    }

    private static ContractResult<T> Fail<T>(ContractStatus status, string code, string message) =>
        new(status, default, [new ContractDiagnostic(code, message)]);
}
