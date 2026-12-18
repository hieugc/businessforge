using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusinessForge.Domain.ArchitectureProfiles;

public sealed record PinnedArchitectureProfile(
    string Id, string Version, string Snapshot, string Sha256,
    string ToolchainSnapshot, string ToolchainSha256);

public sealed record ArchitectureProfileSummary(
    string Id,
    string Version,
    string DeploymentTopology,
    string ApplicationArchitecture,
    string DomainModel,
    string CodeOrganization,
    string ApiPresentation,
    string FrontendPresentation,
    string PersistenceProvider,
    IReadOnlyList<string> EnabledCapabilities,
    string Sha256);

internal sealed record ArchitectureProfileDefinition(
    string SchemaVersion, string Id, string Version, string DeploymentTopology,
    string ApplicationArchitecture, string DomainModel, string CodeOrganization,
    string ApiPresentation, string FrontendPresentation, string PersistenceProvider,
    IReadOnlyList<string> IntegrationStyles, IReadOnlyList<string> EnabledCapabilities);

/// <summary>Resolves immutable, versioned architecture and toolchain inputs for generation jobs.</summary>
public sealed class ArchitectureProfileCatalog
{
    public const string SupportedProfileId = "modular-monolith-clean-ddd-vslice";
    public const string SupportedProfileVersion = "1.0.0";
    public const string SecondaryProfileId = "vertical-slice-minimal-api";
    public const string SecondaryProfileVersion = "1.0.0";
    public static string ToolchainSnapshot { get; } = ReadToolchainSnapshot();
    private const string ResourceName =
        "BusinessForge.Domain.ArchitectureProfiles.modular-monolith-clean-ddd-vslice-1.0.0.json";
    private const string SecondaryProfileJson = """
        {
          "schemaVersion": "1.0",
          "id": "vertical-slice-minimal-api",
          "version": "1.0.0",
          "deploymentTopology": "ModularMonolith",
          "applicationArchitecture": "CleanArchitecture",
          "domainModel": "DDDTactical",
          "codeOrganization": "VerticalSlice",
          "apiPresentation": "MinimalApi",
          "frontendPresentation": "ReactSPA",
          "persistenceProvider": "EFCorePostgreSQL",
          "integrationStyles": ["REST"],
          "enabledCapabilities": ["backend", "database", "frontend", "models", "tests"]
        }
        """;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public IReadOnlyList<ArchitectureProfileSummary> ListAll()
    {
        return
        [
            ToSummary(Resolve(SupportedProfileId, SupportedProfileVersion)),
            ToSummary(Resolve(SecondaryProfileId, SecondaryProfileVersion)),
        ];
    }

    private ArchitectureProfileSummary ToSummary(PinnedArchitectureProfile pinned)
    {
        var definition = ParseAndValidate(pinned.Snapshot, pinned.Id, pinned.Version);
        return new ArchitectureProfileSummary(
            definition.Id,
            definition.Version,
            definition.DeploymentTopology,
            definition.ApplicationArchitecture,
            definition.DomainModel,
            definition.CodeOrganization,
            definition.ApiPresentation,
            definition.FrontendPresentation,
            definition.PersistenceProvider,
            definition.EnabledCapabilities,
            pinned.Sha256);
    }

    public PinnedArchitectureProfile Resolve(string profileId, string profileVersion)
    {
        string snapshot;
        if (profileId == SupportedProfileId && profileVersion == SupportedProfileVersion)
        {
            using var stream = typeof(ArchitectureProfileCatalog).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException("The pinned architecture profile resource is missing.");
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            snapshot = reader.ReadToEnd();
        }
        else if (profileId == SecondaryProfileId && profileVersion == SecondaryProfileVersion)
        {
            snapshot = SecondaryProfileJson;
        }
        else
        {
            throw new ArgumentException("Unsupported architecture profile selection.");
        }
        var definition = ParseAndValidate(snapshot, profileId, profileVersion);
        var canonical = JsonSerializer.Serialize(Canonicalize(definition), JsonOptions);
        var result = new PinnedArchitectureProfile(
            definition.Id, definition.Version, snapshot, Digest(canonical),
            ToolchainSnapshot, Digest(ToolchainSnapshot));
        ValidatePinned(result);
        return result;
    }

    public static void ValidatePinned(PinnedArchitectureProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ValidatePinned(profile.Id, profile.Version, profile.Snapshot, profile.Sha256,
            profile.ToolchainSnapshot, profile.ToolchainSha256);
    }

    public static void ValidatePinned(
        string? profileId, string? profileVersion, string? profileSnapshot, string? profileSha256,
        string? toolchainSnapshot, string? toolchainSha256)
    {
        if (string.IsNullOrWhiteSpace(profileId) || string.IsNullOrWhiteSpace(profileVersion)
            || string.IsNullOrWhiteSpace(profileSnapshot) || string.IsNullOrWhiteSpace(profileSha256)
            || string.IsNullOrWhiteSpace(toolchainSnapshot) || string.IsNullOrWhiteSpace(toolchainSha256))
            throw new ArgumentException("Generation job is missing pinned profile or toolchain inputs.");
        var definition = ParseAndValidate(profileSnapshot, profileId, profileVersion);
        var canonical = JsonSerializer.Serialize(Canonicalize(definition), JsonOptions);
        if (Digest(canonical) != profileSha256.ToLowerInvariant())
            throw new ArgumentException("Pinned architecture profile digest mismatch.");
        if (toolchainSnapshot.Length > 2000 || Digest(toolchainSnapshot) != toolchainSha256.ToLowerInvariant())
            throw new ArgumentException("Pinned toolchain digest mismatch.");
    }

    private static ArchitectureProfileDefinition ParseAndValidate(
        string snapshot, string profileId, string profileVersion)
    {
        ArchitectureProfileDefinition definition;
        try
        {
            definition = JsonSerializer.Deserialize<ArchitectureProfileDefinition>(snapshot, JsonOptions)
                ?? throw new JsonException("Profile document is empty.");
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Architecture profile snapshot is invalid.", nameof(snapshot), exception);
        }

        var capabilities = definition.EnabledCapabilities?.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        var integrations = definition.IntegrationStyles?.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        var validProfileId = (definition.Id == SupportedProfileId && definition.Version == SupportedProfileVersion)
            || (definition.Id == SecondaryProfileId && definition.Version == SecondaryProfileVersion);
        if (definition.SchemaVersion != "1.0" || !validProfileId || definition.Id != profileId
            || definition.Version != profileVersion || definition.DeploymentTopology != "ModularMonolith"
            || definition.ApplicationArchitecture != "CleanArchitecture" || definition.DomainModel != "DDDTactical"
            || definition.CodeOrganization != "VerticalSlice" || definition.ApiPresentation != "MinimalApi"
            || definition.FrontendPresentation != "ReactSPA" || definition.PersistenceProvider != "EFCorePostgreSQL"
            || integrations is null || !integrations.SequenceEqual(new[] { "REST" }, StringComparer.Ordinal)
            || capabilities is null || !capabilities.SequenceEqual(
                new[] { "backend", "database", "frontend", "models", "tests" }, StringComparer.Ordinal))
            throw new ArgumentException("Unsupported architecture profile dimensions.");
        return definition with { IntegrationStyles = integrations, EnabledCapabilities = capabilities };
    }

    private static ArchitectureProfileDefinition Canonicalize(ArchitectureProfileDefinition definition) =>
        definition with
        {
            IntegrationStyles = definition.IntegrationStyles.OrderBy(value => value, StringComparer.Ordinal).ToArray(),
            EnabledCapabilities = definition.EnabledCapabilities.OrderBy(value => value, StringComparer.Ordinal).ToArray()
        };


    private static string ReadToolchainSnapshot()
    {
        using var stream = typeof(ArchitectureProfileCatalog).Assembly.GetManifestResourceStream("BusinessForge.Generation.Toolchain")
            ?? throw new InvalidOperationException("Pinned generation toolchain is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().TrimEnd('\r', '\n');
    }

    private static string Digest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
