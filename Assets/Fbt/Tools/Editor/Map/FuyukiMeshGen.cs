using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Shared submesh region extractor & stamper for Fuyuki district builders (plinth lamps, botanical clusters, poles).
    /// </summary>
    internal struct FuyukiMeshStamp
    {
        public Vector3[] Verts;
        public Vector3[] Norms;
        public Vector2[] UVs;
        public int[] Tris;

        public static FuyukiMeshStamp ExtractSubmeshRegion(Mesh src, int subMesh, Vector3 pivot, Func<Vector3, Vector3, Vector3, bool> triFilter)
        {
            if (src == null || subMesh < 0 || subMesh >= src.subMeshCount)
                return default;
            var sv = src.vertices;
            var sn = src.normals;
            var suv = src.uv;
            var st = src.GetTriangles(subMesh);
            bool hasNorm = sn != null && sn.Length == sv.Length;
            bool hasUv = suv != null && suv.Length == sv.Length;

            var vOut = new List<Vector3>();
            var nOut = new List<Vector3>();
            var uvOut = new List<Vector2>();
            var tOut = new List<int>();
            var map = new Dictionary<int, int>();

            int MapVert(int idx)
            {
                if (map.TryGetValue(idx, out int mapped)) return mapped;
                mapped = vOut.Count;
                map[idx] = mapped;
                vOut.Add(sv[idx] - pivot);
                nOut.Add(hasNorm ? sn[idx] : Vector3.up);
                uvOut.Add(hasUv ? suv[idx] : Vector2.zero);
                return mapped;
            }

            for (int t = 0; t + 2 < st.Length; t += 3)
            {
                Vector3 a = sv[st[t]], b = sv[st[t + 1]], c = sv[st[t + 2]];
                if (!triFilter(a, b, c)) continue;
                tOut.Add(MapVert(st[t]));
                tOut.Add(MapVert(st[t + 1]));
                tOut.Add(MapVert(st[t + 2]));
            }

            return new FuyukiMeshStamp
            {
                Verts = vOut.ToArray(),
                Norms = nOut.ToArray(),
                UVs = uvOut.ToArray(),
                Tris = tOut.ToArray(),
            };
        }

        public static FuyukiMeshStamp ExtractNormalizedTriRegion(Mesh src, int subMesh, Vector2 pivotXZ, Func<Vector3, Vector3, Vector3, bool> triFilter)
        {
            if (src == null || subMesh < 0 || subMesh >= src.subMeshCount)
                return default;
            var sv = src.vertices;
            var st = src.GetTriangles(subMesh);
            float minY = float.MaxValue;
            int matched = 0;
            for (int t = 0; t + 2 < st.Length; t += 3)
            {
                Vector3 a = sv[st[t]], b = sv[st[t + 1]], c = sv[st[t + 2]];
                if (!triFilter(a, b, c)) continue;
                minY = Mathf.Min(minY, Mathf.Min(a.y, Mathf.Min(b.y, c.y)));
                matched++;
            }
            if (matched == 0) return default;
            return ExtractSubmeshRegion(src, subMesh, new Vector3(pivotXZ.x, minY, pivotXZ.y), triFilter);
        }

        public bool IsValid => Tris != null && Tris.Length >= 3;

        public void Stamp(FuyukiMeshGen dst, Vector3 pos, float yawDeg, Vector3 scale, float tiltDegX = 0f)
        {
            if (!IsValid) return;
            Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, 0f);
            Vector3 invScale = new Vector3(
                Mathf.Abs(scale.x) > 1e-4f ? 1f / scale.x : 1f,
                Mathf.Abs(scale.y) > 1e-4f ? 1f / scale.y : 1f,
                Mathf.Abs(scale.z) > 1e-4f ? 1f / scale.z : 1f);
            bool flipWinding = (scale.x * scale.y * scale.z) < 0f;

            for (int t = 0; t + 2 < Tris.Length; t += 3)
            {
                int i0 = Tris[t];
                int i1 = flipWinding ? Tris[t + 2] : Tris[t + 1];
                int i2 = flipWinding ? Tris[t + 1] : Tris[t + 2];
                dst.AddRawTri(
                    pos + rot * Vector3.Scale(Verts[i0], scale),
                    pos + rot * Vector3.Scale(Verts[i1], scale),
                    pos + rot * Vector3.Scale(Verts[i2], scale),
                    (rot * Vector3.Scale(Norms[i0], invScale)).normalized,
                    (rot * Vector3.Scale(Norms[i1], invScale)).normalized,
                    (rot * Vector3.Scale(Norms[i2], invScale)).normalized,
                    UVs[i0], UVs[i1], UVs[i2]);
            }
        }
    }

    internal readonly struct BalustradeSpec
    {
        public readonly float MinLen;
        public readonly float PlinthWidth, PlinthHeight;
        public readonly float CopingWidth, CopingHeight, CopingY;
        public readonly float PostWidth, PostHeight, PostCapWidth, PostCapHeight, PostCapY, PostInset;
        public readonly float BotRailY, BotRailWidth, BotRailHeight;
        public readonly float TopRailY, TopRailWidth, TopRailHeight;
        public readonly float PicketSpacing, PicketY, PicketWidth, PicketHeight;

        public BalustradeSpec(
            float minLen,
            float plinthWidth, float plinthHeight,
            float copingWidth, float copingHeight, float copingY,
            float postWidth, float postHeight, float postCapWidth, float postCapHeight, float postCapY, float postInset,
            float botRailY, float botRailWidth, float botRailHeight,
            float topRailY, float topRailWidth, float topRailHeight,
            float picketSpacing, float picketY, float picketWidth, float picketHeight)
        {
            MinLen = minLen;
            PlinthWidth = plinthWidth; PlinthHeight = plinthHeight;
            CopingWidth = copingWidth; CopingHeight = copingHeight; CopingY = copingY;
            PostWidth = postWidth; PostHeight = postHeight;
            PostCapWidth = postCapWidth; PostCapHeight = postCapHeight; PostCapY = postCapY; PostInset = postInset;
            BotRailY = botRailY; BotRailWidth = botRailWidth; BotRailHeight = botRailHeight;
            TopRailY = topRailY; TopRailWidth = topRailWidth; TopRailHeight = topRailHeight;
            PicketSpacing = picketSpacing; PicketY = picketY; PicketWidth = picketWidth; PicketHeight = picketHeight;
        }

        public static readonly BalustradeSpec Northeast = new BalustradeSpec(
            minLen: 0.20f,
            plinthWidth: 0.28f, plinthHeight: 0.42f,
            copingWidth: 0.36f, copingHeight: 0.08f, copingY: 0.45f,
            postWidth: 0.38f, postHeight: 0.96f, postCapWidth: 0.46f, postCapHeight: 0.09f, postCapY: 1.00f, postInset: 0.19f,
            botRailY: 0.60f, botRailWidth: 0.045f, botRailHeight: 0.045f,
            topRailY: 0.92f, topRailWidth: 0.045f, topRailHeight: 0.045f,
            picketSpacing: 0.26f, picketY: 0.72f, picketWidth: 0.028f, picketHeight: 0.46f);

        public static readonly BalustradeSpec NorthPark = new BalustradeSpec(
            minLen: 0.25f,
            plinthWidth: 0.30f, plinthHeight: 0.36f,
            copingWidth: 0.36f, copingHeight: 0.06f, copingY: 0.39f,
            postWidth: 0.40f, postHeight: 0.96f, postCapWidth: 0.48f, postCapHeight: 0.08f, postCapY: 1.00f, postInset: 0.20f,
            botRailY: 0.56f, botRailWidth: 0.045f, botRailHeight: 0.045f,
            topRailY: 0.90f, topRailWidth: 0.055f, topRailHeight: 0.050f,
            picketSpacing: 0.24f, picketY: 0.68f, picketWidth: 0.028f, picketHeight: 0.48f);

        public static readonly BalustradeSpec NWTerraces = new BalustradeSpec(
            minLen: 0.20f,
            plinthWidth: 0.30f, plinthHeight: 0.42f,
            copingWidth: 0.38f, copingHeight: 0.08f, copingY: 0.45f,
            postWidth: 0.42f, postHeight: 1.00f, postCapWidth: 0.52f, postCapHeight: 0.10f, postCapY: 1.05f, postInset: 0.21f,
            botRailY: 0.62f, botRailWidth: 0.05f, botRailHeight: 0.05f,
            topRailY: 0.96f, topRailWidth: 0.05f, topRailHeight: 0.05f,
            picketSpacing: 0.26f, picketY: 0.74f, picketWidth: 0.03f, picketHeight: 0.48f);
    }

    /// <summary>
    /// Shared procedural mesh builder for Fuyuki district editors (boxes, mitered walls/copings,
    /// sloped spandrels, piers, pitched roofs, cylinders, handrails, balustrades, rods, and tangent-projected UVs).
    /// </summary>
    internal sealed class FuyukiMeshGen
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> norms = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        public void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f, float tiltDegX = 0f, float tiltDegZ = 0f)
        {
            Vector3 h = size * 0.5f;
            Quaternion rot = Quaternion.Euler(tiltDegX, yawDeg, tiltDegZ);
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

        public void AddSlopedSpandrel(
            Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1,
            float width, FuyukiMeshGen copingGen, float copeH = 0.055f, float copeOverhang = 0.01f)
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

            if (copingGen == null) return;
            float chw = hw + copeOverhang;
            copingGen.AddQuad(Pt(0f, -chw, yTop0 + copeH), Pt(len, -chw, yTop1 + copeH), Pt(len, chw, yTop1 + copeH), Pt(0f, chw, yTop0 + copeH), topN);
            copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(len, -chw, yTop1), Pt(len, -chw, yTop1 + copeH), Pt(0f, -chw, yTop0 + copeH), leftN);
            copingGen.AddQuad(Pt(0f, chw, yTop0), Pt(0f, chw, yTop0 + copeH), Pt(len, chw, yTop1 + copeH), Pt(len, chw, yTop1), rightN);
            copingGen.AddQuad(Pt(0f, -chw, yTop0), Pt(0f, -chw, yTop0 + copeH), Pt(0f, chw, yTop0 + copeH), Pt(0f, chw, yTop0), backN);
            copingGen.AddQuad(Pt(len, -chw, yTop1), Pt(len, chw, yTop1), Pt(len, chw, yTop1 + copeH), Pt(len, -chw, yTop1 + copeH), fwdN);
        }

        public void AddSlopedWingBlock(Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1, float width, FuyukiMeshGen copingGen) =>
            AddSlopedSpandrel(botXZ, topXZ, yBot, yTop0, yTop1, width, copingGen, copeH: 0.06f, copeOverhang: 0.025f);

        public void AddPier(Vector2 xz, float yBot, float yTop, float width, FuyukiMeshGen copingGen, float capH = 0.08f)
        {
            AddBox(new Vector3(xz.x, (yBot + yTop) * 0.5f, xz.y), new Vector3(width, yTop - yBot, width));
            copingGen?.AddBox(new Vector3(xz.x, yTop + capH * 0.5f, xz.y), new Vector3(width + 0.08f, capH, width + 0.08f));
        }

        public void AddPitchedRoof(Vector3 baseCenter, float widthX, float depthZ, float eaveH, float ridgeH, float yawDeg = 0f)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            float hx = widthX * 0.5f, hz = depthZ * 0.5f;
            Vector3 Tr(Vector3 l) => baseCenter + rot * l;
            Vector3 fl = Tr(new Vector3(-hx, eaveH, hz)), fr = Tr(new Vector3(hx, eaveH, hz));
            Vector3 bl = Tr(new Vector3(-hx, eaveH, -hz)), br = Tr(new Vector3(hx, eaveH, -hz));
            Vector3 rf = Tr(new Vector3(0f, ridgeH, hz)), rb = Tr(new Vector3(0f, ridgeH, -hz));

            Vector3 nL = Vector3.Cross(rb - fl, rf - fl).normalized;
            if (nL.y < 0f) nL = -nL;
            AddQuad(fl, bl, rb, rf, nL);
            Vector3 nR = Vector3.Cross(fr - br, rb - br).normalized;
            if (nR.y < 0f) nR = -nR;
            AddQuad(br, fr, rf, rb, nR);
            AddTri(fl, rf, fr, rot * Vector3.forward);
            AddTri(br, rb, bl, rot * Vector3.back);
            AddQuad(bl, fl, fr, br, Vector3.down);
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

        public void AddTaperedCylinder(Vector3 baseCenter, float rBot, float rTop, float height, int sides = 12)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = baseCenter + new Vector3(Mathf.Cos(a0) * rBot, 0f, Mathf.Sin(a0) * rBot);
                Vector3 b1 = baseCenter + new Vector3(Mathf.Cos(a1) * rBot, 0f, Mathf.Sin(a1) * rBot);
                Vector3 t0 = baseCenter + new Vector3(Mathf.Cos(a0) * rTop, height, Mathf.Sin(a0) * rTop);
                Vector3 t1 = baseCenter + new Vector3(Mathf.Cos(a1) * rTop, height, Mathf.Sin(a1) * rTop);
                Vector3 n = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                if (Vector3.Dot(n, new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f))) < 0f) n = -n;
                AddQuad(b0, t0, t1, b1, n);
                AddTri(baseCenter + Vector3.up * height, t1, t0, Vector3.up);
                AddTri(baseCenter, b0, b1, Vector3.down);
            }
        }

        public void AddRod(Vector3 a, Vector3 b, float radius, int sides = 8, bool capEnds = false)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            Vector3 axis = d / len;
            Vector3 refVec = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 u = Vector3.Cross(axis, refVec).normalized * radius;
            Vector3 v = Vector3.Cross(axis, u).normalized * radius;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 o0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0);
                Vector3 o1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                Vector3 p00 = a + o0, p01 = a + o1;
                Vector3 p10 = b + o0, p11 = b + o1;
                Vector3 n = (o0 + o1).normalized;
                AddQuad(p00, p10, p11, p01, n);
                if (capEnds)
                {
                    AddTri(a, p01, p00, -axis);
                    AddTri(b, p10, p11, axis);
                }
            }
        }

        public void AddStairHandrail(Vector3 bot, Vector3 top, float railH = 0.78f, float railWidth = 0.05f, float postWidth = 0.045f, float endPad = 0.08f, int postDivisions = 3)
        {
            for (int i = 0; i <= postDivisions; i++)
            {
                Vector3 p = Vector3.Lerp(bot, top, i / (float)postDivisions);
                AddBox(p + Vector3.up * (railH * 0.5f), new Vector3(postWidth, railH, postWidth));
            }
            Vector3 a = bot + Vector3.up * railH;
            Vector3 b = top + Vector3.up * railH;
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            AddBox(
                (a + b) * 0.5f,
                new Vector3(railWidth, railWidth, len + endPad),
                yawDeg: Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg,
                tiltDegX: -Mathf.Asin(Mathf.Clamp(d.y / len, -1f, 1f)) * Mathf.Rad2Deg);
        }

        public static void AddBalustradeRun(FuyukiMeshGen wallGen, FuyukiMeshGen copingGen, FuyukiMeshGen ironGen, Vector3 from, Vector3 to, int segs, in BalustradeSpec spec)
        {
            Vector3 delta = to - from;
            float totalLen = delta.magnitude;
            if (totalLen < spec.MinLen) return;
            Vector3 dir = delta / totalLen;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            Vector3 mid = (from + to) * 0.5f;
            wallGen.AddBox(mid + Vector3.up * (spec.PlinthHeight * 0.5f), new Vector3(spec.PlinthWidth, spec.PlinthHeight, totalLen), yaw);
            copingGen.AddBox(mid + Vector3.up * spec.CopingY, new Vector3(spec.CopingWidth, spec.CopingHeight, totalLen), yaw);

            float segLen = totalLen / segs;
            for (int s = 0; s <= segs; s++)
            {
                Vector3 p = from + dir * (s * segLen);
                wallGen.AddBox(p + Vector3.up * (spec.PostHeight * 0.5f), new Vector3(spec.PostWidth, spec.PostHeight, spec.PostWidth), yaw);
                copingGen.AddBox(p + Vector3.up * spec.PostCapY, new Vector3(spec.PostCapWidth, spec.PostCapHeight, spec.PostCapWidth), yaw);
            }

            for (int s = 0; s < segs; s++)
            {
                Vector3 p0 = from + dir * (s * segLen + spec.PostInset);
                Vector3 p1 = from + dir * ((s + 1) * segLen - spec.PostInset);
                float span = Vector3.Distance(p0, p1);
                if (span < 0.16f) continue;
                Vector3 smid = (p0 + p1) * 0.5f;
                ironGen.AddBox(smid + Vector3.up * spec.BotRailY, new Vector3(spec.BotRailWidth, spec.BotRailHeight, span), yaw);
                ironGen.AddBox(smid + Vector3.up * spec.TopRailY, new Vector3(spec.TopRailWidth, spec.TopRailHeight, span), yaw);

                int pickets = Mathf.Max(2, Mathf.FloorToInt(span / spec.PicketSpacing));
                for (int k = 1; k < pickets; k++)
                {
                    Vector3 pk = Vector3.Lerp(p0, p1, k / (float)pickets);
                    ironGen.AddBox(pk + Vector3.up * spec.PicketY, new Vector3(spec.PicketWidth, spec.PicketHeight, spec.PicketWidth), yaw);
                }
            }
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            AddTri(a, b, c, normal);
            AddTri(a, c, d, normal);
        }

        public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(normal); norms.Add(normal); norms.Add(normal);
            uvs.Add(ProjUV(a, normal));
            uvs.Add(ProjUV(b, normal));
            uvs.Add(ProjUV(c, normal));

            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
            {
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            }
            else
            {
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
        }

        public void AddRawTri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 uva, Vector2 uvb, Vector2 uvc)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(na); norms.Add(nb); norms.Add(nc);
            uvs.Add(uva); uvs.Add(uvb); uvs.Add(uvc);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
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
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
