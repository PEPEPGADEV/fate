using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    public sealed class ParticleModelGeometry
    {
        public Vector3 BoundsMin, BoundsMax;
        public Matrix4x4[] BindPose = Array.Empty<Matrix4x4>();
        public readonly Dictionary<string, ModelHitbox[]> HitboxSets = new Dictionary<string, ModelHitbox[]>(StringComparer.OrdinalIgnoreCase);
        public ParticleMesh[] Meshes = Array.Empty<ParticleMesh>();
        ParticleMesh[] cachedMeshes;
        int cachedTriangleCount = -1;
        public int TriangleCount
        {
            get
            {
                if (cachedTriangleCount >= 0 && ReferenceEquals(cachedMeshes, Meshes)) return cachedTriangleCount;
                int count = 0;
                var m = Meshes;
                for (int i = 0; i < m.Length; i++) count += m[i].Triangles.Length / 3;
                cachedMeshes = m;
                return cachedTriangleCount = count;
            }
        }
        public void Triangle(int index, out ParticleMesh mesh, out int first) =>
            TriangleWithMeshIndex(index, out mesh, out first);

        internal int TriangleWithMeshIndex(int index, out ParticleMesh mesh, out int first)
        {
            var m = Meshes;
            for (int i = 0; i < m.Length; i++)
            {
                var candidate = m[i];
                int count = candidate.Triangles.Length / 3;
                if (index < count) { mesh = candidate; first = index * 3; return i; }
                index -= count;
            }
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    internal sealed class SkinPoseCache
    {
        public float PoseTime = float.NaN;
        public IParticleModelObject Object;
        public IParticleModel Model;
        public Matrix4x4[] Pose = Array.Empty<Matrix4x4>();
        Matrix4x4[][] palettes = Array.Empty<Matrix4x4[]>();
        int[] paletteCounts = Array.Empty<int>();

        public void Reset()
        {
            PoseTime = float.NaN;
            Object = null;
            Model = null;
            Array.Clear(paletteCounts, 0, paletteCounts.Length);
        }

        public void Refresh(float age, IParticleModelObject obj, IParticleModel model, ParticleModelGeometry geom)
        {
            if (PoseTime == age && Object == obj && Model == model) return;
            PoseTime = age;
            Object = obj;
            Model = model;
            if (Pose.Length != geom.BindPose.Length) Pose = new Matrix4x4[geom.BindPose.Length];
            if (obj != null) obj.GetBonePose(Pose);
            else Array.Copy(geom.BindPose, Pose, Pose.Length);
            Array.Clear(paletteCounts, 0, paletteCounts.Length);
        }

        public Matrix4x4[] GetPalette(int meshIndex, ParticleMesh mesh, out int count)
        {
            if (paletteCounts.Length <= meshIndex)
            {
                int n = meshIndex + 1;
                Array.Resize(ref palettes, n);
                Array.Resize(ref paletteCounts, n);
            }
            count = paletteCounts[meshIndex] - 1;
            if (count >= 0) return palettes[meshIndex];
            count = Math.Min(mesh.InverseBindPose.Length, Pose.Length);
            var p = palettes[meshIndex];
            if (p == null || p.Length < count) palettes[meshIndex] = p = new Matrix4x4[count];
            PMath.PrepareSkinPalette(mesh, Pose, p);
            paletteCounts[meshIndex] = count + 1;
            return p;
        }
    }

    public readonly struct ModelHitbox
    {
        public readonly int Bone;
        public readonly Vector3 Min, Max;
        public ModelHitbox(int bone, Vector3 min, Vector3 max) { Bone = bone; Min = min; Max = max; }
    }

    public sealed class ParticleMesh
    {
        public Vector3[] Positions = Array.Empty<Vector3>();
        public int[] Triangles = Array.Empty<int>();
        public ulong[] Bones = Array.Empty<ulong>();
        public Vector4[] Weights = Array.Empty<Vector4>();
        public Matrix4x4[] InverseBindPose = Array.Empty<Matrix4x4>();
    }

    public static class PackedBones
    {
        public const int None = 0xffff;
        public static int Get(ulong bones, int slot) => (int)((bones >> (16 * slot)) & None);
        public static ulong Pack(int bone, int slot) => (ulong)(ushort)bone << (16 * slot);
    }

    readonly struct ParticleHitbox
    {
        public readonly Vector3 Min, Max, Position;
        readonly Vector3 axisX, axisY, axisZ;
        public readonly float Scale, Volume;
        public ParticleHitbox(Matrix4x4 transform, Vector3 min, Vector3 max, float volume)
        {
            Min = min; Max = max; Volume = volume; Position = transform.Translation;
            var x = new Vector3(transform.M11, transform.M12, transform.M13);
            var y = new Vector3(transform.M21, transform.M22, transform.M23);
            var z = new Vector3(transform.M31, transform.M32, transform.M33);
            float lx = x.Length(), ly = y.Length(), lz = z.Length();
            Scale = MathF.Max(lx, MathF.Max(ly, lz));
            axisX = lx > 0f ? x / lx : Vector3.Zero;
            axisY = ly > 0f ? y / ly : Vector3.Zero;
            axisZ = lz > 0f ? z / lz : Vector3.Zero;
        }
        public Vector3 PointAt(Vector3 fraction)
        {
            if (Scale <= 0f) return Position;
            var local = Min + (Max - Min) * fraction;
            return Position + (axisX * local.X + axisY * local.Y + axisZ * local.Z) * Scale;
        }
        public Quaternion GetRotation()
        {
            if (Scale <= 0f) return Quaternion.Identity;
            var rotation = new Matrix4x4(
                axisX.X, axisX.Y, axisX.Z, 0f,
                axisY.X, axisY.Y, axisY.Z, 0f,
                axisZ.X, axisZ.Y, axisZ.Z, 0f,
                0f, 0f, 0f, 1f);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rotation));
        }
    }

    // Shared per control point: the first function at an age chooses the set, as HitBoxCache does in VRF.
    sealed class ModelHitboxCache : IReusableState
    {
        public ParticleHitbox[] Current = Array.Empty<ParticleHitbox>(), Previous = Array.Empty<ParticleHitbox>();
        public int Count, PreviousCount, RestartGeneration;
        public float Time = -1f, PreviousTime = -1f, TotalVolume;
        Matrix4x4[] pose = Array.Empty<Matrix4x4>();
        public bool Stable => Count > 0 && Count == PreviousCount;
        public void Reset() { Count = PreviousCount = RestartGeneration = 0; Time = PreviousTime = -1f; TotalVolume = 0f; }

        public static ModelHitboxCache Refresh(ParticleSystem s, int cp, string set, bool bones, bool volumes = false)
        {
            if ((uint)cp >= ParticleSystem.MaxControlPoints) return null;
            ref readonly var control = ref s.ControlPointRef(cp);
            if (control.Model == null && control.ModelObject == null) return null;
            var cache = s.GetOrCreateHitboxCache(cp);
            if (cache.Time != s.Age || cache.RestartGeneration != s.RestartGeneration) cache.Update(s, cp, set, bones, volumes);
            return cache;
        }

        void Update(ParticleSystem s, int index, string set, bool bones, bool volumes)
        {
            if (RestartGeneration != s.RestartGeneration) { RestartGeneration = s.RestartGeneration; Count = 0; Time = -1f; }
            PreviousCount = Count; PreviousTime = Time; Time = s.Age; Count = 0; TotalVolume = 0f;
            (Current, Previous) = (Previous, Current);
            ref readonly var cp = ref s.ControlPointRef(index);
            var model = cp.ModelObject?.Model ?? cp.Model;
            var geometry = model?.Geometry;
            var transform = cp.ModelObject?.Transform ?? cp.Transform;
            if (geometry != null)
            {
                if (pose.Length != geometry.BindPose.Length) pose = new Matrix4x4[geometry.BindPose.Length];
                if (cp.ModelObject != null) cp.ModelObject.GetBonePose(pose); else Array.Copy(geometry.BindPose, pose, pose.Length);
                if (bones)
                {
                    Ensure(Math.Max(1, pose.Length));
                    if (pose.Length == 0) Current[Count++] = new ParticleHitbox(transform, new Vector3(-8f), new Vector3(8f), 1f);
                    else foreach (var bone in pose) Current[Count++] = new ParticleHitbox(bone * transform, new Vector3(-8f), new Vector3(8f), 1f);
                    TotalVolume = Count;
                    return;
                }
                if (!geometry.HitboxSets.TryGetValue(set, out var boxes)) geometry.HitboxSets.TryGetValue("default", out boxes);
                if (boxes != null)
                {
                    Ensure(boxes.Length);
                    foreach (var box in boxes)
                    {
                        float volume = volumes ? Volume(box.Max - box.Min) : 1f;
                        var world = (uint)box.Bone < pose.Length ? pose[box.Bone] * transform : transform;
                        Current[Count++] = new ParticleHitbox(world, box.Min, box.Max, volume); TotalVolume += volume;
                    }
                }
            }
            if (bones || Count != 0 || !s.Definition.HitboxesFallBackToRenderBounds) return;
            Ensure(1);
            var min = geometry?.BoundsMin ?? Vector3.Zero; var max = geometry?.BoundsMax ?? Vector3.Zero;
            float weight = volumes ? Volume(max - min) : 1f;
            Current[Count++] = new ParticleHitbox(model != null ? transform : Matrix4x4.Identity, min, max, weight); TotalVolume = weight;
        }
        void Ensure(int count) { if (Current.Length < count) Array.Resize(ref Current, count); }
        static float Volume(Vector3 size) => size.X * size.Y * size.Z;

        public (Vector3 Position, Vector3 Fraction, int Index) RandomPoint(ParticleSystem s, Vector3 origin, int tries, int desired,
            Vector3 scale, Vector3 bias, float shell, bool even, bool volumes, ref int halton)
        {
            if (Count == 0) return (origin, Vector3.Zero, 0);
            var low = new Vector3(0.5f) - scale * 0.5f; var high = new Vector3(0.5f) + scale * 0.5f;
            if (Math.Abs(bias.X) >= 1e-4f || Math.Abs(bias.Y) >= 1e-4f || Math.Abs(bias.Z) >= 1e-4f) tries = Math.Max(tries, 5);
            int first = desired >= 0 ? Math.Min(desired, Count - 1) : 0, range = desired >= 0 ? 1 : Count;
            float best = -1e20f;
            var result = (Position: origin, Fraction: Vector3.Zero, Index: 0);
            for (int candidate = 0; candidate <= Math.Max(tries, 0); candidate++)
            {
                int index = Math.Min(first + (int)(range * s.Random.Next01()), Count - 1);
                if (volumes)
                {
                    float left = s.Random.Next01() * TotalVolume; index = Count - 1;
                    for (int j = 0; j < Count; j++) { left -= Current[j].Volume; if (left <= 0f) { index = j; break; } }
                }
                Vector3 fraction;
                if (even)
                {
                    int sample = (s.Random.Seed + halton++) & int.MaxValue;
                    var h = new Vector3(RadicalInverse(sample, 2), RadicalInverse(sample, 3), RadicalInverse(sample, 5));
                    fraction = low + (high - low) * h;
                }
                else fraction = low + (high - low) * new Vector3(s.Random.NextSeededTwice(), s.Random.NextSeededTwice(), s.Random.NextSeededTwice());
                if (shell != 1f)
                {
                    int axis = Math.Min((int)(s.Random.Next01() * 3f), 2);
                    float sign = (int)(s.Random.Next01() * 2f) == 1 ? 1f : -1f;
                    float value = Component(scale, axis) * shell * 0.5f * s.Random.Next01() * sign + Component(sign >= 0f ? low : high, axis);
                    if (axis == 0) fraction.X = value; else if (axis == 1) fraction.Y = value; else fraction.Z = value;
                }
                var position = Current[index].PointAt(fraction);
                float score = tries > 1 ? Vector3.Dot(position - origin, bias) + s.Random.Next01() * 72f : float.MaxValue;
                if (score > best) { best = score; result = (position, fraction, index); }
            }
            return result;
        }
        public Vector3? Velocity(int index) => (uint)index < Count && (uint)index < PreviousCount && PreviousTime != -1f && Time > PreviousTime
            ? (Current[index].Position - Previous[index].Position) / (Time - PreviousTime) : (Vector3?)null;
        static float Component(Vector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;
        static float RadicalInverse(int value, int basis)
        {
            float inv = 1f / basis, digit = inv, result = 0f;
            while (value > 0) { result += (value % basis) * digit; value /= basis; digit *= inv; }
            return result;
        }
    }
}
