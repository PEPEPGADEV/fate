using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class RemapParticleCountToScalar : Operator
    {
        readonly FloatInput inputMin, inputMax, outputMin, outputMax;
        readonly Field output;
        readonly SetMethodKind method;
        readonly bool activeRange;

        public RemapParticleCountToScalar(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.FloatInput("m_nInputMin", 0f);
            inputMax = kv.FloatInput("m_nInputMax", 1f);
            outputMin = kv.FloatInput("m_flOutputMin", 0f);
            outputMax = kv.FloatInput("m_flOutputMax", 1f);
            activeRange = kv.Bool("m_bActiveRange");
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(output) ? PMath.InitialFieldMask(method, output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            int min = (int)inputMin.Eval(s), max = (int)inputMax.Eval(s);
            float outMin = outputMin.Eval(s), outMax = outputMax.Eval(s);
            if (Fields.IsAlpha(output)) { outMin = PMath.Saturate(outMin); outMax = PMath.Saturate(outMax); }
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(output) : null;
            for (int i = 0; i < b.Count; i++)
            {
                if (activeRange && (i < min || i >= max)) continue;
                float v = PMath.Apply(method, PMath.RemapValClamped(i, min, max, outMin, outMax), initial != null ? initial[i] : 0f, o[i], s.FrameTime);
                o[i] = PMath.Lerp(o[i], v, strength);
            }
        }
    }

    sealed class VectorNoise : Operator
    {
        readonly Field output;
        readonly Vector3 min, max;
        readonly float scale, timeScale;
        readonly bool additive;

        public VectorNoise(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Color);
            min = kv.Vec("m_vecOutputMin", Vector3.Zero);
            max = kv.Vec("m_vecOutputMax", Vector3.One);
            scale = kv.Float("m_fl4NoiseScale", 0.1f);
            timeScale = kv.Float("m_flNoiseAnimationTimeScale");
            additive = kv.Bool("m_bAdditive");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var valueScale = (max - min) * 0.5f;
            var valueBase = valueScale + min;
            float timeOffset = timeScale * s.Age;
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var o = b.Vectors(output);
            var pos = b.Vectors(Field.Position);
            bool movesPrevious = additive && output == Field.Position;
            var prev = movesPrevious ? b.Vectors(Field.PositionPrevious) : null;
            float step = s.FrameTime * strength;
            for (int i = 0; i < b.Count; i++)
            {
                var first = pos[i] * scale;
                first.X += timeOffset;
                var second = first + new Vector3(100000.5f, 300000.25f, 9000001f);
                var third = second + new Vector3(110000.25f, 310000.75f, 9100000f);
                var v = new Vector3(Noise.Value3D(first), Noise.Value3D(second), Noise.Value3D(third)) * valueScale + valueBase;
                if (!additive) { o[i] = v; continue; }
                v *= step;
                o[i] += v;
                if (movesPrevious) prev[i] += v;
            }
        }
    }

    sealed class MaxVelocity : Operator
    {
        readonly FloatInput maxSpeed, minSpeed;

        public MaxVelocity(Kv kv) : base(kv)
        {
            maxSpeed = kv.FloatInput("m_flMaxVelocity", 0f);
            minSpeed = kv.FloatInput("m_flMinVelocity", 0f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            float dt = s.FrameTime;
            bool minPerParticle = minSpeed.IsPerParticle, maxPerParticle = maxSpeed.IsPerParticle;
            float constMin = minPerParticle ? 0f : minSpeed.Eval(s);
            float constMax = maxPerParticle ? 0f : maxSpeed.Eval(s);
            float constMinStep = constMin * dt, constMaxStep = constMax * dt;
            Span<Vector3> steps = stackalloc Vector3[4];
            Span<float> mins = stackalloc float[4];
            for (int offset = 0; offset < b.Count; offset += 4)
            {
                int length = Math.Min(4, b.Count - offset);
                bool anyMinimum = !minPerParticle && constMin > 0f, anyAtRest = false;
                for (int lane = 0; lane < length; lane++)
                {
                    int i = offset + lane;
                    steps[lane] = pos[i] - prev[i];
                    if (minPerParticle)
                    {
                        float mv = minSpeed.Eval(s, i);
                        mins[lane] = mv;
                        anyMinimum |= mv > 0f;
                    }
                    anyAtRest |= steps[lane].LengthSquared() <= 0f;
                }
                if (anyMinimum && anyAtRest)
                {
                    for (int lane = 0; lane < length; lane++)
                    {
                        var step = steps[lane];
                        if (step.LengthSquared() <= 0f) { step.X = s.Random.Between(-0.1f, 0.1f); step.Y = s.Random.Between(-0.1f, 0.1f); }
                        step.Z = 0.1f - step.X - step.Y;
                        steps[lane] = step;
                    }
                }
                for (int lane = 0; lane < length; lane++)
                {
                    int i = offset + lane;
                    var step = steps[lane];
                    float len = step.Length();
                    float maxStep = maxPerParticle ? maxSpeed.Eval(s, i) * dt : constMaxStep;
                    float minStep = minPerParticle ? mins[lane] * dt : constMinStep;
                    float k = 1f;
                    if (maxStep < len && len > 0f) k = maxStep / len;
                    if (len < minStep) k = minStep / len;
                    pos[i] = BlendByStrength(pos[i], step * k + prev[i], strength);
                }
            }
        }
    }

    sealed class SetVec : Operator
    {
        readonly Field output;
        readonly VectorInput value;
        readonly FloatInput lerp;
        readonly SetMethodKind method;
        readonly bool normalize;

        public SetVec(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Color);
            value = kv.VectorInput("m_InputValue", Vector3.Zero);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            lerp = kv.FloatInput("m_Lerp", 1f);
            normalize = kv.Bool("m_bNormalizedOutput");
        }

        public override ulong RequiredInitialFields => Fields.IsVector(output) ? PMath.InitialFieldMask(method, output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var o = b.Vectors(output);
            var initial = PMath.ReadsInitial(method) ? b.InitialVectors(output) : null;
            bool unit = output == Field.Color || output == Field.GlowRgb;
            bool valuePerParticle = value.IsPerParticle, lerpPerParticle = lerp.IsPerParticle;
            var constVal = valuePerParticle ? Vector3.Zero : value.Eval(s);
            float constLerp = lerpPerParticle ? 0f : PMath.Saturate(lerp.Eval(s) * strength);
            float dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                var v = valuePerParticle ? value.Eval(s, i) : constVal;
                float l = lerpPerParticle ? PMath.Saturate(lerp.Eval(s, i) * strength) : constLerp;
                var target = PMath.Apply(method, v, initial != null ? initial[i] : Vector3.Zero, o[i], dt);
                if (unit) target = Vector3.Clamp(target, Vector3.Zero, Vector3.One);
                var r = Vector3.Lerp(o[i], target, l);
                if (normalize && r != Vector3.Zero) r = PMath.SafeNormalize(r);
                o[i] = r;
            }
        }
    }

    sealed class SetVectorAttributeToVectorExpression : Operator
    {
        enum Expression : byte { Add, Subtract, Mul, Divide, Input1, Min, Max, CrossProduct, Lerp, Invalid }

        readonly Expression expression;
        readonly SetMethodKind method;
        readonly VectorInput input1, input2;
        readonly FloatInput lerp;
        readonly Field outputField;
        readonly bool normalizedOutput;

        public SetVectorAttributeToVectorExpression(Kv kv) : base(kv)
        {
            expression = kv.Str("m_nExpression", "VECTOR_EXPRESSION_ADD") switch
            {
                "VECTOR_EXPRESSION_ADD" => Expression.Add,
                "VECTOR_EXPRESSION_SUBTRACT" => Expression.Subtract,
                "VECTOR_EXPRESSION_MUL" => Expression.Mul,
                "VECTOR_EXPRESSION_DIVIDE" => Expression.Divide,
                "VECTOR_EXPRESSION_INPUT_1" => Expression.Input1,
                "VECTOR_EXPRESSION_MIN" => Expression.Min,
                "VECTOR_EXPRESSION_MAX" => Expression.Max,
                "VECTOR_EXPRESSION_CROSSPRODUCT" => Expression.CrossProduct,
                "VECTOR_EXPRESSION_LERP" => Expression.Lerp,
                _ => Expression.Invalid,
            };
            input1 = kv.VectorInput("m_vInput1", Vector3.Zero);
            input2 = kv.VectorInput("m_vInput2", Vector3.Zero);
            lerp = kv.FloatInput("m_flLerp", 0f);
            outputField = kv.Field("m_nOutputField", Field.Normal);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            normalizedOutput = kv.Bool("m_bNormalizedOutput", false);
        }

        public override ulong RequiredInitialFields => Fields.IsVector(outputField) ? PMath.InitialFieldMask(method, outputField) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(outputField)) return;
            var b = s.Particles;
            var outputs = b.Vectors(outputField);
            var initial = PMath.ReadsInitial(method) ? b.InitialVectors(outputField) : null;
            float dt = s.FrameTime;
            bool clampUnit = outputField == Field.Color;
            bool uses1 = expression != Expression.Invalid;
            bool uses2 = uses1 && expression != Expression.Input1;
            bool usesLerp = expression == Expression.Lerp;
            bool p1 = uses1 && input1.IsPerParticle, p2 = uses2 && input2.IsPerParticle, pL = usesLerp && lerp.IsPerParticle;
            var c1 = uses1 && !p1 ? input1.Eval(s) : Vector3.Zero;
            var c2 = uses2 && !p2 ? input2.Eval(s) : Vector3.Zero;
            float cL = usesLerp && !pL ? lerp.Eval(s) : 0f;
            for (int i = 0; i < b.Count; i++)
            {
                var a = p1 ? input1.Eval(s, i) : c1;
                var c = p2 ? input2.Eval(s, i) : c2;
                float t = pL ? lerp.Eval(s, i) : cL;
                var evaluated = Evaluate(a, c, t);
                var result = evaluated.HasValue ? evaluated.Value * strength : (i >= 4 ? outputs[i - 4] : Vector3.Zero);
                var value = PMath.Apply(method, result, initial != null ? initial[i] : Vector3.Zero, outputs[i], dt);
                if (clampUnit) value = Vector3.Clamp(value, Vector3.Zero, Vector3.One);
                if (normalizedOutput) value = PMath.SafeNormalize(value, Vector3.Zero, PMath.FloatEpsilon * PMath.FloatEpsilon);
                outputs[i] = value;
            }
        }

        Vector3? Evaluate(Vector3 a, Vector3 b, float t) => expression switch
        {
            Expression.Add => a + b,
            Expression.Subtract => a - b,
            Expression.Mul => a * b,
            Expression.Divide => a / new Vector3(NonZero(b.X), NonZero(b.Y), NonZero(b.Z)),
            Expression.Input1 => a,
            Expression.Min => Vector3.Min(a, b),
            Expression.Max => Vector3.Max(a, b),
            Expression.CrossProduct => Vector3.Cross(a, b),
            Expression.Lerp => Vector3.Lerp(a, b, Math.Clamp(t, 0f, 1f)),
            _ => null,
        };

        static float NonZero(float value) => MathF.Abs(value) < 1e-12f ? (value < 0f ? -PMath.FloatEpsilon : PMath.FloatEpsilon) : value;
    }

    sealed class OscillateScalarSimple : Operator
    {
        readonly Field output;
        readonly float rate, frequency, mult, add;

        public OscillateScalarSimple(Kv kv) : base(kv)
        {
            output = kv.Field("m_nField", Field.Alpha);
            rate = kv.Float("m_Rate");
            frequency = kv.Float("m_Frequency", 1f);
            mult = kv.Float("m_flOscMult", 2f);
            add = kv.Float("m_flOscAdd", 0.5f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float d = PMath.SinPi(frequency * (mult * s.Age + add)) * (rate * (strength * s.FrameTime));
            if (!Fields.IsScalar(output)) return;
            var o = s.Particles.Floats(output);
            for (int i = 0; i < s.Particles.Count; i++) o[i] = Fields.ClampSet(output, o[i] + d);
        }
    }

    sealed class OscillateScalar : Operator
    {
        const int FrequencyOffset = 0, RateOffset = 1, StartTimeOffset = 11, EndTimeOffset = 12;
        readonly Field output;
        readonly float rateMin, rateMax, freqMin, freqMax, startMin, startMax, endMin, endMax, mult, add;
        readonly bool proportional, proportionalWindow;

        public OscillateScalar(Kv kv) : base(kv)
        {
            output = kv.Field("m_nField", Field.Alpha);
            rateMin = kv.Float("m_RateMin");
            rateMax = kv.Float("m_RateMax");
            freqMin = kv.Float("m_FrequencyMin", 1f);
            freqMax = kv.Float("m_FrequencyMax", 1f);
            startMin = kv.Float("m_flStartTime_min");
            startMax = kv.Float("m_flStartTime_max");
            endMin = kv.Float("m_flEndTime_min", 1f);
            endMax = kv.Float("m_flEndTime_max", 1f);
            mult = kv.Float("m_flOscMult", 2f);
            add = kv.Float("m_flOscAdd", 0.5f);
            proportional = kv.Bool("m_bProportional", true);
            proportionalWindow = kv.Bool("m_bProportionalOp", true);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float sysAge = s.Age, systemPhase = mult * sysAge + add, step = strength * s.FrameTime;
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            var ids = b.Floats(Field.ParticleId);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int id = (int)ids[i];
                float st = s.Random.ForParticleBetween(id, StartTimeOffset, startMin, startMax);
                float et = s.Random.ForParticleBetween(id, EndTimeOffset, endMin, endMax);
                float age = sysAge - created[i], normalized = PMath.NormalizedAge(age, life[i]);
                float windowTime = proportionalWindow ? normalized : age;
                if (windowTime < st || windowTime >= et) continue;
                float frequency = s.Random.ForParticleBetween(id, FrequencyOffset, freqMin, freqMax);
                float rate = s.Random.ForParticleBetween(id, RateOffset, rateMin, rateMax);
                float phase = proportional ? normalized * frequency * mult + add : frequency * systemPhase;
                float v = o[i] + PMath.SinPi(phase) * (rate * step);
                o[i] = Fields.IsAlpha(output) ? PMath.Saturate(v) : v;
            }
        }
    }

    sealed class OscillateVectorSimple : Operator
    {
        readonly Field output;
        readonly Vector3 rate, frequency;
        readonly float mult, add;
        readonly bool offsetsPosition;

        public OscillateVectorSimple(Kv kv) : base(kv)
        {
            output = kv.Field("m_nField", Field.Position);
            rate = kv.Vec("m_Rate");
            frequency = kv.Vec("m_Frequency", Vector3.One);
            mult = kv.Float("m_flOscMult", 2f);
            add = kv.Float("m_flOscAdd", 0.5f);
            offsetsPosition = kv.Bool("m_bOffset") && output == Field.Position;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var phase = frequency * (mult * s.Age + add);
            var delta = rate * (strength * s.FrameTime)
                * new Vector3(PMath.SinPi(phase.X), PMath.SinPi(phase.Y), PMath.SinPi(phase.Z));
            var b = s.Particles;
            var values = b.Vectors(output);
            var previous = offsetsPosition ? b.Vectors(Field.PositionPrevious) : null;
            bool clampColor = output == Field.Color || output == Field.GlowRgb;
            for (int i = 0; i < b.Count; i++)
            {
                var value = values[i] + delta;
                values[i] = clampColor ? Vector3.Clamp(value, Vector3.Zero, Vector3.One) : value;
                if (previous != null) previous[i] += delta;
            }
        }
    }

    sealed class OscillateVector : Operator
    {
        readonly Field output;
        readonly Vector3 rateMin, rateMax, frequencyMin, frequencyMax;
        readonly FloatInput multiplier, offset, rateScale;
        readonly bool proportional, proportionalWindow, offsetsPosition;
        readonly float startMin, startMax, endMin, endMax;

        public OscillateVector(Kv kv) : base(kv)
        {
            output = kv.Field("m_nField", Field.Position);
            rateMin = kv.Vec("m_RateMin"); rateMax = kv.Vec("m_RateMax");
            frequencyMin = kv.Vec("m_FrequencyMin", Vector3.One); frequencyMax = kv.Vec("m_FrequencyMax", Vector3.One);
            multiplier = kv.FloatInput("m_flOscMult", 2f); offset = kv.FloatInput("m_flOscAdd", 0.5f);
            rateScale = kv.FloatInput("m_flRateScale", 1f);
            proportional = kv.Bool("m_bProportional", true); proportionalWindow = kv.Bool("m_bProportionalOp", true);
            startMin = kv.Float("m_flStartTime_min"); startMax = kv.Float("m_flStartTime_max");
            endMin = kv.Float("m_flEndTime_min", 1f); endMax = kv.Float("m_flEndTime_max", 1f);
            offsetsPosition = kv.Bool("m_bOffset") && output == Field.Position;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var values = b.Vectors(output);
            var previous = offsetsPosition ? b.Vectors(Field.PositionPrevious) : null;
            var lives = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            var ids = b.Floats(Field.ParticleId);
            float sysAge = s.Age, dt = s.FrameTime;
            bool multPerParticle = multiplier.IsPerParticle, offsetPerParticle = offset.IsPerParticle, scalePerParticle = rateScale.IsPerParticle;
            float constMult = multPerParticle ? 0f : multiplier.Eval(s);
            float constAdd = offsetPerParticle ? 0f : offset.Eval(s);
            float constScale = scalePerParticle ? 0f : rateScale.Eval(s);
            for (int i = 0; i < b.Count; i++)
            {
                float life = lives[i];
                if (life <= 0f) continue;
                int id = (int)ids[i];
                float age = sysAge - created[i];
                float normalized = PMath.NormalizedAge(age, life);
                float time = proportionalWindow ? normalized : age;
                if (time < s.Random.ForParticleBetween(id, 11, startMin, startMax)
                    || time >= s.Random.ForParticleBetween(id, 12, endMin, endMax)) continue;
                var rate = new Vector3(s.Random.ForParticleBetween(id, 3, rateMin.X, rateMax.X),
                    s.Random.ForParticleBetween(id, 7, rateMin.Y, rateMax.Y), s.Random.ForParticleBetween(id, 9, rateMin.Z, rateMax.Z));
                var frequency = new Vector3(s.Random.ForParticleBetween(id, 8, frequencyMin.X, frequencyMax.X),
                    s.Random.ForParticleBetween(id, 12, frequencyMin.Y, frequencyMax.Y), s.Random.ForParticleBetween(id, 15, frequencyMin.Z, frequencyMax.Z));
                float mult = multPerParticle ? multiplier.Eval(s, i) : constMult;
                float add = offsetPerParticle ? offset.Eval(s, i) : constAdd;
                var phase = proportional ? normalized * frequency * mult + new Vector3(add) : frequency * (mult * sysAge + add);
                float rs = scalePerParticle ? rateScale.Eval(s, i) : constScale;
                var delta = rate * (strength * dt * rs)
                    * new Vector3(PMath.SinPi(phase.X), PMath.SinPi(phase.Y), PMath.SinPi(phase.Z));
                var value = values[i] + delta;
                values[i] = output == Field.Color || output == Field.GlowRgb ? Vector3.Clamp(value, Vector3.Zero, Vector3.One) : value;
                if (previous != null) previous[i] += delta;
            }
        }
    }

    sealed class LerpScalar : Operator
    {
        readonly Field output;
        readonly FloatInput target;
        readonly float start, end;

        public LerpScalar(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Radius);
            target = kv.FloatInput("m_flOutput", 1f);
            start = kv.Float("m_flStartTime");
            end = kv.Float("m_flEndTime", 1f);
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(output) ? Mask(output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age;
            if (!target.IsPerParticle)
            {
                float goal = target.Eval(s);
                for (int i = 0; i < b.Count; i++)
                {
                    float t = (sysAge - created[i]) / (life[i] + PMath.FloatEpsilon);
                    if (!(t >= start && t <= end)) continue;
                    float v = start == end ? (t - end < 0f ? initial[i] : goal) : PMath.Lerp(initial[i], goal, PMath.Saturate((t - start) / (end - start)));
                    o[i] = PMath.Lerp(o[i], v, strength);
                }
                return;
            }
            var targets = PMath.FloatScratch(b.Count);
            for (int i = 0; i < b.Count; i++) targets[i] = target.Eval(s, i);
            int inWindow = 0;
            for (int i = 0; i < b.Count; i++)
            {
                float t = (sysAge - created[i]) / (life[i] + PMath.FloatEpsilon);
                if (!(t >= start && t <= end)) continue;
                float goal = targets[inWindow++];
                float v = start == end ? (t - end < 0f ? initial[i] : goal) : PMath.Lerp(initial[i], goal, PMath.Saturate((t - start) / (end - start)));
                o[i] = PMath.Lerp(o[i], v, strength);
            }
        }
    }

    sealed class LerpEndCapScalar : Operator
    {
        readonly Field field;
        readonly float output, time;
        sealed class State : IReusableState { public float Start = -1f; public void Reset() => Start = -1f; }

        public LerpEndCapScalar(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            field = kv.Field("m_nFieldOutput", Field.Radius);
            output = kv.Float("m_flOutput", 1f);
            time = kv.Float("m_flLerpTime", 1f);
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(field) ? Mask(field) : 0UL;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!s.InEndCap || !Fields.IsScalar(field)) return;
            var state = s.State<State>(this);
            var b = s.Particles;
            var values = b.Floats(field);
            var initial = b.InitialFloats(field);
            if (state.Start < 0f)
            {
                state.Start = s.Age;
                Array.Copy(values, initial, b.Count);
            }
            float t = Math.Clamp((s.Age - state.Start) / (time + PMath.FloatEpsilon), 0f, 1f);
            for (int i = 0; i < b.Count; i++) values[i] = PMath.Lerp(values[i], PMath.Lerp(initial[i], output, t), strength);
        }
    }

    sealed class ClampScalar : Operator
    {
        readonly Field output;
        readonly FloatInput min, max;

        public ClampScalar(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.FloatInput("m_flOutputMin", 0f);
            max = kv.FloatInput("m_flOutputMax", 1f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var o = s.Particles.Floats(output);
            bool minPerParticle = min.IsPerParticle, maxPerParticle = max.IsPerParticle;
            float constMin = minPerParticle ? 0f : min.Eval(s);
            float constMax = maxPerParticle ? 0f : max.Eval(s);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                float lo = minPerParticle ? min.Eval(s, i) : constMin;
                float hi = maxPerParticle ? max.Eval(s, i) : constMax;
                float c = Math.Min(Math.Max(o[i], lo), hi);
                o[i] = strength >= 1f ? c : PMath.Lerp(o[i], c, strength);
            }
        }
    }

    sealed class CycleScalar : Operator
    {
        readonly Field dest;
        readonly float startValue, endValue, cycleTime;
        readonly bool doNotRepeat, synchronize;
        readonly int cpScale, cpFieldMin, cpFieldMax;
        readonly SetMethodKind method;
        internal override int ScaleControlPoint => cpScale;

        public CycleScalar(Kv kv) : base(kv)
        {
            dest = kv.Field("m_nDestField", Field.Alpha);
            startValue = kv.Float("m_flStartValue");
            endValue = kv.Float("m_flEndValue", 1f);
            cycleTime = kv.Float("m_flCycleTime", 1f);
            doNotRepeat = kv.Bool("m_bDoNotRepeatCycle");
            synchronize = kv.Bool("m_bSynchronizeParticles");
            cpScale = Math.Clamp(kv.Int("m_nCPScale", -1), -1, ParticleSystem.MaxControlPoints - 1);
            cpFieldMin = Math.Clamp(kv.Int("m_nCPFieldMin"), -1, 2);
            cpFieldMax = Math.Clamp(kv.Int("m_nCPFieldMax"), -1, 2);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(dest) ? PMath.InitialFieldMask(method, dest) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(dest)) return;
            float start = startValue, end = endValue;
            if (cpScale >= 0)
            {
                var p = s.ControlPoint(cpScale).Position;
                if (cpFieldMin >= 0) start *= cpFieldMin == 0 ? p.X : cpFieldMin == 1 ? p.Y : p.Z;
                if (cpFieldMax >= 0) end *= cpFieldMax == 0 ? p.X : cpFieldMax == 1 ? p.Y : p.Z;
            }
            float rate = 1f / MathF.Max(PMath.FloatEpsilon, cycleTime);
            float clamp = doNotRepeat ? cycleTime : float.MaxValue;
            if (doNotRepeat) rate *= 0.5f;

            var b = s.Particles;
            var o = b.Floats(dest);
            var init = PMath.ReadsInitial(method) ? b.InitialFloats(dest) : null;
            var created = !synchronize ? b.Floats(Field.CreationTime) : null;
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                float t = synchronize ? sysAge : sysAge - created[i];
                float phase = MathF.Min(t, clamp) * rate;
                phase -= MathF.Truncate(phase);
                float triangle = 2f * MathF.Min(phase, 1f - phase);
                float value = PMath.Lerp(start, end, triangle);
                o[i] = PMath.Apply(method, value, init != null ? init[i] : 0f, o[i], s.FrameTime);
            }
        }
    }

    sealed class RemapScalar : Operator
    {
        readonly Field fieldIn, fieldOut;
        readonly float inputMin, inputMax, outputMin, outputMax;
        readonly float startTime, endTime;
        readonly bool activeRange, oldCode;
        readonly SetMethodKind method;

        public RemapScalar(Kv kv) : base(kv)
        {
            fieldIn = kv.Field("m_nFieldInput", Field.Alpha);
            fieldOut = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(fieldOut)) { outputMin = PMath.Saturate(outputMin); outputMax = PMath.Saturate(outputMax); }
            oldCode = kv.Bool("m_bOldCode");
            startTime = kv.Float("m_flStartTime", -1f);
            endTime = kv.Float("m_flEndTime", -1f);
            activeRange = kv.Bool("m_bActiveRange");
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(fieldIn) && Fields.IsScalar(fieldOut) ? PMath.InitialFieldMask(method, fieldOut) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(fieldIn) || !Fields.IsScalar(fieldOut)) return;
            var b = s.Particles;
            var inp = b.Floats(fieldIn);
            var outVals = b.Floats(fieldOut);
            var initVals = PMath.ReadsInitial(method) ? b.InitialFloats(fieldOut) : null;
            bool hasWindow = startTime >= 0f && endTime >= startTime;
            var life = hasWindow ? b.Floats(Field.LifeDuration) : null;
            var created = hasWindow ? b.Floats(Field.CreationTime) : null;
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                float v = inp[i];
                if (hasWindow && life[i] > 0f)
                {
                    float ageFrac = (sysAge - created[i]) / life[i];
                    if (ageFrac < startTime || ageFrac > endTime) continue;
                }
                if (activeRange && (v < Math.Min(inputMin, inputMax) || v > Math.Max(inputMin, inputMax))) continue;
                float remapped;
                if (oldCode)
                {
                    remapped = inputMin == inputMax && float.IsNaN(v) ? outputMax : PMath.RemapValClamped(v, inputMin, inputMax, outputMin, outputMax);
                }
                else
                {
                    float clamped = MathF.Max(inputMin, MathF.Min(inputMax, v));
                    if (inputMin != inputMax)
                        remapped = outputMin + (outputMax - outputMin) * (clamped - inputMin) / (inputMax - inputMin);
                    else if (float.IsNaN(clamped))
                        remapped = outputMin;
                    else
                        remapped = outputMax;
                }
                if (Fields.IsAlpha(fieldOut)) remapped = PMath.Saturate(remapped);
                float next = PMath.Apply(method, remapped, initVals != null ? initVals[i] : 0f, outVals[i], s.FrameTime);
                outVals[i] = oldCode ? PMath.Lerp(outVals[i], next, strength) : BlendByStrength(outVals[i], next, strength);
            }
        }
    }

    sealed class RemapScalarOnceTimed : Operator
    {
        readonly Field fieldIn, fieldOut;
        readonly float remapTime, inputMin, inputMax, outputMin, outputMax;
        readonly bool proportional;
        sealed class State : IReusableState { public bool Done; public void Reset() => Done = false; }

        public RemapScalarOnceTimed(Kv kv) : base(kv)
        {
            remapTime = kv.Float("m_flRemapTime", 1f);
            proportional = kv.Bool("m_bProportional");
            if (!proportional) AllocateStateSlot();
            fieldIn = kv.Field("m_nFieldInput", Field.Alpha);
            fieldOut = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(fieldOut)) { outputMin = PMath.Saturate(outputMin); outputMax = PMath.Saturate(outputMax); }
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(fieldIn) || !Fields.IsScalar(fieldOut)) return;
            var b = s.Particles;
            var inp = b.Floats(fieldIn);
            var outVals = b.Floats(fieldOut);
            if (!proportional)
            {
                var st = s.State<State>(this);
                if (st.Done || s.Age <= remapTime) return;
                st.Done = true;
                for (int i = 0; i < b.Count; i++)
                    outVals[i] = PMath.Lerp(outVals[i], PMath.RemapValClamped(inp[i], inputMin, inputMax, outputMin, outputMax), strength);
                return;
            }
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age, dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                float lifetime = life[i] + PMath.FloatEpsilon;
                float normAge = (sysAge - created[i]) / lifetime;
                if (normAge > remapTime && dt / lifetime + remapTime > normAge)
                    outVals[i] = PMath.Lerp(outVals[i], PMath.RemapValClamped(inp[i], inputMin, inputMax, outputMin, outputMax), strength);
            }
        }
    }

    sealed class RemapSpeed : Operator
    {
        readonly Field field;
        readonly float min, max, outMin, outMax;
        readonly SetMethodKind method;
        readonly bool ignoreDelta;

        public RemapSpeed(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            ignoreDelta = kv.Bool("m_bIgnoreDelta");
            min = Math.Max(0.001f, kv.Float("m_flInputMin", 0.001f));
            max = Math.Max(0.001f, kv.Float("m_flInputMax", 1f));
            outMin = kv.Float("m_flOutputMin");
            outMax = kv.Float("m_flOutputMax", 1f);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            if (Fields.IsAlpha(field)) { outMin = PMath.Saturate(outMin); outMax = PMath.Saturate(outMax); }
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(field) ? PMath.InitialFieldMask(method, field) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field) || !ignoreDelta && s.FrameTime <= 0f) return;
            var b = s.Particles;
            var values = b.Floats(field);
            var initial = PMath.ReadsInitial(method) ? b.InitialFloats(field) : null;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                float value = PMath.RemapValClamped(Vector3.Distance(pos[i], prev[i]) / (ignoreDelta ? 1f : s.FrameTime), min, max, outMin, outMax);
                values[i] = PMath.Lerp(values[i], PMath.Apply(method, value, initial != null ? initial[i] : 0f, values[i], s.FrameTime), strength);
            }
        }
    }

    /// <summary>VRF RotateVector: rotates a vector field each frame around a per-particle random axis at a per-particle rate.</summary>
    sealed class RotateVector : Operator
    {
        readonly Field outputField;
        readonly Vector3 rotAxisMin, rotAxisMax;
        readonly float rotRateMin, rotRateMax;
        readonly FloatInput scale;
        readonly bool normalize;

        public RotateVector(Kv kv) : base(kv)
        {
            outputField = kv.Field("m_nFieldOutput", Field.Normal);
            rotAxisMin = PMath.SafeNormalize(kv.Vec("m_vecRotAxisMin", Vector3.UnitZ), Vector3.UnitZ, 0f);
            rotAxisMax = PMath.SafeNormalize(kv.Vec("m_vecRotAxisMax", Vector3.UnitZ), Vector3.UnitZ, 0f);
            rotRateMin = kv.Float("m_flRotRateMin", 180f);
            rotRateMax = kv.Float("m_flRotRateMax", 180f);
            scale = kv.FloatInput("m_flScale", 1f);
            normalize = kv.Bool("m_bNormalize", true);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;
            bool scalePerParticle = scale.IsPerParticle;
            float[] scales = null;
            float constScale = 0f;
            if (scalePerParticle)
            {
                scales = PMath.FloatScratch(count);
                for (int i = 0; i < count; i++) scales[i] = scale.Eval(s, i);
            }
            else constScale = scale.Eval(s);
            if (!Fields.IsVector(outputField)) return;
            var output = b.Vectors(outputField);
            var ids = b.Floats(Field.ParticleId);
            float dt = s.FrameTime;
            int seed = s.Random.Seed;
            for (int i = 0; i < count; i++)
            {
                // VRF: the rotation rate shares the axis draw rather than taking one of its own.
                float random = ParticleRandom.ForSample(seed + (int)ids[i]);
                var axis = PMath.SafeNormalize(Vector3.Lerp(rotAxisMin, rotAxisMax, random), Vector3.Zero, 0f);
                float rate = PMath.Deg(PMath.Lerp(rotRateMin, rotRateMax, random));
                var current = output[i];
                float sc = scalePerParticle ? scales[i] : constScale;
                var rotated = Vector3.TransformNormal(current, Matrix4x4.CreateFromAxisAngle(axis, rate * sc * dt));
                if (normalize) rotated = PMath.SafeNormalize(rotated, Vector3.Zero, 0f);
                output[i] = Vector3.Lerp(current, rotated, strength);
            }
        }
    }
}
