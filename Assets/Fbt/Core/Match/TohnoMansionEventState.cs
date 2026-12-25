using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum MansionIllusionKind : byte
    {
        None = 0,
        FakeGank = 1,
        PhantomNanaya = 2,
    }

    public enum MansionIllusionPhase : byte
    {
        None = 0,
        Active = 1,
        Telegraph = 2,
        FieldQte = 3,
        Aftermath = 4,
    }

    /// <summary>
    /// Interactive gothic candelabrum/mirror light beacon inside the Round 10 Tohno Mansion Event (FFA).
    /// Lighting one expands the activator's personal vision to 1300 u for 10 s, restores 35% max HP
    /// gradually over 7 s (cancelled if damage is taken), and briefly pulses the nearest alive rival
    /// hero's silhouette, while flaring light &amp; chime to alert nearby rivals.
    /// </summary>
    public sealed class TohnoMansionBeacon
    {
        public byte RoomAnchorIndex;
        public Vector2 Position;
        public bool Lit;
        public int LitByUnitId = -1;
        public float LitElapsed;
        public int RevealedTargetId = -1;
        public Vector2 RevealedTargetPos;

        internal void Reset()
        {
            RoomAnchorIndex = 0;
            Position = default;
            Lit = false;
            LitByUnitId = -1;
            LitElapsed = 0f;
            RevealedTargetId = -1;
            RevealedTargetPos = default;
        }
    }

    /// <summary>
    /// Per-victim local hallucination slot driven by the Round 10 Tohno Mansion Event (FFA):
    /// delivers private PhantomNanaya Field QTE and FakeGank disruptions to every non-Tohno hero.
    /// </summary>
    public sealed class MansionIllusionSlot
    {
        public int VictimUnitId = -1;
        public float Cooldown;
        public MansionIllusionKind Kind;
        public MansionIllusionPhase Phase;
        public float Elapsed;
        public float Duration;
        public int TargetMimicUnitId = -1;
        public Vector2 AnchorStartPos;
        public Vector2 AnchorPos;
        public Vector2 Facing = Vector2.UnitX;
        public bool FakeGankInSight;
        public bool FakeGankBaited;
        public QteKey QteExpectedKey;
        public QteKey QteExpectedKey2;
        public bool QteIsDouble;
        public bool QteKey1Done;
        public bool QteKey2Done;
        public float QteParry1Age;
        public float QteParry2Age;
        public QteJudge QteLastJudge;
        public int QteJudgeSeq;

        internal readonly List<Vector2> Waypoints = new List<Vector2>(16);
        internal float RepathTimer;

        public bool IsActive => Kind != MansionIllusionKind.None;

        /// <summary>Exact opposite-side world position of the second Phantom Nanaya during a Double QTE.</summary>
        public Vector2 GetPhantomSecondaryPos(Unit victim) =>
            victim != null ? victim.Position * 2f - AnchorPos : AnchorPos;

        internal void ClearActive(float nextCooldown)
        {
            Kind = MansionIllusionKind.None;
            Phase = MansionIllusionPhase.None;
            Elapsed = 0f;
            Duration = 0f;
            TargetMimicUnitId = -1;
            AnchorStartPos = default;
            AnchorPos = default;
            Facing = Vector2.UnitX;
            FakeGankInSight = false;
            FakeGankBaited = false;
            QteExpectedKey = QteKey.None;
            QteExpectedKey2 = QteKey.None;
            QteIsDouble = false;
            QteKey1Done = false;
            QteKey2Done = false;
            QteParry1Age = 0f;
            QteParry2Age = 0f;
            Cooldown = nextCooldown;
            Waypoints.Clear();
            RepathTimer = 0f;
        }

        internal void Reset()
        {
            VictimUnitId = -1;
            QteLastJudge = QteJudge.None;
            QteJudgeSeq = 0;
            ClearActive(0f);
        }
    }

    /// <summary>
    /// Frozen heartbeat echo slot for every alive hero during the Round 10 Tohno Mansion Event (FFA):
    /// periodically snapshots the hero's position, facing, and pose hint so all other heroes see a crimson
    /// silhouette with a Mystic Eyes activation shockwave through Fog of War without revealing the live hero.
    /// </summary>
    public sealed class MansionHeartbeatPingSlot
    {
        public int UnitId = -1;
        public bool Active;
        public float Elapsed;
        public float Duration;
        public Vector2 Position;
        public Vector2 Facing = Vector2.UnitX;
        /// <summary>0 = idle/stand, 1 = walk/run, 2 = dash/cast.</summary>
        public byte PoseHint;

        internal float Cooldown;

        internal void ClearActive(float nextCooldown)
        {
            Active = false;
            Elapsed = 0f;
            Duration = 0f;
            Position = default;
            Facing = Vector2.UnitX;
            PoseHint = 0;
            Cooldown = nextCooldown;
        }

        internal void Reset()
        {
            UnitId = -1;
            ClearActive(0f);
        }
    }

    /// <summary>
    /// Authoritative buff granted for 10 s when a hero lights one of the 3 Candelabra/Mirror Beacons
    /// inside the Round 10 Tohno Mansion Event (FFA): temporarily raises the event's personal vision cap
    /// from 600 u to 1300 u (and lifts eroded Mystic Eyes by +700 u up to HeroVisionRange), briefly highlights
    /// the nearest alive rival hero's silhouette, and flares light toward nearby rivals.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class MansionBeaconVisionModifier : Modifier
    {
        public Vector2 BeaconPos { get; internal set; }
        public int NearestTargetId { get; internal set; } = -1;
        public Vector2 NearestTargetPos { get; internal set; }
        public float TargetRevealRemaining { get; internal set; }
        public float EnemyFlareRemaining { get; internal set; }

        public static MansionBeaconVisionModifier Of(Unit unit) => unit?.FindModifier<MansionBeaconVisionModifier>();

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (TargetRevealRemaining > 0f)
                TargetRevealRemaining = MathF.Max(0f, TargetRevealRemaining - dt);
            if (EnemyFlareRemaining > 0f)
                EnemyFlareRemaining = MathF.Max(0f, EnemyFlareRemaining - dt);
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(BeaconPos.X);
            w.Write(BeaconPos.Y);
            w.Write(NearestTargetId);
            w.Write(NearestTargetPos.X);
            w.Write(NearestTargetPos.Y);
            w.Write(TargetRevealRemaining);
            w.Write(EnemyFlareRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            float bx = r.ReadSingle();
            float by = r.ReadSingle();
            int targetId = r.ReadInt32();
            float ax = r.ReadSingle();
            float ay = r.ReadSingle();
            float targetRem = r.ReadSingle();
            float flareRem = r.ReadSingle();
            if (!float.IsFinite(bx) || !float.IsFinite(by)
                || targetId < -1 || targetId > 10000
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(targetRem) || targetRem < 0f || targetRem > 30f
                || !float.IsFinite(flareRem) || flareRem < 0f || flareRem > 30f)
                throw new InvalidDataException("Bad MansionBeaconVisionModifier.");
            BeaconPos = new Vector2(bx, by);
            NearestTargetId = targetId;
            NearestTargetPos = new Vector2(ax, ay);
            TargetRevealRemaining = targetRem;
            EnemyFlareRemaining = flareRem;
        }
    }

    /// <summary>
    /// Gradual heal-over-time buff granted when a hero lights a Candelabra Beacon inside the Round 10
    /// Tohno Mansion Event: restores 35% max HP smoothly over 7 s, cancelled immediately on taking any damage.
    /// Kept separate from <see cref="MansionBeaconVisionModifier"/> so taking damage breaks only the heal
    /// while preserving the expanded vision buff. Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class MansionBeaconHealModifier : Modifier
    {
        public float HealPerSecond { get; internal set; }
        public float TotalDuration { get; internal set; } = TohnoMansionEventState.BeaconHealDuration;

        public static MansionBeaconHealModifier Of(Unit unit) => unit?.FindModifier<MansionBeaconHealModifier>();

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnDamage(Unit source, float dealtDamage) => dealtDamage > 0f;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (!sim.Rounds.TohnoMansionEvent.Active) return true;
            float rem = Math.Max(0f, Remaining);
            bool finishing = rem - dt <= 1e-4f;
            float step = finishing ? rem : dt;
            if (sim.IsAuthority && step > 0f && HealPerSecond > 0f)
                sim.Heal(unit, HealPerSecond * step);
            Remaining = rem - dt;
            return finishing;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(HealPerSecond);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float hps = r.ReadSingle();
            float dur = r.ReadSingle();
            if (!float.IsFinite(hps) || hps < 0f || hps > 100000f
                || !float.IsFinite(dur) || dur <= 0f || dur > 60f)
                throw new InvalidDataException("Bad MansionBeaconHealModifier.");
            HealPerSecond = hps;
            TotalDuration = dur;
        }
    }

    /// <summary>
    /// Applied to every round hero for the entire duration of the Round 10 Tohno Mansion Event:
    /// grants +100 move speed (raising the cap to 1000). Undispellable; cleared when the event ends.
    /// Must be registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class MansionEventHeroModifier : Modifier
    {
        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => false;
        public override float MoveSpeedBonus => TohnoMansionEventState.HeroMoveSpeedBonus;
        public override float MoveSpeedCap => TohnoMansionEventState.HeroMoveSpeedCap;

        public static MansionEventHeroModifier Of(Unit unit) => unit?.FindModifier<MansionEventHeroModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime) =>
            !sim.Rounds.TohnoMansionEvent.Active;
    }

    /// <summary>
    /// Authoritative snapshot-serialized state for the Round 10 Tohno Mansion Event
    /// (<see cref="RoundEventId.Round10TohnoMansion"/>): nocturnal mist, personal-only 600 u vision
    /// with out-of-sight allies hidden, closed doors blocking line of sight, 3 light/mirror beacons,
    /// contagious FakeGank / PhantomNanaya illusions, and a 60 s Phase 1 leading into a burning
    /// mansion with a shrinking safe circle in the Grand Entrance Foyer.
    /// </summary>
    public sealed class TohnoMansionEventState
    {
        public const int EventRound = 10;
        public const float MansionBuyTimeDuration = 5f;
        public const float Phase1Duration = 60f;
        public const float HeroMoveSpeedBonus = 100f;
        public const float HeroMoveSpeedCap = 1000f;
        public const float DefaultVisionCap = 600f;
        public const float VisionRecoveryPerSecond = 8.0f;
        public const float BeaconVisionCap = 1300f;
        public const float BeaconVisionBonus = 700f;

        /// <summary>
        /// Current personal vision cap for heroes under the Round 10 Mansion fog debuff:
        /// starts at <see cref="DefaultVisionCap"/> (600 u) and gradually recovers at
        /// +<see cref="VisionRecoveryPerSecond"/> u/s up to full <see cref="Simulation.HeroVisionRange"/> (1800 u).
        /// </summary>
        public static float ComputeCurrentVisionCap(float elapsed) =>
            Math.Clamp(DefaultVisionCap + MathF.Max(0f, elapsed) * VisionRecoveryPerSecond, DefaultVisionCap, Simulation.HeroVisionRange);
        public const float BeaconBuffDuration = 10.0f;
        public const float BeaconHealFraction = 0.35f;
        public const float BeaconHealDuration = 7.0f;
        public const float BeaconTargetRevealDuration = 1.8f;
        public const float BeaconEnemyFlareDuration = 2.4f;
        public const float BeaconEnemyAlertRadius = 2200f;
        public const float BeaconTriggerRadius = 155f;
        public const int BeaconCount = 3;
        public const float MansionEyesDecayPerSecond = 6.0f;

        public const float MinFfaSpawnDistance = 2400f;
        public const float FireStartRadius = 5800f;
        public const float FireMinRadius = 600f;
        public const float FireShrinkDuration = 55f;
        public const float FireFinalHoldDuration = 10f;
        public const float FireCollapseDuration = 25f;
        public const float FireTickInterval = 0.5f;
        public const float FireBaseMaxHpPctPerSec = 4.5f;
        public const float FireMaxHpPctPerSecCap = 14.0f;
        public const float FireMinFlatDps = 28f;

        public const int DoorCount = 24;
        public const uint AllDoorsMask = (1u << DoorCount) - 1u;
        public const float DoorWalkTriggerRadius = 235f;
        public const float DoorDashTriggerRadius = 350f;
        public const float DoorHoldOpenSeconds = 2.0f;
        public const float DoorFloorTolerance = 175f;

        public const int MaxIllusionSlots = 12;
        public const float IllusionPhantomChance = 0.72f;
        public const float IllusionPhantomFailDamage = 120f;
        public const float IllusionPhantomFailStun = 0.55f;
        public const float IllusionPhantomTelegraph = 0.48f;
        public const float IllusionPhantomQteWindow = 1.25f;
        public const float IllusionPhantomDoubleQteWindow = 1.60f;
        public const float IllusionPhantomWrongKeyGrace = 0.50f;
        public const float IllusionPhantomAftermath = 0.72f;
        public const float IllusionFakeGankSpeed = 420f;
        public const float IllusionFakeGankMaxApproach = 6.5f;
        public const float IllusionFakeGankEngageDist = 420f;
        public const float IllusionFakeGankLungeDuration = 0.54f;
        public const float IllusionFakeGankStopDist = 92f;

        public const int MaxHeartbeatPingSlots = 12;
        public const float HeartbeatPingDuration = 2.60f;
        public const float HeartbeatPingInitialMin = 5.0f;
        public const float HeartbeatPingInitialMax = 8.5f;
        public const float HeartbeatPingStagger = 1.9f;
        public const float HeartbeatPingIntervalMin = 8.5f;
        public const float HeartbeatPingIntervalMax = 11.5f;

        // SimEventKind.MansionCue secondaryId constants.
        public const int CueDoorOpen = 1;
        public const int CuePhantomDoorSlam = 2;
        public const int CueBeaconLit = 3;
        public const int CueFireStarted = 4;
        public const int CueIllusionQteWin = 5;
        public const int CueIllusionQteFail = 6;
        public const int CueIllusionFakeGankBaited = 7;
        public const int CueIllusionFakeGankSawThrough = 8;
        public const int CueAllyDistantDeath = 9;
        public const int CueAllyHeartbeatPing = 10;
        public const int CueIllusionQtePartialWin = 11;

        // Entrance spot right in front of the Grand Mahogany Double Doors (#0 at local (0, -2144)), facing north into the foyer.
        public static readonly Vector2 EntranceSpawnLocal = new Vector2(0f, -2440f);

        // 17 verified open-aisle interior + courtyard anchors across both floors (clear of desks, tables, chairs & planters).
        public static readonly (Vector2 LocalPos, float FloorY, byte RoomId)[] RoomAnchors =
        {
            (new Vector2(-2240f, -1060f), MapNavGrid.MansionGroundHeight, 5),   // 0: Зап. гостиная (open SE carpet)
            (new Vector2(2220f, -450f),   MapNavGrid.MansionGroundHeight, 7),   // 1: Столовая (open west dining aisle)
            (new Vector2(-4820f, -1040f), MapNavGrid.MansionGroundHeight, 6),   // 2: Оранжерея (open south conservatory aisle)
            (new Vector2(4820f, -290f),   MapNavGrid.MansionGroundHeight, 8),   // 3: Библиотека (open central cross-aisle)
            (new Vector2(-3700f, -2780f), MapNavGrid.MansionGroundHeight, 2),   // 4: Бальный зал (open center dance floor)
            (new Vector2(2120f, -2340f),  MapNavGrid.MansionGroundHeight, 3),   // 5: Кухня (open NW kitchen aisle)
            (new Vector2(4580f, -2220f),  MapNavGrid.MansionGroundHeight, 4),   // 6: Татами (open north tatami floor)
            (new Vector2(-4420f, 1280f),  MapNavGrid.MansionGroundHeight, 9),   // 7: СЗ коридор 1Э
            (new Vector2(4420f, 1280f),   MapNavGrid.MansionGroundHeight, 10),  // 8: СВ коридор 1Э
            (new Vector2(-3200f, 2280f),  MapNavGrid.MansionUpperHeight,  14),  // 9: Салон Акихи 2Э (open south-center carpet)
            (new Vector2(-4820f, 2380f),  MapNavGrid.MansionUpperHeight,  15),  // 10: Кабинет Акихи 2Э (open mid carpet, clear of desk/chairs)
            (new Vector2(3200f, 2260f),   MapNavGrid.MansionUpperHeight,  16),  // 11: Гостевая 2Э (open south-center carpet)
            (new Vector2(4520f, 2280f),   MapNavGrid.MansionUpperHeight,  17),  // 12: Спальня Сики 2Э (open SW floor)
            (new Vector2(0f, 1240f),      MapNavGrid.MansionUpperHeight,  11),  // 13: Галерея 2Э
            (new Vector2(0f, 2140f),      MapNavGrid.MansionGroundHeight, 18),  // 14: Розовый сад (open south plaza before fountain)
            (new Vector2(-760f, -680f),   MapNavGrid.MansionGroundHeight, 0),   // 15: Фойе Запад
            (new Vector2(760f, -680f),    MapNavGrid.MansionGroundHeight, 0),   // 16: Фойе Восток
        };

        // Fire safe circle always converges on the Grand Entrance Foyer central carpet medallion (Room 0).
        public static readonly Vector2 SafeZoneLocalPos = new Vector2(0f, -960f);
        public const byte SafeZoneDefaultRoomId = 0;

        public bool Active { get; internal set; }
        public int TriggerUnitId { get; internal set; } = -1;
        public sbyte TriggerTeam { get; internal set; } = -1;
        public float RolledChancePercent { get; internal set; }
        public float RollPercent { get; internal set; }
        public int WinnerUnitId { get; internal set; } = -1;
        public float Elapsed { get; internal set; }

        public bool FireActive { get; internal set; }
        public float FireElapsed { get; internal set; }
        public byte SafeZoneRoomId { get; internal set; }
        public Vector2 SafeZoneCenter { get; internal set; }
        public float SafeZoneRadius { get; internal set; } = FireStartRadius;

        public bool FinaleActive { get; internal set; }
        public bool FinaleIsVictory { get; internal set; }
        public sbyte FinaleWinnerTeam { get; internal set; } = -1;
        public RoundEndReason FinaleEndReason { get; internal set; }
        public float FinaleElapsed { get; internal set; }
        public float FinaleDuration { get; internal set; }

        /// <summary>24-bit authoritative mask of currently open doors (bit i = 1 -> open, 0 -> closed &amp; blocks LoS).</summary>
        public uint OpenDoorMask { get; internal set; }
        /// <summary>24-bit swing direction mask for doors (bit i = 1 -> +1 sign, 0 -> -1 sign).</summary>
        public uint DoorPushSignMask { get; internal set; }
        /// <summary>Bitmask of closed doors that currently block Line of Sight inside <see cref="MapNavGrid.MansionSubGrid"/>.</summary>
        public uint BlockedDoorSightMask => Active ? (AllDoorsMask & ~OpenDoorMask) : 0u;

        public readonly TohnoMansionBeacon[] Beacons =
        {
            new TohnoMansionBeacon(),
            new TohnoMansionBeacon(),
            new TohnoMansionBeacon(),
        };

        public readonly List<MansionIllusionSlot> IllusionSlots = new List<MansionIllusionSlot>(MaxIllusionSlots);
        public readonly List<MansionHeartbeatPingSlot> HeartbeatPingSlots = new List<MansionHeartbeatPingSlot>(MaxHeartbeatPingSlots);

        // Saved pre-event capture-zone settings so Round 11+ always restores normal zones (including across mid-event snapshots).
        internal bool SavedHasCaptureZone;
        internal float SavedZoneActivationDuration;
        internal Vector2 SavedZoneCenter;

        // Authority-only runtime timers (not needed on remote client snapshots).
        internal readonly float[] DoorHoldRemaining = new float[DoorCount];
        internal float FireTickAccum;
        internal float PhantomSlamCooldown;
        internal ulong AliveHeroMask;
        internal uint RngState = 1337u;

        internal bool HasSnapshotState => Active || TriggerUnitId >= 0 || RolledChancePercent > 0f;

        internal float NextRand()
        {
            uint x = RngState == 0u ? 0x9E3779B9u : RngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RngState = x;
            return (x & 0x00FFFFFFu) / 16777216f;
        }

        internal float NextRange(float min, float max) => min + (max - min) * NextRand();

        internal void Begin(int triggerUnitId, int triggerTeam, float chancePercent, float rollPercent, uint seed)
        {
            Active = true;
            TriggerUnitId = triggerUnitId;
            TriggerTeam = triggerTeam == 0 || triggerTeam == 1 ? (sbyte)triggerTeam : (sbyte)-1;
            RolledChancePercent = Math.Clamp(chancePercent, 0f, 100f);
            RollPercent = Math.Clamp(rollPercent, 0f, 100f);
            WinnerUnitId = -1;
            Elapsed = 0f;
            FireActive = false;
            FireElapsed = 0f;
            FinaleActive = false;
            FinaleIsVictory = false;
            FinaleWinnerTeam = -1;
            FinaleEndReason = RoundEndReason.None;
            FinaleElapsed = 0f;
            FinaleDuration = 0f;
            SafeZoneRoomId = SafeZoneDefaultRoomId;
            SafeZoneCenter = MapNavGrid.MansionCenter + SafeZoneLocalPos;
            SafeZoneRadius = FireStartRadius;
            OpenDoorMask = 0u;
            DoorPushSignMask = AllDoorsMask;
            Array.Clear(DoorHoldRemaining, 0, DoorHoldRemaining.Length);
            FireTickAccum = 0f;
            PhantomSlamCooldown = 8.5f;
            AliveHeroMask = 0ul;
            RngState = seed == 0u ? 0x51A7F319u : seed;
            for (int i = 0; i < Beacons.Length; i++)
                Beacons[i].Reset();
            IllusionSlots.Clear();
            HeartbeatPingSlots.Clear();
        }

        internal void BeginFinale(int winnerTeam, RoundEndReason reason, bool isVictory, float duration)
        {
            FinaleActive = true;
            FinaleIsVictory = isVictory;
            FinaleWinnerTeam = winnerTeam == 0 || winnerTeam == 1 ? (sbyte)winnerTeam : (sbyte)-1;
            FinaleEndReason = reason;
            FinaleElapsed = 0f;
            FinaleDuration = MathF.Max(0.1f, duration);
            FireActive = false;
            IllusionSlots.Clear();
            HeartbeatPingSlots.Clear();
        }

        internal void EndActive()
        {
            Active = false;
            WinnerUnitId = -1;
            FireActive = false;
            FinaleActive = false;
            FinaleIsVictory = false;
            FinaleWinnerTeam = -1;
            FinaleEndReason = RoundEndReason.None;
            FinaleElapsed = 0f;
            FinaleDuration = 0f;
            OpenDoorMask = 0u;
            Array.Clear(DoorHoldRemaining, 0, DoorHoldRemaining.Length);
            IllusionSlots.Clear();
            HeartbeatPingSlots.Clear();
            AliveHeroMask = 0ul;
            SavedHasCaptureZone = false;
            SavedZoneActivationDuration = 0f;
            SavedZoneCenter = default;
        }

        internal void Reset()
        {
            Active = false;
            TriggerUnitId = -1;
            TriggerTeam = -1;
            RolledChancePercent = 0f;
            RollPercent = 0f;
            WinnerUnitId = -1;
            Elapsed = 0f;
            FireActive = false;
            FireElapsed = 0f;
            FinaleActive = false;
            FinaleIsVictory = false;
            FinaleWinnerTeam = -1;
            FinaleEndReason = RoundEndReason.None;
            FinaleElapsed = 0f;
            FinaleDuration = 0f;
            SafeZoneRoomId = 0;
            SafeZoneCenter = default;
            SafeZoneRadius = FireStartRadius;
            OpenDoorMask = 0u;
            DoorPushSignMask = AllDoorsMask;
            Array.Clear(DoorHoldRemaining, 0, DoorHoldRemaining.Length);
            FireTickAccum = 0f;
            PhantomSlamCooldown = 0f;
            AliveHeroMask = 0ul;
            SavedHasCaptureZone = false;
            SavedZoneActivationDuration = 0f;
            SavedZoneCenter = default;
            for (int i = 0; i < Beacons.Length; i++)
                Beacons[i].Reset();
            IllusionSlots.Clear();
            HeartbeatPingSlots.Clear();
        }

        public static float ComputeFireRadius(float fireElapsed)
        {
            if (fireElapsed <= 0f) return FireStartRadius;
            if (fireElapsed < FireShrinkDuration)
            {
                float t = fireElapsed / FireShrinkDuration;
                return FireStartRadius + (FireMinRadius - FireStartRadius) * t;
            }
            float holdEnd = FireShrinkDuration + FireFinalHoldDuration;
            if (fireElapsed < holdEnd)
                return FireMinRadius;
            float collapseT = Math.Clamp((fireElapsed - holdEnd) / FireCollapseDuration, 0f, 1f);
            return FireMinRadius * (1f - collapseT);
        }

        public MansionIllusionSlot FindIllusionSlot(int victimUnitId)
        {
            for (int i = 0; i < IllusionSlots.Count; i++)
                if (IllusionSlots[i].VictimUnitId == victimUnitId)
                    return IllusionSlots[i];
            return null;
        }

        public MansionHeartbeatPingSlot FindHeartbeatPingSlot(int unitId)
        {
            for (int i = 0; i < HeartbeatPingSlots.Count; i++)
                if (HeartbeatPingSlots[i].UnitId == unitId)
                    return HeartbeatPingSlots[i];
            return null;
        }

        public bool TryGetLocalIllusionState(Unit unit, out LocalIllusionState state)
        {
            state = default;
            if (!Active || unit == null || !unit.IsAlive) return false;
            var slot = FindIllusionSlot(unit.Id);
            if (slot == null || !slot.IsActive) return false;

            if (slot.Kind == MansionIllusionKind.FakeGank)
            {
                bool visible = slot.FakeGankInSight || slot.Phase == MansionIllusionPhase.Aftermath;
                float alpha = !visible ? 0f
                    : slot.Phase == MansionIllusionPhase.Aftermath
                        ? Math.Clamp(1f - slot.Elapsed / MathF.Max(0.1f, slot.Duration), 0f, 1f)
                        : 1f;
                float castProg = slot.Phase == MansionIllusionPhase.Telegraph && slot.Duration > 1e-4f
                    ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f)
                    : 0f;
                bool glitch = slot.Phase == MansionIllusionPhase.Aftermath && slot.FakeGankBaited;

                state = new LocalIllusionState(
                    active: true,
                    replacePropsWithChairs: false,
                    chairStrain01: 0f,
                    chairsStacksGained: 0,
                    chairsStacksMax: 0,
                    audioMuffle01: 0f,
                    heartbeatIntensity01: 0f,
                    heartbeatCalming: false,
                    hasPhantomMinimap: false,
                    phantomMinimapPos: default,
                    hasPhantomUnit: visible,
                    phantomUnitPos: slot.AnchorPos,
                    phantomMimicUnitId: slot.TargetMimicUnitId,
                    phantomUnitAlpha: alpha,
                    hostileDisguiseUnitId: -1,
                    paranoiaStrain01: 0f,
                    cursorPullActive: false,
                    cursorPullTargetPos: default,
                    cursorPullStrength01: 0f,
                    cameraFocusActive: false,
                    cameraFocusPos: default,
                    cameraFocusZoom: 0f,
                    cameraFocusWeight: 0f,
                    deathLinesIntensity01: 0f,
                    hasDeathLinesTarget: false,
                    deathLinesTargetPos: default,
                    fieldQteActive: false,
                    fieldQteBlocksSkillKeys: false,
                    fieldQteExpectedKey: QteKey.None,
                    fieldQteProgress: 0f,
                    fieldQteSweetSpot: 0.65f,
                    fieldQteLastJudge: slot.QteLastJudge,
                    fieldQteJudgeSeq: slot.QteJudgeSeq,
                    fieldQteWorldAnchor: slot.AnchorPos,
                    fieldQteHasWorldAnchor: false,
                    hint: visible ? LocalIllusionHint.FakeGank : LocalIllusionHint.None,
                    hintProgress01: 0f,
                    hideMinimap: true,
                    phantomUnitCastProgress01: castProg,
                    phantomUnitGlitch: glitch);
                return true;
            }

            if (slot.Kind == MansionIllusionKind.PhantomNanaya)
            {
                bool inQte = slot.Phase == MansionIllusionPhase.FieldQte;
                bool inQteGrace = slot.Phase == MansionIllusionPhase.Telegraph && (slot.Duration - slot.Elapsed) <= 0.12f;
                bool fieldQte = inQte || inQteGrace || slot.Phase == MansionIllusionPhase.Aftermath;
                float qteProg = inQte && slot.Duration > 1e-4f
                    ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f)
                    : (inQteGrace ? 0f : 1f);
                float alpha = slot.Phase == MansionIllusionPhase.Aftermath
                    ? Math.Clamp(1f - slot.Elapsed / MathF.Max(0.1f, slot.Duration), 0f, 1f)
                    : 1f;
                Vector2 anchor1 = slot.QteIsDouble
                    ? Vector2.Lerp(unit.Position, slot.AnchorPos, 0.68f)
                    : slot.AnchorPos;
                Vector2 anchor2 = slot.QteIsDouble
                    ? Vector2.Lerp(unit.Position, slot.GetPhantomSecondaryPos(unit), 0.68f)
                    : default;
                state = new LocalIllusionState(
                    active: true,
                    replacePropsWithChairs: false,
                    chairStrain01: 0f,
                    chairsStacksGained: 0,
                    chairsStacksMax: 0,
                    audioMuffle01: 0f,
                    heartbeatIntensity01: 0f,
                    heartbeatCalming: false,
                    hasPhantomMinimap: false,
                    phantomMinimapPos: default,
                    hasPhantomUnit: true,
                    phantomUnitPos: slot.AnchorPos,
                    phantomMimicUnitId: -1,
                    phantomUnitAlpha: alpha,
                    hostileDisguiseUnitId: -1,
                    paranoiaStrain01: 0f,
                    cursorPullActive: false,
                    cursorPullTargetPos: default,
                    cursorPullStrength01: 0f,
                    cameraFocusActive: false,
                    cameraFocusPos: default,
                    cameraFocusZoom: 0f,
                    cameraFocusWeight: 0f,
                    deathLinesIntensity01: inQte ? 0.35f : 0f,
                    hasDeathLinesTarget: false,
                    deathLinesTargetPos: default,
                    fieldQteActive: fieldQte,
                    fieldQteBlocksSkillKeys: inQte,
                    fieldQteExpectedKey: fieldQte ? slot.QteExpectedKey : QteKey.None,
                    fieldQteProgress: qteProg,
                    fieldQteSweetSpot: 0.65f,
                    fieldQteLastJudge: slot.QteLastJudge,
                    fieldQteJudgeSeq: slot.QteJudgeSeq,
                    fieldQteWorldAnchor: anchor1,
                    fieldQteHasWorldAnchor: true,
                    hint: LocalIllusionHint.PhantomNanaya,
                    hintProgress01: inQte ? qteProg : 0f,
                    chromaticShift01: inQte ? 0.32f : 0.14f,
                    hideMinimap: true,
                    fieldQteExpectedKey2: fieldQte && slot.QteIsDouble ? slot.QteExpectedKey2 : QteKey.None,
                    fieldQteKey1Done: slot.QteKey1Done,
                    fieldQteKey2Done: slot.QteKey2Done,
                    fieldQteWorldAnchor2: anchor2,
                    fieldQteHasWorldAnchor2: slot.QteIsDouble);
                return true;
            }

            return false;
        }

        internal static bool IsCombatQteKey(QteKey k) =>
            k == QteKey.Q || k == QteKey.W || k == QteKey.E
            || k == QteKey.D || k == QteKey.F || k == QteKey.R || k == QteKey.T;

        internal bool TryHandleFieldQteInput(Simulation sim, Unit unit, QteKey key)
        {
            if (!Active || sim == null || unit == null || !unit.IsAlive || !IsCombatQteKey(key))
                return false;
            var slot = FindIllusionSlot(unit.Id);
            if (slot == null || slot.Kind != MansionIllusionKind.PhantomNanaya)
                return false;

            bool inGrace = slot.Phase == MansionIllusionPhase.Telegraph && (slot.Duration - slot.Elapsed) <= 0.12f;
            if (slot.Phase != MansionIllusionPhase.FieldQte && !inGrace)
                return false;

            if (slot.QteIsDouble)
            {
                bool hit1 = !slot.QteKey1Done && key == slot.QteExpectedKey;
                bool hit2 = !slot.QteKey2Done && key == slot.QteExpectedKey2;
                if (hit1 || hit2)
                {
                    if (hit1) slot.QteKey1Done = true;
                    else slot.QteKey2Done = true;
                    var parryPos = hit1 ? slot.AnchorPos : slot.GetPhantomSecondaryPos(unit);
                    if (slot.QteKey1Done && slot.QteKey2Done)
                    {
                        float prog = slot.Phase == MansionIllusionPhase.FieldQte && slot.Duration > 1e-4f
                            ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f)
                            : 0.25f;
                        slot.QteLastJudge = prog >= 0.25f && prog <= 0.90f ? QteJudge.Perfect : QteJudge.Good;
                        slot.QteJudgeSeq++;
                        slot.Phase = MansionIllusionPhase.Aftermath;
                        slot.Elapsed = 0f;
                        slot.Duration = IllusionPhantomAftermath;
                        if (sim.IsAuthority)
                            sim.EmitEvent(unit.Id, SimEventKind.MansionCue, position: parryPos, secondaryId: CueIllusionQteWin);
                    }
                    else
                    {
                        if (slot.Phase == MansionIllusionPhase.Telegraph)
                        {
                            slot.Phase = MansionIllusionPhase.FieldQte;
                            slot.Elapsed = 0f;
                            slot.Duration = IllusionPhantomDoubleQteWindow;
                        }
                        if (sim.IsAuthority)
                            sim.EmitEvent(unit.Id, SimEventKind.MansionCue, position: parryPos, secondaryId: CueIllusionQtePartialWin);
                    }
                    return true;
                }

                // Consume accidental double-tap on an already-parried key cleanly without failing.
                if ((slot.QteKey1Done && key == slot.QteExpectedKey) || (slot.QteKey2Done && key == slot.QteExpectedKey2))
                    return true;

                if (slot.Phase == MansionIllusionPhase.Telegraph
                    || (slot.Phase == MansionIllusionPhase.FieldQte && slot.Elapsed + 1e-4f < IllusionPhantomWrongKeyGrace))
                    return true;

                ResolvePhantomFail(sim, unit, slot, QteJudge.WrongKey);
                return true;
            }

            if (key == slot.QteExpectedKey)
            {
                slot.QteKey1Done = true;
                float prog = slot.Phase == MansionIllusionPhase.FieldQte && slot.Duration > 1e-4f
                    ? Math.Clamp(slot.Elapsed / slot.Duration, 0f, 1f)
                    : 0.25f;
                slot.QteLastJudge = prog >= 0.35f && prog <= 0.88f ? QteJudge.Perfect : QteJudge.Good;
                slot.QteJudgeSeq++;
                slot.Phase = MansionIllusionPhase.Aftermath;
                slot.Elapsed = 0f;
                slot.Duration = IllusionPhantomAftermath;
                if (sim.IsAuthority)
                    sim.EmitEvent(unit.Id, SimEventKind.MansionCue, position: slot.AnchorPos, secondaryId: CueIllusionQteWin);
                return true;
            }

            if (slot.Phase == MansionIllusionPhase.Telegraph
                || (slot.Phase == MansionIllusionPhase.FieldQte && slot.Elapsed + 1e-4f < IllusionPhantomWrongKeyGrace))
                return true;

            ResolvePhantomFail(sim, unit, slot, QteJudge.WrongKey);
            return true;
        }

        internal void ResolvePhantomFail(Simulation sim, Unit victim, MansionIllusionSlot slot, QteJudge judge)
        {
            slot.QteLastJudge = judge;
            slot.QteJudgeSeq++;
            slot.Phase = MansionIllusionPhase.Aftermath;
            slot.Elapsed = 0f;
            slot.Duration = IllusionPhantomAftermath;
            if (!sim.IsAuthority || victim == null || !victim.IsAlive) return;

            float failMult = slot.QteIsDouble ? 2f : 1f;
            // Pure disruption on Tohno's allies: never grants Nanaya stacks to Tohno; respects every interrupt-safety guard.
            if (!victim.IsComboProtected && !victim.IsComboAnchored && !victim.IsAnchored
                && !victim.IsProtected && !victim.IsHiddenFromMap
                && (victim.Casting == null || !victim.Casting.IsComboFor(victim)))
            {
                float dmg = MathF.Min(IllusionPhantomFailDamage * failMult, MathF.Max(0f, victim.Health - 1f));
                if (dmg > 0.5f)
                    sim.ApplyDamage(victim, victim, dmg, bypassInvulnerability: false, isDirect: false, breaksInvisibility: false, triggerReactions: false);

                float stunDur = IllusionPhantomFailStun * failMult;
                if (stunDur > 0f
                    && !Simulation.IgnoresActiveStun(victim)
                    && !ReactionCharmModifier.IsStunGuarded(victim))
                {
                    sim.ApplyModifier<StunModifier>(victim, victim, stunDur, isDirect: false);
                }
            }

            sim.EmitEvent(victim.Id, SimEventKind.MansionCue, position: victim.Position, secondaryId: CueIllusionQteFail);
        }

        internal void Write(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(TriggerUnitId);
            w.Write(TriggerTeam);
            w.Write(RolledChancePercent);
            w.Write(RollPercent);
            if (!Active) return;

            w.Write(Elapsed);
            w.Write(WinnerUnitId);
            w.Write(FireActive);
            w.Write(FireElapsed);
            w.Write(FinaleActive);
            if (FinaleActive)
            {
                w.Write(FinaleIsVictory);
                w.Write(FinaleWinnerTeam);
                w.Write((byte)FinaleEndReason);
                w.Write(FinaleElapsed);
                w.Write(FinaleDuration);
            }
            w.Write(SafeZoneRoomId);
            w.Write(SafeZoneCenter.X);
            w.Write(SafeZoneCenter.Y);
            w.Write(SafeZoneRadius);
            w.Write(OpenDoorMask);
            w.Write(DoorPushSignMask);
            w.Write(SavedHasCaptureZone);
            if (SavedHasCaptureZone)
            {
                w.Write(SavedZoneActivationDuration);
                w.Write(SavedZoneCenter.X);
                w.Write(SavedZoneCenter.Y);
            }

            for (int i = 0; i < BeaconCount; i++)
            {
                var b = Beacons[i];
                w.Write(b.RoomAnchorIndex);
                w.Write(b.Position.X);
                w.Write(b.Position.Y);
                w.Write(b.Lit);
                w.Write(b.LitByUnitId);
                w.Write(b.LitElapsed);
                w.Write(b.RevealedTargetId);
                w.Write(b.RevealedTargetPos.X);
                w.Write(b.RevealedTargetPos.Y);
            }

            int slotCount = Math.Min(IllusionSlots.Count, MaxIllusionSlots);
            w.Write((byte)slotCount);
            for (int i = 0; i < slotCount; i++)
            {
                var s = IllusionSlots[i];
                w.Write(s.VictimUnitId);
                w.Write((byte)s.Kind);
                w.Write((byte)s.Phase);
                w.Write(s.QteJudgeSeq);
                w.Write((byte)s.QteLastJudge);
                if (s.Kind == MansionIllusionKind.None) continue;
                w.Write(s.Elapsed);
                w.Write(s.Duration);
                w.Write(s.TargetMimicUnitId);
                w.Write(s.AnchorStartPos.X);
                w.Write(s.AnchorStartPos.Y);
                w.Write(s.AnchorPos.X);
                w.Write(s.AnchorPos.Y);
                w.Write(s.Facing.X);
                w.Write(s.Facing.Y);
                w.Write(s.FakeGankInSight);
                w.Write(s.FakeGankBaited);
                w.Write((byte)s.QteExpectedKey);
                w.Write((byte)s.QteExpectedKey2);
                byte qteFlags = (byte)((s.QteIsDouble ? 1 : 0) | (s.QteKey1Done ? 2 : 0) | (s.QteKey2Done ? 4 : 0));
                w.Write(qteFlags);
                if (s.QteIsDouble)
                {
                    w.Write(s.QteParry1Age);
                    w.Write(s.QteParry2Age);
                }
            }

            int hbCount = Math.Min(HeartbeatPingSlots.Count, MaxHeartbeatPingSlots);
            w.Write((byte)hbCount);
            for (int i = 0; i < hbCount; i++)
            {
                var p = HeartbeatPingSlots[i];
                w.Write(p.UnitId);
                w.Write(p.Active);
                if (!p.Active) continue;
                w.Write(p.Elapsed);
                w.Write(p.Duration);
                w.Write(p.Position.X);
                w.Write(p.Position.Y);
                w.Write(p.Facing.X);
                w.Write(p.Facing.Y);
                w.Write(p.PoseHint);
            }
        }

        internal void Read(BinaryReader r)
        {
            bool active = r.ReadBoolean();
            int trigId = r.ReadInt32();
            sbyte trigTeam = r.ReadSByte();
            float chance = r.ReadSingle();
            float roll = r.ReadSingle();
            if (trigId < -1 || trigId > 10000
                || trigTeam < -1 || trigTeam > 1
                || !float.IsFinite(chance) || chance < 0f || chance > 100.1f
                || !float.IsFinite(roll) || roll < 0f || roll > 100.1f)
                throw new InvalidDataException("Bad TohnoMansionEventState.");

            Active = active;
            TriggerUnitId = trigId;
            TriggerTeam = trigTeam;
            RolledChancePercent = chance;
            RollPercent = roll;

            if (!active)
            {
                FireActive = false;
                FinaleActive = false;
                FinaleIsVictory = false;
                FinaleWinnerTeam = -1;
                FinaleEndReason = RoundEndReason.None;
                FinaleElapsed = 0f;
                FinaleDuration = 0f;
                WinnerUnitId = -1;
                OpenDoorMask = 0u;
                SavedHasCaptureZone = false;
                SavedZoneActivationDuration = 0f;
                SavedZoneCenter = default;
                IllusionSlots.Clear();
                HeartbeatPingSlots.Clear();
                return;
            }

            float elapsed = r.ReadSingle();
            int winnerUnitId = r.ReadInt32();
            bool fireActive = r.ReadBoolean();
            float fireElapsed = r.ReadSingle();
            bool finaleActive = r.ReadBoolean();
            bool finaleVictory = false;
            sbyte finaleWinner = -1;
            var finaleReason = RoundEndReason.None;
            float finaleElapsed = 0f;
            float finaleDur = 0f;
            if (finaleActive)
            {
                finaleVictory = r.ReadBoolean();
                finaleWinner = r.ReadSByte();
                byte reasonByte = r.ReadByte();
                finaleElapsed = r.ReadSingle();
                finaleDur = r.ReadSingle();
                if (finaleWinner < -1 || finaleWinner > 1
                    || reasonByte > (byte)RoundEndReason.MansionDefeat
                    || !float.IsFinite(finaleElapsed) || finaleElapsed < 0f || finaleElapsed > 60f
                    || !float.IsFinite(finaleDur) || finaleDur <= 0f || finaleDur > 60f)
                    throw new InvalidDataException("Bad TohnoMansionEventState finale.");
                finaleReason = (RoundEndReason)reasonByte;
            }
            byte safeRoom = r.ReadByte();
            float safeX = r.ReadSingle();
            float safeY = r.ReadSingle();
            float safeR = r.ReadSingle();
            uint openDoors = r.ReadUInt32();
            uint signDoors = r.ReadUInt32();
            bool savedHasCap = r.ReadBoolean();
            float savedActDur = 0f;
            float savedZoneX = 0f, savedZoneY = 0f;
            if (savedHasCap)
            {
                savedActDur = r.ReadSingle();
                savedZoneX = r.ReadSingle();
                savedZoneY = r.ReadSingle();
                if (!float.IsFinite(savedActDur) || savedActDur < 0f || savedActDur > RoundState.RoundDuration + 1f
                    || !float.IsFinite(savedZoneX) || !float.IsFinite(savedZoneY))
                    throw new InvalidDataException("Bad TohnoMansionEventState saved zone.");
            }
            if (!float.IsFinite(elapsed) || elapsed < 0f || elapsed > 7200f
                || winnerUnitId < -1 || winnerUnitId > 10000
                || !float.IsFinite(fireElapsed) || fireElapsed < 0f || fireElapsed > 7200f
                || !float.IsFinite(safeX) || !float.IsFinite(safeY)
                || !float.IsFinite(safeR) || safeR < 0f || safeR > 20000f)
                throw new InvalidDataException("Bad TohnoMansionEventState body.");

            Elapsed = elapsed;
            WinnerUnitId = winnerUnitId;
            FireActive = fireActive;
            FireElapsed = fireElapsed;
            FinaleActive = finaleActive;
            FinaleIsVictory = finaleVictory;
            FinaleWinnerTeam = finaleWinner;
            FinaleEndReason = finaleReason;
            FinaleElapsed = finaleElapsed;
            FinaleDuration = finaleDur;
            SafeZoneRoomId = safeRoom;
            SafeZoneCenter = new Vector2(safeX, safeY);
            SafeZoneRadius = safeR;
            OpenDoorMask = openDoors & AllDoorsMask;
            DoorPushSignMask = signDoors & AllDoorsMask;
            SavedHasCaptureZone = savedHasCap;
            SavedZoneActivationDuration = savedActDur;
            SavedZoneCenter = savedHasCap ? new Vector2(savedZoneX, savedZoneY) : default;

            for (int i = 0; i < BeaconCount; i++)
            {
                byte roomIdx = r.ReadByte();
                float bx = r.ReadSingle();
                float by = r.ReadSingle();
                bool lit = r.ReadBoolean();
                int litBy = r.ReadInt32();
                float litEl = r.ReadSingle();
                int revAlly = r.ReadInt32();
                float rx = r.ReadSingle();
                float ry = r.ReadSingle();
                if (!float.IsFinite(bx) || !float.IsFinite(by)
                    || litBy < -1 || litBy > 10000
                    || !float.IsFinite(litEl) || litEl < 0f || litEl > 7200f
                    || revAlly < -1 || revAlly > 10000
                    || !float.IsFinite(rx) || !float.IsFinite(ry))
                    throw new InvalidDataException("Bad TohnoMansionBeacon.");
                var b = Beacons[i];
                b.RoomAnchorIndex = roomIdx;
                b.Position = new Vector2(bx, by);
                b.Lit = lit;
                b.LitByUnitId = litBy;
                b.LitElapsed = litEl;
                b.RevealedTargetId = revAlly;
                b.RevealedTargetPos = new Vector2(rx, ry);
            }

            byte slotCount = r.ReadByte();
            if (slotCount > MaxIllusionSlots)
                throw new InvalidDataException("Bad MansionIllusionSlot count.");

            while (IllusionSlots.Count < slotCount) IllusionSlots.Add(new MansionIllusionSlot());
            while (IllusionSlots.Count > slotCount) IllusionSlots.RemoveAt(IllusionSlots.Count - 1);

            for (int i = 0; i < slotCount; i++)
            {
                int victimId = r.ReadInt32();
                var kind = (MansionIllusionKind)r.ReadByte();
                var phase = (MansionIllusionPhase)r.ReadByte();
                int qteSeq = r.ReadInt32();
                var qteJudge = (QteJudge)r.ReadByte();
                if (victimId < -1 || victimId > 10000 || kind > MansionIllusionKind.PhantomNanaya || phase > MansionIllusionPhase.Aftermath)
                    throw new InvalidDataException("Bad MansionIllusionSlot header.");

                var s = IllusionSlots[i];
                s.VictimUnitId = victimId;
                s.Kind = kind;
                s.Phase = phase;
                s.QteJudgeSeq = qteSeq;
                s.QteLastJudge = qteJudge;

                if (kind == MansionIllusionKind.None)
                {
                    s.Elapsed = 0f;
                    s.Duration = 0f;
                    s.TargetMimicUnitId = -1;
                    s.FakeGankInSight = false;
                    s.FakeGankBaited = false;
                    s.QteExpectedKey = QteKey.None;
                    s.QteExpectedKey2 = QteKey.None;
                    s.QteIsDouble = false;
                    s.QteKey1Done = false;
                    s.QteKey2Done = false;
                    s.QteParry1Age = 0f;
                    s.QteParry2Age = 0f;
                    continue;
                }

                float sEl = r.ReadSingle();
                float sDur = r.ReadSingle();
                int mimicId = r.ReadInt32();
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float ax = r.ReadSingle();
                float ay = r.ReadSingle();
                float fx = r.ReadSingle();
                float fy = r.ReadSingle();
                bool inSight = r.ReadBoolean();
                bool baited = r.ReadBoolean();
                var expKey = (QteKey)r.ReadByte();
                var expKey2 = (QteKey)r.ReadByte();
                byte qteFlags = r.ReadByte();
                if (qteFlags > 7)
                    throw new InvalidDataException("Bad MansionIllusionSlot QTE flags.");
                bool isDouble = (qteFlags & 1) != 0;
                float parry1Age = 0f;
                float parry2Age = 0f;
                if (isDouble)
                {
                    parry1Age = r.ReadSingle();
                    parry2Age = r.ReadSingle();
                }
                if (!float.IsFinite(sEl) || sEl < 0f || sEl > 120f
                    || !float.IsFinite(sDur) || sDur < 0f || sDur > 120f
                    || mimicId < -1 || mimicId > 10000
                    || !float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(ax) || !float.IsFinite(ay)
                    || !float.IsFinite(fx) || !float.IsFinite(fy)
                    || !float.IsFinite(parry1Age) || parry1Age < 0f || parry1Age > 120f
                    || !float.IsFinite(parry2Age) || parry2Age < 0f || parry2Age > 120f)
                    throw new InvalidDataException("Bad MansionIllusionSlot body.");

                s.Elapsed = sEl;
                s.Duration = sDur;
                s.TargetMimicUnitId = mimicId;
                s.AnchorStartPos = new Vector2(sx, sy);
                s.AnchorPos = new Vector2(ax, ay);
                s.Facing = new Vector2(fx, fy);
                s.FakeGankInSight = inSight;
                s.FakeGankBaited = baited;
                s.QteExpectedKey = expKey;
                s.QteExpectedKey2 = expKey2;
                s.QteIsDouble = isDouble;
                s.QteKey1Done = (qteFlags & 2) != 0;
                s.QteKey2Done = (qteFlags & 4) != 0;
                s.QteParry1Age = parry1Age;
                s.QteParry2Age = parry2Age;
            }

            byte hbCount = r.ReadByte();
            if (hbCount > MaxHeartbeatPingSlots)
                throw new InvalidDataException("Bad MansionHeartbeatPingSlot count.");

            while (HeartbeatPingSlots.Count < hbCount) HeartbeatPingSlots.Add(new MansionHeartbeatPingSlot());
            while (HeartbeatPingSlots.Count > hbCount) HeartbeatPingSlots.RemoveAt(HeartbeatPingSlots.Count - 1);

            for (int i = 0; i < hbCount; i++)
            {
                int unitId = r.ReadInt32();
                bool pActive = r.ReadBoolean();
                if (unitId < -1 || unitId > 10000)
                    throw new InvalidDataException("Bad MansionHeartbeatPingSlot header.");

                var p = HeartbeatPingSlots[i];
                p.UnitId = unitId;
                p.Active = pActive;
                if (!pActive)
                {
                    p.Elapsed = 0f;
                    p.Duration = 0f;
                    p.Position = default;
                    p.Facing = Vector2.UnitX;
                    p.PoseHint = 0;
                    continue;
                }

                float pEl = r.ReadSingle();
                float pDur = r.ReadSingle();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float fx = r.ReadSingle();
                float fy = r.ReadSingle();
                byte poseHint = r.ReadByte();
                if (!float.IsFinite(pEl) || pEl < 0f || pEl > 30f
                    || !float.IsFinite(pDur) || pDur <= 0f || pDur > 30f
                    || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(fx) || !float.IsFinite(fy)
                    || poseHint > 2)
                    throw new InvalidDataException("Bad MansionHeartbeatPingSlot body.");

                p.Elapsed = pEl;
                p.Duration = pDur;
                p.Position = new Vector2(px, py);
                p.Facing = new Vector2(fx, fy);
                p.PoseHint = poseHint;
            }
        }
    }
}
