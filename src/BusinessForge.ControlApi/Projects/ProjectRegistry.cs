using System.Text.Json;
using System.Text.RegularExpressions;

namespace BusinessForge.ControlApi.Projects;

public sealed record CreateProjectRequest(string Slug, string Name, string? Description);

public sealed record ManifestSnapshot(string Version, string Sha256, string Content);

public sealed record ProjectSettings
{
    public string ArchitectureProfileId { get; init; } = "modular-monolith-clean-ddd-vslice";
    public string ArchitectureProfileVersion { get; init; } = "1.0.0";
    public string DatabaseProvider { get; init; } = "PostgreSQL";
    public string BuildConfiguration { get; init; } = "Debug";
    public bool GenerateBackend { get; init; } = true;
    public bool GenerateFrontend { get; init; } = true;
}

public sealed record ProjectSummary(
    string Id,
    string Name,
    string Description,
    int EntityCount,
    string File,
    ProjectSettings Settings);

internal sealed record ProjectRegistration(
    string Id,
    string Name,
    string Description,
    DateTimeOffset CreatedAt);

public sealed class ProjectAlreadyExistsException(string slug)
    : Exception($"Project '{slug}' already exists.");

public sealed class ProjectRegistry
{
    private static readonly Regex SlugPattern = new(
        "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _workspaceRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private sealed record WorkspaceLayout(
        string StateDirectory,
        string ManifestDirectory,
        string SettingsDirectory,
        string RegistryPath);

    public ProjectRegistry(string workspaceRoot)
    {
        _workspaceRoot = Path.GetFullPath(workspaceRoot);
    }

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var layout = LayoutFor(workspaceId);
            var registrations = await EnsureRegistryAsync(layout, cancellationToken);
            var projects = new List<ProjectSummary>();

            foreach (var registration in registrations.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                var summary = await ToSummaryAsync(layout, registration, cancellationToken);
                if (summary is not null)
                    projects.Add(summary);
            }

            return projects;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectSummary?> GetAsync(
        Guid workspaceId,
        string projectId,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var projects = await ListAsync(workspaceId, cancellationToken);
        return projects.FirstOrDefault(x => string.Equals(x.Id, projectId, StringComparison.Ordinal));
    }

    public async Task<ProjectSummary> CreateAsync(
        Guid workspaceId,
        CreateProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var slug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        ValidateSlug(slug);

        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 80 || name.Any(char.IsControl))
            throw new ArgumentException("Project name must contain 2–80 printable characters.", nameof(request));

        var description = (request.Description ?? string.Empty).Trim();
        if (description.Length > 500)
            throw new ArgumentException("Project description cannot exceed 500 characters.", nameof(request));

        var layout = LayoutFor(workspaceId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(layout, cancellationToken);
            var manifestPath = ManifestPath(layout, slug);
            var settingsPath = SettingsPath(layout, slug);

            if (registrations.Any(x => x.Id == slug) || File.Exists(manifestPath))
                throw new ProjectAlreadyExistsException(slug);

            Directory.CreateDirectory(layout.ManifestDirectory);
            Directory.CreateDirectory(layout.SettingsDirectory);

            var registration = new ProjectRegistration(
                slug,
                name,
                description,
                DateTimeOffset.UtcNow);

            var manifest = new Dictionary<string, object?>
            {
                ["schemaVersion"] = "1.0",
                ["project"] = slug,
                ["name"] = name,
                ["description"] = description,
                ["types"] = Array.Empty<object>(),
                ["entities"] = Array.Empty<object>()
            };

            try
            {
                await WriteJsonAtomicallyAsync(manifestPath, manifest, cancellationToken);
                await WriteJsonAtomicallyAsync(settingsPath, new ProjectSettings(), cancellationToken);
                registrations.Add(registration);
                await WriteRegistryAsync(layout, registrations, cancellationToken);
            }
            catch
            {
                if (File.Exists(manifestPath)) File.Delete(manifestPath);
                if (File.Exists(settingsPath)) File.Delete(settingsPath);
                throw;
            }

            return (await ToSummaryAsync(layout, registration, cancellationToken))
                ?? throw new InvalidOperationException("Created project manifest could not be read.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ManifestSnapshot?> GetManifestSnapshotAsync(
        Guid workspaceId,
        string projectId,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var layout = LayoutFor(workspaceId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(layout, cancellationToken);
            var path = ManifestPath(layout, projectId);
            if (!registrations.Any(item => item.Id == projectId) || !File.Exists(path))
                return null;
            var content = await File.ReadAllTextAsync(path, cancellationToken);
            using var document = JsonDocument.Parse(content);
            var version = GetString(document.RootElement, "schemaVersion");
            if (version is null)
                return null;
            var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
            return new ManifestSnapshot(version, digest, content);
        }
        finally
        {
            _gate.Release();
        }
    }

    public static void ValidateManifestSnapshot(string projectId, string content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > 4 * 1024 * 1024)
            throw new ArgumentException("Manifest snapshot must contain 1–4 MiB of JSON.", nameof(content));
        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !string.Equals(GetString(root, "project"), projectId, StringComparison.Ordinal)
                || GetString(root, "schemaVersion") != "1.0")
                throw new ArgumentException("Manifest project or schema version is invalid.", nameof(content));
            foreach (var collection in new[] { "types", "entities", "relationships", "features", "roles", "grants", "rules", "workflows" })
                if (root.TryGetProperty(collection, out var value) && value.ValueKind != JsonValueKind.Array)
                    throw new ArgumentException("Manifest collection must be an array: " + collection, nameof(content));
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Manifest snapshot is not valid JSON.", nameof(content), exception);
        }
    }

    public async Task<string?> GetManifestVersionAsync(
        Guid workspaceId,
        string projectId,
        CancellationToken cancellationToken = default) =>
        (await GetManifestSnapshotAsync(workspaceId, projectId, cancellationToken))?.Version;

    public async Task<ProjectSettings?> GetSettingsAsync(
        Guid workspaceId,
        string projectId,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var layout = LayoutFor(workspaceId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(layout, cancellationToken);
            if (!registrations.Any(x => x.Id == projectId) || !File.Exists(ManifestPath(layout, projectId)))
                return null;

            return await ReadSettingsAsync(layout, projectId, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Materializes missing architecture-profile fields during an explicit generation enqueue.
    /// Ordinary settings reads remain side-effect free.
    /// </summary>
    public async Task<ProjectSettings?> GetSettingsForGenerationAsync(
        Guid workspaceId,
        string projectId,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var layout = LayoutFor(workspaceId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(layout, cancellationToken);
            if (!registrations.Any(x => x.Id == projectId) || !File.Exists(ManifestPath(layout, projectId)))
                return null;

            var path = SettingsPath(layout, projectId);
            var hasProfileSelection = false;
            if (File.Exists(path))
            {
                using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path, cancellationToken));
                hasProfileSelection =
                    document.RootElement.TryGetProperty("architectureProfileId", out _)
                    && document.RootElement.TryGetProperty("architectureProfileVersion", out _);
            }

            var settings = await ReadSettingsAsync(layout, projectId, cancellationToken);
            if (!hasProfileSelection)
            {
                Directory.CreateDirectory(layout.SettingsDirectory);
                await WriteJsonAtomicallyAsync(path, settings, cancellationToken);
            }
            return settings;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectSettings?> UpdateSettingsAsync(
        Guid workspaceId,
        string projectId,
        ProjectSettings settings,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var validated = ValidateSettings(settings);
        var layout = LayoutFor(workspaceId);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(layout, cancellationToken);
            if (!registrations.Any(x => x.Id == projectId) || !File.Exists(ManifestPath(layout, projectId)))
                return null;

            Directory.CreateDirectory(layout.SettingsDirectory);
            await WriteJsonAtomicallyAsync(SettingsPath(layout, projectId), validated, cancellationToken);
            return validated;
        }
        finally
        {
            _gate.Release();
        }
    }

    private WorkspaceLayout LayoutFor(Guid workspaceId)
    {
        var stateDirectory = Path.GetFullPath(
            Path.Combine(_workspaceRoot, ".businessforge", "workspaces", workspaceId.ToString("D")));
        return new WorkspaceLayout(
            stateDirectory,
            ResolveInside(stateDirectory, "projects"),
            ResolveInside(stateDirectory, "project-settings"),
            ResolveInside(stateDirectory, "projects.json"));
    }

    private async Task<List<ProjectRegistration>> EnsureRegistryAsync(
        WorkspaceLayout layout,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(layout.ManifestDirectory);
        Directory.CreateDirectory(layout.StateDirectory);
        Directory.CreateDirectory(layout.SettingsDirectory);

        var registryExists = File.Exists(layout.RegistryPath);
        var registrations = registryExists
            ? await ReadRegistryAsync(layout, cancellationToken)
            : new List<ProjectRegistration>();

        var knownIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var registration in registrations)
        {
            ValidateSlug(registration.Id);
            if (!knownIds.Add(registration.Id))
                throw new InvalidDataException($"Duplicate project registration: {registration.Id}");
        }

        var changed = false;
        foreach (var manifestPath in Directory.EnumerateFiles(layout.ManifestDirectory, "*.json").OrderBy(x => x, StringComparer.Ordinal))
        {
            var slug = Path.GetFileNameWithoutExtension(manifestPath);
            if (!SlugPattern.IsMatch(slug))
                continue;

            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath, cancellationToken));
            var root = document.RootElement;
            var manifestId = GetString(root, "project");
            if (!string.Equals(manifestId, slug, StringComparison.Ordinal))
                throw new InvalidDataException($"Manifest filename and project id do not match: {manifestPath}");

            if (!knownIds.Add(slug))
                continue;

            var name = GetString(root, "name");
            var description = GetString(root, "description");
            registrations.Add(new ProjectRegistration(
                slug,
                string.IsNullOrWhiteSpace(name) ? ToDisplayName(slug) : name,
                description,
                DateTimeOffset.UtcNow));
            changed = true;
        }

        if (!registryExists || changed)
            await WriteRegistryAsync(layout, registrations, cancellationToken);

        return registrations;
    }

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
