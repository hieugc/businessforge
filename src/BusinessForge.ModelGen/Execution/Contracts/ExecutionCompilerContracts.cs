using System.Text.Json;

namespace BusinessForge.ModelGen.Execution.Contracts;

internal sealed record CompilerDiagnostic(string Code, string RefId, string? SourcePath, string? Detail);

// Tasks: EX-02
internal interface IExecutionGraphValidator
{
    GraphValidationResult Validate(BusinessFlow flow);
}

internal sealed record ResolvedGraphPort(string NodeId, string PortId, string TypeRef, string? ProducerNodeId);
internal sealed record ValidatedGraph(
    BusinessFlow Flow,
    IReadOnlyList<string> OrderedNodeIds,
    IReadOnlyDictionary<string, IReadOnlyList<string>> DependenciesByNode,
    IReadOnlyList<ResolvedGraphPort> InputPorts,
    IReadOnlyDictionary<string, IReadOnlySet<string>> WriteSetsByNode);
internal sealed record GraphValidationResult(ValidatedGraph? Graph, IReadOnlyList<CompilerDiagnostic> Diagnostics);

// Tasks: EX-03
internal interface IAsyncFlowMapper
{
    AsyncFlowMappingResult Map(ValidatedGraph graph, PipelineLimits limits);
}

internal sealed record PipelineLimits(int MaxDegree, int MaxNodes, int MaxResultBytes);
internal sealed record AsyncFlowMappingResult(
    IReadOnlyList<AsyncPipelineNode>? Nodes,
    IReadOnlyList<CompilerDiagnostic> Diagnostics);

// Tasks: EX-05
internal interface IExternalClientBinder
{
    ExternalClientBindingResult Bind(ExternalOperationRef operation, ApiSpecSnapshot spec);
}

internal sealed record ExternalOperationRef(
    string OperationId,
    string CredentialRef,
    TimeSpan Timeout,
    int MaxAttempts,
    ExternalRetrySafety RetrySafety);
internal enum ExternalRetrySafety { NoRetry, IdempotentOperation, RequiresIdempotencyKey }
internal sealed record ApiSpecSnapshot(string Digest, JsonElement Specification);
internal sealed record ExternalClientBinding(
    string OperationId,
    string SpecDigest,
    string RequestType,
    string ResponseType,
    string CredentialRef,
    TimeSpan Timeout,
    int MaxAttempts,
    ExternalRetrySafety RetrySafety);
internal sealed record ExternalClientBindingResult(
    ExternalClientBinding? Binding,
    IReadOnlyList<CompilerDiagnostic> Diagnostics);

// Tasks: T-01
internal interface IRuleSimulator
{
    RuleSimulationResult Run(RuleAcceptanceCase scenario, BusinessIrSnapshot snapshot, RuleFixtureSet fixtures);
}

internal sealed record RuleAcceptanceCase(
    string CaseId,
    string FeatureId,
    string IrDigest,
    IReadOnlyList<string> RuleIds,
    JsonElement Given,
    JsonElement Input,
    JsonElement Expected,
    IReadOnlyList<string> FixtureRefs,
    string Profile,
    WorkflowScenario? WorkflowPreview = null);
internal sealed record RuleFixtureSet(IReadOnlyDictionary<string, JsonElement> Values);
internal enum RuleSimulationStatus { Passed, Failed, Unsupported }
internal sealed record RuleSimulationStep(
    string RefId, JsonElement Expected, JsonElement? Actual, bool Passed, string? Reason);
internal sealed record RuleSimulationResult(
    string CaseId,
    RuleSimulationStatus Status,
    IReadOnlyList<RuleSimulationStep> Trace,
    IReadOnlyList<CompilerDiagnostic> Diagnostics);

// Tasks: T-02
internal interface IDomainTestEmitter
{
    DomainTestBindingResult BindCases(IReadOnlyList<RuleAcceptanceCase> cases, BusinessIrSnapshot snapshot);
    GeneratedTestBundle Emit(DomainTestPlan plan, DomainTestFramework framework);
}

internal enum DomainTestFramework { NUnit }
internal sealed record DomainTestCase(
    string CaseId, string FeatureId, IReadOnlyList<string> RuleIds, JsonElement Given,
    JsonElement Input, JsonElement Expected, IReadOnlyList<string> FixtureIds);
internal sealed record DomainTestPlan(string IrDigest, IReadOnlyList<DomainTestCase> Cases);
internal sealed record DomainTestBindingResult(DomainTestPlan? Plan, IReadOnlyList<CompilerDiagnostic> Diagnostics);
internal sealed record GeneratedTestFile(string RelativePath, string Source);
internal sealed record GeneratedTestCaseRef(string CaseId, string TestName, string RelativePath);
internal sealed record GeneratedTestBundle(
    DomainTestFramework Framework, string FrameworkVersion, IReadOnlyList<GeneratedTestFile> Files,
    IReadOnlyList<GeneratedTestCaseRef> CaseIndex);
