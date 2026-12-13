using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Black Market "Контракт (НЕ СВО)" enemy-hero picker modal:
    /// displays all enemy heroes with portraits and paired Masters so the player can schedule
    /// a mutual-vision / 2x-ally-damage / 100%-mirror-damage contract for the next round.
    /// </summary>
    public sealed class ContractTargetPanel
    {
        readonly struct CandidateKey : IEquatable<CandidateKey>
        {
            public readonly int UnitId;
            public readonly string Loadout;
            public readonly string MasterLoadout;
            public readonly bool ActiveThisRound;

            public CandidateKey(int unitId, string loadout, string masterLoadout, bool activeThisRound)
            {
                UnitId = unitId;
                Loadout = loadout ?? "";
                MasterLoadout = masterLoadout ?? "";
                ActiveThisRound = activeThisRound;
            }

            public bool Equals(CandidateKey other) =>
                UnitId == other.UnitId
                && ActiveThisRound == other.ActiveThisRound
                && string.Equals(Loadout, other.Loadout, StringComparison.Ordinal)
                && string.Equals(MasterLoadout, other.MasterLoadout, StringComparison.Ordinal);
        }

        static readonly Color FrameTop = HudTheme.Hex(0x161124);
        static readonly Color FrameBottom = HudTheme.Hex(0x0B0914);
        static readonly Color ContractBorder = HudTheme.Hex(0xA85CF0);
        static readonly Color ContractAccent = HudTheme.Hex(0xE0B0FF);

        readonly Action<int, int> onSelectTarget;
        readonly Action<int, int> onSelectAbilityTarget;
        readonly VisualElement overlay, cardsHost, headerIcon, termsHost;
        readonly Label tierChipLabel, titleLabel, subtitleLabel, footerHintLabel, emptyLabel;
        readonly List<CandidateKey> shownCandidates = new List<CandidateKey>(8);
        readonly List<CandidateKey> scratchCandidates = new List<CandidateKey>(8);

        Simulation currentWorld;
        Unit currentHero;
        int boundSlot = -1;
        int boundAbilityIndex = -1;
        string cardCtaText = "ПОДПИСАТЬ";

        public bool IsOpen { get; private set; }

        public ContractTargetPanel(VisualElement root, Action<int, int> onSelectTarget, Action<int, int> onSelectAbilityTarget = null)
        {
            this.onSelectTarget = onSelectTarget;
            this.onSelectAbilityTarget = onSelectAbilityTarget;

            overlay = El("overlay", "contract-picker-overlay", ignorePick: false, extraClass: "contract-overlay");
            overlay.style.display = DisplayStyle.None;
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && e.target == overlay)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    Close();
                }
            });

            var window = El("contract-window", "contract-picker-window", ignorePick: false, extraClass: "chamfer-host");
            window.Insert(0, new ChamferFrame(
                cut: 12f,
                border: ContractBorder,
                accent: ContractAccent,
                shadow: 10f,
                sheen: 0.06f,
                top: FrameTop,
                bottom: FrameBottom));

            var header = El("contract-header", ignorePick: false);
            var headerLeft = El("contract-header-left");

            headerIcon = El("contract-header-icon");
            var iconTex = ItemVisual.IconOf(ItemId.Contract) ?? Resources.Load<Texture2D>("Hud/item_contract");
            if (iconTex != null) headerIcon.style.backgroundImage = new StyleBackground(iconTex);
            headerLeft.Add(headerIcon);

            var titleCol = El("contract-title-col");
            var titleRow = El("contract-title-row");
            tierChipLabel = Lbl("ЧЁРНЫЙ РЫНОК", "contract-tier-chip");
            titleLabel = Lbl("КОНТРАКТ (НЕ СВО)", "contract-title");
            titleRow.Add(tierChipLabel);
            titleRow.Add(titleLabel);
            titleCol.Add(titleRow);
            subtitleLabel = Lbl("Выберите вражеского героя — эффект активируется в следующем раунде", "contract-subtitle");
            titleCol.Add(subtitleLabel);
            headerLeft.Add(titleCol);

            var closeBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                Close();
            })
            {
                name = "contract-close-btn",
                text = "✕",
                tooltip = "Закрыть (Esc)",
            };
            closeBtn.AddToClassList("contract-close-btn");

            header.Add(headerLeft);
            header.Add(closeBtn);
            window.Add(header);

            termsHost = El("contract-terms");
            PopulateContractTerms();
            window.Add(termsHost);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("contract-list-scroll");
            cardsHost = El("contract-cards-host", "contract-cards-host", ignorePick: false);
            scroll.Add(cardsHost);
            window.Add(scroll);

            emptyLabel = Lbl("Нет доступных вражеских героев в матче", "contract-empty", "contract-empty");
            emptyLabel.style.display = DisplayStyle.None;
            window.Add(emptyLabel);

            footerHintLabel = Lbl("ЛКМ по карточке — подписать контракт на следующий раунд · Esc — закрыть", "contract-footer-hint");
            window.Add(footerHintLabel);
            overlay.Add(window);

            // Insert before #menu so the F10 sandbox drawer stays accessible beside the modal.
            var host = root?.Q("hud-root") ?? root;
            var menuEl = host?.Q("menu");
            if (host != null)
            {
                int idx = menuEl != null ? host.IndexOf(menuEl) : -1;
                if (idx >= 0) host.Insert(idx, overlay);
                else host.Add(overlay);
            }
        }

        void PopulateContractTerms()
        {
            termsHost.Clear();
            termsHost.style.display = DisplayStyle.Flex;
            termsHost.Add(Lbl("• Взаимный обзор самой цели в тумане войны (без обзора вокруг неё)", "contract-term-item"));
            termsHost.Add(Lbl("• ×2 урона от союзников цели контракта", "contract-term-item"));
            termsHost.Add(Lbl($"• {ItemCatalog.ContractMirrorDamagePercent:0}% зеркального летального урона при атаке друг друга", "contract-term-item"));
        }

        public void Open(Unit hero, int slot)
        {
            boundSlot = slot;
            boundAbilityIndex = -1;
            currentHero = hero;
            cardCtaText = "ПОДПИСАТЬ";
            var iconTex = ItemVisual.IconOf(ItemId.Contract) ?? Resources.Load<Texture2D>("Hud/item_contract");
            headerIcon.style.backgroundImage = iconTex != null ? new StyleBackground(iconTex) : StyleKeyword.None;
            tierChipLabel.text = "ЧЁРНЫЙ РЫНОК";
            titleLabel.text = "КОНТРАКТ (НЕ СВО)";
            subtitleLabel.text = "Выберите вражеского героя — эффект активируется в следующем раунде";
            footerHintLabel.text = "ЛКМ по карточке — подписать контракт на следующий раунд · Esc — закрыть";
            PopulateContractTerms();
            shownCandidates.Clear();
            IsOpen = true;
            overlay.style.display = DisplayStyle.Flex;
            if (currentWorld != null && hero != null)
                Refresh(currentWorld, hero, force: true);
        }

        public void Toggle(Unit hero, int slot)
        {
            if (IsOpen && boundSlot == slot && boundAbilityIndex < 0 && currentHero == hero) Close();
            else Open(hero, slot);
        }

        public void OpenForAbility(Unit hero, int abilityIndex, AbilityVisual vis)
        {
            boundSlot = -1;
            boundAbilityIndex = abilityIndex;
            currentHero = hero;
            cardCtaText = "ВЫБРАТЬ";
            var iconTex = vis?.IconTexture;
            headerIcon.style.backgroundImage = iconTex != null ? new StyleBackground(iconTex) : StyleKeyword.None;
            tierChipLabel.text = "ВЫБОР ЦЕЛИ";
            titleLabel.text = !string.IsNullOrEmpty(vis?.Title) ? vis.Title.ToUpperInvariant() : "ВЫБОР ПРОТИВНИКА";
            subtitleLabel.text = "Выберите вражеского героя — способность применится через туман войны";
            footerHintLabel.text = "ЛКМ по карточке — применить на выбранного врага · Esc — закрыть";
            termsHost.Clear();
            termsHost.style.display = DisplayStyle.None;
            shownCandidates.Clear();
            IsOpen = true;
            overlay.style.display = DisplayStyle.Flex;
            if (currentWorld != null && hero != null)
                Refresh(currentWorld, hero, force: true);
        }

        public void ToggleForAbility(Unit hero, int abilityIndex, AbilityVisual vis)
        {
            if (IsOpen && boundAbilityIndex == abilityIndex && boundSlot < 0 && currentHero == hero) Close();
            else OpenForAbility(hero, abilityIndex, vis);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            boundSlot = -1;
            boundAbilityIndex = -1;
            overlay.style.display = DisplayStyle.None;
            shownCandidates.Clear();
        }

        public void Update(Simulation world, Unit hero)
        {
            currentWorld = world;
            currentHero = hero;
            if (!IsOpen) return;
            if (world == null || hero == null || !hero.IsAlive)
            {
                Close();
                return;
            }
            if (boundAbilityIndex >= 0)
            {
                var active = (uint)boundAbilityIndex < (uint)hero.Abilities.Count
                    ? world.ActiveForm(hero, boundAbilityIndex)
                    : null;
                if (!(active is IEnemyHeroPickerAbility picker) || !picker.UsesEnemyHeroPicker(world, hero))
                {
                    Close();
                    return;
                }
            }
            else if (boundSlot < 0 || boundSlot >= ItemCatalog.MainSlotCount
                || hero.Inventory[boundSlot].Id != ItemId.Contract
                || hero.Inventory[boundSlot].CooldownRemaining > 0f)
            {
                Close();
                return;
            }
            Refresh(world, hero, force: false);
        }

        void Refresh(Simulation world, Unit ownHero, bool force)
        {
            scratchCandidates.Clear();
            IEnemyHeroPickerAbility abilityPicker = boundAbilityIndex >= 0 && (uint)boundAbilityIndex < (uint)ownHero.Abilities.Count
                ? world.ActiveForm(ownHero, boundAbilityIndex) as IEnemyHeroPickerAbility
                : null;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || string.IsNullOrEmpty(u.Loadout) || u.Team == ownHero.Team)
                    continue;
                if (abilityPicker != null && !abilityPicker.CanPickEnemyHero(world, ownHero, u))
                    continue;
                var master = world.GetMaster(u);
                string masterLoadout = master != null ? master.Loadout : "";
                bool activeNow = abilityPicker == null && ContractModifier.FindPartnerLink(ownHero, u.Id) != null;
                scratchCandidates.Add(new CandidateKey(u.Id, u.Loadout, masterLoadout, activeNow));
            }

            if (!force && CandidatesMatch())
                return;

            shownCandidates.Clear();
            for (int i = 0; i < scratchCandidates.Count; i++)
                shownCandidates.Add(scratchCandidates[i]);

            cardsHost.Clear();
            emptyLabel.style.display = shownCandidates.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            for (int i = 0; i < shownCandidates.Count; i++)
                cardsHost.Add(BuildCandidateCard(shownCandidates[i]));
        }

        bool CandidatesMatch()
        {
            if (shownCandidates.Count != scratchCandidates.Count) return false;
            for (int i = 0; i < shownCandidates.Count; i++)
                if (!shownCandidates[i].Equals(scratchCandidates[i])) return false;
            return true;
        }

        VisualElement BuildCandidateCard(CandidateKey cand)
        {
            var heroVis = HeroVisual.For(cand.Loadout);
            var card = El("contract-hero-card", $"contract-target-{cand.UnitId}", ignorePick: false);
            if (cand.ActiveThisRound) card.AddToClassList("is-active-contract");

            var portrait = El("contract-hero-portrait");
            if (heroVis?.PortraitTexture != null)
                portrait.style.backgroundImage = new StyleBackground(heroVis.PortraitTexture);
            card.Add(portrait);

            var info = El("contract-hero-info");
            var nameRow = El("contract-hero-name-row");
            nameRow.Add(Lbl(heroVis?.Name ?? cand.Loadout, "contract-hero-name"));
            if (cand.ActiveThisRound)
                nameRow.Add(Lbl("АКТИВЕН СЕЙЧАС", "contract-active-pill"));
            info.Add(nameRow);

            string masterText = !string.IsNullOrEmpty(cand.MasterLoadout)
                ? $"Мастер: {HeroVisual.For(cand.MasterLoadout).Name}"
                : "Без мастера";
            info.Add(Lbl(masterText, "contract-hero-master"));
            card.Add(info);

            var action = Lbl(cardCtaText, "contract-card-cta");
            card.Add(action);

            int targetId = cand.UnitId;
            card.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                e.StopPropagation();
                int slot = boundSlot;
                int abilityIdx = boundAbilityIndex;
                if (slot < 0 && abilityIdx < 0) return;
                GameAudioManager.PlayUiClick();
                Close();
                if (abilityIdx >= 0) onSelectAbilityTarget?.Invoke(abilityIdx, targetId);
                else onSelectTarget?.Invoke(slot, targetId);
            });
            return card;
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
    }
}
