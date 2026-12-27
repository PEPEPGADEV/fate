using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Transporting;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Net
{
    public enum TestActionKind : byte
    {
        SetHero = 1,
        SetMaster = 2,
        SetMasterUpgraded = 3,
        SetSealsEmpowered = 4,
        SetWtf = 5,
        SetNoTimeLimit = 6,
        RestoreHeroes = 7,
        EndRound = 8,
        RestartRound = 9,
        StartDuelBriefing = 10,
        StartDuelQuick = 11,
        SkipDuelTimer = 12,
        DuelGold20kAll = 13,
        AddRoundWin = 14,
        GiveGold10k = 15,
        GiveGrailShard = 16,
        GiveRelic = 17,
        GiveTalent = 18,
        GiveAllTalents = 19,
        ResetTalents = 20,
        BmResolve = 21,
        BmRestart = 22,
        BmGiveLot = 23,
        SpawnAlly = 24,
        SpawnEnemy = 25,
        SetDummyEnabled = 26,
        SetDummyConfig = 27,
        ResetDummyCombo = 28,
        ApplyHeroSandboxPreset = 29,
        StartPepsimanBriefing = 30,
        StartPepsimanQuick = 31,
        SkipPepsimanDelay = 32,
        GiveBigPepsiCan = 33,
        ApplyHeroSandboxExtraPreset = 34,
        StartMansionBriefing = 36,
        StartMansionQuick = 37,
        SkipMansionTimer = 38,
        StartTriadDuelBriefing = 39,
        StartTriadDuelQuick = 40,
        StartAngraBriefing = 41,
        StartAngraQuick = 42,
        SkipAngraPhase = 43,
        AddSakuraStageDamage = 44,
        KillUnit = 45,
    }

    /// <summary>Reliable sandbox tool action sent by clients in host-enabled Multiplayer Test Mode (strictly rejected when TestMode is off).</summary>
    public struct TestActionBroadcast : IBroadcast
    {
        public byte Kind;
        public int TargetUnitId;
        public int Arg0;
        public int Arg1;
        public string StrArg;
    }

    public sealed partial class GameNet
    {
        public int SelectedTestUnitId { get; set; } = -1;
        readonly List<(int UnitId, ClientOrderQueue Queue)> soloUnitOrders = new List<(int, ClientOrderQueue)>();

        bool CanRunSoloTest()
        {
            if (!CanCommandForeignUnits || CurrentLobbyPhase != LobbyPhase.InMatch || server == null || Client == null)
                return false;
            var host = FindLocalHostPlayer();
            return host != null && host.Unit != null;
        }

        void ResetSoloTestSelection()
        {
            soloUnitOrders.Clear();
            SelectedTestUnitId = -1;
        }

        bool IsOwnedByOtherHuman(Unit unit, Player actor)
        {
            if (unit == null) return false;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p != actor && p.Connected && (p.HomeUnit == unit || p.Unit == unit))
                    return true;
            }
            return false;
        }

        bool TryQueueSoloUnitOrder(Order order, bool continuous, int commandUnitId)
        {
            if (commandUnitId < 0 || !CanRunSoloTest()) return false;
            var host = FindLocalHostPlayer();
            if (host?.Unit == null || commandUnitId == host.Unit.Id) return false;
            if (server.GetUnit(commandUnitId) is Unit targetUnit && IsOwnedByOtherHuman(targetUnit, host))
                return false;
            for (int i = 0; i < soloUnitOrders.Count; i++)
            {
                if (soloUnitOrders[i].UnitId == commandUnitId)
                {
                    soloUnitOrders[i].Queue.Enqueue(order, continuous);
                    return true;
                }
            }
            var queue = new ClientOrderQueue();
            queue.Enqueue(order, continuous);
            soloUnitOrders.Add((commandUnitId, queue));
            return true;
        }

        void ApplySoloUnitOrders()
        {
            if (!CanRunSoloTest())
            {
                if (soloUnitOrders.Count > 0) soloUnitOrders.Clear();
                return;
            }
            var host = FindLocalHostPlayer();
            for (int i = 0; i < soloUnitOrders.Count; i++)
            {
                var (unitId, queue) = soloUnitOrders[i];
                var ord = queue.DequeueTick();
                if (ord.Kind != OrderKind.None && server.GetUnit(unitId) is Unit targetUnit
                    && !IsOwnedByOtherHuman(targetUnit, host))
                    server.Apply(targetUnit, ord);
            }
        }

        Unit ResolveSoloActionUnit(Player player)
        {
            if (CanRunSoloTest() && player == FindLocalHostPlayer() && SelectedTestUnitId >= 0
                && server.GetUnit(SelectedTestUnitId) is Unit sel)
            {
                if (sel.Kind == UnitKind.Hero) return sel;
                if (sel.Kind == UnitKind.Master && server.GetHero(sel) is Unit selHero) return selHero;
            }
            return player?.Unit;
        }

        public bool RunSoloTest(Func<Simulation, Unit, bool> action)
        {
            if (!CanRunSoloTest() || action == null) return false;
            var host = FindLocalHostPlayer();
            if (host == null) return false;
            SyncEventBriefingHumanMask();
            SyncDummyControlledUnit();
            var target = ResolveSoloActionUnit(host);
            if (!action(server, target)) return false;
            SyncPlayerLoadoutFromUnit(target);
            RefreshTestControl(host);
            if (!soloSandboxSession) BroadcastSnapshots();
            return true;
        }

        public bool RunSoloTest(Action<Simulation, Unit> action) =>
            action != null && RunSoloTest((sim, unit) => { action(sim, unit); return true; });

        public bool RequestTestAction(TestActionKind kind, int targetUnitId = -1, int arg0 = 0, int arg1 = 0, string strArg = "")
        {
            if (!CanPreview || CurrentLobbyPhase != LobbyPhase.InMatch) return false;
            if (server != null && IsHostAuthority)
            {
                var host = FindLocalHostPlayer();
                if (host == null) return false;
                return ExecuteTestActionOnServer(host, isHost: true, kind, targetUnitId, arg0, arg1, strArg ?? "");
            }
            if (!multiplayerTestMode || !IsClientAuthenticated)
                return false;
            network.ClientManager.Broadcast(new TestActionBroadcast
            {
                Kind = (byte)kind,
                TargetUnitId = targetUnitId,
                Arg0 = arg0,
                Arg1 = arg1,
                StrArg = strArg ?? "",
            }, Channel.Reliable);
            pendingClientSocketFlush = true;
            return true;
        }

        void OnTestAction(NetworkConnection conn, TestActionBroadcast msg, Channel channel)
        {
            try
            {
                if (!multiplayerTestMode || CurrentLobbyPhase != LobbyPhase.InMatch || server == null) return;
                var sender = FindPlayerByConnection(conn);
                if (sender == null) return;
                ExecuteTestActionOnServer(sender, IsHostConnection(conn), (TestActionKind)msg.Kind, msg.TargetUnitId, msg.Arg0, msg.Arg1, msg.StrArg ?? "");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        bool ExecuteTestActionOnServer(Player actor, bool isHost, TestActionKind kind, int targetUnitId, int arg0, int arg1, string strArg)
        {
            if (server == null || actor == null) return false;
            SyncEventBriefingHumanMask();
            SyncDummyControlledUnit();

            Unit target = null;
            if (kind == TestActionKind.KillUnit)
            {
                if (isHost)
                {
                    if (targetUnitId >= 0 && server.GetUnit(targetUnitId) is Unit explicitKill)
                        target = explicitKill;
                    else
                        target = ResolveSoloActionUnit(actor);
                }
                else
                {
                    if (targetUnitId >= 0 && server.GetUnit(targetUnitId) is Unit reqKill)
                    {
                        var ownerHero = reqKill.Kind == UnitKind.Master ? server.GetHero(reqKill) : reqKill;
                        if (!IsOwnedByOtherHuman(reqKill, actor) && !IsOwnedByOtherHuman(ownerHero, actor))
                            target = reqKill;
                    }
                    else
                    {
                        target = actor.HomeUnit ?? actor.Unit;
                    }
                }
            }
            else if (isHost)
            {
                if (targetUnitId >= 0 && server.GetUnit(targetUnitId) is Unit explicitUnit && explicitUnit.Kind == UnitKind.Hero)
                    target = explicitUnit;
                else
                    target = ResolveSoloActionUnit(actor);
            }
            else
            {
                // Remote clients in Multiplayer Test Mode act on their own hero (or any unowned bot they explicitly selected).
                if (targetUnitId >= 0 && server.GetUnit(targetUnitId) is Unit reqUnit && reqUnit.Kind == UnitKind.Hero
                    && !IsOwnedByOtherHuman(reqUnit, actor))
                    target = reqUnit;
                else
                    target = actor.HomeUnit ?? actor.Unit;
            }

            bool loadoutChanged = false;
            bool changed = ApplyTestAction(actor, target, kind, arg0, arg1, strArg, out loadoutChanged);
            if (!changed) return false;

            if (loadoutChanged) SyncPlayerLoadoutFromUnit(target);
            var host = FindLocalHostPlayer();
            if (host != null)
            {
                if (soloSandboxSession || isHost) RefreshTestControl(host);
                else SyncLocalHostDirect(host, isTickStep: false);
            }
            if (!soloSandboxSession)
            {
                if (loadoutChanged) BroadcastLobbyState();
                BroadcastSnapshots();
            }
            return true;
        }

        bool ApplyTestAction(Player actor, Unit target, TestActionKind kind, int arg0, int arg1, string strArg, out bool loadoutChanged)
        {
            loadoutChanged = false;
            switch (kind)
            {
                case TestActionKind.SetHero:
                    if (target == null || target.Kind != UnitKind.Hero || Loadouts.HeroKey(strArg) == null || target.Loadout == strArg)
                        return false;
                    server.SetHeroLoadout(target, strArg);
                    loadoutChanged = true;
                    return true;
                case TestActionKind.SetMaster:
                {
                    if (target == null || !Loadouts.IsMaster(strArg)) return false;
                    var m = server.GetMaster(target);
                    if (m == null || m.Loadout == strArg) return false;
                    server.SetMasterLoadout(m, strArg);
                    loadoutChanged = true;
                    return true;
                }
                case TestActionKind.SetMasterUpgraded:
                {
                    var m = target != null ? server.GetMaster(target) : null;
                    bool v = arg0 != 0;
                    if (m == null || m.MasterUpgraded == v) return false;
                    m.MasterUpgraded = v;
                    return true;
                }
                case TestActionKind.SetSealsEmpowered:
                {
                    var m = target != null ? server.GetMaster(target) : null;
                    bool v = arg0 != 0;
                    if (m == null || m.MasterEmpowered == v) return false;
                    m.MasterEmpowered = v;
                    return true;
                }
                case TestActionKind.SetWtf:
                {
                    bool v = arg0 != 0;
                    if (server.Wtf == v) return false;
                    server.Wtf = v;
                    return true;
                }
                case TestActionKind.SetNoTimeLimit:
                {
                    bool v = arg0 != 0;
                    if (server.Rounds.NoTimeLimit == v) return false;
                    server.Rounds.NoTimeLimit = v;
                    return true;
                }
                case TestActionKind.RestoreHeroes:
                    server.RestoreTrainingUnits();
                    return true;
                case TestActionKind.EndRound:
                    if (!server.Rounds.Enabled) return false;
                    server.EndRound(-1);
                    return true;
                case TestActionKind.RestartRound:
                    if (!server.Rounds.Enabled) return false;
                    server.RestartRound();
                    return true;
                case TestActionKind.StartDuelBriefing:
                    if (!server.Rounds.Enabled) return false;
                    server.StartDuelEventRound(showBriefing: true);
                    return true;
                case TestActionKind.StartDuelQuick:
                    if (!server.Rounds.Enabled) return false;
                    server.StartDuelEventRound(showBriefing: false);
                    return true;
                case TestActionKind.StartTriadDuelBriefing:
                    if (!server.Rounds.Enabled) return false;
                    EnsureTriadSandboxTeams(actor.HomeUnit ?? actor.Unit ?? target);
                    server.StartTriadDuelEventRound(showBriefing: true);
                    return true;
                case TestActionKind.StartTriadDuelQuick:
                    if (!server.Rounds.Enabled) return false;
                    EnsureTriadSandboxTeams(actor.HomeUnit ?? actor.Unit ?? target);
                    server.StartTriadDuelEventRound(showBriefing: false);
                    return true;
                case TestActionKind.SkipDuelTimer:
                    return server.SkipDuelEventTimer();
                case TestActionKind.StartPepsimanBriefing:
                    if (!server.Rounds.Enabled) return false;
                    server.StartPepsimanEventRound(showBriefing: true);
                    return true;
                case TestActionKind.StartPepsimanQuick:
                    if (!server.Rounds.Enabled) return false;
                    server.StartPepsimanEventRound(showBriefing: false);
                    return true;
                case TestActionKind.SkipPepsimanDelay:
                    if (!server.Rounds.PepsimanRace.IsActive) return false;
                    server.SkipPepsimanStartDelay();
                    return true;
                case TestActionKind.StartMansionBriefing:
                    if (!server.Rounds.Enabled || (soloSandboxSession && !Simulation.AllowSoloSecretShowcase)) return false;
                    server.StartTohnoMansionEventRound(showBriefing: true);
                    return true;
                case TestActionKind.StartMansionQuick:
                    if (!server.Rounds.Enabled || (soloSandboxSession && !Simulation.AllowSoloSecretShowcase)) return false;
                    server.StartTohnoMansionEventRound(showBriefing: false);
                    return true;
                case TestActionKind.SkipMansionTimer:
                    if (soloSandboxSession && !Simulation.AllowSoloSecretShowcase) return false;
                    return server.SkipTohnoMansionTimer();
                case TestActionKind.StartAngraBriefing:
                    server.StartAngraMainyuEventRound(showBriefing: true);
                    return true;
                case TestActionKind.StartAngraQuick:
                    server.StartAngraMainyuEventRound(showBriefing: false);
                    return true;
                case TestActionKind.SkipAngraPhase:
                    return server.SkipAngraMainyuPhase();
                case TestActionKind.AddSakuraStageDamage:
                {
                    float delta = arg0;
                    if (delta <= 0f)
                    {
                        var angra = server.Rounds.AngraMainyu;
                        int sakuraCount = Math.Max(1, server.CountDarkSakurasInMatch());
                        int curStage = Math.Max(AngraMainyuEventState.InitialStage, (int)angra.SakuraStage);
                        delta = curStage < AngraMainyuEventState.MaxStage
                            ? Math.Max(1f, AngraMainyuEventState.StageThresholdFor(curStage + 1, sakuraCount) - angra.SharedSakuraDamage)
                            : AngraMainyuEventState.StageThresholdFor(2, sakuraCount);
                    }
                    server.AddSakuraStageDamage(delta);
                    return true;
                }
                case TestActionKind.KillUnit:
                    return server.KillTrainingUnit(target);
                case TestActionKind.GiveBigPepsiCan:
                    return target != null && server.GiveBigPepsiCanForTesting(target);
                case TestActionKind.DuelGold20kAll:
                {
                    bool any = false;
                    for (int i = 0; i < server.Units.Count; i++)
                    {
                        var hero = server.Units[i];
                        if (hero != null && hero.Kind == UnitKind.Hero) { hero.Gold += 20000; any = true; }
                    }
                    return any;
                }
                case TestActionKind.AddRoundWin:
                    return server.Rounds.Enabled && (arg0 == 0 || arg0 == 1) && server.AddRoundWin(arg0);
                case TestActionKind.GiveGold10k:
                    if (target == null) return false;
                    target.Gold += 10000;
                    return true;
                case TestActionKind.GiveGrailShard:
                    if (target == null) return false;
                    server.AddHolyGrailShards(target, 1);
                    return true;
                case TestActionKind.GiveRelic:
                    return target != null && server.GiveHeroRelic(target);
                case TestActionKind.GiveTalent:
                    if (target == null || arg0 < (int)TalentTier.White || arg0 > (int)TalentTier.Red) return false;
                    return server.AddTalentCurrency(target, (TalentTier)arg0, 1);
                case TestActionKind.GiveAllTalents:
                    return target != null && (server.AddTalentCurrency(target, TalentTier.White, TalentCatalog.WhiteCount)
                        | server.AddTalentCurrency(target, TalentTier.Yellow, TalentCatalog.YellowCount)
                        | server.AddTalentCurrency(target, TalentTier.Red, TalentCatalog.RedCount));
                case TestActionKind.ResetTalents:
                    return target != null && server.ResetTalents(target, refundCurrency: true);
                case TestActionKind.BmResolve:
                    if (!server.Rounds.BlackMarket.Open) return false;
                    server.ResolveBlackMarketAuction();
                    return true;
                case TestActionKind.BmRestart:
                    if (!server.Rounds.Enabled) return false;
                    server.StartBlackMarketAuction();
                    return true;
                case TestActionKind.BmGiveLot:
                    if (target == null || arg0 < 0 || arg0 >= ItemCatalog.BlackMarketExclusives.Length) return false;
                    return server.GiveBlackMarketLot(target, ItemCatalog.BlackMarketExclusives[arg0]);
                case TestActionKind.SpawnAlly:
                case TestActionKind.SpawnEnemy:
                {
                    var home = actor.HomeUnit ?? actor.Unit ?? target;
                    DecodeSpawnLoadouts(strArg, out string heroLoadout, out string masterLoadout);
                    if (home == null || Loadouts.HeroKey(heroLoadout) == null) return false;
                    bool ally = kind == TestActionKind.SpawnAlly;
                    int team = ally ? home.Team : (home.Team == 0 ? 1 : 0);
                    SpawnHeroInFrontOf(home, team, heroLoadout, masterLoadout);
                    return true;
                }
                case TestActionKind.SetDummyEnabled:
                {
                    bool enabled = arg0 != 0;
                    var home = actor.HomeUnit ?? actor.Unit;
                    if (enabled && CountHeroes() < 2 && home != null)
                        SpawnEnemyInFrontOf(home, PickDefaultEnemyLoadout(), SelectedMaster);
                    server.Dummy.Enabled = enabled;
                    server.Dummy.SyncEnemyCombatLevels(server);
                    return true;
                }
                case TestActionKind.SetDummyConfig:
                {
                    // Pack: Arg0 bits: 0=InfiniteHp, 1=AutoFace, 2=AutoHeal, 3..6=CombatLevel, 7..8=DefenseMode, 9..12=DefenseLevel, 13=Sector360
                    server.Dummy.InfiniteHp = (arg0 & 1) != 0;
                    server.Dummy.AutoFace = (arg0 & (1 << 1)) != 0;
                    server.Dummy.AutoHeal = (arg0 & (1 << 2)) != 0;
                    server.Dummy.EnemyCombatLevel = (TrainingLevelMode)Math.Clamp((arg0 >> 3) & 0xF, 0, (int)TrainingLevelMode.Bonus4);
                    server.Dummy.DefenseMode = (DummyDefenseMode)Math.Clamp((arg0 >> 7) & 0x3, 0, (int)DummyDefenseMode.Parry);
                    server.Dummy.DefenseLevel = Math.Clamp((arg0 >> 9) & 0xF, 1, 5);
                    server.Dummy.DefenseAngle = (arg0 & (1 << 13)) != 0 ? 360f : 180f;
                    server.Dummy.SyncEnemyCombatLevels(server);
                    return true;
                }
                case TestActionKind.ResetDummyCombo:
                    server.Dummy.ResetCombo();
                    return true;
                case TestActionKind.ApplyHeroSandboxPreset:
                {
                    if (target == null) return false;
                    for (int i = 0; i < target.Abilities.Count; i++)
                    {
                        if (target.Abilities[i] is ISandboxPresetAbility presetAb)
                        {
                            presetAb.ApplySandboxPreset(server, target, arg0);
                            return true;
                        }
                    }
                    return false;
                }
                case TestActionKind.ApplyHeroSandboxExtraPreset:
                {
                    if (target == null || (soloSandboxSession && !Simulation.AllowSoloSecretShowcase)) return false;
                    for (int i = 0; i < target.Abilities.Count; i++)
                    {
                        if (target.Abilities[i] is ISandboxPresetAbility presetAb)
                        {
                            presetAb.ApplySandboxExtraPreset(server, target, arg0);
                            return true;
                        }
                    }
                    return false;
                }
                default:
                    return false;
            }
        }

        void EnsureTriadSandboxTeams(Unit home)
        {
            if (server == null || home == null) return;
            var heroes = Loadouts.PlayableHeroes;
            var masters = Loadouts.PlayableMasters;
            int pickOffset = 0;
            for (int team = 0; team < 2; team++)
            {
                int count = 0;
                for (int i = 0; i < server.Units.Count; i++)
                {
                    var u = server.Units[i];
                    if (Simulation.IsRoundHero(u) && u.Team == team) count++;
                }
                while (count < DuelState.TriadMinTeamSize)
                {
                    string h = heroes[(count + team * 3 + pickOffset) % heroes.Count];
                    string m = masters[(count + team * 2 + pickOffset) % masters.Count];
                    pickOffset++;
                    SpawnHeroInFrontOf(home, team, h, m);
                    count++;
                }
            }
        }

        void SyncPlayerLoadoutFromUnit(Unit target)
        {
            if (target == null) return;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].HomeUnit == target)
                {
                    players[i].HeroLoadout = target.Loadout;
                    if (server.GetMaster(target) is Unit m) players[i].MasterLoadout = m.Loadout;
                    break;
                }
            }
        }

        public static int PackDummyConfig(bool infiniteHp, bool autoFace, bool autoHeal, TrainingLevelMode combatLevel, DummyDefenseMode mode, int defenseLevel, bool sector360)
        {
            int packed = 0;
            if (infiniteHp) packed |= 1 << 0;
            if (autoFace) packed |= 1 << 1;
            if (autoHeal) packed |= 1 << 2;
            packed |= (Math.Clamp((int)combatLevel, 0, 15) & 0xF) << 3;
            packed |= (Math.Clamp((int)mode, 0, 3) & 0x3) << 7;
            packed |= (Math.Clamp(defenseLevel, 1, 5) & 0xF) << 9;
            if (sector360) packed |= 1 << 13;
            return packed;
        }

        public void SetTestWtf(bool enabled) => RequestTestAction(TestActionKind.SetWtf, arg0: enabled ? 1 : 0);

        static string PickDefaultEnemyLoadout() => Loadouts.Zenitsu;

        Unit SpawnHeroInFrontOf(Unit home, int team, string loadout, string masterLoadout = null)
        {
            var forward = Simulation.SafeForward(home);
            var side = new Vec2(-forward.Y, forward.X);
            int extraIndex = Math.Max(0, CountHeroes() - 1);
            float sideOffset = extraIndex == 0 ? 0f : (((extraIndex & 1) == 1 ? 1f : -1f) * 150f * ((extraIndex + 1) / 2));
            bool ally = team == home.Team;
            var position = home.Position + forward * (ally ? 200f : 400f) + side * sideOffset;
            if (server.Nav != null && server.Nav.IsLoaded)
            {
                ushort comp = server.Nav.ComponentId(home.Position.X, home.Position.Y);
                byte zone = server.Nav.ZoneId(home.Position.X, home.Position.Y);
                position = server.Nav.NearestFreeInComponent(position, comp, zone);
            }
            string master = Loadouts.IsMaster(masterLoadout) ? masterLoadout : SelectedMaster;
            var spawned = SpawnHero(team, position, loadout, master);
            if (server.Rounds.Enabled) spawned.Gold = server.ComputeGoldGain(spawned, RoundState.RoundGold);
            Simulation.Face(spawned, ally ? forward : home.Position - position, instant: true);
            if (server.Dummy.EnemyCombatLevel != TrainingLevelMode.Auto)
                server.Dummy.SyncEnemyCombatLevels(server);
            return spawned;
        }

        Unit SpawnEnemyInFrontOf(Unit home, string loadout, string masterLoadout = null) =>
            SpawnHeroInFrontOf(home, home.Team == 0 ? 1 : 0, loadout, masterLoadout);

        void SetupDefaultSoloTraining()
        {
            if (server == null || !CanPreview || players.Count != 1 || players[0].HomeUnit == null) return;
            server.Rounds.NoTimeLimit = true;
            SyncDummyControlledUnit();
            if (CountHeroes() < 2)
                SpawnEnemyInFrontOf(players[0].HomeUnit, PickDefaultEnemyLoadout(), SelectedMaster);
            server.Dummy.Enabled = true;
            server.Dummy.InfiniteHp = true;
        }

        static string EncodeSpawnLoadouts(string loadout, string masterLoadout) =>
            string.IsNullOrEmpty(masterLoadout) ? (loadout ?? "") : $"{loadout ?? ""}|{masterLoadout}";

        static void DecodeSpawnLoadouts(string strArg, out string heroLoadout, out string masterLoadout)
        {
            if (string.IsNullOrEmpty(strArg))
            {
                heroLoadout = "";
                masterLoadout = null;
                return;
            }
            int sep = strArg.IndexOf('|');
            if (sep < 0)
            {
                heroLoadout = strArg;
                masterLoadout = null;
                return;
            }
            heroLoadout = strArg.Substring(0, sep);
            masterLoadout = sep + 1 < strArg.Length ? strArg.Substring(sep + 1) : null;
        }

        public bool SpawnTestEnemy(string loadout, string masterLoadout = null) =>
            RequestTestAction(TestActionKind.SpawnEnemy, strArg: EncodeSpawnLoadouts(loadout, masterLoadout));

        public bool SpawnTestAlly(string loadout, string masterLoadout = null) =>
            RequestTestAction(TestActionKind.SpawnAlly, strArg: EncodeSpawnLoadouts(loadout, masterLoadout));

        public bool SelectTestHero(int unitId)
        {
            if (!CanRunSoloTest()) return false;
            var host = FindLocalHostPlayer();
            var unit = server.GetUnit(unitId);
            if (host == null || unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.Loadout == null) return false;
            if (IsOwnedByOtherHuman(unit, host))
            {
                // Never steal another human player's input; select them as the F10 action target only.
                SelectedTestUnitId = unit.Id;
                return true;
            }
            if (host.Unit != unit) SwitchTestHero(host, unit);
            return true;
        }

        public bool RestoreTestHeroes() => RequestTestAction(TestActionKind.RestoreHeroes);

        public bool SetTestDummyEnabled(bool enabled) => RequestTestAction(TestActionKind.SetDummyEnabled, arg0: enabled ? 1 : 0);

        void SyncDummyControlledUnit()
        {
            var host = FindLocalHostPlayer();
            if (server != null && host != null && (host.Unit ?? host.HomeUnit) is Unit controlled)
                server.Dummy.ControlledUnitId = controlled.Id;
        }

        public bool TestNoTimeLimit
        {
            get => (server ?? Client?.World)?.Rounds.NoTimeLimit ?? false;
            set => RequestTestAction(TestActionKind.SetNoTimeLimit, arg0: value ? 1 : 0);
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
            SelectedTestUnitId = -1;
            player.Unit = unit;
            server.Dummy.ClearDummyDefense(unit);
            SyncDummyControlledUnit();
            server.Dummy.SyncEnemyCombatLevels(server);
            RefreshTestControl(player);
        }

        void RefreshTestControl(Player player)
        {
            if (Client == null || server == null || player == null) return;
            queuedOrders.Clear();
            soloUnitOrders.Clear();
            int unitId = player.Unit != null ? player.Unit.Id : -1;
            uint discarded = Client.ResetControl(server, unitId);
            player.Inputs.DiscardThrough(discarded);
            clientMatchEpoch = serverMatchEpoch;
            hasClientMatchEpoch = true;
            lastServerSnapshotTick = server.Tick;
            try { SnapshotApplied?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}
