using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// A texture's sprite sheet (VRF Texture.SpritesheetData), read from the .sheet.txt that
    /// VfxImporter.PackSheet writes. Rects are in Source UV (v = 0 at the top), min xy and max zw.
    /// </summary>
    public sealed class SpriteSheet
    {
        public sealed class Frame
        {
            public float DisplayTime;
            public Vector4 Cropped, Uncropped;
        }

        public sealed class Sequence
        {
            /// <summary>The sequence number particles reach it by, or -1 when no number does (VRF GetLookupId).</summary>
            public int LookupId;
            public bool Clamp;
            public float TotalTime;
            public readonly List<Frame> Frames = new List<Frame>();
        }

        public readonly List<Sequence> Sequences = new List<Sequence>();
        int[] indicesById = Array.Empty<int>();

        /// <summary>Position in <see cref="Sequences"/> of the sequence number <paramref name="id"/>, or -1.</summary>
        public int GetSequenceIndex(int id) => (uint)id < (uint)indicesById.Length ? indicesById[id] : -1;

        public int SequenceIdCount => indicesById.Length;

        /// <summary>
        /// Parses "sequence lookupId clamp totalTime" lines, each followed by its "frame displayTime" lines
        /// with the cropped then uncropped rect (minX minY maxX maxY).
        /// </summary>
        public static SpriteSheet Parse(string text)
        {
            var sheet = new SpriteSheet();
            foreach (var line in text.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                if (p[0] == "sequence" && p.Length >= 4)
                    sheet.Sequences.Add(new Sequence { LookupId = int.Parse(p[1], CultureInfo.InvariantCulture), Clamp = p[2] == "1", TotalTime = F(p[3]) });
                else if (p[0] == "frame" && p.Length >= 10 && sheet.Sequences.Count > 0)
                    sheet.Sequences[sheet.Sequences.Count - 1].Frames.Add(new Frame
                    {
                        DisplayTime = F(p[1]),
                        Cropped = new Vector4(F(p[2]), F(p[3]), F(p[4]), F(p[5])),
                        Uncropped = new Vector4(F(p[6]), F(p[7]), F(p[8]), F(p[9])),
                    });
            }
            sheet.BuildIndices();
            return sheet;
        }

        void BuildIndices()
        {
            int count = 0;
            foreach (var s in Sequences) count = Math.Max(count, s.LookupId + 1);
            indicesById = new int[count];
            Array.Fill(indicesById, -1);
            for (int i = 0; i < Sequences.Count; i++)
                if (Sequences[i].LookupId >= 0) indicesById[Sequences[i].LookupId] = i;
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// VRF ParticleSheetCache: every sheet the renderers draw, resampled into rows of 512 RGBA16
    /// texels the spritecard vertex shader looks frames up in. Three rows per sequence: timing
    /// (blend, length in 1/16 s, clamp, next blend), frame A narrowed to the window of both frames'
    /// art plus that window, frame B narrowed. The view uploads <see cref="Texels"/> whenever
    /// <see cref="Version"/> changes.
    /// </summary>
    public sealed class SheetCache
    {
        public const int Columns = 512;
        const int PairsPerRow = Columns / 2;
        const int RowsPerSequence = 3;
        const int MinimumRows = 3 * 64;
        const int SampleCount = 1024;

        readonly Dictionary<SpriteSheet, (int firstRow, int count)> rows = new Dictionary<SpriteSheet, (int, int)>();
        int usedRows;

        public ushort[] Texels { get; private set; } = Array.Empty<ushort>();
        public int Height { get; private set; }
        public int Version { get; private set; }

        /// <summary>Where a sheet's sequences start and how many it has; (0, 0) for none.</summary>
        public (int FirstRow, int SequenceCount) GetRows(SpriteSheet sheet)
        {
            if (sheet == null || sheet.Sequences.Count == 0) return (0, 0);
            if (rows.TryGetValue(sheet, out var r)) return r;
            int first = usedRows, rowCount = sheet.Sequences.Count * RowsPerSequence;
            EnsureCapacity(first + rowCount);
            for (int s = 0; s < sheet.Sequences.Count; s++) WriteSequence(sheet.Sequences[s], first + s * RowsPerSequence);
            usedRows += rowCount;
            Version++;
            return rows[sheet] = (first, sheet.Sequences.Count);
        }

        void EnsureCapacity(int needed)
        {
            if (needed <= Height) return;
            int h = Math.Max(MinimumRows, Height * 2);
            while (h < needed) h *= 2;
            var grown = new ushort[h * Columns * 4];
            Array.Copy(Texels, grown, Texels.Length);
            Texels = grown;
            Height = h;
        }

        readonly struct Sample
        {
            public readonly int FrameA, FrameB; public readonly float Blend;
            public Sample(int a, int b, float blend) { FrameA = a; FrameB = b; Blend = blend; }
        }

        void WriteSequence(SpriteSheet.Sequence sequence, int row)
        {
            var frames = sequence.Frames;
            bool clamp = sequence.Clamp, singleFrame = frames.Count == 1;
            float timelineScale = clamp ? SampleCount - 1f : SampleCount;
            float totalTime = sequence.TotalTime > 0f ? sequence.TotalTime : 1f;
            var startTimes = new float[frames.Count];
            float elapsed = 0f;
            for (int f = 0; f < frames.Count; f++)
            {
                startTimes[f] = elapsed / totalTime * timelineScale;
                elapsed += frames[f].DisplayTime;
            }
            float length = frames.Count > 0 ? elapsed : 1f;
            ushort lengthTexel = (ushort)(int)(length * 16f);
            ushort clampTexel = clamp ? ushort.MaxValue : (ushort)0;

            for (int pair = 0; pair < PairsPerRow; pair++)
            {
                var sample = Resample(startTimes, timelineScale, PairSample(pair, clamp, singleFrame), clamp);
                ushort nextBlend = ushort.MaxValue;
                if (pair < PairsPerRow - 1 || clamp)
                {
                    var next = Resample(startTimes, timelineScale, PairSample(pair + 1, clamp, singleFrame), clamp);
                    if (next.FrameA == sample.FrameA) nextBlend = ToUnorm16(next.Blend);
                }
                SetTexel(row, pair * 2, ToUnorm16(sample.Blend), lengthTexel, clampTexel, nextBlend);
                if (frames.Count == 0) continue;

                var a = frames[sample.FrameA];
                var b = frames[sample.FrameB];
                var (minA, maxA) = CropWindow(a);
                var (minB, maxB) = CropWindow(b);
                var windowMin = Vector2.Min(minA, minB);
                var windowMax = Vector2.Max(maxA, maxB);
                SetRect(row + 1, pair * 2, NarrowTile(a, windowMin), NarrowTile(a, windowMax));
                SetRect(row + 1, pair * 2 + 1, windowMin, windowMax);
                SetRect(row + 2, pair * 2, NarrowTile(b, windowMin), NarrowTile(b, windowMax));
            }
        }

        static int PairSample(int pair, bool clamp, bool singleFrame)
        {
            if (singleFrame) return 0;
            int sample = (int)((float)(1.0 / PairsPerRow) * pair * SampleCount);
            return clamp ? Math.Min(sample, SampleCount - 1) : sample & (SampleCount - 1);
        }

        static Sample Resample(float[] startTimes, float timelineScale, int sample, bool clamp)
        {
            int count = startTimes.Length, started = 0;
            while (started < count && startTimes[started] <= sample) started++;
            int last = count - 1;
            if (started == 0) return new Sample(0, count > 1 ? 1 : 0, 0f);
            if (started < count)
            {
                int from = started - 1;
                float span = startTimes[started] - startTimes[from];
                return new Sample(from, started, span != 0f ? (sample - startTimes[from]) / span : 0f);
            }
            if (clamp) return new Sample(count > 1 ? count - 2 : last, last, 1f);
            float wrapSpan = timelineScale - startTimes[last] + startTimes[0];
            return new Sample(last, 0, wrapSpan != 0f ? (sample - startTimes[last]) / wrapSpan : 0f);
        }

        // A frame keeps only its first image here (the importer writes one image per frame).
        static (Vector2 min, Vector2 max) CropWindow(SpriteSheet.Frame f)
        {
            var umin = new Vector2(f.Uncropped.X, f.Uncropped.Y);
            var size = new Vector2(f.Uncropped.Z, f.Uncropped.W) - umin;
            if (size.X <= 0f || size.Y <= 0f) return (Vector2.Zero, Vector2.One);
            return ((new Vector2(f.Cropped.X, f.Cropped.Y) - umin) / size, (new Vector2(f.Cropped.Z, f.Cropped.W) - umin) / size);
        }

        static Vector2 NarrowTile(SpriteSheet.Frame f, Vector2 tilePoint)
        {
            var umin = new Vector2(f.Uncropped.X, f.Uncropped.Y);
            return umin + tilePoint * (new Vector2(f.Uncropped.Z, f.Uncropped.W) - umin);
        }

        static ushort ToUnorm16(float value) => !float.IsFinite(value) ? (ushort)0 : (ushort)(int)(Math.Clamp(value, 0f, 1f) * ushort.MaxValue);

        void SetRect(int row, int column, Vector2 min, Vector2 max) =>
            SetTexel(row, column, ToUnorm16(min.X), ToUnorm16(min.Y), ToUnorm16(max.X), ToUnorm16(max.Y));

        void SetTexel(int row, int column, ushort x, ushort y, ushort z, ushort w)
        {
            int i = (row * Columns + column) * 4;
            Texels[i] = x; Texels[i + 1] = y; Texels[i + 2] = z; Texels[i + 3] = w;
        }
    }
}
