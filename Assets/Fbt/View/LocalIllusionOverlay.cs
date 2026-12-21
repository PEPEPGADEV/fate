using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic, pointer-transparent anime-cinematic HUD overlay for local hallucinations
    /// (<see cref="ILocalIllusionAbility"/>) and Round 8 Void Trials (<see cref="IVoidTrialAbility"/>):
    /// <list type="bullet">
    /// <item>Seamless feathered obsidian/crimson edge vignette built via <see cref="HudMeshBuilder"/>
    /// (zero rectangular step bands or seams).</item>
    /// <item>Razor-tapered Tsukihime Lines of Death &amp; pulsing Death Point across Ally Paranoia targets
    /// plus subtle corner tension hairlines.</item>
    /// <item>Double-pumping Heartbeat tunnel vision synced with fullscreen crimson pulse.</item>
    /// <item>Compact <see cref="QteTrialOverlay"/>-grade Field QTE timing reticle positioned cleanly above
    /// the 3D clash so Phantom Nanaya and Tohno remain 100% unobstructed.</item>
    /// </list>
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
        static readonly Color CrimsonAccent = new Color(0.96f, 0.16f, 0.28f, 1f);
        static readonly Color CrimsonSoft = new Color(1.00f, 0.54f, 0.62f, 1f);
        static readonly Color RingApproachIce = new Color(0.91f, 0.97f, 1.00f, 0.96f);
        static readonly Color RingPerfectGold = new Color(1.00f, 0.89f, 0.36f, 1f);
        static readonly Color RingPerfectFlare = new Color(1.00f, 0.97f, 0.82f, 1f);
        static readonly Color RingLateCrimson = new Color(1.00f, 0.16f, 0.28f, 0.98f);
        static readonly Color WinCyan = new Color(0.40f, 0.93f, 1.00f, 1f);

        readonly VisualElement root;
        readonly VisualElement fxCanvas;
        readonly VisualElement qteAnchor;
        readonly VisualElement qteRingCanvas;
        readonly Label qteKeyLabel;
        readonly Label qteCaptionLabel;
        readonly Label qteJudgeLabel;

        readonly VisualElement whisperBox;
        readonly VisualElement whisperAccentLine;
        readonly Label whisperLabel;
        readonly VisualElement whisperBarTrack;
        readonly VisualElement whisperBarFill;

        readonly HudMeshBuilder fxMesh = new HudMeshBuilder(1024, 3072);
        readonly HudMeshBuilder ringMesh = new HudMeshBuilder(1024, 3072);
        readonly GameSettings settings;

        bool visible;
        float vignetteAlpha;
        float tunnelDarkness;
        Color vignetteColor = new Color(0.82f, 0.05f, 0.14f, 1f);
        float deathLinesIntensity;
        bool hasDeathTargetScreen;
        Vector2 deathTargetScreen;
        bool hasCursorPullTether;
        Vector2 cursorScreenNorm;
        float cursorPullStrength;
        float slashFlashRemaining;
        bool slashFlashIsWin;
        float shockwaveRemaining;
        bool shockwaveIsWin;
        Vector2 shockwaveCenter = new Vector2(0.5f, 0.32f);

        float qteProgress;
        float qteSweetSpot = 0.72f;
        bool qteRingVisible;
        float judgeFlashRemaining;
        int lastJudgeSeq;
        string shownWhisperText;
        string shownKeyText;
        float pulseClock;
        bool fxCanvasDirty;

        public LocalIllusionOverlay(VisualElement hudRoot, GameSettings settings)
        {
            this.settings = settings;

            root = new VisualElement { name = "local-illusion-overlay", pickingMode = PickingMode.Ignore };
            root.StretchToParentSize();
            root.style.overflow = Overflow.Hidden;
            root.style.display = DisplayStyle.None;
            hudRoot.Add(root);

            fxCanvas = new VisualElement { name = "illusion-fx-canvas", pickingMode = PickingMode.Ignore };
            fxCanvas.StretchToParentSize();
            fxCanvas.generateVisualContent += DrawAtmosphereFx;
            root.Add(fxCanvas);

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
            qteKeyLabel = new Label { pickingMode = PickingMode.Ignore };
            qteKeyLabel.style.position = Position.Absolute;
            qteKeyLabel.style.left = QteCanvasSize * 0.5f - CoreRadius;
            qteKeyLabel.style.top = QteCanvasSize * 0.5f - CoreRadius;
            qteKeyLabel.style.width = CoreRadius * 2f;
            qteKeyLabel.style.height = CoreRadius * 2f;
            qteKeyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            qteKeyLabel.style.fontSize = 26;
            qteKeyLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            qteKeyLabel.style.color = Color.white;
            qteKeyLabel.style.unityTextOutlineWidth = 1.4f;
            qteKeyLabel.style.unityTextOutlineColor = DarkOutline;
            qteKeyLabel.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            qteAnchor.Add(qteKeyLabel);

            qteCaptionLabel = new Label { pickingMode = PickingMode.Ignore };
            qteCaptionLabel.style.position = Position.Absolute;
            qteCaptionLabel.style.top = 44;
            qteCaptionLabel.style.fontSize = 11;
            qteCaptionLabel.style.letterSpacing = 2.4f;
            qteCaptionLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            qteCaptionLabel.style.color = CrimsonSoft;
            qteCaptionLabel.style.unityTextOutlineWidth = 1.2f;
            qteCaptionLabel.style.unityTextOutlineColor = DarkOutline;
            qteCaptionLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            qteAnchor.Add(qteCaptionLabel);

            qteJudgeLabel = new Label { pickingMode = PickingMode.Ignore };
            qteJudgeLabel.style.position = Position.Absolute;
            qteJudgeLabel.style.top = 186;
            qteJudgeLabel.style.fontSize = 18;
            qteJudgeLabel.style.letterSpacing = 2.2f;
            qteJudgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            qteJudgeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            qteJudgeLabel.style.unityTextOutlineWidth = 1.4f;
            qteJudgeLabel.style.unityTextOutlineColor = DarkOutline;
            qteJudgeLabel.style.display = DisplayStyle.None;
            qteAnchor.Add(qteJudgeLabel);

            // Compact top-center banner used ONLY for Round 8 Void Trial (never overlaps bottom HeroPanel / buffs!).
            whisperBox = new VisualElement { name = "illusion-void-banner", pickingMode = PickingMode.Ignore };
            whisperBox.style.position = Position.Absolute;
            whisperBox.style.left = Length.Percent(50);
            whisperBox.style.top = 112;
            whisperBox.style.width = 400;
            whisperBox.style.marginLeft = -200;
            whisperBox.style.paddingTop = 6;
            whisperBox.style.paddingBottom = 7;
            whisperBox.style.paddingLeft = 16;
            whisperBox.style.paddingRight = 16;
            whisperBox.style.backgroundColor = new Color(0.03f, 0.02f, 0.05f, 0.84f);
            whisperBox.style.borderTopWidth = 1;
            whisperBox.style.borderBottomWidth = 1;
            whisperBox.style.borderLeftWidth = 1;
            whisperBox.style.borderRightWidth = 1;
            var voidBorder = new Color(0.55f, 0.72f, 0.90f, 0.45f);
            whisperBox.style.borderTopColor = voidBorder;
            whisperBox.style.borderBottomColor = voidBorder;
            whisperBox.style.borderLeftColor = voidBorder;
            whisperBox.style.borderRightColor = voidBorder;
            whisperBox.style.borderTopLeftRadius = 3;
            whisperBox.style.borderTopRightRadius = 3;
            whisperBox.style.borderBottomLeftRadius = 3;
            whisperBox.style.borderBottomRightRadius = 3;
            whisperBox.style.display = DisplayStyle.None;
            root.Add(whisperBox);

            whisperAccentLine = new VisualElement { pickingMode = PickingMode.Ignore };
            whisperAccentLine.style.position = Position.Absolute;
            whisperAccentLine.style.left = 18;
            whisperAccentLine.style.right = 18;
            whisperAccentLine.style.top = 0;
            whisperAccentLine.style.height = 1;
            whisperAccentLine.style.backgroundColor = new Color(0.96f, 0.16f, 0.28f, 0.72f);
            whisperBox.Add(whisperAccentLine);

            whisperLabel = new Label { pickingMode = PickingMode.Ignore };
            whisperLabel.style.fontSize = 13;
            whisperLabel.style.letterSpacing = 1.2f;
            whisperLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            whisperLabel.style.color = new Color(0.98f, 0.92f, 0.94f, 0.96f);
            whisperLabel.style.unityTextOutlineWidth = 1.0f;
            whisperLabel.style.unityTextOutlineColor = DarkOutline;
            whisperLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            whisperBox.Add(whisperLabel);

            whisperBarTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            whisperBarTrack.style.height = 3;
            whisperBarTrack.style.marginTop = 6;
            whisperBarTrack.style.backgroundColor = new Color(1f, 1f, 1f, 0.10f);
            whisperBarTrack.style.borderTopLeftRadius = 1.5f;
            whisperBarTrack.style.borderTopRightRadius = 1.5f;
            whisperBarTrack.style.borderBottomLeftRadius = 1.5f;
            whisperBarTrack.style.borderBottomRightRadius = 1.5f;
            whisperBox.Add(whisperBarTrack);

            whisperBarFill = new VisualElement { pickingMode = PickingMode.Ignore };
            whisperBarFill.style.height = Length.Percent(100);
            whisperBarFill.style.width = Length.Percent(0);
            whisperBarFill.style.backgroundColor = new Color(0.96f, 0.20f, 0.32f, 0.96f);
            whisperBarTrack.Add(whisperBarFill);
        }

        public void Update(Simulation world, Unit own, bool suppress)
        {
            bool active = false;
            LocalIllusionState state = default;
            bool voidActive = false;
            VoidTrialViewState voidState = default;
            if (!suppress && world != null && own != null && own.IsAlive)
            {
                var abs = own.Abilities;
                for (int i = 0; i < abs.Count; i++)
                {
                    if (!voidActive && abs[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(own, out var vc) && vc.Active)
                    {
                        voidState = vc;
                        voidActive = true;
                    }
                    if (!active && abs[i] is ILocalIllusionAbility ill && ill.TryGetLocalIllusionState(own, out var cand) && cand.Active)
                    {
                        state = cand;
                        active = true;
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

            bool anyVisual = active || voidActive || judgeFlashRemaining > 0f || slashFlashRemaining > 0f || shockwaveRemaining > 0f;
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
            hasCursorPullTether = false;
            cursorPullStrength = 0f;

            if (active)
            {
                if (state.AudioMuffle01 > 0.02f)
                {
                    // Organic lub-dub tunnel pulse that smoothly recedes as Tohno calms down (no blue ice tint).
                    float beatRate = Mathf.Lerp(4.2f, 9.6f, state.HeartbeatIntensity01);
                    float phase = (pulseClock * beatRate) % (Mathf.PI * 2f);
                    float p1 = Mathf.Exp(-Mathf.Pow((phase - 0.7f) * 2.6f, 2f));
                    float p2 = 0.72f * Mathf.Exp(-Mathf.Pow((phase - 1.55f) * 3.0f, 2f));
                    float lubDub = Mathf.Clamp01(p1 + p2);
                    float inten = state.HeartbeatIntensity01;
                    targetTunnel = state.AudioMuffle01 * (0.40f + 0.34f * lubDub * inten);
                    targetVignette = Mathf.Max(targetVignette, state.AudioMuffle01 * (0.14f + 0.28f * lubDub * inten));
                    vignetteColor = new Color(0.58f, 0.02f, 0.09f, 1f);
                }
                if (state.ChairStrain01 > 0.02f)
                {
                    float throb = 0.65f + 0.35f * Mathf.Sin(pulseClock * 8f);
                    targetVignette = Mathf.Max(targetVignette, state.ChairStrain01 * 0.32f * throb);
                    vignetteColor = new Color(0.84f, 0.08f, 0.16f, 1f);
                }
                if (state.HostileDisguiseUnitId >= 0)
                {
                    float throb = 0.60f + 0.40f * Mathf.Sin(pulseClock * 7.2f);
                    targetVignette = Mathf.Max(targetVignette, (0.18f + 0.24f * state.ParanoiaStrain01) * throb);
                    targetTunnel = Mathf.Max(targetTunnel, 0.20f + 0.22f * state.ParanoiaStrain01);
                    vignetteColor = new Color(0.86f, 0.06f, 0.16f, 1f);
                }
                if (state.FieldQteActive)
                {
                    // Clean, subtle obsidian focus vignette so the 3D aerial Nanaya dive & F-W VFX stay 100% readable.
                    targetVignette = Mathf.Max(targetVignette, 0.18f);
                    targetTunnel = Mathf.Max(targetTunnel, 0.30f);
                    vignetteColor = new Color(0.58f, 0.02f, 0.09f, 1f);
                }

                targetDeathLines = Mathf.Clamp01(state.DeathLinesIntensity01);
                if (state.HasDeathLinesTarget)
                {
                    var cam = HudChrome.MainCamera;
                    if (cam != null)
                    {
                        var wPos = WorldScale.ToWorld(state.DeathLinesTargetPos) + Vector3.up * 1.15f;
                        var vp = cam.WorldToViewportPoint(wPos);
                        if (vp.z > 0.1f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f)
                        {
                            hasDeathTargetScreen = true;
                            deathTargetScreen = new Vector2(vp.x, 1f - vp.y);
                        }
                    }
                }
                if (state.CursorPullActive && hasDeathTargetScreen && UnityEngine.InputSystem.Mouse.current != null && Screen.width > 1 && Screen.height > 1)
                {
                    var mp = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                    cursorScreenNorm = new Vector2(mp.x / Screen.width, 1f - mp.y / Screen.height);
                    cursorPullStrength = Mathf.Clamp01(state.CursorPullStrength01);
                    hasCursorPullTether = true;
                }
            }

            vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, targetVignette, dt * 4.2f);
            tunnelDarkness = Mathf.MoveTowards(tunnelDarkness, targetTunnel, dt * 3.8f);
            deathLinesIntensity = Mathf.MoveTowards(deathLinesIntensity, targetDeathLines, dt * 5.0f);

            bool hasFx = vignetteAlpha > 0.004f || tunnelDarkness > 0.004f || deathLinesIntensity > 0.01f
                || slashFlashRemaining > 0f || shockwaveRemaining > 0f;
            if (hasFx || fxCanvasDirty)
            {
                fxCanvas.MarkDirtyRepaint();
                fxCanvasDirty = hasFx;
            }

            // 2. Field QTE reticle.
            UpdateFieldQte(in state, active);

            // 3. Round 8 Void Trial banner only (Schizophrenia visions communicate purely through visuals, shaders & audio — zero tutorial boxes!).
            if (voidActive)
                UpdateVoidBanner(in voidState);
            else if (whisperBox.style.display != DisplayStyle.None)
            {
                whisperBox.style.display = DisplayStyle.None;
                shownWhisperText = null;
            }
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
                        // Float cleanly ABOVE the Tohno vs Phantom Nanaya standoff so both 3D silhouettes stay 100% unobstructed.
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

        void UpdateVoidBanner(in VoidTrialViewState vs)
        {
            string keyLabel = FormatSlotBindLabel(vs.ToggleSlotIndex, vs.ToggleSlotIndex == 3 ? "D" : "G");
            int sec = Mathf.CeilToInt(vs.TimeRemaining);
            string text;
            if (vs.Escaped)
                text = "«ПУСТОТА» — ВЫХОД НАЙДЕН";
            else if (vs.Failed)
                text = "«ПУСТОТА» — ВРЕМЯ ВЫШЛО";
            else if (!vs.RevealTrail)
                text = $"«ПУСТОТА» — включи Мистические Глаза [{keyLabel}], чтобы увидеть следы · {sec}с";
            else
                text = $"«ПУСТОТА» — иди по следам к выходу · {sec}с";

            if (whisperBox.style.display != DisplayStyle.Flex)
                whisperBox.style.display = DisplayStyle.Flex;

            if (!string.Equals(shownWhisperText, text, StringComparison.Ordinal))
            {
                shownWhisperText = text;
                whisperLabel.text = text;
            }

            float prog = vs.Escaped ? 1f : (vs.Duration > 1e-4f ? Mathf.Clamp01(vs.TimeRemaining / vs.Duration) : 0f);
            whisperBarFill.style.width = Length.Percent(prog * 100f);
            var barCol = vs.Failed
                ? new Color(0.95f, 0.22f, 0.30f, 0.96f)
                : (vs.RevealTrail
                    ? new Color(0.34f, 0.88f, 1.00f, 0.96f)
                    : new Color(0.55f, 0.62f, 0.78f, 0.85f));
            whisperBarFill.style.backgroundColor = barCol;
            whisperAccentLine.style.backgroundColor = barCol;
        }

        void DrawAtmosphereFx(MeshGenerationContext mgc)
        {
            var r = fxCanvas.contentRect;
            if (r.width < 10f || r.height < 10f) return;

            var mb = fxMesh;
            mb.Clear();

            // 1. Deep blood-crimson / cyan rim tint drawn beneath obsidian tunnel so daylight tiles never look pastel pink.
            if (vignetteAlpha > 0.004f)
            {
                float depth = Mathf.Min(r.width, r.height) * 0.12f;
                AddFeatheredFrame(mb, r.width, r.height, depth, WithAlpha(vignetteColor, vignetteAlpha * 0.62f));
            }

            // 2. Silky smooth feathered dark-obsidian tunnel vision (vertex-alpha trapezoids: zero rectangular band seams!).
            if (tunnelDarkness > 0.004f)
            {
                float depth = Mathf.Min(r.width, r.height) * (0.14f + 0.12f * tunnelDarkness);
                AddFeatheredFrame(mb, r.width, r.height, depth, new Color(0.02f, 0.01f, 0.03f, tunnelDarkness * 0.76f));
            }

            // 3. Polished "17 Pieces" Ally Paranoia visual: sleek Tsukihime fracture nexus over disguised ally
            //    + taut crimson obsession tether pulling the player's mouse cursor straight toward the Death Point!
            if (deathLinesIntensity > 0.01f && hasDeathTargetScreen)
            {
                var tc = new Vector2(deathTargetScreen.x * r.width, deathTargetScreen.y * r.height);
                float minDim = Mathf.Min(r.width, r.height);
                float cutSpan = minDim * 0.088f;
                float breathe = 0.88f + 0.12f * Mathf.Sin(pulseClock * 6.4f);

                // Taut obsession thread from live mouse cursor to the Death Point (flares on involuntary pull jerks!).
                if (hasCursorPullTether)
                {
                    var mc = new Vector2(cursorScreenNorm.x * r.width, cursorScreenNorm.y * r.height);
                    float distPx = Vector2.Distance(mc, tc);
                    if (distPx > 18f)
                    {
                        float jerkWave = Mathf.Sin(Time.unscaledTime * 10.5f) * Mathf.Sin(Time.unscaledTime * 5.1f);
                        float jerkBoost = jerkWave > 0.45f ? 1.45f : 0.85f;
                        float tetherAlpha = Mathf.Clamp01(deathLinesIntensity * (0.42f + 0.42f * cursorPullStrength) * jerkBoost);
                        // Slight live bow along the thread so it feels physically taut.
                        var dir = (tc - mc) / distPx;
                        var perp = new Vector2(-dir.y, dir.x);
                        float sway = Mathf.Sin(pulseClock * 18f) * Mathf.Min(12f, distPx * 0.03f) * (jerkWave > 0.45f ? 0.35f : 1f);
                        var mid = (mc + tc) * 0.5f + perp * sway;
                        AddDeathNeedle(mb, mc, mid, 2.4f * jerkBoost, tetherAlpha * 0.90f);
                        AddDeathNeedle(mb, mid, tc, 2.8f * jerkBoost, tetherAlpha);
                        // Subtle cursor snag halo showing the pull point on the mouse.
                        mb.AddRing(mc, 12f + 3f * Mathf.Sin(pulseClock * 12f), 1.6f, WithAlpha(CrimsonAccent, tetherAlpha * 0.72f), segments: 24);
                    }
                }

                // 6 razor-tapered Tsukihime cut lines slicing cleanly across the disguised ally (17 pieces motif).
                for (int c = 0; c < 6; c++)
                {
                    float phaseShift = 0.72f + 0.28f * Mathf.Sin(pulseClock * (4.2f + c * 0.9f) + c * 1.7f);
                    float ang = (c / 6f) * Mathf.PI + 0.24f + Mathf.Sin(pulseClock * 1.4f + c) * 0.05f;
                    var dv = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    var off = new Vector2(-dv.y, dv.x) * ((Hash01(c * 73 + 11) - 0.5f) * 28f);
                    float span = cutSpan * Mathf.Lerp(0.72f, 1.24f, Hash01(c * 41 + 7));
                    float a = deathLinesIntensity * phaseShift * 0.92f;
                    AddDeathNeedle(mb, tc + off - dv * span, tc + off + dv * span, 2.6f, a);
                }

                // Converging crimson focus rings + pulsing Death Point diamond on the ally's chest.
                float ringShrink = (pulseClock * 0.95f) % 1f;
                float ringR = Mathf.Lerp(46f, 10f, ringShrink);
                float ringA = (1f - ringShrink) * ringShrink * 3.4f * deathLinesIntensity;
                mb.AddRing(tc, ringR, 1.8f, WithAlpha(CrimsonAccent, ringA), segments: 36);
                mb.AddRing(tc, 22f * breathe, 1.4f, WithAlpha(CrimsonSoft, 0.52f * deathLinesIntensity), segments: 32);

                float dotPulse = 0.86f + 0.14f * Mathf.Sin(pulseClock * 14f);
                mb.AddDisc(tc, 11.5f * dotPulse, WithAlpha(CrimsonAccent, 0.36f * deathLinesIntensity), segments: 24);
                mb.AddDiamond(tc, 5.6f * dotPulse, WithAlpha(CrimsonAccent, 0.96f * deathLinesIntensity));
                mb.AddDisc(tc, 2.4f, WithAlpha(RingPerfectFlare, 0.98f * deathLinesIntensity), segments: 12);
            }

            // 4. Resolution Shockwave + razor X-slash on Win (matching QteTrialOverlay).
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
                    float innerR = TargetRadius + ease * 52f;
                    mb.AddRing(sc, innerR, Mathf.Lerp(2.8f, 0.8f, ease), WithAlpha(RingPerfectFlare, 0.88f * fade), segments: 48);

                    const float D = 0.70710678f;
                    float rayIn = Mathf.Lerp(14f, 40f, ease);
                    float rayOut = rayIn + Mathf.Lerp(58f, 14f, ease);
                    Color rayCol = WithAlpha(RingPerfectFlare, 0.92f * fade);
                    mb.AddLine(sc + new Vector2(D * rayIn, D * rayIn), sc + new Vector2(D * rayOut, D * rayOut), 2.4f, rayCol);
                    mb.AddLine(sc + new Vector2(-D * rayIn, D * rayIn), sc + new Vector2(-D * rayOut, D * rayOut), 2.4f, rayCol);
                    mb.AddLine(sc + new Vector2(D * rayIn, -D * rayIn), sc + new Vector2(D * rayOut, -D * rayOut), 2.4f, rayCol);
                    mb.AddLine(sc + new Vector2(-D * rayIn, -D * rayIn), sc + new Vector2(-D * rayOut, -D * rayOut), 2.4f, rayCol);
                }
            }

            // 5. Crisp Diagonal Screen Blade Cut on Fail (tapered needle-slash) or subtle cyan parry flash on Win.
            if (slashFlashRemaining > 0f)
            {
                float maxDur = slashFlashIsWin ? 0.24f : 0.36f;
                float u = 1f - Mathf.Clamp01(slashFlashRemaining / maxDur);
                float a = (1f - u) * (1f - u);

                if (slashFlashIsWin)
                {
                    mb.AddRectFilled(0f, 0f, r.width, r.height, new Color(0.55f, 0.95f, 1.00f, a * 0.14f));
                }
                else
                {
                    mb.AddRectFilled(0f, 0f, r.width, r.height, new Color(0.85f, 0.04f, 0.10f, a * 0.22f));
                    var s0 = new Vector2(r.width * 0.10f, r.height * 0.82f);
                    var s1 = new Vector2(r.width * 0.90f, r.height * 0.18f);
                    AddDeathNeedle(mb, s0, s1, Mathf.Lerp(16f, 3.5f, u), a);
                }
            }

            mb.Flush(mgc);
        }

        /// <summary>
        /// Draws a seamless 2-tier feathered frame from screen edge to <paramref name="depth"/> inward
        /// using continuous diagonal-joined trapezoids (zero corner overdraw or rectangular seams).
        /// </summary>
        static void AddFeatheredFrame(HudMeshBuilder mb, float w, float h, float depth, Color edgeColor)
        {
            if (depth <= 1f || edgeColor.a <= 0.002f) return;
            float d = Mathf.Min(depth, Mathf.Min(w, h) * 0.45f);
            float dMid = d * 0.40f;
            var midColor = WithAlpha(edgeColor, edgeColor.a * 0.34f);
            var zeroColor = WithAlpha(edgeColor, 0f);

            // Outer band: screen edge -> dMid
            EmitFrameBand(mb, 0f, 0f, w, h, dMid, dMid, w - dMid, h - dMid, edgeColor, midColor);
            // Inner band: dMid -> d (fading smoothly to 0 alpha)
            EmitFrameBand(mb, dMid, dMid, w - dMid, h - dMid, d, d, w - d, h - d, midColor, zeroColor);
        }

        static void EmitFrameBand(
            HudMeshBuilder mb,
            float ox0, float oy0, float ox1, float oy1,
            float ix0, float iy0, float ix1, float iy1,
            Color outerCol, Color innerCol)
        {
            var oTL = new Vector2(ox0, oy0);
            var oTR = new Vector2(ox1, oy0);
            var oBR = new Vector2(ox1, oy1);
            var oBL = new Vector2(ox0, oy1);
            var iTL = new Vector2(ix0, iy0);
            var iTR = new Vector2(ix1, iy0);
            var iBR = new Vector2(ix1, iy1);
            var iBL = new Vector2(ix0, iy1);

            mb.AddQuad(oTL, oTR, iTR, iTL, outerCol, outerCol, innerCol, innerCol); // Top
            mb.AddQuad(oTR, oBR, iBR, iTR, outerCol, outerCol, innerCol, innerCol); // Right
            mb.AddQuad(oBR, oBL, iBL, iBR, outerCol, outerCol, innerCol, innerCol); // Bottom
            mb.AddQuad(oBL, oTL, iTL, iBL, outerCol, outerCol, innerCol, innerCol); // Left
        }

        /// <summary>
        /// Draws a razor-tapered Tsukihime crimson-white needle slash (diamond-profiled quad tapering cleanly to zero at both tips).
        /// </summary>
        static void AddDeathNeedle(HudMeshBuilder mb, Vector2 a, Vector2 b, float peakWidth, float alpha)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 4f || alpha <= 0.004f) return;
            var perp = new Vector2(-d.y, d.x) / len;
            var mid = (a + b) * 0.5f;

            // Soft crimson outer aura
            float glowW = peakWidth * 2.1f;
            var glowMid = WithAlpha(CrimsonAccent, alpha * 0.34f);
            var glowTip = WithAlpha(CrimsonAccent, 0f);
            mb.AddQuad(a, mid + perp * glowW, b, mid - perp * glowW, glowTip, glowMid, glowTip, glowMid);

            // Vivid scarlet razor body
            float bodyW = peakWidth * 0.65f;
            var bodyMid = WithAlpha(CrimsonAccent, alpha * 0.92f);
            var bodyTip = WithAlpha(CrimsonAccent, 0f);
            mb.AddQuad(a, mid + perp * bodyW, b, mid - perp * bodyW, bodyTip, bodyMid, bodyTip, bodyMid);

            // Hot white-rose center thread
            float coreW = Mathf.Max(0.45f, peakWidth * 0.22f);
            var coreMid = WithAlpha(RingPerfectFlare, alpha * 0.90f);
            var coreTip = WithAlpha(RingPerfectFlare, 0f);
            mb.AddQuad(a, mid + perp * coreW, b, mid - perp * coreW, coreTip, coreMid, coreTip, coreMid);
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

            Color accent = CrimsonAccent;
            Color accentSoft = CrimsonSoft;

            // 1. Subtle sweet-spot annulus band around TargetRadius.
            Color bandTint = inSweet ? RingPerfectGold : accent;
            mb.AddRing(c, TargetRadius, 12f, WithAlpha(bandTint, inSweet ? 0.24f : 0.12f), segments: 56);

            // 2. Translucent obsidian core disc (r = 32 px) + crisp accent rim + inner hairline.
            mb.AddDisc(c, CoreRadius, ObsidianCore, segments: 48);
            Color rimCol = inSweet ? RingPerfectGold : (late ? RingLateCrimson : accent);
            mb.AddRing(c, CoreRadius, 2.2f, WithAlpha(rimCol, 0.94f), segments: 48);
            mb.AddRing(c, CoreRadius - 3.2f, 0.9f, new Color(1f, 1f, 1f, 0.18f), segments: 44);

            // 3. Thin remaining-time progress arc tucked cleanly between core and target ring.
            float remDeg = Mathf.Clamp01(1f - p) * 360f;
            if (remDeg > 2f)
                mb.AddArc(c, CoreRadius + 5.8f, 1.8f, -90f, remDeg, new Color(1f, 0.96f, 0.97f, 0.72f));

            // 4. Crisp target ring (r = 46 px) + subtle outer halo + 4 sleek knife-ticks (zero noisy spokes!).
            Color targetCol = inSweet ? RingPerfectFlare : Color.Lerp(accentSoft, Color.white, 0.52f);
            mb.AddRing(c, TargetRadius, inSweet ? 10.5f : 6.5f, WithAlpha(inSweet ? RingPerfectGold : accent, inSweet ? 0.36f : 0.20f), segments: 56);
            mb.AddRing(c, TargetRadius, inSweet ? 3.2f : 2.3f, WithAlpha(targetCol, inSweet ? 1.0f : 0.92f), segments: 56);

            float tickIn = TargetRadius - 5f;
            float tickOut = TargetRadius + (inSweet ? 9.5f : 6.5f);
            Color tickCol = WithAlpha(inSweet ? RingPerfectFlare : accentSoft, 0.90f);
            const float D = 0.70710678f;
            mb.AddLine(c + new Vector2(D * tickIn, D * tickIn), c + new Vector2(D * tickOut, D * tickOut), 1.9f, tickCol);
            mb.AddLine(c + new Vector2(-D * tickIn, D * tickIn), c + new Vector2(-D * tickOut, D * tickOut), 1.9f, tickCol);
            mb.AddLine(c + new Vector2(D * tickIn, -D * tickIn), c + new Vector2(D * tickOut, -D * tickOut), 1.9f, tickCol);
            mb.AddLine(c + new Vector2(-D * tickIn, -D * tickIn), c + new Vector2(-D * tickOut, -D * tickOut), 1.9f, tickCol);

            // 5. Uniform-speed shrinking approach ring (matching QteTrialOverlay: bloom + dark edge + crisp core).
            float pxPerUnit = (ApproachStartRadius - TargetRadius) / sweet;
            float approachR = Mathf.Max(ApproachMinRadius, TargetRadius + (sweet - p) * pxPerUnit);
            Color approachCol = late
                ? RingLateCrimson
                : (inSweet ? RingPerfectGold : RingApproachIce);

            mb.AddRing(c, approachR, 8.5f, WithAlpha(approachCol, inSweet ? 0.34f : 0.18f), segments: 64);
            mb.AddRing(c, approachR, 5.0f, WithAlpha(DarkOutline, 0.44f), segments: 64);
            mb.AddRing(c, approachR, 3.0f, WithAlpha(approachCol, 0.98f), segments: 64);

            mb.Flush(mgc);
        }

        string FormatQteKeyLabel(QteKey key)
        {
            return key switch
            {
                QteKey.Q => FormatSlotBindLabel(0, "Q"),
                QteKey.W => FormatSlotBindLabel(1, "W"),
                QteKey.E => FormatSlotBindLabel(2, "E"),
                QteKey.D => FormatSlotBindLabel(3, "D"),
                QteKey.F => FormatSlotBindLabel(4, "F"),
                QteKey.R => FormatSlotBindLabel(5, "R"),
                QteKey.T => FormatSlotBindLabel(6, "T"),
                QteKey.Space => FormatActionBindLabel(ActionBinding.CameraCenter, "SPACE"),
                QteKey.C => FormatActionBindLabel(ActionBinding.RemovePortal, "C"),
                _ => "?",
            };
        }

        string FormatSlotBindLabel(int slot, string fallback)
        {
            var s = settings ?? GameSettings.Current;
            if (s == null) return fallback;
            string lbl = s.GetSlotBind(slot).FormatShort();
            return string.IsNullOrEmpty(lbl) ? fallback : lbl;
        }

        string FormatActionBindLabel(ActionBinding action, string fallback)
        {
            var s = settings ?? GameSettings.Current;
            if (s == null) return fallback;
            string lbl = s.GetActionBind(action).FormatShort();
            return string.IsNullOrEmpty(lbl) ? fallback : lbl;
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        static float Hash01(int n)
        {
            unchecked
            {
                uint x = (uint)n;
                x = (x ^ 61u) ^ (x >> 16);
                x += x << 3;
                x ^= x >> 4;
                x *= 0x27d4eb2du;
                x ^= x >> 15;
                return (x & 0xFFFFu) / 65535f;
            }
        }

        void Hide()
        {
            visible = false;
            vignetteAlpha = 0f;
            tunnelDarkness = 0f;
            deathLinesIntensity = 0f;
            hasDeathTargetScreen = false;
            hasCursorPullTether = false;
            cursorPullStrength = 0f;
            slashFlashRemaining = 0f;
            shockwaveRemaining = 0f;
            qteRingVisible = false;
            judgeFlashRemaining = 0f;
            shownWhisperText = null;
            shownKeyText = null;
            root.style.display = DisplayStyle.None;
            qteAnchor.style.display = DisplayStyle.None;
            whisperBox.style.display = DisplayStyle.None;
            qteJudgeLabel.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            fxCanvas.generateVisualContent -= DrawAtmosphereFx;
            qteRingCanvas.generateVisualContent -= DrawQteRing;
            root.RemoveFromHierarchy();
        }
    }
}
