using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;

namespace BusinessForge.Cli;

public enum ChangeAction { Added, Updated, Skipped, PreservedCustom }

public enum ApplyStatus { Applied, AlreadyApplied, Conflict }

public sealed record GenerationOptions(
    string ProjectId,
    string ManifestPath,
    IReadOnlyList<string> Targets,
    string OutputRoot);

public sealed record ChangeEntry(string RelativePath, ChangeAction Action, string? OldSha256, string NewSha256);

public sealed record ChangeSetRef(
    string ChangeSetId,
    string ProjectId,
    string BaseDigest,
    string TargetDigest,
    string OutputDirectory,
    string StagingDirectory,
    IReadOnlyList<ChangeEntry> Entries,
    string ArtifactPath);

public sealed record ApplyResult(
    ApplyStatus Status,
    string ChangeSetId,
    int ExitCode,
    IReadOnlyList<ContractDiagnostic> Conflicts);

public static class GenerationCommands
{
    public static async Task<ContractResult<ChangeSetRef>> DiffAsync(
        GenerationOptions options,
        Func<GenerationOptions, string, CancellationToken, Task<IReadOnlyDictionary<string, (string Content, bool IsCustom)>>> stageEmitter,
        string planRoot,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var projectDir = Path.GetFullPath(Path.Combine(options.OutputRoot, options.ProjectId));
        var stagingDir = Path.GetFullPath(Path.Combine(planRoot, "staging", $"{options.ProjectId}-{Guid.NewGuid():N}"));
        Directory.CreateDirectory(stagingDir);

        var stagedFiles = await stageEmitter(options, stagingDir, cancellationToken);
        var entries = new List<ChangeEntry>();
        var baseHashes = new List<string>();
        var targetHashes = new List<string>();

        foreach (var path in stagedFiles.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var (content, isCustom) = stagedFiles[path];
            var stagedFile = Path.Combine(stagingDir, path);
            Directory.CreateDirectory(Path.GetDirectoryName(stagedFile)!);
            await File.WriteAllTextAsync(stagedFile, content, Encoding.UTF8, cancellationToken);

            var newSha = Sha256Text(content);
            var liveFile = Path.Combine(projectDir, path);
            string? oldSha = File.Exists(liveFile) ? Sha256Bytes(await File.ReadAllBytesAsync(liveFile, cancellationToken)) : null;
            if (oldSha is not null) baseHashes.Add($"{path}:{oldSha}");
            targetHashes.Add($"{path}:{newSha}");

            var action = isCustom && oldSha is not null
                ? ChangeAction.PreservedCustom
                : oldSha is null
                    ? ChangeAction.Added
                    : oldSha == newSha
                        ? ChangeAction.Skipped
                        : ChangeAction.Updated;
            entries.Add(new ChangeEntry(path, action, oldSha, newSha));
        }

        // Record existing custom files not emitted by staging so custom edits before apply are detected cleanly.
        if (Directory.Exists(projectDir))
        {
            foreach (var existing in Directory.EnumerateFiles(projectDir, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(projectDir, existing).Replace(Path.DirectorySeparatorChar, '/');
                if (rel.StartsWith(".bf-", StringComparison.Ordinal) || stagedFiles.ContainsKey(rel)) continue;
                var sha = Sha256Bytes(await File.ReadAllBytesAsync(existing, cancellationToken));
                baseHashes.Add($"{rel}:{sha}");
                entries.Add(new ChangeEntry(rel, ChangeAction.PreservedCustom, sha, sha));
            }
        }

        var baseDigest = Sha256Text(string.Join('\n', baseHashes.OrderBy(x => x, StringComparer.Ordinal)));
        var targetDigest = Sha256Text(string.Join('\n', targetHashes.OrderBy(x => x, StringComparer.Ordinal)));
        var changeSetId = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(planRoot);
        var artifactPath = Path.Combine(planRoot, $"{changeSetId}.json");
        var changeSet = new ChangeSetRef(
            changeSetId, options.ProjectId, baseDigest, targetDigest, projectDir, stagingDir,
            entries.OrderBy(e => e.RelativePath, StringComparer.Ordinal).ToList(), artifactPath);

        await File.WriteAllTextAsync(artifactPath, JsonSerializer.Serialize(changeSet), Encoding.UTF8, cancellationToken);
        return new ContractResult<ChangeSetRef>(ContractStatus.Success, changeSet, []);
    }

    public static async Task<ApplyResult> ApplyAsync(
        string planRoot,
        string changeSetId,
        string expectedBaseDigest,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var planPath = Path.Combine(planRoot, $"{changeSetId}.json");
        var changeSet = JsonSerializer.Deserialize<ChangeSetRef>(await File.ReadAllTextAsync(planPath, cancellationToken))
            ?? throw new InvalidOperationException("Invalid changeset artifact.");

        if (!string.Equals(changeSet.BaseDigest, expectedBaseDigest, StringComparison.Ordinal))
        {
            return new ApplyResult(ApplyStatus.Conflict, changeSetId, 2, [
                new("BASE_DIGEST_MISMATCH", $"Expected base digest {expectedBaseDigest}, found {changeSet.BaseDigest}.", changeSet.ProjectId),
            ]);
        }

        Directory.CreateDirectory(changeSet.OutputDirectory);
        var receiptPath = Path.Combine(changeSet.OutputDirectory, $".bf-applied-{SanitizeKey(idempotencyKey)}.json");
        if (File.Exists(receiptPath))
            return new ApplyResult(ApplyStatus.AlreadyApplied, changeSetId, 0, []);

        var lockPath = Path.Combine(changeSet.OutputDirectory, ".bf-project.lock");
        using var lockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        // Verify all base/custom file hashes BEFORE writing any byte so drift never leaves partial writes.
        var conflicts = new List<ContractDiagnostic>();
        foreach (var entry in changeSet.Entries)
        {
            var liveFile = Path.Combine(changeSet.OutputDirectory, entry.RelativePath);
            string? currentSha = File.Exists(liveFile) ? Sha256Bytes(await File.ReadAllBytesAsync(liveFile, cancellationToken)) : null;
            if (!string.Equals(currentSha, entry.OldSha256, StringComparison.Ordinal))
            {
                conflicts.Add(new("FILE_DRIFT_CONFLICT", $"File '{entry.RelativePath}' changed between diff and apply.", entry.RelativePath));
            }
        }
        if (conflicts.Count > 0)
            return new ApplyResult(ApplyStatus.Conflict, changeSetId, 2, conflicts);

        foreach (var entry in changeSet.Entries.Where(e => e.Action is ChangeAction.Added or ChangeAction.Updated))
        {
            var src = Path.Combine(changeSet.StagingDirectory, entry.RelativePath);
            var dst = Path.Combine(changeSet.OutputDirectory, entry.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            var tmp = dst + ".tmp-" + Guid.NewGuid().ToString("N");
            File.Copy(src, tmp, overwrite: true);
            File.Move(tmp, dst, overwrite: true);
        }

        await File.WriteAllTextAsync(receiptPath, JsonSerializer.Serialize(new { changeSetId, targetDigest = changeSet.TargetDigest }), cancellationToken);
        return new ApplyResult(ApplyStatus.Applied, changeSetId, 0, []);
    }

    private static string Sha256Text(string text) => Sha256Bytes(Encoding.UTF8.GetBytes(text));
    private static string Sha256Bytes(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static string SanitizeKey(string key) => new(key.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
}
