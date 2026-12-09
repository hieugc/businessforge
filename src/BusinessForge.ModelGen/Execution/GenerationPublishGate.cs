using System.Security.Cryptography;
using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen.Execution;

// Tasks: AR-05
/// <summary>
/// Collects verified staged outputs only after Release build, architecture conformance,
/// and required test gates all pass against the exact GenerationPlan SHA-256.
/// </summary>
internal sealed class GenerationPublishGate : IGenerationPublishGate
{
    public async Task<IReadOnlyList<VerifiedStagedOutput>> CollectAsync(
        GenerationPlanPreview plan,
        GenerationStaging stage,
        ReleaseBuildEvidence build,
        ArchitectureEvidence architecture,
        GateOutcome requiredTests,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(architecture);
        cancellationToken.ThrowIfCancellationRequested();

        if (build.Outcome != GateOutcome.Passed || build.Targets.Count == 0
            || build.Targets.Values.Any(outcome => outcome != GateOutcome.Passed))
            throw new InvalidOperationException("Cannot publish staged outputs: Release build gate did not pass.");
        if (architecture.Outcome != GateOutcome.Passed || architecture.Violations.Count > 0)
            throw new InvalidOperationException("Cannot publish staged outputs: Architecture conformance gate failed.");
        if (!string.Equals(plan.Digest, architecture.PlanSha256, StringComparison.Ordinal))
            throw new InvalidOperationException("Cannot publish staged outputs: Architecture evidence PlanSha256 mismatch.");
        if (requiredTests != GateOutcome.Passed)
            throw new InvalidOperationException($"Cannot publish staged outputs: Required tests outcome is '{requiredTests}'.");

        var rootFull = Path.GetFullPath(stage.Root);
        if (!Directory.Exists(rootFull))
            throw new DirectoryNotFoundException($"Staging directory not found: '{stage.Root}'.");

        RejectReparsePoint(new DirectoryInfo(rootFull));
        var outputs = new List<VerifiedStagedOutput>();
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(rootFull));
        while (pending.TryPop(out var directory))
        {
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Inspect directories before traversing; recursive enumeration can follow directory links.
                RejectReparsePoint(entry);
                if (entry is DirectoryInfo child)
                {
                    if (!IsBuildCache(child.Name))
                        pending.Push(child);
                    continue;
                }

                var rel = Path.GetRelativePath(rootFull, entry.FullName).Replace(Path.DirectorySeparatorChar, '/');
                await using var content = File.OpenRead(entry.FullName);
                var length = content.Length;
                var hash = await SHA256.HashDataAsync(content, cancellationToken);
                if (content.Position != length || content.Length != length)
                    throw new InvalidOperationException("Staged output changed while computing its digest.");
                outputs.Add(new VerifiedStagedOutput(rel, Convert.ToHexStringLower(hash), length));
            }
        }

        return outputs.OrderBy(output => output.RelativePath, StringComparer.Ordinal).ToArray();
    }

    private static bool IsBuildCache(string name) =>
        name.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("obj", StringComparison.OrdinalIgnoreCase);

    private static void RejectReparsePoint(FileSystemInfo entry)
    {
        if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException($"Symbolic link not allowed in staged output: '{entry.FullName}'.");
    }
}
