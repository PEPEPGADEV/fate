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

                float speed = Functions.Lerp(speedMin.Eval(s, i), speedMax.Eval(s, i), MathF.Pow(s.Random.Next01(), speedRandExp)) * scale.Y;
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
                else seqs[i] = min + s.Random.NextIndex(max - min + 1);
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
            transform = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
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

    /// <summary>VRF PositionPlaceOnGround, tracing against the arena's ground plane z = 0 (the only geometry).</summary>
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

        /// <summary>A ray against z = 0, hit only when it starts above and crosses it.</summary>
        static bool TraceGround(Vector3 start, Vector3 end, out float fraction)
        {
            fraction = 1f;
            if (start.Z <= 0f || end.Z > 0f) return false;
            fraction = start.Z / (start.Z - end.Z);
            return true;
        }

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            if (!Fields.IsVector(attribute)) return;
            var direction = Init.SafeNormalize(traceDir.Eval(s, first));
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
                bool hit = TraceGround(start, end, out float fraction);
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
            // Created by ChatGPT/Codex: legacy local velocity uses CP0 orientation, as an explicit transform does.
            transform = kv.TransformInput("m_TransformInput", kv.Bool("m_bLocalSpace") ? TransformInput.Cp0 : TransformInput.Identity);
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
            scaleCp = Math.Clamp(kv.Int("m_nScaleControlPoint", -1), -1, ParticleSystem.MaxControlPoints);
            scaleCpField = Math.Clamp(kv.Int("m_nScaleControlPointField"), -1, 2);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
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
        readonly bool useParticleCount;
        sealed class SpiralState { public int Index; public float Azimuth; public float Height = 1f; }

        public CreateSpiralSphere(Kv kv) : base(kv)
        {
            transform = kv.Has("m_TransformInput")
                ? kv.TransformInput("m_TransformInput", TransformInput.Cp0)
                : kv.TransformInput("m_nControlPointNumber", TransformInput.Cp0);
            density = kv.Has("m_flDensity")
                ? kv.FloatInput("m_flDensity", 0f)
                : kv.FloatInput("m_nDensity", 0f);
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
            var created = b.Floats(Field.CreationTime);
            var pos = b.Vectors(Field.Position);
            var prev = b.Vectors(Field.PositionPrevious);
            bool writePrev = (WrittenFields & Mask(Field.PositionPrevious)) != 0;

            for (int i = first; i < b.Count; i++)
            {
                float pointCount = density.Eval(s, i) * densityScale;
                float heightStep = 2f / MathF.Max(1f, pointCount);
                if (st.Index > pointCount || st.Index == 0)
                {
                    st.Index = 0;
                    st.Azimuth = 0f;
                    st.Height = 1f - heightStep * 0.5f;
                }

                var xform = transform.AtTime(s, created[i]);
                float ring = MathF.Sqrt(MathF.Max(0f, 1f - st.Height * st.Height));
                var local = new Vector3(MathF.Cos(st.Azimuth) * ring, MathF.Sin(st.Azimuth) * ring, st.Height) * initialRadius.Eval(s, i);
                var position = Vector3.Transform(local, xform);
                float speed = s.Random.Between(initialSpeedMin.Eval(s, i), initialSpeedMax.Eval(s, i));
                var direction = Init.SafeNormalize(position - xform.Translation);

                pos[i] = position;
                if (writePrev) prev[i] = position - direction * (speed * s.PreviousStep);

                st.Height -= heightStep;
                st.Azimuth += GoldenAngle;
                st.Index++;
            }
        }
    }
}
