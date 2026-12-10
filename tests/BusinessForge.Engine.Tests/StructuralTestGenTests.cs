using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class StructuralTestGenTests
{
    private static string RepoRoot => TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());

    [Theory]
    [InlineData("hrm")]
    [InlineData("inventory")]
    [InlineData("crm")]
    public void ApplicationGenerator_verify_executes_structural_tests_and_records_test_report(string projectId)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-struct-{projectId}-{Guid.NewGuid():N}");
        try
        {
            var manifestPath = Path.Combine(RepoRoot, "business/projects", $"{projectId}.json");
            var outputDir = ApplicationGenerator.Generate(RepoRoot, manifestPath, tempRoot, verify: true);

            var testReport = JsonNode.Parse(File.ReadAllText(Path.Combine(outputDir, "reports/test-report.json")))!.AsObject();
            testReport["status"]!.GetValue<string>().Should().Be("Passed");
            testReport["executed"]!.GetValue<bool>().Should().BeTrue();
            testReport["passed"]!.GetValue<int>().Should().BeGreaterThan(0);
            testReport["failed"]!.GetValue<int>().Should().Be(0);
            testReport["skipped"]!.GetValue<int>().Should().Be(0);
            testReport["planDigest"]!.GetValue<string>().Should().HaveLength(64);
            testReport["testIds"]!.AsArray().Count.Should().BeGreaterThan(0);

            var genResult = JsonNode.Parse(File.ReadAllText(Path.Combine(outputDir, "reports/generation-result.json")))!.AsObject();
            genResult["status"]!.GetValue<string>().Should().Be("StarterVerified");
            genResult["tests"]!.GetValue<string>().Should().Be("Passed");
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }
}
