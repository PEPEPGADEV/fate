using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Fbt.Tools
{
    /// <summary>
    /// Converts Warcraft III textures (.blp, .dds, .tga, .png) to top-down 8-bit RGBA .png files,
    /// preserving RGB channels in alpha=0 texels for additive/modulated VFX shaders.
    /// </summary>
    public static class Wc3BlpDecoder
    {
        static readonly uint[] CrcTable = BuildCrcTable();

        public static bool ConvertToPng(
            string sourceExt,
            byte[] sourceBytes,
            string sourceFilePath,
            string outputPngPath,
            string blpCliPath,
            out string error)
        {
            error = null;
            string dir = Path.GetDirectoryName(outputPngPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            string ext = (sourceExt ?? "").ToLowerInvariant();
            if (ext == ".png")
            {
                File.WriteAllBytes(outputPngPath, sourceBytes);
                return true;
            }

            if (ext == ".blp")
            {
                bool hasCli = !string.IsNullOrEmpty(blpCliPath) && File.Exists(blpCliPath);
                string cliErr = null;
                if (hasCli && TryRunBlpCli(blpCliPath, sourceBytes, sourceFilePath, outputPngPath, out cliErr))
                    return true;

                if (TryDecodeBlp1Paletted(sourceBytes, out int bw, out int bh, out byte[] bRgba, out string blpErr)
                    || Wc3JpegDecoder.TryDecodeBlp1Jpeg(sourceBytes, out bw, out bh, out bRgba, out blpErr))
                {
                    WritePngTopDown(outputPngPath, bw, bh, bRgba);
                    return true;
                }

                error = hasCli
                    ? $"blp-cli failed ({cliErr}); fallback failed ({blpErr})"
                    : blpErr;
                return false;
            }

            if (ext == ".dds")
            {
                if (!TryDecodeDds(sourceBytes, out int dw, out int dh, out byte[] dRgba, out error))
                    return false;
                WritePngTopDown(outputPngPath, dw, dh, dRgba);
                return true;
            }

            if (ext == ".tga")
            {
                if (!TryDecodeTga(sourceBytes, out int tw, out int th, out byte[] tRgba, out error))
                    return false;
                WritePngTopDown(outputPngPath, tw, th, tRgba);
                return true;
            }

            error = $"Unsupported texture extension '{ext}'";
            return false;
        }

        static bool TryRunBlpCli(string cliPath, byte[] bytes, string diskPath, string outputPngPath, out string error)
        {
            error = null;
            string tempInput = null;
            try
            {
                string inputPath = diskPath;
                if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
                {
                    tempInput = Path.Combine(Path.GetTempPath(), "fbt_wc3_" + Guid.NewGuid().ToString("N") + ".blp");
                    File.WriteAllBytes(tempInput, bytes);
                    inputPath = tempInput;
                }

                if (File.Exists(outputPngPath)) File.Delete(outputPngPath);
                var psi = new ProcessStartInfo(cliPath, $"to-png \"{inputPath}\" \"{outputPngPath}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                using var p = Process.Start(psi);
                var stderr = new StringBuilder();
                p.OutputDataReceived += (s, e) => { };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } error = "blp-cli timed out"; return false; }
                p.WaitForExit();
                if (p.ExitCode == 0 && File.Exists(outputPngPath)) return true;
                error = $"exit {p.ExitCode}: {stderr.ToString().Trim()}";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (tempInput != null && File.Exists(tempInput))
                {
                    try { File.Delete(tempInput); } catch { }
                }
            }
        }

        public static bool TryDecodeBlp1Paletted(byte[] data, out int width, out int height, out byte[] rgba, out string error)
        {
            width = height = 0;
            rgba = null;
            error = null;
            if (data == null || data.Length < 156 + 1024 || data[0] != 'B' || data[1] != 'L' || data[2] != 'P' || data[3] != '1')
            {
                error = "Not a valid BLP1 file";
                return false;
            }

            int content = BitConverter.ToInt32(data, 4);
            if (content != 1)
            {
                error = $"BLP1 content={content} (JPEG) requires blp-cli";
                return false;
            }

            int alphaBits = BitConverter.ToInt32(data, 8);
            width = BitConverter.ToInt32(data, 12);
            height = BitConverter.ToInt32(data, 16);
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
            {
                error = "Corrupt BLP1 paletted dimensions or mip0 offset";
                return false;
            }
            int pictureType = BitConverter.ToInt32(data, 20);
            int mip0Off = BitConverter.ToInt32(data, 28);
            int mip0Size = BitConverter.ToInt32(data, 92);
            int pixelCount = width * height;
            if (mip0Off < 0 || (long)mip0Off + pixelCount > data.Length)
            {
                error = "Corrupt BLP1 paletted dimensions or mip0 offset";
                return false;
            }
            if (pictureType == 5 || (mip0Size > 0 && mip0Size <= pixelCount))
                alphaBits = 0;

            const int paletteOff = 156;
            int alphaOff = mip0Off + pixelCount;
            rgba = new byte[pixelCount * 4];
            for (int i = 0; i < pixelCount; i++)
            {
                int pal = paletteOff + data[mip0Off + i] * 4;
                int dst = i * 4;
                rgba[dst + 0] = data[pal + 2]; // R (palette is BGRA)
                rgba[dst + 1] = data[pal + 1]; // G
                rgba[dst + 2] = data[pal + 0]; // B
                byte a = 255;
                if (alphaBits == 8 && alphaOff + i < data.Length)
                    a = data[alphaOff + i];
                else if (alphaBits == 4 && alphaOff + (i >> 1) < data.Length)
                    a = (byte)((((i & 1) == 0 ? data[alphaOff + (i >> 1)] : data[alphaOff + (i >> 1)] >> 4) & 0x0F) * 17);
                else if (alphaBits == 1 && alphaOff + (i >> 3) < data.Length)
                    a = ((data[alphaOff + (i >> 3)] >> (i & 7)) & 1) != 0 ? (byte)255 : (byte)0;
                rgba[dst + 3] = a;
            }
            return true;
        }

        public static bool TryDecodeDds(byte[] data, out int width, out int height, out byte[] rgba, out string error)
        {
            width = height = 0;
            rgba = null;
            error = null;
            if (data == null || data.Length < 128 || data[0] != 'D' || data[1] != 'D' || data[2] != 'S' || data[3] != ' ')
            {
                error = "Invalid DDS header";
                return false;
            }

            height = BitConverter.ToInt32(data, 12);
            width = BitConverter.ToInt32(data, 16);
            if (width <= 0 || height <= 0) { error = "Invalid DDS dimensions"; return false; }

            uint pfFlags = BitConverter.ToUInt32(data, 80);
            string fourCC = (pfFlags & 0x4u) != 0 ? Encoding.ASCII.GetString(data, 84, 4) : "";
            uint rgbBits = BitConverter.ToUInt32(data, 88);
            uint rMask = BitConverter.ToUInt32(data, 92);
            uint gMask = BitConverter.ToUInt32(data, 96);
            uint bMask = BitConverter.ToUInt32(data, 100);
            uint aMask = BitConverter.ToUInt32(data, 104);

            int pos = 128;
            uint dxgi = 0;
            if (fourCC == "DX10")
            {
                if (data.Length < 148) { error = "Truncated DX10 DDS header"; return false; }
                dxgi = BitConverter.ToUInt32(data, 128);
                pos = 148;
            }

            if (fourCC == "DXT1" || dxgi == 70 || dxgi == 71 || dxgi == 72)
                return DecodeBc123(data, pos, width, height, mode: 1, out rgba, out error);
            if (fourCC == "DXT3" || dxgi == 73 || dxgi == 74 || dxgi == 75)
                return DecodeBc123(data, pos, width, height, mode: 2, out rgba, out error);
            if (fourCC == "DXT5" || dxgi == 76 || dxgi == 77 || dxgi == 78)
                return DecodeBc123(data, pos, width, height, mode: 3, out rgba, out error);
            if (fourCC == "ATI1" || fourCC == "BC4U" || dxgi == 79 || dxgi == 80 || dxgi == 81)
                return DecodeBc45(data, pos, width, height, twoChannel: false, out rgba, out error);
            if (fourCC == "ATI2" || fourCC == "BC5U" || dxgi == 82 || dxgi == 83 || dxgi == 84)
                return DecodeBc45(data, pos, width, height, twoChannel: true, out rgba, out error);

            if (dxgi >= 27 && dxgi <= 32)
                return DecodeUncompressed(data, pos, width, height, 32, 0x000000FFu, 0x0000FF00u, 0x00FF0000u, 0xFF000000u, false, out rgba, out error);
            if (dxgi == 87 || dxgi == 90 || dxgi == 91)
                return DecodeUncompressed(data, pos, width, height, 32, 0x00FF0000u, 0x0000FF00u, 0x000000FFu, 0xFF000000u, false, out rgba, out error);
            if (dxgi == 88 || dxgi == 92 || dxgi == 93)
                return DecodeUncompressed(data, pos, width, height, 32, 0x00FF0000u, 0x0000FF00u, 0x000000FFu, 0u, false, out rgba, out error);
            if (dxgi >= 60 && dxgi <= 62)
                return DecodeUncompressed(data, pos, width, height, 8, 0xFFu, 0u, 0u, 0u, true, out rgba, out error);

            if ((pfFlags & 0x40u) != 0 || (pfFlags & 0x20000u) != 0 || (pfFlags & 0x2u) != 0)
            {
                bool lum = (pfFlags & 0x20000u) != 0;
                uint effAMask = (pfFlags & 0x1u) != 0 || (pfFlags & 0x2u) != 0 ? aMask : 0u;
                return DecodeUncompressed(data, pos, width, height, (int)rgbBits, rMask, gMask, bMask, effAMask, lum, out rgba, out error);
            }

#if UNITY_5_3_OR_NEWER
            if (dxgi == 97 || dxgi == 98 || dxgi == 99)
                return DecodeBc7Unity(data, pos, width, height, out rgba, out error);
#endif
            error = $"Unsupported DDS format (fourCC='{fourCC}', dxgi={dxgi}, pfFlags=0x{pfFlags:X})";
            return false;
        }

        static bool DecodeBc123(byte[] dds, int pos, int width, int height, int mode, out byte[] rgba, out string error)
        {
            error = null;
            int bw = Math.Max(1, (width + 3) / 4), bh = Math.Max(1, (height + 3) / 4);
            int blockBytes = mode == 1 ? 8 : 16;
            if (pos + bw * bh * blockBytes > dds.Length)
            {
                rgba = null;
                error = "Truncated BC1/BC2/BC3 mip0 payload";
                return false;
            }

            rgba = new byte[width * height * 4];
            byte[] aLut = new byte[8];
            byte[] cr = new byte[4], cg = new byte[4], cb = new byte[4], ca = new byte[4];

            for (int by = 0; by < bh; by++)
            {
                for (int bx = 0; bx < bw; bx++)
                {
                    ulong alphaBits = 0;
                    if (mode == 2)
                    {
                        alphaBits = BitConverter.ToUInt64(dds, pos);
                        pos += 8;
                    }
                    else if (mode == 3)
                    {
                        aLut[0] = dds[pos];
                        aLut[1] = dds[pos + 1];
                        if (aLut[0] > aLut[1])
                            for (int i = 1; i <= 6; i++) aLut[i + 1] = (byte)(((7 - i) * aLut[0] + i * aLut[1] + 3) / 7);
                        else
                        {
                            for (int i = 1; i <= 4; i++) aLut[i + 1] = (byte)(((5 - i) * aLut[0] + i * aLut[1] + 2) / 5);
                            aLut[6] = 0;
                            aLut[7] = 255;
                        }
                        for (int i = 0; i < 6; i++) alphaBits |= ((ulong)dds[pos + 2 + i]) << (8 * i);
                        pos += 8;
                    }

                    ushort c0 = BitConverter.ToUInt16(dds, pos);
                    ushort c1 = BitConverter.ToUInt16(dds, pos + 2);
                    uint colorBits = BitConverter.ToUInt32(dds, pos + 4);
                    pos += 8;

                    Unpack565(c0, out cr[0], out cg[0], out cb[0]);
                    Unpack565(c1, out cr[1], out cg[1], out cb[1]);
                    ca[0] = ca[1] = ca[2] = ca[3] = 255;
                    if (mode != 1 || c0 > c1)
                    {
                        cr[2] = (byte)((2 * cr[0] + cr[1] + 1) / 3);
                        cg[2] = (byte)((2 * cg[0] + cg[1] + 1) / 3);
                        cb[2] = (byte)((2 * cb[0] + cb[1] + 1) / 3);
                        cr[3] = (byte)((cr[0] + 2 * cr[1] + 1) / 3);
                        cg[3] = (byte)((cg[0] + 2 * cg[1] + 1) / 3);
                        cb[3] = (byte)((cb[0] + 2 * cb[1] + 1) / 3);
                    }
                    else
                    {
                        cr[2] = (byte)((cr[0] + cr[1]) / 2);
                        cg[2] = (byte)((cg[0] + cg[1]) / 2);
                        cb[2] = (byte)((cb[0] + cb[1]) / 2);
                        cr[3] = cg[3] = cb[3] = ca[3] = 0;
                    }

                    for (int py = 0; py < 4; py++)
                    {
                        int y = by * 4 + py;
                        if (y >= height) continue;
                        for (int px = 0; px < 4; px++)
                        {
                            int x = bx * 4 + px;
                            if (x >= width) continue;
                            int idx = py * 4 + px;
                            int ci = (int)((colorBits >> (2 * idx)) & 3u);
                            int dst = (y * width + x) * 4;
                            rgba[dst + 0] = cr[ci];
                            rgba[dst + 1] = cg[ci];
                            rgba[dst + 2] = cb[ci];
                            rgba[dst + 3] = mode == 1 ? ca[ci]
                                : mode == 2 ? (byte)(((alphaBits >> (4 * idx)) & 0xFUL) * 17UL)
                                : aLut[(int)((alphaBits >> (3 * idx)) & 7UL)];
                        }
                    }
                }
            }
            return true;
        }

        static bool DecodeBc45(byte[] dds, int pos, int width, int height, bool twoChannel, out byte[] rgba, out string error)
        {
            error = null;
            int bw = Math.Max(1, (width + 3) / 4), bh = Math.Max(1, (height + 3) / 4);
            int blockBytes = twoChannel ? 16 : 8;
            if (pos + bw * bh * blockBytes > dds.Length) { rgba = null; error = "Truncated BC4/BC5 payload"; return false; }

            rgba = new byte[width * height * 4];
            byte[] rBlock = new byte[16], gBlock = new byte[16];
            for (int by = 0; by < bh; by++)
            {
                for (int bx = 0; bx < bw; bx++)
                {
                    UnpackBc4Block(dds, pos, rBlock);
                    pos += 8;
                    if (twoChannel) { UnpackBc4Block(dds, pos, gBlock); pos += 8; }
                    for (int py = 0; py < 4; py++)
                    {
                        int y = by * 4 + py;
                        if (y >= height) continue;
                        for (int px = 0; px < 4; px++)
                        {
                            int x = bx * 4 + px;
                            if (x >= width) continue;
                            int idx = py * 4 + px;
                            int dst = (y * width + x) * 4;
                            byte rv = rBlock[idx];
                            rgba[dst + 0] = rv;
                            rgba[dst + 1] = twoChannel ? gBlock[idx] : rv;
                            rgba[dst + 2] = twoChannel ? (byte)0 : rv;
                            rgba[dst + 3] = 255;
                        }
                    }
                }
            }
            return true;
        }

        static void UnpackBc4Block(byte[] src, int pos, byte[] dst16)
        {
            byte c0 = src[pos], c1 = src[pos + 1];
            byte[] lut = new byte[8];
            lut[0] = c0; lut[1] = c1;
            if (c0 > c1) for (int i = 1; i <= 6; i++) lut[i + 1] = (byte)(((7 - i) * c0 + i * c1 + 3) / 7);
            else { for (int i = 1; i <= 4; i++) lut[i + 1] = (byte)(((5 - i) * c0 + i * c1 + 2) / 5); lut[6] = 0; lut[7] = 255; }
            ulong bits = 0;
            for (int i = 0; i < 6; i++) bits |= ((ulong)src[pos + 2 + i]) << (8 * i);
            for (int i = 0; i < 16; i++) dst16[i] = lut[(int)((bits >> (3 * i)) & 7UL)];
        }

        static bool DecodeUncompressed(byte[] data, int pos, int width, int height, int bpp,
            uint rMask, uint gMask, uint bMask, uint aMask, bool luminance, out byte[] rgba, out string error)
        {
            error = null;
            int bytesPerPixel = bpp / 8;
            if (bytesPerPixel < 1 || bytesPerPixel > 4 || width > 16384 || height > 16384)
            {
                rgba = null;
                error = $"Invalid uncompressed DDS bpp={bpp}";
                return false;
            }
            int rowBytes = width * bytesPerPixel;
            uint ddsFlags = BitConverter.ToUInt32(data, 8);
            int pitchOrLinear = BitConverter.ToInt32(data, 20);
            int rowStride = (ddsFlags & 0x8u) != 0 && pitchOrLinear >= rowBytes ? pitchOrLinear : rowBytes;
            if ((long)pos + (long)(height - 1) * rowStride + rowBytes > data.Length)
            {
                rgba = null;
                error = $"Invalid uncompressed DDS bpp={bpp}";
                return false;
            }
            rgba = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int rowPos = pos + y * rowStride;
                int dstRow = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    uint v = 0;
                    int pxPos = rowPos + x * bytesPerPixel;
                    for (int b = 0; b < bytesPerPixel; b++) v |= (uint)data[pxPos + b] << (8 * b);
                    byte r = ExtractChannel(v, rMask, 0);
                    int dst = dstRow + x * 4;
                    rgba[dst + 0] = r;
                    rgba[dst + 1] = luminance ? r : ExtractChannel(v, gMask, 0);
                    rgba[dst + 2] = luminance ? r : ExtractChannel(v, bMask, 0);
                    rgba[dst + 3] = aMask != 0 ? ExtractChannel(v, aMask, 255) : (byte)255;
                }
            }
            return true;
        }

        static byte ExtractChannel(uint pixel, uint mask, byte fallback)
        {
            if (mask == 0) return fallback;
            int shift = 0;
            uint m = mask;
            while ((m & 1u) == 0) { m >>= 1; shift++; }
            uint val = (pixel & mask) >> shift;
            return (byte)((val * 255u + (m >> 1)) / m);
        }

#if UNITY_5_3_OR_NEWER
        static bool DecodeBc7Unity(byte[] dds, int pos, int width, int height, out byte[] rgba, out string error)
        {
            error = null;
            int mip0Bytes = Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4) * 16;
            if (pos + mip0Bytes > dds.Length) { rgba = null; error = "Truncated BC7 mip0 payload"; return false; }
            byte[] mip0 = new byte[mip0Bytes];
            Buffer.BlockCopy(dds, pos, mip0, 0, mip0Bytes);
            var tex = new UnityEngine.Texture2D(width, height, UnityEngine.TextureFormat.BC7, false, false);
            try
            {
                tex.LoadRawTextureData(mip0);
                tex.Apply(false, false);
                var cols = tex.GetPixels32();
                rgba = new byte[cols.Length * 4];
                for (int i = 0; i < cols.Length; i++)
                {
                    int o = i * 4;
                    rgba[o] = cols[i].r; rgba[o + 1] = cols[i].g; rgba[o + 2] = cols[i].b; rgba[o + 3] = cols[i].a;
                }
                return true;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
#endif

        public static bool TryDecodeTga(byte[] data, out int width, out int height, out byte[] rgba, out string error)
        {
            width = height = 0;
            rgba = null;
            error = null;
            if (data == null || data.Length < 18) { error = "Truncated TGA header"; return false; }

            int idLen = data[0], cmapType = data[1], imgType = data[2];
            int cmapLen = BitConverter.ToUInt16(data, 5), cmapBits = data[7];
            width = BitConverter.ToUInt16(data, 12);
            height = BitConverter.ToUInt16(data, 14);
            int bpp = data[16], desc = data[17];
            if (width <= 0 || height <= 0 || (bpp != 8 && bpp != 24 && bpp != 32))
            {
                error = $"Unsupported TGA ({width}x{height}, type={imgType}, bpp={bpp})";
                return false;
            }

            bool rle = imgType == 10 || imgType == 11;
            bool gray = imgType == 3 || imgType == 11;
            if (imgType != 2 && imgType != 3 && imgType != 10 && imgType != 11)
            {
                error = $"Unsupported TGA imageType={imgType}";
                return false;
            }

            int pos = 18 + idLen + (cmapType != 0 ? cmapLen * ((cmapBits + 7) / 8) : 0);
            int bytesPerPixel = bpp / 8;
            bool topOrigin = (desc & 0x20) != 0;
            bool rightOrigin = (desc & 0x10) != 0;
            int w = width, h = height;
            byte[] dstRgba = new byte[w * h * 4];
            int total = w * h, idx = 0;

            void WritePixel(int srcOff)
            {
                int rawX = idx % w, rawY = idx / w;
                int x = rightOrigin ? w - 1 - rawX : rawX;
                int y = topOrigin ? rawY : h - 1 - rawY;
                int dst = (y * w + x) * 4;
                if (gray)
                {
                    byte g = data[srcOff];
                    dstRgba[dst] = g; dstRgba[dst + 1] = g; dstRgba[dst + 2] = g; dstRgba[dst + 3] = 255;
                }
                else
                {
                    dstRgba[dst] = data[srcOff + 2];
                    dstRgba[dst + 1] = data[srcOff + 1];
                    dstRgba[dst + 2] = data[srcOff];
                    dstRgba[dst + 3] = bytesPerPixel == 4 ? data[srcOff + 3] : (byte)255;
                }
                idx++;
            }

            if (!rle)
            {
                if (pos + total * bytesPerPixel > data.Length) { error = "Truncated TGA pixel data"; return false; }
                for (int i = 0; i < total; i++) { WritePixel(pos); pos += bytesPerPixel; }
            }
            else
            {
                while (idx < total && pos < data.Length)
                {
                    byte hdr = data[pos++];
                    int count = (hdr & 0x7F) + 1;
                    if ((hdr & 0x80) != 0)
                    {
                        if (pos + bytesPerPixel > data.Length) { error = "Truncated TGA RLE packet"; return false; }
                        for (int k = 0; k < count && idx < total; k++) WritePixel(pos);
                        pos += bytesPerPixel;
                    }
                    else
                    {
                        if (pos + count * bytesPerPixel > data.Length) { error = "Truncated TGA raw packet"; return false; }
                        for (int k = 0; k < count && idx < total; k++) { WritePixel(pos); pos += bytesPerPixel; }
                    }
                }
            }
            if (idx != total) { error = "Incomplete TGA pixel stream"; return false; }
            rgba = dstRgba;
            return true;
        }

        static void Unpack565(ushort c, out byte r, out byte g, out byte b)
        {
            int rv = (c >> 11) & 31, gv = (c >> 5) & 63, bv = c & 31;
            r = (byte)((rv << 3) | (rv >> 2));
            g = (byte)((gv << 2) | (gv >> 4));
            b = (byte)((bv << 3) | (bv >> 2));
        }

        public static void WritePngTopDown(string outputPngPath, int width, int height, byte[] topDownRgba)
        {
            int rowStride = width * 4;
            byte[] rawScanlines = new byte[height * (1 + rowStride)];
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(topDownRgba, y * rowStride, rawScanlines, y * (1 + rowStride) + 1, rowStride);

            uint adler = ComputeAdler32(rawScanlines);
            byte[] idatPayload;
            using (var zms = new MemoryStream())
            {
                zms.WriteByte(0x78);
                zms.WriteByte(0x9C);
                using (var ds = new DeflateStream(zms, CompressionLevel.Fastest, leaveOpen: true))
                    ds.Write(rawScanlines, 0, rawScanlines.Length);
                WriteBE32(zms, adler);
                idatPayload = zms.ToArray();
            }

            using var fs = new FileStream(outputPngPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);

            byte[] ihdr = new byte[13];
            PutBE32(ihdr, 0, (uint)width);
            PutBE32(ihdr, 4, (uint)height);
            ihdr[8] = 8; // bit depth
            ihdr[9] = 6; // RGBA
            WritePngChunk(fs, "IHDR", ihdr);
            WritePngChunk(fs, "IDAT", idatPayload);
            WritePngChunk(fs, "IEND", Array.Empty<byte>());
        }

        static void WritePngChunk(Stream s, string type, byte[] payload)
        {
            WriteBE32(s, (uint)payload.Length);
            byte[] typeBytes = Encoding.ASCII.GetBytes(type);
            s.Write(typeBytes, 0, 4);
            if (payload.Length > 0) s.Write(payload, 0, payload.Length);
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < 4; i++) crc = CrcTable[(crc ^ typeBytes[i]) & 0xFFu] ^ (crc >> 8);
            for (int i = 0; i < payload.Length; i++) crc = CrcTable[(crc ^ payload[i]) & 0xFFu] ^ (crc >> 8);
            WriteBE32(s, crc ^ 0xFFFFFFFFu);
        }

        static uint ComputeAdler32(byte[] data)
        {
            uint s1 = 1u, s2 = 0u;
            int i = 0;
            while (i < data.Length)
            {
                int end = Math.Min(data.Length, i + 5552);
                for (; i < end; i++) { s1 += data[i]; s2 += s1; }
                s1 %= 65521u;
                s2 %= 65521u;
            }
            return (s2 << 16) | s1;
        }

        static uint[] BuildCrcTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1u) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        static void PutBE32(byte[] b, int o, uint v)
        {
            b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
        }

        static void WriteBE32(Stream s, uint v)
        {
            s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v);
        }
    }
}
