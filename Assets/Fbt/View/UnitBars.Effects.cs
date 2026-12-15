using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const int MaxOverheadFpEffects = 8;

        static readonly string[] TenthStrings = BuildTenthStrings();
        static readonly string[] IntStrings = BuildIntStrings();

        static string[] BuildTenthStrings()
        {
            var arr = new string[101]; // 0.0 .. 10.0
            for (int i = 0; i < arr.Length; i++)
                arr[i] = (i * 0.1f).ToString("0.#");
            return arr;
        }

        static string[] BuildIntStrings()
        {
            var arr = new string[121]; // 0 .. 120
            for (int i = 0; i < arr.Length; i++)
                arr[i] = i.ToString();
            return arr;
        }

        sealed class OverheadEffectChip
        {
            public VisualElement Root;
            public VisualElement Icon;
            public Label Glyph;
            public HeroPanel.RadialSweep Sweep;
            public Label Badge;
            public string Key;
            public float PeakRemaining;
            public Texture2D ShownIcon;
            public string ShownGlyph;
            public string ShownBadge;
            public int ShownTimeKey = int.MinValue;
            public HudBuffKind ShownKind = (HudBuffKind)255;
        }

        sealed partial class Bar
        {
            public VisualElement FpEffectsRow;
            public OverheadEffectChip[] FpEffects;
            public bool ShownFirstPerson;
        }

        readonly List<HudBuffInfo> fpEffectBuffer = new List<HudBuffInfo>(12);

        static void EnsureFirstPersonEffectsRow(Bar bar)
        {
            if (bar.FpEffectsRow != null) return;

            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("world-fp-effects");
            row.style.display = DisplayStyle.None;

            var chips = new OverheadEffectChip[MaxOverheadFpEffects];
            for (int i = 0; i < MaxOverheadFpEffects; i++)
            {
                var chipRoot = new VisualElement { pickingMode = PickingMode.Ignore };
                chipRoot.AddToClassList("world-fp-fx");
                chipRoot.style.display = DisplayStyle.None;

                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("world-fp-fx-icon");
                chipRoot.Add(icon);

                var glyph = new Label { pickingMode = PickingMode.Ignore };
                glyph.AddToClassList("world-fp-fx-glyph");
                chipRoot.Add(glyph);

                var sweep = new HeroPanel.RadialSweep { pickingMode = PickingMode.Ignore };
                sweep.AddToClassList("world-fp-fx-sweep");
                chipRoot.Add(sweep);

                var badge = new Label { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("world-fp-fx-badge");
                badge.style.display = DisplayStyle.None;
                chipRoot.Add(badge);

                row.Add(chipRoot);
                chips[i] = new OverheadEffectChip
                {
                    Root = chipRoot,
                    Icon = icon,
                    Glyph = glyph,
                    Sweep = sweep,
                    Badge = badge,
                };
            }

            bar.FpEffectsRow = row;
            bar.FpEffects = chips;
            bar.Root.Insert(0, row);
        }

        static void HideFirstPersonEffects(Bar bar)
        {
            if (bar.ShownFirstPerson)
            {
                bar.ShownFirstPerson = false;
                HudChrome.SetClass(bar.Root, "world-fp-bar", false);
            }
            if (bar.FpEffectsRow == null) return;
            SetDisplay(bar.FpEffectsRow, DisplayStyle.None);
            var chips = bar.FpEffects;
            for (int i = 0; i < chips.Length; i++)
            {
                chips[i].Key = null;
                chips[i].PeakRemaining = 0f;
                SetDisplay(chips[i].Root, DisplayStyle.None);
            }
        }

        void UpdateFirstPersonEffects(Bar bar, Simulation sim, Unit own, Unit unit, bool inFirstPerson)
        {
            if (bar.ShownFirstPerson != inFirstPerson)
            {
                bar.ShownFirstPerson = inFirstPerson;
                HudChrome.SetClass(bar.Root, "world-fp-bar", inFirstPerson);
            }
            if (!inFirstPerson || sim == null || unit == null || unit.Kind == UnitKind.Ward)
            {
                if (bar.FpEffectsRow != null)
                    SetDisplay(bar.FpEffectsRow, DisplayStyle.None);
                return;
            }

            HudModifiers.Collect(sim, unit, fpEffectBuffer, includeTooltipText: false, viewer: own);
            if (fpEffectBuffer.Count == 0)
            {
                if (bar.FpEffectsRow != null)
                    SetDisplay(bar.FpEffectsRow, DisplayStyle.None);
                return;
            }

            EnsureFirstPersonEffectsRow(bar);
            int shown = 0;
            var chips = bar.FpEffects;
            for (int i = 0; i < fpEffectBuffer.Count && shown < chips.Length; i++)
            {
                var info = fpEffectBuffer[i];
                if (info.Key == "ward-lifetime" && own != null && unit.Team != own.Team)
                    continue;

                var chip = chips[shown++];
                SetDisplay(chip.Root, DisplayStyle.Flex);
                if (chip.Key != info.Key)
                {
                    chip.Key = info.Key;
                    chip.PeakRemaining = info.Remaining;
                }
                else if (info.Remaining > chip.PeakRemaining)
                {
                    chip.PeakRemaining = info.Remaining;
                }

                if (chip.ShownKind != info.Kind)
                {
                    chip.ShownKind = info.Kind;
                    HudChrome.SetClass(chip.Root, "kind-shield", info.Kind == HudBuffKind.Shield);
                    HudChrome.SetClass(chip.Root, "kind-parry", info.Kind == HudBuffKind.Parry);
                    HudChrome.SetClass(chip.Root, "kind-ready", info.Kind == HudBuffKind.Ready);
                    HudChrome.SetClass(chip.Root, "kind-cooldown", info.Kind == HudBuffKind.Cooldown);
                    HudChrome.SetClass(chip.Root, "kind-debuff", info.Kind == HudBuffKind.Debuff);
                }

                if (chip.ShownIcon != info.Icon)
                {
                    chip.ShownIcon = info.Icon;
                    chip.Icon.style.backgroundImage = info.Icon != null
                        ? new StyleBackground(info.Icon)
                        : new StyleBackground(StyleKeyword.None);
                }

                string label;
                if (!string.IsNullOrEmpty(info.Badge))
                {
                    chip.ShownTimeKey = int.MinValue;
                    label = info.Badge;
                }
                else if (info.Remaining >= 10f)
                {
                    int sec = Mathf.CeilToInt(info.Remaining);
                    int timeKey = 10000 + sec;
                    if (chip.ShownTimeKey == timeKey)
                    {
                        label = chip.ShownBadge;
                    }
                    else
                    {
                        chip.ShownTimeKey = timeKey;
                        label = (uint)sec < (uint)IntStrings.Length ? IntStrings[sec] : sec.ToString();
                    }
                }
                else if (info.Remaining > 0.05f)
                {
                    int tenths = Mathf.RoundToInt(info.Remaining * 10f);
                    if (chip.ShownTimeKey == tenths)
                    {
                        label = chip.ShownBadge;
                    }
                    else
                    {
                        chip.ShownTimeKey = tenths;
                        label = (uint)tenths < (uint)TenthStrings.Length
                            ? TenthStrings[tenths]
                            : info.Remaining.ToString("0.#");
                    }
                }
                else
                {
                    chip.ShownTimeKey = -1;
                    label = "";
                }
                if (chip.ShownBadge != label)
                {
                    chip.ShownBadge = label;
                    chip.Badge.text = label;
                    SetDisplay(chip.Badge, string.IsNullOrEmpty(label) ? DisplayStyle.None : DisplayStyle.Flex);
                }

                string glyph = info.Icon == null && string.IsNullOrEmpty(label) ? (info.Glyph ?? "") : "";
                if (chip.ShownGlyph != glyph)
                {
                    chip.ShownGlyph = glyph;
                    chip.Glyph.text = glyph;
                }

                float sweep = info.Fraction >= 0f ? info.Fraction
                    : info.Remaining > 0f && chip.PeakRemaining > 0f ? Mathf.Clamp01(info.Remaining / chip.PeakRemaining)
                    : 0f;
                chip.Sweep.SetFraction(sweep, info.Kind == HudBuffKind.Debuff || info.Kind == HudBuffKind.Cooldown);
            }

            for (int i = shown; i < chips.Length; i++)
            {
                chips[i].Key = null;
                chips[i].PeakRemaining = 0f;
                SetDisplay(chips[i].Root, DisplayStyle.None);
            }
            SetDisplay(bar.FpEffectsRow, shown > 0 ? DisplayStyle.Flex : DisplayStyle.None);
        }
    }
}
