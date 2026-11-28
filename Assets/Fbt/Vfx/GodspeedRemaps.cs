// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class DistanceToCPInit : Initializer
    {
        readonly Field field; readonly FloatInput min, max, outMin, outMax, trace;
        readonly Vector3 scale; readonly int cp; readonly string method; readonly bool active, los; readonly float bias, losScale;
        public DistanceToCPInit(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius); min = kv.FloatInput("m_flInputMin", 0f); max = kv.FloatInput("m_flInputMax", 128f);
            outMin = kv.FloatInput("m_flOutputMin", 0f); outMax = kv.FloatInput("m_flOutputMax", 1f); cp = kv.Int("m_nStartCP");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"); active = kv.Bool("m_bActiveRange");
            scale = kv.Vec("m_vecDistanceScale", Vector3.One); bias = kv.Float("m_flRemapBias", 0.5f);
            los = kv.Bool("m_bLOS"); trace = kv.FloatInput("m_flMaxTraceLength", -1f); losScale = kv.Float("m_flLOSScale");
        }
        public override ulong WrittenFields => Mask(field);
        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var b = s.Particles; var values = b.Floats(field); var pos = b.Vectors(Field.Position); var origin = s.ControlPoint(cp).Position;
            for (int i = first; i < b.Count; i++)
            {
                float a = min.Eval(s, i), z = max.Eval(s, i), distance = ((origin - pos[i]) * scale).Length();
                if (active && (distance < a || distance > z)) continue;
                if (los) distance = DistanceBetweenCPsToCP.Trace(s, origin, pos[i], distance, trace.Eval(s, i), losScale);
                float x = outMin.Eval(s, i), y = outMax.Eval(s, i);
                if (Fields.IsAlpha(field)) { x = Math.Clamp(x, 0f, 1f); y = Math.Clamp(y, 0f, 1f); }
                float value = Functions.RemapClamped(distance, a, z, x, y);
                if (bias != 0.5f) value = Functions.Bias(Math.Clamp(value, 0f, 1f), bias);
                values[i] = Functions.Apply(method, value, values[i], values[i], s.FrameTime);
            }
        }
    }

    sealed class DistanceBetweenCPsToCP : PreEmissionOperator
    {
        readonly float min, max, outMin, outMax, trace, losScale;
        readonly int start, end, output, component; readonly bool once, los; readonly string parent;
        sealed class State { public bool Done; }
        public DistanceBetweenCPsToCP(Kv kv) : base(kv)
        {
            min = kv.Float("m_flInputMin"); max = kv.Float("m_flInputMax", 128f); outMin = kv.Float("m_flOutputMin"); outMax = kv.Float("m_flOutputMax", 1f);
            start = kv.Int("m_nStartCP"); end = kv.Int("m_nEndCP", 1); output = kv.Int("m_nOutputCP", 2); component = Math.Clamp(kv.Int("m_nOutputCPField"), 0, 2);
            once = kv.Bool("m_bSetOnce"); parent = kv.Str("m_nSetParent", "PARTICLE_SET_PARENT_NO");
            los = kv.Bool("m_bLOS"); trace = kv.Float("m_flMaxTraceLength", -1f); losScale = kv.Float("m_flLOSScale");
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this); if (once && state.Done) return; state.Done = true;
            var a = s.ControlPoint(start).Position; var z = s.ControlPoint(end).Position;
            float distance = Vector3.Distance(a, z);
            if (los) distance = Trace(s, a, z, distance, trace, losScale);
            float value = Functions.RemapClamped(distance, min, max, outMin, outMax);
            var target = s;
            if (parent == "PARTICLE_SET_PARENT_IMMEDIATE" && s.Parent != null) target = s.Parent;
            else if (parent == "PARTICLE_SET_PARENT_ROOT") while (target.Parent != null) target = target.Parent;
            var position = target.ControlPoint(output).Position;
            if (component == 0) position.X = value; else if (component == 1) position.Y = value; else position.Z = value;
            target.SetControlPointPosition(output, position);
        }
        // shortcut: LOS sees the ground heightfield only; use scene collision when the arena gains obstacles.
        internal static float Trace(ParticleSystem s, Vector3 start, Vector3 end, float distance, float maximum, float scale)
        {
            var ray = end - start;
            if (maximum > 0f && distance > maximum && ray.LengthSquared() > 0f) end = start + Vector3.Normalize(ray) * maximum;
            var lookup = s.GroundHeight;
            float gs = lookup != null ? lookup(start.X, start.Y) : 0f;
            float ge = lookup != null ? lookup(end.X, end.Y) : 0f;
            if (start.Z <= gs || end.Z > ge) return distance;
            float d0 = start.Z - gs;
            float d1 = ge - end.Z;
            float t = d0 / MathF.Max(d0 + d1, 1e-6f);
            return t > 0f && t < 1f ? distance * t * scale : distance;
        }
    }

    sealed class DistanceRemap : Operator
    {
        readonly Field field; readonly FloatInput min, max, outMin, outMax;
        readonly TransformInput start, end; readonly VectorInput scale;
        readonly bool between, los, active, additive; readonly float trace, losScale; readonly string method;
        public DistanceRemap(Kv kv, bool betweenTransforms) : base(kv)
        {
            between = betweenTransforms; field = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.FloatInput("m_flInputMin", 0f); max = kv.FloatInput("m_flInputMax", 128f);
            outMin = kv.FloatInput("m_flOutputMin", 0f); outMax = kv.FloatInput("m_flOutputMax", 1f);
            // Created by ChatGPT/Codex: the compiled alias migrates legacy CP0/CP1 to transform inputs.
            bool legacy = kv.Str("_class") == "C_OP_DistanceBetweenCPs";
            start = kv.TransformInput("m_TransformStart", TransformInput.ControlPoint(kv.Int("m_nStartCP"), true));
            end = kv.TransformInput("m_TransformEnd", TransformInput.ControlPoint(kv.Int("m_nEndCP", legacy ? 1 : 0), true));
            los = kv.Bool("m_bLOS"); trace = kv.Float("m_flMaxTraceLength", -1f); losScale = kv.Float("m_flLOSScale");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"); active = kv.Bool("m_bActiveRange"); additive = kv.Bool("m_bAdditive");
            scale = kv.VectorInput("m_vecComponentScale", Vector3.One);
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field)) return;
            var a = start.Next(s).Translation; var z = end.Next(s).Translation;
            var b = s.Particles; var values = b.Floats(field); var initial = b.InitialFloats(field); var positions = b.Vectors(Field.Position);
            Span<float> remapped = stackalloc float[4]; Span<bool> pass = stackalloc bool[4];
            for (int block = 0; block < b.Count; block += 4)
            {
                bool any = false;
                for (int i = block; i < Math.Min(block + 4, b.Count); i++)
                {
                    float low = min.Eval(s, i), high = max.Eval(s, i);
                    float distance = between ? Vector3.Distance(a, z) : ((positions[i] - a) * scale.Eval(s, i)).LengthSquared();
                    if (!between) { low *= low; high *= high; }
                    bool allowed = between || !active || distance >= low && distance <= high;
                    pass[i - block] = allowed; any |= allowed;
                    if (los && allowed) distance = DistanceBetweenCPsToCP.Trace(s, a, between ? z : positions[i], distance, trace, losScale);
                    float x = outMin.Eval(s, i), y = outMax.Eval(s, i);
                    if (!between && Fields.IsAlpha(field)) { x = Math.Clamp(x, 0f, 1f); y = Math.Clamp(y, 0f, 1f); }
                    remapped[i - block] = Functions.RemapClamped(distance, low, high, x, y);
                }
                if (!any) continue;
                for (int i = block; i < Math.Min(block + 4, b.Count); i++)
                {
                    float value = Functions.Apply(method, remapped[i - block], initial[i], values[i], s.FrameTime);
                    float result = Functions.Lerp(values[i], value, pass[i - block] ? strength : 0f);
                    values[i] = !between && additive ? values[i] + result : result;
                }
            }
        }
    }

    sealed class LerpEndCapScalar : Operator
    {
        readonly Field field; readonly float output, time;
        sealed class State { public float Start = -1f; }
        public LerpEndCapScalar(Kv kv) : base(kv) { field = kv.Field("m_nFieldOutput", Field.Radius); output = kv.Float("m_flOutput", 1f); time = kv.Float("m_flLerpTime", 1f); }
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override void Operate(ParticleSystem s, float strength)
        {
            if (!s.InEndCap || !Fields.IsScalar(field)) return;
            var state = s.State<State>(this); var b = s.Particles; var values = b.Floats(field); var initial = b.InitialFloats(field);
            if (state.Start < 0f)
            { state.Start = s.Age; Array.Copy(values, initial, b.Count); }
            float t = Math.Clamp((s.Age - state.Start) / (time + 1.1920929e-7f), 0f, 1f);
            for (int i = 0; i < b.Count; i++) values[i] = Functions.Lerp(values[i], Functions.Lerp(initial[i], output, t), strength);
        }
    }

    sealed class RandomSecondSequence : Initializer
    {
        readonly int min, max;
        public RandomSecondSequence(Kv kv) : base(kv) { min = kv.Int("m_nSequenceMin"); max = kv.Int("m_nSequenceMax"); }
        public override ulong WrittenFields => Mask(Field.SecondSequenceNumber);
        public override void Initialize(ParticleSystem s, int first)
        { var values = s.Particles.Floats(Field.SecondSequenceNumber); for (int i = first; i < s.Particles.Count; i++) values[i] = max >= min ? min + s.Random.NextIndex(max - min + 1) : min; }
    }

    sealed class RemapSpeed : Operator
    {
        readonly Field field; readonly float min, max, outMin, outMax; readonly string method; readonly bool ignoreDelta;
        public RemapSpeed(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius); ignoreDelta = kv.Bool("m_bIgnoreDelta");
            min = Math.Max(0.001f, kv.Float("m_flInputMin", 0.001f)); max = Math.Max(0.001f, kv.Float("m_flInputMax", 1f));
            outMin = kv.Float("m_flOutputMin"); outMax = kv.Float("m_flOutputMax", 1f); method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            if (Fields.IsAlpha(field)) { outMin = Math.Clamp(outMin, 0f, 1f); outMax = Math.Clamp(outMax, 0f, 1f); }
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field) || !ignoreDelta && s.FrameTime <= 0f) return;
            var b = s.Particles; var values = b.Floats(field); var initial = b.InitialFloats(field); var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                float value = Functions.RemapClamped(Vector3.Distance(pos[i], prev[i]) / (ignoreDelta ? 1f : s.FrameTime), min, max, outMin, outMax);
                values[i] = Functions.Lerp(values[i], Functions.Apply(method, value, initial[i], values[i], s.FrameTime), strength);
            }
        }
    }

    sealed class NoiseEmitter : Emitter
    {
        readonly FloatInput duration, start, noiseScale, min, max;
        readonly float offset, emissionScale, worldScale, worldTimeScale;
        readonly bool absolute, inverted; readonly int scaleCP, scaleField, worldCP; readonly Vector3 locationOffset;
        sealed class State { public double Total = 1d; public long Emitted; public float TimeBase; public bool Stopped; }
        public NoiseEmitter(Kv kv, int version) : base(kv)
        {
            duration = kv.FloatInput("m_flEmissionDuration", 0f); start = kv.FloatInput("m_flStartTime", 0f);
            noiseScale = kv.FloatInput("m_flNoiseScale", 0.1f); min = kv.FloatInput("m_flOutputMin", 0f); max = kv.FloatInput("m_flOutputMax", 100f);
            offset = kv.Float("m_flOffset"); absolute = kv.Bool("m_bAbsVal"); inverted = kv.Bool("m_bAbsValInv");
            if (version < 2) emissionScale = Math.Max(0f, kv.Float("m_flEmissionScale"));
            else kv.Ignore("m_flEmissionScale", "only read below behavior version 2 in VRF");
            scaleCP = kv.Int("m_nScaleControlPoint", -1); scaleField = kv.Int("m_nScaleControlPointField");
            worldCP = kv.Int("m_nWorldNoisePoint", -1); worldScale = kv.Float("m_flWorldNoiseScale", 0.001f);
            locationOffset = kv.Vec("m_vecOffsetLoc"); worldTimeScale = kv.Float("m_flWorldTimeScale");
        }
        public override void Restart(ParticleSystem s)
        {
            s.ResetState(this);
            if (Math.Max(0f, duration.Eval(s)) != 0f) s.State<State>(this).TimeBase = s.IsEndCapChild ? 0f : s.Age;
        }
        public override void StopEmission(ParticleSystem s) => s.State<State>(this).Stopped = true;
        public override bool MayCreateMoreParticles(ParticleSystem s)
        {
            var state = s.State<State>(this);
            float length = Math.Max(0f, duration.Eval(s));
            return !state.Stopped && !IsPastFadeOut(s) && !(length != 0f && s.Age - s.FrameTime > state.TimeBase + start.Eval(s) + length);
        }
        public override void Emit(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this); float amplitude = absolute ? 1f : 0.5f;
            var position = worldCP < 0 ? Vector3.Zero : (s.ControlPoint(worldCP).Position + locationOffset) * worldScale;
            // shortcut: collection age substitutes world time; upgrade with a shared VFX world clock.
            float time = (offset + s.Age) * noiseScale.Eval(s) + (int)(s.Age * 1000f) * worldTimeScale;
            float noise = Noise.Value3D(position + new Vector3(time));
            if (absolute) noise = MathF.Abs(noise); if (inverted) noise = 1f - noise;
            float low = min.Eval(s), span = max.Eval(s) - low;
            float rate = Math.Clamp(span * amplitude * noise + (1f - amplitude) * span + low, 0f, 2147483600f) * strength;
            if (scaleCP >= 0 && scaleField != -1)
            {
                var p = s.ControlPoint(scaleCP).Position;
                rate *= Math.Max(0f, scaleField == 0 ? p.X : scaleField == 1 ? p.Y : scaleField == 2 ? p.Z : 0f);
            }
            float indexScale = s.HighestControlPoint * emissionScale;
            if (indexScale != 0f) rate *= indexScale;
            float length = Math.Max(0f, duration.Eval(s)), begins = state.TimeBase + start.Eval(s);
            if (rate == 0f || state.Stopped || IsPastFadeOut(s) || begins > s.Age || length != 0f && s.Age - s.FrameTime > begins + length) return;
            float from = s.Age - s.FrameTime, to = s.Age;
            if (length != 0f) { from = Math.Max(begins, from); to = Math.Min(begins + length, to); }
            state.Total += (to - from) * rate;
            long pending = Math.Max(0L, (long)Math.Floor(state.Total) - state.Emitted); state.Emitted += pending;
            int count = (int)Math.Min(pending, s.FreeSlots);
            if (count == 0) return;
            float spacing = (to - from) / count, creation = from;
            for (int i = 0; i < count; i++) { creation = Math.Min(creation + spacing, to); s.AddParticle(creation); }
        }
    }

    sealed class InheritParentInitializer : Initializer
    {
        readonly Field field; readonly float scale; readonly int increment, seed; readonly bool random, writeParent;
        sealed class State { public int Index, Counter; }
        public InheritParentInitializer(Kv kv, int version) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius); scale = kv.Float("m_flScale", 1f); increment = kv.Int("m_nIncrement", 1);
            random = kv.Bool("m_bRandomDistribution"); seed = kv.Int("m_nRandomSeed"); writeParent = version >= 9;
        }
        public override ulong WrittenFields => Mask(field) | Mask(Field.ParentParticleIndex) | Mask(Field.ParentParticleId);
        public override void Initialize(ParticleSystem s, int first)
        {
            var parent = s.Parent?.Particles; if (parent == null || parent.Count == 0) return;
            var b = s.Particles; var state = s.State<State>(this);
            for (int i = first; i < b.Count; i++)
            {
                if (random) state.Index = (int)(parent.Count * s.Random.NextOrSeeded(seed, ref state.Counter));
                else if (state.Index < 0 || state.Index >= parent.Count) state.Index = 0;
                int index = state.Index;
                Copy(parent, b, field, index, i, scale);
                if (writeParent) { b.Floats(Field.ParentParticleIndex)[i] = index; b.Floats(Field.ParentParticleId)[i] = parent.Floats(Field.ParticleId)[index]; }
                state.Index += increment;
            }
        }
        internal static void Copy(ParticleBuffer parent, ParticleBuffer child, Field field, int from, int to, float scale)
        {
            if (Fields.IsVector(field))
            {
                var value = parent.Vectors(field)[from] * scale;
                child.Vectors(field)[to] = field == Field.Color || field == Field.GlowRgb ? Vector3.Clamp(value, Vector3.Zero, Vector3.One) : value;
            }
            else if (Fields.IsScalar(field))
            {
                float value = parent.Floats(field)[from] * (Fields.IsInteger(field) ? 1f : scale);
                child.Floats(field)[to] = Fields.IsAlpha(field) ? Math.Clamp(value, 0f, 1f) : value;
            }
            else if (field == Field.BoneIndices)
            {
                child.BoneIndices[to] = parent.BoneIndices[from];
            }
        }
    }

    // Created by ChatGPT/Codex: VRF InheritFromParentParticlesV2; parent ids survive buffer compaction.
    sealed class InheritParentOperatorV2 : Operator
    {
        enum MissingParent
        {
            MISSING_PARENT_DO_NOTHING = -1, MISSING_PARENT_KILL, MISSING_PARENT_FIND_NEW, MISSING_PARENT_SAME_INDEX,
        }

        readonly Field field;
        readonly FloatInput scale, increment, interpolation;
        readonly bool subSample, random, reverse;
        readonly MissingParent missing;
        sealed class State { public float[] Scales, Increments, Interpolations; }

        public InheritParentOperatorV2(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            scale = kv.FloatInput("m_flScale", 1f); increment = kv.FloatInput("m_nIncrement", 1f);
            interpolation = kv.FloatInput("m_flInterpolation", 1f);
            subSample = kv.Bool("m_bSubSample"); random = kv.Bool("m_bRandomDistribution"); reverse = kv.Bool("m_bReverse");
            missing = kv.Enum("m_nMissingParentBehavior", MissingParent.MISSING_PARENT_DO_NOTHING);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var parent = s.Parent?.Particles;
            if (parent == null) return;
            var b = s.Particles;
            if (parent.Count == 0)
            {
                if (missing == MissingParent.MISSING_PARENT_KILL)
                    for (int i = 0; i < b.Count; i++) b.Kill(i);
                return;
            }
            var state = s.State<State>(this);
            if (state.Scales == null)
            {
                state.Scales = new float[b.Capacity]; state.Increments = new float[b.Capacity]; state.Interpolations = new float[b.Capacity];
            }
            // Inputs are evaluated before copying; skipped particles do not consume scale/interpolation entries.
            for (int i = 0; i < b.Count; i++) state.Scales[i] = scale.Eval(s, i);
            for (int i = 0; i < b.Count; i++) state.Increments[i] = increment.Eval(s, i);
            for (int i = 0; i < b.Count; i++) state.Interpolations[i] = interpolation.Eval(s, i);
            var ids = b.Floats(Field.ParentParticleId); var indices = b.Floats(Field.ParentParticleIndex);
            int walk = reverse ? parent.Count - 1 : 0, copied = 0;
            float carried = 0f;
            for (int i = 0; i < b.Count; i++)
            {
                if (random) walk = s.Random.NextIndex(parent.Count);
                else if (walk < 0 || walk >= parent.Count) walk = reverse ? parent.Count - 1 : 0;
                float step = state.Increments[i];
                if (ids[i] < 0f && indices[i] < 0f) Bind(parent, ids, indices, i, walk);
                bool copy = true;
                if (ids[i] == int.MinValue)
                {
                    switch (missing)
                    {
                        case MissingParent.MISSING_PARENT_KILL: b.Kill(i); copy = false; break;
                        case MissingParent.MISSING_PARENT_FIND_NEW: Bind(parent, ids, indices, i, s.Random.NextIndex(parent.Count)); break;
                        case MissingParent.MISSING_PARENT_SAME_INDEX: Bind(parent, ids, indices, i, Math.Clamp((int)indices[i], 0, parent.Count - 1)); break;
                        default: copy = false; break;
                    }
                }
                int source = (int)indices[i];
                if (copy && source >= 0 && source < parent.Count)
                {
                    int next = reverse ? Math.Max(source - 1, 0) : Math.Min(source + 1, parent.Count - 1);
                    float factor = state.Scales[copied], blend = state.Interpolations[copied];
                    if (Fields.IsVector(field))
                    {
                        var value = parent.Vectors(field)[source] * factor;
                        var nextValue = parent.Vectors(field)[next] * factor;
                        if (field == Field.Color || field == Field.GlowRgb)
                        {
                            value = Vector3.Clamp(value, Vector3.Zero, Vector3.One);
                            nextValue = Vector3.Clamp(nextValue, Vector3.Zero, Vector3.One);
                        }
                        if (carried > 0f) value = Vector3.Lerp(value, nextValue, carried);
                        b.Vectors(field)[i] = Vector3.Lerp(b.Vectors(field)[i], value, blend);
                    }
                    else if (Fields.IsScalar(field))
                    {
                        if (Fields.IsInteger(field)) b.Floats(field)[i] = parent.Floats(field)[source];
                        else
                        {
                            float value = parent.Floats(field)[source] * factor;
                            if (carried > 0f) value = Functions.Lerp(value, parent.Floats(field)[next] * factor, Math.Clamp(carried, 0f, 1f));
                            value = Functions.Lerp(b.Floats(field)[i], value, Math.Clamp(blend, 0f, 1f));
                            b.Floats(field)[i] = Fields.IsAlpha(field) ? Math.Clamp(value, 0f, 1f) : value;
                        }
                    }
                    else if (field == Field.BoneIndices)
                    {
                        b.BoneIndices[i] = parent.BoneIndices[source];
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

        static void Bind(ParticleBuffer parent, float[] ids, float[] indices, int particle, int source)
        {
            indices[particle] = source;
            ids[particle] = parent.Floats(Field.ParticleId)[source];
        }
    }

    sealed class InheritParentOperator : Operator
    {
        readonly Field field; readonly float scale; readonly int increment; readonly bool random;
        sealed class State { public int Index; }
        public InheritParentOperator(Kv kv) : base(kv)
        { field = kv.Field("m_nFieldOutput", Field.Radius); scale = kv.Float("m_flScale", 1f); increment = kv.Int("m_nIncrement", 1); random = kv.Bool("m_bRandomDistribution"); }
        public override void Operate(ParticleSystem s, float strength)
        {
            var parent = s.Parent?.Particles; if (parent == null || parent.Count == 0) return;
            var state = s.State<State>(this);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                if (random) state.Index = s.Random.NextIndex(parent.Count); else if (state.Index >= parent.Count) state.Index = 0;
                int from = state.Index; state.Index += increment;
                if (from >= 0 && from < parent.Count) InheritParentInitializer.Copy(parent, s.Particles, field, from, i, scale);
            }
        }
    }
}
