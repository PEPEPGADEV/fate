using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RyougiShikiFPhase : byte
    {
        Outbound = 0,
        HookIn = 1,
    }

    /// <summary>
    /// Ryougi Shiki F (<c>ryougi_shiki_f</c>): launches a long-range spinning boomerang knife toward a targeted position.
    /// The knife sweeps wide around the right flank and beyond the marked point, then hooks cleanly around the far side
    /// and curves back directly into the clicked position from behind, piercing enemies along both segments.
    /// </summary>
    public sealed class RyougiShikiF : Ability
    {
        public const string Name = "ryougi_shiki_f";
        public const byte VariantOutbound = 0;
        public const byte VariantReturning = 1;

        const int HardMaxTracked = 8;

        struct ActiveBoomerang
        {
            public int ProjectileId;
            public RyougiShikiFPhase Phase;
            public Vector2 StartPos;
            public Vector2 TargetPos;
            public Vector2 ApexPos;
            public Vector2 Dir;
            public Vector2 Right;
            public float Dist;
            public float Width;
            public float Overshoot;
            public float CurveT;
            public bool NeedsHitReset;
            public bool Arrived;
        }

        public int CombatLevel { get; set; } = 1;
        public float MinRange { get; set; } = 320f;
        public float Range { get; set; } = 1500f;
        public float CurveWidthRatio { get; set; } = 0.30f;
        public float MinCurveWidth { get; set; } = 160f;
        public float MaxCurveWidth { get; set; } = 400f;
        public float OvershootRatio { get; set; } = 0.18f;
        public float MinOvershoot { get; set; } = 120f;
        public float MaxOvershoot { get; set; } = 260f;
        public float OutboundSpeed { get; set; } = 2350f;
        public float ReturnSpeed { get; set; } = 2150f;
        public float HitRadius { get; set; } = 56f;
        public float OutboundAgiMult { get; set; } = 1.15f;
        public float ReturnAgiMult { get; set; } = 1.45f;
        public float MaxFlightDuration { get; set; } = 3.0f;

        readonly List<ActiveBoomerang> activeBoomerangs = new List<ActiveBoomerang>(4);

        public static RyougiShikiF Of(Unit unit) => unit?.FindAbility<RyougiShikiF>();

        public static RyougiShikiF FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float minRange = Math.Max(140f, Kv1.Float(v, "min_range", 320f));
            float maxRange = Math.Max(minRange, Kv1.Float(v, "range", 1500f));
            float minWidth = Math.Max(60f, Kv1.Float(v, "min_curve_width", 160f));
            float maxWidth = Math.Max(minWidth, Kv1.Float(v, "max_curve_width", 400f));
            float minOver = Math.Max(40f, Kv1.Float(v, "min_overshoot", 120f));
            float maxOver = Math.Max(minOver, Kv1.Float(v, "max_overshoot", 260f));
            return new RyougiShikiF
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.16f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 9.5f)),
                MinRange = minRange,
                Range = maxRange,
                CurveWidthRatio = Math.Clamp(Kv1.Float(v, "curve_width_ratio", 0.30f), 0.12f, 0.70f),
                MinCurveWidth = minWidth,
                MaxCurveWidth = maxWidth,
                OvershootRatio = Math.Clamp(Kv1.Float(v, "overshoot_ratio", 0.18f), 0.06f, 0.45f),
                MinOvershoot = minOver,
                MaxOvershoot = maxOver,
                OutboundSpeed = Math.Max(400f, Kv1.Float(v, "outbound_speed", 2350f)),
                ReturnSpeed = Math.Max(400f, Kv1.Float(v, "return_speed", 2150f)),
                HitRadius = Math.Max(20f, Kv1.Float(v, "hit_radius", 56f)),
                OutboundAgiMult = Math.Max(0f, Kv1.Float(v, "outbound_agi_mult", 1.15f)),
                ReturnAgiMult = Math.Max(0f, Kv1.Float(v, "return_agi_mult", 1.45f)),
                MaxFlightDuration = Math.Clamp(Kv1.Float(v, "max_flight_duration", 3.0f), 0.8f, 10f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;
        public override bool AimOnHudClick => true;

        public float RawOutboundDamage(Unit caster) => (caster?.Agility ?? 0f) * OutboundAgiMult;
        public float RawReturnDamage(Unit caster) => (caster?.Agility ?? 0f) * ReturnAgiMult;

        void ComputeGeometry(Vector2 startPos, Vector2 aimPoint, Vector2 fallbackFacing,
            out Vector2 dir, out Vector2 right, out float dist, out float width, out float overshoot,
            out Vector2 targetPos, out Vector2 apexPos)
        {
            dir = Simulation.SafeDirection(startPos, aimPoint, fallbackFacing, out double rawDist);
            dist = Math.Clamp((float)rawDist, MinRange, Range);
            right = new Vector2(dir.Y, -dir.X);
            width = Math.Clamp(dist * CurveWidthRatio, MinCurveWidth, MaxCurveWidth);
            overshoot = Math.Clamp(dist * OvershootRatio, MinOvershoot, MaxOvershoot);
            targetPos = startPos + dir * dist;
            apexPos = targetPos + dir * overshoot;
        }

        static void BuildOutboundControlPoints(Vector2 startPos, Vector2 apexPos, Vector2 dir, Vector2 right, float dist, float width,
            out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3)
        {
            p0 = startPos;
            p1 = startPos + dir * (dist * 0.42f) + right * (width * 1.15f);
            p2 = apexPos + right * (width * 0.95f);
            p3 = apexPos;
        }

        static void BuildHookInControlPoints(Vector2 apexPos, Vector2 targetPos, Vector2 dir, Vector2 right, float width, float overshoot,
            out Vector2 q0, out Vector2 q1, out Vector2 q2, out Vector2 q3)
        {
            q0 = apexPos;
            q1 = apexPos - right * (width * 0.58f);
            q2 = targetPos + dir * (overshoot * 0.30f) - right * (width * 0.48f);
            q3 = targetPos;
        }

        static Vector2 EvalCubic(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float u = 1f - t;
            float u2 = u * u;
            float t2 = t * t;
            return a * (u2 * u) + b * (3f * u2 * t) + c * (3f * u * t2) + d * (t2 * t);
        }

        static Vector2 EvalCubicDeriv(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float u = 1f - t;
            return (b - a) * (3f * u * u) + (c - b) * (6f * u * t) + (d - c) * (3f * t * t);
        }

        static float AdvanceCubicByArcLength(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t, float step)
        {
            var d0 = EvalCubicDeriv(a, b, c, d, t);
            float spd0 = Math.Max(40f, d0.Length());
            float midT = Math.Clamp(t + (step * 0.5f) / spd0, 0f, 1f);
            var dMid = EvalCubicDeriv(a, b, c, d, midT);
            float spdMid = Math.Max(40f, dMid.Length());
            return t + step / spdMid;
        }

        /// <summary>Samples the outbound sweep + hook-in boomerang trajectory into the clicked target position for owner-only previews.</summary>
        public int SamplePreviewPath(Unit caster, Vector2 aimPoint, Vector2[] outPoints, out int hookStartIndex, out Vector2 targetPoint)
        {
            hookStartIndex = 0;
            targetPoint = default;
            if (caster == null || outPoints == null || outPoints.Length < 6) return 0;
            ComputeGeometry(caster.Position, aimPoint, caster.Facing,
                out var dir, out var right, out float dist, out float width, out float overshoot, out targetPoint, out var apexPos);
            BuildOutboundControlPoints(caster.Position, apexPos, dir, right, dist, width, out var p0, out var p1, out var p2, out var p3);
            BuildHookInControlPoints(apexPos, targetPoint, dir, right, width, overshoot, out var q0, out var q1, out var q2, out var q3);

            int maxSegs = outPoints.Length - 1;
            int outSegs = Math.Max(3, (int)MathF.Round(maxSegs * 0.68f));
            int hookSegs = Math.Max(2, maxSegs - outSegs);
            int total = outSegs + hookSegs + 1;

            for (int i = 0; i <= outSegs; i++)
                outPoints[i] = EvalCubic(p0, p1, p2, p3, (float)i / outSegs);
            hookStartIndex = outSegs;
            for (int i = 1; i <= hookSegs; i++)
                outPoints[outSegs + i] = EvalCubic(q0, q1, q2, q3, (float)i / hookSegs);
            return total;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            ComputeGeometry(caster.Position, target.Point, caster.Facing,
                out var dir, out var right, out float dist, out float width, out float overshoot, out var targetPos, out var apexPos);
            Simulation.Face(caster, dir, instant: true);

            BuildOutboundControlPoints(caster.Position, apexPos, dir, right, dist, width, out var p0, out var p1, out _, out _);
            var launchDir = Simulation.SafeDirection(p0, p1, dir, out _);

            var pp = ProjectileParams.Linear(radius: HitRadius, level: EffectiveCombatLevel(caster), destroyOnHit: false);
            pp.StopOnTerrain = false;
            pp.StopOnProps = false;

            var proj = sim.LaunchProjectile(caster, this, launchDir, OutboundSpeed, distance: 1e6f, duration: MaxFlightDuration, pp);
            if (proj == null) return;
            proj.Variant = VariantOutbound;

            while (activeBoomerangs.Count >= HardMaxTracked)
                activeBoomerangs.RemoveAt(0);
            activeBoomerangs.Add(new ActiveBoomerang
            {
                ProjectileId = proj.Id,
                Phase = RyougiShikiFPhase.Outbound,
                StartPos = caster.Position,
                TargetPos = targetPos,
                ApexPos = apexPos,
                Dir = dir,
                Right = right,
                Dist = dist,
                Width = width,
                Overshoot = overshoot,
                CurveT = 0f,
                NeedsHitReset = false,
                Arrived = false,
            });
            EmitCue(sim, caster, RyougiShikiCues.FThrow, caster.Position);
        }

        int FindTrackedIndex(int projectileId)
        {
            for (int i = 0; i < activeBoomerangs.Count; i++)
                if (activeBoomerangs[i].ProjectileId == projectileId) return i;
            return -1;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = projectile.Variant == VariantReturning ? RawReturnDamage(attacker) : RawOutboundDamage(attacker);
            return sim.EstimateHitDamage(attacker, target, raw * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            bool returning = projectile.Variant == VariantReturning;
            float raw = (returning ? RawReturnDamage(attacker) : RawOutboundDamage(attacker)) * projectile.DamageScale;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, isDirect: false);
            if (dealt > 0f || !sim.IsAuthority)
                EmitCue(sim, source ?? attacker, returning ? RyougiShikiCues.FHitReturn : RyougiShikiCues.FHitOut, target.Position);
        }

        protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
        {
            int idx = FindTrackedIndex(projectile.Id);
            if (idx >= 0) activeBoomerangs.RemoveAt(idx);
            projectile.Distance = Math.Min(projectile.Distance, projectile.Traveled + Math.Max(Range, 1200f));
            projectile.Duration = Math.Min(projectile.Duration, projectile.Elapsed + 1.0f);
            return false;
        }

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            if (sim == null || projectile == null) return;
            int idx = FindTrackedIndex(projectile.Id);
            if (idx < 0) return;

            if (projectile.Parried || projectile.BatBoostCount > 0)
            {
                activeBoomerangs.RemoveAt(idx);
                projectile.Distance = Math.Min(projectile.Distance, projectile.Traveled + 1500f);
                return;
            }

            float step = Vector2.Distance(fromPos, toPos);
            if (step <= 1e-5f) return;

            var entry = activeBoomerangs[idx];

            if (entry.Phase == RyougiShikiFPhase.Outbound)
            {
                BuildOutboundControlPoints(entry.StartPos, entry.ApexPos, entry.Dir, entry.Right, entry.Dist, entry.Width,
                    out var p0, out var p1, out var p2, out var p3);
                float nextT = AdvanceCubicByArcLength(p0, p1, p2, p3, entry.CurveT, step);
                Vector2 nextPos;
                if (nextT >= 1f)
                {
                    nextPos = entry.ApexPos;
                    entry.Phase = RyougiShikiFPhase.HookIn;
                    entry.CurveT = 0f;
                    entry.NeedsHitReset = true;
                }
                else
                {
                    entry.CurveT = nextT;
                    nextPos = EvalCubic(p0, p1, p2, p3, nextT);
                }

                projectile.Position = nextPos;
                projectile.Direction = Simulation.SafeDirection(fromPos, nextPos, projectile.Direction, out _);
                activeBoomerangs[idx] = entry;
                return;
            }

            // Flip to hook-in return pass on the first tick leaving ApexPos so outbound apex hits resolve cleanly first.
            if (entry.NeedsHitReset)
            {
                entry.NeedsHitReset = false;
                projectile.hitTimes.Clear();
                projectile.Variant = VariantReturning;
                projectile.Speed = ReturnSpeed;
                EmitCue(sim, source, RyougiShikiCues.FTurn, entry.ApexPos);
                if (OutboundSpeed > 1f)
                    step *= ReturnSpeed / OutboundSpeed;
            }

            BuildHookInControlPoints(entry.ApexPos, entry.TargetPos, entry.Dir, entry.Right, entry.Width, entry.Overshoot,
                out var q0, out var q1, out var q2, out var q3);
            float nextHookT = AdvanceCubicByArcLength(q0, q1, q2, q3, entry.CurveT, step);
            Vector2 hookPos;
            if (nextHookT >= 1f)
            {
                hookPos = entry.TargetPos;
                entry.CurveT = 1f;
                entry.Arrived = true;
                projectile.Distance = projectile.Traveled;
            }
            else
            {
                entry.CurveT = nextHookT;
                hookPos = EvalCubic(q0, q1, q2, q3, nextHookT);
            }

            projectile.Position = hookPos;
            projectile.Direction = Simulation.SafeDirection(fromPos, hookPos, projectile.Direction, out _);
            activeBoomerangs[idx] = entry;
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            int idx = FindTrackedIndex(projectile.Id);
            if (idx < 0) return;
            var entry = activeBoomerangs[idx];
            activeBoomerangs.RemoveAt(idx);

            if (entry.Arrived && !projectile.Parried && source != null)
                EmitCue(sim, source, RyougiShikiCues.FArrive, entry.TargetPos);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => activeBoomerangs.Clear();
        internal override void OnRoundReset(Simulation sim, Unit caster) => activeBoomerangs.Clear();

        internal override bool HasSnapshotState => activeBoomerangs.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            int count = Math.Min(activeBoomerangs.Count, HardMaxTracked);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var e = activeBoomerangs[i];
                w.Write(e.ProjectileId);
                w.Write((byte)e.Phase);
                w.Write(e.StartPos.X);
                w.Write(e.StartPos.Y);
                w.Write(e.TargetPos.X);
                w.Write(e.TargetPos.Y);
                w.Write(e.ApexPos.X);
                w.Write(e.ApexPos.Y);
                w.Write(e.Dir.X);
                w.Write(e.Dir.Y);
                w.Write(e.Right.X);
                w.Write(e.Right.Y);
                w.Write(e.Dist);
                w.Write(e.Width);
                w.Write(e.Overshoot);
                w.Write(e.CurveT);
                w.Write(e.NeedsHitReset);
                w.Write(e.Arrived);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            activeBoomerangs.Clear();
            byte count = r.ReadByte();
            if (count > HardMaxTracked)
                throw new InvalidDataException($"Corrupt RyougiShikiF active count {count}.");
            for (int i = 0; i < count; i++)
            {
                int projId = r.ReadInt32();
                byte phaseByte = r.ReadByte();
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float tx = r.ReadSingle();
                float ty = r.ReadSingle();
                float ax = r.ReadSingle();
                float ay = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                float rx = r.ReadSingle();
                float ry = r.ReadSingle();
                float dist = r.ReadSingle();
                float width = r.ReadSingle();
                float over = r.ReadSingle();
                float curveT = r.ReadSingle();
                bool needsReset = r.ReadBoolean();
                bool arrived = r.ReadBoolean();

                if (projId <= 0 || phaseByte > (byte)RyougiShikiFPhase.HookIn
                    || !float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(tx) || !float.IsFinite(ty)
                    || !float.IsFinite(ax) || !float.IsFinite(ay)
                    || !float.IsFinite(dx) || !float.IsFinite(dy)
                    || !float.IsFinite(rx) || !float.IsFinite(ry)
                    || !float.IsFinite(dist) || dist < 0f
                    || !float.IsFinite(width) || width < 0f
                    || !float.IsFinite(over) || over < 0f
                    || !float.IsFinite(curveT) || curveT < 0f || curveT > 1.5f)
                    throw new InvalidDataException("Corrupt RyougiShikiF tracked boomerang.");

                activeBoomerangs.Add(new ActiveBoomerang
                {
                    ProjectileId = projId,
                    Phase = (RyougiShikiFPhase)phaseByte,
                    StartPos = new Vector2(sx, sy),
                    TargetPos = new Vector2(tx, ty),
                    ApexPos = new Vector2(ax, ay),
                    Dir = new Vector2(dx, dy),
                    Right = new Vector2(rx, ry),
                    Dist = dist,
                    Width = width,
                    Overshoot = over,
                    CurveT = curveT,
                    NeedsHitReset = needsReset,
                    Arrived = arrived,
                });
            }
        }

        internal override void ResetSnapshotState() => activeBoomerangs.Clear();
    }
}
