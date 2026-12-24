using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class RemapTransformOrientationToRotations : Initializer
    {
        readonly TransformInput transform;
        readonly Vector3 rotationOffset;
        readonly bool useQuat, writeNormal;

        public RemapTransformOrientationToRotations(Kv kv) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            rotationOffset = kv.Vec("m_vecRotation");
            useQuat = kv.Bool("m_bUseQuat");
            writeNormal = kv.Bool("m_bWriteNormal");
        }

        public override ulong WrittenFields => writeNormal ? Mask(Field.Normal) : Mask(Field.Roll) | Mask(Field.Yaw) | Mask(Field.Pitch);

        public override void Initialize(ParticleSystem s, int first)
        {
            var (angles, forward) = PMath.Orientation(transform.Next(s), rotationOffset, useQuat);
            var b = s.Particles;
            if (writeNormal)
            {
                var n = b.Vectors(Field.Normal);
                for (int i = first; i < b.Count; i++) n[i] = forward;
                return;
            }
            var pitch = b.Floats(Field.Pitch);
            var yaw = b.Floats(Field.Yaw);
            var roll = b.Floats(Field.Roll);
            for (int i = first; i < b.Count; i++) { pitch[i] = angles.X; yaw[i] = angles.Y; roll[i] = angles.Z; }
        }
    }

    sealed class RemapInitialTransformDirectionToRotation : Initializer
    {
        readonly TransformInput transform;
        readonly Field output;
        readonly float offsetRot;
        readonly int component;
        readonly bool useEulerComponent, addPi;

        public RemapInitialTransformDirectionToRotation(Kv kv, int behaviorVersion) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(kv.Int("m_nCP"), true));
            output = kv.Field("m_nFieldOutput", Field.Yaw);
            offsetRot = kv.Float("m_flOffsetRot");
            component = kv.Int("m_nComponent", 1);
            useEulerComponent = behaviorVersion >= 7;
            addPi = behaviorVersion < 4;
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            float offset = PMath.Deg(offsetRot);
            var rot = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(transform.Next(s)));
            float value;
            if (useEulerComponent)
            {
                var angles = PMath.ToEulerDegrees(rot);
                float comp = component == 0 ? angles.X : component == 1 ? angles.Y : angles.Z;
                value = offset - PMath.Deg(comp);
            }
            else
            {
                var forward = Vector3.Transform(Vector3.UnitX, rot);
                value = offset + MathF.Atan2(forward.Y, forward.X) + (addPi ? MathF.PI : 0f);
            }
            if (!Fields.IsScalar(output)) return;
            var o = s.Particles.Floats(output);
            float stored = Fields.IsInteger(output) ? (int)value : value;
            for (int i = first; i < s.Particles.Count; i++) o[i] = stored;
        }
    }

    sealed class RemapInitialDirectionToTransformToVector : Initializer
    {
        readonly Field field;
        readonly TransformInput transform;
        readonly float scale, offsetRot;
        readonly Vector3 offsetAxis;
        readonly bool normalize;

        public RemapInitialDirectionToTransformToVector(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Position);
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            scale = kv.Float("m_flScale", 1f);
            offsetRot = kv.Float("m_flOffsetRot");
            offsetAxis = kv.Vec("m_vecOffsetAxis", Vector3.Zero);
            normalize = kv.Bool("m_bNormalize");
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(field)) return;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var outVec = b.Vectors(field);
            var origin = transform.Next(s).Translation;
            Quaternion rot = offsetRot != 0f && offsetAxis.LengthSquared() > 1e-6f
                ? Quaternion.CreateFromAxisAngle(Vector3.Normalize(offsetAxis), PMath.Deg(offsetRot))
                : Quaternion.Identity;
            for (int i = first; i < b.Count; i++)
            {
                var dir = pos[i] - origin;
                if (normalize) dir = PMath.SafeNormalize(dir, Vector3.UnitZ, 1e-10f);
                if (offsetRot != 0f) dir = Vector3.Transform(dir, rot);
                outVec[i] = dir * scale;
            }
        }
    }

    sealed class RemapTransformToVector : Initializer
    {
        readonly Field field;
        readonly Vector3 min, max, outMin, outMax;
        readonly TransformInput input, local;
        readonly float start, end, bias;
        readonly SetMethodKind method;
        readonly bool offset, accelerate;

        public RemapTransformToVector(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Position);
            min = kv.Vec("m_vInputMin");
            max = kv.Vec("m_vInputMax");
            outMin = kv.Vec("m_vOutputMin");
            outMax = kv.Vec("m_vOutputMax");
            input = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            var localData = kv.SubOrNull("m_LocalSpaceTransform");
            if (localData.HasValue && localData.Value.Str("m_nType", "PT_TYPE_INVALID") != "PT_TYPE_INVALID")
                local = kv.TransformInput("m_LocalSpaceTransform", TransformInput.Cp0);
            start = kv.Float("m_flStartTime", -1f);
            end = kv.Float("m_flEndTime", -1f);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            offset = kv.Bool("m_bOffset");
            accelerate = kv.Bool("m_bAccelerate");
            bias = kv.Float("m_flRemapBias", 0.5f);
        }

        public override ulong WrittenFields => Mask(field) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(field) && !Fields.IsScalar(field)) return;
            var a = outMin;
            var z = outMax;
            if (local != null)
            {
                var rotation = Quaternion.CreateFromRotationMatrix(local.Next(s));
                a = Vector3.Transform(a, rotation);
                z = Vector3.Transform(z, rotation);
            }
            var value = PMath.RemapVec(input.Next(s).Translation, min, max, a, z);
            if (bias != 0.5f)
                value = new Vector3(PMath.Bias(PMath.Saturate(value.X), bias), PMath.Bias(PMath.Saturate(value.Y), bias), PMath.Bias(PMath.Saturate(value.Z), bias));
            var b = s.Particles;
            bool hasWindow = start != -1f && end != -1f;
            var times = hasWindow ? b.Floats(Field.CreationTime) : null;
            bool normalized = field == Field.Color || field == Field.GlowRgb || Fields.IsAlpha(field);
            var prev = !normalized && offset && field == Field.Position ? b.Vectors(Field.PositionPrevious) : null;
            bool scalar = Fields.IsScalar(field);
            var floats = scalar ? b.Floats(field) : null;
            var vectors = scalar ? null : b.Vectors(field);
            float dt = s.FrameTime;
            for (int i = first; i < b.Count; i++)
            {
                if (hasWindow && (times[i] < start || times[i] >= end)) continue;
                var current = scalar ? new Vector3(floats[i], 0f, 0f) : vectors[i];
                var result = PMath.Apply(method, value, current, current, dt);
                if (normalized) result = Vector3.Clamp(result, Vector3.Zero, Vector3.One);
                else if (accelerate && !offset) result *= dt;
                else if (offset)
                {
                    var delta = result;
                    result = current + delta;
                    if (prev != null) prev[i] += delta;
                    if (accelerate) result *= 1f + dt;
                }
                if (scalar) floats[i] = result.X;
                else vectors[i] = result;
            }
        }
    }

    sealed class RemapScalarToVector : Initializer
    {
        readonly Field fieldIn, fieldOut;
        readonly float inputMin, inputMax;
        readonly Vector3 outputMin, outputMax;
        readonly bool localCoords;
        readonly SetMethodKind method;

        public RemapScalarToVector(Kv kv) : base(kv)
        {
            fieldIn = kv.Field("m_nFieldInput", Field.Radius);
            fieldOut = kv.Field("m_nFieldOutput", Field.Color);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Vec("m_vecOutputMin");
            outputMax = kv.Vec("m_vecOutputMax", Vector3.One);
            localCoords = kv.Bool("m_bLocalCoords");
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong WrittenFields => Mask(fieldOut);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(fieldIn) || !Fields.IsVector(fieldOut)) return;
            var b = s.Particles;
            var inp = b.Floats(fieldIn);
            var outVec = b.Vectors(fieldOut);
            var rot = localCoords ? s.ControlPointRef(0).Rotation : Matrix4x4.Identity;
            float dt = s.FrameTime;
            for (int i = first; i < b.Count; i++)
            {
                float t = inputMax == inputMin ? (inp[i] >= inputMax ? 1f : 0f)
                    : Math.Clamp((inp[i] - inputMin) / (inputMax - inputMin), 0f, 1f);
                var val = Vector3.Lerp(outputMin, outputMax, t);
                if (localCoords) val = Vector3.TransformNormal(val, rot);
                val = PMath.Apply(method, val, outVec[i], outVec[i], dt);
                if (fieldOut == Field.Color || fieldOut == Field.GlowRgb)
                    val = Vector3.Clamp(val, Vector3.Zero, Vector3.One);
                outVec[i] = val;
            }
        }
    }

    sealed class DistanceToCPInit : Initializer
    {
        readonly Field field;
        readonly FloatInput min, max, outMin, outMax, trace;
        readonly Vector3 scale;
        readonly int cp;
        readonly SetMethodKind method;
        readonly bool active, los;
        readonly float bias, losScale;

        public DistanceToCPInit(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            min = kv.FloatInput("m_flInputMin", 0f);
            max = kv.FloatInput("m_flInputMax", 128f);
            outMin = kv.FloatInput("m_flOutputMin", 0f);
            outMax = kv.FloatInput("m_flOutputMax", 1f);
            cp = kv.Int("m_nStartCP");
            bool scaleInitial = kv.Bool("m_bScaleInitialRange");
            bool scaleCurrent = kv.Bool("m_bScaleCurrent");
            method = kv.Has("m_nSetMethod")
                ? PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"))
                : scaleCurrent ? SetMethodKind.ScaleCurrent
                : scaleInitial ? SetMethodKind.ScaleInitial
                : SetMethodKind.Replace;
            active = kv.Bool("m_bActiveRange");
            scale = kv.Vec("m_vecDistanceScale", Vector3.One);
            bias = kv.Float("m_flRemapBias", 0.5f);
            los = kv.Bool("m_bLOS");
            trace = kv.FloatInput("m_flMaxTraceLength", -1f);
            losScale = kv.Float("m_flLOSScale");
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var b = s.Particles;
            var values = b.Floats(field);
            var pos = b.Vectors(Field.Position);
            var origin = s.ControlPointRef(cp).Position;
            bool minPer = min.IsPerParticle, maxPer = max.IsPerParticle;
            bool outMinPer = outMin.IsPerParticle, outMaxPer = outMax.IsPerParticle;
            bool tracePer = los && trace.IsPerParticle;
            bool isAlpha = Fields.IsAlpha(field);
            float constMin = minPer ? 0f : min.Eval(s);
            float constMax = maxPer ? 0f : max.Eval(s);
            float constOutMin = outMinPer ? 0f : (isAlpha ? PMath.Saturate(outMin.Eval(s)) : outMin.Eval(s));
            float constOutMax = outMaxPer ? 0f : (isAlpha ? PMath.Saturate(outMax.Eval(s)) : outMax.Eval(s));
            float constTrace = los && !tracePer ? trace.Eval(s) : 0f;
            float dt = s.FrameTime;
            for (int i = first; i < b.Count; i++)
            {
                float a = minPer ? min.Eval(s, i) : constMin;
                float z = maxPer ? max.Eval(s, i) : constMax;
                float distance = ((origin - pos[i]) * scale).Length();
                if (active && (distance < a || distance > z)) continue;
                if (los) distance = PMath.TraceLosDistance(s, origin, pos[i], distance, tracePer ? trace.Eval(s, i) : constTrace, losScale);
                float x = outMinPer ? (isAlpha ? PMath.Saturate(outMin.Eval(s, i)) : outMin.Eval(s, i)) : constOutMin;
                float y = outMaxPer ? (isAlpha ? PMath.Saturate(outMax.Eval(s, i)) : outMax.Eval(s, i)) : constOutMax;
                float value = PMath.RemapValClamped(distance, a, z, x, y);
                if (bias != 0.5f) value = PMath.Bias(PMath.Saturate(value), bias);
                values[i] = PMath.Apply(method, value, values[i], values[i], dt);
            }
        }
    }

    sealed class Orient2DRelToCP : Initializer
    {
        readonly int cp;
        readonly Field output;
        readonly float offset;

        public Orient2DRelToCP(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCP");
            output = kv.Field("m_nFieldOutput", Field.Roll);
            offset = PMath.Deg(kv.Float("m_flRotOffset"));
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(output)) return;
            var pos = s.Particles.Vectors(Field.Position);
            var o = s.Particles.Floats(output);
            var center = s.ControlPointRef(cp).Position;
            for (int i = first; i < s.Particles.Count; i++)
                if (Angle(pos[i], center) is float a) o[i] = a + offset;
        }

        internal static float? Angle(Vector3 position, Vector3 center)
        {
            var d = position - center;
            if (d.X == 0f && d.Y == 0f) return null;
            return MathF.Atan2(d.Y, d.X) + MathF.PI;
        }
    }

    sealed class NormalAlignToCP : Initializer
    {
        readonly TransformInput transform;
        readonly Vector3 axis;

        public NormalAlignToCP(Kv kv) : base(kv)
        {
            transform = kv.TransformInput("m_transformInput", TransformInput.Cp0);
            axis = kv.Str("m_nControlPointAxis", "PARTICLE_CP_AXIS_X") switch
            {
                "PARTICLE_CP_AXIS_Y" => Vector3.UnitY,
                "PARTICLE_CP_AXIS_Z" => Vector3.UnitZ,
                "PARTICLE_CP_AXIS_NEGATIVE_X" => -Vector3.UnitX,
                "PARTICLE_CP_AXIS_NEGATIVE_Y" => -Vector3.UnitY,
                "PARTICLE_CP_AXIS_NEGATIVE_Z" => -Vector3.UnitZ,
                _ => Vector3.UnitX,
            };
        }

        public override ulong WrittenFields => Mask(Field.Normal);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var normals = b.Vectors(Field.Normal);
            var times = b.Floats(Field.CreationTime);
            bool canCache = !transform.IsRange, hasLast = false;
            float lastTime = 0f;
            Vector3 lastNormal = default;
            for (int i = first; i < b.Count; i++)
            {
                if (canCache)
                {
                    float ct = times[i];
                    if (!hasLast || ct != lastTime) { lastTime = ct; lastNormal = Vector3.TransformNormal(axis, transform.AtTime(s, ct)); hasLast = true; }
                    normals[i] = lastNormal;
                }
                else normals[i] = Vector3.TransformNormal(axis, transform.AtTime(s, times[i]));
            }
        }
    }

    sealed class VelocityFromCP : Initializer
    {
        readonly VectorInput velocityInput;
        readonly TransformInput transformInput;
        readonly float velocityScale;
        readonly bool directionOnly;

        public VelocityFromCP(Kv kv) : base(kv)
        {
            velocityInput = kv.VectorInput("m_velocityInput", VectorInput.ControlPointValue(0));
            transformInput = kv.TransformInput("m_transformInput", TransformInput.Identity);
            velocityScale = kv.Float("m_flVelocityScale", 1f);
            directionOnly = kv.Bool("m_bDirectionOnly");
        }

        public override ulong WrittenFields => Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var velocity = velocityInput.Eval(s);
            velocity = Vector3.TransformNormal(velocity, transformInput.Next(s));
            if (directionOnly) velocity = PMath.SafeNormalize(velocity);
            var displacement = velocity * s.PreviousStep * velocityScale;
            var prev = s.Particles.Vectors(Field.PositionPrevious);
            for (int i = first; i < s.Particles.Count; i++) prev[i] -= displacement;
        }
    }

    sealed class InitialRepulsionVelocity : Initializer
    {
        readonly Vector3 outputMin, outputMax;
        readonly int controlPoint, childControlPoint, childGroupId;
        readonly bool perParticle, translate, proportional, perParticleTraceLength, inherit;
        readonly float traceLength;

        public InitialRepulsionVelocity(Kv kv) : base(kv)
        {
            outputMin = kv.Vec("m_vecOutputMin");
            outputMax = kv.Vec("m_vecOutputMax", Vector3.One);
            controlPoint = kv.Int("m_nControlPointNumber");
            perParticle = kv.Bool("m_bPerParticle");
            translate = kv.Bool("m_bTranslate");
            proportional = kv.Bool("m_bProportional");
            traceLength = kv.Float("m_flTraceLength", 64f);
            perParticleTraceLength = kv.Bool("m_bPerParticleTR");
            inherit = kv.Bool("m_bInherit");
            childControlPoint = kv.Int("m_nChildCP", -1);
            childGroupId = kv.Int("m_nChildGroupID");
            kv.Ignore("m_CollisionGroupName", "VRF does not parse the trace set; the ground heightfield is the only geometry here");
        }

        internal override bool WritesControlPointOrLifecycle => childControlPoint != -1;
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            if (first >= b.Count) return;
            Span<Vector3> dirs = stackalloc Vector3[6];
            dirs[0] = Vector3.UnitX; dirs[1] = -Vector3.UnitX;
            dirs[2] = Vector3.UnitY; dirs[3] = -Vector3.UnitY;
            dirs[4] = Vector3.UnitZ; dirs[5] = -Vector3.UnitZ;

            Vector3 runOffset = Vector3.Zero;
            if (!perParticle)
            {
                float creationTime = b.Floats(Field.CreationTime)[first];
                var origin = TransformInput.ControlPoint(controlPoint, false).PositionAtTime(s, creationTime);
                if (inherit)
                {
                    float mag = TransformInput.ControlPoint(controlPoint + 1, false).PositionAtTime(s, creationTime).X;
                    runOffset = Vector3.Lerp(outputMin, outputMax, mag) * origin;
                }
                else
                {
                    runOffset = Repulse(s.GroundHeight, dirs, origin, traceLength, out var direction, out float blocked);
                    if (childControlPoint != -1)
                    {
                        for (int c = 0; c < s.Children.Count; c++)
                        {
                            var child = s.Children[c];
                            if (child.Definition.GroupId != childGroupId) continue;
                            child.SetControlPointPosition(childControlPoint, direction * blocked);
                            child.SetControlPointPosition(childControlPoint + 1, new Vector3(blocked, 0f, 0f));
                        }
                    }
                }
            }

            var positions = b.Vectors(Field.Position);
            var prev = translate ? b.Vectors(Field.PositionPrevious) : null;
            bool readsRadius = proportional || (perParticle && perParticleTraceLength);
            var radii = readsRadius ? b.Floats(Field.Radius) : null;
            for (int i = first; i < b.Count; i++)
            {
                var offset = runOffset;
                if (perParticle)
                {
                    float len = perParticleTraceLength ? radii[i] : traceLength;
                    offset = Repulse(s.GroundHeight, dirs, positions[i], len, out _, out _);
                }
                if (proportional)
                {
                    offset *= radii[i];
                    runOffset = offset;
                }
                positions[i] += offset;
                if (prev != null) prev[i] += offset;
            }
        }

        Vector3 Repulse(Func<float, float, float> groundHeight, Span<Vector3> dirs, Vector3 start, float length, out Vector3 direction, out float blocked)
        {
            var push = Vector3.Zero;
            blocked = 0f;
            for (int i = 0; i < dirs.Length; i++)
            {
                var end = start + dirs[i] * length;
                float fraction = 1f;
                if (end != start && PMath.TraceGround(groundHeight, start, end, out float hitFraction))
                    fraction = hitFraction;
                float weight = 1f - fraction;
                dirs[i] = -dirs[i] * weight;
                push += dirs[i];
                blocked += weight;
            }
            if (push == Vector3.Zero) { push = Vector3.UnitZ; blocked = 0f; }
            direction = Vector3.Normalize(push);
            return Vector3.Lerp(outputMin, outputMax, blocked) * (direction * blocked);
        }
    }
}
