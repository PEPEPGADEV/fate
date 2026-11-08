using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>Source 2 value noise (port of Source2Viewer's Noise.Value3D): trilinear, unsmoothed, [-1, 1].</summary>
    public static class Noise
    {
        public static float Value3D(Vector3 p)
        {
            int ix = Cell(p.X, out float fx), iy = Cell(p.Y, out float fy), iz = Cell(p.Z, out float fz);
            float c00 = Lerp(Hash(ix, iy, iz), Hash(ix + 1, iy, iz), fx);
            float c10 = Lerp(Hash(ix, iy + 1, iz), Hash(ix + 1, iy + 1, iz), fx);
            float c01 = Lerp(Hash(ix, iy, iz + 1), Hash(ix + 1, iy, iz + 1), fx);
            float c11 = Lerp(Hash(ix, iy + 1, iz + 1), Hash(ix + 1, iy + 1, iz + 1), fx);
            return (Lerp(Lerp(c00, c10, fy), Lerp(c01, c11, fy), fz) - 0.5f) * 2f;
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
            var c00 = Vector3.Lerp(HashVector(ix, iy, iz), HashVector(ix + 1, iy, iz), fx);
            var c10 = Vector3.Lerp(HashVector(ix, iy + 1, iz), HashVector(ix + 1, iy + 1, iz), fx);
            var c01 = Vector3.Lerp(HashVector(ix, iy, iz + 1), HashVector(ix + 1, iy, iz + 1), fx);
            var c11 = Vector3.Lerp(HashVector(ix, iy + 1, iz + 1), HashVector(ix + 1, iy + 1, iz + 1), fx);
            return Vector3.Lerp(Vector3.Lerp(c00, c10, fy), Vector3.Lerp(c01, c11, fy), fz);
        }

        static Vector3 HashVector(int x, int y, int z)
        {
            unchecked
            {
                int index = x + (y << 10) + (z << 20);
                int k = (int)((uint)index * 0xCC9E2D51u) & 0x7FFFFFFF;
                k = (int)(Rotl((uint)k, 15) * 0x1B873593u) & 0x7FFFFFFF;
                k = (int)Rotl((uint)k, 13) & 0x7FFFFFFF;
                int mixed = k * 0x04B2AE35;
                mixed ^= mixed >> 16;
                const float scale = 2f / 255f;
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
            uint bx = BitConverter.ToUInt32(BitConverter.GetBytes(p.X + 32768f), 0) & 0xFFFFu;
            uint by = BitConverter.ToUInt32(BitConverter.GetBytes(p.Y + 32768f), 0) & 0xFFFFu;
            uint bz = BitConverter.ToUInt32(BitConverter.GetBytes(p.Z + 32768f), 0) & 0xFFFFu;
            int ix = (int)(bx >> 8), iy = (int)(by >> 8), iz = (int)(bz >> 8);
            float fx = (bx & 0xFF) * (1f / 256f), fy = (by & 0xFF) * (1f / 256f), fz = (bz & 0xFF) * (1f / 256f);
            int rowX0 = (NoiseTables.PermX[ix] + iy) & 0xFF;
            int rowX1 = (NoiseTables.PermX[(ix + 1) & 0xFF] + iy) & 0xFF;
            int cell00 = (NoiseTables.PermY[rowX0] + iz) & 0xFF;
            int cell01 = (NoiseTables.PermY[(rowX0 + 1) & 0xFF] + iz) & 0xFF;
            int cell10 = (NoiseTables.PermY[rowX1] + iz) & 0xFF;
            int cell11 = (NoiseTables.PermY[(rowX1 + 1) & 0xFF] + iz) & 0xFF;
            var x0 = Vector3.Lerp(CurlVector(cell00), CurlVector(cell10), fx);
            var x1 = Vector3.Lerp(CurlVector(cell01), CurlVector(cell11), fx);
            var x2 = Vector3.Lerp(CurlVector((cell00 + 1) & 0xFF), CurlVector((cell10 + 1) & 0xFF), fx);
            var x3 = Vector3.Lerp(CurlVector((cell01 + 1) & 0xFF), CurlVector((cell11 + 1) & 0xFF), fx);
            return Vector3.Lerp(Vector3.Lerp(x0, x1, fy), Vector3.Lerp(x2, x3, fy), fz);
        }

        static Vector3 CurlVector(int cell)
        {
            int index = NoiseTables.PermZ[cell] * 3;
            return new Vector3(NoiseTables.CurlVectors[index], NoiseTables.CurlVectors[index + 1], NoiseTables.CurlVectors[index + 2]);
        }

        /// <summary>VRF WorleyOffset3D: offset to the nearest jittered feature point in the 3x3x3 cells.</summary>
        public static Vector3 WorleyOffset3D(Vector3 p, float jitter, float offset)
        {
            uint seed = BitConverter.ToUInt32(BitConverter.GetBytes(offset), 0);
            int ix = Cell(p.X, out float fx), iy = Cell(p.Y, out float fy), iz = Cell(p.Z, out float fz);
            float nearest = float.MaxValue;
            var best = Vector3.Zero;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        uint h;
                        unchecked { h = HashSeeded(ix + i + ((iy + j) << 10) + ((iz + k) << 20), seed); }
                        var feature = new Vector3(h & 255, (h >> 8) & 255, (h >> 16) & 255) * (jitter / 255f) + new Vector3(i - fx, j - fy, k - fz);
                        float d = feature.LengthSquared();
                        if (d < nearest) { nearest = d; best = feature; }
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

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                int index = x + (y << 10) + (z << 20);
                uint k = ((uint)index * 0xCC9E2D51u) & 0x7FFFFFFFu;
                k = (Rotl(k, 15) * 0x1B873593u) & 0x7FFFFFFFu;
                uint h = Rotl(k, 13) * 5u + 0xE6546B64u;
                uint mixed = (uint)((int)h ^ ((int)h >> 16)) & 0x7FFFFFFFu;
                uint scaled = mixed * 0x04B2AE35u;
                return ((uint)((int)scaled ^ ((int)scaled >> 16)) & 0xFFFFu) / 65535f;
            }
        }
    }
}
