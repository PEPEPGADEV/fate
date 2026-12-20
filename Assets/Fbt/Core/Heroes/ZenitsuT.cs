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
        public float ClosePassSlowPercent { get; }
        public float ClosePassSlowDuration { get; }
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
            var values = Kv1.Block(HeroData.Ability("zenitsu_t"), "AbilityValues");
            float V(string key) => Kv1.Float(values, key);
            CloseRange = V("close_range"); MinPasses = (int)V("min_close_passes"); MaxPasses = (int)V("max_close_passes");
            closeFinalDamage = V("close_finisher_damage_multiplier"); passStun = V("close_pass_stun_duration");
            ClosePassSlowPercent = Kv1.Float(values, "close_pass_slow_pct", 70f);
            ClosePassSlowDuration = Kv1.Float(values, "close_pass_slow_duration", 0.6f);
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
        public static ZenitsuT Of(Unit caster) => caster?.FindAbility<ZenitsuT>();
        public float CloseFinalDamageMultiplier => closeFinalDamage;

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = ZenitsuTalents.HasTempestWrath(caster)
                ? Math.Max(0f, Cooldown - ZenitsuTalents.TempestRTCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }

        public float FinalDamageBonus(Unit caster) =>
            ZenitsuTalents.HasTempestWrath(caster) ? ZenitsuTalents.TempestFinalDamageBonus : 0f;

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => CastRange;
        public override float AreaHint => AftershockRadius;
        protected internal override bool CanCast(Simulation sim, Unit caster) => !Sequencing;
        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) => caster.Casting == this
            || (sim.CanHitEnemy(caster, target.Unit, isDirect: true) && sim.IsVisibleTo(target.Unit, caster));
        protected override bool ProtectedDash(DashState dash) => ChargeProgress * CastTime >= ChargedTime - 1e-4f;
        internal override bool IsDirectDashHitFor(DashState dash, int targetId) => DirectTargetId == targetId;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            LastPulseTick = -1;
            base.OnCastStart(sim, caster);
            float max = CastTimeFor(caster);
            float pulseStart = PulseStart * ZenitsuTalents.ChargeScale(caster);
            nextPulse = Math.Max(pulseStart, max - caster.CastRemaining);
        }

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            hits.Clear();
            ChargeProgress = progress; level = dash.Level; TargetId = target.Unit?.Id ?? -1;
            var victim = sim.GetUnit(TargetId);
            if (Lost(sim, caster, victim)) return;
            LastReleaseTick = sim.Tick;
            center = sim.SeenPosition(caster, victim);
            close = Vector2.Distance(caster.Position, center) <= CloseRange;
            if (close)
            {
                LastOpeningTick = sim.Tick; OpeningPosition = caster.Position;
                Simulation.Face(caster, Aim(caster.Position, center, caster.Facing, out _), instant: true);
                if (!sim.IsDirectOnlyFrom(victim, caster.Team))
                {
                    float openDealt = Damage(sim, caster, victim, InitialDamage);
                    if (sim.WasHitCountered(caster, victim, openDealt)) return;
                    ApplyCloseSlow(sim, caster, victim);
                }
                if (Lost(sim, caster, victim) || !caster.IsAlive || caster.IsStunned) return;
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
                speed = Simulation.RouteLength(caster.Position, points) / (points.Length * (0.2f - 0.1f * progress));
                StartRoute(sim, caster, points, speed, dash);
            }
        }

        void StartRoute(Simulation sim, Unit caster, Vector2[] points, float speed, DashParams p)
        {
            p.Duration = Simulation.RouteLength(caster.Position, points) / speed + Simulation.TickDt;
            p.TerrainMode = close ? DashTerrainMode.PassThroughAndSettle : ZenitsuTalents.DashTerrainModeFor(caster);
            sim.StartDash(caster, this, points, speed, p);
            if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(this))
                Cancel(sim, caster);
        }

        void StartFinal(Simulation sim, Unit caster)
        {
            var victim = sim.GetUnit(TargetId);
            if (victim == null || !victim.IsAlive) { Cancel(sim, caster); return; }
            var direction = Aim(caster.Position, center, caster.Facing, out _);
            float p = Math.Clamp((ChargeProgress * CastTime - ChargedTime) / (CastTime - ChargedTime), 0f, 1f);
            float speed = close ? minCloseSpeed + (finalSpeed - minCloseSpeed) * p
                : minFinalSpeed + (finalSpeed - minFinalSpeed) * ChargeProgress;
            Stage = ThunderDanceStage.Final; StageRemaining = 0f; caster.LockRemaining = 0f;
            var dash = DashParams.Default(radius);
            dash.Level = level; dash.FrontOnly = true; dash.Duration = FinalRange / speed + Simulation.TickDt;
            dash.TerrainMode = close ? DashTerrainMode.PassThroughAndSettle : ZenitsuTalents.DashTerrainModeFor(caster);
            sim.StartDash(caster, this, caster.Position + direction * FinalRange, speed, dash);
            if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(this))
                Cancel(sim, caster);
        }

        float Damage(Simulation sim, Unit caster, Unit victim, float multiplier, bool isDirect = false)
        {
            float raw = caster.Agility * multiplier;
            return ZenitsuTalents.DealsPureLightning(caster, ChargeProgress)
                ? sim.ApplyDamage(caster, victim, raw, isDirect: isDirect)
                : sim.ApplyMagicalDamage(caster, victim, raw, isDirect: isDirect);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            bool magical = !ZenitsuTalents.DealsPureLightning(caster, ChargeProgress);
            if (Stage == ThunderDanceStage.Passes)
                return sim.EstimateHitDamage(caster, target, caster.Agility * InitialDamage, magical: magical);
            if (Stage != ThunderDanceStage.Final) return 0f;
            float mult = (close ? closeFinalDamage : minDistantDamage + (distantDamage - minDistantDamage) * ChargeProgress)
                + FinalDamageBonus(caster);
            return sim.EstimateHitDamage(caster, target, caster.Agility * mult, magical: magical);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage == ThunderDanceStage.Passes)
            {
                float passDealt = Damage(sim, caster, target, InitialDamage);
                if (sim.WasHitCountered(caster, target, passDealt)) return;
                if (passStun > 0f) sim.ApplyModifier<StunModifier>(target, caster, passStun);
                ApplyCloseSlow(sim, caster, target);
                if (caster.Dash != null && !caster.Dash.Parried && CloseTargetLost(sim, caster)) Cancel(sim, caster);
                return;
            }
            if (Stage != ThunderDanceStage.Final) return;
            hits.Add(target.Id);
            bool direct = target.Id == TargetId;
            float mult = (close ? closeFinalDamage : minDistantDamage + (distantDamage - minDistantDamage) * ChargeProgress)
                + FinalDamageBonus(caster);
            bool pure = ZenitsuTalents.DealsPureLightning(caster, ChargeProgress);
            float dmg = caster.Agility * mult * (pure ? 1f : 1f - target.MagicResistance);
            float hpBefore = target.Health;
            float finalDealt = Damage(sim, caster, target, mult, isDirect: direct);
            if (sim.WasHitCountered(caster, target, finalDealt)) return;
            if (!sim.SurvivedHit(caster, target, hpBefore, dmg * caster.OutgoingDamageMultiplier)) return;
            float stun = close ? closeFinalStun : MaxStunDuration * ChargeProgress;
            if (stun > 0f) sim.ApplyModifier<StunModifier>(target, caster, stun, isDirect: direct);
            if (!sim.WasHitIntercepted(caster, target))
                ZenitsuD.Of(caster)?.MarkTarget(caster, target, ChargeProgress * CastTime);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            var victim = sim.GetUnit(TargetId);
            bool keepGoing = Stage == ThunderDanceStage.Approach
                ? victim != null && victim.IsAlive
                : Stage == ThunderDanceStage.Passes && ProtectedDash(dash) && !CloseTargetLost(sim, caster);
            if (reason == DashEnd.Completed && !dash.Parried && caster.IsAlive && !caster.IsStunned && keepGoing)
            {
                if (Stage == ThunderDanceStage.Approach && sim.IsVisibleTo(victim, caster))
                    center = sim.SeenPosition(caster, victim);
                Stage = Stage == ThunderDanceStage.Passes ? ThunderDanceStage.CloseWindup : ThunderDanceStage.DistantWindup;
                StageRemaining = Stage == ThunderDanceStage.CloseWindup ? CloseWindupDuration : DistantWindupDuration;
                caster.LockRemaining = StageRemaining;
                FaceTarget(caster);
            }
            else
            {
                Stage = ThunderDanceStage.None; StageRemaining = 0f; caster.LockRemaining = 0f;
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);
            }
        }

        void ApplyCloseSlow(Simulation sim, Unit caster, Unit target)
        {
            if (target == null || !target.IsAlive || ClosePassSlowPercent <= 0f || ClosePassSlowDuration <= 0f)
                return;
            var slow = sim.ApplyModifier<ZenitsuCloseTSlowModifier>(target, caster, ClosePassSlowDuration);
            if (slow != null)
            {
                slow.SlowPercent = ClosePassSlowPercent;
                slow.TotalDuration = ClosePassSlowDuration;
            }
        }

        static bool Lost(Simulation sim, Unit caster, Unit target) =>
            !sim.CanHitEnemy(caster, target, isDirect: true) || !sim.IsVisibleTo(target, caster);
        bool CloseTargetLost(Simulation sim, Unit caster)
        {
            var t = sim.GetUnit(TargetId);
            if (!sim.CanHitEnemy(caster, t, isDirect: true)) return true;
            if (t.IsInvisible && !sim.HasTrueSightFor(t, caster)) return true;
            return Vector2.DistanceSquared(sim.SeenPosition(caster, t), center) >= BreakDistance * BreakDistance;
        }
        void FaceTarget(Unit caster) => Simulation.Face(caster,
            Aim(caster.Position, center, caster.Facing, out _), instant: true);

        internal void Step(Simulation sim, Unit caster, float dt)
        {
            if (caster.Casting == this && caster.IsAlive && !caster.IsStunned)
            {
                float max = CastTimeFor(caster);
                float charge = max - caster.CastRemaining + Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cast) * CastRateMultiplier(caster);
                while (charge + 1e-4f >= nextPulse && nextPulse < max - 1e-4f)
                {
                    nextPulse += PulseInterval;
                    LastPulseTick = sim.Tick;
                    var units = sim.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var victim = units[i];
                        if (!sim.CanHitEnemy(caster, victim, isDirect: false)
                            || Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, victim)) > PulseRadius * PulseRadius) continue;
                        float pulseDealt = sim.ApplyMagicalDamage(caster, victim, caster.Agility * PulseDamage);
                        if (sim.WasHitCountered(caster, victim, pulseDealt))
                        {
                            if (caster.Casting != this || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) break;
                            continue;
                        }
                        if (PulseStun > 0f) sim.ApplyModifier<StunModifier>(victim, caster, PulseStun);
                    }
                }
            }
            if (!Sequencing) return;
            if (!caster.IsAlive || caster.IsStunned || Stage == ThunderDanceStage.Passes && caster.Dash?.Parried != true && CloseTargetLost(sim, caster)
                || Preparing && sim.GetUnit(TargetId)?.IsAlive != true) { Cancel(sim, caster); return; }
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

        internal override bool BlocksOrder(Unit caster, Order order) => Sequencing;
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (subTick) Cancel(sim, caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => Cancel(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(sim, caster);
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
            Simulation.WriteTargetIds(w, hits);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (ThunderDanceStage)r.ReadByte(); StageRemaining = r.ReadSingle(); ChargeProgress = r.ReadSingle();
            TargetId = r.ReadInt32(); close = r.ReadBoolean(); level = r.ReadInt32();
            center = new Vector2(r.ReadSingle(), r.ReadSingle()); nextPulse = r.ReadSingle();
            LastOpeningTick = r.ReadInt64(); OpeningPosition = new Vector2(r.ReadSingle(), r.ReadSingle()); LastPulseTick = r.ReadInt64();
            LastReleaseTick = r.ReadInt64();
            Simulation.ReadTargetIds(r, sim, hits, forbidId: caster.Id, unique: true, strictLessThanUnitCount: true, errMsg: "Bad Zenitsu T hit target.");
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

    public sealed class ZenitsuCloseTSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 70f;
        public float TotalDuration { get; internal set; } = 0.6f;

        public static ZenitsuCloseTSlowModifier Of(Unit unit) => unit?.FindModifier<ZenitsuCloseTSlowModifier>();
        public override float MoveSpeedPercent => -SlowPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!(SlowPercent >= 0f && SlowPercent <= 100f) || !(TotalDuration >= 0f && TotalDuration <= 30f))
                throw new InvalidDataException("Bad Zenitsu T slow modifier.");
        }
    }
}
