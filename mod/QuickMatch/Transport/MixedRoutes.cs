using System.Collections.Generic;
using System.Linq;

namespace QuickMatch.Transport;

/// <summary>The game's own Steam sockets host as <see cref="MixedRoutes"/> drives it; tests stand in for Steamworks here.</summary>
internal interface ISocketsHost
{
    IEnumerable<ulong> Peers { get; }

    void Send(ulong peer, byte[] bytes, int length, bool reliable, int channel);

    void Disconnect(ulong peer, ushort reason, bool now);

    void Update();
}

/// <summary>
/// The traffic of a host that takes both connections (<see cref="MixedHost"/>): each client stays on
/// the one it connected over, the game's Steam sockets or lobby chat, and a message to everyone goes
/// to each client once, over its own connection.
/// </summary>
internal sealed class MixedRoutes
{
    private readonly ISocketsHost _sockets;
    private readonly ChatHostCore _chat;

    public MixedRoutes(ISocketsHost sockets, ChatHostCore chat)
    {
        _sockets = sockets;
        _chat = chat;
        _chat.IsConnectedElsewhere = peer => _sockets.Peers.Contains(peer);
    }

    public IEnumerable<ulong> Peers => _sockets.Peers.Where(p => !IsChatPeer(p)).Concat(_chat.Peers);

    public bool IsChatPeer(ulong peer) => _chat.Peers.Contains(peer);

    public bool Has(ulong peer) => IsChatPeer(peer) || _sockets.Peers.Contains(peer);

    public void Send(ulong peer, byte[] bytes, int length, bool reliable, int channel)
    {
        if (IsChatPeer(peer))
        {
            _chat.Send(peer, bytes, length, reliable, (byte)channel);
        }
        else
        {
            _sockets.Send(peer, bytes, length, reliable, channel);
        }
    }

    public void SendAll(byte[] bytes, int length, bool reliable, int channel)
    {
        foreach (ulong peer in _sockets.Peers.Where(p => !IsChatPeer(p)).ToList())
        {
            _sockets.Send(peer, bytes, length, reliable, channel);
        }
        foreach (ulong peer in _chat.Peers.ToList())
        {
            _chat.Send(peer, bytes, length, reliable, (byte)channel);
        }
    }

    public void Disconnect(ulong peer, ushort reason, bool now)
    {
        if (IsChatPeer(peer))
        {
            _chat.Disconnect(peer, reason);
        }
        else
        {
            _sockets.Disconnect(peer, reason, now);
        }
    }

    public void Update()
    {
        _sockets.Update();
        _chat.Update();
    }
}
