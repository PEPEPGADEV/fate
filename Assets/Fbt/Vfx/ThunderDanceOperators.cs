// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class RemapSpeedtoCP : PreEmissionOperator
    {
        readonly int input, output, component;
        readonly float min, max, outMin, outMax;
        readonly bool delta;
        sealed class State { public Vector3 Previous; }
        public RemapSpeedtoCP(Kv kv) : base(kv)
        {
            input = kv.Int("m_nInControlPointNumber"); output = kv.Int("m_nOutControlPointNumber", -1);
            component = kv.Int("m_nField"); min = kv.Float("m_flInputMin"); max = kv.Float("m_flInputMax", 1f);
            outMin = kv.Float("m_flOutputMin"); outMax = kv.Float("m_flOutputMax", 1f); delta = kv.Bool("m_bUseDeltaV");
        }
        public override void Restart(ParticleSystem s) => s.State<State>(this).Previous = s.ControlPoint(input).Position;
        public override void Operate(ParticleSystem s, float strength)
        {
            if (output < 0 || output == input || component < 0 || component > 2 || s.FrameTime <= 0f) return;
            var velocity = (s.ControlPoint(input).Position - s.PreviousControlPoint(input).Position) / s.FrameTime;
            var state = s.State<State>(this);
            float speed = delta ? Vector3.Distance(velocity, state.Previous) : velocity.Length();
            if (delta) state.Previous = velocity;
            var at = s.ControlPoint(output).Position;
            float value = Functions.RemapClamped(speed, min, max, outMin, outMax);
            if (component == 0) at.X = value; else if (component == 1) at.Y = value; else at.Z = value;
            s.SetControlPointPosition(output, at);
        }
    }

    sealed class RadiusDecay : Operator
    {
        readonly float min;
        public RadiusDecay(Kv kv) : base(kv) { min = kv.Float("m_flMinRadius", 1f); }
        public override void Operate(ParticleSystem s, float strength)
        {
            var values = s.Particles.Floats(Field.Radius);
            for (int i = 0; i < s.Particles.Count; i++) if (values[i] <= min) s.Particles.Kill(i);
        }
    }

    sealed class RemapCPtoScalar : Operator
    {
        readonly int cp, component;
        readonly Field field;
        readonly float min, max, outMin, outMax, start, end, interp;
        readonly string method;
        sealed class State { public bool Started; public float Last, Start; }
        public RemapCPtoScalar(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCPInput"); component = Math.Clamp(kv.Int("m_nField"), 0, 2);
            field = kv.Field("m_nFieldOutput", Field.Radius); min = kv.Float("m_flInputMin"); max = kv.Float("m_flInputMax", 1f);
            outMin = kv.Float("m_flOutputMin"); outMax = kv.Float("m_flOutputMax", 1f);
            start = kv.Float("m_flStartTime", -1f); end = kv.Float("m_flEndTime", -1f); interp = kv.Float("m_flInterpRate");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            var p = s.ControlPoint(cp).Position;
            float input = component == 0 ? p.X : component == 1 ? p.Y : p.Z, blend = 1f;
            if (interp > 0f)
            {
                var state = s.State<State>(this);
                if (!state.Started) { state.Started = true; state.Last = -input; }
                else
                {
                    float until = state.Start + interp;
                    if (state.Last != input || s.Age > until) { state.Start = s.Age; state.Last = input; }
                    blend = Functions.RemapClamped(s.Age, state.Start, until, 0f, 1f);
                }
            }
            if (!Fields.IsScalar(field)) return;
            float a = Fields.IsAlpha(field) ? Math.Clamp(outMin, 0f, 1f) : outMin;
            float z = Fields.IsAlpha(field) ? Math.Clamp(outMax, 0f, 1f) : outMax;
            float value = Functions.RemapClamped(input, min, max, a, z);
            var b = s.Particles; var values = b.Floats(field); var initial = b.InitialFloats(field); var times = b.Floats(Field.CreationTime);
            for (int i = 0; i < b.Count; i++)
            {
                if (start != -1f && end != -1f && (times[i] < start || times[i] >= end)) continue;
                float target = Functions.Apply(method, value, initial[i], values[i], s.FrameTime);
                float result = Functions.Lerp(values[i], target, blend);
                values[i] = Fields.IsInteger(field) ? (int)result : result;
            }
        }
    }

    sealed class MaintainEmitter : Emitter
    {
        readonly FloatInput count, duration, scale;
        readonly float start, rate;
        readonly bool instant, final;
        sealed class State { public float TimeBase, Budget; public bool Stopped, FinalPending; }
        public MaintainEmitter(Kv kv) : base(kv)
        {
            count = kv.FloatInput("m_nParticlesToMaintain", 100f); duration = kv.FloatInput("m_flEmissionDuration", 0f);
            scale = kv.FloatInput("m_flScale", 1f); start = kv.Float("m_flStartTime"); rate = kv.Float("m_flEmissionRate", -1f);
            instant = kv.Bool("m_bEmitInstantaneously"); final = kv.Bool("m_bFinalEmitOnStop");
            // shortcut: compiled particle snapshots are not loaded; add snapshot counts when an effect binds one.
            kv.Ignore("m_nSnapshotControlPoint", "No particle snapshot binding; use authored count.");
            kv.Ignore("m_strSnapshotSubset", "No particle snapshot binding; use authored count.");
        }
        public override void Restart(ParticleSystem s)
        {
            s.ResetState(this); s.State<State>(this).TimeBase = s.Age;
        }
        public override void StopEmission(ParticleSystem s)
        {
            var state = s.State<State>(this); state.Budget = 0f;
            if (final) state.FinalPending = true; else state.Stopped = true;
        }
        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            float d = duration.Eval(s);
            bool faded = FadeOscillatePeriod != 0f && FadeOutEnd > 0f && FunctionTime(s) > FadeOutEnd;
            return !s.State<State>(this).Stopped && !faded && (d == 0f || s.Age - s.FrameTime <= d + start);
        }
        public override void Emit(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (state.Stopped) return;
            if (state.FinalPending) { state.Stopped = true; state.FinalPending = false; }
            float from = state.TimeBase + start, time = s.Age;
            if (from > time) return;
            int target = Math.Max(0, (int)((int)count.Eval(s) * scale.Eval(s)));
            int n = target - s.Particles.Count;
            float d = duration.Eval(s);
            if (n <= 0 || d != 0f && time - s.FrameTime > d + start) return;
            if (rate > 0f)
            {
                float budget = Math.Clamp(rate * s.FrameTime, 0f, n) + state.Budget;
                n = (int)budget; state.Budget = budget - n;
            }
            n = Math.Clamp(n, 0, s.FreeSlots);
            if (n == 0) return;
            float creation = Math.Max(s.StepStartAge, from);
            float spacing = !instant || rate > 0f ? (time - creation) / n : 0f;
            for (int i = 0; i < n; i++) { creation = Math.Min(creation, time); s.AddParticle(creation); creation += spacing; }
        }
    }

    sealed class SetPerChildControlPoint : Operator
    {
        readonly int group, cp, count;
        readonly FloatInput increment, first;
        readonly bool orient, byCount;
        readonly Field field;
        public SetPerChildControlPoint(Kv kv) : base(kv)
        {
            group = kv.Int("m_nChildGroupID"); cp = kv.Int("m_nFirstControlPoint"); count = kv.Int("m_nNumControlPoints", 1);
            increment = kv.FloatInput("m_nParticleIncrement", 1f); first = kv.FloatInput("m_nFirstSourcePoint", 0f);
            orient = kv.Bool("m_bSetOrientation"); field = kv.Field("m_nOrientationField", Field.NoneDisabled); byCount = kv.Bool("m_bNumBasedOnParticleCount");
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            if (b.Count == 0) return;
            int source = (int)first.Eval(s), step = (int)increment.Eval(s) % b.Count;
            int remaining = Math.Min(Math.Min(b.Count - source, s.Children.Count), byCount ? b.Count : count);
            foreach (var child in s.Children)
            {
                if (remaining <= 0 || (uint)source >= b.Count) return;
                if (child.Definition.GroupId != group) continue;
                var p = b.Vectors(Field.Position)[source]; child.SetControlPointPosition(cp, p);
                if (orient)
                {
                    var velocity = p - b.Vectors(Field.PositionPrevious)[source];
                    if (velocity != Vector3.Zero) child.SetControlPointDirection(cp, velocity);
                }
                else if (field != Field.NoneDisabled && Fields.IsVector(field))
                {
                    var dir = b.Vectors(field)[source]; child.SetControlPointDirection(cp, dir == Vector3.Zero ? Vector3.UnitZ : Vector3.Normalize(dir));
                }
                remaining--; source += step;
                if (source < 0) source += b.Count;
            }
        }
    }

    sealed class RestartAfterDuration : Operator
    {
        readonly float min, max; readonly int cp, field, group; readonly bool children;
        sealed class State { public bool Started; public float Last, Duration; }
        public RestartAfterDuration(Kv kv) : base(kv)
        {
            min = kv.Float("m_flDurationMin"); max = kv.Float("m_flDurationMax", 1f);
            cp = Math.Clamp(kv.Int("m_nCP", -1), -1, ParticleSystem.MaxControlPoints - 1);
            field = Math.Clamp(kv.Int("m_nCPField"), -1, 2); group = kv.Int("m_nChildGroupID"); children = kv.Bool("m_bOnlyChildren");
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (!state.Started) { state.Started = true; state.Duration = s.Random.Between(min, max); }
            if (s.EmissionStopped) return;
            float duration = state.Duration;
            if (cp >= 0 && field >= 0)
            {
                var p = s.ControlPoint(cp).Position; duration *= field == 0 ? p.X : field == 1 ? p.Y : p.Z;
            }
            if (s.Age <= state.Last + duration) return;
            if (children) foreach (var child in s.ChildrenInGroup(group)) child.Restart();
            else s.Restart();
            state.Last = s.Age; state.Duration = s.Random.Between(min, max);
        }
    }

    sealed class SetControlPointOrientation : PreEmissionOperator
    {
        readonly bool world, random, once; readonly int cp, head; readonly Vector3 rotation, rotationB; readonly FloatInput interpolation;
        sealed class State { public bool Initialized, Done; public Vector3 Rotation; }
        public SetControlPointOrientation(Kv kv) : base(kv)
        {
            world = kv.Bool("m_bUseWorldLocation"); random = kv.Bool("m_bRandomize"); once = kv.Bool("m_bSetOnce");
            cp = kv.Int("m_nCP", 1); head = kv.Int("m_nHeadLocation"); rotation = kv.Vec("m_vecRotation"); rotationB = kv.Vec("m_vecRotationB");
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }
        public override void Restart(ParticleSystem s) => s.State<State>(this).Done = false;
        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (!state.Initialized)
            {
                state.Initialized = true;
                state.Rotation = random ? new Vector3(s.Random.Between(rotation.X, rotationB.X), s.Random.Between(rotation.Y, rotationB.Y),
                    s.Random.Between(rotation.Z, rotationB.Z)) : rotation;
            }
            if (once && state.Done) return;
            state.Done = true;
            float t = interpolation.Eval(s);
            var target = Euler(state.Rotation);
            if (!world)
            {
                if (head == cp) return;
                var from = s.ControlPoint(head);
                if (rotation == Vector3.Zero && (!random || rotationB == Vector3.Zero) && t == 1f)
                { s.SetControlPointOrientation(cp, from.Forward, from.Left, from.Up); return; }
                var q = Quaternion.CreateFromRotationMatrix(from.Rotation);
                if (Quaternion.Dot(target, q) < 0f) target = -target;
                target = q * target;
            }
            if (!once && t != 1f) target = Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(s.ControlPoint(cp).Rotation), target, t);
            s.SetControlPointOrientation(cp, Vector3.Transform(Vector3.UnitX, target), Vector3.Transform(Vector3.UnitY, target), Vector3.Transform(Vector3.UnitZ, target));
        }
        static Quaternion Euler(Vector3 degrees)
        {
            var r = degrees * (MathF.PI / 360f);
            float sp = MathF.Sin(r.X), cp = MathF.Cos(r.X), sy = MathF.Sin(r.Y), cy = MathF.Cos(r.Y), sr = MathF.Sin(r.Z), cr = MathF.Cos(r.Z);
            return new Quaternion(sr * cp * cy - cr * sp * sy, cr * sp * cy + sr * cp * sy, cr * cp * sy - sr * sp * cy, cr * cp * cy + sr * sp * sy);
        }
    }
}
