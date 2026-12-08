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
        public bool QuickStart;
    }

    public enum LobbyCommandKind : byte
    {
        SetTeam = 1, SetReady = 2, StartDraft = 3, StartImmediate = 4,
        PickHero = 5, PickMaster = 6, TogglePause = 7, Rematch = 8, ReturnToDraft = 9,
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
        public byte[] SlotsData;
    }

    public sealed partial class GameNet
    {
        public const float DraftHeroDuration = 30f;
        public const float DraftMasterDuration = 45f;
        public const string PlayerNamePrefKey = "Fbt.Lobby.PlayerName";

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
        readonly System.Random draftRng = new System.Random();
        int nextSlotIndex;
        int lastBroadcastDraftSecond = -1;
        bool launchedFromLobby;
        bool startingSession;

        public LobbyPhase CurrentLobbyPhase { get; private set; } = LobbyPhase.PreMatch;
        public float DraftRemaining { get; private set; }
        public int OwnSlotIndex { get; private set; } = -1;
        public IReadOnlyList<LobbySlotInfo> LobbySlots => clientLobbySlots;
        public bool QuickStartRequested { get; set; }
        public string PlayerName { get; set; } = DefaultPlayerName();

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

        public void RequestSetTeam(byte team) => SendLobbyCommand(LobbyCommandKind.SetTeam, team, "");
        public void RequestSetReady(bool ready) => SendLobbyCommand(LobbyCommandKind.SetReady, ready ? 1 : 0, "");
        public void RequestStartDraft() => SendLobbyCommand(LobbyCommandKind.StartDraft, 0, "");
        public void RequestStartImmediate() => SendLobbyCommand(LobbyCommandKind.StartImmediate, 0, "");
        public void RequestPickHero(string heroLoadout, bool lockIn) => SendLobbyCommand(LobbyCommandKind.PickHero, lockIn ? 1 : 0, heroLoadout ?? "");
        public void RequestPickMaster(string masterLoadout, bool lockIn) => SendLobbyCommand(LobbyCommandKind.PickMaster, lockIn ? 1 : 0, masterLoadout ?? "");
        public void RequestTogglePause() => SendLobbyCommand(LobbyCommandKind.TogglePause, 0, "");
        public void RequestRematch() => SendLobbyCommand(LobbyCommandKind.Rematch, 0, "");
        public void RequestReturnToDraft() => SendLobbyCommand(LobbyCommandKind.ReturnToDraft, 0, "");

        void SendLobbyCommand(LobbyCommandKind kind, int intArg, string strArg)
        {
            if (network != null && network.ClientManager.Started && network.ClientManager.Connection.IsAuthenticated)
            {
                network.ClientManager.Broadcast(new LobbyCommandBroadcast { Kind = (byte)kind, IntArg = intArg, StrArg = strArg ?? "" }, Channel.Reliable);
                pendingClientSocketFlush = true;
            }
        }

        void RegisterLobbyBroadcasts()
        {
            network.ServerManager.RegisterBroadcast<ClientHelloBroadcast>(OnClientHello);
            network.ServerManager.RegisterBroadcast<LobbyCommandBroadcast>(OnLobbyCommand);
            network.ClientManager.RegisterBroadcast<LobbyStateBroadcast>(OnLobbyState);
        }

        void UnregisterLobbyBroadcasts()
        {
            network.ServerManager.UnregisterBroadcast<ClientHelloBroadcast>(OnClientHello);
            network.ServerManager.UnregisterBroadcast<LobbyCommandBroadcast>(OnLobbyCommand);
            network.ClientManager.UnregisterBroadcast<LobbyStateBroadcast>(OnLobbyState);
        }

        void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                server = new Simulation(isAuthority: true, nav: ActiveNav);
                hadRemotePeer = false;
                launchedFromLobby = false;
                serverNetFrame = 0;
                pausedNetFrame = 0;
                serverSnapshotSeq = 0;
                serverMatchEpoch++;
                players.Clear();
                disconnectedUnitIds.Clear();
                ResetSoloTestSelection();
                nextSlotIndex = 0;
                lastBroadcastDraftSecond = -1;
                CurrentLobbyPhase = QuickStartRequested ? LobbyPhase.InMatch : LobbyPhase.PreMatch;
                DraftRemaining = 0f;
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                server = null;
                hadRemotePeer = false;
                launchedFromLobby = false;
                pendingServerSocketFlush = false;
                cachedServerSocket = null;
                cachedServerNetManager = null;
                players.Clear();
                disconnectedUnitIds.Clear();
                ResetSoloTestSelection();
                if (!startingSession && pendingStart == PendingStart.None)
                {
                    QuickStartRequested = false;
                    CurrentLobbyPhase = LobbyPhase.PreMatch;
                    DraftRemaining = 0f;
                }
            }
        }

        void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                Client = new ClientPrediction(ActiveNav);
                snapshots = new SnapshotAssembler();
                hasClientMatchEpoch = false;
                lastServerSnapshotTick = -1;
                OwnSlotIndex = -1;
                if (!network.IsServerStarted) ResetClientLobbyCache();
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                Client = null;
                queuedOrders.Clear();
                pendingClientSocketFlush = false;
                cachedClientSocket = null;
                cachedClientNetManager = null;
                hasClientMatchEpoch = false;
                lastServerSnapshotTick = -1;
                OwnSlotIndex = -1;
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
            }
            clientLobbySlots.Clear();
            disconnectedUnitIds.Clear();
        }

        void ResetClientForLobby()
        {
            if (Client != null) Client = new ClientPrediction(ActiveNav);
            snapshots = new SnapshotAssembler();
            queuedOrders.Clear();
            lastServerSnapshotTick = -1;
        }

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
                    hadRemotePeer = true;
                    if (server != null)
                    {
                        server.Rounds.UniversalShop = false; server.Rounds.NoTimeLimit = false; server.Dummy.Enabled = false;
                        server.Dummy.EnemyCombatLevel = TrainingLevelMode.Auto; server.Dummy.SyncEnemyCombatLevels(server);
                    }
                    ResetSoloTestSelection();
                    if (previewSpeed != 1f) PreviewSpeed = 1f;
                    ShowHitboxes = false;
                    PreviewPodium = false;
                    foreach (var player in players)
                        if (player.Unit != player.HomeUnit && player.HomeUnit != null) SwitchTestHero(player, player.HomeUnit);
                }
                else if (args.ConnectionState == RemoteConnectionState.Stopped)
                {
                    if (CurrentLobbyPhase == LobbyPhase.PreMatch)
                    {
                        players.RemoveAll(p => p.Connection == conn);
                        BroadcastLobbyState();
                        return;
                    }
                    var dropped = players.Find(p => p.Connection == conn);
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
                QuickStart = QuickStartRequested && network.IsHostStarted,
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
                if (server == null || players.Exists(p => p.Connection == conn)) return;
                string safeName = SanitizePlayerName(msg.PlayerName);
                string hero = ValidHeroOrFirst(msg.PreferredHero);
                string master = ValidMasterOrFirst(msg.PreferredMaster);
                string clientToken = msg.ClientToken ?? "";
                if (clientToken.Length > MaxClientTokenLength) clientToken = clientToken.Substring(0, MaxClientTokenLength);

                if (clientToken.Length > 0)
                {
                    // Reclaim either a disconnected slot or a stale zombie remote connection in Draft/InMatch.
                    var existing = players.Find(p => !p.Connected && p.ClientToken == clientToken);
                    if (existing == null && CurrentLobbyPhase != LobbyPhase.PreMatch && !conn.IsLocalClient)
                        existing = players.Find(p => p.Connected && p.ClientToken == clientToken
                            && p.Connection != null && p.Connection != conn && !p.Connection.IsLocalClient);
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
                        if (staleConn != null && staleConn.IsActive) staleConn.Disconnect(immediately: false);
                        BroadcastLobbyState();
                        if (CurrentLobbyPhase == LobbyPhase.InMatch) SendSnapshotChunksToPlayer(existing, SerializeSnapshotChunks());
                        return;
                    }
                    if (players.Exists(p => p.Connected && p.ClientToken == clientToken))
                        clientToken = Guid.NewGuid().ToString("N");
                }

                if (players.Count >= MaxRoomPlayers && !conn.IsLocalClient)
                {
                    conn.Disconnect(immediately: false);
                    return;
                }

            if ((msg.QuickStart || QuickStartRequested) && players.Count == 0 && conn.IsLocalClient)
            {
                QuickStartRequested = false;
                CurrentLobbyPhase = LobbyPhase.InMatch;
                DraftRemaining = 0f;
            }

            if (CurrentLobbyPhase == LobbyPhase.InMatch)
            {
                int team0Count = 0, team1Count = 0;
                bool hasDroppedCombatant = false;
                for (int i = 0; i < players.Count; i++)
                {
                    if (players[i].Team == 0) team0Count++;
                    else if (players[i].Team == 1) team1Count++;
                    if (!players[i].Connected && players[i].Team <= 1) hasDroppedCombatant = true;
                }
                bool isLocalQuickStart = players.Count == 0 && conn.IsLocalClient;
                bool isFirstQuickOpponent = !launchedFromLobby && !hasDroppedCombatant
                    && team0Count == 1 && team1Count == 0
                    && server.Rounds.RoundNumber <= 1 && server.Rounds.Team0Score == 0 && server.Rounds.Team1Score == 0;

                if (!isLocalQuickStart && !isFirstQuickOpponent)
                {
                    var spectator = CreateSlotPlayer(conn, clientToken, safeName, 2, hero, master, false, false, false, null);
                    players.Add(spectator);
                    BroadcastLobbyState();
                    SendSnapshotChunksToPlayer(spectator, SerializeSnapshotChunks());
                    return;
                }

                if (isLocalQuickStart)
                {
                    if (!server.Rounds.Enabled) StartServerMatch(buyTime: 0f);
                    server.Rounds.UniversalShop = CanPreview;
                    server.Rounds.NoTimeLimit = CanPreview;
                    var unit = SpawnPlayerHero(0, 0, hero, master);
                    Simulation.Face(unit, server.Rounds.SpawnOf(1) - unit.Position, instant: true);
                    var joined = CreateSlotPlayer(conn, clientToken, safeName, 0, hero, master, true, true, true, unit);
                    players.Add(joined);
                    SyncDummyControlledUnit();
                    server.StartRound();
                    SetupDefaultSoloTraining();
                    BroadcastLobbyState();
                    SyncLocalHostFromServer(joined, isTickStep: false);
                    return;
                }

                // isFirstQuickOpponent: start a clean 1v1 Simulation so no solo-training state leaks.
                hadRemotePeer = true;
                var hostPlayer = players.Find(p => p.Team == 0);
                string hostHero = ValidHeroOrFirst(hostPlayer?.HomeUnit?.Loadout ?? hostPlayer?.HeroLoadout);
                string hostMaster = ValidMasterOrFirst(
                    (hostPlayer?.HomeUnit != null ? server.GetMaster(hostPlayer.HomeUnit)?.Loadout : null)
                    ?? hostPlayer?.MasterLoadout);

                server = new Simulation(isAuthority: true, nav: ActiveNav);
                server.Wtf = false;
                server.Rounds.NoTimeLimit = false;
                server.Dummy.Enabled = false;
                server.Paused = false;
                server.PauseTeam = -1;
                serverMatchEpoch++;
                serverNetFrame = pausedNetFrame = 0;
                disconnectedUnitIds.Clear();
                ResetSoloTestSelection();
                StartServerMatch(buyTime: 0f);
                server.Rounds.UniversalShop = false;

                if (hostPlayer != null)
                {
                    hostPlayer.HeroLoadout = hostHero;
                    hostPlayer.MasterLoadout = hostMaster;
                    var hostUnit = SpawnPlayerHero(0, 0, hostHero, hostMaster);
                    Simulation.Face(hostUnit, server.Rounds.SpawnOf(1) - hostUnit.Position, instant: true);
                    hostPlayer.Unit = hostPlayer.HomeUnit = hostUnit;
                }

                var oppUnit = SpawnPlayerHero(1, 0, hero, master);
                Simulation.Face(oppUnit, server.Rounds.SpawnOf(0) - oppUnit.Position, instant: true);
                players.Add(CreateSlotPlayer(conn, clientToken, safeName, 1, hero, master, true, true, true, oppUnit));
                for (int i = 0; i < players.Count; i++) players[i].Inputs = new ServerInputQueue();
                SyncDummyControlledUnit();
                server.StartRound();
                BroadcastLobbyState();
                BroadcastSnapshots();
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
                var player = players.Find(p => p.Connection == conn);
                if (player == null) return;
                bool isHost = IsHostConnection(conn);

                switch ((LobbyCommandKind)msg.Kind)
            {
                case LobbyCommandKind.SetTeam:
                    if (CurrentLobbyPhase != LobbyPhase.PreMatch || msg.IntArg < 0 || msg.IntArg > 2) return;
                    player.Team = (byte)msg.IntArg;
                    player.Ready = false;
                    BroadcastLobbyState();
                    break;
                case LobbyCommandKind.SetReady:
                    if (CurrentLobbyPhase != LobbyPhase.PreMatch) return;
                    player.Ready = msg.IntArg != 0;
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
                    if (Loadouts.HeroKey(msg.StrArg) == null) return;
                    if (CurrentLobbyPhase == LobbyPhase.PreMatch) { player.HeroLoadout = msg.StrArg; BroadcastLobbyState(); }
                    else if (CurrentLobbyPhase == LobbyPhase.DraftHero && player.Team <= 1 && !player.HeroLocked)
                    {
                        if (IsHeroLockedByOther(msg.StrArg, player) && !AreAllPlayableHeroesLocked()) return;
                        player.HeroLoadout = msg.StrArg;
                        if (msg.IntArg != 0)
                        {
                            player.HeroLocked = true;
                            ReassignCollidingUnlockedHovers(msg.StrArg, player);
                            if (AllCombatantsLocked(master: false)) { AutoLockRemainingHeroes(); BeginDraftMaster(); return; }
                        }
                        BroadcastLobbyState();
                    }
                    break;
                case LobbyCommandKind.PickMaster:
                    if (!Loadouts.IsMaster(msg.StrArg)) return;
                    if (CurrentLobbyPhase == LobbyPhase.PreMatch || (CurrentLobbyPhase == LobbyPhase.DraftHero && player.Team <= 1 && !player.MasterLocked && msg.IntArg == 0))
                    { player.MasterLoadout = msg.StrArg; BroadcastLobbyState(); }
                    else if (CurrentLobbyPhase == LobbyPhase.DraftMaster && player.Team <= 1 && !player.MasterLocked)
                    {
                        player.MasterLoadout = msg.StrArg;
                        if (msg.IntArg != 0)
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
                    soloUnitOrders.Clear();
                    for (int i = 0; i < players.Count; i++) players[i].Inputs = new ServerInputQueue();
                    server.Rematch();
                    SyncDummyControlledUnit();
                    BroadcastLobbyState();
                    BroadcastSnapshots();
                    break;
                case LobbyCommandKind.ReturnToDraft:
                    if (CurrentLobbyPhase != LobbyPhase.InMatch || !isHost) return;
                    players.RemoveAll(p => !p.Connected);
                    disconnectedUnitIds.Clear();
                    ResetSoloTestSelection();
                    launchedFromLobby = false;
                    server = new Simulation(isAuthority: true, nav: ActiveNav);
                    serverMatchEpoch++;
                    serverNetFrame = pausedNetFrame = 0;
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
            catch (Exception ex)
            {
                Debug.LogException(ex);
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
            launchedFromLobby = true;
            ResetSoloTestSelection();
            server = new Simulation(isAuthority: true, nav: ActiveNav);
            serverMatchEpoch++;
            serverNetFrame = pausedNetFrame = 0;
            StartServerMatch(buyTime);

            int team0Slot = 0, team1Slot = 0;
            bool hasDisconnectedCombatant = false;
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
            }
            SyncDummyControlledUnit();
            RebuildDisconnectedSetOnServer();
            server.StartRound();
            if (CanPreview && players.Count == 1 && players[0].HomeUnit != null)
                SetupDefaultSoloTraining();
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

        bool IsHostConnection(NetworkConnection conn) =>
            conn != null && conn.IsLocalClient;

        bool HasCombatant() => players.Exists(p => p.Connected && p.Team <= 1);

        byte PickBalancedTeam()
        {
            int t0 = 0, t1 = 0;
            for (int i = 0; i < players.Count; i++)
                if (players[i].Team == 0) t0++; else if (players[i].Team == 1) t1++;
            return (byte)(t0 <= t1 ? 0 : 1);
        }

        bool IsHeroLockedByOther(string hero, Player self) =>
            players.Exists(p => p != self && p.Team <= 1 && p.HeroLocked && p.HeroLoadout == hero);

        bool AreAllPlayableHeroesLocked()
        {
            var playable = Loadouts.PlayableHeroes;
            for (int h = 0; h < playable.Count; h++)
                if (!IsHeroLockedByOther(playable[h], null)) return false;
            return true;
        }

        string ChooseAvailableHero(string preferred, Player self)
        {
            if (Loadouts.HeroKey(preferred) != null && (!IsHeroLockedByOther(preferred, self) || AreAllPlayableHeroesLocked()))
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

        static string ValidHeroOrFirst(string h) =>
            Loadouts.HeroKey(h) != null ? h : (Loadouts.PlayableHeroes.Count > 0 ? Loadouts.PlayableHeroes[0] : Loadouts.Ikki);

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
            if (server == null || network == null || !network.ServerManager.Started) return;
            for (int r = 0; r < players.Count; r++)
            {
                var recipient = players[r];
                if (recipient.Connection == null || !recipient.Connected || !recipient.Connection.IsAuthenticated) continue;
                network.ServerManager.Broadcast(recipient.Connection, new LobbyStateBroadcast
                {
                    Phase = (byte)CurrentLobbyPhase, DraftRemaining = DraftRemaining,
                    OwnSlotIndex = recipient.SlotIndex, MatchEpoch = serverMatchEpoch,
                    SlotsData = WriteLobbySlotsForViewer(recipient.Team),
                }, channel: Channel.Reliable);
                pendingServerSocketFlush = true;
            }
        }

        byte[] WriteLobbySlotsForViewer(byte viewerTeam)
        {
            lobbyBuffer.SetLength(0);
            using (var w = new BinaryWriter(lobbyBuffer, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write((ushort)players.Count);
                for (int i = 0; i < players.Count; i++)
                {
                    var p = players[i];
                    bool revealAlly = CurrentLobbyPhase == LobbyPhase.InMatch || CurrentLobbyPhase == LobbyPhase.PreMatch
                        || viewerTeam == 2 || p.Team == viewerTeam;
                    w.Write(p.SlotIndex); w.Write(p.PlayerName ?? "Игрок"); w.Write(p.Team);
                    w.Write(p.Ready); w.Write(p.Connected); w.Write(p.HeroLocked); w.Write(p.MasterLocked);
                    w.Write(p.HeroLocked || revealAlly ? (p.HeroLoadout ?? "") : "");
                    w.Write(p.MasterLocked || revealAlly ? (p.MasterLoadout ?? "") : "");
                    w.Write(p.HomeUnit?.Id ?? p.Unit?.Id ?? -1);
                }
            }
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
                    var prevPhase = CurrentLobbyPhase;
                    CurrentLobbyPhase = msg.Phase <= (byte)LobbyPhase.InMatch ? (LobbyPhase)msg.Phase : LobbyPhase.PreMatch;
                    DraftRemaining = Mathf.Max(0f, msg.DraftRemaining);

                    if (CurrentLobbyPhase != LobbyPhase.InMatch)
                    {
                        bool epochAdvanced = AdvanceClientMatchEpoch(msgEpoch);
                        if (prevPhase == LobbyPhase.InMatch || epochAdvanced || lastServerSnapshotTick >= 0
                            || (Client != null && (Client.OwnUnitId >= 0 || Client.World.Units.Count > 0 || Client.World.Paused)))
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
