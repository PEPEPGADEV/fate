using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiNWTerracesBuilder
    {
        sealed class MeshGen
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> norms = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void AddWallSegment(Vector2 a, Vector2 b, float yBot, float yTop, float thickness)
            {
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 1e-4f) return;
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                Vector2 mid = (a + b) * 0.5f;
                AddBox(new Vector3(mid.x, (yBot + yTop) * 0.5f, mid.y), new Vector3(thickness, yTop - yBot, len), yaw);
            }

            public void AddCopingSegment(Vector2 a, Vector2 b, float yBot, float height, float width, float endExtend = 0.04f)
            {
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 1e-4f) return;
                Vector2 dir = d / len;
                a -= dir * endExtend;
                b += dir * endExtend;
                len += endExtend * 2f;
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                Vector2 mid = (a + b) * 0.5f;
                AddBox(new Vector3(mid.x, yBot + height * 0.5f, mid.y), new Vector3(width, height, len), yaw);
            }

            public void AddMiteredWallRun(Vector2[] pts, float yBot, float yTop, float thickness)
            {
                if (pts == null || pts.Length < 2) return;
                int n = pts.Length;
                var dirs = new Vector2[n - 1];
                var rights = new Vector2[n - 1];
                for (int i = 0; i < n - 1; i++)
                {
                    Vector2 d = pts[i + 1] - pts[i];
                    dirs[i] = d.normalized;
                    rights[i] = new Vector2(dirs[i].y, -dirs[i].x);
                }

                float hw = thickness * 0.5f;
                var left = new Vector2[n];
                var right = new Vector2[n];
                for (int k = 0; k < n; k++)
                {
                    Vector2 miter;
                    if (k == 0) miter = rights[0] * hw;
                    else if (k == n - 1) miter = rights[n - 2] * hw;
                    else
                    {
                        Vector2 sum = rights[k - 1] + rights[k];
                        Vector2 t = sum.sqrMagnitude > 1e-6f ? sum.normalized : rights[k];
                        float denom = Mathf.Max(0.35f, Vector2.Dot(t, rights[k]));
                        miter = t * (hw / denom);
                    }
                    left[k] = pts[k] - miter;
                    right[k] = pts[k] + miter;
                }

                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 l0b = new Vector3(left[i].x, yBot, left[i].y);
                    Vector3 l1b = new Vector3(left[i + 1].x, yBot, left[i + 1].y);
                    Vector3 r0b = new Vector3(right[i].x, yBot, right[i].y);
                    Vector3 r1b = new Vector3(right[i + 1].x, yBot, right[i + 1].y);

                    Vector3 l0t = new Vector3(left[i].x, yTop, left[i].y);
                    Vector3 l1t = new Vector3(left[i + 1].x, yTop, left[i + 1].y);
                    Vector3 r0t = new Vector3(right[i].x, yTop, right[i].y);
                    Vector3 r1t = new Vector3(right[i + 1].x, yTop, right[i + 1].y);

                    Vector3 rn = new Vector3(rights[i].x, 0f, rights[i].y);
                    AddQuad(l0t, l1t, r1t, r0t, Vector3.up);
                    AddQuad(r0b, r1b, l1b, l0b, Vector3.down);
                    AddQuad(r0b, r0t, r1t, r1b, rn);
                    AddQuad(l0b, l1b, l1t, l0t, -rn);

                    if (i == 0)
                        AddQuad(l0b, l0t, r0t, r0b, new Vector3(-dirs[0].x, 0f, -dirs[0].y));
                    if (i == n - 2)
                        AddQuad(r1b, r1t, l1t, l1b, new Vector3(dirs[n - 2].x, 0f, dirs[n - 2].y));
                }
            }

            public void AddMiteredCopingRun(Vector2[] pts, float yBot, float height, float width, float endExtend = 0.02f)
            {
                if (pts == null || pts.Length < 2) return;
                var ext = (Vector2[])pts.Clone();
                Vector2 d0 = (ext[1] - ext[0]).normalized;
                Vector2 dN = (ext[ext.Length - 1] - ext[ext.Length - 2]).normalized;
                ext[0] -= d0 * endExtend;
                ext[ext.Length - 1] += dN * endExtend;
                AddMiteredWallRun(ext, yBot, yBot + height, width);
            }

            public void AddSlopedSpandrel(Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1, float width, MeshGen copingGen, float copeH = 0.06f, float copeOverhang = 0.005f)
            {
                Vector2 d = topXZ - botXZ;
                float len = d.magnitude;
                if (len < 1e-4f) return;
                Vector2 dir = d / len;
                Vector2 right = new Vector2(dir.y, -dir.x);
                float hw = width * 0.5f;

                Vector3 Pt(float s, float t, float y) => new Vector3(botXZ.x + dir.x * s + right.x * t, y, botXZ.y + dir.y * s + right.y * t);

                Vector3 rightN = new Vector3(right.x, 0f, right.y);
                Vector3 leftN = -rightN;
                Vector3 backN = new Vector3(-dir.x, 0f, -dir.y);
                Vector3 fwdN = -backN;
                Vector3 slopeDir = (Pt(len, 0f, yTop1) - Pt(0f, 0f, yTop0)).normalized;
                Vector3 topN = Vector3.Cross(rightN, slopeDir).normalized;
                if (topN.y < 0f) topN = -topN;

                AddQuad(Pt(0f, -hw, yBot), Pt(len, -hw, yBot), Pt(len, -hw, yTop1), Pt(0f, -hw, yTop0), leftN);
                AddQuad(Pt(0f, hw, yBot), Pt(0f, hw, yTop0), Pt(len, hw, yTop1), Pt(len, hw, yBot), rightN);
                AddQuad(Pt(0f, -hw, yBot), Pt(0f, -hw, yTop0), Pt(0f, hw, yTop0), Pt(0f, hw, yBot), backN);
                AddQuad(Pt(len, -hw, yBot), Pt(len, hw, yBot), Pt(len, hw, yTop1), Pt(len, -hw, yTop1), fwdN);
                AddQuad(Pt(0f, -hw, yTop0), Pt(len, -hw, yTop1), Pt(len, hw, yTop1), Pt(0f, hw, yTop0), topN);

                float chw = hw + copeOverhang;
                copingGen.AddQuad(Pt(0f, -chw, yTop0 + copeH), Pt(len, -chw, yTop1 + copeH), Pt(len, chw, yTop1 + copeH), Pt(0f, chw, yTop0 + copeH), topN);
                copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(len, -chw, yTop1), Pt(len, -chw, yTop1 + copeH), Pt(0f, -chw, yTop0 + copeH), leftN);
                copingGen.AddQuad(Pt(0f, chw, yTop0), Pt(0f, chw, yTop0 + copeH), Pt(len, chw, yTop1 + copeH), Pt(len, chw, yTop1), rightN);
                copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(0f, -chw, yTop0 + copeH), Pt(0f, chw, yTop0 + copeH), Pt(0f, chw, yTop0), backN);
                copingGen.AddQuad(Pt(len, -chw, yTop1), Pt(len, chw, yTop1), Pt(len, chw, yTop1 + copeH), Pt(len, -chw, yTop1 + copeH), fwdN);
            }

            public void AddPier(Vector2 xz, float yBot, float yTop, float width, MeshGen copingGen, float capH = 0.08f)
            {
                AddBox(new Vector3(xz.x, (yBot + yTop) * 0.5f, xz.y), new Vector3(width, yTop - yBot, width));
                copingGen.AddBox(new Vector3(xz.x, yTop + capH * 0.5f, xz.y), new Vector3(width + 0.08f, capH, width + 0.08f));
            }

            public void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f)
            {
                Vector3 h = size * 0.5f;
                Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                Vector3[] p =
                {
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, h.z),   new Vector3(-h.x, -h.y, h.z),
                    new Vector3(-h.x, h.y, -h.z),  new Vector3(h.x, h.y, -h.z),
                    new Vector3(h.x, h.y, h.z),    new Vector3(-h.x, h.y, h.z),
                };
                for (int i = 0; i < 8; i++) p[i] = center + rot * p[i];

                AddQuad(p[4], p[7], p[6], p[5], rot * Vector3.up);
                AddQuad(p[0], p[1], p[2], p[3], rot * Vector3.down);
                AddQuad(p[3], p[2], p[6], p[7], rot * Vector3.forward);
                AddQuad(p[0], p[4], p[5], p[1], rot * Vector3.back);
                AddQuad(p[1], p[5], p[6], p[2], rot * Vector3.right);
                AddQuad(p[0], p[3], p[7], p[4], rot * Vector3.left);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                AddTri(a, b, c, n);
                AddTri(a, c, d, n);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(ProjUV(a, n)); uvs.Add(ProjUV(b, n)); uvs.Add(ProjUV(c, n));
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f)
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                }
                else
                {
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                }
            }

            static Vector2 ProjUV(Vector3 p, Vector3 n)
            {
                if (Mathf.Abs(n.y) > 0.5f)
                    return new Vector2(p.x * 0.5f, p.z * 0.5f);
                Vector2 h = new Vector2(-n.z, n.x);
                if (h.sqrMagnitude > 1e-6f) h.Normalize();
                return new Vector2((p.x * h.x + p.z * h.y) * 0.5f, p.y * 0.5f);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static void BuildRetainingWalls(MeshGen wallGen, MeshGen copingGen)
        {
            const float Thick = 0.52f;
            const float CopeW = 0.58f;
            const float CopeH = 0.065f;
            const float DeepBot = 1.85f;

            // --- A0. Sloped stone spandrel cheek walls strictly outside NE & SW kerbs_0 of diagonal stair C02 ---
            // NE kerbs_0 occupies T in [2.719, 2.821]; spandrel sits at T in [2.830, 3.070] (zero encroachment onto treads/kerb).
            wallGen.AddSlopedSpandrel(new Vector2(-51.640f, 55.812f), new Vector2(-54.384f, 58.556f), DeepBot, 2.57f, 5.06f, 0.24f, copingGen, copeH: 0.055f, copeOverhang: 0.005f);
            // SW kerbs_0 occupies T in [-6.821, -6.719]; spandrel sits at T in [-7.070, -6.830], sealing into the SW retaining wall.
            wallGen.AddSlopedSpandrel(new Vector2(-58.640f, 48.812f), new Vector2(-61.384f, 51.556f), DeepBot, 2.57f, 5.06f, 0.24f, copingGen, copeH: 0.055f, copeOverhang: 0.005f);

            // --- A. Upper 5.12m South Wall (parallel to C02 NE kerb at T=3.13 -> miter to Z=57.84 -> Houses 20 & 21 -> C03) ---
            Vector2 w0 = new Vector2(-54.27f, 58.70f);
            Vector2 w1 = new Vector2(-53.41f, 57.84f);
            Vector2 w2 = new Vector2(-41.68f, 57.84f);
            Vector2 w3 = new Vector2(-39.32f, 57.84f);
            Vector2 w4 = new Vector2(-39.32f, 58.95f);

            wallGen.AddMiteredWallRun(new[] { w0, w1, w2 }, DeepBot, 5.125f, Thick);
            wallGen.AddWallSegment(w2, w3, 3.40f, 5.125f, Thick);
            wallGen.AddWallSegment(w3, w4, 3.40f, 5.125f, 0.24f);

            copingGen.AddMiteredCopingRun(new[] { w0, w1, w3 }, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(w3, w4, 5.125f, CopeH, 0.30f, endExtend: 0.02f);

            foreach (var px in new[] { -49.28f, -45.50f, -41.68f, -39.38f })
                wallGen.AddPier(new Vector2(px, 57.84f), px <= -41.68f ? DeepBot : 3.40f, 5.125f, 0.48f, copingGen);

            // --- B. Upper 5.12m Gap Wall between C03 east cheek and C04 south-top kerb ---
            Vector2 g0 = new Vector2(-37.48f, 58.95f);
            Vector2 g1 = new Vector2(-37.48f, 57.84f);
            Vector2 g2 = new Vector2(-36.05f, 57.84f);
            Vector2 g3 = new Vector2(-36.05f, 58.30f);

            wallGen.AddWallSegment(g0, g1, 3.40f, 5.125f, 0.24f);
            wallGen.AddWallSegment(g1, g2, 3.40f, 5.125f, Thick);
            wallGen.AddWallSegment(g2, g3, 3.40f, 5.125f, 0.28f);
            copingGen.AddCopingSegment(g0, g1, 5.125f, CopeH, 0.30f, endExtend: 0.02f);
            copingGen.AddCopingSegment(g1, g2, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            wallGen.AddPier(new Vector2(-37.42f, 57.84f), 3.40f, 5.125f, 0.48f, copingGen);
            wallGen.AddPier(g2, 3.40f, 5.125f, 0.48f, copingGen);

            // --- C. East 5.12m Overlook & Cliff Retaining Wall (Screenshots 7 & 8) ---
            Vector2 e0 = new Vector2(-35.92f, 63.02f);
            Vector2 e1 = new Vector2(-30.16f, 63.02f);
            Vector2 e2 = new Vector2(-30.16f, 72.56f);
            Vector2 e3 = new Vector2(-31.72f, 72.56f);

            wallGen.AddWallSegment(new Vector2(-36.12f, 63.02f), e1, DeepBot, 5.125f, Thick);
            wallGen.AddWallSegment(e1, e2, 1.05f, 5.125f, Thick);
            wallGen.AddWallSegment(e2, e3, 1.05f, 5.125f, Thick);

            copingGen.AddCopingSegment(new Vector2(-36.12f, 63.02f), e1, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(e1, e2, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(e2, e3, 5.125f, CopeH, CopeW, endExtend: 0.02f);

            wallGen.AddPier(e0, 4.65f, 5.125f, 0.46f, copingGen);
            wallGen.AddPier(e1, DeepBot, 5.125f, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(-30.16f, 65.52f), DeepBot, 5.125f, 0.52f, copingGen);
            wallGen.AddPier(new Vector2(-30.16f, 69.00f), DeepBot, 5.125f, 0.52f, copingGen);
            wallGen.AddPier(e2, 1.05f, 5.125f, 0.54f, copingGen);

            // --- D. Mid 3.84m Terrace Retaining Walls (Screenshots 2 & 4, flanking Stair_11 at Z=47.2..50.2) ---
            Vector2 m0 = new Vector2(-41.68f, 57.84f);
            Vector2 m1 = new Vector2(-41.68f, 53.84f);
            Vector2 m2 = new Vector2(-39.44f, 51.60f);
            Vector2 m3 = new Vector2(-39.44f, 50.32f);

            wallGen.AddWallSegment(m0, m1, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m1, m2, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m2, m3, DeepBot, 3.845f, Thick);
            copingGen.AddCopingSegment(m0, m1, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m1, m2, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m2, m3, 3.845f, CopeH, CopeW, endExtend: 0.02f);

            wallGen.AddPier(m1, DeepBot, 3.845f, 0.52f, copingGen);
            wallGen.AddPier(m2, DeepBot, 3.845f, 0.52f, copingGen);
            wallGen.AddPier(m3, DeepBot, 3.845f, 0.52f, copingGen);

            Vector2 m4 = new Vector2(-39.44f, 47.08f);
            Vector2 m5 = new Vector2(-39.44f, 45.04f);
            Vector2 m6 = new Vector2(-32.08f, 45.04f);
            Vector2 m7 = new Vector2(-32.08f, 58.15f);

            wallGen.AddWallSegment(m4, m5, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m5, m6, DeepBot, 3.845f, Thick);
            wallGen.AddWallSegment(m6, m7, DeepBot, 3.845f, Thick);
            copingGen.AddCopingSegment(m4, m5, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m5, m6, 3.845f, CopeH, CopeW, endExtend: 0.02f);
            copingGen.AddCopingSegment(m6, m7, 3.845f, CopeH, CopeW, endExtend: 0.02f);

            wallGen.AddPier(m4, DeepBot, 3.845f, 0.52f, copingGen);
            wallGen.AddPier(m5, DeepBot, 3.845f, 0.54f, copingGen);
            wallGen.AddPier(m6, DeepBot, 3.845f, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(-32.08f, 51.60f), DeepBot, 3.845f, 0.52f, copingGen);

            // --- E. SW 5.12m Plateau Cliff & Diagonal Stair Left Retaining Wall (bridging extra_stairs at X=-72.08 to C02) ---
            Vector2 sw0 = new Vector2(-71.80f, 48.62f);
            Vector2 sw1 = new Vector2(-71.80f, 47.92f);
            Vector2 sw2 = new Vector2(-59.62f, 47.92f);
            Vector2 sw3 = new Vector2(-58.81f, 48.73f);
            Vector2 sw4 = new Vector2(-61.54f, 51.46f);
            var swPts = new[] { sw0, sw1, sw2, sw3, sw4 };
            wallGen.AddMiteredWallRun(swPts, DeepBot, 5.125f, Thick);
            copingGen.AddMiteredCopingRun(swPts, 5.125f, CopeH, CopeW, endExtend: 0.02f);
            wallGen.AddPier(new Vector2(-68.20f, 47.92f), DeepBot, 5.125f, 0.54f, copingGen);
            wallGen.AddPier(new Vector2(-63.90f, 47.92f), DeepBot, 5.125f, 0.54f, copingGen);
        }

        static void BuildEastOverlookBalustrade(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen)
        {
            const float BaseY = 5.12f;
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-35.92f, BaseY, 63.06f), new Vector3(-30.22f, BaseY, 63.06f), segs: 3);
            AddBalustradeRun(wallGen, copingGen, ironGen, new Vector3(-30.22f, BaseY, 63.06f), new Vector3(-30.22f, BaseY, 65.50f), segs: 1);
        }

        static void AddBalustradeRun(MeshGen wallGen, MeshGen copingGen, MeshGen ironGen, Vector3 from, Vector3 to, int segs)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * 0.21f, new Vector3(0.30f, 0.42f, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.38f, 0.08f, totalLen), yaw);

            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * 0.50f, new Vector3(0.42f, 1.00f, 0.42f), yaw);
                copingGen.AddBox(p + Vector3.up * 1.05f, new Vector3(0.52f, 0.10f, 0.52f), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.21f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.21f);
                float span = Vector3.Distance(p0, p1);
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * 0.62f, new Vector3(0.05f, 0.05f, span), yaw);
                ironGen.AddBox(smid + Vector3.up * 0.96f, new Vector3(0.05f, 0.05f, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.26f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * 0.74f, new Vector3(0.03f, 0.48f, 0.03f), yaw);
                }
            }
        }

        static void BuildBench(MeshGen stoneGen, MeshGen woodGen, Vector3 pos, float yawDeg)
        {
            stoneGen.AddBox(pos + new Vector3(-0.75f, 0.20f, 0f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(0.75f, 0.20f, 0f), new Vector3(0.18f, 0.40f, 0.52f), yawDeg);
            woodGen.AddBox(pos + new Vector3(0f, 0.43f, 0.04f), new Vector3(1.95f, 0.07f, 0.52f), yawDeg);
            woodGen.AddBox(pos + new Vector3(0f, 0.74f, -0.22f), new Vector3(1.95f, 0.34f, 0.07f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(-0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
            stoneGen.AddBox(pos + new Vector3(0.78f, 0.58f, -0.22f), new Vector3(0.08f, 0.38f, 0.08f), yawDeg);
        }

        static void BuildLanternPost(MeshGen frameGen, MeshGen glowGen, Vector3 pos)
        {
            frameGen.AddBox(pos + Vector3.up * 0.18f, new Vector3(0.30f, 0.36f, 0.30f));
            frameGen.AddBox(pos + Vector3.up * 1.32f, new Vector3(0.09f, 1.98f, 0.09f));
            frameGen.AddBox(pos + Vector3.up * 2.34f, new Vector3(0.30f, 0.06f, 0.30f));
            frameGen.AddBox(pos + Vector3.up * 2.68f, new Vector3(0.34f, 0.08f, 0.34f));
            frameGen.AddBox(pos + Vector3.up * 2.79f, new Vector3(0.14f, 0.14f, 0.14f));
            foreach (var sx in new[] { -0.11f, 0.11f })
            foreach (var sz in new[] { -0.11f, 0.11f })
                frameGen.AddBox(pos + new Vector3(sx, 2.51f, sz), new Vector3(0.03f, 0.28f, 0.03f));
            glowGen.AddBox(pos + Vector3.up * 2.51f, new Vector3(0.17f, 0.24f, 0.17f));
        }

        static Dictionary<string, Mesh> LoadOriginalReliefMeshByGoName()
        {
            var result = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var reliefAssetMeshes = LoadAssetMeshLookup(ReliefMeshesPath);

            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    string goName = mf.gameObject.name;
                    if (mf.sharedMesh == null) continue;
                    if (AssetDatabase.GetAssetPath(mf.sharedMesh) == ReliefMeshesPath)
                        result[goName] = mf.sharedMesh;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            foreach (var m in reliefAssetMeshes.Values)
            {
                if (!result.ContainsKey("steps_0") && m.vertexCount == 2940 && m.bounds.min.y < 2.50f) result["steps_0"] = m;
                else if (!result.ContainsKey("nosing_0") && m.vertexCount == 2940 && m.bounds.min.y >= 2.50f) result["nosing_0"] = m;
                else if (!result.ContainsKey("kerbs_0") && m.vertexCount == 7026) result["kerbs_0"] = m;
                else if (!result.ContainsKey("kerbs_1") && m.vertexCount == 7596) result["kerbs_1"] = m;
                else if (!result.ContainsKey("walls_0") && m.vertexCount == 2640) result["walls_0"] = m;
                else if (!result.ContainsKey("relief_45") && m.vertexCount == 168) result["relief_45"] = m;
            }
            return result;
        }

        static Dictionary<string, Mesh> LoadAssetMeshLookup(string assetPath)
        {
            var dict = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (obj is Mesh m) dict[m.name] = m;
            }
            return dict;
        }

        static Mesh FindOriginalArenaMesh(Dictionary<string, Mesh> arenaLib, Mesh currentMesh, string propName)
        {
            if (arenaLib.TryGetValue(propName, out var byGoName)) return byGoName;
            if (currentMesh != null)
            {
                if (AssetDatabase.GetAssetPath(currentMesh) == ArenaMeshesPath) return currentMesh;
                string baseName = currentMesh.name.Replace("_nw_trimmed", "");
                if (arenaLib.TryGetValue(baseName, out var byBase)) return byBase;
            }
            return currentMesh;
        }

        static Mesh TrimMeshOutsideRects(Mesh src, string newName, Rect[] boxes)
        {
            var dst = UnityEngine.Object.Instantiate(src);
            dst.name = src.name.StartsWith("ArenaBase_", StringComparison.Ordinal) ? src.name + "_nw_trimmed" : newName;

            var verts = dst.vertices;
            for (int s = 0; s < dst.subMeshCount; s++)
            {
                var tris = dst.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 c = (verts[tris[t]] + verts[tris[t + 1]] + verts[tris[t + 2]]) * (1f / 3f);
                    var pt = new Vector2(c.x, c.z);
                    bool drop = false;
                    for (int b = 0; b < boxes.Length; b++)
                    {
                        if (boxes[b].Contains(pt)) { drop = true; break; }
                    }
                    if (drop) continue;
                    kept.Add(tris[t]);
                    kept.Add(tris[t + 1]);
                    kept.Add(tris[t + 2]);
                }
                dst.SetTriangles(kept, s);
            }
            dst.RecalculateBounds();
            return dst;
        }

        static void WireReliefPrefab(
            Dictionary<string, Mesh> trimmedRelief,
            Mesh wallsMesh, Mesh copingMesh,
            Material wallMat, Material copingMat, Material stepsMat, Material nosingMat, Material groundMat)
        {
            _ = stepsMat; _ = nosingMat; _ = groundMat;
            var root = PrefabUtility.LoadPrefabContents(ReliefPrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (trimmedRelief.TryGetValue(mf.gameObject.name, out var tm))
                        mf.sharedMesh = tm;
                }

                var fuyukiRelief = root.transform.Find("FuyukiRelief") ?? root.transform;
                var old = fuyukiRelief.Find("NWRetainingWalls");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NWRetainingWalls");
                group.transform.SetParent(fuyukiRelief, false);
                AddNode(group.transform, "walls_nw_retaining", wallsMesh, wallMat, MapSurfaceKind.Obstacle, false);
                AddNode(group.transform, "kerbs_nw_retaining", copingMesh, copingMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ReliefPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireArenaBasePrefab(
            Dictionary<string, Mesh> trimmedArena,
            Mesh paraWallMesh, Mesh ironMesh, Mesh stoneMesh, Mesh woodMesh, Mesh lanternFrameMesh, Mesh lanternGlowMesh,
            Material wallMat, Material ironMat, Material stoneMat, Material woodMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var kv in trimmedArena)
                {
                    var t = root.transform.Find(kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf))
                        mf.sharedMesh = kv.Value;
                }

                var old = root.transform.Find("NWOverlookPlaza");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NWOverlookPlaza");
                group.transform.SetParent(root.transform, false);
                AddNode(group.transform, "NWOverlookBalustradeWall", paraWallMesh, wallMat, MapSurfaceKind.Obstacle, false);
                AddNode(group.transform, "NWOverlookBalustradeIron", ironMesh, ironMat, MapSurfaceKind.Ignored, false);
                AddNode(group.transform, "NWOverlookBenchStone", stoneMesh, stoneMat, MapSurfaceKind.Ignored, false);
                AddNode(group.transform, "NWOverlookBenchWood", woodMesh, woodMat, MapSurfaceKind.Ignored, false);
                AddNode(group.transform, "NWOverlookLanternFrame", lanternFrameMesh, ironMat, MapSurfaceKind.Ignored, false);
                AddNode(group.transform, "NWOverlookLanternGlow", lanternGlowMesh, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateNWTrees()
        {
            var root = PrefabUtility.LoadPrefabContents(TreesPrefabPath);
            try
            {
                bool changed = false;
                foreach (var tr in root.GetComponentsInChildren<FuyukiTreeInstance>(true))
                {
                    Vector3 p = tr.transform.localPosition;
                    string n = tr.gameObject.name;
                    if (p.x >= -36.3f && p.x <= -35.2f && p.z >= 58.4f && p.z <= 61.0f)
                    {
                        if (tr.gameObject.activeSelf) { tr.gameObject.SetActive(false); changed = true; }
                    }
                    else if (Mathf.Abs(p.x - (-51.06f)) < 0.4f && Mathf.Abs(p.z - 58.84f) < 0.4f)
                    {
                        if (Mathf.Abs(p.y - 5.08f) > 0.02f)
                        {
                            tr.transform.localPosition = new Vector3(p.x, 5.08f, p.z);
                            changed = true;
                        }
                    }
                    else if (n == "FuyukiTree_tex_370_02_17")
                    {
                        var target = new Vector3(-62.75f, 5.08f, 48.70f);
                        if ((p - target).sqrMagnitude > 1e-4f) { tr.transform.localPosition = target; changed = true; }
                    }
                    else if (n == "FuyukiTree_tex_370_02_16")
                    {
                        var target = new Vector3(-69.06f, 5.08f, 48.68f);
                        if ((p - target).sqrMagnitude > 1e-4f) { tr.transform.localPosition = target; changed = true; }
                    }
                    else if (n == "FuyukiTree_tex_370_02_15")
                    {
                        var target = new Vector3(-59.75f, 2.52f, 46.95f);
                        if ((p - target).sqrMagnitude > 1e-4f) { tr.transform.localPosition = target; changed = true; }
                    }
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, TreesPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void UpdateNWLights(Vector3 lanternPos)
        {
            var root = PrefabUtility.LoadPrefabContents(StreetLampsPrefabPath);
            try
            {
                var old = root.transform.Find("NWOverlookLights");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var group = new GameObject("NWOverlookLights");
                group.transform.SetParent(root.transform, false);

                var go = new GameObject("NWOverlookLamp_00");
                go.transform.SetParent(group.transform, false);
                go.transform.localPosition = lanternPos + Vector3.up * 2.60f;

                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1.0f, 0.74f, 0.40f, 1f);
                light.range = 8.5f;
                light.intensity = 0f;
                light.enabled = false;
                light.shadows = LightShadows.None;

                var nl = go.AddComponent<MapNightLight>();
                nl.MaxIntensity = 5.0f;

                PrefabUtility.SaveAsPrefabAsset(root, StreetLampsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void SaveMeshLibrary(string assetPath, Mesh[] meshes)
        {
            if (File.Exists(assetPath))
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Length; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        static void AddNode(Transform parent, string name, Mesh mesh, Material mat, MapSurfaceKind roleKind, bool isOccluder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var role = go.AddComponent<MapSurfaceRole>();
            role.Role = roleKind;
            role.IsOccluder = isOccluder;
        }
    }
}
