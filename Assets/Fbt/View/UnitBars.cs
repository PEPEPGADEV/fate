using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// World-space MOBA overhead bars (segmented HP + delayed damage trail, decreasing stun bar,
    /// cast/resource micro-bar, defense/invulnerability/mark pills) and pooled floating combat text
    /// (damage numbers and block/parry/pierce/clash callouts), projected in <see cref="GameHud.LateUpdate"/>.
    /// </summary>
    public sealed class UnitBars
    {
        const int MaxPopups = 24;
        const float PopupDuration = 0.85f;
        const float DamageTrailDecay = 0.8f;

        sealed class Bar
        {
            public VisualElement Root;
            public VisualElement BadgesRow;
            public Label MarkPill, StatusPill;
            public VisualElement StunTrack, StunFill;
            public VisualElement HpTrack, DamageFill, Fill;
            public WorldBarTicks Ticks;
            public Label HpText;
            public VisualElement SubTrack, SubFill;

            public float ShownFraction = -1f;
            public int ShownHp = -1;
            public float DamageTrail = 1f;
            public float PeakStun;
            public float ShownSubFraction = -1f;
            public float LastHp;
            public bool HasLastHp;
            public string ShownMark, ShownStatus;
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
            public float Elapsed;
            public float DriftX;
        }

        sealed class WorldBarTicks : VisualElement
        {
            float maxHp;

            public WorldBarTicks()
            {
                AddToClassList("bar-ticks");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetMaxHealth(float value)
            {
                if (Mathf.Approximately(maxHp, value)) return;
                maxHp = value;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                var rect = contentRect;
                if (rect.width <= 4f || rect.height <= 2f || maxHp <= 0f) return;
                int count = Mathf.FloorToInt((maxHp - 1f) / 250f);
                if (count <= 0 || count > 40) return;
                var p = context.painter2D;
                for (int i = 1; i <= count; i++)
                {
                    float x = (i * 250f / maxHp) * rect.width;
                    bool major = i % 4 == 0;
                    p.strokeColor = major ? new Color(0f, 0f, 0f, 0.72f) : new Color(0f, 0f, 0f, 0.42f);
                    p.lineWidth = major ? 1.4f : 1f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, 0f));
                    p.LineTo(new Vector2(x, major ? rect.height : rect.height * 0.55f));
                    p.Stroke();
                }
            }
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

        public void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views)
        {
            var settings = GameSettings.Current;
            bool showBars = settings.ShowHealthBars;
            bool showNumbers = settings.ShowBarNumbers;
            bool showPopups = settings.ShowCombatText && combatTextContainer != null;
            if (container != null)
                container.style.display = showBars ? DisplayStyle.Flex : DisplayStyle.None;
            if (combatTextContainer != null)
                combatTextContainer.style.display = showPopups ? DisplayStyle.Flex : DisplayStyle.None;

            var cam = Camera.main;
            float dt = Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime * 0.25f);
            if (views != null)
            {
                views.ConsumeCallouts(calloutBuffer);
                if (showPopups && cam != null && panel != null)
                {
                    for (int i = 0; i < calloutBuffer.Count; i++)
                        SpawnCalloutPopup(calloutBuffer[i]);
                }
            }

            int count = world != null && panel != null && cam != null && views != null ? world.Units.Count : 0;
            while (bars.Count < count) bars.Add(CreateBar());

            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                var predicted = i < count ? world.Units[i] : null;
                bool isOwn = own != null && predicted != null && predicted.Id == own.Id;
                var drawnSim = isOwn ? world : (remote ?? world);
                var unit = predicted == null ? null
                    : isOwn ? predicted
                    : remote?.GetUnit(predicted.Id) ?? predicted;

                if (unit == null || !unit.IsAlive || (!unit.IsTargetable && unit.Kind != UnitKind.Ward) || unit.IsProtected)
                {
                    bar.HasLastHp = false;
                    bar.PeakStun = 0f;
                    bar.Root.style.display = DisplayStyle.None;
                    continue;
                }

                bool anchored = views.TryGetHudAnchor(unit.Id, out _, out var headWorld);
                if (anchored)
                {
                    if (bar.HasLastHp && showPopups && unit.Health < bar.LastHp - 0.5f)
                    {
                        int dmg = Mathf.RoundToInt(bar.LastHp - unit.Health);
                        if (dmg > 0) SpawnDamagePopup(headWorld, dmg);
                    }
                    bar.LastHp = unit.Health;
                    bar.HasLastHp = true;
                }
                else
                {
                    bar.LastHp = unit.Health;
                    bar.HasLastHp = true;
                }

                if (!showBars || !anchored)
                {
                    bar.Root.style.display = DisplayStyle.None;
                    continue;
                }

                Vector3 screen = cam.WorldToScreenPoint(headWorld);
                if (screen.z <= 0f)
                {
                    bar.Root.style.display = DisplayStyle.None;
                    continue;
                }

                bar.Root.style.display = DisplayStyle.Flex;
                var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                bar.Root.style.translate = new Translate(point.x, point.y);

                bool isEnemy = own != null && unit.Team != own.Team;
                bar.Root.EnableInClassList("own", isOwn);
                bar.Root.EnableInClassList("ally", !isOwn && !isEnemy);
                bar.Root.EnableInClassList("enemy", isEnemy);

                UpdateBadges(bar, world, remote, own, unit);
                UpdateStunBar(bar, unit);
                UpdateHealthFill(bar, unit, dt, showNumbers);
                UpdateSubBar(bar, drawnSim, unit, isOwn);
            }

            if (showPopups && cam != null && panel != null)
                UpdatePopups(panel, cam, dt);
            else if (!showPopups)
                ClearActivePopups();
        }

        static void UpdateBadges(Bar bar, Simulation world, Simulation remote, Unit own, Unit unit)
        {
            bool hasMark = HasAnyTargetMark(world, remote, own, unit, out float markRem);
            if (hasMark)
            {
                string markText = markRem > 0.05f ? $"МЕТКА {markRem:0.0}" : "МЕТКА";
                if (bar.ShownMark != markText)
                {
                    bar.ShownMark = markText;
                    bar.MarkPill.text = markText;
                }
                bar.MarkPill.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.MarkPill.style.display = DisplayStyle.None;
            }

            string statusText = null;
            int statusStyle = 0; // 1 = gold, 2 = cyan
            if (unit.IsComboProtected)
            {
                statusText = "НЕУЯЗВИМ";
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
                    statusText = activeDef.Level > 0
                        ? $"{(parry ? "ПАРИР" : "ЩИТ")} LVL {activeDef.Level}"
                        : (parry ? "ПАРИР" : "ЩИТ");
                    statusStyle = parry ? 1 : 2;
                }
                else if (unit.IsDirectOnly)
                {
                    statusText = "УКЛОН";
                    statusStyle = 2;
                }
            }

            if (statusText != null)
            {
                if (bar.ShownStatus != statusText)
                {
                    bar.ShownStatus = statusText;
                    bar.StatusPill.text = statusText;
                }
                if (bar.StatusStyle != statusStyle)
                {
                    bar.StatusStyle = statusStyle;
                    bar.StatusPill.EnableInClassList("status-gold", statusStyle == 1);
                    bar.StatusPill.EnableInClassList("status-cyan", statusStyle == 2);
                }
                bar.StatusPill.style.display = DisplayStyle.Flex;
            }
            else
            {
                bar.StatusPill.style.display = DisplayStyle.None;
            }

            bar.BadgesRow.style.display = hasMark || statusText != null ? DisplayStyle.Flex : DisplayStyle.None;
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

        static void UpdateHealthFill(Bar bar, Unit unit, float dt, bool showNumbers)
        {
            bar.Ticks.SetMaxHealth(unit.MaxHealth);
            bar.HpText.style.display = showNumbers ? DisplayStyle.Flex : DisplayStyle.None;
            if (showNumbers)
            {
                int hp = Mathf.CeilToInt(unit.Health);
                if (hp != bar.ShownHp)
                {
                    bar.ShownHp = hp;
                    bar.HpText.text = hp.ToString();
                }
            }

            float fraction = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
            if (bar.ShownFraction < 0f || fraction > bar.DamageTrail)
                bar.DamageTrail = fraction;
            else if (bar.DamageTrail > fraction)
                bar.DamageTrail = Mathf.MoveTowards(bar.DamageTrail, fraction, DamageTrailDecay * dt);

            if (Mathf.Abs(fraction - bar.ShownFraction) > 0.0005f)
            {
                bar.ShownFraction = fraction;
                bar.Fill.style.scale = new Scale(new Vector2(fraction, 1f));
            }
            bar.DamageFill.style.scale = new Scale(new Vector2(bar.DamageTrail, 1f));
        }

        static void UpdateSubBar(Bar bar, Simulation sim, Unit unit, bool isOwn)
        {
            float subFrac = -1f;
            int subStyle = 0; // 1 = cast, 2 = charge, 3 = overcharge/combo

            if (unit.Casting != null)
            {
                subFrac = unit.Casting.CastFraction(unit);
                subStyle = 1;
            }
            else if (isOwn && sim != null && sim.TryGetResourceBar(unit, out var res) && res.Max > 0f && res.Style != ResourceBarStyle.Seals)
            {
                subFrac = Mathf.Clamp01(res.Value / res.Max);
                subStyle = res.Style == ResourceBarStyle.Charge ? 2 : 3;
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

                Vector3 screen = cam.WorldToScreenPoint(pop.WorldOrigin);
                if (screen.z <= 0f)
                {
                    pop.Label.style.display = DisplayStyle.None;
                    continue;
                }

                pop.Label.style.display = DisplayStyle.Flex;
                float u = Mathf.Clamp01(pop.Elapsed / PopupDuration);
                float lift = 1f - (1f - u) * (1f - u);
                var pt = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                pop.Label.style.translate = new Translate(pt.x + pop.DriftX * lift, pt.y - 40f * lift);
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
            badges.Add(mark);
            badges.Add(status);
            badges.style.display = DisplayStyle.None;

            var stunTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            stunTrack.AddToClassList("world-stun-track");
            stunTrack.style.display = DisplayStyle.None;
            var stunFill = new VisualElement { pickingMode = PickingMode.Ignore };
            stunFill.AddToClassList("world-stun-fill");
            stunTrack.Add(stunFill);

            var hpText = new Label { pickingMode = PickingMode.Ignore };
            hpText.AddToClassList("unit-bar-hp");
            hpText.style.display = DisplayStyle.None;

            var hpTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            hpTrack.AddToClassList("world-hp-track");
            var damageFill = new VisualElement { pickingMode = PickingMode.Ignore };
            damageFill.AddToClassList("world-damage-fill");
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("unit-bar-fill");
            var ticks = new WorldBarTicks();
            hpTrack.Add(damageFill);
            hpTrack.Add(fill);
            hpTrack.Add(ticks);
            hpTrack.Add(hpText);

            var subTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            subTrack.AddToClassList("world-sub-track");
            subTrack.style.display = DisplayStyle.None;
            var subFill = new VisualElement { pickingMode = PickingMode.Ignore };
            subFill.AddToClassList("world-sub-fill");
            subTrack.Add(subFill);

            root.Add(badges);
            root.Add(stunTrack);
            root.Add(hpTrack);
            root.Add(subTrack);
            container?.Add(root);

            return new Bar
            {
                Root = root,
                BadgesRow = badges,
                MarkPill = mark,
                StatusPill = status,
                StunTrack = stunTrack,
                StunFill = stunFill,
                HpTrack = hpTrack,
                DamageFill = damageFill,
                Fill = fill,
                Ticks = ticks,
                HpText = hpText,
                SubTrack = subTrack,
                SubFill = subFill,
            };
        }
    }
}
