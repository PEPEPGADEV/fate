using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using LiteNetLib;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Vec2 = System.Numerics.Vector2;

[assembly: InternalsVisibleTo("Fbt.View.Tests")]

namespace Fbt.Net
{
    /// <summary>InputPacket bytes: the newest unacked input frames for a specific match epoch.</summary>
    public struct InputBroadcast : IBroadcast
    {
        public ArraySegment<byte> Frames;
        public byte MatchEpoch;
    }

    /// <summary>One SnapshotChunks chunk of the full state, with this client's ack and unit.</summary>
    public struct SnapshotBroadcast : IBroadcast
    {
        public ArraySegment<byte> Chunk;
        public uint Ack;
        public int OwnUnit;
        public bool ServerPaused;
        public int ServerPauseTeam;
        public byte MatchEpoch;
        public uint Sequence;
    }

    /// <summary>Shared multicast snapshot chunk serialized once for all remote clients; Chunk 0 carries compact per-client Ack/OwnUnit metadata.</summary>
    public struct SnapshotChunkBroadcast : IBroadcast
    {
        public ArraySegment<byte> Chunk;
        public ArraySegment<byte> ClientMeta;
        public bool ServerPaused;
        public int ServerPauseTeam;
        public byte MatchEpoch;
        public uint Sequence;
    }

    /// <summary>Low-frequency reliable Death Recap sync sent only when hero death recaps change (death, rematch, reconnect).</summary>
    public struct DeathRecapBroadcast : IBroadcast
    {
        public byte MatchEpoch;
        public long Tick;
        public byte[] Data;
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
        ToggleMasterPassive = 10,
        BuyMasterSeal = 11,
        RefreshMasterSeals = 12,
        ToggleAbilityMode = 13,
        SelectBountyTarget = 14,
        SelectRoundRule = 15,
        TransferGold = 16,
        TransferItem = 17,
        CombineItems = 18,
        BuyDuelOffer = 19,
        AcknowledgeEventBriefing = 20,
        PlaceDuelBet = 21,
        BuyDuelBlackMarketItem = 22,
        SelectMasterRoute = 23,
        PrepareCommandBook = 24,
        SelectTriadRole = 25,
        VoteSkipEventBriefing = 26,
        TriadRepair = 27,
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
            public double LastPauseToggleTime = -10.0;
            public MapPingRateLimiter PingLimiter = new MapPingRateLimiter();
            public ChatRateLimiter ChatLimiter = new ChatRateLimiter();
        }

        [SerializeField] NetworkManager network;

        readonly List<Player> players = new List<Player>();
        readonly MemoryStream stateBuffer = new MemoryStream(2048);
        readonly List<ArraySegment<byte>> snapshotChunks = new List<ArraySegment<byte>>(4);
        readonly List<byte[]> snapshotChunkBuffers = new List<byte[]>(4);
        readonly SnapshotCompressor snapshotCompressor = new SnapshotCompressor();
        readonly byte[] inputPacketBuffer = new byte[InputPacket.MaxEncodedBytes];
        BinaryWriter stateWriter;
        readonly MemoryStream deathRecapBuffer = new MemoryStream(512);
        BinaryWriter deathRecapWriter;
        readonly List<InputFrame> receivedFrames = new List<InputFrame>();
        readonly HashSet<NetworkConnection> remoteBroadcastConns = new HashSet<NetworkConnection>();
        const int ClientMetaEntryBytes = 10; // int clientId (4) + short ownUnitId (2) + uint ack (4)
        const int MaxMulticastMetaClients = 10;
        readonly byte[] clientMetaBuffer = new byte[1 + MaxMulticastMetaClients * ClientMetaEntryBytes];
        struct MulticastMetaEntry
        {
            public byte Epoch;
            public uint Sequence;
            public uint Ack;
            public int OwnUnit;
            public bool Valid;
        }
        readonly MulticastMetaEntry[] multicastMetaCache = new MulticastMetaEntry[8];
        byte lastKnownMulticastEpoch;
        uint lastKnownMulticastAck;
        int lastKnownMulticastOwnUnit = -1;
        bool hasLastKnownMulticastMeta;
        // Leaves room inside the 1164 B FishNet PacketBundle for Chunk 0's shared ClientMeta table (<= 101 B) + broadcast header (~22 B).
        const int BroadcastOverhead = 144;
        // Stay below PPPoE/Radmin VPN tunnel MTU (~1300-1360 B outer) to avoid UDP IP fragmentation (1020 + 144 = 1164 B bundle MTU).
        const int MaxSafeVpnChunkBytes = 1020;
        static readonly double InvStopwatchFrequency = 1.0 / Stopwatch.Frequency;
        static readonly FieldInfo TimeManagerTimingTypeField =
            typeof(TimeManager).GetField("_timingType", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo TugboatNetManagerField =
            typeof(CommonSocket).GetField("NetManager", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly Action<TransportManager, bool> TransportIterateOutgoing = ResolveTransportIterateOutgoing();
        static bool loggedMissingTimingTypeField;
        static bool loggedMissingNetManagerField;
        static bool loggedMissingIterateOutgoing;
        internal static double NetNowSeconds => Stopwatch.GetTimestamp() * InvStopwatchFrequency;
        Tugboat cachedTugboat;
        CommonSocket cachedServerSocket;
        NetManager cachedServerNetManager;
        CommonSocket cachedClientSocket;
        NetManager cachedClientNetManager;
        bool pendingServerSocketFlush;
        bool pendingClientSocketFlush;
        bool pendingRemoteSnapshotBroadcast;
        int lastInputBroadcastFrame = -1;
        SnapshotAssembler snapshots;
        Simulation server;
        readonly ClientOrderQueue queuedOrders = new ClientOrderQueue();
        Action onEpochResetCallback;
        bool hadRemotePeer;
        long serverNetFrame;
        long pausedNetFrame;
        byte serverMatchEpoch;
        byte clientMatchEpoch;
        bool hasClientMatchEpoch;
        long lastServerSnapshotTick = -1;
        uint lastClientSnapshotSeq;
        uint serverSnapshotSeq;
        bool cachedPausedSnapshotValid;
        bool pausedSnapshotDirty = true;
        uint cachedPausedSnapshotSeq;
        long cachedPausedTick = -1;
        byte cachedPausedEpoch;
        bool cachedPausedFlag;
        sbyte cachedPausedTeam = -1;
        bool cachedBriefingActive;
        ulong cachedBriefingRequiredMask;
        ulong cachedBriefingAckMask;
        ulong cachedBriefingSkipVoteMask;
        byte cachedBriefingOpenSeq;
        byte cachedBriefingSkipSeq;
        int lastSentSnapRawBytes;
        int lastSentSnapCompBytes;
        long recvSnapAccumTick = -1;
        uint recvSnapAccumSeq;
        int recvSnapAccumCompBytes;
        int recvSnapAccumChunks;
        uint lastBroadcastDeathRecapVersion;
        byte[] pendingDeathRecapData;
        byte pendingDeathRecapEpoch;
        long pendingDeathRecapTick;
        bool hasPendingDeathRecap;

        /// <summary>Optional map spawn resolver (team, slotIndex -> sim XY); set by MapWorld.</summary>
        public static Func<int, int, Vec2?> SpawnResolver;
        /// <summary>Optional map geometry resolver (team0Spawn, team1Spawn, fixedZoneCenter, captureZoneGrid); set by MapWorld.</summary>
        public static Func<(Vec2 team0Spawn, Vec2 team1Spawn, Vec2? zoneCenter, Vec2[] zoneGrid)?> MatchGeometryResolver;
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
            if (server != null)
            {
                if (ActiveNav == null) server.ReleaseDynamicOverlay();
                server.Nav = ActiveNav;
                if (ActiveNav != null) server.WarmupNavigation();
            }
            if (Client != null)
            {
                Client.Nav = ActiveNav;
                if (server == null && ActiveNav != null) Client.WarmupNavigation();
            }
        }

        public NetworkManager Network => network;
        ClientPrediction clientPrediction;
        /// <summary>Client mirror on the unified server timeline; null while not connected.</summary>
        public ClientPrediction Client
        {
            get => clientPrediction;
            private set
            {
                if (ReferenceEquals(clientPrediction, value)) return;
                clientPrediction?.ReleaseDynamicOverlay();
                clientPrediction = value;
                if (clientPrediction != null && server == null)
                    clientPrediction.WarmupNavigation();
            }
        }
        /// <summary>Real network round-trip time in milliseconds (0 on local host; sub-ms ack RTT on active clients, FishNet fallback for spectators).</summary>
        public double PingMs
        {
            get
            {
                if (server != null || (Client != null && Client.IsLocalHost)) return 0.0;
                if (Client == null) return 0.0;
                if (Client.HasMeasuredRtt) return Client.SmoothedRttMs;
                return network != null && network.TimeManager != null ? network.TimeManager.RoundTripTime : 0.0;
            }
        }
        public string SelectedHero { get; set; } = Loadouts.Ikki;
        public string SelectedMaster { get; set; } = Loadouts.Kiritsugu;

        /// <summary>Server-side WTF mode (no cooldowns); synced to all clients via snapshot and toggleable in Test Mode.</summary>
        public bool Wtf
        {
            get => (server ?? Client?.World)?.Wtf ?? false;
            set => SetTestWtf(value);
        }
        /// <summary>F10 sandbox tools &amp; debug inspection are allowed in offline Polygon, solo hosted matches, or host-enabled Multiplayer Test Mode.</summary>
        public bool CanPreview => soloSandboxSession
            || multiplayerTestMode
            || (!hadRemotePeer && network != null && network.IsHostStarted && network.ServerManager.Clients.Count == 1);
        /// <summary>Host-local Time.timeScale slow-motion preview (offline Polygon or solo host only, never desyncing remote peers).</summary>
        public bool CanAdjustPreviewSpeed => soloSandboxSession
            || (!hadRemotePeer && network != null && network.IsHostStarted && network.ServerManager.Clients.Count == 1);
        /// <summary>Direct foreign-unit piloting (host in Polygon, solo host, or host in Multiplayer Test Mode for unowned bots).</summary>
        public bool CanCommandForeignUnits => soloSandboxSession
            || (IsHostAuthority && (multiplayerTestMode || (!hadRemotePeer && network != null && network.IsHostStarted && network.ServerManager.Clients.Count == 1)));
        public bool IsSessionActive => soloSandboxSession
            || (network != null && (network.ServerManager.Started || network.ClientManager.Started))
            || HasPendingSessionStart;
        public bool IsHostAuthority => soloSandboxSession
            || (network != null && (network.IsHostStarted || network.ServerManager.Started));

        public bool ShowHitboxes { get; set; }
        public bool PreviewPodium { get; set; }
        public TrainingDummyState TestDummy => server?.Dummy ?? Client?.World.Dummy;

        // shortcut: local host only; synchronize the rate with clients before multiplayer previews.
        public float PreviewSpeed
        {
            get => previewSpeed;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.1f || value > 1f)
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (value != 1f && !CanAdjustPreviewSpeed) return;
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
            if (previewSpeed != 1f && !CanAdjustPreviewSpeed) PreviewSpeed = 1f;
            if ((ShowHitboxes || PreviewPodium) && !CanPreview && IsSessionActive)
            {
                ShowHitboxes = false;
                PreviewPodium = false;
            }
            FlushDeferredRemoteSnapshot(iterateOutgoing: true);
            FlushPendingTransportSends();
            if (Client != null && Client.ShouldAdvanceRemote)
            {
                int perfTok = PerfSpikeTracker.BeginScope(PerfScope.NetRead);
                try { Client.Remote.Advance(NetNowSeconds); }
                catch (InvalidDataException ex) { Debug.LogWarning($"Dropped invalid buffered snapshot: {ex.Message}"); }
                finally { PerfSpikeTracker.EndScope(PerfScope.NetRead, perfTok); }
                Client.SyncDelusionIllusion();
                PerfSpikeTracker.SetNetStarving(Client.Remote.IsStarving);
                TryApplyPendingDeathRecap();
            }
            if (!CanPreview && network != null && network.IsHostStarted)
                foreach (var player in players)
                    if (player.Unit != player.HomeUnit && player.HomeUnit != null) SwitchTestHero(player, player.HomeUnit);
            UpdateLobbyAndDraft(Time.unscaledDeltaTime);
        }

        void LateUpdate()
        {
            FlushDeferredRemoteSnapshot(iterateOutgoing: false);
            TryFlushImmediateClientOrders();
            if (!pendingServerSocketFlush && !pendingClientSocketFlush) return;
            if (network != null && network.TransportManager != null)
            {
                if (TransportIterateOutgoing != null)
                {
                    int netTok = PerfSpikeTracker.BeginScope(PerfScope.NetWrite);
                    try
                    {
                        if (pendingServerSocketFlush && network.ServerManager.Started)
                            TransportIterateOutgoing(network.TransportManager, true);
                        if (pendingClientSocketFlush && network.ClientManager.Started)
                            TransportIterateOutgoing(network.TransportManager, false);
                    }
                    finally
                    {
                        PerfSpikeTracker.EndScope(PerfScope.NetWrite, netTok);
                    }
                }
                else if (!loggedMissingIterateOutgoing)
                {
                    loggedMissingIterateOutgoing = true;
                    Debug.LogWarning("FishNet TransportManager.IterateOutgoing(bool) was not found; late-frame flush is deferred to next Update.");
                }
            }
            FlushPendingTransportSends();
        }

        public bool StartQuickPlay()
        {
            if (IsNetworkActiveOrStopping())
            {
                pendingStart = PendingStart.QuickHost;
                pendingJoinAddress = null;
                StopActiveNetwork();
                return true;
            }
            return StartOfflineSoloSandbox();
        }

        public bool StartLobbyRoom()
        {
            if (network == null) return false;
            if (soloSandboxSession) StopOfflineSoloSandbox();
            CurrentLobbyPhase = LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            if (IsNetworkActiveOrStopping())
            {
                pendingStart = PendingStart.LobbyHost;
                pendingJoinAddress = null;
                StopActiveNetwork();
                return true;
            }
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            stoppingNetwork = false;
            startingSession = true;
            var transport = network.TransportManager != null ? network.TransportManager.Transport : null;
            try
            {
                if (!TryStartServerVerified(transport))
                {
                    CurrentLobbyPhase = LobbyPhase.PreMatch;
                    return false;
                }
                if (!network.ClientManager.StartConnection("127.0.0.1"))
                {
                    network.ServerManager.StopConnection(true);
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
            if (soloSandboxSession) StopOfflineSoloSandbox();
            string trimmed = address.Trim();
            CurrentLobbyPhase = LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            if (IsNetworkActiveOrStopping())
            {
                pendingStart = PendingStart.JoinClient;
                pendingJoinAddress = trimmed;
                StopActiveNetwork();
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
            else if (mode == PendingStart.QuickHost) StartOfflineSoloSandbox();
            else StartLobbyRoom();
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
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            if (soloSandboxSession)
            {
                StopOfflineSoloSandbox();
                return;
            }
            if (network == null) return;
            CurrentLobbyPhase = LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            StopActiveNetwork();
            ResetSoloTestSelection();
            ResetPreviewOverlays();
        }

        public void RequestBuyRelic() => SendMatchAction(MatchActionKind.BuyRelic, 0, 0);
        public void RequestBuyShopItem(ItemId item) => SendMatchAction(MatchActionKind.BuyShopItem, (int)item, 0);
        public void RequestBlackMarketBid(int lotIndex, int amount) => SendMatchAction(MatchActionKind.BlackMarketBid, lotIndex, amount);
        public void RequestSpendGrailBoon(int boon) => SendMatchAction(MatchActionKind.SpendGrailBoon, boon, 0);
        public void RequestUnlockTalent(int nodeIndex) => SendMatchAction(MatchActionKind.UnlockTalent, nodeIndex, 0);
        public void RequestTransferStash() => SendMatchAction(MatchActionKind.TransferStash, 0, 0);
        public void RequestSwapItemSlots(int fromSlot, int toSlot) => SendMatchAction(MatchActionKind.SwapItemSlots, fromSlot, toSlot);
        public void RequestSellItem(int slot, bool wholeStack = false) => SendMatchAction(MatchActionKind.SellItem, slot, wholeStack ? 1 : 0);
        public void RequestDiscardItem(int slot) => SendMatchAction(MatchActionKind.DiscardItem, slot, 0);
        public void RequestToggleMasterPassive() => SendMatchAction(MatchActionKind.ToggleMasterPassive, 0, 0);
        public void RequestBuyMasterSeal() => SendMatchAction(MatchActionKind.BuyMasterSeal, 0, 0);
        public void RequestRefreshMasterSeals() => SendMatchAction(MatchActionKind.RefreshMasterSeals, 0, 0);
        public void RequestToggleAbilityMode(int abilityIndex, bool isMaster = false) =>
            SendMatchAction(MatchActionKind.ToggleAbilityMode, abilityIndex, isMaster ? 1 : 0);
        public void RequestSelectBountyTarget(int targetUnitId) => SendMatchAction(MatchActionKind.SelectBountyTarget, targetUnitId, 0);
        public void RequestSelectRoundRule(int ruleId, int activationSeconds) => SendMatchAction(MatchActionKind.SelectRoundRule, ruleId, activationSeconds);
        public void RequestTransferGold(int recipientUnitId, int amount) => SendMatchAction(MatchActionKind.TransferGold, recipientUnitId, amount);
        public void RequestTransferItem(int fromSlot, int recipientUnitId, bool wholeStack = false) =>
            SendMatchAction(MatchActionKind.TransferItem, (fromSlot & 0xFF) | (wholeStack ? 0x100 : 0), recipientUnitId);
        public void RequestCombineItems(int slotA, int slotB) => SendMatchAction(MatchActionKind.CombineItems, slotA, slotB);
        public void RequestBuyDuelOffer(DuelMerchantOffer offer) => SendMatchAction(MatchActionKind.BuyDuelOffer, (int)offer, 0);
        public void RequestPlaceDuelBet(int targetTeam, int amount) => SendMatchAction(MatchActionKind.PlaceDuelBet, targetTeam, amount);
        public void RequestBuyDuelBlackMarketItem(ItemId item) => SendMatchAction(MatchActionKind.BuyDuelBlackMarketItem, (int)item, 0);
        public void RequestSelectTriadRole(TriadRole role) => SendMatchAction(MatchActionKind.SelectTriadRole, (int)role, 0);
        public void RequestTriadRepair(TriadMalfunction malfunction) => SendMatchAction(MatchActionKind.TriadRepair, (int)malfunction, 0);
        public void RequestSelectMasterRoute(int routeId) => SendMatchAction(MatchActionKind.SelectMasterRoute, routeId, 0);
        public void RequestAcknowledgeEventBriefing() => SendMatchAction(MatchActionKind.AcknowledgeEventBriefing, 0, 0);
        public void RequestVoteSkipEventBriefing() => SendMatchAction(MatchActionKind.VoteSkipEventBriefing, 0, 0);
        public void RequestPrepareCommandBook(int slotIndex, int condSlot, int effSlot, int powSlot) =>
            SendMatchAction(MatchActionKind.PrepareCommandBook,
                ((condSlot + 1) & 0xF) | (((effSlot + 1) & 0xF) << 4) | (((powSlot + 1) & 0xF) << 8), slotIndex);
        public void RequestSelectCommandBookSlot(int slotIndex) =>
            SendMatchAction(MatchActionKind.PrepareCommandBook, slotIndex, 10);

        void SendMatchAction(MatchActionKind kind, int arg0, int arg1)
        {
            if (Client != null && Client.IsDelusionIllusionActive)
            {
                // Victim trapped in a local delusion illusion applies harmless combat UI toggles locally
                // without ever mutating real server economy, shop, talents, or hero state.
                var illWorld = Client.World;
                var illOwn = Client.OwnUnit;
                if (illWorld != null && illOwn != null && !illWorld.IsSimulationPaused)
                {
                    switch (kind)
                    {
                        case MatchActionKind.ToggleAbilityMode:
                            illWorld.ToggleAbilityMode(arg1 != 0 ? (illOwn.Kind == UnitKind.Master ? illOwn : illWorld.GetMaster(illOwn)) : illOwn, arg0);
                            break;
                        case MatchActionKind.SelectBountyTarget:
                            illWorld.SelectBountyTarget(illOwn, arg0);
                            break;
                        case MatchActionKind.SelectRoundRule:
                            illWorld.SelectRoundRule(illOwn, arg0, arg1);
                            break;
                        case MatchActionKind.SelectMasterRoute:
                            illWorld.SelectMasterRoute(illOwn, arg0);
                            break;
                        case MatchActionKind.PrepareCommandBook:
                            if (arg1 == 10) illWorld.SelectCommandBookSlot(illOwn, arg0);
                            else illWorld.PrepareCommandBook(illOwn, (arg0 & 0xF) - 1, ((arg0 >> 4) & 0xF) - 1, ((arg0 >> 8) & 0xF) - 1, arg1);
                            break;
                    }
                }
                return;
            }
            if (soloSandboxSession)
            {
                if (server == null || server.Paused || CurrentLobbyPhase != LobbyPhase.InMatch) return;
                if (server.IsEventBriefingPaused
                    && kind != MatchActionKind.AcknowledgeEventBriefing
                    && kind != MatchActionKind.VoteSkipEventBriefing) return;
                ApplyMatchAction(FindLocalHostPlayer(), kind, arg0, arg1, isLocalClient: true);
                return;
            }
            if (Client == null || !hasClientMatchEpoch || CurrentLobbyPhase != LobbyPhase.InMatch || !IsClientAuthenticated) return;
            network.ClientManager.Broadcast(new MatchActionBroadcast
            {
                Kind = (byte)kind, Arg0 = arg0, Arg1 = arg1, MatchEpoch = clientMatchEpoch,
            }, Channel.Reliable);
            pendingClientSocketFlush = true;
        }

        void OnDisable()
        {
            if (previewSpeed != 1f) PreviewSpeed = 1f;
        }

        /// <summary>Fires inside FishNet TimeManager.OnUpdate right before IncreaseTick/OnTick so PlayerInput queues orders before the current frame's 60 Hz tick.</summary>
        public event Action BeforeNetworkTick;
        public event Action ClientTicked;
        public event Action SnapshotApplied;

        public void QueueOrder(Order order, bool continuous = false, int commandUnitId = -1)
        {
            if (!TryQueueSoloUnitOrder(order, continuous, commandUnitId)) queuedOrders.Enqueue(order, continuous);
        }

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
            foreach (var hero in Loadouts.SandboxHeroes)
            foreach (var file in new[] { hero, hero + "_abilities" })
            {
                string path = $"npc/heroes/{hero}/{file}.kv";
                var text = Resources.Load<TextAsset>(path) ?? throw new InvalidOperationException($"Hero data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
            foreach (var file in new[] { "master_units", "common_abilities", "kiritsugu", "rin", "ilyasviel", "len", "shiro", "dark_sakura" })
            {
                string path = $"npc/masters/{file}.kv";
                var text = Resources.Load<TextAsset>(path) ?? throw new InvalidOperationException($"Master data Resources/{path}.txt is missing.");
                HeroData.Load(text.text);
            }
            foreach (var file in new[]
            {
                "hero_relics", "zelretch_sword", "pig_brick", "fate_pig",
                "guard_charm", "vanish_step", "kaleidoscope", "tohsaka_tokiomi", "bat", "kawarimi", "wards",
                "dante_clock", "strashilka", "black_market_guard", "blink_dagger", "teteriv_beer",
                "contract", "dust_of_appearance", "doom_shroom", "squash", "craft_beer", "hitogami_rat",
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
            EnableVariableNetworkTiming(network.TimeManager);
            network.ServerManager.SetRemoteClientTimeout(RemoteTimeoutType.Development, 15);
            if (network.TransportManager != null && !network.IsServerStarted && !network.IsClientStarted)
            {
                int currentLowest = network.TransportManager.GetLowestMTU((byte)Channel.Unreliable);
                int targetBundleMtu = MaxSafeVpnChunkBytes + BroadcastOverhead;
                if (currentLowest > targetBundleMtu)
                    network.TransportManager.SetMTUReserve(network.TransportManager.GetMTUReserve() + (currentLowest - targetBundleMtu));
            }
            var transport = network.TransportManager != null ? network.TransportManager.Transport : null;
            if (transport != null)
            {
                transport.SetTimeout(15f, asServer: true);
                transport.SetTimeout(15f, asServer: false);
            }
            network.ServerManager.OnServerConnectionState += OnServerState;
            network.ServerManager.OnRemoteConnectionState += OnRemoteState;
            network.ClientManager.OnClientConnectionState += OnClientState;
            network.ClientManager.OnAuthenticated += OnClientAuthenticated;
            network.ServerManager.RegisterBroadcast<MatchActionBroadcast>(OnMatchAction);
            network.ServerManager.RegisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.RegisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            network.ClientManager.RegisterBroadcast<SnapshotChunkBroadcast>(OnSnapshotChunk);
            network.ClientManager.RegisterBroadcast<DeathRecapBroadcast>(OnDeathRecap);
            RegisterLobbyBroadcasts();
            RegisterPingBroadcasts();
            RegisterChatBroadcasts();
            network.TimeManager.OnUpdate += OnBeforeNetworkTick;
            network.TimeManager.OnTick += OnTick;
        }

        void OnDestroy()
        {
            instances.Remove(this);
            Client = null;
            server?.ReleaseDynamicOverlay();
            server = null;
            if (network == null) return;
            network.ServerManager.OnServerConnectionState -= OnServerState;
            network.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            network.ClientManager.OnClientConnectionState -= OnClientState;
            network.ClientManager.OnAuthenticated -= OnClientAuthenticated;
            network.ServerManager.UnregisterBroadcast<MatchActionBroadcast>(OnMatchAction);
            network.ServerManager.UnregisterBroadcast<InputBroadcast>(OnInput);
            network.ClientManager.UnregisterBroadcast<SnapshotBroadcast>(OnSnapshot);
            network.ClientManager.UnregisterBroadcast<SnapshotChunkBroadcast>(OnSnapshotChunk);
            network.ClientManager.UnregisterBroadcast<DeathRecapBroadcast>(OnDeathRecap);
            UnregisterLobbyBroadcasts();
            UnregisterPingBroadcasts();
            UnregisterChatBroadcasts();
            network.TimeManager.OnUpdate -= OnBeforeNetworkTick;
            network.TimeManager.OnTick -= OnTick;
        }

        void OnMatchAction(NetworkConnection conn, MatchActionBroadcast msg, Channel channel)
        {
            try
            {
                if (server == null || server.Paused || CurrentLobbyPhase != LobbyPhase.InMatch || msg.MatchEpoch != serverMatchEpoch) return;
                var kind = (MatchActionKind)msg.Kind;
                if (server.IsEventBriefingPaused
                    && kind != MatchActionKind.AcknowledgeEventBriefing
                    && kind != MatchActionKind.VoteSkipEventBriefing) return;
                ApplyMatchAction(FindPlayerByConnection(conn), kind, msg.Arg0, msg.Arg1, conn != null && conn.IsLocalClient);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void ApplyMatchAction(Player player, MatchActionKind kind, int arg0, int arg1, bool isLocalClient)
        {
            if (player?.Unit == null) return;
            if (kind == MatchActionKind.AcknowledgeEventBriefing || kind == MatchActionKind.VoteSkipEventBriefing)
            {
                SyncEventBriefingHumanMask();
                var ackHero = player.HomeUnit ?? player.Unit;
                byte prevSkipSeq = server.Rounds.EventBriefing.SkipSeq;
                bool briefingChanged = kind == MatchActionKind.VoteSkipEventBriefing
                    ? server.VoteSkipEventBriefing(ackHero)
                    : server.AcknowledgeEventBriefing(ackHero);
                if (briefingChanged)
                {
                    if (server.Rounds.EventBriefing.SkipSeq != prevSkipSeq)
                        BroadcastEventSkippedSystemChat();
                    if (soloSandboxSession) SyncLocalHostDirect(player, isTickStep: false);
                    else BroadcastSnapshots();
                }
                return;
            }
            var actionUnit = isLocalClient && CanRunSoloTest() ? ResolveSoloActionUnit(player) : player.Unit;
            // Possessed victims' real server actions are ignored while their mind is trapped in a delusion illusion.
            if (actionUnit != null && actionUnit.PossessedByHeroId >= 0)
                return;
            bool changed = kind switch
            {
                MatchActionKind.BuyRelic => server.BuyHeroRelic(actionUnit),
                MatchActionKind.BuyShopItem => arg0 >= 1 && arg0 <= (int)ItemCatalog.MaxItemId
                    && server.BuyShopItem(actionUnit, (ItemId)arg0),
                MatchActionKind.BlackMarketBid => server.PlaceBlackMarketBid(actionUnit, arg0, arg1),
                MatchActionKind.SpendGrailBoon => server.SpendHolyGrailShard(actionUnit, arg0),
                MatchActionKind.UnlockTalent => server.UnlockTalent(actionUnit, arg0),
                MatchActionKind.TransferStash => server.TransferStashToInventory(actionUnit),
                MatchActionKind.SwapItemSlots => server.SwapItemSlots(actionUnit, arg0, arg1),
                MatchActionKind.SellItem => server.SellItem(actionUnit, arg0, arg1 != 0),
                MatchActionKind.DiscardItem => server.DiscardItem(actionUnit, arg0),
                MatchActionKind.ToggleMasterPassive => server.ToggleMasterPassive(actionUnit),
                MatchActionKind.BuyMasterSeal => server.BuyMasterSeal(actionUnit),
                MatchActionKind.RefreshMasterSeals => server.RefreshMasterSeals(actionUnit),
                MatchActionKind.ToggleAbilityMode => server.ToggleAbilityMode(
                    arg1 != 0 ? (actionUnit.Kind == UnitKind.Master ? actionUnit : server.GetMaster(actionUnit)) : actionUnit,
                    arg0),
                MatchActionKind.SelectBountyTarget => server.SelectBountyTarget(actionUnit, arg0),
                MatchActionKind.SelectRoundRule => server.SelectRoundRule(actionUnit, arg0, arg1),
                MatchActionKind.TransferGold => server.GetUnit(arg0) is Unit goldTarget
                    && server.TransferGold(actionUnit, goldTarget, arg1),
                MatchActionKind.TransferItem => (arg0 & ~0x1FF) == 0 && server.GetUnit(arg1) is Unit itemTarget
                    && server.TransferItem(actionUnit, arg0 & 0xFF, itemTarget, (arg0 & 0x100) != 0),
                MatchActionKind.CombineItems => server.CombineItemSlots(actionUnit, arg0, arg1),
                MatchActionKind.BuyDuelOffer => arg0 >= (int)DuelMerchantOffer.HorseMotivation
                    && arg0 <= (int)DuelMerchantOffer.BigBob
                    && server.BuyDuelOffer(actionUnit, (DuelMerchantOffer)arg0),
                MatchActionKind.PlaceDuelBet => (arg0 == 0 || arg0 == 1) && arg1 > 0
                    && server.PlaceDuelBet(actionUnit, arg0, arg1),
                MatchActionKind.BuyDuelBlackMarketItem => arg0 > 0 && arg0 <= (int)ItemCatalog.MaxItemId
                    && server.BuyDuelBlackMarketItem(actionUnit, (ItemId)arg0),
                MatchActionKind.SelectMasterRoute => server.SelectMasterRoute(actionUnit, arg0),
                MatchActionKind.SelectTriadRole => arg0 >= 0 && arg0 <= (int)TriadRole.Legs
                    && server.SelectTriadRole(actionUnit, (TriadRole)arg0),
                MatchActionKind.TriadRepair => DuelState.IsSingleMalfunction((TriadMalfunction)arg0)
                    && server.RepairTriadMalfunction(actionUnit, (TriadMalfunction)arg0),
                MatchActionKind.PrepareCommandBook => arg1 == 10
                    ? (arg0 >= -1 && arg0 < 3 && server.SelectCommandBookSlot(actionUnit, arg0))
                    : (arg1 >= -1 && arg1 <= 1 && (arg0 & ~0xFFF) == 0
                        && server.PrepareCommandBook(actionUnit, (arg0 & 0xF) - 1, ((arg0 >> 4) & 0xF) - 1, ((arg0 >> 8) & 0xF) - 1, arg1)),
                _ => false,
            };
            if (changed)
            {
                if (isLocalClient && CanRunSoloTest()) RefreshTestControl(player);
                else if (isLocalClient) SyncLocalHostDirect(player, isTickStep: false);
                if (!soloSandboxSession) BroadcastSnapshots();
            }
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
            uint zoneSeed = unchecked((uint)Environment.TickCount ^ (uint)Guid.NewGuid().GetHashCode());
            server.StartMatch(s0, s1, geom?.zoneCenter,
                startRoundImmediately: false, buyTime: buyTime,
                captureZoneGrid: geom?.zoneGrid,
                zoneActivationDelay: RoundState.DefaultZoneActivationDelay,
                zoneRngSeed: zoneSeed);
            server.Rounds.UniversalShop = CanPreview;
            server.Rounds.NoTimeLimit = CanPreview;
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

        Player FindPlayerByConnection(NetworkConnection conn)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Connection == conn) return players[i];
            return null;
        }

        void OnInput(NetworkConnection conn, InputBroadcast msg, Channel channel)
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.NetRead);
            try
            {
                if (server == null || server.IsSimulationPaused || CurrentLobbyPhase != LobbyPhase.InMatch) return;
                var player = FindPlayerByConnection(conn);
                if (player?.Unit == null) return;
                TryEnqueueEpochInputs(player.Inputs, serverMatchEpoch, server.IsSimulationPaused, msg, receivedFrames);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.NetRead, perfTok);
            }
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
            uint unusedSeq = 0;
            return ApplySnapshotPacket(
                ref client, ref assembler, ref hasEpoch, ref clientEpoch,
                ref lastSnapshotTick, ref unusedSeq, msg, now, nav,
                out enteredMatch, out _, out _, onEpochReset, requireEpochAdvance);
        }

        internal static bool ApplySnapshotPacket(
            ref ClientPrediction client,
            ref SnapshotAssembler assembler,
            ref bool hasEpoch,
            ref byte clientEpoch,
            ref long lastSnapshotTick,
            ref uint lastSnapshotSeq,
            SnapshotBroadcast msg,
            double now,
            MapNavGrid nav,
            out bool enteredMatch,
            out int assembledRawBytes,
            out bool chunkAccepted,
            Action onEpochReset = null,
            bool requireEpochAdvance = false)
        {
            enteredMatch = false;
            assembledRawBytes = 0;
            chunkAccepted = false;
            if (client == null || assembler == null) return false;
            if (!SnapshotChunks.TryReadTick(msg.Chunk, out long chunkTick)) return false;
            if (hasEpoch)
            {
                sbyte epochDiff = (sbyte)(msg.MatchEpoch - clientEpoch);
                if (epochDiff < 0 || (requireEpochAdvance && epochDiff == 0)) return false;
                if (epochDiff > 0)
                {
                    clientEpoch = msg.MatchEpoch;
                    client.ReleaseDynamicOverlay();
                    client = new ClientPrediction(nav);
                    client.WarmupNavigation();
                    assembler = new SnapshotAssembler();
                    lastSnapshotTick = -1;
                    lastSnapshotSeq = 0;
                    onEpochReset?.Invoke();
                }
            }
            else
            {
                hasEpoch = true;
                clientEpoch = msg.MatchEpoch;
            }

            if (chunkTick >= 0 && chunkTick == lastSnapshotTick && msg.OwnUnit != client.OwnUnitId)
                assembler.AllowRetransmit(chunkTick);

            bool assembled = assembler.TryAdd(msg.Chunk, msg.Sequence, out var state, out chunkAccepted);
            sbyte wantPauseTeam = msg.ServerPaused && msg.ServerPauseTeam >= -1 && msg.ServerPauseTeam <= 2
                ? (sbyte)msg.ServerPauseTeam : (sbyte)-1;
            if (!assembled)
            {
                bool sameLatestSeq = msg.Sequence != 0 && msg.Sequence == lastSnapshotSeq && chunkTick == lastSnapshotTick;
                if ((chunkAccepted || msg.Sequence == 0 || sameLatestSeq) && lastSnapshotTick >= 0 && chunkTick >= lastSnapshotTick && msg.OwnUnit == client.OwnUnitId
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
                long snapTick = state.Count >= 8 ? System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(state.Array.AsSpan(state.Offset, 8)) : -1;
                bool ingested = client.OnSnapshot(state, msg.Ack, msg.OwnUnit, now);
                if (ingested)
                {
                    client.SetPaused(msg.ServerPaused, wantPauseTeam);
                    lastSnapshotTick = snapTick;
                    lastSnapshotSeq = msg.Sequence;
                    assembledRawBytes = state.Count;
                    return true;
                }
                if (snapTick >= 0 && snapTick == lastSnapshotTick)
                {
                    if (msg.OwnUnit != client.OwnUnitId)
                    {
                        client.ResetControl(state, msg.OwnUnit, now);
                        client.SetPaused(msg.ServerPaused, wantPauseTeam);
                        lastSnapshotSeq = msg.Sequence;
                        assembledRawBytes = state.Count;
                        return true;
                    }
                    if (msg.Sequence != 0 && client.ApplySameTickUpdate(state, msg.OwnUnit))
                    {
                        client.SetPaused(msg.ServerPaused, wantPauseTeam);
                        lastSnapshotSeq = msg.Sequence;
                        assembledRawBytes = state.Count;
                        return true;
                    }
                    if (msg.ServerPaused != client.World.Paused || wantPauseTeam != client.World.PauseTeam)
                    {
                        client.SetPaused(msg.ServerPaused, wantPauseTeam);
                        lastSnapshotSeq = msg.Sequence;
                        assembledRawBytes = state.Count;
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

        static Action<TransportManager, bool> ResolveTransportIterateOutgoing()
        {
            var method = typeof(TransportManager).GetMethod(
                "IterateOutgoing", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
            return method != null
                ? (Action<TransportManager, bool>)Delegate.CreateDelegate(typeof(Action<TransportManager, bool>), method)
                : null;
        }

        static void EnableVariableNetworkTiming(TimeManager tm)
        {
            if (tm == null) return;
            if (TimeManagerTimingTypeField == null)
            {
                if (!loggedMissingTimingTypeField)
                {
                    loggedMissingTimingTypeField = true;
                    Debug.LogWarning("FishNet TimeManager._timingType field was not found; variable network timing could not be enabled.");
                }
                return;
            }
            try
            {
                var enumType = TimeManagerTimingTypeField.FieldType;
                if (enumType.IsEnum) TimeManagerTimingTypeField.SetValue(tm, Enum.ToObject(enumType, 1)); // TimingType.Variable
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Failed to set FishNet TimingType.Variable: {ex.Message}");
            }
        }

        // Drains deferred flushes right after FishNet's NetworkReaderLoop.Update() has run TryIterateData(false)
        // (which pushes queued broadcasts into LiteNetLib via Tugboat.IterateOutgoing), waking LiteNetLib's send
        // thread only on frames where packets were actually sent while leaving UpdateTime at its default 15 ms.
        void FlushPendingTransportSends()
        {
            if (!pendingServerSocketFlush && !pendingClientSocketFlush) return;
            int netTok = PerfSpikeTracker.BeginScope(PerfScope.NetWrite);
            try
            {
                bool flushServer = pendingServerSocketFlush;
                bool flushClient = pendingClientSocketFlush;
                pendingServerSocketFlush = false;
                pendingClientSocketFlush = false;
                if (network == null || network.TransportManager == null) return;
                var transport = network.TransportManager.Transport;
                if (!ReferenceEquals(cachedTugboat, transport))
                {
                    cachedTugboat = transport as Tugboat;
                    cachedServerSocket = null;
                    cachedServerNetManager = null;
                    cachedClientSocket = null;
                    cachedClientNetManager = null;
                }
                if (cachedTugboat == null) return;
                if (flushServer && network.ServerManager.Started)
                    FlushTugboatSocket(cachedTugboat.ServerSocket, ref cachedServerSocket, ref cachedServerNetManager);
                if (flushClient && network.ClientManager.Started)
                    FlushTugboatSocket(cachedTugboat.ClientSocket, ref cachedClientSocket, ref cachedClientNetManager);
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.NetWrite, netTok);
            }
        }

        static void FlushTugboatSocket(CommonSocket socket, ref CommonSocket cachedSocket, ref NetManager cachedNetManager)
        {
            if (socket == null) return;
            if (TugboatNetManagerField == null)
            {
                if (!loggedMissingNetManagerField)
                {
                    loggedMissingNetManagerField = true;
                    Debug.LogWarning("FishNet Tugboat CommonSocket.NetManager field was not found; low-latency socket flush is disabled.");
                }
                return;
            }
            if (!ReferenceEquals(cachedSocket, socket) || cachedNetManager == null || !cachedNetManager.IsRunning)
            {
                cachedSocket = socket;
                cachedNetManager = TugboatNetManagerField.GetValue(socket) as NetManager;
            }
            if (cachedNetManager != null && cachedNetManager.IsRunning)
                cachedNetManager.TriggerUpdate();
        }

        internal static bool TryReadClientMeta(ArraySegment<byte> meta, int clientId, out uint ack, out int ownUnit)
        {
            ack = 0;
            ownUnit = -1;
            if (meta.Array == null || meta.Count < 1) return false;
            int count = meta.Array[meta.Offset];
            if (meta.Count != 1 + count * ClientMetaEntryBytes) return false;
            var span = meta.Array.AsSpan(meta.Offset + 1, meta.Count - 1);
            for (int i = 0; i < count; i++)
            {
                int off = i * ClientMetaEntryBytes;
                int id = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(off, 4));
                if (id == clientId)
                {
                    ownUnit = BinaryPrimitives.ReadInt16LittleEndian(span.Slice(off + 4, 2));
                    ack = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(off + 6, 4));
                    return true;
                }
            }
            return false;
        }

        void ClearMulticastMetaCache()
        {
            Array.Clear(multicastMetaCache, 0, multicastMetaCache.Length);
            hasLastKnownMulticastMeta = false;
            lastKnownMulticastAck = 0;
            lastKnownMulticastOwnUnit = -1;
        }

        void OnSnapshotChunk(SnapshotChunkBroadcast msg, Channel channel)
        {
            try
            {
                if (server != null || network == null) return;
                var client = Client;
                if (client == null) return;
                var conn = network.ClientManager.Connection;
                if (conn == null || !conn.IsValid) return;
                uint ack;
                int ownUnit;
                int slot = (int)(msg.Sequence & 7u);
                if (msg.ClientMeta.Count > 0)
                {
                    if (!TryReadClientMeta(msg.ClientMeta, conn.ClientId, out ack, out ownUnit)) return;
                    multicastMetaCache[slot] = new MulticastMetaEntry
                    {
                        Epoch = msg.MatchEpoch,
                        Sequence = msg.Sequence,
                        Ack = ack,
                        OwnUnit = ownUnit,
                        Valid = true,
                    };
                    lastKnownMulticastEpoch = msg.MatchEpoch;
                    lastKnownMulticastAck = ack;
                    lastKnownMulticastOwnUnit = ownUnit;
                    hasLastKnownMulticastMeta = true;
                }
                else
                {
                    var cached = multicastMetaCache[slot];
                    if (cached.Valid && cached.Epoch == msg.MatchEpoch && cached.Sequence == msg.Sequence)
                    {
                        ack = cached.Ack;
                        ownUnit = cached.OwnUnit;
                    }
                    else if (hasLastKnownMulticastMeta && lastServerSnapshotTick >= 0 && lastKnownMulticastEpoch == msg.MatchEpoch)
                    {
                        ack = lastKnownMulticastAck;
                        ownUnit = lastKnownMulticastOwnUnit;
                    }
                    else
                    {
                        ack = 0;
                        ownUnit = client.OwnUnitId;
                    }
                }
                OnSnapshot(new SnapshotBroadcast
                {
                    Chunk = msg.Chunk,
                    Ack = ack,
                    OwnUnit = ownUnit,
                    ServerPaused = msg.ServerPaused,
                    ServerPauseTeam = msg.ServerPauseTeam,
                    MatchEpoch = msg.MatchEpoch,
                    Sequence = msg.Sequence,
                }, channel);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void OnSnapshot(SnapshotBroadcast msg, Channel channel)
        {
            try
            {
                // Local host syncs directly from the authoritative server simulation (zero loopback or jitter buffer).
                if (server != null) return;
                var client = Client;
                if (client == null) return;
                onEpochResetCallback ??= () =>
                {
                    queuedOrders.Clear();
                    ResetRecvSnapshotAccum();
                    ClearMulticastMetaCache();
                    if (hasPendingDeathRecap && (sbyte)(pendingDeathRecapEpoch - clientMatchEpoch) < 0)
                        ClearPendingDeathRecap();
                };
                bool hasChunkHeader = SnapshotChunks.TryReadTick(msg.Chunk, out long chunkTick);
                int chunkCount = hasChunkHeader ? (msg.Chunk.Array[msg.Chunk.Offset + 9] & 0x7F) : 0;
                bool applied;
                bool enteredMatch;
                int assembledRawBytes;
                bool chunkAccepted;
                int perfTok = PerfSpikeTracker.BeginScope(PerfScope.NetRead);
                try
                {
                    applied = ApplySnapshotPacket(
                        ref client, ref snapshots, ref hasClientMatchEpoch, ref clientMatchEpoch,
                        ref lastServerSnapshotTick, ref lastClientSnapshotSeq, msg, NetNowSeconds, ActiveNav,
                        out enteredMatch, out assembledRawBytes, out chunkAccepted, onEpochResetCallback,
                        requireEpochAdvance: CurrentLobbyPhase != LobbyPhase.InMatch);
                }
                finally
                {
                    PerfSpikeTracker.EndScope(PerfScope.NetRead, perfTok);
                }
                if (hasChunkHeader && chunkAccepted)
                {
                    if (chunkCount <= 1)
                    {
                        ResetRecvSnapshotAccum();
                    }
                    else if (chunkTick != recvSnapAccumTick || msg.Sequence != recvSnapAccumSeq)
                    {
                        recvSnapAccumTick = chunkTick;
                        recvSnapAccumSeq = msg.Sequence;
                        recvSnapAccumCompBytes = msg.Chunk.Count;
                        recvSnapAccumChunks = 1;
                    }
                    else
                    {
                        recvSnapAccumCompBytes += msg.Chunk.Count;
                        recvSnapAccumChunks++;
                    }
                }
                if (assembledRawBytes > 0)
                {
                    int compBytes = chunkCount <= 1 ? msg.Chunk.Count : recvSnapAccumCompBytes;
                    int chunks = chunkCount <= 1 ? 1 : Math.Max(chunkCount, recvSnapAccumChunks);
                    PerfSpikeTracker.SetNetSnapshotCounters(assembledRawBytes, compBytes, chunks, client.Remote.IsStarving);
                    ResetRecvSnapshotAccum();
                }
                else
                {
                    PerfSpikeTracker.SetNetStarving(client.Remote.IsStarving);
                }
                Client = client;
                if (enteredMatch && CurrentLobbyPhase != LobbyPhase.InMatch) CurrentLobbyPhase = LobbyPhase.InMatch;
                if (applied || enteredMatch) TryApplyPendingDeathRecap();
                if (applied) SnapshotApplied?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void OnDeathRecap(DeathRecapBroadcast msg, Channel channel)
        {
            try
            {
                if (server != null) return;
                if (hasClientMatchEpoch && (sbyte)(msg.MatchEpoch - clientMatchEpoch) < 0) return;
                if (hasPendingDeathRecap && (sbyte)(msg.MatchEpoch - pendingDeathRecapEpoch) < 0) return;
                pendingDeathRecapData = msg.Data;
                pendingDeathRecapEpoch = msg.MatchEpoch;
                pendingDeathRecapTick = msg.Tick;
                hasPendingDeathRecap = true;
                TryApplyPendingDeathRecap();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void ClearPendingDeathRecap()
        {
            hasPendingDeathRecap = false;
            pendingDeathRecapData = null;
            pendingDeathRecapTick = 0;
        }

        void TryApplyPendingDeathRecap()
        {
            if (!hasPendingDeathRecap || server != null || Client == null || Client.IsLocalHost
                || !hasClientMatchEpoch || pendingDeathRecapEpoch != clientMatchEpoch
                || Client.World.Units.Count == 0
                || (Client.World.Tick < pendingDeathRecapTick && !Client.World.IsSimulationPaused))
                return;
            var data = pendingDeathRecapData;
            ClearPendingDeathRecap();
            if (data == null || data.Length < 2) return;
            try
            {
                using var ms = new MemoryStream(data, writable: false);
                using var r = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true);
                Client.World.ReadDeathRecaps(r);
            }
            catch (InvalidDataException ex)
            {
                Debug.LogWarning($"Dropped invalid death recap payload: {ex.Message}");
            }
        }

        void OnBeforeNetworkTick()
        {
            try
            {
                BeforeNetworkTick?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            TryFlushImmediateClientOrders();
        }

        void OnTick()
        {
            try
            {
                if (server != null)
                {
                    EnqueueLocalHostInput();
                    ServerTick();
                    return;
                }
                if (Client != null && IsClientAuthenticated) ClientTick();
            }
            catch (Exception ex)
            {
                // Never let an exception escape into FishNet TimeManager.IncreaseTick: skipping its post-tick
                // accumulator subtraction (_elapsedTickTime -= timePerSimulation) would run OnTick every render frame.
                Debug.LogException(ex);
            }
        }

        Player FindLocalHostPlayer()
        {
            if (soloSandboxSession) return players.Count > 0 ? players[0] : null;
            for (int i = 0; i < players.Count; i++)
                if (players[i].Connected && players[i].Connection != null && players[i].Connection.IsLocalClient)
                    return players[i];
            return null;
        }

        bool IsClientAuthenticated =>
            network != null && network.ClientManager.Started && network.ClientManager.Connection.IsAuthenticated;

        static bool IsRecipientReady(Player p, bool remoteOnly = false) =>
            p != null && p.Connected && p.Connection != null && p.Connection.IsAuthenticated
            && (!remoteOnly || !p.Connection.IsLocalClient);

        bool HasRemoteAuthenticatedPlayer()
        {
            for (int i = 0; i < players.Count; i++)
                if (IsRecipientReady(players[i], remoteOnly: true))
                    return true;
            return false;
        }

        void EnqueueLocalHostInput()
        {
            if (Client == null || !hasClientMatchEpoch || CurrentLobbyPhase != LobbyPhase.InMatch) return;
            if (server.IsSimulationPaused || Client.OwnUnitId < 0 || clientMatchEpoch != serverMatchEpoch)
            {
                queuedOrders.Clear();
                soloUnitOrders.Clear();
                return;
            }
            var local = FindLocalHostPlayer();
            if (local == null) return;
            var localOrder = queuedOrders.DequeueTick();
            if (Client.IsDelusionIllusionActive)
            {
                Client.StepDelusionIllusionTick(localOrder);
                local.Inputs.Enqueue(Client.CreateLocalHostFrame(Order.None));
                return;
            }
            var frame = Client.CreateLocalHostFrame(localOrder);
            local.Inputs.Enqueue(frame);
        }

        void ServerTick()
        {
            if (CurrentLobbyPhase != LobbyPhase.InMatch || players.Count == 0) return;
            if (!server.IsSimulationPaused)
            {
                pausedNetFrame = 0;
                serverNetFrame++;
                InvalidatePausedSnapshotCache();
                int simTok = PerfSpikeTracker.BeginScope(PerfScope.Sim);
                try
                {
                    for (int i = 0; i < players.Count; i++)
                        if (players[i].Connected)
                            players[i].Inputs.ApplyTick(server, players[i].Unit);
                    ApplySoloUnitOrders();
                    server.Step();
                    if (server.IsSimulationPaused) ClearAllPlayerInputsForPause();
                    PerfSpikeTracker.IncrementSimTicks();
                }
                finally
                {
                    PerfSpikeTracker.EndScope(PerfScope.Sim, simTok);
                }
                var local = FindLocalHostPlayer();
                if (local != null) SyncLocalHostDirect(local, isTickStep: true);
                bool sendRemote = !soloSandboxSession
                    && (serverNetFrame % SnapshotChunks.TicksPerSnapshot == 0 || server.IsSimulationPaused)
                    && HasRemoteAuthenticatedPlayer();
                if (sendRemote)
                {
                    // Coalesce multi-tick catch-up steps within one Unity frame into a single remote serialize + LZ4 + send in Update().
                    QueueRemoteSnapshotBroadcast();
                }
            }
            else if (++pausedNetFrame % (Simulation.TickRate / 6) == 0)
            {
                BroadcastSnapshots(pausedHeartbeat: true);
            }
        }

        void InvalidatePausedSnapshotCache()
        {
            cachedPausedSnapshotValid = false;
            pausedSnapshotDirty = true;
            cachedPausedSnapshotSeq = 0;
            cachedPausedTick = -1;
        }

        void ResetRecvSnapshotAccum()
        {
            recvSnapAccumTick = -1;
            recvSnapAccumSeq = 0;
            recvSnapAccumCompBytes = 0;
            recvSnapAccumChunks = 0;
        }

        bool CanReuseCachedPausedSnapshot()
        {
            if (!cachedPausedSnapshotValid || pausedSnapshotDirty || server == null || snapshotChunks.Count == 0)
                return false;
            var briefing = server.Rounds.EventBriefing;
            return server.Tick == cachedPausedTick
                && serverMatchEpoch == cachedPausedEpoch
                && server.Paused == cachedPausedFlag
                && server.PauseTeam == cachedPausedTeam
                && briefing.IsActive == cachedBriefingActive
                && briefing.RequiredMask == cachedBriefingRequiredMask
                && briefing.AcknowledgedMask == cachedBriefingAckMask
                && briefing.SkipVoteMask == cachedBriefingSkipVoteMask
                && briefing.OpenSeq == cachedBriefingOpenSeq
                && briefing.SkipSeq == cachedBriefingSkipSeq;
        }

        uint NextSnapshotSequence()
        {
            if (++serverSnapshotSeq == 0) serverSnapshotSeq = 1;
            return serverSnapshotSeq;
        }

        static int SumChunkBytes(List<ArraySegment<byte>> chunks)
        {
            int sum = 0;
            for (int i = 0; i < chunks.Count; i++) sum += chunks[i].Count;
            return sum;
        }

        void QueueRemoteSnapshotBroadcast()
        {
            if (TransportIterateOutgoing != null)
                pendingRemoteSnapshotBroadcast = true;
            else
                FlushRemoteSnapshotNow();
        }

        void SerializeServerState()
        {
            stateBuffer.SetLength(0);
            stateWriter ??= new BinaryWriter(stateBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            server.WriteState(stateWriter, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: true);
            stateWriter.Flush();
        }

        void FlushDeferredRemoteSnapshot(bool iterateOutgoing)
        {
            if (!pendingRemoteSnapshotBroadcast) return;
            pendingRemoteSnapshotBroadcast = false;
            if (server == null || soloSandboxSession || CurrentLobbyPhase != LobbyPhase.InMatch
                || network == null || !network.ServerManager.Started || !HasRemoteAuthenticatedPlayer())
                return;
            FlushRemoteSnapshotNow();
            if (iterateOutgoing && TransportIterateOutgoing != null)
            {
                int netTok = PerfSpikeTracker.BeginScope(PerfScope.NetWrite);
                try { TransportIterateOutgoing(network.TransportManager, true); }
                finally { PerfSpikeTracker.EndScope(PerfScope.NetWrite, netTok); }
            }
        }

        void FlushRemoteSnapshotNow()
        {
            int netTok = PerfSpikeTracker.BeginScope(PerfScope.NetWrite);
            try
            {
                SerializeServerState();
                SendRemoteSnapshotChunks();
                SyncRemoteDeathRecapsIfDirty();
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.NetWrite, netTok);
            }
        }

        void SyncRemoteDeathRecapsIfDirty()
        {
            if (server == null || soloSandboxSession || network == null || !network.ServerManager.Started) return;
            if (server.DeathRecapVersion == lastBroadcastDeathRecapVersion) return;
            if (!HasRemoteAuthenticatedPlayer()) return;
            lastBroadcastDeathRecapVersion = server.DeathRecapVersion;
            var payload = SerializeDeathRecaps();
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (IsRecipientReady(p, remoteOnly: true))
                {
                    network.ServerManager.Broadcast(p.Connection, new DeathRecapBroadcast
                    {
                        MatchEpoch = serverMatchEpoch,
                        Tick = server.Tick,
                        Data = payload,
                    }, channel: Channel.Reliable);
                    pendingServerSocketFlush = true;
                }
            }
        }

        void SendDeathRecapToPlayer(Player p)
        {
            if (server == null || !IsRecipientReady(p, remoteOnly: true))
                return;
            network.ServerManager.Broadcast(p.Connection, new DeathRecapBroadcast
            {
                MatchEpoch = serverMatchEpoch,
                Tick = server.Tick,
                Data = SerializeDeathRecaps(),
            }, channel: Channel.Reliable);
            pendingServerSocketFlush = true;
        }

        byte[] SerializeDeathRecaps()
        {
            deathRecapBuffer.SetLength(0);
            deathRecapWriter ??= new BinaryWriter(deathRecapBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            server.WriteDeathRecaps(deathRecapWriter);
            deathRecapWriter.Flush();
            return deathRecapBuffer.ToArray();
        }

        void BroadcastSnapshots(bool pausedHeartbeat = false)
        {
            if (server == null || (!soloSandboxSession && (network == null || !network.ServerManager.Started))) return;
            var local = FindLocalHostPlayer();
            bool hasRemote = !soloSandboxSession && HasRemoteAuthenticatedPlayer();
            if (local != null) SyncLocalHostDirect(local, isTickStep: false, skipIfUnchanged: pausedHeartbeat);
            if (!hasRemote)
            {
                if (!pausedHeartbeat) InvalidatePausedSnapshotCache();
                return;
            }
            if (pausedHeartbeat)
            {
                if (pendingRemoteSnapshotBroadcast)
                {
                    pendingRemoteSnapshotBroadcast = false;
                    FlushRemoteSnapshotNow();
                    return;
                }
                if (CanReuseCachedPausedSnapshot())
                {
                    ResendCachedPausedSnapshotChunks();
                    return;
                }
                FlushRemoteSnapshotNow();
                return;
            }
            InvalidatePausedSnapshotCache();
            QueueRemoteSnapshotBroadcast();
        }

        void SyncLocalHostDirect(Player local, bool isTickStep, bool skipIfUnchanged = false)
        {
            if (server == null || local == null || Client == null) return;
            int ownUnitId = local.Unit != null ? local.Unit.Id : -1;
            sbyte pauseTeam = server.Paused ? server.PauseTeam : (sbyte)-1;
            bool epochChanged = !hasClientMatchEpoch || clientMatchEpoch != serverMatchEpoch;
            if (skipIfUnchanged && !epochChanged && Client.IsLocalHost
                && ReferenceEquals(Client.World, server)
                && lastServerSnapshotTick == server.Tick
                && Client.OwnUnitId == ownUnitId
                && Client.World.Paused == server.Paused
                && Client.World.PauseTeam == pauseTeam)
                return;

            if (epochChanged)
            {
                clientMatchEpoch = serverMatchEpoch;
                hasClientMatchEpoch = true;
                ResetClientSessionState(createClient: true, resetEpoch: false);
            }

            try
            {
                Client.SyncLocalHost(server, ownUnitId);
                Client.SetPaused(server.Paused, pauseTeam);
                lastServerSnapshotTick = server.Tick;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return;
            }

            try
            {
                if (isTickStep && !epochChanged) ClientTicked?.Invoke();
                else SnapshotApplied?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        int ResolveSnapshotChunkMtu() =>
            Math.Clamp(network.TransportManager.GetLowestMTU((byte)Channel.Unreliable) - BroadcastOverhead, 256, MaxSafeVpnChunkBytes);

        List<ArraySegment<byte>> SerializeSnapshotChunks()
        {
            cachedPausedSnapshotValid = false;
            SerializeServerState();
            SnapshotChunks.SplitSegments(stateBuffer.GetBuffer(), (int)stateBuffer.Length, ResolveSnapshotChunkMtu(), snapshotChunks, snapshotChunkBuffers, snapshotCompressor);
            return snapshotChunks;
        }

        void SendFreshSnapshotToPlayer(Player p)
        {
            if (server == null || !IsRecipientReady(p)) return;
            int netTok = PerfSpikeTracker.BeginScope(PerfScope.NetWrite);
            try
            {
                var chunks = SerializeSnapshotChunks();
                int rawBytes = (int)stateBuffer.Length;
                int compBytes = SumChunkBytes(chunks);
                PerfSpikeTracker.SetNetSnapshotCounters(rawBytes, compBytes, chunks.Count, starving: false);
                SendSnapshotChunksToPlayer(p, chunks, NextSnapshotSequence());
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.NetWrite, netTok);
            }
        }

        void ResendCachedPausedSnapshotChunks()
        {
            int netTok = PerfSpikeTracker.BeginScope(PerfScope.NetWrite);
            try
            {
                PerfSpikeTracker.SetNetSnapshotCounters(lastSentSnapRawBytes, lastSentSnapCompBytes, snapshotChunks.Count, starving: false);
                BroadcastRemoteSnapshotChunks(snapshotChunks, cachedPausedSnapshotSeq);
                SyncRemoteDeathRecapsIfDirty();
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.NetWrite, netTok);
            }
        }

        void SendRemoteSnapshotChunks()
        {
            SnapshotChunks.SplitSegments(stateBuffer.GetBuffer(), (int)stateBuffer.Length, ResolveSnapshotChunkMtu(), snapshotChunks, snapshotChunkBuffers, snapshotCompressor);
            int rawBytes = (int)stateBuffer.Length;
            int compBytes = SumChunkBytes(snapshotChunks);
            lastSentSnapRawBytes = rawBytes;
            lastSentSnapCompBytes = compBytes;
            PerfSpikeTracker.SetNetSnapshotCounters(rawBytes, compBytes, snapshotChunks.Count, starving: false);

            uint seq = NextSnapshotSequence();
            BroadcastRemoteSnapshotChunks(snapshotChunks, seq);

            if (server.IsSimulationPaused && snapshotChunks.Count > 0)
            {
                cachedPausedSnapshotValid = true;
                pausedSnapshotDirty = false;
                cachedPausedSnapshotSeq = seq;
                cachedPausedTick = server.Tick;
                cachedPausedEpoch = serverMatchEpoch;
                cachedPausedFlag = server.Paused;
                cachedPausedTeam = server.PauseTeam;
                var briefing = server.Rounds.EventBriefing;
                cachedBriefingActive = briefing.IsActive;
                cachedBriefingRequiredMask = briefing.RequiredMask;
                cachedBriefingAckMask = briefing.AcknowledgedMask;
                cachedBriefingSkipVoteMask = briefing.SkipVoteMask;
                cachedBriefingOpenSeq = briefing.OpenSeq;
                cachedBriefingSkipSeq = briefing.SkipSeq;
            }
            else
            {
                cachedPausedSnapshotValid = false;
            }
        }

        void BroadcastRemoteSnapshotChunks(List<ArraySegment<byte>> chunks, uint seq)
        {
            if (chunks.Count == 0) return;
            remoteBroadcastConns.Clear();
            int pauseTeam = server.Paused ? server.PauseTeam : -1;
            int metaCount = 0;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (!IsRecipientReady(p, remoteOnly: true)) continue;
                if (metaCount >= MaxMulticastMetaClients)
                {
                    SendSnapshotChunksToPlayer(p, chunks, seq);
                    continue;
                }
                remoteBroadcastConns.Add(p.Connection);
                int ownUnitId = p.Unit != null ? p.Unit.Id : -1;
                int off = 1 + metaCount * ClientMetaEntryBytes;
                var entrySpan = clientMetaBuffer.AsSpan(off, ClientMetaEntryBytes);
                BinaryPrimitives.WriteInt32LittleEndian(entrySpan.Slice(0, 4), p.Connection.ClientId);
                BinaryPrimitives.WriteInt16LittleEndian(entrySpan.Slice(4, 2), (short)ownUnitId);
                BinaryPrimitives.WriteUInt32LittleEndian(entrySpan.Slice(6, 4), p.Inputs.LastApplied);
                metaCount++;
            }
            if (metaCount == 0) return;
            clientMetaBuffer[0] = (byte)metaCount;
            var metaSeg = new ArraySegment<byte>(clientMetaBuffer, 0, 1 + metaCount * ClientMetaEntryBytes);
            for (int c = 0; c < chunks.Count; c++)
            {
                network.ServerManager.Broadcast(remoteBroadcastConns, new SnapshotChunkBroadcast
                {
                    Chunk = chunks[c],
                    ClientMeta = c == 0 ? metaSeg : default,
                    ServerPaused = server.Paused,
                    ServerPauseTeam = pauseTeam,
                    MatchEpoch = serverMatchEpoch,
                    Sequence = seq,
                }, channel: Channel.Unreliable);
            }
            pendingServerSocketFlush = true;
        }

        void SendSnapshotChunksToPlayer(Player p, List<ArraySegment<byte>> chunks, uint seq)
        {
            if (!IsRecipientReady(p)) return;
            int ownUnitId = p.Unit != null ? p.Unit.Id : -1;
            int pauseTeam = server.Paused ? server.PauseTeam : -1;
            for (int c = 0; c < chunks.Count; c++)
            {
                network.ServerManager.Broadcast(p.Connection, new SnapshotBroadcast
                {
                    Chunk = chunks[c], Ack = p.Inputs.LastApplied, OwnUnit = ownUnitId,
                    ServerPaused = server.Paused, ServerPauseTeam = pauseTeam, MatchEpoch = serverMatchEpoch,
                    Sequence = seq,
                }, channel: Channel.Unreliable);
            }
            if (chunks.Count > 0 && !p.Connection.IsLocalClient)
                pendingServerSocketFlush = true;
        }

        void TryFlushImmediateClientOrders()
        {
            if (server != null || Client == null || Client.IsLocalHost || !hasClientMatchEpoch
                || CurrentLobbyPhase != LobbyPhase.InMatch || !IsClientAuthenticated)
                return;
            if (Client.OwnUnitId < 0 || Client.World.IsSimulationPaused || Client.IsServerSimulationPaused)
            {
                queuedOrders.Clear();
                return;
            }
            if (Client.IsDelusionIllusionActive) return;
            if (queuedOrders.PendingDiscreteCount == 0) return;
            double now = NetNowSeconds;
            bool enqueued = false;
            while (queuedOrders.PendingDiscreteCount > 0)
            {
                var order = queuedOrders.DequeueTick();
                if (order.Kind == OrderKind.None) break;
                Client.Tick(order, now);
                enqueued = true;
            }
            if (enqueued) SendPendingInputBroadcast();
        }

        void SendPendingInputBroadcast()
        {
            var pendingFrames = Client.Pending;
            if (pendingFrames.Count == 0) return;
            int encodedLen = InputPacket.WriteCoalescedTo(pendingFrames, inputPacketBuffer);
            network.ClientManager.Broadcast(new InputBroadcast
            {
                Frames = new ArraySegment<byte>(inputPacketBuffer, 0, encodedLen),
                MatchEpoch = clientMatchEpoch,
            }, Channel.Unreliable);
            lastInputBroadcastFrame = Time.frameCount;
            pendingClientSocketFlush = true;
        }

        void ClientTick()
        {
            if (Client == null || !hasClientMatchEpoch || CurrentLobbyPhase != LobbyPhase.InMatch) return;
            PerfSpikeTracker.SetNetStarving(Client.Remote.IsStarving);
            if (Client.OwnUnitId < 0 || Client.World.IsSimulationPaused || Client.IsServerSimulationPaused) { queuedOrders.Clear(); return; }
            double now = NetNowSeconds;
            var order = queuedOrders.DequeueTick();
            if (Client.IsDelusionIllusionActive)
            {
                Client.StepDelusionIllusionTick(order);
                // Keep RTT heartbeat ticking and flush any pre-delusion unacked frames while sending zero new victim orders.
                Client.Tick(Order.None, now);
                if (Client.Pending.Count > 0 && Client.ShouldSendInputPacket(now))
                    SendPendingInputBroadcast();
                ClientTicked?.Invoke();
                return;
            }
            var frame = Client.Tick(order, now);
            bool isContinuousOrEmpty = order.Kind == OrderKind.None
                || order.Kind == OrderKind.Aim
                || (order.Kind == OrderKind.Move && order.AbilityIndex != 2 && order.AbilityIndex != 4);
            bool alreadySentThisFrame = lastInputBroadcastFrame == Time.frameCount
                && (frame.Seq == 0 || isContinuousOrEmpty);
            if (!alreadySentThisFrame && Client.Pending.Count > 0 && Client.ShouldSendInputPacket(now))
                SendPendingInputBroadcast();
            ClientTicked?.Invoke();
        }
    }
}
