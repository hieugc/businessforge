namespace BusinessForge.Application.Features.Projects.Validate;

public enum ProjectRevisionValidationStatus
{
    Accepted,
    Rejected,
    Unavailable
}

public sealed record ProjectRevisionDiagnostic(string Code, string Path, string Message);

public sealed record ProjectRevisionValidation(
    ProjectRevisionValidationStatus Status,
    IReadOnlyList<ProjectRevisionDiagnostic> Diagnostics);

/// <summary>Checks a revision against the canonical compiler contract without saving it.</summary>
public interface IProjectRevisionValidator
{
    /// <remarks>
    /// Cancellation propagates as cancellation. A missing compiler/schema or a
    /// compiler failure is Unavailable, never Accepted. Diagnostics sent to a
    /// caller describe the manifest, never local filenames or process output.
    /// </remarks>
    Task<ProjectRevisionValidation> ValidateAsync(
        string projectId, string canonicalSnapshot, CancellationToken cancellationToken);
}
