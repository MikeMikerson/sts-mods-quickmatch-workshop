using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickMatch.Matchmaking;

namespace QuickMatch.Voice;

// Kept on this device for the signed-in Steam account.
internal sealed class VoiceSettings
{
    public bool Hearing { get; set; } = true;
    public double Sensitivity { get; set; } = 0.5;
    public float Volume { get; set; } = 1f;
    public bool StrangersStartMuted { get; set; }
    public List<ulong> Muted { get; set; } = new();
    public List<ulong> Heard { get; set; } = new();
    public Dictionary<ulong, float> Volumes { get; set; } = new();
    // For the muted list once those players have left the match.
    public Dictionary<ulong, string> Names { get; set; } = new();

    public void Normalize()
    {
        Sensitivity = double.IsNaN(Sensitivity) ? 0.5 : Math.Clamp(Sensitivity, 0, 1);
        Volume = float.IsNaN(Volume) ? 1f : Math.Clamp(Volume, 0f, 1f);
        Muted ??= new();
        Heard ??= new();
        Volumes ??= new();
        Names ??= new();
    }
}

internal static partial class VoiceStore
{
    internal static (VoiceSettings Settings, VoiceMutes Mutes) LoadFrom(string? path, Action<string>? warn = null)
    {
        VoiceSettings settings = (path != null
            ? StoreFiles.Read(path, VoiceSettingsJson.Default.VoiceSettings, "voice settings", warn)
            : null) ?? new VoiceSettings();
        settings.Normalize();
        var mutes = new VoiceMutes { StrangersStartMuted = settings.StrangersStartMuted };
        mutes.Load(settings.Muted, settings.Heard, settings.Volumes);
        return (settings, mutes);
    }

    internal static void SaveTo(string path, VoiceSettings settings, VoiceMutes mutes, Action<string>? warn = null)
    {
        settings.Normalize();
        settings.Muted = mutes.Muted.ToList();
        settings.Heard = mutes.Heard.ToList();
        settings.Volumes = mutes.Volumes.ToDictionary(v => v.Key, v => v.Value);
        settings.StrangersStartMuted = mutes.StrangersStartMuted;
        foreach (ulong gone in settings.Names.Keys.Where(id => !settings.Muted.Contains(id) && !settings.Heard.Contains(id)).ToList())
        {
            settings.Names.Remove(gone);
        }
        try
        {
            StoreFiles.Write(path, JsonSerializer.Serialize(settings, VoiceSettingsJson.Default.VoiceSettings));
        }
        catch (Exception e)
        {
            warn?.Invoke($"could not save voice settings: {e.Message}");
        }
    }
}

// Generated at build time rather than read by reflection.
[JsonSerializable(typeof(VoiceSettings))]
internal sealed partial class VoiceSettingsJson : JsonSerializerContext;
