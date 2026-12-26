using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum DuelPhase : byte
    {
        Inactive = 0,
        Selection = 1,
        Intro = 2,
        Fighting = 3,
        VoidEscapeHold = 4,
    }

    public enum DuelMode : byte
    {
        Classic = 0,
        Triad = 1,
    }

    public enum TriadRole : byte
    {
        None = 0,
        Head = 1,
        Hands = 2,
        Legs = 3,
    }

    [Flags]
    public enum TriadMalfunction : byte
    {
        None = 0,
        HandsGunDamaged = 1 << 0,
        LegsControlsBroken = 1 << 1,
        HeadConcussed = 1 << 2,
        All = HandsGunDamaged | LegsControlsBroken | HeadConcussed,
    }

    public enum DuelMerchantOffer : byte
    {
        HorseMotivation = 1,
        TrainedAssassin = 2,
        TagInItem = 3,
        HorseDisrespect = 4,
        SquashRain = 5,
        SquashSquad = 6,
        TomatoPack = 7,
        BigBob = 8,
    }

    public struct DuelBetEntry
    {
        public int UnitId;
        public sbyte TargetTeam; // 0 = Team 0 (Blue), 1 = Team 1 (Red)
        public int Amount;
    }

    /// <summary>
    /// Authoritative state for the Round 8 &amp; Round 16 1v1 Duel Event: 30 s waiting rooms with Entry Seals,
    /// full Base Shop access, and the Pig Merchant ("БОЛЬШИЕ ВЫИГРЫШИ") with buffs, debuffs, squash items,
    /// and 2× gold betting; 5 s pre-duel theatrical intro on the cavern arena; 1v1 arena combat with a 10 s
    /// central capture circle, locked duelist Q/W/E/D seals (F/R allowed), allied Master redirection, and 3 s ally tag-in.
    /// </summary>
    public sealed class DuelState
    {
        public const int EventRound = 8;
        public const int RepeatEventRound = 16;
        public const int TriadMinTeamSize = 3;
        /// <summary>Fallback snap radius (game units) around Hands' cursor when Head casts a unit-targeted skill.</summary>
        public const float TriadCursorTargetSnapRadius = 220f;
        public static bool IsEventRound(int roundNumber) => roundNumber == EventRound || roundNumber == RepeatEventRound;

        public const float SelectionDuration = 45f;
        public const float IntroDuration = 5f;
        public const float VoidEscapeHoldDuration = 30f;
        public const float ZoneActivationDelay = 10f;
        public const float ZoneRadius = 1400f;
        public const float SealRadius = 240f;
        public const float VoidMirrorInteractRadius = 225f;
        public const float VoidMirrorLeaveRadius = 265f;
        public const float AllyMasterLockoutDuration = 1f;
        public const float ArenaSpawnOffset = 3260f;
        public const float LobbySpawnOffsetX = 320f;
        public const float LobbyShopHalfExtent = MapNavGrid.DuelLobbyHalfSize + 64f;

        // Pig Merchant ("БОЛЬШИЕ ВЫИГРЫШИ") tuning.
        public const int HorseCost = 5000;
        public const float HorseAllStatsBonus = 15f;
        public const float HorseBuffDuration = 60f;
        public const int AssassinCost = 5000;
        public const float AssassinSlowAmount = 50f;
        public const float AssassinSlowDuration = 30f;
        public const int TagInCost = 7500;
        public const float TagInDuration = 3f;
        public const float TagInTeamCooldown = 15f;
        public const int SquashRainCost = 8500;
        public const float SquashRainDuration = 15f;
        public const float SquashRainSpawnInterval = 0.36f;
        public const float SquashRainFallDuration = 0.68f;
        public const float SquashRainMinSeparation = 250f;
        public const int SquashSquadCost = 10000;
        public const float SquashSquadDuration = 30f;
        public const int SquashSquadCount = 8;
        public const float SquashSquadRingRadius = 600f;
        public const int TomatoCost = 500;
        public const byte TomatoCharges = 10;
        public const float TomatoCooldown = 0.25f;
        public const int BigBobCost = 12500;
        public const float BigBobSpawnForwardOffset = 220f;
        public const float BigBobSpawnSideOffset = 140f;
        public const float BigBobVisualScale = 1.85f;
        public const float BigBobHopRange = 650f;
        public const float BigBobHopRestDuration = 0.90f;
        public const float BigBobPreLaunchDuration = 0.80f;
        public const float BigBobRiseDuration = 1.04f;
        public const float BigBobFallDuration = 0.56f;
        public const float BigBobIntroFallDuration = 0.75f;
        public const float BigBobSlamHoldDuration = 1.10f;
        public const float BigBobDirectRadius = 200f;
        public const float BigBobImpactRadius = 385f;
        public const float BigBobDirectDamage = 750f;
        public const float BigBobSplashDamage = 300f;
        public const float BigBobDirectStunDuration = 1.5f;
        public const float BigBobSplashStunDuration = 0.6f;
        public const int BetPayoutMultiplier = 2;

        // 5 s pre-duel intro cue timings (elapsed seconds since Intro started).
        // Assassin ambushes from behind right at the start of the 5 s barrier delay; Horses motivate/disrespect alongside!
        public const float IntroAssassinAppearElapsed = 0.15f;
        public const float IntroHorseCueElapsed = 0.30f;
        public const float IntroAssassinHitElapsed = 0.85f;

        // SimEventKind.DuelCue secondary IDs.
        public const short CueHorseSpawn = 1;
        public const short CueAssassinAppear = 2;
        public const short CueAssassinHit = 3;
        public const short CueFightStart = 4;
        public const short CueTagInReturn = 5;
        public const short CueHorseDisrespectSpawn = 6;
        public const short CueBetWon = 7;
        public const short CueTomatoThrow = 8;
        public const short CueTriadHandsDamaged = 9;
        public const short CueTriadLegsBroken = 10;
        public const short CueTriadHeadConcussed = 11;
        public const short CueTriadRepaired = 12;

        // Triad Duel escalating crew/module malfunction tuning (World-of-Tanks-style battle damage).
        public const float TriadMalfunctionBaseChance = 0.06f;
        public const float TriadMalfunctionRampPerMinute = 0.44f;
        public const float TriadMalfunctionMaxChance = 0.75f;
        public const float TriadMalfunctionDotScale = 0.40f;
        public const float TriadMalfunctionMinDamage = 15f;
        public const float TriadMalfunctionIcd = 30.0f;
        public const float TriadMalfunctionPostRepairGrace = 2.5f;
        public const float TriadHeadConcussedVisionRadius = 480f;
        public const int TriadScrambleSkillCount = 7; // Q/W/E/D/F/R/T (slot 7 = G stays fixed for the Repair Book)

        public DuelPhase Phase { get; internal set; }
        public DuelMode Mode { get; internal set; }
        public bool IsActive => Phase != DuelPhase.Inactive;
        public bool IsSelection => Phase == DuelPhase.Selection;
        public bool IsIntro => Phase == DuelPhase.Intro;
        public bool IsPreFight => Phase == DuelPhase.Selection || Phase == DuelPhase.Intro;
        public bool IsFighting => Phase == DuelPhase.Fighting;
        public bool IsVoidEscapeHold => Phase == DuelPhase.VoidEscapeHold;
        public bool IsClassic => IsActive && Mode == DuelMode.Classic;
        public bool IsClassicFighting => IsFighting && Mode == DuelMode.Classic;
        public bool IsTriad => IsActive && Mode == DuelMode.Triad;
        public bool IsTriadSelection => IsSelection && Mode == DuelMode.Triad;
        public bool IsTriadFighting => IsFighting && Mode == DuelMode.Triad;
        public bool IsTriadArena => IsTriad && (IsIntro || IsFighting);
        /// <summary>Temporarily disables the Duel Waiting Room Void Mirror so allies do not see Tohno's secret Void Trial.</summary>
        public const bool VoidMirrorEnabled = false;
        /// <summary>True while the Duel Waiting Room Void Mirror is active (Selection through Fighting; vanishes once the duel ends).</summary>
        public bool IsVoidMirrorActive => VoidMirrorEnabled && IsClassic && (Phase == DuelPhase.Selection || Phase == DuelPhase.Intro || Phase == DuelPhase.Fighting);

        /// <summary>Remaining seconds in the 45 s waiting-room champion selection phase.</summary>
        public float SelectionRemaining { get; internal set; }
        /// <summary>Remaining seconds in the 5 s pre-duel arena intro staging phase.</summary>
        public float IntroRemaining { get; internal set; }
        /// <summary>Locked winner team (0/1) while waiting up to 30 s for a hero in Round 8 Void Trial to escape.</summary>
        public sbyte PendingVoidHoldWinner { get; internal set; } = -1;
        /// <summary>Locked round-end reason while waiting for a hero in Round 8 Void Trial to escape.</summary>
        public RoundEndReason PendingVoidHoldReason { get; internal set; }
        /// <summary>Remaining seconds on the post-duel Void Trial escape window (for waiting players' HUD).</summary>
        public float VoidHoldRemaining { get; internal set; }

        /// <summary>Unit ID of the Team 0 hero currently standing closest to Team 0's entry seal (-1 if none).</summary>
        public int Candidate0Id { get; internal set; } = -1;
        /// <summary>Unit ID of the Team 1 hero currently standing closest to Team 1's entry seal (-1 if none).</summary>
        public int Candidate1Id { get; internal set; } = -1;

        /// <summary>Unit ID of the selected Team 0 duelist (-1 outside Intro/Fighting).</summary>
        public int Duelist0Id { get; internal set; } = -1;
        /// <summary>Unit ID of the selected Team 1 duelist (-1 outside Intro/Fighting).</summary>
        public int Duelist1Id { get; internal set; } = -1;

        /// <summary>Triad Duel (Round 16, 3v3+) pilot hero unit IDs per team (-1 when unassigned).</summary>
        public int TriadHead0Id { get; internal set; } = -1;
        public int TriadHands0Id { get; internal set; } = -1;
        public int TriadLegs0Id { get; internal set; } = -1;
        public int TriadHead1Id { get; internal set; } = -1;
        public int TriadHands1Id { get; internal set; } = -1;
        public int TriadLegs1Id { get; internal set; } = -1;

        /// <summary>Authoritative arena cursor streamed by each team's Hands pilot during Triad Duel.</summary>
        public Vector2 TriadCursor0 { get; internal set; }
        public Vector2 TriadCursor1 { get; internal set; }
        public int TriadHoverTarget0Id { get; internal set; } = -1;
        public int TriadHoverTarget1Id { get; internal set; } = -1;
        public bool HasTriadCursor0 { get; internal set; }
        public bool HasTriadCursor1 { get; internal set; }

        public const byte MinTriadCameraZoom = 15;
        public const byte MaxTriadCameraZoom = 200;
        public const byte DefaultTriadCameraZoom = 100;

        /// <summary>Authoritative arena camera streamed by each team's Head pilot during Triad Duel (Hands and Legs follow it).</summary>
        public Vector2 TriadCamera0 { get; internal set; }
        public Vector2 TriadCamera1 { get; internal set; }
        public byte TriadCameraZoom0 { get; internal set; } = DefaultTriadCameraZoom;
        public byte TriadCameraZoom1 { get; internal set; } = DefaultTriadCameraZoom;
        public bool TriadCameraLocked0 { get; internal set; }
        public bool TriadCameraLocked1 { get; internal set; }
        public bool HasTriadCamera0 { get; internal set; }
        public bool HasTriadCamera1 { get; internal set; }

        /// <summary>Simulated seconds elapsed since Round 16 Triad Fighting began (scales malfunction chance).</summary>
        public float TriadFightElapsed { get; internal set; }
        /// <summary>Active crew/module malfunctions per team during Triad Fighting (cleared only by Head's Repair Book on G).</summary>
        public TriadMalfunction TriadMalfunctions0 { get; internal set; }
        public TriadMalfunction TriadMalfunctions1 { get; internal set; }
        /// <summary>Deterministic permutation counter incremented each time a team's Head is concussed.</summary>
        public byte TriadHeadScrambleSeq0 { get; internal set; }
        public byte TriadHeadScrambleSeq1 { get; internal set; }
        internal float TriadMalfunctionCooldown0;
        internal float TriadMalfunctionCooldown1;
        internal uint TriadMalfunctionRngState = 0x7A1AD301u;

        /// <summary>True when Team 0 / Team 1 purchased the 10 000 g Motivating Horse buff (+15 all stats) for this duel.</summary>
        public bool HorseBuff0 { get; internal set; }
        public bool HorseBuff1 { get; internal set; }

        /// <summary>True when Team 0 / Team 1 purchased the 10 000 g Disrespect Horse debuff (-15 all stats on enemy duelist).</summary>
        public bool HorseDisrespect0 { get; internal set; }
        public bool HorseDisrespect1 { get; internal set; }

        /// <summary>True when Team 0 / Team 1 already bought their 1-per-team Squash Rain item this duel.</summary>
        public bool SquashRainBought0 { get; internal set; }
        public bool SquashRainBought1 { get; internal set; }

        /// <summary>True when Team 0 / Team 1 already bought their 1-per-team Squash Squad item this duel.</summary>
        public bool SquashSquadBought0 { get; internal set; }
        public bool SquashSquadBought1 { get; internal set; }

        /// <summary>True when Team 0 / Team 1 already bought their 1-per-team Big Bob item this duel.</summary>
        public bool BigBobBought0 { get; internal set; }
        public bool BigBobBought1 { get; internal set; }

        /// <summary>Bitmask of hero unit IDs (0..63) that already bought the 1-per-hero 10-tomato pack this duel.</summary>
        public ulong TomatoBoughtMask { get; internal set; }

        /// <summary>Active sky-falling Squash Rain remaining seconds per casting team during Fighting.</summary>
        public float SquashRainRemaining0 { get; internal set; }
        public float SquashRainRemaining1 { get; internal set; }
        internal float SquashRainSpawnTimer0;
        internal float SquashRainSpawnTimer1;
        internal int SquashRainOwnerUnitId0 = -1;
        internal int SquashRainOwnerUnitId1 = -1;
        internal uint SquashRainRngState = 0x51A54123u;

        /// <summary>True when Team 0 / Team 1 purchased the 5 000 g Trained Assassin debuff (-50 MS + vision on enemy duelist) this duel.</summary>
        public bool AssassinBought0 { get; internal set; }
        public bool AssassinBought1 { get; internal set; }

        internal bool IntroHorseEmitted;
        internal bool IntroAssassinAppearEmitted;
        internal bool IntroAssassinHitEmitted;

        /// <summary>Unit ID of the winning duelist from the last completed Duel (-1 on draw or none).</summary>
        public int LastWinnerDuelistId { get; internal set; } = -1;
        /// <summary>Monotonic counter incremented each time a Duel finishes (drives one-shot HUD announcements).</summary>
        public byte ResultSeq { get; internal set; }

        /// <summary>Normal-round <see cref="RoundState.HasCaptureZone"/> flag (-1 = unset, 0 = false, 1 = true) saved before Duel overrides it.</summary>
        internal sbyte SavedNormalHasCaptureZone = -1;
        /// <summary>Normal capture-zone activation delay saved before Duel overrides it to 10 s.</summary>
        internal float SavedNormalZoneActivationDuration = -1f;
        /// <summary>Normal capture-zone radius saved before Duel overrides it to 1400 u.</summary>
        internal float SavedNormalZoneRadius = -1f;

        readonly List<DuelBetEntry> bets = new List<DuelBetEntry>(12);
        public IReadOnlyList<DuelBetEntry> Bets => bets;

        public int CandidateOf(int team) => team == 0 ? Candidate0Id : team == 1 ? Candidate1Id : -1;
        public int DuelistOf(int team) => team == 0 ? Duelist0Id : team == 1 ? Duelist1Id : -1;

        public int TriadPilotOf(int team, TriadRole role)
        {
            if (team == 0)
                return role == TriadRole.Head ? TriadHead0Id : role == TriadRole.Hands ? TriadHands0Id : role == TriadRole.Legs ? TriadLegs0Id : -1;
            if (team == 1)
                return role == TriadRole.Head ? TriadHead1Id : role == TriadRole.Hands ? TriadHands1Id : role == TriadRole.Legs ? TriadLegs1Id : -1;
            return -1;
        }

        internal void SetTriadPilot(int team, TriadRole role, int unitId)
        {
            if (team == 0)
            {
                if (role == TriadRole.Head) TriadHead0Id = unitId;
                else if (role == TriadRole.Hands) TriadHands0Id = unitId;
                else if (role == TriadRole.Legs) TriadLegs0Id = unitId;
            }
            else if (team == 1)
            {
                if (role == TriadRole.Head) TriadHead1Id = unitId;
                else if (role == TriadRole.Hands) TriadHands1Id = unitId;
                else if (role == TriadRole.Legs) TriadLegs1Id = unitId;
            }
        }

        internal void ClearTriadRoleOf(int unitId)
        {
            if (unitId < 0) return;
            if (TriadHead0Id == unitId) TriadHead0Id = -1;
            if (TriadHands0Id == unitId) TriadHands0Id = -1;
            if (TriadLegs0Id == unitId) TriadLegs0Id = -1;
            if (TriadHead1Id == unitId) TriadHead1Id = -1;
            if (TriadHands1Id == unitId) TriadHands1Id = -1;
            if (TriadLegs1Id == unitId) TriadLegs1Id = -1;
        }

        public TriadRole GetTriadRole(int unitId)
        {
            if (!IsTriad || unitId < 0) return TriadRole.None;
            if (unitId == TriadHead0Id || unitId == TriadHead1Id) return TriadRole.Head;
            if (unitId == TriadHands0Id || unitId == TriadHands1Id) return TriadRole.Hands;
            if (unitId == TriadLegs0Id || unitId == TriadLegs1Id) return TriadRole.Legs;
            return TriadRole.None;
        }

        public TriadRole GetTriadRole(Unit unit) =>
            unit != null && unit.Kind == UnitKind.Hero ? GetTriadRole(unit.Id) : TriadRole.None;

        public bool IsTriadPilot(Unit unit) => GetTriadRole(unit) != TriadRole.None;

        public Vector2 TriadCursorOf(int team) => team == 0 ? TriadCursor0 : team == 1 ? TriadCursor1 : MapNavGrid.DuelArenaCenter;
        public int TriadHoverTargetOf(int team) => team == 0 ? TriadHoverTarget0Id : team == 1 ? TriadHoverTarget1Id : -1;
        public bool HasTriadCursorOf(int team) => team == 0 ? HasTriadCursor0 : team == 1 && HasTriadCursor1;

        public Vector2 TriadCameraOf(int team) => team == 0 ? TriadCamera0 : team == 1 ? TriadCamera1 : MapNavGrid.DuelArenaCenter;
        public byte TriadCameraZoomOf(int team) => team == 0 ? TriadCameraZoom0 : team == 1 ? TriadCameraZoom1 : DefaultTriadCameraZoom;
        public bool TriadCameraLockedOf(int team) => team == 0 ? TriadCameraLocked0 : team == 1 && TriadCameraLocked1;
        public bool HasTriadCameraOf(int team) => team == 0 ? HasTriadCamera0 : team == 1 && HasTriadCamera1;

        public TriadMalfunction TriadMalfunctionsOf(int team) =>
            team == 0 ? TriadMalfunctions0 : team == 1 ? TriadMalfunctions1 : TriadMalfunction.None;
        public bool HasTriadMalfunction(int team, TriadMalfunction flag) =>
            flag != TriadMalfunction.None && (TriadMalfunctionsOf(team) & flag) == flag;
        public byte TriadHeadScrambleSeqOf(int team) =>
            team == 0 ? TriadHeadScrambleSeq0 : team == 1 ? TriadHeadScrambleSeq1 : (byte)0;

        public static int CountMalfunctions(TriadMalfunction mask)
        {
            int c = 0;
            if ((mask & TriadMalfunction.HandsGunDamaged) != 0) c++;
            if ((mask & TriadMalfunction.LegsControlsBroken) != 0) c++;
            if ((mask & TriadMalfunction.HeadConcussed) != 0) c++;
            return c;
        }

        public static bool IsSingleMalfunction(TriadMalfunction m) =>
            m == TriadMalfunction.HandsGunDamaged
            || m == TriadMalfunction.LegsControlsBroken
            || m == TriadMalfunction.HeadConcussed;

        public static float ComputeTriadMalfunctionChance(float fightElapsed)
        {
            float t = fightElapsed > 0f ? fightElapsed : 0f;
            float chance = TriadMalfunctionBaseChance + (t / 60f) * TriadMalfunctionRampPerMinute;
            return chance > TriadMalfunctionMaxChance ? TriadMalfunctionMaxChance : chance;
        }

        /// <summary>
        /// Deterministic Sattolo derangement of the 7 non-G skill slots (0..6: Q/W/E/D/F/R/T) while Head is concussed.
        /// Slot 7 (G) is always left untouched so Head can reliably open the Repair Book.
        /// </summary>
        public static int TriadHeadSkillKeyForSlot(int team, byte scrambleSeq, int actualSlot)
        {
            if (scrambleSeq == 0 || (uint)actualSlot >= TriadScrambleSkillCount) return actualSlot;
            Span<int> map = stackalloc int[TriadScrambleSkillCount];
            BuildTriadHeadScrambleMap(team, scrambleSeq, map);
            return map[actualSlot];
        }

        /// <summary>Inverse of <see cref="TriadHeadSkillKeyForSlot"/>: actual ability slot activated by keybind <paramref name="keySlot"/>.</summary>
        public static int TriadHeadSkillSlotForKey(int team, byte scrambleSeq, int keySlot)
        {
            if (scrambleSeq == 0 || (uint)keySlot >= TriadScrambleSkillCount) return keySlot;
            Span<int> map = stackalloc int[TriadScrambleSkillCount];
            BuildTriadHeadScrambleMap(team, scrambleSeq, map);
            for (int i = 0; i < TriadScrambleSkillCount; i++)
                if (map[i] == keySlot) return i;
            return keySlot;
        }

        static void BuildTriadHeadScrambleMap(int team, byte scrambleSeq, Span<int> map)
        {
            for (int i = 0; i < TriadScrambleSkillCount; i++) map[i] = i;
            uint rng = unchecked((uint)(team + 1) * 0x9E3779B9u ^ (uint)scrambleSeq * 0x85EBCA6Bu ^ 0xC2B2AE35u);
            if (rng == 0u) rng = 0x7A1AD301u;
            for (int i = TriadScrambleSkillCount - 1; i > 0; i--)
            {
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                int j = (int)(rng % (uint)i);
                (map[i], map[j]) = (map[j], map[i]);
            }
        }

        internal uint NextTriadMalfunctionRandom()
        {
            uint x = TriadMalfunctionRngState != 0u ? TriadMalfunctionRngState : 0x7A1AD301u;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            TriadMalfunctionRngState = x;
            return x;
        }

        internal float NextTriadMalfunctionRandom01() => (NextTriadMalfunctionRandom() & 0x00FFFFFFu) / 16777216f;

        internal void ResetTriadFightMalfunctions(uint seed)
        {
            TriadFightElapsed = 0f;
            TriadMalfunctions0 = TriadMalfunction.None;
            TriadMalfunctions1 = TriadMalfunction.None;
            TriadHeadScrambleSeq0 = 0;
            TriadHeadScrambleSeq1 = 0;
            TriadMalfunctionCooldown0 = 0f;
            TriadMalfunctionCooldown1 = 0f;
            TriadMalfunctionRngState = seed != 0u ? seed : 0x7A1AD301u;
        }

        internal void SetTriadCursor(int team, Vector2 point, int hoverTargetId)
        {
            if (!Simulation.IsFinite(point)) return;
            if (team == 0)
            {
                TriadCursor0 = point;
                TriadHoverTarget0Id = hoverTargetId;
                HasTriadCursor0 = true;
            }
            else if (team == 1)
            {
                TriadCursor1 = point;
                TriadHoverTarget1Id = hoverTargetId;
                HasTriadCursor1 = true;
            }
        }

        internal bool SetTriadCamera(int team, Vector2 focus, int zoomPercent, bool lockedOnHero)
        {
            if ((team != 0 && team != 1) || !Simulation.IsFinite(focus)) return false;
            byte clampedZoom = (byte)(zoomPercent < MinTriadCameraZoom ? MinTriadCameraZoom
                : (zoomPercent > MaxTriadCameraZoom ? MaxTriadCameraZoom : zoomPercent));
            if (team == 0)
            {
                TriadCamera0 = focus;
                TriadCameraZoom0 = clampedZoom;
                TriadCameraLocked0 = lockedOnHero;
                HasTriadCamera0 = true;
            }
            else
            {
                TriadCamera1 = focus;
                TriadCameraZoom1 = clampedZoom;
                TriadCameraLocked1 = lockedOnHero;
                HasTriadCamera1 = true;
            }
            return true;
        }

        void ClearTriadState()
        {
            TriadHead0Id = -1;
            TriadHands0Id = -1;
            TriadLegs0Id = -1;
            TriadHead1Id = -1;
            TriadHands1Id = -1;
            TriadLegs1Id = -1;
            TriadCursor0 = default;
            TriadCursor1 = default;
            TriadHoverTarget0Id = -1;
            TriadHoverTarget1Id = -1;
            HasTriadCursor0 = false;
            HasTriadCursor1 = false;
            TriadCamera0 = default;
            TriadCamera1 = default;
            TriadCameraZoom0 = DefaultTriadCameraZoom;
            TriadCameraZoom1 = DefaultTriadCameraZoom;
            TriadCameraLocked0 = false;
            TriadCameraLocked1 = false;
            HasTriadCamera0 = false;
            HasTriadCamera1 = false;
            TriadFightElapsed = 0f;
            TriadMalfunctions0 = TriadMalfunction.None;
            TriadMalfunctions1 = TriadMalfunction.None;
            TriadHeadScrambleSeq0 = 0;
            TriadHeadScrambleSeq1 = 0;
            TriadMalfunctionCooldown0 = 0f;
            TriadMalfunctionCooldown1 = 0f;
        }
        public bool HasHorseBuff(int team) => team == 0 ? HorseBuff0 : team == 1 && HorseBuff1;
        public bool HasHorseDisrespect(int team) => team == 0 ? HorseDisrespect0 : team == 1 && HorseDisrespect1;
        public bool HasAssassin(int team) => team == 0 ? AssassinBought0 : team == 1 && AssassinBought1;
        public bool HasBoughtSquashRain(int team) => team == 0 ? SquashRainBought0 : team == 1 && SquashRainBought1;
        public bool HasBoughtSquashSquad(int team) => team == 0 ? SquashSquadBought0 : team == 1 && SquashSquadBought1;
        public bool HasBoughtBigBob(int team) => team == 0 ? BigBobBought0 : team == 1 && BigBobBought1;
        public bool HasBoughtTomato(int unitId) => (uint)unitId < 64u && (TomatoBoughtMask & (1UL << unitId)) != 0UL;
        internal void MarkTomatoBought(int unitId) { if ((uint)unitId < 64u) TomatoBoughtMask |= 1UL << unitId; }

        public bool TryGetBet(int unitId, out sbyte targetTeam, out int amount)
        {
            for (int i = 0; i < bets.Count; i++)
            {
                if (bets[i].UnitId == unitId)
                {
                    targetTeam = bets[i].TargetTeam;
                    amount = bets[i].Amount;
                    return true;
                }
            }
            targetTeam = -1;
            amount = 0;
            return false;
        }

        public int TotalBetOnTeam(int team)
        {
            int sum = 0;
            for (int i = 0; i < bets.Count; i++)
                if (bets[i].TargetTeam == team) sum += bets[i].Amount;
            return sum;
        }

        internal bool AddOrIncreaseBet(int unitId, sbyte targetTeam, int amount)
        {
            if (amount <= 0 || (targetTeam != 0 && targetTeam != 1)) return false;
            for (int i = 0; i < bets.Count; i++)
            {
                if (bets[i].UnitId == unitId)
                {
                    if (bets[i].TargetTeam != targetTeam) return false;
                    var entry = bets[i];
                    long next = (long)entry.Amount + amount;
                    entry.Amount = next > int.MaxValue ? int.MaxValue : (int)next;
                    bets[i] = entry;
                    return true;
                }
            }
            if (bets.Count >= 32) return false;
            bets.Add(new DuelBetEntry { UnitId = unitId, TargetTeam = targetTeam, Amount = amount });
            return true;
        }

        internal uint NextRainRandom()
        {
            uint x = SquashRainRngState != 0u ? SquashRainRngState : 0x51A54123u;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            SquashRainRngState = x;
            return x;
        }

        internal float NextRainRandom01() => (NextRainRandom() & 0x00FFFFFFu) / 16777216f;

        public bool IsDuelist(Unit unit) =>
            (IsIntro || IsFighting) && unit != null && unit.Kind == UnitKind.Hero
            && (unit.Id == Duelist0Id || unit.Id == Duelist1Id);

        public bool IsBenchedHero(Unit unit) =>
            (IsIntro || IsFighting) && Simulation.IsRoundHero(unit)
            && unit.Id != Duelist0Id && unit.Id != Duelist1Id
            && DuelIntrusionModifier.Of(unit) == null;

        public static Vector2 ArenaSpawnOf(int team) =>
            MapNavGrid.DuelArenaCenter + new Vector2(team == 1 ? ArenaSpawnOffset : -ArenaSpawnOffset, 0f);

        public static Vector2 LobbySpawnOriginOf(int team) =>
            MapNavGrid.DuelLobbyCenter(team) + new Vector2(team == 1 ? LobbySpawnOffsetX : -LobbySpawnOffsetX, -128f);

        public static bool IsInTeamLobby(int team, Vector2 pos)
        {
            if (team != 0 && team != 1) return false;
            var center = MapNavGrid.DuelLobbyCenter(team);
            return MathF.Abs(pos.X - center.X) <= LobbyShopHalfExtent
                && MathF.Abs(pos.Y - center.Y) <= LobbyShopHalfExtent;
        }

        public static bool IsOnTeamSeal(int team, Vector2 pos)
        {
            if (team != 0 && team != 1) return false;
            var seal = MapNavGrid.DuelLobbySealCenter(team);
            return Vector2.DistanceSquared(pos, seal) <= SealRadius * SealRadius;
        }

        public static bool IsNearTeamVoidMirror(int team, Vector2 pos, float radius = VoidMirrorInteractRadius)
        {
            if (team != 0 && team != 1 || radius <= 0f) return false;
            var stand = MapNavGrid.DuelLobbyVoidMirrorStandCenter(team);
            return Vector2.DistanceSquared(pos, stand) <= radius * radius;
        }

        internal bool HasSnapshotState =>
            Phase != DuelPhase.Inactive || Mode != DuelMode.Classic || SelectionRemaining != 0f || IntroRemaining != 0f
            || Candidate0Id != -1 || Candidate1Id != -1
            || Duelist0Id != -1 || Duelist1Id != -1
            || TriadHead0Id != -1 || TriadHands0Id != -1 || TriadLegs0Id != -1
            || TriadHead1Id != -1 || TriadHands1Id != -1 || TriadLegs1Id != -1
            || HasTriadCursor0 || HasTriadCursor1
            || HasTriadCamera0 || HasTriadCamera1
            || TriadFightElapsed > 0f || TriadMalfunctions0 != TriadMalfunction.None || TriadMalfunctions1 != TriadMalfunction.None
            || HorseBuff0 || HorseBuff1 || HorseDisrespect0 || HorseDisrespect1
            || SquashRainBought0 || SquashRainBought1 || SquashSquadBought0 || SquashSquadBought1
            || BigBobBought0 || BigBobBought1
            || TomatoBoughtMask != 0UL
            || SquashRainRemaining0 > 0f || SquashRainRemaining1 > 0f
            || AssassinBought0 || AssassinBought1
            || bets.Count > 0
            || LastWinnerDuelistId != -1 || ResultSeq != 0
            || SavedNormalHasCaptureZone >= 0 || SavedNormalZoneActivationDuration >= 0f || SavedNormalZoneRadius >= 0f;

        void ClearRoundOffersAndRain()
        {
            HorseBuff0 = false;
            HorseBuff1 = false;
            HorseDisrespect0 = false;
            HorseDisrespect1 = false;
            SquashRainBought0 = false;
            SquashRainBought1 = false;
            SquashSquadBought0 = false;
            SquashSquadBought1 = false;
            BigBobBought0 = false;
            BigBobBought1 = false;
            TomatoBoughtMask = 0UL;
            SquashRainRemaining0 = 0f;
            SquashRainRemaining1 = 0f;
            SquashRainSpawnTimer0 = 0f;
            SquashRainSpawnTimer1 = 0f;
            SquashRainOwnerUnitId0 = -1;
            SquashRainOwnerUnitId1 = -1;
            AssassinBought0 = false;
            AssassinBought1 = false;
            IntroHorseEmitted = false;
            IntroAssassinAppearEmitted = false;
            IntroAssassinHitEmitted = false;
            bets.Clear();
        }

        internal void BeginSelection(float duration, DuelMode mode = DuelMode.Classic)
        {
            Phase = DuelPhase.Selection;
            Mode = mode;
            SelectionRemaining = Math.Max(0f, duration);
            IntroRemaining = 0f;
            PendingVoidHoldWinner = -1;
            PendingVoidHoldReason = RoundEndReason.None;
            VoidHoldRemaining = 0f;
            Candidate0Id = -1;
            Candidate1Id = -1;
            Duelist0Id = -1;
            Duelist1Id = -1;
            ClearTriadState();
            ClearRoundOffersAndRain();
        }

        internal void BeginIntro(int duelist0Id, int duelist1Id, float duration)
        {
            Phase = DuelPhase.Intro;
            SelectionRemaining = 0f;
            IntroRemaining = Math.Max(0f, duration);
            Candidate0Id = -1;
            Candidate1Id = -1;
            Duelist0Id = duelist0Id;
            Duelist1Id = duelist1Id;
            IntroHorseEmitted = false;
            IntroAssassinAppearEmitted = false;
            IntroAssassinHitEmitted = false;
        }

        internal void BeginFight(int duelist0Id, int duelist1Id)
        {
            Phase = DuelPhase.Fighting;
            SelectionRemaining = 0f;
            IntroRemaining = 0f;
            PendingVoidHoldWinner = -1;
            PendingVoidHoldReason = RoundEndReason.None;
            VoidHoldRemaining = 0f;
            Candidate0Id = -1;
            Candidate1Id = -1;
            Duelist0Id = duelist0Id;
            Duelist1Id = duelist1Id;
        }

        internal void BeginVoidEscapeHold(int winnerTeam, RoundEndReason reason, float holdDuration)
        {
            Phase = DuelPhase.VoidEscapeHold;
            SelectionRemaining = 0f;
            IntroRemaining = 0f;
            PendingVoidHoldWinner = winnerTeam == 0 || winnerTeam == 1 ? (sbyte)winnerTeam : (sbyte)-1;
            PendingVoidHoldReason = reason;
            VoidHoldRemaining = MathF.Max(0f, holdDuration);
            SquashRainRemaining0 = 0f;
            SquashRainRemaining1 = 0f;
        }

        internal void EndActive(int winnerDuelistId, bool recordResult)
        {
            Phase = DuelPhase.Inactive;
            Mode = DuelMode.Classic;
            SelectionRemaining = 0f;
            IntroRemaining = 0f;
            PendingVoidHoldWinner = -1;
            PendingVoidHoldReason = RoundEndReason.None;
            VoidHoldRemaining = 0f;
            Candidate0Id = -1;
            Candidate1Id = -1;
            Duelist0Id = -1;
            Duelist1Id = -1;
            ClearTriadState();
            ClearRoundOffersAndRain();
            if (recordResult)
            {
                LastWinnerDuelistId = winnerDuelistId;
                unchecked { ResultSeq++; }
            }
        }

        internal void Reset()
        {
            EndActive(-1, recordResult: false);
            LastWinnerDuelistId = -1;
            ResultSeq = 0;
            SavedNormalHasCaptureZone = -1;
            SavedNormalZoneActivationDuration = -1f;
            SavedNormalZoneRadius = -1f;
        }

        internal void Write(BinaryWriter w)
        {
            byte phaseAndMode = (byte)Phase;
            if (Mode == DuelMode.Triad) phaseAndMode |= 0x80;
            w.Write(phaseAndMode);
            w.Write(SelectionRemaining);
            w.Write(IntroRemaining);
            w.Write((short)Candidate0Id);
            w.Write((short)Candidate1Id);
            w.Write((short)Duelist0Id);
            w.Write((short)Duelist1Id);
            ushort offerFlags = 0;
            if (HorseBuff0) offerFlags |= 1 << 0;
            if (HorseBuff1) offerFlags |= 1 << 1;
            if (IntroHorseEmitted) offerFlags |= 1 << 2;
            if (IntroAssassinAppearEmitted) offerFlags |= 1 << 3;
            if (IntroAssassinHitEmitted) offerFlags |= 1 << 4;
            if (HorseDisrespect0) offerFlags |= 1 << 5;
            if (HorseDisrespect1) offerFlags |= 1 << 6;
            if (SquashRainBought0) offerFlags |= 1 << 7;
            if (SquashRainBought1) offerFlags |= 1 << 8;
            if (SquashSquadBought0) offerFlags |= 1 << 9;
            if (SquashSquadBought1) offerFlags |= 1 << 10;
            if (AssassinBought0) offerFlags |= 1 << 11;
            if (AssassinBought1) offerFlags |= 1 << 12;
            if (BigBobBought0) offerFlags |= 1 << 13;
            if (BigBobBought1) offerFlags |= 1 << 14;
            w.Write(offerFlags);
            w.Write(TomatoBoughtMask);
            w.Write(SquashRainRemaining0);
            w.Write(SquashRainRemaining1);
            w.Write(SquashRainSpawnTimer0);
            w.Write(SquashRainSpawnTimer1);
            w.Write((short)SquashRainOwnerUnitId0);
            w.Write((short)SquashRainOwnerUnitId1);
            w.Write(SquashRainRngState);
            w.Write((byte)bets.Count);
            for (int i = 0; i < bets.Count; i++)
            {
                w.Write((short)bets[i].UnitId);
                w.Write(bets[i].TargetTeam);
                w.Write(bets[i].Amount);
            }
            w.Write((short)LastWinnerDuelistId);
            w.Write(ResultSeq);
            w.Write(SavedNormalHasCaptureZone);
            w.Write(SavedNormalZoneActivationDuration);
            w.Write(SavedNormalZoneRadius);
            if (Phase == DuelPhase.VoidEscapeHold)
            {
                w.Write(PendingVoidHoldWinner);
                w.Write((byte)PendingVoidHoldReason);
                w.Write(VoidHoldRemaining);
            }
            if (Mode == DuelMode.Triad)
            {
                w.Write((short)TriadHead0Id);
                w.Write((short)TriadHands0Id);
                w.Write((short)TriadLegs0Id);
                w.Write((short)TriadHead1Id);
                w.Write((short)TriadHands1Id);
                w.Write((short)TriadLegs1Id);
                byte cursorFlags = 0;
                if (HasTriadCursor0) cursorFlags |= 1 << 0;
                if (HasTriadCursor1) cursorFlags |= 1 << 1;
                if (HasTriadCamera0) cursorFlags |= 1 << 2;
                if (HasTriadCamera1) cursorFlags |= 1 << 3;
                if (HasTriadCamera0 && TriadCameraLocked0) cursorFlags |= 1 << 4;
                if (HasTriadCamera1 && TriadCameraLocked1) cursorFlags |= 1 << 5;
                w.Write(cursorFlags);
                if (HasTriadCursor0)
                {
                    w.Write(TriadCursor0.X);
                    w.Write(TriadCursor0.Y);
                    w.Write((short)TriadHoverTarget0Id);
                }
                if (HasTriadCursor1)
                {
                    w.Write(TriadCursor1.X);
                    w.Write(TriadCursor1.Y);
                    w.Write((short)TriadHoverTarget1Id);
                }
                if (HasTriadCamera0)
                {
                    w.Write(TriadCamera0.X);
                    w.Write(TriadCamera0.Y);
                    w.Write(TriadCameraZoom0);
                }
                if (HasTriadCamera1)
                {
                    w.Write(TriadCamera1.X);
                    w.Write(TriadCamera1.Y);
                    w.Write(TriadCameraZoom1);
                }
                w.Write(TriadFightElapsed);
                w.Write((byte)TriadMalfunctions0);
                w.Write((byte)TriadMalfunctions1);
                w.Write(TriadHeadScrambleSeq0);
                w.Write(TriadHeadScrambleSeq1);
                w.Write(TriadMalfunctionCooldown0);
                w.Write(TriadMalfunctionCooldown1);
                w.Write(TriadMalfunctionRngState);
            }
        }

        internal void Read(BinaryReader r)
        {
            byte rawPhase = r.ReadByte();
            bool isTriadMode = (rawPhase & 0x80) != 0;
            byte phaseByte = (byte)(rawPhase & 0x7F);
            float selRem = r.ReadSingle();
            float introRem = r.ReadSingle();
            int cand0 = r.ReadInt16();
            int cand1 = r.ReadInt16();
            int duel0 = r.ReadInt16();
            int duel1 = r.ReadInt16();
            ushort offerFlags = r.ReadUInt16();
            ulong tomatoMask = r.ReadUInt64();
            float rainRem0 = r.ReadSingle();
            float rainRem1 = r.ReadSingle();
            float rainT0 = r.ReadSingle();
            float rainT1 = r.ReadSingle();
            int rainOwn0 = r.ReadInt16();
            int rainOwn1 = r.ReadInt16();
            uint rainRng = r.ReadUInt32();
            byte betCount = r.ReadByte();

            if (phaseByte > (byte)DuelPhase.VoidEscapeHold
                || !(selRem >= 0f && selRem <= 300f) || float.IsNaN(selRem)
                || !(introRem >= 0f && introRem <= 30f) || float.IsNaN(introRem)
                || cand0 < -1 || cand1 < -1 || duel0 < -1 || duel1 < -1
                || (offerFlags & ~0x7FFF) != 0
                || !(rainRem0 >= 0f && rainRem0 <= 60f) || float.IsNaN(rainRem0)
                || !(rainRem1 >= 0f && rainRem1 <= 60f) || float.IsNaN(rainRem1)
                || !(rainT0 >= 0f && rainT0 <= 10f) || float.IsNaN(rainT0)
                || !(rainT1 >= 0f && rainT1 <= 10f) || float.IsNaN(rainT1)
                || rainOwn0 < -1 || rainOwn1 < -1
                || betCount > 32)
                throw new InvalidDataException("Bad duel state.");

            bets.Clear();
            for (int i = 0; i < betCount; i++)
            {
                int uid = r.ReadInt16();
                sbyte team = r.ReadSByte();
                int amt = r.ReadInt32();
                if (uid < 0 || (team != 0 && team != 1) || amt <= 0)
                    throw new InvalidDataException("Bad duel bet entry.");
                bets.Add(new DuelBetEntry { UnitId = uid, TargetTeam = team, Amount = amt });
            }

            int lastWin = r.ReadInt16();
            byte resSeq = r.ReadByte();
            sbyte savedHasCap = r.ReadSByte();
            float savedAct = r.ReadSingle();
            float savedRad = r.ReadSingle();
            if (lastWin < -1
                || savedHasCap < -1 || savedHasCap > 1
                || float.IsNaN(savedAct) || (savedAct >= 0f && savedAct > RoundState.RoundDuration + 1f)
                || float.IsNaN(savedRad) || (savedRad >= 0f && savedRad > 20000f))
                throw new InvalidDataException("Bad duel state tail.");

            sbyte pendWin = -1;
            var pendReason = RoundEndReason.None;
            float voidHoldRem = 0f;
            if (phaseByte == (byte)DuelPhase.VoidEscapeHold)
            {
                pendWin = r.ReadSByte();
                byte pendReasonByte = r.ReadByte();
                voidHoldRem = r.ReadSingle();
                if (pendWin < -1 || pendWin > 1
                    || pendReasonByte > (byte)RoundEndReason.PepsimanDraw
                    || !float.IsFinite(voidHoldRem) || voidHoldRem < 0f || voidHoldRem > 120f)
                    throw new InvalidDataException("Bad duel void-escape hold state.");
                pendReason = (RoundEndReason)pendReasonByte;
            }

            int th0 = -1, tha0 = -1, tl0 = -1, th1 = -1, tha1 = -1, tl1 = -1;
            bool hc0 = false, hc1 = false;
            Vector2 c0 = default, c1 = default;
            int ht0 = -1, ht1 = -1;
            bool hcam0 = false, hcam1 = false, lockCam0 = false, lockCam1 = false;
            Vector2 cam0 = default, cam1 = default;
            byte zoomCam0 = DefaultTriadCameraZoom, zoomCam1 = DefaultTriadCameraZoom;
            float triadElapsed = 0f;
            var malf0 = TriadMalfunction.None;
            var malf1 = TriadMalfunction.None;
            byte scramble0 = 0, scramble1 = 0;
            float malfCd0 = 0f, malfCd1 = 0f;
            uint malfRng = 0x7A1AD301u;
            if (isTriadMode)
            {
                th0 = r.ReadInt16();
                tha0 = r.ReadInt16();
                tl0 = r.ReadInt16();
                th1 = r.ReadInt16();
                tha1 = r.ReadInt16();
                tl1 = r.ReadInt16();
                byte cFlags = r.ReadByte();
                if (th0 < -1 || tha0 < -1 || tl0 < -1 || th1 < -1 || tha1 < -1 || tl1 < -1 || (cFlags & ~0x3F) != 0)
                    throw new InvalidDataException("Bad triad duel state.");
                hc0 = (cFlags & (1 << 0)) != 0;
                hc1 = (cFlags & (1 << 1)) != 0;
                hcam0 = (cFlags & (1 << 2)) != 0;
                hcam1 = (cFlags & (1 << 3)) != 0;
                lockCam0 = hcam0 && (cFlags & (1 << 4)) != 0;
                lockCam1 = hcam1 && (cFlags & (1 << 5)) != 0;
                if (hc0)
                {
                    c0 = new Vector2(r.ReadSingle(), r.ReadSingle());
                    ht0 = r.ReadInt16();
                    if (!Simulation.IsFinite(c0) || ht0 < -1) throw new InvalidDataException("Bad triad cursor 0.");
                }
                if (hc1)
                {
                    c1 = new Vector2(r.ReadSingle(), r.ReadSingle());
                    ht1 = r.ReadInt16();
                    if (!Simulation.IsFinite(c1) || ht1 < -1) throw new InvalidDataException("Bad triad cursor 1.");
                }
                if (hcam0)
                {
                    cam0 = new Vector2(r.ReadSingle(), r.ReadSingle());
                    zoomCam0 = r.ReadByte();
                    if (!Simulation.IsFinite(cam0) || zoomCam0 < MinTriadCameraZoom || zoomCam0 > MaxTriadCameraZoom)
                        throw new InvalidDataException("Bad triad camera 0.");
                }
                if (hcam1)
                {
                    cam1 = new Vector2(r.ReadSingle(), r.ReadSingle());
                    zoomCam1 = r.ReadByte();
                    if (!Simulation.IsFinite(cam1) || zoomCam1 < MinTriadCameraZoom || zoomCam1 > MaxTriadCameraZoom)
                        throw new InvalidDataException("Bad triad camera 1.");
                }
                triadElapsed = r.ReadSingle();
                byte rawMalf0 = r.ReadByte();
                byte rawMalf1 = r.ReadByte();
                scramble0 = r.ReadByte();
                scramble1 = r.ReadByte();
                malfCd0 = r.ReadSingle();
                malfCd1 = r.ReadSingle();
                malfRng = r.ReadUInt32();
                if (!float.IsFinite(triadElapsed) || triadElapsed < 0f || triadElapsed > 3600f
                    || (rawMalf0 & ~(byte)TriadMalfunction.All) != 0
                    || (rawMalf1 & ~(byte)TriadMalfunction.All) != 0
                    || !float.IsFinite(malfCd0) || malfCd0 < 0f || malfCd0 > 60f
                    || !float.IsFinite(malfCd1) || malfCd1 < 0f || malfCd1 > 60f)
                    throw new InvalidDataException("Bad triad malfunction state.");
                malf0 = (TriadMalfunction)rawMalf0;
                malf1 = (TriadMalfunction)rawMalf1;
            }

            Phase = (DuelPhase)phaseByte;
            Mode = isTriadMode ? DuelMode.Triad : DuelMode.Classic;
            SelectionRemaining = selRem;
            IntroRemaining = introRem;
            PendingVoidHoldWinner = pendWin;
            PendingVoidHoldReason = pendReason;
            VoidHoldRemaining = voidHoldRem;
            Candidate0Id = cand0;
            Candidate1Id = cand1;
            Duelist0Id = duel0;
            Duelist1Id = duel1;
            TriadHead0Id = th0;
            TriadHands0Id = tha0;
            TriadLegs0Id = tl0;
            TriadHead1Id = th1;
            TriadHands1Id = tha1;
            TriadLegs1Id = tl1;
            HasTriadCursor0 = hc0;
            HasTriadCursor1 = hc1;
            TriadCursor0 = c0;
            TriadCursor1 = c1;
            TriadHoverTarget0Id = ht0;
            TriadHoverTarget1Id = ht1;
            HasTriadCamera0 = hcam0;
            HasTriadCamera1 = hcam1;
            TriadCamera0 = cam0;
            TriadCamera1 = cam1;
            TriadCameraZoom0 = zoomCam0;
            TriadCameraZoom1 = zoomCam1;
            TriadCameraLocked0 = lockCam0;
            TriadCameraLocked1 = lockCam1;
            TriadFightElapsed = triadElapsed;
            TriadMalfunctions0 = malf0;
            TriadMalfunctions1 = malf1;
            TriadHeadScrambleSeq0 = scramble0;
            TriadHeadScrambleSeq1 = scramble1;
            TriadMalfunctionCooldown0 = malfCd0;
            TriadMalfunctionCooldown1 = malfCd1;
            TriadMalfunctionRngState = malfRng;
            HorseBuff0 = (offerFlags & (1 << 0)) != 0;
            HorseBuff1 = (offerFlags & (1 << 1)) != 0;
            IntroHorseEmitted = (offerFlags & (1 << 2)) != 0;
            IntroAssassinAppearEmitted = (offerFlags & (1 << 3)) != 0;
            IntroAssassinHitEmitted = (offerFlags & (1 << 4)) != 0;
            HorseDisrespect0 = (offerFlags & (1 << 5)) != 0;
            HorseDisrespect1 = (offerFlags & (1 << 6)) != 0;
            SquashRainBought0 = (offerFlags & (1 << 7)) != 0;
            SquashRainBought1 = (offerFlags & (1 << 8)) != 0;
            SquashSquadBought0 = (offerFlags & (1 << 9)) != 0;
            SquashSquadBought1 = (offerFlags & (1 << 10)) != 0;
            AssassinBought0 = (offerFlags & (1 << 11)) != 0;
            AssassinBought1 = (offerFlags & (1 << 12)) != 0;
            BigBobBought0 = (offerFlags & (1 << 13)) != 0;
            BigBobBought1 = (offerFlags & (1 << 14)) != 0;
            TomatoBoughtMask = tomatoMask;
            SquashRainRemaining0 = rainRem0;
            SquashRainRemaining1 = rainRem1;
            SquashRainSpawnTimer0 = rainT0;
            SquashRainSpawnTimer1 = rainT1;
            SquashRainOwnerUnitId0 = rainOwn0;
            SquashRainOwnerUnitId1 = rainOwn1;
            SquashRainRngState = rainRng;
            LastWinnerDuelistId = lastWin;
            ResultSeq = resSeq;
            SavedNormalHasCaptureZone = savedHasCap;
            SavedNormalZoneActivationDuration = savedAct;
            SavedNormalZoneRadius = savedRad;
        }
    }
}
