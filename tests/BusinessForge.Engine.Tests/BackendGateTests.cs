using System.Xml.Linq;
using BusinessForge.Engine.Generation;
using BusinessForge.Engine.Registry;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class BackendGateTests
{
    [Fact]
    public void EndpointDbContextRule_BlocksEndpointButAllowsComposition()
    {
        var root = TaskRegistryCli.FindRepositoryRoot(Directory.GetCurrentDirectory());
        var runner = new BoundedProcessRunner();
        var temp = Directory.CreateTempSubdirectory("bf-backend-gate-");
        try
        {
            var analyzer = Path.Combine(root, "tools/BusinessForge.ArchitectureAnalyzer/BusinessForge.ArchitectureAnalyzer.csproj");
            var built = Path.Combine(temp.FullName, "analyzer");
            var probe = runner.Run("dotnet", ["build", analyzer, "-c", "Release", "-o", built, "--disable-build-servers"], root, root);
            probe.ExitCode.Should().Be(0, probe.Stdout + probe.Stderr);
            var dll = Path.Combine(built, "BusinessForge.ArchitectureAnalyzer.dll");

            var fixture = Path.Combine(temp.FullName, "BusinessForge.ControlApi");
            Directory.CreateDirectory(Path.Combine(fixture, "Endpoints"));
            var project = Path.Combine(fixture, "BusinessForge.ControlApi.csproj");
            new XDocument(new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
                new XElement("PropertyGroup", new XElement("TargetFramework", "net10.0")),
                new XElement("ItemGroup", new XElement("Analyzer", new XAttribute("Include", dll)))))
                .Save(project);
            File.WriteAllText(Path.Combine(fixture, "Composition.cs"),
                "namespace Microsoft.EntityFrameworkCore { class DbContext {} }\n" +
                "class Store : Microsoft.EntityFrameworkCore.DbContext {}\n" +
                "class Composition { Store Create() => new Store(); }\n");

            var pass = runner.Run("dotnet", ["build", project, "-c", "Release", "--disable-build-servers"], fixture, fixture);
            pass.ExitCode.Should().Be(0, pass.Stdout + pass.Stderr);

            // Use a derived context and an alias: text-only checks would miss this.
            File.WriteAllText(Path.Combine(fixture, "Endpoints", "Probe.cs"),
                "using Data = Store;\nclass Probe { void Handle(Data context) {} }\n");
            var fail = runner.Run("dotnet", ["build", project, "-c", "Release", "--no-restore", "--disable-build-servers"], fixture, fixture);
            fail.ExitCode.Should().NotBe(0);
            (fail.Stdout + fail.Stderr).Should().Contain("BFARC0003");
        }
        finally { temp.Delete(recursive: true); }
    }
}
