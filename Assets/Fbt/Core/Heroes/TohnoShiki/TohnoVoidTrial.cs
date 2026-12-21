using System;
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
    /// Base state machine for Tohno Shiki's Round 8 special event:
    /// transports Tohno into an isolated pitch-black void (<see cref="MapNavGrid.ZoneVoid"/>)
    /// where a deterministic curving trail of footprints leads to the exit — completely invisible
    /// until Tohno activates his Mystic Eyes of Death Perception (<see cref="TohnoShikiCombo"/>).
    /// Replicated authoritatively through <see cref="TohnoShikiD"/> snapshots.
    /// </summary>
    public sealed class TohnoVoidTrial
    {
        public const int MaxWaypoints = 8;
        public const int DefaultWaypointCount = 7;
        public const float DefaultDuration = 40.0f;
        public const float FinishFadeDuration = 0.90f;
        public const float DefaultExitRadius = 155f;
        public const float StartRingRadius = 1080f;
        public const float ExitRingRadius = 1120f;
        public const float WaypointReachRadius = 210f;

        readonly Vector2[] waypoints = new Vector2[MaxWaypoints];

        public TohnoVoidTrialPhase Phase { get; internal set; }
        public float Elapsed { get; internal set; }
        public float Duration { get; internal set; } = DefaultDuration;
        public Vector2 ReturnPosition { get; internal set; }
        public float ExitRadius { get; internal set; } = DefaultExitRadius;
        public int WaypointCount { get; internal set; }
        public int FurthestWaypointIndex { get; internal set; }

        public bool IsActive => Phase != TohnoVoidTrialPhase.Inactive;
        public bool IsSearching => Phase == TohnoVoidTrialPhase.Searching;
        public bool HasSnapshotState => IsActive;
        public Vector2 StartPosition => WaypointCount > 0 ? waypoints[0] : MapNavGrid.VoidArenaCenter;
        public Vector2 ExitPosition => WaypointCount > 0 ? waypoints[WaypointCount - 1] : MapNavGrid.VoidArenaCenter;
        public float TimeRemaining => Phase == TohnoVoidTrialPhase.Searching
            ? MathF.Max(0f, Duration - Elapsed)
            : 0f;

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
            ownerD.Schizophrenia.Reset(sim: sim, caster: caster);
            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            caster.MoveTarget = null;
            caster.moveWaypoints.Clear();
            caster.ClearBufferedOrders();

            // Save return position if currently outside ZoneVoid.
            bool inVoidAlready = sim.Nav != null && sim.Nav.IsLoaded
                && sim.Nav.ZoneId(caster.Position.X, caster.Position.Y) == MapNavGrid.ZoneVoid;
            ReturnPosition = !inVoidAlready
                ? caster.Position
                : (sim.Rounds.Enabled ? sim.Rounds.SpawnOf(caster.Team) : Vector2.Zero);

            // Start in pitch darkness with glasses ON and Mystic Eyes ready (no cooldown) so the player must activate Eyes to see the trail.
            var combo = TohnoShikiCombo.Of(caster);
            if (combo != null)
            {
                combo.PutGlassesOn(sim, caster, startCooldown: false);
                combo.CooldownRemaining = 0f;
            }

            GenerateTrail(sim, caster);

            Phase = TohnoVoidTrialPhase.Searching;
            Elapsed = 0f;
            Duration = DefaultDuration;
            ExitRadius = DefaultExitRadius;
            FurthestWaypointIndex = 0;

            Vector2 spawn = waypoints[0];
            if (sim.Nav != null && sim.Nav.IsLoaded)
                spawn = sim.Nav.NearestFree(spawn, MapNavGrid.ZoneVoid);
            MasterCore.SnapUnit(sim, caster, spawn);
            var look = WaypointCount > 1 ? waypoints[1] - spawn : MapNavGrid.VoidArenaCenter - spawn;
            if (look.LengthSquared() > 1e-4f)
                Simulation.Face(caster, look, instant: true);

            ownerD.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidEnter, spawn);
            return true;
        }

        public void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, float dt)
        {
            if (!IsActive || sim == null || caster == null || !caster.IsAlive || dt <= 0f)
                return;

            // Keep caster safely inside the circular void arena even in flat tests without Nav loaded.
            var center = MapNavGrid.VoidArenaCenter;
            float maxR = MapNavGrid.VoidArenaWalkRadius - 64f;
            var rel = caster.Position - center;
            float relLenSq = rel.LengthSquared();
            if (relLenSq > maxR * maxR)
                caster.Position = center + Vector2.Normalize(rel) * maxR;

            Elapsed += dt;

            if (Phase == TohnoVoidTrialPhase.Searching)
            {
                // Track footprint progress for subtle UI/audio feedback.
                float reachSq = WaypointReachRadius * WaypointReachRadius;
                for (int i = FurthestWaypointIndex + 1; i < WaypointCount; i++)
                {
                    if (Vector2.DistanceSquared(caster.Position, waypoints[i]) <= reachSq)
                        FurthestWaypointIndex = i;
                }

                if (!sim.IsAuthority) return;

                if (Vector2.DistanceSquared(caster.Position, ExitPosition) <= ExitRadius * ExitRadius)
                {
                    Phase = TohnoVoidTrialPhase.Escaped;
                    Elapsed = 0f;
                    Duration = FinishFadeDuration;
                    FurthestWaypointIndex = Math.Max(0, WaypointCount - 1);
                    caster.MoveTarget = null;
                    caster.moveWaypoints.Clear();
                    caster.ClearBufferedOrders();
                    ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidEscape, ExitPosition);
                    return;
                }

                if (Elapsed >= Duration)
                {
                    Phase = TohnoVoidTrialPhase.Failed;
                    Elapsed = 0f;
                    Duration = FinishFadeDuration;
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
                Reset();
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

            Vector2 returnDest = ReturnPosition;
            Reset();

            if (sim.Rounds.Duel.IsActive)
            {
                sim.ReturnHeroToDuelLobbyFromVoid(caster);
                return;
            }

            if (sim.Nav != null && sim.Nav.IsLoaded)
                returnDest = sim.Nav.NearestFree(returnDest, MapNavGrid.ZoneArena);
            MasterCore.SnapUnit(sim, caster, returnDest);
        }

        void GenerateTrail(Simulation sim, Unit caster)
        {
            var center = MapNavGrid.VoidArenaCenter;
            float maxSafeR = MapNavGrid.VoidArenaWalkRadius - 190f;

            float startAngle = sim.Roll(caster, 821) * MathF.PI * 2f;
            float exitDelta = MathF.PI + (sim.Roll(caster, 822) * 2f - 1f) * 0.55f;
            float exitAngle = startAngle + exitDelta;
            float swaySign = sim.Roll(caster, 823) >= 0.5f ? 1f : -1f;
            float swayAmp1 = 360f + sim.Roll(caster, 824) * 220f;
            float swayAmp2 = 300f + sim.Roll(caster, 825) * 200f;

            Vector2 start = center + new Vector2(MathF.Cos(startAngle), MathF.Sin(startAngle)) * StartRingRadius;
            Vector2 exit = center + new Vector2(MathF.Cos(exitAngle), MathF.Sin(exitAngle)) * ExitRingRadius;

            Vector2 chord = exit - start;
            Vector2 fwd = chord.LengthSquared() > 1e-4f ? Vector2.Normalize(chord) : Vector2.UnitX;
            Vector2 perp = new Vector2(-fwd.Y, fwd.X) * swaySign;

            WaypointCount = DefaultWaypointCount;
            waypoints[0] = ClampInsideCircle(start, center, maxSafeR);
            waypoints[WaypointCount - 1] = ClampInsideCircle(exit, center, maxSafeR);

            // Smooth S-curve across the black void so following the footprints feels deliberate.
            for (int i = 1; i < WaypointCount - 1; i++)
            {
                float t = i / (float)(WaypointCount - 1);
                Vector2 basePt = Vector2.Lerp(start, exit, t);
                float sWave = MathF.Sin(t * MathF.PI * 2f) * swayAmp1 * MathF.Sin(t * MathF.PI)
                    + MathF.Sin(t * MathF.PI) * (swayAmp2 * 0.35f);
                Vector2 pt = basePt + perp * sWave;
                waypoints[i] = ClampInsideCircle(pt, center, maxSafeR);
            }
        }

        static Vector2 ClampInsideCircle(Vector2 pt, Vector2 center, float maxRadius)
        {
            var d = pt - center;
            float lenSq = d.LengthSquared();
            if (lenSq <= maxRadius * maxRadius) return pt;
            return center + Vector2.Normalize(d) * maxRadius;
        }

        public bool TryBuildViewState(Unit caster, TohnoShikiD ownerD, out VoidTrialViewState state)
        {
            if (!IsActive || caster == null || ownerD == null)
            {
                state = default;
                return false;
            }
            bool eyesOn = TohnoShikiCombo.IsActive(caster);
            int toggleSlot = ownerD.Evolution == TohnoEvolution.TrueTohno ? 3 : 4; // D (slot 3) or F (slot 4)
            state = new VoidTrialViewState(
                active: true,
                revealTrail: eyesOn || Phase == TohnoVoidTrialPhase.Escaped,
                escaped: Phase == TohnoVoidTrialPhase.Escaped,
                failed: Phase == TohnoVoidTrialPhase.Failed,
                arenaCenter: MapNavGrid.VoidArenaCenter,
                arenaRadius: MapNavGrid.VoidArenaWalkRadius,
                exitPosition: ExitPosition,
                exitRadius: ExitRadius,
                timeRemaining: TimeRemaining,
                duration: Duration,
                furthestWaypointIndex: FurthestWaypointIndex,
                waypointCount: WaypointCount,
                toggleSlotIndex: toggleSlot);
            return true;
        }

        public void Reset()
        {
            Phase = TohnoVoidTrialPhase.Inactive;
            Elapsed = 0f;
            Duration = DefaultDuration;
            ReturnPosition = Vector2.Zero;
            ExitRadius = DefaultExitRadius;
            WaypointCount = 0;
            FurthestWaypointIndex = 0;
            Array.Clear(waypoints, 0, waypoints.Length);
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
            for (int i = 0; i < WaypointCount; i++)
            {
                w.Write(waypoints[i].X);
                w.Write(waypoints[i].Y);
            }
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
            if (!float.IsFinite(elapsed) || elapsed < 0f || elapsed > 600f
                || !float.IsFinite(dur) || dur <= 0f || dur > 600f
                || !float.IsFinite(rx) || !float.IsFinite(ry)
                || !float.IsFinite(exitR) || exitR < 10f || exitR > 2000f
                || wpCount > MaxWaypoints
                || (wpCount > 0 && furthest >= wpCount))
                throw new InvalidDataException("Bad TohnoVoidTrial state.");

            Phase = (TohnoVoidTrialPhase)phaseRaw;
            Elapsed = elapsed;
            Duration = dur;
            ReturnPosition = new Vector2(rx, ry);
            ExitRadius = exitR;
            WaypointCount = wpCount;
            FurthestWaypointIndex = furthest;
            for (int i = 0; i < wpCount; i++)
            {
                float wx = r.ReadSingle();
                float wy = r.ReadSingle();
                if (!float.IsFinite(wx) || !float.IsFinite(wy))
                    throw new InvalidDataException("Bad TohnoVoidTrial waypoint.");
                waypoints[i] = new Vector2(wx, wy);
            }
        }
    }
}
