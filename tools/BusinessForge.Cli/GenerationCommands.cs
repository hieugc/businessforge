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
        CancellationToken cancellationToken,
        string? verifiedBaseDigest = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(options.ProjectId) ||
            options.ProjectId.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            throw new InvalidDataException("A generation project ID must be a single slug.");
        var projectDir = Path.GetFullPath(Path.Combine(options.OutputRoot, options.ProjectId));
        var stagingDir = Path.GetFullPath(Path.Combine(planRoot, "staging", $"{options.ProjectId}-{Guid.NewGuid():N}"));
        var originals = await AtomicGenerationPublication.ReadInventoryAsync(projectDir, cancellationToken);
        var baseDigest = AtomicGenerationPublication.InventoryDigest(originals.Select(pair => (pair.Key, pair.Value)));
        if (verifiedBaseDigest is not null && baseDigest != verifiedBaseDigest)
            throw new InvalidDataException("The live starter changed while its generated inventory was checked.");
        Directory.CreateDirectory(stagingDir);

        var stagedFiles = await stageEmitter(options, stagingDir, cancellationToken);
        var entries = new List<ChangeEntry>();
        foreach (var (path, (content, isCustom)) in stagedFiles.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (AtomicGenerationPublication.IsMetadata(path))
                throw new InvalidDataException("The generator cannot write publication metadata.");
            var stagedFile = AtomicGenerationPublication.FilePath(stagingDir, path);
            Directory.CreateDirectory(Path.GetDirectoryName(stagedFile)!);
            var bytes = AtomicGenerationPublication.Encode(content);
            await File.WriteAllBytesAsync(stagedFile, bytes, cancellationToken);
            var newSha = AtomicGenerationPublication.Hash(bytes);
            originals.TryGetValue(path, out var oldSha);
            var action = isCustom && oldSha is not null
                ? ChangeAction.PreservedCustom
                : oldSha is null
                    ? ChangeAction.Added
                    : oldSha == newSha
                        ? ChangeAction.Skipped
                        : ChangeAction.Updated;
            entries.Add(new ChangeEntry(path, action, oldSha, action == ChangeAction.PreservedCustom ? oldSha! : newSha));
        }

        // Preserve all existing user files, never infer that a file may be removed.
        foreach (var (path, sha) in originals.Where(pair => !stagedFiles.ContainsKey(pair.Key)))
            entries.Add(new ChangeEntry(path, ChangeAction.PreservedCustom, sha, sha));
        var targetDigest = AtomicGenerationPublication.InventoryDigest(entries.Select(entry => (entry.RelativePath, entry.NewSha256)));
        var plan = new ChangeSetRef("", options.ProjectId, baseDigest, targetDigest, projectDir, stagingDir,
            entries.OrderBy(e => e.RelativePath, StringComparer.Ordinal).ToList(), "");
        var changeSetId = AtomicGenerationPublication.PlanDigest(plan);
        Directory.CreateDirectory(planRoot);
        var artifactPath = Path.Combine(planRoot, $"{changeSetId}.json");
        var changeSet = plan with { ChangeSetId = changeSetId, ArtifactPath = artifactPath };
        await File.WriteAllTextAsync(artifactPath, JsonSerializer.Serialize(changeSet), cancellationToken);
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
        if (!AtomicGenerationPublication.IsDigest(changeSetId) || string.IsNullOrWhiteSpace(idempotencyKey))
            return new(ApplyStatus.Conflict, changeSetId, 2, [new("UNREVIEWED_CHANGESET", "Generate a new digest-bound diff.")]);
        var planPath = Path.Combine(planRoot, $"{changeSetId}.json");
        var changeSet = JsonSerializer.Deserialize<ChangeSetRef>(await File.ReadAllTextAsync(planPath, cancellationToken))
            ?? throw new InvalidOperationException("Invalid changeset artifact.");
        if (changeSet.ChangeSetId != changeSetId || AtomicGenerationPublication.PlanDigest(changeSet) != changeSetId)
            return AtomicGenerationPublication.Conflict(changeSet, "CHANGESET_DIGEST_MISMATCH", "The reviewed plan bytes changed.");
        if (changeSet.BaseDigest != expectedBaseDigest)
            return AtomicGenerationPublication.Conflict(changeSet, "BASE_DIGEST_MISMATCH", "The approved base digest differs.");
        try
        {
            return await AtomicGenerationPublication.CommitAsync(changeSet, idempotencyKey, cancellationToken);
        }
        catch (InvalidDataException)
        {
            return AtomicGenerationPublication.Conflict(changeSet, "UNSAFE_WORKSPACE", "The live or staged tree is not safe to publish.");
        }
        catch (IOException)
        {
            return AtomicGenerationPublication.Conflict(changeSet, "WORKSPACE_IO_ERROR", "Unable to prepare the revision; the live tree was not published.");
        }
    }
}
