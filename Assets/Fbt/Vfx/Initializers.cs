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
            return min + (max - min) * new Vector3(RadicalInverse(sample, 2), RadicalInverse(sample, 3), RadicalInverse(sample, 5));
        }

        static float RadicalInverse(int n, int b)
        {
            float inv = 1f / b, f = inv, r = 0f;
            for (; n > 0; n /= b, f *= inv) r += (n % b) * f;
            return r;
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
            var scale = scaleCp >= 0 ? s.ControlPoint(scaleCp).Position : Vector3.One;
            for (int i = first; i < b.Count; i++)
            {
                var random = s.Random.InUnitBall(out float radiusFraction);
                if (biasAbs.X != 0f) random.X = MathF.Abs(random.X);
                if (biasAbs.Y != 0f) random.Y = MathF.Abs(random.Y);
                if (biasAbs.Z != 0f) random.Z = MathF.Abs(random.Z);
                var bias = distanceBias.Eval(s, i);
                var direction = PMath.SafeNormalize(random * bias);
                var t = transform.AtTime(s, created[i]);
                if (localCoords && (bias != Vector3.One || biasAbs != Vector3.Zero))
                    direction = Vector3.TransformNormal(direction, t);
                float distance = PMath.Lerp(radiusMin.Eval(s, i), radiusMax.Eval(s, i), radiusFraction) * scale.X;
                var world = t.Translation + direction * distance;
                if (outputs != null) outputs[i] = world;
                if (!writesVelocity) continue;

                float u = s.Random.Next01();
                float exp = u > 0f || speedRandExp >= 0f ? MathF.Pow(u, speedRandExp) : 1f;
                float speed = PMath.Lerp(speedMin.Eval(s, i), speedMax.Eval(s, i), exp) * scale.Y;
                Vector3 lmin = localSpeedMin.Eval(s, i), lmax = localSpeedMax.Eval(s, i);
                var local = new Vector3(s.Random.Between(lmin.X, lmax.X), s.Random.Between(lmin.Y, lmax.Y), s.Random.Between(lmin.Z, lmax.Z)) * scale.Z;
                if (legacy || s.Definition.FormatVersion <= 61) local.Y = -local.Y;
                var v = -(direction * speed) - Vector3.TransformNormal(local, t);
                if (velocity == Field.PositionPrevious) v *= s.PreviousStep;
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
            var radius = b.Floats(Field.Radius);
            for (int i = first; i < b.Count; i++)
            {
                var offset = sampler.Between(s, s.SpawnIndex(i), min.Eval(s, i), max.Eval(s, i));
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
        readonly string method;

        public InitFloat(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Radius);
            value = kv.FloatInput("m_InputValue", 0f);
            strength = kv.FloatInput("m_InputStrength", 1f);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
        }

        public override ulong WrittenFields => Mask(output);

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            if (Fields.IsVector(output))
            {
                var vs = b.Vectors(output);
                for (int i = first; i < b.Count; i++)
                {
                    float current = vs[i].X;
                    vs[i].X = PMath.Lerp(current, PMath.SetMethod(method, value.Eval(s, i), current, current, s.FrameTime), strength.Eval(s, i));
                }
                return;
            }
            if (!Fields.IsScalar(output)) return;
            bool angle = Fields.IsAngle(output) && method != "PARTICLE_SET_SCALE_INITIAL_VALUE" && method != "PARTICLE_SET_SCALE_CURRENT_VALUE";
            var o = b.Floats(output);
            for (int i = first; i < b.Count; i++)
            {
                float v = value.Eval(s, i);
                if (angle) v = PMath.Deg(v);
                float current = o[i];
                float result = PMath.Lerp(current, PMath.SetMethod(method, v, current, current, s.FrameTime), strength.Eval(s, i));
                o[i] = Fields.IsInteger(output) ? (int)result : result;
            }
        }
    }

    sealed class InitVec : Initializer
    {
        readonly Field output;
        readonly VectorInput value;
        readonly string method;
        readonly bool normalize, writePrevious;

        public InitVec(Kv kv) : base(kv)
        {
            output = kv.Field("m_nOutputField", Field.Color);
            value = kv.VectorInput("m_InputValue", Vector3.Zero);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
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
            var prev = b.Vectors(Field.PositionPrevious);
            for (int i = first; i < b.Count; i++)
            {
                var current = vs[i];
                var v = PMath.ApplyVec(method, value.Eval(s, i), current, current, s.FrameTime);
                if (normalize) v = PMath.SafeNormalize(v);
                vs[i] = v;
                if (writesPrevious) prev[i] = v;
            }
        }
    }

    sealed class RandomColor : Initializer
    {
        readonly Vector3 min, max, tint;
        readonly float tintPerc;
        readonly string tintBlend;
        readonly Field output;

        public RandomColor(Kv kv) : base(kv)
        {
            min = kv.Color("m_ColorMin", Vector3.One);
            max = kv.Color("m_ColorMax", Vector3.One);
            var tintMin = kv.Color("m_TintMin", Vector3.Zero);
            var tintMax = kv.Color("m_TintMax", Vector3.One);
            tintPerc = kv.Float("m_flTintPerc");
            float amplification = kv.Float("m_flLightAmplification", 1f);
            tintBlend = kv.Str("m_nTintBlendMode", "PARTICLEBLEND_DEFAULT");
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
            "PARTICLEBLEND_OVERLAY" => new Vector3(Overlay(color.X, t.X), Overlay(color.Y, t.Y), Overlay(color.Z, t.Z)),
            "PARTICLEBLEND_DARKEN" => Vector3.Min(color, t),
            "PARTICLEBLEND_LIGHTEN" => Vector3.Max(color, t),
            "PARTICLEBLEND_MULTIPLY" => color * t,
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
            var st = Get(s);
            var seqs = s.Particles.Floats(Field.SequenceNumber);
            for (int i = first; i < s.Particles.Count; i++)
            {
                if (weighted.Length > 0) seqs[i] = NextWeighted(s, st);
                else if (shuffle || linear)
                {
                    if (st.Next > max)
                    {
                        if (shuffle) Shuffle(s, st);
                        st.Next = min;
                    }
                    seqs[i] = GetEntry(st, st.Next);
                    st.Next++;
                }
                else seqs[i] = max >= min ? min + s.Random.NextIndex(max - min + 1) : min;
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
        readonly bool even, xyOnly;
        readonly FloatInput radius, thickness, perOrbit, speedMin, speedMax, roll, pitch, yaw;
        readonly TransformInput transform;
        sealed class State : IReusableState { public uint Orbit; public void Reset() => Orbit = 0; }

        public RingWave(Kv kv) : base(kv)
        {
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
            for (int i = first; i < b.Count; i++)
            {
                var thicknessOffset = s.Random.InUnitBall(out _) * thickness.Eval(s, i);
                float r = radius.Eval(s, i);
                var t = transform.AtTime(s, created[i]);
                st.Orbit++;
                float angle = even
                    ? st.Orbit * (PMath.Tau / Math.Max(1f, orbit == -1f ? active : orbit))
                    : st.Orbit * (s.Random.Next01() * PMath.Tau);
                var ring = Vector3.TransformNormal(new Vector3(r * MathF.Cos(angle), r * MathF.Sin(angle), 0f),
                    PMath.EulerMatrix(new Vector3(pitch.Eval(s, i), yaw.Eval(s, i), roll.Eval(s, i))));
                var p = Vector3.Transform(ring + thicknessOffset, t);
                var outward = PMath.SafeNormalize(p - t.Translation);
                float speed = s.Random.Between(speedMin.Eval(s, i), speedMax.Eval(s, i));
                var before = p - outward * (speed * s.PreviousStep);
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
            int sampleIndex = first;
            for (int i = first; i < b.Count; i++)
            {
                Vector3 vmin = localMin.Eval(s, i), vmax = localMax.Eval(s, i);
                var v = Vector3.Zero;
                if (vmin != Vector3.Zero || vmax != Vector3.Zero)
                {
                    var local = sampler.Between(s, s.SpawnIndex(sampleIndex++), vmin, vmax);
                    v = Vector3.TransformNormal(local, s.ControlPointTransformAt(cp, created[i]));
                }
                float smin = speedMin.Eval(s, i), smax = speedMax.Eval(s, i);
                if (smin != 0f || smax != 0f)
                    v += PMath.SafeNormalize(s.Random.InUnitBall(out _)) * s.Random.Between(smin, smax);
                prev[i] -= ignoreDt ? v : v * s.PreviousStep;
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
            var step = (s.ControlPoint(cp).Position - s.PreviousControlPoint(cp).Position) * (s.PreviousStep / s.FrameTime);
            if (step.LengthSquared() >= 10000f) return;
            var scaled = step * velocityScale;
            var prev = s.Particles.Vectors(Field.PositionPrevious);
            for (int i = first; i < s.Particles.Count; i++) prev[i] -= scaled;
        }
    }
}
