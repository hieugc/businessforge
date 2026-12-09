
using System.Text.Json;
using BusinessForge.ModelGen.Compilation;
using BusinessForge.ModelGen.Execution.Contracts;
using BusinessForge.ModelGen.IR;
using static BusinessForge.ModelGen.Parsing.CommandLineOptions;

namespace BusinessForge.ModelGen.Cli;

internal sealed class PreviewCommand(IManifestCompiler compiler)
{
    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal void Run(Dictionary<string, string> argsMap, CompiledManifests batch)
    {
        if (argsMap.TryGetValue("flow-simulate", out var scenarioPath))
        {
            using var scenario = JsonDocument.Parse(File.ReadAllText(scenarioPath));
            var request = scenario.RootElement;
            var project = request.GetProperty("project").GetString();
            var flowId = request.GetProperty("flowId").GetString();
            var ir = batch.Snapshots.SingleOrDefault(s => s.Ir.ProjectId == project)?.Ir;
            var flow = ir?.BusinessFlows?.SingleOrDefault(f => f.Id == flowId)
                ?? throw new InvalidOperationException($"Unknown Flow: {project}/{flowId}");
            using var cancellation = new CancellationTokenSource();
            ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
            Console.CancelKeyPress += onCancel;
            try
            {
                var result = FlowSimulator.Run(flow, request.GetProperty("inputs"),
                    request.TryGetProperty("maxSteps", out var limit) ? limit.GetInt32() : 256, cancellation.Token,
                    request.TryGetProperty("callableFixtures", out var fixtures) ? fixtures : default);
                WriteJson(result, ArchitectureProfileCatalog.JsonOptions);
            }
            finally
            {
                Console.CancelKeyPress -= onCancel;
            }
        }
        else if (argsMap.ContainsKey("async-flow-preview"))
        {
            WriteJson(batch.Snapshots.Select(StandaloneAsyncFlowEmitter.Emit), CamelCase);
        }
        else if (argsMap.TryGetValue("rule-scenario", out var ruleScenarioPath))
        {
            var request = WorkflowScenarioFile.ReadCase<RuleScenarioRequest>(ruleScenarioPath);
            var scenario = request.Scenario;
            if (scenario.WorkflowPreview is { } preview)
                WorkflowScenarioFile.Validate(preview);
            if (string.IsNullOrWhiteSpace(scenario.CaseId) || scenario.IrDigest.Length != 64 ||
                !scenario.IrDigest.All(Uri.IsHexDigit) || scenario.RuleIds.Any(string.IsNullOrWhiteSpace) ||
                scenario.FixtureRefs.Any(string.IsNullOrWhiteSpace))
                throw new InvalidOperationException("Rule scenario contains invalid case ID, digest, rule ID or fixture ref");
            var snapshot = batch.Snapshots.SingleOrDefault(item => item.Ir.ProjectId == request.Project)
                ?? throw new InvalidOperationException($"Unknown project: {request.Project}");
            IRuleSimulator simulator = new RuleSimulator();
            var report = simulator.Run(scenario, snapshot, new RuleFixtureSet(request.Fixtures));
            WriteJson(new
            {
                mode = "fixture-only-rule-preview",
                report.CaseId,
                status = report.Status.ToString().ToLowerInvariant(),
                report.Trace,
                report.Diagnostics
            }, CamelCase);
        }
        else if (argsMap.TryGetValue("workflow-scenario", out var workflowScenarioPath))
        {
            var scenario = WorkflowScenarioFile.Read(workflowScenarioPath);
            var snapshot = batch.Snapshots.SingleOrDefault(item =>
                item.Ir.Workflows.Any(workflow => workflow.Id == scenario.WorkflowId))
                ?? throw new InvalidOperationException($"Unknown workflow: {scenario.WorkflowId}");
            WriteJson(WorkflowScenarioSimulator.Run(scenario, snapshot), CamelCase);
        }
        else if (argsMap.TryGetValue("workflow-preview", out var workflowId))
        {
            var stateId = Required(argsMap, "state");
            if (!batch.Workflows.TryGetValue(workflowId, out var workflow))
                throw new InvalidOperationException($"Unknown workflow: {workflowId}");
            var preview = WorkflowBinder.AllowedTransitions(workflow, stateId);
            WriteJson(preview, CamelCase);
        }
        else if (argsMap.TryGetValue("permissions-preview", out var roleKey))
        {
            if (!batch.Permissions.TryGetValue(roleKey, out var matrix))
                throw new InvalidOperationException($"Unknown permission role: {roleKey}");
            WriteJson(matrix, CamelCase);
        }
        else if (argsMap.TryGetValue("permission-role", out var policyRole))
        {
            var featureId = Required(argsMap, "permission-feature");
            var action = Required(argsMap, "permission-action");
            if (!batch.Permissions.TryGetValue(policyRole, out var matrix))
                throw new InvalidOperationException($"Unknown permission role: {policyRole}");
            var policy = PermissionBinder.GetRequiredPolicy(matrix, featureId, action);
            WriteJson(policy, CamelCase);
        }
        else if (argsMap.ContainsKey("rules-preview"))
        {
            WriteJson(batch.Rules
                .OrderBy(rule => rule.EntityId, StringComparer.Ordinal)
                .ThenBy(rule => rule.Id, StringComparer.Ordinal), CamelCase);
        }
        else if (argsMap.TryGetValue("seed-preview", out var fixtureDirectory))
        {
            if (!Directory.Exists(fixtureDirectory))
                throw new InvalidOperationException($"Seed fixture directory does not exist: {fixtureDirectory}");

            var fixtureRoot = Path.GetFullPath(fixtureDirectory);
            var previews = new List<SeedFixturePreview>();
            foreach (var snapshot in batch.Snapshots)
            {
                var fixturePath = Path.Combine(fixtureRoot, snapshot.Ir.ProjectId + ".json");
                if (!File.Exists(fixturePath))
                    throw new InvalidOperationException($"Seed fixture file not found: {fixturePath}");

                using var fixtureDocument = JsonDocument.Parse(File.ReadAllText(fixturePath));
                previews.Add(SeedFixtureEmitter.Compile(snapshot.Ir, fixtureDocument.RootElement));
            }

            WriteJson(previews, ArchitectureProfileCatalog.JsonOptions);
        }
        else if (argsMap.ContainsKey("inspection-preview"))
        {
            WriteJson(batch.Snapshots.Select(BusinessInspectionEmitter.Emit),
                ArchitectureProfileCatalog.JsonOptions);
        }
        else if (argsMap.TryGetValue("plan-preview", out var profilePath))
        {
            var profile = ArchitectureProfileCatalog.Resolve(File.ReadAllText(profilePath));
            WriteJson(batch.Snapshots.Select(snapshot => GenerationPlanCompiler.Compile(snapshot, profile)),
                ArchitectureProfileCatalog.JsonOptions);
        }
        else if (argsMap.ContainsKey("ef-preview"))
        {
            WriteJson(batch.Snapshots.Select(snapshot => EfModelEmitter.Emit(snapshot.Ir,
                    argsMap.TryGetValue("workflow-store", out var workflowStore) && workflowStore == "true")),
                CamelCase);
        }
        else if (argsMap.ContainsKey("ir-preview"))
        {
            WriteJson(batch.Snapshots, CamelCase);
        }
        else if (argsMap.TryGetValue("ir-diff", out var previousDirectory) || argsMap.TryGetValue("migration-review", out previousDirectory))
        {
            var previousByProject = compiler.CompilePrevious(batch, previousDirectory);

            if (argsMap.ContainsKey("migration-review"))
            {
                var reviews = batch.Snapshots.Select(current => MigrationRiskClassifier.Review(
                    previousByProject.TryGetValue(current.Ir.ProjectId, out var previous) ? previous :
                        throw new InvalidOperationException($"Previous revision missing project: {current.Ir.ProjectId}"), current));
                WriteJson(reviews, ArchitectureProfileCatalog.JsonOptions);
                return;
            }

            var previews = batch.Snapshots.Select(current =>
            {
                if (!previousByProject.TryGetValue(current.Ir.ProjectId, out var previous))
                    throw new InvalidOperationException($"Previous revision missing project: {current.Ir.ProjectId}");
                return new BusinessIrDiffPreview(
                    current.Ir.ProjectId,
                    previous.Digest,
                    current.Digest,
                    RevisionDiffer.Compare(previous.Ir, current.Ir));
            }).ToArray();
            WriteJson(previews, CamelCase);
        }
        else
        {
            Console.WriteLine($"Validated {batch.Manifests.Count} project manifest(s); no files generated.");
        }
    }

    private static void WriteJson<T>(T value, JsonSerializerOptions options) =>
        Console.WriteLine(JsonSerializer.Serialize(value, options));
}
