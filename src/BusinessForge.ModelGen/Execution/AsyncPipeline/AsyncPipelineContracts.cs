/// <summary>Operations that are safe to classify when partitioning an awaited business pipeline.</summary>
public enum AsyncPipelineOperationKind
{
    Read,
    Write,
    ExternalCall,
    BackgroundJob,
    Validation
}

/// <summary>
/// A validated execution node. Read nodes must identify the DbContext instance they use;
/// two operations over the same DbContext are never emitted into one parallel stage.
/// </summary>
public sealed record AsyncPipelineNode(
    string Id,
    AsyncPipelineOperationKind Kind,
    IReadOnlyList<string> DependsOn,
    string? DbContextKey = null,
    int RetryCount = 0,
    int RetryDelayMs = 0,
    int TimeoutMs = 0);

/// <summary>A topologically ordered stage in an awaited pipeline.</summary>
public sealed record AsyncPipelineStage(
    int Index,
    string Mode,
    int MaxDegree,
    IReadOnlyList<string> NodeIds,
    IReadOnlyList<string> OutputSlots);

/// <summary>
/// Runtime boundary used by the generated handler. Implementations resolve typed callables
/// from the feature/method registry and must pass the supplied cancellation token downstream.
/// </summary>
public interface IAsyncExecutionNodeExecutor
{
    Task<object?> ExecuteAsync(
        string nodeId,
        IReadOnlyDictionary<string, object?> dependencyResults,
        CancellationToken cancellationToken);
}
