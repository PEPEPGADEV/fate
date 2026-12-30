using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class HeroPanel
    {
        void CreateSecondaryResourceTrack(out VisualElement track, out GradientBar bar, out Label label)
        {
            track = null;
            bar = null;
            label = null;
            if (resourceTrack?.parent == null) return;

            track = new VisualElement { name = "secondary-resource-bar", pickingMode = PickingMode.Ignore };
            track.AddToClassList("resource-track");
            track.style.display = DisplayStyle.None;

            bar = new GradientBar();
            bar.SetColor(HudTheme.DestructionFill);
            track.Add(bar);

            label = new Label { name = "secondary-resource-label", pickingMode = PickingMode.Ignore };
            label.AddToClassList("resource-label");
            track.Add(label);

            int idx = resourceTrack.parent.IndexOf(resourceTrack);
            resourceTrack.parent.Insert(idx + 1, track);
        }

        void UpdateResourceBar(Simulation world, Unit unit)
        {
            bool isOwnerViewer = ownHero != null && unit != null && unit.Id == ownHero.Id;
            bool hideEnemySeals = isInspecting && ownHero != null && unit != null && unit.IsHostile(ownHero)
                && !(net != null && net.CanPreview);

            ResourceBarState res = default, secRes = default;
            bool hasPrimary = world != null && unit != null && world.TryGetResourceBar(unit, out res, isOwnerViewer) && res.Max > 0f
                && !(hideEnemySeals && res.Style == ResourceBarStyle.Seals);
            bool hasSecondary = hasPrimary && world.TryGetSecondaryResourceBar(unit, out secRes, isOwnerViewer) && secRes.Max > 0f
                && !(hideEnemySeals && secRes.Style == ResourceBarStyle.Seals);

            bool eye = hasPrimary && res.Style == ResourceBarStyle.Eye;
            bool madnessTick = hasPrimary && res.Style == ResourceBarStyle.Nanaya && res.Threshold2 > 0f && isOwnerViewer;
            bool customPrimary = eye || madnessTick;
            SetDisplay(eyeBar, eye ? DisplayStyle.Flex : DisplayStyle.None);
            SetDisplay(madnessBar, madnessTick ? DisplayStyle.Flex : DisplayStyle.None);
            if (resourceBar != null) SetDisplay(resourceBar, customPrimary ? DisplayStyle.None : DisplayStyle.Flex);
            if (resourceLabel != null) SetDisplay(resourceLabel, customPrimary ? DisplayStyle.None : DisplayStyle.Flex);
            if (eye)
            {
                if (hoveredMadnessBar) HideTooltip();
                madnessBar.ResetVisualState();
                if (resourceTrack != null)
                {
                    SetDisplay(resourceTrack, DisplayStyle.Flex);
                    int compactKey = resourceBar != null && resourceBar.IsVertical ? -2 : (hasSecondary ? 1 : 0);
                    if (compactKey != shownResCompact)
                    {
                        shownResCompact = compactKey;
                        resourceTrack.style.height = (resourceBar == null || !resourceBar.IsVertical) && hasSecondary ? 14f : StyleKeyword.Null;
                    }
                }
                shownResStyle = ResourceBarStyle.Eye;
                shownResTenths = -1;
                shownResAuxTenths = -1;
                eyeBar.Show(res, onlyEye: hideEnemySeals, paused: world != null && world.IsSimulationPaused);
            }
            else if (madnessTick)
            {
                if (resourceTrack != null)
                {
                    SetDisplay(resourceTrack, DisplayStyle.Flex);
                    bool fpMode = hudRoot != null && hudRoot.ClassListContains("fp-mode-hud");
                    int compactKey = fpMode ? 5 : 4;
                    if (compactKey != shownResCompact)
                    {
                        shownResCompact = compactKey;
                        resourceTrack.style.height = fpMode ? 18f : 22f;
                    }
                }
                shownResStyle = ResourceBarStyle.Nanaya;
                shownResTenths = -1;
                shownResAuxTenths = -1;
                madnessBar.Show(res, unit.Id, isTickRunning: res.TickRunning, simPaused: world != null && world.IsSimulationPaused);
            }
            else
            {
                if (hoveredMadnessBar) HideTooltip();
                madnessBar.ResetVisualState();
                ApplyResourceTrack(resourceTrack, resourceBar, resourceLabel, hasPrimary, res,
                    ref shownResStyle, ref shownResTenths, ref shownResMaxTenths, ref shownResAuxTenths, ref shownResCompact, compact: hasSecondary);
            }

            bool bloodlust = hasSecondary && secRes.Style == ResourceBarStyle.Bloodlust;
            SetDisplay(bloodlustBar, bloodlust ? DisplayStyle.Flex : DisplayStyle.None);
            if (secondaryResourceBar != null) SetDisplay(secondaryResourceBar, bloodlust ? DisplayStyle.None : DisplayStyle.Flex);
            if (secondaryResourceLabel != null) SetDisplay(secondaryResourceLabel, bloodlust ? DisplayStyle.None : DisplayStyle.Flex);
            if (bloodlust)
            {
                if (secondaryResourceTrack != null)
                {
                    SetDisplay(secondaryResourceTrack, DisplayStyle.Flex);
                    bool fpMode = hudRoot != null && hudRoot.ClassListContains("fp-mode-hud");
                    int compactKey = fpMode ? 3 : 2;
                    if (compactKey != shownSecResCompact)
                    {
                        shownSecResCompact = compactKey;
                        secondaryResourceTrack.style.height = fpMode ? 20f : 24f;
                    }
                }
                shownSecResStyle = ResourceBarStyle.Bloodlust;
                shownSecResTenths = -1;
                shownSecResAuxTenths = -1;
                bloodlustBar.Show(secRes, unit.Id, paused: world != null && world.IsSimulationPaused);
            }
            else
            {
                if (hoveredBloodlustBar) HideTooltip();
                bloodlustBar.ResetVisualState();
                ApplyResourceTrack(secondaryResourceTrack, secondaryResourceBar, secondaryResourceLabel, hasSecondary, secRes,
                    ref shownSecResStyle, ref shownSecResTenths, ref shownSecResMaxTenths, ref shownSecResAuxTenths, ref shownSecResCompact, compact: hasSecondary);
            }
        }

        static void ApplyResourceTrack(VisualElement track, GradientBar bar, Label label, bool visible, in ResourceBarState res,
            ref ResourceBarStyle shownStyle, ref int shownTenths, ref int shownMaxTenths, ref int shownAuxTenths, ref int shownCompact, bool compact)
        {
            if (track == null || bar == null || label == null) return;
            if (!visible)
            {
                SetDisplay(track, DisplayStyle.None);
                shownTenths = -1;
                shownAuxTenths = -1;
                return;
            }

            SetDisplay(track, DisplayStyle.Flex);
            int compactKey = bar.IsVertical ? -2 : (compact ? 1 : 0);
            if (compactKey != shownCompact)
            {
                shownCompact = compactKey;
                track.style.height = !bar.IsVertical && compact ? 14f : StyleKeyword.Null;
            }

            bool styleChanged = res.Style != shownStyle;
            if (styleChanged)
            {
                shownStyle = res.Style;
                var fill = res.Style == ResourceBarStyle.Overcharge ? HudTheme.OverchargeFill
                    : res.Style == ResourceBarStyle.Shin ? HudTheme.ShinFill
                    : res.Style == ResourceBarStyle.ShinActive ? HudTheme.ShinActiveFill
                    : res.Style == ResourceBarStyle.ComboFlight ? HudTheme.ComboFill
                    : res.Style == ResourceBarStyle.Seals ? HudTheme.SealsFill
                    : res.Style == ResourceBarStyle.Harmony || res.Style == ResourceBarStyle.TimedWindow ? HudTheme.HarmonyFill
                    : res.Style == ResourceBarStyle.Destruction ? HudTheme.DestructionFill
                    : res.Style == ResourceBarStyle.FightingSpirit ? HudTheme.FightingSpiritFill
                    : res.Style == ResourceBarStyle.Vengeance ? HudTheme.VengeanceFill
                    : res.Style == ResourceBarStyle.Barrier ? HudTheme.BarrierFill
                    : res.Style == ResourceBarStyle.Ink ? HudTheme.InkFill
                    : res.Style == ResourceBarStyle.PortalCharges ? HudTheme.PortalChargesFill
                    : res.Style == ResourceBarStyle.Tohno ? HudTheme.TohnoFill
                    : res.Style == ResourceBarStyle.Nanaya ? HudTheme.NanayaFill
                    : HudTheme.ManaFill;
                var reserve = res.Style == ResourceBarStyle.Seals || res.Style == ResourceBarStyle.Destruction || res.Style == ResourceBarStyle.Nanaya
                    ? new Color(0.85f, 0.24f, 0.29f, 0.35f)
                    : res.Style == ResourceBarStyle.Shin || res.Style == ResourceBarStyle.ShinActive
                        ? new Color(1f, 0.72f, 0.18f, 0.35f)
                        : res.Style == ResourceBarStyle.Harmony || res.Style == ResourceBarStyle.TimedWindow
                            ? new Color(0.22f, 0.76f, 0.64f, 0.35f)
                            : res.Style == ResourceBarStyle.FightingSpirit
                                ? new Color(0.78f, 0.85f, 0.94f, 0.38f)
                                : res.Style == ResourceBarStyle.Vengeance
                                    ? new Color(0.74f, 0.34f, 1f, 0.42f)
                                    : res.Style == ResourceBarStyle.Barrier || res.Style == ResourceBarStyle.Tohno
                                        ? new Color(0.24f, 0.55f, 0.91f, 0.38f)
                                        : res.Style == ResourceBarStyle.PortalCharges
                                            ? new Color(0.99f, 0.81f, 0.30f, 0.44f)
                                            : res.Style == ResourceBarStyle.Ink
                                                ? new Color(0.95f, 0.78f, 0.28f, 0.38f)
                                            : new Color(0.27f, 0.60f, 0.84f, 0.35f);
                bar.SetColor(fill, reserve);
            }

            float fillFrac = Mathf.Clamp01(res.Value / res.Max);
            float reserveFrac = Mathf.Clamp01(res.Reserve / res.Max);
            bar.SetFill(fillFrac, 0f, reserveFrac);
            bar.SetResourceTicks(res.Max, res.StepTick, res.Threshold1, res.Threshold2, res.Threshold3);

            int valTenths = Mathf.RoundToInt(res.Value * 10f);
            int maxTenths = Mathf.RoundToInt(res.Max * 10f);
            int auxTenths = res.Style == ResourceBarStyle.PortalCharges
                ? Mathf.RoundToInt(res.CooldownRemaining * 10f)
                : res.Style == ResourceBarStyle.Barrier
                    ? (res.Threshold1 > 0f ? 1 : 0)
                    : 0;
            if (styleChanged || valTenths != shownTenths || maxTenths != shownMaxTenths || auxTenths != shownAuxTenths)
            {
                shownTenths = valTenths;
                shownMaxTenths = maxTenths;
                shownAuxTenths = auxTenths;
                if (res.Style == ResourceBarStyle.Seals)
                {
                    label.text = $"ПЕЧАТИ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Shin || res.Style == ResourceBarStyle.ShinActive)
                {
                    string shinPrefix = res.Style == ResourceBarStyle.ShinActive ? "SHIN (心)" : "SHIN";
                    label.text = $"{shinPrefix}   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Harmony)
                {
                    label.text = $"ГАРМОНИЯ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Destruction)
                {
                    label.text = $"РАЗРУШЕНИЕ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.FightingSpirit)
                {
                    label.text = $"БОЕВОЙ ДУХ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Vengeance)
                {
                    label.text = $"МЕСТЬ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Barrier)
                {
                    string barPrefix = res.Threshold1 > 0f ? "БАРЬЕР (СЛОМАН)" : "БАРЬЕР";
                    label.text = $"{barPrefix}   {Mathf.CeilToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Ink)
                {
                    label.text = $"ЧЕРНИЛА   {Mathf.FloorToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.PortalCharges)
                {
                    int cur = Mathf.RoundToInt(res.Value);
                    int max = Mathf.RoundToInt(res.Max);
                    label.text = auxTenths > 0 && cur < max
                        ? $"ВХОД В ПОРТАЛ   {cur} / {max}  ({auxTenths / 10f:0.0} с)"
                        : $"ВХОД В ПОРТАЛ   {cur} / {max}";
                }
                else if (res.Style == ResourceBarStyle.Tohno)
                {
                    label.text = $"ТОНО   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.Nanaya)
                {
                    label.text = $"НАНАЯ   {Mathf.RoundToInt(res.Value)} / {Mathf.RoundToInt(res.Max)}";
                }
                else if (res.Style == ResourceBarStyle.TimedWindow)
                {
                    label.text = $"ЗАЦЕП   {valTenths / 10f:0.0} / {maxTenths / 10f:0.#} с";
                }
                else
                {
                    string prefix = res.Style == ResourceBarStyle.ComboFlight ? "ПОЛЁТ"
                        : res.Style == ResourceBarStyle.Overcharge ? "КОМБО-ЗАРЯД" : "ЗАРЯД";
                    label.text = $"{prefix}   {valTenths / 10f:0.0} / {maxTenths / 10f:0.#}";
                }
            }
        }
    }
}
