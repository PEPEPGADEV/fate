using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Isolated off-map 3D Tsukihime Mindscape arena for Tohno Shiki's evolution QTE trial:
    /// custom URP obsidian-mirror floor (<c>Fbt/QteMindscapeFloor</c>) reflecting the Blood Moon
    /// with Voronoi Death-Line cracks, grounded fighter shadow/glow pools, and live impact ripples;
    /// scene atmosphere isolation (temporarily suppressing Fuyuki daylight, fog, &amp; skybox washout);
    /// razor-sharp floor + aerial Death Lines and Death-Point star nodes; procedural HDR Blood Moon
    /// &amp; seamless eclipse corona (<c>Fbt/QteMindscapeMoon</c>) with drifting crimson mist clouds;
    /// rim-lit obsidian cathedral shards (<c>Fbt/QteMindscapeSilhouette</c>); rising embers; and
    /// sculpted 4-light anime rim lighting.
    /// </summary>
    internal sealed class TohnoQteArenaView
    {
        internal static readonly Vector3 StageOrigin = new Vector3(0f, -260f, -440f);

        const float FloorRadius = 32f;
        const int EmberCount = 72;
        const int DeathPointCount = 14;
        const float MoonQuadSize = 82f;

        static readonly Vector3 MoonLocalPos = new Vector3(0f, 17.6f, 62f);

        static readonly Color CrimsonPrimary = new Color(1.00f, 0.08f, 0.22f, 1f);
        static readonly Color ScarletHot = new Color(1.00f, 0.20f, 0.24f, 1f);
        static readonly Color CyanMystic = new Color(0.18f, 0.88f, 1.00f, 1f);
        static readonly Color VioletNanaya = new Color(0.80f, 0.22f, 1.00f, 1f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FloorCrimsonColorId = Shader.PropertyToID("_CrimsonColor");
        static readonly int FloorCyanColorId = Shader.PropertyToID("_CyanColor");
        static readonly int FloorMoonColorId = Shader.PropertyToID("_MoonColor");
        static readonly int FloorIntensityParamsId = Shader.PropertyToID("_IntensityParams");
        static readonly int FloorStageOriginId = Shader.PropertyToID("_StageOrigin");
        static readonly int FloorFighterAId = Shader.PropertyToID("_FighterA");
        static readonly int FloorFighterBId = Shader.PropertyToID("_FighterB");
        static readonly int FloorFighterAColId = Shader.PropertyToID("_FighterACol");
        static readonly int FloorFighterBColId = Shader.PropertyToID("_FighterBCol");
        static readonly int FloorImpactDataId = Shader.PropertyToID("_ImpactData");
        static readonly int FloorImpactColorId = Shader.PropertyToID("_ImpactColor");
        static readonly int SilRimColorId = Shader.PropertyToID("_RimColor");
        static readonly int SilCrackColorId = Shader.PropertyToID("_CrackColor");
        static readonly int SilParamsId = Shader.PropertyToID("_Params");
        static readonly int SilMoonPosId = Shader.PropertyToID("_MoonPosWS");
        static readonly int MoonCoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int MoonMysticColorId = Shader.PropertyToID("_MysticColor");

        struct EmberSpec
        {
            public Vector3 BasePos;
            public float RiseHeight;
            public float Speed;
            public float Phase;
            public float SwayAmp;
            public float SwayFreq;
            public float Size;
            public bool IsAccent;
            public Color BaseColor;
        }

        struct DeathPointSpec
        {
            public Vector3 LocalPos;
            public float Phase;
            public float BaseSize;
            public bool IsCyan;
        }

        struct SavedDirLight
        {
            public Light Light;
            public float Intensity;
            public Color Color;
            public bool Enabled;
        }

        GameObject stageRoot;
        Transform airLinesRoot;
        Transform moonTransform;
        Transform cloudATransform;
        Transform cloudBTransform;

        Material floorMat;
        Material silhouetteMat;
        Material floorCrimsonMat;
        Material floorCyanMat;
        Material airCrimsonMat;
        Material airCyanMat;
        Material moonMat;
        Material cloudMatA;
        Material cloudMatB;
        Material emberMat;
        Material deathPointMat;

        Light keyMoonLight;
        Light crimsonBackLight;
        Light mysticAccentLight;
        Light floorBounceLight;

        Mesh emberMesh;
        EmberSpec[] emberSpecs;
        Vector3[] emberVerts;
        Vector2[] emberUvs;
        Color[] emberColors;
        int[] emberTris;

        Mesh deathPointMesh;
        DeathPointSpec[] deathPoints;
        Vector3[] dpVerts;
        Vector2[] dpUvs;
        Color[] dpColors;
        int[] dpTris;

        readonly List<Mesh> ownedMeshes = new List<Mesh>(20);
        readonly List<Material> ownedMaterials = new List<Material>(16);
        readonly List<Texture2D> ownedTextures = new List<Texture2D>(10);
        readonly List<SavedDirLight> savedDirLights = new List<SavedDirLight>(4);

        bool atmosphereApplied;
        bool savedFog;
        AmbientMode savedAmbientMode;
        Color savedAmbientLight;
        Color savedAmbientSky;
        Color savedAmbientEquator;
        Color savedAmbientGround;
        float savedReflectionIntensity;

        float animTime;
        float smoothedCrimsonIntensity = 1.25f;
        float smoothedCyanIntensity = 0.35f;

        Vector2 fighterAXZ = new Vector2(0f, -2.4f);
        float fighterAGlow = 0.65f;
        float fighterAShadow = 1f;
        Color fighterAColor = CyanMystic;

        Vector2 fighterBXZ = new Vector2(0f, 3.0f);
        float fighterBGlow = 0.75f;
        float fighterBShadow = 1f;
        Color fighterBColor = VioletNanaya;

        Vector2 impactLocalXZ;
        float impactAge = 10f;
        float impactStrength;
        Color impactColor = CyanMystic;

        public bool IsActive => stageRoot != null && stageRoot.activeSelf;

        public void SetActive(bool active)
        {
            if (active)
            {
                EnsureBuilt();
                if (stageRoot != null && !stageRoot.activeSelf)
                {
                    stageRoot.SetActive(true);
                    animTime = 0f;
                    smoothedCrimsonIntensity = 1.25f;
                    smoothedCyanIntensity = 0.35f;
                    impactAge = 10f;
                    impactStrength = 0f;
                }
                ApplyMindscapeAtmosphere();
            }
            else
            {
                RestoreMindscapeAtmosphere();
                if (stageRoot != null && stageRoot.activeSelf)
                    stageRoot.SetActive(false);
            }
        }

        public void SetFighterAnchors(
            Vector3 fighterALocal,
            float fighterAGroundFade,
            Vector3 fighterBLocal,
            float fighterBGroundFade,
            Color colA,
            Color colB)
        {
            fighterAXZ = new Vector2(fighterALocal.x, fighterALocal.z);
            float hA = Mathf.Clamp01(1f - Mathf.Max(0f, fighterALocal.y) * 0.38f);
            fighterAGlow = fighterAGroundFade * hA;
            fighterAShadow = fighterAGroundFade * hA;
            fighterAColor = colA;

            fighterBXZ = new Vector2(fighterBLocal.x, fighterBLocal.z);
            float hB = Mathf.Clamp01(1f - Mathf.Max(0f, fighterBLocal.y) * 0.38f);
            fighterBGlow = fighterBGroundFade * hB;
            fighterBShadow = fighterBGroundFade * hB;
            fighterBColor = colB;
        }

        public void TriggerImpactRipple(Vector3 localPos, Color color, float strength = 1.0f)
        {
            impactLocalXZ = new Vector2(localPos.x, localPos.z);
            impactAge = 0f;
            impactStrength = Mathf.Clamp(strength, 0.2f, 2.2f);
            impactColor = color;
        }

        public void Step(float dt, TohnoQteTrial trial, Color branchAccent, Camera cam)
        {
            if (stageRoot == null || !stageRoot.activeSelf)
                return;

            float stepDt = Mathf.Max(0f, dt);
            animTime += stepDt;
            if (impactAge < 2.0f)
                impactAge += stepDt;

            var phase = trial != null ? trial.Phase : TohnoQtePhase.Intro;
            var opponent = trial != null ? trial.Opponent : TohnoQteOpponent.EnemyNanaya;
            bool isDual = opponent == TohnoQteOpponent.EnemyBoth;
            bool isTohnoMirror = opponent == TohnoQteOpponent.EnemyTohno;
            bool mysticFlare = opponent == TohnoQteOpponent.EnemyNanaya
                ? (phase == TohnoQtePhase.Beat6 || phase == TohnoQtePhase.Beat7 || phase == TohnoQtePhase.Clash || phase == TohnoQtePhase.OutroWin)
                : (phase == TohnoQtePhase.Beat4 || phase == TohnoQtePhase.Clash || phase == TohnoQtePhase.OutroWin);
            bool bulletTime = trial != null && trial.IsBulletTimeActive;
            float clashMeter = trial != null ? trial.ClashMeter : 0.5f;

            float targetCrimson;
            float targetCyan;
            float pulseFreq;
            float backLightTarget;
            float moonGlow;
            float coronaScale;

            switch (phase)
            {
                case TohnoQtePhase.Intro:
                    targetCrimson = isDual ? 1.48f : 1.18f;
                    targetCyan = isTohnoMirror ? 0.62f : (isDual ? 0.32f : 0.44f);
                    pulseFreq = 2.0f;
                    backLightTarget = 42f;
                    moonGlow = isDual ? 1.38f : 1.25f;
                    coronaScale = 1.00f;
                    break;
                case TohnoQtePhase.Beat1:
                    targetCrimson = 1.45f;
                    targetCyan = 0.50f;
                    pulseFreq = 2.7f;
                    backLightTarget = 46f;
                    moonGlow = 1.32f;
                    coronaScale = 1.02f;
                    break;
                case TohnoQtePhase.Beat2:
                    targetCrimson = 1.62f;
                    targetCyan = 0.64f;
                    pulseFreq = 3.1f;
                    backLightTarget = 48f;
                    moonGlow = 1.38f;
                    coronaScale = 1.04f;
                    break;
                case TohnoQtePhase.Beat3:
                    targetCrimson = 1.78f;
                    targetCyan = 0.78f;
                    pulseFreq = 3.6f;
                    backLightTarget = 50f;
                    moonGlow = 1.42f;
                    coronaScale = 1.06f;
                    break;
                case TohnoQtePhase.Beat4:
                    targetCrimson = mysticFlare ? (isDual ? 3.05f : 2.45f) : 1.98f;
                    targetCyan = mysticFlare ? 2.85f : 1.02f;
                    pulseFreq = mysticFlare ? 5.6f : 4.2f;
                    backLightTarget = mysticFlare ? 62f : 54f;
                    moonGlow = mysticFlare ? 1.64f : 1.48f;
                    coronaScale = mysticFlare ? 1.13f : 1.08f;
                    break;
                case TohnoQtePhase.Beat5:
                    targetCrimson = 2.18f;
                    targetCyan = 1.18f;
                    pulseFreq = 4.6f;
                    backLightTarget = 56f;
                    moonGlow = 1.54f;
                    coronaScale = 1.10f;
                    break;
                case TohnoQtePhase.Beat6:
                    targetCrimson = 2.55f;
                    targetCyan = 3.15f;
                    pulseFreq = 5.8f;
                    backLightTarget = 64f;
                    moonGlow = 1.68f;
                    coronaScale = 1.14f;
                    break;
                case TohnoQtePhase.Beat7:
                    targetCrimson = 2.85f;
                    targetCyan = 3.25f;
                    pulseFreq = 6.8f;
                    backLightTarget = 66f;
                    moonGlow = 1.74f;
                    coronaScale = 1.16f;
                    break;
                case TohnoQtePhase.Clash:
                    targetCrimson = 2.90f + (1f - clashMeter) * 0.85f;
                    targetCyan = 2.65f + clashMeter * 1.25f;
                    pulseFreq = 8.4f;
                    backLightTarget = 68f;
                    moonGlow = 1.78f;
                    coronaScale = 1.18f;
                    break;
                case TohnoQtePhase.OutroWin:
                    targetCrimson = 1.95f;
                    targetCyan = 3.20f;
                    pulseFreq = 3.2f;
                    backLightTarget = 56f;
                    moonGlow = 1.58f;
                    coronaScale = 1.12f;
                    break;
                case TohnoQtePhase.OutroFail:
                    targetCrimson = 1.85f;
                    targetCyan = 0.12f;
                    pulseFreq = 1.8f;
                    backLightTarget = 34f;
                    moonGlow = 1.18f;
                    coronaScale = 0.96f;
                    break;
                default:
                    targetCrimson = 1.25f;
                    targetCyan = 0.38f;
                    pulseFreq = 2.0f;
                    backLightTarget = 42f;
                    moonGlow = 1.28f;
                    coronaScale = 1.00f;
                    break;
            }

            if (bulletTime)
            {
                targetCrimson *= 1.18f;
                targetCyan *= 1.32f;
            }

            float lerpStep = stepDt > 0f ? 1f - Mathf.Exp(-7.5f * stepDt) : 1f;
            smoothedCrimsonIntensity = Mathf.Lerp(smoothedCrimsonIntensity, targetCrimson, lerpStep);
            smoothedCyanIntensity = Mathf.Lerp(smoothedCyanIntensity, targetCyan, lerpStep);

            float waveA = 0.86f + 0.14f * Mathf.Sin(animTime * pulseFreq);
            float waveB = 0.82f + 0.18f * Mathf.Sin(animTime * (pulseFreq * 1.33f) + 1.1f);

            Color primaryCrackColor = isDual
                ? Color.Lerp(CrimsonPrimary, ScarletHot, 0.45f)
                : (isTohnoMirror ? CrimsonPrimary : Color.Lerp(CrimsonPrimary, VioletNanaya, 0.20f));
            Color secondaryCrackColor = Color.Lerp(CyanMystic, branchAccent, mysticFlare ? 0.25f : 0.10f);

            // 1. Update custom Mindscape Mirror Floor uniforms
            if (floorMat != null)
            {
                floorMat.SetColor(FloorCrimsonColorId, primaryCrackColor);
                floorMat.SetColor(FloorCyanColorId, secondaryCrackColor);
                floorMat.SetColor(FloorMoonColorId, isDual ? ScarletHot : CrimsonPrimary);
                floorMat.SetVector(FloorIntensityParamsId, new Vector4(
                    smoothedCrimsonIntensity * waveA,
                    smoothedCyanIntensity * waveB,
                    animTime,
                    mysticFlare ? 1f : 0f));
                floorMat.SetVector(FloorStageOriginId, new Vector4(StageOrigin.x, StageOrigin.y, StageOrigin.z, 0f));
                floorMat.SetVector(FloorFighterAId, new Vector4(fighterAXZ.x, fighterAXZ.y, fighterAGlow, fighterAShadow));
                floorMat.SetVector(FloorFighterBId, new Vector4(fighterBXZ.x, fighterBXZ.y, fighterBGlow, fighterBShadow));
                floorMat.SetColor(FloorFighterAColId, fighterAColor);
                floorMat.SetColor(FloorFighterBColId, fighterBColor);
                floorMat.SetVector(FloorImpactDataId, new Vector4(impactLocalXZ.x, impactLocalXZ.y, impactAge, impactStrength));
                floorMat.SetColor(FloorImpactColorId, impactColor);
            }

            // 2. Update rim-lit obsidian cathedral shards
            if (silhouetteMat != null)
            {
                silhouetteMat.SetColor(SilRimColorId, isDual ? ScarletHot : CrimsonPrimary);
                silhouetteMat.SetColor(SilCrackColorId, mysticFlare ? secondaryCrackColor : primaryCrackColor);
                silhouetteMat.SetVector(SilParamsId, new Vector4(
                    1.05f + smoothedCrimsonIntensity * 0.25f,
                    0.32f + (mysticFlare ? 0.75f : 0.18f),
                    animTime,
                    15.5f));
                Vector3 moonWS = StageOrigin + MoonLocalPos;
                silhouetteMat.SetVector(SilMoonPosId, new Vector4(moonWS.x, moonWS.y, moonWS.z, 0f));
            }

            // 3. Update blazing 3D floor + aerial Death Lines
            Color floorRedCol = primaryCrackColor * (smoothedCrimsonIntensity * waveA * 1.10f);
            floorRedCol.a = 1f;
            Color floorCyanCol = secondaryCrackColor * (smoothedCyanIntensity * waveB * 1.05f);
            floorCyanCol.a = 1f;
            SetMatColor(floorCrimsonMat, floorRedCol);
            SetMatColor(floorCyanMat, floorCyanCol);
            SetMatColor(airCrimsonMat, floorRedCol * 0.72f);
            SetMatColor(airCyanMat, floorCyanCol * 0.78f);

            // 4. Update procedural HDR Tsukihime Blood Moon + Corona + drifting backlit blood clouds
            if (moonMat != null && moonTransform != null)
            {
                moonMat.SetColor(MoonCoreColorId, isDual
                    ? new Color(1.48f, 0.14f, 0.16f, 1f)
                    : new Color(1.38f, 0.18f, 0.24f, 1f));
                moonMat.SetColor(SilRimColorId, isDual
                    ? new Color(1.15f, 0.14f, 0.16f, 1f)
                    : new Color(1.00f, 0.08f, 0.20f, 1f));
                moonMat.SetColor(MoonMysticColorId, secondaryCrackColor);
                moonMat.SetVector(SilParamsId, new Vector4(
                    moonGlow * 0.96f,
                    animTime,
                    mysticFlare ? 1f : 0f,
                    isDual ? 1f : 0f));
                float breath = coronaScale * (1f + 0.015f * Mathf.Sin(animTime * 1.25f));
                moonTransform.localScale = new Vector3(breath, breath, 1f);
            }

            if (cloudATransform != null)
            {
                float driftA = Mathf.Sin(animTime * 0.14f) * 7.5f;
                cloudATransform.localPosition = new Vector3(driftA - 4f, 6.2f, 52.5f);
                if (cloudMatA != null)
                    SetMatColor(cloudMatA, (isDual ? ScarletHot : CrimsonPrimary) * (0.34f + 0.08f * waveA));
            }
            if (cloudBTransform != null)
            {
                float driftB = Mathf.Cos(animTime * 0.11f + 0.8f) * 8.5f;
                cloudBTransform.localPosition = new Vector3(driftB + 5f, 11.4f, 47.0f);
                if (cloudMatB != null)
                    SetMatColor(cloudMatB, Color.Lerp(CrimsonPrimary, VioletNanaya, isDual ? 0.08f : (isTohnoMirror ? 0.05f : 0.30f)) * (0.26f + 0.06f * waveB));
            }

            if (airLinesRoot != null)
            {
                float driftY = Mathf.Sin(animTime * 0.85f) * 0.12f;
                airLinesRoot.localPosition = new Vector3(0f, driftY, 0f);
                airLinesRoot.localRotation = Quaternion.Euler(0f, animTime * (mysticFlare ? 3.5f : 1.2f), 0f);
            }

            // 5. Update sculpted 4-light anime rim lighting following duelists (balanced to keep faces & uniforms crisp)
            Vector2 midXZ = (fighterAXZ + fighterBXZ) * 0.5f;
            if (crimsonBackLight != null)
            {
                crimsonBackLight.transform.localPosition = new Vector3(midXZ.x, 4.2f, midXZ.y + 8.6f);
                crimsonBackLight.color = isDual ? new Color(1.00f, 0.14f, 0.18f) : new Color(1.00f, 0.12f, 0.28f);
                crimsonBackLight.intensity = backLightTarget * 0.44f * (0.94f + 0.06f * Mathf.Sin(animTime * pulseFreq));
            }
            if (keyMoonLight != null)
            {
                keyMoonLight.transform.localPosition = new Vector3(midXZ.x - 6.6f, 6.2f, midXZ.y - 6.0f);
                keyMoonLight.color = Color.Lerp(new Color(0.76f, 0.84f, 0.98f), new Color(0.66f, 0.86f, 1.00f), mysticFlare ? 0.30f : 0f);
                keyMoonLight.intensity = bulletTime ? 5.2f : 4.2f;
            }
            if (mysticAccentLight != null)
            {
                mysticAccentLight.transform.localPosition = new Vector3(midXZ.x + 5.6f, 3.2f, midXZ.y - 3.4f);
                mysticAccentLight.color = mysticFlare ? CyanMystic : (isDual ? ScarletHot : (isTohnoMirror ? CyanMystic : VioletNanaya));
                mysticAccentLight.intensity = mysticFlare ? 5.8f : (phase == TohnoQtePhase.OutroFail ? 3.2f : 4.6f);
            }
            if (floorBounceLight != null)
            {
                floorBounceLight.transform.localPosition = new Vector3(midXZ.x, 0.72f, midXZ.y + 0.3f);
                floorBounceLight.color = mysticFlare ? Color.Lerp(primaryCrackColor, CyanMystic, 0.42f) : primaryCrackColor;
                floorBounceLight.intensity = mysticFlare ? 3.2f : 2.4f;
            }

            Transform camT = cam != null ? cam.transform : null;
            UpdateEmbers(camT, mysticFlare, isDual, branchAccent);
            UpdateDeathPoints(camT, mysticFlare, isDual, secondaryCrackColor);
        }

        public void Dispose(bool immediate)
        {
            RestoreMindscapeAtmosphere();

            if (stageRoot != null)
            {
                DestroyObj(stageRoot, immediate);
                stageRoot = null;
            }
            for (int i = 0; i < ownedMeshes.Count; i++)
                DestroyObj(ownedMeshes[i], immediate);
            for (int i = 0; i < ownedMaterials.Count; i++)
                DestroyObj(ownedMaterials[i], immediate);
            for (int i = 0; i < ownedTextures.Count; i++)
                DestroyObj(ownedTextures[i], immediate);

            ownedMeshes.Clear();
            ownedMaterials.Clear();
            ownedTextures.Clear();

            airLinesRoot = null;
            moonTransform = null;
            cloudATransform = null;
            cloudBTransform = null;
            floorMat = null;
            silhouetteMat = null;
            floorCrimsonMat = null;
            floorCyanMat = null;
            airCrimsonMat = null;
            airCyanMat = null;
            moonMat = null;
            cloudMatA = null;
            cloudMatB = null;
            emberMat = null;
            deathPointMat = null;
            keyMoonLight = null;
            crimsonBackLight = null;
            mysticAccentLight = null;
            floorBounceLight = null;
            emberMesh = null;
            emberSpecs = null;
            deathPointMesh = null;
            deathPoints = null;
        }

        // --- Scene Atmosphere Isolation (prevents Fuyuki sun/skybox from washing out dark Mindscape) ---

        void ApplyMindscapeAtmosphere()
        {
            if (atmosphereApplied)
                return;
            atmosphereApplied = true;

            savedFog = RenderSettings.fog;
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientSky = RenderSettings.ambientSkyColor;
            savedAmbientEquator = RenderSettings.ambientEquatorColor;
            savedAmbientGround = RenderSettings.ambientGroundColor;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.095f, 0.080f, 0.135f, 1f);
            RenderSettings.reflectionIntensity = 0.08f;

            savedDirLights.Clear();
            var allLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                var l = allLights[i];
                if (l == null || l.type != LightType.Directional) continue;
                savedDirLights.Add(new SavedDirLight
                {
                    Light = l,
                    Intensity = l.intensity,
                    Color = l.color,
                    Enabled = l.enabled,
                });
                l.intensity = l.intensity * 0.22f;
                l.color = new Color(0.56f, 0.50f, 0.68f, 1f);
            }
        }

        void RestoreMindscapeAtmosphere()
        {
            if (!atmosphereApplied)
                return;
            atmosphereApplied = false;

            RenderSettings.fog = savedFog;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientSkyColor = savedAmbientSky;
            RenderSettings.ambientEquatorColor = savedAmbientEquator;
            RenderSettings.ambientGroundColor = savedAmbientGround;
            RenderSettings.reflectionIntensity = savedReflectionIntensity;

            for (int i = 0; i < savedDirLights.Count; i++)
            {
                var s = savedDirLights[i];
                if (s.Light == null) continue;
                s.Light.intensity = s.Intensity;
                s.Light.color = s.Color;
                s.Light.enabled = s.Enabled;
            }
            savedDirLights.Clear();
        }

        // --- Lazy Procedural Stage Construction ---

        void EnsureBuilt()
        {
            if (stageRoot != null)
                return;

            stageRoot = new GameObject("TohnoQteMindscapeArena") { hideFlags = HideFlags.DontSave };
            stageRoot.transform.SetPositionAndRotation(StageOrigin, Quaternion.identity);

            // 1. Custom URP Obsidian Mirror Floor (zero skybox washout, live Blood Moon reflection & impact ripples)
            var floorShader = Shader.Find("Fbt/QteMindscapeFloor") ?? Shader.Find("Universal Render Pipeline/Unlit");
            floorMat = Track(new Material(floorShader) { name = "QteObsidianMirrorFloorMat", hideFlags = HideFlags.DontSave });
            floorMat.SetVector(FloorStageOriginId, new Vector4(StageOrigin.x, StageOrigin.y, StageOrigin.z, 0f));
            var floorMesh = Track(BuildCircularFloorMesh("QteObsidianFloor", FloorRadius, 72, 8));
            CreateMeshChild(stageRoot.transform, "ObsidianFloor", floorMesh, floorMat, Vector3.zero, castShadows: false);

            // 2. Blazing White-Core Floor & Aerial Death Lines
            var lineGlowTex = Track(BuildLineGlowTexture(32));
            floorCrimsonMat = Track(CreateAdditiveMaterial("QteDeathLinesFloorCrimson", CrimsonPrimary, lineGlowTex, 3020));
            floorCyanMat = Track(CreateAdditiveMaterial("QteDeathLinesFloorCyan", CyanMystic * 0.55f, lineGlowTex, 3024));
            airCrimsonMat = Track(CreateAdditiveMaterial("QteDeathLinesAirCrimson", CrimsonPrimary * 0.80f, lineGlowTex, 3036));
            airCyanMat = Track(CreateAdditiveMaterial("QteDeathLinesAirCyan", CyanMystic * 0.55f, lineGlowTex, 3040));

            var floorCrimsonMesh = Track(BuildFloorDeathLinesMesh("QteDeathLinesFloorCrimsonMesh", seed: 1707, primaryCount: 16, baseWidth: 0.085f, maxRadius: 20.0f));
            var floorCyanMesh = Track(BuildFloorDeathLinesMesh("QteDeathLinesFloorCyanMesh", seed: 2903, primaryCount: 12, baseWidth: 0.056f, maxRadius: 17.5f));
            CreateMeshChild(stageRoot.transform, "DeathLinesFloorCrimson", floorCrimsonMesh, floorCrimsonMat, new Vector3(0f, 0.022f, 0f), castShadows: false);
            CreateMeshChild(stageRoot.transform, "DeathLinesFloorCyan", floorCyanMesh, floorCyanMat, new Vector3(0f, 0.030f, 0f), castShadows: false);

            var airGo = new GameObject("DeathLinesAerialRoot") { hideFlags = HideFlags.DontSave };
            airGo.transform.SetParent(stageRoot.transform, false);
            airLinesRoot = airGo.transform;

            var airCrimsonMesh = Track(BuildAerialDeathLinesMesh("QteDeathLinesAirCrimsonMesh", seed: 4109, ribbonCount: 16, width: 0.048f));
            var airCyanMesh = Track(BuildAerialDeathLinesMesh("QteDeathLinesAirCyanMesh", seed: 6311, ribbonCount: 12, width: 0.034f));
            CreateMeshChild(airLinesRoot, "DeathLinesAirCrimson", airCrimsonMesh, airCrimsonMat, Vector3.zero, castShadows: false);
            CreateMeshChild(airLinesRoot, "DeathLinesAirCyan", airCyanMesh, airCyanMat, Vector3.zero, castShadows: false);

            // 3. Procedural HDR Tsukihime Blood Moon + Seamless Eclipse Corona (zero banding, zero fog) + Drifting Crimson Clouds
            var moonShader = Shader.Find("Fbt/QteMindscapeMoon") ?? Shader.Find("Universal Render Pipeline/Unlit");
            moonMat = Track(new Material(moonShader) { name = "QteCrimsonMoonMat", hideFlags = HideFlags.DontSave });

            var cloudTex = Track(BuildMistCloudTexture(256, 128));
            cloudMatA = Track(CreateAdditiveMaterial("QteCrimsonCloudA", CrimsonPrimary * 0.32f, cloudTex, 2982));
            cloudMatB = Track(CreateAdditiveMaterial("QteCrimsonCloudB", CrimsonPrimary * 0.24f, cloudTex, 2986));

            var moonMesh = Track(BuildFacingQuadMesh("QteCrimsonMoonMesh", MoonQuadSize, MoonQuadSize));
            var cloudMeshA = Track(BuildFacingQuadMesh("QteCloudMeshA", 54f, 14f));
            var cloudMeshB = Track(BuildFacingQuadMesh("QteCloudMeshB", 48f, 12f));

            var moonObj = CreateMeshChild(stageRoot.transform, "CrimsonMoon", moonMesh, moonMat, MoonLocalPos, castShadows: false);
            moonTransform = moonObj.transform;

            var cloudAObj = CreateMeshChild(stageRoot.transform, "CrimsonMistCloudA", cloudMeshA, cloudMatA, new Vector3(-4f, 6.2f, 52.5f), castShadows: false);
            cloudATransform = cloudAObj.transform;
            var cloudBObj = CreateMeshChild(stageRoot.transform, "CrimsonMistCloudB", cloudMeshB, cloudMatB, new Vector3(5f, 11.4f, 47.0f), castShadows: false);
            cloudBTransform = cloudBObj.transform;

            // 4. Sleek Rim-Lit Shattered Obsidian Cathedral / Torii Silhouette Blades
            var silShader = Shader.Find("Fbt/QteMindscapeSilhouette") ?? Shader.Find("Universal Render Pipeline/Unlit");
            silhouetteMat = Track(new Material(silShader) { name = "QteObsidianSilhouetteMat", hideFlags = HideFlags.DontSave });
            BuildShatteredSilhouettes();

            // 5. Rising Crimson / Cyan Embers + Shimmering Death-Point Star Nodes
            BuildEmberSystem();
            BuildDeathPointSystem();

            // 6. Sculpted 4-Light Anime Rim Rig
            keyMoonLight = CreatePointLight("QteMoonKeyLight", new Vector3(-4.0f, 4.6f, -3.8f),
                new Color(0.76f, 0.86f, 1.00f), range: 26f, intensity: 23f);
            crimsonBackLight = CreatePointLight("QteCrimsonBackLight", new Vector3(0.0f, 3.6f, 6.8f),
                new Color(1.00f, 0.12f, 0.26f), range: 34f, intensity: 44f);
            mysticAccentLight = CreatePointLight("QteMysticAccentLight", new Vector3(3.4f, 2.2f, -2.0f),
                VioletNanaya, range: 22f, intensity: 13.5f);
            floorBounceLight = CreatePointLight("QteFloorBounceLight", new Vector3(0.0f, 0.65f, 0.3f),
                CrimsonPrimary, range: 16f, intensity: 7.0f);
        }

        void BuildShatteredSilhouettes()
        {
            // Razor-sharp asymmetric fractured obsidian blades placed cleanly outside the Blood Moon corridor (+Z)
            // and camera swing arc (-Z), rising cleanly from mist via QteMindscapeSilhouette's base fade.
            float[] azimuthDeg = { -34f, 33f, -66f, 64f, -108f, 110f, -148f, 146f };
            float[] radii      = { 21.5f, 20.5f, 18.5f, 19.2f, 17.5f, 18.0f, 21.0f, 22.0f };
            float[] heights    = { 15.8f, 13.6f, 11.8f, 13.2f, 10.6f, 11.4f, 9.8f, 12.0f };
            float[] widths     = { 1.45f, 1.25f, 1.15f, 1.30f, 1.10f, 1.20f, 1.05f, 1.35f };
            float[] leanDeg    = { 11f, -12f, 9f, -8f, 7f, -10f, 8f, -9f };

            for (int i = 0; i < azimuthDeg.Length; i++)
            {
                float rad = azimuthDeg[i] * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Sin(rad) * radii[i], -0.4f, Mathf.Cos(rad) * radii[i]);
                var mesh = Track(BuildShatteredBladeMesh($"QteShard_{i}", widths[i], heights[i], seed: 910 + i * 97));
                var go = CreateMeshChild(stageRoot.transform, $"ObsidianShard_{i}", mesh, silhouetteMat, pos, castShadows: false);
                go.transform.localRotation = Quaternion.Euler(leanDeg[i] * 0.45f, azimuthDeg[i] + 180f, leanDeg[i]);
            }
        }

        void BuildEmberSystem()
        {
            var emberTex = Track(BuildEmberTexture(32));
            emberMat = Track(CreateAdditiveMaterial("QteEmberMat", Color.white, emberTex, 3060));

            emberSpecs = new EmberSpec[EmberCount];
            var rng = new System.Random(19991231);
            Color hotCrimson = new Color(1.00f, 0.18f, 0.30f, 0.95f);
            Color emberScarlet = new Color(1.00f, 0.44f, 0.22f, 0.90f);
            Color paleCyan = new Color(0.28f, 0.94f, 1.00f, 0.92f);

            for (int i = 0; i < EmberCount; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 1.4f + Mathf.Sqrt((float)rng.NextDouble()) * 14.0f;
                bool isAccent = (i % 4) == 0;
                Color baseCol = isAccent
                    ? paleCyan
                    : Color.Lerp(hotCrimson, emberScarlet, (float)rng.NextDouble());

                emberSpecs[i] = new EmberSpec
                {
                    BasePos = new Vector3(Mathf.Cos(ang) * r, 0.05f + (float)rng.NextDouble() * 0.55f, Mathf.Sin(ang) * r),
                    RiseHeight = 5.5f + (float)rng.NextDouble() * 7.0f,
                    Speed = 0.09f + (float)rng.NextDouble() * 0.16f,
                    Phase = (float)rng.NextDouble(),
                    SwayAmp = 0.18f + (float)rng.NextDouble() * 0.38f,
                    SwayFreq = 1.0f + (float)rng.NextDouble() * 1.6f,
                    Size = 0.038f + (float)rng.NextDouble() * 0.068f,
                    IsAccent = isAccent,
                    BaseColor = baseCol,
                };
            }

            emberVerts = new Vector3[EmberCount * 4];
            emberUvs = new Vector2[EmberCount * 4];
            emberColors = new Color[EmberCount * 4];
            emberTris = new int[EmberCount * 6];
            FillQuadIndices(EmberCount, emberUvs, emberTris);

            emberMesh = Track(new Mesh { name = "QteMindscapeEmbers", hideFlags = HideFlags.DontSave });
            emberMesh.MarkDynamic();
            emberMesh.vertices = emberVerts;
            emberMesh.uv = emberUvs;
            emberMesh.colors = emberColors;
            emberMesh.triangles = emberTris;
            emberMesh.bounds = new Bounds(new Vector3(0f, 5f, 0f), new Vector3(36f, 16f, 36f));

            CreateMeshChild(stageRoot.transform, "MindscapeEmbers", emberMesh, emberMat, Vector3.zero, castShadows: false);
        }

        void BuildDeathPointSystem()
        {
            var starTex = Track(BuildDeathPointStarTexture(64));
            deathPointMat = Track(CreateAdditiveMaterial("QteDeathPointMat", Color.white, starTex, 3054));

            deathPoints = new DeathPointSpec[DeathPointCount];
            var rng = new System.Random(20001225);
            for (int i = 0; i < DeathPointCount; i++)
            {
                float ang = (i / (float)DeathPointCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.3f;
                float r = 4.6f + (float)rng.NextDouble() * 7.5f;
                float y = 0.85f + (float)rng.NextDouble() * 3.8f;
                deathPoints[i] = new DeathPointSpec
                {
                    LocalPos = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r),
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    BaseSize = 0.22f + (float)rng.NextDouble() * 0.20f,
                    IsCyan = (i % 3) == 0,
                };
            }

            dpVerts = new Vector3[DeathPointCount * 4];
            dpUvs = new Vector2[DeathPointCount * 4];
            dpColors = new Color[DeathPointCount * 4];
            dpTris = new int[DeathPointCount * 6];
            FillQuadIndices(DeathPointCount, dpUvs, dpTris);

            deathPointMesh = Track(new Mesh { name = "QteDeathPointNodes", hideFlags = HideFlags.DontSave });
            deathPointMesh.MarkDynamic();
            deathPointMesh.vertices = dpVerts;
            deathPointMesh.uv = dpUvs;
            deathPointMesh.colors = dpColors;
            deathPointMesh.triangles = dpTris;
            deathPointMesh.bounds = new Bounds(new Vector3(0f, 3f, 0f), new Vector3(32f, 12f, 32f));

            CreateMeshChild(stageRoot.transform, "MindscapeDeathPoints", deathPointMesh, deathPointMat, Vector3.zero, castShadows: false);
        }

        void UpdateEmbers(Transform camTransform, bool mysticFlare, bool isSaju, Color branchAccent)
        {
            if (emberMesh == null || emberSpecs == null) return;

            Vector3 right = camTransform != null ? camTransform.right : Vector3.right;
            Vector3 up = camTransform != null ? camTransform.up : Vector3.up;
            float speedBoost = mysticFlare ? 1.65f : (isSaju ? 1.25f : 1.0f);

            for (int i = 0; i < emberSpecs.Length; i++)
            {
                ref readonly var sp = ref emberSpecs[i];
                float life = Mathf.Repeat(sp.Phase + animTime * sp.Speed * speedBoost, 1f);
                float fade = Mathf.Sin(life * Mathf.PI);
                float twinkle = 0.58f + 0.42f * Mathf.Sin(animTime * (3.6f + sp.SwayFreq) + sp.Phase * 24f);

                float swayX = Mathf.Sin(animTime * sp.SwayFreq + sp.Phase * 11f) * sp.SwayAmp;
                float swayZ = Mathf.Cos(animTime * sp.SwayFreq * 0.85f + sp.Phase * 8f) * sp.SwayAmp;

                Vector3 center = new Vector3(
                    sp.BasePos.x + swayX,
                    sp.BasePos.y + life * sp.RiseHeight,
                    sp.BasePos.z + swayZ);

                float sz = sp.Size * (0.65f + 0.55f * fade) * (mysticFlare ? 1.28f : 1.0f);
                Vector3 rx = right * sz;
                Vector3 uy = up * (sz * 1.45f);

                Color c = sp.IsAccent
                    ? Color.Lerp(sp.BaseColor, branchAccent, 0.35f) * (mysticFlare ? 1.65f : 0.72f)
                    : sp.BaseColor * (mysticFlare ? 1.38f : 1.12f);
                float a = sp.BaseColor.a * fade * twinkle;
                c = new Color(c.r * a, c.g * a, c.b * a, a);

                int v = i * 4;
                emberVerts[v + 0] = center - rx - uy;
                emberVerts[v + 1] = center + rx - uy;
                emberVerts[v + 2] = center + rx + uy;
                emberVerts[v + 3] = center - rx + uy;
                emberColors[v + 0] = emberColors[v + 1] = emberColors[v + 2] = emberColors[v + 3] = c;
            }

            emberMesh.vertices = emberVerts;
            emberMesh.colors = emberColors;
        }

        void UpdateDeathPoints(Transform camTransform, bool mysticFlare, bool isSaju, Color cyanAccent)
        {
            if (deathPointMesh == null || deathPoints == null) return;

            Vector3 right = camTransform != null ? camTransform.right : Vector3.right;
            Vector3 up = camTransform != null ? camTransform.up : Vector3.up;
            float baseBoost = mysticFlare ? 1.55f : 0.42f;

            for (int i = 0; i < deathPoints.Length; i++)
            {
                ref readonly var dp = ref deathPoints[i];
                float pulse = 0.55f + 0.45f * Mathf.Sin(animTime * (mysticFlare ? 6.5f : 2.6f) + dp.Phase);
                float sz = dp.BaseSize * (mysticFlare ? 1.35f : 0.85f) * (0.85f + 0.30f * pulse);
                Vector3 center = dp.LocalPos + Vector3.up * (Mathf.Sin(animTime * 1.1f + dp.Phase) * 0.14f);

                Vector3 rx = right * sz;
                Vector3 uy = up * sz;
                Color raw = dp.IsCyan
                    ? cyanAccent
                    : (isSaju ? ScarletHot : CrimsonPrimary);
                float a = Mathf.Clamp01(baseBoost * pulse);
                Color c = new Color(raw.r * a, raw.g * a, raw.b * a, a);

                int v = i * 4;
                dpVerts[v + 0] = center - rx - uy;
                dpVerts[v + 1] = center + rx - uy;
                dpVerts[v + 2] = center + rx + uy;
                dpVerts[v + 3] = center - rx + uy;
                dpColors[v + 0] = dpColors[v + 1] = dpColors[v + 2] = dpColors[v + 3] = c;
            }

            deathPointMesh.vertices = dpVerts;
            deathPointMesh.colors = dpColors;
        }

        static void FillQuadIndices(int count, Vector2[] uvs, int[] tris)
        {
            for (int i = 0; i < count; i++)
            {
                int v = i * 4;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);

                int t = i * 6;
                tris[t + 0] = v + 0; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 0; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
        }

        // --- Procedural Meshes ---

        static Mesh BuildCircularFloorMesh(string name, float radius, int segs, int rings)
        {
            int vertCount = 1 + rings * (segs + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new List<int>(segs * 3 + (rings - 1) * segs * 6);

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int r = 1; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = radius * t;
                int rowStart = 1 + (r - 1) * (segs + 1);
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float cs = Mathf.Cos(a);
                    float sn = Mathf.Sin(a);
                    int idx = rowStart + s;
                    verts[idx] = new Vector3(cs * rad, 0f, sn * rad);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(0.5f + cs * 0.5f * t, 0.5f + sn * 0.5f * t);
                }
            }

            for (int s = 0; s < segs; s++)
            {
                tris.Add(0); tris.Add(1 + s + 1); tris.Add(1 + s);
            }

            for (int r = 1; r < rings; r++)
            {
                int row0 = 1 + (r - 1) * (segs + 1);
                int row1 = 1 + r * (segs + 1);
                for (int s = 0; s < segs; s++)
                {
                    int i0 = row0 + s; int i1 = row0 + s + 1;
                    int o0 = row1 + s; int o1 = row1 + s + 1;
                    tris.Add(i0); tris.Add(o1); tris.Add(o0);
                    tris.Add(i0); tris.Add(i1); tris.Add(o1);
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildFloorDeathLinesMesh(string name, int seed, int primaryCount, float baseWidth, float maxRadius)
        {
            var rng = new System.Random(seed);
            var verts = new List<Vector3>(2048);
            var uvs = new List<Vector2>(2048);
            var cols = new List<Color>(2048);
            var tris = new List<int>(3072);

            for (int i = 0; i < primaryCount; i++)
            {
                float startAng = (i / (float)primaryCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.24f;
                float startR = 0.45f + (float)rng.NextDouble() * 2.1f;
                Vector3 p = new Vector3(Mathf.Cos(startAng) * startR, 0f, Mathf.Sin(startAng) * startR);
                float dirAng = startAng + ((float)rng.NextDouble() - 0.5f) * 0.48f;

                int segments = 8 + rng.Next(6);
                AddJaggedFloorPath(rng, verts, uvs, cols, tris, p, dirAng, segments, baseWidth, maxRadius, allowBranch: true);
            }

            for (int c = 0; c < 6; c++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float offset = ((float)rng.NextDouble() - 0.5f) * 3.8f;
                Vector3 fwd = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 perp = new Vector3(-fwd.z, 0f, fwd.x);
                Vector3 start = -fwd * 6.0f + perp * offset;
                AddJaggedFloorPath(rng, verts, uvs, cols, tris, start, a, 7, baseWidth * 0.85f, maxRadius, allowBranch: false);
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddJaggedFloorPath(
            System.Random rng,
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 start, float angleRad, int segments, float width, float maxRadius, bool allowBranch)
        {
            Vector3 cur = start;
            float curAng = angleRad;
            for (int s = 0; s < segments; s++)
            {
                float t0 = s / (float)segments;
                float t1 = (s + 1) / (float)segments;
                float stepLen = 1.05f + (float)rng.NextDouble() * 1.35f;
                curAng += ((float)rng.NextDouble() - 0.5f) * 0.68f;
                Vector3 next = cur + new Vector3(Mathf.Cos(curAng) * stepLen, 0f, Mathf.Sin(curAng) * stepLen);

                float taper0 = Mathf.Clamp01(1f - t0 * 0.65f) * (s == 0 ? 0.35f : 1f);
                float taper1 = Mathf.Clamp01(1f - t1 * 0.82f);
                float rim0 = 1f - Mathf.SmoothStep(maxRadius * 0.50f, maxRadius, cur.magnitude);
                float rim1 = 1f - Mathf.SmoothStep(maxRadius * 0.50f, maxRadius, next.magnitude);

                AppendFlatRibbonQuad(verts, uvs, cols, tris, cur, next, width * taper0, width * taper1,
                    rim0 * (s == 0 ? 0.50f : 1f), rim1 * (s == segments - 1 ? 0.12f : 1f));

                if (allowBranch && s >= 2 && s <= segments - 3 && rng.NextDouble() < 0.42)
                {
                    float sign = rng.Next(2) == 0 ? 1f : -1f;
                    float branchAng = curAng + sign * (0.45f + (float)rng.NextDouble() * 0.50f);
                    AddJaggedFloorPath(rng, verts, uvs, cols, tris, next, branchAng, 3 + rng.Next(3), width * 0.60f, maxRadius, allowBranch: false);
                }

                cur = next;
                if (cur.magnitude > maxRadius) break;
            }
        }

        static void AppendFlatRibbonQuad(
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 p0, Vector3 p1, float w0, float w1, float a0, float a1)
        {
            Vector3 d = p1 - p0;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-5f) return;
            d.Normalize();
            Vector3 right = new Vector3(d.z, 0f, -d.x);
            float hw0 = Mathf.Max(0.008f, w0 * 0.5f);
            float hw1 = Mathf.Max(0.005f, w1 * 0.5f);

            int b = verts.Count;
            verts.Add(p0 - right * hw0);
            verts.Add(p0 + right * hw0);
            verts.Add(p1 + right * hw1);
            verts.Add(p1 - right * hw1);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));

            float ca0 = Mathf.Clamp01(a0);
            float ca1 = Mathf.Clamp01(a1);
            Color c0 = new Color(ca0, ca0, ca0, ca0);
            Color c1 = new Color(ca1, ca1, ca1, ca1);
            cols.Add(c0); cols.Add(c0); cols.Add(c1); cols.Add(c1);

            tris.Add(b + 0); tris.Add(b + 3); tris.Add(b + 2);
            tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 1);
        }

        static Mesh BuildAerialDeathLinesMesh(string name, int seed, int ribbonCount, float width)
        {
            var rng = new System.Random(seed);
            var verts = new List<Vector3>(1024);
            var uvs = new List<Vector2>(1024);
            var cols = new List<Color>(1024);
            var tris = new List<int>(1536);

            for (int i = 0; i < ribbonCount; i++)
            {
                float ang = (i / (float)ribbonCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.25f;
                float r = 6.2f + (float)rng.NextDouble() * 8.6f;
                float y = 0.8f + (float)rng.NextDouble() * 4.5f;

                Vector3 center = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                Vector3 tangent = new Vector3(-Mathf.Sin(ang), ((float)rng.NextDouble() - 0.45f) * 1.15f, Mathf.Cos(ang)).normalized;
                Vector3 radialOut = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 side = Vector3.Cross(tangent, radialOut).normalized;
                if (side.sqrMagnitude < 1e-4f) side = Vector3.up;

                int segs = 5 + rng.Next(4);
                float totalLen = 2.2f + (float)rng.NextDouble() * 3.4f;
                Vector3 p = center - tangent * (totalLen * 0.5f);

                for (int s = 0; s < segs; s++)
                {
                    float t0 = s / (float)segs;
                    float t1 = (s + 1) / (float)segs;
                    float kink = ((float)rng.NextDouble() - 0.5f) * 0.44f;
                    Vector3 next = p + tangent * (totalLen / segs) + side * kink;

                    float env0 = Mathf.Sin(t0 * Mathf.PI);
                    float env1 = Mathf.Sin(t1 * Mathf.PI);
                    float hw0 = width * (0.25f + 0.85f * env0);
                    float hw1 = width * (0.25f + 0.85f * env1);

                    Append3DRibbonQuad(verts, uvs, cols, tris, p, next, side, hw0, hw1, env0, env1);
                    Append3DRibbonQuad(verts, uvs, cols, tris, p, next, radialOut, hw0 * 0.78f, hw1 * 0.78f, env0 * 0.85f, env1 * 0.85f);
                    p = next;
                }
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Append3DRibbonQuad(
            List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 p0, Vector3 p1, Vector3 perpAxis, float hw0, float hw1, float a0, float a1)
        {
            int b = verts.Count;
            verts.Add(p0 - perpAxis * hw0);
            verts.Add(p0 + perpAxis * hw0);
            verts.Add(p1 + perpAxis * hw1);
            verts.Add(p1 - perpAxis * hw1);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));

            float ca0 = Mathf.Clamp01(a0);
            float ca1 = Mathf.Clamp01(a1);
            Color c0 = new Color(ca0, ca0, ca0, ca0);
            Color c1 = new Color(ca1, ca1, ca1, ca1);
            cols.Add(c0); cols.Add(c0); cols.Add(c1); cols.Add(c1);

            tris.Add(b + 0); tris.Add(b + 3); tris.Add(b + 2);
            tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 1);
        }

        static Mesh BuildFacingQuadMesh(string name, float width, float height)
        {
            float hx = width * 0.5f;
            float hy = height * 0.5f;
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = new[]
            {
                new Vector3(-hx, -hy, 0f),
                new Vector3( hx, -hy, 0f),
                new Vector3( hx,  hy, 0f),
                new Vector3(-hx,  hy, 0f),
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        // Sharp angular diamond/obsidian blade shard (sleek dramatic silhouette, not chunky low-poly cones)
        static Mesh BuildShatteredBladeMesh(string name, float width, float height, int seed)
        {
            var rng = new System.Random(seed);
            const int sides = 4;
            var bot = new Vector3[sides];
            var mid = new Vector3[sides];
            var top = new Vector3[sides];

            float hx = width * 0.55f;
            float hz = width * 0.24f;
            float midH = height * 0.58f;
            float skew = ((float)rng.NextDouble() - 0.5f) * 0.45f;

            Vector2[] profile =
            {
                new Vector2(-hx, 0f),
                new Vector2(0f, hz),
                new Vector2(hx, 0f),
                new Vector2(0f, -hz),
            };

            for (int i = 0; i < sides; i++)
            {
                float jitter = 0.85f + (float)rng.NextDouble() * 0.30f;
                bot[i] = new Vector3(profile[i].x * jitter, 0f, profile[i].y * jitter);
                mid[i] = new Vector3(profile[i].x * 0.82f + skew * 0.5f, midH, profile[i].y * 0.78f);
                top[i] = new Vector3(profile[i].x * 0.22f + skew, height + (i == 0 ? 1.1f : 0f), profile[i].y * 0.22f);
            }

            Vector3 apex = new Vector3(skew * 1.25f, height + height * 0.16f, 0f);
            var verts = new List<Vector3>(sides * 12);
            var norms = new List<Vector3>(sides * 12);
            var uvs = new List<Vector2>(sides * 12);
            var tris = new List<int>(sides * 18);

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddOutwardQuad(verts, norms, uvs, tris, bot[i], bot[next], mid[next], mid[i], new Vector3(0f, midH * 0.5f, 0f));
                AddOutwardQuad(verts, norms, uvs, tris, mid[i], mid[next], top[next], top[i], new Vector3(0f, (midH + height) * 0.5f, 0f));
                AddOutwardTri(verts, norms, uvs, tris, top[i], top[next], apex, new Vector3(0f, height, 0f));
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddOutwardQuad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 centerRef)
        {
            Vector3 normal = Vector3.Cross(d - a, b - a).normalized;
            Vector3 faceMid = (a + b + c + d) * 0.25f;
            bool flip = Vector3.Dot(normal, faceMid - centerRef) < 0f;
            if (flip) normal = -normal;

            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(0f, 1f));
            if (!flip) { t.Add(s); t.Add(s + 3); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 1); }
            else { t.Add(s); t.Add(s + 2); t.Add(s + 3); t.Add(s); t.Add(s + 1); t.Add(s + 2); }
        }

        static void AddOutwardTri(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
            Vector3 a, Vector3 b, Vector3 c, Vector3 centerRef)
        {
            Vector3 normal = Vector3.Cross(c - a, b - a).normalized;
            Vector3 faceMid = (a + b + c) / 3f;
            bool flip = Vector3.Dot(normal, faceMid - centerRef) < 0f;
            if (flip) normal = -normal;

            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(normal); n.Add(normal); n.Add(normal);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0.5f, 1f));
            if (!flip) { t.Add(s); t.Add(s + 2); t.Add(s + 1); }
            else { t.Add(s); t.Add(s + 1); t.Add(s + 2); }
        }

        // --- High-Contrast Tsukihime Procedural Textures ---

        static Texture2D BuildMistCloudTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false)
            {
                name = "QteMistCloudTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                float envY = 1f - Mathf.SmoothStep(0.15f, 0.92f, Mathf.Abs(ny));
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float envX = 1f - Mathf.SmoothStep(0.20f, 0.94f, Mathf.Abs(nx));
                    float wisp = Fbm(nx * 3.2f + 2.4f, ny * 5.8f - 1.7f, 4);
                    float detail = Fbm(nx * 7.5f - 1.1f, ny * 11.0f + 4.3f, 3);
                    float density = Mathf.SmoothStep(0.32f, 0.82f, wisp * 0.72f + detail * 0.28f);
                    float a = Mathf.Clamp01(density * envX * envY * 0.85f);
                    px[y * width + x] = new Color32(
                        (byte)Mathf.RoundToInt(255f * a),
                        (byte)Mathf.RoundToInt(225f * a),
                        (byte)Mathf.RoundToInt(235f * a),
                        (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Texture2D BuildLineGlowTexture(int size)
        {
            var tex = new Texture2D(4, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "QteDeathLineGlowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[4 * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y / (float)(size - 1)) * 2f - 1f;
                float dist = Mathf.Abs(v);
                float core = Mathf.Exp(-dist * dist * 22f);
                float halo = Mathf.Exp(-dist * 3.2f) * 0.65f * (1f - Mathf.SmoothStep(0.68f, 0.98f, dist));
                float alpha = Mathf.Clamp01(core + halo);
                byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                byte gb = (byte)Mathf.Clamp(Mathf.RoundToInt((core * 0.92f + halo * 0.45f) * 255f), 0, 255);
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                for (int x = 0; x < 4; x++)
                    px[y * 4 + x] = new Color32(r, gb, gb, a);
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Texture2D BuildDeathPointStarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "QteDeathPointStarTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float kill = 1f - Mathf.SmoothStep(0.62f, 0.96f, d);
                    float core = Mathf.Exp(-d * d * 28f);
                    float crossH = Mathf.Exp(-Mathf.Abs(ny) * 18f) * Mathf.Exp(-Mathf.Abs(nx) * 2.8f);
                    float crossV = Mathf.Exp(-Mathf.Abs(nx) * 18f) * Mathf.Exp(-Mathf.Abs(ny) * 2.8f);
                    float a = Mathf.Clamp01((core + (crossH + crossV) * 0.78f) * kill);
                    byte v = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(v, v, v, v);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Texture2D BuildEmberTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "QteEmberTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Clamp01(1f - d);
                    float a = core * core * core;
                    byte v = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(v, v, v, v);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(x * freq, y * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        static float ValueNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(
                Mathf.Lerp(Hash2D(ix, iy), Hash2D(ix + 1, iy), ux),
                Mathf.Lerp(Hash2D(ix, iy + 1), Hash2D(ix + 1, iy + 1), ux),
                uy);
        }

        static float Hash2D(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        static Material CreateAdditiveMaterial(string name, Color color, Texture2D tex, int renderQueue)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            SetMatColor(mat, color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = renderQueue;
            return mat;
        }

        static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        }

        GameObject CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, bool castShadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;
            return go;
        }

        Light CreatePointLight(string name, Vector3 localPos, Color color, float range, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(stageRoot.transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        Mesh Track(Mesh m) { if (m != null) ownedMeshes.Add(m); return m; }
        Material Track(Material m) { if (m != null) ownedMaterials.Add(m); return m; }
        Texture2D Track(Texture2D t) { if (t != null) ownedTextures.Add(t); return t; }

        static void DestroyObj(Object obj, bool immediate)
        {
            if (obj == null) return;
            if (immediate || !Application.isPlaying) Object.DestroyImmediate(obj);
            else Object.Destroy(obj);
        }
    }
}
