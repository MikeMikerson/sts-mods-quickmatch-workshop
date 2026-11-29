using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace QuickMatch.Transport;

// Checks that a client packet carries that peer's own sender ID and is not a host-only message.
internal static class HostMessageFilter
{
    public static bool IsOwnClientMessage(
        ulong peer,
        ReadOnlySpan<byte> packet,
        Func<byte, Type?> resolveMessageType,
        IReadOnlySet<Type> hostOnlyMessages)
    {
        if (packet.Length < 1)
        {
            return false;
        }
        Type? type = resolveMessageType(packet[0]);
        if (type == null)
        {
            // The game drops a type it does not know before reading anything else.
            return true;
        }
        if (packet.Length < 1 + sizeof(ulong))
        {
            return false;
        }
        return BinaryPrimitives.ReadUInt64LittleEndian(packet.Slice(1, sizeof(ulong))) == peer
            && !hostOnlyMessages.Contains(type);
    }
}
