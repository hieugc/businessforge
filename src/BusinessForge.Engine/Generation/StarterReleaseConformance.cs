using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// Runs the pinned SDK Roslyn architecture analyzer, C# ArchitectureConformanceValidator,
/// and BusinessForge.TestGen domain tests on a staged Release build.
/// Replaces scripts/starter_release_conformance.py.
/// </summary>
public static class StarterReleaseConformance
{
    private static readonly HashSet<string> ExpectedAssemblies =
        new(["App.Domain", "App.Application", "App.Infrastructure", "App.Web"], StringComparer.Ordinal);

    public static JsonObject BuildWithConformance(
        BoundedProcessRunner runner,
        IReadOnlyList<string> commandArgs,
        string stageDir,
        string tempDir,
        IReadOnlyDictionary<string, string> projects,
        string repoRoot)
    {
        var expected = projects.Values.Select(p => Path.GetFileNameWithoutExtension(p)).ToHashSet(StringComparer.Ordinal);
        if (!expected.SetEquals(ExpectedAssemblies))
            throw new InvalidOperationException("Architecture semantic analysis requires the four declared starter projects");

        var scratch = Path.Combine(tempDir, "architecture");
        Directory.CreateDirectory(scratch);
        var assemblyDir = Path.Combine(scratch, "compiler-analyzer");
        var analyzerProj = Path.Combine(repoRoot, "tools", "BusinessForge.ArchitectureAnalyzer", "BusinessForge.ArchitectureAnalyzer.csproj");
        var modelGenProj = Path.Combine(repoRoot, "src", "BusinessForge.ModelGen", "BusinessForge.ModelGen.csproj");

        var buildAnalyzer = runner.Run("dotnet", ["build", analyzerProj, "--configuration", "Release", "--disable-build-servers", "--output", assemblyDir], repoRoot, repoRoot);
        if (buildAnalyzer.ExitCode != 0)
            throw new InvalidOperationException("The pinned SDK architecture analyzer did not build: " + buildAnalyzer.Stderr);

        var analyzerDll = Path.Combine(assemblyDir, "BusinessForge.ArchitectureAnalyzer.dll");
        if (!File.Exists(analyzerDll))
            throw new InvalidOperationException("The pinned SDK architecture analyzer did not build");

        var condition = string.Join(" Or ", expected.OrderBy(n => n, StringComparer.Ordinal).Select(n => $"'$(MSBuildProjectName)' == '{n}'"));
        var targetsPath = Path.Combine(scratch, "BusinessForge.Architecture.targets");
        var targetsDoc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("Project",
                new XElement("PropertyGroup", new XAttribute("Condition", condition),
                    new XElement("RunAnalyzers", "true"),
                    new XElement("RunAnalyzersDuringBuild", "true"),
                    new XElement("ErrorLog", Path.Combine(scratch, "$(MSBuildProjectName).sarif") + ",version=2.1"),
                    new XElement("WarningsAsErrors", "$(WarningsAsErrors);AD0001;CS8032;CS9057")),
                new XElement("ItemGroup", new XAttribute("Condition", condition),
                    new XElement("Analyzer", new XAttribute("Include", analyzerDll)),
                    new XElement("CompilerVisibleProperty", new XAttribute("Include", "MSBuildProjectDirectory")))));
        targetsDoc.Save(targetsPath);

        var fullArgs = commandArgs.Concat([$"-p:CustomBeforeMicrosoftCommonTargets={targetsPath}"]).ToArray();
        var buildRes = runner.Run("dotnet", fullArgs, stageDir, stageDir);
        if (buildRes.ExitCode != 0)
            throw new InvalidOperationException("Generated Release build failed: " + buildRes.Stdout + buildRes.Stderr);

        var proofRes = runner.Run("dotnet", ["run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--", "--architecture-compiler-proof", scratch], repoRoot, repoRoot);
        if (proofRes.ExitCode != 0)
            throw new InvalidOperationException("Missing or incomplete Roslyn architecture compiler evidence: " + proofRes.Stderr);

        var proof = JsonNode.Parse(proofRes.Stdout)!.AsObject();
        var checkedProjs = (proof["checkedProjects"] as JsonArray ?? []).Select(p => p!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        if (proof["status"]?.GetValue<string>() != "Passed" || !checkedProjs.SetEquals(expected))
            throw new InvalidOperationException("Missing or incomplete Roslyn architecture compiler evidence");

        return proof;
    }

    public static void ValidateCSharpArchitecture(string repoRoot, string modelGenProj, string stageDir, string planDigest)
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in new[] { "run", "--no-build", "--configuration", "Release", "--project", modelGenProj, "--", "--architecture-validate", stageDir, planDigest })
            psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start ModelGen");
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        if (proc.ExitCode != 0)
            throw new InvalidOperationException("C# Architecture conformance failed: " + (stdout.Length > 0 ? stdout : stderr));
    }
}
