using BusinessForge.Application.Features.Projects;
using System.Text.Json;

namespace BusinessForge.Infrastructure.Persistence.Projects;

public sealed partial class ProjectRegistry
{
    private async Task<List<ProjectRegistration>> ReadRegistryAsync(
        WorkspaceLayout layout,
        CancellationToken cancellationToken)
    {
        var json = await File.ReadAllTextAsync(layout.RegistryPath, cancellationToken);
        return JsonSerializer.Deserialize<List<ProjectRegistration>>(json, JsonOptions)
            ?? new List<ProjectRegistration>();
    }

    private async Task WriteRegistryAsync(
        WorkspaceLayout layout,
        IEnumerable<ProjectRegistration> registrations,
        CancellationToken cancellationToken)
    {
        var ordered = registrations.OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
        await WriteJsonAtomicallyAsync(layout.RegistryPath, ordered, cancellationToken);
    }

    private async Task<ProjectSummary?> ToSummaryAsync(
        WorkspaceLayout layout,
        ProjectRegistration registration,
        CancellationToken cancellationToken)
    {
        var path = ManifestPath(layout, registration.Id);
        if (!File.Exists(path))
            return null;

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path, cancellationToken));
        var root = document.RootElement;
        var entityCount = root.TryGetProperty("entities", out var entities)
            && entities.ValueKind == JsonValueKind.Array
                ? entities.GetArrayLength()
                : 0;

        var settings = await ReadSettingsAsync(layout, registration.Id, cancellationToken);
        return new ProjectSummary(
            registration.Id,
            registration.Name,
            registration.Description,
            entityCount,
            Path.GetFileName(path),
            settings);
    }

    private async Task<ProjectSettings> ReadSettingsAsync(
        WorkspaceLayout layout,
        string projectId,
        CancellationToken cancellationToken)
    {
        var path = SettingsPath(layout, projectId);
        if (!File.Exists(path))
            return new ProjectSettings();

        var json = await File.ReadAllTextAsync(path, cancellationToken);
        var settings = JsonSerializer.Deserialize<ProjectSettings>(json, JsonOptions)
            ?? new ProjectSettings();
        return ValidateSettings(settings);
    }

    private static ProjectSettings ValidateSettings(ProjectSettings settings)
    {
        var databaseProvider = (settings.DatabaseProvider ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "postgresql" => "PostgreSQL",
            "sqlserver" => "SqlServer",
            "sqlite" => "SQLite",
            _ => throw new ArgumentException("DatabaseProvider must be PostgreSQL, SqlServer or SQLite.")
        };

        var buildConfiguration = (settings.BuildConfiguration ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "debug" => "Debug",
            "release" => "Release",
            _ => throw new ArgumentException("BuildConfiguration must be Debug or Release.")
        };

        var profileId = (settings.ArchitectureProfileId ?? string.Empty).Trim();
        var profileVersion = (settings.ArchitectureProfileVersion ?? string.Empty).Trim();
        if (profileId != "modular-monolith-clean-ddd-vslice" || profileVersion != "1.0.0")
            throw new ArgumentException("Unsupported architecture profile selection.");

        return settings with
        {
            ArchitectureProfileId = profileId,
            ArchitectureProfileVersion = profileVersion,
            DatabaseProvider = databaseProvider,
            BuildConfiguration = buildConfiguration
        };
    }

    private static string ManifestPath(WorkspaceLayout layout, string slug)
    {
        ValidateSlug(slug);
        return ResolveInside(layout.ManifestDirectory, slug + ".json");
    }

    private static string SettingsPath(WorkspaceLayout layout, string slug)
    {
        ValidateSlug(slug);
        return ResolveInside(layout.SettingsDirectory, slug + ".json");
    }

    private static string ResolveInside(string directory, string child)
    {
        var root = Path.GetFullPath(directory);
        var fullPath = Path.GetFullPath(Path.Combine(root, child));
        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(prefix, StringComparison.Ordinal))
            throw new ArgumentException("Resolved path must remain inside its configured directory.");

        return fullPath;
    }

    private static void ValidateSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug) || !SlugPattern.IsMatch(slug))
            throw new ArgumentException("Project id must be a lowercase slug containing only letters, numbers and internal hyphens.");
    }

    private static string GetString(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }

    private static string ToDisplayName(string slug)
    {
        return string.Join(" ", slug.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => char.ToUpperInvariant(x[0]) + x[1..]));
    }

    private static async Task WriteJsonAtomicallyAsync<T>(
        string path,
        T value,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions) + Environment.NewLine;
            await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
