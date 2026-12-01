using System.Reflection;
using Mono.Cecil;
using Xunit;

namespace QuickMatch.Tests.Android;

/// <summary>
/// The Windows and macOS build carries none of the Android launcher's lobby code, which signs in to Steam with the
/// launcher's saved sign-in; the Android build carries it and the SteamKit assembly it loads.
/// </summary>
public class EditionTests
{
    private const string SteamKitResource = "QuickMatch.SteamKit.dll";

    private static string Built(string key)
    {
        string dll = typeof(EditionTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;
        Assert.True(File.Exists(dll), $"build the mod first (mod/build.sh): {dll}");
        return dll;
    }

    [Fact]
    public void TheDesktopBuildHasNoAndroidSignInCode()
    {
        using AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(Built("QuickMatchDll"));
        Assert.Empty(mod.MainModule.Resources);
        Assert.DoesNotContain(mod.MainModule.AssemblyReferences, r => r.Name.StartsWith("QuickMatch.SteamKit", StringComparison.Ordinal));
        Assert.DoesNotContain(mod.MainModule.Types, t => t.Namespace.StartsWith("QuickMatch.Platforms.Android", StringComparison.Ordinal));
    }

    [Fact]
    public void TheAndroidBuildCarriesItsLobbyCode()
    {
        using AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(Built("QuickMatchAndroidDll"));
        Assert.Contains(mod.MainModule.Resources, r => r.Name == SteamKitResource);
        Assert.Contains(mod.MainModule.Types, t => t.FullName == "QuickMatch.Platforms.Android.AndroidPlatform");
    }
}
