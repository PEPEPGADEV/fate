using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Fake pre-evolution Tohno / Nanaya stack counters displayed to non-owner viewers
    /// while Tohno Shiki is secretly in the 3rd (Schizophrenic) route, accumulating like
    /// a normal unevolved Tohno while keeping the lead strictly below the evolution diff threshold.
    /// </summary>
    public struct TohnoDisguiseStacks
    {
        public int Tohno;
        public int NanayaBase;

        public bool HasSnapshotState => Tohno != 0 || NanayaBase != 0;

        public int Nanaya(int floor, int maxStacks)
        {
            int cap = Math.Max(floor, maxStacks - 1);
            return Math.Clamp(NanayaBase + floor, floor, cap);
        }

        public void Seed(int realTohno, int realNanayaBase, int floor, int maxStacks, int diffLimit)
        {
            int cap = Math.Max(0, maxStacks - 1);
            Tohno = Math.Clamp(realTohno, 0, cap);
            int n = Math.Clamp(realNanayaBase + floor, floor, Math.Max(floor, cap));
            ClampGap(ref Tohno, ref n, floor, cap, diffLimit);
            NanayaBase = Math.Max(0, n - floor);
        }

        public void Apply(int tohnoDelta, int nanayaDelta, int floor, int maxStacks, int diffLimit)
        {
            int cap = Math.Max(0, maxStacks - 1);
            int t = Math.Clamp(Tohno + tohnoDelta, 0, cap);
            int n = Math.Clamp(Nanaya(floor, maxStacks) + nanayaDelta, floor, Math.Max(floor, cap));
            ClampGap(ref t, ref n, floor, cap, diffLimit);
            Tohno = t;
            NanayaBase = Math.Max(0, n - floor);
        }

        static void ClampGap(ref int t, ref int n, int floor, int cap, int diffLimit)
        {
            int maxGap = Math.Max(0, diffLimit);
            if (t - n > maxGap) t = Math.Min(cap, n + maxGap);
            else if (n - t > maxGap) n = Math.Clamp(t + maxGap, floor, Math.Max(floor, cap));
        }

        public void Write(BinaryWriter w)
        {
            w.Write((ushort)Math.Clamp(Tohno, 0, 1000));
            w.Write((ushort)Math.Clamp(NanayaBase, 0, 1000));
        }

        public void Read(BinaryReader r, int maxStacks)
        {
            ushort t = r.ReadUInt16();
            ushort n = r.ReadUInt16();
            if (t > maxStacks || n > maxStacks)
                throw new InvalidDataException("Bad TohnoDisguiseStacks state.");
            Tohno = t;
            NanayaBase = n;
        }

        public void Reset()
        {
            Tohno = 0;
            NanayaBase = 0;
        }
    }
}
