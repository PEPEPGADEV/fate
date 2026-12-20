using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Heaven's Door torn-HUD-button VFX ("дырка на бумаге вместо скилла"):
    /// procedurally generates crisp torn-paper hole &amp; flyer frame textures (jagged multi-layer cream paper fibers,
    /// recessed dark halftone manga cavity, curled corner flaps casting drop shadows, torn-off ink stubs,
    /// and emerald-gold Heaven's Door seal rim) registered with <see cref="HudChrome"/>.
    /// </summary>
    public static class RohanHudTearVfx
    {
        static Texture2D cachedHoleTex;
        static Texture2D cachedFlyerFrameTex;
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
            ViewRuntimeUtils.DestroySafe(ref cachedHoleTex);
            ViewRuntimeUtils.DestroySafe(ref cachedFlyerFrameTex);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegisterHudProviderRuntime() => RegisterHudProvider();

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterHudProviderEditor() => RegisterHudProvider();
#endif

        static void RegisterHudProvider()
        {
            HudChrome.SlotSealedOverlayTextureProvider = () => GetOrCreateTornHoleTexture();
            HudChrome.SlotSealedFlyerFrameTextureProvider = () => GetOrCreateTornFlyerFrameTexture();
        }

        public static Texture2D GetOrCreateTornHoleTexture(int size = 256, float seed = 7.31f)
        {
            if (cachedHoleTex != null && cachedHoleTex.width == size) return cachedHoleTex;
            HookReload();
            ViewRuntimeUtils.DestroySafe(ref cachedHoleTex);
            cachedHoleTex = BuildTornHoleTexture(size, seed);
            cachedHoleTex.hideFlags = HideFlags.HideAndDontSave;
            return cachedHoleTex;
        }

        public static Texture2D GetOrCreateTornFlyerFrameTexture(int size = 256, float seed = 13.7f)
        {
            if (cachedFlyerFrameTex != null && cachedFlyerFrameTex.width == size) return cachedFlyerFrameTex;
            HookReload();
            ViewRuntimeUtils.DestroySafe(ref cachedFlyerFrameTex);
            cachedFlyerFrameTex = BuildTornFlyerFrameTexture(size, seed);
            cachedFlyerFrameTex.hideFlags = HideFlags.HideAndDontSave;
            return cachedFlyerFrameTex;
        }

        /// <summary>
        /// Builds a jagged torn-paper frame mask overlaid on the flying ripped-off skill card so the torn skill
        /// leaves the HUD bar looking like a freshly ripped manga page with white fibrous edges &amp; emerald glow.
        /// </summary>
        public static Texture2D BuildTornFlyerFrameTexture(int size = 256, float seed = 13.7f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "RohanHudTornFlyerFrame",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float cx = u - 0.5f;
                    float cy = v - 0.5f;
                    float ang = Mathf.Atan2(cy, cx);
                    float jag = 0.065f * (Noise1D(ang * 5.5f + seed) - 0.5f)
                              + 0.042f * (Noise1D(ang * 13.0f + seed * 2.3f) - 0.5f)
                              + 0.022f * (Noise1D(ang * 29.0f + seed * 4.7f) - 0.5f);
                    float ax = Mathf.Abs(cx) * 2f;
                    float ay = Mathf.Abs(cy) * 2f;
                    float sq = Mathf.Pow(Mathf.Pow(ax, 5.0f) + Mathf.Pow(ay, 5.0f), 1f / 5.0f);

                    float innerR = 0.76f + jag;
                    float paperR = innerR + 0.14f;
                    float glowR = paperR + 0.06f;

                    if (sq < innerR)
                    {
                        // Transparent center so the ripped skill icon shows crisply inside the torn page!
                        float rim = Mathf.Exp(-Mathf.Pow((innerR - sq) * 24f, 2f));
                        px[y * size + x] = new Color(0.99f, 0.97f, 0.92f, rim * 0.55f);
                    }
                    else if (sq < paperR)
                    {
                        float t = (sq - innerR) / Mathf.Max(1e-4f, paperR - innerR);
                        float grain = 0.93f + 0.10f * Noise1D(u * 90f + v * 117f + seed);
                        Color c = Color.Lerp(new Color(1.0f * grain, 0.98f * grain, 0.92f * grain, 1f),
                                             new Color(0.90f * grain, 0.87f * grain, 0.79f * grain, 1f), t);
                        if (t > 0.86f) c = Color.Lerp(c, new Color(0.08f, 0.09f, 0.11f, 1f), (t - 0.86f) / 0.14f * 0.85f);
                        px[y * size + x] = c;
                    }
                    else if (sq < glowR)
                    {
                        float t = 1f - (sq - paperR) / Mathf.Max(1e-4f, glowR - paperR);
                        px[y * size + x] = new Color(0.42f, 1.0f, 0.70f, t * t * 0.88f);
                    }
                    else
                    {
                        px[y * size + x] = new Color(0f, 0f, 0f, 0f);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }

        /// <summary>
        /// Builds a bold, 100%-opaque-interior torn-paper hole texture sized for a HUD slot with 6 px bleed
        /// (64x64 visual box over a 52x52 slot):
        ///   - Center: pitch-dark comic halftone cavity with diagonal manga speedlines &amp; emerald tear-edge residue (skill completely gone!).
        ///   - Tear lip: thick dramatic multi-layer jagged cream-white torn manga paper teeth, ink contours &amp; deep 3D cast shadows.
        ///   - Outer bleed: ragged protruding paper stubs extending slightly past the rectangular slot border!
        /// </summary>
        public static Texture2D BuildTornHoleTexture(int size = 256, float seed = 7.31f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "RohanHudTornHole",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size; // 0 bottom, 1 top
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size; // 0 left, 1 right
                    px[y * size + x] = EvalTornHolePixel(u, v, seed);
                }
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }

        /// <summary>
        /// Evaluates one pixel of the torn-paper HUD slot hole in normalized [0..1] UVs (including outer 6px bleed).
        /// </summary>
        public static Color EvalTornHolePixel(float u, float v, float seed)
        {
            float cx = u - 0.5f;
            float cy = v - 0.5f;
            float ang = Mathf.Atan2(cy, cx);

            // Dramatic jagged manga tear silhouette: big sharp triangular fangs + fibrous paper micro-tears!
            float jag = 0f;
            jag += 0.115f * (Noise1D(ang * 3.8f + seed * 1.4f) - 0.5f);
            jag += 0.088f * (Noise1D(ang * 8.6f + seed * 3.1f) - 0.5f);
            jag += 0.052f * (Noise1D(ang * 19.5f + seed * 6.7f) - 0.5f);
            jag += 0.024f * (Noise1D(ang * 44.0f + seed * 12.3f) - 0.5f);
            float microFiber = 0.018f * (Noise1D(ang * 96.0f + seed * 19.7f) - 0.5f);

            // Irregular super-ellipse metric
            float ax = Mathf.Abs(cx) * 2.0f;
            float ay = Mathf.Abs(cy) * 2.0f;
            float sqDist = Mathf.Pow(Mathf.Pow(ax, 3.0f) + Mathf.Pow(ay, 3.0f), 1.0f / 3.0f);

            // Asymmetric dramatic rip notches (like gripping top-right & ripping diagonally downward!)
            float ripBites = 0.13f * Mathf.Exp(-Mathf.Pow((ang - 0.68f) * 2.3f, 2f))
                           + 0.10f * Mathf.Exp(-Mathf.Pow((ang + 2.42f) * 2.5f, 2f))
                           - 0.08f * Mathf.Exp(-Mathf.Pow((ang - 2.25f) * 2.6f, 2f))
                           - 0.07f * Mathf.Exp(-Mathf.Pow((ang + 0.80f) * 2.6f, 2f));

            float holeRadius = 0.62f + jag + ripBites;
            // Thick exposed white inner pulp layer + outer cream manga stub layer protruding cleanly into the 6px bleed!
            float innerPulpRadius = holeRadius + 0.115f + microFiber * 1.8f;
            float outerStubJag = 0.075f * (Noise1D(ang * 7.2f + seed * 5.3f) - 0.5f)
                               + 0.045f * (Noise1D(ang * 18.0f + seed * 9.1f) - 0.5f);
            float outerPaperRadius = Mathf.Min(0.97f, Mathf.Max(0.84f, innerPulpRadius + 0.135f) + outerStubJag);
            float dropShadowRadius = outerPaperRadius + 0.055f;

            // Cast shadow inside the dark hole (offset down-right from top-left light so paper curls feel 3D!)
            float sAx = Mathf.Abs(cx - 0.042f) * 2.0f;
            float sAy = Mathf.Abs(cy + 0.046f) * 2.0f;
            float sqShadow = Mathf.Pow(Mathf.Pow(sAx, 3.0f) + Mathf.Pow(sAy, 3.0f), 1.0f / 3.0f);
            float shadowDist = holeRadius - sqShadow;

            // 1. DEEP OPAQUE TORN-OUT CAVITY (skill icon is 100% gone!)
            if (sqDist < holeRadius)
            {
                Color voidCol = new Color(0.022f, 0.028f, 0.046f, 1.0f);

                // Bold manga halftone Ben-Day dots around cavity rim
                float gx = (u * 20f) % 1f - 0.5f;
                float gy = (v * 20f) % 1f - 0.5f;
                float dotR = Mathf.Sqrt(gx * gx + gy * gy);
                float edgeGrad = Mathf.Clamp01((sqDist / Mathf.Max(0.01f, holeRadius) - 0.25f) / 0.75f);
                if (dotR < 0.28f * edgeGrad)
                    voidCol = Color.Lerp(voidCol, new Color(0.08f, 0.13f, 0.17f, 1f), 0.65f);

                // Subtle diagonal manga speed-scratch lines across the torn void
                float diagStripes = Mathf.Sin((u + v) * 95f + Noise1D((u - v) * 18f + seed) * 3.5f);
                if (diagStripes > 0.88f)
                    voidCol = Color.Lerp(voidCol, new Color(0.09f, 0.17f, 0.15f, 1f), 0.35f);

                // Vivid emerald-gold Heaven's Door residue glow hugging the raw jagged inner tear edge!
                float innerRim = Mathf.Exp(-Mathf.Pow((holeRadius - sqDist) * 15f, 2f));
                voidCol.r = Mathf.Clamp01(voidCol.r + innerRim * 0.12f);
                voidCol.g = Mathf.Clamp01(voidCol.g + innerRim * 0.42f);
                voidCol.b = Mathf.Clamp01(voidCol.b + innerRim * 0.24f);

                // Heavy 3D cast shadow beneath the raised torn paper lip
                float castShade = 1.0f - 0.78f * Mathf.Clamp01(1.0f - shadowDist * 7.2f);
                voidCol.r *= castShade;
                voidCol.g *= castShade;
                voidCol.b *= castShade;
                return voidCol;
            }

            // 2. EXPOSED BRIGHT WHITE TORN PAPER FIBERS / PULP LIP!
            if (sqDist < innerPulpRadius)
            {
                float t = (sqDist - holeRadius) / Mathf.Max(1e-4f, innerPulpRadius - holeRadius);
                float grain = 0.90f + 0.14f * Noise1D(u * 105f + v * 143f + seed);
                Color brightPulp = new Color(1.0f * grain, 0.985f * grain, 0.93f * grain, 1f);
                Color tornCrease = new Color(0.84f * grain, 0.81f * grain, 0.73f * grain, 1f);
                Color c = Color.Lerp(brightPulp, tornCrease, Mathf.SmoothStep(0f, 1f, t));

                // Directional curl lighting
                float bevel = (cx - cy) * 0.20f;
                c.r = Mathf.Clamp01(c.r + bevel);
                c.g = Mathf.Clamp01(c.g + bevel);
                c.b = Mathf.Clamp01(c.b + bevel * 0.92f);

                // Razor-sharp black manga ink contour right along the torn hole edge
                float inkEdge = Mathf.Exp(-Mathf.Pow(t * 11f, 2f));
                c = Color.Lerp(c, new Color(0.08f, 0.08f, 0.10f, 1f), inkEdge * 0.65f);
                return c;
            }

            // 3. OUTER RAGGED MANGA PAPER STUBS (crisp cream comic page remnants + manga ink lines + sharp ink outline!)
            if (sqDist < outerPaperRadius)
            {
                float t = (sqDist - innerPulpRadius) / Mathf.Max(1e-4f, outerPaperRadius - innerPulpRadius);
                float grain = 0.93f + 0.10f * Noise1D(u * 78f + v * 97f + seed);
                Color creamPaper = new Color(0.96f * grain, 0.93f * grain, 0.85f * grain, 1f);
                Color shadedPaper = new Color(0.85f * grain, 0.82f * grain, 0.74f * grain, 1f);
                Color c = Color.Lerp(creamPaper, shadedPaper, Mathf.SmoothStep(0.15f, 0.88f, t));

                // Subtle manga panel ink strokes printed on the surviving torn paper stubs!
                float textStroke = Noise1D(u * 52f + seed) * Noise1D(v * 22f + seed * 1.9f);
                if (textStroke > 0.66f && t > 0.12f && t < 0.82f)
                    c = Color.Lerp(c, new Color(0.10f, 0.10f, 0.12f, 1f), 0.62f);

                // Crisp razor-thin black manga ink outline right at the jagged outer paper silhouette
                float outerInk = Mathf.SmoothStep(0.86f, 0.98f, t);
                c = Color.Lerp(c, new Color(0.06f, 0.07f, 0.09f, 1f), outerInk * 0.90f);
                return c;
            }

            // 4. Crisp outer drop shadow onto the HUD dock behind the protruding torn paper stubs
            if (sqDist < dropShadowRadius)
            {
                float t = 1f - (sqDist - outerPaperRadius) / Mathf.Max(1e-4f, dropShadowRadius - outerPaperRadius);
                return new Color(0.01f, 0.02f, 0.03f, t * t * 0.70f);
            }

            return new Color(0f, 0f, 0f, 0f);
        }

        static float Hash11(float p)
        {
            p = ViewRuntimeUtils.Frac(p * 0.1031f);
            p *= p + 33.33f;
            p *= p + p;
            return ViewRuntimeUtils.Frac(p);
        }

        static float Noise1D(float x)
        {
            float i = Mathf.Floor(x);
            float f = x - i;
            float u = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash11(i), Hash11(i + 1f), u);
        }
    }
}
