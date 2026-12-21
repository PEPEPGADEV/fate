using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic dramatic full-screen anime/manga cut-in overlay mounted onto <see cref="GameHud"/>.
    /// Plays a sprite-sheet frame animation inside a framed cinema band with optional flanking 2x2 symbol
    /// atlas cutouts and bilingual manga caption, driven in real time even during global time stops.
    /// </summary>
    internal sealed class CutInOverlay
    {
        const int SymbolCount = 6;

        static CutInOverlay active;

        readonly VisualElement host;
        readonly VisualElement root;
        readonly VisualElement backdrop;
        readonly VisualElement speedBand;
        readonly VisualElement panelOuter;
        readonly VisualElement panelClip;
        readonly VisualElement frameImage;
        readonly VisualElement flashLayer;
        readonly VisualElement captionBox;
        readonly Label captionMain;
        readonly Label captionSub;
        readonly VisualElement[] symbolClips = new VisualElement[SymbolCount];
        readonly VisualElement[] symbolImages = new VisualElement[SymbolCount];
        readonly int[] symbolQuads = new int[SymbolCount] { 0, 2, 1, 0, 3, 2 };

        Texture2D currentSheet;
        Texture2D currentSymbols;
        int sheetCols = 1;
        int sheetRows = 1;
        float frameAspect = 16f / 9f;
        float elapsed;
        float duration;
        Color accent = new Color(1.00f, 0.88f, 0.24f, 1f);
        bool visible;
        int ownerUnitId = -1;
        float layoutSw = -1f;
        float layoutSh = -1f;
        float layoutPanelW, layoutPanelH, layoutOuterW, layoutOuterH;
        float layoutCenterX, layoutCenterY;
        float layoutBandFullH;
        int lastFrameIdx = -1;
        bool layoutDirty = true;

        public CutInOverlay(VisualElement parent)
        {
            host = parent;
            // Never use UsageHints.GroupTransform on display-toggled roots/parents with nested DynamicTransform children.
            root = new VisualElement { name = "cutin-overlay", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicColor };
            root.StretchToParentSize();
            root.style.display = DisplayStyle.None;
            root.style.overflow = Overflow.Hidden;

            backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            backdrop.StretchToParentSize();
            backdrop.style.backgroundColor = new Color(0.05f, 0.04f, 0.01f, 0.34f);
            root.Add(backdrop);

            speedBand = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
            speedBand.style.position = Position.Absolute;
            speedBand.style.left = 0f;
            speedBand.style.right = 0f;
            speedBand.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            speedBand.style.backgroundColor = new Color(0.06f, 0.05f, 0.01f, 0.78f);
            speedBand.style.borderTopWidth = 3f;
            speedBand.style.borderBottomWidth = 3f;
            root.Add(speedBand);

            panelOuter = new VisualElement { pickingMode = PickingMode.Ignore };
            panelOuter.style.position = Position.Absolute;
            panelOuter.style.backgroundColor = new Color(0.03f, 0.03f, 0.02f, 1f);
            panelOuter.style.borderLeftWidth = 4f;
            panelOuter.style.borderRightWidth = 4f;
            panelOuter.style.borderTopWidth = 4f;
            panelOuter.style.borderBottomWidth = 4f;
            panelOuter.style.paddingLeft = 3f;
            panelOuter.style.paddingRight = 3f;
            panelOuter.style.paddingTop = 3f;
            panelOuter.style.paddingBottom = 3f;
            root.Add(panelOuter);

            panelClip = new VisualElement { pickingMode = PickingMode.Ignore };
            panelClip.style.position = Position.Relative;
            panelClip.style.width = Length.Percent(100);
            panelClip.style.height = Length.Percent(100);
            panelClip.style.overflow = Overflow.Hidden;
            panelClip.style.backgroundColor = Color.black;
            panelOuter.Add(panelClip);

            frameImage = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            frameImage.style.position = Position.Absolute;
            frameImage.style.left = 0f;
            frameImage.style.top = 0f;
            frameImage.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            frameImage.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            panelClip.Add(frameImage);

            flashLayer = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicColor };
            flashLayer.StretchToParentSize();
            flashLayer.style.backgroundColor = new Color(1.00f, 0.95f, 0.55f, 1f);
            flashLayer.style.opacity = 0f;
            panelClip.Add(flashLayer);

            captionBox = new VisualElement { pickingMode = PickingMode.Ignore };
            captionBox.style.position = Position.Absolute;
            captionBox.style.right = 14f;
            captionBox.style.bottom = 10f;
            captionBox.style.paddingLeft = 14f;
            captionBox.style.paddingRight = 14f;
            captionBox.style.paddingTop = 5f;
            captionBox.style.paddingBottom = 6f;
            captionBox.style.backgroundColor = new Color(0.04f, 0.03f, 0.01f, 0.86f);
            captionBox.style.borderLeftWidth = 3f;
            captionBox.style.borderRightWidth = 1f;
            captionBox.style.borderTopWidth = 1f;
            captionBox.style.borderBottomWidth = 1f;
            captionBox.style.alignItems = Align.FlexEnd;

            captionMain = new Label { pickingMode = PickingMode.Ignore };
            captionMain.style.fontSize = 26f;
            captionMain.style.unityFontStyleAndWeight = FontStyle.Bold;
            captionMain.style.color = new Color(1.00f, 0.92f, 0.32f, 1f);
            captionMain.style.marginBottom = 0f;
            captionMain.style.paddingBottom = 0f;
            captionBox.Add(captionMain);

            captionSub = new Label { pickingMode = PickingMode.Ignore };
            captionSub.style.fontSize = 13f;
            captionSub.style.unityFontStyleAndWeight = FontStyle.Bold;
            captionSub.style.color = new Color(1.00f, 0.97f, 0.84f, 0.96f);
            captionSub.style.letterSpacing = 1.6f;
            captionBox.Add(captionSub);
            panelClip.Add(captionBox);

            for (int i = 0; i < SymbolCount; i++)
            {
                var clip = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
                clip.style.position = Position.Absolute;
                clip.style.overflow = Overflow.Hidden;
                clip.style.display = DisplayStyle.None;

                var img = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                img.style.position = Position.Absolute;
                img.style.left = 0f;
                img.style.top = 0f;
                img.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                img.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                clip.Add(img);

                root.Add(clip);
                symbolClips[i] = clip;
                symbolImages[i] = img;
            }

            parent?.Add(root);
            active = this;
        }

        internal static void Show(
            Texture2D spriteSheet,
            int cols,
            int rows,
            float duration,
            Texture2D symbolAtlas = null,
            Color? accentColor = null,
            string subtitleMain = null,
            string subtitleSub = null,
            int ownerUnitId = -1)
        {
            if (active == null || spriteSheet == null || duration <= 0.01f) return;
            active.StartPlayback(spriteSheet, cols, rows, duration, symbolAtlas, accentColor, subtitleMain, subtitleSub, ownerUnitId);
        }

        internal static void Clear(int onlyForOwnerId = -1)
        {
            if (active == null) return;
            if (onlyForOwnerId >= 0 && active.ownerUnitId != onlyForOwnerId) return;
            active.Stop();
        }

        public void Dispose()
        {
            Stop();
            if (active == this) active = null;
            root.RemoveFromHierarchy();
        }

        void StartPlayback(
            Texture2D spriteSheet,
            int cols,
            int rows,
            float playDuration,
            Texture2D symbolAtlas,
            Color? accentColor,
            string subtitleMain,
            string subtitleSub,
            int ownerId)
        {
            ownerUnitId = ownerId;
            currentSheet = spriteSheet;
            currentSymbols = symbolAtlas;
            sheetCols = Mathf.Max(1, cols);
            sheetRows = Mathf.Max(1, rows);
            float cellW = spriteSheet.width / (float)sheetCols;
            float cellH = spriteSheet.height / (float)sheetRows;
            frameAspect = cellH > 1f ? cellW / cellH : (16f / 9f);
            elapsed = 0f;
            duration = Mathf.Max(0.15f, playDuration);
            accent = accentColor ?? new Color(1.00f, 0.88f, 0.24f, 1f);
            visible = true;

            frameImage.style.backgroundImage = new StyleBackground(spriteSheet);
            SetBorderColor(panelOuter, accent);
            speedBand.style.borderTopColor = accent;
            speedBand.style.borderBottomColor = accent;
            SetBorderColor(captionBox, accent);

            bool hasMain = !string.IsNullOrEmpty(subtitleMain);
            bool hasSub = !string.IsNullOrEmpty(subtitleSub);
            captionMain.text = subtitleMain ?? string.Empty;
            captionSub.text = subtitleSub ?? string.Empty;
            HudChrome.SetDisplay(captionMain, hasMain ? DisplayStyle.Flex : DisplayStyle.None);
            HudChrome.SetDisplay(captionSub, hasSub ? DisplayStyle.Flex : DisplayStyle.None);
            HudChrome.SetDisplay(captionBox, (hasMain || hasSub) ? DisplayStyle.Flex : DisplayStyle.None);

            for (int i = 0; i < SymbolCount; i++)
            {
                if (symbolAtlas != null)
                {
                    symbolImages[i].style.backgroundImage = new StyleBackground(symbolAtlas);
                    HudChrome.SetDisplay(symbolClips[i], DisplayStyle.Flex);
                }
                else
                {
                    HudChrome.SetDisplay(symbolClips[i], DisplayStyle.None);
                }
            }

            layoutDirty = true;
            lastFrameIdx = -1;
            HudChrome.SetDisplay(root, DisplayStyle.Flex);
            ApplyFrame(0f);
        }

        public void Stop()
        {
            visible = false;
            ownerUnitId = -1;
            duration = 0f;
            elapsed = 0f;
            currentSheet = null;
            currentSymbols = null;
            HudChrome.SetDisplay(root, DisplayStyle.None);
        }

        public void Update(bool hideNow)
        {
            if (!visible) return;
            if (hideNow || currentSheet == null || duration <= 0f)
            {
                Stop();
                return;
            }

            if (!VfxPlayer.Paused)
                elapsed += Mathf.Min(Time.deltaTime, 0.06f);

            float t = elapsed / duration;
            if (t >= 1f)
            {
                Stop();
                return;
            }
            ApplyFrame(t);
        }

        void EnsureStaticLayout(float sw, float sh)
        {
            if (!layoutDirty && Mathf.Abs(sw - layoutSw) <= 0.5f && Mathf.Abs(sh - layoutSh) <= 0.5f)
                return;

            layoutDirty = false;
            layoutSw = sw;
            layoutSh = sh;

            // Cinema 16:9 panel centered in upper-middle band so the bottom HUD remains readable.
            float panelW = Mathf.Clamp(sw * 0.54f, 420f, 860f);
            float panelH = panelW / Mathf.Max(0.5f, frameAspect);
            float maxPanelH = sh * 0.44f;
            if (panelH > maxPanelH)
            {
                panelH = maxPanelH;
                panelW = panelH * frameAspect;
            }

            layoutPanelW = panelW;
            layoutPanelH = panelH;
            layoutOuterW = panelW + 14f;
            layoutOuterH = panelH + 14f;
            layoutCenterX = sw * 0.50f;
            layoutCenterY = sh * 0.42f;
            layoutBandFullH = panelH * 0.68f;

            speedBand.style.top = layoutCenterY - layoutBandFullH * 0.5f;
            speedBand.style.height = layoutBandFullH;

            panelOuter.style.left = layoutCenterX - layoutOuterW * 0.5f;
            panelOuter.style.top = layoutCenterY - layoutOuterH * 0.5f;
            panelOuter.style.width = layoutOuterW;
            panelOuter.style.height = layoutOuterH;

            frameImage.style.width = layoutPanelW * sheetCols;
            frameImage.style.height = layoutPanelH * sheetRows;
            lastFrameIdx = -1;

            for (int i = 0; i < SymbolCount; i++)
            {
                bool rightSide = i >= 3;
                int lane = i % 3;
                float size = lane == 1 ? layoutOuterH * 0.34f : layoutOuterH * 0.25f;
                float sideSign = rightSide ? 1f : -1f;
                float xOff = sideSign * (layoutOuterW * 0.50f + size * (lane == 1 ? 0.38f : 0.08f));
                float yBase = (lane - 1) * (layoutOuterH * 0.38f) + (rightSide ? -12f : 14f);

                var clip = symbolClips[i];
                clip.style.left = layoutCenterX + xOff - size * 0.5f;
                clip.style.top = layoutCenterY + yBase - size * 0.5f;
                clip.style.width = size;
                clip.style.height = size;

                int q = symbolQuads[i];
                int qCol = q & 1;
                int qRow = (q >> 1) & 1;
                var img = symbolImages[i];
                img.style.width = size * 2f;
                img.style.height = size * 2f;
                img.style.translate = new Translate(-qCol * size, -qRow * size);
            }
        }

        void ApplyFrame(float t)
        {
            float sw = host != null && host.resolvedStyle.width > 10f ? host.resolvedStyle.width : Screen.width;
            float sh = host != null && host.resolvedStyle.height > 10f ? host.resolvedStyle.height : Screen.height;
            if (sw <= 1f || sh <= 1f) return;

            EnsureStaticLayout(sw, sh);

            float inT = Mathf.Clamp01(t / 0.11f);
            float inEase = 1f - Mathf.Pow(1f - inT, 3f);
            float outT = t > 0.87f ? Mathf.Clamp01((t - 0.87f) / 0.13f) : 0f;
            float outEase = outT * outT;

            float alpha = inEase * (1f - outEase);
            root.style.opacity = alpha;

            // Subtle menacing JoJo tremble while active.
            float tremorAmp = (1f - outEase) * (inT < 1f ? 4.5f : 2.1f);
            float jx = Mathf.Sin(elapsed * 63f) * tremorAmp;
            float jy = Mathf.Cos(elapsed * 79f) * tremorAmp * 0.75f;
            float slideX = (1f - inEase) * 95f - outEase * 70f;
            float scale = Mathf.Lerp(1.18f, 1.00f, inEase) + outEase * 0.08f;

            float bandScaleY = 0.25f + 0.75f * inEase;
            speedBand.style.scale = new Scale(new Vector3(1f, bandScaleY, 1f));
            speedBand.style.opacity = alpha * 0.92f;

            panelOuter.style.translate = new Translate(slideX + jx, jy);
            panelOuter.style.scale = new Scale(new Vector3(scale, scale, 1f));

            // Advance spritesheet frame smoothly across the speech window.
            int totalFrames = sheetCols * sheetRows;
            float frameProgress = Mathf.Clamp01((t - 0.02f) / 0.92f);
            int frameIdx = Mathf.Clamp(Mathf.FloorToInt(frameProgress * totalFrames), 0, totalFrames - 1);
            if (frameIdx != lastFrameIdx)
            {
                lastFrameIdx = frameIdx;
                int col = frameIdx % sheetCols;
                int row = frameIdx / sheetCols;
                frameImage.style.translate = new Translate(-col * layoutPanelW, -row * layoutPanelH);
            }

            // Brief golden impact flash on panel entrance and just before snap-out.
            float flashIn = Mathf.Clamp01(1f - t / 0.13f);
            float flashAlpha = flashIn * flashIn * 0.68f;
            flashLayer.style.opacity = flashAlpha;

            if (currentSymbols != null)
                LayoutSymbols(slideX, alpha, inEase);
        }

        void LayoutSymbols(float slideX, float alpha, float inEase)
        {
            // Three menacing symbols on the left edge, three on the right edge, floating and trembling.
            for (int i = 0; i < SymbolCount; i++)
            {
                bool rightSide = i >= 3;
                int lane = i % 3;
                float sideSign = rightSide ? 1f : -1f;
                float rise = -elapsed * (24f + lane * 10f);
                float jitterX = Mathf.Sin(elapsed * (46f + i * 7f) + i * 1.9f) * 3.8f;
                float jitterY = Mathf.Cos(elapsed * (53f + i * 6f) + i * 2.3f) * 3.4f;
                float pulse = 0.92f + 0.10f * Mathf.Sin(elapsed * 14f + i * 1.4f);
                float rotDeg = sideSign * (lane == 1 ? 10f : -9f) + Mathf.Sin(elapsed * 19f + i) * 3.5f;
                float symScale = pulse * (0.7f + 0.3f * inEase);

                var clip = symbolClips[i];
                clip.style.translate = new Translate(slideX + jitterX, rise + jitterY);
                clip.style.opacity = alpha * (0.88f + 0.12f * Mathf.Sin(elapsed * 20f + i));
                clip.style.scale = new Scale(new Vector3(symScale, symScale, 1f));
                clip.style.rotate = new Rotate(Angle.Degrees(rotDeg));
            }
        }

        static void SetBorderColor(VisualElement el, Color c)
        {
            el.style.borderLeftColor = c;
            el.style.borderRightColor = c;
            el.style.borderTopColor = c;
            el.style.borderBottomColor = c;
        }
    }
}
