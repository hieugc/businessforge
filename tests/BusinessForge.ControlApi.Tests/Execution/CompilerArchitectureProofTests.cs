using System.Text.Json;
using BusinessForge.ModelGen.Execution;
using Xunit;

namespace BusinessForge.ControlApi.Tests.Execution;

public sealed class CompilerArchitectureProofTests
{
    [Fact]
    public void ReadCompilerProof_RequiresEachExactAssemblyAndNoArchitectureViolation()
    {
        string[] projects = ["App.Application", "App.Domain", "App.Infrastructure", "App.Web"];
        var directory = Directory.CreateTempSubdirectory("bf-compiler-proof-");
        try
        {
            foreach (var name in projects[..^1])
                WriteSarif(directory.FullName, name, "BFARC0000", name);
            var missing = Assert.Throws<InvalidDataException>(() =>
                ArchitectureConformanceValidator.ReadCompilerProof(directory.FullName));
            Assert.Contains("App.Web", missing.Message);

            WriteSarif(directory.FullName, "App.Web", "BFARC0000", "App.Domain");
            var wrong = Assert.Throws<InvalidDataException>(() =>
                ArchitectureConformanceValidator.ReadCompilerProof(directory.FullName));
            Assert.Contains("did not run", wrong.Message);

            WriteSarif(directory.FullName, "App.Web", "BFARC0002", "App.Web");
            var violated = Assert.Throws<InvalidDataException>(() =>
                ArchitectureConformanceValidator.ReadCompilerProof(directory.FullName));
            Assert.Contains("diagnostics were not clear", violated.Message);

            WriteSarif(directory.FullName, "App.Web", "BFARC0000", "App.Web");
            var valid = ArchitectureConformanceValidator.ReadCompilerProof(directory.FullName);
            Assert.Equal("Passed", valid.Status);
            Assert.Equal(projects, valid.CheckedProjects);
            Assert.Equal(2, valid.CheckedRules.Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void WriteSarif(string directory, string project, string code, string proofAssembly)
    {
        var sarif = new { runs = new[] { new { results = new[]
        {
            new { ruleId = code, message = new { text = $"Analyzed architecture of '{proofAssembly}'" } }
        } } } };
        File.WriteAllText(Path.Combine(directory, project + ".sarif"), JsonSerializer.Serialize(sarif));
    }
}
