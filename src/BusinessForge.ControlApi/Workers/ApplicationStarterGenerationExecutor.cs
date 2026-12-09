using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.Infrastructure.Persistence.Projects;

namespace BusinessForge.ControlApi.Workers;

/// <summary>Opt-in starter export. A successful job denotes verified starter source, not a production application.</summary>
public sealed class ApplicationStarterGenerationExecutor : IGenerationExecutor
{
    private readonly GenerationArtifactStore _artifacts;
    private readonly string _root;
    private readonly string _python;
    private const long MaxSourceBytes = 128L * 1024 * 1024;
    private const int MaxFiles = 10000;

    public ApplicationStarterGenerationExecutor(GenerationArtifactStore artifacts, string trustedRepositoryRoot, string pythonExecutable)
    {
        _artifacts = artifacts;
        _root = Path.GetFullPath(trustedRepositoryRoot);
        if (!Path.IsPathFullyQualified(pythonExecutable) || !File.Exists(pythonExecutable))
            throw new ArgumentException("An absolute Python executable is required.", nameof(pythonExecutable));
        _python = pythonExecutable;
        if (!File.Exists(Path.Combine(_root, "scripts", "generate_application.py")))
            throw new ArgumentException("Trusted generator repository not found.", nameof(trustedRepositoryRoot));
    }

    public static string ArtifactPrefix(GenerationJob job) =>
        job.AttemptCount > 0 ? $"attempt-{job.AttemptCount:D6}" : throw new InvalidDataException("Invalid attempt.");

    public static void ValidateManifest(GenerationJob job)
    {
        if (!Regex.IsMatch(job.ProjectId, @"\A[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant) ||
            job.ProjectId.Length > 63 || job.ManifestSnapshot.Length > 4 * 1024 * 1024)
            throw new InvalidDataException("Unsupported project identifier or manifest size.");
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(job.ManifestSnapshot)));
        if (!string.Equals(digest, job.ManifestSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Manifest digest mismatch.");
        using var doc = JsonDocument.Parse(job.ManifestSnapshot);
        if (!doc.RootElement.TryGetProperty("project", out var project) ||
            project.ValueKind != JsonValueKind.String || project.GetString() != job.ProjectId)
            throw new InvalidDataException("Manifest project mismatch.");
    }

    public static void ValidatePinnedInputs(GenerationJob job)
    {
        PinnedGenerationOptions.ValidateForExecution(job, PinnedGenerationOptions.StarterRelease);
        try
        {
            ArchitectureProfileCatalog.ValidatePinned(
                job.ArchitectureProfileId, job.ArchitectureProfileVersion,
                job.ArchitectureProfileSnapshot, job.ArchitectureProfileSha256,
                job.ToolchainSnapshot, job.ToolchainSha256);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Pinned architecture profile or toolchain is invalid.", exception);
        }
    }

    public async Task<IReadOnlyCollection<GenerationArtifactInput>> GenerateAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        ValidateManifest(job);
        ValidatePinnedInputs(job);
        var prefix = ArtifactPrefix(job);
        var staging = Directory.CreateTempSubdirectory("bf-starter-").FullName;
        try
        {
            var input = Path.Combine(staging, job.ProjectId + ".json");
            var profile = Path.Combine(staging, "architecture-profile.json");
            var toolchain = Path.Combine(staging, "toolchain.lock");
            var target = Path.Combine(staging, "application");
            await File.WriteAllTextAsync(input, job.ManifestSnapshot, new UTF8Encoding(false), cancellationToken);
            await File.WriteAllTextAsync(profile, job.ArchitectureProfileSnapshot!, new UTF8Encoding(false), cancellationToken);
            await File.WriteAllTextAsync(toolchain, job.ToolchainSnapshot!, new UTF8Encoding(false), cancellationToken);
            await RunGeneratorAsync(input, profile, target, cancellationToken);

            // Verify required receipts before collecting. The local script runs Release builds and reference conformance.
            var plan = Path.Combine(target, "generation-plan.json");
            var build = Path.Combine(target, "reports", "release-build.json");
            var architecture = Path.Combine(target, "reports", "architecture-report.json");
            var inventory = Path.Combine(target, "reports", "source-inventory.json");
            var runtime = Path.Combine(target, "reports", "runtime-capabilities.json");
            var inspection = Path.Combine(target, "reports", "business-inspection.json");
            var testReport = Path.Combine(target, "reports", "test-report.json");
            var generationResult = Path.Combine(target, "reports", "generation-result.json");
            var profileArtifact = Path.Combine(target, "architecture-profile.json");
            var toolchainArtifact = Path.Combine(target, "toolchain.lock");
            foreach (var required in new[] { plan, build, architecture, inventory, runtime, inspection, testReport, generationResult, profileArtifact, toolchainArtifact })
                if (!File.Exists(required))
                    throw new InvalidDataException("Required starter receipt missing.");
            using (var buildDoc = JsonDocument.Parse(await File.ReadAllTextAsync(build, cancellationToken)))
            {
                var b = buildDoc.RootElement;
                if (b.GetProperty("configuration").GetString() != "Release" ||
                    b.GetProperty("backend").GetString() != "passed" || b.GetProperty("frontend").GetString() != "passed")
                    throw new InvalidDataException("Starter Release build did not pass.");
            }
            using (var architectureDoc = JsonDocument.Parse(await File.ReadAllTextAsync(architecture, cancellationToken)))
            {
                var report = architectureDoc.RootElement;
                if (report.GetProperty("status").GetString() != "Passed")
                    throw new InvalidDataException("Starter reference conformance failed.");
                if (report.GetProperty("profileId").GetString() != job.ArchitectureProfileId
                    || report.GetProperty("profileVersion").GetString() != job.ArchitectureProfileVersion
                    || report.GetProperty("toolchainDigest").GetString() != job.ToolchainSha256)
                    throw new InvalidDataException("Architecture report does not match pinned generation inputs.");
            }
            using (var planDoc = JsonDocument.Parse(await File.ReadAllTextAsync(plan, cancellationToken)))
            {
                var pinnedPlan = planDoc.RootElement.GetProperty("plan");
                if (pinnedPlan.GetProperty("profileId").GetString() != job.ArchitectureProfileId
                    || pinnedPlan.GetProperty("profileVersion").GetString() != job.ArchitectureProfileVersion
                    || pinnedPlan.GetProperty("profileDigest").GetString() != job.ArchitectureProfileSha256
                    || pinnedPlan.GetProperty("toolchainDigest").GetString() != job.ToolchainSha256)
                    throw new InvalidDataException("Generation plan does not match the job's pinned profile/toolchain.");
            }

            var archive = Path.Combine(staging, "source.zip");
            ArchiveSource(target, archive, cancellationToken);
            var results = new List<GenerationArtifactInput>();
            foreach (var item in new[] {
                ("manifest", input, "manifest.json"),
                ("architecture-profile", profileArtifact, "architecture-profile.json"),
                ("toolchain", toolchainArtifact, "toolchain.lock"),
                ("starter-source", archive, "generated-source.zip"),
                ("generation-plan", plan, "generation-plan.json"),
                ("build-report", build, "build-report.json"),
                ("architecture-report", architecture, "architecture-report.json"),
                ("source-inventory", inventory, "source-inventory.json"),
                ("runtime-capabilities", runtime, "runtime-capabilities.json"),
                ("business-inspection", inspection, "business-inspection.json"),
                ("test-report", testReport, "test-report.json"),
                ("generation-result", generationResult, "generation-result.json") })
            {
                cancellationToken.ThrowIfCancellationRequested();
                await using var stream = File.OpenRead(item.Item2);
                results.Add(await _artifacts.WriteAsync(job.WorkspaceId, job.Id, item.Item1,
                    prefix + "/" + item.Item3, stream, cancellationToken));
            }
            return results;
        }
        finally
        {
            Directory.Delete(staging, recursive: true);
        }
    }

    private async Task RunGeneratorAsync(string input, string profile, string target, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(_python)
        {
            WorkingDirectory = _root, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
        };
        // Do not forward ControlApi JWT secrets, database credentials, or GitHub tokens.
        var allowed = new[] { "PATH", "HOME", "USERPROFILE", "TMP", "TEMP", "TMPDIR",
            "SystemRoot", "DOTNET_ROOT", "DOTNET_CLI_HOME", "NUGET_PACKAGES" };
        var environment = allowed.Select(key => (Key: key, Value: Environment.GetEnvironmentVariable(key))).ToArray();
        info.Environment.Clear();
        foreach (var item in environment)
            if (item.Value is not null) info.Environment[item.Key] = item.Value;
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";
        foreach (var arg in new[] { Path.Combine(_root, "scripts", "generate_application.py"), input,
            "--profile", profile, "--output", target, "--verify" })
            info.ArgumentList.Add(arg);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(20));
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Generator could not start.");
        // Drain without storing secrets or unbounded diagnostic text in memory.
        var stdout = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
        var stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(stdout, stderr);
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Starter generation or verification failed.");
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            try { await Task.WhenAll(stdout, stderr); } catch (OperationCanceledException) { }
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("Starter generation exceeded its execution limit.");
        }
    }

    private static void ArchiveSource(string root, string archive, CancellationToken cancellationToken)
    {
        long bytes = 0;
        var count = 0;
        using var zip = ZipFile.Open(archive, ZipArchiveMode.Create);
        // Explicit traversal avoids following directory symlinks.
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(pending.Pop()).OrderBy(p => p, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Generated source contains a symbolic link.");
                if ((attrs & FileAttributes.Directory) != 0)
                {
                    pending.Push(path);
                    continue;
                }
                bytes = checked(bytes + new FileInfo(path).Length);
                if (++count > MaxFiles || bytes > MaxSourceBytes)
                    throw new InvalidDataException("Generated source exceeds export limits.");
                var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
                zip.CreateEntryFromFile(path, relative, CompressionLevel.Optimal);
            }
        }
    }
}
