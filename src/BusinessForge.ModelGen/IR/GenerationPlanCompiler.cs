using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusinessForge.ModelGen.IR;

internal sealed record ArchitectureProfile(
    string SchemaVersion, string Id, string Version, string DeploymentTopology,
    string ApplicationArchitecture, string DomainModel, string CodeOrganization,
    string ApiPresentation, string FrontendPresentation, string PersistenceProvider,
    IReadOnlyList<string> IntegrationStyles, IReadOnlyList<string> EnabledCapabilities);

internal sealed record ProjectPlan(string ProjectId, string RelativeRoot, string NamespaceRoot, string ProjectKind,
    string? TemplateId, string? TemplateVersion);
internal sealed record ProjectReferencePlan(string FromProject, string ToProject, string ReferenceKind);
internal sealed record PlannedOutput(string RelativePath, string Owner, string GeneratorId, string ContentKind,
    bool Required, string StableBusinessId);
internal sealed record PlanInputRef(string Kind, string Reference, bool Required = true);
internal sealed record GeneratorStep(string Id, string AdapterId, string AdapterVersion,
    IReadOnlyList<string> DependsOn, IReadOnlyList<string> OutputRefs, string DeterministicKey, bool Implemented,
    IReadOnlyList<PlanInputRef> InputRefs);
internal sealed record PlanCompilerTarget(string TargetId, string CommandId, string WorkingDirectory,
    string Configuration, IReadOnlyList<string> DependsOn, string EnabledWhen);
internal sealed record PlanDiagnostic(string Code, string Severity, string Message, string Remediation);
internal sealed record GenerationPlan(string PlanVersion, string ProjectId, string ManifestDigest,
    string ProfileId, string ProfileVersion, string ProfileDigest, string ToolchainDigest,
    IReadOnlyList<ProjectPlan> Projects, IReadOnlyList<ProjectReferencePlan> ProjectReferences,
    IReadOnlyList<GeneratorStep> Steps, IReadOnlyList<PlannedOutput> Outputs,
    IReadOnlyList<PlanCompilerTarget> CompilerTargets, IReadOnlyList<PlanDiagnostic> Diagnostics);
internal sealed record GenerationPlanPreview(GenerationPlan Plan, string CanonicalJson, string Digest);

internal sealed class PlanValidationException(PlanDiagnostic diagnostic)
    : InvalidOperationException(JsonSerializer.Serialize(diagnostic, ArchitectureProfileCatalog.JsonOptions))
{
    internal PlanDiagnostic Diagnostic { get; } = diagnostic;
}

internal static class ArchitectureProfileCatalog
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    internal static ArchitectureProfile Resolve(string json)
    {
        ArchitectureProfile profile;
        try
        {
            profile = JsonSerializer.Deserialize<ArchitectureProfile>(json, JsonOptions)
                ?? throw UnsupportedProfile();
        }
        catch (JsonException)
        {
            throw UnsupportedProfile();
        }
        var validProfileId = profile.Id is "modular-monolith-clean-ddd-vslice" or "vertical-slice-minimal-api";
        if (profile.SchemaVersion != "1.0" ||
            !validProfileId || profile.Version != "1.0.0" ||
            profile.DeploymentTopology != "ModularMonolith" ||
            profile.ApplicationArchitecture != "CleanArchitecture" ||
            profile.DomainModel != "DDDTactical" || profile.CodeOrganization != "VerticalSlice" ||
            profile.ApiPresentation != "MinimalApi" || profile.FrontendPresentation != "ReactSPA" ||
            profile.PersistenceProvider != "EFCorePostgreSQL" ||
            profile.IntegrationStyles is null || !profile.IntegrationStyles.SequenceEqual(new[] { "REST" }) ||
            profile.EnabledCapabilities is null || !profile.EnabledCapabilities.OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(new[] { "backend", "database", "frontend", "models", "tests" }))
            throw UnsupportedProfile();
        return profile with
        {
            IntegrationStyles = profile.IntegrationStyles.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            EnabledCapabilities = profile.EnabledCapabilities.OrderBy(x => x, StringComparer.Ordinal).ToArray()
        };
    }

    private static PlanValidationException UnsupportedProfile() => new(new(
        "PLAN_UNSUPPORTED_PROFILE", "Error",
        "Unsupported architecture profile: only modular-monolith-clean-ddd-vslice@1.0.0 is planned",
        "Use the pinned profile and its supported dimensions and capabilities."));
}

/// <summary>Deterministic generation DAG. Every listed step has a versioned executable adapter.</summary>
internal static class GenerationPlanCompiler
{
    private static readonly string ToolchainSnapshot = ReadToolchainSnapshot();

    private static string ReadToolchainSnapshot()
    {
        using var stream = typeof(GenerationPlanCompiler).Assembly.GetManifestResourceStream("BusinessForge.Generation.Toolchain")
            ?? throw new InvalidOperationException("Pinned generation toolchain is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().TrimEnd('\r', '\n');
    }

    private static string Digest(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    internal static GenerationPlanPreview Compile(BusinessIrSnapshot snapshot, ArchitectureProfile profile)
    {
        var options = ArchitectureProfileCatalog.JsonOptions;
        var ir = snapshot.Ir;
        ValidateProjectId(ir.ProjectId);
        var profileDigest = Digest(JsonSerializer.Serialize(profile, options));
        // Repository-pinned inputs. Node 22 denotes the supported major, not an exact runtime patch.
        const string sdkPrefix = "dotnet-sdk:";
        var sdk = ToolchainSnapshot.Split(';').Single(input => input.StartsWith(sdkPrefix, StringComparison.Ordinal));
        var sdkVersion = sdk[sdkPrefix.Length..];
        var toolchainDigest = Digest(ToolchainSnapshot);
        var prefix = char.ToUpperInvariant(ir.ProjectId[0]) + ir.ProjectId[1..];
        var projects = new[]
        {
            new ProjectPlan("Domain", "src/App.Domain", "App.Domain", "Library", "classlib", sdkVersion),
            new ProjectPlan("Application", "src/App.Application", "App.Application", "Library", "classlib", sdkVersion),
            new ProjectPlan("Infrastructure", "src/App.Infrastructure", "App.Infrastructure", "Library", "classlib", sdkVersion),
            new ProjectPlan("Web", "src/App.Web", "App.Web", "Web", "web", sdkVersion),
            new ProjectPlan("Frontend", "frontend", "frontend", "ReactSPA", "react", "1.0.0"),
            new ProjectPlan("Tests", "tests", "App.Tests", "Tests", null, null)
        };
        var refs = new[]
        {
            new ProjectReferencePlan("Application", "Domain", "ProjectReference"),
            new ProjectReferencePlan("Infrastructure", "Application", "ProjectReference"),
            new ProjectReferencePlan("Infrastructure", "Domain", "ProjectReference"),
            new ProjectReferencePlan("Web", "Application", "ProjectReference"),
            new ProjectReferencePlan("Web", "Infrastructure", "ProjectReference")
        };
        PlannedOutput Output(string path, string owner, string generator, string kind, bool required) =>
            new(path, owner, generator, kind, required, ir.ProjectId);
        var outputs = new[]
        {
            Output("App.slnx", "Generated", "scaffold", "Xml", true),
            Output("src/App.Domain/App.Domain.csproj", "Generated", "scaffold", "Xml", true),
            Output("src/App.Application/App.Application.csproj", "Generated", "scaffold", "Xml", true),
            Output("src/App.Infrastructure/App.Infrastructure.csproj", "Generated", "scaffold", "Xml", true),
            Output("src/App.Web/App.Web.csproj", "Generated", "scaffold", "Xml", true),

            Output($"src/App.Domain/Generated/{prefix}.g.cs", "Generated", "models", "CSharp", true),
            Output($"frontend/src/generated/{ir.ProjectId}.generated.ts", "Generated", "models", "TypeScript", true),

            Output($"src/App.Infrastructure/Persistence/{prefix}DbContext.g.cs", "Generated", "database", "CSharp", true),
            Output("reports/reference-seeds.json", "Generated", "database", "Json", true),
            Output("reports/seed-fixtures.json", "Generated", "database", "Json", true),
            Output("src/App.Infrastructure/SeedFixtureApplier.g.cs", "Generated", "database", "CSharp", true),
            Output("src/App.Infrastructure/SeedFixtures/seed-fixtures.json", "Generated", "database", "Json", true),

            Output("src/App.Web/BusinessQueryEndpoints.g.cs", "Generated", "backend", "CSharp", true),
            Output("src/App.Web/Program.cs", "Generated", "backend", "CSharp", true),
            Output("reports/runtime-capabilities.json", "Generated", "backend", "Json", true),
            Output("src/App.Application/Features/Actions/BusinessActionContracts.g.cs", "Generated", "backend", "CSharp", false),
            Output("src/App.Web/BusinessActionHandlerRegistration.g.cs", "Generated", "backend", "CSharp", false),
            Output("src/App.Application/Validation/BusinessValidation.g.cs", "Generated", "backend", "CSharp", false),

            Output("frontend/package.json", "Generated", "frontend", "Json", true),
            Output("frontend/pnpm-lock.yaml", "Generated", "frontend", "Text", true),
            Output("frontend/tsconfig.json", "Generated", "frontend", "Json", true),
            Output("frontend/vite.config.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/index.html", "Generated", "frontend", "Html", true),
            Output("frontend/src/generated/resources.json", "Generated", "frontend", "Json", true),
            Output("frontend/src/generated/resources.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/generated/uiDesign.json", "Generated", "frontend", "Json", true),
            Output("frontend/src/generated/uiDesign.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/generated/uiTheme.css", "Generated", "frontend", "Css", true),
            Output("frontend/src/generated/queries.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/generated/details.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/extensionRegistry.tsx", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/extension-contracts.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/generated/extension-slots.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/generated/extension-bindings.ts", "Generated", "verify", "TypeScript", true),
            Output("frontend/src/generated/api-client.ts", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/main.tsx", "Generated", "frontend", "TypeScript", true),
            Output("frontend/src/StorefrontShell.tsx", "Generated", "frontend", "TypeScript", false),
            Output("reports/openapi.json", "Generated", "frontend", "Json", true),

            Output("reports/business-inspection.json", "Generated", "inspection", "Json", true),

            Output("reports/architecture-report.json", "Generated", "verify", "Json", true),
            Output("reports/source-inventory.json", "Generated", "verify", "Json", true),
            Output("README.md", "Generated", "verify", "Markdown", true),
            Output(".gitignore", "Generated", "verify", "Text", true),
            Output("reports/release-build.json", "Generated", "verify", "Json", false),
            Output("reports/test-report.json", "Generated", "verify", "Json", true),
            Output("reports/generation-result.json", "Generated", "verify", "Json", true),

            Output("generation-plan.json", "Generated", "bootstrap", "Json", true),
            Output("reports/execution-graph.json", "Generated", "bootstrap", "Json", true),
            Output("global.json", "Generated", "bootstrap", "Json", true),
            Output("architecture-profile.json", "Generated", "bootstrap", "Json", true),
            Output("toolchain.lock", "Generated", "bootstrap", "Text", true)
        };
        // Optional scaffold and feature outputs are declared before any adapter runs.
        outputs = outputs.Concat(new[]
        {
            Output("src/App.Web/appsettings.json", "Generated", "scaffold", "Json", false),
            Output("src/App.Web/appsettings.Development.json", "Generated", "scaffold", "Json", false),
            Output("src/App.Web/CrmLeadCrudEndpoints.g.cs", "Generated", "backend", "CSharp", false),
            Output("src/App.Application/Projections/NormalizedReadProjection.g.cs", "Generated", "backend", "CSharp", false),
            Output("frontend/src/generated/creates.ts", "Generated", "frontend", "TypeScript", false),
            Output("frontend/src/CreateForm.tsx", "Generated", "frontend", "TypeScript", false),
            Output("frontend/src/EditForm.tsx", "Generated", "frontend", "TypeScript", false),
        }).Concat(projects.Where(project => project.ProjectKind is "Library" or "Web")
            .Select(project => Output(project.RelativeRoot + "/packages.lock.json", "Generated", "verify", "Json", false)))
          .Concat(ir.Workflows.Select(workflow => Output(
              $"src/App.Domain/Workflows/{char.ToUpperInvariant(workflow.Name[0])}{workflow.Name[1..]}.g.cs",
              "Generated", "backend", "CSharp", false))).ToArray();
        if (ir.BusinessFlows is { Count: > 0 })
            outputs = outputs.Concat(StandaloneAsyncFlowEmitter.OutputFiles.Select(file =>
                Output(file.Path, "Generated", "backend", file.Kind, true))).ToArray();
        var manifest = new PlanInputRef("CanonicalIr", "manifestDigest");
        var architecture = new PlanInputRef("ArchitectureProfile", "profileDigest");
        var tooling = new PlanInputRef("Toolchain", "toolchainDigest");
        PlanInputRef Artifact(string relativePath) => new("Artifact", relativePath);
        GeneratorStep Step(string id, string adapter, string version, string[] depends, params PlanInputRef[] inputs) =>
            new(id, adapter, version, depends,
                outputs.Where(o => o.GeneratorId == id && o.Required).Select(o => o.RelativePath).ToArray(),
                Digest($"{snapshot.Digest}:{profileDigest}:{toolchainDigest}:{id}:{adapter}:{version}"), true, inputs);
        var steps = new[]
        {
            Step("scaffold", "dotnet-sdk-template", sdkVersion, [], architecture, tooling),
            Step("models", "modelgen", "1.0.0", ["scaffold"], manifest, tooling, Artifact("App.slnx")),
            Step("database", "ef-model-emitter", "1.0.0", ["models"], manifest,
                new PlanInputRef("SeedFixture", ir.ProjectId, false), Artifact($"src/App.Domain/Generated/{prefix}.g.cs")),
            Step("backend", "minimal-api", "1.0.0", ["database"], manifest,
                Artifact($"src/App.Infrastructure/Persistence/{prefix}DbContext.g.cs")),
            Step("frontend", "react", "1.0.0", ["backend"], manifest,
                Artifact("reports/runtime-capabilities.json")),
            Step("inspection", "business-inspection-emitter", "1.0.0", ["models"], manifest),
            Step("verify", "release-verifier", "1.0.0", ["frontend", "inspection"], tooling,
                Artifact("App.slnx"), Artifact("frontend/pnpm-lock.yaml"), Artifact("reports/business-inspection.json"))
        };
        var targets = new[]
        {
            new PlanCompilerTarget("backendBuild", "dotnet.build-solution", ".", "Release", [], "Verify"),
            new PlanCompilerTarget("frontendRestore", "pnpm.install-frozen", "frontend", "Release", ["backendBuild"], "Verify"),
            new PlanCompilerTarget("frontendBuild", "pnpm.run-build", "frontend", "Release", ["frontendRestore"], "Verify")
        };
        var diagnostics = new[]
        {
            new PlanDiagnostic("PLAN_TESTS_NOT_EXECUTABLE", "Warning",
                "The tests project has no executable test adapter in the supported starter.",
                "Inspect the test report and do not interpret a Release build as a test pass.")
        };
        var plan = new GenerationPlan("1.0", ir.ProjectId, snapshot.Digest, profile.Id, profile.Version,
            profileDigest, toolchainDigest, projects, refs, steps, outputs, targets, diagnostics);
        Validate(plan);
        var json = JsonSerializer.Serialize(plan, options);
        return new GenerationPlanPreview(plan, json, Digest(json));
    }

    internal static void Validate(GenerationPlan plan)
    {
        const string fixGraph = "Correct the declared project and generator dependencies.";
        const string fixOutput = "Use an unambiguous, normalized relative path with exactly one owner.";
        ValidateProjectId(plan.ProjectId);
        foreach (var digest in new[] { plan.ManifestDigest, plan.ProfileDigest, plan.ToolchainDigest })
            if (digest.Length != 64 || digest.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
                throw Error("PLAN_INVALID_DIGEST", "Expected a lowercase SHA-256 input digest.", "Recompile the canonical plan inputs.");
        var projects = Index(plan.Projects, p => p.ProjectId, "PLAN_DUPLICATE_PROJECT");
        if (plan.Projects.Select(p => p.RelativeRoot).Distinct(StringComparer.OrdinalIgnoreCase).Count() != projects.Count)
            throw Error("PLAN_PROJECT_PATH", "Multiple projects claim the same root.", fixOutput);
        foreach (var project in plan.Projects)
            if (!IsSafeRelativePath(project.RelativeRoot) || project.NamespaceRoot.Split('.').Any(segment =>
                segment.Length == 0 || !(char.IsAsciiLetter(segment[0]) || segment[0] == '_') ||
                segment.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')))
                throw Error("PLAN_PROJECT_LAYOUT", $"Project {project.ProjectId} has an invalid root or namespace.", fixOutput);
        var edges = plan.ProjectReferences.ToLookup(r => r.FromProject, StringComparer.Ordinal);
        if (plan.ProjectReferences.Any(r => !projects.ContainsKey(r.FromProject) || !projects.ContainsKey(r.ToProject)) ||
            plan.ProjectReferences.Select(r => (r.FromProject, r.ToProject)).Distinct().Count() != plan.ProjectReferences.Count)
            throw Error("PLAN_PROJECT_REFERENCE", "Project reference is unresolved or duplicated.", fixGraph);
        ValidateDag(projects.Keys, from => edges[from].Select(r => r.ToProject), "PLAN_PROJECT_CYCLE");
        foreach (var edge in plan.ProjectReferences)
            if (edge.ReferenceKind != "ProjectReference" || (edge.FromProject, edge.ToProject) is not (
                ("Application", "Domain") or ("Infrastructure", "Domain") or ("Infrastructure", "Application") or
                ("Web", "Application") or ("Web", "Infrastructure")))
                throw Error("PLAN_REFERENCE_DIRECTION", $"Unsupported project reference: {edge.FromProject} → {edge.ToProject}.", fixGraph);

        var steps = Index(plan.Steps, s => s.Id, "PLAN_DUPLICATE_STEP");
        ValidateDag(steps.Keys, id => steps[id].DependsOn, "PLAN_STEP_CYCLE");
        var outputs = new Dictionary<string, PlannedOutput>(StringComparer.OrdinalIgnoreCase);
        foreach (var output in plan.Outputs)
            if (!IsSafeRelativePath(output.RelativePath) || !outputs.TryAdd(output.RelativePath, output) ||
                (output.GeneratorId != "bootstrap" && !steps.ContainsKey(output.GeneratorId)) ||
                output.Owner != "Generated" || output.StableBusinessId != plan.ProjectId)
                throw Error("PLAN_OUTPUT_OWNERSHIP", $"Invalid, duplicated or unowned output: {output.RelativePath}.", fixOutput);
        foreach (var step in plan.Steps)
        {
            if (step.InputRefs.Select(input => (input.Kind, input.Reference)).Distinct().Count() != step.InputRefs.Count)
                throw Error("PLAN_INPUT_REFERENCE", $"Step {step.Id} declares duplicate inputs.", fixGraph);
            var declared = plan.Outputs.Where(o => o.GeneratorId == step.Id && o.Required)
                .Select(o => o.RelativePath).ToHashSet(StringComparer.Ordinal);
            if (step.OutputRefs.Count != declared.Count || !declared.SetEquals(step.OutputRefs))
                throw Error("PLAN_STEP_OUTPUT", $"Step {step.Id} does not enumerate exactly its required outputs.", fixOutput);
            var ancestors = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>(step.DependsOn);
            while (pending.TryPop(out var dependency))
                if (ancestors.Add(dependency))
                    foreach (var parent in steps[dependency].DependsOn) pending.Push(parent);
            foreach (var input in step.InputRefs)
            {
                var valid = input.Kind switch
                {
                    "CanonicalIr" => input.Reference == "manifestDigest" && input.Required,
                    "ArchitectureProfile" => input.Reference == "profileDigest" && input.Required,
                    "Toolchain" => input.Reference == "toolchainDigest" && input.Required,
                    "SeedFixture" => input.Reference == plan.ProjectId && !input.Required,
                    "Artifact" => outputs.TryGetValue(input.Reference, out var owner) &&
                        owner.RelativePath == input.Reference && (!input.Required || owner.Required) &&
                        (owner.GeneratorId == "bootstrap" || ancestors.Contains(owner.GeneratorId)),
                    _ => false
                };
                if (!valid)
                    throw Error("PLAN_INPUT_REFERENCE", $"Step {step.Id} has an unresolved input: {input.Reference}.", fixGraph);
            }
        }

        var targets = Index(plan.CompilerTargets, t => t.TargetId, "PLAN_DUPLICATE_TARGET");
        ValidateDag(targets.Keys, id => targets[id].DependsOn, "PLAN_TARGET_CYCLE");
        foreach (var target in plan.CompilerTargets)
            if (target.Configuration != "Release" || target.EnabledWhen != "Verify" ||
                (target.CommandId, target.WorkingDirectory) is not (("dotnet.build-solution", ".") or
                    ("pnpm.install-frozen", "frontend") or ("pnpm.run-build", "frontend")))
                throw Error("PLAN_COMPILER_TARGET", $"Target {target.TargetId} is not a supported Release operation.",
                    "Select an allowlisted command ID and working directory.");
    }

    private static void ValidateProjectId(string slug)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(slug, "^[a-z][a-z0-9_]*$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            throw Error("PLAN_INVALID_PROJECT_ID", "Project ID is not a supported starter identifier.",
                "Use a lowercase slug starting with a letter and containing only letters, numbers or underscores.");
    }

    private static bool IsSafeRelativePath(string path) =>
        path.Length > 0 && !path.Contains('\\') && !path.Contains(':') &&
        !path.Any(char.IsControl) && path.Split('/').All(segment =>
            segment is not ("" or "." or "..") && segment.Trim() == segment);

    private static Dictionary<string, T> Index<T>(IEnumerable<T> entries, Func<T, string> key, string error)
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var entry in entries)
            if (string.IsNullOrWhiteSpace(key(entry)) || !result.TryAdd(key(entry), entry))
                throw Error(error, $"Missing or duplicate identity: {key(entry)}.", "Declare a unique stable ID.");
        return result;
    }

    private static void ValidateDag(IEnumerable<string> ids, Func<string, IEnumerable<string>> parents, string cycleError)
    {
        var index = ids.ToHashSet(StringComparer.Ordinal);
        var active = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string id)
        {
            if (active.Contains(id))
                throw Error(cycleError, $"Dependency cycle reaches {id}.", "Remove the cycle before generation.");
            if (!visited.Add(id)) return;
            active.Add(id);
            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            foreach (var parent in parents(id))
            {
                if (!index.Contains(parent) || !dependencies.Add(parent))
                    throw Error("PLAN_DAG_DEPENDENCY", $"Dependency of {id} is unresolved or duplicated: {parent}.",
                        "Declare each existing dependency exactly once.");
                Visit(parent);
            }
            active.Remove(id);
        }
        foreach (var id in index.Order(StringComparer.Ordinal)) Visit(id);
    }

    private static PlanValidationException Error(string code, string message, string remediation) =>
        new(new PlanDiagnostic(code, "Error", message, remediation));
}
