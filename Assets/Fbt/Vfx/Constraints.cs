using System;
using System.Numerics;

namespace Fbt.Vfx
{
    // Constraints (m_Constraints), ported from Source2Viewer (ValveResourceFormat/Particles/Constraints,
    // MIT). C_OP_BasicMovement runs them after integrating.

    /// <summary>
    /// VRF WorldTraceConstraint against <see cref="ParticleSystem.GroundHeight"/> (z = 0 fallback),
    /// the only geometry here. Every collision mode reduces to tracing the ground heightfield.
    /// </summary>
    sealed class WorldTraceConstraint : Constraint
    {
        const int BlockSize = 4;
        readonly bool disabled;
        readonly FloatInput radiusScale, bounceAmount, slideAmount, randomDirScale, stopSpeed;
        readonly bool decayBounce, killOnContact, bounceKilled, setNormal;
        readonly float minimumSpeed;
        readonly Field stickField;
        readonly bool isFinal;

        public WorldTraceConstraint(Kv kv) : base(kv)
        {
            disabled = kv.Str("m_nCollisionMode", "COLLISION_MODE_PER_PARTICLE_TRACE") == "COLLISION_MODE_DISABLED";
            kv.Ignore("m_nCollisionModeMin", "detail level is fixed to ULTRA (VRF default), so minimum collision mode never applies");
            kv.Ignore("m_nCP", "origin of the plane-set traces; the ground plane does not depend on it");
            kv.Ignore("m_vecCpOffset", "origin of the plane-set traces");
            kv.Ignore("m_flCpMovementTolerance", "plane-set retrace distance");
            kv.Ignore("m_flRetestRate", "plane-set retrace period");
            kv.Ignore("m_flCollisionConfirmationSpeed", "plane-set confirmation traces find the same ground");
            kv.Ignore("m_nMaxTracesPerFrame", "plane-set confirmation budget");
            kv.Ignore("m_CollisionGroupName", "VRF does not parse the trace set; the ground is the only geometry here");
            radiusScale = kv.FloatInput("m_flRadiusScale", 1f);
            bounceAmount = kv.FloatInput("m_flBounceAmount", 0f);
            slideAmount = kv.FloatInput("m_flSlideAmount", 0f);
            randomDirScale = kv.FloatInput("m_flRandomDirScale", 0f);
            decayBounce = kv.Bool("m_bDecayBounce");
            killOnContact = kv.Bool("m_bKillonContact");
            minimumSpeed = kv.Float("m_flMinSpeed", -1f);
            bounceKilled = kv.Bool("m_bKillonContactBounce");
            setNormal = kv.Bool("m_bSetNormal");
            stickField = kv.Field("m_nStickOnCollisionField", Field.NoneDisabled);
            stopSpeed = kv.FloatInput("m_flStopSpeed", -1f);
            isFinal = !(bounceAmount.IsLiteral && bounceAmount.Eval(null) == 0f) || !(slideAmount.IsLiteral && slideAmount.Eval(null) == 0f);
        }

        public override bool IsFinal => isFinal;

        public override bool Apply(ParticleSystem s, float strength)
        {
            // Detail level ULTRA (VRF's default): the effective mode is the authored one, never disabled by level.
            if (disabled) return false;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var radius = b.TryFloats(Field.Radius);
            float cRadius = b.ConstantFloats[(int)Field.Radius];
            var life = killOnContact || minimumSpeed >= 0f ? b.Floats(Field.LifeDuration) : null;
            var normals = setNormal ? b.Vectors(Field.Normal) : null;
            var stick = stickField != Field.NoneDisabled && Fields.IsVector(stickField) ? b.Vectors(stickField) : null;
            var lookup = s.GroundHeight;
            float dt = s.FrameTime;
            bool bouncePer = bounceAmount.IsPerParticle, slidePer = slideAmount.IsPerParticle, scatterPer = randomDirScale.IsPerParticle;
            bool radScalePer = radiusScale.IsPerParticle, stopSpeedPer = stickField != Field.NoneDisabled && stopSpeed.IsPerParticle;
            float constBounce = bouncePer ? 0f : bounceAmount.Eval(s);
            float constSlide = slidePer ? 0f : slideAmount.Eval(s);
            float constScatter = scatterPer ? 0f : randomDirScale.Eval(s);
            float constRadScale = radScalePer ? 0f : radiusScale.Eval(s);
            float constStopStep = stickField != Field.NoneDisabled && !stopSpeedPer ? stopSpeed.Eval(s) * dt : 0f;
            bool anyBlockPer = bouncePer || slidePer || scatterPer;
            bool hitAny = false, blockBounces = !anyBlockPer && (constBounce > 0f || constSlide > 0f), blockScatters = !anyBlockPer && constScatter > 0f, scatterDrawn = false;
            Span<Vector3> scatterPoints = stackalloc Vector3[BlockSize];
            Span<float> blockB = stackalloc float[BlockSize];
            Span<float> blockSl = stackalloc float[BlockSize];
            Span<float> blockSc = stackalloc float[BlockSize];
            for (int i = 0; i < b.Count; i++)
            {
                int lane = i & (BlockSize - 1);
                if (lane == 0)
                {
                    scatterDrawn = false;
                    if (anyBlockPer)
                    {
                        int end = Math.Min(i + BlockSize, b.Count);
                        blockBounces = (!bouncePer && constBounce > 0f) || (!slidePer && constSlide > 0f);
                        blockScatters = !scatterPer && constScatter > 0f;
                        for (int j = i; j < end; j++)
                        {
                            int jl = j - i;
                            float bv = bouncePer ? bounceAmount.Eval(s, j) : constBounce;
                            float slv = slidePer ? slideAmount.Eval(s, j) : constSlide;
                            float scv = scatterPer ? randomDirScale.Eval(s, j) : constScatter;
                            if (bouncePer) blockB[jl] = bv;
                            if (slidePer) blockSl[jl] = slv;
                            if (scatterPer) blockSc[jl] = scv;
                            blockBounces |= bv > 0f || slv > 0f;
                            blockScatters |= scv > 0f;
                        }
                    }
                }
                float bounce = bouncePer ? blockB[lane] : constBounce;
                float slide = slidePer ? blockSl[lane] : constSlide;
                float scatter = scatterPer ? blockSc[lane] : constScatter;
                var stuckAt = stick != null ? stick[i] : Vector3.Zero;
                if (stuckAt.LengthSquared() > 0f) { pos[i] = stuckAt; prev[i] = stuckAt; continue; }
                var previous = prev[i];
                var step = pos[i] - previous;
                float stepLengthSq = step.LengthSquared();
                if (stepLengthSq <= PMath.FloatEpsilon) continue;
                float stepLength = MathF.Sqrt(stepLengthSq);
                var direction = step / stepLength;
                float halfRadius = (radius != null ? radius[i] : cRadius) * (radScalePer ? radiusScale.Eval(s, i) : constRadScale) * 0.5f;
                if (!PMath.TraceGround(lookup, previous, pos[i] + direction * halfRadius, out float fraction)) continue;
                hitAny = true;
                float remaining = Math.Max(0f, 1f - fraction);
                if ((!killOnContact || bounceKilled) && blockBounces && blockScatters && !scatterDrawn)
                {
                    for (int k = 0; k < BlockSize; k++) scatterPoints[k] = s.Random.InUnitBall(out _);
                    scatterDrawn = true;
                }
                bool tooSlow = minimumSpeed >= 0f && stepLength < minimumSpeed * dt;
                var contact = previous + step * fraction;
                var normal = lookup != null && (blockBounces || setNormal)
                    ? PMath.GroundNormal(lookup, contact.X, contact.Y)
                    : Vector3.UnitZ;
                if (killOnContact)
                {
                    if (minimumSpeed < 0f || tooSlow) life[i] = 0f;
                    pos[i] = contact;
                    prev[i] = contact;
                }
                else if (tooSlow) life[i] = 0f;
                bool writeNormal = setNormal;
                if (!killOnContact || bounceKilled)
                {
                    if (blockBounces)
                    {
                        var reflected = Vector3.Reflect(direction, normal);
                        if (blockScatters) reflected = PMath.SafeNormalize(reflected + scatterPoints[lane] * scatter);
                        if (decayBounce) reflected *= stepLength;
                        var outgoing = reflected * bounce + (step - Vector3.Dot(step, normal) * normal) * slide;
                        pos[i] = contact + outgoing * remaining;
                        prev[i] = pos[i] - outgoing;
                    }
                    else pos[i] = contact;
                    if (stickField != Field.NoneDisabled)
                    {
                        float stop = stopSpeedPer ? stopSpeed.Eval(s, i) * dt : constStopStep;
                        bool stopped = !(stop >= 0f && Vector3.DistanceSquared(pos[i], prev[i]) >= stop * stop);
                        if (stopped && stick != null) stick[i] = pos[i];
                        writeNormal = stopped && setNormal;
                    }
                }
                if (writeNormal) normals[i] = normal;
            }
            return hitAny;
        }
    }

    sealed class PlanarConstraint : Constraint
    {
        readonly Vector3 pointOnPlane, planeNormal;
        readonly int cp;
        readonly bool globalOrigin, globalNormal, useOldCode;
        readonly FloatInput radiusScale, maximumDistance;

        public PlanarConstraint(Kv kv) : base(kv)
        {
            pointOnPlane = kv.Vec("m_PointOnPlane");
            planeNormal = kv.Vec("m_PlaneNormal", Vector3.UnitZ);
            cp = kv.Int("m_nControlPointNumber");
            globalOrigin = kv.Bool("m_bGlobalOrigin");
            globalNormal = kv.Bool("m_bGlobalNormal");
            radiusScale = kv.FloatInput("m_flRadiusScale", 1f);
            maximumDistance = kv.FloatInput("m_flMaximumDistanceToCP", -1f);
            useOldCode = kv.Bool("m_bUseOldCode", true);
        }

        public override bool Apply(ParticleSystem s, float strength)
        {
            ref readonly var c = ref s.ControlPointRef(cp);
            var origin = globalOrigin ? pointOnPlane : Vector3.Transform(pointOnPlane, c.Transform);
            var normal = globalNormal ? planeNormal : Vector3.TransformNormal(planeNormal, c.Rotation);
            if (normal.LengthSquared() <= 1e-12f) return false;
            normal = Vector3.Normalize(normal);
            float maxDistance = maximumDistance.Eval(s);
            float maxDistanceSq = maxDistance * maxDistance;
            bool radScalePer = radiusScale.IsPerParticle;
            float constRadScale = radScalePer ? 0f : radiusScale.Eval(s);
            bool moved = false;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var radius = b.Floats(Field.Radius);
            Span<float> depths = stackalloc float[4];
            for (int blockStart = 0; blockStart < b.Count; blockStart += 4)
            {
                int length = Math.Min(4, b.Count - blockStart);
                bool anyHeld = false;
                for (int lane = 0; lane < length; lane++)
                {
                    int i = blockStart + lane;
                    depths[lane] = Vector3.Dot(pos[i] - origin, normal) - radius[i] * (radScalePer ? radiusScale.Eval(s, i) : constRadScale);
                    bool withinReach = maxDistance <= 0f || Vector3.DistanceSquared(pos[i], origin) < maxDistanceSq;
                    if (!useOldCode && !withinReach) depths[lane] = 0f;
                    anyHeld |= depths[lane] < 0f && withinReach;
                }
                if (!anyHeld) continue;
                for (int lane = 0; lane < length; lane++)
                    if (depths[lane] < 0f) { pos[blockStart + lane] -= normal * depths[lane]; moved = true; }
            }
            return moved;
        }
    }

    sealed class ConstrainDistance : Constraint
    {
        const float CenterJitter = 0.001f;
        readonly FloatInput minDistance, maxDistance;
        readonly TransformInput transform;
        readonly VectorInput centerOffset;
        readonly bool globalCenter;

        public ConstrainDistance(Kv kv) : base(kv)
        {
            minDistance = kv.FloatInput("m_fMinDistance", 0f);
            maxDistance = kv.FloatInput("m_fMaxDistance", 100f);
            transform = kv.TransformInput("m_nControlPointNumber", TransformInput.Cp0);
            centerOffset = kv.VectorInput("m_CenterOffset", Vector3.Zero);
            globalCenter = kv.Bool("m_bGlobalCenter");
        }

        public override bool Apply(ParticleSystem s, float strength)
        {
            var offset = centerOffset.Eval(s);
            var center = globalCenter ? offset : Vector3.Transform(offset, transform.Next(s));
            float min = minDistance.Eval(s);
            float max = maxDistance.Eval(s);
            if (max < 0f) max = float.MaxValue;
            bool hasMin = min > 0f;
            float minSq = min * min;
            float maxSq = max * max;
            bool moved = false;
            var pos = s.Particles.Vectors(Field.Position);
            int count = s.Particles.Count;
            Span<Vector3> deltas = stackalloc Vector3[4];
            for (int blockStart = 0; blockStart < count; blockStart += 4)
            {
                int length = Math.Min(4, count - blockStart);
                bool anyOutside = false, anyAtCenter = false;
                for (int lane = 0; lane < length; lane++)
                {
                    deltas[lane] = pos[blockStart + lane] - center;
                    float d2 = deltas[lane].LengthSquared();
                    anyOutside |= d2 < minSq || d2 > maxSq;
                    anyAtCenter |= d2 <= 0f;
                }
                if (!anyOutside) continue;
                bool reseed = hasMin && anyAtCenter;
                for (int lane = 0; lane < length; lane++)
                {
                    var delta = deltas[lane];
                    float d2 = delta.LengthSquared();
                    bool outside = d2 < minSq || d2 > maxSq;
                    if (!outside && !reseed) continue;
                    if (reseed)
                    {
                        delta = d2 <= 0f
                            ? new Vector3(s.Random.Between(-CenterJitter, CenterJitter), s.Random.Between(-CenterJitter, CenterJitter), s.Random.Between(-CenterJitter, CenterJitter))
                            : new Vector3(delta.X);
                    }
                    float newD2 = delta.LengthSquared();
                    if (newD2 <= 0f) continue;
                    float target = hasMin && d2 < minSq ? min : max;
                    var next = outside ? center + delta * (target / MathF.Sqrt(newD2)) : center + delta;
                    if (next != pos[blockStart + lane])
                    {
                        pos[blockStart + lane] = next;
                        moved = true;
                    }
                }
            }
            return moved;
        }
    }
}
