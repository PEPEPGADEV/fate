using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Isolated stark-white Final Boundary Reality Marble («Последняя грань / Граница Пустоты»)
    /// rendered over <see cref="MapNavGrid.ZoneVoid"/> for <see cref="RyougiShikiG"/>:
    /// <list type="bullet">
    /// <item>High-key alabaster-white mist sky dome (<c>Fbt/RyougiBoundarySky</c>) with soft silver-ash eclipse veil
    ///       framing Void Shiki's kimono, minimal threshold ring, sparse late-charge death lines, and climax ink-crimson sever.</item>
    /// <item>Pale reflective silver-white mirror water plane (<c>Fbt/RyougiBoundaryFloor</c>) dissolving seamlessly into
    ///       boundless white mist outside the crisp 15.36 m ink-silver boundary, with grounded MOBA fighter shadows and sever chasm.</item>
    /// <item>Monumental animated 3D Void Shiki (<c>void_shiki.fbx</c>, <c>noble_mot</c>) with zero-snap bone-slerp pose
    ///       blending and frame-exact synchronization of her 18.63–18.78 s upper-right-to-lower-left katana cleave.</item>
    /// <item>Drifting snow-white petals &amp; pale ash flecks (<c>Fbt/RyougiBoundaryPetal</c>) and an isolated high-key
    ///       alabaster studio lighting rig that restores Fuyuki's <see cref="MapSky"/> cleanly on exit.</item>
    /// </list>
    /// </summary>
    internal static class RyougiBoundaryArenaView
    {
        const float SkyDomeRadiusM = 210f;
        const float FloorSizeM = 64f;
        // Monumental bust/portrait scale during Side-Profile & Eye-Lock Acts I-II, pulling smoothly back for the full katana cleave!
        const float VoidShikiPortraitScale = 18.2f;
        const float VoidShikiStrikeScale = 14.4f;
        const float VoidShikiNorthZ = 41.0f;
        const float VoidShikiTargetHeadY = 0.45f;
        const int ArenaPetalCount = 105;
        const int SkyPetalCount = 65;
        const int TotalPetalCount = ArenaPetalCount + SkyPetalCount;

        static readonly int IdSkyParams = Shader.PropertyToID("_SkyParams");
        static readonly int IdSlashParams = Shader.PropertyToID("_SlashParams");
        static readonly int IdRootDir = Shader.PropertyToID("_RootDir");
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
            public byte TintKind; // 0 = pearl white, 1 = soft sakura blush, 2 = mystic/crimson accent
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
        static AnimationClip voidIdleClip;
        static AnimationClip voidBtlstClip;
        static AnimationClip voidNobleMotClip;
        static Transform voidSwordBase;
        static Transform voidSwordEnd;
        static Transform voidChest;
        static Transform voidNeck;
        static Transform voidHead;
        static Transform voidLeftEye;
        static Transform voidRightEye;
        static SkinnedMeshRenderer[] voidShikiRenderers;
        static Transform[] voidBones;
        static Vector3[] voidPosePosA;
        static Quaternion[] voidPoseRotA;

        static RyougiBoundarySlashFx slashFx;

        static MeshRenderer petalRenderer;
        static Mesh petalMesh;
        static Material petalMat;
        static PetalSpec[] petalSpecs;
        static Vector3[] petalVerts;
        static Vector2[] petalUvs;
        static Color[] petalColors;

        static Light keyMoonLight;
        static Light rimAccentLight;
        static Light bladeChargeLight;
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
        static Vector4 ripple0 = new Vector4(0f, 0f, 10f, 0f);
        static Vector4 ripple1 = new Vector4(0f, 0f, 10f, 0f);
        static bool isActive;
        static bool reloadHooked;

        internal static bool IsActive => isActive;

        internal static Vector3 DefaultStageOrigin => new Vector3(
            MapNavGrid.VoidArenaCenter.X * WorldScale.MetersPerUnit,
            MapNavGrid.VoidArenaGroundHeight * WorldScale.MetersPerUnit,
            MapNavGrid.VoidArenaCenter.Y * WorldScale.MetersPerUnit);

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

        internal static void TriggerFloorRipple(Vector3 worldPos, float strength = 1.0f)
        {
            Vector3 origin = stageRoot != null ? stageRoot.transform.position : DefaultStageOrigin;
            var rip = new Vector4(worldPos.x - origin.x, worldPos.z - origin.z, 0f, Mathf.Clamp(strength, 0.25f, 2.2f));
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
                ripple0 = new Vector4(0f, -3.4f, 0f, 1.1f);
                ripple1 = new Vector4(0f, 2.6f, 0.15f, 0.9f);
                stageRoot.SetActive(true);
            }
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

            var cam = Camera.main;
            Vector3 camWorld = cam != null ? cam.transform.position : (origin + new Vector3(0f, 5.4f, -15.2f));
            UpdateStageVisuals(
                stage: combo.Stage,
                prepare01: combo.PrepareProgress01,
                strike01: combo.StrikeProgress01,
                return01: combo.ReturnProgress01,
                time: animTime,
                camWorldPos: camWorld,
                f0, f1, f2, f3,
                overrideAtmosphere: true);
        }

        /// <summary>
        /// Deterministic EditMode preview entry point for <c>VisualAuditArena</c> PNG verification:
        /// positions the entire Boundary of Emptiness stage at <paramref name="originWorld"/> and renders
        /// an exact beat of Void Shiki's preparation/strike with zero scene mutation.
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
            ripple0 = strike01 > 0.05f ? new Vector4(0f, 0f, strike01 * 1.4f, 1.5f) : new Vector4(f0.x, f0.y, 0.35f, 0.9f);
            ripple1 = new Vector4(f1.x, f1.y, 0.55f, 0.75f);
            UpdateStageVisuals(
                stage, prepare01, strike01, return01, simTime, camWorldPos,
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
            Vector3 camWorldPos,
            Vector4 f0, Vector4 f1, Vector4 f2, Vector4 f3,
            bool overrideAtmosphere)
        {
            Vector3 origin = stageRoot.transform.position;
            Vector3 camLocal = camWorldPos - origin;

            float entryAlpha = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0f, 0.14f, prepare01)
                : 1f;
            float exitAlpha = stage == RyougiShikiGStage.Returning
                ? 1f - Smooth01(0f, 1f, return01)
                : 1f;
            float realmAlpha = Mathf.Clamp01(entryAlpha * exitAlpha);
            float charge01 = Mathf.Clamp01(prepare01);

            // Climax slash timing envelopes — locked 1-to-1 to Void Shiki's actual 18.635 -> 18.78 s katana cleave!
            float slashSweep01 = stage >= RyougiShikiGStage.Striking
                ? Mathf.Clamp01(strike01 / 0.16f)
                : 0f;
            float slashIntensity = stage == RyougiShikiGStage.Striking
                ? Smooth01(0f, 0.035f, strike01) * (1f - Smooth01(0.18f, 0.56f, strike01))
                : 0f;
            float riftOpen01 = stage == RyougiShikiGStage.Striking
                ? Smooth01(0.015f, 0.14f, strike01) * (1f - Smooth01(0.80f, 1.0f, strike01) * 0.20f)
                : (stage == RyougiShikiGStage.Returning ? (1f - return01) * 0.78f : 0f);
            float skyFracture01 = stage == RyougiShikiGStage.Striking
                ? Smooth01(0.01f, 0.10f, strike01) * (1f - Smooth01(0.50f, 1.0f, strike01) * 0.55f)
                : 0f;
            // Blinding pure-white flash spikes right at strike01 = 0.038 (exact peak 36 m/s blade cleave through center!)
            float flashAmt = stage == RyougiShikiGStage.Striking
                ? Mathf.Exp(-Mathf.Pow((strike01 - 0.038f) / 0.036f, 2f)) * 0.78f
                : 0f;
            float telegraph01 = stage == RyougiShikiGStage.Preparing
                ? Smooth01(0.40f, 0.98f, charge01)
                : 0f;

            // 1. 4-Act Monumental Side-Profile -> Eye-Lock -> Blade Draw -> Cleave Choreography!
            //    Act I   (0.00..0.24): Side profile (yaw ~100 deg) emerging silently out of white mist, gazing along horizon
            //    Act II  (0.24..0.56): Side profile body, head turns smoothly toward arena -> Mystic Eyes ignite & lock onto players!
            //    Act III (0.56..1.00): Draws & raises katana (btlst_01 -> noble_mot 18.30..18.635), keeping eyes fixed until apex whip-up
            //    Act IV  (Striking):   Exact 1-to-1 36 m/s diagonal cleave (18.635..18.78) + serene aftermath (18.78..20.18)
            Vector3 bladeBaseLocal = new Vector3(0.5f, 16.5f, VoidShikiNorthZ - 1.5f);
            Vector3 bladeEndLocal = new Vector3(5.5f, 22.0f, VoidShikiNorthZ - 2.0f);
            Vector3 leftEyeLocal = new Vector3(-0.7f, VoidShikiTargetHeadY, VoidShikiNorthZ - 1.0f);
            Vector3 rightEyeLocal = new Vector3(0.7f, VoidShikiTargetHeadY, VoidShikiNorthZ - 1.0f);
            Vector3 headLocal = new Vector3(0f, VoidShikiTargetHeadY, VoidShikiNorthZ);
            bool hasBlade = false;
            bool hasEyes = false;
            float eyeGleam01 = 0f;
            float eyeFlareStretch01 = 0f;

            if (voidShikiGo != null)
            {
                float riseU = stage == RyougiShikiGStage.Preparing
                    ? Smooth01(0f, 0.18f, prepare01)
                    : 1f;
                float pullBackU = stage == RyougiShikiGStage.Preparing
                    ? Smooth01(0.56f, 0.96f, prepare01)
                    : 1f;
                float curScale = Mathf.Lerp(VoidShikiPortraitScale, VoidShikiStrikeScale, pullBackU);

                // Side-profile yaw progression:
                // Act I (0.00..0.24): 98 -> 104 deg (pure regal side-profile!)
                // Act II (0.24..0.56): 104 -> 114 deg (body stays sideways while head turns to lock eyes on the players!)
                // Act IIIa (0.56..0.78): 114 -> 136 deg (sweeping sleeve & lifting katana horizontally while still side-angled)
                // Act IIIb (0.78..0.90): 136 -> 180 deg (gliding into noble_mot 18.30..18.46, whose torso naturally sits 85 deg sideways!)
                float yawDeg;
                if (stage == RyougiShikiGStage.Preparing)
                {
                    if (prepare01 < 0.24f)
                        yawDeg = Mathf.Lerp(98f, 104f, Smooth01(0f, 0.24f, prepare01));
                    else if (prepare01 < 0.56f)
                        yawDeg = Mathf.Lerp(104f, 114f, Smooth01(0.24f, 0.56f, prepare01));
                    else if (prepare01 < 0.78f)
                        yawDeg = Mathf.Lerp(114f, 136f, Smooth01(0.56f, 0.78f, prepare01));
                    else if (prepare01 < 0.90f)
                        yawDeg = Mathf.Lerp(136f, 180f, Smooth01(0.78f, 0.90f, prepare01));
                    else
                        yawDeg = 180f;
                }
                else
                {
                    yawDeg = 180f;
                }

                // Sample pose first at tentative Y, then lock head precisely to the horizon sweet spot so eyes & raised katana NEVER clip top edge!
                float targetHeadY = Mathf.Lerp(VoidShikiTargetHeadY, -0.15f, pullBackU)
                    - (1f - riseU) * 4.2f
                    - (stage == RyougiShikiGStage.Returning ? Smooth01(0f, 1f, return01) * 4.0f : 0f)
                    + Mathf.Sin(time * 0.72f) * 0.14f;

                voidShikiGo.transform.localPosition = new Vector3(0f, targetHeadY - 1.50f * curScale, VoidShikiNorthZ);
                voidShikiGo.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
                voidShikiGo.transform.localScale = Vector3.one * curScale;

                SampleVoidShikiPose(stage, charge01, strike01, return01);

                // Act II & IIIa procedural gaze turn: while body remains sideways (yaw 104..136), smoothly rotate neck + head
                // around world-Up toward the camera with a subtle level-chin lift so BOTH glowing Mystic Eyes stay 100% clear of her bangs!
                float gazeTurnWeight = stage == RyougiShikiGStage.Preparing
                    ? Smooth01(0.22f, 0.36f, prepare01) * (1f - Smooth01(0.76f, 0.89f, prepare01))
                    : 0f;
                if (gazeTurnWeight > 0.002f && voidHead != null)
                {
                    float desiredTurnDeg = Mathf.Clamp(180f - yawDeg, 0f, 78f) * 0.90f * gazeTurnWeight;
                    // Lift chin gently in Act II (while in idle side-profile) so her bangs clear BOTH glowing Mystic Eyes completely!
                    float act2LiftMask = 1f - Smooth01(0.56f, 0.68f, prepare01);
                    float chinLiftDeg = (4.0f + 7.5f * act2LiftMask) * gazeTurnWeight;
                    if (voidNeck != null)
                    {
                        voidNeck.rotation = Quaternion.AngleAxis(desiredTurnDeg * 0.36f, Vector3.up) * voidNeck.rotation;
                        voidNeck.rotation = Quaternion.AngleAxis(chinLiftDeg * 0.35f, Vector3.right) * voidNeck.rotation;
                    }
                    voidHead.rotation = Quaternion.AngleAxis(desiredTurnDeg * 0.64f, Vector3.up) * voidHead.rotation;
                    voidHead.rotation = Quaternion.AngleAxis(chinLiftDeg * 0.65f, Vector3.right) * voidHead.rotation;
                }

                // Exact head-height stabilization (eliminates any bob/sink across clip blends!)
                if (voidHead != null)
                {
                    float curHeadLocalY = voidHead.position.y - origin.y;
                    float deltaY = targetHeadY - curHeadLocalY;
                    var lp = voidShikiGo.transform.localPosition;
                    voidShikiGo.transform.localPosition = new Vector3(lp.x, lp.y + deltaY, lp.z);
                    headLocal = voidHead.position - origin;
                }

                if (voidSwordBase != null && voidSwordEnd != null)
                {
                    bladeBaseLocal = voidSwordBase.position - origin;
                    bladeEndLocal = voidSwordEnd.position - origin;
                    hasBlade = true;
                }
                if (voidLeftEye != null && voidRightEye != null)
                {
                    leftEyeLocal = voidLeftEye.position - origin;
                    rightEyeLocal = voidRightEye.position - origin;
                    hasEyes = true;
                }

                // Mystic Eyes (Chokushi no Magan) gleam & anamorphic razor flare curve:
                // - Ignites sharply right when her gaze locks onto the arena in Act II (prepare01 = 0.32..0.52)
                // - Glows cold & steady through Act III blade draw (0.52..0.88)
                // - Flares razor-wide in the final breath & instant of severance (0.88..1.00 -> strike01 0.00..0.12), then extinguishes
                if (stage == RyougiShikiGStage.Preparing)
                {
                    float baseGlow = Smooth01(0.29f, 0.38f, prepare01);
                    float lockSpike = Mathf.Exp(-Mathf.Pow((prepare01 - 0.38f) / 0.065f, 2f));
                    float finalSpike = Smooth01(0.86f, 0.99f, prepare01);
                    eyeGleam01 = Mathf.Clamp01(baseGlow * 0.72f + lockSpike * 0.45f + finalSpike * 0.35f);
                    eyeFlareStretch01 = Mathf.Clamp01(lockSpike * 0.85f + finalSpike * 0.95f);
                }
                else if (stage == RyougiShikiGStage.Striking)
                {
                    float cutFlash = 1f - Smooth01(0.02f, 0.18f, strike01);
                    eyeGleam01 = cutFlash * 1.05f;
                    eyeFlareStretch01 = cutFlash * 1.0f;
                }
            }

            // 2. Update Sky Dome (anchored to camera position so minimal eclipse veil centers directly behind her head & eyes!)
            if (skyRenderer != null)
                skyRenderer.transform.position = camWorldPos;
            if (skyMat != null)
            {
                Vector3 rootTargetWorld = origin + new Vector3(headLocal.x, headLocal.y + 0.15f, VoidShikiNorthZ + 2f);
                Vector3 rootDir = (rootTargetWorld - camWorldPos).normalized;
                skyMat.SetVector(IdSkyParams, new Vector4(time, charge01, realmAlpha, flashAmt));
                skyMat.SetVector(IdSlashParams, new Vector4(slashIntensity, slashSweep01, riftOpen01, skyFracture01));
                skyMat.SetVector(IdRootDir, new Vector4(rootDir.x, rootDir.y, rootDir.z, 0.30f));
            }

            // 3. Update Pale Alabaster Mirror-Water Floor
            if (floorMat != null)
            {
                floorMat.SetVector(IdFloorParams, new Vector4(time, charge01, realmAlpha, MapNavGrid.VoidArenaWalkRadius * WorldScale.MetersPerUnit));
                floorMat.SetVector(IdSlashParams, new Vector4(telegraph01, slashIntensity, slashSweep01, riftOpen01));
                floorMat.SetVector(IdStageOrigin, new Vector4(origin.x, origin.y, origin.z, 0f));
                floorMat.SetVector(IdRootWorldPos, new Vector4(origin.x, origin.y + 1.5f, origin.z + VoidShikiNorthZ, 0f));
                floorMat.SetVector(IdFighter0, f0);
                floorMat.SetVector(IdFighter1, f1);
                floorMat.SetVector(IdFighter2, f2);
                floorMat.SetVector(IdFighter3, f3);
                floorMat.SetVector(IdRipple0, ripple0);
                floorMat.SetVector(IdRipple1, ripple1);
            }

            // 4. Update Threshold Mist, Katana Sheath, Fate Threads, Calligraphic Cleave & Live Mystic Eye Gleam
            slashFx?.SetVisible(realmAlpha > 0.01f);
            slashFx?.Update(
                time, charge01, strike01, return01, realmAlpha,
                bladeBaseLocal, bladeEndLocal, hasBlade,
                leftEyeLocal, rightEyeLocal, eyeGleam01, eyeFlareStretch01, hasEyes,
                camLocal);

            // 5. Update Drifting 3D Sakura Petals
            UpdatePetals(time, charge01, strike01, realmAlpha, camLocal);

            // 6. Update Isolated Nocturnal Moonlight & Rim Lighting Rig
            UpdateLightingRig(charge01, strike01, flashAmt, realmAlpha, bladeEndLocal, overrideAtmosphere);
        }

        static void SampleVoidShikiPose(RyougiShikiGStage stage, float prepare01, float strike01, float return01)
        {
            if (voidShikiGo == null || voidNobleMotClip == null) return;
            var idleClip = voidIdleClip ?? voidNobleMotClip;
            var drawClip = voidBtlstClip ?? voidNobleMotClip;
            float maxMot = Mathf.Max(0.01f, voidNobleMotClip.length - 0.01f);

            if (stage == RyougiShikiGStage.Preparing)
            {
                // 4-Act Continuous Side-Profile Staging (zero jump cuts — bone-slerp across clip boundaries!):
                // Act I & II  (0.00..0.56): proud upright side-profile stillness (idle looped softly) while neck/head turn locks her eyes onto us!
                // Act IIIa    (0.56..0.64): smooth bone-slerp from upright idle into btlst_01 blade draw (0.20..0.90 s)
                // Act IIIb    (0.64..0.78): draws sleeve aside & lifts gleaming katana horizontally overhead (btlst_01 0.90..2.65 s)
                // Act IIIc    (0.78..0.90): smooth bone-slerp from btlst_01(2.65) into noble_mot iconic over-the-shoulder wind-up (18.30..18.46 s)
                // Act IIId    (0.90..0.965): dead-still final breath before the end (noble_mot 18.46..18.55 s)
                // Act IIIe    (0.965..1.00): rapid anticipation whip-up to high upper-right apex right at GBoundaryStrike (noble_mot 18.55..18.635 s)
                if (prepare01 < 0.56f)
                {
                    float tIdle = Mathf.Repeat(prepare01 * 3.2f, Mathf.Max(0.1f, idleClip.length - 0.02f));
                    idleClip.SampleAnimation(voidShikiGo, tIdle);
                }
                else if (prepare01 < 0.64f)
                {
                    float u = (prepare01 - 0.56f) / 0.08f;
                    float w = Mathf.SmoothStep(0f, 1f, u);
                    float tA = Mathf.Repeat(0.56f * 3.2f, Mathf.Max(0.1f, idleClip.length - 0.02f));
                    float tB = Mathf.Lerp(0.20f, 0.90f, u);
                    SampleBlendedClipPoses(idleClip, tA, drawClip, tB, w);
                }
                else if (prepare01 < 0.78f)
                {
                    float tDraw = Mathf.Lerp(0.90f, 2.65f, (prepare01 - 0.64f) / 0.14f);
                    drawClip.SampleAnimation(voidShikiGo, Mathf.Clamp(tDraw, 0f, drawClip.length - 0.01f));
                }
                else if (prepare01 < 0.90f)
                {
                    float u = (prepare01 - 0.78f) / 0.12f;
                    float w = Mathf.SmoothStep(0f, 1f, u);
                    float tA = Mathf.Lerp(2.65f, 2.85f, u);
                    float tB = Mathf.Lerp(18.30f, 18.46f, u);
                    SampleBlendedClipPoses(drawClip, tA, voidNobleMotClip, tB, w);
                }
                else if (prepare01 < 0.965f)
                {
                    voidNobleMotClip.SampleAnimation(voidShikiGo, Mathf.Lerp(18.46f, 18.55f, (prepare01 - 0.90f) / 0.065f));
                }
                else
                {
                    voidNobleMotClip.SampleAnimation(voidShikiGo, Mathf.Lerp(18.55f, 18.635f, (prepare01 - 0.965f) / 0.035f));
                }
                return;
            }

            float clipTime;
            if (stage == RyougiShikiGStage.Striking)
            {
                // 0.00..0.085 (0.17 s): THE ACTUAL 36 m/s UPPER-RIGHT -> LOWER-LEFT KATANA CLEAVE (18.635 -> 18.78 s)
                // 0.085..1.00 (1.83 s): serene aftermath facing the arena, blade lowered, sleeves settling quietly (18.78 -> 20.18 s)
                if (strike01 < 0.085f)
                    clipTime = Mathf.Lerp(18.635f, 18.78f, strike01 / 0.085f);
                else
                    clipTime = Mathf.Lerp(18.78f, 20.18f, (strike01 - 0.085f) / 0.915f);
            }
            else
            {
                clipTime = Mathf.Lerp(20.18f, maxMot, return01);
            }

            voidNobleMotClip.SampleAnimation(voidShikiGo, Mathf.Clamp(clipTime, 0f, maxMot));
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

        static void UpdatePetals(float time, float charge01, float strike01, float realmAlpha, Vector3 camLocal)
        {
            if (petalMesh == null || petalSpecs == null) return;
            float surge = strike01 > 0.01f ? Mathf.Exp(-strike01 * 2.2f) * 2.2f : 0f;
            // Slow, weightless meditative Nirvana drift
            float timeFlow = time * (0.58f + charge01 * 0.18f) + surge * 0.65f;
            int v = 0;

            for (int i = 0; i < TotalPetalCount; i++)
            {
                ref readonly var sp = ref petalSpecs[i];
                float pX, pY, pZ;
                if (!sp.IsSky)
                {
                    // Gentle floating lotus/sakura petals drifting serenely above the temple mirror sanctuary
                    float spanX = 40f;
                    float spanY = 8.5f;
                    float spanZ = 38f;
                    pX = Mathf.Repeat(sp.BaseLocal.x + timeFlow * sp.DriftSpeed * 1.15f + spanX * 0.5f, spanX) - spanX * 0.5f;
                    pY = Mathf.Repeat(sp.BaseLocal.y - timeFlow * sp.FallSpeed * 0.72f + spanY, spanY) + 0.18f;
                    pZ = Mathf.Repeat(sp.BaseLocal.z - timeFlow * sp.DriftSpeed * 0.45f + spanZ * 0.5f, spanZ) - spanZ * 0.5f + 2.0f;
                    pX += Mathf.Sin(time * 0.85f + sp.Phase) * sp.SwayAmp;
                }
                else
                {
                    // Ethereal golden-ivory lotus petals rising weightlessly around monumental Void Shiki & her Kōhai mandala
                    float spanX = 56f;
                    float spanY = 22f;
                    pX = Mathf.Repeat(sp.BaseLocal.x + timeFlow * sp.DriftSpeed * 1.6f + spanX * 0.5f, spanX) - spanX * 0.5f;
                    pY = Mathf.Repeat(sp.BaseLocal.y + timeFlow * sp.FallSpeed * 0.55f + spanY, spanY) - 10.5f;
                    pZ = sp.BaseLocal.z + Mathf.Cos(time * 0.5f + sp.Phase) * 2.2f;
                    pX += Mathf.Sin(time * 0.65f + sp.Phase) * sp.SwayAmp * 1.5f;
                }

                if (surge > 0.02f)
                {
                    float signX = pX >= 0f ? 1f : -1f;
                    pX += signX * surge * (sp.IsSky ? 2.6f : 1.1f);
                    pY += surge * (sp.IsSky ? 0.9f : 0.35f);
                }

                Vector3 center = new Vector3(pX, pY, pZ);
                Vector3 camVec = camLocal - center;
                float camDist = camVec.magnitude;
                float nearCamFade = Smooth01(7.5f, 13.5f, camDist);
                Vector3 toCam = camDist > 1e-4f ? (camVec / camDist) : Vector3.back;
                Vector3 right = Vector3.Cross(Vector3.up, toCam);
                if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                else right.Normalize();
                Vector3 up = Vector3.Cross(toCam, right);

                float spinA = time * sp.TumbleFreq * 0.65f + sp.Phase;
                float tilt = Mathf.Cos(spinA * 0.70f);
                float ca = Mathf.Cos(spinA);
                float sa = Mathf.Sin(spinA);
                Vector3 rAxis = (right * ca + up * sa) * (sp.Size * 0.42f);
                Vector3 uAxis = (-right * sa + up * ca) * (sp.Size * (0.44f + 0.50f * Mathf.Abs(tilt)));

                petalVerts[v] = center - rAxis - uAxis;
                petalVerts[v + 1] = center + rAxis - uAxis;
                petalVerts[v + 2] = center + rAxis + uAxis;
                petalVerts[v + 3] = center - rAxis + uAxis;

                Color c;
                if (sp.TintKind == 0)
                    c = new Color(1.00f, 1.00f, 1.00f, 0.88f); // pure snow-white falling sakura petal
                else if (sp.TintKind == 1)
                    c = new Color(0.76f, 0.80f, 0.86f, 0.74f); // pale silver-ash fleck readable against white mist
                else
                    c = strike01 > 0.01f
                        ? new Color(0.84f, 0.10f, 0.15f, 0.90f) // stark crimson petal on climax severance
                        : Color.Lerp(new Color(0.26f, 0.29f, 0.36f, 0.72f), new Color(0.84f, 0.14f, 0.18f, 0.84f), charge01 * charge01 * 0.65f);
                c.a *= realmAlpha * nearCamFade;

                petalColors[v] = c;
                petalColors[v + 1] = c;
                petalColors[v + 2] = c;
                petalColors[v + 3] = c;
                v += 4;
            }

            petalMesh.vertices = petalVerts;
            petalMesh.colors = petalColors;
            petalMesh.RecalculateBounds();
        }

        static void UpdateLightingRig(float charge01, float strike01, float flashAmt, float realmAlpha, Vector3 bladeEndLocal, bool overrideAtmosphere)
        {
            if (keyMoonLight != null)
            {
                // Calibrated porcelain key: preserves Void Shiki's floral kimono folds & red collar without highlight clipping!
                keyMoonLight.color = Color.Lerp(new Color(0.96f, 0.97f, 1.00f), new Color(1.00f, 1.00f, 1.00f), charge01 * 0.35f + flashAmt * 0.55f);
                keyMoonLight.intensity = (1.02f + charge01 * 0.12f + flashAmt * 0.50f) * Mathf.Max(0.25f, realmAlpha);
            }
            if (rimAccentLight != null)
            {
                // Crisp silver-white rim separating Void Shiki's dark hair & floral kimono against the pale silver-ash veil
                rimAccentLight.color = Color.Lerp(new Color(0.86f, 0.91f, 0.98f), new Color(1.00f, 0.98f, 0.98f), charge01 * 0.55f);
                rimAccentLight.intensity = (0.65f + charge01 * 0.25f + flashAmt * 0.45f) * Mathf.Max(0.20f, realmAlpha);
            }
            if (bladeChargeLight != null)
            {
                bladeChargeLight.transform.localPosition = bladeEndLocal + new Vector3(0f, 0f, -3.0f);
                bladeChargeLight.color = Color.Lerp(new Color(0.92f, 0.96f, 1.00f), new Color(1.00f, 0.30f, 0.34f), Smooth01(0.65f, 1.0f, charge01) * 0.50f);
                bladeChargeLight.intensity = (1.0f + charge01 * 3.0f + flashAmt * 6.0f) * realmAlpha;
            }
            if (arenaFillLight != null)
            {
                arenaFillLight.color = new Color(0.84f, 0.88f, 0.94f);
                arenaFillLight.intensity = 0.36f * Mathf.Max(0.25f, realmAlpha);
            }

            if (overrideAtmosphere && atmosphereApplied)
            {
                RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.52f, 0.56f, 0.62f), new Color(0.58f, 0.62f, 0.68f), charge01 * 0.40f);
                RenderSettings.ambientEquatorColor = new Color(0.44f, 0.48f, 0.54f);
                RenderSettings.ambientGroundColor = new Color(0.34f, 0.38f, 0.44f);
            }
        }

        static void EnsureBuilt(Vector3 origin, GameObject voidPrefab)
        {
            HookReload();

            if (stageRoot == null)
            {
                stageRoot = new GameObject("RyougiBoundaryArena") { hideFlags = HideFlags.DontSave };
                stageRoot.transform.position = origin;

                // 1. Sky Dome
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

                // 2. Reflective Mirror-Water Floor
                var floorShader = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundaryFloor", "Fbt/RyougiBoundaryFloor");
                if (floorShader != null)
                {
                    floorMat = new Material(floorShader) { name = "RyougiBoundaryFloorMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent - 20 };
                    floorMesh = BuildFloorQuadMesh("RyougiBoundaryFloorMesh", FloorSizeM);
                    var floorGo = new GameObject("BoundaryMirrorFloor") { hideFlags = HideFlags.DontSave };
                    floorGo.transform.SetParent(stageRoot.transform, false);
                    floorGo.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                    floorGo.AddComponent<MeshFilter>().sharedMesh = floorMesh;
                    floorRenderer = floorGo.AddComponent<MeshRenderer>();
                    floorRenderer.sharedMaterial = floorMat;
                    floorRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    floorRenderer.receiveShadows = false;
                }

                // 3. Slash / Mist / Halo / Blade Charge FX
                slashFx = new RyougiBoundarySlashFx(stageRoot.transform);

                // 4. Batched Sakura Petals
                BuildPetalBatch(stageRoot.transform);

                // 5. Serene Buddhist Temple-Light & Rim Rig
                keyMoonLight = CreateDirLight(stageRoot.transform, "BoundaryKeyMoonLight", Quaternion.Euler(34f, 18f, 0f), new Color(1.00f, 0.94f, 0.84f), 1.58f);
                rimAccentLight = CreateDirLight(stageRoot.transform, "BoundaryRimAccentLight", Quaternion.Euler(22f, -155f, 0f), new Color(0.68f, 0.96f, 0.90f), 0.95f);
                arenaFillLight = CreateDirLight(stageRoot.transform, "BoundaryArenaFillLight", Quaternion.Euler(68f, -28f, 0f), new Color(0.76f, 0.80f, 0.92f), 0.65f);

                var ptGo = new GameObject("BoundaryBladeChargeLight") { hideFlags = HideFlags.DontSave };
                ptGo.transform.SetParent(stageRoot.transform, false);
                bladeChargeLight = ptGo.AddComponent<Light>();
                bladeChargeLight.type = LightType.Point;
                bladeChargeLight.range = 42f;
                bladeChargeLight.intensity = 3.0f;
                bladeChargeLight.shadows = LightShadows.None;
                bladeChargeLight.color = new Color(0.28f, 0.96f, 0.94f);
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
                voidShikiGo.name = "MonumentalVoidShiki";
                voidShikiGo.hideFlags = HideFlags.DontSave;
                voidShikiGo.transform.localPosition = new Vector3(0f, -26.5f, VoidShikiNorthZ);
                voidShikiGo.transform.localRotation = Quaternion.Euler(0f, 100f, 0f);
                voidShikiGo.transform.localScale = Vector3.one * VoidShikiPortraitScale;
                voidShikiAnim = voidShikiGo.GetComponent<Animation>();
                voidIdleClip = voidShikiAnim != null ? (voidShikiAnim.GetClip("idle") ?? voidShikiAnim.GetClip("snt")) : null;
                voidBtlstClip = voidShikiAnim != null ? voidShikiAnim.GetClip("btlst_01") : null;
                voidNobleMotClip = voidShikiAnim != null ? voidShikiAnim.GetClip("noble_mot") : null;
                if (voidShikiAnim != null) voidShikiAnim.enabled = false;
                voidShikiRenderers = voidShikiGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < voidShikiRenderers.Length; i++)
                {
                    voidShikiRenderers[i].updateWhenOffscreen = true;
                    voidShikiRenderers[i].forceMatrixRecalculationPerRender = true;
                    voidShikiRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    voidShikiRenderers[i].receiveShadows = false;
                }
                voidSwordBase = FindDeepChild(voidShikiGo.transform, "attach_sword_base")
                    ?? FindDeepChild(voidShikiGo.transform, "katana_r");
                voidSwordEnd = FindDeepChild(voidShikiGo.transform, "attach_sword_end");
                voidChest = FindDeepChild(voidShikiGo.transform, "attach_hitloc")
                    ?? FindDeepChild(voidShikiGo.transform, "chest");
                voidNeck = FindDeepChild(voidShikiGo.transform, "neck");
                voidHead = FindDeepChild(voidShikiGo.transform, "head");
                voidLeftEye = FindDeepChild(voidShikiGo.transform, "left_eye")
                    ?? FindDeepChild(voidShikiGo.transform, "eye_l");
                voidRightEye = FindDeepChild(voidShikiGo.transform, "right_eye")
                    ?? FindDeepChild(voidShikiGo.transform, "eye_r");

                // Cache child bone transforms (excluding root transform) for zero-GC pose slerp blending across noble_mot cuts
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

        static void BuildPetalBatch(Transform parent)
        {
            var sh = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundaryPetal", "Fbt/RyougiBoundaryPetal");
            if (sh == null) return;
            petalMat = new Material(sh) { name = "RyougiBoundaryPetalMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent + 25 };

            petalSpecs = new PetalSpec[TotalPetalCount];
            petalVerts = new Vector3[TotalPetalCount * 4];
            petalUvs = new Vector2[TotalPetalCount * 4];
            petalColors = new Color[TotalPetalCount * 4];
            int[] tris = new int[TotalPetalCount * 6];

            var rng = new System.Random(19980814); // Kara no Kyoukai release year seed
            for (int i = 0; i < TotalPetalCount; i++)
            {
                bool isSky = i >= ArenaPetalCount;
                petalSpecs[i] = new PetalSpec
                {
                    BaseLocal = isSky
                        ? new Vector3(((float)rng.NextDouble() - 0.5f) * 56f, (float)rng.NextDouble() * 22f, 26f + (float)rng.NextDouble() * 24f)
                        : new Vector3(((float)rng.NextDouble() - 0.5f) * 40f, (float)rng.NextDouble() * 8.5f, ((float)rng.NextDouble() - 0.5f) * 38f),
                    Size = isSky ? (0.28f + (float)rng.NextDouble() * 0.30f) : (0.11f + (float)rng.NextDouble() * 0.10f),
                    DriftSpeed = 0.85f + (float)rng.NextDouble() * 1.25f,
                    FallSpeed = 0.45f + (float)rng.NextDouble() * 0.72f,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    TumbleFreq = 1.4f + (float)rng.NextDouble() * 2.4f,
                    SwayAmp = 0.45f + (float)rng.NextDouble() * 0.95f,
                    IsSky = isSky,
                    TintKind = (byte)(i % 5 == 0 ? 2 : (i % 3 == 0 ? 1 : 0)),
                };

                int v = i * 4;
                petalUvs[v] = new Vector2(0f, 0f);
                petalUvs[v + 1] = new Vector2(1f, 0f);
                petalUvs[v + 2] = new Vector2(1f, 1f);
                petalUvs[v + 3] = new Vector2(0f, 1f);
                int t = i * 6;
                tris[t] = v;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v;
                tris[t + 4] = v + 3;
                tris[t + 5] = v + 2;
            }

            petalMesh = new Mesh { name = "RyougiBoundaryPetalsMesh", hideFlags = HideFlags.HideAndDontSave };
            petalMesh.MarkDynamic();
            petalMesh.vertices = petalVerts;
            petalMesh.uv = petalUvs;
            petalMesh.colors = petalColors;
            petalMesh.triangles = tris;

            var go = new GameObject("BoundarySakuraPetals") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = petalMesh;
            petalRenderer = go.AddComponent<MeshRenderer>();
            petalRenderer.sharedMaterial = petalMat;
            petalRenderer.shadowCastingMode = ShadowCastingMode.Off;
            petalRenderer.receiveShadows = false;
            petalRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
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
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.56f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.48f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.38f, 0.44f);
            RenderSettings.reflectionIntensity = 0.30f;
            RenderSettings.fog = false;

            var cam = Application.isPlaying ? HudChrome.MainCamera : Camera.main;
            if (cam != null)
            {
                savedCamValid = true;
                savedCamClear = cam.clearFlags;
                savedCamBg = cam.backgroundColor;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.90f, 0.92f, 0.95f, 1f);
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
            if (atmosphereApplied)
                RestoreAtmosphere();
            if (stageRoot != null && stageRoot.activeSelf)
                stageRoot.SetActive(false);
            isActive = false;
        }

        internal static void Dispose()
        {
            HideAll();
            slashFx?.Dispose();
            slashFx = null;
            ViewRuntimeUtils.DestroySafe(ref skyMat);
            ViewRuntimeUtils.DestroySafe(ref skyMesh);
            ViewRuntimeUtils.DestroySafe(ref floorMat);
            ViewRuntimeUtils.DestroySafe(ref floorMesh);
            ViewRuntimeUtils.DestroySafe(ref petalMat);
            ViewRuntimeUtils.DestroySafe(ref petalMesh);
            if (stageRoot != null)
            {
                var go = stageRoot;
                ViewRuntimeUtils.DestroySafe(ref go);
                stageRoot = null;
            }
            skyRenderer = null;
            floorRenderer = null;
            petalRenderer = null;
            voidShikiGo = null;
            voidShikiSourcePrefab = null;
            voidShikiAnim = null;
            voidIdleClip = null;
            voidBtlstClip = null;
            voidNobleMotClip = null;
            voidShikiRenderers = null;
            voidBones = null;
            voidPosePosA = null;
            voidPoseRotA = null;
            voidSwordBase = null;
            voidSwordEnd = null;
            voidChest = null;
            voidNeck = null;
            voidHead = null;
            voidLeftEye = null;
            voidRightEye = null;
            keyMoonLight = null;
            rimAccentLight = null;
            bladeChargeLight = null;
            arenaFillLight = null;
            petalSpecs = null;
            petalVerts = null;
            petalUvs = null;
            petalColors = null;
            isActive = false;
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
