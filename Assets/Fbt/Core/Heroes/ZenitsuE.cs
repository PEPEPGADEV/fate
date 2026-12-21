using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class ZenitsuE : ZenitsuChargedDash, IVectorBounceAbility
    {
        public const float AirDuration = 1.35f / 1.3f, RiseDuration = 0.25f / 1.3f, FallDuration = 0.20f / 1.3f;
        public const float FallEffectLead = 0.075f / 1.3f, CasterHeightOffset = 200f;
        public float AirHeight { get; }
        public float LandingDamageMultiplier { get; }
        public float LandingStunDuration { get; }
        public int TargetId { get; private set; } = -1;
        public float AirRemaining { get; private set; }
        public bool OwnCaster { get; private set; }
        public bool OwnTarget { get; private set; }
        public bool Interrupted { get; private set; }
        public bool Airborne => AirRemaining > 0f && OwnCaster;
        public bool Falling => Airborne && (Interrupted || AirRemaining <= FallDuration);
        public long LastHitTick { get; private set; } = -1;
        public long LastAirTick { get; private set; } = -1;
        public long LastLandTick { get; private set; } = -1;
        bool fullCharge;
        float casterStartHeight, targetStartHeight;

        ZenitsuE() : base("zenitsu_e")
        {
            var values = Kv1.Block(HeroData.Ability("zenitsu_e"), "AbilityValues");
            AirHeight = Kv1.Float(values, "air_height");
            LandingDamageMultiplier = Kv1.Float(values, "landing_damage_multiplier");
            LandingStunDuration = Kv1.Float(values, "landing_stun_duration", 0.35f);
        }

        public static ZenitsuE FromData() => new ZenitsuE();
        public static ZenitsuE Of(Unit unit) => unit?.FindAbility<ZenitsuE>();

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = ZenitsuTalents.HasFirstFormFlash(caster)
                ? Math.Max(0f, Cooldown - ZenitsuTalents.FirstFormCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }

        public override float EffectiveDistance(Unit caster) =>
            Distance + (ZenitsuTalents.HasFirstFormFlash(caster) ? ZenitsuTalents.FirstFormDashRangeBonus : 0f);

        public bool CanVectorCast(Unit caster) => true;

        public bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd) =>
            TryComputeVectorBounce(sim, caster, aimPoint, bounceAngle, out firstHit, out hitNormal, out secondEnd);

        protected internal override bool CanCast(Simulation sim, Unit caster) => AirRemaining <= 0f;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;
        internal override bool BlocksOrder(Unit caster, Order order) => Airborne;
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => StepAir(sim, caster, dt);
        internal override void FollowAfterDashes(Simulation sim, Unit caster) => FollowDrag(sim, caster);
        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (subTick) InterruptFall(sim, caster);
        }
        internal override void CancelActive(Simulation sim, Unit caster) => Cancel(caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => Cancel(caster);
        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (owner == unit && Airborne) return Height(caster: true);
            if (TargetId == unit.Id && OwnTarget) return AirRemaining > 0f ? Height(caster: false) : targetStartHeight;
            return 0f;
        }
        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (TargetId == unit.Id) OwnTarget = false;
            if (owner == unit && OwnTarget && AirRemaining <= 0f)
            {
                OwnTarget = false;
                ZenitsuD.Of(owner)?.CancelFinisher(owner);
            }
            if (owner == unit && Airborne)
            {
                OwnCaster = false;
                owner.LockRemaining = 0f;
                ZenitsuD.Of(owner)?.CancelFinisher(owner);
            }
            if (!OwnCaster && !OwnTarget && AirRemaining > 0f) AirRemaining = 0f;
        }

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            TargetId = -1;
            OwnTarget = false;
            casterStartHeight = targetStartHeight = 0f;
            fullCharge = progress >= 1f;
            if (target.IsVector && TryComputeVectorBounce(sim, caster, target.Point, target.Angle, out var hit1, out _, out var end2))
            {
                var points = new[] { hit1, end2 };
                float len = Simulation.RouteLength(caster.Position, points);
                dash.Duration = Math.Max(dash.Duration, len / Math.Max(1f, speed) + Simulation.TickDt);
                sim.StartDash(caster, this, points, speed, dash);
                return;
            }
            float distance = EffectiveDistance(caster);
            dash.Duration = distance / Math.Max(1f, speed) + Simulation.TickDt;
            sim.StartDash(caster, this, caster.Position + caster.Facing * distance, speed, dash);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (fullCharge && TargetId >= 0) return;
            if (TargetId < 0) { TargetId = target.Id; LastHitTick = sim.Tick; }
            base.OnDashHit(sim, caster, target);
            if (!fullCharge || !LastHitCanDisplace) return;
            targetStartHeight = HeightOf(sim, target);
            Displace(sim, target);
            sim.EndDash(target, DashEnd.Interrupted);
            target.Knockback = null;
            target.MoveTarget = null;
            OwnTarget = true;
            SyncDrag(caster, target);
        }

        internal void FollowDrag(Simulation sim, Unit caster)
        {
            if (!OwnTarget || AirRemaining > 0f || caster.Dash == null) return;
            var target = sim.GetUnit(TargetId);
            if (target?.IsTargetable == true) SyncDrag(caster, target);
        }

        // Don't yank a target caught ahead by hit_radius backwards; carry it once the dash reaches it.
        static void SyncDrag(Unit caster, Unit target)
        {
            if (Vector2.Dot(target.Position - caster.Position, caster.Facing) <= 0f)
                target.Position = caster.Position;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!fullCharge) { base.OnDashFinish(sim, caster, dash, reason); return; }
            var target = sim.GetUnit(TargetId);
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned || !OwnTarget || target?.IsTargetable != true)
            {
                if (OwnTarget && target?.IsAlive == true)
                {
                    SyncDrag(caster, target);
                    target.Position = sim.SettleOnNav(target.Position, dash.StartZone, dash.StartComponent);
                }
                OwnTarget = false;
                ZenitsuD.Of(caster)?.FinishDash(sim, caster, DashEnd.Interrupted);
                return;
            }
            target.Position = caster.Position;
            casterStartHeight = HeightOf(sim, caster);
            OwnCaster = true;
            Interrupted = false;
            AirRemaining = AirDuration;
            LastAirTick = sim.Tick;
            caster.LockRemaining = AirDuration;
            ZenitsuD.Of(caster)?.FinishDash(sim, caster, reason, AirDuration);
        }

        internal void InterruptFall(Simulation sim, Unit caster)
        {
            if (caster.Dash is DashState dash && dash.AbilityIndex >= 0 && caster.Abilities[dash.AbilityIndex] == this)
                sim.EndDash(caster, DashEnd.Stunned);
            if (!Airborne || Interrupted) return;
            casterStartHeight = Height(caster: true);
            targetStartHeight = Height(caster: false);
            Interrupted = true;
            AirRemaining = FallDuration;
            ZenitsuD.Of(caster)?.CancelFinisher(caster);
            caster.LockRemaining = FallDuration;
        }

        internal void StepAir(Simulation sim, Unit caster, float dt)
        {
            if (AirRemaining <= 0f) return;
            var target = sim.GetUnit(TargetId);
            if (!caster.IsAlive || target?.IsTargetable != true) { Cancel(caster); return; }
            if (OwnTarget && Vector2.DistanceSquared(caster.Position, target.Position) > 300f * 300f)
            {
                OwnTarget = false;
                if (!OwnCaster) { AirRemaining = 0f; return; }
            }
            if (caster.IsStunned) InterruptFall(sim, caster);
            AirRemaining = Math.Max(0f, AirRemaining - dt);
            if (AirRemaining > 1e-4f) return;
            AirRemaining = 0f;
            bool landed = OwnCaster;
            bool hit = landed && OwnTarget && !Interrupted;
            OwnCaster = OwnTarget = false;
            if (landed) { caster.LockRemaining = 0f; LastLandTick = sim.Tick; }
            if (hit)
            {
                float rawLanding = caster.Agility * LandingDamageMultiplier;
                float landDealt = ZenitsuTalents.HasLightningForm(caster)
                    ? sim.ApplyDamage(caster, target, rawLanding, isDirect: true)
                    : sim.ApplyMagicalDamage(caster, target, rawLanding, isDirect: true);
                if (!sim.WasHitCountered(caster, target, landDealt) && target.IsAlive && LandingStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, LandingStunDuration, isDirect: true);
            }
            if (landed) sim.SettleUnit(caster);
        }

        internal void Cancel(Unit caster)
        {
            if (OwnCaster) caster.LockRemaining = 0f;
            AirRemaining = 0f;
            OwnCaster = OwnTarget = false;
            ZenitsuD.Of(caster)?.CancelFinisher(caster);
        }

        // A newer motion releases only the unit it owns; it never pulls that unit back later.
        internal static void Displace(Simulation sim, Unit unit, Ability source = null) =>
            sim.DisplaceUnit(unit, source);

        public static float HeightOf(Simulation sim, Unit unit) => sim.UnitHeight(unit);

        float Height(bool caster)
        {
            float start = caster ? casterStartHeight : targetStartHeight;
            if (Interrupted) return start * Smooth(AirRemaining / FallDuration);
            float elapsed = AirDuration - AirRemaining;
            float peak = AirHeight + (caster ? CasterHeightOffset : 0f);
            if (elapsed < RiseDuration) return start + (peak - start) * Smooth(elapsed / RiseDuration);
            float fall = (AirHeight + CasterHeightOffset) * Smooth(AirRemaining / FallDuration);
            if (caster) return fall;
            float slow = AirHeight * (1f - 0.25f * Math.Clamp((elapsed - RiseDuration) / (AirDuration - RiseDuration - FallDuration), 0f, 1f));
            return Math.Min(slow, fall);
        }

        static float Smooth(float p) { p = Math.Clamp(p, 0f, 1f); return p * p * (3f - 2f * p); }

        internal override bool HasSnapshotState => TargetId != -1 || fullCharge || OwnCaster || OwnTarget
            || AirRemaining != 0f || Interrupted || casterStartHeight != 0f || targetStartHeight != 0f
            || LastHitTick != -1 || LastAirTick != -1 || LastLandTick != -1;
        internal override void WriteState(BinaryWriter w) => Write(w);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => Read(r, sim, caster);
        internal override void ResetSnapshotState()
        {
            TargetId = -1; fullCharge = OwnCaster = OwnTarget = Interrupted = false;
            AirRemaining = casterStartHeight = targetStartHeight = 0f;
            LastHitTick = LastAirTick = LastLandTick = -1;
        }
        internal override void ValidateSnapshotState(Unit caster) => ValidateState(caster);

        internal void Write(BinaryWriter w)
        {
            w.Write(TargetId); w.Write(fullCharge); w.Write(OwnCaster); w.Write(OwnTarget);
            w.Write(AirRemaining); w.Write(Interrupted); w.Write(casterStartHeight); w.Write(targetStartHeight);
            w.Write(LastHitTick); w.Write(LastAirTick); w.Write(LastLandTick);
        }

        internal void Read(BinaryReader r, Simulation sim, Unit caster)
        {
            TargetId = r.ReadInt32(); fullCharge = r.ReadBoolean(); OwnCaster = r.ReadBoolean(); OwnTarget = r.ReadBoolean();
            AirRemaining = r.ReadSingle(); Interrupted = r.ReadBoolean(); casterStartHeight = r.ReadSingle(); targetStartHeight = r.ReadSingle();
            LastHitTick = r.ReadInt64(); LastAirTick = r.ReadInt64(); LastLandTick = r.ReadInt64();
            float maxStartHeight = Math.Max(AirHeight + CasterHeightOffset, ZenitsuCombo.FlightHeight);
            if ((TargetId != -1 && (TargetId == caster.Id || sim.GetUnit(TargetId) == null))
                || !(AirRemaining >= 0f && AirRemaining <= (Interrupted ? FallDuration : AirDuration))
                || !(casterStartHeight >= 0f && casterStartHeight <= maxStartHeight)
                || !(targetStartHeight >= 0f && targetStartHeight <= maxStartHeight)
                || LastHitTick < -1 || LastHitTick > sim.Tick || LastAirTick < -1 || LastAirTick > sim.Tick
                || LastLandTick < -1 || LastLandTick > sim.Tick
                || ((OwnCaster || OwnTarget || AirRemaining > 0f) && (!fullCharge || TargetId < 0))
                || (OwnCaster && (AirRemaining <= 0f || LastAirTick < 0)))
                throw new InvalidDataException("Bad Zenitsu E state.");
        }

        internal void ValidateState(Unit caster)
        {
            if ((AirRemaining > 0f && !caster.IsAlive)
                || (OwnCaster && (caster.Dash != null || caster.Casting != null))
                || (OwnTarget && AirRemaining <= 0f && (caster.Dash == null || caster.Dash.AbilityIndex < 0 || caster.Abilities[caster.Dash.AbilityIndex] != this))
                || (Airborne && !(caster.LockRemaining > 0f && caster.LockRemaining <= AirDuration)))
                throw new InvalidDataException("Zenitsu E motion without a dash or flight.");
        }
    }
}
