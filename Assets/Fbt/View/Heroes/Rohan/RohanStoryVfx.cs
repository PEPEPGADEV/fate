using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Procedural manga presentation for Kishibe Rohan's «Написать историю» (Write Story):
    /// - Densely resamples strokes along Fuyuki terrain &amp; highgrounds (0.16 m step) with smooth cliff ramps;
    /// - Renders volumetric 3D sculpted Sumi-E calligraphy ink walls (left/right tapered walls + top ink crest
    ///   ribbon + ground ink splatter puddle) so walls are bold and unmistakable from any MOBA camera angle;
    /// - Renders wide 5-column manga-paper eraser corridors (2-pass: crisp surface + through-wall x-ray pass);
    /// - Draws a clean ink-gold canvas boundary &amp; cursor brush ring + circular Ink gauge in drawing mode.
    /// </summary>
    internal sealed class RohanStoryVfx
    {
        static readonly int PropTimePhase = Shader.PropertyToID("_TimePhase");
        static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int PropThroughWallAlpha = Shader.PropertyToID("_ThroughWallAlpha");
        static readonly int PropIgnoreFow = Shader.PropertyToID("_IgnoreFow");
        static readonly int PropZTest = Shader.PropertyToID("_ZTest");
        static readonly int PropStencilComp = Shader.PropertyToID("_StencilComp");
        static readonly int PropColor = Shader.PropertyToID("_Color");

        static readonly Color AllyInkEdge = new Color(1.55f, 1.24f, 0.44f, 1f);
        static readonly Color EnemyInkEdge = new Color(2.15f, 0.34f, 0.28f, 1f);
        static readonly Color AllyEraserAccent = new Color(1.50f, 1.18f, 0.40f, 1f);
        static readonly Color EnemyEraserAccent = new Color(1.85f, 0.44f, 0.32f, 1f);

        const float ResampleStepSim = 16f;      // 0.16 m dense sampling along terrain & highground slopes
        const float WallHeightMeters = 1.90f;
        const float WallBaseHalfWidth = 0.26f;  // 0.52 m wide sculpted ink base (matches 48 u gameplay wall)
        const float WallTopHalfWidth = 0.14f;   // 0.28 m wide sculpted ink crest (visible even along camera Z!)
        const float WallPuddleHalfWidth = 0.52f;
        const float WallGroundLift = 0.09f;
        const float EraserGroundLift = 0.11f;

        struct DenseSample
        {
            public Vector3 WorldPos;
            public Vector3 Perp;
            public float Arc;
            public float Age01;
            public float Fade01;
            public float EndTaper;
        }

        static Material sharedWallMat;
        static Material sharedWallOccludedMat;
        static Material sharedEraserMat;
        static Material sharedEraserOccludedMat;
        static Material sharedOverlayMat;
        static bool reloadHooked;

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedWallMat);
            ViewRuntimeUtils.DestroySafe(ref sharedWallOccludedMat);
            ViewRuntimeUtils.DestroySafe(ref sharedEraserMat);
            ViewRuntimeUtils.DestroySafe(ref sharedEraserOccludedMat);
            ViewRuntimeUtils.DestroySafe(ref sharedOverlayMat);
        }

        readonly Mesh wallMesh;
        readonly Mesh eraserMesh;
        readonly Mesh overlayMesh;

        readonly List<Vector3> verts = new List<Vector3>(2048);
        readonly List<Vector2> uvs = new List<Vector2>(2048);
        readonly List<Color> cols = new List<Color>(2048);
        readonly List<int> tris = new List<int>(4096);

        readonly List<Vector3> ovVerts = new List<Vector3>(512);
        readonly List<Color> ovCols = new List<Color>(512);
        readonly List<int> ovTris = new List<int>(1024);

        readonly List<int> strokeIndices = new List<int>(32);
        readonly List<int> chainIndices = new List<int>(32);
        readonly List<DenseSample> samples = new List<DenseSample>(128);
        readonly List<float> rawHeights = new List<float>(128);
        readonly HashSet<long> visitedStrokes = new HashSet<long>();
        readonly MaterialPropertyBlock wallProps = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock eraserProps = new MaterialPropertyBlock();

        bool hasWallGeometry;
        bool hasEraserGeometry;

        public RohanStoryVfx()
        {
            wallMesh = new Mesh { name = "RohanStoryInkWalls", hideFlags = HideFlags.HideAndDontSave };
            wallMesh.MarkDynamic();
            eraserMesh = new Mesh { name = "RohanStoryEraserPaths", hideFlags = HideFlags.HideAndDontSave };
            eraserMesh.MarkDynamic();
            overlayMesh = new Mesh { name = "RohanStoryDrawOverlay", hideFlags = HideFlags.HideAndDontSave };
            overlayMesh.MarkDynamic();
        }

        public void Dispose()
        {
            ViewRuntimeUtils.DestroySafe(wallMesh);
            ViewRuntimeUtils.DestroySafe(eraserMesh);
            ViewRuntimeUtils.DestroySafe(overlayMesh);
        }

        static bool EnsureMaterials()
        {
            HookReload();
            if (sharedWallMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader("Vfx/RohanInkWallRef", "Fbt/RohanInkWall", fallbackShaderName: null);
                if (sh != null)
                {
                    sharedWallMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    sharedWallMat.SetFloat(PropZTest, (float)CompareFunction.LessEqual);
                    sharedWallMat.SetFloat(PropStencilComp, (float)CompareFunction.Always);
                    sharedWallMat.SetFloat(PropThroughWallAlpha, 1.0f);

                    sharedWallOccludedMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    sharedWallOccludedMat.SetFloat(PropZTest, (float)CompareFunction.Greater);
                    sharedWallOccludedMat.SetFloat(PropStencilComp, (float)CompareFunction.NotEqual);
                    sharedWallOccludedMat.SetFloat(PropThroughWallAlpha, 0.46f);
                }
            }
            if (sharedEraserMat == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader("Vfx/RohanEraserPathRef", "Fbt/RohanEraserPath", fallbackShaderName: null);
                if (sh != null)
                {
                    sharedEraserMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    sharedEraserMat.SetFloat(PropZTest, (float)CompareFunction.LessEqual);
                    sharedEraserMat.SetFloat(PropStencilComp, (float)CompareFunction.NotEqual);
                    sharedEraserMat.SetFloat(PropThroughWallAlpha, 1.0f);

                    sharedEraserOccludedMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    sharedEraserOccludedMat.SetFloat(PropZTest, (float)CompareFunction.Greater);
                    sharedEraserOccludedMat.SetFloat(PropStencilComp, (float)CompareFunction.NotEqual);
                    sharedEraserOccludedMat.SetFloat(PropThroughWallAlpha, 0.68f);
                }
            }
            if (sharedOverlayMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    sharedOverlayMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    sharedOverlayMat.SetColor(PropColor, Color.white);
                }
            }
            return sharedWallMat != null && sharedEraserMat != null;
        }

        public void Render(UnitViews owner, Unit rohan, RohanStoryAbility story, bool isFriendly, bool isLocalOwner)
        {
            if (story == null || !EnsureMaterials()) return;

            var segs = story.Segments;
            float phase = Time.time;

            if (segs.Count > 0)
            {
                BuildWallMesh(segs);
                BuildEraserMesh(segs, isFriendly);

                if (hasEraserGeometry || hasWallGeometry)
                    owner?.RequestHeroStencilMask();

                float ignoreFow = isFriendly ? 1f : 0f;

                if (hasEraserGeometry)
                {
                    eraserProps.SetFloat(PropTimePhase, phase);
                    eraserProps.SetFloat(PropIgnoreFow, ignoreFow);
                    eraserProps.SetColor(PropAccentColor, isFriendly ? AllyEraserAccent : EnemyEraserAccent);
                    var rp = new RenderParams(sharedEraserMat)
                    {
                        matProps = eraserProps,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = false,
                    };
                    Graphics.RenderMesh(rp, eraserMesh, 0, Matrix4x4.identity);
                    if (isFriendly && sharedEraserOccludedMat != null)
                    {
                        var rpOcc = new RenderParams(sharedEraserOccludedMat)
                        {
                            matProps = eraserProps,
                            shadowCastingMode = ShadowCastingMode.Off,
                            receiveShadows = false,
                        };
                        Graphics.RenderMesh(rpOcc, eraserMesh, 0, Matrix4x4.identity);
                    }
                }

                if (hasWallGeometry)
                {
                    wallProps.SetFloat(PropTimePhase, phase);
                    wallProps.SetFloat(PropIgnoreFow, ignoreFow);
                    wallProps.SetColor(PropEdgeColor, isFriendly ? AllyInkEdge : EnemyInkEdge);
                    var rp = new RenderParams(sharedWallMat)
                    {
                        matProps = wallProps,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = false,
                    };
                    Graphics.RenderMesh(rp, wallMesh, 0, Matrix4x4.identity);
                    if (isFriendly && sharedWallOccludedMat != null)
                    {
                        var rpOcc = new RenderParams(sharedWallOccludedMat)
                        {
                            matProps = wallProps,
                            shadowCastingMode = ShadowCastingMode.Off,
                            receiveShadows = false,
                        };
                        Graphics.RenderMesh(rpOcc, wallMesh, 0, Matrix4x4.identity);
                    }
                }
            }

            if (isLocalOwner && rohan != null && rohan.IsAlive && RohanTalents.HasWriteStory(rohan))
                RenderDrawingModeOverlay(owner, rohan, story);
        }

        void ResampleStroke(IReadOnlyList<RohanStorySegment> segs, List<int> indices, float fadeOutWindow, bool smoothHighground)
        {
            samples.Clear();
            int segCount = indices.Count;
            if (segCount == 0) return;

            float runningArc = 0f;
            Vector3 prevWp = default;
            bool hasPrev = false;

            for (int s = 0; s < segCount; s++)
            {
                var seg = segs[indices[s]];
                var a = seg.A;
                var b = seg.B;
                float segLenSim = System.Numerics.Vector2.Distance(a, b);
                int subSteps = Mathf.Max(1, Mathf.CeilToInt(segLenSim / ResampleStepSim));

                float elapsed = Mathf.Max(0f, seg.MaxDuration - seg.Remaining);
                float age01 = Mathf.Clamp01(elapsed / 0.14f);
                float fade01 = Mathf.Min(Mathf.Clamp01(elapsed / 0.08f + 0.15f), Mathf.Clamp01(seg.Remaining / fadeOutWindow));

                int startK = s == 0 ? 0 : 1;
                for (int k = startK; k <= subSteps; k++)
                {
                    float u = k / (float)subSteps;
                    var simPt = System.Numerics.Vector2.Lerp(a, b, u);
                    Vector3 wp = WorldScale.ToWorld(simPt);

                    if (hasPrev)
                    {
                        float dx = wp.x - prevWp.x;
                        float dz = wp.z - prevWp.z;
                        float dy = wp.y - prevWp.y;
                        runningArc += Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                    }

                    samples.Add(new DenseSample
                    {
                        WorldPos = wp,
                        Arc = runningArc,
                        Age01 = age01,
                        Fade01 = fade01,
                    });
                    prevWp = wp;
                    hasPrev = true;
                }
            }

            int n = samples.Count;
            if (n < 2) return;

            // Smooth steep highground cliff transitions across 2 neighbors so eraser corridors form a clean continuous ramp up cliffs
            if (smoothHighground && n >= 3)
            {
                rawHeights.Clear();
                for (int i = 0; i < n; i++) rawHeights.Add(samples[i].WorldPos.y);
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 1; i < n - 1; i++)
                    {
                        float avg = (rawHeights[i - 1] + rawHeights[i] * 2f + rawHeights[i + 1]) * 0.25f;
                        // Keep at or above the actual ground so the ramp lifts over the retaining wall lip rather than sinking under it
                        float y = Mathf.Max(rawHeights[i], avg);
                        var cur = samples[i];
                        cur.WorldPos.y = y;
                        samples[i] = cur;
                    }
                    for (int i = 0; i < n; i++) rawHeights[i] = samples[i].WorldPos.y;
                }
            }

            float totalArc = Mathf.Max(0.01f, samples[n - 1].Arc);
            for (int i = 0; i < n; i++)
            {
                var cur = samples[i];
                Vector3 tan;
                if (i == 0) tan = samples[1].WorldPos - cur.WorldPos;
                else if (i == n - 1) tan = cur.WorldPos - samples[i - 1].WorldPos;
                else tan = samples[i + 1].WorldPos - samples[i - 1].WorldPos;
                tan.y = 0f;
                if (tan.sqrMagnitude < 1e-6f) tan = Vector3.forward;
                else tan.Normalize();
                cur.Perp = new Vector3(-tan.z, 0f, tan.x);

                float uArc = cur.Arc / totalArc;
                cur.EndTaper = totalArc < 0.35f
                    ? 1f
                    : Mathf.Clamp01(Mathf.Min(uArc, 1f - uArc) * 8.5f + 0.30f);
                samples[i] = cur;
            }
        }

        void BuildWallMesh(IReadOnlyList<RohanStorySegment> segs)
        {
            verts.Clear();
            uvs.Clear();
            cols.Clear();
            tris.Clear();
            visitedStrokes.Clear();

            for (int i = 0; i < segs.Count; i++)
            {
                if (segs[i].Kind != RohanStoryStrokeKind.Wall || segs[i].Remaining <= 1e-4f) continue;
                long key = ((long)segs[i].StrokeId << 1) | 0L;
                if (!visitedStrokes.Add(key)) continue;

                strokeIndices.Clear();
                for (int j = i; j < segs.Count; j++)
                    if (segs[j].Kind == RohanStoryStrokeKind.Wall && segs[j].StrokeId == segs[i].StrokeId && segs[j].Remaining > 1e-4f)
                        strokeIndices.Add(j);

                // Drop the perpendicular initial click dab once a stroke has real drag segments so the start never kinks.
                int startIdx = HasLeadingClickDab(segs, strokeIndices) ? 1 : 0;
                int cursor = startIdx;
                while (cursor < strokeIndices.Count)
                {
                    int chainEnd = CollectContiguousChain(segs, strokeIndices, cursor, chainIndices);
                    cursor = chainEnd;
                    ResampleStroke(segs, chainIndices, fadeOutWindow: 0.85f, smoothHighground: false);
                    if (samples.Count < 2) continue;

                    // Sculpted 3D volumetric Sumi-E ink wall:
                    // 1. Left & right tapered side faces (width 0.52 m at base -> 0.28 m at crest)
                    // 2. Sculpted top ink crest ribbon (bold silhouette even when drawn straight along camera Z!)
                    // 3. Organic ground ink splatter puddle
                    AppendVolumetricWallBody();
                    AppendWallGroundPuddle();
                }
            }

            hasWallGeometry = tris.Count > 0;
            if (!hasWallGeometry) return;

            wallMesh.Clear();
            wallMesh.SetVertices(verts);
            wallMesh.SetUVs(0, uvs);
            wallMesh.SetColors(cols);
            wallMesh.SetTriangles(tris, 0);
            wallMesh.RecalculateBounds();
        }

        void AppendVolumetricWallBody()
        {
            int n = samples.Count;

            // Left side face (-base -> -top), Right side face (+base -> +top), and Top crest ribbon (-top -> +top)
            int leftBase = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                float riseH = WallHeightMeters * Mathf.Lerp(0.28f, 1f, s.Age01);
                float hWave = riseH * (0.86f + 0.14f * Mathf.Sin(s.Arc * 2.7f));
                Vector3 bot = s.WorldPos - s.Perp * WallBaseHalfWidth;
                Vector3 top = s.WorldPos - s.Perp * WallTopHalfWidth;
                float gy = WorldScale.GroundY(bot.x, bot.z);
                bot.y = gy - 0.10f;
                top.y = gy + hWave;
                Color c = new Color(s.EndTaper, s.Age01, s.Fade01, 0f);

                verts.Add(bot); uvs.Add(new Vector2(s.Arc, 0f)); cols.Add(c);
                verts.Add(top); uvs.Add(new Vector2(s.Arc, 1f)); cols.Add(c);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int v0 = leftBase + i * 2;
                tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
                tris.Add(v0 + 2); tris.Add(v0 + 1); tris.Add(v0 + 3);
            }

            int rightBase = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                float riseH = WallHeightMeters * Mathf.Lerp(0.28f, 1f, s.Age01);
                float hWave = riseH * (0.86f + 0.14f * Mathf.Sin(s.Arc * 2.7f + 0.9f));
                Vector3 bot = s.WorldPos + s.Perp * WallBaseHalfWidth;
                Vector3 top = s.WorldPos + s.Perp * WallTopHalfWidth;
                float gy = WorldScale.GroundY(bot.x, bot.z);
                bot.y = gy - 0.10f;
                top.y = gy + hWave;
                Color c = new Color(s.EndTaper, s.Age01, s.Fade01, 0f);

                verts.Add(bot); uvs.Add(new Vector2(s.Arc + 1.4f, 0f)); cols.Add(c);
                verts.Add(top); uvs.Add(new Vector2(s.Arc + 1.4f, 1f)); cols.Add(c);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int v0 = rightBase + i * 2;
                tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 1);
                tris.Add(v0 + 1); tris.Add(v0 + 2); tris.Add(v0 + 3);
            }

            // Sculpted top crest cap (part = 0.5f) so from overhead MOBA camera the wall has bold solid ink volume!
            int topBase = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                float riseH = WallHeightMeters * Mathf.Lerp(0.28f, 1f, s.Age01);
                float hWave = riseH * (0.76f + 0.10f * Mathf.Sin(s.Arc * 2.7f));
                Vector3 tl = s.WorldPos - s.Perp * (WallTopHalfWidth * 1.15f);
                Vector3 tr = s.WorldPos + s.Perp * (WallTopHalfWidth * 1.15f);
                float gy = s.WorldPos.y;
                tl.y = gy + hWave;
                tr.y = gy + hWave;
                Color c = new Color(s.EndTaper, s.Age01, s.Fade01, 0.5f);

                verts.Add(tl); uvs.Add(new Vector2(s.Arc, 0f)); cols.Add(c);
                verts.Add(tr); uvs.Add(new Vector2(s.Arc, 1f)); cols.Add(c);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int v0 = topBase + i * 2;
                tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 1);
                tris.Add(v0 + 1); tris.Add(v0 + 2); tris.Add(v0 + 3);
            }
        }

        void AppendWallGroundPuddle()
        {
            int n = samples.Count;
            int baseVert = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                Vector3 side = s.Perp * WallPuddleHalfWidth;
                Vector3 l = s.WorldPos - side;
                Vector3 m = s.WorldPos;
                Vector3 r = s.WorldPos + side;
                l.y = WorldScale.GroundY(l.x, l.z) + WallGroundLift;
                m.y = s.WorldPos.y + WallGroundLift + 0.01f;
                r.y = WorldScale.GroundY(r.x, r.z) + WallGroundLift;
                Color c = new Color(s.EndTaper, s.Age01, s.Fade01, 1f);

                verts.Add(l); uvs.Add(new Vector2(s.Arc, 0f)); cols.Add(c);
                verts.Add(m); uvs.Add(new Vector2(s.Arc, 0.5f)); cols.Add(c);
                verts.Add(r); uvs.Add(new Vector2(s.Arc, 1f)); cols.Add(c);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int v0 = baseVert + i * 3;
                tris.Add(v0); tris.Add(v0 + 3); tris.Add(v0 + 1);
                tris.Add(v0 + 1); tris.Add(v0 + 3); tris.Add(v0 + 4);
                tris.Add(v0 + 1); tris.Add(v0 + 4); tris.Add(v0 + 2);
                tris.Add(v0 + 2); tris.Add(v0 + 4); tris.Add(v0 + 5);
            }
        }

        void BuildEraserMesh(IReadOnlyList<RohanStorySegment> segs, bool isFriendly)
        {
            verts.Clear();
            uvs.Clear();
            cols.Clear();
            tris.Clear();
            visitedStrokes.Clear();

            for (int i = 0; i < segs.Count; i++)
            {
                if (segs[i].Kind != RohanStoryStrokeKind.Eraser || segs[i].Remaining <= 1e-4f) continue;
                long key = ((long)segs[i].StrokeId << 1) | 1L;
                if (!visitedStrokes.Add(key)) continue;

                strokeIndices.Clear();
                for (int j = i; j < segs.Count; j++)
                    if (segs[j].Kind == RohanStoryStrokeKind.Eraser && segs[j].StrokeId == segs[i].StrokeId && segs[j].Remaining > 1e-4f)
                        strokeIndices.Add(j);

                int startIdx = HasLeadingClickDab(segs, strokeIndices) ? 1 : 0;
                int cursor = startIdx;
                while (cursor < strokeIndices.Count)
                {
                    int chainEnd = CollectContiguousChain(segs, strokeIndices, cursor, chainIndices);
                    cursor = chainEnd;
                    ResampleStroke(segs, chainIndices, fadeOutWindow: 1.0f, smoothHighground: true);
                    if (samples.Count < 2) continue;

                    AppendEraserRibbon(isFriendly);
                }
            }

            hasEraserGeometry = tris.Count > 0;
            if (!hasEraserGeometry) return;

            eraserMesh.Clear();
            eraserMesh.SetVertices(verts);
            eraserMesh.SetUVs(0, uvs);
            eraserMesh.SetColors(cols);
            eraserMesh.SetTriangles(tris, 0);
            eraserMesh.RecalculateBounds();
        }

        static bool HasLeadingClickDab(IReadOnlyList<RohanStorySegment> segs, List<int> indices)
        {
            if (indices.Count < 2) return false;
            var s0 = segs[indices[0]];
            var s1 = segs[indices[1]];
            var mid0 = (s0.A + s0.B) * 0.5f;
            return System.Numerics.Vector2.DistanceSquared(mid0, s1.A) <= 4f * 4f
                && System.Numerics.Vector2.DistanceSquared(s0.A, s0.B) <= 26f * 26f;
        }

        // Splits a stroke into contiguous sub-chains whenever middle segments were erased or breached,
        // so visual geometry never stretches a fake ribbon across an opened gap.
        static int CollectContiguousChain(IReadOnlyList<RohanStorySegment> segs, List<int> indices, int start, List<int> outChain)
        {
            outChain.Clear();
            outChain.Add(indices[start]);
            int next = start + 1;
            const float MaxLinkGapSq = 28f * 28f;
            while (next < indices.Count)
            {
                var prevSeg = segs[indices[next - 1]];
                var curSeg = segs[indices[next]];
                if (System.Numerics.Vector2.DistanceSquared(prevSeg.B, curSeg.A) > MaxLinkGapSq)
                    break;
                outChain.Add(indices[next]);
                next++;
            }
            return next;
        }

        void AppendEraserRibbon(bool isFriendly)
        {
            const int colsAcross = 5;
            int n = samples.Count;
            int baseVert = verts.Count;
            float halfW = (RohanTalents.StoryEraserHalfWidth + 6f) * WorldScale.MetersPerUnit;
            float ownerFlag = isFriendly ? 1f : 0f;

            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                Color col = new Color(s.EndTaper, s.Fade01, ownerFlag, 1f);
                for (int c = 0; c < colsAcross; c++)
                {
                    float v = c / (float)(colsAcross - 1); // 0..1
                    float lateral = (v * 2f - 1f) * halfW;
                    Vector3 p = s.WorldPos + s.Perp * lateral;
                    // Blend smoothed spine height with local terrain height so retaining walls & curbs never pierce the ribbon
                    float localY = WorldScale.GroundY(p.x, p.z);
                    p.y = Mathf.Max(localY, s.WorldPos.y - 0.15f) + EraserGroundLift;
                    verts.Add(p);
                    uvs.Add(new Vector2(s.Arc, v));
                    cols.Add(col);
                }
            }

            for (int i = 0; i < n - 1; i++)
            {
                int row0 = baseVert + i * colsAcross;
                int row1 = baseVert + (i + 1) * colsAcross;
                for (int c = 0; c < colsAcross - 1; c++)
                {
                    tris.Add(row0 + c);
                    tris.Add(row1 + c);
                    tris.Add(row0 + c + 1);

                    tris.Add(row0 + c + 1);
                    tris.Add(row1 + c);
                    tris.Add(row1 + c + 1);
                }
            }
        }

        void RenderDrawingModeOverlay(UnitViews owner, Unit rohan, RohanStoryAbility story)
        {
            var input = owner?.Input;
            if (input == null || !input.IsStoryDrawingActive || sharedOverlayMat == null) return;

            ovVerts.Clear();
            ovCols.Clear();
            ovTris.Clear();

            // Clean thin dashed ink-gold canvas boundary around Rohan (readable on every surface, zero neon glare)
            Vector3 rohanWorld = WorldScale.ToWorld(rohan.Position);
            float canvasMeters = story.DrawCanvasRadius * WorldScale.MetersPerUnit;
            AppendDashedGroundRing(rohanWorld, canvasMeters - 0.055f, canvasMeters + 0.055f, dashCount: 56,
                new Color(0.96f, 0.85f, 0.45f, 0.58f));

            bool eraserMode = input.ActiveStoryBrush == 2;
            if (input.HasStoryCursorPos)
            {
                var simCursor = input.StoryCursorSimPos;
                var delta = simCursor - rohan.Position;
                float maxR = story.DrawCanvasRadius;
                float dSq = delta.LengthSquared();
                if (dSq > maxR * maxR)
                    simCursor = rohan.Position + delta / Mathf.Sqrt(dSq) * maxR;

                Vector3 cursorWorld = WorldScale.ToWorld(simCursor);
                float brushRadiusMeters = (eraserMode ? story.EraserHalfWidth : story.WallHalfWidth * 1.25f) * WorldScale.MetersPerUnit;
                float inkFrac = story.MaxInk > 1e-4f ? Mathf.Clamp01(story.CurrentInk / story.MaxInk) : 0f;

                // Bold ink outer outline + inner brush ring
                AppendGroundArc(cursorWorld, brushRadiusMeters * 0.86f, brushRadiusMeters + 0.04f, 0f, Mathf.PI * 2f, 36,
                    new Color(0.04f, 0.04f, 0.05f, 0.85f));
                AppendGroundArc(cursorWorld, brushRadiusMeters * 0.90f, brushRadiusMeters, 0f, Mathf.PI * 2f, 36,
                    eraserMode ? new Color(0.98f, 0.95f, 0.88f, 0.95f) : new Color(0.96f, 0.82f, 0.36f, 0.95f));

                if (inkFrac > 0.01f)
                {
                    float gaugeInner = brushRadiusMeters + 0.09f;
                    float gaugeOuter = gaugeInner + 0.085f;
                    Color gaugeCol = inkFrac > 0.25f
                        ? new Color(0.96f, 0.82f, 0.34f, 0.92f)
                        : new Color(0.96f, 0.28f, 0.22f, 0.95f);
                    AppendGroundArc(cursorWorld, gaugeInner, gaugeOuter, -Mathf.PI * 0.5f, -Mathf.PI * 0.5f + Mathf.PI * 2f * inkFrac,
                        Mathf.Max(6, Mathf.CeilToInt(32 * inkFrac)), gaugeCol);
                }
            }

            if (ovTris.Count == 0) return;

            overlayMesh.Clear();
            overlayMesh.SetVertices(ovVerts);
            overlayMesh.SetColors(ovCols);
            overlayMesh.SetTriangles(ovTris, 0);
            overlayMesh.RecalculateBounds();

            var rp = new RenderParams(sharedOverlayMat)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMesh(rp, overlayMesh, 0, Matrix4x4.identity);
        }

        void AppendDashedGroundRing(Vector3 center, float innerR, float outerR, int dashCount, Color col)
        {
            float step = Mathf.PI * 2f / dashCount;
            float dashSpan = step * 0.54f;
            for (int d = 0; d < dashCount; d++)
            {
                float a0 = d * step;
                AppendGroundArc(center, innerR, outerR, a0, a0 + dashSpan, 2, col);
            }
        }

        void AppendGroundArc(Vector3 center, float innerR, float outerR, float startRad, float endRad, int steps, Color col)
        {
            int baseV = ovVerts.Count;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float ang = Mathf.Lerp(startRad, endRad, u);
                float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                Vector3 pi = new Vector3(center.x + c * innerR, 0f, center.z + s * innerR);
                Vector3 po = new Vector3(center.x + c * outerR, 0f, center.z + s * outerR);
                pi.y = WorldScale.GroundY(pi.x, pi.z) + 0.12f;
                po.y = WorldScale.GroundY(po.x, po.z) + 0.12f;
                ovVerts.Add(pi); ovCols.Add(col);
                ovVerts.Add(po); ovCols.Add(col);
            }
            for (int i = 0; i < steps; i++)
            {
                int v0 = baseV + i * 2;
                ovTris.Add(v0); ovTris.Add(v0 + 2); ovTris.Add(v0 + 1);
                ovTris.Add(v0 + 1); ovTris.Add(v0 + 2); ovTris.Add(v0 + 3);
            }
        }
    }
}
