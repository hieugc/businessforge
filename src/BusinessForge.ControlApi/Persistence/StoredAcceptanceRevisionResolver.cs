using System.Security.Cryptography;
using System.Text;
using BusinessForge.Application.Abstractions;
using BusinessForge.Infrastructure.Persistence.Testing;
using BusinessForge.ModelGen.Compilation;

namespace BusinessForge.ControlApi.Persistence;

/// <summary>Resolves an immutable revision by the scope supplied by the authorized case store.</summary>
public sealed class StoredAcceptanceRevisionResolver(ProjectRevisionStore revisions) : IAcceptanceRevisionResolver
{
    public async Task<AcceptanceRevisionPin?> FindAsync(
        WorkspaceProject project, Guid revisionId, CancellationToken cancellationToken)
    {
        var revision = await revisions.GetAsync(project.WorkspaceId, project.ProjectId, revisionId, cancellationToken);
        if (revision is null)
            return null;

        var identity = new RevisionIdentity(project, revision.Id, revision.Digest);
        var actual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(revision.CanonicalSnapshot)));
        if (!string.Equals(actual, revision.Digest, StringComparison.Ordinal))
            return new(identity, null);

        // Keep the exact compiler digest instead of substituting the raw revision checksum.
        var ir = await ManifestRevisionValidation.ReadExecutableDigestAsync(
            project.ProjectId, revision.CanonicalSnapshot, cancellationToken);
        return new(identity, ir);
    }
}
