// Created by ChatGPT/Codex. Ported from ValveResourceFormat (MIT).
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class SetToCP : Operator
    {
        readonly int controlPoint;
        readonly Vector3 offset;
        readonly bool local;
        public SetToCP(Kv kv) : base(kv)
        {
            controlPoint = kv.Int("m_nControlPointNumber");
            offset = kv.Vec("m_vecOffset");
            local = kv.Bool("m_bOffsetLocal");
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            var cp = s.ControlPoint(controlPoint);
            var position = cp.Position + (local ? Vector3.TransformNormal(offset, cp.Rotation) : offset);
            var b = s.Particles;
            var positions = b.Vectors(Field.Position);
            var previous = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++) positions[i] = previous[i] = position;
        }
    }

    /// <summary>VRF MovementPlaceOnGround, tracing against <see cref="ParticleSystem.GroundHeight"/> (z = 0 fallback).</summary>
    sealed class MovementPlaceOnGround : Operator
    {
        readonly FloatInput offset;
        readonly float maxTraceLength, tolerance, traceOffset, lerpRate;
        readonly VectorInput direction;
        readonly int ref1, ref2, lerpCp, preserveCp;
        readonly string missBehavior;
        readonly bool setNormal, scaleOffset, retraceOnMove, interpolates;
        sealed class State
        {
            public Vector3 Ref1 = new Vector3(float.MaxValue), Ref2 = new Vector3(float.MaxValue), Lerp = new Vector3(float.MaxValue);
            public float RetraceTime;
        }

        public MovementPlaceOnGround(Kv kv) : base(kv)
        {
            offset = kv.FloatInput("m_flOffset", 0f);
            maxTraceLength = kv.Float("m_flMaxTraceLength", 128f);
            tolerance = kv.Float("m_flTolerance", 32f);
            direction = kv.VectorInput("m_vecTraceDir", -Vector3.UnitZ);
            traceOffset = kv.Float("m_flTraceOffset", 64f);
            lerpRate = kv.Float("m_flLerpRate");
            ref1 = kv.Int("m_nRefCP1", -1); ref2 = kv.Int("m_nRefCP2", -1);
            lerpCp = kv.Int("m_nLerpCP", -1); preserveCp = kv.Int("m_nPreserveOffsetCP", -1);
            missBehavior = kv.Str("m_nTraceMissBehavior", "PARTICLE_TRACE_MISS_BEHAVIOR_TRACE_END");
            setNormal = kv.Bool("m_bSetNormal"); scaleOffset = kv.Bool("m_bScaleOffset");
            retraceOnMove = (ref1 >= 0 || ref2 >= 0 || lerpCp >= 0) && tolerance > 0f;
            interpolates = lerpCp >= 0 || lerpRate > 0f;
            kv.Ignore("m_CollisionGroupName", "the ground plane is the only geometry");
            kv.Ignore("m_bIncludeWater", "no water in the arena");
        }

        bool Moved(ParticleSystem s, int cp, ref Vector3 last)
        {
            if (cp < 0) return false;
            var position = s.ControlPoint(cp).Position;
            if (Vector3.DistanceSquared(position, last) <= tolerance * tolerance) return false;
            last = position;
            return true;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            bool retrace = false;
            if (retraceOnMove)
            {
                if (Moved(s, ref1, ref state.Ref1)) { retrace = true; state.RetraceTime = s.Age; }
                if (Moved(s, ref2, ref state.Ref2)) { retrace = true; state.RetraceTime = s.Age; }
                Moved(s, lerpCp, ref state.Lerp);
            }
            else if (!interpolates) retrace = true;
            float interpolation = 0f;
            if (interpolates)
            {
                if (lerpRate > 0f)
                {
                    interpolation = PMath.RemapValClamped(s.Age, state.RetraceTime, state.RetraceTime + lerpRate, 0f, 1f);
                    if (interpolation == 1f && !retraceOnMove) { retrace = true; state.RetraceTime = s.Age; }
                }
                else if (lerpCp >= 0)
                {
                    float moved = Vector3.Distance(s.ControlPoint(lerpCp).Position, state.Lerp) / tolerance;
                    interpolation = float.IsNaN(moved) ? 0f : Math.Min(1f, moved);
                }
            }
            else if (!retrace) return;

            var b = s.Particles;
            var positions = b.Vectors(Field.Position); var previous = b.Vectors(Field.PositionPrevious);
            var targets = b.Vectors(Field.HitboxOffsetPosition); var life = b.Floats(Field.LifeDuration);
            var normals = b.Vectors(Field.Normal); var radii = b.Floats(Field.Radius);
            var initialPrevious = b.InitialVectors(Field.PositionPrevious);
            var initialOffsets = b.InitialVectors(Field.HitboxOffsetPosition);
            var initialPositions = b.InitialVectors(Field.Position);
            var lookup = s.GroundHeight;
            float preservedHeight = preserveCp >= 0 ? s.ControlPoint(preserveCp).Position.Z : 0f;
            for (int i = 0; i < b.Count; i++)
            {
                var dir = Init.SafeNormalize(direction.Eval(s, i));
                var position = positions[i]; var velocity = position - previous[i];
                var from = interpolates ? initialPrevious[i] : Vector3.Zero;
                var to = targets[i];
                float lift = offset.Eval(s, i) * (scaleOffset ? radii[i] : 1f);
                float length = missBehavior == "PARTICLE_TRACE_MISS_BEHAVIOR_NONE" ? maxTraceLength : Math.Max(maxTraceLength, lift + traceOffset);
                if (preserveCp >= 0)
                {
                    var preserved = initialOffsets[i];
                    if (preserved.X == 0f) initialOffsets[i] = preserved = new Vector3(1f, preserved.Y, initialPositions[i].Z - preservedHeight);
                    lift += preserved.Z;
                }
                bool traceThis = retrace;
                if (interpolates && to == Vector3.Zero) { traceThis = true; from = to = position; }
                if (traceThis)
                {
                    var start = position - dir * traceOffset; var end = start + dir * length;
                    bool hit = PositionPlaceOnGround.TraceGround(lookup, start, end, out float fraction);
                    var hitPosition = hit ? start + (end - start) * fraction : end;
                    var normal = hit
                        ? (setNormal && lookup != null ? PositionPlaceOnGround.GroundNormal(lookup, hitPosition.X, hitPosition.Y) : Vector3.UnitZ)
                        : Vector3.Zero;
                    if (!hit && missBehavior == "PARTICLE_TRACE_MISS_BEHAVIOR_NONE") continue;
                    if (!hit && missBehavior == "PARTICLE_TRACE_MISS_BEHAVIOR_KILL") life[i] = -1f;
                    else
                    {
                        var target = hitPosition + (setNormal ? normal * lift : -dir * lift);
                        if (setNormal) normals[i] = normal;
                        if (!interpolates) { positions[i] = target; previous[i] = target - velocity; continue; }
                        initialPrevious[i] = to; targets[i] = target; from = to; to = target;
                    }
                }
                if (interpolates)
                {
                    var axes = Vector3.Abs(dir);
                    var placed = Vector3.Lerp(from, to, interpolation) * axes + (Vector3.One - axes) * position;
                    positions[i] = placed; previous[i] = placed - velocity;
                }
            }
        }
    }
}
