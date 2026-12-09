using System.Text.Json.Nodes;
using BusinessForge.Engine.Cli;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Mcp;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class CliAndMcpTests
{
    private static string RepoRoot => TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());

    [Fact]
    public void ProjectCatalogCli_CreatesAndListsProjectsSafely()
    {
        var tmp = Directory.CreateTempSubdirectory("bf-cat-");
        try
        {
            ProjectCatalogCli.CreateProjectManifest(tmp.FullName, "orders", "Orders App", "Demo");
            var list = ProjectCatalogCli.ListProjects(tmp.FullName);
            list.Should().ContainSingle(p => p.Project == "orders" && p.EntityCount == 0);
            Assert.Throws<InvalidOperationException>(() => ProjectCatalogCli.ValidateSlug("../bad"));
        }
        finally { tmp.Delete(recursive: true); }
    }

    [Fact]
    public void BusinessForgeCli_WritesDiffReceiptAndAppliesSnapshot()
    {
        var tmp = Directory.CreateTempSubdirectory("bf-cli-");
        try
        {
            var prev = Path.Combine(tmp.FullName, "prev");
            var curr = Path.Combine(tmp.FullName, "curr");
            var dest = Path.Combine(tmp.FullName, "applied");
            var receipt = Path.Combine(tmp.FullName, "diff.json");

            GenerationArtifacts.Write(prev, "App.cs", "class V1 {}");
            GenerationArtifacts.Write(curr, "App.cs", "class V2 {}");
            GenerationArtifacts.Write(curr, "Extra.cs", "class Extra {}");

            var diff = BusinessForgeCli.WriteDiffReceipt(prev, curr, receipt);
            diff["modified"]!.AsArray().Select(n => n!.GetValue<string>()).Should().Equal("App.cs");
            diff["added"]!.AsArray().Select(n => n!.GetValue<string>()).Should().Equal("Extra.cs");

            var applied = BusinessForgeCli.ApplySnapshot(curr, dest, receipt, diff["reviewSha256"]!.GetValue<string>());
            applied["applied"]!.GetValue<bool>().Should().BeTrue();
            File.Exists(Path.Combine(dest, "Extra.cs")).Should().BeTrue();
        }
        finally { tmp.Delete(recursive: true); }
    }

    [Fact]
    public void FactoryMcpServer_EnforcesWorkspaceScopeAndDescribesProjects()
    {
        var tmp = Directory.CreateTempSubdirectory("bf-mcp-");
        try
        {
            var server = new FactoryMcpServer(
                new Dictionary<string, string>(StringComparer.Ordinal) { ["ws-1"] = Path.Combine(RepoRoot, "business/projects") },
                tmp.FullName,
                Path.Combine(RepoRoot, "tasks/tasks.json"));

            var desc = server.DescribeProject("crm", "ws-1", "actor-1");
            desc["project"]!["project_id"]!.GetValue<string>().Should().Be("crm");
            desc["entity_count"]!.GetValue<int>().Should().BeGreaterThan(0);

            Assert.Throws<FactoryMcpServer.McpToolException>(() => server.DescribeProject("crm", "ws-unknown", "actor-1"));
        }
        finally { tmp.Delete(recursive: true); }
    }
}
