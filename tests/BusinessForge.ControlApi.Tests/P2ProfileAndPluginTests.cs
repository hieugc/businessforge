using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Domain.Plugins;
using Xunit;

namespace BusinessForge.ControlApi.Tests;

public sealed class P2ProfileAndPluginTests
{
    [Fact]
    public void ArchitectureProfileCatalog_And_PluginRegistry_Support_MultiProfile_And_Compatibility()
    {
        var catalog = new ArchitectureProfileCatalog();
        var profiles = catalog.ListAll();
        Assert.True(profiles.Count >= 2);
        Assert.Contains(profiles, p => p.Id == ArchitectureProfileCatalog.SupportedProfileId);
        Assert.Contains(profiles, p => p.Id == ArchitectureProfileCatalog.SecondaryProfileId);

        var secondary = catalog.Resolve(ArchitectureProfileCatalog.SecondaryProfileId, ArchitectureProfileCatalog.SecondaryProfileVersion);
        Assert.Equal("vertical-slice-minimal-api", secondary.Id);

        var registry = new GeneratorPluginRegistry();
        var ok = registry.Register(
            new GeneratorPluginManifest("bf-plugin-openapi", "1.0.0", "1.0", "src/extensions/openapi", ["backend"], "MIT"),
            profiles[1]);
        Assert.True(ok.Compatible);

        var badAbi = registry.Register(
            new GeneratorPluginManifest("bf-plugin-bad", "1.0.0", "9.9", "src/extensions/bad", [], "MIT"),
            profiles[0]);
        Assert.False(badAbi.Compatible);

        var badLicense = registry.Register(
            new GeneratorPluginManifest("bf-plugin-gpl", "1.0.0", "1.0", "src/extensions/gpl", [], "GPL-3.0"),
            profiles[0]);
        Assert.False(badLicense.Compatible);

        var badPath = registry.Register(
            new GeneratorPluginManifest("bf-plugin-root", "1.0.0", "1.0", "/etc/passwd", [], "MIT"),
            profiles[0]);
        Assert.False(badPath.Compatible);

        var collision = registry.Register(
            new GeneratorPluginManifest("bf-plugin-dup", "1.0.0", "1.0", "src/extensions/openapi/sub", [], "MIT"),
            profiles[0]);
        Assert.False(collision.Compatible);
    }
}
