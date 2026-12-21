using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Isolated off-map 3D Tsukihime Mindscape arena for Tohno Shiki's evolution QTE trial:
    /// soft-feathered obsidian mirror water floor (<c>Fbt/QteMindscapeFloor</c>) with derivative-antialiased
    /// Death Lines, grounded fighter shadows/pools, and live impact ripples; compositional Blood Moon
    /// (<c>Fbt/QteMindscapeMoon</c>) with drifting crimson mist clouds; rising embers and Death-Point star
    /// nodes oriented cleanly from the live camera basis; and a deterministic 4-light anime key/rim rig
    /// completely isolated from Fuyuki's <see cref="MapSky"/> lighting presets.
    /// </summary>
    internal sealed class TohnoQteArenaView
    {
        internal static readonly Vector3 StageOrigin = new Vector3(0f, -260f, -440f);

        const float FloorRadius = 28f;
        const int EmberCount = 68;
        const int DeathPointCount = 12;
        const float MoonQuadSize = 48f;
        const float MoonDistance = 64f;

        static readonly Color CrimsonPrimary = new Color(1.00f, 0.10f, 0.24f, 1f);
        static readonly Color ScarletHot = new Color(1.00f, 0.22f, 0.24f, 1f);
        static readonly Color CyanMystic = new Color(0.20f, 0.90f, 1.00f, 1f);
        static readonly Color VioletNanaya = new Color(0.84f, 0.26f, 1.00f, 1f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FloorCrimsonColorId = Shader.PropertyToID("_CrimsonColor");
        static readonly int FloorCyanColorId = Shader.PropertyToID("_CyanColor");
        static readonly int FloorMoonColorId = Shader.PropertyToID("_MoonColor");
        static readonly int FloorIntensityParamsId = Shader.PropertyToID("_IntensityParams");
        static readonly int FloorStageOriginId = Shader.PropertyToID("_StageOrigin");
        static readonly int FloorMoonPosWsId = Shader.PropertyToID("_MoonPosWS");
        static readonly int FloorFighterAId = Shader.PropertyToID("_FighterA");
        static readonly int FloorFighterBId = Shader.PropertyToID("_FighterB");
        static readonly int FloorFighterAColId = Shader.PropertyToID("_FighterACol");
        static readonly int FloorFighterBColId = Shader.PropertyToID("_FighterBCol");
        static readonly int FloorImpactDataId = Shader.PropertyToID("_ImpactData");
        static readonly int FloorImpactColorId = Shader.PropertyToID("_ImpactColor");
        static readonly int MoonCoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int MoonRimColorId = Shader.PropertyToID("_RimColor");
        static readonly int MoonMysticColorId = Shader.PropertyToID("_MysticColor");
        static readonly int MoonParamsId = Shader.PropertyToID("_Params");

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
            public bool Enabled;
        }

        GameObject stageRoot;
        GameObject floorGo;
        GameObject embersGo;
        GameObject deathPointsGo;
        Transform moonTransform;
        Transform cloudATransform;
        Transform cloudBTransform;
        bool backdropSuppressed;

        Material floorMat;
        Material moonMat;
        Material cloudMatA;
        Material cloudMatB;
        Material emberMat;
        Material deathPointMat;

        Light lunarKeyDirLight;
        Light crimsonRimDirLight;
        Light tohnoAccentLight;
        Light nanayaAccentLight;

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

        readonly List<Mesh> ownedMeshes = new List<Mesh>(8);
        readonly List<Material> ownedMaterials = new List<Material>(8);
        readonly List<Texture2D> ownedTextures = new List<Texture2D>(6);
        readonly List<SavedDirLight> savedDirLights = new List<SavedDirLight>(4);

        bool atmosphereApplied;
        AmbientMode savedAmbientMode;
        Color savedAmbientLight;
        Color savedAmbientSky;
        Color savedAmbientEquator;
        Color savedAmbientGround;
        float savedReflectionIntensity;

        float animTime;
        float smoothedCrimsonIntensity = 1.15f;
        float smoothedCyanIntensity = 0.35f;

        Vector3 fighterALocal = new Vector3(0f, 0f, -2.4f);
        float fighterAVisible = 1f;
        float fighterAGlow = 0.65f;
        float fighterAShadow = 1f;
        Color fighterAColor = CyanMystic;

        Vector3 fighterBLocal = new Vector3(0f, 0f, 3.0f);
        float fighterBVisible = 1f;
        float fighterBGlow = 0.75f;
        float fighterBShadow = 1f;
        Color fighterBColor = VioletNanaya;

        Vector2 impactLocalXZ;
        float impactAge = 10f;
        float impactStrength;
        Color impactColor = CyanMystic;

        public bool IsActive => stageRoot != null && stageRoot.activeSelf;

        public void SetBackdropVisible(bool visible)
        {
            backdropSuppressed = !visible;
            if (floorGo != null && floorGo.activeSelf != visible) floorGo.SetActive(visible);
            if (embersGo != null && embersGo.activeSelf != visible) embersGo.SetActive(visible);
            if (deathPointsGo != null && deathPointsGo.activeSelf != visible) deathPointsGo.SetActive(visible);
            if (!visible)
            {
                if (moonTransform != null && moonTransform.gameObject.activeSelf) moonTransform.gameObject.SetActive(false);
                if (cloudATransform != null && cloudATransform.gameObject.activeSelf) cloudATransform.gameObject.SetActive(false);
                if (cloudBTransform != null && cloudBTransform.gameObject.activeSelf) cloudBTransform.gameObject.SetActive(false);
            }
        }

        public void SetActive(bool active)
        {
            if (active)
            {
                EnsureBuilt();
                if (stageRoot != null && !stageRoot.activeSelf)
                {
                    stageRoot.SetActive(true);
                    animTime = 0f;
                    smoothedCrimsonIntensity = 1.15f;
                    smoothedCyanIntensity = 0.35f;
                    impactAge = 10f;
                    impactStrength = 0f;
                    SetBackdropVisible(true);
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
            Vector3 fighterALoc,
            float fighterAGroundFade,
            Vector3 fighterBLoc,
            float fighterBGroundFade,
            Color colA,
            Color colB)
        {
            fighterALocal = fighterALoc;
            fighterAVisible = Mathf.Clamp01(fighterAGroundFade);
            float hA = Mathf.Clamp01(1f - Mathf.Max(0f, fighterALoc.y) * 0.38f);
            fighterAGlow = fighterAGroundFade * hA;
            fighterAShadow = fighterAGroundFade * hA;
            fighterAColor = colA;

            fighterBLocal = fighterBLoc;
            fighterBVisible = Mathf.Clamp01(fighterBGroundFade);
            float hB = Mathf.Clamp01(1f - Mathf.Max(0f, fighterBLoc.y) * 0.38f);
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

        public void Step(
            float dt,
            TohnoQteTrial trial,
            Color branchAccent,
            Vector3 camWorldPos,
            Vector3 camLookWorld,
            float camRollDeg,
            float moonYawOffsetDeg = 0f,
            float moonPitchDeg = 8.5f,
            float moonScaleMult = 1.0f,
            float moonDim = 1.0f,
            float studioKeyBoost = 0f,
            float rimSuppress = 0f,
            float ambientBoost = 0f)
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
            bool isNanaya = opponent == TohnoQteOpponent.EnemyNanaya;
            bool mysticFlare = isNanaya
                ? (phase >= TohnoQtePhase.Beat9 && phase <= TohnoQtePhase.Beat12) || phase == TohnoQtePhase.OutroWin
                : (isTohnoMirror
                    ? (phase >= TohnoQtePhase.Beat7 && phase <= TohnoQtePhase.Beat12) || phase == TohnoQtePhase.OutroWin
                    : (phase == TohnoQtePhase.Beat4 || phase == TohnoQtePhase.Clash || phase == TohnoQtePhase.OutroWin));
            bool bulletTime = trial != null && trial.IsBulletTimeActive;
            float clashMeter = trial != null ? trial.ClashMeter : 0.5f;

            float targetCrimson;
            float targetCyan;
            float pulseFreq;
            float moonGlow;
            float coronaScale;

            if (TohnoQteTrial.IsTimingBeat(phase))
            {
                int beatIdx = TohnoQteTrial.TimingBeatIndex(phase);
                int beatCount = Mathf.Max(2, TohnoQteTrial.GetTimingBeatCount(opponent));
                float esc = Mathf.Clamp01(beatIdx / (float)(beatCount - 1));
                targetCrimson = Mathf.Lerp(1.30f, 2.55f, esc);
                targetCyan = mysticFlare ? Mathf.Lerp(2.35f, 2.90f, esc) : Mathf.Lerp(0.50f, 1.35f, esc);
                pulseFreq = Mathf.Lerp(2.6f, 7.2f, esc);
                moonGlow = Mathf.Lerp(1.22f, 1.64f, esc);
                coronaScale = Mathf.Lerp(1.02f, 1.18f, esc);
            }
            else
            {
                switch (phase)
                {
                    case TohnoQtePhase.Intro:
                        targetCrimson = isDual ? 1.38f : 1.12f;
                        targetCyan = isTohnoMirror ? 0.58f : 0.42f;
                        pulseFreq = 1.9f;
                        moonGlow = isDual ? 1.32f : 1.18f;
                        coronaScale = 1.00f;
                        break;
                    case TohnoQtePhase.Clash:
                        targetCrimson = 2.35f + (1f - clashMeter) * 0.75f;
                        targetCyan = 2.20f + clashMeter * 1.10f;
                        pulseFreq = 7.6f;
                        moonGlow = 1.62f;
                        coronaScale = 1.16f;
                        break;
                    case TohnoQtePhase.OutroWin:
                        targetCrimson = 1.55f;
                        targetCyan = 2.55f;
                        pulseFreq = 2.8f;
                        moonGlow = 1.42f;
                        coronaScale = 1.12f;
                        break;
                    case TohnoQtePhase.OutroFail:
                        targetCrimson = 1.65f;
                        targetCyan = 0.10f;
                        pulseFreq = 1.7f;
                        moonGlow = 1.12f;
                        coronaScale = 0.96f;
                        break;
                    default:
                        targetCrimson = 1.18f;
                        targetCyan = 0.40f;
                        pulseFreq = 2.0f;
                        moonGlow = 1.20f;
                        coronaScale = 1.00f;
                        break;
                }
            }

            if (bulletTime)
            {
                targetCrimson *= 1.12f;
                targetCyan *= 1.24f;
            }

            float lerpStep = stepDt > 0f ? 1f - Mathf.Exp(-7.5f * stepDt) : 1f;
            smoothedCrimsonIntensity = Mathf.Lerp(smoothedCrimsonIntensity, targetCrimson, lerpStep);
            smoothedCyanIntensity = Mathf.Lerp(smoothedCyanIntensity, targetCyan, lerpStep);

            float waveA = 0.88f + 0.12f * Mathf.Sin(animTime * pulseFreq);
            float waveB = 0.84f + 0.16f * Mathf.Sin(animTime * (pulseFreq * 1.33f) + 1.1f);

            bool g4Domain = isTohnoMirror && ((phase >= TohnoQtePhase.Beat9 && phase <= TohnoQtePhase.Beat12) || phase == TohnoQtePhase.OutroWin);
            Color primaryCrackColor = isDual
                ? Color.Lerp(CrimsonPrimary, ScarletHot, 0.45f)
                : (g4Domain ? Color.Lerp(CrimsonPrimary, VioletNanaya, 0.36f) : (isTohnoMirror ? CrimsonPrimary : Color.Lerp(CrimsonPrimary, VioletNanaya, 0.18f)));
            Color secondaryCrackColor = g4Domain
                ? Color.Lerp(CyanMystic, VioletNanaya, 0.42f)
                : Color.Lerp(CyanMystic, branchAccent, mysticFlare ? 0.22f : 0.10f);

            // Live 0-lag camera basis from director target pose
            Vector3 camFwd = camLookWorld - camWorldPos;
            if (camFwd.sqrMagnitude < 1e-5f) camFwd = Vector3.forward;
            else camFwd.Normalize();
            Quaternion camRot = Quaternion.LookRotation(camFwd, Vector3.up) * Quaternion.AngleAxis(camRollDeg, Vector3.forward);
            Vector3 camRight = camRot * Vector3.right;
            Vector3 camUp = camRot * Vector3.up;

            // Natural 3D-parallax Blood Moon: anchored opposite the active broadside camera (-X for +X camera,
            // +X when the G2 finisher cuts to the opposite -X side) with 42% gentle camera-yaw tracking
            // so chasing/orbiting cameras feel true depth instead of a lens-glued sticker!
            Vector3 horizFwd = new Vector3(camFwd.x, 0f, camFwd.z);
            if (horizFwd.sqrMagnitude < 1e-5f) horizFwd = Vector3.left;
            else horizFwd.Normalize();
            float camYawDeg = Mathf.Atan2(horizFwd.x, horizFwd.z) * Mathf.Rad2Deg;
            float skyBaseYawDeg = Mathf.Abs(Mathf.DeltaAngle(-90f, camYawDeg)) > 90f ? 90f : -90f;
            float parallaxYawDeg = skyBaseYawDeg + Mathf.DeltaAngle(skyBaseYawDeg, camYawDeg) * 0.42f + moonYawOffsetDeg;
            float parallaxRad = parallaxYawDeg * Mathf.Deg2Rad;
            Vector3 moonHoriz = new Vector3(Mathf.Sin(parallaxRad), 0f, Mathf.Cos(parallaxRad));
            Vector3 moonRight = Vector3.Cross(Vector3.up, moonHoriz).normalized;
            float pitchRad = moonPitchDeg * Mathf.Deg2Rad;
            Vector3 moonDir = (moonHoriz * Mathf.Cos(pitchRad) + Vector3.up * Mathf.Sin(pitchRad)).normalized;
            Vector3 camLocal = camWorldPos - StageOrigin;
            Vector3 moonLocalPos = camLocal + moonDir * MoonDistance;
            Vector3 moonWorldPos = StageOrigin + moonLocalPos;

            bool showMoon = !backdropSuppressed && moonDim > 0.02f;
            if (moonMat != null && moonTransform != null)
            {
                if (moonTransform.gameObject.activeSelf != showMoon)
                    moonTransform.gameObject.SetActive(showMoon);
                if (showMoon)
                {
                    moonTransform.localPosition = moonLocalPos;
                    moonTransform.localRotation = Quaternion.LookRotation(moonDir, Vector3.up);
                    float breath = coronaScale * moonScaleMult * (1f + 0.012f * Mathf.Sin(animTime * 1.25f));
                    moonTransform.localScale = new Vector3(breath, breath, 1f);

                    moonMat.SetColor(MoonCoreColorId, isDual
                        ? new Color(1.42f, 0.14f, 0.16f, 1f)
                        : new Color(1.32f, 0.18f, 0.24f, 1f));
                    moonMat.SetColor(MoonRimColorId, isDual
                        ? new Color(1.12f, 0.14f, 0.16f, 1f)
                        : new Color(1.00f, 0.09f, 0.20f, 1f));
                    moonMat.SetColor(MoonMysticColorId, secondaryCrackColor);
                    moonMat.SetVector(MoonParamsId, new Vector4(
                        moonGlow * 0.94f * Mathf.Clamp01(moonDim),
                        animTime,
                        mysticFlare ? 1f : 0f,
                        isDual ? 1f : 0f));
                }
            }

            // Drifting crimson mist clouds framing the lower eclipse edge of the Blood Moon
            if (cloudATransform != null)
            {
                if (cloudATransform.gameObject.activeSelf != showMoon)
                    cloudATransform.gameObject.SetActive(showMoon);
                if (showMoon)
                {
                    float driftA = Mathf.Sin(animTime * 0.16f) * 6.5f;
                    Vector3 cPos = camLocal + moonDir * (MoonDistance - 9.0f) + moonRight * (driftA - 3.5f) - Vector3.up * 5.2f;
                    cloudATransform.localPosition = cPos;
                    cloudATransform.localRotation = Quaternion.LookRotation(moonDir, Vector3.up);
                    SetMatColor(cloudMatA, ScaleRgbKeepAlpha(isDual ? ScarletHot : CrimsonPrimary, (0.36f + 0.07f * waveA) * moonDim));
                }
            }
            if (cloudBTransform != null)
            {
                if (cloudBTransform.gameObject.activeSelf != showMoon)
                    cloudBTransform.gameObject.SetActive(showMoon);
                if (showMoon)
                {
                    float driftB = Mathf.Cos(animTime * 0.13f + 0.9f) * 7.5f;
                    Vector3 cPos = camLocal + moonDir * (MoonDistance - 13.5f) + moonRight * (driftB + 4.0f) - Vector3.up * 2.4f;
                    cloudBTransform.localPosition = cPos;
                    cloudBTransform.localRotation = Quaternion.LookRotation(moonDir, Vector3.up);
                    Color cloudBCol = Color.Lerp(CrimsonPrimary, VioletNanaya, isDual ? 0.08f : (isTohnoMirror ? 0.05f : 0.28f));
                    SetMatColor(cloudMatB, ScaleRgbKeepAlpha(cloudBCol, (0.28f + 0.06f * waveB) * moonDim));
                }
            }

            // Update obsidian mirror floor uniforms (synchronized to live Blood Moon position)
            if (floorMat != null)
            {
                floorMat.SetColor(FloorCrimsonColorId, primaryCrackColor);
                floorMat.SetColor(FloorCyanColorId, secondaryCrackColor);
                floorMat.SetColor(FloorMoonColorId, (isDual ? ScarletHot : CrimsonPrimary) * Mathf.Clamp(moonDim, 0.35f, 1.2f));
                floorMat.SetVector(FloorIntensityParamsId, new Vector4(
                    smoothedCrimsonIntensity * waveA,
                    smoothedCyanIntensity * waveB,
                    animTime,
                    mysticFlare ? 1f : 0f));
                floorMat.SetVector(FloorStageOriginId, new Vector4(StageOrigin.x, StageOrigin.y, StageOrigin.z, 0f));
                floorMat.SetVector(FloorMoonPosWsId, new Vector4(moonWorldPos.x, moonWorldPos.y, moonWorldPos.z, 0f));
                floorMat.SetVector(FloorFighterAId, new Vector4(fighterALocal.x, fighterALocal.z, fighterAGlow, fighterAShadow));
                floorMat.SetVector(FloorFighterBId, new Vector4(fighterBLocal.x, fighterBLocal.z, fighterBGlow, fighterBShadow));
                floorMat.SetColor(FloorFighterAColId, fighterAColor);
                floorMat.SetColor(FloorFighterBColId, fighterBColor);
                floorMat.SetVector(FloorImpactDataId, new Vector4(impactLocalXZ.x, impactLocalXZ.y, impactAge, impactStrength));
                floorMat.SetColor(FloorImpactColorId, impactColor);
            }

            // Deterministic 4-light anime key + crimson backlight + per-fighter separation rims
            float studio = Mathf.Clamp01(studioKeyBoost);
            float rimKeep = 1f - Mathf.Clamp01(rimSuppress);
            if (atmosphereApplied)
            {
                Color baseAmb = new Color(0.17f, 0.16f, 0.25f, 1f);
                Color brightAmb = new Color(0.72f, 0.75f, 0.82f, 1f);
                RenderSettings.ambientLight = Color.Lerp(baseAmb, brightAmb, Mathf.Clamp01(ambientBoost));
            }
            if (lunarKeyDirLight != null)
            {
                // Front-upper-left 3/4 lunar key relative to active camera so faces, uniforms & knives always pop cleanly.
                // When studioKeyBoost > 0 (anime close-up / cut-in), aim directly from camera front-3/4 with clean neutral-white key.
                Vector3 keyTravelDir = studio > 0.01f
                    ? Vector3.Slerp(
                        (horizFwd * 0.72f + moonRight * 0.45f - Vector3.up * 0.52f).normalized,
                        (camFwd * 0.86f + camRight * 0.28f - camUp * 0.22f).normalized,
                        studio)
                    : (horizFwd * 0.72f + moonRight * 0.45f - Vector3.up * 0.52f).normalized;
                lunarKeyDirLight.transform.rotation = Quaternion.LookRotation(keyTravelDir, Vector3.up);
                Color lunarCol = Color.Lerp(new Color(0.84f, 0.90f, 1.00f), new Color(0.74f, 0.94f, 1.00f), mysticFlare ? 0.35f : 0f);
                lunarKeyDirLight.color = Color.Lerp(lunarCol, new Color(0.98f, 0.99f, 1.00f), studio);
                lunarKeyDirLight.intensity = Mathf.Lerp(bulletTime ? 1.65f : 1.45f, 2.35f, studio);
            }
            if (crimsonRimDirLight != null)
            {
                // Back-rim streaming from the Blood Moon direction across fighters' shoulders, hair & blades
                Vector3 rimTravelDir = (-moonHoriz * 0.85f - Vector3.up * 0.35f).normalized;
                crimsonRimDirLight.transform.rotation = Quaternion.LookRotation(rimTravelDir, Vector3.up);
                crimsonRimDirLight.color = isDual ? new Color(1.00f, 0.22f, 0.24f) : new Color(1.00f, 0.22f, 0.34f);
                crimsonRimDirLight.intensity = (mysticFlare ? 1.30f : 1.05f) * (0.94f + 0.06f * Mathf.Sin(animTime * pulseFreq)) * rimKeep;
            }
            // World-space duel separation axis (Tohno -> Nanaya) so cyan/violet rim lights NEVER swap fighters on -X reverse cameras!
            Vector3 duelAxis = fighterBLocal - fighterALocal;
            duelAxis.y = 0f;
            duelAxis = duelAxis.sqrMagnitude > 1e-4f ? duelAxis.normalized : Vector3.forward;

            bool g4FlankClones = isTohnoMirror && phase >= TohnoQtePhase.Beat9 && phase <= TohnoQtePhase.Beat11;
            if (tohnoAccentLight != null)
            {
                // Separation rim strictly locked to Fighter A (left): icy-cyan Tohno on EnemyNanaya/EnemyBoth, predatory violet Nanaya on EnemyTohno!
                // Uses fighterAVisible (not floor-clamped fighterAGlow) so aerial phases (Y = 4.15 m) keep full rim sculpting!
                Vector3 lightLoc = g4FlankClones
                    ? fighterBLocal + Vector3.up * 2.15f - horizFwd * 1.65f
                    : fighterALocal + Vector3.up * 1.80f - duelAxis * 1.05f - horizFwd * 1.15f;
                tohnoAccentLight.transform.localPosition = lightLoc;
                tohnoAccentLight.range = g4FlankClones ? 5.6f : 4.1f;
                if (isTohnoMirror)
                {
                    bool g4Void = phase >= TohnoQtePhase.Beat9 && phase <= TohnoQtePhase.Beat12;
                    tohnoAccentLight.color = g4Void ? new Color(0.92f, 0.26f, 1.00f) : VioletNanaya;
                    float portraitTrim = moonDim < 0.85f ? 0.35f : 1.0f;
                    float visMask = (g4FlankClones || fighterAVisible > 0.02f) ? 1.0f : 0.08f;
                    tohnoAccentLight.intensity = (phase == TohnoQtePhase.OutroWin ? 13.0f : (g4FlankClones ? 12.2f : 11.5f)) * portraitTrim * visMask * rimKeep;
                }
                else
                {
                    tohnoAccentLight.color = mysticFlare ? new Color(0.28f, 0.96f, 1.00f) : new Color(0.42f, 0.88f, 1.00f);
                    float portraitTrim = moonDim < 0.85f ? 0.44f : 1.0f;
                    tohnoAccentLight.intensity = (mysticFlare ? 12.5f : 8.5f) * portraitTrim * rimKeep;
                }
            }
            if (nanayaAccentLight != null)
            {
                // Separation rim strictly locked to Fighter B (right): during G4 flank-clone phases (Acts 9–11), keep Enemy Tohno's
                // cyan light tightly centered behind him (range 2.25 m, zero +Z lateral push) so right-flank Nanaya clones NEVER turn cyan!
                Vector3 lightLoc = g4FlankClones
                    ? fighterBLocal + Vector3.up * 1.48f - horizFwd * 0.90f
                    : fighterBLocal + Vector3.up * 1.80f + duelAxis * 1.05f - horizFwd * 1.05f;
                nanayaAccentLight.transform.localPosition = lightLoc;
                nanayaAccentLight.range = g4FlankClones ? 2.25f : 4.1f;
                if (isTohnoMirror)
                {
                    nanayaAccentLight.color = mysticFlare ? new Color(0.28f, 0.96f, 1.00f) : new Color(0.42f, 0.88f, 1.00f);
                    float portraitTrim = moonDim < 0.85f ? 0.22f : 1.0f;
                    float visMask = fighterBVisible > 0.02f ? 1.0f : 0.05f;
                    float baseInt = phase == TohnoQtePhase.OutroWin ? 4.5f : (g4FlankClones ? 7.2f : (mysticFlare ? 11.5f : 9.0f));
                    nanayaAccentLight.intensity = baseInt * portraitTrim * visMask * rimKeep;
                }
                else
                {
                    nanayaAccentLight.color = isDual ? ScarletHot : VioletNanaya;
                    float portraitMask = moonDim < 0.85f ? 0.08f : 1.0f;
                    nanayaAccentLight.intensity = (phase == TohnoQtePhase.OutroWin ? 4.5f : 11.0f) * portraitMask * rimKeep;
                }
            }

            UpdateEmbers(camRight, camUp, mysticFlare, isDual, branchAccent);
            UpdateDeathPoints(camRight, camUp, mysticFlare, isDual, secondaryCrackColor);
        }

        public void Dispose(bool immediate)
        {
            RestoreMindscapeAtmosphere();
            for (int i = 0; i < ownedMaterials.Count; i++) DestroyObj(ownedMaterials[i], immediate);
            ownedMaterials.Clear();
            for (int i = 0; i < ownedMeshes.Count; i++) DestroyObj(ownedMeshes[i], immediate);
            ownedMeshes.Clear();
            for (int i = 0; i < ownedTextures.Count; i++) DestroyObj(ownedTextures[i], immediate);
            ownedTextures.Clear();

            if (stageRoot != null)
            {
                DestroyObj(stageRoot, immediate);
                stageRoot = null;
            }
            floorGo = null;
            embersGo = null;
            deathPointsGo = null;
            backdropSuppressed = false;
            moonTransform = null;
            cloudATransform = null;
            cloudBTransform = null;
            floorMat = null;
            moonMat = null;
            cloudMatA = null;
            cloudMatB = null;
            emberMat = null;
            deathPointMat = null;
            lunarKeyDirLight = null;
            crimsonRimDirLight = null;
            tohnoAccentLight = null;
            nanayaAccentLight = null;
            emberMesh = null;
            deathPointMesh = null;
        }

        // --- Scene Atmosphere Isolation (100% independent of Fuyuki sun/MapSky presets) ---

        void ApplyMindscapeAtmosphere()
        {
            if (atmosphereApplied)
                return;
            atmosphereApplied = true;

            MapSky.SuppressMapSkyLighting = true;

            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientSky = RenderSettings.ambientSkyColor;
            savedAmbientEquator = RenderSettings.ambientEquatorColor;
            savedAmbientGround = RenderSettings.ambientGroundColor;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.16f, 0.25f, 1f);
            RenderSettings.reflectionIntensity = 0.14f;

            savedDirLights.Clear();
            var allLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                var l = allLights[i];
                if (l == null || l.type != LightType.Directional) continue;
                if (l == lunarKeyDirLight || l == crimsonRimDirLight) continue;
                savedDirLights.Add(new SavedDirLight { Light = l, Enabled = l.enabled });
                l.enabled = false;
            }
        }

        void RestoreMindscapeAtmosphere()
        {
            if (!atmosphereApplied)
                return;
            atmosphereApplied = false;

            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientSkyColor = savedAmbientSky;
            RenderSettings.ambientEquatorColor = savedAmbientEquator;
            RenderSettings.ambientGroundColor = savedAmbientGround;
            RenderSettings.reflectionIntensity = savedReflectionIntensity;

            for (int i = 0; i < savedDirLights.Count; i++)
            {
                var s = savedDirLights[i];
                if (s.Light != null)
                    s.Light.enabled = s.Enabled;
            }
            savedDirLights.Clear();

            MapSky.SuppressMapSkyLighting = false;
            MapSky.Current?.ReapplyLighting();
        }

        // --- Lazy Procedural Stage Construction ---

        void EnsureBuilt()
        {
            if (stageRoot != null)
                return;

            stageRoot = new GameObject("TohnoQteMindscapeArena") { hideFlags = HideFlags.DontSave };
            stageRoot.transform.SetPositionAndRotation(StageOrigin, Quaternion.identity);

            // 1. Soft-feathered obsidian mirror water floor (Queue=Transparent-20, melts cleanly over Moon corona)
            var floorShader = Shader.Find("Fbt/QteMindscapeFloor") ?? Shader.Find("Universal Render Pipeline/Unlit");
            floorMat = Track(new Material(floorShader) { name = "QteObsidianMirrorFloorMat", hideFlags = HideFlags.DontSave });
            floorMat.SetVector(FloorStageOriginId, new Vector4(StageOrigin.x, StageOrigin.y, StageOrigin.z, 0f));
            var floorMesh = Track(BuildCircularFloorMesh("QteObsidianFloor", FloorRadius, 72, 10));
            floorGo = CreateMeshChild(stageRoot.transform, "ObsidianFloor", floorMesh, floorMat, Vector3.zero);

            // 2. Compositional HDR Tsukihime Blood Moon (Queue=Transparent-40) + Drifting Crimson Mist Clouds (2965/2968)
            var moonShader = Shader.Find("Fbt/QteMindscapeMoon") ?? Shader.Find("Universal Render Pipeline/Unlit");
            moonMat = Track(new Material(moonShader) { name = "QteCrimsonMoonMat", hideFlags = HideFlags.DontSave });

            var cloudTex = Track(BuildMistCloudTexture(256, 128));
            cloudMatA = Track(CreateAdditiveMaterial("QteCrimsonCloudA", ScaleRgbKeepAlpha(CrimsonPrimary, 0.36f), cloudTex, 2965));
            cloudMatB = Track(CreateAdditiveMaterial("QteCrimsonCloudB", ScaleRgbKeepAlpha(CrimsonPrimary, 0.28f), cloudTex, 2968));

            var moonMesh = Track(BuildFacingQuadMesh("QteCrimsonMoonMesh", MoonQuadSize, MoonQuadSize));
            var cloudMeshA = Track(BuildFacingQuadMesh("QteCloudMeshA", 56f, 15f));
            var cloudMeshB = Track(BuildFacingQuadMesh("QteCloudMeshB", 50f, 13f));

            var moonObj = CreateMeshChild(stageRoot.transform, "CrimsonMoon", moonMesh, moonMat, new Vector3(0f, 15f, MoonDistance));
            moonTransform = moonObj.transform;

            var cloudAObj = CreateMeshChild(stageRoot.transform, "CrimsonMistCloudA", cloudMeshA, cloudMatA, new Vector3(-3.5f, 9f, 55f));
            cloudATransform = cloudAObj.transform;
            var cloudBObj = CreateMeshChild(stageRoot.transform, "CrimsonMistCloudB", cloudMeshB, cloudMatB, new Vector3(4.0f, 12f, 50.5f));
            cloudBTransform = cloudBObj.transform;

            // 3. Rising Crimson / Cyan Embers + Subtle Shimmering Death-Point Star Nodes
            BuildEmberSystem();
            BuildDeathPointSystem();

            // 4. Deterministic 4-Light Anime Rig (2 directional key/rim + 2 character-tracking separation rims)
            lunarKeyDirLight = CreateDirectionalLight("QteLunarKeyDir", new Color(0.86f, 0.92f, 1.00f), intensity: 1.45f);
            crimsonRimDirLight = CreateDirectionalLight("QteBloodMoonRimDir", new Color(1.00f, 0.22f, 0.34f), intensity: 1.10f);
            tohnoAccentLight = CreatePointLight("QteTohnoAccentLight", new Vector3(-1.5f, 1.80f, -3.2f), CyanMystic, range: 4.1f, intensity: 8.5f);
            nanayaAccentLight = CreatePointLight("QteNanayaAccentLight", new Vector3(1.5f, 1.80f, 2.6f), VioletNanaya, range: 4.1f, intensity: 11.0f);
        }

        void BuildEmberSystem()
        {
            var emberTex = Track(BuildEmberTexture(32));
            emberMat = Track(CreateAdditiveMaterial("QteEmberMat", Color.white, emberTex, 3040));

            emberSpecs = new EmberSpec[EmberCount];
            var rng = new System.Random(1337);
            for (int i = 0; i < EmberCount; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 1.6f + (float)rng.NextDouble() * 13.0f;
                bool isAccent = (i % 4) == 0;
                emberSpecs[i] = new EmberSpec
                {
                    BasePos = new Vector3(Mathf.Cos(ang) * r, 0.08f, Mathf.Sin(ang) * r),
                    RiseHeight = 5.0f + (float)rng.NextDouble() * 6.5f,
                    Speed = 0.22f + (float)rng.NextDouble() * 0.42f,
                    Phase = (float)rng.NextDouble(),
                    SwayAmp = 0.22f + (float)rng.NextDouble() * 0.45f,
                    SwayFreq = 0.7f + (float)rng.NextDouble() * 1.1f,
                    Size = 0.036f + (float)rng.NextDouble() * 0.062f,
                    IsAccent = isAccent,
                    BaseColor = isAccent
                        ? Color.Lerp(CyanMystic, Color.white, 0.32f)
                        : Color.Lerp(CrimsonPrimary, new Color(1.0f, 0.62f, 0.32f, 1f), (float)rng.NextDouble() * 0.50f),
                };
            }

            emberVerts = new Vector3[EmberCount * 4];
            emberUvs = new Vector2[EmberCount * 4];
            emberColors = new Color[EmberCount * 4];
            emberTris = new int[EmberCount * 6];
            FillQuadIndices(EmberCount, emberUvs, emberTris);

            emberMesh = Track(new Mesh { name = "QteEmberMesh", hideFlags = HideFlags.DontSave });
            emberMesh.MarkDynamic();
            emberMesh.vertices = emberVerts;
            emberMesh.uv = emberUvs;
            emberMesh.colors = emberColors;
            emberMesh.triangles = emberTris;
            emberMesh.bounds = new Bounds(Vector3.up * 5f, new Vector3(36f, 16f, 36f));

            embersGo = CreateMeshChild(stageRoot.transform, "MindscapeEmbers", emberMesh, emberMat, Vector3.zero);
        }

        void BuildDeathPointSystem()
        {
            var starTex = Track(BuildDeathPointStarTexture(64));
            deathPointMat = Track(CreateAdditiveMaterial("QteDeathPointMat", Color.white, starTex, 3036));

            deathPoints = new DeathPointSpec[DeathPointCount];
            var rng = new System.Random(7919);
            for (int i = 0; i < DeathPointCount; i++)
            {
                float ang = (i / (float)DeathPointCount) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.35f;
                float r = 5.2f + (float)rng.NextDouble() * 7.5f;
                float y = 1.1f + (float)rng.NextDouble() * 3.8f;
                deathPoints[i] = new DeathPointSpec
                {
                    LocalPos = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r),
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    BaseSize = 0.24f + (float)rng.NextDouble() * 0.18f,
                    IsCyan = (i % 3) == 0,
                };
            }

            dpVerts = new Vector3[DeathPointCount * 4];
            dpUvs = new Vector2[DeathPointCount * 4];
            dpColors = new Color[DeathPointCount * 4];
            dpTris = new int[DeathPointCount * 6];
            FillQuadIndices(DeathPointCount, dpUvs, dpTris);

            deathPointMesh = Track(new Mesh { name = "QteDeathPointMesh", hideFlags = HideFlags.DontSave });
            deathPointMesh.MarkDynamic();
            deathPointMesh.vertices = dpVerts;
            deathPointMesh.uv = dpUvs;
            deathPointMesh.colors = dpColors;
            deathPointMesh.triangles = dpTris;
            deathPointMesh.bounds = new Bounds(Vector3.up * 3f, new Vector3(32f, 12f, 32f));

            deathPointsGo = CreateMeshChild(stageRoot.transform, "MindscapeDeathPoints", deathPointMesh, deathPointMat, Vector3.zero);
        }

        void UpdateEmbers(Vector3 right, Vector3 up, bool mysticFlare, bool isSaju, Color branchAccent)
        {
            if (emberMesh == null || emberSpecs == null)
                return;

            for (int i = 0; i < EmberCount; i++)
            {
                ref readonly var s = ref emberSpecs[i];
                float life = (s.Phase + animTime * s.Speed) % 1f;
                float fade = Mathf.Sin(life * Mathf.PI);
                float sway = Mathf.Sin(animTime * s.SwayFreq + s.Phase * 12f) * s.SwayAmp;

                Vector3 c = s.BasePos;
                c.x += sway;
                c.y += life * s.RiseHeight;
                c.z += Mathf.Cos(animTime * s.SwayFreq * 0.8f + s.Phase * 9f) * (s.SwayAmp * 0.7f);

                float half = s.Size * (0.65f + 0.55f * fade) * (mysticFlare ? 1.25f : 1f);
                Vector3 rx = right * half;
                Vector3 uy = up * (half * 1.45f);

                int vi = i * 4;
                emberVerts[vi + 0] = c - rx - uy;
                emberVerts[vi + 1] = c + rx - uy;
                emberVerts[vi + 2] = c + rx + uy;
                emberVerts[vi + 3] = c - rx + uy;

                Color col = s.IsAccent
                    ? (mysticFlare ? Color.Lerp(CyanMystic, branchAccent, 0.32f) : s.BaseColor)
                    : (isSaju ? Color.Lerp(s.BaseColor, ScarletHot, 0.45f) : s.BaseColor);
                float a = fade * (mysticFlare ? 0.92f : 0.76f);
                Color vc = new Color(col.r * a, col.g * a, col.b * a, 1f);
                emberColors[vi + 0] = vc;
                emberColors[vi + 1] = vc;
                emberColors[vi + 2] = vc;
                emberColors[vi + 3] = vc;
            }

            emberMesh.vertices = emberVerts;
            emberMesh.colors = emberColors;
        }

        void UpdateDeathPoints(Vector3 right, Vector3 up, bool mysticFlare, bool isSaju, Color cyanAccent)
        {
            if (deathPointMesh == null || deathPoints == null)
                return;

            for (int i = 0; i < DeathPointCount; i++)
            {
                ref readonly var dp = ref deathPoints[i];
                float pulse = 0.5f + 0.5f * Mathf.Sin(animTime * (mysticFlare ? 4.8f : 2.5f) + dp.Phase);
                float half = dp.BaseSize * (0.72f + 0.42f * pulse) * (mysticFlare ? 1.25f : 0.85f);

                Vector3 c = dp.LocalPos;
                c.y += Mathf.Sin(animTime * 1.1f + dp.Phase) * 0.16f;

                Vector3 rx = right * half;
                Vector3 uy = up * half;

                int vi = i * 4;
                dpVerts[vi + 0] = c - rx - uy;
                dpVerts[vi + 1] = c + rx - uy;
                dpVerts[vi + 2] = c + rx + uy;
                dpVerts[vi + 3] = c - rx + uy;

                Color col = (dp.IsCyan || mysticFlare)
                    ? Color.Lerp(cyanAccent, Color.white, 0.25f)
                    : (isSaju ? ScarletHot : CrimsonPrimary);
                float a = (0.30f + 0.46f * pulse) * (mysticFlare ? 0.95f : 0.55f);
                Color vc = new Color(col.r * a, col.g * a, col.b * a, 1f);
                dpColors[vi + 0] = vc;
                dpColors[vi + 1] = vc;
                dpColors[vi + 2] = vc;
                dpColors[vi + 3] = vc;
            }

            deathPointMesh.vertices = dpVerts;
            deathPointMesh.colors = dpColors;
        }

        static void FillQuadIndices(int count, Vector2[] uvs, int[] tris)
        {
            for (int i = 0; i < count; i++)
            {
                int vi = i * 4;
                int ti = i * 6;
                uvs[vi + 0] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(1f, 1f);
                uvs[vi + 3] = new Vector2(0f, 1f);

                tris[ti + 0] = vi + 0; tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 0; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 2;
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

            int idx = 1;
            for (int r = 1; r <= rings; r++)
            {
                float frac = r / (float)rings;
                float rad = radius * (frac * frac * 0.55f + frac * 0.45f);
                for (int s = 0; s <= segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * rad;
                    float z = Mathf.Sin(ang) * rad;
                    verts[idx] = new Vector3(x, 0f, z);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(0.5f + x / (radius * 2f), 0.5f + z / (radius * 2f));
                    idx++;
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

        // --- Procedural Textures (premultiplied RGB for true One/One additive blending) ---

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
                float ny = (y + 0.5f) / height * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f) / width * 2f - 1f;
                    float edgeX = 1f - Mathf.SmoothStep(0.32f, 1.0f, Mathf.Abs(nx));
                    float edgeY = 1f - Mathf.SmoothStep(0.18f, 1.0f, Mathf.Abs(ny));
                    float n = Fbm(nx * 2.4f + 5.1f, ny * 3.2f - 1.7f, 4);
                    float wisp = Mathf.Clamp01((n - 0.24f) / 0.62f);
                    float a = Mathf.Clamp01(wisp * edgeX * edgeY * 0.90f);
                    byte v = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * width + x] = new Color32(v, v, v, 255);
                }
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
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float core = Mathf.Exp(-d * d * 24f);
                    float spikeH = Mathf.Exp(-Mathf.Abs(ny) * 20f) * Mathf.Exp(-Mathf.Abs(nx) * 2.8f);
                    float spikeV = Mathf.Exp(-Mathf.Abs(nx) * 20f) * Mathf.Exp(-Mathf.Abs(ny) * 2.8f);
                    float halo = Mathf.Exp(-d * 4.5f) * 0.35f;
                    float a = Mathf.Clamp01((core + (spikeH + spikeV) * 0.85f + halo) * (1f - Mathf.SmoothStep(0.75f, 1.0f, d)));
                    byte v = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(v, v, v, 255);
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
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(Mathf.Exp(-d * d * 5.2f) * (1f - Mathf.SmoothStep(0.75f, 1f, d)));
                    byte v = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(v, v, v, 255);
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

        // True One/One additive blend matching premultiplied RGB textures & vertex colors (no a^2..a^4 darkening).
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
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = renderQueue;
            return mat;
        }

        static Color ScaleRgbKeepAlpha(Color c, float mult) => new Color(c.r * mult, c.g * mult, c.b * mult, 1f);

        static void SetMatColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        }

        GameObject CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        Light CreateDirectionalLight(string name, Color color, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(stageRoot.transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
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

        static void DestroyObj(Object obj, bool immediate) => TohnoQteChoreographyShared.DestroyQteObj(obj, immediate);
    }
}
