using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Sculpted dark-fantasy raid-boss health bar for the Stage 5 «Призыв Ангра Майнью» event:
    /// chamfered obsidian-crimson frame, bespoke <c>Hud/angra_mainyu_icon</c> medallion, custom-painted
    /// <see cref="BossHpBlade"/> with smooth delayed damage trail, 1k/2k HP ticks, gilded 50% Phase II
    /// threshold crest, live Phase II timer countdown, and inline Shockwave Charge telegraph bar.
    /// </summary>
    internal sealed class AngraBossBarView
    {
        static readonly Color FrameBgP1 = new Color(0.042f, 0.015f, 0.024f, 0.94f);
        static readonly Color FrameBgP2 = new Color(0.068f, 0.014f, 0.022f, 0.96f);
        static readonly Color BorderP1 = new Color(0.68f, 0.14f, 0.22f, 0.86f);
        static readonly Color AccentP1 = new Color(0.92f, 0.72f, 0.38f, 0.88f);
        static readonly Color BorderP2 = new Color(0.98f, 0.18f, 0.24f, 0.96f);
        static readonly Color AccentP2 = new Color(1.00f, 0.42f, 0.26f, 0.98f);
        static readonly Color TextBone = new Color(0.97f, 0.91f, 0.92f, 1f);
        static readonly Color TextMutedRose = new Color(0.76f, 0.56f, 0.60f, 0.95f);
        static readonly Color Phase1PillBg = new Color(0.24f, 0.05f, 0.09f, 0.92f);
        static readonly Color Phase2PillBg = new Color(0.42f, 0.05f, 0.09f, 0.96f);
        static readonly Color IntroPillBg = new Color(0.18f, 0.11f, 0.08f, 0.92f);

        readonly VisualElement root;
        readonly ChamferFrame frame;
        readonly VisualElement iconSocket;
        readonly VisualElement iconImage;
        readonly Label titleLabel;
        readonly Label subtitleLabel;
        readonly Label phasePill;
        readonly BossHpBlade hpBlade;
        readonly Label hpValueLabel;
        readonly Label hpPercentLabel;
        readonly Label metaStatusLabel;
        readonly VisualElement shockRow;
        readonly VisualElement shockFill;

        bool visible;
        int shownSig = int.MinValue;
        int shownPhaseState = -1;
        int shownAbsorbed = -1;
        bool shownShockActive;
        float shownShockPct = -1f;
        float shownTop = -1f;
        float trailFraction = 1f;
        float lastHpFraction = 1f;
        int trackedBossId = -1;

        public VisualElement Root => root;

        public AngraBossBarView()
        {
            // Never set UsageHints.GroupTransform on a container holding generateVisualContent or DisplayStyle toggles.
            root = new VisualElement
            {
                name = "angra-status-banner",
                pickingMode = PickingMode.Ignore,
            };
            root.style.position = Position.Absolute;
            root.style.top = 64;
            root.style.left = Length.Percent(50);
            root.style.translate = new Translate(Length.Percent(-50), 0);
            root.style.width = 516;
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Center;
            root.style.paddingLeft = 10;
            root.style.paddingRight = 14;
            root.style.paddingTop = 8;
            root.style.paddingBottom = 8;
            root.style.backgroundColor = FrameBgP1;
            root.style.display = DisplayStyle.None;

            frame = ChamferFrame.Attach(root, cut: 10f, border: BorderP1, accent: AccentP1, shadow: 10f, sheen: 0.07f, fillInterior: false);

            // Left boss emblem medallion
            iconSocket = new VisualElement { pickingMode = PickingMode.Ignore };
            iconSocket.style.width = 50;
            iconSocket.style.height = 50;
            iconSocket.style.flexShrink = 0;
            iconSocket.style.marginRight = 12;
            iconSocket.style.paddingLeft = 2;
            iconSocket.style.paddingRight = 2;
            iconSocket.style.paddingTop = 2;
            iconSocket.style.paddingBottom = 2;
            iconSocket.style.backgroundColor = new Color(0.025f, 0.008f, 0.014f, 0.98f);
            HudChrome.Border(iconSocket, 1.5f, BorderP1, 5f);

            iconImage = new VisualElement { pickingMode = PickingMode.Ignore };
            iconImage.style.flexGrow = 1;
            iconImage.style.width = Length.Percent(100);
            iconImage.style.height = Length.Percent(100);
            HudChrome.Radius(iconImage, 3f);
            var tex = HudAssets.LoadTextureFallback("Hud/angra_mainyu_icon", "Hud/dark_sakura_portrait");
            if (tex != null)
                iconImage.style.backgroundImage = new StyleBackground(tex);
            iconSocket.Add(iconImage);
            root.Add(iconSocket);

            // Right content column
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.flexGrow = 1;
            body.style.flexDirection = FlexDirection.Column;
            body.style.justifyContent = Justify.Center;

            // 1) Header row: Boss name + subtitle on left, Phase badge pill on right
            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.marginBottom = 5;

            var nameGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            nameGroup.style.flexDirection = FlexDirection.Row;
            nameGroup.style.alignItems = Align.FlexEnd;

            titleLabel = new Label("АНГРА МАЙНЬЮ") { pickingMode = PickingMode.Ignore };
            titleLabel.style.fontSize = 12.5f;
            titleLabel.style.letterSpacing = 1.6f;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.color = TextBone;
            titleLabel.style.marginRight = 7;
            titleLabel.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1.5f),
                blurRadius = 5f,
                color = new Color(0f, 0f, 0f, 0.95f),
            };
            nameGroup.Add(titleLabel);

            subtitleLabel = new Label("ВЕЛИКИЙ ГРААЛЬ") { pickingMode = PickingMode.Ignore };
            subtitleLabel.style.fontSize = 9f;
            subtitleLabel.style.letterSpacing = 1.2f;
            subtitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            subtitleLabel.style.color = TextMutedRose;
            subtitleLabel.style.marginBottom = 1;
            nameGroup.Add(subtitleLabel);
            headerRow.Add(nameGroup);

            phasePill = new Label("ФАЗА I · ЗАТМЕНИЕ") { pickingMode = PickingMode.Ignore };
            phasePill.style.fontSize = 9.2f;
            phasePill.style.letterSpacing = 0.9f;
            phasePill.style.unityFontStyleAndWeight = FontStyle.Bold;
            phasePill.style.color = new Color(1.0f, 0.62f, 0.66f, 1f);
            phasePill.style.backgroundColor = Phase1PillBg;
            HudChrome.Pad(phasePill, 2, 7);
            HudChrome.Border(phasePill, 1f, new Color(0.84f, 0.18f, 0.28f, 0.78f), 3f);
            headerRow.Add(phasePill);
            body.Add(headerRow);

            // 2) Sculpted Boss Health Blade
            var bladeHost = new VisualElement { pickingMode = PickingMode.Ignore };
            bladeHost.style.height = 17;
            bladeHost.style.width = Length.Percent(100);
            hpBlade = new BossHpBlade();
            bladeHost.Add(hpBlade);
            body.Add(bladeHost);

            // 3) Footer telemetry row: exact HP + % on left, Phase II threshold/timer or Shockwave warning on right
            var footerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            footerRow.style.flexDirection = FlexDirection.Row;
            footerRow.style.alignItems = Align.Center;
            footerRow.style.justifyContent = Justify.SpaceBetween;
            footerRow.style.marginTop = 4;

            var hpGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            hpGroup.style.flexDirection = FlexDirection.Row;
            hpGroup.style.alignItems = Align.Center;

            hpValueLabel = new Label("12 000 / 12 000") { pickingMode = PickingMode.Ignore };
            hpValueLabel.style.fontSize = 10.5f;
            hpValueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            hpValueLabel.style.color = TextBone;
            hpValueLabel.style.marginRight = 7;
            hpGroup.Add(hpValueLabel);

            hpPercentLabel = new Label("100%") { pickingMode = PickingMode.Ignore };
            hpPercentLabel.style.fontSize = 9.8f;
            hpPercentLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            hpPercentLabel.style.color = new Color(0.96f, 0.44f, 0.48f, 1f);
            hpGroup.Add(hpPercentLabel);
            footerRow.Add(hpGroup);

            metaStatusLabel = new Label("") { pickingMode = PickingMode.Ignore };
            metaStatusLabel.style.fontSize = 9.2f;
            metaStatusLabel.style.letterSpacing = 0.6f;
            metaStatusLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            metaStatusLabel.style.color = TextMutedRose;
            footerRow.Add(metaStatusLabel);
            body.Add(footerRow);

            // 4) Inline Shockwave Telegraph Charge Bar (shown only while Phase II Shockwave is charging)
            shockRow = new VisualElement { pickingMode = PickingMode.Ignore };
            shockRow.style.height = 5;
            shockRow.style.marginTop = 4;
            shockRow.style.backgroundColor = new Color(0.14f, 0.03f, 0.05f, 0.96f);
            shockRow.style.overflow = Overflow.Hidden;
            HudChrome.Border(shockRow, 1f, new Color(0.98f, 0.34f, 0.24f, 0.85f), 2f);
            shockRow.style.display = DisplayStyle.None;

            shockFill = new VisualElement { pickingMode = PickingMode.Ignore };
            shockFill.style.height = Length.Percent(100);
            shockFill.style.width = Length.Percent(0);
            shockFill.style.backgroundColor = new Color(1.0f, 0.46f, 0.22f, 1f);
            shockRow.Add(shockFill);
            body.Add(shockRow);

            root.Add(body);
        }

        public void Hide()
        {
            if (!visible) return;
            visible = false;
            shownPhaseState = -1;
            shownAbsorbed = -1;
            shownSig = int.MinValue;
            shownShockActive = false;
            shownShockPct = -1f;
            trackedBossId = -1;
            HudChrome.SetDisplay(root, DisplayStyle.None);
        }

        public void Update(Simulation world, bool bountyBannerVisible)
        {
            if (world == null || (world.Rounds.Enabled && world.Rounds.MatchEnded))
            {
                Hide();
                return;
            }

            var angra = world.Rounds.AngraMainyu;
            Unit boss = angra.Active && angra.BossAlive && angra.BossUnitId >= 0
                ? world.GetUnit(angra.BossUnitId)
                : null;
            if (boss == null || !boss.IsAlive || boss.MaxHealth <= 0f)
            {
                Hide();
                return;
            }

            float desiredTop = bountyBannerVisible ? 100f : 64f;
            if (Mathf.Abs(desiredTop - shownTop) > 0.5f)
            {
                shownTop = desiredTop;
                root.style.top = desiredTop;
            }

            if (!visible)
            {
                visible = true;
                shownPhaseState = -1;
                shownAbsorbed = -1;
                shownSig = int.MinValue;
                HudChrome.SetDisplay(root, DisplayStyle.Flex);
            }

            float hpFrac = Mathf.Clamp01(boss.Health / boss.MaxHealth);
            if (trackedBossId != boss.Id)
            {
                trackedBossId = boss.Id;
                trailFraction = hpFrac;
                lastHpFraction = hpFrac;
            }
            else
            {
                float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
                if (hpFrac > trailFraction)
                    trailFraction = hpFrac;
                else if (trailFraction > hpFrac)
                {
                    float speed = hpFrac < lastHpFraction - 0.001f ? 0.18f : 0.42f;
                    trailFraction = Mathf.MoveTowards(trailFraction, hpFrac, dt * speed);
                }
                lastHpFraction = hpFrac;
            }

            int phaseState = angra.IntroRemaining > 0.05f ? 0 : (angra.Phase3 ? 3 : angra.Phase2 ? 2 : 1);
            bool shockActive = phaseState >= 2 && angra.ShockwaveActive;
            float shockPct = shockActive
                ? Mathf.Clamp01(angra.ShockwaveElapsed / Mathf.Max(0.05f, AngraMainyuEventState.ShockwaveTelegraphDuration))
                : 0f;

            float pulse = phaseState >= 2 ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (shockActive ? 11f : phaseState == 3 ? 6.2f : 4.2f))) : 0f;
            hpBlade.SetState(hpFrac, trailFraction, boss.MaxHealth, phaseState, shockActive ? 1f : pulse);

            if (shownPhaseState != phaseState)
            {
                shownPhaseState = phaseState;
                bool isEnraged = phaseState >= 2;
                root.style.backgroundColor = isEnraged ? FrameBgP2 : FrameBgP1;
                frame?.SetColors(isEnraged ? BorderP2 : BorderP1, isEnraged ? AccentP2 : AccentP1);
                HudChrome.BorderColor(iconSocket, isEnraged ? BorderP2 : BorderP1);

                if (phaseState == 0)
                {
                    phasePill.text = "ПРОБУЖДЕНИЕ";
                    phasePill.style.backgroundColor = IntroPillBg;
                    phasePill.style.color = new Color(1.0f, 0.80f, 0.56f, 1f);
                    HudChrome.BorderColor(phasePill, new Color(0.90f, 0.64f, 0.34f, 0.80f));
                }
                else if (phaseState == 1)
                {
                    phasePill.text = "ФАЗА I · ЗАТМЕНИЕ";
                    phasePill.style.backgroundColor = Phase1PillBg;
                    phasePill.style.color = new Color(1.0f, 0.62f, 0.66f, 1f);
                    HudChrome.BorderColor(phasePill, new Color(0.84f, 0.18f, 0.28f, 0.80f));
                }
                else if (phaseState == 2)
                {
                    phasePill.text = "ФАЗА II · ОХОТА";
                    phasePill.style.backgroundColor = Phase2PillBg;
                    phasePill.style.color = new Color(1.0f, 0.90f, 0.86f, 1f);
                    HudChrome.BorderColor(phasePill, new Color(1.0f, 0.34f, 0.30f, 0.96f));
                }
                else
                {
                    phasePill.text = "ФАЗА III · ПОЖИРАНИЕ ФУЮКИ";
                    phasePill.style.backgroundColor = new Color(0.32f, 0.02f, 0.05f, 0.98f);
                    phasePill.style.color = new Color(1.0f, 0.86f, 0.62f, 1f);
                    HudChrome.BorderColor(phasePill, new Color(1.0f, 0.24f, 0.22f, 1f));
                }
            }

            if (shockActive != shownShockActive)
            {
                shownShockActive = shockActive;
                shownShockPct = -1f;
                HudChrome.SetDisplay(shockRow, shockActive);
            }
            if (shockActive && Mathf.Abs(shockPct - shownShockPct) > 0.005f)
            {
                shownShockPct = shockPct;
                shockFill.style.width = Length.Percent(shockPct * 100f);
            }

            int absorbed = angra.AbsorbedSakuraCount;
            if (shownAbsorbed != absorbed)
            {
                shownAbsorbed = absorbed;
                if (absorbed > 0)
                {
                    int pct = absorbed * Mathf.RoundToInt(AngraMainyuEventState.AbsorbDamageBonusPct * 100f);
                    subtitleLabel.text = $"УСИЛЕН ×{absorbed} (+{pct}%)";
                    subtitleLabel.style.color = new Color(1.0f, 0.56f, 0.34f, 1f);
                }
                else
                {
                    subtitleLabel.text = "ВЕЛИКИЙ ГРААЛЬ";
                    subtitleLabel.style.color = TextMutedRose;
                }
            }

            int hpInt = Mathf.CeilToInt(boss.Health);
            int maxInt = Mathf.Max(1, Mathf.CeilToInt(boss.MaxHealth));
            int pctInt = Mathf.Clamp(Mathf.RoundToInt(hpFrac * 100f), 0, 100);
            int bodies = angra.SharedDevouredCorpses;
            int p2RemSec = phaseState == 1
                ? Mathf.Max(0, Mathf.CeilToInt(AngraMainyuEventState.Phase2TimeTrigger - angra.Elapsed))
                : 0;
            int p3RemSec = phaseState == 2
                ? Mathf.Max(0, Mathf.CeilToInt(AngraMainyuEventState.Phase3TimeTrigger - angra.Elapsed))
                : 0;
            int sig = hpInt * 31 + maxInt * 7 + phaseState * 3 + (shockActive ? 1 : 0) * 13 + p2RemSec * 19 + p3RemSec * 23 + absorbed * 37 + bodies * 53;
            if (sig != shownSig)
            {
                shownSig = sig;
                hpValueLabel.text = $"{hpInt:N0} / {maxInt:N0}";
                hpPercentLabel.text = $"{pctInt}%";

                if (phaseState == 0)
                {
                    metaStatusLabel.text = "НЕУЯЗВИМ ВО ВРЕМЯ ПРОРЫВА";
                    metaStatusLabel.style.color = new Color(0.95f, 0.78f, 0.56f, 0.92f);
                }
                else if (phaseState == 1)
                {
                    metaStatusLabel.text = !angra.IsPhase2Unlocked
                        ? $"ФАЗА II: НУЖНО {AngraMainyuEventState.Phase2RequiredDevouredBodies} ТЕЛ ({bodies}/{AngraMainyuEventState.Phase2RequiredDevouredBodies})"
                        : p2RemSec > 0
                            ? $"ФАЗА II: ≤50% ИЛИ {p2RemSec} С · +1 ОСКОЛОК"
                            : "ФАЗА II ПРИБЛИЖАЕТСЯ · +1 ОСКОЛОК";
                    metaStatusLabel.style.color = TextMutedRose;
                }
                else if (shockActive)
                {
                    metaStatusLabel.text = "⚡ УДАРНАЯ ВОЛНА ГРААЛЯ";
                    metaStatusLabel.style.color = new Color(1.0f, 0.62f, 0.34f, 1f);
                }
                else if (phaseState == 2)
                {
                    metaStatusLabel.text = !angra.IsPhase3Unlocked
                        ? $"ГРААЛЬ ОХОТИТСЯ · ФАЗА III: {bodies}/{AngraMainyuEventState.Phase3RequiredDevouredBodies} ТЕЛ"
                        : p3RemSec > 0
                            ? $"ГРААЛЬ ОХОТИТСЯ · ФАЗА III: ≤25% ИЛИ {p3RemSec} С"
                            : "ГРААЛЬ ОХОТИТСЯ · ФАЗА III ПРИБЛИЖАЕТСЯ";
                    metaStatusLabel.style.color = new Color(0.96f, 0.46f, 0.48f, 0.94f);
                }
                else
                {
                    metaStatusLabel.text = $"ЩУПАЛЬЦА ПОЖИРАЮТ ФУЮКИ · {angra.EffectiveOrbCount} СФЕР";
                    metaStatusLabel.style.color = new Color(1.0f, 0.72f, 0.42f, 0.98f);
                }
            }
        }

        /// <summary>
        /// Custom-painted double-pointed gothic raid-boss health blade rendered in a single <see cref="HudMeshBuilder"/> flush.
        /// </summary>
        sealed class BossHpBlade : VisualElement
        {
            readonly Vector2[] outlinePts = new Vector2[6];
            float fill = 1f;
            float trail = 1f;
            float maxHp = 12000f;
            int phaseState = 1;
            float pulse;

            public BossHpBlade()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0; style.right = 0; style.top = 0; style.bottom = 0;
                generateVisualContent += Draw;
            }

            public void SetState(float hpFrac, float trailFrac, float maxHealth, int phase, float pulse01)
            {
                hpFrac = Mathf.Clamp01(hpFrac);
                trailFrac = Mathf.Clamp01(trailFrac);
                pulse01 = Mathf.Clamp01(pulse01);
                if (Mathf.Abs(fill - hpFrac) < 0.001f
                    && Mathf.Abs(trail - trailFrac) < 0.001f
                    && Mathf.Approximately(maxHp, maxHealth)
                    && phaseState == phase
                    && Mathf.Abs(pulse - pulse01) < 0.015f)
                    return;
                fill = hpFrac;
                trail = trailFrac;
                maxHp = maxHealth;
                phaseState = phase;
                pulse = pulse01;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (r.width <= 16f || r.height <= 4f) return;

                float pt = Mathf.Min(7f, r.height * 0.44f);
                float xMin = r.xMin + 1.5f + pt;
                float xMax = r.xMax - 1.5f - pt;
                float yMin = r.yMin + 1.5f;
                float yMax = r.yMax - 1.5f;
                float yMid = (yMin + yMax) * 0.5f;
                float usableW = Mathf.Max(1f, xMax - xMin);
                float h = Mathf.Max(1f, yMax - yMin);

                var mb = HudMeshBuilder.Scratch;
                mb.Clear();

                // 1) Deep abyssal well (hexagonal double-pointed blade)
                var wellTop = new Color(0.08f, 0.02f, 0.04f, 0.98f);
                var wellBot = new Color(0.03f, 0.008f, 0.018f, 0.98f);
                AddPointedSpan(mb, xMin, xMax, yMin, yMax, pt, pt, wellTop, wellTop, wellBot, wellBot);

                // 2) Delayed damage catch-up trail (molten amber-scarlet)
                if (trail > fill + 0.002f)
                {
                    float tx1 = xMin + usableW * trail;
                    float rPt = trail > 0.985f ? pt : 0f;
                    var trTop = new Color(1.00f, 0.78f, 0.36f, 0.96f);
                    var trBot = new Color(0.92f, 0.32f, 0.16f, 0.96f);
                    AddPointedSpan(mb, xMin, tx1, yMin, yMax, pt, rPt, trTop, trTop, trBot, trBot);
                }

                // 3) Primary blood-crimson liquid fill
                if (fill > 0.001f)
                {
                    float fx1 = xMin + usableW * fill;
                    float rPt = fill > 0.985f ? pt : 0f;
                    Color tl, tr, br, bl;
                    if (phaseState == 0)
                    {
                        tl = new Color(0.36f, 0.14f, 0.18f, 1f);
                        tr = new Color(0.70f, 0.34f, 0.28f, 1f);
                        br = new Color(0.46f, 0.16f, 0.14f, 1f);
                        bl = new Color(0.20f, 0.06f, 0.09f, 1f);
                    }
                    else if (phaseState >= 2)
                    {
                        float p = pulse * (phaseState == 3 ? 0.24f : 0.16f);
                        tl = new Color(0.54f + p, phaseState == 3 ? 0.03f : 0.05f, 0.10f, 1f);
                        tr = new Color(1.00f, (phaseState == 3 ? 0.30f : 0.22f) + p * 0.9f, phaseState == 3 ? 0.14f : 0.24f, 1f);
                        br = new Color(0.76f, 0.06f, 0.10f, 1f);
                        bl = new Color(0.32f, 0.02f, 0.05f, 1f);
                    }
                    else
                    {
                        tl = new Color(0.38f, 0.04f, 0.10f, 1f);
                        tr = new Color(0.86f, 0.11f, 0.20f, 1f);
                        br = new Color(0.58f, 0.04f, 0.11f, 1f);
                        bl = new Color(0.22f, 0.02f, 0.06f, 1f);
                    }
                    AddPointedSpan(mb, xMin, fx1, yMin, yMax, pt, rPt, tl, tr, br, bl);

                    // Upper glass specular strip
                    AddPointedSpan(mb, xMin, fx1, yMin, yMin + h * 0.36f, pt * 0.45f, rPt * 0.45f,
                        new Color(1f, 0.88f, 0.88f, 0.18f), new Color(1f, 0.88f, 0.88f, 0.20f),
                        new Color(1f, 1f, 1f, 0.02f), new Color(1f, 1f, 1f, 0.02f));

                    // Hot crimson-white leading meniscus edge
                    if (fill < 0.992f)
                    {
                        mb.AddRectFilled(fx1 - 2.2f, yMin, fx1 + 0.4f, yMax,
                            phaseState >= 2 ? new Color(1f, 0.86f, 0.68f, 0.92f) : new Color(1f, 0.72f, 0.74f, 0.82f));
                    }
                }

                // 4) Etched 1 000 HP minor & 2 000 HP major ticks
                if (maxHp >= 2000f)
                {
                    float step = maxHp > 24000f ? 2000f : 1000f;
                    int count = Mathf.FloorToInt((maxHp - 1f) / step);
                    if (count > 0 && count <= 30)
                    {
                        var minorCol = new Color(0f, 0f, 0f, 0.42f);
                        var majorCol = new Color(0f, 0f, 0f, 0.76f);
                        for (int i = 1; i <= count; i++)
                        {
                            float frac = (i * step) / maxHp;
                            if (Mathf.Abs(frac - 0.5f) < 0.015f) continue; // reserved for 50% Phase II crest
                            float x = xMin + frac * usableW;
                            bool major = (i & 1) == 0;
                            mb.AddLine(new Vector2(x, yMin), new Vector2(x, major ? yMax : yMin + h * 0.45f), major ? 1.5f : 1.0f, major ? majorCol : minorCol);
                        }
                    }
                }

                // 5) 50% Phase II Threshold Crest (gilded diamond in P1 -> burning scarlet divider in P2)
                float midX = xMin + usableW * 0.5f;
                Color crestLine = phaseState == 2
                    ? new Color(1.0f, 0.36f, 0.26f, 0.95f)
                    : new Color(0.98f, 0.80f, 0.42f, 0.95f);
                mb.AddLine(new Vector2(midX, yMin - 1f), new Vector2(midX, yMax + 1f), 2.0f, new Color(0f, 0f, 0f, 0.88f));
                mb.AddLine(new Vector2(midX, yMin - 1f), new Vector2(midX, yMax + 1f), 1.2f, crestLine);
                mb.AddDiamond(new Vector2(midX, yMid), 4.6f, new Color(0.05f, 0.01f, 0.02f, 0.96f));
                mb.AddDiamond(new Vector2(midX, yMid), 3.1f, crestLine);

                // 6) Sculpted double-bevel obsidian & crimson-gold outer frame
                outlinePts[0] = new Vector2(xMin - pt, yMid);
                outlinePts[1] = new Vector2(xMin, yMin);
                outlinePts[2] = new Vector2(xMax, yMin);
                outlinePts[3] = new Vector2(xMax + pt, yMid);
                outlinePts[4] = new Vector2(xMax, yMax);
                outlinePts[5] = new Vector2(xMin, yMax);
                mb.AddClosedPolygonOutline(outlinePts, 6, 2.6f, new Color(0f, 0f, 0f, 0.92f));
                Color borderCol = phaseState == 2
                    ? Color.Lerp(new Color(0.98f, 0.22f, 0.26f, 0.95f), new Color(1.0f, 0.62f, 0.32f, 1f), pulse)
                    : new Color(0.84f, 0.28f, 0.34f, 0.86f);
                mb.AddClosedPolygonOutline(outlinePts, 6, 1.25f, borderCol);

                mb.Flush(ctx);
            }

            static void AddPointedSpan(
                HudMeshBuilder mb, float x0, float x1, float y0, float y1,
                float leftPoint, float rightPoint,
                Color cTl, Color cTr, Color cBr, Color cBl)
            {
                if (x1 - x0 <= 0.3f) return;
                float yMid = (y0 + y1) * 0.5f;
                var tl = new Vector2(x0, y0);
                var tr = new Vector2(x1, y0);
                var br = new Vector2(x1, y1);
                var bl = new Vector2(x0, y1);
                mb.AddQuad(tl, tr, br, bl, cTl, cTr, cBr, cBl);
                if (leftPoint > 0.5f)
                {
                    var tipL = new Vector2(x0 - leftPoint, yMid);
                    var midL = Color.Lerp(cTl, cBl, 0.5f);
                    mb.AddTriangle(tipL, tl, bl, midL, cTl, cBl);
                }
                if (rightPoint > 0.5f)
                {
                    var tipR = new Vector2(x1 + rightPoint, yMid);
                    var midR = Color.Lerp(cTr, cBr, 0.5f);
                    mb.AddTriangle(tr, tipR, br, cTr, midR, cBr);
                }
            }
        }
    }
}
