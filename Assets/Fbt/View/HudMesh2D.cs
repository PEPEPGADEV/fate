using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Zero-allocation batched 2D vector mesh builder writing directly to <see cref="MeshGenerationContext.Allocate"/>.
    /// Avoids UI Toolkit's <see cref="Painter2D"/> / <c>LibTess</c> CPU tessellation overhead on hot HUD overlays
    /// (world overlays, bars, cooldown sweeps, reticles, ping beacons, minimap markers and ripples).
    /// </summary>
    internal sealed class HudMeshBuilder
    {
        const int MaxVertices = 65535;
        static readonly Dictionary<int, Vector2[]> UnitCircleCache = new Dictionary<int, Vector2[]>(8);

        /// <summary>
        /// Main-thread shared scratch builder for lightweight per-widget <c>generateVisualContent</c> callbacks
        /// (bars, pips, radial sweeps). Always call <see cref="Clear"/> before emitting and <see cref="Flush"/> before returning.
        /// </summary>
        internal static readonly HudMeshBuilder Scratch = new HudMeshBuilder(1024, 3072);

        Vertex[] verts;
        ushort[] indices;
        int vertCount;
        int indexCount;

        public HudMeshBuilder(int initialVertices = 512, int initialIndices = 1536)
        {
            verts = new Vertex[Mathf.Max(64, initialVertices)];
            indices = new ushort[Mathf.Max(96, initialIndices)];
        }

        public int VertexCount => vertCount;

        public void Clear()
        {
            vertCount = 0;
            indexCount = 0;
        }

        public static Vector2[] GetUnitCircle(int segments)
        {
            segments = Mathf.Max(3, segments);
            if (!UnitCircleCache.TryGetValue(segments, out var pts))
            {
                pts = new Vector2[segments + 1];
                float step = (Mathf.PI * 2f) / segments;
                for (int i = 0; i < segments; i++)
                {
                    float a = i * step;
                    pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                }
                pts[segments] = pts[0];
                UnitCircleCache[segments] = pts;
            }
            return pts;
        }

        public void AddLine(Vector2 a, Vector2 b, float width, Color color)
        {
            if (width <= 0.01f || color.a <= 0.001f) return;
            float dx = b.x - a.x;
            float dy = b.y - a.y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 1e-6f) return;

            if (!Reserve(4, 6)) return;
            float invLen = 1f / Mathf.Sqrt(lenSq);
            float halfW = width * 0.5f;
            float nx = -dy * invLen * halfW;
            float ny = dx * invLen * halfW;

            var c32 = (Color32)color;
            int baseV = vertCount;
            verts[vertCount++] = MakeVertex(a.x + nx, a.y + ny, c32);
            verts[vertCount++] = MakeVertex(b.x + nx, b.y + ny, c32);
            verts[vertCount++] = MakeVertex(b.x - nx, b.y - ny, c32);
            verts[vertCount++] = MakeVertex(a.x - nx, a.y - ny, c32);

            // UI Toolkit Y-down screen space requires CW winding (positive 2D cross product).
            EmitQuadIndices(baseV, baseV + 3, baseV + 2, baseV + 1);
        }

        public void AddPolyline(IReadOnlyList<Vector2> pts, int start, int count, float width, Color color, bool closed = false)
        {
            if (pts == null || count < 2 || width <= 0.01f || color.a <= 0.001f) return;
            int maxAddVerts = count * 2;
            int maxAddIdx = (count - 1) * 6;
            if (!Reserve(maxAddVerts, maxAddIdx)) return;

            float halfW = width * 0.5f;
            var c32 = (Color32)color;

            // Detect implicit closed loop where final point matches start point.
            bool wrapLoop = closed && count >= 3 && (pts[start] - pts[start + count - 1]).sqrMagnitude < 1f;
            int lastSegIdx = count - 1;

            int prevLeft = -1;
            int prevRight = -1;
            Vector2 lastValidNormal = Vector2.up;

            for (int i = 0; i < count; i++)
            {
                var cur = pts[start + i];
                bool hasPrev = i > 0 || wrapLoop;
                bool hasNext = i < lastSegIdx || wrapLoop;

                Vector2 nPrev = default;
                bool okPrev = false;
                if (hasPrev)
                {
                    int pi = i > 0 ? start + i - 1 : start + count - 2;
                    var d = cur - pts[pi];
                    float sq = d.sqrMagnitude;
                    if (sq > 1e-6f)
                    {
                        float inv = 1f / Mathf.Sqrt(sq);
                        nPrev = new Vector2(-d.y * inv, d.x * inv);
                        okPrev = true;
                    }
                }

                Vector2 nNext = default;
                bool okNext = false;
                if (hasNext)
                {
                    int ni = i < lastSegIdx ? start + i + 1 : start + 1;
                    var d = pts[ni] - cur;
                    float sq = d.sqrMagnitude;
                    if (sq > 1e-6f)
                    {
                        float inv = 1f / Mathf.Sqrt(sq);
                        nNext = new Vector2(-d.y * inv, d.x * inv);
                        okNext = true;
                    }
                }

                Vector2 offset;
                if (okPrev && okNext)
                {
                    var miter = nPrev + nNext;
                    float mSq = miter.sqrMagnitude;
                    if (mSq > 1e-5f)
                    {
                        miter /= Mathf.Sqrt(mSq);
                        float denom = Mathf.Max(0.5f, Vector2.Dot(miter, nPrev));
                        offset = miter * (halfW / denom);
                    }
                    else
                    {
                        offset = nPrev * halfW;
                    }
                    lastValidNormal = nNext;
                }
                else if (okPrev)
                {
                    offset = nPrev * halfW;
                    lastValidNormal = nPrev;
                }
                else if (okNext)
                {
                    offset = nNext * halfW;
                    lastValidNormal = nNext;
                }
                else
                {
                    offset = lastValidNormal * halfW;
                }

                int curLeft = vertCount;
                int curRight = vertCount + 1;
                verts[vertCount++] = MakeVertex(cur.x + offset.x, cur.y + offset.y, c32);
                verts[vertCount++] = MakeVertex(cur.x - offset.x, cur.y - offset.y, c32);

                if (prevLeft >= 0)
                    EmitQuadIndices(prevLeft, prevRight, curRight, curLeft);

                prevLeft = curLeft;
                prevRight = curRight;
            }
        }

        public void AddDisc(Vector2 center, float radius, Color color, int segments = 12)
        {
            if (radius <= 0.05f || color.a <= 0.001f) return;
            segments = Mathf.Max(4, segments);
            if (!Reserve(segments + 1, segments * 3)) return;

            var unit = GetUnitCircle(segments);
            var c32 = (Color32)color;
            int centerIdx = vertCount;
            verts[vertCount++] = MakeVertex(center.x, center.y, c32);

            for (int i = 0; i < segments; i++)
                verts[vertCount++] = MakeVertex(center.x + unit[i].x * radius, center.y + unit[i].y * radius, c32);

            ushort cIdx = (ushort)centerIdx;
            for (int i = 0; i < segments; i++)
            {
                indices[indexCount++] = cIdx;
                indices[indexCount++] = (ushort)(centerIdx + 1 + i);
                indices[indexCount++] = (ushort)(centerIdx + 1 + ((i + 1) % segments));
            }
        }

        public void AddRing(Vector2 center, float radius, float width, Color color, int segments = 24)
        {
            if (radius <= 0.05f || width <= 0.01f || color.a <= 0.001f) return;
            segments = Mathf.Max(6, segments);
            if (!Reserve(segments * 2, segments * 6)) return;

            float halfW = width * 0.5f;
            float rIn = Mathf.Max(0f, radius - halfW);
            float rOut = radius + halfW;
            var unit = GetUnitCircle(segments);
            var c32 = (Color32)color;

            int baseV = vertCount;
            for (int i = 0; i < segments; i++)
            {
                float ux = unit[i].x;
                float uy = unit[i].y;
                verts[vertCount++] = MakeVertex(center.x + ux * rIn, center.y + uy * rIn, c32);
                verts[vertCount++] = MakeVertex(center.x + ux * rOut, center.y + uy * rOut, c32);
            }

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int aIn = baseV + i * 2;
                int aOut = aIn + 1;
                int bIn = baseV + next * 2;
                int bOut = bIn + 1;
                EmitQuadIndices(aIn, aOut, bOut, bIn);
            }
        }

        public void AddArc(Vector2 center, float radius, float width, float startDeg, float sweepDeg, Color color, int segments = 0)
        {
            if (radius <= 0.05f || width <= 0.01f || color.a <= 0.001f || Mathf.Abs(sweepDeg) < 0.1f) return;
            if (Mathf.Abs(sweepDeg) >= 359.5f)
            {
                AddRing(center, radius, width, color, segments > 0 ? segments : 40);
                return;
            }
            if (segments <= 0)
                segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(sweepDeg) / 7.5f), 2, 48);
            else
                segments = Mathf.Max(1, segments);
            if (!Reserve((segments + 1) * 2, segments * 6)) return;

            float halfW = width * 0.5f;
            float rIn = Mathf.Max(0f, radius - halfW);
            float rOut = radius + halfW;
            float startRad = startDeg * Mathf.Deg2Rad;
            float stepRad = (sweepDeg * Mathf.Deg2Rad) / segments;
            var c32 = (Color32)color;

            int baseV = vertCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = startRad + i * stepRad;
                float ux = Mathf.Cos(a);
                float uy = Mathf.Sin(a);
                verts[vertCount++] = MakeVertex(center.x + ux * rIn, center.y + uy * rIn, c32);
                verts[vertCount++] = MakeVertex(center.x + ux * rOut, center.y + uy * rOut, c32);
            }

            bool positiveSweep = sweepDeg >= 0f;
            for (int i = 0; i < segments; i++)
            {
                int aIn = baseV + i * 2;
                int aOut = aIn + 1;
                int bIn = aIn + 2;
                int bOut = aIn + 3;
                if (positiveSweep) EmitQuadIndices(aIn, aOut, bOut, bIn);
                else EmitQuadIndices(aIn, bIn, bOut, aOut);
            }
        }

        public void AddRectOutline(Vector2 tl, float w, float h, float width, Color color)
        {
            if (w <= 0.1f || h <= 0.1f || width <= 0.01f || color.a <= 0.001f) return;
            if (!Reserve(8, 24)) return;

            float hw = width * 0.5f;
            float x0 = tl.x, y0 = tl.y, x1 = tl.x + w, y1 = tl.y + h;
            float ix0 = x0 + hw, iy0 = y0 + hw, ix1 = x1 - hw, iy1 = y1 - hw;
            if (ix1 < ix0) { float m = (x0 + x1) * 0.5f; ix0 = ix1 = m; }
            if (iy1 < iy0) { float m = (y0 + y1) * 0.5f; iy0 = iy1 = m; }
            float ox0 = x0 - hw, oy0 = y0 - hw, ox1 = x1 + hw, oy1 = y1 + hw;

            var c32 = (Color32)color;
            int b = vertCount;
            // 0..3 outer TL, TR, BR, BL; 4..7 inner TL, TR, BR, BL
            verts[vertCount++] = MakeVertex(ox0, oy0, c32);
            verts[vertCount++] = MakeVertex(ox1, oy0, c32);
            verts[vertCount++] = MakeVertex(ox1, oy1, c32);
            verts[vertCount++] = MakeVertex(ox0, oy1, c32);
            verts[vertCount++] = MakeVertex(ix0, iy0, c32);
            verts[vertCount++] = MakeVertex(ix1, iy0, c32);
            verts[vertCount++] = MakeVertex(ix1, iy1, c32);
            verts[vertCount++] = MakeVertex(ix0, iy1, c32);

            EmitQuadIndices(b + 0, b + 1, b + 5, b + 4); // Top
            EmitQuadIndices(b + 1, b + 2, b + 6, b + 5); // Right
            EmitQuadIndices(b + 2, b + 3, b + 7, b + 6); // Bottom
            EmitQuadIndices(b + 3, b + 0, b + 4, b + 7); // Left
        }

        public void AddRectFilled(float x0, float y0, float x1, float y1, Color color)
        {
            if (x1 <= x0 || y1 <= y0 || color.a <= 0.001f) return;
            if (!Reserve(4, 6)) return;
            var c32 = (Color32)color;
            int b = vertCount;
            verts[vertCount++] = MakeVertex(x0, y0, c32);
            verts[vertCount++] = MakeVertex(x1, y0, c32);
            verts[vertCount++] = MakeVertex(x1, y1, c32);
            verts[vertCount++] = MakeVertex(x0, y1, c32);
            EmitQuadIndices(b, b + 1, b + 2, b + 3);
        }

        public void AddRectFilled(Rect rect, Color color) =>
            AddRectFilled(rect.xMin, rect.yMin, rect.xMax, rect.yMax, color);

        public void AddDiamond(Vector2 center, float radius, Color color)
        {
            if (radius <= 0.05f || color.a <= 0.001f) return;
            if (!Reserve(4, 6)) return;
            var c32 = (Color32)color;
            int b = vertCount;
            verts[vertCount++] = MakeVertex(center.x, center.y - radius, c32);
            verts[vertCount++] = MakeVertex(center.x + radius, center.y, c32);
            verts[vertCount++] = MakeVertex(center.x, center.y + radius, c32);
            verts[vertCount++] = MakeVertex(center.x - radius, center.y, c32);
            EmitQuadIndices(b, b + 1, b + 2, b + 3);
        }

        /// <summary>
        /// Filled circular sector from <paramref name="startDeg"/> sweeping by <paramref name="sweepDeg"/> degrees
        /// (positive sweep is clockwise in UI Toolkit Y-down screen space, matching <c>Painter2D.Arc</c>).
        /// </summary>
        public void AddSector(Vector2 center, float radius, float startDeg, float sweepDeg, Color color, int segments = 0)
        {
            if (radius <= 0.05f || color.a <= 0.001f || Mathf.Abs(sweepDeg) < 0.25f) return;
            if (Mathf.Abs(sweepDeg) >= 359.5f)
            {
                AddDisc(center, radius, color, segments > 0 ? segments : 48);
                return;
            }

            int minSegs = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(sweepDeg) / 120f));
            if (segments <= 0)
                segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(sweepDeg) / 7.5f), minSegs, 48);
            else
                segments = Mathf.Max(minSegs, segments);

            if (!Reserve(segments + 2, segments * 3)) return;
            var c32 = (Color32)color;
            int centerIdx = vertCount;
            verts[vertCount++] = MakeVertex(center.x, center.y, c32);

            int rimBase = vertCount;
            float startRad = startDeg * Mathf.Deg2Rad;
            float stepRad = (sweepDeg * Mathf.Deg2Rad) / segments;
            for (int i = 0; i <= segments; i++)
            {
                float a = startRad + i * stepRad;
                verts[vertCount++] = MakeVertex(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, c32);
            }

            ushort cIdx = (ushort)centerIdx;
            bool positiveSweep = sweepDeg >= 0f;
            for (int i = 0; i < segments; i++)
            {
                indices[indexCount++] = cIdx;
                if (positiveSweep)
                {
                    indices[indexCount++] = (ushort)(rimBase + i);
                    indices[indexCount++] = (ushort)(rimBase + i + 1);
                }
                else
                {
                    indices[indexCount++] = (ushort)(rimBase + i + 1);
                    indices[indexCount++] = (ushort)(rimBase + i);
                }
            }
        }

        /// <summary>
        /// Miter-joined closed polygon outline for <paramref name="count"/> distinct vertices (no duplicated end vertex).
        /// </summary>
        public void AddClosedPolygonOutline(Vector2[] pts, int count, float width, Color color)
        {
            if (pts == null || count < 3 || width <= 0.01f || color.a <= 0.001f) return;
            if (!Reserve(count * 2, count * 6)) return;

            float halfW = width * 0.5f;
            var c32 = (Color32)color;
            int baseV = vertCount;
            Vector2 lastValidNormal = Vector2.up;

            for (int i = 0; i < count; i++)
            {
                var prev = pts[i > 0 ? i - 1 : count - 1];
                var cur = pts[i];
                var next = pts[i + 1 < count ? i + 1 : 0];

                Vector2 nPrev = default;
                bool okPrev = false;
                var dp = cur - prev;
                float sqP = dp.sqrMagnitude;
                if (sqP > 1e-6f)
                {
                    float inv = 1f / Mathf.Sqrt(sqP);
                    nPrev = new Vector2(-dp.y * inv, dp.x * inv);
                    okPrev = true;
                }

                Vector2 nNext = default;
                bool okNext = false;
                var dn = next - cur;
                float sqN = dn.sqrMagnitude;
                if (sqN > 1e-6f)
                {
                    float inv = 1f / Mathf.Sqrt(sqN);
                    nNext = new Vector2(-dn.y * inv, dn.x * inv);
                    okNext = true;
                }

                Vector2 offset;
                if (okPrev && okNext)
                {
                    var miter = nPrev + nNext;
                    float mSq = miter.sqrMagnitude;
                    if (mSq > 1e-5f)
                    {
                        miter /= Mathf.Sqrt(mSq);
                        float denom = Mathf.Max(0.4f, Vector2.Dot(miter, nPrev));
                        offset = miter * (halfW / denom);
                    }
                    else
                    {
                        offset = nPrev * halfW;
                    }
                    lastValidNormal = nNext;
                }
                else if (okPrev)
                {
                    offset = nPrev * halfW;
                    lastValidNormal = nPrev;
                }
                else if (okNext)
                {
                    offset = nNext * halfW;
                    lastValidNormal = nNext;
                }
                else
                {
                    offset = lastValidNormal * halfW;
                }

                verts[vertCount++] = MakeVertex(cur.x + offset.x, cur.y + offset.y, c32);
                verts[vertCount++] = MakeVertex(cur.x - offset.x, cur.y - offset.y, c32);
            }

            for (int i = 0; i < count; i++)
            {
                int next = i + 1 < count ? i + 1 : 0;
                int curL = baseV + i * 2;
                int curR = curL + 1;
                int nextL = baseV + next * 2;
                int nextR = nextL + 1;
                EmitQuadIndices(curL, curR, nextR, nextL);
            }
        }

        /// <summary>
        /// 3-point chevron or corner bracket <paramref name="a"/> → <paramref name="b"/> → <paramref name="c"/>
        /// with a clean miter join (or round-capped join on sharp acute angles).
        /// </summary>
        public void AddChevron(Vector2 a, Vector2 b, Vector2 c, float width, Color color)
        {
            if (width <= 0.01f || color.a <= 0.001f) return;
            var d1 = b - a;
            var d2 = c - b;
            float sq1 = d1.sqrMagnitude;
            float sq2 = d2.sqrMagnitude;
            if (sq1 < 1e-6f)
            {
                if (sq2 >= 1e-6f) AddLine(b, c, width, color);
                return;
            }
            if (sq2 < 1e-6f)
            {
                AddLine(a, b, width, color);
                return;
            }

            float len1 = Mathf.Sqrt(sq1);
            float len2 = Mathf.Sqrt(sq2);
            float halfW = width * 0.5f;
            var n1 = new Vector2(-d1.y / len1, d1.x / len1);
            var n2 = new Vector2(-d2.y / len2, d2.x / len2);

            float dotN = Vector2.Dot(n1, n2);
            if (dotN < -0.25f || len1 <= width || len2 <= width)
            {
                AddLine(a, b, width, color);
                AddLine(b, c, width, color);
                AddDisc(b, halfW, color, segments: 8);
                return;
            }

            if (!Reserve(6, 12)) return;
            var miter = n1 + n2;
            float mSq = miter.sqrMagnitude;
            Vector2 offB;
            if (mSq > 1e-5f)
            {
                miter /= Mathf.Sqrt(mSq);
                float denom = Mathf.Max(0.45f, Vector2.Dot(miter, n1));
                offB = miter * (halfW / denom);
            }
            else
            {
                offB = n1 * halfW;
            }

            var offA = n1 * halfW;
            var offC = n2 * halfW;
            var c32 = (Color32)color;
            int baseV = vertCount;
            verts[vertCount++] = MakeVertex(a.x + offA.x, a.y + offA.y, c32);
            verts[vertCount++] = MakeVertex(a.x - offA.x, a.y - offA.y, c32);
            verts[vertCount++] = MakeVertex(b.x + offB.x, b.y + offB.y, c32);
            verts[vertCount++] = MakeVertex(b.x - offB.x, b.y - offB.y, c32);
            verts[vertCount++] = MakeVertex(c.x + offC.x, c.y + offC.y, c32);
            verts[vertCount++] = MakeVertex(c.x - offC.x, c.y - offC.y, c32);

            EmitQuadIndices(baseV + 0, baseV + 1, baseV + 3, baseV + 2);
            EmitQuadIndices(baseV + 2, baseV + 3, baseV + 5, baseV + 4);
        }

        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            if (ca.a <= 0.001f && cb.a <= 0.001f && cc.a <= 0.001f) return;
            if (!Reserve(3, 3)) return;
            int baseV = vertCount;
            verts[vertCount++] = MakeVertex(a.x, a.y, (Color32)ca);
            verts[vertCount++] = MakeVertex(b.x, b.y, (Color32)cb);
            verts[vertCount++] = MakeVertex(c.x, c.y, (Color32)cc);
            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            indices[indexCount++] = (ushort)baseV;
            if (cross >= 0f)
            {
                indices[indexCount++] = (ushort)(baseV + 1);
                indices[indexCount++] = (ushort)(baseV + 2);
            }
            else
            {
                indices[indexCount++] = (ushort)(baseV + 2);
                indices[indexCount++] = (ushort)(baseV + 1);
            }
        }

        public void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            if (ca.a <= 0.001f && cb.a <= 0.001f && cc.a <= 0.001f && cd.a <= 0.001f) return;
            if (!Reserve(4, 6)) return;
            int baseV = vertCount;
            verts[vertCount++] = MakeVertex(a.x, a.y, (Color32)ca);
            verts[vertCount++] = MakeVertex(b.x, b.y, (Color32)cb);
            verts[vertCount++] = MakeVertex(c.x, c.y, (Color32)cc);
            verts[vertCount++] = MakeVertex(d.x, d.y, (Color32)cd);
            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (cross >= 0f) EmitQuadIndices(baseV, baseV + 1, baseV + 2, baseV + 3);
            else EmitQuadIndices(baseV, baseV + 3, baseV + 2, baseV + 1);
        }

        public void Flush(MeshGenerationContext ctx)
        {
            if (vertCount == 0 || indexCount == 0) return;
            var mesh = ctx.Allocate(vertCount, indexCount);
            for (int i = 0; i < vertCount; i++)
                mesh.SetNextVertex(verts[i]);
            for (int i = 0; i < indexCount; i++)
                mesh.SetNextIndex(indices[i]);
        }

        bool Reserve(int addVerts, int addIndices)
        {
            if (vertCount + addVerts > MaxVertices) return false;
            if (vertCount + addVerts > verts.Length)
            {
                int next = verts.Length;
                while (next < vertCount + addVerts) next = Math.Min(MaxVertices, next * 2);
                Array.Resize(ref verts, next);
            }
            if (indexCount + addIndices > indices.Length)
            {
                int next = indices.Length;
                while (next < indexCount + addIndices) next *= 2;
                Array.Resize(ref indices, next);
            }
            return true;
        }

        void EmitQuadIndices(int a, int b, int c, int d)
        {
            indices[indexCount++] = (ushort)a;
            indices[indexCount++] = (ushort)b;
            indices[indexCount++] = (ushort)c;
            indices[indexCount++] = (ushort)a;
            indices[indexCount++] = (ushort)c;
            indices[indexCount++] = (ushort)d;
        }

        static Vertex MakeVertex(float x, float y, Color32 tint) =>
            new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = tint };
    }
}
