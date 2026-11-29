using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickMatch.Matchmaking;

internal sealed class MatchChoiceSettings
{
    // "random" or "choose"; anything else is read as random.
    public string Mode { get; set; } = "random";
    public List<int> Chosen { get; set; } = new();
    // 2, 3 or 4, or 0 for Any (also when the file has none).
    public int Size { get; set; }
    // Off for a player who never chose, so nobody lands in a voice pool unasked.
    public bool Voice { get; set; }
    // A lobby value of MatchMode; none means Standard.
    public string? GameMode { get; set; }

    public void Normalize()
    {
        Mode ??= "random";
        Chosen ??= new();
    }

    public AscensionChoice ToAscensionChoice() => Mode switch
    {
        "choose" when Chosen is { Count: > 0 } => new AscensionChoice(AscensionMode.Choose, Chosen.ToList()),
        _ => AscensionChoice.Random,
    };
}

internal static partial class MatchChoice
{
    internal static MatchChoiceSettings LoadFrom(string? path, Action<string>? warn = null)
    {
        MatchChoiceSettings settings = (path != null
            ? StoreFiles.Read(path, MatchChoiceJson.Default.MatchChoiceSettings, "match options", warn)
            : null) ?? new MatchChoiceSettings();
        settings.Normalize();
        return settings;
    }

    internal static void SaveTo(string path, MatchChoiceSettings settings, Action<string>? warn = null)
    {
        try
        {
            StoreFiles.Write(path, JsonSerializer.Serialize(settings, MatchChoiceJson.Default.MatchChoiceSettings));
        }
        catch (Exception e)
        {
            warn?.Invoke($"could not save the match options: {e.Message}");
        }
    }
}

[JsonSerializable(typeof(MatchChoiceSettings))]
internal sealed partial class MatchChoiceJson : JsonSerializerContext;
