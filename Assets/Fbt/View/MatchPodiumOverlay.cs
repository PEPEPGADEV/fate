using System;
using System.Collections.Generic;
using System.Globalization;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// End-of-match &amp; test-lobby podium overlay: drives <see cref="MatchPodiumStage"/> and displays
    /// the top ceremonial victory banner, 3 world-anchored nomination plaques (Cock diff / Hands diff / aura diff),
    /// LMB camera orbit hit-zone, and bottom action dock (Scoreboard, Rematch, New Draft, Return to Lobby / Arena).
    /// </summary>
    internal sealed class MatchPodiumOverlay
    {
        static readonly CultureInfo RuSpaceFormat = CreateSpaceNumberFormat();

        static CultureInfo CreateSpaceNumberFormat()
        {
            var ci = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            ci.NumberFormat.NumberGroupSeparator = " ";
            return ci;
        }

        sealed class PlaqueView
        {
            public VisualElement Root;
            public ChamferFrame Frame;
            public Label Title;
            public Label Subtitle;
            public VisualElement TeamStripe;
            public Label HeroName;
            public Label PlayerMeta;
            public Label PrimaryValue;
            public Label DetailText;
        }

        readonly GameNet net;
        readonly Action toggleScoreboard;
        readonly Action returnToLobby;
        readonly MatchPodiumStage stage = new MatchPodiumStage();

        readonly VisualElement container;
        readonly VisualElement plaquesLayer;
        readonly VisualElement stageHit;
        readonly VisualElement headerPlaque;
        readonly ChamferFrame headerFrame;
        readonly Label eyebrowLabel;
        readonly Label titleLabel;
        readonly Label blueScoreLabel;
        readonly Label redScoreLabel;
        readonly Label roundMetaLabel;
        readonly Label previewBadge;
        readonly VisualElement footerDock;
        readonly VisualElement hostActionsRow;
        readonly Button scoreboardBtn;
        readonly Button rematchBtn;
        readonly Button draftBtn;
        readonly Button lobbyBtn;
        readonly Button exitPreviewBtn;
        readonly PlaqueView[] plaques = new PlaqueView[3];
        readonly Vector2[] projectedPositions = new Vector2[3];
        readonly bool[] hasProjected = new bool[3];

        bool dragging;
        int capturedPointerId = -1;
        Vector2 lastDragPos;
        bool wasVisible;
        MatchAwardSummary lastSummary;
        bool lastUsingDemo;

        public bool IsActive { get; private set; }

        public MatchPodiumOverlay(
            VisualElement root,
            GameNet net,
            Action toggleScoreboard,
            Action returnToLobby)
        {
            this.net = net;
            this.toggleScoreboard = toggleScoreboard;
            this.returnToLobby = returnToLobby;

            container = root?.Q("match-victory");
            if (container == null) return;

            container.Clear();
            container.RemoveFromClassList("overlay");
            container.AddToClassList("podium-overlay");
            container.pickingMode = PickingMode.Ignore;
            container.style.display = DisplayStyle.None;

            // 1. Open 3D Stage LMB Orbit Hit-Zone (fills full screen behind plaques & bars)
            stageHit = new VisualElement { name = "podium-stage-hit" };
            stageHit.AddToClassList("podium-stage-hit");
            BindStageOrbit(stageHit);
            container.Add(stageHit);

            // 2. Floating World-Anchored Nomination Plaques Layer
            plaquesLayer = new VisualElement { name = "podium-plaques", pickingMode = PickingMode.Ignore };
            plaquesLayer.AddToClassList("podium-plaques-layer");
            container.Add(plaquesLayer);

            plaques[MatchPodiumStage.SlotCenterCock] = BuildPlaque(
                "podium-plaque-cock", "podium-plaque-center",
                "icon_crown", "COCK DIFF", "ЛУЧШИЙ KDA",
                HudTheme.Gold, HudTheme.GoldBright);
            plaques[MatchPodiumStage.SlotLeftHands] = BuildPlaque(
                "podium-plaque-hands", "podium-plaque-side",
                "icon_swords", "HANDS DIFF", "НАИБОЛЬШИЙ УРОН",
                HudTheme.Crimson, HudTheme.CrimsonSoft);
            plaques[MatchPodiumStage.SlotRightAura] = BuildPlaque(
                "podium-plaque-aura", "podium-plaque-side",
                "icon_grail", "AURA DIFF", "КОНТЕСТ ЗОНЫ",
                HudTheme.Mana, HudTheme.ManaSoft);

            for (int i = 0; i < plaques.Length; i++)
                plaquesLayer.Add(plaques[i].Root);

            // 3. Top Ceremonial Header
            var topWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            topWrap.AddToClassList("podium-top-wrap");
            headerPlaque = new VisualElement { name = "podium-header", pickingMode = PickingMode.Ignore };
            headerPlaque.AddToClassList("podium-header");
            headerPlaque.AddToClassList("chamfer-host");
            headerFrame = ChamferFrame.Attach(headerPlaque, cut: 13f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.08f);

            eyebrowLabel = new Label("ИТОГИ МАТЧА  ·  ВОЙНА СВЯТОГО ГРААЛЯ") { pickingMode = PickingMode.Ignore };
            eyebrowLabel.AddToClassList("podium-eyebrow");

            titleLabel = new Label("ПОБЕДА") { pickingMode = PickingMode.Ignore };
            titleLabel.AddToClassList("podium-title");

            var scoreRow = new VisualElement { pickingMode = PickingMode.Ignore };
            scoreRow.AddToClassList("podium-score-row");
            blueScoreLabel = new Label("0") { pickingMode = PickingMode.Ignore };
            blueScoreLabel.AddToClassList("podium-score");
            blueScoreLabel.AddToClassList("podium-score-blue");
            var sep = new Label(":") { pickingMode = PickingMode.Ignore };
            sep.AddToClassList("podium-score-sep");
            redScoreLabel = new Label("0") { pickingMode = PickingMode.Ignore };
            redScoreLabel.AddToClassList("podium-score");
            redScoreLabel.AddToClassList("podium-score-red");
            roundMetaLabel = new Label("") { pickingMode = PickingMode.Ignore };
            roundMetaLabel.AddToClassList("podium-round-meta");

            scoreRow.Add(blueScoreLabel);
            scoreRow.Add(sep);
            scoreRow.Add(redScoreLabel);

            headerPlaque.Add(eyebrowLabel);
            headerPlaque.Add(titleLabel);
            headerPlaque.Add(scoreRow);
            headerPlaque.Add(roundMetaLabel);
            topWrap.Add(headerPlaque);
            container.Add(topWrap);

            // 4. Bottom Compact Ceremonial Action Dock
            var bottomWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            bottomWrap.AddToClassList("podium-bottom-wrap");
            footerDock = new VisualElement { name = "podium-footer" };
            footerDock.AddToClassList("podium-footer");
            footerDock.AddToClassList("chamfer-host");
            ChamferFrame.Attach(footerDock, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.06f);

            var leftMeta = new VisualElement { pickingMode = PickingMode.Ignore };
            leftMeta.AddToClassList("podium-footer-left");
            var dragHint = new Label("ЛКМ — вращать камеру") { pickingMode = PickingMode.Ignore };
            dragHint.AddToClassList("podium-drag-hint");
            previewBadge = new Label("ДЕМО-СТАТИСТИКА") { pickingMode = PickingMode.Ignore };
            previewBadge.AddToClassList("podium-demo-badge");
            previewBadge.style.display = DisplayStyle.None;
            leftMeta.Add(dragHint);
            leftMeta.Add(previewBadge);

            var actions = new VisualElement();
            actions.AddToClassList("podium-footer-actions");

            scoreboardBtn = MakeBtn("ТАБЛИЦА СЧЁТА", "podium-btn", () => this.toggleScoreboard?.Invoke());

            hostActionsRow = new VisualElement();
            hostActionsRow.AddToClassList("podium-host-actions");
            rematchBtn = MakeBtn("РЕВАНШ", "podium-btn primary", () => this.net?.RequestRematch());
            draftBtn = MakeBtn("НОВЫЙ ДРАФТ", "podium-btn", () => this.net?.RequestReturnToDraft());
            hostActionsRow.Add(rematchBtn);
            hostActionsRow.Add(draftBtn);

            lobbyBtn = MakeBtn("В ЛОББИ", "podium-btn", () => this.returnToLobby?.Invoke());
            exitPreviewBtn = MakeBtn("ВЕРНУТЬСЯ НА АРЕНУ", "podium-btn primary", () =>
            {
                if (this.net != null) this.net.PreviewPodium = false;
            });

            actions.Add(scoreboardBtn);
            actions.Add(hostActionsRow);
            actions.Add(lobbyBtn);
            actions.Add(exitPreviewBtn);

            footerDock.Add(leftMeta);
            footerDock.Add(actions);
            bottomWrap.Add(footerDock);
            container.Add(bottomWrap);
        }

        static Button MakeBtn(string text, string classes, Action onClick)
        {
            var b = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = text };
            var parts = classes.Split(' ');
            for (int i = 0; i < parts.Length; i++)
                if (!string.IsNullOrEmpty(parts[i])) b.AddToClassList(parts[i]);
            return b;
        }

        static PlaqueView BuildPlaque(
            string name,
            string sizeClass,
            string iconStem,
            string title,
            string subtitle,
            Color borderColor,
            Color accentColor)
        {
            var root = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            root.AddToClassList("podium-plaque");
            root.AddToClassList(sizeClass);
            root.AddToClassList("chamfer-host");
            var frame = ChamferFrame.Attach(root, cut: 10f, border: borderColor, accent: accentColor, shadow: 8f, sheen: 0.08f);

            var topBar = new VisualElement { pickingMode = PickingMode.Ignore };
            topBar.AddToClassList("podium-plaque-top");
            var icon = HudStyleEngine.CreateIcon(iconStem, "podium-award-icon");
            icon.style.unityBackgroundImageTintColor = accentColor;
            var titleStack = new VisualElement { pickingMode = PickingMode.Ignore };
            titleStack.AddToClassList("podium-award-titles");
            var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("podium-award-title");
            titleLbl.style.color = accentColor;
            var subLbl = new Label(subtitle) { pickingMode = PickingMode.Ignore };
            subLbl.AddToClassList("podium-award-sub");
            titleStack.Add(titleLbl);
            titleStack.Add(subLbl);
            topBar.Add(icon);
            topBar.Add(titleStack);

            var heroRow = new VisualElement { pickingMode = PickingMode.Ignore };
            heroRow.AddToClassList("podium-hero-row");
            var stripe = new VisualElement { pickingMode = PickingMode.Ignore };
            stripe.AddToClassList("podium-team-stripe");
            var heroCol = new VisualElement { pickingMode = PickingMode.Ignore };
            heroCol.AddToClassList("podium-hero-col");
            var heroLbl = new Label("—") { pickingMode = PickingMode.Ignore };
            heroLbl.AddToClassList("podium-award-hero");
            var playerLbl = new Label("") { pickingMode = PickingMode.Ignore };
            playerLbl.AddToClassList("podium-award-player");
            heroCol.Add(heroLbl);
            heroCol.Add(playerLbl);
            heroRow.Add(stripe);
            heroRow.Add(heroCol);

            var metricBox = new VisualElement { pickingMode = PickingMode.Ignore };
            metricBox.AddToClassList("podium-metric-box");
            var valLbl = new Label("0") { pickingMode = PickingMode.Ignore };
            valLbl.AddToClassList("podium-award-value");
            valLbl.style.color = accentColor;
            var detailLbl = new Label("") { pickingMode = PickingMode.Ignore };
            detailLbl.AddToClassList("podium-award-detail");
            metricBox.Add(valLbl);
            metricBox.Add(detailLbl);

            root.Add(topBar);
            root.Add(heroRow);
            root.Add(metricBox);

            return new PlaqueView
            {
                Root = root,
                Frame = frame,
                Title = titleLbl,
                Subtitle = subLbl,
                TeamStripe = stripe,
                HeroName = heroLbl,
                PlayerMeta = playerLbl,
                PrimaryValue = valLbl,
                DetailText = detailLbl,
            };
        }

        void ReleaseOrbitCapture()
        {
            dragging = false;
            int ptrId = capturedPointerId;
            capturedPointerId = -1;
            if (stageHit != null && ptrId >= 0 && stageHit.HasPointerCapture(ptrId))
                stageHit.ReleasePointer(ptrId);
        }

        void BindStageOrbit(VisualElement hit)
        {
            hit.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                ReleaseOrbitCapture();
                dragging = true;
                capturedPointerId = e.pointerId;
                lastDragPos = e.position;
                hit.CapturePointer(e.pointerId);
            });
            hit.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!dragging) return;
                Vector2 cur = e.position;
                Vector2 delta = cur - lastDragPos;
                lastDragPos = cur;
                stage.AddOrbit(delta.x * 0.18f, -delta.y * 0.08f);
            });
            hit.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.button == 0 || !dragging)
                {
                    if (hit.HasPointerCapture(e.pointerId))
                        hit.ReleasePointer(e.pointerId);
                    if (capturedPointerId == e.pointerId) capturedPointerId = -1;
                }
                if (e.button != 0 || !dragging) return;
                dragging = false;
            });
            hit.RegisterCallback<PointerCaptureOutEvent>(_ => { dragging = false; capturedPointerId = -1; });
        }

        public void UpdateUi(Simulation world, Unit own, bool active, bool realMatchEnded)
        {
            IsActive = active;
            if (container == null) return;

            if (!active || world == null)
            {
                ReleaseOrbitCapture();
                if (wasVisible)
                {
                    wasVisible = false;
                    container.style.display = DisplayStyle.None;
                }
                return;
            }

            if (!wasVisible)
            {
                wasVisible = true;
                container.style.display = DisplayStyle.Flex;
            }

            var rounds = world.Rounds;
            int ownTeam = own != null ? own.Team : -1;
            bool isPreview = !realMatchEnded;

            if (isPreview)
            {
                eyebrowLabel.text = "ПРЕВЬЮ ЦЕРЕМОНИИ  ·  ТЕСТОВОЕ ЛОББИ";
                titleLabel.text = "ПЬЕДЕСТАЛ ПОЧЁТА";
                titleLabel.style.color = HudTheme.GoldBright;
                headerFrame?.SetColors(HudTheme.Gold, HudTheme.GoldBright);
            }
            else if (ownTeam == 0 || ownTeam == 1)
            {
                bool won = rounds.MatchWinner == ownTeam;
                eyebrowLabel.text = "ИТОГИ МАТЧА  ·  ВОЙНА СВЯТОГО ГРААЛЯ";
                titleLabel.text = won ? "ПОБЕДА" : "ПОРАЖЕНИЕ";
                Color accent = won ? HudTheme.GoldBright : HudTheme.CrimsonSoft;
                Color border = won ? HudTheme.Gold : HudTheme.Crimson;
                titleLabel.style.color = accent;
                headerFrame?.SetColors(border, accent);
            }
            else
            {
                eyebrowLabel.text = "ИТОГИ МАТЧА  ·  ВОЙНА СВЯТОГО ГРААЛЯ";
                titleLabel.text = rounds.MatchWinner == 0 ? "ПОБЕДА КОМАНДЫ 1"
                    : rounds.MatchWinner == 1 ? "ПОБЕДА КОМАНДЫ 2"
                    : "МАТЧ ЗАВЕРШЁН";
                Color accent = rounds.MatchWinner == 0 ? HudTheme.ManaSoft
                    : rounds.MatchWinner == 1 ? HudTheme.CrimsonSoft
                    : HudTheme.GoldBright;
                Color border = rounds.MatchWinner == 0 ? HudTheme.Mana
                    : rounds.MatchWinner == 1 ? HudTheme.Crimson
                    : HudTheme.Gold;
                titleLabel.style.color = accent;
                headerFrame?.SetColors(border, accent);
            }

            blueScoreLabel.text = rounds.Team0Score.ToString();
            redScoreLabel.text = rounds.Team1Score.ToString();
            roundMetaLabel.text = rounds.RoundNumber > 0
                ? $"КОМАНДА 1  vs  КОМАНДА 2  ·  РАУНДОВ: {rounds.RoundNumber}"
                : "КОМАНДА 1  vs  КОМАНДА 2";

            var evaluated = MatchAwards.Evaluate(world);
            bool useDemo = isPreview && !evaluated.HasAnyStats;
            lastSummary = useDemo ? BuildPreviewFallback(world, evaluated) : evaluated;
            lastUsingDemo = useDemo;

            previewBadge.style.display = useDemo ? DisplayStyle.Flex : DisplayStyle.None;

            BindWinnerPlaque(plaques[MatchPodiumStage.SlotCenterCock], lastSummary.CockDiff, useDemo);
            BindWinnerPlaque(plaques[MatchPodiumStage.SlotLeftHands], lastSummary.HandsDiff, useDemo);
            BindWinnerPlaque(plaques[MatchPodiumStage.SlotRightAura], lastSummary.AuraDiff, useDemo);

            bool hosting = net != null && net.IsHostAuthority;
            hostActionsRow.style.display = !isPreview && hosting ? DisplayStyle.Flex : DisplayStyle.None;
            if (draftBtn != null)
                draftBtn.style.display = !isPreview && hosting && !net.IsSoloSandbox ? DisplayStyle.Flex : DisplayStyle.None;
            lobbyBtn.style.display = !isPreview ? DisplayStyle.Flex : DisplayStyle.None;
            exitPreviewBtn.style.display = isPreview ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void UpdateStage(Camera cam, UnitViews views, bool active)
        {
            if (!active)
            {
                stage.UpdateStage(cam, views, false, null, null, null, GameSettings.Current.UiStyle);
                return;
            }

            stage.UpdateStage(
                cam,
                views,
                true,
                lastSummary.CockDiff.Valid ? lastSummary.CockDiff.HeroLoadout : null,
                lastSummary.HandsDiff.Valid ? lastSummary.HandsDiff.HeroLoadout : null,
                lastSummary.AuraDiff.Valid ? lastSummary.AuraDiff.HeroLoadout : null,
                GameSettings.Current.UiStyle);

            PositionPlaques(cam);
        }

        void PositionPlaques(Camera cam)
        {
            if (plaquesLayer?.panel == null || cam == null) return;
            var layerRect = plaquesLayer.contentRect;
            if (layerRect.width <= 10f || layerRect.height <= 10f) return;

            for (int i = 0; i < 3; i++)
            {
                Vector3 anchor = stage.GetPlaqueWorldAnchor(i);
                hasProjected[i] = HudChrome.TryWorldToLocal(plaquesLayer, cam, anchor, out projectedPositions[i]);
            }

            float centerW = PlaqueWidth(plaques[MatchPodiumStage.SlotCenterCock].Root, 258f);
            float leftW = PlaqueWidth(plaques[MatchPodiumStage.SlotLeftHands].Root, 236f);
            float rightW = PlaqueWidth(plaques[MatchPodiumStage.SlotRightAura].Root, 236f);
            float margin = 16f;
            float gap = 14f;

            float cx = hasProjected[0] ? projectedPositions[0].x : layerRect.width * 0.50f;
            float lx = hasProjected[1] ? projectedPositions[1].x : layerRect.width * 0.25f;
            float rx = hasProjected[2] ? projectedPositions[2].x : layerRect.width * 0.75f;

            // Keep all three plaques comfortably inside viewport and non-overlapping
            cx = Mathf.Clamp(cx, margin + leftW + gap + centerW * 0.5f, layerRect.width - margin - rightW - gap - centerW * 0.5f);
            lx = Mathf.Min(lx, cx - centerW * 0.5f - gap - leftW * 0.5f);
            lx = Mathf.Max(lx, margin + leftW * 0.5f);
            rx = Mathf.Max(rx, cx + centerW * 0.5f + gap + rightW * 0.5f);
            rx = Mathf.Min(rx, layerRect.width - margin - rightW * 0.5f);

            float maxBottomY = layerRect.height - 96f;
            float minTopY = 172f;
            float cy = Mathf.Clamp(hasProjected[0] ? projectedPositions[0].y : layerRect.height * 0.70f, minTopY, maxBottomY - 64f);
            float ly = Mathf.Clamp(hasProjected[1] ? projectedPositions[1].y : layerRect.height * 0.74f, minTopY, maxBottomY - 56f);
            float ry = Mathf.Clamp(hasProjected[2] ? projectedPositions[2].y : layerRect.height * 0.75f, minTopY, maxBottomY - 56f);

            ApplyPlaquePos(plaques[MatchPodiumStage.SlotCenterCock].Root, cx, cy, lastSummary.CockDiff.Valid);
            ApplyPlaquePos(plaques[MatchPodiumStage.SlotLeftHands].Root, lx, ly, lastSummary.HandsDiff.Valid);
            ApplyPlaquePos(plaques[MatchPodiumStage.SlotRightAura].Root, rx, ry, lastSummary.AuraDiff.Valid);
        }

        static float PlaqueWidth(VisualElement el, float fallback)
        {
            float w = el.resolvedStyle.width;
            return !float.IsNaN(w) && w > 40f ? w : fallback;
        }

        static void ApplyPlaquePos(VisualElement el, float x, float y, bool visible)
        {
            el.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            el.style.left = Mathf.Round(x);
            el.style.top = Mathf.Round(y);
        }

        void BindWinnerPlaque(PlaqueView pv, in MatchAwardWinner w, bool isDemo)
        {
            if (!w.Valid)
            {
                pv.Root.style.display = DisplayStyle.None;
                return;
            }
            pv.Root.style.display = DisplayStyle.Flex;

            var hv = HeroVisual.For(w.HeroLoadout);
            pv.HeroName.text = (hv.Name ?? w.HeroLoadout).ToUpperInvariant();

            string teamLabel = w.Team == 0 ? "КОМАНДА 1" : w.Team == 1 ? "КОМАНДА 2" : "АРЕНА";
            Color teamCol = w.Team == 0 ? HudTheme.Mana : w.Team == 1 ? HudTheme.Crimson : HudTheme.Gold;
            pv.TeamStripe.style.backgroundColor = teamCol;

            string playerName = ResolvePlayerName(w.UnitId);
            pv.PlayerMeta.text = !string.IsNullOrEmpty(playerName)
                ? $"{playerName}  ·  {teamLabel}"
                : isDemo ? $"ДЕМО  ·  {teamLabel}" : teamLabel;

            switch (w.Kind)
            {
                case MatchAwardKind.CockDiff:
                    pv.PrimaryValue.text = $"KDA {w.KdaRatio:0.##}";
                    pv.DetailText.text = $"{w.Kills} / {w.Deaths} / {w.Assists}   (У / С / П)";
                    break;
                case MatchAwardKind.HandsDiff:
                    int dmg = Mathf.RoundToInt(w.TotalDamageDealt);
                    pv.PrimaryValue.text = dmg.ToString("N0", RuSpaceFormat);
                    pv.DetailText.text = "СУММАРНЫЙ УРОН";
                    break;
                case MatchAwardKind.AuraDiff:
                    pv.PrimaryValue.text = FormatZoneDuration(w.ZoneContestSeconds);
                    pv.DetailText.text = "ВРЕМЯ КОНТЕСТА ЗОНЫ";
                    break;
            }
        }

        string ResolvePlayerName(int unitId)
        {
            if (net == null || unitId < 0) return null;
            var slots = net.LobbySlots;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].UnitId == unitId && !string.IsNullOrWhiteSpace(slots[i].PlayerName))
                    return slots[i].PlayerName;
            return null;
        }

        internal static string FormatZoneDuration(float seconds)
        {
            float clamped = Mathf.Max(0f, seconds);
            if (clamped >= 60f)
            {
                int totalSec = Mathf.FloorToInt(clamped);
                return $"{totalSec / 60}м {totalSec % 60:00}с";
            }
            return $"{clamped:0.0} с";
        }

        MatchAwardSummary BuildPreviewFallback(Simulation world, MatchAwardSummary evaluated)
        {
            // Collect real heroes currently on the arena first, then fill up to 3 distinct showcase heroes
            var picks = new List<(int id, int team, string loadout)>(3);
            var usedLoadouts = new HashSet<string>(StringComparer.Ordinal);
            if (world != null)
            {
                for (int i = 0; i < world.Units.Count && picks.Count < 3; i++)
                {
                    var u = world.Units[i];
                    if (!Simulation.IsRoundHero(u)) continue;
                    picks.Add((u.Id, u.Team, u.Loadout));
                    usedLoadouts.Add(u.Loadout);
                }
            }
            var playable = Loadouts.PlayableHeroes;
            for (int i = 0; i < playable.Count && picks.Count < 3; i++)
            {
                if (usedLoadouts.Contains(playable[i])) continue;
                picks.Add((-1, picks.Count % 2, playable[i]));
                usedLoadouts.Add(playable[i]);
            }
            if (picks.Count == 0) return evaluated;

            var p0 = picks[0];
            var p1 = picks.Count > 1 ? picks[1] : p0;
            var p2 = picks.Count > 2 ? picks[2] : p1;

            return new MatchAwardSummary(
                new MatchAwardWinner(MatchAwardKind.CockDiff, p0.id, p0.team, p0.loadout, kills: 9, deaths: 2, assists: 4, totalDamageDealt: 14200f, zoneContestSeconds: 31.4f),
                new MatchAwardWinner(MatchAwardKind.HandsDiff, p1.id, p1.team, p1.loadout, kills: 7, deaths: 4, assists: 3, totalDamageDealt: 24680f, zoneContestSeconds: 22.8f),
                new MatchAwardWinner(MatchAwardKind.AuraDiff, p2.id, p2.team, p2.loadout, kills: 5, deaths: 3, assists: 6, totalDamageDealt: 12940f, zoneContestSeconds: 54.6f),
                hasAnyStats: false);
        }

        public void Dispose(Camera cam)
        {
            ReleaseOrbitCapture();
            wasVisible = false;
            IsActive = false;
            stage.Dispose(cam);
        }
    }
}
