using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic illustrated open-book HUD for <see cref="ICommandBookAbility"/>:
    ///   - renders Kishibe Rohan's illustrated hardcover sketchbook (<c>Hud/rohan_command_book_bg</c>)
    ///     with hand-inked manuscript typography directly on the curved parchment pages;
    ///   - supports 3 rule slots per hand (Slots I &amp; II composed manually, Slot III auto-assembled from leftover words),
    ///     manual switching via tabs / queue / keys 1-3 (or RMB on D in combat), and sequential auto-advance on D;
    ///   - opens via D (empty draft, or casting D on ground / self) and closes cleanly on ESC / D / backdrop;
    ///   - displays a dramatic manga-page reveal banner to all players when a hidden inscribed rule triggers.
    /// </summary>
    public sealed class CommandBookPanel
    {
        public readonly struct WordEntry
        {
            public readonly byte Id;
            public readonly string ShortTitle;
            public readonly string Detail;
            public readonly string Consequence;
            public readonly string Badge;

            public WordEntry(byte id, string shortTitle, string detail, string consequence = null, string badge = null)
            {
                Id = id;
                ShortTitle = shortTitle;
                Detail = detail;
                Consequence = consequence;
                Badge = badge;
            }
        }

        // Scaled layout matching 1600x980 rohan_command_book_bg.png at 0.68x (1088 x 666)
        const float BookW = 1088f;
        const float BookH = 666f;
        const float LeftPageX = 112f;
        const float RightPageX = 526f;
        const float PageTopY = 76f;
        const float PageW = 360f;
        const float PageH = 490f;

        // Keep the draft and wire format for optional tiers, but only expose two choices.
        const bool PowerChoiceEnabled = false;
        const float DefaultEnemyDuration = 10f;
        const float DefaultAllyDuration = 6f;
        const float DefaultArmGraceSeconds = 1.5f;
        const byte DefaultPowerId = 3;

        static readonly string[] RowNumerals = { "I.", "II.", "III." };
        static readonly string[] SlotRoman = { "I", "II", "III" };

        // Authentic ink-on-parchment palette
        static readonly Color InkBlack = new Color(0.095f, 0.085f, 0.070f, 0.96f);
        static readonly Color InkSepia = new Color(0.32f, 0.28f, 0.22f, 0.88f);
        static readonly Color InkFaded = new Color(0.48f, 0.43f, 0.36f, 0.62f);
        static readonly Color InkHairline = new Color(0.24f, 0.20f, 0.14f, 0.20f);
        static readonly Color EmeraldInk = HudTheme.Hex(0x0E693D);
        static readonly Color EmeraldDeep = HudTheme.Hex(0x0B4B2B);
        static readonly Color CrimsonInk = HudTheme.Hex(0x9E2030);
        static readonly Color GoldInk = HudTheme.Hex(0x8E5E0E);
        static readonly Color GoldBright = HudTheme.Hex(0xD8AE48);
        static readonly Color WashHover = new Color(0.14f, 0.42f, 0.24f, 0.075f);
        static readonly Color WashCondSel = new Color(0.08f, 0.50f, 0.28f, 0.135f);
        static readonly Color WashEffSel = new Color(0.68f, 0.14f, 0.20f, 0.115f);
        static readonly Color WashPowSel = new Color(0.76f, 0.54f, 0.12f, 0.165f);
        static readonly Color WashGoldSpecial = new Color(0.86f, 0.65f, 0.18f, 0.11f);
        static readonly Color WashReserved = new Color(0.24f, 0.20f, 0.14f, 0.055f);
        static readonly Color RevealPaper = HudTheme.Hex(0xF5EEDB);

        static FontAsset cachedSerifFont;
        static bool serifTried;

        readonly GameNet net;
        readonly VisualElement hudRoot;

        VisualElement modalOverlay, bookStage;
        Label bookTitleLabel, handStampLabel, effChapterTitleLabel, rightTitleLabel;
        VisualElement effChapterHeader;

        readonly VisualElement[] condRows = new VisualElement[3];
        readonly VisualElement[] condCrossOuts = new VisualElement[3];
        readonly VisualElement[] condIcons = new VisualElement[3];
        readonly Label[] condNums = new Label[3];
        readonly Label[] condTitles = new Label[3];
        readonly Label[] condDetails = new Label[3];
        readonly Label[] condSeals = new Label[3];

        readonly VisualElement[] effRows = new VisualElement[3];
        readonly VisualElement[] effCrossOuts = new VisualElement[3];
        readonly VisualElement[] effIcons = new VisualElement[3];
        readonly Label[] effNums = new Label[3];
        readonly Label[] effTitles = new Label[3];
        readonly Label[] effDetails = new Label[3];
        readonly Label[] effSeals = new Label[3];

        readonly VisualElement[] powRows = new VisualElement[3];
        readonly VisualElement[] powCrossOuts = new VisualElement[3];
        readonly Label[] powTitles = new Label[3];
        readonly Label[] powSeals = new Label[3];

        // 3 rule slot tabs + 3-line queue on right page
        readonly VisualElement[] slotTabs = new VisualElement[3];
        readonly Label[] slotTabTitles = new Label[3];
        readonly Label[] slotTabSubs = new Label[3];

        readonly VisualElement[] queueRows = new VisualElement[3];
        readonly Label[] queueArrows = new Label[3];
        readonly Label[] queueTexts = new Label[3];

        Label previewCondLabel, previewEffLabel, previewPowerLine, previewSlotCaption, timingLabel, timingSubtitleLabel;
        Button confirmBtn, clearSlotBtn;

        VisualElement revealRoot, revealCard, revealPortraitFrame;
        Image revealPortraitImage;
        Label revealHeader, revealRuleText;
        float revealSlide;
        int shownRevealSeq = -1;

        float openAnim;
        int openedOnFrame = -1;
        int closedByEscapeFrame = -1;
        int editingSlot;
        int selCondSlot = -1, selEffSlot = -1, selPowSlot = -1;
        bool hasState;
        CommandBookViewState lastState;
        ICommandBookAbility lastBook;
        Unit lastOwner;
        Simulation lastWorld;
        int lastModalSignature = int.MinValue;
        int lastHandKey = int.MinValue;

        public bool IsOpen { get; private set; }
        public bool CanCloseByKeyNow => IsOpen && openedOnFrame != Time.frameCount;
        internal static Simulation LastActiveWorld { get; private set; }

        public CommandBookPanel(VisualElement root, GameNet net)
        {
            this.net = net;
            hudRoot = root?.Q("hud-root") ?? root;

            BuildRevealBanner();
            BuildModalOverlay();

            if (hudRoot != null)
            {
                var lobbyEl = hudRoot.Q("lobby");
                var menuEl = hudRoot.Q("menu");
                int hudIdx = lobbyEl != null ? hudRoot.IndexOf(lobbyEl) : (menuEl != null ? hudRoot.IndexOf(menuEl) : -1);
                if (hudIdx >= 0) hudRoot.Insert(hudIdx, revealRoot);
                else hudRoot.Add(revealRoot);

                int modalIdx = menuEl != null ? hudRoot.IndexOf(menuEl) : -1;
                if (modalIdx >= 0) hudRoot.Insert(modalIdx, modalOverlay);
                else hudRoot.Add(modalOverlay);
            }
        }

        static FontAsset SerifFont()
        {
            if (cachedSerifFont != null || serifTried) return cachedSerifFont;
            serifTried = true;
            cachedSerifFont = Resources.Load<FontAsset>("Hud/Fonts/PhilosopherBoldSDF");
            return cachedSerifFont;
        }

        static void ApplySerif(VisualElement el)
        {
            var f = SerifFont();
            if (f != null) el.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
        }

        public static WordEntry GetCondition(byte id) => GetCondition(id, ally: false);

        public static WordEntry GetCondition(byte id, bool ally) => ally
            ? id switch
            {
                1 => new WordEntry(id, "На волоске",
                    "Если здоровье союзника упадёт ниже 40% или он 0,8 с будет стоять спиной к врагу в пределах 700"),
                2 => new WordEntry(id, "В гущу боя",
                    "Если союзник сблизится с видимым вражеским героем на 325 или ближе"),
                3 => new WordEntry(id, "Козырь в рукаве",
                    "Если союзник применит активный предмет (свинья дополнительно лечит на 2,5 × ИНТ)"),
                4 => new WordEntry(id, "Под ударом",
                    "Если союзник получит вражеский контроль или 300 и более урона от врагов"),
                5 => new WordEntry(id, "Плечом к плечу",
                    "Если союзник окажется в пределах 380 от Рохана или Стенда (задержка проверки 0,4 с)"),
                6 => new WordEntry(id, "Взгляд дуэлянта",
                    "Если союзник будет 1 с подряд смотреть на видимого вражеского героя в пределах 650"),
                _ => new WordEntry(0, "—", ""),
            }
            : id switch
            {
                1 => new WordEntry(id, "Покажет спину",
                    "Если цель в пределах 600 будет повёрнута спиной к врагу дольше 1 с"),
                2 => new WordEntry(id, "Отдалится от Рохана",
                    "Если цель войдёт в радиус 700 от Рохана, а затем отойдёт дальше 800"),
                3 => new WordEntry(id, "Применит свинью",
                    "Если цель применит любой вид свиньи"),
                4 => new WordEntry(id, "Защита / контратака",
                    "Если цель применит защитную способность, контратаку или защитный предмет"),
                5 => new WordEntry(id, "Подойдёт к союзнику",
                    "Если цель окажется ближе 500 к союзному герою"),
                6 => new WordEntry(id, "Задержит взгляд",
                    "Если цель в пределах 600 будет смотреть на Рохана или его Стенд дольше 1,5 с подряд"),
                _ => new WordEntry(0, "—", ""),
            };

        public static WordEntry GetEffect(byte id) => GetEffect(id, ally: false);

        public static WordEntry GetEffect(byte id, bool ally) => ally
            ? id switch
            {
                1 => new WordEntry(id, "Сюжетная броня",
                    "Сильное очищение, барьер 4,5 × ИНТ на 6 с и отталкивание врагов в радиусе 250",
                    "союзник получит сильное очищение, барьер 4,5 × ИНТ и оттолкнёт врагов в радиусе 250", "БРН"),
                2 => new WordEntry(id, "Протагонист",
                    "+15 ко всем характеристикам на 6 с и +1 LVL к следующему боевому умению или рывку",
                    "союзник получит +15 ко всем характеристикам и +1 LVL к следующему боевому умению или рывку", "+1"),
                3 => new WordEntry(id, "Монтаж",
                    "Перезарядка ускорена в 1,6× и +40 к скорости передвижения на 6 с",
                    "перезарядка способностей союзника ускорится в 1,6×, а скорость передвижения вырастет на +40", "×1,6"),
                4 => new WordEntry(id, "Второе дыхание",
                    "Лечение на 4 × ИНТ и 30% вампиризма от урона по героям на 6 с",
                    "союзник восстановит 4 × ИНТ здоровья и получит 30% вампиризма от урона по героям", "ОЗ"),
                5 => new WordEntry(id, "Авторская неприкосновенность",
                    "Предохранитель на 4 с на обидчика или ближайшего врага в 700, иначе щит LVL 2 на 6 с",
                    "на обидчика или ближайшего врага в радиусе 700 наложится Предохранитель на 4 с, иначе союзник получит щит LVL 2", "ЗАЩ"),
                6 => new WordEntry(id, "За кадром",
                    "Невидимость 2,5 с, бегущий двойник, +25% скорости и защита от замедлений на 6 с",
                    "союзник станет невидимым на 2,5 с с бегущим двойником и получит +25% скорости и защиту от замедлений", "НЕВ"),
                7 => new WordEntry(id, "Всеведущий сценарий",
                    "Аура истинного зрения 750 и +15% урона по видимым врагам на 6 с",
                    "союзник получит ауру истинного зрения радиусом 750 и +15% к урону по видимым врагам", "ЗРН"),
                _ => new WordEntry(0, "—", "", "—"),
            }
            : (PerceptionEffect)id switch
            {
                PerceptionEffect.Cursors => new WordEntry(id, "Четыре курсора", "Курсор смещается, рядом движутся три копии",
                    "курсор цели переместится в случайную точку экрана и за ним последуют три ложных курсора", "×4"),
                PerceptionEffect.Health => new WordEntry(id, "Ложное здоровье", "Полосы здоровья случайные, миникарта скрыта",
                    "цель увидит случайные значения на всех полосах здоровья и потеряет миникарту", "ОЗ"),
                PerceptionEffect.FriendlyFire => new WordEntry(id, "Огонь по своим", "Способности и комбо задевают даже союзников",
                    "способности цели, включая комбо, начнут задевать и её союзников", "G"),
                PerceptionEffect.Inventory => new WordEntry(id, "Кавардак", "Предметы перемешаны, значки скрыты, количество случайное",
                    "предметы в инвентаре перемешаются, их значки исчезнут, а число зарядов станет случайным", "?"),
                PerceptionEffect.Doubles => new WordEntry(id, "Двойники", "Двойник каждого персонажа повторяет его действия",
                    "цель увидит рядом с каждым персонажем иллюзию, повторяющую все его действия", "×2"),
                PerceptionEffect.Cooldowns => new WordEntry(id, "Сбитые часы", "Таймеры способностей показывают случайное время",
                    "цель увидит случайное время перезарядки каждой способности от нуля до её максимума", "КД"),
                PerceptionEffect.Circles => new WordEntry(id, "Цветные пятна", "Круги вместо героев, Мастеров и Стендов",
                    "вместо героев, Мастеров и Стендов цель увидит круги случайных цветов", "ЦВ"),
                PerceptionEffect.Sounds => new WordEntry(id, "Ложная тревога", "Ложные звуки боя, часть настоящих пропадает",
                    "цель будет слышать ложные звуки комбо (G), предметов Чёрного рынка и реплик T и R, а часть настоящих звуков пропадёт", "ЗВ"),
                _ => new WordEntry(0, "—", "", "—"),
            };

        public static string FormatPowerSummary(ICommandBookAbility book, byte powerId, Unit owner = null) =>
            FormatPowerSummary(book, powerId, book != null && book.TargetsAllies(owner), owner);

        public static string FormatPowerSummary(ICommandBookAbility book, byte powerId, bool ally, Unit owner = null) =>
            book != null ? DescriptionBlocks.Sec(book.GetPowerDuration(powerId, owner))
            : !PowerChoiceEnabled ? DescriptionBlocks.Sec(ally ? DefaultAllyDuration : DefaultEnemyDuration)
            : "—";

        public static string FormatFullRuleLine(ICommandBookAbility book, byte condId, byte effId, byte powId, Unit owner = null) =>
            FormatFullRuleLine(book, condId, effId, powId, book != null && book.TargetsAllies(owner), owner);

        public static string FormatFullRuleLine(ICommandBookAbility book, byte condId, byte effId, byte powId, bool ally, Unit owner = null) =>
            $"{GetCondition(condId, ally).Detail}, то {GetEffect(effId, ally).Consequence} ({FormatPowerSummary(book, powId, ally, owner)})";

        public void Toggle(Simulation world, Unit commandHero)
        {
            if (IsOpen)
            {
                Close();
                return;
            }
            if (!TryFindCommandBook(world, commandHero, out var book, out var state)) return;
            lastWorld = world;
            lastOwner = commandHero;
            lastBook = book;
            lastState = state;
            hasState = true;
            lastHandKey = ComputeHandKey(state);
            editingSlot = PickInitialEditingSlot(state);
            SyncSelectionForEditingSlot(state);
            RefreshModal(force: true);
            IsOpen = true;
            openedOnFrame = Time.frameCount;
            openAnim = 0f;
            ApplyOpenAnim(0f);
            HudChrome.SetDisplay(modalOverlay, true);
            modalOverlay.Focus();
            GameAudioManager.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            openAnim = 0f;
            modalOverlay?.Blur();
            HudChrome.SetDisplay(modalOverlay, false);
        }

        public bool ConsumeEscape()
        {
            if (IsOpen)
            {
                if (openedOnFrame == Time.frameCount) return true;
                closedByEscapeFrame = Time.frameCount;
                GameAudioManager.PlayUiClick();
                Close();
                return true;
            }
            return closedByEscapeFrame == Time.frameCount;
        }

        public void Update(Simulation world, Unit ownHero, Unit commandHero, bool suppressHud)
        {
            lastWorld = world;
            LastActiveWorld = world;
            if (world == null || suppressHud)
            {
                Close();
                SnapHideReveal();
                return;
            }

            bool ownerHasBook = TryFindCommandBook(world, commandHero, out var book, out var state);
            hasState = ownerHasBook;
            lastOwner = ownerHasBook ? commandHero : null;
            lastBook = ownerHasBook ? book : null;
            if (ownerHasBook)
            {
                int handKey = ComputeHandKey(state);
                bool handChanged = handKey != lastHandKey;
                lastState = state;
                if (handChanged)
                {
                    lastHandKey = handKey;
                    if (IsOpen)
                    {
                        editingSlot = PickInitialEditingSlot(state);
                        SyncSelectionForEditingSlot(state);
                    }
                }
            }

            if (!ownerHasBook && IsOpen)
                Close();

            if (IsOpen && ownerHasBook)
            {
                RefreshModal(force: false);
                if (openAnim < 1f)
                {
                    float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
                    openAnim = Mathf.MoveTowards(openAnim, 1f, dt * 8.0f);
                    ApplyOpenAnim(openAnim);
                }
            }

            UpdateRevealBanner(world, ownHero);
        }

        void ApplyOpenAnim(float t)
        {
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            float sc = Mathf.Lerp(0.94f, 1f, eased);
            bookStage.style.scale = new Scale(new Vector2(sc, sc));
            bookStage.style.opacity = Mathf.Clamp01(eased * 1.15f);
        }

        static int ComputeHandKey(in CommandBookViewState s) =>
            HashCode.Combine(s.Cond0, s.Cond1, s.Cond2, s.Eff0, s.Eff1, s.Eff2, s.Pow0, s.Pow1)
            ^ (s.Pow2 << 24)
            ^ (s.TargetsAllies ? 0x40000000 : 0);

        static int PickInitialEditingSlot(in CommandBookViewState s)
        {
            if (s.Slot0.IsEmpty) return 0;
            if (s.Slot1.IsEmpty) return 1;
            if (s.ActiveSlot >= 0 && s.ActiveSlot < 3 && s.GetSlot(s.ActiveSlot).IsReady) return s.ActiveSlot;
            for (int i = 0; i < 3; i++)
                if (s.GetSlot(i).IsReady) return i;
            return 0;
        }

        void SelectEditingTab(int slotIdx, bool activateIfReady)
        {
            if (!hasState || slotIdx < 0 || slotIdx > 2) return;
            editingSlot = slotIdx;
            SyncSelectionForEditingSlot(lastState);
            if (activateIfReady && lastState.GetSlot(slotIdx).IsReady && lastState.ActiveSlot != slotIdx)
                net?.RequestSelectCommandBookSlot(slotIdx);
            GameAudioManager.PlayUiClick();
            RefreshModal(force: true);
        }

        void SyncSelectionForEditingSlot(in CommandBookViewState s)
        {
            var slot = s.GetSlot(editingSlot);
            if (slot.IsReady)
            {
                selCondSlot = slot.CondSlot;
                selEffSlot = slot.EffSlot;
                selPowSlot = slot.PowSlot;
            }
            else if (editingSlot <= 1 && slot.IsEmpty)
            {
                selCondSlot = FirstAvailableWordForManualSlot(s, 0, editingSlot);
                selEffSlot = FirstAvailableWordForManualSlot(s, 1, editingSlot);
                selPowSlot = PowerChoiceEnabled ? FirstAvailableWordForManualSlot(s, 2, editingSlot) : selCondSlot;
            }
            else
            {
                selCondSlot = selEffSlot = selPowSlot = -1;
            }
        }

        static int FirstAvailableWordForManualSlot(in CommandBookViewState s, int category, int manualSlot)
        {
            int otherManual = 1 - manualSlot;
            var other = s.GetSlot(otherManual);
            sbyte otherWord = other.IsReady
                ? (category == 0 ? other.CondSlot : (category == 1 ? other.EffSlot : other.PowSlot))
                : (sbyte)-1;
            byte usedMask = category == 0 ? s.UsedCondMask : (category == 1 ? s.UsedEffMask : s.UsedPowMask);
            for (int i = 0; i < 3; i++)
            {
                if ((usedMask & (1 << i)) != 0) continue;
                if (i == otherWord) continue;
                return i;
            }
            return -1;
        }

        bool IsWordValidForEditingSlot(in CommandBookViewState s, int category, int wordSlot)
        {
            if (wordSlot < 0 || wordSlot >= 3 || editingSlot > 1) return false;
            var cur = s.GetSlot(editingSlot);
            if (cur.IsSpent) return false;
            byte usedMask = category == 0 ? s.UsedCondMask : (category == 1 ? s.UsedEffMask : s.UsedPowMask);
            if ((usedMask & (1 << wordSlot)) != 0) return false;
            int otherManual = 1 - editingSlot;
            var other = s.GetSlot(otherManual);
            if (other.IsReady)
            {
                sbyte otherWord = category == 0 ? other.CondSlot : (category == 1 ? other.EffSlot : other.PowSlot);
                if (otherWord == wordSlot) return false;
            }
            return true;
        }

        void RefreshModal(bool force)
        {
            if (!hasState) return;
            var s = lastState;

            var curSlot = s.GetSlot(editingSlot);
            bool canEditWords = editingSlot <= 1 && !curSlot.IsSpent;
            if (canEditWords)
            {
                if (!IsWordValidForEditingSlot(s, 0, selCondSlot)) selCondSlot = FirstAvailableWordForManualSlot(s, 0, editingSlot);
                if (!IsWordValidForEditingSlot(s, 1, selEffSlot)) selEffSlot = FirstAvailableWordForManualSlot(s, 1, editingSlot);
                // In fixed-duration mode the wire format still carries one unique power slot per rule.
                if (!PowerChoiceEnabled) selPowSlot = selCondSlot;
                else if (!IsWordValidForEditingSlot(s, 2, selPowSlot)) selPowSlot = FirstAvailableWordForManualSlot(s, 2, editingSlot);
            }
            else if (curSlot.IsReady)
            {
                selCondSlot = curSlot.CondSlot;
                selEffSlot = curSlot.EffSlot;
                selPowSlot = curSlot.PowSlot;
            }
            else
            {
                selCondSlot = selEffSlot = selPowSlot = -1;
            }

            int sig = HashCode.Combine(
                HashCode.Combine(s.Cond0, s.Cond1, s.Cond2, s.Eff0, s.Eff1, s.Eff2, s.Pow0, s.Pow1),
                HashCode.Combine(s.Pow2, s.UsedCondMask, s.UsedEffMask, s.UsedPowMask, s.ActiveSlot, editingSlot, selCondSlot, selEffSlot),
                HashCode.Combine(selPowSlot, (byte)s.Slot0.Status, (byte)s.Slot1.Status, (byte)s.Slot2.Status, s.Slot0.CondSlot, s.Slot1.CondSlot, s.Slot2.CondSlot, lastOwner?.TalentMask ?? 0),
                HashCode.Combine(s.Slot0.EffSlot, s.Slot1.EffSlot, s.Slot2.EffSlot, s.Slot0.PowSlot, s.Slot1.PowSlot, s.Slot2.PowSlot, s.TargetsAllies));
            if (!force && sig == lastModalSignature) return;
            lastModalSignature = sig;

            bool ally = s.TargetsAllies;
            Color effAccent = ally ? GoldInk : CrimsonInk;
            Color effWash = ally ? WashPowSel : WashEffSel;

            if (bookTitleLabel != null)
                bookTitleLabel.text = ally ? "КНИГА БЛАГОСЛОВЕНИЙ" : "HEAVEN'S DOOR";
            if (rightTitleLabel != null)
                rightTitleLabel.text = ally ? "ПРАВИЛА НА СОЮЗНИКА" : "СЛОТЫ ПРАВИЛ";
            if (effChapterTitleLabel != null)
            {
                effChapterTitleLabel.text = ally ? "II.  Благословение" : "II.  Эффект";
                effChapterTitleLabel.style.color = effAccent;
            }
            if (effChapterHeader != null)
                effChapterHeader.style.borderBottomColor = new Color(effAccent.r, effAccent.g, effAccent.b, 0.36f);

            if (timingLabel != null)
            {
                float dur = lastBook != null
                    ? lastBook.GetPowerDuration(DefaultPowerId, lastOwner)
                    : (ally ? DefaultAllyDuration : DefaultEnemyDuration);
                timingLabel.text = ally
                    ? $"Срабатывание сразу  ·  Благословение на {DescriptionBlocks.Sec(dur)}"
                    : $"Проверка через {DescriptionBlocks.Sec(DefaultArmGraceSeconds)}  ·  Эффект на {DescriptionBlocks.Sec(dur)}";
            }
            if (timingSubtitleLabel != null)
            {
                timingSubtitleLabel.text = ally
                    ? "При выполнении условия союзник мгновенно получает благословение."
                    : "При нарушении Рохан вырывает страницу и наносит урон.";
            }

            handStampLabel.text = $"ГОТОВО: {s.ReadySlotCount} / {s.RemainingCommands}";

            // Refresh left-page words with reserved-slot badges
            for (int i = 0; i < 3; i++)
            {
                byte cid = s.GetCondId(i);
                var c = GetCondition(cid, ally);
                bool used = s.IsCondUsed(i);
                int reservedBy = used ? -1 : FindReservedManualSlot(s, 0, i, editingSlot);
                bool sel = !used && reservedBy < 0 && i == selCondSlot;
                ApplyInkRowVisual(condRows[i], condCrossOuts[i], condIcons[i], condNums[i], condTitles[i], condDetails[i], condSeals[i],
                    CommandBookArt.GetConditionIcon(cid), c.ShortTitle, c.Detail, used, reservedBy, sel, canEditWords, EmeraldInk, WashCondSel);

                byte eid = s.GetEffId(i);
                var ef = GetEffect(eid, ally);
                bool eUsed = s.IsEffUsed(i);
                int eReservedBy = eUsed ? -1 : FindReservedManualSlot(s, 1, i, editingSlot);
                bool eSel = !eUsed && eReservedBy < 0 && i == selEffSlot;
                ApplyInkRowVisual(effRows[i], effCrossOuts[i], effIcons[i], effNums[i], effTitles[i], effDetails[i], effSeals[i],
                    CommandBookArt.GetEffectIcon(eid, ally), ef.ShortTitle, ef.Detail, eUsed, eReservedBy, eSel, canEditWords, effAccent, effWash);

                if (!PowerChoiceEnabled) continue;
                byte pid = s.GetPowId(i);
                bool pUsed = s.IsPowUsed(i);
                int pReservedBy = pUsed ? -1 : FindReservedManualSlot(s, 2, i, editingSlot);
                bool pSel = !pUsed && pReservedBy < 0 && i == selPowSlot;
                bool masterpiece = pid == 4;
                ApplyPowerRowVisual(powRows[i], powCrossOuts[i], powTitles[i], powSeals[i],
                    FormatPowerSummary(lastBook, pid, lastOwner), pUsed, pReservedBy, pSel, canEditWords, masterpiece);
            }

            // Refresh 3 slot tabs on right page
            for (int idx = 0; idx < 3; idx++)
            {
                var sl = s.GetSlot(idx);
                bool isViewing = idx == editingSlot;
                bool isActive = sl.IsReady && idx == s.ActiveSlot;

                string title = idx == 2 ? "СЛОТ III" : $"СЛОТ {SlotRoman[idx]}";
                string sub = sl.IsSpent ? "потрачен"
                    : sl.IsReady ? (isActive ? "▶ активен" : (sl.IsAuto ? "авто" : "готово"))
                    : (idx == 2 ? "авто" : "пусто");

                slotTabTitles[idx].text = title;
                slotTabSubs[idx].text = sub;

                Color accent = sl.IsSpent ? CrimsonInk : (isActive ? EmeraldInk : (idx == 2 && sl.IsReady ? GoldInk : InkSepia));
                slotTabTitles[idx].style.color = isViewing ? InkBlack : accent;
                slotTabSubs[idx].style.color = accent;
                slotTabs[idx].style.backgroundColor = isViewing
                    ? (isActive ? WashCondSel : new Color(0.24f, 0.20f, 0.14f, 0.10f))
                    : Color.clear;
                slotTabs[idx].style.borderBottomWidth = isViewing ? 2.5f : 1f;
                slotTabs[idx].style.borderBottomColor = isViewing ? (isActive ? EmeraldInk : InkBlack) : InkHairline;
                slotTabs[idx].style.opacity = sl.IsSpent ? 0.52f : 1f;
            }

            // Refresh live inscription preview for editingSlot
            bool hasFullSelection = selCondSlot >= 0 && selEffSlot >= 0 && selPowSlot >= 0;
            bool matchesSaved = curSlot.IsReady
                && selCondSlot == curSlot.CondSlot
                && selEffSlot == curSlot.EffSlot
                && selPowSlot == curSlot.PowSlot;

            if (curSlot.IsSpent)
            {
                previewSlotCaption.text = $"СЛОТ {SlotRoman[editingSlot]} — УЖЕ ПРИМЕНЁН";
                previewCondLabel.text = ally ? "Эта страница уже вписана в союзника." : "Эта страница уже вписана в цель.";
                previewEffLabel.text = "Переключитесь на другой слот выше.";
                previewPowerLine.text = "";
            }
            else if (editingSlot == 2 && !curSlot.IsReady)
            {
                previewSlotCaption.text = "СЛОТ III — СОБИРАЕТСЯ АВТОМАТИЧЕСКИ";
                previewCondLabel.text = "Соберите Слоты I и II —";
                previewEffLabel.text = "Слот III автоматически сложится из оставшихся слов.";
                previewPowerLine.text = "";
            }
            else if (hasFullSelection)
            {
                byte cid = s.GetCondId(selCondSlot);
                byte eid = s.GetEffId(selEffSlot);
                byte pid = s.GetPowId(selPowSlot);
                var c = GetCondition(cid, ally);
                string autoSuffix = curSlot.IsAuto ? " · АВТО" : "";
                string activeSuffix = curSlot.IsReady && editingSlot == s.ActiveSlot ? " · СЛЕДУЮЩИЙ D" : "";
                previewSlotCaption.text = $"СЛОТ {SlotRoman[editingSlot]}{autoSuffix}{activeSuffix}";
                previewCondLabel.text = $"«{c.Detail},";
                previewEffLabel.text = $"то {GetEffect(eid, ally).Consequence}».";
                previewPowerLine.text = $"— {FormatPowerSummary(lastBook, pid, lastOwner)} —";
                previewPowerLine.style.color = !ally && pid == 4 ? GoldInk : InkSepia;
            }
            else
            {
                previewSlotCaption.text = $"СЛОТ {SlotRoman[editingSlot]}";
                previewCondLabel.text = "Выберите слова на левой странице...";
                previewEffLabel.text = "";
                previewPowerLine.text = "";
            }

            string readyCloseText = ally
                ? "ГОТОВО · ЗАКРЫТЬ [D НА СОЮЗНИКА]"
                : "ГОТОВО · ЗАКРЫТЬ [D НА ВРАГА]";

            // Primary action button state
            if (curSlot.IsSpent)
            {
                confirmBtn.SetEnabled(false);
                confirmBtn.style.opacity = 0.40f;
                confirmBtn.text = "СЛОТ УЖЕ ПРИМЕНЁН";
            }
            else if (editingSlot == 2)
            {
                bool ready3 = curSlot.IsReady;
                confirmBtn.SetEnabled(ready3);
                confirmBtn.style.opacity = ready3 ? 1f : 0.42f;
                confirmBtn.text = !ready3
                    ? "СНАЧАЛА СОБЕРИТЕ СЛОТЫ I И II"
                    : editingSlot == s.ActiveSlot
                        ? readyCloseText
                        : "ПРИМЕНИТЬ СЛОТ III СЛЕДУЮЩИМ";
            }
            else if (matchesSaved)
            {
                confirmBtn.SetEnabled(true);
                confirmBtn.style.opacity = 1f;
                confirmBtn.text = editingSlot == s.ActiveSlot
                    ? readyCloseText
                    : $"СДЕЛАТЬ СЛОТ {SlotRoman[editingSlot]} АКТИВНЫМ";
            }
            else
            {
                confirmBtn.SetEnabled(hasFullSelection);
                confirmBtn.style.opacity = hasFullSelection ? 1f : 0.42f;
                int otherManual = 1 - editingSlot;
                bool willAutoBuildThird = !s.GetSlot(otherManual).IsEmpty;
                confirmBtn.text = willAutoBuildThird
                    ? $"ЗАПИСАТЬ СЛОТ {SlotRoman[editingSlot]}  (+ АВТО III)"
                    : $"ЗАПИСАТЬ СЛОТ {SlotRoman[editingSlot]}  →  СЛОТ {SlotRoman[otherManual]}";
            }

            HudChrome.SetDisplay(clearSlotBtn, editingSlot <= 1 && curSlot.IsReady);

            // Refresh compact 3-slot queue overview
            for (int idx = 0; idx < 3; idx++)
            {
                var sl = s.GetSlot(idx);
                bool isActive = sl.IsReady && idx == s.ActiveSlot;
                bool isViewing = idx == editingSlot;
                queueArrows[idx].text = isActive ? "▶" : (sl.IsSpent ? "✕" : $"{SlotRoman[idx]}.");
                queueArrows[idx].style.color = isActive ? EmeraldInk : (sl.IsSpent ? CrimsonInk : InkFaded);

                if (sl.IsReady)
                {
                    string cTitle = GetCondition(s.GetCondId(sl.CondSlot), ally).ShortTitle;
                    string eTitle = GetEffect(s.GetEffId(sl.EffSlot), ally).ShortTitle;
                    string pShort = FormatPowerSummary(lastBook, s.GetPowId(sl.PowSlot), lastOwner);
                    string autoMark = sl.IsAuto ? " [авто]" : "";
                    queueTexts[idx].text = $"{cTitle} → {eTitle} ({pShort}){autoMark}";
                    queueTexts[idx].style.color = isActive ? EmeraldDeep : InkBlack;
                }
                else if (sl.IsSpent)
                {
                    queueTexts[idx].text = "использовано";
                    queueTexts[idx].style.color = InkFaded;
                }
                else
                {
                    queueTexts[idx].text = idx == 2 ? "соберётся автоматически после I и II" : "не собрано";
                    queueTexts[idx].style.color = InkFaded;
                }

                queueRows[idx].style.backgroundColor = isActive
                    ? WashCondSel
                    : (isViewing ? new Color(0.24f, 0.20f, 0.14f, 0.06f) : Color.clear);
                queueRows[idx].style.borderLeftWidth = isActive ? 2.5f : 0f;
                queueRows[idx].style.borderLeftColor = EmeraldInk;
            }
        }

        static int FindReservedManualSlot(in CommandBookViewState s, int category, int wordSlot, int editingSlot)
        {
            // Only show reservation against the OTHER manual slot when editing Slot 0 or Slot 1.
            if (editingSlot > 1) return -1;
            int other = 1 - editingSlot;
            var sl = s.GetSlot(other);
            if (!sl.IsReady) return -1;
            sbyte assigned = category == 0 ? sl.CondSlot : (category == 1 ? sl.EffSlot : sl.PowSlot);
            return assigned == wordSlot ? other : -1;
        }

        void OnConfirmClicked()
        {
            if (!hasState) return;
            var s = lastState;
            var cur = s.GetSlot(editingSlot);
            if (cur.IsSpent) return;

            GameAudioManager.PlayUiClick();

            if (editingSlot == 2)
            {
                if (!cur.IsReady) return;
                if (s.ActiveSlot != 2)
                    net?.RequestSelectCommandBookSlot(2);
                Close();
                return;
            }

            bool matchesSaved = cur.IsReady
                && selCondSlot == cur.CondSlot
                && selEffSlot == cur.EffSlot
                && selPowSlot == cur.PowSlot;

            if (matchesSaved)
            {
                if (s.ActiveSlot != editingSlot)
                    net?.RequestSelectCommandBookSlot(editingSlot);
                Close();
                return;
            }

            if (selCondSlot < 0 || selEffSlot < 0 || selPowSlot < 0) return;

            int savedSlot = editingSlot;
            int otherManual = 1 - savedSlot;
            bool otherWasEmpty = s.GetSlot(otherManual).IsEmpty;

            net?.RequestPrepareCommandBook(savedSlot, selCondSlot, selEffSlot, selPowSlot);

            // Seamlessly advance to the other empty manual slot so the player can compose both slots in 2 clicks!
            if (otherWasEmpty)
            {
                editingSlot = otherManual;
                // Re-read immediately on local host, or wait for next snapshot on remote client.
                if (lastWorld != null && lastOwner != null && TryFindCommandBook(lastWorld, lastOwner, out _, out var fresh))
                {
                    lastState = fresh;
                    SyncSelectionForEditingSlot(fresh);
                }
                RefreshModal(force: true);
            }
            else
            {
                if (lastWorld != null && lastOwner != null && TryFindCommandBook(lastWorld, lastOwner, out _, out var fresh))
                    lastState = fresh;
                RefreshModal(force: true);
            }
        }

        static void ApplyInkRowVisual(
            VisualElement row, VisualElement crossOut, VisualElement iconEl, Label num, Label title, Label detail, Label seal,
            Texture2D iconTex, string titleText, string detailText, bool used, int reservedBySlot, bool selected, bool canEdit,
            Color accentInk, Color selWash)
        {
            title.text = titleText;
            detail.text = detailText;
            if (iconEl != null)
            {
                iconEl.style.backgroundImage = iconTex != null
                    ? new StyleBackground(iconTex)
                    : new StyleBackground(StyleKeyword.None);
                HudChrome.SetDisplay(iconEl, iconTex != null);
            }
            bool locked = used || reservedBySlot >= 0 || !canEdit;
            row.SetEnabled(!locked);
            Color idleBg = reservedBySlot >= 0 ? WashReserved : Color.clear;
            row.userData = (locked, selected, idleBg);

            row.style.backgroundColor = selected ? selWash : idleBg;
            row.style.borderLeftWidth = selected ? 3f : 0f;
            row.style.borderLeftColor = accentInk;
            row.style.paddingLeft = selected ? 7f : 4f;
            row.style.opacity = used ? 0.46f : (reservedBySlot >= 0 ? 0.62f : 1f);

            num.style.color = used || reservedBySlot >= 0 ? InkFaded : (selected ? accentInk : InkSepia);
            title.style.color = used || reservedBySlot >= 0 ? InkFaded : (selected ? accentInk : InkBlack);
            detail.style.color = used || reservedBySlot >= 0 ? InkFaded : InkSepia;
            HudChrome.SetDisplay(crossOut, used);

            if (used)
            {
                seal.text = "СПИСАНО";
                seal.style.color = CrimsonInk;
                HudChrome.Border(seal, 1f, new Color(0.62f, 0.12f, 0.18f, 0.58f), 2f);
                HudChrome.SetDisplay(seal, true);
            }
            else if (reservedBySlot >= 0)
            {
                seal.text = $"СЛОТ {SlotRoman[reservedBySlot]}";
                seal.style.color = InkSepia;
                HudChrome.Border(seal, 1f, InkHairline, 2f);
                HudChrome.SetDisplay(seal, true);
            }
            else if (selected)
            {
                seal.text = "✓";
                seal.style.color = accentInk;
                HudChrome.Border(seal, 1.4f, accentInk, 2f);
                HudChrome.SetDisplay(seal, true);
            }
            else
            {
                HudChrome.SetDisplay(seal, false);
            }
        }

        static void ApplyPowerRowVisual(
            VisualElement card, VisualElement crossOut, Label title, Label seal,
            string titleText, bool used, int reservedBySlot, bool selected, bool canEdit, bool masterpiece)
        {
            title.text = titleText;
            bool locked = used || reservedBySlot >= 0 || !canEdit;
            card.SetEnabled(!locked);
            Color idleBg = reservedBySlot >= 0 ? WashReserved : (masterpiece && !used ? WashGoldSpecial : Color.clear);
            card.userData = (locked, selected, idleBg);

            card.style.backgroundColor = selected ? WashPowSel : idleBg;
            card.style.borderBottomWidth = selected ? 2.5f : 1f;
            card.style.borderBottomColor = used || reservedBySlot >= 0 ? InkHairline : (selected ? GoldInk : (masterpiece ? GoldBright : InkHairline));
            card.style.borderTopWidth = selected || (masterpiece && !used && reservedBySlot < 0) ? 1f : 0f;
            card.style.borderTopColor = selected ? GoldInk : new Color(0.84f, 0.66f, 0.24f, 0.45f);
            card.style.opacity = used ? 0.46f : (reservedBySlot >= 0 ? 0.62f : 1f);

            title.style.color = used || reservedBySlot >= 0 ? InkFaded : (masterpiece ? GoldInk : InkBlack);
            HudChrome.SetDisplay(crossOut, used);

            if (used)
            {
                seal.text = "✕";
                seal.style.color = CrimsonInk;
                HudChrome.Border(seal, 0f, Color.clear, 0f);
                HudChrome.SetDisplay(seal, true);
            }
            else if (reservedBySlot >= 0)
            {
                seal.text = SlotRoman[reservedBySlot];
                seal.style.color = InkSepia;
                HudChrome.Border(seal, 1f, InkHairline, 2f);
                HudChrome.SetDisplay(seal, true);
            }
            else if (selected)
            {
                seal.text = "✓";
                seal.style.color = GoldInk;
                HudChrome.Border(seal, 1.3f, GoldInk, 2f);
                HudChrome.SetDisplay(seal, true);
            }
            else
            {
                HudChrome.SetDisplay(seal, false);
            }
        }

        void UpdateRevealBanner(Simulation world, Unit ownHero)
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            bool found = TryFindTriggeredReveal(world, ownHero, out var owner, out var book, out var s);
            if (!found)
            {
                if (revealSlide <= 0.005f) { SnapHideReveal(); return; }
                revealSlide = Mathf.MoveTowards(revealSlide, 0f, dt * 6.5f);
                ApplyRevealAnim(revealSlide, 1f);
                if (revealSlide <= 0.005f) SnapHideReveal();
                return;
            }

            HudChrome.SetDisplay(revealRoot, true);
            revealSlide = Mathf.MoveTowards(revealSlide, 1f, dt * 7.5f);

            int key = (owner.Id << 16) ^ s.TriggerSeq;
            if (shownRevealSeq != key)
            {
                shownRevealSeq = key;
                var victim = s.LastTriggeredTargetId >= 0 ? world.GetUnit(s.LastTriggeredTargetId) : null;
                bool allyRule = s.TargetsAllies || (victim != null && victim.Team == owner.Team);
                var vis = victim != null ? HeroVisual.For(victim.Loadout) : null;
                string victimName = vis != null && !string.IsNullOrEmpty(vis.ShortName)
                    ? vis.ShortName
                    : (allyRule ? "Союзник" : "Враг");
                if (revealPortraitImage != null) revealPortraitImage.image = vis?.PortraitTexture;
                HudChrome.SetDisplay(revealPortraitFrame, vis?.PortraitTexture != null);
                revealHeader.text = allyRule
                    ? $"КНИГА БЛАГОСЛОВЕНИЙ — СРАБОТАЛО! ({victimName.ToUpperInvariant()})"
                    : $"HEAVEN'S DOOR — ПРАВИЛО СРАБОТАЛО! ({victimName.ToUpperInvariant()})";
                revealRuleText.text = FormatFullRuleLine(book, s.LastTriggeredCondId, s.LastTriggeredEffId, s.LastTriggeredPowId, allyRule, owner);
            }

            float fade = s.TriggerBannerRemaining < 0.85f ? Mathf.Clamp01(s.TriggerBannerRemaining / 0.85f) : 1f;
            ApplyRevealAnim(revealSlide, fade);
        }

        void ApplyRevealAnim(float slide, float fade)
        {
            float eased = 1f - (1f - slide) * (1f - slide);
            revealCard.style.translate = new Translate(0f, Mathf.Lerp(-22f, 0f, eased));
            revealCard.style.opacity = Mathf.Clamp01(eased * fade);
        }

        void SnapHideReveal()
        {
            revealSlide = 0f;
            shownRevealSeq = -1;
            HudChrome.SetDisplay(revealRoot, false);
        }

        static bool TryFindCommandBook(Simulation world, Unit unit, out ICommandBookAbility book, out CommandBookViewState state)
        {
            if (world != null && unit != null)
            {
                var abilities = unit.Abilities;
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i] is ICommandBookAbility cb && cb.TryGetCommandBookState(world, unit, out state))
                    {
                        book = cb;
                        return true;
                    }
                }
            }
            book = null;
            state = default;
            return false;
        }

        static bool TryFindTriggeredReveal(Simulation world, Unit ownHero, out Unit bestOwner, out ICommandBookAbility bestBook, out CommandBookViewState bestState)
        {
            bestOwner = null;
            bestBook = null;
            bestState = default;
            float bestRem = 0f;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                var abilities = u.Abilities;
                for (int a = 0; a < abilities.Count; a++)
                {
                    if (abilities[a] is ICommandBookAbility cb
                        && cb.TryGetCommandBookState(world, u, out var s)
                        && s.TriggerBannerRemaining > bestRem
                        && s.LastTriggeredCondId > 0 && s.LastTriggeredEffId > 0)
                    {
                        if (!CanSeeTriggeredReveal(world, ownHero, u, s.LastTriggeredTargetId))
                            continue;
                        bestRem = s.TriggerBannerRemaining;
                        bestOwner = u;
                        bestBook = cb;
                        bestState = s;
                    }
                }
            }
            return bestOwner != null;
        }

        static bool CanSeeTriggeredReveal(Simulation world, Unit ownHero, Unit owner, int targetId)
        {
            if (ownHero == null) return true;
            if (ownHero.Team == owner.Team) return true;
            if (targetId < 0) return false;
            if (targetId == ownHero.Id) return true;
            var victim = world.GetUnit(targetId);
            return victim != null && (victim.Team == ownHero.Team || world.IsVisibleTo(victim, ownHero));
        }

        void BuildRevealBanner()
        {
            revealRoot = new VisualElement { name = "command-book-reveal", pickingMode = PickingMode.Ignore };
            revealRoot.style.position = Position.Absolute;
            revealRoot.style.left = 0f;
            revealRoot.style.right = 0f;
            revealRoot.style.top = 90f;
            revealRoot.style.alignItems = Align.Center;
            revealRoot.style.display = DisplayStyle.None;

            revealCard = new VisualElement { pickingMode = PickingMode.Ignore };
            revealCard.style.width = 492f;
            revealCard.style.backgroundColor = RevealPaper;
            revealCard.style.borderTopWidth = 2.5f;
            revealCard.style.borderBottomWidth = 2.5f;
            revealCard.style.borderLeftWidth = 6f;
            revealCard.style.borderRightWidth = 2f;
            revealCard.style.borderTopColor = GoldBright;
            revealCard.style.borderBottomColor = InkBlack;
            revealCard.style.borderLeftColor = EmeraldInk;
            revealCard.style.borderRightColor = InkBlack;
            revealCard.style.borderTopRightRadius = revealCard.style.borderBottomRightRadius = 5f;
            HudChrome.Pad(revealCard, 9f, 14f);

            var row = HudChrome.Row();
            row.style.alignItems = Align.Center;

            revealPortraitFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            revealPortraitFrame.style.width = 46f;
            revealPortraitFrame.style.height = 46f;
            revealPortraitFrame.style.marginRight = 10f;
            revealPortraitFrame.style.flexShrink = 0f;
            revealPortraitFrame.style.overflow = Overflow.Hidden;
            HudChrome.Border(revealPortraitFrame, 2f, InkBlack, 3f);
            revealPortraitImage = new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            revealPortraitImage.style.width = revealPortraitImage.style.height = Length.Percent(100f);
            revealPortraitFrame.Add(revealPortraitImage);
            row.Add(revealPortraitFrame);

            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.flexGrow = col.style.flexShrink = 1f;
            revealHeader = HudChrome.AddLabel(col, "", 11f, EmeraldDeep, bold: true, spacing: 0.7f);
            ApplySerif(revealHeader);
            revealHeader.pickingMode = PickingMode.Ignore;
            revealRuleText = HudChrome.AddLabel(col, "", 12.5f, InkBlack, bold: true);
            ApplySerif(revealRuleText);
            revealRuleText.pickingMode = PickingMode.Ignore;
            revealRuleText.style.whiteSpace = WhiteSpace.Normal;
            revealRuleText.style.marginTop = 2f;
            row.Add(col);

            revealCard.Add(row);
            revealRoot.Add(revealCard);
        }

        void BuildModalOverlay()
        {
            modalOverlay = new VisualElement
            {
                name = "command-book-overlay",
                pickingMode = PickingMode.Position,
                focusable = true,
            };
            modalOverlay.AddToClassList("overlay");
            modalOverlay.style.position = Position.Absolute;
            modalOverlay.style.left = modalOverlay.style.right = modalOverlay.style.top = modalOverlay.style.bottom = 0f;
            modalOverlay.style.alignItems = Align.Center;
            modalOverlay.style.justifyContent = Justify.Center;
            modalOverlay.style.backgroundColor = new Color(0.015f, 0.025f, 0.020f, 0.62f);
            modalOverlay.style.display = DisplayStyle.None;
            modalOverlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && e.target == modalOverlay)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    Close();
                }
            });
            modalOverlay.RegisterCallback<KeyDownEvent>(e =>
            {
                if (!IsOpen) return;
                if (e.keyCode == KeyCode.Escape)
                {
                    e.StopPropagation();
                    ConsumeEscape();
                }
                else if (e.keyCode == KeyCode.Alpha1) { e.StopPropagation(); SelectEditingTab(0, activateIfReady: true); }
                else if (e.keyCode == KeyCode.Alpha2) { e.StopPropagation(); SelectEditingTab(1, activateIfReady: true); }
                else if (e.keyCode == KeyCode.Alpha3) { e.StopPropagation(); SelectEditingTab(2, activateIfReady: true); }
            });
            modalOverlay.RegisterCallback<NavigationCancelEvent>(e =>
            {
                if (IsOpen)
                {
                    e.StopPropagation();
                    ConsumeEscape();
                }
            });

            bookStage = new VisualElement { name = "command-book-stage", pickingMode = PickingMode.Position };
            bookStage.style.width = BookW;
            bookStage.style.height = BookH;
            bookStage.style.marginLeft = 58f;
            bookStage.style.backgroundColor = Color.clear;

            var bgTex = CommandBookArt.GetOpenBookTexture();
            if (bgTex != null)
            {
                bookStage.style.backgroundImage = new StyleBackground(bgTex);
                bookStage.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
            else
            {
                bookStage.style.backgroundColor = RevealPaper;
            }

            bookStage.Add(BuildLeftPage());
            bookStage.Add(BuildRightPage());
            modalOverlay.Add(bookStage);
        }

        VisualElement BuildLeftPage()
        {
            var page = new VisualElement { name = "command-book-left-page", pickingMode = PickingMode.Position };
            page.style.position = Position.Absolute;
            page.style.left = LeftPageX;
            page.style.top = PageTopY;
            page.style.width = PageW;
            page.style.height = PageH;
            page.style.justifyContent = Justify.SpaceBetween;

            var body = new VisualElement { pickingMode = PickingMode.Ignore };

            var titleRow = HudChrome.Row();
            titleRow.style.justifyContent = Justify.SpaceBetween;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.marginBottom = 3f;
            bookTitleLabel = HudChrome.AddLabel(titleRow, "HEAVEN'S DOOR", 16f, InkBlack, bold: true, spacing: 1.8f);
            ApplySerif(bookTitleLabel);

            handStampLabel = new Label("ГОТОВО: 0 / 3") { pickingMode = PickingMode.Ignore };
            ApplySerif(handStampLabel);
            handStampLabel.style.fontSize = 10f;
            handStampLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            handStampLabel.style.letterSpacing = 0.6f;
            handStampLabel.style.color = CrimsonInk;
            HudChrome.Pad(handStampLabel, 1f, 6f);
            HudChrome.Border(handStampLabel, 1.3f, CrimsonInk, 2f);
            titleRow.Add(handStampLabel);
            body.Add(titleRow);

            var topDiv = new VisualElement { pickingMode = PickingMode.Ignore };
            topDiv.style.height = 8f;
            topDiv.style.marginBottom = 6f;
            topDiv.generateVisualContent += CommandBookArt.DrawInkDivider;
            body.Add(topDiv);

            body.Add(MakeChapterHeading("I.  Условие", "если...", EmeraldInk));
            for (int i = 0; i < 3; i++)
            {
                int wordIdx = i;
                condRows[i] = BuildInkWordRow(RowNumerals[i], out condCrossOuts[i], out condIcons[i], out condNums[i], out condTitles[i], out condDetails[i], out condSeals[i], () =>
                {
                    if (!hasState || !IsWordValidForEditingSlot(lastState, 0, wordIdx)) return;
                    selCondSlot = wordIdx;
                    GameAudioManager.PlayUiClick();
                    RefreshModal(force: true);
                });
                body.Add(condRows[i]);
            }

            effChapterHeader = MakeChapterHeading("II.  Эффект", "то...", CrimsonInk, out effChapterTitleLabel);
            effChapterHeader.style.marginTop = 10f;
            body.Add(effChapterHeader);
            for (int i = 0; i < 3; i++)
            {
                int wordIdx = i;
                effRows[i] = BuildInkWordRow(RowNumerals[i], out effCrossOuts[i], out effIcons[i], out effNums[i], out effTitles[i], out effDetails[i], out effSeals[i], () =>
                {
                    if (!hasState || !IsWordValidForEditingSlot(lastState, 1, wordIdx)) return;
                    selEffSlot = wordIdx;
                    GameAudioManager.PlayUiClick();
                    RefreshModal(force: true);
                });
                body.Add(effRows[i]);
            }

            if (PowerChoiceEnabled)
                AddPowerPicker(body);
            else
            {
                timingLabel = HudChrome.AddLabel(body,
                    $"Проверка через {DescriptionBlocks.Sec(DefaultArmGraceSeconds)}  ·  Эффект на {DescriptionBlocks.Sec(DefaultEnemyDuration)}",
                    11f, GoldInk, center: true, bold: true);
                ApplySerif(timingLabel);
                timingLabel.style.marginTop = 13f;
                timingSubtitleLabel = HudChrome.AddLabel(body, "При нарушении Рохан вырывает страницу и наносит урон.",
                    10f, InkSepia, center: true);
            }
            page.Add(body);

            var pageNum = HudChrome.AddLabel(page, "— 14 —", 9.5f, InkFaded, center: true, spacing: 1.8f);
            ApplySerif(pageNum);
            return page;
        }

        void AddPowerPicker(VisualElement body)
        {
            var powHead = MakeChapterHeading("III.  Длительность", "в секундах", GoldInk);
            powHead.style.marginTop = 10f;
            body.Add(powHead);

            var powStrip = HudChrome.Row();
            powStrip.style.justifyContent = Justify.SpaceBetween;
            for (int i = 0; i < 3; i++)
            {
                int wordIdx = i;
                powRows[i] = BuildPowerInkCell(out powCrossOuts[i], out powTitles[i], out powSeals[i], () =>
                {
                    if (!hasState || !IsWordValidForEditingSlot(lastState, 2, wordIdx)) return;
                    selPowSlot = wordIdx;
                    GameAudioManager.PlayUiClick();
                    RefreshModal(force: true);
                });
                if (i < 2) powRows[i].style.marginRight = 6f;
                powStrip.Add(powRows[i]);
            }
            body.Add(powStrip);
        }

        VisualElement BuildRightPage()
        {
            var page = new VisualElement { name = "command-book-right-page", pickingMode = PickingMode.Position };
            page.style.position = Position.Absolute;
            page.style.left = RightPageX;
            page.style.top = PageTopY;
            page.style.width = PageW;
            page.style.height = PageH;
            page.style.justifyContent = Justify.SpaceBetween;

            var topGroup = new VisualElement { pickingMode = PickingMode.Ignore };

            // Header + close button
            var headRow = HudChrome.Row();
            headRow.style.justifyContent = Justify.SpaceBetween;
            headRow.style.alignItems = Align.Center;
            headRow.style.marginBottom = 3f;

            rightTitleLabel = HudChrome.AddLabel(headRow, "СЛОТЫ ПРАВИЛ", 14.5f, InkBlack, bold: true, spacing: 1.4f);
            ApplySerif(rightTitleLabel);

            var closeBtn = new Button(() => { GameAudioManager.PlayUiClick(); Close(); }) { text = "✕" };
            closeBtn.style.width = 24f;
            closeBtn.style.height = 22f;
            closeBtn.style.fontSize = 12f;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = InkSepia;
            closeBtn.style.backgroundColor = Color.clear;
            HudChrome.Border(closeBtn, 1f, InkHairline, 2f);
            closeBtn.RegisterCallback<PointerEnterEvent>(_ => { closeBtn.style.color = CrimsonInk; HudChrome.BorderColor(closeBtn, CrimsonInk); });
            closeBtn.RegisterCallback<PointerLeaveEvent>(_ => { closeBtn.style.color = InkSepia; HudChrome.BorderColor(closeBtn, InkHairline); });
            headRow.Add(closeBtn);
            topGroup.Add(headRow);

            // 3 Slot Tabs (I, II, III auto)
            var tabsRow = HudChrome.Row();
            tabsRow.style.justifyContent = Justify.SpaceBetween;
            tabsRow.style.marginBottom = 8f;
            for (int idx = 0; idx < 3; idx++)
            {
                int slotIdx = idx;
                var tab = new VisualElement { pickingMode = PickingMode.Position };
                tab.style.flexGrow = 1f;
                tab.style.flexBasis = 0f;
                tab.style.alignItems = Align.Center;
                HudChrome.Pad(tab, 4f, 4f);
                if (idx < 2) tab.style.marginRight = 5f;
                tab.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button == 0) { e.StopPropagation(); SelectEditingTab(slotIdx, activateIfReady: true); }
                });
                var tTitle = HudChrome.AddLabel(tab, "", 10.5f, InkBlack, bold: true, center: true, spacing: 0.8f);
                ApplySerif(tTitle);
                tTitle.pickingMode = PickingMode.Ignore;
                var tSub = HudChrome.AddLabel(tab, "", 8.8f, InkSepia, center: true);
                tSub.pickingMode = PickingMode.Ignore;
                slotTabs[idx] = tab;
                slotTabTitles[idx] = tTitle;
                slotTabSubs[idx] = tSub;
                tabsRow.Add(tab);
            }
            topGroup.Add(tabsRow);

            // Calligraphic rule inscription framed by ink corner brackets
            var scriptArea = new VisualElement { pickingMode = PickingMode.Ignore };
            scriptArea.style.minHeight = 148f;
            scriptArea.style.justifyContent = Justify.SpaceBetween;
            scriptArea.style.backgroundColor = new Color(1f, 0.99f, 0.95f, 0.24f);
            HudChrome.Pad(scriptArea, 11f, 14f);
            scriptArea.generateVisualContent += CommandBookArt.DrawInscriptionCorners;

            var scriptLines = new VisualElement { pickingMode = PickingMode.Ignore };
            previewSlotCaption = HudChrome.AddLabel(scriptLines, "СЛОТ I", 9f, GoldInk, bold: true, spacing: 1.0f);
            ApplySerif(previewSlotCaption);
            previewSlotCaption.style.marginBottom = 5f;

            previewCondLabel = HudChrome.AddLabel(scriptLines, "", 13.5f, InkBlack, bold: true);
            ApplySerif(previewCondLabel);
            previewCondLabel.style.whiteSpace = WhiteSpace.Normal;
            previewCondLabel.style.marginBottom = 7f;

            previewEffLabel = HudChrome.AddLabel(scriptLines, "", 13.5f, EmeraldDeep, bold: true);
            ApplySerif(previewEffLabel);
            previewEffLabel.style.whiteSpace = WhiteSpace.Normal;
            scriptArea.Add(scriptLines);

            previewPowerLine = HudChrome.AddLabel(scriptArea, "", 10f, InkSepia, center: true, bold: true, spacing: 0.4f);
            ApplySerif(previewPowerLine);
            previewPowerLine.style.marginTop = 8f;
            topGroup.Add(scriptArea);

            // Primary action button + optional clear link
            confirmBtn = new Button(OnConfirmClicked)
            {
                name = "command-book-confirm-btn",
                text = "ЗАПИСАТЬ СЛОТ I",
            };
            ApplySerif(confirmBtn);
            confirmBtn.style.marginTop = 10f;
            confirmBtn.style.height = 36f;
            confirmBtn.style.fontSize = 11.2f;
            confirmBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            confirmBtn.style.letterSpacing = 0.8f;
            confirmBtn.style.color = RevealPaper;
            confirmBtn.style.backgroundColor = EmeraldDeep;
            HudChrome.Border(confirmBtn, 1.6f, GoldBright, 3f);
            confirmBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (confirmBtn.enabledSelf) confirmBtn.style.backgroundColor = EmeraldInk;
            });
            confirmBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                confirmBtn.style.backgroundColor = EmeraldDeep;
            });
            topGroup.Add(confirmBtn);

            clearSlotBtn = new Button(() =>
            {
                if (editingSlot > 1) return;
                GameAudioManager.PlayUiClick();
                net?.RequestPrepareCommandBook(editingSlot, -1, -1, -1);
                if (lastWorld != null && lastOwner != null && TryFindCommandBook(lastWorld, lastOwner, out _, out var fresh))
                {
                    lastState = fresh;
                    SyncSelectionForEditingSlot(fresh);
                }
                RefreshModal(force: true);
            })
            {
                name = "command-book-clear-btn",
                text = "очистить слот",
            };
            ApplySerif(clearSlotBtn);
            clearSlotBtn.style.marginTop = 4f;
            clearSlotBtn.style.height = 21f;
            clearSlotBtn.style.fontSize = 9.5f;
            clearSlotBtn.style.color = CrimsonInk;
            clearSlotBtn.style.backgroundColor = Color.clear;
            HudChrome.Border(clearSlotBtn, 1f, new Color(0.62f, 0.14f, 0.20f, 0.34f), 2f);
            clearSlotBtn.style.display = DisplayStyle.None;
            topGroup.Add(clearSlotBtn);

            page.Add(topGroup);

            // Bottom section: compact 3-rule queue overview + footnote
            var bottomGroup = new VisualElement { pickingMode = PickingMode.Ignore };

            var qHead = HudChrome.AddLabel(bottomGroup, "ОЧЕРЕДЬ ПРИМЕНЕНИЯ (ALT+D / ПКМ ПО D — ПЕРЕКЛЮЧИТЬ)", 8.4f, InkSepia, bold: true, spacing: 0.4f);
            ApplySerif(qHead);
            qHead.style.marginBottom = 3f;

            for (int idx = 0; idx < 3; idx++)
            {
                int slotIdx = idx;
                var qRow = new VisualElement { pickingMode = PickingMode.Position };
                qRow.style.flexDirection = FlexDirection.Row;
                qRow.style.alignItems = Align.Center;
                qRow.style.paddingTop = qRow.style.paddingBottom = 3f;
                qRow.style.paddingLeft = 5f;
                qRow.style.paddingRight = 4f;
                qRow.style.borderBottomWidth = 1f;
                qRow.style.borderBottomColor = InkHairline;
                qRow.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button == 0) { e.StopPropagation(); SelectEditingTab(slotIdx, activateIfReady: true); }
                });

                var arrow = HudChrome.AddLabel(qRow, "", 10f, EmeraldInk, bold: true);
                ApplySerif(arrow);
                arrow.pickingMode = PickingMode.Ignore;
                arrow.style.width = 20f;
                arrow.style.flexShrink = 0f;

                var txt = HudChrome.AddLabel(qRow, "", 9.8f, InkBlack);
                txt.pickingMode = PickingMode.Ignore;
                txt.style.flexGrow = txt.style.flexShrink = 1f;
                txt.style.whiteSpace = WhiteSpace.Normal;

                queueRows[idx] = qRow;
                queueArrows[idx] = arrow;
                queueTexts[idx] = txt;
                bottomGroup.Add(qRow);
            }

            var footnote = HudChrome.AddLabel(bottomGroup,
                "КД на цель: 3 с  ·  клавиши 1-3 — слот  ·  ESC — закрыть",
                9.2f, InkFaded, center: true);
            footnote.style.marginTop = 6f;

            var pageNum = HudChrome.AddLabel(bottomGroup, "— 15 —", 9.5f, InkFaded, center: true, spacing: 1.8f);
            ApplySerif(pageNum);
            pageNum.style.marginTop = 2f;
            page.Add(bottomGroup);

            return page;
        }

        static VisualElement MakeChapterHeading(string title, string sub, Color inkCol) =>
            MakeChapterHeading(title, sub, inkCol, out _);

        static VisualElement MakeChapterHeading(string title, string sub, Color inkCol, out Label titleLabel)
        {
            var row = HudChrome.Row();
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.FlexEnd;
            row.style.marginBottom = 3f;
            row.style.paddingBottom = 2f;
            row.style.borderBottomWidth = 1.2f;
            row.style.borderBottomColor = new Color(inkCol.r, inkCol.g, inkCol.b, 0.36f);

            titleLabel = HudChrome.AddLabel(row, title, 11.5f, inkCol, bold: true, spacing: 0.9f);
            ApplySerif(titleLabel);
            HudChrome.AddLabel(row, sub, 9.5f, InkFaded);
            return row;
        }

        static VisualElement BuildInkWordRow(string numeral, out VisualElement crossOut, out VisualElement iconEl, out Label numLbl, out Label title, out Label detail, out Label seal, Action onClick)
        {
            var row = new VisualElement { pickingMode = PickingMode.Position };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingTop = 4f;
            row.style.paddingBottom = 4f;
            row.style.paddingLeft = 4f;
            row.style.paddingRight = 6f;
            row.style.borderBottomWidth = 1f;
            row.style.borderBottomColor = InkHairline;
            row.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0) { e.StopPropagation(); onClick?.Invoke(); }
            });
            AttachRowHover(row);

            numLbl = HudChrome.AddLabel(row, numeral, 10.5f, InkSepia, bold: true);
            ApplySerif(numLbl);
            numLbl.pickingMode = PickingMode.Ignore;
            numLbl.style.width = 20f;
            numLbl.style.flexShrink = 0f;

            iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
            iconEl.style.width = 24f;
            iconEl.style.height = 24f;
            iconEl.style.marginRight = 6f;
            iconEl.style.flexShrink = 0f;
            row.Add(iconEl);

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexGrow = textCol.style.flexShrink = 1f;
            title = HudChrome.AddLabel(textCol, "", 12f, InkBlack, bold: true);
            ApplySerif(title);
            title.pickingMode = PickingMode.Ignore;
            detail = HudChrome.AddLabel(textCol, "", 9.5f, InkSepia);
            detail.pickingMode = PickingMode.Ignore;
            detail.style.whiteSpace = WhiteSpace.Normal;
            row.Add(textCol);

            seal = new Label("") { pickingMode = PickingMode.Ignore };
            ApplySerif(seal);
            seal.style.fontSize = 9.2f;
            seal.style.unityFontStyleAndWeight = FontStyle.Bold;
            seal.style.marginLeft = 6f;
            seal.style.flexShrink = 0f;
            HudChrome.Pad(seal, 1f, 5f);
            seal.style.display = DisplayStyle.None;
            row.Add(seal);

            crossOut = new VisualElement { pickingMode = PickingMode.Ignore };
            crossOut.style.position = Position.Absolute;
            crossOut.style.left = crossOut.style.right = crossOut.style.top = crossOut.style.bottom = 0f;
            crossOut.style.display = DisplayStyle.None;
            crossOut.generateVisualContent += CommandBookArt.DrawUsedCrossOut;
            row.Add(crossOut);
            return row;
        }

        static VisualElement BuildPowerInkCell(out VisualElement crossOut, out Label title, out Label seal, Action onClick)
        {
            var cell = new VisualElement { pickingMode = PickingMode.Position };
            cell.style.flexGrow = 1f;
            cell.style.flexBasis = 0f;
            HudChrome.Pad(cell, 5f, 6f);
            cell.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0) { e.StopPropagation(); onClick?.Invoke(); }
            });
            AttachRowHover(cell);

            var top = HudChrome.Row();
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.Center;
            title = HudChrome.AddLabel(top, "", 14f, InkBlack, bold: true);
            ApplySerif(title);
            title.pickingMode = PickingMode.Ignore;

            seal = new Label("") { pickingMode = PickingMode.Ignore };
            ApplySerif(seal);
            seal.style.fontSize = 8.8f;
            seal.style.unityFontStyleAndWeight = FontStyle.Bold;
            HudChrome.Pad(seal, 0f, 3f);
            seal.style.display = DisplayStyle.None;
            top.Add(seal);
            cell.Add(top);

            crossOut = new VisualElement { pickingMode = PickingMode.Ignore };
            crossOut.style.position = Position.Absolute;
            crossOut.style.left = crossOut.style.right = crossOut.style.top = crossOut.style.bottom = 0f;
            crossOut.style.display = DisplayStyle.None;
            crossOut.generateVisualContent += CommandBookArt.DrawUsedCrossOut;
            cell.Add(crossOut);
            return cell;
        }

        static void AttachRowHover(VisualElement el)
        {
            el.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (el.userData is ValueTuple<bool, bool, Color> st && !st.Item1 && !st.Item2)
                    el.style.backgroundColor = WashHover;
            });
            el.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (el.userData is ValueTuple<bool, bool, Color> st && !st.Item1 && !st.Item2)
                    el.style.backgroundColor = st.Item3;
            });
        }
    }
}
