#if !GAME_0111
using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace QuickMatch.Tests;

public class MessageBoundsTests
{
    private static readonly Lazy<GameEnv> Env = new(() => new GameEnv(Metadata("Sts2DataPath"), LoadAnywhereTests.ModDll));

    private static string Metadata(string key) =>
        typeof(MessageBoundsTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;

    [Fact]
    public void RejoinInfoRoundTripsWithinBounds()
    {
        GameEnv env = Env.Value;
        object writer = env.NewPacketWriter();
        object original = Activator.CreateInstance(env.RejoinInfoType)!;
        env.RejoinInfoType.GetField("connected")!.SetValue(original, new List<ulong> { 101, 102 });
        env.RejoinInfoType.GetField("modded")!.SetValue(original, new List<bool> { true, false });
        env.RejoinInfoType.GetField("fightAbsent")!.SetValue(original, new List<ulong> { 103 });
        env.RejoinInfoType.GetField("nextActionId")!.SetValue(original, 11u);
        env.RejoinInfoType.GetField("nextHookId")!.SetValue(original, 22u);
        env.RejoinInfoType.GetField("nextChecksumId")!.SetValue(original, 33u);
        env.RejoinInfoType.GetField("mapGenerationCount")!.SetValue(original, 4);

        env.RejoinInfoType.GetMethod("Serialize")!.Invoke(original, [writer]);
        byte[] buffer = env.GetBuffer(writer);

        object reader = env.NewPacketReader(buffer);
        object decoded = Activator.CreateInstance(env.RejoinInfoType)!;
        env.RejoinInfoType.GetMethod("Deserialize")!.Invoke(decoded, [reader]);

        Assert.Equal(new List<ulong> { 101, 102 }, env.RejoinInfoType.GetField("connected")!.GetValue(decoded));
        Assert.Equal(new List<bool> { true, false }, env.RejoinInfoType.GetField("modded")!.GetValue(decoded));
        Assert.Equal(new List<ulong> { 103 }, env.RejoinInfoType.GetField("fightAbsent")!.GetValue(decoded));
        Assert.Equal(11u, env.RejoinInfoType.GetField("nextActionId")!.GetValue(decoded));
        Assert.Equal(22u, env.RejoinInfoType.GetField("nextHookId")!.GetValue(decoded));
        Assert.Equal(33u, env.RejoinInfoType.GetField("nextChecksumId")!.GetValue(decoded));
        Assert.Equal(4, env.RejoinInfoType.GetField("mapGenerationCount")!.GetValue(decoded));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(17, 0)]
    [InlineData(int.MaxValue, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 17)]
    [InlineData(0, int.MaxValue)]
    public void RejoinInfoRejectsOutOfBoundsCounts(int connectedCount, int absentCount)
    {
        GameEnv env = Env.Value;
        object writer = env.NewPacketWriter();
        env.WriteInt(writer, connectedCount);
        if (connectedCount == 0)
        {
            env.WriteInt(writer, absentCount);
        }
        object reader = env.NewPacketReader(env.GetBuffer(writer));
        object decoded = Activator.CreateInstance(env.RejoinInfoType)!;

        var error = Assert.Throws<TargetInvocationException>(() => env.RejoinInfoType.GetMethod("Deserialize")!.Invoke(decoded, [reader]));
        Assert.IsType<InvalidDataException>(error.InnerException);
    }

    [Fact]
    public void FightAbsentRoundTripsWithinBounds()
    {
        GameEnv env = Env.Value;
        object writer = env.NewPacketWriter();
        object original = Activator.CreateInstance(env.FightAbsentType)!;
        env.FightAbsentType.GetField("players")!.SetValue(original, new List<ulong> { 201, 202 });

        env.FightAbsentType.GetMethod("Serialize")!.Invoke(original, [writer]);
        object reader = env.NewPacketReader(env.GetBuffer(writer));
        object decoded = Activator.CreateInstance(env.FightAbsentType)!;
        env.FightAbsentType.GetMethod("Deserialize")!.Invoke(decoded, [reader]);

        Assert.Equal(new List<ulong> { 201, 202 }, env.FightAbsentType.GetField("players")!.GetValue(decoded));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(17)]
    [InlineData(int.MaxValue)]
    public void FightAbsentRejectsOutOfBoundsCounts(int count)
    {
        GameEnv env = Env.Value;
        object writer = env.NewPacketWriter();
        env.WriteInt(writer, count);
        object reader = env.NewPacketReader(env.GetBuffer(writer));
        object decoded = Activator.CreateInstance(env.FightAbsentType)!;

        var error = Assert.Throws<TargetInvocationException>(() => env.FightAbsentType.GetMethod("Deserialize")!.Invoke(decoded, [reader]));
        Assert.IsType<InvalidDataException>(error.InnerException);
    }

    [Fact]
    public void ChatClientSwallowsMalformedPacketExceptionsAndKeepsDelivering()
    {
        GameEnv env = Env.Value;
        var warnings = new List<string>();
        var delivered = new List<byte[]>();
        int calls = 0;

        object handler = env.CreateProxy(env.NetClientHandlerType, (method, args) =>
        {
            if (method.Name == "OnPacketReceived")
            {
                calls++;
                if (calls <= 2)
                {
                    throw new InvalidDataException("malformed packet");
                }
                delivered.Add((byte[])args![1]!);
            }
            return null;
        });

        object backend = env.CreateProxy(env.LobbyBackendType, (method, _) =>
            method.Name == "get_LocalId" ? 76561198000000101UL : null);

        ConstructorInfo ctor = env.ChatClientType.GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            [env.NetClientHandlerType, env.LobbyBackendType, typeof(Action<string>)])!;
        object client = ctor.Invoke([handler, backend, new Action<string>(warnings.Add)]);

        MethodInfo data = env.ChatClientEventsType.GetMethod("Data")!;
        data.Invoke(client, [new byte[] { 1 }, true, (byte)0]);
        data.Invoke(client, [new byte[] { 2 }, true, (byte)0]);
        data.Invoke(client, [new byte[] { 3 }, true, (byte)0]);

        Assert.Single(warnings);
        Assert.Single(delivered);
        Assert.Equal(new byte[] { 3 }, delivered[0]);
    }

    public class CallbackProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>? OnInvoke { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            OnInvoke?.Invoke(targetMethod!, args);
    }

    private sealed class GameEnv
    {
        private readonly GameContext _context;
        private readonly Assembly _game;
        private readonly Assembly _mod;

        public GameEnv(string dataPath, string modDll)
        {
            _context = new GameContext(dataPath);
            _mod = _context.LoadFromAssemblyPath(modDll);
            _game = _context.LoadFromAssemblyPath(Path.Combine(dataPath, "sts2.dll"));
        }

        public Type RejoinInfoType => _mod.GetType("QuickMatch.Matchmaking.QuickMatchRejoinInfoMessage", throwOnError: true)!;

        public Type FightAbsentType => _mod.GetType("QuickMatch.Matchmaking.QuickMatchFightAbsentMessage", throwOnError: true)!;

        public Type ChatClientType => _mod.GetType("QuickMatch.Transport.ChatClient", throwOnError: true)!;

        public Type ChatClientEventsType => _mod.GetType("QuickMatch.Transport.IChatClientEvents", throwOnError: true)!;

        public Type LobbyBackendType => _mod.GetType("QuickMatch.Lobby.ILobbyBackend", throwOnError: true)!;

        public Type NetClientHandlerType => _game.GetType("MegaCrit.Sts2.Core.Multiplayer.Transport.INetClientHandler", throwOnError: true)!;

        public object NewPacketWriter() =>
            Activator.CreateInstance(_game.GetType("MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketWriter", throwOnError: true)!)!;

        public object NewPacketReader(byte[] buffer)
        {
            Type type = _game.GetType("MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketReader", throwOnError: true)!;
            object reader = Activator.CreateInstance(type)!;
            type.GetMethod("Reset")!.Invoke(reader, [buffer]);
            return reader;
        }

        public void WriteInt(object writer, int value) =>
            writer.GetType().GetMethod("WriteInt", [typeof(int), typeof(int)])!.Invoke(writer, [value, 32]);

        public byte[] GetBuffer(object writer) => (byte[])writer.GetType().GetProperty("Buffer")!.GetValue(writer)!;

        public object CreateProxy(Type interfaceType, Func<MethodInfo, object?[]?, object?> onInvoke)
        {
            MethodInfo create = typeof(DispatchProxy).GetMethod(nameof(DispatchProxy.Create), Type.EmptyTypes)!.MakeGenericMethod(interfaceType, typeof(CallbackProxy));
            object proxy = create.Invoke(null, null)!;
            ((CallbackProxy)proxy).OnInvoke = onInvoke;
            return proxy;
        }
    }

    private sealed class GameContext(string dataPath) : AssemblyLoadContext(isCollectible: false)
    {
        protected override Assembly? Load(AssemblyName name)
        {
            string path = Path.Combine(dataPath, name.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
#endif
