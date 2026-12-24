using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TohnoVoidTrialPhase : byte
    {
        Inactive = 0,
        Searching = 1,
        Escaped = 2,
        Failed = 3,
    }

    /// <summary>
    /// Authoritative state machine for Tohno Shiki's Round 8 Void Trial (Schizophrenic Route):
    /// transports Tohno into the abandoned 2-story Tohno Mansion (<see cref="MapNavGrid.ZoneMansion"/>, with
    /// <see cref="MapNavGrid.ZoneVoid"/> fallback when no mansion nav grid is loaded).
    /// With glasses ON Tohno has only tight <see cref="VoidGlassesOnVisionRadius"/> (500 u) dim vision;
    /// activating Mystic Eyes (<see cref="TohnoShikiCombo"/>) unveils the ruined estate, glowing footprints,
    /// false illusion doors, up to <see cref="MaxMemoryShards"/> (10) Memory Shards (+1.75% Round 10 Mansion Event chance each),
    /// the Mansion Key required to unlock the Exit, and strictly separated solitary running Nanaya phantoms (+3 Nanaya stacks each).
    /// Replicated authoritatively through <see cref="TohnoShikiD"/> snapshots.
    /// </summary>
    public sealed class TohnoVoidTrial
    {
        public const int MaxWaypoints = 36;
        public const int DefaultWaypointCount = 7;
        public const float DefaultDuration = 60.0f;
        public const float MaxRound8Duration = 120.0f;
        public const float DuelEndedEscapeDuration = 30.0f;
        public const float FinishFadeDuration = 0.90f;
        public const float DefaultExitRadius = 175f;
        public const float VoidGlassesOnVisionRadius = 500f;
        public const float StartRingRadius = 1080f;
        public const float ExitRingRadius = 1120f;
        public const float WaypointReachRadius = 210f;

        public const int MaxPhantoms = TohnoVoidPhantoms.MaxPhantoms;
        public const int MaxConcurrentActivePhantoms = TohnoVoidPhantoms.MaxConcurrentActive;
        public const int PhantomNanayaStackGain = TohnoVoidPhantoms.NanayaStackGain;
        public const float PhantomHitRadius = TohnoVoidPhantoms.HitRadius;
        public const float PhantomFloorTolerance = TohnoVoidPhantoms.FloorTolerance;
        public const float PhantomMinStartClearance = TohnoVoidPhantoms.MinStartClearance;
        /// <summary>Strict minimum 2D separation between any two phantom runs on the same floor so clones never run together.</summary>
        public const float PhantomMinSeparation = TohnoVoidPhantoms.MinSeparation;
        public const float PhantomSeenRadius = TohnoVoidPhantoms.SeenRadius;
        public const float PhantomOutOfSightRadius = TohnoVoidPhantoms.OutOfSightRadius;
        public const float PhantomRespawnMinDelay = TohnoVoidPhantoms.RespawnMinDelay;
        public const float PhantomRespawnMaxDelay = TohnoVoidPhantoms.RespawnMaxDelay;

        public const int MaxFakeDoors = 6;
        public const float FakeDoorBumpRadius = 145f;

        public const int MaxMemoryShards = 10;
        public const float ShardPickupRadius = 125f;
        public const float KeyPickupRadius = 135f;

        public const int MaxGuideEchoes = TohnoVoidGuideEchoes.MaxEchoes;
        public const int MaxGuidePathPoints = TohnoVoidGuideEchoes.MaxPathPoints;
        public const float GuideEchoSpeed = TohnoVoidGuideEchoes.EchoSpeed;
        public const float GuideEchoLifetime = TohnoVoidGuideEchoes.EchoLifetime;
        public const float GuideEchoBeckonPause = TohnoVoidGuideEchoes.BeckonPause;
        public const float GuideEchoSpawnIntervalMin = TohnoVoidGuideEchoes.SpawnIntervalMin;
        public const float GuideEchoSpawnIntervalMax = TohnoVoidGuideEchoes.SpawnIntervalMax;
        public const float GuideEchoDissolveRadius = TohnoVoidGuideEchoes.DissolveRadius;

        public const float StrashilkaFirstMinDelay = TohnoVoidStalker.FirstMinDelay;
        public const float StrashilkaFirstMaxDelay = TohnoVoidStalker.FirstMaxDelay;
        public const float StrashilkaCooldownMin = TohnoVoidStalker.CooldownMin;
        public const float StrashilkaCooldownMax = TohnoVoidStalker.CooldownMax;
        public const float StrashilkaStalkDuration = TohnoVoidStalker.StalkDuration;
        public const float StrashilkaGraceSeconds = TohnoVoidStalker.GraceSeconds;
        public const float StrashilkaCreepSpeed = TohnoVoidStalker.CreepSpeed;
        public const float StrashilkaCreepMaxRadius = TohnoVoidStalker.CreepMaxRadius;
        public const float StrashilkaJumpscareDuration = TohnoVoidStalker.JumpscareDuration;
        public const float StrashilkaProximityTriggerRadius = TohnoVoidStalker.ProximityTriggerRadius;
        public const float StrashilkaEscapeRadius = TohnoVoidStalker.EscapeRadius;
        public const float StrashilkaStareTriggerSeconds = TohnoVoidStalker.StareTriggerSeconds;
        public const int StrashilkaNanayaStackPenalty = TohnoVoidStalker.NanayaStackPenalty;
        public const int StrashilkaMaxEncounters = TohnoVoidStalker.MaxEncounters;
        public const float NextbotJumpscareDuration = TohnoVoidNextbot.JumpscareDuration;

        // Survival-horror stance, decoy shards, Aoko's Sanctuary, barricades, non-Euclidean doors, slam traps & exit unlock.
        public const float CrouchSpeedDelta = -125f;
        public const float SprintSpeedDelta = 125f;
        public const float SprintMaxStamina = 4.2f;
        public const float SprintRegenDelay = 1.15f;
        public const float SprintRegenPerSec = 1.17f;
        public const float SprintExhaustedThreshold = 0.25f;
        public const float SprintExtraEyesDecay = 4.0f;
        public const float PhantomCrouchHitRadius = TohnoVoidPhantoms.CrouchHitRadius;

        public const int MaxDecoyShards = 2;
        public const float DecoyShardPickupRadius = 115f;
        public const int DecoyShardNanayaStackGain = 3;

        public const float SanctuaryPickupRadius = 130f;
        public const float SanctuaryVisionRestore = 120f;

        public const float BarricadeBlockHalfWidth = 105f;
        public const float BarricadeBlockHalfDepth = 88f;
        public const float BarricadeBumpCooldown = 1.15f;

        public const int MaxSequenceDoors = 20;
        public const float WarpedDoorTriggerHalfWidth = 96f;
        public const float WarpedDoorTriggerHalfDepth = 44f;
        public const float WarpedDoorGlobalCooldown = 0.35f;
        public const float WarpedDoorExitImmunity = 1.25f;
        public const float WarpedDoorExitClearRadius = 260f;

        public const float DoorSlamTrapDuration = 2.4f;
        public const int DoorSlamTrapMaxCount = 3;
        public const float DoorSlamTrapChance = 0.42f;
        public const float DoorSlamTrapCooldown = 14.0f;

        public const float ExitUnlockDuration = 1.4f;
        public const float ExitUnlockDecayRate = 1.8f;

        struct VoidDecoyShard
        {
            public Vector2 Position;
            public float ElevationY;
            public bool Triggered;
        }

        struct VoidFakeDoor
        {
            public Vector2 Position;
            public float ElevationY;
            public float FacingYawDeg;
            public bool Triggered;
        }

        struct VoidShard
        {
            public Vector2 Position;
            public float ElevationY;
            public bool Collected;
        }

        public const int MansionInteriorRoomCount = TohnoVoidMansionData.InteriorRoomCount;

        /// <summary>Picks a random walkable interior room anchor inside the dark Tohno Mansion for hallucination flashbacks.</summary>
        internal static Vector2 PickRandomMansionInteriorSpot(float roll01, out float floorY)
        {
            int idx = Math.Clamp((int)(Math.Clamp(roll01, 0f, 0.9999f) * MansionInteriorRoomCount), 0, MansionInteriorRoomCount - 1);
            var room = TohnoVoidMansionData.RoomAnchors[idx];
            floorY = room.ElevationY;
            return MapNavGrid.MansionCenter + new Vector2(room.LocalX, room.LocalY);
        }

        readonly Vector2[] waypoints = new Vector2[MaxWaypoints];
        readonly TohnoVoidPhantoms phantomSystem = new TohnoVoidPhantoms();
        readonly TohnoVoidGuideEchoes guideEchoes = new TohnoVoidGuideEchoes();
        readonly TohnoVoidStalker stalker = new TohnoVoidStalker();
        readonly TohnoVoidSquashStalker squashStalker = new TohnoVoidSquashStalker();
        readonly TohnoVoidNextbot nextbot = new TohnoVoidNextbot();
        readonly VoidFakeDoor[] fakeDoors = new VoidFakeDoor[MaxFakeDoors];
        readonly VoidShard[] shards = new VoidShard[MaxMemoryShards];
        readonly VoidDecoyShard[] decoyShards = new VoidDecoyShard[MaxDecoyShards];
        readonly TohnoVoidMansionData.SequenceDoorRecord[] sequenceDoors = new TohnoVoidMansionData.SequenceDoorRecord[MaxSequenceDoors];
        readonly List<Vector2> pathScratch = new List<Vector2>(32);
        readonly List<Vector2> chainScratch = new List<Vector2>(64);
        bool crouchRequested;
        bool sprintRequested;
        bool sprintExhausted;
        float sprintRegenDelay;
        float lockedDoorBumpCooldown;
        float warpCooldown;
        sbyte lastWarpExitDoor = -1;
        float lastWarpExitImmunity;
        float doorSlamCooldown;
        byte doorSlamTrapCount;
        bool exitUnlockCuePlayed;

        public int LobbyDecoyUnitId { get; internal set; } = -1;

        public VoidStrashilkaPhase StrashilkaPhase { get => stalker.Phase; internal set => stalker.Phase = value; }
        public Vector2 StrashilkaPosition { get => stalker.Position; internal set => stalker.Position = value; }
        public Vector2 StrashilkaFacing { get => stalker.Facing; internal set => stalker.Facing = value; }
        public float StrashilkaFloorY { get => stalker.FloorY; internal set => stalker.FloorY = value; }
        public float StrashilkaElapsed { get => stalker.Elapsed; internal set => stalker.Elapsed = value; }
        public float StrashilkaStareTimer { get => stalker.StareTimer; internal set => stalker.StareTimer = value; }
        public bool SquashActive => squashStalker.Active;
        public VoidSquashStage SquashStage => squashStalker.Stage;
        public Vector2 SquashPosition { get => squashStalker.Position; internal set => squashStalker.Position = value; }
        public float SquashElevationY => squashStalker.ElevationY;
        public bool NextbotActive => nextbot.Active;
        public VoidNextbotStage NextbotStage => nextbot.Stage;
        public Vector2 NextbotPosition { get => nextbot.Position; internal set => nextbot.Position = value; }
        public float NextbotElevationY => nextbot.ElevationY;

        public bool IsCrouching { get; internal set; }
        public bool IsSprinting { get; internal set; }
        public float SprintStamina { get; internal set; } = SprintMaxStamina;
        public float SprintStamina01 => Math.Clamp(SprintStamina / SprintMaxStamina, 0f, 1f);
        public float MoveSpeedDelta => IsCrouching ? CrouchSpeedDelta : (IsSprinting ? SprintSpeedDelta : 0f);
        public int DecoyShardCount { get; internal set; }
        public bool SanctuaryActive { get; internal set; }
        public Vector2 SanctuaryPosition { get; internal set; }
        public float SanctuaryElevationY { get; internal set; }
        public int SequenceDoorCount { get; internal set; }
        public sbyte LastTraversedSequenceStep { get; internal set; } = -1;
        public sbyte SlammedTrapDoorIndex { get; internal set; } = -1;
        public float SlammedTrapRemaining { get; internal set; }
        public ushort WarpSeq { get; internal set; }
        public Vector2 WarpExitFacing { get; internal set; } = Vector2.UnitX;
        public float ExitUnlockProgress { get; internal set; }
        public float ExitUnlockProgress01 => Math.Clamp(ExitUnlockProgress / ExitUnlockDuration, 0f, 1f);

        public void SetMovementIntent(bool crouch, bool sprint)
        {
            crouchRequested = crouch;
            sprintRequested = !crouch && sprint;
        }

        public TohnoVoidTrialPhase Phase { get; internal set; }
        public float Elapsed { get; internal set; }
        public float Duration { get; internal set; } = DefaultDuration;
        public bool EscapeCountdownActive { get; internal set; }
        public float EscapeRemaining { get; internal set; }
        public float EscapeDuration { get; internal set; }
        public Vector2 ReturnPosition { get; internal set; }
        public float ExitRadius { get; internal set; } = DefaultExitRadius;
        public int WaypointCount { get; internal set; }
        public int FurthestWaypointIndex { get; internal set; }
        public int KeyWaypointIndex { get; internal set; } = -1;
        public int PhantomCount => phantomSystem.Count;
        public int PhantomsHitCount => phantomSystem.HitCount;
        public int FakeDoorCount { get; internal set; }
        public int ShardCount { get; internal set; }
        public int ShardsCollectedThisTrial { get; internal set; }
        public Vector2 KeyPosition { get; internal set; }
        public float KeyElevationY { get; internal set; }
        public bool KeyCollected { get; internal set; }
        public float ExitLockedNoticeRemaining { get; internal set; }

        public bool IsActive => Phase != TohnoVoidTrialPhase.Inactive;
        public bool IsSearching => Phase == TohnoVoidTrialPhase.Searching;
        public bool HasSnapshotState => IsActive;
        public bool UsesMansion => WaypointCount > 0 && MapNavGrid.IsInsideMansionBounds(waypoints[0].X, waypoints[0].Y, 64f);
        public Vector2 StartPosition => WaypointCount > 0 ? waypoints[0] : MapNavGrid.VoidArenaCenter;
        public Vector2 ExitPosition => WaypointCount > 0 ? waypoints[WaypointCount - 1] : MapNavGrid.VoidArenaCenter;
        public float TimeRemaining => Phase == TohnoVoidTrialPhase.Searching
            ? (EscapeCountdownActive ? MathF.Max(0f, EscapeRemaining) : MathF.Max(0f, Duration - Elapsed))
            : 0f;

        internal void BeginDuelEndedEscapeCountdown(float seconds = DuelEndedEscapeDuration)
        {
            if (Phase != TohnoVoidTrialPhase.Searching || EscapeCountdownActive) return;
            float dur = MathF.Max(1f, seconds);
            EscapeCountdownActive = true;
            EscapeDuration = dur;
            EscapeRemaining = dur;
        }

        public Vector2 GetWaypoint(int index) =>
            index >= 0 && index < WaypointCount ? waypoints[index] : MapNavGrid.VoidArenaCenter;

        public int CopyWaypoints(Span<Vector2> buffer)
        {
            if (!IsActive || WaypointCount <= 0 || buffer.Length <= 0) return 0;
            int n = Math.Min(WaypointCount, buffer.Length);
            for (int i = 0; i < n; i++)
                buffer[i] = waypoints[i];
            return n;
        }

        public int CopyPhantoms(Span<VoidPhantomViewState> buffer) =>
            !IsActive || buffer.Length <= 0 ? 0 : phantomSystem.Copy(buffer);

        public int CopyGuideEchoes(Span<VoidGuideEchoViewState> buffer) =>
            !IsActive || buffer.Length <= 0 ? 0 : guideEchoes.Copy(buffer);

        public bool TryGetGuideEcho(int index, out VoidGuideEchoViewState state)
        {
            if (IsActive) return guideEchoes.TryGet(index, out state);
            state = default;
            return false;
        }

        public int CopyFakeDoors(Span<VoidFakeDoorViewState> buffer)
        {
            if (!IsActive || FakeDoorCount <= 0 || buffer.Length <= 0) return 0;
            int n = Math.Min(FakeDoorCount, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                ref readonly var fd = ref fakeDoors[i];
                buffer[i] = new VoidFakeDoorViewState(fd.Position, fd.ElevationY, fd.FacingYawDeg, fd.Triggered);
            }
            return n;
        }

        public int CopyShards(Span<VoidShardViewState> buffer)
        {
            if (!IsActive || ShardCount <= 0 || buffer.Length <= 0) return 0;
            int n = Math.Min(ShardCount, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                ref readonly var s = ref shards[i];
                buffer[i] = new VoidShardViewState(s.Position, s.ElevationY, s.Collected);
            }
            return n;
        }

        public int CopyDecoyShards(Span<VoidDecoyShardViewState> buffer)
        {
            if (!IsActive || DecoyShardCount <= 0 || buffer.Length <= 0) return 0;
            int n = Math.Min(DecoyShardCount, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                ref readonly var ds = ref decoyShards[i];
                buffer[i] = new VoidDecoyShardViewState(ds.Position, ds.ElevationY, ds.Triggered);
            }
            return n;
        }

        public int CopySequenceDoors(Span<VoidSequenceDoorViewState> buffer)
        {
            if (!IsActive || SequenceDoorCount <= 0 || buffer.Length <= 0) return 0;
            int n = Math.Min(SequenceDoorCount, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                ref readonly var rec = ref sequenceDoors[i];
                buffer[i] = new VoidSequenceDoorViewState(
                    stepIndex: (byte)i,
                    doorIndex: rec.DoorIndex,
                    destDoorIndex: rec.DestDoorIndex,
                    destExitSign: rec.DestExitSign,
                    requiredStep: rec.RequiredStep,
                    traversed: rec.Traversed,
                    isUnlocked: IsSequenceStepUnlocked(i),
                    destRoomId: rec.DestRoomId);
            }
            return n;
        }

        public bool IsSequenceStepUnlocked(int stepIndex)
        {
            if (stepIndex < 0 || stepIndex >= SequenceDoorCount) return false;
            sbyte req = sequenceDoors[stepIndex].RequiredStep;
            if (req < 0) return true;
            return req < SequenceDoorCount && sequenceDoors[req].Traversed;
        }

        public bool IsDoorLockedBySequence(int doorIndex)
        {
            if (!IsActive || doorIndex < 0) return false;
            for (int i = 0; i < SequenceDoorCount; i++)
            {
                if (sequenceDoors[i].DoorIndex == doorIndex)
                    return !IsSequenceStepUnlocked(i);
            }
            return false;
        }

        public bool TryGetSequenceStep(int stepIndex, out VoidSequenceDoorViewState state)
        {
            if (IsActive && stepIndex >= 0 && stepIndex < SequenceDoorCount)
            {
                ref readonly var rec = ref sequenceDoors[stepIndex];
                state = new VoidSequenceDoorViewState(
                    (byte)stepIndex, rec.DoorIndex, rec.DestDoorIndex, rec.DestExitSign,
                    rec.RequiredStep, rec.Traversed, IsSequenceStepUnlocked(stepIndex), rec.DestRoomId);
                return true;
            }
            state = default;
            return false;
        }

        public bool TryGetPhantom(int index, out VoidPhantomViewState state)
        {
            if (IsActive) return phantomSystem.TryGet(index, out state);
            state = default;
            return false;
        }

        public bool TryGetPhantomPatrol(int index, out Vector2 a, out Vector2 b, out float floorY)
        {
            if (IsActive) return phantomSystem.TryGetPatrol(index, out a, out b, out floorY);
            a = default;
            b = default;
            floorY = 0f;
            return false;
        }

        public bool TryGetFakeDoor(int index, out VoidFakeDoorViewState state)
        {
            if (IsActive && index >= 0 && index < FakeDoorCount)
            {
                ref readonly var fd = ref fakeDoors[index];
                state = new VoidFakeDoorViewState(fd.Position, fd.ElevationY, fd.FacingYawDeg, fd.Triggered);
                return true;
            }
            state = default;
            return false;
        }

        public bool TryGetShard(int index, out VoidShardViewState state)
        {
            if (IsActive && index >= 0 && index < ShardCount)
            {
                ref readonly var s = ref shards[index];
                state = new VoidShardViewState(s.Position, s.ElevationY, s.Collected);
                return true;
            }
            state = default;
            return false;
        }

        public bool TryEnter(Simulation sim, Unit caster, TohnoShikiD ownerD, bool forceSandbox = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || ownerD == null)
                return false;
            if (IsActive) return false;
            // Pure Nanaya lacks Mystic Eyes; in real matches skip unless triggered from F10 sandbox.
            if (!forceSandbox && ownerD.Evolution == TohnoEvolution.PureNanaya)
                return false;

            if (forceSandbox && ownerD.Evolution == TohnoEvolution.PureNanaya)
            {
                ownerD.Evolution = TohnoEvolution.None;
                TohnoShikiTalents.SyncEvolutionTalents(caster, ownerD.Evolution);
            }

            // Cancel conflicting local states cleanly before entering the Void.
            ownerD.QteTrial.Reset();
            ownerD.PureNanayaAwakeningTicks = 0;
            ownerD.SatsujinkiAwakeningTicks = 0;
            ownerD.PendingSatsujinkiAwakening = false;
            ownerD.Schizophrenia.Reset(sim: sim, caster: caster);
            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            caster.MoveTarget = null;
            caster.moveWaypoints.Clear();
            caster.ClearBufferedOrders();

            // Save return position if currently outside ZoneVoid and ZoneMansion.
            byte curZone = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y)
                : MapNavGrid.ZoneOutside;
            bool inVoidOrMansion = curZone == MapNavGrid.ZoneVoid || curZone == MapNavGrid.ZoneMansion;
            ReturnPosition = !inVoidOrMansion
                ? caster.Position
                : (sim.Rounds.Enabled ? sim.Rounds.SpawnOf(caster.Team) : Vector2.Zero);

            // Start with glasses ON (dim 500 u vision) and Mystic Eyes ready so the player chooses when to burn eyesight.
            var combo = TohnoShikiCombo.Of(caster);
            if (combo != null)
            {
                combo.PutGlassesOn(sim, caster, startCooldown: false);
                combo.CooldownRemaining = 0f;
            }

            Phase = TohnoVoidTrialPhase.Searching;
            Elapsed = 0f;
            Duration = (!forceSandbox && sim.Rounds.Enabled && sim.Rounds.Duel.IsActive)
                ? MaxRound8Duration
                : DefaultDuration;
            EscapeCountdownActive = false;
            EscapeRemaining = 0f;
            EscapeDuration = 0f;
            ExitRadius = DefaultExitRadius;
            FurthestWaypointIndex = 0;
            KeyWaypointIndex = -1;
            ShardsCollectedThisTrial = 0;
            KeyCollected = false;
            ExitLockedNoticeRemaining = 0f;
            phantomSystem.BeginTrial();
            guideEchoes.BeginTrial();
            stalker.BeginTrial(sim, caster);
            crouchRequested = false;
            sprintRequested = false;
            sprintExhausted = false;
            sprintRegenDelay = 0f;
            IsCrouching = false;
            IsSprinting = false;
            SprintStamina = SprintMaxStamina;
            DecoyShardCount = 0;
            SanctuaryActive = false;
            SanctuaryPosition = Vector2.Zero;
            SanctuaryElevationY = 0f;
            SequenceDoorCount = 0;
            LastTraversedSequenceStep = -1;
            SlammedTrapDoorIndex = -1;
            SlammedTrapRemaining = 0f;
            lockedDoorBumpCooldown = 0f;
            warpCooldown = 0f;
            lastWarpExitDoor = -1;
            lastWarpExitImmunity = 0f;
            doorSlamCooldown = 0f;
            doorSlamTrapCount = 0;
            WarpSeq = 0;
            WarpExitFacing = Vector2.UnitX;
            ExitUnlockProgress = 0f;
            exitUnlockCuePlayed = false;
            Array.Clear(decoyShards, 0, decoyShards.Length);
            Array.Clear(sequenceDoors, 0, sequenceDoors.Length);

            bool useMansion = sim.Nav != null && sim.Nav.IsLoaded && sim.Nav.MansionSubGrid != null;
            if (useMansion)
            {
                GenerateMansionTrialLayout(sim, caster);
            }
            else
            {
                GenerateVoidCircleLayout(sim, caster);
            }

            Vector2 spawn = waypoints[0];
            if (sim.Nav != null && sim.Nav.IsLoaded)
                spawn = sim.Nav.NearestFree(spawn, useMansion ? MapNavGrid.ZoneMansion : MapNavGrid.ZoneVoid);
            MasterCore.SnapUnit(sim, caster, spawn);
            var look = WaypointCount > 1
                ? waypoints[1] - spawn
                : (useMansion ? MapNavGrid.MansionCenter - spawn : MapNavGrid.VoidArenaCenter - spawn);
            if (look.LengthSquared() > 1e-4f)
                Simulation.Face(caster, look, instant: true);

            // Spawn the relentless Squash Stalker (Кабачок) in a random distant room if Nanaya stacks >= 60,
            // and arm the chasing 2D Void apparition (Nextbot) after a short initial dread silence.
            squashStalker.BeginTrial(sim, caster, ownerD, useMansion);
            nextbot.BeginTrial();

            // Spawn an AFK/occasionally pacing decoy of Tohno inside his team's Duel waiting room so teammates see him standing there normally.
            if (!forceSandbox && sim.Rounds.Enabled && sim.Rounds.Duel.IsActive)
                SpawnLobbyDecoy(sim, caster);
            else
                LobbyDecoyUnitId = -1;

            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidEnter, spawn);
            return true;
        }

        public void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            if (!IsActive || sim == null || caster == null || !caster.IsAlive || dt <= 0f)
                return;

            // Keep caster safely inside the active Void space (Mansion bounds or fallback circular Void arena).
            if (UsesMansion)
            {
                float maxX = MapNavGrid.MansionInnerHalfW - 48f;
                float maxY = MapNavGrid.MansionInnerHalfD - 48f;
                float cx = Math.Clamp(caster.Position.X, MapNavGrid.MansionCenter.X - maxX, MapNavGrid.MansionCenter.X + maxX);
                float cy = Math.Clamp(caster.Position.Y, MapNavGrid.MansionCenter.Y - maxY, MapNavGrid.MansionCenter.Y + maxY);
                if (cx != caster.Position.X || cy != caster.Position.Y)
                    caster.Position = new Vector2(cx, cy);
            }
            else
            {
                var center = MapNavGrid.VoidArenaCenter;
                float maxR = MapNavGrid.VoidArenaWalkRadius - 64f;
                var rel = caster.Position - center;
                float relLenSq = rel.LengthSquared();
                if (relLenSq > maxR * maxR)
                    caster.Position = center + Vector2.Normalize(rel) * maxR;
            }

            Elapsed += dt;
            if (Phase == TohnoVoidTrialPhase.Searching && EscapeCountdownActive)
                EscapeRemaining = MathF.Max(0f, EscapeRemaining - dt);
            if (ExitLockedNoticeRemaining > 0f)
                ExitLockedNoticeRemaining = MathF.Max(0f, ExitLockedNoticeRemaining - dt);
            if (lockedDoorBumpCooldown > 0f)
                lockedDoorBumpCooldown = MathF.Max(0f, lockedDoorBumpCooldown - dt);
            if (warpCooldown > 0f)
                warpCooldown = MathF.Max(0f, warpCooldown - dt);
            if (lastWarpExitImmunity > 0f)
            {
                lastWarpExitImmunity = MathF.Max(0f, lastWarpExitImmunity - dt);
                if (lastWarpExitImmunity <= 0f) lastWarpExitDoor = -1;
            }
            if (doorSlamCooldown > 0f)
                doorSlamCooldown = MathF.Max(0f, doorSlamCooldown - dt);
            if (SlammedTrapRemaining > 0f)
            {
                SlammedTrapRemaining = MathF.Max(0f, SlammedTrapRemaining - dt);
                if (SlammedTrapRemaining <= 0f) SlammedTrapDoorIndex = -1;
            }
            if (sim.IsAuthority && LobbyDecoyUnitId >= 0)
                StepLobbyDecoy(sim, caster);

            if (Phase == TohnoVoidTrialPhase.Searching)
            {
                StepMovementStance(caster, dt);

                bool checkNavHeight = sim.Nav != null && sim.Nav.IsLoaded;
                float casterY = checkNavHeight ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;

                if (UsesMansion)
                {
                    StepBlockedDoors(sim, caster, ownerD, checkNavHeight, casterY);
                    if (sim.IsAuthority)
                    {
                        StepSequenceDoors(sim, caster, ownerD, checkNavHeight, casterY);
                        casterY = checkNavHeight ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;
                    }
                }

                // Track footprint progress for subtle UI/audio feedback.
                float reachSq = WaypointReachRadius * WaypointReachRadius;
                for (int i = FurthestWaypointIndex + 1; i < WaypointCount; i++)
                {
                    if (Vector2.DistanceSquared(caster.Position, waypoints[i]) <= reachSq)
                        FurthestWaypointIndex = i;
                }

                // Step solitary walking Nanaya apparitions, guiding Tohno echoes, Strashilka, 60+ Squash Stalker & 2D Nextbot deterministically.
                phantomSystem.Step(sim, caster, ownerD, UsesMansion, IsCrouching, dt);
                guideEchoes.Step(sim, caster, this, dt);
                stalker.Step(sim, caster, ownerD, UsesMansion, IsCrouching, IsSprinting, dt);
                squashStalker.Step(sim, caster, ownerD, UsesMansion, IsCrouching, dt);
                nextbot.Step(sim, caster, ownerD, UsesMansion, IsCrouching, dt);

                if (!sim.IsAuthority) return;

                // Resolve Fake Door bumps (when Shiki walks straight into an illusion doorway without Eyes).
                float bumpRSq = FakeDoorBumpRadius * FakeDoorBumpRadius;
                for (int i = 0; i < FakeDoorCount; i++)
                {
                    ref var fd = ref fakeDoors[i];
                    if (fd.Triggered) continue;
                    if (Vector2.DistanceSquared(caster.Position, fd.Position) > bumpRSq) continue;
                    if (checkNavHeight && MathF.Abs(casterY - fd.ElevationY) > PhantomFloorTolerance) continue;
                    fd.Triggered = true;
                    ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidFakeDoorBump, fd.Position);
                }

                // Resolve Memory Shard pickups (+1.75% Round 10 Mansion Event chance each, max 10) + occasional Door Slam Trap!
                float shardRSq = ShardPickupRadius * ShardPickupRadius;
                for (int i = 0; i < ShardCount; i++)
                {
                    ref var s = ref shards[i];
                    if (s.Collected) continue;
                    if (Vector2.DistanceSquared(caster.Position, s.Position) > shardRSq) continue;
                    if (checkNavHeight && MathF.Abs(casterY - s.ElevationY) > PhantomFloorTolerance) continue;
                    s.Collected = true;
                    ShardsCollectedThisTrial++;
                    ownerD?.AddMemoryShard(sim, caster);
                    ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidShardPickup, s.Position);
                    if (UsesMansion) TryTriggerDoorSlamTrap(sim, caster, ownerD, casterY);
                }

                // Resolve Decoy Crimson Shard traps (+3 Nanaya stacks & knocks Mystic Eyes onto 5 s cooldown!).
                float decoyRSq = DecoyShardPickupRadius * DecoyShardPickupRadius;
                for (int i = 0; i < DecoyShardCount; i++)
                {
                    ref var ds = ref decoyShards[i];
                    if (ds.Triggered) continue;
                    if (Vector2.DistanceSquared(caster.Position, ds.Position) > decoyRSq) continue;
                    if (checkNavHeight && MathF.Abs(casterY - ds.ElevationY) > PhantomFloorTolerance) continue;
                    ds.Triggered = true;
                    ownerD?.ModifyNanayaStacks(caster, DecoyShardNanayaStackGain);
                    var combo = TohnoShikiCombo.Of(caster);
                    if (combo != null)
                        combo.PutGlassesOn(sim, caster, startCooldown: false, customCooldown: TohnoShikiCombo.VoidGlassesCooldown);
                    ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidDecoyShardHit, ds.Position);
                }

                // Abort the Void Trial immediately if Nanaya madness hits MaxStacks (100) on the Schizophrenic Route.
                if (ownerD != null && ownerD.SchizoRouteActive && ownerD.Evolution == TohnoEvolution.None
                    && ownerD.NanayaStacks(caster) >= ownerD.MaxStacks)
                {
                    Phase = TohnoVoidTrialPhase.Failed;
                    Elapsed = 0f;
                    Duration = FinishFadeDuration;
                    EscapeCountdownActive = false;
                    EscapeRemaining = 0f;
                    ExitUnlockProgress = 0f;
                    exitUnlockCuePlayed = false;
                    caster.MoveTarget = null;
                    caster.moveWaypoints.Clear();
                    caster.ClearBufferedOrders();
                    ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidFail, caster.Position);
                    return;
                }

                // Resolve Aoko's Spectacles Respite Sanctuary (+120 vision radius & clears Mystic Eyes cooldown).
                if (SanctuaryActive && Vector2.DistanceSquared(caster.Position, SanctuaryPosition) <= SanctuaryPickupRadius * SanctuaryPickupRadius)
                {
                    if (!checkNavHeight || MathF.Abs(casterY - SanctuaryElevationY) <= PhantomFloorTolerance)
                    {
                        SanctuaryActive = false;
                        TohnoShikiCombo.Of(caster)?.RestoreVisionRadius(caster, SanctuaryVisionRestore, clearCooldown: true);
                        ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSanctuaryPickup, SanctuaryPosition);
                    }
                }

                // Resolve Mansion Key pickup (unlocks the Exit).
                if (!KeyCollected && Vector2.DistanceSquared(caster.Position, KeyPosition) <= KeyPickupRadius * KeyPickupRadius)
                {
                    if (!checkNavHeight || MathF.Abs(casterY - KeyElevationY) <= PhantomFloorTolerance)
                    {
                        KeyCollected = true;
                        ExitLockedNoticeRemaining = 0f;
                        ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidKeyPickup, KeyPosition);
                    }
                }

                // Exit check: requires Mansion Key + tense 1.4 s lock-turning channel at the Exit threshold!
                bool atExit = Vector2.DistanceSquared(caster.Position, ExitPosition) <= ExitRadius * ExitRadius;
                if (atExit && checkNavHeight)
                {
                    float exitY = sim.Nav.GroundHeight(ExitPosition.X, ExitPosition.Y);
                    if (MathF.Abs(casterY - exitY) > PhantomFloorTolerance) atExit = false;
                }
                if (atExit)
                {
                    if (!KeyCollected)
                    {
                        ExitUnlockProgress = 0f;
                        exitUnlockCuePlayed = false;
                        if (ExitLockedNoticeRemaining <= 0.05f)
                        {
                            ExitLockedNoticeRemaining = 2.2f;
                            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidExitLocked, ExitPosition);
                        }
                    }
                    else
                    {
                        if (!exitUnlockCuePlayed)
                        {
                            exitUnlockCuePlayed = true;
                            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidExitUnlockStart, ExitPosition);
                        }
                        ExitUnlockProgress = MathF.Min(ExitUnlockDuration, ExitUnlockProgress + dt);
                        if (ExitUnlockProgress >= ExitUnlockDuration)
                        {
                            Phase = TohnoVoidTrialPhase.Escaped;
                            Elapsed = 0f;
                            Duration = FinishFadeDuration;
                            FurthestWaypointIndex = Math.Max(0, WaypointCount - 1);
                            caster.MoveTarget = null;
                            caster.moveWaypoints.Clear();
                            caster.ClearBufferedOrders();
                            ownerD?.MarkVoidMansionEscaped(sim, caster);
                            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidEscape, ExitPosition);
                            return;
                        }
                    }
                }
                else if (ExitUnlockProgress > 0f)
                {
                    ExitUnlockProgress = MathF.Max(0f, ExitUnlockProgress - dt * ExitUnlockDecayRate);
                    if (ExitUnlockProgress <= 0.01f) exitUnlockCuePlayed = false;
                }

                bool timedOut = EscapeCountdownActive ? EscapeRemaining <= 0f : Elapsed >= Duration;
                if (timedOut)
                {
                    Phase = TohnoVoidTrialPhase.Failed;
                    Elapsed = 0f;
                    Duration = FinishFadeDuration;
                    EscapeCountdownActive = false;
                    EscapeRemaining = 0f;
                    caster.MoveTarget = null;
                    caster.moveWaypoints.Clear();
                    caster.ClearBufferedOrders();
                    ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidFail, caster.Position);
                }
                return;
            }

            // Escaped or Failed short transition -> return hero to Duel Lobby or saved arena spot.
            if (sim.IsAuthority && Elapsed >= Duration)
                FinishAndReturn(sim, caster);
        }

        public void ExitImmediate(Simulation sim, Unit caster)
        {
            if (!IsActive) return;
            if (sim != null && sim.IsAuthority && caster != null && caster.IsAlive)
                FinishAndReturn(sim, caster);
            else
                Reset(sim);
        }

        void FinishAndReturn(Simulation sim, Unit caster)
        {
            var combo = TohnoShikiCombo.Of(caster);
            if (combo != null)
            {
                combo.PutGlassesOn(sim, caster, startCooldown: false);
                combo.CooldownRemaining = 0f;
            }
            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            caster.MoveTarget = null;
            caster.moveWaypoints.Clear();
            caster.ClearBufferedOrders();

            DespawnLobbyDecoy(sim, out bool hadDecoyPos, out var decoyPos, out var decoyFacing);
            Vector2 returnDest = ReturnPosition;
            Reset();

            bool returnedToDuel = sim.Rounds.Duel.IsActive;
            if (returnedToDuel)
            {
                if (hadDecoyPos)
                    sim.ReturnHeroToDuelLobbyFromVoid(caster, decoyPos, decoyFacing);
                else
                    sim.ReturnHeroToDuelLobbyFromVoid(caster);
            }
            else if (hadDecoyPos)
            {
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    decoyPos = sim.Nav.NearestFree(decoyPos, MapNavGrid.ZoneArena);
                MasterCore.SnapUnit(sim, caster, decoyPos);
                if (decoyFacing.LengthSquared() > 1e-4f)
                    Simulation.Face(caster, decoyFacing, instant: true);
            }
            else if (sim.Rounds.Enabled)
            {
                MasterCore.SnapUnit(sim, caster, sim.ComputeTeamBaseSpawn(caster));
            }
            else
            {
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    returnDest = sim.Nav.NearestFree(returnDest, MapNavGrid.ZoneArena);
                MasterCore.SnapUnit(sim, caster, returnDest);
            }

            var ownerD = TohnoShikiD.Of(caster);
            if (sim.IsAuthority && ownerD != null && ownerD.SchizoRouteActive
                && ownerD.Evolution == TohnoEvolution.None
                && ownerD.NanayaStacks(caster) >= ownerD.MaxStacks)
            {
                // Returning into the Duel Lobby (benched/pre-fight) cannot run the 13.5 s awakening freeze,
                // so complete Pure Nanaya immediately; on open Fuyuki arena, use standard awakening rules.
                if (returnedToDuel || sim.IsBenchedInDuel(caster))
                    ownerD.CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: false);
                else
                    ownerD.CheckAutoEvolution(sim, caster);
            }
        }

        void GenerateMansionTrialLayout(Simulation sim, Unit caster)
        {
            var nav = sim.Nav;
            var center = MapNavGrid.MansionCenter;

            // 1. Spawn Shiki inside a random dark interior room of the 2-story mansion (0..MansionInteriorRoomCount-1).
            int startRoomIdx = Math.Clamp((int)(sim.Roll(caster, 821) * MansionInteriorRoomCount), 0, MansionInteriorRoomCount - 1);
            var startAnchor = TohnoVoidMansionData.RoomAnchors[startRoomIdx];
            float sjx = (sim.Roll(caster, 822) - 0.5f) * 200f;
            float sjy = (sim.Roll(caster, 823) - 0.5f) * 200f;
            Vector2 startPos = nav.NearestFree(center + new Vector2(startAnchor.LocalX + sjx, startAnchor.LocalY + sjy), MapNavGrid.ZoneMansion);

            // 2. Pick a distant random interior room for the Mansion Key (>= 2100 u away from spawn, fallback furthest).
            Span<int> keyPool = stackalloc int[MansionInteriorRoomCount];
            for (int i = 0; i < MansionInteriorRoomCount; i++) keyPool[i] = i;
            ShuffleIndices(sim, caster, keyPool, saltBase: 825);
            int keyRoomIdx = -1;
            int fallbackKeyIdx = (startRoomIdx + 1) % MansionInteriorRoomCount;
            float bestKeyDistSq = -1f;
            for (int i = 0; i < MansionInteriorRoomCount; i++)
            {
                int idx = keyPool[i];
                if (idx == startRoomIdx) continue;
                var a = TohnoVoidMansionData.RoomAnchors[idx];
                Vector2 p = center + new Vector2(a.LocalX, a.LocalY);
                float dSq = Vector2.DistanceSquared(p, startPos);
                if (dSq > bestKeyDistSq) { bestKeyDistSq = dSq; fallbackKeyIdx = idx; }
                if (dSq >= 2100f * 2100f)
                {
                    keyRoomIdx = idx;
                    break;
                }
            }
            if (keyRoomIdx < 0) keyRoomIdx = fallbackKeyIdx;
            var keyAnchor = TohnoVoidMansionData.RoomAnchors[keyRoomIdx];
            Vector2 keyPos = nav.NearestFree(center + new Vector2(keyAnchor.LocalX, keyAnchor.LocalY), MapNavGrid.ZoneMansion);

            // 3. Pick a distant random room for the Exit (>= 2200 u from start and >= 2000 u from key, fallback max-min dist).
            Span<int> exitPool = stackalloc int[TohnoVoidMansionData.RoomAnchors.Length];
            for (int i = 0; i < exitPool.Length; i++) exitPool[i] = i;
            ShuffleIndices(sim, caster, exitPool, saltBase: 842);
            int exitRoomIdx = -1;
            int fallbackExitIdx = -1;
            float bestExitMinDistSq = -1f;
            for (int i = 0; i < exitPool.Length; i++)
            {
                int idx = exitPool[i];
                if (idx == startRoomIdx || idx == keyRoomIdx) continue;
                var a = TohnoVoidMansionData.RoomAnchors[idx];
                Vector2 p = center + new Vector2(a.LocalX, a.LocalY);
                float dStartSq = Vector2.DistanceSquared(p, startPos);
                float dKeySq = Vector2.DistanceSquared(p, keyPos);
                float minSq = MathF.Min(dStartSq, dKeySq);
                if (minSq > bestExitMinDistSq) { bestExitMinDistSq = minSq; fallbackExitIdx = idx; }
                if (dStartSq >= 2200f * 2200f && dKeySq >= 2000f * 2000f)
                {
                    exitRoomIdx = idx;
                    break;
                }
            }
            if (exitRoomIdx < 0) exitRoomIdx = fallbackExitIdx >= 0 ? fallbackExitIdx : 0;
            var exitAnchor = TohnoVoidMansionData.RoomAnchors[exitRoomIdx];
            Vector2 exitPos = nav.NearestFree(center + new Vector2(exitAnchor.LocalX, exitAnchor.LocalY), MapNavGrid.ZoneMansion);

            KeyPosition = keyPos;
            KeyElevationY = nav.GroundHeight(keyPos.X, keyPos.Y);

            chainScratch.Clear();
            chainScratch.Add(startPos);
            AppendNavSegment(sim, startPos, keyPos);
            int keyChainIdx = chainScratch.Count - 1;
            AppendNavSegment(sim, keyPos, exitPos);
            CompactChainToWaypoints(keyChainIdx);

            // 4. Spawn 10 Memory Shards, 2-3 cursed Decoy Crimson Shards, and 1 Aoko's Spectacles Sanctuary.
            GenerateMansionShards(sim, caster, startRoomIdx, keyRoomIdx, exitRoomIdx);
            GenerateMansionDecoyShardsAndSanctuary(sim, caster, startRoomIdx, keyRoomIdx, exitRoomIdx);

            // 5. Spawn 5-6 Fake Doors and a unified random Door Sequence graph whose locked doors are physically barricaded until unlocked.
            GenerateMansionFakeDoors(sim, caster);
            GenerateMansionDoorSequence(sim, caster, startRoomIdx, keyRoomIdx, exitRoomIdx);

            // 6. Spawn strictly separated solitary running Nanaya phantoms (never in the same room or near each other).
            GenerateMansionSolitaryPhantoms(sim, caster, startPos);
        }

        void StepMovementStance(Unit caster, float dt)
        {
            bool isMoving = caster.MoveTarget != null && Vector2.DistanceSquared(caster.Position, caster.MoveTarget.Value) > 36f;
            IsCrouching = crouchRequested;
            if (sprintExhausted && SprintStamina >= SprintMaxStamina * SprintExhaustedThreshold)
                sprintExhausted = false;

            bool canSprint = !IsCrouching && sprintRequested && isMoving && !sprintExhausted && SprintStamina > 0.01f;
            if (canSprint)
            {
                IsSprinting = true;
                SprintStamina = MathF.Max(0f, SprintStamina - dt);
                sprintRegenDelay = SprintRegenDelay;
                if (SprintStamina <= 0.001f)
                {
                    sprintExhausted = true;
                    IsSprinting = false;
                }
            }
            else
            {
                IsSprinting = false;
                if (sprintRegenDelay > 0f)
                    sprintRegenDelay = MathF.Max(0f, sprintRegenDelay - dt);
                else
                    SprintStamina = MathF.Min(SprintMaxStamina, SprintStamina + SprintRegenPerSec * dt);
            }
        }

        void StepBlockedDoors(Simulation sim, Unit caster, TohnoShikiD ownerD, bool checkNavHeight, float casterY)
        {
            for (int i = 0; i < SequenceDoorCount; i++)
            {
                if (!IsSequenceStepUnlocked(i))
                    ResolveSingleBlockedDoor(sim, caster, ownerD, sequenceDoors[i].DoorIndex, checkNavHeight, casterY, emitLockedCue: true);
            }
            if (SlammedTrapDoorIndex >= 0 && SlammedTrapDoorIndex < MapNavGrid.MansionDoors.Length)
                ResolveSingleBlockedDoor(sim, caster, ownerD, SlammedTrapDoorIndex, checkNavHeight, casterY, emitLockedCue: false);
        }

        void ResolveSingleBlockedDoor(Simulation sim, Unit caster, TohnoShikiD ownerD, int doorIndex, bool checkNavHeight, float casterY, bool emitLockedCue)
        {
            var d = MapNavGrid.MansionDoors[doorIndex];
            Vector2 center = TohnoVoidMansionData.GetDoorWorldCenter(doorIndex, out var axis, out float elevY);
            if (checkNavHeight && MathF.Abs(casterY - elevY) > PhantomFloorTolerance) return;

            Vector2 rel = caster.Position - center;
            float alongAxis = Vector2.Dot(rel, axis);
            float alongWall = d.AxisIsX ? rel.Y : rel.X;
            float halfW = MathF.Max(BarricadeBlockHalfWidth, d.Width * 0.5f + 22f);
            if (MathF.Abs(alongWall) > halfW || MathF.Abs(alongAxis) >= BarricadeBlockHalfDepth) return;

            float sign;
            if (MathF.Abs(alongAxis) > 0.5f) sign = alongAxis >= 0f ? 1f : -1f;
            else sign = Vector2.Dot(caster.Facing, axis) <= 0f ? 1f : -1f;

            Vector2 wallVec = d.AxisIsX ? new Vector2(0f, alongWall) : new Vector2(alongWall, 0f);
            caster.Position = center + axis * (sign * BarricadeBlockHalfDepth) + wallVec;

            if (emitLockedCue && sim.IsAuthority && lockedDoorBumpCooldown <= 0f)
            {
                lockedDoorBumpCooldown = BarricadeBumpCooldown;
                ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSequenceDoorLocked, center);
            }
        }

        void StepSequenceDoors(Simulation sim, Unit caster, TohnoShikiD ownerD, bool checkNavHeight, float casterY)
        {
            if (lastWarpExitDoor >= 0 && lastWarpExitDoor < MapNavGrid.MansionDoors.Length)
            {
                Vector2 exitCenter = TohnoVoidMansionData.GetDoorWorldCenter(lastWarpExitDoor, out _, out float exitElevY);
                bool leftFloor = checkNavHeight && MathF.Abs(casterY - exitElevY) > PhantomFloorTolerance;
                if (leftFloor || Vector2.DistanceSquared(caster.Position, exitCenter) > WarpedDoorExitClearRadius * WarpedDoorExitClearRadius)
                {
                    lastWarpExitDoor = -1;
                    lastWarpExitImmunity = 0f;
                }
            }

            if (warpCooldown > 0f || SequenceDoorCount <= 0) return;

            for (int i = 0; i < SequenceDoorCount; i++)
            {
                if (!IsSequenceStepUnlocked(i)) continue;
                ref var rec = ref sequenceDoors[i];
                if (rec.DoorIndex == lastWarpExitDoor && lastWarpExitImmunity > 0f) continue;
                if (TryTriggerSequenceDoor(sim, caster, ownerD, i, ref rec, checkNavHeight, casterY)) return;
            }
        }

        bool TryTriggerSequenceDoor(
            Simulation sim,
            Unit caster,
            TohnoShikiD ownerD,
            int stepIndex,
            ref TohnoVoidMansionData.SequenceDoorRecord rec,
            bool checkNavHeight,
            float casterY)
        {
            if (SlammedTrapDoorIndex == rec.DoorIndex || SlammedTrapDoorIndex == rec.DestDoorIndex) return false;
            var d = MapNavGrid.MansionDoors[rec.DoorIndex];
            Vector2 center = TohnoVoidMansionData.GetDoorWorldCenter(rec.DoorIndex, out var axis, out float elevY);
            if (checkNavHeight && MathF.Abs(casterY - elevY) > PhantomFloorTolerance) return false;

            Vector2 rel = caster.Position - center;
            float alongAxis = Vector2.Dot(rel, axis);
            float alongWall = d.AxisIsX ? rel.Y : rel.X;
            float halfW = MathF.Min(WarpedDoorTriggerHalfWidth, d.Width * 0.5f);
            if (MathF.Abs(alongWall) > halfW || MathF.Abs(alongAxis) > WarpedDoorTriggerHalfDepth) return false;

            Vector2 destPos = TohnoVoidMansionData.ResolveDoorWarpExit(sim.Nav, rec.DestDoorIndex, rec.DestExitSign, out var exitDir, out _);

            MasterCore.SnapUnit(sim, caster, destPos);
            Simulation.Face(caster, exitDir, instant: true);
            caster.MoveTarget = null;
            caster.moveWaypoints.Clear();
            WarpExitFacing = exitDir;
            WarpSeq++;
            warpCooldown = WarpedDoorGlobalCooldown;
            lastWarpExitDoor = (sbyte)rec.DestDoorIndex;
            lastWarpExitImmunity = WarpedDoorExitImmunity;
            LastTraversedSequenceStep = (sbyte)stepIndex;

            bool firstTraversal = !rec.Traversed;
            rec.Traversed = true;

            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidDoorWarp, destPos);

            if (firstTraversal)
            {
                for (int j = 0; j < SequenceDoorCount; j++)
                {
                    if (sequenceDoors[j].RequiredStep == stepIndex)
                    {
                        Vector2 unlockedCenter = TohnoVoidMansionData.GetDoorWorldCenter(sequenceDoors[j].DoorIndex, out _, out _);
                        ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidSequenceDoorUnlock, unlockedCenter);
                        break;
                    }
                }
            }
            return true;
        }

        void TryTriggerDoorSlamTrap(Simulation sim, Unit caster, TohnoShikiD ownerD, float casterY)
        {
            if (doorSlamTrapCount >= DoorSlamTrapMaxCount || doorSlamCooldown > 0f || SlammedTrapDoorIndex >= 0) return;
            if (sim.Roll(caster, 1760 + ShardsCollectedThisTrial * 7) >= DoorSlamTrapChance) return;

            Vector2 fwd = caster.Facing.LengthSquared() > 1e-4f ? Vector2.Normalize(caster.Facing) : Vector2.UnitX;
            int bestBehind = -1;
            float bestBehindDistSq = float.MaxValue;
            int bestAny = -1;
            float bestAnyDistSq = float.MaxValue;

            for (int d = 0; d < MapNavGrid.MansionDoors.Length; d++)
            {
                if (IsDoorLockedBySequence(d)) continue;
                Vector2 dc = TohnoVoidMansionData.GetDoorWorldCenter(d, out _, out float elevY);
                if (MathF.Abs(elevY - casterY) > PhantomFloorTolerance) continue;
                float distSq = Vector2.DistanceSquared(caster.Position, dc);
                if (distSq < 210f * 210f || distSq > 1450f * 1450f) continue;

                if (distSq < bestAnyDistSq) { bestAnyDistSq = distSq; bestAny = d; }
                Vector2 toDoor = Vector2.Normalize(dc - caster.Position);
                if (Vector2.Dot(toDoor, fwd) < 0.35f && distSq < bestBehindDistSq)
                {
                    bestBehindDistSq = distSq;
                    bestBehind = d;
                }
            }

            int picked = bestBehind >= 0 ? bestBehind : bestAny;
            if (picked < 0) return;

            SlammedTrapDoorIndex = (sbyte)picked;
            SlammedTrapRemaining = DoorSlamTrapDuration;
            doorSlamCooldown = DoorSlamTrapCooldown;
            doorSlamTrapCount++;
            Vector2 trapCenter = TohnoVoidMansionData.GetDoorWorldCenter(picked, out _, out _);
            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidDoorSlamTrap, trapCenter);
        }

        void AppendNavSegment(Simulation sim, Vector2 from, Vector2 to)
        {
            pathScratch.Clear();
            if (sim.TryFindNavPath(from, to, pathScratch, out var firstTarget))
            {
                AppendChainPoint(firstTarget);
                for (int k = 0; k < pathScratch.Count; k++)
                    AppendChainPoint(pathScratch[k]);
            }
            AppendChainPoint(to);
        }

        void GenerateMansionShards(Simulation sim, Unit caster, int startRoomIdx, int keyRoomIdx, int exitRoomIdx)
        {
            ShardCount = 0;
            Array.Clear(shards, 0, shards.Length);
            var nav = sim.Nav;
            var center = MapNavGrid.MansionCenter;

            Span<int> pool = stackalloc int[TohnoVoidMansionData.RoomAnchors.Length];
            int poolCount = 0;
            for (int i = 0; i < TohnoVoidMansionData.RoomAnchors.Length; i++)
            {
                if (i == startRoomIdx || i == keyRoomIdx || i == exitRoomIdx) continue;
                pool[poolCount++] = i;
            }
            TohnoVoidMansionData.ShuffleIndices(sim, caster, pool.Slice(0, poolCount), saltBase: 950);

            for (int i = 0; i < poolCount && ShardCount < MaxMemoryShards; i++)
            {
                var room = TohnoVoidMansionData.RoomAnchors[pool[i]];
                float jx = (sim.Roll(caster, 970 + i * 2) - 0.5f) * 260f;
                float jy = (sim.Roll(caster, 971 + i * 2) - 0.5f) * 260f;
                Vector2 candidate = nav.NearestFree(center + new Vector2(room.LocalX + jx, room.LocalY + jy), MapNavGrid.ZoneMansion);
                if (Vector2.DistanceSquared(candidate, KeyPosition) < 220f * 220f) continue;
                if (Vector2.DistanceSquared(candidate, StartPosition) < 260f * 260f) continue;
                if (Vector2.DistanceSquared(candidate, ExitPosition) < 240f * 240f) continue;

                shards[ShardCount++] = new VoidShard
                {
                    Position = candidate,
                    ElevationY = nav.GroundHeight(candidate.X, candidate.Y),
                    Collected = false,
                };
            }
        }

        void GenerateMansionDecoyShardsAndSanctuary(Simulation sim, Unit caster, int startRoomIdx, int keyRoomIdx, int exitRoomIdx)
        {
            DecoyShardCount = 0;
            Array.Clear(decoyShards, 0, decoyShards.Length);
            SanctuaryActive = false;
            var nav = sim.Nav;
            var center = MapNavGrid.MansionCenter;

            // 1. Place Aoko's Spectacles Respite Sanctuary in an iconic interior room (preferring Shiki's Bedroom / Akiha's Salon / Conservatory / Library).
            Span<int> sanctPool = stackalloc int[TohnoVoidMansionData.SanctuaryRoomCandidates.Length];
            for (int i = 0; i < sanctPool.Length; i++) sanctPool[i] = TohnoVoidMansionData.SanctuaryRoomCandidates[i];
            TohnoVoidMansionData.ShuffleIndices(sim, caster, sanctPool, saltBase: 1005);
            for (int i = 0; i < sanctPool.Length; i++)
            {
                int rIdx = sanctPool[i];
                if (rIdx == startRoomIdx || rIdx == keyRoomIdx || rIdx == exitRoomIdx) continue;
                var room = TohnoVoidMansionData.RoomAnchors[rIdx];
                float ox = (sim.Roll(caster, 1012 + i) - 0.5f) * 320f;
                float oy = (sim.Roll(caster, 1013 + i) - 0.5f) * 320f;
                Vector2 cand = nav.NearestFree(center + new Vector2(room.LocalX + ox, room.LocalY + oy), MapNavGrid.ZoneMansion);
                if (IsClearOfMajorPickups(cand, 280f))
                {
                    SanctuaryActive = true;
                    SanctuaryPosition = cand;
                    SanctuaryElevationY = nav.GroundHeight(cand.X, cand.Y);
                    break;
                }
            }

            // 2. Place 1-2 Cursed Decoy Crimson Shards in distinct interior rooms clear of real shards, key, start, exit & sanctuary.
            int targetDecoys = 1 + (int)(sim.Roll(caster, 1031) * 2f);
            if (targetDecoys > MaxDecoyShards) targetDecoys = MaxDecoyShards;
            Span<int> decoyPool = stackalloc int[MansionInteriorRoomCount];
            for (int i = 0; i < MansionInteriorRoomCount; i++) decoyPool[i] = i;
            TohnoVoidMansionData.ShuffleIndices(sim, caster, decoyPool, saltBase: 1035);

            for (int i = 0; i < decoyPool.Length && DecoyShardCount < targetDecoys; i++)
            {
                int rIdx = decoyPool[i];
                if (rIdx == startRoomIdx || rIdx == keyRoomIdx || rIdx == exitRoomIdx) continue;
                var room = TohnoVoidMansionData.RoomAnchors[rIdx];
                float ang = sim.Roll(caster, 1045 + i * 2) * MathF.PI * 2f;
                Vector2 offset = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 310f;
                Vector2 cand = nav.NearestFree(center + new Vector2(room.LocalX, room.LocalY) + offset, MapNavGrid.ZoneMansion);
                if (!IsClearOfMajorPickups(cand, 320f)) continue;
                bool nearOther = false;
                for (int j = 0; j < DecoyShardCount; j++)
                    if (Vector2.DistanceSquared(cand, decoyShards[j].Position) < 420f * 420f) { nearOther = true; break; }
                if (nearOther) continue;

                decoyShards[DecoyShardCount++] = new VoidDecoyShard
                {
                    Position = cand,
                    ElevationY = nav.GroundHeight(cand.X, cand.Y),
                    Triggered = false,
                };
            }
        }

        bool IsClearOfMajorPickups(Vector2 cand, float minDist)
        {
            float dSq = minDist * minDist;
            if (Vector2.DistanceSquared(cand, StartPosition) < dSq) return false;
            if (Vector2.DistanceSquared(cand, KeyPosition) < dSq) return false;
            if (Vector2.DistanceSquared(cand, ExitPosition) < dSq) return false;
            if (SanctuaryActive && Vector2.DistanceSquared(cand, SanctuaryPosition) < dSq) return false;
            for (int i = 0; i < ShardCount; i++)
                if (Vector2.DistanceSquared(cand, shards[i].Position) < dSq) return false;
            return true;
        }

        void GenerateMansionDoorSequence(Simulation sim, Unit caster, int startRoomIdx, int keyRoomIdx, int exitRoomIdx)
        {
            Array.Clear(sequenceDoors, 0, sequenceDoors.Length);
            byte startNode = TohnoVoidMansionData.MapAnchorToGraphNode(startRoomIdx);
            byte keyNode = TohnoVoidMansionData.MapAnchorToGraphNode(keyRoomIdx);
            byte exitNode = TohnoVoidMansionData.MapAnchorToGraphNode(exitRoomIdx);
            SequenceDoorCount = TohnoVoidMansionData.GenerateDoorSequence(
                sim, caster, sim.Nav, startNode, keyNode, exitNode, sequenceDoors);
        }

        void GenerateMansionFakeDoors(Simulation sim, Unit caster)
        {
            FakeDoorCount = 0;
            Array.Clear(fakeDoors, 0, fakeDoors.Length);
            var center = MapNavGrid.MansionCenter;

            Span<int> pool = stackalloc int[TohnoVoidMansionData.FakeDoorSpots.Length];
            for (int i = 0; i < pool.Length; i++) pool[i] = i;
            TohnoVoidMansionData.ShuffleIndices(sim, caster, pool, saltBase: 990);

            int targetCount = 5 + (int)(sim.Roll(caster, 989) * 2f); // 5..6 random fake doors
            if (targetCount > MaxFakeDoors) targetCount = MaxFakeDoors;

            for (int i = 0; i < pool.Length && FakeDoorCount < targetCount; i++)
            {
                var spot = TohnoVoidMansionData.FakeDoorSpots[pool[i]];
                Vector2 pos = center + new Vector2(spot.LocalX, spot.LocalY);
                bool tooClose = false;
                for (int j = 0; j < FakeDoorCount; j++)
                {
                    if (MathF.Abs(fakeDoors[j].ElevationY - spot.ElevationY) < PhantomFloorTolerance
                        && Vector2.DistanceSquared(fakeDoors[j].Position, pos) < 600f * 600f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                fakeDoors[FakeDoorCount++] = new VoidFakeDoor
                {
                    Position = pos,
                    ElevationY = spot.ElevationY,
                    FacingYawDeg = spot.FacingYawDeg,
                    Triggered = false,
                };
            }
        }

        void GenerateMansionSolitaryPhantoms(Simulation sim, Unit caster, Vector2 start) =>
            phantomSystem.GenerateInitialMansion(sim, caster, start);

        void GenerateVoidCircleLayout(Simulation sim, Unit caster)
        {
            var center = MapNavGrid.VoidArenaCenter;
            float maxSafeR = MapNavGrid.VoidArenaWalkRadius - 190f;

            float startAngle = sim.Roll(caster, 821) * MathF.PI * 2f;
            float keyAngle = startAngle + MathF.PI * 0.65f;
            float exitAngle = startAngle + MathF.PI * 1.35f;

            Vector2 start = ClampInsideCircle(center + new Vector2(MathF.Cos(startAngle), MathF.Sin(startAngle)) * StartRingRadius, center, maxSafeR);
            Vector2 keyPos = ClampInsideCircle(center + new Vector2(MathF.Cos(keyAngle), MathF.Sin(keyAngle)) * (StartRingRadius * 0.92f), center, maxSafeR);
            Vector2 exit = ClampInsideCircle(center + new Vector2(MathF.Cos(exitAngle), MathF.Sin(exitAngle)) * ExitRingRadius, center, maxSafeR);

            KeyPosition = keyPos;
            KeyElevationY = 0f;

            WaypointCount = DefaultWaypointCount;
            waypoints[0] = start;
            waypoints[1] = Vector2.Lerp(start, keyPos, 0.35f);
            waypoints[2] = Vector2.Lerp(start, keyPos, 0.70f);
            waypoints[3] = keyPos;
            KeyWaypointIndex = 3;
            waypoints[4] = Vector2.Lerp(keyPos, exit, 0.35f);
            waypoints[5] = Vector2.Lerp(keyPos, exit, 0.70f);
            waypoints[6] = exit;

            // Place 10 Memory Shards evenly around the fallback arena ring.
            ShardCount = MaxMemoryShards;
            for (int i = 0; i < MaxMemoryShards; i++)
            {
                float ang = startAngle + 0.32f + i * (MathF.PI * 2f / MaxMemoryShards);
                float r = 460f + (i % 3) * 260f;
                shards[i] = new VoidShard
                {
                    Position = ClampInsideCircle(center + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * r, center, maxSafeR),
                    ElevationY = 0f,
                    Collected = false,
                };
            }

            // Place 2 fallback decoy crimson shards + Aoko's Sanctuary around the ring.
            DecoyShardCount = 2;
            for (int i = 0; i < DecoyShardCount; i++)
            {
                float ang = startAngle + 1.05f + i * MathF.PI;
                decoyShards[i] = new VoidDecoyShard
                {
                    Position = ClampInsideCircle(center + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 680f, center, maxSafeR),
                    ElevationY = 0f,
                    Triggered = false,
                };
            }
            float sanctAng = startAngle + MathF.PI * 0.95f;
            SanctuaryActive = true;
            SanctuaryPosition = ClampInsideCircle(center + new Vector2(MathF.Cos(sanctAng), MathF.Sin(sanctAng)) * 540f, center, maxSafeR);
            SanctuaryElevationY = 0f;

            // Place 4 fallback fake doors on the perimeter.
            FakeDoorCount = 4;
            for (int i = 0; i < FakeDoorCount; i++)
            {
                float ang = startAngle + 0.5f + i * (MathF.PI * 0.5f);
                fakeDoors[i] = new VoidFakeDoor
                {
                    Position = center + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (maxSafeR - 40f),
                    ElevationY = 0f,
                    FacingYawDeg = (-ang * 180f / MathF.PI) - 90f,
                    Triggered = false,
                };
            }

            // Place up to 4 well-separated fallback phantoms.
            phantomSystem.GenerateInitialFallbackCircle(sim, caster, start, startAngle);
        }

        static void ShuffleIndices(Simulation sim, Unit caster, Span<int> indices, int saltBase) =>
            TohnoVoidMansionData.ShuffleIndices(sim, caster, indices, saltBase);

        void AppendChainPoint(Vector2 pt)
        {
            if (chainScratch.Count > 0 && Vector2.DistanceSquared(chainScratch[chainScratch.Count - 1], pt) < 36f * 36f)
                return;
            chainScratch.Add(pt);
        }

        void CompactChainToWaypoints(int protectedKeyIndex)
        {
            // Remove nearly collinear intermediate nodes while preserving every doorway/corner/stair turn and the Key vertex.
            int keyIdx = protectedKeyIndex;
            int i = 1;
            while (i + 1 < chainScratch.Count)
            {
                if (i == keyIdx) { i++; continue; }
                Vector2 a = chainScratch[i - 1];
                Vector2 b = chainScratch[i];
                Vector2 c = chainScratch[i + 1];
                Vector2 ab = b - a;
                Vector2 bc = c - b;
                float lenAb = ab.Length();
                float lenBc = bc.Length();
                if (lenAb > 1e-3f && lenBc > 1e-3f)
                {
                    float cosAng = Vector2.Dot(ab, bc) / (lenAb * lenBc);
                    if (cosAng > 0.996f)
                    {
                        chainScratch.RemoveAt(i);
                        if (i < keyIdx) keyIdx--;
                        continue;
                    }
                }
                i++;
            }

            while (chainScratch.Count > MaxWaypoints)
            {
                int dropIdx = -1;
                float bestCos = -2f;
                for (int k = 1; k + 1 < chainScratch.Count; k++)
                {
                    if (k == keyIdx) continue;
                    Vector2 ab = chainScratch[k] - chainScratch[k - 1];
                    Vector2 bc = chainScratch[k + 1] - chainScratch[k];
                    float d = ab.Length() * bc.Length();
                    float c = d > 1e-4f ? Vector2.Dot(ab, bc) / d : 1f;
                    if (c > bestCos)
                    {
                        bestCos = c;
                        dropIdx = k;
                    }
                }
                if (dropIdx < 0) break;
                chainScratch.RemoveAt(dropIdx);
                if (dropIdx < keyIdx) keyIdx--;
            }

            WaypointCount = Math.Min(chainScratch.Count, MaxWaypoints);
            KeyWaypointIndex = keyIdx >= 0 && keyIdx < WaypointCount ? keyIdx : -1;
            for (int k = 0; k < WaypointCount; k++)
                waypoints[k] = chainScratch[k];
        }

        internal bool TrySpawnFleetingPhantom(Simulation sim, Unit caster, float casterY) =>
            IsSearching && phantomSystem.TrySpawn(sim, caster, casterY, UsesMansion);

        internal bool TrySpawnGuideEcho(Simulation sim, Unit caster) =>
            guideEchoes.TrySpawn(sim, caster, this);

        internal bool TrySpawnStrashilka(Simulation sim, Unit caster, float casterY, TohnoShikiD ownerD) =>
            IsSearching && stalker.TrySpawn(sim, caster, casterY, ownerD, UsesMansion);

        internal bool TrySpawnNextbot(Simulation sim, Unit caster) =>
            IsSearching && nextbot.TrySpawnInRandomRoom(sim, caster, UsesMansion);

        public static float PointToSegmentDistanceSquared(Vector2 p, Vector2 a, Vector2 b) =>
            TohnoVoidMansionData.PointToSegmentDistanceSquared(p, a, b);

        public static float SegmentDistanceSquared(Vector2 a1, Vector2 b1, Vector2 a2, Vector2 b2) =>
            TohnoVoidMansionData.SegmentDistanceSquared(a1, b1, a2, b2);

        static Vector2 ClampInsideCircle(Vector2 pt, Vector2 center, float maxRadius) =>
            TohnoVoidMansionData.ClampInsideCircle(pt, center, maxRadius);

        public bool TryBuildViewState(Unit caster, TohnoShikiD ownerD, out VoidTrialViewState state)
        {
            if (!IsActive || caster == null || ownerD == null)
            {
                state = default;
                return false;
            }
            bool eyesOn = TohnoShikiCombo.IsActive(caster);
            int toggleSlot = ownerD.Evolution == TohnoEvolution.TrueTohno ? 3 : 4; // D (slot 3) or F (slot 4)
            bool mansion = UsesMansion;
            var eyesMod = TohnoMysticEyesModifier.Of(caster);
            var comboAb = TohnoShikiCombo.Of(caster);
            float maxVis = eyesMod != null ? eyesMod.StartVisionRadius : (comboAb != null ? comboAb.StartVisionRadius : TohnoShikiD.DefaultBaseVisionRadius);
            float minVis = eyesMod != null ? eyesMod.MinVisionRadius : (comboAb != null ? comboAb.MinVisionRadius : 180f);
            float curVis = eyesMod != null
                ? eyesMod.CurrentVisionRadius
                : (comboAb != null ? comboAb.PermanentVisionRadius : maxVis);
            float visSpan = MathF.Max(1f, maxVis - minVis);
            float visFrac = Math.Clamp((curVis - minVis) / visSpan, 0f, 1f);
            float eyesCdRem = comboAb != null ? MathF.Max(0f, comboAb.CooldownRemaining) : 0f;
            float stareProg = StrashilkaPhase == VoidStrashilkaPhase.Stalking
                ? Math.Clamp(StrashilkaStareTimer / StrashilkaStareTriggerSeconds, 0f, 1f)
                : (StrashilkaPhase == VoidStrashilkaPhase.Jumpscare ? 1f : 0f);
            int seqTraversed = 0;
            int seqLocked = 0;
            for (int i = 0; i < SequenceDoorCount; i++)
            {
                if (sequenceDoors[i].Traversed) seqTraversed++;
                if (!IsSequenceStepUnlocked(i)) seqLocked++;
            }
            state = new VoidTrialViewState(
                active: true,
                revealTrail: eyesOn || Phase == TohnoVoidTrialPhase.Escaped,
                escaped: Phase == TohnoVoidTrialPhase.Escaped,
                failed: Phase == TohnoVoidTrialPhase.Failed,
                arenaCenter: mansion ? MapNavGrid.MansionCenter : MapNavGrid.VoidArenaCenter,
                arenaRadius: mansion ? MapNavGrid.MansionHalfWidth : MapNavGrid.VoidArenaWalkRadius,
                exitPosition: ExitPosition,
                exitRadius: ExitRadius,
                timeRemaining: TimeRemaining,
                duration: Duration,
                furthestWaypointIndex: FurthestWaypointIndex,
                waypointCount: WaypointCount,
                toggleSlotIndex: toggleSlot,
                phantomsHitCount: PhantomsHitCount,
                shardsCollectedThisTrial: ShardsCollectedThisTrial,
                totalMemoryShards: ownerD.MemoryShardsCollected,
                shardCount: ShardCount,
                keyCollected: KeyCollected,
                keyPosition: KeyPosition,
                keyElevationY: KeyElevationY,
                keyWaypointIndex: KeyWaypointIndex,
                exitLockedNoticeRemaining: ExitLockedNoticeRemaining,
                visionRadius: curVis,
                maxVisionRadius: maxVis,
                visionFraction01: visFrac,
                eyesCooldownRemaining: eyesCdRem,
                eyesCooldownTotal: TohnoShikiCombo.VoidGlassesCooldown,
                strashilkaPhase: StrashilkaPhase,
                strashilkaPosition: StrashilkaPosition,
                strashilkaFacing: StrashilkaFacing,
                strashilkaElapsed: StrashilkaElapsed,
                strashilkaStareProgress01: stareProg,
                isCrouching: IsCrouching,
                isSprinting: IsSprinting,
                sprintStamina01: SprintStamina01,
                exitUnlockProgress01: ExitUnlockProgress01,
                sanctuaryActive: SanctuaryActive,
                sanctuaryPosition: SanctuaryPosition,
                sanctuaryElevationY: SanctuaryElevationY,
                slammedTrapDoorIndex: SlammedTrapDoorIndex,
                slammedTrapRemaining: SlammedTrapRemaining,
                warpSeq: WarpSeq,
                warpExitFacing: WarpExitFacing,
                sequenceDoorCount: SequenceDoorCount,
                sequenceTraversedCount: seqTraversed,
                sequenceLockedCount: seqLocked,
                lastTraversedSequenceStep: LastTraversedSequenceStep,
                squashActive: squashStalker.Active,
                squashPosition: squashStalker.Position,
                squashFacing: squashStalker.Facing,
                squashElevationY: squashStalker.ElevationY,
                squashHop01: squashStalker.Hop01,
                squashAnticipation01: squashStalker.Anticipation01,
                squashSlamPulse01: squashStalker.SlamPulse01,
                squashStage: squashStalker.Stage,
                squashStageProgress01: squashStalker.StageProgress01,
                escapeCountdownActive: EscapeCountdownActive,
                escapeTimeRemaining: EscapeCountdownActive ? MathF.Max(0f, EscapeRemaining) : 0f,
                escapeDuration: EscapeCountdownActive ? EscapeDuration : 0f,
                madnessStacks: ownerD.NanayaStacks(caster),
                madnessMaxStacks: ownerD.MaxStacks,
                madnessTier1Threshold: TohnoShikiD.MadnessTier1Stacks,
                madnessTier2Threshold: TohnoShikiD.MadnessTier2Stacks,
                nextbotActive: nextbot.Active,
                nextbotStage: nextbot.Stage,
                nextbotPosition: nextbot.Position,
                nextbotFacing: nextbot.Facing,
                nextbotElevationY: nextbot.ElevationY,
                nextbotSpeed: nextbot.Speed,
                nextbotJumpscareElapsed: nextbot.JumpscareElapsed);
            return true;
        }

        public void Reset(Simulation sim = null)
        {
            if (sim != null && LobbyDecoyUnitId >= 0)
                DespawnLobbyDecoy(sim, out _, out _, out _);
            LobbyDecoyUnitId = -1;
            Phase = TohnoVoidTrialPhase.Inactive;
            Elapsed = 0f;
            Duration = DefaultDuration;
            EscapeCountdownActive = false;
            EscapeRemaining = 0f;
            EscapeDuration = 0f;
            ReturnPosition = Vector2.Zero;
            ExitRadius = DefaultExitRadius;
            WaypointCount = 0;
            FurthestWaypointIndex = 0;
            KeyWaypointIndex = -1;
            FakeDoorCount = 0;
            ShardCount = 0;
            ShardsCollectedThisTrial = 0;
            KeyPosition = Vector2.Zero;
            KeyElevationY = 0f;
            KeyCollected = false;
            ExitLockedNoticeRemaining = 0f;
            phantomSystem.Reset();
            guideEchoes.Reset();
            stalker.Reset();
            squashStalker.Reset();
            nextbot.Reset();
            crouchRequested = false;
            sprintRequested = false;
            sprintExhausted = false;
            sprintRegenDelay = 0f;
            IsCrouching = false;
            IsSprinting = false;
            SprintStamina = SprintMaxStamina;
            DecoyShardCount = 0;
            SanctuaryActive = false;
            SanctuaryPosition = Vector2.Zero;
            SanctuaryElevationY = 0f;
            SequenceDoorCount = 0;
            LastTraversedSequenceStep = -1;
            SlammedTrapDoorIndex = -1;
            SlammedTrapRemaining = 0f;
            lockedDoorBumpCooldown = 0f;
            warpCooldown = 0f;
            lastWarpExitDoor = -1;
            lastWarpExitImmunity = 0f;
            doorSlamCooldown = 0f;
            doorSlamTrapCount = 0;
            WarpSeq = 0;
            WarpExitFacing = Vector2.UnitX;
            ExitUnlockProgress = 0f;
            exitUnlockCuePlayed = false;
            Array.Clear(waypoints, 0, waypoints.Length);
            Array.Clear(fakeDoors, 0, fakeDoors.Length);
            Array.Clear(shards, 0, shards.Length);
            Array.Clear(decoyShards, 0, decoyShards.Length);
            Array.Clear(sequenceDoors, 0, sequenceDoors.Length);
        }

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Phase);
            if (Phase == TohnoVoidTrialPhase.Inactive) return;
            w.Write(Elapsed);
            w.Write(Duration);
            w.Write(ReturnPosition.X);
            w.Write(ReturnPosition.Y);
            w.Write(ExitRadius);
            w.Write((byte)WaypointCount);
            w.Write((byte)FurthestWaypointIndex);
            w.Write((sbyte)KeyWaypointIndex);
            for (int i = 0; i < WaypointCount; i++)
            {
                w.Write(waypoints[i].X);
                w.Write(waypoints[i].Y);
            }
            phantomSystem.Write(w);
            w.Write((byte)FakeDoorCount);
            for (int i = 0; i < FakeDoorCount; i++)
            {
                ref readonly var fd = ref fakeDoors[i];
                w.Write(fd.Triggered);
                w.Write(fd.Position.X);
                w.Write(fd.Position.Y);
                w.Write(fd.ElevationY);
                w.Write(fd.FacingYawDeg);
            }
            w.Write((byte)ShardsCollectedThisTrial);
            w.Write((byte)ShardCount);
            for (int i = 0; i < ShardCount; i++)
            {
                ref readonly var s = ref shards[i];
                w.Write(s.Collected);
                w.Write(s.Position.X);
                w.Write(s.Position.Y);
                w.Write(s.ElevationY);
            }
            w.Write(KeyCollected);
            w.Write(KeyPosition.X);
            w.Write(KeyPosition.Y);
            w.Write(KeyElevationY);
            w.Write(ExitLockedNoticeRemaining);
            guideEchoes.Write(w);
            stalker.Write(w);
            squashStalker.Write(w);
            nextbot.Write(w);
            byte stanceFlags = (byte)((crouchRequested ? 1 : 0) | (sprintRequested ? 2 : 0) | (IsCrouching ? 4 : 0)
                | (IsSprinting ? 8 : 0) | (sprintExhausted ? 16 : 0) | (SanctuaryActive ? 32 : 0)
                | (exitUnlockCuePlayed ? 64 : 0) | (EscapeCountdownActive ? 128 : 0));
            w.Write(stanceFlags);
            if (EscapeCountdownActive)
            {
                w.Write(EscapeRemaining);
                w.Write(EscapeDuration);
            }
            w.Write(SprintStamina);
            w.Write(sprintRegenDelay);
            w.Write(ExitUnlockProgress);
            w.Write(lockedDoorBumpCooldown);
            w.Write(warpCooldown);
            w.Write(lastWarpExitDoor);
            w.Write(lastWarpExitImmunity);
            w.Write(LastTraversedSequenceStep);
            w.Write(doorSlamCooldown);
            w.Write(doorSlamTrapCount);
            w.Write(SlammedTrapDoorIndex);
            w.Write(SlammedTrapRemaining);
            w.Write(WarpSeq);
            w.Write(WarpExitFacing.X);
            w.Write(WarpExitFacing.Y);
            if (SanctuaryActive)
            {
                w.Write(SanctuaryPosition.X);
                w.Write(SanctuaryPosition.Y);
                w.Write(SanctuaryElevationY);
            }
            w.Write((byte)DecoyShardCount);
            for (int i = 0; i < DecoyShardCount; i++)
            {
                ref readonly var ds = ref decoyShards[i];
                w.Write(ds.Triggered);
                w.Write(ds.Position.X);
                w.Write(ds.Position.Y);
                w.Write(ds.ElevationY);
            }
            w.Write((byte)SequenceDoorCount);
            for (int i = 0; i < SequenceDoorCount; i++)
            {
                ref readonly var rec = ref sequenceDoors[i];
                w.Write(rec.DoorIndex);
                w.Write(rec.DestDoorIndex);
                w.Write(rec.RequiredStep);
                w.Write(rec.DestRoomId);
                byte flags = (byte)((rec.DestExitSign >= 0 ? 1 : 0) | (rec.Traversed ? 2 : 0));
                w.Write(flags);
            }
            w.Write((short)Math.Clamp(LobbyDecoyUnitId, -1, short.MaxValue));
        }

        internal void Read(BinaryReader r)
        {
            byte phaseRaw = r.ReadByte();
            if (phaseRaw > (byte)TohnoVoidTrialPhase.Failed)
                throw new InvalidDataException("Bad TohnoVoidTrial phase.");
            if (phaseRaw == (byte)TohnoVoidTrialPhase.Inactive)
            {
                Reset();
                return;
            }

            float elapsed = r.ReadSingle();
            float dur = r.ReadSingle();
            float rx = r.ReadSingle();
            float ry = r.ReadSingle();
            float exitR = r.ReadSingle();
            byte wpCount = r.ReadByte();
            byte furthest = r.ReadByte();
            sbyte keyWp = r.ReadSByte();
            if (!float.IsFinite(elapsed) || elapsed < 0f || elapsed > 600f
                || !float.IsFinite(dur) || dur <= 0f || dur > 600f
                || !float.IsFinite(rx) || !float.IsFinite(ry)
                || !float.IsFinite(exitR) || exitR < 10f || exitR > 2000f
                || wpCount > MaxWaypoints
                || (wpCount > 0 && furthest >= wpCount)
                || keyWp < -1 || (wpCount > 0 && keyWp >= wpCount))
                throw new InvalidDataException("Bad TohnoVoidTrial state.");

            Phase = (TohnoVoidTrialPhase)phaseRaw;
            Elapsed = elapsed;
            Duration = dur;
            ReturnPosition = new Vector2(rx, ry);
            ExitRadius = exitR;
            WaypointCount = wpCount;
            FurthestWaypointIndex = furthest;
            KeyWaypointIndex = keyWp;
            for (int i = 0; i < wpCount; i++)
            {
                float wx = r.ReadSingle();
                float wy = r.ReadSingle();
                if (!float.IsFinite(wx) || !float.IsFinite(wy))
                    throw new InvalidDataException("Bad TohnoVoidTrial waypoint.");
                waypoints[i] = new Vector2(wx, wy);
            }

            phantomSystem.Read(r);
            byte fdCount = r.ReadByte();
            if (fdCount > MaxFakeDoors)
                throw new InvalidDataException("Bad TohnoVoidTrial fake door count.");
            FakeDoorCount = fdCount;
            for (int i = 0; i < fdCount; i++)
            {
                bool trig = r.ReadBoolean();
                float dx = r.ReadSingle(), dy = r.ReadSingle(), elev = r.ReadSingle(), yaw = r.ReadSingle();
                if (!float.IsFinite(dx) || !float.IsFinite(dy) || !float.IsFinite(elev) || !float.IsFinite(yaw))
                    throw new InvalidDataException("Bad TohnoVoidTrial fake door.");
                fakeDoors[i] = new VoidFakeDoor
                {
                    Triggered = trig,
                    Position = new Vector2(dx, dy),
                    ElevationY = elev,
                    FacingYawDeg = yaw,
                };
            }

            byte shCol = r.ReadByte();
            byte shCount = r.ReadByte();
            if (shCount > MaxMemoryShards || shCol > MaxMemoryShards)
                throw new InvalidDataException("Bad TohnoVoidTrial shard count.");
            ShardsCollectedThisTrial = shCol;
            ShardCount = shCount;
            for (int i = 0; i < shCount; i++)
            {
                bool col = r.ReadBoolean();
                float sx = r.ReadSingle(), sy = r.ReadSingle(), elev = r.ReadSingle();
                if (!float.IsFinite(sx) || !float.IsFinite(sy) || !float.IsFinite(elev))
                    throw new InvalidDataException("Bad TohnoVoidTrial shard.");
                shards[i] = new VoidShard
                {
                    Collected = col,
                    Position = new Vector2(sx, sy),
                    ElevationY = elev,
                };
            }

            bool keyCol = r.ReadBoolean();
            float kx = r.ReadSingle(), ky = r.ReadSingle(), kelev = r.ReadSingle();
            float lockNotice = r.ReadSingle();
            if (!float.IsFinite(kx) || !float.IsFinite(ky) || !float.IsFinite(kelev)
                || !float.IsFinite(lockNotice) || lockNotice < 0f || lockNotice > 30f)
                throw new InvalidDataException("Bad TohnoVoidTrial key state.");
            KeyCollected = keyCol;
            KeyPosition = new Vector2(kx, ky);
            KeyElevationY = kelev;
            ExitLockedNoticeRemaining = lockNotice;

            guideEchoes.Read(r);
            stalker.Read(r);
            squashStalker.Read(r);
            nextbot.Read(r);
            byte stanceFlags = r.ReadByte();
            bool escActive = (stanceFlags & 128) != 0;
            float escRem = 0f, escDur = 0f;
            if (escActive)
            {
                escRem = r.ReadSingle();
                escDur = r.ReadSingle();
                if (!float.IsFinite(escRem) || escRem < 0f || escRem > 120f
                    || !float.IsFinite(escDur) || escDur <= 0f || escDur > 120f)
                    throw new InvalidDataException("Bad TohnoVoidTrial escape countdown.");
            }
            float stam = r.ReadSingle(), sRegen = r.ReadSingle(), unlockProg = r.ReadSingle();
            float lockCd = r.ReadSingle(), wCd = r.ReadSingle();
            sbyte exitImmDoor = r.ReadSByte();
            float exitImmRem = r.ReadSingle();
            sbyte lastSeqStep = r.ReadSByte();
            float slamCd = r.ReadSingle();
            byte slamCnt = r.ReadByte();
            sbyte slamDoor = r.ReadSByte();
            float slamRem = r.ReadSingle();
            ushort wSeq = r.ReadUInt16();
            float wfx = r.ReadSingle(), wfy = r.ReadSingle();
            if (!float.IsFinite(stam) || stam < 0f || stam > SprintMaxStamina + 0.5f
                || !float.IsFinite(sRegen) || sRegen < 0f || sRegen > 10f
                || !float.IsFinite(unlockProg) || unlockProg < 0f || unlockProg > ExitUnlockDuration + 0.5f
                || !float.IsFinite(lockCd) || lockCd < 0f || lockCd > 10f
                || !float.IsFinite(wCd) || wCd < 0f || wCd > 20f
                || exitImmDoor < -1 || exitImmDoor >= MapNavGrid.MansionDoors.Length
                || !float.IsFinite(exitImmRem) || exitImmRem < 0f || exitImmRem > 20f
                || lastSeqStep < -1 || lastSeqStep >= MaxSequenceDoors
                || !float.IsFinite(slamCd) || slamCd < 0f || slamCd > 30f
                || slamDoor < -1 || slamDoor >= MapNavGrid.MansionDoors.Length
                || !float.IsFinite(slamRem) || slamRem < 0f || slamRem > 20f
                || !float.IsFinite(wfx) || !float.IsFinite(wfy))
                throw new InvalidDataException("Bad TohnoVoidTrial survival state.");
            crouchRequested = (stanceFlags & 1) != 0;
            sprintRequested = (stanceFlags & 2) != 0;
            IsCrouching = (stanceFlags & 4) != 0;
            IsSprinting = (stanceFlags & 8) != 0;
            sprintExhausted = (stanceFlags & 16) != 0;
            SanctuaryActive = (stanceFlags & 32) != 0;
            exitUnlockCuePlayed = (stanceFlags & 64) != 0;
            EscapeCountdownActive = escActive;
            EscapeRemaining = escRem;
            EscapeDuration = escDur;
            SprintStamina = stam;
            sprintRegenDelay = sRegen;
            ExitUnlockProgress = unlockProg;
            lockedDoorBumpCooldown = lockCd;
            warpCooldown = wCd;
            lastWarpExitDoor = exitImmDoor;
            lastWarpExitImmunity = exitImmRem;
            LastTraversedSequenceStep = lastSeqStep;
            doorSlamCooldown = slamCd;
            doorSlamTrapCount = slamCnt;
            SlammedTrapDoorIndex = slamDoor;
            SlammedTrapRemaining = slamRem;
            WarpSeq = wSeq;
            WarpExitFacing = new Vector2(wfx, wfy);
            if (SanctuaryActive)
            {
                float snx = r.ReadSingle(), sny = r.ReadSingle(), sne = r.ReadSingle();
                if (!float.IsFinite(snx) || !float.IsFinite(sny) || !float.IsFinite(sne))
                    throw new InvalidDataException("Bad TohnoVoidTrial sanctuary.");
                SanctuaryPosition = new Vector2(snx, sny);
                SanctuaryElevationY = sne;
            }
            else
            {
                SanctuaryPosition = Vector2.Zero;
                SanctuaryElevationY = 0f;
            }
            byte decCnt = r.ReadByte();
            if (decCnt > MaxDecoyShards) throw new InvalidDataException("Bad TohnoVoidTrial decoy count.");
            DecoyShardCount = decCnt;
            for (int i = 0; i < decCnt; i++)
            {
                bool trig = r.ReadBoolean();
                float dx = r.ReadSingle(), dy = r.ReadSingle(), de = r.ReadSingle();
                if (!float.IsFinite(dx) || !float.IsFinite(dy) || !float.IsFinite(de))
                    throw new InvalidDataException("Bad TohnoVoidTrial decoy shard.");
                decoyShards[i] = new VoidDecoyShard { Triggered = trig, Position = new Vector2(dx, dy), ElevationY = de };
            }
            byte seqCnt = r.ReadByte();
            if (seqCnt > MaxSequenceDoors) throw new InvalidDataException("Bad TohnoVoidTrial sequence door count.");
            SequenceDoorCount = seqCnt;
            if (LastTraversedSequenceStep >= seqCnt)
                throw new InvalidDataException("Bad TohnoVoidTrial last traversed sequence step.");
            for (int i = 0; i < seqCnt; i++)
            {
                byte doorIdx = r.ReadByte();
                byte destIdx = r.ReadByte();
                sbyte reqStep = r.ReadSByte();
                byte destRoom = r.ReadByte();
                byte flags = r.ReadByte();
                if (doorIdx >= MapNavGrid.MansionDoors.Length
                    || destIdx >= MapNavGrid.MansionDoors.Length
                    || reqStep < -1 || reqStep >= seqCnt
                    || destRoom >= MapNavGrid.MansionRoomCount)
                    throw new InvalidDataException("Bad TohnoVoidTrial sequence door.");
                sequenceDoors[i] = new TohnoVoidMansionData.SequenceDoorRecord
                {
                    DoorIndex = doorIdx,
                    DestDoorIndex = destIdx,
                    DestExitSign = (flags & 1) != 0 ? (sbyte)1 : (sbyte)-1,
                    RequiredStep = reqStep,
                    DestRoomId = destRoom,
                    Traversed = (flags & 2) != 0,
                };
            }
            short decoyId = r.ReadInt16();
            if (decoyId < -1)
                throw new InvalidDataException("Bad TohnoVoidTrial lobby decoy state.");
            LobbyDecoyUnitId = decoyId;
        }

        void SpawnLobbyDecoy(Simulation sim, Unit caster)
        {
            DespawnLobbyDecoy(sim, out _, out _, out _);
            var decoy = sim.SpawnOrReuseCompanion(caster, UnitKind.Decoy, Loadouts.HeroDecoy, caster.MaxHealth, caster.CurrentMoveSpeed);
            if (decoy == null)
            {
                LobbyDecoyUnitId = -1;
                return;
            }
            decoy.MaxHealth = caster.MaxHealth;
            decoy.Health = MathF.Max(1f, caster.Health);
            decoy.MoveSpeed = caster.CurrentMoveSpeed;
            var spawnPos = sim.ComputeDuelLobbySpawn(caster);
            MasterCore.SnapUnit(sim, decoy, spawnPos);
            var towardSeal = MapNavGrid.DuelLobbySealCenter(caster.Team) - spawnPos;
            Simulation.Face(decoy, towardSeal.LengthSquared() > 1f ? towardSeal : new Vector2(caster.Team == 1 ? -1f : 1f, 0f), instant: true);
            LobbyDecoyUnitId = decoy.Id;
        }

        internal void EnsureBaseDecoy(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || !IsActive || sim.Rounds.Duel.IsActive)
                return;
            if (LobbyDecoyUnitId >= 0 && sim.GetUnit(LobbyDecoyUnitId) is Unit existing && existing.IsAlive
                && !DuelState.IsInTeamLobby(existing.Team, existing.Position))
                return;

            DespawnLobbyDecoy(sim, out _, out _, out _);
            var decoy = sim.SpawnOrReuseCompanion(caster, UnitKind.Decoy, Loadouts.HeroDecoy, caster.MaxHealth, caster.CurrentMoveSpeed);
            if (decoy == null)
            {
                LobbyDecoyUnitId = -1;
                return;
            }
            decoy.MaxHealth = caster.MaxHealth;
            decoy.Health = MathF.Max(1f, caster.Health);
            decoy.MoveSpeed = caster.CurrentMoveSpeed;
            var spawnPos = sim.ComputeTeamBaseSpawn(caster);
            MasterCore.SnapUnit(sim, decoy, spawnPos);
            var towardMid = -spawnPos;
            Simulation.Face(decoy, towardMid.LengthSquared() > 1f ? towardMid : new Vector2(caster.Team == 1 ? -1f : 1f, 0f), instant: true);
            LobbyDecoyUnitId = decoy.Id;
        }

        void StepLobbyDecoy(Simulation sim, Unit caster)
        {
            var decoy = sim.GetUnit(LobbyDecoyUnitId);
            if (decoy == null || !decoy.IsAlive)
            {
                LobbyDecoyUnitId = -1;
                return;
            }
            if (!sim.Rounds.Duel.IsActive && !sim.Rounds.Enabled)
            {
                DespawnLobbyDecoy(sim, out _, out _, out _);
                return;
            }
            decoy.MaxHealth = caster.MaxHealth;
            decoy.Health = MathF.Max(1f, MathF.Min(decoy.Health, caster.MaxHealth));
            decoy.MoveSpeed = caster.CurrentMoveSpeed;
        }

        void DespawnLobbyDecoy(Simulation sim, out bool hadPos, out Vector2 lastPos, out Vector2 lastFacing)
        {
            hadPos = false;
            lastPos = Vector2.Zero;
            lastFacing = Vector2.UnitX;
            if (LobbyDecoyUnitId < 0 || sim == null)
            {
                LobbyDecoyUnitId = -1;
                return;
            }
            var decoy = sim.GetUnit(LobbyDecoyUnitId);
            if (decoy != null)
            {
                if (decoy.IsAlive && (!sim.Rounds.Duel.IsActive || DuelState.IsInTeamLobby(decoy.Team, decoy.Position)))
                {
                    hadPos = true;
                    lastPos = decoy.Position;
                    lastFacing = decoy.Facing;
                }
                decoy.Dash = null;
                decoy.MoveTarget = null;
                decoy.moveWaypoints.Clear();
                decoy.Knockback = null;
                decoy.Casting = null;
                decoy.Health = 0f;
            }
            LobbyDecoyUnitId = -1;
        }
    }
}
