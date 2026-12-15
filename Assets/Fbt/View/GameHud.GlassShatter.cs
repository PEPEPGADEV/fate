using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class GameHud
    {
        const int GlassSectors = 14;
        const int GlassRings = 3;
        const int GlassSparkleCount = 56;
        const float GlassCrackHoldRatio = 0.24f; // ~0.13 s crisp crack web, then explosive outward shatter.

        struct GlassShard
        {
            public Vector2 P0, P1, P2, P3; // Local polygon offsets from Centroid in normalized half-diag space.
            public bool IsQuad;
            public Vector2 Centroid;
            public Vector2 Velocity;
            public float AngularVel;
            public float Delay;
            public float GlintPhase;
            public float Shade;
        }

        struct GlassSparkle
        {
            public Vector2 Origin;
            public Vector2 Dir;
            public float Speed;
            public float Length;
            public float Width;
            public float Life;
            public float Tint;
        }

        struct GlassCrackSeg
        {
            public Vector2 A, B;
            public float StartT;
            public float Width;
        }

        VisualElement glassShatterOverlay;
        readonly HudMeshBuilder glassMesh = new HudMeshBuilder(2048, 6144);
        GlassShard[] glassShards;
        GlassSparkle[] glassSparkles;
        GlassCrackSeg[] glassCracks;
        int glassShardCount;
        int glassCrackCount;
        float glassElapsed;
        float glassDuration;
        uint glassSeed = 1u;

        internal static void TriggerGlassShatter(float duration = 0.56f)
        {
            if (activeHud == null || duration <= 0.05f) return;
            activeHud.StartGlassShatter(duration);
        }

        internal static void ClearGlassShatter()
        {
            if (activeHud == null) return;
            activeHud.glassDuration = 0f;
            if (activeHud.glassShatterOverlay != null)
                HudChrome.SetDisplay(activeHud.glassShatterOverlay, DisplayStyle.None);
        }

        void StartGlassShatter(float duration)
        {
            glassDuration = duration;
            glassElapsed = 0f;
            glassSeed = unchecked(glassSeed * 1664525u + 1013904223u);
            BuildGlassPattern(glassSeed);
            if (glassShatterOverlay != null)
            {
                HudChrome.SetDisplay(glassShatterOverlay, DisplayStyle.Flex);
                glassShatterOverlay.MarkDirtyRepaint();
            }
        }

        void UpdateGlassShatter()
        {
            if (glassShatterOverlay == null) return;
            if (glassDuration <= 0f)
            {
                HudChrome.SetDisplay(glassShatterOverlay, DisplayStyle.None);
                return;
            }
            if (!VfxPlayer.Paused) glassElapsed += Time.deltaTime;
            if (glassElapsed >= glassDuration)
            {
                glassDuration = 0f;
                HudChrome.SetDisplay(glassShatterOverlay, DisplayStyle.None);
                return;
            }
            HudChrome.SetDisplay(glassShatterOverlay, DisplayStyle.Flex);
            glassShatterOverlay.MarkDirtyRepaint();
        }

        void BuildGlassPattern(uint seed)
        {
            int maxShards = GlassSectors * (GlassRings + 1);
            if (glassShards == null || glassShards.Length < maxShards)
                glassShards = new GlassShard[maxShards];
            if (glassSparkles == null || glassSparkles.Length < GlassSparkleCount)
                glassSparkles = new GlassSparkle[GlassSparkleCount];
            int maxCracks = GlassSectors * (GlassRings + 1) * 2 + GlassSectors;
            if (glassCracks == null || glassCracks.Length < maxCracks)
                glassCracks = new GlassCrackSeg[maxCracks];

            glassShardCount = 0;
            glassCrackCount = 0;

            // Irregular radial angles + 3 jagged concentric rings covering corners (radius up to 1.24 half-diags).
            var angles = new float[GlassSectors];
            float baseStep = (Mathf.PI * 2f) / GlassSectors;
            for (int s = 0; s < GlassSectors; s++)
            {
                float jitter = (GlassHash01(seed ^ (uint)(s * 73 + 17)) - 0.5f) * baseStep * 0.44f;
                angles[s] = s * baseStep + jitter;
            }

            float[] ringBaseR = { 0.16f, 0.40f, 0.74f, 1.24f };
            var pts = new Vector2[GlassRings + 1, GlassSectors];
            for (int r = 0; r <= GlassRings; r++)
            {
                for (int s = 0; s < GlassSectors; s++)
                {
                    float hR = GlassHash01(seed ^ (uint)(r * 251 + s * 37 + 9));
                    float hA = GlassHash01(seed ^ (uint)(r * 199 + s * 61 + 23));
                    float rad = ringBaseR[r] * (0.82f + hR * 0.36f);
                    float ang = angles[s] + (hA - 0.5f) * 0.13f;
                    pts[r, s] = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                }
            }

            // Spiderweb crack segments: radial rays from center out + irregular concentric ring connectors.
            for (int s = 0; s < GlassSectors; s++)
            {
                Vector2 prev = Vector2.zero;
                for (int r = 0; r <= GlassRings; r++)
                {
                    Vector2 cur = pts[r, s];
                    glassCracks[glassCrackCount++] = new GlassCrackSeg
                    {
                        A = prev,
                        B = cur,
                        StartT = r * 0.08f,
                        Width = Mathf.Lerp(2.8f, 1.3f, r / (float)GlassRings),
                    };
                    prev = cur;
                }
            }
            for (int r = 0; r < GlassRings; r++)
            {
                for (int s = 0; s < GlassSectors; s++)
                {
                    int next = (s + 1) % GlassSectors;
                    glassCracks[glassCrackCount++] = new GlassCrackSeg
                    {
                        A = pts[r, s],
                        B = pts[r, next],
                        StartT = 0.06f + r * 0.10f,
                        Width = Mathf.Lerp(2.0f, 1.2f, r / (float)GlassRings),
                    };
                }
            }

            // Inner triangle shards around center impact point.
            for (int s = 0; s < GlassSectors; s++)
            {
                int next = (s + 1) % GlassSectors;
                Vector2 a = Vector2.zero;
                Vector2 b = pts[0, s];
                Vector2 c = pts[0, next];
                AddShardTri(seed, s, 0, a, b, c);
            }

            // Outer angular mirror panes (quads split cleanly by ring/sector with crisp outward burst speeds).
            for (int r = 0; r < GlassRings; r++)
            {
                for (int s = 0; s < GlassSectors; s++)
                {
                    int next = (s + 1) % GlassSectors;
                    Vector2 a = pts[r, s];
                    Vector2 b = pts[r + 1, s];
                    Vector2 c = pts[r + 1, next];
                    Vector2 d = pts[r, next];
                    AddShardQuad(seed, s, r + 1, a, b, c, d);
                }
            }

            // Blazing-fast outward ice-crystal sparkles / diamond needles.
            for (int i = 0; i < GlassSparkleCount; i++)
            {
                float h0 = GlassHash01(seed ^ (uint)(i * 131 + 503));
                float h1 = GlassHash01(seed ^ (uint)(i * 223 + 619));
                float h2 = GlassHash01(seed ^ (uint)(i * 311 + 743));
                float h3 = GlassHash01(seed ^ (uint)(i * 409 + 857));
                float ang = h0 * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float startR = 0.02f + h1 * 0.24f;
                glassSparkles[i] = new GlassSparkle
                {
                    Origin = dir * startR,
                    Dir = dir,
                    Speed = 2.6f + h2 * 3.0f, // High-velocity streaks crossing the viewport cleanly in ~0.25 s.
                    Length = 18f + h3 * 36f,
                    Width = 2.2f + h1 * 2.8f,
                    Life = 0.36f + h2 * 0.34f, // Normalized fraction of total shatter duration.
                    Tint = h3,
                };
            }
        }

        void AddShardTri(uint seed, int s, int ring, Vector2 a, Vector2 b, Vector2 c)
        {
            if (glassShardCount >= glassShards.Length) return;
            Vector2 center = (a + b + c) / 3f;
            MakeShardMotion(seed, s, ring, center, out var vel, out float angVel, out float delay, out float glint, out float shade);
            glassShards[glassShardCount++] = new GlassShard
            {
                P0 = a - center,
                P1 = b - center,
                P2 = c - center,
                IsQuad = false,
                Centroid = center,
                Velocity = vel,
                AngularVel = angVel,
                Delay = delay,
                GlintPhase = glint,
                Shade = shade,
            };
        }

        void AddShardQuad(uint seed, int s, int ring, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (glassShardCount >= glassShards.Length) return;
            Vector2 center = (a + b + c + d) * 0.25f;
            MakeShardMotion(seed, s, ring, center, out var vel, out float angVel, out float delay, out float glint, out float shade);
            glassShards[glassShardCount++] = new GlassShard
            {
                P0 = a - center,
                P1 = b - center,
                P2 = c - center,
                P3 = d - center,
                IsQuad = true,
                Centroid = center,
                Velocity = vel,
                AngularVel = angVel,
                Delay = delay,
                GlintPhase = glint,
                Shade = shade,
            };
        }

        static void MakeShardMotion(uint seed, int s, int ring, Vector2 centroid,
            out Vector2 velocity, out float angularVel, out float delay, out float glintPhase, out float shade)
        {
            float h0 = GlassHash01(seed ^ (uint)(ring * 317 + s * 97 + 11));
            float h1 = GlassHash01(seed ^ (uint)(ring * 433 + s * 53 + 29));
            float h2 = GlassHash01(seed ^ (uint)(ring * 547 + s * 83 + 47));
            var outDir = centroid.sqrMagnitude > 1e-5f ? centroid.normalized : Vector2.right;
            // Inner shards explode slightly faster & earlier so the mirror bursts outward from the impact core.
            float speed = (2.15f - ring * 0.20f) * (0.85f + h0 * 0.65f);
            velocity = outDir * speed + new Vector2((h1 - 0.5f) * 0.45f, 0.25f + (h2 - 0.5f) * 0.35f);
            angularVel = (h1 < 0.5f ? -1f : 1f) * (3.2f + h2 * 5.2f);
            delay = ring * 0.022f + h0 * 0.025f;
            glintPhase = h2 * Mathf.PI * 2f;
            shade = h0;
        }

        void DrawGlassShatter(MeshGenerationContext ctx)
        {
            if (glassDuration <= 0f || glassShardCount <= 0) return;
            var rect = glassShatterOverlay.contentRect;
            if (rect.width < 4f || rect.height < 4f) return;

            float norm = Mathf.Clamp01(glassElapsed / glassDuration);
            var origin = new Vector2(rect.width * 0.5f, rect.height * 0.47f);
            float halfDiag = 0.5f * Mathf.Sqrt(rect.width * rect.width + rect.height * rect.height);

            glassMesh.Clear();

            // Phase 1: blazing crisp ice-mirror spiderweb cracks radiating from center impact.
            float crackAlpha = norm < GlassCrackHoldRatio
                ? Mathf.Clamp01(norm / 0.06f)
                : Mathf.Clamp01(1f - (norm - GlassCrackHoldRatio) / 0.14f);
            if (crackAlpha > 0.01f)
            {
                float crackSpread = Mathf.Clamp01(norm / (GlassCrackHoldRatio * 0.55f));
                for (int i = 0; i < glassCrackCount; i++)
                {
                    var seg = glassCracks[i];
                    float localT = Mathf.Clamp01((crackSpread - seg.StartT) / 0.22f);
                    if (localT <= 0.01f) continue;
                    Vector2 a = origin + seg.A * halfDiag;
                    Vector2 b = origin + Vector2.Lerp(seg.A, seg.B, localT) * halfDiag;
                    glassMesh.AddLine(a, b, seg.Width * 2.2f, new Color(0.62f, 0.84f, 1.00f, 0.34f * crackAlpha));
                    glassMesh.AddLine(a, b, seg.Width, new Color(0.96f, 0.99f, 1.00f, 0.92f * crackAlpha));
                }
            }

            // Shards: hold fractured sheen during crack hold, then snap violently outward with crisp specular edges.
            float burstTime = Mathf.Max(0f, norm - GlassCrackHoldRatio) / Mathf.Max(0.01f, 1f - GlassCrackHoldRatio);
            for (int i = 0; i < glassShardCount; i++)
            {
                var sh = glassShards[i];
                float ft = Mathf.Clamp01((burstTime - sh.Delay) / Mathf.Max(0.15f, 1f - sh.Delay));
                float fade = norm < GlassCrackHoldRatio
                    ? Mathf.Lerp(0.18f, 0.95f, norm / GlassCrackHoldRatio)
                    : Mathf.Clamp01(1f - ft * ft);
                if (fade <= 0.01f) continue;

                // Explosive initial impulse + crisp tumble rotation + subtle scale shrink as shards fly away.
                float flight = ft * (0.55f + 0.95f * ft);
                Vector2 centerNorm = sh.Centroid + sh.Velocity * flight + new Vector2(0f, 0.38f * ft * ft);
                Vector2 centerPx = origin + centerNorm * halfDiag;
                float ang = sh.AngularVel * ft;
                float cosA = Mathf.Cos(ang);
                float sinA = Mathf.Sin(ang);
                float scale = (1f - 0.36f * ft) * halfDiag;

                Vector2 v0 = TransformShardPoint(centerPx, sh.P0, cosA, sinA, scale);
                Vector2 v1 = TransformShardPoint(centerPx, sh.P1, cosA, sinA, scale);
                Vector2 v2 = TransformShardPoint(centerPx, sh.P2, cosA, sinA, scale);

                // Specular mirror glint pulses sharply as each shard tumbles through the light.
                float glint = 0.5f + 0.5f * Mathf.Sin(sh.GlintPhase + ft * 11f);
                float paneAlpha = (norm < GlassCrackHoldRatio ? 0.22f : 0.34f + 0.24f * glint) * fade;
                var cLight = Color.Lerp(new Color(0.86f, 0.95f, 1.00f, paneAlpha * 1.18f),
                    new Color(1.00f, 1.00f, 1.00f, Mathf.Min(0.85f, paneAlpha * 1.45f)), glint);
                var cCool = Color.Lerp(new Color(0.50f, 0.72f, 0.96f, paneAlpha * 0.68f),
                    new Color(0.72f, 0.68f, 0.98f, paneAlpha * 0.76f), sh.Shade);
                var cEdge = new Color(0.95f, 0.99f, 1.00f, Mathf.Clamp01((0.55f + 0.40f * glint) * fade));

                if (sh.IsQuad)
                {
                    Vector2 v3 = TransformShardPoint(centerPx, sh.P3, cosA, sinA, scale);
                    glassMesh.AddQuad(v0, v1, v2, v3, cLight, cCool, cLight, cCool);
                    if (norm >= GlassCrackHoldRatio)
                    {
                        float ew = Mathf.Lerp(1.6f, 0.9f, ft);
                        glassMesh.AddLine(v0, v1, ew, cEdge);
                        glassMesh.AddLine(v1, v2, ew * 0.75f, new Color(cEdge.r, cEdge.g, cEdge.b, cEdge.a * 0.65f));
                        glassMesh.AddLine(v3, v0, ew * 0.85f, cEdge);
                    }
                }
                else
                {
                    glassMesh.AddTriangle(v0, v1, v2, cLight, cCool, cLight);
                    if (norm >= GlassCrackHoldRatio)
                    {
                        float ew = Mathf.Lerp(1.7f, 0.9f, ft);
                        glassMesh.AddLine(v0, v1, ew, cEdge);
                        glassMesh.AddLine(v1, v2, ew * 0.8f, cEdge);
                    }
                }
            }

            // Blazing-fast crystalline sparkles / diamond streaks erupting right as the glass shatters!
            if (burstTime > 0f)
            {
                for (int i = 0; i < GlassSparkleCount; i++)
                {
                    var sp = glassSparkles[i];
                    float st = burstTime / Mathf.Max(0.1f, sp.Life);
                    if (st >= 1f) continue;
                    float easeOut = 1f - (1f - st) * (1f - st);
                    Vector2 pos = origin + (sp.Origin + sp.Dir * (sp.Speed * easeOut * 0.55f)) * halfDiag;
                    float alpha = Mathf.Clamp01((1f - st) * 1.35f);
                    float len = sp.Length * (1.15f - 0.65f * st);
                    float wid = sp.Width * (1f - 0.45f * st);
                    var perp = new Vector2(-sp.Dir.y, sp.Dir.x);

                    Vector2 head = pos + sp.Dir * (len * 0.60f);
                    Vector2 tail = pos - sp.Dir * (len * 0.40f);
                    Vector2 left = pos + perp * wid;
                    Vector2 right = pos - perp * wid;

                    var cCore = new Color(1.00f, 1.00f, 1.00f, alpha);
                    var cTip = Color.Lerp(new Color(0.68f, 0.92f, 1.00f, alpha * 0.55f),
                        new Color(0.84f, 0.74f, 1.00f, alpha * 0.55f), sp.Tint);
                    glassMesh.AddQuad(head, left, tail, right, cCore, cTip, cTip, cTip);
                }
            }

            glassMesh.Flush(ctx);
        }

        static Vector2 TransformShardPoint(Vector2 center, Vector2 local, float cosA, float sinA, float scale) =>
            new Vector2(
                center.x + (local.x * cosA - local.y * sinA) * scale,
                center.y + (local.x * sinA + local.y * cosA) * scale);

        static float GlassHash01(uint x)
        {
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return (x & 0x00FFFFFFu) / 16777215f;
        }
    }
}
