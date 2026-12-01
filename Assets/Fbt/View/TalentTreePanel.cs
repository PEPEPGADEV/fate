using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic display descriptors for talent tiers and nodes (ready for per-hero overrides later).
    /// </summary>
    public static class TalentVisual
    {
        static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };
        static readonly Color WhiteTierColor = HudTheme.Hex(0xE8ECF4);

        static int LocalIndex(TalentNodeDef node) => node.Tier == TalentTier.White ? node.Index
            : node.Tier == TalentTier.Yellow ? node.Index - TalentCatalog.WhiteCount
            : node.Index - TalentCatalog.WhiteCount - TalentCatalog.YellowCount;

        public static string TitleOf(TalentNodeDef node, string loadout = null)
        {
            int local = LocalIndex(node);
            string num = (uint)local < (uint)Numerals.Length ? Numerals[local] : (local + 1).ToString();
            return $"{TierName(node.Tier)} талант {num}";
        }

        public static string GlyphOf(TalentNodeDef node, string loadout = null) =>
            $"{(node.Tier == TalentTier.Yellow ? "Ж" : node.Tier == TalentTier.Red ? "К" : "Б")}{LocalIndex(node) + 1}";

        public static string TierName(TalentTier tier) =>
            tier == TalentTier.Yellow ? "Жёлтый" : tier == TalentTier.Red ? "Красный" : "Белый";

        public static string TierTag(TalentTier tier) =>
            tier == TalentTier.Yellow ? "ЖЁЛТЫЙ · МЕХАНИКА" : tier == TalentTier.Red ? "КРАСНЫЙ · КЛЮЧЕВОЙ" : "БЕЛЫЙ · МАЛЫЙ БОНУС";

        public static string CurrencyName(TalentTier tier) =>
            tier == TalentTier.Yellow ? "жёлтой валюты" : tier == TalentTier.Red ? "красной валюты" : "белой валюты";

        public static string CurrencyShort(TalentTier tier) =>
            tier == TalentTier.Yellow ? "жёлтая" : tier == TalentTier.Red ? "красная" : "белая";

        public static string DescriptionOf(TalentNodeDef node, string loadout = null) => node.Tier switch
        {
            TalentTier.Yellow => "Ощутимое усиление и изменение механики одного из умений героя.\nЗаготовка: игровой эффект будет добавлен позже.",
            TalentTier.Red => "Ключевой талант, сильно меняющий механику умений героя.\nЗаготовка: игровой эффект будет добавлен позже.",
            _ => "Небольшой пассивный бонус к характеристикам героя.\nЗаготовка: игровой эффект будет добавлен позже.",
        };

        public static Color TierColor(TalentTier tier) =>
            tier == TalentTier.Yellow ? HudTheme.Gold : tier == TalentTier.Red ? HudTheme.Crimson : WhiteTierColor;
    }

    /// <summary>
    /// Hero-agnostic Talent Tree modal overlay: 14-node bottom-up DAG (8 White -> 4 Yellow -> 2 Red),
    /// procedural orthogonal Painter2D connectors, live currency pills, tier counters, and inspector bar.
    /// </summary>
    public sealed class TalentTreePanel
    {
        const float DefaultStageWidth = 740f;
        const float DefaultStageHeight = 356f;
        const float WhiteNodeSize = 60f, YellowNodeSize = 72f, RedNodeSize = 84f;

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
            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                if (nv.RejectUntil > 0f && now >= nv.RejectUntil)
                {
                    nv.RejectUntil = 0f;
                    nv.Root.EnableInClassList("rejected", false);
                }
            }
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
                bool prereqs = !unlocked && TalentCatalog.ArePrerequisitesMet(hero.Loadout, mask, def.Index);
                bool available = prereqs && TalentCatalog.CanUnlock(hero, def.Index);

                nv.Root.EnableInClassList("state-unlocked", unlocked);
                nv.Root.EnableInClassList("state-available", available);
                nv.Root.EnableInClassList("state-no-currency", prereqs && !available);
                nv.Root.EnableInClassList("state-locked", !unlocked && !prereqs);
                nv.Badge.text = unlocked ? "✓" : def.Cost.ToString();
            }

            edgeCanvas.MarkDirtyRepaint();
            RefreshDetailBar();
        }

        void RebuildNodes(IReadOnlyList<TalentNodeDef> tree, string loadout)
        {
            activeTree = tree ?? TalentCatalog.DefaultTree;
            nodesLayer.Clear();
            nodeViews.Clear();
            hoveredNodeIndex = -1;

            for (int i = 0; i < activeTree.Count; i++)
            {
                var def = activeTree[i];
                var el = El("talent-node", $"talent-node-{def.Index}", ignorePick: false);
                el.AddToClassList(TierClass(def.Tier));

                var pip = El("talent-node-pip");
                var glyph = Lbl(TalentVisual.GlyphOf(def, loadout), "talent-node-glyph");
                var badge = Lbl(def.Cost.ToString(), "talent-node-badge");
                el.Add(pip);
                el.Add(glyph);
                el.Add(badge);

                var nv = new NodeView { Root = el, Badge = badge, Def = def };
                int viewIdx = i;
                el.RegisterCallback<PointerEnterEvent>(_ => SetHovered(viewIdx));
                el.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredNodeIndex == viewIdx) SetHovered(-1); });
                el.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    e.StopPropagation();
                    OnNodeClicked(nv);
                });

                nodesLayer.Add(el);
                nodeViews.Add(nv);
            }

            LayoutNodes();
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
                : !TalentCatalog.ArePrerequisitesMet(currentHero.Loadout, currentHero.TalentMask, def.Index)
                    ? "Сначала изучите связанный талант ниже"
                    : $"Недостаточно {TalentVisual.CurrencyName(def.Tier)} (нужно {def.Cost})";
            feedbackNodeIndex = def.Index;
            feedbackUntil = Time.unscaledTime + 1.8f;
            nv.RejectUntil = Time.unscaledTime + 0.30f;
            nv.Root.EnableInClassList("rejected", true);
            RefreshDetailBar();
        }

        void LayoutNodes()
        {
            float w = stageWidth > 10f ? stageWidth : DefaultStageWidth;
            float h = stageHeight > 10f ? stageHeight : DefaultStageHeight;
            for (int i = 0; i < nodeViews.Count; i++)
            {
                var nv = nodeViews[i];
                float size = NodeSize(nv.Def.Tier);
                nv.Root.style.left = Mathf.Round(nv.Def.LayoutX * w - size * 0.5f);
                nv.Root.style.top = Mathf.Round(nv.Def.LayoutY * h - size * 0.5f);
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

            ushort mask = currentHero != null ? currentHero.TalentMask : (ushort)0;
            int hoveredDefIdx = hoveredNodeIndex >= 0 && hoveredNodeIndex < nodeViews.Count ? nodeViews[hoveredNodeIndex].Def.Index : -1;

            // Layered passes: 0 = locked, 1 = reachable, 2 = unlocked-to-unlocked (soft glow + crisp core).
            for (int pass = 0; pass < 3; pass++)
            {
                for (int cIdx = 0; cIdx < activeTree.Count; cIdx++)
                {
                    var child = activeTree[cIdx];
                    var parents = child.Parents;
                    if (parents == null || parents.Length == 0) continue;

                    bool childUnlocked = (mask & (1 << child.Index)) != 0;
                    var childPos = new Vector2(child.LayoutX * w, child.LayoutY * h);
                    Color tierColor = TalentVisual.TierColor(child.Tier);

                    for (int k = 0; k < parents.Length; k++)
                    {
                        int pIdx = parents[k];
                        if ((uint)pIdx >= (uint)activeTree.Count) continue;
                        var parent = activeTree[pIdx];
                        bool parentUnlocked = (mask & (1 << parent.Index)) != 0;
                        int edgeLayer = parentUnlocked ? (childUnlocked ? 2 : 1) : 0;
                        if (edgeLayer != pass) continue;

                        bool hi = hoveredDefIdx == child.Index || hoveredDefIdx == parent.Index;
                        var parentPos = new Vector2(parent.LayoutX * w, parent.LayoutY * h);
                        float midY = (parentPos.y + childPos.y) * 0.5f;

                        if (pass == 0)
                        {
                            var col = hi ? new Color(0.48f, 0.54f, 0.66f, 0.90f) : new Color(0.24f, 0.28f, 0.36f, 0.72f);
                            StrokeEdge(p, parentPos, childPos, midY, col, hi ? 2.8f : 2.1f);
                        }
                        else if (pass == 1)
                        {
                            var col = new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.88f : 0.56f);
                            StrokeEdge(p, parentPos, childPos, midY, col, hi ? 3.2f : 2.5f);
                        }
                        else
                        {
                            var glow = new Color(tierColor.r, tierColor.g, tierColor.b, hi ? 0.38f : 0.25f);
                            var core = HudTheme.Lighten(tierColor, 0.25f);
                            core.a = 0.96f;
                            StrokeEdge(p, parentPos, childPos, midY, glow, hi ? 9.5f : 7.8f);
                            StrokeEdge(p, parentPos, childPos, midY, core, hi ? 3.5f : 2.9f);
                        }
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
                detailDesc.text = "Белые (8) — малые бонусы · Жёлтые (4) — механики · Красные (2) — ключевые изменения. ЛКМ по доступному узлу — изучить.";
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
            bool prereqs = currentHero != null && TalentCatalog.ArePrerequisitesMet(loadout, currentHero.TalentMask, def.Index);
            bool canUnlock = currentHero != null && TalentCatalog.CanUnlock(currentHero, def.Index);
            bool nodeFeedback = showFeedback && feedbackNodeIndex == def.Index;

            detailStatus.style.display = DisplayStyle.Flex;
            detailStatus.EnableInClassList("status-unlocked", !nodeFeedback && unlocked);
            detailStatus.EnableInClassList("status-available", !nodeFeedback && canUnlock);
            detailStatus.EnableInClassList("status-error", nodeFeedback || (!unlocked && !canUnlock));
            detailStatus.text = nodeFeedback ? feedbackMessage
                : unlocked ? "✓ ИЗУЧЕНО"
                : canUnlock ? $"ЛКМ · {def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})"
                : !prereqs ? "ЗАБЛОКИРОВАНО"
                : $"НУЖНО: {def.Cost} ({TalentVisual.CurrencyShort(def.Tier)})";

            var parents = def.Parents;
            if (parents != null && parents.Length > 0)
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
        static float NodeSize(TalentTier tier) => tier == TalentTier.Yellow ? YellowNodeSize : tier == TalentTier.Red ? RedNodeSize : WhiteNodeSize;
    }
}
