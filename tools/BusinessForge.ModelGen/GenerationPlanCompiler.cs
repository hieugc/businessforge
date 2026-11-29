using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record ArchitectureProfile(
    string SchemaVersion, string Id, string Version, string DeploymentTopology,
    string ApplicationArchitecture, string DomainModel, string CodeOrganization,
    string ApiPresentation, string FrontendPresentation, string PersistenceProvider,
    IReadOnlyList<string> IntegrationStyles, IReadOnlyList<string> EnabledCapabilities);

internal sealed record ProjectPlan(string ProjectId, string RelativeRoot, string NamespaceRoot, string ProjectKind);
internal sealed record ProjectReferencePlan(string FromProject, string ToProject, string ReferenceKind);
internal sealed record PlannedOutput(string RelativePath, string Owner, string GeneratorId, string ContentKind, bool Required);
internal sealed record GeneratorStep(string Id, string AdapterId, string AdapterVersion,
    IReadOnlyList<string> DependsOn, IReadOnlyList<string> OutputRefs, string DeterministicKey, bool Implemented);
internal sealed record GenerationPlan(string PlanVersion, string ProjectId, string ManifestDigest,
    string ProfileId, string ProfileVersion, string ProfileDigest, string ToolchainDigest,
    IReadOnlyList<ProjectPlan> Projects, IReadOnlyList<ProjectReferencePlan> ProjectReferences,
    IReadOnlyList<GeneratorStep> Steps, IReadOnlyList<PlannedOutput> Outputs);
internal sealed record GenerationPlanPreview(GenerationPlan Plan, string CanonicalJson, string Digest);

internal static class ArchitectureProfileCatalog
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static ArchitectureProfile Resolve(string json)
    {
        var profile = JsonSerializer.Deserialize<ArchitectureProfile>(json, JsonOptions)
            ?? throw new InvalidOperationException("Missing architecture profile");
        if (profile.SchemaVersion != "1.0" ||
            profile.Id != "modular-monolith-clean-ddd-vslice" || profile.Version != "1.0.0" ||
            profile.DeploymentTopology != "ModularMonolith" ||
            profile.ApplicationArchitecture != "CleanArchitecture" ||
            profile.DomainModel != "DDDTactical" || profile.CodeOrganization != "VerticalSlice" ||
            profile.ApiPresentation != "MinimalApi" || profile.FrontendPresentation != "ReactSPA" ||
            profile.PersistenceProvider != "EFCorePostgreSQL" ||
            profile.IntegrationStyles is null || !profile.IntegrationStyles.SequenceEqual(new[] { "REST" }) ||
            profile.EnabledCapabilities is null || !profile.EnabledCapabilities.OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(new[] { "backend", "database", "frontend", "models", "tests" }))
            throw new InvalidOperationException("Unsupported architecture profile: only modular-monolith-clean-ddd-vslice@1.0.0 is planned");
        return profile with
        {
            IntegrationStyles = profile.IntegrationStyles.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            EnabledCapabilities = profile.EnabledCapabilities.OrderBy(x => x, StringComparer.Ordinal).ToArray()
        };
    }
}

/// <summary>Pure planning preview; a step marked Implemented=false must not be executed.
/// The worker still requires the adapter registry and artifact publication integration.</summary>
internal static class GenerationPlanCompiler
{
    private static string Digest(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    internal static GenerationPlanPreview Compile(BusinessIrSnapshot snapshot, ArchitectureProfile profile)
    {
        var options = ArchitectureProfileCatalog.JsonOptions;
        var ir = snapshot.Ir;
        var profileDigest = Digest(JsonSerializer.Serialize(profile, options));
        // Repository-pinned inputs. Node 22 denotes the supported major, not an exact runtime patch.
        var toolchain = "dotnet-sdk:10.0.100;sdk-starter:1.1.0;njsonschema:11.6.1;npgsql-ef:10.0.3;jwt-bearer:10.0.0;node-major:22";
        var toolchainDigest = Digest(toolchain);
        var prefix = char.ToUpperInvariant(ir.ProjectId[0]) + ir.ProjectId[1..];
        var projects = new[]
        {
            new ProjectPlan("Domain", "src/App.Domain", "App.Domain", "Library"),
            new ProjectPlan("Application", "src/App.Application", "App.Application", "Library"),
            new ProjectPlan("Infrastructure", "src/App.Infrastructure", "App.Infrastructure", "Library"),
            new ProjectPlan("Web", "src/App.Web", "App.Web", "Web"),
            new ProjectPlan("Frontend", "frontend", "frontend", "ReactSPA"),
            new ProjectPlan("Tests", "tests", "App.Tests", "Tests")
        };
        var refs = new[]
        {
            new ProjectReferencePlan("Application", "Domain", "ProjectReference"),
            new ProjectReferencePlan("Infrastructure", "Application", "ProjectReference"),
            new ProjectReferencePlan("Infrastructure", "Domain", "ProjectReference"),
            new ProjectReferencePlan("Web", "Application", "ProjectReference"),
            new ProjectReferencePlan("Web", "Infrastructure", "ProjectReference")
        };
        var outputs = new[]
        {
            new PlannedOutput($"src/App.Domain/Generated/{prefix}.g.cs", "Generated", "models", "CSharp", true),
            new PlannedOutput($"src/App.Infrastructure/Persistence/{prefix}DbContext.g.cs", "Generated", "database", "CSharp", true),
            new PlannedOutput($"frontend/src/generated/{ir.ProjectId}.generated.ts", "Generated", "models", "TypeScript", true),
            new PlannedOutput("src/App.Web/BusinessQueryEndpoints.g.cs", "Generated", "backend", "CSharp", true),
            new PlannedOutput("src/App.Web/Program.cs", "Generated", "backend", "CSharp", true),
            new PlannedOutput("frontend/src/generated/queries.ts", "Generated", "frontend", "TypeScript", true),
            new PlannedOutput("frontend/src/generated/resources.ts", "Generated", "frontend", "TypeScript", true),
            new PlannedOutput("frontend/src/main.tsx", "Generated", "frontend", "TypeScript", true),
            new PlannedOutput("reports/runtime-capabilities.json", "Generated", "backend", "Json", true),
            new PlannedOutput("reports/reference-seeds.json", "Generated", "database", "Json", true),
            new PlannedOutput("reports/seed-fixtures.json", "Generated", "database", "Json", true),
            new PlannedOutput("src/App.Infrastructure/SeedFixtureApplier.g.cs", "Generated", "database", "CSharp", true),
            new PlannedOutput("src/App.Infrastructure/SeedFixtures/seed-fixtures.json", "Generated", "database", "Json", true),
            new PlannedOutput("reports/business-inspection.json", "Generated", "inspection", "Json", true),
            new PlannedOutput("reports/architecture-report.json", "Generated", "verify", "Json", true),
            new PlannedOutput("reports/source-inventory.json", "Generated", "verify", "Json", true),
            new PlannedOutput("reports/release-build.json", "Generated", "verify", "Json", false)
        };
        GeneratorStep Step(string id, string adapter, string version, string[] depends, bool implemented) =>
            new(id, adapter, version, depends,
                outputs.Where(o => o.GeneratorId == id).Select(o => o.RelativePath).ToArray(),
                Digest($"{snapshot.Digest}:{profileDigest}:{toolchainDigest}:{id}:{adapter}:{version}"), implemented);
        var steps = new[]
        {
            Step("scaffold", "dotnet-sdk-template", "10.0.100", [], false),
            Step("models", "modelgen", "1.0.0", ["scaffold"], false),
            Step("database", "ef-model-emitter", "1.0.0", ["models"], false),
            Step("backend", "minimal-api", "1.0.0", ["database"], false),
            Step("frontend", "react", "1.0.0", ["backend"], false),
            Step("inspection", "business-inspection-emitter", "1.0.0", ["models"], false),
            Step("verify", "release-verifier", "1.0.0", ["frontend", "inspection"], false)
        };
        var plan = new GenerationPlan("1.0", ir.ProjectId, snapshot.Digest, profile.Id, profile.Version,
            profileDigest, toolchainDigest, projects, refs, steps, outputs);
        var json = JsonSerializer.Serialize(plan, options);
        return new GenerationPlanPreview(plan, json, Digest(json));
    }
}
