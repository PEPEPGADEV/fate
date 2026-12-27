using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Heaven's Feel gothic-crimson world callout (sculpted obsidian-crimson blade crest with «КУШАТЬ»
    /// + soft Gaussian crimson aura + cascading echo chevron + 3D faceted barbed spearhead pointer) shown
    /// above visible devourable (Stages 1–2 <see cref="DarkSakuraDevourCorpse"/>) and raisable
    /// (Stage 3+ <see cref="DarkSakuraCorruption"/>) fallen Servant corpses whenever the local Dark Sakura
    /// Master's R ability is off cooldown.
    /// </summary>
    internal sealed class DarkSakuraCorpsePromptOverlay
    {
        const float AnchorHeightMeters = 0.74f;
        const float BlinkAngularSpeed = 10.5f; // ~0.60 s cycle (~1.67 blinks/sec)
        const float EchoPhaseLeadRad = 1.05f;
        const float BobAmplitudePx = 7.5f;
        const float OffscreenMarginPx = 116f;

        const float BannerWidthPx = 136f;
        const float BannerHeightPx = 34f;
        const float GlowPadX = 24f;
        const float GlowPadY = 16f;
        const float EchoWidthPx = 34f;
        const float EchoHeightPx = 11f;
        const float ArrowWidthPx = 44f;
        const float ArrowHeightPx = 28f;

        // Heaven's Feel Dark Sakura palette: pitch obsidian wine, venomous blood-crimson, antique Grail gold.
        static readonly Color ObsidianFillIn = new Color(0.036f, 0.008f, 0.018f, 0.96f);
        static readonly Color ObsidianFillOut = new Color(0.028f, 0.007f, 0.015f, 0.90f);
        static readonly Color TopSheenIn = new Color(0.62f, 0.05f, 0.11f, 0.24f);
        static readonly Color TopSheenOut = new Color(0.42f, 0.04f, 0.09f, 0.16f);

        static readonly Color RimCrimsonIn = new Color(0.96f, 0.11f, 0.20f, 1.00f);
        static readonly Color RimCrimsonOut = new Color(0.70f, 0.10f, 0.17f, 0.92f);
        static readonly Color FiligreeGoldIn = new Color(0.96f, 0.76f, 0.44f, 0.84f);
        static readonly Color FiligreeGoldOut = new Color(0.76f, 0.36f, 0.42f, 0.50f);
        static readonly Color GemGoldIn = new Color(1.00f, 0.88f, 0.58f, 1.00f);
        static readonly Color GemGoldOut = new Color(0.86f, 0.50f, 0.52f, 0.88f);
        static readonly Color OrnamentCrimsonIn = new Color(0.94f, 0.14f, 0.22f, 0.68f);
        static readonly Color OrnamentCrimsonOut = new Color(0.66f, 0.10f, 0.16f, 0.42f);

        static readonly Color TextIn = new Color(1.00f, 0.95f, 0.90f, 1.00f);
        static readonly Color TextOut = new Color(0.93f, 0.82f, 0.82f, 0.96f);

        static readonly Color ArrowLitIn = new Color(0.98f, 0.12f, 0.20f, 1.00f);
        static readonly Color ArrowShadeIn = new Color(0.56f, 0.025f, 0.08f, 1.00f);
        static readonly Color ArrowRidgeIn = new Color(1.00f, 0.88f, 0.60f, 0.98f);

        static readonly Color ArrowLitOut = new Color(0.76f, 0.10f, 0.18f, 0.96f);
        static readonly Color ArrowShadeOut = new Color(0.42f, 0.025f, 0.07f, 0.96f);
        static readonly Color ArrowRidgeOut = new Color(0.92f, 0.56f, 0.58f, 0.78f);

        static readonly Color GlowTintIn = new Color(0.95f, 0.08f, 0.17f, 0.88f);
        static readonly Color GlowTintOut = new Color(0.72f, 0.07f, 0.14f, 0.52f);
        static readonly Color DarkInk = new Color(0.028f, 0.004f, 0.011f, 0.98f);
        static readonly Color DropShadow = new Color(0.012f, 0.002f, 0.005f, 0.72f);

        static Texture2D sharedGlowTex;
        static bool reloadHooked;

        sealed class PromptItem
        {
            public VisualElement Anchor;
            public VisualElement Card;
            public VisualElement Banner;
            public VisualElement BannerGlow;
            public VisualElement BannerFrame;
            public Label Text;
            public VisualElement EchoChevron;
            public VisualElement MainArrow;

            public Action<MeshGenerationContext> DrawFrame;
            public Action<MeshGenerationContext> DrawEcho;
            public Action<MeshGenerationContext> DrawArrow;

            public bool Visible;
            public int InRangeState = -1;
            public Vector2 ShownPos = new Vector2(float.NaN, float.NaN);
            public float ShownBannerOpacity = -1f;
            public float ShownBannerScale = -1f;
            public float ShownGlowOpacity = -1f;
            public float ShownEchoOpacity = -1f;
            public float ShownEchoY = float.NaN;
            public float ShownArrowOpacity = -1f;
            public float ShownArrowScale = -1f;
        }

        readonly VisualElement host;
        readonly List<PromptItem> pool = new List<PromptItem>(8);
        float blinkClock;

        public DarkSakuraCorpsePromptOverlay(VisualElement root)
        {
            var hudRoot = root?.Q("hud-root") ?? root;
            if (hudRoot == null) return;

            host = new VisualElement
            {
                name = "dark-sakura-corpse-prompts",
                pickingMode = PickingMode.Ignore,
            };
            host.StretchToParentSize();
            host.style.overflow = Overflow.Hidden;
            host.style.display = DisplayStyle.None;

            // Place right above unit-bars / world overlays and below top/bottom HUD chrome & modals.
            var unitBars = hudRoot.Q("unit-bars");
            int insertIdx = unitBars != null ? hudRoot.IndexOf(unitBars) + 1 : Math.Min(2, hudRoot.childCount);
            hudRoot.Insert(insertIdx, host);
        }

        static Texture2D GetOrCreateGlowTexture()
        {
            if (sharedGlowTex != null) return sharedGlowTex;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            const int w = 128, h = 64;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    // Smooth super-elliptical horizontal diamond-capsule falloff (zero banding on any background)
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    float d = Mathf.Sqrt(ax * ax * 0.92f + ay * ay * 1.15f + ax * ay * 0.35f);
                    float a = Mathf.Exp(-d * d * 3.1f) * (1f - ViewRuntimeUtils.SmoothRange01(0.72f, 1.00f, d));
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            sharedGlowTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "DarkSakuraCorpsePromptGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            sharedGlowTex.SetPixels(px);
            sharedGlowTex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return sharedGlowTex;
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(sharedGlowTex);
            sharedGlowTex = null;
        }

        public void Dispose()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                var item = pool[i];
                if (item.BannerFrame != null && item.DrawFrame != null)
                    item.BannerFrame.generateVisualContent -= item.DrawFrame;
                if (item.EchoChevron != null && item.DrawEcho != null)
                    item.EchoChevron.generateVisualContent -= item.DrawEcho;
                if (item.MainArrow != null && item.DrawArrow != null)
                    item.MainArrow.generateVisualContent -= item.DrawArrow;
            }
            pool.Clear();
            host?.RemoveFromHierarchy();
            DisposeSharedAssets();
        }

        public void HideAll()
        {
            if (host == null) return;
            HudChrome.SetDisplay(host, DisplayStyle.None);
            for (int i = 0; i < pool.Count; i++)
                SetItemVisible(pool[i], false);
        }

        public void Update(IPanel panel, Camera cam, Simulation world, Unit own, UnitViews views, bool hidden)
        {
            if (host == null) return;
            if (hidden || panel == null || cam == null || world == null || own == null || !own.IsAlive || views == null)
            {
                HideAll();
                return;
            }

            if (world.Rounds.Duel.IsTriadArena
                || world.Rounds.TohnoMansionEvent.Active
                || world.IsInVoidTrial(own)
                || own.AreMasterAbilitiesRevoked)
            {
                HideAll();
                return;
            }

            var ownMaster = world.GetMaster(own);
            if (ownMaster == null
                || ownMaster.Loadout != Loadouts.DarkSakura
                || ownMaster.MasterState == MasterState.Downed)
            {
                HideAll();
                return;
            }

            bool useCorruption = world.Rounds.AngraMainyu.IsGrailCorruptionUnlocked;
            DarkSakuraCorruption corr = useCorruption ? DarkSakuraCorruption.Of(ownMaster) : null;
            DarkSakuraDevourCorpse devour = !useCorruption ? DarkSakuraDevourCorpse.Of(ownMaster) : null;
            Ability activeR = useCorruption ? (Ability)corr : devour;
            if (activeR == null
                || ownMaster.Casting == activeR
                || world.IsMasterAbilityLockedInDuel(ownMaster, activeR)
                || !activeR.IsReadyFor(world, ownMaster))
            {
                HideAll();
                return;
            }

            activeR.GetDisplayedCooldown(world, ownMaster, out float displayedCd, out _);
            if (displayedCd > 1e-4f)
            {
                HideAll();
                return;
            }

            if (!world.IsSimulationPaused)
                blinkClock += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            float phase = blinkClock * BlinkAngularSpeed;
            float castRange = useCorruption ? corr.CastRange : devour.CastRange;
            float castRangeSq = castRange * castRange;
            var hostRect = host.contentRect;
            bool checkBounds = hostRect.width > 1f && hostRect.height > 1f;

            int used = 0;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.IsAlive || u.Kind != UnitKind.Hero || u.CorpseDevoured) continue;

                bool eligible = useCorruption
                    ? corr.IsRaisableCorpse(world, ownMaster, u)
                    : devour.IsDevourableCorpse(world, ownMaster, u);
                if (!eligible) continue;

                if (!views.TryGetHudAnchor(u.Id, out var groundWorld, out _)) continue;
                var drawnTr = views.Drawn(u.Id, out _);
                if (drawnTr == null || !drawnTr.gameObject.activeInHierarchy) continue;
                if (!own.IsAlly(u) && !views.IsPointVisible(u.Position)) continue;

                var anchorWorld = groundWorld + Vector3.up * AnchorHeightMeters;
                if (!HudChrome.TryWorldToPanel(panel, cam, anchorWorld, out var panelPt)) continue;

                var localPt = host.WorldToLocal(panelPt);
                if (checkBounds && (localPt.x < -OffscreenMarginPx
                    || localPt.x > hostRect.width + OffscreenMarginPx
                    || localPt.y < -OffscreenMarginPx
                    || localPt.y > hostRect.height + OffscreenMarginPx))
                    continue;

                bool inRange = Num.Vector2.DistanceSquared(own.Position, u.Position) <= castRangeSq;
                ShowAt(ref used, localPt, inRange, phase);
            }

            FinishFrame(used);
        }

        /// <summary>Places a prompt directly in panel-local coordinates (used for offscreen visual audit).</summary>
        internal void RenderAuditPromptAt(Vector2 localPt, bool inRange, float phaseRad, bool resetBefore = false)
        {
            if (host == null) return;
            int used = resetBefore ? 0 : CountVisible();
            ShowAt(ref used, localPt, inRange, phaseRad);
            FinishFrame(used);
        }

        int CountVisible()
        {
            int n = 0;
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].Visible) n++;
            return n;
        }

        void ShowAt(ref int used, Vector2 localPt, bool inRange, float phase)
        {
            while (pool.Count <= used)
            {
                var created = CreatePromptItem();
                pool.Add(created);
                host.Add(created.Anchor);
            }

            var item = pool[used++];
            SetItemVisible(item, true);
            ApplyRangePalette(item, inRange);

            float wave = 0.5f + 0.5f * Mathf.Sin(phase);
            float blink = ViewRuntimeUtils.SmoothRange01(0.14f, 0.86f, wave);
            float echoWave = 0.5f + 0.5f * Mathf.Sin(phase + EchoPhaseLeadRad);
            float echoBlink = ViewRuntimeUtils.SmoothRange01(0.14f, 0.86f, echoWave);

            float bobPx = -BobAmplitudePx * (1f - wave);
            float posX = localPt.x;
            float posY = localPt.y + bobPx;
            if (float.IsNaN(item.ShownPos.x)
                || Mathf.Abs(posX - item.ShownPos.x) >= 0.25f
                || Mathf.Abs(posY - item.ShownPos.y) >= 0.25f)
            {
                item.ShownPos = new Vector2(posX, posY);
                item.Anchor.style.translate = new Translate(posX, posY);
            }

            float bannerOpacity = inRange
                ? Mathf.Lerp(0.40f, 1.00f, blink)
                : Mathf.Lerp(0.32f, 0.90f, blink);
            if (Mathf.Abs(bannerOpacity - item.ShownBannerOpacity) >= 0.008f)
            {
                item.ShownBannerOpacity = bannerOpacity;
                item.Banner.style.opacity = bannerOpacity;
            }

            float bannerScale = Mathf.Lerp(0.96f, 1.05f, blink);
            if (Mathf.Abs(bannerScale - item.ShownBannerScale) >= 0.004f)
            {
                item.ShownBannerScale = bannerScale;
                item.Banner.style.scale = new Scale(new Vector3(bannerScale, bannerScale, 1f));
            }

            float glowOpacity = inRange
                ? Mathf.Lerp(0.10f, 1.00f, blink)
                : Mathf.Lerp(0.06f, 0.62f, blink);
            if (Mathf.Abs(glowOpacity - item.ShownGlowOpacity) >= 0.008f)
            {
                item.ShownGlowOpacity = glowOpacity;
                item.BannerGlow.style.opacity = glowOpacity;
            }

            float echoOpacity = inRange
                ? Mathf.Lerp(0.10f, 0.96f, echoBlink)
                : Mathf.Lerp(0.08f, 0.78f, echoBlink);
            if (Mathf.Abs(echoOpacity - item.ShownEchoOpacity) >= 0.008f)
            {
                item.ShownEchoOpacity = echoOpacity;
                item.EchoChevron.style.opacity = echoOpacity;
            }

            // Strictly positive downward cascade so EchoChevron never overlaps the crest rim above it.
            float echoY = Mathf.Lerp(0f, 2.8f, echoWave);
            if (float.IsNaN(item.ShownEchoY) || Mathf.Abs(echoY - item.ShownEchoY) >= 0.15f)
            {
                item.ShownEchoY = echoY;
                item.EchoChevron.style.translate = new Translate(0f, echoY);
            }

            float arrowOpacity = inRange
                ? Mathf.Lerp(0.20f, 1.00f, blink)
                : Mathf.Lerp(0.16f, 0.88f, blink);
            if (Mathf.Abs(arrowOpacity - item.ShownArrowOpacity) >= 0.008f)
            {
                item.ShownArrowOpacity = arrowOpacity;
                item.MainArrow.style.opacity = arrowOpacity;
            }

            float arrowScale = Mathf.Lerp(0.92f, 1.12f, blink);
            if (Mathf.Abs(arrowScale - item.ShownArrowScale) >= 0.004f)
            {
                item.ShownArrowScale = arrowScale;
                item.MainArrow.style.scale = new Scale(new Vector3(arrowScale, arrowScale, 1f));
            }
        }

        void FinishFrame(int used)
        {
            for (int i = used; i < pool.Count; i++)
                SetItemVisible(pool[i], false);
            HudChrome.SetDisplay(host, used > 0 ? DisplayStyle.Flex : DisplayStyle.None);
        }

        static void SetItemVisible(PromptItem item, bool visible)
        {
            if (item?.Anchor == null || item.Visible == visible) return;
            item.Visible = visible;
            item.Anchor.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        static void ApplyRangePalette(PromptItem item, bool inRange)
        {
            int state = inRange ? 1 : 0;
            if (item.InRangeState == state) return;
            item.InRangeState = state;

            item.Text.style.color = inRange ? TextIn : TextOut;
            item.BannerGlow.style.unityBackgroundImageTintColor = inRange ? GlowTintIn : GlowTintOut;
            item.BannerFrame.MarkDirtyRepaint();
            item.EchoChevron.MarkDirtyRepaint();
            item.MainArrow.MarkDirtyRepaint();
        }

        static PromptItem CreatePromptItem()
        {
            // Outer anchor translates purely in pixels (zero Yoga layout dirties);
            // inner card keeps static (-50%, -100%) bottom-center pivot so arrow tip hovers directly above the corpse.
            var anchor = new VisualElement { pickingMode = PickingMode.Ignore };
            anchor.style.position = Position.Absolute;
            anchor.style.left = 0f;
            anchor.style.top = 0f;
            anchor.style.visibility = Visibility.Hidden;

            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-100f));

            // 1. Sculpted gothic obsidian-crimson blade crest + «КУШАТЬ»
            var banner = new VisualElement { pickingMode = PickingMode.Ignore };
            banner.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            banner.style.width = BannerWidthPx;
            banner.style.height = BannerHeightPx;
            banner.style.alignItems = Align.Center;
            banner.style.justifyContent = Justify.Center;
            banner.style.overflow = Overflow.Visible;

            var bannerGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            bannerGlow.usageHints |= UsageHints.DynamicColor;
            bannerGlow.style.position = Position.Absolute;
            bannerGlow.style.left = -GlowPadX;
            bannerGlow.style.top = -GlowPadY;
            bannerGlow.style.width = BannerWidthPx + GlowPadX * 2f;
            bannerGlow.style.height = BannerHeightPx + GlowPadY * 2f;
            bannerGlow.style.backgroundImage = new StyleBackground(GetOrCreateGlowTexture());
            bannerGlow.style.unityBackgroundImageTintColor = GlowTintIn;

            var bannerFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            bannerFrame.StretchToParentSize();
            bannerFrame.style.overflow = Overflow.Visible;

            var text = new Label("КУШАТЬ") { pickingMode = PickingMode.Ignore };
            text.style.marginLeft = text.style.marginRight = text.style.marginTop = text.style.marginBottom = 0f;
            text.style.paddingLeft = text.style.paddingRight = text.style.paddingTop = text.style.paddingBottom = 0f;
            text.style.fontSize = 15.5f;
            text.style.unityFontStyleAndWeight = FontStyle.Bold;
            text.style.letterSpacing = 2.2f;
            text.style.color = TextIn;
            text.style.whiteSpace = WhiteSpace.NoWrap;
            text.style.unityTextAlign = TextAnchor.MiddleCenter;
            text.style.unityTextOutlineWidth = 1.15f;
            text.style.unityTextOutlineColor = DarkInk;
            text.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 1.8f),
                blurRadius = 5f,
                color = new Color(0f, 0f, 0f, 0.98f),
            };
            var serif = HudAssets.LoadSerifFont();
            if (serif != null)
                text.style.unityFontDefinition = FontDefinition.FromSDFFont(serif);

            banner.Add(bannerGlow);
            banner.Add(bannerFrame);
            banner.Add(text);

            // 2. Cascading upper echo chevron (clean spacing below crest keel)
            var echoChevron = new VisualElement { pickingMode = PickingMode.Ignore };
            echoChevron.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            echoChevron.style.width = EchoWidthPx;
            echoChevron.style.height = EchoHeightPx;
            echoChevron.style.marginTop = 2f;

            // 3. Faceted 3D crimson-obsidian barbed spearhead pointing down at the corpse
            var mainArrow = new VisualElement { pickingMode = PickingMode.Ignore };
            mainArrow.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            mainArrow.style.width = ArrowWidthPx;
            mainArrow.style.height = ArrowHeightPx;
            mainArrow.style.marginTop = 0f;

            card.Add(banner);
            card.Add(echoChevron);
            card.Add(mainArrow);
            anchor.Add(card);

            var item = new PromptItem
            {
                Anchor = anchor,
                Card = card,
                Banner = banner,
                BannerGlow = bannerGlow,
                BannerFrame = bannerFrame,
                Text = text,
                EchoChevron = echoChevron,
                MainArrow = mainArrow,
            };
            item.DrawFrame = mgc => DrawBannerFrame(mgc, item.InRangeState != 0);
            item.DrawEcho = mgc => DrawEchoChevron(mgc, item.InRangeState != 0);
            item.DrawArrow = mgc => DrawSpearArrow(mgc, item.InRangeState != 0);

            bannerFrame.generateVisualContent += item.DrawFrame;
            echoChevron.generateVisualContent += item.DrawEcho;
            mainArrow.generateVisualContent += item.DrawArrow;
            return item;
        }

        static void TraceCrest(Painter2D p, float cx, float cy, float halfW, float halfH, float wingCut, float crownPeek)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - halfH - crownPeek));
            p.LineTo(new Vector2(cx + halfW - wingCut, cy - halfH));
            p.LineTo(new Vector2(cx + halfW, cy));
            p.LineTo(new Vector2(cx + halfW - wingCut, cy + halfH));
            p.LineTo(new Vector2(cx, cy + halfH + crownPeek));
            p.LineTo(new Vector2(cx - halfW + wingCut, cy + halfH));
            p.LineTo(new Vector2(cx - halfW, cy));
            p.LineTo(new Vector2(cx - halfW + wingCut, cy - halfH));
            p.ClosePath();
        }

        static void DrawTaperedWingFinial(Painter2D p, float baseX, float cy, float dir, float length, float halfBaseH, Color fill, Color ink)
        {
            // Razor-sharp pointed spear finial extending from the left/right crest tips (replaces stubby line caps)
            p.fillColor = ink;
            p.BeginPath();
            p.MoveTo(new Vector2(baseX - dir * 1.0f, cy - halfBaseH - 1.2f));
            p.LineTo(new Vector2(baseX + dir * (length + 2.2f), cy));
            p.LineTo(new Vector2(baseX - dir * 1.0f, cy + halfBaseH + 1.2f));
            p.ClosePath();
            p.Fill();

            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(new Vector2(baseX - dir * 0.6f, cy - halfBaseH));
            p.LineTo(new Vector2(baseX + dir * length, cy));
            p.LineTo(new Vector2(baseX - dir * 0.6f, cy + halfBaseH));
            p.ClosePath();
            p.Fill();
        }

        static void DrawDiamond(Painter2D p, float x, float y, float rx, float ry, Color fill, Color stroke, float strokeW)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y - ry));
            p.LineTo(new Vector2(x + rx, y));
            p.LineTo(new Vector2(x, y + ry));
            p.LineTo(new Vector2(x - rx, y));
            p.ClosePath();
            p.fillColor = fill;
            p.Fill();
            if (strokeW > 0f)
            {
                p.strokeColor = stroke;
                p.lineWidth = strokeW;
                p.Stroke();
            }
        }

        static void DrawBannerFrame(MeshGenerationContext mgc, bool inRange)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 16f || r.height < 12f) return;
            var p = mgc.painter2D;
            float cx = r.width * 0.5f;
            float cy = r.height * 0.5f;
            float halfW = r.width * 0.5f - 6f;
            float halfH = r.height * 0.5f - 3.5f;
            const float wingCut = 15.5f;
            const float crownPeek = 2.4f;
            var rimCol = inRange ? RimCrimsonIn : RimCrimsonOut;
            var goldCol = inRange ? FiligreeGoldIn : FiligreeGoldOut;
            var gemCol = inRange ? GemGoldIn : GemGoldOut;

            p.lineJoin = LineJoin.Bevel;

            // 1. Grounded dark drop shadow
            p.fillColor = DropShadow;
            TraceCrest(p, cx, cy + 2.2f, halfW + 1.8f, halfH + 1.4f, wingCut, crownPeek);
            p.Fill();

            // 2. Razor-sharp tapered crimson wing finials extending left & right
            DrawTaperedWingFinial(p, cx - halfW, cy, -1f, length: 8.0f, halfBaseH: 2.5f, fill: rimCol, ink: DarkInk);
            DrawTaperedWingFinial(p, cx + halfW, cy, +1f, length: 8.0f, halfBaseH: 2.5f, fill: rimCol, ink: DarkInk);

            // 3. Pitch-black obsidian outer silhouette backing (filled expansion = crisp zero-spike corners)
            p.fillColor = DarkInk;
            TraceCrest(p, cx, cy, halfW + 2.4f, halfH + 2.1f, wingCut + 1.0f, crownPeek + 0.5f);
            p.Fill();

            // 4. Blazing blood-crimson sculpted rim band
            p.fillColor = rimCol;
            TraceCrest(p, cx, cy, halfW, halfH, wingCut, crownPeek);
            p.Fill();

            // 5. Pitch obsidian wine interior plate
            p.fillColor = inRange ? ObsidianFillIn : ObsidianFillOut;
            TraceCrest(p, cx, cy, halfW - 2.3f, halfH - 2.0f, wingCut - 1.2f, crownPeek * 0.85f);
            p.Fill();

            // 6. Upper subtle crimson specular sheen facet inside the crest
            p.fillColor = inRange ? TopSheenIn : TopSheenOut;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - halfH - crownPeek * 0.85f + 2.0f));
            p.LineTo(new Vector2(cx + halfW - wingCut - 1.1f, cy - halfH + 2.0f));
            p.LineTo(new Vector2(cx + halfW - 3.6f, cy - 0.5f));
            p.LineTo(new Vector2(cx - halfW + 3.6f, cy - 0.5f));
            p.LineTo(new Vector2(cx - halfW + wingCut + 1.1f, cy - halfH + 2.0f));
            p.ClosePath();
            p.Fill();

            // 7. Inner gothic filigree double-rim
            p.strokeColor = goldCol;
            p.lineWidth = 0.95f;
            TraceCrest(p, cx, cy, halfW - 4.4f, halfH - 3.3f, wingCut - 2.4f, crownPeek * 0.62f);
            p.Stroke();

            // 8. Clean symmetrical gothic thorn-brackets cradling «КУШАТЬ» on left & right wings
            p.strokeColor = inRange ? OrnamentCrimsonIn : OrnamentCrimsonOut;
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - halfW + 22f, cy - 6.8f));
            p.LineTo(new Vector2(cx - halfW + 15.5f, cy));
            p.LineTo(new Vector2(cx - halfW + 22f, cy + 6.8f));
            p.MoveTo(new Vector2(cx + halfW - 22f, cy - 6.8f));
            p.LineTo(new Vector2(cx + halfW - 15.5f, cy));
            p.LineTo(new Vector2(cx + halfW - 22f, cy + 6.8f));
            p.Stroke();

            // 9. Gilded gothic corner/crown diamonds
            DrawDiamond(p, cx - halfW + 9.2f, cy, 3.2f, 3.2f, gemCol, DarkInk, 0.95f);
            DrawDiamond(p, cx + halfW - 9.2f, cy, 3.2f, 3.2f, gemCol, DarkInk, 0.95f);
            DrawDiamond(p, cx, cy - halfH - crownPeek, 2.8f, 2.5f, gemCol, DarkInk, 0.95f);
        }

        static void DrawEchoChevron(MeshGenerationContext mgc, bool inRange)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 12f || r.height < 6f) return;
            var p = mgc.painter2D;
            float cx = r.width * 0.5f;

            void TraceWing(float oy, float halfSpan, float topY, float outerTipY, float innerTipY)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(cx - halfSpan, topY + oy));
                p.LineTo(new Vector2(cx, innerTipY + oy));
                p.LineTo(new Vector2(cx + halfSpan, topY + oy));
                p.LineTo(new Vector2(cx, outerTipY + oy));
                p.ClosePath();
            }

            // Filled obsidian backing polygon (zero miter-horn spikes on acute wing tips!)
            p.fillColor = DarkInk;
            TraceWing(0.4f, 15.0f, 0.4f, 10.6f, 4.2f);
            p.Fill();

            // Blazing crimson chevron body
            p.fillColor = inRange ? RimCrimsonIn : RimCrimsonOut;
            TraceWing(0f, 13.0f, 1.4f, 9.4f, 5.2f);
            p.Fill();

            // Crisp gilded-ivory highlight crease
            p.lineJoin = LineJoin.Bevel;
            p.strokeColor = inRange ? GemGoldIn : GemGoldOut;
            p.lineWidth = 1.1f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - 8.2f, 2.9f));
            p.LineTo(new Vector2(cx, 7.6f));
            p.LineTo(new Vector2(cx + 8.2f, 2.9f));
            p.Stroke();
        }

        static void DrawSpearArrow(MeshGenerationContext mgc, bool inRange)
        {
            var r = mgc.visualElement.contentRect;
            if (r.width < 16f || r.height < 12f) return;
            var p = mgc.painter2D;
            float cx = r.width * 0.5f;
            float sx = r.width / ArrowWidthPx;
            float sy = r.height / ArrowHeightPx;

            Vector2 Pt(float dx, float y) => new Vector2(cx + dx * sx, y * sy);

            void TraceSpear(float oy, float wingX, float wingY, float notchY, float tipY)
            {
                p.BeginPath();
                p.MoveTo(Pt(0f, notchY + oy));
                p.LineTo(Pt(wingX, wingY + oy));
                p.LineTo(Pt(0f, tipY + oy));
                p.LineTo(Pt(-wingX, wingY + oy));
                p.ClosePath();
            }

            p.lineJoin = LineJoin.Bevel;

            // 1. Soft dark drop shadow
            p.fillColor = DropShadow;
            TraceSpear(1.8f, wingX: 18.0f, wingY: 2.2f, notchY: 7.4f, tipY: 26.2f);
            p.Fill();

            // 2. Razor-clean obsidian outer blade silhouette (filled polygon -> zero acute miter overshoot!)
            p.fillColor = DarkInk;
            TraceSpear(0f, wingX: 18.4f, wingY: 1.8f, notchY: 7.0f, tipY: 26.8f);
            p.Fill();

            // 3. Outer glowing crimson rim bevel
            p.fillColor = inRange ? RimCrimsonIn : RimCrimsonOut;
            TraceSpear(0f, wingX: 15.8f, wingY: 3.3f, notchY: 8.6f, tipY: 24.7f);
            p.Fill();

            // 4. Left lit crimson metallic facet
            p.fillColor = inRange ? ArrowLitIn : ArrowLitOut;
            p.BeginPath();
            p.MoveTo(Pt(0f, 9.5f));
            p.LineTo(Pt(-13.6f, 4.7f));
            p.LineTo(Pt(0f, 23.4f));
            p.ClosePath();
            p.Fill();

            // 5. Right deep-ruby shaded metallic facet (true 3D blade bevel!)
            p.fillColor = inRange ? ArrowShadeIn : ArrowShadeOut;
            p.BeginPath();
            p.MoveTo(Pt(0f, 9.5f));
            p.LineTo(Pt(13.6f, 4.7f));
            p.LineTo(Pt(0f, 23.4f));
            p.ClosePath();
            p.Fill();

            // 6. Luminous gilded-ivory central spine + upper V-bevel highlight
            p.strokeColor = inRange ? ArrowRidgeIn : ArrowRidgeOut;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(Pt(0f, 9.5f));
            p.LineTo(Pt(0f, 22.0f));
            p.Stroke();

            p.strokeColor = inRange ? FiligreeGoldIn : FiligreeGoldOut;
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.MoveTo(Pt(-11.0f, 5.6f));
            p.LineTo(Pt(0f, 9.6f));
            p.LineTo(Pt(11.0f, 5.6f));
            p.Stroke();

            // 7. Gilded diamond jewel nestled cleanly in the spearhead's upper notch
            DrawDiamond(p, cx, 6.4f * sy, 3.4f * sx, 4.1f * sy, inRange ? GemGoldIn : GemGoldOut, DarkInk, 1.15f);
        }
    }
}
