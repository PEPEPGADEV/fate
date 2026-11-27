// Created by ChatGPT/Codex.
using System;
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

        public int JumpCount(float progress) => Math.Max(1, (int)MathF.Ceiling(MaxJumps * progress - 1e-5f));

        /// <summary>The first points alternate sides of the aim axis and the last lands on it.</summary>
        public void Route(Vector2 origin, Vector2 target, Vector2 facing, Span<Vector2> points)
        {
            var direction = Aim(origin, target, facing, out double distance);
            float step = (float)Math.Clamp(distance, MinDistance, Distance) / MaxJumps;
            var side = new Vector2(-direction.Y, direction.X) * amplitude;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = origin + direction * (step * (i + 1));
                if (i < points.Length - 1) points[i] += i % 2 == 0 ? side : -side;
            }
        }

        protected override void LaunchDash(Simulation sim, Unit caster, CastTarget target, float speed, float progress, DashParams dash)
        {
            var points = new Vector2[JumpCount(progress)];
            Route(caster.Position, target.Point, caster.Facing, points);
            float length = 0f;
            var previous = caster.Position;
            foreach (var point in points)
            {
                length += Vector2.Distance(previous, point);
                previous = point;
            }
            dash.Duration = length / speed;
            sim.StartDash(caster, this, points, speed, dash);
        }

        protected override float DamageBonus(DashState dash) => DamagePerJump * dash.HitSegmentIndex;

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (caster.IsAlive) Simulation.Face(caster, dash.RouteEndFacing, instant: true);
            base.OnDashFinish(sim, caster, dash, reason);
        }
    }
}
