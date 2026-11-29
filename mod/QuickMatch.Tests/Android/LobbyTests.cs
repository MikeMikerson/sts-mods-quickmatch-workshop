using QuickMatch.Lobby;
using QuickMatch.Platforms.Android;
using QuickMatch.SteamKit;
using SteamKit2;
using SteamKit2.Internal;
using Xunit;

namespace QuickMatch.Tests.Android;

/// <summary>The SteamKit2 lobby code, offline: Steam's own message classes, no connection.</summary>
public class LobbyTests
{
    private const uint Game = 2868840;
    private const ulong Lobby = 109775242500000001;
    private const ulong Sender = 76561198000000001;

    [Fact]
    public void ChatAndMembersAreReadForOurAppOnly()
    {
        var handler = new LobbyMessageHandler(Game);
        var chats = new List<(ulong, ulong, byte[])>();
        var joined = new List<(ulong, ulong)>();
        var left = new List<(ulong, ulong)>();
        handler.ChatReceived += (lobby, sender, data) => chats.Add((lobby, sender, data));
        handler.MemberJoined += (lobby, member) => joined.Add((lobby, member));
        handler.MemberLeft += (lobby, member) => left.Add((lobby, member));

        foreach (uint app in new[] { Game, 480u })
        {
            handler.HandleMsg(Packet(EMsg.ClientMMSLobbyChatMsg, new ClientMsgProtobuf<CMsgClientMMSLobbyChatMsg>(EMsg.ClientMMSLobbyChatMsg)
            {
                Body = { app_id = app, steam_id_lobby = Lobby, steam_id_sender = Sender, lobby_message = [7, 8, 9] },
            }));
            handler.HandleMsg(Packet(EMsg.ClientMMSUserJoinedLobby, new ClientMsgProtobuf<CMsgClientMMSUserJoinedLobby>(EMsg.ClientMMSUserJoinedLobby)
            {
                Body = { app_id = app, steam_id_lobby = Lobby, steam_id_user = Sender, persona_name = "Desk" },
            }));
            handler.HandleMsg(Packet(EMsg.ClientMMSUserLeftLobby, new ClientMsgProtobuf<CMsgClientMMSUserLeftLobby>(EMsg.ClientMMSUserLeftLobby)
            {
                Body = { app_id = app, steam_id_lobby = Lobby, steam_id_user = Sender },
            }));
        }

        (ulong chatLobby, ulong chatSender, byte[] chatData) = Assert.Single(chats);
        Assert.Equal((Lobby, Sender), (chatLobby, chatSender));
        Assert.Equal(new byte[] { 7, 8, 9 }, chatData);
        Assert.Equal(new[] { (Lobby, Sender) }, joined);
        Assert.Equal(new[] { (Lobby, Sender) }, left);
    }

    [Fact]
    public void ChatGoesToOneMemberOrToAll()
    {
        CMsgClientMMSSendLobbyChatMsg toOne = LobbyMessageHandler.BuildChat(Game, Lobby, Sender, [1, 2]).Body;
        Assert.Equal((Game, Lobby, Sender), (toOne.app_id, toOne.steam_id_lobby, toOne.steam_id_target));
        Assert.Equal(new byte[] { 1, 2 }, toOne.lobby_message);

        ClientMsgProtobuf<CMsgClientMMSSendLobbyChatMsg> toAll = LobbyMessageHandler.BuildChat(Game, Lobby, 0, [3]);
        Assert.Equal(0ul, toAll.Body.steam_id_target);
        Assert.Equal(Game, toAll.ProtoHeader.routing_appid);
    }

    [Theory]
    [InlineData(false, ELobbyDistanceFilter.Worldwide)]
    [InlineData(true, ELobbyDistanceFilter.Default)]
    public void SearchUsesQuickMatchsFilters(bool nearby, ELobbyDistanceFilter distance)
    {
        var equal = new Dictionary<string, string> { ["qm_proto"] = "3", ["qm_version"] = "v0.111.0" };
        List<SteamMatchmaking.Lobby.Filter> filters = SteamKitLobbyService.Filters(equal, 2, nearby);

        Assert.Equal(4, filters.Count);
        var strings = filters.OfType<SteamMatchmaking.Lobby.StringFilter>().ToList();
        Assert.Equal(new[] { "qm_proto=3", "qm_version=v0.111.0" }, strings.Select(f => $"{f.Key}={f.Value}"));
        Assert.All(strings, f => Assert.Equal(ELobbyComparison.Equal, f.Comparison));
        Assert.Equal(2, Assert.Single(filters.OfType<SteamMatchmaking.Lobby.SlotsAvailableFilter>()).SlotsAvailable);
        Assert.Equal(distance, Assert.Single(filters.OfType<SteamMatchmaking.Lobby.DistanceFilter>()).Value);

        Assert.Empty(SteamKitLobbyService.Filters(equal, 0, nearby).OfType<SteamMatchmaking.Lobby.SlotsAvailableFilter>());
    }

    [Fact]
    public void SteamsJoinAnswersMapToJoinResults()
    {
        Assert.Equal(LobbyJoinResult.Ok, AndroidLobbyBackend.Map((int)EChatRoomEnterResponse.Success));
        Assert.Equal(LobbyJoinResult.DoesNotExist, AndroidLobbyBackend.Map((int)EChatRoomEnterResponse.DoesntExist));
        Assert.Equal(LobbyJoinResult.Full, AndroidLobbyBackend.Map((int)EChatRoomEnterResponse.Full));
        Assert.Equal(LobbyJoinResult.Blocked, AndroidLobbyBackend.Map((int)EChatRoomEnterResponse.YouBlockedMember));
        Assert.Equal(LobbyJoinResult.RateLimited, AndroidLobbyBackend.Map(15));
        Assert.Equal(LobbyJoinResult.Error, AndroidLobbyBackend.Map((int)EChatRoomEnterResponse.Error));
    }

    /// <summary>The backend maps SteamKit2's join answers as plain ints, so it loads where SteamKit2 is absent.</summary>
    [Fact]
    public void TheJoinAnswerNumbersAreSteamKitsOwn()
    {
        foreach (var field in typeof(AndroidLobbyBackend.EnterResponse).GetFields())
        {
            if (field.Name == "RatelimitExceeded")
            {
                continue;
            }
            Assert.Equal((int)Enum.Parse<EChatRoomEnterResponse>(field.Name), (int)field.GetValue(null)!);
        }
    }

    [Fact]
    public void SearchResultsCarryTheAskedValuesAndEmptyForMissingOnes()
    {
        var found = new (ulong, int, IReadOnlyDictionary<string, string>)[] { (Lobby, 2, new Dictionary<string, string> { ["qm_size"] = "3", ["other"] = "x" }) };

        LobbyListing listing = Assert.Single(AndroidLobbyBackend.Listings(found, ["qm_size", "qm_key"]));

        Assert.Equal((Lobby, 2), (listing.Id, listing.Members));
        Assert.Equal(new Dictionary<string, string> { ["qm_size"] = "3", ["qm_key"] = "" }, listing.Data);
    }

    [Fact]
    public void AClosedLobbyIsPrivateAndGetsItsLatestTypeBack()
    {
        var owned = new OwnedLobby(ELobbyType.Public, 4);
        owned.Set("qm_size", "3");

        owned.SetJoinable(false);
        Assert.Equal(ELobbyType.Private, owned.Snapshot().Type);
        owned.SetType(ELobbyType.FriendsOnly);
        Assert.Equal(ELobbyType.Private, owned.Snapshot().Type);

        owned.SetJoinable(true);
        (ELobbyType type, Dictionary<string, string> data) = owned.Snapshot();
        Assert.Equal(ELobbyType.FriendsOnly, type);
        Assert.Equal("3", data["qm_size"]);
        Assert.True(owned.Delete("qm_size"));
        Assert.Equal("", owned.Get("qm_size"));
    }

    [Fact]
    public async Task UnavailableUntilSignedInAndRetriedAtMostEvery30Seconds()
    {
        var session = new OfflineSession();
        var log = new ListLog();
        var backend = new AndroidLobbyBackend(new SteamKitLobbyService(session, Game, log.Log), log.Log);

        Assert.False(backend.IsAvailable);
        await WaitUntil(() => log.Warnings.Count == 1);
        Assert.False(backend.IsAvailable);
        Assert.False(backend.IsAvailable);
        await Task.Delay(200);

        Assert.Equal(1, session.Connects);
        Assert.Contains("TimeoutException", Assert.Single(log.Warnings));
        Assert.Equal(0ul, backend.LocalId);
    }

    [Fact]
    public void ChatIsRefusedWhileNotConnected()
    {
        var log = new ListLog();
        var service = new SteamKitLobbyService(new OfflineSession(), Game, log.Log);

        Assert.False(service.SendChat(Lobby, [1, 2, 3], 3, 0));
        Assert.Empty(service.Members(Lobby));
        Assert.Equal(0ul, service.Owner(Lobby));
        Assert.Equal("", service.GetData(Lobby, "qm_size"));
    }

    [Fact]
    public async Task OverlappingLobbyDataChangesAreSerializedAndFinalStateWins()
    {
        var session = new OfflineSession { Connected = true };
        var log = new ListLog();
        var sends = new List<(ELobbyType Type, Dictionary<string, string> Data)>();
        var firstGate = new TaskCompletionSource<EResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondGate = new TaskCompletionSource<EResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gates = new Queue<TaskCompletionSource<EResult>>([firstGate, secondGate]);
        int inFlight = 0;
        int maxInFlight = 0;

        var service = new SteamKitLobbyService(
            session,
            Game,
            log.Log,
            dataSendDelayMs: 0,
            sendLobbyData: async (_, type, _, data) =>
            {
                int now = Interlocked.Increment(ref inFlight);
                maxInFlight = Math.Max(maxInFlight, now);
                TaskCompletionSource<EResult> gate;
                lock (sends)
                {
                    sends.Add((type, data));
                    gate = gates.Dequeue();
                }
                try
                {
                    return await gate.Task;
                }
                finally
                {
                    Interlocked.Decrement(ref inFlight);
                }
            });

        service.TrackOwned(Lobby, ELobbyType.Public, 4);
        service.SetData(Lobby, "k", "v1");
        await WaitUntil(() => { lock (sends) { return sends.Count == 1; } });

        // Queue several updates while the first RPC is still in flight.
        service.SetData(Lobby, "k", "v2");
        service.SetType(Lobby, ELobbyType.FriendsOnly);
        service.SetData(Lobby, "k", "v3");
        await Task.Delay(30);

        // No overlapping RPC starts until the first finishes.
        lock (sends)
        {
            Assert.Single(sends);
        }
        Assert.Equal(1, maxInFlight);

        firstGate.SetResult(EResult.OK);
        await WaitUntil(() => { lock (sends) { return sends.Count == 2; } });

        secondGate.SetResult(EResult.OK);
        await Task.Delay(30);

        lock (sends)
        {
            Assert.Equal(2, sends.Count);
            Assert.Equal(ELobbyType.Public, sends[0].Type);
            Assert.Equal("v1", sends[0].Data["k"]);
            Assert.Equal(ELobbyType.FriendsOnly, sends[1].Type);
            Assert.Equal("v3", sends[1].Data["k"]);
        }
        Assert.Equal(1, maxInFlight);
    }

    [Fact]
    public async Task LeavingLobbyStopsQueuedDataSend()
    {
        var session = new OfflineSession { Connected = true };
        var log = new ListLog();
        var firstGate = new TaskCompletionSource<EResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        int sendCount = 0;

        var service = new SteamKitLobbyService(
            session,
            Game,
            log.Log,
            dataSendDelayMs: 0,
            sendLobbyData: async (_, _, _, _) =>
            {
                Interlocked.Increment(ref sendCount);
                return await firstGate.Task;
            });

        service.TrackOwned(Lobby, ELobbyType.Public, 4);
        service.SetData(Lobby, "k", "v1");
        await WaitUntil(() => Volatile.Read(ref sendCount) == 1);

        service.SetData(Lobby, "k", "v2");
        service.Leave(Lobby);
        firstGate.SetResult(EResult.OK);

        await Task.Delay(40);
        Assert.Equal(1, Volatile.Read(ref sendCount));
    }

    [Fact]
    public async Task CancelledAnswerLeavesOnlyWhenConnectedAndCatchesLeaveErrors()
    {
        var session = new OfflineSession { Connected = false };
        var log = new ListLog();
        var left = new List<ulong>();
        bool throwOnLeave = false;

        var service = new SteamKitLobbyService(
            session,
            Game,
            log.Log,
            leaveLobby: lobby =>
            {
                if (throwOnLeave)
                {
                    throw new InvalidOperationException("leave failed");
                }
                lock (left)
                {
                    left.Add(lobby);
                }
            });

        // Disconnected when answer arrives: must not call LeaveLobby.
        var disconnectedAnswer = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (var cts = new CancellationTokenSource())
        {
            Task<ulong> wait = service.AnswerAsync(disconnectedAnswer.Task, id => id, cts.Token);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        }
        disconnectedAnswer.SetResult(Lobby);
        await Task.Delay(30);
        lock (left)
        {
            Assert.Empty(left);
        }

        // Connected when answer arrives: leaves the lobby.
        session.Connected = true;
        var connectedAnswer = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (var cts = new CancellationTokenSource())
        {
            Task<ulong> wait = service.AnswerAsync(connectedAnswer.Task, id => id, cts.Token);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        }
        connectedAnswer.SetResult(Lobby);
        await WaitUntil(() => { lock (left) { return left.Count == 1; } });
        Assert.Equal(Lobby, left[0]);

        // Leave throws: caught and logged instead of escaping on the thread pool.
        throwOnLeave = true;
        var throwingAnswer = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (var cts = new CancellationTokenSource())
        {
            Task<ulong> wait = service.AnswerAsync(throwingAnswer.Task, id => id, cts.Token);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        }
        throwingAnswer.SetResult(Lobby);
        await WaitUntil(() => log.Warnings.Count == 1);
        Assert.Contains("leave failed", log.Warnings[0]);
    }

    [Fact]
    public async Task CancelledAnswerObservesFaultedTaskException()
    {
        var session = new OfflineSession { Connected = true };
        var log = new ListLog();
        int leaveCalls = 0;
        var service = new SteamKitLobbyService(session, Game, log.Log, leaveLobby: _ => Interlocked.Increment(ref leaveCalls));

        string sentinel = $"fault-{Guid.NewGuid():N}";
        bool sawUnobserved = false;
        EventHandler<UnobservedTaskExceptionEventArgs> handler = (_, e) =>
        {
            if (e.Exception.ToString().Contains(sentinel, StringComparison.Ordinal))
            {
                sawUnobserved = true;
                e.SetObserved();
            }
        };
        TaskScheduler.UnobservedTaskException += handler;
        try
        {
            async Task TriggerFaultAsync()
            {
                var answer = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
                using var cts = new CancellationTokenSource();
                Task<ulong> wait = service.AnswerAsync(answer.Task, id => id, cts.Token);
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
                answer.SetException(new InvalidOperationException(sentinel));
            }

            await TriggerFaultAsync();
            await Task.Delay(50);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= handler;
        }

        Assert.False(sawUnobserved);
        Assert.Equal(0, Volatile.Read(ref leaveCalls));
        Assert.Empty(log.Warnings);
    }

    private static IPacketMsg Packet<T>(EMsg type, ClientMsgProtobuf<T> message)
        where T : ProtoBuf.IExtensible, new() => new PacketClientMsgProtobuf(type, message.Serialize());

    private static async Task WaitUntil(Func<bool> done)
    {
        for (int i = 0; i < 200 && !done(); i++)
        {
            await Task.Delay(10);
        }
        Assert.True(done());
    }

    private sealed class OfflineSession : ISteamSession
    {
        public int Connects;
        public bool Connected;

        public SteamClient Client { get; } = new();

        public bool IsConnected => Connected;

        public void Connect()
        {
            Interlocked.Increment(ref Connects);
            throw new TimeoutException("Steam connection timed out");
        }

        public void HoldOpen()
        {
        }

        public void Release()
        {
        }
    }

    private sealed class ListLog
    {
        private readonly object _lock = new();

        public ListLog()
        {
            Log = new SteamKitLog(_ => { }, Warn);
        }

        public SteamKitLog Log { get; }

        public List<string> Warnings { get; } = new();

        private void Warn(string message)
        {
            lock (_lock)
            {
                Warnings.Add(message);
            }
        }
    }
}
