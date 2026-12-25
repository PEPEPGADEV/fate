using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Transporting;
using UnityEngine;

namespace Fbt.Net
{
    public enum LobbyPhase : byte { PreMatch = 0, DraftHero = 1, DraftMaster = 2, InMatch = 3 }

    public enum FuyukiMapTheme : byte { Classic = 0, Winter = 1 }

    [Serializable]
    public struct LobbySlotInfo : IBroadcast
    {
        public int SlotIndex;
        public string PlayerName;
        public byte Team; // 0 = Blue, 1 = Red, 2 = Spectator
        public bool Ready;
        public bool Connected;
        public bool HeroLocked;
        public bool MasterLocked;
        public string HeroLoadout;
        public string MasterLoadout;
        public int UnitId; // -1 until spawned
    }

    public struct ClientHelloBroadcast : IBroadcast
    {
        public string ClientToken, PlayerName, PreferredHero, PreferredMaster;
    }

    public enum LobbyCommandKind : byte
    {
        SetTeam = 1, SetReady = 2, StartDraft = 3, StartImmediate = 4,
        PickHero = 5, PickMaster = 6, TogglePause = 7, Rematch = 8, ReturnToDraft = 9,
        SetTestMode = 10, SetMapTheme = 11,
    }

    public struct LobbyCommandBroadcast : IBroadcast
    {
        public byte Kind;
        public int IntArg;
        public string StrArg;
    }

    public struct LobbyStateBroadcast : IBroadcast
    {
        public byte Phase;
        public float DraftRemaining;
        public int OwnSlotIndex;
        public int MatchEpoch;
        public bool TestMode;
        public byte MapTheme;
        public byte[] SlotsData;
    }

    public sealed partial class GameNet
    {
        public const float DraftHeroDuration = 30f;
        public const float DraftMasterDuration = 45f;
        public const string PlayerNamePrefKey = "Fbt.Lobby.PlayerName";
        public const string MapThemePrefKey = "Fbt.Map.FuyukiTheme";

        static string sessionClientToken;
        static string ClientTokenPrefKey => $"Fbt.Lobby.ClientToken.{StablePathHash(Application.dataPath):X8}";

        internal static uint StablePathHash(string s)
        {
            uint h = 2166136261u;
            if (s != null)
                for (int i = 0; i < s.Length; i++)
                    h = (h ^ char.ToLowerInvariant(s[i])) * 16777619u;
            return h;
        }

        static string GetOrCreateClientToken()
        {
            if (!string.IsNullOrEmpty(sessionClientToken)) return sessionClientToken;
            string key = ClientTokenPrefKey;
            sessionClientToken = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrWhiteSpace(sessionClientToken))
            {
                sessionClientToken = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(key, sessionClientToken);
                PlayerPrefs.Save();
            }
            return sessionClientToken;
        }

        readonly List<LobbySlotInfo> clientLobbySlots = new List<LobbySlotInfo>();
        readonly HashSet<int> disconnectedUnitIds = new HashSet<int>();
        readonly MemoryStream lobbyBuffer = new MemoryStream();
        BinaryWriter lobbyWriter;
        readonly System.Random draftRng = new System.Random();
        int nextSlotIndex;
        int lastBroadcastDraftSecond = -1;
        bool startingSession;
        bool soloSandboxSession;
        bool multiplayerTestMode;
        bool loadedMapThemePref;
        FuyukiMapTheme selectedMapTheme = FuyukiMapTheme.Classic;
        FuyukiMapTheme sessionMapTheme = FuyukiMapTheme.Classic;

        public LobbyPhase CurrentLobbyPhase { get; private set; } = LobbyPhase.PreMatch;
        public float DraftRemaining { get; private set; }
        public int OwnSlotIndex { get; private set; } = -1;
        public IReadOnlyList<LobbySlotInfo> LobbySlots => clientLobbySlots;
        public bool IsSoloSandbox => soloSandboxSession;
        public bool IsMultiplayerTestMode => multiplayerTestMode;
        public FuyukiMapTheme SelectedMapTheme
        {
            get
            {
                EnsureMapThemeLoaded();
                return selectedMapTheme;
            }
            set
            {
                EnsureMapThemeLoaded();
                var clamped = ClampMapTheme((byte)value);
                if (selectedMapTheme == clamped) return;
                selectedMapTheme = clamped;
                PlayerPrefs.SetInt(MapThemePrefKey, (int)clamped);
                PlayerPrefs.Save();
                if (!IsSessionActive)
                    LobbyStateChanged?.Invoke();
            }
        }
        public FuyukiMapTheme ActiveMapTheme => IsSessionActive ? sessionMapTheme : SelectedMapTheme;
        public string PlayerName { get; set; } = DefaultPlayerName();

        static FuyukiMapTheme ClampMapTheme(byte raw) =>
            raw == (byte)FuyukiMapTheme.Winter ? FuyukiMapTheme.Winter : FuyukiMapTheme.Classic;

        void EnsureMapThemeLoaded()
        {
            if (loadedMapThemePref) return;
            loadedMapThemePref = true;
            selectedMapTheme = ClampMapTheme((byte)PlayerPrefs.GetInt(MapThemePrefKey, 0));
        }

        public event Action LobbyStateChanged;

        static string DefaultPlayerName()
        {
            try
            {
                string env = Environment.UserName?.Trim();
                if (!string.IsNullOrEmpty(env)) return env.Length > 20 ? env.Substring(0, 20) : env;
            }
            catch { }
            return "Игрок";
        }

        internal static string SanitizePlayerName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Игрок";
            string trimmed = raw.Trim();
            return trimmed.Length > 20 ? trimmed.Substring(0, 20) : trimmed;
        }

        public bool IsUnitDisconnected(int unitId) => unitId >= 0 && disconnectedUnitIds.Contains(unitId);

        public string GetPlayerNameForUnit(int unitId)
        {
            if (unitId < 0) return null;
            for (int i = 0; i < clientLobbySlots.Count; i++)
            {
                var slot = clientLobbySlots[i];
                if (slot.UnitId == unitId && !string.IsNullOrWhiteSpace(slot.PlayerName))
                    return slot.PlayerName;
            }
            if (server != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    var p = players[i];
                    int id = p.HomeUnit?.Id ?? p.Unit?.Id ?? -1;
                    if (id == unitId && !string.IsNullOrWhiteSpace(p.PlayerName))
                        return p.PlayerName;
                }
            }
            return null;
        }

        public void RequestSetTeam(byte team) => SendLobbyCommand(LobbyCommandKind.SetTeam, team, "");
        public void RequestSetReady(bool ready) => SendLobbyCommand(LobbyCommandKind.SetReady, ready ? 1 : 0, "");
        public void RequestStartDraft() => SendLobbyCommand(LobbyCommandKind.StartDraft, 0, "");
        public void RequestStartImmediate() => SendLobbyCommand(LobbyCommandKind.StartImmediate, 0, "");
        public void RequestPickHero(string heroLoadout, bool lockIn) => SendLobbyCommand(LobbyCommandKind.PickHero, lockIn ? 1 : 0, heroLoadout ?? "");
        public void RequestPickMaster(string masterLoadout, bool lockIn) => SendLobbyCommand(LobbyCommandKind.PickMaster, lockIn ? 1 : 0, masterLoadout ?? "");
        public void RequestTogglePause() => SendLobbyCommand(LobbyCommandKind.TogglePause, 0, "");
        public void RequestRematch() => SendLobbyCommand(LobbyCommandKind.Rematch, 0, "");
        public void RequestReturnToDraft() => SendLobbyCommand(LobbyCommandKind.ReturnToDraft, 0, "");
        public void RequestSetTestMode(bool enabled) => SendLobbyCommand(LobbyCommandKind.SetTestMode, enabled ? 1 : 0, "");
        public void RequestSetMapTheme(FuyukiMapTheme theme)
        {
            var clamped = ClampMapTheme((byte)theme);
            if (!IsSessionActive)
            {
                SelectedMapTheme = clamped;
                return;
            }
            SendLobbyCommand(LobbyCommandKind.SetMapTheme, (int)clamped, "");
        }

        void SendLobbyCommand(LobbyCommandKind kind, int intArg, string strArg)
        {
            if (soloSandboxSession)
            {
                if (server == null) return;
                ApplyLobbyCommand(FindLocalHostPlayer(), isHost: true, kind, intArg, strArg ?? "");
                return;
            }
            if (IsClientAuthenticated)
            {
                network.ClientManager.Broadcast(new LobbyCommandBroadcast { Kind = (byte)kind, IntArg = intArg, StrArg = strArg ?? "" }, Channel.Reliable);
                pendingClientSocketFlush = true;
            }
        }

        void RegisterLobbyBroadcasts()
        {
            network.ServerManager.RegisterBroadcast<ClientHelloBroadcast>(OnClientHello);
            network.ServerManager.RegisterBroadcast<LobbyCommandBroadcast>(OnLobbyCommand);
            network.ServerManager.RegisterBroadcast<TestActionBroadcast>(OnTestAction);
            network.ClientManager.RegisterBroadcast<LobbyStateBroadcast>(OnLobbyState);
        }

        void UnregisterLobbyBroadcasts()
        {
            network.ServerManager.UnregisterBroadcast<ClientHelloBroadcast>(OnClientHello);
            network.ServerManager.UnregisterBroadcast<LobbyCommandBroadcast>(OnLobbyCommand);
            network.ServerManager.UnregisterBroadcast<TestActionBroadcast>(OnTestAction);
            network.ClientManager.UnregisterBroadcast<LobbyStateBroadcast>(OnLobbyState);
        }

        bool TryStartServerVerified(Transport transport)
        {
            if (!network.ServerManager.StartConnection()) return false;
            if (transport == null) return true;
            // FishNet Tugboat returns true even when synchronous socket bind fails (port busy);
            // draining local state transitions surfaces bind failure immediately before connecting a client.
            transport.IterateIncoming(asServer: true);
            var srvState = transport.GetConnectionState(server: true);
            return srvState == LocalConnectionState.Started || srvState == LocalConnectionState.Starting;
        }

        void ResetPreviewOverlays()
        {
            PreviewSpeed = 1f;
            ShowHitboxes = false;
            PreviewPodium = false;
        }

        void ResetServerSessionState(bool createServer, bool clearRoster)
        {
            ResetSoloTestSelection();
            server?.ReleaseDynamicOverlay();
            server = createServer ? new Simulation(isAuthority: true, nav: ActiveNav) : null;
            if (server != null)
            {
                server.IsSoloSandbox = soloSandboxSession;
                server.WarmupNavigation();
            }
            serverNetFrame = 0;
            pausedNetFrame = 0;
            serverSnapshotSeq = 0;
            lastBroadcastDeathRecapVersion = 0;
            pendingRemoteSnapshotBroadcast = false;
            InvalidatePausedSnapshotCache();
            ClearPendingDeathRecap();
            if (createServer)
            {
                serverMatchEpoch++;
                lastBroadcastDraftSecond = -1;
            }
            else
            {
                pendingServerSocketFlush = false;
                cachedServerSocket = null;
                cachedServerNetManager = null;
            }
            if (clearRoster)
            {
                hadRemotePeer = false;
                players.Clear();
                disconnectedUnitIds.Clear();
                nextSlotIndex = 0;
                lastBroadcastDraftSecond = -1;
            }
        }

        void ResetClientSessionState(bool createClient, bool resetEpoch, bool resetSlotAndPreview = false)
        {
            Client = createClient ? new ClientPrediction(ActiveNav) : null;
            snapshots = createClient ? new SnapshotAssembler() : null;
            queuedOrders.Clear();
            lastServerSnapshotTick = -1;
            lastClientSnapshotSeq = 0;
            ResetRecvSnapshotAccum();
            ClearPendingDeathRecap();
            if (resetEpoch) hasClientMatchEpoch = false;
            if (!createClient)
            {
                pendingClientSocketFlush = false;
                cachedClientSocket = null;
                cachedClientNetManager = null;
            }
            if (resetSlotAndPreview)
            {
                OwnSlotIndex = -1;
                ResetPreviewOverlays();
            }
        }

        bool StartOfflineSoloSandbox()
        {
            soloSandboxSession = true;
            multiplayerTestMode = false;
            sessionMapTheme = SelectedMapTheme;
            pendingStart = PendingStart.None;
            pendingJoinAddress = null;
            stoppingNetwork = false;
            ResetServerSessionState(createServer: true, clearRoster: true);
            ResetClientSessionState(createClient: true, resetEpoch: true);
            CurrentLobbyPhase = LobbyPhase.InMatch;
            DraftRemaining = 0f;
            if (network != null && network.TimeManager != null)
                network.TimeManager.SetTickRate((ushort)Mathf.RoundToInt(Simulation.TickRate * previewSpeed));

            string hero = ValidHeroOrFirst(SelectedHero, allowSandbox: true);
            string master = ValidMasterOrFirst(SelectedMaster);
            string safeName = SanitizePlayerName(PlayerName);
            PlayerName = safeName;

            StartServerMatch(buyTime: 0f);
            server.Rounds.UniversalShop = true;
            server.Rounds.NoTimeLimit = true;
            var unit = SpawnPlayerHero(0, 0, hero, master);
            Simulation.Face(unit, server.Rounds.SpawnOf(1) - unit.Position, instant: true);
            var joined = CreateSlotPlayer(conn: null, GetOrCreateClientToken(), safeName, 0, hero, master, true, true, true, unit);
            players.Add(joined);
            SyncEventBriefingHumanMask();
            SyncDummyControlledUnit();
            server.StartRound();
            SetupDefaultSoloTraining();
            SyncOfflineLobbySlots();
            SyncLocalHostDirect(joined, isTickStep: false);
            return true;
        }

        void StopOfflineSoloSandbox()
        {
            soloSandboxSession = false;
            multiplayerTestMode = false;
            ResetServerSessionState(createServer: false, clearRoster: true);
            ResetClientSessionState(createClient: false, resetEpoch: true, resetSlotAndPreview: true);
            clientLobbySlots.Clear();
            CurrentLobbyPhase = LobbyPhase.PreMatch;
            DraftRemaining = 0f;
            LobbyStateChanged?.Invoke();
        }

        void SyncOfflineLobbySlots()
        {
            clientLobbySlots.Clear();
            OwnSlotIndex = -1;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (i == 0) OwnSlotIndex = p.SlotIndex;
                clientLobbySlots.Add(new LobbySlotInfo
                {
                    SlotIndex = p.SlotIndex,
                    PlayerName = p.PlayerName ?? "Игрок",
                    Team = p.Team,
                    Ready = p.Ready,
                    Connected = p.Connected,
                    HeroLocked = p.HeroLocked,
                    MasterLocked = p.MasterLocked,
                    HeroLoadout = p.HeroLoadout ?? "",
                    MasterLoadout = p.MasterLoadout ?? "",
                    UnitId = p.HomeUnit?.Id ?? p.Unit?.Id ?? -1,
                });
            }
            LobbyStateChanged?.Invoke();
        }

        void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                soloSandboxSession = false;
                multiplayerTestMode = false;
                sessionMapTheme = SelectedMapTheme;
                ResetServerSessionState(createServer: true, clearRoster: true);
                CurrentLobbyPhase = LobbyPhase.PreMatch;
                DraftRemaining = 0f;
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                ResetServerSessionState(createServer: false, clearRoster: true);
                if (!startingSession && pendingStart == PendingStart.None)
                {
                    soloSandboxSession = false;
                    multiplayerTestMode = false;
                    CurrentLobbyPhase = LobbyPhase.PreMatch;
                    DraftRemaining = 0f;
                    ResetPreviewOverlays();
                }
            }
        }

        void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                ResetClientSessionState(createClient: true, resetEpoch: true);
                OwnSlotIndex = -1;
                if (!network.IsServerStarted) ResetClientLobbyCache();
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                ResetClientSessionState(createClient: false, resetEpoch: true, resetSlotAndPreview: true);
                ResetClientLobbyCache();
                LobbyStateChanged?.Invoke();
            }
        }

        void ResetClientLobbyCache()
        {
            if (!startingSession && pendingStart == PendingStart.None)
            {
                CurrentLobbyPhase = LobbyPhase.PreMatch;
                DraftRemaining = 0f;
                multiplayerTestMode = false;
            }
            clientLobbySlots.Clear();
            disconnectedUnitIds.Clear();
        }

        void ResetClientForLobby() =>
            ResetClientSessionState(createClient: Client != null, resetEpoch: false);

        bool AdvanceClientMatchEpoch(byte epoch)
        {
            if (!hasClientMatchEpoch || (sbyte)(epoch - clientMatchEpoch) > 0)
            {
                clientMatchEpoch = epoch;
                hasClientMatchEpoch = true;
                return true;
            }
            return false;
        }

        void ClearAllPlayerInputsForPause()
        {
            for (int i = 0; i < players.Count; i++)
                players[i].Inputs.ClearPendingForPause();
        }

        void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            try
            {
                if (args.ConnectionState == RemoteConnectionState.Started && network != null && network.ServerManager.Clients.Count > 1)
                {
                    if (soloSandboxSession)
                    {
                        conn.Disconnect(immediately: true);
                        return;
                    }
                    hadRemotePeer = true;
                    if (server != null)
                    {
                        server.Rounds.UniversalShop = false; server.Rounds.NoTimeLimit = false; server.Dummy.Enabled = false;
                        server.Dummy.EnemyCombatLevel = TrainingLevelMode.Auto; server.Dummy.SyncEnemyCombatLevels(server);
                    }
                    ResetSoloTestSelection();
                    ResetPreviewOverlays();
                    foreach (var player in players)
                        if (player.Unit != player.HomeUnit && player.HomeUnit != null) SwitchTestHero(player, player.HomeUnit);
                }
                else if (args.ConnectionState == RemoteConnectionState.Stopped)
                {
                    if (CurrentLobbyPhase == LobbyPhase.PreMatch)
                    {
                        for (int i = players.Count - 1; i >= 0; i--)
                            if (players[i].Connection == conn) players.RemoveAt(i);
                        BroadcastLobbyState();
                        return;
                    }
                    var dropped = FindPlayerByConnection(conn);
                    if (dropped == null) return;
                    if (dropped.Team > 1 || (CurrentLobbyPhase == LobbyPhase.InMatch && dropped.HomeUnit == null))
                    {
                        players.Remove(dropped);
                        BroadcastLobbyState();
                        return;
                    }
                    dropped.Connected = false;
                    dropped.Connection = null;
                    int unitId = dropped.HomeUnit?.Id ?? dropped.Unit?.Id ?? -1;
                    if (unitId >= 0) disconnectedUnitIds.Add(unitId);
                    SyncEventBriefingHumanMask();
                    if (CurrentLobbyPhase == LobbyPhase.DraftHero && AllCombatantsLocked(master: false))
                    {
                        AutoLockRemainingHeroes();
                        BeginDraftMaster();
                        return;
                    }
                    if (CurrentLobbyPhase == LobbyPhase.DraftMaster && AllCombatantsLocked(master: true))
                    {
                        AutoLockRemainingMasters();
                        LaunchLobbyMatch(RoundState.DefaultBuyTime);
                        return;
                    }
                    if (CurrentLobbyPhase == LobbyPhase.InMatch && server != null && !server.Paused
                        && dropped.Team <= 1 && dropped.HomeUnit != null)
                    {
                        server.Paused = true;
                        server.PauseTeam = (sbyte)dropped.HomeUnit.Team;
                        ClearAllPlayerInputsForPause();
                        BroadcastSnapshots();
                    }
                    BroadcastLobbyState();
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void OnClientAuthenticated()
        {
            PlayerName = SanitizePlayerName(PlayerName);
            network.ClientManager.Broadcast(new ClientHelloBroadcast
            {
                ClientToken = GetOrCreateClientToken(), PlayerName = PlayerName,
                PreferredHero = ValidHeroOrFirst(SelectedHero), PreferredMaster = ValidMasterOrFirst(SelectedMaster),
            }, Channel.Reliable);
            pendingClientSocketFlush = true;
        }

        Player CreateSlotPlayer(NetworkConnection conn, string token, string name, byte team, string hero, string master,
            bool ready, bool heroLocked, bool masterLocked, Unit unit = null) => new Player
        {
            SlotIndex = nextSlotIndex++, ClientToken = token ?? "", PlayerName = name, Team = team,
            Ready = ready, Connected = true, HeroLocked = heroLocked, MasterLocked = masterLocked,
            HeroLoadout = hero, MasterLoadout = master, Connection = conn, Unit = unit, HomeUnit = unit,
        };

        const int MaxRoomPlayers = 32;
        const int MaxClientTokenLength = 64;
        const double PauseToggleCooldownSeconds = 0.75;

        void OnClientHello(NetworkConnection conn, ClientHelloBroadcast msg, Channel channel)
        {
            try
            {
                if (server == null || FindPlayerByConnection(conn) != null) return;
                if (soloSandboxSession && !conn.IsLocalClient)
                {
                    conn.Disconnect(immediately: true);
                    return;
                }
                string safeName = SanitizePlayerName(msg.PlayerName);
                string hero = ValidHeroOrFirst(msg.PreferredHero);
                string master = ValidMasterOrFirst(msg.PreferredMaster);
                string clientToken = msg.ClientToken ?? "";
                if (clientToken.Length > MaxClientTokenLength) clientToken = clientToken.Substring(0, MaxClientTokenLength);

                if (clientToken.Length > 0)
                {
                    // Reclaim either a disconnected slot or a stale zombie remote connection in Draft/InMatch.
                    Player existing = null;
                    Player zombie = null;
                    bool hasConnectedWithToken = false;
                    bool allowZombieReclaim = CurrentLobbyPhase != LobbyPhase.PreMatch && !conn.IsLocalClient;
                    for (int i = 0; i < players.Count; i++)
                    {
                        var p = players[i];
                        if (p.ClientToken != clientToken) continue;
                        if (!p.Connected)
                        {
                            if (existing == null) existing = p;
                        }
                        else
                        {
                            hasConnectedWithToken = true;
                            if (allowZombieReclaim && zombie == null && p.Connection != null && p.Connection != conn && !p.Connection.IsLocalClient)
                                zombie = p;
                        }
                    }
                    existing ??= zombie;
                    if (existing != null)
                    {
                        var staleConn = existing.Connected ? existing.Connection : null;
                        existing.Connection = conn;
                        existing.Connected = true;
                        existing.PlayerName = safeName;
                        existing.Inputs = new ServerInputQueue();
                        if (CurrentLobbyPhase == LobbyPhase.DraftHero && !existing.HeroLocked) existing.HeroLoadout = ChooseAvailableHero(hero, existing);
                        if ((CurrentLobbyPhase == LobbyPhase.DraftHero || CurrentLobbyPhase == LobbyPhase.DraftMaster) && !existing.MasterLocked) existing.MasterLoadout = master;
                        int unitId = existing.HomeUnit?.Id ?? existing.Unit?.Id ?? -1;
                        if (unitId >= 0) disconnectedUnitIds.Remove(unitId);
                        SyncEventBriefingHumanMask();
                        if (staleConn != null && staleConn.IsActive) staleConn.Disconnect(immediately: false);
                        BroadcastLobbyState();
                        if (CurrentLobbyPhase == LobbyPhase.InMatch)
                        {
                            SendFreshSnapshotToPlayer(existing);
                            if (server.DeathRecapVersion != 0) SendDeathRecapToPlayer(existing);
                        }
                        return;
                    }
                    if (hasConnectedWithToken)
                        clientToken = Guid.NewGuid().ToString("N");
                }

                if (players.Count >= MaxRoomPlayers && !conn.IsLocalClient)
                {
                    conn.Disconnect(immediately: false);
                    return;
                }

            if (CurrentLobbyPhase == LobbyPhase.InMatch)
            {
                var spectator = CreateSlotPlayer(conn, clientToken, safeName, 2, hero, master, false, false, false, null);
                players.Add(spectator);
                BroadcastLobbyState();
                SendFreshSnapshotToPlayer(spectator);
                if (server.DeathRecapVersion != 0) SendDeathRecapToPlayer(spectator);
                return;
            }

            byte assignedTeam = PickBalancedTeam();
            bool autoLockHero = CurrentLobbyPhase == LobbyPhase.DraftMaster && assignedTeam <= 1;
            players.Add(CreateSlotPlayer(conn, clientToken, safeName, assignedTeam,
                ChooseAvailableHero(hero, null), master, false, autoLockHero, false));
            BroadcastLobbyState();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void UpdateLobbyAndDraft(float dt)
        {
            if (CurrentLobbyPhase != LobbyPhase.DraftHero && CurrentLobbyPhase != LobbyPhase.DraftMaster) return;
            if (server != null && network != null && network.ServerManager.Started)
            {
                DraftRemaining = Mathf.Max(0f, DraftRemaining - dt);
                int sec = Mathf.CeilToInt(DraftRemaining);
                if (DraftRemaining <= 0f)
                {
                    if (CurrentLobbyPhase == LobbyPhase.DraftHero) { AutoLockRemainingHeroes(); BeginDraftMaster(); }
                    else { AutoLockRemainingMasters(); LaunchLobbyMatch(RoundState.DefaultBuyTime); }
                }
                else if (sec != lastBroadcastDraftSecond) { lastBroadcastDraftSecond = sec; BroadcastLobbyState(); }
            }
            else if (network != null && network.ClientManager.Started)
                DraftRemaining = Mathf.Max(0f, DraftRemaining - dt);
        }

        void OnLobbyCommand(NetworkConnection conn, LobbyCommandBroadcast msg, Channel channel)
        {
            try
            {
                if (server == null) return;
                ApplyLobbyCommand(FindPlayerByConnection(conn), IsHostConnection(conn), (LobbyCommandKind)msg.Kind, msg.IntArg, msg.StrArg);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void ApplyLobbyCommand(Player player, bool isHost, LobbyCommandKind kind, int intArg, string strArg)
        {
            if (server == null || player == null) return;
            switch (kind)
            {
                case LobbyCommandKind.SetTeam:
                    if (CurrentLobbyPhase != LobbyPhase.PreMatch || intArg < 0 || intArg > 2) return;
                    player.Team = (byte)intArg;
                    player.Ready = false;
                    BroadcastLobbyState();
                    break;
                case LobbyCommandKind.SetReady:
                    if (CurrentLobbyPhase != LobbyPhase.PreMatch) return;
                    player.Ready = intArg != 0;
                    BroadcastLobbyState();
                    break;
                case LobbyCommandKind.StartDraft:
                    if (isHost && CurrentLobbyPhase == LobbyPhase.PreMatch && HasCombatant()) BeginDraftHero();
                    break;
                case LobbyCommandKind.StartImmediate:
                    if (!isHost || CurrentLobbyPhase == LobbyPhase.InMatch || !HasCombatant()) return;
                    AutoLockRemainingHeroes();
                    AutoLockRemainingMasters();
                    LaunchLobbyMatch(RoundState.DefaultBuyTime);
                    break;
                case LobbyCommandKind.PickHero:
                    if (Loadouts.HeroKey(strArg) == null || Loadouts.IsSandboxOnly(strArg)) return;
                    if (CurrentLobbyPhase == LobbyPhase.PreMatch) { player.HeroLoadout = strArg; BroadcastLobbyState(); }
                    else if (CurrentLobbyPhase == LobbyPhase.DraftHero && player.Team <= 1 && !player.HeroLocked)
                    {
                        if (IsHeroLockedByOther(strArg, player) && !AreAllPlayableHeroesLocked()) return;
                        player.HeroLoadout = strArg;
                        if (intArg != 0)
                        {
                            player.HeroLocked = true;
                            ReassignCollidingUnlockedHovers(strArg, player);
                            if (AllCombatantsLocked(master: false)) { AutoLockRemainingHeroes(); BeginDraftMaster(); return; }
                        }
                        BroadcastLobbyState();
                    }
                    break;
                case LobbyCommandKind.PickMaster:
                    if (!Loadouts.IsMaster(strArg)) return;
                    if (CurrentLobbyPhase == LobbyPhase.PreMatch || (CurrentLobbyPhase == LobbyPhase.DraftHero && player.Team <= 1 && !player.MasterLocked && intArg == 0))
                    { player.MasterLoadout = strArg; BroadcastLobbyState(); }
                    else if (CurrentLobbyPhase == LobbyPhase.DraftMaster && player.Team <= 1 && !player.MasterLocked)
                    {
                        player.MasterLoadout = strArg;
                        if (intArg != 0)
                        {
                            player.MasterLocked = true;
                            if (AllCombatantsLocked(master: true)) { AutoLockRemainingMasters(); LaunchLobbyMatch(RoundState.DefaultBuyTime); return; }
                        }
                        BroadcastLobbyState();
                    }
                    break;
                case LobbyCommandKind.TogglePause:
                    if (CurrentLobbyPhase != LobbyPhase.InMatch || (player.Team == 2 && !isHost)) return;
                    double now = Time.unscaledTimeAsDouble;
                    if (now - player.LastPauseToggleTime < PauseToggleCooldownSeconds) return;
                    player.LastPauseToggleTime = now;
                    server.Paused = !server.Paused;
                    server.PauseTeam = server.Paused
                        ? (sbyte)(player.HomeUnit != null ? player.HomeUnit.Team : (player.Team <= 1 ? player.Team : -1))
                        : (sbyte)-1;
                    if (server.Paused) ClearAllPlayerInputsForPause();
                    BroadcastSnapshots();
                    break;
                case LobbyCommandKind.Rematch:
                    if (CurrentLobbyPhase != LobbyPhase.InMatch || (player.Team == 2 && !isHost) || (!isHost && !server.Rounds.MatchEnded)) return;
                    server.Paused = false;
                    server.PauseTeam = -1;
                    serverMatchEpoch++;
                    serverSnapshotSeq = 0;
                    lastBroadcastDeathRecapVersion = 0;
                    pendingRemoteSnapshotBroadcast = false;
                    InvalidatePausedSnapshotCache();
                    ClearPendingDeathRecap();
                    soloUnitOrders.Clear();
                    for (int i = 0; i < players.Count; i++) players[i].Inputs = new ServerInputQueue();
                    server.Rematch();
                    SyncEventBriefingHumanMask();
                    SyncDummyControlledUnit();
                    BroadcastLobbyState();
                    BroadcastSnapshots();
                    break;
                case LobbyCommandKind.SetTestMode:
                    if (!isHost || CurrentLobbyPhase != LobbyPhase.PreMatch) return;
                    multiplayerTestMode = intArg != 0;
                    BroadcastLobbyState();
                    break;
                case LobbyCommandKind.SetMapTheme:
                    if (!isHost || (CurrentLobbyPhase != LobbyPhase.PreMatch && !multiplayerTestMode && !soloSandboxSession)) return;
                    sessionMapTheme = ClampMapTheme((byte)intArg);
                    EnsureMapThemeLoaded();
                    selectedMapTheme = sessionMapTheme;
                    PlayerPrefs.SetInt(MapThemePrefKey, (int)selectedMapTheme);
                    PlayerPrefs.Save();
                    BroadcastLobbyState();
                    break;
                case LobbyCommandKind.ReturnToDraft:
                    if (CurrentLobbyPhase != LobbyPhase.InMatch || !isHost || soloSandboxSession) return;
                    for (int i = players.Count - 1; i >= 0; i--)
                        if (!players[i].Connected) players.RemoveAt(i);
                    disconnectedUnitIds.Clear();
                    ResetServerSessionState(createServer: true, clearRoster: false);
                    for (int i = 0; i < players.Count; i++)
                    {
                        var p = players[i];
                        p.Unit = p.HomeUnit = null;
                        p.Ready = p.HeroLocked = p.MasterLocked = false;
                        p.Inputs = new ServerInputQueue();
                    }
                    CurrentLobbyPhase = LobbyPhase.PreMatch;
                    DraftRemaining = 0f;
                    AdvanceClientMatchEpoch(serverMatchEpoch);
                    ResetClientForLobby();
                    BroadcastLobbyState();
                    break;
            }
        }

        void BeginDraftHero()
        {
            CurrentLobbyPhase = LobbyPhase.DraftHero;
            DraftRemaining = DraftHeroDuration;
            lastBroadcastDraftSecond = Mathf.CeilToInt(DraftRemaining);
            for (int i = 0; i < players.Count; i++)
            {
                players[i].HeroLocked = players[i].MasterLocked = false;
                players[i].HeroLoadout = ValidHeroOrFirst(players[i].HeroLoadout);
                players[i].MasterLoadout = ValidMasterOrFirst(players[i].MasterLoadout);
            }
            BroadcastLobbyState();
        }

        void BeginDraftMaster()
        {
            CurrentLobbyPhase = LobbyPhase.DraftMaster;
            DraftRemaining = DraftMasterDuration;
            lastBroadcastDraftSecond = Mathf.CeilToInt(DraftRemaining);
            for (int i = 0; i < players.Count; i++) players[i].MasterLocked = false;
            BroadcastLobbyState();
        }

        void LaunchLobbyMatch(float buyTime)
        {
            ResetServerSessionState(createServer: true, clearRoster: false);
            StartServerMatch(multiplayerTestMode ? 0f : buyTime);
            if (multiplayerTestMode)
            {
                server.Rounds.UniversalShop = true;
                server.Rounds.NoTimeLimit = true;
            }

            int team0Slot = 0, team1Slot = 0;
            bool hasDisconnectedCombatant = false;
            Unit firstCombatant = null;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                p.Inputs = new ServerInputQueue();
                if (p.Team == 2) { p.Unit = p.HomeUnit = null; continue; }
                if (!p.Connected) hasDisconnectedCombatant = true;
                int slot = p.Team == 0 ? team0Slot++ : team1Slot++;
                var unit = SpawnPlayerHero(p.Team, slot, ValidHeroOrFirst(p.HeroLoadout), ValidMasterOrFirst(p.MasterLoadout));
                Simulation.Face(unit, server.Rounds.SpawnOf(p.Team == 0 ? 1 : 0) - unit.Position, instant: true);
                p.Unit = p.HomeUnit = unit;
                if (firstCombatant == null) firstCombatant = unit;
            }
            SyncEventBriefingHumanMask();
            SyncDummyControlledUnit();
            RebuildDisconnectedSetOnServer();
            server.StartRound();
            if (multiplayerTestMode && (team0Slot == 0 || team1Slot == 0) && firstCombatant != null)
            {
                SpawnEnemyInFrontOf(firstCombatant, PickDefaultEnemyLoadout(), SelectedMaster);
                server.Dummy.Enabled = true;
                server.Dummy.InfiniteHp = true;
            }
            else if (!multiplayerTestMode && CanPreview && players.Count == 1 && players[0].HomeUnit != null)
            {
                SetupDefaultSoloTraining();
            }
            if (hasDisconnectedCombatant)
            {
                server.Paused = true;
                server.PauseTeam = -1;
            }
            CurrentLobbyPhase = LobbyPhase.InMatch;
            DraftRemaining = 0f;
            BroadcastLobbyState();
            BroadcastSnapshots();
        }

        void SyncEventBriefingHumanMask()
        {
            if (server == null) return;
            ulong mask = 0UL;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (!p.Connected || p.Team > 1) continue;
                var u = p.HomeUnit ?? p.Unit;
                if (u != null && u.Kind == UnitKind.Hero && (uint)u.Id < 64u)
                    mask |= 1UL << u.Id;
            }
            byte prevSkipSeq = server.Rounds.EventBriefing.SkipSeq;
            if (server.SyncEventBriefingRequiredMask(mask))
            {
                if (server.Rounds.EventBriefing.SkipSeq != prevSkipSeq)
                    BroadcastEventSkippedSystemChat();
                if (!soloSandboxSession)
                    BroadcastSnapshots();
            }
        }

        bool IsHostConnection(NetworkConnection conn) =>
            conn != null && conn.IsLocalClient;

        bool HasCombatant()
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Connected && players[i].Team <= 1) return true;
            return false;
        }

        byte PickBalancedTeam()
        {
            int t0 = 0, t1 = 0;
            for (int i = 0; i < players.Count; i++)
                if (players[i].Team == 0) t0++; else if (players[i].Team == 1) t1++;
            return (byte)(t0 <= t1 ? 0 : 1);
        }

        bool IsHeroLockedByOther(string hero, Player self)
        {
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p != self && p.Team <= 1 && p.HeroLocked && p.HeroLoadout == hero) return true;
            }
            return false;
        }

        bool AreAllPlayableHeroesLocked()
        {
            var playable = Loadouts.PlayableHeroes;
            for (int h = 0; h < playable.Count; h++)
                if (!IsHeroLockedByOther(playable[h], null)) return false;
            return true;
        }

        string ChooseAvailableHero(string preferred, Player self)
        {
            if (Loadouts.HeroKey(preferred) != null && !Loadouts.IsSandboxOnly(preferred) && (!IsHeroLockedByOther(preferred, self) || AreAllPlayableHeroesLocked()))
                return preferred;
            var playable = Loadouts.PlayableHeroes;
            var free = new List<string>(playable.Count);
            for (int i = 0; i < playable.Count; i++)
                if (!IsHeroLockedByOther(playable[i], self)) free.Add(playable[i]);
            return free.Count > 0 ? free[draftRng.Next(free.Count)]
                : playable.Count > 0 ? playable[draftRng.Next(playable.Count)] : Loadouts.Ikki;
        }

        void ReassignCollidingUnlockedHovers(string lockedHero, Player locker)
        {
            if (AreAllPlayableHeroesLocked()) return;
            for (int i = 0; i < players.Count; i++)
                if (players[i] != locker && players[i].Team <= 1 && !players[i].HeroLocked && players[i].HeroLoadout == lockedHero)
                    players[i].HeroLoadout = ChooseAvailableHero("", players[i]);
        }

        void AutoLockRemainingHeroes()
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Team <= 1 && !players[i].HeroLocked)
                {
                    players[i].HeroLoadout = ChooseAvailableHero(players[i].HeroLoadout, players[i]);
                    players[i].HeroLocked = true;
                }
        }

        void AutoLockRemainingMasters()
        {
            var masters = Loadouts.PlayableMasters;
            for (int i = 0; i < players.Count; i++)
                if (players[i].Team <= 1 && !players[i].MasterLocked)
                {
                    players[i].MasterLoadout = Loadouts.IsMaster(players[i].MasterLoadout)
                        ? players[i].MasterLoadout
                        : (masters.Count > 0 ? masters[draftRng.Next(masters.Count)] : Loadouts.Kiritsugu);
                    players[i].MasterLocked = true;
                }
        }

        bool AllCombatantsLocked(bool master)
        {
            bool any = false;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].Team > 1 || !players[i].Connected) continue;
                any = true;
                if (master ? !players[i].MasterLocked : !players[i].HeroLocked) return false;
            }
            return any;
        }

        static string ValidHeroOrFirst(string h, bool allowSandbox = false) =>
            Loadouts.HeroKey(h) != null && (allowSandbox || !Loadouts.IsSandboxOnly(h))
                ? h
                : (Loadouts.PlayableHeroes.Count > 0 ? Loadouts.PlayableHeroes[0] : Loadouts.Ikki);

        static string ValidMasterOrFirst(string m) =>
            Loadouts.IsMaster(m) ? m : (Loadouts.PlayableMasters.Count > 0 ? Loadouts.PlayableMasters[0] : Loadouts.Kiritsugu);

        void RebuildDisconnectedSetOnServer()
        {
            disconnectedUnitIds.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].Connected) continue;
                int id = players[i].HomeUnit?.Id ?? players[i].Unit?.Id ?? -1;
                if (id >= 0) disconnectedUnitIds.Add(id);
            }
        }

        void BroadcastLobbyState()
        {
            if (soloSandboxSession)
            {
                SyncOfflineLobbySlots();
                return;
            }
            if (server == null || network == null || !network.ServerManager.Started) return;
            byte[] slotsTeam0 = null, slotsTeam1 = null, slotsSpectator = null;
            for (int r = 0; r < players.Count; r++)
            {
                var recipient = players[r];
                if (!IsRecipientReady(recipient)) continue;
                byte[] slotsData = recipient.Team == 0
                    ? (slotsTeam0 ??= WriteLobbySlotsForViewer(0))
                    : recipient.Team == 1
                        ? (slotsTeam1 ??= WriteLobbySlotsForViewer(1))
                        : (slotsSpectator ??= WriteLobbySlotsForViewer(2));
                network.ServerManager.Broadcast(recipient.Connection, new LobbyStateBroadcast
                {
                    Phase = (byte)CurrentLobbyPhase, DraftRemaining = DraftRemaining,
                    OwnSlotIndex = recipient.SlotIndex, MatchEpoch = serverMatchEpoch,
                    TestMode = multiplayerTestMode, MapTheme = (byte)sessionMapTheme,
                    SlotsData = slotsData,
                }, channel: Channel.Reliable);
                pendingServerSocketFlush = true;
            }
        }

        byte[] WriteLobbySlotsForViewer(byte viewerTeam)
        {
            lobbyBuffer.SetLength(0);
            lobbyWriter ??= new BinaryWriter(lobbyBuffer, System.Text.Encoding.UTF8, leaveOpen: true);
            lobbyWriter.Write((ushort)players.Count);
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                bool revealAlly = CurrentLobbyPhase == LobbyPhase.InMatch || CurrentLobbyPhase == LobbyPhase.PreMatch
                    || viewerTeam == 2 || p.Team == viewerTeam;
                lobbyWriter.Write(p.SlotIndex); lobbyWriter.Write(p.PlayerName ?? "Игрок"); lobbyWriter.Write(p.Team);
                lobbyWriter.Write(p.Ready); lobbyWriter.Write(p.Connected); lobbyWriter.Write(p.HeroLocked); lobbyWriter.Write(p.MasterLocked);
                lobbyWriter.Write(p.HeroLocked || revealAlly ? (p.HeroLoadout ?? "") : "");
                lobbyWriter.Write(p.MasterLocked || revealAlly ? (p.MasterLoadout ?? "") : "");
                lobbyWriter.Write(p.HomeUnit?.Id ?? p.Unit?.Id ?? -1);
            }
            lobbyWriter.Flush();
            return lobbyBuffer.ToArray();
        }

        void OnLobbyState(LobbyStateBroadcast msg, Channel channel)
        {
            try
            {
                bool isHost = server != null;
                byte msgEpoch = (byte)msg.MatchEpoch;
                if (!isHost && hasClientMatchEpoch && (sbyte)(msgEpoch - clientMatchEpoch) < 0)
                    return;

                OwnSlotIndex = msg.OwnSlotIndex;
                if (!isHost)
                {
                    multiplayerTestMode = msg.TestMode;
                    sessionMapTheme = ClampMapTheme(msg.MapTheme);
                    var prevPhase = CurrentLobbyPhase;
                    CurrentLobbyPhase = msg.Phase <= (byte)LobbyPhase.InMatch ? (LobbyPhase)msg.Phase : LobbyPhase.PreMatch;
                    DraftRemaining = Mathf.Max(0f, msg.DraftRemaining);

                    if (CurrentLobbyPhase != LobbyPhase.InMatch)
                    {
                        bool epochAdvanced = AdvanceClientMatchEpoch(msgEpoch);
                        if (prevPhase == LobbyPhase.InMatch || epochAdvanced || lastServerSnapshotTick >= 0
                            || (Client != null && (Client.OwnUnitId >= 0 || Client.World.Units.Count > 0 || Client.World.IsSimulationPaused)))
                            ResetClientForLobby();
                    }
                }

                clientLobbySlots.Clear();
                if (!isHost) disconnectedUnitIds.Clear();
                if (msg.SlotsData != null && msg.SlotsData.Length >= 2)
                {
                    try
                    {
                        using var r = new BinaryReader(new MemoryStream(msg.SlotsData));
                        int count = r.ReadUInt16();
                        for (int i = 0; i < count && i < MaxRoomPlayers; i++)
                        {
                            var slot = new LobbySlotInfo
                            {
                                SlotIndex = r.ReadInt32(), PlayerName = r.ReadString(), Team = r.ReadByte(),
                                Ready = r.ReadBoolean(), Connected = r.ReadBoolean(), HeroLocked = r.ReadBoolean(),
                                MasterLocked = r.ReadBoolean(), HeroLoadout = r.ReadString(), MasterLoadout = r.ReadString(),
                                UnitId = r.ReadInt32(),
                            };
                            clientLobbySlots.Add(slot);
                            if (!isHost && !slot.Connected && slot.UnitId >= 0) disconnectedUnitIds.Add(slot.UnitId);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"Malformed lobby slots payload: {ex.Message}");
                    }
                }
                LobbyStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
