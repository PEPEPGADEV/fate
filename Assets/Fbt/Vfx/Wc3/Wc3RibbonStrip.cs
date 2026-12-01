using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// Shared Warcraft 3 ribbon strip simulation and mesh emitter used by both <see cref="Wc3RibbonTrail"/>
    /// (weapon blade trails) and <see cref="MdxInstance"/> RIBB emitters. Simulates in Source/WC3 units (Z up).
    /// </summary>
    internal sealed class Wc3RibbonStrip
    {
        struct Segment
        {
            public Vector3 Top;
            public Vector3 Bottom;
            public float VerticalVelocity;
            public float Age;
            public float SpawnScale;
            public int StripId;
        }

        readonly List<Segment> segments = new List<Segment>(32);
        Vector3 prevTop, prevBottom, liveTop, liveBottom;
        float emissionAccum;
        int stripId;
        bool hasPrevEdge, hasLiveHead;

        public int LiveSegmentCount => segments.Count;
        public bool HasLiveHead => hasLiveHead;

        public void Reset()
        {
            segments.Clear();
            emissionAccum = 0f;
            hasPrevEdge = hasLiveHead = false;
            stripId = 0;
        }

        public void Clear()
        {
            segments.Clear();
            emissionAccum = 0f;
            hasPrevEdge = hasLiveHead = false;
            stripId++;
        }

        public void RefreshLiveHead(Vector3 bottom, Vector3 top)
        {
            if (!hasLiveHead) return;
            liveBottom = bottom;
            liveTop = top;
        }

        public void BreakStrip(float liveAge, float lifeSpan, bool commitLiveHead = true)
        {
            if (commitLiveHead && hasLiveHead && segments.Count > 0 && liveAge < lifeSpan)
            {
                var last = segments[segments.Count - 1];
                if (last.StripId == stripId
                    && (Vector3.DistanceSquared(last.Top, liveTop) > 1e-4f || Vector3.DistanceSquared(last.Bottom, liveBottom) > 1e-4f))
                {
                    segments.Add(new Segment
                    {
                        Top = liveTop, Bottom = liveBottom, Age = liveAge,
                        SpawnScale = last.SpawnScale, StripId = stripId,
                    });
                }
            }
            if (hasPrevEdge || hasLiveHead)
            {
                int closedStrip = stripId;
                int lastIdx = segments.Count - 1;
                if (lastIdx >= 0 && segments[lastIdx].StripId == closedStrip
                    && (lastIdx == 0 || segments[lastIdx - 1].StripId != closedStrip))
                {
                    segments.RemoveAt(lastIdx);
                }
                stripId++;
            }
            hasPrevEdge = hasLiveHead = false;
            emissionAccum = 0f;
        }

        public void AgeSegments(float dt, float lifeSpan, float gravity)
        {
            int count = segments.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                var s = segments[i];
                s.Age += dt;
                if (gravity != 0f)
                {
                    s.VerticalVelocity -= gravity * s.SpawnScale * dt;
                    float dz = s.VerticalVelocity * dt;
                    s.Top.Z += dz;
                    s.Bottom.Z += dz;
                }
                segments[i] = s;
            }

            if (lifeSpan <= 1e-6f) { segments.Clear(); return; }

            int write = 0;
            for (int i = 0; i < count; i++)
            {
                var seg = segments[i];
                if (seg.Age < lifeSpan)
                {
                    segments[write++] = seg;
                    continue;
                }
                if (i + 1 < count && segments[i + 1].StripId == seg.StripId && segments[i + 1].Age < lifeSpan)
                {
                    var next = segments[i + 1];
                    float span = seg.Age - next.Age;
                    float frac = span > 1e-6f ? Math.Clamp((seg.Age - lifeSpan) / span, 0f, 1f) : 1f;
                    seg.Top = Vector3.Lerp(seg.Top, next.Top, frac);
                    seg.Bottom = Vector3.Lerp(seg.Bottom, next.Bottom, frac);
                    seg.Age = lifeSpan;
                    segments[write++] = seg;
                }
                else if (i == count - 1 && hasLiveHead && seg.StripId == stripId && dt < lifeSpan
                    && (Vector3.DistanceSquared(seg.Top, liveTop) > 1e-4f || Vector3.DistanceSquared(seg.Bottom, liveBottom) > 1e-4f))
                {
                    // Sole segment in active strip with a live leading edge: slide toward liveHead instead of popping.
                    float span = seg.Age - dt;
                    float frac = span > 1e-6f ? Math.Clamp((seg.Age - lifeSpan) / span, 0f, 1f) : 1f;
                    seg.Top = Vector3.Lerp(seg.Top, liveTop, frac);
                    seg.Bottom = Vector3.Lerp(seg.Bottom, liveBottom, frac);
                    seg.Age = lifeSpan;
                    segments[write++] = seg;
                }
            }
            if (write < count) segments.RemoveRange(write, count - write);
        }

        public void Emit(
            float dt, Vector3 bottom, Vector3 top, bool emitting, float lifeSpan, float emissionRate,
            float gravity, float spawnScale, float maxJumpDistance, bool captureFastSwing)
        {
            if (!emitting || lifeSpan <= 1e-6f || emissionRate <= 0f)
            {
                if (hasPrevEdge || hasLiveHead) BreakStrip(dt, lifeSpan, commitLiveHead: true);
                PruneOrphanSingles();
                return;
            }

            if (hasPrevEdge && maxJumpDistance > 0f)
            {
                Vector3 prevMid = (prevTop + prevBottom) * 0.5f;
                Vector3 currMid = (top + bottom) * 0.5f;
                if (Vector3.DistanceSquared(prevMid, currMid) > maxJumpDistance * maxJumpDistance)
                    BreakStrip(0f, lifeSpan, commitLiveHead: false);
            }

            liveTop = top;
            liveBottom = bottom;
            hasLiveHead = true;

            int segCount = segments.Count;
            if (!hasPrevEdge || segCount == 0 || segments[segCount - 1].StripId != stripId)
            {
                segments.Add(new Segment { Top = top, Bottom = bottom, Age = 0f, SpawnScale = spawnScale, StripId = stripId });
                prevTop = top;
                prevBottom = bottom;
                hasPrevEdge = true;
                emissionAccum = (emissionAccum + emissionRate * dt) % 1f;
                PruneOrphanSingles();
                return;
            }

            float topMoveSq = Vector3.DistanceSquared(prevTop, top);
            float botMoveSq = Vector3.DistanceSquared(prevBottom, bottom);
            bool moved = topMoveSq > 1e-4f || botMoveSq > 1e-4f;
            bool fastSwing = captureFastSwing && (topMoveSq > 16f || botMoveSq > 16f);

            emissionAccum += emissionRate * dt;
            int emitCount = (int)emissionAccum;
            if (emitCount > 0 || fastSwing)
            {
                if (captureFastSwing)
                {
                    emissionAccum = emitCount > 0 ? emissionAccum - emitCount : 0f;
                    if (moved || gravity != 0f)
                    {
                        segments.Add(new Segment { Top = top, Bottom = bottom, Age = 0f, SpawnScale = spawnScale, StripId = stripId });
                        prevTop = top;
                        prevBottom = bottom;
                    }
                    else
                    {
                        RefreshStationaryAnchor(bottom, top, spawnScale);
                    }
                }
                else
                {
                    emissionAccum -= emitCount;
                    if (!moved && gravity == 0f)
                    {
                        RefreshStationaryAnchor(bottom, top, spawnScale);
                    }
                    else
                    {
                        int actualCount = Math.Min(emitCount, 64);
                        for (int k = 0; k < actualCount; k++)
                        {
                            float frac = (k + 1f) / actualCount;
                            float age = (1f - frac) * dt;
                            if (age >= lifeSpan) continue;
                            Vector3 segTop = k == actualCount - 1 ? top : Vector3.Lerp(prevTop, top, frac);
                            Vector3 segBot = k == actualCount - 1 ? bottom : Vector3.Lerp(prevBottom, bottom, frac);
                            float vVel = 0f;
                            if (gravity != 0f && age > 0f)
                            {
                                float g = gravity * spawnScale;
                                vVel = -g * age;
                                float dz = -0.5f * g * age * age;
                                segTop.Z += dz;
                                segBot.Z += dz;
                            }
                            segments.Add(new Segment
                            {
                                Top = segTop, Bottom = segBot, VerticalVelocity = vVel,
                                Age = age, SpawnScale = spawnScale, StripId = stripId,
                            });
                        }
                        prevTop = top;
                        prevBottom = bottom;
                    }
                }
            }

            PruneOrphanSingles();
        }

        void RefreshStationaryAnchor(Vector3 bottom, Vector3 top, float spawnScale)
        {
            int count = segments.Count;
            if (count == 0 || segments[count - 1].StripId != stripId) return;
            var fresh = new Segment { Top = top, Bottom = bottom, Age = 0f, SpawnScale = spawnScale, StripId = stripId };
            if (count == 1 || segments[count - 2].StripId != stripId)
            {
                segments[count - 1] = fresh;
                return;
            }
            // Keep one fresh Age=0 anchor coincident with the paused edge so resuming motion never compresses UV.
            var last = segments[count - 1];
            var before = segments[count - 2];
            if (Vector3.DistanceSquared(last.Top, before.Top) <= 1e-4f && Vector3.DistanceSquared(last.Bottom, before.Bottom) <= 1e-4f)
                segments[count - 1] = fresh;
            else
                segments.Add(fresh);
        }

        void PruneOrphanSingles()
        {
            int count = segments.Count;
            if (count == 0) return;
            int write = 0;
            for (int i = 0; i < count; i++)
            {
                int id = segments[i].StripId;
                bool keep = (i > 0 && segments[i - 1].StripId == id)
                    || (i + 1 < count && segments[i + 1].StripId == id)
                    || (hasLiveHead && id == stripId);
                if (keep) segments[write++] = segments[i];
            }
            if (write < count) segments.RemoveRange(write, count - write);
        }

        public int CountLiveQuads()
        {
            int segCount = segments.Count;
            int stripQuads = 0;
            for (int i = 0; i + 1 < segCount; i++)
            {
                if (segments[i].StripId == segments[i + 1].StripId) stripQuads++;
            }
            if (stripQuads > 0) return stripQuads;
            return hasLiveHead && segCount > 0 && segments[segCount - 1].StripId == stripId ? 1 : 0;
        }

        public bool ExpandBounds(ref Vector3 min, ref Vector3 max, ref bool any, float pad = 0f)
        {
            int segCount = segments.Count;
            if (segCount == 0) return false;
            bool expanded = false;
            Vector3 localMin = new Vector3(float.MaxValue), localMax = new Vector3(float.MinValue);

            for (int i = 0; i + 1 < segCount; i++)
            {
                if (segments[i].StripId != segments[i + 1].StripId) continue;
                IncludeEdge(segments[i].Top, segments[i].Bottom, ref localMin, ref localMax, ref expanded);
                IncludeEdge(segments[i + 1].Top, segments[i + 1].Bottom, ref localMin, ref localMax, ref expanded);
            }
            if (hasLiveHead && segments[segCount - 1].StripId == stripId)
            {
                IncludeEdge(segments[segCount - 1].Top, segments[segCount - 1].Bottom, ref localMin, ref localMax, ref expanded);
                IncludeEdge(liveTop, liveBottom, ref localMin, ref localMax, ref expanded);
            }
            if (!expanded) return false;
            if (pad > 0f)
            {
                var p = new Vector3(pad);
                localMin -= p;
                localMax += p;
            }
            min = Vector3.Min(min, localMin);
            max = Vector3.Max(max, localMax);
            any = true;
            return true;
        }

        static void IncludeEdge(Vector3 top, Vector3 bottom, ref Vector3 min, ref Vector3 max, ref bool any)
        {
            min = Vector3.Min(min, Vector3.Min(top, bottom));
            max = Vector3.Max(max, Vector3.Max(top, bottom));
            any = true;
        }

        public bool HasRenderableQuads(float lifeSpan)
        {
            int segCount = segments.Count;
            if (segCount == 0 || lifeSpan <= 1e-6f) return false;
            for (int i = 0; i + 1 < segCount; i++)
            {
                if (segments[i].StripId != segments[i + 1].StripId) continue;
                if (Vector3.DistanceSquared(segments[i].Top, segments[i + 1].Top) > 1e-8f
                    || Vector3.DistanceSquared(segments[i].Bottom, segments[i + 1].Bottom) > 1e-8f)
                    return true;
            }
            return hasLiveHead && segments[segCount - 1].StripId == stripId
                && (Vector3.DistanceSquared(liveTop, segments[segCount - 1].Top) > 1e-8f
                    || Vector3.DistanceSquared(liveBottom, segments[segCount - 1].Bottom) > 1e-8f);
        }

        public int FillGeometry(
            float lifeSpan, float uBase, float cellW, float v0, float v1,
            Vector3 rgb, float baseAlpha, bool useTailEdgeFade, bool useCurvedArcs,
            bool hasUvAnim, in Matrix4x4 uvMat,
            ref Wc3Vertex[] vertices, ref int vertexCount)
        {
            int segCount = segments.Count;
            if (segCount == 0 || lifeSpan <= 1e-6f) return 0;

            bool hasTransientHead = hasLiveHead && segments[segCount - 1].StripId == stripId
                && (Vector3.DistanceSquared(liveTop, segments[segCount - 1].Top) > 1e-8f
                    || Vector3.DistanceSquared(liveBottom, segments[segCount - 1].Bottom) > 1e-8f);

            int maxQuads = hasTransientHead ? (useCurvedArcs ? SubdivisionsFor(segments[segCount - 1].Top, segments[segCount - 1].Bottom, liveTop, liveBottom) : 1) : 0;
            for (int i = 0; i + 1 < segCount; i++)
            {
                if (segments[i].StripId != segments[i + 1].StripId) continue;
                if (Vector3.DistanceSquared(segments[i].Top, segments[i + 1].Top) <= 1e-8f
                    && Vector3.DistanceSquared(segments[i].Bottom, segments[i + 1].Bottom) <= 1e-8f) continue;
                maxQuads += useCurvedArcs ? SubdivisionsFor(segments[i].Top, segments[i].Bottom, segments[i + 1].Top, segments[i + 1].Bottom) : 1;
            }
            if (maxQuads == 0) return 0;

            int needed = vertexCount + maxQuads * 6;
            if (vertices == null || vertices.Length < needed)
            {
                int cap = vertices == null || vertices.Length == 0 ? 256 : vertices.Length * 2;
                while (cap < needed) cap *= 2;
                Array.Resize(ref vertices, cap);
            }

            float invLife = 1f / lifeSpan;
            int startVert = vertexCount, dst = startVert;

            for (int i = 0; i + 1 < segCount; i++)
            {
                var a = segments[i];
                var b = segments[i + 1];
                if (a.StripId != b.StripId) continue;
                if (Vector3.DistanceSquared(a.Top, b.Top) <= 1e-8f && Vector3.DistanceSquared(a.Bottom, b.Bottom) <= 1e-8f) continue;

                float uA = Math.Clamp(a.Age * invLife, 0f, 1f);
                float uB = Math.Clamp(b.Age * invLife, 0f, 1f);
                int steps = useCurvedArcs ? SubdivisionsFor(a.Top, a.Bottom, b.Top, b.Bottom) : 1;
                if (steps == 1)
                {
                    EmitQuad(ref vertices, ref dst, a.Top, a.Bottom, b.Top, b.Bottom,
                        uA, uB, uBase, cellW, v0, v1, rgb, baseAlpha, useTailEdgeFade, hasUvAnim, in uvMat);
                    continue;
                }

                bool hasPrev = i > 0 && segments[i - 1].StripId == a.StripId;
                bool hasNext = i + 2 < segCount && segments[i + 2].StripId == a.StripId;
                // Only use transient live head as Catmull-Rom next neighbor once it moves > 4u, avoiding curve pinching behind the blade.
                bool useLiveNext = !hasNext && hasTransientHead && i + 1 == segCount - 1
                    && (Vector3.DistanceSquared(b.Top, liveTop) > 16f || Vector3.DistanceSquared(b.Bottom, liveBottom) > 16f);
                Vector3 prevT = hasPrev ? segments[i - 1].Top : a.Top;
                Vector3 prevB = hasPrev ? segments[i - 1].Bottom : a.Bottom;
                Vector3 nextT = hasNext ? segments[i + 2].Top : (useLiveNext ? liveTop : b.Top);
                Vector3 nextB = hasNext ? segments[i + 2].Bottom : (useLiveNext ? liveBottom : b.Bottom);
                EmitCurvedSpan(ref vertices, ref dst, prevT, a.Top, b.Top, nextT, prevB, a.Bottom, b.Bottom, nextB,
                    uA, uB, steps, uBase, cellW, v0, v1, rgb, baseAlpha, useTailEdgeFade, hasUvAnim, in uvMat);
            }

            if (hasTransientHead)
            {
                var a = segments[segCount - 1];
                float uA = Math.Clamp(a.Age * invLife, 0f, 1f);
                int steps = useCurvedArcs ? SubdivisionsFor(a.Top, a.Bottom, liveTop, liveBottom) : 1;
                if (steps == 1)
                {
                    EmitQuad(ref vertices, ref dst, a.Top, a.Bottom, liveTop, liveBottom,
                        uA, 0f, uBase, cellW, v0, v1, rgb, baseAlpha, useTailEdgeFade, hasUvAnim, in uvMat);
                }
                else
                {
                    bool hasPrev = segCount >= 2 && segments[segCount - 2].StripId == a.StripId;
                    Vector3 prevT = hasPrev ? segments[segCount - 2].Top : a.Top;
                    Vector3 prevB = hasPrev ? segments[segCount - 2].Bottom : a.Bottom;
                    EmitCurvedSpan(ref vertices, ref dst, prevT, a.Top, liveTop, liveTop, prevB, a.Bottom, liveBottom, liveBottom,
                        uA, 0f, steps, uBase, cellW, v0, v1, rgb, baseAlpha, useTailEdgeFade, hasUvAnim, in uvMat);
                }
            }

            vertexCount = dst;
            return dst - startVert;
        }

        static int SubdivisionsFor(Vector3 topA, Vector3 botA, Vector3 topB, Vector3 botB)
        {
            float distSq = MathF.Max(Vector3.DistanceSquared(topA, topB), Vector3.DistanceSquared(botA, botB));
            if (distSq <= 144f) return 1;
            if (distSq <= 900f) return 2;
            if (distSq <= 2500f) return 3;
            return 4;
        }

        static void EmitCurvedSpan(
            ref Wc3Vertex[] vertices, ref int dst,
            Vector3 p0T, Vector3 p1T, Vector3 p2T, Vector3 p3T,
            Vector3 p0B, Vector3 p1B, Vector3 p2B, Vector3 p3B,
            float uA, float uB, int steps, float uBase, float cellW, float v0, float v1,
            Vector3 rgb, float baseAlpha, bool useTailEdgeFade, bool hasUvAnim, in Matrix4x4 uvMat)
        {
            Vector3 m1T = ClampedTangent(p0T, p1T, p2T);
            Vector3 m2T = ClampedTangent(p1T, p2T, p3T);
            Vector3 m1B = ClampedTangent(p0B, p1B, p2B);
            Vector3 m2B = ClampedTangent(p1B, p2B, p3B);

            Vector3 prevT = p1T, prevB = p1B;
            float prevU = uA, invSteps = 1f / steps;
            for (int s = 1; s <= steps; s++)
            {
                float t = s * invSteps;
                Vector3 curT = s == steps ? p2T : PMath.Hermite(p1T, m1T, m2T, p2T, t);
                Vector3 curB = s == steps ? p2B : PMath.Hermite(p1B, m1B, m2B, p2B, t);
                float curU = uA + (uB - uA) * t;
                EmitQuad(ref vertices, ref dst, prevT, prevB, curT, curB,
                    prevU, curU, uBase, cellW, v0, v1, rgb, baseAlpha, useTailEdgeFade, hasUvAnim, in uvMat);
                prevT = curT; prevB = curB; prevU = curU;
            }
        }

        static Vector3 ClampedTangent(Vector3 prev, Vector3 curr, Vector3 next)
        {
            float dPrev = Vector3.DistanceSquared(prev, curr);
            float dNext = Vector3.DistanceSquared(curr, next);
            if (dPrev <= 1e-6f && dNext <= 1e-6f) return Vector3.Zero;
            Vector3 tan = dPrev <= 1e-6f ? (next - curr) * 0.5f
                : dNext <= 1e-6f ? (curr - prev) * 0.5f
                : (next - prev) * 0.5f;
            float minChordSq = dPrev <= 1e-6f ? dNext : dNext <= 1e-6f ? dPrev : MathF.Min(dPrev, dNext);
            float tanLenSq = tan.LengthSquared();
            if (tanLenSq > minChordSq && tanLenSq > 1e-12f)
                tan *= MathF.Sqrt(minChordSq / tanLenSq);
            return tan;
        }

        static void EmitQuad(
            ref Wc3Vertex[] vertices, ref int dst,
            Vector3 s0Top, Vector3 s0Bot, Vector3 s1Top, Vector3 s1Bot,
            float normUOld, float normUNew, float uBase, float cellW, float v0, float v1,
            Vector3 rgb, float baseAlpha, bool useTailEdgeFade, bool hasUvAnim, in Matrix4x4 uvMat)
        {
            Vector3 nrm = PMath.SafeNormalize(Vector3.Cross(s1Top - s0Top, s0Top - s0Bot), Vector3.UnitZ);
            float aOld = useTailEdgeFade ? baseAlpha * TailEdgeFade(normUOld) : baseAlpha;
            float aNew = useTailEdgeFade ? baseAlpha * TailEdgeFade(normUNew) : baseAlpha;
            var cOld = new Vector4(rgb, aOld);
            var cNew = new Vector4(rgb, aNew);

            float uLeft = uBase + normUOld * cellW;
            float uRight = uBase + normUNew * cellW;
            var uvTL = new Vector2(uLeft, v0);
            var uvBL = new Vector2(uLeft, v1);
            var uvTR = new Vector2(uRight, v0);
            var uvBR = new Vector2(uRight, v1);
            if (hasUvAnim)
            {
                uvTL = TransformUv(uvTL, in uvMat);
                uvBL = TransformUv(uvBL, in uvMat);
                uvTR = TransformUv(uvTR, in uvMat);
                uvBR = TransformUv(uvBR, in uvMat);
            }

            var vTL = new Wc3Vertex { Position = s0Top, Normal = nrm, Uv = uvTL, Color = cOld };
            var vBL = new Wc3Vertex { Position = s0Bot, Normal = nrm, Uv = uvBL, Color = cOld };
            var vTR = new Wc3Vertex { Position = s1Top, Normal = nrm, Uv = uvTR, Color = cNew };
            var vBR = new Wc3Vertex { Position = s1Bot, Normal = nrm, Uv = uvBR, Color = cNew };
            // Reversed winding (0, 2, 1) and (2, 3, 1) for Unity reflection (x, z, y).
            vertices[dst++] = vTL; vertices[dst++] = vTR; vertices[dst++] = vBL;
            vertices[dst++] = vTR; vertices[dst++] = vBR; vertices[dst++] = vBL;
        }

        static Vector2 TransformUv(Vector2 uv, in Matrix4x4 uvMat) =>
            new Vector2(uvMat.M11 * uv.X + uvMat.M21 * uv.Y + uvMat.M41, uvMat.M12 * uv.X + uvMat.M22 * uv.Y + uvMat.M42);

        // Keep WC3's constant ribbon alpha across the body; taper only the last 15% so additive sqrt() never lifts 1/255 tail-edge noise.
        internal static float TailEdgeFade(float u)
        {
            const float start = 0.85f;
            if (u <= start) return 1f;
            return Math.Clamp((1f - u) * (1f / (1f - start)), 0f, 1f);
        }
    }
}
