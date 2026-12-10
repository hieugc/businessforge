using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BusinessForge.Engine.Generation.Emitters;
using BusinessForge.ModelGen.Emitters;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Generates an isolated, independent starter application from the versioned GenerationPlan.
/// Replaces scripts/generate_application.py.
/// </summary>
public static partial class ApplicationGenerator
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectIdRegex();

    public static string Generate(
        string repoRoot,
        string manifestPath,
        string targetDir,
        bool verify = false,
        string? previousDir = null,
        string? profilePath = null,
        string? seedFixturePath = null,
        IReadOnlyList<string>? httpActionIds = null)
    {
        httpActionIds ??= [];
        profilePath ??= Path.Combine(repoRoot, "business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json");
        var manifest = Path.GetFullPath(manifestPath);
        var target = Path.GetFullPath(targetDir);
        var previous = previousDir is not null ? Path.GetFullPath(previousDir) : null;

        var toolchainSnapshot = File.ReadAllText(Path.Combine(repoRoot, "business/architecture/toolchain.lock")).Trim();
        var sdkConfig = File.ReadAllText(Path.Combine(repoRoot, "global.json"));
        var sdkVersion = JsonNode.Parse(sdkConfig)!["sdk"]!["version"]!.GetValue<string>();
        if (toolchainSnapshot.Split(';')[0] != $"dotnet-sdk:{sdkVersion}")
            throw new InvalidOperationException("global.json SDK does not match the generation toolchain");

        GenerationArtifacts.ValidateTarget(target);
        if (previousDir is not null) GenerationPathPolicy.RequireNewTreeOutsidePrevious(targetDir, previousDir);

        var profileSnapshot = File.ReadAllText(Path.GetFullPath(profilePath));
        var rawManifest = JsonNode.Parse(File.ReadAllText(manifest))!.AsObject();
        var projectId = rawManifest["project"]!.GetValue<string>();
        if (!ProjectIdRegex().IsMatch(projectId) || Path.GetFileNameWithoutExtension(manifest) != projectId)
            throw new InvalidOperationException("Manifest filename must equal a supported project identifier");

        var modelGenProj = Path.Combine(repoRoot, "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj");
        var runner = new BoundedProcessRunner();
        var buildGen = runner.Run("dotnet", ["build", modelGenProj, "--configuration", "Release", "--disable-build-servers"], repoRoot, repoRoot);
        if (buildGen.ExitCode != 0)
            throw new InvalidOperationException("BusinessForge.ModelGen build failed: " + buildGen.Stderr);

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var tempDir = Directory.CreateTempSubdirectory("bf-stage-").FullName;
        try
        {
            var inputs = Path.Combine(tempDir, "input");
            var stage = Path.Combine(tempDir, "app");
            var cs = Path.Combine(tempDir, "cs");
            var ts = Path.Combine(tempDir, "ts");
            var fixtures = Path.Combine(tempDir, "fixtures");
            foreach (var d in new[] { inputs, stage, cs, ts, fixtures }) Directory.CreateDirectory(d);
            File.Copy(manifest, Path.Combine(inputs, Path.GetFileName(manifest)), overwrite: true);
            StageSeedFixture(repoRoot, manifest, fixtures, seedFixturePath);

            GenerationArtifacts.Write(stage, "architecture-profile.json", profileSnapshot);

            string RunModelGen(params string[] opts)
            {
                var args = new List<string>
                {
                    "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--",
                    "--schema", Path.Combine(repoRoot, "business/schema/project-manifest-v1.schema.json"),
                    "--input", inputs
                };
                args.AddRange(opts);
                var res = runner.Run("dotnet", args, repoRoot, repoRoot);
                if (res.ExitCode != 0) throw new InvalidOperationException("ModelGen failed: " + res.Stdout + res.Stderr);
                return res.Stdout;
            }

            var preview = JsonNode.Parse(RunModelGen("--validate-only", "true", "--plan-preview", Path.Combine(stage, "architecture-profile.json")))![0]!.AsObject();
            var plan = preview["plan"]!.AsObject();
            var executionOrder = ExecutionGraph.ValidateGenerationPlan(plan);
            var ir = JsonNode.Parse(RunModelGen("--validate-only", "true", "--ir-preview", "true"))![0]!["ir"]!.AsObject();

            var efArgs = (ir["workflows"] as JsonArray)?.Count > 0 ? new[] { "--validate-only", "true", "--ef-preview", "true", "--workflow-store", "true" } : new[] { "--validate-only", "true", "--ef-preview", "true" };
            var efPreview = JsonNode.Parse(RunModelGen(efArgs))![0]!.AsObject();
            var ef = AssignLeadStoreEmitter.AppendAssignLeadStore(WorkflowPostgresStoreEmitter.AppendWorkflowStores(efPreview, repoRoot), ir, efPreview, repoRoot);
            var inspection = JsonNode.Parse(RunModelGen("--validate-only", "true", "--inspection-preview", "true"))![0]!.AsObject();
            var seedPreviews = JsonNode.Parse(RunModelGen("--validate-only", "true", "--seed-preview", fixtures))!.AsArray();
            if (seedPreviews.Count != 1 || seedPreviews[0]!["projectId"]!.GetValue<string>() != projectId)
                throw new InvalidOperationException("Seed fixture preview project mismatch");
            var seedPreview = seedPreviews[0]!.AsObject();
            var seedJson = seedPreview.ToJsonString(IndentedJson) + "\n";

            ScaffoldSupport.ValidateGraph(plan["projects"]!.AsArray(), plan["projectReferences"]!.AsArray());
            if (plan["projectId"]!.GetValue<string>() != projectId || ir["projectId"]!.GetValue<string>() != projectId)
                throw new InvalidOperationException("Plan project mismatch");

            GenerationArtifacts.Write(stage, "generation-plan.json", preview.ToJsonString(IndentedJson) + "\n");
            GenerationArtifacts.Write(stage, "toolchain.lock", toolchainSnapshot);
            GenerationArtifacts.Write(stage, "reports/execution-graph.json", new JsonObject { ["stepOrder"] = new JsonArray(executionOrder.Select(s => JsonValue.Create(s)).ToArray()), ["steps"] = plan["steps"]!.DeepClone() }.ToJsonString(IndentedJson) + "\n");
            GenerationArtifacts.Write(stage, "global.json", sdkConfig);

            var projects = new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> carriedCustom = [];

            var adapters = new StarterAdapterRegistry.StarterAdapters(
                Scaffold: ctx =>
                {
                    GenerationArtifacts.CreateSolutionFile(stage);
                    var sln = Path.Combine(stage, "App.slnx");
                    foreach (var pNode in (plan["projects"] as JsonArray ?? []).OfType<JsonObject>())
                    {
                        var kind = pNode["projectKind"]!.GetValue<string>();
                        if (kind is not ("Library" or "Web")) continue;
                        var projDir = GenerationArtifacts.SafePath(stage, pNode["relativeRoot"]!.GetValue<string>());
                        var tmpl = kind == "Web" ? "web" : "classlib";
                        var ns = pNode["namespaceRoot"]!.GetValue<string>();
                        var args = new List<string> { "new", tmpl, "--name", ns, "--framework", "net10.0", "--no-restore", "--output", projDir };
                        if (tmpl == "web") args.Add("--exclude-launch-settings");
                        runner.Run("dotnet", args, stage, stage);
                        var csproj = Path.Combine(projDir, ns + ".csproj");
                        projects[pNode["projectId"]!.GetValue<string>()] = csproj;
                        runner.Run("dotnet", ["sln", sln, "add", csproj], stage, stage);
                        var starter = Path.Combine(projDir, "Class1.cs");
                        if (File.Exists(starter)) File.Delete(starter);
                    }
                    foreach (var rNode in (plan["projectReferences"] as JsonArray ?? []).OfType<JsonObject>())
                        runner.Run("dotnet", ["add", projects[rNode["fromProject"]!.GetValue<string>()], "reference", projects[rNode["toProject"]!.GetValue<string>()]], stage, stage);
                    return new Dictionary<string, object?> { ["solution"] = "App.slnx", ["projects"] = projects.Keys.OrderBy(k => k).ToList() };
                },
                Models: ctx =>
                {
                    RunModelGen("--csharp", cs, "--typescript", ts);
                    var prefix = RuntimeTypes.Pascal(projectId);
                    foreach (var o in (plan["outputs"] as JsonArray ?? []).OfType<JsonObject>())
                    {
                        if (o["generatorId"]?.GetValue<string>() != "models") continue;
                        var src = o["contentKind"]?.GetValue<string>() == "CSharp"
                            ? Path.Combine(cs, prefix + ".g.cs")
                            : Path.Combine(ts, projectId + ".generated.ts");
                        GenerationArtifacts.Write(stage, o["relativePath"]!.GetValue<string>(), File.ReadAllText(src));
                    }
                    return new Dictionary<string, object?> { ["projectId"] = projectId };
                },
                Database: ctx =>
                {
                    var prefix = RuntimeTypes.Pascal(projectId);
                    var dbCtx = GenerationArtifacts.PlannedOutput(plan, "database", prefix + "DbContext.g.cs");
                    var seedApplier = GenerationArtifacts.PlannedOutput(plan, "database", "SeedFixtureApplier.g.cs");
                    var seedRes = GenerationArtifacts.PlannedOutput(plan, "database", "SeedFixtures/seed-fixtures.json");
                    var seedRep = GenerationArtifacts.PlannedOutput(plan, "database", "reports/seed-fixtures.json");
                    var refRep = GenerationArtifacts.PlannedOutput(plan, "database", "reports/reference-seeds.json");

                    var infraRoot = Path.GetDirectoryName(projects["Infrastructure"])!;
                    var providerVer = toolchainSnapshot.Split(';').Select(s => s.Split(':', 2)).First(p => p[0] == "npgsql-ef")[1];
                    GenerationArtifacts.AddPackage(projects["Infrastructure"], "Npgsql.EntityFrameworkCore.PostgreSQL", providerVer);
                    GenerationArtifacts.Write(stage, seedApplier, File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/backend/SeedFixtureApplier.g.cs")));
                    GenerationArtifacts.Write(stage, seedRes, seedJson);
                    var resInclude = Path.GetRelativePath(infraRoot, GenerationArtifacts.SafePath(stage, seedRes)).Replace('\\', '/');
                    var infraNs = (plan["projects"] as JsonArray ?? []).OfType<JsonObject>().First(p => p["projectId"]!.GetValue<string>() == "Infrastructure")["namespaceRoot"]!.GetValue<string>();
                    GenerationArtifacts.AddEmbeddedResource(projects["Infrastructure"], resInclude, infraNs + "." + resInclude.Replace('/', '.'));
                    GenerationArtifacts.Write(stage, seedRep, seedJson);
                    GenerationArtifacts.Write(stage, refRep, ScaffoldSupport.ReferenceSeeds(ir).ToJsonString(IndentedJson) + "\n");
                    GenerationArtifacts.Write(stage, dbCtx, ef);
                    return new Dictionary<string, object?> { ["projectId"] = projectId };
                },
                Backend: ctx =>
                {
                    var (actions, actionSkipped) = RuntimeGeneration.CompileActions(ir);
                    using var irDoc = JsonDocument.Parse(ir.ToJsonString());
                    var validation = BusinessValidationEmitter.EmitFromIr(irDoc.RootElement);
                    var workflows = StatelessWorkflowEmitter.EmitWorkflowCode(ir, repoRoot);

                    if (actions.Count > 0)
                        GenerationArtifacts.Write(stage, "src/App.Application/Features/Actions/BusinessActionContracts.g.cs", RuntimeGeneration.EmitActionContracts(actions, repoRoot));
                    if (validation.RequiresFluentValidation)
                        GenerationArtifacts.AddPackage(projects["Application"], "FluentValidation", "12.1.1");
                    if (!string.IsNullOrEmpty(validation.Source))
                        GenerationArtifacts.Write(stage, "src/App.Application/Validation/BusinessValidation.g.cs", validation.Source);
                    if (workflows.Sources.Count > 0)
                        GenerationArtifacts.AddPackage(projects["Domain"], "Stateless", StatelessWorkflowEmitter.StatelessVersion);
                    for (var i = 0; i < workflows.Workflows.Count; i++)
                        GenerationArtifacts.Write(stage, $"src/App.Domain/Workflows/{workflows.Workflows[i]["className"]!.GetValue<string>()}.g.cs", workflows.Sources[i]);

                    var wfStores = (efPreview["workflowStores"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
                    var leadCrud = CrmLeadCrudBinding.Bind(ir, wfStores);
                    if (leadCrud is not null)
                        GenerationArtifacts.Write(stage, "src/App.Web/CrmLeadCrudEndpoints.g.cs", CrmLeadCrudBinding.Emit(leadCrud, repoRoot));

                    var stdIr = leadCrud is not null
                        ? new JsonObject(ir.Select(kv => kv.Key == "features"
                            ? new KeyValuePair<string, JsonNode?>("features", new JsonArray((ir["features"] as JsonArray ?? []).Where(f => !CrmLeadCrudBinding.Specs.ContainsKey(f!["id"]!.GetValue<string>())).Select(f => f!.DeepClone()).ToArray()))
                            : new KeyValuePair<string, JsonNode?>(kv.Key, kv.Value?.DeepClone())))
                        : ir;

                    var (queries, skipped) = RuntimeHttp.CompileQueries(stdIr);
                    var (details, detailSkipped) = RuntimeHttp.CompileDetails(stdIr, queries);
                    var creates = ValidatedCreateEmitter.CompileCreates(stdIr, queries, details);
                    var updates = ValidatedUpdateDeleteEmitter.CompileUpdates(stdIr, queries, details, creates);
                    var deletes = ValidatedUpdateDeleteEmitter.CompileDeletes(stdIr, queries, details, creates, updates);

                    GenerationArtifacts.Write(stage, "src/App.Web/BusinessQueryEndpoints.g.cs",
                        RuntimeHttp.EmitQueryEndpoints(ir, queries, details, creates, updates, deletes, false, leadCrud is not null));
                    var actionRoutes = ActionHttpBindings.EmitActionWeb(stage, projects["Web"], ir, actions, httpActionIds,
                        queries.Concat(details).Concat(creates).Concat(updates).Concat(deletes).ToList(),
                        leadCrud is not null ? CrmLeadCrudBinding.Specs.Values.ToList() : [], queries.Count > 0, repoRoot, ef);

                    var validationNode = new JsonObject
                    {
                        ["implementedRuleIds"] = new JsonArray(validation.ImplementedRuleIds.Select(r => JsonValue.Create(r)).ToArray()),
                        ["unresolvedRuleIds"] = new JsonArray(validation.UnresolvedRuleIds.Select(r => JsonValue.Create(r)).ToArray()),
                        ["databaseConstraintRuleIds"] = new JsonArray(validation.DatabaseConstraintRuleIds.Select(r => JsonValue.Create(r)).ToArray())
                    };
                    if (validation.StoredActionValidators.Count > 0)
                    {
                        validationNode["storedActionValidators"] = JsonNode.Parse(
                            JsonSerializer.Serialize(validation.StoredActionValidators))!.AsArray();
                    }
                    var caps = new JsonObject
                    {
                        ["queries"] = new JsonArray(queries.Select(q => q.DeepClone()).ToArray()),
                        ["details"] = new JsonArray(details.Select(d => d.DeepClone()).ToArray()),
                        ["unsupported"] = new JsonArray(skipped.Concat(detailSkipped).Select(s => s.DeepClone()).ToArray()),
                        ["customActions"] = new JsonArray(actions.Select(a => a.DeepClone()).ToArray()),
                        ["unsupportedActions"] = new JsonArray(actionSkipped.Select(s => s.DeepClone()).ToArray()),
                        ["validation"] = validationNode,
                        ["workflows"] = new JsonArray(workflows.Workflows.Select(w => w.DeepClone()).ToArray()),
                        ["unsupportedWorkflows"] = new JsonArray(workflows.Unsupported.Select(u => u.DeepClone()).ToArray()),
                        ["scope"] = "dedicated-workspace-database",
                        ["mutationsEnabled"] = creates.Count > 0 || leadCrud is not null || actionRoutes.Count > 0,
                        ["releaseReady"] = actions.Count == 0 && validation.UnresolvedRuleIds.Count == 0 && workflows.Unsupported.Count == 0
                    };
                    GenerationArtifacts.Write(stage, "reports/runtime-capabilities.json", caps.ToJsonString(IndentedJson) + "\n");
                    ctx.Plan["_queries"] = new JsonArray(queries.Select(q => q.DeepClone()).ToArray());
                    ctx.Plan["_details"] = new JsonArray(details.Select(d => d.DeepClone()).ToArray());
                    ctx.Plan["_creates"] = new JsonArray(creates.Select(c => c.DeepClone()).ToArray());
                    ctx.Plan["_updates"] = new JsonArray(updates.Select(u => u.DeepClone()).ToArray());
                    ctx.Plan["_deletes"] = new JsonArray(deletes.Select(d => d.DeepClone()).ToArray());
                    ctx.Plan["_leadCrud"] = leadCrud is not null;
                    ctx.Plan["_actionRoutes"] = new JsonArray(actionRoutes.Select(r => r.DeepClone()).ToArray());
                    return new Dictionary<string, object?> { ["projectId"] = projectId };
                },
                Frontend: ctx =>
                {
                    var feRoot = (plan["projects"] as JsonArray ?? []).OfType<JsonObject>().First(p => p["projectId"]!.GetValue<string>() == "Frontend")["relativeRoot"]!.GetValue<string>();
                    FrontendGeneration.EmitFrontend(stage, ir, feRoot, repoRoot,
                        (ctx.Plan["_queries"] as JsonArray ?? []).OfType<JsonObject>().ToList(),
                        (ctx.Plan["_details"] as JsonArray ?? []).OfType<JsonObject>().ToList(),
                        (ctx.Plan["_creates"] as JsonArray ?? []).OfType<JsonObject>().ToList(),
                        (ctx.Plan["_updates"] as JsonArray ?? []).OfType<JsonObject>().ToList(),
                        (ctx.Plan["_deletes"] as JsonArray ?? []).OfType<JsonObject>().ToList(),
                        ctx.Plan["_leadCrud"]?.GetValue<bool>() == true ? File.ReadAllText(manifest) : null,
                        (ctx.Plan["_actionRoutes"] as JsonArray ?? []).OfType<JsonObject>().ToList());
                    return new Dictionary<string, object?> { ["frontendRoot"] = feRoot };
                },
                Inspection: ctx =>
                {
                    GenerationArtifacts.Write(stage, "reports/business-inspection.json", inspection.ToJsonString(IndentedJson) + "\n");
                    return new Dictionary<string, object?> { ["projectId"] = projectId };
                },
                Verify: ctx =>
                {
                    if (previous is not null) carriedCustom = GenerationArtifacts.CarryCustomSource(previous, stage, projectId);
                    var feRoot = (plan["projects"] as JsonArray ?? []).OfType<JsonObject>().First(p => p["projectId"]!.GetValue<string>() == "Frontend")["relativeRoot"]!.GetValue<string>();
                    FrontendGeneration.WriteFrontendExtensionBindings(stage, feRoot, verify);
                    var arch = GenerationArtifacts.CheckLayout(stage, projects, plan["projectReferences"]!.AsArray());
                    var digest = preview["digest"]!.GetValue<string>();
                    arch["planDigest"] = digest;
                    arch["profileId"] = plan["profileId"]!.GetValue<string>();
                    arch["profileVersion"] = plan["profileVersion"]!.GetValue<string>();
                    arch["toolchainDigest"] = plan["toolchainDigest"]!.GetValue<string>();
                    if (arch["status"]!.GetValue<string>() != "Passed")
                        throw new InvalidOperationException("Architecture conformance failed");
                    StarterReleaseConformance.ValidateCSharpArchitecture(repoRoot, modelGenProj, stage, digest);

                    arch["status"] = verify ? "Passed" : "NotRun";
                    arch["structuralStatus"] = "Passed";
                    arch["semanticAnalysis"] = new JsonObject { ["status"] = "NotRun" };

                    GenerationArtifacts.Write(stage, "README.md", $"# Generated starter: {projectId}\n");
                    if (verify)
                    {
                        arch["semanticAnalysis"] = StarterReleaseConformance.BuildWithConformance(
                            runner, ["dotnet", "build", "App.slnx", "--configuration", "Release", "--disable-build-servers"], stage, tempDir, projects, repoRoot);
                        var fePath = GenerationArtifacts.SafePath(stage, feRoot);
                        var pnpmVersion = toolchainSnapshot.Split(';').Single(input => input.StartsWith("pnpm:", StringComparison.Ordinal))[5..];
                        var manager = JsonNode.Parse(File.ReadAllText(Path.Combine(fePath, "package.json")))!["packageManager"]?.GetValue<string>();
                        var resolved = runner.Run("pnpm", ["--version"], fePath, stage);
                        RequireFrontendSuccess(resolved, "pnpm --version");
                        if (manager != "pnpm@" + pnpmVersion || resolved.Stdout.Trim() != pnpmVersion)
                            throw new InvalidOperationException($"Generated frontend requires pnpm {pnpmVersion}.");
                        RequireFrontendSuccess(runner.Run("pnpm", ["install", "--frozen-lockfile", "--ignore-scripts"], fePath, stage), "pnpm install --frozen-lockfile");
                        RequireFrontendSuccess(runner.Run("pnpm", ["run", "build"], fePath, stage), "pnpm run build");
                        GenerationArtifacts.Write(stage, "reports/release-build.json",
                            new JsonObject { ["configuration"] = "Release", ["backend"] = "passed", ["frontend"] = "passed", ["scope"] = "starter" }.ToJsonString(IndentedJson) + "\n");
                        Directory.Delete(Path.Combine(fePath, "node_modules"), true);
                        Directory.Delete(Path.Combine(fePath, "dist"), true);
                    }

                    var testReport = ScaffoldSupport.RunGeneratedDomainTests(runner, repoRoot, manifest, stage, tempDir, ir, verify, digest);
                    if (verify)
                    {
                        foreach (var p in projects.Values)
                        {
                            var pDir = Path.GetDirectoryName(p)!;
                            foreach (var d in new[] { "bin", "obj" })
                            {
                                var cp = Path.Combine(pDir, d);
                                if (Directory.Exists(cp)) Directory.Delete(cp, true);
                            }
                        }
                    }

                    GenerationArtifacts.Write(stage, "reports/architecture-report.json", arch.ToJsonString(IndentedJson) + "\n");
                    GenerationArtifacts.Write(stage, "reports/test-report.json", testReport.ToJsonString(IndentedJson) + "\n");
                    GenerationArtifacts.Write(stage, "reports/generation-result.json", new JsonObject
                    {
                        ["status"] = verify ? "StarterVerified" : "GeneratedUnverified",
                        ["releaseBuild"] = verify ? "Passed" : "NotRun",
                        ["architectureConformance"] = verify ? arch["status"]!.GetValue<string>() : "NotRun",
                        ["tests"] = testReport["status"]!.GetValue<string>(),
                        ["productionReady"] = false,
                        ["projectId"] = projectId,
                        ["planDigest"] = digest,
                        ["profileId"] = plan["profileId"]!.GetValue<string>(),
                        ["profileVersion"] = plan["profileVersion"]!.GetValue<string>(),
                        ["toolchainDigest"] = plan["toolchainDigest"]!.GetValue<string>()
                    }.ToJsonString(IndentedJson) + "\n");
                    GenerationArtifacts.Write(stage, ".gitignore", "bin/\nobj/\nnode_modules/\ndist/\n.env\n");
                    GenerationArtifacts.Write(stage, GenerationArtifacts.InventoryPath, GenerationArtifacts.Inventory(stage).ToJsonString(IndentedJson) + "\n");
                    return new Dictionary<string, object?> { ["architecture"] = arch["status"]!.GetValue<string>(), ["releaseBuild"] = verify };
                });

            StarterAdapterRegistry.ExecuteStarterPlan(plan, stage, JsonNode.Parse(profileSnapshot)!.AsObject(), toolchainSnapshot, adapters);
            StarterAdapterRegistry.VerifyStarterOwnership(plan, stage, carriedCustom);
            // Publish only after both ownership and the generated file digests agree.
            var inventory = JsonNode.Parse(File.ReadAllText(Path.Combine(stage, GenerationArtifacts.InventoryPath)))!.AsObject();
            var drift = GenerationArtifacts.VerifyInventory(stage, inventory);
            if (drift.Count > 0)
                throw new InvalidOperationException("Starter inventory drift: " + string.Join(", ", drift));
            Directory.Move(stage, target);
            return target;
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void RequireFrontendSuccess(BoundedProcessResult result, string command)
    {
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"Frontend {command} failed ({result.ExitCode}): {result.Stderr}\n{result.Stdout}");
    }

    private static void StageSeedFixture(string repoRoot, string manifestPath, string dir, string? seedFixturePath)
    {
        var bundled = Path.Combine(repoRoot, "business/fixtures", Path.GetFileName(manifestPath));
        var src = seedFixturePath ?? (File.Exists(bundled) ? bundled : null);
        var dest = Path.Combine(dir, Path.GetFileName(manifestPath));
        if (src is not null) File.Copy(src, dest, overwrite: true);
        else File.WriteAllText(dest, JsonSerializer.Serialize(new { schemaVersion = "1.0", project = Path.GetFileNameWithoutExtension(manifestPath), fixtures = Array.Empty<object>() }));
    }
}
