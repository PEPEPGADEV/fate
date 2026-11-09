using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Net
{
    /// <summary>InputPacket bytes: the newest unacked input frames.</summary>
    public struct InputBroadcast : IBroadcast
    {
        public byte[] Frames;
    }

    /// <summary>One SnapshotChunks chunk of the full state, with this client's ack and unit.</summary>
    public struct SnapshotBroadcast : IBroadcast
    {
        public byte[] Chunk;
        public uint Ack;
        public int OwnUnit;
    }

    // FishNet only carries bytes and ticks; all game logic is in Core. Both directions use the unreliable
    // channel: a lost snapshot is replaced by the next one, a lost input frame comes again with the next packet.
    // Server: applies one input frame per player per tick, steps the world, sends every client the
    // full state plus that client's last applied input. Client: ClientPrediction does the rest.
    // Before the view: the interpolation clock advances once per frame here, then UnitViews draws from it.
    [DefaultExecutionOrder(-100)]
    public sealed class GameNet : MonoBehaviour
    {
        sealed class Player
        {
            public NetworkConnection Connection;
            public Unit Unit;
            public readonly ServerInputQueue Inputs = new ServerInputQueue();
        }

        [SerializeField] NetworkManager network;

        readonly List<Player> players = new List<Player>();
        readonly MemoryStream stateBuffer = new MemoryStream();
        readonly List<InputFrame> receivedFrames = new List<InputFrame>();
        // FishNet's packet and broadcast headers plus the broadcast's own length, ack and unit fields, with room to spare.
        const int BroadcastOverhead = 64;
        SnapshotAssembler snapshots;
        Simulation server;
        Order queuedOrder;

        public NetworkManager Network => network;
        /// <summary>Client mirror with the own unit predicted; null while not connected.</summary>
        public ClientPrediction Client { get; private set; }

        /// <summary>Server-side WTF mode (no cooldowns), while hosting; clients get it in the snapshot.</summary>
        public bool Wtf
        {
            get => server != null && server.Wtf;
            set { if (server != null) server.Wtf = value; }
        }
        /// <summary>Slow-motion preview is allowed only for a local host alone in its match.</summary>
        public bool CanPreview => network != null && network.IsHostStarted && network.ServerManager.Clients.Count == 1;

        /// <summary>
        /// Slow-motion preview: Unity time and the FishNet tick slow together, so simulation steps and
        /// effect motion keep their ratio. Falls back to 1 as soon as <see cref="CanPreview"/> ends.
        /// </summary>
        // shortcut: local host only; synchronize the rate with clients before multiplayer previews.
        public float PreviewSpeed
        {
            get => previewSpeed;
            set
            {
                previewSpeed = value;
                Time.timeScale = value;
                if (network != null) network.TimeManager.SetTickRate((ushort)Mathf.RoundToInt(Simulation.TickRate * value));
            }
        }
        float previewSpeed = 1f;

        void Update()
        {
            if (previewSpeed != 1f && !CanPreview) PreviewSpeed = 1f;
            Client?.Remote.Advance(Time.realtimeSinceStartupAsDouble);
        }

        void OnDisable()
        {
            if (previewSpeed != 1f) PreviewSpeed = 1f;
        }

        /// <summary>Raised after the client mirror advanced one tick.</summary>
        public event Action ClientTicked;
        /// <summary>Raised after a server snapshot was applied to the client mirror.</summary>
        public event Action SnapshotApplied;

        /// <summary>The order goes out with the next tick; a later call in the same tick replaces it.</summary>
        public void QueueOrder(Order order) => queuedOrder = order;

        void Awake()
        {
            if (network == null) network = FindFirstObjectByType<NetworkManager>();
            LoadHeroData();
        }

        /// <summary>The addon's npc KV copied under Resources/npc (server and client read the same build's copy).</summary>
        static void LoadHeroData()
        {
            foreach (var path in new[] { "npc/heroes/ikki/ikki.kv", "npc/heroes/ikki/ikki_abilities.kv" })
            {
                var text = Resources.Load<TextAsset>(path);
                if (text == null) throw new InvalidOperationException($"Hero data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
        }

        // Start, not OnEnable: NetworkManager creates its sub-managers in its own Awake.
        void Start()
        {
            network.TimeManager.SetTickRate(Simulation.TickRate);
            network.ServerManager.OnServerConnectionState += OnServerState;
            network.ServerManager.OnRemoteConnectionState += OnRemoteState;
            network.ClientManager.OnClientConnectionState += OnClientState;
            network.ServerManager.RegisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.RegisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            network.TimeManager.OnTick += OnTick;
        }

        void OnDestroy()
        {
            if (network == null) return;
            network.ServerManager.OnServerConnectionState -= OnServerState;
            network.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            network.ClientManager.OnClientConnectionState -= OnClientState;
            network.ServerManager.UnregisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.UnregisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            network.TimeManager.OnTick -= OnTick;
        }

        void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started) server = new Simulation();
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                server = null;
                players.Clear();
            }
        }

        void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (server == null) return;
            if (args.ConnectionState == RemoteConnectionState.Started)
            {
                // shortcut: free-for-all, one team per player, spawned in a row; real spawns come with rounds.
                int index = server.Units.Count;
                // shortcut: everyone plays Ikki until hero selection exists; move speed is the old prototype's 300.
                float health = Kv1.Float(HeroData.Hero(Loadouts.IkkiHero), "StatusHealth");
                var unit = server.Spawn(index, new Vec2(-300f + 300f * index, 0f), health, 300f, Loadouts.Ikki);
                players.Add(new Player { Connection = conn, Unit = unit });
            }
            else if (args.ConnectionState == RemoteConnectionState.Stopped)
            {
                // shortcut: the unit of a player who left stays in the world, idle.
                players.RemoveAll(p => p.Connection == conn);
            }
        }

        void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                Client = new ClientPrediction();
                snapshots = new SnapshotAssembler();
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped) Client = null;
        }

        void OnInput(NetworkConnection conn, InputBroadcast msg, Channel channel)
        {
            var player = players.Find(p => p.Connection == conn);
            // Frames already queued are skipped by seq; order kind, numbers and the view tick are validated by Simulation.Apply.
            if (player == null || !InputPacket.TryRead(msg.Frames, receivedFrames)) return;
            foreach (var frame in receivedFrames) player.Inputs.Enqueue(frame);
        }

        void OnSnapshot(SnapshotBroadcast msg, Channel channel)
        {
            if (Client == null) return;
            var state = snapshots.Add(msg.Chunk);
            if (state != null && Client.OnSnapshot(state, msg.Ack, msg.OwnUnit, Time.realtimeSinceStartupAsDouble))
                SnapshotApplied?.Invoke();
        }

        void OnTick()
        {
            if (server != null) ServerTick();
            if (Client != null && network.ClientManager.Started) ClientTick();
        }

        void ServerTick()
        {
            foreach (var p in players) p.Inputs.ApplyTick(server, p.Unit);
            server.Step();
            if (server.Tick % SnapshotChunks.TicksPerSnapshot != 0) return;

            stateBuffer.SetLength(0);
            using (var writer = new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true))
                server.WriteState(writer);
            // Each chunk must fit one unreliable packet: FishNet sends a larger message split on the reliable channel.
            var chunks = SnapshotChunks.Split(stateBuffer.ToArray(), network.TransportManager.GetLowestMTU((byte)Channel.Unreliable) - BroadcastOverhead);

            // shortcut: the full state every tick (~310 bytes per hero, 2 chunks from 4 heroes); deltas or 30 Hz
            // snapshots if the host's upload is short (6 heroes: ~0.6 MB/s).
            foreach (var p in players)
            {
                // FishNet authenticates a connection a moment after it starts; until then it cannot receive.
                if (!p.Connection.IsAuthenticated) continue;
                foreach (var chunk in chunks)
                    network.ServerManager.Broadcast(p.Connection, new SnapshotBroadcast { Chunk = chunk, Ack = p.Inputs.LastApplied, OwnUnit = p.Unit.Id },
                        channel: Channel.Unreliable);
            }
        }

        void ClientTick()
        {
            Client.Tick(queuedOrder);
            queuedOrder = Order.None;
            network.ClientManager.Broadcast(new InputBroadcast { Frames = InputPacket.Write(Client.Pending) }, Channel.Unreliable);
            ClientTicked?.Invoke();
        }
    }
}
