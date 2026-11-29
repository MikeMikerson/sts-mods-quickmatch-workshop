using System;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Saves;

namespace QuickMatch.Voice;

// Mutes are never sent anywhere. Runs on the game's thread.
internal static partial class VoiceStore
{
    private const string FileName = "quickmatch_voice.json";

    private static VoiceSettings? _settings;
    private static VoiceMutes? _mutes;

    public static VoiceSettings Settings
    {
        get
        {
            Load();
            return _settings!;
        }
    }

    public static VoiceMutes Mutes
    {
        get
        {
            Load();
            return _mutes!;
        }
    }

    public static void Save()
    {
        if (_settings == null || _mutes == null)
        {
            return;
        }
        try
        {
            SaveTo(FilePath(), _settings, _mutes, MainFile.Logger.Warn);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"could not save voice settings: {e.Message}");
        }
    }

    // Saved with the next change.
    public static void RememberName(ulong player, string name)
    {
        Load();
        _settings!.Names[player] = name;
    }

    public static string? RememberedName(ulong player) => Settings.Names.TryGetValue(player, out string? name) ? name : null;

    private static void Load()
    {
        if (_settings != null && _mutes != null)
        {
            return;
        }
        string? path = null;
        try
        {
            path = FilePath();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"could not read voice settings: {e.Message}");
        }
        (VoiceSettings settings, VoiceMutes mutes) = LoadFrom(path, MainFile.Logger.Warn);
        mutes.Changed += Save;
        _mutes = mutes;
        _settings = settings;
    }

    // Next to the modded saves of the signed-in Steam account, as the run record.
    private static string FilePath() =>
        Path.Combine(ProjectSettings.GlobalizePath(UserDataPathProvider.GetAccountScopedBasePath("modded")), FileName);
}
