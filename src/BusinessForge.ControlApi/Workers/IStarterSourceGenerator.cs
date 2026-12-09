namespace BusinessForge.ControlApi.Workers;

/// <summary>Generates the starter tree consumed by the worker's independent artifact verification.</summary>
internal interface IStarterSourceGenerator
{
    Task GenerateAsync(string manifestPath, string profilePath, string targetPath, CancellationToken cancellationToken);
}
