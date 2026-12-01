using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

[assembly: InternalsVisibleTo("Fbt.View.Tests")]

namespace Fbt.Net
{
    /// <summary>InputPacket bytes: the newest unacked input frames for a specific match epoch.</summary>
    public struct InputBroadcast : IBroadcast
    {
        public byte[] Frames;
        public byte MatchEpoch;
    }

    /// <summary>One SnapshotChunks chunk of the full state, with this client's ack and unit.</summary>
    public struct SnapshotBroadcast : IBroadcast
    {
        public byte[] Chunk;
        public uint Ack;
        public int OwnUnit;
        public bool ServerPaused;
        public int ServerPauseTeam;
        public byte MatchEpoch;
        public uint Sequence;
    }

    public enum MatchActionKind : byte
    {
        BuyRelic = 1,
        SpendGrailBoon = 2,
        TransferStash = 3,
        SwapItemSlots = 4,
        BuyShopItem = 5,
        BlackMarketBid = 6,
        SellItem = 7,
        DiscardItem = 8,
        UnlockTalent = 9,
    }

    /// <summary>Low-frequency reliable UI actions (shop purchase, Holy Grail boon, stash transfer/swap).</summary>
    public struct MatchActionBroadcast : IBroadcast
    {
        public byte Kind;
        public int Arg0;
        public int Arg1;
        public int MatchEpoch;
    }

    // FishNet only carries bytes and ticks; all game logic is in Core. Both directions use the unreliable
    // channel: a lost snapshot is replaced by the next one, a lost input frame comes again with the next packet.
    [DefaultExecutionOrder(-100)]
    public sealed partial class GameNet : MonoBehaviour
    {
        sealed class Player
        {
            public int SlotIndex;
            public string ClientToken;
            public string PlayerName;
            public byte Team;
            public bool Ready;
            public bool Connected = true;
            public bool HeroLocked;
            public bool MasterLocked;
            public string HeroLoadout;
            public string MasterLoadout;
            public NetworkConnection Connection;
            public Unit Unit;
            public Unit HomeUnit;
            public ServerInputQueue Inputs = new ServerInputQueue();
        }

        [SerializeField] NetworkManager network;

        readonly List<Player> players = new List<Player>();
        readonly MemoryStream stateBuffer = new MemoryStream(2048);
        readonly List<byte[]> snapshotChunks = new List<byte[]>(4);
        BinaryWriter stateWriter;
        readonly List<InputFrame> receivedFrames = new List<InputFrame>();
        const int BroadcastOverhead = 64;
        SnapshotAssembler snapshots;
        Simulation server;
        readonly ClientOrderQueue queuedOrders = new ClientOrderQueue();
        bool hadRemotePeer;
        long serverNetFrame;
        long pausedNetFrame;
        byte serverMatchEpoch;
        byte clientMatchEpoch;
        bool hasClientMatchEpoch;
        long lastServerSnapshotTick = -1;
        uint serverSnapshotSeq;

        /// <summary>Optional map spawn resolver (team, slotIndex -> sim XY); set by MapWorld.</summary>
        public static Func<int, int, Vec2?> SpawnResolver;
        /// <summary>Optional map geometry resolver (team0Spawn, team1Spawn, captureZoneCenter); set by MapWorld.</summary>
        public static Func<(Vec2 team0Spawn, Vec2 team1Spawn, Vec2? zoneCenter)?> MatchGeometryResolver;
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

        public bool ShowHitboxes { get; set; }
        public TrainingDummyState TestDummy => server?.Dummy ?? Client?.World.Dummy;

        // shortcut: local host only; synchronize the rate with clients before multiplayer previews.
        public float PreviewSpeed
        {
            get => previewSpeed;
            set
            {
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

        enum PendingStart : byte { None = 0, QuickHost = 1, LobbyHost = 2, JoinClient = 3 }
        PendingStart pendingStart;
        string pendingJoinAddress;
        bool stoppingNetwork;

        public bool HasPendingSessionStart => pendingStart != PendingStart.None;

        void Update()
        {
            StepPendingSessionStart();
            if (previewSpeed != 1f && !CanPreview) PreviewSpeed = 1f;
            if (ShowHitboxes && !CanPreview && network != null && (network.ServerManager.Started || network.ClientManager.Started))
                ShowHitboxes = false;
            if (Client != null && !Client.World.Paused) Client.Remote.Advance(Time.timeAsDouble);
            if (!CanPreview && network != null && network.IsHostStarted)
                foreach (var player in players)
                    if (player.Unit != player.HomeUnit && player.HomeUnit != null) SwitchTestHero(player, player.HomeUnit);
            UpdateLobbyAndDraft(Time.unscaledDeltaTime);
        }

        public bool StartQuickPlay() => StartHostSession(quick: true);
        public bool StartLobbyRoom() => StartHostSession(quick: false);

        bool StartHostSession(bool quick)
        {
            if (network == null) return false;
            QuickStartRequested = quick;
            CurrentLobbyPhase = quick ? LobbyPhase.InMatch : LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            if (IsNetworkActiveOrStopping())
            {
                StopActiveNetwork();
                pendingStart = quick ? PendingStart.QuickHost : PendingStart.LobbyHost;
                pendingJoinAddress = null;
                return true;
            }
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            stoppingNetwork = false;
            startingSession = true;
            try
            {
                if (!network.ServerManager.StartConnection())
                {
                    QuickStartRequested = false;
                    CurrentLobbyPhase = LobbyPhase.PreMatch;
                    return false;
                }
                if (!network.ClientManager.StartConnection())
                {
                    network.ServerManager.StopConnection(true);
                    QuickStartRequested = false;
                    CurrentLobbyPhase = LobbyPhase.PreMatch;
                    return false;
                }
                return true;
            }
            finally
            {
                startingSession = false;
            }
        }

        public bool Join(string address = "localhost")
        {
            if (network == null || string.IsNullOrWhiteSpace(address)) return false;
            string trimmed = address.Trim();
            QuickStartRequested = false;
            CurrentLobbyPhase = LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            if (IsNetworkActiveOrStopping())
            {
                StopActiveNetwork();
                pendingStart = PendingStart.JoinClient;
                pendingJoinAddress = trimmed;
                return true;
            }
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            stoppingNetwork = false;
            startingSession = true;
            try
            {
                return network.ClientManager.StartConnection(trimmed);
            }
            finally
            {
                startingSession = false;
            }
        }

        void StepPendingSessionStart()
        {
            if (!IsNetworkActiveOrStopping()) stoppingNetwork = false;
            if (pendingStart == PendingStart.None || stoppingNetwork) return;
            var mode = pendingStart;
            string addr = pendingJoinAddress;
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            if (mode == PendingStart.JoinClient) Join(addr);
            else StartHostSession(mode == PendingStart.QuickHost);
        }

        bool IsNetworkActiveOrStopping()
        {
            if (network == null) return false;
            if (network.ClientManager.Started || network.ServerManager.Started) return true;
            var transport = network.TransportManager != null ? network.TransportManager.Transport : null;
            return transport != null
                && (transport.GetConnectionState(false) != LocalConnectionState.Stopped
                    || transport.GetConnectionState(true) != LocalConnectionState.Stopped);
        }

        void StopActiveNetwork()
        {
            if (stoppingNetwork || !IsNetworkActiveOrStopping()) return;
            stoppingNetwork = true;
            bool notifyRemotes = hadRemotePeer || network.ServerManager.Clients.Count > 1;
            var transport = network.TransportManager != null ? network.TransportManager.Transport : null;
            if (transport != null)
            {
                var cliState = transport.GetConnectionState(false);
                if (cliState != LocalConnectionState.Stopped && cliState != LocalConnectionState.Stopping)
                    network.ClientManager.StopConnection();
                var srvState = transport.GetConnectionState(true);
                if (network.ServerManager.Started && srvState == LocalConnectionState.Started)
                    network.ServerManager.StopConnection(notifyRemotes);
                else if (srvState != LocalConnectionState.Stopped && srvState != LocalConnectionState.Stopping)
                    transport.StopConnection(true);
            }
            else
            {
                network.ClientManager.StopConnection();
                if (network.ServerManager.Started) network.ServerManager.StopConnection(notifyRemotes);
            }
        }

        public void Disconnect()
        {
            if (network == null) return;
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            QuickStartRequested = false;
            CurrentLobbyPhase = LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            StopActiveNetwork();
            PreviewSpeed = 1f;
            ShowHitboxes = false;
        }

        bool CanRunSoloTest() => CanPreview && CurrentLobbyPhase == LobbyPhase.InMatch
            && server != null && Client != null && players.Count == 1 && players[0].Unit != null;

        public bool RunSoloTest(Func<Simulation, Unit, bool> action)
        {
            if (!CanRunSoloTest() || action == null) return false;
            SyncDummyControlledUnit();
            if (!action(server, players[0].Unit)) return false;
            if (players[0].Unit == players[0].HomeUnit)
            {
                if (players[0].Unit != null) players[0].HeroLoadout = players[0].Unit.Loadout;
                if (server.GetMaster(players[0].Unit) is Unit m) players[0].MasterLoadout = m.Loadout;
            }
            RefreshTestControl(players[0]);
            return true;
        }

        public bool RunSoloTest(Action<Simulation, Unit> action) =>
            action != null && RunSoloTest((sim, unit) => { action(sim, unit); return true; });

        public bool SpawnTestEnemy(string loadout, string masterLoadout = null)
        {
            if (!CanRunSoloTest() || Client.OwnUnit == null || Loadouts.HeroKey(loadout) == null) return false;
            var home = players[0].HomeUnit;
            if (home == null) return false;
            var position = home.Position + new Vec2(450f, 150f * Math.Max(0, CountHeroes() - 1));
            if (server.Nav != null && server.Nav.IsLoaded)
            {
                ushort comp = server.Nav.ComponentId(home.Position.X, home.Position.Y);
                byte zone = server.Nav.ZoneId(home.Position.X, home.Position.Y);
                position = server.Nav.NearestFreeInComponent(position, comp, zone);
            }
            string master = Loadouts.IsMaster(masterLoadout) ? masterLoadout : SelectedMaster;
            var enemy = SpawnHero(home.Team == 0 ? 1 : 0, position, loadout, master);
            if (server.Rounds.Enabled) enemy.Gold = RoundState.RoundGold;
            Simulation.Face(enemy, home.Position - position, instant: true);
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SelectTestHero(int unitId)
        {
            if (!CanRunSoloTest()) return false;
            var unit = server.GetUnit(unitId);
            if (unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.Loadout == null) return false;
            if (players[0].Unit != unit) SwitchTestHero(players[0], unit);
            return true;
        }

        public bool RestoreTestHeroes() => RunSoloTest((sim, _) => sim.RestoreTrainingUnits());

        public bool SetTestDummyEnabled(bool enabled)
        {
            if (!CanRunSoloTest()) return false;
            SyncDummyControlledUnit();
            if (enabled && CountHeroes() < 2 && players[0].HomeUnit != null)
            {
                var playable = Loadouts.PlayableHeroes;
                string enemyLoadout = playable.Count > 1 && players[0].HomeUnit.Loadout == playable[0] ? playable[1] : playable[0];
                SpawnTestEnemy(enemyLoadout, SelectedMaster);
            }
            server.Dummy.Enabled = enabled;
            RefreshTestControl(players[0]);
            return true;
        }

        void SyncDummyControlledUnit()
        {
            if (server != null && players.Count > 0 && players[0].Unit != null)
                server.Dummy.ControlledUnitId = players[0].Unit.Id;
        }

        public bool TestNoTimeLimit
        {
            get => server != null && server.Rounds.NoTimeLimit;
            set => RunSoloTest((sim, _) =>
            {
                if (sim.Rounds.NoTimeLimit == value) return false;
                sim.Rounds.NoTimeLimit = value;
                return true;
            });
        }

        public void RequestBuyRelic() => SendMatchAction(MatchActionKind.BuyRelic, 0, 0);
        public void RequestBuyShopItem(ItemId item) => SendMatchAction(MatchActionKind.BuyShopItem, (int)item, 0);
        public void RequestBlackMarketBid(int lotIndex, int amount) => SendMatchAction(MatchActionKind.BlackMarketBid, lotIndex, amount);
        public void RequestSpendGrailBoon(int boon) => SendMatchAction(MatchActionKind.SpendGrailBoon, boon, 0);
        public void RequestUnlockTalent(int nodeIndex) => SendMatchAction(MatchActionKind.UnlockTalent, nodeIndex, 0);
        public void RequestTransferStash() => SendMatchAction(MatchActionKind.TransferStash, 0, 0);
        public void RequestSwapItemSlots(int fromSlot, int toSlot) => SendMatchAction(MatchActionKind.SwapItemSlots, fromSlot, toSlot);
        public void RequestSellItem(int slot) => SendMatchAction(MatchActionKind.SellItem, slot, 0);
        public void RequestDiscardItem(int slot) => SendMatchAction(MatchActionKind.DiscardItem, slot, 0);

        void SendMatchAction(MatchActionKind kind, int arg0, int arg1)
        {
            if (Client == null || !hasClientMatchEpoch || CurrentLobbyPhase != LobbyPhase.InMatch
                || network == null || !network.ClientManager.Started || !network.ClientManager.Connection.IsAuthenticated) return;
            network.ClientManager.Broadcast(new MatchActionBroadcast
            {
                Kind = (byte)kind, Arg0 = arg0, Arg1 = arg1, MatchEpoch = clientMatchEpoch,
            }, Channel.Reliable);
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
            SyncDummyControlledUnit();
            RefreshTestControl(player);
        }

        void RefreshTestControl(Player player)
        {
            queuedOrders.Clear();
            stateBuffer.SetLength(0);
            stateWriter ??= new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            server.WriteState(stateWriter);
            stateWriter.Flush();
            int unitId = player.Unit != null ? player.Unit.Id : -1;
            uint discarded = Client.ResetControl(stateBuffer.ToArray(), unitId, Time.timeAsDouble);
            player.Inputs.DiscardThrough(discarded);
            clientMatchEpoch = serverMatchEpoch;
            hasClientMatchEpoch = true;
            lastServerSnapshotTick = server.Tick;
            SnapshotApplied?.Invoke();
        }

        void OnDisable()
        {
            if (previewSpeed != 1f) PreviewSpeed = 1f;
        }

        public event Action ClientTicked;
        public event Action SnapshotApplied;

        public void QueueOrder(Order order, bool continuous = false) => queuedOrders.Enqueue(order, continuous);

        void Awake()
        {
            instances.Add(this);
            if (network == null) network = FindFirstObjectByType<NetworkManager>();
            if (PlayerPrefs.HasKey(PlayerNamePrefKey))
            {
                string savedName = PlayerPrefs.GetString(PlayerNamePrefKey, "");
                if (!string.IsNullOrWhiteSpace(savedName)) PlayerName = SanitizePlayerName(savedName);
            }
            LoadHeroData();
        }

        static void LoadHeroData()
        {
            foreach (var hero in Loadouts.PlayableHeroes)
            foreach (var file in new[] { hero, hero + "_abilities" })
            {
                string path = $"npc/heroes/{hero}/{file}.kv";
                var text = Resources.Load<TextAsset>(path) ?? throw new InvalidOperationException($"Hero data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
            foreach (var file in new[] { "master_units", "common_abilities", "kiritsugu", "rin", "ilyasviel", "len" })
            {
                string path = $"npc/masters/{file}.kv";
                var text = Resources.Load<TextAsset>(path) ?? throw new InvalidOperationException($"Master data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
            foreach (var file in new[]
            {
                "hero_relics", "holy_grail_anti_stun", "zelretch_sword", "pig_brick", "fate_pig",
                "guard_charm", "vanish_step", "tohsaka_tokiomi", "bat", "kawarimi", "wards",
                "dante_clock", "strashilka", "black_market_guard",
            })
            {
                string path = $"npc/items/{file}.kv";
                var text = Resources.Load<TextAsset>(path) ?? throw new InvalidOperationException($"Item data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
        }

        void Start()
        {
            if (network == null) return;
            network.TimeManager.SetTickRate(Simulation.TickRate);
            network.ServerManager.OnServerConnectionState += OnServerState;
            network.ServerManager.OnRemoteConnectionState += OnRemoteState;
            network.ClientManager.OnClientConnectionState += OnClientState;
            network.ClientManager.OnAuthenticated += OnClientAuthenticated;
            network.ServerManager.RegisterBroadcast<MatchActionBroadcast>(OnMatchAction);
            network.ServerManager.RegisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.RegisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            RegisterLobbyBroadcasts();
            network.TimeManager.OnTick += OnTick;
        }

        void OnDestroy()
        {
            instances.Remove(this);
            if (network == null) return;
            network.ServerManager.OnServerConnectionState -= OnServerState;
            network.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            network.ClientManager.OnClientConnectionState -= OnClientState;
            network.ClientManager.OnAuthenticated -= OnClientAuthenticated;
            network.ServerManager.UnregisterBroadcast<MatchActionBroadcast>(OnMatchAction);
            network.ServerManager.UnregisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.UnregisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            UnregisterLobbyBroadcasts();
            network.TimeManager.OnTick -= OnTick;
        }

        void OnMatchAction(NetworkConnection conn, MatchActionBroadcast msg, Channel channel)
        {
            if (server == null || server.Paused || CurrentLobbyPhase != LobbyPhase.InMatch || msg.MatchEpoch != serverMatchEpoch) return;
            var player = players.Find(p => p.Connection == conn);
            if (player?.Unit == null) return;
            bool changed = (MatchActionKind)msg.Kind switch
            {
                MatchActionKind.BuyRelic => server.BuyHeroRelic(player.Unit),
                MatchActionKind.BuyShopItem => msg.Arg0 >= 1 && msg.Arg0 <= (int)ItemCatalog.MaxItemId
                    && server.BuyShopItem(player.Unit, (ItemId)msg.Arg0),
                MatchActionKind.BlackMarketBid => server.PlaceBlackMarketBid(player.Unit, msg.Arg0, msg.Arg1),
                MatchActionKind.SpendGrailBoon => server.SpendHolyGrailShard(player.Unit, msg.Arg0),
                MatchActionKind.UnlockTalent => server.UnlockTalent(player.Unit, msg.Arg0),
                MatchActionKind.TransferStash => server.TransferStashToInventory(player.Unit),
                MatchActionKind.SwapItemSlots => server.SwapItemSlots(player.Unit, msg.Arg0, msg.Arg1),
                MatchActionKind.SellItem => server.SellItem(player.Unit, msg.Arg0),
                MatchActionKind.DiscardItem => server.DiscardItem(player.Unit, msg.Arg0),
                _ => false,
            };
            if (changed && CanRunSoloTest()) RefreshTestControl(player);
        }

        Unit SpawnHero(int team, Vec2 position, string loadout, string masterLoadout)
        {
            var heroKv = HeroData.Hero(Loadouts.HeroKey(loadout));
            var hero = server.Spawn(team, position, Kv1.Float(heroKv, "StatusHealth"), Kv1.Float(heroKv, "MovementSpeed", 300f), loadout);
            server.SpawnMaster(hero, masterLoadout);
            SyncDummyControlledUnit();
            return hero;
        }

        void StartServerMatch(float buyTime = 0f)
        {
            var geom = MatchGeometryResolver?.Invoke();
            var s0 = geom?.team0Spawn ?? new Vec2(-300f, 0f);
            var s1 = geom?.team1Spawn ?? new Vec2(300f, 0f);
            server.StartMatch(s0, s1, geom?.zoneCenter ?? (s0 + s1) * 0.5f,
                startRoundImmediately: false, buyTime: buyTime);
            server.Rounds.UniversalShop = CanPreview;
        }

        Unit SpawnPlayerHero(int team, int teamSlot, string heroLoadout, string masterLoadout)
        {
            var spawnPos = SpawnResolver?.Invoke(team, teamSlot)
                ?? (server.Rounds.Enabled ? server.Rounds.SpawnOf(team) : new Vec2(team == 0 ? -300f : 300f, 0f));
            if (server.Nav != null && server.Nav.IsLoaded) spawnPos = server.Nav.NearestFree(spawnPos, MapNavGrid.ZoneArena);
            return SpawnHero(team, spawnPos, heroLoadout, masterLoadout);
        }

        internal static bool TryEnqueueEpochInputs(ServerInputQueue queue, byte serverEpoch, bool serverPaused, InputBroadcast msg, List<InputFrame> scratch)
        {
            if (queue == null || serverPaused || msg.MatchEpoch != serverEpoch || !InputPacket.TryRead(msg.Frames, scratch)) return false;
            for (int i = 0; i < scratch.Count; i++) queue.Enqueue(scratch[i]);
            return true;
        }

        void OnInput(NetworkConnection conn, InputBroadcast msg, Channel channel)
        {
            if (server == null || server.Paused || CurrentLobbyPhase != LobbyPhase.InMatch) return;
            var player = players.Find(p => p.Connection == conn);
            if (player?.Unit == null) return;
            TryEnqueueEpochInputs(player.Inputs, serverMatchEpoch, server.Paused, msg, receivedFrames);
        }

        internal static bool ApplySnapshotPacket(
            ref ClientPrediction client,
            ref SnapshotAssembler assembler,
            ref bool hasEpoch,
            ref byte clientEpoch,
            ref long lastSnapshotTick,
            SnapshotBroadcast msg,
            double now,
            MapNavGrid nav,
            out bool enteredMatch,
            Action onEpochReset = null,
            bool requireEpochAdvance = false)
        {
            enteredMatch = false;
            if (client == null || assembler == null) return false;
            if (hasEpoch)
            {
                sbyte epochDiff = (sbyte)(msg.MatchEpoch - clientEpoch);
                if (epochDiff < 0 || (requireEpochAdvance && epochDiff == 0)) return false;
                if (epochDiff > 0)
                {
                    clientEpoch = msg.MatchEpoch;
                    client = new ClientPrediction(nav);
                    assembler = new SnapshotAssembler();
                    lastSnapshotTick = -1;
                    onEpochReset?.Invoke();
                }
            }
            else
            {
                hasEpoch = true;
                clientEpoch = msg.MatchEpoch;
            }

            if (!SnapshotChunks.TryReadTick(msg.Chunk, out long chunkTick)) return false;
            if (chunkTick >= 0 && chunkTick == lastSnapshotTick && msg.OwnUnit != client.OwnUnitId)
                assembler.AllowRetransmit(chunkTick);

            var state = assembler.Add(msg.Chunk, msg.Sequence);
            sbyte wantPauseTeam = msg.ServerPaused && msg.ServerPauseTeam >= -1 && msg.ServerPauseTeam <= 2
                ? (sbyte)msg.ServerPauseTeam : (sbyte)-1;
            if (state == null)
            {
                if (lastSnapshotTick >= 0 && chunkTick >= lastSnapshotTick && msg.OwnUnit == client.OwnUnitId
                    && (msg.ServerPaused != client.World.Paused || wantPauseTeam != client.World.PauseTeam))
                {
                    enteredMatch = true;
                    client.SetPaused(msg.ServerPaused, wantPauseTeam);
                    return true;
                }
                return false;
            }

            enteredMatch = true;
            try
            {
                long snapTick = state.Length >= 8 ? System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state) : -1;
                if (client.OnSnapshot(state, msg.Ack, msg.OwnUnit, now))
                {
                    client.SetPaused(msg.ServerPaused, wantPauseTeam);
                    lastSnapshotTick = snapTick;
                    return true;
                }
                if (snapTick >= 0 && snapTick == lastSnapshotTick)
                {
                    if (msg.OwnUnit != client.OwnUnitId)
                    {
                        client.ResetControl(state, msg.OwnUnit, now);
                        client.SetPaused(msg.ServerPaused, wantPauseTeam);
                        return true;
                    }
                    if (msg.ServerPaused != client.World.Paused || wantPauseTeam != client.World.PauseTeam)
                    {
                        client.SetPaused(msg.ServerPaused, wantPauseTeam);
                        return true;
                    }
                }
            }
            catch (InvalidDataException ex)
            {
                Debug.LogWarning($"Dropped invalid snapshot: {ex.Message}");
            }
            return false;
        }

        void OnSnapshot(SnapshotBroadcast msg, Channel channel)
        {
            var client = Client;
            if (client == null) return;
            bool applied = ApplySnapshotPacket(
                ref client, ref snapshots, ref hasClientMatchEpoch, ref clientMatchEpoch,
                ref lastServerSnapshotTick, msg, Time.timeAsDouble, ActiveNav,
                out bool enteredMatch, queuedOrders.Clear,
                requireEpochAdvance: CurrentLobbyPhase != LobbyPhase.InMatch);
            Client = client;
            if (enteredMatch && CurrentLobbyPhase != LobbyPhase.InMatch) CurrentLobbyPhase = LobbyPhase.InMatch;
            if (applied) SnapshotApplied?.Invoke();
        }

        void OnTick()
        {
            if (server != null) ServerTick();
            if (Client != null && network.ClientManager.Started && network.ClientManager.Connection.IsAuthenticated) ClientTick();
        }

        void ServerTick()
        {
            if (CurrentLobbyPhase != LobbyPhase.InMatch) return;
            if (!server.Paused)
            {
                pausedNetFrame = 0;
                serverNetFrame++;
                for (int i = 0; i < players.Count; i++)
                    if (players[i].Connected)
                        players[i].Inputs.ApplyTick(server, players[i].Unit);
                server.Step();
                if (serverNetFrame % SnapshotChunks.TicksPerSnapshot == 0) BroadcastSnapshots();
            }
            else if (++pausedNetFrame % (Simulation.TickRate / 6) == 0)
            {
                BroadcastSnapshots();
            }
        }

        void BroadcastSnapshots()
        {
            if (server == null || network == null || !network.ServerManager.Started) return;
            var chunks = SerializeSnapshotChunks();
            for (int i = 0; i < players.Count; i++) SendSnapshotChunksToPlayer(players[i], chunks);
        }

        List<byte[]> SerializeSnapshotChunks()
        {
            stateBuffer.SetLength(0);
            stateWriter ??= new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            server.WriteState(stateWriter, includeHistory: false);
            stateWriter.Flush();
            int mtu = Math.Max(256, network.TransportManager.GetLowestMTU((byte)Channel.Unreliable) - BroadcastOverhead);
            SnapshotChunks.Split(stateBuffer.GetBuffer(), (int)stateBuffer.Length, mtu, snapshotChunks);
            return snapshotChunks;
        }

        void SendSnapshotChunksToPlayer(Player p, List<byte[]> chunks)
        {
            if (p.Connection == null || !p.Connected || !p.Connection.IsAuthenticated) return;
            int ownUnitId = p.Unit != null ? p.Unit.Id : -1;
            int pauseTeam = server.Paused ? server.PauseTeam : -1;
            if (++serverSnapshotSeq == 0) serverSnapshotSeq = 1;
            uint seq = serverSnapshotSeq;
            for (int c = 0; c < chunks.Count; c++)
            {
                network.ServerManager.Broadcast(p.Connection, new SnapshotBroadcast
                {
                    Chunk = chunks[c], Ack = p.Inputs.LastApplied, OwnUnit = ownUnitId,
                    ServerPaused = server.Paused, ServerPauseTeam = pauseTeam, MatchEpoch = serverMatchEpoch,
                    Sequence = seq,
                }, channel: Channel.Unreliable);
            }
        }

        void ClientTick()
        {
            if (Client == null || !hasClientMatchEpoch || CurrentLobbyPhase != LobbyPhase.InMatch) return;
            if (Client.OwnUnitId < 0 || Client.World.Paused) { queuedOrders.Clear(); return; }
            Client.Tick(queuedOrders.DequeueTick());
            network.ClientManager.Broadcast(new InputBroadcast
            {
                Frames = InputPacket.Write(Client.Pending),
                MatchEpoch = clientMatchEpoch,
            }, Channel.Unreliable);
            ClientTicked?.Invoke();
        }
    }
}
