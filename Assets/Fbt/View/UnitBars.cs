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
        const float DamageTrailDecay = 0.8f;

        sealed partial class Bar
        {
            public VisualElement Root;
            public VisualElement BadgesRow;
            public Label MarkPill, StatusPill;
            public VisualElement TremorPill, TremorIcon;
            public Label TremorLabel;
            public VisualElement BleedPill, BleedIcon;
            public Label BleedLabel;
            public VisualElement HeaderRow;
            public Label NameLabel, HpText;
            public VisualElement StunTrack, StunFill;
            public VisualElement HpTrack;
            public GradientBar HealthBar;
            public VisualElement SubTrack, SubFill;

            public float ShownFraction = -1f;
            public int ShownHp = -1;
            public int ShownBarrier = -1;
            public float ShownMaxHp = -1f;
            public float DamageTrail = 1f;
            public float PeakStun;
            public float ShownSubFraction = -1f;
            public float LastHp;
            public bool HasLastHp;
            public long LastDummyDamageTick = -1;
            public bool ShownInfiniteHp;
            public Vector2 ShownPos = new Vector2(float.NaN, float.NaN);
            public string ShownName;
            public int ShownMarkTenths = -2;
            public int ShownStatusKind;
            public int ShownDefLevel = -1;
            public int ShownTremorStacks = -1;
            public Texture2D ShownTremorIcon;
            public int ShownBleedStacks = -1;
            public Texture2D ShownBleedIcon;
            public int TeamStyle = -1;
            public int KindStyle = -1;
            public int StatusStyle;
            public int SubStyle;
        }

        sealed class Popup
        {
            public Label Label;
            public bool Active;
            public CombatCalloutKind Kind;
            public bool IsCallout;
            public Vector3 WorldOrigin;
            public Vector2 ShownPos = new Vector2(float.NaN, float.NaN);
            public float Elapsed;
            public float DriftX;
        }

        readonly VisualElement container;
        readonly VisualElement combatTextContainer;
        readonly List<Bar> bars = new List<Bar>();
        readonly List<Popup> popups = new List<Popup>(MaxPopups);
        readonly List<CombatCallout> calloutBuffer = new List<CombatCallout>(16);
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
                    var lbl = new Label { pickingMode = PickingMode.Ignore };
                    lbl.AddToClassList("combat-pop");
                    lbl.style.display = DisplayStyle.None;
                    combatTextContainer.Add(lbl);
                    popups.Add(new Popup { Label = lbl });
                }
            }
        }

        public void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views) =>
            Update(panel, world, remote, own, views, controlled: own, lobbyHidden: false);

        internal void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views, Unit controlled, bool lobbyHidden)
        {
            var settings = GameSettings.Current;
            bool showBars = settings.ShowHealthBars && !lobbyHidden;
            bool showNumbers = settings.ShowBarNumbers;
            bool showPopups = settings.ShowCombatText && !lobbyHidden && combatTextContainer != null;
            if (container != null)
                container.style.display = showBars ? DisplayStyle.Flex : DisplayStyle.None;
            if (combatTextContainer != null)
                combatTextContainer.style.display = showPopups ? DisplayStyle.Flex : DisplayStyle.None;

            var cam = Camera.main;
            float dt = world != null && world.Paused ? 0f : Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime * 0.25f);
            if (views != null)
            {
                views.ConsumeCallouts(calloutBuffer);
                if (showPopups && cam != null && panel != null)
                {
                    for (int i = 0; i < calloutBuffer.Count; i++)
                        SpawnCalloutPopup(calloutBuffer[i]);
                }
            }

            int count = !lobbyHidden && world != null && panel != null && cam != null && views != null ? world.Units.Count : 0;
            EnsureBarCount(count);

            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                var predicted = i < count ? world.Units[i] : null;
                var unit = ResolveDrawnUnit(world, remote, own, predicted, out var drawnSim);
                if (!ShouldShowUnit(unit, drawnSim, own?.Team ?? -1))
                {
                    HideBar(bar);
                    continue;
                }

                bool anchored = views.TryGetHudAnchor(unit.Id, out _, out var headWorld);
                if (anchored && showPopups)
                {
                    if (bar.HasLastHp && world.Dummy.IsInfiniteHpTarget(world, unit)
                        && unit.Health <= 1.01f && bar.LastHp <= 1.01f
                        && unit.LastDamagedTick > bar.LastDummyDamageTick && unit.LastDamagedTick >= 0)
                    {
                        bar.LastDummyDamageTick = unit.LastDamagedTick;
                        int dummyDmg = Mathf.RoundToInt(world.Dummy.LastHitDamage);
                        if (dummyDmg > 0) SpawnDamagePopup(headWorld, dummyDmg);
                    }
                    else
                    {
                        if (bar.HasLastHp && unit.Health < bar.LastHp - 0.5f)
                        {
                            int dmg = Mathf.RoundToInt(bar.LastHp - unit.Health);
                            if (dmg > 0) SpawnDamagePopup(headWorld, dmg);
                        }
                        bar.LastDummyDamageTick = unit.LastDamagedTick;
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
                    bar.Root.style.display = DisplayStyle.None;
                    continue;
                }

                if (!HudChrome.TryWorldToPanel(panel, cam, headWorld, out var panelPt))
                {
                    bar.Root.style.display = DisplayStyle.None;
                    continue;
                }

                var localPt = container != null ? container.WorldToLocal(panelPt) : panelPt;
                SyncUnitBar(i, world, remote, own, controlled, predicted, localPt, showBars: true, showNumbers, dt);
            }

            if (showPopups && cam != null && panel != null)
                UpdatePopups(panel, cam, dt);
            else if (!showPopups)
                ClearActivePopups();
        }

        internal void EnsureBarCount(int count)
        {
            while (bars.Count < count) bars.Add(CreateBar());
        }

        internal static bool ShouldShowUnit(Unit unit, Simulation world = null, int viewerTeam = -1) =>
            unit != null && unit.IsAlive && (unit.IsTargetable || unit.Kind == UnitKind.Ward) && !unit.IsProtected
            && (!unit.IsCamouflaged || (world != null && viewerTeam >= 0 && unit.Team != viewerTeam && !world.IsCamouflagedFrom(unit, viewerTeam)));

        static Unit ResolveDrawnUnit(Simulation world, Simulation remote, Unit own, Unit predicted, out Simulation drawnSim) =>
            HudChrome.ResolveDrawnUnit(world, remote, own, predicted, out drawnSim);

        static void HideBar(Bar bar)
        {
            bar.HasLastHp = false;
            bar.LastDummyDamageTick = -1;
            bar.ShownInfiniteHp = false;
            bar.ShownBarrier = -1;
            bar.PeakStun = 0f;
            bar.ShownTremorStacks = -1;
            bar.ShownBleedStacks = -1;
            bar.ShownPos = new Vector2(float.NaN, float.NaN);
            bar.Root.style.display = DisplayStyle.None;
        }

        internal void SyncUnitBar(int index, Simulation world, Simulation remote, Unit own, Unit controlled,
            Unit predicted, Vector2 localPosition, bool showBars, bool showNumbers, float dt)
        {
            EnsureBarCount(index + 1);
            var bar = bars[index];
            var unit = ResolveDrawnUnit(world, remote, own, predicted, out var drawnSim);
            if (!showBars || !ShouldShowUnit(unit, drawnSim, own?.Team ?? -1))
            {
                HideBar(bar);
                return;
            }

            bar.Root.style.display = DisplayStyle.Flex;
            // Position via left/top so USS `translate: -50% -100%` centers horizontally and anchors bottom at headWorld.
            if (float.IsNaN(bar.ShownPos.x) || (localPosition - bar.ShownPos).sqrMagnitude >= 0.01f)
            {
                bar.ShownPos = localPosition;
                bar.Root.style.left = localPosition.x;
                bar.Root.style.top = localPosition.y;
            }

            bool localOwned = own != null && world != null
                && (unit.Id == own.Id || world.GetHero(unit)?.Id == own.Id);
            bool isOwnBar = own != null && (unit.Id == own.Id || (controlled != null && unit.Id == controlled.Id));
            bool isEnemy = own != null && unit.Team != own.Team;
            int teamStyle = isOwnBar ? 0 : !isEnemy ? 1 : 2;
            if (bar.TeamStyle != teamStyle)
            {
                bar.TeamStyle = teamStyle;
                bar.Root.EnableInClassList("own", teamStyle == 0);
                bar.Root.EnableInClassList("ally", teamStyle == 1);
                bar.Root.EnableInClassList("enemy", teamStyle == 2);
                bar.HealthBar.SetColor(teamStyle == 0 ? HudTheme.HealthFill : teamStyle == 1 ? HudTheme.ManaFill : HudTheme.Enemy);
            }

            int kindStyle = unit.Kind == UnitKind.Ward ? 2 : unit.Kind == UnitKind.Master ? 1 : 0;
            if (bar.KindStyle != kindStyle)
            {
                bar.KindStyle = kindStyle;
                bar.Root.EnableInClassList("kind-hero", kindStyle == 0);
                bar.Root.EnableInClassList("kind-master", kindStyle == 1);
                bar.Root.EnableInClassList("kind-ward", kindStyle == 2);
            }

            UpdateBadges(bar, world, remote, own, unit);
            UpdateHeaderAndHealth(bar, drawnSim, unit, dt, showNumbers);
            UpdateStunBar(bar, unit);
            UpdateSubBar(bar, drawnSim, unit, localOwned);
        }

        static void UpdateBadges(Bar bar, Simulation world, Simulation remote, Unit own, Unit unit)
        {
            bool hasMark = HasAnyTargetMark(world, remote, own, unit, out float markRem);
            int markTenths = hasMark && markRem > 0.05f ? Mathf.Max(1, Mathf.RoundToInt(markRem * 10f)) : (hasMark ? 0 : -1);
            if (hasMark)
            {
                if (bar.ShownMarkTenths != markTenths)
                {
                    bar.ShownMarkTenths = markTenths;
                    bar.MarkPill.text = markTenths > 0 ? $"МЕТКА {markTenths / 10}.{markTenths % 10}" : "МЕТКА";
                }
                bar.MarkPill.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.ShownMarkTenths = -1;
                bar.MarkPill.style.display = DisplayStyle.None;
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
                        _ => "НЕМОТА",
                    };
                }
                if (bar.StatusStyle != statusStyle)
                {
                    bar.StatusStyle = statusStyle;
                    bar.StatusPill.EnableInClassList("status-gold", statusStyle == 1);
                    bar.StatusPill.EnableInClassList("status-cyan", statusStyle == 2);
                    bar.StatusPill.EnableInClassList("status-crimson", statusStyle == 3);
                }
                bar.StatusPill.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.StatusPill.style.display = DisplayStyle.None;
            }

            var tremor = TremorModifier.Of(unit);
            int tremorStacks = tremor != null && tremor.Stacks > 0 ? tremor.Stacks : 0;
            if (tremorStacks > 0)
            {
                var tremorIcon = AbilityVisual.VespaTremorIconFor(tremor);
                if (bar.ShownTremorIcon != tremorIcon)
                {
                    bar.ShownTremorIcon = tremorIcon;
                    bar.TremorIcon.style.backgroundImage = tremorIcon != null
                        ? new StyleBackground(tremorIcon)
                        : new StyleBackground(StyleKeyword.None);
                    bar.TremorIcon.style.display = tremorIcon != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (bar.ShownTremorStacks != tremorStacks)
                {
                    bar.ShownTremorStacks = tremorStacks;
                    bar.TremorLabel.text = tremorStacks.ToString();
                }
                bar.TremorPill.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.ShownTremorStacks = 0;
                bar.TremorPill.style.display = DisplayStyle.None;
            }

            var bleed = VespaBleedModifier.Of(unit);
            int bleedStacks = bleed != null && bleed.Stacks > 0 ? bleed.Stacks : 0;
            if (bleedStacks > 0)
            {
                var bleedIcon = AbilityVisual.VespaBleedIcon;
                if (bar.ShownBleedIcon != bleedIcon)
                {
                    bar.ShownBleedIcon = bleedIcon;
                    bar.BleedIcon.style.backgroundImage = bleedIcon != null
                        ? new StyleBackground(bleedIcon)
                        : new StyleBackground(StyleKeyword.None);
                    bar.BleedIcon.style.display = bleedIcon != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (bar.ShownBleedStacks != bleedStacks)
                {
                    bar.ShownBleedStacks = bleedStacks;
                    bar.BleedLabel.text = bleedStacks.ToString();
                }
                bar.BleedPill.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.ShownBleedStacks = 0;
                bar.BleedPill.style.display = DisplayStyle.None;
            }

            bool hasCounter = UpdateCounterBadge(bar, unit);
            bar.BadgesRow.style.display = hasMark || statusKind != 0 || tremorStacks > 0 || bleedStacks > 0 || hasCounter
                ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static bool HasAnyTargetMark(Simulation world, Simulation remote, Unit own, Unit target, out float maxRemaining)
        {
            maxRemaining = 0f;
            bool found = false;
            if (world == null || target == null) return false;

            for (int i = 0; i < world.Units.Count; i++)
            {
                var predictedCaster = world.Units[i];
                if (predictedCaster == null || predictedCaster.Team == target.Team) continue;
                var caster = own != null && predictedCaster.Id == own.Id
                    ? predictedCaster
                    : remote?.GetUnit(predictedCaster.Id) ?? predictedCaster;
                if (caster == null) continue;

                for (int a = 0; a < caster.Abilities.Count; a++)
                {
                    if (caster.Abilities[a].HasTargetMark(caster, target.Id, out float rem))
                    {
                        found = true;
                        if (rem > maxRemaining) maxRemaining = rem;
                    }
                }
            }
            return found;
        }

        static string ResolveDisplayName(Simulation sim, Unit unit)
        {
            if (unit == null || unit.Kind == UnitKind.Ward || unit.Kind == UnitKind.Summon)
                return "";
            string loadout = unit.Loadout == Loadouts.HeroDecoy
                ? sim?.GetHero(unit)?.Loadout ?? unit.Loadout
                : unit.Loadout;
            if (string.IsNullOrEmpty(loadout))
                return "";
            var vis = HeroVisual.For(loadout);
            return vis.ShortName ?? vis.Name ?? "";
        }

        static void UpdateHeaderAndHealth(Bar bar, Simulation sim, Unit unit, float dt, bool showNumbers)
        {
            string displayName = ResolveDisplayName(sim, unit);
            bool hasName = !string.IsNullOrEmpty(displayName);
            if (hasName)
            {
                if (bar.ShownName != displayName)
                {
                    bar.ShownName = displayName;
                    bar.NameLabel.text = displayName;
                }
                bar.NameLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.NameLabel.style.display = DisplayStyle.None;
            }

            bool showHpLabel = showNumbers && unit.Kind != UnitKind.Ward;
            bar.HpText.style.display = showHpLabel ? DisplayStyle.Flex : DisplayStyle.None;
            int barrier = Mathf.CeilToInt(unit.Barrier);
            if (showHpLabel)
            {
                int hp = Mathf.CeilToInt(unit.Health);
                bool infiniteHp = sim != null && sim.Dummy.IsInfiniteHpTarget(sim, unit);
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
            bar.HeaderRow.style.display = hasName || showHpLabel ? DisplayStyle.Flex : DisplayStyle.None;

            if (!Mathf.Approximately(bar.ShownMaxHp, unit.MaxHealth))
            {
                bar.ShownMaxHp = unit.MaxHealth;
                bar.HealthBar.SetHealthTicks(unit.MaxHealth);
            }

            float fraction = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
            float barrierFraction = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Barrier / unit.MaxHealth) : 0f;
            if (bar.ShownFraction < 0f || fraction >= bar.DamageTrail)
                bar.DamageTrail = fraction;
            else
                bar.DamageTrail = Mathf.MoveTowards(bar.DamageTrail, fraction, DamageTrailDecay * dt);

            bar.ShownFraction = fraction;
            bar.HealthBar.SetFill(fraction, bar.DamageTrail, 0f, barrierFraction);
        }

        static void UpdateStunBar(Bar bar, Unit unit)
        {
            if (!unit.IsStunned)
            {
                bar.PeakStun = 0f;
                bar.StunTrack.style.display = DisplayStyle.None;
                return;
            }

            float rem = unit.MaxStunRemaining;
            if (rem > bar.PeakStun) bar.PeakStun = rem;
            float frac = bar.PeakStun > 0.001f ? Mathf.Clamp01(rem / bar.PeakStun) : 1f;
            bar.StunTrack.style.display = DisplayStyle.Flex;
            bar.StunFill.style.scale = new Scale(new Vector2(frac, 1f));
        }

        static void UpdateSubBar(Bar bar, Simulation sim, Unit unit, bool localOwned)
        {
            float subFrac = -1f;
            int subStyle = 0; // 1 = cast, 2 = charge, 3 = overcharge/combo

            if (unit.Casting != null)
            {
                subFrac = unit.Casting.CastFraction(unit);
                subStyle = 1;
            }
            else if (localOwned && sim != null && sim.TryGetResourceBar(unit, out var res) && res.Max > 0f && res.Style != ResourceBarStyle.Seals)
            {
                subFrac = Mathf.Clamp01(res.Value / res.Max);
                subStyle = res.Style == ResourceBarStyle.Charge || res.Style == ResourceBarStyle.Harmony ? 2 : 3;
            }

            if (subFrac < 0f)
            {
                bar.SubTrack.style.display = DisplayStyle.None;
                bar.ShownSubFraction = -1f;
                return;
            }

            bar.SubTrack.style.display = DisplayStyle.Flex;
            if (bar.SubStyle != subStyle)
            {
                bar.SubStyle = subStyle;
                bar.SubFill.EnableInClassList("sub-cast", subStyle == 1);
                bar.SubFill.EnableInClassList("sub-charge", subStyle == 2);
                bar.SubFill.EnableInClassList("sub-overcharge", subStyle == 3);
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
            lbl.style.opacity = 1f;
            lbl.style.display = DisplayStyle.Flex;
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

            var pop = NextPopup();
            pop.Active = true;
            pop.IsCallout = true;
            pop.Kind = callout.Kind;
            pop.Elapsed = 0f;
            pop.WorldOrigin = callout.WorldPosition + Vector3.up * 0.25f;
            pop.ShownPos = new Vector2(float.NaN, float.NaN);
            pop.DriftX = 0f;

            var lbl = pop.Label;
            ResetPopupClasses(lbl);
            switch (callout.Kind)
            {
                case CombatCalloutKind.Parry:
                    lbl.text = "ПАРИРОВАНИЕ!";
                    lbl.AddToClassList("pop-parry");
                    break;
                case CombatCalloutKind.Block:
                    lbl.text = "БЛОК";
                    lbl.AddToClassList("pop-block");
                    break;
                case CombatCalloutKind.Pierce:
                    lbl.text = "ПРОБИТИЕ!";
                    lbl.AddToClassList("pop-pierce");
                    break;
                case CombatCalloutKind.TremorBurst:
                    lbl.text = "TREMOR BURST!";
                    lbl.AddToClassList("pop-tremor");
                    break;
                default:
                    lbl.text = "КЛЭШ!";
                    lbl.AddToClassList("pop-clash");
                    break;
            }
            lbl.style.opacity = 1f;
            lbl.style.display = DisplayStyle.Flex;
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
        }

        void UpdatePopups(IPanel panel, Camera cam, float dt)
        {
            for (int i = 0; i < popups.Count; i++)
            {
                var pop = popups[i];
                if (!pop.Active) continue;
                pop.Elapsed += dt;
                if (pop.Elapsed >= PopupDuration)
                {
                    pop.Active = false;
                    pop.Label.style.display = DisplayStyle.None;
                    continue;
                }

                if (!HudChrome.TryWorldToPanel(panel, cam, pop.WorldOrigin, out var pt))
                {
                    pop.Label.style.display = DisplayStyle.None;
                    continue;
                }

                pop.Label.style.display = DisplayStyle.Flex;
                float u = Mathf.Clamp01(pop.Elapsed / PopupDuration);
                float lift = 1f - (1f - u) * (1f - u);
                var localPt = combatTextContainer != null ? combatTextContainer.WorldToLocal(pt) : pt;
                var pos = new Vector2(localPt.x + pop.DriftX * lift, localPt.y - 40f * lift);
                if (float.IsNaN(pop.ShownPos.x) || (pos - pop.ShownPos).sqrMagnitude >= 0.01f)
                {
                    pop.ShownPos = pos;
                    pop.Label.style.left = pos.x;
                    pop.Label.style.top = pos.y;
                }
                pop.Label.style.opacity = u < 0.62f ? 1f : Mathf.Clamp01((1f - u) / 0.38f);
            }
        }

        void ClearActivePopups()
        {
            for (int i = 0; i < popups.Count; i++)
            {
                if (!popups[i].Active) continue;
                popups[i].Active = false;
                popups[i].Label.style.display = DisplayStyle.None;
            }
        }

        Bar CreateBar()
        {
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
            var tremorPill = new VisualElement { pickingMode = PickingMode.Ignore };
            tremorPill.AddToClassList("world-pill");
            tremorPill.AddToClassList("world-tremor");
            tremorPill.style.display = DisplayStyle.None;
            var tremorIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            tremorIcon.AddToClassList("world-tremor-icon");
            var tremorLabel = new Label { pickingMode = PickingMode.Ignore };
            tremorLabel.AddToClassList("world-tremor-count");
            tremorPill.Add(tremorIcon); tremorPill.Add(tremorLabel);
            var bleedPill = new VisualElement { pickingMode = PickingMode.Ignore };
            bleedPill.AddToClassList("world-pill");
            bleedPill.AddToClassList("world-bleed");
            bleedPill.style.display = DisplayStyle.None;
            var bleedIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            bleedIcon.AddToClassList("world-bleed-icon");
            var bleedLabel = new Label { pickingMode = PickingMode.Ignore };
            bleedLabel.AddToClassList("world-bleed-count");
            bleedPill.Add(bleedIcon); bleedPill.Add(bleedLabel);
            badges.Add(mark); badges.Add(status); badges.Add(tremorPill); badges.Add(bleedPill);
            badges.style.display = DisplayStyle.None;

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
            subFill.AddToClassList("world-sub-fill");
            subTrack.Add(subFill);

            root.Add(badges);
            root.Add(header);
            root.Add(stunTrack);
            root.Add(hpTrack);
            root.Add(subTrack);
            container?.Add(root);

            var created = new Bar
            {
                Root = root,
                BadgesRow = badges,
                MarkPill = mark,
                StatusPill = status,
                TremorPill = tremorPill,
                TremorIcon = tremorIcon,
                TremorLabel = tremorLabel,
                BleedPill = bleedPill,
                BleedIcon = bleedIcon,
                BleedLabel = bleedLabel,
                HeaderRow = header,
                NameLabel = nameLbl,
                HpText = hpText,
                StunTrack = stunTrack,
                StunFill = stunFill,
                HpTrack = hpTrack,
                HealthBar = healthBar,
                SubTrack = subTrack,
                SubFill = subFill,
            };
            InitCounterBadge(created);
            return created;
        }
    }
}
