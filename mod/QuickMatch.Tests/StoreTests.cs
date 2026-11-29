using System;
using System.Collections.Generic;
using System.IO;
using QuickMatch.Matchmaking;
using QuickMatch.Voice;
using Xunit;

namespace QuickMatch.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"quickmatch-store-{Guid.NewGuid():N}");

    public StoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Voice_store_sets_aside_corrupt_json_and_returns_valid_defaults()
    {
        string path = Path.Combine(_dir, "quickmatch_voice.json");
        File.WriteAllText(path, "{ not valid json");
        var warnings = new List<string>();

        (VoiceSettings settings, VoiceMutes mutes) = VoiceStore.LoadFrom(path, warnings.Add);

        Assert.NotNull(settings);
        Assert.NotNull(mutes);
        Assert.NotNull(settings.Muted);
        Assert.NotNull(settings.Heard);
        Assert.NotNull(settings.Volumes);
        Assert.NotNull(settings.Names);
        Assert.False(File.Exists(path));
        Assert.Equal("{ not valid json", File.ReadAllText(path + ".unreadable"));
        Assert.NotEmpty(warnings);
    }

    [Fact]
    public void Voice_store_guards_explicit_null_properties_and_clamps_ranges()
    {
        string path = Path.Combine(_dir, "quickmatch_voice.json");
        File.WriteAllText(path, """
            {
              "Hearing": false,
              "Sensitivity": 4.2,
              "Volume": -0.5,
              "StrangersStartMuted": true,
              "Muted": null,
              "Heard": null,
              "Volumes": null,
              "Names": null
            }
            """);

        (VoiceSettings settings, VoiceMutes mutes) = VoiceStore.LoadFrom(path);

        Assert.False(settings.Hearing);
        Assert.Equal(1.0, settings.Sensitivity);
        Assert.Equal(0f, settings.Volume);
        Assert.True(mutes.StrangersStartMuted);
        Assert.NotNull(settings.Muted);
        Assert.NotNull(settings.Heard);
        Assert.NotNull(settings.Volumes);
        Assert.NotNull(settings.Names);
        Assert.Empty(mutes.Muted);
        Assert.Empty(mutes.Heard);
        Assert.Empty(mutes.Volumes);
    }

    [Fact]
    public void Voice_store_handles_json_null_literal_and_round_trips_atomically()
    {
        string path = Path.Combine(_dir, "quickmatch_voice.json");
        File.WriteAllText(path, "null");

        (VoiceSettings settings, VoiceMutes mutes) = VoiceStore.LoadFrom(path);
        mutes.Mute(101);
        mutes.SetVolume(101, 0.5f);
        settings.Names[101] = "Alice";
        settings.Names[999] = "Gone";
        VoiceStore.SaveTo(path, settings, mutes);

        Assert.False(File.Exists(path + ".tmp"));
        (VoiceSettings reloaded, VoiceMutes reloadedMutes) = VoiceStore.LoadFrom(path);
        Assert.Contains(101UL, reloadedMutes.Muted);
        Assert.Equal(0.5f, reloadedMutes.VolumeOf(101));
        Assert.Equal("Alice", reloaded.Names[101]);
        Assert.False(reloaded.Names.ContainsKey(999));
    }

    [Fact]
    public void Match_choice_sets_aside_corrupt_json_and_returns_defaults()
    {
        string path = Path.Combine(_dir, "quickmatch_match.json");
        File.WriteAllText(path, "[broken");
        var warnings = new List<string>();

        MatchChoiceSettings settings = MatchChoice.LoadFrom(path, warnings.Add);

        Assert.Equal(AscensionChoice.Random, settings.ToAscensionChoice());
        Assert.False(settings.Voice);
        Assert.Equal(0, settings.Size);
        Assert.False(File.Exists(path));
        Assert.Equal("[broken", File.ReadAllText(path + ".unreadable"));
        Assert.NotEmpty(warnings);
    }

    [Fact]
    public void Match_choice_guards_explicit_null_mode_and_chosen()
    {
        string path = Path.Combine(_dir, "quickmatch_match.json");
        File.WriteAllText(path, """{"Mode":"choose","Chosen":null,"Size":3,"Voice":true}""");

        MatchChoiceSettings settings = MatchChoice.LoadFrom(path);

        Assert.NotNull(settings.Chosen);
        Assert.Equal(AscensionChoice.Random, settings.ToAscensionChoice());
        Assert.Equal(3, settings.Size);
        Assert.True(settings.Voice);

        File.WriteAllText(path, """{"Mode":null,"Chosen":null}""");
        MatchChoiceSettings nullMode = MatchChoice.LoadFrom(path);
        Assert.Equal("random", nullMode.Mode);
        Assert.NotNull(nullMode.Chosen);
        Assert.Equal(AscensionChoice.Random, nullMode.ToAscensionChoice());
    }

    [Fact]
    public void Match_choice_round_trips_atomically()
    {
        string path = Path.Combine(_dir, "quickmatch_match.json");
        var saved = new MatchChoiceSettings { Mode = "choose", Chosen = [2, 5], Size = 4, Voice = true, GameMode = "blitz" };

        MatchChoice.SaveTo(path, saved);

        Assert.False(File.Exists(path + ".tmp"));
        MatchChoiceSettings reloaded = MatchChoice.LoadFrom(path);
        AscensionChoice choice = reloaded.ToAscensionChoice();
        Assert.Equal(AscensionMode.Choose, choice.Mode);
        Assert.Equal([2, 5], choice.Chosen);
        Assert.Equal(4, reloaded.Size);
        Assert.True(reloaded.Voice);
        Assert.Equal("blitz", reloaded.GameMode);
    }

    [Fact]
    public void Seen_store_sets_aside_corrupt_json_and_handles_null_players_or_entries()
    {
        string path = Path.Combine(_dir, "quickmatch_seen.json");
        File.WriteAllText(path, "{corrupt");
        var warnings = new List<string>();

        JoinLeaveRecord corrupt = SeenStore.LoadFrom(path, 1_000, warnings.Add);
        Assert.Null(corrupt.RefusedUntil(42, 1_000));
        Assert.False(File.Exists(path));
        Assert.Equal("{corrupt", File.ReadAllText(path + ".unreadable"));
        Assert.NotEmpty(warnings);

        File.WriteAllText(path, """{"Players":null}""");
        JoinLeaveRecord nullList = SeenStore.LoadFrom(path, 1_000);
        Assert.Null(nullList.RefusedUntil(42, 1_000));

        File.WriteAllText(path, """{"Players":[null,{"Id":42,"ShortStays":null,"Step":1,"StepAt":900,"CoolUntil":2000}]}""");
        JoinLeaveRecord withNullItem = SeenStore.LoadFrom(path, 1_000);
        Assert.Equal(2_000, withNullItem.RefusedUntil(42, 1_000));
    }

    [Fact]
    public void Seen_store_round_trips_atomically()
    {
        string path = Path.Combine(_dir, "quickmatch_seen.json");
        var record = new JoinLeaveRecord();
        record.Strike(77, 1_000);

        SeenStore.SaveTo(path, record, 1_000);

        Assert.False(File.Exists(path + ".tmp"));
        JoinLeaveRecord reloaded = SeenStore.LoadFrom(path, 1_000);
        Assert.NotNull(reloaded.RefusedUntil(77, 1_000));
    }
}
