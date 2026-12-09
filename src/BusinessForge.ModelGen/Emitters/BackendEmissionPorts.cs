using BusinessForge.ModelGen.IR;

namespace BusinessForge.ModelGen.Emitters;

// Tasks: BE-02
/// <summary>Emits only declared ASP.NET Core/EF outputs and their associated OpenAPI operations.</summary>
internal interface ICrudEndpointEmitter
{
    BackendEmission Emit(BusinessIr ir, FeatureContract feature, EntityIr entity, IReadOnlyList<PlannedOutput> outputs);
}

internal sealed record BackendEmission(
    IReadOnlyDictionary<string, string> SourceByRelativePath,
    IReadOnlyList<PlanDiagnostic> Diagnostics);

// Tasks: BE-03
/// <summary>Verifies feature IDs, operation IDs and exact typed custom bindings before publication.</summary>
internal interface IBusinessActionBindingVerifier
{
    IReadOnlyList<PlanDiagnostic> Verify(
        IReadOnlyList<FeatureContract> customFeatures, IReadOnlyList<CustomActionBinding> bindings);
}

// Tasks: BE-03
internal sealed record CustomActionBinding(
    string FeatureId, string OperationId, string HandlerKey, string RequestType, string ResponseType);

// Tasks: BE-04, BE-08
/// <summary>Emits field and asynchronous-rule bindings for the declared feature without moving domain invariants.</summary>
internal interface IGeneratedValidatorEmitter
{
    BackendEmission Emit(
        FeatureContract feature, IReadOnlyList<RuleContract> rules, IReadOnlyList<PlannedOutput> outputs);
}

// Tasks: BE-05
/// <summary>Emits typed workflow configuration and graph outputs; never executes a transition.</summary>
internal interface IWorkflowConfigurationEmitter
{
    BackendEmission Emit(WorkflowContract workflow, IReadOnlyList<PlannedOutput> outputs);
}
