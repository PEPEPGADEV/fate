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
        readonly string collisionMode, collisionModeMin;
        readonly FloatInput radiusScale, bounceAmount, slideAmount, randomDirScale, stopSpeed;
        readonly bool decayBounce, killOnContact, bounceKilled, setNormal;
        readonly float minimumSpeed;
        readonly Field stickField;
        readonly bool isFinal;

        public WorldTraceConstraint(Kv kv) : base(kv)
        {
            collisionMode = kv.Str("m_nCollisionMode", "COLLISION_MODE_PER_PARTICLE_TRACE");
            collisionModeMin = kv.Str("m_nCollisionModeMin", "COLLISION_MODE_DISABLED");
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

        static int ModeIndex(string mode) => mode switch
        {
            "COLLISION_MODE_DISABLED" => -1,
            "COLLISION_MODE_INITIAL_TRACE_DOWN" => 0,
            "COLLISION_MODE_PER_FRAME_PLANESET" => 1,
            "COLLISION_MODE_USE_NEAREST_TRACE" => 2,
            _ => 3,
        };

        /// <summary>A segment against the ground heightfield (z = 0 fallback), hit only when it starts above and crosses it.</summary>
        static bool TraceGround(ParticleSystem s, Vector3 start, Vector3 end, out float fraction, out float groundZ)
        {
            fraction = 1f;
            var lookup = s.GroundHeight;
            float gs = lookup != null ? lookup(start.X, start.Y) : 0f;
            float ge = lookup != null ? lookup(end.X, end.Y) : 0f;
            groundZ = ge;
            if (start.Z <= gs || end.Z > ge) return false;
            float d0 = start.Z - gs;
            float d1 = ge - end.Z;
            fraction = d0 / MathF.Max(d0 + d1, 1e-6f);
            return true;
        }

        public override bool Apply(ParticleSystem s, float strength)
        {
            // Detail level ULTRA (VRF's default): the effective mode is the authored one, never disabled by level.
            int mode = Math.Min(ModeIndex(collisionMode), 3);
            if (mode < 0) return false;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var radius = b.Floats(Field.Radius);
            var life = b.Floats(Field.LifeDuration);
            var normals = b.Vectors(Field.Normal);
            var stick = stickField != Field.NoneDisabled && Fields.IsVector(stickField) ? b.Vectors(stickField) : null;
            var lookup = s.GroundHeight;
            float dt = s.FrameTime;
            bool hitAny = false, blockBounces = false, blockScatters = false, scatterDrawn = false;
            var scatterPoints = new Vector3[BlockSize];
            for (int i = 0; i < b.Count; i++)
            {
                if (i % BlockSize == 0)
                {
                    int end = Math.Min(i + BlockSize, b.Count);
                    blockBounces = blockScatters = scatterDrawn = false;
                    for (int j = i; j < end; j++)
                    {
                        blockBounces |= bounceAmount.Eval(s, j) > 0f || slideAmount.Eval(s, j) > 0f;
                        blockScatters |= randomDirScale.Eval(s, j) > 0f;
                    }
                }
                float bounce = bounceAmount.Eval(s, i), slide = slideAmount.Eval(s, i), scatter = randomDirScale.Eval(s, i);
                var stuckAt = stick != null ? stick[i] : Vector3.Zero;
                if (stuckAt.LengthSquared() > 0f) { pos[i] = stuckAt; prev[i] = stuckAt; continue; }
                var previous = prev[i];
                var step = pos[i] - previous;
                float stepLengthSq = step.LengthSquared();
                if (stepLengthSq <= PMath.FloatEpsilon) continue;
                float stepLength = MathF.Sqrt(stepLengthSq);
                var direction = step / stepLength;
                float halfRadius = radius[i] * radiusScale.Eval(s, i) * 0.5f;
                if (!TraceGround(s, previous, pos[i] + direction * halfRadius, out float fraction, out _)) continue;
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
                    ? PositionPlaceOnGround.GroundNormal(lookup, contact.X, contact.Y)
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
                        if (blockScatters) reflected = Init.SafeNormalize(reflected + scatterPoints[i % BlockSize] * scatter);
                        if (decayBounce) reflected *= stepLength;
                        var outgoing = reflected * bounce + (step - Vector3.Dot(step, normal) * normal) * slide;
                        pos[i] = contact + outgoing * remaining;
                        prev[i] = pos[i] - outgoing;
                    }
                    else pos[i] = contact;
                    if (stickField != Field.NoneDisabled)
                    {
                        float stop = stopSpeed.Eval(s, i) * dt;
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
            var c = s.ControlPoint(cp);
            var origin = globalOrigin ? pointOnPlane : Vector3.Transform(pointOnPlane, c.Transform);
            var normal = globalNormal ? planeNormal : Vector3.TransformNormal(planeNormal, c.Rotation);
            if (normal.LengthSquared() <= 1e-12f) return false;
            normal = Vector3.Normalize(normal);
            float maxDistance = maximumDistance.Eval(s);
            bool moved = false;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var radius = b.Floats(Field.Radius);
            var depths = new float[4];
            for (int blockStart = 0; blockStart < b.Count; blockStart += 4)
            {
                int length = Math.Min(4, b.Count - blockStart);
                bool anyHeld = false;
                for (int lane = 0; lane < length; lane++)
                {
                    int i = blockStart + lane;
                    depths[lane] = Vector3.Dot(pos[i] - origin, normal) - radius[i] * radiusScale.Eval(s, i);
                    bool withinReach = maxDistance <= 0f || Vector3.DistanceSquared(pos[i], origin) < maxDistance * maxDistance;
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
}
