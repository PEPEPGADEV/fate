using System;
using System.Collections.Generic;
using System.IO;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    public static partial class FuyukiSouthRiverBuilder
    {
        sealed class MeshGen
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> norms = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f, float tiltDegX = 0f)
            {
                Vector3 h = size * 0.5f;
                Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, 0f);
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

            public void AddMiteredWallRun(Vector2[] pts, float yBot, float yTop, float thickness)
            {
                if (pts == null || pts.Length < 2) return;
                int n = pts.Length;
                var dirs = new Vector2[n - 1];
                var rights = new Vector2[n - 1];
                for (int i = 0; i < n - 1; i++)
                {
                    dirs[i] = (pts[i + 1] - pts[i]).normalized;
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
                        miter = t * (hw / Mathf.Max(0.35f, Vector2.Dot(t, rights[k])));
                    }
                    left[k] = pts[k] - miter;
                    right[k] = pts[k] + miter;
                }
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 l0b = new Vector3(left[i].x, yBot, left[i].y), l1b = new Vector3(left[i + 1].x, yBot, left[i + 1].y);
                    Vector3 r0b = new Vector3(right[i].x, yBot, right[i].y), r1b = new Vector3(right[i + 1].x, yBot, right[i + 1].y);
                    Vector3 l0t = new Vector3(left[i].x, yTop, left[i].y), l1t = new Vector3(left[i + 1].x, yTop, left[i + 1].y);
                    Vector3 r0t = new Vector3(right[i].x, yTop, right[i].y), r1t = new Vector3(right[i + 1].x, yTop, right[i + 1].y);
                    Vector3 rn = new Vector3(rights[i].x, 0f, rights[i].y);
                    AddQuad(l0t, l1t, r1t, r0t, Vector3.up);
                    AddQuad(r0b, r1b, l1b, l0b, Vector3.down);
                    AddQuad(r0b, r0t, r1t, r1b, rn);
                    AddQuad(l0b, l1b, l1t, l0t, -rn);
                    if (i == 0) AddQuad(l0b, l0t, r0t, r0b, new Vector3(-dirs[0].x, 0f, -dirs[0].y));
                    if (i == n - 2) AddQuad(r1b, r1t, l1t, l1b, new Vector3(dirs[n - 2].x, 0f, dirs[n - 2].y));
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

            public void AddSlopedWingBlock(Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1, float width, MeshGen copingGen)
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
                Vector3 topN = Vector3.Cross(rightN, slopeDir).normalized; if (topN.y < 0f) topN = -topN;

                AddQuad(Pt(0f, -hw, yBot), Pt(len, -hw, yBot), Pt(len, -hw, yTop1), Pt(0f, -hw, yTop0), leftN);
                AddQuad(Pt(0f, hw, yBot), Pt(0f, hw, yTop0), Pt(len, hw, yTop1), Pt(len, hw, yBot), rightN);
                AddQuad(Pt(0f, -hw, yBot), Pt(0f, -hw, yTop0), Pt(0f, hw, yTop0), Pt(0f, hw, yBot), backN);
                AddQuad(Pt(len, -hw, yBot), Pt(len, hw, yBot), Pt(len, hw, yTop1), Pt(len, -hw, yTop1), fwdN);
                AddQuad(Pt(0f, -hw, yTop0), Pt(len, -hw, yTop1), Pt(len, hw, yTop1), Pt(0f, hw, yTop0), topN);

                const float copeH = 0.06f;
                float chw = hw + 0.025f;
                copingGen.AddQuad(Pt(0f, -chw, yTop0 + copeH), Pt(len, -chw, yTop1 + copeH), Pt(len, chw, yTop1 + copeH), Pt(0f, chw, yTop0 + copeH), topN);
                copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(len, -chw, yTop1), Pt(len, -chw, yTop1 + copeH), Pt(0f, -chw, yTop0 + copeH), leftN);
                copingGen.AddQuad(Pt(0f, chw, yTop0), Pt(0f, chw, yTop0 + copeH), Pt(len, chw, yTop1 + copeH), Pt(len, chw, yTop1), rightN);
                copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(0f, -chw, yTop0 + copeH), Pt(0f, chw, yTop0 + copeH), Pt(0f, chw, yTop0), backN);
                copingGen.AddQuad(Pt(len, -chw, yTop1), Pt(len, chw, yTop1), Pt(len, chw, yTop1 + copeH), Pt(len, -chw, yTop1 + copeH), fwdN);
            }

            public void AddHorizontalCylinderX(Vector3 center, float radius, float lengthX, int sides = 12)
            {
                float hx = lengthX * 0.5f;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides;
                    float a1 = (i + 1) * Mathf.PI * 2f / sides;
                    float y0 = Mathf.Sin(a0) * radius, z0 = Mathf.Cos(a0) * radius;
                    float y1 = Mathf.Sin(a1) * radius, z1 = Mathf.Cos(a1) * radius;
                    Vector3 p00 = center + new Vector3(-hx, y0, z0), p10 = center + new Vector3(hx, y0, z0);
                    Vector3 p01 = center + new Vector3(-hx, y1, z1), p11 = center + new Vector3(hx, y1, z1);
                    Vector3 n = new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f).normalized;
                    AddQuad(p00, p01, p11, p10, n);
                    AddTri(center + new Vector3(hx, 0f, 0f), p10, p11, Vector3.right);
                    AddTri(center + new Vector3(-hx, 0f, 0f), p01, p00, Vector3.left);
                }
            }

            public void AddVerticalCylinder(Vector3 baseCenter, float radius, float height, int sides = 12)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides;
                    float a1 = (i + 1) * Mathf.PI * 2f / sides;
                    float x0 = Mathf.Cos(a0) * radius, z0 = Mathf.Sin(a0) * radius;
                    float x1 = Mathf.Cos(a1) * radius, z1 = Mathf.Sin(a1) * radius;
                    Vector3 b0 = baseCenter + new Vector3(x0, 0f, z0), b1 = baseCenter + new Vector3(x1, 0f, z1);
                    Vector3 t0 = b0 + Vector3.up * height, t1 = b1 + Vector3.up * height;
                    Vector3 n = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f).normalized;
                    AddQuad(b0, t0, t1, b1, n);
                    AddTri(baseCenter + Vector3.up * height, t1, t0, Vector3.up);
                }
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { AddTri(a, b, c, n); AddTri(a, c, d, n); }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(ProjUV(a, n)); uvs.Add(ProjUV(b, n)); uvs.Add(ProjUV(c, n));
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); }
                else { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            }

            static Vector2 ProjUV(Vector3 p, Vector3 n)
            {
                if (Mathf.Abs(n.y) > 0.5f) return new Vector2(p.x * 0.5f, p.z * 0.5f);
                Vector2 h = new Vector2(-n.z, n.x);
                if (h.sqrMagnitude > 1e-6f) h.Normalize();
                return new Vector2((p.x * h.x + p.z * h.y) * 0.5f, p.y * 0.5f);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static void BuildCanalAndUpperWalls(
            MeshGen canalWallGen, MeshGen canalCopeGen,
            MeshGen upperWallGen, MeshGen upperCopeGen,
            MeshGen drainCollarGen, MeshGen drainDarkGen,
            MeshGen handrailGen)
        {
            const float CanalBot = -0.45f, CanalTop = 1.285f, UpperBot = 0.85f, UpperTop = 2.565f;
            const float Thick = 0.48f, CopeW = 0.56f, CopeH = 0.065f;

            // --- 1. West Lower Canal Wall (X = -0.08, U-recessed around water stairs & flared into Red Bridge west abutment) ---
            var wSeg1 = new[] { new Vector2(-0.08f, -24.50f), new Vector2(-0.08f, -7.68f), new Vector2(-2.72f, -7.68f) };
            var wSeg2 = new[] { new Vector2(-2.72f,  -3.68f), new Vector2(-0.08f, -3.68f), new Vector2(-0.08f,  8.64f), new Vector2(-2.72f, 8.64f) };
            var wSeg3 = new[] { new Vector2(-2.72f,  12.64f), new Vector2(-0.08f, 12.64f), new Vector2(-0.08f, 14.40f), new Vector2(-1.68f, 17.76f) };
            foreach (var seg in new[] { wSeg1, wSeg2, wSeg3 })
            {
                canalWallGen.AddMiteredWallRun(seg, CanalBot, CanalTop, Thick);
                canalCopeGen.AddMiteredCopingRun(seg, CanalTop, CopeH, CopeW);
            }

            // --- 2. East Lower Canal Wall (X = +13.04, U-recessed around water stairs & flared into Red Bridge east abutment) ---
            var eSeg1 = new[] { new Vector2(13.04f, -24.50f), new Vector2(13.04f, -7.68f), new Vector2(15.68f, -7.68f) };
            var eSeg2 = new[] { new Vector2(15.68f,  -3.68f), new Vector2(13.04f, -3.68f), new Vector2(13.04f,  8.64f), new Vector2(15.68f, 8.64f) };
            var eSeg3 = new[] { new Vector2(15.68f,  12.64f), new Vector2(13.04f, 12.64f), new Vector2(13.04f, 14.40f), new Vector2(19.12f, 17.76f) };
            foreach (var seg in new[] { eSeg1, eSeg2, eSeg3 })
            {
                canalWallGen.AddMiteredWallRun(seg, CanalBot, CanalTop, Thick);
                canalCopeGen.AddMiteredCopingRun(seg, CanalTop, CopeH, CopeW);
            }

            // --- 3. Circular Storm-Drain Outfalls (стоки) on both canal walls (matching Screenshot 2) ---
            foreach (float dz in new[] { -13.20f, -0.80f, 4.80f, 14.10f })
            {
                AddStormDrain(drainCollarGen, drainDarkGen, new Vector3(0.16f, 0.72f, dz), dirX: 1f);
                if (dz < 13.5f)
                    AddStormDrain(drainCollarGen, drainDarkGen, new Vector3(12.80f, 0.72f, dz), dirX: -1f);
            }

            // --- 4. Center Steel Handrails on all 8 South River Staircases (matching Screenshot 2) ---
            foreach (float sz in new[] { -5.68f, 10.64f })
            {
                AddStairCenterHandrail(handrailGen, new Vector3(-0.20f, 0.06f, sz), new Vector3(-2.64f, 1.28f, sz));
                AddStairCenterHandrail(handrailGen, new Vector3(13.16f, 0.06f, sz), new Vector3(15.60f, 1.28f, sz));
                AddStairCenterHandrail(handrailGen, new Vector3(-4.56f, 1.28f, sz), new Vector3(-7.44f, 2.56f, sz));
                AddStairCenterHandrail(handrailGen, new Vector3(17.52f, 1.28f, sz), new Vector3(20.40f, 2.56f, sz));
            }

            // --- 5. Upper 1.28 -> 2.56m Retaining Walls (U-recessed around upper stairs so 2.56m plazas have zero unretained grass dips) ---
            var wu1 = new[] { new Vector2(-4.56f, -18.50f), new Vector2(-4.56f, -7.68f), new Vector2(-7.52f, -7.68f) };
            var wu2 = new[] { new Vector2(-7.52f,  -3.68f), new Vector2(-4.56f, -3.68f), new Vector2(-4.56f,  8.64f), new Vector2(-7.52f, 8.64f) };
            var wu3 = new[] { new Vector2(-7.52f,  12.64f), new Vector2(-4.56f, 12.64f), new Vector2(-4.56f, 16.55f) };
            var eu1 = new[] { new Vector2(17.52f, -18.50f), new Vector2(17.52f, -7.68f), new Vector2(20.48f, -7.68f) };
            var eu2 = new[] { new Vector2(20.48f,  -3.68f), new Vector2(17.52f, -3.68f), new Vector2(17.52f,  8.64f), new Vector2(20.48f, 8.64f) };
            var eu3 = new[] { new Vector2(20.48f,  12.64f), new Vector2(17.52f, 12.64f), new Vector2(17.52f, 16.55f) };
            foreach (var seg in new[] { wu1, wu2, wu3, eu1, eu2, eu3 })
            {
                upperWallGen.AddMiteredWallRun(seg, UpperBot, UpperTop, Thick);
                upperCopeGen.AddMiteredCopingRun(seg, UpperTop, CopeH, CopeW);
            }
        }

        static void AddStormDrain(MeshGen collarGen, MeshGen darkGen, Vector3 wallFacePos, float dirX)
        {
            collarGen.AddHorizontalCylinderX(wallFacePos + new Vector3(dirX * 0.04f, 0f, 0f), radius: 0.31f, lengthX: 0.14f, sides: 12);
            darkGen.AddHorizontalCylinderX(wallFacePos + new Vector3(dirX * 0.055f, 0f, 0f), radius: 0.22f, lengthX: 0.13f, sides: 12);
            // Subtle dark spill apron down to waterline
            collarGen.AddBox(wallFacePos + new Vector3(dirX * 0.01f, -0.34f, 0f), new Vector3(0.03f, 0.36f, 0.34f));
        }

        static void AddStairCenterHandrail(MeshGen hg, Vector3 bot, Vector3 top)
        {
            const float railH = 0.78f;
            for (int i = 0; i <= 3; i++)
            {
                Vector3 p = Vector3.Lerp(bot, top, i / 3f);
                hg.AddBox(p + Vector3.up * (railH * 0.5f), new Vector3(0.045f, railH, 0.045f));
            }
            Vector3 a = bot + Vector3.up * railH, b = top + Vector3.up * railH;
            Vector3 d = b - a;
            float len = d.magnitude;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(d.y / len) * Mathf.Rad2Deg;
            hg.AddBox((a + b) * 0.5f, new Vector3(0.05f, 0.05f, len + 0.08f), yawDeg: yaw, tiltDegX: pitch);
        }

        static void BuildPromenadeRailings(MeshGen postGen, MeshGen capGen, MeshGen barGen)
        {
            // Upper 2.56m promenade railings matching Screenshot 2 (stone pillars + bronze-iron rails)
            foreach (var (z0, z1, segs) in new[] { (-16.00f, -7.85f, 3), (-3.50f, 8.46f, 4), (12.82f, 16.20f, 1) })
            {
                AddRiverRailRun(postGen, capGen, barGen, new Vector3(-4.60f, PromY, z0), new Vector3(-4.60f, PromY, z1), segs);
                AddRiverRailRun(postGen, capGen, barGen, new Vector3(17.56f, PromY, z0), new Vector3(17.56f, PromY, z1), segs);
            }

            // South Z = -16.00m boundary railings across the 1.28m Lower Quays & immediate promenade ends
            AddRiverRailRun(postGen, capGen, barGen, new Vector3(-4.48f, QuayY, -16.00f), new Vector3(-0.24f, QuayY, -16.00f), 2);
            AddRiverRailRun(postGen, capGen, barGen, new Vector3(13.20f, QuayY, -16.00f), new Vector3(17.44f, QuayY, -16.00f), 2);
        }

        static void AddRiverRailRun(MeshGen postGen, MeshGen capGen, MeshGen barGen, Vector3 from, Vector3 to, int segs)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < 0.25f) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float segLen = totalLen / segs;

            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                postGen.AddBox(p + Vector3.up * 0.46f, new Vector3(0.34f, 0.92f, 0.34f), yaw);
                capGen.AddBox(p + Vector3.up * 0.96f, new Vector3(0.42f, 0.08f, 0.42f), yaw);
            }
            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + 0.17f);
                Vector3 p1 = from + dir * ((s + 1) * segLen - 0.17f);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.15f) continue;
                Vector3 mid = (p0 + p1) * 0.5f;
                barGen.AddBox(mid + Vector3.up * 0.28f, new Vector3(0.045f, 0.045f, span), yaw);
                barGen.AddBox(mid + Vector3.up * 0.56f, new Vector3(0.045f, 0.045f, span), yaw);
                barGen.AddBox(mid + Vector3.up * 0.82f, new Vector3(0.055f, 0.055f, span), yaw);
                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / 0.34f));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    barGen.AddBox(pk + Vector3.up * 0.55f, new Vector3(0.03f, 0.54f, 0.03f), yaw);
                }
            }
        }

        static void BuildSouthBuoyBoom(MeshGen redGen, MeshGen whiteGen, MeshGen cableGen)
        {
            const float bz = -16.00f;
            const float x0 = 0.16f, x1 = 12.80f;

            // Mooring brackets on West & East canal walls + taut boom cable skimming above water
            cableGen.AddBox(new Vector3(x0 + 0.06f, 0.34f, bz), new Vector3(0.16f, 0.22f, 0.22f));
            cableGen.AddBox(new Vector3(x1 - 0.06f, 0.34f, bz), new Vector3(0.16f, 0.22f, 0.22f));
            cableGen.AddBox(new Vector3((x0 + x1) * 0.5f, 0.25f, bz), new Vector3(x1 - x0, 0.045f, 0.045f));

            // 8 alternating red-orange & white floating maritime buoys across the 12.64m channel
            const int count = 8;
            for (int i = 0; i < count; i++)
            {
                float bx = Mathf.Lerp(x0 + 0.95f, x1 - 0.95f, i / (float)(count - 1));
                float bzOff = (i % 2 == 0 ? -0.05f : 0.05f);
                Vector3 pos = new Vector3(bx, 0.02f, bz + bzOff);
                var body = (i % 2 == 0) ? redGen : whiteGen;
                var band = (i % 2 == 0) ? whiteGen : redGen;

                body.AddVerticalCylinder(pos, radius: 0.27f, height: 0.34f, sides: 14);
                band.AddVerticalCylinder(pos + Vector3.up * 0.14f, radius: 0.285f, height: 0.09f, sides: 14);
                body.AddVerticalCylinder(pos + Vector3.up * 0.34f, radius: 0.16f, height: 0.10f, sides: 12);
                cableGen.AddVerticalCylinder(pos + Vector3.up * 0.44f, radius: 0.04f, height: 0.10f, sides: 8);
            }
        }

        static void BuildLanternPost(MeshGen frameGen, MeshGen glowGen, Vector3 pos)
        {
            frameGen.AddBox(pos + Vector3.up * 0.18f, new Vector3(0.32f, 0.36f, 0.32f));
            frameGen.AddBox(pos + Vector3.up * 1.35f, new Vector3(0.10f, 2.05f, 0.10f));
            frameGen.AddBox(pos + Vector3.up * 2.40f, new Vector3(0.32f, 0.06f, 0.32f));
            frameGen.AddBox(pos + Vector3.up * 2.74f, new Vector3(0.36f, 0.08f, 0.36f));
            frameGen.AddBox(pos + Vector3.up * 2.86f, new Vector3(0.16f, 0.16f, 0.16f));
            foreach (var sx in new[] { -0.12f, 0.12f })
            foreach (var sz in new[] { -0.12f, 0.12f })
                frameGen.AddBox(pos + new Vector3(sx, 2.57f, sz), new Vector3(0.03f, 0.30f, 0.03f));
            glowGen.AddBox(pos + Vector3.up * 2.57f, new Vector3(0.18f, 0.26f, 0.18f));
        }

        static Mesh BuildSouthCanalWaterMesh(string name, float southZ)
        {
            var mg = new MeshGen();
            // Main straight channel Z in [southZ, 14.40], X in [-0.15, 13.15] (butt-joins outskirts_water seamlessly)
            mg.AddQuad(
                new Vector3(-0.15f, WaterY, southZ),
                new Vector3(-0.15f, WaterY, 14.40f),
                new Vector3(13.15f, WaterY, 14.40f),
                new Vector3(13.15f, WaterY, southZ),
                Vector3.up);
            // Symmetric flare under Red Arch Bridge Z in [14.40, 17.92] (butt-joins m_water_ti10_000_19_* at exact Z = 17.92)
            mg.AddQuad(
                new Vector3(-0.15f, WaterY, 14.40f),
                new Vector3(-1.75f, WaterY, 17.92f),
                new Vector3(19.20f, WaterY, 17.92f),
                new Vector3(13.15f, WaterY, 14.40f),
                Vector3.up);
            return mg.ToMesh(name);
        }

        static (Mesh ground, Mesh fields, float northWaterZ) BuildShapedOutskirtsMeshes()
        {
            var origLookup = LoadAssetMeshLookup(OutskirtsMeshesPath);
            Mesh outGround = null, outFields = null;
            float northWaterZ = -20.00f;
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var fo = root.transform.Find("FuyukiOutskirts");
                if (fo != null)
                {
                    var wt = fo.Find("outskirts_water");
                    if (wt != null && wt.TryGetComponent<MeshFilter>(out var wmf) && wmf.sharedMesh != null)
                    {
                        float maxSouthChannelZ = float.MinValue;
                        foreach (var wv in wmf.sharedMesh.vertices)
                        {
                            Vector3 wp = wt.TransformPoint(wv);
                            if (wp.z < -5.0f && wp.x >= -1.0f && wp.x <= 14.0f && wp.z > maxSouthChannelZ)
                                maxSouthChannelZ = wp.z;
                        }
                        if (maxSouthChannelZ > -40.0f)
                            northWaterZ = maxSouthChannelZ;
                    }

                    var gt = fo.Find("outskirts_ground");
                    if (gt != null && gt.TryGetComponent<MeshFilter>(out var gmf))
                    {
                        var src = FindOriginalMesh(origLookup, gmf.sharedMesh, OutskirtsMeshesPath, "_sr_shaped");
                        if (src != null && src.isReadable)
                        {
                            outGround = UnityEngine.Object.Instantiate(src);
                            outGround.name = src.name + "_sr_shaped";
                            var v = outGround.vertices;
                            for (int i = 0; i < v.Length; i++)
                            {
                                Vector3 wp = gt.TransformPoint(v[i]);
                                if (wp.z >= -60.0f && wp.z <= -14.0f)
                                {
                                    if (wp.x >= -0.25f && wp.x <= 13.20f)
                                        wp.y = -0.35f;
                                    else if (wp.z >= -24.5f && ((wp.x >= -4.60f && wp.x < -0.25f) || (wp.x > 13.20f && wp.x <= 17.60f)))
                                        wp.y = Mathf.Min(wp.y, QuayY);
                                    v[i] = gt.InverseTransformPoint(wp);
                                }
                            }
                            outGround.vertices = v;
                            outGround.RecalculateNormals();
                            outGround.RecalculateBounds();
                        }
                    }

                    var ft = fo.Find("outskirts_fields");
                    if (ft != null && ft.TryGetComponent<MeshFilter>(out var fmf))
                    {
                        var src = FindOriginalMesh(origLookup, fmf.sharedMesh, OutskirtsMeshesPath, "_sr_trimmed");
                        if (src != null && src.isReadable)
                        {
                            outFields = TrimMeshOutsideRects(src, ft, src.name + "_sr_trimmed",
                                new[] { Rect.MinMaxRect(-4.80f, -26.00f, 17.80f, -14.00f) });
                        }
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return (outGround, outFields, northWaterZ);
        }

        static Dictionary<string, Mesh> BuildTrimmedArenaMeshes(List<Mesh> allMeshes)
        {
            var origArena = LoadAssetMeshLookup(ArenaMeshesPath);
            var trimmed = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = mf.gameObject.name;
                    if (mf.sharedMesh == null) continue;
                    if (n == "m_water_ti10_000_19_0_0" || n == "m_water_ti10_000_19_-1_0")
                    {
                        var src = FindOriginalMesh(origArena, mf.sharedMesh, ArenaMeshesPath, "_sr_trimmed");
                        if (src != null && src.isReadable)
                        {
                            var tm = TrimMeshOutsideRects(src, mf.transform, n + "_sr_trimmed",
                                new[] { Rect.MinMaxRect(-5.0f, -5.0f, 22.0f, 17.92f) });
                            trimmed[n] = tm;
                            allMeshes.Add(tm);
                        }
                    }
                    else if (IsRiverWeedProp(n))
                    {
                        var src = FindOriginalMesh(origArena, mf.sharedMesh, ArenaMeshesPath, "_sr_trimmed");
                        if (src != null && src.isReadable && HasTrianglesInRects(src, mf.transform, RiverFoliageTrimBoxes))
                        {
                            var tm = TrimMeshOutsideRects(src, mf.transform, n + "_sr_trimmed", RiverFoliageTrimBoxes);
                            trimmed[n] = tm;
                            allMeshes.Add(tm);
                        }
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return trimmed;
        }

        static bool IsRiverWeedProp(string n) =>
            (n.EndsWith("_-1_0", StringComparison.Ordinal) || n.EndsWith("_-1_-1", StringComparison.Ordinal) || n.EndsWith("_0_0", StringComparison.Ordinal) || n.EndsWith("_0_-1", StringComparison.Ordinal))
            && (n.StartsWith("m_campfire_rocks", StringComparison.Ordinal)
                || n.StartsWith("m_journey_ivy", StringComparison.Ordinal)
                || n.StartsWith("m_tree_oak_leaves", StringComparison.Ordinal)
                || n.StartsWith("m_bush_", StringComparison.Ordinal)
                || n.StartsWith("m_flowers_", StringComparison.Ordinal)
                || n.StartsWith("m_plants", StringComparison.Ordinal)
                || n.StartsWith("m_petals_", StringComparison.Ordinal)
                || n.StartsWith("m_leaves_", StringComparison.Ordinal)
                || n.StartsWith("m_grass_clump", StringComparison.Ordinal)
                || n.StartsWith("m_lily", StringComparison.Ordinal));

        static void WireRiverPrefab(
            Mesh mCanalW, Mesh mCanalC, Mesh mUpperW, Mesh mUpperC,
            Mesh mDrainCol, Mesh mDrainDark, Mesh mRailPost, Mesh mRailCap,
            Mesh mRailBar, Mesh mHandrail, Mesh mBuoyR, Mesh mBuoyW,
            Mesh mLampF, Mesh mLampG,
            Material canalWallMat, Material canalCopeMat, Material stoneWallMat, Material stoneCopeMat,
            Material drainColMat, Material drainDarkMat, Material railPostMat, Material railCapMat, Material railBarMat,
            Material handrailMat, Material buoyRedMat, Material buoyWhiteMat, Material ironMat, Material glowMat)
        {
            var root = PrefabUtility.LoadPrefabContents(RiverPrefabPath);
            try
            {
                var fr = root.transform.Find("FuyukiRiver") ?? root.transform;
                var old = fr.Find("SouthCanalExtension");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

                var g = new GameObject("SouthCanalExtension");
                g.transform.SetParent(fr, false);

                AddNode(g.transform, "sr_canal_walls", mCanalW, canalWallMat, MapSurfaceKind.Obstacle, false);
                AddNode(g.transform, "sr_canal_coping", mCanalC, canalCopeMat != null ? canalCopeMat : stoneCopeMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_upper_walls", mUpperW, stoneWallMat, MapSurfaceKind.Obstacle, false);
                AddNode(g.transform, "sr_upper_coping", mUpperC, stoneCopeMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_drain_collars", mDrainCol, drainColMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_drain_bores", mDrainDark, drainDarkMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_rail_posts", mRailPost, railPostMat, MapSurfaceKind.Obstacle, false);
                AddNode(g.transform, "sr_rail_caps", mRailCap, railCapMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_rail_bars", mRailBar, railBarMat, MapSurfaceKind.Obstacle, false);
                AddNode(g.transform, "sr_stair_handrails", mHandrail, handrailMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_buoys_red", mBuoyR, buoyRedMat, MapSurfaceKind.Obstacle, false);
                AddNode(g.transform, "sr_buoys_white", mBuoyW, buoyWhiteMat, MapSurfaceKind.Obstacle, false);
                AddNode(g.transform, "sr_lantern_frames", mLampF, ironMat, MapSurfaceKind.Ignored, false);
                AddNode(g.transform, "sr_lantern_glow", mLampG, glowMat, MapSurfaceKind.Ignored, false);

                PrefabUtility.SaveAsPrefabAsset(root, RiverPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireOutskirtsPrefab(Mesh outGround, Mesh outFields)
        {
            var root = PrefabUtility.LoadPrefabContents(OutskirtsPrefabPath);
            try
            {
                var fo = root.transform.Find("FuyukiOutskirts");
                if (fo != null)
                {
                    if (outGround != null)
                    {
                        var gt = fo.Find("outskirts_ground");
                        if (gt != null && gt.TryGetComponent<MeshFilter>(out var gmf)) gmf.sharedMesh = outGround;
                    }
                    if (outFields != null)
                    {
                        var ft = fo.Find("outskirts_fields");
                        if (ft != null && ft.TryGetComponent<MeshFilter>(out var fmf)) fmf.sharedMesh = outFields;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, OutskirtsPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void WireArenaBasePrefab(Dictionary<string, Mesh> trimmedArena, Mesh waterMesh, Material waterMat)
        {
            var root = PrefabUtility.LoadPrefabContents(ArenaBasePrefabPath);
            try
            {
                foreach (var nm in LegacyRiverPropsToDisable)
                {
                    var t = root.transform.Find(nm);
                    if (t != null) t.gameObject.SetActive(false);
                }
                foreach (var kv in trimmedArena)
                {
                    var t = root.transform.Find(kv.Key);
                    if (t != null && t.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = kv.Value;
                }

                var old = root.transform.Find("SouthCanalWater");
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                AddNode(root.transform, "SouthCanalWater", waterMesh, waterMat, MapSurfaceKind.Water, false);

                PrefabUtility.SaveAsPrefabAsset(root, ArenaBasePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Dictionary<string, Mesh> LoadAssetMeshLookup(string assetPath)
        {
            var dict = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                if (obj is Mesh m) dict[m.name] = m;
            return dict;
        }

        static Mesh FindOriginalMesh(Dictionary<string, Mesh> lib, Mesh cur, string origPath, string suffix)
        {
            if (cur == null) return null;
            if (AssetDatabase.GetAssetPath(cur) == origPath) return cur;
            string baseName = cur.name.Replace(suffix, "").Replace("_sr_trimmed", "").Replace("_sr_shaped", "");
            return lib.TryGetValue(baseName, out var orig) ? orig : cur;
        }

        static bool HasTrianglesInRects(Mesh src, Transform xf, Rect[] boxes)
        {
            var v = src.vertices;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 c = xf.TransformPoint((v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) * (1f / 3f));
                    var pt = new Vector2(c.x, c.z);
                    for (int b = 0; b < boxes.Length; b++) if (boxes[b].Contains(pt)) return true;
                }
            }
            return false;
        }

        static Mesh TrimMeshOutsideRects(Mesh src, Transform xf, string newName, Rect[] boxes)
        {
            var dst = UnityEngine.Object.Instantiate(src);
            dst.name = src.name.StartsWith("ArenaBase_", StringComparison.Ordinal) || src.name.StartsWith("Outskirts", StringComparison.Ordinal) ? src.name + "_sr_trimmed" : newName;
            var v = dst.vertices;
            for (int s = 0; s < dst.subMeshCount; s++)
            {
                var tris = dst.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 c = xf.TransformPoint((v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) * (1f / 3f));
                    var pt = new Vector2(c.x, c.z);
                    bool drop = false;
                    for (int b = 0; b < boxes.Length; b++) if (boxes[b].Contains(pt)) { drop = true; break; }
                    if (drop) continue;
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                }
                dst.SetTriangles(kept, s);
            }
            dst.RecalculateBounds();
            return dst;
        }

        static Material EnsureMaterial(string path, Color baseColor, float metallic, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", baseColor); mat.SetFloat("_Metallic", metallic); mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SaveMeshLibrary(string assetPath, Mesh[] meshes)
        {
            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Length; i++) AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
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
