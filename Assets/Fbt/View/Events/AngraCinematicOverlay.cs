using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Full-screen non-blocking HUD atmosphere and intro cinematic overlay for the Stage 5
    /// «Призыв Ангра Майнью» event:
    /// <list type="bullet">
    /// <item>Smooth radial cinema lens vignette (no boxy flat edge rectangles), softly breathing
    /// in crimson-obsidian during active Grail combat and deepening during the 8.0 s awakening movie.</item>
    /// <item>During the 8.0 s intro (<see cref="Simulation.IsAngraIntroActive"/>): cinematic letterbox bars,
    /// spasm flashes synced to each hard cut, brief crimson-black scene wipe at <c>7.05 s</c> covering the
    /// Theater → eclipsed Fuyuki handoff, and staged Russian captions + «АНГРА МАЙНЬЮ» title reveal.</item>
    /// </list>
    /// </summary>
    public sealed class AngraCinematicOverlay
    {
        const float MaxLetterboxHeight = 68f;
        const int VignetteSize = 128;

        static Texture2D sharedVignetteTex;
        static bool reloadHooked;

        readonly VisualElement layer;
        readonly VisualElement radialVigEl;
        readonly VisualElement topBar, bottomBar;
        readonly VisualElement flashEl;
        readonly VisualElement transitionWipeEl;
        readonly VisualElement captionWrap;
        readonly Label subtitleLabel;
        readonly Label titleLabel;
        readonly Label subTitleDetail;

        bool visible;
        int shownStage = -1;

        public AngraCinematicOverlay(VisualElement root)
        {
            if (root == null) return;
            var host = root.Q("hud-root") ?? root;

            layer = new VisualElement { name = "angra-cinematic-overlay", pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = 0; layer.style.right = 0; layer.style.top = 0; layer.style.bottom = 0;
            layer.style.display = DisplayStyle.None;

            // Smooth radial cinema vignette (zero hard rectangle seams)
            radialVigEl = new VisualElement { pickingMode = PickingMode.Ignore };
            radialVigEl.style.position = Position.Absolute;
            radialVigEl.style.left = 0; radialVigEl.style.right = 0; radialVigEl.style.top = 0; radialVigEl.style.bottom = 0;
            radialVigEl.style.backgroundImage = new StyleBackground(GetOrCreateVignetteTexture());
            radialVigEl.style.unityBackgroundImageTintColor = new Color(0.08f, 0.006f, 0.014f, 0.45f);
            layer.Add(radialVigEl);

            // Crimson spasm / shockwave flash veil
            flashEl = new VisualElement { pickingMode = PickingMode.Ignore };
            flashEl.style.position = Position.Absolute;
            flashEl.style.left = 0; flashEl.style.right = 0; flashEl.style.top = 0; flashEl.style.bottom = 0;
            flashEl.style.backgroundColor = new Color(0.55f, 0.02f, 0.05f, 0f);
            layer.Add(flashEl);

            // Brief crimson-black scene transition veil covering the 7.05 s Theater -> Fuyuki cut
            transitionWipeEl = new VisualElement { pickingMode = PickingMode.Ignore };
            transitionWipeEl.style.position = Position.Absolute;
            transitionWipeEl.style.left = 0; transitionWipeEl.style.right = 0; transitionWipeEl.style.top = 0; transitionWipeEl.style.bottom = 0;
            transitionWipeEl.style.backgroundColor = new Color(0.02f, 0.002f, 0.006f, 0f);
            layer.Add(transitionWipeEl);

            // Cinematic letterbox bars
            topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.style.position = Position.Absolute;
            topBar.style.left = 0; topBar.style.right = 0; topBar.style.top = 0;
            topBar.style.height = 0;
            topBar.style.backgroundColor = new Color(0.010f, 0.002f, 0.005f, 0.98f);
            layer.Add(topBar);

            bottomBar = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomBar.style.position = Position.Absolute;
            bottomBar.style.left = 0; bottomBar.style.right = 0; bottomBar.style.bottom = 0;
            bottomBar.style.height = 0;
            bottomBar.style.backgroundColor = new Color(0.010f, 0.002f, 0.005f, 0.98f);
            layer.Add(bottomBar);

            // Narrative subtitle / dramatic Angra Mainyu reveal title
            captionWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            captionWrap.style.position = Position.Absolute;
            captionWrap.style.left = 0; captionWrap.style.right = 0;
            captionWrap.style.bottom = 86;
            captionWrap.style.alignItems = Align.Center;
            captionWrap.style.justifyContent = Justify.Center;

            subtitleLabel = new Label { pickingMode = PickingMode.Ignore };
            subtitleLabel.style.fontSize = 19f;
            subtitleLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            subtitleLabel.style.color = new Color(0.95f, 0.80f, 0.82f, 1f);
            subtitleLabel.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 2f),
                blurRadius = 8f,
                color = new Color(0.02f, 0f, 0.01f, 0.98f),
            };
            captionWrap.Add(subtitleLabel);

            titleLabel = new Label { pickingMode = PickingMode.Ignore };
            titleLabel.style.fontSize = 40f;
            titleLabel.style.letterSpacing = 8f;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.color = new Color(0.98f, 0.14f, 0.20f, 1f);
            titleLabel.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 4f),
                blurRadius = 16f,
                color = new Color(0f, 0f, 0f, 0.98f),
            };
            titleLabel.style.display = DisplayStyle.None;
            captionWrap.Add(titleLabel);

            subTitleDetail = new Label { pickingMode = PickingMode.Ignore };
            subTitleDetail.style.fontSize = 13f;
            subTitleDetail.style.letterSpacing = 5.5f;
            subTitleDetail.style.unityFontStyleAndWeight = FontStyle.Bold;
            subTitleDetail.style.color = new Color(0.90f, 0.68f, 0.72f, 0.96f);
            subTitleDetail.style.marginTop = 5;
            subTitleDetail.style.display = DisplayStyle.None;
            captionWrap.Add(subTitleDetail);

            layer.Add(captionWrap);

            var lobbyEl = host.Q("lobby");
            int idx = lobbyEl != null ? host.IndexOf(lobbyEl) : host.childCount;
            host.Insert(idx, layer);
        }

        public void Update(Simulation world)
        {
            if (layer == null) return;
            var ev = world?.Rounds.AngraMainyu;
            bool inBuy = world != null && world.Rounds.Enabled && world.Rounds.InBuyPhase;
            bool briefing = world != null && world.IsEventBriefingPaused;
            bool bossActive = ev != null && ev.Active && ev.BossAlive && !inBuy && !briefing;

            if (!bossActive)
            {
                if (visible)
                {
                    visible = false;
                    shownStage = -1;
                    HudChrome.SetDisplay(layer, DisplayStyle.None);
                }
                return;
            }

            if (!visible)
            {
                visible = true;
                HudChrome.SetDisplay(layer, DisplayStyle.Flex);
            }

            float now = Time.unscaledTime;
            bool intro = ev.IntroRemaining > 0.001f;
            float introElapsed = intro
                ? Mathf.Clamp(AngraMainyuEventState.IntroDuration - ev.IntroRemaining, 0f, AngraMainyuEventState.IntroDuration)
                : AngraMainyuEventState.IntroDuration;

            // 1) Letterbox height (crisp ease-in 0..0.38 s, smooth ease-out 7.25..8.00 s)
            float letterboxT = 0f;
            if (intro)
            {
                float fadeIn = Mathf.Clamp01(introElapsed / 0.38f);
                float fadeOut = 1f - Mathf.Clamp01((introElapsed - 7.25f) / 0.75f);
                letterboxT = ViewRuntimeUtils.SmoothStep01(Mathf.Min(fadeIn, fadeOut));
            }
            float barH = MaxLetterboxHeight * letterboxT;
            topBar.style.height = barH;
            bottomBar.style.height = barH;

            // 2) Smooth radial crimson-obsidian cinema lens vignette
            float heartbeat = 0.5f + 0.5f * Mathf.Sin(now * (ev.Phase3 ? 5.8f : ev.Phase2 ? 4.4f : 2.1f));
            float vigAlpha = intro
                ? Mathf.Lerp(0.55f, 0.88f, Mathf.Clamp01(introElapsed / 5.4f)) + heartbeat * 0.06f
                : (ev.Phase3 ? 0.68f : ev.Phase2 ? 0.58f : 0.38f) + heartbeat * (ev.Phase3 ? 0.14f : ev.Phase2 ? 0.12f : 0.06f);
            Color vigTint = ev.Phase3
                ? new Color(0.24f, 0.008f, 0.018f, vigAlpha)
                : ev.Phase2 || (intro && introElapsed >= 4.15f)
                    ? new Color(0.18f, 0.010f, 0.024f, vigAlpha)
                    : new Color(0.06f, 0.005f, 0.012f, vigAlpha);
            radialVigEl.style.unityBackgroundImageTintColor = vigTint;

            // 3) Crimson spasm / shockwave flash synced to the 5 hard cuts + Phase 3 Fuyuki Devour eruption
            float flashAlpha = 0f;
            if (intro)
            {
                flashAlpha = Mathf.Max(flashAlpha, SpasmPulse(introElapsed, 0.30f, 0.22f) * 0.18f);
                flashAlpha = Mathf.Max(flashAlpha, SpasmPulse(introElapsed, 1.45f, 0.24f) * 0.28f);
                flashAlpha = Mathf.Max(flashAlpha, SpasmPulse(introElapsed, 3.00f, 0.30f) * 0.42f);
                flashAlpha = Mathf.Max(flashAlpha, SpasmPulse(introElapsed, 4.15f, 0.36f) * 0.46f);
                flashAlpha = Mathf.Max(flashAlpha, SpasmPulse(introElapsed, 5.65f, 0.58f) * 0.72f);
            }
            else if (ev.Phase3 && ev.Phase3Elapsed < 1.2f)
            {
                flashAlpha = Mathf.Max(flashAlpha, SpasmPulse(ev.Phase3Elapsed, 0.04f, 0.68f) * 0.62f);
            }
            flashEl.style.backgroundColor = new Color(0.50f, 0.018f, 0.040f, flashAlpha);

            // 4) Brief crimson-black cut veil covering the exact 7.05 s Theater -> live eclipsed Fuyuki handoff
            float wipeAlpha = 0f;
            if (intro)
            {
                float dWipe = Mathf.Abs(introElapsed - AngraIntroTheaterView.TheaterEndTime);
                if (dWipe < 0.20f)
                    wipeAlpha = ViewRuntimeUtils.SmoothStep01(1f - dWipe / 0.20f) * 0.96f;
            }
            transitionWipeEl.style.backgroundColor = new Color(0.018f, 0.002f, 0.005f, wipeAlpha);

            // 5) Staged narrative captions & dramatic title synced to the 5 shots
            int stage = 0;
            float capAlpha = 0f;
            if (intro)
            {
                if (introElapsed >= 0.25f && introElapsed < 2.85f)
                {
                    stage = 1;
                    capAlpha = FadeWindow(introElapsed, 0.25f, 2.85f, 0.28f);
                }
                else if (introElapsed >= 3.05f && introElapsed < 5.45f)
                {
                    stage = 2;
                    capAlpha = FadeWindow(introElapsed, 3.05f, 5.45f, 0.26f);
                }
                else if (introElapsed >= 5.70f && introElapsed < 7.65f)
                {
                    stage = 3;
                    capAlpha = FadeWindow(introElapsed, 5.70f, 7.65f, 0.24f);
                }
            }
            else if (ev.Phase3 && ev.Phase3Elapsed < 2.85f)
            {
                stage = 4;
                capAlpha = FadeWindow(ev.Phase3Elapsed, 0.02f, 2.85f, 0.34f);
            }

            if (stage != shownStage)
            {
                shownStage = stage;
                HudChrome.SetDisplay(captionWrap, stage > 0);
                if (stage == 1)
                {
                    HudChrome.SetDisplay(subtitleLabel, true);
                    HudChrome.SetDisplay(titleLabel, false);
                    HudChrome.SetDisplay(subTitleDetail, false);
                    subtitleLabel.text = "«...Нет... оно разрывает меня изнутри...»";
                }
                else if (stage == 2)
                {
                    HudChrome.SetDisplay(subtitleLabel, true);
                    HudChrome.SetDisplay(titleLabel, false);
                    HudChrome.SetDisplay(subTitleDetail, false);
                    subtitleLabel.text = "Сосуд не выдерживает — Чёрный Грааль прорывается наружу...";
                }
                else if (stage == 3)
                {
                    HudChrome.SetDisplay(subtitleLabel, false);
                    HudChrome.SetDisplay(titleLabel, true);
                    HudChrome.SetDisplay(subTitleDetail, true);
                    titleLabel.text = "АНГРА МАЙНЬЮ";
                    subTitleDetail.text = "ВСЁ ЗЛО ЭТОГО МИРА";
                }
                else if (stage == 4)
                {
                    HudChrome.SetDisplay(subtitleLabel, false);
                    HudChrome.SetDisplay(titleLabel, true);
                    HudChrome.SetDisplay(subTitleDetail, true);
                    titleLabel.text = "ПОЖИРАНИЕ ФУЮКИ";
                    subTitleDetail.text = "ЩУПАЛЬЦА ПОГЛОЩАЮТ ВЕСЬ ГОРОД";
                }
            }

            if (stage > 0)
            {
                captionWrap.style.opacity = capAlpha;
                if (stage == 1 || stage == 2)
                {
                    float jitter = stage == 2 ? 1.5f : 0.7f;
                    subtitleLabel.style.translate = new Translate(
                        Mathf.Sin(now * 38f) * jitter,
                        Mathf.Cos(now * 31f) * jitter * 0.6f);
                }
            }
        }

        static Texture2D GetOrCreateVignetteTexture()
        {
            if (sharedVignetteTex != null) return sharedVignetteTex;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            var tex = new Texture2D(VignetteSize, VignetteSize, TextureFormat.RGBA32, false)
            {
                name = "AngraRadialVignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[VignetteSize * VignetteSize];
            for (int y = 0; y < VignetteSize; y++)
            {
                float ny = (y / (float)(VignetteSize - 1)) * 2f - 1f;
                for (int x = 0; x < VignetteSize; x++)
                {
                    float nx = (x / (float)(VignetteSize - 1)) * 2f - 1f;
                    // Smooth elliptical radial lens falloff (completely clear center, velvety deep corners)
                    float r = Mathf.Sqrt(nx * nx * 0.82f + ny * ny * 1.15f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 0.56f) / 0.68f));
                    a = a * a;
                    px[y * VignetteSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            sharedVignetteTex = tex;
            return sharedVignetteTex;
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(sharedVignetteTex);
            sharedVignetteTex = null;
        }

        static float SpasmPulse(float t, float peakAt, float width)
        {
            float d = t - peakAt;
            if (d < -0.04f || d > width) return 0f;
            if (d < 0f) return Mathf.Clamp01(1f + d / 0.04f);
            float u = 1f - d / width;
            return u * u;
        }

        static float FadeWindow(float t, float start, float end, float fade)
        {
            float a = Mathf.Clamp01((t - start) / fade);
            float b = Mathf.Clamp01((end - t) / fade);
            return ViewRuntimeUtils.SmoothStep01(Mathf.Min(a, b));
        }
    }
}
