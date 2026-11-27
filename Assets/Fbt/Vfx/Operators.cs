using System;
using System.Numerics;

namespace Fbt.Vfx
{
    // Operators, ported from Source2Viewer (ValveResourceFormat/Particles/Operators, MIT) file by file.

    /// <summary>VRF ParticleMath / MathUtils helpers the operators share.</summary>
    static class PMath
    {
        public const float FloatEpsilon = 1.1920929e-7f;
        public static float Saturate(float x) => Math.Clamp(x, 0f, 1f);
        public static float ClampToUnit(float v) => v >= 0f ? Math.Min(v, 1f) : 0f;
        public static float NormalizedAge(float age, float life) => age / Math.Max(0.0001f, life);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float Smoothstep(float e0, float e1, float x)
        {
            if (e0 == e1) return x < e0 ? 0f : 1f;
            float t = Saturate((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        public static float Bias(float x, float bias)
        {
            if (bias <= 0f) return 0f;
            if (bias >= 1f) return 1f;
            return x / ((1f - x) * (1f / bias - 2f) + 1f);
        }

        public static float RemapValClamped(float x, float a, float b, float outA, float outB) =>
            a == b ? (x >= b ? outB : outA) : outA + (outB - outA) * Saturate((x - a) / (b - a));

        public static float TruncateToQuarterSteps(float e) => (int)(Math.Clamp(e, -255f, 255f) * 4f) * 0.25f;
        public static float PowQuarterSteps(float v, float e) => MathF.Pow(v, TruncateToQuarterSteps(e));

        /// <summary>VRF SinPi: sin(pi x) through its half-wave parabola.</summary>
        public static float SinPi(float x)
        {
            bool negative = x < 0f || (x == 0f && float.IsNegative(x));
            float phase = MathF.Abs(x) % 2f;
            bool secondHalf = phase >= 1f;
            float t = secondHalf ? phase - 1f : phase;
            float value = (4f - 4f * t) * t;
            return negative ^ secondHalf ? -value : value;
        }

        public static float SetMethod(string method, float value, float initial, float current, float dt) =>
            Init.Set(method, value, initial, current, dt);

        public static bool ReadsInitial(string method) =>
            method == "PARTICLE_SET_SCALE_INITIAL_VALUE" || method == "PARTICLE_SET_ADD_TO_INITIAL_VALUE";
    }

    sealed class Decay : Operator
    {
        readonly bool ropeDecay;

        public Decay(Kv kv) : base(kv)
        {
            ropeDecay = kv.Bool("m_bRopeDecay");
            kv.Ignore("m_bForcePreserveParticleOrder", "the buffer always keeps particle order on kill");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var life = b.Floats(Field.LifeDuration);
            if (!ropeDecay)
            {
                for (int i = 0; i < b.Count; i++)
                    if (life[i] <= 0f || life[i] <= s.ParticleAge(i)) b.Kill(i);
                return;
            }
            // A rope particle dies only once it and the next two are past their lifetime.
            int last = b.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                int j = Math.Min(i + 1, last), k = Math.Min(i + 2, last);
                if (s.ParticleAge(i) > life[i] && s.ParticleAge(j) > life[j] && s.ParticleAge(k) > life[k]) b.Kill(i);
            }
        }
    }

    sealed class EndCapTimedDecay : Operator
    {
        readonly FloatInput decayTime;
        public EndCapTimedDecay(Kv kv) : base(kv) { decayTime = kv.FloatInput("m_flDecayTime", 0f); }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!s.InEndCap || s.Age - s.EndCapStart <= decayTime.Eval(s)) return;
            for (int i = 0; i < s.Particles.Count; i++) s.Particles.Kill(i);
        }
    }

    /// <summary>VRF BasicMovement: Verlet step with drag, gravity and the system's force generators, then its constraints.</summary>
    sealed class BasicMovement : Operator
    {
        readonly VectorInput gravity;
        readonly FloatInput drag;
        readonly int maxConstraintPasses;

        public BasicMovement(Kv kv) : base(kv)
        {
            gravity = kv.VectorInput("m_Gravity", Vector3.Zero);
            drag = kv.FloatInput("m_fDrag", 0f);
            maxConstraintPasses = kv.Int("m_nMaxConstraintPasses", 3);
            kv.Ignore("m_bUseNewCode", "VRF does not read it; one integration path");
        }

        [ThreadStatic] static Vector3[] forcesScratch;

        public override void Operate(ParticleSystem s, float strength)
        {
            var g = gravity.Eval(s);
            float dt = s.FrameTime;
            float dragValue = Math.Clamp(drag.Eval(s), 0f, 1f - PMath.FloatEpsilon);
            float stepRatio = s.PreviousStep > 0f ? dt / s.PreviousStep : 1f;
            float dragFactor = stepRatio * MathF.Pow(1f - dragValue, dt * 30f);
            var b = s.Particles;
            int count = b.Count;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var forceScale = b.TryFloats(Field.ForceScale);
            float cForceScale = b.ConstantFloats[(int)Field.ForceScale];
            float dt2 = dt * dt;
            if (s.Definition.ForceGenerators.Count > 0)
            {
                if (forcesScratch == null || forcesScratch.Length < count) forcesScratch = new Vector3[Math.Max(count, 64)];
                else Array.Clear(forcesScratch, 0, count);
                var forces = forcesScratch;
                foreach (var fg in s.Definition.ForceGenerators)
                {
                    float k = fg.Strength(s);
                    if (k <= 0f) continue;
                    fg.MovementGravity = g;
                    fg.AddForces(s, forces, k);
                }
                for (int i = 0; i < count; i++)
                {
                    var p = pos[i];
                    float fs = forceScale != null ? forceScale[i] : cForceScale;
                    var step = (p - prev[i]) * dragFactor + fs * (dt2 * (g + forces[i]));
                    prev[i] = p;
                    pos[i] = p + step;
                }
            }
            else
            {
                var gdt2 = dt2 * g;
                for (int i = 0; i < count; i++)
                {
                    var p = pos[i];
                    float fs = forceScale != null ? forceScale[i] : cForceScale;
                    var step = (p - prev[i]) * dragFactor + fs * gdt2;
                    prev[i] = p;
                    pos[i] = p + step;
                }
            }
            RunConstraints(s);
        }

        /// <summary>VRF ParticleSystemSimulation.RunConstraints.</summary>
        void RunConstraints(ParticleSystem s)
        {
            var constraints = s.Definition.Constraints;
            if (constraints.Count == 0 || s.Particles.Count == 0) return;
            var settled = new bool[constraints.Count];
            for (int pass = 0; pass < maxConstraintPasses; pass++)
            {
                bool changed = false;
                for (int i = 0; i < constraints.Count; i++)
                {
                    var c = constraints[i];
                    if (settled[i] || c.IsFinal) continue;
                    settled[i] = true;
                    float k = c.Strength(s);
                    if (k <= 0f) continue;
                    if (c.Apply(s, k))
                    {
                        changed = true;
                        for (int j = 0; j < constraints.Count; j++) if (j != i) settled[j] = false;
                    }
                }
                if (!changed) break;
            }
            foreach (var c in constraints)
            {
                if (!c.IsFinal) continue;
                float k = c.Strength(s);
                if (k > 0f) c.Apply(s, k);
            }
        }
    }

    sealed class InterpolateRadius : Operator
    {
        readonly float start, end, bias;
        readonly FloatInput startScale, endScale;
        readonly bool ease;

        public InterpolateRadius(Kv kv) : base(kv)
        {
            start = kv.Float("m_flStartTime");
            end = kv.Float("m_flEndTime", 1f);
            startScale = kv.FloatInput("m_flStartScale", 1f);
            endScale = kv.FloatInput("m_flEndScale", 1f);
            ease = kv.Bool("m_bEaseInAndOut");
            float b = kv.Float("m_flBias", 0.5f);
            bias = b == 0f ? 0.5f : b;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (end <= start) return;
            var b = s.Particles;
            var radius = b.Floats(Field.Radius);
            var initial = b.InitialFloats(Field.Radius);
            var life = b.Floats(Field.LifeDuration);
            float dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                float t = PMath.NormalizedAge(s.ParticleAge(i), life[i]);
                float frameFraction = dt / life[i];
                // A window shorter than a frame carries a frame's worth of slack so it is entered.
                bool shortWindow = life[i] * (end - start) <= dt;
                float windowEnd = shortWindow ? start + frameFraction : end;
                if (!(life[i] > 0f && t >= start && t <= frameFraction + windowEnd)) continue;
                float k = (t - start) / (end - start);
                if (ease) k = k * k * (3f - 2f * k);
                else if (bias != 0.5f) k = PMath.Bias(k, bias);
                float a = startScale.Eval(s, i), c = endScale.Eval(s, i);
                radius[i] = initial[i] * Math.Clamp(PMath.Lerp(a, c, k), Math.Min(a, c), Math.Max(a, c));
            }
        }
    }

    sealed class FadeInSimple : Operator
    {
        readonly float time;
        readonly Field output;
        public FadeInSimple(Kv kv) : base(kv) { time = kv.Float("m_flFadeInTime", 0.25f); output = kv.Field("m_nFieldOutput", Field.Alpha); }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float age = s.ParticleAge(i), len = time * life[i];
                if (Math.Max(0f, age - s.FrameTime) < len) o[i] = PMath.Smoothstep(0f, len, age) * initial[i];
            }
        }
    }

    sealed class FadeOutSimple : Operator
    {
        readonly float time;
        readonly Field output;
        public FadeOutSimple(Kv kv) : base(kv) { time = kv.Float("m_flFadeOutTime", 0.25f); output = kv.Field("m_nFieldOutput", Field.Alpha); }

        public override void Operate(ParticleSystem s, float strength)
        {
            float fadeStart = 1f - time;
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float t = s.ParticleAge(i) / life[i];
                if (fadeStart < t) o[i] = Math.Min((1f - PMath.Smoothstep(fadeStart, 1f, t)) * initial[i], o[i]);
            }
        }
    }

    sealed class ColorInterpolate : Operator
    {
        readonly Vector3 fade;
        readonly float start, end;
        readonly Field output;
        readonly bool ease;

        public ColorInterpolate(Kv kv) : base(kv)
        {
            fade = kv.Color("m_ColorFade", Vector3.One);
            start = kv.Float("m_flFadeStartTime");
            end = kv.Float("m_flFadeEndTime", 1f);
            output = kv.Field("m_nFieldOutput", Field.Color);
            ease = kv.Bool("m_bEaseInOut", true);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (end == start || !Fields.IsVector(output)) return;
            var b = s.Particles;
            var c = b.Vectors(output);
            var initial = b.InitialVectors(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float t = Math.Clamp((s.ParticleAge(i) / life[i] - start) / (end - start), 0f, 1f);
                if (ease) t = (3f - 2f * t) * t * t;
                var color = c[i];
                if (life[i] > 0f) color = Vector3.Lerp(initial[i], fade, t);
                c[i] = BlendByStrength(initial[i], color, strength);
            }
        }
    }

    /// <summary>VRF PositionLock: particles follow the transform, optionally only inside a random life window.</summary>
    sealed class PositionLock : Operator
    {
        readonly TransformInput transform;
        readonly float startMin, startMax, startExp, endMin, endMax, endExp, fadeRange, jumpThresholdSq, prevPosScale;
        readonly FloatInput rangeBias;
        readonly bool lockRotation;
        readonly VectorInput componentScale;
        readonly Field output, outputPrev;
        sealed class State { public Vector3 PreviousPosition = new Vector3(float.MaxValue); public Matrix4x4 Previous = Matrix4x4.Identity; }

        public PositionLock(Kv kv) : base(kv)
        {
            // Created by ChatGPT/Codex: preserve the authored CP when the compiled transform is absent.
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(kv.Int("m_nControlPointNumber"), true));
            startMin = kv.Float("m_flStartTime_min", 1f);
            startMax = kv.Float("m_flStartTime_max", 1f);
            startExp = PMath.TruncateToQuarterSteps(kv.Float("m_flStartTime_exp", 1f));
            endMin = kv.Float("m_flEndTime_min", 1f);
            endMax = kv.Float("m_flEndTime_max", 1f);
            endExp = PMath.TruncateToQuarterSteps(kv.Float("m_flEndTime_exp", 1f));
            fadeRange = kv.Float("m_flRange");
            rangeBias = kv.FloatInput("m_flRangeBias", 0.2f);
            float jump = kv.Float("m_flJumpThreshold", 512f);
            jumpThresholdSq = jump * jump;
            prevPosScale = kv.Float("m_flPrevPosScale", 1f);
            lockRotation = kv.Bool("m_bLockRot");
            componentScale = kv.VectorInput("m_vecScale", Vector3.One);
            output = kv.Field("m_nFieldOutput", Field.Position);
            outputPrev = kv.Field("m_nFieldOutputPrev", Field.PositionPrevious);
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public override void Operate(ParticleSystem s, float strength)
        {
            var st = s.State<State>(this);
            var t = transform.Next(s);
            var tp = t.Translation;
            var scale = componentScale.Eval(s);
            if (st.PreviousPosition.X == float.MaxValue)
            {
                st.Previous = transform.AtTime(s, s.StepStartAge);
                st.PreviousPosition = st.Previous.Translation;
            }
            var delta = tp - st.PreviousPosition;
            var rotationLock = Matrix4x4.Identity;
            if (lockRotation && Matrix4x4.Invert(st.Previous, out var inv)) rotationLock = inv * t;
            st.PreviousPosition = tp;
            st.Previous = t;
            bool instantJump = jumpThresholdSq != 0f && delta.LengthSquared() > jumpThresholdSq;
            bool alwaysLocked = startMin >= 1f;
            float bias = rangeBias.Eval(s);
            if (!Fields.IsVector(output)) return;

            var b = s.Particles;
            var life = b.Floats(Field.LifeDuration);
            var pos = b.Vectors(output);
            bool movesPrevious = prevPosScale != 0f && Fields.IsVector(outputPrev);
            var prev = movesPrevious ? b.Vectors(outputPrev) : null;
            float[] windows = null;
            if (!alwaysLocked)
            {
                // VRF draws the window ends anew every frame (its thread generator), per particle.
                windows = new float[b.Count];
                for (int i = 0; i < b.Count; i++)
                {
                    float st0 = PMath.Lerp(startMin, startMax, MathF.Pow(s.Random.Next01(), startExp));
                    float et = PMath.Lerp(endMin, endMax, MathF.Pow(s.Random.Next01(), endExp));
                    float lifeFraction = PMath.ClampToUnit(s.ParticleAge(i) / life[i]);
                    windows[i] = instantJump ? 1f : 1f - PMath.ClampToUnit((lifeFraction - st0) / (et - st0));
                }
            }
            bool rotatesWholeBlocks = fadeRange != 0f && lockRotation;
            float dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                float window = 1f;
                if (!alwaysLocked)
                {
                    window = windows[i];
                    if (IsUnlocked(windows, i, rotatesWholeBlocks)) continue;
                }
                var current = pos[i];
                float creationFraction = Math.Min(s.ParticleAge(i), dt) / dt;
                var move = delta * (strength * creationFraction * window);
                float rotationWeight = alwaysLocked ? strength : window;
                if (fadeRange != 0f)
                {
                    var probe = alwaysLocked ? move : move * scale;
                    float distance = Vector3.Distance(tp, current + probe);
                    float fade = PMath.Bias(Math.Min(1f, distance / fadeRange), bias);
                    move *= 1f - fade;
                    rotationWeight = 1f - fade * rotationWeight;
                }
                if (lockRotation)
                {
                    var weight = scale * (rotationWeight * creationFraction);
                    pos[i] = current + (Vector3.Transform(current, rotationLock) - current) * weight;
                    if (movesPrevious) prev[i] = prev[i] + (Vector3.Transform(prev[i], rotationLock) - prev[i]) * weight * prevPosScale;
                }
                else
                {
                    var scaledMove = move * scale;
                    pos[i] = current + scaledMove;
                    if (movesPrevious) prev[i] += scaledMove * prevPosScale;
                }
            }
        }

        static bool IsUnlocked(float[] windows, int index, bool wholeBlocks)
        {
            if (windows[index] > 0f) return false;
            if (!wholeBlocks) return true;
            int blockStart = index & ~3, blockEnd = Math.Min(blockStart + 4, windows.Length);
            for (int i = blockStart; i < blockEnd; i++) if (windows[i] > 0f) return false;
            return true;
        }
    }

    sealed class SpinUpdate : Operator
    {
        public SpinUpdate(Kv kv) : base(kv) { }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var roll = b.Floats(Field.Roll);
            var speed = b.Floats(Field.RollSpeed);
            for (int i = 0; i < b.Count; i++) roll[i] += speed[i] * (Math.Min(s.ParticleAge(i), s.FrameTime) * strength);
        }
    }

    /// <summary>VRF CGeneralSpin (C_OP_Spin on roll, C_OP_SpinYaw on yaw).</summary>
    sealed class Spin : Operator
    {
        readonly int rateDegrees, minRateDegrees;
        readonly float stopTime;
        readonly Field field;

        public Spin(Kv kv, Field field) : base(kv)
        {
            this.field = field;
            rateDegrees = kv.Int("m_nSpinRateDegrees");
            minRateDegrees = kv.Int("m_nSpinRateMinDegrees");
            stopTime = kv.Float("m_fSpinRateStopTime");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float rate = strength * Functions.Deg(rateDegrees);
            if (rate == 0f) return;
            float dt = s.FrameTime;
            float step = MathF.Abs(rate * Functions.Tau) * dt;
            if (stopTime == 0f) step %= Functions.Tau;
            if (rate < 0f) step = -step;
            float minimumStep = Functions.Deg(minRateDegrees) * Functions.Tau * dt;
            var b = s.Particles;
            var angles = b.Floats(field);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float d;
                if (stopTime == 0f) d = rate >= 0f ? Math.Max(step, minimumStep) : Math.Min(step, minimumStep);
                else
                {
                    float stopAge = life[i] * stopTime;
                    // The step decays linearly from full at birth to 0 at the stop age.
                    d = stopAge == 0f ? 0f : Math.Max(1f - s.ParticleAge(i) / stopAge, 0f) * step;
                    d = rate >= 0f ? Math.Max(d, minimumStep) : Math.Min(d, minimumStep);
                }
                angles[i] = (angles[i] + d) % Functions.Tau;
            }
        }
    }

    sealed class SetFloat : Operator
    {
        readonly Field output;
        readonly FloatInput value, lerp;
        readonly string method;

        public SetFloat(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Radius);
            value = kv.FloatInput("m_InputValue", 0f);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            lerp = kv.FloatInput("m_Lerp", 1f);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            bool toRadians = Fields.IsAngle(output) && method != "PARTICLE_SET_SCALE_INITIAL_VALUE" && method != "PARTICLE_SET_SCALE_CURRENT_VALUE";
            bool readsInitial = PMath.ReadsInitial(method);
            for (int i = 0; i < b.Count; i++)
            {
                // VRF evaluates the lerp input before the value (random draw order).
                float l = Math.Clamp(lerp.Eval(s, i), 0f, 1f);
                float v = value.Eval(s, i);
                if (toRadians) v = Functions.Deg(v);
                if (method == "PARTICLE_SET_RAMP_CURRENT_VALUE")
                {
                    o[i] = Fields.ClampSet(output, o[i] + l * (strength * s.FrameTime) * v);
                    continue;
                }
                float target = PMath.SetMethod(method, v, initial[i], o[i], s.FrameTime);
                float result = Fields.ClampSet(output, PMath.Lerp(o[i], target, l));
                o[i] = strength >= 1f ? result : PMath.Lerp(readsInitial ? initial[i] : o[i], result, strength);
            }
        }
    }

    sealed class RampScalarLinearSimple : Operator
    {
        readonly float rate, start, end;
        readonly Field output;

        public RampScalarLinearSimple(Kv kv) : base(kv)
        {
            rate = kv.Float("m_Rate");
            start = kv.Float("m_flStartTime");
            end = kv.Float("m_flEndTime", 1f);
            output = kv.Field("m_nField", Field.Radius);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float step = rate * (strength * s.FrameTime);
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float t = s.ParticleAge(i) / life[i];
                if (life[i] > 0f && start <= t && t < end) o[i] = Fields.ClampSet(output, o[i] + step);
            }
        }
    }

    sealed class RampScalarLinear : Operator
    {
        const int RateOffset = 0, StartTimeOffset = 11, EndTimeOffset = 12;
        readonly float rateMin, rateMax, startMin, startMax, endMin, endMax;
        readonly bool proportional, hasWindow;
        readonly Field output;

        public RampScalarLinear(Kv kv) : base(kv)
        {
            rateMin = kv.Float("m_RateMin");
            rateMax = kv.Float("m_RateMax");
            startMin = kv.Float("m_flStartTime_min");
            startMax = kv.Float("m_flStartTime_max");
            endMin = kv.Float("m_flEndTime_min", 1f);
            endMax = kv.Float("m_flEndTime_max", 1f);
            proportional = kv.Bool("m_bProportionalOp", true);
            output = kv.Field("m_nField", Field.Radius);
            // A window spanning the whole normalized life is not tested, so particles past their life keep ramping.
            hasWindow = startMin != 0f || startMax != 0f || endMin != 1f || endMax != 1f || !proportional;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int id = s.ParticleId(i);
                if (hasWindow)
                {
                    float age = s.ParticleAge(i);
                    float t = proportional ? PMath.NormalizedAge(age, life[i]) : age;
                    float st = s.Random.ForParticleBetween(id, StartTimeOffset, startMin, startMax);
                    float et = s.Random.ForParticleBetween(id, EndTimeOffset, endMin, endMax);
                    if (t < st || t >= et) continue;
                }
                float r = s.Random.ForParticleBetween(id, RateOffset, rateMin, rateMax);
                o[i] = Fields.ClampSet(output, o[i] + r * s.FrameTime * strength);
            }
        }
    }

    /// <summary>VRF CGeneralRandomFade: per-particle fade time from a range with an exponent.</summary>
    abstract class RandomFade : Operator
    {
        readonly float min, max, exponent;
        protected readonly bool Proportional;

        protected RandomFade(Kv kv, string prefix, bool randomFromZeroIsInstant) : base(kv)
        {
            min = kv.Float(prefix + "Min", 0.25f);
            max = kv.Float(prefix + "Max", 0.25f);
            exponent = kv.Float(prefix + "Exp", 1f);
            Proportional = kv.Bool("m_bProportional", true);
            if (randomFromZeroIsInstant && min != max && min == 0f) min = max = PMath.FloatEpsilon;
        }

        protected float FadeTime(ParticleSystem s, int i) =>
            min == max ? min : PMath.PowQuarterSteps(s.Random.ForParticle(s.ParticleId(i)), exponent) * (max - min) + min;
    }

    sealed class FadeOutRandom : RandomFade
    {
        readonly bool ease;

        public FadeOutRandom(Kv kv) : base(kv, "m_flFadeOutTime", randomFromZeroIsInstant: true)
        {
            ease = kv.Bool("m_bEaseInAndOut", true);
            kv.Ignore("m_flFadeBias", "VRF: read but never applied (its curve is the identity at the only bias that selects it)");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var alpha = b.Floats(Field.Alpha);
            var initial = b.InitialFloats(Field.Alpha);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float fade = FadeTime(s, i);
                float age = s.ParticleAge(i);
                float left = Proportional ? 1f - PMath.NormalizedAge(age, life[i]) : life[i] - age;
                if (!(left < fade)) continue;
                float elapsed = PMath.Saturate(1f - left / fade);
                if (!ease) { alpha[i] = (1f - elapsed) * initial[i]; continue; }
                alpha[i] = Math.Max(0f, (1f - PMath.Smoothstep(0f, 1f, elapsed)) * initial[i]);
            }
        }
    }

    sealed class FadeInRandom : RandomFade
    {
        public FadeInRandom(Kv kv) : base(kv, "m_flFadeInTime", randomFromZeroIsInstant: false) { }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var alpha = b.Floats(Field.Alpha);
            var initial = b.InitialFloats(Field.Alpha);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float age = s.ParticleAge(i), fade = FadeTime(s, i);
                // The stop test is in seconds even when the fade is proportional.
                if (!(Math.Max(0f, age - s.FrameTime) < fade)) continue;
                float t = Proportional ? PMath.Saturate(PMath.NormalizedAge(age, life[i])) : age;
                alpha[i] = PMath.Smoothstep(0f, fade, t) * initial[i];
            }
        }
    }

    sealed class FadeAndKill : Operator
    {
        readonly float startIn, endIn, startOut, endOut, startAlpha, endAlpha;

        public FadeAndKill(Kv kv) : base(kv)
        {
            float si = kv.Float("m_flStartFadeInTime"), ei = kv.Float("m_flEndFadeInTime", 0.5f);
            float so = kv.Float("m_flStartFadeOutTime", 0.5f), eo = kv.Float("m_flEndFadeOutTime", 1f);
            ei = Math.Max(ei, si);
            eo = Math.Max(eo, so);
            if (si > so) (si, so) = (so, si);
            if (ei > eo) (ei, eo) = (eo, ei);
            (startIn, endIn, startOut, endOut) = (si, ei, so, eo);
            startAlpha = kv.Float("m_flStartAlpha", 1f);
            endAlpha = kv.Float("m_flEndAlpha");
            kv.Ignore("m_bForcePreserveParticleOrder", "the buffer always keeps particle order on kill");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var alpha = b.Floats(Field.Alpha);
            var initial = b.InitialFloats(Field.Alpha);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                float age = s.ParticleAge(i);
                if (life[i] < age) { b.Kill(i); continue; }
                float t = PMath.NormalizedAge(age, life[i]), a = alpha[i];
                if (t >= startOut && t < endOut) a = initial[i] * (PMath.Smoothstep(startOut, endOut, t) * (endAlpha - 1f) + 1f);
                else if (t >= startIn && t < endIn) a = initial[i] * (PMath.Smoothstep(startIn, endIn, t) * (1f - startAlpha) + startAlpha);
                alpha[i] = BlendByStrength(alpha[i], a, strength);
            }
        }
    }

    sealed class AlphaDecay : Operator
    {
        readonly float threshold;
        public AlphaDecay(Kv kv) : base(kv) { threshold = Math.Max(0f, kv.Float("m_flMinAlpha")) + PMath.FloatEpsilon; }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var alpha = b.Floats(Field.Alpha);
            var alt = b.Floats(Field.AlphaAlternate);
            for (int i = 0; i < b.Count; i++) if (alpha[i] * alt[i] <= threshold) b.Kill(i);
        }
    }

    /// <summary>Remaps each particle's slot in the buffer to a scalar (bounds are collection inputs).</summary>
    sealed class RemapParticleCountToScalar : Operator
    {
        readonly FloatInput inputMin, inputMax, outputMin, outputMax;
        readonly Field output;
        readonly string method;
        readonly bool activeRange;

        public RemapParticleCountToScalar(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.FloatInput("m_nInputMin", 0f);
            inputMax = kv.FloatInput("m_nInputMax", 1f);
            outputMin = kv.FloatInput("m_flOutputMin", 0f);
            outputMax = kv.FloatInput("m_flOutputMax", 1f);
            activeRange = kv.Bool("m_bActiveRange");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            int min = (int)inputMin.Eval(s), max = (int)inputMax.Eval(s);
            float outMin = outputMin.Eval(s), outMax = outputMax.Eval(s);
            if (Fields.IsAlpha(output)) { outMin = PMath.Saturate(outMin); outMax = PMath.Saturate(outMax); }
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            for (int i = 0; i < b.Count; i++)
            {
                if (activeRange && (i < min || i >= max)) continue;
                float v = PMath.SetMethod(method, PMath.RemapValClamped(i, min, max, outMin, outMax), initial[i], o[i], s.FrameTime);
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
            var prev = b.Vectors(Field.PositionPrevious);
            float step = s.FrameTime * strength;
            for (int i = 0; i < b.Count; i++)
            {
                // The field scrolls along X only; channels 2 and 3 walk cumulatively from the first.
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
            var steps = new Vector3[4];
            for (int offset = 0; offset < b.Count; offset += 4)
            {
                int length = Math.Min(4, b.Count - offset);
                bool anyMinimum = false, anyAtRest = false;
                for (int lane = 0; lane < length; lane++)
                {
                    int i = offset + lane;
                    steps[lane] = pos[i] - prev[i];
                    anyMinimum |= minSpeed.Eval(s, i) > 0f;
                    anyAtRest |= steps[lane].LengthSquared() <= 0f;
                }
                // VRF: a block holding a particle at rest and any minimum kicks the resting ones and
                // rewrites every lane's Z step to 0.1 - x - y.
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
                    float len = step.Length(), maxStep = maxSpeed.Eval(s, i) * dt, minStep = minSpeed.Eval(s, i) * dt, k = 1f;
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
        readonly string method;
        readonly bool normalize;

        public SetVec(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Color);
            value = kv.VectorInput("m_InputValue", Vector3.Zero);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            lerp = kv.FloatInput("m_Lerp", 1f);
            normalize = kv.Bool("m_bNormalizedOutput");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var o = b.Vectors(output);
            var initial = b.InitialVectors(output);
            bool unit = output == Field.Color || output == Field.GlowRgb;
            for (int i = 0; i < b.Count; i++)
            {
                var v = value.Eval(s, i);
                float l = PMath.Saturate(lerp.Eval(s, i) * strength);
                var target = Functions.ApplyVec(method, v, initial[i], o[i], s.FrameTime);
                if (unit) target = Vector3.Clamp(target, Vector3.Zero, Vector3.One);
                var r = Vector3.Lerp(o[i], target, l);
                if (normalize && r != Vector3.Zero) r = Init.SafeNormalize(r);
                o[i] = r;
            }
        }
    }

    /// <summary>Same delta for every particle: the phase runs off the system clock.</summary>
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

    /// <summary>VRF OscillateScalar: per-particle random rate, frequency and life window.</summary>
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
            float systemPhase = mult * s.Age + add, step = strength * s.FrameTime;
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int id = s.ParticleId(i);
                float st = s.Random.ForParticleBetween(id, StartTimeOffset, startMin, startMax);
                float et = s.Random.ForParticleBetween(id, EndTimeOffset, endMin, endMax);
                float age = s.ParticleAge(i), normalized = PMath.NormalizedAge(age, life[i]);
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

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            var life = b.Floats(Field.LifeDuration);
            // VRF evaluates the target in particle order but hands the k-th value to the k-th particle in the window.
            var targets = new float[b.Count];
            for (int i = 0; i < b.Count; i++) targets[i] = target.Eval(s, i);
            int inWindow = 0;
            for (int i = 0; i < b.Count; i++)
            {
                float t = s.ParticleAge(i) / (life[i] + PMath.FloatEpsilon);
                if (!(t >= start && t <= end)) continue;
                float goal = targets[inWindow++];
                float v = start == end ? (t - end < 0f ? initial[i] : goal) : PMath.Lerp(initial[i], goal, PMath.Saturate((t - start) / (end - start)));
                o[i] = PMath.Lerp(o[i], v, strength);
            }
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
            for (int i = 0; i < s.Particles.Count; i++)
            {
                // An inverted range is not corrected: the max applies last and wins.
                float c = Math.Min(Math.Max(o[i], min.Eval(s, i)), max.Eval(s, i));
                o[i] = strength >= 1f ? c : PMath.Lerp(o[i], c, strength);
            }
        }
    }

    /// <summary>
    /// C_OP_Orient2DRelToCP (VRF Operators/Orient2DRelToCP): each step turns an angle field
    /// m_flSpinStrength of the way toward the initializer's heading from the control point, ignoring
    /// the step length and the operator strength, without wrapping (as VRF).
    /// </summary>
    sealed class Orient2DRelToCPOperator : Operator
    {
        readonly int cp;
        readonly Field output;
        readonly float offset, spinStrength;

        public Orient2DRelToCPOperator(Kv kv) : base(kv)
        {
            offset = Functions.Deg(kv.Float("m_flRotOffset"));
            spinStrength = kv.Float("m_flSpinStrength", 1f);
            cp = kv.Int("m_nCP");
            output = kv.Field("m_nFieldOutput", Field.Roll);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var center = s.ControlPoint(cp).Position;
            var pos = s.Particles.Vectors(Field.Position);
            var o = s.Particles.Floats(output);
            for (int i = 0; i < s.Particles.Count; i++)
                if (Orient2DRelToCP.Angle(pos[i], center) is float a) o[i] = PMath.Lerp(o[i], a + offset, spinStrength);
        }
    }
    /// <summary>How a control point placed on a particle takes its orientation (VRF ParticleOrientationType).</summary>
    public enum ParticleOrientationType
    {
        PARTICLE_ORIENTATION_NONE = 0, PARTICLE_ORIENTATION_VELOCITY = 1, PARTICLE_ORIENTATION_NORMAL = 2, PARTICLE_ORIENTATION_ROTATION = 4,
    }

    /// <summary>
    /// VRF SetChildControlPoints: places a run of control points on each child of a group, one per particle
    /// of this system, optionally turned to match the particle; each child passes them on to its own children.
    /// </summary>
    sealed class SetChildControlPoints : Operator
    {
        readonly int childGroupId, firstControlPoint, numControlPoints;
        readonly FloatInput firstSourcePoint;
        readonly bool reverse, setOrientation;
        readonly ParticleOrientationType orientationType;

        public SetChildControlPoints(Kv kv) : base(kv)
        {
            childGroupId = kv.Int("m_nChildGroupID");
            int authoredFirst = kv.Int("m_nFirstControlPoint");
            firstControlPoint = Math.Clamp(authoredFirst, 0, ParticleSystem.MaxControlPoints - 1);
            numControlPoints = Math.Min(kv.Int("m_nNumControlPoints", 1), ParticleSystem.MaxControlPoints - Math.Max(authoredFirst, 0));
            firstSourcePoint = kv.FloatInput("m_nFirstSourcePoint", 0f);
            reverse = kv.Bool("m_bReverse");
            setOrientation = kv.Bool("m_bSetOrientation");
            orientationType = kv.Enum("m_nOrientation", ParticleOrientationType.PARTICLE_ORIENTATION_VELOCITY);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            int first = (int)firstSourcePoint.Eval(s);
            int count = Math.Min(b.Count - first, numControlPoints);
            var pos = b.Vectors(Field.Position);
            foreach (var child in s.ChildrenInGroup(childGroupId))
            {
                for (int i = 0; i < count; i++)
                {
                    int index = first + i;
                    if (reverse) index = Math.Max(b.Count - index - 1, 0);
                    // An index out of range ends the loop rather than reading past the particles.
                    if ((uint)index >= (uint)b.Count) break;
                    child.SetControlPointPosition(firstControlPoint + i, pos[index]);
                    if (setOrientation) Orient(child, firstControlPoint + i, b, index);
                }
            }
        }

        // VRF SetControlPointsToParticle.OrientToVelocity / OrientToDirection / OrientToRotations.
        void Orient(ParticleSystem target, int cp, ParticleBuffer b, int index)
        {
            switch (orientationType)
            {
                case ParticleOrientationType.PARTICLE_ORIENTATION_VELOCITY:
                    var move = b.Vectors(Field.Position)[index] - b.Vectors(Field.PositionPrevious)[index];
                    if (move != Vector3.Zero) target.SetControlPointDirection(cp, move);
                    break;
                case ParticleOrientationType.PARTICLE_ORIENTATION_NORMAL:
                    var normal = b.Vectors(Field.Normal)[index];
                    if (normal != Vector3.Zero) target.SetControlPointDirection(cp, normal);
                    break;
                case ParticleOrientationType.PARTICLE_ORIENTATION_ROTATION:
                    const float deg = 180f / MathF.PI;
                    var q = Init.EulerQuaternion(new Vector3(b.Floats(Field.Pitch)[index], b.Floats(Field.Yaw)[index], b.Floats(Field.Roll)[index]) * deg);
                    target.SetControlPointOrientation(cp, Vector3.Transform(Vector3.UnitX, q), Vector3.Transform(Vector3.UnitY, q), Vector3.Transform(Vector3.UnitZ, q));
                    break;
            }
        }
    }

    /// <summary>
    /// VRF RemapTransformVisibilityToScalar: transform visibility remapped into a scalar field, through the
    /// set method, toward which the field moves by the operator strength. Visibility always reads as full
    /// (VRF has no occlusion query), so the transform input and m_flRadius change nothing.
    /// </summary>
    sealed class RemapTransformVisibilityToScalar : Operator
    {
        const float FullyVisible = 1f;
        readonly string method;
        readonly Field output;
        readonly float inputMin, inputMax, outputMin, outputMax;

        public RemapTransformVisibilityToScalar(Kv kv) : base(kv)
        {
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            output = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(output)) { outputMin = PMath.Saturate(outputMin); outputMax = PMath.Saturate(outputMax); }
            kv.Ignore("m_TransformInput", "visibility always reads as full (VRF), so the transform is never sampled");
            kv.Ignore("m_flRadius", "visibility always reads as full (VRF), so the test radius is never used");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            float value = PMath.RemapValClamped(FullyVisible, inputMin, inputMax, outputMin, outputMax);
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var initial = b.InitialFloats(output);
            for (int i = 0; i < b.Count; i++)
            {
                float target = PMath.SetMethod(method, value, initial[i], o[i], s.FrameTime);
                o[i] += (target - o[i]) * strength;
            }
        }
    }

    /// <summary>
    /// VRF SetControlPointsToModelParticles: binds a run of control points to a run of particles. Each step
    /// the point takes its particle's position; the model drawn on the particle becomes the point's model
    /// (bound by whoever draws the models, as VRF's RenderModels does). With m_bAttachment the position and
    /// turn come from that model's named attachment, posed as the system's model renderer draws it. Unlike
    /// VRF (which places it while drawing) this happens in the step, as in Source: children step after
    /// their parent, so their first frame and pre-simulation already start on the attachment.
    /// </summary>
    public sealed class SetControlPointsToModelParticles : Operator
    {
        public readonly int FirstControlPoint, FirstSourcePoint;
        readonly int numControlPoints;
        public readonly bool FollowAttachment;
        /// <summary>The model attachment the points sit on, or null when none is named.</summary>
        public readonly string Attachment;

        public SetControlPointsToModelParticles(Kv kv) : base(kv)
        {
            FollowAttachment = kv.Bool("m_bAttachment");
            var attachment = FollowAttachment ? kv.Str("m_AttachmentName", "") : "";
            if (!FollowAttachment) kv.Ignore("m_AttachmentName", "read only with m_bAttachment (VRF)");
            Attachment = attachment.Length > 0 ? attachment : null;
            FirstControlPoint = Math.Clamp(kv.Int("m_nFirstControlPoint"), 0, ParticleSystem.MaxControlPoints - 1);
            numControlPoints = kv.Int("m_nNumControlPoints", 1);
            FirstSourcePoint = kv.Int("m_nFirstSourcePoint");
        }

        /// <summary>How many control points are bound while the system holds <paramref name="particleCount"/> particles.</summary>
        public int ActiveCount(int particleCount) => FirstSourcePoint < 0 ? 0
            : Math.Max(0, Math.Min(Math.Min(numControlPoints, particleCount - FirstSourcePoint), ParticleSystem.MaxControlPoints - FirstControlPoint));

        // The renderer's pose needs no camera: Fill reads the view only for visibility scales.
        static readonly RenderContext NoView = new RenderContext();
        [ThreadStatic] static System.Collections.Generic.List<ModelInstance> instances;

        public override void Operate(ParticleSystem s, float strength)
        {
            int count = ActiveCount(s.Particles.Count);
            if (!FollowAttachment)
            {
                var pos = s.Particles.Vectors(Field.Position);
                for (int k = 0; k < count; k++) s.SetControlPointPosition(FirstControlPoint + k, pos[FirstSourcePoint + k]);
                return;
            }
            if (Attachment == null || count == 0) return;
            RenderModels renderer = null;
            foreach (var r in s.Definition.Renderers) if (r is RenderModels m) { renderer = m; break; }
            if (renderer == null) return;
            var list = instances ??= new System.Collections.Generic.List<ModelInstance>();
            renderer.Fill(s, NoView, list);
            foreach (var instance in list)
            {
                int k = instance.ParticleIndex - FirstSourcePoint;
                if (k < 0 || k >= count) continue;
                if (!instance.Model.TryAttachment(Attachment, instance.Sequence, instance.Time, out var local)) continue;
                var world = local * instance.Transform;
                s.SetControlPointPosition(FirstControlPoint + k, world.Translation);
                s.SetControlPointOrientation(FirstControlPoint + k,
                    Axis(world.M11, world.M12, world.M13, Vector3.UnitX),
                    Axis(world.M21, world.M22, world.M23, Vector3.UnitY),
                    Axis(world.M31, world.M32, world.M33, Vector3.UnitZ));
            }
        }

        static Vector3 Axis(float x, float y, float z, Vector3 fallback)
        {
            var v = new Vector3(x, y, z);
            float lenSq = v.LengthSquared();
            return lenSq > 1e-12f ? v / MathF.Sqrt(lenSq) : fallback;
        }
    }
}
