using System;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Field repair manual modal on <c>G</c> for the Round 16 Triad Duel <see cref="TriadRole.Head"/> pilot.
    /// Shows live status of all three crew modules (Hands gun, Legs controls, Head commander) plus current
    /// damage-malfunction probability, and lets Head repair any broken module via a crisp 3-step mouse-only
    /// sequence (<c>I → II → III</c>) so scrambled skill keys never block repairs.
    /// </summary>
    internal sealed class TriadRepairBookPanel : IHudModal
    {
        const float BookW = 900f;
        const float BookH = 552f;
        const float LeftPageX = 94f;
        const float RightPageX = 436f;
        const float PageTopY = 62f;
        const float PageW = 298f;
        const float PageH = 408f;

        static readonly TriadMalfunction[] Modules =
        {
            TriadMalfunction.HandsGunDamaged,
            TriadMalfunction.LegsControlsBroken,
            TriadMalfunction.HeadConcussed,
        };

        static readonly string[] StepNumerals = { "I", "II", "III" };

        static readonly Color InkBlack = new Color(0.095f, 0.085f, 0.070f, 0.96f);
        static readonly Color InkSepia = new Color(0.32f, 0.27f, 0.21f, 0.90f);
        static readonly Color InkHairline = new Color(0.24f, 0.20f, 0.14f, 0.22f);
        static readonly Color EmeraldInk = HudTheme.Hex(0x0E693D);
        static readonly Color CrimsonInk = HudTheme.Hex(0xA61D2A);
        static readonly Color AmberInk = HudTheme.Hex(0x9A560B);
        static readonly Color WashBroken = new Color(0.76f, 0.14f, 0.16f, 0.12f);
        static readonly Color WashBrokenSel = new Color(0.78f, 0.18f, 0.14f, 0.22f);
        static readonly Color WashOk = new Color(0.10f, 0.46f, 0.28f, 0.08f);
        static readonly Color WashStepIdle = new Color(0.24f, 0.19f, 0.13f, 0.08f);
        static readonly Color WashStepDone = new Color(0.09f, 0.50f, 0.28f, 0.17f);
        static readonly Color WashStepErr = new Color(0.82f, 0.16f, 0.18f, 0.26f);

        readonly GameNet net;
        readonly VisualElement modalOverlay;
        readonly VisualElement bookStage;
        readonly Label riskLabel;
        readonly VisualElement[] moduleCards = new VisualElement[3];
        readonly Label[] moduleTitleLabels = new Label[3];
        readonly Label[] moduleStatusLabels = new Label[3];
        readonly Label[] moduleDescLabels = new Label[3];

        readonly VisualElement rightIdleBox;
        readonly VisualElement rightRepairBox;
        readonly Label repairModuleTitle;
        readonly Label repairModuleSymptom;
        readonly Label repairProgressLabel;
        readonly Label repairFeedbackLabel;
        readonly Button[] stepButtons = new Button[3];
        readonly Label[] stepNumLabels = new Label[3];
        readonly Label[] stepTextLabels = new Label[3];
        readonly Label[] stepStampLabels = new Label[3];

        readonly int[] buttonOrder = { 0, 1, 2 }; // buttonOrder[btnIdx] = logical step index (0, 1, 2)
        int shuffleSalt = 1;
        int openedOnFrame = -1;
        float openAnim;
        float errorFlashUntil;

        TriadMalfunction selectedModule = TriadMalfunction.None;
        int completedSteps;
        int lastSig = int.MinValue;
        Simulation lastWorld;
        int lastTeam = -1;

        public bool IsOpen { get; private set; }
        public bool CanCloseByKeyNow => IsOpen && openedOnFrame != Time.frameCount;

        public TriadRepairBookPanel(VisualElement root, GameNet net)
        {
            this.net = net;
            var hudRoot = root?.Q("hud-root") ?? root;

            modalOverlay = new VisualElement
            {
                name = "triad-repair-book-overlay",
                pickingMode = PickingMode.Position,
                focusable = true,
            };
            modalOverlay.AddToClassList("overlay");
            modalOverlay.style.position = Position.Absolute;
            modalOverlay.style.left = 0f;
            modalOverlay.style.right = 0f;
            modalOverlay.style.top = 0f;
            modalOverlay.style.bottom = 0f;
            modalOverlay.style.backgroundColor = new Color(0.02f, 0.02f, 0.03f, 0.56f);
            modalOverlay.style.alignItems = Align.Center;
            modalOverlay.style.justifyContent = Justify.Center;
            modalOverlay.style.display = DisplayStyle.None;
            modalOverlay.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == modalOverlay && e.button == 0)
                {
                    e.StopPropagation();
                    GameAudioManager.PlayUiClick();
                    Close();
                }
            });

            bookStage = new VisualElement { name = "triad-repair-book-stage", pickingMode = PickingMode.Position };
            bookStage.style.width = BookW;
            bookStage.style.height = BookH;
            bookStage.style.position = Position.Relative;

            var bookTex = CommandBookArt.GetOpenBookTexture();
            if (bookTex != null)
            {
                bookStage.style.backgroundImage = new StyleBackground(bookTex);
                bookStage.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            else
            {
                HudChrome.StyleBox(bookStage, 18f, 20f, new Color(0.93f, 0.89f, 0.79f, 0.98f), HudTheme.Gold, 10f);
            }

            // Close button pinned cleanly on top-right edge of book spread
            var closeBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                Close();
            })
            {
                text = "✕",
            };
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.right = 74f;
            closeBtn.style.top = 56f;
            closeBtn.style.width = 28f;
            closeBtn.style.height = 28f;
            closeBtn.style.fontSize = 13f;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = InkBlack;
            HudChrome.StyleBox(closeBtn, 0f, 0f, new Color(0.84f, 0.78f, 0.66f, 0.85f), InkHairline, 4f);
            bookStage.Add(closeBtn);

            // ── Left Page: Crew Module Diagnostics ────────────────────────────
            var leftPage = new VisualElement { pickingMode = PickingMode.Ignore };
            leftPage.style.position = Position.Absolute;
            leftPage.style.left = LeftPageX;
            leftPage.style.top = PageTopY;
            leftPage.style.width = PageW;
            leftPage.style.height = PageH;
            leftPage.style.flexDirection = FlexDirection.Column;
            leftPage.style.alignItems = Align.Stretch;

            var leftHeader = HudChrome.Lbl("КНИГА ПОЧИНКИ", 18f, InkBlack, FontStyle.Bold);
            ApplySerif(leftHeader);
            leftHeader.style.letterSpacing = 1.1f;
            leftHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            leftPage.Add(leftHeader);

            riskLabel = HudChrome.Lbl("РИСК ПОЛОМКИ ОТ УРОНА: 6%", 10.5f, AmberInk, FontStyle.Bold);
            ApplySerif(riskLabel);
            riskLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            riskLabel.style.marginTop = 2f;
            riskLabel.style.marginBottom = 8f;
            riskLabel.style.paddingBottom = 6f;
            riskLabel.style.borderBottomWidth = 1f;
            riskLabel.style.borderBottomColor = InkHairline;
            leftPage.Add(riskLabel);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var card = new VisualElement { pickingMode = PickingMode.Position };
                card.style.flexDirection = FlexDirection.Column;
                card.style.alignItems = Align.Stretch;
                card.style.marginBottom = 10f;
                HudChrome.StyleBox(card, 9f, 11f, WashOk, InkHairline, 5f);
                card.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    e.StopPropagation();
                    OnModuleCardClicked(Modules[idx]);
                });

                var topRow = HudChrome.Row();
                topRow.style.justifyContent = Justify.SpaceBetween;
                topRow.style.alignItems = Align.Center;
                topRow.style.marginBottom = 4f;

                var titleLbl = HudChrome.Lbl(ModuleName(Modules[i]), 13f, InkBlack, FontStyle.Bold);
                ApplySerif(titleLbl);
                var statusLbl = HudChrome.Lbl("ИСПРАВНО", 9.5f, EmeraldInk, FontStyle.Bold);
                ApplySerif(statusLbl);
                HudChrome.Pad(statusLbl, 1.5f, 6f);
                HudChrome.Border(statusLbl, 1f, EmeraldInk, 3f);

                topRow.Add(titleLbl);
                topRow.Add(statusLbl);
                card.Add(topRow);

                var descLbl = HudChrome.Lbl(ModuleSymptom(Modules[i]), 10.5f, InkSepia);
                ApplySerif(descLbl);
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                card.Add(descLbl);

                moduleCards[i] = card;
                moduleTitleLabels[i] = titleLbl;
                moduleStatusLabels[i] = statusLbl;
                moduleDescLabels[i] = descLbl;
                leftPage.Add(card);
            }

            var leftFoot = HudChrome.Lbl("Выберите повреждённый узел слева и выполните починку справа. Закрыть: [G] или [Esc].", 9.5f, InkSepia);
            ApplySerif(leftFoot);
            leftFoot.style.whiteSpace = WhiteSpace.Normal;
            leftFoot.style.unityTextAlign = TextAnchor.MiddleCenter;
            leftFoot.style.marginTop = StyleKeyword.Auto;
            leftPage.Add(leftFoot);
            bookStage.Add(leftPage);

            // ── Right Page: 3-Step Field Repair Workbench ─────────────────────
            var rightPage = new VisualElement { pickingMode = PickingMode.Ignore };
            rightPage.style.position = Position.Absolute;
            rightPage.style.left = RightPageX;
            rightPage.style.top = PageTopY;
            rightPage.style.width = PageW;
            rightPage.style.height = PageH;
            rightPage.style.flexDirection = FlexDirection.Column;
            rightPage.style.alignItems = Align.Stretch;

            var rightHeader = HudChrome.Lbl("ПОЛЕВОЙ РЕМОНТ", 16f, InkBlack, FontStyle.Bold);
            ApplySerif(rightHeader);
            rightHeader.style.letterSpacing = 1.0f;
            rightHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            rightHeader.style.paddingBottom = 8f;
            rightHeader.style.marginBottom = 10f;
            rightHeader.style.borderBottomWidth = 1f;
            rightHeader.style.borderBottomColor = InkHairline;
            rightPage.Add(rightHeader);

            // Idle state (all healthy)
            rightIdleBox = new VisualElement { pickingMode = PickingMode.Ignore };
            rightIdleBox.style.flexGrow = 1f;
            rightIdleBox.style.justifyContent = Justify.Center;
            rightIdleBox.style.alignItems = Align.Center;
            HudChrome.Pad(rightIdleBox, 12f, 10f);

            var okSeal = HudChrome.Lbl("ВСЕ УЗЛЫ ИСПРАВНЫ", 14f, EmeraldInk, FontStyle.Bold);
            ApplySerif(okSeal);
            HudChrome.StyleBox(okSeal, 8f, 14f, WashOk, EmeraldInk, 5f);
            okSeal.style.borderTopWidth = okSeal.style.borderBottomWidth = okSeal.style.borderLeftWidth = okSeal.style.borderRightWidth = 2f;
            rightIdleBox.Add(okSeal);

            var okSub = HudChrome.Lbl(
                $"Чем дольше идёт схватка, тем выше шанс поломки при получении урона героем (не чаще раза в {DuelState.TriadMalfunctionIcd:0} с).\n\nКогда у союзников или у вас откажет система — откройте книгу на [G] и проведите быстрый ремонт.",
                11f, InkSepia);
            ApplySerif(okSub);
            okSub.style.whiteSpace = WhiteSpace.Normal;
            okSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            okSub.style.marginTop = 16f;
            rightIdleBox.Add(okSub);
            rightPage.Add(rightIdleBox);

            // Active repair state
            rightRepairBox = new VisualElement { pickingMode = PickingMode.Ignore };
            rightRepairBox.style.flexGrow = 1f;
            rightRepairBox.style.flexDirection = FlexDirection.Column;
            rightRepairBox.style.alignItems = Align.Stretch;
            rightRepairBox.style.display = DisplayStyle.None;

            repairModuleTitle = HudChrome.Lbl("", 14f, CrimsonInk, FontStyle.Bold);
            ApplySerif(repairModuleTitle);
            repairModuleTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            rightRepairBox.Add(repairModuleTitle);

            repairModuleSymptom = HudChrome.Lbl("", 10.5f, InkSepia);
            ApplySerif(repairModuleSymptom);
            repairModuleSymptom.style.whiteSpace = WhiteSpace.Normal;
            repairModuleSymptom.style.unityTextAlign = TextAnchor.MiddleCenter;
            repairModuleSymptom.style.marginTop = 3f;
            repairModuleSymptom.style.marginBottom = 10f;
            rightRepairBox.Add(repairModuleSymptom);

            repairProgressLabel = HudChrome.Lbl("НАЖМИТЕ ПО ПОРЯДКУ: I → II → III (0 / 3)", 10f, AmberInk, FontStyle.Bold);
            ApplySerif(repairProgressLabel);
            repairProgressLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            repairProgressLabel.style.marginBottom = 10f;
            rightRepairBox.Add(repairProgressLabel);

            for (int b = 0; b < 3; b++)
            {
                int btnIndex = b;
                var btn = new Button(() => OnStepButtonClicked(btnIndex))
                {
                    name = $"triad-repair-step-{b}",
                };
                btn.style.height = StyleKeyword.Auto;
                btn.style.minHeight = 56f;
                btn.style.flexDirection = FlexDirection.Row;
                btn.style.alignItems = Align.Center;
                btn.style.justifyContent = Justify.SpaceBetween;
                btn.style.marginLeft = btn.style.marginRight = btn.style.marginTop = 0f;
                btn.style.marginBottom = 10f;
                HudChrome.StyleBox(btn, 10f, 12f, WashStepIdle, InkHairline, 6f);

                var leftRow = HudChrome.Row();
                leftRow.style.alignItems = Align.Center;
                leftRow.style.flexGrow = 1f;

                var numLbl = HudChrome.Lbl("I", 16f, AmberInk, FontStyle.Bold);
                ApplySerif(numLbl);
                numLbl.style.width = 28f;
                numLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                numLbl.style.marginRight = 8f;
                HudChrome.Border(numLbl, 1.5f, AmberInk, 4f);
                HudChrome.Pad(numLbl, 2f, 0f);

                var textLbl = HudChrome.Lbl("", 12.5f, InkBlack, FontStyle.Bold);
                ApplySerif(textLbl);
                textLbl.style.flexShrink = 1f;
                textLbl.style.whiteSpace = WhiteSpace.Normal;

                leftRow.Add(numLbl);
                leftRow.Add(textLbl);

                var stampLbl = HudChrome.Lbl("", 12f, EmeraldInk, FontStyle.Bold);
                ApplySerif(stampLbl);
                stampLbl.style.marginLeft = 6f;

                btn.Add(leftRow);
                btn.Add(stampLbl);

                stepButtons[b] = btn;
                stepNumLabels[b] = numLbl;
                stepTextLabels[b] = textLbl;
                stepStampLabels[b] = stampLbl;
                rightRepairBox.Add(btn);
            }

            repairFeedbackLabel = HudChrome.Lbl("", 10.5f, CrimsonInk, FontStyle.Bold);
            ApplySerif(repairFeedbackLabel);
            repairFeedbackLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            repairFeedbackLabel.style.marginTop = 4f;
            repairFeedbackLabel.style.minHeight = 16f;
            rightRepairBox.Add(repairFeedbackLabel);

            rightPage.Add(rightRepairBox);
            bookStage.Add(rightPage);

            modalOverlay.Add(bookStage);

            if (hudRoot != null)
            {
                var menuEl = hudRoot.Q("menu");
                int modalIdx = menuEl != null ? hudRoot.IndexOf(menuEl) : -1;
                if (modalIdx >= 0) hudRoot.Insert(modalIdx, modalOverlay);
                else hudRoot.Add(modalOverlay);
            }
        }

        static void ApplySerif(VisualElement el)
        {
            var f = HudAssets.LoadSerifFont();
            if (f != null) el.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
        }

        public void Toggle(Simulation world, Unit actorHero)
        {
            if (IsOpen)
            {
                GameAudioManager.PlayUiClick();
                Close();
                return;
            }
            if (world == null || !world.Rounds.Duel.IsTriadArena || actorHero == null) return;
            if (actorHero.Team != 0 && actorHero.Team != 1) return;
            var duelist = world.GetTriadControlledHero(actorHero);
            if (duelist == null || !duelist.IsAlive) return;

            lastWorld = world;
            lastTeam = actorHero.Team;
            IsOpen = true;
            openedOnFrame = Time.frameCount;
            openAnim = 0f;
            errorFlashUntil = 0f;
            repairFeedbackLabel.text = "";
            SyncSelectedModule(world.Rounds.Duel.TriadMalfunctionsOf(lastTeam), preferKeepCurrent: false);
            RefreshUi(force: true);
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
            selectedModule = TriadMalfunction.None;
            completedSteps = 0;
            errorFlashUntil = 0f;
            modalOverlay?.Blur();
            HudChrome.SetDisplay(modalOverlay, false);
        }

        public void Update(Simulation world, Unit actorHero, TriadRole role, bool suppressHud)
        {
            lastWorld = world;
            if (!IsOpen) return;

            var duelist = world != null && actorHero != null ? world.GetTriadControlledHero(actorHero) : null;
            if (suppressHud || world == null || !world.Rounds.Duel.IsTriadArena || role != TriadRole.Head
                || actorHero == null || (actorHero.Team != 0 && actorHero.Team != 1)
                || duelist == null || !duelist.IsAlive)
            {
                Close();
                return;
            }

            lastTeam = actorHero.Team;
            if (openAnim < 1f)
            {
                openAnim = Mathf.Min(1f, openAnim + Time.unscaledDeltaTime * 7.5f);
                ApplyOpenAnim(openAnim);
            }

            var activeMalf = world.Rounds.Duel.TriadMalfunctionsOf(lastTeam);
            if (selectedModule == TriadMalfunction.None || (activeMalf & selectedModule) == 0)
                SyncSelectedModule(activeMalf, preferKeepCurrent: false);

            RefreshUi(force: false);
        }

        void ApplyOpenAnim(float t)
        {
            float eased = 1f - (1f - t) * (1f - t);
            bookStage.style.scale = new Scale(Vector3.one * Mathf.Lerp(0.95f, 1f, eased));
            bookStage.style.opacity = Mathf.Clamp01(eased);
        }

        void OnModuleCardClicked(TriadMalfunction module)
        {
            if (lastWorld == null || (lastTeam != 0 && lastTeam != 1)) return;
            var activeMalf = lastWorld.Rounds.Duel.TriadMalfunctionsOf(lastTeam);
            if ((activeMalf & module) == 0) return;
            GameAudioManager.PlayUiClick();
            if (selectedModule != module)
            {
                SelectModule(module);
                RefreshUi(force: true);
            }
        }

        void OnStepButtonClicked(int btnIndex)
        {
            if (selectedModule == TriadMalfunction.None || lastWorld == null || (lastTeam != 0 && lastTeam != 1)) return;
            var activeMalf = lastWorld.Rounds.Duel.TriadMalfunctionsOf(lastTeam);
            if ((activeMalf & selectedModule) == 0)
            {
                SyncSelectedModule(activeMalf, preferKeepCurrent: false);
                RefreshUi(force: true);
                return;
            }

            int logicalStep = buttonOrder[btnIndex];
            if (logicalStep < completedSteps) return;

            if (logicalStep == completedSteps)
            {
                completedSteps++;
                errorFlashUntil = 0f;
                repairFeedbackLabel.text = "";
                GameAudioManager.PlayUiClick();
                if (completedSteps >= 3)
                {
                    var repaired = selectedModule;
                    net?.RequestTriadRepair(repaired);
                    var remaining = activeMalf & ~repaired;
                    if (remaining == TriadMalfunction.None)
                    {
                        Close();
                        return;
                    }
                    SyncSelectedModule(remaining, preferKeepCurrent: false);
                }
                RefreshUi(force: true);
            }
            else
            {
                completedSteps = 0;
                errorFlashUntil = Time.unscaledTime + 0.55f;
                repairFeedbackLabel.text = "Сбой порядка! Нажимайте I → II → III.";
                ShuffleStepButtons();
                GameAudioManager.PlayUiClick();
                RefreshUi(force: true);
            }
        }

        void SyncSelectedModule(TriadMalfunction activeMalf, bool preferKeepCurrent)
        {
            if (preferKeepCurrent && selectedModule != TriadMalfunction.None && (activeMalf & selectedModule) != 0)
                return;
            TriadMalfunction next = TriadMalfunction.None;
            for (int i = 0; i < Modules.Length; i++)
            {
                if ((activeMalf & Modules[i]) != 0)
                {
                    next = Modules[i];
                    break;
                }
            }
            SelectModule(next);
        }

        void SelectModule(TriadMalfunction module)
        {
            selectedModule = module;
            completedSteps = 0;
            errorFlashUntil = 0f;
            repairFeedbackLabel.text = "";
            ShuffleStepButtons();
        }

        void ShuffleStepButtons()
        {
            // Deterministic non-trivial shuffle across all 6 permutations so buttons aren't always top-to-bottom I, II, III.
            shuffleSalt = unchecked(shuffleSalt * 1664525 + 1013904223 + Time.frameCount);
            int pick = ((shuffleSalt >> 4) & 0x7FFFFFFF) % 5; // 5 non-identity permutations of {0,1,2}
            switch (pick)
            {
                case 0: buttonOrder[0] = 1; buttonOrder[1] = 2; buttonOrder[2] = 0; break;
                case 1: buttonOrder[0] = 2; buttonOrder[1] = 0; buttonOrder[2] = 1; break;
                case 2: buttonOrder[0] = 0; buttonOrder[1] = 2; buttonOrder[2] = 1; break;
                case 3: buttonOrder[0] = 1; buttonOrder[1] = 0; buttonOrder[2] = 2; break;
                default: buttonOrder[0] = 2; buttonOrder[1] = 1; buttonOrder[2] = 0; break;
            }
        }

        void RefreshUi(bool force)
        {
            if (lastWorld == null || (lastTeam != 0 && lastTeam != 1)) return;
            var duel = lastWorld.Rounds.Duel;
            var activeMalf = duel.TriadMalfunctionsOf(lastTeam);
            int riskPct = Mathf.RoundToInt(DuelState.ComputeTriadMalfunctionChance(duel.TriadFightElapsed) * 100f);
            bool inErrFlash = Time.unscaledTime < errorFlashUntil;
            int sig = HashCode.Combine((int)activeMalf, (int)selectedModule, completedSteps, riskPct, inErrFlash, buttonOrder[0], buttonOrder[1]);
            if (!force && sig == lastSig) return;
            lastSig = sig;

            int elapsedSec = Mathf.Max(0, Mathf.FloorToInt(duel.TriadFightElapsed));
            riskLabel.text = $"БОЙ {elapsedSec / 60}:{elapsedSec % 60:00} · РИСК ПОЛОМКИ ПРИ УРОНЕ: {riskPct}%";

            for (int i = 0; i < 3; i++)
            {
                var mod = Modules[i];
                bool broken = (activeMalf & mod) != 0;
                bool isSel = broken && selectedModule == mod;
                var card = moduleCards[i];
                card.style.backgroundColor = isSel ? WashBrokenSel : (broken ? WashBroken : WashOk);
                HudChrome.BorderColor(card, isSel ? CrimsonInk : (broken ? new Color(0.68f, 0.16f, 0.18f, 0.65f) : InkHairline));
                card.style.borderLeftWidth = isSel ? 4f : (broken ? 2.5f : 1f);
                card.style.opacity = broken ? 1f : 0.72f;

                moduleTitleLabels[i].style.color = broken ? CrimsonInk : InkBlack;
                moduleStatusLabels[i].text = broken ? "ПОВРЕЖДЕНО" : "ИСПРАВНО";
                moduleStatusLabels[i].style.color = broken ? CrimsonInk : EmeraldInk;
                HudChrome.BorderColor(moduleStatusLabels[i], broken ? CrimsonInk : EmeraldInk);
                moduleDescLabels[i].text = broken ? ModuleSymptom(mod) : "Система работает штатно.";
            }

            bool hasSelected = selectedModule != TriadMalfunction.None && (activeMalf & selectedModule) != 0;
            HudChrome.SetDisplay(rightIdleBox, !hasSelected);
            HudChrome.SetDisplay(rightRepairBox, hasSelected);
            if (!hasSelected) return;

            repairModuleTitle.text = $"РЕМОНТ: {ModuleName(selectedModule).ToUpperInvariant()}";
            repairModuleSymptom.text = ModuleSymptom(selectedModule);
            repairProgressLabel.text = $"НАЖМИТЕ УЗЛЫ ПО ПОРЯДКУ: I → II → III ({completedSteps} / 3)";

            for (int b = 0; b < 3; b++)
            {
                int logicalStep = buttonOrder[b];
                bool done = logicalStep < completedSteps;
                bool isNext = logicalStep == completedSteps;
                var btn = stepButtons[b];
                btn.SetEnabled(!done);
                btn.style.backgroundColor = inErrFlash ? WashStepErr : (done ? WashStepDone : WashStepIdle);
                HudChrome.BorderColor(btn, inErrFlash ? CrimsonInk : (done ? EmeraldInk : (isNext ? AmberInk : InkHairline)));
                btn.style.borderLeftWidth = done || isNext ? 3f : 1f;
                btn.style.opacity = done ? 0.65f : 1f;

                stepNumLabels[b].text = StepNumerals[logicalStep];
                stepNumLabels[b].style.color = done ? EmeraldInk : AmberInk;
                HudChrome.BorderColor(stepNumLabels[b], done ? EmeraldInk : AmberInk);
                stepTextLabels[b].text = StepLabel(selectedModule, logicalStep);
                stepTextLabels[b].style.color = done ? EmeraldInk : InkBlack;
                stepStampLabels[b].text = done ? "✓" : "";
            }

            if (!inErrFlash && !string.IsNullOrEmpty(repairFeedbackLabel.text))
                repairFeedbackLabel.text = "";
        }

        static string ModuleName(TriadMalfunction module) => module switch
        {
            TriadMalfunction.HandsGunDamaged => "Орудие (Руки)",
            TriadMalfunction.LegsControlsBroken => "Ходовая (Ноги)",
            TriadMalfunction.HeadConcussed => "Командир (Голова)",
            _ => "Узел",
        };

        static string ModuleSymptom(TriadMalfunction module) => module switch
        {
            TriadMalfunction.HandsGunDamaged => "Прицел Рук трясётся и двигается крайне медленно.",
            TriadMalfunction.LegsControlsBroken => "Управление Ног инвертировано, с задержкой и заносом.",
            TriadMalfunction.HeadConcussed => "Обзор Головы сильно обрезан, клавиши умений перепутаны.",
            _ => "",
        };

        static string StepLabel(TriadMalfunction module, int step) => module switch
        {
            TriadMalfunction.HandsGunDamaged => step switch
            {
                0 => "Снять заклинивший затвор",
                1 => "Выровнять поворот ствола",
                _ => "Откалибровать прицел",
            },
            TriadMalfunction.LegsControlsBroken => step switch
            {
                0 => "Сбросить перебитые тяги",
                1 => "Выправить рулевой привод",
                _ => "Синхронизировать шаг",
            },
            _ => step switch
            {
                0 => "Остановить звон в ушах",
                1 => "Сфокусировать обзор",
                _ => "Вернуть раскладку команд",
            },
        };
    }
}
