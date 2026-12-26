using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RyougiShikiGStage : byte
    {
        None = 0,
        Entry = 1,
        Preparing = 2,
        Striking = 3,
        Returning = 4,
    }

    /// <summary>
    /// Sandbox visual-prototype G combo for Ryougi Shiki (<c>ryougi_shiki_g</c> — «Граница Пустоты»):
    /// opens an isolated playable Reality Marble in <see cref="MapNavGrid.ZoneVoid"/>, transporting Ryougi and nearby
    /// enemies into the separate space while monumental Void Shiki prepares and unleashes a sky-cleaving strike in the
    /// background void, then returns survivors cleanly to their saved Fuyuki positions.
    /// No final damage/balance mechanics yet (visual showcase trigger).
    /// </summary>
    public sealed class RyougiShikiG : Ability
    {
        public const string Name = "ryougi_shiki_g";
        public const int MaxParticipants = 8;

        public float PullRadius { get; set; } = 1400f;
        public float EntryDuration { get; set; } = 0.55f;
        public float PrepareDuration { get; set; } = 6.85f;
        public float StrikeDuration { get; set; } = 2.00f;
        public float ReturnDuration { get; set; } = 0.75f;

        // Snapshot-serialized runtime state
        public RyougiShikiGStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public float TotalElapsed { get; private set; }
        public Vector2 CastOrigin { get; private set; }
        public Vector2 CasterReturnPos { get; private set; }
        public byte ParticipantCount { get; private set; }
        readonly int[] participantIds = new int[MaxParticipants];
        readonly Vector2[] participantReturnPos = new Vector2[MaxParticipants];

        public bool IsActive => Stage != RyougiShikiGStage.None;
        public bool IsInsideSpace => Stage == RyougiShikiGStage.Preparing
            || Stage == RyougiShikiGStage.Striking
            || Stage == RyougiShikiGStage.Returning;

        public float InsideDuration => PrepareDuration + StrikeDuration + ReturnDuration;
        public float InsideElapsed => MathF.Max(0f, TotalElapsed - EntryDuration);

        public float PrepareProgress01 => Stage switch
        {
            RyougiShikiGStage.Preparing => PrepareDuration > 1e-4f ? Math.Clamp(StageElapsed / PrepareDuration, 0f, 1f) : 1f,
            RyougiShikiGStage.Striking or RyougiShikiGStage.Returning => 1f,
            _ => 0f,
        };

        public float StrikeProgress01 => Stage switch
        {
            RyougiShikiGStage.Striking => StrikeDuration > 1e-4f ? Math.Clamp(StageElapsed / StrikeDuration, 0f, 1f) : 1f,
            RyougiShikiGStage.Returning => 1f,
            _ => 0f,
        };

        public float ReturnProgress01 => Stage == RyougiShikiGStage.Returning && ReturnDuration > 1e-4f
            ? Math.Clamp(StageElapsed / ReturnDuration, 0f, 1f)
            : 0f;

        public int GetParticipantId(int index) =>
            (uint)index < ParticipantCount ? participantIds[index] : -1;

        public bool ContainsParticipant(int unitId)
        {
            if (unitId < 0) return false;
            for (int i = 0; i < ParticipantCount; i++)
                if (participantIds[i] == unitId) return true;
            return false;
        }

        public static RyougiShikiG Of(Unit unit) => unit?.FindAbility<RyougiShikiG>();

        public static RyougiShikiG FromData()
        {
            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var v = kv != null ? Kv1.Block(kv, "AbilityValues") : null;
            return new RyougiShikiG
            {
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.22f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 14.0f)),
                PullRadius = Math.Max(200f, Kv1.Float(v, "pull_radius", 1400f)),
                EntryDuration = Math.Max(0.10f, Kv1.Float(v, "entry_duration", 0.55f)),
                PrepareDuration = Math.Max(1.00f, Kv1.Float(v, "prepare_duration", 6.85f)),
                StrikeDuration = Math.Max(0.50f, Kv1.Float(v, "strike_duration", 2.00f)),
                ReturnDuration = Math.Max(0.20f, Kv1.Float(v, "return_duration", 0.75f)),
            };
        }

        public override bool IsCombo => true;
        public override DamageKind DamageKind => DamageKind.None;
        public override bool AimOnHudClick => false;
        public override float RangeHint => PullRadius;
        internal override bool IgnoresStunDuringCast(Unit caster) => true;

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive || IsActive) return false;
            if (sim.Rounds.Enabled && (sim.Rounds.Duel.IsActive || sim.Rounds.TohnoMansionEvent.Active || sim.Rounds.PepsimanRace.IsActive))
                return false;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
                if (zone == MapNavGrid.ZoneSnow || zone == MapNavGrid.ZoneMansion || zone == MapNavGrid.ZoneVoid || MapNavGrid.IsDuelZone(zone))
                    return false;
            }
            if (IsAnyBoundaryActive(sim)) return false;
            return true;
        }

        public static bool IsAnyBoundaryActive(Simulation sim)
        {
            if (sim == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var g = Of(units[i]);
                if (g != null && g.IsActive) return true;
            }
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!CanCast(sim, caster)) return;

            Stage = RyougiShikiGStage.Entry;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CastOrigin = caster.Position;
            CasterReturnPos = caster.Position;
            ParticipantCount = 0;

            EmitCue(sim, caster, RyougiShikiCues.GBoundaryCast, caster.Position);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (!IsActive || sim == null || caster == null) return;

            if (!caster.IsAlive)
            {
                EndBoundary(sim, caster, teleportBack: true);
                return;
            }

            float dt = Simulation.TickDt * MathF.Max(0f, sim.GlobalTimeScale);
            StageElapsed += dt;
            TotalElapsed += dt;

            switch (Stage)
            {
                case RyougiShikiGStage.Entry:
                    if (StageElapsed >= EntryDuration)
                        EnterBoundarySpace(sim, caster);
                    break;

                case RyougiShikiGStage.Preparing:
                    if (StageElapsed >= PrepareDuration)
                    {
                        Stage = RyougiShikiGStage.Striking;
                        StageElapsed = 0f;
                        EmitCue(sim, caster, RyougiShikiCues.GBoundaryStrike, MapNavGrid.VoidArenaCenter);
                    }
                    break;

                case RyougiShikiGStage.Striking:
                    if (StageElapsed >= StrikeDuration)
                    {
                        Stage = RyougiShikiGStage.Returning;
                        StageElapsed = 0f;
                        EmitCue(sim, caster, RyougiShikiCues.GBoundaryReturn, MapNavGrid.VoidArenaCenter);
                    }
                    break;

                case RyougiShikiGStage.Returning:
                    if (StageElapsed >= ReturnDuration)
                        EndBoundary(sim, caster, teleportBack: true);
                    break;
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (IsActive)
                EndBoundary(sim, caster, teleportBack: true);
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (IsActive)
                EndBoundary(sim, caster, teleportBack: true);
        }

        internal override void ResetRoundUsage()
        {
            ResetSnapshotState();
        }

        void EnterBoundarySpace(Simulation sim, Unit caster)
        {
            CasterReturnPos = caster.Position;
            ParticipantCount = 0;

            float pullSq = PullRadius * PullRadius;
            var units = sim.Units;
            for (int i = 0; i < units.Count && ParticipantCount < MaxParticipants; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Id == caster.Id) continue;
                if (!caster.IsSkillOpponent(u)) continue;
                if (!u.IsHeroCombatant) continue;
                if (u.IsComboProtected || u.IsAnchored || u.IsTeleportLocked || u.IsHiddenByItem) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > pullSq) continue;
                if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    byte z = sim.Nav.ZoneId(u.Position.X, u.Position.Y);
                    if (z == MapNavGrid.ZoneSnow || z == MapNavGrid.ZoneMansion || z == MapNavGrid.ZoneVoid || MapNavGrid.IsDuelZone(z))
                        continue;
                }

                participantIds[ParticipantCount] = u.Id;
                participantReturnPos[ParticipantCount] = u.Position;
                ParticipantCount++;
            }

            Vector2 center = MapNavGrid.VoidArenaCenter;
            Vector2 casterSpot = ResolveVoidSpot(sim, center + new Vector2(0f, -340f));
            TeleportUnit(sim, caster, casterSpot, new Vector2(0f, 1f));

            for (int i = 0; i < ParticipantCount; i++)
            {
                var u = sim.GetUnit(participantIds[i]);
                if (u == null || !u.IsAlive) continue;
                float spread = ParticipantCount <= 1 ? 0f : (i - (ParticipantCount - 1) * 0.5f) * 260f;
                Vector2 spot = ResolveVoidSpot(sim, center + new Vector2(spread, 260f));
                TeleportUnit(sim, u, spot, new Vector2(0f, -1f));
            }

            Stage = RyougiShikiGStage.Preparing;
            StageElapsed = 0f;
            EmitCue(sim, caster, RyougiShikiCues.GBoundaryEnter, center);
        }

        void EndBoundary(Simulation sim, Unit caster, bool teleportBack)
        {
            if (teleportBack && IsInsideSpace)
            {
                if (caster != null && caster.IsAlive)
                    TeleportUnit(sim, caster, ResolveReturnSpot(sim, CasterReturnPos), caster.Facing);

                for (int i = 0; i < ParticipantCount; i++)
                {
                    var u = sim.GetUnit(participantIds[i]);
                    if (u != null && u.IsAlive)
                        TeleportUnit(sim, u, ResolveReturnSpot(sim, participantReturnPos[i]), u.Facing);
                }
            }

            ResetSnapshotState();
        }

        static Vector2 ResolveVoidSpot(Simulation sim, Vector2 desired)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.NearestFree(desired, MapNavGrid.ZoneVoid);
            return desired;
        }

        static Vector2 ResolveReturnSpot(Simulation sim, Vector2 saved)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.NearestFree(saved, MapNavGrid.ZoneArena);
            return saved;
        }

        static void TeleportUnit(Simulation sim, Unit unit, Vector2 dest, Vector2 facing)
        {
            if (unit.Casting != null)
                sim.CancelCast(unit, startCooldown: false);
            if (unit.Dash != null)
                sim.EndDash(unit, DashEnd.Interrupted);
            unit.Knockback = null;
            unit.MoveTarget = null;
            unit.ClearPendingCast();
            unit.SnapPosition(dest, sim.Tick);
            if (facing.LengthSquared() > 1e-4f)
                Simulation.Face(unit, Vector2.Normalize(facing), instant: true);
        }

        internal override bool HasSnapshotState => Stage != RyougiShikiGStage.None || ParticipantCount > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(TotalElapsed);
            w.Write(CastOrigin.X);
            w.Write(CastOrigin.Y);
            w.Write(CasterReturnPos.X);
            w.Write(CasterReturnPos.Y);
            w.Write(ParticipantCount);
            for (int i = 0; i < ParticipantCount; i++)
            {
                w.Write(participantIds[i]);
                w.Write(participantReturnPos[i].X);
                w.Write(participantReturnPos[i].Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawStage = r.ReadByte();
            if (rawStage > (byte)RyougiShikiGStage.Returning)
                throw new InvalidDataException("Bad RyougiShikiG stage.");
            Stage = (RyougiShikiGStage)rawStage;
            StageElapsed = r.ReadSingle();
            TotalElapsed = r.ReadSingle();
            CastOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            CasterReturnPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            byte count = r.ReadByte();
            if (count > MaxParticipants
                || !(StageElapsed >= 0f && StageElapsed <= 60f) || float.IsNaN(StageElapsed)
                || !(TotalElapsed >= 0f && TotalElapsed <= 60f) || float.IsNaN(TotalElapsed)
                || !Simulation.IsFinite(CastOrigin) || !Simulation.IsFinite(CasterReturnPos))
                throw new InvalidDataException("Bad RyougiShikiG state.");
            ParticipantCount = count;
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                var rp = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (id < 0 || !Simulation.IsFinite(rp))
                    throw new InvalidDataException("Bad RyougiShikiG participant.");
                participantIds[i] = id;
                participantReturnPos[i] = rp;
            }
            for (int i = count; i < MaxParticipants; i++)
            {
                participantIds[i] = -1;
                participantReturnPos[i] = default;
            }
        }

        internal override void ResetSnapshotState()
        {
            Stage = RyougiShikiGStage.None;
            StageElapsed = 0f;
            TotalElapsed = 0f;
            CastOrigin = default;
            CasterReturnPos = default;
            ParticipantCount = 0;
            for (int i = 0; i < MaxParticipants; i++)
            {
                participantIds[i] = -1;
                participantReturnPos[i] = default;
            }
        }
    }
}
