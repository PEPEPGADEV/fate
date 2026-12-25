using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Post-death damage breakdown overlay (left side, theme-aware via GameHud.uss + ChamferFrame):
    /// auto-opens when the local hero dies, remains available through the immediate Buy Phase in round
    /// matches (so 1v1 players have time to read it), and hides cleanly once combat resumes.
    /// </summary>
    internal sealed class DeathRecapPanel
    {
        static readonly string[] DefaultSlotKeys = { "Q", "W", "E", "D", "F", "R", "T", "G" };

        readonly VisualElement container;
        readonly VisualElement panel;
        readonly Button toggleBtn;
        readonly Label durationLabel;
        readonly VisualElement killerRow;
        readonly VisualElement killerPortrait;
        readonly Label killerNameLabel;
        readonly VisualElement killerBlowIcon;
        readonly Label killerBlowLabel;
        readonly Label totalDamageLabel;
        readonly Label barrierLabel;
        readonly VisualElement segMag, segPure, segAtk;
        readonly VisualElement legendRow;
        readonly ScrollView attackersScroll;

        readonly List<AttackerGroup> groups = new List<AttackerGroup>(6);
        readonly Dictionary<int, int> attackerToGroup = new Dictionary<int, int>(6);

        int lastDeathId;
        int renderedDeathId = -1;
        int renderedUnitId = -1;
        bool expanded;
        bool dismissed;
        bool staleAfterCombat;
        bool wasAliveInSandbox;
        bool shownContainer;
        bool shownPanel;
        bool shownToggle;
        bool shownDrawerShift;
        bool shownFpShift;

        sealed class AttackerGroup
        {
            public int AttackerId;
            public float TotalDamage;
            public bool IsKiller;
            public readonly List<DeathRecapEntry> Entries = new List<DeathRecapEntry>(8);
        }

        public bool IsOpen => shownPanel;

        public DeathRecapPanel(VisualElement root)
        {
            container = new VisualElement { name = "death-recap-anchor", pickingMode = PickingMode.Ignore };
            container.AddToClassList("death-recap-anchor");
            HudChrome.SetDisplay(container, DisplayStyle.None);

            toggleBtn = new Button(OnToggleClick) { name = "death-recap-toggle", text = "СВОДКА СМЕРТИ" };
            toggleBtn.AddToClassList("death-recap-toggle");
            HudChrome.SetDisplay(toggleBtn, DisplayStyle.None);
            container.Add(toggleBtn);

            panel = new VisualElement { name = "death-recap-panel" };
            panel.AddToClassList("death-recap-panel");
            panel.AddToClassList("chamfer-host");
            ChamferFrame.Attach(panel, cut: 10f, border: HudTheme.Crimson, accent: Color.clear, shadow: 9f, sheen: 0.06f);
            HudChrome.SetDisplay(panel, DisplayStyle.None);

            var header = new VisualElement();
            header.AddToClassList("death-recap-header");
            var title = new Label("ПОЛУЧЕННЫЙ УРОН");
            title.AddToClassList("death-recap-title");
            durationLabel = new Label();
            durationLabel.AddToClassList("death-recap-duration");
            var closeBtn = new Button(OnCloseClick) { text = "✕" };
            closeBtn.AddToClassList("popover-close-btn");
            header.Add(title);
            header.Add(durationLabel);
            header.Add(closeBtn);
            panel.Add(header);

            killerRow = new VisualElement();
            killerRow.AddToClassList("death-recap-killer");
            killerPortrait = new VisualElement { pickingMode = PickingMode.Ignore };
            killerPortrait.AddToClassList("death-recap-killer-portrait");
            var killerTexts = new VisualElement { pickingMode = PickingMode.Ignore };
            killerTexts.AddToClassList("death-recap-killer-texts");
            killerNameLabel = new Label { pickingMode = PickingMode.Ignore };
            killerNameLabel.AddToClassList("death-recap-killer-name");
            var blowRow = new VisualElement { pickingMode = PickingMode.Ignore };
            blowRow.AddToClassList("death-recap-blow-row");
            killerBlowIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            killerBlowIcon.AddToClassList("death-recap-blow-icon");
            killerBlowLabel = new Label { pickingMode = PickingMode.Ignore };
            killerBlowLabel.AddToClassList("death-recap-blow-label");
            blowRow.Add(killerBlowIcon);
            blowRow.Add(killerBlowLabel);
            killerTexts.Add(killerNameLabel);
            killerTexts.Add(blowRow);
            killerRow.Add(killerPortrait);
            killerRow.Add(killerTexts);
            panel.Add(killerRow);

            var summary = new VisualElement();
            summary.AddToClassList("death-recap-summary");
            var totalRow = new VisualElement();
            totalRow.AddToClassList("death-recap-total-row");
            totalDamageLabel = new Label();
            totalDamageLabel.AddToClassList("death-recap-total-val");
            barrierLabel = new Label();
            barrierLabel.AddToClassList("death-recap-barrier");
            totalRow.Add(totalDamageLabel);
            totalRow.Add(barrierLabel);
            summary.Add(totalRow);

            var barTrack = new VisualElement();
            barTrack.AddToClassList("death-recap-bar-track");
            segMag = new VisualElement();
            segMag.AddToClassList("death-recap-seg");
            segMag.AddToClassList("dmg-mag");
            segPure = new VisualElement();
            segPure.AddToClassList("death-recap-seg");
            segPure.AddToClassList("dmg-pure");
            segAtk = new VisualElement();
            segAtk.AddToClassList("death-recap-seg");
            segAtk.AddToClassList("dmg-atk");
            barTrack.Add(segMag);
            barTrack.Add(segPure);
            barTrack.Add(segAtk);
            summary.Add(barTrack);

            legendRow = new VisualElement();
            legendRow.AddToClassList("death-recap-legend");
            summary.Add(legendRow);
            panel.Add(summary);

            attackersScroll = new ScrollView(ScrollViewMode.Vertical);
            attackersScroll.AddToClassList("death-recap-scroll");
            attackersScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            attackersScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            panel.Add(attackersScroll);

            container.Add(panel);
            root?.Q("hud-root")?.Add(container);
        }

        void OnCloseClick()
        {
            GameAudioManager.PlayUiClick();
            expanded = false;
            dismissed = true;
        }

        void OnToggleClick()
        {
            GameAudioManager.PlayUiClick();
            expanded = !expanded;
            if (expanded) dismissed = false;
        }

        public bool Close()
        {
            if (!expanded) return false;
            expanded = false;
            dismissed = true;
            return true;
        }

        public void Update(Simulation world, Unit own, bool suppress, bool drawerOpen, bool fpTopMinimap)
        {
            if (container == null) return;

            if (world == null || own == null || own.Kind != UnitKind.Hero)
            {
                ResetState();
                ApplyVisibility(false, false, false, drawerOpen, fpTopMinimap);
                return;
            }

            if (own.Id != renderedUnitId)
            {
                renderedUnitId = own.Id;
                ResetState();
            }

            var recap = own.DeathRecap;
            if (recap == null || !recap.HasData)
            {
                if (lastDeathId != 0) ResetState();
                ApplyVisibility(false, false, false, drawerOpen, fpTopMinimap);
                return;
            }

            if (recap.DeathId != lastDeathId)
            {
                lastDeathId = recap.DeathId;
                expanded = true;
                dismissed = false;
                staleAfterCombat = false;
                wasAliveInSandbox = false;
            }

            bool roundMode = world.Rounds.Enabled;
            bool inBuyPhase = roundMode && world.Rounds.InBuyPhase;

            if (own.IsAlive)
            {
                if (roundMode)
                {
                    if (!inBuyPhase)
                    {
                        staleAfterCombat = true;
                        expanded = false;
                    }
                }
                else
                {
                    if (!wasAliveInSandbox)
                    {
                        wasAliveInSandbox = true;
                        expanded = false;
                    }
                }
            }
            else
            {
                wasAliveInSandbox = false;
            }

            bool controllingLiveCompanion = !own.IsAlive && world.GetControlledCompanion(own) is Unit liveComp && liveComp.IsAlive;
            bool allowDisplay = !suppress && !controllingLiveCompanion && !staleAfterCombat && (!own.IsAlive || inBuyPhase || !roundMode);
            if (!allowDisplay)
            {
                ApplyVisibility(false, false, false, drawerOpen, fpTopMinimap);
                return;
            }

            if (renderedDeathId != recap.DeathId)
            {
                renderedDeathId = recap.DeathId;
                RebuildContent(world, recap, own.Id);
            }

            bool showPanel = expanded;
            bool showToggle = !expanded && (!own.IsAlive || inBuyPhase || (!roundMode && !dismissed));
            ApplyVisibility(showPanel || showToggle, showPanel, showToggle, drawerOpen, fpTopMinimap);
        }

        void ResetState()
        {
            lastDeathId = 0;
            renderedDeathId = -1;
            expanded = false;
            dismissed = false;
            staleAfterCombat = false;
            wasAliveInSandbox = false;
        }

        void ApplyVisibility(bool showContainer, bool showPanel, bool showToggle, bool drawerOpen, bool fpTopMinimap)
        {
            if (showContainer != shownContainer)
            {
                shownContainer = showContainer;
                HudChrome.SetDisplay(container, showContainer ? DisplayStyle.Flex : DisplayStyle.None);
            }
            if (showPanel != shownPanel)
            {
                shownPanel = showPanel;
                HudChrome.SetDisplay(panel, showPanel ? DisplayStyle.Flex : DisplayStyle.None);
            }
            if (showToggle != shownToggle)
            {
                shownToggle = showToggle;
                HudChrome.SetDisplay(toggleBtn, showToggle ? DisplayStyle.Flex : DisplayStyle.None);
            }
            if (drawerOpen != shownDrawerShift)
            {
                shownDrawerShift = drawerOpen;
                HudChrome.SetClass(container, "drawer-shifted", drawerOpen);
            }
            if (fpTopMinimap != shownFpShift)
            {
                shownFpShift = fpTopMinimap;
                HudChrome.SetClass(container, "fp-shifted", fpTopMinimap);
            }
        }

        void RebuildContent(Simulation world, DeathRecap recap, int ownUnitId)
        {
            float total = Mathf.Max(1f, recap.TotalDamage);
            int totalInt = Mathf.RoundToInt(recap.TotalDamage);
            toggleBtn.text = $"СВОДКА СМЕРТИ · {totalInt:N0}";
            durationLabel.text = FormatDuration(recap.DurationSeconds);
            totalDamageLabel.text = $"Всего урона: {totalInt:N0}";

            if (recap.TotalBarrierAbsorbed >= 1f)
            {
                barrierLabel.text = $"щит: {Mathf.RoundToInt(recap.TotalBarrierAbsorbed):N0}";
                HudChrome.SetDisplay(barrierLabel, DisplayStyle.Flex);
            }
            else
            {
                HudChrome.SetDisplay(barrierLabel, DisplayStyle.None);
            }

            // Killer header + killing blow
            var killerUnit = recap.KillerHeroId >= 0 ? world.GetUnit(recap.KillerHeroId) : null;
            bool hasKillEntry = false;
            DeathRecapEntry killEntry = default;
            var entries = recap.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].KillingBlow)
                {
                    killEntry = entries[i];
                    hasKillEntry = true;
                    break;
                }
            }
            if (killerUnit == null && hasKillEntry && killEntry.AttackerHeroId >= 0)
                killerUnit = world.GetUnit(killEntry.AttackerHeroId);

            if (killerUnit != null)
            {
                var kv = HeroVisual.For(killerUnit, isOwnerViewer: killerUnit.Id == ownUnitId);
                killerPortrait.style.backgroundImage = kv.PortraitTexture != null
                    ? new StyleBackground(kv.PortraitTexture)
                    : new StyleBackground(StyleKeyword.None);
                killerNameLabel.text = $"Убил: {kv.Name}";
                if (hasKillEntry)
                {
                    ResolveSourceDisplay(world, killerUnit, killEntry, out string srcTitle, out Texture2D srcIcon, out _);
                    killerBlowLabel.text = $"Добивание: {srcTitle} ({Mathf.RoundToInt(killEntry.Damage):N0})";
                    if (srcIcon != null)
                    {
                        killerBlowIcon.style.backgroundImage = new StyleBackground(srcIcon);
                        HudChrome.SetDisplay(killerBlowIcon, DisplayStyle.Flex);
                    }
                    else
                    {
                        HudChrome.SetDisplay(killerBlowIcon, DisplayStyle.None);
                    }
                }
                else
                {
                    killerBlowLabel.text = "";
                    HudChrome.SetDisplay(killerBlowIcon, DisplayStyle.None);
                }
                HudChrome.SetDisplay(killerRow, DisplayStyle.Flex);
            }
            else
            {
                HudChrome.SetDisplay(killerRow, DisplayStyle.None);
            }

            // Segmented damage-type bar + legend
            float magPct = recap.TotalMagicalDamage / total * 100f;
            float purePct = recap.TotalPureDamage / total * 100f;
            float atkPct = recap.TotalAttackDamage / total * 100f;
            SetSegment(segMag, magPct);
            SetSegment(segPure, purePct);
            SetSegment(segAtk, atkPct);

            legendRow.Clear();
            AddLegendChip("Маг.", recap.TotalMagicalDamage, magPct, "dmg-mag");
            AddLegendChip("Чист.", recap.TotalPureDamage, purePct, "dmg-pure");
            AddLegendChip("Атаки", recap.TotalAttackDamage, atkPct, "dmg-atk");

            // Group entries by attacker hero
            groups.Clear();
            attackerToGroup.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!attackerToGroup.TryGetValue(e.AttackerHeroId, out int gIdx))
                {
                    gIdx = groups.Count;
                    attackerToGroup[e.AttackerHeroId] = gIdx;
                    groups.Add(new AttackerGroup
                    {
                        AttackerId = e.AttackerHeroId,
                        IsKiller = e.AttackerHeroId >= 0 && e.AttackerHeroId == recap.KillerHeroId,
                    });
                }
                var grp = groups[gIdx];
                grp.TotalDamage += e.Damage;
                if (e.KillingBlow) grp.IsKiller = true;
                grp.Entries.Add(e);
            }

            groups.Sort((a, b) =>
            {
                int cmp = b.TotalDamage.CompareTo(a.TotalDamage);
                if (cmp != 0) return cmp;
                if (a.IsKiller != b.IsKiller) return a.IsKiller ? -1 : 1;
                return a.AttackerId.CompareTo(b.AttackerId);
            });

            attackersScroll.Clear();
            for (int g = 0; g < groups.Count; g++)
                attackersScroll.Add(BuildAttackerCard(world, groups[g], total, ownUnitId));
        }

        static void SetSegment(VisualElement seg, float pct)
        {
            if (pct <= 0.1f)
            {
                HudChrome.SetDisplay(seg, DisplayStyle.None);
                return;
            }
            HudChrome.SetDisplay(seg, DisplayStyle.Flex);
            seg.style.width = Length.Percent(Mathf.Clamp(pct, 0f, 100f));
        }

        void AddLegendChip(string label, float amount, float pct, string cls)
        {
            if (amount < 0.5f) return;
            var chip = new VisualElement();
            chip.AddToClassList("death-recap-legend-chip");
            var dot = new VisualElement();
            dot.AddToClassList("death-recap-legend-dot");
            dot.AddToClassList(cls);
            var text = new Label($"{label} {Mathf.RoundToInt(amount):N0} ({Mathf.RoundToInt(pct)}%)");
            text.AddToClassList("death-recap-legend-text");
            chip.Add(dot);
            chip.Add(text);
            legendRow.Add(chip);
        }

        VisualElement BuildAttackerCard(Simulation world, AttackerGroup grp, float grandTotal, int ownUnitId)
        {
            var card = new VisualElement();
            card.AddToClassList("death-recap-attacker");
            if (grp.IsKiller) card.AddToClassList("is-killer");

            var attackerUnit = grp.AttackerId >= 0 ? world.GetUnit(grp.AttackerId) : null;
            var hv = attackerUnit != null ? HeroVisual.For(attackerUnit, isOwnerViewer: attackerUnit.Id == ownUnitId) : null;

            var head = new VisualElement();
            head.AddToClassList("death-recap-attacker-head");
            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("death-recap-attacker-portrait");
            if (hv?.PortraitTexture != null)
                portrait.style.backgroundImage = new StyleBackground(hv.PortraitTexture);
            head.Add(portrait);

            var nameLbl = new Label(hv != null ? hv.ShortName : "Неизвестный источник");
            nameLbl.AddToClassList("death-recap-attacker-name");
            head.Add(nameLbl);

            if (grp.IsKiller)
            {
                var badge = new Label("УБИЙЦА");
                badge.AddToClassList("death-recap-killer-badge");
                head.Add(badge);
            }

            int grpPct = Mathf.Clamp(Mathf.RoundToInt(grp.TotalDamage / grandTotal * 100f), 0, 100);
            var dmgLbl = new Label($"{Mathf.RoundToInt(grp.TotalDamage):N0} · {grpPct}%");
            dmgLbl.AddToClassList("death-recap-attacker-dmg");
            head.Add(dmgLbl);
            card.Add(head);

            grp.Entries.Sort((a, b) =>
            {
                int cmp = b.Damage.CompareTo(a.Damage);
                if (cmp != 0) return cmp;
                return b.KillingBlow.CompareTo(a.KillingBlow);
            });

            for (int i = 0; i < grp.Entries.Count; i++)
                card.Add(BuildSourceRow(world, attackerUnit, grp.Entries[i], grandTotal, i == grp.Entries.Count - 1));

            return card;
        }

        VisualElement BuildSourceRow(Simulation world, Unit attackerUnit, DeathRecapEntry entry, float grandTotal, bool isLast)
        {
            ResolveSourceDisplay(world, attackerUnit, entry, out string srcTitle, out Texture2D srcIcon, out string fallbackGlyph);
            string dmgClass = entry.DamageType switch
            {
                DeathRecapDamageType.Pure => "dmg-pure",
                DeathRecapDamageType.Attack => "dmg-atk",
                _ => "dmg-mag",
            };
            string dmgTagText = entry.DamageType switch
            {
                DeathRecapDamageType.Pure => "Чист.",
                DeathRecapDamageType.Attack => "Атака",
                _ => "Маг.",
            };

            var row = new VisualElement();
            row.AddToClassList("death-recap-row");
            if (isLast) row.AddToClassList("last");
            if (entry.KillingBlow) row.AddToClassList("killing-blow");

            var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
            iconBox.AddToClassList("death-recap-row-icon");
            iconBox.AddToClassList(dmgClass);
            if (srcIcon != null)
            {
                iconBox.style.backgroundImage = new StyleBackground(srcIcon);
            }
            else
            {
                var glyph = new Label(fallbackGlyph) { pickingMode = PickingMode.Ignore };
                glyph.AddToClassList("death-recap-row-glyph");
                iconBox.Add(glyph);
            }
            row.Add(iconBox);

            var mid = new VisualElement { pickingMode = PickingMode.Ignore };
            mid.AddToClassList("death-recap-row-mid");

            var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
            topLine.AddToClassList("death-recap-row-top");
            var titleLbl = new Label(srcTitle) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("death-recap-row-title");
            topLine.Add(titleLbl);
            if (entry.Hits > 1)
            {
                var hitsLbl = new Label($"×{entry.Hits}") { pickingMode = PickingMode.Ignore };
                hitsLbl.AddToClassList("death-recap-row-hits");
                topLine.Add(hitsLbl);
            }
            if (entry.KillingBlow)
            {
                var kbLbl = new Label("ДОБИЛ") { pickingMode = PickingMode.Ignore };
                kbLbl.AddToClassList("death-recap-row-kb");
                topLine.Add(kbLbl);
            }
            mid.Add(topLine);

            var botLine = new VisualElement { pickingMode = PickingMode.Ignore };
            botLine.AddToClassList("death-recap-row-bot");
            var typePill = new Label(dmgTagText) { pickingMode = PickingMode.Ignore };
            typePill.AddToClassList("death-recap-type-pill");
            typePill.AddToClassList(dmgClass);
            botLine.Add(typePill);

            var miniTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            miniTrack.AddToClassList("death-recap-mini-track");
            var miniFill = new VisualElement { pickingMode = PickingMode.Ignore };
            miniFill.AddToClassList("death-recap-mini-fill");
            miniFill.AddToClassList(dmgClass);
            float share = Mathf.Clamp(entry.Damage / grandTotal * 100f, 2f, 100f);
            miniFill.style.width = Length.Percent(share);
            miniTrack.Add(miniFill);
            botLine.Add(miniTrack);
            mid.Add(botLine);
            row.Add(mid);

            var right = new VisualElement { pickingMode = PickingMode.Ignore };
            right.AddToClassList("death-recap-row-right");
            var valLbl = new Label($"{Mathf.RoundToInt(entry.Damage):N0}") { pickingMode = PickingMode.Ignore };
            valLbl.AddToClassList("death-recap-row-dmg");
            valLbl.AddToClassList(dmgClass);
            var pctLbl = new Label($"{Mathf.Clamp(Mathf.RoundToInt(entry.Damage / grandTotal * 100f), 0, 100)}%") { pickingMode = PickingMode.Ignore };
            pctLbl.AddToClassList("death-recap-row-pct");
            right.Add(valLbl);
            right.Add(pctLbl);
            row.Add(right);

            return row;
        }

        static void ResolveSourceDisplay(
            Simulation world,
            Unit attackerHero,
            DeathRecapEntry entry,
            out string title,
            out Texture2D icon,
            out string fallbackGlyph)
        {
            icon = null;
            fallbackGlyph = "?";
            switch (entry.SourceKind)
            {
                case DeathRecapSourceKind.HeroAbility:
                {
                    if (attackerHero != null && entry.SourceIndex >= 0 && entry.SourceIndex < attackerHero.Abilities.Count)
                    {
                        var ab = attackerHero.Abilities[entry.SourceIndex];
                        var vis = AbilityVisual.For(ab, attackerHero)
                            ?? (ab.CastFrom != null ? AbilityVisual.For(ab.CastFrom, attackerHero) : null);
                        icon = vis?.IconTexture;
                        string key = ResolveSlotKey(attackerHero, entry.SourceIndex, ab);
                        string name = vis?.Title ?? "Способность";
                        title = !string.IsNullOrEmpty(key) ? $"{key} · {name}" : name;
                        fallbackGlyph = !string.IsNullOrEmpty(key) ? key : "★";
                        return;
                    }
                    title = "Способность";
                    fallbackGlyph = "★";
                    return;
                }
                case DeathRecapSourceKind.MasterAbility:
                {
                    var master = attackerHero != null ? world.GetMaster(attackerHero) : null;
                    if (master != null && entry.SourceIndex >= 0 && entry.SourceIndex < master.Abilities.Count)
                    {
                        var ab = master.Abilities[entry.SourceIndex];
                        var vis = AbilityVisual.For(ab, master)
                            ?? (ab.CastFrom != null ? AbilityVisual.For(ab.CastFrom, master) : null);
                        icon = vis?.IconTexture;
                        string key = ResolveSlotKey(master, entry.SourceIndex, ab);
                        string name = vis?.Title ?? "Способность Мастера";
                        title = !string.IsNullOrEmpty(key) ? $"Мастер {key} · {name}" : $"Мастер · {name}";
                        fallbackGlyph = "М";
                        return;
                    }
                    title = "Способность Мастера";
                    fallbackGlyph = "М";
                    return;
                }
                case DeathRecapSourceKind.Item:
                {
                    var itemId = entry.SourceIndex > 0 && entry.SourceIndex <= (short)ItemCatalog.MaxItemId
                        ? (ItemId)entry.SourceIndex
                        : ItemId.None;
                    icon = ItemVisual.IconOf(itemId);
                    title = itemId == ItemId.Contract
                        ? "Отражение · Контракт"
                        : itemId != ItemId.None ? ItemVisual.TitleOf(itemId) : "Предмет";
                    fallbackGlyph = "П";
                    return;
                }
                case DeathRecapSourceKind.BasicAttack:
                {
                    title = "Обычная атака";
                    fallbackGlyph = "⚔";
                    return;
                }
                case DeathRecapSourceKind.ElectrifiedProp:
                {
                    title = "Разряд объекта";
                    fallbackGlyph = "⚡";
                    return;
                }
                case DeathRecapSourceKind.Bleed:
                {
                    title = "Кровотечение";
                    fallbackGlyph = "✦";
                    return;
                }
                default:
                {
                    title = "Прочий урон";
                    fallbackGlyph = "•";
                    return;
                }
            }
        }

        static string ResolveSlotKey(Unit owner, int abilityIndex, Ability ab)
        {
            if (owner == null) return null;
            var slots = Loadouts.Slots(owner.Loadout);
            int targetIdx = abilityIndex;
            if (ab?.CastFrom != null)
            {
                int parentIdx = FindAbilityIndex(owner, ab.CastFrom);
                if (parentIdx >= 0) targetIdx = parentIdx;
            }
            for (int s = 0; s < slots.Count && s < DefaultSlotKeys.Length; s++)
            {
                if (slots[s] == targetIdx) return DefaultSlotKeys[s];
            }
            return null;
        }

        static string FormatDuration(float seconds)
        {
            if (seconds < 0.05f) return "мгновенно";
            if (seconds < 60f) return $"за {seconds:0.0} с";
            int totalSec = Mathf.FloorToInt(seconds);
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"за {mins}м {secs:00}с";
        }

        static int FindAbilityIndex(Unit owner, Ability target)
        {
            var list = owner.Abilities;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == target) return i;
            return -1;
        }
    }
}
