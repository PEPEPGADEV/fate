using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    public enum ParticleOrientationType
    {
        PARTICLE_ORIENTATION_NONE = 0, PARTICLE_ORIENTATION_VELOCITY = 1, PARTICLE_ORIENTATION_NORMAL = 2, PARTICLE_ORIENTATION_ROTATION = 4,
    }

    sealed class PinParticleToCP : Operator
    {
        enum Selection : byte { First, Last, Number }
        enum BreakType : byte { None, Speed, CollectionAge, FloatValue, Neighbor, Farthest, First, Last, Center, Cp, CpPairEither, CpPairBoth }

        readonly int cp, breakCp, breakCp2;
        readonly VectorInput offset;
        readonly FloatInput number, stretch, speed, age, breakValue, interpolation;
        readonly bool local, retainVelocity;
        readonly Selection selection;
        readonly BreakType breakType;
        sealed class State : IReusableState
        {
            public bool Broken;
            public float Distance = -1f;
            public int Pinned = -1, Reference = -1, Id = -1;
            public Vector3 Velocity = new Vector3(float.MaxValue);
            public void Reset()
            {
                Broken = false;
                Distance = -1f;
                Pinned = Reference = Id = -1;
                Velocity = new Vector3(float.MaxValue);
            }
        }

        public PinParticleToCP(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            cp = kv.Int("m_nControlPointNumber");
            offset = kv.VectorInput("m_vecOffset", Vector3.Zero);
            local = kv.Bool("m_bOffsetLocal", true);
            selection = kv.Str("m_nParticleSelection", "PARTICLE_SELECTION_FIRST") switch
            {
                "PARTICLE_SELECTION_LAST" => Selection.Last,
                "PARTICLE_SELECTION_NUMBER" => Selection.Number,
                _ => Selection.First,
            };
            number = kv.FloatInput("m_nParticleNumber", 0f);
            breakType = kv.Str("m_nPinBreakType", "PARTICLE_PIN_DISTANCE_NONE") switch
            {
                "PARTICLE_PIN_SPEED" => BreakType.Speed,
                "PARTICLE_PIN_COLLECTION_AGE" => BreakType.CollectionAge,
                "PARTICLE_PIN_FLOAT_VALUE" => BreakType.FloatValue,
                "PARTICLE_PIN_DISTANCE_NEIGHBOR" => BreakType.Neighbor,
                "PARTICLE_PIN_DISTANCE_FARTHEST" => BreakType.Farthest,
                "PARTICLE_PIN_DISTANCE_FIRST" => BreakType.First,
                "PARTICLE_PIN_DISTANCE_LAST" => BreakType.Last,
                "PARTICLE_PIN_DISTANCE_CENTER" => BreakType.Center,
                "PARTICLE_PIN_DISTANCE_CP" => BreakType.Cp,
                "PARTICLE_PIN_DISTANCE_CP_PAIR_EITHER" => BreakType.CpPairEither,
                "PARTICLE_PIN_DISTANCE_CP_PAIR_BOTH" => BreakType.CpPairBoth,
                _ => BreakType.None,
            };
            stretch = kv.FloatInput("m_flBreakDistance", 1.75f);
            speed = kv.FloatInput("m_flBreakSpeed", 0f);
            age = kv.FloatInput("m_flAge", 0f);
            breakCp = kv.Int("m_nBreakControlPointNumber", -1);
            breakCp2 = kv.Int("m_nBreakControlPointNumber2", -1);
            breakValue = kv.FloatInput("m_flBreakValue", 0f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
            retainVelocity = kv.Bool("m_bRetainInitialVelocity");
        }

        public override ulong RequiredInitialFields =>
            (selection == Selection.Last && retainVelocity ? Mask(Field.Position) | Mask(Field.PositionPrevious) : 0UL)
            | (breakType >= BreakType.Neighbor ? Mask(Field.Position) : 0UL);

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            var b = s.Particles;
            if (state.Broken || b.Count == 0) return;
            ref readonly var point = ref s.ControlPointRef(cp);
            int n = (int)number.Eval(s), previous = state.Pinned;
            if (selection == Selection.Number)
            {
                state.Pinned = Math.Clamp(n, -1, b.Count - 1);
                if (previous >= 0 && previous != state.Pinned && previous < b.Count) b.Floats(Field.ForceScale)[previous] = 1f;
            }
            else if (selection == Selection.Last)
            {
                state.Pinned = Math.Clamp(b.Count - n - 1, 0, b.Count - 1);
                int id = s.ParticleId(state.Pinned);
                if (id != state.Id)
                {
                    int released = -1;
                    for (int i = b.Count - 1; i >= 0; i--) if (s.ParticleId(i) == state.Id) { released = i; break; }
                    state.Id = id;
                    if (released >= 0)
                    {
                        b.Floats(Field.ForceScale)[released] = 1f;
                        if (retainVelocity)
                        {
                            b.Vectors(Field.PositionPrevious)[released] -= Vector3.TransformNormal(state.Velocity, point.Rotation) * s.FrameTime;
                            state.Velocity = LocalInitialVelocity(s, point, state.Pinned);
                        }
                    }
                    else if (retainVelocity && state.Velocity == new Vector3(float.MaxValue))
                        state.Velocity = LocalInitialVelocity(s, point, state.Pinned);
                }
            }
            else state.Pinned = Math.Clamp(n, 0, b.Count - 1);
            if (state.Pinned < 0) return;
            state.Reference = breakType switch
            {
                BreakType.Neighbor => selection == Selection.First ? state.Pinned + 1 : state.Pinned - 1,
                BreakType.Farthest => b.Count - state.Pinned <= b.Count / 2 ? 0 : b.Count - 1,
                BreakType.First => 0,
                BreakType.Last => b.Count - 1,
                _ => state.Reference,
            };
            state.Reference = Math.Clamp(state.Reference, 0, b.Count - 1);
            if (Broken(s, point, state))
            {
                b.Floats(Field.ForceScale)[state.Pinned] = 1f;
                state.Broken = true;
                return;
            }
            b.Floats(Field.ForceScale)[state.Pinned] = 0f;
            var delta = offset.Eval(s);
            var target = point.Position + (local ? Vector3.TransformNormal(delta, point.Rotation) : delta);
            var positions = b.Vectors(Field.Position);
            int index = state.Pinned;
            positions[index] = Vector3.Lerp(positions[index], target, interpolation.Eval(s, index));
            b.Vectors(Field.PositionPrevious)[index] = positions[index];
        }

        static Vector3 LocalInitialVelocity(ParticleSystem s, ControlPoint cp, int index)
        {
            var b = s.Particles;
            var delta = b.InitialVectors(Field.Position)[index] - b.InitialVectors(Field.PositionPrevious)[index];
            var velocity = s.PreviousStep > 0f ? delta / s.PreviousStep : Vector3.Zero;
            return new Vector3(Vector3.Dot(velocity, cp.Forward), Vector3.Dot(velocity, cp.Left), Vector3.Dot(velocity, cp.Up));
        }

        bool Broken(ParticleSystem s, ControlPoint point, State state)
        {
            if (breakType == BreakType.None) return false;
            if (breakType == BreakType.Speed) return s.FrameTime > 0f
                && (point.Position - s.PreviousControlPointRef(cp).Position).Length() / s.FrameTime > speed.Eval(s);
            if (breakType == BreakType.CollectionAge) return s.Age > age.Eval(s);
            if (breakType == BreakType.FloatValue) return breakValue.Eval(s) >= 1f;
            float maximum = stretch.Eval(s);
            if (maximum <= -1f) return false;
            if (state.Distance == -1f) state.Distance = Distance(s, point, state, true);
            return state.Distance > 0f && Distance(s, point, state, false) / state.Distance > maximum;
        }

        float Distance(ParticleSystem s, ControlPoint point, State state, bool initial)
        {
            var positions = initial ? s.Particles.InitialVectors(Field.Position) : s.Particles.Vectors(Field.Position);
            var pinned = positions[state.Pinned];
            if (breakType == BreakType.Cp)
                return breakCp < 0 ? 0f : Vector3.Distance(point.Position, s.ControlPointRef(breakCp).Position);
            if (breakType == BreakType.CpPairEither || breakType == BreakType.CpPairBoth)
            {
                if (breakCp < 0 || breakCp2 < 0) return 0f;
                float a = Vector3.Distance(point.Position, s.ControlPointRef(breakCp).Position);
                float z = Vector3.Distance(point.Position, s.ControlPointRef(breakCp2).Position);
                return breakType == BreakType.CpPairEither ? Math.Max(a, z) : Math.Min(a, z);
            }
            if (breakType == BreakType.Center)
            {
                // shortcut: bounds use live particle positions; add renderer-expanded bounds if a pin needs that break mode.
                var live = s.Particles.Vectors(Field.Position);
                var min = live[0];
                var max = live[0];
                for (int i = 1; i < s.Particles.Count; i++) { min = Vector3.Min(min, live[i]); max = Vector3.Max(max, live[i]); }
                return Vector3.Distance(pinned, (min + max) * 0.5f);
            }
            return Vector3.Distance(pinned, positions[state.Reference]);
        }
    }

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
            ref readonly var cp = ref s.ControlPointRef(controlPoint);
            var position = cp.Position + (local ? Vector3.TransformNormal(offset, cp.Rotation) : offset);
            var b = s.Particles;
            var positions = b.Vectors(Field.Position);
            var previous = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++) positions[i] = previous[i] = position;
        }
    }

    sealed class MovementPlaceOnGround : Operator
    {
        enum MissBehavior : byte { TraceEnd, None, Kill }

        readonly FloatInput offset;
        readonly float maxTraceLength, tolerance, traceOffset, lerpRate;
        readonly VectorInput direction;
        readonly Vector3 literalDir;
        readonly int ref1, ref2, lerpCp, preserveCp;
        readonly MissBehavior missBehavior;
        readonly bool setNormal, scaleOffset, retraceOnMove, interpolates;
        sealed class State : IReusableState
        {
            public Vector3 Ref1 = new Vector3(float.MaxValue), Ref2 = new Vector3(float.MaxValue), Lerp = new Vector3(float.MaxValue);
            public float RetraceTime;
            public void Reset() { Ref1 = Ref2 = Lerp = new Vector3(float.MaxValue); RetraceTime = 0f; }
        }

        public MovementPlaceOnGround(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            offset = kv.FloatInput("m_flOffset", 0f);
            maxTraceLength = kv.Float("m_flMaxTraceLength", 128f);
            tolerance = kv.Float("m_flTolerance", 32f);
            direction = kv.VectorInput("m_vecTraceDir", -Vector3.UnitZ);
            if (direction.IsLiteral) literalDir = PMath.SafeNormalize(direction.Eval(null));
            traceOffset = kv.Float("m_flTraceOffset", 64f);
            lerpRate = kv.Float("m_flLerpRate");
            ref1 = kv.Int("m_nRefCP1", -1);
            ref2 = kv.Int("m_nRefCP2", -1);
            lerpCp = kv.Int("m_nLerpCP", -1);
            preserveCp = kv.Int("m_nPreserveOffsetCP", -1);
            missBehavior = kv.Str("m_nTraceMissBehavior", "PARTICLE_TRACE_MISS_BEHAVIOR_TRACE_END") switch
            {
                "PARTICLE_TRACE_MISS_BEHAVIOR_NONE" => MissBehavior.None,
                "PARTICLE_TRACE_MISS_BEHAVIOR_KILL" => MissBehavior.Kill,
                _ => MissBehavior.TraceEnd,
            };
            setNormal = kv.Bool("m_bSetNormal");
            scaleOffset = kv.Bool("m_bScaleOffset");
            retraceOnMove = (ref1 >= 0 || ref2 >= 0 || lerpCp >= 0) && tolerance > 0f;
            interpolates = lerpCp >= 0 || lerpRate > 0f;
            kv.Ignore("m_CollisionGroupName", "the ground plane is the only geometry");
            kv.Ignore("m_bIncludeWater", "no water in the arena");
        }

        public override ulong RequiredInitialFields =>
            (interpolates ? Mask(Field.PositionPrevious) : 0UL)
            | (preserveCp >= 0 ? Mask(Field.HitboxOffsetPosition) | Mask(Field.Position) : 0UL);

        bool Moved(ParticleSystem s, int cp, ref Vector3 last)
        {
            if (cp < 0) return false;
            var position = s.ControlPointRef(cp).Position;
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
                    float moved = Vector3.Distance(s.ControlPointRef(lerpCp).Position, state.Lerp) / tolerance;
                    interpolation = float.IsNaN(moved) ? 0f : Math.Min(1f, moved);
                }
            }
            else if (!retrace) return;

            var b = s.Particles;
            var positions = b.Vectors(Field.Position);
            var previous = b.Vectors(Field.PositionPrevious);
            var targets = interpolates ? b.Vectors(Field.HitboxOffsetPosition) : null;
            var life = missBehavior == MissBehavior.Kill ? b.Floats(Field.LifeDuration) : null;
            var normals = setNormal ? b.Vectors(Field.Normal) : null;
            var radii = scaleOffset ? b.Floats(Field.Radius) : null;
            var initialPrevious = interpolates ? b.InitialVectors(Field.PositionPrevious) : null;
            var initialOffsets = preserveCp >= 0 ? b.InitialVectors(Field.HitboxOffsetPosition) : null;
            var initialPositions = preserveCp >= 0 ? b.InitialVectors(Field.Position) : null;
            var lookup = s.GroundHeight;
            float preservedHeight = preserveCp >= 0 ? s.ControlPointRef(preserveCp).Position.Z : 0f;
            bool dirPerParticle = direction.IsPerParticle, offsetPerParticle = offset.IsPerParticle;
            var constDir = dirPerParticle ? Vector3.Zero : (direction.IsLiteral ? literalDir : PMath.SafeNormalize(direction.Eval(s)));
            float constOffset = offsetPerParticle ? 0f : offset.Eval(s);
            for (int i = 0; i < b.Count; i++)
            {
                var dir = dirPerParticle ? PMath.SafeNormalize(direction.Eval(s, i)) : constDir;
                var position = positions[i];
                var velocity = position - previous[i];
                var from = interpolates ? initialPrevious[i] : Vector3.Zero;
                var to = interpolates ? targets[i] : Vector3.Zero;
                float lift = (offsetPerParticle ? offset.Eval(s, i) : constOffset) * (scaleOffset ? radii[i] : 1f);
                float length = missBehavior == MissBehavior.None ? maxTraceLength : Math.Max(maxTraceLength, lift + traceOffset);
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
                    var start = position - dir * traceOffset;
                    var end = start + dir * length;
                    bool hit = PMath.TraceGround(lookup, start, end, out float fraction, liftSubmerged: true);
                    var hitPosition = hit ? start + (end - start) * fraction : end;
                    var normal = hit
                        ? (setNormal && lookup != null ? PMath.GroundNormal(lookup, hitPosition.X, hitPosition.Y) : Vector3.UnitZ)
                        : Vector3.Zero;
                    if (!hit && missBehavior == MissBehavior.None) continue;
                    if (!hit && missBehavior == MissBehavior.Kill) life[i] = -1f;
                    else
                    {
                        var target = hitPosition + (setNormal ? normal * lift : -dir * lift);
                        if (setNormal) normals[i] = normal;
                        if (!interpolates) { positions[i] = target; previous[i] = target - velocity; continue; }
                        initialPrevious[i] = to;
                        targets[i] = target;
                        from = to;
                        to = target;
                    }
                }
                if (interpolates)
                {
                    var axes = Vector3.Abs(dir);
                    var placed = Vector3.Lerp(from, to, interpolation) * axes + (Vector3.One - axes) * position;
                    positions[i] = placed;
                    previous[i] = placed - velocity;
                }
            }
        }
    }

    sealed class NormalLock : Operator
    {
        readonly int controlPoint;
        sealed class State : IReusableState
        {
            public bool HasPrevious;
            public Matrix4x4 Previous;
            public void Reset() { HasPrevious = false; Previous = default; }
        }

        public NormalLock(Kv kv) : base(kv) { AllocateStateSlot(); controlPoint = kv.Int("m_nControlPointNumber"); }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            var current = s.ControlPointRef(controlPoint).Transform;
            if (!state.HasPrevious)
            {
                state.Previous = s.Age > s.FrameTime ? s.PreviousControlPointRef(controlPoint).Transform : current;
                state.HasPrevious = true;
            }
            var delta = Matrix4x4.Invert(state.Previous, out var inverse) ? inverse * current : Matrix4x4.Identity;
            var normals = s.Particles.Vectors(Field.Normal);
            if (s.FrameTime > 0f)
                for (int i = 0; i < s.Particles.Count; i++)
                    normals[i] = Vector3.Lerp(normals[i], Vector3.TransformNormal(normals[i], delta), Math.Min(s.ParticleAge(i), s.FrameTime) / s.FrameTime);
            state.Previous = current;
        }
    }

    sealed class DampenToCP : Operator
    {
        readonly int cp;
        readonly float range, scale;

        public DampenToCP(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nControlPointNumber");
            range = kv.Float("m_flRange", 100f);
            scale = kv.Float("m_flScale", 1f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (range <= 0f) return;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var origin = s.ControlPointRef(cp).Position;
            for (int i = 0; i < b.Count; i++)
            {
                float distance = Vector3.Distance(pos[i], origin);
                if (distance <= range)
                {
                    float factor = distance > 0f || scale > 0f ? MathF.Pow(distance / range, scale) : scale == 0f ? 1f : 0f;
                    if (!float.IsFinite(factor)) factor = 1f;
                    pos[i] = Vector3.Lerp(pos[i], prev[i] + (pos[i] - prev[i]) * factor, strength);
                }
            }
        }
    }

    sealed class MovementRotateParticleAroundAxis : Operator
    {
        readonly VectorInput rotAxis;
        readonly FloatInput rotRate;
        readonly TransformInput transform;
        readonly bool localSpace;

        public MovementRotateParticleAroundAxis(Kv kv) : base(kv)
        {
            rotAxis = kv.VectorInput("m_vecRotAxis", Vector3.UnitZ);
            rotRate = kv.FloatInput("m_flRotRate", 180f);
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(Math.Max(0, kv.Int("m_nCP")), true));
            localSpace = kv.Bool("m_bLocalSpace");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float angle = PMath.Deg(rotRate.Eval(s)) * s.FrameTime;
            var axis = PMath.SafeNormalize(rotAxis.Eval(s), Vector3.UnitZ);
            var t = transform.Next(s);
            if (localSpace) axis = PMath.SafeNormalize(Vector3.TransformNormal(axis, t), Vector3.UnitZ);
            var center = t.Translation;
            var rot = Matrix4x4.CreateFromAxisAngle(axis, angle);
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                pos[i] = Vector3.Lerp(pos[i], center + Vector3.Transform(pos[i] - center, rot), strength);
                prev[i] = Vector3.Lerp(prev[i], center + Vector3.Transform(prev[i] - center, rot), strength);
            }
        }
    }

    sealed class MaintainSequentialPath : Operator
    {
        readonly FloatInput jitter, count, cohesion;
        readonly bool loop, useCount, dynamicCount;
        readonly float tolerance;
        readonly ParticlePath path;
        sealed class State : IReusableState
        {
            public int Index, Step = 1;
            public Vector3 Start = new Vector3(float.MaxValue), End = new Vector3(float.MaxValue);
            public void Reset() { Index = 0; Step = 1; Start = End = new Vector3(float.MaxValue); }
        }

        public MaintainSequentialPath(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            jitter = kv.FloatInput("m_fMaxDistance", 0f);
            count = kv.FloatInput("m_flNumToAssign", 100f);
            cohesion = kv.FloatInput("m_flCohesionStrength", 1f);
            loop = kv.Bool("m_bLoop", true);
            useCount = kv.Bool("m_bUseParticleCount");
            dynamicCount = kv.Raw("m_flNumToAssign") is Dictionary<string, object> d && new Kv(d).Str("m_nType", "PF_TYPE_LITERAL") != "PF_TYPE_LITERAL";
            tolerance = kv.Float("m_flTolerance");
            path = new ParticlePath(kv);
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            var start = s.ControlPointRef(path.Start).Position;
            var end = s.ControlPointRef(path.End).Position;
            if (tolerance > 0f)
            {
                if (Vector3.DistanceSquared(start, state.Start) < tolerance * tolerance && Vector3.DistanceSquared(end, state.End) < tolerance * tolerance) return;
                state.Start = start;
                state.End = end;
            }
            if (useCount || dynamicCount) state.Index = 0;
            var b = s.Particles;
            float n = useCount ? b.Count : count.Eval(s), step = n <= 1f ? 0f : 1f / (n - 1f);
            float max = jitter.Eval(s), retention = 1f - cohesion.Eval(s);
            var curve = path.Points(s, path.Start, path.End, s.Age);
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                int slot = state.Index;
                if (slot >= n || slot < 0)
                {
                    if (loop) state.Index = slot = 0;
                    else { state.Step = -state.Step; state.Index = slot = Math.Max(Math.Min(slot, (int)n - 1), 1); }
                }
                var target = ParticlePath.Evaluate(curve, slot * step);
                pos[i] = Pull(pos[i], target, max, retention);
                prev[i] = Pull(prev[i], target, max, retention);
                state.Index += state.Step;
            }
        }

        static Vector3 Pull(Vector3 position, Vector3 target, float max, float retention)
        {
            var offset = position - target;
            float length = offset.Length();
            return length > 0f ? target + offset / length * (Math.Min(length, max) * retention) : target;
        }
    }

    sealed class LockToSavedSequentialPath : Operator
    {
        readonly ParticlePath path;
        readonly bool pairs, v2;
        sealed class State : IReusableState
        {
            public readonly (Vector3 start, Vector3 mid, Vector3 end)?[] Previous = new (Vector3, Vector3, Vector3)?[ParticleSystem.MaxControlPoints];
            public readonly (Vector3 start, Vector3 mid, Vector3 end)?[] Current = new (Vector3, Vector3, Vector3)?[ParticleSystem.MaxControlPoints];
            public void Reset() => Array.Clear(Previous, 0, Previous.Length);
        }

        public LockToSavedSequentialPath(Kv kv, bool version2) : base(kv)
        {
            AllocateStateSlot();
            path = new ParticlePath(kv);
            pairs = kv.Bool("m_bCPPairs");
            v2 = version2;
            if (v2 && Math.Abs(path.End - path.Start) <= 1) pairs = false;
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (s.FrameTime <= 0f) return;
            var state = s.State<State>(this);
            var current = state.Current;
            Array.Clear(current, 0, current.Length);
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var saved = b.Vectors(Field.HitboxOffsetPosition);
            if (!v2)
                for (int i = 0, n = pairs ? Math.Max(path.End - path.Start, 1) : 1; i < n; i++)
                {
                    int from = pairs ? path.Start + i : path.Start, to = pairs ? from + 1 : path.End;
                    current[i] = path.Points(s, from, to, s.Age);
                    if (!state.Previous[i].HasValue) state.Previous[i] = path.Points(s, from, to, s.Age - s.FrameTime);
                }
            for (int i = 0; i < b.Count; i++)
            {
                int from = Math.Clamp((int)saved[i].Y, 0, ParticleSystem.MaxControlPoints - 1);
                int slot = v2 ? from : pairs ? Math.Clamp(from - path.Start, 0, Math.Max(path.End - path.Start, 1) - 1) : 0;
                if (!current[slot].HasValue)
                {
                    int to = pairs ? (int)saved[i].Z : path.End;
                    current[slot] = path.Points(s, from, to, s.Age);
                    if (!state.Previous[slot].HasValue) state.Previous[slot] = path.Points(s, from, to, s.Age - s.FrameTime);
                }
                var delta = (ParticlePath.Evaluate(current[slot].Value, saved[i].X) - ParticlePath.Evaluate(state.Previous[slot].Value, saved[i].X))
                    * (Math.Min(s.ParticleAge(i), s.FrameTime) / s.FrameTime);
                pos[i] += delta;
                prev[i] += delta;
            }
            Array.Copy(current, state.Previous, current.Length);
        }
    }

    sealed class InheritParentOperator : Operator
    {
        readonly Field field;
        readonly float scale;
        readonly int increment;
        readonly bool random;
        sealed class State : IReusableState { public int Index; public void Reset() => Index = 0; }

        public InheritParentOperator(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            field = kv.Field("m_nFieldOutput", Field.Radius);
            scale = kv.Float("m_flScale", 1f);
            increment = kv.Int("m_nIncrement", 1);
            random = kv.Bool("m_bRandomDistribution");
        }

        internal override bool ReadsParentParticles => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            var parent = s.Parent?.Particles;
            if (parent == null || parent.Count == 0) return;
            var state = s.State<State>(this);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                if (random) state.Index = s.Random.NextIndex(parent.Count);
                else if (state.Index >= parent.Count) state.Index = 0;
                int from = state.Index;
                state.Index += increment;
                if (from >= 0 && from < parent.Count) InheritParentInitializer.Copy(parent, s.Particles, field, from, i, scale);
            }
        }
    }

    sealed class InheritParentOperatorV2 : Operator
    {
        enum MissingParent
        {
            MISSING_PARENT_DO_NOTHING = -1, MISSING_PARENT_KILL, MISSING_PARENT_FIND_NEW, MISSING_PARENT_SAME_INDEX,
        }

        readonly Field field;
        readonly FloatInput scale, increment, interpolation;
        readonly bool subSample, random, reverse, fieldIsVector, fieldIsScalar, fieldIsInteger, fieldIsAlpha;
        readonly MissingParent missing;

        public InheritParentOperatorV2(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            fieldIsVector = Fields.IsVector(field);
            fieldIsScalar = Fields.IsScalar(field);
            fieldIsInteger = Fields.IsInteger(field);
            fieldIsAlpha = Fields.IsAlpha(field);
            scale = kv.FloatInput("m_flScale", 1f);
            increment = kv.FloatInput("m_nIncrement", 1f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
            subSample = kv.Bool("m_bSubSample");
            random = kv.Bool("m_bRandomDistribution");
            reverse = kv.Bool("m_bReverse");
            missing = kv.Enum("m_nMissingParentBehavior", MissingParent.MISSING_PARENT_DO_NOTHING);
        }

        internal override bool ReadsParentParticles => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            var parent = s.Parent?.Particles;
            if (parent == null) return;
            var b = s.Particles;
            int count = b.Count;
            if (parent.Count == 0)
            {
                if (missing == MissingParent.MISSING_PARENT_KILL)
                    for (int i = 0; i < count; i++) b.Kill(i);
                return;
            }
            bool scalePerParticle = scale.IsPerParticle, incPerParticle = increment.IsPerParticle, interpPerParticle = interpolation.IsPerParticle;
            float constScale = scalePerParticle ? 0f : scale.Eval(s);
            float constInc = incPerParticle ? 0f : increment.Eval(s);
            float constInterp = interpPerParticle ? 0f : interpolation.Eval(s);
            int scratchSlots = (scalePerParticle ? 1 : 0) + (incPerParticle ? 1 : 0) + (interpPerParticle ? 1 : 0);
            float[] scratch = scratchSlots > 0 ? PMath.FloatScratch(count * scratchSlots) : null;
            int off = 0, scaleOff = -1, incOff = -1, interpOff = -1;
            if (scalePerParticle) { scaleOff = off; for (int i = 0; i < count; i++) scratch[scaleOff + i] = scale.Eval(s, i); off += count; }
            if (incPerParticle) { incOff = off; for (int i = 0; i < count; i++) scratch[incOff + i] = increment.Eval(s, i); off += count; }
            if (interpPerParticle) { interpOff = off; for (int i = 0; i < count; i++) scratch[interpOff + i] = interpolation.Eval(s, i); }

            var ids = b.Floats(Field.ParentParticleId);
            var indices = b.Floats(Field.ParentParticleIndex);
            var parentIds = parent.TryFloats(Field.ParticleId);
            float parentConstId = parent.ConstantFloats[(int)Field.ParticleId];
            var parentVec = fieldIsVector ? parent.TryVectors(field) : null;
            var parentConstVec = fieldIsVector ? parent.ConstantVectors[(int)field] : Vector3.Zero;
            var parentFloat = fieldIsScalar ? parent.TryFloats(field) : null;
            float parentConstFloat = fieldIsScalar ? parent.ConstantFloats[(int)field] : 0f;
            var parentBones = field == Field.BoneIndices && parent.HasBoneIndices ? parent.BoneIndices : null;
            Vector3[] dstVec = null;
            float[] dstFloat = null;
            ulong[] dstBones = null;

            int walk = reverse ? parent.Count - 1 : 0, copied = 0;
            float carried = 0f;
            for (int i = 0; i < count; i++)
            {
                if (random) walk = s.Random.NextIndex(parent.Count);
                else if (walk < 0 || walk >= parent.Count) walk = reverse ? parent.Count - 1 : 0;
                float step = incPerParticle ? scratch[incOff + i] : constInc;
                if (ids[i] < 0f && indices[i] < 0f) Bind(parentIds, parentConstId, ids, indices, i, walk);
                bool copy = true;
                if (ids[i] == int.MinValue)
                {
                    switch (missing)
                    {
                        case MissingParent.MISSING_PARENT_KILL: b.Kill(i); copy = false; break;
                        case MissingParent.MISSING_PARENT_FIND_NEW: Bind(parentIds, parentConstId, ids, indices, i, s.Random.NextIndex(parent.Count)); break;
                        case MissingParent.MISSING_PARENT_SAME_INDEX: Bind(parentIds, parentConstId, ids, indices, i, Math.Clamp((int)indices[i], 0, parent.Count - 1)); break;
                        default: copy = false; break;
                    }
                }
                int source = (int)indices[i];
                if (copy && source >= 0 && source < parent.Count)
                {
                    int next = reverse ? Math.Max(source - 1, 0) : Math.Min(source + 1, parent.Count - 1);
                    float factor = scalePerParticle ? scratch[scaleOff + copied] : constScale;
                    float blend = interpPerParticle ? scratch[interpOff + copied] : constInterp;
                    if (fieldIsVector)
                    {
                        dstVec ??= b.Vectors(field);
                        var value = (parentVec != null ? parentVec[source] : parentConstVec) * factor;
                        var nextValue = (parentVec != null ? parentVec[next] : parentConstVec) * factor;
                        if (field == Field.Color || field == Field.GlowRgb)
                        {
                            value = Vector3.Clamp(value, Vector3.Zero, Vector3.One);
                            nextValue = Vector3.Clamp(nextValue, Vector3.Zero, Vector3.One);
                        }
                        if (carried > 0f) value = Vector3.Lerp(value, nextValue, carried);
                        dstVec[i] = Vector3.Lerp(dstVec[i], value, blend);
                    }
                    else if (fieldIsScalar)
                    {
                        dstFloat ??= b.Floats(field);
                        if (fieldIsInteger) dstFloat[i] = parentFloat != null ? parentFloat[source] : parentConstFloat;
                        else
                        {
                            float value = (parentFloat != null ? parentFloat[source] : parentConstFloat) * factor;
                            if (carried > 0f) value = PMath.Lerp(value, (parentFloat != null ? parentFloat[next] : parentConstFloat) * factor, PMath.Saturate(carried));
                            value = PMath.Lerp(dstFloat[i], value, PMath.Saturate(blend));
                            dstFloat[i] = fieldIsAlpha ? PMath.Saturate(value) : value;
                        }
                    }
                    else if (field == Field.BoneIndices)
                    {
                        dstBones ??= b.BoneIndices;
                        dstBones[i] = parentBones != null ? parentBones[source] : ulong.MaxValue;
                    }
                }
                if (copy) copied++;
                if (subSample && step < 1f)
                {
                    carried += step;
                    if (carried >= 1f) { carried -= MathF.Floor(carried); walk += reverse ? -1 : 1; }
                }
                else walk += (int)(reverse ? -step : step);
            }
        }

        static void Bind(float[] parentIds, float parentConstId, float[] ids, float[] indices, int particle, int source)
        {
            indices[particle] = source;
            ids[particle] = parentIds != null ? parentIds[source] : parentConstId;
        }
    }

    sealed class RestartAfterDuration : Operator
    {
        readonly float min, max;
        readonly int cp, field, group;
        readonly bool children;
        sealed class State : IReusableState
        {
            public bool Started;
            public float Last, Duration;
            public void Reset() { Started = false; Last = Duration = 0f; }
        }

        public RestartAfterDuration(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            min = kv.Float("m_flDurationMin");
            max = kv.Float("m_flDurationMax", 1f);
            cp = Math.Clamp(kv.Int("m_nCP", -1), -1, ParticleSystem.MaxControlPoints - 1);
            field = Math.Clamp(kv.Int("m_nCPField"), -1, 2);
            group = kv.Int("m_nChildGroupID");
            children = kv.Bool("m_bOnlyChildren");
        }

        internal override bool WritesControlPointOrLifecycle => true;

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (!state.Started) { state.Started = true; state.Duration = s.Random.Between(min, max); }
            if (s.EmissionStopped) return;
            float duration = state.Duration;
            if (cp >= 0 && field >= 0)
            {
                var p = s.ControlPointRef(cp).Position;
                duration *= field == 0 ? p.X : field == 1 ? p.Y : p.Z;
            }
            if (s.Age <= state.Last + duration) return;
            if (children)
            {
                for (int i = 0; i < s.Children.Count; i++)
                    if (s.Children[i].Definition.GroupId == group) s.Children[i].Restart();
            }
            else s.Restart();
            state.Last = s.Age;
            state.Duration = s.Random.Between(min, max);
        }
    }
}
