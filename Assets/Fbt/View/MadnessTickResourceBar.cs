using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Sculpted Tsukihime madness/impulse resource bar with an integrated live passive <c>+1</c> tick
    /// countdown gauge: renders the primary stack vessel (with 80/90 milestone Death-Point jewels),
    /// a full-width creeping bottom fuse line, a right-side radial countdown dial + live timer pill
    /// (switching to urgent amber-crimson pulse in the final 5 s and muted pause indicator during buy/duel),
    /// and a diagonal blade-slash flash whenever <c>+1</c> fires.
    /// Zero per-frame allocations (uses <see cref="HudMeshBuilder.Scratch"/> and quantized label caching).
    /// </summary>
    internal sealed class MadnessTickResourceBar : VisualElement
    {
        const float CompactWidthThreshold = 290f;
        const float UrgentRemainingSeconds = 5.0f;
        const float TickFlashDuration = 0.62f;
        const float PillWidth = 90f;

        // Midnight-obsidian well + Nanaya crimson-scarlet vessel palette.
        static readonly Color WellTop = HudTheme.Hex(0x0B050F);
        static readonly Color WellBot = HudTheme.Hex(0x180814);
        static readonly Color FillLeftTop = HudTheme.Hex(0x74122E);
        static readonly Color FillLeftBot = HudTheme.Hex(0x410818);
        static readonly Color FillRightTop = HudTheme.Hex(0xE02648);
        static readonly Color FillRightBot = HudTheme.Hex(0x9C122D);
        static readonly Color FillTier1Top = HudTheme.Hex(0xF62B4E);
        static readonly Color FillTier2Top = HudTheme.Hex(0xFF4B5E);
        static readonly Color BorderNormal = HudTheme.Hex(0xC4304C);
        static readonly Color BorderUrgent = HudTheme.Hex(0xFFC85C);
        static readonly Color FlareIvory = HudTheme.Hex(0xFFF3DE);
        static readonly Color Tier2Gold = HudTheme.Hex(0xFFD96E);

        // Passive +1 tick fuse & dial hues.
        static readonly Color FuseNormalLeft = HudTheme.Hex(0x9A205C);
        static readonly Color FuseNormalRight = HudTheme.Hex(0xFF6690);
        static readonly Color FuseUrgentLeft = HudTheme.Hex(0xE84426);
        static readonly Color FuseUrgentRight = HudTheme.Hex(0xFFDC74);
        static readonly Color FusePaused = HudTheme.Hex(0x64607E, 0.68f);

        // Typography hues.
        static readonly Color TitleRose = HudTheme.Hex(0xFFD6E0);
        static readonly Color ValueBase = HudTheme.Hex(0xFFF8FA);
        static readonly Color ValueTier1 = HudTheme.Hex(0xFFE0B4);
        static readonly Color ValueTier2 = HudTheme.Hex(0xFFCFD6);
        static readonly Color BadgeNormal = HudTheme.Hex(0xFFD0DC);
        static readonly Color BadgeUrgent = HudTheme.Hex(0xFFE294);
        static readonly Color BadgeTickFlash = HudTheme.Hex(0xFFFDF2);
        static readonly Color BadgePaused = HudTheme.Hex(0xB4B0C8);

        readonly Vector2[] trackPts = new Vector2[6];
        readonly Label titleLabel;
        readonly Label valueLabel;
        readonly Label badgeLabel;

        ResourceBarState shown;
        int trackedUnitId = int.MinValue;
        bool initialized;
        bool tickRunning;
        float tickFlash;
        float pulseClock;
        float urgentPhase = -Mathf.PI * 0.5f;
        float urgentBlend;
        float lastWidth = -1f;
        float lastHeight = -1f;
        int lastLayoutStyle = -1;
        int lastStacksInt = -1;
        int lastMaxInt = -1;
        int lastTimerKey = int.MinValue;
        int lastModeKey = -1;
        bool lastCompact;

        internal bool HasState => initialized && shown.Style == ResourceBarStyle.Nanaya && shown.Threshold2 > 0f && shown.Max > 0f;
        internal ResourceBarState CurrentState => shown;
        internal bool IsTickRunning => tickRunning;

        public MadnessTickResourceBar()
        {
            name = "madness-tick-resource-bar";
            pickingMode = PickingMode.Position;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (initialized) SyncLabels();
                MarkDirtyRepaint();
            });

            titleLabel = MakeLabel("madness-title", TextAnchor.MiddleLeft, 9.5f, 1.0f);
            Add(titleLabel);

            valueLabel = MakeLabel("madness-value", TextAnchor.MiddleCenter, 10.5f, 0.55f);
            Add(valueLabel);

            badgeLabel = MakeLabel("madness-tick-badge", TextAnchor.MiddleCenter, 8.8f, 0.35f);
            Add(badgeLabel);
        }

        static Label MakeLabel(string elementName, TextAnchor align, float fontSize, float letterSpacing)
        {
            var lbl = new Label { name = elementName, pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("resource-label");
            lbl.style.position = Position.Absolute;
            lbl.style.top = 0f;
            lbl.style.bottom = 2f; // lift slightly above bottom +1 fuse groove
            lbl.style.marginLeft = lbl.style.marginRight = lbl.style.marginTop = lbl.style.marginBottom = 0f;
            lbl.style.paddingLeft = lbl.style.paddingRight = lbl.style.paddingTop = lbl.style.paddingBottom = 0f;
            lbl.style.unityTextAlign = align;
            lbl.style.fontSize = fontSize;
            lbl.style.letterSpacing = letterSpacing;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            return lbl;
        }

        public void ResetVisualState()
        {
            initialized = false;
            trackedUnitId = int.MinValue;
            tickFlash = 0f;
            urgentPhase = -Mathf.PI * 0.5f;
            urgentBlend = 0f;
            lastModeKey = -1;
            lastStacksInt = -1;
            lastMaxInt = -1;
            lastTimerKey = int.MinValue;
        }

        public void Show(in ResourceBarState state, int unitId, bool isTickRunning, bool simPaused = false)
        {
            bool unitChanged = !initialized || unitId != trackedUnitId;
            float dt = simPaused ? 0f : Mathf.Min(0.05f, Time.unscaledDeltaTime);

            if (unitChanged)
            {
                trackedUnitId = unitId;
                initialized = true;
                tickFlash = 0f;
                urgentPhase = -Mathf.PI * 0.5f;
                urgentBlend = 0f;
            }
            else
            {
                int prevStacks = Mathf.RoundToInt(shown.Value);
                int nextStacks = Mathf.RoundToInt(state.Value);
                // Detect passive +1 tick fire (or any Nanaya gain) to trigger slash/badge flash.
                if (nextStacks > prevStacks)
                    tickFlash = 1f;
            }

            shown = state;
            bool atMax = state.Value >= state.Max - 0.01f;
            tickRunning = isTickRunning && state.StepTick > 0.1f && !atMax;
            float interval = Mathf.Max(0.1f, state.StepTick);
            float rem = Mathf.Clamp(state.CooldownRemaining, 0f, interval);
            bool isUrgent = tickRunning && !atMax && rem <= UrgentRemainingSeconds;
            float urgent01 = isUrgent ? Mathf.Clamp01(1f - rem / UrgentRemainingSeconds) : 0f;

            if (!simPaused)
            {
                // Keep clocks bounded and integrate urgent phase incrementally so a rising frequency
                // never produces high-frequency FM strobing on long matches.
                pulseClock = Mathf.Repeat(pulseClock + dt, 628.3185f);
                if (isUrgent)
                {
                    float freq = 4.2f + 2.6f * urgent01; // calm 0.67 -> 1.08 Hz breathing pulse
                    urgentPhase = Mathf.Repeat(urgentPhase + dt * freq, Mathf.PI * 2f);
                    urgentBlend = Mathf.MoveTowards(urgentBlend, 1f, dt * 2.4f);
                }
                else
                {
                    urgentBlend = Mathf.MoveTowards(urgentBlend, 0f, dt * 4.0f);
                    if (urgentBlend <= 0.001f)
                        urgentPhase = -Mathf.PI * 0.5f;
                }
                if (tickFlash > 0f)
                    tickFlash = Mathf.Max(0f, tickFlash - dt / TickFlashDuration);
            }
            else if (unitChanged && isUrgent)
            {
                urgentBlend = 1f;
            }

            SyncLabels();
            MarkDirtyRepaint();
        }

        /// <summary>Deterministic state snap for offline editor previews/snapshots.</summary>
        internal void SnapForPreview(in ResourceBarState state, bool isTickRunning, float previewClock = 0f, float previewTickFlash = 0f)
        {
            shown = state;
            initialized = true;
            trackedUnitId = 1;
            bool atMax = state.Value >= state.Max - 0.01f;
            tickRunning = isTickRunning && state.StepTick > 0.1f && !atMax;
            float interval = Mathf.Max(0.1f, state.StepTick);
            float rem = Mathf.Clamp(state.CooldownRemaining, 0f, interval);
            bool isUrgent = tickRunning && !atMax && rem <= UrgentRemainingSeconds;
            float urgent01 = isUrgent ? Mathf.Clamp01(1f - rem / UrgentRemainingSeconds) : 0f;
            pulseClock = Mathf.Repeat(previewClock, 628.3185f);
            urgentBlend = isUrgent ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((UrgentRemainingSeconds - rem) / 0.5f)) : 0f;
            urgentPhase = isUrgent
                ? Mathf.Repeat(-Mathf.PI * 0.5f + previewClock * (4.2f + 2.6f * urgent01), Mathf.PI * 2f)
                : -Mathf.PI * 0.5f;
            tickFlash = Mathf.Clamp01(previewTickFlash);
            lastModeKey = -1;
            lastTimerKey = int.MinValue;
            SyncLabels();
            MarkDirtyRepaint();
        }

        void SyncLabels()
        {
            float w = contentRect.width;
            if (float.IsNaN(w) || w <= 1f) w = resolvedStyle.width;
            if (float.IsNaN(w) || w <= 1f) w = 396f;

            float h = contentRect.height;
            if (float.IsNaN(h) || h <= 1f) h = resolvedStyle.height;
            if (float.IsNaN(h) || h <= 1f) h = 22f;

            var style = HudStyleEngine.Current.Style;
            bool compact = w < CompactWidthThreshold;
            int stacksInt = Mathf.Clamp(Mathf.RoundToInt(shown.Value), 0, Mathf.Max(1, Mathf.RoundToInt(shown.Max)));
            int maxInt = Mathf.Max(1, Mathf.RoundToInt(shown.Max));
            bool atMax = stacksInt >= maxInt;
            float rem = Mathf.Max(0f, shown.CooldownRemaining);
            bool urgent = tickRunning && !atMax && rem <= UrgentRemainingSeconds;
            bool flashBanner = tickFlash > 0.42f;
            int tier = (shown.Threshold3 > 0f && stacksInt >= Mathf.RoundToInt(shown.Threshold3)) ? 2
                : ((shown.Threshold2 > 0f && stacksInt >= Mathf.RoundToInt(shown.Threshold2)) ? 1 : 0);

            int timerKey = atMax ? -3
                : flashBanner ? -4
                : !tickRunning ? -2
                : rem < 10f ? Mathf.Max(1, Mathf.RoundToInt(rem * 10f))
                : 1000 + Mathf.CeilToInt(rem - 1e-4f);
            int modeKey = (tickRunning ? 1 : 0) | (urgent ? 2 : 0) | (flashBanner ? 4 : 0) | (tier << 3);

            bool layoutChanged = Mathf.Abs(w - lastWidth) > 1.0f || Mathf.Abs(h - lastHeight) > 1.0f
                || (int)style != lastLayoutStyle || compact != lastCompact;
            bool dataChanged = modeKey != lastModeKey || stacksInt != lastStacksInt || maxInt != lastMaxInt || timerKey != lastTimerKey;
            if (!layoutChanged && !dataChanged) return;

            lastWidth = w;
            lastHeight = h;
            lastLayoutStyle = (int)style;
            lastCompact = compact;
            lastModeKey = modeKey;
            lastStacksInt = stacksInt;
            lastMaxInt = maxInt;
            lastTimerKey = timerKey;

            if (compact)
            {
                HudChrome.SetDisplay(titleLabel, DisplayStyle.None);
                HudChrome.SetDisplay(badgeLabel, DisplayStyle.None);
                valueLabel.style.left = 18f;
                valueLabel.style.right = 4f;
                valueLabel.style.fontSize = 8.5f;
                valueLabel.style.letterSpacing = 0.2f;
                string timePart = atMax ? "МАКС"
                    : !tickRunning ? "ПАУЗА"
                    : rem < 10f ? $"{Mathf.Max(0.1f, rem):0.0}с"
                    : $"{Mathf.CeilToInt(rem - 1e-4f)}с";
                valueLabel.text = $"{HudFormat.Int(stacksInt)}/{HudFormat.Int(maxInt)} · {timePart}";
                valueLabel.style.color = urgent ? BadgeUrgent : (tier == 2 ? ValueTier2 : ValueBase);
                return;
            }

            HudChrome.SetDisplay(titleLabel, DisplayStyle.Flex);
            HudChrome.SetDisplay(badgeLabel, DisplayStyle.Flex);

            GradientBar.ComputeSculptedTrackBounds(w, h, style, compact: false, out float skew, out _, out float xMin, out float xMax);
            float pX1 = xMax - 4f;
            float pX0 = pX1 - PillWidth;

            // Vertically aligns pixel-for-pixel with BloodlustResourceBar right beneath it.
            titleLabel.style.left = xMin + 26f;
            titleLabel.text = "НАНАЯ";
            titleLabel.style.color = flashBanner ? FlareIvory : TitleRose;

            valueLabel.style.left = xMin + 112f;
            valueLabel.style.right = Mathf.Max(PillWidth + 14f, (w - pX0) + 6f);
            valueLabel.style.fontSize = 10.5f;
            valueLabel.style.letterSpacing = 0.55f;
            valueLabel.text = $"{HudFormat.Int(stacksInt)} / {HudFormat.Int(maxInt)}";
            valueLabel.style.color = flashBanner ? FlareIvory
                : (tier == 2 ? ValueTier2 : (tier == 1 ? ValueTier1 : ValueBase));

            badgeLabel.style.left = pX0 + 20f + skew * 0.10f;
            badgeLabel.style.right = Mathf.Max(4f, (w - pX1) + 4f + skew * 0.18f);
            if (atMax)
            {
                badgeLabel.text = "МАКС";
                badgeLabel.style.color = ValueTier2;
            }
            else if (flashBanner)
            {
                badgeLabel.text = "+1  ТИК!";
                badgeLabel.style.color = BadgeTickFlash;
            }
            else if (!tickRunning)
            {
                badgeLabel.text = "+1 · ПАУЗА";
                badgeLabel.style.color = BadgePaused;
            }
            else if (rem < 10f)
            {
                badgeLabel.text = $"+1 · {Mathf.Max(0.1f, rem):0.0} с";
                badgeLabel.style.color = urgent ? BadgeUrgent : BadgeNormal;
            }
            else
            {
                badgeLabel.text = $"+1 · {HudFormat.Int(Mathf.CeilToInt(rem - 1e-4f))} с";
                badgeLabel.style.color = BadgeNormal;
            }
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 12f || rect.height <= 4f || shown.Max <= 0f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            bool isGrimoire = spec.Style == HudVisualStyle.Grimoire;
            bool isChaldea = spec.Style == HudVisualStyle.Chaldea;
            bool compact = rect.width < CompactWidthThreshold;

            GradientBar.ComputeSculptedTrackBounds(rect.width, rect.height, spec.Style, compact, out float skew, out float point, out float xMinOff, out float xMaxOff);
            float xMin = rect.xMin + xMinOff;
            float xMax = rect.xMin + xMaxOff;
            float yMin = rect.yMin + 1f;
            float yMax = rect.yMax - 1f;
            float usableW = Mathf.Max(8f, xMax - xMin);
            float h = Mathf.Max(8f, yMax - yMin);
            float cy = (yMin + yMax) * 0.5f;

            float stackFrac = Mathf.Clamp01(shown.Value / shown.Max);
            float interval = Mathf.Max(0.1f, shown.StepTick);
            float rem = Mathf.Clamp(shown.CooldownRemaining, 0f, interval);
            bool atMax = shown.Value >= shown.Max - 0.01f;
            float tickFrac = atMax ? 1f : Mathf.Clamp01(1f - rem / interval);
            float uMix = atMax ? 0f : Mathf.Clamp01(urgentBlend);
            float urgentPulse = 0.5f + 0.5f * Mathf.Sin(urgentPhase);
            float idlePulse = 0.5f + 0.5f * Mathf.Sin(pulseClock * 2.8f);
            bool hitT1 = shown.Threshold2 > 0f && shown.Value >= shown.Threshold2 - 0.01f;
            bool hitT2 = shown.Threshold3 > 0f && shown.Value >= shown.Threshold3 - 0.01f;

            var mb = HudMeshBuilder.Scratch;
            mb.Clear();

            // 1. Sculpted Midnight-Obsidian Well
            GradientBar.AddBarSpan(mb, xMin, xMax, yMin, yMax, skew, point, WellTop, WellTop, WellBot, WellBot);

            // 2. Nanaya Stack Fill (main body above the 3px bottom +1 fuse strip)
            float fuseH = compact ? 2.4f : 3.0f;
            float bodyYMax = yMax - fuseH;
            float fillW = usableW * stackFrac;
            if (fillW >= 1.5f)
            {
                float xFill = xMin + fillW;
                float fillPoint = stackFrac > 0.98f ? point : 0f;
                Color rightTop = hitT2 ? FillTier2Top : (hitT1 ? FillTier1Top : FillRightTop);
                if (tickFlash > 0.02f)
                    rightTop = Color.Lerp(rightTop, FlareIvory, tickFlash * tickFlash * 0.52f);

                GradientBar.AddBarSpan(mb, xMin, xFill, yMin, bodyYMax, skew * ((bodyYMax - yMin) / h), fillPoint,
                    FillLeftTop, rightTop, FillRightBot, FillLeftBot);

                // Subtle diagonal etched ribs across filled body.
                float stripeStep = compact ? 18f : 26f;
                var stripeCol = new Color(0.06f, 0.01f, 0.04f, 0.13f);
                float bodySkew = skew * ((bodyYMax - yMin) / h);
                for (float sx = xMin + stripeStep; sx < xFill - 8f; sx += stripeStep)
                {
                    float slant = Mathf.Max(4.5f, bodySkew + 3.5f);
                    mb.AddQuad(
                        new Vector2(sx + slant * 0.5f, yMin + 1f),
                        new Vector2(sx + slant * 0.5f + 4.0f, yMin + 1f),
                        new Vector2(sx - slant * 0.5f + 4.0f, bodyYMax - 0.5f),
                        new Vector2(sx - slant * 0.5f, bodyYMax - 0.5f),
                        stripeCol, stripeCol, stripeCol, stripeCol);
                }

                // Glass top highlight strip.
                float specA = 0.15f + 0.12f * tickFlash;
                var specTop = new Color(1f, 0.88f, 0.92f, specA);
                var specBot = new Color(1f, 0.88f, 0.92f, 0.01f);
                GradientBar.AddBarSpan(mb, xMin, xFill, yMin, yMin + (bodyYMax - yMin) * 0.42f, skew * 0.36f, fillPoint * 0.36f,
                    specTop, specTop, specBot, specBot);

                // Crisp leading meniscus line.
                if (stackFrac < 0.992f)
                {
                    var men = new Color(1f, 0.94f, 0.96f, 0.84f + 0.15f * tickFlash);
                    mb.AddQuad(
                        new Vector2(xFill - 1.8f + bodySkew * 0.5f, yMin),
                        new Vector2(xFill + bodySkew * 0.5f, yMin),
                        new Vector2(xFill - bodySkew * 0.5f, bodyYMax),
                        new Vector2(xFill - 1.8f - bodySkew * 0.5f, bodyYMax),
                        men, men, men, men);
                }
            }

            // 3. Subtle reference notches (Len floor, 50% Schizo baseline)
            if (!compact)
            {
                float halfSkew = skew * 0.5f;
                float x50 = xMin + usableW * 0.50f;
                mb.AddLine(new Vector2(x50 + halfSkew, yMin + 1f), new Vector2(x50 + halfSkew * 0.3f, yMin + 5.2f), 1.0f, new Color(1f, 0.72f, 0.80f, 0.44f));
                if (shown.Threshold1 > 0.5f && shown.Threshold1 < shown.Max - 0.5f)
                {
                    float xFl = xMin + usableW * (shown.Threshold1 / shown.Max);
                    mb.AddLine(new Vector2(xFl + halfSkew, yMin + 1f), new Vector2(xFl - halfSkew * 0.2f, bodyYMax), 1.35f, new Color(1f, 0.88f, 0.48f, 0.78f));
                }
            }

            // 4. Full-Width Bottom +1 Tick Fuse Bar (creeping left -> right from 0% to 100% until next +1 tick!)
            float fuseSkew = skew * (fuseH / h);
            float fuseXShift = -skew * 0.5f * ((bodyYMax - yMin) / h);
            float fX0 = xMin + fuseXShift;
            float fX1 = xMax + fuseXShift;
            var fuseBg = new Color(0.04f, 0.015f, 0.05f, 0.94f);
            GradientBar.AddBarSpan(mb, fX0, fX1, bodyYMax, yMax, fuseSkew, 0f, fuseBg, fuseBg, fuseBg, fuseBg);
            mb.AddLine(new Vector2(fX0 + fuseSkew * 0.5f, bodyYMax), new Vector2(fX1 + fuseSkew * 0.5f, bodyYMax), 0.75f, new Color(0.85f, 0.38f, 0.52f, 0.24f));

            float fuseW = Mathf.Max(0f, (fX1 - fX0) * tickFrac);
            if (fuseW >= 1.2f)
            {
                Color fL, fR;
                if (!tickRunning && !atMax)
                {
                    fL = FusePaused;
                    fR = FusePaused;
                }
                else
                {
                    Color normL = FuseNormalLeft;
                    Color normR = Color.Lerp(FuseNormalRight, FlareIvory, tickFlash * 0.75f);
                    if (uMix > 0.005f)
                    {
                        Color urgL = Color.Lerp(FuseUrgentLeft, FuseUrgentRight, 0.10f + 0.16f * urgentPulse);
                        Color urgR = Color.Lerp(FuseUrgentRight, FlareIvory, 0.10f + 0.22f * urgentPulse);
                        fL = Color.Lerp(normL, urgL, uMix);
                        fR = Color.Lerp(normR, urgR, uMix);
                    }
                    else
                    {
                        fL = normL;
                        fR = normR;
                    }
                }
                GradientBar.AddBarSpan(mb, fX0, fX0 + fuseW, bodyYMax + 0.3f, yMax - 0.3f, fuseSkew, 0f, fL, fR, fR, fL);

                if (tickRunning && !atMax && tickFrac < 0.996f)
                {
                    var sparkPos = new Vector2(fX0 + fuseW, (bodyYMax + yMax) * 0.5f);
                    float glowR = Mathf.Lerp(3.2f, 4.2f + 1.2f * urgentPulse, uMix);
                    Color normGlow = new Color(1f, 0.38f, 0.62f, 0.38f);
                    Color urgGlow = new Color(1f, 0.78f, 0.28f, 0.42f + 0.18f * urgentPulse);
                    mb.AddDisc(sparkPos, glowR, Color.Lerp(normGlow, urgGlow, uMix), segments: 10);
                    mb.AddDiamond(sparkPos, Mathf.Lerp(1.75f, 2.2f, uMix), FlareIvory);
                }
            }

            // 5. Right-Side Live +1 Tick Countdown Pill (with radial clock dial / pause bars)
            if (!compact)
                DrawTickPill(mb, xMax, yMin, bodyYMax, skew, tickFrac, uMix, urgentPulse, atMax);

            // 6. Outer Sculpted Blade Frame
            int tc = GradientBar.BuildTrackOutline(xMin, xMax, yMin, yMax, skew, point, trackPts);
            mb.AddClosedPolygonOutline(trackPts, tc, 2.4f, new Color(0f, 0f, 0f, 0.88f));
            Color baseBorder = Color.Lerp(BorderNormal, FlareIvory, tickFlash * 0.65f + (hitT2 ? 0.22f * idlePulse : 0f));
            Color urgBorder = Color.Lerp(BorderUrgent, FlareIvory, 0.08f + 0.22f * urgentPulse);
            Color borderCol = Color.Lerp(baseBorder, urgBorder, uMix);
            mb.AddClosedPolygonOutline(trackPts, tc, 1.25f, borderCol);

            if (isChaldea)
            {
                Color topRule = Color.Lerp(
                    new Color(1f, 0.46f, 0.60f, 0.55f),
                    new Color(1f, 0.84f, 0.42f, 0.72f),
                    uMix);
                mb.AddLine(new Vector2(xMin + 2f, yMin + 0.5f), new Vector2(xMax - 2f, yMin + 0.5f), 1.0f, topRule);
            }
            else if (isGrimoire && !compact)
            {
                mb.AddDiamond(new Vector2(xMin, cy), 2.4f, borderCol);
                mb.AddDiamond(new Vector2(xMax + point, cy), 2.6f, borderCol);
            }

            // 7. Top-Edge Milestone Death-Point Jewels at 80 and 90 (clear of the right countdown pill!)
            if (!compact)
            {
                if (shown.Threshold2 > 0f && shown.Threshold2 < shown.Max)
                    DrawMilestoneJewel(mb, xMin + usableW * (shown.Threshold2 / shown.Max) + skew * 0.5f, yMin + 0.6f, hitT1, isPeak: false, idlePulse);
                if (shown.Threshold3 > 0f && shown.Threshold3 < shown.Max)
                    DrawMilestoneJewel(mb, xMin + usableW * (shown.Threshold3 / shown.Max) + skew * 0.5f, yMin + 0.6f, hitT2, isPeak: true, idlePulse);
            }

            // 8. Left Focal Nanaya Crescent Medallion (aligned vertically with Bloodlust medallion below!)
            float emblemR = compact ? 6.4f : 8.6f;
            var emblemCenter = new Vector2(xMin + (compact ? 9.5f : 13.5f), cy);
            DrawLeftCrescentEmblem(mb, emblemCenter, emblemR, hitT1, hitT2, uMix, urgentPulse, idlePulse);

            // 9. Diagonal Blade-Slash Sweep on +1 Tick Fire
            if (tickFlash > 0.02f)
            {
                float u = 1f - tickFlash;
                float sweep = Mathf.Clamp01(u / 0.48f);
                float tail = Mathf.Clamp01((u - 0.16f) / 0.48f);
                float slashA = tickFlash * tickFlash;
                var sStart = new Vector2(xMin + 4f, yMax - 1f);
                var sEnd = new Vector2(xMax + point - 2f, yMin + 1f);
                LocalIllusionTsukihimeRenderer.AddTintedNeedle(
                    mb,
                    Vector2.Lerp(sStart, sEnd, tail),
                    Vector2.Lerp(sStart, sEnd, sweep),
                    Mathf.Lerp(2.8f, 0.7f, u),
                    slashA,
                    FillTier1Top,
                    Color.white);
            }

            mb.Flush(ctx);
        }

        void DrawMilestoneJewel(HudMeshBuilder mb, float x, float y, bool reached, bool isPeak, float pulse)
        {
            var c = new Vector2(x, y);
            if (reached)
            {
                Color accent = isPeak ? Tier2Gold : FillTier1Top;
                mb.AddDisc(c, 4.4f, new Color(accent.r, accent.g, accent.b, 0.34f + 0.18f * pulse), segments: 10);
                mb.AddDiamond(c, 2.7f, accent);
                mb.AddDisc(c, 0.95f, FlareIvory, segments: 8);
            }
            else
            {
                mb.AddDiamond(c, 2.3f, new Color(0.08f, 0.03f, 0.07f, 0.94f));
                mb.AddRing(c, 2.4f, 0.75f, new Color(0.88f, 0.54f, 0.64f, 0.56f), segments: 4);
            }
        }

        void DrawLeftCrescentEmblem(HudMeshBuilder mb, Vector2 c, float r, bool hitT1, bool hitT2, float uMix, float urgentPulse, float idlePulse)
        {
            float baseAuraA = 0.14f + (hitT1 ? 0.12f : 0f) + (hitT2 ? 0.12f * idlePulse : 0f) + 0.30f * tickFlash;
            float urgAuraA = 0.24f + 0.14f * urgentPulse;
            Color auraCol = Color.Lerp(
                new Color(0.96f, 0.16f, 0.34f, baseAuraA),
                new Color(1f, 0.68f, 0.24f, urgAuraA),
                uMix);
            mb.AddDisc(c, r + 2.6f + tickFlash * 3.4f, auraCol, segments: 18);

            mb.AddDisc(c, r, HudTheme.Hex(0x11050E, 0.97f), segments: 20);
            Color baseRing = Color.Lerp(BorderNormal, FlareIvory, tickFlash * 0.70f);
            Color urgRing = Color.Lerp(BorderUrgent, FlareIvory, 0.10f + 0.22f * urgentPulse);
            Color ringCol = Color.Lerp(baseRing, urgRing, uMix);
            mb.AddRing(c, r, 1.30f, ringCol, segments: 24);

            float s = r / 8.6f;
            // Inverted Nanaya crimson crescent + razor diagonal blade glint + glowing Death-Point core.
            Color cresCol = Color.Lerp(FillTier1Top, BorderUrgent, 0.55f * uMix);
            mb.AddArc(c, 5.1f * s, 1.55f * s, 118f, 128f, cresCol, segments: 14);
            mb.AddArc(c, 5.0f * s, 0.65f * s, 140f, 84f, new Color(1f, 0.92f, 0.90f, 0.85f), segments: 10);
            LocalIllusionTsukihimeRenderer.AddTintedNeedle(
                mb,
                c + new Vector2(-5.4f * s, 5.2f * s),
                c + new Vector2(5.6f * s, -5.2f * s),
                0.95f * s,
                0.78f + 0.22f * tickFlash,
                FillTier1Top,
                Color.white);
            mb.AddDiamond(c + new Vector2(0.8f * s, -0.8f * s), 1.85f * s, Color.Lerp(FlareIvory, BorderUrgent, uMix));

            if (tickFlash > 0.02f)
            {
                float u = 1f - tickFlash;
                mb.AddRing(c, r + u * 11f, Mathf.Lerp(1.8f, 0.5f, u), new Color(1f, 0.46f, 0.60f, tickFlash * 0.85f), segments: 20);
            }
        }

        void DrawTickPill(
            HudMeshBuilder mb, float xMax, float yMin, float bodyYMax,
            float skew, float tickFrac, float uMix, float urgentPulse, bool atMax)
        {
            float pX1 = xMax - 4f;
            float pX0 = pX1 - PillWidth;
            float pY0 = yMin + 1.8f;
            float pY1 = bodyYMax - 1.2f;
            float pCy = (pY0 + pY1) * 0.5f;
            float pillSkew = skew * 0.62f;

            Color normBg = !tickRunning && !atMax
                ? new Color(0.07f, 0.07f, 0.11f, 0.90f)
                : new Color(0.09f, 0.03f, 0.07f, 0.92f);
            Color bg = Color.Lerp(normBg, new Color(0.16f, 0.06f, 0.04f, 0.93f), uMix);
            Color normEdge = !tickRunning && !atMax
                ? new Color(0.54f, 0.52f, 0.68f, 0.56f)
                : new Color(0.96f, 0.34f, 0.52f, 0.68f);
            Color urgEdge = Color.Lerp(BorderUrgent, FlareIvory, 0.08f + 0.24f * urgentPulse);
            Color edge = tickFlash > 0.2f
                ? Color.Lerp(BorderUrgent, FlareIvory, tickFlash)
                : Color.Lerp(normEdge, urgEdge, uMix);

            GradientBar.AddBarSpan(mb, pX0, pX1, pY0, pY1, pillSkew, 0f, bg, bg, bg, bg);
            int pc = GradientBar.BuildTrackOutline(pX0, pX1, pY0, pY1, pillSkew, 0f, trackPts);
            mb.AddClosedPolygonOutline(trackPts, pc, 1.0f, edge);

            // Procedural Radial Countdown Dial on the pill's left inner edge.
            var dialC = new Vector2(pX0 + 10.5f + pillSkew * 0.12f, pCy);
            float dialR = 5.0f;
            mb.AddDisc(dialC, dialR + 0.6f, new Color(0.03f, 0.01f, 0.04f, 0.85f), segments: 16);
            mb.AddRing(dialC, dialR, 1.25f, new Color(0.45f, 0.26f, 0.36f, 0.45f), segments: 18);

            if (!tickRunning && !atMax)
            {
                // Vector pause symbol (||) inside dimmed dial so player immediately sees timer is paused.
                var pCol = new Color(0.74f, 0.72f, 0.86f, 0.90f);
                mb.AddLine(dialC + new Vector2(-1.6f, -2.5f), dialC + new Vector2(-1.6f, 2.5f), 1.35f, pCol);
                mb.AddLine(dialC + new Vector2(1.6f, -2.5f), dialC + new Vector2(1.6f, 2.5f), 1.35f, pCol);
            }
            else
            {
                // Clockwise radial arc starting from top (-90 deg) sweeping 0 -> 360 deg as next +1 approaches!
                float sweep = Mathf.Clamp(tickFrac * 360f, 8f, 360f);
                Color normArc = Color.Lerp(FuseNormalRight, FlareIvory, tickFlash * 0.70f);
                Color urgArc = Color.Lerp(FuseUrgentLeft, FuseUrgentRight, 0.55f + 0.35f * urgentPulse);
                Color arcCol = Color.Lerp(normArc, urgArc, uMix);
                mb.AddArc(dialC, dialR, 1.85f, -90f, sweep, arcCol, segments: 20);
                // Bright center dot + leading tip bead
                float tipRad = (-90f + sweep) * Mathf.Deg2Rad;
                var tipPt = dialC + new Vector2(Mathf.Cos(tipRad) * dialR, Mathf.Sin(tipRad) * dialR);
                mb.AddDisc(tipPt, Mathf.Lerp(1.15f, 1.40f, uMix), FlareIvory, segments: 8);
                mb.AddDisc(dialC, 1.35f, Color.Lerp(arcCol, BorderUrgent, uMix), segments: 8);
            }
        }
    }
}
