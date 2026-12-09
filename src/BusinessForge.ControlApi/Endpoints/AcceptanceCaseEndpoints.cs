using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.Infrastructure.Persistence.Projects;
using BusinessForge.Infrastructure.Persistence.Testing;
using BusinessForge.ModelGen.Compilation;
using Microsoft.AspNetCore.Mvc;

namespace BusinessForge.ControlApi.Endpoints;

internal sealed record AcceptanceCaseDirectory(string Root);
internal sealed record SaveAcceptanceCaseRequest(string? ManifestSha256, ScenarioDraft? Draft);
internal sealed record RunAcceptanceCaseRequest(Dictionary<string, JsonElement>? Fixtures);

internal static class AcceptanceCaseEndpoints
{
    private const int MaxRequestSize = 64 * 1024;

    internal static void MapAcceptanceCaseEndpoints(this WebApplication app)
    {
        app.MapPut("/api/projects/{projectId}/revisions/{revisionId:guid}/acceptance-cases/{caseId}", SaveAsync)
            .RequireAuthorization(PolicyClaims.RequireEditor).WithMetadata(new RequestSizeLimitAttribute(MaxRequestSize));
        app.MapGet("/api/projects/{projectId}/revisions/{revisionId:guid}/acceptance-cases/{caseId}", ReadAsync)
            .RequireAuthorization(PolicyClaims.RequireEditor);
        app.MapPost("/api/projects/{projectId}/revisions/{revisionId:guid}/acceptance-cases/{caseId}/run", RunAsync)
            .RequireAuthorization(PolicyClaims.RequireEditor).WithMetadata(new RequestSizeLimitAttribute(MaxRequestSize));
    }

    private static async Task<IResult> SaveAsync(string projectId, Guid revisionId, string caseId,
        SaveAcceptanceCaseRequest request, [FromServices] AcceptanceCaseService service, CancellationToken cancellationToken)
    {
        if (request.Draft is not { } draft || draft.CaseId != caseId ||
            request.ManifestSha256 is not { Length: 64 } digest || !digest.All(Uri.IsHexDigit))
            return Failure(400, "INVALID_CASE_IDENTITY");
        try
        {
            var project = service.Scope(projectId);
            var revision = await service.LoadRevisionAsync(project, revisionId, cancellationToken);
            if (revision is null)
                return Failure(404, "CASE_REVISION_NOT_FOUND");
            if (!string.Equals(digest, revision.Digest, StringComparison.OrdinalIgnoreCase))
                return Failure(409, "CASE_REVISION_DIGEST_CONFLICT");
            var invalid = await ManifestScenarioPreview.ValidateAsync(
                projectId, revision.CanonicalSnapshot, ToScenario(draft), cancellationToken);
            if (invalid is not null)
                return Failure(422, invalid);
            IAcceptanceCaseStore store = service.Store(project);
            return Response(await store.SaveAsync(draft, new(project, revisionId, digest), cancellationToken));
        }
        catch (ArgumentException)
        {
            return Failure(400, "INVALID_CASE_IDENTITY");
        }
    }

    private static async Task<IResult> ReadAsync(string projectId, Guid revisionId, string caseId,
        [FromServices] AcceptanceCaseService service, CancellationToken cancellationToken)
    {
        try
        {
            var project = service.Scope(projectId);
            if (await service.LoadRevisionAsync(project, revisionId, cancellationToken) is null)
                return Failure(404, "CASE_REVISION_NOT_FOUND");
            IAcceptanceCaseReader store = service.Store(project);
            return Response(await store.FindAsync(project, revisionId, caseId, cancellationToken));
        }
        catch (ArgumentException)
        {
            return Failure(400, "INVALID_CASE_IDENTITY");
        }
    }

    private static async Task<IResult> RunAsync(string projectId, Guid revisionId, string caseId,
        RunAcceptanceCaseRequest request, [FromServices] AcceptanceCaseService service, CancellationToken cancellationToken)
    {
        if (request.Fixtures is not { Count: <= 256 } fixtures)
            return Failure(400, "INVALID_FIXTURE_SET");
        try
        {
            var project = service.Scope(projectId);
            var revision = await service.LoadRevisionAsync(project, revisionId, cancellationToken);
            if (revision is null)
                return Failure(404, "CASE_REVISION_NOT_FOUND");
            IAcceptanceCaseReader store = service.Store(project);
            var result = await store.FindAsync(project, revisionId, caseId, cancellationToken);
            if (result.Value is not { } saved)
                return Response(result);

            // Expected belongs to the immutable saved case; run accepts fixtures only.
            var verified = await service.VerifiedPinAsync(project, revisionId, cancellationToken);
            if (verified?.IrDigest != saved.IrDigest || verified.Revision != saved.Revision)
                return Failure(409, "CASE_REVISION_CHANGED");
            return Results.Ok(await ManifestScenarioPreview.RunAsync(projectId, revision.CanonicalSnapshot,
                saved.IrDigest, ToScenario(saved.Draft), fixtures, cancellationToken));
        }
        catch (ArgumentException)
        {
            return Failure(400, "INVALID_CASE_IDENTITY");
        }
    }

    private static ManifestScenario ToScenario(ScenarioDraft draft) => new(draft.CaseId, draft.FeatureId,
        draft.Profile, draft.WorkflowId, draft.RuleIds, draft.Given, draft.Input, draft.Expected, draft.FixtureRefs);

    private static IResult Response(ContractResult<VersionedAcceptanceCase> result) => result.Status switch
    {
        ContractStatus.Success => Results.Ok(result.Value),
        ContractStatus.Conflict => Failure(409, result.Diagnostics[0].Code),
        ContractStatus.NotFound => Failure(404, result.Diagnostics[0].Code),
        ContractStatus.Forbidden => Failure(403, result.Diagnostics[0].Code),
        ContractStatus.Rejected => Failure(422, result.Diagnostics[0].Code),
        _ => Failure(503, result.Diagnostics[0].Code)
    };

    private static IResult Failure(int status, string code) => Results.Json(new { code, error = code }, statusCode: status);
}

internal sealed class AcceptanceCaseService(
    WorkspaceAccessor workspace, ProjectRegistry projects, ProjectRevisionStore revisions,
    IAcceptanceRevisionResolver resolver, AcceptanceCaseDirectory directory)
{
    internal WorkspaceProject Scope(string projectId) => new(workspace.GetRequiredWorkspaceId(), projectId);

    internal async Task<Persistence.Models.ProjectRevision?> LoadRevisionAsync(
        WorkspaceProject project, Guid id, CancellationToken cancellationToken) =>
        await projects.GetAsync(project.WorkspaceId, project.ProjectId, cancellationToken) is null
            ? null
            : await revisions.GetAsync(project.WorkspaceId, project.ProjectId, id, cancellationToken);

    internal FileAcceptanceCaseStore Store(WorkspaceProject project) => new(directory.Root, project.WorkspaceId, resolver);

    internal Task<AcceptanceRevisionPin?> VerifiedPinAsync(
        WorkspaceProject project, Guid id, CancellationToken cancellationToken) =>
        resolver.FindAsync(project, id, cancellationToken);
}
