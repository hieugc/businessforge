using System.Security.Cryptography;
using System.Text;
using BusinessForge.ControlApi.Persistence.Models;
using BusinessForge.ControlApi.Workers;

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

    private static GenerationJob Job(string json) => new()
    {
        Id = Guid.NewGuid(), WorkspaceId = Guid.NewGuid(), ProjectId = "crm", AttemptCount = 1,
        ManifestSnapshot = json, ManifestSha256 = Digest(json)
    };

    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
