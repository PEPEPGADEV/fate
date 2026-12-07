using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Reusable, hero-agnostic skill &amp; kit inspector used both in the Main Menu Codex and
    /// on the Draft pick screen. Renders stats/seals, interactive Relic / Upgrade / Empowered previews,
    /// ability cards, and visual branch rails for recasts, stance forms, route commands, and combos.
    /// </summary>
    internal sealed class KitInspectorView
    {
        static readonly string[] LvlClasses = { "lvl-0", "lvl-1", "lvl-2", "lvl-3", "lvl-4", "lvl-5", "lvl-6" };

        readonly VisualElement root;
        readonly VisualElement headerCard, portraitBox, headerTexts, statsRow, togglesRow, upgradeCallout;
        readonly Label titleLabel, subtitleLabel, upgradeLabel;
        readonly ScrollView scrollView;
        readonly VisualElement bodyContainer;
        readonly Action<string> onOpenTalents;
        Button talentsBtn, relicToggleBtn, upgradeToggleBtn, empoweredToggleBtn;

        public VisualElement Root => root;
        public string CurrentLoadout { get; private set; }
        public bool ShowingMaster { get; private set; }
        public bool PreviewRelic { get; private set; }
        public bool PreviewMasterUpgrade { get; private set; }
        public bool PreviewEmpoweredSeals { get; private set; }

        public KitInspectorView(bool compact = false, Action<string> onOpenTalents = null)
        {
            this.onOpenTalents = onOpenTalents;
            root = new VisualElement { name = compact ? "draft-kit-inspector" : "codex-kit-inspector" };
            root.AddToClassList("kit-root");
            if (compact) root.AddToClassList("compact");

            headerCard = new VisualElement();
            headerCard.AddToClassList("kit-header");

            var headerTop = new VisualElement();
            headerTop.AddToClassList("kit-header-top");

            portraitBox = new VisualElement();
            portraitBox.AddToClassList("kit-portrait");

            headerTexts = new VisualElement();
            headerTexts.AddToClassList("kit-header-texts");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("kit-title-row");

            var nameCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            titleLabel = new Label("") { name = "kit-title" };
            titleLabel.AddToClassList("kit-title");
            subtitleLabel = new Label("") { name = "kit-subtitle" };
            subtitleLabel.AddToClassList("kit-subtitle");
            nameCol.Add(titleLabel);
            nameCol.Add(subtitleLabel);

            togglesRow = new VisualElement();
            togglesRow.AddToClassList("kit-toggles-row");
            talentsBtn = CreatePreviewToggle("Таланты", () =>
            {
                if (!ShowingMaster && !string.IsNullOrEmpty(CurrentLoadout))
                    this.onOpenTalents?.Invoke(CurrentLoadout);
            });
            talentsBtn.name = "kit-talents-btn";
            talentsBtn.tooltip = "Открыть древо талантов героя";
            talentsBtn.AddToClassList("kit-talents-btn");
            relicToggleBtn = CreatePreviewToggle("Реликвия", () => { PreviewRelic = !PreviewRelic; Refresh(); });
            upgradeToggleBtn = CreatePreviewToggle("Улучш. Мастер", () => { PreviewMasterUpgrade = !PreviewMasterUpgrade; Refresh(); });
            empoweredToggleBtn = CreatePreviewToggle("Усил. печати", () => { PreviewEmpoweredSeals = !PreviewEmpoweredSeals; Refresh(); });
            togglesRow.Add(talentsBtn);
            togglesRow.Add(relicToggleBtn);
            togglesRow.Add(upgradeToggleBtn);
            togglesRow.Add(empoweredToggleBtn);

            titleRow.Add(nameCol);
            titleRow.Add(togglesRow);

            statsRow = new VisualElement();
            statsRow.AddToClassList("kit-stats-row");

            headerTexts.Add(titleRow);
            headerTexts.Add(statsRow);

            headerTop.Add(portraitBox);
            headerTop.Add(headerTexts);
            headerCard.Add(headerTop);

            upgradeCallout = new VisualElement();
            upgradeCallout.AddToClassList("kit-upgrade-callout");
            upgradeLabel = new Label("");
            upgradeLabel.AddToClassList("kit-upgrade-text");
            upgradeCallout.Add(upgradeLabel);
            headerCard.Add(upgradeCallout);

            scrollView = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            scrollView.AddToClassList("kit-scroll");
            bodyContainer = new VisualElement();
            bodyContainer.AddToClassList("kit-body");
            scrollView.Add(bodyContainer);

            root.Add(headerCard);
            root.Add(scrollView);
        }

        static Button CreatePreviewToggle(string text, Action onClick)
        {
            var btn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = text };
            btn.AddToClassList("kit-toggle-btn");
            return btn;
        }

        public void ShowHero(string loadout)
        {
            CurrentLoadout = loadout ?? "";
            ShowingMaster = false;
            Refresh();
        }

        public void ShowMaster(string loadout)
        {
            CurrentLoadout = loadout ?? "";
            ShowingMaster = true;
            Refresh();
        }

        public void Refresh()
        {
            bodyContainer.Clear();
            statsRow.Clear();

            if (string.IsNullOrEmpty(CurrentLoadout))
            {
                titleLabel.text = "—";
                subtitleLabel.text = "";
                portraitBox.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                upgradeCallout.style.display = DisplayStyle.None;
                togglesRow.style.display = DisplayStyle.None;
                return;
            }

            var kit = ShowingMaster
                ? CodexCatalog.BuildMasterKit(CurrentLoadout, PreviewMasterUpgrade, PreviewEmpoweredSeals)
                : CodexCatalog.BuildHeroKit(CurrentLoadout, PreviewRelic);

            var vis = kit?.Visual ?? HeroVisual.For(CurrentLoadout);
            titleLabel.text = vis.Name ?? "—";
            subtitleLabel.text = vis.RoleSubtitle ?? "";
            subtitleLabel.style.display = string.IsNullOrEmpty(subtitleLabel.text) ? DisplayStyle.None : DisplayStyle.Flex;

            var tex = vis.PortraitTexture;
            portraitBox.Clear();
            portraitBox.style.backgroundImage = tex != null
                ? new StyleBackground(tex)
                : new StyleBackground(StyleKeyword.None);
            if (tex == null)
            {
                portraitBox.Add(new ArcaneCrestElement(alphaScale: 0.75f));
                portraitBox.Add(HudStyleEngine.CreateIcon(ShowingMaster ? "icon_seal" : "icon_swords", "empty-slot-emblem"));
            }
            var accent = vis.AccentColor.a > 0.01f ? vis.AccentColor : HudTheme.GoldLine;
            HudChrome.BorderColor(portraitBox, accent);

            togglesRow.style.display = DisplayStyle.Flex;
            talentsBtn.style.display = !ShowingMaster && onOpenTalents != null ? DisplayStyle.Flex : DisplayStyle.None;
            relicToggleBtn.style.display = !ShowingMaster && kit?.PersonalRelic != ItemId.None ? DisplayStyle.Flex : DisplayStyle.None;
            relicToggleBtn.EnableInClassList("active", PreviewRelic);
            upgradeToggleBtn.style.display = ShowingMaster ? DisplayStyle.Flex : DisplayStyle.None;
            upgradeToggleBtn.EnableInClassList("active", PreviewMasterUpgrade);
            empoweredToggleBtn.style.display = ShowingMaster ? DisplayStyle.Flex : DisplayStyle.None;
            empoweredToggleBtn.EnableInClassList("active", PreviewEmpoweredSeals);

            if (kit == null)
            {
                upgradeCallout.style.display = DisplayStyle.None;
                AddEmptyNotice("Данные набора способностей ещё не загружены.");
                return;
            }

            PopulateHeaderStats(kit);

            bool hasUpgradeCallout = ShowingMaster && !string.IsNullOrEmpty(vis.UpgradeSummary);
            upgradeCallout.style.display = hasUpgradeCallout ? DisplayStyle.Flex : DisplayStyle.None;
            upgradeCallout.EnableInClassList("active", PreviewMasterUpgrade);
            if (hasUpgradeCallout) upgradeLabel.text = vis.UpgradeSummary;

            if (ShowingMaster)
            {
                AddSectionHeading("УНИКАЛЬНЫЕ НАВЫКИ МАСТЕРА", "Пассивная подготовка и командное умение F");
                AddNodeList(kit.PrimaryAbilities);

                if (kit.SpecialMasterItem != ItemId.None)
                {
                    AddSectionHeading("ОСОБЫЙ ПРЕДМЕТ МАСТЕРА", "Выдаётся герою автоматически");
                    AddRelicSummaryCard(kit.SpecialMasterItem, kit.SpecialMasterItemDescription);
                }

                AddSectionHeading("ОБЩИЕ КОМАНДНЫЕ ПЕЧАТИ", "Доступны каждому Мастеру за Командные Печати");
                AddNodeList(kit.SecondaryAbilities);
            }
            else
            {
                AddSectionHeading("СПОСОБНОСТИ, РЕКАСТЫ И СТОЙКИ", "Связанные умения и переключения форм");
                AddNodeList(kit.PrimaryAbilities);

                if (kit.SecondaryAbilities.Count > 0)
                {
                    AddSectionHeading("КОМБО", "Усиленное умение (требует личную реликвию)", isCombo: true);
                    AddNodeList(kit.SecondaryAbilities);
                }

                if (kit.PersonalRelic != ItemId.None)
                {
                    AddSectionHeading("ЛИЧНАЯ РЕЛИКВИЯ ГЕРОЯ", $"{ItemCatalog.RelicCost:N0} золота в лавке на базе");
                    AddRelicSummaryCard(kit.PersonalRelic, ItemVisual.DescribeItem(kit.PersonalRelic, null, kit.PreviewUnit));
                }
            }

            scrollView.scrollOffset = Vector2.zero;
        }

        void PopulateHeaderStats(CodexUnitKit kit)
        {
            var u = kit.PreviewUnit;
            if (u == null) return;

            if (kit.IsMaster)
            {
                var pipsWrap = new VisualElement();
                pipsWrap.AddToClassList("kit-seal-pips-wrap");
                var pips = new SealPipsView { style = { height = 12, width = Mathf.Clamp(kit.MaxSeals * 11, 56, 130) } };
                pips.SetSeals(kit.MaxSeals, kit.MaxSeals);
                pipsWrap.Add(pips);
                statsRow.Add(pipsWrap);

                AddStatPill($"Печати: {kit.MaxSeals}", "stat-seals");
                AddStatPill($"Реген: 1 / {kit.SealRegenInterval:0} с", "stat-regen");
                AddStatPill($"HP: {u.MaxHealth:0}", "stat-hp");
            }
            else
            {
                AddAttrPill($"СИЛ {u.BaseStrength:0}", "attr-str");
                AddAttrPill($"ЛОВ {u.BaseAgility:0}", "attr-agi");
                AddAttrPill($"ИНТ {u.BaseIntelligence:0}", "attr-int");
                AddStatPill($"HP {u.MaxHealth:0}", "stat-hp");
                AddStatPill($"Скор. {u.MoveSpeed:0}", "stat-spd");
                AddStatPill($"Маг. защ. {Mathf.RoundToInt(u.MagicResistance * 100f)}%", "stat-mr");
            }
        }

        void AddAttrPill(string text, string cls)
        {
            var pill = new VisualElement();
            pill.AddToClassList("kit-attr-pill");
            pill.AddToClassList(cls);
            var lbl = new Label(text);
            lbl.AddToClassList("attr-pill-val");
            pill.Add(lbl);
            statsRow.Add(pill);
        }

        void AddStatPill(string text, string extraClass = null)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("kit-stat-chip");
            if (!string.IsNullOrEmpty(extraClass)) lbl.AddToClassList(extraClass);
            statsRow.Add(lbl);
        }

        void AddSectionHeading(string title, string hint, bool isCombo = false)
        {
            var head = new VisualElement();
            head.AddToClassList("kit-section-head");
            if (isCombo) head.AddToClassList("is-combo");

            var lbl = new Label(title);
            lbl.AddToClassList("kit-section-title");
            head.Add(lbl);

            if (!string.IsNullOrEmpty(hint))
            {
                var h = new Label(hint);
                h.AddToClassList("kit-section-hint");
                head.Add(h);
            }
            bodyContainer.Add(head);
        }

        void AddEmptyNotice(string text)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("muted");
            lbl.style.marginTop = 12;
            bodyContainer.Add(lbl);
        }

        void AddNodeList(IReadOnlyList<CodexAbilityNode> nodes)
        {
            for (int i = 0; i < nodes.Count; i++)
                bodyContainer.Add(BuildSkillGroup(nodes[i]));
        }

        VisualElement BuildSkillGroup(CodexAbilityNode node)
        {
            var group = new VisualElement();
            group.AddToClassList("kit-skill-group");

            var card = BuildAbilityCard(node, isChild: false);
            group.Add(card);

            if (node.Children.Count > 0)
            {
                var branchList = new VisualElement();
                branchList.AddToClassList("kit-branch-list");
                for (int i = 0; i < node.Children.Count; i++)
                    branchList.Add(BuildBranchRow(node.Children[i]));
                group.Add(branchList);
            }
            return group;
        }

        VisualElement BuildBranchRow(CodexAbilityNode child)
        {
            var row = new VisualElement();
            row.AddToClassList("kit-branch-row");
            row.AddToClassList(LinkClass(child.LinkKind));

            var rail = new VisualElement();
            rail.AddToClassList("kit-branch-rail");
            var elbow = new VisualElement();
            elbow.AddToClassList("kit-branch-elbow");
            rail.Add(elbow);
            row.Add(rail);

            var childCard = BuildAbilityCard(child, isChild: true);
            row.Add(childCard);
            return row;
        }

        VisualElement BuildAbilityCard(CodexAbilityNode node, bool isChild)
        {
            var card = new VisualElement();
            card.AddToClassList(isChild ? "kit-child-card" : "kit-skill-card");
            if (node.IsCombo) card.AddToClassList("is-combo");
            if (node.IsPassive) card.AddToClassList("is-passive");
            if (node.RequiresRelic) card.AddToClassList(PreviewRelic ? "is-unlocked" : "is-gated");
            if (node.RequiresMasterUpgrade) card.AddToClassList(PreviewMasterUpgrade ? "is-unlocked" : "is-gated");

            if (isChild && !string.IsNullOrEmpty(node.BranchLabel))
            {
                var branchTop = new VisualElement();
                branchTop.AddToClassList("kit-branch-top");
                var branchPill = new Label($"↳ {node.BranchLabel}");
                branchPill.AddToClassList("kit-branch-pill");
                branchTop.Add(branchPill);
                card.Add(branchTop);
            }

            var mainRow = new VisualElement();
            mainRow.AddToClassList("kit-card-row");

            var iconBox = new VisualElement();
            iconBox.AddToClassList(isChild ? "kit-child-icon" : "kit-skill-icon");
            if (node.Visual?.IconTexture is Texture2D iconTex)
                iconBox.style.backgroundImage = new StyleBackground(iconTex);
            else
                iconBox.Add(HudStyleEngine.CreateIcon(node.IsCombo ? "icon_crown" : "icon_swords", "empty-slot-emblem"));

            string keyText = ResolveKeyText(node);
            if (!isChild && !string.IsNullOrEmpty(keyText))
            {
                var cap = new Label(keyText);
                cap.AddToClassList("keycap");
                if (node.IsPassive) cap.AddToClassList("kit-keycap-passive");
                iconBox.Add(cap);
            }

            var content = new VisualElement();
            content.AddToClassList("kit-card-content");

            var titleLine = new VisualElement();
            titleLine.AddToClassList("kit-card-head");

            var titleLbl = new Label(node.Title ?? "Способность");
            titleLbl.AddToClassList("kit-card-title");
            titleLine.Add(titleLbl);

            var badges = new VisualElement();
            badges.AddToClassList("kit-card-badges");

            if (isChild && !string.IsNullOrEmpty(keyText))
            {
                var keyPill = new Label(keyText);
                keyPill.AddToClassList("tooltip-key");
                keyPill.style.marginRight = 5;
                badges.Add(keyPill);
            }

            if (node.CombatLevel > 0 || node.HasCombatLevel)
            {
                var lvl = new Label(node.CombatLevel >= 6 ? "LVL ∞" : $"LVL {node.CombatLevel}");
                lvl.AddToClassList("tooltip-lvl");
                lvl.style.display = DisplayStyle.Flex;
                lvl.AddToClassList(LvlClasses[Mathf.Clamp(node.CombatLevel, 0, 6)]);
                badges.Add(lvl);
            }

            var dmgPill = CreateDamageKindPill(node);
            badges.Add(dmgPill);
            titleLine.Add(badges);
            content.Add(titleLine);

            var metaRow = BuildMetaRow(node);
            if (metaRow != null) content.Add(metaRow);

            if (!string.IsNullOrEmpty(node.Description))
            {
                if (DescriptionBlocks.IsStructured(node.Description))
                {
                    content.Add(DescriptionBlocks.Build(node.Description, compact: true));
                }
                else
                {
                    var desc = new Label(node.Description);
                    desc.AddToClassList("kit-card-desc");
                    content.Add(desc);
                }
            }

            if (node.Tags.Count > 0)
            {
                var tagsRow = new VisualElement();
                tagsRow.AddToClassList("kit-tags-row");
                for (int i = 0; i < node.Tags.Count; i++)
                    tagsRow.Add(CreateTagChip(node.Tags[i]));
                content.Add(tagsRow);
            }

            mainRow.Add(iconBox);
            mainRow.Add(content);
            card.Add(mainRow);
            return card;
        }

        static Label CreateDamageKindPill(CodexAbilityNode node)
        {
            var pill = new Label();
            pill.AddToClassList("tooltip-meta-pill");
            pill.style.marginRight = 0;
            if (node.IsPassive)
            {
                pill.text = "Пассивная";
            }
            else if (node.DamageKind == DamageKind.Pure)
            {
                pill.text = "Чистый";
                pill.AddToClassList("dmg-pure");
            }
            else if (node.DamageKind == DamageKind.Magical)
            {
                pill.text = "Магический";
                pill.AddToClassList("dmg-magical");
            }
            else if (node.DamageKind == DamageKind.Adaptive)
            {
                pill.text = "Маг. → Чистый";
                pill.AddToClassList("dmg-adaptive");
            }
            else
            {
                pill.text = "Тактическая";
            }
            return pill;
        }

        static VisualElement BuildMetaRow(CodexAbilityNode node)
        {
            bool hasCast = node.CastTime > 0f;
            bool hasCd = node.Cooldown > 0f;
            bool hasSeals = node.SealCost > 0;
            bool hasRange = node.RangeHint > 0f;
            if (!hasCast && !hasCd && !hasSeals && !hasRange && !node.IsOncePerRound)
                return null;

            var meta = new VisualElement();
            meta.AddToClassList("kit-meta-row");

            if (hasSeals)
                AddMetaItem(meta, $"Печати: {node.SealCost}", "meta-seals");
            if (hasCast)
                AddMetaItem(meta, node.CastCountsUp ? $"Заряд: до {node.CastTime:0.##} с" : $"Каст: {node.CastTime:0.##} с", "meta-cast");
            if (hasCd)
                AddMetaItem(meta, $"КД: {node.Cooldown:0.#} с", "meta-cd");
            if (hasRange)
                AddMetaItem(meta, $"Дист.: {node.RangeHint:0} u", "meta-range");

            return meta;
        }

        static void AddMetaItem(VisualElement parent, string text, string cls)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("kit-meta-item");
            lbl.AddToClassList(cls);
            parent.Add(lbl);
        }

        VisualElement AddRelicSummaryCard(ItemId id, string description)
        {
            var card = new VisualElement();
            card.AddToClassList("kit-relic-card");
            if (ItemCatalog.IsRelic(id) && PreviewRelic) card.AddToClassList("active");

            var icon = new VisualElement();
            icon.AddToClassList("kit-relic-icon");
            if (ItemVisual.IconOf(id) is Texture2D tex)
                icon.style.backgroundImage = new StyleBackground(tex);

            var info = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 3 } };
            var title = new Label(ItemVisual.TitleOf(id));
            title.AddToClassList("kit-card-title");
            int cost = ItemCatalog.Cost(id);
            var costLbl = new Label(cost > 0 ? $"{cost:N0} зол." : "От Мастера");
            costLbl.AddToClassList("kit-relic-cost");
            head.Add(title);
            head.Add(costLbl);

            var body = DescriptionBlocks.Build(description, compact: true);

            info.Add(head);
            info.Add(body);
            card.Add(icon);
            card.Add(info);
            bodyContainer.Add(card);
            return card;
        }

        internal static Label CreateTagChip(CodexTag tag)
        {
            var lbl = new Label(tag.Text);
            lbl.AddToClassList("kit-tag");
            lbl.AddToClassList(TagClass(tag.Kind));
            return lbl;
        }

        static string ResolveKeyText(CodexAbilityNode node)
        {
            if (!string.IsNullOrEmpty(node.KeyOverride)) return node.KeyOverride;
            if (node.IsPassive) return "ПАСС.";
            if (node.SlotIndex < 0) return "";
            string key = GameSettings.Current.GetSlotBind(node.SlotIndex).FormatShort();
            return string.IsNullOrEmpty(key) ? "—" : key;
        }

        static string LinkClass(CodexLinkKind kind) => kind switch
        {
            CodexLinkKind.Recast => "branch-recast",
            CodexLinkKind.StanceForm => "branch-stance",
            CodexLinkKind.RouteCommand => "branch-route",
            CodexLinkKind.ComboForm => "branch-combo",
            CodexLinkKind.MasterUpgrade => "branch-upgrade",
            CodexLinkKind.MasterAction => "branch-action",
            _ => "branch-recast",
        };

        static string TagClass(CodexTagKind kind) => kind switch
        {
            CodexTagKind.Relic => "tag-relic",
            CodexTagKind.Combo => "tag-combo",
            CodexTagKind.Synergy => "tag-synergy",
            CodexTagKind.OncePerRound => "tag-once",
            CodexTagKind.Upgrade => "tag-upgrade",
            CodexTagKind.Passive => "tag-passive",
            CodexTagKind.SharedCooldown => "tag-shared",
            _ => "tag-neutral",
        };
    }
}
