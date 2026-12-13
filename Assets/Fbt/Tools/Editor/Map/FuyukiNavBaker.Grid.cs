using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Fbt.Tools
{
    public static partial class FuyukiNavBaker
    {
        struct NativeStairCorridor
        {
            public Rect PassageXZ;
            public Rect IgnoreXZ;
        }

        static List<NativeStairCorridor> CollectNativeRiverStairCorridors(Transform riverRoot)
        {
            var result = new List<NativeStairCorridor>();
            if (riverRoot == null) return result;

            MeshFilter banksMf = null;
            foreach (var mf in riverRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.gameObject.name == "jp_river_banks")
                {
                    banksMf = mf;
                    break;
                }
            }
            if (banksMf == null || banksMf.sharedMesh == null || !banksMf.sharedMesh.isReadable)
                return result;

            var mesh = banksMf.sharedMesh;
            if (mesh.subMeshCount <= 11) return result;

            var verts = mesh.vertices;
            var xf = banksMf.transform.localToWorldMatrix;
            var tris = mesh.GetTriangles(11);
            var boxes = new List<Rect>();

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = xf.MultiplyPoint3x4(verts[tris[t]]);
                Vector3 b = xf.MultiplyPoint3x4(verts[tris[t + 1]]);
                Vector3 c = xf.MultiplyPoint3x4(verts[tris[t + 2]]);
                float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                boxes.Add(Rect.MinMaxRect(minX, minZ, maxX, maxZ));
            }

            const float MergeGap = 0.8f;
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < boxes.Count; i++)
                {
                    Rect ri = boxes[i];
                    Rect riPad = Rect.MinMaxRect(ri.xMin - MergeGap, ri.yMin - MergeGap, ri.xMax + MergeGap, ri.yMax + MergeGap);
                    for (int j = i + 1; j < boxes.Count; j++)
                    {
                        if (!riPad.Overlaps(boxes[j])) continue;
                        boxes[i] = Rect.MinMaxRect(
                            Mathf.Min(ri.xMin, boxes[j].xMin),
                            Mathf.Min(ri.yMin, boxes[j].yMin),
                            Mathf.Max(ri.xMax, boxes[j].xMax),
                            Mathf.Max(ri.yMax, boxes[j].yMax));
                        boxes.RemoveAt(j);
                        merged = true;
                        break;
                    }
                    if (merged) break;
                }
            }

            foreach (var r in boxes)
            {
                bool climbAlongX = r.width >= r.height;
                float passPadX = climbAlongX ? 3.20f : 0.60f;
                float passPadZ = climbAlongX ? 0.60f : 3.20f;
                result.Add(new NativeStairCorridor
                {
                    PassageXZ = Rect.MinMaxRect(r.xMin - passPadX, r.yMin - passPadZ, r.xMax + passPadX, r.yMax + passPadZ),
                    IgnoreXZ = Rect.MinMaxRect(r.xMin - 0.60f, r.yMin - 0.60f, r.xMax + 0.60f, r.yMax + 0.60f),
                });
            }

            return result;
        }

        static void StampAddedStairPassageSubcells(float ox, float oy, int hw, int hh, float hcell, byte[] passageH, List<NativeStairCorridor> nativeStairs)
        {
            float u = WorldScale.MetersPerUnit;
            for (int r = 0; r < hh; r++)
            {
                float wz = (oy + (r + 0.5f) * hcell) * u;
                int rowOff = r * hw;
                for (int c = 0; c < hw; c++)
                {
                    float wx = (ox + (c + 0.5f) * hcell) * u;
                    bool hit = false;
                    foreach (var f in FuyukiStairsBuilder.Flights)
                    {
                        Vector2 dir = f.Dir;
                        Vector2 right = new Vector2(dir.y, -dir.x);
                        Vector2 rel = new Vector2(wx - f.BottomXZ.x, wz - f.BottomXZ.y);
                        float s = Vector2.Dot(rel, dir);
                        float t = Mathf.Abs(Vector2.Dot(rel, right));
                        if (s >= -0.80f && s <= f.Length + 0.95f && t <= f.Width * 0.5f)
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit && nativeStairs != null)
                    {
                        foreach (var ns in nativeStairs)
                        {
                            if (ns.PassageXZ.Contains(new Vector2(wx, wz)))
                            {
                                hit = true;
                                break;
                            }
                        }
                    }
                    if (hit) passageH[rowOff + c] = 1;
                }
            }
        }

        static byte[] BuildAddedStairCorridorMask(float ox, float oy, int nw, int nh, float cell, List<NativeStairCorridor> nativeStairs)
        {
            var mask = new byte[nw * nh];
            float u = WorldScale.MetersPerUnit;
            for (int r = 0; r < nh; r++)
            {
                float wz = (oy + (r + 0.5f) * cell) * u;
                int rowOff = r * nw;
                for (int c = 0; c < nw; c++)
                {
                    float wx = (ox + (c + 0.5f) * cell) * u;
                    bool hit = false;
                    foreach (var f in FuyukiStairsBuilder.Flights)
                    {
                        Vector2 dir = f.Dir;
                        Vector2 right = new Vector2(dir.y, -dir.x);
                        Vector2 rel = new Vector2(wx - f.BottomXZ.x, wz - f.BottomXZ.y);
                        float s = Vector2.Dot(rel, dir);
                        float t = Mathf.Abs(Vector2.Dot(rel, right));
                        if (s >= -0.90f && s <= f.Length + 0.90f && t <= f.Width * 0.5f)
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit && nativeStairs != null)
                    {
                        foreach (var ns in nativeStairs)
                        {
                            if (ns.IgnoreXZ.Contains(new Vector2(wx, wz)))
                            {
                                hit = true;
                                break;
                            }
                        }
                    }
                    if (hit) mask[rowOff + c] = 1;
                }
            }
            return mask;
        }

        static void RasterizeObstacles(MeshFilter mf, int onlySurf, float minTriH, float loPad,
            float ox, float oy, int nw, int nh, float cell, int hw, int hh, float hcell,
            float[] hgrid, byte[] blocked, byte[] ignoreMask = null, byte[] lowSmallBlocked = null)
        {
            const float LowPropMaxHeight = 85f;
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            float u = WorldScale.MetersPerUnit;

            int realSurf = onlySurf < 0 ? -1 : onlySurf;
            int s0 = realSurf < 0 ? 0 : realSurf;
            int s1 = realSurf < 0 ? mesh.subMeshCount - 1 : realSurf;

            for (int s = s0; s <= s1 && s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 w0 = xf.MultiplyPoint3x4(verts[i0]);
                    Vector3 w1 = xf.MultiplyPoint3x4(verts[i1]);
                    Vector3 w2 = xf.MultiplyPoint3x4(verts[i2]);
                    float ny;
                    if (hasNorms)
                    {
                        ny = Mathf.Abs(xf.MultiplyVector(norms[i0] + norms[i1] + norms[i2]).normalized.y);
                    }
                    else
                    {
                        Vector3 fn = Vector3.Cross(w1 - w0, w2 - w0);
                        float ln = fn.magnitude;
                        if (ln < 1e-9f) continue;
                        ny = Mathf.Abs(fn.y / ln);
                    }

                    float x0 = w0.x / u, y0 = w0.z / u, z0 = w0.y / u;
                    float x1 = w1.x / u, y1 = w1.z / u, z1 = w1.y / u;
                    float x2 = w2.x / u, y2 = w2.z / u, z2 = w2.y / u;
                    float minz = Mathf.Min(z0, Mathf.Min(z1, z2));
                    float maxz = Mathf.Max(z0, Mathf.Max(z1, z2));
                    if (minTriH > 0f && (ny > 0.35f || (maxz - minz) < minTriH)) continue;

                    float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
                    float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
                    float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
                    int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / cell));
                    int c1 = Mathf.Min(nw - 1, Mathf.FloorToInt((maxx - ox) / cell));
                    int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / cell));
                    int r1 = Mathf.Min(nh - 1, Mathf.FloorToInt((maxy - oy) / cell));
                    bool flatTri = ny > 0.75f;

                    for (int r = r0; r <= r1; r++)
                    {
                        float cy0 = oy + r * cell;
                        float cy1 = cy0 + cell;
                        int rowOff = r * nw;
                        int hr = Mathf.Clamp(r * 2, 0, hh - 1);
                        int hr1 = Mathf.Min(hr + 1, hh - 1);
                        for (int c = c0; c <= c1; c++)
                        {
                            int idx = rowOff + c;
                            if (blocked[idx] != 0 || (ignoreMask != null && ignoreMask[idx] != 0)) continue;
                            float cx0 = ox + c * cell;
                            float cx1 = cx0 + cell;
                            if (!TriOverlapsRect(x0, y0, x1, y1, x2, y2, cx0, cy0, cx1, cy1)) continue;
                            int hc = Mathf.Clamp(c * 2, 0, hw - 1);
                            int hc1 = Mathf.Min(hc + 1, hw - 1);
                            float g = (hgrid[hr * hw + hc] + hgrid[hr * hw + hc1] + hgrid[hr1 * hw + hc] + hgrid[hr1 * hw + hc1]) * 0.25f;
                            if (minz > g + ObstacleHigh || maxz < g + loPad) continue;
                            if (flatTri && maxz < g + 22f) continue;
                            if (lowSmallBlocked != null && maxz <= g + LowPropMaxHeight)
                                lowSmallBlocked[rowOff + c] = 1;
                            else
                                blocked[rowOff + c] = 1;
                        }
                    }
                }
            }
        }

        static void RasterizeJumpTops(MeshFilter mf, int onlySurf, float minTriH,
            float ox, float oy, int nw, int nh, float cell,
            byte[] eligible, byte[] ignoreMask, float[] cellG, float[] refG,
            float[] coreTop, float[] fullTop, bool solidRoofBarrier = false)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            float u = WorldScale.MetersPerUnit;

            int realSurf = onlySurf < 0 ? -1 : onlySurf;
            int s0 = realSurf < 0 ? 0 : realSurf;
            int s1 = realSurf < 0 ? mesh.subMeshCount - 1 : realSurf;

            for (int s = s0; s <= s1 && s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 w0 = xf.MultiplyPoint3x4(verts[i0]);
                    Vector3 w1 = xf.MultiplyPoint3x4(verts[i1]);
                    Vector3 w2 = xf.MultiplyPoint3x4(verts[i2]);
                    if (minTriH > 0f)
                    {
                        float ny;
                        if (hasNorms)
                            ny = Mathf.Abs(xf.MultiplyVector(norms[i0] + norms[i1] + norms[i2]).normalized.y);
                        else
                        {
                            Vector3 fn = Vector3.Cross(w1 - w0, w2 - w0);
                            float ln = fn.magnitude;
                            if (ln < 1e-9f) continue;
                            ny = Mathf.Abs(fn.y / ln);
                        }
                        if (ny > 0.35f) continue;
                    }

                    float x0 = w0.x / u, y0 = w0.z / u, z0 = w0.y / u;
                    float x1 = w1.x / u, y1 = w1.z / u, z1 = w1.y / u;
                    float x2 = w2.x / u, y2 = w2.z / u, z2 = w2.y / u;
                    float minz = Mathf.Min(z0, Mathf.Min(z1, z2));
                    float maxz = Mathf.Max(z0, Mathf.Max(z1, z2));
                    if (minTriH > 0f && (maxz - minz) < minTriH) continue;

                    float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
                    float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
                    float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
                    int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / cell));
                    int c1 = Mathf.Min(nw - 1, Mathf.FloorToInt((maxx - ox) / cell));
                    int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / cell));
                    int r1 = Mathf.Min(nh - 1, Mathf.FloorToInt((maxy - oy) / cell));

                    for (int r = r0; r <= r1; r++)
                    {
                        float cy0 = oy + r * cell, cy1 = cy0 + cell;
                        int rowOff = r * nw;
                        for (int c = c0; c <= c1; c++)
                        {
                            int idx = rowOff + c;
                            if (eligible[idx] == 0 || (ignoreMask != null && ignoreMask[idx] != 0)) continue;
                            if (minz > refG[idx] + JumpOverheadCutoff || maxz < cellG[idx] + JumpMinObstacleRise) continue;
                            float cx0 = ox + c * cell, cx1 = cx0 + cell;
                            if (!TriOverlapsRect(x0, y0, x1, y1, x2, y2, cx0, cy0, cx1, cy1)) continue;
                            float stamp = solidRoofBarrier ? float.PositiveInfinity : maxz;
                            if (stamp > fullTop[idx]) fullTop[idx] = stamp;
                            if (stamp > coreTop[idx]
                                && TriOverlapsRect(x0, y0, x1, y1, x2, y2,
                                    cx0 + JumpCoreInset, cy0 + JumpCoreInset,
                                    cx1 - JumpCoreInset, cy1 - JumpCoreInset))
                            {
                                coreTop[idx] = stamp;
                            }
                        }
                    }
                }
            }
        }

        static void RasterizeSightBlockers(MeshFilter mf,
            float ox, float oy, int nw, int nh, float cell, int hw, int hh,
            float[] hgrid, byte[] sightBlocked)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            float u = WorldScale.MetersPerUnit;

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector3 w0 = xf.MultiplyPoint3x4(verts[i0]);
                    Vector3 w1 = xf.MultiplyPoint3x4(verts[i1]);
                    Vector3 w2 = xf.MultiplyPoint3x4(verts[i2]);
                    float ny;
                    if (hasNorms)
                    {
                        ny = Mathf.Abs(xf.MultiplyVector(norms[i0] + norms[i1] + norms[i2]).normalized.y);
                    }
                    else
                    {
                        Vector3 fn = Vector3.Cross(w1 - w0, w2 - w0);
                        float ln = fn.magnitude;
                        if (ln < 1e-9f) continue;
                        ny = Mathf.Abs(fn.y / ln);
                    }
                    if (ny > 0.72f) continue;

                    float x0 = w0.x / u, y0 = w0.z / u, z0 = w0.y / u;
                    float x1 = w1.x / u, y1 = w1.z / u, z1 = w1.y / u;
                    float x2 = w2.x / u, y2 = w2.z / u, z2 = w2.y / u;
                    float minz = Mathf.Min(z0, Mathf.Min(z1, z2));
                    float maxz = Mathf.Max(z0, Mathf.Max(z1, z2));

                    float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
                    float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
                    float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
                    int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / cell));
                    int c1 = Mathf.Min(nw - 1, Mathf.FloorToInt((maxx - ox) / cell));
                    int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / cell));
                    int r1 = Mathf.Min(nh - 1, Mathf.FloorToInt((maxy - oy) / cell));

                    for (int r = r0; r <= r1; r++)
                    {
                        float cy0 = oy + r * cell;
                        float cy1 = cy0 + cell;
                        int rowOff = r * nw;
                        int hr = Mathf.Clamp(r * 2, 0, hh - 1);
                        int hr1 = Mathf.Min(hr + 1, hh - 1);
                        for (int c = c0; c <= c1; c++)
                        {
                            if (sightBlocked[rowOff + c] != 0) continue;
                            float cx0 = ox + c * cell;
                            float cx1 = cx0 + cell;
                            if (!TriOverlapsRect(x0, y0, x1, y1, x2, y2, cx0, cy0, cx1, cy1)) continue;
                            int hc = Mathf.Clamp(c * 2, 0, hw - 1);
                            int hc1 = Mathf.Min(hc + 1, hw - 1);
                            float g = (hgrid[hr * hw + hc] + hgrid[hr * hw + hc1] + hgrid[hr1 * hw + hc] + hgrid[hr1 * hw + hc1]) * 0.25f;
                            if (minz > g + 125f || maxz < g + 175f) continue;
                            sightBlocked[rowOff + c] = 1;
                        }
                    }
                }
            }
        }

        static void RasterizeRoadMask(MeshFilter mf, int onlySurf, float ox, float oy, int nw, int nh, float cell, byte[] roadMask)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            var xf = mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            float u = WorldScale.MetersPerUnit;
            int s0 = onlySurf < 0 ? 0 : onlySurf;
            int s1 = onlySurf < 0 ? mesh.subMeshCount - 1 : onlySurf;

            for (int s = s0; s <= s1 && s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 w0 = xf.MultiplyPoint3x4(verts[tris[t]]);
                    Vector3 w1 = xf.MultiplyPoint3x4(verts[tris[t + 1]]);
                    Vector3 w2 = xf.MultiplyPoint3x4(verts[tris[t + 2]]);
                    Vector3 fn = Vector3.Cross(w1 - w0, w2 - w0);
                    float ln = fn.magnitude;
                    if (ln < 1e-9f || Mathf.Abs(fn.y / ln) < 0.45f) continue;

                    float x0 = w0.x / u, y0 = w0.z / u;
                    float x1 = w1.x / u, y1 = w1.z / u;
                    float x2 = w2.x / u, y2 = w2.z / u;
                    float minx = Mathf.Min(x0, Mathf.Min(x1, x2));
                    float maxx = Mathf.Max(x0, Mathf.Max(x1, x2));
                    float miny = Mathf.Min(y0, Mathf.Min(y1, y2));
                    float maxy = Mathf.Max(y0, Mathf.Max(y1, y2));
                    int c0 = Mathf.Max(0, Mathf.FloorToInt((minx - ox) / cell));
                    int c1 = Mathf.Min(nw - 1, Mathf.FloorToInt((maxx - ox) / cell));
                    int r0 = Mathf.Max(0, Mathf.FloorToInt((miny - oy) / cell));
                    int r1 = Mathf.Min(nh - 1, Mathf.FloorToInt((maxy - oy) / cell));
                    for (int r = r0; r <= r1; r++)
                    {
                        float py = oy + (r + 0.5f) * cell;
                        int rowOff = r * nw;
                        for (int c = c0; c <= c1; c++)
                        {
                            if (roadMask[rowOff + c] != 0) continue;
                            float px = ox + (c + 0.5f) * cell;
                            if (PointInTri(px, py, x0, y0, x1, y1, x2, y2))
                                roadMask[rowOff + c] = 1;
                        }
                    }
                }
            }
        }

        static bool TriOverlapsRect(float x0, float y0, float x1, float y1, float x2, float y2,
            float rx0, float ry0, float rx1, float ry1)
        {
            if (Mathf.Max(x0, Mathf.Max(x1, x2)) < rx0 || Mathf.Min(x0, Mathf.Min(x1, x2)) > rx1) return false;
            if (Mathf.Max(y0, Mathf.Max(y1, y2)) < ry0 || Mathf.Min(y0, Mathf.Min(y1, y2)) > ry1) return false;
            if ((x0 >= rx0 && x0 <= rx1 && y0 >= ry0 && y0 <= ry1)
                || (x1 >= rx0 && x1 <= rx1 && y1 >= ry0 && y1 <= ry1)
                || (x2 >= rx0 && x2 <= rx1 && y2 >= ry0 && y2 <= ry1)) return true;

            float cx = (rx0 + rx1) * 0.5f, cy = (ry0 + ry1) * 0.5f;
            if (PointInTri(cx, cy, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx0, ry0, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx1, ry0, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx0, ry1, x0, y0, x1, y1, x2, y2)
                || PointInTri(rx1, ry1, x0, y0, x1, y1, x2, y2)) return true;

            return SegHitsRect(x0, y0, x1, y1, rx0, ry0, rx1, ry1)
                || SegHitsRect(x1, y1, x2, y2, rx0, ry0, rx1, ry1)
                || SegHitsRect(x2, y2, x0, y0, rx0, ry0, rx1, ry1);
        }

        static bool PointInTri(float px, float py, float x0, float y0, float x1, float y1, float x2, float y2)
        {
            float d0 = (px - x1) * (y0 - y1) - (x0 - x1) * (py - y1);
            float d1 = (px - x2) * (y1 - y2) - (x1 - x2) * (py - y2);
            float d2 = (px - x0) * (y2 - y0) - (x2 - x0) * (py - y0);
            bool hasNeg = d0 < 0f || d1 < 0f || d2 < 0f;
            bool hasPos = d0 > 0f || d1 > 0f || d2 > 0f;
            return !(hasNeg && hasPos);
        }

        static bool SegHitsRect(float ax, float ay, float bx, float by, float rx0, float ry0, float rx1, float ry1)
        {
            float dx = bx - ax, dy = by - ay;
            float t0 = 0f, t1 = 1f;
            if (!ClipEdge(-dx, ax - rx0, ref t0, ref t1)) return false;
            if (!ClipEdge(dx, rx1 - ax, ref t0, ref t1)) return false;
            if (!ClipEdge(-dy, ay - ry0, ref t0, ref t1)) return false;
            if (!ClipEdge(dy, ry1 - ay, ref t0, ref t1)) return false;
            return t0 <= t1;
        }

        static bool ClipEdge(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-8f) return q >= 0f;
            float r = q / p;
            if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
            else { if (r < t0) return false; if (r < t1) t1 = r; }
            return true;
        }

        static (float avg, float span) CellHeightStats(int col, int row, int hw, float[] hgrid)
        {
            int hc = col * 2, hr = row * 2;
            float h00 = hgrid[hr * hw + hc];
            float h10 = hgrid[hr * hw + hc + 1];
            float h01 = hgrid[(hr + 1) * hw + hc];
            float h11 = hgrid[(hr + 1) * hw + hc + 1];
            float minH = Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11));
            float maxH = Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11));
            return ((h00 + h10 + h01 + h11) * 0.25f, maxH - minH);
        }

        static byte[] BuildCandidates(Rect walk, byte[] blocked, byte[] waterMask, float ox, float oy,
            int nw, int nh, float cell, int hw, float[] hgrid, byte[] rawHhit, bool checkWater,
            byte[] passageH = null, byte[] stairH = null, bool blockBareSlopes = false)
        {
            var cands = new byte[nw * nh];
            bool hasWater = waterMask != null && waterMask.Length > 0;
            for (int r = 0; r < nh; r++)
            {
                float cy = oy + (r + 0.5f) * cell;
                if (cy < walk.yMin || cy > walk.yMax) continue;
                int rowOff = r * nw, hr = r * 2;
                for (int c = 0; c < nw; c++)
                {
                    float cx = ox + (c + 0.5f) * cell;
                    if (cx < walk.xMin || cx > walk.xMax) continue;
                    int idx = rowOff + c;
                    if (blocked[idx] != 0) continue;
                    int hc = c * 2;
                    if (rawHhit[hr * hw + hc] == 0 && rawHhit[hr * hw + hc + 1] == 0
                        && rawHhit[(hr + 1) * hw + hc] == 0 && rawHhit[(hr + 1) * hw + hc + 1] == 0) continue;
                    int pSub = 0, sSub = 0;
                    if (passageH != null)
                        pSub = passageH[hr * hw + hc] + passageH[hr * hw + hc + 1] + passageH[(hr + 1) * hw + hc] + passageH[(hr + 1) * hw + hc + 1];
                    if (stairH != null)
                        sSub = stairH[hr * hw + hc] + stairH[hr * hw + hc + 1] + stairH[(hr + 1) * hw + hc] + stairH[(hr + 1) * hw + hc + 1];

                    float maxSpan = sSub >= 2 ? MaxStairSubcellSpan : MaxSubcellSpan;
                    var (avgH, span) = CellHeightStats(c, r, hw, hgrid);
                    if (span > maxSpan) continue;
                    if (blockBareSlopes && pSub < 2 && avgH >= BareSlopeMinHeight)
                    {
                        if (pSub == 1 && passageH != null)
                        {
                            // A diagonal sidewalk/road curb puts 1 passage subcell next to 3 flat bare-terrain subcells;
                            // test bare-slope flatness only on the bare subcells so the curb step isn't mistaken for a cliff.
                            float bareMin = float.MaxValue, bareMax = float.MinValue, bareSum = 0f;
                            int bareCount = 0;
                            for (int dr = 0; dr < 2; dr++)
                            for (int dc = 0; dc < 2; dc++)
                            {
                                int si = (hr + dr) * hw + (hc + dc);
                                if (passageH[si] != 0) continue;
                                float sh = hgrid[si];
                                if (sh < bareMin) bareMin = sh;
                                if (sh > bareMax) bareMax = sh;
                                bareSum += sh;
                                bareCount++;
                            }
                            float bareAvg = bareSum / bareCount;
                            float bareSpan = bareMax - bareMin;
                            float bareOffLevel = Mathf.Abs(bareAvg - Mathf.Round(bareAvg / 128f) * 128f);
                            if (bareSpan > MaxBareTerrainSpan || bareOffLevel > MaxBareTerrainOffLevel) continue;
                        }
                        else
                        {
                            float offLevel = Mathf.Abs(avgH - Mathf.Round(avgH / 128f) * 128f);
                            if (span > MaxBareTerrainSpan || offLevel > MaxBareTerrainOffLevel) continue;
                        }
                    }
                    if (checkWater && hasWater && waterMask[idx] != 0 && avgH < WaterMaxWalkZ) continue;
                    cands[idx] = 1;
                }
            }
            return cands;
        }

        static byte[] FloodIsland(byte[] cands, Vector2 seedSrc, float ox, float oy,
            int nw, int nh, float cell, int hw, float[] hgrid)
        {
            var island = new byte[nw * nh];
            int sc = Mathf.Clamp(Mathf.FloorToInt((seedSrc.x - ox) / cell), 0, nw - 1);
            int sr = Mathf.Clamp(Mathf.FloorToInt((seedSrc.y - oy) / cell), 0, nh - 1);
            int start = sr * nw + sc;
            if (cands[start] == 0)
            {
                int found = -1;
                float bestD = 1e9f;
                for (int dr = -6; dr <= 6; dr++)
                for (int dc = -6; dc <= 6; dc++)
                {
                    int nc = sc + dc, nr = sr + dr;
                    if (nc >= 0 && nr >= 0 && nc < nw && nr < nh)
                    {
                        int ni = nr * nw + nc;
                        if (cands[ni] != 0)
                        {
                            float d = dc * dc + dr * dr;
                            if (d < bestD) { bestD = d; found = ni; }
                        }
                    }
                }
                if (found < 0)
                {
                    Debug.LogWarning($"FuyukiNavBaker: seed ({seedSrc.x}, {seedSrc.y}) has no candidate island.");
                    return island;
                }
                start = found;
            }

            var queue = new int[nw * nh];
            int qh = 0, qt = 0;
            island[start] = 1;
            queue[qt++] = start;
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (qh < qt)
            {
                int cur = queue[qh++];
                int r = cur / nw, c = cur % nw;
                float hCur = CellHeightStats(c, r, hw, hgrid).avg;
                for (int d = 0; d < 4; d++)
                {
                    int nc = c + dx[d], nr = r + dy[d];
                    if (nc < 0 || nr < 0 || nc >= nw || nr >= nh) continue;
                    int ni = nr * nw + nc;
                    if (island[ni] != 0 || cands[ni] == 0) continue;
                    float hNext = CellHeightStats(nc, nr, hw, hgrid).avg;
                    if (Mathf.Abs(hNext - hCur) > MaxNeighborStep) continue;
                    island[ni] = 1;
                    queue[qt++] = ni;
                }
            }
            return island;
        }

        static byte[] BuildTreeMask(Transform treesRoot, float ox, float oy, int nw, int nh, float cell)
        {
            var treeMask = new byte[nw * nh];
            if (treesRoot == null) return treeMask;
            float u = WorldScale.MetersPerUnit;
            var arenaTrees = treesRoot.GetComponentsInChildren<FuyukiTreeInstance>(false);
            foreach (var tree in arenaTrees)
            {
                if (!tree.gameObject.activeInHierarchy) continue;
                if (tree.transform.parent != null && tree.transform.parent.name == "SouthRiverQuayTrees") continue;
                var p = tree.transform.position;
                float sx = p.x / u, sy = p.z / u;
                int col = Mathf.RoundToInt((sx - ox) / cell);
                int row = Mathf.RoundToInt((sy - oy) / cell);
                for (int dr = -1; dr <= 0; dr++)
                for (int dc = -1; dc <= 0; dc++)
                {
                    int rr = row + dr, cc = col + dc;
                    if (cc >= 0 && rr >= 0 && cc < nw && rr < nh)
                        treeMask[rr * nw + cc] = 1;
                }
            }
            return treeMask;
        }
    }
}
