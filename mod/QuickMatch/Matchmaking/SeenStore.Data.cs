using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuickMatch.Matchmaking;

internal sealed class SeenSettings
{
    public List<SeenPlayer> Players { get; set; } = new();
}

internal static partial class SeenStore
{
    internal static JoinLeaveRecord LoadFrom(string? path, long now, Action<string>? warn = null)
    {
        SeenSettings? settings = path != null
            ? StoreFiles.Read(path, SeenSettingsJson.Default.SeenSettings, "join-and-leave record", warn)
            : null;
        var record = new JoinLeaveRecord();
        record.Load(settings?.Players ?? []);
        record.Prune(now);
        return record;
    }

    internal static void SaveTo(string path, JoinLeaveRecord record, long now, Action<string>? warn = null)
    {
        try
        {
            record.Prune(now);
            var settings = new SeenSettings { Players = record.ToKeep(now) };
            StoreFiles.Write(path, JsonSerializer.Serialize(settings, SeenSettingsJson.Default.SeenSettings));
        }
        catch (Exception e)
        {
            warn?.Invoke($"could not save the join-and-leave record: {e.Message}");
        }
    }
}

[JsonSerializable(typeof(SeenSettings))]
internal sealed partial class SeenSettingsJson : JsonSerializerContext;
