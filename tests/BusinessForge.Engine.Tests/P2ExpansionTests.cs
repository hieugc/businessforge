using System.Text.Json;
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
}
