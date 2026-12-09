using BusinessForge.Infrastructure.Persistence.Projects.Migrations;

namespace BusinessForge.ControlApi.Tests.Projects;

public sealed class WorkspaceMigrationWizardTests
{
    [Fact]
    public async Task Migration_copies_legacy_files_idempotently_without_deleting_sources()
    {
        var root = Path.Combine(Path.GetTempPath(), "bf-workspace-migration-" + Guid.NewGuid().ToString("N"));
        var workspaceId = Guid.NewGuid();
        var legacyProjects = Path.Combine(root, "business", "projects");
        var legacySettings = Path.Combine(root, ".businessforge", "project-settings");
        Directory.CreateDirectory(legacyProjects);
        Directory.CreateDirectory(legacySettings);
        var projectFile = Path.Combine(legacyProjects, "crm.json");
        var settingsFile = Path.Combine(legacySettings, "crm.json");
        await File.WriteAllTextAsync(projectFile, "{\"project\":\"crm\",\"name\":\"CRM\"}");
        await File.WriteAllTextAsync(settingsFile, "{\"databaseProvider\":\"PostgreSQL\"}");

        try
        {
            var wizard = new WorkspaceMigrationWizard(root);
            await wizard.MigrateAsync(workspaceId);
            await wizard.MigrateAsync(workspaceId);

            var target = Path.Combine(root, ".businessforge", "workspaces", workspaceId.ToString("D"));
            Assert.Equal(await File.ReadAllTextAsync(projectFile), await File.ReadAllTextAsync(Path.Combine(target, "projects", "crm.json")));
            Assert.Equal(await File.ReadAllTextAsync(settingsFile), await File.ReadAllTextAsync(Path.Combine(target, "project-settings", "crm.json")));
            Assert.True(File.Exists(projectFile));
            Assert.True(File.Exists(settingsFile));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
