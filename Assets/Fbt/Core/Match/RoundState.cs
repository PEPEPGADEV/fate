using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RoundEndReason : byte
    {
        None = 0,
        Elimination = 1,
        ZoneCapture = 2,
        TimeoutDraw = 3,
        MutualWipeDraw = 4,
        Forced = 5,
        TimeoutZone = 6,
        PepsimanWin = 7,
        PepsimanDraw = 8,
        MansionSurvived = 9,
        MansionDefeat = 10,
        AngraGrailWin = 11,
    }

    public struct PendingContract
    {
        public int CasterUnitId;
        public int TargetUnitId;
    }

    /// <summary>
    /// Authoritative match round, capture zone, team score, and shop zone state (round_system.lua &amp; holy_grail.lua).
    /// Serialized behind a single header byte when disabled with default stock/contracts so bare sandbox simulations pay 1 byte.
    /// </summary>
    public sealed class RoundState
    {
        public const int MaxPendingContracts = 16;
        public const float RoundDuration = 120f;
        public const float DefaultBuyTime = 5f;
        public const float RoundStartMoveSpeedBonus = 300f;
        public const float RoundStartMoveSpeedDuration = 15f;
        public const int RoundGold = 2500;
        public const int RoundWinGold = 1000;
        public const int RoundWinTarget = 12;
        public const float DefeatConfirmDuration = 7f;
        public const float DefaultZoneRadius = 1400f;
        /// <summary>Extra capture-zone radius fraction per player per team beyond 2v2 (+15% in 3v3, +30% in 4v4, +45% in 5v5, etc.).</summary>
        public const float ZoneRadiusScalePerExtraPlayer = 0.15f;

        /// <summary>Computes normal-round capture-zone radius for a match whose largest team has <paramref name="maxTeamHeroes"/> heroes.</summary>
        public static float ComputeZoneRadiusForTeamSize(int maxTeamHeroes)
        {
            int extra = Math.Max(0, maxTeamHeroes - 2);
            return DefaultZoneRadius * (1f + ZoneRadiusScalePerExtraPlayer * extra);
        }
        /// <summary>Maximum vertical height (game units) at which a combo-protected hero still counts inside the capture zone (excludes sky-flying combos only).</summary>
        public const float ZoneMaxHeight = 500f;
        public const float ZoneCaptureTime = 20f;
        public const float DefaultZoneActivationDelay = 25f;
        /// <summary>Damage multiplier increase per full second of capture-zone overtime (+5% per second).</summary>
        public const float OvertimeDamageRampPerSecond = 0.05f;
        /// <summary>Base return-to-zone grace window (simulated seconds) once overtime is active and contest/trailing hold breaks.</summary>
        public const float OvertimeGraceDuration = 3.5f;
        /// <summary>Minimum return-to-zone grace window (simulated seconds) in late overtime after full taper.</summary>
        public const float OvertimeMinGraceDuration = 1.75f;
        /// <summary>Overtime seconds elapsed before the grace window begins tapering down from <see cref="OvertimeGraceDuration"/>.</summary>
        public const float OvertimeGraceTaperDelay = 20f;
        /// <summary>Duration (simulated seconds) over which the grace window tapers smoothly from <see cref="OvertimeGraceDuration"/> to <see cref="OvertimeMinGraceDuration"/>.</summary>
        public const float OvertimeGraceTaperDuration = 20f;
        /// <summary>Pre-0:00 recent-contest buffer (simulated seconds) so a last-second knockback/exit before 0:00 still triggers overtime.</summary>
        public const float OvertimeEntryBufferDuration = 3.0f;
        /// <summary>Overtime seconds elapsed before the capture zone starts shrinking.</summary>
        public const float OvertimeShrinkDelay = 10f;
        /// <summary>Capture-zone radius shrink fraction per second after <see cref="OvertimeShrinkDelay"/> (5% per second).</summary>
        public const float OvertimeShrinkRatePerSecond = 0.05f;
        /// <summary>Maximum capture-zone radius shrink fraction (-75%, keeping at least 25% of base radius).</summary>
        public const float OvertimeMaxShrinkFraction = 0.75f;
        public const float MaxOvertimeSeconds = 3600f;
        public const int ZoneColumnCount = 5;
        public const int ZoneRowCount = 3;
        public const int ZoneSlotCount = ZoneColumnCount * ZoneRowCount;
        public const int ZoneShiftSmallThreshold = 3;
        public const int GrailGrantRound = 6;
        public const float GrailStatBonus = 10f;
        public const int GrailBoonCount = 3;
        public const float BaseShopRadius = 900f;
        /// <summary>Price multiplier when buying remote-eligible consumables outside both bases (1.5×).</summary>
        public const float RemoteShopPriceMultiplier = 1.5f;
        public const int MasterSealShopCost = 3000;
        public const int MasterRefreshSealsCost = 5000;
        /// <summary>Full-refund undo window (seconds) after buying a Base Shop item.</summary>
        public const float SellGraceDuration = 10f;

        public const int BoonStats = 1;
        public const int BoonEmpoweredSeals = 2;
        public const int BoonMasterUpgrade = 3;

        readonly Vector2[] zoneSlots = new Vector2[ZoneSlotCount];
        readonly int[] obsWardStock = { ItemCatalog.ObserverWardMaxStock, ItemCatalog.ObserverWardMaxStock };
        readonly float[] obsWardRestock = new float[2];
        readonly int[] senWardStock = { ItemCatalog.SentryWardMaxStock, ItemCatalog.SentryWardMaxStock };
        readonly float[] senWardRestock = new float[2];
        readonly List<PendingContract> pendingContracts = new List<PendingContract>(4);
        bool configuredCaptureZone;
        float configuredZoneActivationDuration = DefaultZoneActivationDelay;
        Vector2 configuredFixedZoneCenter;
        internal uint ZoneRngState = 0x9E3779B9u;

        public bool Enabled { get; internal set; }
        public bool Active { get; internal set; }
        public bool PendingNextRound { get; internal set; }
        public bool NoTimeLimit { get; set; }
        public bool UniversalShop { get; set; }

        public int RoundNumber { get; internal set; }
        /// <summary>Monotonic modulo-256 sequence incremented on StartMatch, Rematch, RestartRound, and ResetFirstRoundForMatchStart.</summary>
        public byte FreshMatchSeq { get; internal set; }
        public float Remaining { get; internal set; }
        public float BuyTimeDuration { get; set; }
        public float BuyTimeRemaining { get; internal set; }
        public bool InBuyPhase => Enabled && Active && (BuyTimeRemaining > 0f || Duel.IsSelection);
        /// <summary>True in sandbox/solo modes where matches have no Buy Phase (either rounds disabled, zero buy time, or no-time-limit training).</summary>
        public bool HasNoBuyPhase => !Enabled || BuyTimeDuration <= 1e-4f || NoTimeLimit;
        public RoundEndReason LastEndReason { get; internal set; }
        public sbyte LastRoundWinner { get; internal set; } = -1;
        public int Team0Score { get; internal set; }
        public int Team1Score { get; internal set; }
        public int MatchWinner { get; internal set; } = -1;

        public Vector2 Team0Spawn { get; internal set; } = new Vector2(-300f, 0f);
        public Vector2 Team1Spawn { get; internal set; } = new Vector2(300f, 0f);

        public bool HasCaptureZone { get; internal set; }
        public bool HasZoneLayout { get; private set; }
        public Vector2 ZoneCenter { get; internal set; }
        public float BaseZoneRadius { get; internal set; } = DefaultZoneRadius;
        /// <summary>Current capture-zone radius multiplier (1.0 normally; shrinks smoothly by 5%/s after 10 s of overtime down to 0.25).</summary>
        public float OvertimeZoneScale
        {
            get
            {
                if (!Enabled || !Active || !OvertimeActive || OvertimeElapsed <= OvertimeShrinkDelay)
                    return 1f;
                float shrink = Math.Min(OvertimeMaxShrinkFraction, (OvertimeElapsed - OvertimeShrinkDelay) * OvertimeShrinkRatePerSecond);
                return 1f - shrink;
            }
        }
        /// <summary>Effective capture-zone radius in game units (shrinks smoothly during late overtime).</summary>
        public float ZoneRadius => BaseZoneRadius * OvertimeZoneScale;
        public float ZoneActivationDuration { get; internal set; }
        public float ZoneActivationRemaining { get; internal set; }
        public sbyte ZoneColumn { get; internal set; } = -1;
        public sbyte ZoneRow { get; internal set; } = -1;
        public float ZoneProgress0 { get; internal set; }
        public float ZoneProgress1 { get; internal set; }
        public bool ZoneContested { get; internal set; }
        /// <summary>True while capture-zone progress is suspended (e.g. Master Len Snowstorm isolating a team's last remaining live enemy).</summary>
        public bool ZoneCaptureSuspended { get; internal set; }
        public bool OvertimeActive { get; internal set; }
        public float OvertimeElapsed { get; internal set; }
        public float OvertimeGraceRemaining { get; internal set; }
        /// <summary>Pre-0:00 recent-contest entry buffer remaining (simulated seconds); if &gt; 0 when clock hits 0:00, overtime still triggers with that remaining grace.</summary>
        public float OvertimeEntryGraceRemaining { get; internal set; }
        /// <summary>Maximum return-to-zone grace window at the current overtime duration (3.5 s for first 20 s, tapering smoothly to 1.75 s by 40 s).</summary>
        public float OvertimeMaxGraceDuration
        {
            get
            {
                if (!Enabled || !Active || !OvertimeActive || OvertimeElapsed <= OvertimeGraceTaperDelay)
                    return OvertimeGraceDuration;
                float t = Math.Clamp((OvertimeElapsed - OvertimeGraceTaperDelay) / OvertimeGraceTaperDuration, 0f, 1f);
                return OvertimeGraceDuration - (OvertimeGraceDuration - OvertimeMinGraceDuration) * t;
            }
        }
        /// <summary>Normalized remaining overtime grace wick (1.0 when held/full, 0.0 on expiry).</summary>
        public float OvertimeGraceFraction =>
            Enabled && Active && OvertimeActive
                ? Math.Clamp(OvertimeGraceRemaining / MathF.Max(0.01f, OvertimeMaxGraceDuration), 0f, 1f)
                : 0f;
        /// <summary>True while overtime is active and the return-to-zone grace wick is actively burning down.</summary>
        public bool IsOvertimeGraceBurning =>
            Enabled && Active && OvertimeActive && OvertimeGraceRemaining < OvertimeMaxGraceDuration - 0.05f;
        /// <summary>Whole-percent overtime damage bonus (+5% per full second elapsed in overtime).</summary>
        public int OvertimeDamageBonusPercent =>
            Enabled && Active && OvertimeActive
                ? (int)MathF.Round(MathF.Floor(OvertimeElapsed + 1e-4f) * OvertimeDamageRampPerSecond * 100f)
                : 0;
        /// <summary>Current overtime damage multiplier (1.0 outside overtime, +0.05 per full second elapsed in overtime).</summary>
        public float OvertimeDamageMultiplier =>
            Enabled && Active && OvertimeActive
                ? 1f + MathF.Floor(OvertimeElapsed + 1e-4f) * OvertimeDamageRampPerSecond
                : 1f;
        public bool IsCaptureZoneActive => Enabled && HasCaptureZone && Active && !InBuyPhase && ZoneActivationRemaining <= 0f && !ZoneCaptureSuspended;
        public ReadOnlySpan<Vector2> ZoneSlots => HasZoneLayout ? zoneSlots : ReadOnlySpan<Vector2>.Empty;

        public bool Team0HadDeath { get; internal set; }
        public bool Team1HadDeath { get; internal set; }
        /// <summary>Remaining defeat-confirm seconds for team 0 (&lt; 0 when inactive).</summary>
        public float DefeatRemaining0 { get; internal set; } = -1f;
        /// <summary>Remaining defeat-confirm seconds for team 1 (&lt; 0 when inactive).</summary>
        public float DefeatRemaining1 { get; internal set; } = -1f;
        public BlackMarketState BlackMarket { get; } = new BlackMarketState();
        public DuelState Duel { get; } = new DuelState();
        public EventBriefingState EventBriefing { get; } = new EventBriefingState();
        public PepsimanRaceState PepsimanRace { get; } = new PepsimanRaceState();
        public TohnoMansionEventState TohnoMansionEvent { get; } = new TohnoMansionEventState();
        public AngraMainyuEventState AngraMainyu { get; } = new AngraMainyuEventState();
        public IReadOnlyList<PendingContract> PendingContracts => pendingContracts;

        public bool MatchEnded => MatchWinner >= 0;

        public void ResetWardStock()
        {
            obsWardStock[0] = obsWardStock[1] = ItemCatalog.ObserverWardMaxStock;
            senWardStock[0] = senWardStock[1] = ItemCatalog.SentryWardMaxStock;
            obsWardRestock[0] = obsWardRestock[1] = 0f;
            senWardRestock[0] = senWardRestock[1] = 0f;
        }

        public int GetShopStock(int team, ItemId id) => GetShopStock(team, id, out _, out _);

        public int GetShopStock(int team, ItemId id, out int maxStock, out float restockRemaining)
        {
            if (id == ItemId.WardObserver)
            {
                maxStock = ItemCatalog.ObserverWardMaxStock;
                if ((uint)team <= 1u)
                {
                    restockRemaining = obsWardRestock[team];
                    return obsWardStock[team];
                }
            }
            else if (id == ItemId.WardSentry)
            {
                maxStock = ItemCatalog.SentryWardMaxStock;
                if ((uint)team <= 1u)
                {
                    restockRemaining = senWardRestock[team];
                    return senWardStock[team];
                }
            }
            else
            {
                maxStock = 0;
            }
            restockRemaining = 0f;
            return 0;
        }

        internal bool ConsumeShopStock(int team, ItemId id)
        {
            if ((uint)team > 1u) return false;
            if (id == ItemId.WardObserver)
            {
                if (obsWardStock[team] <= 0) return false;
                obsWardStock[team]--;
                if (obsWardStock[team] < ItemCatalog.ObserverWardMaxStock && obsWardRestock[team] <= 0f)
                    obsWardRestock[team] = ItemCatalog.WardRestockInterval;
                return true;
            }
            if (id == ItemId.WardSentry)
            {
                if (senWardStock[team] <= 0) return false;
                senWardStock[team]--;
                if (senWardStock[team] < ItemCatalog.SentryWardMaxStock && senWardRestock[team] <= 0f)
                    senWardRestock[team] = ItemCatalog.SentryWardRestockInterval;
                return true;
            }
            return false;
        }

        internal void RestoreShopStock(int team, ItemId id, int amount)
        {
            if ((uint)team > 1u || amount <= 0) return;
            if (id == ItemId.WardObserver)
            {
                obsWardStock[team] = Math.Min(ItemCatalog.ObserverWardMaxStock, obsWardStock[team] + amount);
                if (obsWardStock[team] >= ItemCatalog.ObserverWardMaxStock) obsWardRestock[team] = 0f;
            }
            else if (id == ItemId.WardSentry)
            {
                senWardStock[team] = Math.Min(ItemCatalog.SentryWardMaxStock, senWardStock[team] + amount);
                if (senWardStock[team] >= ItemCatalog.SentryWardMaxStock) senWardRestock[team] = 0f;
            }
        }

        internal void StepWardStock(float dt)
        {
            if (!(dt > 0f)) return;
            for (int t = 0; t < 2; t++)
            {
                StepSingleWardStock(ref obsWardStock[t], ref obsWardRestock[t], ItemCatalog.ObserverWardMaxStock, ItemCatalog.WardRestockInterval, dt);
                StepSingleWardStock(ref senWardStock[t], ref senWardRestock[t], ItemCatalog.SentryWardMaxStock, ItemCatalog.SentryWardRestockInterval, dt);
            }
        }

        static void StepSingleWardStock(ref int stock, ref float timer, int maxStock, float restockInterval, float dt)
        {
            if (stock >= maxStock)
            {
                timer = 0f;
                return;
            }
            if (timer <= 0f) timer = restockInterval;
            timer -= dt;
            if (timer <= 1e-4f)
            {
                stock++;
                timer = stock < maxStock ? restockInterval : 0f;
            }
        }

        internal bool HasPendingContract(int casterUnitId, int targetUnitId)
        {
            for (int i = 0; i < pendingContracts.Count; i++)
                if (pendingContracts[i].CasterUnitId == casterUnitId && pendingContracts[i].TargetUnitId == targetUnitId)
                    return true;
            return false;
        }

        internal bool AddPendingContract(int casterUnitId, int targetUnitId)
        {
            if (pendingContracts.Count >= MaxPendingContracts || HasPendingContract(casterUnitId, targetUnitId))
                return false;
            pendingContracts.Add(new PendingContract { CasterUnitId = casterUnitId, TargetUnitId = targetUnitId });
            return true;
        }

        internal void ClearPendingContracts() => pendingContracts.Clear();

        bool HasNonDefaultWardStock() =>
            obsWardStock[0] != ItemCatalog.ObserverWardMaxStock || obsWardStock[1] != ItemCatalog.ObserverWardMaxStock
            || senWardStock[0] != ItemCatalog.SentryWardMaxStock || senWardStock[1] != ItemCatalog.SentryWardMaxStock
            || obsWardRestock[0] != 0f || obsWardRestock[1] != 0f
            || senWardRestock[0] != 0f || senWardRestock[1] != 0f;

        public int ScoreOf(int team) => team == 0 ? Team0Score : team == 1 ? Team1Score : 0;
        public float ZoneProgressOf(int team) => team == 0 ? ZoneProgress0 : team == 1 ? ZoneProgress1 : 0f;
        public Vector2 SpawnOf(int team) => team == 1 ? Team1Spawn : Team0Spawn;

        /// <summary>Maps round score difference to the 5 capture-zone proximity columns (0 closest to Team 0, 2 tied center, 4 closest to Team 1).</summary>
        public static int ColumnForScoreDiff(int team0Score, int team1Score)
        {
            int diff = team0Score - team1Score;
            if (diff < -ZoneShiftSmallThreshold) return 0;
            if (diff < 0) return 1;
            if (diff == 0) return 2;
            if (diff <= ZoneShiftSmallThreshold) return 3;
            return 4;
        }

        public static int ZoneSlotIndex(int column, int row) => column * ZoneRowCount + row;

        public Vector2 GetZoneSlot(int column, int row)
        {
            if (!HasZoneLayout || (uint)column >= ZoneColumnCount || (uint)row >= ZoneRowCount)
                return ZoneCenter;
            return zoneSlots[ZoneSlotIndex(column, row)];
        }

        internal void SeedZoneRng(uint seed) => ZoneRngState = seed == 0u ? 0x9E3779B9u : seed;

        internal uint NextRng()
        {
            uint x = ZoneRngState == 0u ? 0x9E3779B9u : ZoneRngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            ZoneRngState = x;
            return x;
        }

        internal int NextZoneRow() => (int)(NextRng() % (uint)ZoneRowCount);

        internal int NextRandomInt(int exclusiveMax) => exclusiveMax > 1 ? (int)(NextRng() % (uint)exclusiveMax) : 0;

        internal void ConfigureCaptureZone(
            Vector2 team0Spawn,
            Vector2 team1Spawn,
            Vector2? fixedCenter,
            IReadOnlyList<Vector2> grid,
            MapNavGrid nav,
            float activationDelay)
        {
            ZoneActivationDuration = float.IsFinite(activationDelay)
                ? Math.Clamp(activationDelay, 0f, RoundDuration)
                : DefaultZoneActivationDelay;
            HasCaptureZone = true;
            configuredCaptureZone = true;
            configuredZoneActivationDuration = ZoneActivationDuration;
            configuredFixedZoneCenter = default;
            BaseZoneRadius = DefaultZoneRadius;
            ZoneActivationRemaining = ZoneActivationDuration;

            bool hasNav = nav != null && nav.IsLoaded;
            if (grid != null && grid.Count == ZoneSlotCount)
            {
                for (int i = 0; i < ZoneSlotCount; i++)
                {
                    var p = Simulation.IsFinite(grid[i]) ? grid[i] : (team0Spawn + team1Spawn) * 0.5f;
                    zoneSlots[i] = hasNav ? nav.NearestFree(p, MapNavGrid.ZoneArena) : p;
                }
                HasZoneLayout = true;
                ZoneColumn = 2;
                ZoneRow = 1;
                ZoneCenter = zoneSlots[ZoneSlotIndex(2, 1)];
                return;
            }

            if (fixedCenter.HasValue)
            {
                HasZoneLayout = false;
                Array.Clear(zoneSlots, 0, zoneSlots.Length);
                var zone = Simulation.IsFinite(fixedCenter.Value) ? fixedCenter.Value : (team0Spawn + team1Spawn) * 0.5f;
                if (hasNav) zone = nav.NearestFree(zone, MapNavGrid.ZoneArena);
                ZoneCenter = zone;
                configuredFixedZoneCenter = zone;
                ZoneColumn = -1;
                ZoneRow = -1;
                return;
            }

            BuildFallbackZoneGrid(team0Spawn, team1Spawn, nav);
            HasZoneLayout = true;
            ZoneColumn = 2;
            ZoneRow = 1;
            ZoneCenter = zoneSlots[ZoneSlotIndex(2, 1)];
        }

        void BuildFallbackZoneGrid(Vector2 team0Spawn, Vector2 team1Spawn, MapNavGrid nav)
        {
            if (nav != null && nav.IsLoaded && nav.TryGetZoneWalkBounds(MapNavGrid.ZoneArena, out var min, out var max))
            {
                float spanX = max.X - min.X;
                float spanY = max.Y - min.Y;
                float padX = MathF.Min(DefaultZoneRadius, spanX * 0.15f);
                float padY = MathF.Min(DefaultZoneRadius, spanY * 0.18f);
                float x0 = min.X + padX;
                float x1 = max.X - padX;
                if (team0Spawn.X > team1Spawn.X) (x0, x1) = (x1, x0);
                float y0 = min.Y + padY;
                float y1 = max.Y - padY;
                for (int c = 0; c < ZoneColumnCount; c++)
                {
                    float tx = c / (float)(ZoneColumnCount - 1);
                    float x = x0 + (x1 - x0) * tx;
                    for (int r = 0; r < ZoneRowCount; r++)
                    {
                        float ty = r / (float)(ZoneRowCount - 1);
                        float y = y0 + (y1 - y0) * ty;
                        zoneSlots[ZoneSlotIndex(c, r)] = nav.NearestFree(new Vector2(x, y), MapNavGrid.ZoneArena);
                    }
                }
                return;
            }

            var mid = (team0Spawn + team1Spawn) * 0.5f;
            var delta = team1Spawn - team0Spawn;
            float dist = delta.Length();
            var dir = dist > 1e-3f ? delta / dist : Vector2.UnitX;
            var perp = new Vector2(-dir.Y, dir.X);
            float halfX = dist > 100f ? dist * 0.5f : 2000f;
            float halfY = MathF.Min(MathF.Max(halfX * 0.65f, 600f), DefaultZoneRadius * 2.2f);
            for (int c = 0; c < ZoneColumnCount; c++)
            {
                float cx = (c - 2) * 0.35f * halfX;
                for (int r = 0; r < ZoneRowCount; r++)
                {
                    float ry = (r - 1) * halfY;
                    zoneSlots[ZoneSlotIndex(c, r)] = mid + dir * cx + perp * ry;
                }
            }
        }

        internal void SelectZoneForCurrentScore()
        {
            if (configuredCaptureZone)
            {
                HasCaptureZone = true;
                if (ZoneActivationDuration <= 0f && configuredZoneActivationDuration > 0f)
                    ZoneActivationDuration = configuredZoneActivationDuration;
            }
            ZoneActivationRemaining = ZoneActivationDuration;
            ZoneProgress0 = 0f;
            ZoneProgress1 = 0f;
            ZoneContested = false;
            ZoneCaptureSuspended = false;
            if (!HasCaptureZone) return;
            if (!HasZoneLayout)
            {
                ZoneColumn = -1;
                ZoneRow = -1;
                if (configuredCaptureZone)
                    ZoneCenter = configuredFixedZoneCenter;
                return;
            }
            int col = ColumnForScoreDiff(Team0Score, Team1Score);
            int row = NextZoneRow();
            ZoneColumn = (sbyte)col;
            ZoneRow = (sbyte)row;
            ZoneCenter = zoneSlots[ZoneSlotIndex(col, row)];
        }

        static bool IsExcludedByAbility(Unit u)
        {
            for (int i = 0; i < u.abilities.Count; i++)
                if (u.abilities[i] is ICaptureZoneExcludedAbility ex && ex.IsExcludedFromCaptureZone(u))
                    return true;
            return false;
        }

        static bool IsUnitIsolatedFromZoneByAnyAbility(Simulation sim, List<Unit> units, int unitId)
        {
            if (unitId < 0) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
                if (!owner.IsAlive) continue;
                for (int a = 0; a < owner.abilities.Count; a++)
                {
                    if (owner.abilities[a] is ICaptureZoneIsolationAbility iso
                        && iso.TryGetCaptureZoneIsolatedUnits(sim, owner, out var first, out var second)
                        && ((first != null && first.Id == unitId) || (second != null && second.Id == unitId)))
                        return true;
                }
            }
            return false;
        }

        bool IsCaptureZoneSuspendedByAbilities(Simulation sim, List<Unit> units)
        {
            if (sim == null) return false;
            int isolatedVictimTeamMask = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
                if (!owner.IsAlive) continue;
                for (int a = 0; a < owner.abilities.Count; a++)
                {
                    if (owner.abilities[a] is not ICaptureZoneIsolationAbility iso
                        || !iso.TryGetCaptureZoneIsolatedUnits(sim, owner, out _, out var victim))
                        continue;
                    if (victim != null && Simulation.IsRoundHero(victim) && (victim.IsAlive || victim.RoundRevivePending)
                        && (!Duel.IsFighting || Duel.IsDuelist(victim)))
                        isolatedVictimTeamMask |= 1 << victim.Team;
                }
            }
            if (isolatedVictimTeamMask == 0) return false;

            int outsideAliveMask = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!Simulation.IsRoundHero(u) || !u.IsAlive) continue;
                if (Duel.IsFighting && !Duel.IsDuelist(u)) continue;
                if ((isolatedVictimTeamMask & (1 << u.Team)) == 0) continue;
                if (u.PossessedByHeroId >= 0 || sim.IsInVoidTrial(u) || IsUnitIsolatedFromZoneByAnyAbility(sim, units, u.Id))
                    continue;
                outsideAliveMask |= 1 << u.Team;
            }
            return (isolatedVictimTeamMask & ~outsideAliveMask) != 0;
        }

        internal bool StepCaptureZone(Simulation sim, List<Unit> units, float globalDt, float epsilon, out int winner, out int team0InZone, out int team1InZone)
        {
            winner = -1;
            team0InZone = 0;
            team1InZone = 0;
            if (!HasCaptureZone) return false;
            bool zoneSuspendedNow = (AngraMainyu.Active && AngraMainyu.BossAlive)
                || LenSnowstorm.IsCaptureZoneSuspended(sim)
                || IsCaptureZoneSuspendedByAbilities(sim, units);
            if (ZoneActivationRemaining > 0f)
            {
                ZoneActivationRemaining = ZoneActivationRemaining - globalDt <= epsilon
                    ? 0f : ZoneActivationRemaining - globalDt;
                ZoneContested = false;
                ZoneCaptureSuspended = ZoneActivationRemaining <= 0f && zoneSuspendedNow;
                return false;
            }
            if (zoneSuspendedNow)
            {
                ZoneContested = false;
                ZoneCaptureSuspended = true;
                return false;
            }
            ZoneCaptureSuspended = false;
            int c0 = 0, c1 = 0;
            float r2 = ZoneRadius * ZoneRadius;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!Simulation.IsRoundHero(u) || !u.IsAlive
                    || !(Vector2.DistanceSquared(u.Position, ZoneCenter) <= r2)
                    || (Duel.IsFighting && !Duel.IsDuelist(u))
                    || u.IsHiddenFromMap
                    || u.PossessedByHeroId >= 0
                    || (u.IsComboProtected && sim.UnitHeight(u) > ZoneMaxHeight)
                    || IsExcludedByAbility(u)
                    || IsUnitIsolatedFromZoneByAnyAbility(sim, units, u.Id))
                    continue;
                u.ZoneContestSeconds += globalDt;
                if (u.Team == 0) c0++;
                else if (u.Team == 1) c1++;
            }
            team0InZone = c0;
            team1InZone = c1;
            ZoneContested = c0 > 0 && c1 > 0;
            if (c0 > 0 && c1 == 0)
            {
                ZoneProgress0 = Math.Min(ZoneCaptureTime, ZoneProgress0 + globalDt);
                if (ZoneProgress0 >= ZoneCaptureTime - epsilon) { winner = 0; return true; }
            }
            else if (c1 > 0 && c0 == 0)
            {
                ZoneProgress1 = Math.Min(ZoneCaptureTime, ZoneProgress1 + globalDt);
                if (ZoneProgress1 >= ZoneCaptureTime - epsilon) { winner = 1; return true; }
            }
            return false;
        }

        /// <summary>True when capture-zone overtime should stay active: either contested or the non-leading team holds the zone.</summary>
        internal bool ShouldHoldOvertime(int team0InZone, int team1InZone, float epsilon)
        {
            if (!HasCaptureZone) return false;
            if (team0InZone > 0 && team1InZone > 0) return true;
            if (team0InZone == 0 && team1InZone == 0) return false;
            if (team0InZone > 0) return ZoneProgress0 <= ZoneProgress1 + epsilon;
            return ZoneProgress1 <= ZoneProgress0 + epsilon;
        }

        /// <summary>Active defeat countdown for HUD display (returns -1 if none, else team 0 or 1 and remaining seconds).</summary>
        public bool TryGetActiveDefeatCountdown(out int team, out float remaining)
        {
            if (DefeatRemaining0 >= 0f && (DefeatRemaining1 < 0f || DefeatRemaining0 <= DefeatRemaining1))
            {
                team = 0;
                remaining = DefeatRemaining0;
                return true;
            }
            if (DefeatRemaining1 >= 0f)
            {
                team = 1;
                remaining = DefeatRemaining1;
                return true;
            }
            team = -1;
            remaining = 0f;
            return false;
        }

        internal void ResetOvertime()
        {
            OvertimeActive = false;
            OvertimeElapsed = 0f;
            OvertimeGraceRemaining = 0f;
            OvertimeEntryGraceRemaining = 0f;
        }

        internal void Reset()
        {
            Enabled = false;
            Active = false;
            PendingNextRound = false;
            NoTimeLimit = false;
            UniversalShop = false;
            RoundNumber = 0;
            Remaining = 0f;
            BuyTimeDuration = 0f;
            BuyTimeRemaining = 0f;
            LastEndReason = RoundEndReason.None;
            LastRoundWinner = -1;
            FreshMatchSeq = 0;
            Team0Score = 0;
            Team1Score = 0;
            MatchWinner = -1;
            HasCaptureZone = false;
            HasZoneLayout = false;
            configuredCaptureZone = false;
            configuredZoneActivationDuration = DefaultZoneActivationDelay;
            configuredFixedZoneCenter = default;
            Array.Clear(zoneSlots, 0, zoneSlots.Length);
            ZoneRngState = 0x9E3779B9u;
            ZoneCenter = default;
            BaseZoneRadius = DefaultZoneRadius;
            ZoneActivationDuration = 0f;
            ZoneActivationRemaining = 0f;
            ZoneColumn = -1;
            ZoneRow = -1;
            ZoneProgress0 = 0f;
            ZoneProgress1 = 0f;
            ZoneContested = false;
            ZoneCaptureSuspended = false;
            ResetOvertime();
            Team0HadDeath = false;
            Team1HadDeath = false;
            DefeatRemaining0 = -1f;
            DefeatRemaining1 = -1f;
            BlackMarket.Reset();
            Duel.Reset();
            EventBriefing.Reset();
            PepsimanRace.Reset();
            TohnoMansionEvent.Reset();
            AngraMainyu.Reset();
            ResetWardStock();
            pendingContracts.Clear();
        }

        void WriteWardStock(BinaryWriter w)
        {
            for (int t = 0; t < 2; t++)
            {
                w.Write((byte)obsWardStock[t]);
                w.Write(obsWardRestock[t]);
                w.Write((byte)senWardStock[t]);
                w.Write(senWardRestock[t]);
            }
        }

        void ReadWardStock(BinaryReader r)
        {
            for (int t = 0; t < 2; t++)
            {
                int obs = r.ReadByte();
                float obsRem = r.ReadSingle();
                int sen = r.ReadByte();
                float senRem = r.ReadSingle();
                if (obs > ItemCatalog.ObserverWardMaxStock
                    || sen > ItemCatalog.SentryWardMaxStock
                    || !(obsRem >= 0f && obsRem <= ItemCatalog.WardRestockInterval + 1f) || float.IsNaN(obsRem)
                    || !(senRem >= 0f && senRem <= ItemCatalog.SentryWardRestockInterval + 1f) || float.IsNaN(senRem))
                    throw new InvalidDataException("Bad ward shop stock state.");
                obsWardStock[t] = obs;
                obsWardRestock[t] = obsRem;
                senWardStock[t] = sen;
                senWardRestock[t] = senRem;
            }
        }

        void WritePendingContracts(BinaryWriter w)
        {
            int count = Math.Min(pendingContracts.Count, MaxPendingContracts);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                w.Write((short)pendingContracts[i].CasterUnitId);
                w.Write((short)pendingContracts[i].TargetUnitId);
            }
        }

        void ReadPendingContracts(BinaryReader r)
        {
            int count = r.ReadByte();
            if (count > MaxPendingContracts) throw new InvalidDataException("Bad pending contract count.");
            pendingContracts.Clear();
            for (int i = 0; i < count; i++)
            {
                int casterId = r.ReadInt16();
                int targetId = r.ReadInt16();
                if (casterId < 0 || targetId < 0 || casterId == targetId)
                    throw new InvalidDataException("Bad pending contract entry.");
                pendingContracts.Add(new PendingContract { CasterUnitId = casterId, TargetUnitId = targetId });
            }
        }

        internal void Write(BinaryWriter w)
        {
            byte head = 0;
            if (Enabled) head |= 1 << 0;
            bool writeWardStock = HasNonDefaultWardStock();
            if (writeWardStock) head |= 1 << 1;
            bool writeContracts = pendingContracts.Count > 0;
            if (writeContracts) head |= 1 << 2;
            bool writeAngra = AngraMainyu.HasSnapshotState;
            if (writeAngra) head |= 1 << 3;
            bool writeOvertimeEntryGrace = Enabled && !OvertimeActive && OvertimeEntryGraceRemaining > 0f;
            if (writeOvertimeEntryGrace) head |= 1 << 4;
            w.Write(head);
            if (writeWardStock) WriteWardStock(w);
            if (writeContracts) WritePendingContracts(w);
            if (writeAngra) AngraMainyu.Write(w);
            if (!Enabled) return;
            byte flags = 0;
            if (Active) flags |= 1 << 0;
            if (PendingNextRound) flags |= 1 << 1;
            if (NoTimeLimit) flags |= 1 << 2;
            if (UniversalShop) flags |= 1 << 3;
            if (HasCaptureZone) flags |= 1 << 4;
            if (ZoneContested) flags |= 1 << 5;
            bool writeDuel = Duel.HasSnapshotState;
            if (OvertimeActive) flags |= 1 << 6;
            if (writeDuel) flags |= 1 << 7;
            w.Write(flags);
            bool writeBriefing = EventBriefing.HasSnapshotState;
            bool writePepsiman = PepsimanRace.HasSnapshotState;
            bool writeTohnoMansion = TohnoMansionEvent.HasSnapshotState;
            byte deathFlags = 0;
            if (Team0HadDeath) deathFlags |= 1 << 0;
            if (Team1HadDeath) deathFlags |= 1 << 1;
            if (DefeatRemaining0 >= 0f) deathFlags |= 1 << 2;
            if (DefeatRemaining1 >= 0f) deathFlags |= 1 << 3;
            if (writeBriefing) deathFlags |= 1 << 4;
            if (writePepsiman) deathFlags |= 1 << 5;
            if (writeTohnoMansion) deathFlags |= 1 << 6;
            if (HasCaptureZone && ZoneCaptureSuspended) deathFlags |= 1 << 7;
            w.Write(deathFlags);
            w.Write((ushort)Math.Clamp(RoundNumber, 0, ushort.MaxValue));
            w.Write(Remaining);
            w.Write((byte)Math.Clamp(Team0Score, 0, 255));
            w.Write((byte)Math.Clamp(Team1Score, 0, 255));
            w.Write((sbyte)MatchWinner);
            w.Write(Team0Spawn.X); w.Write(Team0Spawn.Y);
            w.Write(Team1Spawn.X); w.Write(Team1Spawn.Y);
            if (HasCaptureZone)
            {
                w.Write(ZoneCenter.X); w.Write(ZoneCenter.Y);
                w.Write(BaseZoneRadius);
                w.Write(ZoneProgress0);
                w.Write(ZoneProgress1);
                w.Write(ZoneActivationDuration);
                w.Write(ZoneActivationRemaining);
                w.Write(ZoneColumn);
                w.Write(ZoneRow);
            }
            if (DefeatRemaining0 >= 0f) w.Write(DefeatRemaining0);
            if (DefeatRemaining1 >= 0f) w.Write(DefeatRemaining1);
            if (OvertimeActive)
            {
                w.Write(OvertimeElapsed);
                w.Write(OvertimeGraceRemaining);
            }
            else if (writeOvertimeEntryGrace)
            {
                w.Write(OvertimeEntryGraceRemaining);
            }
            BlackMarket.Write(w);
            if (writeDuel) Duel.Write(w);
            if (writeBriefing) EventBriefing.Write(w);
            if (writePepsiman) PepsimanRace.Write(w);
            if (writeTohnoMansion) TohnoMansionEvent.Write(w);
            w.Write(BuyTimeDuration);
            w.Write(BuyTimeRemaining);
            w.Write((byte)LastEndReason);
            w.Write(LastRoundWinner);
            w.Write(FreshMatchSeq);
        }

        internal void Read(BinaryReader r)
        {
            byte head = r.ReadByte();
            if ((head & ~0x1F) != 0) throw new InvalidDataException("Bad round header.");
            bool enabled = (head & (1 << 0)) != 0;
            bool hasWardStock = (head & (1 << 1)) != 0;
            bool hasContracts = (head & (1 << 2)) != 0;
            bool hasAngra = (head & (1 << 3)) != 0;
            bool hasOvertimeEntryGrace = (head & (1 << 4)) != 0;
            if (!enabled)
            {
                Reset();
                if (hasWardStock) ReadWardStock(r);
                if (hasContracts) ReadPendingContracts(r);
                if (hasAngra) AngraMainyu.Read(r);
                return;
            }
            if (hasWardStock) ReadWardStock(r); else ResetWardStock();
            if (hasContracts) ReadPendingContracts(r); else pendingContracts.Clear();
            if (hasAngra) AngraMainyu.Read(r); else AngraMainyu.Reset();
            Enabled = true;
            byte flags = r.ReadByte();
            Active = (flags & (1 << 0)) != 0;
            PendingNextRound = (flags & (1 << 1)) != 0;
            NoTimeLimit = (flags & (1 << 2)) != 0;
            UniversalShop = (flags & (1 << 3)) != 0;
            HasCaptureZone = (flags & (1 << 4)) != 0;
            ZoneContested = (flags & (1 << 5)) != 0;
            OvertimeActive = (flags & (1 << 6)) != 0;
            bool hasDuel = (flags & (1 << 7)) != 0;

            byte deathFlags = r.ReadByte();
            Team0HadDeath = (deathFlags & (1 << 0)) != 0;
            Team1HadDeath = (deathFlags & (1 << 1)) != 0;
            bool hasDefeat0 = (deathFlags & (1 << 2)) != 0;
            bool hasDefeat1 = (deathFlags & (1 << 3)) != 0;
            bool hasBriefing = (deathFlags & (1 << 4)) != 0;
            bool hasPepsiman = (deathFlags & (1 << 5)) != 0;
            bool hasTohnoMansion = (deathFlags & (1 << 6)) != 0;
            ZoneCaptureSuspended = HasCaptureZone && (deathFlags & (1 << 7)) != 0;

            RoundNumber = r.ReadUInt16();
            Remaining = r.ReadSingle();
            Team0Score = r.ReadByte();
            Team1Score = r.ReadByte();
            MatchWinner = r.ReadSByte();
            Team0Spawn = new Vector2(r.ReadSingle(), r.ReadSingle());
            Team1Spawn = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (HasCaptureZone)
            {
                ZoneCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
                BaseZoneRadius = r.ReadSingle();
                ZoneProgress0 = r.ReadSingle();
                ZoneProgress1 = r.ReadSingle();
                ZoneActivationDuration = r.ReadSingle();
                ZoneActivationRemaining = r.ReadSingle();
                ZoneColumn = r.ReadSByte();
                ZoneRow = r.ReadSByte();
                if (!Simulation.IsFinite(ZoneCenter) || !(BaseZoneRadius > 0f && BaseZoneRadius <= 20000f)
                    || !(ZoneProgress0 >= 0f && ZoneProgress0 <= ZoneCaptureTime + 0.1f)
                    || !(ZoneProgress1 >= 0f && ZoneProgress1 <= ZoneCaptureTime + 0.1f)
                    || !(ZoneActivationDuration >= 0f && ZoneActivationDuration <= RoundDuration + 1f) || float.IsNaN(ZoneActivationDuration)
                    || !(ZoneActivationRemaining >= 0f && ZoneActivationRemaining <= RoundDuration + 1f) || float.IsNaN(ZoneActivationRemaining)
                    || ZoneColumn < -1 || ZoneColumn >= ZoneColumnCount
                    || ZoneRow < -1 || ZoneRow >= ZoneRowCount
                    || (ZoneColumn < 0) != (ZoneRow < 0))
                    throw new InvalidDataException("Bad round capture zone state.");
            }
            else
            {
                ZoneCenter = default;
                BaseZoneRadius = DefaultZoneRadius;
                ZoneActivationDuration = 0f;
                ZoneActivationRemaining = 0f;
                ZoneColumn = -1;
                ZoneRow = -1;
                ZoneProgress0 = ZoneProgress1 = 0f;
            }

            DefeatRemaining0 = hasDefeat0 ? r.ReadSingle() : -1f;
            DefeatRemaining1 = hasDefeat1 ? r.ReadSingle() : -1f;
            if (OvertimeActive)
            {
                OvertimeElapsed = r.ReadSingle();
                OvertimeGraceRemaining = r.ReadSingle();
                OvertimeEntryGraceRemaining = 0f;
            }
            else
            {
                OvertimeElapsed = 0f;
                OvertimeGraceRemaining = 0f;
                OvertimeEntryGraceRemaining = hasOvertimeEntryGrace ? r.ReadSingle() : 0f;
            }
            BlackMarket.Read(r);
            if (hasDuel) Duel.Read(r); else Duel.Reset();
            if (hasBriefing) EventBriefing.Read(r); else EventBriefing.Reset();
            if (hasPepsiman) PepsimanRace.Read(r); else PepsimanRace.Reset();
            if (hasTohnoMansion) TohnoMansionEvent.Read(r); else TohnoMansionEvent.Reset();
            BuyTimeDuration = r.ReadSingle();
            BuyTimeRemaining = r.ReadSingle();
            byte endReasonByte = r.ReadByte();
            sbyte lastWinner = r.ReadSByte();
            byte freshSeq = r.ReadByte();

            if (!(Remaining >= 0f && Remaining <= RoundDuration + 1f) || float.IsNaN(Remaining)
                || !(BuyTimeDuration >= 0f && BuyTimeDuration <= 60f) || float.IsNaN(BuyTimeDuration)
                || !(BuyTimeRemaining >= 0f && BuyTimeRemaining <= 60f) || float.IsNaN(BuyTimeRemaining)
                || endReasonByte > (byte)RoundEndReason.AngraGrailWin
                || lastWinner < -1 || lastWinner > 1
                || MatchWinner < -1 || MatchWinner > 1
                || !Simulation.IsFinite(Team0Spawn) || !Simulation.IsFinite(Team1Spawn)
                || (hasDefeat0 && !(DefeatRemaining0 >= 0f && DefeatRemaining0 <= DefeatConfirmDuration + 0.1f))
                || (hasDefeat1 && !(DefeatRemaining1 >= 0f && DefeatRemaining1 <= DefeatConfirmDuration + 0.1f))
                || (OvertimeActive && (!(OvertimeElapsed >= 0f && OvertimeElapsed <= MaxOvertimeSeconds + 1f) || float.IsNaN(OvertimeElapsed)
                    || !(OvertimeGraceRemaining >= 0f && OvertimeGraceRemaining <= OvertimeGraceDuration + 0.1f) || float.IsNaN(OvertimeGraceRemaining)))
                || (!OvertimeActive && hasOvertimeEntryGrace && (!(OvertimeEntryGraceRemaining >= 0f && OvertimeEntryGraceRemaining <= OvertimeEntryBufferDuration + 0.1f) || float.IsNaN(OvertimeEntryGraceRemaining))))
                throw new InvalidDataException("Bad round state.");
            LastEndReason = (RoundEndReason)endReasonByte;
            LastRoundWinner = lastWinner;
            FreshMatchSeq = freshSeq;
        }
    }
}
