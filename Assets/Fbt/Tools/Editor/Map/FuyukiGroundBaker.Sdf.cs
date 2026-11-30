using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiGroundBaker
    {
        static void PaintWoodlandTrails(bool[] paved, bool[] dirt, bool[] pebbles, bool[] roadMask)
        {
            // Trail 1: Main Sakura Castle Alley (Miyama SW Road -> Castle Road Threshold)
            PaintPolylineTrail(paved, dirt, pebbles, roadMask, new[]
            {
                new Vector2(-65.40f, -7.20f),
                new Vector2(-69.00f, -7.40f),
                new Vector2(-73.50f, -7.45f),
                new Vector2(-77.80f, -7.00f),
                new Vector2(-81.90f, -6.50f),
            }, dirtHalfW: 1.45f, pebHalfW: 1.88f);

            // Trail 2: Temple-to-Castle Trail (South Forecourt Plaza -> Main Sakura Alley)
            PaintPolylineTrail(paved, dirt, pebbles, roadMask, new[]
            {
                new Vector2(-77.36f,  1.80f),
                new Vector2(-77.20f, -1.20f),
                new Vector2(-77.60f, -4.40f),
                new Vector2(-78.60f, -6.85f),
            }, dirtHalfW: 1.20f, pebHalfW: 1.60f);

            // Trail 3: South Grove Trail (SW Pocket Park edge -> Castle Road Threshold)
            PaintPolylineTrail(paved, dirt, pebbles, roadMask, new[]
            {
                new Vector2(-61.50f, -12.60f),
                new Vector2(-66.00f, -13.10f),
                new Vector2(-71.50f, -12.80f),
                new Vector2(-76.40f, -11.40f),
                new Vector2(-79.80f,  -8.50f),
                new Vector2(-81.90f,  -6.80f),
            }, dirtHalfW: 1.15f, pebHalfW: 1.55f);

            // Trail 4: School-to-Road Connector (East Connector Walk -> Main Sakura Alley)
            PaintPolylineTrail(paved, dirt, pebbles, roadMask, new[]
            {
                new Vector2(-69.80f,  2.80f),
                new Vector2(-68.50f, -1.50f),
                new Vector2(-67.40f, -5.00f),
                new Vector2(-66.20f, -7.20f),
            }, dirtHalfW: 1.05f, pebHalfW: 1.42f);
        }

        static void PaintPolylineTrail(
            bool[] paved, bool[] dirt, bool[] pebbles, bool[] roadMask,
            Vector2[] pts, float dirtHalfW, float pebHalfW)
        {
            if (pts == null || pts.Length < 2) return;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < pts.Length; i++)
            {
                if (pts[i].x < minX) minX = pts[i].x;
                if (pts[i].x > maxX) maxX = pts[i].x;
                if (pts[i].y < minZ) minZ = pts[i].y;
                if (pts[i].y > maxZ) maxZ = pts[i].y;
            }
            float pad = pebHalfW + 0.5f;
            int px0 = Mathf.Max(0, WorldXToPix(minX - pad));
            int px1 = Mathf.Min(Width - 1, WorldXToPix(maxX + pad));
            int py0 = Mathf.Max(0, WorldZToPix(minZ - pad));
            int py1 = Mathf.Min(Height - 1, WorldZToPix(maxZ + pad));
            float dirt2 = dirtHalfW * dirtHalfW;
            float peb2 = pebHalfW * pebHalfW;

            for (int py = py0; py <= py1; py++)
            {
                float wz = PixToWorldZ(py);
                int row = py * Width;
                for (int px = px0; px <= px1; px++)
                {
                    int idx = row + px;
                    if (paved[idx] || roadMask[idx]) continue;
                    var p = new Vector2(PixToWorldX(px), wz);
                    float bestD2 = float.MaxValue;
                    for (int s = 0; s < pts.Length - 1; s++)
                    {
                        Vector2 a = pts[s], ab = pts[s + 1] - a;
                        float len2 = ab.sqrMagnitude;
                        float t = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                        float d2 = (p - (a + ab * t)).sqrMagnitude;
                        if (d2 < bestD2) bestD2 = d2;
                    }
                    if (bestD2 <= dirt2) { dirt[idx] = true; pebbles[idx] = false; }
                    else if (bestD2 <= peb2 && !dirt[idx]) pebbles[idx] = true;
                }
            }
        }

        static float[] BuildReliefHeightGrid()
        {
            var grid = new float[Width * Height];
            Array.Fill(grid, -999f);

            var reliefRoot = PrefabUtility.LoadPrefabContents(FuyukiStairsBuilder.ReliefPrefabPath);
            var seen = new HashSet<Mesh>();
            try
            {
                foreach (var mf in reliefRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.name.StartsWith("relief_", StringComparison.Ordinal)) continue;
                    var mesh = mf.sharedMesh;
                    if (mesh == null || !seen.Add(mesh)) continue;
                    var verts = mesh.vertices;
                    var tris = mesh.triangles;
                    RasterizeTrianglesXZ(verts, tris, null, grid, null);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(reliefRoot);
            }

            for (int i = 0; i < grid.Length; i++)
                if (grid[i] <= -500f) grid[i] = 2.56f;
            return grid;
        }

        static bool[] BuildRoadAndSidewalkMask()
        {
            var mask = new bool[Width * Height];
            var arenaRoot = PrefabUtility.LoadPrefabContents("Assets/Art/Maps/Fuyuki/Prefabs/Layers/ArenaBase.prefab");
            try
            {
                foreach (var mf in arenaRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    string nm = mf.gameObject.name;
                    if (nm != "m_road_asphalt" && nm != "m_road_walk" && !nm.StartsWith("m_bridgepavement", StringComparison.Ordinal))
                        continue;
                    RasterizeMeshXZ(mf, mask);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(arenaRoot);
            }
            return mask;
        }

        static bool[] BuildAllStairMask()
        {
            var mask = new bool[Width * Height];
            var reliefRoot = PrefabUtility.LoadPrefabContents(FuyukiStairsBuilder.ReliefPrefabPath);
            try
            {
                foreach (var mf in reliefRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    string nm = mf.gameObject.name;
                    if (nm.StartsWith("steps_", StringComparison.Ordinal)
                        || nm == "extra_stairs"
                        || nm.StartsWith("AddedStairs_", StringComparison.Ordinal))
                    {
                        RasterizeMeshXZ(mf, mask);
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(reliefRoot);
            }
            return MorphDilate(mask, 6);
        }

        static bool[] BuildEmbankmentMask(float[] reliefH, bool[] stairMask)
        {
            var raw = new bool[Width * Height];
            float span = 2f * CellMeters;
            for (int py = 1; py < Height - 1; py++)
            {
                int row = py * Width;
                for (int px = 1; px < Width - 1; px++)
                {
                    int idx = row + px;
                    if (stairMask[idx]) continue;
                    float dx = (reliefH[idx + 1] - reliefH[idx - 1]) / span;
                    float dz = (reliefH[idx + Width] - reliefH[idx - Width]) / span;
                    float slope = Mathf.Sqrt(dx * dx + dz * dz);
                    if (slope > 0.24f) raw[idx] = true;
                }
            }
            var cleaned = MorphOpen(raw, 2);
            cleaned = MorphClose(cleaned, 3);
            RemoveSmallComponents(cleaned, true, 160);
            for (int i = 0; i < cleaned.Length; i++)
            {
                if (stairMask[i]) cleaned[i] = false;
            }
            return cleaned;
        }

        static void RasterizeMeshXZ(MeshFilter mf, bool[] mask)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            RasterizeTrianglesXZ(mesh.vertices, mesh.triangles, mf.transform.localToWorldMatrix, null, mask);
        }

        static void RasterizeTrianglesXZ(Vector3[] verts, int[] tris, Matrix4x4? xf, float[] heightGrid, bool[] boolMask)
        {
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                if (xf.HasValue)
                {
                    var m = xf.Value;
                    a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); c = m.MultiplyPoint3x4(c);
                }
                int c0 = Mathf.Max(0, WorldXToPix(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int c1 = Mathf.Min(Width - 1, WorldXToPix(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int r0 = Mathf.Max(0, WorldZToPix(Mathf.Min(a.z, Mathf.Min(b.z, c.z))));
                int r1 = Mathf.Min(Height - 1, WorldZToPix(Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
                float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(den) < 1e-6f) continue;
                float invDen = 1f / den;
                for (int py = r0; py <= r1; py++)
                {
                    float wz = PixToWorldZ(py);
                    int row = py * Width;
                    for (int px = c0; px <= c1; px++)
                    {
                        float wx = PixToWorldX(px);
                        float l0 = ((b.z - c.z) * (wx - c.x) + (c.x - b.x) * (wz - c.z)) * invDen;
                        if (l0 < -0.02f) continue;
                        float l1 = ((c.z - a.z) * (wx - c.x) + (a.x - c.x) * (wz - c.z)) * invDen;
                        if (l1 < -0.02f) continue;
                        float l2 = 1f - l0 - l1;
                        if (l2 < -0.02f) continue;
                        int idx = row + px;
                        if (heightGrid != null)
                        {
                            float wy = a.y * l0 + b.y * l1 + c.y * l2;
                            if (wy > heightGrid[idx]) heightGrid[idx] = wy;
                        }
                        if (boolMask != null) boolMask[idx] = true;
                    }
                }
            }
        }

        static bool[] MorphDilate(bool[] src, int r)
        {
            var dst = new bool[src.Length];
            int r2 = r * r;
            for (int py = 0; py < Height; py++)
            for (int px = 0; px < Width; px++)
            {
                if (!src[py * Width + px]) continue;
                int y0 = Mathf.Max(0, py - r), y1 = Mathf.Min(Height - 1, py + r);
                int x0 = Mathf.Max(0, px - r), x1 = Mathf.Min(Width - 1, px + r);
                for (int yy = y0; yy <= y1; yy++)
                {
                    int dy = yy - py;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        int dx = xx - px;
                        if (dx * dx + dy * dy <= r2) dst[yy * Width + xx] = true;
                    }
                }
            }
            return dst;
        }

        static bool[] MorphErode(bool[] src, int r)
        {
            var inv = new bool[src.Length];
            for (int i = 0; i < src.Length; i++) inv[i] = !src[i];
            var dil = MorphDilate(inv, r);
            for (int i = 0; i < dil.Length; i++) dil[i] = !dil[i];
            return dil;
        }

        static bool[] MorphOpen(bool[] src, int r) => MorphDilate(MorphErode(src, r), r);
        static bool[] MorphClose(bool[] src, int r) => MorphErode(MorphDilate(src, r), r);

        static void RemoveSmallComponents(bool[] mask, bool targetVal, int minArea)
        {
            int n = mask.Length;
            var visited = new bool[n];
            var q = new int[n];
            var comp = new List<int>(1024);
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            for (int i = 0; i < n; i++)
            {
                if (visited[i] || mask[i] != targetVal) continue;
                int qh = 0, qt = 0;
                q[qt++] = i;
                visited[i] = true;
                comp.Clear();
                while (qh < qt)
                {
                    int cur = q[qh++];
                    comp.Add(cur);
                    int r = cur / Width, c = cur % Width;
                    for (int d = 0; d < 4; d++)
                    {
                        int nr = r + dy[d], nc = c + dx[d];
                        if (nr < 0 || nr >= Height || nc < 0 || nc >= Width) continue;
                        int ni = nr * Width + nc;
                        if (!visited[ni] && mask[ni] == targetVal)
                        {
                            visited[ni] = true;
                            q[qt++] = ni;
                        }
                    }
                }
                if (comp.Count < minArea)
                {
                    bool flip = !targetVal;
                    for (int k = 0; k < comp.Count; k++)
                        mask[comp[k]] = flip;
                }
            }
        }

        static void PropagateNearestStyle(bool[] paved, byte[] style, int maxRadiusPx)
        {
            int n = paved.Length;
            var dist = new int[n];
            Array.Fill(dist, int.MaxValue);
            var q = new int[n];
            int qh = 0, qt = 0;
            for (int i = 0; i < n; i++)
            {
                if (paved[i])
                {
                    dist[i] = 0;
                    q[qt++] = i;
                }
            }
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (qh < qt)
            {
                int cur = q[qh++];
                int dCur = dist[cur];
                if (dCur >= maxRadiusPx) continue;
                int r = cur / Width, c = cur % Width;
                byte st = style[cur];
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + dy[d], nc = c + dx[d];
                    if (nr < 0 || nr >= Height || nc < 0 || nc >= Width) continue;
                    int ni = nr * Width + nc;
                    if (dCur + 1 < dist[ni])
                    {
                        dist[ni] = dCur + 1;
                        style[ni] = st;
                        q[qt++] = ni;
                    }
                }
            }
        }

        // Exact 2D Euclidean Distance Transform (Felzenszwalb & Huttenlocher)
        static float[] ComputeSignedDistanceSrc(bool[] mask)
        {
            float[] inDist = Edt2D(mask, target: false);
            float[] outDist = Edt2D(mask, target: true);
            var sdf = new float[mask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                float d = mask[i] ? (inDist[i] - 0.5f) * CellSrc : -(outDist[i] - 0.5f) * CellSrc;
                sdf[i] = d;
            }
            return sdf;
        }

        static float[] Edt2D(bool[] mask, bool target)
        {
            const float Inf = 1e12f;
            int n = Width * Height;
            var f = new float[n];
            for (int i = 0; i < n; i++) f[i] = (mask[i] == target) ? 0f : Inf;

            int maxDim = Mathf.Max(Width, Height);
            var v = new int[maxDim];
            var z = new float[maxDim + 1];
            var d = new float[maxDim];
            var colBuf = new float[Height];

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++) colBuf[y] = f[y * Width + x];
                Edt1D(colBuf, Height, v, z, d);
                for (int y = 0; y < Height; y++) f[y * Width + x] = d[y];
            }

            var rowBuf = new float[Width];
            for (int y = 0; y < Height; y++)
            {
                int row = y * Width;
                for (int x = 0; x < Width; x++) rowBuf[x] = f[row + x];
                Edt1D(rowBuf, Width, v, z, d);
                for (int x = 0; x < Width; x++) f[row + x] = Mathf.Sqrt(d[x]);
            }
            return f;
        }

        static void Edt1D(float[] f, int n, int[] v, float[] z, float[] d)
        {
            int k = 0;
            v[0] = 0;
            z[0] = -1e12f;
            z[1] = 1e12f;
            for (int q = 1; q < n; q++)
            {
                float s;
                while (true)
                {
                    s = ((f[q] + q * (float)q) - (f[v[k]] + v[k] * (float)v[k])) / (2f * q - 2f * v[k]);
                    if (s > z[k]) break;
                    k--;
                }
                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = 1e12f;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                float dx = q - v[k];
                d[q] = dx * dx + f[v[k]];
            }
        }

        static byte EncodeSdf(float dSrc) =>
            (byte)Mathf.Clamp(Mathf.RoundToInt(127.5f + dSrc / SdfRangeSrc * 127.5f), 0, 255);

        static void EnsureBaselineBackups()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OrigMapBackupPath) ?? "Temp");
            if (!File.Exists(OrigMapBackupPath))
                File.Copy(GroundMapPath, OrigMapBackupPath);
            if (!File.Exists(OrigStyleBackupPath))
                File.Copy(GroundStylePath, OrigStyleBackupPath);
        }

        static Texture2D LoadUncompressedPng(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            tex.LoadImage(File.ReadAllBytes(path));
            return tex;
        }

        static void WritePng(string assetPath, Color32[] pixels, FilterMode filterMode)
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;
                ti.filterMode = filterMode;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.SaveAndReimport();
            }
        }
    }
}
