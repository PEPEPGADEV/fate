using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Owns the fullscreen Mystic Eyes Death-Lines post-process blend/pulse/shock state for the local
    /// Tohno Shiki player, driving <see cref="HoverOutlineRenderFeature.SetMysticEyes"/> on base Mystic Eyes
    /// and schizophrenia shocks while suppressing the red-lines screen effect in <see cref="TohnoEvolution.TrueTohno"/>.
    /// </summary>
    internal sealed class TohnoMysticEyesOverlay
    {
        float blend;
        float phase;
        float pulse;
        float shockProgress;
        float shockSpeed = 1.65f;
        bool ownsPass;

        public void ClearIfOwned()
        {
            blend = 0f;
            phase = 0f;
            pulse = 0f;
            shockProgress = 0f;
            if (ownsPass)
            {
                HoverOutlineRenderFeature.ClearMysticEyes();
                ownsPass = false;
            }
        }

        public void StepOwnUnit(
            Unit unit,
            UnitViews.Entry e,
            TohnoMysticEyesModifier mysticMod,
            bool mysticActive,
            bool castingGlassesOff,
            TohnoSchizophreniaView schizo)
        {
            if (schizo.ConsumeVisionShock(out float schizoShock))
            {
                pulse = Mathf.Max(pulse, schizoShock);
                shockProgress = 0.001f;
                shockSpeed = 1.65f;
            }

            bool showMysticLinesVisual = !TohnoShikiD.IsTrueTohno(unit);
            float mysticTarget = !showMysticLinesVisual
                ? 0f
                : (mysticActive
                    ? 1f
                    : (castingGlassesOff && unit.CastRemaining <= 0.30f ? 0.45f : 0f));
            float targetBlend = Mathf.Max(mysticTarget, schizo.SchizoVisionBlend);
            float rate = targetBlend > blend ? 3.8f : 3.2f;
            float udt = Time.unscaledDeltaTime;
            blend = Mathf.MoveTowards(blend, targetBlend, udt * rate);
            if (pulse > 0f)
                pulse = Mathf.Max(0f, pulse - udt * 1.85f);
            if (shockProgress > 0f)
            {
                shockProgress += udt * shockSpeed;
                if (shockProgress >= 1f)
                    shockProgress = 0f;
            }

            if (blend > 0.001f)
            {
                phase += udt;
                float strain = Mathf.Max(mysticMod != null ? mysticMod.VisionStrain01 : 0f, schizo.SchizoVisionStrain);
                float fallbackVis = TohnoShikiCombo.Of(unit)?.StartVisionRadius ?? TohnoShikiD.DefaultBaseVisionRadius;
                float visMeters = (mysticMod != null ? mysticMod.CurrentVisionRadius : fallbackVis) * WorldScale.MetersPerUnit;
                var focusPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                HoverOutlineRenderFeature.SetMysticEyes(
                    blend,
                    strain,
                    phase,
                    focusPos,
                    visMeters,
                    pulse,
                    shockProgress);
                ownsPass = true;
            }
            else if (ownsPass)
            {
                HoverOutlineRenderFeature.ClearMysticEyes();
                ownsPass = false;
            }
        }

        public void OnGlassesOffCue(Unit unit)
        {
            if (!TohnoShikiD.IsTrueTohno(unit))
            {
                pulse = 1f;
                shockProgress = 0.01f;
                shockSpeed = 1.65f;
                GameHud.TriggerScreenFlash(new Color(0.88f, 0.06f, 0.14f, 0.30f), new Color(0.10f, 0f, 0.02f, 0f), 0.22f);
            }
            FollowCamera.Shake(1.20f, 0.12f);
        }

        public void OnGlassesOnCue()
        {
            pulse = 0f;
            shockProgress = 0f;
            GameHud.TriggerScreenFlash(new Color(0.75f, 0.88f, 1.00f, 0.18f), new Color(0f, 0f, 0f, 0f), 0.14f);
        }

        public void OnProjectileSliceCue(Unit unit)
        {
            if (!TohnoShikiD.IsTrueTohno(unit))
            {
                pulse = Mathf.Max(pulse, 0.55f);
                shockProgress = 0.01f;
                shockSpeed = 2.60f;
            }
            FollowCamera.Shake(0.55f, 0.06f);
        }
    }
}
