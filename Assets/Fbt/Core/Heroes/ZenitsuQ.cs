using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Thunderclap Dash, charged by the first Q and released by the second or at full charge.</summary>
    public sealed class ZenitsuQ : ZenitsuChargedDash, IVectorBounceAbility
    {
        ZenitsuQ() : base("zenitsu_q") { }

        public static ZenitsuQ FromData() => new ZenitsuQ();

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = ZenitsuTalents.HasFirstFormFlash(caster)
                ? Math.Max(0f, Cooldown - ZenitsuTalents.FirstFormCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }

        public override float EffectiveDistance(Unit caster) =>
            Distance + (ZenitsuTalents.HasFirstFormFlash(caster) ? ZenitsuTalents.FirstFormDashRangeBonus : 0f);

        public bool CanVectorCast(Unit caster) => ZenitsuTalents.HasRicochetFlash(caster);

        public bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd) =>
            TryComputeVectorBounce(sim, caster, aimPoint, bounceAngle, out firstHit, out hitNormal, out secondEnd);

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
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
    }
}
