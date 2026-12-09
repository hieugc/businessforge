using System.Text.Json;

namespace BusinessForge.Infrastructure.Persistence.Projects.Migrations;

public sealed class WorkspaceMigrationWizard(string workspaceRoot)
{
    private readonly string _workspaceRoot = Path.GetFullPath(workspaceRoot);

    public async Task MigrateAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var targetRoot = Path.Combine(_workspaceRoot, ".businessforge", "workspaces", workspaceId.ToString("D"));
        var targetProjects = Path.Combine(targetRoot, "projects");
        var targetSettings = Path.Combine(targetRoot, "project-settings");
        var legacyProjects = Path.Combine(_workspaceRoot, "business", "projects");
        var legacySettings = Path.Combine(_workspaceRoot, ".businessforge", "project-settings");

        if (Directory.Exists(legacyProjects))
        {
            foreach (var source in Directory.EnumerateFiles(legacyProjects, "*.json").OrderBy(path => path, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var document = JsonDocument.Parse(await File.ReadAllTextAsync(source, cancellationToken));
                var projectId = document.RootElement.TryGetProperty("project", out var project)
                    ? project.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(projectId) || Path.GetFileNameWithoutExtension(source) != projectId)
                    throw new InvalidDataException($"Legacy manifest filename and project id do not match: {source}");

                Directory.CreateDirectory(targetProjects);
                var destination = Path.Combine(targetProjects, Path.GetFileName(source));
                if (!File.Exists(destination))
                    await File.WriteAllBytesAsync(destination, await File.ReadAllBytesAsync(source, cancellationToken), cancellationToken);
            }
        }

        if (Directory.Exists(legacySettings))
        {
            foreach (var source in Directory.EnumerateFiles(legacySettings, "*.json").OrderBy(path => path, StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                Directory.CreateDirectory(targetSettings);
                var destination = Path.Combine(targetSettings, Path.GetFileName(source));
                if (!File.Exists(destination))
                    await File.WriteAllBytesAsync(destination, await File.ReadAllBytesAsync(source, cancellationToken), cancellationToken);
            }
        }
    }
}
