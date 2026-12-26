using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Centered, accent-driven 2D-anime Final Boundary Reality Marble («Граница Пустоты») rendered over
    /// <see cref="MapNavGrid.ZoneVoid"/> for <see cref="RyougiShikiG"/>:
    /// <list type="bullet">
    /// <item><b>Zero-jitter camera lock:</b> camera-anchored 2D elements sync in
    ///       <see cref="RenderPipelineManager.beginCameraRendering"/> (after <see cref="FollowCamera.LateUpdate"/>),
    ///       eliminating all 1-frame camera lag and bone-amplified jitter.</item>
    /// <item><b>Centered 2D Cropped Accents</b> (never exposing a full-body standing 3D doll):
    ///       Act I cropped collar &amp; calm gaze → Act II macro horizontal cut-in strictly on her canon
    ///       <i>Kara no Kyoukai</i> Mystic Eyes of Death Perception (直死の魔眼) → Act III katana draw across her
    ///       gaze &amp; coiled high strike apex → Act IV full-screen monochrome sumi-e ink slash &amp; MBAACC
    ///       foreground soft-focus bokeh petal burst.</item>
    /// <item><b>Living Lines &amp; Points of Death:</b> as her Mystic Eyes open in Act II, delicate arterial-vermilion
    ///       &amp; icy-cyan fracture lines quietly trace across the sunlit apricot floor and ivory sky, converging onto
    ///       one fatal central line right before the inevitable cut.</item>
    /// </list>
    /// </summary>
    internal static class RyougiBoundaryArenaView
    {
        const float SkyDomeRadiusM = 210f;
        const float FloorSizeM = 72f;
        const float PortraitDistanceM = 54.0f;

        const int CalmPetalCount = 44;
        const int SkyPetalCount = 24;
        const int BurstPetalCount = 56;
        const int WorldPetalCount = CalmPetalCount + SkyPetalCount;

        static readonly int IdSkyParams = Shader.PropertyToID("_SkyParams");
        static readonly int IdSlashParams = Shader.PropertyToID("_SlashParams");
        static readonly int IdStripWindow = Shader.PropertyToID("_StripWindow");
        static readonly int IdDeathParams = Shader.PropertyToID("_DeathParams");
        static readonly int IdRootDir = Shader.PropertyToID("_RootDir");
        static readonly int IdAnimeParams = Shader.PropertyToID("_AnimeParams");
        static readonly int IdFadeRange = Shader.PropertyToID("_FadeRange");
        static readonly int IdPortraitPivot = Shader.PropertyToID("_PortraitPivot");
        static readonly int IdCropWindow = Shader.PropertyToID("_CropWindow");
        static readonly int IdFloorParams = Shader.PropertyToID("_FloorParams");
        static readonly int IdStageOrigin = Shader.PropertyToID("_StageOrigin");
        static readonly int IdRootWorldPos = Shader.PropertyToID("_RootWorldPos");
        static readonly int IdFighter0 = Shader.PropertyToID("_Fighter0");
        static readonly int IdFighter1 = Shader.PropertyToID("_Fighter1");
        static readonly int IdFighter2 = Shader.PropertyToID("_Fighter2");
        static readonly int IdFighter3 = Shader.PropertyToID("_Fighter3");
        static readonly int IdRipple0 = Shader.PropertyToID("_Ripple0");
        static readonly int IdRipple1 = Shader.PropertyToID("_Ripple1");

        struct SavedDirLight
        {
            public Light Light;
            public bool Enabled;
        }

        struct PetalSpec
        {
            public Vector3 BaseLocal;
            public float Size;
            public float DriftSpeed;
            public float FallSpeed;
            public float Phase;
            public float TumbleFreq;
            public float SwayAmp;
            public bool IsSky;
            public byte TintKind; // 0 = warm milk-ivory, 1 = soft peach-blush, 2 = muted russet-rose (MBAACC)
        }

        struct BurstPetalSpec
        {
            public float StartU;
            public float StartV;
            public float VelU;
            public float VelV;
            public float DepthM;
            public float Size;
            public float Spin;
            public float Phase;
            public float Softness;
            public byte TintKind;
        }

        // Cached per-frame state driven by Step() / RenderEditorPreview() and consumed rock-solid in OnBeginCameraRendering()
        struct FrameVisualState
        {
            public RyougiShikiGStage Stage;
            public float Prepare01;
            public float Strike01;
            public float Return01;
            public float Time;
            public float RealmAlpha;
            public float PortraitPresence;
            public float PortraitScale;
            public float TargetHeadScreenV; // 0..1 normalized viewport V where her anchor locks
            public float TargetHeadScreenU; // 0..1 normalized viewport U (0.5 = dead center)
            public float RelYawDeg;
            public float EyeAwaken01;
            public float EyeStrip01;
            public float EyeWaveAge01;
            public float DeathLines01;
            public float ApexConverge01;
            public float SpaceShear01;
            public float ApexGlint01;
            public float BladeSheenPos;
            public float BladeSheenInt;
            public float FlashAmt;
            public float CropMinV;
            public float CropMaxV;
            public float CropVFeather;
            public float CropHSpan;
            public float HeadLocalYPerUnitScale; // cached pose anchor offset at unit scale (zero bone-chasing jitter!)
            public float HeadLocalXPerUnitScale;
            public float HeadLocalZPerUnitScale;
            public Vector2 GlintUV;
            public bool Valid;
        }

        static GameObject stageRoot;
        static MeshRenderer skyRenderer;
        static Mesh skyMesh;
        static Material skyMat;

        static MeshRenderer floorRenderer;
        static Mesh floorMesh;
        static Material floorMat;

        static GameObject voidShikiGo;
        static GameObject voidShikiSourcePrefab;
        static Animation voidShikiAnim;
        static AnimationClip voidBtlstClip;
        static AnimationClip voidNobleMotClip;
        static AnimationClip voidIdleClip;
        static Transform voidChest;
        static Transform voidHead;
        static Transform voidEyeL;
        static Transform voidEyeR;
        static Transform voidSwordBase;
        static Transform voidSwordEnd;
        static SkinnedMeshRenderer[] voidShikiRenderers;
        static readonly List<Material> voidAnimeMats = new List<Material>(20);
        static readonly List<float> voidAnimePartModes = new List<float>(20);
        static readonly List<float> voidAnimeOutlineAllowed = new List<float>(20);
        static Transform[] voidBones;
        static Vector3[] voidPosePosA;
        static Quaternion[] voidPoseRotA;

        static RyougiBoundarySlashFx slashFx;

        // World-space calm drifting petals
        static MeshRenderer petalRenderer;
        static Mesh petalMesh;
        static Material petalMat;
        static PetalSpec[] petalSpecs;
        static Vector3[] petalVerts;
        static Vector2[] petalUvs;
        static Vector2[] petalUv2s;
        static Color[] petalColors;

        // Camera-locked 2D foreground soft-focus bokeh petal burst (MBAACC aftermath!)
        static MeshRenderer burstPetalRenderer;
        static Mesh burstPetalMesh;
        static Material burstPetalMat;
        static BurstPetalSpec[] burstSpecs;
        static Vector3[] burstVerts;
        static Vector2[] burstUvs;
        static Vector2[] burstUv2s;
        static Color[] burstColors;

        static Light keyWarmLight;
        static Light rimLavenderLight;
        static Light arenaFillLight;

        static readonly List<SavedDirLight> savedDirLights = new List<SavedDirLight>(4);
        static bool atmosphereApplied;
        static AmbientMode savedAmbientMode;
        static Color savedAmbientLight;
        static Color savedAmbientSky;
        static Color savedAmbientEquator;
        static Color savedAmbientGround;
        static float savedReflectionIntensity;
        static bool savedFog;
        static FogMode savedFogMode;
        static Color savedFogColor;
        static float savedFogDensity;
        static bool savedCamValid;
        static CameraClearFlags savedCamClear;
        static Color savedCamBg;

        static float animTime;
        static float smoothedHeadLocalY = 1.46f;
        static float smoothedHeadLocalX = 0.0f;
        static float smoothedHeadLocalZ = 0.0f;
        static bool hasSmoothedHeadOffset;
        static Vector4 ripple0 = new Vector4(0f, 0f, 10f, 0f);
        static Vector4 ripple1 = new Vector4(0f, 0f, 10f, 0f);
        static FrameVisualState cachedState;
        static bool isActive;
        static bool camHooked;
        static bool reloadHooked;
        static bool shadersPrewarmed;

        internal static bool IsActive => isActive;

        internal static Vector3 DefaultStageOrigin => new Vector3(
            MapNavGrid.VoidArenaCenter.X * WorldScale.MetersPerUnit,
            MapNavGrid.VoidArenaGroundHeight * WorldScale.MetersPerUnit,
            MapNavGrid.VoidArenaCenter.Y * WorldScale.MetersPerUnit);

        internal static void PrewarmShaders()
        {
            if (shadersPrewarmed) return;
            shadersPrewarmed = true;
            WarmShader("Vfx/RyougiShiki/RyougiBoundarySky", "Fbt/RyougiBoundarySky");
            WarmShader("Vfx/RyougiShiki/RyougiBoundaryFloor", "Fbt/RyougiBoundaryFloor");
            WarmShader("Vfx/RyougiShiki/RyougiBoundaryPetal", "Fbt/RyougiBoundaryPetal");
            WarmShader("Vfx/RyougiShiki/RyougiBoundaryCanvas", "Fbt/RyougiBoundaryCanvas");
            WarmShader("Vfx/RyougiShiki/RyougiVoidAnime2D", "Fbt/RyougiVoidAnime2D");
        }

        static void WarmShader(string resPath, string shaderName)
        {
            var sh = ViewRuntimeUtils.ResolveShader(resPath, shaderName);
            if (sh == null) return;
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            VfxPlayer.EnqueueMaterialWarmup(mat);
            ViewRuntimeUtils.DestroySafe(ref mat);
        }

        static void HookReload()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
        }

        static void SetCameraRenderHook(bool enable)
        {
            if (enable && !camHooked)
            {
                camHooked = true;
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            }
            else if (!enable && camHooked)
            {
                camHooked = false;
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            }
        }

        static void OnBeginCameraRendering(ScriptableRenderContext _, Camera cam)
        {
            if (!isActive || !cachedState.Valid || stageRoot == null || !stageRoot.activeSelf || cam == null)
                return;
            // Sync ONLY for the actual game / main audit camera (never hijack Editor SceneView camera)
            if (Application.isPlaying)
            {
                if (cam.cameraType != CameraType.Game) return;
            }
            else
            {
                if (cam != Camera.main) return;
            }
            SyncCameraAnchoredVisuals(cam.transform.position, cam.transform.rotation, cam.fieldOfView, cam.aspect);
        }

        internal static void TriggerFloorRipple(Vector3 worldPos, float strength = 1.0f)
        {
            Vector3 origin = stageRoot != null ? stageRoot.transform.position : DefaultStageOrigin;
            var rip = new Vector4(worldPos.x - origin.x, worldPos.z - origin.z, 0f, Mathf.Clamp(strength, 0.25f, 2.0f));
            if (ripple0.z >= ripple1.z) ripple0 = rip;
            else ripple1 = rip;
        }

        internal static void Step(
            UnitViews owner,
            Simulation world,
            Unit caster,
            RyougiShikiG combo,
            float dt)
        {
            if (combo == null || !combo.IsInsideSpace || caster == null || !caster.IsAlive)
            {
                HideAll();
                return;
            }

            var voidPrefab = owner != null ? owner.ResolveVoidShikiModel() : null;
            EnsureBuilt(DefaultStageOrigin, voidPrefab);
            if (stageRoot == null) return;

            if (!isActive)
            {
                isActive = true;
                animTime = 0f;
                hasSmoothedHeadOffset = false;
                ripple0 = new Vector4(0f, -3.4f, 0f, 0.95f);
                ripple1 = new Vector4(0f, 2.6f, 0.20f, 0.75f);
                stageRoot.SetActive(true);
            }
            SetCameraRenderHook(true);
            ApplyAtmosphere();

            float stepDt = Mathf.Clamp(dt, 0f, 0.08f);
            animTime += stepDt;
            ripple0.z = Mathf.Min(10f, ripple0.z + stepDt);
            ripple1.z = Mathf.Min(10f, ripple1.z + stepDt);

            Vector3 origin = stageRoot.transform.position;
            Vector4 f0 = new Vector4(999f, 999f, 0f, 0f);
            Vector4 f1 = new Vector4(999f, 999f, 0f, 0f);
            Vector4 f2 = new Vector4(999f, 999f, 0f, 0f);
            Vector4 f3 = new Vector4(999f, 999f, 0f, 0f);

            var cPos = WorldScale.ToWorld(caster.Position);
            f0 = new Vector4(cPos.x - origin.x, cPos.z - origin.z, 0.85f, 1.0f);
            int filled = 1;
            if (world != null)
            {
                for (int i = 0; i < combo.ParticipantCount && filled < 4; i++)
                {
                    var u = world.GetUnit(combo.GetParticipantId(i));
                    if (u == null || !u.IsAlive) continue;
                    var wp = WorldScale.ToWorld(u.Position);
                    var packed = new Vector4(wp.x - origin.x, wp.z - origin.z, 0.72f, 1.0f);
                    if (filled == 1) f1 = packed;
                    else if (filled == 2) f2 = packed;
                    else f3 = packed;
                    filled++;
                }
            }

            var cam = Application.isPlaying ? (HudChrome.MainCamera ?? Camera.main) : Camera.main;
            Vector3 camWorld = cam != null ? cam.transform.position : (origin + new Vector3(0f, 6.8f, -15.5f));
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(23.0f, 0f, 0f);
            float camFov = cam != null ? cam.fieldOfView : 50f;
            float camAspect = cam != null ? cam.aspect : (16f / 9f);

            UpdateStageVisuals(
                stage: combo.Stage,
                prepare01: combo.PrepareProgress01,
                strike01: combo.StrikeProgress01,
                return01: combo.ReturnProgress01,
                time: animTime,
                stepDt: stepDt,
                camWorldPos: camWorld,
                camWorldRot: camRot,
                camFovDeg: camFov,
                camAspect: camAspect,
                f0, f1, f2, f3,
                overrideAtmosphere: true);
        }

        /// <summary>
        /// Deterministic EditMode preview entry point for <c>VisualAuditArena</c> PNG verification.
        /// Uses the currently active audit <see cref="Camera.main"/> rotation/FOV/aspect so camera-locked
        /// centered 2D accents, Mystic Eyes cut-in, Death Lines, and sumi-e ink slash match Play Mode 1-to-1.
        /// </summary>
        internal static void RenderEditorPreview(
            Vector3 originWorld,
            GameObject voidPrefab,
            RyougiShikiGStage stage,
            float prepare01,
            float strike01,
            float return01,
            float simTime,
            Vector3 camWorldPos,
            Vector4 f0,
            Vector4 f1)
        {
            EnsureBuilt(originWorld, voidPrefab);
            if (stageRoot == null) return;
            stageRoot.transform.position = originWorld;
            stageRoot.SetActive(true);
            isActive = true;
            hasSmoothedHeadOffset = false; // instant deterministic snap per preview beat
            SetCameraRenderHook(true);
            ripple0 = strike01 > 0.16f ? new Vector4(0f, 0f, (strike01 - 0.14f) * 1.6f, 1.3f) : new Vector4(f0.x, f0.y, 0.45f, 0.85f);
            ripple1 = new Vector4(f1.x, f1.y, 0.65f, 0.70f);

            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(23.0f, 0f, 0f);
            float camFov = cam != null ? cam.fieldOfView : 50f;
            float camAspect = cam != null ? cam.aspect : (16f / 9f);

            UpdateStageVisuals(
                stage, prepare01, strike01, return01, simTime, 0.016f,
                camWorldPos, camRot, camFov, camAspect,
                f0, f1,
                new Vector4(999f, 999f, 0f, 0f),
                new Vector4(999f, 999f, 0f, 0f),
                overrideAtmosphere: false);
        }

        static void UpdateStageVisuals(
            RyougiShikiGStage stage,
            float prepare01,
            float strike01,
            float return01,
            float time,
            float stepDt,
            Vector3 camWorldPos,
            Quaternion camWorldRot,
            float camFovDeg,
            float camAspect,
            Vector4 f0, Vector4 f1, Vector4 f2, Vector4 f3,
            bool overrideAtmosphere)
        {
            Vector3 origin = stageRoot.transform.position;
            Vector3 camLocal = camWorldPos - origin;

            float entryAlpha = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.0f, 0.11f, prepare01)
                : 1f;
            float exitAlpha = stage == RyougiShikiGStage.Returning
                ? 1f - Smooth01(0.10f, 0.92f, return01)
                : 1f;
            float realmAlpha = Mathf.Clamp01(entryAlpha * exitAlpha);
            float charge01 = Mathf.Clamp01(prepare01);

            // =========================================================================
            // 4-ACT CINEMATIC 3D ACCENT CHOREOGRAPHY:
            //   Act 1 (0.00..0.34): Close-up on her 3/4 side-profile Mystic Eyes -> smooth glide along her gleaming katana blade!
            //   Act 2 (0.34..0.62): Razor steel blade glint + strip opens gracefully into her coiled high diagonal strike wind-up!
            //   Act 3 (0.62..1.00): Space itself (floor + air right over the duelists + sky) visibly fractures & shears along Death Lines!
            //   Act 4 (Strike 0.00..1.00): Full-screen MBAACC monochrome sumi-e black slash -> parting spatial cuts + bokeh petals + serene bust!
            // =========================================================================
            float eyeStrip01 = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.00f, 0.07f, prepare01) * (1f - Smooth01(0.42f, 0.56f, prepare01))
                : 0f;
            float eyeToBladePan = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.15f, 0.36f, prepare01) * (1f - Smooth01(0.46f, 0.60f, prepare01))
                : 0f;
            float eyeAwaken01 = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.03f, 0.14f, prepare01)
                : (stage == RyougiShikiGStage.Striking ? (1f - Smooth01(0.16f, 0.32f, strike01)) * 0.45f : 0f);
            float eyeWaveAge01 = stage == RyougiShikiGStage.Preparing
                ? Mathf.Clamp01((prepare01 - 0.06f) / 0.28f)
                : 0f;
            float deathLines01 = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.12f, 0.62f, prepare01)
                : (stage == RyougiShikiGStage.Striking ? (1f - Smooth01(0.16f, 0.48f, strike01)) * 0.45f : 0f);
            float spaceShear01 = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.60f, 0.96f, prepare01)
                : (stage == RyougiShikiGStage.Striking ? (1f - Smooth01(0.16f, 0.58f, strike01)) * 0.72f : 0f);
            float apexConverge01 = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.66f, 0.96f, prepare01)
                : 0f;

            // Two crisp 4-point diamond blade glints: Act 2 sword-glint highlight (0.41) + Act 3 breathless pre-cut apex (0.945)!
            float glintAct2 = stage == RyougiShikiGStage.Preparing
                ? Mathf.Exp(-Mathf.Pow((prepare01 - 0.41f) / 0.046f, 2f)) * 1.15f
                : 0f;
            float glintAct3 = stage == RyougiShikiGStage.Preparing
                ? Mathf.Exp(-Mathf.Pow((prepare01 - 0.945f) / 0.038f, 2f))
                : 0f;
            float apexGlint01 = Mathf.Max(glintAct2, glintAct3);

            // Animated razor steel sheen sweeping along the katana in Act 2 (0.30..0.52) and pulsing at Act 3 apex (0.86..0.99)!
            float bladeSheenPos = stage == RyougiShikiGStage.Preparing
                ? (prepare01 < 0.65f
                    ? Mathf.Clamp01((prepare01 - 0.30f) / 0.22f)
                    : Mathf.Clamp01((prepare01 - 0.84f) / 0.15f))
                : 0f;
            float bladeSheenInt = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.28f, 0.36f, prepare01) * (1f - Smooth01(0.48f, 0.58f, prepare01))
                    + Smooth01(0.84f, 0.96f, prepare01) * 0.92f
                : 0f;

            float severInt = stage == RyougiShikiGStage.Striking && strike01 >= 0.14f
                ? (1f - Smooth01(0.18f, 0.72f, strike01))
                : 0f;
            float severSweep = stage == RyougiShikiGStage.Striking
                ? Mathf.Clamp01((strike01 - 0.13f) / 0.35f)
                : 0f;
            float riftOpen01 = stage == RyougiShikiGStage.Striking && strike01 >= 0.14f
                ? Smooth01(0.14f, 0.22f, strike01) * (1f - Smooth01(0.76f, 1.0f, strike01) * 0.30f)
                : (stage == RyougiShikiGStage.Returning ? (1f - return01) * 0.65f : 0f);
            float flashAmt = stage == RyougiShikiGStage.Returning
                ? Smooth01(0.05f, 0.45f, return01) * 0.68f
                : 0f;

            float portraitPresence;
            float portraitScale;
            float headScreenV;
            float headScreenU = 0.50f;
            float relYaw;
            float cropMinV;
            float cropMaxV;
            float cropVFeather;
            float cropHSpan;

            if (stage == RyougiShikiGStage.Preparing)
            {
                float fadeIn = Smooth01(0.00f, 0.08f, prepare01);
                float preCutHold = 1f - Smooth01(0.95f, 1.00f, prepare01) * 0.12f;
                portraitPresence = fadeIn * preCutHold;

                // Act 1 (macro 3/4 side eyes from clean unobstructed right side -> glide along gleaming blade!)
                // -> Act 2-3 (coiled high diagonal strike stance!)
                float windupU = Smooth01(0.44f, 0.64f, prepare01);
                float apexU = Smooth01(0.74f, 0.95f, prepare01);
                float stripScale = Mathf.Lerp(68.0f, 48.0f, eyeToBladePan);
                float stanceScale = Mathf.Lerp(33.0f, 34.5f, apexU);
                portraitScale = Mathf.Lerp(stanceScale, stripScale, eyeStrip01);

                // Act 1 strip (0.645..0.875): lock eyes dead-center vertically (0.760) -> glide right onto gleaming steel blade (0.755)!
                // Act 2-3 stance: float cleanly ABOVE both duelists with lower sleeves dissolving softly in washi mist!
                float stripV = Mathf.Lerp(0.760f, 0.755f, eyeToBladePan);
                float stanceV = Mathf.Lerp(0.785f, 0.780f, apexU);
                headScreenV = Mathf.Lerp(stanceV, stripV, eyeStrip01);
                headScreenU = Mathf.Lerp(0.50f, Mathf.Lerp(0.490f, 0.480f, eyeToBladePan), eyeStrip01);

                cropMinV = Mathf.Lerp(0.585f, 0.645f, eyeStrip01);
                cropMaxV = Mathf.Lerp(0.990f, 0.875f, eyeStrip01);
                cropVFeather = Mathf.Lerp(0.115f, 0.014f, eyeStrip01);
                cropHSpan = Mathf.Lerp(0.42f, Mathf.Lerp(0.32f, 0.41f, eyeToBladePan), eyeStrip01);

                // Clean unobstructed 3/4 side profile (204 deg -> sleeve behind her, eyes & blade wide open!)
                // smoothly sweeping across her katana blade (190 deg) into commanding centered strike angle (174 deg)!
                float sideYaw = Mathf.Lerp(204f, 188f, eyeToBladePan);
                relYaw = Mathf.Lerp(sideYaw, 174f, windupU);
            }
            else if (stage == RyougiShikiGStage.Striking)
            {
                portraitPresence = Smooth01(0.15f, 0.24f, strike01) * Mathf.Lerp(0.96f, 0.78f, Smooth01(0.55f, 1.0f, strike01));
                portraitScale = 31.5f;
                headScreenV = 0.805f;
                cropMinV = 0.560f;
                cropMaxV = 0.990f;
                cropVFeather = 0.095f;
                cropHSpan = 0.40f;
                relYaw = 176f;
            }
            else
            {
                portraitPresence = (1f - Smooth01(0.0f, 0.70f, return01)) * 0.78f;
                portraitScale = 31.5f;
                headScreenV = 0.805f - Smooth01(0f, 1f, return01) * 0.03f;
                cropMinV = 0.560f;
                cropMaxV = 0.990f;
                cropVFeather = 0.095f;
                cropHSpan = 0.40f;
                relYaw = 176f;
            }

            // Sample Void Shiki's skeletal pose at unit identity transform to measure a jitter-free eye->blade anchor!
            if (voidShikiGo != null)
            {
                voidShikiGo.transform.position = Vector3.zero;
                voidShikiGo.transform.rotation = Quaternion.identity;
                voidShikiGo.transform.localScale = Vector3.one;
                SampleVoidShikiPose(stage, charge01, strike01, return01);

                Vector3 rawEyeCenter;
                if (voidEyeL != null && voidEyeR != null)
                    rawEyeCenter = (voidEyeL.position + voidEyeR.position) * 0.5f;
                else if (voidHead != null)
                    rawEyeCenter = voidHead.position + new Vector3(0f, 0.075f, 0f);
                else
                    rawEyeCenter = new Vector3(0f, 1.52f, 0f);

                // During Act 1 pan (0.15..0.36), smoothly glide anchor from her 3/4 Mystic Eyes -> gleaming katana blade!
                Vector3 rawAnchor = rawEyeCenter;
                if (eyeToBladePan > 0.001f && voidSwordBase != null && voidSwordEnd != null)
                {
                    Vector3 rawBladeFocus = Vector3.Lerp(voidSwordBase.position, voidSwordEnd.position, 0.30f);
                    rawAnchor = Vector3.Lerp(rawEyeCenter, rawBladeFocus, eyeToBladePan);
                }

                float rawHeadY = rawAnchor.y;
                float rawHeadX = rawAnchor.x;
                float rawHeadZ = rawAnchor.z;
                if (!hasSmoothedHeadOffset)
                {
                    smoothedHeadLocalY = rawHeadY;
                    smoothedHeadLocalX = rawHeadX;
                    smoothedHeadLocalZ = rawHeadZ;
                    hasSmoothedHeadOffset = true;
                }
                else
                {
                    float alpha = 1f - Mathf.Exp(-8.0f * Mathf.Max(0.001f, stepDt));
                    smoothedHeadLocalY = Mathf.Lerp(smoothedHeadLocalY, rawHeadY, alpha);
                    smoothedHeadLocalX = Mathf.Lerp(smoothedHeadLocalX, rawHeadX, alpha);
                    smoothedHeadLocalZ = Mathf.Lerp(smoothedHeadLocalZ, rawHeadZ, alpha);
                }
            }

            cachedState = new FrameVisualState
            {
                Stage = stage,
                Prepare01 = charge01,
                Strike01 = strike01,
                Return01 = return01,
                Time = time,
                RealmAlpha = realmAlpha,
                PortraitPresence = portraitPresence,
                PortraitScale = portraitScale,
                TargetHeadScreenV = headScreenV,
                TargetHeadScreenU = headScreenU,
                RelYawDeg = relYaw,
                EyeAwaken01 = eyeAwaken01,
                EyeStrip01 = eyeStrip01,
                EyeWaveAge01 = eyeWaveAge01,
                DeathLines01 = deathLines01,
                ApexConverge01 = apexConverge01,
                SpaceShear01 = spaceShear01,
                ApexGlint01 = apexGlint01,
                BladeSheenPos = bladeSheenPos,
                BladeSheenInt = bladeSheenInt,
                FlashAmt = flashAmt,
                CropMinV = cropMinV,
                CropMaxV = cropMaxV,
                CropVFeather = cropVFeather,
                CropHSpan = cropHSpan,
                HeadLocalYPerUnitScale = smoothedHeadLocalY,
                HeadLocalXPerUnitScale = smoothedHeadLocalX,
                HeadLocalZPerUnitScale = smoothedHeadLocalZ,
                GlintUV = new Vector2(0.54f, 0.80f),
                Valid = true,
            };

            // 1. Update Sunlit Apricot Floor Wash + Living Lines & Points of Death + Act 3 Spatial Reality Shear!
            if (floorMat != null)
            {
                floorMat.SetVector(IdFloorParams, new Vector4(time, charge01, realmAlpha, MapNavGrid.VoidArenaWalkRadius * WorldScale.MetersPerUnit));
                floorMat.SetVector(IdSlashParams, new Vector4(deathLines01, severInt, severSweep, riftOpen01));
                floorMat.SetVector(IdDeathParams, new Vector4(apexConverge01, eyeStrip01, cropMinV, spaceShear01));
                floorMat.SetVector(IdStageOrigin, new Vector4(origin.x, origin.y, origin.z, 0f));
                floorMat.SetVector(IdRootWorldPos, new Vector4(origin.x, origin.y + 4.0f, origin.z + 30f, 0f));
                floorMat.SetVector(IdFighter0, f0);
                floorMat.SetVector(IdFighter1, f1);
                floorMat.SetVector(IdFighter2, f2);
                floorMat.SetVector(IdFighter3, f3);
                floorMat.SetVector(IdRipple0, ripple0);
                floorMat.SetVector(IdRipple1, ripple1);
            }

            // 2. Update World Calm Drifting Petals (slowing gently to near stillness in Act 3!)
            UpdateWorldPetals(time, stage, charge01, strike01, realmAlpha, camLocal);

            // 3. Immediately sync camera-anchored 2D layers (OnBeginCameraRendering will ALSO re-sync post-FollowCamera!)
            SyncCameraAnchoredVisuals(camWorldPos, camWorldRot, camFovDeg, camAspect);

            // 4. Update Warm Sunlit-Ivory Lighting Rig for the Playable Fighters
            UpdateLightingRig(flashAmt, realmAlpha, overrideAtmosphere);
        }

        // Executed right before URP renders the Game/Main camera (AFTER FollowCamera.LateUpdate!) -> ZERO 1-frame camera lag!
        static void SyncCameraAnchoredVisuals(Vector3 camWorldPos, Quaternion camWorldRot, float camFovDeg, float camAspect)
        {
            if (!cachedState.Valid || stageRoot == null) return;
            ref readonly var st = ref cachedState;
            Vector3 origin = stageRoot.transform.position;
            Vector3 camFwd = camWorldRot * Vector3.forward;
            Vector3 camRight = camWorldRot * Vector3.right;
            Vector3 camUp = camWorldRot * Vector3.up;

            float halfH = PortraitDistanceM * Mathf.Tan(Mathf.Clamp(camFovDeg, 24f, 80f) * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * Mathf.Max(0.5f, camAspect);
            float screenYNorm = st.TargetHeadScreenV * 2.0f - 1.0f;
            float screenXNorm = st.TargetHeadScreenU * 2.0f - 1.0f;
            Vector3 targetHeadWorld = camWorldPos
                + camFwd * PortraitDistanceM
                + camRight * (screenXNorm * halfW)
                + camUp * (screenYNorm * halfH);

            // 1. Place Monumental Void Shiki DEAD CENTER in the upper 2D accent canvas (zero parallax wobble, zero jitter!)
            Vector2 liveGlintUV = st.GlintUV;
            if (voidShikiGo != null)
            {
                bool showPortrait = st.PortraitPresence > 0.02f && st.RealmAlpha > 0.01f
                    && !(st.Stage == RyougiShikiGStage.Striking && st.Strike01 < 0.145f);
                if (voidShikiGo.activeSelf != showPortrait)
                    voidShikiGo.SetActive(showPortrait);

                if (showPortrait)
                {
                    float camYawDeg = camWorldRot.eulerAngles.y;
                    float camPitchDeg = Mathf.DeltaAngle(0f, camWorldRot.eulerAngles.x);
                    Quaternion portraitRot = Quaternion.Euler(camPitchDeg * 0.24f, camYawDeg + st.RelYawDeg, 0f);
                    Vector3 modelUp = portraitRot * Vector3.up;
                    Vector3 modelRight = portraitRot * Vector3.right;
                    Vector3 modelFwd = portraitRot * Vector3.forward;

                    // Exact 3D anchor subtraction -> pixel-accurate eye->blade glide at ANY 3/4 yaw angle & 0 px jitter!
                    voidShikiGo.transform.position = targetHeadWorld
                        - modelUp * (st.HeadLocalYPerUnitScale * st.PortraitScale)
                        - modelRight * (st.HeadLocalXPerUnitScale * st.PortraitScale)
                        - modelFwd * (st.HeadLocalZPerUnitScale * st.PortraitScale);
                    voidShikiGo.transform.rotation = portraitRot;
                    voidShikiGo.transform.localScale = Vector3.one * st.PortraitScale;

                    // Project actual katana blade point into exact live screen UV so the Act III-b diamond glint sits ON the steel!
                    if (voidSwordBase != null && voidSwordEnd != null && st.ApexGlint01 > 0.005f)
                    {
                        Vector3 bladeWorld = Vector3.Lerp(voidSwordBase.position, voidSwordEnd.position, 0.28f);
                        Vector3 relBlade = bladeWorld - camWorldPos;
                        float zCam = Vector3.Dot(relBlade, camFwd);
                        if (zCam > 1.0f)
                        {
                            float halfHAtZ = zCam * Mathf.Tan(Mathf.Clamp(camFovDeg, 24f, 80f) * 0.5f * Mathf.Deg2Rad);
                            float halfWAtZ = halfHAtZ * Mathf.Max(0.5f, camAspect);
                            float u = 0.5f + Vector3.Dot(relBlade, camRight) / (2f * halfWAtZ);
                            float v = 0.5f + Vector3.Dot(relBlade, camUp) / (2f * halfHAtZ);
                            liveGlintUV = new Vector2(Mathf.Clamp(u, 0.12f, 0.88f), Mathf.Clamp(v, 0.20f, 0.96f));
                        }
                    }

                    Vector3 pivotWorld = targetHeadWorld - camUp * (0.10f * halfH);
                    for (int mi = 0; mi < voidAnimeMats.Count; mi++)
                    {
                        var m = voidAnimeMats[mi];
                        if (m == null) continue;
                        float pm = voidAnimePartModes[mi];
                        float outScale = voidAnimeOutlineAllowed[mi];
                        m.SetVector(IdAnimeParams, new Vector4(st.EyeAwaken01, st.RealmAlpha, pm, st.FlashAmt));
                        m.SetVector(IdFadeRange, new Vector4(st.BladeSheenPos, st.BladeSheenInt, outScale, 0.10f));
                        m.SetVector(IdPortraitPivot, new Vector4(pivotWorld.x, pivotWorld.y, pivotWorld.z, st.PortraitPresence));
                        m.SetVector(IdCropWindow, new Vector4(st.CropMinV, st.CropMaxV, st.CropVFeather, st.CropHSpan));
                    }
                }
            }

            // 2. Anchor Sky Dome strictly to live camera position (centered eye ripple & sky death fractures lock onto her eyes!)
            if (skyRenderer != null)
                skyRenderer.transform.position = camWorldPos;
            if (skyMat != null)
            {
                Vector3 rootDir = (targetHeadWorld - camWorldPos).normalized;
                skyMat.SetVector(IdSkyParams, new Vector4(st.Time, st.Prepare01, st.RealmAlpha, st.FlashAmt));
                skyMat.SetVector(IdSlashParams, new Vector4(st.DeathLines01, st.EyeStrip01, st.EyeWaveAge01, st.SpaceShear01));
                skyMat.SetVector(IdStripWindow, new Vector4(st.CropMinV, st.CropMaxV, st.EyeStrip01, 0f));
                skyMat.SetVector(IdRootDir, new Vector4(rootDir.x, rootDir.y, rootDir.z, 0.34f));
            }

            // 3. Sync Camera-Locked Full-Screen 2D Canvas (Act II Eye-Strip Borders, Act III-b Apex Glint, Act IV Sumi-e Ink Cut!)
            slashFx?.SetVisible(st.RealmAlpha > 0.005f || st.Stage == RyougiShikiGStage.Striking || st.Stage == RyougiShikiGStage.Returning);
            slashFx?.SyncToCamera(
                st.Time, st.Stage, st.Prepare01, st.Strike01, st.Return01, st.RealmAlpha,
                st.EyeStrip01, st.CropMinV, st.CropMaxV, st.ApexGlint01, liveGlintUV,
                camWorldPos, camWorldRot, camFovDeg, camAspect);

            // 4. Sync Foreground Soft-Focus Bokeh Petal Burst (MBAACC aftermath!)
            UpdateForegroundBurstPetals(st.Stage, st.Strike01, st.Return01, st.RealmAlpha, camWorldPos, camWorldRot, camFovDeg, camAspect, origin);
        }

        static void SampleVoidShikiPose(RyougiShikiGStage stage, float prepare01, float strike01, float return01)
        {
            if (voidShikiGo == null) return;
            var btl = voidBtlstClip ?? voidIdleClip;
            var mot = voidNobleMotClip ?? btl;
            if (btl == null || mot == null) return;

            if (stage == RyougiShikiGStage.Preparing)
            {
                // Single silky continuous btlst_01 arc (zero bone snaps!):
                //   Act 1 (0.00..0.34): btlst_01 1.50 -> 1.60 s — 3/4 side-profile Mystic Eyes panning smoothly onto her gleaming katana blade!
                //   Act 2 (0.34..0.62): btlst_01 1.60 -> 1.88 s — steel blade sheen + diamond glint -> opening smoothly into high wind-up stance!
                //   Act 3 (0.62..1.00): btlst_01 1.88 -> 2.02 s — breathless coiled high diagonal strike apex while space itself fractures & shears!
                float tClip;
                if (prepare01 < 0.34f)
                    tClip = Mathf.Lerp(1.50f, 1.60f, prepare01 / 0.34f);
                else if (prepare01 < 0.62f)
                    tClip = Mathf.Lerp(1.60f, 1.88f, Smooth01(0.34f, 0.62f, prepare01));
                else
                    tClip = Mathf.Lerp(1.88f, 2.02f, (prepare01 - 0.62f) / 0.38f);
                btl.SampleAnimation(voidShikiGo, Mathf.Clamp(tClip, 0f, btl.length - 0.02f));
                return;
            }

            if (stage == RyougiShikiGStage.Striking)
            {
                // Act 4 Aftermath (revealed right after monochrome sumi-e ink cut): noble_mot 19.35 -> 20.15 s clean spotless face settle!
                float afterU = Mathf.Clamp01((strike01 - 0.14f) / 0.86f);
                float tAfter = Mathf.Lerp(19.35f, Mathf.Min(20.15f, mot.length - 0.02f), afterU);
                mot.SampleAnimation(voidShikiGo, Mathf.Clamp(tAfter, 0f, mot.length - 0.02f));
                return;
            }

            float tRet = Mathf.Lerp(Mathf.Min(20.12f, mot.length - 0.02f), Mathf.Max(0.01f, mot.length - 0.02f), return01);
            mot.SampleAnimation(voidShikiGo, Mathf.Clamp(tRet, 0f, mot.length - 0.02f));
        }

        static void SampleBlendedClipPoses(AnimationClip clipA, float timeA, AnimationClip clipB, float timeB, float weightB)
        {
            if (voidBones == null || voidBones.Length == 0 || clipA == null || clipB == null)
            {
                var c = weightB < 0.5f ? clipA : clipB;
                c?.SampleAnimation(voidShikiGo, Mathf.Clamp(weightB < 0.5f ? timeA : timeB, 0f, Mathf.Max(0.01f, c.length - 0.01f)));
                return;
            }
            clipA.SampleAnimation(voidShikiGo, Mathf.Clamp(timeA, 0f, Mathf.Max(0.01f, clipA.length - 0.01f)));
            int count = voidBones.Length;
            for (int i = 0; i < count; i++)
            {
                var tr = voidBones[i];
                if (tr == null) continue;
                voidPosePosA[i] = tr.localPosition;
                voidPoseRotA[i] = tr.localRotation;
            }
            clipB.SampleAnimation(voidShikiGo, Mathf.Clamp(timeB, 0f, Mathf.Max(0.01f, clipB.length - 0.01f)));
            for (int i = 0; i < count; i++)
            {
                var tr = voidBones[i];
                if (tr == null) continue;
                tr.localPosition = Vector3.Lerp(voidPosePosA[i], tr.localPosition, weightB);
                tr.localRotation = Quaternion.Slerp(voidPoseRotA[i], tr.localRotation, weightB);
            }
        }

        static void UpdateWorldPetals(float time, RyougiShikiGStage stage, float charge01, float strike01, float realmAlpha, Vector3 camLocal)
        {
            if (petalMesh == null || petalSpecs == null) return;

            // Meditative pacing: calm drift in Act I-II, decelerating smoothly toward hushed stillness in Act III-b (0.78..1.00)!
            float stillnessSlow = stage == RyougiShikiGStage.Preparing
                ? Mathf.Lerp(1.0f, 0.16f, Smooth01(0.76f, 0.96f, charge01))
                : 1.15f;
            float timeFlow = time * 0.40f * stillnessSlow;
            float surge = stage == RyougiShikiGStage.Striking && strike01 >= 0.14f
                ? Smooth01(0.14f, 0.34f, strike01) * 1.45f
                : 0f;
            int v = 0;

            for (int i = 0; i < WorldPetalCount; i++)
            {
                ref readonly var sp = ref petalSpecs[i];
                float pX, pY, pZ;
                if (!sp.IsSky)
                {
                    float spanX = 36f;
                    float spanY = 8.5f;
                    float spanZ = 34f;
                    pX = Mathf.Repeat(sp.BaseLocal.x - timeFlow * sp.DriftSpeed * 1.15f - surge * 2.2f + spanX * 0.5f, spanX) - spanX * 0.5f;
                    pY = Mathf.Repeat(sp.BaseLocal.y - timeFlow * sp.FallSpeed * 0.65f + spanY, spanY) + 0.25f;
                    pZ = Mathf.Repeat(sp.BaseLocal.z - timeFlow * sp.DriftSpeed * 0.28f + spanZ * 0.5f, spanZ) - spanZ * 0.5f + 2.0f;
                    pX += Mathf.Sin(time * 0.68f + sp.Phase) * sp.SwayAmp;
                }
                else
                {
                    float spanX = 54f;
                    float spanY = 20f;
                    pX = Mathf.Repeat(sp.BaseLocal.x - timeFlow * sp.DriftSpeed * 1.45f - surge * 3.0f + spanX * 0.5f, spanX) - spanX * 0.5f;
                    pY = Mathf.Repeat(sp.BaseLocal.y - timeFlow * sp.FallSpeed * 0.50f + spanY, spanY) - 4.0f;
                    pZ = sp.BaseLocal.z + Mathf.Cos(time * 0.42f + sp.Phase) * 1.8f;
                    pX += Mathf.Sin(time * 0.55f + sp.Phase) * sp.SwayAmp * 1.35f;
                }

                Vector3 center = new Vector3(pX, pY, pZ);
                Vector3 camVec = camLocal - center;
                float camDist = camVec.magnitude;
                float nearCamFade = Smooth01(6.5f, 12.0f, camDist);
                Vector3 toCam = camDist > 1e-4f ? (camVec / camDist) : Vector3.back;
                Vector3 right = Vector3.Cross(Vector3.up, toCam);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                else right.Normalize();
                Vector3 up = Vector3.Cross(toCam, right);

                float spinA = time * sp.TumbleFreq * 0.45f * stillnessSlow + sp.Phase;
                float tilt = Mathf.Cos(spinA * 0.68f);
                float ca = Mathf.Cos(spinA);
                float sa = Mathf.Sin(spinA);
                Vector3 rAxis = (right * ca + up * sa) * (sp.Size * 0.48f);
                Vector3 uAxis = (-right * sa + up * ca) * (sp.Size * (0.48f + 0.46f * Mathf.Abs(tilt)));

                petalVerts[v]     = center - rAxis - uAxis;
                petalVerts[v + 1] = center + rAxis - uAxis;
                petalVerts[v + 2] = center + rAxis + uAxis;
                petalVerts[v + 3] = center - rAxis + uAxis;

                Color c;
                if (sp.TintKind == 0)
                    c = new Color(1.00f, 0.99f, 0.96f, 0.84f);
                else if (sp.TintKind == 1)
                    c = new Color(0.84f, 0.62f, 0.54f, 0.78f);
                else
                    c = new Color(0.68f, 0.40f, 0.36f, 0.82f);

                Color lin = c.linear;
                lin.a = c.a * realmAlpha * nearCamFade;
                petalColors[v] = petalColors[v + 1] = petalColors[v + 2] = petalColors[v + 3] = lin;
                v += 4;
            }

            petalMesh.vertices = petalVerts;
            petalMesh.colors = petalColors;
            petalMesh.RecalculateBounds();
        }

        // MBAACC 10.33s - 10.67s iconic foreground soft-focus bokeh petal burst sweeping across the viewport after the cut!
        static void UpdateForegroundBurstPetals(
            RyougiShikiGStage stage,
            float strike01,
            float return01,
            float realmAlpha,
            Vector3 camWorldPos,
            Quaternion camWorldRot,
            float camFovDeg,
            float camAspect,
            Vector3 stageOrigin)
        {
            if (burstPetalRenderer == null || burstPetalMesh == null || burstSpecs == null) return;

            float burstAge;
            float burstEnvelope;
            if (stage == RyougiShikiGStage.Striking && strike01 >= 0.15f)
            {
                burstAge = (strike01 - 0.15f) * 2.0f;
                burstEnvelope = Smooth01(0.15f, 0.36f, strike01);
            }
            else if (stage == RyougiShikiGStage.Returning)
            {
                burstAge = 1.70f + return01 * 0.75f;
                burstEnvelope = 1f - Smooth01(0.18f, 0.85f, return01);
            }
            else
            {
                burstPetalRenderer.enabled = false;
                return;
            }

            burstPetalRenderer.enabled = burstEnvelope > 0.01f;
            if (!burstPetalRenderer.enabled) return;

            Vector3 camFwd = camWorldRot * Vector3.forward;
            Vector3 camRight = camWorldRot * Vector3.right;
            Vector3 camUp = camWorldRot * Vector3.up;
            float tanHalfFov = Mathf.Tan(Mathf.Clamp(camFovDeg, 24f, 85f) * 0.5f * Mathf.Deg2Rad);
            float aspect = Mathf.Clamp(camAspect, 1.1f, 2.6f);

            int v = 0;
            for (int i = 0; i < BurstPetalCount; i++)
            {
                ref readonly var bp = ref burstSpecs[i];
                float u = bp.StartU + bp.VelU * burstAge + Mathf.Sin(burstAge * 1.4f + bp.Phase) * 0.06f;
                float vCoord = bp.StartV + bp.VelV * burstAge + Mathf.Cos(burstAge * 1.1f + bp.Phase) * 0.05f;
                u = Mathf.Repeat(u + 1.35f, 2.70f) - 1.35f;
                vCoord = Mathf.Repeat(vCoord + 1.35f, 2.70f) - 1.35f;

                float halfH = bp.DepthM * tanHalfFov;
                float halfW = halfH * aspect;

                Vector3 worldPos = camWorldPos
                    + camFwd * bp.DepthM
                    + camRight * (u * halfW)
                    + camUp * (vCoord * halfH);
                Vector3 localPos = worldPos - stageOrigin;

                float spinA = burstAge * bp.Spin + bp.Phase;
                float ca = Mathf.Cos(spinA);
                float sa = Mathf.Sin(spinA);
                float grow = Mathf.Lerp(0.72f, 1.12f, Smooth01(0.0f, 0.65f, burstAge));
                float sz = bp.Size * grow * (bp.DepthM / 2.2f);
                Vector3 rAxis = (camRight * ca + camUp * sa) * (sz * 0.56f);
                Vector3 uAxis = (-camRight * sa + camUp * ca) * (sz * 0.84f);

                burstVerts[v]     = localPos - rAxis - uAxis;
                burstVerts[v + 1] = localPos + rAxis - uAxis;
                burstVerts[v + 2] = localPos + rAxis + uAxis;
                burstVerts[v + 3] = localPos - rAxis + uAxis;

                Color srgb;
                if (bp.TintKind == 0)
                    srgb = new Color(1.00f, 0.992f, 0.972f, 0.86f);
                else if (bp.TintKind == 1)
                    srgb = new Color(0.95f, 0.82f, 0.72f, 0.78f);
                else
                    srgb = new Color(0.79f, 0.55f, 0.43f, 0.76f);

                // Keep central combat zone AND centered upper Void Shiki face clean while lush soft petals frame the viewport!
                float centerDist = Mathf.Sqrt(u * u + (vCoord + 0.10f) * (vCoord + 0.10f));
                float faceDist = Mathf.Sqrt(u * u + (vCoord - 0.48f) * (vCoord - 0.48f));
                float sightClear = Mathf.Min(
                    Mathf.Lerp(0.20f, 0.96f, Smooth01(0.24f, 0.82f, centerDist)),
                    Mathf.Lerp(0.14f, 0.96f, Smooth01(0.16f, 0.52f, faceDist)));
                Color lin = srgb.linear;
                lin.r *= 1.32f; lin.g *= 1.32f; lin.b *= 1.32f;
                lin.a = srgb.a * burstEnvelope * sightClear * Mathf.Max(0.25f, realmAlpha);

                burstColors[v] = burstColors[v + 1] = burstColors[v + 2] = burstColors[v + 3] = lin;
                v += 4;
            }

            burstPetalMesh.vertices = burstVerts;
            burstPetalMesh.colors = burstColors;
            burstPetalMesh.RecalculateBounds();
        }

        static void UpdateLightingRig(float flashAmt, float realmAlpha, bool overrideAtmosphere)
        {
            if (keyWarmLight != null)
            {
                keyWarmLight.color = new Color(1.00f, 0.95f, 0.88f);
                keyWarmLight.intensity = (1.18f + flashAmt * 0.35f) * Mathf.Max(0.30f, realmAlpha);
            }
            if (rimLavenderLight != null)
            {
                rimLavenderLight.color = new Color(0.92f, 0.88f, 0.96f);
                rimLavenderLight.intensity = 0.42f * Mathf.Max(0.25f, realmAlpha);
            }
            if (arenaFillLight != null)
            {
                arenaFillLight.color = new Color(0.96f, 0.86f, 0.76f);
                arenaFillLight.intensity = 0.48f * Mathf.Max(0.25f, realmAlpha);
            }

            if (overrideAtmosphere && atmosphereApplied)
            {
                RenderSettings.ambientSkyColor = new Color(0.72f, 0.68f, 0.62f);
                RenderSettings.ambientEquatorColor = new Color(0.64f, 0.56f, 0.49f);
                RenderSettings.ambientGroundColor = new Color(0.50f, 0.41f, 0.35f);
            }
        }

        static void EnsureBuilt(Vector3 origin, GameObject voidPrefab)
        {
            HookReload();

            if (stageRoot == null)
            {
                stageRoot = new GameObject("RyougiBoundaryArena") { hideFlags = HideFlags.DontSave };
                stageRoot.transform.position = origin;

                // 1. Warm Ivory-Peach Sky Dome (Background+40)
                var skyShader = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundarySky", "Fbt/RyougiBoundarySky");
                if (skyShader != null)
                {
                    skyMat = new Material(skyShader) { name = "RyougiBoundarySkyMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Background + 40 };
                    skyMesh = BuildSphereMesh("RyougiBoundarySkyMesh", 48, 28, SkyDomeRadiusM);
                    var skyGo = new GameObject("BoundarySkyDome") { hideFlags = HideFlags.DontSave };
                    skyGo.transform.SetParent(stageRoot.transform, false);
                    skyGo.AddComponent<MeshFilter>().sharedMesh = skyMesh;
                    skyRenderer = skyGo.AddComponent<MeshRenderer>();
                    skyRenderer.sharedMaterial = skyMat;
                    skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    skyRenderer.receiveShadows = false;
                }

                // 2. Seamless Painterly Apricot-Cream Floor Wash + Death Lines + Ground-Only Parallax Spatial Rifts (Background+50)
                var floorShader = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundaryFloor", "Fbt/RyougiBoundaryFloor");
                if (floorShader != null)
                {
                    floorMat = new Material(floorShader) { name = "RyougiBoundaryFloorMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Background + 50 };
                    var floorSlashTex = Resources.Load<Texture2D>("Vfx/Valencina/Fx_T_Shape_Slash_09_hw");
                    var floorNoiseTex = Resources.Load<Texture2D>("Vfx/LeiHeng/fx_t_noise_16_hw");
                    if (floorSlashTex != null) floorMat.SetTexture("_SlashTex", floorSlashTex);
                    if (floorNoiseTex != null) floorMat.SetTexture("_NoiseTex", floorNoiseTex);
                    floorMesh = BuildFloorQuadMesh("RyougiBoundaryFloorMesh", FloorSizeM);
                    var floorGo = new GameObject("BoundaryPainterlyFloor") { hideFlags = HideFlags.DontSave };
                    floorGo.transform.SetParent(stageRoot.transform, false);
                    floorGo.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                    floorGo.AddComponent<MeshFilter>().sharedMesh = floorMesh;
                    floorRenderer = floorGo.AddComponent<MeshRenderer>();
                    floorRenderer.sharedMaterial = floorMat;
                    floorRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    floorRenderer.receiveShadows = false;
                }

                // 3. Camera-Locked 2D Sumi-e Ink & Cut-In Panel Canvas
                slashFx = new RyougiBoundarySlashFx(stageRoot.transform);

                // 4. Batched Calm World Petals + Foreground Bokeh Burst Petals
                BuildPetalBatches(stageRoot.transform);

                // 5. Warm Sunlit-Ivory Studio Lighting Rig
                keyWarmLight = CreateDirLight(stageRoot.transform, "BoundaryKeyWarmLight", Quaternion.Euler(38f, -26f, 0f), new Color(1.00f, 0.95f, 0.88f), 1.18f);
                rimLavenderLight = CreateDirLight(stageRoot.transform, "BoundaryRimLavenderLight", Quaternion.Euler(22f, 152f, 0f), new Color(0.92f, 0.88f, 0.96f), 0.42f);
                arenaFillLight = CreateDirLight(stageRoot.transform, "BoundaryArenaFillLight", Quaternion.Euler(65f, 24f, 0f), new Color(0.96f, 0.86f, 0.76f), 0.48f);
            }

            if (voidPrefab != null && (voidShikiGo == null || voidShikiSourcePrefab != voidPrefab))
            {
                if (voidShikiGo != null)
                {
                    var old = voidShikiGo;
                    ViewRuntimeUtils.DestroySafe(ref old);
                    voidShikiGo = null;
                }
                voidShikiSourcePrefab = voidPrefab;
                voidShikiGo = Object.Instantiate(voidPrefab, stageRoot.transform, false);
                voidShikiGo.name = "MonumentalVoidShiki2D";
                voidShikiGo.hideFlags = HideFlags.DontSave;
                voidShikiAnim = voidShikiGo.GetComponent<Animation>();
                voidBtlstClip = voidShikiAnim != null ? voidShikiAnim.GetClip("btlst_01") : null;
                voidNobleMotClip = voidShikiAnim != null ? voidShikiAnim.GetClip("noble_mot") : null;
                voidIdleClip = voidShikiAnim != null ? (voidShikiAnim.GetClip("idle") ?? voidShikiAnim.GetClip("snt")) : null;
                if (voidShikiAnim != null) voidShikiAnim.enabled = false;
                voidShikiRenderers = voidShikiGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                ApplyVoidAnime2DMaterials(voidShikiRenderers);
                for (int i = 0; i < voidShikiRenderers.Length; i++)
                {
                    voidShikiRenderers[i].updateWhenOffscreen = true;
                    voidShikiRenderers[i].forceMatrixRecalculationPerRender = true;
                    voidShikiRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    voidShikiRenderers[i].receiveShadows = false;
                }
                voidChest = FindDeepChild(voidShikiGo.transform, "attach_hitloc")
                    ?? FindDeepChild(voidShikiGo.transform, "chest");
                voidHead = FindDeepChild(voidShikiGo.transform, "head");
                voidEyeL = FindDeepChild(voidShikiGo.transform, "eye_l") ?? FindDeepChild(voidShikiGo.transform, "left_eye");
                voidEyeR = FindDeepChild(voidShikiGo.transform, "eye_r") ?? FindDeepChild(voidShikiGo.transform, "right_eye");
                voidSwordBase = FindDeepChild(voidShikiGo.transform, "attach_sword_base") ?? FindDeepChild(voidShikiGo.transform, "katana_r");
                voidSwordEnd = FindDeepChild(voidShikiGo.transform, "attach_sword_end") ?? voidSwordBase;

                var allTr = voidShikiGo.GetComponentsInChildren<Transform>(true);
                int boneCount = Mathf.Max(0, allTr.Length - 1);
                voidBones = new Transform[boneCount];
                voidPosePosA = new Vector3[boneCount];
                voidPoseRotA = new Quaternion[boneCount];
                int bi = 0;
                for (int i = 0; i < allTr.Length; i++)
                {
                    if (allTr[i] == voidShikiGo.transform) continue;
                    voidBones[bi++] = allTr[i];
                }
            }
        }

        static void BuildPetalBatches(Transform parent)
        {
            var sh = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundaryPetal", "Fbt/RyougiBoundaryPetal");
            if (sh == null) return;

            petalMat = new Material(sh) { name = "RyougiBoundaryPetalMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 20 };
            petalSpecs = new PetalSpec[WorldPetalCount];
            petalVerts = new Vector3[WorldPetalCount * 4];
            petalUvs = new Vector2[WorldPetalCount * 4];
            petalUv2s = new Vector2[WorldPetalCount * 4];
            petalColors = new Color[WorldPetalCount * 4];
            int[] tris = new int[WorldPetalCount * 6];

            var rng = new System.Random(19980814);
            for (int i = 0; i < WorldPetalCount; i++)
            {
                bool isSky = i >= CalmPetalCount;
                petalSpecs[i] = new PetalSpec
                {
                    BaseLocal = isSky
                        ? new Vector3(((float)rng.NextDouble() - 0.5f) * 54f, (float)rng.NextDouble() * 18f, 22f + (float)rng.NextDouble() * 20f)
                        : new Vector3(((float)rng.NextDouble() - 0.5f) * 34f, (float)rng.NextDouble() * 8.0f, ((float)rng.NextDouble() - 0.5f) * 32f),
                    Size = isSky ? (0.34f + (float)rng.NextDouble() * 0.34f) : (0.16f + (float)rng.NextDouble() * 0.14f),
                    DriftSpeed = 0.72f + (float)rng.NextDouble() * 0.95f,
                    FallSpeed = 0.38f + (float)rng.NextDouble() * 0.55f,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    TumbleFreq = 1.1f + (float)rng.NextDouble() * 1.8f,
                    SwayAmp = 0.45f + (float)rng.NextDouble() * 0.85f,
                    IsSky = isSky,
                    TintKind = (byte)(i % 3 == 0 ? 2 : (i % 2 == 0 ? 1 : 0)),
                };

                int v = i * 4;
                petalUvs[v] = new Vector2(0f, 0f);
                petalUvs[v + 1] = new Vector2(1f, 0f);
                petalUvs[v + 2] = new Vector2(1f, 1f);
                petalUvs[v + 3] = new Vector2(0f, 1f);
                var soft = new Vector2(isSky ? 0.22f : 0.10f, 0f);
                petalUv2s[v] = petalUv2s[v + 1] = petalUv2s[v + 2] = petalUv2s[v + 3] = soft;
                int t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }

            petalMesh = new Mesh { name = "RyougiBoundaryPetalsMesh", hideFlags = HideFlags.HideAndDontSave };
            petalMesh.MarkDynamic();
            petalMesh.vertices = petalVerts;
            petalMesh.uv = petalUvs;
            petalMesh.uv2 = petalUv2s;
            petalMesh.colors = petalColors;
            petalMesh.triangles = tris;

            var go = new GameObject("BoundaryCalmPetals") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = petalMesh;
            petalRenderer = go.AddComponent<MeshRenderer>();
            petalRenderer.sharedMaterial = petalMat;
            petalRenderer.shadowCastingMode = ShadowCastingMode.Off;
            petalRenderer.receiveShadows = false;
            petalRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

            burstPetalMat = new Material(sh) { name = "RyougiBoundaryBurstPetalMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 48 };
            burstSpecs = new BurstPetalSpec[BurstPetalCount];
            burstVerts = new Vector3[BurstPetalCount * 4];
            burstUvs = new Vector2[BurstPetalCount * 4];
            burstUv2s = new Vector2[BurstPetalCount * 4];
            burstColors = new Color[BurstPetalCount * 4];
            int[] bTris = new int[BurstPetalCount * 6];

            for (int i = 0; i < BurstPetalCount; i++)
            {
                bool hugeForeground = (i % 4) == 0;
                float softVal = hugeForeground ? 0.88f : (0.42f + (float)rng.NextDouble() * 0.36f);
                burstSpecs[i] = new BurstPetalSpec
                {
                    StartU = ((float)rng.NextDouble() - 0.30f) * 2.4f,
                    StartV = ((float)rng.NextDouble() - 0.42f) * 2.2f,
                    VelU = -(0.35f + (float)rng.NextDouble() * 0.65f),
                    VelV = -(0.12f + (float)rng.NextDouble() * 0.38f),
                    DepthM = hugeForeground ? (1.35f + (float)rng.NextDouble() * 0.45f) : (2.1f + (float)rng.NextDouble() * 1.4f),
                    Size = hugeForeground ? (0.46f + (float)rng.NextDouble() * 0.34f) : (0.18f + (float)rng.NextDouble() * 0.22f),
                    Spin = ((float)rng.NextDouble() - 0.5f) * 2.2f,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    Softness = softVal,
                    TintKind = (byte)(i % 5 == 0 ? 2 : (i % 3 == 0 ? 1 : 0)),
                };

                int v = i * 4;
                burstUvs[v] = new Vector2(0f, 0f);
                burstUvs[v + 1] = new Vector2(1f, 0f);
                burstUvs[v + 2] = new Vector2(1f, 1f);
                burstUvs[v + 3] = new Vector2(0f, 1f);
                var soft = new Vector2(softVal, 0f);
                burstUv2s[v] = burstUv2s[v + 1] = burstUv2s[v + 2] = burstUv2s[v + 3] = soft;
                int t = i * 6;
                bTris[t] = v; bTris[t + 1] = v + 2; bTris[t + 2] = v + 1;
                bTris[t + 3] = v; bTris[t + 4] = v + 3; bTris[t + 5] = v + 2;
            }

            burstPetalMesh = new Mesh { name = "RyougiBoundaryBurstPetalsMesh", hideFlags = HideFlags.HideAndDontSave };
            burstPetalMesh.MarkDynamic();
            burstPetalMesh.vertices = burstVerts;
            burstPetalMesh.uv = burstUvs;
            burstPetalMesh.uv2 = burstUv2s;
            burstPetalMesh.colors = burstColors;
            burstPetalMesh.triangles = bTris;

            var bGo = new GameObject("BoundaryForegroundBurstPetals") { hideFlags = HideFlags.DontSave };
            bGo.transform.SetParent(parent, false);
            bGo.AddComponent<MeshFilter>().sharedMesh = burstPetalMesh;
            burstPetalRenderer = bGo.AddComponent<MeshRenderer>();
            burstPetalRenderer.sharedMaterial = burstPetalMat;
            burstPetalRenderer.shadowCastingMode = ShadowCastingMode.Off;
            burstPetalRenderer.receiveShadows = false;
            burstPetalRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            burstPetalRenderer.enabled = false;
        }

        static void ApplyAtmosphere()
        {
            if (atmosphereApplied) return;
            atmosphereApplied = true;

            MapSky.SuppressMapSkyLighting = true;
            savedDirLights.Clear();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l == null || l.type != LightType.Directional) continue;
                if (stageRoot != null && l.transform.IsChildOf(stageRoot.transform)) continue;
                savedDirLights.Add(new SavedDirLight { Light = l, Enabled = l.enabled });
                l.enabled = false;
            }

            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientSky = RenderSettings.ambientSkyColor;
            savedAmbientEquator = RenderSettings.ambientEquatorColor;
            savedAmbientGround = RenderSettings.ambientGroundColor;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;
            savedFog = RenderSettings.fog;
            savedFogMode = RenderSettings.fogMode;
            savedFogColor = RenderSettings.fogColor;
            savedFogDensity = RenderSettings.fogDensity;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.68f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.64f, 0.56f, 0.49f);
            RenderSettings.ambientGroundColor = new Color(0.50f, 0.41f, 0.35f);
            RenderSettings.reflectionIntensity = 0.28f;
            RenderSettings.fog = false;

            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (cam != null)
            {
                savedCamValid = true;
                savedCamClear = cam.clearFlags;
                savedCamBg = cam.backgroundColor;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.99f, 0.96f, 0.91f, 1f);
            }
        }

        static void RestoreAtmosphere()
        {
            if (!atmosphereApplied) return;
            atmosphereApplied = false;

            for (int i = 0; i < savedDirLights.Count; i++)
            {
                if (savedDirLights[i].Light != null)
                    savedDirLights[i].Light.enabled = savedDirLights[i].Enabled;
            }
            savedDirLights.Clear();

            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientSkyColor = savedAmbientSky;
            RenderSettings.ambientEquatorColor = savedAmbientEquator;
            RenderSettings.ambientGroundColor = savedAmbientGround;
            RenderSettings.reflectionIntensity = savedReflectionIntensity;
            RenderSettings.fog = savedFog;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;

            if (savedCamValid)
            {
                savedCamValid = false;
                var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
                if (cam != null)
                {
                    cam.clearFlags = savedCamClear;
                    cam.backgroundColor = savedCamBg;
                }
            }

            MapSky.SuppressMapSkyLighting = false;
            MapSky.Current?.ReapplyLighting();
            MapSky.Current?.ReapplyBackdropToCamera();
        }

        internal static void HideAll()
        {
            SetCameraRenderHook(false);
            cachedState.Valid = false;
            hasSmoothedHeadOffset = false;
            if (atmosphereApplied)
                RestoreAtmosphere();
            if (stageRoot != null && stageRoot.activeSelf)
                stageRoot.SetActive(false);
            isActive = false;
        }

        static void ApplyVoidAnime2DMaterials(SkinnedMeshRenderer[] renderers)
        {
            DisposeVoidAnimeMats();
            var animeShader = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiVoidAnime2D", "Fbt/RyougiVoidAnime2D");
            if (animeShader == null || renderers == null) return;
            var washiNoise = Resources.Load<Texture2D>("Vfx/LeiHeng/fx_t_noise_16_hw");

            for (int r = 0; r < renderers.Length; r++)
            {
                var smr = renderers[r];
                if (smr == null) continue;
                var origMats = smr.sharedMaterials;
                if (origMats == null || origMats.Length == 0) continue;
                var newMats = new Material[origMats.Length];
                for (int i = 0; i < origMats.Length; i++)
                {
                    var src = origMats[i];
                    var dst = new Material(animeShader)
                    {
                        name = (src != null ? src.name : "void") + "_Anime2D",
                        hideFlags = HideFlags.HideAndDontSave,
                        renderQueue = (int)RenderQueue.Background + 70,
                    };
                    if (src != null)
                    {
                        var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
                        if (tex != null) dst.SetTexture("_BaseMap", tex);
                        if (src.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                        else if (src.HasProperty("_Color")) dst.SetColor("_BaseColor", src.GetColor("_Color"));
                        if (src.HasProperty("_Cutoff")) dst.SetFloat("_Cutoff", src.GetFloat("_Cutoff"));
                    }
                    if (washiNoise != null) dst.SetTexture("_NoiseTex", washiNoise);

                    string matName = src != null ? src.name.ToLowerInvariant() : string.Empty;
                    float partMode;
                    float outlineAllowed;
                    if (matName.Contains("eye"))
                    {
                        partMode = 2f;
                        outlineAllowed = 0f;
                    }
                    else if (matName.Contains("face") || matName.Contains("skin") || matName.Contains("foot"))
                    {
                        partMode = 1f;
                        outlineAllowed = 0f;
                    }
                    else if (matName.Contains("hair_accse"))
                    {
                        partMode = 5f;
                        outlineAllowed = 0f;
                    }
                    else if (matName.Contains("hair"))
                    {
                        partMode = 3f;
                        outlineAllowed = 0.85f;
                    }
                    else if (matName.Contains("katana"))
                    {
                        partMode = 4f;
                        outlineAllowed = 0.75f;
                    }
                    else if (matName.Contains("cloth_obi") || matName.Contains("sitaura") || matName.Contains("sita_naka") || matName.Contains("uchikake_ura"))
                    {
                        partMode = 5f;
                        outlineAllowed = 0.75f;
                    }
                    else
                    {
                        partMode = 0f;
                        outlineAllowed = 0.88f;
                    }

                    voidAnimeMats.Add(dst);
                    voidAnimePartModes.Add(partMode);
                    voidAnimeOutlineAllowed.Add(outlineAllowed);
                    newMats[i] = dst;
                }
                smr.sharedMaterials = newMats;
            }
        }

        static void DisposeVoidAnimeMats()
        {
            for (int i = 0; i < voidAnimeMats.Count; i++)
            {
                var m = voidAnimeMats[i];
                ViewRuntimeUtils.DestroySafe(ref m);
            }
            voidAnimeMats.Clear();
            voidAnimePartModes.Clear();
            voidAnimeOutlineAllowed.Clear();
        }

        internal static void Dispose()
        {
            HideAll();
            DisposeVoidAnimeMats();
            slashFx?.Dispose();
            slashFx = null;
            ViewRuntimeUtils.DestroySafe(ref skyMat);
            ViewRuntimeUtils.DestroySafe(ref skyMesh);
            ViewRuntimeUtils.DestroySafe(ref floorMat);
            ViewRuntimeUtils.DestroySafe(ref floorMesh);
            ViewRuntimeUtils.DestroySafe(ref petalMat);
            ViewRuntimeUtils.DestroySafe(ref petalMesh);
            ViewRuntimeUtils.DestroySafe(ref burstPetalMat);
            ViewRuntimeUtils.DestroySafe(ref burstPetalMesh);
            if (stageRoot != null)
            {
                var go = stageRoot;
                ViewRuntimeUtils.DestroySafe(ref go);
                stageRoot = null;
            }
            skyRenderer = null;
            floorRenderer = null;
            petalRenderer = null;
            burstPetalRenderer = null;
            voidShikiGo = null;
            voidShikiSourcePrefab = null;
            voidShikiAnim = null;
            voidBtlstClip = null;
            voidNobleMotClip = null;
            voidIdleClip = null;
            voidShikiRenderers = null;
            voidBones = null;
            voidPosePosA = null;
            voidPoseRotA = null;
            voidChest = null;
            voidHead = null;
            voidEyeL = null;
            voidEyeR = null;
            voidSwordBase = null;
            voidSwordEnd = null;
            keyWarmLight = null;
            rimLavenderLight = null;
            arenaFillLight = null;
            petalSpecs = null;
            petalVerts = null;
            petalUvs = null;
            petalUv2s = null;
            petalColors = null;
            burstSpecs = null;
            burstVerts = null;
            burstUvs = null;
            burstUv2s = null;
            burstColors = null;
            isActive = false;
            shadersPrewarmed = false;
        }

        static float Smooth01(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        static Light CreateDirLight(Transform parent, string name, Quaternion rot, Color col, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = col;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == targetName) return c;
                var found = FindDeepChild(c, targetName);
                if (found != null) return found;
            }
            return null;
        }

        static Mesh BuildFloorQuadMesh(string name, float size)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            float h = size * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-h, 0f, -h),
                new Vector3( h, 0f, -h),
                new Vector3( h, 0f,  h),
                new Vector3(-h, 0f,  h),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildSphereMesh(string name, int lonSegs, int latSegs, float radius)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            int vCount = (lonSegs + 1) * (latSegs + 1);
            var verts = new Vector3[vCount];
            var tris = new int[lonSegs * latSegs * 6];
            int vi = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = (v - 0.5f) * Mathf.PI;
                float cp = Mathf.Cos(phi);
                float sp = Mathf.Sin(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    verts[vi++] = new Vector3(Mathf.Cos(theta) * cp * radius, sp * radius, Mathf.Sin(theta) * cp * radius);
                }
            }
            int ti = 0;
            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int i0 = lat * stride + lon;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris[ti++] = i0;
                    tris[ti++] = i2;
                    tris[ti++] = i1;
                    tris[ti++] = i1;
                    tris[ti++] = i2;
                    tris[ti++] = i3;
                }
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
