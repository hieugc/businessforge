using BusinessForge.ControlApi.Projects;
using FluentAssertions;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Projects;

public class ProjectRegistryWorkspaceScopeTests
{
    private static readonly Guid WorkspaceA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid WorkspaceB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static string CreateTempRoot() => Path.Combine(Path.GetTempPath(), "bf_test_root_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task CreateAsync_ShouldScopeProjectsToWorkspace()
    {
        // Arrange
        var root = CreateTempRoot();
        var registry = new ProjectRegistry(root);

        // Act
        var project = await registry.CreateAsync(
            WorkspaceA,
            new CreateProjectRequest("test-app", "Test App", "Description"),
            CancellationToken.None);

        // Assert
        project.Id.Should().Be("test-app");

        // The project manifest should be under .businessforge/workspaces/{workspaceId}/projects/
        var expectedDir = Path.Combine(root, ".businessforge", "workspaces", WorkspaceA.ToString("D"), "projects");
        Directory.Exists(expectedDir).Should().BeTrue();
        File.Exists(Path.Combine(expectedDir, "test-app.json")).Should().BeTrue();
    }

    [Fact]
    public async Task ListAsync_ShouldOnlyReturnProjectsForOwnWorkspace()
    {
        // Arrange
        var root = CreateTempRoot();
        var registry = new ProjectRegistry(root);

        // Create a project in workspace A
        await registry.CreateAsync(
            WorkspaceA,
            new CreateProjectRequest("app-a", "App A", "In workspace A"),
            CancellationToken.None);

        // Create a project in workspace B
        await registry.CreateAsync(
            WorkspaceB,
            new CreateProjectRequest("app-b", "App B", "In workspace B"),
            CancellationToken.None);

        // Act
        var listA = await registry.ListAsync(WorkspaceA, CancellationToken.None);
        var listB = await registry.ListAsync(WorkspaceB, CancellationToken.None);

        // Assert
        listA.Should().HaveCount(1);
        listA[0].Id.Should().Be("app-a");
        listB.Should().HaveCount(1);
        listB[0].Id.Should().Be("app-b");
    }

    [Fact]
    public async Task GetAsync_ShouldOnlyFindProjectsInOwnWorkspace()
    {
        // Arrange
        var root = CreateTempRoot();
        var registry = new ProjectRegistry(root);

        // Create project "my-app" in workspace A
        await registry.CreateAsync(
            WorkspaceA,
            new CreateProjectRequest("my-app", "My App", "In workspace A"),
            CancellationToken.None);

        // Act
        var found = await registry.GetAsync(WorkspaceA, "my-app", CancellationToken.None);
        var notFound = await registry.GetAsync(WorkspaceB, "my-app", CancellationToken.None);

        // Assert
        found.Should().NotBeNull();
        found!.Id.Should().Be("my-app");
        notFound.Should().BeNull();
    }
}
