using System.Buffers.Binary;
using Mono.Cecil;
using Mono.Cecil.Cil;
using QuickMatch.Transport;
using Xunit;

namespace QuickMatch.Tests;

public class HostMessageTests
{
    private sealed class AllowedClientMessage;
    private sealed class BlockedHostMessage;

    private static readonly Dictionary<byte, Type> Types = new()
    {
        [1] = typeof(AllowedClientMessage),
        [2] = typeof(BlockedHostMessage),
    };

    private static readonly HashSet<Type> HostOnly = [typeof(BlockedHostMessage)];

    private static Type? Resolve(byte id) => Types.GetValueOrDefault(id);

    private static byte[] Packet(byte messageId, ulong sender, byte[]? payload = null)
    {
        int extra = payload?.Length ?? 0;
        byte[] packet = new byte[1 + sizeof(ulong) + extra];
        packet[0] = messageId;
        BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(1, sizeof(ulong)), sender);
        if (payload != null)
        {
            payload.CopyTo(packet, 1 + sizeof(ulong));
        }
        return packet;
    }

    [Fact]
    public void ClientMessageWithOwnSenderIdIsAccepted()
    {
        Assert.True(HostMessageFilter.IsOwnClientMessage(42, Packet(1, 42, [0xAA, 0xBB]), Resolve, HostOnly));
    }

    [Fact]
    public void ClientMessageWithSpoofedSenderIdIsRejected()
    {
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, Packet(1, 99), Resolve, HostOnly));
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, Packet(1, 0), Resolve, HostOnly));
    }

    [Fact]
    public void HostOnlyMessageFromClientIsRejectedEvenWithOwnSenderId()
    {
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, Packet(2, 42), Resolve, HostOnly));
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, Packet(2, 99), Resolve, HostOnly));
    }

    [Fact]
    public void EmptyAndTruncatedPacketsAreRejected()
    {
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, [], Resolve, HostOnly));
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, [1], Resolve, HostOnly));
        Assert.False(HostMessageFilter.IsOwnClientMessage(42, new byte[8] { 1, 42, 0, 0, 0, 0, 0, 0 }, Resolve, HostOnly));
    }

    [Fact]
    public void UnknownMessageIdPassesThroughForTheGameToDrop()
    {
        Assert.True(HostMessageFilter.IsOwnClientMessage(42, [200], Resolve, HostOnly));
    }

    [Fact]
    public void BuiltHostServiceBlocksAllHostOnlyGameMessages()
    {
        using AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(LoadAnywhereTests.ModDll);
        TypeDefinition hostService = mod.MainModule.GetType("QuickMatch.Transport.QuickMatchHostService");
        MethodDefinition cctor = hostService.Methods.Single(m => m.Name == ".cctor");
        HashSet<string> blocked = cctor.Body.Instructions
            .Where(i => i.OpCode == OpCodes.Ldtoken && i.Operand is TypeReference)
            .Select(i => ((TypeReference)i.Operand).FullName)
            .ToHashSet(StringComparer.Ordinal);

        string[] required =
        [
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.PlayerLeftMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.PlayerJoinedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.PlayerRejoinedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.PlayerReconnectedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Game.RunAbandonedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyAscensionChangedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbySeedChangedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyModifiersChangedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyBeginRunMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyBeginLoadedRunMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Game.ActionEnqueuedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Game.HookActionEnqueuedMessage",
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Game.ResumeActionAfterPlayerChoiceMessage",
#if !GAME_0111
            "MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyGameModeChangedMessage",
#endif
        ];

        foreach (string messageType in required)
        {
            Assert.Contains(messageType, blocked);
        }
    }
}
