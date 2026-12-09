using BusinessForge.Application.Features.Projects.Validate;
using BusinessForge.ModelGen.Compilation;

namespace BusinessForge.Infrastructure.Validation;

/// <summary>The runtime uses the compiler API; it does not launch the CLI or read repository files.</summary>
public sealed class ModelGenProjectRevisionValidator : IProjectRevisionValidator
{
    public async Task<ProjectRevisionValidation> ValidateAsync(
        string projectId, string canonicalSnapshot, CancellationToken cancellationToken)
    {
        try
        {
            var diagnostics = await ManifestRevisionValidation.ValidateAsync(
                projectId, canonicalSnapshot, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new(
                diagnostics.Count == 0 ? ProjectRevisionValidationStatus.Accepted : ProjectRevisionValidationStatus.Rejected,
                diagnostics.Select(item => new ProjectRevisionDiagnostic(item.Code, item.Path, item.Message)).ToArray());
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            // Availability errors must fail closed without returning process or filesystem details.
            cancellationToken.ThrowIfCancellationRequested();
            return new(ProjectRevisionValidationStatus.Unavailable, []);
        }
    }
}
