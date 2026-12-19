using System.Diagnostics;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Mcp;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class FactoryMcpPhase2Tests
{
    private static string RepoRoot => TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());

    private static FactoryMcpServer CreateServer() => new(
        new Dictionary<string, string>(StringComparer.Ordinal) { ["default"] = Path.Combine(RepoRoot, "business/projects") },
        Path.Combine(RepoRoot, ".businessforge", "mcp-output"),
        Path.Combine(RepoRoot, "tasks/tasks.json"));

    [Fact]
    public void List_and_get_task_support_pagination_filtering_and_TaskNotFound()
    {
        var server = CreateServer();
        var page1 = server.ListProjectTasks("crm", "default", "tester", status: "DONE", category: null, limit: 5, cursor: null);
        var items = page1["items"]!.AsArray();
        items.Should().HaveCount(5);
        page1["next_cursor"]!.GetValue<string>().Should().NotBeNullOrEmpty();

        var page2 = server.ListProjectTasks("crm", "default", "tester", status: "DONE", category: null, limit: 5, cursor: page1["next_cursor"]!.GetValue<string>());
        page2["items"]!.AsArray()[0]!["id"]!.GetValue<string>().Should().NotBe(items[0]!["id"]!.GetValue<string>());

        var task = server.GetTask("crm", "B-03", "default", "tester");
        task["id"]!.GetValue<string>().Should().Be("B-03");
        task["status"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();

        var act = () => server.GetTask("crm", "NO-SUCH-TASK-999", "default", "tester");
        act.Should().Throw<FactoryMcpServer.McpToolException>().Where(e => e.Code == "TaskNotFound");
    }

    [Fact]
    public void GetSpec_GetDependencies_GetContract_GetArtifact_and_GetProjectStatus_return_real_data_and_typed_errors()
    {
        var server = CreateServer();

        var spec = server.GetSpec("crm", "BF-STUDIO-UI-01", "default", "tester");
        spec["spec_id"]!.GetValue<string>().Should().Be("BF-STUDIO-UI-01");
        spec["content_sha256"]!.GetValue<string>().Should().HaveLength(64);

        var missingSpec = () => server.GetSpec("crm", "../etc/passwd", "default", "tester");
        missingSpec.Should().Throw<FactoryMcpServer.McpToolException>().Where(e => e.Code == "InvalidInput" || e.Code == "SpecNotFound");

        var deps = server.GetDependencies("crm", "B-03", "default", "tester");
        deps["task_id"]!.GetValue<string>().Should().Be("B-03");
        deps["has_cycle"]!.GetValue<bool>().Should().BeFalse();

        var contract = server.GetContract("crm", "crm-lead-crud", "default", "tester");
        contract["contract_id"]!.GetValue<string>().Should().Be("crm-lead-crud");

        var missingContract = () => server.GetContract("crm", "nonexistent-contract", "default", "tester");
        missingContract.Should().Throw<FactoryMcpServer.McpToolException>().Where(e => e.Code == "ContractNotFound");

        var status = server.GetProjectStatus("crm", "default", "tester");
        status["total_tasks"]!.GetValue<int>().Should().BeGreaterThan(0);
        status["done"]!.GetValue<int>().Should().BeGreaterThan(0);

        var missingProject = () => server.GetProjectStatus("does_not_exist", "default", "tester");
        missingProject.Should().Throw<FactoryMcpServer.McpToolException>().Where(e => e.Code == "ProjectNotFound");

        var missingArtifact = () => server.GetArtifact("crm", "00000000-0000-0000-0000-000000000000", "default", "tester", includeContent: false);
        missingArtifact.Should().Throw<FactoryMcpServer.McpToolException>().Where(e => e.Code == "ArtifactNotFound");
    }

    [Fact]
    public void Enforces_workspace_isolation_and_read_only_tools_over_stdio()
    {
        var server = CreateServer();
        var denied = () => server.GetProjectStatus("crm", "unauthorized-ws", "tester");
        denied.Should().Throw<FactoryMcpServer.McpToolException>().Where(e => e.Code == "AccessDenied");

        var engineDll = Path.Combine(RepoRoot, "src/BusinessForge.Engine/bin/Release/net10.0/BusinessForge.Engine.dll");
        if (!File.Exists(engineDll)) return;

        var psi = new ProcessStartInfo("dotnet", $"\"{engineDll}\" mcp")
        {
            WorkingDirectory = RepoRoot,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi)!;
        proc.StandardInput.WriteLine("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"t","version":"1.0"}}}""");
        proc.StandardInput.WriteLine("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
        proc.StandardInput.WriteLine("""{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"get_project_status","arguments":{"projectId":"crm"}}}""");
        proc.StandardInput.WriteLine("""{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"run_generation","arguments":{"projectId":"crm"}}}""");
        proc.StandardInput.Close();

        var lines = new List<string>();
        while (proc.StandardOutput.ReadLine() is { } l) lines.Add(l);
        proc.WaitForExit(10_000).Should().BeTrue();
        lines.Should().HaveCount(4);

        var list = JsonNode.Parse(lines[1])!["result"]!["tools"]!.AsArray();
        list.Select(t => t!["name"]!.GetValue<string>()).Should().Contain([
            "describe_project", "list_project_tasks", "get_task", "get_spec",
            "get_dependencies", "get_contract", "get_artifact", "get_project_status"
        ]);
        JsonNode.Parse(lines[2])!["result"]!["structuredContent"]!["total_tasks"]!.GetValue<int>().Should().BeGreaterThan(0);
        JsonNode.Parse(lines[3])!["error"]!["code"]!.GetValue<int>().Should().Be(-32601);
    }
}
