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

        /// <summary>Float or integer attributes (VRF ScalarFields); pointer fields and bones hold no value.</summary>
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

        readonly float[][] floats = new float[Fields.Count][];
        readonly Vector3[][] vectors = new Vector3[Fields.Count][];
        readonly float[][] initialFloats = new float[Fields.Count][];
        readonly Vector3[][] initialVectors = new Vector3[Fields.Count][];
        readonly List<int> kills = new List<int>();

        /// <summary>Values a new particle starts with (the system's m_flConstant* fields).</summary>
        public readonly float[] ConstantFloats = new float[Fields.Count];
        public readonly Vector3[] ConstantVectors = new Vector3[Fields.Count];

        public ParticleBuffer(int capacity)
        {
            Capacity = Math.Max(1, capacity);
            for (int f = 0; f < Fields.Count; f++)
            {
                if (Fields.IsVector((Field)f))
                {
                    vectors[f] = new Vector3[Capacity];
                    initialVectors[f] = new Vector3[Capacity];
                }
                else
                {
                    floats[f] = new float[Capacity];
                    initialFloats[f] = new float[Capacity];
                }
            }
        }

        readonly List<(float[] values, float initial)> columns = new List<(float[], float)>();

        /// <summary>
        /// A per-particle column owned by a function (VRF ParticleCollection.Handles): moved with its
        /// particle, <paramref name="initial"/> for new particles and for those alive when it is added.
        /// </summary>
        public int AddColumn(float initial)
        {
            var values = new float[Capacity];
            Array.Fill(values, initial);
            columns.Add((values, initial));
            return columns.Count - 1;
        }

        public float[] Column(int index) => columns[index].values;

        public float[] Floats(Field f) => floats[(int)f] ?? throw new ArgumentException($"{f} is a vector field");
        public Vector3[] Vectors(Field f) => vectors[(int)f] ?? throw new ArgumentException($"{f} is a scalar field");
        public float[] InitialFloats(Field f) => initialFloats[(int)f];
        public Vector3[] InitialVectors(Field f) => initialVectors[(int)f];

        /// <summary>Adds a particle holding the constants; returns its index or -1 when full.</summary>
        public int Add()
        {
            if (Count >= Capacity) return -1;
            int i = Count++;
            for (int f = 0; f < Fields.Count; f++)
            {
                if (floats[f] != null) floats[f][i] = ConstantFloats[f];
                else vectors[f][i] = ConstantVectors[f];
            }
            foreach (var (values, initial) in columns) values[i] = initial;
            return i;
        }

        /// <summary>Takes the current state of particles [first, Count) as their initial state.</summary>
        public void SaveInitial(int first)
        {
            for (int f = 0; f < Fields.Count; f++)
            {
                if (floats[f] != null) Array.Copy(floats[f], first, initialFloats[f], first, Count - first);
                else Array.Copy(vectors[f], first, initialVectors[f], first, Count - first);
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
        public void PruneKilled()
        {
            if (kills.Count == 0) return;
            kills.Sort();
            int write = 0, k = 0;
            for (int read = 0; read < Count; read++)
            {
                if (k < kills.Count && kills[k] == read)
                {
                    while (k < kills.Count && kills[k] == read) k++;
                    continue;
                }
                if (write != read) Move(read, write);
                write++;
            }
            Count = write;
            kills.Clear();
        }

        public void Clear()
        {
            kills.Clear();
            Count = 0;
        }

        void Move(int from, int to)
        {
            for (int f = 0; f < Fields.Count; f++)
            {
                if (floats[f] != null)
                {
                    floats[f][to] = floats[f][from];
                    initialFloats[f][to] = initialFloats[f][from];
                }
                else
                {
                    vectors[f][to] = vectors[f][from];
                    initialVectors[f][to] = initialVectors[f][from];
                }
            }
            foreach (var (values, _) in columns) values[to] = values[from];
        }
    }
}
