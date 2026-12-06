using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>VRF PositionPlaceOnGround, tracing against <see cref="ParticleSystem.GroundHeight"/> (z = 0 fallback).</summary>
    sealed class PositionPlaceOnGround : Initializer
    {
        enum MissBehavior : byte { TraceEnd, None, Kill }
        const float StartBackoff = 0.1f;
        readonly FloatInput offset, maxTraceLength;
        readonly VectorInput traceDir;
        readonly MissBehavior missBehavior;
        readonly Field attribute, normalAttribute;
        readonly bool setPreviousOnly, setNormal;
        readonly float offsetByRadius;
        readonly int preserveOffsetCp;

        public PositionPlaceOnGround(Kv kv) : base(kv)
        {
            offset = kv.FloatInput("m_flOffset", 0f);
            maxTraceLength = kv.FloatInput("m_flMaxTraceLength", 128f);
            traceDir = kv.VectorInput("m_vecTraceDir", -Vector3.UnitZ);
            missBehavior = kv.Str("m_nTraceMissBehavior", "PARTICLE_TRACE_MISS_BEHAVIOR_TRACE_END") switch
            {
                "PARTICLE_TRACE_MISS_BEHAVIOR_NONE" => MissBehavior.None,
                "PARTICLE_TRACE_MISS_BEHAVIOR_KILL" => MissBehavior.Kill,
                _ => MissBehavior.TraceEnd,
            };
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

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            if (!Fields.IsVector(attribute)) return;
            var direction = PMath.SafeNormalize(traceDir.Eval(s, first));
            var lookup = s.GroundHeight;
            var life = missBehavior == MissBehavior.Kill ? b.Floats(Field.LifeDuration) : null;
            var radius = offsetByRadius != 0f ? b.Floats(Field.Radius) : null;
            var values = b.Vectors(attribute);
            var prev = attribute == Field.Position ? b.Vectors(Field.PositionPrevious) : null;
            var normals = setNormal && Fields.IsVector(normalAttribute) ? b.Vectors(normalAttribute) : null;
            float preservedHeight = preserveOffsetCp > -1 ? s.ControlPointRef(preserveOffsetCp).Position.Z : 0f;
            bool offPer = offset.IsPerParticle, lenPer = maxTraceLength.IsPerParticle;
            float constOff = offPer ? 0f : offset.Eval(s);
            float constLen = lenPer ? 0f : maxTraceLength.Eval(s);
            for (int i = first; i < b.Count; i++)
            {
                var value = values[i];
                float pullBack = offPer ? offset.Eval(s, i) : constOff;
                float length = lenPer ? maxTraceLength.Eval(s, i) : constLen;
                var start = value - direction * StartBackoff;
                var end = start + direction * length;
                bool hit = PMath.TraceGround(lookup, start, end, out float fraction, liftSubmerged: true);
                var hitNormal = hit ? Vector3.UnitZ : Vector3.Zero;
                if (!hit)
                {
                    if (missBehavior == MissBehavior.None) continue;
                    if (missBehavior == MissBehavior.Kill)
                    {
                        life[i] = -1f;
                        if (normals != null) normals[i] = hitNormal;
                        continue;
                    }
                }
                else if (normals != null && lookup != null)
                {
                    var hitPos = start + direction * (length * fraction);
                    hitNormal = PMath.GroundNormal(lookup, hitPos.X, hitPos.Y);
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
            bool offLocPer = offsetLoc.IsPerParticle, scaleLocPer = noiseScaleLoc.IsPerParticle;
            bool offPer = offset.IsPerParticle, scalePer = noiseScale.IsPerParticle;
            bool minPer = outputMin.IsPerParticle, maxPer = outputMax.IsPerParticle;
            var constOffLoc = offLocPer ? Vector3.Zero : offsetLoc.Eval(s);
            float constScaleLoc = scaleLocPer ? 0f : noiseScaleLoc.Eval(s);
            float constOff = offPer ? 0f : offset.Eval(s);
            float constScale = scalePer ? 0f : noiseScale.Eval(s);
            var constMin = minPer ? Vector3.Zero : outputMin.Eval(s);
            var constMax = maxPer ? Vector3.Zero : outputMax.Eval(s);
            bool canCacheTransform = !transform.IsRange, hasLastTransform = false;
            float lastTime = 0f;
            Matrix4x4 lastTransform = default;
            float prevStep = s.PreviousStep;
            for (int i = first; i < b.Count; i++)
            {
                var sample = (pos[i] + (offLocPer ? offsetLoc.Eval(s, i) : constOffLoc)) * (scaleLocPer ? noiseScaleLoc.Eval(s, i) : constScaleLoc)
                    + new Vector3((created[i] + (offPer ? offset.Eval(s, i) : constOff)) * (scalePer ? noiseScale.Eval(s, i) : constScale));
                var noise = Noise.Value3DVector(sample);
                Vector3 min = minPer ? outputMin.Eval(s, i) : constMin, max = maxPer ? outputMax.Eval(s, i) : constMax;
                var v = new Vector3(
                    Map(noise.X, absVal.X != 0f, absValInv.X != 0f, anyInverted, min.X, max.X),
                    Map(noise.Y, absVal.Y != 0f, absValInv.Y != 0f, anyInverted, min.Y, max.Y),
                    Map(noise.Z, absVal.Z != 0f, absValInv.Z != 0f, anyInverted, min.Z, max.Z));
                Matrix4x4 xform;
                if (canCacheTransform)
                {
                    float ct = created[i];
                    if (!hasLastTransform || ct != lastTime) { lastTime = ct; lastTransform = transform.AtTime(s, ct); hasLastTransform = true; }
                    xform = lastTransform;
                }
                else xform = transform.AtTime(s, created[i]);
                v = Vector3.TransformNormal(v, xform);
                prev[i] -= ignoreDt ? v : v * prevStep;
            }
        }

        static float Map(float noise, bool absolute, bool inverted, bool anyInverted, float min, float max)
        {
            float value = absolute ? MathF.Abs(noise) : noise;
            if (anyInverted) value = inverted ? 1f + value : -value;
            float absScale = absolute ? 1f : 0.5f, span = max - min;
            return value * span * absScale + min + span * (1f - absScale);
        }
    }

    sealed class CreationNoise : Initializer
    {
        readonly Field field;
        readonly bool absolute, inverted;
        readonly float offset, min, max, timeScale, spaceScale, worldScale;
        readonly Vector3 spaceOffset;

        public CreationNoise(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius);
            absolute = kv.Bool("m_bAbsVal");
            inverted = kv.Bool("m_bAbsValInv");
            offset = kv.Float("m_flOffset");
            min = kv.Float("m_flOutputMin");
            max = kv.Float("m_flOutputMax", 1f);
            timeScale = kv.Float("m_flNoiseScale", 0.1f);
            spaceScale = kv.Float("m_flNoiseScaleLoc", 0.001f);
            worldScale = kv.Float("m_flWorldTimeScale");
            spaceOffset = kv.Vec("m_vecOffsetLoc");
        }

        public override ulong WrittenFields => Mask(field);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var b = s.Particles;
            var values = b.Floats(field);
            var pos = b.Vectors(Field.Position);
            var times = b.Floats(Field.CreationTime);
            float a = Fields.IsAngle(field) ? PMath.Deg(min) : min;
            float z = Fields.IsAngle(field) ? PMath.Deg(max) : max;
            for (int i = first; i < b.Count; i++)
            {
                // shortcut: simulated collection time substitutes world time; upgrade with a shared VFX world clock.
                float time = (times[i] + offset) * timeScale + s.Age * 1000f * worldScale;
                float noise = Noise.Value3D((pos[i] + spaceOffset) * spaceScale + new Vector3(time));
                float scale = absolute ? 1f : 0.5f, value = absolute ? MathF.Abs(noise) : noise;
                if (inverted) value = 1f - value;
                value = a + (1f - scale) * (z - a) + scale * (z - a) * value;
                values[i] = Fields.IsAlpha(field) ? Math.Clamp(value, 0f, 1f) : value;
            }
        }
    }

    sealed class AgeNoise : Initializer
    {
        readonly bool absVal, absValInv;
        readonly float offset, ageMin, ageMax, noiseScale, noiseScaleLoc;
        readonly Vector3 offsetLoc;

        public AgeNoise(Kv kv) : base(kv)
        {
            absVal = kv.Bool("m_bAbsVal");
            absValInv = kv.Bool("m_bAbsValInv");
            offset = kv.Float("m_flOffset");
            ageMin = kv.Float("m_flAgeMin");
            ageMax = kv.Float("m_flAgeMax", 1f);
            noiseScale = kv.Float("m_flNoiseScale", 1f);
            noiseScaleLoc = kv.Float("m_flNoiseScaleLoc", 1f);
            offsetLoc = kv.Vec("m_vecOffsetLoc");
        }

        public override ulong WrittenFields => Mask(Field.CreationTime);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var created = b.Floats(Field.CreationTime);
            var life = b.Floats(Field.LifeDuration);
            float absScale = absVal ? 1f : 0.5f;
            float span = ageMax - ageMin;
            for (int i = first; i < b.Count; i++)
            {
                var sample = (pos[i] + offsetLoc) * noiseScaleLoc + new Vector3((created[i] + offset) * noiseScale);
                float noise = Noise.Value3D(sample);
                float norm = absVal ? MathF.Abs(noise) : noise;
                if (absValInv) norm = 1f - norm;
                float frac = PMath.ClampToUnit(ageMin + (1f - absScale) * span + absScale * span * norm);
                created[i] -= frac * life[i];
            }
        }
    }

    /// <summary>Remaps how many particles this initializer has seen (not the slot) to a scalar.</summary>
    sealed class InitRemapParticleCountToScalar : Initializer
    {
        readonly Field output;
        readonly long inputMin, inputMax;
        readonly float outputMin, outputMax, bias;
        readonly bool activeRange, scaleInitial, invert, wrap;
        readonly int scaleCp, scaleCpField;
        readonly SetMethodKind method;
        sealed class State : IReusableState { public int Count; public void Reset() => Count = 0; }

        internal override int ScaleControlPoint => scaleCp;
        public override void Restart(ParticleSystem s) => s.ResetState(this);

        public InitRemapParticleCountToScalar(Kv kv) : base(kv)
        {
            AllocateStateSlot();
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
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var st = s.State<State>(this);
            long min = inputMin, max = inputMax;
            if (invert) { min = b.Count - inputMax - 1; max = b.Count - inputMin - 1; }
            if (scaleCp >= 0 && scaleCpField != -1)
            {
                var p = s.ControlPointRef(scaleCp).Position;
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
                    float v = PMath.RemapValClamped(st.Count, min, max, outputMin, outputMax);
                    if (bias != 0.5f) v = PMath.Bias(Math.Clamp(v, 0f, 1f), bias);
                    if (scalar)
                    {
                        float current = o[i];
                        v = scaleInitial ? current * v : PMath.Apply(method, v, current, current, s.FrameTime);
                        o[i] = Fields.IsInteger(output) ? (int)v : v;
                    }
                }
                st.Count++;
                if (wrap && st.Count > max) st.Count = 0;
            }
        }
    }

    sealed class CreateFromParentParticles : Initializer
    {
        readonly float velocityScale, increment;
        readonly bool randomDistribution, subFrame, setRopeSegmentId, writeParentIndex, fractionalIncrement;
        readonly int randomSeed;
        sealed class Walk : IReusableState { public float Index; public int RandomCounter; public void Reset() { Index = 0f; RandomCounter = 0; } }

        public CreateFromParentParticles(Kv kv, int behaviorVersion) : base(kv)
        {
            AllocateStateSlot();
            velocityScale = kv.Float("m_flVelocityScale");
            increment = kv.Float("m_flIncrement", 1f);
            randomDistribution = kv.Bool("m_bRandomDistribution");
            randomSeed = kv.Int("m_nRandomSeed");
            subFrame = kv.Bool("m_bSubFrame", true);
            setRopeSegmentId = kv.Bool("m_bSetRopeSegmentID");
            writeParentIndex = behaviorVersion >= 9;
            fractionalIncrement = increment != MathF.Floor(increment);
        }

        internal override bool ReadsParentParticles => true;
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
                var life = parent != null ? b.Floats(Field.LifeDuration) : null;
                for (int i = first; i < b.Count; i++)
                {
                    pos[i] = prev[i] = Vector3.Zero;
                    if (life != null) life[i] = 0f;
                }
                return;
            }

            var walk = s.State<Walk>(this);
            var created = subFrame ? b.Floats(Field.CreationTime) : null;
            var parentIndices = writeParentIndex ? b.Floats(Field.ParentParticleIndex) : null;
            var parentIds = writeParentIndex ? b.Floats(Field.ParentParticleId) : null;
            var ropeIds = writeParentIndex && setRopeSegmentId ? b.Floats(Field.RopeSegmentId) : null;
            var pb = parent.Particles;
            var parentPos = pb.TryVectors(Field.Position);
            var parentPrev = pb.TryVectors(Field.PositionPrevious);
            var constPos = pb.ConstantVectors[(int)Field.Position];
            var constPrev = pb.ConstantVectors[(int)Field.PositionPrevious];
            int last = pb.Count - 1;

            for (int i = first; i < b.Count; i++)
            {
                float at = NextParentIndex(walk, last, s);
                int index = Math.Clamp((int)MathF.Floor(at), 0, last);
                if (writeParentIndex)
                {
                    int pid = parent.ParticleId(index);
                    parentIndices[i] = index;
                    parentIds[i] = pid;
                    if (ropeIds != null) ropeIds[i] = pid;
                }

                var p = parentPos != null ? parentPos[index] : constPos;
                var pp = parentPrev != null ? parentPrev[index] : constPrev;
                if (fractionalIncrement)
                {
                    int next = Math.Clamp((int)MathF.Ceiling(at), 0, last);
                    float blend = at - MathF.Floor(at);
                    p = Vector3.Lerp(p, parentPos != null ? parentPos[next] : constPos, blend);
                    pp = Vector3.Lerp(pp, parentPrev != null ? parentPrev[next] : constPrev, blend);
                }

                float birth = subFrame ? PMath.RemapValClamped(created[i], s.Age - s.FrameTime, s.Age, 0f, 1f) : 1f;
                var position = Vector3.Lerp(pp, p, birth);
                pos[i] = position;
                prev[i] = Vector3.Lerp(position, pp, velocityScale);
            }
        }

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

    sealed class InheritParentInitializer : Initializer
    {
        readonly Field field;
        readonly float scale;
        readonly int increment, seed;
        readonly bool random, writeParent;
        sealed class State : IReusableState { public int Index, Counter; public void Reset() => Index = Counter = 0; }

        public InheritParentInitializer(Kv kv, int version) : base(kv)
        {
            AllocateStateSlot();
            field = kv.Field("m_nFieldOutput", Field.Radius);
            scale = kv.Float("m_flScale", 1f);
            increment = kv.Int("m_nIncrement", 1);
            random = kv.Bool("m_bRandomDistribution");
            seed = kv.Int("m_nRandomSeed");
            writeParent = version >= 9;
        }

        internal override bool ReadsParentParticles => true;
        public override ulong WrittenFields => Mask(field) | Mask(Field.ParentParticleIndex) | Mask(Field.ParentParticleId);

        public override void Initialize(ParticleSystem s, int first)
        {
            var parent = s.Parent?.Particles;
            if (parent == null || parent.Count == 0) return;
            var b = s.Particles;
            var state = s.State<State>(this);
            var parentIds = writeParent ? parent.TryFloats(Field.ParticleId) : null;
            float constParentId = writeParent ? parent.ConstantFloats[(int)Field.ParticleId] : 0f;
            var dstIndices = writeParent ? b.Floats(Field.ParentParticleIndex) : null;
            var dstIds = writeParent ? b.Floats(Field.ParentParticleId) : null;
            for (int i = first; i < b.Count; i++)
            {
                if (random) state.Index = (int)(parent.Count * s.Random.NextOrSeeded(seed, ref state.Counter));
                else if (state.Index < 0 || state.Index >= parent.Count) state.Index = 0;
                int index = state.Index;
                Copy(parent, b, field, index, i, scale);
                if (writeParent)
                {
                    dstIndices[i] = index;
                    dstIds[i] = parentIds != null ? parentIds[index] : constParentId;
                }
                state.Index += increment;
            }
        }

        internal static void Copy(ParticleBuffer parent, ParticleBuffer child, Field field, int from, int to, float scale)
        {
            if (Fields.IsVector(field))
            {
                var pv = parent.TryVectors(field);
                var value = (pv != null ? pv[from] : parent.ConstantVectors[(int)field]) * scale;
                child.Vectors(field)[to] = field == Field.Color || field == Field.GlowRgb ? Vector3.Clamp(value, Vector3.Zero, Vector3.One) : value;
            }
            else if (Fields.IsScalar(field))
            {
                var pf = parent.TryFloats(field);
                float value = (pf != null ? pf[from] : parent.ConstantFloats[(int)field]) * (Fields.IsInteger(field) ? 1f : scale);
                child.Floats(field)[to] = Fields.IsAlpha(field) ? Math.Clamp(value, 0f, 1f) : value;
            }
            else if (field == Field.BoneIndices)
            {
                child.BoneIndices[to] = parent.HasBoneIndices ? parent.BoneIndices[from] : ulong.MaxValue;
            }
        }
    }

    sealed class InitFromParentKilled : Initializer
    {
        readonly Field attribute;
        readonly bool handlesKilledEvent;

        public InitFromParentKilled(Kv kv) : base(kv)
        {
            attribute = kv.Field("m_nAttributeToCopy", Field.Position);
            string eventType = kv.Str("m_nEventType", "PARTICLE_EVENT_TYPE_KILLED");
            // shortcut: only PARTICLE_EVENT_TYPE_KILLED parent events are emitted by ParticleSystem; upgrade if collision events are added.
            handlesKilledEvent = eventType == "PARTICLE_EVENT_TYPE_KILLED" || eventType == "PARTICLE_EVENT_TYPE_MASK_KILLED";
        }

        internal override bool ReadsParentParticles => handlesKilledEvent;

        public override ulong WrittenFields => Mask(attribute) | (attribute == Field.Position ? Mask(Field.PositionPrevious) : 0UL);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!handlesKilledEvent) return;
            var parent = s.Parent?.Particles;
            var kills = s.ParentKillEvents;
            if (parent == null || kills == null || kills.Count == 0) return;
            var b = s.Particles;
            int emitted = b.Count - first;
            if (emitted <= 0) return;
            for (int k = 0; k < emitted; k++)
            {
                int i = first + k;
                int src = kills[(k * kills.Count) / emitted];
                if (src < 0 || src >= parent.Count) continue;
                InheritParentInitializer.Copy(parent, b, attribute, src, i, 1f);
                if (attribute == Field.Position && s.IsUnwritten(Field.PositionPrevious))
                    b.Vectors(Field.PositionPrevious)[i] = b.Vectors(Field.Position)[i];
            }
        }
    }

    sealed class CreateSpiralSphere : Initializer
    {
        static readonly float GoldenAngle = (3f - MathF.Sqrt(5f)) * MathF.PI;
        readonly TransformInput transform;
        readonly FloatInput density, initialRadius, initialSpeedMin, initialSpeedMax;
        readonly int overrideCp;
        readonly bool useParticleCount;
        sealed class SpiralState : IReusableState
        {
            public int Index;
            public float Azimuth, Height = 1f;
            public void Reset() { Index = 0; Azimuth = 0f; Height = 1f; }
        }

        internal override int ScaleControlPoint => overrideCp;

        public CreateSpiralSphere(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            if (kv.Has("m_TransformInput"))
                transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            else
            {
                int cp = kv.Int("m_nControlPointNumber");
                transform = (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, true) : TransformInput.Identity;
            }
            density = kv.Has("m_flDensity") ? kv.FloatInput("m_flDensity", 0f) : kv.FloatInput("m_nDensity", 0f);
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
            var ov = overrideCp != -1 ? s.ControlPointRef(overrideCp).Position : Vector3.One;
            var created = b.Floats(Field.CreationTime);
            var pos = b.Vectors(Field.Position);
            var prev = s.IsUnwritten(Field.PositionPrevious) ? b.Vectors(Field.PositionPrevious) : null;
            bool densPer = density.IsPerParticle, radPer = initialRadius.IsPerParticle;
            bool sMinPer = initialSpeedMin.IsPerParticle, sMaxPer = initialSpeedMax.IsPerParticle;
            float constDens = densPer ? 0f : density.Eval(s) * ov.Y * densityScale;
            float constRad = radPer ? 0f : initialRadius.Eval(s) * ov.X;
            float constSMin = sMinPer ? 0f : initialSpeedMin.Eval(s) * ov.Z;
            float constSMax = sMaxPer ? 0f : initialSpeedMax.Eval(s) * ov.Z;
            bool canCacheTransform = !transform.IsRange, hasLastTransform = false;
            float lastTime = 0f;
            Matrix4x4 lastTransform = default;
            float prevStep = s.PreviousStep;

            for (int i = first; i < b.Count; i++)
            {
                float pointCount = densPer ? density.Eval(s, i) * ov.Y * densityScale : constDens;
                float heightStep = 2f / MathF.Max(1f, pointCount);
                if (st.Index > pointCount || st.Index == 0)
                {
                    st.Index = 0;
                    st.Azimuth = 0f;
                    st.Height = 1f - heightStep * 0.5f;
                }

                Matrix4x4 xform;
                if (canCacheTransform)
                {
                    float ct = created[i];
                    if (!hasLastTransform || ct != lastTime) { lastTime = ct; lastTransform = transform.AtTime(s, ct); hasLastTransform = true; }
                    xform = lastTransform;
                }
                else xform = transform.AtTime(s, created[i]);
                float ring = MathF.Sqrt(MathF.Max(0f, 1f - st.Height * st.Height));
                var local = new Vector3(MathF.Cos(st.Azimuth) * ring, MathF.Sin(st.Azimuth) * ring, st.Height) * (radPer ? initialRadius.Eval(s, i) * ov.X : constRad);
                var position = Vector3.Transform(local, xform);
                float speed = s.Random.Between(sMinPer ? initialSpeedMin.Eval(s, i) * ov.Z : constSMin, sMaxPer ? initialSpeedMax.Eval(s, i) * ov.Z : constSMax);
                var direction = PMath.SafeNormalize(position - xform.Translation);

                pos[i] = position;
                if (prev != null) prev[i] = position - direction * (speed * prevStep);

                st.Height -= heightStep;
                st.Azimuth += GoldenAngle;
                st.Index++;
            }
        }
    }

    sealed class CreateInEpitrochoid : Initializer
    {
        readonly int x, y;
        readonly TransformInput transform;
        readonly FloatInput density, offset, radius1, radius2;
        readonly bool useCount, local, add;
        sealed class State : IReusableState { public int Count; public void Reset() => Count = 0; }

        public CreateInEpitrochoid(Kv kv) : base(kv)
        {
            x = Math.Clamp(kv.Int("m_nComponent1"), -1, 2);
            y = Math.Clamp(kv.Int("m_nComponent2", 1), -1, 2);
            int cp = kv.Int("m_nControlPointNumber");
            transform = kv.TransformInput("m_TransformInput", (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, true) : TransformInput.Identity);
            density = kv.FloatInput("m_flParticleDensity", 10f);
            offset = kv.FloatInput("m_flOffset", 4f);
            radius1 = kv.FloatInput("m_flRadius1", 40f);
            radius2 = kv.FloatInput("m_flRadius2", 24f);
            useCount = kv.Bool("m_bUseCount");
            if (useCount) AllocateStateSlot();
            local = kv.Bool("m_bUseLocalCoords");
            add = kv.Bool("m_bOffsetExistingPos");
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var matrix = transform.Next(s);
            var state = useCount ? s.State<State>(this) : null;
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var times = useCount ? null : b.Floats(Field.CreationTime);
            bool r1Per = radius1.IsPerParticle, r2Per = radius2.IsPerParticle, offPer = offset.IsPerParticle, densPer = density.IsPerParticle;
            float constR1 = r1Per ? 0f : radius1.Eval(s);
            float constR2 = r2Per ? 0f : radius2.Eval(s) + PMath.FloatEpsilon;
            float constOff = offPer ? 0f : offset.Eval(s);
            float constDens = densPer ? 0f : density.Eval(s);
            for (int i = first; i < b.Count; i++)
            {
                float rolling = r2Per ? radius2.Eval(s, i) + PMath.FloatEpsilon : constR2;
                float outer = (r1Per ? radius1.Eval(s, i) : constR1) + rolling;
                float pen = offPer ? offset.Eval(s, i) : constOff;
                float t = (densPer ? density.Eval(s, i) : constDens) * (useCount ? state.Count++ : times[i]);
                float angle = t / rolling * outer;
                var curve = Vector3.Zero;
                if (x >= 0) curve = Component(curve, x, MathF.Cos(t) * outer + MathF.Cos(angle) * pen);
                if (y >= 0) curve = Component(curve, y, MathF.Sin(t) * outer + MathF.Sin(angle) * pen);
                if (local) curve = Vector3.TransformNormal(curve, matrix);
                if (add) { pos[i] += curve; prev[i] += curve; } else pos[i] = prev[i] = matrix.Translation + curve;
            }
        }

        static Vector3 Component(Vector3 v, int c, float value)
        {
            if (c == 0) v.X = value; else if (c == 1) v.Y = value; else v.Z = value;
            return v;
        }
    }
}
