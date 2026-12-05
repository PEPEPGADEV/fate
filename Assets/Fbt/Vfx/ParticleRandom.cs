using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// Random draws of one system instance, addressed as VRF ParticleRandom addresses its table:
    /// sequential draws, per-particle draws at seed + operator offset + field offset + particle id,
    /// and per-sample draws. The values come from a hash instead of Valve's table (view-only).
    /// </summary>
    public sealed class ParticleRandom
    {
        const int OperatorStride = 17;
        public int Seed { get; private set; }
        public int OperatorOffset { get; private set; }
        int queryCount;

        public ParticleRandom(int seed) { Seed = seed & 0xFFF; }

        public void Reset(int seed)
        {
            Seed = seed & 0xFFF;
            OperatorOffset = 0;
            queryCount = 0;
        }

        public void ResetOperatorOffset() => OperatorOffset = 0;
        public void AdvanceOperatorOffset() => OperatorOffset += OperatorStride;

        public float Next01() => At(queryCount++ + Seed);
        /// <summary>VRF PositionWarp displaces the random-table slot by the seed twice.</summary>
        public float NextSeededTwice() => At(queryCount++ + Seed + Seed);
        public float Between(float a, float b) => a + (b - a) * Next01();
        public int NextIndex(int count) => (int)(count * Next01());
        /// <summary>VRF NextOrSeeded: a non-zero authored seed draws from the caller's own counter, leaving the shared sequence alone.</summary>
        public float NextOrSeeded(int seed, ref int counter) => seed != 0 ? At(Seed + seed + counter++) : Next01();

        /// <summary>Same value for the same particle, operator slot and field every time it is read.</summary>
        public float ForParticle(int particleId, int fieldOffset = 0) => At(Seed + OperatorOffset + fieldOffset + particleId);
        public float ForParticleBetween(int particleId, int fieldOffset, float min, float max) =>
            min + (max - min) * ForParticle(particleId, fieldOffset);

        public static float ForSample(int sampleId) => At(sampleId);
        public float ForSampleBetween(int sampleId, float min, float max) => min + (max - min) * At(sampleId);

        /// <summary>VRF NextInUnitBall: uniform in the ball.</summary>
        public Vector3 InUnitBall(out float radiusFraction)
        {
            float interior = Next01() * 0.9999f + 0.0001f;
            float cosPolar = interior + interior - 1f;
            float azimuth = (Next01() * 0.9999f + 0.0001f) * 2f * MathF.PI;
            radiusFraction = MathF.Pow(Next01() * 0.9999f + 0.0001f, 1f / 3f);
            float sinPolar = MathF.Sqrt(Math.Max(0f, 1f - cosPolar * cosPolar));
            float ring = sinPolar * radiusFraction;
            return new Vector3(ring * MathF.Cos(azimuth), ring * MathF.Sin(azimuth), radiusFraction * cosPolar);
        }

        static float At(int index)
        {
            uint h = (uint)index;
            h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
