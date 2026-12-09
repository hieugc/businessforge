using BusinessForge.ModelGen.Execution;
using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen.Output;

// Tasks: BE-07
internal enum OutputChangeKind { Create, Update, Unchanged, Stale, Conflict }

// Tasks: BE-07
internal sealed record OwnedOutputChange(
    string RelativePath, string Owner, OutputChangeKind Kind,
    string? BeforeSha256, string? ObservedSha256, string? ProposedSha256);

// Tasks: BE-07
internal sealed record GenerationChangeSet(string BaseSha256, IReadOnlyList<OwnedOutputChange> Changes);

// Tasks: BE-07
internal sealed record OwnershipApplyReceipt(
    GateOutcome Outcome, string? RevisionSha256, IReadOnlyList<PlanDiagnostic> Diagnostics);

// Tasks: BE-07
internal interface IGenerationOwnershipWriter
{
    GenerationChangeSet Plan(
        GenerationPlan previousPlan, IReadOnlyList<VerifiedStagedOutput> previousInventory,
        GenerationPlan nextPlan, IReadOnlyList<VerifiedStagedOutput> proposedInventory,
        IReadOnlyList<VerifiedStagedOutput> actualInventory);

    /// <summary>Rechecks the baseline under lock and publishes only a complete revision; never edits custom files.</summary>
    Task<OwnershipApplyReceipt> ApplyAsync(
        GenerationChangeSet changes, string expectedBaseSha256,
        GenerationStaging stage, CancellationToken cancellationToken);
}
