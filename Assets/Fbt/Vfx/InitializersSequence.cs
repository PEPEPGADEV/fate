using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>VRF PositionPlaceOnGround, tracing against <see cref="ParticleSystem.GroundHeight"/> (z = 0 fallback).</summary>
    sealed class PositionPlaceOnGround : Initializer
    {
        const float StartBackoff = 0.1f;
        readonly FloatInput offset, maxTraceLength;
        readonly VectorInput traceDir;
        readonly string missBehavior;
        readonly Field attribute, normalAttribute;
        readonly bool setPreviousOnly, setNormal;
        readonly float offsetByRadius;
        readonly int preserveOffsetCp;

        public PositionPlaceOnGround(Kv kv) : base(kv)
        {
            offset = kv.FloatInput("m_flOffset", 0f);
            maxTraceLength = kv.FloatInput("m_flMaxTraceLength", 128f);
            traceDir = kv.VectorInput("m_vecTraceDir", -Vector3.UnitZ);
            missBehavior = kv.Str("m_nTraceMissBehavior", "PARTICLE_TRACE_MISS_BEHAVIOR_TRACE_END");
            attribute = kv.Field("m_nAttribute", Field.Position);
            setPreviousOnly = kv.Bool("m_bSetPXYZOnly");
            setNormal = kv.Bool("m_bSetNormal");
            normalAttribute = kv.Field("m_nGroundNormalAttribute", Field.Normal);
            offsetByRadius = kv.Float("m_flOffsetByRadiusFactor");
            kv.Ignore("m_bOffsetonColOnly", "VRF applies it only with a game's ParticleTraceOffsetOnlyHit, not Dota's");
            preserveOffsetCp = kv.Int("m_nPreserveOffsetCP", -1);
            kv.Ignore("m_CollisionGroupName", "VRF does not parse the trace set; the ground is the only geometry here");
            kv.Ignore("m_bIncludeWater", "no water in the arena");
        }

        public override ulong WrittenFields => Mask(attribute) | Mask(Field.LifeDuration)
            | (attribute == Field.Position ? Mask(Field.PositionPrevious) : 0) | (setNormal ? Mask(normalAttribute) : 0);

        /// <summary>A ray against the ground heightfield (z = 0 fallback); lifts slightly-submerged slope points onto GroundHeight.</summary>
        internal static bool TraceGround(Func<float, float, float> lookup, Vector3 start, Vector3 end, out float fraction)
        {
            fraction = 1f;
            float gs = lookup != null ? lookup(start.X, start.Y) : 0f;
            float ge = lookup != null ? lookup(end.X, end.Y) : 0f;
            if (end.Z > ge) return false;
            if (start.Z <= gs)
            {
                float span = start.Z - end.Z;
                if (lookup == null || span <= 1e-6f || gs - start.Z > span) return false;
                fraction = (start.Z - gs) / span;
                return true;
            }
            float d0 = start.Z - gs;
            float d1 = ge - end.Z;
            fraction = d0 / MathF.Max(d0 + d1, 1e-6f);
            return true;
        }

        internal static Vector3 GroundNormal(Func<float, float, float> lookup, float x, float y)
        {
            const float eps = 8f;
            float hx = lookup(x + eps, y) - lookup(x - eps, y);
            float hy = lookup(x, y + eps) - lookup(x, y - eps);
            return Vector3.Normalize(new Vector3(-hx, -hy, 2f * eps));
        }

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            if (!Fields.IsVector(attribute)) return;
            var direction = Init.SafeNormalize(traceDir.Eval(s, first));
            var lookup = s.GroundHeight;
            var life = b.Floats(Field.LifeDuration);
            var radius = b.Floats(Field.Radius);
            var values = b.Vectors(attribute);
            var prev = attribute == Field.Position ? b.Vectors(Field.PositionPrevious) : null;
            var normals = setNormal && Fields.IsVector(normalAttribute) ? b.Vectors(normalAttribute) : null;
            float preservedHeight = preserveOffsetCp > -1 ? s.ControlPoint(preserveOffsetCp).Position.Z : 0f;
            for (int i = first; i < b.Count; i++)
            {
                var value = values[i];
                float pullBack = offset.Eval(s, i);
                float length = maxTraceLength.Eval(s, i);
                var start = value - direction * StartBackoff;
                var end = start + direction * length;
                bool hit = TraceGround(lookup, start, end, out float fraction);
                var hitNormal = hit ? Vector3.UnitZ : Vector3.Zero;
                if (!hit)
                {
                    if (missBehavior == "PARTICLE_TRACE_MISS_BEHAVIOR_NONE") continue;
                    if (missBehavior == "PARTICLE_TRACE_MISS_BEHAVIOR_KILL")
                    {
                        life[i] = -1f;
                        if (normals != null) normals[i] = hitNormal;
                        continue;
                    }
                }
                else if (normals != null && lookup != null)
                {
                    var hitPos = start + direction * (length * fraction);
                    hitNormal = GroundNormal(lookup, hitPos.X, hitPos.Y);
                }
                if (offsetByRadius != 0f) pullBack += offsetByRadius * radius[i];
                if (preserveOffsetCp > -1) pullBack += start.Z - preservedHeight;
                var delta = direction * (length * fraction - StartBackoff - pullBack);
                if (!setPreviousOnly) values[i] = value + delta;
                if (prev != null) prev[i] += delta;
                if (normals != null) normals[i] = hitNormal;
            }
        }
    }

    sealed class InitialVelocityNoise : Initializer
    {
        readonly VectorInput outputMin, outputMax, offsetLoc;
        readonly FloatInput noiseScale, noiseScaleLoc, offset;
        readonly Vector3 absVal, absValInv;
        readonly bool ignoreDt;
        readonly TransformInput transform;

        public InitialVelocityNoise(Kv kv) : base(kv)
        {
            outputMin = kv.VectorInput("m_vecOutputMin", Vector3.Zero);
            outputMax = kv.VectorInput("m_vecOutputMax", Vector3.One);
            noiseScale = kv.FloatInput("m_flNoiseScale", 1f);
            noiseScaleLoc = kv.FloatInput("m_flNoiseScaleLoc", 0.01f);
            offset = kv.FloatInput("m_flOffset", 0f);
            offsetLoc = kv.VectorInput("m_vecOffsetLoc", Vector3.Zero);
            absVal = kv.Vec("m_vecAbsVal");
            absValInv = kv.Vec("m_vecAbsValInv");
            ignoreDt = kv.Bool("m_bIgnoreDt");
            int localCp = kv.Int("m_nControlPointNumber");
            transform = kv.TransformInput("m_TransformInput", kv.Bool("m_bLocalSpace")
                ? ((uint)localCp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(localCp, true) : TransformInput.Identity)
                : TransformInput.Identity);
        }

        public override ulong WrittenFields => Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var created = b.Floats(Field.CreationTime);
            bool anyInverted = absValInv != Vector3.Zero;
            for (int i = first; i < b.Count; i++)
            {
                // The noise coordinate is spatial (creation position) plus a time term.
                var sample = (pos[i] + offsetLoc.Eval(s, i)) * noiseScaleLoc.Eval(s, i) + new Vector3((created[i] + offset.Eval(s, i)) * noiseScale.Eval(s, i));
                var noise = Noise.Value3DVector(sample);
                Vector3 min = outputMin.Eval(s, i), max = outputMax.Eval(s, i);
                var v = new Vector3(
                    Map(noise.X, absVal.X != 0f, absValInv.X != 0f, anyInverted, min.X, max.X),
                    Map(noise.Y, absVal.Y != 0f, absValInv.Y != 0f, anyInverted, min.Y, max.Y),
                    Map(noise.Z, absVal.Z != 0f, absValInv.Z != 0f, anyInverted, min.Z, max.Z));
                v = Vector3.TransformNormal(v, transform.AtTime(s, created[i]));
                prev[i] -= ignoreDt ? v : v * s.PreviousStep;
            }
        }

        /// <summary>VRF MapComponent, the per-particle path.</summary>
        static float Map(float noise, bool absolute, bool inverted, bool anyInverted, float min, float max)
        {
            float value = absolute ? MathF.Abs(noise) : noise;
            if (anyInverted) value = inverted ? 1f + value : -value;
            float absScale = absolute ? 1f : 0.5f, span = max - min;
            return value * span * absScale + min + span * (1f - absScale);
        }
    }

    /// <summary>Remaps how many particles this initializer has seen (not the slot) to a scalar.</summary>
    sealed class InitRemapParticleCountToScalar : Initializer
    {
        // Created by ChatGPT/Codex: per-burst count remaps restart with their emitter.
        public override void Restart(ParticleSystem s) => s.ResetState(this);
        readonly Field output;
        readonly long inputMin, inputMax;
        readonly float outputMin, outputMax, bias;
        readonly bool activeRange, scaleInitial, invert, wrap;
        readonly int scaleCp, scaleCpField;
        readonly string method;
        sealed class State { public int Count; }

        public InitRemapParticleCountToScalar(Kv kv) : base(kv)
        {
            output = kv.Field("m_nFieldOutput", Field.Radius);
            inputMin = kv.Int("m_nInputMin");
            inputMax = kv.Int("m_nInputMax", 10);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(output)) { outputMin = Math.Clamp(outputMin, 0f, 1f); outputMax = Math.Clamp(outputMax, 0f, 1f); }
            activeRange = kv.Bool("m_bActiveRange");
            scaleInitial = kv.Bool("m_bScaleInitialRange");
            invert = kv.Bool("m_bInvert");
            wrap = kv.Bool("m_bWrap");
            bias = kv.Float("m_flRemapBias", 0.5f);
            scaleCp = Math.Clamp(kv.Int("m_nScaleControlPoint", -1), -1, ParticleSystem.MaxControlPoints - 1);
            scaleCpField = Math.Clamp(kv.Int("m_nScaleControlPointField"), -1, 2);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        internal int ScaleControlPoint => scaleCp;

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var st = s.State<State>(this);
            long min = inputMin, max = inputMax;
            if (invert) { min = b.Count - inputMax - 1; max = b.Count - inputMin - 1; }
            if (scaleCp >= 0 && scaleCpField != -1)
            {
                var p = s.ControlPoint(scaleCp).Position;
                float scale = scaleCpField == 0 ? p.X : scaleCpField == 1 ? p.Y : p.Z;
                min = (long)(min * scale);
                max = (long)(max * scale);
            }
            bool scalar = Fields.IsScalar(output);
            var o = scalar ? b.Floats(output) : null;
            if (activeRange && st.Count > max) return;
            for (int i = first; i < b.Count; i++)
            {
                if (!activeRange || (st.Count >= min && st.Count <= max))
                {
                    float v = Functions.RemapClamped(st.Count, min, max, outputMin, outputMax);
                    if (bias != 0.5f) v = Functions.Bias(Math.Clamp(v, 0f, 1f), bias);
                    if (scalar)
                    {
                        float current = o[i];
                        v = scaleInitial ? current * v : Init.Set(method, v, current, current, s.FrameTime);
                        o[i] = Fields.IsInteger(output) ? (int)v : v;
                    }
                }
                st.Count++;
                if (wrap && st.Count > max) st.Count = 0;
            }
        }
    }

    /// <summary>
    /// VRF RemapTransformOrientationToRotations: a transform's orientation (+ m_vecRotation degrees) into
    /// pitch/yaw/roll, or its forward into the normal; evaluated once per call, as VRF.
    /// </summary>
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
            var (angles, forward) = Init.Orientation(transform.Next(s), rotationOffset, useQuat);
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

    /// <summary>VRF RadiusFromCPObject: radius = scale of the control point's object (1 without one) × strength.</summary>
    sealed class RadiusFromCPObject : Initializer
    {
        readonly int controlPoint;
        public RadiusFromCPObject(Kv kv) : base(kv) { controlPoint = kv.Int("m_nControlPoint"); }
        public override bool UsesControlPointModel => true;
        public override ulong WrittenFields => Mask(Field.Radius);

        public override void Initialize(ParticleSystem s, int first)
        {
            float radius = s.ControlPoint(controlPoint).ModelObjectScale * Strength(s);
            var radii = s.Particles.Floats(Field.Radius);
            for (int i = first; i < s.Particles.Count; i++)
            {
                radii[i] = radius;
                s.Random.Next01(); // VRF draws one unused number per particle
            }
        }
    }

    /// <summary>
    /// VRF InitialSequenceFromModel: remaps the sequence index the control point's object plays into a
    /// field, and its playback rate into another; nothing when the point has no object.
    /// </summary>
    sealed class InitialSequenceFromModel : Initializer
    {
        readonly int controlPoint;
        readonly Field output, outputAnim;
        readonly float inputMin, inputMax, outputMin, outputMax;
        readonly string method;

        public InitialSequenceFromModel(Kv kv) : base(kv)
        {
            controlPoint = kv.Int("m_nControlPointNumber");
            output = kv.Field("m_nFieldOutput", Field.Radius);
            outputAnim = kv.Field("m_nFieldOutputAnim", Field.NoneDisabled);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin");
            outputMax = kv.Float("m_flOutputMax", 1f);
            if (Fields.IsAlpha(output)) { outputMin = PMath.Saturate(outputMin); outputMax = PMath.Saturate(outputMax); }
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        public override bool UsesControlPointModel => true;
        public override ulong WrittenFields => Mask(output) | (outputAnim != Field.NoneDisabled ? Mask(outputAnim) : 0);

        public override void Initialize(ParticleSystem s, int first)
        {
            var o = s.ControlPoint(controlPoint).ModelObject;
            if (o == null) return;
            int sequence = o.SequenceIndex;
            float rate = sequence < 0 ? (outputAnim != Field.NoneDisabled ? 1f : 0f) : o.SequenceRate;
            float value = PMath.RemapValClamped(sequence, inputMin, inputMax, outputMin, outputMax);
            var b = s.Particles;
            if (Fields.IsScalar(output))
            {
                var f = b.Floats(output);
                for (int i = first; i < b.Count; i++)
                {
                    float v = Init.Set(method, value, f[i], f[i], s.FrameTime);
                    f[i] = Fields.IsInteger(output) ? (int)v : v;
                }
            }
            if (outputAnim != Field.NoneDisabled && Fields.IsScalar(outputAnim))
            {
                var f = b.Floats(outputAnim);
                for (int i = first; i < b.Count; i++) f[i] = rate;
            }
        }
    }

    /// <summary>
    /// VRF Orient2DRelToCP: an angle field = heading from the control point to the particle in the XY
    /// plane + pi + offset; particles straight above or below the point keep theirs.
    /// </summary>
    sealed class Orient2DRelToCP : Initializer
    {
        readonly int cp;
        readonly Field output;
        readonly float offset;

        public Orient2DRelToCP(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCP");
            output = kv.Field("m_nFieldOutput", Field.Roll);
            offset = Functions.Deg(kv.Float("m_flRotOffset"));
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(output)) return;
            var pos = s.Particles.Vectors(Field.Position);
            var o = s.Particles.Floats(output);
            var center = s.ControlPoint(cp).Position;
            for (int i = first; i < s.Particles.Count; i++)
                if (Angle(pos[i], center) is float a) o[i] = a + offset;
        }

        /// <summary>VRF ParticleMath.Heading of position - center, null when they share X and Y.</summary>
        internal static float? Angle(Vector3 position, Vector3 center)
        {
            var d = position - center;
            if (d.X == 0f && d.Y == 0f) return null;
            return MathF.Atan2(d.Y, d.X) + MathF.PI;
        }
    }

    /// <summary>
    /// VRF CreateFromParentParticles: binds each new particle to a parent particle (walking the parent
    /// list by m_flIncrement, or at random) and places it along that parent's step for this frame.
    /// m_flVelocityScale pulls the previous position toward the parent's, so 1 keeps the parent's motion.
    /// </summary>
    sealed class CreateFromParentParticles : Initializer
    {
        readonly float velocityScale, increment;
        readonly bool randomDistribution, subFrame, setRopeSegmentId, writeParentIndex, fractionalIncrement;
        readonly int randomSeed;

        sealed class Walk { public float Index; public int RandomCounter; }

        public CreateFromParentParticles(Kv kv, int behaviorVersion) : base(kv)
        {
            velocityScale = kv.Float("m_flVelocityScale");
            increment = kv.Float("m_flIncrement", 1f);
            randomDistribution = kv.Bool("m_bRandomDistribution");
            randomSeed = kv.Int("m_nRandomSeed");
            subFrame = kv.Bool("m_bSubFrame", true);
            setRopeSegmentId = kv.Bool("m_bSetRopeSegmentID");
            writeParentIndex = behaviorVersion >= 9;
            fractionalIncrement = increment != MathF.Floor(increment);
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.LifeDuration) | Mask(Field.PositionPrevious)
            | Mask(Field.ParentParticleIndex) | Mask(Field.ParentParticleId) | (setRopeSegmentId ? Mask(Field.RopeSegmentId) : 0);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var parent = s.Parent;
            if (parent == null || parent.Particles.Count == 0)
            {
                for (int i = first; i < b.Count; i++)
                {
                    pos[i] = prev[i] = Vector3.Zero;
                    if (parent != null) b.Floats(Field.LifeDuration)[i] = 0f;
                }
                return;
            }

            var walk = s.State<Walk>(this);
            var created = b.Floats(Field.CreationTime);
            var parentIndices = b.Floats(Field.ParentParticleIndex);
            var parentIds = b.Floats(Field.ParentParticleId);
            var ropeIds = b.Floats(Field.RopeSegmentId);
            var pb = parent.Particles;
            var parentPos = pb.Vectors(Field.Position);
            var parentPrev = pb.Vectors(Field.PositionPrevious);
            int last = pb.Count - 1;

            for (int i = first; i < b.Count; i++)
            {
                float at = NextParentIndex(walk, last, s);
                int index = Math.Clamp((int)MathF.Floor(at), 0, last);
                if (writeParentIndex)
                {
                    parentIndices[i] = index;
                    parentIds[i] = parent.ParticleId(index);
                    if (setRopeSegmentId) ropeIds[i] = parent.ParticleId(index);
                }

                var p = parentPos[index];
                var pp = parentPrev[index];
                if (fractionalIncrement)
                {
                    int next = Math.Clamp((int)MathF.Ceiling(at), 0, last);
                    float blend = at - MathF.Floor(at);
                    p = Vector3.Lerp(p, parentPos[next], blend);
                    pp = Vector3.Lerp(pp, parentPrev[next], blend);
                }

                // VRF GetBirthFraction: where in this step the particle was born.
                float birth = subFrame ? PMath.RemapValClamped(created[i], s.Age - s.FrameTime, s.Age, 0f, 1f) : 1f;
                var position = Vector3.Lerp(pp, p, birth);
                pos[i] = position;
                prev[i] = Vector3.Lerp(position, pp, velocityScale);
            }
        }

        /// <summary>The walk restarts at the first parent once it passes the last (no modulo).</summary>
        float NextParentIndex(Walk walk, int last, ParticleSystem s)
        {
            if (randomDistribution)
            {
                float sample = s.Random.NextOrSeeded(randomSeed, ref walk.RandomCounter);
                walk.Index = fractionalIncrement ? sample * last : (int)(sample * (last + 1));
            }
            else if (walk.Index > last) walk.Index = 0f;
            float index = walk.Index;
            walk.Index += increment;
            return index;
        }
    }

    // Created by ChatGPT/Codex: VRF CreateSpiralSphere (used by stock refresher.vpcf / refresher_b.vpcf).
    sealed class CreateSpiralSphere : Initializer
    {
        static readonly float GoldenAngle = (3f - MathF.Sqrt(5f)) * MathF.PI;
        readonly TransformInput transform;
        readonly FloatInput density, initialRadius, initialSpeedMin, initialSpeedMax;
        readonly int overrideCp;
        readonly bool useParticleCount;
        sealed class SpiralState { public int Index; public float Azimuth; public float Height = 1f; }

        public CreateSpiralSphere(Kv kv) : base(kv)
        {
            if (kv.Has("m_TransformInput"))
                transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            else
            {
                int cp = kv.Int("m_nControlPointNumber");
                transform = (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, true) : TransformInput.Identity;
            }
            density = kv.Has("m_flDensity")
                ? kv.FloatInput("m_flDensity", 0f)
                : kv.FloatInput("m_nDensity", 0f);
            overrideCp = kv.Int("m_nOverrideCP", -1);
            initialRadius = kv.FloatInput("m_flInitialRadius", 0f);
            initialSpeedMin = kv.FloatInput("m_flInitialSpeedMin", 0f);
            initialSpeedMax = kv.FloatInput("m_flInitialSpeedMax", 0f);
            useParticleCount = kv.Bool("m_bUseParticleCount");
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var st = s.State<SpiralState>(this);
            int runLen = b.Count - first;
            float densityScale = useParticleCount ? runLen : 1f;
            var ov = overrideCp != -1 ? s.ControlPoint(overrideCp).Position : Vector3.One;
            var created = b.Floats(Field.CreationTime);
            var pos = b.Vectors(Field.Position);
            var prev = s.IsUnwritten(Field.PositionPrevious) ? b.Vectors(Field.PositionPrevious) : null;

            for (int i = first; i < b.Count; i++)
            {
                float pointCount = density.Eval(s, i) * ov.Y * densityScale;
                float heightStep = 2f / MathF.Max(1f, pointCount);
                if (st.Index > pointCount || st.Index == 0)
                {
                    st.Index = 0;
                    st.Azimuth = 0f;
                    st.Height = 1f - heightStep * 0.5f;
                }

                var xform = transform.AtTime(s, created[i]);
                float ring = MathF.Sqrt(MathF.Max(0f, 1f - st.Height * st.Height));
                var local = new Vector3(MathF.Cos(st.Azimuth) * ring, MathF.Sin(st.Azimuth) * ring, st.Height) * (initialRadius.Eval(s, i) * ov.X);
                var position = Vector3.Transform(local, xform);
                float speed = s.Random.Between(initialSpeedMin.Eval(s, i) * ov.Z, initialSpeedMax.Eval(s, i) * ov.Z);
                var direction = Init.SafeNormalize(position - xform.Translation);

                pos[i] = position;
                if (prev != null) prev[i] = position - direction * (speed * s.PreviousStep);

                st.Height -= heightStep;
                st.Azimuth += GoldenAngle;
                st.Index++;
            }
        }
    }
}
