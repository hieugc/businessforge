using System.Text.Json;
using BusinessForge.Engine.Quality;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class DevOpsPortTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bf-devops-port-");
    private string Root => directory.FullName;

    [Fact]
    public void WrapperMissingRealImplementationIsRejected() =>
        DevOpsChecks.CheckCommands(Root, """exec bash "$script_dir/generation/run-feature.sh" """, "wrapper",
            Path.Combine(Root, "scripts")).Should().ContainSingle(x => x.Contains("run-feature.sh"));

    [Fact]
    public void CorrectWorkflowPassesButMissingScriptFails()
    {
        Directory.CreateDirectory(Path.Combine(Root, "scripts"));
        File.WriteAllText(Path.Combine(Root, "scripts/verify.sh"), "#!/bin/bash\n");
        Verify("""{"jobs":{"lint":{},"build":{"needs":["lint"],"steps":[{"run":"bash scripts/verify.sh"}]}}}""")
            .Should().BeEmpty();
        Verify("""{"jobs":{"build":{"steps":[{"run":"bash scripts/missing.sh"}]}}}""")
            .Should().ContainSingle(x => x.Contains("scripts/missing.sh"));
    }

    [Fact]
    public void UnknownAndCyclicPrerequisitesAreRejected()
    {
        Verify("""{"jobs":{"a":{"needs":"b"}}}""").Should().ContainSingle(x => x.Contains("unknown job"));
        Verify("""{"jobs":{"a":{"needs":"b"},"b":{"needs":"a"}}}""").Should().ContainSingle(x => x.Contains("cycle"));
    }

    [Fact]
    public void MsBuildTargetReferenceMustResolve()
    {
        File.WriteAllText(Path.Combine(Root, "BusinessForge.Build.proj"),
            """<Project><Target Name="Build" DependsOnTargets="Missing"/></Project>""");
        DevOpsChecks.CheckMsBuild(Root).Should().ContainSingle(x => x.Contains("unknown target Missing"));
    }

    [Fact]
    public void ScriptOwnership_RejectsDuplicateCommandAndRootForwarders()
    {
        var scripts = Path.Combine(Root, "scripts");
        var scoped = Directory.CreateDirectory(Path.Combine(scripts, "quality")).FullName;
        var rootCommand = Path.Combine(scripts, "verify.sh");
        var implementation = Path.Combine(scoped, "Verify.sh");
        File.WriteAllText(implementation, "#!/usr/bin/env bash\n");
        File.WriteAllText(rootCommand, """exec bash "$script_dir/quality/Verify.sh" "$@" """);

        var errors = DevOpsChecks.CheckScriptOwnership(scripts, [rootCommand, implementation]).ToArray();
        errors.Should().ContainSingle(message => message.Contains("Duplicate Bash command"));
        errors.Should().ContainSingle(message => message.Contains("Remove forwarding-only root script"));
        DevOpsChecks.CheckScriptOwnership(scripts, [implementation]).Should().BeEmpty();
    }

    private List<string> Verify(string content)
    {
        using var doc = JsonDocument.Parse(content);
        return DevOpsChecks.CheckWorkflow(Root, doc.RootElement, "ci");
    }

    public void Dispose() => directory.Delete(recursive: true);
}
