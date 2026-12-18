using BusinessForge.Domain.ArchitectureProfiles;

namespace BusinessForge.Domain.Plugins;

public sealed record GeneratorPluginManifest(
    string Id,
    string Version,
    string AbiVersion,
    string OutputOwnershipPrefix,
    IReadOnlyList<string> RequiredCapabilities,
    string LicenseSpdx);

public sealed record GeneratorPluginCompatibilityResult(bool Compatible, string? Reason = null);

public sealed class GeneratorPluginRegistry
{
    public const string SupportedAbiVersion = "1.0";
    private static readonly HashSet<string> AllowedLicenses = new(StringComparer.Ordinal)
    {
        "MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC", "PostgreSQL"
    };
    private readonly Dictionary<string, GeneratorPluginManifest> _plugins = new(StringComparer.Ordinal);

    public GeneratorPluginCompatibilityResult Register(
        GeneratorPluginManifest manifest,
        ArchitectureProfileSummary targetProfile)
    {
        if (string.IsNullOrWhiteSpace(manifest.Id) || string.IsNullOrWhiteSpace(manifest.Version))
            return new(false, "Plugin id and version are required.");
        if (!string.Equals(manifest.AbiVersion, SupportedAbiVersion, StringComparison.Ordinal))
            return new(false, $"Unsupported plugin ABI version '{manifest.AbiVersion}'.");
        if (!AllowedLicenses.Contains(manifest.LicenseSpdx))
            return new(false, $"Disallowed or unapproved SPDX license '{manifest.LicenseSpdx}'.");
        var prefix = manifest.OutputOwnershipPrefix?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(prefix)
            || prefix.StartsWith('/')
            || prefix.Contains('\\')
            || prefix.Contains(':')
            || prefix.Contains("..", StringComparison.Ordinal)
            || prefix.Any(char.IsControl))
            return new(false, "Plugin output ownership prefix must be a safe relative path.");
        var normalized = prefix.TrimEnd('/');
        if (_plugins.Values.Any(p =>
            normalized.Equals(p.OutputOwnershipPrefix.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(p.OutputOwnershipPrefix.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)
            || p.OutputOwnershipPrefix.TrimEnd('/').StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase)))
            return new(false, $"Plugin output ownership prefix '{normalized}' collides with an existing plugin.");
        var missingCap = manifest.RequiredCapabilities.FirstOrDefault(
            c => !targetProfile.EnabledCapabilities.Contains(c, StringComparer.OrdinalIgnoreCase));
        if (missingCap is not null)
            return new(false, $"Target profile '{targetProfile.Id}' is missing required capability '{missingCap}'.");
        if (!_plugins.TryAdd($"{manifest.Id}@{manifest.Version}", manifest))
            return new(false, $"Plugin '{manifest.Id}@{manifest.Version}' is already registered.");
        return new(true);
    }

    public IReadOnlyList<GeneratorPluginManifest> ListRegistered()
        => _plugins.Values.OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
}
