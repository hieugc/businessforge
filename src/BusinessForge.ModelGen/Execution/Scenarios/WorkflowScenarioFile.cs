using System.Text.Json;
using System.Text.Json.Serialization;

internal static class WorkflowScenarioFile
{
    private const int MaxBytes = 64 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        MaxDepth = 16
    };

    internal static WorkflowScenario Read(string path)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[MaxBytes + 1];
        var length = stream.ReadAtLeast(buffer, buffer.Length, false);
        if (length > MaxBytes)
            throw new InvalidOperationException("Workflow scenario must be at most 64 KiB");
        var scenario = JsonSerializer.Deserialize<WorkflowScenario>(buffer.AsSpan(0, length), Options)
            ?? throw new InvalidOperationException("Workflow scenario must be a JSON object");
        if (string.IsNullOrWhiteSpace(scenario.Id) || string.IsNullOrWhiteSpace(scenario.WorkflowId) ||
            string.IsNullOrWhiteSpace(scenario.FeatureId) || string.IsNullOrWhiteSpace(scenario.GivenState) ||
            string.IsNullOrWhiteSpace(scenario.Expected.State) ||
            scenario.IrDigest.Length != 64 || !scenario.IrDigest.All(Uri.IsHexDigit) ||
            scenario.Fixtures.Any(fixture => fixture is null || string.IsNullOrWhiteSpace(fixture.FeatureId) ||
                string.IsNullOrWhiteSpace(fixture.Version)))
            throw new InvalidOperationException("Workflow scenario contains invalid ID, state, digest or fixture");
        return scenario;
    }
}
