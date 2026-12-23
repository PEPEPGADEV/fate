using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic Tsukihime route-unlock title banner mounted inside <see cref="LocalIllusionOverlay"/>:
    /// renders cleanly below <see cref="DuelTopBar"/> (leaving the center combat arena unobstructed) with
    /// calligraphic kanji watermark, obsidian ink-wash + jagged Death-Line fracture vein, glowing Point of Death,
    /// chromatic double-vision title echo, and crisp eyebrow/subtitle typography.
    /// </summary>
    internal sealed class LocalIllusionRouteBanner
    {
        const float BannerCenterY = 152f;
        const float MinDuration = 0.8f;

        static readonly Color OutlineDark = new Color(0.020f, 0.008f, 0.020f, 0.99f);
        static readonly Color BoneWhite = new Color(0.969f, 0.945f, 0.953f, 1f);
        static readonly Color EyebrowRose = new Color(1.000f, 0.640f, 0.700f, 1f);
        static readonly Color WhisperRose = new Color(0.965f, 0.820f, 0.855f, 1f);

        readonly VisualElement container, canvas, kanjiEl;
        readonly Label eyebrowLabel, titleGhostLabel, titleLabel, whisperLabel;
        readonly Func<int, Sprite> getKanjiSprite;
        readonly HudMeshBuilder mesh = new HudMeshBuilder(1536, 4608);

        float timer, duration = 4.8f, elapsed, alpha, pulseClock;
        int seed = 7, shownKanjiCell = -1;
        bool active;

        public bool IsActive => active && timer > 0.001f;

        /// <summary>
        /// Brief peripheral screen-corner Death-Line surge (1.0 -> 0.0 over the first 1.85 s)
        /// fed into <see cref="LocalIllusionOverlay"/>'s fullscreen corner fracture layer.
        /// </summary>
        public float CornerFracturePulse
        {
            get
            {
                if (!IsActive || elapsed >= 1.85f) return 0f;
                float u = Mathf.Clamp01(elapsed / 1.85f);
                return (1f - u) * (1f - u) * 0.92f;
            }
        }

        public LocalIllusionRouteBanner(VisualElement parent, UnityEngine.TextCore.Text.FontAsset serifFont, Func<int, Sprite> getKanjiSprite)
        {
            this.getKanjiSprite = getKanjiSprite;

            container = new VisualElement { name = "illusion-route-banner", pickingMode = PickingMode.Ignore };
            container.StretchToParentSize();
            container.style.display = DisplayStyle.None;
            parent.Add(container);

            canvas = new VisualElement { name = "illusion-route-banner-canvas", pickingMode = PickingMode.Ignore };
            canvas.StretchToParentSize();
            canvas.generateVisualContent += DrawBackdrop;
            container.Add(canvas);

            kanjiEl = new VisualElement { name = "illusion-route-banner-kanji", pickingMode = PickingMode.Ignore };
            kanjiEl.style.position = Position.Absolute;
            kanjiEl.style.left = Length.Percent(50);
            kanjiEl.style.marginLeft = -150f;
            kanjiEl.style.top = 78f;
            kanjiEl.style.width = 300f;
            kanjiEl.style.height = 148f;
            kanjiEl.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            kanjiEl.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            kanjiEl.style.unityBackgroundImageTintColor = new Color(0.96f, 0.08f, 0.16f, 0f);
            kanjiEl.style.display = DisplayStyle.None;
            kanjiEl.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            container.Add(kanjiEl);

            eyebrowLabel = CreateLabel("illusion-route-eyebrow", serifFont, 11f, 3.6f, FontStyle.Bold, 560f, 100f, 0.95f, OutlineDark);
            container.Add(eyebrowLabel);

            titleGhostLabel = CreateLabel("illusion-route-title-ghost", serifFont, 27f, 5.2f, FontStyle.Bold, 640f, 120f, 0.85f, new Color(0.18f, 0.01f, 0.04f, 0.65f));
            container.Add(titleGhostLabel);

            titleLabel = CreateLabel("illusion-route-title", serifFont, 27f, 5.2f, FontStyle.Bold, 640f, 120f, 1.35f, OutlineDark);
            container.Add(titleLabel);

            whisperLabel = CreateLabel("illusion-route-whisper", serifFont, 14f, 1.6f, FontStyle.BoldAndItalic, 620f, 179f, 0.95f, OutlineDark);
            container.Add(whisperLabel);
        }

        static Label CreateLabel(
            string name, UnityEngine.TextCore.Text.FontAsset serif, float fontSize, float letterSpacing,
            FontStyle style, float width, float top, float outlineW, Color outlineCol)
        {
            var lbl = new Label { name = name, pickingMode = PickingMode.Ignore };
            lbl.style.position = Position.Absolute;
            lbl.style.left = Length.Percent(50);
            lbl.style.top = top;
            lbl.style.width = width;
            lbl.style.marginLeft = -width * 0.5f;
            lbl.style.fontSize = fontSize;
            lbl.style.letterSpacing = letterSpacing;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.unityFontStyleAndWeight = style;
            if (serif != null) lbl.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
            lbl.style.color = new Color(1f, 1f, 1f, 0f);
            lbl.style.unityTextOutlineWidth = outlineW;
            lbl.style.unityTextOutlineColor = outlineCol;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            return lbl;
        }

        public void Trigger(string eyebrow, string title, string whisper, int kanjiCell, float showDuration)
        {
            if (string.IsNullOrEmpty(title)) return;
            duration = Mathf.Max(MinDuration, showDuration);
            timer = duration;
            elapsed = 0f;
            alpha = 0f;
            seed++;
            active = true;

            eyebrowLabel.text = string.IsNullOrEmpty(eyebrow) ? string.Empty : eyebrow;
            eyebrowLabel.style.display = string.IsNullOrEmpty(eyebrow) ? DisplayStyle.None : DisplayStyle.Flex;
            titleLabel.text = titleGhostLabel.text = title;
            whisperLabel.text = string.IsNullOrEmpty(whisper) ? string.Empty : whisper;
            whisperLabel.style.display = string.IsNullOrEmpty(whisper) ? DisplayStyle.None : DisplayStyle.Flex;

            var sp = getKanjiSprite != null ? getKanjiSprite(kanjiCell) : null;
            if (sp != null && shownKanjiCell != kanjiCell)
            {
                shownKanjiCell = kanjiCell;
                kanjiEl.style.backgroundImage = new StyleBackground(sp);
            }
            kanjiEl.style.display = sp != null ? DisplayStyle.Flex : DisplayStyle.None;
            container.style.display = DisplayStyle.Flex;

            ApplyFrameVisuals();
            canvas.MarkDirtyRepaint();
        }

        public void Update(float dt)
        {
            if (!active) return;
            pulseClock += dt;
            timer = Mathf.Max(0f, timer - dt);
            if (timer <= 0.001f)
            {
                Clear();
                return;
            }
            elapsed = duration - timer;
            ApplyFrameVisuals();
            canvas.MarkDirtyRepaint();
        }

        void ApplyFrameVisuals()
        {
            float lifeT = Mathf.Clamp01(elapsed / Mathf.Max(0.2f, duration));
            float fadeIn = Mathf.Clamp01(elapsed / 0.14f);
            float fadeOut = Mathf.Clamp01(timer / Mathf.Min(0.85f, duration * 0.35f));
            alpha = fadeIn * fadeOut;

            // Sharp psychological-snap entry jolt (0.00..0.32 s) settling smoothly into crisp editorial readability.
            float entryShock = 0f;
            float shakeX = 0f;
            float shakeY = 0f;
            float titleScale = 1f;
            if (elapsed < 0.32f)
            {
                float u = 1f - elapsed / 0.32f;
                entryShock = u * u;
                int step = Mathf.FloorToInt(elapsed * 56f) + seed * 19;
                shakeX = (LocalIllusionTsukihimeRenderer.Hash01(step * 37 + 5) - 0.5f) * 20f * entryShock;
                shakeY = (LocalIllusionTsukihimeRenderer.Hash01(step * 61 + 11) - 0.5f) * 6f * entryShock;
                titleScale = 1f + 0.09f * entryShock;
            }

            float titleSpacing = Mathf.Lerp(4.8f, 6.8f, lifeT);
            titleLabel.style.letterSpacing = titleGhostLabel.style.letterSpacing = titleSpacing;

            var popScale = new Scale(new Vector3(titleScale, titleScale, 1f));
            titleLabel.style.color = LocalIllusionTsukihimeRenderer.WithAlpha(BoneWhite, alpha * 0.99f);
            titleLabel.style.translate = new Translate(shakeX, shakeY);
            titleLabel.style.scale = popScale;

            // Chromatic double-vision ghost echo: splits strongly on entry & occasional dread tremors.
            int tremorStep = Mathf.FloorToInt(pulseClock * 20f) + seed * 13;
            bool tremor = LocalIllusionTsukihimeRenderer.Hash01(tremorStep * 43 + 7) > 0.87f;
            float split = entryShock > 0.04f
                ? Mathf.Lerp(2.4f, 8.8f, entryShock) * ((tremorStep & 1) == 0 ? 1f : -1f)
                : (tremor ? ((tremorStep & 1) == 0 ? 5.6f : -5.6f) : 2.4f);
            float ghostY = entryShock > 0.04f ? (LocalIllusionTsukihimeRenderer.Hash01(tremorStep * 71 + 19) - 0.5f) * 4.5f * entryShock : 1.2f;
            float ghostA = alpha * (entryShock > 0.04f ? 0.62f : (tremor ? 0.52f : 0.38f));
            titleGhostLabel.style.color = new Color(0.96f, 0.08f, 0.20f, ghostA);
            titleGhostLabel.style.translate = new Translate(shakeX + split, shakeY + ghostY);
            titleGhostLabel.style.scale = popScale;

            eyebrowLabel.style.color = LocalIllusionTsukihimeRenderer.WithAlpha(EyebrowRose, alpha * 0.94f);
            eyebrowLabel.style.translate = new Translate(shakeX * 0.4f, Mathf.Lerp(-3f, 0f, Mathf.Clamp01(elapsed / 0.28f)));

            float whisperFade = Mathf.Clamp01((elapsed - 0.10f) / 0.24f);
            whisperLabel.style.color = LocalIllusionTsukihimeRenderer.WithAlpha(WhisperRose, alpha * whisperFade * 0.94f);
            whisperLabel.style.translate = new Translate(shakeX * 0.35f, Mathf.Lerp(4f, -1f, lifeT));

            if (kanjiEl.style.display == DisplayStyle.Flex)
            {
                float driftX = 166f + Mathf.Sin(pulseClock * 0.85f + seed) * 5f;
                float driftY = Mathf.Cos(pulseClock * 0.60f + seed) * 3f - lifeT * 4f;
                float kGlitchX = entryShock > 0.05f ? shakeX * 1.15f : 0f;
                float kGlitchY = entryShock > 0.05f ? shakeY * 0.90f : 0f;
                kanjiEl.style.translate = new Translate(driftX + kGlitchX, driftY + kGlitchY);
                kanjiEl.style.rotate = new Rotate(Angle.Degrees(-4.8f + kGlitchX * 0.12f));
                kanjiEl.style.scale = new Scale(new Vector3(1f + entryShock * 0.08f, 1f + entryShock * 0.08f, 1f));
                kanjiEl.style.unityBackgroundImageTintColor = new Color(0.96f, 0.08f, 0.16f, Mathf.Clamp01(alpha * 0.44f + entryShock * 0.16f));
            }
        }

        void DrawBackdrop(MeshGenerationContext mgc)
        {
            if (!active || alpha <= 0.004f) return;
            var r = canvas.contentRect;
            if (r.width < 200f || r.height < 120f) return;

            mesh.Clear();
            var p = new LocalIllusionTsukihimeRenderer.RouteUnlockBannerParams
            {
                Width = r.width,
                Height = r.height,
                CenterX = r.width * 0.5f,
                CenterY = BannerCenterY,
                Alpha = alpha,
                Elapsed = elapsed,
                Duration = duration,
                PulseClock = pulseClock,
                Seed = seed,
            };
            LocalIllusionTsukihimeRenderer.DrawRouteUnlockBanner(mesh, in p);
            mesh.Flush(mgc);
        }

        public void Clear()
        {
            active = false;
            timer = 0f;
            elapsed = 0f;
            alpha = 0f;
            container.style.display = DisplayStyle.None;
            kanjiEl.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            canvas.generateVisualContent -= DrawBackdrop;
            container.RemoveFromHierarchy();
        }
    }
}
