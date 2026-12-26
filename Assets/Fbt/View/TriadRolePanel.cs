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
        readonly VisualElement rootEl;
        VisualElement roundCountdownEl;
        VisualElement matchBannersEl;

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
        readonly Label arenaMalfunctionLabel;
        readonly Button[] pilotChips = new Button[3];
        readonly Label[] pilotChipTexts = new Label[3];
        readonly int[] pilotChipUnitIds = { -1, -1, -1 };

        int lastSelSig = int.MinValue;
        int lastArenaSig = int.MinValue;
        float lastSelTop = float.NaN;
        float lastArenaTop = float.NaN;

        public TriadRolePanel(VisualElement root, GameNet net, PlayerInput playerInput)
        {
            this.net = net;
            this.playerInput = playerInput;
            rootEl = root;

            // ── Selection role picker (centered cleanly below #round-countdown) ──
            selectionWrap = new VisualElement { name = "triad-role-picker", pickingMode = PickingMode.Ignore };
            selectionWrap.style.position = Position.Absolute;
            selectionWrap.style.top = 162;
            selectionWrap.style.left = 0;
            selectionWrap.style.right = 0;
            selectionWrap.style.alignItems = Align.Center;
            selectionWrap.style.display = DisplayStyle.None;

            var pickerBox = new VisualElement { pickingMode = PickingMode.Position };
            pickerBox.style.flexDirection = FlexDirection.Column;
            pickerBox.style.alignItems = Align.Stretch;
            pickerBox.style.width = 720;
            pickerBox.style.maxWidth = Length.Percent(92);
            HudChrome.StyleBox(
                pickerBox,
                padV: 10,
                padH: 14,
                bg: new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.95f),
                border: HudTheme.Gold,
                radius: 8);
            pickerBox.style.borderTopWidth = 2f;

            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.marginBottom = 8;

            var title = HudChrome.Lbl("ТРИУМВИРАТ · ВЫБОР РОЛЕЙ", 11.5f, HudTheme.GoldBright, FontStyle.Bold);
            title.style.letterSpacing = 0.8f;

            selectionSealLabel = HudChrome.Lbl("ГЕРОЙ НА КРУГЕ: СЛУЧАЙНЫЙ", 10.5f, HudTheme.Steel, FontStyle.Bold);

            headerRow.Add(title);
            headerRow.Add(selectionSealLabel);
            pickerBox.Add(headerRow);

            var cardsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            cardsRow.style.flexDirection = FlexDirection.Row;
            cardsRow.style.alignItems = Align.Stretch;
            cardsRow.style.justifyContent = Justify.SpaceBetween;

            for (int i = 0; i < 3; i++)
            {
                var role = Roles[i];
                var accent = RoleAccent(role);
                var btn = new Button(() => OnRoleButtonClicked(role))
                {
                    name = $"triad-role-btn-{i}",
                };
                btn.AddToClassList("hud-card-btn");
                btn.style.height = StyleKeyword.Auto;
                btn.style.minHeight = 0;
                btn.style.flexGrow = 1;
                btn.style.flexBasis = 0;
                btn.style.minWidth = 0;
                btn.style.flexDirection = FlexDirection.Column;
                btn.style.alignItems = Align.Stretch;
                btn.style.justifyContent = Justify.SpaceBetween;
                btn.style.marginLeft = i == 0 ? 0 : 8;
                btn.style.marginRight = 0;
                btn.style.marginTop = 0;
                btn.style.marginBottom = 0;
                HudChrome.StyleBox(
                    btn,
                    padV: 8,
                    padH: 10,
                    bg: new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.96f),
                    border: new Color(accent.r, accent.g, accent.b, 0.45f),
                    radius: 6);

                var topContent = new VisualElement { pickingMode = PickingMode.Ignore };
                topContent.style.flexDirection = FlexDirection.Column;
                topContent.style.alignItems = Align.Stretch;

                var topLine = new VisualElement { pickingMode = PickingMode.Ignore };
                topLine.style.flexDirection = FlexDirection.Row;
                topLine.style.alignItems = Align.Center;
                topLine.style.justifyContent = Justify.SpaceBetween;
                topLine.style.marginBottom = 5;

                var roleTitle = HudChrome.Lbl(RoleShortTitle(role), 12f, accent, FontStyle.Bold);
                roleTitle.style.letterSpacing = 0.6f;
                roleTitle.style.flexShrink = 0;

                var stateLbl = HudChrome.Lbl("СВОБОДНО", 9.5f, HudTheme.Steel, FontStyle.Bold);
                stateLbl.style.flexShrink = 0;
                stateLbl.style.marginLeft = 6;

                topLine.Add(roleTitle);
                topLine.Add(stateLbl);
                topContent.Add(topLine);

                var desc = HudChrome.Lbl(RoleShortDuty(role), 10.5f, HudTheme.Text, FontStyle.Normal);
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.unityTextAlign = TextAnchor.UpperLeft;
                topContent.Add(desc);
                btn.Add(topContent);

                var holderRow = new VisualElement { pickingMode = PickingMode.Ignore };
                holderRow.style.flexDirection = FlexDirection.Row;
                holderRow.style.alignItems = Align.Center;
                holderRow.style.minHeight = 24;
                holderRow.style.marginTop = 8;
                holderRow.style.paddingTop = 6;
                holderRow.style.borderTopWidth = 1;
                holderRow.style.borderTopColor = new Color(HudTheme.Line.r, HudTheme.Line.g, HudTheme.Line.b, 0.78f);

                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.style.width = 20;
                icon.style.height = 20;
                icon.style.marginRight = 6;
                icon.style.flexShrink = 0;
                icon.style.backgroundColor = HudTheme.Ink;
                HudChrome.Border(icon, 1, new Color(accent.r, accent.g, accent.b, 0.5f), 4);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                icon.style.display = DisplayStyle.None;

                var holderLbl = HudChrome.Lbl("Нажмите, чтобы занять", 10f, HudTheme.Steel, FontStyle.Bold);
                holderLbl.style.flexGrow = 1;
                holderLbl.style.flexShrink = 1;
                holderLbl.style.minWidth = 0;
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

            var footHint = HudChrome.Lbl("Встаньте на круг в зале, чтобы выбрать героя. Незанятые роли распределятся случайно.", 10f, HudTheme.Steel);
            footHint.style.whiteSpace = WhiteSpace.Normal;
            footHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            footHint.style.marginTop = 7;
            pickerBox.Add(footHint);

            selectionWrap.Add(pickerBox);
            HudChrome.MountInHudRoot(root, selectionWrap);

            // ── Arena live role banner (non-blocking) ────────────────────────
            arenaWrap = new VisualElement { name = "triad-arena-banner", pickingMode = PickingMode.Ignore };
            arenaWrap.style.position = Position.Absolute;
            arenaWrap.style.top = 128;
            arenaWrap.style.left = 0;
            arenaWrap.style.right = 0;
            arenaWrap.style.alignItems = Align.Center;
            arenaWrap.style.display = DisplayStyle.None;

            arenaCard = new VisualElement { pickingMode = PickingMode.Ignore };
            arenaCard.style.flexDirection = FlexDirection.Column;
            arenaCard.style.alignItems = Align.Center;
            arenaCard.style.maxWidth = 680;
            HudChrome.StyleBox(
                arenaCard,
                padV: 6,
                padH: 14,
                bg: new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.90f),
                border: HudTheme.Gold,
                radius: 7);

            arenaOwnRoleLabel = HudChrome.Lbl("", 12f, HudTheme.GoldBright, FontStyle.Bold);
            arenaOwnRoleLabel.style.letterSpacing = 0.7f;
            arenaOwnRoleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;

            arenaOwnHintLabel = HudChrome.Lbl("", 10.5f, HudTheme.Steel);
            arenaOwnHintLabel.style.whiteSpace = WhiteSpace.Normal;
            arenaOwnHintLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            arenaOwnHintLabel.style.marginTop = 2;

            arenaMalfunctionLabel = HudChrome.Lbl("", 10.5f, new Color(1.00f, 0.84f, 0.56f, 1f), FontStyle.Bold);
            arenaMalfunctionLabel.style.whiteSpace = WhiteSpace.Normal;
            arenaMalfunctionLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            arenaMalfunctionLabel.style.marginTop = 5;
            arenaMalfunctionLabel.style.display = DisplayStyle.None;
            HudChrome.StyleBox(
                arenaMalfunctionLabel,
                padV: 3,
                padH: 10,
                bg: new Color(0.28f, 0.06f, 0.05f, 0.94f),
                border: new Color(1.00f, 0.42f, 0.24f, 0.88f),
                radius: 4);

            var chipsRow = new VisualElement { pickingMode = PickingMode.Ignore };
            chipsRow.style.flexDirection = FlexDirection.Row;
            chipsRow.style.flexWrap = Wrap.Wrap;
            chipsRow.style.alignItems = Align.Center;
            chipsRow.style.justifyContent = Justify.Center;
            chipsRow.style.marginTop = 5;

            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                var accent = RoleAccent(Roles[i]);
                var chip = new Button(() => OnPilotChipClicked(slotIdx))
                {
                    name = $"triad-pilot-chip-{i}",
                    pickingMode = PickingMode.Ignore,
                };
                chip.AddToClassList("hud-card-btn");
                chip.style.height = StyleKeyword.Auto;
                chip.style.minHeight = 22;
                chip.style.marginLeft = i == 0 ? 0 : 6;
                chip.style.marginRight = 0;
                chip.style.marginTop = 0;
                chip.style.marginBottom = 0;
                HudChrome.StyleBox(
                    chip,
                    padV: 3,
                    padH: 9,
                    bg: new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.90f),
                    border: new Color(accent.r, accent.g, accent.b, 0.45f),
                    radius: 4);

                var lbl = HudChrome.Lbl("", 9.5f, HudTheme.Text, FontStyle.Bold);
                chip.Add(lbl);

                pilotChips[i] = chip;
                pilotChipTexts[i] = lbl;
                chipsRow.Add(chip);
            }

            arenaCard.Add(arenaOwnRoleLabel);
            arenaCard.Add(arenaOwnHintLabel);
            arenaCard.Add(arenaMalfunctionLabel);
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
                lastSelTop = float.NaN;
                lastArenaTop = float.NaN;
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
                lastArenaTop = float.NaN;
                ApplySelectionTopOffset();
                UpdateSelectionUi(world, viewHero, team);
                return;
            }

            if (duel.IsIntro || duel.IsFighting)
            {
                HudChrome.SetDisplay(selectionWrap, DisplayStyle.None);
                HudChrome.SetDisplay(arenaWrap, DisplayStyle.Flex);
                lastSelSig = int.MinValue;
                lastSelTop = float.NaN;
                ApplyArenaTopOffset(world, duel);
                UpdateArenaUi(world, viewHero, team);
                return;
            }

            HudChrome.SetDisplay(selectionWrap, DisplayStyle.None);
            HudChrome.SetDisplay(arenaWrap, DisplayStyle.None);
            lastSelTop = float.NaN;
            lastArenaTop = float.NaN;
        }

        void ResolveTopBannerElements()
        {
            if (roundCountdownEl == null) roundCountdownEl = rootEl?.Q("round-countdown");
            if (matchBannersEl == null) matchBannersEl = rootEl?.Q("match-banners");
        }

        static bool IsElementVisible(VisualElement el) =>
            el != null && el.style.display != DisplayStyle.None && el.resolvedStyle.display != DisplayStyle.None;

        static float BannerBottomOrFallback(VisualElement el, float fallbackBottom)
        {
            if (el != null)
            {
                float yMax = el.worldBound.yMax;
                if (!float.IsNaN(yMax) && yMax > 125f)
                    return Mathf.Ceil(yMax);
            }
            return fallbackBottom;
        }

        void ApplySelectionTopOffset()
        {
            ResolveTopBannerElements();
            float top = 162f;
            if (IsElementVisible(roundCountdownEl))
            {
                float fallback = roundCountdownEl.ClassListContains("overtime") ? 154f : 168f;
                top = Mathf.Max(top, BannerBottomOrFallback(roundCountdownEl, fallback) + 8f);
            }
            if (float.IsNaN(lastSelTop) || Mathf.Abs(top - lastSelTop) > 0.5f)
            {
                lastSelTop = top;
                selectionWrap.style.top = top;
            }
        }

        void ApplyArenaTopOffset(Simulation world, DuelState duel)
        {
            ResolveTopBannerElements();
            float top = duel.IsIntro ? 188f : 128f;
            if (IsElementVisible(matchBannersEl))
            {
                float fallback = duel.IsIntro ? 180f : 166f;
                top = Mathf.Max(top, BannerBottomOrFallback(matchBannersEl, fallback) + 8f);
            }
            if (IsElementVisible(roundCountdownEl))
            {
                float fallback = roundCountdownEl.ClassListContains("overtime") ? 154f : 168f;
                top = Mathf.Max(top, BannerBottomOrFallback(roundCountdownEl, fallback) + 8f);
            }
            else if (world.Rounds.OvertimeActive)
            {
                top = Mathf.Max(top, 162f);
            }
            if (float.IsNaN(lastArenaTop) || Mathf.Abs(top - lastArenaTop) > 0.5f)
            {
                lastArenaTop = top;
                arenaWrap.style.top = top;
            }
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
            var malf = duel.TriadMalfunctionsOf(team);
            bool canSwitchSandbox = net != null && net.CanCommandForeignUnits;
            int actorId = actorHero != null ? actorHero.Id : -1;
            int sig = HashCode.Combine(team, (int)myRole, hId, haId, lId, actorId, canSwitchSandbox, (int)malf);
            if (sig == lastArenaSig) return;
            lastArenaSig = sig;

            var accent = RoleAccent(myRole);
            HudChrome.BorderColor(arenaCard, malf != TriadMalfunction.None ? new Color(1.00f, 0.42f, 0.24f, 0.92f) : accent);
            arenaOwnRoleLabel.style.color = accent;
            arenaOwnRoleLabel.text = myRole switch
            {
                TriadRole.Head => "ВАША РОЛЬ: ГОЛОВА · КАМЕРА · СПОСОБНОСТИ · КНИГА ПОЧИНКИ [G]",
                TriadRole.Hands => "ВАША РОЛЬ: РУКИ · СНАЙПЕРСКИЙ ПРИЦЕЛ И МАСТЕР",
                TriadRole.Legs => "ВАША РОЛЬ: НОГИ · ПЕРЕДВИЖЕНИЕ И АВТОАТАКИ",
                _ => "ЗРИТЕЛЬ ТРИУМВИРАТА",
            };
            arenaOwnHintLabel.text = myRole switch
            {
                TriadRole.Head => "Ведите камеру для себя и Ног, нажимайте Q/W/E/D/F/R/T и предметы 1–6 в прицел Рук; на [G] — Книга починки.",
                TriadRole.Hands => "Мышь двигает прицел, колесо — зум, Пробел — на героя; управляйте Мастером (вокруг темно, Alt — курсор).",
                TriadRole.Legs => "Двигайтесь на WASD или стрелках; ПКМ — автоатака и зоны в прицел Рук (камера за Головой, свой курсор скрыт, Alt — показать).",
                _ => "Вы наблюдаете за общим героем команды и прицелом Рук.",
            };

            if (malf != TriadMalfunction.None)
            {
                string repairKey = GameSettings.Current.GetSlotBind(7).FormatShort();
                if (string.IsNullOrEmpty(repairKey)) repairKey = "G";
                arenaMalfunctionLabel.text = FormatMalfunctionAlert(myRole, malf, repairKey);
                HudChrome.SetDisplay(arenaMalfunctionLabel, DisplayStyle.Flex);
            }
            else
            {
                HudChrome.SetDisplay(arenaMalfunctionLabel, DisplayStyle.None);
            }

            int[] holders = { hId, haId, lId };
            for (int i = 0; i < 3; i++)
            {
                var role = Roles[i];
                int uid = holders[i];
                pilotChipUnitIds[i] = uid;
                var u = uid >= 0 ? world.GetUnit(uid) : null;
                bool activeChip = actorId >= 0 && uid == actorId;
                bool chipBroken = (role == TriadRole.Head && (malf & TriadMalfunction.HeadConcussed) != 0)
                    || (role == TriadRole.Hands && (malf & TriadMalfunction.HandsGunDamaged) != 0)
                    || (role == TriadRole.Legs && (malf & TriadMalfunction.LegsControlsBroken) != 0);
                var chipAccent = RoleAccent(role);
                pilotChips[i].pickingMode = canSwitchSandbox && uid >= 0 ? PickingMode.Position : PickingMode.Ignore;
                pilotChips[i].SetEnabled(true);
                HudChrome.BorderColor(pilotChips[i], chipBroken
                    ? new Color(1.00f, 0.36f, 0.26f, 0.96f)
                    : activeChip ? HudTheme.GoldBright : new Color(chipAccent.r, chipAccent.g, chipAccent.b, 0.42f));
                pilotChips[i].style.backgroundColor = chipBroken
                    ? new Color(0.30f, 0.07f, 0.06f, 0.95f)
                    : activeChip
                        ? new Color(chipAccent.r * 0.25f + 0.08f, chipAccent.g * 0.25f + 0.08f, chipAccent.b * 0.25f + 0.08f, 0.96f)
                        : new Color(HudTheme.PanelSoft.r, HudTheme.PanelSoft.g, HudTheme.PanelSoft.b, 0.85f);
                string who = u != null ? PlayerOrHeroName(u) : "—";
                pilotChipTexts[i].text = chipBroken
                    ? $"{RoleShortTitle(role)}: {who} [!]"
                    : $"{RoleShortTitle(role)}: {who}";
                pilotChipTexts[i].style.color = chipBroken
                    ? new Color(1.00f, 0.78f, 0.54f, 1f)
                    : activeChip ? HudTheme.GoldBright : HudTheme.Text;
            }
        }

        static string FormatMalfunctionAlert(TriadRole myRole, TriadMalfunction malf, string repairKey)
        {
            string list = FormatMalfunctionList(malf);
            if (myRole == TriadRole.Head)
            {
                return (malf & TriadMalfunction.HeadConcussed) != 0
                    ? $"КОМАНДИР КОНТУЖЕН (ОБЗОР И КЛАВИШИ СБИТЫ) · ОТКРОЙТЕ КНИГУ ПОЧИНКИ [{repairKey}] · {list}"
                    : $"ПОВРЕЖДЕНО: {list} — ОТКРОЙТЕ КНИГУ ПОЧИНКИ [{repairKey}]!";
            }
            if (myRole == TriadRole.Hands && (malf & TriadMalfunction.HandsGunDamaged) != 0)
                return "НАВОДЧИК КОНТУЖЕН: ПРИЦЕЛ ТРЯСЁТСЯ И ЗАМЕДЛЕН — ГОЛОВА ДОЛЖНА ПОЧИНИТЬ!";
            if (myRole == TriadRole.Legs && (malf & TriadMalfunction.LegsControlsBroken) != 0)
                return "ХОДОВАЯ ПОВРЕЖДЕНА: ИНВЕРСИЯ И ЗАДЕРЖКА — ГОЛОВА ДОЛЖНА ПОЧИНИТЬ!";
            return $"ПОВРЕЖДЕНО: {list} — ГОЛОВА ЧИНИТ ЧЕРЕЗ КНИГУ ПОЧИНКИ";
        }

        static string FormatMalfunctionList(TriadMalfunction malf)
        {
            string res = "";
            if ((malf & TriadMalfunction.HandsGunDamaged) != 0) res = "Орудие (Руки)";
            if ((malf & TriadMalfunction.LegsControlsBroken) != 0)
                res = string.IsNullOrEmpty(res) ? "Ходовая (Ноги)" : $"{res}, Ходовая (Ноги)";
            if ((malf & TriadMalfunction.HeadConcussed) != 0)
                res = string.IsNullOrEmpty(res) ? "Командир (Голова)" : $"{res}, Командир (Голова)";
            return res;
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
            TriadRole.Head => "Ведёт камеру Головы и Ног, прожимает способности (Q/W/E/D/F/R/T), предметы (1–6) и Книгу починки (G); курсор скрыт.",
            TriadRole.Hands => "Смотрит на бой через снайперский прицел со своей камерой (вокруг темно), наводит цель и управляет Мастером.",
            TriadRole.Legs => "Управляет шагами (WASD / стрелки), автоатаками и зонами (ПКМ) по прицелу Рук; камера за Головой, курсор скрыт.",
            _ => "",
        };
    }
}
