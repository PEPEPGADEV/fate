using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>Particle attributes, numbered as Source 2 numbers them in .vpcf (VRF ParticleField).</summary>
    public enum Field
    {
        Position, LifeDuration, PositionPrevious, Radius, Roll, RollSpeed, Color, Alpha, CreationTime,
        SequenceNumber, TrailLength, ParticleId, Yaw, SecondSequenceNumber, HitboxIndex, HitboxOffsetPosition,
        AlphaAlternate, ScratchVector, ScratchFloat, NoneDisabled, Pitch, Normal, GlowRgb, GlowAlpha,
        SceneObjectPointer, ModelHelperPointer, ScratchFloat1, ScratchFloat2, SceneObjectPointer2,
        RefCountedPointer, ScratchVector2, BoneIndices, BoneWeights, ParentParticleIndex, ForceScale,
        ModelHelperPointer2, ModelHelperPointer3, ModelHelperPointer4, ManualAnimationFrame,
        ShaderExtraData1, ShaderExtraData2, BoxMins, BoxMaxs, BoxAngles, BoxFlags, UserEventStates,
        ParentParticleId, RopeSegmentId, RopeSegmentData,
    }

    public static class Fields
    {
        public const int Count = (int)Field.RopeSegmentData + 1;

        /// <summary>VRF ParticleBuffer.VectorFields.</summary>
        public static bool IsVector(Field f) => f switch
        {
            Field.Position or Field.PositionPrevious or Field.Color or Field.HitboxOffsetPosition or Field.ScratchVector
                or Field.Normal or Field.GlowRgb or Field.ScratchVector2 or Field.BoneWeights or Field.BoxMins
                or Field.BoxMaxs or Field.BoxAngles or Field.RopeSegmentData => true,
            _ => false,
        };

        /// <summary>Float or integer attributes (VRF ScalarFields); pointers and packed bone indices are separate.</summary>
        public static bool IsScalar(Field f) => (uint)f < Count && !IsVector(f) && f switch
        {
            Field.NoneDisabled or Field.SceneObjectPointer or Field.ModelHelperPointer or Field.SceneObjectPointer2
                or Field.RefCountedPointer or Field.BoneIndices or Field.ModelHelperPointer2 or Field.ModelHelperPointer3
                or Field.ModelHelperPointer4 => false,
            _ => true,
        };

        /// <summary>Authored in degrees, stored in radians.</summary>
        public static bool IsAngle(Field f) => f == Field.Roll || f == Field.RollSpeed || f == Field.Yaw || f == Field.Pitch;

        public static bool IsAlpha(Field f) => f == Field.Alpha || f == Field.AlphaAlternate;

        /// <summary>VRF IntegerFields: stored whole (kept as floats here).</summary>
        public static bool IsInteger(Field f) => f == Field.ParticleId || f == Field.HitboxIndex || f == Field.ParentParticleIndex
            || f == Field.BoxFlags || f == Field.UserEventStates || f == Field.ParentParticleId || f == Field.RopeSegmentId;

        /// <summary>The range the set operators hold a written value inside (VRF SetFloatRange).</summary>
        public static float ClampSet(Field f, float v) => f switch
        {
            Field.Alpha or Field.AlphaAlternate => Math.Clamp(v, 0f, 1f),
            Field.Radius or Field.TrailLength => Math.Max(0f, v),
            _ => v,
        };
    }

    /// <summary>
    /// Live particles of one system: every attribute as an array, plus a copy of each particle's
    /// state when its initializers finished (operators that scale "the initial value" read it).
    /// </summary>
    public sealed class ParticleBuffer
    {
        public readonly int Capacity;
        public int Count { get; private set; }

        int allocated;
        readonly float[][] floats = new float[Fields.Count][];
        readonly Vector3[][] vectors = new Vector3[Fields.Count][];
        readonly float[][] initialFloats = new float[Fields.Count][];
        readonly Vector3[][] initialVectors = new Vector3[Fields.Count][];
        readonly int[] activeFloats = new int[Fields.Count];
        readonly int[] activeVectors = new int[Fields.Count];
        readonly int[] activeInitialFloats = new int[Fields.Count];
        readonly int[] activeInitialVectors = new int[Fields.Count];
        int activeFloatCount, activeVectorCount, activeInitialFloatCount, activeInitialVectorCount;
        ulong trackedInitialMask = ~0UL;
        internal void SetTrackedInitialMask(ulong mask) => trackedInitialMask = mask;
        readonly List<int> kills = new List<int>();
        // Four 16-bit bone indices cannot be stored losslessly in a 32-bit float.
        ulong[] boneIndices, initialBoneIndices;
        public ulong[] BoneIndices => boneIndices ?? (boneIndices = NewBoneIndices());
        public ulong[] InitialBoneIndices => initialBoneIndices ?? (initialBoneIndices = NewBoneIndices());
        ulong[] NewBoneIndices() { EnsureAllocated(); var values = new ulong[allocated]; Array.Fill(values, ulong.MaxValue); return values; }

        /// <summary>Values a new particle starts with (the system's m_flConstant* fields).</summary>
        public readonly float[] ConstantFloats = new float[Fields.Count];
        public readonly Vector3[] ConstantVectors = new Vector3[Fields.Count];

        public ParticleBuffer(int capacity)
        {
            Capacity = Math.Max(1, capacity);
        }

        void EnsureAllocated()
        {
            if (allocated == 0) allocated = Math.Min(Capacity, 16);
        }

        void Grow()
        {
            int old = allocated;
            int next = Math.Min(Capacity, Math.Max(old * 2, 16));
            allocated = next;
            for (int a = 0; a < activeFloatCount; a++)
            {
                int f = activeFloats[a];
                Array.Resize(ref floats[f], next);
                float c = ConstantFloats[f];
                if (c != 0f) Array.Fill(floats[f], c, old, next - old);
            }
            for (int a = 0; a < activeInitialFloatCount; a++)
            {
                int f = activeInitialFloats[a];
                Array.Resize(ref initialFloats[f], next);
                float c = ConstantFloats[f];
                if (c != 0f) Array.Fill(initialFloats[f], c, old, next - old);
            }
            for (int a = 0; a < activeVectorCount; a++)
            {
                int f = activeVectors[a];
                Array.Resize(ref vectors[f], next);
                var c = ConstantVectors[f];
                if (c != Vector3.Zero) Array.Fill(vectors[f], c, old, next - old);
            }
            for (int a = 0; a < activeInitialVectorCount; a++)
            {
                int f = activeInitialVectors[a];
                Array.Resize(ref initialVectors[f], next);
                var c = ConstantVectors[f];
                if (c != Vector3.Zero) Array.Fill(initialVectors[f], c, old, next - old);
            }
            if (boneIndices != null) { Array.Resize(ref boneIndices, next); Array.Fill(boneIndices, ulong.MaxValue, old, next - old); }
            if (initialBoneIndices != null) { Array.Resize(ref initialBoneIndices, next); Array.Fill(initialBoneIndices, ulong.MaxValue, old, next - old); }
            for (int c = 0; c < columns.Count; c++)
            {
                var (values, initial) = columns[c];
                Array.Resize(ref values, next);
                if (initial != 0f) Array.Fill(values, initial, old, next - old);
                columns[c] = (values, initial);
            }
        }

        readonly List<(float[] values, float initial)> columns = new List<(float[], float)>();
        readonly List<float[]> columnPool = new List<float[]>();

        /// <summary>
        /// A per-particle column owned by a function (VRF ParticleCollection.Handles): moved with its
        /// particle, <paramref name="initial"/> for new particles and for those alive when it is added.
        /// </summary>
        public int AddColumn(float initial)
        {
            EnsureAllocated();
            float[] values;
            int poolLast = columnPool.Count - 1;
            if (poolLast >= 0)
            {
                values = columnPool[poolLast];
                columnPool.RemoveAt(poolLast);
                if (values.Length != allocated) Array.Resize(ref values, allocated);
                Array.Fill(values, initial);
            }
            else
            {
                values = new float[allocated];
                if (initial != 0f) Array.Fill(values, initial);
            }
            columns.Add((values, initial));
            return columns.Count - 1;
        }

        public float[] Column(int index) => columns[index].values;

        public bool HasField(Field f) => floats[(int)f] != null || vectors[(int)f] != null;
        public bool HasInitialField(Field f) => initialFloats[(int)f] != null || initialVectors[(int)f] != null;
        public float[] TryFloats(Field f) => floats[(int)f];
        public Vector3[] TryVectors(Field f) => vectors[(int)f];

        float[] EnsureFloat(Field f)
        {
            int idx = (int)f;
            var arr = floats[idx];
            if (arr != null) return arr;
            if (Fields.IsVector(f)) throw new ArgumentException($"{f} is a vector field");
            EnsureAllocated();
            arr = new float[allocated];
            float c = ConstantFloats[idx];
            if (c != 0f) Array.Fill(arr, c);
            floats[idx] = arr;
            activeFloats[activeFloatCount++] = idx;
            if ((trackedInitialMask & (1UL << idx)) != 0)
            {
                var init = new float[allocated];
                if (c != 0f) Array.Fill(init, c);
                initialFloats[idx] = init;
                activeInitialFloats[activeInitialFloatCount++] = idx;
            }
            return arr;
        }

        Vector3[] EnsureVector(Field f)
        {
            int idx = (int)f;
            var arr = vectors[idx];
            if (arr != null) return arr;
            if (!Fields.IsVector(f)) throw new ArgumentException($"{f} is a scalar field");
            EnsureAllocated();
            arr = new Vector3[allocated];
            var c = ConstantVectors[idx];
            if (c != Vector3.Zero) Array.Fill(arr, c);
            vectors[idx] = arr;
            activeVectors[activeVectorCount++] = idx;
            if ((trackedInitialMask & (1UL << idx)) != 0)
            {
                var init = new Vector3[allocated];
                if (c != Vector3.Zero) Array.Fill(init, c);
                initialVectors[idx] = init;
                activeInitialVectors[activeInitialVectorCount++] = idx;
            }
            return arr;
        }

        float[] EnsureInitialFloat(Field f)
        {
            int idx = (int)f;
            var cur = Floats(f);
            var init = initialFloats[idx];
            if (init != null) return init;
            init = new float[allocated];
            Array.Copy(cur, init, allocated);
            initialFloats[idx] = init;
            trackedInitialMask |= 1UL << idx;
            activeInitialFloats[activeInitialFloatCount++] = idx;
            return init;
        }

        Vector3[] EnsureInitialVector(Field f)
        {
            int idx = (int)f;
            var cur = Vectors(f);
            var init = initialVectors[idx];
            if (init != null) return init;
            init = new Vector3[allocated];
            Array.Copy(cur, init, allocated);
            initialVectors[idx] = init;
            trackedInitialMask |= 1UL << idx;
            activeInitialVectors[activeInitialVectorCount++] = idx;
            return init;
        }

        public float[] Floats(Field f) => floats[(int)f] ?? EnsureFloat(f);
        public Vector3[] Vectors(Field f) => vectors[(int)f] ?? EnsureVector(f);
        public float[] InitialFloats(Field f) => initialFloats[(int)f] ?? EnsureInitialFloat(f);
        public Vector3[] InitialVectors(Field f) => initialVectors[(int)f] ?? EnsureInitialVector(f);

        /// <summary>Adds a particle holding the constants; returns its index or -1 when full.</summary>
        public int Add()
        {
            if (Count >= Capacity) return -1;
            if (Count >= allocated) Grow();
            int i = Count++;
            if (boneIndices != null) boneIndices[i] = ulong.MaxValue;
            if (initialBoneIndices != null) initialBoneIndices[i] = ulong.MaxValue;
            for (int a = 0; a < activeFloatCount; a++)
            {
                int f = activeFloats[a];
                floats[f][i] = ConstantFloats[f];
            }
            for (int a = 0; a < activeInitialFloatCount; a++)
            {
                int f = activeInitialFloats[a];
                initialFloats[f][i] = ConstantFloats[f];
            }
            for (int a = 0; a < activeVectorCount; a++)
            {
                int f = activeVectors[a];
                vectors[f][i] = ConstantVectors[f];
            }
            for (int a = 0; a < activeInitialVectorCount; a++)
            {
                int f = activeInitialVectors[a];
                initialVectors[f][i] = ConstantVectors[f];
            }
            for (int c = 0; c < columns.Count; c++) columns[c].values[i] = columns[c].initial;
            return i;
        }

        /// <summary>Takes the current state of particles [first, Count) as their initial state.</summary>
        public void SaveInitial(int first)
        {
            int len = Count - first;
            if (len <= 0) return;
            if (boneIndices != null) Array.Copy(boneIndices, first, InitialBoneIndices, first, len);
            for (int a = 0; a < activeInitialFloatCount; a++)
            {
                int f = activeInitialFloats[a];
                Array.Copy(floats[f], first, initialFloats[f], first, len);
            }
            for (int a = 0; a < activeInitialVectorCount; a++)
            {
                int f = activeInitialVectors[a];
                Array.Copy(vectors[f], first, initialVectors[f], first, len);
            }
        }

        public void Kill(int index) => kills.Add(index);

        public bool HasKills => kills.Count > 0;

        /// <summary>The killed indices, sorted and without repeats (for kill events).</summary>
        public void SortedKills(List<int> into)
        {
            kills.Sort();
            for (int k = 0; k < kills.Count; k++)
                if (k == 0 || kills[k] != kills[k - 1]) into.Add(kills[k]);
        }

        /// <summary>Removes killed particles, keeping the survivors in order (ropes and trails need it).</summary>
        public void PruneKilled() => PruneKilled(false);

        /// <summary>Removes killed particles, keeping the survivors in order (ropes and trails need it).</summary>
        public void PruneKilled(bool alreadySorted)
        {
            if (kills.Count == 0) return;
            if (!alreadySorted) kills.Sort();
            int write = 0, read = 0, k = 0;
            while (read < Count)
            {
                if (k < kills.Count && kills[k] == read)
                {
                    while (k < kills.Count && kills[k] == read) k++;
                    read++;
                    continue;
                }
                int runEnd = k < kills.Count && kills[k] < Count ? kills[k] : Count;
                int len = runEnd - read;
                if (write != read) MoveRange(read, write, len);
                write += len;
                read = runEnd;
            }
            Count = write;
            kills.Clear();
        }

        public void Clear()
        {
            kills.Clear();
            Count = 0;
        }

        /// <summary>Resets for pooled reuse while keeping allocated field arrays intact.</summary>
        public void Reset()
        {
            kills.Clear();
            for (int i = 0; i < columns.Count; i++)
                columnPool.Add(columns[i].values);
            columns.Clear();
            Count = 0;
        }

        void MoveRange(int from, int to, int len)
        {
            if (len == 1) { Move(from, to); return; }
            if (boneIndices != null) Array.Copy(boneIndices, from, boneIndices, to, len);
            if (initialBoneIndices != null) Array.Copy(initialBoneIndices, from, initialBoneIndices, to, len);
            for (int a = 0; a < activeFloatCount; a++)
            {
                int f = activeFloats[a];
                Array.Copy(floats[f], from, floats[f], to, len);
            }
            for (int a = 0; a < activeInitialFloatCount; a++)
            {
                int f = activeInitialFloats[a];
                Array.Copy(initialFloats[f], from, initialFloats[f], to, len);
            }
            for (int a = 0; a < activeVectorCount; a++)
            {
                int f = activeVectors[a];
                Array.Copy(vectors[f], from, vectors[f], to, len);
            }
            for (int a = 0; a < activeInitialVectorCount; a++)
            {
                int f = activeInitialVectors[a];
                Array.Copy(initialVectors[f], from, initialVectors[f], to, len);
            }
            for (int c = 0; c < columns.Count; c++) Array.Copy(columns[c].values, from, columns[c].values, to, len);
        }

        void Move(int from, int to)
        {
            if (boneIndices != null) boneIndices[to] = boneIndices[from];
            if (initialBoneIndices != null) initialBoneIndices[to] = initialBoneIndices[from];
            for (int a = 0; a < activeFloatCount; a++)
            {
                int f = activeFloats[a];
                floats[f][to] = floats[f][from];
            }
            for (int a = 0; a < activeInitialFloatCount; a++)
            {
                int f = activeInitialFloats[a];
                initialFloats[f][to] = initialFloats[f][from];
            }
            for (int a = 0; a < activeVectorCount; a++)
            {
                int f = activeVectors[a];
                vectors[f][to] = vectors[f][from];
            }
            for (int a = 0; a < activeInitialVectorCount; a++)
            {
                int f = activeInitialVectors[a];
                initialVectors[f][to] = initialVectors[f][from];
            }
            for (int c = 0; c < columns.Count; c++) columns[c].values[to] = columns[c].values[from];
        }
    }
}
