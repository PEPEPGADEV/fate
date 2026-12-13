using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class VfxCatalogGenerator
    {
        static readonly Color32 SheetBg = new Color32(14, 17, 24, 255);
        static readonly Color32 HeaderBg = new Color32(25, 31, 44, 255);
        static readonly Color32 BorderCol = new Color32(52, 63, 86, 255);
        static readonly Color32 TextCol = new Color32(228, 236, 248, 255);
        static readonly Color32 SubTextCol = new Color32(148, 174, 210, 255);
        static readonly Color32 StampBg = new Color32(10, 12, 18, 190);

        static int WriteContactSheets(string outDir, string prefix, List<CatalogEntry> entries)
        {
            int tileW = FramesPerEffect * FrameSize + (FramesPerEffect - 1) * FrameGap;
            int tileH = HeaderHeight + FrameSize;
            int sheetW = ColsPerSheet * tileW + (ColsPerSheet + 1) * TilePad;
            int sheetH = RowsPerSheet * tileH + (RowsPerSheet + 1) * TilePad;

            int sheetNum = 0;
            for (int start = 0; start < entries.Count; start += EffectsPerSheet)
            {
                sheetNum++;
                string fileName = $"{prefix}_{sheetNum:00}.png";
                int count = Mathf.Min(EffectsPerSheet, entries.Count - start);
                var pixels = new Color32[sheetW * sheetH];
                FillRect(pixels, sheetW, sheetH, 0, 0, sheetW, sheetH, SheetBg);

                for (int local = 0; local < count; local++)
                {
                    var e = entries[start + local];
                    e.SheetFile = fileName;
                    e.CellIndex = local + 1;

                    int col = local % ColsPerSheet;
                    int row = local / ColsPerSheet;
                    int tileX = TilePad + col * (tileW + TilePad);
                    // Texture2D y=0 is bottom; draw row 0 at the top.
                    int tileTopY = sheetH - TilePad - row * (tileH + TilePad);
                    int tileBottomY = tileTopY - tileH;

                    // Tile border & header bar.
                    FillRect(pixels, sheetW, sheetH, tileX - 1, tileBottomY - 1, tileW + 2, tileH + 2, BorderCol);
                    FillRect(pixels, sheetW, sheetH, tileX, tileTopY - HeaderHeight, tileW, HeaderHeight, HeaderBg);

                    string shortName = Path.GetFileNameWithoutExtension(e.Path);
                    if (shortName.Length > 26) shortName = shortName.Substring(0, 26);
                    string header = $"#{e.CellIndex:00} {shortName}".ToUpperInvariant();
                    string meta = $"{(e.IsLoop ? "LOOP" : e.Duration.ToString("0.0", CultureInfo.InvariantCulture) + "S")} {e.ColorName} {SizeBucket(e.SizeMeters)}".ToUpperInvariant();

                    DrawText(pixels, sheetW, sheetH, tileX + 5, tileTopY - 15, header, TextCol, 1);
                    int metaW = meta.Length * 6;
                    DrawText(pixels, sheetW, sheetH, tileX + tileW - metaW - 5, tileTopY - 15, meta, SubTextCol, 1);

                    for (int f = 0; f < FramesPerEffect; f++)
                    {
                        int fx = tileX + f * (FrameSize + FrameGap);
                        int fy = tileBottomY;
                        BlitFrame(pixels, sheetW, sheetH, fx, fy, e.Frames[f], FrameSize, FrameSize);

                        if (e.SampleTimes != null && f < e.SampleTimes.Length)
                        {
                            string stamp = e.SampleTimes[f].ToString("0.00", CultureInfo.InvariantCulture) + "S";
                            int sw = stamp.Length * 6 + 6;
                            BlendRect(pixels, sheetW, sheetH, fx + 2, fy + 2, sw, 11, StampBg);
                            DrawText(pixels, sheetW, sheetH, fx + 5, fy + 4, stamp, SubTextCol, 1);
                        }
                    }

                    // Release frame arrays after blitting to keep memory flat across 250+ effects.
                    e.Frames = null;
                }

                var tex = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false);
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            return sheetNum;
        }

        static Texture2D CreateGridTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            var px = new Color32[size * size];
            var baseCol = new Color32(19, 23, 32, 255);
            var lineCol = new Color32(34, 42, 58, 255);
            var subCol = new Color32(25, 30, 42, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool major = x < 2 || y < 2;
                    bool minor = (x >= 63 && x <= 64) || (y >= 63 && y <= 64);
                    px[y * size + x] = major ? lineCol : minor ? subCol : baseCol;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static Color32[] SolidFrame(Color c)
        {
            var c32 = (Color32)c;
            var arr = new Color32[FrameSize * FrameSize];
            for (int i = 0; i < arr.Length; i++) arr[i] = c32;
            return arr;
        }

        static void FillRect(Color32[] dst, int w, int h, int x0, int y0, int rw, int rh, Color32 col)
        {
            int xMin = Mathf.Max(0, x0), xMax = Mathf.Min(w, x0 + rw);
            int yMin = Mathf.Max(0, y0), yMax = Mathf.Min(h, y0 + rh);
            for (int y = yMin; y < yMax; y++)
            {
                int row = y * w;
                for (int x = xMin; x < xMax; x++) dst[row + x] = col;
            }
        }

        static void BlendRect(Color32[] dst, int w, int h, int x0, int y0, int rw, int rh, Color32 col)
        {
            int xMin = Mathf.Max(0, x0), xMax = Mathf.Min(w, x0 + rw);
            int yMin = Mathf.Max(0, y0), yMax = Mathf.Min(h, y0 + rh);
            int a = col.a, inv = 255 - a;
            for (int y = yMin; y < yMax; y++)
            {
                int row = y * w;
                for (int x = xMin; x < xMax; x++)
                {
                    var d = dst[row + x];
                    dst[row + x] = new Color32(
                        (byte)((col.r * a + d.r * inv) / 255),
                        (byte)((col.g * a + d.g * inv) / 255),
                        (byte)((col.b * a + d.b * inv) / 255),
                        255);
                }
            }
        }

        static void BlitFrame(Color32[] dst, int dstW, int dstH, int dx, int dy, Color32[] src, int srcW, int srcH)
        {
            if (src == null) return;
            for (int y = 0; y < srcH; y++)
            {
                int ty = dy + y;
                if (ty < 0 || ty >= dstH) continue;
                Array.Copy(src, y * srcW, dst, ty * dstW + dx, srcW);
            }
        }

        // Minimal crisp 5x7 uppercase bitmap font (each byte encodes 5 columns MSB->LSB for rows top->bottom).
        static readonly Dictionary<char, byte[]> Font5x7 = new Dictionary<char, byte[]>
        {
            ['0'] = new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            ['1'] = new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            ['2'] = new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F },
            ['3'] = new byte[] { 0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E },
            ['4'] = new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            ['5'] = new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            ['6'] = new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E },
            ['7'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            ['8'] = new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            ['9'] = new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
            ['A'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            ['B'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            ['C'] = new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            ['D'] = new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C },
            ['E'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            ['F'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
            ['G'] = new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F },
            ['H'] = new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            ['I'] = new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            ['J'] = new byte[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C },
            ['K'] = new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
            ['L'] = new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            ['M'] = new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
            ['N'] = new byte[] { 0x11, 0x11, 0x19, 0x15, 0x13, 0x11, 0x11 },
            ['O'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ['P'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            ['Q'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D },
            ['R'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            ['S'] = new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            ['T'] = new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            ['U'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ['V'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
            ['W'] = new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
            ['X'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
            ['Y'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
            ['Z'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
            ['#'] = new byte[] { 0x0A, 0x0A, 0x1F, 0x0A, 0x1F, 0x0A, 0x0A },
            ['-'] = new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 },
            ['_'] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F },
            ['.'] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C },
            ['/'] = new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 },
            [':'] = new byte[] { 0x00, 0x0C, 0x0C, 0x00, 0x0C, 0x0C, 0x00 },
            [' '] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
        };

        static void DrawText(Color32[] dst, int w, int h, int x, int yBottom, string text, Color32 col, int scale)
        {
            if (string.IsNullOrEmpty(text)) return;
            int cursor = x;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (!Font5x7.TryGetValue(ch, out var rows)) rows = Font5x7[' '];
                for (int r = 0; r < 7; r++)
                {
                    byte bits = rows[r];
                    int py = yBottom + (6 - r) * scale;
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits & (1 << (4 - c))) == 0) continue;
                        int px = cursor + c * scale;
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int tx = px + sx, ty = py + sy;
                                if ((uint)tx < (uint)w && (uint)ty < (uint)h)
                                    dst[ty * w + tx] = col;
                            }
                    }
                }
                cursor += 6 * scale;
            }
        }
    }
}
