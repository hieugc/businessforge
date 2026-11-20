using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence.Models;

namespace BusinessForge.ControlApi.Persistence;

public sealed record VerifiedGenerationArtifact(Stream Content, string ContentType);

public sealed class GenerationArtifactStore
{
    private readonly string _root;

    public GenerationArtifactStore(string workspaceRoot)
    {
        _root = Path.Combine(Path.GetFullPath(workspaceRoot), ".businessforge", "generation-artifacts");
    }

    public async Task<GenerationArtifactInput> WriteAsync(
        Guid workspaceId,
        Guid jobId,
        string kind,
        string relativePath,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var path = PathFor(workspaceId, jobId, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                await content.CopyToAsync(output, cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
            return await DescribeAsync(workspaceId, jobId, kind, relativePath, cancellationToken);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    public async Task<GenerationArtifactInput> DescribeAsync(
        Guid workspaceId,
        Guid jobId,
        string kind,
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        var path = PathFor(workspaceId, jobId, relativePath);
        if (!File.Exists(path))
            throw new FileNotFoundException("Generated artifact file was not found.", relativePath);
        await using var content = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await SHA256.HashDataAsync(content, cancellationToken);
        return new GenerationArtifactInput(kind, relativePath, Convert.ToHexString(hash).ToLowerInvariant(), content.Length);
    }

    public async Task<VerifiedGenerationArtifact> OpenVerifiedReadAsync(
        Guid workspaceId,
        GenerationArtifact artifact,
        CancellationToken cancellationToken = default)
    {
        var actual = await DescribeAsync(workspaceId, artifact.JobId, artifact.Kind, artifact.RelativePath, cancellationToken);
        if (actual.SizeBytes != artifact.SizeBytes || !string.Equals(actual.Sha256, artifact.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Generated artifact content no longer matches its persisted metadata.");

        var path = PathFor(workspaceId, artifact.JobId, artifact.RelativePath);
        return new VerifiedGenerationArtifact(
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true),
            ContentTypeFor(artifact.RelativePath));
    }

    private string PathFor(Guid workspaceId, Guid jobId, string relativePath)
    {
        ValidateRelativePath(relativePath);
        var directory = Path.Combine(_root, workspaceId.ToString("D"), jobId.ToString("D"));
        var path = Path.GetFullPath(Path.Combine(directory, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Artifact paths must remain within the job directory.", nameof(relativePath));
        return path;
    }

    private static void ValidateRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath)
            || relativePath.Split('/', '\\').Any(part => part is "" or "." or ".."))
            throw new ArgumentException("Artifact paths must be normalized relative paths.", nameof(relativePath));
    }

    private static string ContentTypeFor(string relativePath) => Path.GetExtension(relativePath).ToLowerInvariant() switch
    {
        ".json" => "application/json",
        ".cs" => "text/plain; charset=utf-8",
        ".ts" => "text/plain; charset=utf-8",
        ".tsx" => "text/plain; charset=utf-8",
        ".html" => "text/html; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        _ => "application/octet-stream"
    };
}
