using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Saves;
using QuickMatch.Patches;

namespace QuickMatch.Matchmaking;

// Kept next to the modded saves of the signed-in Steam account, like the voice settings. Each choice is saved as it is
// made. Game thread only.
internal static partial class MatchChoice
{
    private const string FileName = "quickmatch_match.json";

    private static MatchChoiceSettings? _settings;

    // As the game sends it when joining, for the chosen game mode.
    public static int MaxAscension => MaxAscensionFor(GameMode);

    public static int MaxAscensionFor(RunMode mode) => Math.Clamp(
        MatchMode.MaxAscension(mode, SaveManager.Instance?.Progress?.MaxMultiplayerAscension ?? 0, SaveManager.Instance?.Progress is { } progress ? GameVersions.MaxBlitzAscension(progress) : 0),
        0, MatchPolicy.MaxAscension);

    public static RunMode GameMode => MatchMode.FromSaved(Load().GameMode, StartScreens.IsPlayable);

    public static AscensionChoice Last => Load().ToAscensionChoice();

    public static AscensionChoice PlayNow => MatchPolicy.PlayNowChoice(Last, MaxAscension);

    public static int Size => Load().Size is 2 or 3 or 4 ? Load().Size : 0;

    // Off when this game version turned voice off, so the player is matched without voice.
    public static bool Voice => Load().Voice && Features.IsOn(GameFeature.Voice);

    public static void Remember(AscensionChoice choice)
    {
        MatchChoiceSettings settings = Load();
        settings.Mode = choice.Mode == AscensionMode.Choose ? "choose" : "random";
        settings.Chosen = choice.Mode == AscensionMode.Choose ? (choice.Chosen ?? []).Distinct().Order().ToList() : new List<int>();
        Save(settings);
    }

    public static void RememberSize(int size)
    {
        MatchChoiceSettings settings = Load();
        settings.Size = size is 2 or 3 or 4 ? size : 0;
        Save(settings);
    }

    public static void RememberGameMode(RunMode mode)
    {
        MatchChoiceSettings settings = Load();
        settings.GameMode = MatchMode.LobbyValue(mode);
        Save(settings);
    }

    public static void RememberVoice(bool voice)
    {
        MatchChoiceSettings settings = Load();
        settings.Voice = voice;
        Save(settings);
    }

    private static void Save(MatchChoiceSettings settings)
    {
        try
        {
            SaveTo(FilePath(), settings, MainFile.Logger.Warn);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"could not save the match options: {e.Message}");
        }
    }

    private static MatchChoiceSettings Load()
    {
        if (_settings != null)
        {
            return _settings;
        }
        string? path = null;
        try
        {
            path = FilePath();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"could not read the match options: {e.Message}");
        }
        _settings = LoadFrom(path, MainFile.Logger.Warn);
        return _settings;
    }

    private static string FilePath() =>
        Path.Combine(ProjectSettings.GlobalizePath(UserDataPathProvider.GetAccountScopedBasePath("modded")), FileName);
}
