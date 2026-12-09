using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Generation.Emitters;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class IntegrationAndE2ETests
{
    private static string RepoRoot => TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());

    [Theory]
    [InlineData("crm", true)]
    [InlineData("inventory", false)]
    [InlineData("hrm", false)]
    public void ApplicationGenerator_GeneratesDeterministicStarterForAllReferenceProjects(string project, bool hasRuleExamples)
    {
        var tmp = Directory.CreateTempSubdirectory("bf-int-gen-");
        try
        {
            var manifest = Path.Combine(RepoRoot, $"business/projects/{project}.json");
            var outDir = ApplicationGenerator.Generate(RepoRoot, manifest, Path.Combine(tmp.FullName, project), verify: project == "crm");

            var frontend = Path.Combine(outDir, "frontend");
            var generatedLock = Path.Combine(frontend, "pnpm-lock.yaml");
            File.ReadAllText(generatedLock).Should().Be(File.ReadAllText(Path.Combine(RepoRoot, "src/BusinessForge.Studio/pnpm-lock.yaml")));
            File.Exists(Path.Combine(frontend, "package-lock.json")).Should().BeFalse();
            var toolchain = File.ReadAllText(Path.Combine(outDir, "toolchain.lock")).Trim();
            var pnpm = toolchain.Split(';').Single(value => value.StartsWith("pnpm:", StringComparison.Ordinal))[5..];
            var package = JsonNode.Parse(File.ReadAllText(Path.Combine(frontend, "package.json")))!;
            package["packageManager"]!.GetValue<string>().Should().Be("pnpm@" + pnpm);
            var inv = JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, GenerationArtifacts.InventoryPath)))!.AsObject();
            GenerationArtifacts.VerifyInventory(outDir, inv).Should().BeEmpty();

            var genResult = JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, "reports/generation-result.json")))!.AsObject();
            genResult["projectId"]!.GetValue<string>().Should().Be(project);
            genResult["productionReady"]!.GetValue<bool>().Should().BeFalse();

            if (hasRuleExamples)
            {
                genResult["status"]!.GetValue<string>().Should().Be("StarterVerified");
                genResult["tests"]!.GetValue<string>().Should().Be("Passed");
            }
        }
        finally { tmp.Delete(recursive: true); }
    }

    [Fact]
    public void ApplicationGenerator_CarriesCustomSourceAcrossRegeneration()
    {
        var tmp = Directory.CreateTempSubdirectory("bf-int-custom-");
        try
        {
            var manifest = Path.Combine(RepoRoot, "business/projects/inventory.json");
            var prev = ApplicationGenerator.Generate(RepoRoot, manifest, Path.Combine(tmp.FullName, "prev"), verify: false);
            var customFile = Path.Combine(prev, "src/App.Domain/Custom/InventoryPolicy.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(customFile)!);
            File.WriteAllText(customFile, "namespace App.Domain.Custom;\npublic static class InventoryPolicy {}\n");

            var next = ApplicationGenerator.Generate(RepoRoot, manifest, Path.Combine(tmp.FullName, "next"), verify: false, previousDir: prev);
            File.Exists(Path.Combine(next, "src/App.Domain/Custom/InventoryPolicy.cs")).Should().BeTrue();
        }
        finally { tmp.Delete(recursive: true); }
    }

    [Fact]
    public void CrmLeadCrudContract_ProducesOpenApiDocumentWithExpectedPaths()
    {
        var manifest = File.ReadAllText(Path.Combine(RepoRoot, "business/projects/crm.json"));
        var doc = CrmLeadCrudContract.Document(manifest);
        doc["openapi"]!.GetValue<string>().Should().Be("3.1.0");
        doc["paths"]!["/api/leads"]!["post"]!["operationId"]!.GetValue<string>().Should().Be("crm_leads_create");
        doc["paths"]!["/api/leads/{leadId}"]!["put"]!["operationId"]!.GetValue<string>().Should().Be("crm_leads_update");
        doc["paths"]!["/api/leads/{leadId}"]!["delete"]!["operationId"]!.GetValue<string>().Should().Be("crm_leads_delete");
    }

    [Fact]
    public void StatelessWorkflowEmitter_EmitsLeadWorkflowFromCrmIr()
    {
        var runner = new BoundedProcessRunner();
        var modelGenProj = Path.Combine(RepoRoot, "src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj");
        var schema = Path.Combine(RepoRoot, "business/schema/project-manifest-v1.schema.json");
        var tmp = Directory.CreateTempSubdirectory("bf-int-wf-");
        try
        {
            var inputDir = Path.Combine(tmp.FullName, "input");
            Directory.CreateDirectory(inputDir);
            File.Copy(Path.Combine(RepoRoot, "business/projects/crm.json"), Path.Combine(inputDir, "crm.json"));
            var irRes = runner.Run("dotnet", [
                "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--",
                "--schema", schema, "--input", inputDir, "--validate-only", "true", "--ir-preview", "true"
            ], RepoRoot, RepoRoot);
            var ir = JsonNode.Parse(irRes.Stdout)!.AsArray()[0]!["ir"]!.AsObject();
            var wf = StatelessWorkflowEmitter.EmitWorkflowCode(ir, RepoRoot);
            wf.Workflows.Should().NotBeEmpty();
            wf.Sources.Should().HaveSameCount(wf.Workflows);
        }
        finally { tmp.Delete(recursive: true); }
    }
}
