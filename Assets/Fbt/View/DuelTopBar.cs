using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Top duel header styled after fate-standalone HudTop: team alive counts, compact hero portrait
    /// cards with HP strips, ally gold readouts and circular combo readiness pips, competitive fog
    /// protection on invisible enemies, match scores, and solo-training click-to-control.
    /// </summary>
    public sealed class DuelTopBar
    {
        sealed class Card
        {
            public int UnitId;
            public VisualElement Root, Holder, Art, Fallback, HpFill, UltPip, BountyPoster, BountyHoles;
            public Label Overlay, GoldLabel, BountyPickMark;
            public string ShownLoadout;
            public Texture2D ShownArt;
            public float LastVisibleHp = 1f;
            public float ShownHp = -1f;
            public int ShownGold = -1;
            public bool InAllies;
            public int UltState = -1;
            public bool ShownDisconnected;
            public string ShownOverlay;
            public long LastVisTick = -1;
            public int LastOwnTeam = -1;
            public int LastOwnUnitId = -1;
            public bool LastFogged;
            public bool LastHideOutOfSightAllies;
            public bool ShroudAlly;
            public bool ShownShroudAlly;
            public int ShownTeamPalette = -1;
            public int ShownPaletteVersion = -1;
            public HudVisualStyle ShownUiStyle = (HudVisualStyle)255;
            public bool CanPickBounty;
            public bool CanCastTopBarBook;
            public bool ShownTopBarBookTip;
            public bool ShownDeadSpectateTip;
            public bool ShownBountyMarked;
            public bool ShownBountyClaimed;
            public bool ShownBountyGold;
        }

        static Texture2D bountyPosterTex;
        static Texture2D bountyHolesTex;
        static bool bountyTexturesLoaded;

        static readonly int[] QuickGoldAmounts = { 100, 500, 1000, -1 };
        static readonly string[] QuickGoldLabels = { "+100", "+500", "+1К", "ВСЁ" };

        readonly GameNet net;
        readonly PlayerInput playerInput;
        readonly VisualElement hudRoot;
        readonly DuelHeaderChrome headerChrome;
        readonly VisualElement teamInfoAlly, teamInfoEnemy, alliesContainer, enemiesContainer, bountyPickBanner;
        readonly Label scoreAlly, scoreEnemy, aliveAlly, aliveEnemy, bountyPickText;
        bool shownHideHeroesWings;
        readonly struct BountyMarkInfo
        {
            public readonly bool Claimed;
            public readonly int Gold;
            public BountyMarkInfo(bool claimed, int gold) { Claimed = claimed; Gold = gold; }
        }

        readonly List<Card> cards = new List<Card>();
        readonly Dictionary<int, BountyMarkInfo> bountyMarksByTarget = new Dictionary<int, BountyMarkInfo>(4);
        readonly VisualElement goldPopover;
        readonly Label goldPopoverTitle, goldPopoverMeta;
        readonly Button[] goldPopoverBtns = new Button[4];
        readonly VisualElement angraBanner, angraBarFill;
        readonly Label angraBannerTitle, angraBannerPhase, angraBannerValue;
        int shownAngraMode = -1; // 0 = hidden, 1 = sakura stage pill, 2 = boss HP bar
        int shownAngraSig = int.MinValue;
        float shownAngraFill = -1f;
        int goldPopoverUnitId = -1;
        Card goldPopoverAnchor;
        int goldPopoverOpenedFrame = -1;
        int shownPopoverSig = int.MinValue;
        int dropHighlightUnitId = -1;
        bool dropHighlightValid;
        int hoveredUnitId = -1;
        Simulation lastWorld;
        Unit lastSenderHero;
        int shownLeftTeam = -1;
        int shownAllyScore = -1, shownEnemyScore = -1;
        int shownAllyAlive = -1, shownEnemyAlive = -1;
        int prevMatchSeq = -1;
        int lastRoundNumber = -1;
        string shownBountyBannerText;
        bool shownBountyBannerExisting, shownBountyBannerBuyPhase;
        int shownBountyBannerSec = int.MinValue;

        static void EnsureBountyTextures()
        {
            if (bountyTexturesLoaded) return;
            bountyTexturesLoaded = true;
            bountyPosterTex = Resources.Load<Texture2D>("Hud/BillyWanted/wanted_poster");
            bountyHolesTex = Resources.Load<Texture2D>("Hud/BillyWanted/wanted_holes");
        }

        public DuelTopBar(VisualElement root, GameNet net, PlayerInput playerInput = null)
        {
            this.net = net;
            this.playerInput = playerInput;
            hudRoot = root?.Q("hud-root") ?? root;
            headerChrome = root?.Q<DuelHeaderChrome>();
            teamInfoAlly = root.Q("team-info-ally");
            teamInfoEnemy = root.Q("team-info-enemy");
            alliesContainer = root.Q("top-allies");
            enemiesContainer = root.Q("top-enemies");
            scoreAlly = root.Q<Label>("score-ally");
            scoreEnemy = root.Q<Label>("score-enemy");
            aliveAlly = root.Q<Label>("alive-ally");
            aliveEnemy = root.Q<Label>("alive-enemy");
            bountyPickBanner = root.Q("bounty-pick-banner");
            bountyPickText = root.Q<Label>("bounty-pick-text");

            goldPopover = BuildAllyGoldPopover(out goldPopoverTitle, out goldPopoverMeta, goldPopoverBtns);
            angraBanner = BuildAngraBanner(out angraBannerTitle, out angraBannerPhase, out angraBannerValue, out angraBarFill);
            if (hudRoot != null)
            {
                var lobbyEl = hudRoot.Q("lobby");
                int idx = lobbyEl != null ? hudRoot.IndexOf(lobbyEl) : hudRoot.childCount;
                if (angraBanner != null) hudRoot.Insert(idx, angraBanner);
                if (goldPopover != null) hudRoot.Insert(idx, goldPopover);
            }
        }

        internal bool HasOpenPopover => goldPopoverUnitId >= 0;
        internal int HoveredUnitId => hoveredUnitId;

        internal bool ClosePopover()
        {
            bool wasOpen = goldPopoverUnitId >= 0;
            goldPopoverUnitId = -1;
            goldPopoverAnchor = null;
            shownPopoverSig = int.MinValue;
            HudChrome.SetDisplay(goldPopover, DisplayStyle.None);
            return wasOpen;
        }

        internal int FindAllyUnitAt(Vector2 panelPos, Unit senderHero)
        {
            if (senderHero == null || lastWorld == null) return -1;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                if (c.Root.resolvedStyle.display == DisplayStyle.None || c.UnitId == senderHero.Id) continue;
                var u = lastWorld.GetUnit(c.UnitId);
                if (u == null || u.Kind != UnitKind.Hero || u.Team != senderHero.Team) continue;
                if (c.Root.worldBound.Contains(panelPos)) return c.UnitId;
            }
            return -1;
        }

        internal void SetItemDropHighlight(int unitId, bool valid)
        {
            if (dropHighlightUnitId == unitId && dropHighlightValid == valid) return;
            dropHighlightUnitId = unitId;
            dropHighlightValid = valid;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                bool match = unitId >= 0 && c.UnitId == unitId;
                HudChrome.SetClass(c.Root, "item-drop-valid", match && valid);
                HudChrome.SetClass(c.Root, "item-drop-invalid", match && !valid);
            }
        }

        public void Update(Simulation world, Simulation remote, Unit own, Unit commandHero = null)
        {
            lastWorld = world;
            lastSenderHero = commandHero ?? own;
            if (alliesContainer == null || enemiesContainer == null) return;

            bool hideHeroesWings = world != null && world.Rounds.TohnoMansionEvent.Active;
            if (hideHeroesWings != shownHideHeroesWings)
            {
                shownHideHeroesWings = hideHeroesWings;
                var wingDisp = hideHeroesWings ? DisplayStyle.None : DisplayStyle.Flex;
                HudChrome.SetDisplay(teamInfoAlly, wingDisp);
                HudChrome.SetDisplay(teamInfoEnemy, wingDisp);
                HudChrome.SetDisplay(alliesContainer, wingDisp);
                HudChrome.SetDisplay(enemiesContainer, wingDisp);
                HudChrome.SetDisplay(scoreAlly, wingDisp);
                HudChrome.SetDisplay(scoreEnemy, wingDisp);
                headerChrome?.SetHideWings(hideHeroesWings);
            }
            if (hideHeroesWings)
            {
                ClosePopover();
                hoveredUnitId = -1;
                HudChrome.SetDisplay(bountyPickBanner, DisplayStyle.None);
                HudChrome.SetDisplay(angraBanner, DisplayStyle.None);
                shownAngraMode = 0;
                return;
            }

            var units = world?.Units;
            int count = units != null ? units.Count : 0;

            int ownTeam = own != null ? own.Team : -1;
            int leftTeam = ownTeam >= 0 ? ownTeam : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            if (shownLeftTeam != leftTeam)
            {
                shownLeftTeam = leftTeam;
                bool leftIsRed = leftTeam == 1;
                headerChrome?.SetLeftTeam(leftTeam);
                HudChrome.SetClass(scoreAlly, "team-blue", !leftIsRed);
                HudChrome.SetClass(scoreAlly, "team-red", leftIsRed);
                HudChrome.SetClass(scoreEnemy, "team-blue", leftIsRed);
                HudChrome.SetClass(scoreEnemy, "team-red", !leftIsRed);
            }
            int allyAliveCount = 0, enemyAliveCount = 0;
            bool canSelect = net != null && net.CanCommandForeignUnits;
            bool roundsEnabled = world != null && world.Rounds.Enabled;
            int curMatchSeq = roundsEnabled ? world.Rounds.FreshMatchSeq : -1;
            int curRoundNumber = roundsEnabled ? world.Rounds.RoundNumber : -1;
            bool isRound1Buy = roundsEnabled && curRoundNumber == 1 && world.Rounds.InBuyPhase;
            bool roundChanged = roundsEnabled && lastRoundNumber >= 0 && curRoundNumber != lastRoundNumber;
            bool freshMatchReset = isRound1Buy || roundChanged || (prevMatchSeq >= 0 && curMatchSeq != prevMatchSeq);
            prevMatchSeq = curMatchSeq;
            lastRoundNumber = curRoundNumber;

            var ownBounty = FindBountyAbility(own);
            var topBarBook = FindTopBarBookAbility(world, lastSenderHero);
            bool inspectEnemies = own?.CanInspectEnemies == true;
            bool seeEnemyGold = own?.CanSeeEnemyGold == true;
            bool ownPickOpen = ownBounty != null && ownBounty.IsBountyPickOpen;
            UpdateBountyPickBanner(world, ownBounty, ownPickOpen);
            UpdateAngraBanner(world, ownPickOpen);
            CollectBountyMarks(world, remote, own);

            int heroCardIdx = 0;
            for (int u = 0; u < count; u++)
            {
                var predicted = units[u];
                if (predicted == null || predicted.Kind != UnitKind.Hero || string.IsNullOrEmpty(predicted.Loadout))
                    continue;

                bool isOwn = own != null && predicted.Id == own.Id;
                var unit = HudChrome.ResolveDrawnUnit(world, remote, own, predicted, out var drawnSim);
                if (unit == null || drawnSim == null)
                    continue;

                if (heroCardIdx >= cards.Count)
                    cards.Add(CreateCard(predicted.Id));
                var card = cards[heroCardIdx++];

                if (card.UnitId != predicted.Id || freshMatchReset || (card.LastVisTick >= 0 && drawnSim.Tick + 30 < card.LastVisTick))
                {
                    if (hoveredUnitId == card.UnitId && card.UnitId != predicted.Id) hoveredUnitId = -1;
                    card.UnitId = predicted.Id;
                    card.ShownLoadout = null;
                    card.ShownArt = null;
                    card.LastVisTick = -1;
                    card.LastHideOutOfSightAllies = false;
                    card.ShroudAlly = false;
                    card.LastVisibleHp = 1f;
                }
                HudChrome.SetDisplay(card.Root, DisplayStyle.Flex);

                bool isLeftSide = unit.Team == leftTeam;
                bool isFriendly = own == null || drawnSim.AreAllies(unit, own);
                bool fakeDead = !isFriendly && unit.IsAlive && unit.AppearsDeadToEnemies
                    && (own == null || !drawnSim.HasTrueSightFor(unit, own));
                bool dead = !unit.IsAlive || fakeDead;
                if (isLeftSide && !dead) allyAliveCount++;
                else if (!isLeftSide && !dead) enemyAliveCount++;

                bool disconnected = !dead && net != null && net.IsUnitDisconnected(unit.Id);
                bool hideOutOfSightAllies = own != null && drawnSim.HidesOutOfSightAllies(own);
                bool fogged = false;
                if ((!isFriendly || (hideOutOfSightAllies && !isOwn)) && !dead)
                {
                    if (unit.IsHiddenFromMap)
                    {
                        fogged = true;
                    }
                    else if (own != null)
                    {
                        if (drawnSim.Tick == card.LastVisTick
                            && card.LastOwnTeam == own.Team
                            && card.LastOwnUnitId == own.Id
                            && card.LastHideOutOfSightAllies == hideOutOfSightAllies)
                        {
                            fogged = card.LastFogged;
                        }
                        else
                        {
                            fogged = !drawnSim.IsVisibleTo(unit, own);
                            card.LastVisTick = drawnSim.Tick;
                            card.LastOwnTeam = own.Team;
                            card.LastOwnUnitId = own.Id;
                            card.LastHideOutOfSightAllies = hideOutOfSightAllies;
                            card.LastFogged = fogged;
                        }
                    }
                }
                bool shroudFfa = !isOwn && own != null && drawnSim.IsFreeForAll && fogged && !dead;
                bool shroudAlly = (isFriendly && !isOwn && hideOutOfSightAllies && fogged && !dead) || shroudFfa;
                card.ShroudAlly = shroudAlly;

                bool canPickBounty = ownPickOpen && own != null && ownBounty.CanPickBountyTarget(world, own, predicted);
                bool canCastBook = topBarBook != null && lastSenderHero != null
                    && topBarBook.CanCastViaTopBarOn(world, lastSenderHero, predicted);
                card.CanPickBounty = canPickBounty;
                card.CanCastTopBarBook = canCastBook;
                bool canRightClickGold = lastSenderHero != null && world.AreAllies(unit, lastSenderHero) && unit.Id != lastSenderHero.Id && !shroudAlly;
                bool canSpectateAlly = own != null && !own.IsAlive && isFriendly && !isOwn && !dead && !shroudAlly && !unit.IsHiddenFromMap;
                var nextPick = (canSelect || playerInput != null || canPickBounty || canCastBook || canRightClickGold) ? PickingMode.Position : PickingMode.Ignore;
                if (card.Root.pickingMode != nextPick) card.Root.pickingMode = nextPick;

                if (card.Root.parent == null || card.InAllies != isLeftSide)
                {
                    card.InAllies = isLeftSide;
                    (isLeftSide ? alliesContainer : enemiesContainer).Add(card.Root);
                }

                bool loadoutChanged = card.ShownLoadout != unit.Loadout;
                var vis = fogged ? HeroVisual.For(unit.Loadout) : HeroVisual.For(unit, isOwnerViewer: isOwn);
                var desiredArt = (!fogged || loadoutChanged)
                    ? (vis.TopBannerTexture != null ? vis.TopBannerTexture : vis.PortraitTexture)
                    : card.ShownArt;
                if (loadoutChanged || card.ShownArt != desiredArt || card.ShownDisconnected != disconnected || card.ShownTopBarBookTip != canCastBook || card.ShownShroudAlly != shroudAlly || card.ShownDeadSpectateTip != canSpectateAlly)
                {
                    if (loadoutChanged || card.ShownArt != desiredArt)
                    {
                        card.ShownLoadout = unit.Loadout;
                        card.ShownArt = desiredArt;
                        card.Art.style.backgroundImage = desiredArt != null ? new StyleBackground(desiredArt) : StyleKeyword.None;
                        HudChrome.SetDisplay(card.Fallback, desiredArt == null);
                    }
                    card.ShownTopBarBookTip = canCastBook;
                    card.ShownShroudAlly = shroudAlly;
                    card.ShownDeadSpectateTip = canSpectateAlly;
                    string baseTip = disconnected ? $"{vis.Name} · ОТКЛЮЧЁН" : vis.Name;
                    string spectateHint = canSpectateAlly ? " · ЛКМ: наблюдать" : "";
                    card.Root.tooltip = canRightClickGold && canCastBook
                        ? $"{baseTip} · D по портрету / ЛКМ с D: вписать правило · ПКМ: передать золото"
                        : canRightClickGold ? $"{baseTip}{spectateHint} · ПКМ: передать золото"
                        : canCastBook ? $"{baseTip} · D по портрету / ЛКМ с D: вписать правило"
                        : $"{baseTip}{spectateHint}";
                }

                if (card.ShownDisconnected != disconnected)
                {
                    card.ShownDisconnected = disconnected;
                    card.Overlay.style.fontSize = disconnected ? 11f : StyleKeyword.Null;
                    card.Overlay.style.color = disconnected ? new StyleColor(HudTheme.GoldBright) : StyleKeyword.Null;
                    card.Overlay.style.backgroundColor = disconnected
                        ? new StyleColor(new Color(0.08f, 0.06f, 0.03f, 0.74f))
                        : StyleKeyword.Null;
                }

                bool disguisedHostile = !isOwn && own != null && UnitViews.TryGetLocalHostileDisguise(own, unit, out _);
                bool ffaHostile = !isOwn && own != null && drawnSim.IsFreeForAll;
                bool treatHostile = disguisedHostile || ffaHostile;
                HudChrome.SetClass(card.Root, "own-card", isOwn);
                HudChrome.SetClass(card.Root, "ally-card", isLeftSide && !isOwn && !treatHostile);
                HudChrome.SetClass(card.Root, "enemy-card", !isLeftSide || treatHostile);
                HudChrome.SetClass(card.Root, "team-blue", !treatHostile && unit.Team == 0);
                HudChrome.SetClass(card.Root, "team-red", treatHostile || unit.Team != 0);
                HudChrome.SetClass(card.Root, "dead", dead);
                HudChrome.SetClass(card.Root, "fogged", fogged);
                HudChrome.SetClass(card.Root, "stunned", !dead && !fogged && unit.IsStunned);
                bool canReturnToOwn = isOwn && playerInput != null && playerInput.InspectedUnitId >= 0;
                HudChrome.SetClass(card.Root, "selectable", (canSelect && !dead && (!isOwn || canReturnToOwn)) || canSpectateAlly);

                bool bountyMarked = bountyMarksByTarget.TryGetValue(unit.Id, out var bountyMark);
                bool bountyClaimed = bountyMarked && bountyMark.Claimed;
                int bountyGold = bountyMarked ? bountyMark.Gold : 0;
                HudChrome.SetClass(card.Root, "bounty-marked", bountyMarked);
                HudChrome.SetClass(card.Root, "bounty-claimed", bountyMarked && bountyClaimed);
                HudChrome.SetClass(card.Root, "bounty-pickable", canPickBounty || canCastBook);
                if (bountyMarked != card.ShownBountyMarked || (bountyMarked && bountyClaimed != card.ShownBountyClaimed))
                {
                    if (bountyMarked) EnsureBountyTextures();
                    card.ShownBountyMarked = bountyMarked;
                    card.ShownBountyClaimed = bountyMarked && bountyClaimed;
                    if (bountyMarked && bountyPosterTex != null && card.BountyPoster.style.backgroundImage.value.texture != bountyPosterTex)
                        card.BountyPoster.style.backgroundImage = new StyleBackground(bountyPosterTex);
                    if (bountyMarked && bountyClaimed && bountyHolesTex != null && card.BountyHoles.style.backgroundImage.value.texture != bountyHolesTex)
                        card.BountyHoles.style.backgroundImage = new StyleBackground(bountyHolesTex);
                    HudChrome.SetDisplay(card.BountyPoster, bountyMarked);
                    HudChrome.SetDisplay(card.BountyHoles, bountyMarked && bountyClaimed);
                }
                HudChrome.SetDisplay(card.BountyPickMark, canPickBounty);

                var hpSettings = GameSettings.Current;
                bool hideEnemyHp = !isFriendly && !dead && unit.HidesHealthFromEnemies;
                bool shroudHp = hideEnemyHp || shroudAlly;
                bool isSpectatorAlly = own == null && HudChrome.SpectatorTeam >= 0 && isLeftSide;
                var hpTeam = (isOwn || isSpectatorAlly) ? HealthBarTeam.Own
                    : (isLeftSide && !treatHostile) ? HealthBarTeam.Ally
                    : HealthBarTeam.Enemy;
                int hpPaletteKey = ((int)hpTeam << 3) | (shroudAlly ? 4 : 0) | (fogged ? 2 : 0) | (hideEnemyHp ? 1 : 0);
                var activeUiStyle = HudStyleEngine.ActiveStyle;
                if (card.ShownTeamPalette != hpPaletteKey
                    || card.ShownPaletteVersion != hpSettings.HealthBarPaletteVersion
                    || card.ShownUiStyle != activeUiStyle)
                {
                    card.ShownTeamPalette = hpPaletteKey;
                    card.ShownPaletteVersion = hpSettings.HealthBarPaletteVersion;
                    card.ShownUiStyle = activeUiStyle;
                    if (hideEnemyHp)
                    {
                        card.HpFill.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
                    }
                    else if (shroudAlly)
                    {
                        card.HpFill.style.backgroundColor = new Color(0.11f, 0.12f, 0.16f, 1f);
                    }
                    else
                    {
                        Color resolved = hpSettings.ResolveHealthBarColor(hpTeam, in HudStyleEngine.Current, out bool isCustom);
                        bool allyUsesOwn = hpTeam == HealthBarTeam.Ally && hpSettings.AllyHealthBarMatchesOwn;
                        if (isCustom || allyUsesOwn)
                        {
                            Color fill = fogged ? Color.Lerp(resolved, new Color(0.36f, 0.36f, 0.40f, 1f), 0.58f) : resolved;
                            fill.a = 1f;
                            card.HpFill.style.backgroundColor = fill;
                        }
                        else
                        {
                            card.HpFill.style.backgroundColor = StyleKeyword.Null;
                        }
                    }
                }

                float hpFrac = dead ? 0f
                    : shroudHp ? 1f
                    : fogged ? card.LastVisibleHp
                    : unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
                if (!fogged && !dead && !shroudHp) card.LastVisibleHp = hpFrac;
                // Change only the displayed fraction, never the fog cache.
                if (!dead && !shroudHp)
                    hpFrac = HudPerception.HealthFraction(drawnSim, own, unit) ?? hpFrac;

                if (Mathf.Abs(hpFrac - card.ShownHp) > 0.001f)
                {
                    card.ShownHp = hpFrac;
                    card.HpFill.style.scale = new Scale(new Vector2(hpFrac, 1f));
                }

                if (card.GoldLabel != null)
                {
                    if ((isFriendly && !shroudAlly) || (seeEnemyGold && !bountyMarked))
                    {
                        if (card.ShownBountyGold)
                        {
                            card.ShownBountyGold = false;
                            card.ShownGold = -1;
                            HudChrome.SetClass(card.GoldLabel, "bounty-gold", false);
                        }
                        HudChrome.SetVisibility(card.GoldLabel, Visibility.Visible);
                        if (unit.Gold != card.ShownGold)
                        {
                            card.ShownGold = unit.Gold;
                            card.GoldLabel.text = unit.Gold.ToString();
                        }
                    }
                    else if (!shroudAlly && bountyMarked && bountyGold > 0)
                    {
                        if (!card.ShownBountyGold)
                        {
                            card.ShownBountyGold = true;
                            card.ShownGold = -1;
                            HudChrome.SetClass(card.GoldLabel, "bounty-gold", true);
                        }
                        HudChrome.SetVisibility(card.GoldLabel, Visibility.Visible);
                        if (bountyGold != card.ShownGold)
                        {
                            card.ShownGold = bountyGold;
                            card.GoldLabel.text = bountyGold.ToString();
                        }
                    }
                    else
                    {
                        HudChrome.SetVisibility(card.GoldLabel, Visibility.Hidden);
                    }
                }

                string overlay = dead ? "✕" : disconnected ? "DC" : fogged ? "?" : "";
                if (card.ShownOverlay != overlay)
                {
                    card.ShownOverlay = overlay;
                    card.Overlay.text = overlay;
                    HudChrome.SetDisplay(card.Overlay, overlay.Length > 0);
                }

                UpdateUltPip(card, drawnSim, own, unit, showUlt: (isFriendly && !shroudAlly) || (inspectEnemies && !dead && !fogged));
            }

            for (int i = heroCardIdx; i < cards.Count; i++)
            {
                var card = cards[i];
                if (hoveredUnitId == card.UnitId) hoveredUnitId = -1;
                card.UnitId = -1;
                card.CanPickBounty = false;
                card.CanCastTopBarBook = false;
                card.ShroudAlly = false;
                HudChrome.SetDisplay(card.Root, DisplayStyle.None);
            }

            if (aliveAlly != null && (allyAliveCount != shownAllyAlive || enemyAliveCount != shownEnemyAlive))
            {
                shownAllyAlive = allyAliveCount;
                aliveAlly.text = allyAliveCount.ToString();
                HudChrome.SetClass(aliveAlly, "low", allyAliveCount < enemyAliveCount);
            }
            if (aliveEnemy != null && (enemyAliveCount != shownEnemyAlive || allyAliveCount != shownAllyAlive))
            {
                shownEnemyAlive = enemyAliveCount;
                aliveEnemy.text = enemyAliveCount.ToString();
                HudChrome.SetClass(aliveEnemy, "low", enemyAliveCount < allyAliveCount);
            }

            bool useRoundScore = world != null && world.Rounds.Enabled;
            int allyVal = useRoundScore ? world.Rounds.ScoreOf(leftTeam) : allyAliveCount;
            int enemyVal = useRoundScore ? world.Rounds.ScoreOf(1 - leftTeam) : enemyAliveCount;

            if (scoreAlly != null && allyVal != shownAllyScore)
            {
                shownAllyScore = allyVal;
                scoreAlly.text = (useRoundScore || count > 0) ? allyVal.ToString() : "0";
            }
            if (scoreEnemy != null && enemyVal != shownEnemyScore)
            {
                shownEnemyScore = enemyVal;
                scoreEnemy.text = (useRoundScore || count > 0) ? enemyVal.ToString() : "0";
            }

            UpdateAllyGoldPopover(world);
        }

        static void UpdateUltPip(Card card, Simulation sim, Unit own, Unit unit, bool showUlt)
        {
            if (!showUlt)
            {
                if (card.UltState != 0)
                {
                    card.UltState = 0;
                    HudChrome.SetDisplay(card.UltPip, DisplayStyle.None);
                }
                return;
            }

            Ability combo = null;
            var slots = Loadouts.Slots(unit.Loadout);
            if (slots.Count > 0)
            {
                for (int s = 0; s < slots.Count; s++)
                {
                    int idx = slots[s];
                    if (idx < 0 || idx >= unit.Abilities.Count) continue;
                    if (sim != null && !sim.IsSlotVisible(unit, idx)) continue;
                    var ab = sim != null ? sim.ActiveForm(unit, idx) : unit.Abilities[idx];
                    if (ab != null && ab.IsComboFor(unit))
                    {
                        combo = ab;
                        break;
                    }
                }
            }
            else
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    var ab = sim != null ? sim.ActiveForm(unit, i) : unit.Abilities[i];
                    if (ab != null && ab.IsComboFor(unit))
                    {
                        combo = ab;
                        break;
                    }
                }
            }

            if (combo == null)
            {
                if (card.UltState != 0)
                {
                    card.UltState = 0;
                    HudChrome.SetDisplay(card.UltPip, DisplayStyle.None);
                }
                return;
            }

            var altCombo = combo.AltSlotAbility(sim, unit);
            if (altCombo == combo || altCombo == null || !altCombo.IsComboFor(unit))
                altCombo = null;

            bool IsComboReady(Ability c) =>
                c != null
                && HudPerception.Cooldown(sim, own, unit, c, c.EffectiveCooldown(unit)) <= 0f
                && (sim == null || (!sim.IsAbilityBlockedInDuel(unit, c) && !c.IsExhausted(sim, unit) && !c.IsLocked(sim, unit) && c.IsOpen(sim, unit)));

            bool IsComboActive(Ability c) =>
                c != null && (unit.Casting == c || (sim != null && c.ActiveWindowFraction(sim, unit, out _) >= 0f));

            bool comboProtectedByCombo = unit.IsComboProtected
                && (unit.ComboProtectedSourceAbility == null || unit.ComboProtectedSourceAbility.IsCombo);
            int state; // 1 = cooling/dead, 2 = ready, 3 = active
            if (!unit.IsAlive)
                state = 1;
            else if (comboProtectedByCombo || IsComboActive(combo) || IsComboActive(altCombo))
                state = 3;
            else if (IsComboReady(combo) || IsComboReady(altCombo))
                state = 2;
            else
                state = 1;

            if (card.UltState != state)
            {
                card.UltState = state;
                HudChrome.SetDisplay(card.UltPip, DisplayStyle.Flex);
                HudChrome.SetClass(card.UltPip, "cooling", state == 1);
                HudChrome.SetClass(card.UltPip, "ready", state == 2);
                HudChrome.SetClass(card.UltPip, "active", state == 3);
            }
        }

        Card CreateCard(int unitId)
        {
            var root = new VisualElement();
            root.AddToClassList("top-card");

            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.AddToClassList("top-card-holder");

            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("top-card-art");
            var fallback = HudStyleEngine.CreateIcon("icon_swords", "empty-topbar-emblem");
            fallback.style.display = DisplayStyle.None;
            art.Add(fallback);

            var overlay = new Label { pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("top-card-overlay");
            overlay.style.display = DisplayStyle.None;

            var ultPip = new VisualElement { pickingMode = PickingMode.Ignore };
            ultPip.AddToClassList("top-ult-pip");
            ultPip.style.display = DisplayStyle.None;

            var bountyHoles = new VisualElement { pickingMode = PickingMode.Ignore };
            bountyHoles.AddToClassList("top-bounty-holes");
            bountyHoles.style.display = DisplayStyle.None;

            var bountyPoster = new VisualElement { pickingMode = PickingMode.Ignore };
            bountyPoster.AddToClassList("top-bounty-poster");
            bountyPoster.style.display = DisplayStyle.None;

            var bountyPickMark = new Label("◎") { pickingMode = PickingMode.Ignore };
            bountyPickMark.AddToClassList("top-bounty-pick-mark");
            bountyPickMark.style.display = DisplayStyle.None;

            holder.Add(art);
            holder.Add(bountyHoles);
            holder.Add(bountyPoster);
            holder.Add(overlay);
            holder.Add(bountyPickMark);
            holder.Add(ultPip);

            var hpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            hpTrack.AddToClassList("top-hp-track");
            var hpFill = new VisualElement { pickingMode = PickingMode.Ignore };
            hpFill.usageHints |= UsageHints.DynamicTransform;
            hpFill.AddToClassList("top-hp-fill");
            hpTrack.Add(hpFill);

            var goldLabel = new Label { pickingMode = PickingMode.Ignore };
            goldLabel.AddToClassList("top-card-gold");

            root.Add(holder);
            root.Add(hpTrack);
            root.Add(goldLabel);

            var card = new Card
            {
                UnitId = unitId,
                Root = root,
                Holder = holder,
                Art = art,
                Fallback = fallback,
                HpFill = hpFill,
                UltPip = ultPip,
                BountyPoster = bountyPoster,
                BountyHoles = bountyHoles,
                BountyPickMark = bountyPickMark,
                Overlay = overlay,
                GoldLabel = goldLabel,
            };

            root.RegisterCallback<PointerEnterEvent>(_ => hoveredUnitId = card.UnitId);
            root.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (hoveredUnitId == card.UnitId) hoveredUnitId = -1;
            });
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (HudChatAnnouncer.IsAltClick(e))
                {
                    e.StopPropagation();
                    if (!card.ShroudAlly && lastWorld != null && lastWorld.GetUnit(card.UnitId) is Unit cardUnit)
                        HudChatAnnouncer.AnnounceHeroCard(net, lastWorld, lastSenderHero, cardUnit, visible: !card.LastFogged);
                    return;
                }
                if (e.button == 1)
                {
                    if (!card.ShroudAlly && lastWorld != null && lastSenderHero != null && card.UnitId != lastSenderHero.Id
                        && lastWorld.GetUnit(card.UnitId) is Unit ally && ally.Kind == UnitKind.Hero && ally.Team == lastSenderHero.Team
                        && !(lastWorld.Rounds.Enabled && lastWorld.Rounds.MatchEnded))
                    {
                        e.StopPropagation();
                        GameAudioManager.PlayUiClick();
                        ToggleAllyGoldPopover(card);
                    }
                    return;
                }
                if (e.button != 0) return;
                if (card.CanPickBounty && net != null)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    net.RequestSelectBountyTarget(card.UnitId);
                    return;
                }
                if (playerInput != null && playerInput.TryCastArmedTopBarAbility(card.UnitId))
                {
                    e.StopPropagation();
                    return;
                }
                if (net != null && net.CanCommandForeignUnits && net.SelectTestHero(card.UnitId))
                {
                    e.StopPropagation();
                    playerInput?.OnControlledHeroSwitched();
                    return;
                }
                if (playerInput != null)
                {
                    e.StopPropagation();
                    playerInput.ClickTopBarUnit(card.UnitId);
                }
            });

            return card;
        }

        VisualElement BuildAllyGoldPopover(out Label title, out Label meta, Button[] buttons)
        {
            var pop = new VisualElement { name = "ally-gold-popover", pickingMode = PickingMode.Position };
            pop.style.position = Position.Absolute;
            pop.style.width = 232f;
            HudChrome.Pad(pop, 8f, 10f);
            pop.style.display = DisplayStyle.None;
            ChamferFrame.Attach(pop, cut: 7f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 7f, sheen: 0.06f);
            pop.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            var head = HudChrome.Row();
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.marginBottom = 4f;
            title = HudChrome.AddLabel(head, "ЗОЛОТО СОЮЗНИКУ", 11f, HudTheme.GoldBright, bold: true);
            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); ClosePopover(); }) { text = "✕" };
            closeBtn.style.width = 20f; closeBtn.style.height = 18f;
            closeBtn.style.paddingLeft = closeBtn.style.paddingRight = closeBtn.style.paddingTop = closeBtn.style.paddingBottom = 0f;
            closeBtn.style.fontSize = 10f;
            HudChrome.AllowModifierClicks(closeBtn);
            head.Add(closeBtn);
            pop.Add(head);

            meta = HudChrome.AddLabel(pop, "", 10f, HudTheme.Muted);
            meta.style.marginBottom = 6f;

            var btnRow = HudChrome.Row();
            btnRow.style.justifyContent = Justify.SpaceBetween;
            for (int i = 0; i < QuickGoldAmounts.Length; i++)
            {
                int idx = i;
                var btn = new Button(() => OnClickQuickGold(idx)) { text = QuickGoldLabels[i] };
                btn.style.flexGrow = 1f;
                btn.style.height = 24f;
                btn.style.fontSize = 10f;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.paddingLeft = btn.style.paddingRight = 2f;
                btn.style.marginLeft = i == 0 ? 0f : 3f;
                btn.style.marginRight = 0f;
                btn.style.backgroundColor = HudTheme.GoldDark;
                btn.style.color = HudTheme.GoldBright;
                HudChrome.Border(btn, 1f, HudTheme.GoldLine, 3f);
                HudChrome.AllowModifierClicks(btn);
                buttons[i] = btn;
                btnRow.Add(btn);
            }
            pop.Add(btnRow);

            var hint = HudChrome.AddLabel(pop, "Предмет: перетащите на портрет или героя", 9f, HudTheme.Muted);
            hint.style.marginTop = 5f;
            return pop;
        }

        void OnClickQuickGold(int idx)
        {
            if (goldPopoverUnitId < 0 || lastSenderHero == null || net == null) return;
            int raw = QuickGoldAmounts[idx];
            int amount = raw < 0 ? lastSenderHero.Gold : raw;
            if (amount <= 0 || lastSenderHero.Gold < amount) return;
            GameAudioManager.PlayUiClick();
            net.RequestTransferGold(goldPopoverUnitId, amount);
        }

        void ToggleAllyGoldPopover(Card card)
        {
            if (goldPopover == null || card == null) return;
            if (goldPopoverUnitId == card.UnitId)
            {
                ClosePopover();
                return;
            }
            goldPopoverUnitId = card.UnitId;
            goldPopoverAnchor = card;
            goldPopoverOpenedFrame = Time.frameCount;
            shownPopoverSig = int.MinValue;
            HudChrome.SetDisplay(goldPopover, DisplayStyle.Flex);
            PositionAllyGoldPopover(card.Root);
            UpdateAllyGoldPopover(lastWorld);
        }

        void PositionAllyGoldPopover(VisualElement anchor)
        {
            if (anchor == null || hudRoot == null || goldPopover == null) return;
            var rb = hudRoot.worldBound;
            var ab = anchor.worldBound;
            if (rb.width <= 0f || ab.width <= 0f) return;
            float w = 232f;
            float left = Mathf.Clamp(ab.center.x - rb.xMin - w * 0.5f, 12f, Mathf.Max(12f, rb.width - w - 12f));
            float top = Mathf.Max(8f, ab.yMax - rb.yMin + 8f);
            goldPopover.style.left = left;
            goldPopover.style.top = top;
        }

        void UpdateAllyGoldPopover(Simulation world)
        {
            if (goldPopoverUnitId < 0) return;
            if (world == null || lastSenderHero == null || (world.Rounds.Enabled && world.Rounds.MatchEnded)
                || !(world.GetUnit(goldPopoverUnitId) is Unit ally)
                || ally.Kind != UnitKind.Hero || !world.AreAllies(ally, lastSenderHero) || ally.Id == lastSenderHero.Id
                || (world.HidesOutOfSightAllies(lastSenderHero) && !world.IsVisibleTo(ally, lastSenderHero)))
            {
                ClosePopover();
                return;
            }

            var mouse = Mouse.current;
            if (Time.frameCount != goldPopoverOpenedFrame && mouse != null
                && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                && hudRoot?.panel != null)
            {
                var sp = mouse.position.ReadValue();
                var panelPos = RuntimePanelUtils.ScreenToPanel(hudRoot.panel, new Vector2(sp.x, Screen.height - sp.y));
                bool insidePop = goldPopover.worldBound.Contains(panelPos);
                bool onCard = goldPopoverAnchor != null && goldPopoverAnchor.Root.worldBound.Contains(panelPos);
                if (!insidePop && !onCard)
                {
                    ClosePopover();
                    return;
                }
            }

            int sig = 17;
            unchecked
            {
                sig = sig * 31 + ally.Id;
                sig = sig * 31 + lastSenderHero.Gold;
                sig = sig * 31 + ally.Gold;
            }
            if (sig == shownPopoverSig) return;
            shownPopoverSig = sig;

            if (goldPopoverAnchor != null) PositionAllyGoldPopover(goldPopoverAnchor.Root);
            string allyName = HeroVisual.For(ally.Loadout).ShortName;
            goldPopoverTitle.text = $"ЗОЛОТО → {allyName.ToUpperInvariant()}";
            goldPopoverMeta.text = $"У вас: {lastSenderHero.Gold:N0} · У союзника: {ally.Gold:N0}";
            for (int i = 0; i < QuickGoldAmounts.Length; i++)
            {
                int req = QuickGoldAmounts[i] < 0 ? 1 : QuickGoldAmounts[i];
                bool canSend = lastSenderHero.Gold >= req && ally.Gold < Simulation.MaxHeroGold;
                goldPopoverBtns[i].SetEnabled(canSend);
                goldPopoverBtns[i].style.opacity = canSend ? 1f : 0.40f;
            }
        }

        static IBountyHunterAbility FindBountyAbility(Unit unit)
        {
            if (unit == null || unit.Kind != UnitKind.Hero) return null;
            var abilities = unit.Abilities;
            for (int i = 0; i < abilities.Count; i++)
                if (abilities[i] is IBountyHunterAbility bounty && bounty.IsBountyActive(unit))
                    return bounty;
            return null;
        }

        static ICommandBookAbility FindTopBarBookAbility(Simulation world, Unit unit)
        {
            if (world == null || unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive) return null;
            var abilities = unit.Abilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] is ICommandBookAbility book && book.CanCastViaTopBar(world, unit))
                    return book;
            }
            return null;
        }

        void CollectBountyMarks(Simulation world, Simulation remote, Unit own)
        {
            bountyMarksByTarget.Clear();
            if (world == null) return;
            var list = world.Units;
            for (int i = 0; i < list.Count; i++)
            {
                var predicted = list[i];
                if (predicted == null || predicted.Kind != UnitKind.Hero) continue;
                var drawn = HudChrome.ResolveDrawnUnit(world, remote, own, predicted, out _);
                var bounty = FindBountyAbility(drawn);
                if (bounty == null) continue;
                int targetId = bounty.BountyTargetUnitId;
                if (targetId < 0 || bountyMarksByTarget.ContainsKey(targetId)) continue;
                bountyMarksByTarget.Add(targetId, new BountyMarkInfo(bounty.BountyClaimed, bounty.BountyGoldReward));
            }
        }

        void UpdateBountyPickBanner(Simulation world, IBountyHunterAbility ownBounty, bool show)
        {
            if (bountyPickBanner == null) return;
            HudChrome.SetDisplay(bountyPickBanner, show);
            if (!show || bountyPickText == null || ownBounty == null) return;

            bool hasExisting = ownBounty.BountyTargetUnitId >= 0 && !ownBounty.BountyClaimed;
            bool inBuyPhase = world != null && world.Rounds.Enabled && world.Rounds.InBuyPhase;
            int remSec = inBuyPhase ? -1 : Mathf.Max(1, Mathf.CeilToInt(ownBounty.BountyPickRemaining));
            if (shownBountyBannerExisting == hasExisting
                && shownBountyBannerBuyPhase == inBuyPhase
                && shownBountyBannerSec == remSec)
                return;

            shownBountyBannerExisting = hasExisting;
            shownBountyBannerBuyPhase = inBuyPhase;
            shownBountyBannerSec = remSec;

            string action = hasExisting
                ? "Нажмите на портрет другого врага сверху, чтобы сменить цель"
                : "Нажмите на портрет врага сверху, чтобы назначить награду";
            string text = inBuyPhase
                ? $"{action} · фаза покупок"
                : $"{action} · {remSec} с";
            if (text != shownBountyBannerText)
            {
                shownBountyBannerText = text;
                bountyPickText.text = text;
            }
        }

        static VisualElement BuildAngraBanner(
            out Label titleLbl, out Label phaseLbl, out Label valueLbl, out VisualElement barFill)
        {
            var wrap = new VisualElement();
            wrap.name = "angra-status-banner";
            wrap.pickingMode = PickingMode.Ignore;
            wrap.style.position = Position.Absolute;
            wrap.style.top = 66;
            wrap.style.left = Length.Percent(50);
            wrap.style.translate = new Translate(Length.Percent(-50), 0);
            wrap.style.minWidth = 264;
            wrap.style.maxWidth = 390;
            wrap.style.flexDirection = FlexDirection.Column;
            wrap.style.paddingLeft = 10;
            wrap.style.paddingRight = 10;
            wrap.style.paddingTop = 4;
            wrap.style.paddingBottom = 5;
            wrap.style.backgroundColor = new Color(0.055f, 0.020f, 0.030f, 0.90f);
            HudChrome.Border(wrap, 1, new Color(0.76f, 0.14f, 0.24f, 0.72f), 5);
            wrap.style.display = DisplayStyle.None;

            var topRow = new VisualElement();
            topRow.pickingMode = PickingMode.Ignore;
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.alignItems = Align.Center;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.marginBottom = 3;

            titleLbl = new Label();
            titleLbl.pickingMode = PickingMode.Ignore;
            titleLbl.style.fontSize = 10.5f;
            titleLbl.style.letterSpacing = 0.6f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = new Color(0.98f, 0.84f, 0.86f, 1f);
            titleLbl.style.marginRight = 8;
            topRow.Add(titleLbl);

            phaseLbl = new Label();
            phaseLbl.pickingMode = PickingMode.Ignore;
            phaseLbl.style.fontSize = 9.5f;
            phaseLbl.style.letterSpacing = 0.5f;
            phaseLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            phaseLbl.style.color = new Color(1.0f, 0.36f, 0.42f, 1f);
            topRow.Add(phaseLbl);
            wrap.Add(topRow);

            var track = new VisualElement();
            track.pickingMode = PickingMode.Ignore;
            track.style.height = 7;
            track.style.backgroundColor = new Color(0.14f, 0.04f, 0.06f, 0.95f);
            track.style.overflow = Overflow.Hidden;
            HudChrome.Border(track, 1, new Color(0.45f, 0.10f, 0.16f, 0.65f), 3);

            barFill = new VisualElement();
            barFill.pickingMode = PickingMode.Ignore;
            barFill.style.height = Length.Percent(100);
            barFill.style.width = Length.Percent(0);
            barFill.style.backgroundColor = new Color(0.84f, 0.11f, 0.20f, 1f);
            track.Add(barFill);
            wrap.Add(track);

            valueLbl = new Label();
            valueLbl.pickingMode = PickingMode.Ignore;
            valueLbl.style.fontSize = 9.5f;
            valueLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLbl.style.color = new Color(0.88f, 0.72f, 0.76f, 0.95f);
            valueLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            valueLbl.style.marginTop = 2;
            wrap.Add(valueLbl);

            return wrap;
        }

        void UpdateAngraBanner(Simulation world, bool bountyBannerVisible)
        {
            if (angraBanner == null) return;
            if (world == null || (world.Rounds.Enabled && world.Rounds.MatchEnded))
            {
                if (shownAngraMode != 0)
                {
                    shownAngraMode = 0;
                    HudChrome.SetDisplay(angraBanner, DisplayStyle.None);
                }
                return;
            }

            var angra = world.Rounds.AngraMainyu;
            Unit boss = angra.Active && angra.BossAlive && angra.BossUnitId >= 0
                ? world.GetUnit(angra.BossUnitId)
                : null;
            bool showBoss = boss != null && boss.IsAlive && boss.MaxHealth > 0f;
            bool showStage = !showBoss && (world.HasAnyDarkSakuraInMatch() || angra.SharedSakuraDamage > 0f || angra.SakuraStage > 0);
            int mode = showBoss ? 2 : showStage ? 1 : 0;

            if (mode == 0)
            {
                if (shownAngraMode != 0)
                {
                    shownAngraMode = 0;
                    HudChrome.SetDisplay(angraBanner, DisplayStyle.None);
                }
                return;
            }

            // Push slightly lower if the bounty-pick banner occupies top=66
            float desiredTop = bountyBannerVisible ? 102f : 66f;
            if (Mathf.Abs(angraBanner.style.top.value.value - desiredTop) > 0.5f)
                angraBanner.style.top = desiredTop;

            if (shownAngraMode != mode)
            {
                shownAngraMode = mode;
                shownAngraSig = int.MinValue;
                shownAngraFill = -1f;
                HudChrome.SetDisplay(angraBanner, DisplayStyle.Flex);
                angraBanner.style.minWidth = mode == 2 ? 340 : 254;
            }

            if (mode == 2)
            {
                int hpInt = Mathf.CeilToInt(boss.Health);
                int maxInt = Mathf.Max(1, Mathf.CeilToInt(boss.MaxHealth));
                int phaseState = angra.IntroRemaining > 0.05f ? 0 : (angra.Phase2 ? 2 : 1);
                int sig = hpInt * 17 + maxInt * 3 + phaseState;
                float pct = Mathf.Clamp01(boss.Health / boss.MaxHealth);
                if (Mathf.Abs(pct - shownAngraFill) > 0.002f)
                {
                    shownAngraFill = pct;
                    angraBarFill.style.width = Length.Percent(pct * 100f);
                    angraBarFill.style.backgroundColor = phaseState == 2
                        ? new Color(0.96f, 0.14f, 0.22f, 1f)
                        : new Color(0.78f, 0.10f, 0.20f, 1f);
                }
                if (sig != shownAngraSig)
                {
                    shownAngraSig = sig;
                    angraBannerTitle.text = "АНГРА МАЙНЬЮ · ВЕЛИКИЙ ГРААЛЬ";
                    angraBannerPhase.text = phaseState == 0 ? "ПРОБУЖДЕНИЕ" : phaseState == 2 ? "ФАЗА II · ЯРОСТЬ" : "ФАЗА I";
                    angraBannerValue.text = $"{hpInt:N0} / {maxInt:N0}";
                }
            }
            else
            {
                int stage = angra.SakuraStage;
                int dmgInt = Mathf.FloorToInt(angra.SharedSakuraDamage);
                float nextThr = angra.NextStageThreshold;
                float floor = angra.CurrentStageFloor;
                int pendingFlag = angra.EventPending ? 1 : (angra.EventConsumed ? 2 : 0);
                int sig = dmgInt * 13 + stage * 3 + pendingFlag;
                float pct = stage >= AngraMainyuEventState.MaxStage
                    ? 1f
                    : Mathf.Clamp01((angra.SharedSakuraDamage - floor) / Mathf.Max(1f, nextThr - floor));
                if (Mathf.Abs(pct - shownAngraFill) > 0.004f)
                {
                    shownAngraFill = pct;
                    angraBarFill.style.width = Length.Percent(pct * 100f);
                    angraBarFill.style.backgroundColor = stage >= AngraMainyuEventState.SakuraModelUnlockStage
                        ? new Color(0.86f, 0.14f, 0.30f, 1f)
                        : new Color(0.58f, 0.10f, 0.20f, 1f);
                }
                if (sig != shownAngraSig)
                {
                    shownAngraSig = sig;
                    angraBannerTitle.text = stage >= AngraMainyuEventState.SakuraModelUnlockStage
                        ? $"ТЁМНАЯ САКУРА · СТАДИЯ {stage}/5"
                        : $"ЧЁРНАЯ ТЕНЬ · СТАДИЯ {stage}/5";
                    angraBannerPhase.text = stage > 0 ? $"+{stage} ПЕЧ." : "0/5";
                    angraBannerValue.text = stage >= AngraMainyuEventState.MaxStage
                        ? (angra.EventPending ? "ПРИЗЫВ АНГРА МАЙНЬЮ В СЛЕД. РАУНДЕ" : "АНГРА МАЙНЬЮ ПРОБУЖДЁН")
                        : $"{dmgInt:N0} / {nextThr:N0}";
                }
            }
        }
    }
}
