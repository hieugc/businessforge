using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Workers;
using BusinessForge.Infrastructure.Persistence.Projects;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class ApplicationStarterExecutorTests
{
    [Fact]
    public void Pinned_manifest_requires_matching_project_and_digest()
    {
        var job = Job("{\"project\":\"crm\"}");
        ApplicationStarterGenerationExecutor.ValidateManifest(job);
        job.ManifestSnapshot = "{\"project\":\"inventory\"}";
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidateManifest(job));
        job.ManifestSha256 = Digest(job.ManifestSnapshot);
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidateManifest(job));
    }

    [Theory]
    [InlineData("../crm")]
    [InlineData("crm/app")]
    [InlineData("crm-test")]
    public void Unsafe_or_unsupported_project_identifier_is_rejected(string project)
    {
        var job = Job("{\"project\":\"crm\"}");
        job.ProjectId = project;
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidateManifest(job));
    }

    [Fact]
    public void Artifact_paths_include_attempt_fence()
    {
        var job = Job("{\"project\":\"crm\"}");
        job.AttemptCount = 1;
        var first = ApplicationStarterGenerationExecutor.ArtifactPrefix(job);
        job.AttemptCount = 2;
        Assert.NotEqual(first, ApplicationStarterGenerationExecutor.ArtifactPrefix(job));
    }

    [Fact]
    public void Pinned_profile_and_toolchain_snapshots_are_verified_before_execution()
    {
        var profile = new ArchitectureProfileCatalog().Resolve(
            ArchitectureProfileCatalog.SupportedProfileId,
            ArchitectureProfileCatalog.SupportedProfileVersion);
        var job = Job("{\"project\":\"crm\"}");
        job.ArchitectureProfileId = profile.Id;
        job.ArchitectureProfileVersion = profile.Version;
        job.ArchitectureProfileSnapshot = profile.Snapshot;
        job.ArchitectureProfileSha256 = profile.Sha256;
        job.ToolchainSnapshot = profile.ToolchainSnapshot;
        job.ToolchainSha256 = profile.ToolchainSha256;

        var starter = PinnedGenerationOptions.From(new ProjectSettings(), starterEnabled: true);
        job.GenerationOptionsSnapshot = starter.Snapshot;
        job.GenerationOptionsSha256 = starter.Sha256;
        Assert.Contains("\"effectiveBuildConfiguration\":\"Release\"", starter.Snapshot);
        ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job);

        var manifestOnly = PinnedGenerationOptions.From(new ProjectSettings(), starterEnabled: false);
        job.GenerationOptionsSnapshot = manifestOnly.Snapshot;
        job.GenerationOptionsSha256 = manifestOnly.Sha256;
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job));
        job.GenerationOptionsSnapshot = starter.Snapshot + " ";
        job.GenerationOptionsSha256 = starter.Sha256;
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job));
        job.GenerationOptionsSnapshot = starter.Snapshot;
        job.GenerationOptionsSha256 = starter.Sha256;
        job.GenerationOptionsSnapshot = null;
        job.GenerationOptionsSha256 = null;
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job));
        job.GenerationOptionsSnapshot = starter.Snapshot;
        job.GenerationOptionsSha256 = starter.Sha256;
        job.ArchitectureProfileSha256 = new string('0', 64);
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job));
    }

    [Fact]
    public async Task Worker_rejects_a_job_pinned_before_the_toolchain_changed()
    {
        var profile = new ArchitectureProfileCatalog().Resolve(
            ArchitectureProfileCatalog.SupportedProfileId, ArchitectureProfileCatalog.SupportedProfileVersion);
        var job = Job("{\"project\":\"crm\"}");
        job.ArchitectureProfileId = profile.Id;
        job.ArchitectureProfileVersion = profile.Version;
        job.ArchitectureProfileSnapshot = profile.Snapshot;
        job.ArchitectureProfileSha256 = profile.Sha256;
        job.ToolchainSnapshot = profile.ToolchainSnapshot.Split(";pnpm:", StringSplitOptions.None)[0];
        job.ToolchainSha256 = Digest(job.ToolchainSnapshot);
        var options = PinnedGenerationOptions.From(new ProjectSettings(), starterEnabled: true);
        job.GenerationOptionsSnapshot = options.Snapshot;
        job.GenerationOptionsSha256 = options.Sha256;

        var sandbox = Directory.CreateTempSubdirectory("bf-old-toolchain-");
        try
        {
            var executor = new ApplicationStarterGenerationExecutor(
                new GenerationArtifactStore(sandbox.FullName), new FixtureStarterSourceGenerator("must-not-run"));
            var error = await Assert.ThrowsAsync<InvalidDataException>(() => executor.GenerateAsync(job, default));
            Assert.Contains("enqueue a new generation job", error.Message);
            Assert.Empty(sandbox.EnumerateFileSystemInfos());
        }
        finally { sandbox.Delete(recursive: true); }
    }

    [Fact]
    public void Only_supported_provider_and_generation_components_can_be_pinned()
    {
        Assert.Throws<UnsupportedGenerationOptionsException>(() =>
            PinnedGenerationOptions.From(new ProjectSettings { DatabaseProvider = "SqlServer" }, true));
        Assert.Throws<UnsupportedGenerationOptionsException>(() =>
            PinnedGenerationOptions.From(new ProjectSettings { GenerateFrontend = false }, true));
        Assert.Equal(PinnedGenerationOptions.From(new ProjectSettings(), true).Sha256,
            PinnedGenerationOptions.From(new ProjectSettings(), true).Sha256);
        Assert.NotEqual(PinnedGenerationOptions.From(new ProjectSettings(), true).Sha256,
            PinnedGenerationOptions.From(new ProjectSettings(), false).Sha256);
    }

    [Fact]
    public void Legacy_job_without_profile_snapshot_cannot_run_starter_generation()
    {
        var job = Job("{\"project\":\"crm\"}");
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("extra", "outside its inventory")]
    [InlineData("changed", "hash does not match")]
    [InlineData("missing", "missing an inventoried file")]
    [InlineData("plan", "Architecture report does not match")]
    [InlineData("release", "Starter development evidence")]
    [InlineData("failed-tests", "Starter development evidence")]
    [InlineData("not-run", "Starter development evidence")]
    [InlineData("inconsistent-tests", "Starter development evidence")]
    [InlineData("unexecuted-tests", "Starter development evidence")]
    public async Task Worker_publishes_only_source_matching_its_plan_and_inventory(string? tamper, string? expectedError)
    {
        var sandbox = Directory.CreateTempSubdirectory("bf-ar05-");
        try
        {
            var job = Job("{\"project\":\"crm\"}");
            var profile = new ArchitectureProfileCatalog().Resolve(
                ArchitectureProfileCatalog.SupportedProfileId, ArchitectureProfileCatalog.SupportedProfileVersion);
            job.ArchitectureProfileId = profile.Id;
            job.ArchitectureProfileVersion = profile.Version;
            job.ArchitectureProfileSnapshot = profile.Snapshot;
            job.ArchitectureProfileSha256 = profile.Sha256;
            job.ToolchainSnapshot = profile.ToolchainSnapshot;
            job.ToolchainSha256 = profile.ToolchainSha256;
            var options = PinnedGenerationOptions.From(new ProjectSettings(), starterEnabled: true);
            job.GenerationOptionsSnapshot = options.Snapshot;
            job.GenerationOptionsSha256 = options.Sha256;
            CreateStarterFixture(sandbox.FullName, job, tamper);

            var workspace = Path.Combine(sandbox.FullName, "artifacts");
            IGenerationExecutor executor = new ApplicationStarterGenerationExecutor(
                new GenerationArtifactStore(workspace), new FixtureStarterSourceGenerator(Path.Combine(sandbox.FullName, "fixture")));
            if (expectedError is not null)
            {
                var error = await Assert.ThrowsAsync<InvalidDataException>(() => executor.GenerateAsync(job, default));
                Assert.Contains(expectedError, error.Message);
                Assert.False(Directory.Exists(workspace));
                return;
            }

            var first = Assert.Single(await executor.GenerateAsync(job, default), item => item.Kind == "starter-source");
            job.AttemptCount++;
            File.SetLastWriteTimeUtc(Path.Combine(sandbox.FullName, "fixture", "App.slnx"), DateTime.UtcNow.AddYears(-1));
            var second = Assert.Single(await executor.GenerateAsync(job, default), item => item.Kind == "starter-source");
            Assert.NotEqual(first.RelativePath, second.RelativePath);
            Assert.Equal(first.Sha256, second.Sha256);
        }
        finally { sandbox.Delete(recursive: true); }
    }

    [Fact]
    public async Task Real_crm_starter_execution_runs_generated_business_tests_and_produces_verified_zip()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var manifestPath = Path.Combine(repoRoot, "business", "projects", "crm.json");
        var manifest = await File.ReadAllTextAsync(manifestPath);
        var job = Job(manifest);
        var profile = new ArchitectureProfileCatalog().Resolve(
            ArchitectureProfileCatalog.SupportedProfileId, ArchitectureProfileCatalog.SupportedProfileVersion);
        job.ArchitectureProfileId = profile.Id;
        job.ArchitectureProfileVersion = profile.Version;
        job.ArchitectureProfileSnapshot = profile.Snapshot;
        job.ArchitectureProfileSha256 = profile.Sha256;
        job.ToolchainSnapshot = profile.ToolchainSnapshot;
        job.ToolchainSha256 = profile.ToolchainSha256;
        var options = PinnedGenerationOptions.From(new ProjectSettings(), starterEnabled: true);
        job.GenerationOptionsSnapshot = options.Snapshot;
        job.GenerationOptionsSha256 = options.Sha256;

        var artifactsDir = Directory.CreateTempSubdirectory("bf-ar05-real-");
        try
        {
            var store = new GenerationArtifactStore(artifactsDir.FullName);
            IGenerationExecutor executor = new ApplicationStarterGenerationExecutor(store, repoRoot);
            var outputs = await executor.GenerateAsync(job, default);
            var zipArtifact = Assert.Single(outputs, o => o.Kind == "starter-source");
            var testArtifact = Assert.Single(outputs, o => o.Kind == "test-report");
            var testVerified = await store.OpenVerifiedReadAsync(job.WorkspaceId, new GenerationArtifact
            {
                JobId = job.Id, Kind = testArtifact.Kind, RelativePath = testArtifact.RelativePath,
                Sha256 = testArtifact.Sha256, SizeBytes = testArtifact.SizeBytes
            }, default);
            await using var testStream = testVerified.Content;
            using var testDoc = await JsonDocument.ParseAsync(testStream);
            Assert.Equal("Passed", testDoc.RootElement.GetProperty("status").GetString());
            Assert.True(testDoc.RootElement.GetProperty("executed").GetBoolean());
            Assert.True(testDoc.RootElement.GetProperty("passed").GetInt32() > 0);
            Assert.Equal(0, testDoc.RootElement.GetProperty("failed").GetInt32());
            var zipVerified = await store.OpenVerifiedReadAsync(job.WorkspaceId, new GenerationArtifact
            {
                JobId = job.Id, Kind = zipArtifact.Kind, RelativePath = zipArtifact.RelativePath,
                Sha256 = zipArtifact.Sha256, SizeBytes = zipArtifact.SizeBytes
            }, default);
            await using var zipStream = zipVerified.Content;
            Assert.True(zipStream.Length > 0);
        }
        finally { artifactsDir.Delete(recursive: true); }
    }

    private static void CreateStarterFixture(string root, GenerationJob job, string? tamper)
    {
        var fixture = Path.Combine(root, "fixture");
        Directory.CreateDirectory(Path.Combine(fixture, "reports"));
        var plan = JsonSerializer.SerializeToElement(new
        {
            projectId = job.ProjectId, profileId = job.ArchitectureProfileId,
            profileVersion = job.ArchitectureProfileVersion, profileDigest = job.ArchitectureProfileSha256,
            toolchainDigest = job.ToolchainSha256
        });
        var canonicalJson = plan.GetRawText();
        var digest = Digest(canonicalJson);
        var files = new Dictionary<string, string>
        {
            ["App.slnx"] = "<Solution />",
            ["architecture-profile.json"] = job.ArchitectureProfileSnapshot!,
            ["toolchain.lock"] = job.ToolchainSnapshot!,
            ["generation-plan.json"] = JsonSerializer.Serialize(new { plan, canonicalJson, digest }),
            ["reports/release-build.json"] = """{"configuration":"Release","backend":"passed","frontend":"passed"}""",
            ["reports/architecture-report.json"] = JsonSerializer.Serialize(new
            {
                status = "Passed", planDigest = tamper == "plan" ? new string('0', 64) : digest,
                profileId = job.ArchitectureProfileId, profileVersion = job.ArchitectureProfileVersion,
                toolchainDigest = job.ToolchainSha256
            }),
            ["reports/runtime-capabilities.json"] = "{}",
            ["reports/business-inspection.json"] = "{}",
            ["reports/test-report.json"] = tamper switch
            {
                "failed-tests" => """{"status":"Failed"}""",
                "not-run" => """{"status":"NotRun","executed":false,"passed":0,"failed":0}""",
                "unexecuted-tests" => """{"status":"Passed","executed":false,"passed":0,"failed":0}""",
                _ => """{"status":"Passed","executed":true,"passed":2,"failed":0}"""
            },
            ["reports/generation-result.json"] = JsonSerializer.Serialize(new
            {
                status = "StarterVerified",
                releaseBuild = "Passed",
                architectureConformance = "Passed",
                tests = tamper is "not-run" or "inconsistent-tests" ? "NotRun" : "Passed",
                productionReady = tamper == "release",
                projectId = job.ProjectId,
                planDigest = digest,
                profileId = job.ArchitectureProfileId,
                profileVersion = job.ArchitectureProfileVersion,
                toolchainDigest = job.ToolchainSha256
            })
        };
        var inventory = files.ToDictionary(file => file.Key, file => Digest(file.Value));
        files.Add("reports/source-inventory.json", JsonSerializer.Serialize(new { version = 1, files = inventory }));
        if (tamper == "extra") files.Add("Unlisted.txt", "unexpected");
        if (tamper == "changed") files["App.slnx"] = "edited";
        if (tamper == "missing") files.Remove("App.slnx");
        foreach (var (path, contents) in files)
            File.WriteAllText(Path.Combine(fixture, path), contents);
    }

    // Generate a fresh copy per attempt; the worker must verify these files independently.
    private sealed class FixtureStarterSourceGenerator(string fixture) : IStarterSourceGenerator
    {
        public Task GenerateAsync(string manifestPath, string profilePath, string targetPath, CancellationToken cancellationToken)
        {
            foreach (var source in Directory.EnumerateFiles(fixture, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = Path.Combine(targetPath, Path.GetRelativePath(fixture, source));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
                File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(source));
            }

            return Task.CompletedTask;
        }
    }

    private static GenerationJob Job(string json) => new()
    {
        Id = Guid.NewGuid(), WorkspaceId = Guid.NewGuid(), ProjectId = "crm", AttemptCount = 1,
        ManifestSnapshot = json, ManifestSha256 = Digest(json)
    };

    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
