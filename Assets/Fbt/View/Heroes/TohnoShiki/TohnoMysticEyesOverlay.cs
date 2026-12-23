using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Owns the fullscreen Mystic Eyes Death-Lines post-process blend/pulse/shock state for the local
    /// Tohno Shiki player, driving <see cref="HoverOutlineRenderFeature.SetMysticEyes"/> on base Mystic Eyes,
    /// schizophrenia shocks, and the brief activation/slice wavefront pulse in <see cref="TohnoEvolution.TrueTohno"/>
    /// / <see cref="TohnoEvolution.Satsujinki"/> (while keeping persistent screen lines off in upgraded forms).
    /// </summary>
    internal sealed class TohnoMysticEyesOverlay
    {
        float blend;
        float chromatic;
        float derealization;
        float lensCrack;
        float anemia;
        float eclipse;
        float phase;
        float pulse;
        float shockProgress;
        float shockSpeed = 1.65f;
        bool ownsPass;
        static float voidThreatIntensity01;

        internal static void SetVoidThreatIntensity(float threat01) =>
            voidThreatIntensity01 = Mathf.Clamp01(threat01);

        public void ClearIfOwned()
        {
            blend = 0f;
            chromatic = 0f;
            derealization = 0f;
            lensCrack = 0f;
            anemia = 0f;
            eclipse = 0f;
            phase = 0f;
            pulse = 0f;
            shockProgress = 0f;
            voidThreatIntensity01 = 0f;
            if (ownsPass)
            {
                HoverOutlineRenderFeature.ClearMysticEyes();
                ownsPass = false;
            }
        }

        public void StepOwnUnit(
            Simulation world,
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

            bool inVoidTrial = TohnoShikiD.IsVoidTrialActive(unit);
            bool isTrueTohno = TohnoShikiD.HasTrueTohnoPowers(unit);
            bool showMysticLinesVisual = !isTrueTohno || inVoidTrial;
            float mysticMax = isTrueTohno && inVoidTrial ? 0.65f : 1f;
            float mysticTarget = !showMysticLinesVisual
                ? 0f
                : (mysticActive
                    ? mysticMax
                    : (castingGlassesOff && unit.CastRemaining <= 0.30f ? 0.45f * mysticMax : 0f));
            float targetBlend = Mathf.Max(mysticTarget, schizo.SchizoVisionBlend);
            float targetChroma = Mathf.Clamp01(schizo.SchizoChromaticShift);
            float voidModStrain = mysticMod != null ? mysticMod.VisionStrain01 : 0f;
            float voidThreat = inVoidTrial ? voidThreatIntensity01 : 0f;
            bool voidGlassesOn = inVoidTrial && !mysticActive;
            bool voidEyesOnCd = voidGlassesOn && (TohnoShikiCombo.Of(unit)?.CooldownRemaining ?? 0f) > 0.05f;
            float targetDereal = voidGlassesOn
                ? Mathf.Clamp01(0.48f + 0.26f * voidModStrain + 0.26f * voidThreat)
                : (inVoidTrial ? 0f : Mathf.Clamp01(schizo.SchizoDerealization));
            float targetLensCrack = voidGlassesOn
                ? Mathf.Clamp01(0.20f + 0.34f * voidModStrain + 0.46f * voidThreat + (voidEyesOnCd ? 0.22f : 0f))
                : ((inVoidTrial || mysticActive) ? 0f : Mathf.Clamp01(schizo.SchizoLensCrack));
            float targetAnemia = voidGlassesOn
                ? Mathf.Clamp01(voidThreat > 0.42f ? (voidThreat - 0.42f) * 0.68f : 0f)
                : (inVoidTrial ? 0f : Mathf.Clamp01(schizo.SchizoAnemia));
            float targetEclipse = inVoidTrial ? 0f : Mathf.Clamp01(schizo.SchizoBloodEclipse);
            float rate = targetBlend > blend ? 3.8f : 3.2f;
            float udt = Time.unscaledDeltaTime;
            blend = Mathf.MoveTowards(blend, targetBlend, udt * rate);
            chromatic = Mathf.MoveTowards(chromatic, targetChroma, udt * (targetChroma > chromatic ? 5.2f : 4.2f));
            derealization = Mathf.MoveTowards(derealization, targetDereal, udt * (targetDereal > derealization ? 1.8f : 2.6f));
            lensCrack = Mathf.MoveTowards(lensCrack, targetLensCrack, udt * (targetLensCrack > lensCrack ? 2.4f : 4.5f));
            anemia = Mathf.MoveTowards(anemia, targetAnemia, udt * (targetAnemia > anemia ? 2.8f : 5.5f));
            eclipse = Mathf.MoveTowards(eclipse, targetEclipse, udt * (targetEclipse > eclipse ? 2.6f : 3.2f));
            if (pulse > 0f)
                pulse = Mathf.Max(0f, pulse - udt * 1.85f);
            if (shockProgress > 0f)
            {
                shockProgress += udt * shockSpeed;
                if (shockProgress >= 1f)
                    shockProgress = 0f;
            }

            if (blend > 0.001f || (pulse > 0.001f && shockProgress > 0.001f) || chromatic > 0.001f || derealization > 0.001f || lensCrack > 0.001f || anemia > 0.001f || eclipse > 0.001f)
            {
                phase += udt;
                float modStrain = mysticMod != null ? mysticMod.VisionStrain01 : 0f;
                float voidStrain = inVoidTrial ? Mathf.Clamp01(0.14f + modStrain * 0.72f) : 0f;
                float strain = Mathf.Max(voidStrain, modStrain, schizo.SchizoVisionStrain);
                float livePulse = pulse;
                if (inVoidTrial && mysticActive && modStrain > 0.35f)
                {
                    float lowWave = 0.5f + 0.5f * Mathf.Sin(phase * Mathf.Lerp(4.2f, 10.5f, modStrain));
                    livePulse = Mathf.Max(livePulse, lowWave * (modStrain - 0.35f) * 0.65f);
                }
                float fallbackVis = TohnoShikiCombo.Of(unit)?.StartVisionRadius ?? TohnoShikiD.DefaultBaseVisionRadius;
                float modVis = mysticMod != null ? mysticMod.CurrentVisionRadius : fallbackVis;
                float worldVis = world != null ? world.GetUnitVision(unit).Radius : 0f;
                float visMeters = (worldVis > 1f ? worldVis : modVis) * WorldScale.MetersPerUnit;
                var focusPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                HoverOutlineRenderFeature.SetMysticEyes(
                    blend,
                    strain,
                    phase,
                    focusPos,
                    visMeters,
                    livePulse,
                    shockProgress,
                    chromatic,
                    derealization,
                    lensCrack,
                    anemia,
                    eclipse);
                ownsPass = true;
            }
            else if (ownsPass)
            {
                HoverOutlineRenderFeature.ClearMysticEyes();
                ownsPass = false;
            }
        }

        public void StepSatsujinkiAwakening(
            Simulation world,
            Unit unit,
            UnitViews.Entry e,
            in SatsujinkiAwakeningSample sample,
            float shockPulse,
            float shockProg,
            float udt)
        {
            if (!sample.InProc || sample.ProcEnvelope01 <= 0.001f)
            {
                ClearIfOwned();
                return;
            }

            blend = Mathf.Clamp01(sample.EyesIntensity01);
            chromatic = Mathf.Clamp01(sample.Chromatic01);
            derealization = Mathf.Clamp01(sample.SchizoDereal01);
            lensCrack = Mathf.Clamp01(sample.LensCrack01);
            anemia = 0f;
            eclipse = 0f;
            pulse = Mathf.Clamp01(shockPulse);
            shockProgress = Mathf.Clamp01(shockProg);
            phase += udt;

            float strain = Mathf.Clamp01((0.36f + 0.64f * sample.Madness01) * sample.ProcEnvelope01);
            float visMeters = TohnoShikiD.DefaultBaseVisionRadius * WorldScale.MetersPerUnit;
            var focusPos = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            HoverOutlineRenderFeature.SetMysticEyes(
                blend,
                strain,
                phase,
                focusPos,
                visMeters,
                pulse,
                shockProgress,
                chromatic,
                derealization,
                lensCrack,
                anemia: 0f,
                eclipse: 0f,
                combinedSchizo: sample.ProcEnvelope01);
            ownsPass = true;
        }

        public void OnGlassesOffCue(Unit unit)
        {
            pulse = 1f;
            shockProgress = 0.01f;
            shockSpeed = 1.65f;
            GameHud.TriggerScreenFlash(new Color(0.88f, 0.06f, 0.14f, 0.30f), new Color(0.10f, 0f, 0.02f, 0f), 0.22f);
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
            pulse = Mathf.Max(pulse, 0.55f);
            shockProgress = 0.01f;
            shockSpeed = 2.60f;
            FollowCamera.Shake(0.55f, 0.06f);
        }
    }
}
