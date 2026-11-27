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
    // Created by ChatGPT/Codex: a reliable, authenticated pick sent once when joining.
    public struct HeroSelectionBroadcast : IBroadcast
    {
        public string Loadout;
        public string MasterLoadout;
    }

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
            // Created by ChatGPT/Codex: local training can temporarily control a different unit.
            public Unit HomeUnit;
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
        readonly ClientOrderQueue queuedOrders = new ClientOrderQueue();
        bool hadRemotePeer;

        /// <summary>Optional map spawn resolver (team, slotIndex -> sim XY); set by MapWorld.</summary>
        public static Func<int, int, Vec2?> SpawnResolver;
        /// <summary>Optional active map navigation grid shared by server and client prediction; set by MapWorld.</summary>
        public static MapNavGrid ActiveNav { get; private set; }
        static readonly List<GameNet> instances = new List<GameNet>();

        public static void SetActiveNav(MapNavGrid nav)
        {
            ActiveNav = nav != null && nav.IsLoaded ? nav : null;
            foreach (var inst in instances) inst.ApplyActiveNav();
        }

        public static void ClearActiveNav(MapNavGrid nav)
        {
            if (nav == null || ActiveNav == nav) SetActiveNav(null);
        }

        void ApplyActiveNav()
        {
            if (server != null) server.Nav = ActiveNav;
            if (Client != null) Client.Nav = ActiveNav;
        }

        public NetworkManager Network => network;
        /// <summary>Client mirror with the own unit predicted; null while not connected.</summary>
        public ClientPrediction Client { get; private set; }
        // Created by ChatGPT/Codex: chosen locally in the lobby before authentication.
        public string SelectedHero { get; set; } = Loadouts.Ikki;
        public string SelectedMaster { get; set; } = Loadouts.Kiritsugu;

        /// <summary>Server-side WTF mode (no cooldowns), while hosting; clients get it in the snapshot.</summary>
        public bool Wtf
        {
            get => server != null && server.Wtf;
            set { if (server != null) server.Wtf = value; }
        }
        /// <summary>Slow-motion preview is allowed only for a local host that has stayed solo in its match.</summary>
        public bool CanPreview => !hadRemotePeer && network != null && network.IsHostStarted && network.ServerManager.Clients.Count == 1;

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
                // Created by ChatGPT/Codex: keep local slow motion within the supported tick-rate range.
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.1f || value > 1f)
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (value != 1f && !CanPreview) return;
                previewSpeed = value;
                Time.timeScale = value;
                if (network != null && network.TimeManager != null)
                    network.TimeManager.SetTickRate((ushort)Mathf.RoundToInt(Simulation.TickRate * value));
            }
        }
        float previewSpeed = 1f;

        void Update()
        {
            if (previewSpeed != 1f && !CanPreview) PreviewSpeed = 1f;
            // Created by ChatGPT/Codex: interpolation follows the same slowed clock as the simulation and VFX.
            Client?.Remote.Advance(Time.timeAsDouble);
            if (!CanPreview && network != null && network.IsHostStarted)
                foreach (var player in players)
                    if (player.Unit != player.HomeUnit) SwitchTestHero(player, player.HomeUnit);
        }

        // Created by ChatGPT/Codex: training operations stay inside the lone local host, never client requests.
        public bool SpawnTestEnemy(string loadout, string masterLoadout = null)
        {
            if (!CanPreview || server == null || Client?.OwnUnit == null || players.Count != 1
                || Loadouts.HeroKey(loadout) == null) return false;
            var home = players[0].HomeUnit;
            int heroCount = CountHeroes();
            var position = home.Position + new Vec2(450f, 150f * Math.Max(0, heroCount - 1));
            if (server.Nav != null && server.Nav.IsLoaded)
            {
                ushort comp = server.Nav.ComponentId(home.Position.X, home.Position.Y);
                byte zone = server.Nav.ZoneId(home.Position.X, home.Position.Y);
                position = server.Nav.NearestFreeInComponent(position, comp, zone);
            }
            string master = Loadouts.IsMaster(masterLoadout) ? masterLoadout : SelectedMaster;
            var enemy = SpawnHero(home.Team + 1, position, loadout, master);
            Simulation.Face(enemy, home.Position - position, instant: true);
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SelectTestHero(int unitId)
        {
            if (!CanPreview || server == null || Client == null || players.Count != 1) return false;
            var unit = server.GetUnit(unitId);
            if (unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.Loadout == null) return false;
            if (players[0].Unit != unit) SwitchTestHero(players[0], unit);
            return true;
        }

        public bool RestoreTestHeroes()
        {
            if (!CanPreview || server == null || Client == null || players.Count != 1) return false;
            server.RestoreTrainingUnits();
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SetTestMaster(string masterLoadout)
        {
            if (!CanPreview || server == null || Client == null || players.Count != 1 || !Loadouts.IsMaster(masterLoadout))
                return false;
            var master = server.GetMaster(players[0].Unit);
            if (master == null || master.Loadout == masterLoadout) return false;
            server.SetMasterLoadout(master, masterLoadout);
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SetTestMasterUpgraded(bool upgraded)
        {
            if (!CanPreview || server == null || Client == null || players.Count != 1) return false;
            var master = server.GetMaster(players[0].Unit);
            if (master == null || master.MasterUpgraded == upgraded) return false;
            master.MasterUpgraded = upgraded;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SetTestSealsEmpowered(bool empowered)
        {
            if (!CanPreview || server == null || Client == null || players.Count != 1) return false;
            var master = server.GetMaster(players[0].Unit);
            if (master == null || master.MasterEmpowered == empowered) return false;
            master.MasterEmpowered = empowered;
            RefreshTestControl(players[0]);
            return true;
        }

        int CountHeroes()
        {
            int count = 0;
            if (server != null)
                for (int i = 0; i < server.Units.Count; i++)
                    if (server.Units[i].Kind == UnitKind.Hero) count++;
            return count;
        }

        void SwitchTestHero(Player player, Unit unit)
        {
            player.Unit = unit;
            RefreshTestControl(player);
        }

        void RefreshTestControl(Player player)
        {
            queuedOrders.Clear();
            stateBuffer.SetLength(0);
            using (var writer = new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true)) server.WriteState(writer);
            uint discarded = Client.ResetControl(stateBuffer.ToArray(), player.Unit.Id, Time.timeAsDouble);
            player.Inputs.DiscardThrough(discarded);
            SnapshotApplied?.Invoke();
        }

        void OnDisable()
        {
            if (previewSpeed != 1f) PreviewSpeed = 1f;
        }

        /// <summary>Raised after the client mirror advanced one tick.</summary>
        public event Action ClientTicked;
        /// <summary>Raised after a server snapshot was applied to the client mirror.</summary>
        public event Action SnapshotApplied;

        /// <summary>Queues an order for the next client tick; continuous movement never overwrites queued casts.</summary>
        public void QueueOrder(Order order, bool continuous = false) => queuedOrders.Enqueue(order, continuous);

        void Awake()
        {
            instances.Add(this);
            if (network == null) network = FindFirstObjectByType<NetworkManager>();
            LoadHeroData();
        }

        /// <summary>The addon's npc KV copied under Resources/npc (server and client read the same build's copy).</summary>
        static void LoadHeroData()
        {
            // Created by ChatGPT/Codex.
            foreach (var hero in Loadouts.PlayableHeroes)
            foreach (var file in new[] { hero, hero + "_abilities" })
            {
                string path = $"npc/heroes/{hero}/{file}.kv";
                var text = Resources.Load<TextAsset>(path);
                if (text == null) throw new InvalidOperationException($"Hero data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
            foreach (var file in new[] { "master_units", "common_abilities", "kiritsugu", "rin", "ilyasviel", "len" })
            {
                string path = $"npc/masters/{file}.kv";
                var text = Resources.Load<TextAsset>(path);
                if (text == null) throw new InvalidOperationException($"Master data Resources/{path}.txt is missing.");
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
            // Created by ChatGPT/Codex: wait for authentication before sending the lobby choice.
            network.ClientManager.OnAuthenticated += SendHeroSelection;
            network.ServerManager.RegisterBroadcast<HeroSelectionBroadcast>(OnHeroSelection);
            network.ServerManager.RegisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.RegisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            network.TimeManager.OnTick += OnTick;
        }

        void OnDestroy()
        {
            instances.Remove(this);
            if (network == null) return;
            network.ServerManager.OnServerConnectionState -= OnServerState;
            network.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            network.ClientManager.OnClientConnectionState -= OnClientState;
            // Created by ChatGPT/Codex.
            network.ClientManager.OnAuthenticated -= SendHeroSelection;
            network.ServerManager.UnregisterBroadcast<HeroSelectionBroadcast>(OnHeroSelection);
            network.ServerManager.UnregisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.UnregisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            network.TimeManager.OnTick -= OnTick;
        }

        void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                server = new Simulation(isAuthority: true, nav: ActiveNav);
                hadRemotePeer = false;
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                server = null;
                hadRemotePeer = false;
                players.Clear();
            }
        }

        void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Started && network != null && network.ServerManager.Clients.Count > 1)
            {
                hadRemotePeer = true;
                if (previewSpeed != 1f) PreviewSpeed = 1f;
                foreach (var player in players)
                    if (player.Unit != player.HomeUnit) SwitchTestHero(player, player.HomeUnit);
            }
            else if (args.ConnectionState == RemoteConnectionState.Stopped)
            {
                // shortcut: the unit of a player who left stays in the world, idle.
                players.RemoveAll(p => p.Connection == conn);
            }
        }

        // Created by ChatGPT/Codex.
        void SendHeroSelection() =>
            network.ClientManager.Broadcast(new HeroSelectionBroadcast { Loadout = SelectedHero, MasterLoadout = SelectedMaster });

        // Created by ChatGPT/Codex: accept one valid pick per authenticated connection.
        void OnHeroSelection(NetworkConnection conn, HeroSelectionBroadcast msg, Channel channel)
        {
            if (server == null || Loadouts.HeroKey(msg.Loadout) == null || players.Exists(p => p.Connection == conn)) return;
            string master = Loadouts.IsMaster(msg.MasterLoadout) ? msg.MasterLoadout : Loadouts.Kiritsugu;
            // shortcut: free-for-all, one team per player, spawned in a row; real spawns come with rounds.
            int index = CountHeroes();
            var spawnPos = SpawnResolver?.Invoke(index, index) ?? new Vec2(-300f + 300f * index, 0f);
            if (server.Nav != null && server.Nav.IsLoaded)
                spawnPos = server.Nav.NearestFree(spawnPos, MapNavGrid.ZoneArena);
            var unit = SpawnHero(index, spawnPos, msg.Loadout, master);
            players.Add(new Player { Connection = conn, Unit = unit, HomeUnit = unit });
        }

        // Created by ChatGPT/Codex: retain Ikki's prototype speed; Zenitsu uses the addon's.
        Unit SpawnHero(int team, Vec2 position, string loadout, string masterLoadout)
        {
            var heroKv = HeroData.Hero(Loadouts.HeroKey(loadout));
            float speed = loadout == Loadouts.Ikki ? 300f : Kv1.Float(heroKv, "MovementSpeed");
            var hero = server.Spawn(team, position, Kv1.Float(heroKv, "StatusHealth"), speed, loadout);
            server.SpawnMaster(hero, masterLoadout);
            return hero;
        }

        void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                Client = new ClientPrediction(ActiveNav);
                snapshots = new SnapshotAssembler();
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                Client = null;
                queuedOrders.Clear();
            }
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
            if (state == null) return;
            try
            {
                if (Client.OnSnapshot(state, msg.Ack, msg.OwnUnit, Time.timeAsDouble))
                    SnapshotApplied?.Invoke();
            }
            catch (InvalidDataException ex)
            {
                Debug.LogWarning($"Dropped invalid snapshot: {ex.Message}");
            }
        }

        void OnTick()
        {
            if (server != null) ServerTick();
            if (Client != null && network.ClientManager.Started && network.ClientManager.Connection.IsAuthenticated) ClientTick();
        }

        void ServerTick()
        {
            foreach (var p in players) p.Inputs.ApplyTick(server, p.Unit);
            server.Step();
            if (server.Tick % SnapshotChunks.TicksPerSnapshot != 0) return;

            stateBuffer.SetLength(0);
            using (var writer = new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true))
                server.WriteState(writer, includeHistory: false);
            // Each chunk must fit one unreliable packet: FishNet sends a larger message split on the reliable channel.
            var chunks = SnapshotChunks.Split(stateBuffer.ToArray(), network.TransportManager.GetLowestMTU((byte)Channel.Unreliable) - BroadcastOverhead);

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
            Client.Tick(queuedOrders.DequeueTick());
            network.ClientManager.Broadcast(new InputBroadcast { Frames = InputPacket.Write(Client.Pending) }, Channel.Unreliable);
            ClientTicked?.Invoke();
        }
    }
}
