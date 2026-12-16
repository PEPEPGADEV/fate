using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const float RuleMarkPopDuration = 0.24f;
        const float RuleMarkRiseTime = 0.14f;
        static readonly Color RuleMarkBorderBase = HudTheme.Hex(0xB855FF);
        static readonly Color RuleMarkBorderBright = HudTheme.Hex(0xE0A8FF);

        sealed partial class Bar
        {
            public VisualElement RuleMarkRow;
            public VisualElement RuleMarkFrame;
            public VisualElement RuleMarkIcon;
            public Texture2D ShownRuleMarkIcon;
            public bool RuleMarkActive;
            public float RuleMarkPopElapsed;
            public float RuleMarkPulsePhase;
            public float ShownRuleMarkScale = -1f;
            public int ShownRuleMarkPulseBucket = -1;
        }

        Texture2D activeRoundRuleIcon;
        float activeRoundRuleRemaining;
        bool roundRulePrepared;

        static void InitRoundRuleMark(Bar bar)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("world-rule-mark-row");
            row.style.display = DisplayStyle.None;

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
            frame.AddToClassList("world-rule-mark");

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("world-rule-mark-icon");

            frame.Add(icon);
            row.Add(frame);
            bar.Root.Insert(0, row);

            bar.RuleMarkRow = row;
            bar.RuleMarkFrame = frame;
            bar.RuleMarkIcon = icon;
        }

        void ClearActiveRoundRule()
        {
            activeRoundRuleIcon = null;
            activeRoundRuleRemaining = 0f;
        }

        void CollectActiveRoundRule(Simulation world, Simulation remote, Unit own)
        {
            ClearActiveRoundRule();
            if (world == null) return;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var predicted = units[i];
                if (predicted == null || predicted.Kind != UnitKind.Hero || predicted.Abilities.Count == 0) continue;
                var source = ResolveDrawnUnit(world, remote, own, predicted, out var sim);
                if (source == null) continue;

                var abilities = source.Abilities;
                for (int a = 0; a < abilities.Count; a++)
                {
                    var ab = abilities[a];
                    if (!(ab is IRoundRuleAbility rule)
                        || !rule.TryGetRoundRuleState(sim, source, out var s)
                        || !s.TalentUnlocked || !s.IsActive || !(s.ActiveRemaining > 0f))
                        continue;

                    var icon = AbilityVisual.For(ab, source)?.RoundRuleActiveMarkIconTexture;
                    if (icon == null) continue;
                    if (activeRoundRuleIcon == null || s.ActiveRemaining > activeRoundRuleRemaining)
                    {
                        activeRoundRuleIcon = icon;
                        activeRoundRuleRemaining = s.ActiveRemaining;
                    }
                }
            }
        }

        static void HideRoundRuleMark(Bar bar)
        {
            if (bar.RuleMarkRow == null) return;
            bar.RuleMarkActive = false;
            bar.RuleMarkPopElapsed = 0f;
            bar.RuleMarkPulsePhase = 0f;
            bar.ShownRuleMarkScale = -1f;
            bar.ShownRuleMarkPulseBucket = -1;
            SetDisplay(bar.RuleMarkRow, DisplayStyle.None);
        }

        void UpdateRoundRuleMark(Bar bar, Simulation world, Simulation remote, Unit own, Unit unit, float dt)
        {
            if (bar.RuleMarkRow == null) return;
            if (!roundRulePrepared)
                CollectActiveRoundRule(world, remote, own);

            bool show = unit != null && unit.Kind == UnitKind.Hero && activeRoundRuleIcon != null;
            if (!show)
            {
                if (bar.RuleMarkActive) HideRoundRuleMark(bar);
                else SetDisplay(bar.RuleMarkRow, DisplayStyle.None);
                return;
            }

            if (!bar.RuleMarkActive)
            {
                bar.RuleMarkActive = true;
                bar.RuleMarkPopElapsed = 0f;
                bar.RuleMarkPulsePhase = 0f;
                bar.ShownRuleMarkScale = -1f;
                bar.ShownRuleMarkPulseBucket = -1;
            }
            else if (dt > 0f)
            {
                bar.RuleMarkPopElapsed = Mathf.Min(RuleMarkPopDuration, bar.RuleMarkPopElapsed + dt);
                bar.RuleMarkPulsePhase = Mathf.Repeat(bar.RuleMarkPulsePhase + dt * 6.0f, Mathf.PI * 2f);
            }

            if (bar.ShownRuleMarkIcon != activeRoundRuleIcon)
            {
                bar.ShownRuleMarkIcon = activeRoundRuleIcon;
                bar.RuleMarkIcon.style.backgroundImage = new StyleBackground(activeRoundRuleIcon);
            }

            float scale = 1f;
            if (bar.RuleMarkPopElapsed < RuleMarkPopDuration)
            {
                if (bar.RuleMarkPopElapsed < RuleMarkRiseTime)
                {
                    float u = bar.RuleMarkPopElapsed / RuleMarkRiseTime;
                    float eased = 1f - (1f - u) * (1f - u);
                    scale = Mathf.Lerp(0.55f, 1.14f, eased);
                }
                else
                {
                    float u = (bar.RuleMarkPopElapsed - RuleMarkRiseTime) / (RuleMarkPopDuration - RuleMarkRiseTime);
                    float eased = u * u * (3f - 2f * u);
                    scale = Mathf.Lerp(1.14f, 1.0f, eased);
                }
            }
            if (Mathf.Abs(scale - bar.ShownRuleMarkScale) > 0.004f)
            {
                bar.ShownRuleMarkScale = scale;
                bar.RuleMarkFrame.style.scale = new Scale(new Vector2(scale, scale));
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(bar.RuleMarkPulsePhase);
            int bucket = Mathf.RoundToInt(pulse * 24f);
            if (bucket != bar.ShownRuleMarkPulseBucket)
            {
                bar.ShownRuleMarkPulseBucket = bucket;
                HudChrome.BorderColor(bar.RuleMarkFrame, Color.Lerp(RuleMarkBorderBase, RuleMarkBorderBright, bucket / 24f));
            }

            SetDisplay(bar.RuleMarkRow, DisplayStyle.Flex);
        }
    }
}
