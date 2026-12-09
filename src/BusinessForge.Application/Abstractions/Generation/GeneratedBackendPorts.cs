using BusinessForge.Application.Features.Catalog;

namespace BusinessForge.Application.Abstractions.Generation;

// Tasks: BE-02
/// <summary>Opt-in delete capability; does not replace the existing catalog reader/writer ports.</summary>
public interface IWorkspaceCatalogDeleter
{
    /// <summary>Authorize before lookup and atomically enforce the supplied concurrency precondition.</summary>
    Task<CatalogResult<bool>> DeleteAsync(
        CatalogActor actor, Guid id, string? expectedETag, CancellationToken cancellationToken);
}

// Tasks: BE-04
/// <summary>A stable business-rule violation, including errors translated from a conflicting write.</summary>
public sealed record GeneratedRuleViolation(string RuleId, string Code, string? Field, string Message);

// Tasks: BE-04
/// <summary>
/// Application-defined asynchronous checks may read through injected ports but may not mutate state.
/// Domain invariants and transactional constraint enforcement remain in their respective layers.
/// </summary>
public interface IGeneratedCommandRule<in TCommand>
{
    Task<IReadOnlyList<GeneratedRuleViolation>> EvaluateAsync(
        TCommand command, WorkspaceProject project, Guid actorId, CancellationToken cancellationToken);
}

// Tasks: BE-05
public sealed record WorkflowTransitionRequest<TTrigger>(Guid EntityId, TTrigger Trigger, string ExpectedVersion);

// Tasks: BE-05
public sealed record WorkflowTransitionState<TState>(TState State, string Version);

// Tasks: BE-05
/// <summary>
/// Applies a declared transition inside the authorized scope; state and events commit once.
/// Invalid triggers, denied guards and stale versions may not mutate state or emit an event.
/// </summary>
public interface IWorkflowTransitionHandler<TState, TTrigger>
{
    Task<ContractResult<WorkflowTransitionState<TState>>> FireAsync(
        WorkflowTransitionRequest<TTrigger> request, WorkspaceProject project, Guid actorId,
        CancellationToken cancellationToken);
}
