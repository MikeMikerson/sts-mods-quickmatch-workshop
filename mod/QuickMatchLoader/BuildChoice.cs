using System;
using System.Collections.Generic;
using System.IO;

namespace QuickMatchLoader;

// The mod's folder holds a build of QuickMatch for each game version it supports, QuickMatch-<major>.<minor>.dll. A
// game runs its own version's build. A later game, before its own release of QuickMatch, runs the newest build, whose
// features then check the game themselves. Any other game runs none: a newer build exists, so its players can update
// the game, and an older build does not run there.
public static class BuildChoice
{
    public const string Prefix = "QuickMatch-";

    public static string? For(Version game, IEnumerable<string> files)
    {
        Version own = new(game.Major, game.Minor);
        string? newest = null;
        Version? newestVersion = null;
        foreach (string file in files)
        {
            if (VersionOf(file) is not { } version)
            {
                continue;
            }
            if (version == own)
            {
                return file;
            }
            if (newestVersion == null || version > newestVersion)
            {
                (newest, newestVersion) = (file, version);
            }
        }
        return newestVersion != null && newestVersion < own ? newest : null;
    }

    private static Version? VersionOf(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        return name.StartsWith(Prefix, StringComparison.Ordinal) && Version.TryParse(name[Prefix.Length..], out Version? version) ? version : null;
    }
}
