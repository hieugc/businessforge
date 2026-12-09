using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using BusinessForge.Infrastructure.Persistence.Projects;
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
    public async Task Project_settings_persist_a_supported_architecture_profile_selection()
    {
        var root = CreateTempRoot();
        var registry = new ProjectRegistry(root);
        var project = await registry.CreateAsync(
            WorkspaceA,
            new CreateProjectRequest("profile-app", "Profile App", null),
            CancellationToken.None);

        project.Settings.ArchitectureProfileId.Should().Be("modular-monolith-clean-ddd-vslice");
        project.Settings.ArchitectureProfileVersion.Should().Be("1.0.0");

        var updated = await registry.UpdateSettingsAsync(
            WorkspaceA,
            "profile-app",
            new ProjectSettings
            {
                ArchitectureProfileId = "modular-monolith-clean-ddd-vslice",
                ArchitectureProfileVersion = "1.0.0",
                DatabaseProvider = "PostgreSQL",
                BuildConfiguration = "Release"
            },
            CancellationToken.None);

        updated.Should().NotBeNull();
        updated!.ArchitectureProfileId.Should().Be("modular-monolith-clean-ddd-vslice");
        updated.ArchitectureProfileVersion.Should().Be("1.0.0");
        updated.BuildConfiguration.Should().Be("Release");

        var persisted = await registry.GetSettingsAsync(WorkspaceA, "profile-app", CancellationToken.None);
        persisted.Should().BeEquivalentTo(updated);
    }

    [Fact]
    public async Task Legacy_settings_are_migrated_only_during_generation_enqueue()
    {
        var root = CreateTempRoot();
        var registry = new ProjectRegistry(root);
        await registry.CreateAsync(
            WorkspaceA,
            new CreateProjectRequest("legacy-profile", "Legacy Profile", null),
            CancellationToken.None);
        var settingsPath = Path.Combine(
            root, ".businessforge", "workspaces", WorkspaceA.ToString("D"),
            "project-settings", "legacy-profile.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        const string legacy = "{\"databaseProvider\":\"SQLite\",\"buildConfiguration\":\"Release\"}";
        await File.WriteAllTextAsync(settingsPath, legacy);

        var readOnly = await registry.GetSettingsAsync(WorkspaceA, "legacy-profile", CancellationToken.None);
        readOnly.Should().NotBeNull();
        readOnly!.ArchitectureProfileId.Should().Be(ArchitectureProfileCatalog.SupportedProfileId);
        (await File.ReadAllTextAsync(settingsPath)).Should().Be(legacy);

        var migrated = await registry.GetSettingsForGenerationAsync(
            WorkspaceA, "legacy-profile", CancellationToken.None);
        migrated.Should().NotBeNull();
        migrated!.ArchitectureProfileId.Should().Be(ArchitectureProfileCatalog.SupportedProfileId);
        migrated.ArchitectureProfileVersion.Should().Be(ArchitectureProfileCatalog.SupportedProfileVersion);
        migrated.DatabaseProvider.Should().Be("SQLite");
        migrated.BuildConfiguration.Should().Be("Release");

        var persisted = await File.ReadAllTextAsync(settingsPath);
        persisted.Should().Contain("\"architectureProfileId\": \"modular-monolith-clean-ddd-vslice\"");
        persisted.Should().Contain("\"architectureProfileVersion\": \"1.0.0\"");
    }

    [Fact]
    public async Task Project_settings_reject_unsupported_architecture_profile_versions()
    {
        var registry = new ProjectRegistry(CreateTempRoot());
        await registry.CreateAsync(
            WorkspaceA,
            new CreateProjectRequest("profile-app", "Profile App", null),
            CancellationToken.None);

        await FluentActions.Invoking(() => registry.UpdateSettingsAsync(
                WorkspaceA,
                "profile-app",
                new ProjectSettings { ArchitectureProfileVersion = "9.9.9" },
                CancellationToken.None))
            .Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Unsupported architecture profile*");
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
