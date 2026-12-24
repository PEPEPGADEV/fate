using System;
using System.Numerics;

namespace Fbt.Vfx
{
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
            var life = b.Floats(Field.LifeDuration); var created = b.Floats(Field.CreationTime); float age = s.Age;
            if (!ropeDecay) { for (int i = 0; i < b.Count; i++) if (life[i] <= 0f || life[i] <= age - created[i]) b.Kill(i); return; }
            int last = b.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                int j = Math.Min(i + 1, last), k = Math.Min(i + 2, last);
                if (age - created[i] > life[i] && age - created[j] > life[j] && age - created[k] > life[k]) b.Kill(i);
            }
        }
    }

    sealed class RadiusDecay : Operator
    {
        readonly float min;
        public RadiusDecay(Kv kv) : base(kv) { min = kv.Float("m_flMinRadius", 1f); }

        public override void Operate(ParticleSystem s, float strength)
        {
            var values = s.Particles.Floats(Field.Radius);
            for (int i = 0; i < s.Particles.Count; i++)
                if (values[i] <= min) s.Particles.Kill(i);
        }
    }

    sealed class AlphaDecay : Operator
    {
        readonly float threshold;
        public AlphaDecay(Kv kv) : base(kv) { threshold = Math.Max(0f, kv.Float("m_flMinAlpha")) + PMath.FloatEpsilon; }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var alpha = b.TryFloats(Field.Alpha);
            var alt = b.TryFloats(Field.AlphaAlternate);
            float cAlpha = b.ConstantFloats[(int)Field.Alpha], cAlt = b.ConstantFloats[(int)Field.AlphaAlternate];
            for (int i = 0; i < b.Count; i++)
                if ((alpha != null ? alpha[i] : cAlpha) * (alt != null ? alt[i] : cAlt) <= threshold) b.Kill(i);
        }
    }

    sealed class DistanceCull : Operator
    {
        readonly int cp;
        readonly Vector3 pointOffset;
        readonly FloatInput distance;
        readonly bool cullInside;
        readonly Field attribute;

        public DistanceCull(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nControlPoint");
            pointOffset = kv.Vec("m_vecPointOffset");
            distance = kv.FloatInput("m_flDistance", 0f);
            cullInside = kv.Bool("m_bCullInside");
            attribute = kv.Field("m_nAttribute", Field.Position);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(attribute)) return;
            float r = distance.Eval(s), r2 = r * r;
            var center = s.ControlPointRef(cp).Position + pointOffset;
            var b = s.Particles;
            var vals = b.Vectors(attribute);
            for (int i = 0; i < b.Count; i++)
            {
                float d2 = Vector3.DistanceSquared(vals[i], center);
                if (cullInside ? d2 < r2 : d2 > r2) b.Kill(i);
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
                var forces = PMath.VecScratch(count);
                Array.Clear(forces, 0, count);
                foreach (var fg in s.Definition.ForceGenerators)
                {
                    s.BeginFunctionCall();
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

        void RunConstraints(ParticleSystem s)
        {
            var constraints = s.Definition.Constraints;
            int cCount = constraints.Count;
            if (cCount == 0 || s.Particles.Count == 0) return;
            Span<bool> settled = cCount <= 32 ? stackalloc bool[cCount] : new bool[cCount];
            settled.Clear();
            for (int pass = 0; pass < maxConstraintPasses; pass++)
            {
                bool changed = false;
                for (int i = 0; i < cCount; i++)
                {
                    var c = constraints[i];
                    if (settled[i] || c.IsFinal) continue;
                    settled[i] = true;
                    s.BeginFunctionCall();
                    float k = c.Strength(s);
                    if (k <= 0f) continue;
                    if (c.Apply(s, k)) { changed = true; for (int j = 0; j < cCount; j++) if (j != i) settled[j] = false; }
                }
                if (!changed) break;
            }
            foreach (var c in constraints) { if (!c.IsFinal) continue; s.BeginFunctionCall(); float k = c.Strength(s); if (k > 0f) c.Apply(s, k); }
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

        public override ulong RequiredInitialFields => end > start ? Mask(Field.Radius) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (end <= start) return;
            var b = s.Particles;
            var radius = b.Floats(Field.Radius); var initial = b.InitialFloats(Field.Radius);
            var life = b.Floats(Field.LifeDuration); var created = b.Floats(Field.CreationTime);
            float dt = s.FrameTime, age = s.Age;
            bool startPerParticle = startScale.IsPerParticle, endPerParticle = endScale.IsPerParticle;
            float constStart = startPerParticle ? 0f : startScale.Eval(s);
            float constEnd = endPerParticle ? 0f : endScale.Eval(s);
            float constMin = Math.Min(constStart, constEnd), constMax = Math.Max(constStart, constEnd);
            bool bothConst = !startPerParticle && !endPerParticle;
            float span = end - start;
            for (int i = 0; i < b.Count; i++)
            {
                float t = PMath.NormalizedAge(age - created[i], life[i]);
                float frameFraction = dt / life[i];
                bool shortWindow = life[i] * span <= dt;
                float windowEnd = shortWindow ? start + frameFraction : end;
                if (!(life[i] > 0f && t >= start && t <= frameFraction + windowEnd)) continue;
                float k = (t - start) / span;
                if (ease) k = k * k * (3f - 2f * k);
                else if (bias != 0.5f) k = PMath.Bias(k, bias);
                if (bothConst)
                    radius[i] = initial[i] * Math.Clamp(PMath.Lerp(constStart, constEnd, k), constMin, constMax);
                else
                {
                    float a = startPerParticle ? startScale.Eval(s, i) : constStart;
                    float c = endPerParticle ? endScale.Eval(s, i) : constEnd;
                    radius[i] = initial[i] * Math.Clamp(PMath.Lerp(a, c, k), Math.Min(a, c), Math.Max(a, c));
                }
            }
        }
    }

    sealed class FadeInSimple : Operator
    {
        readonly float time;
        readonly Field output;
        public FadeInSimple(Kv kv) : base(kv) { time = kv.Float("m_flFadeInTime", 0.25f); output = kv.Field("m_nFieldOutput", Field.Alpha); }
        public override ulong RequiredInitialFields => Fields.IsScalar(output) ? Mask(output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output); var initial = b.InitialFloats(output);
            var life = b.Floats(Field.LifeDuration); var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age, dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                float age = sysAge - created[i], len = time * life[i];
                if (Math.Max(0f, age - dt) < len) o[i] = PMath.Smoothstep(0f, len, age) * initial[i];
            }
        }
    }

    sealed class FadeOutSimple : Operator
    {
        readonly float time;
        readonly Field output;
        public FadeOutSimple(Kv kv) : base(kv) { time = kv.Float("m_flFadeOutTime", 0.25f); output = kv.Field("m_nFieldOutput", Field.Alpha); }
        public override ulong RequiredInitialFields => Fields.IsScalar(output) ? Mask(output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            float fadeStart = 1f - time;
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output); var initial = b.InitialFloats(output);
            var life = b.Floats(Field.LifeDuration); var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                float t = (sysAge - created[i]) / life[i];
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

        public override ulong RequiredInitialFields => end != start && Fields.IsVector(output) ? Mask(output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (end == start || !Fields.IsVector(output)) return;
            var b = s.Particles;
            var c = b.Vectors(output); var initial = b.InitialVectors(output);
            var life = b.Floats(Field.LifeDuration); var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                float t = Math.Clamp(((sysAge - created[i]) / life[i] - start) / (end - start), 0f, 1f);
                if (ease) t = (3f - 2f * t) * t * t;
                var color = life[i] > 0f ? Vector3.Lerp(initial[i], fade, t) : c[i];
                c[i] = BlendByStrength(initial[i], color, strength);
            }
        }
    }

    sealed class ColorInterpolateRandom : Operator
    {
        const int RedOffset = 3, GreenOffset = 7, BlueOffset = 9;
        readonly Vector3 fadeMin, fadeMax;
        readonly float start, end;
        readonly Field output;
        readonly bool ease;

        public ColorInterpolateRandom(Kv kv) : base(kv)
        {
            fadeMin = kv.Color("m_ColorFadeMin", Vector3.One);
            fadeMax = kv.Color("m_ColorFadeMax", Vector3.One);
            start = kv.Float("m_flFadeStartTime");
            end = kv.Float("m_flFadeEndTime", 1f);
            output = kv.Field("m_nFieldOutput", Field.Color);
            ease = kv.Bool("m_bEaseInOut", true);
        }

        public override ulong RequiredInitialFields => end != start && Fields.IsVector(output) ? Mask(output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (end == start || !Fields.IsVector(output)) return;
            var b = s.Particles;
            var c = b.Vectors(output); var initial = b.InitialVectors(output);
            var life = b.Floats(Field.LifeDuration); var created = b.Floats(Field.CreationTime);
            var ids = b.Floats(Field.ParticleId);
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int pid = (int)ids[i];
                Vector3 target = ease
                    ? new Vector3(
                        s.Random.ForParticleBetween(pid, RedOffset, fadeMin.X, fadeMax.X),
                        s.Random.ForParticleBetween(pid, GreenOffset, fadeMin.Y, fadeMax.Y),
                        s.Random.ForParticleBetween(pid, BlueOffset, fadeMin.Z, fadeMax.Z))
                    : Vector3.Lerp(fadeMin, fadeMax, s.Random.ForParticle(pid, RedOffset));
                float t = Math.Clamp(((sysAge - created[i]) / life[i] - start) / (end - start), 0f, 1f);
                if (ease) t = (3f - 2f * t) * t * t;
                c[i] = BlendByStrength(initial[i], Vector3.Lerp(initial[i], target, t), strength);
            }
        }
    }

    sealed class PositionLock : Operator
    {
        readonly TransformInput transform;
        readonly float startMin, startMax, startExp, endMin, endMax, endExp, fadeRange, jumpThresholdSq, prevPosScale;
        readonly FloatInput rangeBias;
        readonly bool lockRotation;
        readonly VectorInput componentScale;
        readonly Field output, outputPrev;
        sealed class State : IReusableState
        {
            public Vector3 PreviousPosition = new Vector3(float.MaxValue);
            public Matrix4x4 Previous = Matrix4x4.Identity;
            public float[] Windows;
            public void Reset() { PreviousPosition = new Vector3(float.MaxValue); Previous = Matrix4x4.Identity; }
        }

        public PositionLock(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(Math.Max(0, kv.Int("m_nControlPointNumber")), true));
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
            var created = b.Floats(Field.CreationTime);
            var pos = b.Vectors(output);
            bool movesPrevious = prevPosScale != 0f && Fields.IsVector(outputPrev);
            var prev = movesPrevious ? b.Vectors(outputPrev) : null;
            float sysAge = s.Age, dt = s.FrameTime;
            float[] windows = null;
            if (!alwaysLocked)
            {
                if (st.Windows == null || st.Windows.Length < b.Count)
                {
                    int cap = st.Windows == null ? 64 : st.Windows.Length * 2;
                    while (cap < b.Count) cap *= 2;
                    st.Windows = new float[cap];
                }
                windows = st.Windows;
                for (int i = 0; i < b.Count; i++)
                {
                    float r0 = s.Random.Next01(), r1 = s.Random.Next01();
                    float st0 = PMath.Lerp(startMin, startMax, startExp != 1f ? MathF.Pow(r0, startExp) : r0);
                    float et = PMath.Lerp(endMin, endMax, endExp != 1f ? MathF.Pow(r1, endExp) : r1);
                    float lifeFraction = PMath.ClampToUnit((sysAge - created[i]) / life[i]);
                    windows[i] = instantJump ? 1f : 1f - PMath.ClampToUnit((lifeFraction - st0) / (et - st0));
                }
            }
            bool rotatesWholeBlocks = fadeRange != 0f && lockRotation;
            for (int i = 0; i < b.Count; i++)
            {
                float window = 1f;
                if (!alwaysLocked) { window = windows[i]; if (IsUnlocked(windows, i, b.Count, rotatesWholeBlocks)) continue; }
                var current = pos[i];
                float creationFraction = Math.Min(sysAge - created[i], dt) / dt;
                var move = delta * (strength * creationFraction * window);
                float rotationWeight = alwaysLocked ? strength : window;
                if (fadeRange != 0f)
                {
                    var probe = alwaysLocked ? move : move * scale;
                    float fade = PMath.Bias(Math.Min(1f, Vector3.Distance(tp, current + probe) / fadeRange), bias);
                    move *= 1f - fade;
                    rotationWeight = 1f - fade * rotationWeight;
                }
                if (lockRotation)
                {
                    var weight = scale * (rotationWeight * creationFraction);
                    pos[i] = current + (Vector3.Transform(current, rotationLock) - current) * weight;
                    if (movesPrevious) prev[i] += (Vector3.Transform(prev[i], rotationLock) - prev[i]) * weight * prevPosScale;
                }
                else { var sm = move * scale; pos[i] = current + sm; if (movesPrevious) prev[i] += sm * prevPosScale; }
            }
        }

        static bool IsUnlocked(float[] windows, int index, int liveCount, bool wholeBlocks)
        {
            if (windows[index] > 0f) return false;
            if (!wholeBlocks) return true;
            int blockStart = index & ~3, blockEnd = Math.Min(blockStart + 4, liveCount);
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
            var created = b.Floats(Field.CreationTime);
            float age = s.Age, dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++) roll[i] += speed[i] * (Math.Min(age - created[i], dt) * strength);
        }
    }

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
            float rate = strength * PMath.Deg(rateDegrees);
            if (rate == 0f) return;
            float dt = s.FrameTime, age = s.Age;
            float step = MathF.Abs(rate * PMath.Tau) * dt;
            if (stopTime == 0f) step %= PMath.Tau;
            if (rate < 0f) step = -step;
            float minimumStep = PMath.Deg(minRateDegrees) * PMath.Tau * dt;
            var b = s.Particles;
            var angles = b.Floats(field);
            var life = b.Floats(Field.LifeDuration);
            var created = stopTime != 0f ? b.Floats(Field.CreationTime) : null;
            for (int i = 0; i < b.Count; i++)
            {
                float d;
                if (stopTime == 0f) d = rate >= 0f ? Math.Max(step, minimumStep) : Math.Min(step, minimumStep);
                else
                {
                    float stopAge = life[i] * stopTime;
                    d = stopAge == 0f ? 0f : Math.Max(1f - (age - created[i]) / stopAge, 0f) * step;
                    d = rate >= 0f ? Math.Max(d, minimumStep) : Math.Min(d, minimumStep);
                }
                angles[i] = (angles[i] + d) % PMath.Tau;
            }
        }
    }

    sealed class SetFloat : Operator
    {
        readonly Field output;
        readonly FloatInput value, lerp;
        readonly SetMethodKind method;

        public SetFloat(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Radius);
            value = kv.FloatInput("m_InputValue", 0f);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            lerp = kv.FloatInput("m_Lerp", 1f);
        }

        public override ulong RequiredInitialFields => Fields.IsScalar(output) ? PMath.InitialFieldMask(method, output) : 0UL;

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            bool readsInitial = PMath.ReadsInitial(method);
            var initial = readsInitial ? b.InitialFloats(output) : null;
            bool toRadians = Fields.IsAngle(output) && method != SetMethodKind.ScaleInitial && method != SetMethodKind.ScaleCurrent;
            bool lerpPerParticle = lerp.IsPerParticle, valuePerParticle = value.IsPerParticle;
            float constLerp = lerpPerParticle ? 0f : Math.Clamp(lerp.Eval(s), 0f, 1f);
            float constVal = valuePerParticle ? 0f : (toRadians ? PMath.Deg(value.Eval(s)) : value.Eval(s));
            float dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                float l = lerpPerParticle ? Math.Clamp(lerp.Eval(s, i), 0f, 1f) : constLerp;
                float v = valuePerParticle ? (toRadians ? PMath.Deg(value.Eval(s, i)) : value.Eval(s, i)) : constVal;
                if (method == SetMethodKind.RampCurrent) { o[i] = Fields.ClampSet(output, o[i] + l * (strength * dt) * v); continue; }
                float initVal = initial != null ? initial[i] : 0f;
                float target = PMath.Apply(method, v, initVal, o[i], dt);
                float result = Fields.ClampSet(output, PMath.Lerp(o[i], target, l));
                o[i] = strength >= 1f ? result : PMath.Lerp(readsInitial ? initVal : o[i], result, strength);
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
            float step = rate * (strength * s.FrameTime), age = s.Age;
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            for (int i = 0; i < b.Count; i++)
            {
                float t = (age - created[i]) / life[i];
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
            hasWindow = startMin != 0f || startMax != 0f || endMin != 1f || endMax != 1f || !proportional;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            var created = hasWindow ? b.Floats(Field.CreationTime) : null;
            var ids = b.Floats(Field.ParticleId);
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int id = (int)ids[i];
                if (hasWindow)
                {
                    float age = sysAge - created[i];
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

    sealed class RampScalarSpline : Operator
    {
        const int RateOffset = 0, StartTimeOffset = 11, EndTimeOffset = 12;
        readonly float rateMin, rateMax, startMin, startMax, endMin, endMax, bias;
        readonly Field output;
        readonly bool proportional, easeOut;

        public RampScalarSpline(Kv kv) : base(kv)
        {
            rateMin = kv.Float("m_RateMin");
            rateMax = kv.Float("m_RateMax");
            startMin = kv.Float("m_flStartTime_min");
            startMax = kv.Float("m_flStartTime_max");
            endMin = kv.Float("m_flEndTime_min", 1f);
            endMax = kv.Float("m_flEndTime_max", 1f);
            bias = kv.Float("m_flBias", 0.5f);
            output = kv.Field("m_nField", Field.Radius);
            proportional = kv.Bool("m_bProportionalOp", true);
            easeOut = kv.Bool("m_bEaseOut");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (bias <= 0f || !Fields.IsScalar(output)) return;
            float step = strength * s.FrameTime, sysAge = s.Age;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            var ids = b.Floats(Field.ParticleId);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                int id = (int)ids[i];
                float age = sysAge - created[i];
                float t = proportional ? age / life[i] : age;
                float st = s.Random.ForParticleBetween(id, StartTimeOffset, startMin, startMax);
                float et = s.Random.ForParticleBetween(id, EndTimeOffset, endMin, endMax);
                if (t < st || t >= et) continue;
                float rate = s.Random.ForParticleBetween(id, RateOffset, rateMin, rateMax);
                float frac = PMath.Saturate((t - st) / (et - st + PMath.FloatEpsilon));
                if (easeOut) frac = (frac > 0.5f ? 1f - frac : frac) * 2f;
                o[i] = Fields.ClampSet(output, o[i] + PMath.Bias(frac, bias) * step * rate);
            }
        }
    }

    sealed class RampScalarSplineSimple : Operator
    {
        readonly float rate, start, end;
        readonly Field output;
        readonly bool easeOut;

        public RampScalarSplineSimple(Kv kv) : base(kv)
        {
            rate = kv.Float("m_Rate");
            start = kv.Float("m_flStartTime");
            end = kv.Float("m_flEndTime", 1f);
            output = kv.Field("m_nField", Field.Radius);
            easeOut = kv.Bool("m_bEaseOut");
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(output)) return;
            float step = strength * s.FrameTime * rate, invWindow = 1f / (end - start + PMath.FloatEpsilon), sysAge = s.Age;
            var b = s.Particles;
            var o = b.Floats(output);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            for (int i = 0; i < b.Count; i++)
            {
                if (life[i] <= 0f) continue;
                float normAge = (sysAge - created[i]) / life[i];
                if (normAge < start || normAge >= end) continue;
                float frac = PMath.Saturate((normAge - start) * invWindow);
                if (easeOut) frac = (frac > 0.5f ? 1f - frac : frac) * 2f;
                o[i] = Fields.ClampSet(output, o[i] + PMath.Smoothstep(0f, 1f, frac) * step);
            }
        }
    }

    abstract class RandomFade : Operator
    {
        readonly float min, max, exponent;
        protected readonly bool Proportional;

        protected RandomFade(Kv kv, string prefix, bool randomFromZeroIsInstant) : base(kv)
        {
            min = kv.Float(prefix + "Min", 0.25f);
            max = kv.Float(prefix + "Max", 0.25f);
            exponent = PMath.TruncateToQuarterSteps(kv.Float(prefix + "Exp", 1f));
            Proportional = kv.Bool("m_bProportional", true);
            if (randomFromZeroIsInstant && min != max && min == 0f) min = max = PMath.FloatEpsilon;
        }

        public override ulong RequiredInitialFields => Mask(Field.Alpha);

        protected float FadeTime(ParticleSystem s, int id)
        {
            if (min == max) return min;
            float draw = s.Random.ForParticle(id);
            if (exponent != 1f) draw = MathF.Pow(draw, exponent);
            return draw * (max - min) + min;
        }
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
            float[] alpha = b.Floats(Field.Alpha), initial = b.InitialFloats(Field.Alpha), life = b.Floats(Field.LifeDuration);
            float[] created = b.Floats(Field.CreationTime), ids = b.Floats(Field.ParticleId);
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                float fade = FadeTime(s, (int)ids[i]), age = sysAge - created[i];
                float left = Proportional ? 1f - PMath.NormalizedAge(age, life[i]) : life[i] - age;
                if (!(left < fade)) continue;
                float elapsed = PMath.Saturate(1f - left / fade);
                alpha[i] = !ease ? (1f - elapsed) * initial[i] : Math.Max(0f, (1f - PMath.Smoothstep(0f, 1f, elapsed)) * initial[i]);
            }
        }
    }

    sealed class FadeInRandom : RandomFade
    {
        public FadeInRandom(Kv kv) : base(kv, "m_flFadeInTime", randomFromZeroIsInstant: false) { }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            float[] alpha = b.Floats(Field.Alpha), initial = b.InitialFloats(Field.Alpha), life = b.Floats(Field.LifeDuration);
            float[] created = b.Floats(Field.CreationTime), ids = b.Floats(Field.ParticleId);
            float sysAge = s.Age, dt = s.FrameTime;
            for (int i = 0; i < b.Count; i++)
            {
                float age = sysAge - created[i], fade = FadeTime(s, (int)ids[i]);
                if (!(Math.Max(0f, age - dt) < fade)) continue;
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
            ei = Math.Max(ei, si); eo = Math.Max(eo, so);
            if (si > so) (si, so) = (so, si);
            if (ei > eo) (ei, eo) = (eo, ei);
            (startIn, endIn, startOut, endOut) = (si, ei, so, eo);
            startAlpha = kv.Float("m_flStartAlpha", 1f);
            endAlpha = kv.Float("m_flEndAlpha");
            kv.Ignore("m_bForcePreserveParticleOrder", "the buffer always keeps particle order on kill");
        }

        public override ulong RequiredInitialFields => Mask(Field.Alpha);

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            var alpha = b.Floats(Field.Alpha);
            var initial = b.InitialFloats(Field.Alpha);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            float sysAge = s.Age;
            for (int i = 0; i < b.Count; i++)
            {
                float age = sysAge - created[i];
                if (life[i] < age) { b.Kill(i); continue; }
                float t = PMath.NormalizedAge(age, life[i]), a = alpha[i];
                if (t >= startOut && t < endOut) a = initial[i] * (PMath.Smoothstep(startOut, endOut, t) * (endAlpha - 1f) + 1f);
                else if (t >= startIn && t < endIn) a = initial[i] * (PMath.Smoothstep(startIn, endIn, t) * (1f - startAlpha) + startAlpha);
                alpha[i] = BlendByStrength(alpha[i], a, strength);
            }
        }
    }
}
