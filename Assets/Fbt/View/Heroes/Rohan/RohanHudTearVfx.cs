using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Heaven's Door torn-HUD-button VFX ("дырка на бумаге вместо скилла"):
    ///   - Procedurally generates ultra-crisp torn-paper hole textures (jagged multi-layer cream paper fibers,
    ///     recessed dark halftone manga cavity, curled corner flaps casting drop shadows, torn-off ink stubs,
    ///     and optional emerald-gold Heaven's Door seal rim).
    ///   - Provides a live UI Toolkit overlay helper (AttachTornSlotOverlay) ready for HeroPanel ability slots.
    ///   - Provides a mid-rip curling-page compositor so we can animate a skill button literally tearing off
    ///     the HUD like a manga page!
    /// </summary>
    public static class RohanHudTearVfx
    {
        static Texture2D cachedHoleTex;
        static Texture2D cachedFlyerFrameTex;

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
            cachedHoleTex = BuildTornHoleTexture(size, seed);
            return cachedHoleTex;
        }

        public static Texture2D GetOrCreateTornFlyerFrameTexture(int size = 256, float seed = 13.7f)
        {
            if (cachedFlyerFrameTex != null && cachedFlyerFrameTex.width == size) return cachedFlyerFrameTex;
            cachedFlyerFrameTex = BuildTornFlyerFrameTexture(size, seed);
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

        /// <summary>
        /// Attaches a reusable UI Toolkit torn-paper hole overlay onto any HUD ability slot element
        /// (ready to drop into HeroPanel when Rohan's skill-lock mechanic is wired).
        /// </summary>
        public static VisualElement AttachTornSlotOverlay(VisualElement slotImageElement, string sealTimerText = "")
        {
            var overlay = new VisualElement { name = "rohan-torn-slot-overlay" };
            overlay.pickingMode = PickingMode.Ignore;
            overlay.style.position = Position.Absolute;
            overlay.style.left = -2;
            overlay.style.right = -2;
            overlay.style.top = -2;
            overlay.style.bottom = -2;
            overlay.style.backgroundImage = new StyleBackground(GetOrCreateTornHoleTexture());
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;

            if (!string.IsNullOrEmpty(sealTimerText))
            {
                var lbl = new Label(sealTimerText);
                lbl.pickingMode = PickingMode.Ignore;
                lbl.style.color = new Color(0.56f, 0.98f, 0.74f, 1f);
                lbl.style.fontSize = 15;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                overlay.Add(lbl);
            }

            slotImageElement.Add(overlay);
            return overlay;
        }

        /// <summary>
        /// Renders a crisp 2D torn-slot icon composite (for showcase &amp; live preview):
        ///   - ripProgress 0.0: intact HUD skill slot
        ///   - ripProgress 0.45: MID-RIP! Skill icon curling/peeling off like a manga page, revealing torn paper hole underneath + glowing emerald-gold tear line + flying scraps!
        ///   - ripProgress 1.0: AFTERMATH! Jagged torn-paper hole in the HUD slot where the skill used to be!
        /// </summary>
        public static void CompositeTornSlotOnto(Texture2D canvas, int slotX, int slotY, int slotSize,
            Texture2D skillIcon, Texture2D mangaBackTex, float ripProgress01, float seed = 7.31f,
            bool drawGoldBorder = true)
        {
            int cw = canvas.width;
            int ch = canvas.height;
            int pad = Mathf.RoundToInt(slotSize * 0.55f); // extra margin for peeling page curl & flying paper scraps!

            for (int dy = -pad; dy < slotSize + pad; dy++)
            {
                int py = slotY + dy;
                if (py < 0 || py >= ch) continue;
                float v = (dy + 0.5f) / slotSize;

                for (int dx = -pad; dx < slotSize + pad; dx++)
                {
                    int px = slotX + dx;
                    if (px < 0 || px >= cw) continue;
                    float u = (dx + 0.5f) / slotSize;

                    bool insideSlot = u >= 0f && u <= 1f && v >= 0f && v <= 1f;
                    Color dst = canvas.GetPixel(px, py);

                    // 1. Base slot content: surviving skill icon underneath + torn-paper hole overlay!
                    if (insideSlot)
                    {
                        Color iconCol = skillIcon != null
                            ? skillIcon.GetPixelBilinear(u, v)
                            : new Color(0.22f, 0.26f, 0.34f, 1f);
                        // Crisp FBT slot border (gold bevel)
                        if (drawGoldBorder)
                        {
                            float bd = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                            if (bd < 0.032f) iconCol = new Color(0.80f, 0.65f, 0.34f, 1f);
                            else if (bd < 0.052f) iconCol = Color.Lerp(iconCol, new Color(0.06f, 0.07f, 0.11f, 1f), 0.75f);
                        }

                        // Always draw the surviving skill icon first so ragged torn icon corners cling around the paper hole!
                        if (ripProgress01 <= 0.01f)
                        {
                            dst = AlphaBlend(dst, iconCol);
                        }
                        else
                        {
                            Color holeCol = EvalTornHolePixel(u, v, seed);
                            // During mid-rip, diagonal rip line sweeps from top-right (u+v=1.8) down-left
                            float diag = u * 0.78f + v * 0.78f;
                            float jagLine = 0.075f * (Noise1D((u - v) * 14f + seed) - 0.5f)
                                          + 0.025f * (Noise1D((u - v) * 34f + seed * 2.1f) - 0.5f);
                            float tearEdge = Mathf.Lerp(1.55f, -0.20f, ripProgress01) + jagLine;

                            if (ripProgress01 >= 0.95f)
                            {
                                // Aftermath: darkened surviving torn corners of skill icon + jagged paper hole punched right through!
                                Color remnant = new Color(iconCol.r * 0.76f, iconCol.g * 0.76f, iconCol.b * 0.78f, 1f);
                                dst = AlphaBlend(dst, remnant);
                                dst = AlphaBlend(dst, holeCol);
                            }
                            else if (diag > tearEdge)
                            {
                                // Already ripped open (upper-right): show dark torn cavity + bright white paper fibers!
                                Color remnant = new Color(iconCol.r * 0.76f, iconCol.g * 0.76f, iconCol.b * 0.78f, 1f);
                                dst = AlphaBlend(dst, remnant);
                                dst = AlphaBlend(dst, holeCol);
                                // Bright cream fibrous edge right along the fresh diagonal tear line!
                                float lipDist = diag - tearEdge;
                                if (lipDist < 0.065f)
                                {
                                    float lipT = 1f - lipDist / 0.065f;
                                    dst = AlphaBlend(dst, new Color(0.97f, 0.94f, 0.87f, lipT * 0.92f));
                                }
                            }
                            else
                            {
                                // Still-attached bottom-left half of skill icon (with soft paper-lift shadow near tear line)
                                float nearTear = Mathf.Clamp01((tearEdge - diag) * 7.5f);
                                iconCol.r *= Mathf.Lerp(0.68f, 1f, nearTear);
                                iconCol.g *= Mathf.Lerp(0.68f, 1f, nearTear);
                                iconCol.b *= Mathf.Lerp(0.68f, 1f, nearTear);
                                dst = AlphaBlend(dst, iconCol);
                            }

                            // Crisp emerald-gold Heaven's Door perforation energy spark right along the active rip!
                            if (ripProgress01 > 0.05f && ripProgress01 < 0.92f)
                            {
                                float lineGlow = Mathf.Exp(-Mathf.Pow((diag - tearEdge) * 32f, 2f));
                                if (lineGlow > 0.02f)
                                {
                                    dst.r = Mathf.Clamp01(dst.r + lineGlow * 0.45f);
                                    dst.g = Mathf.Clamp01(dst.g + lineGlow * 0.95f);
                                    dst.b = Mathf.Clamp01(dst.b + lineGlow * 0.52f);
                                }
                            }
                        }
                    }

                    // 2. Mid-rip detached/peeling manga-backed page piece lifting UP-RIGHT away from the newly opened hole!
                    if (ripProgress01 > 0.08f && ripProgress01 < 0.90f)
                    {
                        // Offset the torn-off upper-right chunk upward-right so the dark ripped hole underneath is clearly visible!
                        float lift = Mathf.Lerp(0.06f, 0.34f, ripProgress01);
                        float rot = -0.26f * ripProgress01; // slight curling twist as Rohan pulls it off!
                        float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
                        float lx = u - 0.5f - lift * 0.95f;
                        float ly = v - 0.5f - lift * 0.82f;
                        float su = lx * cr - ly * sr + 0.5f;
                        float sv = lx * sr + ly * cr + 0.5f;

                        if (su >= 0f && su <= 1f && sv >= 0f && sv <= 1f)
                        {
                            float sDiag = su * 0.78f + sv * 0.78f;
                            float sJag = 0.075f * (Noise1D((su - sv) * 14f + seed) - 0.5f)
                                       + 0.025f * (Noise1D((su - sv) * 34f + seed * 2.1f) - 0.5f);
                            float peelLine = Mathf.Lerp(1.55f, -0.20f, ripProgress01) + sJag;

                            if (sDiag > peelLine)
                            {
                                // Backside of the peeled-off skill button is a cream manga page with crisp ink lines!
                                Color back = mangaBackTex != null
                                    ? mangaBackTex.GetPixelBilinear(1f - su, sv)
                                    : new Color(0.95f, 0.93f, 0.87f, 1f);
                                float distFromTear = sDiag - peelLine;
                                // Realistic curled paper highlight near the torn edge & gentle warm shading toward the lifted corner
                                float cyl = 0.86f + 0.20f * Mathf.Sin(Mathf.Clamp01(distFromTear / 0.55f) * Mathf.PI);
                                Color paperBack = new Color(
                                    Mathf.Clamp01(back.r * 0.98f * cyl),
                                    Mathf.Clamp01(back.g * 0.96f * cyl),
                                    Mathf.Clamp01(back.b * 0.90f * cyl),
                                    1f);
                                // Bright white fibrous tear lip along the jagged bottom-left cut of the lifted piece!
                                if (distFromTear < 0.055f)
                                {
                                    float f = 1f - distFromTear / 0.055f;
                                    paperBack = Color.Lerp(paperBack, new Color(1.0f, 0.98f, 0.92f, 1f), f * 0.88f);
                                }
                                // Crisp dark ink border on the untorn outer edges of the ripped piece
                                float edge = Mathf.Min(1f - su, 1f - sv);
                                if (edge < 0.032f) paperBack = Color.Lerp(paperBack, new Color(0.08f, 0.08f, 0.10f, 1f), 0.78f);
                                dst = AlphaBlend(dst, paperBack);
                            }
                            else if (peelLine - sDiag < 0.075f)
                            {
                                // Soft cast shadow directly beneath the lifted torn page onto the HUD hole!
                                float sh = (1f - (peelLine - sDiag) / 0.075f) * 0.42f;
                                dst = AlphaBlend(dst, new Color(0.01f, 0.02f, 0.03f, sh));
                            }
                        }
                    }

                    canvas.SetPixel(px, py, dst);
                }
            }

            // 3. Tiny angular flying torn paper shreds & delicate emerald ink sparks along the active tear gap!
            if (ripProgress01 > 0.12f && ripProgress01 < 0.92f)
            {
                int scrapCount = 12;
                for (int i = 0; i < scrapCount; i++)
                {
                    float r1 = Frac(Mathf.Sin(i * 17.3f + seed) * 43758.5f);
                    float r2 = Frac(Mathf.Sin(i * 31.7f + seed) * 19311.2f);
                    // Scatter right along the diagonal rip corridor
                    float along = Mathf.Lerp(-0.35f, 0.48f, r1);
                    float outDist = slotSize * (0.10f + ripProgress01 * (0.28f + r2 * 0.36f));
                    int sx = slotX + Mathf.RoundToInt(slotSize * (0.52f + along * 0.75f) + outDist * 0.75f);
                    int sy = slotY + Mathf.RoundToInt(slotSize * (0.52f - along * 0.75f) + outDist * 0.75f);
                    bool isInk = (i % 4 == 3);
                    int sw = Mathf.Max(2, Mathf.RoundToInt(slotSize * (isInk ? 0.028f : 0.068f) * (0.65f + 0.55f * r2)));
                    int sh = Mathf.Max(1, Mathf.RoundToInt(sw * (isInk ? 1.0f : 0.45f)));
                    Color col = isInk
                        ? new Color(0.38f, 0.98f, 0.66f, 0.90f)
                        : new Color(0.97f, 0.94f, 0.87f, 0.96f);
                    DrawRotatedScrap(canvas, sx, sy, sw, sh, (r1 - 0.5f) * 3.1f, col, isInk);
                }
            }
        }

        static void DrawRotatedScrap(Texture2D tex, int cx, int cy, int hw, int hh, float rad, Color col, bool round)
        {
            float ca = Mathf.Cos(rad), sa = Mathf.Sin(rad);
            int radPx = Mathf.Max(hw, hh) + 2;
            for (int dy = -radPx; dy <= radPx; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= tex.height) continue;
                for (int dx = -radPx; dx <= radPx; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= tex.width) continue;
                    float lx = dx * ca + dy * sa;
                    float ly = -dx * sa + dy * ca;
                    bool hit = round
                        ? (lx * lx + ly * ly) <= hw * hw
                        : (Mathf.Abs(lx) <= hw && Mathf.Abs(ly) <= hh);
                    if (!hit) continue;
                    Color cur = tex.GetPixel(px, py);
                    tex.SetPixel(px, py, AlphaBlend(cur, col));
                }
            }
        }

        static Color AlphaBlend(Color dst, Color src)
        {
            float a = Mathf.Clamp01(src.a);
            return new Color(
                dst.r * (1f - a) + src.r * a,
                dst.g * (1f - a) + src.g * a,
                dst.b * (1f - a) + src.b * a,
                1f);
        }

        static float Hash11(float p)
        {
            p = Frac(p * 0.1031f);
            p *= p + 33.33f;
            p *= p + p;
            return Frac(p);
        }

        static float Noise1D(float x)
        {
            float i = Mathf.Floor(x);
            float f = x - i;
            float u = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash11(i), Hash11(i + 1f), u);
        }

        static float Frac(float x) => x - Mathf.Floor(x);
    }
}
