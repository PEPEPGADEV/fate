using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal sealed partial class FirstPersonAimOverlay
    {
        static readonly Color ReticleSpeedBaseCol = new Color(0.84f, 0.89f, 0.96f, 0.82f);
        static readonly Color ReticleAmmoOutlineCol = new Color(0.02f, 0.03f, 0.06f, 0.78f);
        static readonly Color ReticleAmmoEmptyCol = new Color(0.32f, 0.42f, 0.58f, 0.36f);
        static readonly Color ReticleAmmoZeroCol = new Color(0.88f, 0.26f, 0.22f, 0.34f);
        static readonly Color ComboRangeCloseCol = new Color(1.00f, 0.54f, 0.30f, 0.96f);
        static readonly Color ComboRangeMidCol = new Color(0.76f, 0.92f, 1.00f, 0.95f);
        static readonly Color ComboRangeFullCol = new Color(1.00f, 0.88f, 0.36f, 0.98f);
        static readonly Color MasterBadgeCol = new Color(1.00f, 0.80f, 0.34f, 0.98f);
        static readonly Color MasterCatBadgeCol = new Color(0.72f, 0.80f, 1.00f, 0.98f);
        static readonly Color TelCatBorder = new Color(0.56f, 0.62f, 0.96f, 0.78f);
        static readonly Color TelCatAccent = new Color(0.72f, 0.80f, 1.00f, 1.00f);

        static readonly string[] CloseDamageStrings = BuildPercentStrings("БЛИЗКО · ", "% УРОНА");
        static readonly string[] MidDamageStrings = BuildPercentStrings("", "% УРОНА");
        static readonly Dictionary<int, string> SpeedIntCache = new Dictionary<int, string>(128);
        static readonly Dictionary<int, string> SpeedCardCache = new Dictionary<int, string>(128);

        static string[] BuildPercentStrings(string prefix, string suffix)
        {
            var arr = new string[101];
            for (int i = 0; i <= 100; i++) arr[i] = $"{prefix}{i}{suffix}";
            return arr;
        }

        static string FormatSpeedInt(int speed)
        {
            if (SpeedIntCache.TryGetValue(speed, out var s)) return s;
            if (SpeedIntCache.Count >= 512) SpeedIntCache.Clear();
            return SpeedIntCache[speed] = speed.ToString();
        }

        static string FormatSpeedCard(int speed)
        {
            if (SpeedCardCache.TryGetValue(speed, out var s)) return s;
            if (SpeedCardCache.Count >= 512) SpeedCardCache.Clear();
            return SpeedCardCache[speed] = $"СКР {speed}";
        }

        Label reticleSpeedLabel;
        Label comboPowerLabel;
        string shownComboPowerText;
        Color shownComboPowerColor;
        int shownComboRangeMode;
        int shownComboRangePct = -1;
        string shownMasterBadgeLoadout;
        bool shownMasterBadgeIsCat;
        int cachedKnifeAtkVer = -1;
        int cachedSwitchHintVer = -1;
        sbyte cachedSwitchHintMode = -1;
        bool reticleTelemetryVisible;
        bool reticleAmmoVisible;
        int reticleAmmo = -1;
        int reticleMaxAmmo = -1;
        int shownReticleSpeed = -1;
        int shownReticleSpeedTier = -1;
        float shownReticleSpeedOffsetY = -1f;
        float shownPromptOffsetY = 28f;

        void InitReticleHud()
        {
            reticleSpeedLabel = HudChrome.AddLabel(root, "", 11.5f, ReticleSpeedBaseCol, bold: true, spacing: 0.9f);
            reticleSpeedLabel.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            reticleSpeedLabel.style.position = Position.Absolute;
            reticleSpeedLabel.style.left = reticleSpeedLabel.style.top = Length.Percent(50f);
            reticleSpeedLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), 35f));
            reticleSpeedLabel.style.unityTextOutlineWidth = 1.25f;
            reticleSpeedLabel.style.unityTextOutlineColor = new Color(0.02f, 0.03f, 0.06f, 0.94f);
            reticleSpeedLabel.style.display = DisplayStyle.None;

            comboPowerLabel = HudChrome.AddLabel(root, "", 11f, ComboRangeFullCol, bold: true, spacing: 1.2f);
            comboPowerLabel.style.position = Position.Absolute;
            comboPowerLabel.style.left = comboPowerLabel.style.top = Length.Percent(50f);
            comboPowerLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), -38f));
            comboPowerLabel.style.unityTextOutlineWidth = 1.2f;
            comboPowerLabel.style.unityTextOutlineColor = new Color(0.02f, 0.03f, 0.06f, 0.96f);
            comboPowerLabel.style.display = DisplayStyle.None;
        }

        void ClearComboRangefinder()
        {
            shownComboRangeMode = 0;
            shownComboRangePct = -1;
            shownMasterBadgeLoadout = null;
            shownMasterBadgeIsCat = false;
            if (string.IsNullOrEmpty(shownComboPowerText)) return;
            shownComboPowerText = null;
            if (comboPowerLabel != null)
                comboPowerLabel.style.display = DisplayStyle.None;
        }

        void UpdateComboRangefinder(IFirstPersonAimAbility fp, float lockedDist)
        {
            if (fp == null || lockedDist < 0f)
            {
                ClearComboRangefinder();
                return;
            }
            float power = Mathf.Clamp01(fp.EvaluateFirstPersonPowerScale(lockedDist));
            float stunMin = fp.FirstPersonStunMinRange;
            if (power >= 0.995f && stunMin <= 1f)
            {
                ClearComboRangefinder();
                return;
            }
            int pct = Mathf.Clamp(Mathf.RoundToInt(power * 100f), 0, 100);
            int mode = stunMin > 1f && lockedDist < stunMin ? 1 : (power < 0.995f ? 2 : 3);
            if (mode == shownComboRangeMode && pct == shownComboRangePct)
                return;

            shownComboRangeMode = mode;
            shownComboRangePct = pct;
            shownMasterBadgeLoadout = null;
            shownMasterBadgeIsCat = false;

            string text;
            Color col;
            if (mode == 1)
            {
                text = CloseDamageStrings[pct];
                col = ComboRangeCloseCol;
            }
            else if (mode == 2)
            {
                text = MidDamageStrings[pct];
                col = ComboRangeMidCol;
            }
            else
            {
                text = "100% УРОНА";
                col = ComboRangeFullCol;
            }
            if (text != shownComboPowerText || col != shownComboPowerColor)
            {
                shownComboPowerText = text;
                shownComboPowerColor = col;
                comboPowerLabel.text = text;
                comboPowerLabel.style.color = col;
                comboPowerLabel.style.display = DisplayStyle.Flex;
            }
        }

        void ClearReticleTelemetry(bool markDirty)
        {
            bool hadArc = reticleAmmoVisible;
            reticleTelemetryVisible = false;
            reticleAmmoVisible = false;
            reticleAmmo = -1;
            reticleMaxAmmo = -1;
            shownReticleSpeed = -1;
            shownReticleSpeedTier = -1;
            shownReticleSpeedOffsetY = -1f;
            if (reticleSpeedLabel != null)
                reticleSpeedLabel.style.display = DisplayStyle.None;
            SetPromptOffsetY(28f);
            if (markDirty && hadArc)
                reticleLayer?.MarkDirtyRepaint();
        }

        void SetPromptOffsetY(float offsetY)
        {
            if (Mathf.Abs(offsetY - shownPromptOffsetY) < 0.25f) return;
            shownPromptOffsetY = offsetY;
            freePromptLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), offsetY));
        }

        static int ComputeSpeedTier(int speed) =>
            speed >= 550 ? 3 : speed > 450 ? 2 : speed >= 400 ? 1 : 0;

        void UpdateMasterReticleBadge(Unit controlledMaster, bool isCat)
        {
            if (controlledMaster == null)
            {
                ClearComboRangefinder();
                return;
            }
            string loadout = isCat ? null : controlledMaster.Loadout;
            if (shownComboRangeMode == 4 && shownMasterBadgeIsCat == isCat && shownMasterBadgeLoadout == loadout)
                return;

            shownComboRangeMode = 4;
            shownComboRangePct = -1;
            shownMasterBadgeIsCat = isCat;
            shownMasterBadgeLoadout = loadout;

            string text;
            Color col;
            if (isCat)
            {
                text = "ЛЕН · КОШКА";
                col = MasterCatBadgeCol;
            }
            else
            {
                string masterName = HeroVisual.For(loadout).Name;
                if (string.IsNullOrEmpty(masterName)) masterName = "МАСТЕР";
                text = $"МАСТЕР · {masterName.ToUpperInvariant()}";
                col = MasterBadgeCol;
            }
            if (text != shownComboPowerText || col != shownComboPowerColor)
            {
                shownComboPowerText = text;
                shownComboPowerColor = col;
                comboPowerLabel.text = text;
                comboPowerLabel.style.color = col;
                comboPowerLabel.style.display = DisplayStyle.Flex;
            }
        }

        static string FormatMoveKeys(GameSettings settings)
        {
            string w = settings.GetFirstPersonBind(FirstPersonBinding.MoveForward).FormatShort();
            string a = settings.GetFirstPersonBind(FirstPersonBinding.MoveLeft).FormatShort();
            string s = settings.GetFirstPersonBind(FirstPersonBinding.MoveBack).FormatShort();
            string d = settings.GetFirstPersonBind(FirstPersonBinding.MoveRight).FormatShort();
            if (string.IsNullOrEmpty(w) && string.IsNullOrEmpty(a) && string.IsNullOrEmpty(s) && string.IsNullOrEmpty(d))
                return "WASD";
            if (w?.Length == 1 && a?.Length == 1 && s?.Length == 1 && d?.Length == 1)
                return w + a + s + d;
            return $"{(string.IsNullOrEmpty(w) ? "W" : w)}/{(string.IsNullOrEmpty(a) ? "A" : a)}/{(string.IsNullOrEmpty(s) ? "S" : s)}/{(string.IsNullOrEmpty(d) ? "D" : d)}";
        }

        static string FormatHeroReturnBind(GameSettings settings)
        {
            string heroKey = settings.GetActionBind(ActionBinding.SelectHero).FormatShort();
            string switchKey = settings.GetActionBind(ActionBinding.SwitchControl).FormatShort();
            if (!string.IsNullOrEmpty(heroKey) && !string.IsNullOrEmpty(switchKey))
                return $"{heroKey} / {switchKey}";
            if (!string.IsNullOrEmpty(heroKey)) return heroKey;
            if (!string.IsNullOrEmpty(switchKey)) return switchKey;
            return "F1 / TAB";
        }

        static string BuildCatCardHint(GameSettings settings)
        {
            string heroReturn = FormatHeroReturnBind(settings);
            string fireKey = settings.GetFirstPersonBind(FirstPersonBinding.Fire).FormatShort();
            if (string.IsNullOrEmpty(fireKey)) fireKey = "ЛКМ";
            return $"{fireKey} — Бросок   ·   {heroReturn} — Герой";
        }

        static string BuildMasterFreeHint(GameSettings settings, bool freeCursor, bool isCat)
        {
            if (freeCursor) return "СВОБОДНЫЙ КУРСОР";
            const string sep = "   ·   ";
            string heroReturn = FormatHeroReturnBind(settings);
            string altKey = settings.GetFirstPersonBind(FirstPersonBinding.FreeCursor).FormatShort();
            string cursorPart = string.IsNullOrEmpty(altKey) ? "" : $"{sep}[{altKey}] КУРСОР";

            if (isCat)
            {
                string moveKeys = FormatMoveKeys(settings);
                string fireKey = settings.GetFirstPersonBind(FirstPersonBinding.Fire).FormatShort();
                if (string.IsNullOrEmpty(fireKey)) fireKey = "ЛКМ";
                string swapKey = settings.GetSlotBind(4).FormatShort();
                if (string.IsNullOrEmpty(swapKey)) swapKey = "F";
                return $"[{moveKeys}] БЕГ{sep}[{fireKey}] БРОСОК{sep}[{swapKey}] ПОДМЕНА{sep}[{heroReturn}] ГЕРОЙ{cursorPart}";
            }

            string q = settings.GetSlotBind(0).FormatShort();
            string w = settings.GetSlotBind(1).FormatShort();
            string e = settings.GetSlotBind(2).FormatShort();
            string d = settings.GetSlotBind(3).FormatShort();
            string f = settings.GetSlotBind(4).FormatShort();
            string slotsLabel = $"{(string.IsNullOrEmpty(q) ? "Q" : q)}/{(string.IsNullOrEmpty(w) ? "W" : w)}/{(string.IsNullOrEmpty(e) ? "E" : e)}/{(string.IsNullOrEmpty(d) ? "D" : d)}/{(string.IsNullOrEmpty(f) ? "F" : f)}";
            return $"[{slotsLabel}] ПЕЧАТИ И МАСТЕР{sep}[ALT + КЛАВИША] НА СЕБЯ{sep}[{heroReturn}] ГЕРОЙ{cursorPart}";
        }

        void UpdateFreeTelemetry(Unit own, IAmmoDrumAbility ammoDrum, GameSettings settings, bool knifeEquipped, bool show,
            Unit controlledMaster = null, bool isMasterCat = false)
        {
            bool controllingNonCatMaster = controlledMaster != null && !isMasterCat;
            Unit speedUnit = isMasterCat ? controlledMaster : own;
            bool telemetryEnabled = show && !controllingNonCatMaster && speedUnit != null;
            bool useReticleHud = settings != null && settings.FirstPersonReticleTelemetry;
            bool showCard = telemetryEnabled && !useReticleHud;
            bool showReticleHud = telemetryEnabled && useReticleHud;

            UpdateReticleTelemetry(speedUnit, isMasterCat ? null : ammoDrum, !isMasterCat && knifeEquipped, showReticleHud);

            if (showCard != shownFreeTelemetryVisible)
            {
                shownFreeTelemetryVisible = showCard;
                freeTelemetryCard.style.display = showCard ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!showCard) return;

            sbyte modeFlag = isMasterCat ? (sbyte)2 : (knifeEquipped ? (sbyte)1 : (sbyte)0);
            if (modeFlag != shownFreeKnife)
            {
                shownFreeKnife = modeFlag;
                if (isMasterCat)
                {
                    freeWeaponLabel.text = "КОШКА";
                    freeWeaponLabel.style.color = MasterCatBadgeCol;
                    freeTelemetryCard.style.borderLeftColor = freeTelemetryCard.style.borderTopColor =
                        freeTelemetryCard.style.borderBottomColor = TelCatBorder;
                    freeTelemetryCard.style.borderRightColor = TelCatAccent;
                    freeKnifeAttacksLabel.style.display = DisplayStyle.None;
                }
                else
                {
                    freeWeaponLabel.text = knifeEquipped ? "НОЖ" : "РЕВОЛЬВЕР";
                    freeWeaponLabel.style.color = knifeEquipped ? TelKnifeAccent : RibbonText;
                    var borderCol = knifeEquipped ? TelKnifeBorder : TelGunBorder;
                    freeTelemetryCard.style.borderLeftColor = freeTelemetryCard.style.borderTopColor =
                        freeTelemetryCard.style.borderBottomColor = borderCol;
                    freeTelemetryCard.style.borderRightColor = knifeEquipped ? TelKnifeAccent : TelGunAccent;
                    freeKnifeAttacksLabel.style.display = knifeEquipped ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
            HudChrome.SetDisplay(freeAmmoRow, !isMasterCat && !knifeEquipped && ammoDrum != null);

            if (!isMasterCat && knifeEquipped)
            {
                if (cachedKnifeAtkVer != settingsVersion)
                {
                    cachedKnifeAtkVer = settingsVersion;
                    string fireKey = settings.GetFirstPersonBind(FirstPersonBinding.Fire).FormatShort();
                    string altKey = settings.GetFirstPersonBind(FirstPersonBinding.AltFire).FormatShort();
                    if (string.IsNullOrEmpty(fireKey)) fireKey = "ЛКМ";
                    if (string.IsNullOrEmpty(altKey)) altKey = "ПКМ";
                    string atkLine = $"{fireKey} — взмах · {altKey} — удар в спину";
                    if (atkLine != shownFreeKnifeAttacks)
                    {
                        shownFreeKnifeAttacks = atkLine;
                        freeKnifeAttacksLabel.text = atkLine;
                    }
                }
            }
            else if (!isMasterCat && ammoDrum != null)
            {
                int maxAmmo = Mathf.Clamp(ammoDrum.MaxAmmo, 1, MaxFreePips);
                int ammo = Mathf.Clamp(ammoDrum.Ammo, 0, maxAmmo);
                if (ammo != shownFreeAmmo || maxAmmo != shownFreeMaxAmmo)
                {
                    shownFreeAmmo = ammo;
                    shownFreeMaxAmmo = maxAmmo;
                    freeAmmoLabel.text = $"{ammo} / {maxAmmo}";
                    freeAmmoLabel.style.color = ammo <= 1 ? PipFinal : Color.white;
                    for (int i = 0; i < MaxFreePips; i++)
                    {
                        if (i >= maxAmmo)
                        {
                            freeAmmoPips[i].style.display = DisplayStyle.None;
                            continue;
                        }
                        freeAmmoPips[i].style.display = DisplayStyle.Flex;
                        bool loaded = i < ammo;
                        freeAmmoPips[i].style.backgroundColor = !loaded ? PipEmpty : (ammo == 1 ? PipFinal : PipLoaded);
                    }
                }
            }

            if (cachedSwitchHintVer != settingsVersion || cachedSwitchHintMode != modeFlag)
            {
                cachedSwitchHintVer = settingsVersion;
                cachedSwitchHintMode = modeFlag;
                string switchHint;
                if (isMasterCat)
                {
                    switchHint = BuildCatCardHint(settings);
                }
                else
                {
                    string switchKey = settings.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon).FormatShort();
                    if (string.IsNullOrEmpty(switchKey)) switchKey = "Q";
                    if (knifeEquipped)
                    {
                        string inspectKey = settings.GetFirstPersonBind(FirstPersonBinding.InspectWeapon).FormatShort();
                        switchHint = string.IsNullOrEmpty(inspectKey)
                            ? $"{switchKey} — Револьвер"
                            : $"{switchKey} — Револьвер   ·   {inspectKey} — Осмотр";
                    }
                    else
                    {
                        switchHint = $"{switchKey} — Нож";
                    }
                }
                if (switchHint != shownFreeSwitchHint)
                {
                    shownFreeSwitchHint = switchHint;
                    freeSwitchHintLabel.text = switchHint;
                }
            }

            int speed = Mathf.Max(0, Mathf.RoundToInt(speedUnit.CurrentMoveSpeed));
            if (speed != shownFreeSpeed)
            {
                shownFreeSpeed = speed;
                freeSpeedLabel.text = FormatSpeedCard(speed);
            }
            int speedTier = ComputeSpeedTier(speed);
            if (speedTier != shownFreeSpeedTier)
            {
                shownFreeSpeedTier = speedTier;
                Color textCol = speedTier == 3 ? SpeedMaxText
                    : speedTier == 2 ? SpeedCyanText
                    : speedTier == 1 ? SpeedAmberText
                    : SpeedSlateText;
                Color borderCol = speedTier == 3 ? SpeedMaxBorder
                    : speedTier == 2 ? SpeedCyanBorder
                    : speedTier == 1 ? SpeedAmberBorder
                    : SpeedSlateBorder;
                Color bgCol = speedTier == 3 ? SpeedMaxBg
                    : speedTier == 2 ? SpeedCyanBg
                    : speedTier == 1 ? SpeedAmberBg
                    : SpeedSlateBg;
                freeSpeedLabel.style.color = textCol;
                freeSpeedPill.style.backgroundColor = bgCol;
                HudChrome.BorderColor(freeSpeedPill, borderCol);
            }
        }

        void UpdateReticleTelemetry(Unit own, IAmmoDrumAbility ammoDrum, bool knifeEquipped, bool show)
        {
            if (!show)
            {
                if (reticleTelemetryVisible || reticleAmmoVisible)
                    ClearReticleTelemetry(markDirty: true);
                return;
            }

            if (!reticleTelemetryVisible)
            {
                reticleTelemetryVisible = true;
                reticleSpeedLabel.style.display = DisplayStyle.Flex;
            }

            bool wantArc = !knifeEquipped && ammoDrum != null;
            int nextMax = wantArc ? Mathf.Clamp(ammoDrum.MaxAmmo, 1, MaxFreePips) : 0;
            int nextAmmo = wantArc ? Mathf.Clamp(ammoDrum.Ammo, 0, nextMax) : 0;
            if (wantArc != reticleAmmoVisible || nextAmmo != reticleAmmo || nextMax != reticleMaxAmmo)
            {
                reticleAmmoVisible = wantArc;
                reticleAmmo = nextAmmo;
                reticleMaxAmmo = nextMax;
                reticleLayer.MarkDirtyRepaint();
            }

            float speedOffsetY = wantArc ? 35f : 25f;
            if (Mathf.Abs(speedOffsetY - shownReticleSpeedOffsetY) > 0.25f)
            {
                shownReticleSpeedOffsetY = speedOffsetY;
                reticleSpeedLabel.style.translate = new StyleTranslate(new Translate(Length.Percent(-50f), speedOffsetY));
            }
            SetPromptOffsetY(wantArc ? 54f : 44f);

            int speed = Mathf.Max(0, Mathf.RoundToInt(own.CurrentMoveSpeed));
            if (speed != shownReticleSpeed)
            {
                shownReticleSpeed = speed;
                reticleSpeedLabel.text = FormatSpeedInt(speed);
            }
            int speedTier = ComputeSpeedTier(speed);
            if (speedTier != shownReticleSpeedTier)
            {
                shownReticleSpeedTier = speedTier;
                reticleSpeedLabel.style.color = speedTier == 3 ? SpeedMaxText
                    : speedTier == 2 ? SpeedCyanText
                    : speedTier == 1 ? SpeedAmberText
                    : ReticleSpeedBaseCol;
            }
        }

        void DrawReticleAmmoArc(HudMeshBuilder mb, Vector2 c)
        {
            if (!reticleAmmoVisible || reticleMaxAmmo <= 0) return;

            const float radius = 29.5f;
            const float totalSpan = 108f; // Bottom arc symmetric around 90° (144° left -> 36° right).
            const float leftEdge = 90f + totalSpan * 0.5f;
            float segSpan = totalSpan / reticleMaxAmmo;
            float gap = Mathf.Min(5.2f, segSpan * 0.28f);
            float halfGap = gap * 0.5f;

            for (int i = 0; i < reticleMaxAmmo; i++)
            {
                float segEnd = leftEdge - i * segSpan - halfGap;
                float segStart = leftEdge - (i + 1) * segSpan + halfGap;
                float sweep = segEnd - segStart;
                if (sweep <= 0f) continue;

                int segs = Mathf.Clamp(Mathf.CeilToInt(sweep / 5f), 2, 12);
                mb.AddArc(c, radius, 5.2f, segStart - 0.8f, sweep + 1.6f, ReticleAmmoOutlineCol, segs);

                bool loaded = i < reticleAmmo;
                Color col = loaded
                    ? (reticleAmmo == 1 ? PipFinal : PipLoaded)
                    : (reticleAmmo == 0 ? ReticleAmmoZeroCol : ReticleAmmoEmptyCol);
                mb.AddArc(c, radius, 2.9f, segStart, sweep, col, segs);
            }
        }
    }
}
