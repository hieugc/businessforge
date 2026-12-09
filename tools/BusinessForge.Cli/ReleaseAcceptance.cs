using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;

namespace BusinessForge.Cli;

public enum GateState { Passed, Failed, NotRun, Blocked, Skipped }

public sealed record AcceptanceRowResult(
    string Project,
    string Profile,
    string ManifestSha256,
    string PlanSha256,
    string ToolchainSha256,
    IReadOnlyDictionary<string, GateState> Verdicts,
    IReadOnlyList<string> ArtifactRefs);

public sealed record AcceptanceMatrixResult(
    string CandidateSha,
    bool EligibleToRelease,
    IReadOnlyList<string> FailedProjects,
    IReadOnlyList<AcceptanceRowResult> Rows);

public sealed record ReleaseArtifactEntry(string Kind, string RelativePath, long SizeBytes, string Sha256);

public sealed record ReleaseManifest(
    string Version,
    string CandidateSha,
    string SchemaVersion,
    IReadOnlyList<AcceptanceRowResult> ProjectResults,
    IReadOnlyList<ReleaseArtifactEntry> Artifacts,
    bool CleanStartPassed,
    IReadOnlyList<ContractDiagnostic> Diagnostics);

public static class ReleaseAcceptance
{
    private static readonly string[] RequiredGates =
        ["manifestValid", "diffApply", "releaseBuild", "architecture", "businessTests", "crudJourney"];
    private static readonly string[] CanonicalProjects = ["crm", "hrm", "inventory"];

    internal static Dictionary<string, GateState> RequiredVerdicts(GateState state) =>
        RequiredGates.ToDictionary(gate => gate, _ => state, StringComparer.Ordinal);

    private static bool CandidatePinned(string sha) =>
        sha.Length == 40 && sha.All(char.IsAsciiHexDigit) && sha.Any(c => c != '0');

    private static bool Complete(AcceptanceRowResult row) =>
        RequiredGates.All(gate => row.Verdicts.TryGetValue(gate, out var result) && result == GateState.Passed) &&
        row.Verdicts.Values.All(status => status == GateState.Passed) &&
        AtomicGenerationPublication.IsDigest(row.ManifestSha256) &&
        AtomicGenerationPublication.IsDigest(row.PlanSha256) &&
        AtomicGenerationPublication.IsDigest(row.ToolchainSha256) &&
        row.ArtifactRefs.Count > 0;

    private static bool HasCanonicalCoverage(IEnumerable<AcceptanceRowResult> rows) =>
        rows.Select(row => row.Project).ToHashSet(StringComparer.Ordinal).SetEquals(CanonicalProjects);

    public static async Task<AcceptanceMatrixResult> RunMatrixAsync(
        string candidateSha,
        IReadOnlyList<string> projects,
        IReadOnlyList<string> profiles,
        Func<string, string, CancellationToken, Task<AcceptanceRowResult>> evaluator,
        CancellationToken cancellationToken)
    {
        var rows = new List<AcceptanceRowResult>();
        var failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var project in projects.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var profile in profiles.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = await evaluator(project, profile, cancellationToken);
                var gates = RequiredVerdicts(GateState.NotRun);
                foreach (var (name, verdict) in row.Verdicts) gates[name] = verdict;
                row = row with { Verdicts = gates };
                rows.Add(row);
                if (row.Project != project || row.Profile != profile || !Complete(row))
                    failed.Add(project);
            }
        }

        return new AcceptanceMatrixResult(
            candidateSha,
            failed.Count == 0 && CandidatePinned(candidateSha) && HasCanonicalCoverage(rows) &&
            rows.Select(row => (row.Project, row.Profile)).Distinct().Count() == rows.Count,
            failed.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            rows);
    }

    public static async Task<ContractResult<ReleaseManifest>> PackageAsync(
        AcceptanceMatrixResult matrix,
        string version,
        string stagingFilesRoot,
        string packageOutputDir,
        Func<string, CancellationToken, Task<bool>> cleanPackageSmoke,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!matrix.EligibleToRelease || !CandidatePinned(matrix.CandidateSha) ||
            !HasCanonicalCoverage(matrix.Rows) || matrix.Rows.Any(row => !Complete(row)) ||
            matrix.Rows.Select(row => (row.Project, row.Profile)).Distinct().Count() != matrix.Rows.Count)
        {
            var diagnostics = matrix.FailedProjects
                .Select(p => new ContractDiagnostic("RELEASE_GATE_FAILED", $"Required acceptance gates failed for project '{p}'.", p))
                .ToList();
            if (diagnostics.Count == 0)
                diagnostics.Add(new("RELEASE_MATRIX_INCOMPLETE", "Required pinned release evidence is incomplete."));
            return new ContractResult<ReleaseManifest>(ContractStatus.Rejected, null, diagnostics);
        }

        var bundleDir = Path.GetFullPath(packageOutputDir);
        if (Path.Exists(bundleDir))
            return new(ContractStatus.Conflict, null, [new("RELEASE_DESTINATION_EXISTS", "Use a new package directory.")]);
        var parent = Directory.GetParent(bundleDir)?.FullName
            ?? throw new InvalidDataException("Package target requires a parent directory.");
        var source = Path.GetFullPath(stagingFilesRoot);
        var relativeToSource = Path.GetRelativePath(source, bundleDir);
        if (relativeToSource == "." || (!relativeToSource.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && relativeToSource != ".." && !Path.IsPathRooted(relativeToSource)))
            return new(ContractStatus.Rejected, null, [new("PACKAGE_INSIDE_STAGE", "Package cannot be written under its own source.")]);

        Directory.CreateDirectory(parent);
        var clean = Path.Combine(parent, ".bf-package-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(clean);
        try
        {
            var before = await AtomicGenerationPublication.ReadInventoryAsync(source, cancellationToken);
            if (before.Count == 0 || before.ContainsKey("release-manifest.json"))
                return new(ContractStatus.Rejected, null, [new("RELEASE_ARTIFACT_MISSING", "A nonempty, fresh release stage is required.")]);

            var artifacts = new List<ReleaseArtifactEntry>();
            foreach (var pair in before.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                var rel = pair.Key;
                var dest = AtomicGenerationPublication.FilePath(clean, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                var bytes = await File.ReadAllBytesAsync(AtomicGenerationPublication.FilePath(source, rel), cancellationToken);
                if (AtomicGenerationPublication.Hash(bytes) != pair.Value)
                    return new(ContractStatus.Conflict, null, [new("RELEASE_ARTIFACT_DRIFT", "The staged artifact changed.", rel)]);
                await File.WriteAllBytesAsync(dest, bytes, cancellationToken);
                artifacts.Add(new("release-artifact", rel, bytes.LongLength, pair.Value));
            }

            if (!await cleanPackageSmoke(clean, cancellationToken))
                return new(ContractStatus.Rejected, null,
                    [new("CLEAN_PACKAGE_SMOKE_FAILED", "Standalone clean-package execution failed without source tree.")]);

            var after = await AtomicGenerationPublication.ReadInventoryAsync(clean, cancellationToken);
            if (before.Count != after.Count || before.Any(pair => !after.TryGetValue(pair.Key, out var h) || h != pair.Value))
                return new(ContractStatus.Rejected, null, [new("RELEASE_ARTIFACT_DRIFT", "Clean-start smoke changed package bytes.")]);

            var manifest = new ReleaseManifest(version, matrix.CandidateSha, "1.0", matrix.Rows, artifacts, true, []);
            await File.WriteAllTextAsync(Path.Combine(clean, "release-manifest.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(clean, bundleDir);
            return new(ContractStatus.Success, manifest, []);
        }
        finally
        {
            if (Directory.Exists(clean)) Directory.Delete(clean, recursive: true);
        }
    }
}
