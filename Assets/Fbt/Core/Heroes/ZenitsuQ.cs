using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Thunderclap Dash, charged by the first Q and released by the second or at full charge.</summary>
    public sealed class ZenitsuQ : ZenitsuChargedDash
    {
        ZenitsuQ() : base("zenitsu_q") { }

        public static ZenitsuQ FromData() => new ZenitsuQ();

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            dash.Duration = Distance / Math.Max(1f, speed) + Simulation.TickDt;
            sim.StartDash(caster, this, caster.Position + caster.Facing * Distance, speed, dash);
        }
    }
}
