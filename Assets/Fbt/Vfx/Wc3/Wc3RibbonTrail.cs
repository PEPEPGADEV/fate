using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// Pure C# Warcraft 3 ribbon trail driven directly by animated weapon endpoints (e.g. htyh2222.mdx's
    /// bone_weapon RIBB using Textures\RibbonBlur1.blp). Simulates in Source/WC3 units (Z up) and emits
    /// Wc3Vertex / Wc3DrawCommand records compatible with Fbt/Wc3Mdx.
    /// </summary>
    public sealed class Wc3RibbonTrail
    {
        struct Segment
        {
            public Vector3 Top;
            public Vector3 Bottom;
            public float Age;
            public int StripId;
        }

        readonly List<Segment> segments = new List<Segment>(32);
        Vector3 prevTop, prevBottom, liveTop, liveBottom;
        float emissionAccum;
        int stripId;
        bool hasPrevEdge, hasLiveHead;

        public string TexturePath;
        public MdxTextureFlags TextureFlags;
        public MdxFilterMode FilterMode;
        public MdxShadingFlags Shading;
        public Vector4 Color;
        public float LifeSpan;
        public float EmissionRate;
        public float MaxJumpDistance;
        public int PriorityPlane;

        public bool HasBounds { get; private set; }
        public Vector3 BoundsMin { get; private set; }
        public Vector3 BoundsMax { get; private set; }
        public int LiveSegmentCount => segments.Count;

        public Wc3RibbonTrail(
            string texturePath = "textures/ribbonblur1",
            float lifeSpan = 0.25f,
            float emissionRate = 50f,
            float alpha = 0.6f)
        {
            TexturePath = MdxPath.StripExtension(texturePath);
            TextureFlags = MdxTextureFlags.None;
            FilterMode = MdxFilterMode.Additive;
            Shading = MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthSet;
            Color = new Vector4(1f, 1f, 1f, alpha);
            LifeSpan = lifeSpan;
            EmissionRate = emissionRate;
            MaxJumpDistance = 320f;
        }

        public void Clear()
        {
            segments.Clear();
            emissionAccum = 0f;
            hasPrevEdge = hasLiveHead = false;
            HasBounds = false;
            stripId++;
        }

        public void BreakStrip() => BreakStripInternal(0f);

        void BreakStripInternal(float liveAge)
        {
            if (hasLiveHead && segments.Count > 0 && liveAge < LifeSpan)
            {
                var last = segments[segments.Count - 1];
                if (last.StripId == stripId && (Vector3.DistanceSquared(last.Top, liveTop) > 1e-4f || Vector3.DistanceSquared(last.Bottom, liveBottom) > 1e-4f))
                    segments.Add(new Segment { Top = liveTop, Bottom = liveBottom, Age = liveAge, StripId = stripId });
            }
            hasPrevEdge = hasLiveHead = false;
            emissionAccum = 0f;
            stripId++;
        }

        public void Step(float dt, Vector3 basePos, Vector3 tipPos, bool emitting)
        {
            if (dt <= 0f)
            {
                UpdateBounds();
                return;
            }

            // 1. Age segments and smoothly slide any expiring tail edge toward its younger same-strip neighbor so large age gaps never pop.
            if (segments.Count > 0)
            {
                for (int i = 0; i < segments.Count; i++)
                {
                    var s = segments[i];
                    s.Age += dt;
                    segments[i] = s;
                }

                int write = 0;
                for (int i = 0; i < segments.Count; i++)
                {
                    var seg = segments[i];
                    if (seg.Age < LifeSpan)
                    {
                        segments[write++] = seg;
                        continue;
                    }
                    if (i + 1 < segments.Count && segments[i + 1].StripId == seg.StripId && segments[i + 1].Age < LifeSpan)
                    {
                        var next = segments[i + 1];
                        float span = seg.Age - next.Age;
                        float frac = span > 1e-6f ? Math.Clamp((seg.Age - LifeSpan) / span, 0f, 1f) : 1f;
                        seg.Top = Vector3.Lerp(seg.Top, next.Top, frac);
                        seg.Bottom = Vector3.Lerp(seg.Bottom, next.Bottom, frac);
                        seg.Age = LifeSpan;
                        segments[write++] = seg;
                    }
                }
                if (write < segments.Count) segments.RemoveRange(write, segments.Count - write);
            }

            // 2. Emit along current blade edge when active.
            if (!emitting || LifeSpan <= 1e-6f || EmissionRate <= 0f)
            {
                if (hasPrevEdge || hasLiveHead) BreakStripInternal(dt);
                PruneOrphanSingles();
                UpdateBounds();
                return;
            }

            if (hasPrevEdge && MaxJumpDistance > 0f)
            {
                Vector3 prevMid = (prevTop + prevBottom) * 0.5f;
                Vector3 currMid = (tipPos + basePos) * 0.5f;
                if (Vector3.DistanceSquared(prevMid, currMid) > MaxJumpDistance * MaxJumpDistance)
                {
                    // Drop transient live head on teleport without committing a stretched edge.
                    hasPrevEdge = hasLiveHead = false;
                    emissionAccum = 0f;
                    stripId++;
                }
            }

            liveTop = tipPos;
            liveBottom = basePos;
            hasLiveHead = true;

            if (!hasPrevEdge || segments.Count == 0 || segments[segments.Count - 1].StripId != stripId)
            {
                segments.Add(new Segment { Top = tipPos, Bottom = basePos, Age = 0f, StripId = stripId });
                prevTop = tipPos;
                prevBottom = basePos;
                hasPrevEdge = true;
                emissionAccum = (emissionAccum + EmissionRate * dt) % 1f;
                PruneOrphanSingles();
                UpdateBounds();
                return;
            }

            float tipMoveSq = Vector3.DistanceSquared(prevTop, tipPos);
            float baseMoveSq = Vector3.DistanceSquared(prevBottom, basePos);
            bool moved = tipMoveSq > 1e-4f || baseMoveSq > 1e-4f;

            // Capture one true blade edge per moved fast-swing frame (> 4 u) or emission tick; avoid linear chord subdivision
            // inside Step so Fill's clamped Hermite curve preserves curved arcs even at 1.5x-2.0x boost speeds or 30 FPS.
            bool fastSwing = tipMoveSq > 16f || baseMoveSq > 16f;
            emissionAccum += EmissionRate * dt;
            int emitCount = (int)emissionAccum;
            if (emitCount > 0 || fastSwing)
            {
                emissionAccum = emitCount > 0 ? emissionAccum - emitCount : 0f;
                if (moved)
                {
                    segments.Add(new Segment { Top = tipPos, Bottom = basePos, Age = 0f, StripId = stripId });
                    prevTop = tipPos;
                    prevBottom = basePos;
                }
                else if (segments.Count > 0 && segments[segments.Count - 1].StripId == stripId
                    && (segments.Count == 1 || segments[segments.Count - 2].StripId != stripId))
                {
                    // Refresh single stationary anchor so a still sword before swinging stays ready without aging out.
                    segments[segments.Count - 1] = new Segment { Top = tipPos, Bottom = basePos, Age = 0f, StripId = stripId };
                }
            }

            PruneOrphanSingles();
            UpdateBounds();
        }

        public void Fill(float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws)
        {
            int segCount = segments.Count;
            if (segCount == 0 || LifeSpan <= 1e-6f || string.IsNullOrEmpty(TexturePath)) return;
            float baseAlpha = Math.Clamp(Color.W * effectAlpha, 0f, 1f);
            if (baseAlpha <= 0.001f) return;

            bool hasTransientHead = hasLiveHead
                && segments[segCount - 1].StripId == stripId
                && (Vector3.DistanceSquared(liveTop, segments[segCount - 1].Top) > 1e-4f
                    || Vector3.DistanceSquared(liveBottom, segments[segCount - 1].Bottom) > 1e-4f);

            int totalQuads = 0;
            for (int i = 0; i + 1 < segCount; i++)
            {
                if (segments[i].StripId != segments[i + 1].StripId) continue;
                totalQuads += SubdivisionsFor(segments[i].Top, segments[i].Bottom, segments[i + 1].Top, segments[i + 1].Bottom);
            }
            if (hasTransientHead)
                totalQuads += SubdivisionsFor(segments[segCount - 1].Top, segments[segCount - 1].Bottom, liveTop, liveBottom);
            if (totalQuads == 0) return;

            int needed = vertexCount + totalQuads * 6;
            if (vertices == null || vertices.Length < needed)
            {
                int cap = vertices == null || vertices.Length == 0 ? 256 : vertices.Length * 2;
                while (cap < needed) cap *= 2;
                Array.Resize(ref vertices, cap);
            }

            float invLife = 1f / LifeSpan;
            var rgb = new Vector3(Color.X, Color.Y, Color.Z);
            int startVert = vertexCount, dst = startVert;

            for (int i = 0; i + 1 < segCount; i++)
            {
                var a = segments[i];
                var b = segments[i + 1];
                if (a.StripId != b.StripId) continue;

                int steps = SubdivisionsFor(a.Top, a.Bottom, b.Top, b.Bottom);
                float uA = Math.Clamp(a.Age * invLife, 0f, 1f);
                float uB = Math.Clamp(b.Age * invLife, 0f, 1f);
                if (steps == 1)
                {
                    EmitQuad(ref vertices, ref dst, a.Top, a.Bottom, b.Top, b.Bottom, uA, uB, rgb, baseAlpha);
                    continue;
                }

                bool hasPrev = i > 0 && segments[i - 1].StripId == a.StripId;
                bool hasNext = i + 2 < segCount && segments[i + 2].StripId == a.StripId;
                Vector3 prevT = hasPrev ? segments[i - 1].Top : a.Top;
                Vector3 prevB = hasPrev ? segments[i - 1].Bottom : a.Bottom;
                Vector3 nextT = hasNext ? segments[i + 2].Top : (hasTransientHead && i + 1 == segCount - 1 ? liveTop : b.Top);
                Vector3 nextB = hasNext ? segments[i + 2].Bottom : (hasTransientHead && i + 1 == segCount - 1 ? liveBottom : b.Bottom);

                EmitCurvedSpan(ref vertices, ref dst, prevT, a.Top, b.Top, nextT, prevB, a.Bottom, b.Bottom, nextB, uA, uB, steps, rgb, baseAlpha);
            }
            if (hasTransientHead)
            {
                var a = segments[segCount - 1];
                int steps = SubdivisionsFor(a.Top, a.Bottom, liveTop, liveBottom);
                float uA = Math.Clamp(a.Age * invLife, 0f, 1f);
                if (steps == 1)
                {
                    EmitQuad(ref vertices, ref dst, a.Top, a.Bottom, liveTop, liveBottom, uA, 0f, rgb, baseAlpha);
                }
                else
                {
                    bool hasPrev = segCount >= 2 && segments[segCount - 2].StripId == a.StripId;
                    Vector3 prevT = hasPrev ? segments[segCount - 2].Top : a.Top;
                    Vector3 prevB = hasPrev ? segments[segCount - 2].Bottom : a.Bottom;
                    EmitCurvedSpan(ref vertices, ref dst, prevT, a.Top, liveTop, liveTop, prevB, a.Bottom, liveBottom, liveBottom, uA, 0f, steps, rgb, baseAlpha);
                }
            }

            vertexCount = dst;
            draws.Add(new Wc3DrawCommand
            {
                TexturePath = TexturePath,
                TextureFlags = TextureFlags,
                FilterMode = FilterMode,
                Shading = Shading | MdxShadingFlags.TwoSided,
                PriorityPlane = PriorityPlane,
                VertexStart = startVert,
                VertexCount = dst - startVert,
            });
        }

        static int SubdivisionsFor(Vector3 topA, Vector3 botA, Vector3 topB, Vector3 botB)
        {
            float dSq = MathF.Max(Vector3.DistanceSquared(topA, topB), Vector3.DistanceSquared(botA, botB));
            if (dSq <= 144f) return 1;      // <= 12 u (0.12 m)
            if (dSq <= 900f) return 2;      // <= 30 u
            if (dSq <= 2500f) return 3;     // <= 50 u
            return 4;
        }

        static void EmitCurvedSpan(
            ref Wc3Vertex[] vertices, ref int dst,
            Vector3 p0T, Vector3 p1T, Vector3 p2T, Vector3 p3T,
            Vector3 p0B, Vector3 p1B, Vector3 p2B, Vector3 p3B,
            float uA, float uB, int steps, Vector3 rgb, float baseAlpha)
        {
            Vector3 m1T = ClampedTangent(p0T, p1T, p2T);
            Vector3 m2T = ClampedTangent(p1T, p2T, p3T);
            Vector3 m1B = ClampedTangent(p0B, p1B, p2B);
            Vector3 m2B = ClampedTangent(p1B, p2B, p3B);

            Vector3 prevT = p1T, prevB = p1B;
            float prevU = uA;
            float invSteps = 1f / steps;
            for (int s = 1; s <= steps; s++)
            {
                float t = s * invSteps;
                Vector3 curT = s == steps ? p2T : EvalHermite(p1T, m1T, p2T, m2T, t);
                Vector3 curB = s == steps ? p2B : EvalHermite(p1B, m1B, p2B, m2B, t);
                float curU = uA + (uB - uA) * t;
                EmitQuad(ref vertices, ref dst, prevT, prevB, curT, curB, prevU, curU, rgb, baseAlpha);
                prevT = curT; prevB = curB; prevU = curU;
            }
        }

        // Clamp tangent length to the chord span so sharp deceleration or direction reversals never overshoot or self-fold.
        static Vector3 ClampedTangent(Vector3 prev, Vector3 curr, Vector3 next)
        {
            Vector3 tan = (next - prev) * 0.5f;
            float chordA = Vector3.DistanceSquared(curr, prev);
            float chordB = Vector3.DistanceSquared(next, curr);
            float maxLenSq = chordA > 1e-8f && chordB > 1e-8f ? MathF.Min(chordA, chordB) : MathF.Max(chordA, chordB);
            float tanLenSq = tan.LengthSquared();
            if (tanLenSq > maxLenSq && maxLenSq > 1e-8f)
                tan *= MathF.Sqrt(maxLenSq / tanLenSq);
            return tan;
        }

        static Vector3 EvalHermite(Vector3 p1, Vector3 m1, Vector3 p2, Vector3 m2, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * p1
                + (t3 - 2f * t2 + t) * m1
                + (-2f * t3 + 3f * t2) * p2
                + (t3 - t2) * m2;
        }

        void PruneOrphanSingles()
        {
            int count = segments.Count;
            if (count == 0) return;
            int write = 0;
            for (int i = 0; i < count; i++)
            {
                int id = segments[i].StripId;
                bool hasNeighbor = (i > 0 && segments[i - 1].StripId == id)
                    || (i + 1 < count && segments[i + 1].StripId == id)
                    || (hasLiveHead && id == stripId);
                if (hasNeighbor) segments[write++] = segments[i];
            }
            if (write < count) segments.RemoveRange(write, count - write);
        }

        void UpdateBounds()
        {
            if (segments.Count == 0)
            {
                HasBounds = false;
                return;
            }
            Vector3 min = segments[0].Top, max = segments[0].Top;
            for (int i = 0; i < segments.Count; i++)
            {
                var s = segments[i];
                min = Vector3.Min(min, Vector3.Min(s.Top, s.Bottom));
                max = Vector3.Max(max, Vector3.Max(s.Top, s.Bottom));
            }
            if (hasLiveHead)
            {
                min = Vector3.Min(min, Vector3.Min(liveTop, liveBottom));
                max = Vector3.Max(max, Vector3.Max(liveTop, liveBottom));
            }
            // Pad bounds for curved Hermite arc bowing so ribbons near frustum edges are never culled early.
            var pad = new Vector3(25f, 25f, 25f);
            BoundsMin = min - pad;
            BoundsMax = max + pad;
            HasBounds = true;
        }

        static void EmitQuad(
            ref Wc3Vertex[] vertices, ref int dst,
            Vector3 s0Top, Vector3 s0Bot, Vector3 s1Top, Vector3 s1Bot,
            float uOld, float uNew, Vector3 rgb, float baseAlpha)
        {
            Vector3 nrm = Vector3.Cross(s1Top - s0Top, s0Top - s0Bot);
            float lenSq = nrm.LengthSquared();
            nrm = lenSq > 1e-12f ? nrm / MathF.Sqrt(lenSq) : Vector3.UnitZ;

            // Fade vertex alpha toward 0 at u=1 so WC3 additive sqrt() boost never lifts tail texture noise.
            var cOld = new Vector4(rgb, baseAlpha * Math.Clamp(1f - uOld, 0f, 1f));
            var cNew = new Vector4(rgb, baseAlpha * Math.Clamp(1f - uNew, 0f, 1f));
            var vTL = new Wc3Vertex { Position = s0Top, Normal = nrm, Uv = new Vector2(uOld, 0f), Color = cOld };
            var vBL = new Wc3Vertex { Position = s0Bot, Normal = nrm, Uv = new Vector2(uOld, 1f), Color = cOld };
            var vTR = new Wc3Vertex { Position = s1Top, Normal = nrm, Uv = new Vector2(uNew, 0f), Color = cNew };
            var vBR = new Wc3Vertex { Position = s1Bot, Normal = nrm, Uv = new Vector2(uNew, 1f), Color = cNew };
            // Reversed winding (0, 2, 1) and (2, 3, 1) for Unity reflection (x, z, y).
            vertices[dst++] = vTL; vertices[dst++] = vTR; vertices[dst++] = vBL;
            vertices[dst++] = vTR; vertices[dst++] = vBR; vertices[dst++] = vBL;
        }
    }
}
