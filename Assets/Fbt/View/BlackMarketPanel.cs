using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Kiritsugu's Crazy Black Market UI (black_market.js / black_market.css): faithful 800x600 PvZ Crazy Dave
    /// trunk scene with bitmap glyph fonts, rarity tier frames, live bid step controls, countdown, and PvZ sounds.
    /// </summary>
    public sealed class BlackMarketPanel : IHudModal
    {
        readonly struct GlyphSpec
        {
            public readonly string File;
            public readonly int Width;
            public readonly int Advance;
            public readonly int OffsetX;

            public GlyphSpec(string file, int width, int advance, int offsetX)
            {
                File = file;
                Width = width;
                Advance = advance;
                OffsetX = offsetX;
            }
        }

        sealed class BitmapFont
        {
            public string Prefix;
            public int Height;
            public float Scale = 1f;
            public Dictionary<char, GlyphSpec> Glyphs;
        }

        sealed class SlotEntry
        {
            public VisualElement Root;
            public VisualElement ItemButton;
            public VisualElement ItemIcon;
            public VisualElement TierFrame;
            public VisualElement SoldOut;
            public VisualElement PriceTag;
            public VisualElement OfferRow;
            public VisualElement OfferTag;
            public Button PlusBtn;
            public Button MinusBtn;
            public int LotIndex;
            public string LastPriceText;
            public int LastOffer = int.MinValue;
            public bool HasButtonState;
            public bool LastCanMinus;
            public bool LastCanPlus;
            public bool LastCanAfford;
        }

        static readonly BitmapFont TagFont = new BitmapFont
        {
            Prefix = "tag_",
            Height = 17,
            Glyphs = new Dictionary<char, GlyphSpec>
            {
                ['$'] = new GlyphSpec("dollar", 8, 9, 0), [','] = new GlyphSpec("comma", 3, 4, 1),
                ['0'] = new GlyphSpec("0", 7, 7, 0), ['1'] = new GlyphSpec("1", 3, 3, 0),
                ['2'] = new GlyphSpec("2", 8, 8, 0), ['3'] = new GlyphSpec("3", 8, 8, 0),
                ['4'] = new GlyphSpec("4", 7, 7, 0), ['5'] = new GlyphSpec("5", 8, 8, 0),
                ['6'] = new GlyphSpec("6", 8, 8, 0), ['7'] = new GlyphSpec("7", 7, 8, 0),
                ['8'] = new GlyphSpec("8", 7, 8, 0), ['9'] = new GlyphSpec("9", 7, 8, 0),
                ['+'] = new GlyphSpec("plus", 7, 8, 0), ['-'] = new GlyphSpec("minus", 7, 7, 0),
            },
        };

        static readonly BitmapFont PageFont = new BitmapFont
        {
            Prefix = "page_",
            Height = 17,
            Glyphs = new Dictionary<char, GlyphSpec>
            {
                [' '] = new GlyphSpec(null, 0, 4, 0), ['P'] = new GlyphSpec("P", 8, 8, 0),
                ['a'] = new GlyphSpec("a", 8, 7, 0), ['g'] = new GlyphSpec("g", 7, 7, 0),
                ['e'] = new GlyphSpec("e", 6, 6, 0), ['o'] = new GlyphSpec("o", 7, 7, 0),
                ['f'] = new GlyphSpec("f", 8, 8, 0), ['0'] = new GlyphSpec("0", 7, 7, 0),
                ['1'] = new GlyphSpec("1", 3, 3, 0), ['2'] = new GlyphSpec("2", 8, 8, 0),
                ['3'] = new GlyphSpec("3", 8, 8, 0), ['4'] = new GlyphSpec("4", 7, 7, 0),
                ['5'] = new GlyphSpec("5", 8, 8, 0), ['6'] = new GlyphSpec("6", 8, 8, 0),
                ['7'] = new GlyphSpec("7", 7, 8, 0), ['8'] = new GlyphSpec("8", 7, 8, 0),
                ['9'] = new GlyphSpec("9", 7, 8, 0),
            },
        };

        static readonly BitmapFont CoinFont = new BitmapFont
        {
            Prefix = "coin_",
            Height = 31,
            Glyphs = new Dictionary<char, GlyphSpec>
            {
                ['$'] = new GlyphSpec("dollar", 17, 9, 0), [','] = new GlyphSpec("comma", 12, 5, 0),
                ['0'] = new GlyphSpec("0", 18, 12, 1), ['1'] = new GlyphSpec("1", 12, 11, 3),
                ['2'] = new GlyphSpec("2", 17, 11, 1), ['3'] = new GlyphSpec("3", 17, 11, 1),
                ['4'] = new GlyphSpec("4", 17, 11, 1), ['5'] = new GlyphSpec("5", 18, 12, 1),
                ['6'] = new GlyphSpec("6", 18, 11, 0), ['7'] = new GlyphSpec("7", 18, 11, 0),
                ['8'] = new GlyphSpec("8", 18, 11, 0), ['9'] = new GlyphSpec("9", 18, 11, 1),
            },
        };

        static readonly BitmapFont TimerFont = new BitmapFont
        {
            Prefix = "timer_",
            Height = 43,
            Scale = 1.5f,
            Glyphs = new Dictionary<char, GlyphSpec>
            {
                ['0'] = new GlyphSpec("0", 20, 12, -4), ['1'] = new GlyphSpec("1", 15, 7, -4),
                ['2'] = new GlyphSpec("2", 20, 12, -4), ['3'] = new GlyphSpec("3", 19, 12, -4),
                ['4'] = new GlyphSpec("4", 21, 13, -4), ['5'] = new GlyphSpec("5", 19, 11, -4),
                ['6'] = new GlyphSpec("6", 20, 12, -4), ['7'] = new GlyphSpec("7", 20, 13, -4),
                ['8'] = new GlyphSpec("8", 20, 12, -4), ['9'] = new GlyphSpec("9", 20, 12, -4),
            },
        };

        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, AudioClip> audioCache = new Dictionary<string, AudioClip>();

        sealed class DirectItemEntry
        {
            public ItemId Item;
            public BlackMarketTier Tier;
            public Button CardBtn;
            public VisualElement Icon;
            public Label PriceLabel;
            public int LastPrice = int.MinValue;
            public bool LastEnabled = true;
            public bool LastOwned;
        }

        readonly GameNet net;
        readonly VisualElement overlay, scene, shelf, timerContainer, pageContainer, goldContainer;
        readonly VisualElement directShopRoot, directGrid;
        readonly Label directGoldLabel;
        readonly List<DirectItemEntry> directEntries = new List<DirectItemEntry>(16);
        readonly VisualElement tooltipBox, tooltipStructuredBody;
        readonly Label tooltipTitle, tooltipLvl, tooltipMeta, tooltipBody;
        readonly List<SlotEntry> slotEntries = new List<SlotEntry>(BlackMarketState.MaxLots);
        readonly Dictionary<int, int> offers = new Dictionary<int, int>();

        AudioSource openThemeSource;
        AudioSource sfxSource;

        int offersAuctionId = -1;
        int renderedAuctionId = -1;
        bool renderedOpen;
        int renderedLotSignature;
        bool renderedDirectMode;
        bool auctionWasOpen;
        int lastGold = int.MinValue;
        int lastTimerSec = int.MinValue;
        ItemId hoveredItem;

        Simulation currentWorld;
        Unit currentHero;

        public bool IsOpen { get; private set; }

        public BlackMarketPanel(VisualElement root, GameNet net, AudioSource themeSource, AudioSource sfxSource)
        {
            this.net = net;
            openThemeSource = themeSource;
            this.sfxSource = sfxSource;

            overlay = new VisualElement { name = "black-market-overlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.right = 0; overlay.style.top = 0; overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.01f, 0.02f, 0.04f, 0.72f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.display = DisplayStyle.None;

            scene = new VisualElement { name = "kiritsugu-shop-scene" };
            scene.style.width = 800;
            scene.style.height = 600;
            scene.style.position = Position.Relative;
            scene.style.overflow = Overflow.Visible;

            scene.Add(Layer("background", 0, 0, 800, 600));
            scene.Add(Layer("hatchback", 299, 0, 406, 173));
            scene.Add(Layer("car", 196, 138, 604, 462));
            scene.Add(Layer("sign", 292, -30, 508, 145));
            scene.Add(Layer("character", 4, 108, 310, 492));

            shelf = new VisualElement { name = "kiritsugu-shop-shelf" };
            shelf.style.position = Position.Absolute;
            shelf.style.left = 408; shelf.style.top = 205; shelf.style.width = 300; shelf.style.height = 200;
            shelf.style.flexDirection = FlexDirection.Row;
            shelf.style.flexWrap = Wrap.Wrap;
            shelf.style.alignContent = Align.FlexStart;
            scene.Add(shelf);

            var prevBtn = Layer("prev_disabled", 252, 402, 96, 75);
            scene.Add(prevBtn);

            var nextBtn = Layer("next_disabled", 596, 402, 136, 83);
            scene.Add(nextBtn);

            timerContainer = new VisualElement { pickingMode = PickingMode.Ignore };
            timerContainer.style.position = Position.Absolute;
            timerContainer.style.left = 596; timerContainer.style.top = 409;
            timerContainer.style.width = 136; timerContainer.style.height = 65;
            timerContainer.style.alignItems = Align.Center;
            timerContainer.style.justifyContent = Justify.Center;
            scene.Add(timerContainer);

            pageContainer = new VisualElement { pickingMode = PickingMode.Ignore };
            pageContainer.style.position = Position.Absolute;
            pageContainer.style.left = 413; pageContainer.style.top = 487;
            pageContainer.style.width = 120; pageContainer.style.height = 17;
            pageContainer.style.alignItems = Align.Center;
            SetBitmapText(pageContainer, PageFont, "Page 1 of 1");
            scene.Add(pageContainer);

            var closeBtn = new Button(Close);
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.left = 363; closeBtn.style.top = 518;
            closeBtn.style.width = 138; closeBtn.style.height = 80;
            closeBtn.style.paddingLeft = closeBtn.style.paddingRight = closeBtn.style.paddingTop = closeBtn.style.paddingBottom = 0;
            closeBtn.style.marginLeft = closeBtn.style.marginRight = closeBtn.style.marginTop = closeBtn.style.marginBottom = 0;
            closeBtn.style.borderLeftWidth = closeBtn.style.borderRightWidth = closeBtn.style.borderTopWidth = closeBtn.style.borderBottomWidth = 0;
            closeBtn.style.backgroundColor = Color.clear;
            closeBtn.style.alignItems = Align.Center;
            closeBtn.style.justifyContent = Justify.Center;
            var normalTex = LoadTex("main_menu");
            var loadedHover = LoadTex("main_menu_hover");
            var hoverTex = loadedHover != null ? loadedHover : normalTex;
            var loadedDown = LoadTex("main_menu_down");
            var downTex = loadedDown != null ? loadedDown : hoverTex;
            if (normalTex != null) closeBtn.style.backgroundImage = new StyleBackground(normalTex);
            closeBtn.RegisterCallback<PointerEnterEvent>(_ => { if (hoverTex != null) closeBtn.style.backgroundImage = new StyleBackground(hoverTex); });
            closeBtn.RegisterCallback<PointerLeaveEvent>(_ => { if (normalTex != null) closeBtn.style.backgroundImage = new StyleBackground(normalTex); });
            closeBtn.RegisterCallback<PointerDownEvent>(_ => { if (downTex != null) closeBtn.style.backgroundImage = new StyleBackground(downTex); });
            closeBtn.RegisterCallback<PointerUpEvent>(_ => { if (hoverTex != null) closeBtn.style.backgroundImage = new StyleBackground(hoverTex); });
            var closeText = new VisualElement { pickingMode = PickingMode.Ignore };
            closeText.style.width = 62; closeText.style.height = 43; closeText.style.marginRight = 10;
            var ctTex = LoadTex("close_text");
            if (ctTex != null) closeText.style.backgroundImage = new StyleBackground(ctTex);
            closeBtn.Add(closeText);
            scene.Add(closeBtn);

            var coinBank = Layer("coin_bank", 650, 560, 128, 31);
            coinBank.style.flexDirection = FlexDirection.Row;
            coinBank.style.justifyContent = Justify.FlexEnd;
            coinBank.style.alignItems = Align.Center;
            goldContainer = new VisualElement { pickingMode = PickingMode.Ignore };
            goldContainer.style.height = 31;
            goldContainer.style.marginRight = 6;
            coinBank.Add(goldContainer);
            scene.Add(coinBank);

            overlay.Add(scene);

            // Duel Direct Black Market Shop (Kiritsugu Master only, during Duel Selection, no auction, full Black Market pool).
            overlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == overlay) { Close(); e.StopPropagation(); }
            });
            directShopRoot = BuildDirectShop(out directGrid, out directGoldLabel);
            overlay.Add(directShopRoot);

            tooltipBox = new VisualElement { pickingMode = PickingMode.Ignore };
            tooltipBox.AddToClassList("ability-tooltip");
            tooltipBox.AddToClassList("panel");
            tooltipBox.style.position = Position.Absolute;
            tooltipBox.style.bottom = 18;
            tooltipBox.style.width = 420;
            tooltipBox.style.display = DisplayStyle.None;
            var tooltipHeader = new VisualElement { pickingMode = PickingMode.Ignore };
            tooltipHeader.AddToClassList("tooltip-header");
            tooltipTitle = new Label { pickingMode = PickingMode.Ignore };
            tooltipTitle.AddToClassList("tooltip-title");
            tooltipLvl = new Label { pickingMode = PickingMode.Ignore };
            tooltipLvl.AddToClassList("tooltip-lvl");
            tooltipLvl.style.display = DisplayStyle.None;
            tooltipHeader.Add(tooltipTitle);
            tooltipHeader.Add(tooltipLvl);
            tooltipMeta = new Label { pickingMode = PickingMode.Ignore };
            tooltipMeta.AddToClassList("tooltip-meta-item");
            tooltipMeta.style.marginBottom = 6;
            tooltipMeta.style.paddingBottom = 6;
            tooltipMeta.style.borderBottomWidth = 1;
            tooltipMeta.style.borderBottomColor = new Color(1f, 1f, 1f, 0.12f);
            tooltipBody = new Label { pickingMode = PickingMode.Ignore };
            tooltipBody.AddToClassList("tooltip-body");
            tooltipStructuredBody = new VisualElement { pickingMode = PickingMode.Ignore };
            tooltipStructuredBody.style.display = DisplayStyle.None;
            tooltipBox.Add(tooltipHeader);
            tooltipBox.Add(tooltipMeta);
            tooltipBox.Add(tooltipBody);
            tooltipBox.Add(tooltipStructuredBody);
            overlay.Add(tooltipBox);

            overlay.RegisterCallback<GeometryChangedEvent>(e => UpdateScale(e.newRect));
            root.Q("hud-root")?.Add(overlay);
        }

        void UpdateScale(Rect rect)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            float sx = (rect.width - 32f) / 800f;
            // Sign overhangs 30 px above the 600 px trunk scene; reserve symmetrical vertical headroom (660 px).
            float sy = (rect.height - 16f) / 660f;
            float scale = Mathf.Clamp(Mathf.Min(sx, sy), 0.7f, 1.8f);
            scene.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        public static bool CanOwnHeroUse(Simulation world, Unit ownHero) =>
            world != null && ownHero != null && world.Rounds.Enabled
            && (world.Rounds.Duel.IsActive
                ? world.IsDuelDirectBlackMarketOpen(ownHero)
                : (world.GetMaster(ownHero) is Unit m && m.Loadout == Loadouts.Kiritsugu && m.MasterUpgraded));

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            overlay.style.display = DisplayStyle.Flex;
            renderedAuctionId = -1;
            hoveredItem = ItemId.None;
            tooltipBox.style.display = DisplayStyle.None;
            UpdateScale(overlay.worldBound);
            PlayOpenTheme();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            overlay.style.display = DisplayStyle.None;
            tooltipBox.style.display = DisplayStyle.None;
            hoveredItem = ItemId.None;
            if (openThemeSource != null && openThemeSource.isPlaying) openThemeSource.Stop();
            PlaySfx("hatchback_close");
        }

        public void Update(Simulation world, Unit ownHero)
        {
            currentWorld = world;
            currentHero = ownHero;
            if (world == null || ownHero == null || !world.Rounds.Enabled)
            {
                auctionWasOpen = false;
                if (IsOpen) Close();
                return;
            }
            if (IsOpen && openThemeSource != null && openThemeSource.isPlaying)
                openThemeSource.volume = GameSettings.Current.InterfaceVolume;

            var bm = world.Rounds.BlackMarket;
            if (bm.AuctionId != offersAuctionId)
            {
                offers.Clear();
                offersAuctionId = bm.AuctionId;
            }

            // Win prize sound plays when an auction closes with any lot won by the local player, even if closed.
            if (auctionWasOpen && !bm.Open)
            {
                for (int i = 0; i < bm.Lots.Count; i++)
                {
                    if (bm.Lots[i].Sold && bm.Lots[i].LeaderUnitId == ownHero.Id)
                    {
                        PlaySfx("prize");
                        break;
                    }
                }
            }
            auctionWasOpen = bm.Open;

            if (!CanOwnHeroUse(world, ownHero))
            {
                if (IsOpen) Close();
                return;
            }
            if (!IsOpen) return;

            bool directMode = world.IsDuelDirectBlackMarketOpen(ownHero);
            if (directMode != renderedDirectMode)
            {
                renderedDirectMode = directMode;
                lastGold = int.MinValue;
                HudChrome.SetDisplay(scene, !directMode);
                HudChrome.SetDisplay(directShopRoot, directMode);
                hoveredItem = ItemId.None;
                tooltipBox.style.display = DisplayStyle.None;
            }

            if (directMode)
            {
                UpdateDirectShop(world, ownHero);
                return;
            }

            int sig = ComputeLotSignature(bm, ownHero.Id);
            if (bm.AuctionId != renderedAuctionId || bm.Open != renderedOpen || sig != renderedLotSignature)
            {
                renderedAuctionId = bm.AuctionId;
                renderedOpen = bm.Open;
                renderedLotSignature = sig;
                RebuildShelf(bm, ownHero);
            }

            int gold = ownHero.Gold;
            if (gold != lastGold)
            {
                lastGold = gold;
                SetBitmapText(goldContainer, CoinFont, FormatMoney(gold), maxWidth: 114f);
            }

            int sec = bm.Open ? Mathf.Max(0, Mathf.CeilToInt(bm.Remaining - 0.001f)) : 0;
            if (sec != lastTimerSec)
            {
                lastTimerSec = sec;
                SetBitmapText(timerContainer, TimerFont, sec.ToString());
            }

            UpdateOffers(bm, ownHero);
        }

        VisualElement BuildDirectShop(out VisualElement grid, out Label goldLbl)
        {
            var panel = new VisualElement { name = "duel-black-market-direct", pickingMode = PickingMode.Position };
            panel.AddToClassList("chamfer-host");
            panel.style.width = 860;
            panel.style.maxWidth = Length.Percent(94);
            panel.style.height = Length.Percent(82);
            panel.style.maxHeight = 640;
            panel.style.minHeight = 420;
            panel.style.flexDirection = FlexDirection.Column;
            panel.style.paddingLeft = 22; panel.style.paddingRight = 22;
            panel.style.paddingTop = 18; panel.style.paddingBottom = 16;
            panel.style.display = DisplayStyle.None;
            ChamferFrame.Attach(panel, cut: 14f, border: HudTheme.Gold, accent: HudTheme.GoldBright, shadow: 12f, sheen: 0.06f);

            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            head.style.marginBottom = 12;
            head.style.paddingBottom = 10;
            head.style.flexShrink = 0;
            head.style.borderBottomWidth = 1;
            head.style.borderBottomColor = new Color(HudTheme.GoldLine.r, HudTheme.GoldLine.g, HudTheme.GoldLine.b, 0.42f);

            var left = new VisualElement();
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            var eyebrow = new Label("МАСТЕР КИРИЦУГУ · ФАЗА ВЫБОРА ДУЭЛИ");
            eyebrow.style.fontSize = 10;
            eyebrow.style.letterSpacing = 1.2f;
            eyebrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            eyebrow.style.color = HudTheme.Gold;
            var title = new Label("ЧЁРНЫЙ РЫНОК · ПРЯМАЯ ПОКУПКА");
            title.style.fontSize = 19;
            title.style.letterSpacing = 0.5f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = HudTheme.Text;
            var sub = new Label("Без ставок · весь ассортимент Чёрного рынка (включая фиолетовый и красный тиры) · закрывается с началом дуэли");
            sub.style.fontSize = 11f;
            sub.style.color = HudTheme.Muted;
            sub.style.whiteSpace = WhiteSpace.Normal;
            left.Add(eyebrow);
            left.Add(title);
            left.Add(sub);

            var right = new VisualElement();
            right.style.flexDirection = FlexDirection.Row;
            right.style.alignItems = Align.Center;
            right.style.flexShrink = 0;

            var goldBox = new VisualElement();
            goldBox.style.height = 32;
            goldBox.style.paddingLeft = 11; goldBox.style.paddingRight = 11;
            goldBox.style.justifyContent = Justify.Center;
            goldBox.style.alignItems = Align.Center;
            goldBox.style.marginRight = 10;
            goldBox.style.backgroundColor = HudTheme.PanelSoft;
            HudChrome.Border(goldBox, 1, HudTheme.GoldLine, 6);

            goldLbl = new Label("0 з.");
            goldLbl.style.fontSize = 14;
            goldLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            goldLbl.style.color = HudTheme.GoldBright;
            goldBox.Add(goldLbl);

            var closeBtn = new Button(Close) { text = "✕" };
            closeBtn.style.width = 32; closeBtn.style.height = 32;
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

            right.Add(goldBox);
            right.Add(closeBtn);
            head.Add(left);
            head.Add(right);
            panel.Add(head);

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
            scroll.contentContainer.style.flexShrink = 0;

            grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.SpaceBetween;
            grid.style.paddingRight = 6;
            scroll.Add(grid);
            panel.Add(scroll);

            var catalog = BlackMarketState.DuelDirectCatalog;
            for (int i = 0; i < catalog.Count; i++)
            {
                var (item, tier) = catalog[i];
                var entry = CreateDirectSlot(item, tier);
                directEntries.Add(entry);
                grid.Add(entry.CardBtn);
            }

            return panel;
        }

        DirectItemEntry CreateDirectSlot(ItemId item, BlackMarketTier tier)
        {
            Color tc = TierColor(tier);
            var btn = new Button(() =>
            {
                if (currentWorld == null || currentHero == null) return;
                if (!currentWorld.IsDuelDirectBlackMarketOpen(currentHero)) return;
                int price = BlackMarketState.DuelDirectPrice(item);
                if (currentHero.Gold < price) return;
                PlaySfx("coin");
                net?.RequestBuyDuelBlackMarketItem(item);
            });
            btn.style.width = Length.Percent(24.1f);
            btn.style.height = 112;
            btn.style.marginBottom = 9;
            btn.style.paddingLeft = 8; btn.style.paddingRight = 8;
            btn.style.paddingTop = 8; btn.style.paddingBottom = 7;
            btn.style.flexDirection = FlexDirection.Column;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.SpaceBetween;
            btn.style.backgroundColor = HudTheme.PanelColor;
            HudChrome.Radius(btn, 7);
            btn.style.borderTopWidth = 2;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderTopColor = tc;
            var dimBorder = new Color(tc.r, tc.g, tc.b, 0.42f);
            btn.style.borderLeftColor = dimBorder;
            btn.style.borderRightColor = dimBorder;
            btn.style.borderBottomColor = dimBorder;

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.width = 48; icon.style.height = 48;
            icon.style.backgroundColor = HudTheme.Ink;
            HudChrome.Border(icon, 1, new Color(tc.r, tc.g, tc.b, 0.55f), 6);
            var tex = ItemVisual.IconOf(item);
            if (tex != null)
            {
                icon.style.backgroundImage = new StyleBackground(tex);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }

            var nameLbl = new Label(ItemVisual.TitleOf(item)) { pickingMode = PickingMode.Ignore };
            nameLbl.style.fontSize = 11f;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = HudTheme.Text;
            nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            nameLbl.style.whiteSpace = WhiteSpace.Normal;
            nameLbl.style.maxHeight = 28;
            nameLbl.style.overflow = Overflow.Hidden;

            var priceLbl = new Label("") { pickingMode = PickingMode.Ignore };
            priceLbl.style.fontSize = 11.5f;
            priceLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            priceLbl.style.color = HudTheme.GoldBright;
            priceLbl.style.unityTextAlign = TextAnchor.MiddleCenter;

            btn.Add(icon);
            btn.Add(nameLbl);
            btn.Add(priceLbl);

            btn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                hoveredItem = item;
                icon.style.scale = new Scale(new Vector3(1.07f, 1.07f, 1f));
                int price = BlackMarketState.DuelDirectPrice(item);
                ShowItemTooltip(item, tier, price, "Прямая покупка · Без ставок");
            });
            btn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                icon.style.scale = new Scale(Vector3.one);
                if (hoveredItem == item)
                {
                    hoveredItem = ItemId.None;
                    tooltipBox.style.display = DisplayStyle.None;
                }
            });

            return new DirectItemEntry { Item = item, Tier = tier, CardBtn = btn, Icon = icon, PriceLabel = priceLbl };
        }

        void UpdateDirectShop(Simulation world, Unit hero)
        {
            int gold = hero.Gold;
            if (gold != lastGold)
            {
                lastGold = gold;
                directGoldLabel.text = $"{gold:N0} з.".Replace(',', ' ');
            }

            for (int i = 0; i < directEntries.Count; i++)
            {
                var e = directEntries[i];
                int price = BlackMarketState.DuelDirectPrice(e.Item);
                bool canReceive = world.CanReceiveItem(hero, e.Item, projected: false, allowStash: true);
                bool canBuy = canReceive && gold >= price;

                if (e.LastPrice != price)
                {
                    e.LastPrice = price;
                    e.PriceLabel.text = $"{price:N0} з.".Replace(',', ' ');
                    e.PriceLabel.style.color = HudTheme.GoldBright;
                }
                if (e.LastEnabled != canBuy)
                {
                    e.LastEnabled = canBuy;
                    e.CardBtn.SetEnabled(canBuy);
                    e.CardBtn.style.opacity = canBuy ? 1f : 0.45f;
                }
            }
        }

        void ShowItemTooltip(ItemId item, BlackMarketTier tier, int price, string statusSuffix)
        {
            tooltipTitle.text = ItemVisual.TitleOf(item);
            int lvl = ItemCatalog.CombatLevelOf(item);
            for (int l = 0; l <= 6; l++) tooltipLvl.EnableInClassList($"lvl-{l}", l == lvl);
            if (lvl > 0)
            {
                tooltipLvl.text = $"LVL {lvl}";
                tooltipLvl.style.display = DisplayStyle.Flex;
            }
            else
            {
                tooltipLvl.style.display = DisplayStyle.None;
            }
            float baseCd = ItemCatalog.BaseCooldown(item);
            string cdPart = baseCd > 0f ? $"   ·   КД: {baseCd:0.#} с" : "";
            tooltipMeta.text = $"Тир: {TierName(tier)}   ·   Цена: {price:N0} зол.{cdPart}   ·   {statusSuffix}";
            string itemDesc = ItemVisual.DescribeItem(item, currentWorld, currentHero) ?? "";
            if (DescriptionBlocks.IsStructured(itemDesc))
            {
                tooltipBody.style.display = DisplayStyle.None;
                tooltipStructuredBody.style.display = DisplayStyle.Flex;
                DescriptionBlocks.Populate(tooltipStructuredBody, itemDesc, compact: false);
            }
            else
            {
                tooltipStructuredBody.style.display = DisplayStyle.None;
                tooltipBody.style.display = DisplayStyle.Flex;
                tooltipBody.text = itemDesc;
            }
            tooltipBox.style.display = DisplayStyle.Flex;
        }

        static int ComputeLotSignature(BlackMarketState bm, int ownId)
        {
            unchecked
            {
                int h = bm.Lots.Count * 397;
                for (int i = 0; i < bm.Lots.Count; i++)
                {
                    var lot = bm.Lots[i];
                    h = (h * 31) ^ (int)lot.Item;
                    h = (h * 31) ^ lot.Price;
                    h = (h * 31) ^ (lot.LeaderUnitId == ownId ? 10000 : lot.LeaderUnitId);
                    h = (h * 31) ^ (lot.Sold ? 1 : 0);
                }
                return h;
            }
        }

        void RebuildShelf(BlackMarketState bm, Unit hero)
        {
            shelf.Clear();
            slotEntries.Clear();
            for (int i = 0; i < bm.Lots.Count; i++)
                slotEntries.Add(CreateSlot(bm, hero, i));
        }

        SlotEntry CreateSlot(BlackMarketState bm, Unit hero, int index)
        {
            var lot = bm.Lots[index];
            bool open = bm.Open;
            bool leading = lot.LeaderUnitId == hero.Id;

            var slot = new VisualElement();
            slot.style.width = 75;
            slot.style.height = 92;
            slot.style.marginBottom = 8;
            slot.style.alignItems = Align.Center;

            var itemBtn = new VisualElement();
            itemBtn.style.width = 64;
            itemBtn.style.height = 47;
            itemBtn.style.position = Position.Relative;

            var itemIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            itemIcon.style.width = 64;
            itemIcon.style.height = 47;
            var tex = ItemVisual.IconOf(lot.Item);
            if (tex != null) itemIcon.style.backgroundImage = new StyleBackground(tex);
            if (!open && !lot.Sold) itemIcon.style.unityBackgroundImageTintColor = new Color(0.55f, 0.55f, 0.55f, 1f);
            itemBtn.Add(itemIcon);

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.StretchToParentSize();
            frame.style.borderLeftWidth = frame.style.borderRightWidth = frame.style.borderTopWidth = frame.style.borderBottomWidth = 2;
            var tierCol = TierColor(lot.Tier);
            frame.style.borderLeftColor = frame.style.borderRightColor = frame.style.borderTopColor = frame.style.borderBottomColor = tierCol;
            itemBtn.Add(frame);

            var soldOut = new VisualElement { pickingMode = PickingMode.Ignore };
            soldOut.style.position = Position.Absolute;
            soldOut.style.left = 12; soldOut.style.top = -1;
            soldOut.style.width = 40; soldOut.style.height = 48;
            var soldTex = LoadTex("sold_out");
            if (soldTex != null) soldOut.style.backgroundImage = new StyleBackground(soldTex);
            soldOut.style.display = lot.Sold ? DisplayStyle.Flex : DisplayStyle.None;
            itemBtn.Add(soldOut);

            slot.Add(itemBtn);

            var priceTag = new VisualElement { pickingMode = PickingMode.Ignore };
            priceTag.style.width = 56;
            priceTag.style.height = 17;
            priceTag.style.marginTop = 6;
            priceTag.style.alignItems = Align.Center;
            priceTag.style.justifyContent = Justify.Center;
            var tagBg = LoadTex("price_tag");
            if (tagBg != null) priceTag.style.backgroundImage = new StyleBackground(tagBg);
            if (leading) priceTag.style.unityBackgroundImageTintColor = new Color(0.44f, 1f, 0.44f, 1f);
            string priceStr = FormatMoney(lot.Price);
            SetBitmapText(priceTag, TagFont, priceStr, maxWidth: 52f);
            slot.Add(priceTag);

            var entry = new SlotEntry
            {
                Root = slot,
                ItemButton = itemBtn,
                ItemIcon = itemIcon,
                TierFrame = frame,
                SoldOut = soldOut,
                PriceTag = priceTag,
                LotIndex = index,
                LastPriceText = priceStr,
            };

            if (open)
            {
                var row = new VisualElement();
                row.style.width = 73;
                row.style.height = 17;
                row.style.marginTop = 5;
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;

                var plusBtn = CreateTagButton("+", tagBg, () =>
                {
                    if (currentWorld == null || currentHero == null) return;
                    var curBm = currentWorld.Rounds.BlackMarket;
                    if (!curBm.Open || index >= curBm.Lots.Count) return;
                    var l = curBm.Lots[index];
                    int cur = CurrentOffer(index, l);
                    if (cur + BlackMarketState.BidStep <= Budget(l, currentHero))
                        offers[index] = cur + BlackMarketState.BidStep;
                    PlaySfx("tap");
                    UpdateOffers(curBm, currentHero);
                });

                var offerTag = new VisualElement { pickingMode = PickingMode.Ignore };
                offerTag.style.width = 45;
                offerTag.style.height = 17;
                offerTag.style.marginLeft = 1;
                offerTag.style.marginRight = 1;
                offerTag.style.overflow = Overflow.Hidden;
                offerTag.style.alignItems = Align.Center;
                offerTag.style.justifyContent = Justify.Center;
                if (tagBg != null) offerTag.style.backgroundImage = new StyleBackground(tagBg);

                var minusBtn = CreateTagButton("-", tagBg, () =>
                {
                    if (currentWorld == null || currentHero == null) return;
                    var curBm = currentWorld.Rounds.BlackMarket;
                    if (!curBm.Open || index >= curBm.Lots.Count) return;
                    var l = curBm.Lots[index];
                    offers[index] = Math.Max(MinimumBid(l), CurrentOffer(index, l) - BlackMarketState.BidStep);
                    PlaySfx("tap");
                    UpdateOffers(curBm, currentHero);
                });

                row.Add(plusBtn);
                row.Add(offerTag);
                row.Add(minusBtn);
                slot.Add(row);

                entry.OfferRow = row;
                entry.OfferTag = offerTag;
                entry.PlusBtn = plusBtn;
                entry.MinusBtn = minusBtn;

                itemBtn.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0 || currentWorld == null || currentHero == null) return;
                    e.StopPropagation();
                    var curBm = currentWorld.Rounds.BlackMarket;
                    if (!curBm.Open || index >= curBm.Lots.Count) return;
                    var l = curBm.Lots[index];
                    int offer = CurrentOffer(index, l);
                    if (offer > Budget(l, currentHero)) return;
                    PlaySfx("coin");
                    if (net != null) net.RequestBlackMarketBid(index, offer);
                });
            }

            itemBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                hoveredItem = lot.Item;
                itemIcon.style.scale = new Scale(new Vector3(1.07f, 1.07f, 1f));
                tooltipTitle.text = ItemVisual.TitleOf(lot.Item);
                int lvl = ItemCatalog.CombatLevelOf(lot.Item);
                for (int l = 0; l <= 6; l++) tooltipLvl.EnableInClassList($"lvl-{l}", l == lvl);
                if (lvl > 0)
                {
                    tooltipLvl.text = $"LVL {lvl}";
                    tooltipLvl.style.display = DisplayStyle.Flex;
                }
                else
                {
                    tooltipLvl.style.display = DisplayStyle.None;
                }
                float baseCd = ItemCatalog.BaseCooldown(lot.Item);
                string cdPart = baseCd > 0f ? $"   ·   КД: {baseCd:0.#} с" : "";
                tooltipMeta.text = $"Тир: {TierName(lot.Tier)}   ·   Цена: {lot.Price:N0} зол.{cdPart}   ·   {(lot.LeaderUnitId == hero.Id ? "Вы лидируете" : lot.LeaderUnitId >= 0 ? "Ставка сделана" : "Без ставок")}";
                string itemDesc = ItemVisual.DescribeItem(lot.Item, currentWorld, currentHero) ?? "";
                if (DescriptionBlocks.IsStructured(itemDesc))
                {
                    tooltipBody.style.display = DisplayStyle.None;
                    tooltipStructuredBody.style.display = DisplayStyle.Flex;
                    DescriptionBlocks.Populate(tooltipStructuredBody, itemDesc, compact: false);
                }
                else
                {
                    tooltipStructuredBody.style.display = DisplayStyle.None;
                    tooltipBody.style.display = DisplayStyle.Flex;
                    tooltipBody.text = itemDesc;
                }
                tooltipBox.style.display = DisplayStyle.Flex;
            });
            itemBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                itemIcon.style.scale = new Scale(Vector3.one);
                if (hoveredItem == lot.Item)
                {
                    hoveredItem = ItemId.None;
                    tooltipBox.style.display = DisplayStyle.None;
                }
            });

            shelf.Add(slot);
            return entry;
        }

        void UpdateOffers(BlackMarketState bm, Unit hero)
        {
            for (int i = 0; i < slotEntries.Count && i < bm.Lots.Count; i++)
            {
                var entry = slotEntries[i];
                if (entry.OfferTag == null) continue;
                var lot = bm.Lots[i];
                int offer = CurrentOffer(i, lot);
                int minBid = MinimumBid(lot);
                int budget = Budget(lot, hero);
                if (offer != entry.LastOffer)
                {
                    entry.LastOffer = offer;
                    SetBitmapText(entry.OfferTag, TagFont, FormatMoney(offer), maxWidth: 41f);
                }
                bool canMinus = offer - BlackMarketState.BidStep >= minBid;
                bool canPlus = offer + BlackMarketState.BidStep <= budget;
                bool canAfford = offer <= budget;
                if (!entry.HasButtonState || canMinus != entry.LastCanMinus)
                {
                    entry.LastCanMinus = canMinus;
                    entry.MinusBtn.SetEnabled(canMinus);
                }
                if (!entry.HasButtonState || canPlus != entry.LastCanPlus)
                {
                    entry.LastCanPlus = canPlus;
                    entry.PlusBtn.SetEnabled(canPlus);
                }
                if (!entry.HasButtonState || canAfford != entry.LastCanAfford)
                {
                    entry.LastCanAfford = canAfford;
                    entry.OfferTag.style.unityBackgroundImageTintColor = canAfford ? Color.white : new Color(1f, 0.38f, 0.38f, 1f);
                    entry.ItemIcon.style.unityBackgroundImageTintColor = canAfford ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
                }
                entry.HasButtonState = true;
            }
        }

        static int MinimumBid(BlackMarketLot lot) =>
            lot.LeaderUnitId < 0 ? lot.StartPrice : lot.Price + BlackMarketState.BidStep;

        static int Budget(BlackMarketLot lot, Unit hero) =>
            hero.Gold + (lot.LeaderUnitId == hero.Id ? lot.Price : 0);

        int CurrentOffer(int lotIndex, BlackMarketLot lot)
        {
            int cur = offers.TryGetValue(lotIndex, out int v) ? v : 0;
            int offer = Math.Max(cur, MinimumBid(lot));
            offers[lotIndex] = offer;
            return offer;
        }

        static Button CreateTagButton(string symbol, Texture2D bg, Action onClick)
        {
            var btn = new Button(onClick);
            btn.style.width = 13;
            btn.style.height = 17;
            btn.style.paddingLeft = btn.style.paddingRight = btn.style.paddingTop = btn.style.paddingBottom = 0;
            btn.style.marginLeft = btn.style.marginRight = btn.style.marginTop = btn.style.marginBottom = 0;
            btn.style.borderLeftWidth = btn.style.borderRightWidth = btn.style.borderTopWidth = btn.style.borderBottomWidth = 0;
            btn.style.backgroundColor = Color.clear;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;
            if (bg != null) btn.style.backgroundImage = new StyleBackground(bg);
            SetBitmapText(btn, TagFont, symbol);
            return btn;
        }

        static VisualElement Layer(string name, float left, float top, float width, float height)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.left = left; el.style.top = top; el.style.width = width; el.style.height = height;
            var tex = LoadTex(name);
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
            return el;
        }

        static void SetBitmapText(VisualElement container, BitmapFont font, string text, float maxWidth = 0f)
        {
            container.Clear();
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            float scale = font.Scale;
            if (maxWidth > 0f && !string.IsNullOrEmpty(text))
            {
                float rawAdvance = 0f;
                for (int i = 0; i < text.Length; i++)
                    if (font.Glyphs.TryGetValue(text[i], out var gm))
                        rawAdvance += gm.Advance * scale;
                if (rawAdvance > maxWidth)
                    scale *= maxWidth / rawAdvance;
            }
            row.style.height = font.Height * scale;
            for (int i = 0; i < text.Length; i++)
            {
                if (!font.Glyphs.TryGetValue(text[i], out var g)) continue;
                var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
                glyph.style.width = g.Width * scale;
                glyph.style.height = font.Height * scale;
                glyph.style.marginLeft = g.OffsetX * scale;
                glyph.style.marginRight = (g.Advance - g.Width - g.OffsetX) * scale;
                if (g.File != null)
                {
                    var tex = LoadTex("font/" + font.Prefix + g.File);
                    if (tex != null) glyph.style.backgroundImage = new StyleBackground(tex);
                }
                row.Add(glyph);
            }
            container.Add(row);
        }

        static string FormatMoney(int value)
        {
            string s = value.ToString();
            if (value >= 10000)
                s = value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            return "$" + s;
        }

        static Color TierColor(BlackMarketTier tier) => tier switch
        {
            BlackMarketTier.Green => new Color(0.40f, 0.79f, 0.42f, 1f),
            BlackMarketTier.Blue => new Color(0.35f, 0.67f, 1f, 1f),
            BlackMarketTier.Purple => new Color(0.74f, 0.49f, 1f, 1f),
            BlackMarketTier.Red => new Color(1f, 0.41f, 0.41f, 1f),
            _ => Color.white,
        };

        static string TierName(BlackMarketTier tier) => tier switch
        {
            BlackMarketTier.Green => "Зелёный (50% цены)",
            BlackMarketTier.Blue => "Синий (75% цены)",
            BlackMarketTier.Purple => "Фиолетовый (эксклюзив)",
            BlackMarketTier.Red => "Красный (редчайший)",
            _ => "",
        };

        static Texture2D LoadTex(string relative)
        {
            if (texCache.TryGetValue(relative, out var tex)) return tex;
            tex = Resources.Load<Texture2D>("Hud/KiritsuguShop/" + relative);
            texCache[relative] = tex;
            return tex;
        }

        static AudioClip LoadAudio(string name)
        {
            if (audioCache.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>("Audio/KiritsuguShop/" + name);
            audioCache[name] = clip;
            return clip;
        }

        void PlayOpenTheme()
        {
            if (openThemeSource == null) return;
            var clip = LoadAudio("open_theme");
            if (clip == null) return;
            openThemeSource.Stop();
            openThemeSource.clip = clip;
            openThemeSource.volume = GameSettings.Current.InterfaceVolume * ViewClock.EnvironmentSfxScale;
            openThemeSource.Play();
        }

        void PlaySfx(string name)
        {
            if (sfxSource == null) return;
            if (name == "tap" && !GameSettings.Current.UiClicksEnabled) return;
            var clip = LoadAudio(name);
            if (clip == null) return;
            sfxSource.PlayOneShot(clip, GameSettings.Current.InterfaceVolume * ViewClock.EnvironmentSfxScale);
        }
    }
}
