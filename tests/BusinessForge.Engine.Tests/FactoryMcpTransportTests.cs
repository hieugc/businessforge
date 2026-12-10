using System.Diagnostics;
using System.Text.Json.Nodes;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class FactoryMcpTransportTests
{
    private static string RepoRoot => TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());

    private static (int ExitCode, List<string> StdoutLines, string Stderr) RunStdioSession(params string[] requests)
    {
        var engineDll = Path.Combine(RepoRoot, "src/BusinessForge.Engine/bin/Release/net10.0/BusinessForge.Engine.dll");
        var psi = new ProcessStartInfo("dotnet", $"\"{engineDll}\" mcp")
        {
            WorkingDirectory = RepoRoot,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var proc = Process.Start(psi)!;
        foreach (var req in requests)
            proc.StandardInput.WriteLine(req);
        proc.StandardInput.Close();

        var stdout = new List<string>();
        while (proc.StandardOutput.ReadLine() is { } line)
            stdout.Add(line);
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(10_000).Should().BeTrue("MCP stdio process must exit within timeout");
        return (proc.ExitCode, stdout, stderr);
    }

    [Fact]
    public void MCP_T01_T02_T06_StdioLifecycle_ExposesOnlyDescribeProject_AndRejectsWriteTools()
    {
        var (exit, lines, _) = RunStdioSession(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}}""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"describe_project","arguments":{"projectId":"crm"}}}""",
            """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"run_generation","arguments":{"projectId":"crm"}}}""");

        exit.Should().Be(0);
        // No response for notifications/initialized => exactly 4 responses for id 1..4
        lines.Should().HaveCount(4);

        var init = JsonNode.Parse(lines[0])!.AsObject();
        init["id"]!.GetValue<int>().Should().Be(1);
        init["result"]!["protocolVersion"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();

        var list = JsonNode.Parse(lines[1])!.AsObject();
        list["id"]!.GetValue<int>().Should().Be(2);
        var tools = list["result"]!["tools"]!.AsArray();
        tools.Should().Contain(t => t!["name"]!.GetValue<string>() == "describe_project");
        tools.Should().NotContain(t => t!["name"]!.GetValue<string>() == "run_generation");
        tools[0]!["inputSchema"].Should().NotBeNull();

        var call = JsonNode.Parse(lines[2])!.AsObject();
        call["id"]!.GetValue<int>().Should().Be(3);
        var structured = call["result"]!["structuredContent"]!.AsObject();
        structured["project"]!["project_id"]!.GetValue<string>().Should().Be("crm");

        var writeCall = JsonNode.Parse(lines[3])!.AsObject();
        writeCall["id"]!.GetValue<int>().Should().Be(4);
        writeCall["error"].Should().NotBeNull("write tools must not be exposed in Phase 1");
    }

    [Fact]
    public void MCP_T05_InvalidSlug_And_UnknownMethod_ReturnSafeProtocolErrors()
    {
        var (exit, lines, _) = RunStdioSession(
            """{"jsonrpc":"2.0","id":1,"method":"unknown/method"}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"describe_project","arguments":{"projectId":"../bad"}}}""");

        exit.Should().Be(0);
        lines.Should().HaveCount(2);
        JsonNode.Parse(lines[0])!["error"]!["code"]!.GetValue<int>().Should().Be(-32601);
        var invalid = JsonNode.Parse(lines[1])!.AsObject();
        (invalid["error"] is not null || invalid["result"]?["isError"]?.GetValue<bool>() == true).Should().BeTrue();
    }
}
