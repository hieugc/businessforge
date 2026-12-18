using System.Text.Json;
using BusinessForge.Engine.Generation;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class P2ExpansionTests
{
    [Theory]
    [InlineData("crm")]
    [InlineData("hrm")]
    [InlineData("inventory")]
    [InlineData("erp")]
    [InlineData("ecommerce")]
    [InlineData("cad")]
    public void All_Six_Domain_Manifests_Compile_To_Valid_BusinessIr(string domain)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var manifestPath = Path.Combine(repoRoot, "business", "projects", $"{domain}.json");
        Assert.True(File.Exists(manifestPath), $"Missing manifest: {manifestPath}");
        var json = JsonDocument.Parse(File.ReadAllText(manifestPath)).RootElement;
        var semantics = BusinessManifestValidator.ValidateSemantics(json, manifestPath, []);
        var ir = BusinessIrCompiler.Compile(json, semantics);
        Assert.NotNull(ir);
    }

    [Theory]
    [InlineData("erp")]
    [InlineData("ecommerce")]
    [InlineData("cad")]
    public void New_P2_Domains_Generate_And_Verify_Standalone_Application(string domain)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var manifestPath = Path.Combine(repoRoot, "business", "projects", $"{domain}.json");
        var targetDir = Path.Combine(Path.GetTempPath(), $"bf-p2-{domain}-{Guid.NewGuid():N}");
        try
        {
            var result = ApplicationGenerator.Generate(repoRoot, manifestPath, targetDir, verify: true);
            Assert.NotNull(result);
            Assert.True(File.Exists(Path.Combine(targetDir, "App.slnx")));
            Assert.True(File.Exists(Path.Combine(targetDir, "frontend/src/generated/uiDesign.ts")));
        }
        finally
        {
            if (Directory.Exists(targetDir))
                Directory.Delete(targetDir, recursive: true);
        }
    }
}
