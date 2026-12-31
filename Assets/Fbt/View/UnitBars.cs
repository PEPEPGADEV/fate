using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// World-space MOBA overhead bars (glossy <see cref="GradientBar"/> HP + delayed damage trail + 250/1000-HP or
    /// ward-pip notches, hero/master nameplate + HP readout, decreasing stun bar, cast/resource micro-bar,
    /// defense/invulnerability/anti-stun/silence/mark pills) and pooled floating combat text, projected in <see cref="GameHud.LateUpdate"/>.
    /// </summary>
    public sealed partial class UnitBars
    {
        const int MaxPopups = 24;
        const float PopupDuration = 0.85f;
        const float PerfectParryDuration = 1.10f;
        const float WardAlertDuration = 1.90f;
        const float DamageTrailDecay = 0.8f;

        sealed class StackPill
        {
            public readonly VisualElement Root, Icon;
            public readonly Label Count;
            int shownStacks = -1;
            int shownMax = -1;
            int shownTier = -1;
            Texture2D shownIcon;

            public StackPill(string baseClass)
            {
                Root = new VisualElement { pickingMode = PickingMode.Ignore };
                Root.AddToClassList("world-pill");
                Root.AddToClassList(baseClass);
                Root.style.display = DisplayStyle.None;

                Icon = new VisualElement { pickingMode = PickingMode.Ignore };
                Icon.AddToClassList(baseClass + "-icon");
                Icon.style.display = DisplayStyle.None;
                Count = new Label { pickingMode = PickingMode.Ignore };
                Count.AddToClassList(baseClass + "-count");

                Root.Add(Icon);
                Root.Add(Count);
            }

            public bool Sync(int stacks, Texture2D icon) => SyncRatio(stacks, 0, icon, 0);

            public bool SyncRatio(int stacks, int max, Texture2D icon, int tier = 0)
            {
                if (stacks > 0)
                {
                    if (shownIcon != icon)
                    {
                        shownIcon = icon;
                        Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                        SetDisplay(Icon, icon != null ? DisplayStyle.Flex : DisplayStyle.None);
                    }
                    if (shownStacks != stacks || shownMax != max)
                    {
                        shownStacks = stacks;
                        shownMax = max;
                        Count.text = max > 0 ? $"{stacks}/{max}" : stacks.ToString();
                    }
                    if (shownTier != tier)
                    {
                        shownTier = tier;
                        HudChrome.SetClass(Root, "tier-warn", tier == 1);
                        HudChrome.SetClass(Root, "tier-danger", tier >= 2);
                    }
                    SetDisplay(Root, DisplayStyle.Flex);
                    return true;
                }
                shownStacks = 0;
                shownMax = 0;
                if (shownTier != 0)
                {
                    shownTier = 0;
                    HudChrome.SetClass(Root, "tier-warn", false);
                    HudChrome.SetClass(Root, "tier-danger", false);
                }
                SetDisplay(Root, DisplayStyle.None);
                return false;
            }

            public void Reset()
            {
                shownStacks = -1;
                shownMax = -1;
                shownTier = -1;
                HudChrome.SetClass(Root, "tier-warn", false);
                HudChrome.SetClass(Root, "tier-danger", false);
                SetDisplay(Root, DisplayStyle.None);
            }
        }

        sealed partial class Bar
        {
            public VisualElement Anchor;
            public VisualElement Root;
            public VisualElement BadgesRow;
            public VisualElement StacksRow;
            public Label MarkPill, StatusPill;
            public StackPill TremorPill, BleedPill, BurnPill, ShredPill, PagesPill;
            public VisualElement HeaderRow;
            public Label NameLabel, HpText;
            public VisualElement StunTrack, StunFill;
            public VisualElement HpTrack;
            public GradientBar HealthBar;
            public VisualElement SubTrack, SubFill;
            public bool ShownMysteryHp;
            public Bar Double;
            public EyeStrip Eye;

            public float ShownFraction = -1f;
            public int ShownHp = -1;
            public int ShownBarrier = -1;
            public int ShownWardSec = -1;
            public int ShownStrashilkaTenths = -1;
            public float ShownMaxHp = -1f;
            public float DamageTrail = 1f;
            public float PeakStun;
            public float ShownStunFraction = -1f;
            public float ShownSubFraction = -1f;
            public float LastHp;
            public bool HasLastHp;
            public long LastDummyDamageTick = -1;
            public bool ShownInfiniteHp;
            public bool ShownFakeHealth;
            public Vector2 ShownPos = new Vector2(float.NaN, float.NaN);
            public string ShownName;
            public int ShownMarkTenths = -2;
            public string ShownMarkLabel;
            public string ShownMarkStyleClass;
            public int ShownStatusKind;
            public int ShownDefLevel = -1;
            public int TeamStyle = -1;
            public int ShownPaletteVersion = -1;
            public HudVisualStyle ShownUiStyle = (HudVisualStyle)255;
            public int KindStyle = -1;
            public int StatusStyle;
            public int SubStyle;
            public int BoundUnitId = -1;
            public int LastSeenUpdate;
        }

        sealed class Popup
        {
            public VisualElement Anchor;
            public Label Label;
            public bool Active;
            public int UnitId = -1;
            public CombatCalloutKind Kind;
            public bool IsCallout;
            public Vector3 WorldOrigin;
            public Vector2 ShownPos = new Vector2(float.NaN, float.NaN);
            public float ShownOpacity = -1f;
            public float ShownScale = 1f;
            public float Elapsed;
            public float DriftX;
        }

        static void SetDisplay(VisualElement el, DisplayStyle next) => HudChrome.SetDisplay(el, next);

        struct MarkSource
        {
            public Unit Caster;
            public Ability Ability;
            public int Team;
        }

        static readonly Dictionary<System.Type, bool> AbilityMarkOverrideCache = new Dictionary<System.Type, bool>();
        static readonly System.Type[] HasTargetMarkParamTypes = { typeof(Unit), typeof(int), typeof(float).MakeByRefType() };

        readonly VisualElement container;
        readonly VisualElement combatTextContainer;
        readonly List<Bar> bars = new List<Bar>();
        readonly Dictionary<int, Bar> barsByUnitId = new Dictionary<int, Bar>(32);
        readonly List<Bar> freeBars = new List<Bar>(16);
        readonly List<int> staleUnitIds = new List<int>(16);
        readonly List<Popup> popups = new List<Popup>(MaxPopups);
        readonly List<CombatCallout> calloutBuffer = new List<CombatCallout>(16);
        readonly List<MarkSource> markSources = new List<MarkSource>(8);
        Bar phantomIllusionBar;
        Simulation lastWorld;
        int updateSeq;
        bool markSourcesPrepared;
        int popupCursor;

        public UnitBars(VisualElement container, VisualElement combatTextContainer = null)
        {
            this.container = container;
            this.combatTextContainer = combatTextContainer;
            if (container != null) container.pickingMode = PickingMode.Ignore;
            if (combatTextContainer != null)
            {
                combatTextContainer.pickingMode = PickingMode.Ignore;
                for (int i = 0; i < MaxPopups; i++)
                {
                    var anchor = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                    anchor.style.position = Position.Absolute;
                    anchor.style.left = 0f;
                    anchor.style.top = 0f;
                    anchor.style.display = DisplayStyle.None;

                    var lbl = new Label { pickingMode = PickingMode.Ignore };
                    lbl.usageHints |= UsageHints.DynamicColor;
                    lbl.AddToClassList("combat-pop");
                    lbl.style.whiteSpace = WhiteSpace.NoWrap;
                    anchor.Add(lbl);
                    combatTextContainer.Add(anchor);
                    popups.Add(new Popup { Anchor = anchor, Label = lbl });
                }
            }
        }

        public void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views) =>
            Update(panel, world, remote, own, views, controlled: own, lobbyHidden: false);

        internal void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views, Unit controlled, bool lobbyHidden)
        {
            var settings = GameSettings.Current;
            bool inFirstPerson = views != null && views.ActiveFirstPersonCamera.Active;
            bool showBars = settings.ShowHealthBars && !lobbyHidden;
            bool showNumbers = settings.ShowBarNumbers;
            bool showPopups = settings.ShowCombatText && !lobbyHidden && combatTextContainer != null;
            SetDisplay(container, showBars ? DisplayStyle.Flex : DisplayStyle.None);
            SetDisplay(combatTextContainer, showPopups ? DisplayStyle.Flex : DisplayStyle.None);

            var cam = HudChrome.MainCamera;
            float dt = world != null && world.IsSimulationPaused ? 0f : Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime * 0.25f);
            if (views != null)
            {
                views.ConsumeCallouts(calloutBuffer);
                if (showPopups && cam != null && panel != null)
                {
                    for (int i = 0; i < calloutBuffer.Count; i++)
                        SpawnCalloutPopup(calloutBuffer[i]);
                }
            }

            if (!ReferenceEquals(world, lastWorld))
            {
                ReleaseAllBars();
                lastWorld = world;
            }

            int count = !lobbyHidden && world != null && panel != null && cam != null && views != null ? world.Units.Count : 0;
            bool fakeHealth = Perception.Find(own, PerceptionEffect.Health) != null;
            bool hasDoubles = Perception.Find(own, PerceptionEffect.Doubles) != null;
            if (showBars && count > 0)
            {
                CollectMarkSources(world, remote, own);
                markSourcesPrepared = true;
                CollectActiveRoundRule(world, remote, own);
                roundRulePrepared = true;
                CollectCommandBookSources(world, remote, own);
                commandBookSourcesPrepared = true;
            }
            else
            {
                markSources.Clear();
                markSourcesPrepared = false;
                ClearActiveRoundRule();
                roundRulePrepared = false;
                ClearCommandBookSources();
                commandBookSourcesPrepared = false;
            }

            updateSeq++;
            for (int i = 0; i < count; i++)
            {
                var predicted = world.Units[i];
                if (predicted == null) continue;
                var unit = ResolveDrawnUnit(world, remote, own, predicted, out var drawnSim);
                if (!ShouldShowUnit(unit, drawnSim, own?.Team ?? -1, own))
                    continue;
                if (unit.Loadout == Loadouts.Squash && SquashAbility.Of(unit) is SquashAbility privSq && privSq.IsPrivateHallucination
                    && (own == null || own.Id != privSq.PrivateTargetUnitId || !Simulation.RevealsInvisibleStalkers(own)))
                    continue;

                var bar = AcquireBar(unit.Id);
                bool anchored = views.TryGetHudAnchor(unit.Id, out var groundWorld, out var headWorld);
                if (anchored && showPopups && !fakeHealth)
                {
                    int popupDmg = 0;
                    var hpPoolPopup = drawnSim != null ? drawnSim.HealthPoolUnit(unit) : unit;
                    if (bar.HasLastHp && world.Dummy.IsInfiniteHpTarget(world, hpPoolPopup)
                        && unit.Health <= 1.01f && bar.LastHp <= 1.01f
                        && unit.LastDamagedTick > bar.LastDummyDamageTick && unit.LastDamagedTick >= 0)
                    {
                        bar.LastDummyDamageTick = unit.LastDamagedTick;
                        popupDmg = Mathf.RoundToInt(world.Dummy.LastHitDamage);
                    }
                    else
                    {
                        bool isCorruptedDecay = unit.IsCorruptedOrOwnedByCorrupted
                            || (hpPoolPopup != null && hpPoolPopup.IsCorruptedHero);
                        bool allowPopup = !isCorruptedDecay
                            || (unit.LastDamagedTick > bar.LastDummyDamageTick && unit.LastDamagedTick >= 0);
                        if (allowPopup && bar.HasLastHp && unit.Health < bar.LastHp - 0.5f)
                            popupDmg = Mathf.RoundToInt(bar.LastHp - unit.Health);
                        bar.LastDummyDamageTick = unit.LastDamagedTick;
                    }
                    if (popupDmg > 0)
                    {
                        SpawnDamagePopup(headWorld, popupDmg);
                        if (hasDoubles && views.TryGetDoubleOffset(unit.Id, out var doublePopupOffset))
                            SpawnDamagePopup(headWorld + doublePopupOffset, popupDmg);
                    }
                }
                else
                {
                    bar.LastDummyDamageTick = unit.LastDamagedTick;
                }
                bar.LastHp = unit.Health;
                bar.HasLastHp = true;

                if (!showBars || !anchored || (views != null && views.IsOverheadBarHidden(unit.Id)))
                {
                    SetDisplay(bar.Anchor, DisplayStyle.None);
                    if (bar.Double != null) SetDisplay(bar.Double.Anchor, DisplayStyle.None);
                    continue;
                }

                // Reproject the same unit's bar for its visual double.
                DrawAt(bar, Vector3.zero);
                if (views != null && views.TryGetDoubleOffset(unit.Id, out var offset))
                    DrawAt(bar.Double ??= CreateBar(), offset);
                else if (bar.Double != null)
                    SetDisplay(bar.Double.Anchor, DisplayStyle.None);

                void DrawAt(Bar target, Vector3 displacement)
                {
                    bool hasPanelPt = HudChrome.TryWorldToPanel(panel, cam, headWorld + displacement, out var panelPt);
                    if (inFirstPerson)
                    {
                        // At close range, keep an on-screen unit's HP bar below the top header.
                        var bodyWorld = groundWorld + displacement + Vector3.up * (unit.Kind == UnitKind.Ward ? 0.45f : 1.15f);
                        if (HudChrome.TryWorldToPanel(panel, cam, bodyWorld, out var bodyPt))
                        {
                            if (!hasPanelPt)
                            {
                                panelPt = new Vector2(bodyPt.x, 118f);
                                hasPanelPt = true;
                            }
                            else if (panelPt.y < 118f && bodyPt.y >= 20f)
                            {
                                panelPt.y = 118f;
                            }
                        }
                    }
                    if (!hasPanelPt)
                    {
                        SetDisplay(target.Anchor, DisplayStyle.None);
                        return;
                    }

                    var localPt = container != null ? container.WorldToLocal(panelPt) : panelPt;
                    SyncUnitBarCore(target, world, remote, own, controlled, predicted, localPt, showBars: true, showNumbers, dt, inFirstPerson);
                }
            }

            if (barsByUnitId.Count > 0)
            {
                staleUnitIds.Clear();
                foreach (var kv in barsByUnitId)
                {
                    if (kv.Value.LastSeenUpdate != updateSeq)
                        staleUnitIds.Add(kv.Key);
                }
                for (int i = 0; i < staleUnitIds.Count; i++)
                {
                    int staleId = staleUnitIds[i];
                    if (barsByUnitId.TryGetValue(staleId, out var staleBar))
                    {
                        barsByUnitId.Remove(staleId);
                        ReleaseBar(staleBar);
                    }
                }
            }
            markSourcesPrepared = false;
            roundRulePrepared = false;
            commandBookSourcesPrepared = false;

            SyncPhantomIllusionBar(world, remote, own, panel, cam, showBars, showNumbers);

            if (showPopups && cam != null && panel != null)
                UpdatePopups(panel, cam, dt);
            else if (!showPopups)
                ClearActivePopups();
        }

        internal void EnsureBarCount(int count)
        {
            while (bars.Count < count) bars.Add(CreateBar());
        }

        Bar AcquireBar(int unitId)
        {
            if (barsByUnitId.TryGetValue(unitId, out var bar))
            {
                bar.LastSeenUpdate = updateSeq;
                return bar;
            }
            if (freeBars.Count > 0)
            {
                int last = freeBars.Count - 1;
                bar = freeBars[last];
                freeBars.RemoveAt(last);
            }
            else
            {
                bar = CreateBar();
                bars.Add(bar);
            }
            HideBar(bar);
            bar.BoundUnitId = unitId;
            bar.LastSeenUpdate = updateSeq;
            barsByUnitId[unitId] = bar;
            return bar;
        }

        void ReleaseBar(Bar bar)
        {
            if (bar == null) return;
            HideBar(bar);
            bar.BoundUnitId = -1;
            bar.LastSeenUpdate = 0;
            freeBars.Add(bar);
        }

        void ReleaseAllBars()
        {
            if (barsByUnitId.Count == 0) return;
            foreach (var kv in barsByUnitId)
                ReleaseBar(kv.Value);
            barsByUnitId.Clear();
        }

        internal void Clear()
        {
            ReleaseAllBars();
            for (int i = 0; i < bars.Count; i++)
            {
                if (bars[i].BoundUnitId < 0)
                    HideBar(bars[i]);
            }
            ClearActivePopups();
            markSources.Clear();
            markSourcesPrepared = false;
            ClearActiveRoundRule();
            roundRulePrepared = false;
            ClearCommandBookSources();
            commandBookSourcesPrepared = false;
            if (phantomIllusionBar != null) HideBar(phantomIllusionBar);
            lastWorld = null;
        }

        internal static bool ShouldShowUnit(Unit unit, Simulation world = null, int viewerTeam = -1, Unit viewer = null) =>
            unit != null && unit.IsAlive
            && (unit.Kind != UnitKind.Objective || unit.Loadout == Loadouts.BigPepsiCanVehicle || unit.Loadout == Loadouts.AngraGrail)
            && (unit.IsTargetable || unit.Kind == UnitKind.Ward || IsGroundedSquash(unit) || IsArmedStrashilkaMine(unit))
            && !unit.IsProtected
            && (!unit.IsCamouflaged || (world != null && (viewer != null
                ? (world.AreAllies(unit, viewer) || !world.IsCamouflagedFrom(unit, viewer))
                : (viewerTeam >= 0 && (unit.Team == viewerTeam || !world.IsCamouflagedFrom(unit, viewerTeam))))));

        static bool IsArmedStrashilkaMine(Unit unit) =>
            unit != null && unit.Loadout == Loadouts.StrashilkaMine
            && StrashilkaMineAbility.Of(unit)?.Stage == StrashilkaMineStage.Armed;

        static bool IsGroundedSquash(Unit unit)
        {
            if (unit == null || unit.Loadout != Loadouts.Squash) return false;
            var sq = SquashAbility.Of(unit);
            return sq != null && (sq.Stage == SquashStage.Armed || sq.Stage == SquashStage.Looking
                || sq.Stage == SquashStage.PreLaunch
                || (sq.IsBigBob && sq.Stage == SquashStage.Slammed));
        }

        static Unit ResolveDrawnUnit(Simulation world, Simulation remote, Unit own, Unit predicted, out Simulation drawnSim) =>
            HudChrome.ResolveDrawnUnit(world, remote, own, predicted, out drawnSim);

        static void HideBar(Bar bar)
        {
            if (bar.Double != null) HideBar(bar.Double);
            bar.LastHp = 0f;
            bar.HasLastHp = false;
            bar.LastDummyDamageTick = -1;
            bar.ShownInfiniteHp = false;
            bar.ShownFakeHealth = false;
            bar.ShownMysteryHp = false;
            bar.ShownHp = -1;
            bar.ShownMaxHp = -1f;
            bar.ShownFraction = -1f;
            bar.ShownBarrier = -1;
            bar.ShownWardSec = -1;
            bar.ShownStrashilkaTenths = -1;
            bar.DamageTrail = 1f;
            bar.PeakStun = 0f;
            bar.ShownStunFraction = -1f;
            bar.ShownSubFraction = -1f;
            bar.ShownName = null;
            bar.ShownMarkTenths = -2;
            bar.ShownMarkLabel = null;
            if (!string.IsNullOrEmpty(bar.ShownMarkStyleClass))
            {
                bar.MarkPill.RemoveFromClassList(bar.ShownMarkStyleClass);
                bar.ShownMarkStyleClass = null;
            }
            bar.ShownStatusKind = 0;
            bar.ShownDefLevel = -1;
            bar.TeamStyle = -1;
            bar.ShownPaletteVersion = -1;
            bar.ShownUiStyle = (HudVisualStyle)255;
            bar.KindStyle = -1;
            bar.StatusStyle = 0;
            bar.SubStyle = 0;
            bar.TremorPill.Reset();
            bar.BleedPill.Reset();
            bar.BurnPill.Reset();
            bar.ShredPill.Reset();
            bar.PagesPill.Reset();
            bar.ShownPos = new Vector2(float.NaN, float.NaN);
            HideCounterBadge(bar);
            HideAmmoDrum(bar);
            HideChargeBar(bar);
            HideRoundRuleMark(bar);
            HideCommandBookBadge(bar);
            bar.PersonalMark?.Hide();
            bar.TargetBlink?.Hide();
            bar.TeamHost?.Hide();
            HideOverheadTimers(bar);
            SetDisplay(bar.BadgesRow, DisplayStyle.None);
            SetDisplay(bar.StacksRow, DisplayStyle.None);
            HideConditionBar(bar);
            HideFirstPersonEffects(bar);
            bar.Eye?.Sync(null, null);
            SetDisplay(bar.Anchor, DisplayStyle.None);
        }

        internal void SyncUnitBar(int index, Simulation world, Simulation remote, Unit own, Unit controlled,
            Unit predicted, Vector2 localPosition, bool showBars, bool showNumbers, float dt)
        {
            EnsureBarCount(index + 1);
            SyncUnitBarCore(bars[index], world, remote, own, controlled, predicted, localPosition, showBars, showNumbers, dt, inFirstPerson: false);
        }

        void SyncUnitBarCore(Bar bar, Simulation world, Simulation remote, Unit own, Unit controlled,
            Unit predicted, Vector2 localPosition, bool showBars, bool showNumbers, float dt, bool inFirstPerson)
        {
            var unit = ResolveDrawnUnit(world, remote, own, predicted, out var drawnSim);
            if (!showBars || !ShouldShowUnit(unit, drawnSim, own?.Team ?? -1, own)
                || ShouldHideBarForLocalIllusion(own, unit)
                || (unit.Loadout == Loadouts.Squash && SquashAbility.Of(unit) is SquashAbility privSq && privSq.IsPrivateHallucination
                    && (own == null || own.Id != privSq.PrivateTargetUnitId || !Simulation.RevealsInvisibleStalkers(own))))
            {
                HideBar(bar);
                return;
            }

            SetDisplay(bar.Anchor, DisplayStyle.Flex);
            // Position outer anchor via transform translate (zero Yoga layout dirties) while inner `.unit-bar`
            // retains USS `translate: -50% -100%` to center horizontally and anchor bottom at headWorld.
            if (float.IsNaN(bar.ShownPos.x)
                || Mathf.Abs(localPosition.x - bar.ShownPos.x) >= 0.25f
                || Mathf.Abs(localPosition.y - bar.ShownPos.y) >= 0.25f)
            {
                bar.ShownPos = localPosition;
                bar.Anchor.style.translate = new Translate(localPosition.x, localPosition.y);
            }

            bool localOwned = own != null && world != null
                && (unit.Id == own.Id || world.GetHero(unit)?.Id == own.Id || unit.PossessedByHeroId == own.Id);
            bool isOwnBar = own != null && (unit.Id == own.Id || (controlled != null && unit.Id == controlled.Id));
            HudChrome.ResolveTeamRelation(unit, own, out bool isAlly, out bool isTeamColorMode);
            bool isWardEnemy = own != null && !unit.IsAlly(own);
            bool disguisedHostile = !isOwnBar && IsLocallyDisguisedAsHostile(own, unit);
            bool perceivedEnemy = isWardEnemy || disguisedHostile;
            // 0 = own (green), 1 = ally (blue), 2 = enemy (red), 3 = ally/own corrupted (HF dark crimson), 4 = enemy corrupted (HF blood crimson).
            bool isCorruptedBar = unit.IsCorruptedOrOwnedByCorrupted;
            int teamStyle = isCorruptedBar
                ? (perceivedEnemy ? 4 : 3)
                : isOwnBar ? 0
                : isTeamColorMode ? (unit.Team == 0 ? 1 : 2)
                : isAlly ? (own == null ? 0 : 1)
                : 2;
            if (disguisedHostile && !isCorruptedBar)
                teamStyle = 2;
            bool hideEnemyHp = perceivedEnemy && unit.Kind != UnitKind.Ward && unit.HidesHealthFromEnemies;
            var settings = GameSettings.Current;
            var activeStyle = HudStyleEngine.ActiveStyle;
            if (bar.TeamStyle != teamStyle
                || bar.ShownPaletteVersion != settings.HealthBarPaletteVersion
                || bar.ShownUiStyle != activeStyle
                || bar.ShownMysteryHp != hideEnemyHp)
            {
                bar.TeamStyle = teamStyle;
                bar.ShownPaletteVersion = settings.HealthBarPaletteVersion;
                bar.ShownUiStyle = activeStyle;
                bar.ShownMysteryHp = hideEnemyHp;
                ApplyBarTeamPalette(bar, teamStyle, settings, hideEnemyHp);
                if (!hideEnemyHp)
                {
                    bar.ShownMaxHp = -1f;
                    bar.ShownHp = -1;
                    bar.ShownFraction = -1f;
                }
            }

            bool isSquash = unit.Loadout == Loadouts.Squash;
            bool isStrashilkaMine = unit.Loadout == Loadouts.StrashilkaMine;
            int kindStyle = (isSquash || isStrashilkaMine) ? 3 : unit.Kind == UnitKind.Ward ? 2 : unit.Kind == UnitKind.Master ? 1 : 0;
            if (bar.KindStyle != kindStyle)
            {
                bar.KindStyle = kindStyle;
                HudChrome.SetClass(bar.Root, "kind-hero", kindStyle == 0);
                HudChrome.SetClass(bar.Root, "kind-master", kindStyle == 1);
                HudChrome.SetClass(bar.Root, "kind-ward", kindStyle == 2);
                HudChrome.SetClass(bar.Root, "kind-squash", kindStyle == 3);
                SetDisplay(bar.HpTrack, kindStyle == 3 ? DisplayStyle.None : DisplayStyle.Flex);
            }

            UpdateFirstPersonEffects(bar, drawnSim, own, unit, inFirstPerson);
            UpdateRoundRuleMark(bar, world, remote, own, unit, dt);
            UpdateConditionBar(bar, drawnSim, own, unit, dt);
            UpdateBadges(bar, world, remote, own, unit);
            UpdateHeaderAndHealth(bar, drawnSim, own, unit, dt, showNumbers, perceivedEnemy);
            UpdateStunBar(bar, unit);
            UpdateSubBar(bar, drawnSim, unit, localOwned, perceivedEnemy);
            UpdateChargeBar(bar, unit, localOwned);
            UpdateAmmoDrum(bar, unit, localOwned, dt);
            UpdateCommandBookBadge(bar, world, remote, own, controlled, unit, dt);
            UpdateSideMarks(bar, drawnSim, unit, own, controlled);
            bar.Eye.Sync(drawnSim, unit);
        }

        void SyncPhantomIllusionBar(Simulation world, Simulation remote, Unit own, IPanel panel, Camera cam, bool showBars, bool showNumbers)
        {
            if (!showBars || own == null || !own.IsAlive || panel == null || cam == null)
            {
                if (phantomIllusionBar != null) HideBar(phantomIllusionBar);
                return;
            }

            LocalIllusionState illState = default;
            bool found = world != null
                && world.TryGetLocalIllusionState(own, out illState)
                && illState.Active && illState.HasPhantomUnit;

            if (!found)
            {
                if (phantomIllusionBar != null) HideBar(phantomIllusionBar);
                return;
            }

            var simForMimic = remote ?? world;
            var mimicked = illState.PhantomMimicUnitId >= 0 ? simForMimic?.GetUnit(illState.PhantomMimicUnitId) : null;
            float phantomHeadH = mimicked != null
                ? Mathf.Clamp(Loadouts.HeadHeight(mimicked.Loadout) * WorldScale.MetersPerUnit + 0.36f, 1.90f, 2.65f)
                : 2.25f;
            var headWorld = WorldScale.ToWorld(illState.PhantomUnitPos) + Vector3.up * phantomHeadH;
            if (!HudChrome.TryWorldToPanel(panel, cam, headWorld, out var panelPt))
            {
                if (phantomIllusionBar != null) SetDisplay(phantomIllusionBar.Anchor, DisplayStyle.None);
                return;
            }

            var bar = phantomIllusionBar ??= CreateBar();
            SetDisplay(bar.Anchor, DisplayStyle.Flex);
            var localPt = container != null ? container.WorldToLocal(panelPt) : panelPt;
            if (illState.PhantomUnitGlitch)
            {
                float jitterX = ((int)(Time.unscaledTime * 54f) & 1) == 0 ? -5.5f : 5.5f;
                localPt.x += jitterX;
            }
            if (float.IsNaN(bar.ShownPos.x)
                || Mathf.Abs(localPt.x - bar.ShownPos.x) >= 0.25f
                || Mathf.Abs(localPt.y - bar.ShownPos.y) >= 0.25f)
            {
                bar.ShownPos = localPt;
                bar.Anchor.style.translate = new Translate(localPt.x, localPt.y);
            }
            bar.Anchor.style.opacity = Mathf.Clamp01(illState.PhantomUnitAlpha);

            var settings = GameSettings.Current;
            var activeStyle = HudStyleEngine.ActiveStyle;
            if (bar.TeamStyle != 2 || bar.ShownPaletteVersion != settings.HealthBarPaletteVersion || bar.ShownUiStyle != activeStyle || bar.ShownMysteryHp)
            {
                bar.TeamStyle = 2;
                bar.ShownPaletteVersion = settings.HealthBarPaletteVersion;
                bar.ShownUiStyle = activeStyle;
                bar.ShownMysteryHp = false;
                ApplyBarTeamPalette(bar, 2, settings, mysteryHp: false);
            }
            if (bar.KindStyle != 0)
            {
                bar.KindStyle = 0;
                HudChrome.SetClass(bar.Root, "kind-hero", true);
                HudChrome.SetClass(bar.Root, "kind-master", false);
                HudChrome.SetClass(bar.Root, "kind-ward", false);
                HudChrome.SetClass(bar.Root, "kind-squash", false);
                SetDisplay(bar.HpTrack, DisplayStyle.Flex);
            }

            string displayName = mimicked != null ? ResolveDisplayName(simForMimic, mimicked) : "НАНАЯ";
            if (string.IsNullOrEmpty(displayName)) displayName = "ВРАГ";
            if (illState.PhantomUnitGlitch)
                displayName = ((int)(Time.unscaledTime * 22f) & 1) == 0 ? "???" : "НАНАЯ";
            float maxHp = mimicked != null && mimicked.MaxHealth > 1f ? mimicked.MaxHealth : 2000f;
            float hp = mimicked != null && mimicked.IsAlive ? Mathf.Clamp(mimicked.Health, 1f, maxHp) : maxHp;
            float frac = Mathf.Clamp01(hp / maxHp);

            if (bar.ShownName != displayName)
            {
                bar.ShownName = displayName;
                bar.NameLabel.text = displayName;
            }
            SetDisplay(bar.NameLabel, DisplayStyle.Flex);
            SetDisplay(bar.HpText, showNumbers ? DisplayStyle.Flex : DisplayStyle.None);
            int hpInt = Mathf.CeilToInt(hp);
            if (showNumbers && hpInt != bar.ShownHp)
            {
                bar.ShownHp = hpInt;
                bar.HpText.text = hpInt.ToString();
            }
            SetDisplay(bar.HeaderRow, DisplayStyle.Flex);
            SetDisplay(bar.BadgesRow, DisplayStyle.None);
            SetDisplay(bar.StacksRow, DisplayStyle.None);

            SetDisplay(bar.StunTrack, DisplayStyle.None);

            // Show authentic hero cast bar (sub-cast) during FakeGank engage windup so the fake lunge feels 100% real!
            if (illState.PhantomUnitCastProgress01 > 0.01f && !illState.PhantomUnitGlitch)
            {
                float castPct = Mathf.Clamp01(illState.PhantomUnitCastProgress01);
                SetDisplay(bar.SubTrack, DisplayStyle.Flex);
                if (bar.SubStyle != 1)
                {
                    bar.SubStyle = 1;
                    HudChrome.SetClass(bar.SubFill, "sub-cast", true);
                    HudChrome.SetClass(bar.SubFill, "sub-charge", false);
                    HudChrome.SetClass(bar.SubFill, "sub-overcharge", false);
                    HudChrome.SetClass(bar.SubFill, "sub-ward", false);
                    HudChrome.SetClass(bar.SubFill, "sub-spirit", false);
                    HudChrome.SetClass(bar.SubFill, "sub-vengeance", false);
                    HudChrome.SetClass(bar.SubFill, "sub-barrier", false);
                    HudChrome.SetClass(bar.SubFill, "sub-ink", false);
                }
                if (bar.SubFill != null && Mathf.Abs(bar.ShownSubFraction - castPct) > 0.005f)
                {
                    bar.ShownSubFraction = castPct;
                    bar.SubFill.style.scale = new Scale(new Vector2(castPct, 1f));
                }
            }
            else
            {
                SetDisplay(bar.SubTrack, DisplayStyle.None);
                bar.ShownSubFraction = -1f;
            }

            if (!Mathf.Approximately(bar.ShownMaxHp, maxHp))
            {
                bar.ShownMaxHp = maxHp;
                bar.HealthBar.SetHealthTicks(maxHp);
            }
            bar.ShownFraction = frac;
            bar.DamageTrail = frac;
            bar.HealthBar.SetFill(frac, frac, 0f, 0f, 0f);
        }

        static bool ShouldHideBarForLocalIllusion(Unit own, Unit target)
        {
            if (own == null || !own.IsAlive || target == null) return false;
            var abs = own.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is ILocalIllusionAbility ill && ill.TryGetLocalIllusionState(own, out var state) && state.Active)
                {
                    if (state.MansionFlashbackActive)
                        return true;
                    if (state.SilhouetteBlend01 > 0.35f && target != own && target.Kind == UnitKind.Hero)
                        return true;
                }
            }
            return false;
        }

        static bool IsLocallyDisguisedAsHostile(Unit own, Unit target) =>
            UnitViews.TryGetLocalHostileDisguise(own, target, out _);

        static void ApplyBarTeamPalette(Bar bar, int teamStyle, GameSettings settings, bool mysteryHp)
        {
            HudChrome.SetClass(bar.Root, "own", teamStyle == 0);
            HudChrome.SetClass(bar.Root, "ally", teamStyle == 1 || teamStyle == 3);
            HudChrome.SetClass(bar.Root, "enemy", teamStyle == 2 || teamStyle == 4);
            HudChrome.SetClass(bar.Root, "hp-mystery", mysteryHp);

            if (teamStyle == 3 || teamStyle == 4)
            {
                var corruptFill = teamStyle == 3
                    ? new Color(0.76f, 0.08f, 0.28f, 1f)
                    : new Color(0.94f, 0.09f, 0.14f, 1f);
                var corruptName = teamStyle == 3
                    ? new Color(1.00f, 0.56f, 0.68f, 1f)
                    : new Color(1.00f, 0.44f, 0.48f, 1f);
                bar.HealthBar.SetColor(mysteryHp ? HudTheme.MysteryHealthFill : corruptFill, literal: true);
                bar.NameLabel.style.color = corruptName;
                return;
            }

            var team = teamStyle == 0 ? HealthBarTeam.Own : teamStyle == 1 ? HealthBarTeam.Ally : HealthBarTeam.Enemy;
            ref readonly var spec = ref HudStyleEngine.Current;
            Color resolved = settings.ResolveHealthBarColor(team, in spec, out bool isCustom);
            bool allyUsesOwn = team == HealthBarTeam.Ally && settings.AllyHealthBarMatchesOwn;

            if (mysteryHp)
            {
                bar.HealthBar.SetColor(HudTheme.MysteryHealthFill, literal: true);
            }
            else if (isCustom)
            {
                bar.HealthBar.SetColor(resolved, literal: true);
            }
            else
            {
                var effectiveTeam = allyUsesOwn ? HealthBarTeam.Own : team;
                Color token = effectiveTeam == HealthBarTeam.Own
                    ? HudTheme.HealthFill
                    : effectiveTeam == HealthBarTeam.Ally ? HudTheme.ManaFill : HudTheme.Enemy;
                bar.HealthBar.SetColor(token, literal: false);
            }

            if (isCustom || allyUsesOwn)
            {
                Color nameColor = HudTheme.Lighten(resolved, 0.62f);
                nameColor.a = 1f;
                bar.NameLabel.style.color = nameColor;
            }
            else
            {
                bar.NameLabel.style.color = StyleKeyword.Null;
            }

            if (team == HealthBarTeam.Own && isCustom)
            {
                Color border = HudTheme.Lighten(resolved, 0.42f);
                border.a = 0.78f;
                HudChrome.BorderColor(bar.HpTrack, border);
            }
            else
            {
                bar.HpTrack.style.borderTopColor = StyleKeyword.Null;
                bar.HpTrack.style.borderBottomColor = StyleKeyword.Null;
                bar.HpTrack.style.borderLeftColor = StyleKeyword.Null;
                bar.HpTrack.style.borderRightColor = StyleKeyword.Null;
            }
        }

        void UpdateBadges(Bar bar, Simulation world, Simulation remote, Unit own, Unit unit)
        {
            bool hasMark = HasAnyTargetMark(world, remote, own, unit, out float markRem, out string markLabel, out string markStyleClass);
            int markTenths = hasMark && markRem > 0.05f ? Mathf.Max(1, Mathf.RoundToInt(markRem * 10f)) : (hasMark ? 0 : -1);
            if (hasMark)
            {
                if (bar.ShownMarkStyleClass != markStyleClass)
                {
                    if (!string.IsNullOrEmpty(bar.ShownMarkStyleClass))
                        bar.MarkPill.RemoveFromClassList(bar.ShownMarkStyleClass);
                    bar.ShownMarkStyleClass = markStyleClass;
                    if (!string.IsNullOrEmpty(markStyleClass))
                        bar.MarkPill.AddToClassList(markStyleClass);
                }
                if (bar.ShownMarkTenths != markTenths || bar.ShownMarkLabel != markLabel)
                {
                    bar.ShownMarkTenths = markTenths;
                    bar.ShownMarkLabel = markLabel;
                    bar.MarkPill.text = markTenths > 0 ? $"{markLabel} {markTenths / 10}.{markTenths % 10}" : markLabel;
                }
                SetDisplay(bar.MarkPill, DisplayStyle.Flex);
            }
            else
            {
                bar.ShownMarkTenths = -1;
                SetDisplay(bar.MarkPill, DisplayStyle.None);
            }

            int statusKind = 0; // 1 = invuln, 2 = parry, 3 = shield, 4 = anti-stun, 5 = evade, 6 = silence
            int defLevel = 0;
            int statusStyle = 0; // 1 = gold, 2 = cyan, 3 = crimson
            if (unit.IsComboProtected)
            {
                statusKind = 1;
                statusStyle = 1;
            }
            else
            {
                DefenseModifier activeDef = null;
                for (int m = 0; m < unit.Modifiers.Count; m++)
                {
                    if (unit.Modifiers[m] is DefenseModifier def && (activeDef == null || def.Level > activeDef.Level))
                        activeDef = def;
                }
                if (activeDef != null)
                {
                    bool parry = activeDef.Parry != ParryKind.None;
                    statusKind = parry ? 2 : 3;
                    defLevel = activeDef.Level > 0 ? activeDef.Level : 0;
                    statusStyle = parry ? 1 : 2;
                }
                else if (unit.IsDirectOnly)
                {
                    statusKind = 5;
                    statusStyle = 2;
                }
                else if (unit.IsSilenced)
                {
                    statusKind = 6;
                    statusStyle = 3;
                }
                else if (unit.IsRooted)
                {
                    statusKind = 7;
                    statusStyle = 3;
                }
            }

            if (statusKind != 0)
            {
                if (bar.ShownStatusKind != statusKind || bar.ShownDefLevel != defLevel)
                {
                    bar.ShownStatusKind = statusKind;
                    bar.ShownDefLevel = defLevel;
                    bar.StatusPill.text = statusKind switch
                    {
                        1 => "НЕУЯЗВИМ",
                        2 => defLevel > 0 ? $"ПАРИР LVL {defLevel}" : "ПАРИР",
                        3 => defLevel > 0 ? $"ЩИТ LVL {defLevel}" : "ЩИТ",
                        5 => "УКЛОН",
                        6 => "НЕМОТА",
                        _ => "ОБЕЗДВИЖЕН",
                    };
                }
                if (bar.StatusStyle != statusStyle)
                {
                    bar.StatusStyle = statusStyle;
                    HudChrome.SetClass(bar.StatusPill, "status-gold", statusStyle == 1);
                    HudChrome.SetClass(bar.StatusPill, "status-cyan", statusStyle == 2);
                    HudChrome.SetClass(bar.StatusPill, "status-crimson", statusStyle == 3);
                }
                SetDisplay(bar.StatusPill, DisplayStyle.Flex);
            }
            else
            {
                SetDisplay(bar.StatusPill, DisplayStyle.None);
            }

            HudModifiers.GetOverheadStacks(unit, own,
                out int tremorStacks, out var tremorIcon,
                out int bleedStacks, out var bleedIcon,
                out int burnStacks, out var burnIcon,
                out int shredStacks, out var shredIcon);
            bool hasTremor = bar.TremorPill.Sync(tremorStacks, tremorIcon);
            bool hasBleed = bar.BleedPill.Sync(bleedStacks, bleedIcon);
            bool hasBurn = bar.BurnPill.Sync(burnStacks, burnIcon);
            bool hasShred = bar.ShredPill.Sync(shredStacks, shredIcon);
            bool hasPages = HudModifiers.TryGetOverheadRippedPages(unit, own,
                out int pageStacks, out int pageMax, out var pageIcon, out int pageTier);
            hasPages = bar.PagesPill.SyncRatio(hasPages ? pageStacks : 0, pageMax, pageIcon, pageTier);

            UpdateCounterBadge(bar, unit, out bool hasCounterBanner, out bool hasCounterStack);
            bool hasTimer = UpdateOverheadTimerBadges(bar, unit, own);
            SetDisplay(bar.BadgesRow, hasMark || statusKind != 0 || hasCounterBanner || hasTimer
                ? DisplayStyle.Flex : DisplayStyle.None);
            SetDisplay(bar.StacksRow, hasTremor || hasBleed || hasBurn || hasShred || hasPages || hasCounterStack
                ? DisplayStyle.Flex : DisplayStyle.None);
        }

        static bool CanAbilityHaveTargetMark(Ability ability)
        {
            if (ability == null) return false;
            var type = ability.GetType();
            if (!AbilityMarkOverrideCache.TryGetValue(type, out bool overrides))
            {
                var method = type.GetMethod(nameof(Ability.HasTargetMark), HasTargetMarkParamTypes);
                overrides = method == null || method.DeclaringType != typeof(Ability);
                AbilityMarkOverrideCache[type] = overrides;
            }
            return overrides;
        }

        void CollectMarkSources(Simulation world, Simulation remote, Unit own)
        {
            markSources.Clear();
            if (world == null) return;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var predictedCaster = units[i];
                if (predictedCaster == null || predictedCaster.Abilities.Count == 0) continue;
                var caster = own != null && predictedCaster.Id == own.Id
                    ? predictedCaster
                    : remote?.GetUnit(predictedCaster.Id) ?? predictedCaster;
                if (caster == null) continue;

                var abilities = caster.Abilities;
                for (int a = 0; a < abilities.Count; a++)
                {
                    var ab = abilities[a];
                    if (CanAbilityHaveTargetMark(ab))
                        markSources.Add(new MarkSource { Caster = caster, Ability = ab, Team = predictedCaster.Team });
                }
            }
        }

        bool HasAnyTargetMark(Simulation world, Simulation remote, Unit own, Unit target,
            out float maxRemaining, out string markLabel, out string markStyleClass)
        {
            maxRemaining = 0f;
            markLabel = "МЕТКА";
            markStyleClass = null;
            if (world == null || target == null) return false;

            if (!markSourcesPrepared)
                CollectMarkSources(world, remote, own);

            bool found = false;
            for (int i = 0; i < markSources.Count; i++)
            {
                var src = markSources[i];
                if (world.AreAllies(src.Caster, target)) continue;
                if (src.Ability.HasTargetMark(src.Caster, target.Id, out float rem))
                {
                    if (!found || rem > maxRemaining)
                    {
                        maxRemaining = rem;
                        markLabel = src.Ability.TargetMarkLabel ?? "МЕТКА";
                        markStyleClass = src.Ability.TargetMarkStyleClass;
                    }
                    found = true;
                }
            }
            return found;
        }

        static string ResolveDisplayName(Simulation sim, Unit unit)
        {
            if (unit == null || unit.Kind == UnitKind.Ward)
                return "";
            if (unit.Loadout == Loadouts.Squash)
                return SquashAbility.Of(unit)?.IsBigBob == true ? "БОЛЬШОЙ БОБ" : "КАБАЧОК";
            if (unit.Loadout == Loadouts.StrashilkaMine)
                return StrashilkaMineAbility.Of(unit)?.HasSquashPayload == true ? "СТРАШИЛКА+" : "СТРАШИЛКА";
            if (unit.Loadout == Loadouts.BigPepsiCanVehicle)
                return "БАНКА ПЕПСИ";
            if (unit.Loadout == Loadouts.AngraGrail)
                return "АНГРА МАЙНЬЮ";
            if (unit.Kind == UnitKind.Summon)
                return "";
            string loadout = unit.Loadout == Loadouts.HeroDecoy
                ? sim?.GetMasterTargetHero(unit)?.Loadout ?? unit.Loadout
                : unit.Loadout;
            if (string.IsNullOrEmpty(loadout))
                return "";
            var vis = HeroVisual.For(loadout);
            string baseName = vis.ShortName ?? vis.Name ?? "";
            return unit.IsCorruptedOrOwnedByCorrupted && !string.IsNullOrEmpty(baseName)
                ? $"ИСК. {baseName}"
                : baseName;
        }

        static readonly string[] IllusionGlitchNames = { "РАЗРЕЗАТЬ", "НАНАЯ", "???" };
        static readonly string[] ParanoiaGlitchNames = { "17 КУСКОВ", "РАЗРЕЗАТЬ", "УБЕЙ" };
        static readonly string[] HostileAlliesGlitchNames = { "ВРАГ", "РАЗРЕЗАТЬ", "УБЕЙ" };

        static bool TryResolveIllusionNameGlitch(Unit own, Unit target, out string glitchedName)
        {
            glitchedName = null;
            if (!Application.isPlaying || own == null || target == null || target == own || target.Kind != UnitKind.Hero)
                return false;
            var abs = own.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is ILocalIllusionAbility ill && ill.TryGetLocalIllusionState(own, out var st))
                {
                    if (st.Active && st.HostileDisguiseUnitId == target.Id)
                    {
                        // During Ally Paranoia, aggressively glitch the disguised ally's nameplate to intrusive kill thoughts.
                        float now = Time.unscaledTime;
                        float phase = now % 1.45f;
                        if (phase < 0.58f)
                        {
                            int pick = Mathf.Abs(Mathf.FloorToInt(now / 1.45f) + target.Id) % ParanoiaGlitchNames.Length;
                            glitchedName = ParanoiaGlitchNames[pick];
                            return true;
                        }
                        return false;
                    }
                    if (st.Active && st.AllAlliesHostile && st.IsUnitDisguisedAsHostile(own, target))
                    {
                        // During HostileAllies, keep real hero name most of the time (so they read like enemies) with brief hostile glitches.
                        float now = Time.unscaledTime + target.Id * 0.73f;
                        float phase = now % 2.35f;
                        if (phase < 0.34f)
                        {
                            int pick = Mathf.Abs(Mathf.FloorToInt(now / 2.35f) + target.Id) % HostileAlliesGlitchNames.Length;
                            glitchedName = HostileAlliesGlitchNames[pick];
                            return true;
                        }
                        return false;
                    }
                    if (own.Casting != null || own.Dash != null || own.IsStunned)
                        return false;
                    if (st.MadnessLevel01 >= 0.50f && !st.MansionFlashbackActive)
                    {
                        float now = Time.unscaledTime;
                        float period = Mathf.Lerp(19.0f, 12.5f, Mathf.Clamp01((st.MadnessLevel01 - 0.50f) / 0.50f));
                        float phase = (now + target.Id * 5.37f) % period;
                        if (phase < 0.32f)
                        {
                            int pick = Mathf.Abs(Mathf.FloorToInt(now / period) + target.Id) % IllusionGlitchNames.Length;
                            glitchedName = IllusionGlitchNames[pick];
                            return true;
                        }
                        return false;
                    }
                }
            }
            return false;
        }

        static void UpdateHeaderAndHealth(Bar bar, Simulation sim, Unit own, Unit unit, float dt, bool showNumbers, bool isEnemy)
        {
            string displayName = ResolveDisplayName(sim, unit);
            if (!string.IsNullOrEmpty(displayName) && TryResolveIllusionNameGlitch(own, unit, out var glitchName))
                displayName = glitchName;
            bool hasName = !string.IsNullOrEmpty(displayName);
            if (hasName)
            {
                if (bar.ShownName != displayName)
                {
                    bar.ShownName = displayName;
                    bar.NameLabel.text = displayName;
                }
                SetDisplay(bar.NameLabel, DisplayStyle.Flex);
            }
            else
            {
                SetDisplay(bar.NameLabel, DisplayStyle.None);
            }

            bool isWard = unit.Kind == UnitKind.Ward;
            bool isSquash = unit.Loadout == Loadouts.Squash;
            bool fakeHealth = Perception.Find(own, PerceptionEffect.Health) != null;
            bool isStrashilkaMine = unit.Loadout == Loadouts.StrashilkaMine;
            bool isNoHpDeployable = isSquash || isStrashilkaMine;
            var hpPool = sim != null ? sim.HealthPoolUnit(unit) : unit;
            float barrierVal = fakeHealth ? 0f : (hpPool != null ? hpPool.Barrier : unit.Barrier);
            float deferredVal = fakeHealth ? 0f : (hpPool != null ? hpPool.DeferredDamage : unit.DeferredDamage);
            float poisonedVal = fakeHealth ? 0f : (hpPool != null ? hpPool.PoisonedHealth : unit.PoisonedHealth);
            float maxHealth = hpPool != null ? hpPool.MaxHealth : unit.MaxHealth;
            float health = HudPerception.Health(sim, own, unit, maxHealth);
            bool hideEnemyHp = isEnemy && !isWard && !isNoHpDeployable && unit.HidesHealthFromEnemies;
            WardModifier wardMod = isWard && !isEnemy ? WardModifier.Of(unit) : null;
            SquashAbility squashMod = isSquash ? SquashAbility.Of(unit) : null;
            StrashilkaMineAbility strashilkaMod = isStrashilkaMine ? StrashilkaMineAbility.Of(unit) : null;
            bool showSquashTimer = squashMod != null && squashMod.LifetimeRemaining > 0f
                && (squashMod.IsBigBob ? squashMod.LifetimeDuration > 0f : (!isEnemy && squashMod.Stage == SquashStage.Armed));
            float timerRemaining = wardMod != null ? wardMod.Remaining
                : (showSquashTimer ? squashMod.LifetimeRemaining : 0f);
            bool showWardTimer = timerRemaining > 0f;
            bool showStrashilkaCharge = strashilkaMod != null && strashilkaMod.Stage == StrashilkaMineStage.Armed;
            bool showHpLabel = !isWard && !isNoHpDeployable && !hideEnemyHp && showNumbers;
            bool showRightLabel = showWardTimer || showStrashilkaCharge || hideEnemyHp || showHpLabel;
            SetDisplay(bar.HpText, showRightLabel ? DisplayStyle.Flex : DisplayStyle.None);
            if (showWardTimer)
            {
                bar.ShownStrashilkaTenths = -1;
                int sec = Mathf.Max(0, Mathf.CeilToInt(timerRemaining));
                if (sec != bar.ShownWardSec)
                {
                    bar.ShownWardSec = sec;
                    bar.ShownHp = -1;
                    bar.HpText.text = $"{sec / 60}:{sec % 60:00}";
                }
            }
            else if (showStrashilkaCharge)
            {
                bar.ShownWardSec = -1;
                int tenths = Mathf.RoundToInt(strashilkaMod.CurrentStunDuration * 10f);
                if (tenths != bar.ShownStrashilkaTenths)
                {
                    bar.ShownStrashilkaTenths = tenths;
                    bar.ShownHp = -1;
                    bar.HpText.text = $"{tenths / 10}.{tenths % 10} с";
                }
            }
            else if (hideEnemyHp)
            {
                bar.ShownWardSec = -1;
                bar.ShownStrashilkaTenths = -1;
                if (bar.ShownHp != -2)
                {
                    bar.ShownHp = -2;
                    bar.ShownBarrier = -1;
                    bar.ShownInfiniteHp = false;
                    bar.HpText.text = "?";
                }
            }
            else if (showHpLabel)
            {
                bar.ShownWardSec = -1;
                bar.ShownStrashilkaTenths = -1;
                int barrier = Mathf.CeilToInt(barrierVal);
                int hp = Mathf.CeilToInt(health);
                bool infiniteHp = sim != null && sim.Dummy.IsInfiniteHpTarget(sim, hpPool);
                if (hp != bar.ShownHp || barrier != bar.ShownBarrier || infiniteHp != bar.ShownInfiniteHp)
                {
                    bar.ShownHp = hp;
                    bar.ShownBarrier = barrier;
                    bar.ShownInfiniteHp = infiniteHp;
                    bar.HpText.text = barrier > 0
                        ? (infiniteHp ? $"{hp}+{barrier} ∞" : $"{hp}+{barrier}")
                        : (infiniteHp ? $"{hp} ∞" : hp.ToString());
                }
            }
            else
            {
                bar.ShownWardSec = -1;
                bar.ShownStrashilkaTenths = -1;
            }
            SetDisplay(bar.HeaderRow, hasName || showRightLabel ? DisplayStyle.Flex : DisplayStyle.None);
            if (isNoHpDeployable) return;
            if (hideEnemyHp)
            {
                if (!Mathf.Approximately(bar.ShownMaxHp, 0f))
                {
                    bar.ShownMaxHp = 0f;
                    bar.HealthBar.SetHealthTicks(0f);
                }
                bar.DamageTrail = 1f;
                bar.ShownFraction = 1f;
                bar.HealthBar.SetFill(1f, 0f, 0f, 0f, 0f);
                return;
            }

            if (!Mathf.Approximately(bar.ShownMaxHp, maxHealth))
            {
                bar.ShownMaxHp = maxHealth;
                bar.HealthBar.SetHealthTicks(maxHealth);
            }

            float fraction = maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
            float barrierFraction = maxHealth > 0f ? Mathf.Clamp01(barrierVal / maxHealth) : 0f;
            float deferredFraction = maxHealth > 0f ? Mathf.Clamp01(deferredVal / maxHealth) : 0f;
            float poisonedFraction = maxHealth > 0f ? Mathf.Clamp01(poisonedVal / maxHealth) : 0f;
            bool fakeToggled = fakeHealth != bar.ShownFakeHealth;
            bar.ShownFakeHealth = fakeHealth;
            if (fakeToggled || bar.ShownFraction < 0f || fraction >= bar.DamageTrail)
                bar.DamageTrail = fraction;
            else
                bar.DamageTrail = Mathf.MoveTowards(bar.DamageTrail, fraction, DamageTrailDecay * dt);

            bar.ShownFraction = fraction;
            bar.HealthBar.SetFill(fraction, bar.DamageTrail, 0f, barrierFraction, deferredFraction, poisonedFraction);
        }

        static void UpdateStunBar(Bar bar, Unit unit)
        {
            if (!unit.IsStunned)
            {
                bar.PeakStun = 0f;
                bar.ShownStunFraction = -1f;
                SetDisplay(bar.StunTrack, DisplayStyle.None);
                return;
            }

            float rem = unit.MaxStunRemaining;
            if (rem > bar.PeakStun) bar.PeakStun = rem;
            float frac = bar.PeakStun > 0.001f ? Mathf.Clamp01(rem / bar.PeakStun) : 1f;
            SetDisplay(bar.StunTrack, DisplayStyle.Flex);
            if (Mathf.Abs(frac - bar.ShownStunFraction) > 0.002f)
            {
                bar.ShownStunFraction = frac;
                bar.StunFill.style.scale = new Scale(new Vector2(frac, 1f));
            }
        }

        static void UpdateSubBar(Bar bar, Simulation sim, Unit unit, bool localOwned, bool isEnemy)
        {
            float subFrac = -1f;
            int subStyle = 0; // 1 = cast, 2 = charge, 3 = overcharge/combo, 4 = allied ward duration

            if (unit.Kind == UnitKind.Ward)
            {
                if (!isEnemy && WardModifier.Of(unit) is WardModifier wm && wm.TotalDuration > 0f && wm.Remaining > 0f)
                {
                    subFrac = Mathf.Clamp01(wm.Remaining / wm.TotalDuration);
                    subStyle = 4;
                }
            }
            else if (unit.Loadout == Loadouts.Squash)
            {
                if (SquashAbility.Of(unit) is SquashAbility sq && sq.LifetimeRemaining > 0f
                    && (sq.IsBigBob ? sq.LifetimeDuration > 0f : (!isEnemy && sq.Stage == SquashStage.Armed)))
                {
                    float maxLife = sq.LifetimeDuration > 0f ? sq.LifetimeDuration : ItemCatalog.SquashLifetime;
                    subFrac = Mathf.Clamp01(sq.LifetimeRemaining / Mathf.Max(0.1f, maxLife));
                    subStyle = 4;
                }
            }
            else if (unit.Loadout == Loadouts.StrashilkaMine)
            {
                if (StrashilkaMineAbility.Of(unit) is StrashilkaMineAbility sm && sm.Stage == StrashilkaMineStage.Armed)
                {
                    float ramp = ItemCatalog.StrashilkaRampDuration;
                    subFrac = ramp > 1e-4f ? Mathf.Clamp01(sm.ArmedElapsed / ramp) : 1f;
                    subStyle = subFrac >= 0.999f ? 3 : 2;
                }
            }
            else if (unit.Casting != null && (!isEnemy || !unit.Casting.HidesCastBarFromEnemies))
            {
                subFrac = unit.Casting.CastFraction(unit);
                subStyle = 1;
            }
            else if (localOwned && sim != null && sim.TryGetResourceBar(unit, out var res) && res.Max > 0f && res.Style is not (ResourceBarStyle.Seals or ResourceBarStyle.Eye))
            {
                subFrac = Mathf.Clamp01(res.Value / res.Max);
                subStyle = res.Style == ResourceBarStyle.Ink ? 8
                    : res.Style == ResourceBarStyle.Barrier ? 7
                    : res.Style == ResourceBarStyle.Vengeance ? 6
                    : res.Style == ResourceBarStyle.FightingSpirit ? 5
                    : res.Style == ResourceBarStyle.Charge || res.Style == ResourceBarStyle.Harmony || res.Style == ResourceBarStyle.Tohno || res.Style == ResourceBarStyle.TimedWindow ? 2 : 3;
            }

            if (subFrac < 0f)
            {
                SetDisplay(bar.SubTrack, DisplayStyle.None);
                bar.ShownSubFraction = -1f;
                return;
            }

            SetDisplay(bar.SubTrack, DisplayStyle.Flex);
            if (bar.SubStyle != subStyle)
            {
                bar.SubStyle = subStyle;
                HudChrome.SetClass(bar.SubFill, "sub-cast", subStyle == 1);
                HudChrome.SetClass(bar.SubFill, "sub-charge", subStyle == 2);
                HudChrome.SetClass(bar.SubFill, "sub-overcharge", subStyle == 3);
                HudChrome.SetClass(bar.SubFill, "sub-ward", subStyle == 4);
                HudChrome.SetClass(bar.SubFill, "sub-spirit", subStyle == 5);
                HudChrome.SetClass(bar.SubFill, "sub-vengeance", subStyle == 6);
                HudChrome.SetClass(bar.SubFill, "sub-barrier", subStyle == 7);
                HudChrome.SetClass(bar.SubFill, "sub-ink", subStyle == 8);
            }
            if (Mathf.Abs(subFrac - bar.ShownSubFraction) > 0.002f)
            {
                bar.ShownSubFraction = subFrac;
                bar.SubFill.style.scale = new Scale(new Vector2(subFrac, 1f));
            }
        }

        void SpawnDamagePopup(Vector3 headWorld, int damage)
        {
            if (popups.Count == 0) return;
            var pop = NextPopup();
            pop.Active = true;
            pop.UnitId = -1;
            pop.IsCallout = false;
            pop.Elapsed = 0f;
            pop.WorldOrigin = headWorld + Vector3.up * 0.16f;
            pop.ShownPos = new Vector2(float.NaN, float.NaN);
            pop.DriftX = ((popupCursor % 5) - 2) * 7f;

            var lbl = pop.Label;
            lbl.text = $"-{damage}";
            ResetPopupClasses(lbl);
            lbl.AddToClassList("pop-damage");
            if (damage >= 250) lbl.AddToClassList("pop-heavy");
            pop.ShownOpacity = 1f;
            lbl.style.opacity = 1f;
            SetPopupScale(pop, 1f);
            SetDisplay(pop.Anchor, DisplayStyle.Flex);
        }

        void SpawnCalloutPopup(CombatCallout callout)
        {
            if (popups.Count == 0) return;

            if (callout.Kind == CombatCalloutKind.Clash)
            {
                for (int i = 0; i < popups.Count; i++)
                {
                    var existing = popups[i];
                    if (existing.Active && existing.IsCallout && existing.Kind == CombatCalloutKind.Clash
                        && existing.Elapsed < 0.12f
                        && (existing.WorldOrigin - callout.WorldPosition).sqrMagnitude <= 3.24f)
                    {
                        existing.WorldOrigin = (existing.WorldOrigin + callout.WorldPosition) * 0.5f;
                        return;
                    }
                }
            }
            else if (callout.Kind == CombatCalloutKind.PerfectParry)
            {
                for (int i = 0; i < popups.Count; i++)
                {
                    var existing = popups[i];
                    if (existing.Active && existing.IsCallout && existing.UnitId == callout.UnitId
                        && (existing.Kind == CombatCalloutKind.Block || existing.Kind == CombatCalloutKind.Parry)
                        && existing.Elapsed < 0.08f)
                    {
                        existing.Active = false;
                        SetDisplay(existing.Anchor, DisplayStyle.None);
                    }
                }
            }

            var pop = NextPopup();
            pop.Active = true;
            pop.UnitId = callout.UnitId;
            pop.IsCallout = true;
            pop.Kind = callout.Kind;
            pop.Elapsed = 0f;
            pop.WorldOrigin = callout.WorldPosition + Vector3.up * 0.25f;
            pop.ShownPos = new Vector2(float.NaN, float.NaN);
            pop.DriftX = 0f;

            var lbl = pop.Label;
            ResetPopupClasses(lbl);
            CombatCalloutText.Apply(lbl, callout.Kind);
            pop.ShownOpacity = 1f;
            lbl.style.opacity = 1f;
            SetPopupScale(pop, callout.Kind == CombatCalloutKind.PerfectParry ? 1.36f : 1f);
            SetDisplay(pop.Anchor, DisplayStyle.Flex);
        }

        static void SetPopupScale(Popup pop, float scale)
        {
            if (Mathf.Abs(scale - pop.ShownScale) <= 0.004f) return;
            pop.ShownScale = scale;
            pop.Anchor.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        Popup NextPopup()
        {
            for (int i = 0; i < popups.Count; i++)
            {
                int idx = (popupCursor + i) % popups.Count;
                if (!popups[idx].Active)
                {
                    popupCursor = (idx + 1) % popups.Count;
                    return popups[idx];
                }
            }
            var oldest = popups[popupCursor];
            popupCursor = (popupCursor + 1) % popups.Count;
            return oldest;
        }

        static void ResetPopupClasses(Label lbl)
        {
            lbl.RemoveFromClassList("pop-damage");
            lbl.RemoveFromClassList("pop-heavy");
            lbl.RemoveFromClassList("pop-parry");
            lbl.RemoveFromClassList("pop-block");
            lbl.RemoveFromClassList("pop-pierce");
            lbl.RemoveFromClassList("pop-clash");
            lbl.RemoveFromClassList("pop-tremor");
            lbl.RemoveFromClassList("pop-ward-alert");
            lbl.RemoveFromClassList("pop-headshot");
            lbl.RemoveFromClassList("pop-perfect");
        }

        void UpdatePopups(IPanel panel, Camera cam, float dt)
        {
            for (int i = 0; i < popups.Count; i++)
            {
                var pop = popups[i];
                if (!pop.Active) continue;
                bool isWardAlert = pop.IsCallout && pop.Kind == CombatCalloutKind.WardDestroyed;
                bool isPerfect = pop.IsCallout && pop.Kind == CombatCalloutKind.PerfectParry;
                float duration = isWardAlert ? WardAlertDuration : isPerfect ? PerfectParryDuration : PopupDuration;
                pop.Elapsed += dt;
                if (pop.Elapsed >= duration)
                {
                    pop.Active = false;
                    SetDisplay(pop.Anchor, DisplayStyle.None);
                    continue;
                }

                if (!HudChrome.TryWorldToPanel(panel, cam, pop.WorldOrigin, out var pt))
                {
                    SetDisplay(pop.Anchor, DisplayStyle.None);
                    continue;
                }

                SetDisplay(pop.Anchor, DisplayStyle.Flex);
                float u = Mathf.Clamp01(pop.Elapsed / duration);
                float lift = isWardAlert
                    ? 14f * (1f - (1f - Mathf.Min(1f, u * 3f)) * (1f - Mathf.Min(1f, u * 3f))) + Mathf.Sin(pop.Elapsed * 14f) * 3.5f * (1f - u)
                    : isPerfect
                        ? 46f * (1f - (1f - u) * (1f - u))
                        : 40f * (1f - (1f - u) * (1f - u));
                if (isPerfect)
                {
                    float punchT = Mathf.Clamp01(pop.Elapsed / 0.15f);
                    float ease = 1f - (1f - punchT) * (1f - punchT);
                    SetPopupScale(pop, Mathf.Lerp(1.36f, 1.0f, ease));
                }
                var localPt = combatTextContainer != null ? combatTextContainer.WorldToLocal(pt) : pt;
                var pos = new Vector2(localPt.x + pop.DriftX * u, localPt.y - lift);
                if (float.IsNaN(pop.ShownPos.x)
                    || Mathf.Abs(pos.x - pop.ShownPos.x) >= 0.25f
                    || Mathf.Abs(pos.y - pop.ShownPos.y) >= 0.25f)
                {
                    pop.ShownPos = pos;
                    pop.Anchor.style.translate = new Translate(pos.x, pos.y);
                }
                float alpha = u < 0.62f ? 1f : Mathf.Clamp01((1f - u) / 0.38f);
                if (Mathf.Abs(alpha - pop.ShownOpacity) > 0.005f)
                {
                    pop.ShownOpacity = alpha;
                    pop.Label.style.opacity = alpha;
                }
            }
        }

        void ClearActivePopups()
        {
            for (int i = 0; i < popups.Count; i++)
            {
                if (!popups[i].Active) continue;
                popups[i].Active = false;
                SetDisplay(popups[i].Anchor, DisplayStyle.None);
            }
        }

        Bar CreateBar()
        {
            // Do not set UsageHints.GroupTransform here: `.unit-bar` uses percentage `translate: -50% -100%`
            // over dynamic-height rows (badges/header/sub-bar/Eye) + custom GradientBar meshes; in Unity 6
            // UI Toolkit, GroupTransform leaves static HpTrack quads stuck at stale Y offsets when height changes.
            var anchor = new VisualElement { pickingMode = PickingMode.Ignore };
            anchor.style.position = Position.Absolute;
            anchor.style.left = 0f;
            anchor.style.top = 0f;
            anchor.style.display = DisplayStyle.None;

            var root = new VisualElement { pickingMode = PickingMode.Ignore };
            root.AddToClassList("unit-bar");

            var badges = new VisualElement { pickingMode = PickingMode.Ignore };
            badges.AddToClassList("world-badges");
            var mark = new Label("МЕТКА") { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("world-pill");
            mark.AddToClassList("world-mark");
            mark.style.display = DisplayStyle.None;
            var status = new Label { pickingMode = PickingMode.Ignore };
            status.AddToClassList("world-pill");
            status.AddToClassList("world-status");
            status.style.display = DisplayStyle.None;
            badges.Add(mark);
            badges.Add(status);
            badges.style.display = DisplayStyle.None;

            var stacks = new VisualElement { pickingMode = PickingMode.Ignore };
            stacks.AddToClassList("world-stacks");
            var tremorPill = new StackPill("world-tremor");
            var bleedPill = new StackPill("world-bleed");
            var burnPill = new StackPill("world-burn");
            var shredPill = new StackPill("world-shred");
            var pagesPill = new StackPill("world-pages");
            stacks.Add(tremorPill.Root); stacks.Add(bleedPill.Root); stacks.Add(burnPill.Root); stacks.Add(shredPill.Root); stacks.Add(pagesPill.Root);
            stacks.style.display = DisplayStyle.None;

            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("world-bar-header");
            var nameLbl = new Label { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("unit-bar-name");
            var hpText = new Label { pickingMode = PickingMode.Ignore };
            hpText.AddToClassList("unit-bar-hp");
            header.Add(nameLbl);
            header.Add(hpText);
            header.style.display = DisplayStyle.None;

            var stunTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            stunTrack.AddToClassList("world-stun-track");
            stunTrack.style.display = DisplayStyle.None;
            var stunFill = new VisualElement { pickingMode = PickingMode.Ignore };
            stunFill.usageHints |= UsageHints.DynamicTransform;
            stunFill.AddToClassList("world-stun-fill");
            stunTrack.Add(stunFill);

            var hpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            hpTrack.AddToClassList("world-hp-track");
            var healthBar = new GradientBar();
            hpTrack.Add(healthBar);

            var subTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            subTrack.AddToClassList("world-sub-track");
            subTrack.style.display = DisplayStyle.None;
            var subFill = new VisualElement { pickingMode = PickingMode.Ignore };
            subFill.usageHints |= UsageHints.DynamicTransform;
            subFill.AddToClassList("world-sub-fill");
            subTrack.Add(subFill);

            root.Add(badges);
            root.Add(stacks);
            root.Add(header);
            root.Add(stunTrack);
            root.Add(hpTrack);
            root.Add(subTrack);
            anchor.Add(root);
            container?.Add(anchor);

            var created = new Bar
            {
                Anchor = anchor,
                Root = root,
                BadgesRow = badges,
                StacksRow = stacks,
                MarkPill = mark,
                StatusPill = status,
                TremorPill = tremorPill,
                BleedPill = bleedPill,
                BurnPill = burnPill,
                ShredPill = shredPill,
                PagesPill = pagesPill,
                HeaderRow = header,
                NameLabel = nameLbl,
                HpText = hpText,
                StunTrack = stunTrack,
                StunFill = stunFill,
                HpTrack = hpTrack,
                HealthBar = healthBar,
                SubTrack = subTrack,
                SubFill = subFill,
                Eye = new EyeStrip(root),
            };
            InitRoundRuleMark(created);
            InitConditionBar(created);
            InitCounterBadge(created);
            InitAmmoDrum(created);
            created.SideMarks = new VisualElement { pickingMode = PickingMode.Ignore };
            created.SideMarks.AddToClassList("world-side-marks");
            root.Add(created.SideMarks);
            InitCommandBookBadge(created);
            InitChargeBar(created);
            return created;
        }
    }
}
