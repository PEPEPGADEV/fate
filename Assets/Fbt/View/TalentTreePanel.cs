using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic Talent Tree modal overlay: 14-node DAG (8 White -> 4 Yellow -> 2 Red) with
    /// per-wing/capstone mutual exclusion, Painter2D connectors or custom hero emblem stages,
    /// live currency pills, tier counters, and inspector bar.
    /// </summary>
    public sealed partial class TalentTreePanel : IHudModal
    {
        const float DefaultStageWidth = 778f;
        const float DefaultStageHeight = 450f;
        const float DetailWheelStep = 36f;

        sealed class NodeView
        {
            public VisualElement Root;
            public Label Badge;
            public TalentNodeDef Def;
            public float RejectUntil;
        }

        readonly GameNet net;
        readonly VisualElement overlay, stageBackdrop, edgeCanvas, nodesLayer, currenciesRow;
        readonly VisualElement railWhiteTier;
        readonly VisualElement currWhitePill, currYellowPill, currRedPill;
        readonly Label subtitleLabel, previewBadge, currWhiteLabel, currYellowLabel, currRedLabel;
        readonly Label countWhiteLabel, countYellowLabel, countRedLabel;
        readonly Label detailTitle, detailTier, detailStatus, detailReq, detailDesc;
        readonly VisualElement detailStructuredDesc;
        string lastStructuredDetailText;
        readonly ScrollView detailScroll;
        readonly List<NodeView> nodeViews = new List<NodeView>(TalentCatalog.TotalCount);

        IReadOnlyList<TalentNodeDef> activeTree = TalentCatalog.DefaultTree;
        string activeLoadout, shownHeroLoadout, previewLoadout, feedbackMessage;
        int activeTreeVariant, shownTreeVariant = -1;
        Simulation currentWorld;
        Unit currentHero;

        float stageWidth, stageHeight, feedbackUntil;
        int hoveredNodeIndex = -1, pinnedNodeIndex = -1, lastHoveredNodeIndex = -1, feedbackNodeIndex = -1;
        int shownDetailNodeIndex = -2, shownDetailVariant = -1, handledWheelFrame = -1;
        string shownDetailLoadout;
        int shownHeroId = -1, shownWhite = -1, shownYellow = -1, shownRed = -1;
        ushort shownMask, shownUnavailableMask;
        bool forceRefresh = true;

        public bool IsOpen { get; private set; }
        public bool IsPreviewMode { get; private set; }
        int InspectedNodeIndex => hoveredNodeIndex >= 0 ? hoveredNodeIndex : (pinnedNodeIndex >= 0 ? pinnedNodeIndex : lastHoveredNodeIndex);

        public TalentTreePanel(VisualElement root, GameNet net)
        {
            this.net = net;

            overlay = El("overlay", "talent-tree-overlay", ignorePick: false);
            overlay.AddToClassList("talent-overlay");
            overlay.style.display = DisplayStyle.None;
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && e.target == overlay) { e.StopPropagation(); GameAudioManager.PlayUiClick(); Close(); }
            });
            overlay.RegisterCallback<WheelEvent>(OnOverlayWheel, TrickleDown.TrickleDown);

            var window = El("talent-window", "talent-tree-window", ignorePick: false);
            window.AddToClassList("chamfer-host");
            ChamferFrame.Attach(window, cut: 12f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.07f);

            // Header: title + hero subtitle | currency pills + close button
            var header = El("talent-header", ignorePick: false);
            var headerLeft = El("talent-header-left");
            headerLeft.Add(Lbl("ДРЕВО ТАЛАНТОВ", "talent-title"));
            subtitleLabel = Lbl($"0 / {TalentCatalog.TotalCount}", "talent-subtitle", "talent-hero-subtitle");
            headerLeft.Add(subtitleLabel);

            var headerRight = El("talent-header-right", ignorePick: false);
            currenciesRow = El("talent-currencies", ignorePick: false);
            currWhitePill = BuildCurrencyPill("talent-curr-white", "pill-white", "orb-white", "Белая: 0", out currWhiteLabel);
            currYellowPill = BuildCurrencyPill("talent-curr-yellow", "pill-yellow", "orb-yellow", "Жёлтая: 0", out currYellowLabel);
            currRedPill = BuildCurrencyPill("talent-curr-red", "pill-red", "orb-red", "Красная: 0", out currRedLabel);
            currenciesRow.Add(currWhitePill);
            currenciesRow.Add(currYellowPill);
            currenciesRow.Add(currRedPill);
            previewBadge = Lbl("ОБЗОР", "talent-preview-badge", "talent-preview-badge");

            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); Close(); })
            {
                name = "talent-close-btn", text = "✕", tooltip = "Закрыть (Esc)",
            };
            closeBtn.AddToClassList("talent-close-btn");
            headerRight.Add(currenciesRow);
            headerRight.Add(previewBadge);
            headerRight.Add(closeBtn);
            header.Add(headerLeft);
            header.Add(headerRight);
            window.Add(header);

            // Body: left tier rail + right graph stage
            var body = El("talent-body", ignorePick: false);
            var tierRail = El("talent-tier-rail", "talent-tier-rail");
            tierRail.Add(BuildRailTier("rail-red", "orb-red", "КРАСНЫЕ", "talent-count-red", $"0 / {TalentCatalog.RedCount}", out countRedLabel));
            tierRail.Add(BuildRailTier("rail-yellow", "orb-yellow", "ЖЁЛТЫЕ", "talent-count-yellow", $"0 / {TalentCatalog.YellowCount}", out countYellowLabel));
            railWhiteTier = BuildRailTier("rail-white", "orb-white", "БЕЛЫЕ", "talent-count-white", $"0 / {TalentCatalog.WhiteCount}", out countWhiteLabel);
            tierRail.Add(railWhiteTier);
            body.Add(tierRail);

            var stage = El("talent-stage", "talent-tree-stage", ignorePick: false);
            stageBackdrop = new VisualElement { name = "talent-stage-backdrop", pickingMode = PickingMode.Ignore };
            stageBackdrop.style.position = Position.Absolute;
            stageBackdrop.style.display = DisplayStyle.None;
            edgeCanvas = new VisualElement { name = "talent-edge-canvas", pickingMode = PickingMode.Ignore };
            edgeCanvas.StretchToParentSize();
            edgeCanvas.generateVisualContent += DrawEdges;
            nodesLayer = new VisualElement { name = "talent-nodes-layer", pickingMode = PickingMode.Ignore };
            nodesLayer.StretchToParentSize();
            stage.Add(stageBackdrop);
            stage.Add(edgeCanvas);
            stage.Add(nodesLayer);
            stage.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (Mathf.Abs(e.newRect.width - stageWidth) <= 0.5f && Mathf.Abs(e.newRect.height - stageHeight) <= 0.5f)
                    return;
                stageWidth = e.newRect.width;
                stageHeight = e.newRect.height;
                LayoutNodes();
                RepaintStage();
            });
            stage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!TalentVisual.UsesEmblemHitTest(activeLoadout)) return;
                int defIdx = TalentVisual.HitTestCustomStage(activeLoadout, edgeCanvas.contentRect, e.localPosition, activeTreeVariant);
                SetHovered(FindViewIndex(defIdx));
            });
            stage.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (TalentVisual.UsesEmblemHitTest(activeLoadout)) SetHovered(-1);
            });
            stage.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                if (TalentVisual.UsesEmblemHitTest(activeLoadout))
                {
                    int defIdx = TalentVisual.HitTestCustomStage(activeLoadout, edgeCanvas.contentRect, e.localPosition, activeTreeVariant);
                    int viewIdx = FindViewIndex(defIdx);
                    if (viewIdx < 0)
                    {
                        ClearStickyInspection();
                        return;
                    }
                    e.StopPropagation();
                    SetHovered(viewIdx);
                    if (HudChatAnnouncer.IsAltClick(e) && !IsPreviewMode && currentHero != null)
                    {
                        var def = nodeViews[viewIdx].Def;
                        bool unlocked = currentHero.HasTalent(def.Index);
                        bool avail = !unlocked && TalentCatalog.CanUnlock(currentWorld, currentHero, def.Index);
                        HudChatAnnouncer.AnnounceTalent(net, currentHero, def, unlocked, avail);
                        return;
                    }
                    OnNodeClicked(nodeViews[viewIdx]);
                    return;
                }
                ClearStickyInspection();
            });
            body.Add(stage);

            // Right Detail / Inspector Column (fullscreen layout)
            var detailBar = El("talent-detail-bar", "talent-detail-bar", ignorePick: false);
            var detailHead = El("talent-detail-head");
            var detailLeft = El("talent-detail-left");
            detailTitle = Lbl("Выберите талант в древе", "talent-detail-title", "talent-detail-title");
            detailTier = Lbl("", "talent-detail-tier", "talent-detail-tier");
            detailLeft.Add(detailTitle);
            detailLeft.Add(detailTier);
            detailStatus = Lbl("", "talent-detail-status", "talent-detail-status");
            detailHead.Add(detailLeft);
            detailHead.Add(detailStatus);
            detailReq = Lbl("", "talent-detail-req", "talent-detail-req");
            detailScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "talent-detail-scroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto,
                mouseWheelScrollSize = DetailWheelStep,
            };
            detailScroll.AddToClassList("talent-detail-scroll");
            detailDesc = Lbl("", "talent-detail-desc", "talent-detail-desc");
            detailStructuredDesc = new VisualElement { name = "talent-detail-structured", pickingMode = PickingMode.Ignore };
            detailStructuredDesc.style.display = DisplayStyle.None;
            detailScroll.Add(detailDesc);
            detailScroll.Add(detailStructuredDesc);
            detailBar.Add(detailHead);
            detailBar.Add(detailReq);
            detailBar.Add(detailScroll);
            body.Add(detailBar);
            window.Add(body);

            overlay.Add(window);

            // Insert before #menu (above #lobby so Codex/Draft preview renders on top, while #menu F10 drawer stays above in-match).
            HudChrome.MountInHudRoot(root, overlay, anchorBefore: "menu", fallbackAnchorBefore: null);

            RebuildNodes(TalentCatalog.DefaultTree, null, 0);
            RefreshDetailBar();
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (IsOpen && !IsPreviewMode) return;
            IsOpen = true;
            IsPreviewMode = false;
            previewLoadout = null;
            SetHovered(-1);
            SetPinned(-1);
            lastHoveredNodeIndex = -1;
            shownDetailNodeIndex = -2;
            shownDetailVariant = -1;
            shownDetailLoadout = null;
            ClearFeedback();
            forceRefresh = true;
            overlay.style.display = DisplayStyle.Flex;
            if (currentWorld != null && currentHero != null)
            {
                int variant = TalentCatalog.ResolveTreeVariant(currentHero);
                if (currentHero.Loadout != activeLoadout || variant != activeTreeVariant)
                {
                    activeLoadout = currentHero.Loadout;
                    activeTreeVariant = variant;
                    RebuildNodes(TalentCatalog.TreeForHero(activeLoadout), activeLoadout, activeTreeVariant);
                }
                SyncHeaderMode(activeLoadout, activeTreeVariant, preview: false);
                LayoutNodes();
                RefreshFromHero(currentHero);
            }
            else
            {
                SyncHeaderMode(activeLoadout, activeTreeVariant, preview: false);
                LayoutNodes();
                RefreshDetailBar();
            }
            edgeCanvas.MarkDirtyRepaint();
            SyncStageBackdrop();
        }

        public void OpenPreview(string loadout)
        {
            if (string.IsNullOrEmpty(loadout)) return;
            IsOpen = true;
            IsPreviewMode = true;
            previewLoadout = loadout;
            SetHovered(-1);
            SetPinned(-1);
            lastHoveredNodeIndex = -1;
            shownDetailNodeIndex = -2;
            shownDetailVariant = -1;
            shownDetailLoadout = null;
            ClearFeedback();
            forceRefresh = true;
            overlay.style.display = DisplayStyle.Flex;
            if (loadout != activeLoadout || activeTreeVariant != 0)
            {
                activeLoadout = loadout;
                activeTreeVariant = 0;
                RebuildNodes(TalentCatalog.TreeForHero(loadout), loadout, 0);
            }
            SyncHeaderMode(loadout, 0, preview: true);
            LayoutNodes();
            RefreshForPreview(loadout);
            RepaintStage();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            IsPreviewMode = false;
            previewLoadout = null;
            forceRefresh = true;
            ClearFeedback();
            SetHovered(-1);
            SetPinned(-1);
            lastHoveredNodeIndex = -1;
            shownDetailNodeIndex = -2;
            shownDetailVariant = -1;
            shownDetailLoadout = null;
            currenciesRow.style.display = DisplayStyle.Flex;
            previewBadge.style.display = DisplayStyle.None;
            overlay.style.display = DisplayStyle.None;
        }

        void SyncHeaderMode(string loadout, int variant, bool preview)
        {
            bool manual = !preview && TalentCatalog.UsesManualCurrency(loadout);
            currenciesRow.style.display = manual ? DisplayStyle.Flex : DisplayStyle.None;
            if (manual)
            {
                currWhitePill.style.display = TalentCatalog.HasManualNodesInTier(loadout, TalentTier.White) ? DisplayStyle.Flex : DisplayStyle.None;
                currYellowPill.style.display = TalentCatalog.HasManualNodesInTier(loadout, TalentTier.Yellow) ? DisplayStyle.Flex : DisplayStyle.None;
                currRedPill.style.display = TalentCatalog.HasManualNodesInTier(loadout, TalentTier.Red) ? DisplayStyle.Flex : DisplayStyle.None;
                previewBadge.style.display = DisplayStyle.None;
            }
            else
            {
                previewBadge.text = TalentVisual.HeaderBadgeText(loadout, variant, preview);
                previewBadge.style.display = DisplayStyle.Flex;
            }
        }

        public void Update(Simulation world, Unit ownHero, bool lobbyHidden = false)
        {
            currentWorld = world;
            currentHero = ownHero;
            if (IsPreviewMode)
            {
                if (!lobbyHidden && IsOpen) Close();
                else if (IsOpen) PollDetailWheel();
                return;
            }
            if (lobbyHidden || world == null || ownHero == null)
            {
                if (IsOpen) Close();
                return;
            }
            if (!IsOpen) return;
            PollDetailWheel();

            float now = Time.unscaledTime;
            bool rejectCleared = false;
            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                if (nv.RejectUntil > 0f && now >= nv.RejectUntil)
                {
                    nv.RejectUntil = 0f;
                    nv.Root.EnableInClassList("rejected", false);
                    rejectCleared = true;
                }
            }
            if (rejectCleared) RepaintStage();
            if (feedbackMessage != null && now >= feedbackUntil)
            {
                ClearFeedback();
                RefreshDetailBar();
            }

            int variant = TalentCatalog.ResolveTreeVariant(ownHero);
            if (ownHero.Loadout != activeLoadout || variant != activeTreeVariant)
            {
                activeLoadout = ownHero.Loadout;
                activeTreeVariant = variant;
                RebuildNodes(TalentCatalog.TreeForHero(activeLoadout), activeLoadout, activeTreeVariant);
                forceRefresh = true;
            }

            RefreshFromHero(ownHero);
        }

        void RefreshFromHero(Unit hero)
        {
            ushort mask = hero.TalentMask;
            int wCurr = hero.WhiteTalentCurrency;
            int yCurr = hero.YellowTalentCurrency;
            int rCurr = hero.RedTalentCurrency;
            ushort unavailableMask = 0;
            for (int i = 0; i < activeTree.Count; i++)
                if (TalentCatalog.TryGetUnavailableReason(currentWorld, hero, activeTree[i].Index, out _))
                    unavailableMask |= (ushort)(1 << activeTree[i].Index);

            if (!forceRefresh && hero.Id == shownHeroId && mask == shownMask && unavailableMask == shownUnavailableMask
                && wCurr == shownWhite && yCurr == shownYellow
                && rCurr == shownRed && hero.Loadout == shownHeroLoadout && activeTreeVariant == shownTreeVariant)
                return;

            forceRefresh = false;
            shownHeroId = hero.Id;
            shownMask = mask;
            shownUnavailableMask = unavailableMask;
            shownWhite = wCurr;
            shownYellow = yCurr;
            shownRed = rCurr;
            shownHeroLoadout = hero.Loadout;
            shownTreeVariant = activeTreeVariant;

            SyncHeaderMode(hero.Loadout, activeTreeVariant, preview: false);

            int whiteTotal = TalentCatalog.CountTierNodes(hero.Loadout, TalentTier.White, activeTreeVariant);
            int yellowTotal = TalentCatalog.CountTierNodes(hero.Loadout, TalentTier.Yellow, activeTreeVariant);
            int redTotal = TalentCatalog.CountTierNodes(hero.Loadout, TalentTier.Red, activeTreeVariant);
            int visibleTotal = TalentCatalog.CountVisibleNodes(hero.Loadout, activeTreeVariant);

            int totalUnlocked = TalentCatalog.CountUnlockedTotal(mask, hero.Loadout, activeTreeVariant);
            int whiteUnlocked = TalentCatalog.CountUnlocked(mask, TalentTier.White, hero.Loadout, activeTreeVariant);
            int yellowUnlocked = TalentCatalog.CountUnlocked(mask, TalentTier.Yellow, hero.Loadout, activeTreeVariant);
            int redUnlocked = TalentCatalog.CountUnlocked(mask, TalentTier.Red, hero.Loadout, activeTreeVariant);

            var hv = HeroVisual.For(hero.Loadout);
            string heroLabel = TalentVisual.HeroTitleForVariant(hero.Loadout, activeTreeVariant)
                ?? (!string.IsNullOrEmpty(hv?.Name) ? hv.Name : (!string.IsNullOrEmpty(hv?.ShortName) ? hv.ShortName : "Герой"));
            subtitleLabel.text = $"{heroLabel} · {totalUnlocked} / {visibleTotal}";

            currWhiteLabel.text = $"Белая: {wCurr}";
            currYellowLabel.text = $"Жёлтая: {yCurr}";
            currRedLabel.text = $"Красная: {rCurr}";
            currWhitePill.EnableInClassList("has-currency", wCurr > 0);
            currYellowPill.EnableInClassList("has-currency", yCurr > 0);
            currRedPill.EnableInClassList("has-currency", rCurr > 0);

            railWhiteTier.style.display = whiteTotal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            countWhiteLabel.text = $"{whiteUnlocked} / {whiteTotal}";
            countYellowLabel.text = $"{yellowUnlocked} / {yellowTotal}";
            countRedLabel.text = $"{redUnlocked} / {redTotal}";

            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                var def = nv.Def;
                bool unlocked = hero.HasTalent(def.Index);
                bool disabled = def.Disabled || (unavailableMask & (1 << def.Index)) != 0;
                bool excluded = !unlocked && (disabled || TalentCatalog.IsExcluded(hero.Loadout, mask, def.Index));
                bool prereqs = !unlocked && !excluded && TalentCatalog.ArePrerequisitesMet(hero.Loadout, mask, def.Index);
                bool available = prereqs && TalentCatalog.CanUnlock(currentWorld, hero, def.Index);

                nv.Root.EnableInClassList("state-unlocked", unlocked);
                nv.Root.EnableInClassList("state-excluded", excluded);
                nv.Root.EnableInClassList("state-available", available);
                nv.Root.EnableInClassList("state-no-currency", prereqs && !available);
                nv.Root.EnableInClassList("state-locked", !unlocked && !excluded && !prereqs);
                nv.Badge.text = unlocked ? "✓" : excluded ? "✕" : def.AutoUnlocked ? "★" : def.Cost.ToString();
            }

            RepaintStage();
            RefreshDetailBar();
        }

        void RefreshForPreview(string loadout)
        {
            int whiteTotal = TalentCatalog.CountTierNodes(loadout, TalentTier.White, activeTreeVariant);
            int yellowTotal = TalentCatalog.CountTierNodes(loadout, TalentTier.Yellow, activeTreeVariant);
            int redTotal = TalentCatalog.CountTierNodes(loadout, TalentTier.Red, activeTreeVariant);
            int visibleTotal = TalentCatalog.CountVisibleNodes(loadout, activeTreeVariant);

            var hv = HeroVisual.For(loadout);
            string heroLabel = TalentVisual.HeroTitleForVariant(loadout, activeTreeVariant)
                ?? (!string.IsNullOrEmpty(hv?.Name) ? hv.Name : (!string.IsNullOrEmpty(hv?.ShortName) ? hv.ShortName : "Герой"));
            subtitleLabel.text = $"{heroLabel} · Обзор · {visibleTotal} талантов";

            railWhiteTier.style.display = whiteTotal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            countWhiteLabel.text = whiteTotal.ToString();
            countYellowLabel.text = yellowTotal.ToString();
            countRedLabel.text = redTotal.ToString();

            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                bool disabled = nv.Def.Disabled;
                nv.RejectUntil = 0f;
                nv.Root.EnableInClassList("rejected", false);
                nv.Root.EnableInClassList("state-unlocked", false);
                nv.Root.EnableInClassList("state-excluded", disabled);
                nv.Root.EnableInClassList("state-available", !disabled);
                nv.Root.EnableInClassList("state-no-currency", false);
                nv.Root.EnableInClassList("state-locked", false);
                nv.Badge.text = disabled ? "✕" : nv.Def.AutoUnlocked ? "★" : nv.Def.Cost.ToString();
            }

            RepaintStage();
            RefreshDetailBar();
        }

        void RebuildNodes(IReadOnlyList<TalentNodeDef> tree, string loadout, int variant)
        {
            activeTree = tree ?? TalentCatalog.DefaultTree;
            bool emblemHit = TalentVisual.UsesEmblemHitTest(loadout);
            nodesLayer.EnableInClassList("compact-nodes", TalentVisual.UsesCompactNodes(loadout));
            nodesLayer.EnableInClassList("emblem-pins", emblemHit);
            nodesLayer.Clear();
            nodeViews.Clear();
            hoveredNodeIndex = -1;
            pinnedNodeIndex = -1;
            lastHoveredNodeIndex = -1;
            shownDetailNodeIndex = -2;
            shownDetailVariant = -1;
            shownDetailLoadout = null;

            for (int i = 0; i < activeTree.Count; i++)
            {
                var def = activeTree[i];
                if (!TalentCatalog.IsNodeVisibleInVariant(loadout, variant, def.Index))
                    continue;
                var el = El("talent-node", $"talent-node-{def.Index}", ignorePick: emblemHit);
                el.AddToClassList(TierClass(def.Tier));

                var pip = El("talent-node-pip");
                var glyph = Lbl(TalentVisual.GlyphOf(def, loadout), "talent-node-glyph");
                var badge = Lbl(def.AutoUnlocked ? "★" : def.Cost.ToString(), "talent-node-badge");
                el.Add(pip);
                el.Add(glyph);
                el.Add(badge);

                var nv = new NodeView { Root = el, Badge = badge, Def = def };
                if (!emblemHit)
                {
                    int viewIdx = nodeViews.Count;
                    el.RegisterCallback<PointerEnterEvent>(_ => SetHovered(viewIdx));
                    el.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredNodeIndex == viewIdx) SetHovered(-1); });
                    el.RegisterCallback<PointerDownEvent>(e =>
                    {
                        if (e.button != 0) return;
                        e.StopPropagation();
                        if (HudChatAnnouncer.IsAltClick(e) && !IsPreviewMode && currentHero != null)
                        {
                            var def = nv.Def;
                            bool unlocked = currentHero.HasTalent(def.Index);
                            bool avail = !unlocked && TalentCatalog.CanUnlock(currentWorld, currentHero, def.Index);
                            HudChatAnnouncer.AnnounceTalent(net, currentHero, def, unlocked, avail);
                            return;
                        }
                        OnNodeClicked(nv);
                    });
                }

                nodesLayer.Add(el);
                nodeViews.Add(nv);
            }

            LayoutNodes();
        }

        int FindViewIndex(int defIndex)
        {
            if (defIndex < 0) return -1;
            for (int i = 0; i < nodeViews.Count; i++)
                if (nodeViews[i].Def.Index == defIndex) return i;
            return -1;
        }

        void SetHovered(int viewIdx)
        {
            if (viewIdx >= 0 && viewIdx < nodeViews.Count)
                lastHoveredNodeIndex = viewIdx;
            if (hoveredNodeIndex == viewIdx) return;
            if (hoveredNodeIndex >= 0 && hoveredNodeIndex < nodeViews.Count)
                nodeViews[hoveredNodeIndex].Root.EnableInClassList("hovered", false);
            hoveredNodeIndex = viewIdx;
            if (hoveredNodeIndex >= 0 && hoveredNodeIndex < nodeViews.Count)
                nodeViews[hoveredNodeIndex].Root.EnableInClassList("hovered", true);
            RefreshDetailBar();
            RepaintStage();
        }

        void ClearStickyInspection()
        {
            if (pinnedNodeIndex < 0 && lastHoveredNodeIndex < 0) return;
            lastHoveredNodeIndex = -1;
            if (pinnedNodeIndex >= 0) SetPinned(-1);
            else { RefreshDetailBar(); RepaintStage(); }
        }

        void SetPinned(int viewIdx)
        {
            if (pinnedNodeIndex == viewIdx) return;
            if (pinnedNodeIndex >= 0 && pinnedNodeIndex < nodeViews.Count)
                nodeViews[pinnedNodeIndex].Root.EnableInClassList("pinned", false);
            pinnedNodeIndex = viewIdx;
            if (pinnedNodeIndex >= 0 && pinnedNodeIndex < nodeViews.Count)
                nodeViews[pinnedNodeIndex].Root.EnableInClassList("pinned", true);
            RefreshDetailBar();
            RepaintStage();
        }

        void OnNodeClicked(NodeView nv)
        {
            if (IsPreviewMode)
            {
                GameAudioManager.PlayUiClick();
                int viewIdx = FindViewIndex(nv.Def.Index);
                SetPinned(viewIdx == pinnedNodeIndex ? -1 : viewIdx);
                return;
            }
            if (currentHero == null) return;
            var def = nv.Def;
            if (def.AutoUnlocked)
            {
                GameAudioManager.PlayUiClick();
                ClearFeedback();
                int viewIdx = FindViewIndex(def.Index);
                SetPinned(viewIdx == pinnedNodeIndex ? -1 : viewIdx);
                return;
            }
            if (TalentCatalog.CanUnlock(currentWorld, currentHero, def.Index))
            {
                GameAudioManager.PlayUiClick();
                ClearFeedback();
                net?.RequestUnlockTalent(def.Index);
                RefreshDetailBar();
                return;
            }

            feedbackMessage = currentHero.HasTalent(def.Index) ? "Талант уже изучен"
                : TalentCatalog.TryGetUnavailableReason(currentWorld, currentHero, def.Index, out string unavailReason)
                    ? unavailReason
                : TalentCatalog.TryGetExcludedBy(currentHero.Loadout, currentHero.TalentMask, def.Index, out int chosenIdx)
                    ? $"Недоступно: уже выбран талант {GlyphAt(chosenIdx, currentHero.Loadout)}"
                : !TalentCatalog.ArePrerequisitesMet(currentHero.Loadout, currentHero.TalentMask, def.Index)
                    ? "Сначала изучите связанный талант"
                    : $"Недостаточно {TalentVisual.CurrencyName(def.Tier)} (нужно {def.Cost})";
            feedbackNodeIndex = def.Index;
            feedbackUntil = Time.unscaledTime + 1.8f;
            nv.RejectUntil = Time.unscaledTime + 0.30f;
            nv.Root.EnableInClassList("rejected", true);
            RepaintStage();
            RefreshDetailBar();
        }

        void LayoutNodes()
        {
            float w = stageWidth > 10f ? stageWidth : DefaultStageWidth;
            float h = stageHeight > 10f ? stageHeight : DefaultStageHeight;
            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                float size = TalentVisual.NodeSize(activeLoadout, nv.Def.Tier, w, h, activeTreeVariant);
                var pos = TalentVisual.MapNodePosition(activeLoadout, nv.Def, w, h, activeTreeVariant);
                nv.Root.style.width = size;
                nv.Root.style.height = size;
                nv.Root.style.left = Mathf.Round(pos.x - size * 0.5f);
                nv.Root.style.top = Mathf.Round(pos.y - size * 0.5f);
            }
        }

        static readonly (int a, int b)[] DefaultConstellationLinks =
        {
            (0, 8), (1, 8), (2, 9), (3, 9), (4, 10), (5, 10), (6, 11), (7, 11),
            (8, 12), (9, 12), (10, 13), (11, 13),
        };

        void RepaintStage()
        {
            SyncStageBackdrop();
            edgeCanvas.MarkDirtyRepaint();
        }

        void GetStageVisualState(out ushort mask, out ushort availMask, out int hoveredDefIdx, out int rejectedDefIdx)
        {
            mask = !IsPreviewMode && currentHero != null ? currentHero.TalentMask : (ushort)0;
            availMask = IsPreviewMode ? TalentCatalog.ValidMask : (ushort)0;
            rejectedDefIdx = -1;
            if (!IsPreviewMode)
            {
                float now = Time.unscaledTime;
                for (int i = 0; i < nodeViews.Count; i++)
                {
                    var nv = nodeViews[i];
                    if (currentHero != null && TalentCatalog.CanUnlock(currentWorld, currentHero, nv.Def.Index))
                        availMask |= (ushort)(1 << nv.Def.Index);
                    if (nv.RejectUntil > now)
                        rejectedDefIdx = nv.Def.Index;
                }
            }
            int inspectedIdx = InspectedNodeIndex;
            hoveredDefIdx = inspectedIdx >= 0 && inspectedIdx < nodeViews.Count ? nodeViews[inspectedIdx].Def.Index : -1;
        }

        void SyncStageBackdrop()
        {
            if (stageBackdrop == null) return;
            var rect = edgeCanvas.contentRect;
            if (rect.width <= 4f || rect.height <= 4f)
                rect = new Rect(0f, 0f, stageWidth > 10f ? stageWidth : DefaultStageWidth, stageHeight > 10f ? stageHeight : DefaultStageHeight);
            GetStageVisualState(out ushort mask, out ushort availMask, out int hoveredDefIdx, out int rejectedDefIdx);
            if (TalentVisual.TryBuildCustomBackdrop(activeLoadout, rect, mask, availMask, hoveredDefIdx, rejectedDefIdx, out var tex, out var bounds))
            {
                stageBackdrop.style.display = DisplayStyle.Flex;
                stageBackdrop.style.left = bounds.x;
                stageBackdrop.style.top = bounds.y;
                stageBackdrop.style.width = bounds.width;
                stageBackdrop.style.height = bounds.height;
                stageBackdrop.style.backgroundImage = new StyleBackground(tex);
            }
            else
            {
                stageBackdrop.style.display = DisplayStyle.None;
                stageBackdrop.style.backgroundImage = StyleKeyword.None;
            }
        }

        void DrawEdges(MeshGenerationContext ctx)
        {
            var rect = edgeCanvas.contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 4f || h <= 4f || activeTree == null || activeTree.Count == 0) return;

            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            GetStageVisualState(out ushort mask, out ushort availMask, out int hoveredDefIdx, out int rejectedDefIdx);

            if (TalentVisual.DrawCustomStage(p, rect, activeLoadout, activeTree, mask, availMask, hoveredDefIdx, rejectedDefIdx, activeTreeVariant))
                return;

            if (IsPreviewMode)
            {
                for (int i = 0; i < DefaultConstellationLinks.Length; i++)
                {
                    var (aIdx, bIdx) = DefaultConstellationLinks[i];
                    if ((uint)aIdx >= (uint)activeTree.Count || (uint)bIdx >= (uint)activeTree.Count) continue;
                    var nodeA = activeTree[aIdx];
                    var nodeB = activeTree[bIdx];
                    bool hi = hoveredDefIdx == nodeA.Index || hoveredDefIdx == nodeB.Index;
                    Color tierColor = TalentVisual.TierColor(nodeA.Tier > nodeB.Tier ? nodeA.Tier : nodeB.Tier);
                    var posA = TalentVisual.MapNodePosition(activeLoadout, nodeA, w, h);
                    var posB = TalentVisual.MapNodePosition(activeLoadout, nodeB, w, h);
                    float midY = (posA.y + posB.y) * 0.5f;
                    StrokeEdge(p, posA, posB, midY, new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.62f : 0.18f), hi ? 3.0f : 1.8f);
                }
                return;
            }

            // Post-factum constellation links: subtle preview on hover next to an unlocked node,
            // lighting up brightly once both connected talents are learned.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < DefaultConstellationLinks.Length; i++)
                {
                    var (aIdx, bIdx) = DefaultConstellationLinks[i];
                    if ((uint)aIdx >= (uint)activeTree.Count || (uint)bIdx >= (uint)activeTree.Count) continue;

                    var nodeA = activeTree[aIdx];
                    var nodeB = activeTree[bIdx];
                    bool aUnlocked = (mask & (1 << nodeA.Index)) != 0;
                    bool bUnlocked = (mask & (1 << nodeB.Index)) != 0;
                    bool bothUnlocked = aUnlocked && bUnlocked;
                    bool hi = hoveredDefIdx == nodeA.Index || hoveredDefIdx == nodeB.Index;

                    Color tierColor = TalentVisual.TierColor(nodeA.Tier > nodeB.Tier ? nodeA.Tier : nodeB.Tier);
                    var posA = TalentVisual.MapNodePosition(activeLoadout, nodeA, w, h);
                    var posB = TalentVisual.MapNodePosition(activeLoadout, nodeB, w, h);
                    float midY = (posA.y + posB.y) * 0.5f;

                    if (pass == 0)
                    {
                        if (bothUnlocked || !hi || (!aUnlocked && !bUnlocked)) continue;
                        int otherIdx = aUnlocked ? nodeB.Index : nodeA.Index;
                        if (TalentCatalog.IsExcluded(activeLoadout, mask, otherIdx)) continue;
                        StrokeEdge(p, posA, posB, midY, new Color(tierColor.r, tierColor.g, tierColor.b, 0.56f), 2.6f);
                    }
                    else
                    {
                        if (!bothUnlocked) continue;
                        var glow = new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.38f : 0.25f);
                        var core = HudTheme.Lighten(tierColor, 0.25f);
                        core.a = 0.96f;
                        StrokeEdge(p, posA, posB, midY, glow, hi ? 9.5f : 7.8f);
                        StrokeEdge(p, posA, posB, midY, core, hi ? 3.5f : 2.9f);
                    }
                }
            }
        }

        static void StrokeEdge(Painter2D p, Vector2 parentPos, Vector2 childPos, float midY, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(parentPos);
            p.LineTo(new Vector2(parentPos.x, midY));
            p.LineTo(new Vector2(childPos.x, midY));
            p.LineTo(childPos);
            p.Stroke();
        }

        void ClearFeedback() { feedbackMessage = null; feedbackNodeIndex = -1; feedbackUntil = 0f; }

        static VisualElement BuildCurrencyPill(string pillName, string pillClass, string orbClass, string initialText, out Label textLabel)
        {
            var pill = El("talent-curr-pill", pillName, extraClass: pillClass);
            textLabel = Lbl(initialText, "talent-curr-label", pillName + "-label");
            pill.Add(El("talent-orb", extraClass: orbClass));
            pill.Add(textLabel);
            return pill;
        }

        static VisualElement BuildRailTier(string railClass, string orbClass, string titleText, string countName, string initialCount, out Label countLabel)
        {
            var tier = El("talent-rail-tier", extraClass: railClass);
            var head = El("talent-rail-head");
            head.Add(El("talent-orb", extraClass: orbClass));
            head.Add(Lbl(titleText, "talent-rail-name"));
            countLabel = Lbl(initialCount, "talent-rail-count", countName);
            tier.Add(head);
            tier.Add(countLabel);
            return tier;
        }

        static VisualElement El(string className, string name = null, bool ignorePick = true, string extraClass = null)
        {
            var el = HudChrome.El(name, ignorePick);
            el.AddToClassList(className);
            if (extraClass != null) el.AddToClassList(extraClass);
            return el;
        }

        static Label Lbl(string text, string className, string name = null)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            if (name != null) l.name = name;
            l.AddToClassList(className);
            return l;
        }

        static string TierClass(TalentTier tier) => tier == TalentTier.Yellow ? "tier-yellow" : tier == TalentTier.Red ? "tier-red" : "tier-white";
    }
}
