using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic anime-cinematic QTE trial overlay: obsidian letterbox bars, beat progress &amp;
    /// guard shard telemetry, vector shrinking timing ring with resolution shockwave, blade-clash
    /// tug-of-war meter, judgment callout, and awakening/failure outcome banner.
    /// Driven exclusively by <see cref="IQteTrialAbility"/> and <see cref="QteTrialHudState"/>.
    /// </summary>
    internal sealed class QteTrialOverlay
    {
        const int MaxBeatPips = 16;
        const int MaxGuardShards = 6;
        const byte PhaseClashId = 240;
        const byte PhaseOutroWinId = 241;
        const byte PhaseOutroFailId = 242;
        const float CoreRadius = 40f;
        const float TargetRadius = 56f;
        const float ApproachStartRadius = 142f;
        const float ApproachMinRadius = 43f;
        const float ShockwaveDuration = 0.42f;
        const float CalloutDuration = 0.80f;
        const float ClashBarWidth = 440f;
        const float ReturnFromBlackHoldDuration = 0.10f;
        const float ReturnFromBlackFadeDuration = 1.00f;

        // Optional hero-agnostic 3D-projected live prompt anchor set by active QTE directors.
        static bool hasLivePromptAnchor;
        static float livePromptAnchorX = 0.5f;
        static float livePromptAnchorY = 0.5f;

        internal static void SetLivePromptAnchor(float viewportX, float topDownY)
        {
            hasLivePromptAnchor = true;
            livePromptAnchorX = Mathf.Clamp(viewportX, 0.22f, 0.78f);
            livePromptAnchorY = Mathf.Clamp(topDownY, 0.24f, 0.72f);
        }

        internal static void ClearLivePromptAnchor()
        {
            hasLivePromptAnchor = false;
        }

        static readonly Color LetterboxBg = new Color(5f / 255f, 4f / 255f, 8f / 255f, 0.92f);
        static readonly Color ObsidianCore = new Color(0.028f, 0.022f, 0.052f, 0.88f);
        static readonly Color IvoryText = new Color(0.98f, 0.96f, 0.94f, 1f);
        static readonly Color MutedCaption = new Color(0.66f, 0.64f, 0.74f, 0.82f);
        static readonly Color DarkOutline = new Color(0.02f, 0.015f, 0.035f, 0.98f);

        // Branch accent palettes (1 = Crimson, 2 = Royal Violet, 3 = Icy Sapphire + Crimson glow)
        static readonly Color Branch1Accent = new Color(1.00f, 0.157f, 0.275f, 1f);   // #FF2846
        static readonly Color Branch1Soft = new Color(1.00f, 0.56f, 0.64f, 0.96f);
        static readonly Color Branch2Accent = new Color(0.761f, 0.294f, 1.00f, 1f);   // #C24BFF
        static readonly Color Branch2Soft = new Color(0.87f, 0.64f, 1.00f, 0.96f);
        static readonly Color Branch3Accent = new Color(0.275f, 0.784f, 1.00f, 1f);   // #46C8FF
        static readonly Color Branch3Soft = new Color(0.68f, 0.91f, 1.00f, 0.96f);

        // Timing ring & judgment colors
        static readonly Color RingApproachIce = new Color(0.91f, 0.97f, 1.00f, 0.96f);
        static readonly Color RingPerfectGold = new Color(1.00f, 0.89f, 0.36f, 1f);
        static readonly Color RingPerfectFlare = new Color(1.00f, 0.97f, 0.82f, 1f);
        static readonly Color RingLateCrimson = new Color(1.00f, 0.16f, 0.28f, 0.98f);
        static readonly Color JudgePerfectCol = new Color(1.00f, 0.88f, 0.32f, 1f);
        static readonly Color JudgeGoodCol = new Color(0.36f, 0.93f, 1.00f, 1f);
        static readonly Color JudgeEarlyCol = new Color(1.00f, 0.68f, 0.22f, 1f);
        static readonly Color JudgeWrongCol = new Color(1.00f, 0.36f, 0.20f, 1f);
        static readonly Color JudgeMissCol = new Color(1.00f, 0.16f, 0.28f, 1f);

        // Pips, shards & clash meter colors
        static readonly Color PipIdleBg = new Color(0.06f, 0.05f, 0.10f, 0.86f);
        static readonly Color PipIdleBorder = new Color(1f, 1f, 1f, 0.20f);
        static readonly Color ShardIntactBg = new Color(1.00f, 0.91f, 0.93f, 0.98f);
        static readonly Color ShardIntactBorder = new Color(1.00f, 0.20f, 0.32f, 1f);
        static readonly Color ShardCrackedBg = new Color(0.14f, 0.05f, 0.08f, 0.56f);
        static readonly Color ShardCrackedBorder = new Color(0.62f, 0.14f, 0.22f, 0.45f);
        static readonly Color ClashPlayerFill = new Color(0.32f, 0.82f, 1.00f, 0.98f);
        static readonly Color ClashOpponentFill = new Color(0.88f, 0.14f, 0.36f, 0.98f);
        static readonly Color ClashKeyBg = new Color(0.05f, 0.04f, 0.09f, 0.94f);
        static readonly Color ClashKeyFlashBg = new Color(0.38f, 0.24f, 0.10f, 0.96f);

        readonly VisualElement root;
        readonly VisualElement ringCanvas;
        readonly VisualElement topBar;
        readonly VisualElement topLeftGroup;
        readonly VisualElement topRightGroup;
        readonly Label titleLabel;
        readonly Label opponentLabel;
        readonly VisualElement[] beatPips = new VisualElement[MaxBeatPips];
        readonly VisualElement guardShardsRow;
        readonly VisualElement[] guardShards = new VisualElement[MaxGuardShards];
        readonly VisualElement bottomBar;
        readonly Label subtitleLabel;

        readonly VisualElement keycapWrap;
        readonly Label keycapLabel;
        readonly Label roleTagLabel;
        readonly Label calloutLabel;

        readonly VisualElement clashWrap;
        readonly VisualElement clashKeycap;
        readonly Label clashKeycapText;
        readonly Label clashLeftName;
        readonly Label clashRightName;
        readonly VisualElement clashBarFrame;
        readonly VisualElement clashBarClip;
        readonly VisualElement clashLeftFill;
        readonly VisualElement clashRightFill;
        readonly VisualElement clashSparkMarker;
        readonly VisualElement clashTimerFill;

        readonly VisualElement outcomeBanner;
        readonly Label outcomeTitle;
        readonly Label outcomeBranch;
        readonly Label outcomeStats;
        readonly VisualElement exitVeil;

        readonly HudMeshBuilder ringMesh = new HudMeshBuilder(1024, 3072);

        GameSettings subscribedSettings;
        int settingsVersion;

        bool visible;
        float overlayFade;
        float guardBreakFlash;
        bool guardShardsShaking;

        // Cached state to avoid per-frame text & style churn
        int shownBranchId = -1;
        int shownOpponentId = -1;
        int shownPhaseId = -1;
        int shownCompletedBeats = -1;
        int shownTotalBeats = -1;
        int shownMissCount = -1;
        int shownMaxMisses = -1;
        QteKey shownExpectedKey = QteKey.None;
        int shownKeySettingsVer = -1;
        bool shownKeycapVisible;
        bool shownClashVisible;
        bool shownPureMovieMode;
        bool pureMovieReachedOutro;
        bool returnFromBlackActive;
        float returnFromBlackElapsed;
        QteTrialOutcome shownOutcome = QteTrialOutcome.None;
        int shownOutcomePerfect = -1;
        int shownOutcomeTotal = -1;
        int shownOutcomePenalty = -1;
        int activeBeatIndex = -1;
        Color currentAccent = Branch1Accent;
        Color currentAccentSoft = Branch1Soft;
        Color currentSecondaryGlow = Branch1Accent;

        // Timing ring draw snapshot
        bool drawTimingRing;
        bool drawPromptResolved;
        QtePromptRole drawPromptRole = QtePromptRole.Defense;
        QtePromptRole shownRoleTag = (QtePromptRole)255;
        float drawAnchorX = 0.5f;
        float drawAnchorY = 0.5f;
        float drawProgress;
        float drawSweetCenter = 0.78f;
        float drawPerfectHalf = 0.06f;
        float drawGoodHalf = 0.14f;
        float ringFadeAlpha;
        bool hasLastRingPose;
        float lastRingAnchorX = 0.5f;
        float lastRingAnchorY = 0.5f;
        float lastRingApproachR = TargetRadius;

        // Resolution shockwave & judgment callout transient animation state
        int lastJudgeSeq = -1;
        bool shockwaveActive;
        float shockwaveTime;
        float shockwaveStartRadius = TargetRadius;
        Vector2 shockwaveAnchor = new Vector2(0.5f, 0.5f);
        QteJudge shockwaveJudge = QteJudge.None;

        bool calloutActive;
        float calloutTime;
        Vector2 calloutAnchor = new Vector2(0.5f, 0.5f);

        // Blade clash transient state
        int lastClashTapSeq = -1;
        float clashTapKick;

        // Outcome banner entrance
        float outcomeAnim;

        public bool IsActive { get; private set; }

        public QteTrialOverlay(VisualElement parent, GameSettings settings)
        {
            root = new VisualElement { name = "qte-trial-overlay", pickingMode = PickingMode.Ignore };
            root.StretchToParentSize();
            root.style.overflow = Overflow.Hidden;
            root.style.display = DisplayStyle.None;
            root.usageHints |= UsageHints.DynamicColor;

            // Fullscreen vector canvas for the shrinking timing ring & resolution shockwaves.
            ringCanvas = new VisualElement { name = "qte-ring-canvas", pickingMode = PickingMode.Ignore };
            ringCanvas.StretchToParentSize();
            ringCanvas.generateVisualContent += DrawRings;
            root.Add(ringCanvas);

            // Top cinematic letterbox bar (~7.5% height).
            topBar = HudChrome.Row();
            topBar.name = "qte-letterbox-top";
            topBar.usageHints |= UsageHints.DynamicColor;
            topBar.style.position = Position.Absolute;
            topBar.style.left = topBar.style.right = topBar.style.top = 0f;
            topBar.style.height = Length.Percent(7.5f);
            topBar.style.minHeight = 56f;
            topBar.style.maxHeight = 90f;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.paddingLeft = topBar.style.paddingRight = 28f;
            topBar.style.backgroundColor = LetterboxBg;
            topBar.style.borderBottomWidth = 1.5f;
            topBar.style.borderBottomColor = Branch1Accent;

            topLeftGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            topLeftGroup.style.flexDirection = FlexDirection.Column;
            topLeftGroup.style.alignItems = Align.FlexStart;
            topLeftGroup.style.justifyContent = Justify.Center;
            titleLabel = HudChrome.AddLabel(topLeftGroup, "МЕНТАЛЬНАЯ АРЕНА", 14.5f, IvoryText, bold: true, spacing: 2.2f);
            opponentLabel = HudChrome.AddLabel(topLeftGroup, "", 10.5f, Branch1Soft, bold: true, spacing: 1.6f);
            opponentLabel.style.marginTop = 2f;
            opponentLabel.style.display = DisplayStyle.None;
            topBar.Add(topLeftGroup);

            topRightGroup = HudChrome.Row();
            topRightGroup.style.justifyContent = Justify.FlexEnd;

            var beatsGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            beatsGroup.style.flexDirection = FlexDirection.Column;
            beatsGroup.style.alignItems = Align.FlexEnd;
            beatsGroup.style.marginRight = 24f;
            var beatsCap = HudChrome.AddLabel(beatsGroup, "ЭТАПЫ", 9f, MutedCaption, bold: true, spacing: 1.5f);
            beatsCap.style.marginBottom = 4f;
            var beatPipsRow = HudChrome.Row();
            for (int i = 0; i < MaxBeatPips; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicColor };
                pip.style.width = 22f;
                pip.style.height = 7f;
                pip.style.marginLeft = i == 0 ? 0f : 5f;
                pip.style.backgroundColor = PipIdleBg;
                HudChrome.Border(pip, 1.5f, PipIdleBorder, 1.5f);
                pip.style.display = DisplayStyle.None;
                beatPips[i] = pip;
                beatPipsRow.Add(pip);
            }
            beatsGroup.Add(beatPipsRow);
            topRightGroup.Add(beatsGroup);

            var guardGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            guardGroup.style.flexDirection = FlexDirection.Column;
            guardGroup.style.alignItems = Align.FlexEnd;
            var guardCap = HudChrome.AddLabel(guardGroup, "ЗАЩИТА", 9f, MutedCaption, bold: true, spacing: 1.5f);
            guardCap.style.marginBottom = 3f;
            guardShardsRow = HudChrome.Row();
            guardShardsRow.usageHints |= UsageHints.DynamicTransform;
            for (int i = 0; i < MaxGuardShards; i++)
            {
                var shard = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
                shard.style.width = 11f;
                shard.style.height = 15f;
                shard.style.marginLeft = i == 0 ? 0f : 7f;
                shard.style.backgroundColor = ShardIntactBg;
                HudChrome.Border(shard, 1.5f, ShardIntactBorder, 1.5f);
                shard.style.rotate = new StyleRotate(new Rotate(new Angle(-14f, AngleUnit.Degree)));
                shard.style.display = DisplayStyle.None;
                guardShards[i] = shard;
                guardShardsRow.Add(shard);
            }
            guardGroup.Add(guardShardsRow);
            topRightGroup.Add(guardGroup);

            topBar.Add(topRightGroup);
            root.Add(topBar);

            // Bottom cinematic letterbox bar (~7.5% height).
            bottomBar = HudChrome.Row();
            bottomBar.name = "qte-letterbox-bottom";
            bottomBar.style.position = Position.Absolute;
            bottomBar.style.left = bottomBar.style.right = bottomBar.style.bottom = 0f;
            bottomBar.style.height = Length.Percent(7.5f);
            bottomBar.style.minHeight = 56f;
            bottomBar.style.maxHeight = 90f;
            bottomBar.style.justifyContent = Justify.Center;
            bottomBar.style.paddingLeft = bottomBar.style.paddingRight = 28f;
            bottomBar.style.backgroundColor = LetterboxBg;
            bottomBar.style.borderTopWidth = 1.5f;
            bottomBar.style.borderTopColor = Branch1Accent;

            subtitleLabel = HudChrome.AddLabel(bottomBar, "", 15.5f, IvoryText, bold: true, center: true, spacing: 1.5f);
            subtitleLabel.style.unityTextOutlineWidth = 1.0f;
            subtitleLabel.style.unityTextOutlineColor = DarkOutline;
            root.Add(bottomBar);

            // Centered bold keycap label inside the shrinking timing ring.
            keycapWrap = new VisualElement { name = "qte-keycap", pickingMode = PickingMode.Ignore };
            keycapWrap.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            keycapWrap.style.position = Position.Absolute;
            keycapWrap.style.width = CoreRadius * 2f;
            keycapWrap.style.height = CoreRadius * 2f;
            keycapWrap.style.justifyContent = Justify.Center;
            keycapWrap.style.alignItems = Align.Center;
            keycapWrap.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), Length.Percent(-50f)));
            keycapWrap.style.display = DisplayStyle.None;

            keycapLabel = HudChrome.AddLabel(keycapWrap, "Q", 30f, Color.white, bold: true, center: true, spacing: 0.8f);
            keycapLabel.usageHints |= UsageHints.DynamicColor;
            keycapLabel.style.unityTextOutlineWidth = 1.4f;
            keycapLabel.style.unityTextOutlineColor = DarkOutline;

            roleTagLabel = HudChrome.AddLabel(keycapWrap, "", 10.5f, Branch3Soft, bold: true, center: true, spacing: 2.0f);
            roleTagLabel.style.position = Position.Absolute;
            roleTagLabel.style.top = -34f;
            roleTagLabel.style.unityTextOutlineWidth = 1.2f;
            roleTagLabel.style.unityTextOutlineColor = DarkOutline;
            root.Add(keycapWrap);

            // Pop-in / fade-out judgment callout near the resolved timing prompt.
            calloutLabel = HudChrome.AddLabel(root, "", 22f, JudgePerfectCol, bold: true, center: true, spacing: 2.2f);
            calloutLabel.name = "qte-judge-callout";
            calloutLabel.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            calloutLabel.style.position = Position.Absolute;
            calloutLabel.style.unityTextOutlineWidth = 1.6f;
            calloutLabel.style.unityTextOutlineColor = DarkOutline;
            calloutLabel.style.display = DisplayStyle.None;

            // Final Blade Clash tug-of-war meter (lower-mid screen ~66%).
            clashWrap = new VisualElement { name = "qte-clash-wrap", pickingMode = PickingMode.Ignore };
            clashWrap.style.position = Position.Absolute;
            clashWrap.style.left = clashWrap.style.right = 0f;
            clashWrap.style.top = Length.Percent(66f);
            clashWrap.style.flexDirection = FlexDirection.Column;
            clashWrap.style.alignItems = Align.Center;
            clashWrap.style.display = DisplayStyle.None;

            clashKeycap = HudChrome.StyleBox(
                new VisualElement { name = "qte-clash-keycap", pickingMode = PickingMode.Ignore },
                padV: 5f, padH: 22f, bg: ClashKeyBg, border: RingPerfectGold, radius: 3f);
            clashKeycap.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            clashKeycap.style.borderTopWidth = clashKeycap.style.borderBottomWidth =
                clashKeycap.style.borderLeftWidth = clashKeycap.style.borderRightWidth = 2f;
            clashKeycap.style.flexDirection = FlexDirection.Column;
            clashKeycap.style.alignItems = Align.Center;
            clashKeycap.style.marginBottom = 10f;
            clashKeycapText = HudChrome.AddLabel(clashKeycap, "SPACE", 16f, IvoryText, bold: true, center: true, spacing: 2.6f);
            clashKeycapText.usageHints |= UsageHints.DynamicColor;
            clashKeycapText.style.unityTextOutlineWidth = 1.0f;
            clashKeycapText.style.unityTextOutlineColor = DarkOutline;
            var clashKeySub = HudChrome.AddLabel(clashKeycap, "БЫСТРО ЖМИ!", 9f, RingPerfectGold, bold: true, center: true, spacing: 1.5f);
            clashKeySub.style.marginTop = 1f;
            clashWrap.Add(clashKeycap);

            var clashSidesRow = HudChrome.Row();
            clashSidesRow.style.width = ClashBarWidth;
            clashSidesRow.style.justifyContent = Justify.SpaceBetween;
            clashSidesRow.style.marginBottom = 4f;
            clashLeftName = HudChrome.AddLabel(clashSidesRow, "ИГРОК", 11f, Branch3Soft, bold: true, spacing: 1.6f);
            clashLeftName.style.unityTextOutlineWidth = 0.9f;
            clashLeftName.style.unityTextOutlineColor = DarkOutline;
            clashRightName = HudChrome.AddLabel(clashSidesRow, "ПРОТИВНИК", 11f, Branch1Soft, bold: true, spacing: 1.6f);
            clashRightName.style.unityTextOutlineWidth = 0.9f;
            clashRightName.style.unityTextOutlineColor = DarkOutline;
            clashWrap.Add(clashSidesRow);

            clashBarFrame = new VisualElement { name = "qte-clash-bar", pickingMode = PickingMode.Ignore };
            clashBarFrame.style.width = ClashBarWidth;
            clashBarFrame.style.height = 22f;
            clashBarFrame.style.backgroundColor = new Color(0.03f, 0.025f, 0.06f, 0.94f);
            HudChrome.Border(clashBarFrame, 2f, Branch1Accent, 2f);
            clashBarFrame.style.overflow = Overflow.Visible;

            clashBarClip = new VisualElement { pickingMode = PickingMode.Ignore };
            clashBarClip.StretchToParentSize();
            clashBarClip.style.overflow = Overflow.Hidden;

            clashLeftFill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            clashLeftFill.style.position = Position.Absolute;
            clashLeftFill.style.left = clashLeftFill.style.top = clashLeftFill.style.bottom = 0f;
            clashLeftFill.style.width = Length.Percent(100f);
            clashLeftFill.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
            clashLeftFill.style.backgroundColor = ClashPlayerFill;
            var leftSheen = new VisualElement { pickingMode = PickingMode.Ignore };
            leftSheen.style.position = Position.Absolute;
            leftSheen.style.left = leftSheen.style.right = leftSheen.style.top = 0f;
            leftSheen.style.height = 4f;
            leftSheen.style.backgroundColor = new Color(1f, 1f, 1f, 0.42f);
            clashLeftFill.Add(leftSheen);
            clashBarClip.Add(clashLeftFill);

            clashRightFill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            clashRightFill.style.position = Position.Absolute;
            clashRightFill.style.right = clashRightFill.style.top = clashRightFill.style.bottom = 0f;
            clashRightFill.style.width = Length.Percent(100f);
            clashRightFill.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(50f));
            clashRightFill.style.backgroundColor = ClashOpponentFill;
            var rightSheen = new VisualElement { pickingMode = PickingMode.Ignore };
            rightSheen.style.position = Position.Absolute;
            rightSheen.style.left = rightSheen.style.right = rightSheen.style.top = 0f;
            rightSheen.style.height = 4f;
            rightSheen.style.backgroundColor = new Color(1f, 0.72f, 0.86f, 0.34f);
            clashRightFill.Add(rightSheen);
            clashBarClip.Add(clashRightFill);

            var centerTick = new VisualElement { pickingMode = PickingMode.Ignore };
            centerTick.style.position = Position.Absolute;
            centerTick.style.left = Length.Percent(50f);
            centerTick.style.top = centerTick.style.bottom = 0f;
            centerTick.style.width = 1.5f;
            centerTick.style.marginLeft = -0.75f;
            centerTick.style.backgroundColor = new Color(1f, 1f, 1f, 0.30f);
            clashBarClip.Add(centerTick);

            clashBarFrame.Add(clashBarClip);

            // Contested white-gold spark marker riding the exact split boundary.
            clashSparkMarker = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            clashSparkMarker.style.position = Position.Absolute;
            clashSparkMarker.style.left = 0f;
            clashSparkMarker.style.top = Length.Percent(50f);
            clashSparkMarker.style.width = 16f;
            clashSparkMarker.style.height = 32f;
            clashSparkMarker.style.marginLeft = -8f;
            clashSparkMarker.style.marginTop = -16f;
            clashSparkMarker.style.alignItems = Align.Center;
            clashSparkMarker.style.justifyContent = Justify.Center;

            var sparkBeam = new VisualElement { pickingMode = PickingMode.Ignore };
            sparkBeam.style.position = Position.Absolute;
            sparkBeam.style.width = 3f;
            sparkBeam.style.height = 32f;
            sparkBeam.style.backgroundColor = RingPerfectFlare;
            HudChrome.Radius(sparkBeam, 1.5f);
            clashSparkMarker.Add(sparkBeam);

            var sparkDiamond = new VisualElement { pickingMode = PickingMode.Ignore };
            sparkDiamond.style.width = 12f;
            sparkDiamond.style.height = 12f;
            sparkDiamond.style.backgroundColor = Color.white;
            HudChrome.Border(sparkDiamond, 2f, RingPerfectGold, 1.5f);
            sparkDiamond.style.rotate = new StyleRotate(new Rotate(new Angle(45f, AngleUnit.Degree)));
            clashSparkMarker.Add(sparkDiamond);

            clashBarFrame.Add(clashSparkMarker);
            clashWrap.Add(clashBarFrame);

            // Thin remaining-time hairline beneath the clash bar.
            var clashTimerTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            clashTimerTrack.style.width = ClashBarWidth;
            clashTimerTrack.style.height = 3.5f;
            clashTimerTrack.style.marginTop = 7f;
            clashTimerTrack.style.backgroundColor = new Color(0.05f, 0.04f, 0.09f, 0.88f);
            HudChrome.Radius(clashTimerTrack, 1.5f);
            clashTimerTrack.style.overflow = Overflow.Hidden;

            clashTimerFill = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
            clashTimerFill.style.width = clashTimerFill.style.height = Length.Percent(100f);
            clashTimerFill.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
            clashTimerFill.style.backgroundColor = RingPerfectGold;
            clashTimerTrack.Add(clashTimerFill);
            clashWrap.Add(clashTimerTrack);

            root.Add(clashWrap);

            // Dramatic centered outcome banner (Awakening Victory / Trial Failure).
            outcomeBanner = new VisualElement { name = "qte-outcome-banner", pickingMode = PickingMode.Ignore };
            outcomeBanner.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            outcomeBanner.style.position = Position.Absolute;
            outcomeBanner.style.left = outcomeBanner.style.right = 0f;
            outcomeBanner.style.top = Length.Percent(50f);
            outcomeBanner.style.translate = new StyleTranslate(new Translate(0f, Length.Percent(-50f)));
            outcomeBanner.style.flexDirection = FlexDirection.Column;
            outcomeBanner.style.alignItems = Align.Center;
            outcomeBanner.style.justifyContent = Justify.Center;
            HudChrome.Pad(outcomeBanner, 26f, 40f);
            outcomeBanner.style.backgroundColor = new Color(0.025f, 0.02f, 0.048f, 0.88f);
            outcomeBanner.style.borderTopWidth = outcomeBanner.style.borderBottomWidth = 2f;
            outcomeBanner.style.borderTopColor = Branch1Accent;
            outcomeBanner.style.borderBottomColor = Branch1Accent;
            outcomeBanner.style.display = DisplayStyle.None;

            outcomeTitle = HudChrome.AddLabel(outcomeBanner, "", 30f, IvoryText, bold: true, center: true, spacing: 3.6f);
            outcomeTitle.style.unityTextOutlineWidth = 1.6f;
            outcomeTitle.style.unityTextOutlineColor = DarkOutline;

            outcomeBranch = HudChrome.AddLabel(outcomeBanner, "", 17f, Branch1Accent, bold: true, center: true, spacing: 2.8f);
            outcomeBranch.style.marginTop = 6f;
            outcomeBranch.style.unityTextOutlineWidth = 1.2f;
            outcomeBranch.style.unityTextOutlineColor = DarkOutline;

            outcomeStats = HudChrome.AddLabel(outcomeBanner, "", 13.5f, new Color(0.90f, 0.88f, 0.94f, 0.94f), bold: true, center: true, spacing: 1.2f);
            outcomeStats.style.marginTop = 10f;
            outcomeStats.style.unityTextOutlineWidth = 0.9f;
            outcomeStats.style.unityTextOutlineColor = DarkOutline;

            root.Add(outcomeBanner);

            // Fullscreen exit fade veil drawn ABOVE letterbox & outcome banner so QTE dissolves smoothly back to Fuyuki.
            exitVeil = new VisualElement { name = "qte-exit-veil", pickingMode = PickingMode.Ignore };
            exitVeil.usageHints |= UsageHints.DynamicColor;
            exitVeil.StretchToParentSize();
            exitVeil.style.display = DisplayStyle.None;
            root.Add(exitVeil);

            EnsureSettingsSubscription(settings ?? GameSettings.Current);
            root.RegisterCallback<DetachFromPanelEvent>(_ => DetachSettingsSubscription());
            parent?.Add(root);
        }

        public void Dispose()
        {
            DetachSettingsSubscription();
            if (ringCanvas != null) ringCanvas.generateVisualContent -= DrawRings;
        }

        void OnSettingsChanged() => settingsVersion++;

        void EnsureSettingsSubscription(GameSettings settings)
        {
            if (ReferenceEquals(subscribedSettings, settings)) return;
            DetachSettingsSubscription();
            subscribedSettings = settings;
            if (subscribedSettings != null) subscribedSettings.Changed += OnSettingsChanged;
            settingsVersion++;
        }

        void DetachSettingsSubscription()
        {
            if (subscribedSettings == null) return;
            subscribedSettings.Changed -= OnSettingsChanged;
            subscribedSettings = null;
        }

        public void Update(Simulation world, Unit own, bool suppress)
        {
            bool active = false;
            QteTrialHudState state = default;
            if (!suppress && world != null)
            {
                if (own != null)
                {
                    var abilities = own.Abilities;
                    for (int i = 0; i < abilities.Count; i++)
                    {
                        if (abilities[i] is IQteTrialAbility qte && qte.TryGetQteTrialState(own, out var cand) && cand.IsActive)
                        {
                            state = cand;
                            active = true;
                            break;
                        }
                    }
                }
                if (!active && world.Rounds.TohnoMansionEvent.Active && world.Rounds.TohnoMansionEvent.FinaleActive)
                {
                    var mev = world.Rounds.TohnoMansionEvent;
                    float outroDur = 0.45f;
                    float introDur = Mathf.Max(0.2f, mev.FinaleDuration - outroDur);
                    bool inOutro = mev.FinaleElapsed >= introDur;
                    state = new QteTrialHudState(
                        isActive: true,
                        branchId: mev.FinaleIsVictory ? (byte)2 : (byte)1,
                        opponentId: mev.FinaleIsVictory ? (byte)5 : (byte)4,
                        phaseId: inOutro ? PhaseOutroWinId : (byte)1,
                        phaseElapsed: inOutro ? Mathf.Min(outroDur, mev.FinaleElapsed - introDur) : mev.FinaleElapsed,
                        phaseDuration: inOutro ? outroDur : introDur,
                        promptKind: QtePromptKind.None,
                        expectedKey: QteKey.None,
                        windowProgress: -1f,
                        sweetSpotCenter: 0.72f,
                        perfectHalfWidth: 0.11f,
                        goodHalfWidth: 0.24f,
                        promptResolved: inOutro,
                        lastJudge: QteJudge.None,
                        judgeSeq: 0,
                        clashTapSeq: 0,
                        clashMeter: 0f,
                        completedBeats: 0,
                        totalBeats: 0,
                        perfectCount: 0,
                        missCount: 0,
                        maxMisses: 0,
                        screenAnchorX: 0.5f,
                        screenAnchorY: 0.5f,
                        outcome: inOutro ? QteTrialOutcome.Victory : QteTrialOutcome.None,
                        failStackPenalty: 0,
                        promptRole: QtePromptRole.Defense);
                    active = true;
                }
            }

            if (!active)
            {
                IsActive = false;
                if (visible)
                {
                    if (!suppress && shownPureMovieMode && pureMovieReachedOutro)
                        BeginReturnFromBlack();
                    else
                        ResetAndHide();
                }
                else if (returnFromBlackActive)
                {
                    if (suppress)
                        FinishReturnFromBlack();
                    else
                        StepReturnFromBlack();
                }
                return;
            }

            if (returnFromBlackActive)
                FinishReturnFromBlack();

            bool justActivated = !visible;
            IsActive = true;
            if (justActivated)
            {
                visible = true;
                overlayFade = 0f;
                guardBreakFlash = 0f;
                lastJudgeSeq = state.JudgeSeq;
                lastClashTapSeq = state.ClashTapSeq;
                shockwaveActive = false;
                shockwaveTime = 0f;
                calloutActive = false;
                calloutTime = 0f;
                clashTapKick = 0f;
                outcomeAnim = 0f;
                root.style.opacity = 0f;
                root.style.display = DisplayStyle.Flex;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float now = Time.unscaledTime;

            if (overlayFade < 1f)
            {
                overlayFade = Mathf.Min(1f, overlayFade + dt * 5.8f);
                root.style.opacity = Mathf.SmoothStep(0f, 1f, overlayFade);
            }

            var settings = subscribedSettings ?? GameSettings.Current;
            EnsureSettingsSubscription(settings);

            bool pureMovie = state.TotalBeats == 0 && state.PromptKind == QtePromptKind.None;
            if (pureMovie != shownPureMovieMode || justActivated)
            {
                shownPureMovieMode = pureMovie;
                HudChrome.SetDisplay(topLeftGroup, !pureMovie);
                HudChrome.SetDisplay(topRightGroup, !pureMovie);
                HudChrome.SetDisplay(subtitleLabel, !pureMovie);
                topBar.style.backgroundColor = pureMovie ? Color.black : LetterboxBg;
                bottomBar.style.backgroundColor = pureMovie ? Color.black : LetterboxBg;
                topBar.style.borderBottomWidth = pureMovie ? 0f : 1.5f;
                bottomBar.style.borderTopWidth = pureMovie ? 0f : 1.5f;
                if (pureMovie)
                {
                    drawTimingRing = false;
                    ringFadeAlpha = 0f;
                    shownKeycapVisible = false;
                    shownClashVisible = false;
                    HudChrome.SetDisplay(keycapWrap, false);
                    HudChrome.SetDisplay(calloutLabel, false);
                    HudChrome.SetDisplay(clashWrap, false);
                    HudChrome.SetDisplay(outcomeBanner, false);
                    ringCanvas.MarkDirtyRepaint();
                }
            }

            if (pureMovie)
            {
                // Pure non-QTE cinema mode: only black letterbox bars + smooth fade to pitch-black across OutroWin
                // (reaches 100% black before the final tick so the return-to-gameplay fade-in never flashes a bright frame).
                bool isOutro = state.PhaseId == PhaseOutroWinId || state.Outcome != QteTrialOutcome.None;
                if (isOutro && state.PhaseDuration > 0.05f)
                {
                    pureMovieReachedOutro = true;
                    float u = Mathf.Clamp01(state.PhaseElapsed / Mathf.Max(0.05f, state.PhaseDuration * 0.72f));
                    float alpha = u * u * (3f - 2f * u);
                    exitVeil.style.backgroundColor = new Color(0f, 0f, 0f, alpha);
                    HudChrome.SetDisplay(exitVeil, true);
                }
                else
                {
                    HudChrome.SetDisplay(exitVeil, false);
                }
                return;
            }

            UpdateBranchAndChrome(state, dt, now);
            UpdateBeatPipsAndGuards(state, dt, now);
            UpdateTimingRingAndJudge(state, settings, dt);
            UpdateClashMeter(state, dt, now);
            UpdateOutcomeBanner(state, dt);
        }

        void BeginReturnFromBlack()
        {
            ResetAndHide(keepReturnVeil: true);
            returnFromBlackActive = true;
            returnFromBlackElapsed = 0f;
            HudChrome.SetDisplay(ringCanvas, false);
            HudChrome.SetDisplay(topBar, false);
            HudChrome.SetDisplay(bottomBar, false);
            exitVeil.style.backgroundColor = Color.black;
            HudChrome.SetDisplay(exitVeil, true);
            root.style.opacity = 1f;
            root.style.display = DisplayStyle.Flex;
        }

        void StepReturnFromBlack()
        {
            returnFromBlackElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (returnFromBlackElapsed <= ReturnFromBlackHoldDuration)
            {
                exitVeil.style.backgroundColor = Color.black;
                return;
            }

            float u = Mathf.Clamp01((returnFromBlackElapsed - ReturnFromBlackHoldDuration) / ReturnFromBlackFadeDuration);
            float alpha = 1f - u * u * (3f - 2f * u);
            if (alpha <= 0.002f)
            {
                FinishReturnFromBlack();
                return;
            }
            exitVeil.style.backgroundColor = new Color(0f, 0f, 0f, alpha);
        }

        void FinishReturnFromBlack()
        {
            returnFromBlackActive = false;
            returnFromBlackElapsed = 0f;
            HudChrome.SetDisplay(ringCanvas, true);
            HudChrome.SetDisplay(topBar, true);
            HudChrome.SetDisplay(bottomBar, true);
            HudChrome.SetDisplay(exitVeil, false);
            if (!visible)
                root.style.display = DisplayStyle.None;
        }

        void ResetAndHide(bool keepReturnVeil = false)
        {
            visible = false;
            overlayFade = 0f;
            guardBreakFlash = 0f;
            pureMovieReachedOutro = false;
            if (!keepReturnVeil && returnFromBlackActive)
                FinishReturnFromBlack();
            if (guardShardsShaking)
            {
                guardShardsShaking = false;
                guardShardsRow.style.translate = StyleKeyword.Null;
            }
            shownBranchId = -1;
            shownOpponentId = -1;
            shownPhaseId = -1;
            shownCompletedBeats = -1;
            shownTotalBeats = -1;
            shownMissCount = -1;
            shownMaxMisses = -1;
            shownExpectedKey = QteKey.None;
            shownKeySettingsVer = -1;
            shownKeycapVisible = false;
            shownClashVisible = false;
            shownPureMovieMode = false;
            HudChrome.SetDisplay(topLeftGroup, true);
            HudChrome.SetDisplay(topRightGroup, true);
            HudChrome.SetDisplay(subtitleLabel, true);
            topBar.style.backgroundColor = LetterboxBg;
            bottomBar.style.backgroundColor = LetterboxBg;
            topBar.style.borderBottomWidth = 1.5f;
            bottomBar.style.borderTopWidth = 1.5f;
            shownOutcome = QteTrialOutcome.None;
            shownOutcomePerfect = -1;
            shownOutcomeTotal = -1;
            shownOutcomePenalty = -1;
            activeBeatIndex = -1;
            drawTimingRing = false;
            drawPromptResolved = false;
            drawPromptRole = QtePromptRole.Defense;
            shownRoleTag = (QtePromptRole)255;
            ringFadeAlpha = 0f;
            hasLastRingPose = false;
            lastRingAnchorX = 0.5f;
            lastRingAnchorY = 0.5f;
            lastRingApproachR = TargetRadius;
            lastJudgeSeq = -1;
            shockwaveActive = false;
            shockwaveTime = 0f;
            calloutActive = false;
            calloutTime = 0f;
            lastClashTapSeq = -1;
            clashTapKick = 0f;
            outcomeAnim = 0f;

            HudChrome.SetDisplay(keycapWrap, false);
            HudChrome.SetDisplay(calloutLabel, false);
            HudChrome.SetDisplay(clashWrap, false);
            HudChrome.SetDisplay(outcomeBanner, false);
            if (!keepReturnVeil)
                HudChrome.SetDisplay(exitVeil, false);
            ClearLivePromptAnchor();
            ringCanvas.MarkDirtyRepaint();
            if (!keepReturnVeil)
                root.style.display = DisplayStyle.None;
        }

        void UpdateBranchAndChrome(in QteTrialHudState state, float dt, float now)
        {
            if (state.BranchId != shownBranchId || state.OpponentId != shownOpponentId)
            {
                bool oppChanged = state.OpponentId != shownOpponentId;
                shownBranchId = state.BranchId;
                shownOpponentId = state.OpponentId;
                ResolveBranchPalette(state.BranchId, state.OpponentId, out currentAccent, out currentAccentSoft, out currentSecondaryGlow);
                titleLabel.text = FormatTrialHeader(state.BranchId, state.OpponentId);
                opponentLabel.style.color = currentAccentSoft;
                topBar.style.borderBottomColor = currentAccent;
                bottomBar.style.borderTopColor = currentSecondaryGlow;
                HudChrome.BorderColor(clashBarFrame, currentSecondaryGlow);
                // Force beat pips & role tag to repaint with new route accent.
                shownCompletedBeats = -1;

                if (oppChanged)
                {
                    if (state.OpponentId == 1)
                    {
                        opponentLabel.text = "ПРОТИВНИК: НАНАЯ СИКИ";
                        HudChrome.SetDisplay(opponentLabel, true);
                        clashLeftName.text = "ТОНО";
                        clashRightName.text = "НАНАЯ";
                    }
                    else if (state.OpponentId == 2)
                    {
                        opponentLabel.text = "ПРОТИВНИК: ТОНО СИКИ";
                        HudChrome.SetDisplay(opponentLabel, true);
                        clashLeftName.text = "НАНАЯ";
                        clashRightName.text = "ТОНО";
                    }
                    else if (state.OpponentId == 3)
                    {
                        opponentLabel.text = "ПРОТИВНИКИ: НАНАЯ И ТОНО";
                        HudChrome.SetDisplay(opponentLabel, true);
                        clashLeftName.text = "СИКИ";
                        clashRightName.text = "НАНАЯ · ТОНО";
                    }
                    else
                    {
                        opponentLabel.text = "";
                        HudChrome.SetDisplay(opponentLabel, false);
                        clashLeftName.text = "ИГРОК";
                        clashRightName.text = "ПРОТИВНИК";
                    }
                    shownPhaseId = -1;
                }
            }

            if (state.PhaseId != shownPhaseId)
            {
                shownPhaseId = state.PhaseId;
                subtitleLabel.text = FormatPhaseSubtitle(state.PhaseId, state.OpponentId);
                subtitleLabel.style.color = state.PromptKind == QtePromptKind.ClashMash || state.PhaseId == PhaseClashId
                    ? RingPerfectGold
                    : (state.Outcome == QteTrialOutcome.Failure || state.PhaseId == PhaseOutroFailId ? JudgeMissCol : IvoryText);
            }

            if (guardBreakFlash > 0f)
            {
                guardBreakFlash = Mathf.Max(0f, guardBreakFlash - dt * 3.2f);
                var barEdge = Color.Lerp(currentAccent, JudgeMissCol, guardBreakFlash);
                topBar.style.borderBottomColor = barEdge;
                float shakeX = Mathf.Sin(now * 68f) * 5.5f * guardBreakFlash;
                guardShardsRow.style.translate = new StyleTranslate(new Translate(shakeX, 0f));
                guardShardsShaking = true;
            }
            else if (guardShardsShaking)
            {
                guardShardsShaking = false;
                guardShardsRow.style.translate = StyleKeyword.Null;
                topBar.style.borderBottomColor = currentAccent;
            }
        }

        void UpdateBeatPipsAndGuards(in QteTrialHudState state, float dt, float now)
        {
            int totalBeats = Mathf.Clamp(state.TotalBeats > 0 ? state.TotalBeats : 5, 1, MaxBeatPips);
            int completed = Mathf.Clamp(state.CompletedBeats, 0, totalBeats);
            bool inActiveExchange = (state.PhaseId >= 2 && state.PhaseId < PhaseClashId) || state.PhaseId == PhaseClashId;
            int nextActive = inActiveExchange && completed < totalBeats ? completed : -1;

            if (totalBeats != shownTotalBeats || completed != shownCompletedBeats || nextActive != activeBeatIndex)
            {
                shownTotalBeats = totalBeats;
                shownCompletedBeats = completed;
                activeBeatIndex = nextActive;

                float pipW = totalBeats > 10 ? 13f : (totalBeats > 8 ? 16f : 22f);
                float pipGap = totalBeats > 10 ? 3.5f : 5f;
                for (int i = 0; i < MaxBeatPips; i++)
                {
                    var pip = beatPips[i];
                    if (i >= totalBeats)
                    {
                        HudChrome.SetDisplay(pip, false);
                        continue;
                    }
                    HudChrome.SetDisplay(pip, true);
                    pip.style.width = pipW;
                    pip.style.marginLeft = i == 0 ? 0f : pipGap;
                    if (i < completed)
                    {
                        pip.style.backgroundColor = currentAccent;
                        HudChrome.BorderColor(pip, Color.Lerp(currentAccent, Color.white, 0.45f));
                    }
                    else if (i == activeBeatIndex)
                    {
                        pip.style.backgroundColor = new Color(currentAccent.r, currentAccent.g, currentAccent.b, 0.24f);
                        HudChrome.BorderColor(pip, currentAccent);
                    }
                    else
                    {
                        pip.style.backgroundColor = PipIdleBg;
                        HudChrome.BorderColor(pip, PipIdleBorder);
                    }
                }
            }

            // Pulse the currently active beat pip border cleanly.
            if (activeBeatIndex >= 0 && activeBeatIndex < MaxBeatPips)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 6.5f);
                var pip = beatPips[activeBeatIndex];
                HudChrome.BorderColor(pip, Color.Lerp(currentAccent, Color.white, pulse * 0.65f));
                pip.style.backgroundColor = new Color(currentAccent.r, currentAccent.g, currentAccent.b, 0.20f + pulse * 0.28f);
            }

            int maxMisses = Mathf.Clamp(state.MaxMisses > 0 ? state.MaxMisses : 2, 1, MaxGuardShards);
            int missCount = Mathf.Clamp(state.MissCount, 0, maxMisses);
            if (maxMisses != shownMaxMisses || missCount != shownMissCount)
            {
                if (shownMissCount >= 0 && missCount > shownMissCount)
                    guardBreakFlash = 1f;
                shownMaxMisses = maxMisses;
                shownMissCount = missCount;

                int intact = Mathf.Max(0, maxMisses - missCount);
                for (int i = 0; i < MaxGuardShards; i++)
                {
                    var shard = guardShards[i];
                    if (i >= maxMisses)
                    {
                        HudChrome.SetDisplay(shard, false);
                        continue;
                    }
                    HudChrome.SetDisplay(shard, true);
                    bool alive = i < intact;
                    shard.style.backgroundColor = alive ? ShardIntactBg : ShardCrackedBg;
                    HudChrome.BorderColor(shard, alive ? ShardIntactBorder : ShardCrackedBorder);
                    shard.style.opacity = alive ? 1f : 0.46f;
                    shard.style.scale = new StyleScale(new Scale(alive ? Vector3.one : new Vector3(0.86f, 0.86f, 1f)));
                }
            }
        }

        void UpdateTimingRingAndJudge(in QteTrialHudState state, GameSettings settings, float dt)
        {
            float rawX = hasLivePromptAnchor ? livePromptAnchorX : (state.ScreenAnchorX > 0.001f ? state.ScreenAnchorX : 0.5f);
            float rawY = hasLivePromptAnchor ? livePromptAnchorY : (state.ScreenAnchorY > 0.001f ? state.ScreenAnchorY : 0.5f);
            float clampedX = Mathf.Clamp(rawX, 0.18f, 0.82f);
            float clampedY = Mathf.Clamp(rawY, 0.22f, 0.74f);

            // Detect new prompt judgment event for shockwave + callout (never over Outro banners).
            if (state.JudgeSeq != lastJudgeSeq)
            {
                lastJudgeSeq = state.JudgeSeq;
                bool isOutro = state.PhaseId >= PhaseOutroWinId || state.Outcome != QteTrialOutcome.None;
                if (!isOutro && state.JudgeSeq > 0 && state.LastJudge != QteJudge.None)
                {
                    bool usePrevPose = (!state.PromptResolved || state.PromptKind != QtePromptKind.TimingRing) && hasLastRingPose;
                    float fxX = usePrevPose ? lastRingAnchorX : clampedX;
                    float fxY = usePrevPose ? lastRingAnchorY : clampedY;
                    shockwaveActive = true;
                    shockwaveTime = 0f;
                    shockwaveJudge = state.LastJudge;
                    shockwaveAnchor = new Vector2(fxX, fxY);
                    shockwaveStartRadius = usePrevPose
                        ? Mathf.Clamp(lastRingApproachR, CoreRadius, TargetRadius * 1.45f)
                        : (state.PromptKind == QtePromptKind.TimingRing
                            ? Mathf.Clamp(ComputeApproachRadius(state.WindowProgress, state.SweetSpotCenter), CoreRadius, TargetRadius * 1.45f)
                            : TargetRadius);

                    TriggerJudgeCallout(state.LastJudge, fxX, fxY);
                }
            }

            bool isTiming = state.PromptKind == QtePromptKind.TimingRing;
            bool dirtyRing = false;

            if (isTiming)
            {
                drawTimingRing = true;
                drawPromptResolved = state.PromptResolved;
                drawPromptRole = state.PromptRole;
                drawAnchorX = clampedX;
                drawAnchorY = clampedY;
                drawProgress = Mathf.Clamp01(state.WindowProgress);
                drawSweetCenter = Mathf.Clamp(state.SweetSpotCenter > 0.01f ? state.SweetSpotCenter : 0.72f, 0.1f, 0.95f);
                drawPerfectHalf = Mathf.Max(0.01f, state.PerfectHalfWidth);
                drawGoodHalf = Mathf.Max(drawPerfectHalf + 0.01f, state.GoodHalfWidth);
                if (!state.PromptResolved)
                {
                    hasLastRingPose = true;
                    lastRingAnchorX = clampedX;
                    lastRingAnchorY = clampedY;
                    lastRingApproachR = ComputeApproachRadius(drawProgress, drawSweetCenter);
                }
                ringFadeAlpha = state.PromptResolved
                    ? Mathf.Max(0f, ringFadeAlpha - dt * 5.0f)
                    : Mathf.Min(1f, ringFadeAlpha + dt * 9.0f);
                dirtyRing = true;

                bool showKeycap = !state.PromptResolved && state.ExpectedKey != QteKey.None;
                if (showKeycap != shownKeycapVisible)
                {
                    shownKeycapVisible = showKeycap;
                    HudChrome.SetDisplay(keycapWrap, showKeycap);
                }
                if (showKeycap)
                {
                    keycapWrap.style.left = Length.Percent(clampedX * 100f);
                    keycapWrap.style.top = Length.Percent(clampedY * 100f);
                    keycapWrap.style.opacity = ringFadeAlpha;

                    if (state.PromptRole != shownRoleTag)
                    {
                        shownRoleTag = state.PromptRole;
                        roleTagLabel.text = state.PromptRole switch
                        {
                            QtePromptRole.Offense => "АТАКУЙ!",
                            QtePromptRole.Finisher => "РАССЕКИ!",
                            _ => "ОТРАЗИ",
                        };
                        roleTagLabel.style.color = state.PromptRole switch
                        {
                            QtePromptRole.Offense => shownOpponentId == 2 ? Color.Lerp(Branch2Soft, Branch1Soft, 0.42f) : Branch3Soft,
                            QtePromptRole.Finisher => RingPerfectGold,
                            _ => shownOpponentId == 2 ? Branch2Soft : Branch2Soft,
                        };
                    }

                    if (state.ExpectedKey != shownExpectedKey || settingsVersion != shownKeySettingsVer)
                    {
                        shownExpectedKey = state.ExpectedKey;
                        shownKeySettingsVer = settingsVersion;
                        string keyText = ResolveKeycapText(settings, state.ExpectedKey);
                        keycapLabel.text = keyText;
                        keycapLabel.style.fontSize = keyText.Length <= 1 ? 30f : (keyText.Length <= 3 ? 21f : 14f);
                    }

                    bool inPerfect = Mathf.Abs(drawProgress - drawSweetCenter) <= drawPerfectHalf;
                    bool inLateMiss = drawProgress > drawSweetCenter + drawGoodHalf;
                    keycapLabel.style.color = inPerfect
                        ? RingPerfectFlare
                        : (inLateMiss ? Branch1Soft : Color.white);
                    float keyScale = inPerfect ? 1.10f : 1f;
                    keycapWrap.style.scale = new StyleScale(new Scale(new Vector3(keyScale, keyScale, 1f)));
                }
            }
            else
            {
                if (drawTimingRing)
                {
                    drawTimingRing = false;
                    ringFadeAlpha = 0f;
                    dirtyRing = true;
                }
                if (shownKeycapVisible)
                {
                    shownKeycapVisible = false;
                    HudChrome.SetDisplay(keycapWrap, false);
                }
            }

            if (shockwaveActive)
            {
                shockwaveTime += dt;
                dirtyRing = true;
                if (shockwaveTime >= ShockwaveDuration)
                    shockwaveActive = false;
            }

            if (dirtyRing)
                ringCanvas.MarkDirtyRepaint();

            if (calloutActive)
            {
                calloutTime += dt;
                if (calloutTime >= CalloutDuration)
                {
                    calloutActive = false;
                    HudChrome.SetDisplay(calloutLabel, false);
                }
                else
                {
                    float t = calloutTime / CalloutDuration;
                    float popIn = t < 0.12f ? Mathf.Lerp(1.38f, 1.00f, t / 0.12f) : 1.00f;
                    float alpha = t < 0.10f
                        ? (t / 0.10f)
                        : (t < 0.62f ? 1f : Mathf.Clamp01(1f - (t - 0.62f) / 0.38f));
                    float driftY = -74f - t * 24f;
                    calloutLabel.style.left = Length.Percent(calloutAnchor.x * 100f);
                    calloutLabel.style.top = Length.Percent(Mathf.Max(0.22f, calloutAnchor.y) * 100f);
                    calloutLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), driftY));
                    calloutLabel.style.scale = new StyleScale(new Scale(new Vector3(popIn, popIn, 1f)));
                    calloutLabel.style.opacity = alpha;
                }
            }
        }

        void TriggerJudgeCallout(QteJudge judge, float anchorX, float anchorY)
        {
            calloutActive = true;
            calloutTime = 0f;
            calloutAnchor = new Vector2(anchorX, anchorY);
            calloutLabel.text = FormatJudgeText(judge);
            calloutLabel.style.color = ResolveJudgeColor(judge);
            calloutLabel.style.left = Length.Percent(anchorX * 100f);
            calloutLabel.style.top = Length.Percent(Mathf.Max(0.22f, anchorY) * 100f);
            calloutLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), -74f));
            calloutLabel.style.opacity = 1f;
            HudChrome.SetDisplay(calloutLabel, true);
        }

        void UpdateClashMeter(in QteTrialHudState state, float dt, float now)
        {
            bool showClash = state.PromptKind == QtePromptKind.ClashMash;
            if (showClash != shownClashVisible)
            {
                shownClashVisible = showClash;
                HudChrome.SetDisplay(clashWrap, showClash);
                if (!showClash) clashTapKick = 0f;
            }
            if (!showClash) return;

            if (state.ClashTapSeq != lastClashTapSeq)
            {
                if (state.ClashTapSeq > lastClashTapSeq)
                    clashTapKick = 1f;
                lastClashTapSeq = state.ClashTapSeq;
            }

            if (clashTapKick > 0f)
                clashTapKick = Mathf.Max(0f, clashTapKick - dt * 7.5f);

            float meter = Mathf.Clamp01(state.ClashMeter);
            clashLeftFill.style.scale = new StyleScale(new Scale(new Vector3(meter, 1f, 1f)));
            clashRightFill.style.scale = new StyleScale(new Scale(new Vector3(1f - meter, 1f, 1f)));

            float innerW = clashBarClip.contentRect.width;
            if (innerW <= 1f) innerW = ClashBarWidth - 4f;
            float jitterAmp = 2.4f + clashTapKick * 3.8f;
            float jitterX = Mathf.Sin(now * 92f) * jitterAmp;
            float jitterY = Mathf.Cos(now * 118f) * (1.5f + clashTapKick * 1.8f);
            float sparkScale = 1.0f + 0.14f * Mathf.Sin(now * 44f) + clashTapKick * 0.42f;
            clashSparkMarker.style.translate = new StyleTranslate(new Translate(meter * innerW + jitterX, jitterY));
            clashSparkMarker.style.scale = new StyleScale(new Scale(new Vector3(sparkScale, sparkScale, 1f)));

            float idlePulse = 0.5f + 0.5f * Mathf.Sin(now * 13f);
            float keyScale = 1f + idlePulse * 0.055f + clashTapKick * 0.22f;
            clashKeycap.style.scale = new StyleScale(new Scale(new Vector3(keyScale, keyScale, 1f)));
            clashKeycap.style.backgroundColor = Color.Lerp(ClashKeyBg, ClashKeyFlashBg, clashTapKick * 0.85f + idlePulse * 0.15f);
            HudChrome.BorderColor(clashKeycap, Color.Lerp(RingPerfectGold, Color.white, clashTapKick * 0.90f));
            clashKeycapText.style.color = Color.Lerp(IvoryText, RingPerfectFlare, clashTapKick);

            float remTime = Mathf.Clamp01(1f - state.WindowProgress);
            clashTimerFill.style.scale = new StyleScale(new Scale(new Vector3(remTime, 1f, 1f)));
            clashTimerFill.style.backgroundColor = remTime < 0.25f
                ? Color.Lerp(RingLateCrimson, Color.white, 0.35f * idlePulse)
                : RingPerfectGold;
        }

        void UpdateOutcomeBanner(in QteTrialHudState state, float dt)
        {
            var outcome = state.Outcome;
            if (outcome == QteTrialOutcome.None)
            {
                if (state.PhaseId == PhaseOutroWinId) outcome = QteTrialOutcome.Victory;
                else if (state.PhaseId == PhaseOutroFailId) outcome = QteTrialOutcome.Failure;
            }

            if (outcome == QteTrialOutcome.None)
            {
                if (shownOutcome != QteTrialOutcome.None)
                {
                    shownOutcome = QteTrialOutcome.None;
                    outcomeAnim = 0f;
                    HudChrome.SetDisplay(outcomeBanner, false);
                }
                HudChrome.SetDisplay(exitVeil, false);
                return;
            }

            // Smooth full-screen exit dissolve over letterbox & banner during the last 0.36 s of Outro.
            float rem = Mathf.Max(0f, state.PhaseDuration - state.PhaseElapsed);
            if (state.PhaseDuration > 0.4f && rem < 0.36f)
            {
                float fadeU = Mathf.Clamp01(1f - rem / 0.36f);
                float veilAlpha = fadeU * fadeU * 0.96f;
                exitVeil.style.backgroundColor = outcome == QteTrialOutcome.Victory
                    ? new Color(0.98f, 0.96f, 1.00f, veilAlpha)
                    : new Color(0.02f, 0.01f, 0.03f, veilAlpha);
                HudChrome.SetDisplay(exitVeil, true);
            }
            else
            {
                HudChrome.SetDisplay(exitVeil, false);
            }

            int timingTotal = (state.OpponentId == 1 || state.OpponentId == 2)
                ? Mathf.Max(1, state.TotalBeats)
                : (state.TotalBeats > 1 ? state.TotalBeats - 1 : 4);
            int perfectTotal = Mathf.Max(timingTotal, state.PerfectCount);

            if (outcome != shownOutcome
                || state.PerfectCount != shownOutcomePerfect
                || perfectTotal != shownOutcomeTotal
                || state.FailStackPenalty != shownOutcomePenalty)
            {
                bool newlyShown = shownOutcome == QteTrialOutcome.None;
                shownOutcome = outcome;
                shownOutcomePerfect = state.PerfectCount;
                shownOutcomeTotal = perfectTotal;
                shownOutcomePenalty = state.FailStackPenalty;
                if (newlyShown) outcomeAnim = 0f;

                if (outcome == QteTrialOutcome.Victory)
                {
                    outcomeBanner.style.backgroundColor = new Color(0.024f, 0.020f, 0.050f, 0.88f);
                    outcomeBanner.style.borderTopColor = currentAccent;
                    outcomeBanner.style.borderBottomColor = currentSecondaryGlow;
                    outcomeTitle.text = "ПРОБУЖДЕНИЕ ЗАВЕРШЕНО";
                    outcomeTitle.style.color = RingPerfectFlare;
                    string branchName = FormatBranchDisplayName(state.BranchId);
                    outcomeBranch.text = branchName;
                    outcomeBranch.style.color = currentAccent;
                    HudChrome.SetDisplay(outcomeBranch, !string.IsNullOrEmpty(branchName));
                    outcomeStats.text = $"Идеально: {state.PerfectCount} / {perfectTotal}";
                    outcomeStats.style.color = IvoryText;
                }
                else
                {
                    outcomeBanner.style.backgroundColor = new Color(0.08f, 0.015f, 0.03f, 0.90f);
                    outcomeBanner.style.borderTopColor = JudgeMissCol;
                    outcomeBanner.style.borderBottomColor = JudgeMissCol;
                    outcomeTitle.text = "РАЗУМ НЕ ВЫДЕРЖАЛ";
                    outcomeTitle.style.color = new Color(1.00f, 0.42f, 0.48f, 1f);
                    outcomeBranch.text = "";
                    HudChrome.SetDisplay(outcomeBranch, false);
                    outcomeStats.text = state.FailStackPenalty > 0
                        ? $"Возврат на поле боя · −{state.FailStackPenalty} зарядов"
                        : "Возврат на поле боя";
                    outcomeStats.style.color = Branch1Soft;
                }

                HudChrome.SetDisplay(outcomeBanner, true);
            }

            if (outcomeAnim < 1f)
            {
                outcomeAnim = Mathf.Min(1f, outcomeAnim + dt * 4.4f);
                float ease = 1f - (1f - outcomeAnim) * (1f - outcomeAnim);
                float scale = Mathf.Lerp(1.07f, 1.00f, ease);
                outcomeBanner.style.opacity = ease;
                outcomeBanner.style.translate = new StyleTranslate(new Translate(0f, Length.Percent(-50f)));
                outcomeBanner.style.scale = new StyleScale(new Scale(new Vector3(scale, scale, 1f)));
            }
        }

        void DrawRings(MeshGenerationContext ctx)
        {
            if (!drawTimingRing && !shockwaveActive) return;
            var rect = ringCanvas.contentRect;
            if (rect.width <= 1f || rect.height <= 1f) return;

            var mb = ringMesh;
            mb.Clear();

            if (drawTimingRing && ringFadeAlpha > 0.01f)
            {
                var c = new Vector2(drawAnchorX * rect.width, drawAnchorY * rect.height);
                float alpha = ringFadeAlpha;
                float sweet = drawSweetCenter;
                float p = drawProgress;

                bool inPerfect = !drawPromptResolved && Mathf.Abs(p - sweet) <= drawPerfectHalf;
                bool inGood = !drawPromptResolved && Mathf.Abs(p - sweet) <= drawGoodHalf;
                bool inLateMiss = !drawPromptResolved && p > sweet + drawGoodHalf;

                bool isOffense = drawPromptRole == QtePromptRole.Offense;
                bool isFinisher = drawPromptRole == QtePromptRole.Finisher;
                bool nanayaHunt = shownOpponentId == 2;
                Color offAccent = nanayaHunt ? Color.Lerp(Branch2Accent, Branch1Accent, 0.36f) : Branch3Accent;
                Color offSoft = nanayaHunt ? Color.Lerp(Branch2Soft, Branch1Soft, 0.36f) : Branch3Soft;
                Color roleAccent = isFinisher ? RingPerfectGold : (isOffense ? offAccent : currentAccent);
                Color roleSoft = isFinisher ? RingPerfectFlare : (isOffense ? offSoft : currentAccentSoft);
                Color roleGlow = isFinisher ? Branch1Accent : (isOffense ? (nanayaHunt ? Branch1Accent : Branch3Accent) : currentSecondaryGlow);

                // 1. Good-zone annulus band centered around TargetRadius matching exact GoodHalfWidth.
                float rGoodOuter = ComputeApproachRadius(Mathf.Clamp01(sweet - drawGoodHalf), sweet);
                float rGoodInner = ComputeApproachRadius(Mathf.Clamp01(sweet + drawGoodHalf), sweet);
                rGoodInner = Mathf.Max(ApproachMinRadius, Mathf.Min(TargetRadius - 3f, rGoodInner));
                rGoodOuter = Mathf.Max(TargetRadius + 5f, Mathf.Min(ApproachStartRadius - 8f, rGoodOuter));
                float goodMidR = (rGoodInner + rGoodOuter) * 0.5f;
                float goodBandW = Mathf.Max(4f, rGoodOuter - rGoodInner);

                Color goodTint = inPerfect ? RingPerfectGold : roleAccent;
                float goodAlpha = (inGood ? 0.28f : 0.15f) * alpha;
                mb.AddRing(c, goodMidR, goodBandW, WithAlpha(goodTint, goodAlpha), segments: 56);
                mb.AddRing(c, rGoodOuter, 1.2f, WithAlpha(goodTint, 0.36f * alpha), segments: 56);
                mb.AddRing(c, rGoodInner, 1.1f, WithAlpha(goodTint, 0.28f * alpha), segments: 48);

                // 2. Translucent obsidian core circle (r = 40 px) with role-coded accent rim.
                mb.AddDisc(c, CoreRadius, WithAlpha(ObsidianCore, ObsidianCore.a * alpha), segments: 48);
                Color rimCol = inPerfect
                    ? RingPerfectGold
                    : (inLateMiss ? RingLateCrimson : roleAccent);
                mb.AddRing(c, CoreRadius, isFinisher ? 2.8f : 2.2f, WithAlpha(rimCol, 0.92f * alpha), segments: 48);
                mb.AddRing(c, CoreRadius - 3.5f, 1.0f, WithAlpha(Color.white, 0.18f * alpha), segments: 44);

                // 3. Perfect target ring at TargetRadius = 56 px + role-specific reticle ticks:
                //    Defense = cardinal cross ticks, Offense = 45° Death-Point X-slashes, Finisher = 8-ray radiant star!
                float targetWidth = inPerfect ? 4.4f : (isFinisher ? 3.2f : 2.6f);
                Color targetCol = inPerfect ? RingPerfectFlare : Color.Lerp(roleSoft, Color.white, 0.55f);
                Color haloCol = inPerfect ? RingPerfectGold : roleGlow;
                mb.AddRing(c, TargetRadius, inPerfect ? 13f : (isFinisher ? 10f : 7.5f), WithAlpha(haloCol, (inPerfect ? 0.44f : 0.24f) * alpha), segments: 56);
                mb.AddRing(c, TargetRadius, targetWidth, WithAlpha(targetCol, (inPerfect ? 1.0f : 0.94f) * alpha), segments: 56);

                float tickIn = TargetRadius - 6f;
                float tickOut = TargetRadius + (inPerfect ? 11f : (isFinisher ? 10f : 7f));
                Color tickCol = WithAlpha(inPerfect ? RingPerfectFlare : roleSoft, 0.90f * alpha);
                if (!isOffense || isFinisher)
                {
                    mb.AddLine(new Vector2(c.x, c.y - tickOut), new Vector2(c.x, c.y - tickIn), 1.9f, tickCol);
                    mb.AddLine(new Vector2(c.x, c.y + tickIn), new Vector2(c.x, c.y + tickOut), 1.9f, tickCol);
                    mb.AddLine(new Vector2(c.x - tickOut, c.y), new Vector2(c.x - tickIn, c.y), 1.9f, tickCol);
                    mb.AddLine(new Vector2(c.x + tickIn, c.y), new Vector2(c.x + tickOut, c.y), 1.9f, tickCol);
                }
                if (isOffense || isFinisher)
                {
                    const float D = 0.70710678f;
                    float dIn = TargetRadius - (isFinisher ? 9f : 7f);
                    float dOut = TargetRadius + (inPerfect ? 14f : (isFinisher ? 15f : 11f));
                    float dW = isFinisher ? 2.4f : 2.1f;
                    mb.AddLine(c + new Vector2(D * dIn, D * dIn), c + new Vector2(D * dOut, D * dOut), dW, tickCol);
                    mb.AddLine(c + new Vector2(-D * dIn, D * dIn), c + new Vector2(-D * dOut, D * dOut), dW, tickCol);
                    mb.AddLine(c + new Vector2(D * dIn, -D * dIn), c + new Vector2(D * dOut, -D * dOut), dW, tickCol);
                    mb.AddLine(c + new Vector2(-D * dIn, -D * dIn), c + new Vector2(-D * dOut, -D * dOut), dW, tickCol);
                }

                // 4. Shrinking approach ring at uniform linear speed (never overlaps keycap text).
                if (!drawPromptResolved)
                {
                    float approachR = ComputeApproachRadius(p, sweet);
                    Color approachCol;
                    if (inPerfect)
                    {
                        approachCol = RingPerfectGold;
                    }
                    else if (inLateMiss)
                    {
                        approachCol = RingLateCrimson;
                    }
                    else if (inGood)
                    {
                        float distFromPerfect = Mathf.Max(0f, Mathf.Abs(p - sweet) - drawPerfectHalf);
                        float t = Mathf.Clamp01(1f - distFromPerfect / Mathf.Max(0.01f, drawGoodHalf - drawPerfectHalf));
                        approachCol = Color.Lerp(RingApproachIce, RingPerfectGold, t);
                    }
                    else
                    {
                        approachCol = RingApproachIce;
                    }

                    // Dark contrast outline + outer bloom + crisp bright ring.
                    mb.AddRing(c, approachR, 9.5f, WithAlpha(approachCol, (inPerfect ? 0.36f : 0.20f) * alpha), segments: 64);
                    mb.AddRing(c, approachR, 5.4f, WithAlpha(DarkOutline, 0.45f * alpha), segments: 64);
                    mb.AddRing(c, approachR, 3.4f, WithAlpha(approachCol, 0.98f * alpha), segments: 64);
                }
            }

            // 5. Resolution shockwave (expanding fade-out ring colored by LastJudge).
            if (shockwaveActive)
            {
                float t = Mathf.Clamp01(shockwaveTime / ShockwaveDuration);
                float ease = 1f - (1f - t) * (1f - t);
                float fade = (1f - t) * (1f - t);
                var sc = new Vector2(shockwaveAnchor.x * rect.width, shockwaveAnchor.y * rect.height);
                Color waveCol = ResolveJudgeColor(shockwaveJudge);

                float mainR = shockwaveStartRadius + ease * 94f;
                float mainW = Mathf.Lerp(5.8f, 1.2f, ease);
                mb.AddRing(sc, mainR, mainW + 6f, WithAlpha(waveCol, 0.28f * fade), segments: 56);
                mb.AddRing(sc, mainR, mainW, WithAlpha(waveCol, 0.96f * fade), segments: 56);

                if (shockwaveJudge == QteJudge.Perfect || shockwaveJudge == QteJudge.Good)
                {
                    bool isPerf = shockwaveJudge == QteJudge.Perfect;
                    float innerR = shockwaveStartRadius + ease * (isPerf ? 62f : 42f);
                    Color flareCol = isPerf ? RingPerfectFlare : Color.Lerp(waveCol, Color.white, 0.45f);
                    mb.AddRing(sc, innerR, Mathf.Lerp(isPerf ? 3.6f : 2.2f, 0.8f, ease), WithAlpha(flareCol, (isPerf ? 0.94f : 0.72f) * fade), segments: 48);

                    // Razor X-slash blade cut slicing outward across the reticle on every successful strike!
                    float rayIn = isPerf ? Mathf.Lerp(12f, 44f, ease) : (shockwaveStartRadius * 0.85f + ease * 26f);
                    float rayOut = rayIn + Mathf.Lerp(isPerf ? 68f : 32f, isPerf ? 18f : 8f, ease);
                    const float Diag = 0.70710678f;
                    float rayW = isPerf ? 2.8f : 2.0f;
                    Color rayCol = WithAlpha(flareCol, (isPerf ? 0.95f : 0.78f) * fade);
                    mb.AddLine(sc + new Vector2(Diag * rayIn, Diag * rayIn), sc + new Vector2(Diag * rayOut, Diag * rayOut), rayW, rayCol);
                    mb.AddLine(sc + new Vector2(-Diag * rayIn, Diag * rayIn), sc + new Vector2(-Diag * rayOut, Diag * rayOut), rayW, rayCol);
                    mb.AddLine(sc + new Vector2(Diag * rayIn, -Diag * rayIn), sc + new Vector2(Diag * rayOut, -Diag * rayOut), rayW, rayCol);
                    mb.AddLine(sc + new Vector2(-Diag * rayIn, -Diag * rayIn), sc + new Vector2(-Diag * rayOut, -Diag * rayOut), rayW, rayCol);
                }
            }

            mb.Flush(ctx);
        }

        static float ComputeApproachRadius(float windowProgress, float sweetCenter)
        {
            float sweet = Mathf.Clamp(sweetCenter, 0.1f, 0.95f);
            float p = Mathf.Clamp01(windowProgress);
            // Constant shrink velocity across the sweet spot, softly clamped above the core keycap rim.
            float pxPerUnit = (ApproachStartRadius - TargetRadius) / sweet;
            float r = TargetRadius + (sweet - p) * pxPerUnit;
            return Mathf.Max(ApproachMinRadius, r);
        }

        static string ResolveKeycapText(GameSettings settings, QteKey key)
        {
            if (key == QteKey.Space) return "SPACE";
            int slot = key switch
            {
                QteKey.Q => 0,
                QteKey.W => 1,
                QteKey.E => 2,
                QteKey.R => 5,
                _ => -1,
            };
            if (slot >= 0 && settings != null)
            {
                string bound = settings.GetSlotBind(slot).FormatShort();
                if (!string.IsNullOrEmpty(bound)) return bound;
            }
            return key switch
            {
                QteKey.Q => "Q",
                QteKey.W => "W",
                QteKey.E => "E",
                QteKey.R => "R",
                _ => "",
            };
        }

        static void ResolveBranchPalette(byte branchId, byte opponentId, out Color accent, out Color accentSoft, out Color secondaryGlow)
        {
            if (opponentId == 2)
            {
                // Predatory Nanaya Hunt palette: electric violet + crimson Blood-Moon edge!
                accent = Branch2Accent;
                accentSoft = Branch2Soft;
                secondaryGlow = Branch1Accent;
                return;
            }
            switch (branchId)
            {
                case 2:
                    accent = Branch2Accent;
                    accentSoft = Branch2Soft;
                    secondaryGlow = Branch2Accent;
                    break;
                case 3:
                    accent = Branch3Accent;
                    accentSoft = Branch3Soft;
                    secondaryGlow = Branch1Accent;
                    break;
                default:
                    accent = Branch1Accent;
                    accentSoft = Branch1Soft;
                    secondaryGlow = Branch1Accent;
                    break;
            }
        }

        static string FormatTrialHeader(byte branchId, byte opponentId)
        {
            if (opponentId == 2)
                return "МЕНТАЛЬНАЯ АРЕНА · ОХОТА НАНАИ";
            return branchId switch
            {
                1 => "МЕНТАЛЬНАЯ АРЕНА · САЦУДЗИНКИ",
                2 => "МЕНТАЛЬНАЯ АРЕНА · ЧИСТЫЙ НАНАЯ",
                3 => "МЕНТАЛЬНАЯ АРЕНА · ИСТИННЫЙ ТОНО",
                _ => "МЕНТАЛЬНАЯ АРЕНА",
            };
        }

        static string FormatBranchDisplayName(byte branchId) => branchId switch
        {
            1 => "САЦУДЗИНКИ",
            2 => "ЧИСТЫЙ НАНАЯ",
            3 => "ИСТИННЫЙ ТОНО",
            _ => "",
        };

        static string FormatPhaseSubtitle(byte phaseId, byte opponentId)
        {
            if (opponentId == 2)
            {
                return phaseId switch
                {
                    1 => "Наная выходит на охоту — в свете Алой Луны стоит Тоно Сики…",
                    2 => "СЭНСА! Ворвись в низком рывке и вскрой первую стойку Тоно!",
                    3 => "ОТВЕТНЫЙ ВЫПАД! Сбей клинок Тоно разворотным парированием!",
                    4 => "БРОСОК НОЖА! Раскрой его блок и обрушь высокий удар ногой!",
                    5 => "КЁКУСИ! Уйди тенью за спину Тоно и рассеки позвоночник!",
                    6 => "Удар Тоно в прыжке! Нырни под клинок и врежь восходящим разрезом!",
                    7 => "ШКВАЛ НАНАИ! Задави Тоно серией ударов обратным хватом!",
                    8 => "ТОНО СНИМАЕТ ОЧКИ! Перехвати первый прорез Линии Смерти!",
                    9 => "Двойная Линия Смерти — отрази натиск и растворись во тьме G4!",
                    10 => "G4 · ТЕНЕВЫЕ ДВОЙНИКИ! Рассеки Тоно с обоих флангов!",
                    11 => "G4 · ВИХРЬ ТЕНЕЙ! Сомкни перекрёстный прыжок и подбрось его в небо!",
                    12 => "G4 · ВОЗДУШНЫЙ ШКВАЛ! Изрешети Тоно на фоне Алой Луны!",
                    13 => "G4 · КЭЙКЁКУ СОМЭЙДЗАН — РАССЕКИ НЕБО ДО ЗЕМЛИ!",
                    PhaseClashId => "СТОЛКНОВЕНИЕ ДВУХ «Я» — БЫСТРО ЖМИ [SPACE]!",
                    PhaseOutroWinId => "ПРОБУЖДЕНИЕ ЗАВЕРШЕНО",
                    PhaseOutroFailId => "РАЗУМ НЕ ВЫДЕРЖАЛ",
                    _ => "",
                };
            }
            if (opponentId == 3)
            {
                return phaseId switch
                {
                    1 => "Оба твоих «я» выходят из-под Алой Луны…",
                    2 => "Выдержи двойной натиск Нанаи и Тоно",
                    3 => "Перехвати перекрёстную атаку с воздуха",
                    4 => "Обернись и разорви теневое окружение",
                    5 => "Покори обе грани — разруби Линию Смерти",
                    PhaseClashId => "СТОЛКНОВЕНИЕ С ДВУМЯ «Я» — БЫСТРО ЖМИ [SPACE]!",
                    PhaseOutroWinId => "ПРОБУЖДЕНИЕ ЗАВЕРШЕНО",
                    PhaseOutroFailId => "РАЗУМ НЕ ВЫДЕРЖАЛ",
                    _ => "",
                };
            }
            return phaseId switch
            {
                1 => "Из твоего отражения выходит Наная Сики…",
                2 => "Отрази первый выпад тени!",
                3 => "Повторный удар! Отбей ответный разрез и забери инициативу!",
                4 => "НАТИСК! Пробей блок Нанаи стремительным выпадом!",
                5 => "НИЖНИЙ ПРОРЕЗ! Рассеки стойку Нанаи на сближении!",
                6 => "Сэнса! Уйди с линии пикирующего удара и контратакуй!",
                7 => "ПРОЛОМ В ПРЫЖКЕ! Сбей блок Нанаи мощным ударом с лёта!",
                8 => "ШКВАЛ СТАЛИ! Задави его серией ударов вплотную!",
                9 => "Мираж Кёкуси спереди! Обернись и прерви засаду со спины!",
                10 => "ПРОБУЖДЕНИЕ МИСТИЧЕСКИХ ГЛАЗ — ПРОРВИ ОБОРОНУ!",
                11 => "Стремительный удар тени — прочти траекторию и рассеки!",
                12 => "ПРОЛОМ! Вскрой Точку Смерти перед финалом!",
                13 => "НОЖ НАНАИ — ПЕРЕХВАТИ И ПРОНЗИ ТОЧКУ СМЕРТИ!",
                PhaseClashId => "СТОЛКНОВЕНИЕ ДВУХ «Я» — БЫСТРО ЖМИ [SPACE]!",
                PhaseOutroWinId => "ПРОБУЖДЕНИЕ ЗАВЕРШЕНО",
                PhaseOutroFailId => "ТЕНЬ ПОГЛОТИЛА РАЗУМ",
                _ => "",
            };
        }

        static string FormatJudgeText(QteJudge judge) => judge switch
        {
            QteJudge.Perfect => "ИДЕАЛЬНО!",
            QteJudge.Good => "ХОРОШО",
            QteJudge.Early => "РАНО!",
            QteJudge.WrongKey => "НЕ ТА КЛАВИША!",
            QteJudge.Miss => "ПРОМАХ!",
            _ => "",
        };

        static Color ResolveJudgeColor(QteJudge judge) => judge switch
        {
            QteJudge.Perfect => JudgePerfectCol,
            QteJudge.Good => JudgeGoodCol,
            QteJudge.Early => JudgeEarlyCol,
            QteJudge.WrongKey => JudgeWrongCol,
            QteJudge.Miss => JudgeMissCol,
            _ => IvoryText,
        };

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
    }
}
