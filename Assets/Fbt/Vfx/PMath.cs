using System;
using System.Numerics;

namespace Fbt.Vfx
{
    public enum SetMethodKind : byte { Replace, ScaleInitial, AddInitial, ScaleCurrent, AddCurrent, RampCurrent }

    /// <summary>Shared Source 2 / VRF particle math, QAngle/Euler conversions, ground traces, CPU skinning, and thread-local scratch buffers.</summary>
    internal static class PMath
    {
        public const float FloatEpsilon = 1.1920929e-7f;
        public const float Tau = 2f * MathF.PI;

        public static float Deg(float degrees) => degrees * (MathF.PI / 180f);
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

        public static Vector3 RemapVec(Vector3 v, Vector3 min, Vector3 max, Vector3 outA, Vector3 outB) => new Vector3(
            RemapValClamped(v.X, min.X, max.X, outA.X, outB.X),
            RemapValClamped(v.Y, min.Y, max.Y, outA.Y, outB.Y),
            RemapValClamped(v.Z, min.Z, max.Z, outA.Z, outB.Z));

        public static float Hermite(float a, float outTan, float inTan, float b, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * outTan
                + (-2f * t3 + 3f * t2) * b + (t3 - t2) * inTan;
        }

        public static Vector3 Hermite(Vector3 a, Vector3 outTan, Vector3 inTan, Vector3 b, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * outTan
                + (-2f * t3 + 3f * t2) * b + (t3 - t2) * inTan;
        }

        public static float TruncateToQuarterSteps(float e) => (int)(Math.Clamp(e, -255f, 255f) * 4f) * 0.25f;
        public static float PowQuarterSteps(float v, float e) => MathF.Pow(v, TruncateToQuarterSteps(e));

        public static float RadicalInverse(int n, int basis)
        {
            float inv = 1f / basis, digit = inv, result = 0f;
            for (; n > 0; n /= basis, digit *= inv) result += (n % basis) * digit;
            return result;
        }

        public static void GrowArrayPreserve<T>(ref T[] arr, int needed)
        {
            if (arr != null && arr.Length >= needed) return;
            int cap = arr == null || arr.Length == 0 ? 64 : arr.Length * 2;
            while (cap < needed) cap *= 2;
            Array.Resize(ref arr, cap);
        }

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

        public static Vector3 SafeNormalize(Vector3 v)
        {
            float lenSq = v.LengthSquared();
            return lenSq > 1e-12f && float.IsFinite(lenSq) ? v / MathF.Sqrt(lenSq) : Vector3.Zero;
        }

        public static Vector3 SafeNormalize(Vector3 v, Vector3 fallback, float minLengthSquared = 1e-12f)
        {
            float lenSq = v.LengthSquared();
            return lenSq > minLengthSquared && float.IsFinite(lenSq) ? v / MathF.Sqrt(lenSq) : fallback;
        }

        public static float SetMethod(string method, float value, float initial, float current, float dt) => method switch
        {
            "PARTICLE_SET_SCALE_INITIAL_VALUE" => initial * value,
            "PARTICLE_SET_ADD_TO_INITIAL_VALUE" => initial + value,
            "PARTICLE_SET_SCALE_CURRENT_VALUE" => current * value,
            "PARTICLE_SET_ADD_TO_CURRENT_VALUE" => current + value,
            "PARTICLE_SET_RAMP_CURRENT_VALUE" => current + value * dt,
            _ => value,
        };

        public static Vector3 ApplyVec(string method, Vector3 value, Vector3 initial, Vector3 current, float dt) => method switch
        {
            "PARTICLE_SET_SCALE_INITIAL_VALUE" => initial * value,
            "PARTICLE_SET_ADD_TO_INITIAL_VALUE" => initial + value,
            "PARTICLE_SET_SCALE_CURRENT_VALUE" => current * value,
            "PARTICLE_SET_ADD_TO_CURRENT_VALUE" => current + value,
            "PARTICLE_SET_RAMP_CURRENT_VALUE" => current + value * dt,
            _ => value,
        };

        public static bool ReadsInitial(string method) =>
            method == "PARTICLE_SET_SCALE_INITIAL_VALUE" || method == "PARTICLE_SET_ADD_TO_INITIAL_VALUE";

        public static SetMethodKind ParseSetMethod(string method) => method switch
        {
            "PARTICLE_SET_SCALE_INITIAL_VALUE" => SetMethodKind.ScaleInitial,
            "PARTICLE_SET_ADD_TO_INITIAL_VALUE" => SetMethodKind.AddInitial,
            "PARTICLE_SET_SCALE_CURRENT_VALUE" => SetMethodKind.ScaleCurrent,
            "PARTICLE_SET_ADD_TO_CURRENT_VALUE" => SetMethodKind.AddCurrent,
            "PARTICLE_SET_RAMP_CURRENT_VALUE" => SetMethodKind.RampCurrent,
            _ => SetMethodKind.Replace,
        };

        public static float Apply(SetMethodKind method, float value, float initial, float current, float dt) => method switch
        {
            SetMethodKind.ScaleInitial => initial * value,
            SetMethodKind.AddInitial => initial + value,
            SetMethodKind.ScaleCurrent => current * value,
            SetMethodKind.AddCurrent => current + value,
            SetMethodKind.RampCurrent => current + value * dt,
            _ => value,
        };

        public static Vector3 Apply(SetMethodKind method, Vector3 value, Vector3 initial, Vector3 current, float dt) => method switch
        {
            SetMethodKind.ScaleInitial => initial * value,
            SetMethodKind.AddInitial => initial + value,
            SetMethodKind.ScaleCurrent => current * value,
            SetMethodKind.AddCurrent => current + value,
            SetMethodKind.RampCurrent => current + value * dt,
            _ => value,
        };

        public static bool ReadsInitial(SetMethodKind method) =>
            method == SetMethodKind.ScaleInitial || method == SetMethodKind.AddInitial;

        public static ulong InitialFieldMask(SetMethodKind method, Field field) =>
            ReadsInitial(method) && (uint)field < Fields.Count ? 1UL << (int)field : 0UL;

        /// <summary>VRF EntityTransformHelper.EulerAnglesToRotationMatrix (pitch, yaw, roll in degrees).</summary>
        public static Matrix4x4 EulerMatrix(Vector3 pitchYawRollDegrees)
        {
            var r = pitchYawRollDegrees * (MathF.PI / 180f);
            return Matrix4x4.CreateRotationX(r.Z) * Matrix4x4.CreateRotationY(r.X) * Matrix4x4.CreateRotationZ(r.Y);
        }

        /// <summary>VRF EntityTransformHelper.EulerAnglesToQuaternion (pitch, yaw, roll in degrees).</summary>
        public static Quaternion EulerQuaternion(Vector3 pyrDegrees)
        {
            var r = pyrDegrees * (MathF.PI / 360f);
            float sp = MathF.Sin(r.X), cp = MathF.Cos(r.X);
            float sy = MathF.Sin(r.Y), cy = MathF.Cos(r.Y);
            float sr = MathF.Sin(r.Z), cr = MathF.Cos(r.Z);
            return new Quaternion(
                sr * cp * cy - cr * sp * sy,
                cr * sp * cy + sr * cp * sy,
                cr * cp * sy - sr * sp * cy,
                cr * cp * cy + sr * sp * sy);
        }

        /// <summary>VRF EntityTransformHelper.ToEulerAngles: pitch, yaw, roll in radians, gimbal lock into yaw.</summary>
        public static Vector3 ToEulerRadians(Quaternion q)
        {
            float fx = 1f - 2f * (q.Y * q.Y + q.Z * q.Z);
            float fy = 2f * (q.X * q.Y + q.W * q.Z);
            float fz = 2f * (q.X * q.Z - q.W * q.Y);
            float xy = MathF.Sqrt(fx * fx + fy * fy);
            var a = new Vector3(MathF.Atan2(-fz, xy), 0f, 0f);
            if (xy > 0.001f)
            {
                a.Y = MathF.Atan2(fy, fx);
                a.Z = MathF.Atan2(2f * (q.Y * q.Z + q.W * q.X), 1f - 2f * (q.X * q.X + q.Y * q.Y));
            }
            else
            {
                a.Y = MathF.Atan2(-(2f * (q.X * q.Y - q.W * q.Z)), 1f - 2f * (q.X * q.X + q.Z * q.Z));
            }
            return a;
        }

        public static Vector3 ToEulerDegrees(Quaternion q) => ToEulerRadians(q) * (180f / MathF.PI);

        public static (Vector3 Angles, Vector3 Forward) Orientation(Matrix4x4 transform, Vector3 offset, bool useQuat)
        {
            var rotation = Quaternion.CreateFromRotationMatrix(transform);
            if (useQuat)
            {
                var final = rotation * EulerQuaternion(new Vector3(offset.Y, offset.Z, offset.X));
                return (ToEulerRadians(final), Vector3.Transform(Vector3.UnitX, final));
            }
            var r = (ToEulerDegrees(rotation) + offset) * (MathF.PI / 180f);
            return (r, new Vector3(MathF.Cos(r.X) * MathF.Cos(r.Y), MathF.Cos(r.X) * MathF.Sin(r.Y), -MathF.Sin(r.X)));
        }

        /// <summary>Segment vs heightfield (z = 0 fallback). Optional submerged lift handles slight slope starts.</summary>
        public static bool TraceGround(Func<float, float, float> lookup, Vector3 start, Vector3 end, out float fraction, bool liftSubmerged = false)
        {
            fraction = 1f;
            float gs = lookup != null ? lookup(start.X, start.Y) : 0f;
            float ge = lookup != null ? lookup(end.X, end.Y) : 0f;
            if (end.Z > ge) return false;
            if (start.Z <= gs)
            {
                if (!liftSubmerged) return false;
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

        // shortcut: LOS sees the ground heightfield only; use scene collision when the arena gains obstacles.
        public static float TraceLosDistance(ParticleSystem s, Vector3 start, Vector3 end, float distance, float maximum, float scale)
        {
            var ray = end - start;
            if (maximum > 0f && distance > maximum && ray.LengthSquared() > 0f)
                end = start + Vector3.Normalize(ray) * maximum;
            return TraceGround(s.GroundHeight, start, end, out float t) && t > 0f && t < 1f
                ? distance * t * scale
                : distance;
        }

        public static Vector3 GroundNormal(Func<float, float, float> lookup, float x, float y)
        {
            if (lookup == null) return Vector3.UnitZ;
            const float eps = 8f;
            float hx = lookup(x + eps, y) - lookup(x - eps, y);
            float hy = lookup(x, y + eps) - lookup(x, y - eps);
            return Vector3.Normalize(new Vector3(-hx, -hy, 2f * eps));
        }

        public static bool SkinVertex(ParticleMesh mesh, int vertex, Matrix4x4[] pose, Matrix4x4 transform, out Vector3 point, bool rigid = false)
        {
            point = Vector3.Zero;
            if (mesh == null || (uint)vertex >= (uint)mesh.Positions.Length) return false;
            if (vertex >= mesh.Weights.Length || mesh.Weights[vertex].X <= 0f)
            {
                point = Vector3.Transform(mesh.Positions[vertex], pose.Length > 0 ? pose[0] * transform : transform);
                return true;
            }
            if (vertex >= mesh.Bones.Length || mesh.InverseBindPose.Length == 0) return false;
            if (rigid)
            {
                int bone0 = PackedBones.Get(mesh.Bones[vertex], 0);
                var m0 = (uint)bone0 < (uint)pose.Length && (uint)bone0 < (uint)mesh.InverseBindPose.Length
                    ? mesh.InverseBindPose[bone0] * pose[bone0] * transform
                    : transform;
                point = Vector3.Transform(mesh.Positions[vertex], m0);
                return true;
            }
            var weights = mesh.Weights[vertex];
            ulong packed = mesh.Bones[vertex];
            var v = mesh.Positions[vertex];
            var sum = Vector3.Zero;
            for (int k = 0; k < 4; k++)
            {
                int bone = PackedBones.Get(packed, k);
                float weight = k == 0 ? weights.X : k == 1 ? weights.Y : k == 2 ? weights.Z : weights.W;
                if (weight > 0f && (uint)bone < (uint)pose.Length && (uint)bone < (uint)mesh.InverseBindPose.Length)
                    sum += Vector3.Transform(v, mesh.InverseBindPose[bone] * pose[bone]) * weight;
            }
            point = Vector3.Transform(sum, transform);
            return true;
        }

        public static void PrepareSkinPalette(ParticleMesh mesh, Matrix4x4[] pose, Matrix4x4[] palette)
        {
            int count = Math.Min(mesh.InverseBindPose.Length, Math.Min(pose.Length, palette.Length));
            for (int b = 0; b < count; b++)
                palette[b] = mesh.InverseBindPose[b] * pose[b];
        }

        public static bool SkinVertexPalette(ParticleMesh mesh, int vertex, Matrix4x4[] pose, Matrix4x4[] palette, int paletteCount,
            Matrix4x4 transform, out Vector3 point, bool rigid = false)
        {
            point = Vector3.Zero;
            if (mesh == null || (uint)vertex >= (uint)mesh.Positions.Length) return false;
            if (vertex >= mesh.Weights.Length || mesh.Weights[vertex].X <= 0f)
            {
                point = Vector3.Transform(mesh.Positions[vertex], pose.Length > 0 ? pose[0] * transform : transform);
                return true;
            }
            if (vertex >= mesh.Bones.Length || mesh.InverseBindPose.Length == 0) return false;
            if (rigid)
            {
                int bone0 = PackedBones.Get(mesh.Bones[vertex], 0);
                var m0 = (uint)bone0 < (uint)paletteCount ? palette[bone0] * transform : transform;
                point = Vector3.Transform(mesh.Positions[vertex], m0);
                return true;
            }
            var weights = mesh.Weights[vertex];
            ulong packed = mesh.Bones[vertex];
            var v = mesh.Positions[vertex];
            var sum = Vector3.Zero;
            for (int k = 0; k < 4; k++)
            {
                int bone = PackedBones.Get(packed, k);
                float weight = k == 0 ? weights.X : k == 1 ? weights.Y : k == 2 ? weights.Z : weights.W;
                if (weight > 0f && (uint)bone < (uint)paletteCount)
                    sum += Vector3.Transform(v, palette[bone]) * weight;
            }
            point = Vector3.Transform(sum, transform);
            return true;
        }

        [ThreadStatic] static float[] floatScratch;
        [ThreadStatic] static int[] intScratch;
        [ThreadStatic] static Vector3[] vecScratch;

        public static float[] FloatScratch(int needed)
        {
            if (floatScratch == null || floatScratch.Length < needed) floatScratch = new float[NextCap(floatScratch?.Length ?? 0, needed)];
            return floatScratch;
        }

        public static int[] IntScratch(int needed)
        {
            if (intScratch == null || intScratch.Length < needed) intScratch = new int[NextCap(intScratch?.Length ?? 0, needed)];
            return intScratch;
        }

        public static Vector3[] VecScratch(int needed)
        {
            if (vecScratch == null || vecScratch.Length < needed) vecScratch = new Vector3[NextCap(vecScratch?.Length ?? 0, needed)];
            return vecScratch;
        }

        static int NextCap(int cur, int needed)
        {
            int cap = Math.Max(cur, 64);
            while (cap < needed) cap *= 2;
            return cap;
        }
    }
}
