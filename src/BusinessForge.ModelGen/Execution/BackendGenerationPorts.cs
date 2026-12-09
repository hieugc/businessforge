using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen.Execution;

internal sealed record GenerationStaging(string Root);
internal sealed record VerifiedStagedOutput(string RelativePath, string Sha256, long SizeBytes);
internal enum GateOutcome { NotRun, Passed, Failed }

// Tasks: BE-01
internal sealed record ScaffoldTemplatePin(string Id, string Version, string Sha256);

// Tasks: BE-01
internal sealed record ScaffoldReceipt(
    ScaffoldTemplatePin Pin, string LayoutSha256, IReadOnlyList<VerifiedStagedOutput> Files,
    IReadOnlyList<PlanDiagnostic> Diagnostics);

// Tasks: BE-01
internal sealed record ScaffoldVerification(
    GateOutcome LockedRestore, GateOutcome LicenseAudit, GateOutcome ReleaseBuild, GateOutcome HealthSmoke,
    IReadOnlyList<PlanDiagnostic> Diagnostics);

// Tasks: BE-01
/// <summary>Uses only a pinned template in staging; blocked dependencies or failed gates cannot publish.</summary>
internal interface IPinnedScaffold
{
    Task<ScaffoldReceipt> ScaffoldAsync(
        GenerationPlan plan, ScaffoldTemplatePin template, GenerationStaging stage, CancellationToken cancellationToken);
    Task<ScaffoldVerification> VerifyAsync(
        ScaffoldReceipt receipt, GenerationStaging stage, CancellationToken cancellationToken);
}

// Tasks: AR-03
internal sealed record GenerationStepExecution(
    GenerationPlan Plan, GeneratorStep Step, GenerationStaging Stage,
    IReadOnlyList<VerifiedStagedOutput> VerifiedAncestorOutputs);

// Tasks: AR-03
internal sealed record GenerationStepOutcome(
    GateOutcome Outcome, IReadOnlyList<VerifiedStagedOutput> Outputs, IReadOnlyList<PlanDiagnostic> Diagnostics);

// Tasks: AR-03
/// <summary>Receives one known step and may write only its declared outputs in the staging root.</summary>
internal interface IGenerationAdapter
{
    Task<GenerationStepOutcome> ExecuteAsync(GenerationStepExecution step, CancellationToken cancellationToken);
}

// Tasks: AR-03
internal interface IGenerationAdapterCatalog
{
    /// <summary>Resolves an exact approved version; missing adapters fail preflight before a step writes.</summary>
    IGenerationAdapter Resolve(string adapterId, string version);
}

// Tasks: AR-03
internal interface IGenerationPlanExecutor
{
    Task<IReadOnlyList<GenerationStepOutcome>> ExecuteAsync(
        GenerationPlan plan, GenerationStaging stage, CancellationToken cancellationToken);
}

// Tasks: AR-04
internal sealed record ReleaseBuildEvidence(
    GateOutcome Outcome, IReadOnlyDictionary<string, GateOutcome> Targets, IReadOnlyList<PlanDiagnostic> Diagnostics);

// Tasks: AR-04
internal sealed record ArchitectureViolation(PlanDiagnostic Diagnostic, string? RelativePath, int? Line, int? Column);

// Tasks: AR-04
internal sealed record ArchitectureEvidence(
    GateOutcome Outcome, string PlanSha256, IReadOnlyList<string> CheckedProjects,
    IReadOnlyList<string> CheckedRules, IReadOnlyList<ArchitectureViolation> Violations);

// Tasks: AR-04
internal interface IGeneratedReleaseBuilder
{
    Task<ReleaseBuildEvidence> BuildAsync(
        GenerationPlan plan, GenerationStaging stage, CancellationToken cancellationToken);
}

// Tasks: AR-04
/// <summary>Required skipped analyzers may never be reported as passed.</summary>
internal interface IArchitectureConformanceValidator
{
    Task<ArchitectureEvidence> ValidateAsync(
        GenerationPlanPreview plan, GenerationStaging stage, ReleaseBuildEvidence build, CancellationToken cancellationToken);
}

// Tasks: AR-05
/// <summary>
/// Prepares verified files for the existing generation executor/store contract. Does not own worker leases,
/// fencing, workspace authorization, storage or terminal state. Required gates must pass before handoff.
/// </summary>
internal interface IGenerationPublishGate
{
    Task<IReadOnlyList<VerifiedStagedOutput>> CollectAsync(
        GenerationPlanPreview plan, GenerationStaging stage, ReleaseBuildEvidence build,
        ArchitectureEvidence architecture, GateOutcome requiredTests, CancellationToken cancellationToken);
}
