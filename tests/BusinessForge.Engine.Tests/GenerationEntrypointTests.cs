using BusinessForge.Engine.Generation;
using FluentAssertions;
using Xunit;

namespace BusinessForge.Engine.Tests;

public sealed class GenerationEntrypointTests
{
    [Fact]
    public void ParseCli_KeepsFixturePreviousProfileAndExplicitActions()
    {
        var args = ApplicationGenerator.ParseCli(
        [
            "crm.json", "--output", "new app", "--verify", "--previous", "old app",
            "--profile", "profile.json", "--seed-fixture", "fixture.json",
            "--http-action", "CRM.LEADS.ASSIGN", "--http-action", "CRM.LEADS.OTHER"
        ]);

        args.Output.Should().Be("new app");
        args.Previous.Should().Be("old app");
        args.Profile.Should().Be("profile.json");
        args.SeedFixture.Should().Be("fixture.json");
        args.Verify.Should().BeTrue();
        args.HttpActions.Should().Equal("CRM.LEADS.ASSIGN", "CRM.LEADS.OTHER");
    }

    [Theory]
    [InlineData("--output --verify")]
    [InlineData("--output app --unknown")]
    [InlineData("--output one --output two")]
    [InlineData("--output one --seed-fixture")]
    [InlineData("--output one --http-action A --http-action A")]
    public void ParseCli_RejectsInvalidOrAmbiguousInputs(string flags) =>
        Assert.Throws<ArgumentException>(() =>
            ApplicationGenerator.ParseCli(["crm.json", ..flags.Split(' ')]));
}
