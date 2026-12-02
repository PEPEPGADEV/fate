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
    public sealed class TalentTreePanel
    {
        const float DefaultStageWidth = 778f;
        const float DefaultStageHeight = 450f;

        sealed class NodeView
        {
            public VisualElement Root;
            public Label Badge;
            public TalentNodeDef Def;
            public float RejectUntil;
        }

        readonly GameNet net;
        readonly VisualElement overlay, edgeCanvas, nodesLayer;
        readonly VisualElement currWhitePill, currYellowPill, currRedPill;
        readonly Label subtitleLabel, currWhiteLabel, currYellowLabel, currRedLabel;
        readonly Label countWhiteLabel, countYellowLabel, countRedLabel;
        readonly Label detailTitle, detailTier, detailStatus, detailReq, detailDesc;
        readonly List<NodeView> nodeViews = new List<NodeView>(TalentCatalog.TotalCount);

        IReadOnlyList<TalentNodeDef> activeTree = TalentCatalog.DefaultTree;
        string activeLoadout, shownHeroLoadout, feedbackMessage;
        Simulation currentWorld;
        Unit currentHero;

        float stageWidth, stageHeight, feedbackUntil;
        int hoveredNodeIndex = -1, feedbackNodeIndex = -1;
        int shownWhite = -1, shownYellow = -1, shownRed = -1;
        ushort shownMask;
        bool forceRefresh = true;

        public bool IsOpen { get; private set; }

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
            var currencies = El("talent-currencies", ignorePick: false);
            currWhitePill = BuildCurrencyPill("talent-curr-white", "pill-white", "orb-white", "Белая: 0", out currWhiteLabel);
            currYellowPill = BuildCurrencyPill("talent-curr-yellow", "pill-yellow", "orb-yellow", "Жёлтая: 0", out currYellowLabel);
            currRedPill = BuildCurrencyPill("talent-curr-red", "pill-red", "orb-red", "Красная: 0", out currRedLabel);
            currencies.Add(currWhitePill);
            currencies.Add(currYellowPill);
            currencies.Add(currRedPill);

            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); Close(); })
            {
                name = "talent-close-btn", text = "✕", tooltip = "Закрыть (Esc)",
            };
            closeBtn.AddToClassList("talent-close-btn");
            headerRight.Add(currencies);
            headerRight.Add(closeBtn);
            header.Add(headerLeft);
            header.Add(headerRight);
            window.Add(header);

            // Body: left tier rail + right graph stage
            var body = El("talent-body", ignorePick: false);
            var tierRail = El("talent-tier-rail", "talent-tier-rail");
            tierRail.Add(BuildRailTier("rail-red", "orb-red", "КРАСНЫЕ", "talent-count-red", $"0 / {TalentCatalog.RedCount}", out countRedLabel));
            tierRail.Add(BuildRailTier("rail-yellow", "orb-yellow", "ЖЁЛТЫЕ", "talent-count-yellow", $"0 / {TalentCatalog.YellowCount}", out countYellowLabel));
            tierRail.Add(BuildRailTier("rail-white", "orb-white", "БЕЛЫЕ", "talent-count-white", $"0 / {TalentCatalog.WhiteCount}", out countWhiteLabel));
            body.Add(tierRail);

            var stage = El("talent-stage", "talent-tree-stage", ignorePick: false);
            edgeCanvas = new VisualElement { name = "talent-edge-canvas", pickingMode = PickingMode.Ignore };
            edgeCanvas.StretchToParentSize();
            edgeCanvas.generateVisualContent += DrawEdges;
            nodesLayer = new VisualElement { name = "talent-nodes-layer", pickingMode = PickingMode.Ignore };
            nodesLayer.StretchToParentSize();
            stage.Add(edgeCanvas);
            stage.Add(nodesLayer);
            stage.RegisterCallback<GeometryChangedEvent>(e =>
            {
                stageWidth = e.newRect.width;
                stageHeight = e.newRect.height;
                LayoutNodes();
                edgeCanvas.MarkDirtyRepaint();
            });
            stage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!TalentVisual.UsesEmblemHitTest(activeLoadout)) return;
                int defIdx = TalentVisual.HitTestCustomStage(activeLoadout, edgeCanvas.contentRect, e.localPosition);
                SetHovered(FindViewIndex(defIdx));
            });
            stage.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (TalentVisual.UsesEmblemHitTest(activeLoadout)) SetHovered(-1);
            });
            stage.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || !TalentVisual.UsesEmblemHitTest(activeLoadout)) return;
                int defIdx = TalentVisual.HitTestCustomStage(activeLoadout, edgeCanvas.contentRect, e.localPosition);
                int viewIdx = FindViewIndex(defIdx);
                if (viewIdx < 0) return;
                e.StopPropagation();
                SetHovered(viewIdx);
                OnNodeClicked(nodeViews[viewIdx]);
            });
            body.Add(stage);
            window.Add(body);

            // Bottom Detail / Inspector Bar
            var detailBar = El("talent-detail-bar", "talent-detail-bar");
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
            detailDesc = Lbl("", "talent-detail-desc", "talent-detail-desc");
            detailBar.Add(detailHead);
            detailBar.Add(detailReq);
            detailBar.Add(detailDesc);
            window.Add(detailBar);

            overlay.Add(window);

            // Insert before #lobby (same z-order layer as ScoreboardPanel so #menu F10 drawer stays above).
            var host = root?.Q("hud-root") ?? root;
            var lobbyEl = host?.Q("lobby");
            if (host != null)
            {
                int idx = lobbyEl != null ? host.IndexOf(lobbyEl) : -1;
                if (idx >= 0) host.Insert(idx, overlay);
                else host.Add(overlay);
            }

            RebuildNodes(TalentCatalog.DefaultTree, null);
            RefreshDetailBar();
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            hoveredNodeIndex = -1;
            ClearFeedback();
            forceRefresh = true;
            overlay.style.display = DisplayStyle.Flex;
            LayoutNodes();
            if (currentWorld != null && currentHero != null) RefreshFromHero(currentHero);
            else RefreshDetailBar();
            edgeCanvas.MarkDirtyRepaint();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClearFeedback();
            SetHovered(-1);
            overlay.style.display = DisplayStyle.None;
        }

        public void Update(Simulation world, Unit ownHero, bool lobbyHidden = false)
        {
            currentWorld = world;
            currentHero = ownHero;
            if (lobbyHidden || world == null || ownHero == null)
            {
                if (IsOpen) Close();
                return;
            }
            if (!IsOpen) return;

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
            if (rejectCleared) edgeCanvas.MarkDirtyRepaint();
            if (feedbackMessage != null && now >= feedbackUntil)
            {
                ClearFeedback();
                RefreshDetailBar();
            }

            if (ownHero.Loadout != activeLoadout)
            {
                activeLoadout = ownHero.Loadout;
                RebuildNodes(TalentCatalog.TreeForHero(activeLoadout), activeLoadout);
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

            if (!forceRefresh && mask == shownMask && wCurr == shownWhite && yCurr == shownYellow
                && rCurr == shownRed && hero.Loadout == shownHeroLoadout)
                return;

            forceRefresh = false;
            shownMask = mask;
            shownWhite = wCurr;
            shownYellow = yCurr;
            shownRed = rCurr;
            shownHeroLoadout = hero.Loadout;

            int totalUnlocked = TalentCatalog.CountUnlockedTotal(mask, hero.Loadout);
            int whiteUnlocked = TalentCatalog.CountUnlocked(mask, TalentTier.White, hero.Loadout);
            int yellowUnlocked = TalentCatalog.CountUnlocked(mask, TalentTier.Yellow, hero.Loadout);
            int redUnlocked = TalentCatalog.CountUnlocked(mask, TalentTier.Red, hero.Loadout);

            var hv = HeroVisual.For(hero.Loadout);
            string heroLabel = !string.IsNullOrEmpty(hv?.Name) ? hv.Name : (!string.IsNullOrEmpty(hv?.ShortName) ? hv.ShortName : "Герой");
            subtitleLabel.text = $"{heroLabel} · {totalUnlocked} / {activeTree.Count}";

            currWhiteLabel.text = $"Белая: {wCurr}";
            currYellowLabel.text = $"Жёлтая: {yCurr}";
            currRedLabel.text = $"Красная: {rCurr}";
            currWhitePill.EnableInClassList("has-currency", wCurr > 0);
            currYellowPill.EnableInClassList("has-currency", yCurr > 0);
            currRedPill.EnableInClassList("has-currency", rCurr > 0);

            countWhiteLabel.text = $"{whiteUnlocked} / {TalentCatalog.WhiteCount}";
            countYellowLabel.text = $"{yellowUnlocked} / {TalentCatalog.YellowCount}";
            countRedLabel.text = $"{redUnlocked} / {TalentCatalog.RedCount}";

            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                var def = nv.Def;
                bool unlocked = hero.HasTalent(def.Index);
                bool excluded = !unlocked && TalentCatalog.IsExcluded(hero.Loadout, mask, def.Index);
                bool prereqs = !unlocked && !excluded && TalentCatalog.ArePrerequisitesMet(hero.Loadout, mask, def.Index);
                bool available = prereqs && TalentCatalog.CanUnlock(hero, def.Index);

                nv.Root.EnableInClassList("state-unlocked", unlocked);
                nv.Root.EnableInClassList("state-excluded", excluded);
                nv.Root.EnableInClassList("state-available", available);
                nv.Root.EnableInClassList("state-no-currency", prereqs && !available);
                nv.Root.EnableInClassList("state-locked", !unlocked && !excluded && !prereqs);
                nv.Badge.text = unlocked ? "✓" : excluded ? "✕" : def.Cost.ToString();
            }

            edgeCanvas.MarkDirtyRepaint();
            RefreshDetailBar();
        }

        void RebuildNodes(IReadOnlyList<TalentNodeDef> tree, string loadout)
        {
            activeTree = tree ?? TalentCatalog.DefaultTree;
            bool emblemHit = TalentVisual.UsesEmblemHitTest(loadout);
            nodesLayer.EnableInClassList("compact-nodes", TalentVisual.UsesCompactNodes(loadout));
            nodesLayer.EnableInClassList("emblem-pins", emblemHit);
            nodesLayer.Clear();
            nodeViews.Clear();
            hoveredNodeIndex = -1;

            for (int i = 0; i < activeTree.Count; i++)
            {
                var def = activeTree[i];
                var el = El("talent-node", $"talent-node-{def.Index}", ignorePick: emblemHit);
                el.AddToClassList(TierClass(def.Tier));

                var pip = El("talent-node-pip");
                var glyph = Lbl(TalentVisual.GlyphOf(def, loadout), "talent-node-glyph");
                var badge = Lbl(def.Cost.ToString(), "talent-node-badge");
                el.Add(pip);
                el.Add(glyph);
                el.Add(badge);

                var nv = new NodeView { Root = el, Badge = badge, Def = def };
                if (!emblemHit)
                {
                    int viewIdx = i;
                    el.RegisterCallback<PointerEnterEvent>(_ => SetHovered(viewIdx));
                    el.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredNodeIndex == viewIdx) SetHovered(-1); });
                    el.RegisterCallback<PointerDownEvent>(e =>
                    {
                        if (e.button != 0) return;
                        e.StopPropagation();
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
            if (hoveredNodeIndex == viewIdx) return;
            if (hoveredNodeIndex >= 0 && hoveredNodeIndex < nodeViews.Count)
                nodeViews[hoveredNodeIndex].Root.EnableInClassList("hovered", false);
            hoveredNodeIndex = viewIdx;
            if (hoveredNodeIndex >= 0 && hoveredNodeIndex < nodeViews.Count)
                nodeViews[hoveredNodeIndex].Root.EnableInClassList("hovered", true);
            RefreshDetailBar();
            edgeCanvas.MarkDirtyRepaint();
        }

        void OnNodeClicked(NodeView nv)
        {
            if (currentHero == null) return;
            var def = nv.Def;
            if (TalentCatalog.CanUnlock(currentHero, def.Index))
            {
                GameAudioManager.PlayUiClick();
                ClearFeedback();
                net?.RequestUnlockTalent(def.Index);
                RefreshDetailBar();
                return;
            }

            feedbackMessage = currentHero.HasTalent(def.Index) ? "Талант уже изучен"
                : TalentCatalog.TryGetExcludedBy(currentHero.Loadout, currentHero.TalentMask, def.Index, out int chosenIdx)
                    ? $"Недоступно: уже выбран талант {GlyphAt(chosenIdx, currentHero.Loadout)}"
                : !TalentCatalog.ArePrerequisitesMet(currentHero.Loadout, currentHero.TalentMask, def.Index)
                    ? "Сначала изучите связанный талант"
                    : $"Недостаточно {TalentVisual.CurrencyName(def.Tier)} (нужно {def.Cost})";
            feedbackNodeIndex = def.Index;
            feedbackUntil = Time.unscaledTime + 1.8f;
            nv.RejectUntil = Time.unscaledTime + 0.30f;
            nv.Root.EnableInClassList("rejected", true);
            edgeCanvas.MarkDirtyRepaint();
            RefreshDetailBar();
        }

        void LayoutNodes()
        {
            float w = stageWidth > 10f ? stageWidth : DefaultStageWidth;
            float h = stageHeight > 10f ? stageHeight : DefaultStageHeight;
            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                float size = TalentVisual.NodeSize(activeLoadout, nv.Def.Tier, w, h);
                var pos = TalentVisual.MapNodePosition(activeLoadout, nv.Def, w, h);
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

        void DrawEdges(MeshGenerationContext ctx)
        {
            var rect = edgeCanvas.contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 4f || h <= 4f || activeTree == null || activeTree.Count == 0) return;

            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            ushort mask = currentHero != null ? currentHero.TalentMask : (ushort)0;
            ushort availMask = 0;
            int rejectedDefIdx = -1;
            float now = Time.unscaledTime;
            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                if (currentHero != null && TalentCatalog.CanUnlock(currentHero, nv.Def.Index))
                    availMask |= (ushort)(1 << nv.Def.Index);
                if (nv.RejectUntil > now)
                    rejectedDefIdx = nv.Def.Index;
            }
            int hoveredDefIdx = hoveredNodeIndex >= 0 && hoveredNodeIndex < nodeViews.Count ? nodeViews[hoveredNodeIndex].Def.Index : -1;

            if (TalentVisual.DrawCustomStage(p, rect, activeLoadout, activeTree, mask, availMask, hoveredDefIdx, rejectedDefIdx))
                return;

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

        void RefreshDetailBar()
        {
            bool showFeedback = !string.IsNullOrEmpty(feedbackMessage) && Time.unscaledTime < feedbackUntil;
            if (hoveredNodeIndex < 0 || hoveredNodeIndex >= nodeViews.Count)
            {
                detailTitle.text = "Выберите талант в древе";
                detailTier.style.display = DisplayStyle.None;
                detailReq.style.display = DisplayStyle.None;
                detailDesc.text = TalentVisual.StageHint(currentHero?.Loadout);
                detailStatus.EnableInClassList("status-unlocked", false);
                detailStatus.EnableInClassList("status-available", false);
                detailStatus.EnableInClassList("status-error", showFeedback);
                detailStatus.style.display = showFeedback ? DisplayStyle.Flex : DisplayStyle.None;
                if (showFeedback) detailStatus.text = feedbackMessage;
                return;
            }

            var def = nodeViews[hoveredNodeIndex].Def;
            string loadout = currentHero?.Loadout;
            detailTitle.text = TalentVisual.TitleOf(def, loadout);
            detailTier.style.display = DisplayStyle.Flex;
            detailTier.text = TalentVisual.TierTag(def.Tier);
            detailTier.EnableInClassList("tier-white", def.Tier == TalentTier.White);
            detailTier.EnableInClassList("tier-yellow", def.Tier == TalentTier.Yellow);
            detailTier.EnableInClassList("tier-red", def.Tier == TalentTier.Red);

            bool unlocked = currentHero != null && currentHero.HasTalent(def.Index);
            int chosenIdx = -1;
            bool excluded = currentHero != null && TalentCatalog.TryGetExcludedBy(loadout, currentHero.TalentMask, def.Index, out chosenIdx);
            bool prereqs = currentHero != null && TalentCatalog.ArePrerequisitesMet(loadout, currentHero.TalentMask, def.Index);
            bool canUnlock = currentHero != null && TalentCatalog.CanUnlock(currentHero, def.Index);
            bool nodeFeedback = showFeedback && feedbackNodeIndex == def.Index;

            detailStatus.style.display = DisplayStyle.Flex;
            detailStatus.EnableInClassList("status-unlocked", !nodeFeedback && unlocked);
            detailStatus.EnableInClassList("status-available", !nodeFeedback && canUnlock);
            detailStatus.EnableInClassList("status-error", nodeFeedback || (!unlocked && !canUnlock));
            detailStatus.text = nodeFeedback ? feedbackMessage
                : unlocked ? "✓ ИЗУЧЕНО"
                : excluded ? "✕ ВЫБРАН ДРУГОЙ"
                : canUnlock ? $"ЛКМ · {def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})"
                : !prereqs ? "ЗАБЛОКИРОВАНО"
                : $"НУЖНО: {def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})";

            var parents = def.Parents;
            if (excluded)
            {
                detailReq.text = $"Недоступно: уже изучен альтернативный талант ({GlyphAt(chosenIdx, loadout)})";
                detailReq.EnableInClassList("req-missing", true);
                detailReq.style.display = DisplayStyle.Flex;
            }
            else if (parents != null && parents.Length > 0)
            {
                string reqNames = FormatParentGlyphs(parents, loadout);
                detailReq.text = prereqs ? $"Требуется: {reqNames} · выполнено" : $"Требуется: {reqNames}";
                detailReq.EnableInClassList("req-missing", !prereqs && !unlocked);
                detailReq.style.display = DisplayStyle.Flex;
            }
            else
            {
                detailReq.style.display = DisplayStyle.None;
            }
            detailDesc.text = TalentVisual.DescriptionOf(def, loadout);
        }

        string FormatParentGlyphs(int[] parents, string loadout)
        {
            if (parents.Length == 1) return GlyphAt(parents[0], loadout);
            if (parents.Length == 2) return $"{GlyphAt(parents[0], loadout)} или {GlyphAt(parents[1], loadout)}";
            var parts = new string[parents.Length];
            for (int i = 0; i < parents.Length; i++) parts[i] = GlyphAt(parents[i], loadout);
            return string.Join(" или ", parts);
        }

        string GlyphAt(int index, string loadout) =>
            (uint)index < (uint)activeTree.Count ? TalentVisual.GlyphOf(activeTree[index], loadout) : (index + 1).ToString();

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
            var el = new VisualElement { pickingMode = ignorePick ? PickingMode.Ignore : PickingMode.Position };
            if (name != null) el.name = name;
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
