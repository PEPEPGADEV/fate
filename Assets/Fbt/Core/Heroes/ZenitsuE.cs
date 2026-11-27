// Created by ChatGPT/Codex.
using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class ZenitsuE : ZenitsuChargedDash
    {
        public const float AirDuration = 1.35f, RiseDuration = 0.25f, FallDuration = 0.2f;
        public const float FallEffectLead = 0.075f, CasterHeightOffset = 200f;
        public float AirHeight { get; }
        public float LandingDamageMultiplier { get; }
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
            AirHeight = HeroData.Value("zenitsu_e", "air_height");
            LandingDamageMultiplier = HeroData.Value("zenitsu_e", "landing_damage_multiplier");
        }

        public static ZenitsuE FromData() => new ZenitsuE();
        public static ZenitsuE Of(Unit unit) =>
            unit?.Loadout == Loadouts.Zenitsu ? (ZenitsuE)unit.Abilities[3] : null;

        protected internal override bool CanCast(Simulation sim, Unit caster) => AirRemaining <= 0f;

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            TargetId = -1;
            OwnTarget = false;
            fullCharge = progress >= 1f;
            sim.StartDash(caster, this, caster.Position + caster.Facing * Distance, speed, dash);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (fullCharge && TargetId >= 0) return;
            if (TargetId < 0) { TargetId = target.Id; LastHitTick = sim.Tick; }
            base.OnDashHit(sim, caster, target);
            if (!fullCharge) return;
            if (!target.IsAlive) return;
            // Created by ChatGPT/Codex: the combo charge accepts damage but its anchor refuses paired motion.
            if (ZenitsuCombo.Of(target)?.Active == true) return;
            targetStartHeight = HeightOf(sim, target);
            Displace(sim, target);
            sim.EndDash(target, DashEnd.Interrupted);
            target.Knockback = null;
            target.MoveTarget = null;
            OwnTarget = true;
            target.Position = caster.Position;
        }

        internal void FollowDrag(Simulation sim, Unit caster)
        {
            if (!OwnTarget || AirRemaining > 0f || caster.Dash == null) return;
            var target = sim.GetUnit(TargetId);
            if (target.IsAlive) target.Position = caster.Position;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!fullCharge) { base.OnDashFinish(sim, caster, dash, reason); return; }
            var target = sim.GetUnit(TargetId);
            if (reason != DashEnd.Completed || !caster.IsAlive || caster.IsStunned || !OwnTarget || target?.IsAlive != true)
            {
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
            sim.ApplyModifier<StunModifier>(target, caster, AirDuration);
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
            if (!caster.IsAlive || !target.IsAlive) { Cancel(caster); return; }
            if (caster.IsStunned) InterruptFall(sim, caster);
            AirRemaining = Math.Max(0f, AirRemaining - dt);
            if (AirRemaining > 1e-4f) return;
            AirRemaining = 0f;
            bool landed = OwnCaster;
            bool hit = landed && OwnTarget && !Interrupted;
            OwnCaster = OwnTarget = false;
            if (landed) { caster.LockRemaining = 0f; LastLandTick = sim.Tick; }
            if (hit) sim.ApplyDamage(caster, target, caster.Agility * LandingDamageMultiplier);
        }

        internal void Cancel(Unit caster)
        {
            if (OwnCaster) caster.LockRemaining = 0f;
            AirRemaining = 0f;
            OwnCaster = OwnTarget = false;
            ZenitsuD.Of(caster)?.CancelFinisher(caster);
        }

        // A newer motion releases only the unit it owns; it never pulls that unit back later.
        internal static void Displace(Simulation sim, Unit unit, Ability source = null)
        {
            // Created by ChatGPT/Codex: a newer movement also releases R's vertical claim.
            ZenitsuR.Displace(sim, unit, source);
            // Created by ChatGPT/Codex: newer forced movement cancels T's remaining stages.
            ZenitsuT.Of(unit)?.Displace(sim, unit, source);
            foreach (var owner in sim.Units)
            {
                var e = Of(owner);
                if (e == null) continue;
                if (e.TargetId == unit.Id) e.OwnTarget = false;
                if (owner == unit && e.OwnTarget && e.AirRemaining <= 0f)
                {
                    e.OwnTarget = false;
                    ZenitsuD.Of(owner)?.CancelFinisher(owner);
                }
                if (owner != unit || !e.Airborne) continue;
                e.OwnCaster = false;
                owner.LockRemaining = 0f;
                ZenitsuD.Of(owner)?.CancelFinisher(owner);
            }
        }

        public static float HeightOf(Simulation sim, Unit unit)
        {
            // Created by ChatGPT/Codex: combo flight owns its height independently of paired E/R motion.
            if (ZenitsuCombo.Of(unit) is ZenitsuCombo combo && combo.Active) return combo.Height;
            foreach (var owner in sim.Units)
            {
                var e = Of(owner);
                if (e == null) continue;
                if (owner == unit && e.Airborne) return e.Height(caster: true);
                if (e.TargetId == unit.Id && e.OwnTarget)
                    return e.AirRemaining > 0f ? e.Height(caster: false) : e.targetStartHeight;
            }
            return ZenitsuR.HeightOf(sim, unit);
        }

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
            if ((TargetId != -1 && (TargetId == caster.Id || sim.GetUnit(TargetId) == null))
                || !(AirRemaining >= 0f && AirRemaining <= (Interrupted ? FallDuration : AirDuration))
                || !(casterStartHeight >= 0f && casterStartHeight <= AirHeight + CasterHeightOffset)
                || !(targetStartHeight >= 0f && targetStartHeight <= AirHeight + CasterHeightOffset)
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
