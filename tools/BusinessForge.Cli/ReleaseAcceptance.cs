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
                rows.Add(row);
                if (row.Verdicts.Values.Any(v => v != GateState.Passed))
                    failed.Add(project);
            }
        }

        return new AcceptanceMatrixResult(
            candidateSha,
            failed.Count == 0 && rows.Count > 0,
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
        if (!matrix.EligibleToRelease)
        {
            var diagnostics = matrix.FailedProjects
                .Select(p => new ContractDiagnostic("RELEASE_GATE_FAILED", $"Required acceptance gates failed for project '{p}'.", p))
                .ToList();
            return new ContractResult<ReleaseManifest>(ContractStatus.Rejected, null, diagnostics);
        }

        var bundleDir = Path.GetFullPath(packageOutputDir);
        Directory.CreateDirectory(bundleDir);
        var artifacts = new List<ReleaseArtifactEntry>();

        foreach (var file in Directory.EnumerateFiles(stagingFilesRoot, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            var rel = Path.GetRelativePath(stagingFilesRoot, file).Replace(Path.DirectorySeparatorChar, '/');
            var dest = Path.Combine(bundleDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, overwrite: true);
            var bytes = await File.ReadAllBytesAsync(dest, cancellationToken);
            var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
            artifacts.Add(new ReleaseArtifactEntry("release-artifact", rel, bytes.LongLength, sha));
        }

        var cleanPassed = await cleanPackageSmoke(bundleDir, cancellationToken);
        if (!cleanPassed)
        {
            return new ContractResult<ReleaseManifest>(
                ContractStatus.Rejected, null,
                [new("CLEAN_PACKAGE_SMOKE_FAILED", "Standalone clean-package execution failed without source tree.", bundleDir)]);
        }

        var manifest = new ReleaseManifest(
            version, matrix.CandidateSha, "1.0", matrix.Rows, artifacts, true, []);
        var manifestPath = Path.Combine(bundleDir, "release-manifest.json");
        await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8, cancellationToken);

        return new ContractResult<ReleaseManifest>(ContractStatus.Success, manifest, []);
    }
}
