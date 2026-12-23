using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Moonlit nocturnal staging &amp; procedural anime ribbon VFX for <see cref="TohnoLastArcMovieChoreography"/>
    /// inside the real 3D Tohno Mansion Grand Foyer (<c>ZonesExtra/mansion</c>):
    /// <list type="bullet">
    /// <item>Stage origin dead-center on the burgundy foyer carpet directly before the 24-step Grand Staircase and 2-tier Golden Chandelier.</item>
    /// <item>Grim nocturnal moonlit chiaroscuro lighting rig (backlit silver-blue moonlight from the North Arched Lunette, local short-range hero fill, dedicated rim/crimson separation light, subtle candle-ember chandelier bulbs, cooled midnight plaster).</item>
    /// <item>Procedural 512×512 Full Moon + cratered lunar surface + drifting nocturnal clouds placed cleanly behind the real 3D mullions of the Grand Central Window &amp; Semicircular Arched Lunette.</item>
    /// <item>Local-only gothic coffered ceiling &amp; beams, volumetric diagonal moonbeams, moonlight floor reflection pool, drifting lunar dust motes, and height-responsive soft elliptical contact shadows grounding both duelists.</item>
    /// <item>Procedural 3D crisp white curved spin-smear arcs (Image 1) and dual-layer blazing horizontal knife-launch streak (Image 2).</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoMansionMovieStage
    {
        internal static readonly Vector3 StageOrigin = new Vector3(0f, 2.576f, -243.60f);

        const float MansionCx = 0f;
        const float MansionCz = -240f;
        const float FoyerY0 = 2.56f;
        const float FoyerY2 = 5.76f;
        const int DustCount = 72;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        static readonly int MapNightShareId = Shader.PropertyToID("_MapNightShare");
        static readonly int MadnessParamsId = Shader.PropertyToID("_FbtMadnessParams");
        static readonly int MadnessHeroPosId = Shader.PropertyToID("_FbtMadnessHeroPos");
        static readonly int MadnessLampPosId = Shader.PropertyToID("_FbtMadnessLampPos");

        static Mesh sharedQuadMesh;
        static Mesh sharedCeilingPlasterMesh;
        static Mesh sharedCeilingBeamMesh;
        static Mesh sharedLunarLunetteMesh;
        static Mesh sharedLunarLowerMesh;
        static Texture2D sharedMoonbeamTex;
        static Texture2D sharedMoonGlowTex;
        static Texture2D sharedLunarWindowTex;
        static Texture2D sharedShadowTex;
        static Texture2D sharedDustTex;
        static Texture2D sharedRibbonTex;
        static Texture2D sharedStarGlintTex;
        static Material sharedCeilingPlasterMat;
        static Material sharedCeilingBeamMat;
        static Material sharedLunarWindowMat;
        static Material sharedMoonbeamMat;
        static Material sharedMoonGlowMat;
        static Material sharedShadowMat;
        static Material sharedDustMat;
        static Material sharedSpinArcMat;
        static Material sharedKnifeStreakMat;
        static Material sharedStarGlintMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        struct SavedDirLight
        {
            public Light Light;
            public bool Enabled;
        }

        struct SavedMansionLight
        {
            public Light Light;
            public float OriginalIntensity;
        }

        struct SavedMansionEmissive
        {
            public Renderer Renderer;
            public Color BaseColor;
            public Color EmissionColor;
        }

        struct DustSpec
        {
            public Vector3 BaseOffset;
            public float Size;
            public float Speed;
            public float Phase;
            public float Sway;
            public float BaseAlpha;
        }

        GameObject rootGo;
        Light moonKeyDirLight;
        Light heroFillPointLight;
        Light rimAccentPointLight;
        Light knifePointLight;
        Light lunettePointLight;
        Light foyerMoonBounceLight;
        Light chandelierGoldLight;
        Light heroMoonSpotLight;

        GameObject moonbeamsRoot;
        MeshRenderer[] moonbeamRenderers;
        MeshRenderer heroMoonBeamOuter;
        MeshRenderer heroMoonBeamCore;
        MeshRenderer heroMoonPoolRenderer;
        MeshRenderer lunetteGlowRenderer;
        MeshRenderer floorMoonPoolRenderer;
        MeshRenderer lunarWindowUpperRenderer;
        MeshRenderer lunarWindowLowerRenderer;
        MeshRenderer nanayaShadowRenderer;
        MeshRenderer tohnoShadowRenderer;
        MeshRenderer bladeGlintRenderer;

        GameObject dustGo;
        Mesh dustMesh;
        DustSpec[] dustSpecs;
        Vector3[] dustVerts;
        Vector2[] dustUvs;
        Color[] dustColors;
        int[] dustTris;

        // Crisp procedural MBAACC Image-1 white curved spin-smear arcs around Nanaya
        GameObject spinArcsGo;
        Mesh spinArcsMesh;
        Vector3[] arcVerts;
        Vector2[] arcUvs;
        Color[] arcColors;
        int[] arcTris;

        // Dual-layer procedural MBAACC Image-2 razor horizontal white-silver knife lance streak (core + ice-silver halo)
        GameObject knifeStreakGo;
        Mesh knifeStreakMesh;

        // Crisp procedural MBAACC Image-2 horizontal anime velocity/whirlwind streaks (zero smoky blobs)
        GameObject whirlStreaksGo;
        Mesh whirlStreaksMesh;
        Vector3[] whirlVerts;
        Vector2[] whirlUvs;
        Color[] whirlColors;
        int[] whirlTris;

        // Crisp anime dual-ring + radial-spark impact shockwave for Tohno's mid-air blade catch
        GameObject catchWaveGo;
        Mesh catchWaveMesh;
        Vector3[] catchWaveVerts;
        Vector2[] catchWaveUvs;
        Color[] catchWaveColors;
        int[] catchWaveTris;

        readonly TohnoMansionMovieFireRig fireRig = new TohnoMansionMovieFireRig();
        MaterialPropertyBlock propBlock;
        readonly List<SavedDirLight> savedDirLights = new List<SavedDirLight>(4);
        readonly List<SavedMansionLight> savedMansionLights = new List<SavedMansionLight>(16);
        readonly List<SavedMansionEmissive> savedMansionEmissives = new List<SavedMansionEmissive>(24);
        readonly List<Renderer> overriddenMansionRenderers = new List<Renderer>(24);
        float lastAppliedEclipse = -1f;

        bool active;
        bool atmosphereApplied;
        AmbientMode savedAmbientMode;
        Color savedAmbientLight;
        Color savedAmbientSky;
        Color savedAmbientEquator;
        Color savedAmbientGround;
        float savedReflectionIntensity;
        float savedNightShare;
        Vector4 savedMadnessParams;
        Vector4 savedMadnessHeroPos;
        Vector4 savedMadnessLampPos;
        bool savedFog;
        float animTime;

        public bool IsActive => active;

        public void SetActive(bool enable)
        {
            if (enable)
            {
                EnsureBuilt();
                if (rootGo != null && !rootGo.activeSelf)
                    rootGo.SetActive(true);
                if (!active)
                {
                    active = true;
                    animTime = 0f;
                    ApplyNocturnalAtmosphere();
                }
            }
            else
            {
                if (active)
                {
                    active = false;
                    RestoreAtmosphere();
                }
                HideSpinArcs();
                HideWhirlwindStreaks();
                HideCatchShockwave();
                HideKnifeStreak();
                HideContactShadows();
                HideBladeGlint();
                HideKnifeLight();
                HideHeroMoonSpotlight();
                fireRig.SetVisible(false);
                if (rootGo != null && rootGo.activeSelf)
                    rootGo.SetActive(false);
            }
        }

        public void Step(
            float rawDt,
            Vector3 camWorldPos,
            Vector3 camLookWorld,
            float dim01,
            float heroFillBoost,
            float crimsonAccent01 = 0f,
            float heroEclipse01 = 0f,
            Vector3? heroSpotlightWorld = null,
            float heroFadeOut01 = 0f)
        {
            if (!active || rootGo == null) return;
            animTime += Mathf.Max(0f, rawDt);

            float dim = Mathf.Clamp01(dim01);
            float fillBoost = Mathf.Clamp01(heroFillBoost);
            float crimson = Mathf.Clamp01(crimsonAccent01);
            float eclipse = Mathf.Clamp01(heroEclipse01);
            float heroKeep = 1f - Mathf.Clamp01(heroFadeOut01);
            float heroLightKeep = heroKeep * heroKeep;
            float roomKeep = 1f - eclipse;
            float envKeep = Mathf.Lerp(1.0f, 0.28f, dim) * (roomKeep * roomKeep);

            Vector3 camFwd = camLookWorld - camWorldPos;
            camFwd = camFwd.sqrMagnitude > 1e-4f ? camFwd.normalized : Vector3.forward;
            Vector3 camRight = Vector3.Cross(Vector3.up, camFwd);
            camRight = camRight.sqrMagnitude > 1e-4f ? camRight.normalized : Vector3.right;
            Vector3 camUp = Vector3.Cross(camFwd, camRight).normalized;

            if (atmosphereApplied)
            {
                // Smoky burning-mansion warm charcoal-ember ambient before eclipse -> pure pitch-black velvet in moonlight eclipse!
                Color nightAmb = new Color(0.056f, 0.022f, 0.015f, 1f);
                Color dimAmb = new Color(0.024f, 0.010f, 0.008f, 1f);
                Color baseAmb = Color.Lerp(nightAmb, dimAmb, dim);
                RenderSettings.ambientLight = Color.Lerp(baseAmb, new Color(0.0005f * heroLightKeep, 0.0008f * heroLightKeep, 0.0020f * heroLightKeep, 1f), eclipse);
                RenderSettings.reflectionIntensity = Mathf.Lerp(0.14f, 0.004f * heroLightKeep, eclipse);
                RenderSettings.fog = false;
                Shader.SetGlobalFloat(MapNightShareId, Mathf.Lerp(0.96f, 1.00f, eclipse));
                Shader.SetGlobalVector(MadnessParamsId, Vector4.zero);
                Shader.SetGlobalVector(MadnessHeroPosId, Vector4.zero);
                Shader.SetGlobalVector(MadnessLampPosId, Vector4.zero);
                UpdateMansionEclipseDimming(eclipse);
            }

            if (moonKeyDirLight != null)
            {
                // Silver-blue moonlight cutting down from the high North Lunette against the warm burning hall below:
                Vector3 moonDir = new Vector3(0.20f, -0.44f, -0.87f).normalized;
                moonKeyDirLight.transform.rotation = Quaternion.LookRotation(moonDir, Vector3.up);
                moonKeyDirLight.color = new Color(0.56f, 0.76f, 1.00f);
                moonKeyDirLight.intensity = Mathf.Lerp(0.78f, 0.36f, dim) * roomKeep * roomKeep;
            }

            Vector3 focusWorld = heroSpotlightWorld ?? camLookWorld;

            if (heroFillPointLight != null)
            {
                // Sculpted 3/4 side-key fill: warm fire-kissed neutral during the inferno -> pure icy lunar silver during eclipse!
                Vector3 normalPos = camLookWorld - camFwd * 2.55f + Vector3.up * 1.18f + camRight * 1.48f;
                normalPos.y = Mathf.Max(StageOrigin.y + 1.35f, normalPos.y);
                Vector3 eclipsePos = focusWorld - camFwd * 1.22f + Vector3.up * 1.62f + camRight * 0.42f;
                heroFillPointLight.transform.position = Vector3.Lerp(normalPos, eclipsePos, eclipse);
                Color normalCol = Color.Lerp(new Color(0.92f, 0.72f, 0.56f), new Color(0.96f, 0.84f, 0.74f), fillBoost);
                Color moonCol = new Color(0.72f, 0.86f, 1.00f);
                heroFillPointLight.color = Color.Lerp(normalCol, moonCol, eclipse);
                heroFillPointLight.range = Mathf.Lerp(7.4f, 1.82f, eclipse);
                float normalInt = Mathf.Lerp(3.4f, 6.2f, fillBoost) * Mathf.Lerp(1.0f, 0.88f, dim);
                heroFillPointLight.intensity = Mathf.Lerp(normalInt, 4.0f, eclipse) * heroLightKeep;
            }

            if (rimAccentPointLight != null)
            {
                // Dedicated rim separation light: molten amber fire-rim in the burning hall -> razor lunar silver rim in eclipse!
                Vector3 normalRim = camLookWorld + camFwd * 2.15f + Vector3.up * 1.58f - camRight * 0.65f;
                normalRim.y = Mathf.Max(StageOrigin.y + 1.55f, normalRim.y);
                Vector3 eclipseRim = focusWorld + camFwd * 0.78f + Vector3.up * 1.98f - camRight * 0.22f;
                rimAccentPointLight.transform.position = Vector3.Lerp(normalRim, eclipseRim, eclipse);
                Color fireRim = new Color(1.00f, 0.44f, 0.12f);
                Color crimsonRim = new Color(0.96f, 0.16f, 0.24f);
                Color eclipseLunarRim = new Color(0.72f, 0.90f, 1.00f);
                rimAccentPointLight.color = Color.Lerp(Color.Lerp(fireRim, crimsonRim, crimson), eclipseLunarRim, eclipse);
                rimAccentPointLight.range = Mathf.Lerp(7.6f, 1.88f, eclipse);
                float normalRimInt = Mathf.Lerp(7.0f, 12.6f, Mathf.Max(fillBoost * 0.50f, crimson));
                rimAccentPointLight.intensity = Mathf.Lerp(normalRimInt, 8.2f, eclipse) * heroLightKeep;
            }

            if (lunettePointLight != null)
            {
                float breathe = 0.94f + 0.06f * Mathf.Sin(animTime * 1.15f);
                lunettePointLight.intensity = 18.0f * envKeep * breathe;
            }

            if (foyerMoonBounceLight != null)
            {
                // Flickering volcanic amber-orange inferno bounce washing across the foyer carpet, stairs & ceiling!
                float firePulse = 0.84f + 0.11f * Mathf.Sin(animTime * 11.4f) + 0.05f * Mathf.Cos(animTime * 23.8f);
                foyerMoonBounceLight.color = new Color(1.00f, 0.34f, 0.07f);
                foyerMoonBounceLight.intensity = 11.8f * envKeep * firePulse;
            }

            if (chandelierGoldLight != null)
            {
                float flicker = 0.95f + 0.05f * Mathf.Sin(animTime * 3.1f + 0.7f);
                chandelierGoldLight.intensity = 3.8f * envKeep * flicker;
            }

            if (moonbeamRenderers != null)
            {
                for (int i = 0; i < moonbeamRenderers.Length; i++)
                {
                    var mr = moonbeamRenderers[i];
                    if (mr == null) continue;
                    float sway = 0.92f + 0.08f * Mathf.Sin(animTime * 0.78f + i * 1.4f);
                    float baseA = i < 2 ? 0.125f : (i == 2 ? 0.095f : 0.036f);
                    ApplyColorBlock(mr, new Color(0.56f, 0.78f, 1.00f, baseA * envKeep * sway));
                }
            }

            if (lunetteGlowRenderer != null)
            {
                float pulse = 0.94f + 0.06f * Mathf.Sin(animTime * 0.95f);
                ApplyColorBlock(lunetteGlowRenderer, new Color(0.66f, 0.84f, 1.00f, 0.24f * envKeep * pulse));
            }

            if (lunarWindowUpperRenderer != null || lunarWindowLowerRenderer != null)
            {
                float winBright = Mathf.Lerp(1.0f, 0.58f, dim) * roomKeep * roomKeep;
                Color wc = new Color(winBright, winBright, winBright, 1f);
                if (lunarWindowUpperRenderer != null) ApplyColorBlock(lunarWindowUpperRenderer, wc);
                if (lunarWindowLowerRenderer != null) ApplyColorBlock(lunarWindowLowerRenderer, wc);
            }

            if (floorMoonPoolRenderer != null)
            {
                float poolPulse = 0.93f + 0.07f * Mathf.Sin(animTime * 0.75f);
                ApplyColorBlock(floorMoonPoolRenderer, new Color(0.42f, 0.64f, 0.98f, 0.19f * envKeep * poolPulse));
            }

            if (eclipse > 0.01f && heroLightKeep > 0.002f && heroSpotlightWorld.HasValue)
                UpdateHeroMoonSpotlight(heroSpotlightWorld.Value, camWorldPos, eclipse, heroLightKeep);
            else
                HideHeroMoonSpotlight();

            UpdateDustMotes(camRight, camUp, envKeep, eclipse, heroSpotlightWorld, heroLightKeep);
            fireRig.Step(animTime, camRight, camUp, dim, eclipse);
        }

        void UpdateHeroMoonSpotlight(Vector3 heroWorldPos, Vector3 camWorldPos, float eclipse01, float heroLightKeep)
        {
            float e = Mathf.Clamp01(eclipse01);
            float lum = e * heroLightKeep;
            // Diagonal lunar shaft streaming from upper-back-left directly onto Nanaya's head, torso & boots!
            Vector3 beamDir = new Vector3(0.24f, -0.95f, -0.18f).normalized;
            float pulse = 0.95f + 0.05f * Mathf.Sin(animTime * 1.15f);

            if (heroMoonSpotLight != null)
            {
                heroMoonSpotLight.enabled = true;
                Vector3 spotPos = heroWorldPos + Vector3.up * 0.95f - beamDir * 4.10f;
                heroMoonSpotLight.transform.position = spotPos;
                heroMoonSpotLight.transform.rotation = Quaternion.LookRotation(beamDir, Vector3.up);
                heroMoonSpotLight.color = new Color(0.74f, 0.89f, 1.00f);
                heroMoonSpotLight.spotAngle = Mathf.Lerp(40f, 27f, e);
                heroMoonSpotLight.innerSpotAngle = Mathf.Lerp(15f, 10f, e);
                heroMoonSpotLight.range = 7.6f;
                heroMoonSpotLight.intensity = 28.0f * lum * pulse;
            }

            // Place the volumetric beam cleanly BEHIND Nanaya along camera depth so the billboard quad NEVER slices his legs!
            Vector3 viewFwd = heroWorldPos + Vector3.up * 1.0f - camWorldPos;
            viewFwd.y = 0f;
            viewFwd = viewFwd.sqrMagnitude > 1e-5f ? viewFwd.normalized : Vector3.forward;
            Vector3 shaftCenter = heroWorldPos + viewFwd * 0.58f + Vector3.up * 0.35f - beamDir * 2.15f;
            Vector3 toCam = camWorldPos - shaftCenter;
            Vector3 rightAxis = Vector3.Cross(toCam, -beamDir);
            rightAxis = rightAxis.sqrMagnitude > 1e-5f ? rightAxis.normalized : Vector3.right;
            Vector3 faceNormal = Vector3.Cross(-beamDir, rightAxis).normalized;
            Quaternion shaftRot = Quaternion.LookRotation(faceNormal, -beamDir);

            if (heroMoonBeamOuter != null)
            {
                if (!heroMoonBeamOuter.gameObject.activeSelf) heroMoonBeamOuter.gameObject.SetActive(true);
                heroMoonBeamOuter.transform.SetPositionAndRotation(shaftCenter, shaftRot);
                heroMoonBeamOuter.transform.localScale = new Vector3(Mathf.Lerp(2.80f, 2.05f, e), 5.80f, 1f);
                ApplyColorBlock(heroMoonBeamOuter, new Color(0.56f, 0.78f, 1.00f, 0.16f * lum * pulse));
            }
            if (heroMoonBeamCore != null)
            {
                if (!heroMoonBeamCore.gameObject.activeSelf) heroMoonBeamCore.gameObject.SetActive(true);
                heroMoonBeamCore.transform.SetPositionAndRotation(shaftCenter + faceNormal * 0.02f, shaftRot);
                heroMoonBeamCore.transform.localScale = new Vector3(Mathf.Lerp(1.38f, 0.96f, e), 5.65f, 1f);
                ApplyColorBlock(heroMoonBeamCore, new Color(0.78f, 0.92f, 1.00f, 0.21f * lum * pulse));
            }
            if (heroMoonPoolRenderer != null)
            {
                if (!heroMoonPoolRenderer.gameObject.activeSelf) heroMoonPoolRenderer.gameObject.SetActive(true);
                heroMoonPoolRenderer.transform.position = new Vector3(heroWorldPos.x, StageOrigin.y + 0.015f, heroWorldPos.z);
                float poolSz = Mathf.Lerp(2.90f, 2.15f, e);
                heroMoonPoolRenderer.transform.localScale = new Vector3(poolSz, poolSz, 1f);
                ApplyColorBlock(heroMoonPoolRenderer, new Color(0.54f, 0.78f, 1.00f, 0.36f * lum * pulse));
            }
        }

        void HideHeroMoonSpotlight()
        {
            if (heroMoonSpotLight != null)
            {
                heroMoonSpotLight.intensity = 0f;
                heroMoonSpotLight.enabled = false;
            }
            if (heroMoonBeamOuter != null && heroMoonBeamOuter.gameObject.activeSelf)
                heroMoonBeamOuter.gameObject.SetActive(false);
            if (heroMoonBeamCore != null && heroMoonBeamCore.gameObject.activeSelf)
                heroMoonBeamCore.gameObject.SetActive(false);
            if (heroMoonPoolRenderer != null && heroMoonPoolRenderer.gameObject.activeSelf)
                heroMoonPoolRenderer.gameObject.SetActive(false);
        }

        void UpdateMansionEclipseDimming(float eclipse01)
        {
            if (Mathf.Abs(eclipse01 - lastAppliedEclipse) < 0.003f) return;
            lastAppliedEclipse = eclipse01;
            float keep = (1f - eclipse01) * (1f - eclipse01);

            for (int i = 0; i < savedMansionLights.Count; i++)
            {
                var sl = savedMansionLights[i];
                if (sl.Light != null) sl.Light.intensity = sl.OriginalIntensity * keep;
            }

            if (savedMansionEmissives.Count > 0)
            {
                propBlock ??= new MaterialPropertyBlock();
                for (int i = 0; i < savedMansionEmissives.Count; i++)
                {
                    var se = savedMansionEmissives[i];
                    if (se.Renderer == null) continue;
                    propBlock.Clear();
                    propBlock.SetColor(BaseColorId, new Color(se.BaseColor.r * keep, se.BaseColor.g * keep, se.BaseColor.b * keep, 1f));
                    propBlock.SetColor(EmissionColorId, new Color(se.EmissionColor.r * keep, se.EmissionColor.g * keep, se.EmissionColor.b * keep, 1f));
                    se.Renderer.SetPropertyBlock(propBlock);
                }
            }
        }

        /// <summary>
        /// Updates soft dark elliptical contact shadows on the burgundy carpet beneath both fighters,
        /// fading and shrinking smoothly with airborne height <c>local.y</c>.
        /// </summary>
        public void UpdateContactShadows(
            Vector3 nanayaLocal,
            float nanayaAlpha,
            Vector3 tohnoLocal,
            float tohnoAlpha,
            float nanayaScaleX = 1.25f,
            float nanayaScaleZ = 0.92f,
            float tohnoScaleX = 1.18f,
            float tohnoScaleZ = 0.90f)
        {
            EnsureBuilt();
            UpdateSingleShadow(nanayaShadowRenderer, nanayaLocal, nanayaAlpha, nanayaScaleX, nanayaScaleZ);
            UpdateSingleShadow(tohnoShadowRenderer, tohnoLocal, tohnoAlpha, tohnoScaleX, tohnoScaleZ);
        }

        void UpdateSingleShadow(MeshRenderer mr, Vector3 localPos, float actorAlpha, float baseScaleX, float baseScaleZ)
        {
            if (mr == null) return;
            float a = Mathf.Clamp01(actorAlpha);
            float h = Mathf.Max(0f, localPos.y);
            float heightFactor = 1f / (1f + h * 1.10f);
            float finalAlpha = a * heightFactor * 0.86f;
            if (finalAlpha <= 0.015f)
            {
                if (mr.gameObject.activeSelf) mr.gameObject.SetActive(false);
                return;
            }
            if (!mr.gameObject.activeSelf) mr.gameObject.SetActive(true);
            var tr = mr.transform;
            tr.position = StageOrigin + new Vector3(localPos.x, 0.014f, localPos.z);
            float spread = Mathf.Lerp(1.0f, 1.32f, 1f - heightFactor);
            tr.localScale = new Vector3(baseScaleX * spread, baseScaleZ * spread, 1f);
            ApplyColorBlock(mr, new Color(0.015f, 0.020f, 0.048f, finalAlpha));
        }

        public void HideContactShadows()
        {
            if (nanayaShadowRenderer != null && nanayaShadowRenderer.gameObject.activeSelf)
                nanayaShadowRenderer.gameObject.SetActive(false);
            if (tohnoShadowRenderer != null && tohnoShadowRenderer.gameObject.activeSelf)
                tohnoShadowRenderer.gameObject.SetActive(false);
        }

        /// <summary>
        /// Renders the authentic MBAACC Image-1 asymmetric white spiral whip-arc: thick, high-G bright crescent
        /// wrapping closely around the fighter's trailing back arm, sweeping into a long razor-thin horizontal
        /// trajectory over their head with a crisp speed break, and ending in the delicate curved leading U-hook.
        /// Pass <paramref name="dirSign"/> = <c>+1</c> when facing right (<c>+X</c>) or <c>-1</c> when facing left (<c>-X</c>).
        /// </summary>
        public void UpdateSpinSmearArcs(
            Vector3 chestWorld,
            Vector3 handWorld,
            float progress01,
            float intensity01,
            float dirSign = 1f,
            Color? tint = null,
            Vector3? headWorld = null,
            float hairSpikes01 = 0f)
        {
            EnsureBuilt();
            if (spinArcsGo == null || spinArcsMesh == null) return;
            float a = Mathf.Clamp01(intensity01);
            if (a <= 0.01f)
            {
                HideSpinArcs();
                return;
            }
            if (!spinArcsGo.activeSelf) spinArcsGo.SetActive(true);

            const int ArcCount = 3;
            const int SegsPerArc = 24;
            const int HairSpikeCount = 5;
            int vertCursor = 0;

            float sx = dirSign < 0f ? -1f : 1f;
            float p = Mathf.Clamp01(progress01);
            float easeP = 1f - (1f - p) * (1f - p);
            Color baseCol = tint ?? new Color(1.00f, 1.00f, 1.00f, 1f);
            // Anchor tracks closely with the spinning torso & blade hand as the arm whips around
            Vector3 anchor = Vector3.Lerp(chestWorld, handWorld, 0.34f);
            float sweepShift = Mathf.Lerp(-0.14f, 0.16f, easeP);
            float expand = Mathf.Lerp(0.84f, 1.06f, easeP);

            // Progressive head-to-tail propagation so the white whip-arc genuinely STREAMS out of the arm/blade
            // instead of popping into frame as a static frozen curve!
            // - Arc 1 (lower coil): draws back from hand -> back crest first (p 0.00..0.44), trails off (0.48..0.92)
            // - Arc 0 (main overhead whip): shoots from back crest -> leading tip (p 0.14..0.84), tail chases (0.54..1.00)
            // - Arc 2 (leading U-hook): snaps into existence ONLY once the overhead whip tip arrives (p 0.72..0.96)
            float arc1Head = Mathf.Clamp01(p / 0.44f);
            float arc1Tail = Mathf.Clamp01((p - 0.48f) / 0.46f);
            float arc0Head = Mathf.Clamp01((p - 0.14f) / 0.70f);
            float arc0Tail = Mathf.Clamp01((p - 0.54f) / 0.48f) * 0.62f;
            float arc2Head = Mathf.Clamp01((p - 0.72f) / 0.24f);
            float arc2Tail = Mathf.Clamp01((p - 0.92f) / 0.12f) * 0.50f;

            for (int arc = 0; arc < ArcCount; arc++)
            {
                for (int s = 0; s <= SegsPerArc; s++)
                {
                    float u = s / (float)SegsPerArc;
                    Vector3 offset;
                    Vector3 tang;
                    float halfWidth;
                    float gapMask = 1f;
                    float sweepMask;

                    if (arc == 0)
                    {
                        // Asymmetric MBAACC Image-1 spiral whip: shoots out of the trailing high-G bend and cracks overhead!
                        float iu = 1f - u;
                        Vector2 p0 = new Vector2((-0.90f * expand) + sweepShift, 0.12f);
                        Vector2 p1 = new Vector2((-1.16f * expand) + sweepShift, 0.66f * expand);
                        Vector2 p2 = new Vector2((0.08f * expand) + sweepShift, 0.68f * expand);
                        Vector2 p3 = new Vector2((0.96f * expand) + sweepShift, 0.34f);

                        Vector2 b = iu * iu * iu * p0
                            + 3f * iu * iu * u * p1
                            + 3f * iu * u * u * p2
                            + u * u * u * p3;
                        Vector2 tVec = 3f * iu * iu * (p1 - p0)
                            + 6f * iu * u * (p2 - p1)
                            + 3f * u * u * (p3 - p2);

                        offset = new Vector3(b.x * sx, b.y, -0.14f + Mathf.Sin(u * Mathf.PI) * 0.08f);
                        tang = new Vector3(tVec.x * sx, tVec.y, 0f).normalized;
                        float bendBoost = Mathf.Exp(-Mathf.Pow((u - 0.14f) / 0.15f, 2f));
                        halfWidth = Mathf.Lerp(0.020f, 0.056f, bendBoost) * (1f - u * 0.24f);
                        // Signature Image-1 crisp speed break right past the trailing crest
                        gapMask = (u > 0.32f && u < 0.41f) ? 0.01f : 1.0f;

                        float headFade = Mathf.Clamp01((arc0Head - u) / 0.14f);
                        float tailFade = Mathf.Clamp01((u - arc0Tail) / 0.18f);
                        // Leading comet tip brightens slightly right at the advancing front
                        float tipBoost = Mathf.Exp(-Mathf.Pow((u - (arc0Head - 0.05f)) / 0.09f, 2f)) * 0.28f;
                        sweepMask = arc0Head <= 0.005f ? 0f : Mathf.Clamp01(headFade * tailFade * (1f + tipBoost));
                    }
                    else if (arc == 1)
                    {
                        // Lower trailing curve sweeping OUTWARD from the hand/torso (u=1) into the back crest (u=0)!
                        float iu = 1f - u;
                        Vector2 p0 = new Vector2((-0.94f * expand) + sweepShift, 0.22f);
                        Vector2 p1 = new Vector2((-0.54f * expand) + sweepShift, -0.04f);
                        Vector2 p2 = new Vector2((-0.02f * expand) + sweepShift, -0.10f);
                        Vector2 b = iu * iu * p0 + 2f * iu * u * p1 + u * u * p2;
                        Vector2 tVec = 2f * iu * (p1 - p0) + 2f * u * (p2 - p1);
                        offset = new Vector3(b.x * sx, b.y, -0.18f);
                        tang = new Vector3(tVec.x * sx, tVec.y, 0f).normalized;
                        halfWidth = Mathf.Lerp(0.032f, 0.012f, u);

                        float prog = 1f - u; // sweeps from u=1 (body) -> u=0 (back bend)
                        float headFade = Mathf.Clamp01((arc1Head - prog) / 0.16f);
                        float tailFade = Mathf.Clamp01((prog - arc1Tail) / 0.20f);
                        sweepMask = arc1Head <= 0.005f ? 0f : (headFade * tailFade);
                    }
                    else
                    {
                        // Delicate Image-1 curved leading U-hook flicking ONLY once the main whip tip reaches the front!
                        float ang = Mathf.Lerp(4.15f, 5.95f, u);
                        float rx = 0.12f * expand;
                        float ry = 0.090f * expand;
                        offset = new Vector3(
                            (1.06f * expand + sweepShift + Mathf.Cos(ang) * rx) * sx,
                            0.36f + Mathf.Sin(ang) * ry,
                            -0.14f);
                        tang = new Vector3(-Mathf.Sin(ang) * rx * sx, Mathf.Cos(ang) * ry, 0f).normalized;
                        halfWidth = 0.019f;

                        float headFade = Mathf.Clamp01((arc2Head - u) / 0.24f);
                        float tailFade = Mathf.Clamp01((u - arc2Tail) / 0.24f);
                        sweepMask = arc2Head <= 0.005f ? 0f : (headFade * tailFade);
                    }

                    Vector3 pt = anchor + offset;
                    float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI)), 0.38f);
                    float w = halfWidth * taper * gapMask * Mathf.Lerp(0.35f, 1.0f, sweepMask);

                    Vector3 side = Vector3.Cross(tang, Vector3.back) * sx;
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.up;
                    else side.Normalize();

                    arcVerts[vertCursor] = pt - side * w;
                    arcVerts[vertCursor + 1] = pt + side * w;
                    arcUvs[vertCursor] = new Vector2(u, 0f);
                    arcUvs[vertCursor + 1] = new Vector2(u, 1f);

                    float edgeAlpha = a * Mathf.Clamp01(taper * 1.85f) * gapMask * sweepMask;
                    Color cCore = new Color(baseCol.r, baseCol.g, baseCol.b, edgeAlpha);
                    arcColors[vertCursor] = cCore;
                    arcColors[vertCursor + 1] = cCore;
                    vertCursor += 2;
                }
            }

            // 5 sleek translucent silver-white radial hair-whip smear trails placed cleanly BEHIND the spinning hair crown (+Z, never over the face!)
            float spikeA = Mathf.Clamp01(hairSpikes01) * a;
            Vector3 hAnchor = headWorld ?? (chestWorld + Vector3.up * 0.42f);
            float[] spikeAnglesDeg = { -22f, -8f, 6f, 20f, 34f };
            float[] spikeLengths = { 0.18f, 0.26f, 0.30f, 0.24f, 0.16f };
            for (int i = 0; i < HairSpikeCount; i++)
            {
                float rad = spikeAnglesDeg[i] * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(-Mathf.Cos(rad) * sx, Mathf.Sin(rad), 0f).normalized;
                Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
                float len = spikeLengths[i] * Mathf.Lerp(0.85f, 1.12f, progress01);
                float halfW = spikeA > 0.01f ? Mathf.Lerp(0.008f, 0.013f, i == 2 ? 1f : 0.4f) : 0f;

                Vector3 p0 = hAnchor + new Vector3(-0.12f * sx, 0.02f, 0.10f);
                Vector3 p1 = p0 + dir * (len * 0.38f);
                Vector3 p2 = p0 + dir * len;

                arcVerts[vertCursor + 0] = p0 - perp * (halfW * 0.30f);
                arcVerts[vertCursor + 1] = p0 + perp * (halfW * 0.30f);
                arcVerts[vertCursor + 2] = p1 - perp * halfW;
                arcVerts[vertCursor + 3] = p1 + perp * halfW;
                arcVerts[vertCursor + 4] = p2 - perp * (halfW * 0.06f);
                arcVerts[vertCursor + 5] = p2 + perp * (halfW * 0.06f);

                Color cBase = new Color(0.76f, 0.86f, 0.98f, spikeA * 0.28f);
                Color cMid = new Color(0.94f, 0.97f, 1.00f, spikeA * 0.58f);
                Color cTip = new Color(0.84f, 0.92f, 1.00f, 0f);
                arcColors[vertCursor + 0] = cBase; arcColors[vertCursor + 1] = cBase;
                arcColors[vertCursor + 2] = cMid;  arcColors[vertCursor + 3] = cMid;
                arcColors[vertCursor + 4] = cTip;  arcColors[vertCursor + 5] = cTip;
                vertCursor += 6;
            }

            spinArcsMesh.vertices = arcVerts;
            spinArcsMesh.uv = arcUvs;
            spinArcsMesh.colors = arcColors;
            spinArcsMesh.RecalculateBounds();
        }

        public void HideSpinArcs()
        {
            if (spinArcsGo != null && spinArcsGo.activeSelf)
                spinArcsGo.SetActive(false);
        }

        /// <summary>
        /// Renders 7 razor-thin horizontal anime velocity/whirlwind streaks slicing across the fighter's
        /// head, shoulders, and waist along <paramref name="dirSign"/> (<c>+1</c> right, <c>-1</c> left)
        /// to sell explosive MBAACC Image-2 speed with crisp white-silver lines (zero smoky grey clutter).
        /// </summary>
        public void UpdateWhirlwindStreaks(
            Vector3 pivotWorld,
            float headLocalY,
            float phase,
            float intensity01,
            float dirSign = 1f,
            Color? tint = null,
            float headHalo01 = 0f,
            float steelGlint01 = 0f)
        {
            EnsureBuilt();
            if (whirlStreaksGo == null || whirlStreaksMesh == null) return;
            float a = Mathf.Clamp01(intensity01);
            if (a <= 0.01f)
            {
                HideWhirlwindStreaks();
                return;
            }
            if (!whirlStreaksGo.activeSelf) whirlStreaksGo.SetActive(true);

            const int StreakCount = 12;
            float sx = dirSign < 0f ? -1f : 1f;
            float hRef = Mathf.Clamp(headLocalY, 0.95f, 2.00f);
            Color baseCol = tint ?? new Color(0.94f, 0.97f, 1.00f, 1f);
            float step = Mathf.Floor(phase);
            float halo = Mathf.Clamp01(headHalo01);
            float glint = Mathf.Clamp01(steelGlint01);

            // 0..6: Dynamic asymmetric wind-whip slices spanning ankles to shoulders
            // 7..9: Bright horizontal silver-white spinning head-crown halo ribbons (matching Image-2 top blur!)
            // 10..11: Razor metallic horizontal steel-glint ribbons slicing across midsection/grip as blade whips in!
            float[] normHeights = { 0.12f, 0.34f, 0.56f, 0.68f, 0.78f, 0.87f, 0.94f, 0.99f, 1.04f, 1.08f, 0.64f, 0.67f };
            float[] xBiases = { -0.10f, 0.14f, -0.22f, 0.24f, -0.26f, 0.18f, -0.14f, 0.00f, -0.04f, 0.04f, 0.08f, -0.10f };

            for (int i = 0; i < StreakCount; i++)
            {
                float j1 = Hash01(i * 19.3f + step * 7.1f);
                float j2 = Hash01(i * 41.7f + step * 13.3f);
                float y = hRef * normHeights[i] + (j1 - 0.5f) * (i >= 7 ? 0.025f : 0.05f);
                float halfLen;
                float halfH;
                float streakA;
                float zOff;
                Color cMid;

                if (i >= 10)
                {
                    // Blazing horizontal metallic blade-whip gleam across midsection during catch spin
                    halfLen = Mathf.Lerp(0.46f, 0.74f, j2);
                    halfH = Mathf.Lerp(0.006f, 0.012f, j1);
                    streakA = a * glint * (i == 10 ? 0.92f : 0.68f);
                    zOff = -0.22f;
                    cMid = new Color(0.95f, 0.99f, 1.00f, streakA);
                }
                else if (i >= 7)
                {
                    // Signature Image-2 bright silver-white horizontal spinning crown blur right across the top of the head!
                    halfLen = Mathf.Lerp(0.32f, 0.54f, i == 8 ? 1f : j2);
                    halfH = Mathf.Lerp(0.011f, 0.022f, i == 8 ? 1f : 0.45f);
                    streakA = a * halo * (i == 8 ? 0.86f : 0.54f);
                    zOff = i == 8 ? -0.18f : 0.14f;
                    cMid = new Color(0.96f, 0.98f, 1.00f, streakA);
                }
                else
                {
                    halfLen = Mathf.Lerp(0.28f, 0.62f, j2);
                    halfH = Mathf.Lerp(0.004f, 0.010f, j1);
                    streakA = a * Mathf.Lerp(0.28f, 0.58f, j2);
                    zOff = (i % 2 == 0 ? 0.18f : -0.18f) + (j2 - 0.5f) * 0.04f;
                    cMid = new Color(baseCol.r, baseCol.g, baseCol.b, streakA);
                }

                float centerX = xBiases[i] * sx + (j1 - 0.5f) * (i >= 7 ? 0.08f : 0.16f);
                Vector3 pLeft = pivotWorld + new Vector3(centerX - halfLen, y, zOff);
                Vector3 pMid = pivotWorld + new Vector3(centerX + sx * halfLen * 0.18f, y, zOff);
                Vector3 pRight = pivotWorld + new Vector3(centerX + halfLen, y, zOff);

                int v0 = i * 6;
                whirlVerts[v0 + 0] = pLeft - Vector3.up * (halfH * 0.14f);
                whirlVerts[v0 + 1] = pLeft + Vector3.up * (halfH * 0.14f);
                whirlVerts[v0 + 2] = pMid - Vector3.up * halfH;
                whirlVerts[v0 + 3] = pMid + Vector3.up * halfH;
                whirlVerts[v0 + 4] = pRight - Vector3.up * (halfH * 0.12f);
                whirlVerts[v0 + 5] = pRight + Vector3.up * (halfH * 0.12f);

                Color cEnd = new Color(cMid.r, cMid.g, cMid.b, 0f);
                whirlColors[v0 + 0] = cEnd; whirlColors[v0 + 1] = cEnd;
                whirlColors[v0 + 2] = cMid; whirlColors[v0 + 3] = cMid;
                whirlColors[v0 + 4] = cEnd; whirlColors[v0 + 5] = cEnd;
            }

            whirlStreaksMesh.vertices = whirlVerts;
            whirlStreaksMesh.colors = whirlColors;
            whirlStreaksMesh.RecalculateBounds();
        }

        public void HideWhirlwindStreaks()
        {
            if (whirlStreaksGo != null && whirlStreaksGo.activeSelf)
                whirlStreaksGo.SetActive(false);
        }

        /// <summary>
        /// Renders a razor-sharp anime blade-catch shockwave perpendicular to <paramref name="impactAxisWorld"/>:
        /// an expanding steel-white primary ring at Tohno's gripping fist, a trailing ice-blue air-cone ring,
        /// and 8 needle-thin radial steel sparks bursting outward as the flying knife snaps to a dead stop.
        /// </summary>
        public void UpdateCatchShockwave(
            Vector3 centerWorld,
            Vector3 impactAxisWorld,
            float progress01,
            float intensity01)
        {
            EnsureBuilt();
            if (catchWaveGo == null || catchWaveMesh == null) return;
            float a = Mathf.Clamp01(intensity01);
            if (a <= 0.01f)
            {
                HideCatchShockwave();
                return;
            }
            if (!catchWaveGo.activeSelf) catchWaveGo.SetActive(true);

            const int RingSegs = 44;
            const int SparkCount = 12;

            Vector3 axis = impactAxisWorld.sqrMagnitude > 1e-4f ? impactAxisWorld.normalized : Vector3.right;
            Vector3 upRef = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
            Vector3 basisU = Vector3.Cross(axis, upRef).normalized;
            Vector3 basisV = Vector3.Cross(axis, basisU).normalized;

            float p = Mathf.Clamp01(progress01);
            float ease = 1f - (1f - p) * (1f - p);
            float easeCubic = 1f - (1f - p) * (1f - p) * (1f - p);
            int vc = 0;

            // Ring 0: Bold luminous pure-white primary shockwave expanding outward from Tohno's gripping fist (Li Shuwen-scale impact!)
            float r0 = Mathf.Lerp(0.08f, 0.72f, easeCubic);
            float w0 = Mathf.Lerp(0.068f, 0.012f, ease);
            Color cRing0 = new Color(1.00f, 1.00f, 1.00f, a * 0.96f);
            for (int s = 0; s <= RingSegs; s++)
            {
                float ang = (s / (float)RingSegs) * Mathf.PI * 2f;
                Vector3 rad = basisU * Mathf.Cos(ang) + basisV * Mathf.Sin(ang);
                Vector3 pt = centerWorld + rad * r0;
                catchWaveVerts[vc] = pt - rad * w0;
                catchWaveVerts[vc + 1] = pt + rad * w0;
                catchWaveColors[vc] = cRing0;
                catchWaveColors[vc + 1] = cRing0;
                vc += 2;
            }

            // Ring 1: Wide trailing ice-cyan air-pressure cone ring swept backward along incoming knife axis
            float r1 = Mathf.Lerp(0.06f, 0.56f, easeCubic);
            float w1 = Mathf.Lerp(0.095f, 0.022f, ease);
            Vector3 ring1Center = centerWorld - axis * (0.06f + 0.34f * ease);
            Color cRing1 = new Color(0.46f, 0.84f, 1.00f, a * 0.62f);
            for (int s = 0; s <= RingSegs; s++)
            {
                float ang = (s / (float)RingSegs) * Mathf.PI * 2f;
                Vector3 rad = basisU * Mathf.Cos(ang) + basisV * Mathf.Sin(ang);
                Vector3 pt = ring1Center + rad * r1;
                catchWaveVerts[vc] = pt - rad * w1;
                catchWaveVerts[vc + 1] = pt + rad * w1;
                catchWaveColors[vc] = cRing1;
                catchWaveColors[vc + 1] = cRing1;
                vc += 2;
            }

            // Ring 2: Tight crisp inner sonic-snap ring right at the caught blade hilt
            float r2 = Mathf.Lerp(0.04f, 0.34f, ease);
            float w2 = Mathf.Lerp(0.030f, 0.005f, ease);
            Vector3 ring2Center = centerWorld + axis * (0.04f * ease);
            Color cRing2 = new Color(0.86f, 0.96f, 1.00f, a * 0.88f);
            for (int s = 0; s <= RingSegs; s++)
            {
                float ang = (s / (float)RingSegs) * Mathf.PI * 2f;
                Vector3 rad = basisU * Mathf.Cos(ang) + basisV * Mathf.Sin(ang);
                Vector3 pt = ring2Center + rad * r2;
                catchWaveVerts[vc] = pt - rad * w2;
                catchWaveVerts[vc + 1] = pt + rad * w2;
                catchWaveColors[vc] = cRing2;
                catchWaveColors[vc + 1] = cRing2;
                vc += 2;
            }

            // 12 long asymmetric razor steel sparks bursting outward & backward off the dead-stopped blade
            float sparkFade = Mathf.Clamp01(1f - p * 1.05f) * a;
            for (int i = 0; i < SparkCount; i++)
            {
                float ang = (i / (float)SparkCount) * Mathf.PI * 2f + 0.19f + (Hash01(i * 11.3f) - 0.5f) * 0.22f;
                float jLen = Mathf.Lerp(0.68f, 1.38f, Hash01(i * 23.7f + 4.1f));
                Vector3 rad = basisU * Mathf.Cos(ang) + basisV * Mathf.Sin(ang);
                Vector3 dir = (rad - axis * Mathf.Lerp(0.18f, 0.48f, Hash01(i * 7.9f))).normalized;
                Vector3 perp = Vector3.Cross(dir, Vector3.back);
                if (perp.sqrMagnitude < 1e-4f) perp = Vector3.Cross(dir, Vector3.up);
                perp.Normalize();

                float rStart = Mathf.Lerp(0.05f, 0.28f, ease) * jLen;
                float rEnd = Mathf.Lerp(0.24f, 0.94f, easeCubic) * jLen;
                float rMid = Mathf.Lerp(rStart, rEnd, 0.40f);
                float halfW = Mathf.Lerp(0.016f, 0.004f, ease);

                Vector3 p0 = centerWorld + dir * rStart;
                Vector3 p1 = centerWorld + dir * rMid;
                Vector3 p2 = centerWorld + dir * rEnd;

                catchWaveVerts[vc + 0] = p0 - perp * (halfW * 0.18f);
                catchWaveVerts[vc + 1] = p0 + perp * (halfW * 0.18f);
                catchWaveVerts[vc + 2] = p1 - perp * halfW;
                catchWaveVerts[vc + 3] = p1 + perp * halfW;
                catchWaveVerts[vc + 4] = p2 - perp * (halfW * 0.06f);
                catchWaveVerts[vc + 5] = p2 + perp * (halfW * 0.06f);

                Color cTail = new Color(0.54f, 0.88f, 1.00f, 0f);
                Color cCore = new Color(1.00f, 1.00f, 1.00f, sparkFade * 0.98f);
                catchWaveColors[vc + 0] = cTail; catchWaveColors[vc + 1] = cTail;
                catchWaveColors[vc + 2] = cCore; catchWaveColors[vc + 3] = cCore;
                catchWaveColors[vc + 4] = cTail; catchWaveColors[vc + 5] = cTail;
                vc += 6;
            }

            catchWaveMesh.vertices = catchWaveVerts;
            catchWaveMesh.colors = catchWaveColors;
            catchWaveMesh.RecalculateBounds();
        }

        public void HideCatchShockwave()
        {
            if (catchWaveGo != null && catchWaveGo.activeSelf)
                catchWaveGo.SetActive(false);
        }

        /// <summary>
        /// Renders a dual-layer razor-thin horizontal white-silver knife lance streak (blazing pure-white core
        /// + sleek ice-silver outer halo) shooting dead-straight from Nanaya's hand toward Tohno's heart (Image 2).
        /// </summary>
        public void UpdateKnifeStreak(Vector3 startWorld, Vector3 tipWorld, float thicknessMeters, float alpha)
        {
            EnsureBuilt();
            if (knifeStreakGo == null || knifeStreakMesh == null) return;
            float a = Mathf.Clamp01(alpha);
            Vector3 diff = tipWorld - startWorld;
            float len = diff.magnitude;
            if (a <= 0.01f || len < 0.04f)
            {
                HideKnifeStreak();
                return;
            }
            if (!knifeStreakGo.activeSelf) knifeStreakGo.SetActive(true);

            Vector3 dir = diff / len;
            Vector3 upAxis = Vector3.up;
            Vector3 sideAxis = Vector3.Cross(dir, upAxis);
            sideAxis = sideAxis.sqrMagnitude > 1e-4f ? sideAxis.normalized : Vector3.forward;

            Vector3 mid = Vector3.Lerp(startWorld, tipWorld, 0.64f);
            float coreT = thicknessMeters * 0.44f;
            float haloT = thicknessMeters * 1.30f;

            var v = new Vector3[24];
            var cols = new Color[24];

            // Layer 0 (0..11): Sleek translucent ice-silver outer speed aura (crossed vertical + horizontal)
            WriteStreakPair(v, cols, 0, startWorld, mid, tipWorld, upAxis * haloT, sideAxis * haloT,
                new Color(0.58f, 0.82f, 1.00f, 0f),
                new Color(0.76f, 0.90f, 1.00f, a * 0.34f),
                new Color(0.92f, 0.97f, 1.00f, a * 0.42f));

            // Layer 1 (12..23): Razor-sharp blazing pure-white steel core (crossed vertical + horizontal)
            WriteStreakPair(v, cols, 12, startWorld, mid, tipWorld, upAxis * coreT, sideAxis * coreT,
                new Color(0.86f, 0.94f, 1.00f, 0f),
                new Color(0.98f, 0.99f, 1.00f, a * 0.98f),
                new Color(1.00f, 1.00f, 1.00f, a));

            knifeStreakMesh.vertices = v;
            knifeStreakMesh.colors = cols;
            knifeStreakMesh.RecalculateBounds();
        }

        static void WriteStreakPair(
            Vector3[] v,
            Color[] cols,
            int offset,
            Vector3 start,
            Vector3 mid,
            Vector3 tip,
            Vector3 up,
            Vector3 side,
            Color cTail,
            Color cMid,
            Color cTip)
        {
            v[offset + 0] = start - up * 0.22f; v[offset + 1] = start + up * 0.22f;
            v[offset + 2] = mid - up;           v[offset + 3] = mid + up;
            v[offset + 4] = tip - up * 0.06f;   v[offset + 5] = tip + up * 0.06f;

            v[offset + 6] = start - side * 0.22f; v[offset + 7] = start + side * 0.22f;
            v[offset + 8] = mid - side;           v[offset + 9] = mid + side;
            v[offset + 10] = tip - side * 0.06f;  v[offset + 11] = tip + side * 0.06f;

            cols[offset + 0] = cTail; cols[offset + 1] = cTail;
            cols[offset + 2] = cMid;  cols[offset + 3] = cMid;
            cols[offset + 4] = cTip;  cols[offset + 5] = cTip;

            cols[offset + 6] = cTail; cols[offset + 7] = cTail;
            cols[offset + 8] = cMid;  cols[offset + 9] = cMid;
            cols[offset + 10] = cTip; cols[offset + 11] = cTip;
        }

        public void HideKnifeStreak()
        {
            if (knifeStreakGo != null && knifeStreakGo.activeSelf)
                knifeStreakGo.SetActive(false);
        }

        /// <summary>
        /// Positions a crisp cold-silver Point Light riding directly with the speeding steel knife so the blade
        /// casts real specular silver light onto the staircase and progressively onto Tohno's chest &amp; glasses!
        /// </summary>
        public void UpdateKnifeLight(Vector3 worldPos, float intensity)
        {
            EnsureBuilt();
            if (knifePointLight == null) return;
            bool on = intensity > 0.05f;
            if (knifePointLight.enabled != on) knifePointLight.enabled = on;
            if (!on) return;
            knifePointLight.transform.position = worldPos + new Vector3(0f, 0.06f, -0.35f);
            knifePointLight.intensity = intensity;
        }

        public void HideKnifeLight()
        {
            if (knifePointLight != null && knifePointLight.enabled)
                knifePointLight.enabled = false;
        }

        /// <summary>
        /// Renders a sharp 4-point anime steel star-glint on Nanaya's raised opener blade or the speeding knife tip.
        /// </summary>
        public void UpdateBladeGlint(Vector3 worldPos, Vector3 camWorldPos, float sizeMeters, float alpha, Color tint, float rollDeg = 14f)
        {
            EnsureBuilt();
            UpdateStarQuad(bladeGlintRenderer, worldPos, camWorldPos, sizeMeters, alpha, tint, rollDeg);
        }

        public void HideBladeGlint()
        {
            if (bladeGlintRenderer != null && bladeGlintRenderer.gameObject.activeSelf)
                bladeGlintRenderer.gameObject.SetActive(false);
        }

        void UpdateStarQuad(MeshRenderer mr, Vector3 worldPos, Vector3 camWorldPos, float sizeMeters, float alpha, Color tint, float rollDeg)
        {
            if (mr == null) return;
            float a = Mathf.Clamp01(alpha);
            if (a <= 0.01f || sizeMeters <= 0.01f)
            {
                if (mr.gameObject.activeSelf) mr.gameObject.SetActive(false);
                return;
            }
            if (!mr.gameObject.activeSelf) mr.gameObject.SetActive(true);
            Vector3 toCam = camWorldPos - worldPos;
            if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.back;
            Quaternion look = Quaternion.LookRotation(-toCam.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
            mr.transform.SetPositionAndRotation(worldPos + toCam.normalized * 0.06f, look);
            mr.transform.localScale = new Vector3(sizeMeters, sizeMeters, 1f);
            tint.a = a;
            ApplyColorBlock(mr, tint);
        }

        public void Dispose(bool immediate)
        {
            SetActive(false);
            fireRig.Dispose(immediate);
            if (dustMesh != null) { DestroyObj(dustMesh, immediate); dustMesh = null; }
            if (spinArcsMesh != null) { DestroyObj(spinArcsMesh, immediate); spinArcsMesh = null; }
            if (whirlStreaksMesh != null) { DestroyObj(whirlStreaksMesh, immediate); whirlStreaksMesh = null; }
            if (catchWaveMesh != null) { DestroyObj(catchWaveMesh, immediate); catchWaveMesh = null; }
            if (knifeStreakMesh != null) { DestroyObj(knifeStreakMesh, immediate); knifeStreakMesh = null; }
            if (rootGo != null) { DestroyObj(rootGo, immediate); rootGo = null; }
            moonKeyDirLight = null;
            heroFillPointLight = null;
            rimAccentPointLight = null;
            knifePointLight = null;
            lunettePointLight = null;
            foyerMoonBounceLight = null;
            chandelierGoldLight = null;
            heroMoonSpotLight = null;
            moonbeamsRoot = null;
            moonbeamRenderers = null;
            heroMoonBeamOuter = null;
            heroMoonBeamCore = null;
            heroMoonPoolRenderer = null;
            lunetteGlowRenderer = null;
            floorMoonPoolRenderer = null;
            lunarWindowUpperRenderer = null;
            lunarWindowLowerRenderer = null;
            nanayaShadowRenderer = null;
            tohnoShadowRenderer = null;
            bladeGlintRenderer = null;
            dustGo = null;
            spinArcsGo = null;
            whirlStreaksGo = null;
            catchWaveGo = null;
            knifeStreakGo = null;
        }

        void UpdateDustMotes(Vector3 camRight, Vector3 camUp, float envKeep, float eclipse01, Vector3? heroSpotlightWorld, float heroLightKeep)
        {
            if (dustMesh == null || dustSpecs == null) return;
            for (int i = 0; i < DustCount; i++)
            {
                ref readonly var s = ref dustSpecs[i];
                float t = animTime * s.Speed + s.Phase;
                float x = s.BaseOffset.x + Mathf.Sin(t * 0.7f) * s.Sway;
                float y = Mathf.Repeat(s.BaseOffset.y + animTime * s.Speed * 0.18f, 6.2f) + 0.25f;
                float z = s.BaseOffset.z + Mathf.Cos(t * 0.55f + 1.1f) * s.Sway * 0.7f;
                Vector3 pos = StageOrigin + new Vector3(x, y, z);
                float alphaScale = envKeep;

                // During moonlight eclipse, concentrate first 28 motes gently sparkling right inside the lone survivor's moonbeam!
                if (eclipse01 > 0.02f && heroSpotlightWorld.HasValue && i < 28)
                {
                    Vector3 spot = heroSpotlightWorld.Value;
                    float sx = (Hash01(i * 19.7f + 3.1f) * 2f - 1f) * 1.15f + Mathf.Sin(t * 0.65f) * 0.22f;
                    float sy = Mathf.Repeat(Hash01(i * 29.3f + 7.4f) * 3.4f + animTime * s.Speed * 0.12f, 3.4f) + 0.18f;
                    float sz = (Hash01(i * 41.9f + 2.7f) * 2f - 1f) * 0.95f + Mathf.Cos(t * 0.50f) * 0.18f;
                    Vector3 beamPos = new Vector3(spot.x + sx - sy * 0.22f, StageOrigin.y + sy, spot.z + sz + sy * 0.16f);
                    pos = Vector3.Lerp(pos, beamPos, eclipse01);
                    alphaScale = Mathf.Lerp(envKeep, 0.92f * heroLightKeep, eclipse01);
                }

                float half = s.Size * 0.5f;
                Vector3 r = camRight * half;
                Vector3 u = camUp * half;
                int v0 = i * 4;
                dustVerts[v0] = pos - r - u;
                dustVerts[v0 + 1] = pos + r - u;
                dustVerts[v0 + 2] = pos + r + u;
                dustVerts[v0 + 3] = pos - r + u;

                float twinkle = 0.58f + 0.42f * Mathf.Sin(animTime * 1.9f + s.Phase * 2.3f);
                Color c = new Color(0.74f, 0.88f, 1.00f, s.BaseAlpha * alphaScale * twinkle);
                dustColors[v0] = c;
                dustColors[v0 + 1] = c;
                dustColors[v0 + 2] = c;
                dustColors[v0 + 3] = c;
            }
            dustMesh.vertices = dustVerts;
            dustMesh.colors = dustColors;
            dustMesh.bounds = new Bounds(StageOrigin + new Vector3(0f, 3.2f, 2f), new Vector3(24f, 10f, 24f));
        }

        void ApplyNocturnalAtmosphere()
        {
            if (atmosphereApplied) return;
            atmosphereApplied = true;

            MapSky.SuppressMapSkyLighting = true;
            savedNightShare = Shader.GetGlobalFloat(MapNightShareId);
            savedMadnessParams = Shader.GetGlobalVector(MadnessParamsId);
            savedMadnessHeroPos = Shader.GetGlobalVector(MadnessHeroPosId);
            savedMadnessLampPos = Shader.GetGlobalVector(MadnessLampPosId);
            Shader.SetGlobalFloat(MapNightShareId, 0.96f);
            Shader.SetGlobalVector(MadnessParamsId, Vector4.zero);
            Shader.SetGlobalVector(MadnessHeroPosId, Vector4.zero);
            Shader.SetGlobalVector(MadnessLampPosId, Vector4.zero);

            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientSky = RenderSettings.ambientSkyColor;
            savedAmbientEquator = RenderSettings.ambientEquatorColor;
            savedAmbientGround = RenderSettings.ambientGroundColor;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;
            savedFog = RenderSettings.fog;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.032f, 0.048f, 0.102f, 1f);
            RenderSettings.reflectionIntensity = 0.14f;
            RenderSettings.fog = false;

            savedDirLights.Clear();
            var allLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                var l = allLights[i];
                if (l == null || l.type != LightType.Directional) continue;
                if (l == moonKeyDirLight) continue;
                savedDirLights.Add(new SavedDirLight { Light = l, Enabled = l.enabled });
                l.enabled = false;
            }

            ApplyMansionNocturnalOverrides();
        }

        void RestoreAtmosphere()
        {
            if (!atmosphereApplied) return;
            atmosphereApplied = false;

            RestoreMansionOverrides();

            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientSkyColor = savedAmbientSky;
            RenderSettings.ambientEquatorColor = savedAmbientEquator;
            RenderSettings.ambientGroundColor = savedAmbientGround;
            RenderSettings.reflectionIntensity = savedReflectionIntensity;
            RenderSettings.fog = savedFog;
            Shader.SetGlobalFloat(MapNightShareId, savedNightShare);
            Shader.SetGlobalVector(MadnessParamsId, savedMadnessParams);
            Shader.SetGlobalVector(MadnessHeroPosId, savedMadnessHeroPos);
            Shader.SetGlobalVector(MadnessLampPosId, savedMadnessLampPos);

            for (int i = 0; i < savedDirLights.Count; i++)
            {
                var s = savedDirLights[i];
                if (s.Light != null) s.Light.enabled = s.Enabled;
            }
            savedDirLights.Clear();

            MapSky.SuppressMapSkyLighting = false;
            MapSky.Current?.ReapplyLighting();
        }

        void ApplyMansionNocturnalOverrides()
        {
            overriddenMansionRenderers.Clear();
            savedMansionLights.Clear();
            savedMansionEmissives.Clear();
            lastAppliedEclipse = 0f;
            var mw = MapWorld.Current ?? Object.FindFirstObjectByType<MapWorld>();
            var mansionTr = mw != null && mw.ZonesExtra != null ? mw.ZonesExtra.Find(MapWorld.MansionZone) : null;
            if (mansionTr == null) return;

            var mLights = mansionTr.GetComponentsInChildren<Light>(includeInactive: true);
            for (int i = 0; i < mLights.Length; i++)
            {
                var ml = mLights[i];
                if (ml != null)
                    savedMansionLights.Add(new SavedMansionLight { Light = ml, OriginalIntensity = ml.intensity });
            }

            propBlock ??= new MaterialPropertyBlock();
            var rends = mansionTr.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < rends.Length; i++)
            {
                var r = rends[i];
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n == "m_mansion_chandelier_bulbs")
                {
                    // Subtle dying warm candle-ember glint in the Golden Chandelier so it gleams aristocratically against the Full Moon
                    Color bc = new Color(0.32f, 0.25f, 0.16f, 1f);
                    Color ec = new Color(0.28f, 0.19f, 0.09f, 1f);
                    propBlock.Clear();
                    propBlock.SetColor(BaseColorId, bc);
                    propBlock.SetColor(EmissionColorId, ec);
                    r.SetPropertyBlock(propBlock);
                    overriddenMansionRenderers.Add(r);
                    savedMansionEmissives.Add(new SavedMansionEmissive { Renderer = r, BaseColor = bc, EmissionColor = ec });
                }
                else if (n == "m_mansion_bulbs")
                {
                    Color bc = new Color(0.18f, 0.20f, 0.28f, 1f);
                    Color ec = new Color(0.10f, 0.12f, 0.18f, 1f);
                    propBlock.Clear();
                    propBlock.SetColor(BaseColorId, bc);
                    propBlock.SetColor(EmissionColorId, ec);
                    r.SetPropertyBlock(propBlock);
                    overriddenMansionRenderers.Add(r);
                    savedMansionEmissives.Add(new SavedMansionEmissive { Renderer = r, BaseColor = bc, EmissionColor = ec });
                }
                else if (n == "m_mansion_occ_north_c_glass")
                {
                    // Deep nocturnal base behind our Full Moon + clouds pane so exterior glass stays rich midnight indigo
                    Color bc = new Color(0.03f, 0.06f, 0.15f, 1f);
                    Color ec = new Color(0.04f, 0.08f, 0.20f, 1f);
                    propBlock.Clear();
                    propBlock.SetColor(BaseColorId, bc);
                    propBlock.SetColor(EmissionColorId, ec);
                    r.SetPropertyBlock(propBlock);
                    overriddenMansionRenderers.Add(r);
                    savedMansionEmissives.Add(new SavedMansionEmissive { Renderer = r, BaseColor = bc, EmissionColor = ec });
                }
                else if (n.EndsWith("_glass")
                    || (r.sharedMaterial != null
                        && (r.sharedMaterial.name.Contains("WindowGlass") || r.sharedMaterial.name.Contains("DoorGlass"))))
                {
                    // Flanking windows & glazed hallway doors glow deep volcanic burning orange-crimson from the outer inferno!
                    // Registered in savedMansionEmissives so finale moonlight eclipse smoothly dims them to pure pitch black!
                    Color bc = new Color(0.36f, 0.10f, 0.03f, 1f);
                    Color ec = new Color(0.78f, 0.22f, 0.04f, 1f);
                    propBlock.Clear();
                    propBlock.SetColor(BaseColorId, bc);
                    propBlock.SetColor(EmissionColorId, ec);
                    r.SetPropertyBlock(propBlock);
                    overriddenMansionRenderers.Add(r);
                    savedMansionEmissives.Add(new SavedMansionEmissive { Renderer = r, BaseColor = bc, EmissionColor = ec });
                }
                else if (n.Contains("_plaster") || n.Contains("_trim"))
                {
                    // Smoke-charred warm architectural plaster so walls reflect flickering firelight instead of cold blue ice!
                    propBlock.Clear();
                    propBlock.SetColor(BaseColorId, new Color(0.36f, 0.28f, 0.24f, 1f));
                    r.SetPropertyBlock(propBlock);
                    overriddenMansionRenderers.Add(r);
                }
                else if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionColorId))
                {
                    // Catch brass stair rods, curtain trim, shoji paper & any remaining emissive Mansion meshes so eclipse fades them cleanly to pitch black!
                    Color ec = r.sharedMaterial.GetColor(EmissionColorId);
                    if (ec.maxColorComponent > 0.005f)
                    {
                        Color bc = r.sharedMaterial.HasProperty(BaseColorId) ? r.sharedMaterial.GetColor(BaseColorId) : Color.white;
                        overriddenMansionRenderers.Add(r);
                        savedMansionEmissives.Add(new SavedMansionEmissive { Renderer = r, BaseColor = bc, EmissionColor = ec });
                    }
                }
            }
        }

        void RestoreMansionOverrides()
        {
            for (int i = 0; i < savedMansionLights.Count; i++)
            {
                var sl = savedMansionLights[i];
                if (sl.Light != null) sl.Light.intensity = sl.OriginalIntensity;
            }
            savedMansionLights.Clear();
            savedMansionEmissives.Clear();
            lastAppliedEclipse = -1f;

            for (int i = 0; i < overriddenMansionRenderers.Count; i++)
            {
                var r = overriddenMansionRenderers[i];
                if (r != null) r.SetPropertyBlock(null);
            }
            overriddenMansionRenderers.Clear();
        }

        void EnsureBuilt()
        {
            if (rootGo != null) return;
            EnsureSharedAssets();

            rootGo = new GameObject("TohnoMansionMovieStage") { hideFlags = HideFlags.DontSave };

            // 1. Dedicated Gothic Nocturnal Lighting Rig
            var moonKeyGo = new GameObject("MansionMoonKeyDir") { hideFlags = HideFlags.DontSave };
            moonKeyGo.transform.SetParent(rootGo.transform, false);
            moonKeyDirLight = moonKeyGo.AddComponent<Light>();
            moonKeyDirLight.type = LightType.Directional;
            moonKeyDirLight.color = new Color(0.46f, 0.68f, 1.00f);
            moonKeyDirLight.intensity = 0.92f;
            moonKeyDirLight.shadows = LightShadows.None;

            var heroFillGo = new GameObject("MansionHeroFillPoint") { hideFlags = HideFlags.DontSave };
            heroFillGo.transform.SetParent(rootGo.transform, false);
            heroFillPointLight = heroFillGo.AddComponent<Light>();
            heroFillPointLight.type = LightType.Point;
            heroFillPointLight.color = new Color(0.68f, 0.82f, 1.00f);
            heroFillPointLight.range = 6.6f;
            heroFillPointLight.intensity = 8.5f;
            heroFillPointLight.shadows = LightShadows.None;

            var rimAccentGo = new GameObject("MansionRimAccentPoint") { hideFlags = HideFlags.DontSave };
            rimAccentGo.transform.SetParent(rootGo.transform, false);
            rimAccentPointLight = rimAccentGo.AddComponent<Light>();
            rimAccentPointLight.type = LightType.Point;
            rimAccentPointLight.color = new Color(0.54f, 0.78f, 1.00f);
            rimAccentPointLight.range = 7.4f;
            rimAccentPointLight.intensity = 7.5f;
            rimAccentPointLight.shadows = LightShadows.None;

            var knifeLightGo = new GameObject("MansionKnifeGlintPoint") { hideFlags = HideFlags.DontSave };
            knifeLightGo.transform.SetParent(rootGo.transform, false);
            knifePointLight = knifeLightGo.AddComponent<Light>();
            knifePointLight.type = LightType.Point;
            knifePointLight.color = new Color(0.76f, 0.90f, 1.00f);
            knifePointLight.range = 2.6f;
            knifePointLight.intensity = 0f;
            knifePointLight.shadows = LightShadows.None;
            knifePointLight.enabled = false;

            var lunetteLightGo = new GameObject("MansionLunetteMoonPoint") { hideFlags = HideFlags.DontSave };
            lunetteLightGo.transform.SetParent(rootGo.transform, false);
            lunetteLightGo.transform.position = new Vector3(MansionCx, FoyerY2 + 3.4f, MansionCz + 11.8f);
            lunettePointLight = lunetteLightGo.AddComponent<Light>();
            lunettePointLight.type = LightType.Point;
            lunettePointLight.color = new Color(0.48f, 0.74f, 1.00f);
            lunettePointLight.range = 24f;
            lunettePointLight.intensity = 22f;
            lunettePointLight.shadows = LightShadows.None;

            var bounceGo = new GameObject("MansionFoyerMoonBounce") { hideFlags = HideFlags.DontSave };
            bounceGo.transform.SetParent(rootGo.transform, false);
            bounceGo.transform.position = StageOrigin + new Vector3(0f, 3.8f, 1.2f);
            foyerMoonBounceLight = bounceGo.AddComponent<Light>();
            foyerMoonBounceLight.type = LightType.Point;
            foyerMoonBounceLight.color = new Color(0.36f, 0.56f, 0.94f);
            foyerMoonBounceLight.range = 16f;
            foyerMoonBounceLight.intensity = 7.8f;
            foyerMoonBounceLight.shadows = LightShadows.None;

            var chandLightGo = new GameObject("MansionChandelierGoldGlow") { hideFlags = HideFlags.DontSave };
            chandLightGo.transform.SetParent(rootGo.transform, false);
            chandLightGo.transform.position = new Vector3(MansionCx, FoyerY2 + 3.25f, MansionCz + 1.8f);
            chandelierGoldLight = chandLightGo.AddComponent<Light>();
            chandelierGoldLight.type = LightType.Point;
            chandelierGoldLight.color = new Color(1.00f, 0.74f, 0.36f);
            chandelierGoldLight.range = 8.5f;
            chandelierGoldLight.intensity = 3.8f;
            chandelierGoldLight.shadows = LightShadows.None;

            var spotGo = new GameObject("MansionHeroMoonSpot") { hideFlags = HideFlags.DontSave };
            spotGo.transform.SetParent(rootGo.transform, false);
            heroMoonSpotLight = spotGo.AddComponent<Light>();
            heroMoonSpotLight.type = LightType.Spot;
            heroMoonSpotLight.color = new Color(0.76f, 0.90f, 1.00f);
            heroMoonSpotLight.spotAngle = 36f;
            heroMoonSpotLight.innerSpotAngle = 12f;
            fireRig.EnsureBuilt(rootGo.transform);
            heroMoonSpotLight.range = 8.4f;
            heroMoonSpotLight.intensity = 0f;
            heroMoonSpotLight.shadows = LightShadows.None;
            heroMoonSpotLight.enabled = false;

            // 2. Gothic Coffered Ceiling & Dark Mahogany Rafters over Grand Foyer
            if (sharedCeilingPlasterMesh != null && sharedCeilingPlasterMat != null)
            {
                var ceilGo = new GameObject("MansionMovieCeiling") { hideFlags = HideFlags.DontSave };
                ceilGo.transform.SetParent(rootGo.transform, false);
                ceilGo.transform.position = new Vector3(MansionCx, 0f, MansionCz);

                var pGo = new GameObject("CeilingPlaster") { hideFlags = HideFlags.DontSave };
                pGo.transform.SetParent(ceilGo.transform, false);
                pGo.AddComponent<MeshFilter>().sharedMesh = sharedCeilingPlasterMesh;
                var pmr = pGo.AddComponent<MeshRenderer>();
                pmr.sharedMaterial = sharedCeilingPlasterMat;
                pmr.shadowCastingMode = ShadowCastingMode.Off;
                pmr.receiveShadows = false;

                if (sharedCeilingBeamMesh != null && sharedCeilingBeamMat != null)
                {
                    var bGo = new GameObject("CeilingBeams") { hideFlags = HideFlags.DontSave };
                    bGo.transform.SetParent(ceilGo.transform, false);
                    bGo.AddComponent<MeshFilter>().sharedMesh = sharedCeilingBeamMesh;
                    var bmr = bGo.AddComponent<MeshRenderer>();
                    bmr.sharedMaterial = sharedCeilingBeamMat;
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                    bmr.receiveShadows = false;
                }
            }

            // 3. Full Moon + Nocturnal Cloud Sky seated flush behind the real 3D mullions of the Grand Central Window & Arched Lunette!
            if (sharedLunarWindowMat != null)
            {
                if (sharedLunarLunetteMesh != null)
                {
                    var upGo = new GameObject("MansionLunarArchSky") { hideFlags = HideFlags.DontSave };
                    upGo.transform.SetParent(rootGo.transform, false);
                    upGo.transform.position = new Vector3(MansionCx, FoyerY2 + 3.92f, MansionCz + 15.922f);
                    upGo.AddComponent<MeshFilter>().sharedMesh = sharedLunarLunetteMesh;
                    lunarWindowUpperRenderer = upGo.AddComponent<MeshRenderer>();
                    lunarWindowUpperRenderer.sharedMaterial = sharedLunarWindowMat;
                    lunarWindowUpperRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    lunarWindowUpperRenderer.receiveShadows = false;
                }
                if (sharedLunarLowerMesh != null)
                {
                    var loGo = new GameObject("MansionLunarLowerSky") { hideFlags = HideFlags.DontSave };
                    loGo.transform.SetParent(rootGo.transform, false);
                    loGo.transform.position = new Vector3(MansionCx, FoyerY2 + 2.18f, MansionCz + 15.932f);
                    loGo.AddComponent<MeshFilter>().sharedMesh = sharedLunarLowerMesh;
                    lunarWindowLowerRenderer = loGo.AddComponent<MeshRenderer>();
                    lunarWindowLowerRenderer.sharedMaterial = sharedLunarWindowMat;
                    lunarWindowLowerRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    lunarWindowLowerRenderer.receiveShadows = false;
                }
            }

            // 4. Volumetric Silver-Blue Moonlight Shafts + Soft Lunar Window Bloom + Carpet Moonlight Pool
            if (sharedQuadMesh != null && sharedMoonbeamMat != null)
            {
                moonbeamsRoot = new GameObject("MansionMoonbeams") { hideFlags = HideFlags.DontSave };
                moonbeamsRoot.transform.SetParent(rootGo.transform, false);

                var beamList = new List<MeshRenderer>(5);
                beamList.Add(SpawnQuad("GrandMoonShaft_A", moonbeamsRoot.transform, sharedMoonbeamMat,
                    new Vector3(MansionCx - 0.55f, FoyerY2 + 1.10f, MansionCz + 9.2f),
                    Quaternion.Euler(-38f, 168f, 0f), new Vector3(6.4f, 12.2f, 1f)));
                beamList.Add(SpawnQuad("GrandMoonShaft_B", moonbeamsRoot.transform, sharedMoonbeamMat,
                    new Vector3(MansionCx + 0.55f, FoyerY2 + 1.10f, MansionCz + 9.2f),
                    Quaternion.Euler(-38f, 192f, 0f), new Vector3(6.4f, 12.2f, 1f)));
                beamList.Add(SpawnQuad("GrandMoonShaft_Center", moonbeamsRoot.transform, sharedMoonbeamMat,
                    new Vector3(MansionCx, FoyerY0 + 3.20f, MansionCz + 5.2f),
                    Quaternion.Euler(-48f, 180f, 0f), new Vector3(5.6f, 11.4f, 1f)));
                beamList.Add(SpawnQuad("SideMoonShaft_W", moonbeamsRoot.transform, sharedMoonbeamMat,
                    new Vector3(MansionCx - 7.8f, FoyerY0 + 1.95f, MansionCz + 7.2f),
                    Quaternion.Euler(-42f, 176f, 0f), new Vector3(2.8f, 5.4f, 1f)));
                beamList.Add(SpawnQuad("SideMoonShaft_E", moonbeamsRoot.transform, sharedMoonbeamMat,
                    new Vector3(MansionCx + 7.8f, FoyerY0 + 1.95f, MansionCz + 7.2f),
                    Quaternion.Euler(-42f, 184f, 0f), new Vector3(2.8f, 5.4f, 1f)));
                moonbeamRenderers = beamList.ToArray();

                if (sharedMoonGlowMat != null)
                {
                    lunetteGlowRenderer = SpawnQuad("LunetteMoonGlow", moonbeamsRoot.transform, sharedMoonGlowMat,
                        new Vector3(MansionCx, FoyerY2 + 4.35f, MansionCz + 15.76f),
                        Quaternion.Euler(0f, 180f, 0f), new Vector3(7.6f, 7.6f, 1f));

                    floorMoonPoolRenderer = SpawnQuad("FoyerMoonFloorPool", moonbeamsRoot.transform, sharedMoonGlowMat,
                        StageOrigin + new Vector3(0f, 0.011f, 2.10f),
                        Quaternion.Euler(90f, 0f, 0f), new Vector3(7.8f, 8.8f, 1f));

                    heroMoonPoolRenderer = SpawnQuad("HeroMoonFloorPool", moonbeamsRoot.transform, sharedMoonGlowMat,
                        StageOrigin + new Vector3(0f, 0.015f, 0f),
                        Quaternion.Euler(90f, 0f, 0f), new Vector3(2.5f, 2.5f, 1f));
                    heroMoonPoolRenderer.gameObject.SetActive(false);
                }

                heroMoonBeamOuter = SpawnQuad("HeroMoonBeamOuter", moonbeamsRoot.transform, sharedMoonbeamMat,
                    StageOrigin, Quaternion.identity, new Vector3(2.4f, 5.6f, 1f));
                heroMoonBeamOuter.gameObject.SetActive(false);

                heroMoonBeamCore = SpawnQuad("HeroMoonBeamCore", moonbeamsRoot.transform, sharedMoonbeamMat,
                    StageOrigin, Quaternion.identity, new Vector3(1.15f, 5.45f, 1f));
                heroMoonBeamCore.gameObject.SetActive(false);
            }

            // 5. Grounding Elliptical Contact Shadows on Burgundy Carpet
            if (sharedQuadMesh != null && sharedShadowMat != null)
            {
                nanayaShadowRenderer = SpawnQuad("NanayaContactShadow", rootGo.transform, sharedShadowMat,
                    StageOrigin + new Vector3(-2.3f, 0.014f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.25f, 0.92f, 1f));
                tohnoShadowRenderer = SpawnQuad("TohnoContactShadow", rootGo.transform, sharedShadowMat,
                    StageOrigin + new Vector3(2.3f, 0.014f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.18f, 0.90f, 1f));
                HideContactShadows();
            }

            // 6. Drifting Moonlight Dust Motes
            if (sharedDustMat != null)
            {
                dustGo = new GameObject("MansionMoonDust") { hideFlags = HideFlags.DontSave };
                dustGo.transform.SetParent(rootGo.transform, false);
                dustMesh = new Mesh { name = "MansionMoonDustMesh", hideFlags = HideFlags.DontSave };
                dustMesh.MarkDynamic();
                dustSpecs = new DustSpec[DustCount];
                dustVerts = new Vector3[DustCount * 4];
                dustUvs = new Vector2[DustCount * 4];
                dustColors = new Color[DustCount * 4];
                dustTris = new int[DustCount * 6];
                for (int i = 0; i < DustCount; i++)
                {
                    float h1 = Hash01(i * 17.3f + 1.7f);
                    float h2 = Hash01(i * 31.1f + 5.3f);
                    float h3 = Hash01(i * 47.9f + 8.9f);
                    float h4 = Hash01(i * 63.7f + 2.1f);
                    dustSpecs[i] = new DustSpec
                    {
                        BaseOffset = new Vector3((h1 * 2f - 1f) * 5.2f, h2 * 5.6f, (h3 * 2f - 1f) * 4.8f + 3.8f),
                        Size = Mathf.Lerp(0.020f, 0.042f, h4),
                        Speed = Mathf.Lerp(0.40f, 1.05f, h1),
                        Phase = h2 * Mathf.PI * 2f,
                        Sway = Mathf.Lerp(0.24f, 0.65f, h3),
                        BaseAlpha = Mathf.Lerp(0.14f, 0.34f, h4),
                    };
                    int v0 = i * 4;
                    dustUvs[v0] = new Vector2(0f, 0f);
                    dustUvs[v0 + 1] = new Vector2(1f, 0f);
                    dustUvs[v0 + 2] = new Vector2(1f, 1f);
                    dustUvs[v0 + 3] = new Vector2(0f, 1f);
                    int t0 = i * 6;
                    dustTris[t0] = v0; dustTris[t0 + 1] = v0 + 2; dustTris[t0 + 2] = v0 + 1;
                    dustTris[t0 + 3] = v0; dustTris[t0 + 4] = v0 + 3; dustTris[t0 + 5] = v0 + 2;
                }
                dustMesh.vertices = dustVerts;
                dustMesh.uv = dustUvs;
                dustMesh.colors = dustColors;
                dustMesh.triangles = dustTris;
                dustGo.AddComponent<MeshFilter>().sharedMesh = dustMesh;
                var dmr = dustGo.AddComponent<MeshRenderer>();
                dmr.sharedMaterial = sharedDustMat;
                dmr.shadowCastingMode = ShadowCastingMode.Off;
                dmr.receiveShadows = false;
            }

            // 7. Procedural Spin-Smear Arcs + Hair-Whip Spikes Ribbon Rig (Image 1)
            if (sharedSpinArcMat != null)
            {
                const int ArcCount = 3;
                const int SegsPerArc = 24;
                const int HairSpikeCount = 5;
                int arcVertCount = ArcCount * (SegsPerArc + 1) * 2;
                int totalVerts = arcVertCount + HairSpikeCount * 6;
                int totalTris = ArcCount * SegsPerArc * 6 + HairSpikeCount * 12;
                arcVerts = new Vector3[totalVerts];
                arcUvs = new Vector2[totalVerts];
                arcColors = new Color[totalVerts];
                arcTris = new int[totalTris];
                int tIdx = 0;
                for (int a = 0; a < ArcCount; a++)
                {
                    int vBase = a * (SegsPerArc + 1) * 2;
                    for (int s = 0; s < SegsPerArc; s++)
                    {
                        int v0 = vBase + s * 2;
                        arcTris[tIdx++] = v0; arcTris[tIdx++] = v0 + 2; arcTris[tIdx++] = v0 + 1;
                        arcTris[tIdx++] = v0 + 1; arcTris[tIdx++] = v0 + 2; arcTris[tIdx++] = v0 + 3;
                    }
                }
                for (int i = 0; i < HairSpikeCount; i++)
                {
                    int vb = arcVertCount + i * 6;
                    arcUvs[vb + 0] = new Vector2(0f, 0f);   arcUvs[vb + 1] = new Vector2(0f, 1f);
                    arcUvs[vb + 2] = new Vector2(0.36f, 0f); arcUvs[vb + 3] = new Vector2(0.36f, 1f);
                    arcUvs[vb + 4] = new Vector2(1f, 0f);   arcUvs[vb + 5] = new Vector2(1f, 1f);
                    arcTris[tIdx++] = vb;     arcTris[tIdx++] = vb + 2; arcTris[tIdx++] = vb + 1;
                    arcTris[tIdx++] = vb + 1; arcTris[tIdx++] = vb + 2; arcTris[tIdx++] = vb + 3;
                    arcTris[tIdx++] = vb + 2; arcTris[tIdx++] = vb + 4; arcTris[tIdx++] = vb + 3;
                    arcTris[tIdx++] = vb + 3; arcTris[tIdx++] = vb + 4; arcTris[tIdx++] = vb + 5;
                }
                spinArcsMesh = new Mesh { name = "NanayaSpinSmearArcs", hideFlags = HideFlags.DontSave };
                spinArcsMesh.MarkDynamic();
                spinArcsMesh.vertices = arcVerts;
                spinArcsMesh.uv = arcUvs;
                spinArcsMesh.colors = arcColors;
                spinArcsMesh.triangles = arcTris;

                spinArcsGo = new GameObject("NanayaSpinSmearArcs") { hideFlags = HideFlags.DontSave };
                spinArcsGo.transform.SetParent(rootGo.transform, false);
                spinArcsGo.AddComponent<MeshFilter>().sharedMesh = spinArcsMesh;
                var mr = spinArcsGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedSpinArcMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                spinArcsGo.SetActive(false);

                // 7b. Procedural Horizontal Anime Whirlwind / Velocity Streaks + Head Spin-Halo + Steel Gleam (Image 2)
                const int StreakCount = 12;
                whirlVerts = new Vector3[StreakCount * 6];
                whirlUvs = new Vector2[StreakCount * 6];
                whirlColors = new Color[StreakCount * 6];
                whirlTris = new int[StreakCount * 12];
                for (int i = 0; i < StreakCount; i++)
                {
                    int vb = i * 6;
                    whirlUvs[vb + 0] = new Vector2(0f, 0f); whirlUvs[vb + 1] = new Vector2(0f, 1f);
                    whirlUvs[vb + 2] = new Vector2(0.5f, 0f); whirlUvs[vb + 3] = new Vector2(0.5f, 1f);
                    whirlUvs[vb + 4] = new Vector2(1f, 0f); whirlUvs[vb + 5] = new Vector2(1f, 1f);
                    int tb = i * 12;
                    whirlTris[tb + 0] = vb;     whirlTris[tb + 1] = vb + 2; whirlTris[tb + 2] = vb + 1;
                    whirlTris[tb + 3] = vb + 1; whirlTris[tb + 4] = vb + 2; whirlTris[tb + 5] = vb + 3;
                    whirlTris[tb + 6] = vb + 2; whirlTris[tb + 7] = vb + 4; whirlTris[tb + 8] = vb + 3;
                    whirlTris[tb + 9] = vb + 3; whirlTris[tb + 10] = vb + 4; whirlTris[tb + 11] = vb + 5;
                }
                whirlStreaksMesh = new Mesh { name = "MansionWhirlwindStreaks", hideFlags = HideFlags.DontSave };
                whirlStreaksMesh.MarkDynamic();
                whirlStreaksMesh.vertices = whirlVerts;
                whirlStreaksMesh.uv = whirlUvs;
                whirlStreaksMesh.colors = whirlColors;
                whirlStreaksMesh.triangles = whirlTris;

                whirlStreaksGo = new GameObject("MansionWhirlwindStreaks") { hideFlags = HideFlags.DontSave };
                whirlStreaksGo.transform.SetParent(rootGo.transform, false);
                whirlStreaksGo.AddComponent<MeshFilter>().sharedMesh = whirlStreaksMesh;
                var wmr = whirlStreaksGo.AddComponent<MeshRenderer>();
                wmr.sharedMaterial = sharedSpinArcMat;
                wmr.shadowCastingMode = ShadowCastingMode.Off;
                wmr.receiveShadows = false;
                whirlStreaksGo.SetActive(false);
            }

            // 8. Dual-Layer Procedural Horizontal Knife Lance Streak Rig (Image 2: halo + blazing core)
            if (sharedKnifeStreakMat != null)
            {
                knifeStreakMesh = new Mesh { name = "NanayaKnifeStreak", hideFlags = HideFlags.DontSave };
                knifeStreakMesh.MarkDynamic();
                knifeStreakMesh.vertices = new Vector3[24];
                var uvs = new Vector2[24];
                var tris = new int[48];
                for (int layer = 0; layer < 2; layer++)
                {
                    int vb = layer * 12;
                    int tb = layer * 24;
                    for (int p = 0; p < 2; p++)
                    {
                        int vp = vb + p * 6;
                        uvs[vp + 0] = new Vector2(0f, 0f); uvs[vp + 1] = new Vector2(0f, 1f);
                        uvs[vp + 2] = new Vector2(0.64f, 0f); uvs[vp + 3] = new Vector2(0.64f, 1f);
                        uvs[vp + 4] = new Vector2(1f, 0f); uvs[vp + 5] = new Vector2(1f, 1f);
                        int tp = tb + p * 12;
                        tris[tp + 0] = vp;     tris[tp + 1] = vp + 2; tris[tp + 2] = vp + 1;
                        tris[tp + 3] = vp + 1; tris[tp + 4] = vp + 2; tris[tp + 5] = vp + 3;
                        tris[tp + 6] = vp + 2; tris[tp + 7] = vp + 4; tris[tp + 8] = vp + 3;
                        tris[tp + 9] = vp + 3; tris[tp + 10] = vp + 4; tris[tp + 11] = vp + 5;
                    }
                }
                knifeStreakMesh.uv = uvs;
                knifeStreakMesh.colors = new Color[24];
                knifeStreakMesh.triangles = tris;

                knifeStreakGo = new GameObject("NanayaKnifeStreak") { hideFlags = HideFlags.DontSave };
                knifeStreakGo.transform.SetParent(rootGo.transform, false);
                knifeStreakGo.AddComponent<MeshFilter>().sharedMesh = knifeStreakMesh;
                var mr = knifeStreakGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedKnifeStreakMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                knifeStreakGo.SetActive(false);

                // 8b. Triple-Ring + 12-Spark Blade-Catch Impact Shockwave Rig
                const int RingSegs = 44;
                const int RingCount = 3;
                const int SparkCount = 12;
                int ringVerts = (RingSegs + 1) * 2;
                int totalVerts = ringVerts * RingCount + SparkCount * 6;
                int totalTris = RingSegs * 6 * RingCount + SparkCount * 12;
                catchWaveVerts = new Vector3[totalVerts];
                catchWaveUvs = new Vector2[totalVerts];
                catchWaveColors = new Color[totalVerts];
                catchWaveTris = new int[totalTris];
                int vIdx = 0;
                int tIdx = 0;
                for (int r = 0; r < RingCount; r++)
                {
                    int rb = vIdx;
                    for (int s = 0; s <= RingSegs; s++)
                    {
                        float u = s / (float)RingSegs;
                        catchWaveUvs[vIdx + 0] = new Vector2(u, 0f);
                        catchWaveUvs[vIdx + 1] = new Vector2(u, 1f);
                        vIdx += 2;
                    }
                    for (int s = 0; s < RingSegs; s++)
                    {
                        int a0 = rb + s * 2;
                        catchWaveTris[tIdx++] = a0;     catchWaveTris[tIdx++] = a0 + 2; catchWaveTris[tIdx++] = a0 + 1;
                        catchWaveTris[tIdx++] = a0 + 1; catchWaveTris[tIdx++] = a0 + 2; catchWaveTris[tIdx++] = a0 + 3;
                    }
                }
                for (int i = 0; i < SparkCount; i++)
                {
                    int sb = vIdx;
                    catchWaveUvs[sb + 0] = new Vector2(0f, 0f);   catchWaveUvs[sb + 1] = new Vector2(0f, 1f);
                    catchWaveUvs[sb + 2] = new Vector2(0.45f, 0f); catchWaveUvs[sb + 3] = new Vector2(0.45f, 1f);
                    catchWaveUvs[sb + 4] = new Vector2(1f, 0f);   catchWaveUvs[sb + 5] = new Vector2(1f, 1f);
                    vIdx += 6;
                    catchWaveTris[tIdx++] = sb;     catchWaveTris[tIdx++] = sb + 2; catchWaveTris[tIdx++] = sb + 1;
                    catchWaveTris[tIdx++] = sb + 1; catchWaveTris[tIdx++] = sb + 2; catchWaveTris[tIdx++] = sb + 3;
                    catchWaveTris[tIdx++] = sb + 2; catchWaveTris[tIdx++] = sb + 4; catchWaveTris[tIdx++] = sb + 3;
                    catchWaveTris[tIdx++] = sb + 3; catchWaveTris[tIdx++] = sb + 4; catchWaveTris[tIdx++] = sb + 5;
                }
                catchWaveMesh = new Mesh { name = "TohnoCatchShockwave", hideFlags = HideFlags.DontSave };
                catchWaveMesh.MarkDynamic();
                catchWaveMesh.vertices = catchWaveVerts;
                catchWaveMesh.uv = catchWaveUvs;
                catchWaveMesh.colors = catchWaveColors;
                catchWaveMesh.triangles = catchWaveTris;

                catchWaveGo = new GameObject("TohnoCatchShockwave") { hideFlags = HideFlags.DontSave };
                catchWaveGo.transform.SetParent(rootGo.transform, false);
                catchWaveGo.AddComponent<MeshFilter>().sharedMesh = catchWaveMesh;
                var cmr = catchWaveGo.AddComponent<MeshRenderer>();
                cmr.sharedMaterial = sharedKnifeStreakMat;
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;
                catchWaveGo.SetActive(false);
            }

            // 9. Crisp 4-point Anime Star Glint for Nanaya's raised opener blade tip
            if (sharedQuadMesh != null && sharedStarGlintMat != null)
            {
                bladeGlintRenderer = SpawnQuad("NanayaBladeGlint", rootGo.transform, sharedStarGlintMat,
                    StageOrigin, Quaternion.identity, Vector3.one * 0.45f);
                HideBladeGlint();
            }
        }

        void ApplyColorBlock(MeshRenderer mr, Color c)
        {
            if (mr == null) return;
            propBlock ??= new MaterialPropertyBlock();
            propBlock.Clear();
            propBlock.SetColor(ColorId, c);
            mr.SetPropertyBlock(propBlock);
        }

        static MeshRenderer SpawnQuad(string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static void EnsureSharedAssets()
        {
            if (sharedQuadMesh != null && sharedCeilingPlasterMat != null && sharedLunarWindowMat != null
                && sharedMoonbeamMat != null && sharedShadowMat != null && sharedDustMat != null
                && sharedSpinArcMat != null && sharedKnifeStreakMat != null && sharedStarGlintMat != null)
                return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            if (sharedQuadMesh == null) sharedQuadMesh = BuildUnitQuadMesh();
            if (sharedLunarLunetteMesh == null) sharedLunarLunetteMesh = BuildLunarLunetteFanMesh(2.49f);
            if (sharedLunarLowerMesh == null) sharedLunarLowerMesh = BuildLunarLowerPaneMesh(5.30f, 2.70f);
            if (sharedLunarWindowTex == null) sharedLunarWindowTex = BuildLunarWindowTexture();
            if (sharedMoonbeamTex == null) sharedMoonbeamTex = BuildMoonbeamTexture();
            if (sharedMoonGlowTex == null) sharedMoonGlowTex = BuildRadialGlowTexture();
            if (sharedShadowTex == null) sharedShadowTex = BuildContactShadowTexture();
            if (sharedDustTex == null) sharedDustTex = BuildRadialGlowTexture();
            if (sharedRibbonTex == null) sharedRibbonTex = BuildSharpRibbonTexture();
            if (sharedStarGlintTex == null) sharedStarGlintTex = BuildStarGlintTexture();

            var spriteShader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");
            if (spriteShader != null)
            {
                if (sharedShadowMat == null) sharedShadowMat = MakeSpriteMat(spriteShader, sharedShadowTex, 3004, "MansionContactShadowMat");
                if (sharedLunarWindowMat == null) sharedLunarWindowMat = MakeSpriteMat(spriteShader, sharedLunarWindowTex, 3008, "MansionLunarWindowMat");
                if (sharedMoonGlowMat == null) sharedMoonGlowMat = MakeSpriteMat(spriteShader, sharedMoonGlowTex, 3014, "MansionMoonGlowMat");
                if (sharedMoonbeamMat == null) sharedMoonbeamMat = MakeSpriteMat(spriteShader, sharedMoonbeamTex, 3016, "MansionMoonbeamMat");
                if (sharedDustMat == null) sharedDustMat = MakeSpriteMat(spriteShader, sharedDustTex, 3022, "MansionMoonDustMat");
                if (sharedSpinArcMat == null) sharedSpinArcMat = MakeSpriteMat(spriteShader, sharedRibbonTex, 3035, "NanayaSpinArcMat");
                if (sharedKnifeStreakMat == null) sharedKnifeStreakMat = MakeSpriteMat(spriteShader, sharedRibbonTex, 3038, "NanayaKnifeStreakMat");
                if (sharedStarGlintMat == null) sharedStarGlintMat = MakeSpriteMat(spriteShader, sharedStarGlintTex, 3042, "MansionStarGlintMat");
            }

            if (sharedCeilingPlasterMesh == null || sharedCeilingBeamMesh == null)
            {
                ViewRuntimeUtils.DestroySafe(ref sharedCeilingPlasterMesh);
                ViewRuntimeUtils.DestroySafe(ref sharedCeilingBeamMesh);
                BuildFoyerCeilingMeshes();
            }

            if (sharedCeilingPlasterMat == null)
            {
                var lit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Lit");
                if (lit != null)
                {
                    sharedCeilingPlasterMat = new Material(lit) { name = "MansionMovieCeilingPlaster", hideFlags = HideFlags.HideAndDontSave };
                    var pCol = new Color(0.014f, 0.022f, 0.052f, 1f);
                    if (sharedCeilingPlasterMat.HasProperty(BaseColorId)) sharedCeilingPlasterMat.SetColor(BaseColorId, pCol);
                    if (sharedCeilingPlasterMat.HasProperty(ColorId)) sharedCeilingPlasterMat.SetColor(ColorId, pCol);
                    if (sharedCeilingPlasterMat.HasProperty(SmoothnessId)) sharedCeilingPlasterMat.SetFloat(SmoothnessId, 0.02f);
                    if (sharedCeilingPlasterMat.HasProperty(SpecColorId)) sharedCeilingPlasterMat.SetColor(SpecColorId, Color.black);

                    sharedCeilingBeamMat = new Material(lit) { name = "MansionMovieCeilingBeam", hideFlags = HideFlags.HideAndDontSave };
                    var bCol = new Color(0.045f, 0.030f, 0.024f, 1f);
                    if (sharedCeilingBeamMat.HasProperty(BaseColorId)) sharedCeilingBeamMat.SetColor(BaseColorId, bCol);
                    if (sharedCeilingBeamMat.HasProperty(ColorId)) sharedCeilingBeamMat.SetColor(ColorId, bCol);
                    if (sharedCeilingBeamMat.HasProperty(SmoothnessId)) sharedCeilingBeamMat.SetFloat(SmoothnessId, 0.14f);
                    if (sharedCeilingBeamMat.HasProperty(SpecColorId)) sharedCeilingBeamMat.SetColor(SpecColorId, new Color(0.05f, 0.04f, 0.03f, 1f));
                }
            }
        }

        internal static void DisposeSharedAssets()
        {
            TohnoMansionMovieFireRig.DisposeSharedAssets();
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingPlasterMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingBeamMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedLunarLunetteMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedLunarLowerMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedLunarWindowTex);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonbeamTex);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonGlowTex);
            ViewRuntimeUtils.DestroySafe(ref sharedShadowTex);
            ViewRuntimeUtils.DestroySafe(ref sharedDustTex);
            ViewRuntimeUtils.DestroySafe(ref sharedRibbonTex);
            ViewRuntimeUtils.DestroySafe(ref sharedStarGlintTex);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingPlasterMat);
            ViewRuntimeUtils.DestroySafe(ref sharedCeilingBeamMat);
            ViewRuntimeUtils.DestroySafe(ref sharedLunarWindowMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonbeamMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMoonGlowMat);
            ViewRuntimeUtils.DestroySafe(ref sharedShadowMat);
            ViewRuntimeUtils.DestroySafe(ref sharedDustMat);
            ViewRuntimeUtils.DestroySafe(ref sharedSpinArcMat);
            ViewRuntimeUtils.DestroySafe(ref sharedKnifeStreakMat);
            ViewRuntimeUtils.DestroySafe(ref sharedStarGlintMat);
        }

        static Mesh BuildLunarLunetteFanMesh(float radius)
        {
            const int Segs = 28;
            var verts = new Vector3[Segs + 2];
            var uvs = new Vector2[Segs + 2];
            var tris = new int[Segs * 3];

            // Center sits at bottom of semicircular arch -> maps to continuous sky texture v = 0.54
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.50f, 0.54f);
            for (int i = 0; i <= Segs; i++)
            {
                float a = i * Mathf.PI / Segs;
                float x = -Mathf.Cos(a) * radius;
                float y = Mathf.Sin(a) * radius;
                verts[i + 1] = new Vector3(x, y, 0f);
                uvs[i + 1] = new Vector2(0.50f + (x / (radius * 2.15f)), 0.54f + (y / radius) * 0.44f);
                if (i < Segs)
                {
                    // Facing -Z (toward camera inside Grand Foyer)
                    tris[i * 3] = 0;
                    tris[i * 3 + 1] = i + 1;
                    tris[i * 3 + 2] = i + 2;
                }
            }
            var m = new Mesh { name = "MansionLunarArchSkyMesh", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildLunarLowerPaneMesh(float width, float height)
        {
            float hx = width * 0.5f;
            float hy = height * 0.5f;
            var m = new Mesh { name = "MansionLunarLowerSkyMesh", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-hx, -hy, 0f),
                new Vector3(hx, -hy, 0f),
                new Vector3(hx, hy, 0f),
                new Vector3(-hx, hy, 0f),
            };
            // Maps continuously to the lower nocturnal sky & moonlit drifting clouds [v = 0.04..0.50]
            m.uv = new[]
            {
                new Vector2(0.02f, 0.04f),
                new Vector2(0.98f, 0.04f),
                new Vector2(0.98f, 0.50f),
                new Vector2(0.02f, 0.50f),
            };
            // Facing -Z toward camera inside Grand Foyer
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Procedural 512×512 Tsukihime-style nocturnal sky with a huge luminous Full Moon perched inside
        /// the semicircular arch, delicate crater shading, silver lunar halo, and sweeping indigo clouds.
        /// </summary>
        static Texture2D BuildLunarWindowTexture()
        {
            const int S = 512;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[S * S];

            // Moon centered dramatically in the Arched Lunette so its glowing disc gleams right above the chandelier!
            const float moonCx = 0.50f;
            const float moonCy = 0.72f;
            const float moonR = 0.145f;

            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;

                    // 1. Deep nocturnal midnight sky gradient (darker near horizon, subtle cold indigo upper sky)
                    Color skyLow = new Color(0.025f, 0.045f, 0.115f, 1f);
                    Color skyMid = new Color(0.055f, 0.095f, 0.220f, 1f);
                    Color skyHigh = new Color(0.032f, 0.058f, 0.155f, 1f);
                    Color col = v < 0.55f
                        ? Color.Lerp(skyLow, skyMid, SmoothEdge(0.05f, 0.55f, v))
                        : Color.Lerp(skyMid, skyHigh, SmoothEdge(0.55f, 0.98f, v));

                    // 2. Wide silver-blue lunar corona & atmospheric glow radiating into both arch and lower tall panes
                    float dx = u - moonCx;
                    float dy = v - moonCy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float haloOuter = Mathf.Exp(-dist * 3.1f) * 0.48f;
                    float haloInner = Mathf.Exp(-dist * 7.8f) * 0.55f;
                    col += new Color(0.30f, 0.50f, 0.88f, 0f) * haloOuter;
                    col += new Color(0.65f, 0.82f, 1.00f, 0f) * haloInner;

                    // 3. Crisp Full Moon disc with delicate lunar mare shading
                    float moonEdge = 1f - SmoothEdge(moonR - 0.008f, moonR + 0.006f, dist);
                    if (moonEdge > 0.001f)
                    {
                        float mx = dx / moonR;
                        float my = dy / moonR;
                        float limb = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Min(1f, mx * mx + my * my)));
                        float mareA = ValueNoise(mx * 3.2f + 2.1f, my * 3.2f + 4.7f);
                        float mareB = ValueNoise(mx * 7.5f + 9.3f, my * 7.5f + 1.4f);
                        float mare = SmoothEdge(0.46f, 0.78f, mareA * 0.72f + mareB * 0.28f);
                        Color moonBright = new Color(0.95f, 0.97f, 1.00f, 1f);
                        Color moonMare = new Color(0.70f, 0.78f, 0.92f, 1f);
                        Color disc = Color.Lerp(moonBright, moonMare, mare * 0.62f);
                        disc *= Mathf.Lerp(0.84f, 1.04f, Mathf.Pow(limb, 0.35f));
                        col = Color.Lerp(col, disc, moonEdge);
                    }

                    // 4. Sweeping gothic night clouds lit silver on their moon-facing edges (drifting across lower panes & moon base)
                    float c1 = ValueNoise(u * 4.8f + 1.3f, v * 9.5f + 2.7f);
                    float c2 = ValueNoise(u * 10.5f + 6.1f, v * 19.0f + 8.3f);
                    float cloudRaw = c1 * 0.68f + c2 * 0.32f;
                    float bandA = Mathf.Exp(-Mathf.Pow((v - 0.54f) / 0.14f, 2f));
                    float bandB = Mathf.Exp(-Mathf.Pow((v - 0.24f) / 0.16f, 2f)) * 0.85f;
                    float cloudDensity = SmoothEdge(0.44f, 0.76f, cloudRaw) * Mathf.Clamp01(bandA + bandB);
                    float silverRim = Mathf.Exp(-dist * 4.2f);
                    Color cloudCol = Color.Lerp(
                        new Color(0.025f, 0.042f, 0.105f, 1f),
                        new Color(0.56f, 0.72f, 0.96f, 1f),
                        silverRim * 0.72f);
                    col = Color.Lerp(col, cloudCol, cloudDensity * 0.58f);

                    // 5. Tiny crisp distant stars in clear upper midnight pockets
                    float starCell = Hash01(Mathf.Floor(u * 96f) * 37.3f + Mathf.Floor(v * 96f) * 71.7f);
                    if (starCell > 0.994f && dist > moonR * 1.65f && cloudDensity < 0.25f)
                        col += new Color(0.52f, 0.68f, 0.95f, 0f) * ((starCell - 0.994f) / 0.006f);

                    col.r = Mathf.Clamp01(col.r);
                    col.g = Mathf.Clamp01(col.g);
                    col.b = Mathf.Clamp01(col.b);
                    col.a = 1f;
                    px[y * S + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static float ValueNoise(float x, float y)
        {
            float ix = Mathf.Floor(x);
            float iy = Mathf.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            float a = Hash01(ix * 13.7f + iy * 57.3f);
            float b = Hash01((ix + 1f) * 13.7f + iy * 57.3f);
            float c = Hash01(ix * 13.7f + (iy + 1f) * 57.3f);
            float d = Hash01((ix + 1f) * 13.7f + (iy + 1f) * 57.3f);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static void BuildFoyerCeilingMeshes()
        {
            var pVerts = new List<Vector3>(64);
            var pNorms = new List<Vector3>(64);
            var pTris = new List<int>(96);
            var bVerts = new List<Vector3>(512);
            var bNorms = new List<Vector3>(512);
            var bTris = new List<int>(768);

            float ceilY = FoyerY2 + 6.80f;
            float sideWallTop = FoyerY2 + 3.84f;

            void AddDownQuad(float x0, float x1, float z0, float z1, float y)
            {
                int v = pVerts.Count;
                pVerts.Add(new Vector3(x0, y, z0));
                pVerts.Add(new Vector3(x1, y, z0));
                pVerts.Add(new Vector3(x1, y, z1));
                pVerts.Add(new Vector3(x0, y, z1));
                for (int k = 0; k < 4; k++) pNorms.Add(Vector3.down);
                pTris.Add(v); pTris.Add(v + 1); pTris.Add(v + 2);
                pTris.Add(v); pTris.Add(v + 2); pTris.Add(v + 3);
            }

            void AddWallQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int v = pVerts.Count;
                pVerts.Add(a); pVerts.Add(b); pVerts.Add(c); pVerts.Add(d);
                for (int k = 0; k < 4; k++) pNorms.Add(n);
                pTris.Add(v); pTris.Add(v + 1); pTris.Add(v + 2);
                pTris.Add(v); pTris.Add(v + 2); pTris.Add(v + 3);
            }

            AddDownQuad(-17.5f, 17.5f, -22.0f, 16.5f, ceilY);
            // Viewed from -Z (inside foyer looking North), clockwise winding is bottom-left -> top-left -> top-right -> bottom-right!
            AddWallQuad(new Vector3(-19.2f, sideWallTop, 16.05f), new Vector3(-19.2f, ceilY, 16.05f),
                new Vector3(-4.25f, ceilY, 16.05f), new Vector3(-4.25f, sideWallTop, 16.05f), Vector3.back);
            AddWallQuad(new Vector3(4.25f, sideWallTop, 16.05f), new Vector3(4.25f, ceilY, 16.05f),
                new Vector3(19.2f, ceilY, 16.05f), new Vector3(19.2f, sideWallTop, 16.05f), Vector3.back);
            AddWallQuad(new Vector3(-16.1f, sideWallTop - 0.8f, 16.2f), new Vector3(-16.1f, sideWallTop - 0.8f, -21.5f),
                new Vector3(-16.1f, ceilY, -21.5f), new Vector3(-16.1f, ceilY, 16.2f), Vector3.right);
            AddWallQuad(new Vector3(16.1f, sideWallTop - 0.8f, -21.5f), new Vector3(16.1f, sideWallTop - 0.8f, 16.2f),
                new Vector3(16.1f, ceilY, 16.2f), new Vector3(16.1f, ceilY, -21.5f), Vector3.left);

            for (float z = -18f; z <= 14.5f; z += 4.6f)
                AddBeamBox(bVerts, bNorms, bTris, 0f, ceilY - 0.18f, z, 33.0f, 0.36f, 0.34f);
            for (float x = -12f; x <= 12.1f; x += 6.0f)
                AddBeamBox(bVerts, bNorms, bTris, x, ceilY - 0.16f, -2.5f, 0.32f, 0.32f, 38.0f);

            sharedCeilingPlasterMesh = new Mesh { name = "MansionMovieCeilingPlasterMesh", hideFlags = HideFlags.HideAndDontSave };
            sharedCeilingPlasterMesh.SetVertices(pVerts);
            sharedCeilingPlasterMesh.SetNormals(pNorms);
            sharedCeilingPlasterMesh.SetTriangles(pTris, 0);
            sharedCeilingPlasterMesh.RecalculateBounds();

            sharedCeilingBeamMesh = new Mesh { name = "MansionMovieCeilingBeamMesh", hideFlags = HideFlags.HideAndDontSave };
            sharedCeilingBeamMesh.SetVertices(bVerts);
            sharedCeilingBeamMesh.SetNormals(bNorms);
            sharedCeilingBeamMesh.SetTriangles(bTris, 0);
            sharedCeilingBeamMesh.RecalculateBounds();
        }

        static void AddBeamBox(List<Vector3> verts, List<Vector3> norms, List<int> tris, float cx, float cy, float cz, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f, hy = sy * 0.5f, hz = sz * 0.5f;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) norms.Add(n);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
            }
            Quad(new Vector3(cx - hx, cy - hy, cz - hz), new Vector3(cx + hx, cy - hy, cz - hz), new Vector3(cx + hx, cy - hy, cz + hz), new Vector3(cx - hx, cy - hy, cz + hz), Vector3.down);
            Quad(new Vector3(cx - hx, cy - hy, cz - hz), new Vector3(cx - hx, cy + hy, cz - hz), new Vector3(cx + hx, cy + hy, cz - hz), new Vector3(cx + hx, cy - hy, cz - hz), Vector3.back);
            Quad(new Vector3(cx + hx, cy - hy, cz + hz), new Vector3(cx + hx, cy + hy, cz + hz), new Vector3(cx - hx, cy + hy, cz + hz), new Vector3(cx - hx, cy - hy, cz + hz), Vector3.forward);
            Quad(new Vector3(cx - hx, cy - hy, cz + hz), new Vector3(cx - hx, cy + hy, cz + hz), new Vector3(cx - hx, cy + hy, cz - hz), new Vector3(cx - hx, cy - hy, cz - hz), Vector3.left);
            Quad(new Vector3(cx + hx, cy - hy, cz - hz), new Vector3(cx + hx, cy + hy, cz - hz), new Vector3(cx + hx, cy + hy, cz + hz), new Vector3(cx + hx, cy - hy, cz + hz), Vector3.right);
        }

        static Mesh BuildUnitQuadMesh()
        {
            var m = new Mesh { name = "MansionMovieQuad", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Material MakeSpriteMat(Shader shader, Texture2D tex, int queue, string name)
        {
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            mat.mainTexture = tex;
            mat.renderQueue = queue;
            return mat;
        }

        static Texture2D BuildMoonbeamTexture()
        {
            const int w = 128, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float vertFade = SmoothEdge(0f, 0.36f, v) * (1f - SmoothEdge(0.76f, 1.0f, v));
                float spread = Mathf.Lerp(0.44f, 0.24f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float dx = Mathf.Abs(u - 0.5f) / Mathf.Max(0.1f, spread);
                    float edge = Mathf.Clamp01(1f - dx * dx);
                    float softEdge = edge * edge * edge;
                    float rays = 0.80f + 0.20f * Mathf.Sin(u * Mathf.PI * 5f);
                    float a = vertFade * softEdge * rays;
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildRadialGlowTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildContactShadowTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.65f);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildSharpRibbonTexture()
        {
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float core = 1f - SmoothEdge(0.32f, 0.96f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float ends = SmoothEdge(0f, 0.08f, u) * (1f - SmoothEdge(0.92f, 1.0f, u));
                    px[y * w + x] = new Color(1f, 1f, 1f, core * ends);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildStarGlintTexture()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Razor 4-point anime star flare (long horizontal & vertical spikes + crisp hot center core)
                    float hRay = Mathf.Exp(-Mathf.Abs(dy) * 24f) * Mathf.Clamp01(1f - Mathf.Abs(dx) * 1.02f);
                    float vRay = Mathf.Exp(-Mathf.Abs(dx) * 28f) * Mathf.Clamp01(1f - Mathf.Abs(dy) * 1.15f);
                    float diag = Mathf.Exp(-Mathf.Abs(dx - dy) * 26f) * Mathf.Clamp01(1f - r * 1.6f) * 0.35f
                               + Mathf.Exp(-Mathf.Abs(dx + dy) * 26f) * Mathf.Clamp01(1f - r * 1.6f) * 0.35f;
                    float core = Mathf.Exp(-r * 6.5f) * 1.1f;
                    float a = Mathf.Clamp01(core + hRay * 0.92f + vRay * 0.78f + diag) * Mathf.Clamp01(1f - SmoothEdge(0.85f, 1.0f, r));
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float Hash01(float x)
        {
            float s = Mathf.Sin(x * 12.9898f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        static void DestroyObj(Object obj, bool immediate) => TohnoQteChoreographyShared.DestroyQteObj(obj, immediate);
    }
}
