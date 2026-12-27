using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Match feedback HUD: buy-phase &amp; round banners, deduplicated kill feed, match pause overlay,
    /// Tab scoreboard modal (fog-safe enemy items/boons), training dummy DPS card, and host rematch actions.
    /// </summary>
    internal sealed class ScoreboardPanel
    {
        const int MaxKillRows = 5;
        const float KillRowDuration = 6.0f, FightBannerDuration = 1.8f, RoundEndBannerDuration = 2.6f, TapThresholdSeconds = 0.22f;
        const int EventHistoryLimit = 256;

        sealed class SeenEventBuffer
        {
            readonly HashSet<uint> set = new HashSet<uint>();
            readonly Queue<uint> order = new Queue<uint>(EventHistoryLimit + 1);
            public bool TryAdd(uint id)
            {
                if (!set.Add(id)) return false;
                order.Enqueue(id);
                while (order.Count > EventHistoryLimit) set.Remove(order.Dequeue());
                return true;
            }
            public void Clear() { set.Clear(); order.Clear(); }
        }

        sealed class KillFeedRow { public VisualElement Root; public int VictimId; public long SimTick; public float Remaining; public float ShownOpacity = -1f; }

        sealed class FogSnapshot
        {
            public readonly ItemId[] Items = new ItemId[ItemCatalog.MainSlotCount];
            public readonly ushort[] Charges = new ushort[ItemCatalog.MainSlotCount];
            public bool HasRelic;
            public byte GrailMask;
            public Texture2D HeroPortrait;
        }

        sealed class ScoreRowView
        {
            public int BoundUnitId = -1;
            public VisualElement Root, HeroPortrait, MasterPortrait, TransferCell;
            public Label DcTag, HeroName, MasterName, Kda, DmgRound, DmgTotal, ZoneTime, Gold, RelicBadge, TransferDash;
            public readonly Button[] TransferBtns = new Button[4];
            public readonly VisualElement[] ItemIcons = new VisualElement[ItemCatalog.MainSlotCount];
            public readonly Label[] ItemCharges = new Label[ItemCatalog.MainSlotCount];
            public readonly Label[] ItemCooldowns = new Label[ItemCatalog.MainSlotCount];
            public readonly VisualElement[] BoonPips = new VisualElement[RoundState.GrailBoonCount];
            public readonly ItemId[] ShownItemIds = new ItemId[ItemCatalog.MainSlotCount];
            public readonly ushort[] ShownItemCharges = new ushort[ItemCatalog.MainSlotCount];
            public readonly int[] ShownItemSeconds = new int[ItemCatalog.MainSlotCount];
            public bool ItemsInitialized;
            public string ShownHeroLoadout, ShownMasterLoadout, ShownPlayerName;
            public Texture2D ShownHeroPortrait;
            public int ShownKills = -1, ShownDeaths = -1, ShownAssists = -1, ShownDmgRound = -1, ShownDmgTotal = -1, ShownZoneTenths = -1, ShownGold = int.MinValue;
            public bool ShownGoldAlly;
            public int ShownTransferSig = int.MinValue;
            public sbyte ShownIsOwn = -1, ShownDead = -1, ShownDcState = -1, ShownHasRelic = -1;
            public int ShownGrailMask = -1;
        }

        static readonly int[] ScoreTransferAmounts = { 100, 500, 1000, -1 };
        static readonly string[] ScoreTransferLabels = { "+100", "+500", "+1К", "ВСЁ" };
        Unit activeSenderHero;

        readonly GameNet net;
        readonly VisualElement bannerStack, buyCard, roundEndCard, fightCard;
        readonly ChamferFrame roundEndFrame;
        readonly Label buyTitle, buySubtitle, roundEndTitle, fightTitle;
        readonly VisualElement killFeedRoot, pauseBackdrop, dummyCard, menuRoot;
        readonly Label pauseSubtitle, pauseHint, dummyHits, dummyDamage, dummyLast, dummyDps;
        readonly VisualElement scoreboardBackdrop, team0RowsHost, team1RowsHost;
        readonly Label scoreboardTitle, team0ScoreLabel, team1ScoreLabel;
        VisualElement victoryHostActions;
        Button victoryDraftButton;

        readonly SeenEventBuffer seenWorldEvents = new SeenEventBuffer();
        readonly SeenEventBuffer seenRemoteEvents = new SeenEventBuffer();
        readonly List<KillFeedRow> killRows = new List<KillFeedRow>(MaxKillRows);
        readonly Dictionary<int, FogSnapshot> fogCache = new Dictionary<int, FogSnapshot>();
        readonly List<ScoreRowView> team0Rows = new List<ScoreRowView>(4);
        readonly List<ScoreRowView> team1Rows = new List<ScoreRowView>(4);

        bool pinnedOpen, holdOpen, minimalHud, suppressWorldChrome, shownDrawerOpen, fpModeHud;
        float holdStartUnscaled = -1f, roundEndTimer, fightTimer;
        int trackedRound = -1, trackedEventSkipSeq = -1, shownBuyRound = -1, shownBuySec = -1, shownBuyMode = -1, shownPauseTeam = -99;
        bool trackedBuyPhase, trackedDuelIntro, trackedMatchEnded, wasFogRound1Buy;

        internal bool IsBannerActive => bannerStack != null && bannerStack.style.display == DisplayStyle.Flex;
        int prevFogMatchSeq = -1;
        Simulation lastFogWorld;
        long lastEventWorldTick = -1, lastFogWorldTick = -1, lastSampledFogTick = -1;
        string shownPauseKey;
        int shownDummyHits = -1, shownDummyDmg = -1, shownDummyLast = -1, shownDummyDps = -1;
        int shownScoreRound = -1, shownScore0 = -1, shownScore1 = -1;

        static void SetDisplay(VisualElement el, DisplayStyle next)
        {
            if (el != null && el.style.display != next)
                el.style.display = next;
        }

        public bool IsOpen => pinnedOpen || holdOpen;
        public void SetMinimalHud(bool minimal) => minimalHud = minimal;
        public void SetSuppressWorldChrome(bool suppress) => suppressWorldChrome = suppress;

        public void SetDrawerOpen(bool open)
        {
            if (open == shownDrawerOpen) return;
            shownDrawerOpen = open;
            SyncDummyCardPosition();
        }

        public void SetFirstPersonHud(bool fpMode)
        {
            if (fpMode == fpModeHud) return;
            fpModeHud = fpMode;
            SyncDummyCardPosition();
        }

        void SyncDummyCardPosition()
        {
            if (dummyCard == null) return;
            if (fpModeHud)
            {
                dummyCard.style.left = StyleKeyword.Auto;
                dummyCard.style.right = 14f;
                dummyCard.style.top = 72f;
            }
            else
            {
                float targetLeft = shownDrawerOpen || (menuRoot != null && menuRoot.ClassListContains("expanded")) ? 342f : 16f;
                dummyCard.style.right = StyleKeyword.Auto;
                dummyCard.style.top = 50f;
                dummyCard.style.left = targetLeft;
            }
        }

        public ScoreboardPanel(VisualElement root, GameNet net)
        {
            this.net = net;
            var host = root?.Q("hud-root") ?? root;
            menuRoot = host?.Q("menu");
            var lobbyEl = host?.Q("lobby");
            void AttachLayer(VisualElement el)
            {
                if (host == null) return;
                int idx = lobbyEl != null ? host.IndexOf(lobbyEl) : -1;
                if (idx >= 0) host.Insert(idx, el); else host.Add(el);
            }

            bannerStack = new VisualElement { name = "match-banners", pickingMode = PickingMode.Ignore };
            bannerStack.style.position = Position.Absolute;
            bannerStack.style.top = 124f; bannerStack.style.left = 0f; bannerStack.style.right = 0f;
            bannerStack.style.alignItems = Align.Center; bannerStack.style.display = DisplayStyle.None;
            roundEndCard = CreateBannerCard(out roundEndFrame, HudTheme.Gold, HudTheme.GoldBright, 8f, 22f, 5f);
            roundEndTitle = AddLabel(roundEndCard, "", 15f, HudTheme.Text, bold: true, center: true, spacing: 1.2f);
            buyCard = CreateBannerCard(out _, HudTheme.Gold, HudTheme.GoldBright, 7f, 20f, 5f);
            buyTitle = AddLabel(buyCard, "", 14f, HudTheme.GoldBright, bold: true, center: true, spacing: 1.1f);
            buySubtitle = AddLabel(buyCard, "Лавка, тайник и Святой Грааль открыты", 11f, HudTheme.Muted, center: true);
            buySubtitle.style.marginTop = 2f;
            fightCard = CreateBannerCard(out _, HudTheme.Crimson, HudTheme.GoldBright, 8f, 24f, 0f);
            fightTitle = AddLabel(fightCard, "", 17f, HudTheme.GoldBright, bold: true, center: true, spacing: 1.6f);
            bannerStack.Add(roundEndCard); bannerStack.Add(buyCard); bannerStack.Add(fightCard);
            AttachLayer(bannerStack);

            killFeedRoot = new VisualElement { name = "kill-feed", pickingMode = PickingMode.Ignore };
            killFeedRoot.style.position = Position.Absolute;
            killFeedRoot.style.right = 16f; killFeedRoot.style.top = 132f; killFeedRoot.style.alignItems = Align.FlexEnd;
            AttachLayer(killFeedRoot);

            dummyCard = new VisualElement { name = "dummy-dps-card", pickingMode = PickingMode.Ignore };
            dummyCard.style.position = Position.Absolute;
            dummyCard.style.left = 18f; dummyCard.style.top = 50f; dummyCard.style.width = 166f;
            Pad(dummyCard, 8f, 11f); dummyCard.style.display = DisplayStyle.None;
            ChamferFrame.Attach(dummyCard, cut: 8f, border: HudTheme.GoldLine, accent: HudTheme.Gold, shadow: 4f, sheen: 0.06f);
            AddLabel(dummyCard, "МАНЕКЕН", 10f, HudTheme.Gold, bold: true, spacing: 1.2f).style.marginBottom = 4f;
            dummyHits = AddLabel(dummyCard, "Серия: 0 уд.", 11f, HudTheme.Text, bold: true);
            dummyDamage = AddLabel(dummyCard, "Урон: 0", 11f, HudTheme.Text);
            dummyLast = AddLabel(dummyCard, "Посл.: 0", 11f, HudTheme.Muted);
            dummyDps = AddLabel(dummyCard, "DPS: 0", 12f, HudTheme.GoldBright, bold: true);
            dummyDps.style.marginTop = 2f;
            AttachLayer(dummyCard);

            pauseBackdrop = FullScreenBackdrop("pause-overlay", new Color(0.03f, 0.04f, 0.07f, 0.38f));
            var pauseCard = new VisualElement { pickingMode = PickingMode.Position };
            pauseCard.style.minWidth = 340f; pauseCard.style.alignItems = Align.Center; Pad(pauseCard, 18f, 26f);
            ChamferFrame.Attach(pauseCard, cut: 11f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 8f, sheen: 0.08f);
            AddLabel(pauseCard, "ПАУЗА МАТЧА", 20f, HudTheme.GoldBright, bold: true, center: true, spacing: 1.8f);
            pauseSubtitle = AddLabel(pauseCard, "Игра приостановлена", 13f, HudTheme.Text, center: true);
            pauseSubtitle.style.marginTop = 4f;
            pauseHint = AddLabel(pauseCard, "", 11f, HudTheme.Muted, center: true);
            pauseHint.style.marginTop = 2f; pauseHint.style.marginBottom = 12f;
            var resumeBtn = ActionBtn("ПРОДОЛЖИТЬ", true, () => { if (this.net != null) this.net.RequestTogglePause(); });
            resumeBtn.style.minWidth = 168f; resumeBtn.style.height = 36f;
            pauseCard.Add(resumeBtn); pauseBackdrop.Add(pauseCard);
            AttachLayer(pauseBackdrop);

            scoreboardBackdrop = FullScreenBackdrop("scoreboard-overlay", new Color(0.03f, 0.04f, 0.07f, 0.58f));
            var window = new VisualElement { pickingMode = PickingMode.Ignore };
            window.style.width = 1040f; Pad(window, 15f, 18f);
            ChamferFrame.Attach(window, cut: 12f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 10f, sheen: 0.07f);
            var headerRow = Row();
            headerRow.style.justifyContent = Justify.SpaceBetween; headerRow.style.marginBottom = 10f;
            scoreboardTitle = AddLabel(headerRow, "ТАБЛИЦА СЧЁТА · РАУНД 1 · 0 : 0", 15f, HudTheme.GoldBright, bold: true, spacing: 1.2f);
            var closeBtn = ActionBtn("✕", false, () => Close());
            closeBtn.style.width = 26f; closeBtn.style.height = 24f; closeBtn.style.paddingLeft = closeBtn.style.paddingRight = 0f;
            headerRow.Add(closeBtn); window.Add(headerRow);
            window.Add(BuildTeamSection("КОМАНДА СИНИХ", HudTheme.Mana, out team0ScoreLabel, out team0RowsHost));
            var spacer = new VisualElement { pickingMode = PickingMode.Ignore }; spacer.style.height = 10f; window.Add(spacer);
            window.Add(BuildTeamSection("КОМАНДА КРАСНЫХ", HudTheme.Crimson, out team1ScoreLabel, out team1RowsHost));
            scoreboardBackdrop.Add(window);
            var settingsEl = host?.Q("settings-overlay");
            int settingsIdx = host != null && settingsEl != null ? host.IndexOf(settingsEl) : -1;
            if (host != null)
            {
                if (settingsIdx >= 0) host.Insert(settingsIdx, scoreboardBackdrop);
                else host.Add(scoreboardBackdrop);
            }
            AttachVictoryActions(root);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else { pinnedOpen = true; holdOpen = false; holdStartUnscaled = -1f; }
        }

        public bool Close()
        {
            if (!IsOpen) return false;
            pinnedOpen = holdOpen = false; holdStartUnscaled = -1f;
            scoreboardBackdrop.style.display = DisplayStyle.None;
            return true;
        }

        public void AttachVictoryActions(VisualElement root)
        {
            var victoryCard = root?.Q("match-victory")?.Q(className: "victory-card");
            if (victoryCard == null) return;
            var existing = victoryCard.Q("victory-host-actions");
            if (existing != null) { victoryHostActions = existing; return; }
            var row = new VisualElement { name = "victory-host-actions" };
            row.style.flexDirection = FlexDirection.Row; row.style.justifyContent = Justify.Center;
            row.style.width = Length.Percent(100f); row.style.marginBottom = 8f;
            var rematchBtn = ActionBtn("РЕВАНШ", true, () => { if (net != null) net.RequestRematch(); });
            rematchBtn.style.flexGrow = 1f; rematchBtn.style.marginRight = 8f;
            var draftBtn = ActionBtn("НОВЫЙ ДРАФТ", false, () => { if (net != null) net.RequestReturnToDraft(); });
            draftBtn.style.flexGrow = 1f; draftBtn.style.height = 42f;
            victoryDraftButton = draftBtn;
            row.Add(rematchBtn); row.Add(draftBtn);
            var lobbyBtn = victoryCard.Q<Button>("victory-lobby");
            victoryCard.Insert(lobbyBtn != null ? victoryCard.IndexOf(lobbyBtn) : victoryCard.childCount, row);
            victoryHostActions = row;
        }

        public void Update(Simulation world, Simulation remote, Unit own, Keyboard kb, Mouse mouse, bool lobbyBlocking, out bool consumedWheel, Unit commandHero = null)
        {
            activeSenderHero = commandHero ?? own;
            consumedWheel = false;
            float dt = Time.unscaledDeltaTime;

            if (victoryHostActions != null)
            {
                bool hosting = net != null && net.IsHostAuthority;
                SetDisplay(victoryHostActions, hosting ? DisplayStyle.Flex : DisplayStyle.None);
                SetDisplay(victoryDraftButton, hosting && !net.IsSoloSandbox ? DisplayStyle.Flex : DisplayStyle.None);
            }

            if (world == null)
            {
                ResetTracking();
                Close();
                SetDisplay(bannerStack, DisplayStyle.None);
                SetDisplay(pauseBackdrop, DisplayStyle.None);
                SetDisplay(dummyCard, DisplayStyle.None);
                return;
            }

            if (!lobbyBlocking)
            {
                var settings = GameSettings.Current;
                if (!suppressWorldChrome)
                {
                    var pauseBind = settings.GetActionBind(ActionBinding.PauseMatch);
                    if (pauseBind.WasPressedThisFrame(kb, mouse))
                    {
                        if (pauseBind.UsesWheel) consumedWheel = true;
                        GameAudioManager.PlayUiClick();
                        if (net != null) net.RequestTogglePause();
                    }
                }

                if (kb == null && mouse == null)
                {
                    holdOpen = false;
                    holdStartUnscaled = -1f;
                }
                else
                {
                    var scoreBind = settings.GetActionBind(ActionBinding.Scoreboard);
                    if (scoreBind.WasPressedThisFrame(kb, mouse))
                    {
                        if (scoreBind.UsesWheel) { consumedWheel = true; pinnedOpen = !pinnedOpen; holdOpen = false; }
                        else if (pinnedOpen) { pinnedOpen = holdOpen = false; holdStartUnscaled = -1f; }
                        else { holdOpen = true; holdStartUnscaled = Time.unscaledTime; }
                    }
                    else if (holdOpen && (scoreBind.BaseWasReleasedThisFrame(kb, mouse) || !scoreBind.IsHeld(kb, mouse)))
                    {
                        bool quickTap = holdStartUnscaled >= 0f && Time.unscaledTime - holdStartUnscaled < TapThresholdSeconds;
                        holdOpen = false;
                        holdStartUnscaled = -1f;
                        if (quickTap) pinnedOpen = true;
                    }
                }
            }
            else if (IsOpen) Close();

            bool roundsEnabled = world.Rounds.Enabled;
            int curMatchSeq = roundsEnabled ? world.Rounds.FreshMatchSeq : -1;
            bool isRound1Buy = roundsEnabled && world.Rounds.RoundNumber == 1 && world.Rounds.InBuyPhase;
            bool freshMatchReset = (isRound1Buy && !wasFogRound1Buy) || (prevFogMatchSeq >= 0 && curMatchSeq != prevFogMatchSeq);
            wasFogRound1Buy = isRound1Buy;
            prevFogMatchSeq = curMatchSeq;
            bool worldOrMatchReset = world != lastFogWorld || freshMatchReset;

            float matchDt = world.IsSimulationPaused ? 0f : dt;
            bool hideWorldChrome = lobbyBlocking || suppressWorldChrome;
            UpdateBanners(world, matchDt, hideWorldChrome);
            UpdateKillFeed(world, remote, own, matchDt, hideWorldChrome || minimalHud, worldOrMatchReset);
            UpdatePauseOverlay(world, hideWorldChrome);
            UpdateDummyCard(world, hideWorldChrome || minimalHud);
            UpdateFogCacheAndScoreboard(world, remote, own, worldOrMatchReset);
        }

        void ResetTracking()
        {
            trackedRound = -1;
            trackedEventSkipSeq = -1;
            trackedBuyPhase = trackedMatchEnded = wasFogRound1Buy = false;
            prevFogMatchSeq = -1;
            lastFogWorld = null;
            roundEndTimer = fightTimer = 0f;
            lastEventWorldTick = lastFogWorldTick = lastSampledFogTick = -1;
            seenWorldEvents.Clear(); seenRemoteEvents.Clear();
            fogCache.Clear(); killFeedRoot.Clear(); killRows.Clear();
        }

        void UpdateBanners(Simulation world, float dt, bool lobbyBlocking)
        {
            if (roundEndTimer > 0f) roundEndTimer = Mathf.Max(0f, roundEndTimer - dt);
            if (fightTimer > 0f) fightTimer = Mathf.Max(0f, fightTimer - dt);

            var rounds = world.Rounds;
            if (!rounds.Enabled)
            {
                trackedRound = -1; trackedEventSkipSeq = -1; trackedBuyPhase = trackedDuelIntro = trackedMatchEnded = false;
                shownBuyMode = -1;
                roundEndTimer = fightTimer = 0f;
                bannerStack.style.display = DisplayStyle.None;
                return;
            }

            var duel = rounds.Duel;
            bool first = trackedRound < 0;
            if (!first && (rounds.RoundNumber > trackedRound || (!trackedMatchEnded && rounds.MatchEnded))
                && rounds.LastEndReason != RoundEndReason.None && rounds.LastEndReason != RoundEndReason.Forced)
            {
                string msg = FormatRoundEndBanner(rounds.LastRoundWinner, rounds.LastEndReason);
                if (!string.IsNullOrEmpty(msg))
                {
                    roundEndTitle.text = msg;
                    Color accent = rounds.LastEndReason == RoundEndReason.AngraGrailWin
                        ? HudTheme.Crimson
                        : rounds.LastRoundWinner == 0 ? HudTheme.Mana : rounds.LastRoundWinner == 1 ? HudTheme.Crimson : HudTheme.Gold;
                    roundEndFrame?.SetColors(accent, HudTheme.Lighten(accent, 0.35f));
                    roundEndTimer = RoundEndBannerDuration;
                }
            }

            var briefing = rounds.EventBriefing;
            if (trackedEventSkipSeq < 0)
            {
                trackedEventSkipSeq = briefing.SkipSeq;
            }
            else if (briefing.SkipSeq != trackedEventSkipSeq)
            {
                trackedEventSkipSeq = briefing.SkipSeq;
                if (briefing.SkipSeq != 0)
                {
                    string skipMsg = FormatEventSkippedBanner(briefing, rounds.TohnoMansionEvent, out Color skipAccent);
                    if (!string.IsNullOrEmpty(skipMsg))
                    {
                        roundEndTitle.text = skipMsg;
                        roundEndFrame?.SetColors(skipAccent, HudTheme.Lighten(skipAccent, 0.35f));
                        roundEndTimer = RoundEndBannerDuration;
                        GameAudioManager.PlayUiClick();
                    }
                }
            }

            bool inNormalBuy = rounds.InBuyPhase && !duel.IsActive;
            bool inDuelIntro = duel.IsIntro && rounds.Active && !rounds.MatchEnded;
            bool normalBuyEnded = !first && trackedBuyPhase && !rounds.InBuyPhase && !duel.IsActive && rounds.Active && !rounds.MatchEnded;
            bool duelFightStarted = !first && trackedDuelIntro && duel.IsFighting && rounds.Active && !rounds.MatchEnded;
            bool enteredFight = rounds.Active && !rounds.InBuyPhase && !duel.IsPreFight && !rounds.MatchEnded
                && ((first && world.Tick <= 180 && rounds.RoundNumber >= 1) || (!first && rounds.RoundNumber > trackedRound));
            if (duelFightStarted)
            {
                fightTitle.text = duel.IsTriad ? "ТРИУМВИРАТ — БОЙ!" : "ДУЭЛЬ 1×1 — БОЙ!";
                fightTimer = FightBannerDuration;
                GameAudioManager.PlayUiClick();
            }
            else if (normalBuyEnded || enteredFight)
            {
                fightTitle.text = $"РАУНД {Mathf.Max(1, rounds.RoundNumber)} — БОЙ!";
                fightTimer = FightBannerDuration;
                GameAudioManager.PlayUiClick();
            }

            trackedRound = rounds.RoundNumber;
            trackedBuyPhase = rounds.InBuyPhase;
            trackedDuelIntro = inDuelIntro;
            trackedMatchEnded = rounds.MatchEnded;

            bool showNormalBuy = !lobbyBlocking && inNormalBuy && !rounds.MatchEnded;
            bool showDuelIntro = !lobbyBlocking && inDuelIntro;
            bool showBuy = showNormalBuy || showDuelIntro;
            if (showDuelIntro)
            {
                int sec = Mathf.Max(1, Mathf.CeilToInt(duel.IntroRemaining));
                if (shownBuyMode != 2 || rounds.RoundNumber != shownBuyRound || sec != shownBuySec)
                {
                    shownBuyMode = 2; shownBuyRound = rounds.RoundNumber; shownBuySec = sec;
                    buyTitle.text = duel.IsTriad
                        ? $"ТРИУМВИРАТ 3 В 1 · СТАРТ ЧЕРЕЗ {sec} с"
                        : $"ДУЭЛЬ 1×1 · СТАРТ ЧЕРЕЗ {sec} с";
                    if (buySubtitle != null)
                    {
                        string d0 = DuelHeroShortName(world, duel.Duelist0Id);
                        string d1 = DuelHeroShortName(world, duel.Duelist1Id);
                        buySubtitle.text = !string.IsNullOrEmpty(d0) && !string.IsNullOrEmpty(d1)
                            ? (duel.IsTriad
                                ? $"{d0}  VS  {d1} · Голова, Руки и Ноги — готовьтесь!"
                                : $"{d0}  VS  {d1} · Барьер спадёт при старте боя")
                            : "Приготовьтесь к бою — барьер спадёт при старте";
                    }
                }
            }
            else if (showNormalBuy)
            {
                int sec = Mathf.Max(1, Mathf.CeilToInt(rounds.BuyTimeRemaining));
                if (shownBuyMode != 1 || rounds.RoundNumber != shownBuyRound || sec != shownBuySec)
                {
                    shownBuyMode = 1; shownBuyRound = rounds.RoundNumber; shownBuySec = sec;
                    buyTitle.text = $"ФАЗА ЗАКУПКИ · РАУНД {rounds.RoundNumber} · {sec} с";
                    if (buySubtitle != null) buySubtitle.text = "Лавка, тайник и Святой Грааль открыты";
                }
            }

            bool showEnd = !lobbyBlocking && roundEndTimer > 0f;
            bool showFight = !lobbyBlocking && fightTimer > 0f && !showBuy;
            SetDisplay(roundEndCard, showEnd ? DisplayStyle.Flex : DisplayStyle.None);
            SetDisplay(buyCard, showBuy ? DisplayStyle.Flex : DisplayStyle.None);
            SetDisplay(fightCard, showFight ? DisplayStyle.Flex : DisplayStyle.None);
            SetDisplay(bannerStack, (showEnd || showBuy || showFight) ? DisplayStyle.Flex : DisplayStyle.None);
        }

        static string DuelHeroShortName(Simulation world, int unitId)
        {
            if (world == null || unitId < 0) return null;
            var u = world.GetUnit(unitId);
            if (u == null) return null;
            var vis = HeroVisual.For(u.Loadout);
            return (vis.ShortName ?? vis.Name ?? u.Loadout ?? "").ToUpperInvariant();
        }

        static string FormatEventSkippedBanner(EventBriefingState briefing, TohnoMansionEventState mansion, out Color accent)
        {
            accent = HudTheme.Gold;
            if (briefing == null || briefing.LastSkippedEventId == RoundEventId.None) return null;
            if (briefing.LastSkippedEventId == RoundEventId.Round10TohnoMansion && briefing.LastSkipMansionOutcome >= 0)
            {
                string pct = mansion != null
                    ? mansion.RolledChancePercent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                    : "0";
                if (briefing.LastSkipMansionOutcome > 0)
                {
                    accent = HudTheme.Crimson;
                    return $"ПОМЕСТЬЕ ТОНО ПРОПУЩЕНО · ШАНС {pct}% → САЦУДЗИНКИ";
                }
                accent = HudTheme.Mana;
                return $"ПОМЕСТЬЕ ТОНО ПРОПУЩЕНО · ШАНС {pct}% → ЧИСТЫЙ НАНАЯ";
            }
            return briefing.LastSkippedEventId switch
            {
                RoundEventId.Round8Duel => "ДУЭЛЬ 1×1 ПРОПУЩЕНА ГОЛОСОВАНИЕМ · ОБЫЧНЫЙ РАУНД",
                RoundEventId.Round16TriadDuel => "ТРИУМВИРАТ 3 В 1 ПРОПУЩЕН ГОЛОСОВАНИЕМ · ОБЫЧНЫЙ РАУНД",
                RoundEventId.Round12Pepsiman => "ЗАБЕГ ПЕПСИМЕНОВ ПРОПУЩЕН ГОЛОСОВАНИЕМ · ОБЫЧНЫЙ РАУНД",
                RoundEventId.Round10TohnoMansion => "ПОМЕСТЬЕ ТОНО ПРОПУЩЕНО ГОЛОСОВАНИЕМ · ОБЫЧНЫЙ РАУНД",
                RoundEventId.AngraMainyu => "ПРИЗЫВ АНГРА МАЙНЬЮ ПРОПУЩЕН ГОЛОСОВАНИЕМ · ОБЫЧНЫЙ РАУНД",
                _ => "ИВЕНТ ПРОПУЩЕН ГОЛОСОВАНИЕМ · ОБЫЧНЫЙ РАУНД",
            };
        }

        static string FormatRoundEndBanner(sbyte winner, RoundEndReason reason)
        {
            string team = winner == 0 ? "РАУНД ЗА СИНИМИ" : winner == 1 ? "РАУНД ЗА КРАСНЫМИ" : "РАУНД ЗАВЕРШЁН";
            return reason switch
            {
                RoundEndReason.Elimination => $"{team} · УБИЙСТВО",
                RoundEndReason.ZoneCapture => $"{team} · ЗАХВАТ ЗОНЫ",
                RoundEndReason.TimeoutZone => $"{team} · ПРЕИМУЩЕСТВО В ЗОНЕ",
                RoundEndReason.TimeoutDraw => "НИЧЬЯ · ВРЕМЯ РАУНДА ИСТЕКЛО",
                RoundEndReason.MutualWipeDraw => "НИЧЬЯ · ОБОЮДНОЕ ПОРАЖЕНИЕ",
                RoundEndReason.MansionSurvived => "ПОМЕСТЬЕ ТОНО · ПРОБУЖДЕНИЕ САЦУДЗИНКИ",
                RoundEndReason.MansionDefeat => "ПОМЕСТЬЕ ТОНО · ПЕРЕХОД В ЧИСТОГО НАНАЮ",
                RoundEndReason.AngraGrailWin => "ПОБЕДА АНГРА МАЙНЬЮ · +1 ОСКОЛОК ПОГЛОЩЁННЫМ",
                _ => null,
            };
        }

        void UpdateKillFeed(Simulation world, Simulation remote, Unit own, float dt, bool lobbyBlocking, bool resetKillFeed)
        {
            if (resetKillFeed || (lastEventWorldTick >= 0 && world.Tick < lastEventWorldTick - 30))
            {
                seenWorldEvents.Clear(); seenRemoteEvents.Clear();
                killFeedRoot.Clear(); killRows.Clear();
            }
            lastEventWorldTick = world.Tick;

            ConsumeKillEvents(world, own, seenWorldEvents);
            if (remote != null && remote != world) ConsumeKillEvents(remote, own, seenRemoteEvents);

            for (int i = killRows.Count - 1; i >= 0; i--)
            {
                var row = killRows[i];
                row.Remaining -= dt;
                if (row.Remaining <= 0f) { killFeedRoot.Remove(row.Root); killRows.RemoveAt(i); continue; }
                float alpha = Mathf.Clamp01(row.Remaining / 1.4f);
                if (Mathf.Abs(alpha - row.ShownOpacity) > 0.005f)
                {
                    row.ShownOpacity = alpha;
                    row.Root.style.opacity = alpha;
                }
            }
            SetDisplay(killFeedRoot, (!lobbyBlocking && killRows.Count > 0) ? DisplayStyle.Flex : DisplayStyle.None);
        }

        void ConsumeKillEvents(Simulation sim, Unit own, SeenEventBuffer seen)
        {
            var events = sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (!seen.TryAdd(ev.Id) || sim.Tick - ev.Tick > 120) continue;

                if (ev.Kind == SimEventKind.GoldTransferred || ev.Kind == SimEventKind.ItemTransferred)
                {
                    var sender = sim.GetUnit(ev.UnitId);
                    var recipient = ev.SecondaryId >= 0 ? sim.GetUnit(ev.SecondaryId) : null;
                    if (sender == null || recipient == null) continue;
                    // Team-only privacy: never reveal teammate transfers to enemies.
                    if (own != null && !sim.AreAllies(sender, own)) continue;
                    if (ev.Kind == SimEventKind.GoldTransferred)
                    {
                        AddTransferFeedRow(sender, recipient, goldAmount: ev.AbilityIndex, itemId: ItemId.None, charges: 0, ev.UnitId, ev.Tick, own);
                        if (own != null && (sender.Id == own.Id || recipient.Id == own.Id))
                            GameAudioManager.PlayGoldTransfer();
                    }
                    else
                    {
                        var itemId = (ItemId)(ev.AbilityIndex & 0xFF);
                        int charges = (ev.AbilityIndex >> 8) & 0xFFFF;
                        AddTransferFeedRow(sender, recipient, goldAmount: 0, itemId: itemId, charges: charges, ev.UnitId, ev.Tick, own);
                        if (own != null && (sender.Id == own.Id || recipient.Id == own.Id))
                            GameAudioManager.PlayItemTransfer();
                    }
                    continue;
                }

                bool isFake = ev.Kind == SimEventKind.FakeHeroKilled;
                if (ev.Kind != SimEventKind.HeroKilled && !isFake) continue;

                bool duplicate = false;
                for (int r = 0; r < killRows.Count; r++)
                    if (killRows[r].VictimId == ev.UnitId && Mathf.Abs((float)(ev.Tick - killRows[r].SimTick)) <= 45f) { duplicate = true; break; }
                if (duplicate) continue;

                var victim = sim.GetUnit(ev.UnitId);
                if (victim == null) continue;
                var victimHero = sim.GetHero(victim) ?? victim;
                if (isFake && own != null && sim.AreAllies(own, victimHero)) continue;
                var killerRaw = ev.SecondaryId >= 0 ? sim.GetUnit(ev.SecondaryId) : null;
                var killerHero = killerRaw != null ? (sim.GetHero(killerRaw) ?? killerRaw) : null;
                AddKillFeedRow(killerHero, victimHero, ResolveKillCauseIcon(sim, killerRaw, killerHero, ev.AbilityIndex), ev.UnitId, ev.Tick, own);
            }
        }

        static Texture2D ResolveKillCauseIcon(Simulation sim, Unit killerRaw, Unit killerHero, int abilityIndex)
        {
            if (abilityIndex <= -2) return ItemVisual.IconOf((ItemId)(-abilityIndex - 2));
            if (abilityIndex < 0) return null;
            if (killerRaw != null && abilityIndex < killerRaw.Abilities.Count)
                return AbilityVisual.For(killerRaw.Abilities[abilityIndex])?.IconTexture;
            if (killerHero != null && abilityIndex < killerHero.Abilities.Count)
                return AbilityVisual.For(killerHero.Abilities[abilityIndex])?.IconTexture;
            var master = sim.GetMaster(killerHero);
            return master != null && abilityIndex < master.Abilities.Count
                ? AbilityVisual.For(master.Abilities[abilityIndex])?.IconTexture : null;
        }

        void AddKillFeedRow(Unit killer, Unit victim, Texture2D causeIcon, int victimId, long tick, Unit own)
        {
            while (killRows.Count >= MaxKillRows) { killFeedRoot.Remove(killRows[0].Root); killRows.RemoveAt(0); }
            var row = Row();
            row.usageHints |= UsageHints.DynamicColor;
            Pad(row, 4f, 8f);
            row.style.marginBottom = 4f;
            row.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            Border(row, 1f, HudTheme.LineStrong, 4f);
            row.style.borderRightWidth = 3f;
            row.style.borderRightColor = killer != null ? (killer.Team == 0 ? HudTheme.Mana : HudTheme.Crimson) : HudTheme.GoldLine;

            if (killer != null)
            {
                var kv = HeroVisual.For(killer, isOwnerViewer: own != null && killer.Id == own.Id);
                row.Add(MiniPortrait(kv.PortraitTexture, 20f));
                var kLbl = AddLabel(row, kv.ShortName, 11f, TeamTextColor(killer.Team), bold: true);
                kLbl.style.marginLeft = 5f; kLbl.style.marginRight = 6f;
            }
            if (causeIcon != null)
            {
                var icon = MiniPortrait(causeIcon, 18f);
                icon.style.marginRight = 5f; Border(icon, 1f, HudTheme.GoldLine, 3f);
                row.Add(icon);
            }
            AddLabel(row, "▸", 12f, HudTheme.Gold, bold: true).style.marginRight = 6f;
            var vv = HeroVisual.For(victim, isOwnerViewer: own != null && victim.Id == own.Id);
            row.Add(MiniPortrait(vv.PortraitTexture, 20f));
            AddLabel(row, vv.ShortName, 11f, TeamTextColor(victim.Team), bold: true).style.marginLeft = 5f;
            killFeedRoot.Add(row);
            killRows.Add(new KillFeedRow { Root = row, VictimId = victimId, SimTick = tick, Remaining = KillRowDuration });
        }

        void AddTransferFeedRow(Unit sender, Unit recipient, int goldAmount, ItemId itemId, int charges, int senderId, long tick, Unit own)
        {
            while (killRows.Count >= MaxKillRows) { killFeedRoot.Remove(killRows[0].Root); killRows.RemoveAt(0); }
            var row = Row();
            row.usageHints |= UsageHints.DynamicColor;
            Pad(row, 4f, 8f);
            row.style.marginBottom = 4f;
            row.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            Border(row, 1f, goldAmount > 0 ? HudTheme.GoldLine : HudTheme.LineStrong, 4f);
            row.style.borderRightWidth = 3f;
            row.style.borderRightColor = goldAmount > 0 ? HudTheme.GoldBright : HudTheme.Health;

            var sv = HeroVisual.For(sender, isOwnerViewer: own != null && sender.Id == own.Id);
            row.Add(MiniPortrait(sv.PortraitTexture, 20f));
            var sLbl = AddLabel(row, sv.ShortName, 11f, TeamTextColor(sender.Team), bold: true);
            sLbl.style.marginLeft = 5f; sLbl.style.marginRight = 5f;
            AddLabel(row, "▸", 11f, HudTheme.Gold, bold: true).style.marginRight = 5f;

            if (goldAmount > 0)
            {
                var gLbl = AddLabel(row, $"+{goldAmount:N0} зол.", 11f, HudTheme.GoldBright, bold: true);
                gLbl.style.marginRight = 5f;
            }
            else if (itemId != ItemId.None)
            {
                var tex = ItemVisual.IconOf(itemId);
                if (tex != null)
                {
                    var icon = MiniPortrait(tex, 18f);
                    icon.style.marginRight = 4f; Border(icon, 1f, HudTheme.GoldLine, 3f);
                    row.Add(icon);
                }
                string txt = charges > 1 ? $"{ItemVisual.TitleOf(itemId)} ×{charges}" : ItemVisual.TitleOf(itemId);
                var iLbl = AddLabel(row, txt, 10f, HudTheme.Text, bold: true);
                iLbl.style.marginRight = 5f;
            }

            AddLabel(row, "▸", 11f, HudTheme.Gold, bold: true).style.marginRight = 5f;
            var rv = HeroVisual.For(recipient, isOwnerViewer: own != null && recipient.Id == own.Id);
            row.Add(MiniPortrait(rv.PortraitTexture, 20f));
            AddLabel(row, rv.ShortName, 11f, TeamTextColor(recipient.Team), bold: true).style.marginLeft = 5f;

            killFeedRoot.Add(row);
            killRows.Add(new KillFeedRow { Root = row, VictimId = -1000 - senderId, SimTick = tick, Remaining = KillRowDuration });
        }

        void UpdatePauseOverlay(Simulation world, bool lobbyBlocking)
        {
            bool show = world.Paused && !lobbyBlocking;
            SetDisplay(pauseBackdrop, show ? DisplayStyle.Flex : DisplayStyle.None);
            if (!show) return;
            if (world.PauseTeam != shownPauseTeam)
            {
                shownPauseTeam = world.PauseTeam;
                pauseSubtitle.text = world.PauseTeam == 0 ? "Пауза команды Синих"
                    : world.PauseTeam == 1 ? "Пауза команды Красных" : "Игра приостановлена";
            }
            string keyStr = GameSettings.Current.GetActionBind(ActionBinding.PauseMatch).FormatDisplay();
            if (keyStr != shownPauseKey) { shownPauseKey = keyStr; pauseHint.text = $"Клавиша паузы: {keyStr}"; }
        }

        void UpdateDummyCard(Simulation world, bool lobbyBlocking)
        {
            var d = world.Dummy;
            bool show = d.Enabled && !lobbyBlocking;
            SetDisplay(dummyCard, show ? DisplayStyle.Flex : DisplayStyle.None);
            if (!show) return;
            SyncDummyCardPosition();
            int dmg = Mathf.RoundToInt(d.ComboDamage), last = Mathf.RoundToInt(d.LastHitDamage), dps = Mathf.RoundToInt(d.ComboDps);
            if (d.ComboHits != shownDummyHits) { shownDummyHits = d.ComboHits; dummyHits.text = $"Серия: {d.ComboHits} уд."; }
            if (dmg != shownDummyDmg) { shownDummyDmg = dmg; dummyDamage.text = $"Урон: {dmg:N0}"; }
            if (last != shownDummyLast) { shownDummyLast = last; dummyLast.text = $"Посл.: {last:N0}"; }
            if (dps != shownDummyDps) { shownDummyDps = dps; dummyDps.text = $"DPS: {dps:N0}"; }
        }

        void UpdateFogCacheAndScoreboard(Simulation world, Simulation remote, Unit own, bool resetFog)
        {
            if (resetFog || (lastFogWorldTick >= 0 && world.Tick < lastFogWorldTick - 30))
            {
                fogCache.Clear();
                lastSampledFogTick = -1;
            }
            lastFogWorld = world;
            lastFogWorldTick = world.Tick;
            SetDisplay(scoreboardBackdrop, IsOpen ? DisplayStyle.Flex : DisplayStyle.None);
            if (!IsOpen) return;

            lastSampledFogTick = world.Tick;
            var rounds = world.Rounds;
            int roundNum = Mathf.Max(1, rounds.RoundNumber);
            if (roundNum != shownScoreRound || rounds.Team0Score != shownScore0 || rounds.Team1Score != shownScore1)
            {
                shownScoreRound = roundNum;
                shownScore0 = rounds.Team0Score;
                shownScore1 = rounds.Team1Score;
                scoreboardTitle.text = $"ТАБЛИЦА СЧЁТА · РАУНД {roundNum} · {rounds.Team0Score} : {rounds.Team1Score}";
                team0ScoreLabel.text = rounds.Team0Score.ToString();
                team1ScoreLabel.text = rounds.Team1Score.ToString();
            }

            int ownTeam = own?.Team ?? 0, idx0 = 0, idx1 = 0;
            bool inspectEnemies = own?.CanInspectEnemies == true;
            bool seeEnemyGold = own?.CanSeeEnemyGold == true;
            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (u == null || u.Kind != UnitKind.Hero || string.IsNullOrEmpty(u.Loadout)) continue;
                var unit = HudChrome.ResolveDrawnUnit(world, remote, own, u, out var drawnSim);
                if (unit == null || drawnSim == null) continue;

                if (!fogCache.TryGetValue(unit.Id, out var snap)) fogCache[unit.Id] = snap = new FogSnapshot();
                if (own == null || drawnSim.AreAllies(unit, own) || (!unit.IsHiddenFromMap && drawnSim.IsVisibleTo(unit, own)))
                {
                    for (int s = 0; s < ItemCatalog.MainSlotCount; s++) { snap.Items[s] = unit.Inventory[s].Id; snap.Charges[s] = unit.Inventory[s].Charges; }
                    snap.HasRelic = HasRelic(unit);
                    snap.GrailMask = unit.GrailBoonsMask;
                    snap.HeroPortrait = HeroVisual.For(unit, isOwnerViewer: own != null && unit.Id == own.Id).PortraitTexture;
                }
                var rows = unit.Team == 0 ? team0Rows : team1Rows;
                var host = unit.Team == 0 ? team0RowsHost : team1RowsHost;
                int rowIdx = unit.Team == 0 ? idx0++ : idx1++;
                while (rows.Count <= rowIdx) { var c = CreateScoreRow(); rows.Add(c); host.Add(c.Root); }
                BindScoreRow(rows[rowIdx], drawnSim, unit, snap, own, ownTeam,
                    inspectEnemies && own != null && drawnSim.AreHostile(own, unit),
                    seeEnemyGold && own != null && drawnSim.AreHostile(own, unit));
            }
            for (int i = idx0; i < team0Rows.Count; i++) SetDisplay(team0Rows[i].Root, DisplayStyle.None);
            for (int i = idx1; i < team1Rows.Count; i++) SetDisplay(team1Rows[i].Root, DisplayStyle.None);
        }

        static bool HasRelic(Unit unit)
        {
            var relicId = ItemCatalog.RelicForHero(unit.Loadout);
            return relicId != ItemId.None && unit.HasItem(relicId);
        }

        void BindScoreRow(ScoreRowView row, Simulation sim, Unit unit, FogSnapshot snap, Unit own, int ownTeam, bool inspectItems, bool revealEnemyGold)
        {
            row.BoundUnitId = unit.Id;
            SetDisplay(row.Root, DisplayStyle.Flex);
            bool isOwn = own != null && unit.Id == own.Id, isAlly = own == null || sim.AreAllies(unit, own), dead = !unit.IsAlive;
            bool dc = net != null && net.IsUnitDisconnected(unit.Id);
            sbyte ownState = isOwn ? (sbyte)1 : (sbyte)0;
            sbyte deadState = dead ? (sbyte)1 : (sbyte)0;
            if (row.ShownIsOwn != ownState)
            {
                row.ShownIsOwn = ownState;
                row.Root.style.backgroundColor = isOwn ? new Color(0.16f, 0.14f, 0.08f, 0.85f) : new Color(0.08f, 0.10f, 0.14f, 0.78f);
                row.HeroName.style.color = isOwn ? HudTheme.GoldBright : (dead ? HudTheme.Muted : HudTheme.Text);
            }

            string playerName = net?.GetPlayerNameForUnit(unit.Id) ?? "";
            string mLoadout = sim.GetMaster(unit)?.Loadout ?? "";
            bool heroChanged = row.ShownHeroLoadout != unit.Loadout;
            bool masterChanged = row.ShownMasterLoadout != mLoadout;
            bool playerChanged = row.ShownPlayerName != playerName;
            var heroPortrait = snap?.HeroPortrait ?? HeroVisual.For(unit.Loadout).PortraitTexture;
            if (heroChanged || row.ShownHeroPortrait != heroPortrait)
            {
                row.ShownHeroLoadout = unit.Loadout;
                row.ShownHeroPortrait = heroPortrait;
                row.HeroPortrait.style.backgroundImage = heroPortrait != null ? new StyleBackground(heroPortrait) : StyleKeyword.None;
            }
            if (row.ShownDead != deadState)
            {
                row.ShownDead = deadState;
                row.HeroPortrait.style.opacity = dead ? 0.4f : 1f;
                row.HeroName.style.color = isOwn ? HudTheme.GoldBright : (dead ? HudTheme.Muted : HudTheme.Text);
            }
            sbyte dcState = dc ? (sbyte)2 : dead ? (sbyte)1 : (sbyte)0;
            if (row.ShownDcState != dcState)
            {
                row.ShownDcState = dcState;
                SetDisplay(row.DcTag, dcState != 0 ? DisplayStyle.Flex : DisplayStyle.None);
                if (dcState != 0)
                {
                    row.DcTag.text = dc ? "DC" : "✕";
                    row.DcTag.style.color = dc ? HudTheme.GoldBright : HudTheme.CrimsonSoft;
                }
            }

            if (masterChanged)
            {
                row.ShownMasterLoadout = mLoadout;
                if (!string.IsNullOrEmpty(mLoadout))
                {
                    var mv = HeroVisual.For(mLoadout);
                    SetDisplay(row.MasterPortrait, DisplayStyle.Flex);
                    row.MasterPortrait.style.backgroundImage = mv.PortraitTexture != null ? new StyleBackground(mv.PortraitTexture) : StyleKeyword.None;
                }
                else SetDisplay(row.MasterPortrait, DisplayStyle.None);
            }

            if (heroChanged || masterChanged || playerChanged)
            {
                row.ShownPlayerName = playerName;
                var hv = HeroVisual.For(unit.Loadout);
                string masterShort = !string.IsNullOrEmpty(mLoadout) ? HeroVisual.For(mLoadout).ShortName : null;
                if (!string.IsNullOrEmpty(playerName))
                {
                    row.HeroName.text = playerName;
                    row.MasterName.text = masterShort != null ? $"{hv.ShortName} · {masterShort}" : hv.ShortName;
                }
                else
                {
                    row.HeroName.text = hv.ShortName;
                    row.MasterName.text = masterShort ?? "—";
                }
            }

            if (row.ShownKills != unit.Kills || row.ShownDeaths != unit.Deaths || row.ShownAssists != unit.Assists)
            {
                row.ShownKills = unit.Kills;
                row.ShownDeaths = unit.Deaths;
                row.ShownAssists = unit.Assists;
                row.Kda.text = $"{unit.Kills} / {unit.Deaths} / {unit.Assists}";
            }
            int dmgRound = Mathf.RoundToInt(unit.RoundDamageDealt);
            if (row.ShownDmgRound != dmgRound)
            {
                row.ShownDmgRound = dmgRound;
                row.DmgRound.text = $"{dmgRound:N0}";
            }
            int dmgTotal = Mathf.RoundToInt(unit.TotalDamageDealt);
            if (row.ShownDmgTotal != dmgTotal)
            {
                row.ShownDmgTotal = dmgTotal;
                row.DmgTotal.text = $"{dmgTotal:N0}";
            }
            int zoneTenths = Mathf.RoundToInt(unit.ZoneContestSeconds * 10f);
            if (row.ShownZoneTenths != zoneTenths)
            {
                row.ShownZoneTenths = zoneTenths;
                row.ZoneTime.text = MatchPodiumOverlay.FormatZoneDuration(unit.ZoneContestSeconds);
            }
            bool showGold = isAlly || revealEnemyGold;
            int goldVal = showGold ? unit.Gold : -1;
            if (row.ShownGold != goldVal || row.ShownGoldAlly != showGold)
            {
                row.ShownGold = goldVal;
                row.ShownGoldAlly = showGold;
                row.Gold.text = showGold ? $"{unit.Gold:N0}" : "—";
                row.Gold.style.color = showGold ? HudTheme.Gold : HudTheme.Muted;
            }

            var sender = activeSenderHero;
            bool canTransferRow = sender != null && sim.AreAllies(unit, sender) && unit.Id != sender.Id
                && !(sim.Rounds.Enabled && sim.Rounds.MatchEnded);
            int senderGold = canTransferRow ? sender.Gold : -1;
            bool recipientFull = unit.Gold >= Simulation.MaxHeroGold;
            int transferSig = (canTransferRow ? 1 : 0) | ((recipientFull ? 1 : 0) << 1) | (senderGold << 2);
            if (row.ShownTransferSig != transferSig)
            {
                row.ShownTransferSig = transferSig;
                SetDisplay(row.TransferDash, canTransferRow ? DisplayStyle.None : DisplayStyle.Flex);
                for (int t = 0; t < row.TransferBtns.Length; t++)
                {
                    var btn = row.TransferBtns[t];
                    SetDisplay(btn, canTransferRow ? DisplayStyle.Flex : DisplayStyle.None);
                    if (!canTransferRow) continue;
                    int req = ScoreTransferAmounts[t] < 0 ? 1 : ScoreTransferAmounts[t];
                    bool avail = !recipientFull && senderGold >= req;
                    btn.SetEnabled(avail);
                    btn.style.opacity = avail ? 1f : 0.36f;
                }
            }

            // Read privileged inventory directly so losing the passive restores the ordinary sight cache.
            bool init = row.ItemsInitialized;
            var inventoryEffect = HudPerception.InventoryEffect(own, unit);
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
            {
                var item = inspectItems || inventoryEffect != null ? unit.Inventory[s] : default;
                var id = inventoryEffect != null ? ItemId.None : inspectItems ? item.Id : snap.Items[s];
                ushort charges = inventoryEffect != null ? HudPerception.ItemCount(sim, inventoryEffect, s, item)
                    : inspectItems ? item.Charges : snap.Charges[s];
                if (!init || row.ShownItemIds[s] != id)
                {
                    row.ShownItemIds[s] = id;
                    var tex = ItemVisual.IconOf(id);
                    var slotEl = row.ItemIcons[s];
                    slotEl.style.backgroundImage = tex != null ? new StyleBackground(tex) : StyleKeyword.None;
                    BorderColor(slotEl, id != ItemId.None ? HudTheme.GoldLine : HudTheme.Line);
                }
                if (!init || row.ShownItemCharges[s] != charges)
                {
                    row.ShownItemCharges[s] = charges;
                    var chLbl = row.ItemCharges[s];
                    SetDisplay(chLbl, charges > 0 ? DisplayStyle.Flex : DisplayStyle.None);
                    if (charges > 0) chLbl.text = charges.ToString();
                }
                int seconds = inspectItems && inventoryEffect == null
                    ? Mathf.CeilToInt(ItemVisual.DisplayedCooldown(unit, in item, out _)) : 0;
                if (row.ShownItemSeconds[s] != seconds)
                {
                    row.ShownItemSeconds[s] = seconds;
                    var timer = row.ItemCooldowns[s];
                    SetDisplay(timer, seconds > 0 ? DisplayStyle.Flex : DisplayStyle.None);
                    if (seconds > 0) timer.text = seconds.ToString();
                }
            }
            row.ItemsInitialized = true;

            bool hasRelic = inspectItems ? HasRelic(unit) : snap.HasRelic;
            sbyte relicState = hasRelic ? (sbyte)1 : (sbyte)0;
            if (row.ShownHasRelic != relicState)
            {
                row.ShownHasRelic = relicState;
                row.RelicBadge.style.color = hasRelic ? HudTheme.GoldBright : HudTheme.LineStrong;
                BorderColor(row.RelicBadge, hasRelic ? HudTheme.Gold : HudTheme.Line);
            }
            if (row.ShownGrailMask != snap.GrailMask)
            {
                row.ShownGrailMask = snap.GrailMask;
                for (int b = 0; b < RoundState.GrailBoonCount; b++)
                {
                    bool lit = (snap.GrailMask & (1 << b)) != 0;
                    row.BoonPips[b].style.backgroundColor = lit ? HudTheme.Gold : HudTheme.SlotEmpty;
                    BorderColor(row.BoonPips[b], lit ? HudTheme.GoldBright : HudTheme.LineStrong);
                }
            }
        }

        static VisualElement BuildTeamSection(string title, Color teamAccent, out Label scoreLabel, out VisualElement rowsHost)
        {
            var section = new VisualElement { pickingMode = PickingMode.Ignore };
            var titleBar = Row();
            titleBar.style.marginBottom = 2f;
            AddLabel(titleBar, title, 12f, HudTheme.Lighten(teamAccent, 0.35f), bold: true).style.marginRight = 8f;
            scoreLabel = AddLabel(titleBar, "0", 13f, HudTheme.GoldBright, bold: true);
            section.Add(titleBar);

            var head = Row();
            Pad(head, 0f, 6f);
            head.style.paddingBottom = 4f; head.style.marginBottom = 4f;
            head.style.borderBottomWidth = 1f; head.style.borderBottomColor = teamAccent;
            AddColHeader(head, "Игрок / Герой", 220f, false);
            AddColHeader(head, "У / С / П", 78f, true);
            AddColHeader(head, "Урон (раунд)", 86f, true);
            AddColHeader(head, "Урон (всего)", 88f, true);
            AddColHeader(head, "Зона", 68f, true);
            AddColHeader(head, "Золото", 72f, true);
            AddColHeader(head, "Передать", 142f, true);
            AddColHeader(head, "Предметы и Грааль", 216f, false);
            section.Add(head);
            rowsHost = new VisualElement { pickingMode = PickingMode.Ignore };
            section.Add(rowsHost);
            return section;
        }

        ScoreRowView CreateScoreRow()
        {
            var v = new ScoreRowView();
            var r = Row();
            r.style.height = 40f; Pad(r, 0f, 6f); r.style.marginBottom = 3f; Radius(r, 4f);
            v.Root = r;

            var identity = Row();
            identity.style.width = 220f;
            v.HeroPortrait = MiniPortrait(null, 30f); v.HeroPortrait.style.flexShrink = 0f;
            v.DcTag = AddLabel(v.HeroPortrait, "", 9f, HudTheme.GoldBright, bold: true, center: true);
            v.DcTag.style.position = Position.Absolute; v.DcTag.StretchToParentSize();
            v.DcTag.style.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.72f); v.DcTag.style.display = DisplayStyle.None;
            v.MasterPortrait = MiniPortrait(null, 20f); v.MasterPortrait.style.marginLeft = 4f; v.MasterPortrait.style.flexShrink = 0f;
            var names = new VisualElement { pickingMode = PickingMode.Ignore };
            names.style.marginLeft = 7f; names.style.flexGrow = 1f; names.style.flexShrink = 1f;
            names.style.minWidth = 0f; names.style.overflow = Overflow.Hidden;
            v.HeroName = AddLabel(names, "", 12f, HudTheme.Text, bold: true);
            v.HeroName.style.overflow = Overflow.Hidden; v.HeroName.style.textOverflow = TextOverflow.Ellipsis; v.HeroName.style.whiteSpace = WhiteSpace.NoWrap;
            v.MasterName = AddLabel(names, "", 10f, HudTheme.Muted);
            v.MasterName.style.overflow = Overflow.Hidden; v.MasterName.style.textOverflow = TextOverflow.Ellipsis; v.MasterName.style.whiteSpace = WhiteSpace.NoWrap;
            identity.Add(v.HeroPortrait); identity.Add(v.MasterPortrait); identity.Add(names);
            r.Add(identity);

            v.Kda = AddCellLabel(r, 78f, HudTheme.Text, true);
            v.DmgRound = AddCellLabel(r, 86f, HudTheme.Steel, false);
            v.DmgTotal = AddCellLabel(r, 88f, HudTheme.Text, true);
            v.ZoneTime = AddCellLabel(r, 68f, HudTheme.ManaSoft, true);
            v.Gold = AddCellLabel(r, 72f, HudTheme.Gold, true);

            v.TransferCell = Row();
            v.TransferCell.style.width = 142f;
            v.TransferCell.style.justifyContent = Justify.Center;
            v.TransferDash = AddLabel(v.TransferCell, "—", 11f, HudTheme.Muted, center: true);
            for (int t = 0; t < ScoreTransferAmounts.Length; t++)
            {
                int idx = t;
                var btn = new Button(() =>
                {
                    if (v.BoundUnitId < 0 || activeSenderHero == null || net == null) return;
                    int raw = ScoreTransferAmounts[idx];
                    int amt = raw < 0 ? activeSenderHero.Gold : raw;
                    if (amt <= 0 || activeSenderHero.Gold < amt) return;
                    GameAudioManager.PlayUiClick();
                    net.RequestTransferGold(v.BoundUnitId, amt);
                }) { text = ScoreTransferLabels[t] };
                btn.style.height = 22f;
                btn.style.minWidth = 31f;
                btn.style.fontSize = 9f;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.paddingLeft = btn.style.paddingRight = 3f;
                btn.style.paddingTop = btn.style.paddingBottom = 0f;
                btn.style.marginLeft = t == 0 ? 0f : 2f;
                btn.style.marginRight = 0f;
                btn.style.backgroundColor = HudTheme.GoldDark;
                btn.style.color = HudTheme.GoldBright;
                Border(btn, 1f, HudTheme.GoldLine, 3f);
                HudChrome.AllowModifierClicks(btn);
                SetDisplay(btn, DisplayStyle.None);
                v.TransferBtns[t] = btn;
                v.TransferCell.Add(btn);
            }
            r.Add(v.TransferCell);

            var itemsGroup = Row(); itemsGroup.style.flexGrow = 1f;
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
            {
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.style.width = 28f; slot.style.height = 20f; slot.style.marginRight = 3f;
                slot.style.backgroundColor = HudTheme.SlotEmpty; Border(slot, 1f, HudTheme.Line);
                slot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                var ch = AddLabel(slot, "", 8f, HudTheme.Text, bold: true, center: true);
                ch.style.position = Position.Absolute; ch.style.right = 1f; ch.style.bottom = 0f;
                ch.style.backgroundColor = new Color(0.04f, 0.05f, 0.08f, 0.88f);
                ch.style.paddingLeft = ch.style.paddingRight = 2f; ch.style.display = DisplayStyle.None;
                var timer = AddLabel(slot, "", 9f, HudTheme.GoldBright, bold: true, center: true);
                timer.style.position = Position.Absolute;
                timer.style.left = timer.style.top = 0f;
                timer.style.backgroundColor = ch.style.backgroundColor;
                timer.style.paddingLeft = timer.style.paddingRight = 1f;
                timer.style.display = DisplayStyle.None;
                v.ItemCooldowns[s] = timer;
                v.ItemIcons[s] = slot; v.ItemCharges[s] = ch;
                itemsGroup.Add(slot);
            }
            v.RelicBadge = AddLabel(itemsGroup, "★", 11f, HudTheme.LineStrong, bold: true, center: true);
            v.RelicBadge.style.width = 18f; v.RelicBadge.style.height = 18f;
            v.RelicBadge.style.marginLeft = 3f; v.RelicBadge.style.marginRight = 4f;
            v.RelicBadge.style.backgroundColor = HudTheme.Ink; Border(v.RelicBadge, 1f, HudTheme.Line, 9f);

            var pipGrid = Row(); pipGrid.style.width = 16f; pipGrid.style.flexWrap = Wrap.Wrap;
            for (int b = 0; b < RoundState.GrailBoonCount; b++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.style.width = 6f; pip.style.height = 6f; pip.style.marginRight = 2f; pip.style.marginBottom = 2f;
                Border(pip, 1f, HudTheme.LineStrong);
                v.BoonPips[b] = pip; pipGrid.Add(pip);
            }
            itemsGroup.Add(pipGrid); r.Add(itemsGroup);
            return v;
        }

        static Button ActionBtn(string text, bool primary, Action onClick)
        {
            var btn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = text };
            if (primary) btn.AddToClassList("primary");
            return btn;
        }

        static VisualElement FullScreenBackdrop(string name, Color bg)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.StretchToParentSize();
            el.style.alignItems = Align.Center; el.style.justifyContent = Justify.Center;
            el.style.backgroundColor = bg; el.style.display = DisplayStyle.None;
            return el;
        }

        static VisualElement CreateBannerCard(out ChamferFrame frame, Color border, Color accent, float padY, float padX, float marginB)
        {
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.style.minWidth = 320f; card.style.marginBottom = marginB;
            card.style.alignItems = Align.Center; card.style.display = DisplayStyle.None;
            Pad(card, padY, padX);
            frame = ChamferFrame.Attach(card, cut: 9f, border: border, accent: accent, shadow: 6f, sheen: 0.08f);
            return card;
        }

        static VisualElement Row() => HudChrome.Row();

        static VisualElement MiniPortrait(Texture2D tex, float size)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.width = size; el.style.height = size; el.style.backgroundColor = HudTheme.Slot;
            Border(el, 1f, HudTheme.LineStrong, 3f);
            el.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
            return el;
        }

        static void Pad(VisualElement el, float v, float h) => HudChrome.Pad(el, v, h);
        static void Border(VisualElement el, float w, Color c, float r = 0f) => HudChrome.Border(el, w, c, r);
        static void BorderColor(VisualElement el, Color c) => HudChrome.BorderColor(el, c);
        static void Radius(VisualElement el, float r) => HudChrome.Radius(el, r);
        static void AddColHeader(VisualElement p, string t, float w, bool c) => AddLabel(p, t, 10f, HudTheme.Muted, bold: true, center: c).style.width = w;
        static Label AddCellLabel(VisualElement p, float w, Color col, bool b) { var l = AddLabel(p, "", 12f, col, bold: b, center: true); l.style.width = w; return l; }
        static Label AddLabel(VisualElement parent, string text, float size, Color color, bool bold = false, bool center = false, float spacing = 0f) =>
            HudChrome.AddLabel(parent, text, size, color, bold, center, spacing);

        static Color TeamTextColor(int team) => team == 0 ? HudTheme.ManaSoft : HudTheme.CrimsonSoft;
    }
}
