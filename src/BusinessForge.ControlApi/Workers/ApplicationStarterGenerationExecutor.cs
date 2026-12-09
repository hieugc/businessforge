using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using BusinessForge.Engine.Generation;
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
    private readonly string? _python;
    private const long MaxSourceBytes = 128L * 1024 * 1024;
    private const int MaxFiles = 10000;
    private const string InventoryEntry = "reports/source-inventory.json";

    public ApplicationStarterGenerationExecutor(GenerationArtifactStore artifacts, string trustedRepositoryRoot)
    {
        _artifacts = artifacts;
        _root = Path.GetFullPath(trustedRepositoryRoot);
        if (!File.Exists(Path.Combine(_root, "BusinessForge.slnx")))
            throw new ArgumentException("Trusted generator repository not found.", nameof(trustedRepositoryRoot));
    }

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
        if (job.GenerationOptionsSnapshot is null || job.GenerationOptionsSha256 is null)
            throw new InvalidDataException("Starter generation requires pinned options.");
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
            if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(Path.Combine(target, "reports")) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Generated source or reports root is a symbolic link.");

            // Verify required receipts before collecting. The local script runs Release builds and reference conformance.
            var plan = Path.Combine(target, "generation-plan.json");
            var build = Path.Combine(target, "reports", "release-build.json");
            var architecture = Path.Combine(target, "reports", "architecture-report.json");
            var inventory = Path.Combine(target, InventoryEntry);
            var runtime = Path.Combine(target, "reports", "runtime-capabilities.json");
            var inspection = Path.Combine(target, "reports", "business-inspection.json");
            var testReport = Path.Combine(target, "reports", "test-report.json");
            var generationResult = Path.Combine(target, "reports", "generation-result.json");
            var profileArtifact = Path.Combine(target, "architecture-profile.json");
            var toolchainArtifact = Path.Combine(target, "toolchain.lock");
            foreach (var required in new[] { plan, build, architecture, inventory, runtime, inspection, testReport, generationResult, profileArtifact, toolchainArtifact })
                if (!File.Exists(required) || (File.GetAttributes(required) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Required starter receipt is missing or unsafe.");
            using var exportedProfile = JsonDocument.Parse(await File.ReadAllTextAsync(profileArtifact, cancellationToken));
            using var expectedProfile = JsonDocument.Parse(job.ArchitectureProfileSnapshot!);
            if (!JsonElement.DeepEquals(exportedProfile.RootElement, expectedProfile.RootElement) ||
                await File.ReadAllTextAsync(toolchainArtifact, cancellationToken) != job.ToolchainSnapshot)
                throw new InvalidDataException("Exported starter inputs do not match pinned snapshots.");
            using (var buildDoc = JsonDocument.Parse(await File.ReadAllTextAsync(build, cancellationToken)))
            {
                var b = buildDoc.RootElement;
                if (b.GetProperty("configuration").GetString() != "Release" ||
                    b.GetProperty("backend").GetString() != "passed" || b.GetProperty("frontend").GetString() != "passed")
                    throw new InvalidDataException("Starter Release build did not pass.");
            }
            using var planDoc = JsonDocument.Parse(await File.ReadAllTextAsync(plan, cancellationToken));
            var planDigest = ValidatePlanReceipt(job, planDoc.RootElement);
            using (var architectureDoc = JsonDocument.Parse(await File.ReadAllTextAsync(architecture, cancellationToken)))
            {
                var report = architectureDoc.RootElement;
                if (report.GetProperty("status").GetString() != "Passed")
                    throw new InvalidDataException("Starter reference conformance failed.");
                if (report.GetProperty("planDigest").GetString() != planDigest
                    || report.GetProperty("profileId").GetString() != job.ArchitectureProfileId
                    || report.GetProperty("profileVersion").GetString() != job.ArchitectureProfileVersion
                    || report.GetProperty("toolchainDigest").GetString() != job.ToolchainSha256)
                    throw new InvalidDataException("Architecture report does not match pinned generation inputs.");
            }
            await ValidateStarterReceiptsAsync(job, planDigest, testReport, generationResult, cancellationToken);
            var archive = Path.Combine(staging, "source.zip");
            await ArchiveSourceAsync(target, archive, cancellationToken);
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

    private static async Task ValidateStarterReceiptsAsync(GenerationJob job, string planDigest,
        string testReport, string resultPath, CancellationToken cancellationToken)
    {
        using var tests = JsonDocument.Parse(await File.ReadAllTextAsync(testReport, cancellationToken));
        using var result = JsonDocument.Parse(await File.ReadAllTextAsync(resultPath, cancellationToken));
        var receipt = result.RootElement;
        var testStatus = tests.RootElement.GetProperty("status").GetString();
        // The opt-in worker exports verified starters with executed passing tests.
        // A known test failure or NotRun fails closed.
        if (testStatus != "Passed"
            || !tests.RootElement.GetProperty("executed").GetBoolean()
            || tests.RootElement.GetProperty("passed").GetInt32() <= 0
            || tests.RootElement.GetProperty("failed").GetInt32() != 0
            || receipt.GetProperty("tests").GetString() != "Passed"
            || receipt.GetProperty("productionReady").GetBoolean()
            || receipt.GetProperty("status").GetString() != "StarterVerified"
            || receipt.GetProperty("releaseBuild").GetString() != "Passed"
            || receipt.GetProperty("architectureConformance").GetString() != "Passed"
            || receipt.GetProperty("projectId").GetString() != job.ProjectId
            || receipt.GetProperty("planDigest").GetString() != planDigest
            || receipt.GetProperty("profileId").GetString() != job.ArchitectureProfileId
            || receipt.GetProperty("profileVersion").GetString() != job.ArchitectureProfileVersion
            || receipt.GetProperty("toolchainDigest").GetString() != job.ToolchainSha256)
            throw new InvalidDataException("Starter development evidence is inconsistent or tests failed.");
    }

    private static string ValidatePlanReceipt(GenerationJob job, JsonElement receipt)
    {
        var pinnedPlan = receipt.GetProperty("plan");
        var canonicalJson = receipt.GetProperty("canonicalJson").GetString()
            ?? throw new InvalidDataException("Generation plan is missing its canonical JSON.");
        var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)));
        using var canonical = JsonDocument.Parse(canonicalJson);
        if (receipt.GetProperty("digest").GetString() != digest || !JsonElement.DeepEquals(canonical.RootElement, pinnedPlan))
            throw new InvalidDataException("Generation plan does not match its canonical receipt.");
        if (pinnedPlan.GetProperty("projectId").GetString() != job.ProjectId
            || pinnedPlan.GetProperty("profileId").GetString() != job.ArchitectureProfileId
            || pinnedPlan.GetProperty("profileVersion").GetString() != job.ArchitectureProfileVersion
            || pinnedPlan.GetProperty("profileDigest").GetString() != job.ArchitectureProfileSha256
            || pinnedPlan.GetProperty("toolchainDigest").GetString() != job.ToolchainSha256)
            throw new InvalidDataException("Generation plan does not match the job's pinned project and architecture inputs.");
        return digest;
    }

    private async Task RunGeneratorAsync(string input, string profile, string target, CancellationToken cancellationToken)
    {
        if (_python is null)
        {
            await Task.Run(() => ApplicationGenerator.Generate(_root, input, target, verify: true, profilePath: profile), cancellationToken);
            return;
        }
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

    private static async Task ArchiveSourceAsync(string root, string archive, CancellationToken cancellationToken)
    {
        var inventoryPath = Path.Combine(root, InventoryEntry);
        var inventorySize = new FileInfo(inventoryPath).Length;
        if (inventorySize > MaxSourceBytes ||
            (File.GetAttributes(Path.GetDirectoryName(inventoryPath)!) & FileAttributes.ReparsePoint) != 0 ||
            (File.GetAttributes(inventoryPath) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Generated source inventory is unsafe or exceeds export limits.");
        var inventoryBytes = await File.ReadAllBytesAsync(inventoryPath, cancellationToken);
        using var inventory = JsonDocument.Parse(inventoryBytes);
        var record = inventory.RootElement;
        if (record.ValueKind != JsonValueKind.Object || !record.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var versionNumber) || versionNumber != 1
            || !record.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Generated source inventory version is unsupported.");
        var remaining = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in files.EnumerateObject())
        {
            var expected = file.Value.ValueKind == JsonValueKind.String ? file.Value.GetString() : null;
            if (expected is null || !Regex.IsMatch(expected, @"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant)
                || remaining.Count >= MaxFiles || !remaining.TryAdd(file.Name, expected))
                throw new InvalidDataException("Generated source inventory contains invalid, duplicate, or too many entries.");
        }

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
                var entry = zip.CreateEntry(relative, CompressionLevel.Optimal);
                // Source file modification times are workspace-specific and are outside the source inventory.
                entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                await using var destination = entry.Open();
                if (relative == InventoryEntry)
                {
                    await destination.WriteAsync(inventoryBytes, cancellationToken);
                    continue;
                }
                if (!remaining.Remove(relative, out var expected))
                    throw new InvalidDataException("Generated source contains a file outside its inventory.");
                using var hash = SHA256.Create();
                await using var source = File.OpenRead(path);
                await using var hashed = new CryptoStream(source, hash, CryptoStreamMode.Read);
                await hashed.CopyToAsync(destination, cancellationToken);
                if (!string.Equals(Convert.ToHexStringLower(hash.Hash!), expected, StringComparison.Ordinal))
                    throw new InvalidDataException("Generated source hash does not match its inventory.");
            }
        }
        if (remaining.Count != 0)
            throw new InvalidDataException("Generated source is missing an inventoried file.");
    }
}
