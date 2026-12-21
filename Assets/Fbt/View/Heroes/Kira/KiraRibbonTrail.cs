using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    internal enum KiraRibbonStyle : byte
    {
        GoldCoin = 0,
        StandMagenta = 1,
        BubbleAir = 2,
        TimeGold = 3,
    }

    /// <summary>
    /// Dynamic curved 3D camera-facing ribbon trail renderer &amp; pooled spark/mote particle system
    /// owned per <see cref="KiraLoadoutView"/>. Keeps smooth curved arcs across bends/ricochets,
    /// lingers organically after a projectile lands, and batches all trails into one dynamic mesh draw call.
    /// </summary>
    internal sealed class KiraRibbonSystem : IDisposable
    {
        const int MaxTrails = 24;
        const int MaxNodesPerTrail = 36;
        const int MaxSparks = 220;

        struct TrailNode
        {
            public Vector3 Pos;
            public float Age;
            public float ArcDist;
            public float WidthScale;
        }

        sealed class Trail
        {
            public readonly List<TrailNode> Nodes = new List<TrailNode>(MaxNodesPerTrail);
            public int Tag;
            public KiraRibbonStyle Style;
            public float NodeLife;
            public float HalfWidth;
            public float Cover;
            public float Boost;
            public float Seed;
            public Color Tint;
            public bool Active;
            public bool Detached;
            public float TotalArc;
            public float MoteAccum;
        }

        struct Spark
        {
            public Vector3 Pos;
            public Vector3 Vel;
            public float Age;
            public float Life;
            public float Size;
            public float Length;
            public float Gravity;
            public float Drag;
            public float Roll;
            public float Spin;
            public bool IsGlint;
            public Color Color;
            public Color Contrast;
        }

        readonly List<Trail> trails = new List<Trail>(MaxTrails);
        readonly Stack<Trail> trailPool = new Stack<Trail>(MaxTrails);
        readonly Spark[] sparks = new Spark[MaxSparks];
        int sparkCount;

        Mesh ribbonMesh;
        readonly List<Vector3> verts = new List<Vector3>(1024);
        readonly List<Vector4> uv0 = new List<Vector4>(1024);
        readonly List<Vector4> uv1 = new List<Vector4>(1024);
        readonly List<Color> cols = new List<Color>(1024);
        readonly List<int> tris = new List<int>(3072);
        uint rng = 0x51A7B3D9u;
        int seedCounter = 1;

        public void Clear()
        {
            for (int i = trails.Count - 1; i >= 0; i--)
            {
                var tr = trails[i];
                tr.Nodes.Clear();
                tr.Active = false;
                trailPool.Push(tr);
            }
            trails.Clear();
            sparkCount = 0;
            if (ribbonMesh != null) ribbonMesh.Clear();
        }

        public void Dispose()
        {
            Clear();
            ViewRuntimeUtils.DestroySafe(ref ribbonMesh);
        }

        /// <summary>Creates or updates a live tracked ribbon trail identified by <paramref name="tag"/>.</summary>
        public void PushPoint(
            int tag,
            Vector3 worldPos,
            KiraRibbonStyle style,
            float halfWidth,
            float nodeLife,
            Color tint,
            float cover = 0.85f,
            float boost = 1.15f,
            float minStep = 0.08f,
            bool emitCoinMotes = false)
        {
            Trail tr = null;
            for (int i = 0; i < trails.Count; i++)
            {
                if (!trails[i].Detached && trails[i].Tag == tag)
                {
                    tr = trails[i];
                    break;
                }
            }

            if (tr == null)
            {
                if (trails.Count >= MaxTrails)
                    RecycleTrail(0);
                tr = trailPool.Count > 0 ? trailPool.Pop() : new Trail();
                tr.Nodes.Clear();
                tr.Tag = tag;
                tr.Style = style;
                tr.NodeLife = Mathf.Max(0.06f, nodeLife);
                tr.HalfWidth = Mathf.Max(0.02f, halfWidth);
                tr.Cover = cover;
                tr.Boost = boost;
                tr.Seed = (seedCounter++ * 0.6180339f) % 10f;
                tr.Tint = tint;
                tr.Active = true;
                tr.Detached = false;
                tr.TotalArc = 0f;
                tr.MoteAccum = 0f;
                tr.Nodes.Add(new TrailNode { Pos = worldPos, Age = 0f, ArcDist = 0f, WidthScale = 1f });
                trails.Add(tr);
                return;
            }

            tr.Style = style;
            tr.HalfWidth = Mathf.Max(0.02f, halfWidth);
            tr.NodeLife = Mathf.Max(0.06f, nodeLife);
            tr.Tint = tint;
            tr.Cover = cover;
            tr.Boost = boost;

            int nCount = tr.Nodes.Count;
            if (nCount == 0)
            {
                tr.Nodes.Add(new TrailNode { Pos = worldPos, Age = 0f, ArcDist = tr.TotalArc, WidthScale = 1f });
                return;
            }

            var last = tr.Nodes[nCount - 1];
            Vector3 delta = worldPos - last.Pos;
            float dist = delta.magnitude;

            // Teleport guard: detach old ribbon so it never stretches across the map.
            if (dist > 6.5f)
            {
                tr.Detached = true;
                PushPoint(tag, worldPos, style, halfWidth, nodeLife, tint, cover, boost, minStep, emitCoinMotes);
                return;
            }

            if (dist < minStep)
            {
                // Keep the head node glued to the live object position every frame for silky smoothness!
                last.Pos = worldPos;
                last.Age = 0f;
                tr.Nodes[nCount - 1] = last;
                return;
            }

            // Subdivide fast steps so parabolic arcs stay curved with zero angular kinks.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.28f), 1, 5);
            Vector3 prev = last.Pos;
            for (int s = 1; s <= steps; s++)
            {
                float frac = s / (float)steps;
                Vector3 pt = Vector3.Lerp(prev, worldPos, frac);
                float seg = dist / steps;
                tr.TotalArc += seg;
                if (tr.Nodes.Count >= MaxNodesPerTrail)
                    tr.Nodes.RemoveAt(0);
                tr.Nodes.Add(new TrailNode { Pos = pt, Age = 0f, ArcDist = tr.TotalArc, WidthScale = 1f });

                if (emitCoinMotes)
                {
                    tr.MoteAccum += seg;
                    while (tr.MoteAccum >= 0.22f)
                    {
                        tr.MoteAccum -= 0.22f;
                        EmitCoinWakeMote(pt, delta / Mathf.Max(0.001f, dist));
                    }
                }
            }
        }

        /// <summary>Injects an explicit corner vertex (e.g. exact wall ricochet impact point) so the V-bend stays razor-crisp.</summary>
        public void StampCorner(int tag, Vector3 cornerPos, float widthFlare = 1.45f)
        {
            for (int i = 0; i < trails.Count; i++)
            {
                var tr = trails[i];
                if (tr.Detached || tr.Tag != tag) continue;
                int cnt = tr.Nodes.Count;
                if (cnt > 0)
                {
                    float seg = Vector3.Distance(tr.Nodes[cnt - 1].Pos, cornerPos);
                    if (seg < 6f)
                    {
                        tr.TotalArc += seg;
                        if (tr.Nodes.Count >= MaxNodesPerTrail) tr.Nodes.RemoveAt(0);
                        tr.Nodes.Add(new TrailNode { Pos = cornerPos, Age = 0f, ArcDist = tr.TotalArc, WidthScale = widthFlare });
                    }
                }
                return;
            }
        }

        /// <summary>Detaches any live ribbon with <paramref name="tag"/> so it fades cleanly in place.</summary>
        public void Detach(int tag)
        {
            for (int i = 0; i < trails.Count; i++)
            {
                if (!trails[i].Detached && trails[i].Tag == tag)
                    trails[i].Detached = true;
            }
        }

        /// <summary>Detaches every live ribbon whose tag is in [minTag, maxTag] and not present in <paramref name="keepMask"/>.</summary>
        public void DetachUnseen(int baseTag, int slotCount, uint keepMask)
        {
            for (int i = 0; i < trails.Count; i++)
            {
                var tr = trails[i];
                if (tr.Detached) continue;
                int offset = tr.Tag - baseTag;
                if (offset >= 0 && offset < slotCount && (keepMask & (1u << offset)) == 0)
                    tr.Detached = true;
            }
        }

        public void EmitGlintMote(Vector3 pos, Vector3 vel, float size, float life, Color color, Color contrast, float drag = 3.2f, float gravity = 0.6f)
        {
            AddSpark(new Spark
            {
                Pos = pos,
                Vel = vel,
                Age = 0f,
                Life = Mathf.Max(0.05f, life),
                Size = size,
                Length = 0f,
                Gravity = gravity,
                Drag = drag,
                Roll = NextRand01() * 180f,
                Spin = (NextRand01() - 0.5f) * 240f,
                IsGlint = true,
                Color = color,
                Contrast = contrast,
            });
        }

        public void EmitStreakSpark(Vector3 pos, Vector3 vel, float width, float length, float life, Color color, Color contrast, float drag = 2.4f, float gravity = 5.5f)
        {
            AddSpark(new Spark
            {
                Pos = pos,
                Vel = vel,
                Age = 0f,
                Life = Mathf.Max(0.05f, life),
                Size = width,
                Length = length,
                Gravity = gravity,
                Drag = drag,
                Roll = 0f,
                Spin = 0f,
                IsGlint = false,
                Color = color,
                Contrast = contrast,
            });
        }

        public void EmitBurstSparks(
            Vector3 origin,
            Vector3 biasDir,
            int count,
            float speedMin,
            float speedMax,
            float spread,
            float width,
            float length,
            float lifeMin,
            float lifeMax,
            Color primary,
            Color secondary,
            Color contrast,
            float gravity = 6.5f)
        {
            Vector3 dir = biasDir.sqrMagnitude > 1e-4f ? biasDir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 rand = RandomUnitSphere();
                Vector3 vDir = (dir + rand * spread).normalized;
                if (vDir.y < 0.08f && gravity > 0.5f) vDir.y = Mathf.Abs(vDir.y) * 0.6f + 0.15f;
                float spd = Mathf.Lerp(speedMin, speedMax, NextRand01());
                float life = Mathf.Lerp(lifeMin, lifeMax, NextRand01());
                bool isGlint = (i % 4) == 0;
                Color c = (i % 3) == 0 ? secondary : primary;
                if (isGlint)
                    EmitGlintMote(origin + rand * 0.08f, vDir * (spd * 0.65f), width * 2.6f, life * 0.95f, c, contrast, drag: 3.4f, gravity: gravity * 0.45f);
                else
                    EmitStreakSpark(origin + rand * 0.08f, vDir * spd, width, length * Mathf.Lerp(0.7f, 1.3f, NextRand01()), life, c, contrast, drag: 2.2f, gravity: gravity);
            }
        }

        void EmitCoinWakeMote(Vector3 pos, Vector3 moveDir)
        {
            Vector3 jitter = RandomUnitSphere() * 0.16f;
            Vector3 vel = -moveDir * Mathf.Lerp(0.35f, 1.05f, NextRand01()) + RandomUnitSphere() * 0.50f + Vector3.up * 0.30f;
            float roll = NextRand01();
            Color col = roll < 0.15f ? KiraWorldVfx.HdrMagenta : (roll < 0.52f ? KiraWorldVfx.HdrGold : KiraWorldVfx.HdrBrightGold);
            Color contrast = roll < 0.15f ? KiraWorldVfx.InkPlum : KiraWorldVfx.InkBronze;
            if (NextRand01() < 0.72f)
            {
                EmitGlintMote(pos + jitter, vel, Mathf.Lerp(0.18f, 0.36f, NextRand01()), Mathf.Lerp(0.22f, 0.42f, NextRand01()),
                    col, contrast, drag: 3.4f, gravity: 0.45f);
            }
            else
            {
                EmitStreakSpark(pos + jitter, vel * 1.35f, 0.065f, Mathf.Lerp(0.18f, 0.34f, NextRand01()),
                    Mathf.Lerp(0.16f, 0.28f, NextRand01()), col, contrast, drag: 2.8f, gravity: 1.5f);
            }
        }

        public void StepOnly(float dt)
        {
            StepTrails(dt);
            StepSparks(dt);
        }

        public void Draw(float visualClock, Camera cam = null) => StepAndDraw(0f, visualClock, cam);

        public void StepAndDraw(float dt, float visualClock, Camera cam = null)
        {
            StepTrails(dt);
            DrawTrails(visualClock, cam);
            StepSparks(dt);
            DrawSparks();
        }

        void StepTrails(float dt)
        {
            if (dt <= 0f) return;
            for (int i = trails.Count - 1; i >= 0; i--)
            {
                var tr = trails[i];
                var nodes = tr.Nodes;
                for (int j = nodes.Count - 1; j >= 0; j--)
                {
                    var n = nodes[j];
                    n.Age += dt;
                    if (n.Age >= tr.NodeLife)
                    {
                        nodes.RemoveAt(j);
                        continue;
                    }
                    nodes[j] = n;
                }
                if (nodes.Count == 0 || (tr.Detached && nodes.Count < 2))
                    RecycleTrail(i);
            }
        }

        void DrawTrails(float visualClock, Camera cam)
        {
            if (trails.Count == 0) return;
            var mat = KiraWorldVfx.RibbonMat;
            if (mat == null) return;

            var useCam = cam != null ? cam : Camera.main;
            Vector3 camPos = useCam != null ? useCam.transform.position : new Vector3(0f, 14f, -9f);
            Vector3 camFwd = useCam != null ? useCam.transform.forward : (Vector3.zero - camPos).normalized;

            verts.Clear();
            uv0.Clear();
            uv1.Clear();
            cols.Clear();
            tris.Clear();

            for (int t = 0; t < trails.Count; t++)
            {
                var tr = trails[t];
                var nodes = tr.Nodes;
                int count = nodes.Count;
                if (count < 2) continue;

                float headArc = nodes[count - 1].ArcDist;
                float tailArc = nodes[0].ArcDist;
                float spanArc = Mathf.Max(0.05f, headArc - tailArc);

                int baseVert = verts.Count;
                for (int i = 0; i < count; i++)
                {
                    var node = nodes[i];
                    Vector3 tangent;
                    if (i == 0) tangent = nodes[1].Pos - node.Pos;
                    else if (i == count - 1) tangent = node.Pos - nodes[count - 2].Pos;
                    else tangent = nodes[i + 1].Pos - nodes[i - 1].Pos;

                    if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.forward;
                    else tangent.Normalize();

                    Vector3 toCam = camPos - node.Pos;
                    if (toCam.sqrMagnitude < 1e-4f) toCam = -camFwd;
                    Vector3 side = Vector3.Cross(tangent, toCam);
                    if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(tangent, Vector3.up);
                    if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
                    side.Normalize();

                    float u = 1f - Mathf.Clamp01((node.ArcDist - tailArc) / spanArc); // 0 at head .. 1 at tail
                    float age01 = Mathf.Clamp01(node.Age / tr.NodeLife);
                    float hw = tr.HalfWidth * node.WidthScale * Mathf.Lerp(1.0f, 0.72f, u * 0.5f);

                    verts.Add(node.Pos - side * hw);
                    verts.Add(node.Pos + side * hw);

                    float styleF = (float)tr.Style;
                    uv0.Add(new Vector4(u, 0f, age01, styleF));
                    uv0.Add(new Vector4(u, 1f, age01, styleF));

                    var u1 = new Vector4(node.ArcDist, tr.Seed, tr.Cover, tr.Boost);
                    uv1.Add(u1);
                    uv1.Add(u1);

                    cols.Add(tr.Tint);
                    cols.Add(tr.Tint);
                }

                for (int i = 0; i < count - 1; i++)
                {
                    int v0 = baseVert + i * 2;
                    int v1 = v0 + 1;
                    int v2 = v0 + 2;
                    int v3 = v0 + 3;
                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }
            }

            if (verts.Count == 0) return;

            if (ribbonMesh == null)
            {
                ribbonMesh = new Mesh { name = "FbtKiraRibbonDynamic", hideFlags = HideFlags.HideAndDontSave };
                ribbonMesh.MarkDynamic();
            }
            ribbonMesh.Clear();
            ribbonMesh.SetVertices(verts);
            ribbonMesh.SetUVs(0, uv0);
            ribbonMesh.SetUVs(1, uv1);
            ribbonMesh.SetColors(cols);
            ribbonMesh.SetTriangles(tris, 0, false);
            ribbonMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);

            KiraWorldVfx.DrawRibbonMesh(ribbonMesh, visualClock, cam);
        }

        void StepSparks(float dt)
        {
            if (dt <= 0f) return;
            for (int i = sparkCount - 1; i >= 0; i--)
            {
                ref var s = ref sparks[i];
                s.Age += dt;
                if (s.Age >= s.Life)
                {
                    sparks[i] = sparks[--sparkCount];
                    continue;
                }
                s.Vel.y -= s.Gravity * dt;
                if (s.Drag > 0f) s.Vel *= Mathf.Exp(-s.Drag * dt);
                s.Pos += s.Vel * dt;
                s.Roll += s.Spin * dt;
            }
        }

        void DrawSparks()
        {
            for (int i = sparkCount - 1; i >= 0; i--)
            {
                ref var s = ref sparks[i];
                float t = Mathf.Clamp01(s.Age / s.Life);
                float inv = 1f - t;
                float fade = inv * inv;
                Color c = s.Color;
                c.a *= fade;
                if (c.a <= 0.005f) continue;

                if (s.IsGlint)
                {
                    float pulse = Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI);
                    float sz = s.Size * (0.45f + 0.75f * pulse);
                    KiraWorldVfx.DrawGlint(s.Pos, sz, c, s.Roll, cover: 0.55f, contrast: s.Contrast);
                }
                else
                {
                    Vector3 vDir = s.Vel.sqrMagnitude > 1e-4f ? s.Vel.normalized : Vector3.up;
                    float len = s.Length * (0.35f + 0.65f * inv);
                    KiraWorldVfx.DrawStreak(s.Pos + vDir * (len * 0.45f), s.Pos - vDir * (len * 0.55f), s.Size * (0.4f + 0.6f * inv), c, s.Contrast, cover: 0.65f);
                }
            }
        }

        void AddSpark(in Spark sp)
        {
            if (sparkCount >= MaxSparks)
                sparks[NextRandInt(MaxSparks)] = sp;
            else
                sparks[sparkCount++] = sp;
        }

        void RecycleTrail(int index)
        {
            var tr = trails[index];
            trails.RemoveAt(index);
            tr.Nodes.Clear();
            tr.Active = false;
            trailPool.Push(tr);
        }

        float NextRand01()
        {
            uint x = rng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rng = x == 0 ? 0x51A7B3D9u : x;
            return (rng & 0x00FFFFFFu) / 16777216f;
        }

        int NextRandInt(int max) => (int)(NextRand01() * max) % max;

        Vector3 RandomUnitSphere()
        {
            float z = NextRand01() * 2f - 1f;
            float a = NextRand01() * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
        }
    }
}
