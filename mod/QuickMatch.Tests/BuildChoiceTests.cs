using QuickMatchLoader;
using Xunit;

namespace QuickMatch.Tests;

public class BuildChoiceTests
{
    private static readonly string[] Builds = ["/mods/QuickMatch/QuickMatch-0.111.dll", "/mods/QuickMatch/QuickMatch-0.114.dll"];

    [Theory]
    [InlineData("0.111.1", "QuickMatch-0.111.dll")]
    [InlineData("0.114.0", "QuickMatch-0.114.dll")]
    [InlineData("0.114.3", "QuickMatch-0.114.dll")]
    public void AGameRunsItsOwnVersionsBuild(string game, string expected)
    {
        Assert.Equal(expected, Path.GetFileName(BuildChoice.For(Version.Parse(game), Builds)));
    }

    [Fact]
    public void AGameNewerThanEveryBuildRunsTheNewest()
    {
        Assert.Equal("QuickMatch-0.114.dll", Path.GetFileName(BuildChoice.For(Version.Parse("0.115.2"), Builds)));
    }

    [Theory]
    [InlineData("0.110.0")]
    [InlineData("0.112.0")]
    [InlineData("0.113.1")]
    public void AnOutdatedGameWithoutItsOwnBuildRunsNone(string game)
    {
        Assert.Null(BuildChoice.For(Version.Parse(game), Builds));
    }

    [Fact]
    public void OnlyFilesNamedForAVersionAreBuilds()
    {
        Assert.Null(BuildChoice.For(Version.Parse("0.114.0"), ["/mods/QuickMatch/QuickMatch.dll", "/mods/QuickMatch/QuickMatch-old.dll"]));
    }
}
