using BusinessForge.Engine.Generation;

namespace BusinessForge.ControlApi.Workers;

internal sealed class EngineStarterSourceGenerator : IStarterSourceGenerator
{
    private readonly string _root;

    public EngineStarterSourceGenerator(string trustedRepositoryRoot)
    {
        _root = Path.GetFullPath(trustedRepositoryRoot);
        if (!File.Exists(Path.Combine(_root, "BusinessForge.slnx")))
            throw new ArgumentException("Trusted generator repository not found.", nameof(trustedRepositoryRoot));
    }

    public Task GenerateAsync(string manifestPath, string profilePath, string targetPath, CancellationToken cancellationToken) =>
        Task.Run(() => ApplicationGenerator.Generate(_root, manifestPath, targetPath, verify: true, profilePath: profilePath),
            cancellationToken);
}
