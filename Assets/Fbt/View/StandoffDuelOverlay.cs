using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic cinematic UI Toolkit overlay for interactive two-player reaction standoff duels
    /// driven by <see cref="IStandoffDuelProvider"/> (mounted on <see cref="GameHud"/>).
    /// Renders Bakumatsu letterbox bars, crimson-indigo tension vignette, cold silver-white bluff glints,
    /// the scarlet true-flash slash stamp, and crisp outcome calligraphy.
    /// </summary>
    internal sealed class StandoffDuelOverlay
    {
        readonly VisualElement root;
        readonly VisualElement canvas;
        readonly VisualElement topBar;
        readonly VisualElement bottomBar;
        readonly VisualElement centerStamp;
        readonly Label stampKanji;
        readonly Label stampTitle;
        readonly VisualElement reactionBarBg;
        readonly VisualElement reactionBarFill;
        readonly VisualElement promptPlate;
        readonly Label promptLabel;
        readonly Label subPromptLabel;

        bool visible;
        StandoffDuelPhase lastPhase;
        int lastBluffSeq;
        float bluffGlintRemaining;
        float trueFlashBurst;
        float letterboxT;
        StandoffDuelState current;

        const float BluffGlintDuration = 0.24f;
        const float MaxLetterboxHeight = 56f;

        public bool IsActive => visible;

        public StandoffDuelOverlay(VisualElement parent)
        {
            // Never use UsageHints.GroupTransform on display-toggled roots with nested DynamicTransform children.
            root = new VisualElement { name = "standoff-duel-overlay", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicColor };
            root.StretchToParentSize();
            root.style.display = DisplayStyle.None;
            root.style.overflow = Overflow.Hidden;

            canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            canvas.StretchToParentSize();
            canvas.generateVisualContent += DrawBackdropAndFlashes;
            root.Add(canvas);

            topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.style.position = Position.Absolute;
            topBar.style.left = 0f;
            topBar.style.right = 0f;
            topBar.style.top = 0f;
            topBar.style.height = 0f;
            topBar.style.backgroundColor = new Color(0.02f, 0.01f, 0.02f, 0.94f);
            topBar.style.borderBottomWidth = 2f;
            topBar.style.borderBottomColor = new Color(0.76f, 0.09f, 0.12f, 0.85f);
            root.Add(topBar);

            bottomBar = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomBar.style.position = Position.Absolute;
            bottomBar.style.left = 0f;
            bottomBar.style.right = 0f;
            bottomBar.style.bottom = 0f;
            bottomBar.style.height = 0f;
            bottomBar.style.backgroundColor = new Color(0.02f, 0.01f, 0.02f, 0.94f);
            bottomBar.style.borderTopWidth = 2f;
            bottomBar.style.borderTopColor = new Color(0.76f, 0.09f, 0.12f, 0.85f);
            root.Add(bottomBar);

            centerStamp = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform | UsageHints.DynamicColor };
            centerStamp.style.position = Position.Absolute;
            centerStamp.style.left = 0f;
            centerStamp.style.right = 0f;
            centerStamp.style.top = Length.Percent(20f);
            centerStamp.style.alignItems = Align.Center;
            centerStamp.style.justifyContent = Justify.Center;
            centerStamp.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));

            stampKanji = new Label { pickingMode = PickingMode.Ignore };
            stampKanji.style.fontSize = 44f;
            stampKanji.style.unityFontStyleAndWeight = FontStyle.Bold;
            stampKanji.style.letterSpacing = 6f;
            stampKanji.style.color = new Color(1f, 0.18f, 0.14f, 1f);
            stampKanji.style.textShadow = new TextShadow { offset = new Vector2(0f, 3f), blurRadius = 10f, color = new Color(0f, 0f, 0f, 0.95f) };
            centerStamp.Add(stampKanji);

            stampTitle = new Label { pickingMode = PickingMode.Ignore };
            stampTitle.style.fontSize = 28f;
            stampTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            stampTitle.style.letterSpacing = 3.2f;
            stampTitle.style.marginTop = -4f;
            stampTitle.style.color = new Color(1f, 0.96f, 0.92f, 1f);
            stampTitle.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 8f, color = new Color(0f, 0f, 0f, 0.95f) };
            centerStamp.Add(stampTitle);

            reactionBarBg = new VisualElement { pickingMode = PickingMode.Ignore };
            reactionBarBg.style.width = 280f;
            reactionBarBg.style.height = 6f;
            reactionBarBg.style.marginTop = 8f;
            reactionBarBg.style.backgroundColor = new Color(0.08f, 0.02f, 0.03f, 0.85f);
            reactionBarBg.style.borderLeftWidth = 1f;
            reactionBarBg.style.borderRightWidth = 1f;
            reactionBarBg.style.borderTopWidth = 1f;
            reactionBarBg.style.borderBottomWidth = 1f;
            reactionBarBg.style.borderLeftColor = new Color(1f, 0.25f, 0.20f, 0.8f);
            reactionBarBg.style.borderRightColor = new Color(1f, 0.25f, 0.20f, 0.8f);
            reactionBarBg.style.borderTopColor = new Color(1f, 0.25f, 0.20f, 0.8f);
            reactionBarBg.style.borderBottomColor = new Color(1f, 0.25f, 0.20f, 0.8f);

            reactionBarFill = new VisualElement { pickingMode = PickingMode.Ignore };
            reactionBarFill.style.height = Length.Percent(100f);
            reactionBarFill.style.width = Length.Percent(100f);
            reactionBarFill.style.backgroundColor = new Color(1f, 0.22f, 0.16f, 1f);
            reactionBarBg.Add(reactionBarFill);
            centerStamp.Add(reactionBarBg);
            root.Add(centerStamp);

            promptPlate = new VisualElement { pickingMode = PickingMode.Ignore };
            promptPlate.style.position = Position.Absolute;
            promptPlate.style.left = Length.Percent(50f);
            promptPlate.style.bottom = 74f;
            promptPlate.style.translate = new Translate(Length.Percent(-50f), 0f);
            promptPlate.style.paddingLeft = 22f;
            promptPlate.style.paddingRight = 22f;
            promptPlate.style.paddingTop = 8f;
            promptPlate.style.paddingBottom = 8f;
            promptPlate.style.backgroundColor = new Color(0.05f, 0.02f, 0.03f, 0.88f);
            promptPlate.style.borderLeftWidth = 3f;
            promptPlate.style.borderRightWidth = 3f;
            promptPlate.style.borderTopWidth = 1f;
            promptPlate.style.borderBottomWidth = 1f;
            promptPlate.style.borderLeftColor = new Color(0.88f, 0.14f, 0.16f, 0.95f);
            promptPlate.style.borderRightColor = new Color(0.88f, 0.14f, 0.16f, 0.95f);
            promptPlate.style.borderTopColor = new Color(0.42f, 0.08f, 0.10f, 0.65f);
            promptPlate.style.borderBottomColor = new Color(0.42f, 0.08f, 0.10f, 0.65f);
            promptPlate.style.alignItems = Align.Center;

            promptLabel = new Label { pickingMode = PickingMode.Ignore };
            promptLabel.style.fontSize = 15f;
            promptLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            promptLabel.style.letterSpacing = 1.1f;
            promptLabel.style.color = new Color(0.98f, 0.94f, 0.90f, 0.98f);
            promptPlate.Add(promptLabel);

            subPromptLabel = new Label { pickingMode = PickingMode.Ignore };
            subPromptLabel.style.fontSize = 12f;
            subPromptLabel.style.marginTop = 2f;
            subPromptLabel.style.color = new Color(0.84f, 0.72f, 0.70f, 0.92f);
            promptPlate.Add(subPromptLabel);

            root.Add(promptPlate);
            parent?.Add(root);
        }

        public void Dispose()
        {
            Hide();
            root.RemoveFromHierarchy();
        }

        public static bool TryFindActiveState(Simulation world, Unit unit, out StandoffDuelState state)
        {
            if (world != null && unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i] is IStandoffDuelProvider p
                        && p.IsStandoffDuelActive(world, unit)
                        && p.TryGetStandoffDuelState(world, unit, out state)
                        && state.IsActive)
                        return true;
                }
                for (int i = 0; i < unit.Modifiers.Count; i++)
                {
                    if (unit.Modifiers[i] is IStandoffDuelProvider p
                        && p.IsStandoffDuelActive(world, unit)
                        && p.TryGetStandoffDuelState(world, unit, out state)
                        && state.IsActive)
                        return true;
                }
            }
            state = default;
            return false;
        }

        public void Update(Simulation world, Unit own, bool suppress)
        {
            if (suppress || !TryFindActiveState(world, own, out var st))
            {
                Hide();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            bool entered = !visible;
            visible = true;
            HudChrome.SetDisplay(root, DisplayStyle.Flex);

            if (entered)
            {
                lastPhase = StandoffDuelPhase.None;
                lastBluffSeq = st.BluffSeq;
                bluffGlintRemaining = 0f;
                trueFlashBurst = 0f;
            }

            if (st.BluffSeq != lastBluffSeq)
            {
                lastBluffSeq = st.BluffSeq;
                bluffGlintRemaining = BluffGlintDuration;
            }
            if (st.Phase == StandoffDuelPhase.Flash && lastPhase != StandoffDuelPhase.Flash)
                trueFlashBurst = 1f;

            lastPhase = st.Phase;
            current = st;

            if (bluffGlintRemaining > 0f)
                bluffGlintRemaining = Mathf.Max(0f, bluffGlintRemaining - dt);
            if (trueFlashBurst > 0f)
                trueFlashBurst = Mathf.Max(0f, trueFlashBurst - dt * 3.4f);

            float targetBar = st.Phase == StandoffDuelPhase.Resolved && st.PhaseElapsed > 0.65f ? 0f : 1f;
            letterboxT = Mathf.MoveTowards(letterboxT, targetBar, dt * 8f);
            float barH = MaxLetterboxHeight * Mathf.SmoothStep(0f, 1f, letterboxT);
            topBar.style.height = barH;
            bottomBar.style.height = barH;

            UpdateStampAndPrompts(st);
            canvas.MarkDirtyRepaint();
        }

        void UpdateStampAndPrompts(in StandoffDuelState st)
        {
            if (st.Phase == StandoffDuelPhase.Waiting)
            {
                HudChrome.SetDisplay(reactionBarBg, DisplayStyle.None);
                HudChrome.SetDisplay(promptPlate, DisplayStyle.Flex);

                if (bluffGlintRemaining > 0f)
                {
                    stampKanji.text = "閃";
                    stampKanji.style.color = new Color(0.92f, 0.96f, 1f, 0.95f);
                    stampTitle.text = st.IsCaster ? "БЛЕФ!" : "…!";
                    stampTitle.style.color = new Color(0.86f, 0.93f, 1f, 0.95f);
                    float s = Mathf.Lerp(1.0f, 1.22f, bluffGlintRemaining / BluffGlintDuration);
                    centerStamp.style.scale = new Scale(new Vector3(s, s, 1f));
                    centerStamp.style.opacity = 1f;
                }
                else if (st.InputGraceRemaining > 1e-4f)
                {
                    stampKanji.text = "対峙";
                    stampKanji.style.color = new Color(0.86f, 0.82f, 0.84f, 0.72f);
                    stampTitle.text = "ПРИГОТОВЬСЯ…";
                    stampTitle.style.color = new Color(0.94f, 0.90f, 0.88f, 0.84f);
                    centerStamp.style.scale = new Scale(Vector3.one);
                    centerStamp.style.opacity = 0.85f;
                }
                else
                {
                    stampKanji.text = "対峙";
                    stampKanji.style.color = new Color(0.86f, 0.14f, 0.16f, 0.78f);
                    stampTitle.text = "ЖДИ АЛУЮ ВСПЫШКУ";
                    stampTitle.style.color = new Color(0.94f, 0.88f, 0.86f, 0.86f);
                    float pulse = 1f + 0.025f * Mathf.Sin(Time.unscaledTime * 7f);
                    centerStamp.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
                    centerStamp.style.opacity = 0.90f;
                }

                if (st.IsCaster)
                {
                    string bluffPart = st.BluffsRemaining > 0
                        ? $"[ПКМ / W / E] БЛЕФ ({st.BluffsRemaining}/{st.BluffsMax})   ·   "
                        : "БЛЕФЫ ИСЧЕРПАНЫ   ·   ";
                    promptLabel.text = $"{bluffPart}[ЛКМ / ПРОБЕЛ / G] РУБИТЬ ПО ВСПЫШКЕ";
                    subPromptLabel.text = st.InputGraceRemaining > 1e-4f
                        ? "ЗАЩИТА ОТ СЛУЧАЙНОГО НАЖАТИЯ…"
                        : st.CasterEarlyFlinch
                            ? "НЕРВЫ СДАЛИ! БЛЕФЫ СОРВАНЫ (+0,22 с · ЕЩЁ ОШИБКА = ОТБИВ)"
                            : "Спровоцируй врага белым блефом или перебей его на алой вспышке";
                    subPromptLabel.style.color = st.CasterEarlyFlinch
                        ? new Color(1f, 0.72f, 0.24f, 0.98f)
                        : new Color(0.86f, 0.74f, 0.72f, 0.92f);
                }
                else
                {
                    promptLabel.text = "[ПРОБЕЛ] ОТБИТЬ ПО АЛОЙ ВСПЫШКЕ";
                    subPromptLabel.text = st.InputGraceRemaining > 1e-4f
                        ? "ЗАЩИТА ОТ СЛУЧАЙНОГО НАЖАТИЯ · КЛИКИ МЫШИ И СКИЛЛЫ НЕ ДАЮТ ФАЛЬСТАРТ"
                        : "ЖМИ ТОЛЬКО [ПРОБЕЛ] НА АЛУЮ ВСПЫШКУ · БЕЛЫЙ БЛИК — БЛЕФ ОКАДЫ!";
                    subPromptLabel.style.color = st.InputGraceRemaining > 1e-4f
                        ? new Color(0.76f, 0.92f, 1f, 0.95f)
                        : new Color(1f, 0.78f, 0.74f, 0.95f);
                }
            }
            else if (st.Phase == StandoffDuelPhase.Flash)
            {
                HudChrome.SetDisplay(reactionBarBg, DisplayStyle.Flex);
                HudChrome.SetDisplay(promptPlate, DisplayStyle.Flex);

                float frac = st.PhaseDuration > 1e-4f
                    ? Mathf.Clamp01(1f - st.PhaseElapsed / st.PhaseDuration)
                    : 0f;
                reactionBarFill.style.width = Length.Percent(frac * 100f);

                stampKanji.text = "天誅!";
                stampKanji.style.color = new Color(1f, 0.16f, 0.12f, 1f);
                stampTitle.text = st.IsCaster ? "РУБИ!" : "ОТБИТЬ!";
                stampTitle.style.color = Color.white;
                float punch = Mathf.Lerp(1.06f, 1.38f, trueFlashBurst);
                centerStamp.style.scale = new Scale(new Vector3(punch, punch, 1f));
                centerStamp.style.opacity = 1f;

                bool selfReacted = st.IsCaster ? st.CasterReacted : st.VictimReacted;
                promptLabel.text = selfReacted
                    ? "УДАР ЗАФИКСИРОВАН!"
                    : (st.IsCaster ? "ЖМИ ЛКМ / ПРОБЕЛ / G!" : "ЖМИ [ПРОБЕЛ]!");
                subPromptLabel.text = selfReacted
                    ? string.Empty
                    : (st.IsCaster
                        ? (st.CasterEarlyFlinch ? "ОШИБКА (+0,22 с) — ЖМИ УДАР!" : "НЕ ЖМИ БЛЕФ НА ВСПЫШКЕ — ПОЛУЧИШЬ ШТРАФ!")
                        : "НЕ НАЖИМАЙ ДРУГИЕ КЛАВИШИ — ПРОМАХ = МГНОВЕННЫЙ ПАНИШ!");
                subPromptLabel.style.color = new Color(1f, 0.78f, 0.42f, 0.96f);
            }
            else // Resolved
            {
                HudChrome.SetDisplay(reactionBarBg, DisplayStyle.None);
                HudChrome.SetDisplay(promptPlate, DisplayStyle.None);

                switch (st.Outcome)
                {
                    case StandoffDuelOutcome.VictimFalseStart:
                        stampKanji.text = "始末剣";
                        stampKanji.style.color = new Color(1f, 0.22f, 0.14f, 1f);
                        stampTitle.text = "ФАЛЬСТАРТ · ПОЙМАН!";
                        stampTitle.style.color = new Color(1f, 0.88f, 0.42f, 1f);
                        break;
                    case StandoffDuelOutcome.CasterWon:
                        stampKanji.text = "始末剣";
                        stampKanji.style.color = new Color(1f, 0.14f, 0.14f, 1f);
                        stampTitle.text = "СИМАЦУКЭН!";
                        stampTitle.style.color = Color.white;
                        break;
                    case StandoffDuelOutcome.Clash:
                        stampKanji.text = "鍔迫";
                        stampKanji.style.color = new Color(1f, 0.78f, 0.22f, 1f);
                        stampTitle.text = "КЛЭШ КЛИНКОВ!";
                        stampTitle.style.color = new Color(1f, 0.95f, 0.78f, 1f);
                        break;
                    case StandoffDuelOutcome.VictimWon:
                        stampKanji.text = "見切";
                        stampKanji.style.color = new Color(0.58f, 0.88f, 1f, 1f);
                        stampTitle.text = st.IsCaster ? "ОТБИТО · ПРИЁМ УКРАДЕН" : "ОТБИТО!";
                        stampTitle.style.color = Color.white;
                        break;
                    default:
                        stampKanji.text = string.Empty;
                        stampTitle.text = string.Empty;
                        break;
                }

                float fade = st.PhaseDuration > 1e-4f
                    ? Mathf.Clamp01(1f - Mathf.Max(0f, (st.PhaseElapsed - 0.55f) / Mathf.Max(0.1f, st.PhaseDuration - 0.55f)))
                    : 1f;
                float pop = st.PhaseElapsed < 0.12f ? Mathf.Lerp(1.32f, 1.04f, st.PhaseElapsed / 0.12f) : 1.04f;
                centerStamp.style.scale = new Scale(new Vector3(pop, pop, 1f));
                centerStamp.style.opacity = fade;
            }
        }

        void DrawBackdropAndFlashes(MeshGenerationContext mgc)
        {
            if (!visible) return;
            var rect = canvas.contentRect;
            if (rect.width <= 4f || rect.height <= 4f) return;
            var p = mgc.painter2D;

            // 1. FGO Arcade smoky charcoal-indigo darkness & layered vignette framing seated Okada in Stage 1
            float tension = current.Phase == StandoffDuelPhase.Waiting
                ? Mathf.Clamp01(0.55f + 0.45f * (current.PhaseElapsed / Mathf.Max(0.5f, current.PhaseDuration)))
                : current.Phase == StandoffDuelPhase.Flash ? 1.0f : 0.25f;
            float minDim = Mathf.Min(rect.width, rect.height);
            if (current.Phase == StandoffDuelPhase.Waiting || current.Phase == StandoffDuelPhase.Flash)
            {
                // Soft outer smoky gloom rings fading inward toward the center spotlight on seated Okada
                float[] ringWidths = { minDim * 0.42f, minDim * 0.26f, minDim * 0.14f };
                float[] ringAlphas = { 0.26f, 0.34f, 0.48f };
                for (int r = 0; r < ringWidths.Length; r++)
                {
                    Color ringCol = current.Phase == StandoffDuelPhase.Flash && r == 2
                        ? new Color(0.62f, 0.04f, 0.06f, 0.46f)
                        : new Color(0.03f, 0.025f, 0.04f, ringAlphas[r] * tension);
                    p.strokeColor = ringCol;
                    p.lineWidth = ringWidths[r];
                    p.BeginPath();
                    p.MoveTo(new Vector2(0f, 0f));
                    p.LineTo(new Vector2(rect.width, 0f));
                    p.LineTo(new Vector2(rect.width, rect.height));
                    p.LineTo(new Vector2(0f, rect.height));
                    p.ClosePath();
                    p.Stroke();
                }
            }
            else
            {
                // Subtle residual border during the brief outcome banner
                p.strokeColor = new Color(0.14f, 0.01f, 0.03f, 0.28f * tension);
                p.lineWidth = minDim * 0.10f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(rect.width, 0f));
                p.LineTo(new Vector2(rect.width, rect.height));
                p.LineTo(new Vector2(0f, rect.height));
                p.ClosePath();
                p.Stroke();
            }

            // 2. Cold silver-white diagonal bluff glint (unmistakably distinct from scarlet true flash)
            if (bluffGlintRemaining > 0f)
            {
                float u = bluffGlintRemaining / BluffGlintDuration;
                float a = u * u * 0.72f;
                p.strokeColor = new Color(0.84f, 0.92f, 1f, a);
                p.lineWidth = Mathf.Lerp(2f, 12f, u);
                p.BeginPath();
                p.MoveTo(new Vector2(rect.width * 0.22f, rect.height * 0.44f));
                p.LineTo(new Vector2(rect.width * 0.78f, rect.height * 0.30f));
                p.Stroke();
            }

            // 3. Explosive scarlet true-flash slash across the whole screen!
            if (current.Phase == StandoffDuelPhase.Flash || trueFlashBurst > 0.01f)
            {
                float burst = Mathf.Max(trueFlashBurst, current.Phase == StandoffDuelPhase.Flash ? 0.28f : 0f);
                p.fillColor = new Color(0.95f, 0.06f, 0.08f, trueFlashBurst * 0.36f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(rect.width, 0f));
                p.LineTo(new Vector2(rect.width, rect.height));
                p.LineTo(new Vector2(0f, rect.height));
                p.ClosePath();
                p.Fill();

                // Razor crimson-white diagonal slash line
                p.strokeColor = new Color(1f, 0.14f, 0.10f, burst * 0.92f);
                p.lineWidth = Mathf.Lerp(6f, 34f, burst);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, rect.height * 0.62f));
                p.LineTo(new Vector2(rect.width, rect.height * 0.28f));
                p.Stroke();

                p.strokeColor = new Color(1f, 0.96f, 0.90f, burst * 0.95f);
                p.lineWidth = Mathf.Lerp(2f, 9f, burst);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, rect.height * 0.62f));
                p.LineTo(new Vector2(rect.width, rect.height * 0.28f));
                p.Stroke();
            }
        }

        void Hide()
        {
            if (!visible) return;
            visible = false;
            lastPhase = StandoffDuelPhase.None;
            bluffGlintRemaining = 0f;
            trueFlashBurst = 0f;
            letterboxT = 0f;
            HudChrome.SetDisplay(root, DisplayStyle.None);
        }
    }
}
