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
        public bool ServerPaused;
        public byte MatchEpoch;
    }

    public enum MatchActionKind : byte
    {
        BuyRelic = 1,
        SpendGrailBoon = 2,
        TransferStash = 3,
        SwapItemSlots = 4,
        BuyShopItem = 5,
        BlackMarketBid = 6,
    }

    /// <summary>Low-frequency reliable UI actions (shop purchase, Holy Grail boon, stash transfer/swap).</summary>
    public struct MatchActionBroadcast : IBroadcast
    {
        public byte Kind;
        public int Arg0;
        public int Arg1;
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
        byte serverMatchEpoch;
        byte clientMatchEpoch;
        bool hasClientMatchEpoch;
        long lastServerSnapshotTick = -1;

        /// <summary>Optional map spawn resolver (team, slotIndex -> sim XY); set by MapWorld.</summary>
        public static Func<int, int, Vec2?> SpawnResolver;
        /// <summary>Optional map geometry resolver (team0Spawn, team1Spawn, captureZoneCenter, secretShopPos); set by MapWorld.</summary>
        public static Func<(Vec2 team0Spawn, Vec2 team1Spawn, Vec2? zoneCenter, Vec2? secretShop)?> MatchGeometryResolver;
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

        void Update()
        {
            if (previewSpeed != 1f && !CanPreview) PreviewSpeed = 1f;
            if (ShowHitboxes && !CanPreview && network != null && (network.ServerManager.Started || network.ClientManager.Started))
                ShowHitboxes = false;
            Client?.Remote.Advance(Time.timeAsDouble);
            if (!CanPreview && network != null && network.IsHostStarted)
                foreach (var player in players)
                    if (player.Unit != player.HomeUnit && player.HomeUnit != null) SwitchTestHero(player, player.HomeUnit);
            UpdateLobbyAndDraft(Time.unscaledDeltaTime);
        }

        bool CanRunSoloTest() => CanPreview && server != null && Client != null && players.Count == 1;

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

        public bool RestoreTestHeroes()
        {
            if (!CanRunSoloTest()) return false;
            server.RestoreTrainingUnits();
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SetTestMaster(string masterLoadout)
        {
            if (!CanRunSoloTest() || !Loadouts.IsMaster(masterLoadout)) return false;
            var master = server.GetMaster(players[0].Unit);
            if (master == null || master.Loadout == masterLoadout) return false;
            server.SetMasterLoadout(master, masterLoadout);
            if (players[0].Unit == players[0].HomeUnit) players[0].MasterLoadout = masterLoadout;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SetTestMasterUpgraded(bool upgraded)
        {
            if (!CanRunSoloTest()) return false;
            var master = server.GetMaster(players[0].Unit);
            if (master == null || master.MasterUpgraded == upgraded) return false;
            master.MasterUpgraded = upgraded;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool SetTestSealsEmpowered(bool empowered)
        {
            if (!CanRunSoloTest()) return false;
            var master = server.GetMaster(players[0].Unit);
            if (master == null || master.MasterEmpowered == empowered) return false;
            master.MasterEmpowered = empowered;
            RefreshTestControl(players[0]);
            return true;
        }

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

        public bool ConfigureTestDummy(DummyDefenseMode mode, int level, float angle, bool autoFace, bool autoHeal)
        {
            if (!CanRunSoloTest()) return false;
            SyncDummyControlledUnit();
            server.Dummy.DefenseMode = mode;
            server.Dummy.DefenseLevel = Mathf.Clamp(level, 1, 5);
            server.Dummy.DefenseAngle = angle >= 300f ? 360f : 180f;
            server.Dummy.AutoFace = autoFace;
            server.Dummy.AutoHeal = autoHeal;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool ResetTestDummyCombo()
        {
            if (!CanRunSoloTest()) return false;
            server.Dummy.ResetCombo();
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
            set
            {
                if (!CanRunSoloTest() || server.Rounds.NoTimeLimit == value) return;
                server.Rounds.NoTimeLimit = value;
                RefreshTestControl(players[0]);
            }
        }

        public bool TestEndRound()
        {
            if (!CanRunSoloTest() || !server.Rounds.Enabled) return false;
            server.EndRound(-1);
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestRestartRound()
        {
            if (!CanRunSoloTest() || !server.Rounds.Enabled) return false;
            server.RestartRound();
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestAddRoundWin(int team)
        {
            if (!CanRunSoloTest() || !server.Rounds.Enabled || !server.AddRoundWin(team)) return false;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestGiveGold(int amount)
        {
            if (!CanRunSoloTest() || players[0].Unit == null || amount <= 0) return false;
            players[0].Unit.Gold += amount;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestGiveGrailShard()
        {
            if (!CanRunSoloTest() || players[0].Unit == null) return false;
            server.AddHolyGrailShards(players[0].Unit, 1);
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestGiveRelic()
        {
            if (!CanRunSoloTest() || players[0].Unit == null || !server.GiveHeroRelic(players[0].Unit)) return false;
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestResolveBlackMarket()
        {
            if (!CanRunSoloTest() || !server.Rounds.BlackMarket.Open) return false;
            server.ResolveBlackMarketAuction();
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestRestartBlackMarket()
        {
            if (!CanRunSoloTest() || !server.Rounds.Enabled) return false;
            server.StartBlackMarketAuction();
            RefreshTestControl(players[0]);
            return true;
        }

        public bool TestGiveBlackMarketLot(ItemId item)
        {
            if (!CanRunSoloTest() || players[0].Unit == null || !server.GiveBlackMarketLot(players[0].Unit, item)) return false;
            RefreshTestControl(players[0]);
            return true;
        }

        public void RequestBuyRelic() => SendMatchAction(MatchActionKind.BuyRelic, 0, 0);
        public void RequestBuyShopItem(ItemId item) => SendMatchAction(MatchActionKind.BuyShopItem, (int)item, 0);
        public void RequestBlackMarketBid(int lotIndex, int amount) => SendMatchAction(MatchActionKind.BlackMarketBid, lotIndex, amount);
        public void RequestSpendGrailBoon(int boon) => SendMatchAction(MatchActionKind.SpendGrailBoon, boon, 0);
        public void RequestTransferStash() => SendMatchAction(MatchActionKind.TransferStash, 0, 0);
        public void RequestSwapItemSlots(int fromSlot, int toSlot) => SendMatchAction(MatchActionKind.SwapItemSlots, fromSlot, toSlot);

        void SendMatchAction(MatchActionKind kind, int arg0, int arg1)
        {
            if (Client == null || network == null || !network.ClientManager.Started) return;
            network.ClientManager.Broadcast(new MatchActionBroadcast { Kind = (byte)kind, Arg0 = arg0, Arg1 = arg1 }, Channel.Reliable);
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
            network.TimeManager.SetTickRate(Simulation.TickRate);
            network.ServerManager.OnServerConnectionState += OnServerState;
            network.ServerManager.OnRemoteConnectionState += OnRemoteState;
            network.ClientManager.OnClientConnectionState += OnClientState;
            network.ClientManager.OnAuthenticated += OnClientAuthenticated;
            network.ServerManager.RegisterBroadcast<HeroSelectionBroadcast>(OnHeroSelection);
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
            network.ServerManager.UnregisterBroadcast<HeroSelectionBroadcast>(OnHeroSelection);
            network.ServerManager.UnregisterBroadcast<MatchActionBroadcast>(OnMatchAction);
            network.ServerManager.UnregisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.UnregisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            UnregisterLobbyBroadcasts();
            network.TimeManager.OnTick -= OnTick;
        }

        void OnMatchAction(NetworkConnection conn, MatchActionBroadcast msg, Channel channel)
        {
            if (server == null) return;
            var player = players.Find(p => p.Connection == conn);
            if (player?.Unit == null) return;
            bool changed = (MatchActionKind)msg.Kind switch
            {
                MatchActionKind.BuyRelic => server.BuyHeroRelic(player.Unit),
                MatchActionKind.BuyShopItem => msg.Arg0 >= 1 && msg.Arg0 <= (int)ItemCatalog.MaxItemId
                    && server.BuyShopItem(player.Unit, (ItemId)msg.Arg0),
                MatchActionKind.BlackMarketBid => server.PlaceBlackMarketBid(player.Unit, msg.Arg0, msg.Arg1),
                MatchActionKind.SpendGrailBoon => server.SpendHolyGrailShard(player.Unit, msg.Arg0),
                MatchActionKind.TransferStash => server.TransferStashToInventory(player.Unit),
                MatchActionKind.SwapItemSlots => server.SwapItemSlots(player.Unit, msg.Arg0, msg.Arg1),
                _ => false,
            };
            if (changed && CanRunSoloTest()) RefreshTestControl(player);
        }

        Unit SpawnHero(int team, Vec2 position, string loadout, string masterLoadout)
        {
            var heroKv = HeroData.Hero(Loadouts.HeroKey(loadout));
            float speed = loadout == Loadouts.Ikki ? 300f : Kv1.Float(heroKv, "MovementSpeed");
            var hero = server.Spawn(team, position, Kv1.Float(heroKv, "StatusHealth"), speed, loadout);
            server.SpawnMaster(hero, masterLoadout);
            SyncDummyControlledUnit();
            return hero;
        }

        void StartServerMatch(float buyTime = 0f)
        {
            var geom = MatchGeometryResolver?.Invoke();
            var s0 = geom?.team0Spawn ?? new Vec2(-300f, 0f);
            var s1 = geom?.team1Spawn ?? new Vec2(300f, 0f);
            server.StartMatch(s0, s1, geom?.zoneCenter ?? (s0 + s1) * 0.5f, geom?.secretShop ?? new Vec2(0f, 500f),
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

        void OnInput(NetworkConnection conn, InputBroadcast msg, Channel channel)
        {
            var player = players.Find(p => p.Connection == conn);
            if (player == null || !InputPacket.TryRead(msg.Frames, receivedFrames)) return;
            for (int i = 0; i < receivedFrames.Count; i++) player.Inputs.Enqueue(receivedFrames[i]);
        }

        void OnSnapshot(SnapshotBroadcast msg, Channel channel)
        {
            if (Client == null) return;
            if (hasClientMatchEpoch)
            {
                sbyte epochDiff = (sbyte)(msg.MatchEpoch - clientMatchEpoch);
                if (epochDiff < 0) return;
                if (epochDiff > 0)
                {
                    clientMatchEpoch = msg.MatchEpoch;
                    Client = new ClientPrediction(ActiveNav);
                    snapshots = new SnapshotAssembler();
                    queuedOrders.Clear();
                    lastServerSnapshotTick = -1;
                }
            }
            else
            {
                hasClientMatchEpoch = true;
                clientMatchEpoch = msg.MatchEpoch;
            }

            var state = snapshots.Add(msg.Chunk);
            if (state == null) return;
            if (CurrentLobbyPhase != LobbyPhase.InMatch) CurrentLobbyPhase = LobbyPhase.InMatch;
            try
            {
                long snapTick = state.Length >= 8 ? System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state) : -1;
                if (Client.OnSnapshot(state, msg.Ack, msg.OwnUnit, Time.timeAsDouble))
                {
                    lastServerSnapshotTick = snapTick;
                    SnapshotApplied?.Invoke();
                }
                else if (snapTick >= 0 && snapTick == lastServerSnapshotTick && (msg.ServerPaused || Client.World.Paused))
                {
                    Client.ResetControl(state, msg.OwnUnit, Time.timeAsDouble);
                    SnapshotApplied?.Invoke();
                }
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
            if (CurrentLobbyPhase != LobbyPhase.InMatch) return;
            serverNetFrame++;
            if (!server.Paused)
            {
                for (int i = 0; i < players.Count; i++)
                    if (players[i].Connected)
                        players[i].Inputs.ApplyTick(server, players[i].Unit);
                server.Step();
            }
            if (serverNetFrame % SnapshotChunks.TicksPerSnapshot == 0) BroadcastSnapshots();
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
            for (int c = 0; c < chunks.Count; c++)
            {
                network.ServerManager.Broadcast(p.Connection, new SnapshotBroadcast
                {
                    Chunk = chunks[c], Ack = p.Inputs.LastApplied, OwnUnit = ownUnitId,
                    ServerPaused = server.Paused, MatchEpoch = serverMatchEpoch,
                }, channel: Channel.Unreliable);
            }
        }

        void ClientTick()
        {
            if (CurrentLobbyPhase != LobbyPhase.InMatch) return;
            if (Client.World.Paused) { queuedOrders.Clear(); return; }
            Client.Tick(queuedOrders.DequeueTick());
            network.ClientManager.Broadcast(new InputBroadcast { Frames = InputPacket.Write(Client.Pending) }, Channel.Unreliable);
            ClientTicked?.Invoke();
        }
    }
}
