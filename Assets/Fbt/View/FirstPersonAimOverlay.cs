using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Stylized comic-noir first-person aiming overlay (angled royal-blue corner ribbons,
    /// 6-chamber ammo pips, precision iron-sight dot / chambering arc / hitmarker, and bottom timer bar).
    /// Hero-agnostic: driven exclusively by <see cref="IFirstPersonAimAbility"/> and <see cref="UnitViews"/>.
    /// </summary>
    internal sealed partial class FirstPersonAimOverlay
    {
        const int MaxPips = 12;
        const int MaxFreePips = 8;
        const float KnifeMeleeRange = 245f;
        const float RejectionPromptDuration = 1.25f;

        readonly VisualElement root;
        readonly VisualElement topCluster;
        readonly VisualElement topRibbon;
        readonly Label topTitle;
        readonly VisualElement hpBarWrap;
        readonly VisualElement hpBarFill;
        readonly VisualElement hpBarrierFill;
        readonly Label hpLabel;
        readonly VisualElement bottomRibbon;
        readonly Label bottomTitle;
        readonly Label ammoLabel;
        readonly VisualElement pipsRow;
        readonly VisualElement[] pips = new VisualElement[MaxPips];
        readonly VisualElement reticleLayer;
        readonly Label headshotBanner;
        readonly VisualElement timerWrap;
        readonly VisualElement timerFill;
        readonly Label hintLabel;
        readonly Label freePromptLabel;
        readonly Label freeHintLabel;
        readonly VisualElement freeTelemetryCard;
        readonly Label freeWeaponLabel;
        readonly VisualElement freeSpeedPill;
        readonly Label freeSpeedLabel;
        readonly VisualElement freeAmmoRow;
        readonly VisualElement freeAmmoPipsRow;
        readonly VisualElement[] freeAmmoPips = new VisualElement[MaxFreePips];
        readonly Label freeAmmoLabel;
        readonly Label freeKnifeAttacksLabel;
        readonly Label freeSwitchHintLabel;

        bool visible;
        bool showingComboChrome = true;
        FirstPersonLockKind targetLock;
        FirstPersonReticleStyle reticleStyle;
        bool knifeEquippedDraw;
        byte knifeMeleeState;
        float knifeCdFraction;
        float knifeCdPeak;
        float hitmarkerAlpha;
        bool hitmarkerHeadshot;
        float headshotBannerAlpha;
        float delayFraction;
        float shownBlend = -1f;
        int shownShots = -1;
        int shownMaxShots = -1;
        int shownHp = -1;
        int shownMaxHp = -1;
        int shownBarrier = -1;
        float hpDamageFlash;
        string shownHeroName;
        string shownHint;
        string shownFreePrompt;
        Color shownFreePromptColor = PromptReloadCol;
        float shownFreePromptOpacity = 1f;
        string rejectPromptText;
        float rejectPromptUntil;
        string shownFreeHint;
        bool shownFreeTelemetryVisible;
        sbyte shownFreeKnife = -1;
        int shownFreeSpeed = -1;
        int shownFreeSpeedTier = -1;
        int shownFreeAmmo = -1;
        int shownFreeMaxAmmo = -1;
        string shownFreeKnifeAttacks;
        string shownFreeSwitchHint;

        static readonly Color RibbonBg = new Color(0.06f, 0.25f, 0.76f, 0.94f);
        static readonly Color RibbonEdge = new Color(0.24f, 0.56f, 1.00f, 0.90f);
        static readonly Color RibbonText = new Color(0.99f, 0.94f, 0.80f, 1f);
        static readonly Color HpHighCol = new Color(0.18f, 0.86f, 0.44f, 0.96f);
        static readonly Color HpMidCol = new Color(0.98f, 0.72f, 0.18f, 0.96f);
        static readonly Color HpLowCol = new Color(0.96f, 0.20f, 0.22f, 0.98f);
        static readonly Color HpBorderNormal = new Color(0.24f, 0.56f, 1.00f, 0.78f);
        static readonly Color HpBorderDamage = new Color(1.00f, 0.26f, 0.22f, 1.00f);
        static readonly Color PipLoaded = new Color(1.00f, 0.93f, 0.72f, 1f);
        static readonly Color PipFinal = new Color(1.00f, 0.34f, 0.22f, 1f);
        static readonly Color PipEmpty = new Color(0.06f, 0.12f, 0.26f, 0.75f);
        static readonly Color PromptReloadCol = new Color(1.00f, 0.84f, 0.42f, 0.96f);
        static readonly Color PromptOutOfRangeCol = new Color(0.54f, 0.86f, 1.00f, 0.90f);
        static readonly Color PromptRejectCol = new Color(1.00f, 0.36f, 0.22f, 1.00f);
        static readonly Color ReticleOutOfRangeCol = new Color(0.42f, 0.80f, 1.00f, 0.94f);
        static readonly Color KnifeIdleCol = new Color(1.00f, 0.91f, 0.74f, 0.94f);
        static readonly Color KnifeRangeCol = new Color(1.00f, 0.34f, 0.24f, 1.00f);
        static readonly Color KnifeBackstabCol = new Color(1.00f, 0.80f, 0.24f, 1.00f);
        static readonly Color TelBg = new Color(0.04f, 0.055f, 0.095f, 0.88f);
        static readonly Color TelGunBorder = new Color(0.78f, 0.62f, 0.28f, 0.58f);
        static readonly Color TelGunAccent = new Color(0.96f, 0.82f, 0.42f, 0.96f);
        static readonly Color TelKnifeBorder = new Color(0.94f, 0.30f, 0.26f, 0.82f);
        static readonly Color TelKnifeAccent = new Color(1.00f, 0.54f, 0.28f, 1.00f);
        static readonly Color SpeedSlateText = new Color(0.74f, 0.80f, 0.88f, 0.96f);
        static readonly Color SpeedSlateBorder = new Color(0.46f, 0.54f, 0.66f, 0.50f);
        static readonly Color SpeedSlateBg = new Color(0.04f, 0.06f, 0.10f, 0.90f);
        static readonly Color SpeedAmberText = new Color(1.00f, 0.80f, 0.34f, 1.00f);
        static readonly Color SpeedAmberBorder = new Color(0.96f, 0.68f, 0.22f, 0.84f);
        static readonly Color SpeedAmberBg = new Color(0.20f, 0.13f, 0.04f, 0.92f);
        static readonly Color SpeedCyanText = new Color(0.36f, 0.94f, 1.00f, 1.00f);
        static readonly Color SpeedCyanBorder = new Color(0.26f, 0.88f, 1.00f, 0.94f);
        static readonly Color SpeedCyanBg = new Color(0.04f, 0.18f, 0.26f, 0.94f);
        static readonly Color SpeedMaxText = new Color(1.00f, 0.93f, 0.48f, 1.00f);
        static readonly Color SpeedMaxBorder = new Color(0.36f, 0.96f, 1.00f, 1.00f);
        static readonly Color SpeedMaxBg = new Color(0.06f, 0.24f, 0.30f, 0.96f);

        public FirstPersonAimOverlay(VisualElement parent)
        {
            root = new VisualElement { name = "fp-aim-overlay", pickingMode = PickingMode.Ignore };
            root.StretchToParentSize();
            root.style.overflow = Overflow.Hidden;
            root.style.display = DisplayStyle.None;

            // Top-left angled royal-blue comic ribbon + stacked own HP bar.
            topCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            topCluster.style.position = Position.Absolute;
            topCluster.style.left = -36f;
            topCluster.style.top = 14f;
            topCluster.style.minWidth = 316f;
            topCluster.style.flexDirection = FlexDirection.Column;
            topCluster.style.alignItems = Align.Stretch;
            topCluster.style.rotate = new StyleRotate(new Rotate(new Angle(-7f, AngleUnit.Degree)));

            topRibbon = HudChrome.Row();
            topRibbon.style.height = 42f;
            topRibbon.style.paddingLeft = 58f;
            topRibbon.style.paddingRight = 28f;
            topRibbon.style.backgroundColor = RibbonBg;
            topRibbon.style.borderTopWidth = topRibbon.style.borderBottomWidth = 2f;
            topRibbon.style.borderTopColor = RibbonEdge;
            topRibbon.style.borderBottomColor = new Color(0.02f, 0.04f, 0.10f, 0.96f);
            topTitle = HudChrome.AddLabel(topRibbon, "БИЛЛИ КИД", 20f, RibbonText, bold: true, spacing: 2.2f);
            topCluster.Add(topRibbon);

            hpBarWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            hpBarWrap.style.marginLeft = 56f;
            hpBarWrap.style.marginRight = 14f;
            hpBarWrap.style.marginTop = 4f;
            hpBarWrap.style.height = 18f;
            hpBarWrap.style.backgroundColor = new Color(0.03f, 0.05f, 0.10f, 0.92f);
            HudChrome.Border(hpBarWrap, 1.5f, HpBorderNormal);
            hpBarWrap.style.overflow = Overflow.Hidden;
            hpBarWrap.style.justifyContent = Justify.Center;
            hpBarWrap.style.alignItems = Align.Center;

            hpBarFill = new VisualElement { pickingMode = PickingMode.Ignore };
            hpBarFill.style.position = Position.Absolute;
            hpBarFill.style.left = hpBarFill.style.top = hpBarFill.style.bottom = 0f;
            hpBarFill.style.width = Length.Percent(100f);
            hpBarFill.style.backgroundColor = HpHighCol;
            hpBarWrap.Add(hpBarFill);

            hpBarrierFill = new VisualElement { pickingMode = PickingMode.Ignore };
            hpBarrierFill.style.position = Position.Absolute;
            hpBarrierFill.style.left = hpBarrierFill.style.top = hpBarrierFill.style.bottom = 0f;
            hpBarrierFill.style.width = Length.Percent(0f);
            hpBarrierFill.style.backgroundColor = new Color(0.72f, 0.92f, 1.00f, 0.65f);
            hpBarrierFill.style.display = DisplayStyle.None;
            hpBarWrap.Add(hpBarrierFill);

            hpLabel = HudChrome.AddLabel(hpBarWrap, "1900 / 1900", 11f, Color.white, bold: true, spacing: 0.9f);
            hpLabel.style.unityTextOutlineWidth = 0.8f;
            hpLabel.style.unityTextOutlineColor = new Color(0.02f, 0.03f, 0.06f, 0.98f);
            topCluster.Add(hpBarWrap);
            root.Add(topCluster);

            // Bottom-right angled royal-blue comic ribbon with ammo counter & cylinder chamber pips.
            bottomRibbon = HudChrome.Row();
            bottomRibbon.style.position = Position.Absolute;
            bottomRibbon.style.right = -36f;
            bottomRibbon.style.bottom = 18f;
            bottomRibbon.style.minWidth = 330f;
            bottomRibbon.style.height = 52f;
            bottomRibbon.style.paddingLeft = 26f;
            bottomRibbon.style.paddingRight = 56f;
            bottomRibbon.style.justifyContent = Justify.FlexEnd;
            bottomRibbon.style.backgroundColor = RibbonBg;
            bottomRibbon.style.borderTopWidth = 2f;
            bottomRibbon.style.borderBottomWidth = 3f;
            bottomRibbon.style.borderTopColor = RibbonEdge;
            bottomRibbon.style.borderBottomColor = new Color(0.02f, 0.04f, 0.10f, 0.96f);
            bottomRibbon.style.rotate = new StyleRotate(new Rotate(new Angle(-7f, AngleUnit.Degree)));

            pipsRow = HudChrome.Row();
            pipsRow.style.marginRight = 14f;
            var pipBorder = new Color(0.95f, 0.96f, 1f, 0.85f);
            for (int i = 0; i < MaxPips; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.style.width = pip.style.height = 11f;
                pip.style.marginRight = 5f;
                HudChrome.Border(pip, 1.5f, pipBorder, 6f);
                pip.style.display = DisplayStyle.None;
                pips[i] = pip;
                pipsRow.Add(pip);
            }
            bottomRibbon.Add(pipsRow);

            ammoLabel = HudChrome.AddLabel(bottomRibbon, "6/6", 19f, Color.white, bold: true, spacing: 1.2f);
            ammoLabel.style.marginRight = 12f;
            bottomTitle = HudChrome.AddLabel(bottomRibbon, "ПРИЦЕЛ", 16f, RibbonText, bold: true, spacing: 1.8f);
            root.Add(bottomRibbon);

            // Center vector reticle: precision iron-sight dot + chambering arc + X hitmarker.
            reticleLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            reticleLayer.StretchToParentSize();
            reticleLayer.generateVisualContent += DrawReticle;
            root.Add(reticleLayer);

            // Punchy comic headshot callout banner right below the center reticle.
            headshotBanner = HudChrome.AddLabel(root, "ХЕДШОТ!", 19f, new Color(1.00f, 0.88f, 0.34f, 1f), bold: true, spacing: 2.6f);
            headshotBanner.style.position = Position.Absolute;
            headshotBanner.style.left = headshotBanner.style.top = Length.Percent(50f);
            headshotBanner.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), 32f));
            headshotBanner.style.unityTextOutlineWidth = 1.4f;
            headshotBanner.style.unityTextOutlineColor = new Color(0.62f, 0.06f, 0.09f, 0.98f);
            headshotBanner.style.display = DisplayStyle.None;

            // Bottom-center slim timer bar and control hint.
            timerWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            timerWrap.style.position = Position.Absolute;
            timerWrap.style.left = timerWrap.style.right = 0f;
            timerWrap.style.bottom = 14f;
            timerWrap.style.alignItems = Align.Center;

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.width = 240f;
            track.style.height = 4f;
            track.style.backgroundColor = new Color(0.03f, 0.05f, 0.10f, 0.82f);
            HudChrome.Radius(track, 2f);
            track.style.overflow = Overflow.Hidden;
            track.style.marginBottom = 6f;

            timerFill = new VisualElement { pickingMode = PickingMode.Ignore };
            timerFill.style.height = timerFill.style.width = Length.Percent(100f);
            timerFill.style.backgroundColor = new Color(0.24f, 0.72f, 1.00f, 0.96f);
            track.Add(timerFill);
            timerWrap.Add(track);

            hintLabel = HudChrome.AddLabel(timerWrap, "[Q / ЛКМ] ВЫСТРЕЛ   ·   [ПКМ / S] ВЫХОД",
                11f, new Color(0.92f, 0.94f, 0.98f, 0.86f), bold: true, spacing: 1.1f);
            root.Add(timerWrap);

            // Minimal prompt below center reticle for permanent FPS mode (e.g. empty drum reload reminder).
            freePromptLabel = HudChrome.AddLabel(root, "", 12f, PromptReloadCol, bold: true, spacing: 1.4f);
            freePromptLabel.style.position = Position.Absolute;
            freePromptLabel.style.left = freePromptLabel.style.top = Length.Percent(50f);
            freePromptLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), 28f));
            freePromptLabel.style.unityTextOutlineWidth = 1.0f;
            freePromptLabel.style.unityTextOutlineColor = new Color(0.03f, 0.04f, 0.08f, 0.95f);
            freePromptLabel.style.display = DisplayStyle.None;

            freeHintLabel = HudChrome.AddLabel(root, "", 11f, new Color(0.92f, 0.94f, 0.98f, 0.78f), bold: true, spacing: 0.8f);
            freeHintLabel.style.position = Position.Absolute;
            freeHintLabel.style.right = 18f;
            freeHintLabel.style.top = 46f;
            freeHintLabel.style.unityTextOutlineWidth = 0.9f;
            freeHintLabel.style.unityTextOutlineColor = new Color(0.03f, 0.04f, 0.08f, 0.92f);
            freeHintLabel.style.display = DisplayStyle.None;

            // Sleek CS2-style Weapon + Live Speedometer telemetry card floating above bottom-right inventory.
            freeTelemetryCard = HudChrome.StyleBox(
                new VisualElement { name = "fp-telemetry-card", pickingMode = PickingMode.Ignore },
                padV: 6.5f, padH: 10f, bg: TelBg, border: TelGunBorder, radius: 3f);
            freeTelemetryCard.style.position = Position.Absolute;
            freeTelemetryCard.style.right = 12f;
            freeTelemetryCard.style.bottom = 186f;
            freeTelemetryCard.style.minWidth = 214f;
            freeTelemetryCard.style.flexDirection = FlexDirection.Column;
            freeTelemetryCard.style.alignItems = Align.Stretch;
            freeTelemetryCard.style.borderRightWidth = 3f;
            freeTelemetryCard.style.borderRightColor = TelGunAccent;
            freeTelemetryCard.style.display = DisplayStyle.None;

            var telTopRow = HudChrome.Row();
            telTopRow.style.justifyContent = Justify.SpaceBetween;
            telTopRow.style.marginBottom = 4f;
            freeWeaponLabel = HudChrome.AddLabel(telTopRow, "РЕВОЛЬВЕР", 12f, RibbonText, bold: true, spacing: 1.4f);
            freeWeaponLabel.style.marginRight = 10f;

            freeSpeedPill = HudChrome.StyleBox(
                new VisualElement { pickingMode = PickingMode.Ignore },
                padV: 1f, padH: 7f, bg: SpeedSlateBg, border: SpeedSlateBorder, radius: 2f);
            freeSpeedLabel = HudChrome.AddLabel(freeSpeedPill, "СКР 330", 10.5f, SpeedSlateText, bold: true, spacing: 0.7f);
            telTopRow.Add(freeSpeedPill);
            freeTelemetryCard.Add(telTopRow);

            freeAmmoRow = HudChrome.Row();
            freeAmmoRow.style.justifyContent = Justify.SpaceBetween;
            freeAmmoRow.style.marginBottom = 4f;
            freeAmmoPipsRow = HudChrome.Row();
            var freePipBorder = new Color(0.96f, 0.94f, 0.84f, 0.75f);
            for (int i = 0; i < MaxFreePips; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.style.width = p.style.height = 8f;
                p.style.marginRight = 4f;
                HudChrome.Border(p, 1f, freePipBorder, 4f);
                p.style.display = DisplayStyle.None;
                freeAmmoPips[i] = p;
                freeAmmoPipsRow.Add(p);
            }
            freeAmmoRow.Add(freeAmmoPipsRow);
            freeAmmoLabel = HudChrome.AddLabel(freeAmmoRow, "6 / 6", 13.5f, Color.white, bold: true, spacing: 0.9f);
            freeTelemetryCard.Add(freeAmmoRow);

            freeKnifeAttacksLabel = HudChrome.AddLabel(freeTelemetryCard, "", 10f, new Color(0.97f, 0.86f, 0.78f, 0.94f), bold: true, spacing: 0.4f);
            freeKnifeAttacksLabel.style.marginBottom = 4f;
            freeKnifeAttacksLabel.style.display = DisplayStyle.None;

            freeSwitchHintLabel = HudChrome.AddLabel(freeTelemetryCard, "", 9.5f, new Color(0.64f, 0.72f, 0.82f, 0.88f), bold: true, spacing: 0.5f);
            freeSwitchHintLabel.style.borderTopWidth = 1f;
            freeSwitchHintLabel.style.borderTopColor = new Color(1f, 1f, 1f, 0.09f);
            freeSwitchHintLabel.style.paddingTop = 3f;

            root.Add(freeTelemetryCard);
            parent?.Add(root);
        }

        internal void ShowRejectionPrompt(string text)
        {
            if (!visible || showingComboChrome || string.IsNullOrEmpty(text)) return;
            rejectPromptText = text;
            rejectPromptUntil = Time.unscaledTime + RejectionPromptDuration;
        }

        public void Update(Simulation world, Unit own, UnitViews views, bool suppress, bool freeCursor = false,
            int lockedTargetId = -1, bool lockedTargetInRange = false)
        {
            IFirstPersonAimAbility fp = null;
            IFirstPersonModeAbility fpMode = null;
            IAmmoDrumAbility ammoDrum = null;
            if (!suppress && world != null && own != null && own.IsAlive)
            {
                for (int i = 0; i < own.Abilities.Count; i++)
                {
                    var ab = own.Abilities[i];
                    if (fp == null && ab is IFirstPersonAimAbility cand && cand.IsFirstPersonActive(own))
                        fp = cand;
                    if (fpMode == null && ab is IFirstPersonModeAbility mode && mode.IsFirstPersonModeActive(own))
                        fpMode = mode;
                    if (ammoDrum == null && ab is IAmmoDrumAbility drum)
                        ammoDrum = drum;
                }
            }

            if (fp == null && fpMode == null)
            {
                ClearTargetLockCircle(markDirty: false);
                rejectPromptText = null;
                rejectPromptUntil = 0f;
                if (visible)
                {
                    visible = false;
                    shownHp = -1;
                    shownMaxHp = -1;
                    shownBarrier = -1;
                    hpDamageFlash = 0f;
                    shownFreeTelemetryVisible = false;
                    shownFreeKnife = -1;
                    shownFreeSpeed = -1;
                    shownFreeSpeedTier = -1;
                    shownFreeAmmo = -1;
                    shownFreeMaxAmmo = -1;
                    knifeEquippedDraw = false;
                    knifeMeleeState = 0;
                    knifeCdFraction = 0f;
                    knifeCdPeak = 0f;
                    freeTelemetryCard.style.display = DisplayStyle.None;
                    hpBarWrap.style.borderLeftColor = hpBarWrap.style.borderRightColor =
                        hpBarWrap.style.borderTopColor = hpBarWrap.style.borderBottomColor = HpBorderNormal;
                    root.style.display = DisplayStyle.None;
                }
                return;
            }

            if (!visible)
            {
                visible = true;
                root.style.display = DisplayStyle.Flex;
            }

            bool isComboMode = fp != null;
            if (isComboMode != showingComboChrome)
            {
                showingComboChrome = isComboMode;
                var comboDisp = isComboMode ? DisplayStyle.Flex : DisplayStyle.None;
                topCluster.style.display = comboDisp;
                bottomRibbon.style.display = comboDisp;
                timerWrap.style.display = comboDisp;
                if (!isComboMode)
                {
                    headshotBanner.style.display = DisplayStyle.None;
                    headshotBannerAlpha = 0f;
                }
                else
                {
                    ClearTargetLockCircle(markDirty: true);
                    rejectPromptText = null;
                    rejectPromptUntil = 0f;
                    shownFreePrompt = null;
                    shownFreePromptOpacity = 1f;
                    freePromptLabel.style.opacity = 1f;
                    shownFreeHint = null;
                    shownFreeTelemetryVisible = false;
                    freePromptLabel.style.display = DisplayStyle.None;
                    freeHintLabel.style.display = DisplayStyle.None;
                    freeTelemetryCard.style.display = DisplayStyle.None;
                    if (knifeEquippedDraw || knifeMeleeState != 0 || knifeCdFraction > 0f)
                    {
                        knifeEquippedDraw = false;
                        knifeMeleeState = 0;
                        knifeCdFraction = 0f;
                        knifeCdPeak = 0f;
                        reticleLayer.MarkDirtyRepaint();
                    }
                }
            }

            if (!isComboMode)
            {
                float freeOpacity = freeCursor ? 0.25f : 1f;
                if (Mathf.Abs(freeOpacity - shownBlend) > 0.01f)
                {
                    shownBlend = freeOpacity;
                    root.style.opacity = freeOpacity;
                }

                var settings = GameSettings.Current;
                var freeLock = views != null ? views.FirstPersonTargetLock : FirstPersonLockKind.None;
                bool knifeEquipped = Simulation.IsFirstPersonSecondaryWeapon(own)
                    || (views != null && views.FirstPersonKnifeEquipped);

                UpdateFreeTelemetry(own, ammoDrum, settings, knifeEquipped, show: !freeCursor);

                float rejectRem = !string.IsNullOrEmpty(rejectPromptText) ? rejectPromptUntil - Time.unscaledTime : 0f;
                if (rejectRem <= 0f) rejectPromptText = null;

                string prompt = "";
                Color promptColor = PromptReloadCol;
                float promptOpacity = 1f;
                if (!freeCursor && rejectRem > 0f)
                {
                    prompt = rejectPromptText;
                    promptColor = PromptRejectCol;
                    promptOpacity = Mathf.Clamp01(rejectRem / 0.35f);
                }
                else if (!freeCursor && !knifeEquipped && ammoDrum != null && ammoDrum.Ammo <= 0)
                {
                    string reloadKey = settings.GetFirstPersonBind(FirstPersonBinding.Reload).FormatShort();
                    if (string.IsNullOrEmpty(reloadKey)) reloadKey = "R";
                    prompt = $"ПЕРЕЗАРЯДКА [{reloadKey}]";
                }
                else if (!freeCursor && !knifeEquipped && freeLock == FirstPersonLockKind.OutOfRange)
                {
                    prompt = "ВНЕ ДАЛЬНОСТИ";
                    promptColor = PromptOutOfRangeCol;
                }
                if (prompt != shownFreePrompt || promptColor != shownFreePromptColor)
                {
                    shownFreePrompt = prompt;
                    shownFreePromptColor = promptColor;
                    freePromptLabel.text = prompt;
                    freePromptLabel.style.color = promptColor;
                    freePromptLabel.style.display = string.IsNullOrEmpty(prompt) ? DisplayStyle.None : DisplayStyle.Flex;
                }
                if (Mathf.Abs(promptOpacity - shownFreePromptOpacity) > 0.01f)
                {
                    shownFreePromptOpacity = promptOpacity;
                    freePromptLabel.style.opacity = promptOpacity;
                }

                string cursorHint = settings.ShowControlsHint
                    ? BuildFreeHint(settings, freeCursor, knifeEquipped)
                    : "";
                if (cursorHint != shownFreeHint)
                {
                    shownFreeHint = cursorHint;
                    freeHintLabel.text = cursorHint;
                    freeHintLabel.style.display = string.IsNullOrEmpty(cursorHint) ? DisplayStyle.None : DisplayStyle.Flex;
                }

                byte nextMeleeState = knifeEquipped ? EvaluateKnifeMeleeState(world, own) : (byte)0;
                float rawKnifeCd = knifeEquipped ? Simulation.FirstPersonSecondaryCooldown(own) : 0f;
                if (rawKnifeCd > knifeCdPeak) knifeCdPeak = rawKnifeCd;
                else if (rawKnifeCd <= 0.01f) knifeCdPeak = 0f;
                float nextKnifeCdFrac = rawKnifeCd > 0.01f && knifeCdPeak > 0.05f
                    ? Mathf.Clamp01(rawKnifeCd / knifeCdPeak)
                    : 0f;

                var freeReticle = settings.FirstPersonReticle;
                float freeHit = views != null ? views.FirstPersonHitmarkerAlpha : 0f;
                bool freeHitHead = views != null && views.FirstPersonHitmarkerHeadshot;
                float freeBanner = views != null ? views.FirstPersonHeadshotBannerAlpha : 0f;
                if (Mathf.Abs(freeBanner - headshotBannerAlpha) > 0.01f)
                {
                    headshotBannerAlpha = freeBanner;
                    if (freeBanner > 0.01f)
                    {
                        headshotBanner.style.display = DisplayStyle.Flex;
                        headshotBanner.style.opacity = Mathf.Clamp01(freeBanner * 1.4f);
                        float pop = 1f + Mathf.Pow(Mathf.Clamp01(freeBanner), 2f) * 0.24f;
                        headshotBanner.style.scale = new StyleScale(new Scale(new Vector3(pop, pop, 1f)));
                    }
                    else
                    {
                        headshotBanner.style.display = DisplayStyle.None;
                    }
                }
                if (freeLock != targetLock
                    || freeReticle != reticleStyle
                    || knifeEquipped != knifeEquippedDraw
                    || nextMeleeState != knifeMeleeState
                    || Mathf.Abs(nextKnifeCdFrac - knifeCdFraction) > 0.02f
                    || freeHitHead != hitmarkerHeadshot
                    || Mathf.Abs(freeHit - hitmarkerAlpha) > 0.01f
                    || delayFraction > 0.01f)
                {
                    targetLock = freeLock;
                    reticleStyle = freeReticle;
                    knifeEquippedDraw = knifeEquipped;
                    knifeMeleeState = nextMeleeState;
                    knifeCdFraction = nextKnifeCdFrac;
                    hitmarkerAlpha = freeHit;
                    hitmarkerHeadshot = freeHitHead;
                    delayFraction = 0f;
                    reticleLayer.MarkDirtyRepaint();
                }
                UpdateTargetLockState(world, views, allowed: !freeCursor && !suppress, lockedTargetId, lockedTargetInRange);
                return;
            }

            float blend = Mathf.Clamp01(fp.FirstPersonBlend);
            if (Mathf.Abs(blend - shownBlend) > 0.01f)
            {
                shownBlend = blend;
                root.style.opacity = Mathf.SmoothStep(0f, 1f, blend);
            }

            string heroName = HeroVisual.For(own.Loadout).Name;
            if (heroName != shownHeroName)
            {
                shownHeroName = heroName;
                topTitle.text = heroName;
            }

            float maxHpF = Mathf.Max(1f, own.MaxHealth);
            float hpF = Mathf.Clamp(own.Health, 0f, maxHpF);
            float barrierF = Mathf.Max(0f, own.Barrier);
            int hpInt = Mathf.CeilToInt(hpF);
            int maxHpInt = Mathf.CeilToInt(maxHpF);
            int barrierInt = Mathf.CeilToInt(barrierF);
            if (shownHp >= 0 && hpInt < shownHp)
                hpDamageFlash = 1f;
            if (hpInt != shownHp || maxHpInt != shownMaxHp || barrierInt != shownBarrier)
            {
                shownHp = hpInt;
                shownMaxHp = maxHpInt;
                shownBarrier = barrierInt;
                float hpPct = Mathf.Clamp01(hpF / maxHpF);
                hpBarFill.style.width = Length.Percent(hpPct * 100f);
                hpBarFill.style.backgroundColor = hpPct > 0.50f ? HpHighCol : (hpPct > 0.25f ? HpMidCol : HpLowCol);
                if (barrierInt > 0)
                {
                    float barPct = Mathf.Clamp01(barrierF / maxHpF);
                    hpBarrierFill.style.display = DisplayStyle.Flex;
                    hpBarrierFill.style.width = Length.Percent(barPct * 100f);
                    hpLabel.text = $"{hpInt} (+{barrierInt}) / {maxHpInt}";
                }
                else
                {
                    hpBarrierFill.style.display = DisplayStyle.None;
                    hpLabel.text = $"{hpInt} / {maxHpInt}";
                }
            }
            if (hpDamageFlash > 0f)
            {
                hpDamageFlash = Mathf.Max(0f, hpDamageFlash - Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 3.2f);
                var borderCol = Color.Lerp(HpBorderNormal, HpBorderDamage, hpDamageFlash);
                hpBarWrap.style.borderLeftColor = hpBarWrap.style.borderRightColor =
                    hpBarWrap.style.borderTopColor = hpBarWrap.style.borderBottomColor = borderCol;
            }

            int maxShots = Mathf.Clamp(fp.FirstPersonMaxShots, 1, MaxPips);
            int remShots = Mathf.Clamp(fp.FirstPersonShotsRemaining, 0, maxShots);
            if (remShots != shownShots || maxShots != shownMaxShots)
            {
                shownShots = remShots;
                shownMaxShots = maxShots;
                ammoLabel.text = $"{remShots}/{maxShots}";
                ammoLabel.style.color = remShots == 1 ? PipFinal : Color.white;
                for (int i = 0; i < MaxPips; i++)
                {
                    if (i >= maxShots)
                    {
                        pips[i].style.display = DisplayStyle.None;
                        continue;
                    }
                    pips[i].style.display = DisplayStyle.Flex;
                    bool loaded = i < remShots;
                    bool isLastChamber = remShots == 1 && i == 0;
                    pips[i].style.backgroundColor = !loaded ? PipEmpty : (isLastChamber ? PipFinal : PipLoaded);
                }
            }

            float dur = Mathf.Max(0.01f, fp.FirstPersonAimDuration);
            float timeFrac = Mathf.Clamp01(fp.FirstPersonAimRemaining / dur);
            timerFill.style.width = Length.Percent(timeFrac * 100f);

            var fireKey = GameSettings.Current.GetSlotBind(fp.FirstPersonFireSlot).FormatShort();
            if (string.IsNullOrEmpty(fireKey)) fireKey = "Q";
            var stopKey = GameSettings.Current.GetActionBind(ActionBinding.Stop).FormatShort();
            if (string.IsNullOrEmpty(stopKey)) stopKey = "S";
            string hint = $"[{fireKey} / ЛКМ] ВЫСТРЕЛ   ·   [ПКМ / {stopKey}] ВЫХОД";
            if (hint != shownHint)
            {
                shownHint = hint;
                hintLabel.text = hint;
            }

            var nextLock = views != null ? views.FirstPersonTargetLock : FirstPersonLockKind.None;
            var nextReticle = GameSettings.Current.FirstPersonReticle;
            float nextHit = views != null ? views.FirstPersonHitmarkerAlpha : 0f;
            bool nextHitHead = views != null && views.FirstPersonHitmarkerHeadshot;
            float nextBanner = views != null ? views.FirstPersonHeadshotBannerAlpha : 0f;
            float nextDelay = fp.FirstPersonShotCooldown > 1e-4f
                ? Mathf.Clamp01(fp.FirstPersonShotDelayRemaining / fp.FirstPersonShotCooldown)
                : 0f;
            if (Mathf.Abs(nextBanner - headshotBannerAlpha) > 0.01f)
            {
                headshotBannerAlpha = nextBanner;
                if (nextBanner > 0.01f)
                {
                    headshotBanner.style.display = DisplayStyle.Flex;
                    headshotBanner.style.opacity = Mathf.Clamp01(nextBanner * 1.4f);
                    float pop = 1f + Mathf.Pow(Mathf.Clamp01(nextBanner), 2f) * 0.24f;
                    headshotBanner.style.scale = new StyleScale(new Scale(new Vector3(pop, pop, 1f)));
                }
                else
                {
                    headshotBanner.style.display = DisplayStyle.None;
                }
            }
            if (nextLock != targetLock
                || nextReticle != reticleStyle
                || nextHitHead != hitmarkerHeadshot
                || Mathf.Abs(nextHit - hitmarkerAlpha) > 0.01f
                || Mathf.Abs(nextDelay - delayFraction) > 0.01f)
            {
                targetLock = nextLock;
                reticleStyle = nextReticle;
                hitmarkerAlpha = nextHit;
                hitmarkerHeadshot = nextHitHead;
                delayFraction = nextDelay;
                reticleLayer.MarkDirtyRepaint();
            }
        }

        void DrawReticle(MeshGenerationContext ctx)
        {
            var rect = reticleLayer.contentRect;
            if (rect.width <= 1f || rect.height <= 1f) return;
            var p = ctx.painter2D;
            var c = new Vector2(rect.width * 0.5f, rect.height * 0.5f);

            DrawTargetLockCircle(p);

            bool headLock = !knifeEquippedDraw && targetLock == FirstPersonLockKind.Head;
            bool bodyLock = !knifeEquippedDraw && targetLock == FirstPersonLockKind.Body;
            bool outOfRange = !knifeEquippedDraw && targetLock == FirstPersonLockKind.OutOfRange;
            bool hideReticle = reticleStyle == FirstPersonReticleStyle.None;

            if (!hideReticle)
            {
                if (knifeEquippedDraw)
                {
                    bool meleeBack = knifeMeleeState >= 2;
                    bool meleeInRange = knifeMeleeState >= 1;
                    Color meleeColor = meleeBack
                        ? KnifeBackstabCol
                        : (meleeInRange
                            ? KnifeRangeCol
                            : new Color(KnifeIdleCol.r, KnifeIdleCol.g, KnifeIdleCol.b, knifeCdFraction > 0.02f ? 0.56f : 0.94f));
                    DrawReticleShape(p, c, reticleStyle, meleeColor, scale: 1f, emphasized: meleeInRange);

                    if (knifeCdFraction > 0.02f)
                    {
                        float readyFrac = 1f - knifeCdFraction;
                        float ringR = reticleStyle == FirstPersonReticleStyle.Dot ? 15f : 19f;
                        p.lineWidth = 1.9f;
                        p.strokeColor = new Color(0.04f, 0.05f, 0.09f, 0.52f);
                        p.BeginPath();
                        p.Arc(c, ringR, 0f, 360f);
                        p.Stroke();

                        p.strokeColor = new Color(1.00f, 0.54f, 0.28f, 0.90f);
                        p.BeginPath();
                        p.Arc(c, ringR, -90f, -90f + 360f * readyFrac);
                        p.Stroke();
                    }
                    else if (meleeInRange)
                    {
                        float r = reticleStyle == FirstPersonReticleStyle.Dot ? 12.5f : 17.5f;
                        DrawMeleeRangeArcs(p, c, r, meleeColor, backstab: meleeBack);
                    }
                }
                else
                {
                    Color mainColor = headLock
                        ? new Color(1.00f, 0.88f, 0.28f, 1f)
                        : (bodyLock
                            ? new Color(1.00f, 0.24f, 0.16f, 1f)
                            : (outOfRange
                                ? ReticleOutOfRangeCol
                                : new Color(0.98f, 0.99f, 1.00f, delayFraction > 0.05f ? 0.52f : 0.96f)));
                    DrawReticleShape(p, c, reticleStyle, mainColor, scale: 1f, emphasized: headLock || bodyLock);

                    // Thin chambering progress ring while cocking next round.
                    if (delayFraction > 0.01f)
                    {
                        float readyFrac = 1f - delayFraction;
                        float ringR = reticleStyle == FirstPersonReticleStyle.Dot ? 17f : 21f;
                        p.lineWidth = 2.0f;
                        p.strokeColor = new Color(0.04f, 0.06f, 0.12f, 0.55f);
                        p.BeginPath();
                        p.Arc(c, ringR, 0f, 360f);
                        p.Stroke();

                        p.strokeColor = new Color(0.28f, 0.84f, 1.00f, 0.92f);
                        p.BeginPath();
                        p.Arc(c, ringR, -90f, -90f + 360f * readyFrac);
                        p.Stroke();
                    }
                    else if (headLock)
                    {
                        // Blazing gold headshot diamond lock around the center sight.
                        float d = reticleStyle == FirstPersonReticleStyle.Dot ? 12.5f : 17.5f;
                        p.lineWidth = 2.1f;
                        p.strokeColor = new Color(1.00f, 0.86f, 0.24f, 0.96f);
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(0f, -d));
                        p.LineTo(c + new Vector2(d, 0f));
                        p.LineTo(c + new Vector2(0f, d));
                        p.LineTo(c + new Vector2(-d, 0f));
                        p.ClosePath();
                        p.Stroke();

                        // Crisp crimson outer cross ticks signaling critical headshot alignment.
                        p.lineWidth = 1.8f;
                        p.strokeColor = new Color(1.00f, 0.28f, 0.18f, 0.92f);
                        float t0 = d + 3f;
                        float t1 = d + 8f;
                        DrawTick(p, c + new Vector2(0f, -t0), c + new Vector2(0f, -t1));
                        DrawTick(p, c + new Vector2(0f,  t0), c + new Vector2(0f,  t1));
                        DrawTick(p, c + new Vector2(-t0, 0f), c + new Vector2(-t1, 0f));
                        DrawTick(p, c + new Vector2( t0, 0f), c + new Vector2( t1, 0f));
                    }
                    else if (bodyLock)
                    {
                        // Crisp target-acquired corner brackets.
                        p.lineWidth = 1.8f;
                        p.strokeColor = new Color(1.00f, 0.30f, 0.18f, 0.92f);
                        float r = reticleStyle == FirstPersonReticleStyle.Dot ? 13f : 18f;
                        const float len = 5f;
                        DrawBracket(p, c + new Vector2(-r, -r), new Vector2(len, 0f), new Vector2(0f, len));
                        DrawBracket(p, c + new Vector2( r, -r), new Vector2(-len, 0f), new Vector2(0f, len));
                        DrawBracket(p, c + new Vector2(-r,  r), new Vector2(len, 0f), new Vector2(0f, -len));
                        DrawBracket(p, c + new Vector2( r,  r), new Vector2(-len, 0f), new Vector2(0f, -len));
                    }
                    else if (outOfRange)
                    {
                        // Open 45° steel-cyan diagonal arcs + outer ticks: enemy aligned, beyond effective range.
                        float r = reticleStyle == FirstPersonReticleStyle.Dot ? 14f : 19f;
                        DrawOutOfRangeRing(p, c, r, ReticleOutOfRangeCol);
                    }
                }
            }

            // Crisp FPS X hitmarker flash when a bullet connects (double-layered gold+crimson on headshot).
            if (hitmarkerAlpha > 0.01f)
            {
                float a = Mathf.Clamp01(hitmarkerAlpha);
                float inner = (hitmarkerHeadshot ? 8f : 7f) + (1f - a) * 3f;
                float outer = (hitmarkerHeadshot ? 23f : 17f) + (1f - a) * 6f;
                if (hitmarkerHeadshot)
                {
                    p.lineWidth = 4.2f;
                    p.strokeColor = new Color(0.95f, 0.16f, 0.14f, a * 0.90f);
                    DrawCrossTicks(p, c, inner, outer);
                    p.lineWidth = 2.4f;
                    p.strokeColor = new Color(1.00f, 0.92f, 0.36f, a);
                    DrawCrossTicks(p, c, inner - 1f, outer - 2f);
                }
                else
                {
                    p.lineWidth = 2.6f;
                    p.strokeColor = new Color(1.00f, 0.34f, 0.22f, a);
                    DrawCrossTicks(p, c, inner, outer);
                }
            }
        }

        internal static void DrawReticleShape(
            Painter2D p, Vector2 c, FirstPersonReticleStyle style, Color mainColor, float scale = 1f, bool emphasized = false)
        {
            var outline = new Color(0.02f, 0.02f, 0.04f, 0.90f);
            switch (style)
            {
                case FirstPersonReticleStyle.Cross:
                    DrawCrossArms(p, c, gap: 4.5f * scale, len: 8.5f * scale, width: 2.0f * scale, mainColor, outline, includeTop: true);
                    break;

                case FirstPersonReticleStyle.CrossDot:
                    DrawCrossArms(p, c, gap: 5.5f * scale, len: 7.5f * scale, width: 1.9f * scale, mainColor, outline, includeTop: true);
                    DrawCenterDot(p, c, radius: (emphasized ? 2.6f : 2.0f) * scale, mainColor, outline);
                    break;

                case FirstPersonReticleStyle.CircleDot:
                {
                    float r = 10.5f * scale;
                    p.lineWidth = 3.4f * scale;
                    p.strokeColor = outline;
                    p.BeginPath();
                    p.Arc(c, r, 0f, 360f);
                    p.Stroke();

                    p.lineWidth = 1.6f * scale;
                    p.strokeColor = mainColor;
                    p.BeginPath();
                    p.Arc(c, r, 0f, 360f);
                    p.Stroke();

                    DrawCrossArms(p, c, gap: r + 1.5f * scale, len: 3.5f * scale, width: 1.5f * scale, mainColor, outline, includeTop: true);
                    DrawCenterDot(p, c, radius: (emphasized ? 2.7f : 2.1f) * scale, mainColor, outline);
                    break;
                }

                case FirstPersonReticleStyle.TShape:
                    DrawCrossArms(p, c, gap: 4.8f * scale, len: 8.2f * scale, width: 2.0f * scale, mainColor, outline, includeTop: false);
                    DrawCenterDot(p, c, radius: (emphasized ? 2.5f : 1.9f) * scale, mainColor, outline);
                    break;

                case FirstPersonReticleStyle.None:
                    break;

                default:
                    DrawCenterDot(p, c, radius: (emphasized ? 3.2f : 2.2f) * scale, mainColor, outline);
                    break;
            }
        }

        static void DrawCenterDot(Painter2D p, Vector2 c, float radius, Color mainColor, Color outline)
        {
            p.fillColor = outline;
            p.BeginPath();
            p.Arc(c, radius + 1.7f, 0f, 360f);
            p.Fill();

            p.fillColor = mainColor;
            p.BeginPath();
            p.Arc(c, radius, 0f, 360f);
            p.Fill();
        }

        static void DrawCrossArms(Painter2D p, Vector2 c, float gap, float len, float width, Color mainColor, Color outline, bool includeTop)
        {
            float a = gap;
            float b = gap + len;
            float pad = 1.0f;

            p.lineWidth = width + 2.0f;
            p.strokeColor = outline;
            DrawTick(p, c + new Vector2(-a + pad, 0f), c + new Vector2(-b - pad, 0f));
            DrawTick(p, c + new Vector2( a - pad, 0f), c + new Vector2( b + pad, 0f));
            DrawTick(p, c + new Vector2(0f,  a - pad), c + new Vector2(0f,  b + pad));
            if (includeTop) DrawTick(p, c + new Vector2(0f, -a + pad), c + new Vector2(0f, -b - pad));

            p.lineWidth = width;
            p.strokeColor = mainColor;
            DrawTick(p, c + new Vector2(-a, 0f), c + new Vector2(-b, 0f));
            DrawTick(p, c + new Vector2( a, 0f), c + new Vector2( b, 0f));
            DrawTick(p, c + new Vector2(0f,  a), c + new Vector2(0f,  b));
            if (includeTop) DrawTick(p, c + new Vector2(0f, -a), c + new Vector2(0f, -b));
        }

        static void DrawTick(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void DrawCrossTicks(Painter2D p, Vector2 c, float inner, float outer)
        {
            for (int k = 0; k < 4; k++)
            {
                float sx = (k & 1) == 0 ? 1f : -1f;
                float sy = (k & 2) == 0 ? 1f : -1f;
                p.BeginPath();
                p.MoveTo(c + new Vector2(sx * inner, sy * inner));
                p.LineTo(c + new Vector2(sx * outer, sy * outer));
                p.Stroke();
            }
        }

        void UpdateFreeTelemetry(Unit own, IAmmoDrumAbility ammoDrum, GameSettings settings, bool knifeEquipped, bool show)
        {
            if (show != shownFreeTelemetryVisible)
            {
                shownFreeTelemetryVisible = show;
                freeTelemetryCard.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show || own == null) return;

            sbyte knifeFlag = knifeEquipped ? (sbyte)1 : (sbyte)0;
            if (knifeFlag != shownFreeKnife)
            {
                shownFreeKnife = knifeFlag;
                freeWeaponLabel.text = knifeEquipped ? "НОЖ" : "РЕВОЛЬВЕР";
                freeWeaponLabel.style.color = knifeEquipped ? TelKnifeAccent : RibbonText;
                var borderCol = knifeEquipped ? TelKnifeBorder : TelGunBorder;
                freeTelemetryCard.style.borderLeftColor = freeTelemetryCard.style.borderTopColor =
                    freeTelemetryCard.style.borderBottomColor = borderCol;
                freeTelemetryCard.style.borderRightColor = knifeEquipped ? TelKnifeAccent : TelGunAccent;
                freeKnifeAttacksLabel.style.display = knifeEquipped ? DisplayStyle.Flex : DisplayStyle.None;
            }
            HudChrome.SetDisplay(freeAmmoRow, !knifeEquipped && ammoDrum != null);

            if (knifeEquipped)
            {
                string fireKey = settings.GetFirstPersonBind(FirstPersonBinding.Fire).FormatShort();
                string altKey = settings.GetFirstPersonBind(FirstPersonBinding.AltFire).FormatShort();
                if (string.IsNullOrEmpty(fireKey)) fireKey = "ЛКМ";
                if (string.IsNullOrEmpty(altKey)) altKey = "ПКМ";
                string atkLine = $"{fireKey} — взмах · {altKey} — удар в спину";
                if (atkLine != shownFreeKnifeAttacks)
                {
                    shownFreeKnifeAttacks = atkLine;
                    freeKnifeAttacksLabel.text = atkLine;
                }
            }
            else if (ammoDrum != null)
            {
                int maxAmmo = Mathf.Clamp(ammoDrum.MaxAmmo, 1, MaxFreePips);
                int ammo = Mathf.Clamp(ammoDrum.Ammo, 0, maxAmmo);
                if (ammo != shownFreeAmmo || maxAmmo != shownFreeMaxAmmo)
                {
                    shownFreeAmmo = ammo;
                    shownFreeMaxAmmo = maxAmmo;
                    freeAmmoLabel.text = $"{ammo} / {maxAmmo}";
                    freeAmmoLabel.style.color = ammo <= 1 ? PipFinal : Color.white;
                    for (int i = 0; i < MaxFreePips; i++)
                    {
                        if (i >= maxAmmo)
                        {
                            freeAmmoPips[i].style.display = DisplayStyle.None;
                            continue;
                        }
                        freeAmmoPips[i].style.display = DisplayStyle.Flex;
                        bool loaded = i < ammo;
                        freeAmmoPips[i].style.backgroundColor = !loaded ? PipEmpty : (ammo == 1 ? PipFinal : PipLoaded);
                    }
                }
            }

            string switchKey = settings.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon).FormatShort();
            if (string.IsNullOrEmpty(switchKey)) switchKey = "Q";
            string switchHint;
            if (knifeEquipped)
            {
                string inspectKey = settings.GetFirstPersonBind(FirstPersonBinding.InspectWeapon).FormatShort();
                switchHint = string.IsNullOrEmpty(inspectKey)
                    ? $"{switchKey} — Револьвер"
                    : $"{switchKey} — Револьвер   ·   {inspectKey} — Осмотр";
            }
            else
            {
                switchHint = $"{switchKey} — Нож";
            }
            if (switchHint != shownFreeSwitchHint)
            {
                shownFreeSwitchHint = switchHint;
                freeSwitchHintLabel.text = switchHint;
            }

            int speed = Mathf.Max(0, Mathf.RoundToInt(own.CurrentMoveSpeed));
            if (speed != shownFreeSpeed)
            {
                shownFreeSpeed = speed;
                freeSpeedLabel.text = $"СКР {speed}";
            }
            int speedTier = speed >= 750 ? 3 : speed > 600 ? 2 : speed >= 430 ? 1 : 0;
            if (speedTier != shownFreeSpeedTier)
            {
                shownFreeSpeedTier = speedTier;
                Color textCol = speedTier == 3 ? SpeedMaxText
                    : speedTier == 2 ? SpeedCyanText
                    : speedTier == 1 ? SpeedAmberText
                    : SpeedSlateText;
                Color borderCol = speedTier == 3 ? SpeedMaxBorder
                    : speedTier == 2 ? SpeedCyanBorder
                    : speedTier == 1 ? SpeedAmberBorder
                    : SpeedSlateBorder;
                Color bgCol = speedTier == 3 ? SpeedMaxBg
                    : speedTier == 2 ? SpeedCyanBg
                    : speedTier == 1 ? SpeedAmberBg
                    : SpeedSlateBg;
                freeSpeedLabel.style.color = textCol;
                freeSpeedPill.style.backgroundColor = bgCol;
                HudChrome.BorderColor(freeSpeedPill, borderCol);
            }
        }

        static byte EvaluateKnifeMeleeState(Simulation world, Unit own)
        {
            if (world == null || own == null || !own.IsAlive) return 0;
            float fwdX = own.Facing.X, fwdY = own.Facing.Y;
            var cam = HudChrome.MainCamera;
            if (cam != null)
            {
                var cf = cam.transform.forward;
                float lenSq = cf.x * cf.x + cf.z * cf.z;
                if (lenSq > 1e-4f)
                {
                    float inv = 1f / Mathf.Sqrt(lenSq);
                    fwdX = cf.x * inv;
                    fwdY = cf.z * inv;
                }
            }
            float fLenSq = fwdX * fwdX + fwdY * fwdY;
            if (fLenSq > 1e-6f)
            {
                float inv = 1f / Mathf.Sqrt(fLenSq);
                fwdX *= inv;
                fwdY *= inv;
            }
            else
            {
                fwdX = 1f;
                fwdY = 0f;
            }

            const float rangeSq = KnifeMeleeRange * KnifeMeleeRange;
            byte best = 0;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.Team == own.Team || u.IsHiddenByItem) continue;
                if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active && u.MasterState != MasterState.LenLastStand) continue;
                if (world.IsCamouflagedFrom(u, own.Team) || !world.IsVisibleToTeam(u, own.Team)) continue;

                float dx = u.Position.X - own.Position.X;
                float dy = u.Position.Y - own.Position.Y;
                float dSq = dx * dx + dy * dy;
                if (dSq > rangeSq) continue;

                if (dSq > 1f)
                {
                    float invD = 1f / Mathf.Sqrt(dSq);
                    float dirX = dx * invD;
                    float dirY = dy * invD;
                    if (dirX * fwdX + dirY * fwdY < 0.35f) continue;

                    if (u.Kind != UnitKind.Ward)
                    {
                        float efSq = u.Facing.X * u.Facing.X + u.Facing.Y * u.Facing.Y;
                        if (efSq > 1e-6f)
                        {
                            float invEf = 1f / Mathf.Sqrt(efSq);
                            float backDot = dirX * (u.Facing.X * invEf) + dirY * (u.Facing.Y * invEf);
                            if (backDot >= 0.45f) return 2;
                        }
                    }
                }
                best = 1;
            }
            return best;
        }

        static void DrawMeleeRangeArcs(Painter2D p, Vector2 c, float r, Color color, bool backstab)
        {
            var outline = new Color(0.02f, 0.02f, 0.04f, 0.88f);
            float span = backstab ? 34f : 26f;

            p.lineWidth = 3.6f;
            p.strokeColor = outline;
            p.BeginPath(); p.Arc(c, r, -span - 2f, span + 2f); p.Stroke();
            p.BeginPath(); p.Arc(c, r, 180f - span - 2f, 180f + span + 2f); p.Stroke();

            p.lineWidth = backstab ? 2.2f : 1.8f;
            p.strokeColor = color;
            p.BeginPath(); p.Arc(c, r, -span, span); p.Stroke();
            p.BeginPath(); p.Arc(c, r, 180f - span, 180f + span); p.Stroke();

            if (backstab)
            {
                p.lineWidth = 1.7f;
                p.strokeColor = KnifeRangeCol;
                float t0 = r + 3f;
                float t1 = r + 7.5f;
                DrawTick(p, c + new Vector2(-t0, 0f), c + new Vector2(-t1, 0f));
                DrawTick(p, c + new Vector2( t0, 0f), c + new Vector2( t1, 0f));
            }
        }

        static string BuildFreeHint(GameSettings settings, bool freeCursor, bool knifeEquipped)
        {
            if (freeCursor) return "СВОБОДНЫЙ КУРСОР";
            const string sep = "   ·   ";
            string result = "";
            string switchKey = settings.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon).FormatShort();
            if (!string.IsNullOrEmpty(switchKey))
                result = knifeEquipped ? $"[{switchKey}] РЕВОЛЬВЕР" : $"[{switchKey}] НОЖ";
            if (knifeEquipped)
            {
                string inspectKey = settings.GetFirstPersonBind(FirstPersonBinding.InspectWeapon).FormatShort();
                if (!string.IsNullOrEmpty(inspectKey))
                    result = result.Length > 0 ? $"{result}{sep}[{inspectKey}] КРУТИТЬ" : $"[{inspectKey}] КРУТИТЬ";
            }
            string altKey = settings.GetFirstPersonBind(FirstPersonBinding.FreeCursor).FormatShort();
            if (!string.IsNullOrEmpty(altKey))
                result = result.Length > 0 ? $"{result}{sep}[{altKey}] КУРСОР" : $"[{altKey}] КУРСОР";
            return result;
        }

        static void DrawOutOfRangeRing(Painter2D p, Vector2 c, float r, Color color)
        {
            var outline = new Color(0.02f, 0.03f, 0.06f, 0.86f);
            const float halfSpan = 22.5f;
            const float diag = 0.70710678f;
            float tickIn = r + 2.2f;
            float tickOut = r + 5.8f;

            p.lineWidth = 3.5f;
            p.strokeColor = outline;
            for (int k = 0; k < 4; k++)
            {
                float mid = 45f + k * 90f;
                p.BeginPath();
                p.Arc(c, r, mid - (halfSpan + 1.5f), mid + (halfSpan + 1.5f));
                p.Stroke();
            }
            p.lineWidth = 3.2f;
            DrawCrossTicks(p, c, (tickIn - 0.6f) * diag, (tickOut + 0.6f) * diag);

            p.lineWidth = 1.7f;
            p.strokeColor = color;
            for (int k = 0; k < 4; k++)
            {
                float mid = 45f + k * 90f;
                p.BeginPath();
                p.Arc(c, r, mid - halfSpan, mid + halfSpan);
                p.Stroke();
            }
            p.lineWidth = 1.6f;
            DrawCrossTicks(p, c, tickIn * diag, tickOut * diag);
        }

        static void DrawBracket(Painter2D p, Vector2 corner, Vector2 armA, Vector2 armB)
        {
            p.BeginPath();
            p.MoveTo(corner + armA);
            p.LineTo(corner);
            p.LineTo(corner + armB);
            p.Stroke();
        }
    }
}
