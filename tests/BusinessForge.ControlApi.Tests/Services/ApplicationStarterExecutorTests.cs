using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System.Security.Cryptography;
using System.Text;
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
        job.ArchitectureProfileSha256 = new string('0', 64);
        Assert.Throws<InvalidDataException>(() => ApplicationStarterGenerationExecutor.ValidatePinnedInputs(job));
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

    private static GenerationJob Job(string json) => new()
    {
        Id = Guid.NewGuid(), WorkspaceId = Guid.NewGuid(), ProjectId = "crm", AttemptCount = 1,
        ManifestSnapshot = json, ManifestSha256 = Digest(json)
    };

    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
