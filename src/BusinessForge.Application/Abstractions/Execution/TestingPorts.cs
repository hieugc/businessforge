using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusinessForge.Application.Abstractions.Execution;

// Tasks: T-01
public interface IAcceptanceCaseStore
{
    Task<ContractResult<VersionedAcceptanceCase>> SaveAsync(
        ScenarioDraft draft, RevisionIdentity expectedRevision, CancellationToken cancellationToken);
}

public sealed record ScenarioDraft(
    string CaseId,
    string FeatureId,
    IReadOnlyList<string> RuleIds,
    JsonElement Given,
    JsonElement Input,
    JsonElement Expected,
    IReadOnlyList<string> FixtureRefs,
    string Profile,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? WorkflowId = null);

public sealed record VersionedAcceptanceCase(
    ScenarioDraft Draft, RevisionIdentity Revision, long Version, string IrDigest);

public interface IAcceptanceCaseReader
{
    Task<ContractResult<VersionedAcceptanceCase>> FindAsync(
        WorkspaceProject project, Guid revisionId, string caseId, CancellationToken cancellationToken);
}

// Tasks: T-04
public interface IJourneyFixture
{
    Task<ContractResult<JourneySession>> ResetAsync(
        RevisionIdentity project, Guid testRunId, CancellationToken cancellationToken);
}

public interface IJourneyRunner
{
    Task<JourneyResult> RunAsync(
        BrowserJourney journey, JourneySession session, CancellationToken cancellationToken);
}

public sealed record JourneySession(
    Guid TestRunId, RevisionIdentity Revision, Uri BaseUri, string IsolatedWorkspaceRef);
public enum JourneyAction { Navigate, Click, Fill, AssertText, AssertHttp }
public sealed record JourneyStep(
    string Id, JourneyAction Action, string Target, string? FixtureValueRef, string? Expected);
public sealed record BrowserJourney(
    string Id, string RoleId, string FixtureRevision, TimeSpan Timeout, IReadOnlyList<JourneyStep> Steps);
public sealed record JourneyStepResult(
    string StepId, SuiteStatus Status, string? Expected, string? Actual, TimeSpan Elapsed);
public sealed record JourneyResult(
    string JourneyId, SuiteStatus Status, IReadOnlyList<JourneyStepResult> Steps, string? SanitizedArtifactRef);

// Tasks: T-05
public interface ITestProfileRunner
{
    ContractResult<SuitePlan> Resolve(TestProfile profile, CapabilitySnapshot capabilities);
    Task<GateReport> RunAsync(SuitePlan plan, CancellationToken cancellationToken);
}

public sealed record TestProfile(string ProfileId, RevisionIdentity Revision);
public sealed record CapabilitySnapshot(string SdkVersion, bool DockerAvailable, bool BrowserAvailable);
public sealed record PlannedSuite(string Id, string CommandId, TimeSpan Timeout, bool Required);
public sealed record SuitePlan(TestProfile Profile, CapabilitySnapshot Capabilities, IReadOnlyList<PlannedSuite> Suites);
public enum SuiteStatus { Passed, Failed, Skipped, Blocked, TimedOut, Cancelled }
public sealed record SuiteReport(
    string SuiteId, SuiteStatus Status, int? ExitCode, string? Reason, IReadOnlyList<string> ArtifactRefs);
public sealed record GateReport(TestProfile Profile, bool EligibleToPublish, IReadOnlyList<SuiteReport> Suites);

// Tasks: T-06
public interface IRegressionScenarioRunner
{
    Task<RegenerationReport> AssertRegenerationAsync(
        RegenerationCase fixture, CancellationToken cancellationToken);

    Task<ConcurrencyReport> RunConcurrentScenarioAsync(
        ConcurrencyCase scenario, CancellationToken cancellationToken);
}

public sealed record RegenerationCase(
    RevisionIdentity Baseline, string FixtureRef, int Seed, string MutationRef,
    IReadOnlySet<string> AllowedChangedPaths);
public enum RegenerationFileOwner { Generated, Custom, Handwritten }
public sealed record RegenerationFileResult(
    string RelativePath, RegenerationFileOwner Owner, string? BaselineSha256, string? RepeatSha256,
    string? MutatedSha256);
public sealed record RegenerationReport(
    bool Passed, IReadOnlyList<RegenerationFileResult> Files, IReadOnlyList<ContractDiagnostic> Violations);

public enum ConcurrentOperation { Insert, Update, Claim }
public sealed record ConcurrencyCase(
    RevisionIdentity Revision, string FixtureRef, int Seed, ConcurrentOperation Operation,
    int Workers, TimeSpan BarrierTimeout);
public sealed record ConcurrencyReport(
    int Seed, int Committed, int Rejected, int Claimed, int SideEffects,
    IReadOnlyList<ContractDiagnostic> Violations);
