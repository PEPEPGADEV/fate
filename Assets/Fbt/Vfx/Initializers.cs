using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>VRF RangeSampler: per-component random, or an evenly distributed (Halton) sequence.</summary>
    internal sealed class RangeSampler
    {
        readonly bool even;
        readonly int seed = -1;

        public RangeSampler(Kv kv)
        {
            if (!kv.Has("m_randomnessParameters")) return;
            var p = kv.Sub("m_randomnessParameters");
            even = p.Bool("m_bDistributeEvenly");
            seed = p.Int("m_nSeed", -1);
        }

        public Vector3 Between(ParticleSystem s, int spawnIndex, Vector3 min, Vector3 max)
        {
            if (!even)
                return new Vector3(s.Random.Between(min.X, max.X), s.Random.Between(min.Y, max.Y), s.Random.Between(min.Z, max.Z));
            int start = seed < 0 ? seed + s.Random.Seed : seed;
            int sample = (start + spawnIndex) & 0x7FFFFFFF;
            return min + (max - min) * new Vector3(PMath.RadicalInverse(sample, 2), PMath.RadicalInverse(sample, 3), PMath.RadicalInverse(sample, 5));
        }
    }

    sealed class CreateWithinSphereTransform : Initializer
    {
        readonly TransformInput transform;
        readonly FloatInput radiusMin, radiusMax, speedMin, speedMax;
        readonly VectorInput localSpeedMin, localSpeedMax, distanceBias;
        readonly float speedRandExp;
        readonly Vector3 biasAbs;
        readonly bool localCoords, legacy;
        readonly Field output, velocity;
        readonly int scaleCp = -1;
        internal override int ScaleControlPoint => scaleCp;

        public CreateWithinSphereTransform(Kv kv, bool legacy = false) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            this.legacy = legacy;
            if (legacy)
            {
                int cp = Math.Max(0, kv.Int("m_nControlPointNumber"));
                int high = kv.Int("m_nControlPointNumberMax");
                bool highest = kv.Bool("m_bUseHighestEndCP"), range = kv.Bool("m_bDistributeInCPRange");
                transform = new TransformInput(new Kv(new Dictionary<string, object>
                {
                    ["m_nType"] = range || highest ? "PT_TYPE_CONTROL_POINT_RANGE" : "PT_TYPE_CONTROL_POINT",
                    ["m_nControlPoint"] = (double)cp,
                    ["m_nControlPointRangeMax"] = (double)(highest ? ParticleSystem.MaxControlPoints - 1 : high),
                    ["m_flEndCPGrowthTime"] = (double)kv.Float("m_flEndCPGrowthTime"),
                }));
                scaleCp = kv.Int("m_nScaleCP", -1);
            }
            radiusMin = kv.FloatInput("m_fRadiusMin", 0f);
            radiusMax = kv.FloatInput("m_fRadiusMax", 0f);
            speedMin = kv.FloatInput("m_fSpeedMin", 0f);
            speedMax = kv.FloatInput("m_fSpeedMax", 0f);
            speedRandExp = Math.Clamp(kv.Float("m_fSpeedRandExp", 1f), -255f, 255f);
            localSpeedMin = kv.VectorInput("m_LocalCoordinateSystemSpeedMin", Vector3.Zero);
            localSpeedMax = kv.VectorInput("m_LocalCoordinateSystemSpeedMax", Vector3.Zero);
            distanceBias = kv.VectorInput("m_vecDistanceBias", Vector3.One);
            biasAbs = kv.Vec("m_vecDistanceBiasAbs");
            localCoords = kv.Bool("m_bLocalCoords");
            output = kv.Field("m_nFieldOutput", Field.Position);
            velocity = kv.Field("m_nFieldVelocity", Field.PositionPrevious);
        }

        public override ulong WrittenFields => output == Field.Position
            ? Mask(Field.Position) | Mask(Field.PositionPrevious) | VelocityMask
            : Mask(output) | VelocityMask;

        ulong VelocityMask => (int)velocity >= 0 && (int)velocity < Fields.Count ? Mask(velocity) : 0;

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var created = b.Floats(Field.CreationTime);
            bool writesVelocity = velocity != Field.NoneDisabled && (int)velocity >= 0 && s.IsUnwritten(velocity);
            var outputs = Fields.IsVector(output) ? b.Vectors(output) : null;
            var velocities = writesVelocity && Fields.IsVector(velocity) ? b.Vectors(velocity) : null;
            var previous = writesVelocity && output == Field.Position ? b.Vectors(Field.PositionPrevious) : null;
            var scale = scaleCp >= 0 ? s.ControlPointRef(scaleCp).Position : Vector3.One;
            bool biasPer = distanceBias.IsPerParticle, rMinPer = radiusMin.IsPerParticle, rMaxPer = radiusMax.IsPerParticle;
            bool sMinPer = writesVelocity && speedMin.IsPerParticle, sMaxPer = writesVelocity && speedMax.IsPerParticle;
            bool lMinPer = writesVelocity && localSpeedMin.IsPerParticle, lMaxPer = writesVelocity && localSpeedMax.IsPerParticle;
            var constBias = biasPer ? Vector3.One : distanceBias.Eval(s);
            float constRMin = rMinPer ? 0f : radiusMin.Eval(s);
            float constRMax = rMaxPer ? 0f : radiusMax.Eval(s);
            float constSMin = writesVelocity && !sMinPer ? speedMin.Eval(s) : 0f;
            float constSMax = writesVelocity && !sMaxPer ? speedMax.Eval(s) : 0f;
            var constLMin = writesVelocity && !lMinPer ? localSpeedMin.Eval(s) : Vector3.Zero;
            var constLMax = writesVelocity && !lMaxPer ? localSpeedMax.Eval(s) : Vector3.Zero;
            bool canCacheTransform = !transform.IsRange, hasLastTransform = false;
            float lastTime = 0f;
            Matrix4x4 lastTransform = default;
            bool flipLocalY = legacy || s.Definition.FormatVersion <= 61;
            float prevStep = s.PreviousStep;
            for (int i = first; i < b.Count; i++)
            {
                var random = s.Random.InUnitBall(out float radiusFraction);
                if (biasAbs.X != 0f) random.X = MathF.Abs(random.X);
                if (biasAbs.Y != 0f) random.Y = MathF.Abs(random.Y);
                if (biasAbs.Z != 0f) random.Z = MathF.Abs(random.Z);
                var bias = biasPer ? distanceBias.Eval(s, i) : constBias;
                var direction = PMath.SafeNormalize(random * bias);
                Matrix4x4 t;
                if (canCacheTransform)
                {
                    float ct = created[i];
                    if (!hasLastTransform || ct != lastTime) { lastTime = ct; lastTransform = transform.AtTime(s, ct); hasLastTransform = true; }
                    t = lastTransform;
                }
                else t = transform.AtTime(s, created[i]);
                if (localCoords && (bias != Vector3.One || biasAbs != Vector3.Zero))
                    direction = Vector3.TransformNormal(direction, t);
                float r0 = rMinPer ? radiusMin.Eval(s, i) : constRMin;
                float r1 = rMaxPer ? radiusMax.Eval(s, i) : constRMax;
                float distance = PMath.Lerp(r0, r1, radiusFraction) * scale.X;
                var world = t.Translation + direction * distance;
                if (outputs != null) outputs[i] = world;
                if (!writesVelocity) continue;

                float u = s.Random.Next01();
                float exp = u > 0f || speedRandExp >= 0f ? MathF.Pow(u, speedRandExp) : 1f;
                float speed = PMath.Lerp(sMinPer ? speedMin.Eval(s, i) : constSMin, sMaxPer ? speedMax.Eval(s, i) : constSMax, exp) * scale.Y;
                Vector3 lmin = lMinPer ? localSpeedMin.Eval(s, i) : constLMin, lmax = lMaxPer ? localSpeedMax.Eval(s, i) : constLMax;
                var local = new Vector3(s.Random.Between(lmin.X, lmax.X), s.Random.Between(lmin.Y, lmax.Y), s.Random.Between(lmin.Z, lmax.Z)) * scale.Z;
                if (flipLocalY) local.Y = -local.Y;
                var v = -(direction * speed) - Vector3.TransformNormal(local, t);
                if (velocity == Field.PositionPrevious) v *= prevStep;
                else if (previous != null) previous[i] = world;
                if (velocities != null) velocities[i] = world + v;
            }
        }
    }

    sealed class PositionOffset : Initializer
    {
        readonly VectorInput min, max;
        readonly TransformInput transform;
        readonly bool localCoords, proportional;
        readonly RangeSampler sampler;

        public PositionOffset(Kv kv) : base(kv)
        {
            min = kv.VectorInput("m_OffsetMin", Vector3.Zero);
            max = kv.VectorInput("m_OffsetMax", Vector3.Zero);
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(Math.Max(0, kv.Int("m_nControlPointNumber")), true));
            localCoords = kv.Bool("m_bLocalCoords");
            proportional = kv.Bool("m_bProportional");
            sampler = new RangeSampler(kv);
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var rotation = localCoords ? transform.Next(s) : Matrix4x4.Identity;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var radius = proportional ? b.Floats(Field.Radius) : null;
            bool minPer = min.IsPerParticle, maxPer = max.IsPerParticle;
            var constMin = minPer ? Vector3.Zero : min.Eval(s);
            var constMax = maxPer ? Vector3.Zero : max.Eval(s);
            for (int i = first; i < b.Count; i++)
            {
                var offset = sampler.Between(s, s.SpawnIndex(i), minPer ? min.Eval(s, i) : constMin, maxPer ? max.Eval(s, i) : constMax);
                if (proportional) offset *= radius[i];
                if (localCoords) offset = Vector3.TransformNormal(offset, rotation);
                pos[i] += offset;
                prev[i] += offset;
            }
        }
    }

    sealed class InitFloat : Initializer
    {
        readonly Field output;
        readonly FloatInput value, strength;
        readonly SetMethodKind method;

        public InitFloat(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Radius);
            value = kv.FloatInput("m_InputValue", 0f);
            strength = kv.FloatInput("m_InputStrength", 1f);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            bool valPer = value.IsPerParticle, strPer = strength.IsPerParticle;
            float dt = s.FrameTime;
            if (Fields.IsVector(output))
            {
                var vs = b.Vectors(output);
                float constVal = valPer ? 0f : value.Eval(s);
                float constStr = strPer ? 0f : strength.Eval(s);
                for (int i = first; i < b.Count; i++)
                {
                    float current = vs[i].X;
                    vs[i].X = PMath.Lerp(current, PMath.Apply(method, valPer ? value.Eval(s, i) : constVal, current, current, dt), strPer ? strength.Eval(s, i) : constStr);
                }
                return;
            }
            if (!Fields.IsScalar(output)) return;
            bool angle = Fields.IsAngle(output) && method != SetMethodKind.ScaleInitial && method != SetMethodKind.ScaleCurrent;
            bool isInt = Fields.IsInteger(output);
            float cVal = valPer ? 0f : (angle ? PMath.Deg(value.Eval(s)) : value.Eval(s));
            float cStr = strPer ? 0f : strength.Eval(s);
            var o = b.Floats(output);
            for (int i = first; i < b.Count; i++)
            {
                float v = valPer ? (angle ? PMath.Deg(value.Eval(s, i)) : value.Eval(s, i)) : cVal;
                float current = o[i];
                float result = PMath.Lerp(current, PMath.Apply(method, v, current, current, dt), strPer ? strength.Eval(s, i) : cStr);
                o[i] = isInt ? (int)result : result;
            }
        }
    }

    sealed class InitVec : Initializer
    {
        readonly Field output;
        readonly VectorInput value;
        readonly SetMethodKind method;
        readonly bool normalize, writePrevious;

        public InitVec(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Color);
            value = kv.VectorInput("m_InputValue", Vector3.Zero);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            normalize = kv.Bool("m_bNormalizedOutput");
            writePrevious = kv.Bool("m_bWritePreviousPosition");
        }

        public override ulong WrittenFields => writePrevious && output == Field.Position
            ? Mask(Field.Position) | Mask(Field.PositionPrevious) : Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var vs = b.Vectors(output);
            bool writesPrevious = writePrevious && output == Field.Position;
            var prev = writesPrevious ? b.Vectors(Field.PositionPrevious) : null;
            bool valPer = value.IsPerParticle;
            var constVal = valPer ? Vector3.Zero : value.Eval(s);
            float dt = s.FrameTime;
            for (int i = first; i < b.Count; i++)
            {
                var current = vs[i];
                var v = PMath.Apply(method, valPer ? value.Eval(s, i) : constVal, current, current, dt);
                if (normalize) v = PMath.SafeNormalize(v);
                vs[i] = v;
                if (writesPrevious) prev[i] = v;
            }
        }
    }

    sealed class RandomColor : Initializer
    {
        enum TintBlend : byte { Default, Overlay, Darken, Lighten, Multiply }

        readonly Vector3 min, max, tint;
        readonly float tintPerc;
        readonly TintBlend tintBlend;
        readonly Field output;

        public RandomColor(Kv kv) : base(kv)
        {
            min = kv.Color("m_ColorMin", Vector3.One);
            max = kv.Color("m_ColorMax", Vector3.One);
            var tintMin = kv.Color("m_TintMin", Vector3.Zero);
            var tintMax = kv.Color("m_TintMax", Vector3.One);
            tintPerc = kv.Float("m_flTintPerc");
            float amplification = kv.Float("m_flLightAmplification", 1f);
            tintBlend = kv.Str("m_nTintBlendMode", "PARTICLEBLEND_DEFAULT") switch
            {
                "PARTICLEBLEND_OVERLAY" => TintBlend.Overlay,
                "PARTICLEBLEND_DARKEN" => TintBlend.Darken,
                "PARTICLEBLEND_LIGHTEN" => TintBlend.Lighten,
                "PARTICLEBLEND_MULTIPLY" => TintBlend.Multiply,
                _ => TintBlend.Default,
            };
            output = kv.Field("m_nFieldOutput", Field.Color);
            kv.Ignore("m_nTintCP", "where the ambient light is sampled; it is uniform here");
            kv.Ignore("m_flUpdateThreshold", "re-sample distance for the ambient light; it is uniform here");
            var light = new Vector3(255f);
            tint = Vector3.Max(Vector3.Min(light, Round255(tintMax)), Round255(tintMin)) * (amplification / 255f);
        }

        static Vector3 Round255(Vector3 c) => new Vector3(MathF.Round(c.X * 255f), MathF.Round(c.Y * 255f), MathF.Round(c.Z * 255f));

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            var colors = Fields.IsVector(output) ? s.Particles.Vectors(output) : null;
            for (int i = first; i < s.Particles.Count; i++)
            {
                var c = Vector3.Lerp(min, max, s.Random.Next01());
                if (tintPerc > 0f) c = Vector3.Min(Vector3.Lerp(c, Blend(c, tint), tintPerc), Vector3.One);
                if (colors != null) colors[i] = c;
            }
        }

        Vector3 Blend(Vector3 color, Vector3 t) => tintBlend switch
        {
            TintBlend.Overlay => new Vector3(Overlay(color.X, t.X), Overlay(color.Y, t.Y), Overlay(color.Z, t.Z)),
            TintBlend.Darken => Vector3.Min(color, t),
            TintBlend.Lighten => Vector3.Max(color, t),
            TintBlend.Multiply => color * t,
            _ => t,
        };

        static float Overlay(float c, float t) => t < 0.5f ? 2f * c * t : 1f - 2f * (1f - c) * (1f - t);
    }

    sealed class RandomYawFlip : Initializer
    {
        readonly float percent;
        public RandomYawFlip(Kv kv) : base(kv) { percent = kv.Float("m_flPercent", 0.5f); }
        public override ulong WrittenFields => Mask(Field.Yaw);

        public override void Initialize(ParticleSystem s, int first)
        {
            var yaw = s.Particles.Floats(Field.Yaw);
            for (int i = first; i < s.Particles.Count; i++)
                if (s.Random.Next01() < percent) yaw[i] = yaw[i] % MathF.PI + MathF.PI;
        }
    }

    sealed class RandomSequence : Initializer
    {
        const int TableSize = 64;
        readonly int min, max, initialWeightedCursor;
        readonly bool shuffle, linear;
        readonly (int sequence, float weight)[] weighted = Array.Empty<(int, float)>();
        readonly float totalWeight;
        sealed class State : IReusableState
        {
            public bool Init;
            public int Next, WeightedCursor;
            public readonly int[] Table = new int[TableSize];
            public void Reset() { Init = false; Next = WeightedCursor = 0; Array.Clear(Table, 0, Table.Length); }
        }

        public RandomSequence(Kv kv) : base(kv)
        {
            min = kv.Int("m_nSequenceMin");
            max = kv.Int("m_nSequenceMax");
            shuffle = kv.Bool("m_bShuffle");
            linear = kv.Bool("m_bLinear");
            var entries = kv.List("m_WeightedList");
            if (entries.Count > 0)
            {
                weighted = new (int, float)[entries.Count];
                min = int.MaxValue;
                max = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = new Kv(entries[i] as Dictionary<string, object>);
                    int seq = e.Int("m_nSequence");
                    float w = e.Float("m_flRelativeWeight", 1f);
                    weighted[i] = (seq, w);
                    min = Math.Min(min, seq);
                    max = Math.Max(max, seq);
                    if (w > 0f) totalWeight += w;
                }
                initialWeightedCursor = shuffle || linear ? min : 0;
            }
            if (weighted.Length > 0 || shuffle || linear) AllocateStateSlot();
        }

        public override ulong WrittenFields => Mask(Field.SequenceNumber);

        State Get(ParticleSystem s)
        {
            var st = s.State<State>(this);
            if (st.Init) return st;
            st.Init = true;
            st.WeightedCursor = initialWeightedCursor;
            if (!(shuffle || linear)) return st;
            st.Next = min;
            for (int seq = Math.Max(min, 0); seq <= Math.Min(max, TableSize - 1); seq++) Set(st, seq, seq);
            if (shuffle) Shuffle(s, st);
            return st;
        }

        public override void Initialize(ParticleSystem s, int first)
        {
            var seqs = s.Particles.Floats(Field.SequenceNumber);
            if (weighted.Length == 0 && !shuffle && !linear)
            {
                int span = max - min + 1;
                for (int i = first; i < s.Particles.Count; i++)
                    seqs[i] = max >= min ? min + s.Random.NextIndex(span) : min;
                return;
            }
            var st = Get(s);
            for (int i = first; i < s.Particles.Count; i++)
            {
                if (weighted.Length > 0) seqs[i] = NextWeighted(s, st);
                else
                {
                    if (st.Next > max)
                    {
                        if (shuffle) Shuffle(s, st);
                        st.Next = min;
                    }
                    seqs[i] = GetEntry(st, st.Next);
                    st.Next++;
                }
            }
        }

        int NextWeighted(ParticleSystem s, State st)
        {
            int sequence = 0;
            if (totalWeight > 0f)
            {
                float pick = linear ? st.WeightedCursor : totalWeight * s.Random.Next01();
                foreach (var (seq, w) in weighted)
                {
                    if (w <= 0f) continue;
                    pick -= w;
                    sequence = seq;
                    if (pick < 0f) break;
                }
            }
            if (linear && ++st.WeightedCursor >= MathF.Ceiling(totalWeight)) st.WeightedCursor = 0;
            return sequence;
        }

        void Shuffle(ParticleSystem s, State st)
        {
            for (int i = max; i > min; i--)
            {
                int j = min + s.Random.NextIndex(i - min + 1);
                int swapped = GetEntry(st, i);
                Set(st, i, GetEntry(st, j));
                Set(st, j, swapped);
            }
        }

        static int GetEntry(State st, int seq) => (uint)seq < TableSize ? st.Table[seq] : 0;
        static void Set(State st, int seq, int value) { if ((uint)seq < TableSize) st.Table[seq] = value; }
    }

    sealed class RandomSecondSequence : Initializer
    {
        readonly int min, max;
        public RandomSecondSequence(Kv kv) : base(kv) { min = kv.Int("m_nSequenceMin"); max = kv.Int("m_nSequenceMax"); }
        public override ulong WrittenFields => Mask(Field.SecondSequenceNumber);
        public override void Initialize(ParticleSystem s, int first)
        {
            var values = s.Particles.Floats(Field.SecondSequenceNumber);
            for (int i = first; i < s.Particles.Count; i++)
                values[i] = max >= min ? min + s.Random.NextIndex(max - min + 1) : min;
        }
    }

    sealed class RingWave : Initializer
    {
        readonly bool even, xyOnly, allAnglesLiteral;
        readonly FloatInput radius, thickness, perOrbit, speedMin, speedMax, roll, pitch, yaw;
        readonly Matrix4x4 literalEuler;
        readonly TransformInput transform;
        sealed class State : IReusableState { public uint Orbit; public void Reset() => Orbit = 0; }

        public RingWave(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            even = kv.Bool("m_bEvenDistribution");
            perOrbit = kv.FloatInput("m_flParticlesPerOrbit", -1f);
            radius = kv.FloatInput("m_flInitialRadius", 0f);
            thickness = kv.FloatInput("m_flThickness", 0f);
            speedMin = kv.FloatInput("m_flInitialSpeedMin", 0f);
            speedMax = kv.FloatInput("m_flInitialSpeedMax", 0f);
            int cp = kv.Int("m_nControlPointNumber");
            transform = kv.TransformInput("m_TransformInput", (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, true) : TransformInput.Identity);
            xyOnly = kv.Bool("m_bXYVelocityOnly", true);
            roll = kv.FloatInput("m_flRoll", 0f);
            pitch = kv.FloatInput("m_flPitch", 0f);
            yaw = kv.FloatInput("m_flYaw", 0f);
            allAnglesLiteral = pitch.IsLiteral && yaw.IsLiteral && roll.IsLiteral;
            if (allAnglesLiteral) literalEuler = PMath.EulerMatrix(new Vector3(pitch.Eval(null), yaw.Eval(null), roll.Eval(null)));
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var st = s.State<State>(this);
            float orbit = perOrbit.Eval(s);
            var created = b.Floats(Field.CreationTime);
            var pos = b.Vectors(Field.Position);
            var prev = s.IsUnwritten(Field.PositionPrevious) ? b.Vectors(Field.PositionPrevious) : null;
            int active = b.Count;
            bool thickPer = thickness.IsPerParticle, radPer = radius.IsPerParticle;
            bool sMinPer = speedMin.IsPerParticle, sMaxPer = speedMax.IsPerParticle;
            bool anglesPer = pitch.IsPerParticle || yaw.IsPerParticle || roll.IsPerParticle;
            float constThick = thickPer ? 0f : thickness.Eval(s);
            float constRad = radPer ? 0f : radius.Eval(s);
            float constSMin = sMinPer ? 0f : speedMin.Eval(s);
            float constSMax = sMaxPer ? 0f : speedMax.Eval(s);
            Matrix4x4 constEuler = anglesPer ? default : (allAnglesLiteral ? literalEuler : PMath.EulerMatrix(new Vector3(pitch.Eval(s), yaw.Eval(s), roll.Eval(s))));
            bool canCacheTransform = !transform.IsRange, hasLastTransform = false;
            float lastTime = 0f;
            Matrix4x4 lastTransform = default;
            float evenStep = PMath.Tau / Math.Max(1f, orbit == -1f ? active : orbit);
            float prevStep = s.PreviousStep;
            for (int i = first; i < b.Count; i++)
            {
                var thicknessOffset = s.Random.InUnitBall(out _) * (thickPer ? thickness.Eval(s, i) : constThick);
                float r = radPer ? radius.Eval(s, i) : constRad;
                Matrix4x4 t;
                if (canCacheTransform)
                {
                    float ct = created[i];
                    if (!hasLastTransform || ct != lastTime) { lastTime = ct; lastTransform = transform.AtTime(s, ct); hasLastTransform = true; }
                    t = lastTransform;
                }
                else t = transform.AtTime(s, created[i]);
                st.Orbit++;
                float angle = even ? st.Orbit * evenStep : st.Orbit * (s.Random.Next01() * PMath.Tau);
                var euler = anglesPer ? PMath.EulerMatrix(new Vector3(pitch.Eval(s, i), yaw.Eval(s, i), roll.Eval(s, i))) : constEuler;
                var ring = Vector3.TransformNormal(new Vector3(r * MathF.Cos(angle), r * MathF.Sin(angle), 0f), euler);
                var p = Vector3.Transform(ring + thicknessOffset, t);
                var outward = PMath.SafeNormalize(p - t.Translation);
                float speed = s.Random.Between(sMinPer ? speedMin.Eval(s, i) : constSMin, sMaxPer ? speedMax.Eval(s, i) : constSMax);
                var before = p - outward * (speed * prevStep);
                if (xyOnly) before.Z = p.Z;
                pos[i] = p;
                if (prev != null) prev[i] = before;
            }
        }
    }

    sealed class VelocityRandom : Initializer
    {
        readonly VectorInput localMin, localMax;
        readonly FloatInput speedMin, speedMax;
        readonly int cp;
        readonly bool ignoreDt;
        readonly RangeSampler sampler;

        public VelocityRandom(Kv kv) : base(kv)
        {
            localMin = kv.VectorInput("m_LocalCoordinateSystemSpeedMin", Vector3.Zero);
            localMax = kv.VectorInput("m_LocalCoordinateSystemSpeedMax", Vector3.Zero);
            speedMin = kv.FloatInput("m_fSpeedMin", 0f);
            speedMax = kv.FloatInput("m_fSpeedMax", 0f);
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            ignoreDt = kv.Bool("m_bIgnoreDT");
            sampler = new RangeSampler(kv);
        }

        public override ulong WrittenFields => Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var created = b.Floats(Field.CreationTime);
            var prev = b.Vectors(Field.PositionPrevious);
            bool lMinPer = localMin.IsPerParticle, lMaxPer = localMax.IsPerParticle;
            bool sMinPer = speedMin.IsPerParticle, sMaxPer = speedMax.IsPerParticle;
            var constLMin = lMinPer ? Vector3.Zero : localMin.Eval(s);
            var constLMax = lMaxPer ? Vector3.Zero : localMax.Eval(s);
            float constSMin = sMinPer ? 0f : speedMin.Eval(s);
            float constSMax = sMaxPer ? 0f : speedMax.Eval(s);
            bool hasLastTransform = false;
            float lastTime = 0f;
            Matrix4x4 lastTransform = default;
            float prevStep = s.PreviousStep;
            int sampleIndex = first;
            for (int i = first; i < b.Count; i++)
            {
                Vector3 vmin = lMinPer ? localMin.Eval(s, i) : constLMin, vmax = lMaxPer ? localMax.Eval(s, i) : constLMax;
                var v = Vector3.Zero;
                if (vmin != Vector3.Zero || vmax != Vector3.Zero)
                {
                    var local = sampler.Between(s, s.SpawnIndex(sampleIndex++), vmin, vmax);
                    float ct = created[i];
                    if (!hasLastTransform || ct != lastTime) { lastTime = ct; lastTransform = s.ControlPointTransformAt(cp, ct); hasLastTransform = true; }
                    v = Vector3.TransformNormal(local, lastTransform);
                }
                float smin = sMinPer ? speedMin.Eval(s, i) : constSMin, smax = sMaxPer ? speedMax.Eval(s, i) : constSMax;
                if (smin != 0f || smax != 0f)
                    v += PMath.SafeNormalize(s.Random.InUnitBall(out _)) * s.Random.Between(smin, smax);
                prev[i] -= ignoreDt ? v : v * prevStep;
            }
        }
    }

    sealed class InheritVelocity : Initializer
    {
        readonly int cp;
        readonly float velocityScale;

        public InheritVelocity(Kv kv) : base(kv)
        {
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            velocityScale = kv.Float("m_flVelocityScale", 1f);
        }

        public override ulong WrittenFields => Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (s.FrameTime <= 0f) return;
            var step = (s.ControlPointRef(cp).Position - s.PreviousControlPointRef(cp).Position) * (s.PreviousStep / s.FrameTime);
            if (step.LengthSquared() >= 10000f) return;
            var scaled = step * velocityScale;
            var prev = s.Particles.Vectors(Field.PositionPrevious);
            for (int i = first; i < s.Particles.Count; i++) prev[i] -= scaled;
        }
    }

    sealed class CreateWithinBox : Initializer
    {
        readonly VectorInput min, max;
        readonly int cp;
        readonly bool localSpace;
        readonly RangeSampler sampler;

        public CreateWithinBox(Kv kv) : base(kv)
        {
            min = kv.VectorInput("m_vecMin", Vector3.Zero);
            max = kv.VectorInput("m_vecMax", Vector3.Zero);
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            localSpace = kv.Bool("m_bLocalSpace");
            sampler = new RangeSampler(kv);
            kv.Ignore("m_bUseNewCode", "VRF notes m_bUseNewCode only performs redundant random draws");
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var created = b.Floats(Field.CreationTime);
            var pos = b.Vectors(Field.Position);
            bool writesPrev = s.IsUnwritten(Field.PositionPrevious);
            var prev = writesPrev ? b.Vectors(Field.PositionPrevious) : null;
            bool minPer = min.IsPerParticle, maxPer = max.IsPerParticle;
            var cMin = minPer ? Vector3.Zero : min.Eval(s);
            var cMax = maxPer ? Vector3.Zero : max.Eval(s);
            int sampleIndex = first;
            for (int i = first; i < b.Count; i++)
            {
                var p = sampler.Between(s, s.SpawnIndex(sampleIndex++), minPer ? min.Eval(s, i) : cMin, maxPer ? max.Eval(s, i) : cMax);
                p = localSpace
                    ? Vector3.Transform(p, s.ControlPointTransformAt(cp, created[i]))
                    : p + s.ControlPointPositionAt(cp, created[i]);
                pos[i] = p;
                if (prev != null) prev[i] = p;
            }
        }
    }

    sealed class MoveBetweenPoints : Initializer
    {
        readonly FloatInput speedMin, speedMax, endSpread, startOffset, endOffset;
        readonly int endCp;
        readonly bool trailBias;

        public MoveBetweenPoints(Kv kv) : base(kv)
        {
            speedMin = kv.FloatInput("m_flSpeedMin", 1f);
            speedMax = kv.FloatInput("m_flSpeedMax", 1f);
            endSpread = kv.FloatInput("m_flEndSpread", 0f);
            startOffset = kv.FloatInput("m_flStartOffset", 0f);
            endOffset = kv.FloatInput("m_flEndOffset", 0f);
            endCp = Math.Clamp(kv.Int("m_nEndControlPointNumber", 1), 0, ParticleSystem.MaxControlPoints - 1);
            trailBias = kv.Bool("m_bTrailBias");
        }

        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious) | Mask(Field.LifeDuration);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            var life = b.Floats(Field.LifeDuration);
            var created = b.Floats(Field.CreationTime);
            var trails = trailBias ? b.Floats(Field.TrailLength) : null;
            float prevStep = s.PreviousStep;
            for (int i = first; i < b.Count; i++)
            {
                var start = pos[i];
                var end = s.ControlPointPositionAt(endCp, created[i]);
                float spread = endSpread.Eval(s, i);
                if (spread > 0f) end += s.Random.InUnitBall(out _) * spread;
                var delta = end - start;
                float length = delta.Length();
                float endDist = endOffset.Eval(s, i);
                if (endDist != 0f)
                {
                    end += delta * (endDist / (length + PMath.FloatEpsilon));
                    delta = end - start;
                    length = delta.Length();
                }
                float startDist = startOffset.Eval(s, i);
                if (startDist != 0f)
                {
                    start += delta * (startDist / (length + PMath.FloatEpsilon));
                    delta = end - start;
                    length = delta.Length();
                    pos[i] = start;
                }
                float speed = s.Random.Between(speedMin.Eval(s, i), speedMax.Eval(s, i));
                float trail = trails != null ? trails[i] : 0f;
                life[i] = (length / (speed + PMath.FloatEpsilon)) + trail;
                prev[i] = pos[i] - (delta * (speed / (length + PMath.FloatEpsilon)) * prevStep);
            }
        }
    }

    /// <summary>Legacy vpcf38..40 random scalar initializers upgraded identically to VRF Vpcf38ToVpcf39 / Vpcf39ToVpcf40.</summary>
    sealed class LegacyRandomFloatInit : Initializer
    {
        readonly Field output;
        readonly float min, max, exponent;
        readonly bool hasExponent, randomSignFlip, isAngle;

        public LegacyRandomFloatInit(Kv kv, string minKey, float minDefault, string maxKey, float maxDefault,
            string expKey, Field defaultField, bool readFieldOutput, bool scaleByte = false,
            bool isRotation = false) : base(kv)
        {
            output = readFieldOutput ? kv.Field("m_nFieldOutput", defaultField) : defaultField;
            if (isRotation)
            {
                float deg = kv.Float("m_flDegrees");
                min = deg + kv.Float(minKey, minDefault);
                max = deg + kv.Float(maxKey, maxDefault);
                randomSignFlip = kv.Bool("m_bRandomlyFlipDirection", true);
                isAngle = Fields.IsAngle(output);
            }
            else if (scaleByte)
            {
                min = kv.Int(minKey, (int)minDefault) / 255f;
                max = kv.Int(maxKey, (int)maxDefault) / 255f;
            }
            else
            {
                min = kv.Float(minKey, minDefault);
                max = kv.Float(maxKey, maxDefault);
                isAngle = Fields.IsAngle(output);
            }
            hasExponent = kv.Has(expKey);
            exponent = kv.Float(expKey, 1f);
            kv.Ignore("m_bRunForParentApplyKillList", "legacy vpcf38 flag discarded on upgrade");
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(output)) return;
            var o = s.Particles.Floats(output);
            for (int i = first; i < s.Particles.Count; i++)
            {
                float u = s.Random.Next01();
                if (hasExponent && exponent != 1f) u = MathF.Pow(u, MathF.Max(0.0001f, exponent));
                float v = min + (max - min) * u;
                if (randomSignFlip && s.Random.Next01() < 0.5f) v = -v;
                o[i] = isAngle ? PMath.Deg(v) : v;
            }
        }
    }

    /// <summary>Legacy vpcf43 C_INIT_RemapScalar upgraded identically to VRF Vpcf43ToVpcf44.</summary>
    sealed class InitRemapScalar : Initializer
    {
        readonly float inputMin, inputMax, outputMin, outputMax, startTime, endTime, remapBias;
        readonly Field fieldOutput, fieldInput;
        readonly SetMethodKind method;
        readonly bool disabled, scaleInitial, activeRange;

        public InitRemapScalar(Kv kv) : base(kv)
        {
            inputMin = kv.Float("m_flInputMin", 0f);
            inputMax = kv.Float("m_flInputMax", 1f);
            outputMin = kv.Float("m_flOutputMin", 0f);
            outputMax = kv.Float("m_flOutputMax", 1f);
            startTime = kv.Float("m_flStartTime", -1f);
            endTime = kv.Float("m_flEndTime", -1f);
            fieldOutput = kv.Field("m_nFieldOutput", Field.Radius);
            fieldInput = kv.Field("m_nFieldInput", Field.CreationTime);
            method = PMath.ParseSetMethod(kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"));
            remapBias = kv.Float("m_flRemapBias", 0.5f);
            scaleInitial = kv.Bool("m_bScaleInitialRange");
            activeRange = kv.Bool("m_bActiveRange");
            disabled = startTime != -1f && startTime == endTime;
            kv.Ignore("m_bInvert", "legacy flag; unused on current output range");
        }

        public override ulong WrittenFields => disabled ? 0UL : Mask(fieldOutput);

        public override void Initialize(ParticleSystem s, int first)
        {
            if (disabled || !Fields.IsScalar(fieldOutput) || !Fields.IsScalar(fieldInput)) return;
            if ((startTime != -1f || endTime != -1f) && (s.Age < startTime || (endTime >= 0f && s.Age > endTime))) return;
            var inp = s.Particles.Floats(fieldInput);
            var outArr = s.Particles.Floats(fieldOutput);
            float span = inputMax - inputMin;
            float dt = s.FrameTime;
            for (int i = first; i < s.Particles.Count; i++)
            {
                float raw = inp[i];
                if (activeRange && (raw < Math.Min(inputMin, inputMax) || raw > Math.Max(inputMin, inputMax))) continue;
                float t = span != 0f ? Math.Clamp((raw - inputMin) / span, 0f, 1f) : 0f;
                if (remapBias != 0.5f) t = PMath.Bias(t, remapBias);
                float val = outputMin + (outputMax - outputMin) * t;
                float cur = outArr[i];
                outArr[i] = scaleInitial ? cur * val : PMath.Apply(method, val, cur, cur, dt);
            }
        }
    }
}
