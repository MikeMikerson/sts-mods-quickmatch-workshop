using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace QuickMatch.Matchmaking;

// Local settings and lists. A save replaces the file whole, so a crash part-way leaves the old file, and a file that
// cannot be read is kept beside the new one instead of being overwritten by it.
internal static class StoreFiles
{
    public static void Write(string path, string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, contents);
        File.Move(temp, path, overwrite: true);
    }

    public static T? Read<T>(string path, JsonTypeInfo<T> typeInfo, string what, Action<string>? warn = null)
    {
        if (!File.Exists(path))
        {
            return default;
        }
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), typeInfo);
        }
        catch (Exception e)
        {
            warn?.Invoke($"could not read the {what}: {e.Message}");
            SetAside(path, what, warn);
            return default;
        }
    }

    public static void SetAside(string path, string what, Action<string>? warn = null)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Move(path, path + ".unreadable", overwrite: true);
                warn?.Invoke($"kept the unreadable {what} as {Path.GetFileName(path)}.unreadable");
            }
        }
        catch (Exception e)
        {
            warn?.Invoke($"could not keep the unreadable {what}: {e.Message}");
        }
    }
}
