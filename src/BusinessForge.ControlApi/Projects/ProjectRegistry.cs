using System.Text.Json;
using System.Text.RegularExpressions;

namespace BusinessForge.ControlApi.Projects;

public sealed record CreateProjectRequest(string Slug, string Name, string? Description);

public sealed record ProjectSettings
{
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
    string ManifestFile,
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

    private readonly string _manifestDirectory;
    private readonly string _stateDirectory;
    private readonly string _settingsDirectory;
    private readonly string _registryPath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ProjectRegistry(string workspaceRoot)
    {
        var root = Path.GetFullPath(workspaceRoot);
        _manifestDirectory = Path.GetFullPath(Path.Combine(root, "business", "projects"));
        _stateDirectory = Path.GetFullPath(Path.Combine(root, ".businessforge"));
        _settingsDirectory = ResolveInside(_stateDirectory, "project-settings");
        _registryPath = ResolveInside(_stateDirectory, "projects.json");
    }

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(cancellationToken);
            var projects = new List<ProjectSummary>();

            foreach (var registration in registrations.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                var summary = await ToSummaryAsync(registration, cancellationToken);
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

    public async Task<ProjectSummary?> GetAsync(string projectId, CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var projects = await ListAsync(cancellationToken);
        return projects.FirstOrDefault(x => string.Equals(x.Id, projectId, StringComparison.Ordinal));
    }

    public async Task<ProjectSummary> CreateAsync(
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

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(cancellationToken);
            var manifestPath = ManifestPath(slug);
            var settingsPath = SettingsPath(slug);

            if (registrations.Any(x => x.Id == slug) || File.Exists(manifestPath))
                throw new ProjectAlreadyExistsException(slug);

            Directory.CreateDirectory(_manifestDirectory);
            Directory.CreateDirectory(_settingsDirectory);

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
                await WriteRegistryAsync(registrations, cancellationToken);
            }
            catch
            {
                if (File.Exists(manifestPath)) File.Delete(manifestPath);
                if (File.Exists(settingsPath)) File.Delete(settingsPath);
                throw;
            }

            return (await ToSummaryAsync(registration, cancellationToken))
                ?? throw new InvalidOperationException("Created project manifest could not be read.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectSettings?> GetSettingsAsync(
        string projectId,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(cancellationToken);
            if (!registrations.Any(x => x.Id == projectId) || !File.Exists(ManifestPath(projectId)))
                return null;

            return await ReadSettingsAsync(projectId, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProjectSettings?> UpdateSettingsAsync(
        string projectId,
        ProjectSettings settings,
        CancellationToken cancellationToken = default)
    {
        ValidateSlug(projectId);
        var validated = ValidateSettings(settings);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var registrations = await EnsureRegistryAsync(cancellationToken);
            if (!registrations.Any(x => x.Id == projectId) || !File.Exists(ManifestPath(projectId)))
                return null;

            Directory.CreateDirectory(_settingsDirectory);
            await WriteJsonAtomicallyAsync(SettingsPath(projectId), validated, cancellationToken);
            return validated;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<ProjectRegistration>> EnsureRegistryAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_manifestDirectory);
        Directory.CreateDirectory(_stateDirectory);
        Directory.CreateDirectory(_settingsDirectory);

        var registryExists = File.Exists(_registryPath);
        var registrations = registryExists
            ? await ReadRegistryAsync(cancellationToken)
            : new List<ProjectRegistration>();

        var knownIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var registration in registrations)
        {
            ValidateSlug(registration.Id);
            if (!knownIds.Add(registration.Id))
                throw new InvalidDataException($"Duplicate project registration: {registration.Id}");
        }

        var changed = false;
        foreach (var manifestPath in Directory.EnumerateFiles(_manifestDirectory, "*.json").OrderBy(x => x, StringComparer.Ordinal))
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
            await WriteRegistryAsync(registrations, cancellationToken);

        return registrations;
    }

    private async Task<List<ProjectRegistration>> ReadRegistryAsync(CancellationToken cancellationToken)
    {
        var json = await File.ReadAllTextAsync(_registryPath, cancellationToken);
        return JsonSerializer.Deserialize<List<ProjectRegistration>>(json, JsonOptions)
            ?? new List<ProjectRegistration>();
    }

    private async Task WriteRegistryAsync(
        IEnumerable<ProjectRegistration> registrations,
        CancellationToken cancellationToken)
    {
        var ordered = registrations.OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
        await WriteJsonAtomicallyAsync(_registryPath, ordered, cancellationToken);
    }

    private async Task<ProjectSummary?> ToSummaryAsync(
        ProjectRegistration registration,
        CancellationToken cancellationToken)
    {
        var path = ManifestPath(registration.Id);
        if (!File.Exists(path))
            return null;

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path, cancellationToken));
        var root = document.RootElement;
        var entityCount = root.TryGetProperty("entities", out var entities)
            && entities.ValueKind == JsonValueKind.Array
                ? entities.GetArrayLength()
                : 0;

        var settings = await ReadSettingsAsync(registration.Id, cancellationToken);
        return new ProjectSummary(
            registration.Id,
            registration.Name,
            registration.Description,
            entityCount,
            Path.GetFileName(path),
            settings);
    }

    private async Task<ProjectSettings> ReadSettingsAsync(
        string projectId,
        CancellationToken cancellationToken)
    {
        var path = SettingsPath(projectId);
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

        return settings with
        {
            DatabaseProvider = databaseProvider,
            BuildConfiguration = buildConfiguration
        };
    }

    private string ManifestPath(string slug)
    {
        ValidateSlug(slug);
        return ResolveInside(_manifestDirectory, slug + ".json");
    }

    private string SettingsPath(string slug)
    {
        ValidateSlug(slug);
        return ResolveInside(_settingsDirectory, slug + ".json");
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
        return string.Join(' ', slug.Split('-', StringSplitOptions.RemoveEmptyEntries)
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
