using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Features.Projects;
using BusinessForge.ControlApi.Persistence.Models;

namespace BusinessForge.ControlApi.Persistence;

public sealed class UnsupportedGenerationOptionsException(string message) : Exception(message);

/// <summary>Only supported settings are serialized, in stable property order.</summary>
public sealed record PinnedGenerationOptions
{
    public const string ManifestOnly = "manifest-only";
    public const string StarterRelease = "starter-release";
    public string Snapshot { get; }
    public string Sha256 { get; }

    private PinnedGenerationOptions(string snapshot)
    {
        Snapshot = snapshot;
        Sha256 = Digest(snapshot);
    }

    public static PinnedGenerationOptions From(ProjectSettings settings, bool starterEnabled)
    {
        if (settings.DatabaseProvider != "PostgreSQL")
            throw new UnsupportedGenerationOptionsException("This architecture profile supports PostgreSQL only.");
        if (!settings.GenerateBackend || !settings.GenerateFrontend)
            throw new UnsupportedGenerationOptionsException("This architecture profile requires both backend and frontend.");
        if (settings.BuildConfiguration is not ("Debug" or "Release"))
            throw new UnsupportedGenerationOptionsException("Unsupported project build configuration.");

        var snapshot = JsonSerializer.Serialize(new
        {
            version = 1,
            mode = starterEnabled ? StarterRelease : ManifestOnly,
            databaseProvider = settings.DatabaseProvider,
            requestedBuildConfiguration = settings.BuildConfiguration,
            effectiveBuildConfiguration = starterEnabled ? "Release" : null,
            generateBackend = starterEnabled,
            generateFrontend = starterEnabled
        });
        return new PinnedGenerationOptions(snapshot);
    }

    internal static void ValidateForExecution(GenerationJob job, string executorMode)
    {
        // Historical rows predate option pinning; one missing column is not a legacy row.
        if (job.GenerationOptionsSnapshot is null && job.GenerationOptionsSha256 is null)
            return;
        if (job.GenerationOptionsSnapshot is null ||
            !string.Equals(Digest(job.GenerationOptionsSnapshot), job.GenerationOptionsSha256, StringComparison.Ordinal))
            throw new InvalidDataException("Pinned generation options digest is invalid.");
        try
        {
            using var parsed = JsonDocument.Parse(job.GenerationOptionsSnapshot);
            var options = parsed.RootElement;
            var storedMode = options.GetProperty("mode").GetString();
            if (storedMode != executorMode)
                throw new InvalidDataException("The generation executor does not match the pinned mode.");
            var settings = new ProjectSettings
            {
                DatabaseProvider = options.GetProperty("databaseProvider").GetString()!,
                BuildConfiguration = options.GetProperty("requestedBuildConfiguration").GetString()!,
            };
            var canonical = From(settings, executorMode == StarterRelease);
            if (!string.Equals(canonical.Snapshot, job.GenerationOptionsSnapshot, StringComparison.Ordinal))
                throw new InvalidDataException("Unsupported pinned generation options.");
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or
                                          InvalidOperationException or UnsupportedGenerationOptionsException)
        {
            throw new InvalidDataException("Unsupported pinned generation options.", exception);
        }
    }

    private static string Digest(string snapshot) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot))).ToLowerInvariant();
}
