using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// HUD overlay for the Round 16 Triad Duel ("ТРИУМВИРАТ 3 В 1", 3v3+):
    /// 1) During <see cref="DuelPhase.Selection"/>: compact top role-picker deck with 3 clickable role buttons
    ///    (Голова / Руки / Ноги), showing live team claims and the currently volunteered Hero on the Entry Seal;
    /// 2) During <see cref="DuelPhase.Intro"/> and <see cref="DuelPhase.Fighting"/>: non-blocking top role banner
    ///    displaying the local player's assigned role, concise 1-line controls hint, and the 3 pilot chips
    ///    (clickable in solo sandbox to swap between Head / Hands / Legs live).
    /// </summary>
    internal sealed class TriadRolePanel
    {
        static readonly TriadRole[] Roles = { TriadRole.Head, TriadRole.Hands, TriadRole.Legs };

        static readonly Color HeadAccent = new Color(0.95f, 0.36f, 0.34f, 1f);
        static readonly Color HandsAccent = new Color(0.24f, 0.86f, 0.98f, 1f);
        static readonly Color LegsAccent = new Color(0.32f, 0.90f, 0.56f, 1f);
        static readonly Color SpecAccent = new Color(0.66f, 0.72f, 0.80f, 1f);

        readonly GameNet net;
        readonly PlayerInput playerInput;

        // Selection role picker
        readonly VisualElement selectionWrap;
        readonly Label selectionSealLabel;
        readonly Button[] roleBtns = new Button[3];
        readonly VisualElement[] roleIcons = new VisualElement[3];
        readonly Label[] roleHolderLabels = new Label[3];
        readonly Label[] roleStateLabels = new Label[3];

        // Arena active role strip
        readonly VisualElement arenaWrap;
        readonly VisualElement arenaCard;
        readonly Label arenaOwnRoleLabel;
        readonly Label arenaOwnHintLabel;
        readonly Button[] pilotChips = new Button[3];
        readonly Label[] pilotChipTexts = new Label[3];
        readonly int[] pilotChipUnitIds = { -1, -1, -1 };

        int lastSelSig = int.MinValue;
        int lastArenaSig = int.MinValue;

        public TriadRolePanel(VisualElement root, GameNet net, PlayerInput playerInput)
        {
            this.net = net;
            this.playerInput = playerInput;

            // ── Selection role picker (centered below #round-countdown) ──────
            selectionWrap = new VisualElement { name = "triad-role-picker", pickingMode = PickingMode.Ignore };
            selectionWrap.style.position = Position.Absolute;
            selectionWrap.style.top = 152;
            selectionWrap.style.left = 0;
            selectionWrap.style.right = 0;
            selectionWrap.style.alignItems = Align.Center;
            selectionWrap.style.display = DisplayStyle.None;

            var pickerBox = new VisualElement { pickingMode = PickingMode.Position };
            pickerBox.style.flexDirection = FlexDirection.Column;
            pickerBox.style.alignItems = Align.Stretch;
            pickerBox.style.minWidth = 540;
            pickerBox.style.maxWidth = 660;
            HudChrome.StyleBox(
                pickerBox,
                padV: 8,
                padH: 12,
                bg: new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.94f),
                border: HudTheme.Gold,
                radius: 8);
            pickerBox.style.borderTopWidth = 2f;

            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.marginBottom = 6;

            var title = new Label("ТРИУМВИРАТ · ВЫБОР РОЛЕЙ") { pickingMode = PickingMode.Ignore };
            title.style.fontSize = 11.5f;
            title.style.letterSpacing = 0.8f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HudTheme.GoldBright;

            selectionSealLabel = new Label("ГЕРОЙ НА КРУГЕ: СЛУЧАЙНЫЙ") { pickingMode = PickingMode.Ignore };
            selectionSealLabel.style.fontSize = 10.5f;
            selectionSealLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            selectionSealLabel.style.color = HudTheme.Steel;

            headerRow.Add(title);
            headerRow.Add(selectionSealLabel);
            pickerBox.Add(headerRow);

            var cardsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            cardsRow.style.flexDirection = FlexDirection.Row;
            cardsRow.style.justifyContent = Justify.SpaceBetween;

            for (int i = 0; i < 3; i++)
            {
                var role = Roles[i];
                var accent = RoleAccent(role);
                var btn = new Button(() => OnRoleButtonClicked(role))
                {
                    name = $"triad-role-btn-{i}",
                };
                btn.style.flexGrow = 1;
                btn.style.flexBasis = 0;
                btn.style.flexDirection = FlexDirection.Column;
                btn.style.alignItems = Align.Stretch;
                btn.style.marginLeft = i == 0 ? 0 : 6;
                btn.style.marginRight = 0;
                btn.style.marginTop = 0;
                btn.style.marginBottom = 0;
                HudChrome.StyleBox(
                    btn,
                    padV: 6,
                    padH: 8,
                    bg: new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.96f),
                    border: new Color(accent.r, accent.g, accent.b, 0.45f),
                    radius: 6);

                var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
                topLine.style.flexDirection = FlexDirection.Row;
                topLine.style.alignItems = Align.Center;
                topLine.style.justifyContent = Justify.SpaceBetween;
                topLine.style.marginBottom = 3;

                var roleTitle = new Label(RoleShortTitle(role)) { pickingMode = PickingMode.Ignore };
                roleTitle.style.fontSize = 12f;
                roleTitle.style.letterSpacing = 0.6f;
                roleTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                roleTitle.style.color = accent;

                var stateLbl = new Label("СВОБОДНО") { pickingMode = PickingMode.Ignore };
                stateLbl.style.fontSize = 9.5f;
                stateLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                stateLbl.style.color = HudTheme.Steel;

                topLine.Add(roleTitle);
                topLine.Add(stateLbl);
                btn.Add(topLine);

                var desc = new Label(RoleShortDuty(role)) { pickingMode = PickingMode.Ignore };
                desc.style.fontSize = 10f;
                desc.style.color = HudTheme.Text;
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginBottom = 5;
                btn.Add(desc);

                var holderRow = new VisualElement { pickingMode = PickingMode.Ignore };
                holderRow.style.flexDirection = FlexDirection.Row;
                holderRow.style.alignItems = Align.Center;

                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.style.width = 20;
                icon.style.height = 20;
                icon.style.marginRight = 6;
                icon.style.flexShrink = 0;
                icon.style.backgroundColor = HudTheme.Ink;
                HudChrome.Border(icon, 1, new Color(accent.r, accent.g, accent.b, 0.5f), 4);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                icon.style.display = DisplayStyle.None;

                var holderLbl = new Label("Нажмите, чтобы занять") { pickingMode = PickingMode.Ignore };
                holderLbl.style.fontSize = 10f;
                holderLbl.style.color = HudTheme.Steel;
                holderLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                holderLbl.style.overflow = Overflow.Hidden;
                holderLbl.style.textOverflow = TextOverflow.Ellipsis;
                holderLbl.style.whiteSpace = WhiteSpace.NoWrap;

                holderRow.Add(icon);
                holderRow.Add(holderLbl);
                btn.Add(holderRow);

                roleBtns[i] = btn;
                roleIcons[i] = icon;
                roleHolderLabels[i] = holderLbl;
                roleStateLabels[i] = stateLbl;
                cardsRow.Add(btn);
            }

            pickerBox.Add(cardsRow);

            var footHint = new Label("Встаньте на круг в зале, чтобы выбрать героя. Незанятые роли распределятся случайно.") { pickingMode = PickingMode.Ignore };
            footHint.style.fontSize = 9.5f;
            footHint.style.color = HudTheme.Steel;
            footHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            footHint.style.marginTop = 5;
            pickerBox.Add(footHint);

            selectionWrap.Add(pickerBox);
            HudChrome.MountInHudRoot(root, selectionWrap);

            // ── Arena live role banner (non-blocking) ────────────────────────
            arenaWrap = new VisualElement { name = "triad-arena-banner", pickingMode = PickingMode.Ignore };
            arenaWrap.style.position = Position.Absolute;
            arenaWrap.style.top = 152;
            arenaWrap.style.left = 0;
            arenaWrap.style.right = 0;
            arenaWrap.style.alignItems = Align.Center;
            arenaWrap.style.display = DisplayStyle.None;

            arenaCard = new VisualElement { pickingMode = PickingMode.Ignore };
            arenaCard.style.flexDirection = FlexDirection.Column;
            arenaCard.style.alignItems = Align.Center;
            HudChrome.StyleBox(
                arenaCard,
                padV: 5,
                padH: 14,
                bg: new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.88f),
                border: HudTheme.Gold,
                radius: 7);

            arenaOwnRoleLabel = new Label("") { pickingMode = PickingMode.Ignore };
            arenaOwnRoleLabel.style.fontSize = 12f;
            arenaOwnRoleLabel.style.letterSpacing = 0.7f;
            arenaOwnRoleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            arenaOwnRoleLabel.style.color = HudTheme.GoldBright;

            arenaOwnHintLabel = new Label("") { pickingMode = PickingMode.Ignore };
            arenaOwnHintLabel.style.fontSize = 10f;
            arenaOwnHintLabel.style.color = HudTheme.Steel;
            arenaOwnHintLabel.style.marginTop = 1;

            var chipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            chipsRow.style.flexDirection = FlexDirection.Row;
            chipsRow.style.alignItems = Align.Center;
            chipsRow.style.marginTop = 4;

            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                var accent = RoleAccent(Roles[i]);
                var chip = new Button(() => OnPilotChipClicked(slotIdx))
                {
                    name = $"triad-pilot-chip-{i}",
                    pickingMode = PickingMode.Ignore,
                };
                chip.style.marginLeft = i == 0 ? 0 : 6;
                chip.style.marginRight = 0;
                chip.style.marginTop = 0;
                chip.style.marginBottom = 0;
                HudChrome.StyleBox(
                    chip,
                    padV: 2,
                    padH: 7,
                    bg: new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.90f),
                    border: new Color(accent.r, accent.g, accent.b, 0.45f),
                    radius: 4);

                var lbl = new Label("") { pickingMode = PickingMode.Ignore };
                lbl.style.fontSize = 9.5f;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = HudTheme.Text;
                chip.Add(lbl);

                pilotChips[i] = chip;
                pilotChipTexts[i] = lbl;
                chipsRow.Add(chip);
            }

            arenaCard.Add(arenaOwnRoleLabel);
            arenaCard.Add(arenaOwnHintLabel);
            arenaCard.Add(chipsRow);
            arenaWrap.Add(arenaCard);
            HudChrome.MountInHudRoot(root, arenaWrap);
        }

        void OnRoleButtonClicked(TriadRole role)
        {
            GameAudioManager.PlayUiClick();
            net?.RequestSelectTriadRole(role);
        }

        void OnPilotChipClicked(int slotIdx)
        {
            if (net == null || !net.CanCommandForeignUnits || playerInput == null) return;
            int unitId = pilotChipUnitIds[slotIdx];
            if (unitId < 0) return;
            GameAudioManager.PlayUiClick();
            playerInput.InspectUnit(unitId);
        }

        public void Update(Simulation world, Unit ownHero, Unit actorHero, bool suppress)
        {
            if (suppress || world == null || !world.Rounds.Enabled || !world.Rounds.Active
                || world.Rounds.MatchEnded || !world.Rounds.Duel.IsTriad || world.IsEventBriefingPaused)
            {
                HudChrome.SetDisplay(selectionWrap, DisplayStyle.None);
                HudChrome.SetDisplay(arenaWrap, DisplayStyle.None);
                lastSelSig = int.MinValue;
                lastArenaSig = int.MinValue;
                return;
            }

            var duel = world.Rounds.Duel;
            var viewHero = actorHero ?? ownHero;
            int team = viewHero != null ? viewHero.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            if (team != 0 && team != 1) team = 0;

            if (duel.IsSelection)
            {
                HudChrome.SetDisplay(arenaWrap, DisplayStyle.None);
                HudChrome.SetDisplay(selectionWrap, DisplayStyle.Flex);
                lastArenaSig = int.MinValue;
                UpdateSelectionUi(world, viewHero, team);
                return;
            }

            if (duel.IsIntro || duel.IsFighting)
            {
                HudChrome.SetDisplay(selectionWrap, DisplayStyle.None);
                HudChrome.SetDisplay(arenaWrap, DisplayStyle.Flex);
                lastSelSig = int.MinValue;
                UpdateArenaUi(world, viewHero, team);
                return;
            }

            HudChrome.SetDisplay(selectionWrap, DisplayStyle.None);
            HudChrome.SetDisplay(arenaWrap, DisplayStyle.None);
        }

        void UpdateSelectionUi(Simulation world, Unit actorHero, int team)
        {
            var duel = world.Rounds.Duel;
            int candId = duel.CandidateOf(team);
            int hId = duel.TriadPilotOf(team, TriadRole.Head);
            int haId = duel.TriadPilotOf(team, TriadRole.Hands);
            int lId = duel.TriadPilotOf(team, TriadRole.Legs);
            int actorId = actorHero != null ? actorHero.Id : -1;
            int sig = HashCode.Combine(team, candId, hId, haId, lId, actorId);
            if (sig == lastSelSig) return;
            lastSelSig = sig;

            if (candId >= 0 && world.GetUnit(candId) is Unit cand)
            {
                string heroName = HeroShortName(cand);
                selectionSealLabel.text = $"ГЕРОЙ НА КРУГЕ: {heroName}";
                selectionSealLabel.style.color = LegsAccent;
            }
            else
            {
                selectionSealLabel.text = "ГЕРОЙ НА КРУГЕ: СЛУЧАЙНЫЙ";
                selectionSealLabel.style.color = HudTheme.Steel;
            }

            int[] holders = { hId, haId, lId };
            for (int i = 0; i < 3; i++)
            {
                var role = Roles[i];
                var accent = RoleAccent(role);
                int holderId = holders[i];
                bool isMe = actorId >= 0 && holderId == actorId;
                bool takenByOther = holderId >= 0 && !isMe;
                var holderUnit = holderId >= 0 ? world.GetUnit(holderId) : null;

                roleBtns[i].SetEnabled(actorHero != null && !takenByOther);
                HudChrome.BorderColor(roleBtns[i], isMe ? HudTheme.GoldBright
                    : takenByOther ? new Color(HudTheme.LineStrong.r, HudTheme.LineStrong.g, HudTheme.LineStrong.b, 0.7f)
                    : new Color(accent.r, accent.g, accent.b, 0.65f));
                roleBtns[i].style.borderTopWidth = isMe ? 2f : 1f;
                roleBtns[i].style.borderBottomWidth = isMe ? 2f : 1f;
                roleBtns[i].style.borderLeftWidth = isMe ? 2f : 1f;
                roleBtns[i].style.borderRightWidth = isMe ? 2f : 1f;
                roleBtns[i].style.backgroundColor = isMe
                    ? new Color(accent.r * 0.22f + 0.08f, accent.g * 0.22f + 0.08f, accent.b * 0.22f + 0.08f, 0.96f)
                    : takenByOther
                        ? new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.75f)
                        : new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.96f);

                if (isMe)
                {
                    roleStateLabels[i].text = "ВАША РОЛЬ";
                    roleStateLabels[i].style.color = HudTheme.GoldBright;
                }
                else if (takenByOther)
                {
                    roleStateLabels[i].text = "ЗАНЯТО";
                    roleStateLabels[i].style.color = HudTheme.Steel;
                }
                else
                {
                    roleStateLabels[i].text = "СВОБОДНО";
                    roleStateLabels[i].style.color = accent;
                }

                if (holderUnit != null)
                {
                    var look = HeroVisual.For(holderUnit);
                    var tex = look.PortraitTexture;
                    if (tex != null)
                    {
                        roleIcons[i].style.backgroundImage = new StyleBackground(tex);
                        HudChrome.SetDisplay(roleIcons[i], DisplayStyle.Flex);
                    }
                    else
                    {
                        HudChrome.SetDisplay(roleIcons[i], DisplayStyle.None);
                    }
                    roleHolderLabels[i].text = PlayerOrHeroName(holderUnit);
                    roleHolderLabels[i].style.color = isMe ? HudTheme.Text : HudTheme.Steel;
                }
                else
                {
                    HudChrome.SetDisplay(roleIcons[i], DisplayStyle.None);
                    roleHolderLabels[i].text = actorHero != null ? "Нажмите, чтобы занять" : "Свободно";
                    roleHolderLabels[i].style.color = HudTheme.Steel;
                }
            }
        }

        void UpdateArenaUi(Simulation world, Unit actorHero, int team)
        {
            var duel = world.Rounds.Duel;
            var myRole = actorHero != null ? duel.GetTriadRole(actorHero) : TriadRole.None;
            int hId = duel.TriadPilotOf(team, TriadRole.Head);
            int haId = duel.TriadPilotOf(team, TriadRole.Hands);
            int lId = duel.TriadPilotOf(team, TriadRole.Legs);
            bool canSwitchSandbox = net != null && net.CanCommandForeignUnits;
            int actorId = actorHero != null ? actorHero.Id : -1;
            int sig = HashCode.Combine(team, (int)myRole, hId, haId, lId, actorId, canSwitchSandbox);
            if (sig == lastArenaSig) return;
            lastArenaSig = sig;

            var accent = RoleAccent(myRole);
            HudChrome.BorderColor(arenaCard, accent);
            arenaOwnRoleLabel.style.color = accent;
            arenaOwnRoleLabel.text = myRole switch
            {
                TriadRole.Head => "ВАША РОЛЬ: ГОЛОВА · СПОСОБНОСТИ ГЕРОЯ",
                TriadRole.Hands => "ВАША РОЛЬ: РУКИ · КУРСОР · ПРЕДМЕТЫ · МАСТЕР",
                TriadRole.Legs => "ВАША РОЛЬ: НОГИ · ПЕРЕДВИЖЕНИЕ И АВТОАТАКИ",
                _ => "ЗРИТЕЛЬ ТРИУМВИРАТА",
            };
            arenaOwnHintLabel.text = myRole switch
            {
                TriadRole.Head => "Нажимайте Q/W/E/D/F/R/T — умения летят в точку прицела Рук (S отменяет каст).",
                TriadRole.Hands => "Ведите курсор для Головы, прожимайте 1–6 (предметы) и единственного Мастера героя.",
                TriadRole.Legs => "Кликайте ПКМ для перемещения и А-клик для автоатак (S останавливает шаг).",
                _ => "Вы наблюдаете за общим героем команды и курсором Рук.",
            };

            int[] holders = { hId, haId, lId };
            for (int i = 0; i < 3; i++)
            {
                var role = Roles[i];
                int uid = holders[i];
                pilotChipUnitIds[i] = uid;
                var u = uid >= 0 ? world.GetUnit(uid) : null;
                bool activeChip = actorId >= 0 && uid == actorId;
                var chipAccent = RoleAccent(role);
                pilotChips[i].pickingMode = canSwitchSandbox && uid >= 0 ? PickingMode.Position : PickingMode.Ignore;
                pilotChips[i].SetEnabled(true);
                HudChrome.BorderColor(pilotChips[i], activeChip ? HudTheme.GoldBright : new Color(chipAccent.r, chipAccent.g, chipAccent.b, 0.42f));
                pilotChips[i].style.backgroundColor = activeChip
                    ? new Color(chipAccent.r * 0.25f + 0.08f, chipAccent.g * 0.25f + 0.08f, chipAccent.b * 0.25f + 0.08f, 0.96f)
                    : new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.85f);
                string who = u != null ? PlayerOrHeroName(u) : "—";
                pilotChipTexts[i].text = $"{RoleShortTitle(role)}: {who}";
                pilotChipTexts[i].style.color = activeChip ? HudTheme.GoldBright : HudTheme.Text;
            }
        }

        string PlayerOrHeroName(Unit u)
        {
            string nick = net != null ? net.GetPlayerNameForUnit(u.Id) : null;
            if (!string.IsNullOrWhiteSpace(nick)) return nick;
            return HeroShortName(u);
        }

        static string HeroShortName(Unit u)
        {
            var look = HeroVisual.For(u);
            return (look.ShortName ?? look.Name ?? u.Loadout ?? "?").ToUpperInvariant();
        }

        internal static Color RoleAccent(TriadRole role) => role switch
        {
            TriadRole.Head => HeadAccent,
            TriadRole.Hands => HandsAccent,
            TriadRole.Legs => LegsAccent,
            _ => SpecAccent,
        };

        internal static string RoleShortTitle(TriadRole role) => role switch
        {
            TriadRole.Head => "ГОЛОВА",
            TriadRole.Hands => "РУКИ",
            TriadRole.Legs => "НОГИ",
            _ => "ЗРИТЕЛЬ",
        };

        internal static string RoleShortDuty(TriadRole role) => role switch
        {
            TriadRole.Head => "Нажимает кнопки героя (Q/W/E/D/F/R/T). Прицел идёт по курсору Рук.",
            TriadRole.Hands => "Водит общий курсор, прожимает предметы (1–6) и единственного Мастера.",
            TriadRole.Legs => "Управляет шагами (ПКМ), автоатаками (А-клик) и зонами на земле.",
            _ => "",
        };
    }
}
