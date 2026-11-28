// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ThunderDanceStage : byte { None, Passes, Approach, DistantWindup, CloseWindup, Final }

    public sealed class ZenitsuT : ZenitsuChargedDash
    {
        public const float PassDistance = 1000f, PassRotation = MathF.PI / 12f;
        public const float MinSeriesDuration = 0.75f, SeriesDuration = 1.2f;
        public const float CloseWindupDuration = 0.7f, DistantWindupDuration = 0.5f, ImpactDistance = 150f;
        public float CastRange { get; }
        public float CloseRange { get; }
        public int MinPasses { get; }
        public int MaxPasses { get; }
        public int MaxApproachSegments { get; }
        public float BreakDistance { get; }
        public float FinalRange { get; }
        public float PulseStart { get; }
        public float PulseInterval { get; }
        public float PulseRadius { get; }
        public float PulseDamage { get; }
        public float PulseStun { get; }
        public float InitialDamage { get; }
        public float AftershockRadius { get; }
        public float ChargedTime { get; }
        public ThunderDanceStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public float ChargeProgress { get; private set; }
        public int TargetId { get; private set; } = -1;
        public long LastOpeningTick { get; private set; } = -1;
        public long LastReleaseTick { get; private set; } = -1;
        public long LastPulseTick { get; private set; } = -1;
        public Vector2 OpeningPosition { get; private set; }
        public IReadOnlyList<int> HitTargets => hits;
        public bool Sequencing => Stage != ThunderDanceStage.None;
        public bool Preparing => Stage == ThunderDanceStage.CloseWindup || Stage == ThunderDanceStage.DistantWindup;
        public bool Routed => Stage == ThunderDanceStage.Passes || Stage == ThunderDanceStage.Approach;
        public int MaxRoutePoints => Math.Max(MaxApproachSegments + 1, MaxPasses / 2 + 2);
        public int DirectTargetId => Stage == ThunderDanceStage.Final ? TargetId : -1;
        readonly float closeFinalDamage, passStun, closeFinalStun, arrivalRange, jumpDistance, zigzagRadius;
        readonly float minCloseSpeed, minFinalSpeed, finalSpeed, minDistantDamage, distantDamage;
        readonly float radius;
        Vector2 center;
        bool close;
        int level;
        float nextPulse;
        readonly List<int> hits = new List<int>();

        ZenitsuT() : base("zenitsu_t")
        {
            CastRange = Kv1.Float(HeroData.Ability("zenitsu_t"), "AbilityCastRange");
            float V(string key) => HeroData.Value("zenitsu_t", key);
            CloseRange = V("close_range"); MinPasses = (int)V("min_close_passes"); MaxPasses = (int)V("max_close_passes");
            closeFinalDamage = V("close_finisher_damage_multiplier"); passStun = V("close_pass_stun_duration");
            BreakDistance = V("close_pass_break_distance"); closeFinalStun = V("close_finisher_stun_duration");
            FinalRange = V("final_dash_range"); arrivalRange = V("zigzag_arrival_range");
            jumpDistance = V("zigzag_distance_per_jump"); MaxApproachSegments = (int)V("max_approach_segments");
            minCloseSpeed = V("min_close_finisher_dash_speed"); minFinalSpeed = V("min_final_dash_speed");
            finalSpeed = V("final_dash_speed"); minDistantDamage = V("min_distant_damage_multiplier");
            distantDamage = V("distant_damage_multiplier"); radius = V("hit_radius");
            PulseStart = V("charge_pulse_start"); PulseInterval = V("charge_pulse_interval");
            PulseRadius = V("charge_pulse_radius"); PulseDamage = V("charge_pulse_damage_multiplier");
            PulseStun = V("charge_pulse_stun_duration"); ChargedTime = V("charged_particle_time");
            InitialDamage = V("initial_damage_multiplier"); AftershockRadius = V("aftershock_radius"); zigzagRadius = V("zigzag_radius");
        }

        public static ZenitsuT FromData() => new ZenitsuT();
        public static ZenitsuT Of(Unit caster) => caster?.Loadout == Loadouts.Zenitsu ? (ZenitsuT)caster.Abilities[8] : null;
        public override bool RequiresUnitTarget => true;
        public override float RangeHint => CastRange;
        public override float AreaHint => AftershockRadius;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !Sequencing;
        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) => caster.Casting == this
            || target.Unit != null && target.Unit != caster && target.Unit.IsTargetable && !target.Unit.IsProtected
                && target.Unit.Team != caster.Team && sim.IsVisibleToTeam(target.Unit, caster.Team)
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= CastRange * CastRange;
        protected override bool ProtectedDash(DashState dash) => ChargeProgress * CastTime >= ChargedTime - 1e-4f;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            LastPulseTick = -1;
            base.OnCastStart(sim, caster);
            nextPulse = Math.Max(PulseStart, CastTime - caster.CastRemaining);
        }

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            hits.Clear();
            ChargeProgress = progress; level = dash.Level; TargetId = target.Unit?.Id ?? -1;
            var victim = sim.GetUnit(TargetId);
            if (Lost(caster, victim)) return;
            LastReleaseTick = sim.Tick;
            center = sim.SeenPosition(caster, victim);
            close = Vector2.Distance(caster.Position, center) <= CloseRange;
            if (close)
            {
                LastOpeningTick = sim.Tick; OpeningPosition = caster.Position;
                Simulation.Face(caster, Aim(caster.Position, center, caster.Facing, out _), instant: true);
                if (!victim.IsDirectOnly) Damage(sim, caster, victim, InitialDamage);
                if (Lost(caster, victim) || !caster.IsAlive || caster.IsStunned) return;
                int originalPasses = MinPasses + (int)MathF.Floor((MaxPasses - MinPasses) * progress + 1e-5f);
                var points = new Vector2[originalPasses / 2 + 2];
                var direction = Aim(caster.Position, center, caster.Facing, out _);
                for (int i = 0; i < points.Length; i++)
                {
                    float a = i * PassRotation;
                    var rotated = new Vector2(direction.X * MathF.Cos(a) - direction.Y * MathF.Sin(a),
                        direction.X * MathF.Sin(a) + direction.Y * MathF.Cos(a));
                    points[i] = center + rotated * (PassDistance / 2f * (i % 2 == 0 ? 1f : -1f));
                }
                float oldLength = Vector2.Distance(caster.Position, points[0])
                    + (originalPasses - 1) * PassDistance * (1f + MathF.Abs(MathF.Sin(PassRotation / 2f)));
                speed = oldLength / (MinSeriesDuration + (SeriesDuration - MinSeriesDuration) * progress) / 2f;
                Stage = ThunderDanceStage.Passes;
                dash.FrontOnly = false; dash.HitPerPathSegment = true;
                StartRoute(sim, caster, points, speed, dash);
            }
            else
            {
                float distance = Vector2.Distance(caster.Position, center);
                if (distance + ImpactDistance <= FinalRange) { StartFinal(sim, caster); return; }
                float approach = distance + ImpactDistance - arrivalRange;
                var direction = Aim(caster.Position, center, caster.Facing, out _);
                int jumps = Math.Min(MaxApproachSegments, Math.Max(1, (int)MathF.Ceiling(approach / jumpDistance)));
                var points = new Vector2[jumps + 1];
                var side = new Vector2(-direction.Y, direction.X) * zigzagRadius;
                for (int i = 0; i < jumps; i++) points[i] = caster.Position + direction * (approach * (i + 1) / points.Length)
                    + side * (i % 2 == 0 ? 1f : -1f);
                points[jumps] = caster.Position + direction * approach;
                Stage = ThunderDanceStage.Approach;
                dash.NoUnitHits = true;
                speed = RouteLength(caster.Position, points) / (points.Length * (0.2f - 0.1f * progress));
                StartRoute(sim, caster, points, speed, dash);
            }
        }

        static float RouteLength(Vector2 from, Vector2[] points)
        {
            float length = 0f;
            foreach (var p in points) { length += Vector2.Distance(from, p); from = p; }
            return length;
        }

        void StartRoute(Simulation sim, Unit caster, Vector2[] points, float speed, DashParams p)
        {
            p.Duration = RouteLength(caster.Position, points) / speed + Simulation.TickDt;
            sim.StartDash(caster, this, points, speed, p);
        }

        void StartFinal(Simulation sim, Unit caster)
        {
            var victim = sim.GetUnit(TargetId);
            if (Lost(caster, victim)) { Cancel(sim, caster); return; }
            var direction = Aim(caster.Position, sim.SeenPosition(caster, victim), caster.Facing, out _);
            float p = Math.Clamp((ChargeProgress * CastTime - ChargedTime) / (CastTime - ChargedTime), 0f, 1f);
            float speed = close ? minCloseSpeed + (finalSpeed - minCloseSpeed) * p
                : minFinalSpeed + (finalSpeed - minFinalSpeed) * ChargeProgress;
            Stage = ThunderDanceStage.Final; StageRemaining = 0f; caster.LockRemaining = 0f;
            var dash = DashParams.Default(radius);
            dash.Level = level; dash.Duration = FinalRange / speed + Simulation.TickDt;
            sim.StartDash(caster, this, caster.Position + direction * FinalRange, speed, dash);
        }

        void Damage(Simulation sim, Unit caster, Unit victim, float multiplier)
        {
            float raw = caster.Agility * multiplier;
            if (ChargeProgress >= 1f) sim.ApplyDamage(caster, victim, raw);
            else sim.ApplyMagicalDamage(caster, victim, raw);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage == ThunderDanceStage.Passes)
            {
                Damage(sim, caster, target, InitialDamage);
                sim.ApplyModifier<StunModifier>(target, caster, passStun);
                if (!caster.Dash.Parried && CloseTargetLost(sim, caster)) Cancel(sim, caster);
                return;
            }
            if (Stage != ThunderDanceStage.Final) return;
            hits.Add(target.Id);
            float mult = close ? closeFinalDamage : minDistantDamage + (distantDamage - minDistantDamage) * ChargeProgress;
            float dmg = caster.Agility * mult * (ChargeProgress >= 1f ? 1f : 1f - target.MagicResistance);
            Damage(sim, caster, target, mult);
            if (!sim.WouldSurvive(target, dmg * caster.OutgoingDamageMultiplier)) return;
            sim.ApplyModifier<StunModifier>(target, caster, close ? closeFinalStun : MaxStunDuration * ChargeProgress);
            ZenitsuD.Of(caster)?.MarkTarget(target, ChargeProgress * CastTime);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (reason == DashEnd.Completed && !dash.Parried && caster.IsAlive && !caster.IsStunned
                && (Stage == ThunderDanceStage.Approach || Stage == ThunderDanceStage.Passes && ProtectedDash(dash))
                && !Lost(caster, sim.GetUnit(TargetId)) && (Stage != ThunderDanceStage.Passes || !CloseTargetLost(sim, caster)))
            {
                Stage = Stage == ThunderDanceStage.Passes ? ThunderDanceStage.CloseWindup : ThunderDanceStage.DistantWindup;
                StageRemaining = Stage == ThunderDanceStage.CloseWindup ? CloseWindupDuration : DistantWindupDuration;
                caster.LockRemaining = StageRemaining;
                FaceTarget(sim, caster);
            }
            else
            {
                Stage = ThunderDanceStage.None; StageRemaining = 0f; caster.LockRemaining = 0f;
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);
            }
        }

        static bool Lost(Unit caster, Unit target) => target == null || !target.IsTargetable || target.IsProtected || target.Team == caster.Team;
        bool CloseTargetLost(Simulation sim, Unit caster) => Lost(caster, sim.GetUnit(TargetId))
            || Vector2.DistanceSquared(sim.GetUnit(TargetId).Position, center) >= BreakDistance * BreakDistance;
        void FaceTarget(Simulation sim, Unit caster) => Simulation.Face(caster,
            Aim(caster.Position, sim.SeenPosition(caster, sim.GetUnit(TargetId)), caster.Facing, out _), instant: true);

        internal void Step(Simulation sim, Unit caster, float dt)
        {
            if (caster.Casting == this && caster.IsAlive && !caster.IsStunned)
            {
                float charge = CastTime - caster.CastRemaining + dt * caster.ResourceGainMultiplier;
                while (charge + 1e-4f >= nextPulse && nextPulse < CastTime - 1e-4f)
                {
                    nextPulse += PulseInterval;
                    LastPulseTick = sim.Tick;
                    foreach (var victim in sim.Units)
                    {
                        if (!victim.IsTargetable || victim.IsProtected || victim.Team == caster.Team || victim.IsDirectOnly || victim.IsComboProtected
                            || Vector2.DistanceSquared(caster.Position, victim.Position) > PulseRadius * PulseRadius) continue;
                        sim.ApplyMagicalDamage(caster, victim, caster.Agility * PulseDamage);
                        sim.ApplyModifier<StunModifier>(victim, caster, PulseStun);
                    }
                }
            }
            if (!Sequencing) return;
            if (!caster.IsAlive || caster.IsStunned || Stage == ThunderDanceStage.Passes && caster.Dash?.Parried != true && CloseTargetLost(sim, caster)
                || Preparing && Lost(caster, sim.GetUnit(TargetId))) { Cancel(sim, caster); return; }
            if (!Preparing) return;
            StageRemaining = Math.Max(0f, StageRemaining - dt);
            if (StageRemaining > 1e-4f) return;
            StartFinal(sim, caster);
        }

        internal void Cancel(Simulation sim, Unit caster)
        {
            if (!Sequencing) return;
            Stage = ThunderDanceStage.None; StageRemaining = 0f; caster.LockRemaining = 0f;
            if (caster.Dash?.AbilityIndex == caster.abilities.IndexOf(this)) sim.EndDash(caster, DashEnd.Interrupted);
        }

        internal void Displace(Simulation sim, Unit caster, Ability source)
        {
            if (source != this) Cancel(sim, caster);
        }

        internal override bool BlocksOrder(Unit caster, Order order) => Sequencing;
        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (owner == unit && source != this) Cancel(sim, owner);
        }

        internal override bool HasSnapshotState => Stage != ThunderDanceStage.None || StageRemaining != 0f
            || ChargeProgress != 0f || TargetId != -1 || close || level != 0 || center != default || nextPulse != 0f
            || LastOpeningTick != -1 || OpeningPosition != default || LastPulseTick != -1 || LastReleaseTick != -1 || hits.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            Stage = ThunderDanceStage.None; StageRemaining = ChargeProgress = nextPulse = 0f;
            TargetId = -1; close = false; level = 0; center = OpeningPosition = default;
            LastOpeningTick = LastPulseTick = LastReleaseTick = -1; hits.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateState(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(ChargeProgress); w.Write(TargetId); w.Write(close); w.Write(level);
            w.Write(center.X); w.Write(center.Y); w.Write(nextPulse);
            w.Write(LastOpeningTick); w.Write(OpeningPosition.X); w.Write(OpeningPosition.Y); w.Write(LastPulseTick); w.Write(LastReleaseTick);
            w.Write(hits.Count); foreach (int id in hits) w.Write(id);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (ThunderDanceStage)r.ReadByte(); StageRemaining = r.ReadSingle(); ChargeProgress = r.ReadSingle();
            TargetId = r.ReadInt32(); close = r.ReadBoolean(); level = r.ReadInt32();
            center = new Vector2(r.ReadSingle(), r.ReadSingle()); nextPulse = r.ReadSingle();
            LastOpeningTick = r.ReadInt64(); OpeningPosition = new Vector2(r.ReadSingle(), r.ReadSingle()); LastPulseTick = r.ReadInt64();
            LastReleaseTick = r.ReadInt64();
            int count = r.ReadInt32(); hits.Clear();
            if (count < 0 || count >= sim.Units.Count) throw new InvalidDataException("Bad Zenitsu T hit count.");
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                if (id == caster.Id || sim.GetUnit(id) == null || hits.Contains(id)) throw new InvalidDataException("Bad Zenitsu T hit target.");
                hits.Add(id);
            }
            if (Stage > ThunderDanceStage.Final || !(StageRemaining >= 0f && StageRemaining <= CloseWindupDuration)
                || !(ChargeProgress >= 0f && ChargeProgress <= 1f) || level < 0 || level > 6
                || !Simulation.IsFinite(center) || !Simulation.IsFinite(OpeningPosition)
                || !(nextPulse >= 0f && nextPulse <= CastTime + PulseInterval)
                || TargetId != -1 && (TargetId == caster.Id || sim.GetUnit(TargetId) == null)
                || Sequencing && (TargetId < 0 || level < 1)
                || LastOpeningTick < -1 || LastOpeningTick > sim.Tick || LastPulseTick < -1 || LastPulseTick > sim.Tick
                || LastReleaseTick < -1 || LastReleaseTick > sim.Tick)
                throw new InvalidDataException("Bad Zenitsu T state.");
        }

        internal void ValidateState(Unit caster)
        {
            bool ownDash = caster.Dash?.AbilityIndex == caster.abilities.IndexOf(this);
            if ((Routed || Stage == ThunderDanceStage.Final) != ownDash
                || Sequencing && (!caster.IsAlive || caster.Casting != null)
                || Preparing && (StageRemaining <= 0f || caster.LockRemaining <= 0f)
                || ownDash && (caster.Dash.Params.HitPerPathSegment != (Stage == ThunderDanceStage.Passes)
                    || caster.Dash.Params.NoUnitHits != (Stage == ThunderDanceStage.Approach)))
                throw new InvalidDataException("Bad Zenitsu T sequence.");
        }
    }
}
