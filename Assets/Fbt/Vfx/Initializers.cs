using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    // Initializers, ported from Source2Viewer (ValveResourceFormat/Particles/Initializers, MIT) file by
    // file. VRF splits long batches into SIMD blocks with their own random streams; one path is
    // ported (the per-particle one), which changes only which random numbers are drawn.

    static class Init
    {
        public static Vector3 SafeNormalize(Vector3 v) => v.LengthSquared() > 1e-12f ? Vector3.Normalize(v) : Vector3.Zero;

        /// <summary>VRF EntityTransformHelper.EulerAnglesToRotationMatrix (pitch, yaw, roll in degrees).</summary>
        public static Matrix4x4 Euler(Vector3 pitchYawRoll)
        {
            var r = pitchYawRoll * (MathF.PI / 180f);
            return Matrix4x4.CreateRotationX(r.Z) * Matrix4x4.CreateRotationY(r.X) * Matrix4x4.CreateRotationZ(r.Y);
        }

        /// <summary>
        /// VRF TransformOrientationMath.Compute: a transform's rotation (+ offset in degrees: pitch, yaw, roll
        /// = X, Y, Z added to the angles, or Y, Z, X composed as a quaternion) as radians and forward.
        /// </summary>
        public static (Vector3 Angles, Vector3 Forward) Orientation(Matrix4x4 transform, Vector3 offset, bool useQuat)
        {
            var rotation = Quaternion.CreateFromRotationMatrix(transform);
            if (useQuat)
            {
                var final = rotation * EulerQuaternion(new Vector3(offset.Y, offset.Z, offset.X));
                return (ToEulerAngles(final) * (MathF.PI / 180f), Vector3.Transform(Vector3.UnitX, final));
            }
            var angles = ToEulerAngles(rotation) + offset;
            var r = angles * (MathF.PI / 180f);
            return (r, new Vector3(MathF.Cos(r.X) * MathF.Cos(r.Y), MathF.Cos(r.X) * MathF.Sin(r.Y), -MathF.Sin(r.X)));
        }

        /// <summary>VRF EntityTransformHelper.EulerAnglesToQuaternion (degrees).</summary>
        public static Quaternion EulerQuaternion(Vector3 pyr)
        {
            float sp = MathF.Sin(pyr.X * MathF.PI / 360f), cp = MathF.Cos(pyr.X * MathF.PI / 360f);
            float sy = MathF.Sin(pyr.Y * MathF.PI / 360f), cy = MathF.Cos(pyr.Y * MathF.PI / 360f);
            float sr = MathF.Sin(pyr.Z * MathF.PI / 360f), cr = MathF.Cos(pyr.Z * MathF.PI / 360f);
            return new Quaternion(sr * cp * cy - cr * sp * sy, cr * sp * cy + sr * cp * sy, cr * cp * sy - sr * sp * cy, cr * cp * cy + sr * sp * sy);
        }

        /// <summary>VRF EntityTransformHelper.ToEulerAngles: pitch, yaw, roll in degrees, gimbal lock into yaw.</summary>
        internal static Vector3 ToEulerAngles(Quaternion q)
        {
            float fx = 1 - 2 * (q.Y * q.Y + q.Z * q.Z), fy = 2 * (q.X * q.Y + q.W * q.Z), fz = 2 * (q.X * q.Z - q.W * q.Y);
            float xy = MathF.Sqrt(fx * fx + fy * fy);
            var a = new Vector3(MathF.Atan2(-fz, xy), 0f, 0f);
            if (xy > 0.001f)
            {
                a.Y = MathF.Atan2(fy, fx);
                a.Z = MathF.Atan2(2 * (q.Y * q.Z + q.W * q.X), 1 - 2 * (q.X * q.X + q.Y * q.Y));
            }
            else a.Y = MathF.Atan2(-(2 * (q.X * q.Y - q.W * q.Z)), 1 - 2 * (q.X * q.X + q.Z * q.Z));
            return a * (180f / MathF.PI);
        }

        /// <summary>VRF ParticleFieldExtensions.ApplySetMethod (initializers: initial and current are the same value).</summary>
        public static float Set(string method, float value, float initial, float current, float dt) => method switch
        {
            "PARTICLE_SET_SCALE_INITIAL_VALUE" => value * initial,
            "PARTICLE_SET_ADD_TO_INITIAL_VALUE" => value + initial,
            "PARTICLE_SET_SCALE_CURRENT_VALUE" => value * current,
            "PARTICLE_SET_ADD_TO_CURRENT_VALUE" => value + current,
            "PARTICLE_SET_RAMP_CURRENT_VALUE" => current + value * dt,
            _ => value,
        };

        /// <summary>VRF RangeSampler: per-component random, or an evenly distributed (Halton) sequence.</summary>
        public sealed class RangeSampler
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
                if (!even) return new Vector3(s.Random.Between(min.X, max.X), s.Random.Between(min.Y, max.Y), s.Random.Between(min.Z, max.Z));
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
    }

    sealed class CreateWithinSphereTransform : Initializer
    {
        readonly TransformInput transform;
        readonly FloatInput radiusMin, radiusMax, speedMin, speedMax;
        readonly VectorInput localSpeedMin, localSpeedMax, distanceBias;
        readonly float speedRandExp;
        readonly Vector3 biasAbs;
        readonly bool localCoords;
        readonly Field output, velocity;
        // Created by ChatGPT/Codex: legacy sphere fields are upgraded as in VRF's vpcf26/49/61 steps.
        readonly bool legacy;
        readonly int scaleCp = -1;
        internal int ScaleControlPoint => scaleCp;

        public CreateWithinSphereTransform(Kv kv, bool legacy = false) : base(kv)
        {
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            // Created by ChatGPT/Codex.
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
            for (int i = first; i < b.Count; i++)
            {
                var random = s.Random.InUnitBall(out float radiusFraction);
                if (biasAbs.X != 0f) random.X = MathF.Abs(random.X);
                if (biasAbs.Y != 0f) random.Y = MathF.Abs(random.Y);
                if (biasAbs.Z != 0f) random.Z = MathF.Abs(random.Z);
                var bias = distanceBias.Eval(s, i);
                var direction = Init.SafeNormalize(random * bias);
                var t = transform.AtTime(s, created[i]);
                if (localCoords && (bias != Vector3.One || biasAbs != Vector3.Zero)) direction = Vector3.TransformNormal(direction, t);
                // Created by ChatGPT/Codex: the old scale CP independently scales radius, speed and local velocity.
                var scale = scaleCp >= 0 ? s.ControlPoint(scaleCp).Position : Vector3.One;
                float distance = Functions.Lerp(radiusMin.Eval(s, i), radiusMax.Eval(s, i), radiusFraction) * scale.X;
                var world = t.Translation + direction * distance;
                if (outputs != null) outputs[i] = world;
                if (!writesVelocity) continue;

                float u = s.Random.Next01();
                float exp = u > 0f || speedRandExp >= 0f ? MathF.Pow(u, speedRandExp) : 1f;
                float speed = Functions.Lerp(speedMin.Eval(s, i), speedMax.Eval(s, i), exp) * scale.Y;
                Vector3 lmin = localSpeedMin.Eval(s, i), lmax = localSpeedMax.Eval(s, i);
                var local = new Vector3(s.Random.Between(lmin.X, lmax.X), s.Random.Between(lmin.Y, lmax.Y), s.Random.Between(lmin.Z, lmax.Z));
                // Created by ChatGPT/Codex: vpcf62 reverses the old local Y convention (applies to vpcf <= 61).
                local *= scale.Z;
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
        readonly Init.RangeSampler sampler;

        public PositionOffset(Kv kv) : base(kv)
        {
            min = kv.VectorInput("m_OffsetMin", Vector3.Zero);
            max = kv.VectorInput("m_OffsetMax", Vector3.Zero);
            // Created by ChatGPT/Codex: vpcf49's CP becomes the fallback transform (VRF vpcf49→50).
            transform = kv.TransformInput("m_TransformInput", TransformInput.ControlPoint(Math.Max(0, kv.Int("m_nControlPointNumber")), true));
            localCoords = kv.Bool("m_bLocalCoords");
            proportional = kv.Bool("m_bProportional");
            sampler = new Init.RangeSampler(kv);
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
                    vs[i].X = Functions.Lerp(current, Init.Set(method, value.Eval(s, i), current, current, s.FrameTime), strength.Eval(s, i));
                }
                return;
            }
            if (!Fields.IsScalar(output)) return;
            // Angles are authored in degrees; the scaling methods take a unitless multiplier.
            bool angle = Fields.IsAngle(output) && method != "PARTICLE_SET_SCALE_INITIAL_VALUE" && method != "PARTICLE_SET_SCALE_CURRENT_VALUE";
            var o = b.Floats(output);
            for (int i = first; i < b.Count; i++)
            {
                float v = value.Eval(s, i);
                if (angle) v = Functions.Deg(v);
                float current = o[i];
                float result = Functions.Lerp(current, Init.Set(method, v, current, current, s.FrameTime), strength.Eval(s, i));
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
                var v = Functions.ApplyVec(method, value.Eval(s, i), current, current, s.FrameTime);
                if (normalize) v = Init.SafeNormalize(v);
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
            // VRF LightTint with VRF's unlit ambient (white): the light in bytes, clamped to the tint range.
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

        /// <summary>VRF ParticleColorBlendMode.Blend.</summary>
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
        sealed class State { public bool Init; public int Next, WeightedCursor; public readonly int[] Table = new int[TableSize]; }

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

    sealed class RingWave : Initializer
    {
        readonly bool even, xyOnly;
        readonly FloatInput radius, thickness, perOrbit, speedMin, speedMax, roll, pitch, yaw;
        readonly TransformInput transform;
        sealed class State { public uint Orbit; }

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
                    ? st.Orbit * (2f * MathF.PI / Math.Max(1f, orbit == -1f ? active : orbit))
                    : st.Orbit * (s.Random.Next01() * 2f * MathF.PI);
                var ring = Vector3.TransformNormal(new Vector3(r * MathF.Cos(angle), r * MathF.Sin(angle), 0f),
                    Init.Euler(new Vector3(pitch.Eval(s, i), yaw.Eval(s, i), roll.Eval(s, i))));
                var p = Vector3.Transform(ring + thicknessOffset, t);
                // Speed pushes outward along the line from the transform to where the particle landed.
                var outward = Init.SafeNormalize(p - t.Translation);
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
        readonly Init.RangeSampler sampler;

        public VelocityRandom(Kv kv) : base(kv)
        {
            localMin = kv.VectorInput("m_LocalCoordinateSystemSpeedMin", Vector3.Zero);
            localMax = kv.VectorInput("m_LocalCoordinateSystemSpeedMax", Vector3.Zero);
            speedMin = kv.FloatInput("m_fSpeedMin", 0f);
            speedMax = kv.FloatInput("m_fSpeedMax", 0f);
            cp = Math.Clamp(kv.Int("m_nControlPointNumber"), 0, ParticleSystem.MaxControlPoints - 1);
            ignoreDt = kv.Bool("m_bIgnoreDT");
            sampler = new Init.RangeSampler(kv);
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
                    v += Init.SafeNormalize(s.Random.InUnitBall(out _)) * s.Random.Between(smin, smax);
                prev[i] -= ignoreDt ? v : v * s.PreviousStep;
            }
        }
    }
}
