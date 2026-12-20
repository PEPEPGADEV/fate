using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic HUD panel for <see cref="IRoundRuleAbility"/>:
    /// provides the round-start rule &amp; activation-time picker modal and the animated top-right
    /// peeking-face banner showing the active prohibition, team-private countdown, and violation alert.
    /// </summary>
    public sealed class StrictRulesPanel : IHudModal
    {
        readonly struct RuleOption
        {
            public readonly int Id;
            public readonly string Title, Description;
            public RuleOption(int id, string title, string description) { Id = id; Title = title; Description = description; }
        }

        enum BannerMode : byte { None = 0, Waiting = 1, Active = 2, Violated = 3 }

        const int MinActivationSeconds = 10, MaxActivationSeconds = 90, DefaultActivationSeconds = 10;
        const string DefaultModalSubtitle = "Выберите запрет на этот раунд и момент его активации";
        const string NextRoundModalSubtitle = "Вы мертвы — выберите запрет на следующий раунд и момент его активации";
        const string ConfirmCurrentText = "УТВЕРДИТЬ ПРАВИЛО";
        const string ConfirmNextRoundText = "НАЗНАЧИТЬ НА СЛЕД. РАУНД";
        const float DefaultSafeTop = 46f, TopClearanceGap = 8f, TopRightMargin = 16f, MinBannerButtonOffset = 78f;
        const float CompactFaceW = 84f, CompactFaceH = 26f, ExpandedFaceW = 108f, ExpandedFaceH = 52f;
        const float ViolatedFaceW = 104f, ViolatedFaceH = 74f;
        const float CompactPlacardW = 296f, ExpandedPlacardW = 336f;

        static readonly RuleOption[] Rules =
        {
            new RuleOption(1, "Никакой внешней помощи", "Запрещено применять Мастера и Командные Печати."),
            new RuleOption(2, "Не выделываться", "Запрещено применять Комбо (G)."),
            new RuleOption(3, "Никакой выпивки", "Запрещено применять Пиво и Пиво «Тетерів»."),
            new RuleOption(4, "Не прохлаждаться", "Запрещено стоять на месте более 3 с (время в оглушении не считается)."),
            new RuleOption(5, "Харам", "Запрещено применять все варианты свиней."),
            new RuleOption(6, "Папу не трожь", "Запрещено наносить Рикардо более 500 урона за время действия правила (учитывается отдельно для каждого)."),
            new RuleOption(7, "Терпи", "Запрещено применять способности контратаки."),
        };

        static readonly int[] TimePresets = { 10, 15, 20, 25, 30, 45, 60, 75 };

        static readonly Color PurpleBorder = HudTheme.Hex(0xB855FF), PurpleBright = HudTheme.Hex(0xE0A8FF), PurpleAccent = HudTheme.Hex(0xC84DFF);
        static readonly Color PurpleDeep = new Color(0.055f, 0.027f, 0.094f, 0.94f);
        static readonly Color ModalTop = HudTheme.Hex(0x180E28), ModalBottom = HudTheme.Hex(0x0A0614);
        static readonly Color GoldTrim = HudTheme.Hex(0xF2C65E), GoldSoft = HudTheme.Hex(0xFFE49C);
        static readonly Color ViolationCrimson = HudTheme.Hex(0xFF3B66), ViolationFill = new Color(0.18f, 0.03f, 0.09f, 0.96f);
        static readonly Color CardIdleBg = new Color(0.11f, 0.06f, 0.19f, 0.78f), CardIdleBorder = new Color(0.55f, 0.28f, 0.80f, 0.44f);
        static readonly Color CardSelBg = new Color(0.32f, 0.11f, 0.54f, 0.86f), CardSelBorder = HudTheme.Hex(0xD282FF);
        static readonly Color ChipIdleBg = new Color(0.12f, 0.07f, 0.21f, 0.88f), ChipSelBg = new Color(0.42f, 0.16f, 0.68f, 0.96f);

        readonly GameNet net;
        readonly Texture2D faceTexture, violatedFaceTexture;
        readonly VisualElement hudRoot, sessionBar;

        VisualElement pickerBtnWrap, modalOverlay;
        Button pickerBtn;
        bool pickerBtnVisible;
        float shownBannerTop = float.NaN, shownPickerBtnTop = float.NaN;
        string shownPickerBtnText;
        bool shownPickerBtnForNext;
        int shownPickerBtnRule = int.MinValue, shownPickerBtnSec = int.MinValue;

        readonly VisualElement[] ruleCards = new VisualElement[Rules.Length];
        readonly Label[] ruleTitleLabels = new Label[Rules.Length];
        readonly VisualElement[] ruleRadioDots = new VisualElement[Rules.Length];
        readonly Button[] presetButtons = new Button[TimePresets.Length];
        Label timeLabel, modalSubtitle;
        Button confirmBtn;
        string shownModalSubtitle, shownConfirmBtnText;
        bool shownModalForNextRound;
        int shownModalSubtitleSec = int.MinValue;

        VisualElement bannerRoot, bannerStack, faceFrame, goldTrimBar, placard, bannerBadge, violatorIconFrame, progressTrack, progressFill;
        Image faceImage, violatorIconImage;
        Label bannerHeader, bannerBadgeLabel, bannerDesc;

        int selectedRule = 1, selectedSeconds = DefaultActivationSeconds, activeMinSeconds = MinActivationSeconds;
        int lastAutoOpenRound = -1, lastAutoOpenMatchSeq = -1, lastAutoOpenOwnerId = -1;
        RoundRuleViewState lastPickerState;

        BannerMode shownMode = BannerMode.None;
        int shownRuleId = -1, shownWaitSec = -1, shownActivationSec = -1, shownActiveTenths = -1, shownViolatorKind = -1, shownViolatorUnitId = -1;
        string shownViolatorLoadout;
        bool shownIsFriendly, shownInBuyPhase;
        float shownProgressFrac = -1f;

        float slideProgress, expandProgress, pulseTime;
        float appliedTranslateY = float.NaN, appliedOpacity = float.NaN;
        float appliedFaceW = float.NaN, appliedFaceH = float.NaN, appliedFaceTop = float.NaN, appliedPlacardW = float.NaN;
        Color appliedRimColor = PurpleBorder, appliedProgressFillColor = PurpleAccent;

        public bool IsOpen { get; private set; }

        public StrictRulesPanel(VisualElement root, GameNet net)
        {
            this.net = net;
            faceTexture = HudAssets.LoadTexture("Hud/ricardo_strict_face");
            violatedFaceTexture = HudAssets.LoadTexture("Hud/ricardo_strict_violated");
            hudRoot = root?.Q("hud-root") ?? root;
            sessionBar = root?.Q(className: "session");

            BuildBanner();
            BuildFloatingButton();
            BuildModalOverlay();

            if (hudRoot != null)
            {
                var lobbyEl = hudRoot.Q("lobby");
                var menuEl = hudRoot.Q("menu");
                int bannerIdx = lobbyEl != null ? hudRoot.IndexOf(lobbyEl) : (menuEl != null ? hudRoot.IndexOf(menuEl) : -1);
                if (bannerIdx >= 0) { hudRoot.Insert(bannerIdx, bannerRoot); hudRoot.Insert(bannerIdx + 1, pickerBtnWrap); }
                else { hudRoot.Add(bannerRoot); hudRoot.Add(pickerBtnWrap); }

                int modalIdx = menuEl != null ? hudRoot.IndexOf(menuEl) : -1;
                if (modalIdx >= 0) hudRoot.Insert(modalIdx, modalOverlay);
                else hudRoot.Add(modalOverlay);
            }

            ApplySelectionVisuals();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            HudChrome.SetDisplay(modalOverlay, false);
        }

        public void Update(Simulation world, Unit ownHero, Unit commandHero, bool suppressHud)
        {
            if (world == null || suppressHud)
            {
                Close();
                HideFloatingButton();
                SnapHideBanner();
                return;
            }

            bool hasPicker = TryFindRuleStateOnUnit(world, commandHero, out var pickerState) && pickerState.CanPickNow;
            if (hasPicker) lastPickerState = pickerState;
            bool hasBannerState = TryFindPrimaryBannerState(world, out var bannerState);

            if (hasPicker && pickerState.InBuyPhase && !pickerState.PickingForNextRound)
            {
                int roundNum = world.Rounds != null ? world.Rounds.RoundNumber : 0;
                int matchSeq = world.Rounds != null ? world.Rounds.FreshMatchSeq : 0;
                if (pickerState.SelectedRule == 0
                    && (roundNum != lastAutoOpenRound || matchSeq != lastAutoOpenMatchSeq || pickerState.OwnerUnitId != lastAutoOpenOwnerId))
                {
                    lastAutoOpenRound = roundNum;
                    lastAutoOpenMatchSeq = matchSeq;
                    lastAutoOpenOwnerId = pickerState.OwnerUnitId;
                    OpenModal(pickerState);
                }
            }
            else if (!hasPicker && IsOpen)
            {
                Close();
            }

            if (IsOpen && hasPicker) UpdateModalSubtitle(pickerState);

            float safeTop = ComputeSafeTopAnchor();
            BannerMode targetMode = hasBannerState ? ClassifyBannerMode(bannerState) : BannerMode.None;
            UpdateBanner(world, targetMode, bannerState, ownHero, safeTop);
            bool bannerShown = targetMode != BannerMode.None || slideProgress > 0.005f;
            UpdateFloatingButton(hasPicker && !IsOpen, pickerState, bannerShown, safeTop);
        }

        float ComputeSafeTopAnchor()
        {
            float safeTop = DefaultSafeTop;
            float rootY = hudRoot != null && !float.IsNaN(hudRoot.worldBound.y) ? hudRoot.worldBound.y : 0f;
            safeTop = PushBelow(safeTop, sessionBar, rootY, TopClearanceGap);
            return safeTop;
        }

        static float PushBelow(float safeTop, VisualElement el, float rootY, float gap)
        {
            if (el == null || el.resolvedStyle.display == DisplayStyle.None) return safeTop;
            var bound = el.worldBound;
            if (bound.height > 1f && !float.IsNaN(bound.yMax))
                safeTop = Mathf.Max(safeTop, bound.yMax - rootY + gap);
            return safeTop;
        }

        void SyncBannerTop(float safeTop)
        {
            if (float.IsNaN(shownBannerTop) || Mathf.Abs(safeTop - shownBannerTop) > 0.5f)
            {
                shownBannerTop = safeTop;
                bannerRoot.style.top = safeTop;
            }
        }

        static int ResolveMinSeconds(in RoundRuleViewState state) =>
            Mathf.Clamp(state.MinActivationSeconds > 0 ? state.MinActivationSeconds : MinActivationSeconds,
                MinActivationSeconds, MaxActivationSeconds);

        void OpenModal(in RoundRuleViewState state)
        {
            activeMinSeconds = ResolveMinSeconds(state);
            int existingRule = state.PickingForNextRound ? state.PendingNextRule : state.SelectedRule;
            int existingSec = state.PickingForNextRound ? state.PendingNextActivationSeconds : state.ActivationSeconds;
            if (existingRule >= 1 && existingRule <= Rules.Length) selectedRule = existingRule;
            else if (selectedRule < 1 || selectedRule > Rules.Length) selectedRule = 1;
            selectedSeconds = Mathf.Clamp(existingRule > 0 ? existingSec : selectedSeconds, activeMinSeconds, MaxActivationSeconds);

            ApplySelectionVisuals();
            UpdateModalSubtitle(state);
            IsOpen = true;
            HudChrome.SetDisplay(modalOverlay, true);
        }

        void UpdateModalSubtitle(in RoundRuleViewState state)
        {
            int minSec = ResolveMinSeconds(state);
            if (minSec != activeMinSeconds || selectedSeconds < minSec)
            {
                activeMinSeconds = minSec;
                selectedSeconds = Mathf.Clamp(selectedSeconds, activeMinSeconds, MaxActivationSeconds);
                ApplySelectionVisuals();
            }

            if (modalSubtitle != null)
            {
                int subtitleSec = !state.PickingForNextRound && state.PickWindowRemaining >= 0f
                    ? Mathf.CeilToInt(state.PickWindowRemaining)
                    : -1;
                if (shownModalForNextRound != state.PickingForNextRound || shownModalSubtitleSec != subtitleSec)
                {
                    shownModalForNextRound = state.PickingForNextRound;
                    shownModalSubtitleSec = subtitleSec;
                    string text = state.PickingForNextRound
                        ? NextRoundModalSubtitle
                        : subtitleSec >= 0
                            ? $"{DefaultModalSubtitle} · осталось {subtitleSec} с"
                            : DefaultModalSubtitle;
                    if (!string.Equals(shownModalSubtitle, text, StringComparison.Ordinal))
                    {
                        shownModalSubtitle = text;
                        modalSubtitle.text = text;
                    }
                }
            }

            if (confirmBtn != null)
            {
                string btnText = state.PickingForNextRound ? ConfirmNextRoundText : ConfirmCurrentText;
                if (!string.Equals(shownConfirmBtnText, btnText, StringComparison.Ordinal))
                {
                    shownConfirmBtnText = btnText;
                    confirmBtn.text = btnText;
                }
            }
        }

        void UpdateFloatingButton(bool show, in RoundRuleViewState state, bool bannerShown, float safeTop)
        {
            if (!show) { HideFloatingButton(); return; }
            if (!pickerBtnVisible) { pickerBtnVisible = true; HudChrome.SetDisplay(pickerBtnWrap, true); }

            float bannerH = bannerStack != null ? bannerStack.worldBound.height : 0f;
            if (float.IsNaN(bannerH)) bannerH = 0f;
            float targetTop = bannerShown
                ? safeTop + Mathf.Max(MinBannerButtonOffset, bannerH + TopClearanceGap)
                : safeTop;
            if (float.IsNaN(shownPickerBtnTop) || Mathf.Abs(targetTop - shownPickerBtnTop) > 0.5f)
            {
                shownPickerBtnTop = targetTop;
                pickerBtnWrap.style.top = targetTop;
            }

            int ruleKey = state.PickingForNextRound
                ? state.PendingNextRule
                : (state.SelectedRule > 0 ? 1 : 0);
            int secKey = state.PickingForNextRound
                ? state.PendingNextActivationSeconds
                : (state.PickWindowRemaining >= 0f ? Mathf.CeilToInt(state.PickWindowRemaining) : -1);
            if (shownPickerBtnForNext != state.PickingForNextRound
                || shownPickerBtnRule != ruleKey
                || shownPickerBtnSec != secKey)
            {
                shownPickerBtnForNext = state.PickingForNextRound;
                shownPickerBtnRule = ruleKey;
                shownPickerBtnSec = secKey;
                string text;
                if (state.PickingForNextRound)
                {
                    if (ruleKey >= 1 && ruleKey <= Rules.Length)
                    {
                        var opt = GetRuleOption(ruleKey);
                        text = $"СЛЕД. РАУНД: {opt.Title.ToUpperInvariant()} ({secKey} с)";
                    }
                    else
                    {
                        text = "ПРАВИЛО НА СЛЕД. РАУНД";
                    }
                }
                else
                {
                    string baseText = ruleKey > 0 ? "ИЗМЕНИТЬ ПРАВИЛО СРЕДНЕГО" : "ВЫБРАТЬ ПРАВИЛО СРЕДНЕГО";
                    text = secKey >= 0 ? $"{baseText} ({secKey} с)" : baseText;
                }
                if (!string.Equals(shownPickerBtnText, text, StringComparison.Ordinal))
                {
                    shownPickerBtnText = text;
                    pickerBtn.text = text;
                }
            }
        }

        void HideFloatingButton()
        {
            if (!pickerBtnVisible) return;
            pickerBtnVisible = false;
            HudChrome.SetDisplay(pickerBtnWrap, false);
        }

        static BannerMode ClassifyBannerMode(in RoundRuleViewState s) =>
            s.Violated && s.BannerRemaining > 0f ? BannerMode.Violated
            : s.IsActive ? BannerMode.Active
            : s.SelectedRule > 0 && !s.IsActive && !s.Violated && !s.Expired && s.ActiveRemaining <= 0f ? BannerMode.Waiting
            : BannerMode.None;

        void UpdateBanner(Simulation world, BannerMode mode, in RoundRuleViewState s, Unit ownHero, float safeTop)
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (mode == BannerMode.None)
            {
                if (slideProgress <= 0.005f) { SnapHideBanner(); return; }
                SyncBannerTop(safeTop);
                slideProgress = Mathf.MoveTowards(slideProgress, 0f, dt * 6.5f);
                expandProgress = Mathf.MoveTowards(expandProgress, 0f, dt * 6.5f);
                ApplyBannerAnimation(slideProgress, expandProgress, fadeMult: 1f, mode: shownMode);
                if (slideProgress <= 0.005f) SnapHideBanner();
                return;
            }

            SyncBannerTop(safeTop);
            HudChrome.SetDisplay(bannerRoot, true);
            bool expanded = mode == BannerMode.Active || mode == BannerMode.Violated;
            slideProgress = Mathf.MoveTowards(slideProgress, 1f, dt * (expanded ? 6.0f : 5.0f));
            expandProgress = Mathf.MoveTowards(expandProgress, expanded ? 1f : 0f, dt * 6.5f);
            pulseTime += dt;

            if (mode != shownMode) ApplyBannerModeStyle(mode);
            UpdateBannerContent(world, mode, s, ownHero);

            float fadeMult = mode == BannerMode.Violated && !s.IsActive && s.BannerRemaining < 1.0f ? Mathf.Clamp01(s.BannerRemaining) : 1f;
            ApplyBannerAnimation(slideProgress, expandProgress, fadeMult, mode);
        }

        void ApplyBannerModeStyle(BannerMode mode)
        {
            shownMode = mode;
            shownRuleId = shownWaitSec = shownActivationSec = shownActiveTenths = shownViolatorKind = shownViolatorUnitId = -1;
            shownViolatorLoadout = null;
            shownProgressFrac = -1f;
            HudChrome.SetDisplay(progressTrack, mode == BannerMode.Active);
            if (mode != BannerMode.Violated)
            {
                HudChrome.SetDisplay(violatorIconFrame, false);
                if (violatorIconImage != null) violatorIconImage.image = null;
            }

            bool violated = mode == BannerMode.Violated;
            bool active = mode == BannerMode.Active;
            bool useViolatedArt = violated && violatedFaceTexture != null;
            faceImage.image = useViolatedArt ? violatedFaceTexture : faceTexture;
            faceImage.style.width = useViolatedArt ? ViolatedFaceW : ExpandedFaceW;
            faceImage.style.height = useViolatedArt ? ViolatedFaceH : 64f;
            appliedFaceW = appliedFaceH = appliedFaceTop = float.NaN;
            placard.style.backgroundColor = violated ? ViolationFill : PurpleDeep;
            goldTrimBar.style.backgroundColor = violated ? ViolationCrimson : GoldTrim;
            bannerHeader.style.color = violated ? HudTheme.Hex(0xFFD0DC) : active ? GoldSoft : PurpleBright;
            bannerBadge.style.backgroundColor = violated ? new Color(0.54f, 0.06f, 0.16f, 0.94f)
                : active ? new Color(0.38f, 0.10f, 0.58f, 0.94f)
                : new Color(0.18f, 0.09f, 0.30f, 0.92f);
            HudChrome.BorderColor(bannerBadge, violated ? ViolationCrimson : active ? PurpleBright : new Color(0.72f, 0.38f, 1f, 0.72f));
            bannerBadgeLabel.style.color = violated ? HudTheme.Hex(0xFFE4EA) : active ? HudTheme.Hex(0xFFF6D6) : GoldSoft;
            bannerDesc.style.color = violated ? HudTheme.Hex(0xFFF0F4) : active ? HudTheme.Hex(0xEFE4FF) : HudTheme.Hex(0xDDD0F0);
        }

        void UpdateBannerContent(Simulation world, BannerMode mode, in RoundRuleViewState s, Unit ownHero)
        {
            var rule = GetRuleOption(s.SelectedRule);
            if (mode == BannerMode.Waiting)
            {
                if (shownRuleId != rule.Id)
                {
                    shownRuleId = rule.Id;
                    bannerHeader.text = $"ПРАВИЛО: {rule.Title}";
                    bannerDesc.text = rule.Description;
                }

                bool isFriendly = ownHero != null && ownHero.Team == s.OwnerTeam;
                if (isFriendly && s.InBuyPhase)
                {
                    if (!shownIsFriendly || !shownInBuyPhase || shownActivationSec != s.ActivationSeconds)
                    {
                        shownIsFriendly = true; shownInBuyPhase = true;
                        shownActivationSec = s.ActivationSeconds; shownWaitSec = -1;
                        bannerBadgeLabel.text = $"ПОСЛЕ ЗАКУПА · {s.ActivationSeconds} с";
                    }
                }
                else if (isFriendly)
                {
                    int waitSec = Mathf.Max(0, Mathf.CeilToInt(s.ActivationSeconds - s.RoundElapsed));
                    if (!shownIsFriendly || shownInBuyPhase || shownWaitSec != waitSec)
                    {
                        shownIsFriendly = true; shownInBuyPhase = false; shownWaitSec = waitSec;
                        bannerBadgeLabel.text = $"АКТИВАЦИЯ ЧЕРЕЗ {waitSec} с";
                    }
                }
                else if (shownIsFriendly || shownWaitSec != -2)
                {
                    shownIsFriendly = false; shownWaitSec = -2;
                    bannerBadgeLabel.text = "АКТИВАЦИЯ: СКРЫТО";
                }
            }
            else if (mode == BannerMode.Active)
            {
                if (shownRuleId != rule.Id)
                {
                    shownRuleId = rule.Id;
                    bannerHeader.text = $"ПРАВИЛО АКТИВНО — {rule.Title.ToUpperInvariant()}";
                    bannerDesc.text = rule.Description;
                }

                int tenths = Mathf.Max(0, Mathf.CeilToInt(s.ActiveRemaining * 10f));
                if (shownActiveTenths != tenths)
                {
                    shownActiveTenths = tenths;
                    bannerBadgeLabel.text = $"ОСТАЛОСЬ: {tenths / 10}.{tenths % 10} с";
                }

                float frac = Mathf.Clamp01(s.ActiveRemaining / (s.ActiveDuration > 0.01f ? s.ActiveDuration : 15f));
                if (Mathf.Abs(frac - shownProgressFrac) > 0.0015f)
                {
                    shownProgressFrac = frac;
                    progressFill.style.scale = new Scale(new Vector2(frac, 1f));
                }
            }
            else if (mode == BannerMode.Violated)
            {
                bool stillActive = s.IsActive && s.ActiveRemaining > 0f;
                HudChrome.SetDisplay(progressTrack, stillActive);
                if (stillActive)
                {
                    int tenths = Mathf.Max(0, Mathf.CeilToInt(s.ActiveRemaining * 10f));
                    if (shownActiveTenths != tenths)
                    {
                        shownActiveTenths = tenths;
                        bannerBadgeLabel.text = $"КАРА · {tenths / 10}.{tenths % 10} с";
                    }
                    float frac = Mathf.Clamp01(s.ActiveRemaining / (s.ActiveDuration > 0.01f ? s.ActiveDuration : 15f));
                    if (Mathf.Abs(frac - shownProgressFrac) > 0.0015f)
                    {
                        shownProgressFrac = frac;
                        progressFill.style.scale = new Scale(new Vector2(frac, 1f));
                    }
                }
                else if (shownActiveTenths != -2)
                {
                    shownActiveTenths = -2;
                    bannerBadgeLabel.text = "КАРА СРЕДНЕГО";
                }

                int kind = s.ViolatorIsOwner ? 0 : (s.ViolatorTeam == s.OwnerTeam ? 1 : 2);
                var violator = world != null && s.ViolatorUnitId >= 0 ? world.GetUnit(s.ViolatorUnitId) : null;
                var violatorLoadout = violator?.Loadout;
                if (shownViolatorKind != kind || shownViolatorUnitId != s.ViolatorUnitId
                    || !string.Equals(shownViolatorLoadout, violatorLoadout, StringComparison.Ordinal))
                {
                    shownViolatorKind = kind;
                    shownViolatorUnitId = s.ViolatorUnitId;
                    shownViolatorLoadout = violatorLoadout;
                    var visual = violatorLoadout != null ? HeroVisual.For(violatorLoadout) : null;
                    var portrait = visual?.PortraitTexture;
                    if (violatorIconImage != null) violatorIconImage.image = portrait;
                    HudChrome.SetDisplay(violatorIconFrame, portrait != null);
                    if (violatorIconFrame != null)
                        HudChrome.BorderColor(violatorIconFrame, kind == 2 ? ViolationCrimson : GoldTrim);

                    string heroName = visual != null && !string.IsNullOrEmpty(visual.ShortName) ? visual.ShortName : null;
                    bannerHeader.text = "ПРАВИЛО НАРУШЕНО!";
                    bannerDesc.text = kind == 0
                        ? "Рикардо нарушил собственное правило — заряды Мести сброшены, оглушение 3 с!"
                        : kind == 1
                            ? (heroName != null
                                ? $"{heroName} (союзник) нарушил правило — раскрыт, −15 характеристик и −15% маг. сопротивления!"
                                : "Союзник нарушил правило — раскрыт, −15 характеристик и −15% маг. сопротивления!")
                            : (heroName != null
                                ? $"{heroName} нарушил правило — оглушение 0,5 с, неснимаемая Метка мести, раскрыт, −15 характеристик, −15% маг. сопротивления и перенос через A (до 1000)!"
                                : "Враг нарушил правило — оглушение 0,5 с, неснимаемая Метка мести, раскрыт, −15 характеристик, −15% маг. сопротивления и перенос через A (до 1000)!");
                }
            }
        }

        void ApplyBannerAnimation(float slide, float expand, float fadeMult, BannerMode mode)
        {
            float easedSlide = 1f - (1f - slide) * (1f - slide);
            float easedExpand = expand * expand * (3f - 2f * expand);

            float ty = Mathf.Lerp(-14f, 0f, easedSlide);
            if (float.IsNaN(appliedTranslateY) || Mathf.Abs(ty - appliedTranslateY) > 0.08f)
            { appliedTranslateY = ty; bannerStack.style.translate = new Translate(0f, ty); }

            float alpha = Mathf.Clamp01(easedSlide * fadeMult);
            if (float.IsNaN(appliedOpacity) || Mathf.Abs(alpha - appliedOpacity) > 0.005f)
            { appliedOpacity = alpha; bannerStack.style.opacity = alpha; }

            bool useViolatedArt = mode == BannerMode.Violated && violatedFaceTexture != null;
            float fw = Mathf.Lerp(CompactFaceW, useViolatedArt ? ViolatedFaceW : ExpandedFaceW, easedExpand);
            float fh = Mathf.Lerp(CompactFaceH, useViolatedArt ? ViolatedFaceH : ExpandedFaceH, easedExpand);
            float fTop = useViolatedArt ? 0f : Mathf.Lerp(-13f, -2f, easedExpand);
            float pw = Mathf.Lerp(CompactPlacardW, ExpandedPlacardW, easedExpand);
            if (float.IsNaN(appliedFaceW) || Mathf.Abs(fw - appliedFaceW) > 0.15f) { appliedFaceW = fw; faceFrame.style.width = fw; }
            if (float.IsNaN(appliedFaceH) || Mathf.Abs(fh - appliedFaceH) > 0.15f) { appliedFaceH = fh; faceFrame.style.height = fh; }
            if (float.IsNaN(appliedFaceTop) || Mathf.Abs(fTop - appliedFaceTop) > 0.15f) { appliedFaceTop = fTop; faceImage.style.marginTop = fTop; }
            if (float.IsNaN(appliedPlacardW) || Mathf.Abs(pw - appliedPlacardW) > 0.15f)
            { appliedPlacardW = pw; placard.style.width = pw; goldTrimBar.style.width = pw; }

            Color rim = PurpleBorder;
            if (mode == BannerMode.Active)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(pulseTime * 6.0f);
                rim = Color.Lerp(PurpleBorder, PurpleBright, pulse);
                Color fillCol = Color.Lerp(PurpleAccent, HudTheme.Hex(0xF078FF), pulse);
                if (appliedProgressFillColor != fillCol)
                {
                    appliedProgressFillColor = fillCol;
                    progressFill.style.backgroundColor = fillCol;
                }
            }
            else if (mode == BannerMode.Violated)
            {
                float flash = 0.5f + 0.5f * Mathf.Sin(pulseTime * 14.0f);
                rim = Color.Lerp(ViolationCrimson, PurpleBright, flash * 0.45f);
            }
            if (appliedRimColor != rim)
            {
                appliedRimColor = rim;
                HudChrome.BorderColor(faceFrame, rim);
                HudChrome.BorderColor(placard, rim);
            }
        }

        void SnapHideBanner()
        {
            slideProgress = expandProgress = 0f;
            shownMode = BannerMode.None;
            shownViolatorKind = shownViolatorUnitId = -1;
            shownViolatorLoadout = null;
            appliedTranslateY = appliedOpacity = float.NaN;
            HudChrome.SetDisplay(violatorIconFrame, false);
            HudChrome.SetDisplay(bannerRoot, false);
        }

        static bool TryFindRuleStateOnUnit(Simulation world, Unit unit, out RoundRuleViewState state)
        {
            if (unit != null)
            {
                var abilities = unit.Abilities;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IRoundRuleAbility r && r.TryGetRoundRuleState(world, unit, out state) && state.TalentUnlocked)
                        return true;
            }
            state = default;
            return false;
        }

        static bool TryFindPrimaryBannerState(Simulation world, out RoundRuleViewState best)
        {
            best = default;
            int bestPrio = 0;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                var abilities = u.Abilities;
                for (int a = 0; a < abilities.Count; a++)
                {
                    if (!(abilities[a] is IRoundRuleAbility r) || !r.TryGetRoundRuleState(world, u, out var s) || !s.TalentUnlocked) continue;
                    int prio = s.Violated && s.BannerRemaining > 0f ? 3
                        : s.IsActive ? 2
                        : s.SelectedRule > 0 && !s.Violated && !s.Expired && s.ActiveRemaining <= 0f ? 1 : 0;
                    if (prio > bestPrio) { bestPrio = prio; best = s; }
                }
            }
            return bestPrio > 0;
        }

        static RuleOption GetRuleOption(int ruleId)
        {
            for (int i = 0; i < Rules.Length; i++)
                if (Rules[i].Id == ruleId) return Rules[i];
            return Rules[0];
        }

        void SelectRule(int ruleId) { selectedRule = ruleId; ApplySelectionVisuals(); }

        void SetActivationSeconds(int seconds) { selectedSeconds = Mathf.Clamp(seconds, activeMinSeconds, MaxActivationSeconds); ApplySelectionVisuals(); }

        void ApplySelectionVisuals()
        {
            for (int i = 0; i < Rules.Length; i++)
            {
                bool sel = Rules[i].Id == selectedRule;
                ruleCards[i].style.backgroundColor = sel ? CardSelBg : CardIdleBg;
                HudChrome.BorderColor(ruleCards[i], sel ? CardSelBorder : CardIdleBorder);
                ruleTitleLabels[i].style.color = sel ? GoldSoft : HudTheme.Text;
                ruleRadioDots[i].style.backgroundColor = sel ? PurpleBright : new Color(0.18f, 0.12f, 0.28f, 0.8f);
                HudChrome.BorderColor(ruleRadioDots[i], sel ? GoldTrim : CardIdleBorder);
            }
            if (timeLabel != null)
            {
                timeLabel.text = activeMinSeconds > MinActivationSeconds
                    ? $"Активация (с от начала раунда): {selectedSeconds} с (мин. {activeMinSeconds} с)"
                    : $"Активация (с от начала раунда): {selectedSeconds} с";
            }
            for (int i = 0; i < TimePresets.Length; i++)
            {
                bool allowed = TimePresets[i] >= activeMinSeconds;
                bool active = allowed && TimePresets[i] == selectedSeconds;
                presetButtons[i].SetEnabled(allowed);
                presetButtons[i].style.opacity = allowed ? 1f : 0.35f;
                presetButtons[i].style.backgroundColor = active ? ChipSelBg : ChipIdleBg;
                HudChrome.BorderColor(presetButtons[i], active ? GoldTrim : CardIdleBorder);
                presetButtons[i].style.color = active ? GoldSoft : HudTheme.Steel;
            }
        }

        void BuildBanner()
        {
            bannerRoot = MakeAbsAnchor("strict-rules-banner", top: DefaultSafeTop);
            bannerRoot.style.overflow = Overflow.Hidden;
            bannerRoot.style.paddingBottom = 2f;
            bannerStack = MakeBox(ignorePick: true);
            bannerStack.usageHints |= UsageHints.DynamicColor;
            bannerStack.style.flexDirection = FlexDirection.Column;
            bannerStack.style.alignItems = Align.FlexEnd;

            faceFrame = MakeBox(ignorePick: true);
            faceFrame.usageHints |= UsageHints.DynamicColor;
            faceFrame.style.width = CompactFaceW; faceFrame.style.height = CompactFaceH;
            faceFrame.style.marginTop = 0f; faceFrame.style.marginBottom = -2f;
            faceFrame.style.overflow = Overflow.Hidden;
            faceFrame.style.alignItems = Align.Center; faceFrame.style.justifyContent = Justify.FlexStart;
            faceFrame.style.backgroundColor = new Color(0.05f, 0.02f, 0.09f, 0.98f);
            faceFrame.style.borderTopWidth = faceFrame.style.borderLeftWidth = faceFrame.style.borderRightWidth = 2f;
            faceFrame.style.borderBottomWidth = 0f;
            faceFrame.style.borderTopLeftRadius = faceFrame.style.borderTopRightRadius = 6f;
            HudChrome.BorderColor(faceFrame, PurpleBorder);

            faceImage = new Image { image = faceTexture, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            faceImage.style.width = ExpandedFaceW; faceImage.style.height = 64f;
            faceImage.style.marginTop = -13f; faceImage.style.flexShrink = 0f;
            faceFrame.Add(faceImage);
            bannerStack.Add(faceFrame);

            goldTrimBar = MakeBox(ignorePick: true);
            goldTrimBar.style.width = CompactPlacardW; goldTrimBar.style.height = 2f; goldTrimBar.style.backgroundColor = GoldTrim;
            bannerStack.Add(goldTrimBar);

            placard = MakeBox(ignorePick: true);
            placard.usageHints |= UsageHints.DynamicColor;
            placard.style.width = CompactPlacardW; placard.style.backgroundColor = PurpleDeep;
            HudChrome.Pad(placard, 6f, 12f);
            placard.style.borderLeftWidth = placard.style.borderRightWidth = placard.style.borderBottomWidth = 2f;
            placard.style.borderTopWidth = 0f;
            placard.style.borderBottomLeftRadius = placard.style.borderBottomRightRadius = 6f;
            HudChrome.BorderColor(placard, PurpleBorder);

            var topRow = HudChrome.Row();
            topRow.style.justifyContent = Justify.SpaceBetween;
            bannerHeader = HudChrome.AddLabel(topRow, "", 11.5f, PurpleBright, bold: true, spacing: 0.4f);
            bannerHeader.style.marginRight = 8f; bannerHeader.style.flexShrink = 1f;
            bannerHeader.style.whiteSpace = WhiteSpace.Normal;

            bannerBadge = MakeBox(ignorePick: true);
            HudChrome.Pad(bannerBadge, 2f, 6f); HudChrome.Border(bannerBadge, 1f, PurpleBorder, 3f);
            bannerBadge.style.flexShrink = 0f;
            bannerBadgeLabel = HudChrome.AddLabel(bannerBadge, "", 10f, GoldSoft, bold: true, spacing: 0.4f);
            topRow.Add(bannerBadge);
            placard.Add(topRow);

            var bodyRow = HudChrome.Row();
            bodyRow.style.alignItems = Align.Center;
            bodyRow.style.marginTop = 3f;

            violatorIconFrame = MakeBox(ignorePick: true, name: "strict-rules-violator-icon");
            violatorIconFrame.style.width = 44f;
            violatorIconFrame.style.height = 44f;
            violatorIconFrame.style.marginRight = 9f;
            violatorIconFrame.style.flexShrink = 0f;
            violatorIconFrame.style.overflow = Overflow.Hidden;
            violatorIconFrame.style.backgroundColor = new Color(0.07f, 0.02f, 0.05f, 0.96f);
            HudChrome.Border(violatorIconFrame, 1.5f, ViolationCrimson, 4f);
            violatorIconFrame.style.display = DisplayStyle.None;

            violatorIconImage = new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            violatorIconImage.style.width = Length.Percent(100f);
            violatorIconImage.style.height = Length.Percent(100f);
            violatorIconFrame.Add(violatorIconImage);
            bodyRow.Add(violatorIconFrame);

            bannerDesc = HudChrome.AddLabel(bodyRow, "", 11f, HudTheme.Hex(0xE8DCF8));
            bannerDesc.style.flexGrow = bannerDesc.style.flexShrink = 1f;
            bannerDesc.style.whiteSpace = WhiteSpace.Normal;
            placard.Add(bodyRow);

            progressTrack = MakeBox(ignorePick: true);
            progressTrack.style.height = 5f; progressTrack.style.marginTop = 5f;
            progressTrack.style.backgroundColor = new Color(0.08f, 0.04f, 0.14f, 0.95f);
            HudChrome.Border(progressTrack, 1f, new Color(0.72f, 0.36f, 1f, 0.65f), 2f);
            progressTrack.style.display = DisplayStyle.None;

            progressFill = MakeBox(ignorePick: true);
            progressFill.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            progressFill.style.height = progressFill.style.width = Length.Percent(100f);
            progressFill.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
            progressFill.style.backgroundColor = PurpleAccent;
            progressTrack.Add(progressFill);
            placard.Add(progressTrack);

            bannerStack.Add(placard);
            bannerRoot.Add(bannerStack);
        }

        void BuildFloatingButton()
        {
            pickerBtnWrap = MakeAbsAnchor("strict-rules-cta-wrap", top: DefaultSafeTop);
            pickerBtn = MakeStyledButton("ВЫБРАТЬ ПРАВИЛО СРЕДНЕГО", "strict-rules-open-btn", 32f, 18f, 11.5f, 1.1f,
                new Color(0.26f, 0.08f, 0.44f, 0.94f), PurpleBorder, 1.5f, 4f, GoldSoft, () => OpenModal(lastPickerState));
            pickerBtnWrap.Add(pickerBtn);
        }

        void BuildModalOverlay()
        {
            modalOverlay = MakeBox(ignorePick: false, name: "strict-rules-overlay");
            modalOverlay.AddToClassList("overlay");
            modalOverlay.style.position = Position.Absolute;
            modalOverlay.style.left = modalOverlay.style.right = modalOverlay.style.top = modalOverlay.style.bottom = 0f;
            modalOverlay.style.alignItems = Align.Center; modalOverlay.style.justifyContent = Justify.Center;
            modalOverlay.style.backgroundColor = new Color(0.03f, 0.015f, 0.06f, 0.78f);
            modalOverlay.style.display = DisplayStyle.None;
            modalOverlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && e.target == modalOverlay) { e.StopPropagation(); GameAudioManager.PlayUiClick(); Close(); }
            });

            var window = MakeBox(ignorePick: false, name: "strict-rules-window");
            window.AddToClassList("chamfer-host");
            window.style.width = 580f; window.style.flexDirection = FlexDirection.Column;
            HudChrome.Pad(window, 18f, 20f);
            window.Insert(0, new ChamferFrame(cut: 12f, border: PurpleBorder, accent: GoldTrim, shadow: 10f, sheen: 0.07f, top: ModalTop, bottom: ModalBottom));

            window.Add(BuildModalHeader());
            window.Add(BuildRuleCardsList());
            window.Add(BuildTimePickerBox());

            var note = HudChrome.AddLabel(window,
                "Правило видят все игроки · время активации видят только вы и ваша команда · действует 15 с (−2 с за каждое нарушение)",
                10.5f, HudTheme.Muted, center: true);
            note.style.whiteSpace = WhiteSpace.Normal; note.style.marginBottom = 10f;

            confirmBtn = MakeStyledButton(ConfirmCurrentText, "strict-rules-confirm-btn", 38f, 16f, 13f, 1.2f,
                new Color(0.42f, 0.14f, 0.68f, 0.96f), GoldTrim, 1.5f, 4f, HudTheme.Hex(0xFFF6D6), () =>
                {
                    net?.RequestSelectRoundRule(selectedRule, selectedSeconds);
                    Close();
                });
            shownConfirmBtnText = ConfirmCurrentText;
            window.Add(confirmBtn);

            modalOverlay.Add(window);
        }

        VisualElement BuildModalHeader()
        {
            var header = HudChrome.Row();
            header.style.justifyContent = Justify.SpaceBetween; header.style.marginBottom = 12f;
            var left = HudChrome.Row(); left.style.flexShrink = 1f;

            var portraitBox = MakeBox(ignorePick: true);
            portraitBox.style.width = 96f; portraitBox.style.height = 56f;
            portraitBox.style.marginRight = 12f; portraitBox.style.flexShrink = 0f;
            portraitBox.style.overflow = Overflow.Hidden; portraitBox.style.backgroundColor = new Color(0.05f, 0.02f, 0.09f, 1f);
            HudChrome.Border(portraitBox, 1.5f, PurpleBorder, 4f);
            var img = new Image { image = faceTexture, scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            img.style.width = 104f; img.style.height = 60f;
            portraitBox.Add(img);
            left.Add(portraitBox);

            var titleCol = MakeBox(ignorePick: true);
            titleCol.style.flexDirection = FlexDirection.Column;
            HudChrome.AddLabel(titleCol, "КОДЕКС СРЕДНЕГО · СТРОГИЕ ПРАВИЛА", 9.5f, PurpleBright, bold: true, spacing: 1.4f).style.marginBottom = 2f;
            HudChrome.AddLabel(titleCol, "ПРАВИЛО СРЕДНЕГО", 17f, GoldSoft, bold: true, spacing: 1.0f).style.marginBottom = 2f;
            modalSubtitle = HudChrome.AddLabel(titleCol, DefaultModalSubtitle, 11.5f, HudTheme.Muted);
            modalSubtitle.style.whiteSpace = WhiteSpace.Normal;
            shownModalSubtitle = DefaultModalSubtitle;
            left.Add(titleCol);

            var closeBtn = MakeStyledButton("✕", "strict-rules-close-btn", 28f, 0f, 14f, 0f,
                new Color(0.14f, 0.08f, 0.22f, 0.92f), CardIdleBorder, 1f, 4f, GoldSoft, Close);
            closeBtn.style.width = 28f; closeBtn.style.flexShrink = 0f; closeBtn.tooltip = "Закрыть (Esc)";

            header.Add(left); header.Add(closeBtn);
            return header;
        }

        VisualElement BuildRuleCardsList()
        {
            var listHost = MakeBox(ignorePick: true);
            listHost.style.flexDirection = FlexDirection.Column; listHost.style.marginBottom = 12f;

            for (int i = 0; i < Rules.Length; i++)
            {
                var opt = Rules[i];
                int ruleId = opt.Id;
                var card = MakeBox(ignorePick: false, name: $"strict-rule-card-{ruleId}");
                card.style.flexDirection = FlexDirection.Row; card.style.alignItems = Align.Center;
                card.style.marginBottom = i < Rules.Length - 1 ? 5f : 0f;
                HudChrome.StyleBox(card, 6f, 10f, CardIdleBg, CardIdleBorder, 4f);

                var badge = MakeBox(ignorePick: true);
                badge.style.width = badge.style.height = 24f; badge.style.marginRight = 10f; badge.style.flexShrink = 0f;
                badge.style.alignItems = Align.Center; badge.style.justifyContent = Justify.Center;
                badge.style.backgroundColor = new Color(0.24f, 0.10f, 0.40f, 0.92f);
                HudChrome.Border(badge, 1f, PurpleBorder, 3f);
                HudChrome.AddLabel(badge, ruleId.ToString(), 11.5f, GoldSoft, bold: true, center: true);
                card.Add(badge);

                var info = MakeBox(ignorePick: true);
                info.style.flexGrow = info.style.flexShrink = 1f;
                var ruleTitle = HudChrome.AddLabel(info, opt.Title, 13f, HudTheme.Text, bold: true);
                var ruleDesc = HudChrome.AddLabel(info, opt.Description, 11f, HudTheme.Hex(0xD2C4E6));
                ruleDesc.style.marginTop = 1f; ruleDesc.style.whiteSpace = WhiteSpace.Normal;
                card.Add(info);

                var dot = MakeBox(ignorePick: true);
                dot.style.width = dot.style.height = 14f; dot.style.marginLeft = 10f; dot.style.flexShrink = 0f;
                HudChrome.Border(dot, 1.5f, CardIdleBorder, 7f);
                card.Add(dot);

                card.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    e.StopPropagation(); GameAudioManager.PlayUiClick(); SelectRule(ruleId);
                });

                ruleCards[i] = card; ruleTitleLabels[i] = ruleTitle; ruleRadioDots[i] = dot;
                listHost.Add(card);
            }
            return listHost;
        }

        VisualElement BuildTimePickerBox()
        {
            var box = MakeBox(ignorePick: true);
            HudChrome.StyleBox(box, 9f, 12f, new Color(0.09f, 0.05f, 0.16f, 0.88f), CardIdleBorder, 4f);
            box.style.marginBottom = 12f;

            var head = HudChrome.Row();
            head.style.justifyContent = Justify.SpaceBetween; head.style.marginBottom = 7f;
            timeLabel = HudChrome.AddLabel(head, "", 12f, GoldSoft, bold: true);

            var fineRow = HudChrome.Row();
            var minusBtn = MakeTimeButton("−5 с", () => SetActivationSeconds(selectedSeconds - 5));
            minusBtn.style.marginRight = 5f;
            fineRow.Add(minusBtn);
            fineRow.Add(MakeTimeButton("+5 с", () => SetActivationSeconds(selectedSeconds + 5)));
            head.Add(fineRow);
            box.Add(head);

            var presetsRow = HudChrome.Row();
            presetsRow.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < TimePresets.Length; i++)
            {
                int sec = TimePresets[i];
                var chip = MakeTimeButton($"{sec} с", () => SetActivationSeconds(sec));
                chip.style.marginRight = i < TimePresets.Length - 1 ? 5f : 0f; chip.style.flexGrow = 1f;
                presetButtons[i] = chip;
                presetsRow.Add(chip);
            }
            box.Add(presetsRow);
            return box;
        }

        static VisualElement MakeAbsAnchor(string name, float top)
        {
            var el = MakeBox(ignorePick: true, name: name);
            el.style.position = Position.Absolute;
            el.style.left = StyleKeyword.Auto;
            el.style.right = TopRightMargin;
            el.style.top = top;
            el.style.alignItems = Align.FlexEnd;
            el.style.display = DisplayStyle.None;
            return el;
        }

        static VisualElement MakeBox(bool ignorePick, string name = null)
        {
            var el = new VisualElement { pickingMode = ignorePick ? PickingMode.Ignore : PickingMode.Position };
            if (name != null) el.name = name;
            return el;
        }

        static Button MakeTimeButton(string label, Action onClick) =>
            MakeStyledButton(label, null, 26f, 8f, 11f, 0f, ChipIdleBg, CardIdleBorder, 1f, 3f, HudTheme.Steel, onClick);

        static Button MakeStyledButton(string text, string name, float height, float padH, float fontSize, float letterSpacing,
            Color bg, Color border, float borderW, float radius, Color fg, Action onClick)
        {
            var btn = new Button(() => { GameAudioManager.PlayUiClick(); onClick?.Invoke(); }) { text = text };
            if (name != null) btn.name = name;
            btn.style.height = height;
            HudChrome.Pad(btn, 0f, padH);
            btn.style.backgroundColor = bg;
            HudChrome.Border(btn, borderW, border, radius);
            btn.style.color = fg; btn.style.fontSize = fontSize; btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (letterSpacing > 0f) btn.style.letterSpacing = letterSpacing;
            HudChrome.AllowModifierClicks(btn);
            return btn;
        }
    }
}
