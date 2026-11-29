using System.Collections.Generic;
using SteamKit2;

namespace QuickMatch.SteamKit;

/// <summary>
/// What we set on a lobby we own. Steam replaces type, size and every data value of a lobby in one
/// request, so each change sends the whole of it again.
/// </summary>
internal sealed class OwnedLobby
{
    private readonly object _lock = new();
    private readonly Dictionary<string, string> _data = new();
    private ELobbyType _type;
    private ELobbyType? _typeBeforeClosing;
    private bool _dirty;
    private bool _sending;

    public OwnedLobby(ELobbyType type, int maxMembers)
    {
        _type = type;
        MaxMembers = maxMembers;
    }

    public int MaxMembers { get; }

    /// <summary>Marks state dirty and returns true when the caller should start the send loop.</summary>
    public bool MarkDirty()
    {
        lock (_lock)
        {
            _dirty = true;
            if (_sending)
            {
                return false;
            }
            _sending = true;
            return true;
        }
    }

    public (ELobbyType Type, Dictionary<string, string> Data) TakeSnapshot()
    {
        lock (_lock)
        {
            _dirty = false;
            return (_type, new Dictionary<string, string>(_data));
        }
    }

    /// <summary>Returns true to send another pass if changes arrived while the last send was in flight.</summary>
    public bool ContinueSend()
    {
        lock (_lock)
        {
            if (_dirty)
            {
                return true;
            }
            _sending = false;
            return false;
        }
    }

    public void EndSend()
    {
        lock (_lock)
        {
            _dirty = false;
            _sending = false;
        }
    }

    public void Set(string key, string value)
    {
        lock (_lock)
        {
            _data[key] = value;
        }
    }

    public bool Delete(string key)
    {
        lock (_lock)
        {
            return _data.Remove(key);
        }
    }

    public string Get(string key)
    {
        lock (_lock)
        {
            return _data.TryGetValue(key, out string? value) ? value : "";
        }
    }

    public void SetType(ELobbyType type)
    {
        lock (_lock)
        {
            if (_typeBeforeClosing.HasValue)
            {
                // Closed for joining: the new type applies when it opens again.
                _typeBeforeClosing = type;
            }
            else
            {
                _type = type;
            }
        }
    }

    /// <summary>
    /// Steam has no joinable switch on this connection, so a closed lobby is made private (entered by
    /// invitation only) and gets its type back when opened.
    /// </summary>
    public void SetJoinable(bool joinable)
    {
        lock (_lock)
        {
            if (!joinable && !_typeBeforeClosing.HasValue)
            {
                _typeBeforeClosing = _type;
                _type = ELobbyType.Private;
            }
            else if (joinable && _typeBeforeClosing is ELobbyType type)
            {
                _type = type;
                _typeBeforeClosing = null;
            }
        }
    }

    public (ELobbyType Type, Dictionary<string, string> Data) Snapshot()
    {
        lock (_lock)
        {
            return (_type, new Dictionary<string, string>(_data));
        }
    }
}
