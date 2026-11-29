using System;
using System.Numerics;

namespace Fbt.Vfx
{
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
            var prev = movesPrevious ? b.Vectors(Field.PositionPrevious) : null;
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
        public override bool UsesControlPointModel => true;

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
            renderer.Fill(s, NoView, list, null);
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
