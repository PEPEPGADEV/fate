using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>Source 2 value noise (port of Source2Viewer's Noise.Value3D): trilinear, unsmoothed, [-1, 1].</summary>
    public static class Noise
    {
        const float Inv65535 = 1f / 65535f;
        const float Inv255 = 1f / 255f;
        static readonly Vector3[] CurlGrad = BuildCurlGrad();

        static Vector3[] BuildCurlGrad()
        {
            var table = new Vector3[257];
            for (int i = 0; i < 256; i++)
            {
                int idx = NoiseTables.PermZ[i] * 3;
                table[i] = new Vector3(NoiseTables.CurlVectors[idx], NoiseTables.CurlVectors[idx + 1], NoiseTables.CurlVectors[idx + 2]);
            }
            table[256] = table[0];
            return table;
        }

        public static float Value3D(Vector3 p)
        {
            int ix = Cell(p.X, out float fx), iy = Cell(p.Y, out float fy), iz = Cell(p.Z, out float fz);
            unchecked
            {
                int y0 = iy << 10, y1 = (iy + 1) << 10;
                int z0 = iz << 20, z1 = (iz + 1) << 20;
                int b00 = ix + y0 + z0, b10 = ix + y1 + z0, b01 = ix + y0 + z1, b11 = ix + y1 + z1;
                float c00 = Lerp(HashIndex(b00), HashIndex(b00 + 1), fx);
                float c10 = Lerp(HashIndex(b10), HashIndex(b10 + 1), fx);
                float c01 = Lerp(HashIndex(b01), HashIndex(b01 + 1), fx);
                float c11 = Lerp(HashIndex(b11), HashIndex(b11 + 1), fx);
                return (Lerp(Lerp(c00, c10, fy), Lerp(c01, c11, fy), fz) - 0.5f) * 2f;
            }
        }

        /// <summary>Three decorrelated channels, offset the way the noise functions offset them.</summary>
        public static Vector3 Value3DVector(Vector3 p) => new Vector3(
            Value3D(p),
            Value3D(p + new Vector3(100000.5f, 300000.25f, 9000001f)),
            Value3D(p + new Vector3(110000.25f, 310000.75f, 9100000f)));

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>VRF ValueVector3: one hash per lattice corner gives all three components, [-1, 1].</summary>
        public static Vector3 ValueVector3(Vector3 p)
        {
            int ix = Cell(p.X, out float fx), iy = Cell(p.Y, out float fy), iz = Cell(p.Z, out float fz);
            unchecked
            {
                int y0 = iy << 10, y1 = (iy + 1) << 10;
                int z0 = iz << 20, z1 = (iz + 1) << 20;
                int b00 = ix + y0 + z0, b10 = ix + y1 + z0, b01 = ix + y0 + z1, b11 = ix + y1 + z1;
                var c00 = Vector3.Lerp(HashVectorIndex(b00), HashVectorIndex(b00 + 1), fx);
                var c10 = Vector3.Lerp(HashVectorIndex(b10), HashVectorIndex(b10 + 1), fx);
                var c01 = Vector3.Lerp(HashVectorIndex(b01), HashVectorIndex(b01 + 1), fx);
                var c11 = Vector3.Lerp(HashVectorIndex(b11), HashVectorIndex(b11 + 1), fx);
                return Vector3.Lerp(Vector3.Lerp(c00, c10, fy), Vector3.Lerp(c01, c11, fy), fz);
            }
        }

        static Vector3 HashVectorIndex(int index)
        {
            unchecked
            {
                int k = (int)((uint)index * 0xCC9E2D51u) & 0x7FFFFFFF;
                k = (int)(Rotl((uint)k, 15) * 0x1B873593u) & 0x7FFFFFFF;
                k = (int)Rotl((uint)k, 13) & 0x7FFFFFFF;
                int mixed = k * 0x04B2AE35;
                mixed ^= mixed >> 16;
                const float scale = 2f * Inv255;
                return new Vector3((mixed & 255) * scale - 1f, ((mixed >> 8) & 255) * scale - 1f, ((mixed >> 16) & 255) * scale - 1f);
            }
        }

        /// <summary>VRF Curl3D: curl of three decorrelated samples of the table-driven vector lattice.</summary>
        public static Vector3 Curl3D(Vector3 p)
        {
            var first = CurlSample(p);
            var offset = p + new Vector3(43.256f, -67.89f, 1338.2f);
            var second = CurlSample(offset);
            var third = CurlSample(offset + new Vector3(-129.856f, -967.23f, 2338.98f));
            return new Vector3(third.Y - second.Z, first.Z - third.X, second.X - first.Y);
        }

        static Vector3 CurlSample(Vector3 p)
        {
            uint bx = (uint)BitConverter.SingleToInt32Bits(p.X + 32768f) & 0xFFFFu;
            uint by = (uint)BitConverter.SingleToInt32Bits(p.Y + 32768f) & 0xFFFFu;
            uint bz = (uint)BitConverter.SingleToInt32Bits(p.Z + 32768f) & 0xFFFFu;
            int ix = (int)(bx >> 8), iy = (int)(by >> 8), iz = (int)(bz >> 8);
            float fx = (bx & 0xFF) * (1f / 256f), fy = (by & 0xFF) * (1f / 256f), fz = (bz & 0xFF) * (1f / 256f);
            var permX = NoiseTables.PermX;
            var permY = NoiseTables.PermY;
            var grad = CurlGrad;
            int rowX0 = (permX[ix] + iy) & 0xFF;
            int rowX1 = (permX[(ix + 1) & 0xFF] + iy) & 0xFF;
            int cell00 = (permY[rowX0] + iz) & 0xFF;
            int cell01 = (permY[(rowX0 + 1) & 0xFF] + iz) & 0xFF;
            int cell10 = (permY[rowX1] + iz) & 0xFF;
            int cell11 = (permY[(rowX1 + 1) & 0xFF] + iz) & 0xFF;
            var x0 = Vector3.Lerp(grad[cell00], grad[cell10], fx);
            var x1 = Vector3.Lerp(grad[cell01], grad[cell11], fx);
            var x2 = Vector3.Lerp(grad[cell00 + 1], grad[cell10 + 1], fx);
            var x3 = Vector3.Lerp(grad[cell01 + 1], grad[cell11 + 1], fx);
            return Vector3.Lerp(Vector3.Lerp(x0, x1, fy), Vector3.Lerp(x2, x3, fy), fz);
        }

        /// <summary>VRF WorleyOffset3D: offset to the nearest jittered feature point in the 3x3x3 cells.</summary>
        public static Vector3 WorleyOffset3D(Vector3 p, float jitter, float offset)
        {
            uint seed = (uint)BitConverter.SingleToInt32Bits(offset);
            int ix = Cell(p.X, out float fx), iy = Cell(p.Y, out float fy), iz = Cell(p.Z, out float fz);
            float jitterScale = jitter * Inv255;
            float nearest = float.MaxValue;
            var best = Vector3.Zero;
            unchecked
            {
                for (int k = -1; k <= 1; k++)
                {
                    int zk = (iz + k) << 20;
                    float dz = k - fz;
                    for (int j = -1; j <= 1; j++)
                    {
                        int yjz = ((iy + j) << 10) + zk;
                        float dy = j - fy;
                        for (int i = -1; i <= 1; i++)
                        {
                            uint h = HashSeeded(ix + i + yjz, seed);
                            float dx = (h & 255) * jitterScale + (i - fx);
                            float py = ((h >> 8) & 255) * jitterScale + dy;
                            float pz = ((h >> 16) & 255) * jitterScale + dz;
                            float d = dx * dx + py * py + pz * pz;
                            if (d < nearest) { nearest = d; best = new Vector3(dx, py, pz); }
                        }
                    }
                }
            }
            return best;
        }

        static uint HashSeeded(int index, uint seed)
        {
            unchecked
            {
                uint k = ((uint)index * 0xCC9E2D51u) & 0x7FFFFFFFu;
                k = ((Rotl(k, 15) * 0x1B873593u) & 0x7FFFFFFFu) ^ seed;
                k = ((uint)((int)k >> 19) | (k << 13)) & 0x7FFFFFFFu;
                uint h = k * 0x04B2AE35u;
                return h ^ (uint)((int)h >> 16);
            }
        }

        static int Cell(float x, out float fraction)
        {
            float floor = MathF.Floor(x);
            fraction = x - floor;
            return floor >= -2147483648f && floor < 2147483648f ? (int)floor : int.MinValue;
        }

        static uint Rotl(uint v, int n) => (v << n) | (v >> (32 - n));

        static float HashIndex(int index)
        {
            unchecked
            {
                uint k = ((uint)index * 0xCC9E2D51u) & 0x7FFFFFFFu;
                k = (Rotl(k, 15) * 0x1B873593u) & 0x7FFFFFFFu;
                uint h = Rotl(k, 13) * 5u + 0xE6546B64u;
                uint mixed = (uint)((int)h ^ ((int)h >> 16)) & 0x7FFFFFFFu;
                uint scaled = mixed * 0x04B2AE35u;
                return ((uint)((int)scaled ^ ((int)scaled >> 16)) & 0xFFFFu) * Inv65535;
            }
        }
    }
}
