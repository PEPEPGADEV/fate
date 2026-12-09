using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class DistanceRemap : Operator
    {
        readonly Field field;
        readonly FloatInput min, max, outMin, outMax;
        readonly TransformInput start, end;
        readonly VectorInput scale;
        readonly bool between, los, active, additive;
        readonly float trace, losScale;
        readonly SetMethodKind method;

        public DistanceRemap(Kv kv, bool betweenTransforms) : base(kv)
        {
            between = betweenTransforms;
            field = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.FloatInput("m_flInputMin", 0f);
            max = kv.FloatInput("m_flInputMax", 128f);
            outMin = kv.FloatInput("m_flOutputMin", 0f);
            outMax = kv.FloatInput("m_flOutputMax", 1f);
            bool legacy = kv.Str("_class") == "C_OP_DistanceBetweenCPs";
            start = kv.TransformInput("m_TransformStart", TransformInput.ControlPoint(kv.Int("m_nStartCP"), true));
            end = kv.TransformInput("m_TransformEnd", TransformInput.ControlPoint(kv.Int("m_nEndCP", legacy ? 1 : 0), true));
            los = kv.Bool("m_bLOS");
            trace = kv.Float("m_flMaxTraceLength", -1f);
            losScale = kv.Float("m_flLOSScale");
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            active = kv.Bool("m_bActiveRange");
            additive = kv.Bool("m_bAdditive");
            scale = kv.VectorInput("m_vecComponentScale", Vector3.One);
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(field) ? PMath.InitialFieldMask(method, field) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field)) return;
            var a = start.Next(s).Translation;
            var z = end.Next(s).Translation;
            float betweenDist = between ? Vector3.Distance(a, z) : 0f;
            if (between && los) betweenDist = PMath.TraceLosDistance(s, a, z, betweenDist, trace, losScale);
            var b = s.Particles;
            var values = b.Floats(field);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(field) : null;
            var positions = !between ? b.Vectors(Field.Position) : null;
            bool minPerParticle = min.IsPerParticle, maxPerParticle = max.IsPerParticle;
            bool outMinPerParticle = outMin.IsPerParticle, outMaxPerParticle = outMax.IsPerParticle;
            bool scalePerParticle = !between && scale.IsPerParticle;
            bool saturateOut = !between && Fields.IsAlpha(field);
            float constLow = minPerParticle ? 0f : min.Eval(s);
            float constHigh = maxPerParticle ? 0f : max.Eval(s);
            if (!between) { constLow *= constLow; constHigh *= constHigh; }
            float constOutMin = outMinPerParticle ? 0f : outMin.Eval(s);
            float constOutMax = outMaxPerParticle ? 0f : outMax.Eval(s);
            if (saturateOut) { constOutMin = PMath.Saturate(constOutMin); constOutMax = PMath.Saturate(constOutMax); }
            var constScale = !between && !scalePerParticle ? scale.Eval(s) : Vector3.One;
            float dt = s.FrameTime;
            Span<float> remapped = stackalloc float[4];
            Span<bool> pass = stackalloc bool[4];
            for (int block = 0; block < b.Count; block += 4)
            {
                bool any = false;
                int blockEnd = Math.Min(block + 4, b.Count);
                for (int i = block; i < blockEnd; i++)
                {
                    float low = minPerParticle ? min.Eval(s, i) : constLow;
                    float high = maxPerParticle ? max.Eval(s, i) : constHigh;
                    if (!between)
                    {
                        if (minPerParticle) low *= low;
                        if (maxPerParticle) high *= high;
                    }
                    float distance = between ? betweenDist : ((positions[i] - a) * (scalePerParticle ? scale.Eval(s, i) : constScale)).LengthSquared();
                    bool allowed = between || !active || distance >= low && distance <= high;
                    pass[i - block] = allowed;
                    any |= allowed;
                    if (!between && los && allowed) distance = PMath.TraceLosDistance(s, a, positions[i], distance, trace, losScale);
                    float x = outMinPerParticle ? (saturateOut ? PMath.Saturate(outMin.Eval(s, i)) : outMin.Eval(s, i)) : constOutMin;
                    float y = outMaxPerParticle ? (saturateOut ? PMath.Saturate(outMax.Eval(s, i)) : outMax.Eval(s, i)) : constOutMax;
                    remapped[i - block] = PMath.RemapValClamped(distance, low, high, x, y);
                }
                if (!any) continue;
                for (int i = block; i < blockEnd; i++)
                {
                    float value = PMath.Apply(method, remapped[i - block], initial != null ? initial[i] : 0f, values[i], dt);
                    float result = PMath.Lerp(values[i], value, pass[i - block] ? strength : 0f);
                    values[i] = !between && additive ? values[i] + result : result;
                }
            }
        }
    }

    sealed class PercentageBetweenTransforms : Operator
    {
        readonly Field field;
        readonly float min, max, outMin, outMax;
        readonly TransformInput start, end;
        readonly SetMethodKind method;
        readonly bool active, radial;

        public PercentageBetweenTransforms(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.Float("m_flInputMin");
            max = kv.Float("m_flInputMax", 1f);
            outMin = kv.Float("m_flOutputMin");
            outMax = kv.Float("m_flOutputMax", 1f);
            bool legacy = kv.Str("_class") == "C_OP_PercentageBetweenCPs";
            start = kv.TransformInput("m_TransformStart", TransformInput.ControlPoint(kv.Int("m_nStartCP"), true));
            end = kv.TransformInput("m_TransformEnd", TransformInput.ControlPoint(kv.Int("m_nEndCP", legacy ? 1 : 0), true));
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            active = kv.Bool("m_bActiveRange");
            radial = kv.Bool("m_bRadialCheck", true);
            if (Fields.IsAlpha(field)) { outMin = PMath.Saturate(outMin); outMax = PMath.Saturate(outMax); }
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(field) ? PMath.InitialFieldMask(method, field) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field)) return;
            var a = start.Next(s).Translation;
            var z = end.Next(s).Translation;
            var axis = z - a;
            float length = axis.Length();
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var values = b.Floats(field);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(field) : null;
            for (int i = 0; i < b.Count; i++)
            {
                float p = radial ? (Vector3.Distance(pos[i], a) + PMath.FloatEpsilon) / (length + PMath.FloatEpsilon)
                    : axis.LengthSquared() < 1e-5f ? 0f : Vector3.Dot(axis, pos[i] - a) / axis.LengthSquared();
                if (active && (p < min || p > max)) continue;
                values[i] = PMath.Apply(method, PMath.RemapValClamped(p, min, max, outMin, outMax), initial != null ? initial[i] : 0f, values[i], s.FrameTime);
            }
        }
    }

    sealed class RemapCPtoScalar : Operator
    {
        readonly int cp, component;
        readonly Field field;
        readonly float min, max, outMin, outMax, start, end, interp;
        readonly SetMethodKind method;
        sealed class State : IReusableState { public bool Started; public float Last, Start; public void Reset() { Started = false; Last = Start = 0f; } }

        public RemapCPtoScalar(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCPInput");
            component = Math.Clamp(kv.Int("m_nField"), 0, 2);
            field = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.Float("m_flInputMin");
            max = kv.Float("m_flInputMax", 1f);
            outMin = kv.Float("m_flOutputMin");
            outMax = kv.Float("m_flOutputMax", 1f);
            start = kv.Float("m_flStartTime", -1f);
            end = kv.Float("m_flEndTime", -1f);
            interp = kv.Float("m_flInterpRate");
            if (interp > 0f) AllocateStateSlot();
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(field) ? PMath.InitialFieldMask(method, field) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            var p = s.ControlPointRef(cp).Position;
            float input = component == 0 ? p.X : component == 1 ? p.Y : p.Z, blend = 1f;
            if (interp > 0f)
            {
                var state = s.State<State>(this);
                if (!state.Started) { state.Started = true; state.Start = s.Age; state.Last = input; }
                else
                {
                    float until = state.Start + interp;
                    if (state.Last != input || s.Age > until) { state.Start = s.Age; state.Last = input; until = state.Start + interp; }
                    blend = PMath.RemapValClamped(s.Age, state.Start, until, 0f, 1f);
                }
            }
            if (!Fields.IsScalar(field)) return;
            float a = Fields.IsAlpha(field) ? PMath.Saturate(outMin) : outMin;
            float z = Fields.IsAlpha(field) ? PMath.Saturate(outMax) : outMax;
            float value = PMath.RemapValClamped(input, min, max, a, z);
            var b = s.Particles;
            var values = b.Floats(field);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(field) : null;
            var times = start != -1f && end != -1f ? b.Floats(Field.CreationTime) : null;
            for (int i = 0; i < b.Count; i++)
            {
                if (times != null && (times[i] < start || times[i] >= end)) continue;
                float target = PMath.Apply(method, value, initial != null ? initial[i] : 0f, values[i], s.FrameTime);
                float result = PMath.Lerp(values[i], target, blend);
                values[i] = Fields.IsInteger(field) ? (int)result : result;
            }
        }
    }

    sealed class RemapCPtoVector : Operator
    {
        readonly int cp, local;
        readonly Field field;
        readonly Vector3 min, max, outMin, outMax;
        readonly float start, end, interp;
        readonly SetMethodKind method;
        readonly bool offset, accelerate;
        sealed class State : IReusableState { public bool Started; public Vector3 Last; public float Start; public void Reset() { Started = false; Last = Vector3.Zero; Start = 0f; } }

        public RemapCPtoVector(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCPInput");
            field = kv.Field("m_nFieldOutput", Field.Position);
            local = kv.Int("m_nLocalSpaceCP", -1);
            min = kv.Vec("m_vInputMin");
            max = kv.Vec("m_vInputMax");
            outMin = kv.Vec("m_vOutputMin");
            outMax = kv.Vec("m_vOutputMax");
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            offset = kv.Bool("m_bOffset");
            accelerate = kv.Bool("m_bAccelerate");
            start = kv.Float("m_flStartTime", -1f);
            end = kv.Float("m_flEndTime", -1f);
            interp = kv.Float("m_flInterpRate");
            if (interp > 0f) AllocateStateSlot();
        }

        bool ReadsInitialVector => PMath.ReadsInitial(method) || method == SetMethodKind.RampCurrent;
        public override ulong RequiredInitialFields => Fields.IsVector(field) && ReadsInitialVector ? Mask(field) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(field)) return;
            var input = s.ControlPointRef(cp).Position;
            var a = outMin;
            var z = outMax;
            if (local != -1) { var matrix = s.ControlPointRef(local).Rotation; a = Vector3.TransformNormal(a, matrix); z = Vector3.TransformNormal(z, matrix); }
            float blend = 1f;
            if (interp > 0f)
            {
                var state = s.State<State>(this);
                if (!state.Started) { state.Started = true; state.Start = s.Age; state.Last = input; }
                else
                {
                    float until = state.Start + interp;
                    if (state.Last != input || s.Age > until) { state.Start = s.Age; state.Last = input; until = state.Start + interp; }
                    blend = PMath.RemapValClamped(s.Age, state.Start, until, 0f, 1f);
                }
            }
            var value = PMath.RemapVec(input, min, max, a, z);
            var b = s.Particles;
            var values = b.Vectors(field);
            var initial = ReadsInitialVector ? b.InitialVectors(field) : null;
            var times = start != -1f && end != -1f ? b.Floats(Field.CreationTime) : null;
            bool position = field == Field.Position || field == Field.PositionPrevious;
            var prev = position ? b.Vectors(Field.PositionPrevious) : null;
            for (int i = 0; i < b.Count; i++)
            {
                if (times != null && (times[i] < start || times[i] >= end)) continue;
                var current = values[i];
                var initVal = initial != null ? initial[i] : Vector3.Zero;
                var result = method == SetMethodKind.ScaleCurrent ? value * current.X
                    : method == SetMethodKind.RampCurrent ? value * s.FrameTime + initVal : PMath.Apply(method, value, initVal, current, s.FrameTime);
                result = Vector3.Lerp(current, result, blend);
                if (field == Field.Color || field == Field.GlowRgb) result = Vector3.Clamp(result, Vector3.Zero, Vector3.One);
                if (!position) { values[i] = result; continue; }
                if (accelerate && !offset) { values[i] = result * s.FrameTime; continue; }
                var previous = prev[i];
                if (offset) { var delta = result; result = current + delta; previous += delta; } else previous = result;
                values[i] = accelerate ? result * (1f + s.FrameTime) : result;
                prev[i] = previous;
            }
        }
    }

    sealed class RemapDirectionToCPToVector : Operator
    {
        readonly int controlPoint;
        readonly Field output, strengthField;
        readonly float scale;
        readonly bool normalize, hasRotation;
        readonly Matrix4x4 rotation;

        public RemapDirectionToCPToVector(Kv kv) : base(kv)
        {
            controlPoint = kv.Int("m_nCP");
            output = kv.Field("m_nFieldOutput", Field.Position);
            scale = kv.Float("m_flScale", 1f);
            normalize = kv.Bool("m_bNormalize");
            strengthField = kv.Field("m_nFieldStrength", Field.NoneDisabled);
            var axis = kv.Vec("m_vecOffsetAxis");
            float rot = PMath.Deg(kv.Float("m_flOffsetRot"));
            hasRotation = rot != 0f && axis.LengthSquared() > 1e-12f;
            rotation = hasRotation ? Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), rot) : Matrix4x4.Identity;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var positions = b.Vectors(Field.Position);
            var values = b.Vectors(output);
            var strengths = strengthField != Field.NoneDisabled && Fields.IsScalar(strengthField) ? b.Floats(strengthField) : null;
            var center = s.ControlPointRef(controlPoint).Position;
            float factor = normalize ? scale : scale / Math.Max(1e-20f, s.PreviousStep);
            for (int i = 0; i < b.Count; i++)
            {
                var direction = positions[i] - center;
                if (hasRotation) direction = Vector3.Transform(direction, rotation);
                if (normalize) direction = PMath.SafeNormalize(direction, Vector3.Zero, 0f);
                var value = direction * factor;
                values[i] = strengths != null ? Vector3.Lerp(values[i], value, PMath.Saturate(strengths[i])) : value;
            }
        }
    }

    sealed class RemapVelocityToVector : Operator
    {
        readonly Field output;
        readonly float scale;
        readonly bool normalize;

        public RemapVelocityToVector(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Position);
            scale = kv.Float("m_flScale", 1f);
            normalize = kv.Bool("m_bNormalize");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (output == Field.Position || output == Field.PositionPrevious || !Fields.IsVector(output)) return;
            float perSec = s.PreviousStep > 0f ? scale / s.PreviousStep : 0f;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var o = b.Vectors(output);
            for (int i = 0; i < b.Count; i++)
            {
                var vel = pos[i] - prev[i];
                if (normalize)
                {
                    if (vel != Vector3.Zero) o[i] = PMath.SafeNormalize(vel) * scale;
                }
                else o[i] = vel * perSec;
            }
        }
    }

    sealed class RemapTransformOrientationToYaw : Operator
    {
        readonly TransformInput transform;
        readonly Field output;
        readonly float rotOffset, spinStrength;

        public RemapTransformOrientationToYaw(Kv kv) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            output = kv.Field("m_nFieldOutput", Field.Yaw);
            rotOffset = kv.Float("m_flRotOffset");
            spinStrength = kv.Float("m_flSpinStrength", 1f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var rot = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(transform.Next(s)));
            var forward = Vector3.Transform(Vector3.UnitX, rot);
            float yaw = MathF.Atan2(forward.Y, forward.X) + MathF.PI + PMath.Deg(rotOffset);
            float w = strength * spinStrength;
            var b = s.Particles;
            var o = b.Floats(output);
            for (int i = 0; i < b.Count; i++) o[i] = o[i] * (1f - w) + yaw * w;
        }
    }

    sealed class Orient2DRelToCPOperator : Operator
    {
        readonly int cp;
        readonly Field output;
        readonly float offset, spinStrength;

        public Orient2DRelToCPOperator(Kv kv) : base(kv)
        {
            offset = PMath.Deg(kv.Float("m_flRotOffset"));
            spinStrength = kv.Float("m_flSpinStrength", 1f);
            cp = kv.Int("m_nCP");
            output = kv.Field("m_nFieldOutput", Field.Roll);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var center = s.ControlPointRef(cp).Position;
            var pos = s.Particles.Vectors(Field.Position);
            var o = s.Particles.Floats(output);
            for (int i = 0; i < s.Particles.Count; i++)
                if (Orient2DRelToCP.Angle(pos[i], center) is float a) o[i] = PMath.Lerp(o[i], a + offset, spinStrength);
        }
    }

    sealed class RemapTransformVisibilityToScalar : Operator
    {
        const float FullyVisible = 1f;
        readonly SetMethodKind method;
        readonly Field output;
        readonly float inputMin, inputMax, outputMin, outputMax;

        public RemapTransformVisibilityToScalar(Kv kv) : base(kv)
        {
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            output = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(output)) { outputMin = PMath.Saturate(outputMin); outputMax = PMath.Saturate(outputMax); }
            kv.Ignore("m_TransformInput", "visibility always reads as full (VRF), so the transform is never sampled");
            kv.Ignore("m_flRadius", "visibility always reads as full (VRF), so the test radius is never used");
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(output) ? PMath.InitialFieldMask(method, output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            float value = PMath.RemapValClamped(FullyVisible, inputMin, inputMax, outputMin, outputMax);
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(output) : null;
            for (int i = 0; i < b.Count; i++)
            {
                float target = PMath.Apply(method, value, initial != null ? initial[i] : 0f, o[i], s.FrameTime);
                o[i] += (target - o[i]) * strength;
            }
        }
    }

    sealed class PercentageBetweenTransformLerpCPs : Operator
    {
        readonly Field field;
        readonly float min, max;
        readonly TransformInput start, end;
        readonly int outStartCp, outStartField, outEndCp, outEndField;
        readonly SetMethodKind method;
        readonly bool active, radial;

        public PercentageBetweenTransformLerpCPs(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.Float("m_flInputMin");
            max = kv.Float("m_flInputMax", 1f);
            start = kv.TransformInput("m_TransformStart", TransformInput.ControlPoint(kv.Int("m_nStartCP"), true));
            end = kv.TransformInput("m_TransformEnd", TransformInput.ControlPoint(kv.Int("m_nEndCP", 1), true));
            outStartCp = kv.Int("m_nOutputStartCP", 2);
            outStartField = Math.Clamp(kv.Int("m_nOutputStartField"), 0, 2);
            outEndCp = kv.Int("m_nOutputEndCP", 2);
            outEndField = Math.Clamp(kv.Int("m_nOutputEndField"), 0, 2);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            active = kv.Bool("m_bActiveRange");
            radial = kv.Bool("m_bRadialCheck", true);
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(field) ? PMath.InitialFieldMask(method, field) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field)) return;
            var a = start.Next(s).Translation;
            var z = end.Next(s).Translation;
            var axis = z - a;
            float length = axis.Length();
            var sp = s.ControlPointRef(outStartCp).Position;
            var ep = s.ControlPointRef(outEndCp).Position;
            float outMin = outStartField == 0 ? sp.X : outStartField == 1 ? sp.Y : sp.Z;
            float outMax = outEndField == 0 ? ep.X : outEndField == 1 ? ep.Y : ep.Z;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var values = b.Floats(field);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(field) : null;
            for (int i = 0; i < b.Count; i++)
            {
                float p = radial ? (Vector3.Distance(pos[i], a) + PMath.FloatEpsilon) / (length + PMath.FloatEpsilon)
                    : axis.LengthSquared() < 1e-5f ? 0f : Vector3.Dot(axis, pos[i] - a) / axis.LengthSquared();
                if (active && (p < min || p > max)) continue;
                float val = PMath.RemapValClamped(p, min, max, outMin, outMax);
                values[i] = PMath.Apply(method, val, initial != null ? initial[i] : 0f, values[i], s.FrameTime);
            }
        }
    }

    sealed class RemapCPVelocityToVector : Operator
    {
        readonly int cp;
        readonly Field field;
        readonly float scale;
        readonly bool normalize;

        public RemapCPVelocityToVector(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nControlPoint");
            field = kv.Field("m_nFieldOutput", Field.Position);
            scale = kv.Float("m_flScale", 1f);
            normalize = kv.Bool("m_bNormalize");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(field)) return;
            var delta = s.ControlPointRef(cp).Position - s.PreviousControlPointRef(cp).Position;
            var value = normalize
                ? PMath.SafeNormalize(delta) * scale
                : (s.PreviousStep > 0f ? delta * (scale / s.PreviousStep) : Vector3.Zero);
            var dst = s.Particles.Vectors(field);
            for (int i = 0; i < s.Particles.Count; i++) dst[i] = value;
        }
    }

    sealed class SetCPOrientationToGroundNormal : Operator
    {
        readonly float interpRate, maxTraceLength, toleranceSq, traceOffset;
        readonly int inputCp, outputCp;

        sealed class State : IReusableState
        {
            public bool Initialized;
            public Quaternion Current = Quaternion.Identity, Target = Quaternion.Identity;
            public Vector3 LastTracePos = new Vector3(float.MaxValue);
            public float InterpStartTime;
            public void Reset()
            {
                Initialized = false;
                Current = Target = Quaternion.Identity;
                LastTracePos = new Vector3(float.MaxValue);
                InterpStartTime = 0f;
            }
        }

        public SetCPOrientationToGroundNormal(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            interpRate = kv.Float("m_flInterpRate");
            maxTraceLength = kv.Float("m_flMaxTraceLength", 128f);
            float tol = kv.Float("m_flTolerance", 32f);
            toleranceSq = tol * tol;
            traceOffset = kv.Float("m_flTraceOffset", 64f);
            inputCp = kv.Int("m_nInputCP");
            outputCp = kv.Int("m_nOutputCP", 1);
            kv.Ignore("m_CollisionGroupName", "VRF does not parse collision groups; ground heightfield is the only geometry here");
        }

        internal override bool WritesControlPointOrLifecycle => true;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var st = s.State<State>(this);
            ref readonly var input = ref s.ControlPointRef(inputCp);
            if (!st.Initialized)
            {
                var rotMat = s.FrameTime == 0f ? input.Rotation : s.PreviousControlPointRef(inputCp).Rotation;
                st.Current = st.Target = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rotMat));
                st.Initialized = true;
            }
            var pos = input.Position;
            if (Vector3.DistanceSquared(pos, st.LastTracePos) > toleranceSq)
            {
                st.LastTracePos = pos;
                var start = pos + new Vector3(0f, 0f, traceOffset);
                var end = start - new Vector3(0f, 0f, maxTraceLength);
                var forward = PMath.TraceGround(s.GroundHeight, start, end, out _)
                    ? PMath.GroundNormal(s.GroundHeight, pos.X, pos.Y)
                    : Vector3.UnitZ;
                var q = ForwardToQuaternion(forward);
                ApplyOrientation(s, outputCp, q);
                if (interpRate > 0f) { st.Target = q; st.InterpStartTime = s.Age; }
            }
            float interpEnd = st.InterpStartTime + interpRate;
            if (interpRate <= 0f || interpEnd <= s.Age) return;
            st.Current = Quaternion.Slerp(st.Current, st.Target, PMath.RemapValClamped(s.Age, st.InterpStartTime, interpEnd, 0f, 1f));
            ApplyOrientation(s, outputCp, st.Current);
        }

        static Quaternion ForwardToQuaternion(Vector3 forward)
        {
            forward = PMath.SafeNormalize(forward, Vector3.UnitZ);
            Vector3 left, up;
            if (MathF.Abs(forward.X) < 0.001f && MathF.Abs(forward.Y) < 0.001f)
            {
                left = Vector3.UnitY;
                up = new Vector3(-forward.Z, 0f, 0f);
            }
            else
            {
                var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
                left = -right;
                up = Vector3.Normalize(Vector3.Cross(right, forward));
            }
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                forward.X, forward.Y, forward.Z, 0f,
                left.X, left.Y, left.Z, 0f,
                up.X, up.Y, up.Z, 0f,
                0f, 0f, 0f, 1f)));
        }

        static void ApplyOrientation(ParticleSystem s, int cp, Quaternion q) =>
            s.SetControlPointOrientation(cp,
                Vector3.Transform(Vector3.UnitX, q),
                Vector3.Transform(Vector3.UnitY, q),
                Vector3.Transform(Vector3.UnitZ, q));
    }
}
