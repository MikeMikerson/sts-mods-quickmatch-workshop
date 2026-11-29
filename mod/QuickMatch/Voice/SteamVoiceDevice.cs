using System;
using MegaCrit.Sts2.Core.Platform.Steam;
using Steamworks;

namespace QuickMatch.Voice;

// Steam records with the microphone and noise handling chosen in its voice settings.
internal sealed class SteamVoiceDevice : IVoiceDevice
{
    // Far above what Steam holds for one player, so it only stops a read that would never fit.
    private const uint MaxCompressedBytes = 1024 * 1024;

    private byte[] _compressed = new byte[8 * 1024];
    private bool _recording;

    private SteamVoiceDevice()
    {
    }

    public static SteamVoiceDevice? TryCreate() => SteamInitializer.Initialized ? new SteamVoiceDevice() : null;

    public VoiceCaptureState CaptureState => SteamInitializer.Initialized ? VoiceCaptureState.Ready : VoiceCaptureState.Unsupported;

    public bool StartCapture()
    {
        if (!SteamInitializer.Initialized)
        {
            return false;
        }
        SteamUser.StartVoiceRecording();
        _recording = true;
        return true;
    }

    public void StopCapture()
    {
        if (_recording)
        {
            SteamUser.StopVoiceRecording();
            _recording = false;
        }
    }

    public byte[]? ReadVoice()
    {
        while (_recording && SteamUser.GetAvailableVoice(out uint available) == EVoiceResult.k_EVoiceResultOK && available > 0)
        {
            EVoiceResult result = SteamUser.GetVoice(true, _compressed, (uint)_compressed.Length, out uint written);
            if (result == EVoiceResult.k_EVoiceResultBufferTooSmall && _compressed.Length < MaxCompressedBytes)
            {
                // Steam hands over all it holds in one read, or nothing when that does not fit. Growing at least
                // twofold ends the loop even while more keeps arriving.
                _compressed = new byte[Math.Min(MaxCompressedBytes, Math.Max(available, 2 * (uint)_compressed.Length))];
                continue;
            }
            if (result != EVoiceResult.k_EVoiceResultOK || written == 0)
            {
                return null;
            }
            // More than a chunk holds is speech held back while the game stalled: dropped, so the delay does not grow.
            if (written <= VoiceFormat.MaxChunkBytes)
            {
                return _compressed.AsSpan(0, (int)written).ToArray();
            }
        }
        return null;
    }
}
