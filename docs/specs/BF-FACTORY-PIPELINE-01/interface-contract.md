# Interface Contract — BF-FACTORY-PIPELINE-01

Existing interfaces reused:
- `IStarterSourceGenerator` (`src/BusinessForge.ControlApi/Workers/IStarterSourceGenerator.cs`)
- `IArchitectureConformanceValidator` (`src/BusinessForge.ModelGen/Execution/ArchitectureConformanceValidator.cs`)
- `IBackendEmissionPort` (`src/BusinessForge.ModelGen/Emitters/BackendEmissionPorts.cs`)

Proposed extension DTO on `GenerationContracts.cs`:
```csharp
public sealed record GenerationStageTraceDto(
    string StageId,
    string Status, // Pending | Running | Passed | Failed | Blocked
    string? OutputSha256,
    int? DurationMs,
    string? DiagnosticSummary);
```
