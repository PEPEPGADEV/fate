using System.Globalization;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Bespoke Tsukihime-styled round bloodlust vessel for <see cref="ResourceBarStyle.Bloodlust"/>:
    /// displays round damage progress toward the quota alongside the alternative hero-kill condition,
    /// shifting unmistakably from restless arterial crimson (blood-drop seal) to radiant ceremonial gold
    /// (luminous checkmark seal + sealing slash sweep) once sated for the round.
    /// Zero per-frame allocations (uses <see cref="HudMeshBuilder.Scratch"/> and integer-cached labels).
    /// </summary>
    internal sealed class BloodlustResourceBar : VisualElement
    {
        const float CompactWidthThreshold = 290f;
        const float FullBadgeWidthThreshold = 450f;
        const float GainFlashDuration = 0.34f;
        const float CompleteFlashDuration = 0.68f;
        const float SatedBlendSpeed = 3.4f;

        // Unfulfilled arterial-blood palette (dark obsidian well + deep arterial crimson fill).
        static readonly Color WellDarkTop = HudTheme.Hex(0x0B040B);
        static readonly Color WellDarkBot = HudTheme.Hex(0x1A0812);
        static readonly Color BloodLeftTop = HudTheme.Hex(0x64091B);
        static readonly Color BloodLeftBot = HudTheme.Hex(0x36040E);
        static readonly Color BloodRightTop = HudTheme.Hex(0xEE1E40);
        static readonly Color BloodRightBot = HudTheme.Hex(0xA40C28);
        static readonly Color BloodHotTip = HudTheme.Hex(0xFF4B64);
        static readonly Color BloodBorderDim = HudTheme.Hex(0xAE1D36);
        static readonly Color BloodBorderBright = HudTheme.Hex(0xFA3854);
        static readonly Color BloodSurge = HudTheme.Hex(0xFF566B, 0.48f);
        static readonly Color CrimsonFlare = HudTheme.Hex(0xFFF3DC);

        // Fulfilled ceremonial moon-gold + jade-ivory seal palette (instant peripheral contrast vs red & green bars).
        static readonly Color SatedWellTop = HudTheme.Hex(0x1A1208);
        static readonly Color SatedWellBot = HudTheme.Hex(0x2A1D0B);
        static readonly Color GoldLeftTop = HudTheme.Hex(0x8C5F1A);
        static readonly Color GoldLeftBot = HudTheme.Hex(0x55360C);
        static readonly Color GoldRightTop = HudTheme.Hex(0xF5CD64);
        static readonly Color GoldRightBot = HudTheme.Hex(0xAE761D);
        static readonly Color GoldBorder = HudTheme.Hex(0xFFE28C);
        static readonly Color CheckMintGlow = HudTheme.Hex(0x5CF0A8, 0.54f);
        static readonly Color CheckIvory = HudTheme.Hex(0xFFFDF2);

        // Typography hues.
        static readonly Color TitleCrimson = HudTheme.Hex(0xFFD8DF);
        static readonly Color TitleGold = HudTheme.Hex(0xFFF6D8);
        static readonly Color ValueCrimson = HudTheme.Hex(0xFFF9F9);
        static readonly Color ValueUrgent = HudTheme.Hex(0xFFE4AE);
        static readonly Color ValueGold = HudTheme.Hex(0xFFFDF2);
        static readonly Color BadgeCrimson = HudTheme.Hex(0xFFC2CB);
        static readonly Color BadgeGold = HudTheme.Hex(0xCAFFDC);

        readonly Vector2[] trackPts = new Vector2[6];
        readonly Vector2[] checkPts = new Vector2[3];
        readonly Label titleLabel;
        readonly Label valueLabel;
        readonly Label badgeLabel;

        ResourceBarState shown;
        int trackedUnitId = int.MinValue;
        bool initialized;
        bool isSated;
        bool damageDone;
        bool killDone;
        float visualFrac;
        float satedBlend;
        float gainFlash;
        float completeFlash;
        float pulseClock;
        float hungerPhase;
        float lastWidth = -1f;
        float lastHeight = -1f;
        int lastLayoutStyle = -1;
        int lastDealtInt = -1;
        int lastMaxInt = -1;
        int lastBonusTenths = -1;
        int lastModeKey = -1;
        bool lastCompact;
        bool lastFullBadge;

        internal bool HasState => initialized && shown.Style == ResourceBarStyle.Bloodlust && shown.Max > 0f;
        internal ResourceBarState CurrentState => shown;

        public BloodlustResourceBar()
        {
            name = "bloodlust-resource-bar";
            pickingMode = PickingMode.Position;
            HudStyleEngine.RegisterPainted(this);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (initialized) SyncLabels();
                MarkDirtyRepaint();
            });

            titleLabel = MakeLabel("bloodlust-title", TextAnchor.MiddleLeft, 9.5f, 0.9f);
            titleLabel.style.left = 29f;
            Add(titleLabel);

            valueLabel = MakeLabel("bloodlust-value", TextAnchor.MiddleCenter, 10.5f, 0.5f);
            Add(valueLabel);

            badgeLabel = MakeLabel("bloodlust-badge", TextAnchor.MiddleRight, 8.8f, 0.4f);
            Add(badgeLabel);
        }

        static Label MakeLabel(string elementName, TextAnchor align, float fontSize, float letterSpacing)
        {
            var lbl = new Label { name = elementName, pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("resource-label");
            lbl.style.position = Position.Absolute;
            lbl.style.top = 0f;
            lbl.style.bottom = 0f;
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
            gainFlash = 0f;
            completeFlash = 0f;
            satedBlend = 0f;
            visualFrac = 0f;
            hungerPhase = 0f;
            lastModeKey = -1;
            lastDealtInt = -1;
            lastMaxInt = -1;
            lastBonusTenths = -1;
        }

        public void Show(in ResourceBarState state, int unitId, bool paused = false)
        {
            bool unitChanged = !initialized || unitId != trackedUnitId;
            int bonusMask = Mathf.RoundToInt(state.Reserve);
            bool nextDamageDone = (bonusMask & 1) != 0;
            bool nextKillDone = (bonusMask & 2) != 0;
            bool nextSated = nextDamageDone && nextKillDone;
            float maxVal = Mathf.Max(1f, state.Max);
            float rawFrac = Mathf.Clamp01(state.Value / maxVal);
            float targetFrac = nextDamageDone ? 1f : rawFrac;
            float dt = paused ? 0f : Mathf.Min(0.05f, Time.unscaledDeltaTime);

            if (unitChanged)
            {
                trackedUnitId = unitId;
                initialized = true;
                isSated = nextSated;
                damageDone = nextDamageDone;
                killDone = nextKillDone;
                visualFrac = targetFrac;
                satedBlend = nextSated ? 1f : 0f;
                gainFlash = 0f;
                completeFlash = 0f;
            }
            else
            {
                bool justCompleted = (!damageDone && nextDamageDone) || (!killDone && nextKillDone);
                bool justReset = (damageDone && !nextDamageDone) || (killDone && !nextKillDone) || (!nextDamageDone && state.Value + 1f < shown.Value);
                if (justCompleted)
                {
                    completeFlash = 1f;
                    gainFlash = 1f;
                }
                else if (justReset)
                {
                    visualFrac = targetFrac;
                    satedBlend = 0f;
                    gainFlash = 0f;
                    completeFlash = 0f;
                }
                else if (!nextDamageDone && state.Value > shown.Value + 0.5f)
                {
                    gainFlash = 1f;
                }

                isSated = nextSated;
                damageDone = nextDamageDone;
                killDone = nextKillDone;
            }

            shown = state;

            if (!paused)
            {
                pulseClock = Mathf.Repeat(pulseClock + dt, 628.3185f);
                hungerPhase = Mathf.Repeat(hungerPhase + dt * (2.6f + targetFrac * 2.2f), Mathf.PI * 2f);
                if (gainFlash > 0f)
                    gainFlash = Mathf.Max(0f, gainFlash - dt / GainFlashDuration);
                if (completeFlash > 0f)
                    completeFlash = Mathf.Max(0f, completeFlash - dt / CompleteFlashDuration);

                float blendTarget = isSated ? 1f : 0f;
                satedBlend = Mathf.MoveTowards(satedBlend, blendTarget, dt * SatedBlendSpeed);

                if (targetFrac > visualFrac)
                    visualFrac = Mathf.MoveTowards(visualFrac, targetFrac, Mathf.Max(0.45f, (targetFrac - visualFrac) * 6.5f) * dt);
                else
                    visualFrac = targetFrac;
            }
            else if (unitChanged)
            {
                visualFrac = targetFrac;
                satedBlend = isSated ? 1f : 0f;
            }

            SyncLabels();
            MarkDirtyRepaint();
        }

        /// <summary>Deterministic state snap for offline editor previews/snapshots.</summary>
        internal void SnapForPreview(in ResourceBarState state, float previewClock = 0f, float previewGainFlash = 0f, float previewCompleteFlash = 0f)
        {
            shown = state;
            initialized = true;
            trackedUnitId = 1;
            int bonusMask = Mathf.RoundToInt(state.Reserve);
            damageDone = (bonusMask & 1) != 0;
            killDone = (bonusMask & 2) != 0;
            isSated = damageDone && killDone;
            float maxVal = Mathf.Max(1f, state.Max);
            visualFrac = damageDone ? 1f : Mathf.Clamp01(state.Value / maxVal);
            satedBlend = isSated ? 1f : 0f;
            pulseClock = Mathf.Repeat(previewClock, 628.3185f);
            hungerPhase = Mathf.Repeat(previewClock * (2.6f + visualFrac * 2.2f), Mathf.PI * 2f);
            gainFlash = Mathf.Clamp01(previewGainFlash);
            completeFlash = Mathf.Clamp01(previewCompleteFlash);
            lastModeKey = -1;
            SyncLabels();
            MarkDirtyRepaint();
        }

        static float ResolvePillWidth(bool sated, bool fullBadge) =>
            sated ? 78f : (fullBadge ? 126f : 90f);

        void SyncLabels()
        {
            float w = contentRect.width;
            if (float.IsNaN(w) || w <= 1f) w = resolvedStyle.width;
            if (float.IsNaN(w) || w <= 1f) w = 396f;

            float h = contentRect.height;
            if (float.IsNaN(h) || h <= 1f) h = resolvedStyle.height;
            if (float.IsNaN(h) || h <= 1f) h = 24f;

            var style = HudStyleEngine.Current.Style;
            bool compact = w < CompactWidthThreshold;
            bool fullBadge = w >= FullBadgeWidthThreshold;
            int dealtInt = Mathf.Clamp(Mathf.FloorToInt(shown.Value + 0.001f), 0, Mathf.Max(1, Mathf.RoundToInt(shown.Max)));
            int maxInt = Mathf.Max(1, Mathf.RoundToInt(shown.Max));
            int bonusTenths = Mathf.Max(0, Mathf.RoundToInt(shown.Threshold1 * 10f));
            bool highProgress = !damageDone && maxInt > 0 && dealtInt >= maxInt * 0.72f;
            int modeKey = (damageDone ? 1 : 0) | (killDone ? 2 : 0) | (highProgress ? 4 : 0);

            bool layoutChanged = Mathf.Abs(w - lastWidth) > 1.0f || Mathf.Abs(h - lastHeight) > 1.0f
                || (int)style != lastLayoutStyle || compact != lastCompact || fullBadge != lastFullBadge;
            bool dataChanged = modeKey != lastModeKey || dealtInt != lastDealtInt || maxInt != lastMaxInt || bonusTenths != lastBonusTenths;
            if (!layoutChanged && !dataChanged) return;

            lastWidth = w;
            lastHeight = h;
            lastLayoutStyle = (int)style;
            lastCompact = compact;
            lastFullBadge = fullBadge;
            lastModeKey = modeKey;
            lastDealtInt = dealtInt;
            lastMaxInt = maxInt;
            lastBonusTenths = bonusTenths;

            string bonusStr = FormatBonusSec(bonusTenths);

            if (compact)
            {
                HudChrome.SetDisplay(titleLabel, DisplayStyle.None);
                HudChrome.SetDisplay(badgeLabel, DisplayStyle.None);
                valueLabel.style.left = 20f;
                valueLabel.style.right = 4f;
                valueLabel.style.fontSize = 8.5f;
                valueLabel.style.letterSpacing = 0.25f;
                string doubleBonusStr = FormatBonusSec(bonusTenths * 2);
                valueLabel.text = isSated
                    ? $"ОБА · +{doubleBonusStr}"
                    : killDone
                        ? $"{FormatSpacedInt(dealtInt)} / {FormatSpacedInt(maxInt)} · УБ. ✓"
                        : damageDone
                            ? $"УРОН ✓ · УБИЙСТВО +{bonusStr}"
                            : $"{FormatSpacedInt(dealtInt)} / {FormatSpacedInt(maxInt)}";
                valueLabel.style.color = isSated ? ValueGold : ((damageDone || killDone || highProgress) ? ValueUrgent : ValueCrimson);
                return;
            }

            HudChrome.SetDisplay(titleLabel, DisplayStyle.Flex);
            HudChrome.SetDisplay(badgeLabel, DisplayStyle.Flex);

            GradientBar.ComputeSculptedTrackBounds(w, h, style, compact: false, out float skew, out _, out float xMin, out float xMax);
            float pillW = ResolvePillWidth(isSated, fullBadge);
            float pX1 = xMax - 4f;
            float pX0 = pX1 - pillW;

            // Keep title neatly anchored right of the circular seal medallion.
            titleLabel.style.left = xMin + 26f;
            titleLabel.text = isSated ? "ЖАЖДА УТОЛЕНА" : "ЖАЖДА КРОВИ";
            titleLabel.style.color = isSated ? TitleGold : TitleCrimson;

            // Keep right pill text strictly inside [pX0 + 18 .. pX1 - 6] across all 3 HUD styles.
            float badgeRightInset = Mathf.Max(6f, (w - pX1) + 6f + skew * 0.22f);
            badgeLabel.style.right = badgeRightInset;
            if (isSated)
            {
                badgeLabel.text = $"+{FormatBonusSec(bonusTenths * 2)} К БАЗЕ";
                badgeLabel.style.color = BadgeGold;
                valueLabel.text = "УРОН + УБИЙСТВО";
                valueLabel.style.color = ValueGold;
            }
            else if (killDone)
            {
                badgeLabel.text = fullBadge ? $"УБИЙСТВО ✓ · +{bonusStr}" : "УБИЙСТВО ✓";
                badgeLabel.style.color = BadgeGold;
                valueLabel.text = $"{FormatSpacedInt(dealtInt)} / {FormatSpacedInt(maxInt)}";
                valueLabel.style.color = highProgress ? ValueUrgent : ValueCrimson;
            }
            else if (damageDone)
            {
                badgeLabel.text = fullBadge ? $"УБИЙСТВО · +{bonusStr}" : "УБИЙСТВО";
                badgeLabel.style.color = BadgeCrimson;
                valueLabel.text = $"УРОН ✓ · +{bonusStr}";
                valueLabel.style.color = ValueGold;
            }
            else
            {
                badgeLabel.text = fullBadge ? $"И УБИЙСТВО · +{bonusStr}" : "И УБИЙСТВО";
                badgeLabel.style.color = BadgeCrimson;
                valueLabel.text = $"{FormatSpacedInt(dealtInt)} / {FormatSpacedInt(maxInt)}";
                valueLabel.style.color = highProgress ? ValueUrgent : ValueCrimson;
            }

            float titleReserve = xMin + (isSated ? 124f : 112f);
            float rightReserve = Mathf.Max(pillW + 14f, (w - pX0) + 6f);
            valueLabel.style.left = titleReserve;
            valueLabel.style.right = rightReserve;
            valueLabel.style.fontSize = 10.5f;
            valueLabel.style.letterSpacing = 0.5f;
        }

        static string FormatBonusSec(int bonusTenths)
        {
            if (bonusTenths <= 0) return "5 с";
            if (bonusTenths % 10 == 0) return $"{bonusTenths / 10} с";
            return $"{(bonusTenths * 0.1f).ToString("0.#", CultureInfo.InvariantCulture)} с";
        }

        static string FormatSpacedInt(int value)
        {
            if (value < 1000) return HudFormat.Int(value);
            return value.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 12f || rect.height <= 4f) return;

            ref readonly var spec = ref HudStyleEngine.Current;
            bool isGrimoire = spec.Style == HudVisualStyle.Grimoire;
            bool isChaldea = spec.Style == HudVisualStyle.Chaldea;
            bool compact = rect.width < CompactWidthThreshold;
            bool fullBadge = rect.width >= FullBadgeWidthThreshold;

            GradientBar.ComputeSculptedTrackBounds(rect.width, rect.height, spec.Style, compact, out float skew, out float point, out float xMinOff, out float xMaxOff);
            float xMin = rect.xMin + xMinOff;
            float xMax = rect.xMin + xMaxOff;
            float yMin = rect.yMin + 1f;
            float yMax = rect.yMax - 1f;
            float usableW = Mathf.Max(8f, xMax - xMin);
            float h = Mathf.Max(8f, yMax - yMin);
            float cy = (yMin + yMax) * 0.5f;

            float sT = Mathf.Clamp01(satedBlend);
            float targetFrac = damageDone ? 1f : Mathf.Clamp01(shown.Max > 0f ? shown.Value / shown.Max : 0f);
            float fillFrac = Mathf.Clamp01(Mathf.Lerp(visualFrac, 1f, sT));
            float hungerPulse = 0.5f + 0.5f * Mathf.Sin(hungerPhase);
            float calmPulse = 0.5f + 0.5f * Mathf.Sin(pulseClock * 2.0f);

            var mb = HudMeshBuilder.Scratch;
            mb.Clear();

            // 1. Sculpted Obsidian Well + Subtle Inner Hunger Ember
            Color wellTop = Color.Lerp(WellDarkTop, SatedWellTop, sT);
            Color wellBot = Color.Lerp(WellDarkBot, SatedWellBot, sT);
            GradientBar.AddBarSpan(mb, xMin, xMax, yMin, yMax, skew, point, wellTop, wellTop, wellBot, wellBot);

            if (sT < 0.99f)
            {
                float emberA = (1f - sT) * (0.16f + 0.12f * hungerPulse + 0.18f * gainFlash);
                var emberTop = new Color(0.72f, 0.06f, 0.15f, 0f);
                var emberBot = new Color(0.72f, 0.06f, 0.15f, emberA);
                GradientBar.AddBarSpan(mb, xMin, xMax, cy - h * 0.10f, yMax, skew * 0.55f, point * 0.5f, emberTop, emberTop, emberBot, emberBot);
            }

            // 2. Surge Preview Behind Catching-Up Blood Fill
            if (!isSated && targetFrac > fillFrac + 0.003f)
            {
                float surgeX = xMin + usableW * targetFrac;
                GradientBar.AddBarSpan(mb, xMin, surgeX, yMin, yMax, skew, targetFrac > 0.98f ? point : 0f,
                    BloodSurge, BloodSurge, BloodSurge, BloodSurge);
            }

            // 3. Primary Fill (Arterial Blood Crimson -> Ceremonial Moon-Gold on Completion)
            float fillW = usableW * fillFrac;
            if (fillW >= 1.5f)
            {
                float xFill = xMin + fillW;
                float fillPoint = fillFrac > 0.98f ? point : 0f;

                Color hotBloodTop = Color.Lerp(BloodRightTop, BloodHotTip, Mathf.Clamp01(gainFlash * 0.80f + Mathf.Max(0f, fillFrac - 0.70f) * 1.2f));
                Color lt = Color.Lerp(BloodLeftTop, GoldLeftTop, sT);
                Color lb = Color.Lerp(BloodLeftBot, GoldLeftBot, sT);
                Color rt = Color.Lerp(hotBloodTop, GoldRightTop, sT);
                Color rb = Color.Lerp(BloodRightBot, GoldRightBot, sT);

                if (completeFlash > 0.01f)
                {
                    float flashMix = completeFlash * completeFlash * 0.55f;
                    lt = Color.Lerp(lt, CrimsonFlare, flashMix);
                    rt = Color.Lerp(rt, CrimsonFlare, flashMix);
                }

                GradientBar.AddBarSpan(mb, xMin, xFill, yMin, yMax, skew, fillPoint, lt, rt, rb, lb);

                // Subtle diagonal etched blood-vein/filigree texture ribs across the filled body.
                float stripeStep = compact ? 18f : 26f;
                Color stripeCol = sT > 0.5f
                    ? new Color(1f, 0.95f, 0.72f, 0.085f)
                    : new Color(0.05f, 0.01f, 0.02f, 0.14f);
                for (float sx = xMin + stripeStep; sx < xFill - 8f; sx += stripeStep)
                {
                    float slant = Mathf.Max(5f, skew + 4f);
                    mb.AddQuad(
                        new Vector2(sx + slant * 0.5f, yMin + 1f),
                        new Vector2(sx + slant * 0.5f + 4.5f, yMin + 1f),
                        new Vector2(sx - slant * 0.5f + 4.5f, yMax - 1f),
                        new Vector2(sx - slant * 0.5f, yMax - 1f),
                        stripeCol, stripeCol, stripeCol, stripeCol);
                }

                // Liquid specular top highlight band.
                float specA = Mathf.Lerp(0.16f + 0.08f * gainFlash, 0.24f, sT);
                Color specTop = Color.Lerp(new Color(1f, 0.86f, 0.88f, specA), new Color(1f, 0.98f, 0.86f, specA), sT);
                Color specBot = new Color(specTop.r, specTop.g, specTop.b, 0.01f);
                GradientBar.AddBarSpan(mb, xMin, xFill, yMin, yMin + h * 0.40f, skew * 0.40f, fillPoint * 0.40f, specTop, specTop, specBot, specBot);

                // Calm periodic traveling lunar-gold sheen sweep once sated.
                if (sT > 0.75f && !compact)
                {
                    float cycle = Mathf.Repeat(pulseClock * 0.26f, 1f);
                    if (cycle < 0.34f)
                    {
                        float sweepT = cycle / 0.34f;
                        float cxSheen = Mathf.Lerp(xMin + 24f, xMax - 20f, sweepT);
                        float sheenHalf = 22f;
                        float sA = Mathf.Sin(sweepT * Mathf.PI) * 0.19f * sT;
                        var zero = new Color(1f, 0.97f, 0.82f, 0f);
                        var mid = new Color(1f, 0.97f, 0.82f, sA);
                        float sl = skew + 6f;
                        mb.AddQuad(
                            new Vector2(Mathf.Max(xMin, cxSheen - sheenHalf) + sl * 0.5f, yMin),
                            new Vector2(cxSheen + sl * 0.5f, yMin),
                            new Vector2(cxSheen - sl * 0.5f, yMax),
                            new Vector2(Mathf.Max(xMin, cxSheen - sheenHalf) - sl * 0.5f, yMax),
                            zero, mid, mid, zero);
                        mb.AddQuad(
                            new Vector2(cxSheen + sl * 0.5f, yMin),
                            new Vector2(Mathf.Min(xMax, cxSheen + sheenHalf) + sl * 0.5f, yMin),
                            new Vector2(Mathf.Min(xMax, cxSheen + sheenHalf) - sl * 0.5f, yMax),
                            new Vector2(cxSheen - sl * 0.5f, yMax),
                            mid, zero, zero, mid);
                    }
                }

                // Glowing leading meniscus blade edge + Death-Point diamond while actively filling.
                if (fillFrac < 0.992f && sT < 0.5f)
                {
                    float edgeX = xFill;
                    var meniscus = new Color(1f, 0.92f, 0.94f, 0.84f + 0.15f * gainFlash);
                    mb.AddQuad(
                        new Vector2(edgeX - 2.0f + skew * 0.5f, yMin),
                        new Vector2(edgeX + skew * 0.5f, yMin),
                        new Vector2(edgeX - skew * 0.5f, yMax),
                        new Vector2(edgeX - 2.0f - skew * 0.5f, yMax),
                        meniscus, meniscus, meniscus, meniscus);

                    var tipCenter = new Vector2(edgeX, cy);
                    mb.AddDisc(tipCenter, 5.4f + gainFlash * 3.4f, new Color(1f, 0.20f, 0.34f, 0.30f + 0.28f * gainFlash), segments: 12);
                    mb.AddDiamond(tipCenter, 2.5f + gainFlash * 1.1f, CrimsonFlare);
                }
            }

            // 4. Quarter Milestone Notches (25%, 50%, 75%) while unfulfilled
            if (sT < 0.95f && !compact)
            {
                float tickAlpha = (1f - sT) * 0.54f;
                float halfSkew = skew * 0.5f;
                var minorTick = new Color(0.96f, 0.52f, 0.60f, tickAlpha * 0.58f);
                var majorTick = new Color(1.00f, 0.72f, 0.76f, tickAlpha * 0.86f);
                for (int q = 1; q <= 3; q++)
                {
                    float tx = xMin + usableW * (q * 0.25f);
                    bool mid = q == 2;
                    mb.AddLine(new Vector2(tx + halfSkew, yMin + 1f), new Vector2(tx + halfSkew * 0.25f, yMin + (mid ? 6.0f : 4.2f)), mid ? 1.25f : 0.95f, mid ? majorTick : minorTick);
                    mb.AddLine(new Vector2(tx - halfSkew * 0.25f, yMax - (mid ? 6.0f : 4.2f)), new Vector2(tx - halfSkew, yMax - 1f), mid ? 1.25f : 0.95f, mid ? majorTick : minorTick);
                    if (mid)
                        mb.AddDiamond(new Vector2(tx, yMin + 1.2f), 2.1f, majorTick);
                }
            }

            // 5. Right-Side Sculpted Shortcut / Reward Pill (drawn opaque enough to stay razor-legible over 80–99% fill!)
            if (!compact)
                DrawRightPill(mb, xMax, yMin, yMax, cy, skew, sT, fullBadge, hungerPulse, calmPulse);

            // 6. Sculpted Outer Blade Frame
            int tc = GradientBar.BuildTrackOutline(xMin, xMax, yMin, yMax, skew, point, trackPts);
            mb.AddClosedPolygonOutline(trackPts, tc, 2.5f, new Color(0f, 0f, 0f, 0.88f));

            Color unfulfilledBorder = Color.Lerp(BloodBorderDim, BloodBorderBright, 0.35f + 0.40f * hungerPulse + 0.25f * gainFlash);
            Color activeBorder = Color.Lerp(unfulfilledBorder, GoldBorder, sT);
            mb.AddClosedPolygonOutline(trackPts, tc, 1.35f, activeBorder);

            if (isChaldea)
            {
                Color topRule = Color.Lerp(new Color(1f, 0.40f, 0.50f, 0.58f), new Color(1f, 0.94f, 0.72f, 0.70f), sT);
                mb.AddLine(new Vector2(xMin + 2f, yMin + 0.5f), new Vector2(xMax - 2f, yMin + 0.5f), 1.0f, topRule);
            }
            else if (isGrimoire && !compact)
            {
                Color finialCol = Color.Lerp(BloodBorderBright, GoldBorder, sT);
                mb.AddDiamond(new Vector2(xMin, cy), 2.6f, finialCol);
                mb.AddDiamond(new Vector2(xMax + point, cy), 2.8f, finialCol);
            }

            // 7. Left Focal Seal Medallion (Crimson Blood-Drop + Blade Glint -> Luminous Golden Checkmark Seal)
            float emblemR = compact ? 7.2f : 9.4f;
            var emblemCenter = new Vector2(xMin + (compact ? 10.5f : 13.5f), cy);
            DrawLeftEmblem(mb, emblemCenter, emblemR, sT, targetFrac, hungerPulse, calmPulse);

            // 8. Celebratory Completion Razor Slash Sweep across the entire bar
            if (completeFlash > 0.01f)
            {
                float u = 1f - completeFlash;
                float sweep = Mathf.Clamp01(u / 0.52f);
                float tail = Mathf.Clamp01((u - 0.16f) / 0.52f);
                float slashA = completeFlash * completeFlash;
                var sStart = new Vector2(xMin + 4f, yMax - 1f);
                var sEnd = new Vector2(xMax + point - 2f, yMin + 1f);
                LocalIllusionTsukihimeRenderer.AddTintedNeedle(
                    mb,
                    Vector2.Lerp(sStart, sEnd, tail),
                    Vector2.Lerp(sStart, sEnd, sweep),
                    Mathf.Lerp(3.2f, 0.8f, u),
                    slashA,
                    GoldBorder,
                    Color.white);
            }

            mb.Flush(ctx);
        }

        void DrawLeftEmblem(HudMeshBuilder mb, Vector2 c, float r, float sT, float targetFrac, float hungerPulse, float calmPulse)
        {
            if (sT > 0.05f)
            {
                float haloA = sT * (0.24f + 0.10f * calmPulse + 0.30f * completeFlash);
                mb.AddDisc(c, r + 3.4f + completeFlash * 4.0f, new Color(1f, 0.84f, 0.36f, haloA), segments: 20);
            }
            else
            {
                float haloA = (0.16f + 0.15f * hungerPulse + 0.24f * gainFlash) * (0.75f + 0.25f * targetFrac);
                mb.AddDisc(c, r + 2.8f + gainFlash * 2.4f, new Color(0.95f, 0.12f, 0.26f, haloA), segments: 18);
            }

            Color discFill = Color.Lerp(HudTheme.Hex(0x11050B, 0.97f), HudTheme.Hex(0x2E1F08, 0.97f), sT);
            Color ringCol = Color.Lerp(
                Color.Lerp(BloodBorderDim, BloodBorderBright, 0.48f + 0.34f * hungerPulse + 0.18f * gainFlash),
                GoldBorder,
                sT);
            mb.AddDisc(c, r, discFill, segments: 22);
            mb.AddRing(c, r, 1.35f, ringCol, segments: 24);

            if (sT < 0.5f)
            {
                // Unfulfilled: Crisp sculpted ruby blood-drop pierced by a subtle silver-crimson blade glint.
                float a = 1f - sT * 2f;
                float s = r / 9.4f;
                var dropCenter = c + new Vector2(0f, 1.9f * s);
                float dropR = 3.75f * s;
                Color dropDark = new Color(0.76f, 0.06f, 0.18f, 0.99f * a);
                Color dropBright = new Color(1.00f, 0.26f, 0.40f, 0.99f * a);
                mb.AddDisc(dropCenter, dropR, dropDark, segments: 16);
                mb.AddTriangle(
                    c + new Vector2(0f, -5.8f * s),
                    dropCenter + new Vector2(dropR * 0.96f, -0.45f * s),
                    dropCenter + new Vector2(-dropR * 0.96f, -0.45f * s),
                    dropBright, dropDark, dropDark);
                mb.AddDisc(dropCenter + new Vector2(-0.55f * s, 0.1f * s), dropR * 0.62f, dropBright, segments: 12);
                mb.AddDisc(dropCenter + new Vector2(-1.25f * s, -0.55f * s), 1.15f * s, new Color(1f, 0.93f, 0.95f, 0.95f * a), segments: 8);
                LocalIllusionTsukihimeRenderer.AddTintedNeedle(
                    mb,
                    c + new Vector2(-6.2f * s, 4.8f * s),
                    c + new Vector2(6.4f * s, -4.8f * s),
                    0.90f * s,
                    (0.46f + 0.34f * targetFrac + 0.20f * gainFlash) * a,
                    BloodHotTip,
                    Color.white);
            }
            else
            {
                // Fulfilled: Crisp luminous emerald-gold halo + thick ivory checkmark.
                float a = Mathf.Clamp01((sT - 0.5f) * 2f);
                float s = r / 9.4f;
                checkPts[0] = c + new Vector2(-3.9f * s, 0.2f * s);
                checkPts[1] = c + new Vector2(-1.0f * s, 3.2f * s);
                checkPts[2] = c + new Vector2(4.5f * s, -3.2f * s);
                mb.AddPolyline(checkPts, 0, 3, 3.6f * s, new Color(CheckMintGlow.r, CheckMintGlow.g, CheckMintGlow.b, CheckMintGlow.a * a));
                mb.AddPolyline(checkPts, 0, 3, 2.05f * s, new Color(CheckIvory.r, CheckIvory.g, CheckIvory.b, 0.99f * a));
                mb.AddDisc(checkPts[2], 1.15f * s, new Color(1f, 1f, 1f, 0.95f * a), segments: 8);
            }

            if (completeFlash > 0.02f)
            {
                float u = 1f - completeFlash;
                mb.AddRing(c, r + u * 13f, Mathf.Lerp(2.0f, 0.5f, u), new Color(1f, 0.88f, 0.48f, completeFlash * 0.85f), segments: 24);
            }
        }

        void DrawRightPill(
            HudMeshBuilder mb, float xMax, float yMin, float yMax, float cy,
            float skew, float sT, bool fullBadge, float hungerPulse, float calmPulse)
        {
            float pillW = ResolvePillWidth(isSated, fullBadge);
            float pX1 = xMax - 4f;
            float pX0 = pX1 - pillW;
            float pY0 = yMin + 2.8f;
            float pY1 = yMax - 2.8f;
            float pillSkew = skew * 0.72f;

            // High-opacity smoked pill well keeps shortcut/reward text 100% crisp even over 80..99% fill tip.
            Color bg = Color.Lerp(
                new Color(0.08f, 0.02f, 0.04f, 0.91f),
                new Color(0.10f, 0.16f, 0.09f, 0.90f),
                sT);
            Color edge = Color.Lerp(
                new Color(0.94f, 0.24f, 0.36f, 0.56f + 0.22f * hungerPulse),
                new Color(0.62f, 0.96f, 0.72f, 0.82f + 0.14f * calmPulse),
                sT);

            GradientBar.AddBarSpan(mb, pX0, pX1, pY0, pY1, pillSkew, 0f, bg, bg, bg, bg);
            int pc = GradientBar.BuildTrackOutline(pX0, pX1, pY0, pY1, pillSkew, 0f, trackPts);
            mb.AddClosedPolygonOutline(trackPts, pc, 1.05f, edge);

            var iconC = new Vector2(pX0 + 10.5f + pillSkew * 0.12f, cy);
            if (sT < 0.5f)
            {
                float a = 1f - sT * 2f;
                mb.AddTriangle(
                    iconC + new Vector2(-1.2f, 1.2f),
                    iconC + new Vector2(4.4f, -4.2f),
                    iconC + new Vector2(1.4f, 1.0f),
                    new Color(0.86f, 0.80f, 0.84f, 0.96f * a),
                    new Color(1f, 0.96f, 0.98f, 0.98f * a),
                    new Color(0.96f, 0.24f, 0.38f, 0.96f * a));
                mb.AddLine(iconC + new Vector2(-4.0f, 3.8f), iconC + new Vector2(-0.8f, 0.8f), 1.6f, new Color(0.94f, 0.24f, 0.36f, 0.94f * a));
                mb.AddLine(iconC + new Vector2(-2.2f, -0.4f), iconC + new Vector2(0.8f, 2.4f), 1.2f, new Color(0.98f, 0.74f, 0.78f, 0.90f * a));
            }
            else
            {
                float a = Mathf.Clamp01((sT - 0.5f) * 2f);
                checkPts[0] = iconC + new Vector2(-3.2f, 0.1f);
                checkPts[1] = iconC + new Vector2(-0.8f, 2.5f);
                checkPts[2] = iconC + new Vector2(3.6f, -2.5f);
                mb.AddPolyline(checkPts, 0, 3, 1.85f, new Color(0.78f, 1.00f, 0.86f, 0.98f * a));
            }
        }
    }
}
