using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// The own hero's deck: portrait, name, state, health, attributes, and one slot per
    /// <see cref="Loadouts.Slots"/> entry with its key, icon, name, cooldown and cast progress, all from
    /// <see cref="HeroVisual"/> and <see cref="AbilityVisual"/>. A slot shows the ability it casts now
    /// (<see cref="Simulation.ActiveForm"/>). Hover or focus shows the tooltip.
    /// </summary>
    public sealed class HeroPanel
    {
        sealed class Slot
        {
            public VisualElement Root, Image;
            public AbilityProgress Progress;
            public Label Cooldown, Name;
            public int AbilityIndex;
            // Created by ChatGPT/Codex: the key is stable even when earlier slots are empty.
            public string Key;
            public string ShownIcon, ShownCooldown;
        }

        readonly VisualElement deck, abilities, portrait, healthFill, tooltip;
        readonly Label heroName, state, health, stats, tooltipTitle, tooltipBody;
        // Created by ChatGPT/Codex: shared reserve shown only for Zenitsu.
        readonly ProgressBar charge;
        readonly List<Slot> slots = new List<Slot>();
        string loadout;
        Simulation world;
        Unit unit;
        int shownHealth = -1, shownMax = -1, shownAgility = -1, shownSpeed = -1;
        string shownState;

        public HeroPanel(VisualElement root)
        {
            deck = root.Q("deck");
            abilities = root.Q(className: "abilities");
            portrait = root.Q(className: "portrait");
            healthFill = root.Q("health-fill");
            tooltip = root.Q("ability-tooltip");
            heroName = root.Q<Label>("hero-name");
            state = root.Q<Label>("hero-state");
            health = root.Q<Label>("health");
            stats = root.Q<Label>("stats");
            charge = root.Q<ProgressBar>("zenitsu-charge");
            tooltipTitle = root.Q<Label>("tooltip-title");
            tooltipBody = root.Q<Label>("tooltip-body");
        }

        public void Update(Simulation world, Unit unit)
        {
            this.world = world;
            this.unit = unit;
            if (unit?.Loadout != loadout) Build(unit?.Loadout);

            deck.EnableInClassList("unavailable", unit == null || !unit.IsAlive || unit.IsStunned);
            int hp = unit != null ? Mathf.CeilToInt(unit.Health) : 0, max = unit != null ? Mathf.CeilToInt(unit.MaxHealth) : 0;
            if (hp != shownHealth || max != shownMax)
            {
                shownHealth = hp;
                shownMax = max;
                health.text = unit == null ? "ОЖИДАНИЕ ГЕРОЯ" : $"{hp} / {max}";
                healthFill.style.width = Length.Percent(max > 0 ? Mathf.Clamp01((float)hp / max) * 100f : 0f);
                healthFill.EnableInClassList("low-health", max > 0 && (float)hp / max <= 0.3f);
            }
            var s = State(unit);
            if (s != shownState) state.text = shownState = s;
            int agility = unit != null ? Mathf.RoundToInt(unit.Agility) : -1, speed = unit != null ? Mathf.RoundToInt(unit.CurrentMoveSpeed) : -1;
            if (agility != shownAgility || speed != shownSpeed)
            {
                shownAgility = agility;
                shownSpeed = speed;
                stats.text = unit == null ? "ЛОВКОСТЬ   —     СКОРОСТЬ   —" : $"ЛОВКОСТЬ   {agility}     СКОРОСТЬ   {speed}";
            }

            // Created by ChatGPT/Codex: the meter includes charge committed to the current Q.
            var reserve = ZenitsuD.Of(unit);
            charge.style.display = reserve != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (reserve != null)
            {
                float total = reserve.StoredCharge;
                // Created by ChatGPT/Codex: the same meter includes held Q or W charge.
                if (unit.Casting is ZenitsuChargedDash charging) total += charging.CastTime - unit.CastRemaining;
                // Created by ChatGPT/Codex: F gathers at most ten charges during its fifteen-second planning window.
                if (unit.Casting is ZenitsuF godspeed) total += godspeed.GatheredCharge(unit);
                charge.highValue = reserve.MaxCharge;
                charge.SetValueWithoutNotify(total);
                charge.title = $"Заряд  {total:0.0} / {reserve.MaxCharge:0}";
                // Created by ChatGPT/Codex: flight consumes the same meter and can finish one last dash at zero.
                if (ZenitsuCombo.Of(unit) is ZenitsuCombo combo && combo.InFlight)
                {
                    charge.highValue = combo.FlightDuration;
                    charge.SetValueWithoutNotify(combo.ChargeRemaining);
                    charge.title = $"Комбо  {combo.ChargeRemaining:0.0} / {combo.FlightDuration:0}";
                }
            }
            foreach (var slot in slots) UpdateSlot(slot);
        }

        static string State(Unit unit) =>
            unit == null ? "НЕ ПОДКЛЮЧЁН" : !unit.IsAlive ? "ПОГИБ" : unit.IsStunned ? "ОГЛУШЕНИЕ"
            : unit.IsInvisible ? "НЕВИДИМОСТЬ" : unit.Casting != null ? "ПРИМЕНЕНИЕ" : unit.Dash != null ? "РЫВОК"
            : ZenitsuD.Of(unit)?.Finishing == true ? "ДОБИВАНИЕ"
            : CombatBoostModifier.Of(unit) != null ? "ШУРА" : "ГОТОВ К БОЮ";

        void Build(string newLoadout)
        {
            loadout = newLoadout;
            abilities.Clear();
            slots.Clear();
            var look = HeroVisual.For(loadout);
            heroName.text = look.Name;
            var art = look.Portrait != null ? Resources.Load<Texture2D>(look.Portrait) : null;
            portrait.style.backgroundImage = art != null ? new StyleBackground(art) : new StyleBackground(StyleKeyword.None);
            var indexes = Loadouts.Slots(loadout);
            // Created by ChatGPT/Codex: compact only the hero deck that has an eighth skill.
            abilities.EnableInClassList("eight-skills", indexes.Count > 7);
            for (int i = 0; i < indexes.Count && i < PlayerInput.SlotKeys.Length; i++)
            {
                // Created by ChatGPT/Codex: display the available abilities with their actual keys.
                if (indexes[i] < 0) continue;
                var slot = new Slot { AbilityIndex = indexes[i], Key = PlayerInput.SlotKeys[i].ToString() };
                slot.Root = new VisualElement { focusable = true, tabIndex = 0 };
                slot.Root.AddToClassList("ability");
                slot.Image = new VisualElement();
                slot.Image.AddToClassList("ability-image");
                slot.Progress = new AbilityProgress();
                slot.Cooldown = new Label();
                slot.Cooldown.AddToClassList("cooldown");
                var key = new Label(slot.Key);
                key.AddToClassList("keycap");
                slot.Name = new Label();
                slot.Name.AddToClassList("ability-name");
                slot.Image.Add(slot.Progress);
                slot.Image.Add(slot.Cooldown);
                slot.Image.Add(key);
                slot.Root.Add(slot.Image);
                slot.Root.Add(slot.Name);
                slot.Root.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(slot));
                slot.Root.RegisterCallback<PointerLeaveEvent>(_ => tooltip.style.display = DisplayStyle.None);
                slot.Root.RegisterCallback<FocusInEvent>(_ => ShowTooltip(slot));
                slot.Root.RegisterCallback<FocusOutEvent>(_ => tooltip.style.display = DisplayStyle.None);
                abilities.Add(slot.Root);
                slots.Add(slot);
            }
        }

        void UpdateSlot(Slot slot)
        {
            if (unit == null || slot.AbilityIndex >= unit.Abilities.Count) return;
            // Created by ChatGPT/Codex: the flight spellbook leaves only Q visible, then restores the original panel.
            slot.Root.style.display = ZenitsuCombo.Of(unit)?.InFlight == true && slot.AbilityIndex != 0 ? DisplayStyle.None : DisplayStyle.Flex;
            var look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out var ability);
            bool recast = ability != unit.Abilities[slot.AbilityIndex];
            if (look?.Icon != slot.ShownIcon)
            {
                slot.ShownIcon = look?.Icon;
                var icon = look?.Icon != null ? Resources.Load<Texture2D>(look.Icon) : null;
                slot.Image.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
            }
            slot.Name.text = look?.Title ?? "";
            float remaining = ability.CooldownRemaining;
            bool casting = unit.Casting == ability;
            float castTime = ability.CastTimeFor(unit);
            slot.Progress.SetProgress(ability.Cooldown > 0f ? remaining / ability.Cooldown : 0f,
                casting && castTime > 0f ? ability is ZenitsuF godspeed ? godspeed.GatheredCharge(unit) / godspeed.MaxCharge
                    : 1f - unit.CastRemaining / castTime : -1f);
            // Tenths of a second: the label changes at most ten times a second.
            // Created by ChatGPT/Codex: D is spent for the match, with no running cooldown.
            bool spent = ability is ZenitsuD d && !d.IsAvailable(world.Wtf);
            string text = spent ? "ИСП." : casting ? (Mathf.Ceil(unit.CastRemaining * 10f) / 10f).ToString("0.0")
                : remaining >= 1f ? Mathf.CeilToInt(remaining).ToString()
                : remaining > 0f ? (Mathf.Ceil(remaining * 10f) / 10f).ToString("0.0") : "";
            if (text != slot.ShownCooldown) slot.Cooldown.text = slot.ShownCooldown = text;
            slot.Root.EnableInClassList("recast", recast);
            slot.Root.EnableInClassList("casting", casting);
            slot.Root.EnableInClassList("cooling", remaining > 0f);
            slot.Root.EnableInClassList("spent", spent);
        }

        void ShowTooltip(Slot slot)
        {
            if (unit == null || world == null || slot.AbilityIndex >= unit.Abilities.Count) return;
            var look = AbilityVisual.ForSlot(world, unit, slot.AbilityIndex, out var ability);
            tooltipTitle.text = slot.Key + "  /  " + (look?.Title ?? "");
            tooltipBody.text = (look?.Describe?.Invoke(ability) ?? "") + $"\n\nПерезарядка: {ability.Cooldown:0.#} с";
            tooltip.style.display = DisplayStyle.Flex;
        }

        /// <summary>Radial cooldown mask and green cast reveal over the icon (vector drawing).</summary>
        sealed class AbilityProgress : VisualElement
        {
            float cooldown, cast = -1f;

            public AbilityProgress()
            {
                AddToClassList("ability-progress");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetProgress(float cooldownFraction, float castFraction)
            {
                cooldownFraction = Mathf.Clamp01(cooldownFraction);
                castFraction = castFraction < 0f ? -1f : Mathf.Clamp01(castFraction);
                if (cooldown == cooldownFraction && cast == castFraction) return;
                cooldown = cooldownFraction;
                cast = castFraction;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                var rect = contentRect;
                if (rect.width <= 0f || rect.height <= 0f) return;
                var p = context.painter2D;
                float radius = rect.size.magnitude * 0.5f;
                if (cooldown > 0f)
                    FillSector(p, rect.center, radius, -90f + (1f - cooldown) * 360f, 270f, new Color(0.01f, 0.03f, 0.05f, 0.83f));
                if (cast >= 0f && cast < 1f)
                    FillSector(p, rect.center, radius, -90f + cast * 360f, 270f, new Color(0.15f, 0.85f, 0.25f, 0.5f));
            }

            static void FillSector(Painter2D p, Vector2 center, float radius, float start, float end, Color color)
            {
                float angle = start * Mathf.Deg2Rad;
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(center);
                p.LineTo(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                p.Arc(center, radius, Angle.Degrees(start), Angle.Degrees(end));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
