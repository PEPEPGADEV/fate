using System;

namespace Fbt.Tools
{
    /// <summary>
    /// BLP1 JPEG content (compression 0) without an external CLI: the shared JPEG header plus mip 0 form a
    /// baseline JPEG whose four raw components are BGRA (no YCbCr or Adobe transform), which Unity's
    /// LoadImage cannot read. Baseline Huffman only (SOF0/SOF1, any sampling, restart markers).
    /// </summary>
    public static class Wc3JpegDecoder
    {
        static readonly byte[] ZigZag =
        {
            0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
            12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
            35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
            58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
        };

        static readonly float[] IdctCos = BuildIdctTable();

        public static bool TryDecodeBlp1Jpeg(byte[] data, out int width, out int height, out byte[] rgba, out string error)
        {
            width = height = 0;
            rgba = null;
            error = null;
            if (data == null || data.Length < 160 || data[0] != 'B' || data[1] != 'L' || data[2] != 'P' || data[3] != '1')
            {
                error = "Not a valid BLP1 file";
                return false;
            }
            if (BitConverter.ToInt32(data, 4) != 0)
            {
                error = "BLP1 is not JPEG content";
                return false;
            }
            int alphaBits = BitConverter.ToInt32(data, 8);
            int mip0Off = BitConverter.ToInt32(data, 28);
            int mip0Size = BitConverter.ToInt32(data, 92);
            int headerSize = BitConverter.ToInt32(data, 156);
            if (headerSize < 0 || 160L + headerSize > data.Length || mip0Off < 0 || mip0Size <= 0 || (long)mip0Off + mip0Size > data.Length)
            {
                error = "Corrupt BLP1 JPEG header or mip0 range";
                return false;
            }
            var jpeg = new byte[headerSize + mip0Size];
            Buffer.BlockCopy(data, 160, jpeg, 0, headerSize);
            Buffer.BlockCopy(data, mip0Off, jpeg, headerSize, mip0Size);
            if (!TryDecodeRaw(jpeg, out width, out height, out int comps, out byte[] pixels, out error)) return false;

            int count = width * height;
            rgba = new byte[count * 4];
            for (int i = 0; i < count; i++)
            {
                int s = i * comps, d = i * 4;
                if (comps >= 3)
                {
                    rgba[d + 0] = pixels[s + 2];
                    rgba[d + 1] = pixels[s + 1];
                    rgba[d + 2] = pixels[s + 0];
                }
                else
                {
                    rgba[d + 0] = rgba[d + 1] = rgba[d + 2] = pixels[s];
                }
                rgba[d + 3] = comps >= 4 && alphaBits > 0 ? pixels[s + 3] : (byte)255;
            }
            return true;
        }

        sealed class Huffman
        {
            public readonly int[] MaxCode = new int[18];
            public readonly int[] ValPtr = new int[17];
            public readonly int[] MinCode = new int[17];
            public byte[] Values;
        }

        sealed class Component
        {
            public int Id, H, V, Tq, Td, Ta;
            public int BlocksW, BlocksH;
            public byte[] Plane;
            public int Pred;
        }

        /// <summary>Decodes a baseline JPEG to interleaved raw components (no colour transform).</summary>
        public static bool TryDecodeRaw(byte[] jpg, out int width, out int height, out int comps, out byte[] pixels, out string error)
        {
            width = height = comps = 0;
            pixels = null;
            error = null;
            try
            {
                var quant = new int[4][];
                var dcTables = new Huffman[4];
                var acTables = new Huffman[4];
                Component[] components = null;
                int restartInterval = 0, hMax = 1, vMax = 1, mcusX = 0, mcusY = 0;
                int pos = 0;
                if (jpg.Length < 4 || jpg[0] != 0xFF || jpg[1] != 0xD8) { error = "JPEG: missing SOI"; return false; }
                pos = 2;
                while (pos + 4 <= jpg.Length)
                {
                    if (jpg[pos] != 0xFF) { pos++; continue; }
                    int marker = jpg[pos + 1];
                    if (marker == 0xFF) { pos++; continue; }
                    if (marker == 0xD8 || (marker >= 0xD0 && marker <= 0xD7)) { pos += 2; continue; }
                    if (marker == 0xD9) break;
                    int len = (jpg[pos + 2] << 8) | jpg[pos + 3];
                    int seg = pos + 4, segEnd = pos + 2 + len;
                    switch (marker)
                    {
                        case 0xDB:
                            while (seg < segEnd)
                            {
                                int pq = jpg[seg] >> 4, tq = jpg[seg] & 15;
                                seg++;
                                var table = new int[64];
                                for (int i = 0; i < 64; i++)
                                {
                                    table[ZigZag[i]] = pq == 0 ? jpg[seg] : (jpg[seg] << 8) | jpg[seg + 1];
                                    seg += pq == 0 ? 1 : 2;
                                }
                                quant[tq & 3] = table;
                            }
                            break;
                        case 0xC4:
                            while (seg < segEnd)
                            {
                                int tc = jpg[seg] >> 4, th = jpg[seg] & 15;
                                seg++;
                                var counts = new int[17];
                                int total = 0;
                                for (int i = 1; i <= 16; i++) { counts[i] = jpg[seg++]; total += counts[i]; }
                                var values = new byte[total];
                                Buffer.BlockCopy(jpg, seg, values, 0, total);
                                seg += total;
                                var h = BuildHuffman(counts, values);
                                if (tc == 0) dcTables[th & 3] = h; else acTables[th & 3] = h;
                            }
                            break;
                        case 0xDD:
                            restartInterval = (jpg[seg] << 8) | jpg[seg + 1];
                            break;
                        case 0xC0:
                        case 0xC1:
                        {
                            if (jpg[seg] != 8) { error = "JPEG: only 8-bit precision"; return false; }
                            height = (jpg[seg + 1] << 8) | jpg[seg + 2];
                            width = (jpg[seg + 3] << 8) | jpg[seg + 4];
                            comps = jpg[seg + 5];
                            components = new Component[comps];
                            for (int c = 0; c < comps; c++)
                            {
                                int o = seg + 6 + c * 3;
                                components[c] = new Component { Id = jpg[o], H = jpg[o + 1] >> 4, V = jpg[o + 1] & 15, Tq = jpg[o + 2] & 3 };
                                hMax = Math.Max(hMax, components[c].H);
                                vMax = Math.Max(vMax, components[c].V);
                            }
                            mcusX = (width + 8 * hMax - 1) / (8 * hMax);
                            mcusY = (height + 8 * vMax - 1) / (8 * vMax);
                            foreach (var c in components)
                            {
                                c.BlocksW = mcusX * c.H;
                                c.BlocksH = mcusY * c.V;
                                c.Plane = new byte[c.BlocksW * 8 * c.BlocksH * 8];
                            }
                            break;
                        }
                        case 0xC2:
                        case 0xC3:
                        case 0xC5:
                        case 0xC6:
                        case 0xC7:
                        case 0xC9:
                        case 0xCA:
                        case 0xCB:
                        case 0xCD:
                        case 0xCE:
                        case 0xCF:
                            error = $"JPEG: unsupported frame type 0x{marker:X2} (baseline only)";
                            return false;
                        case 0xDA:
                        {
                            if (components == null) { error = "JPEG: SOS before SOF"; return false; }
                            int ns = jpg[seg];
                            var scan = new Component[ns];
                            for (int i = 0; i < ns; i++)
                            {
                                int cid = jpg[seg + 1 + i * 2];
                                var c = Array.Find(components, x => x.Id == cid);
                                if (c == null) { error = "JPEG: scan references unknown component"; return false; }
                                c.Td = jpg[seg + 2 + i * 2] >> 4;
                                c.Ta = jpg[seg + 2 + i * 2] & 15;
                                scan[i] = c;
                            }
                            pos = DecodeScan(jpg, segEnd, scan, quant, dcTables, acTables, restartInterval, mcusX, mcusY, width, height, hMax, vMax);
                            continue;
                        }
                    }
                    pos = segEnd;
                }

                if (components == null) { error = "JPEG: no frame"; return false; }
                pixels = new byte[width * height * comps];
                for (int c = 0; c < comps; c++)
                {
                    var comp = components[c];
                    int planeW = comp.BlocksW * 8;
                    for (int y = 0; y < height; y++)
                    {
                        int sy = y * comp.V / vMax;
                        for (int x = 0; x < width; x++)
                        {
                            int sx = x * comp.H / hMax;
                            pixels[(y * width + x) * comps + c] = comp.Plane[sy * planeW + sx];
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = "JPEG: " + ex.Message;
                return false;
            }
        }

        static Huffman BuildHuffman(int[] counts, byte[] values)
        {
            var h = new Huffman { Values = values };
            int code = 0, k = 0;
            for (int len = 1; len <= 16; len++)
            {
                h.ValPtr[len] = k;
                h.MinCode[len] = code;
                code += counts[len];
                k += counts[len];
                h.MaxCode[len] = counts[len] > 0 ? code - 1 : -1;
                code <<= 1;
            }
            h.MaxCode[17] = int.MaxValue;
            return h;
        }

        sealed class BitReader
        {
            readonly byte[] data;
            readonly int end;
            public int Pos;
            int bits, count;

            public BitReader(byte[] data, int start, int end) { this.data = data; Pos = start; this.end = end; }

            public int Bit()
            {
                if (count == 0)
                {
                    int b = 0;
                    if (Pos < end)
                    {
                        b = data[Pos];
                        if (b == 0xFF)
                        {
                            int next = Pos + 1 < end ? data[Pos + 1] : 0;
                            if (next == 0x00) Pos += 2;
                            else b = 0; // marker: feed zeros, leave Pos on it
                        }
                        else Pos++;
                    }
                    bits = b;
                    count = 8;
                }
                count--;
                return (bits >> count) & 1;
            }

            public int Receive(int n)
            {
                int v = 0;
                for (int i = 0; i < n; i++) v = (v << 1) | Bit();
                return v;
            }

            public int Decode(Huffman h)
            {
                int code = 0;
                for (int len = 1; len <= 16; len++)
                {
                    code = (code << 1) | Bit();
                    if (h.MaxCode[len] >= 0 && code <= h.MaxCode[len])
                        return h.Values[h.ValPtr[len] + code - h.MinCode[len]];
                }
                return 0;
            }

            public void Restart()
            {
                count = 0;
                while (Pos + 1 < end && !(data[Pos] == 0xFF && data[Pos + 1] >= 0xD0 && data[Pos + 1] <= 0xD7)) Pos++;
                if (Pos + 1 < end) Pos += 2;
            }

            public int MarkerPos()
            {
                int p = Pos;
                while (p + 1 < data.Length && !(data[p] == 0xFF && data[p + 1] != 0x00 && (data[p + 1] < 0xD0 || data[p + 1] > 0xD7))) p++;
                return p;
            }
        }

        static int Extend(int v, int n) => n == 0 ? 0 : v < (1 << (n - 1)) ? v - (1 << n) + 1 : v;

        static int DecodeScan(byte[] jpg, int start, Component[] scan, int[][] quant, Huffman[] dc, Huffman[] ac,
            int restartInterval, int mcusX, int mcusY, int width, int height, int hMax, int vMax)
        {
            var reader = new BitReader(jpg, start, jpg.Length);
            var coef = new int[64];
            var block = new float[64];
            foreach (var c in scan) c.Pred = 0;
            bool single = scan.Length == 1;
            int unitsX, unitsY;
            if (single)
            {
                var c = scan[0];
                unitsX = (int)Math.Ceiling(Math.Ceiling(width * (double)c.H / hMax) / 8.0);
                unitsY = (int)Math.Ceiling(Math.Ceiling(height * (double)c.V / vMax) / 8.0);
            }
            else
            {
                unitsX = mcusX;
                unitsY = mcusY;
            }
            int total = unitsX * unitsY, done = 0;
            for (int my = 0; my < unitsY; my++)
            {
                for (int mx = 0; mx < unitsX; mx++)
                {
                    if (restartInterval > 0 && done > 0 && done % restartInterval == 0)
                    {
                        reader.Restart();
                        foreach (var c in scan) c.Pred = 0;
                    }
                    foreach (var c in scan)
                    {
                        int bh = single ? 1 : c.V, bw = single ? 1 : c.H;
                        for (int by = 0; by < bh; by++)
                        for (int bx = 0; bx < bw; bx++)
                        {
                            DecodeBlock(reader, c, dc[c.Td], ac[c.Ta], quant[c.Tq], coef);
                            int blockX = single ? mx : mx * c.H + bx;
                            int blockY = single ? my : my * c.V + by;
                            if (blockX < c.BlocksW && blockY < c.BlocksH) Idct(coef, block, c.Plane, c.BlocksW * 8, blockX * 8, blockY * 8);
                        }
                    }
                    done++;
                }
            }
            return done == total ? reader.MarkerPos() : jpg.Length;
        }

        static void DecodeBlock(BitReader r, Component c, Huffman dc, Huffman ac, int[] q, int[] coef)
        {
            Array.Clear(coef, 0, 64);
            int s = r.Decode(dc);
            int diff = s == 0 ? 0 : Extend(r.Receive(s), s);
            c.Pred += diff;
            coef[0] = c.Pred * q[0];
            for (int k = 1; k < 64;)
            {
                int rs = r.Decode(ac);
                int run = rs >> 4, size = rs & 15;
                if (size == 0)
                {
                    if (run == 15) { k += 16; continue; }
                    break;
                }
                k += run;
                if (k > 63) break;
                int z = ZigZag[k];
                coef[z] = Extend(r.Receive(size), size) * q[z];
                k++;
            }
        }

        static float[] BuildIdctTable()
        {
            var t = new float[64];
            for (int x = 0; x < 8; x++)
            for (int u = 0; u < 8; u++)
                t[x * 8 + u] = (float)((u == 0 ? Math.Sqrt(0.5) : 1.0) * Math.Cos((2 * x + 1) * u * Math.PI / 16.0));
            return t;
        }

        // Separable float IDCT (rows then columns), level shift +128, clamp.
        static void Idct(int[] coef, float[] tmp, byte[] plane, int stride, int ox, int oy)
        {
            for (int v = 0; v < 8; v++)
            for (int x = 0; x < 8; x++)
            {
                float sum = 0f;
                int row = v * 8;
                for (int u = 0; u < 8; u++) sum += IdctCos[x * 8 + u] * coef[row + u];
                tmp[row + x] = sum * 0.5f;
            }
            for (int x = 0; x < 8; x++)
            for (int y = 0; y < 8; y++)
            {
                float sum = 0f;
                for (int v = 0; v < 8; v++) sum += IdctCos[y * 8 + v] * tmp[v * 8 + x];
                int val = (int)Math.Round(sum * 0.5f + 128f);
                plane[(oy + y) * stride + ox + x] = (byte)(val < 0 ? 0 : val > 255 ? 255 : val);
            }
        }
    }
}
