// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class PinParticleToCP : Operator
    {
        readonly int cp, breakCp, breakCp2;
        readonly VectorInput offset;
        readonly FloatInput number, stretch, speed, age, breakValue, interpolation;
        readonly bool local, retainVelocity;
        readonly string selection, breakType;
        sealed class State
        {
            public bool Broken;
            public float Distance = -1f;
            public int Pinned = -1, Reference = -1, Id = -1;
            public Vector3 Velocity = new Vector3(float.MaxValue);
        }
        public PinParticleToCP(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nControlPointNumber"); offset = kv.VectorInput("m_vecOffset", Vector3.Zero); local = kv.Bool("m_bOffsetLocal", true);
            selection = kv.Str("m_nParticleSelection", "PARTICLE_SELECTION_FIRST"); number = kv.FloatInput("m_nParticleNumber", 0f);
            breakType = kv.Str("m_nPinBreakType", "PARTICLE_PIN_DISTANCE_NONE"); stretch = kv.FloatInput("m_flBreakDistance", 1.75f);
            speed = kv.FloatInput("m_flBreakSpeed", 0f); age = kv.FloatInput("m_flAge", 0f);
            breakCp = kv.Int("m_nBreakControlPointNumber", -1); breakCp2 = kv.Int("m_nBreakControlPointNumber2", -1);
            breakValue = kv.FloatInput("m_flBreakValue", 0f); interpolation = kv.FloatInput("m_flInterpolation", 1f);
            retainVelocity = kv.Bool("m_bRetainInitialVelocity");
        }
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this); var b = s.Particles;
            if (state.Broken || b.Count == 0) return;
            var point = s.ControlPoint(cp);
            int n = (int)number.Eval(s), previous = state.Pinned;
            if (selection == "PARTICLE_SELECTION_NUMBER")
            {
                state.Pinned = Math.Clamp(n, -1, b.Count - 1);
                if (previous >= 0 && previous != state.Pinned && previous < b.Count) b.Floats(Field.ForceScale)[previous] = 1f;
            }
            else if (selection == "PARTICLE_SELECTION_LAST")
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
                "PARTICLE_PIN_DISTANCE_NEIGHBOR" => selection == "PARTICLE_SELECTION_FIRST" ? state.Pinned + 1 : state.Pinned - 1,
                "PARTICLE_PIN_DISTANCE_FARTHEST" => b.Count - state.Pinned <= b.Count / 2 ? 0 : b.Count - 1,
                "PARTICLE_PIN_DISTANCE_FIRST" => 0,
                "PARTICLE_PIN_DISTANCE_LAST" => b.Count - 1,
                _ => state.Reference,
            };
            state.Reference = Math.Clamp(state.Reference, 0, b.Count - 1);
            if (Broken(s, point, state))
            {
                b.Floats(Field.ForceScale)[state.Pinned] = 1f; state.Broken = true; return;
            }
            b.Floats(Field.ForceScale)[state.Pinned] = 0f;
            var delta = offset.Eval(s);
            var target = point.Position + (local ? Vector3.TransformNormal(delta, point.Rotation) : delta);
            var positions = b.Vectors(Field.Position); int index = state.Pinned;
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
            if (breakType == "PARTICLE_PIN_DISTANCE_NONE") return false;
            if (breakType == "PARTICLE_PIN_SPEED") return s.FrameTime > 0f
                && (point.Position - s.PreviousControlPoint(cp).Position).Length() / s.FrameTime > speed.Eval(s);
            if (breakType == "PARTICLE_PIN_COLLECTION_AGE") return s.Age > age.Eval(s);
            if (breakType == "PARTICLE_PIN_FLOAT_VALUE") return breakValue.Eval(s) >= 1f;
            float maximum = stretch.Eval(s);
            if (maximum <= -1f) return false;
            if (state.Distance == -1f) state.Distance = Distance(s, point, state, true);
            return state.Distance > 0f && Distance(s, point, state, false) / state.Distance > maximum;
        }
        float Distance(ParticleSystem s, ControlPoint point, State state, bool initial)
        {
            var positions = initial ? s.Particles.InitialVectors(Field.Position) : s.Particles.Vectors(Field.Position);
            var pinned = positions[state.Pinned];
            if (breakType == "PARTICLE_PIN_DISTANCE_CP")
                return breakCp < 0 ? 0f : Vector3.Distance(point.Position, s.ControlPoint(breakCp).Position);
            if (breakType == "PARTICLE_PIN_DISTANCE_CP_PAIR_EITHER" || breakType == "PARTICLE_PIN_DISTANCE_CP_PAIR_BOTH")
            {
                if (breakCp < 0 || breakCp2 < 0) return 0f;
                float a = Vector3.Distance(point.Position, s.ControlPoint(breakCp).Position), z = Vector3.Distance(point.Position, s.ControlPoint(breakCp2).Position);
                return breakType == "PARTICLE_PIN_DISTANCE_CP_PAIR_EITHER" ? Math.Max(a, z) : Math.Min(a, z);
            }
            if (breakType == "PARTICLE_PIN_DISTANCE_CENTER")
            {
                // shortcut: bounds use live particle positions; add renderer-expanded bounds if a pin needs that break mode.
                var live = s.Particles.Vectors(Field.Position); var min = live[0]; var max = live[0];
                for (int i = 1; i < s.Particles.Count; i++) { min = Vector3.Min(min, live[i]); max = Vector3.Max(max, live[i]); }
                return Vector3.Distance(pinned, (min + max) / 2f);
            }
            return Vector3.Distance(pinned, positions[state.Reference]);
        }
    }
}
