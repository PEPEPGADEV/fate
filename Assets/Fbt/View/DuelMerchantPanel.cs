using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Pig Merchant ("БОЛЬШИЕ ВЫИГРЫШИ") modal &amp; HUD shortcut shown during Round 8 &amp; Round 16 Duel Selection.
    /// Styled with the game's obsidian-gold <see cref="ChamferFrame"/> design language and structured into
    /// four scannable tiers:
    /// 1) Intro Deals (Horse Motivation +15, Horse Disrespect -15, live Trained Assassin buyout auction);
    /// 2) Arena Support &amp; Squashes (Tag-In item, Squash Rain item, Squash Squad auto-buff);
    /// 3) Spectator Fun Strip (10 cosmetic throwable tomatoes from the stands, 500 g, once per hero);
    /// 4) Winner Betting Desk (2× payout on win, 1× refund on draw).
    /// </summary>
    internal sealed class DuelMerchantPanel
    {
        static readonly int[] BetAmounts = { 500, 1000, 2500, 5000, -1 };
        static readonly string[] BetAmountLabels = { "+500", "+1 000", "+2 500", "+5 000", "ВА-БАНК" };

        readonly GameNet net;
        readonly VisualElement hudBtnWrap;
        readonly Button hudBtn;
        readonly Label hudBtnSub;
        readonly VisualElement backdrop, modal;
        readonly Label goldLabel, timerLabel;
        readonly VisualElement timerCapsule;

        // Intro deals
        readonly Label horseStatusLabel;
        readonly Button horseBuyBtn;

        readonly Label disrespectStatusLabel;
        readonly Button disrespectBuyBtn;

        readonly VisualElement assassinCard;
        readonly Label assassinOwnerBadge, assassinPriceLabel;
        readonly Button assassinBuyBtn;

        // Arena support & squashes
        readonly Label tagInCountLabel;
        readonly Button tagInBuyBtn;

        readonly Label squashRainStatusLabel;
        readonly Button squashRainBuyBtn;

        readonly Label squashSquadStatusLabel;
        readonly Button squashSquadBuyBtn;

        // Spectator fun strip
        readonly Label tomatoStatusLabel;
        readonly Button tomatoBuyBtn;

        // Betting desk
        Button betTeam0Btn, betTeam1Btn;
        Label betTeam0Title, betTeam0Bank, betTeam1Title, betTeam1Bank;
        Label betOwnStatusLabel;
        readonly Button[] betStakeBtns = new Button[BetAmounts.Length];
        int selectedBetTeam = -1;

        bool isOpen;
        int lastSig = int.MinValue;
        int lastSec = -1;
        Simulation currentWorld;
        Unit currentHero;

        static Texture2D cachedPigIcon;
        static Texture2D cachedPigSign;
        static Texture2D cachedHorseIcon;
        static Texture2D cachedDisrespectIcon;
        static Texture2D cachedAssassinIcon;
        static Texture2D cachedTagInIcon;
        static Texture2D cachedSquashRainIcon;
        static Texture2D cachedSquashSquadIcon;
        static Texture2D cachedTomatoIcon;

        public bool IsOpen => isOpen;

        public DuelMerchantPanel(VisualElement root, GameNet net)
        {
            this.net = net;

            // Floating centered Assassin status pill cleanly below #round-countdown during Duel Selection.
            hudBtnWrap = new VisualElement { name = "duel-merchant-shortcut", pickingMode = PickingMode.Ignore };
            hudBtnWrap.style.position = Position.Absolute;
            hudBtnWrap.style.top = 156;
            hudBtnWrap.style.left = 0;
            hudBtnWrap.style.right = 0;
            hudBtnWrap.style.alignItems = Align.Center;
            hudBtnWrap.style.display = DisplayStyle.None;

            hudBtn = new Button(Toggle)
            {
                name = "duel-merchant-open-btn",
                tooltip = "Открыть лавку Свина («БОЛЬШИЕ ВЫИГРЫШИ»)",
            };
            hudBtn.style.flexDirection = FlexDirection.Row;
            hudBtn.style.alignItems = Align.Center;
            hudBtn.style.justifyContent = Justify.Center;
            HudChrome.StyleBox(
                hudBtn,
                padV: 4,
                padH: 12,
                bg: new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.94f),
                border: HudTheme.Gold,
                radius: 6);
            hudBtn.style.borderLeftWidth = 1.5f;
            hudBtn.style.borderRightWidth = 1.5f;
            hudBtn.style.borderTopWidth = 1.5f;
            hudBtn.style.borderBottomWidth = 1.5f;

            var assMiniTex = LoadAssassinIcon();
            if (assMiniTex != null)
            {
                var miniIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                miniIcon.style.width = 18;
                miniIcon.style.height = 18;
                miniIcon.style.marginRight = 7;
                miniIcon.style.flexShrink = 0;
                HudChrome.Radius(miniIcon, 3);
                miniIcon.style.backgroundImage = new StyleBackground(assMiniTex);
                miniIcon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                hudBtn.Add(miniIcon);
            }

            hudBtnSub = new Label("Ассасин свободен (5 000 з.)") { pickingMode = PickingMode.Ignore };
            hudBtnSub.style.fontSize = 11.5f;
            hudBtnSub.style.unityFontStyleAndWeight = FontStyle.Bold;
            hudBtnSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            hudBtnSub.style.color = HudTheme.Text;

            hudBtn.Add(hudBtnSub);
            hudBtnWrap.Add(hudBtn);
            root.Add(hudBtnWrap);

            // Modal backdrop.
            backdrop = new VisualElement { name = "duel-merchant-backdrop" };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.78f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.display = DisplayStyle.None;
            backdrop.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == backdrop)
                {
                    Close();
                    e.StopPropagation();
                }
            });

            modal = new VisualElement { name = "duel-merchant-modal", pickingMode = PickingMode.Position };
            modal.AddToClassList("chamfer-host");
            modal.style.width = 1040;
            modal.style.maxWidth = Length.Percent(95);
            modal.style.height = Length.Percent(90);
            modal.style.maxHeight = 780;
            modal.style.minHeight = 460;
            modal.style.flexDirection = FlexDirection.Column;
            modal.style.paddingLeft = 22;
            modal.style.paddingRight = 22;
            modal.style.paddingTop = 18;
            modal.style.paddingBottom = 16;
            ChamferFrame.Attach(modal, cut: 14f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 12f, sheen: 0.07f);

            // Header bar.
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 12;
            header.style.paddingBottom = 10;
            header.style.flexShrink = 0;
            header.style.borderBottomWidth = 1;
            header.style.borderBottomColor = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.44f);

            var leftHeader = new VisualElement();
            leftHeader.style.flexDirection = FlexDirection.Row;
            leftHeader.style.alignItems = Align.Center;
            leftHeader.style.flexShrink = 1;
            leftHeader.style.minWidth = 0;

            var pigTex = LoadPigIcon();
            if (pigTex != null)
            {
                var emblem = new VisualElement();
                emblem.style.width = 46;
                emblem.style.height = 46;
                emblem.style.marginRight = 12;
                emblem.style.flexShrink = 0;
                emblem.style.backgroundColor = HudTheme.Ink;
                HudChrome.Border(emblem, 1.5f, HudTheme.Gold, 8);
                emblem.style.backgroundImage = new StyleBackground(pigTex);
                emblem.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                leftHeader.Add(emblem);
            }

            var titleCol = new VisualElement();
            titleCol.style.flexShrink = 1;
            titleCol.style.minWidth = 0;

            var eyebrow = new Label("ЛАВКА СВИНА-ТОРГОВЦА · РАУНДЫ 8 И 16");
            eyebrow.style.fontSize = 10;
            eyebrow.style.letterSpacing = 1.2f;
            eyebrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            eyebrow.style.color = HudTheme.Gold;

            var title = new Label("БОЛЬШИЕ ВЫИГРЫШИ");
            title.style.fontSize = 21;
            title.style.letterSpacing = 0.6f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HudTheme.Text;

            titleCol.Add(eyebrow);
            titleCol.Add(title);
            leftHeader.Add(titleCol);

            var signTex = LoadPigSign();
            if (signTex != null)
            {
                var sign = new VisualElement();
                sign.style.width = 132;
                sign.style.height = 34;
                sign.style.marginLeft = 14;
                sign.style.flexShrink = 0;
                HudChrome.Radius(sign, 5);
                sign.style.backgroundImage = new StyleBackground(signTex);
                sign.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                leftHeader.Add(sign);
            }

            var rightHeader = new VisualElement();
            rightHeader.style.flexDirection = FlexDirection.Row;
            rightHeader.style.alignItems = Align.Center;
            rightHeader.style.flexShrink = 0;

            var goldCapsule = BuildHeaderCapsule(HudTheme.GoldLine, out goldLabel, "0 з.", HudTheme.GoldBright);
            goldCapsule.style.marginRight = 8;

            timerCapsule = BuildHeaderCapsule(HudTheme.LineStrong, out timerLabel, "0:30", HudTheme.Text);
            timerCapsule.style.marginRight = 10;

            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); Close(); }) { text = "✕" };
            closeBtn.style.width = 32;
            closeBtn.style.height = 32;
            closeBtn.style.fontSize = 14;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = HudTheme.Text;
            closeBtn.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Border(closeBtn, 1, HudTheme.LineStrong, 6);
            closeBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                closeBtn.style.backgroundColor = HudTheme.CrimsonDark;
                HudChrome.BorderColor(closeBtn, HudTheme.Crimson);
            });
            closeBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                closeBtn.style.backgroundColor = HudTheme.PanelSoft;
                HudChrome.BorderColor(closeBtn, HudTheme.LineStrong);
            });

            rightHeader.Add(goldCapsule);
            rightHeader.Add(timerCapsule);
            rightHeader.Add(closeBtn);
            header.Add(leftHeader);
            header.Add(rightHeader);
            modal.Add(header);

            // Scrollable body matching the game's slim gilded scrollbar.
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("event-story-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.flexBasis = 0;
            scroll.style.minHeight = 0;
            scroll.style.overflow = Overflow.Hidden;
            scroll.contentViewport.style.overflow = Overflow.Hidden;
            scroll.contentContainer.style.alignItems = Align.Stretch;
            scroll.contentContainer.style.flexDirection = FlexDirection.Column;
            scroll.contentContainer.style.flexShrink = 0;
            scroll.contentContainer.style.paddingRight = 6;

            // Section 1: Intro Deals (pre-fight 5 s staging).
            scroll.Add(BuildSectionHeader("ИНТРО-СДЕЛКИ", "Срабатывают в начале 5 с задержки", HudTheme.Gold));

            var row1 = new VisualElement();
            row1.style.flexDirection = FlexDirection.Row;
            row1.style.alignItems = Align.Stretch;
            row1.style.justifyContent = Justify.SpaceBetween;
            row1.style.marginBottom = 11;

            var c1 = BuildOfferCard(
                "Мотивация коня",
                "БАФФ · 1/КОМ.",
                "+15 статов · 60 с",
                LoadHorseIcon(),
                "Перед стартом перед вашим дуэлянтом появляется конь с пальцем вверх. Нельзя развеять.",
                HudTheme.Gold,
                out horseStatusLabel,
                out _,
                out horseBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.HorseMotivation));
            c1.style.marginRight = 10;

            var c2 = BuildOfferCard(
                "Конь-дизреспект",
                "ДЕБАФФ · 1/КОМ.",
                "−15 статов врагу · 60 с",
                LoadDisrespectIcon(),
                "Перед стартом перед вражеским дуэлянтом появляется конь с пальцем вниз. Нельзя развеять.",
                new Color(0.95f, 0.44f, 0.46f, 1f),
                out disrespectStatusLabel,
                out _,
                out disrespectBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.HorseDisrespect));
            c2.style.marginRight = 10;

            assassinCard = BuildOfferCard(
                "Обученный ассасин",
                "АУКЦИОН · ПЕРЕКУП +25%",
                "−100 MS + вижен · 30 с",
                LoadAssassinIcon(),
                "Бьёт врага со спины (не диспеллится). Золото перекупа сгорает; при ≤5 с добавляет +3 с.",
                new Color(1.00f, 0.40f, 0.34f, 1f),
                out assassinOwnerBadge,
                out assassinPriceLabel,
                out assassinBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.TrainedAssassin));

            row1.Add(c1);
            row1.Add(c2);
            row1.Add(assassinCard);
            scroll.Add(row1);

            // Section 2: Arena Support & Squashes.
            scroll.Add(BuildSectionHeader("ПОДДЕРЖКА И КАБАЧКИ", "Применяются в бою на арене", HudTheme.Health));

            var row2 = new VisualElement();
            row2.style.flexDirection = FlexDirection.Row;
            row2.style.alignItems = Align.Stretch;
            row2.style.justifyContent = Justify.SpaceBetween;
            row2.style.marginBottom = 10;

            var c4 = BuildOfferCard(
                "Билет врыва на арену",
                "ПРЕДМЕТ · СОЮЗНИК",
                "Врыв на 3 с · КД 15 с",
                LoadTagInIcon(),
                "Переносит союзника к своему дуэлянту (без G-комбо). Вешает 15 с КД союзникам, врагам нет.",
                new Color(0.98f, 0.64f, 0.24f, 1f),
                out tagInCountLabel,
                out _,
                out tagInBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.TagInItem));
            c4.style.marginRight = 10;

            var c5 = BuildOfferCard(
                "Кабачковый дождь",
                "ПРЕДМЕТ · 1/КОМ.",
                "15 с с неба · без ФФ",
                LoadSquashRainIcon(),
                "Одноразовый предмет боя: с потолка пещеры сразу падают кабачки с тряской камеры.",
                new Color(0.56f, 0.94f, 0.36f, 1f),
                out squashRainStatusLabel,
                out _,
                out squashRainBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.SquashRain));
            c5.style.marginRight = 10;

            var c6 = BuildOfferCard(
                "Кабачковая братва",
                "АВТО-БАФФ · 1/КОМ.",
                "8 кабачков · 30 с",
                LoadSquashSquadIcon(),
                "Срабатывает автоматически на старте боя: 8 союзных кабачков окружают центр и охраняют круг.",
                new Color(0.32f, 0.88f, 0.62f, 1f),
                out squashSquadStatusLabel,
                out _,
                out squashSquadBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.SquashSquad));

            row2.Add(c4);
            row2.Add(c5);
            row2.Add(c6);
            scroll.Add(row2);

            // Section 3: Spectator Fun Strip (Tomatoes ×10 for 500 g).
            var tomatoStrip = BuildTomatoStrip(
                out tomatoStatusLabel,
                out tomatoBuyBtn,
                () => net?.RequestBuyDuelOffer(DuelMerchantOffer.TomatoPack));
            tomatoStrip.style.marginBottom = 11;
            scroll.Add(tomatoStrip);

            // Section 4: Betting Desk ("ТОТАЛИЗАТОР · ВЫИГРЫШ ×2").
            scroll.Add(BuildBettingDesk());

            modal.Add(scroll);
            backdrop.Add(modal);
            root.Add(backdrop);
        }

        static VisualElement BuildHeaderCapsule(Color borderCol, out Label valueLabel, string initialText, Color textColor)
        {
            var box = new VisualElement();
            box.style.height = 32;
            box.style.paddingLeft = 11;
            box.style.paddingRight = 11;
            box.style.justifyContent = Justify.Center;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Border(box, 1, borderCol, 6);

            valueLabel = new Label(initialText);
            valueLabel.style.fontSize = 14;
            valueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            valueLabel.style.color = textColor;
            valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
            box.Add(valueLabel);
            return box;
        }

        static VisualElement BuildSectionHeader(string title, string hint, Color accent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 6;
            row.style.paddingBottom = 4;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(HudTheme.Line.r, HudTheme.Line.g, HudTheme.Line.b, 0.85f);

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;

            var bar = new VisualElement();
            bar.style.width = 3;
            bar.style.height = 12;
            bar.style.marginRight = 7;
            HudChrome.Radius(bar, 2);
            bar.style.backgroundColor = accent;
            left.Add(bar);

            var titleLbl = new Label(title);
            titleLbl.style.fontSize = 10.5f;
            titleLbl.style.letterSpacing = 1.1f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = accent;
            left.Add(titleLbl);

            var hintLbl = new Label(hint);
            hintLbl.style.fontSize = 10.5f;
            hintLbl.style.color = HudTheme.Muted;

            row.Add(left);
            row.Add(hintLbl);
            return row;
        }

        static VisualElement BuildOfferCard(
            string titleText,
            string categoryText,
            string statText,
            Texture2D iconTex,
            string bodyText,
            Color accent,
            out Label statusLabel,
            out Label extraPriceLabel,
            out Button buyBtn,
            Action onBuy)
        {
            var card = new VisualElement();
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.paddingLeft = 12;
            card.style.paddingRight = 12;
            card.style.paddingTop = 10;
            card.style.paddingBottom = 10;
            card.style.backgroundColor = HudTheme.PanelColor;
            HudChrome.Radius(card, 8);
            card.style.borderTopWidth = 2;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            card.style.borderBottomWidth = 1;
            card.style.borderTopColor = accent;
            card.style.borderLeftColor = HudTheme.Line;
            card.style.borderRightColor = HudTheme.Line;
            card.style.borderBottomColor = HudTheme.Line;
            card.style.justifyContent = Justify.SpaceBetween;

            var top = new VisualElement();

            var headRow = new VisualElement();
            headRow.style.flexDirection = FlexDirection.Row;
            headRow.style.alignItems = Align.Center;
            headRow.style.marginBottom = 7;

            var iconBox = new VisualElement();
            iconBox.style.width = 50;
            iconBox.style.height = 50;
            iconBox.style.marginRight = 10;
            iconBox.style.flexShrink = 0;
            iconBox.style.paddingLeft = 2;
            iconBox.style.paddingRight = 2;
            iconBox.style.paddingTop = 2;
            iconBox.style.paddingBottom = 2;
            iconBox.style.backgroundColor = HudTheme.Ink;
            HudChrome.Border(iconBox, 1, new Color(accent.r, accent.g, accent.b, 0.58f), 7);
            if (iconTex != null)
            {
                var img = new VisualElement();
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                HudChrome.Radius(img, 5);
                img.style.backgroundImage = new StyleBackground(iconTex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                iconBox.Add(img);
            }

            var headText = new VisualElement();
            headText.style.flexGrow = 1;
            headText.style.flexShrink = 1;
            headText.style.minWidth = 0;

            var catLbl = new Label(categoryText);
            catLbl.style.fontSize = 9f;
            catLbl.style.letterSpacing = 0.7f;
            catLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            catLbl.style.color = accent;
            catLbl.style.whiteSpace = WhiteSpace.Normal;

            var nameLbl = new Label(titleText);
            nameLbl.style.fontSize = 13.5f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = HudTheme.Text;
            nameLbl.style.whiteSpace = WhiteSpace.Normal;

            var statPill = new Label(statText);
            statPill.style.alignSelf = Align.FlexStart;
            statPill.style.marginTop = 3;
            statPill.style.paddingLeft = 6;
            statPill.style.paddingRight = 6;
            statPill.style.paddingTop = 1;
            statPill.style.paddingBottom = 1;
            statPill.style.fontSize = 10f;
            statPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            statPill.style.color = HudTheme.Lighten(accent, 0.30f);
            statPill.style.backgroundColor = new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.16f, 0.94f);
            HudChrome.Border(statPill, 1, new Color(accent.r, accent.g, accent.b, 0.42f), 4);
            statPill.style.whiteSpace = WhiteSpace.Normal;

            headText.Add(catLbl);
            headText.Add(nameLbl);
            headText.Add(statPill);

            headRow.Add(iconBox);
            headRow.Add(headText);
            top.Add(headRow);

            var desc = new Label(bodyText);
            desc.style.fontSize = 11f;
            desc.style.color = HudTheme.Steel;
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginBottom = 8;
            top.Add(desc);

            var footer = new VisualElement();
            footer.style.paddingTop = 6;
            footer.style.borderTopWidth = 1;
            footer.style.borderTopColor = new Color(HudTheme.Line.r, HudTheme.Line.g, HudTheme.Line.b, 0.72f);

            statusLabel = new Label("");
            statusLabel.style.fontSize = 10f;
            statusLabel.style.letterSpacing = 0.4f;
            statusLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusLabel.style.marginBottom = 3;
            statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            statusLabel.style.whiteSpace = WhiteSpace.Normal;
            footer.Add(statusLabel);

            extraPriceLabel = new Label("");
            extraPriceLabel.style.fontSize = 10f;
            extraPriceLabel.style.color = HudTheme.Gold;
            extraPriceLabel.style.marginBottom = 4;
            extraPriceLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            extraPriceLabel.style.whiteSpace = WhiteSpace.Normal;
            extraPriceLabel.style.display = DisplayStyle.None;
            footer.Add(extraPriceLabel);

            buyBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                onBuy?.Invoke();
            });
            buyBtn.style.height = 31;
            buyBtn.style.fontSize = 12;
            buyBtn.style.letterSpacing = 0.5f;
            buyBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            buyBtn.style.color = new Color(0.09f, 0.06f, 0.02f, 1f);
            buyBtn.style.backgroundColor = HudTheme.Gold;
            HudChrome.Border(buyBtn, 1, HudTheme.GoldBright, 6);
            footer.Add(buyBtn);

            card.Add(top);
            card.Add(footer);
            return card;
        }

        static VisualElement BuildTomatoStrip(out Label statusLabel, out Button buyBtn, Action onClick)
        {
            var accent = new Color(0.96f, 0.32f, 0.26f, 1f);
            var strip = new VisualElement();
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.justifyContent = Justify.SpaceBetween;
            strip.style.paddingLeft = 12;
            strip.style.paddingRight = 12;
            strip.style.paddingTop = 8;
            strip.style.paddingBottom = 8;
            strip.style.backgroundColor = HudTheme.PanelColor;
            HudChrome.Radius(strip, 8);
            strip.style.borderLeftWidth = 3;
            strip.style.borderRightWidth = 1;
            strip.style.borderTopWidth = 1;
            strip.style.borderBottomWidth = 1;
            strip.style.borderLeftColor = accent;
            strip.style.borderRightColor = HudTheme.Line;
            strip.style.borderTopColor = HudTheme.Line;
            strip.style.borderBottomColor = HudTheme.Line;

            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.style.flexGrow = 1;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;

            var iconBox = new VisualElement();
            iconBox.style.width = 42;
            iconBox.style.height = 42;
            iconBox.style.flexShrink = 0;
            iconBox.style.marginRight = 11;
            iconBox.style.backgroundColor = HudTheme.Ink;
            HudChrome.Border(iconBox, 1, new Color(accent.r, accent.g, accent.b, 0.60f), 6);
            var tex = LoadTomatoIcon();
            if (tex != null)
            {
                iconBox.style.backgroundImage = new StyleBackground(tex);
                iconBox.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            left.Add(iconBox);

            var textCol = new VisualElement();
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.flexGrow = 1;
            textCol.style.flexShrink = 1;
            textCol.style.minWidth = 0;

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.flexWrap = Wrap.Wrap;

            var title = new Label("Помидоры с трибуны (×10)");
            title.style.fontSize = 13;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HudTheme.Text;
            title.style.marginRight = 8;
            titleRow.Add(title);

            statusLabel = new Label("ФАН · 1 РАЗ НА ИГРОКА · 10 ШТ.");
            statusLabel.style.fontSize = 9.5f;
            statusLabel.style.letterSpacing = 0.5f;
            statusLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusLabel.style.color = HudTheme.Lighten(accent, 0.25f);
            statusLabel.style.paddingLeft = 6;
            statusLabel.style.paddingRight = 6;
            statusLabel.style.paddingTop = 1;
            statusLabel.style.paddingBottom = 1;
            statusLabel.style.backgroundColor = new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.16f, 0.92f);
            HudChrome.Border(statusLabel, 1, new Color(accent.r, accent.g, accent.b, 0.42f), 4);
            titleRow.Add(statusLabel);

            var desc = new Label("Швыряйте помидоры с трибуны на арену во время боя. Чисто визуально — без урона, эффектов и клэшей.");
            desc.style.fontSize = 11;
            desc.style.color = HudTheme.Steel;
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginTop = 3;

            textCol.Add(titleRow);
            textCol.Add(desc);
            left.Add(textCol);

            buyBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                onClick?.Invoke();
            })
            {
                text = $"КУПИТЬ · {FormatGold(DuelState.TomatoCost)}",
            };
            buyBtn.style.width = 148;
            buyBtn.style.height = 33;
            buyBtn.style.flexShrink = 0;
            buyBtn.style.marginLeft = 12;
            buyBtn.style.fontSize = 12;
            buyBtn.style.letterSpacing = 0.4f;
            buyBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            buyBtn.style.color = new Color(0.09f, 0.06f, 0.02f, 1f);
            buyBtn.style.backgroundColor = HudTheme.Gold;
            HudChrome.Border(buyBtn, 1, HudTheme.GoldBright, 6);

            strip.Add(left);
            strip.Add(buyBtn);
            return strip;
        }

        VisualElement BuildBettingDesk()
        {
            var betCard = new VisualElement();
            betCard.style.flexDirection = FlexDirection.Column;
            betCard.style.paddingLeft = 14;
            betCard.style.paddingRight = 14;
            betCard.style.paddingTop = 11;
            betCard.style.paddingBottom = 11;
            betCard.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Radius(betCard, 9);
            betCard.style.borderTopWidth = 2;
            betCard.style.borderLeftWidth = 1;
            betCard.style.borderRightWidth = 1;
            betCard.style.borderBottomWidth = 1;
            betCard.style.borderTopColor = HudTheme.Gold;
            var edge = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.48f);
            betCard.style.borderLeftColor = edge;
            betCard.style.borderRightColor = edge;
            betCard.style.borderBottomColor = edge;

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.Center;
            topRow.style.marginBottom = 8;

            var betTitle = new Label("ТОТАЛИЗАТОР · СТАВКИ НА ПОБЕДИТЕЛЯ ×2");
            betTitle.style.fontSize = 12.5f;
            betTitle.style.letterSpacing = 0.8f;
            betTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            betTitle.style.color = HudTheme.GoldBright;

            var drawPill = new Label("При ничьей — возврат 100%");
            drawPill.style.fontSize = 10.5f;
            drawPill.style.color = HudTheme.Muted;

            topRow.Add(betTitle);
            topRow.Add(drawPill);
            betCard.Add(topRow);

            // Team cards side by side (Blue vs Red) with embedded bank counters.
            var teamsRow = new VisualElement();
            teamsRow.style.flexDirection = FlexDirection.Row;
            teamsRow.style.justifyContent = Justify.SpaceBetween;
            teamsRow.style.marginBottom = 9;

            betTeam0Btn = BuildTeamBetButton(
                "СИНИЕ",
                new Color(0.10f, 0.21f, 0.38f, 0.96f),
                HudTheme.Mana,
                out betTeam0Title,
                out betTeam0Bank,
                () =>
                {
                    selectedBetTeam = 0;
                    GameAudioManager.PlayUiClick();
                    RefreshModal();
                });
            betTeam0Btn.style.width = Length.Percent(49.2f);

            betTeam1Btn = BuildTeamBetButton(
                "КРАСНЫЕ",
                new Color(0.36f, 0.11f, 0.15f, 0.96f),
                HudTheme.Crimson,
                out betTeam1Title,
                out betTeam1Bank,
                () =>
                {
                    selectedBetTeam = 1;
                    GameAudioManager.PlayUiClick();
                    RefreshModal();
                });
            betTeam1Btn.style.width = Length.Percent(49.2f);

            teamsRow.Add(betTeam0Btn);
            teamsRow.Add(betTeam1Btn);
            betCard.Add(teamsRow);

            // Bottom row: own bet status on the left + stake chips on the right.
            var bottomRow = new VisualElement();
            bottomRow.style.flexDirection = FlexDirection.Row;
            bottomRow.style.alignItems = Align.Center;
            bottomRow.style.justifyContent = Justify.SpaceBetween;

            betOwnStatusLabel = new Label("Выберите сторону и сумму ставки · выплата ×2 при победе.");
            betOwnStatusLabel.style.flexGrow = 1;
            betOwnStatusLabel.style.flexShrink = 1;
            betOwnStatusLabel.style.minWidth = 0;
            betOwnStatusLabel.style.marginRight = 10;
            betOwnStatusLabel.style.fontSize = 11.5f;
            betOwnStatusLabel.style.color = HudTheme.Steel;
            betOwnStatusLabel.style.whiteSpace = WhiteSpace.Normal;

            var stakesRow = new VisualElement();
            stakesRow.style.flexDirection = FlexDirection.Row;
            stakesRow.style.alignItems = Align.Center;
            stakesRow.style.flexShrink = 0;

            for (int i = 0; i < BetAmounts.Length; i++)
            {
                int amt = BetAmounts[i];
                bool allIn = amt < 0;
                var sb = new Button(() => PlaceBetClick(amt)) { text = BetAmountLabels[i] };
                sb.style.height = 30;
                sb.style.paddingLeft = 10;
                sb.style.paddingRight = 10;
                sb.style.marginLeft = i == 0 ? 0 : 5;
                sb.style.fontSize = 11.5f;
                sb.style.unityFontStyleAndWeight = FontStyle.Bold;
                sb.style.color = allIn ? HudTheme.Text : new Color(0.09f, 0.06f, 0.02f, 1f);
                sb.style.backgroundColor = allIn ? new Color(0.68f, 0.16f, 0.18f, 0.98f) : HudTheme.Gold;
                HudChrome.Border(sb, 1, allIn ? HudTheme.CrimsonSoft : HudTheme.GoldBright, 5);
                betStakeBtns[i] = sb;
                stakesRow.Add(sb);
            }

            bottomRow.Add(betOwnStatusLabel);
            bottomRow.Add(stakesRow);
            betCard.Add(bottomRow);
            return betCard;
        }

        static Button BuildTeamBetButton(
            string defaultTitle, Color bg, Color accent,
            out Label titleLbl, out Label bankLbl, Action onClick)
        {
            var btn = new Button(onClick);
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.SpaceBetween;
            btn.style.height = 38;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.backgroundColor = bg;
            HudChrome.Border(btn, 2, new Color(accent.r, accent.g, accent.b, 0.45f), 7);

            titleLbl = new Label(defaultTitle) { pickingMode = PickingMode.Ignore };
            titleLbl.style.fontSize = 12.5f;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = HudTheme.Text;
            titleLbl.style.flexShrink = 1;
            titleLbl.style.minWidth = 0;

            bankLbl = new Label("Банк: 0 з.") { pickingMode = PickingMode.Ignore };
            bankLbl.style.fontSize = 11f;
            bankLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            bankLbl.style.color = HudTheme.Lighten(accent, 0.42f);
            bankLbl.style.flexShrink = 0;
            bankLbl.style.marginLeft = 8;

            btn.Add(titleLbl);
            btn.Add(bankLbl);
            return btn;
        }

        void PlaceBetClick(int rawAmount)
        {
            if (currentWorld == null || currentHero == null || !currentHero.IsAlive) return;
            var duel = currentWorld.Rounds.Duel;
            int targetTeam = ResolveActiveBetTeam(duel, currentHero);
            if (targetTeam != 0 && targetTeam != 1) return;
            int stake = rawAmount < 0 ? currentHero.Gold : Math.Min(rawAmount, currentHero.Gold);
            if (stake <= 0) return;
            GameAudioManager.PlayUiClick();
            net?.RequestPlaceDuelBet(targetTeam, stake);
        }

        int ResolveActiveBetTeam(DuelState duel, Unit hero)
        {
            if (hero != null && duel.TryGetBet(hero.Id, out sbyte lockedTeam, out _))
                return lockedTeam;
            if (selectedBetTeam == 0 || selectedBetTeam == 1)
                return selectedBetTeam;
            return hero != null && (hero.Team == 0 || hero.Team == 1) ? hero.Team : 0;
        }

        public void Open()
        {
            if (isOpen) return;
            isOpen = true;
            HudChrome.SetDisplay(backdrop, DisplayStyle.Flex);
            RefreshModal();
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            HudChrome.SetDisplay(backdrop, DisplayStyle.None);
        }

        public void Toggle()
        {
            GameAudioManager.PlayUiClick();
            if (isOpen) Close();
            else Open();
        }

        public void Update(Simulation world, Unit hero)
        {
            currentWorld = world;
            currentHero = hero;

            bool selectionActive = world != null && world.Rounds.Enabled && world.Rounds.Active
                && !world.Rounds.MatchEnded && world.Rounds.Duel.IsSelection && !world.IsEventBriefingPaused;

            if (!selectionActive)
            {
                if (isOpen) Close();
                HudChrome.SetDisplay(hudBtnWrap, DisplayStyle.None);
                selectedBetTeam = -1;
                lastSig = int.MinValue;
                lastSec = -1;
                return;
            }

            var duel = world.Rounds.Duel;
            int team = hero != null ? hero.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            HudChrome.SetDisplay(hudBtnWrap, DisplayStyle.Flex);

            int sec = Mathf.CeilToInt(Mathf.Max(0f, duel.SelectionRemaining));
            if (sec != lastSec)
            {
                lastSec = sec;
                timerLabel.text = $"{sec / 60}:{sec % 60:00}";
                bool low = sec <= 5;
                timerLabel.style.color = low ? HudTheme.CrimsonSoft : HudTheme.Text;
                timerCapsule.style.backgroundColor = low ? HudTheme.CrimsonDark : HudTheme.PanelSoft;
                HudChrome.BorderColor(timerCapsule, low ? HudTheme.Crimson : HudTheme.LineStrong);
            }

            int gold = hero != null ? hero.Gold : 0;
            int tagCount = CountItem(hero, ItemId.DuelTagIn);
            int rainCount = CountItem(hero, ItemId.DuelSquashRain);
            int squadCount = CountItem(hero, ItemId.DuelSquashSquad);
            int tomatoCount = CountItem(hero, ItemId.DuelTomato);
            bool boughtTomato = hero != null && duel.HasBoughtTomato(hero.Id);
            int bank0 = duel.TotalBetOnTeam(0);
            int bank1 = duel.TotalBetOnTeam(1);
            duel.TryGetBet(hero != null ? hero.Id : -1, out sbyte ownBetTeam, out int ownBetAmt);

            unchecked
            {
                int sig = 17;
                sig = sig * 31 + team;
                sig = sig * 31 + (duel.HorseBuff0 ? 1 : 0) + (duel.HorseBuff1 ? 2 : 0);
                sig = sig * 31 + (duel.HorseDisrespect0 ? 1 : 0) + (duel.HorseDisrespect1 ? 2 : 0);
                sig = sig * 31 + (duel.SquashRainBought0 ? 1 : 0) + (duel.SquashRainBought1 ? 2 : 0);
                sig = sig * 31 + (duel.SquashSquadBought0 ? 1 : 0) + (duel.SquashSquadBought1 ? 2 : 0);
                sig = sig * 31 + (boughtTomato ? 1 : 0);
                sig = sig * 31 + duel.AssassinOwnerTeam * 100 + duel.AssassinBidCount;
                sig = sig * 31 + duel.Candidate0Id * 17 + duel.Candidate1Id;
                sig = sig * 31 + tagCount * 7 + rainCount * 13 + squadCount * 19 + tomatoCount * 23;
                sig = sig * 31 + bank0 + bank1 * 3 + ownBetTeam * 5 + ownBetAmt * 11;
                sig = sig * 31 + gold;
                sig = sig * 31 + (hero != null && hero.IsAlive ? 1 : 0);

                if (sig != lastSig)
                {
                    lastSig = sig;
                    RefreshHudButtonSubtitle(duel, team);
                    if (isOpen) RefreshModal();
                }
            }
        }

        void RefreshHudButtonSubtitle(DuelState duel, int team)
        {
            if (duel.AssassinOwnerTeam < 0)
            {
                hudBtnSub.text = $"Ассасин свободен · {FormatGold(duel.CurrentAssassinPrice)} з.";
                hudBtnSub.style.color = HudTheme.GoldBright;
                hudBtn.style.backgroundColor = new Color(HudTheme.PanelColor.r, HudTheme.PanelColor.g, HudTheme.PanelColor.b, 0.94f);
                HudChrome.BorderColor(hudBtn, HudTheme.Gold);
            }
            else if (duel.AssassinOwnerTeam == team)
            {
                hudBtnSub.text = $"Ассасин: КУПЛЕН ВАМИ (перекуп {FormatGold(duel.CurrentAssassinPrice)} з.)";
                hudBtnSub.style.color = HudTheme.Health;
                hudBtn.style.backgroundColor = new Color(0.08f, 0.18f, 0.13f, 0.94f);
                HudChrome.BorderColor(hudBtn, HudTheme.Health);
            }
            else
            {
                hudBtnSub.text = $"Ассасин: КУПЛЕН ВРАГАМИ! Перекупить за {FormatGold(duel.CurrentAssassinPrice)} з.";
                hudBtnSub.style.color = HudTheme.CrimsonSoft;
                hudBtn.style.backgroundColor = new Color(0.28f, 0.08f, 0.10f, 0.96f);
                HudChrome.BorderColor(hudBtn, HudTheme.Crimson);
            }
        }

        void RefreshModal()
        {
            if (currentWorld == null) return;
            var duel = currentWorld.Rounds.Duel;
            var hero = currentHero;
            int team = hero != null ? hero.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            int gold = hero != null ? hero.Gold : 0;
            bool canAct = hero != null && hero.Kind == UnitKind.Hero && hero.IsAlive;

            goldLabel.text = $"{FormatGold(gold)} з.";

            // 1. Horse Motivation
            RefreshTeamOnceCard(
                duel.HasHorseBuff(team), DuelState.HorseCost, canAct, gold, hasSpace: true,
                horseStatusLabel, horseBuyBtn);

            // 2. Horse Disrespect
            RefreshTeamOnceCard(
                duel.HasHorseDisrespect(team), DuelState.HorseCost, canAct, gold, hasSpace: true,
                disrespectStatusLabel, disrespectBuyBtn);

            // 3. Trained Assassin (live auction highlighting)
            int assPrice = duel.CurrentAssassinPrice;
            if (duel.AssassinOwnerTeam < 0)
            {
                assassinOwnerBadge.text = "СЕЙЧАС: СВОБОДЕН";
                assassinOwnerBadge.style.color = HudTheme.Muted;
                HudChrome.SetDisplay(assassinPriceLabel, DisplayStyle.None);
                assassinBuyBtn.text = $"НАНЯТЬ · {FormatGold(assPrice)}";
                SetBuyButtonStyle(assassinBuyBtn, canAct && gold >= assPrice, isUrgent: false);
                assassinCard.style.backgroundColor = HudTheme.PanelColor;
                assassinCard.style.borderLeftColor = HudTheme.Line;
                assassinCard.style.borderRightColor = HudTheme.Line;
                assassinCard.style.borderBottomColor = HudTheme.Line;
            }
            else if (duel.AssassinOwnerTeam == team)
            {
                assassinOwnerBadge.text = "✓ СЕЙЧАС: КУПЛЕН ВАМИ";
                assassinOwnerBadge.style.color = HudTheme.Health;
                assassinPriceLabel.text = $"Перекуп для врагов: {FormatGold(assPrice)} з.";
                HudChrome.SetDisplay(assassinPriceLabel, DisplayStyle.Flex);
                assassinBuyBtn.text = "ВАШ АССАСИН";
                SetBuyButtonStyle(assassinBuyBtn, false, isUrgent: false);
                assassinCard.style.backgroundColor = new Color(0.08f, 0.15f, 0.13f, 0.96f);
                var okBorder = new Color(HudTheme.Health.r, HudTheme.Health.g, HudTheme.Health.b, 0.45f);
                assassinCard.style.borderLeftColor = okBorder;
                assassinCard.style.borderRightColor = okBorder;
                assassinCard.style.borderBottomColor = okBorder;
            }
            else
            {
                assassinOwnerBadge.text = "⚠ КУПЛЕН ВРАГАМИ!";
                assassinOwnerBadge.style.color = HudTheme.CrimsonSoft;
                assassinPriceLabel.text = $"Перекуп #{duel.AssassinBidCount} (+25% · без возврата)";
                HudChrome.SetDisplay(assassinPriceLabel, DisplayStyle.Flex);
                assassinBuyBtn.text = $"ПЕРЕКУПИТЬ · {FormatGold(assPrice)}";
                SetBuyButtonStyle(assassinBuyBtn, canAct && gold >= assPrice, isUrgent: true);
                assassinCard.style.backgroundColor = new Color(0.20f, 0.08f, 0.10f, 0.96f);
                var warnBorder = new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.65f);
                assassinCard.style.borderLeftColor = warnBorder;
                assassinCard.style.borderRightColor = warnBorder;
                assassinCard.style.borderBottomColor = warnBorder;
            }

            // 4. Tag-In Item
            int heldTag = CountItem(hero, ItemId.DuelTagIn);
            tagInCountLabel.text = heldTag > 0 ? $"У ВАС В ИНВЕНТАРЕ: ×{heldTag}" : "В ИНВЕНТАРЕ: 0";
            tagInCountLabel.style.color = heldTag > 0 ? HudTheme.Health : HudTheme.Muted;
            bool hasTagSpace = hero != null && HasItemRoom(hero, ItemId.DuelTagIn);
            tagInBuyBtn.text = hasTagSpace ? $"КУПИТЬ · {FormatGold(DuelState.TagInCost)}" : "НЕТ МЕСТА";
            SetBuyButtonStyle(tagInBuyBtn, canAct && hasTagSpace && gold >= DuelState.TagInCost, isUrgent: false);

            // 5. Squash Rain (1 per team, disposable item)
            bool hasRainSpace = hero != null && HasItemRoom(hero, ItemId.DuelSquashRain);
            RefreshTeamOnceCard(
                duel.HasBoughtSquashRain(team), DuelState.SquashRainCost, canAct, gold, hasRainSpace,
                squashRainStatusLabel, squashRainBuyBtn);

            // 6. Squash Squad (1 per team, auto-spawns at duel fight start)
            RefreshTeamOnceCard(
                duel.HasBoughtSquashSquad(team), DuelState.SquashSquadCost, canAct, gold, hasSpace: true,
                squashSquadStatusLabel, squashSquadBuyBtn);

            // 7. Spectator Tomatoes (500 g, 10 charges, 1 per hero)
            bool boughtTomato = hero != null && duel.HasBoughtTomato(hero.Id);
            bool hasTomatoSpace = hero != null && HasItemRoom(hero, ItemId.DuelTomato);
            if (boughtTomato)
            {
                tomatoStatusLabel.text = $"✓ КУПЛЕНО · ×{CountItem(hero, ItemId.DuelTomato)} В ИНВЕНТАРЕ";
                tomatoStatusLabel.style.color = HudTheme.Health;
                tomatoBuyBtn.text = "КУПЛЕНО";
                SetBuyButtonStyle(tomatoBuyBtn, false, isUrgent: false);
            }
            else
            {
                tomatoStatusLabel.text = "ФАН · 1 РАЗ НА ИГРОКА · 10 ШТ.";
                tomatoStatusLabel.style.color = new Color(1.00f, 0.66f, 0.60f, 0.96f);
                tomatoBuyBtn.text = hasTomatoSpace ? $"КУПИТЬ · {FormatGold(DuelState.TomatoCost)}" : "НЕТ МЕСТА";
                SetBuyButtonStyle(tomatoBuyBtn, canAct && hasTomatoSpace && gold >= DuelState.TomatoCost, isUrgent: false);
            }

            // 8. Betting desk
            RefreshBettingSection(duel, hero, canAct, gold);
        }

        static void RefreshTeamOnceCard(
            bool boughtByTeam, int cost, bool canAct, int gold, bool hasSpace,
            Label statusLbl, Button buyBtn)
        {
            if (boughtByTeam)
            {
                statusLbl.text = "✓ КУПЛЕНО ВАШЕЙ КОМАНДОЙ";
                statusLbl.style.color = HudTheme.Health;
                buyBtn.text = "КУПЛЕНО";
                SetBuyButtonStyle(buyBtn, false, isUrgent: false);
            }
            else
            {
                statusLbl.text = "ДОСТУПНО · 1 НА КОМАНДУ";
                statusLbl.style.color = HudTheme.Muted;
                buyBtn.text = hasSpace ? $"КУПИТЬ · {FormatGold(cost)}" : "НЕТ МЕСТА";
                SetBuyButtonStyle(buyBtn, canAct && hasSpace && gold >= cost, isUrgent: false);
            }
        }

        static void SetBuyButtonStyle(Button btn, bool enabled, bool isUrgent)
        {
            btn.SetEnabled(enabled);
            if (!enabled)
            {
                btn.style.opacity = 0.48f;
                btn.style.backgroundColor = HudTheme.Slot;
                btn.style.color = HudTheme.Muted;
                HudChrome.BorderColor(btn, HudTheme.LineStrong);
                return;
            }
            btn.style.opacity = 1f;
            if (isUrgent)
            {
                btn.style.backgroundColor = HudTheme.Crimson;
                btn.style.color = HudTheme.Text;
                HudChrome.BorderColor(btn, HudTheme.CrimsonSoft);
            }
            else
            {
                btn.style.backgroundColor = HudTheme.Gold;
                btn.style.color = new Color(0.09f, 0.06f, 0.02f, 1f);
                HudChrome.BorderColor(btn, HudTheme.GoldBright);
            }
        }

        void RefreshBettingSection(DuelState duel, Unit hero, bool canAct, int gold)
        {
            int bank0 = duel.TotalBetOnTeam(0);
            int bank1 = duel.TotalBetOnTeam(1);
            betTeam0Bank.text = $"Банк: {FormatGold(bank0)} з.";
            betTeam1Bank.text = $"Банк: {FormatGold(bank1)} з.";

            string cand0 = CandidateName(currentWorld, duel.Candidate0Id);
            string cand1 = CandidateName(currentWorld, duel.Candidate1Id);
            betTeam0Title.text = string.IsNullOrEmpty(cand0) ? "НА СИНИХ" : $"СИНИЕ · {cand0}";
            betTeam1Title.text = string.IsNullOrEmpty(cand1) ? "НА КРАСНЫХ" : $"КРАСНЫЕ · {cand1}";

            sbyte lockedTeam = -1;
            int ownAmt = 0;
            bool hasBet = hero != null && duel.TryGetBet(hero.Id, out lockedTeam, out ownAmt);
            int activeSide = ResolveActiveBetTeam(duel, hero);

            SetSideSelected(betTeam0Btn, activeSide == 0, isBlue: true, canSwitch: !hasBet || lockedTeam == 0);
            SetSideSelected(betTeam1Btn, activeSide == 1, isBlue: false, canSwitch: !hasBet || lockedTeam == 1);

            for (int i = 0; i < BetAmounts.Length; i++)
            {
                int amt = BetAmounts[i];
                bool enough = amt < 0 ? gold > 0 : gold >= amt;
                SetBtnEnabled(betStakeBtns[i], canAct && enough);
            }

            if (hasBet)
            {
                string sideName = lockedTeam == 0 ? "СИНИХ" : "КРАСНЫХ";
                betOwnStatusLabel.text = $"Ваша ставка: {FormatGold(ownAmt)} з. на {sideName}  →  выигрыш {FormatGold(ownAmt * DuelState.BetPayoutMultiplier)} з.";
                betOwnStatusLabel.style.color = HudTheme.GoldBright;
            }
            else
            {
                string pickName = activeSide == 0 ? "СИНИХ" : "КРАСНЫХ";
                betOwnStatusLabel.text = $"Выбраны {pickName} · нажмите сумму справа, чтобы сделать ставку.";
                betOwnStatusLabel.style.color = HudTheme.Steel;
            }
        }

        static void SetSideSelected(Button btn, bool selected, bool isBlue, bool canSwitch)
        {
            btn.SetEnabled(canSwitch);
            btn.style.opacity = canSwitch ? (selected ? 1f : 0.70f) : 0.36f;
            if (isBlue)
            {
                btn.style.backgroundColor = selected
                    ? new Color(0.14f, 0.30f, 0.56f, 0.98f)
                    : new Color(0.09f, 0.16f, 0.28f, 0.92f);
                HudChrome.BorderColor(btn, selected ? HudTheme.GoldBright : new Color(HudTheme.Mana.r, HudTheme.Mana.g, HudTheme.Mana.b, 0.42f));
            }
            else
            {
                btn.style.backgroundColor = selected
                    ? new Color(0.50f, 0.14f, 0.18f, 0.98f)
                    : new Color(0.24f, 0.09f, 0.12f, 0.92f);
                HudChrome.BorderColor(btn, selected ? HudTheme.GoldBright : new Color(HudTheme.Crimson.r, HudTheme.Crimson.g, HudTheme.Crimson.b, 0.42f));
            }
        }

        static string CandidateName(Simulation world, int unitId)
        {
            if (world == null || unitId < 0) return "";
            var u = world.GetUnit(unitId);
            if (u == null) return "";
            var vis = HeroVisual.For(u.Loadout);
            return (vis.ShortName ?? vis.Name ?? "").ToUpperInvariant();
        }

        static void SetBtnEnabled(Button btn, bool enabled)
        {
            btn.SetEnabled(enabled);
            btn.style.opacity = enabled ? 1f : 0.40f;
        }

        static int CountItem(Unit hero, ItemId id)
        {
            if (hero == null) return 0;
            int total = 0;
            var inv = hero.Inventory;
            for (int i = 0; i < inv.Length; i++)
                if (inv[i].Id == id) total += Math.Max(1, (int)inv[i].Charges);
            return total;
        }

        static bool HasItemRoom(Unit hero, ItemId id)
        {
            var inv = hero.Inventory;
            for (int i = 0; i < inv.Length; i++)
                if (inv[i].IsEmpty || inv[i].Id == id) return true;
            return false;
        }

        static string FormatGold(int value) => value.ToString("N0").Replace(',', ' ');

        static Texture2D LoadPigIcon() =>
            cachedPigIcon != null ? cachedPigIcon : (cachedPigIcon = Resources.Load<Texture2D>("Hud/item_fate_pig"));

        static Texture2D LoadPigSign() =>
            cachedPigSign != null ? cachedPigSign : (cachedPigSign = Resources.Load<Texture2D>("Hud/duel_pig_sign"));

        static Texture2D LoadHorseIcon() =>
            cachedHorseIcon != null ? cachedHorseIcon : (cachedHorseIcon = Resources.Load<Texture2D>("wc3/bq-8"));

        static Texture2D LoadDisrespectIcon() =>
            cachedDisrespectIcon != null ? cachedDisrespectIcon : (cachedDisrespectIcon = Resources.Load<Texture2D>("wc3/bq-2"));

        static Texture2D LoadAssassinIcon() =>
            cachedAssassinIcon != null ? cachedAssassinIcon : (cachedAssassinIcon = Resources.Load<Texture2D>("Hud/duel_assassin_icon") ?? Resources.Load<Texture2D>("Hud/li_shuwen_t"));

        static Texture2D LoadTagInIcon() =>
            cachedTagInIcon != null ? cachedTagInIcon : (cachedTagInIcon = Resources.Load<Texture2D>("Hud/item_duel_tag_in"));

        static Texture2D LoadSquashRainIcon() =>
            cachedSquashRainIcon != null ? cachedSquashRainIcon : (cachedSquashRainIcon = Resources.Load<Texture2D>("Hud/duel_squash_rain"));

        static Texture2D LoadSquashSquadIcon() =>
            cachedSquashSquadIcon != null ? cachedSquashSquadIcon : (cachedSquashSquadIcon = Resources.Load<Texture2D>("Hud/duel_squash_squad"));

        static Texture2D LoadTomatoIcon() =>
            cachedTomatoIcon != null ? cachedTomatoIcon : (cachedTomatoIcon = Resources.Load<Texture2D>("Hud/item_duel_tomato"));
    }
}
