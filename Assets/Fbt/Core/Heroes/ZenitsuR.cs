using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ThunderLaunchStage : byte { None, Approach, Pause, Circle, Windup, Final }

    public sealed class ZenitsuR : ZenitsuChargedDash, IVectorBounceAbility
    {
        public const int CirclePoints = 8;
        public const float CircleDelay = 0.24f, CircleStep = 0.08f, WindupDuration = 0.48f;
        public const float FlightDuration = 1.6f, RiseDuration = 0.656f;
        public const float AirDuration = CircleDelay + CirclePoints * CircleStep + WindupDuration + 0.32f;
        public float KnockupCharge { get; }
        public float KnockupMinSpeed { get; }
        public float KnockupMaxSpeed { get; }
        public float StopDistance { get; }
        public float CircleRadius { get; }
        public float AirHeight { get; }
        public float FinalStun { get; }
        public ThunderLaunchStage Stage { get; private set; }
        public float StageRemaining { get; private set; }
        public int TargetId { get; private set; } = -1;
        public float AirRemaining { get; private set; }
        public bool OwnTarget { get; private set; }
        public long LastAirTick { get; private set; } = -1;
        public IReadOnlyList<int> HitTargets => hits;
        public bool Sequencing => Stage != ThunderLaunchStage.None;
        public float ChargeProgress { get; private set; }
        Vector2 origin, direction, targetPos;
        float airDuration, startHeight, arcA, arcScale;
        int level;
        readonly List<int> hits = new List<int>();

        ZenitsuR() : base("zenitsu_r_dash")
        {
            KnockupCharge = HeroData.Value("zenitsu_r_dash", "knockup_min_charge");
            KnockupMinSpeed = HeroData.Value("zenitsu_r_dash", "knockup_min_dash_speed");
            KnockupMaxSpeed = HeroData.Value("zenitsu_r_dash", "knockup_max_dash_speed");
            StopDistance = HeroData.Value("zenitsu_r_dash", "stop_distance");
            CircleRadius = HeroData.Value("zenitsu_r_dash", "circle_radius");
            AirHeight = HeroData.Value("zenitsu_r_dash", "air_height");
            FinalStun = HeroData.Value("zenitsu_r_dash", "final_hit_stun_duration");
            SolveArc();
        }

        public static ZenitsuR FromData() => new ZenitsuR();
        public static ZenitsuR Of(Unit caster) => caster?.FindAbility<ZenitsuR>();

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = ZenitsuTalents.HasTempestWrath(caster)
                ? Math.Max(0f, Cooldown - ZenitsuTalents.TempestRTCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }

        public float FinalDamageBonus(Unit caster) =>
            ZenitsuTalents.HasTempestWrath(caster) ? ZenitsuTalents.TempestFinalDamageBonus : 0f;

        public bool CanVectorCast(Unit caster) => true;
        public bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd) =>
            TryComputeVectorBounce(sim, caster, aimPoint, bounceAngle, out firstHit, out hitNormal, out secondEnd);
        protected internal override bool CanCast(Simulation sim, Unit caster) => !Sequencing && AirRemaining <= 0f;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;
        internal override bool BlocksOrder(Unit caster, Order order) => Sequencing;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) => TargetId == target.Id && OwnTarget;
        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) => Step(sim, caster, dt);
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (subTick) Cancel(sim, caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => Cancel(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            Cancel(sim, caster);
            AirRemaining = 0f;
            OwnTarget = false;
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(sim, caster);
        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            OwnTarget && TargetId == unit.Id && AirRemaining > 0f ? Height() : 0f;
        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (source == this) return;
            if (TargetId == unit.Id) OwnTarget = false;
            if (owner == unit && Sequencing) Cancel(sim, owner);
        }
        protected override bool ProtectedDash(DashState dash) => ChargeProgress * CastTime >= KnockupCharge - 1e-4f;

        float ChargedSpeed => KnockupMinSpeed + (KnockupMaxSpeed - KnockupMinSpeed)
            * Math.Clamp((ChargeProgress * CastTime - KnockupCharge) / (CastTime - KnockupCharge), 0f, 1f);

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            ChargeProgress = progress;
            hits.Clear();
            TargetId = -1;
            targetPos = default;
            level = dash.Level;
            origin = caster.Position;
            direction = caster.Facing;
            Stage = ThunderLaunchStage.Approach;
            if (ProtectedDash(null)) speed = ChargedSpeed;
            if (target.IsVector && TryComputeVectorBounce(sim, caster, target.Point, target.Angle, out var hit1, out _, out var end2))
            {
                var points = new[] { hit1, end2 };
                float routeLen = Simulation.RouteLength(origin, points);
                dash.Duration = (routeLen + dash.HitRadius + Simulation.HullRadius + StopDistance) / speed + Simulation.TickDt;
                sim.StartDash(caster, this, points, speed, dash);
            }
            else
            {
                dash.Duration = (Distance + dash.HitRadius + Simulation.HullRadius + StopDistance) / speed + Simulation.TickDt;
                sim.StartDash(caster, this, origin + direction * Distance, speed, dash);
            }
            if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(this))
                Cancel(sim, caster);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (Stage == ThunderLaunchStage.Circle || (Stage == ThunderLaunchStage.Approach && TargetId >= 0)) return 0f;
            float multiplier = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * ChargeProgress
                + (Stage == ThunderLaunchStage.Final ? FinalDamageBonus(caster) : 0f);
            return sim.EstimateHitDamage(caster, target, caster.Agility * multiplier, magical: !ZenitsuTalents.DealsPureLightning(caster, ChargeProgress));
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage == ThunderLaunchStage.Circle || (Stage == ThunderLaunchStage.Approach && TargetId >= 0)) return;
            hits.Add(target.Id);
            float multiplier = MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * ChargeProgress
                + (Stage == ThunderLaunchStage.Final ? FinalDamageBonus(caster) : 0f);
            float raw = caster.Agility * multiplier;
            bool pure = ZenitsuTalents.DealsPureLightning(caster, ChargeProgress);
            float damage = pure ? raw : raw * (1f - target.MagicResistance);
            bool launch = Stage == ThunderLaunchStage.Approach && ProtectedDash(caster.Dash) && !caster.Dash.Parried;
            float hpBefore = target.Health;
            float dealt = pure
                ? sim.ApplyDamage(caster, target, raw)
                : sim.ApplyMagicalDamage(caster, target, raw);
            // A counter that stunned him has already ended this dash and the whole skill with it.
            if (sim.WasHitCountered(caster, target, dealt) || caster.Dash == null) return;
            float finalDamage = damage * caster.OutgoingDamageMultiplier;
            if (!sim.SurvivedHit(caster, target, hpBefore, finalDamage))
            {
                if (launch && caster.Dash != null) LockApproachOvershoot(sim, caster, target);
                return;
            }
            if (launch && sim.CanDisplaceAfterHit(caster, target, hpBefore, finalDamage))
            {
                targetPos = sim.SeenPosition(caster, target);
                LockApproachOvershoot(sim, caster, target);
                startHeight = ZenitsuE.HeightOf(sim, target);
                ZenitsuE.Displace(sim, target);
                sim.EndDash(target, DashEnd.Interrupted);
                target.Knockback = null;
                target.MoveTarget = null;
                OwnTarget = true;
                airDuration = AirDuration + StopDistance / ChargedSpeed;
                AirRemaining = airDuration;
                LastAirTick = sim.Tick;
            }
            else
            {
                float stun = Stage == ThunderLaunchStage.Final ? FinalStun : MaxStunDuration * ChargeProgress;
                if (stun > 0f) sim.ApplyModifier<StunModifier>(target, caster, stun);
                if (!sim.WasHitIntercepted(caster, target))
                    ZenitsuD.Of(caster)?.MarkTarget(caster, target, ChargeProgress * CastTime);
            }
        }

        void LockApproachOvershoot(Simulation sim, Unit caster, Unit target)
        {
            TargetId = target.Id;
            var dash = caster.Dash;
            var legDir = dash.Waypoints != null
                ? Simulation.SafeDirection(caster.Position, dash.Destination, caster.Facing, out _)
                : direction;
            var legOrigin = dash.Waypoints != null && dash.WaypointIndex > 0
                ? dash.Waypoints[dash.WaypointIndex - 1]
                : origin;
            float along = Vector2.Dot(sim.SeenPosition(caster, target) - legOrigin, legDir) + StopDistance;
            if (dash.Waypoints != null)
            {
                along = Math.Max(along, Vector2.Dot(caster.Position - legOrigin, legDir));
                dash.Waypoints = null;
                dash.WaypointIndex = 0;
            }
            dash.Destination = legOrigin + legDir * along;
            dash.Arrived = false;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned)
            {
                Cancel(sim, caster);
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);
                return;
            }
            if (Stage == ThunderLaunchStage.Approach && !dash.Parried && OwnTarget && sim.GetUnit(TargetId)?.IsTargetable == true)
            {
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, DashEnd.Interrupted);
                Stage = ThunderLaunchStage.Pause;
                StageRemaining = CircleDelay;
                caster.LockRemaining = CircleDelay;
                FaceTarget(caster);
            }
            else if (Stage == ThunderLaunchStage.Circle)
            {
                Stage = ThunderLaunchStage.Windup;
                StageRemaining = WindupDuration;
                caster.LockRemaining = WindupDuration;
                FaceTarget(caster);
            }
            else
            {
                Stage = ThunderLaunchStage.None;
                caster.LockRemaining = 0f;
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason);
            }
        }

        internal void Step(Simulation sim, Unit caster, float dt)
        {
            if (AirRemaining > 0f)
            {
                AirRemaining = Math.Max(0f, AirRemaining - dt);
                var airVictim = sim.GetUnit(TargetId);
                if (AirRemaining <= 1e-4f || airVictim?.IsTargetable != true
                    || (OwnTarget && Vector2.DistanceSquared(airVictim.Position, targetPos) > 300f * 300f))
                { AirRemaining = 0f; OwnTarget = false; }
            }
            if (!Sequencing) return;
            if (!caster.IsAlive || caster.IsStunned || (Stage != ThunderLaunchStage.Approach && Stage != ThunderLaunchStage.Final
                && TargetId >= 0 && sim.GetUnit(TargetId)?.IsAlive != true))
            { Cancel(sim, caster); return; }
            if (Stage != ThunderLaunchStage.Pause && Stage != ThunderLaunchStage.Windup) return;
            FaceTarget(caster);
            StageRemaining = Math.Max(0f, StageRemaining - dt);
            if (StageRemaining > 1e-4f) return;
            StageRemaining = 0f;
            var center = targetPos;
            var p = DashParams.Default(HeroData.Value("zenitsu_r_dash", "hit_radius"));
            p.Level = level;
            p.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            if (Stage == ThunderLaunchStage.Pause)
            {
                var from = caster.Position;
                float angle = MathF.Atan2(from.Y - center.Y, from.X - center.X);
                var points = new Vector2[CirclePoints];
                for (int i = 0; i < CirclePoints - 1; i++)
                {
                    float a = angle + 2f * MathF.PI * (i + 1) / CirclePoints;
                    points[i] = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * CircleRadius;
                }
                points[CirclePoints - 1] = from;
                Stage = ThunderLaunchStage.Circle;
                p.NoUnitHits = true;
                float speed = 2f * CircleRadius * MathF.Sin(MathF.PI / CirclePoints) / CircleStep;
                p.Duration = Simulation.RouteLength(from, points) / speed + Simulation.TickDt;
                sim.StartDash(caster, this, points, speed, p);
            }
            else
            {
                Stage = ThunderLaunchStage.Final;
                var destination = center + caster.Facing * StopDistance;
                p.FrontOnly = true;
                p.TerrainMode = ZenitsuTalents.DashTerrainModeFor(caster);
                p.Duration = Vector2.Distance(caster.Position, destination) / ChargedSpeed + Simulation.TickDt;
                sim.StartDash(caster, this, destination, ChargedSpeed, p);
            }
            if (caster.Dash == null || caster.Dash.AbilityIndex != caster.abilities.IndexOf(this))
                Cancel(sim, caster);
        }

        void FaceTarget(Unit caster) => Simulation.Face(caster,
            Aim(caster.Position, targetPos, caster.Facing, out _), instant: true);

        internal void Cancel(Simulation sim, Unit caster)
        {
            if (!Sequencing) return;
            Stage = ThunderLaunchStage.None;
            StageRemaining = 0f;
            caster.LockRemaining = 0f;
            if (caster.Dash?.AbilityIndex == caster.abilities.IndexOf(this)) sim.EndDash(caster, DashEnd.Interrupted);
        }

        // Quadratic air drag: solve both halves for the authored apex and landing time.
        void SolveArc()
        {
            double low = 0d, high = Math.PI / (2d * RiseDuration), fall = FlightDuration - RiseDuration;
            for (int i = 0; i < 50; i++)
            {
                double a = (low + high) / 2d;
                if (Math.Cosh(a * fall) * Math.Cos(a * RiseDuration) > 1d) low = a;
                else high = a;
            }
            arcA = (float)((low + high) / 2d);
            arcScale = (float)(AirHeight / Math.Log(Math.Cosh(arcA * fall)));
        }

        float Height()
        {
            float t = Math.Clamp(airDuration - AirRemaining, 0f, FlightDuration);
            double h = t < RiseDuration
                ? arcScale * Math.Log(Math.Cos(arcA * (RiseDuration - t)) / Math.Cos(arcA * RiseDuration))
                : AirHeight - arcScale * Math.Log(Math.Cosh(arcA * (t - RiseDuration)));
            return Math.Max(0f, (float)h) + startHeight * (1f - t / FlightDuration);
        }

        internal override bool HasSnapshotState => Stage != ThunderLaunchStage.None || StageRemaining != 0f
            || TargetId != -1 || OwnTarget || AirRemaining != 0f || airDuration != 0f || startHeight != 0f
            || ChargeProgress != 0f || level != 0 || origin != default || direction != default || targetPos != default
            || LastAirTick != -1 || hits.Count != 0;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            Stage = ThunderLaunchStage.None; StageRemaining = AirRemaining = airDuration = startHeight = ChargeProgress = 0f;
            TargetId = -1; OwnTarget = false; level = 0; origin = direction = targetPos = default; LastAirTick = -1; hits.Clear();
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateState(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(TargetId); w.Write(OwnTarget);
            w.Write(AirRemaining); w.Write(airDuration); w.Write(startHeight); w.Write(ChargeProgress); w.Write(level);
            w.Write(origin.X); w.Write(origin.Y); w.Write(direction.X); w.Write(direction.Y);
            w.Write(targetPos.X); w.Write(targetPos.Y);
            w.Write(LastAirTick);
            Simulation.WriteTargetIds(w, hits);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (ThunderLaunchStage)r.ReadByte(); StageRemaining = r.ReadSingle(); TargetId = r.ReadInt32(); OwnTarget = r.ReadBoolean();
            AirRemaining = r.ReadSingle(); airDuration = r.ReadSingle(); startHeight = r.ReadSingle(); ChargeProgress = r.ReadSingle(); level = r.ReadInt32();
            origin = new Vector2(r.ReadSingle(), r.ReadSingle()); direction = new Vector2(r.ReadSingle(), r.ReadSingle());
            targetPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastAirTick = r.ReadInt64();
            hits.Clear();
            int hitCount = r.ReadInt32();
            int maxHits = Math.Max(0, sim.Units.Count - 1) * 2;
            if (hitCount < 0 || hitCount > maxHits) throw new InvalidDataException("Bad Zenitsu R hit target.");
            for (int i = 0; i < hitCount; i++)
            {
                int id = r.ReadInt32();
                if (id == caster.Id || sim.GetUnit(id) == null) throw new InvalidDataException("Bad Zenitsu R hit target.");
                hits.Add(id);
            }
            if (Stage > ThunderLaunchStage.Final || !(StageRemaining >= 0f && StageRemaining <= WindupDuration)
                || !(airDuration >= 0f && airDuration <= AirDuration + StopDistance / KnockupMinSpeed)
                || !(AirRemaining >= 0f && AirRemaining <= airDuration) || !(startHeight >= 0f) || float.IsInfinity(startHeight)
                || !(ChargeProgress >= 0f && ChargeProgress <= 1f) || level < 0 || level > 6
                || !Simulation.IsFinite(origin) || !Simulation.IsFinite(direction) || !Simulation.IsFinite(targetPos)
                || (TargetId != -1 && (TargetId == caster.Id || sim.GetUnit(TargetId) == null))
                || (OwnTarget && (TargetId < 0 || AirRemaining <= 0f || LastAirTick < 0))
                || (AirRemaining > 0f && (TargetId < 0 || airDuration < FlightDuration || LastAirTick < 0))
                || (Sequencing && (level < 1 || Math.Abs(direction.LengthSquared() - 1f) > 0.001f))
                || LastAirTick < -1 || LastAirTick > sim.Tick)
                throw new InvalidDataException("Bad Zenitsu R state.");
        }

        internal void ValidateState(Unit caster)
        {
            bool dashStage = Stage == ThunderLaunchStage.Approach || Stage == ThunderLaunchStage.Circle || Stage == ThunderLaunchStage.Final;
            bool ownDash = caster.Dash?.AbilityIndex == caster.abilities.IndexOf(this);
            if (dashStage != ownDash || (Sequencing && (!caster.IsAlive || caster.Casting != null))
                || (Sequencing && Stage != ThunderLaunchStage.Approach && TargetId < 0)
                || (Sequencing && !dashStage && (StageRemaining <= 0f || caster.LockRemaining <= 0f)))
                throw new InvalidDataException("Bad Zenitsu R sequence.");
        }
    }
}
