using BusinessForge.Infrastructure.Persistence.Projects;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class StarterDatabaseOnlyTests
{
    [Fact]
    public async Task DisableManifestFallback_IgnoresLooseJsonManifestFiles()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-db-only-{Guid.NewGuid():N}");
        try
        {
            var workspaceId = Guid.NewGuid();
            var manifestDir = Path.Combine(tempRoot, ".businessforge", "workspaces", workspaceId.ToString("D"), "projects");
            Directory.CreateDirectory(manifestDir);
            await File.WriteAllTextAsync(
                Path.Combine(manifestDir, "rogue.json"),
                """{"project":"rogue","name":"Rogue Project","schemaVersion":"1.0.0"}""");

            var strictRegistry = new ProjectRegistry(tempRoot, disableManifestFallback: true);
            var strictList = await strictRegistry.ListAsync(workspaceId);
            Assert.Empty(strictList);

            var fallbackRegistry = new ProjectRegistry(tempRoot, disableManifestFallback: false);
            var fallbackList = await fallbackRegistry.ListAsync(workspaceId);
            Assert.Single(fallbackList);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
