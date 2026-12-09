using System.Text.Json.Nodes;
using BusinessForge.Engine.Generation;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class ArtifactAndRegistryTests
{
    [Fact]
    public void GenerationArtifacts_InventoryDetectsAddedMissingAndModifiedFiles()
    {
        var tmp = Directory.CreateTempSubdirectory("bf-engine-inv-");
        try
        {
            GenerationArtifacts.Write(tmp.FullName, "src/App.cs", "class App {}");
            var inv = GenerationArtifacts.Inventory(tmp.FullName);
            GenerationArtifacts.VerifyInventory(tmp.FullName, inv).Should().BeEmpty();

            GenerationArtifacts.Write(tmp.FullName, "src/App.cs", "class App { int X; }");
            GenerationArtifacts.Write(tmp.FullName, "src/Extra.cs", "class Extra {}");
            var diffs = GenerationArtifacts.VerifyInventory(tmp.FullName, inv);
            diffs.Should().Contain("modified:src/App.cs");
            diffs.Should().Contain("added:src/Extra.cs");
        }
        finally { tmp.Delete(recursive: true); }
    }

    [Fact]
    public void GenerationArtifacts_IsCustomSourceEnforcesExtensionRoots()
    {
        GenerationArtifacts.IsCustomSource("src/App.Domain/Custom/OrderRules.cs").Should().BeTrue();
        GenerationArtifacts.IsCustomSource("frontend/src/Custom/Badge.tsx").Should().BeTrue();
        GenerationArtifacts.IsCustomSource("src/App.Domain/Custom/OrderRules.g.cs").Should().BeFalse();
        GenerationArtifacts.IsCustomSource("src/App.Domain/Entities/Lead.cs").Should().BeFalse();
    }

    [Fact]
    public void StarterAdapterRegistry_RejectsCustomCarryForwardCollidingWithGeneratedOutput()
    {
        var tmp = Directory.CreateTempSubdirectory("bf-engine-own-");
        try
        {
            GenerationArtifacts.Write(tmp.FullName, "src/App.Domain/Custom/Lead.cs", "class Lead {}");
            var plan = new JsonObject
            {
                ["outputs"] = new JsonArray
                {
                    new JsonObject { ["relativePath"] = "src/App.Domain/Custom/Lead.cs", ["owner"] = "Generated" }
                }
            };
            Assert.Throws<InvalidOperationException>(() =>
                StarterAdapterRegistry.VerifyStarterOwnership(plan, tmp.FullName, ["src/App.Domain/Custom/Lead.cs"]));
        }
        finally { tmp.Delete(recursive: true); }
    }
}
