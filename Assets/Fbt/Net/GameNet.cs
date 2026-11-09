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
    public struct InputBroadcast : IBroadcast
    {
        public uint Seq;
        public byte Kind;
        public float X;
        public float Y;
        public int Ability;
    }

    public struct SnapshotBroadcast : IBroadcast
    {
        public byte[] State;
        public uint Ack;
        public int OwnUnit;
    }

    // FishNet only carries bytes and ticks; all game logic is in Core.
    // Server: applies one input frame per player per tick, steps the world, sends every client the
    // full state plus that client's last applied input. Client: ClientPrediction does the rest.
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
            if (args.ConnectionState == LocalConnectionState.Started) Client = new ClientPrediction();
            else if (args.ConnectionState == LocalConnectionState.Stopped) Client = null;
        }

        void OnInput(NetworkConnection conn, InputBroadcast msg, Channel channel)
        {
            var player = players.Find(p => p.Connection == conn);
            // Order kind and numbers are validated by Simulation.Apply.
            player?.Inputs.Enqueue(new InputFrame(msg.Seq, new Order((OrderKind)msg.Kind, new Vec2(msg.X, msg.Y), msg.Ability)));
        }

        void OnSnapshot(SnapshotBroadcast msg, Channel channel)
        {
            if (Client == null) return;
            Client.OnSnapshot(msg.State, msg.Ack, msg.OwnUnit);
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

            stateBuffer.SetLength(0);
            using (var writer = new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true))
                server.WriteState(writer);
            var state = stateBuffer.ToArray();

            // shortcut: full state on the reliable channel every tick; fine for a few heroes on LAN/VPN.
            // Move to unreliable latest-wins snapshots (or deltas) if it lags on real connections.
            foreach (var p in players)
            {
                // FishNet authenticates a connection a moment after it starts; until then it cannot receive.
                if (!p.Connection.IsAuthenticated) continue;
                var msg = new SnapshotBroadcast { State = state, Ack = p.Inputs.LastApplied, OwnUnit = p.Unit.Id };
                network.ServerManager.Broadcast(p.Connection, msg);
            }
        }

        void ClientTick()
        {
            var frame = Client.Tick(queuedOrder);
            queuedOrder = Order.None;
            network.ClientManager.Broadcast(new InputBroadcast
            {
                Seq = frame.Seq,
                Kind = (byte)frame.Order.Kind,
                X = frame.Order.Point.X,
                Y = frame.Order.Point.Y,
                Ability = frame.Order.AbilityIndex,
            });
            ClientTicked?.Invoke();
        }
    }
}
