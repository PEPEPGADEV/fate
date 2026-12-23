using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic, pointer-transparent anime-cinematic HUD overlay for local hallucinations
    /// (<see cref="ILocalIllusionAbility"/>) and Round 8 Void Trials (<see cref="IVoidTrialAbility"/>):
    /// feathered obsidian/crimson vignettes, Tsukihime Death-Line fractures, asymmetric VN madness
    /// whispers, anime Mystic Eye gauge, crescent shard constellation, and Field QTE reticle.
    /// </summary>
    internal sealed class LocalIllusionOverlay
    {
        const float QteCanvasSize = 240f;
        const float CoreRadius = 34f;
        const float TargetRadius = 48f;
        const float ApproachStartRadius = 108f;
        const float ApproachMinRadius = 37f;

        static readonly Color ObsidianCore = new Color(0.028f, 0.022f, 0.052f, 0.88f);
        static readonly Color DarkOutline = new Color(0.02f, 0.015f, 0.035f, 0.98f);
        static readonly Color CrimsonAccent = LocalIllusionTsukihimeRenderer.CrimsonAccent;
        static readonly Color CrimsonSoft = LocalIllusionTsukihimeRenderer.CrimsonSoft;
        static readonly Color RingApproachIce = new Color(0.91f, 0.97f, 1.00f, 0.96f);
        static readonly Color RingPerfectGold = new Color(1.00f, 0.89f, 0.36f, 1f);
        static readonly Color RingPerfectFlare = LocalIllusionTsukihimeRenderer.RingPerfectFlare;
        static readonly Color RingLateCrimson = new Color(1.00f, 0.16f, 0.28f, 0.98f);
        static readonly Color WinCyan = new Color(0.40f, 0.93f, 1.00f, 1f);

        readonly VisualElement root, fxCanvas, qteAnchor, qteRingCanvas;
        readonly Label qteKeyLabel, qteCaptionLabel, qteJudgeLabel;

        const int VoidShardPipCount = 10;
        const int SchizoPipCount = 10;
        const int KanjiCellCount = 8;
        const int MadnessEchoCount = 3;
        const string InscriptionsResourcePath = "TohnoVoid/jp_inscriptions";
        const float WhisperCenterY = 154f;
        const float EyeCanvasWidth = 336f;
        const float EyeCanvasHeight = 46f;
        const float ShardClusterWidth = 252f;
        const float ShardClusterHeight = 24f;
        const float UnlockCanvasWidth = 228f;
        const float UnlockCanvasHeight = 14f;
        const float TimerCanvasWidth = 420f;
        const float TimerCanvasHeight = 44f;
        const float NanayaDockWidth = 256f;
        const float NanayaDockHeight = 92f;
        const float SchizoCanvasWidth = 236f;
        const float SchizoCanvasHeight = 14f;

        static readonly Color WhisperOutline = new Color(0.020f, 0.008f, 0.020f, 0.99f); // #050205
        static readonly Color WhisperBoneWhite = new Color(0.969f, 0.945f, 0.953f, 1f);  // #F7F1F3
        static readonly Color WhisperMoonIce = new Color(0.894f, 0.965f, 1.000f, 1f);    // #E4F6FF
        static readonly Color GoldCrest = LocalIllusionTsukihimeRenderer.GoldCrest;
        static readonly Color GoldSoft = new Color(1.00f, 0.90f, 0.56f, 1f);

        static readonly string[] MadnessEchoMotifs =
        {
            "«...не оборачивайся...»",
            "«...семнадцать кусков...»",
            "«...чужие глаза...»",
            "«...это не мой дом...»",
            "«...режь по линии...»",
            "«...кто за спиной?..»",
            "«...тише...»",
        };

        static readonly string[] VoidMemoryFragments =
        {
            "«...Я уже ходил по этим коридорам... давно...»",
            "«...Алый сад за окном. Нет — это был сон...»",
            "«...Не снимай очки, Сики. Иначе мир распадётся...»",
            "«...Семнадцать линий... почему мои руки дрожат?..»",
            "«...Кто-то бежит впереди. У него моё лицо...»",
            "«...Эта дверь... за ней никогда не было комнаты...»",
            "«...Старый особняк Тоно. Запах пыли и железа...»",
            "«...Голос из темноты зовёт меня другим именем...»",
            "«...Наная... нет. Я — Тоно Сики...»",
            "«...Все осколки собраны. Особняк помнит меня...»",
        };

        static readonly int[] VoidMemoryFragmentCells = { 2, 7, 5, 1, 3, 2, 4, 0, 3, 7 };

        static readonly string[] KanjiEchoLabels =
        {
            "НЕ ОГЛЯДЫВАЙСЯ",
            "СЕМНАДЦАТЬ ЧАСТЕЙ",
            "ЧУЖОЙ ОСОБНЯК",
            "ОТРАЖЕНИЕ · НАНАЯ",
            "ЗАПАХ ЖЕЛЕЗА",
            "МИСТИЧЕСКИЕ ГЛАЗА",
            "РАСКОЛ СОЗНАНИЯ",
            "ОСКОЛОК СНА",
        };

        // Pre-sliced 2x4 calligraphy sprites from Resources/TohnoVoid/jp_inscriptions (texture owned by HudAssets, never destroyed).
        static Sprite[] sharedKanjiSprites;
        static bool sharedKanjiInitAttempted;
        static int liveInstances;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        static Sprite GetKanjiSprite(int cell)
        {
            if (sharedKanjiSprites == null && !sharedKanjiInitAttempted)
            {
                sharedKanjiInitAttempted = true;
#if UNITY_EDITOR
                if (!reloadHooked)
                {
                    reloadHooked = true;
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedSprites;
                }
#endif
                var tex = HudAssets.LoadTexture(InscriptionsResourcePath);
                if (tex != null && tex.width >= 4 && tex.height >= 8)
                {
                    float cellW = tex.width * 0.5f;
                    float cellH = tex.height * 0.25f;
                    sharedKanjiSprites = new Sprite[KanjiCellCount];
                    // Cells 0..7 map top-to-bottom across 2 cols x 4 rows (Unity Rect.y=0 is bottom of PNG).
                    for (int c = 0; c < KanjiCellCount; c++)
                    {
                        int col = c & 1;
                        int row = 3 - (c >> 1);
                        var sp = Sprite.Create(
                            tex,
                            new Rect(col * cellW, row * cellH, cellW, cellH),
                            new Vector2(0.5f, 0.5f));
                        sp.name = $"IllusionKanjiCell_{c}";
                        sp.hideFlags = HideFlags.HideAndDontSave;
                        sharedKanjiSprites[c] = sp;
                    }
                }
            }
            if (sharedKanjiSprites == null) return null;
            int idx = ((cell % KanjiCellCount) + KanjiCellCount) % KanjiCellCount;
            return sharedKanjiSprites[idx];
        }

        static void DisposeSharedSprites()
        {
            if (sharedKanjiSprites != null)
            {
                for (int i = 0; i < sharedKanjiSprites.Length; i++)
                    ViewRuntimeUtils.DestroySafe(ref sharedKanjiSprites[i]);
                sharedKanjiSprites = null;
            }
            sharedKanjiInitAttempted = false;
        }

        // Tsukihime Madness Whisper Stage (asymmetric calligraphy pillar + editorial prose + scattered peripheral echoes).
        readonly VisualElement subliminalKanjiEl, voidMemoryKanjiEl;
        readonly Label voidMemoryGhostLabel, voidMemoryLabel, voidMemoryEchoLabel;
        readonly Label[] madnessEchoLabels = new Label[MadnessEchoCount];

        // Tsukihime Ocular Mystic Eyes gauge + crescent shard constellation + ornate antique-gold key filigree.
        readonly VisualElement voidEyeDock, voidEyeCanvas, voidShardCluster, voidShardCanvas;
        readonly Label voidEyeCaption;
        readonly VisualElement[] voidShardPips = new VisualElement[VoidShardPipCount];

        // Exit Key lock-turning, Tsukihime Lunar Eclipse Void timer, Nanaya Blood-Impulse vessel & Schizophrenia progress docks.
        readonly VisualElement voidUnlockDock, voidUnlockCanvas, voidTimerDock, voidTimerCanvas, voidNanayaDock, voidNanayaCanvas, schizoDock, schizoCanvas, schizoPipRow;
        readonly Label voidUnlockCaption, voidTimerValueLabel, voidTimerCaption, voidNanayaTitleLabel, voidNanayaValueLabel, voidNanayaMaxLabel, voidNanayaDeltaLabel, voidNanayaSubLabel, schizoDockCaption;
        readonly VisualElement[] schizoPips = new VisualElement[SchizoPipCount];

        static float pendingVoidEyesRejectVisual, voidPhantomProximity01, pendingVoidWhisperDuration, hudClockGlitchUntil;
        static bool pendingVoidEyesRejectAudio, pendingVoidWhisperImportant;
        static string pendingVoidWhisperText, pendingSubliminalWord;
        static Color pendingVoidWhisperColor;
        static int pendingVoidWhisperKanjiCell = -1, pendingSubliminalCell;

        internal static void SetVoidPhantomProximity(float proximity01) =>
            voidPhantomProximity01 = Mathf.Clamp01(proximity01);

        internal static void NotifyVoidEyesCooldownRejected()
        {
            pendingVoidEyesRejectVisual = 0.40f;
            pendingVoidEyesRejectAudio = true;
        }

        internal static void NotifyVoidWhisper(string text, Color color, float duration = 3.2f, int kanjiCell = -1, bool important = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!important && pendingVoidWhisperText != null && pendingVoidWhisperImportant) return;
            pendingVoidWhisperText = text;
            pendingVoidWhisperColor = color;
            pendingVoidWhisperDuration = duration;
            pendingVoidWhisperKanjiCell = kanjiCell;
            pendingVoidWhisperImportant = important;
        }

        internal static bool ConsumeVoidEyesRejectedAudio()
        {
            if (!pendingVoidEyesRejectAudio) return false;
            pendingVoidEyesRejectAudio = false;
            return true;
        }

        internal static bool IsClockGlitchActive => Application.isPlaying && Time.unscaledTime < hudClockGlitchUntil;

        internal static void TriggerSubliminalFlash(string text, float duration = 0.17f)
        {
            if (string.IsNullOrEmpty(text)) return;
            pendingSubliminalWord = text;
            pendingSubliminalCell = (pendingSubliminalCell + 3) & 7;
            if (Application.isPlaying)
                hudClockGlitchUntil = Mathf.Max(hudClockGlitchUntil, Time.unscaledTime + 0.28f);
            _ = duration;
        }

        bool wasVoidTrialActive, lastVoidKeyCollected, lastVoidExitLockedNotice, lastVoidEscapeActive;
        int lastVoidShardsCollected = -1, lastCooldownTenth = -1, lastTimerDisplayKey = -1, lastTimerMode = -1;
        int lastVoidMadnessStacks = -1, shownNanayaStacks = -1, shownNanayaMax = -1, shownNanayaTier = -1;
        VoidStrashilkaPhase lastVoidStrashilkaPhase;
        float voidKeyEdgeGlow, voidEyesRejectFlash, voidWhisperCooldown;
        float voidNanayaGainFlash, voidNanayaSlashElapsed = 1f, voidNanayaDeltaTimer, voidNanayaDeltaDuration = 1.55f;
        int voidNanayaDeltaAccum;
        const float VoidWhisperMinInterval = 5.5f;
        string shownEyeCaption, shownTimerValue, shownTimerCaption;

        // Whisper & scattered madness echo stage state.
        float voidMemoryTimer, voidMemoryDuration = 3.6f, voidMemoryAlpha, voidMemoryElapsed, voidMemorySeverity;
        float voidMemoryHalfSpan = 260f, voidMemoryKanjiBaseX, voidMemoryKanjiBaseTilt;
        bool voidMemoryTwoLine;
        Color voidMemoryBaseColor = Color.white;
        int shownWhisperKanjiCell = -1, voidMemorySeed, voidMemoryCalligraphySide = 1, madnessEchoActiveCount;
        readonly float[] madnessEchoTilt = new float[MadnessEchoCount];
        readonly float[] madnessEchoDriftX = new float[MadnessEchoCount];
        readonly float[] madnessEchoDelay = new float[MadnessEchoCount];
        readonly float[] madnessEchoPeakAlpha = new float[MadnessEchoCount];

        // Subliminal peripheral kanji madness flicker state.
        float subliminalCooldown = 3.8f, subliminalTimer, subliminalDuration = 0.24f, subliminalPeakAlpha, subliminalTiltDeg;
        int subliminalSeed = 17, subliminalLastCell = -1, shownSubliminalKanjiCell = -1;

        // Cached state for custom-drawn ocular / crescent shard / unlock / lunar timer / Nanaya vessel / schizo gauges.
        float eyeVisFrac = 1f, eyeCooldownProgress, eyeStamina01 = 1f, eyeTremorX, unlockProgress01, voidTimerFill01 = 1f, voidTimerTremorX, schizoFill01, schizoDangerPulse;
        bool eyeRevealTrail, eyeOnCooldown, eyeShowStamina, eyeIsCrouching, voidKeyCollectedShown, voidTimerEscapeMode, voidTimerLow, voidTimerCritical;
        int voidShardMaxShown = VoidShardPipCount, voidShardsCollectedShown, lastLayoutShardMax = -1;
        int voidNanayaStacksShown, voidNanayaMaxShown = 100, voidNanayaTier1Shown = 80, voidNanayaTier2Shown = 90;
        Color schizoFillColor = CrimsonAccent;

        bool wasSchizoAmbient, wasChairsActive, wasRoundCameraFlipped;
        int lastSchizoMadnessTier = -1, lastChairsStacks = -1;
        LocalIllusionHint lastSchizoHint;
        string shownSchizoCaption;

        readonly HudMeshBuilder fxMesh = new HudMeshBuilder(2048, 6144);
        readonly HudMeshBuilder ringMesh = new HudMeshBuilder(1024, 3072);
        readonly HudMeshBuilder eyeMesh = new HudMeshBuilder(768, 2304);
        readonly GameSettings settings;

        bool visible, hasDeathTargetScreen, hasHeroScreen, hasChairObsessionThread, hasCursorPullTether;
        bool hasBlackoutLampGuide;
        bool slashFlashIsWin, shockwaveIsWin, qteRingVisible, fxCanvasDirty;
        float vignetteAlpha, tunnelDarkness, cornerFractureIntensity, voidGlassesRimAlpha, deathLinesIntensity;
        float blackoutLampGuideAlpha;
        float cursorPullStrength, slashFlashRemaining, shockwaveRemaining, qteProgress, qteSweetSpot = 0.72f, judgeFlashRemaining, pulseClock;
        Color vignetteColor = new Color(0.82f, 0.05f, 0.14f, 1f);
        Vector2 deathTargetScreen, heroScreenNorm, cursorScreenNorm, blackoutLampScreen, shockwaveCenter = new Vector2(0.5f, 0.32f);
        int lastJudgeSeq;
        string shownKeyText;

        public LocalIllusionOverlay(VisualElement hudRoot, GameSettings settings)
        {
            this.settings = settings;
            liveInstances++;
            var serifFont = HudAssets.LoadSerifFont();

            root = new VisualElement { name = "local-illusion-overlay", pickingMode = PickingMode.Ignore };
            root.StretchToParentSize();
            root.style.overflow = Overflow.Hidden;
            root.style.display = DisplayStyle.None;
            hudRoot.Add(root);

            fxCanvas = new VisualElement { name = "illusion-fx-canvas", pickingMode = PickingMode.Ignore };
            fxCanvas.StretchToParentSize();
            fxCanvas.generateVisualContent += DrawAtmosphereFx;
            root.Add(fxCanvas);

            // Subliminal peripheral Japanese calligraphy stamp flashed briefly during high madness / dread.
            subliminalKanjiEl = CreateKanjiElement("illusion-subliminal-kanji", 210, 105, centerX: false, top: 0);
            root.Add(subliminalKanjiEl);

            qteAnchor = new VisualElement { name = "illusion-qte-anchor", pickingMode = PickingMode.Ignore };
            qteAnchor.style.position = Position.Absolute;
            qteAnchor.style.width = QteCanvasSize;
            qteAnchor.style.height = QteCanvasSize;
            qteAnchor.style.marginLeft = -QteCanvasSize * 0.5f;
            qteAnchor.style.marginTop = -QteCanvasSize * 0.5f;
            qteAnchor.style.alignItems = Align.Center;
            qteAnchor.style.justifyContent = Justify.Center;
            qteAnchor.style.display = DisplayStyle.None;
            root.Add(qteAnchor);

            qteRingCanvas = new VisualElement { name = "illusion-qte-ring", pickingMode = PickingMode.Ignore };
            qteRingCanvas.StretchToParentSize();
            qteRingCanvas.generateVisualContent += DrawQteRing;
            qteAnchor.Add(qteRingCanvas);

            // Clean outlined keycap typography sitting directly inside the obsidian core disc (matching QteTrialOverlay).
            qteKeyLabel = CreateQteLabel(26, 0f, Color.white, 1.4f);
            qteKeyLabel.style.left = QteCanvasSize * 0.5f - CoreRadius;
            qteKeyLabel.style.top = QteCanvasSize * 0.5f - CoreRadius;
            qteKeyLabel.style.width = CoreRadius * 2f;
            qteKeyLabel.style.height = CoreRadius * 2f;
            qteKeyLabel.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            qteAnchor.Add(qteKeyLabel);

            qteCaptionLabel = CreateQteLabel(11, 2.4f, CrimsonSoft, 1.2f);
            qteCaptionLabel.style.top = 44;
            qteAnchor.Add(qteCaptionLabel);

            qteJudgeLabel = CreateQteLabel(18, 2.2f, Color.white, 1.4f);
            qteJudgeLabel.style.top = 186;
            qteJudgeLabel.style.display = DisplayStyle.None;
            qteAnchor.Add(qteJudgeLabel);

            // Tsukihime Madness Whisper Stage: positioned cleanly below DuelTopBar & game-speed chip (zero HUD collision!).
            voidMemoryKanjiEl = CreateKanjiElement("void-memory-kanji", 320, 158, centerX: true, top: 72);
            root.Add(voidMemoryKanjiEl);

            voidMemoryGhostLabel = CreateWhisperLabel("void-memory-ghost", serifFont, 19, 1.8f,
                FontStyle.BoldAndItalic, 660, 62, 123, 0.85f, new Color(0.14f, 0.01f, 0.03f, 0.62f), true);
            root.Add(voidMemoryGhostLabel);

            voidMemoryLabel = CreateWhisperLabel("void-memory-whisper", serifFont, 19, 1.8f,
                FontStyle.BoldAndItalic, 660, 62, 123, 0.95f, WhisperOutline, true);
            root.Add(voidMemoryLabel);

            voidMemoryEchoLabel = CreateWhisperLabel("void-memory-echo", serifFont, 10, 4.4f,
                FontStyle.Bold, 480, 0, 192, 0.95f, WhisperOutline, true);
            root.Add(voidMemoryEchoLabel);

            for (int i = 0; i < MadnessEchoCount; i++)
            {
                var echo = new Label { name = $"void-madness-echo-{i}", pickingMode = PickingMode.Ignore };
                echo.style.position = Position.Absolute;
                echo.style.width = 236;
                echo.style.letterSpacing = 1.6f;
                echo.style.unityFontStyleAndWeight = FontStyle.Italic;
                if (serifFont != null) echo.style.unityFontDefinition = FontDefinition.FromSDFFont(serifFont);
                echo.style.color = new Color(0.96f, 0.42f, 0.50f, 0f);
                echo.style.unityTextOutlineWidth = 0.35f;
                echo.style.unityTextOutlineColor = new Color(0.18f, 0.01f, 0.04f, 0f);
                echo.style.display = DisplayStyle.None;
                echo.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
                madnessEchoLabels[i] = echo;
                root.Add(echo);
            }

            // Tsukihime Ocular Mystic Eyes gauge at bottom-center (curved almond eye + sweeping wings + crescent shards + key filigree).
            voidEyeDock = CreateBottomDock("void-eye-dock", 360, 20);
            root.Add(voidEyeDock);

            voidEyeCaption = CreateDockCaption(null, serifFont, 11, 3.2f, new Color(0.76f, 0.84f, 0.94f, 0.72f), 1.4f);
            voidEyeDock.Add(voidEyeCaption);

            voidEyeCanvas = CreateCanvas("void-eye-canvas", EyeCanvasWidth, EyeCanvasHeight, DrawVoidEyeGauge);
            voidEyeDock.Add(voidEyeCanvas);

            voidShardCluster = new VisualElement { name = "void-shard-crescent", pickingMode = PickingMode.Ignore };
            voidShardCluster.style.width = ShardClusterWidth;
            voidShardCluster.style.height = ShardClusterHeight;
            voidShardCluster.style.marginTop = 2;
            voidEyeDock.Add(voidShardCluster);

            voidShardCanvas = new VisualElement { name = "void-shard-canvas", pickingMode = PickingMode.Ignore };
            voidShardCanvas.StretchToParentSize();
            voidShardCanvas.generateVisualContent += DrawVoidShardCrescent;
            voidShardCluster.Add(voidShardCanvas);

            var shardOffFill = new Color(0.05f, 0.06f, 0.10f, 0.56f);
            var shardOffEdge = new Color(0.62f, 0.72f, 0.86f, 0.24f);
            for (int i = 0; i < VoidShardPipCount; i++)
            {
                var pip = CreateDiamondPip(shardOffFill, shardOffEdge);
                pip.style.position = Position.Absolute;
                pip.style.marginLeft = 0;
                pip.style.marginRight = 0;
                voidShardPips[i] = pip;
                voidShardCluster.Add(pip);
            }
            LayoutVoidShardPips(VoidShardPipCount);

            // Diegetic Exit Key lock-turning gauge shown only while turning the Mansion Key at the Exit threshold.
            voidUnlockDock = CreateBottomDock("void-unlock-dock", 280, 124);
            root.Add(voidUnlockDock);

            voidUnlockCaption = CreateDockCaption("— ОТПИРАНИЕ ЗАМКА —", serifFont, 12, 2.8f, GoldSoft, 1.5f);
            voidUnlockDock.Add(voidUnlockCaption);

            voidUnlockCanvas = CreateCanvas("void-unlock-canvas", UnlockCanvasWidth, UnlockCanvasHeight, DrawVoidUnlockGauge);
            voidUnlockDock.Add(voidUnlockCanvas);

            // Top-center Tsukihime Lunar Eclipse Void Timepiece (active throughout Void search; ignites into Blood-Moon Escape mode after Duel ends).
            voidTimerDock = new VisualElement { name = "void-timer-dock", pickingMode = PickingMode.Ignore };
            voidTimerDock.style.position = Position.Absolute;
            voidTimerDock.style.left = Length.Percent(50);
            voidTimerDock.style.top = 12;
            voidTimerDock.style.width = 440;
            voidTimerDock.style.marginLeft = -220;
            voidTimerDock.style.alignItems = Align.Center;
            voidTimerDock.style.display = DisplayStyle.None;
            root.Add(voidTimerDock);

            voidTimerCanvas = CreateCanvas("void-timer-canvas", TimerCanvasWidth, TimerCanvasHeight, DrawVoidTimerGauge);
            voidTimerDock.Add(voidTimerCanvas);

            voidTimerValueLabel = CreateDockCaption("01:00", serifFont, 22, 3.2f, WhisperMoonIce, 0.80f);
            voidTimerValueLabel.name = "void-timer-value";
            voidTimerValueLabel.style.marginTop = -2;
            voidTimerValueLabel.style.marginBottom = 0;
            voidTimerValueLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            voidTimerDock.Add(voidTimerValueLabel);

            voidTimerCaption = CreateDockCaption("— ВРЕМЯ В ПУСТОТЕ —", serifFont, 11, 3.2f, new Color(0.80f, 0.90f, 0.98f, 0.92f), 0.55f);
            voidTimerCaption.name = "void-timer-caption";
            voidTimerCaption.style.marginTop = 0;
            voidTimerCaption.style.marginBottom = 0;
            voidTimerCaption.style.unityTextAlign = TextAnchor.MiddleCenter;
            voidTimerDock.Add(voidTimerCaption);

            // Top-right Tsukihime Nanaya Blood-Impulse Vessel (live Nanaya points + 80/90 Death-Point milestones + blood-slash delta pop).
            voidNanayaDock = new VisualElement { name = "void-nanaya-dock", pickingMode = PickingMode.Ignore };
            voidNanayaDock.style.position = Position.Absolute;
            voidNanayaDock.style.top = 16;
            voidNanayaDock.style.right = 36;
            voidNanayaDock.style.width = NanayaDockWidth;
            voidNanayaDock.style.height = NanayaDockHeight;
            voidNanayaDock.style.display = DisplayStyle.None;
            root.Add(voidNanayaDock);

            voidNanayaCanvas = new VisualElement { name = "void-nanaya-canvas", pickingMode = PickingMode.Ignore };
            voidNanayaCanvas.StretchToParentSize();
            voidNanayaCanvas.generateVisualContent += DrawVoidNanayaVessel;
            voidNanayaDock.Add(voidNanayaCanvas);

            voidNanayaTitleLabel = CreateDockCaption("НАНАЯ", serifFont, 11.5f, 3.4f, CrimsonSoft, 0.55f);
            voidNanayaTitleLabel.name = "void-nanaya-title";
            voidNanayaTitleLabel.style.position = Position.Absolute;
            voidNanayaTitleLabel.style.left = 62;
            voidNanayaTitleLabel.style.top = 10;
            voidNanayaTitleLabel.style.marginBottom = 0;
            voidNanayaDock.Add(voidNanayaTitleLabel);

            voidNanayaDeltaLabel = CreateDockCaption("", serifFont, 13.5f, 1.4f, CrimsonAccent, 0.60f);
            voidNanayaDeltaLabel.name = "void-nanaya-delta";
            voidNanayaDeltaLabel.style.position = Position.Absolute;
            voidNanayaDeltaLabel.style.left = 62;
            voidNanayaDeltaLabel.style.top = 28;
            voidNanayaDeltaLabel.style.marginBottom = 0;
            voidNanayaDeltaLabel.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
            voidNanayaDeltaLabel.style.display = DisplayStyle.None;
            voidNanayaDeltaLabel.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            voidNanayaDock.Add(voidNanayaDeltaLabel);

            var nanayaValueRow = new VisualElement { name = "void-nanaya-value-row", pickingMode = PickingMode.Ignore };
            nanayaValueRow.style.position = Position.Absolute;
            nanayaValueRow.style.right = 18;
            nanayaValueRow.style.top = 8;
            nanayaValueRow.style.flexDirection = FlexDirection.Row;
            nanayaValueRow.style.alignItems = Align.FlexEnd;
            voidNanayaDock.Add(nanayaValueRow);

            voidNanayaValueLabel = CreateDockCaption("0", serifFont, 25f, 1.4f, WhisperBoneWhite, 0.85f);
            voidNanayaValueLabel.name = "void-nanaya-value";
            voidNanayaValueLabel.style.marginBottom = 0;
            nanayaValueRow.Add(voidNanayaValueLabel);

            voidNanayaMaxLabel = CreateDockCaption("/ 100", serifFont, 12.5f, 1.2f, new Color(0.80f, 0.68f, 0.74f, 0.92f), 0.55f);
            voidNanayaMaxLabel.name = "void-nanaya-max";
            voidNanayaMaxLabel.style.marginLeft = 4;
            voidNanayaMaxLabel.style.marginBottom = 3;
            nanayaValueRow.Add(voidNanayaMaxLabel);

            voidNanayaSubLabel = CreateDockCaption("ИМПУЛЬС НАНАЯ", serifFont, 10.5f, 2.2f, new Color(0.88f, 0.72f, 0.78f, 0.90f), 0.50f);
            voidNanayaSubLabel.name = "void-nanaya-sub";
            voidNanayaSubLabel.style.position = Position.Absolute;
            voidNanayaSubLabel.style.left = 18;
            voidNanayaSubLabel.style.right = 18;
            voidNanayaSubLabel.style.top = 66;
            voidNanayaSubLabel.style.marginBottom = 0;
            voidNanayaSubLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            voidNanayaDock.Add(voidNanayaSubLabel);

            // Minimalist diegetic Schizophrenia razor-slit dock positioned cleanly above the bottom buff/skill bar.
            schizoDock = CreateBottomDock("schizo-hint-dock", 300, 224);
            root.Add(schizoDock);

            schizoDockCaption = CreateDockCaption(null, serifFont, 12, 2.8f, CrimsonSoft, 1.5f);
            schizoDock.Add(schizoDockCaption);

            schizoCanvas = CreateCanvas("schizo-slit-canvas", SchizoCanvasWidth, SchizoCanvasHeight, DrawSchizoGauge);
            schizoDock.Add(schizoCanvas);

            schizoPipRow = CreatePipRow(4);
            schizoDock.Add(schizoPipRow);
            var chairOffFill = new Color(0.10f, 0.03f, 0.05f, 0.56f);
            var chairOffEdge = new Color(0.68f, 0.18f, 0.26f, 0.30f);
            for (int i = 0; i < SchizoPipCount; i++)
            {
                schizoPips[i] = CreateDiamondPip(chairOffFill, chairOffEdge);
                schizoPipRow.Add(schizoPips[i]);
            }
        }

        static VisualElement CreateKanjiElement(string name, float width, float height, bool centerX, float top)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            if (centerX)
            {
                el.style.left = Length.Percent(50);
                el.style.marginLeft = -width * 0.5f;
                el.style.top = top;
            }
            el.style.width = width;
            el.style.height = height;
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            el.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            el.style.unityBackgroundImageTintColor = new Color(1f, 0.18f, 0.24f, 0f);
            el.style.display = DisplayStyle.None;
            el.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            return el;
        }

        static Label CreateQteLabel(float fontSize, float letterSpacing, Color color, float outlineW)
        {
            var lbl = new Label { pickingMode = PickingMode.Ignore };
            lbl.style.position = Position.Absolute;
            lbl.style.fontSize = fontSize;
            if (letterSpacing > 0f) lbl.style.letterSpacing = letterSpacing;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = color;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.unityTextOutlineWidth = outlineW;
            lbl.style.unityTextOutlineColor = DarkOutline;
            return lbl;
        }

        static Label CreateWhisperLabel(
            string name, UnityEngine.TextCore.Text.FontAsset serif, float fontSize, float letterSpacing,
            FontStyle fontStyle, float width, float height, float top, float outlineW, Color outlineCol, bool dynamicTransform)
        {
            var lbl = new Label { name = name, pickingMode = PickingMode.Ignore };
            lbl.style.position = Position.Absolute;
            lbl.style.left = Length.Percent(50);
            lbl.style.top = top;
            lbl.style.width = width;
            if (height > 0f) lbl.style.height = height;
            lbl.style.marginLeft = -width * 0.5f;
            lbl.style.fontSize = fontSize;
            lbl.style.letterSpacing = letterSpacing;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.unityFontStyleAndWeight = fontStyle;
            if (serif != null) lbl.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
            lbl.style.color = new Color(1f, 1f, 1f, 0f);
            lbl.style.unityTextOutlineWidth = outlineW;
            lbl.style.unityTextOutlineColor = outlineCol;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.display = DisplayStyle.None;
            lbl.usageHints |= dynamicTransform ? (UsageHints.DynamicTransform | UsageHints.DynamicColor) : UsageHints.DynamicColor;
            return lbl;
        }

        static VisualElement CreateBottomDock(string name, float width, float bottom)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.left = Length.Percent(50);
            el.style.bottom = bottom;
            el.style.width = width;
            el.style.marginLeft = -width * 0.5f;
            el.style.alignItems = Align.Center;
            el.style.display = DisplayStyle.None;
            return el;
        }

        static Label CreateDockCaption(string text, UnityEngine.TextCore.Text.FontAsset serif, float fontSize, float spacing, Color col, float outlineW)
        {
            var lbl = text != null ? new Label(text) : new Label();
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = fontSize;
            lbl.style.letterSpacing = spacing;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (serif != null) lbl.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);
            lbl.style.color = col;
            lbl.style.unityTextOutlineWidth = outlineW;
            lbl.style.unityTextOutlineColor = WhisperOutline;
            lbl.style.marginBottom = 3;
            return lbl;
        }

        static VisualElement CreateCanvas(string name, float width, float height, Action<MeshGenerationContext> draw)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.style.width = width;
            el.style.height = height;
            el.generateVisualContent += draw;
            return el;
        }

        static VisualElement CreatePipRow(float marginTop)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = marginTop;
            return row;
        }

        static VisualElement CreateDiamondPip(Color fill, Color border)
        {
            var pip = new VisualElement { pickingMode = PickingMode.Ignore };
            pip.style.width = 7;
            pip.style.height = 7;
            pip.style.marginLeft = 4;
            pip.style.marginRight = 4;
            pip.style.rotate = new Rotate(Angle.Degrees(45f));
            pip.style.borderTopWidth = 1;
            pip.style.borderBottomWidth = 1;
            pip.style.borderLeftWidth = 1;
            pip.style.borderRightWidth = 1;
            SetPipColors(pip, fill, border);
            return pip;
        }

        static void SetPipColors(VisualElement pip, Color fill, Color border)
        {
            pip.style.backgroundColor = fill;
            pip.style.borderTopColor = border;
            pip.style.borderBottomColor = border;
            pip.style.borderLeftColor = border;
            pip.style.borderRightColor = border;
        }

        public void Update(Simulation world, Unit own, bool suppress)
        {
            bool active = false;
            bool hasAmbient = false;
            LocalIllusionState state = default;
            bool voidActive = false;
            VoidTrialViewState voidState = default;
            if (!suppress && world != null && own != null && own.IsAlive)
            {
                var abs = own.Abilities;
                for (int i = 0; i < abs.Count; i++)
                {
                    if (abs[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(own, out var vc) && vc.Active)
                    {
                        voidState = vc;
                        voidActive = true;
                        break;
                    }
                }
                if (world.TryGetLocalIllusionState(own, out var cand))
                {
                    if (cand.Active)
                    {
                        state = cand;
                        active = true;
                        hasAmbient = cand.SchizoRouteAmbient;
                    }
                    else if (cand.SchizoRouteAmbient || Mathf.Abs(cand.CameraOrbitYawDegrees) > 1f)
                    {
                        state = cand;
                        hasAmbient = true;
                    }
                    else if (cand.SnapAtmosphere)
                    {
                        state = cand;
                    }
                }
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (judgeFlashRemaining > 0f)
                judgeFlashRemaining = Mathf.Max(0f, judgeFlashRemaining - dt);
            if (slashFlashRemaining > 0f)
                slashFlashRemaining = Mathf.Max(0f, slashFlashRemaining - dt);
            if (shockwaveRemaining > 0f)
                shockwaveRemaining = Mathf.Max(0f, shockwaveRemaining - dt);

            bool anyVisual = active || hasAmbient || voidActive || voidMemoryTimer > 0f
                || pendingVoidWhisperText != null || pendingSubliminalWord != null || subliminalTimer > 0f
                || cornerFractureIntensity > 0.004f || voidGlassesRimAlpha > 0.004f
                || judgeFlashRemaining > 0f || slashFlashRemaining > 0f || shockwaveRemaining > 0f;
            if (!anyVisual)
            {
                if (visible) Hide();
                return;
            }

            if (!visible)
            {
                visible = true;
                lastJudgeSeq = state.FieldQteJudgeSeq;
                root.style.display = DisplayStyle.Flex;
            }

            pulseClock += dt;

            // 1. Atmospheric feathered obsidian/crimson focus vignette + target Death-Lines.
            float targetVignette = 0f;
            float targetTunnel = 0f;
            float targetDeathLines = 0f;
            hasDeathTargetScreen = false;
            hasHeroScreen = false;
            hasChairObsessionThread = false;
            hasCursorPullTether = false;
            hasBlackoutLampGuide = false;
            blackoutLampGuideAlpha = 0f;
            cursorPullStrength = 0f;

            if (active)
            {
                if (state.AudioMuffle01 > 0.02f)
                {
                    // Organic lub-dub tunnel pulse that smoothly recedes as heart rate calms down.
                    float phase = (pulseClock * Mathf.Lerp(4.2f, 9.6f, state.HeartbeatIntensity01)) % (Mathf.PI * 2f);
                    float lubDub = Mathf.Clamp01(Mathf.Exp(-Mathf.Pow((phase - 0.7f) * 2.6f, 2f)) + 0.72f * Mathf.Exp(-Mathf.Pow((phase - 1.55f) * 3.0f, 2f)));
                    float pulseAmt = lubDub * state.HeartbeatIntensity01;
                    ApplyVignette(ref targetVignette, ref targetTunnel, state.AudioMuffle01 * (0.14f + 0.28f * pulseAmt), state.AudioMuffle01 * (0.40f + 0.34f * pulseAmt), new Color(0.58f, 0.02f, 0.09f, 1f));
                }
                if (state.ChairStrain01 > 0.02f)
                    ApplyVignette(ref targetVignette, ref targetTunnel, state.ChairStrain01 * 0.32f * Pulse(8f, 0.65f), 0f, new Color(0.84f, 0.08f, 0.16f, 1f));
                if (state.HostileDisguiseUnitId >= 0)
                    ApplyVignette(ref targetVignette, ref targetTunnel, (0.18f + 0.24f * state.ParanoiaStrain01) * Pulse(7.2f, 0.60f), 0.20f + 0.22f * state.ParanoiaStrain01, new Color(0.86f, 0.06f, 0.16f, 1f));
                if (state.FieldQteActive)
                    ApplyVignette(ref targetVignette, ref targetTunnel, 0.18f, 0.30f, new Color(0.58f, 0.02f, 0.09f, 1f));
                if (state.SkillPressGraceActive || state.ForbidSkillPressActive)
                {
                    bool forbid = state.ForbidSkillPressActive;
                    ApplyVignette(ref targetVignette, ref targetTunnel, (forbid ? 0.30f : 0.14f) * Pulse(forbid ? 9.5f : 5.0f, 0.65f), forbid ? 0.24f : 0.10f, forbid ? new Color(0.88f, 0.06f, 0.16f, 1f) : new Color(0.90f, 0.42f, 0.12f, 1f));
                }
                if (state.MirrorMoveWarnActive || state.MirrorMoveActive)
                {
                    bool mir = state.MirrorMoveActive;
                    ApplyVignette(ref targetVignette, ref targetTunnel, (mir ? 0.36f : 0.18f) * Pulse(mir ? 8.8f : 4.6f, 0.68f), mir ? 0.22f : 0.10f, mir ? new Color(0.74f, 0.08f, 0.56f, 1f) : new Color(0.56f, 0.08f, 0.72f, 1f));
                }
                if (state.SilhouetteBlend01 > 0.02f)
                    ApplyVignette(ref targetVignette, ref targetTunnel, (0.10f + 0.24f * Mathf.Clamp01(state.SilhouetteBlend01)) * Pulse(6.8f, 0.66f), 0.14f + 0.28f * Mathf.Clamp01(state.SilhouetteBlend01), new Color(0.76f, 0.04f, 0.12f, 1f));
                if (state.StreetBlackoutActive && state.StreetBlackout01 > 0.04f && TryProjectToScreenNormDir(state.StreetBlackoutLampPos, 1.80f, out blackoutLampScreen))
                {
                    hasBlackoutLampGuide = true;
                    blackoutLampGuideAlpha = Mathf.Clamp01(state.StreetBlackout01);
                }
                if (state.MansionFlashbackActive)
                    ApplyVignette(ref targetVignette, ref targetTunnel, 0.22f * Pulse(4.2f, 0.78f), 0.48f, new Color(0.46f, 0.03f, 0.12f, 1f));
                if (state.BloodEclipse01 > 0.02f)
                    ApplyVignette(ref targetVignette, ref targetTunnel, 0.26f * Mathf.Clamp01(state.BloodEclipse01) * Pulse(4.6f, 0.74f), 0.34f * Mathf.Clamp01(state.BloodEclipse01), new Color(0.68f, 0.02f, 0.08f, 1f));
                if (state.AnemiaIntensity01 > 0.02f)
                    ApplyVignette(ref targetVignette, ref targetTunnel, 0.24f * Mathf.Clamp01(state.AnemiaIntensity01) * Pulse(5.4f, 0.72f), 0.38f * Mathf.Clamp01(state.AnemiaIntensity01), new Color(0.16f, 0.18f, 0.28f, 1f));

                targetDeathLines = Mathf.Clamp01(state.DeathLinesIntensity01);
                hasDeathTargetScreen = state.HasDeathLinesTarget && TryProjectToScreenNorm(state.DeathLinesTargetPos, 1.15f, clampBounds: true, out deathTargetScreen);
                if (state.CursorPullActive && hasDeathTargetScreen && UnityEngine.InputSystem.Mouse.current != null && Screen.width > 1 && Screen.height > 1)
                {
                    var mp = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                    cursorScreenNorm = new Vector2(mp.x / Screen.width, 1f - mp.y / Screen.height);
                    cursorPullStrength = Mathf.Clamp01(state.CursorPullStrength01);
                    hasCursorPullTether = true;
                }
                else if (state.HasNearestChair && hasDeathTargetScreen && own != null && TryProjectToScreenNorm(own.Position, 1.05f, clampBounds: false, out heroScreenNorm))
                {
                    hasHeroScreen = true;
                    hasChairObsessionThread = true;
                }
            }
            else if (hasAmbient && !voidActive && state.MadnessLevel01 > 0.04f)
            {
                float mad = Mathf.Clamp01(state.MadnessLevel01);
                float breath = 0.62f + 0.38f * Mathf.Sin(pulseClock * Mathf.Lerp(1.8f, 4.2f, mad));
                if (state.GlassesOffActive)
                    ApplyVignette(ref targetVignette, ref targetTunnel, (0.06f + 0.14f * mad) * breath, 0f, new Color(0.64f, 0.02f, 0.08f, 1f));
                else if (mad >= 0.55f)
                    targetTunnel = Mathf.Max(targetTunnel, 0.05f + 0.09f * ((mad - 0.55f) / 0.45f) * breath);
            }

            float targetCornerFracture = 0f;
            float targetGlassesRim = 0f;
            float liveDread = 0f;
            bool subliminalEligible = false;
            if (voidActive)
            {
                float vFrac = Mathf.Clamp01(voidState.VisionFraction01);
                float strain = 1f - vFrac;
                float dread = voidState.StrashilkaPhase == VoidStrashilkaPhase.Jumpscare
                    ? 1f
                    : (voidState.StrashilkaPhase == VoidStrashilkaPhase.Stalking ? voidState.StrashilkaStareProgress01 : 0f);
                float phNear = Mathf.Clamp01(voidPhantomProximity01);
                float phPulse = phNear > 0.04f ? (0.62f + 0.38f * Mathf.Sin(pulseClock * Mathf.Lerp(6.5f, 14.0f, phNear))) * phNear : 0f;
                bool trialRunning = !voidState.Escaped && !voidState.Failed;
                if (!voidState.RevealTrail)
                {
                    targetTunnel = Mathf.Max(targetTunnel, (voidState.IsCrouching ? 0.52f : 0.44f) + 0.22f * dread + 0.20f * phNear);
                    targetVignette = Mathf.Max(targetVignette, 0.08f + 0.38f * dread + 0.36f * phPulse);
                    vignetteColor = (dread > 0.08f || phNear > 0.08f) ? new Color(0.88f, 0.04f, 0.14f, 1f) : new Color(0.10f, 0.08f, 0.16f, 1f);
                    if (trialRunning) targetGlassesRim = 1f;
                }
                else
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(pulseClock * Mathf.Lerp(3.2f, 9.5f, Mathf.Max(strain, dread)));
                    targetTunnel = Mathf.Max(targetTunnel, (voidState.IsCrouching ? 0.24f : 0.16f) + 0.26f * strain + 0.24f * dread + 0.20f * phNear);
                    targetVignette = Mathf.Max(targetVignette, (0.12f + 0.38f * strain + 0.36f * dread) * pulse + 0.34f * phPulse);
                    vignetteColor = new Color(0.84f, 0.04f, 0.15f, 1f);
                }

                if (trialRunning)
                {
                    float visCrack = vFrac < 0.50f ? Mathf.Clamp01((0.50f - vFrac) / 0.50f) : 0f;
                    float phCrack = phNear > 0.20f ? Mathf.Clamp01((phNear - 0.20f) / 0.80f) : 0f;
                    float stCrack = voidState.StrashilkaPhase == VoidStrashilkaPhase.Stalking ? Mathf.Max(0.38f, dread) : dread;
                    targetCornerFracture = Mathf.Max(visCrack, Mathf.Max(phCrack, stCrack));
                }
                voidKeyEdgeGlow = Mathf.MoveTowards(voidKeyEdgeGlow, voidState.KeyCollected ? 1f : 0f, dt * 2.2f);
                liveDread = Mathf.Max(Mathf.Max(strain * (voidState.RevealTrail ? 1f : 0.45f), dread), phNear * 0.65f);
                // Keep Tsukihime subliminal kanji flashes rare and earned (only critical vision or active Strashilka, never passing phantoms).
                subliminalEligible = trialRunning && (vFrac < 0.25f || voidState.StrashilkaPhase != VoidStrashilkaPhase.Inactive);
            }
            else
            {
                voidKeyEdgeGlow = Mathf.MoveTowards(voidKeyEdgeGlow, 0f, dt * 3.0f);
                float mad = hasAmbient ? Mathf.Clamp01(state.MadnessLevel01) : 0f;
                if ((hasAmbient || active) && state.MadnessLevel01 >= 0.44f)
                    targetCornerFracture = Mathf.Lerp(0.18f, 0.82f, Mathf.Clamp01((state.MadnessLevel01 - 0.44f) / 0.56f));
                // Whisper-subtle spectacle-frame rim while glasses are ON at 60+ Fuyuki madness (vanishes cleanly when D opens Eyes),
                // or briefly during crisp Satsujinki awakening fracture procs.
                if (hasAmbient && !state.GlassesOffActive && mad >= 0.20f && !state.MansionFlashbackActive)
                    targetGlassesRim = Mathf.Lerp(0.28f, 0.68f, Mathf.Clamp01((mad - 0.20f) / 0.80f));
                else if (active && state.SnapAtmosphere && state.MadnessLevel01 >= 0.22f)
                    targetGlassesRim = Mathf.Lerp(0.24f, 0.58f, Mathf.Clamp01((state.MadnessLevel01 - 0.22f) / 0.78f));
                float actStrain = active ? Mathf.Max(state.ChairStrain01, Mathf.Max(state.ParanoiaStrain01, Mathf.Max(state.HeartbeatIntensity01, state.SilhouetteBlend01))) : 0f;
                liveDread = Mathf.Max(mad, actStrain);
                subliminalEligible = hasAmbient && mad >= 0.75f;
            }

            if (state.SnapAtmosphere)
            {
                vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, targetVignette, dt * 18.0f);
                tunnelDarkness = Mathf.MoveTowards(tunnelDarkness, targetTunnel, dt * 18.0f);
                deathLinesIntensity = Mathf.MoveTowards(deathLinesIntensity, targetDeathLines, dt * 18.0f);
                cornerFractureIntensity = Mathf.MoveTowards(cornerFractureIntensity, targetCornerFracture, dt * 18.0f);
                voidGlassesRimAlpha = Mathf.MoveTowards(voidGlassesRimAlpha, targetGlassesRim, dt * 18.0f);
            }
            else
            {
                vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, targetVignette, dt * 4.2f);
                tunnelDarkness = Mathf.MoveTowards(tunnelDarkness, targetTunnel, dt * 3.8f);
                deathLinesIntensity = Mathf.MoveTowards(deathLinesIntensity, targetDeathLines, dt * 5.0f);
                cornerFractureIntensity = Mathf.MoveTowards(cornerFractureIntensity, targetCornerFracture, dt * 3.2f);
                voidGlassesRimAlpha = Mathf.MoveTowards(voidGlassesRimAlpha, targetGlassesRim, dt * 5.2f);
            }

            // 2. Field QTE reticle.
            UpdateFieldQte(in state, active);

            // 3. Tsukihime ocular Mystic Eyes gauge & fragmented memory whispers during Round 8 Void Trial,
            //    or Schizophrenia Tsukihime whispers & minimalist razor progress slit outside Void Trial.
            if (voidActive)
            {
                if (schizoDock.style.display != DisplayStyle.None)
                    schizoDock.style.display = DisplayStyle.None;
                UpdateVoidHorrorHud(in voidState, dt);
            }
            else
            {
                if (wasVoidTrialActive || voidEyeDock.style.display != DisplayStyle.None)
                {
                    ResetVoidTrialState();
                    ClearWhisperStage();
                    ClearSubliminalKanji();
                }
                UpdateSchizoHudAndWhispers(in state, active, hasAmbient);
            }

            // 4. Unified Tsukihime whisper stage + subliminal peripheral kanji flicker.
            UpdateWhisperStage(dt, liveDread);
            UpdateSubliminalKanji(dt, subliminalEligible, liveDread);

            // 5. Repaint fullscreen atmosphere/whisper/Death-Line canvas after all state updates.
            bool hasFx = vignetteAlpha > 0.004f || tunnelDarkness > 0.004f || deathLinesIntensity > 0.01f
                || voidKeyEdgeGlow > 0.004f || voidMemoryAlpha > 0.004f
                || cornerFractureIntensity > 0.004f || voidGlassesRimAlpha > 0.004f
                || hasBlackoutLampGuide
                || slashFlashRemaining > 0f || shockwaveRemaining > 0f;
            if (hasFx || fxCanvasDirty)
            {
                fxCanvas.MarkDirtyRepaint();
                fxCanvasDirty = hasFx;
            }
        }

        float Pulse(float speed, float floor) => floor + (1f - floor) * Mathf.Sin(pulseClock * speed);

        void ApplyVignette(ref float vig, ref float tun, float vigAdd, float tunAdd, Color col)
        {
            if (vigAdd > 0f) vig = Mathf.Max(vig, vigAdd);
            if (tunAdd > 0f) tun = Mathf.Max(tun, tunAdd);
            vignetteColor = col;
        }

        static bool TryProjectToScreenNormDir(Vec2 simPos, float yOff, out Vector2 screenNorm)
        {
            var cam = HudChrome.MainCamera;
            if (cam != null)
            {
                var vp = cam.WorldToViewportPoint(WorldScale.ToWorld(simPos) + Vector3.up * yOff);
                if (vp.z < 0f)
                {
                    // Mirror behind-camera coordinates so edge arrow still points cleanly toward the offscreen target!
                    vp.x = 1f - vp.x;
                    vp.y = 1f - vp.y;
                }
                screenNorm = new Vector2(vp.x, 1f - vp.y);
                return true;
            }
            screenNorm = default;
            return false;
        }

        static bool TryProjectToScreenNorm(Vec2 simPos, float yOff, bool clampBounds, out Vector2 screenNorm)
        {
            var cam = HudChrome.MainCamera;
            if (cam != null)
            {
                var vp = cam.WorldToViewportPoint(WorldScale.ToWorld(simPos) + Vector3.up * yOff);
                if (vp.z > 0.1f && (!clampBounds || (vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f)))
                {
                    screenNorm = new Vector2(vp.x, 1f - vp.y);
                    return true;
                }
            }
            screenNorm = default;
            return false;
        }

        void UpdateSchizoHudAndWhispers(in LocalIllusionState state, bool active, bool hasAmbient)
        {
            if (hasAmbient)
            {
                int tier = state.MadnessLevel01 >= 0.80f ? 2 : (state.MadnessLevel01 >= 0.60f ? 1 : 0);
                if (!wasSchizoAmbient)
                {
                    wasSchizoAmbient = true;
                    TriggerHorrorSlashWhisper("«...Этот шум в голове... Кто сейчас смотрит моими глазами?..»", new Color(1.00f, 0.78f, 0.84f, 1f), 4.2f, 3, 0.28f);
                }
                else if (lastSchizoMadnessTier >= 0 && tier > lastSchizoMadnessTier)
                {
                    if (tier == 1)
                        TriggerHorrorSlashWhisper("«...Линии... они проступают даже сквозь очки...»", new Color(1.00f, 0.64f, 0.72f, 1f), 3.8f, 5, 0.24f);
                    else
                        TriggerHorrorSlashWhisper("«...На грани. Ещё шаг — и я перестану быть Тоно...»", new Color(1.00f, 0.36f, 0.44f, 1f), 4.0f, 6, 0.32f);
                }
                lastSchizoMadnessTier = tier;
            }
            else
            {
                wasSchizoAmbient = false;
                lastSchizoMadnessTier = -1;
            }

            bool chairsNow = active && state.ReplacePropsWithChairs;
            if (chairsNow)
            {
                if (!wasChairsActive)
                {
                    wasChairsActive = true;
                    lastChairsStacks = state.ChairsStacksGained;
                    ShowVoidMemoryWhisper("«...Стул? Почему здесь везде стулья?..»", new Color(0.98f, 0.80f, 0.84f, 1f), 3.2f, kanjiCell: 2);
                }
                else if (state.ChairsStacksGained > lastChairsStacks)
                {
                    int stacks = state.ChairsStacksGained;
                    if (stacks >= state.ChairsStacksMax && state.ChairsStacksMax > 0)
                        TriggerHorrorSlashWhisper("«...Разрезать. Семнадцать кусков...»", new Color(1.00f, 0.26f, 0.34f, 1f), 2.8f, 1, 0.32f);
                    else if (stacks == 7)
                        ShowVoidMemoryWhisper("«Этот стул. Этот стул. Этот стул. Этот стул.»", new Color(0.99f, 0.42f, 0.48f, 1f), 3.0f, kanjiCell: 6);
                    else if (stacks == 4)
                        ShowVoidMemoryWhisper("«...Этот стул. Этот стул. Уберите его...»", new Color(0.99f, 0.60f, 0.66f, 1f), 2.8f, kanjiCell: 6);
                    else if (stacks == 1)
                        ShowVoidMemoryWhisper("«...Этот стул режет глаза...»", new Color(0.99f, 0.74f, 0.78f, 1f), 2.6f, kanjiCell: 1);
                    lastChairsStacks = stacks;
                }
            }
            else
            {
                wasChairsActive = false;
                lastChairsStacks = -1;
            }

            bool roundFlipped = state.CameraOrbitYawDegrees >= 90f;
            if (roundFlipped && !wasRoundCameraFlipped)
            {
                ShowVoidMemoryWhisper("«...Подожди... Почему город смотрит в другую сторону?.. Всё перевёрнуто...»", new Color(0.92f, 0.74f, 0.96f, 1f), 4.0f, kanjiCell: 7);
                GameHud.TriggerScreenFlash(new Color(0.46f, 0.08f, 0.68f, 0.26f), new Color(0.08f, 0.01f, 0.14f, 0f), 0.30f);
            }
            wasRoundCameraFlipped = roundFlipped;

            var hint = active ? state.Hint : LocalIllusionHint.None;
            if (hint != lastSchizoHint)
            {
                (string wText, Color wCol, float wDur, int wCell) = hint switch
                {
                    LocalIllusionHint.HeartbeatCalm when lastSchizoHint != LocalIllusionHint.HeartbeatCalming => ("«...Не двигайся... Дыши. Успокой сердце...»", new Color(0.96f, 0.76f, 0.80f, 1f), 3.2f, 4),
                    LocalIllusionHint.AllyParanoia => ("«...Нет. Это не враг. Отойди от него...»", new Color(1.00f, 0.56f, 0.62f, 1f), 3.2f, 6),
                    LocalIllusionHint.SkillObsession => ("«...Рука сама тянется к ножу... Не нажимай...»", new Color(1.00f, 0.72f, 0.52f, 1f), 3.2f, 1),
                    LocalIllusionHint.MirrorControls => ("«...Лево и право перепутались... Всё отражено...»", new Color(0.88f, 0.66f, 1.00f, 1f), 3.2f, 3),
                    LocalIllusionHint.SilhouetteGaze when lastSchizoHint != LocalIllusionHint.SilhouetteGazeSafe => ("«...У них нет лиц... Только тени... Отведи взгляд...»", new Color(1.00f, 0.52f, 0.58f, 1f), 3.4f, 5),
                    LocalIllusionHint.MansionFlashback => ("«...Я снова в особняке Тоно?.. Нет — это не по-настоящему...»", new Color(0.84f, 0.78f, 0.96f, 1f), 3.6f, 2),
                    LocalIllusionHint.BloodEclipse => ("«...Город погас... Кто там бегает в темноте?.. Не дёргайся...»", new Color(0.96f, 0.42f, 0.48f, 1f), 3.5f, 0),
                    LocalIllusionHint.AnemiaAttack => ("«...Опять анемия... Всё плывёт... Сними очки на миг или перетерпи...»", new Color(0.76f, 0.84f, 0.96f, 1f), 3.6f, 5),
                    LocalIllusionHint.AnemiaPutGlassesOn => ("«...Слишком много линий... Голова раскалывается... Надень очки...»", new Color(0.76f, 0.84f, 0.96f, 1f), 3.6f, 5),
                    LocalIllusionHint.StreetBlackout => ("«...Фонари гаснут один за другим... К последнему свету — или сними очки...»", new Color(1.00f, 0.84f, 0.48f, 1f), 3.8f, 0),
                    _ => (null, Color.white, 0f, -1),
                };
                if (wText != null)
                    ShowVoidMemoryWhisper(wText, wCol, wDur, wCell);
                if ((hint == LocalIllusionHint.AnemiaAttack || hint == LocalIllusionHint.AnemiaPutGlassesOn) && Application.isPlaying)
                    hudClockGlitchUntil = Mathf.Max(hudClockGlitchUntil, Time.unscaledTime + 0.30f);
                lastSchizoHint = hint;
            }
            if (pendingSubliminalWord != null)
            {
                string word = pendingSubliminalWord;
                pendingSubliminalWord = null;
                subliminalCooldown = 0f;
                if (voidMemoryTimer <= 0.15f)
                    ShowVoidMemoryWhisper($"«...{word}...»", new Color(1.00f, 0.24f, 0.32f, 1f), 0.75f, kanjiCell: pendingSubliminalCell);
            }

            // Minimalist diegetic progress slit / Chairs crystalline diamond pips above skill bar.
            // FakeGank (deceptive enemy illusion) and PhantomNanaya (uses dedicated floating QTE ring/judge banner) skip the bottom slit.
            bool showDock = active
                && hint != LocalIllusionHint.None
                && hint != LocalIllusionHint.FakeGank
                && hint != LocalIllusionHint.PhantomNanaya
                && !state.FieldQteActive;
            if (!showDock)
            {
                if (schizoDock.style.display != DisplayStyle.None)
                    schizoDock.style.display = DisplayStyle.None;
                return;
            }

            if (schizoDock.style.display != DisplayStyle.Flex)
                schizoDock.style.display = DisplayStyle.Flex;

            if (hint == LocalIllusionHint.Chairs)
            {
                bool nearDanger = state.ChairStrain01 > 0.14f;
                string cap = nearDanger
                    ? $"— ОТОЙДИ ОТ СТУЛА · {state.ChairsStacksGained}/{state.ChairsStacksMax} —"
                    : $"— ЭТОТ СТУЛ · {state.ChairsStacksGained}/{state.ChairsStacksMax} —";
                if (!string.Equals(shownSchizoCaption, cap, StringComparison.Ordinal))
                {
                    shownSchizoCaption = cap;
                    schizoDockCaption.text = cap;
                }
                float pulse = nearDanger ? (0.72f + 0.28f * Mathf.Sin(pulseClock * 11f)) : 0.88f;
                schizoDockCaption.style.color = nearDanger
                    ? new Color(1.00f, 0.28f, 0.36f, pulse)
                    : new Color(0.96f, 0.68f, 0.74f, pulse);
                schizoCanvas.style.display = DisplayStyle.None;
                schizoPipRow.style.display = DisplayStyle.Flex;

                int gained = Mathf.Clamp(state.ChairsStacksGained, 0, SchizoPipCount);
                int maxPips = Mathf.Clamp(state.ChairsStacksMax > 0 ? state.ChairsStacksMax : SchizoPipCount, 1, SchizoPipCount);
                for (int i = 0; i < SchizoPipCount; i++)
                {
                    var pip = schizoPips[i];
                    pip.style.display = i < maxPips ? DisplayStyle.Flex : DisplayStyle.None;
                    if (i < gained)
                        SetPipColors(pip, new Color(0.96f, 0.14f, 0.24f, 0.96f), new Color(1.00f, 0.74f, 0.78f, 0.90f));
                    else if (i == gained && nearDanger)
                    {
                        float p = 0.40f + 0.42f * Mathf.Sin(pulseClock * 12f);
                        SetPipColors(pip, new Color(1.00f, 0.30f, 0.38f, p), new Color(1.00f, 0.62f, 0.68f, Mathf.Clamp01(p + 0.2f)));
                    }
                    else
                        SetPipColors(pip, new Color(0.10f, 0.03f, 0.05f, 0.56f), new Color(0.68f, 0.18f, 0.26f, 0.30f));
                }
                return;
            }

            schizoCanvas.style.display = DisplayStyle.Flex;
            schizoPipRow.style.display = DisplayStyle.None;
            float baseFill = Mathf.Clamp01(state.HintProgress01);
            (string caption, Color capCol, Color fillCol, float fill01, float dangerPulse) = hint switch
            {
                LocalIllusionHint.HeartbeatCalming => ("— УСПОКОЕНИЕ —", WinCyan, WinCyan, baseFill, 0.10f),
                LocalIllusionHint.HeartbeatCalm => ("— СТОЙ НА МЕСТЕ —", CrimsonSoft, CrimsonAccent, baseFill, 0.85f),
                LocalIllusionHint.AllyParanoia => ("— ОТОЙДИ ОТ СОЮЗНИКА —", CrimsonSoft, CrimsonAccent, baseFill, 0.90f),
                LocalIllusionHint.SkillObsession => state.SkillPressGraceActive
                    ? ("— УБЕРИ РУКИ СО СКИЛЛОВ И ПРЕДМЕТОВ —", new Color(1.00f, 0.80f, 0.48f, 1f), new Color(0.96f, 0.58f, 0.20f, 1f), 1f, 0.55f)
                    : ("— НЕ НАЖИМАЙ СКИЛЛЫ И ПРЕДМЕТЫ —", CrimsonAccent, CrimsonAccent, baseFill, 0.95f),
                LocalIllusionHint.MirrorControls => state.MirrorMoveWarnActive
                    ? ("— ПЕРЕВОРОТ УПРАВЛЕНИЯ —", new Color(0.90f, 0.68f, 1.00f, 1f), new Color(0.66f, 0.28f, 0.94f, 1f), 1f, 0.60f)
                    : ("— ИНВЕРСИЯ УПРАВЛЕНИЯ —", new Color(0.90f, 0.68f, 1.00f, 1f), new Color(0.92f, 0.20f, 0.70f, 1f), baseFill, 0.60f),
                LocalIllusionHint.SilhouetteGaze => ("— ОТВЕДИ КАМЕРУ ОТ СИЛУЭТОВ —", CrimsonSoft, CrimsonAccent, baseFill, 0.92f),
                LocalIllusionHint.SilhouetteGazeSafe => ("— УДЕРЖИВАЙ КАМЕРУ ВДАЛИ —", WinCyan, WinCyan, baseFill, 0.15f),
                LocalIllusionHint.MansionFlashback => ("— ВСПОЛОХ ПОМЕСТЬЯ —", new Color(0.88f, 0.80f, 0.98f, 1f), new Color(0.62f, 0.28f, 0.80f, 1f), baseFill, 0.45f),
                LocalIllusionHint.BloodEclipse => ("— КРОВАВОЕ ЗАТМЕНИЕ —", new Color(1.00f, 0.44f, 0.50f, 1f), new Color(0.86f, 0.08f, 0.16f, 1f), baseFill, 0.85f),
                LocalIllusionHint.AnemiaAttack => ("— АНЕМИЯ · СНИМИ ОЧКИ (F) —", new Color(0.78f, 0.88f, 1.00f, 1f), new Color(0.42f, 0.62f, 0.92f, 1f), baseFill, 0.62f),
                LocalIllusionHint.AnemiaPutGlassesOn => ("— АНЕМИЯ · НАДЕНЬ ОЧКИ (F) —", new Color(0.78f, 0.88f, 1.00f, 1f), new Color(0.42f, 0.62f, 0.92f, 1f), baseFill, 0.62f),
                LocalIllusionHint.StreetBlackout => baseFill > 0.05f
                    ? ("— ПОД ПОСЛЕДНИМ ФОНАРЁМ —", WinCyan, WinCyan, baseFill, 0.18f)
                    : ("— К ПОСЛЕДНЕМУ ФОНАРЮ · ИЛИ F —", new Color(1.00f, 0.84f, 0.46f, 1f), new Color(0.96f, 0.72f, 0.24f, 1f), baseFill, 0.78f),
                _ => ("", CrimsonSoft, CrimsonAccent, baseFill, 0.35f),
            };

            if (!string.Equals(shownSchizoCaption, caption, StringComparison.Ordinal))
            {
                shownSchizoCaption = caption;
                schizoDockCaption.text = caption;
            }
            schizoDockCaption.style.color = capCol;
            schizoFill01 = fill01;
            schizoFillColor = fillCol;
            schizoDangerPulse = dangerPulse;
            schizoCanvas.MarkDirtyRepaint();
        }

        void UpdateFieldQte(in LocalIllusionState state, bool active)
        {
            if (active && state.FieldQteJudgeSeq != lastJudgeSeq)
            {
                lastJudgeSeq = state.FieldQteJudgeSeq;
                if (state.FieldQteLastJudge != QteJudge.None)
                {
                    judgeFlashRemaining = 0.68f;
                    bool win = state.FieldQteLastJudge == QteJudge.Perfect || state.FieldQteLastJudge == QteJudge.Good;
                    // Let real 3D strike VFX own FAIL impacts cleanly without a crude 2D line painted over the models.
                    slashFlashRemaining = win ? 0.22f : 0f;
                    slashFlashIsWin = win;
                    shockwaveRemaining = 0.42f;
                    shockwaveIsWin = win;
                    qteJudgeLabel.text = win
                        ? "ОТРАЖЕНО!"
                        : (state.FieldQteLastJudge == QteJudge.WrongKey ? "ОШИБКА!" : "ПРОБИТ!");
                    qteJudgeLabel.style.color = win ? WinCyan : CrimsonAccent;
                    qteJudgeLabel.style.display = DisplayStyle.Flex;
                }
            }

            bool showRing = active && state.FieldQteActive && state.FieldQteProgress < 0.999f;
            bool showAnchor = showRing || judgeFlashRemaining > 0f;
            if (!showAnchor)
            {
                if (qteAnchor.style.display != DisplayStyle.None)
                    qteAnchor.style.display = DisplayStyle.None;
                qteRingVisible = false;
                return;
            }

            if (qteAnchor.style.display != DisplayStyle.Flex)
                qteAnchor.style.display = DisplayStyle.Flex;

            Vector2 screenPct = new Vector2(50f, 30f);
            if (active && state.FieldQteHasWorldAnchor)
            {
                var cam = HudChrome.MainCamera;
                if (cam != null)
                {
                    var wPos = WorldScale.ToWorld(state.FieldQteWorldAnchor) + Vector3.up * 1.05f;
                    var vp = cam.WorldToViewportPoint(wPos);
                    if (vp.z > 0.1f)
                    {
                        // Float cleanly ABOVE the 3D duel standoff so both silhouettes stay 100% unobstructed.
                        screenPct.x = Mathf.Clamp(vp.x * 100f, 24f, 76f);
                        screenPct.y = Mathf.Clamp((1f - vp.y) * 100f - 14f, 20f, 44f);
                    }
                }
            }
            shockwaveCenter = new Vector2(screenPct.x * 0.01f, screenPct.y * 0.01f);
            qteAnchor.style.left = Length.Percent(screenPct.x);
            qteAnchor.style.top = Length.Percent(screenPct.y);

            qteRingVisible = showRing;
            qteProgress = showRing ? state.FieldQteProgress : 1f;
            qteSweetSpot = state.FieldQteSweetSpot;
            qteRingCanvas.MarkDirtyRepaint();

            if (showRing)
            {
                string keyLabel = FormatQteKeyLabel(state.FieldQteExpectedKey);
                if (!string.Equals(shownKeyText, keyLabel, StringComparison.Ordinal))
                {
                    shownKeyText = keyLabel;
                    qteKeyLabel.text = keyLabel;
                    qteKeyLabel.style.fontSize = keyLabel.Length <= 1 ? 26f : (keyLabel.Length <= 3 ? 18f : 13f);
                }

                bool inSweet = Mathf.Abs(qteProgress - qteSweetSpot) <= 0.14f;
                bool late = qteProgress > qteSweetSpot + 0.16f;
                qteKeyLabel.style.color = inSweet
                    ? RingPerfectFlare
                    : (late ? CrimsonSoft : Color.white);
                float keyScale = inSweet ? (1.07f + 0.04f * Mathf.Sin(pulseClock * 22f)) : 1.0f;
                qteKeyLabel.style.scale = new Scale(new Vector3(keyScale, keyScale, 1f));
                qteKeyLabel.style.display = DisplayStyle.Flex;

                qteCaptionLabel.text = "ПАРИРУЙ!";
                qteCaptionLabel.style.color = CrimsonSoft;
                qteCaptionLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                qteKeyLabel.style.display = DisplayStyle.None;
                qteCaptionLabel.style.display = DisplayStyle.None;
            }

            if (judgeFlashRemaining <= 0f && qteJudgeLabel.style.display != DisplayStyle.None)
                qteJudgeLabel.style.display = DisplayStyle.None;
        }

        static float ComputeWhisperSeverity(Color col)
        {
            bool redDominant = col.r > col.g + 0.10f && col.r > col.b + 0.04f;
            if (redDominant)
            {
                float redness = Mathf.Clamp01((col.r - col.g) / 0.68f);
                return col.g < 0.58f
                    ? Mathf.Lerp(0.68f, 1.00f, redness)
                    : Mathf.Lerp(0.30f, 0.62f, redness);
            }
            if (col.b > col.g + 0.10f && col.r > 0.75f)
                return 0.45f; // violet disorientation madness
            return 0f; // calm cyan/silver/gold memory
        }

        static int StableTextHash(string text)
        {
            unchecked
            {
                int h = 23;
                if (text != null)
                {
                    for (int i = 0; i < text.Length; i++)
                        h = h * 31 + text[i];
                }
                return h & 0x7FFFFFFF;
            }
        }

        static int SelectKanjiCell(string text, Color col, int explicitCell)
        {
            if (explicitCell >= 0)
                return explicitCell % KanjiCellCount;
            int hash = StableTextHash(text);
            float sev = ComputeWhisperSeverity(col);
            if (sev < 0.20f)
            {
                // Calm ice-cyan / gold memory -> ここは夢 (7) or お前の家ではない (2).
                return (hash & 1) == 0 ? 7 : 2;
            }
            // Horror / crimson madness -> cells 0..6 deterministically from text hash.
            return hash % 7;
        }

        void TriggerHorrorSlashWhisper(string text, Color col, float duration, int cell, float slashDuration)
        {
            ShowVoidMemoryWhisper(text, col, duration, kanjiCell: cell);
            slashFlashRemaining = slashDuration;
            slashFlashIsWin = false;
        }

        void ShowVoidMemoryWhisper(string text, Color col, float duration = 3.6f, int kanjiCell = -1)
        {
            if (string.IsNullOrEmpty(text)) return;
            int cell = SelectKanjiCell(text, col, kanjiCell);
            voidMemoryBaseColor = new Color(col.r, col.g, col.b, 1f);
            voidMemorySeverity = ComputeWhisperSeverity(col);
            voidMemoryDuration = Mathf.Max(0.35f, duration);
            voidMemoryTimer = voidMemoryDuration;
            voidMemoryElapsed = voidMemoryAlpha = 0f;
            voidMemorySeed++;
            voidMemoryTwoLine = text.Length > 44;
            voidMemoryHalfSpan = Mathf.Clamp(text.Length * 6.5f + 46f, 204f, 346f);

            // Asymmetric off-center calligraphy pillar framing left or right of prose (+-195 px, tilted -6..+6 deg).
            voidMemoryCalligraphySide = (voidMemorySeed & 1) == 0 ? -1 : 1;
            voidMemoryKanjiBaseX = voidMemoryCalligraphySide * Mathf.Lerp(182f, 212f, Hash01(voidMemorySeed * 53 + cell * 19));
            voidMemoryKanjiBaseTilt = voidMemoryCalligraphySide * Mathf.Lerp(voidMemorySeverity >= 0.40f ? 3.2f : 2.0f, 6.0f, Hash01(voidMemorySeed * 97 + cell * 31));

            voidMemoryLabel.text = voidMemoryGhostLabel.text = text;
            voidMemoryLabel.style.display = voidMemoryGhostLabel.style.display = DisplayStyle.Flex;

            voidMemoryEchoLabel.text = KanjiEchoLabels[cell];
            voidMemoryEchoLabel.style.top = voidMemoryTwoLine ? 204f : 192f;
            voidMemoryEchoLabel.style.translate = new Translate(-voidMemoryCalligraphySide * 22f, 0f);
            voidMemoryEchoLabel.style.display = DisplayStyle.Flex;

            var sp = GetKanjiSprite(cell);
            if (sp != null && shownWhisperKanjiCell != cell)
            {
                shownWhisperKanjiCell = cell;
                voidMemoryKanjiEl.style.backgroundImage = new StyleBackground(sp);
            }
            voidMemoryKanjiEl.style.display = sp != null ? DisplayStyle.Flex : DisplayStyle.None;

            ConfigureMadnessEchoFragments();
        }

        void ConfigureMadnessEchoFragments()
        {
            // Keep peripheral echoes crisp and uncrowded in Void (at most 1 subtle echo only at peak horror severity).
            madnessEchoActiveCount = wasVoidTrialActive
                ? (voidMemorySeverity >= 0.78f ? 1 : 0)
                : (voidMemorySeverity >= 0.72f ? 3 : (voidMemorySeverity >= 0.45f ? 2 : 0));
            int motifBase = (voidMemorySeed * 3 + 1) % MadnessEchoMotifs.Length;
            for (int i = 0; i < MadnessEchoCount; i++)
            {
                var lbl = madnessEchoLabels[i];
                if (i >= madnessEchoActiveCount)
                {
                    lbl.style.display = DisplayStyle.None;
                    continue;
                }

                lbl.text = MadnessEchoMotifs[(motifBase + i * 2) % MadnessEchoMotifs.Length];
                bool onLeft = i == 0 || (i == 2 && (voidMemorySeed & 1) == 0);
                float marginPct = Mathf.Lerp(2.4f, 6.8f, Hash01(voidMemorySeed * 43 + i * 29));
                // Keep peripheral echoes strictly in collision-free mid-flank corridors:
                // Left: below Training Dummy panel (>255 px) & above Minimap (<420 px).
                // Right: below Top-Right buttons (>145 px) & above Grail/Talents (<370 px).
                float topPx = onLeft
                    ? (i == 0
                        ? Mathf.Lerp(262f, 325f, Hash01(voidMemorySeed * 31 + 7))
                        : Mathf.Lerp(345f, 415f, Hash01(voidMemorySeed * 79 + 19)))
                    : (i == 1
                        ? Mathf.Lerp(155f, 235f, Hash01(voidMemorySeed * 61 + 13))
                        : Mathf.Lerp(260f, 345f, Hash01(voidMemorySeed * 83 + 23)));

                lbl.style.left = onLeft ? new StyleLength(Length.Percent(marginPct)) : StyleKeyword.Auto;
                lbl.style.right = onLeft ? StyleKeyword.Auto : new StyleLength(Length.Percent(marginPct));
                lbl.style.unityTextAlign = onLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                lbl.style.top = topPx;
                lbl.style.fontSize = i == 0 ? 13f : (i == 1 ? 12f : (onLeft ? 11f : 14f));
                float tiltRaw = Mathf.Lerp(-7.0f, 6.0f, Hash01(voidMemorySeed * 71 + i * 37));
                madnessEchoTilt[i] = Mathf.Abs(tiltRaw) < 2.2f ? (tiltRaw < 0f ? -2.8f : 2.8f) : tiltRaw;
                madnessEchoDriftX[i] = (onLeft ? 1f : -1f) * Mathf.Lerp(4f, 10f, Hash01(voidMemorySeed * 89 + i * 11));
                madnessEchoDelay[i] = 0.14f + i * 0.17f;
                madnessEchoPeakAlpha[i] = Mathf.Lerp(0.22f, 0.42f, Mathf.Clamp01(voidMemorySeverity * 0.72f + Hash01(voidMemorySeed * 59 + i * 17) * 0.28f));

                lbl.style.rotate = new Rotate(Angle.Degrees(madnessEchoTilt[i]));
                lbl.style.color = new Color(0.96f, 0.42f, 0.50f, 0f);
                lbl.style.display = DisplayStyle.Flex;
            }
        }

        void ClearWhisperStage()
        {
            voidMemoryTimer = voidMemoryAlpha = voidMemoryElapsed = 0f;
            madnessEchoActiveCount = 0;
            voidMemoryLabel.style.display = voidMemoryGhostLabel.style.display = DisplayStyle.None;
            voidMemoryKanjiEl.style.display = voidMemoryEchoLabel.style.display = DisplayStyle.None;
            for (int i = 0; i < MadnessEchoCount; i++)
                madnessEchoLabels[i].style.display = DisplayStyle.None;
        }

        void ClearSubliminalKanji()
        {
            subliminalTimer = 0f;
            subliminalKanjiEl.style.display = DisplayStyle.None;
        }

        void UpdateWhisperStage(float dt, float liveDread)
        {
            if (voidWhisperCooldown > 0f)
                voidWhisperCooldown = Mathf.Max(0f, voidWhisperCooldown - dt);

            if (pendingVoidWhisperText != null)
            {
                bool allow = !wasVoidTrialActive || pendingVoidWhisperImportant || (voidWhisperCooldown <= 0f && voidMemoryTimer <= 0.15f);
                if (allow)
                {
                    ShowVoidMemoryWhisper(pendingVoidWhisperText, pendingVoidWhisperColor, Mathf.Min(pendingVoidWhisperDuration, wasVoidTrialActive ? 3.2f : pendingVoidWhisperDuration), pendingVoidWhisperKanjiCell);
                    if (wasVoidTrialActive)
                        voidWhisperCooldown = VoidWhisperMinInterval;
                }
                pendingVoidWhisperText = null;
                pendingVoidWhisperKanjiCell = -1;
                pendingVoidWhisperImportant = false;
            }

            if (voidMemoryTimer <= 0f)
            {
                voidMemoryAlpha = 0f;
                return;
            }

            voidMemoryTimer = Mathf.Max(0f, voidMemoryTimer - dt);
            if (voidMemoryTimer <= 0.001f)
            {
                ClearWhisperStage();
                return;
            }

            float elapsed = voidMemoryDuration - voidMemoryTimer;
            voidMemoryElapsed = elapsed;
            float lifeT = Mathf.Clamp01(elapsed / Mathf.Max(0.2f, voidMemoryDuration));
            float fadeIn = Mathf.Clamp01(elapsed / Mathf.Max(0.04f, Mathf.Min(voidMemorySeverity >= 0.60f ? 0.14f : 0.38f, voidMemoryDuration * 0.32f)));
            float fadeOut = Mathf.Clamp01(voidMemoryTimer / Mathf.Max(0.08f, Mathf.Min(0.85f, voidMemoryDuration * 0.45f)));
            float alpha = fadeIn * fadeOut;
            voidMemoryAlpha = alpha;

            float spacing = Mathf.Lerp(2.2f, 3.6f, lifeT);
            voidMemoryLabel.style.letterSpacing = voidMemoryGhostLabel.style.letterSpacing = spacing;

            float madness = Mathf.Clamp01(Mathf.Max(voidMemorySeverity, liveDread * 0.85f));
            bool isHorror = voidMemorySeverity >= 0.30f || liveDread >= 0.55f;

            float entryShock = 0f;
            float shakeX = 0f;
            float shakeY = 0f;
            float scalePop = 1f;
            if (elapsed < 0.26f && voidMemorySeverity >= 0.55f)
            {
                float u = 1f - (elapsed / 0.26f);
                entryShock = u * u * voidMemorySeverity;
                int shockStep = Mathf.FloorToInt(elapsed * 52f) + voidMemorySeed * 17;
                shakeX = (Hash01(shockStep * 37 + 5) - 0.5f) * 18f * entryShock;
                shakeY = (Hash01(shockStep * 61 + 11) - 0.5f) * 6f * entryShock;
                scalePop = 1f + 0.05f * entryShock;
            }

            // Razor-crisp editorial typography: stark bone-white #F7F1F3 on horror, luminous moon-ice #E4F6FF on calm.
            float mainDriftY = Mathf.Lerp(4f, -3f, lifeT);
            Color primaryRgb = isHorror
                ? WhisperBoneWhite
                : (voidMemoryBaseColor.r > 0.90f && voidMemoryBaseColor.g > 0.75f && voidMemoryBaseColor.b < 0.70f)
                    ? Color.Lerp(new Color(0.99f, 0.96f, 0.88f, 1f), voidMemoryBaseColor, 0.30f)
                    : (voidMemoryBaseColor.b > voidMemoryBaseColor.g + 0.10f && voidMemoryBaseColor.r > 0.75f)
                        ? Color.Lerp(WhisperBoneWhite, voidMemoryBaseColor, 0.22f)
                        : WhisperMoonIce;

            var popScale = new Scale(new Vector3(scalePop, scalePop, 1f));
            voidMemoryLabel.style.color = WithAlpha(primaryRgb, alpha * 0.99f);
            voidMemoryLabel.style.translate = new Translate(shakeX, mainDriftY + shakeY);
            voidMemoryLabel.style.scale = popScale;

            // Razor-offset chromatic echo (+2.2 px, +1.0 px, alpha 0.34), spiking (+-7 px) ONLY on entry shock & dread spikes.
            float ghostX = 2.2f;
            float ghostY = 1.0f;
            float ghostAlpha = alpha * 0.34f;
            if (isHorror)
            {
                int step = Mathf.FloorToInt(pulseClock * 20f) + voidMemorySeed * 13;
                bool dreadSpike = Hash01(step * 43 + 7) > Mathf.Lerp(0.93f, 0.79f, madness);
                if (entryShock > 0.05f || dreadSpike)
                {
                    float kick = Mathf.Max(entryShock, dreadSpike ? Mathf.Lerp(0.65f, 1.0f, madness) : 0f);
                    ghostX = (Hash01(step * 29 + 3) < 0.5f ? -1f : 1f) * Mathf.Lerp(4.8f, 7.2f, kick);
                    ghostY = (Hash01(step * 71 + 19) - 0.5f) * 4.0f * kick;
                    ghostAlpha = alpha * Mathf.Lerp(0.42f, 0.56f, kick);
                }
            }
            else
            {
                ghostX = 1.8f + Mathf.Sin(pulseClock * 1.9f + voidMemorySeed) * 0.45f;
                ghostY = 0.85f;
                ghostAlpha = alpha * 0.26f;
            }

            voidMemoryGhostLabel.style.color = isHorror ? new Color(0.94f, 0.08f, 0.18f, ghostAlpha) : new Color(0.48f, 0.86f, 1.00f, ghostAlpha);
            voidMemoryGhostLabel.style.translate = new Translate(shakeX + ghostX, mainDriftY + shakeY + ghostY);
            voidMemoryGhostLabel.style.scale = popScale;
            voidMemoryEchoLabel.style.color = isHorror ? new Color(1.00f, 0.42f, 0.50f, alpha * 0.56f) : WithAlpha(WhisperMoonIce, alpha * 0.44f);

            // Off-center dramatic Japanese calligraphy pillar framing the prose (deep blood-crimson on horror).
            if (voidMemoryKanjiEl.style.display == DisplayStyle.Flex)
            {
                float driftX = voidMemoryKanjiBaseX + Mathf.Sin(pulseClock * 0.82f + voidMemorySeed) * 6f;
                float driftY = Mathf.Cos(pulseClock * 0.62f + voidMemorySeed) * 3.5f - lifeT * 5f;
                float glitchX = 0f;
                float glitchY = 0f;
                float glitchScale = 1f;
                if (isHorror)
                {
                    int gStep = Mathf.FloorToInt(pulseClock * 18f) + voidMemorySeed * 23;
                    if (Hash01(gStep * 59 + 11) > Mathf.Lerp(0.90f, 0.72f, madness) || entryShock > 0.15f)
                    {
                        float gMag = Mathf.Max(madness, entryShock);
                        glitchX = (Hash01(gStep * 17 + 3) - 0.5f) * 18f * gMag;
                        glitchY = (Hash01(gStep * 31 + 9) - 0.5f) * 7f * gMag;
                        glitchScale = 1f + (Hash01(gStep * 83 + 5) - 0.35f) * 0.09f * gMag;
                    }
                }
                voidMemoryKanjiEl.style.translate = new Translate(driftX + glitchX, driftY + glitchY);
                voidMemoryKanjiEl.style.rotate = new Rotate(Angle.Degrees(voidMemoryKanjiBaseTilt + glitchX * 0.08f));
                voidMemoryKanjiEl.style.scale = new Scale(new Vector3(glitchScale, glitchScale, 1f));
                voidMemoryKanjiEl.style.unityBackgroundImageTintColor = isHorror
                    ? new Color(0.92f, 0.10f, 0.16f, Mathf.Clamp01(alpha * Mathf.Lerp(0.34f, 0.52f, madness) + entryShock * 0.10f))
                    : new Color(0.80f, 0.90f, 1.00f, alpha * 0.24f);
            }

            // Animate Tsukihime "This Chair" scattered peripheral madness echo fragments.
            for (int i = 0; i < madnessEchoActiveCount; i++)
            {
                var lbl = madnessEchoLabels[i];
                float localT = Mathf.Clamp01((elapsed - madnessEchoDelay[i]) / 0.34f);
                float ea = madnessEchoPeakAlpha[i] * localT * fadeOut;
                float dx = madnessEchoDriftX[i] * lifeT + Mathf.Sin(pulseClock * (1.2f + i * 0.4f) + voidMemorySeed + i) * 3.5f;
                float dy = -lifeT * (5.5f + i * 2.2f);
                int eStep = Mathf.FloorToInt(pulseClock * 16f) + voidMemorySeed * 19 + i * 31;
                if (Hash01(eStep * 47 + 5) > 0.92f)
                {
                    dx += (Hash01(eStep * 19 + 3) - 0.5f) * 6f;
                    ea *= 1.18f;
                }
                lbl.style.translate = new Translate(dx, dy);
                float echoA = Mathf.Clamp01(ea * 1.25f);
                lbl.style.color = new Color(1.00f, 0.56f, 0.62f, echoA);
                lbl.style.unityTextOutlineColor = new Color(0.14f, 0.01f, 0.04f, echoA * 0.45f);
            }
        }

        void UpdateSubliminalKanji(float dt, bool eligible, float dread01)
        {
            if (subliminalTimer > 0f)
            {
                subliminalTimer = Mathf.Max(0f, subliminalTimer - dt);
                if (subliminalTimer <= 0.001f)
                {
                    ClearSubliminalKanji();
                    return;
                }
                float u = 1f - Mathf.Clamp01(subliminalTimer / subliminalDuration);
                float env = u < 0.16f ? (u / 0.16f) : Mathf.Clamp01((1f - u) / 0.84f);
                float stutter = (u > 0.36f && u < 0.50f) ? 0.35f : 1f;
                int jStep = Mathf.FloorToInt(pulseClock * 36f) + subliminalSeed * 7;
                subliminalKanjiEl.style.translate = new Translate((Hash01(jStep * 23 + 5) - 0.5f) * 8f, (Hash01(jStep * 41 + 9) - 0.5f) * 4f);
                subliminalKanjiEl.style.unityBackgroundImageTintColor = new Color(1.00f, 0.14f, 0.22f, subliminalPeakAlpha * env * stutter);
                return;
            }

            if (!eligible)
            {
                subliminalCooldown = Mathf.Min(subliminalCooldown, wasVoidTrialActive ? 9.0f : 3.6f);
                return;
            }
            subliminalCooldown -= dt;
            if (subliminalCooldown > 0f) return;

            subliminalSeed++;
            float minGap = wasVoidTrialActive ? 11.0f : 4.5f;
            float maxGap = wasVoidTrialActive ? 18.0f : 9.0f;
            subliminalCooldown = Mathf.Lerp(maxGap, minGap, Mathf.Clamp01(dread01 * 0.65f + Hash01(subliminalSeed * 97 + 13) * 0.35f));
            int cell = (int)(Hash01(subliminalSeed * 53 + 7) * 7f) % 7;
            if (cell == subliminalLastCell) cell = (cell + 1) % 7;
            subliminalLastCell = cell;

            var sp = GetKanjiSprite(cell);
            if (sp == null) return;
            if (shownSubliminalKanjiCell != cell)
            {
                shownSubliminalKanjiCell = cell;
                subliminalKanjiEl.style.backgroundImage = new StyleBackground(sp);
            }

            bool leftSide = (subliminalSeed & 1) == 0;
            float leftPct = leftSide ? Mathf.Lerp(5f, 16f, Hash01(subliminalSeed * 31 + 3)) : Mathf.Lerp(68f, 80f, Hash01(subliminalSeed * 37 + 11));
            subliminalTiltDeg = (Hash01(subliminalSeed * 89 + 5) - 0.5f) * 16f;
            subliminalPeakAlpha = Mathf.Lerp(0.18f, 0.34f, Mathf.Clamp01(dread01));
            subliminalTimer = subliminalDuration = 0.24f;

            subliminalKanjiEl.style.left = Length.Percent(leftPct);
            subliminalKanjiEl.style.top = Length.Percent(Mathf.Lerp(22f, 60f, Hash01(subliminalSeed * 67 + 19)));
            subliminalKanjiEl.style.rotate = new Rotate(Angle.Degrees(subliminalTiltDeg));
            subliminalKanjiEl.style.translate = new Translate(0f, 0f);
            subliminalKanjiEl.style.unityBackgroundImageTintColor = new Color(1.00f, 0.14f, 0.22f, subliminalPeakAlpha);
            subliminalKanjiEl.style.display = DisplayStyle.Flex;
        }

        void UpdateVoidHorrorHud(in VoidTrialViewState vs, float dt)
        {
            if (voidEyeDock.style.display != DisplayStyle.Flex)
                voidEyeDock.style.display = DisplayStyle.Flex;

            // Trigger rare, impactful Tsukihime memory whispers on key milestones without flooding the screen.
            if (!wasVoidTrialActive)
            {
                wasVoidTrialActive = true;
                lastVoidShardsCollected = vs.TotalMemoryShards;
                lastVoidKeyCollected = vs.KeyCollected;
                lastVoidExitLockedNotice = false;
                lastVoidStrashilkaPhase = vs.StrashilkaPhase;
                lastVoidMadnessStacks = vs.MadnessStacks;
                voidWhisperCooldown = VoidWhisperMinInterval;
                ShowVoidMemoryWhisper("«...Где я?.. Почему в особняке так темно?..»", new Color(0.78f, 0.84f, 0.92f, 1f), 3.4f, kanjiCell: 7);
            }
            else
            {
                if (vs.TotalMemoryShards > lastVoidShardsCollected)
                {
                    int total = vs.TotalMemoryShards;
                    bool milestoneShard = total == 1 || total == 4 || total == 7 || total >= 10;
                    if (milestoneShard || (voidWhisperCooldown <= 0f && voidMemoryTimer <= 0.15f))
                    {
                        int idx = Mathf.Clamp(total - 1, 0, VoidMemoryFragments.Length - 1);
                        ShowVoidMemoryWhisper(VoidMemoryFragments[idx], new Color(0.76f, 0.94f, 1.00f, 1f), 3.1f, kanjiCell: VoidMemoryFragmentCells[idx]);
                        voidWhisperCooldown = VoidWhisperMinInterval;
                    }
                }
                lastVoidShardsCollected = vs.TotalMemoryShards;

                if (vs.KeyCollected && !lastVoidKeyCollected)
                {
                    ShowVoidMemoryWhisper("«...Ключ от особняка... холодный, как лёд...»", new Color(1.00f, 0.88f, 0.56f, 1f), 3.3f, kanjiCell: 2);
                    voidWhisperCooldown = VoidWhisperMinInterval;
                }
                lastVoidKeyCollected = vs.KeyCollected;

                bool exitLockedNow = vs.ExitLockedNoticeRemaining > 0.05f && !vs.KeyCollected;
                if (exitLockedNow && !lastVoidExitLockedNotice && (voidWhisperCooldown <= 0f || voidMemoryTimer <= 0.15f))
                {
                    ShowVoidMemoryWhisper("«...Заперто. Без ключа отсюда не выбраться...»", new Color(1.00f, 0.42f, 0.48f, 1f), 2.8f, kanjiCell: 2);
                    voidWhisperCooldown = VoidWhisperMinInterval;
                }
                lastVoidExitLockedNotice = exitLockedNow;

                if (vs.StrashilkaPhase != lastVoidStrashilkaPhase)
                {
                    // Let Strashilka stalking stay chillingly silent — whisper only if she actually catches Shiki.
                    if (vs.StrashilkaPhase == VoidStrashilkaPhase.Jumpscare)
                    {
                        ShowVoidMemoryWhisper("«...Очки сбиты... глаза не слушаются...»", new Color(1.00f, 0.24f, 0.30f, 1f), 3.0f, kanjiCell: 5);
                        voidWhisperCooldown = VoidWhisperMinInterval;
                    }
                    lastVoidStrashilkaPhase = vs.StrashilkaPhase;
                }
            }

            if (pendingVoidEyesRejectVisual > 0f)
            {
                voidEyesRejectFlash = Mathf.Max(voidEyesRejectFlash, pendingVoidEyesRejectVisual);
                pendingVoidEyesRejectVisual = 0f;
            }
            if (voidEyesRejectFlash > 0f)
                voidEyesRejectFlash = Mathf.Max(0f, voidEyesRejectFlash - dt);

            // Update Tsukihime Ocular Mystic Eyes gauge state (curved Bezier eye + sweeping wings + stamina slit).
            float visFrac = Mathf.Clamp01(vs.VisionFraction01);
            bool onEyesCooldown = !vs.RevealTrail && vs.EyesCooldownRemaining > 0.05f && vs.EyesCooldownTotal > 0.1f;
            bool lowEyes = visFrac < 0.32f;
            float tremorX = (vs.RevealTrail && lowEyes) ? Mathf.Sin(pulseClock * 42f) * 1.6f : 0f;
            if (voidEyesRejectFlash > 0.001f)
                tremorX += Mathf.Sin(pulseClock * 72f) * 5.2f * (voidEyesRejectFlash / 0.40f);

            eyeVisFrac = visFrac;
            eyeRevealTrail = vs.RevealTrail;
            eyeOnCooldown = onEyesCooldown;
            eyeCooldownProgress = onEyesCooldown ? (1f - Mathf.Clamp01(vs.EyesCooldownRemaining / vs.EyesCooldownTotal)) : 1f;
            eyeTremorX = tremorX;

            float stam01 = Mathf.Clamp01(vs.SprintStamina01);
            eyeShowStamina = !vs.Escaped && !vs.Failed && (vs.IsCrouching || stam01 < 0.99f);
            eyeIsCrouching = vs.IsCrouching;
            eyeStamina01 = stam01;
            voidEyeCanvas.MarkDirtyRepaint();

            // Stark Tsukihime ocular caption (zero-alloc tenth caching while on cooldown).
            string caption;
            if (onEyesCooldown && !vs.Escaped && !vs.Failed)
            {
                int tenth = Mathf.Max(0, Mathf.CeilToInt(vs.EyesCooldownRemaining * 10f - 1e-4f));
                if (tenth != lastCooldownTenth || shownEyeCaption == null)
                {
                    lastCooldownTenth = tenth;
                    caption = $"— ГЛАЗА СОРВАНЫ · {HudFormat.Tenth(vs.EyesCooldownRemaining)} С —";
                }
                else
                    caption = shownEyeCaption;
            }
            else
            {
                lastCooldownTenth = -1;
                caption = vs.Escaped ? "— ВЫХОД ОТКРЫТ —"
                    : vs.Failed ? "— ТЬМА СОМКНУЛАСЬ —"
                    : (vs.RevealTrail && lowEyes) ? "— ЗРЕНИЕ ГАСНЕТ —"
                    : vs.IsCrouching ? "— ТИХИЙ ШАГ —"
                    : !vs.RevealTrail ? "— МИСТИЧЕСКИЕ ГЛАЗА · ЛКМ / F —"
                    : "— МИСТИЧЕСКИЕ ГЛАЗА —";
            }

            if (!string.Equals(shownEyeCaption, caption, StringComparison.Ordinal))
            {
                shownEyeCaption = caption;
                voidEyeCaption.text = caption;
            }
            voidEyeCaption.style.color = onEyesCooldown
                ? Color.Lerp(new Color(0.92f, 0.44f, 0.52f, 0.84f), new Color(1.00f, 0.24f, 0.32f, 1f), Mathf.Clamp01(voidEyesRejectFlash / 0.40f))
                : (vs.RevealTrail && lowEyes)
                    ? new Color(1.00f, 0.30f, 0.40f, 0.80f + 0.20f * Mathf.Sin(pulseClock * 12f))
                    : (vs.RevealTrail
                        ? new Color(0.68f, 0.90f, 1.00f, 0.66f)
                        : new Color(0.76f, 0.82f, 0.92f, 0.74f));

            // 10 crescent-arranged crystalline shard diamonds + connecting silver hairlines + antique-gold Key filigree crest.
            int shardMax = Mathf.Clamp(vs.ShardCount > 0 ? vs.ShardCount : VoidShardPipCount, 1, VoidShardPipCount);
            int collected = Mathf.Clamp(vs.TotalMemoryShards, 0, VoidShardPipCount);
            if (shardMax != lastLayoutShardMax)
                LayoutVoidShardPips(shardMax);
            float shardShimmer = 0.86f + 0.14f * Mathf.Sin(pulseClock * 3.4f);
            var litFill = new Color(0.46f, 0.93f, 1.00f, 0.92f * shardShimmer);
            var litEdge = new Color(0.92f, 0.99f, 1.00f, 0.90f);
            var dimFill = new Color(0.05f, 0.06f, 0.10f, 0.56f);
            var dimEdge = new Color(0.62f, 0.72f, 0.86f, 0.24f);
            for (int i = 0; i < VoidShardPipCount; i++)
            {
                var pip = voidShardPips[i];
                bool showPip = i < shardMax;
                pip.style.display = showPip ? DisplayStyle.Flex : DisplayStyle.None;
                if (!showPip) continue;
                bool lit = i < collected;
                SetPipColors(pip, lit ? litFill : dimFill, lit ? litEdge : dimEdge);
            }

            voidShardMaxShown = shardMax;
            voidShardsCollectedShown = collected;
            voidKeyCollectedShown = vs.KeyCollected;
            voidShardCanvas.MarkDirtyRepaint();

            // Tense 1.4 s Exit Key lock-turning gauge (razor gold Death-Line slit).
            float unlock01 = Mathf.Clamp01(vs.ExitUnlockProgress01);
            bool showUnlock = unlock01 > 0.01f && !vs.Escaped && !vs.Failed;
            voidUnlockDock.style.display = showUnlock ? DisplayStyle.Flex : DisplayStyle.None;
            if (showUnlock)
            {
                unlockProgress01 = unlock01;
                float glow = 0.84f + 0.16f * Mathf.Sin(pulseClock * 16f);
                voidUnlockCaption.style.color = new Color(1.00f, 0.88f, 0.48f, glow);
                voidUnlockCanvas.MarkDirtyRepaint();
            }

            // Top-center Tsukihime Lunar Eclipse Void Timepiece (always active while searching; shifts to crimson Escape mode after Duel ends).
            bool escapeMode = vs.EscapeCountdownActive && vs.EscapeDuration > 0.1f;
            if (escapeMode && !lastVoidEscapeActive && !vs.Escaped && !vs.Failed)
            {
                TriggerHorrorSlashWhisper("«...Дуэль окончена... У тебя 30 секунд, чтобы уйти из Пустоты...»",
                    new Color(1.00f, 0.36f, 0.44f, 1f), 4.0f, 0, 0.30f);
            }
            lastVoidEscapeActive = escapeMode && !vs.Escaped && !vs.Failed;

            float timerDur = escapeMode ? vs.EscapeDuration : vs.Duration;
            float timerRem = escapeMode ? Mathf.Max(0f, vs.EscapeTimeRemaining) : Mathf.Max(0f, vs.TimeRemaining);
            bool showTimer = timerDur > 0.1f && !vs.Escaped && !vs.Failed;
            voidTimerDock.style.display = showTimer ? DisplayStyle.Flex : DisplayStyle.None;
            if (showTimer)
            {
                bool showTenths = escapeMode || timerRem <= 15.0f;
                bool lowTime = escapeMode || timerRem <= 20.0f;
                bool critical = timerRem <= 10.0f;
                int modeKey = (escapeMode ? 2 : 0) | (showTenths ? 1 : 0);
                int dispKey = showTenths
                    ? Mathf.Max(0, Mathf.CeilToInt(timerRem * 10f - 1e-4f))
                    : Mathf.Max(0, Mathf.CeilToInt(timerRem - 1e-4f));

                if (dispKey != lastTimerDisplayKey || modeKey != lastTimerMode || shownTimerValue == null)
                {
                    lastTimerDisplayKey = dispKey;
                    lastTimerMode = modeKey;
                    shownTimerValue = showTenths
                        ? $"{HudFormat.Tenth(timerRem)} с"
                        : FormatVoidClockMmSs(dispKey);
                    voidTimerValueLabel.text = shownTimerValue;
                }

                string timerCap = escapeMode ? "— УЙДИ ИЗ ПУСТОТЫ —" : "— ВРЕМЯ В ПУСТОТЕ —";
                if (!string.Equals(shownTimerCaption, timerCap, StringComparison.Ordinal))
                {
                    shownTimerCaption = timerCap;
                    voidTimerCaption.text = timerCap;
                }

                float pulse = critical
                    ? (0.72f + 0.28f * Mathf.Sin(pulseClock * 13.5f))
                    : (escapeMode ? (0.84f + 0.16f * Mathf.Sin(pulseClock * 6.4f)) : (0.92f + 0.08f * Mathf.Sin(pulseClock * 2.2f)));
                voidTimerValueLabel.style.color = critical
                    ? new Color(1.00f, 0.42f, 0.50f, pulse)
                    : (escapeMode
                        ? new Color(1.00f, 0.86f, 0.88f, pulse)
                        : (lowTime ? new Color(1.00f, 0.86f, 0.90f, pulse) : WithAlpha(WhisperMoonIce, 0.99f)));
                voidTimerCaption.style.color = critical
                    ? new Color(1.00f, 0.46f, 0.54f, pulse)
                    : (escapeMode
                        ? new Color(1.00f, 0.70f, 0.76f, 0.96f * pulse)
                        : (lowTime ? new Color(1.00f, 0.74f, 0.80f, 0.94f) : new Color(0.82f, 0.92f, 0.99f, 0.92f)));

                voidTimerFill01 = Mathf.Clamp01(timerRem / timerDur);
                voidTimerEscapeMode = escapeMode;
                voidTimerLow = lowTime;
                voidTimerCritical = critical;
                voidTimerTremorX = (critical && timerRem <= 6.0f) ? Mathf.Sin(pulseClock * 46f) * 1.4f : 0f;
                voidTimerCanvas.MarkDirtyRepaint();
            }
            else
            {
                lastTimerDisplayKey = -1;
                lastTimerMode = -1;
            }

            // Top-right Tsukihime Nanaya Blood-Impulse Vessel (shows live Nanaya points, 80/90 milestones & gain slash).
            bool showNanaya = vs.MadnessMaxStacks > 0 && !vs.Escaped && !vs.Failed;
            voidNanayaDock.style.display = showNanaya ? DisplayStyle.Flex : DisplayStyle.None;
            if (showNanaya)
            {
                int stacks = Mathf.Clamp(vs.MadnessStacks, 0, vs.MadnessMaxStacks);
                if (lastVoidMadnessStacks >= 0 && stacks != lastVoidMadnessStacks)
                {
                    int delta = stacks - lastVoidMadnessStacks;
                    if (delta > 0)
                    {
                        voidNanayaGainFlash = 1f;
                        voidNanayaSlashElapsed = 0f;
                    }
                    voidNanayaDeltaAccum = voidNanayaDeltaTimer > 0.15f ? (voidNanayaDeltaAccum + delta) : delta;
                    voidNanayaDeltaTimer = voidNanayaDeltaDuration;
                    voidNanayaDeltaLabel.text = voidNanayaDeltaAccum > 0
                        ? $"+{HudFormat.Int(voidNanayaDeltaAccum)}"
                        : voidNanayaDeltaAccum.ToString();
                    voidNanayaDeltaLabel.style.display = DisplayStyle.Flex;
                }
                lastVoidMadnessStacks = stacks;

                if (voidNanayaGainFlash > 0f)
                    voidNanayaGainFlash = Mathf.Max(0f, voidNanayaGainFlash - dt * 1.55f);
                if (voidNanayaSlashElapsed < 0.30f)
                    voidNanayaSlashElapsed = Mathf.Min(0.30f, voidNanayaSlashElapsed + dt);
                if (voidNanayaDeltaTimer > 0f)
                {
                    voidNanayaDeltaTimer = Mathf.Max(0f, voidNanayaDeltaTimer - dt);
                    if (voidNanayaDeltaTimer <= 0.001f)
                    {
                        voidNanayaDeltaAccum = 0;
                        voidNanayaDeltaLabel.style.display = DisplayStyle.None;
                    }
                    else
                    {
                        float u = 1f - (voidNanayaDeltaTimer / voidNanayaDeltaDuration);
                        float fade = u < 0.14f ? (u / 0.14f) : Mathf.Clamp01(1f - (u - 0.14f) / 0.86f);
                        voidNanayaDeltaLabel.style.translate = new Translate(u * 4.5f, -u * 2.5f);
                        voidNanayaDeltaLabel.style.color = voidNanayaDeltaAccum >= 0
                            ? new Color(1.00f, 0.50f, 0.58f, fade)
                            : new Color(0.56f, 0.90f, 1.00f, fade);
                    }
                }

                if (stacks != shownNanayaStacks)
                {
                    shownNanayaStacks = stacks;
                    voidNanayaValueLabel.text = HudFormat.Int(stacks);
                }
                if (vs.MadnessMaxStacks != shownNanayaMax)
                {
                    shownNanayaMax = vs.MadnessMaxStacks;
                    voidNanayaMaxLabel.text = $"/ {HudFormat.Int(vs.MadnessMaxStacks)}";
                }

                int tier = (vs.MadnessTier2Threshold > 0 && stacks >= vs.MadnessTier2Threshold) ? 2
                    : ((vs.MadnessTier1Threshold > 0 && stacks >= vs.MadnessTier1Threshold) ? 1 : 0);
                if (tier != shownNanayaTier)
                {
                    shownNanayaTier = tier;
                    voidNanayaSubLabel.text = tier == 2
                        ? "КРОВАВЫЙ ПИК · +10%"
                        : (tier == 1 ? "ГРАНЬ БЕЗУМИЯ · +5%" : "ИМПУЛЬС НАНАЯ");
                }

                float flash = voidNanayaGainFlash;
                float pulse = tier == 2
                    ? (0.78f + 0.22f * Mathf.Sin(pulseClock * 9.6f))
                    : (tier == 1 ? (0.88f + 0.12f * Mathf.Sin(pulseClock * 5.2f)) : 1f);
                voidNanayaTitleLabel.style.color = tier >= 1 || flash > 0.1f
                    ? Color.Lerp(CrimsonSoft, new Color(1.00f, 0.44f, 0.54f, 1f), Mathf.Clamp01((tier == 2 ? 0.65f : 0.30f) + flash * 0.70f))
                    : new Color(0.98f, 0.72f, 0.78f, 0.96f);
                voidNanayaValueLabel.style.color = flash > 0.12f
                    ? Color.Lerp(WhisperBoneWhite, new Color(1.00f, 0.44f, 0.52f, 1f), flash)
                    : (tier == 2
                        ? new Color(1.00f, 0.56f, 0.62f, pulse)
                        : (tier == 1 ? new Color(1.00f, 0.90f, 0.93f, pulse) : WhisperBoneWhite));
                voidNanayaSubLabel.style.color = tier == 2
                    ? new Color(1.00f, 0.70f, 0.74f, 0.98f * pulse)
                    : (tier == 1
                        ? new Color(1.00f, 0.76f, 0.80f, 0.94f)
                        : new Color(0.88f, 0.72f, 0.78f, 0.88f));

                voidNanayaStacksShown = stacks;
                voidNanayaMaxShown = vs.MadnessMaxStacks;
                voidNanayaTier1Shown = vs.MadnessTier1Threshold;
                voidNanayaTier2Shown = vs.MadnessTier2Threshold;
                voidNanayaCanvas.MarkDirtyRepaint();
            }
        }

        static string FormatVoidClockMmSs(int wholeSeconds)
        {
            int s = Mathf.Max(0, wholeSeconds);
            int mins = s / 60;
            int secs = s % 60;
            return $"{mins:00}:{secs:00}";
        }

        void LayoutVoidShardPips(int shardMax)
        {
            lastLayoutShardMax = shardMax;
            for (int i = 0; i < VoidShardPipCount; i++)
            {
                if (i >= shardMax) continue;
                var c = LocalIllusionTsukihimeRenderer.GetShardSlotCenter(i, shardMax, ShardClusterWidth);
                var pip = voidShardPips[i];
                pip.style.left = c.x - 3.5f;
                pip.style.top = c.y - 3.5f;
            }
        }

        void DrawAtmosphereFx(MeshGenerationContext mgc)
        {
            var r = fxCanvas.contentRect;
            if (r.width < 10f || r.height < 10f) return;

            var mb = fxMesh;
            mb.Clear();

            // 1. Sleek blood-crimson / cyan rim tint drawn beneath obsidian iris (never muddies gameplay corners).
            if (vignetteAlpha > 0.004f)
            {
                float depth = Mathf.Min(r.width, r.height) * 0.095f;
                LocalIllusionTsukihimeRenderer.AddFeatheredFrame(mb, r.width, r.height, depth, WithAlpha(vignetteColor, vignetteAlpha * 0.46f));
            }

            // 2. Silky smooth feathered dark-obsidian tunnel vision (vertex-alpha trapezoids: zero rectangular band seams!).
            if (tunnelDarkness > 0.004f)
            {
                float depth = Mathf.Min(r.width, r.height) * (0.11f + 0.10f * tunnelDarkness);
                LocalIllusionTsukihimeRenderer.AddFeatheredFrame(mb, r.width, r.height, depth, new Color(0.015f, 0.012f, 0.028f, tunnelDarkness * 0.68f));
            }

            // 2b. Subtle warm antique-gold rim shimmer while holding the Mansion Key in the Void.
            if (voidKeyEdgeGlow > 0.004f)
            {
                float keyPulse = 0.78f + 0.22f * Mathf.Sin(pulseClock * 2.8f);
                float depth = Mathf.Min(r.width, r.height) * 0.075f;
                LocalIllusionTsukihimeRenderer.AddFeatheredFrame(mb, r.width, r.height, depth, new Color(0.98f, 0.76f, 0.24f, voidKeyEdgeGlow * 0.14f * keyPulse));
            }

            // 2c. Whisper-subtle curved dark spectacle-frame edge hints kissing only the outer 4% margins while glasses are ON in Void.
            if (voidGlassesRimAlpha > 0.004f)
                LocalIllusionTsukihimeRenderer.DrawGlassesRimVignette(mb, r.width, r.height, voidGlassesRimAlpha);

            // 2d. Delicate organic crimson Death-Line spiderweb cracks creeping inward from the 4 extreme screen corners.
            if (cornerFractureIntensity > 0.004f)
                LocalIllusionTsukihimeRenderer.DrawCornerDeathLines(mb, r.width, r.height, cornerFractureIntensity, pulseClock);

            // 3. Polished "17 Pieces" Ally Paranoia visual: Tsukihime fracture nexus + taut obsession tethers.
            if (deathLinesIntensity > 0.01f && hasDeathTargetScreen)
            {
                var dp = new LocalIllusionTsukihimeRenderer.ParanoiaDeathLinesParams
                {
                    Width = r.width, Height = r.height, Intensity = deathLinesIntensity, TargetScreenNorm = deathTargetScreen,
                    HasCursorTether = hasCursorPullTether, CursorScreenNorm = cursorScreenNorm, CursorPullStrength = cursorPullStrength,
                    HasChairThread = hasChairObsessionThread && hasHeroScreen, HeroScreenNorm = heroScreenNorm, PulseClock = pulseClock,
                };
                LocalIllusionTsukihimeRenderer.DrawParanoiaDeathLines(mb, in dp);
            }

            // 3b. StreetBlackout subtle warm light-glint at screen edge ONLY when the burning streetlamp is offscreen.
            if (hasBlackoutLampGuide && blackoutLampGuideAlpha > 0.02f)
                LocalIllusionTsukihimeRenderer.DrawLampBeaconArrow(mb, r.width, r.height, blackoutLampScreen, blackoutLampGuideAlpha, pulseClock);

            // 4. Resolution Shockwave + razor X-slash on Win.
            if (shockwaveRemaining > 0f)
            {
                float t = 1f - Mathf.Clamp01(shockwaveRemaining / 0.42f);
                float ease = 1f - (1f - t) * (1f - t);
                float fade = (1f - t) * (1f - t);
                var sc = new Vector2(shockwaveCenter.x * r.width, shockwaveCenter.y * r.height);
                Color waveCol = shockwaveIsWin ? WinCyan : CrimsonAccent;
                float mainR = TargetRadius + ease * 88f;
                float mainW = Mathf.Lerp(5.4f, 1.2f, ease);
                mb.AddRing(sc, mainR, mainW + 6f, WithAlpha(waveCol, 0.28f * fade), segments: 56);
                mb.AddRing(sc, mainR, mainW, WithAlpha(waveCol, 0.96f * fade), segments: 56);
                if (shockwaveIsWin)
                {
                    mb.AddRing(sc, TargetRadius + ease * 52f, Mathf.Lerp(2.8f, 0.8f, ease), WithAlpha(RingPerfectFlare, 0.88f * fade), segments: 48);
                    float rayIn = Mathf.Lerp(14f, 40f, ease);
                    EmitDiagonalTicks(mb, sc, rayIn, rayIn + Mathf.Lerp(58f, 14f, ease), 2.4f, WithAlpha(RingPerfectFlare, 0.92f * fade));
                }
            }

            // 5. Diagonal Screen Blade Cut on Fail or subtle cyan parry flash on Win.
            if (slashFlashRemaining > 0f)
            {
                float u = 1f - Mathf.Clamp01(slashFlashRemaining / (slashFlashIsWin ? 0.24f : 0.36f));
                float a = (1f - u) * (1f - u);
                if (slashFlashIsWin)
                    mb.AddRectFilled(0f, 0f, r.width, r.height, new Color(0.55f, 0.95f, 1.00f, a * 0.14f));
                else
                {
                    mb.AddRectFilled(0f, 0f, r.width, r.height, new Color(0.85f, 0.04f, 0.10f, a * 0.22f));
                    LocalIllusionTsukihimeRenderer.AddDeathNeedle(mb, new Vector2(r.width * 0.10f, r.height * 0.82f), new Vector2(r.width * 0.90f, r.height * 0.18f), Mathf.Lerp(16f, 3.5f, u), a);
                }
            }

            // 6. Asymmetric Tsukihime Whisper Backdrop (ink-wash + VN brackets + 7-seg jagged Death-Line + Death Point + entry gleam).
            if (voidMemoryTimer > 0f && voidMemoryAlpha > 0.004f)
            {
                var wp = new LocalIllusionTsukihimeRenderer.WhisperBackdropParams
                {
                    CenterX = r.width * 0.5f, CenterY = WhisperCenterY, Alpha = voidMemoryAlpha, Elapsed = voidMemoryElapsed,
                    Severity = voidMemorySeverity, HalfSpan = voidMemoryHalfSpan, TwoLine = voidMemoryTwoLine, Seed = voidMemorySeed,
                    CalligraphySide = voidMemoryCalligraphySide, BaseColor = voidMemoryBaseColor, PulseClock = pulseClock,
                };
                LocalIllusionTsukihimeRenderer.DrawWhisperBackdrop(mb, in wp);
            }

            mb.Flush(mgc);
        }

        void DrawVoidEyeGauge(MeshGenerationContext mgc)
        {
            var r = voidEyeCanvas.contentRect;
            if (r.width < 20f || r.height < 12f) return;
            var mb = eyeMesh;
            mb.Clear();
            var ep = new LocalIllusionTsukihimeRenderer.EyeGaugeParams
            {
                Width = r.width, Height = r.height, VisionFraction = eyeVisFrac, RevealTrail = eyeRevealTrail,
                OnCooldown = eyeOnCooldown, CooldownProgress = eyeCooldownProgress, RejectFlash01 = Mathf.Clamp01(voidEyesRejectFlash / 0.40f),
                TremorX = eyeTremorX, ShowStamina = eyeShowStamina, IsCrouching = eyeIsCrouching, Stamina01 = eyeStamina01, PulseClock = pulseClock,
            };
            LocalIllusionTsukihimeRenderer.DrawVoidEyeGauge(mb, in ep);
            mb.Flush(mgc);
        }

        void DrawVoidShardCrescent(MeshGenerationContext mgc)
        {
            var r = voidShardCanvas.contentRect;
            if (r.width < 20f || r.height < 8f) return;
            var mb = HudMeshBuilder.Scratch;
            mb.Clear();
            LocalIllusionTsukihimeRenderer.DrawVoidShardCrescentAndKey(
                mb, r.width, voidShardMaxShown, voidShardsCollectedShown, voidKeyCollectedShown, pulseClock);
            mb.Flush(mgc);
        }

        void DrawVoidUnlockGauge(MeshGenerationContext mgc) =>
            DrawRazorCanvas(mgc, voidUnlockCanvas, unlockProgress01, GoldCrest, 0.45f);

        void DrawVoidTimerGauge(MeshGenerationContext mgc)
        {
            var r = voidTimerCanvas.contentRect;
            if (r.width < 80f || r.height < 20f) return;
            var mb = HudMeshBuilder.Scratch;
            mb.Clear();
            var tp = new LocalIllusionTsukihimeRenderer.VoidTimerParams
            {
                Width = r.width,
                Height = r.height,
                FillFraction = voidTimerFill01,
                EscapeMode = voidTimerEscapeMode,
                LowTime = voidTimerLow,
                Critical = voidTimerCritical,
                TremorX = voidTimerTremorX,
                PulseClock = pulseClock,
            };
            LocalIllusionTsukihimeRenderer.DrawVoidTimerGauge(mb, in tp);
            mb.Flush(mgc);
        }

        void DrawVoidNanayaVessel(MeshGenerationContext mgc)
        {
            var r = voidNanayaCanvas.contentRect;
            if (r.width < 80f || r.height < 40f || voidNanayaMaxShown <= 0) return;
            var mb = HudMeshBuilder.Scratch;
            mb.Clear();
            float flash = voidNanayaGainFlash;
            float joltX = flash > 0.05f
                ? Mathf.Sin(pulseClock * 68f) * 2.6f * flash
                : ((voidNanayaTier2Shown > 0 && voidNanayaStacksShown >= voidNanayaTier2Shown) ? Mathf.Sin(pulseClock * 31f) * 0.45f : 0f);
            float joltY = flash > 0.05f ? Mathf.Cos(pulseClock * 54f) * 1.1f * flash : 0f;
            var np = new LocalIllusionTsukihimeRenderer.VoidNanayaParams
            {
                Width = r.width,
                Height = r.height,
                Stacks = voidNanayaStacksShown,
                MaxStacks = voidNanayaMaxShown,
                Tier1 = voidNanayaTier1Shown,
                Tier2 = voidNanayaTier2Shown,
                GainFlash01 = flash,
                SlashSweep01 = voidNanayaSlashElapsed < 0.30f ? (voidNanayaSlashElapsed / 0.30f) : 0f,
                TremorX = joltX,
                TremorY = joltY,
                PulseClock = pulseClock,
            };
            LocalIllusionTsukihimeRenderer.DrawVoidNanayaVessel(mb, in np);
            mb.Flush(mgc);
        }

        void DrawSchizoGauge(MeshGenerationContext mgc) =>
            DrawRazorCanvas(mgc, schizoCanvas, schizoFill01, schizoFillColor, schizoDangerPulse);

        void DrawRazorCanvas(MeshGenerationContext mgc, VisualElement canvas, float frac01, Color mainCol, float pulseStrength)
        {
            var r = canvas.contentRect;
            if (r.width < 12f || r.height < 4f) return;
            var mb = HudMeshBuilder.Scratch;
            mb.Clear();
            LocalIllusionTsukihimeRenderer.DrawRazorGauge(mb, r.width, r.height, frac01, mainCol, pulseStrength, pulseClock);
            mb.Flush(mgc);
        }

        void DrawQteRing(MeshGenerationContext mgc)
        {
            if (!qteRingVisible) return;
            var r = qteRingCanvas.contentRect;
            if (r.width < 10f || r.height < 10f) return;

            var mb = ringMesh;
            mb.Clear();

            var c = new Vector2(r.width * 0.5f, r.height * 0.5f);
            float p = Mathf.Clamp01(qteProgress);
            float sweet = Mathf.Clamp(qteSweetSpot, 0.2f, 0.92f);
            bool inSweet = Mathf.Abs(p - sweet) <= 0.14f;
            bool late = p > sweet + 0.16f;

            // 1. Sweet-spot annulus + obsidian core disc + remaining-time arc.
            mb.AddRing(c, TargetRadius, 12f, WithAlpha(inSweet ? RingPerfectGold : CrimsonAccent, inSweet ? 0.24f : 0.12f), segments: 56);
            mb.AddDisc(c, CoreRadius, ObsidianCore, segments: 48);
            mb.AddRing(c, CoreRadius, 2.2f, WithAlpha(inSweet ? RingPerfectGold : (late ? RingLateCrimson : CrimsonAccent), 0.94f), segments: 48);
            mb.AddRing(c, CoreRadius - 3.2f, 0.9f, new Color(1f, 1f, 1f, 0.18f), segments: 44);

            float remDeg = Mathf.Clamp01(1f - p) * 360f;
            if (remDeg > 2f)
                mb.AddArc(c, CoreRadius + 5.8f, 1.8f, -90f, remDeg, new Color(1f, 0.96f, 0.97f, 0.72f));

            // 2. Target ring + halo + 4 diagonal knife-ticks.
            Color targetCol = inSweet ? RingPerfectFlare : Color.Lerp(CrimsonSoft, Color.white, 0.52f);
            mb.AddRing(c, TargetRadius, inSweet ? 10.5f : 6.5f, WithAlpha(inSweet ? RingPerfectGold : CrimsonAccent, inSweet ? 0.36f : 0.20f), segments: 56);
            mb.AddRing(c, TargetRadius, inSweet ? 3.2f : 2.3f, WithAlpha(targetCol, inSweet ? 1.0f : 0.92f), segments: 56);
            EmitDiagonalTicks(mb, c, TargetRadius - 5f, TargetRadius + (inSweet ? 9.5f : 6.5f), 1.9f, WithAlpha(inSweet ? RingPerfectFlare : CrimsonSoft, 0.90f));

            // 5. Uniform-speed shrinking approach ring (bloom + dark edge + crisp core).
            float approachR = Mathf.Max(ApproachMinRadius, TargetRadius + (sweet - p) * ((ApproachStartRadius - TargetRadius) / sweet));
            Color approachCol = late ? RingLateCrimson : (inSweet ? RingPerfectGold : RingApproachIce);
            mb.AddRing(c, approachR, 8.5f, WithAlpha(approachCol, inSweet ? 0.34f : 0.18f), segments: 64);
            mb.AddRing(c, approachR, 5.0f, WithAlpha(DarkOutline, 0.44f), segments: 64);
            mb.AddRing(c, approachR, 3.0f, WithAlpha(approachCol, 0.98f), segments: 64);

            mb.Flush(mgc);
        }

        static void EmitDiagonalTicks(HudMeshBuilder mb, Vector2 c, float rIn, float rOut, float width, Color col)
        {
            const float D = 0.70710678f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    mb.AddLine(c + new Vector2(sx * D * rIn, sy * D * rIn), c + new Vector2(sx * D * rOut, sy * D * rOut), width, col);
        }

        string FormatQteKeyLabel(QteKey key) => key switch
        {
            QteKey.Q => FormatBind(0, null, "Q"),
            QteKey.W => FormatBind(1, null, "W"),
            QteKey.E => FormatBind(2, null, "E"),
            QteKey.D => FormatBind(3, null, "D"),
            QteKey.F => FormatBind(4, null, "F"),
            QteKey.R => FormatBind(5, null, "R"),
            QteKey.T => FormatBind(6, null, "T"),
            QteKey.Space => FormatBind(-1, ActionBinding.CameraCenter, "SPACE"),
            QteKey.C => FormatBind(-1, ActionBinding.RemovePortal, "C"),
            _ => "?",
        };

        string FormatBind(int slot, ActionBinding? action, string fallback)
        {
            var s = settings ?? GameSettings.Current;
            if (s == null) return fallback;
            string lbl = action.HasValue ? s.GetActionBind(action.Value).FormatShort() : s.GetSlotBind(slot).FormatShort();
            return string.IsNullOrEmpty(lbl) ? fallback : lbl;
        }

        static Color WithAlpha(Color c, float a) => LocalIllusionTsukihimeRenderer.WithAlpha(c, a);

        static float Hash01(int n) => LocalIllusionTsukihimeRenderer.Hash01(n);

        void ResetVoidTrialState()
        {
            wasVoidTrialActive = false;
            lastVoidShardsCollected = -1;
            lastVoidKeyCollected = false;
            lastVoidExitLockedNotice = false;
            lastVoidEscapeActive = false;
            lastVoidStrashilkaPhase = VoidStrashilkaPhase.Inactive;
            voidWhisperCooldown = 0f;
            lastCooldownTenth = -1;
            lastTimerDisplayKey = -1;
            lastTimerMode = -1;
            lastVoidMadnessStacks = -1;
            shownNanayaStacks = -1;
            shownNanayaMax = -1;
            shownNanayaTier = -1;
            voidNanayaGainFlash = 0f;
            voidNanayaSlashElapsed = 1f;
            voidNanayaDeltaTimer = 0f;
            voidNanayaDeltaAccum = 0;
            shownEyeCaption = null;
            shownTimerValue = null;
            shownTimerCaption = null;
            voidEyeDock.style.display = DisplayStyle.None;
            voidUnlockDock.style.display = DisplayStyle.None;
            voidTimerDock.style.display = DisplayStyle.None;
            voidNanayaDock.style.display = DisplayStyle.None;
            voidNanayaDeltaLabel.style.display = DisplayStyle.None;
        }

        void Hide()
        {
            visible = hasDeathTargetScreen = hasHeroScreen = hasChairObsessionThread = hasCursorPullTether = false;
            qteRingVisible = pendingVoidEyesRejectAudio = wasSchizoAmbient = wasChairsActive = wasRoundCameraFlipped = false;
            vignetteAlpha = tunnelDarkness = cornerFractureIntensity = voidGlassesRimAlpha = deathLinesIntensity = 0f;
            cursorPullStrength = slashFlashRemaining = shockwaveRemaining = judgeFlashRemaining = 0f;
            voidKeyEdgeGlow = voidEyesRejectFlash = pendingVoidEyesRejectVisual = voidPhantomProximity01 = 0f;
            pendingVoidWhisperText = pendingSubliminalWord = shownSchizoCaption = shownKeyText = null;
            pendingVoidWhisperImportant = false;
            pendingVoidWhisperKanjiCell = lastSchizoMadnessTier = lastChairsStacks = -1;
            lastSchizoHint = LocalIllusionHint.None;
            ResetVoidTrialState();
            ClearWhisperStage();
            ClearSubliminalKanji();
            root.style.display = qteAnchor.style.display = schizoDock.style.display = qteJudgeLabel.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            fxCanvas.generateVisualContent -= DrawAtmosphereFx;
            qteRingCanvas.generateVisualContent -= DrawQteRing;
            voidEyeCanvas.generateVisualContent -= DrawVoidEyeGauge;
            voidShardCanvas.generateVisualContent -= DrawVoidShardCrescent;
            voidUnlockCanvas.generateVisualContent -= DrawVoidUnlockGauge;
            voidTimerCanvas.generateVisualContent -= DrawVoidTimerGauge;
            voidNanayaCanvas.generateVisualContent -= DrawVoidNanayaVessel;
            schizoCanvas.generateVisualContent -= DrawSchizoGauge;
            root.RemoveFromHierarchy();
            liveInstances = Mathf.Max(0, liveInstances - 1);
            if (liveInstances == 0)
                DisposeSharedSprites();
        }
    }
}
