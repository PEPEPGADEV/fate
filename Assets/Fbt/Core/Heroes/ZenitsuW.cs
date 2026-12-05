using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class ZenitsuW : ZenitsuChargedDash
    {
        public int MaxJumps { get; }
        public float MinDistance => minJumpStep * MaxJumps;
        public float DamagePerJump { get; }
        readonly float amplitude, minJumpStep;

        ZenitsuW() : base("zenitsu_w")
        {
            var values = Kv1.Block(HeroData.Ability("zenitsu_w"), "AbilityValues");
            MaxJumps = Math.Max(1, (int)Kv1.Float(values, "zigzag_jumps"));
            minJumpStep = Kv1.Float(values, "min_jump_step");
            amplitude = Kv1.Float(values, "zigzag_amplitude");
            DamagePerJump = Kv1.Float(values, "damage_per_jump");
        }

        public static ZenitsuW FromData() => new ZenitsuW();

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = ZenitsuTalents.HasZigzagSurge(caster)
                ? Math.Max(0f, Cooldown - ZenitsuTalents.ZigzagCooldownReduction)
                : Cooldown;
            return baseCd * (caster?.CooldownMultiplier ?? 1f);
        }

        public override float EffectiveDistance(Unit caster) =>
            Distance + (ZenitsuTalents.HasZigzagSurge(caster) ? ZenitsuTalents.ZigzagRangeBonus : 0f);

        internal override bool NotifiesReactionOnComplete => true;
        internal override bool SuppressStartReaction(Unit caster, float castTime) =>
            ZenitsuD.Of(caster)?.StoredCharge >= castTime;

        public int JumpCount(float progress) => Math.Max(1, (int)MathF.Ceiling(MaxJumps * progress - 1e-5f));

        public float EffectiveDamagePerJump(Unit caster) =>
            DamagePerJump + (ZenitsuTalents.HasZigzagSurge(caster) ? ZenitsuTalents.ZigzagDamagePerJumpBonus : 0f);

        /// <summary>The first points alternate sides of the aim axis and the last lands on it.</summary>
        public void Route(Vector2 origin, Vector2 target, Vector2 facing, Span<Vector2> points) =>
            Route(origin, target, facing, Distance, points);

        public void Route(Vector2 origin, Vector2 target, Vector2 facing, float maxDistance, Span<Vector2> points)
        {
            var direction = Aim(origin, target, facing, out double distance);
            float step = (float)Math.Clamp(distance, MinDistance, maxDistance) / MaxJumps;
            var side = new Vector2(-direction.Y, direction.X) * amplitude;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = origin + direction * (step * (i + 1));
                if (i < points.Length - 1) points[i] += i % 2 == 0 ? side : -side;
            }
        }

        /// <summary>Builds the full zigzag W route into <paramref name="into"/>.</summary>
        public void BuildRoute(Simulation sim, Unit caster, Vector2 origin, Vector2 target, Vector2 facing, float progress, List<Vector2> into)
        {
            into.Clear();
            int jumps = JumpCount(progress);
            float maxDistance = EffectiveDistance(caster);
            Span<Vector2> plain = stackalloc Vector2[jumps];
            Route(origin, target, facing, maxDistance, plain);
            for (int i = 0; i < jumps; i++) into.Add(plain[i]);
        }

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            var route = new List<Vector2>(MaxJumps);
            BuildRoute(sim, caster, caster.Position, target.Point, caster.Facing, progress, route);
            var points = route.ToArray();
            dash.Duration = Simulation.RouteLength(caster.Position, points) / speed + Simulation.TickDt;
            sim.StartDash(caster, this, points, speed, dash);
        }

        protected override float DamageBonus(Unit caster, DashState dash) =>
            EffectiveDamagePerJump(caster) * Math.Max(0, dash.HitSegmentIndex);

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (caster.IsAlive) Simulation.Face(caster, dash.RouteEndFacing, instant: true);
            base.OnDashFinish(sim, caster, dash, reason);
        }
    }
}
