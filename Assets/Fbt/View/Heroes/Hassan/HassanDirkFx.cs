using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Authentic 3D Hassan throwing dirk mesh extractor/renderer (isolated directly from <c>hassan_s01.fbx</c>'s
    /// <c>dirk_a</c> bone geometry with matte-black <c>hassan_dirk_t01.png</c> + <c>Fbt/HassanDirk</c>)
    /// plus sleek, airy non-overlapping slipstream trails (<c>Fbt/HassanDirkTrail</c>) and crisp hit sparks.
    /// </summary>
    internal static class HassanDirkFx
    {
        const string SpriteAtlas = "Valencina/valencina_sprites";
        const string DirkTexResource = "Vfx/Hassan/hassan_dirk_t01";
        const string DirkShaderResource = "Vfx/Hassan/HassanDirk";
        const string DirkShaderName = "Fbt/HassanDirk";
        const string TrailShaderResource = "Vfx/Hassan/HassanDirkTrail";
        const string TrailShaderName = "Fbt/HassanDirkTrail";

        // Canonical visibility-calibrated throwing dirk dimensions in meters (readable at 14-16.6 m Fuyuki camera):
        // preserves Hassan's exact sleek notched black dirk silhouette without turning chunky.
        const float TargetDirkLengthMeters = 1.12f;
        const float BroadsideWidthBoost = 1.34f;
        const float ThicknessBoost = 1.45f;

        // Trail strictly starts behind the dirk's pommel (-0.56 m = -TargetDirkLengthMeters * 0.5) so it NEVER overlaps the blade!
        const float TrailStartBehindCenter = 0.58f;
        const float NormalTrailLen = 2.60f;
        const float BoostTrailLen = 3.25f;
        const float NormalTrailWidth = 0.34f;
        const float BoostTrailWidth = 0.44f;

        static readonly int IdMainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int IdStreakTex = Shader.PropertyToID("_StreakTex");
        static readonly int IdBoosted = Shader.PropertyToID("_Boosted");
        static readonly int IdBoostTint = Shader.PropertyToID("_BoostTint");
        static readonly int IdBoostColor = Shader.PropertyToID("_BoostColor");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdTrailFrac = Shader.PropertyToID("_TrailFrac");
        static readonly int IdGhostColor = Shader.PropertyToID("_GhostColor");
        static readonly int IdGhostMode = Shader.PropertyToID("_GhostMode");

        // Impact & throw-glint spark palette (restrained steel / shadow-ink / venom / blood — zero purple!)
        static readonly Color SteelSpark  = Hdr(0xDCE6F2, 1.85f);
        static readonly Color ColdSilver  = Hdr(0x8896A8, 1.10f);
        static readonly Color DarkSlate   = Hdr(0x20242C, 0.85f);
        static readonly Color ShotgunCrimson = Hdr(0xE81E34, 2.05f);
        static readonly Color VenomBright = Hdr(0x4EE08A, 1.85f);
        static readonly Color VenomDeep   = Hdr(0x165A38, 1.05f);
        static readonly Color BloodFlash  = Hdr(0xE01830, 2.15f);
        static readonly Color BloodDeep   = Hdr(0x5A0614, 1.15f);

        static bool reloadHooked;
        static bool meshExtractionAttempted;
        static Mesh extractedDirkMesh;
        static Mesh fallbackDirkMesh;
        static Texture2D dirkTexture;
        static Material dirkMaterial;
        static Material trapStealthMaterial;
        static Material trapOccludedMaterial;
        static Material trailMaterial;
        static Mesh normalTrailMesh;
        static Mesh boostTrailMesh;
        static MaterialPropertyBlock mpb;

        static Color Hdr(int rgb, float brightness) => SkillFxLayer.Ramp.Hdr(rgb, brightness);

        // ── Lifecycle & Prewarm ─────────────────────────────────────────────

        public static void PrewarmAssets(GameObject hassanS01Prefab)
        {
            EnsureAssets(hassanS01Prefab);
            SkillFxLayer.PrewarmMaterials(SpriteAtlas);
        }

        public static void EnsureAssets(GameObject hassanS01Prefab = null)
        {
            HookReload();
            if (extractedDirkMesh == null && hassanS01Prefab != null && !meshExtractionAttempted)
            {
                meshExtractionAttempted = true;
                extractedDirkMesh = ExtractSingleDirkFromHassanPrefab(hassanS01Prefab, out Texture2D extractedTex);
                if (extractedTex != null)
                    dirkTexture = extractedTex;
            }

            if (dirkTexture == null)
                dirkTexture = Resources.Load<Texture2D>(DirkTexResource);

            if (dirkMaterial == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(DirkShaderResource, DirkShaderName, "Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    dirkMaterial = new Material(sh) { name = "HassanDirkMat", hideFlags = HideFlags.HideAndDontSave };
                    if (dirkMaterial.HasProperty(IdBoostTint))
                        dirkMaterial.SetColor(IdBoostTint, new Color(1.75f, 0.20f, 0.32f, 1f));
                    VfxPlayer.EnqueueMaterialWarmup(dirkMaterial);
                }
            }
            if (dirkMaterial != null && dirkTexture != null && dirkMaterial.HasProperty(IdMainTex))
                dirkMaterial.SetTexture(IdMainTex, dirkTexture);

            if (trapStealthMaterial == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(DirkShaderResource, DirkShaderName, "Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    trapStealthMaterial = CreateGhostDirkMaterial(sh, "HassanDirkTrapStealthMat", CompareFunction.LessEqual, queue: 3050);
                    VfxPlayer.EnqueueMaterialWarmup(trapStealthMaterial);
                }
            }

            if (trapOccludedMaterial == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(DirkShaderResource, DirkShaderName, "Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    trapOccludedMaterial = CreateGhostDirkMaterial(sh, "HassanDirkTrapOccludedMat", CompareFunction.Greater, queue: 3055, clipHilt: true);
                    VfxPlayer.EnqueueMaterialWarmup(trapOccludedMaterial);
                }
            }

            if (trailMaterial == null)
            {
                var sh = ViewRuntimeUtils.ResolveShader(TrailShaderResource, TrailShaderName);
                if (sh != null)
                {
                    trailMaterial = new Material(sh) { name = "HassanDirkTrailMat", hideFlags = HideFlags.HideAndDontSave };
                    var noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                    var streak = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                    if (noise != null && trailMaterial.HasProperty(IdNoiseTex)) trailMaterial.SetTexture(IdNoiseTex, noise);
                    if (streak != null && trailMaterial.HasProperty(IdStreakTex)) trailMaterial.SetTexture(IdStreakTex, streak);
                    if (trailMaterial.HasProperty(IdBoostColor))
                        trailMaterial.SetColor(IdBoostColor, new Color(2.25f, 0.22f, 0.36f, 1f));
                    VfxPlayer.EnqueueMaterialWarmup(trailMaterial);
                }
            }

            if (normalTrailMesh == null)
                normalTrailMesh = BuildSlipstreamStrip("HassanDirkTrailNormal", NormalTrailLen, NormalTrailWidth);
            if (boostTrailMesh == null)
                boostTrailMesh = BuildSlipstreamStrip("HassanDirkTrailBoost", BoostTrailLen, BoostTrailWidth);

            if (extractedDirkMesh == null && fallbackDirkMesh == null)
                fallbackDirkMesh = BuildFallbackDirkMesh();
        }

        static Mesh ActiveDirkMesh => extractedDirkMesh != null ? extractedDirkMesh : fallbackDirkMesh;

        internal static string DescribeLoadedMesh()
        {
            var m = ActiveDirkMesh;
            if (m == null) return "DirkMesh: null";
            var b = m.bounds;
            return $"DirkMesh='{m.name}' verts={m.vertexCount} tris={m.triangles.Length / 3} size=({b.size.x:F3}, {b.size.y:F3}, {b.size.z:F3}) mat='{dirkMaterial?.shader?.name}' trailMat='{trailMaterial?.shader?.name}' tex='{dirkTexture?.name}'";
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload -= DisposeSharedAssets;
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        public static void DisposeSharedAssets()
        {
            dirkTexture = null;
            meshExtractionAttempted = false;
            ViewRuntimeUtils.DestroySafe(ref extractedDirkMesh);
            ViewRuntimeUtils.DestroySafe(ref fallbackDirkMesh);
            ViewRuntimeUtils.DestroySafe(ref dirkMaterial);
            ViewRuntimeUtils.DestroySafe(ref trapStealthMaterial);
            ViewRuntimeUtils.DestroySafe(ref trapOccludedMaterial);
            ViewRuntimeUtils.DestroySafe(ref trailMaterial);
            ViewRuntimeUtils.DestroySafe(ref normalTrailMesh);
            ViewRuntimeUtils.DestroySafe(ref boostTrailMesh);
            mpb = null;
        }

        // ── 3D Dirk Projectile Drawing ──────────────────────────────────────

        /// <summary>
        /// Applies the 3D vertical diving arc, analytical pitch along the flight tangent, and outward
        /// crescent wing bank for elevated <see cref="HassanW"/> + <see cref="HassanQ"/> throws (wall perch fan
        /// and mid-leap volleys), leaving flat ground throws and parried dirks unchanged.
        /// </summary>
        public static void ApplyDirkTrajectory(ref Vector3 pos, ref Quaternion rot, Projectile p)
        {
            if (p == null || p.Parried
                || !HassanQ.TryDecodeAerialVariant(p.Variant, out bool isWallFan, out float launchHeightUnits, out float fanNorm))
                return;

            ApplyAerialDirkTrajectory(
                ref pos,
                ref rot,
                isWallFan,
                launchHeightUnits,
                fanNorm,
                p.Traveled * WorldScale.MetersPerUnit,
                p.Distance * WorldScale.MetersPerUnit);
        }

        public static void ApplyAerialDirkTrajectory(
            ref Vector3 pos,
            ref Quaternion rot,
            bool isWallFan,
            float launchHeightUnits,
            float fanNorm,
            float traveledMeters,
            float totalMeters)
        {
            float safeTotal = Mathf.Max(2.5f, totalMeters);
            float u = Mathf.Clamp01(Mathf.Max(0f, traveledMeters) / safeTotal);
            float absFan = Mathf.Abs(fanNorm);
            float fanSq = absFan * absFan;

            // Wall perch sits at ~2.40 m (throwing hand ~3.25 m => +2.10 m above base 1.15 m);
            // mid-leap starts from Hassan's live airborne height above ground.
            float baseExtra = isWallFan
                ? (launchHeightUnits * WorldScale.MetersPerUnit * 0.88f) + Mathf.Lerp(0.14f, -0.06f, fanSq)
                : (launchHeightUnits * WorldScale.MetersPerUnit * 0.92f);

            // Volumetric 3D crescent dive: outer blades slice lower and sharper while center blades loft
            // into a graceful waterfall arc before flaring smoothly into combat chest height (1.15 m).
            float descWindow = isWallFan
                ? Mathf.Lerp(0.84f, 0.56f, fanSq)
                : Mathf.Lerp(0.76f, 0.58f, fanSq);

            float archAmp = isWallFan
                ? Mathf.Lerp(0.55f, -0.18f, fanSq)
                : Mathf.Lerp(0.30f, -0.10f, fanSq);

            float extraY;
            float dhDm;
            if (u < descWindow)
            {
                float t = u / descWindow;
                float omt = 1f - t;
                float decay = omt * omt * (1f + 2f * t);
                float arch = Mathf.Sin(t * Mathf.PI) * archAmp;
                extraY = Mathf.Max(-0.10f, baseExtra * decay + arch);

                float dDecayDt = -6f * t * omt;
                float dArchDt = Mathf.PI * Mathf.Cos(t * Mathf.PI) * archAmp;
                dhDm = (baseExtra * dDecayDt + dArchDt) / (safeTotal * descWindow);
            }
            else
            {
                extraY = 0f;
                dhDm = 0f;
            }

            // Unity local +X pitches +Z forward downward; bank outer blades outward across the fan.
            float pitchDeg = Mathf.Clamp(Mathf.Atan2(-dhDm, 1f) * Mathf.Rad2Deg, -20f, 38f);
            float bankDeg = -fanNorm * (isWallFan ? 18f : 12f) * (1f - 0.55f * u);

            pos.y += extraY;
            rot = rot * Quaternion.Euler(pitchDeg, 0f, bankDeg);
        }

        public static void DrawDirkProjectile(Vector3 pos, Quaternion rot, Projectile p, Camera cam = null)
        {
            ApplyDirkTrajectory(ref pos, ref rot, p);
            bool boosted = p != null && HassanQ.IsShotgunVariant(p.Variant);
            float elapsed = p != null ? p.Elapsed : 0f;
            DrawDirkProjectile(pos, rot, elapsed, boosted, cam);
        }

        public static void DrawDirkProjectile(Vector3 pos, Quaternion rot, float elapsed, bool vortexBoosted, Camera cam = null)
        {
            EnsureAssets();
            var mesh = ActiveDirkMesh;
            if (mesh == null || dirkMaterial == null) return;

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetFloat(IdBoosted, vortexBoosted ? 1f : 0f);
            mpb.SetFloat(IdPhase, elapsed * 3.2f);

            // Subtle aerodynamic flight bank (broad flat notched face stays angled toward top-down camera!)
            float bank = Mathf.Sin(elapsed * 22f) * 5f;
            var bladeRot = rot * Quaternion.Euler(0f, 0f, bank);
            float scale = vortexBoosted ? 1.10f : 1.0f;

            Graphics.DrawMesh(
                mesh,
                Matrix4x4.TRS(pos, bladeRot, Vector3.one * scale),
                dirkMaterial,
                0, cam, 0, mpb,
                ShadowCastingMode.Off,
                receiveShadows: false);
        }

        static Material CreateGhostDirkMaterial(Shader sh, string name, CompareFunction zTest, int queue, bool clipHilt = false)
        {
            var mat = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty(IdGhostMode)) mat.SetFloat(IdGhostMode, 1f);
            if (mat.HasProperty("_ClipHilt")) mat.SetFloat("_ClipHilt", clipHilt ? 0.5f : -1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", (float)zTest);
            // Ghost traps discard the ink outline in FragOutline anyway; disable the 2nd pass outright to save draw calls.
            mat.SetShaderPassEnabled("SRPDefaultUnlit", false);
            mat.renderQueue = queue;
            return mat;
        }

        /// <summary>
        /// Renders a 3-dirk trap cluster embedded into a wall, building facade, or tree trunk:
        /// solid matte-black steel during the initial 5 s reveal window, shifting to a crisp translucent spectral
        /// silhouette once normal invisibility engages, plus an ally-only X-ray pass when occluded behind tall north walls.
        /// </summary>
        public static void DrawTrapDirkCluster(
            Vector3 surfaceWorldPos,
            Vector3 outwardNormal,
            bool stealthed,
            float revealFraction,
            float clock,
            bool friendlyViewer,
            Camera cam = null)
        {
            EnsureAssets();
            var mesh = ActiveDirkMesh;
            Material mat = stealthed ? (trapStealthMaterial != null ? trapStealthMaterial : dirkMaterial) : dirkMaterial;
            if (mesh == null || mat == null) return;

            Vector3 fwd = outwardNormal.sqrMagnitude > 1e-4f ? outwardNormal.normalized : Vector3.forward;
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);
            float pulse = 0.5f + 0.5f * Mathf.Sin(clock * 3.1f);

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            if (stealthed && mat == trapStealthMaterial)
            {
                Color tint = friendlyViewer
                    ? Color.Lerp(new Color(0.26f, 0.92f, 0.74f, 0.58f), new Color(0.52f, 1.00f, 0.86f, 0.76f), pulse)
                    : Color.Lerp(new Color(0.92f, 0.28f, 0.38f, 0.60f), new Color(1.00f, 0.50f, 0.58f, 0.78f), pulse);
                mpb.SetColor(IdGhostColor, tint);
            }
            else
            {
                float glint = revealFraction > 0.01f ? (0.45f + 0.45f * (0.5f + 0.5f * Mathf.Sin(clock * 8.0f))) : 0.22f;
                mpb.SetFloat(IdBoosted, glint);
                mpb.SetFloat(IdPhase, clock * 3.6f);
            }

            // Center dirk + two flanking dirks embedded hilt-first into the surface and jutting outward.
            DrawTrapClusterMeshes(mesh, mat, surfaceWorldPos, baseRot, cam);

            // Friendly-only occluded silhouette (ZTest Greater): keeps traps mounted on north/back building facades readable through roofs!
            if (friendlyViewer && trapOccludedMaterial != null)
            {
                mpb.Clear();
                Color xrayTint = stealthed
                    ? Color.Lerp(new Color(0.24f, 0.90f, 0.74f, 0.38f), new Color(0.48f, 1.00f, 0.86f, 0.52f), pulse)
                    : Color.Lerp(new Color(0.88f, 0.24f, 0.36f, 0.40f), new Color(1.00f, 0.46f, 0.56f, 0.54f), pulse);
                mpb.SetColor(IdGhostColor, xrayTint);
                DrawTrapClusterMeshes(mesh, trapOccludedMaterial, surfaceWorldPos, baseRot, cam);
            }
        }

        static void DrawTrapClusterMeshes(Mesh mesh, Material mat, Vector3 surfaceWorldPos, Quaternion baseRot, Camera cam)
        {
            DrawSingleTrapDirk(mesh, mat, surfaceWorldPos, baseRot, yawDeg: 0f, pitchDeg: 8f, rollDeg: 0f, outOffset: 0.26f, sideOffset: 0f, vertOffset: 0.02f, scale: 0.90f, cam);
            DrawSingleTrapDirk(mesh, mat, surfaceWorldPos, baseRot, yawDeg: -26f, pitchDeg: 13f, rollDeg: -14f, outOffset: 0.21f, sideOffset: -0.15f, vertOffset: -0.05f, scale: 0.76f, cam);
            DrawSingleTrapDirk(mesh, mat, surfaceWorldPos, baseRot, yawDeg: 26f, pitchDeg: 13f, rollDeg: 14f, outOffset: 0.21f, sideOffset: 0.15f, vertOffset: -0.05f, scale: 0.76f, cam);
        }

        static void DrawSingleTrapDirk(
            Mesh mesh,
            Material mat,
            Vector3 anchorPos,
            Quaternion baseRot,
            float yawDeg,
            float pitchDeg,
            float rollDeg,
            float outOffset,
            float sideOffset,
            float vertOffset,
            float scale,
            Camera cam)
        {
            Quaternion rot = baseRot * Quaternion.Euler(pitchDeg, yawDeg, rollDeg);
            Vector3 right = baseRot * Vector3.right;
            Vector3 dir = rot * Vector3.forward;
            Vector3 pos = anchorPos + dir * outOffset + right * sideOffset + Vector3.up * vertOffset;
            Graphics.DrawMesh(
                mesh,
                Matrix4x4.TRS(pos, rot, Vector3.one * scale),
                mat,
                0, cam, 0, mpb,
                ShadowCastingMode.Off,
                receiveShadows: false);
        }

        // ── Canonical Dirk Mesh Extraction from hassan_s01.fbx ──────────────

        static Mesh ExtractSingleDirkFromHassanPrefab(GameObject prefab, out Texture2D extractedTexture)
        {
            extractedTexture = null;
            if (prefab == null) return null;

            SkinnedMeshRenderer dirkSmr = null;
            int dirkSubmesh = -1;
            Material dirkMatAsset = null;
            foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                var mats = smr.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && mats[m].name.IndexOf("dirk", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        dirkSmr = smr;
                        dirkSubmesh = m;
                        dirkMatAsset = mats[m];
                        break;
                    }
                }
                if (dirkSmr != null) break;
            }

            if (dirkMatAsset != null)
            {
                if (dirkMatAsset.HasProperty("_BaseMap"))
                    extractedTexture = dirkMatAsset.GetTexture("_BaseMap") as Texture2D;
                if (extractedTexture == null && dirkMatAsset.HasProperty("_MainTex"))
                    extractedTexture = dirkMatAsset.GetTexture("_MainTex") as Texture2D;
                if (extractedTexture == null)
                    extractedTexture = dirkMatAsset.mainTexture as Texture2D;
            }

            if (dirkSmr == null || dirkSubmesh < 0) return null;
            var src = dirkSmr.sharedMesh;
            if (src == null || !src.isReadable || dirkSubmesh >= src.subMeshCount) return null;

            var srcVerts = src.vertices;
            var srcNorms = src.normals;
            var srcUvs = src.uv;
            var weights = src.boneWeights;
            var bones = dirkSmr.bones;
            if (srcVerts == null || srcVerts.Length < 3 || weights == null || weights.Length != srcVerts.Length)
                return null;

            var subTris = src.GetTriangles(dirkSubmesh);
            if (subTris == null || subTris.Length < 3) return null;

            // Isolate ONE dirk: prefer "dirk_a" bone (hassan_s01 holds 3 identical dirks on dirk_a / dirk_b / dirk_c).
            int chosenBone = -1;
            if (bones != null)
            {
                for (int b = 0; b < bones.Length; b++)
                {
                    if (bones[b] != null && string.Equals(bones[b].name, "dirk_a", StringComparison.OrdinalIgnoreCase))
                    {
                        chosenBone = b;
                        break;
                    }
                }
            }
            if (chosenBone < 0)
                chosenBone = weights[subTris[0]].boneIndex0;

            var remap = new Dictionary<int, int>(1280);
            var rawVerts = new List<Vector3>(1280);
            var rawNorms = new List<Vector3>(1280);
            var rawUvs = new List<Vector2>(1280);
            var outTris = new List<int>(subTris.Length / 3);
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;

            for (int t = 0; t + 2 < subTris.Length; t += 3)
            {
                int i0 = subTris[t], i1 = subTris[t + 1], i2 = subTris[t + 2];
                if (weights[i0].boneIndex0 != chosenBone || weights[i0].weight0 < 0.5f)
                    continue;

                int d0 = AddOrMapVertex(i0, remap, srcVerts, srcNorms, srcUvs, hasNorms, hasUvs, rawVerts, rawNorms, rawUvs);
                int d1 = AddOrMapVertex(i1, remap, srcVerts, srcNorms, srcUvs, hasNorms, hasUvs, rawVerts, rawNorms, rawUvs);
                int d2 = AddOrMapVertex(i2, remap, srcVerts, srcNorms, srcUvs, hasNorms, hasUvs, rawVerts, rawNorms, rawUvs);
                outTris.Add(d0);
                outTris.Add(d1);
                outTris.Add(d2);
            }

            if (rawVerts.Count < 12 || outTris.Count < 12) return null;

            // Exact PCA alignment removes hassan_s01's ~13.7 deg bind-pose lean cleanly.
            Vector3 mean = Vector3.zero;
            for (int i = 0; i < rawVerts.Count; i++) mean += rawVerts[i];
            mean /= rawVerts.Count;

            ComputePrincipalAxes(rawVerts, mean, out Vector3 majorAxis, out Vector3 midAxis, out _);

            Vector3 tipCenter = Vector3.zero; int tipCount = 0;
            Vector3 hiltCenter = Vector3.zero; int hiltCount = 0;
            for (int i = 0; i < rawVerts.Count; i++)
            {
                Vector2 uv = rawUvs[i];
                if (uv.x < 0.34f && uv.y < 0.25f) { tipCenter += rawVerts[i]; tipCount++; }
                else if (uv.x >= 0.34f) { hiltCenter += rawVerts[i]; hiltCount++; }
            }
            if (tipCount > 0 && hiltCount > 0)
            {
                Vector3 uvForward = (tipCenter / tipCount) - (hiltCenter / hiltCount);
                if (Vector3.Dot(majorAxis, uvForward) < 0f)
                    majorAxis = -majorAxis;
            }

            // Strict right-handed orthonormal frame (det = +1 so triangle winding never inverts):
            // +Z = length (hilt -> tip), X = broad blade width, +Y = flat blade normal (faces top-down camera).
            Vector3 axisZ = majorAxis.normalized;
            Vector3 axisX = (midAxis - axisZ * Vector3.Dot(midAxis, axisZ)).normalized;
            Vector3 axisY = Vector3.Cross(axisZ, axisX).normalized;
            axisX = Vector3.Cross(axisY, axisZ).normalized;

            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            var aligned = new Vector3[rawVerts.Count];
            var alignedNorms = new Vector3[rawVerts.Count];

            for (int i = 0; i < rawVerts.Count; i++)
            {
                Vector3 d = rawVerts[i] - mean;
                Vector3 p = new Vector3(Vector3.Dot(d, axisX), Vector3.Dot(d, axisY), Vector3.Dot(d, axisZ));
                aligned[i] = p;
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;

                Vector3 n = rawNorms[i];
                Vector3 rn = new Vector3(Vector3.Dot(n, axisX), Vector3.Dot(n, axisY), Vector3.Dot(n, axisZ));
                alignedNorms[i] = rn.sqrMagnitude > 1e-8f ? rn.normalized : Vector3.up;
            }

            float rawLen = maxZ - minZ;
            if (rawLen < 1e-5f) return null;

            Vector3 bbCenter = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
            float baseScale = TargetDirkLengthMeters / rawLen;
            Vector3 axisScale = new Vector3(baseScale * BroadsideWidthBoost, baseScale * ThicknessBoost, baseScale);
            float invScaleX = 1f / BroadsideWidthBoost;
            float invScaleY = 1f / ThicknessBoost;

            float xHalf = Mathf.Max(1e-4f, (maxX - minX) * 0.5f);
            var finalVerts = new Vector3[rawVerts.Count];
            var finalNorms = new Vector3[rawVerts.Count];
            var finalColors = new Color[rawVerts.Count];

            for (int i = 0; i < rawVerts.Count; i++)
            {
                Vector3 c = aligned[i] - bbCenter;
                finalVerts[i] = new Vector3(c.x * axisScale.x, c.y * axisScale.y, c.z * axisScale.z);

                Vector3 n = alignedNorms[i];
                Vector3 sn = new Vector3(n.x * invScaleX, n.y * invScaleY, n.z);
                finalNorms[i] = sn.sqrMagnitude > 1e-8f ? sn.normalized : Vector3.up;

                Vector2 uv = rawUvs[i];
                float bladeMask = uv.x < 0.34f ? 1f : 0f;
                float tipT = Mathf.Clamp01((aligned[i].z - minZ) / rawLen);
                float edgeMask = Mathf.Clamp01(Mathf.Abs(c.x) / xHalf);
                finalColors[i] = new Color(bladeMask, tipT, edgeMask, 1f);
            }

            var mesh = new Mesh { name = "HassanDirkExtracted", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = finalVerts;
            mesh.normals = finalNorms;
            mesh.uv = rawUvs.ToArray();
            mesh.colors = finalColors;
            mesh.triangles = outTris.ToArray();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(markNoLongerReadable: true);
            return mesh;
        }

        static int AddOrMapVertex(
            int srcIdx,
            Dictionary<int, int> remap,
            Vector3[] srcVerts,
            Vector3[] srcNorms,
            Vector2[] srcUvs,
            bool hasNorms,
            bool hasUvs,
            List<Vector3> outVerts,
            List<Vector3> outNorms,
            List<Vector2> outUvs)
        {
            if (remap.TryGetValue(srcIdx, out int existing))
                return existing;
            int dst = outVerts.Count;
            remap[srcIdx] = dst;
            outVerts.Add(srcVerts[srcIdx]);
            outNorms.Add(hasNorms ? srcNorms[srcIdx] : Vector3.up);
            outUvs.Add(hasUvs ? srcUvs[srcIdx] : Vector2.zero);
            return dst;
        }

        static void ComputePrincipalAxes(List<Vector3> pts, Vector3 mean, out Vector3 major, out Vector3 mid, out Vector3 minor)
        {
            double c00 = 0, c01 = 0, c02 = 0, c11 = 0, c12 = 0, c22 = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                double x = pts[i].x - mean.x;
                double y = pts[i].y - mean.y;
                double z = pts[i].z - mean.z;
                c00 += x * x; c01 += x * y; c02 += x * z;
                c11 += y * y; c12 += y * z; c22 += z * z;
            }
            double[,] a = { { c00, c01, c02 }, { c01, c11, c12 }, { c02, c12, c22 } };
            double[,] v = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };

            for (int sweep = 0; sweep < 16; sweep++)
            {
                for (int p = 0; p < 2; p++)
                {
                    for (int q = p + 1; q < 3; q++)
                    {
                        double apq = a[p, q];
                        if (Math.Abs(apq) < 1e-12) continue;
                        double tau = (a[q, q] - a[p, p]) / (2.0 * apq);
                        double t = tau >= 0.0
                            ? 1.0 / (tau + Math.Sqrt(1.0 + tau * tau))
                            : -1.0 / (-tau + Math.Sqrt(1.0 + tau * tau));
                        double c = 1.0 / Math.Sqrt(1.0 + t * t);
                        double s = t * c;

                        double app = a[p, p] - t * apq;
                        double aqq = a[q, q] + t * apq;
                        a[p, p] = app; a[q, q] = aqq; a[p, q] = a[q, p] = 0.0;

                        for (int r = 0; r < 3; r++)
                        {
                            if (r == p || r == q) continue;
                            double arp = a[r, p], arq = a[r, q];
                            a[r, p] = a[p, r] = c * arp - s * arq;
                            a[r, q] = a[q, r] = s * arp + c * arq;
                        }
                        for (int r = 0; r < 3; r++)
                        {
                            double vrp = v[r, p], vrq = v[r, q];
                            v[r, p] = c * vrp - s * vrq;
                            v[r, q] = s * vrp + c * vrq;
                        }
                    }
                }
            }

            int[] order = { 0, 1, 2 };
            double[] evals = { a[0, 0], a[1, 1], a[2, 2] };
            Array.Sort(order, (i, j) => evals[j].CompareTo(evals[i]));

            major = new Vector3((float)v[0, order[0]], (float)v[1, order[0]], (float)v[2, order[0]]).normalized;
            mid = new Vector3((float)v[0, order[1]], (float)v[1, order[1]], (float)v[2, order[1]]).normalized;
            minor = new Vector3((float)v[0, order[2]], (float)v[1, order[2]], (float)v[2, order[2]]).normalized;
        }

        static Mesh BuildFallbackDirkMesh()
        {
            var m = new Mesh { name = "HassanDirkFallback", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, 0.56f),
                new Vector3(-0.07f, 0f, 0.06f),
                new Vector3(0.07f, 0f, 0.06f),
                new Vector3(0f, 0.02f, 0.12f),
                new Vector3(0f, -0.02f, 0.12f),
                new Vector3(0f, 0f, -0.54f),
            };
            m.colors = new[]
            {
                new Color(1f, 1f, 1f, 1f),
                new Color(1f, 0.5f, 1f, 1f),
                new Color(1f, 0.5f, 1f, 1f),
                new Color(1f, 0.6f, 0f, 1f),
                new Color(1f, 0.6f, 0f, 1f),
                new Color(0f, 0f, 0f, 1f),
            };
            m.uv = new[]
            {
                new Vector2(0.16f, 0.02f),
                new Vector2(0.04f, 0.72f),
                new Vector2(0.28f, 0.72f),
                new Vector2(0.16f, 0.60f),
                new Vector2(0.16f, 0.60f),
                new Vector2(0.60f, 0.50f),
            };
            m.triangles = new[]
            {
                0, 3, 1,  0, 2, 3,  0, 1, 4,  0, 4, 2,
                5, 1, 3,  5, 3, 2,  5, 4, 1,  5, 2, 4,
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Horizontal slipstream strip extending strictly along -Z (from z = 0 right behind the dirk's pommel
        /// back to z = -length), gently widening in the mid-wake before tapering out so air filaments feel alive
        /// without ever forming a rigid triangular wedge or overlapping the knife.
        /// </summary>
        static Mesh BuildSlipstreamStrip(string name, float length, float width)
        {
            const int n = 18;
            var verts = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var tris = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                // x = 0 at far tail (z = -length), x = 1 right behind pommel (z = 0)
                float x = i / (n - 1f);
                float fFromHead = 1f - x;
                // Sleek aerodynamic envelope: tight right behind pommel, gently blooming mid-wake, fading into air
                float widthEnv = Mathf.Lerp(0.45f, 1.00f, Mathf.Sin(fFromHead * Mathf.PI * 0.78f));
                float halfW = width * 0.5f * widthEnv;
                float z = -length * fFromHead;
                verts[i * 2 + 0] = new Vector3(-halfW, 0f, z);
                verts[i * 2 + 1] = new Vector3(+halfW, 0f, z);
                uvs[i * 2 + 0] = new Vector2(x, 0f);
                uvs[i * 2 + 1] = new Vector2(x, 1f);
            }
            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        // ── Per-Hassan Slipstream Trail & Impact Controller ─────────────────

        internal sealed class TrailController : IDisposable
        {
            const float DecayDuration = 0.14f;

            struct Slot
            {
                public int ProjectileId;
                public Vector3 HeadPos;
                public Quaternion Rot;
                public bool Boosted;
                public float TraveledMeters;
                public float Phase;
                public float SparkCooldown;
                public float FadeRemaining;
                public bool ActiveThisFrame;
            }

            readonly SkillFxLayer layer;
            readonly Slot[] slots = new Slot[48];
            int activeSlotCount;

            public TrailController(Transform parent)
            {
                layer = new SkillFxLayer("Hassan Dirk FX", parent, SpriteAtlas);
                layer.Riding = false;
            }

            public bool IsIdle => layer.IsIdle && activeSlotCount == 0;
            public bool IsValid => layer != null && layer.IsValid;
            internal SkillFxLayer Layer => layer;

            public void Clear()
            {
                layer.Clear();
                Array.Clear(slots, 0, slots.Length);
                activeSlotCount = 0;
            }

            public void SuppressProjectileTrail(int projectileId)
            {
                if (projectileId == 0) return;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].ProjectileId == projectileId)
                    {
                        slots[i] = default;
                        break;
                    }
                }
            }

            public void Dispose()
            {
                layer.Dispose();
                Array.Clear(slots, 0, slots.Length);
                activeSlotCount = 0;
            }

            public void Step(float dt, Vector3 heroPos, Quaternion heroRot, Camera cam, bool visible)
            {
                EnsureAssets();
                activeSlotCount = 0;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].ProjectileId == 0) continue;
                    slots[i].Phase += dt;
                    slots[i].SparkCooldown = Mathf.Max(0f, slots[i].SparkCooldown - dt);

                    float alpha;
                    if (slots[i].ActiveThisFrame)
                    {
                        slots[i].ActiveThisFrame = false;
                        slots[i].FadeRemaining = DecayDuration;
                        alpha = 1f;
                    }
                    else
                    {
                        slots[i].FadeRemaining -= dt;
                        if (slots[i].FadeRemaining <= 0f)
                        {
                            slots[i] = default;
                            continue;
                        }
                        alpha = Mathf.Clamp01(slots[i].FadeRemaining / DecayDuration);
                    }

                    activeSlotCount++;
                    if (visible && trailMaterial != null)
                    {
                        bool boosted = slots[i].Boosted;
                        Mesh mesh = boosted ? boostTrailMesh : normalTrailMesh;
                        float maxLen = boosted ? BoostTrailLen : NormalTrailLen;
                        float frac = Mathf.Clamp01(Mathf.Max(0.18f, slots[i].TraveledMeters) / maxLen);
                        if (mesh != null)
                        {
                            mpb ??= new MaterialPropertyBlock();
                            mpb.Clear();
                            mpb.SetFloat(IdBoosted, boosted ? 1f : 0f);
                            mpb.SetFloat(IdPhase, slots[i].Phase);
                            mpb.SetFloat(IdAlpha, alpha);
                            mpb.SetFloat(IdTrailFrac, frac);
                            Graphics.DrawMesh(
                                mesh,
                                Matrix4x4.TRS(slots[i].HeadPos, slots[i].Rot, Vector3.one),
                                trailMaterial,
                                0, cam, 0, mpb,
                                ShadowCastingMode.Off,
                                receiveShadows: false);
                        }
                    }
                }
                layer.Step(dt, heroPos, heroRot, cam, visible);
            }

            public void PlayThrowSnap(Vector3 handPos, Vector3 launchDir)
            {
                Vector3 dir = launchDir.sqrMagnitude > 1e-4f ? launchDir.normalized : Vector3.forward;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Star,
                    Position = handPos + dir * 0.18f,
                    Velocity = dir * 1.8f,
                    SizeFrom = Vector2.one * 0.36f,
                    SizeTo = Vector2.one * 0.08f,
                    Life = 0.09f,
                    From = SteelSpark,
                    To = ColdSilver,
                    Cover = 0.28f,
                    Roll = 45f,
                });
                for (int i = 0; i < 3; i++)
                {
                    Vector3 v = dir * UnityEngine.Random.Range(3.8f, 6.4f) + UnityEngine.Random.insideUnitSphere * 0.9f;
                    layer.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = SkillFxTile.Dot,
                        Position = handPos,
                        Velocity = v,
                        SizeFrom = new Vector2(0.045f, 0.20f),
                        SizeTo = new Vector2(0.012f, 0.03f),
                        Life = 0.11f,
                        Drag = 6f,
                        Stretch = true,
                        From = ColdSilver,
                        To = DarkSlate,
                        Cover = 0.35f,
                    });
                }
            }

            public void UpdateDirkTrail(int projectileId, Vector3 dirkPos, Quaternion dirkRot, bool vortexBoosted, float traveledMeters)
            {
                int slotIdx = FindOrAllocSlot(projectileId, vortexBoosted);
                ref var slot = ref slots[slotIdx];

                Vector3 back = -(dirkRot * Vector3.forward);
                // Strictly behind the dirk's pommel (-0.58 m) so the slipstream NEVER touches or washes out the black dirk!
                Vector3 headPos = dirkPos + back * TrailStartBehindCenter;
                slot.HeadPos = headPos;
                slot.Rot = dirkRot;
                slot.Boosted = vortexBoosted;
                slot.TraveledMeters = Mathf.Max(0f, traveledMeters - 0.35f);
                slot.ActiveThisFrame = true;

                if (slot.SparkCooldown <= 0f)
                {
                    slot.SparkCooldown = 0.032f;
                    layer.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = SkillFxTile.Dot,
                        Position = headPos + back * 0.35f + UnityEngine.Random.insideUnitSphere * 0.08f,
                        Velocity = back * UnityEngine.Random.Range(2.8f, 5.0f) + UnityEngine.Random.insideUnitSphere * 0.5f,
                        SizeFrom = new Vector2(vortexBoosted ? 0.05f : 0.038f, vortexBoosted ? 0.26f : 0.20f),
                        SizeTo = new Vector2(0.010f, 0.03f),
                        Life = vortexBoosted ? 0.12f : 0.10f,
                        Drag = 5f,
                        Stretch = true,
                        From = vortexBoosted ? ShotgunCrimson : ColdSilver,
                        To = DarkSlate,
                        Cover = 0.32f,
                    });
                }
            }

            public void PlayDirkHit(Vector3 hitPos, bool backstab)
            {
                float s = backstab ? 1.35f : 1.05f;
                Vector3 at = hitPos + Vector3.up * 0.22f;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Cross,
                    Position = at,
                    SizeFrom = new Vector2(0.95f * s, 0.36f * s),
                    SizeTo = new Vector2(2.15f * s, 0.14f * s),
                    Life = 0.20f,
                    Roll = UnityEngine.Random.Range(-28f, 28f),
                    From = backstab ? BloodFlash : SteelSpark,
                    To = backstab ? BloodDeep : VenomDeep,
                    Cover = 0.90f,
                });
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Star,
                    Position = at,
                    SizeFrom = Vector2.one * (0.90f * s),
                    SizeTo = Vector2.one * (0.22f * s),
                    Life = 0.18f,
                    Roll = 45f,
                    From = SteelSpark,
                    To = backstab ? BloodFlash : VenomBright,
                    Cover = 0.45f,
                });

                int count = backstab ? 11 : 7;
                for (int i = 0; i < count; i++)
                {
                    bool venom = (i % 3) == 0;
                    Vector3 v = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(4.0f, 8.2f);
                    v.y = Mathf.Abs(v.y) * 0.70f + 1.2f;
                    layer.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = SkillFxTile.Dot,
                        Position = at + v.normalized * 0.28f,
                        Velocity = v,
                        SizeFrom = new Vector2(0.085f, 0.32f),
                        SizeTo = new Vector2(0.020f, 0.06f),
                        Life = UnityEngine.Random.Range(0.16f, 0.26f),
                        Drag = 5f,
                        Gravity = 4.5f,
                        Stretch = true,
                        From = venom ? VenomBright : (backstab ? BloodFlash : SteelSpark),
                        To = venom ? VenomDeep : (backstab ? BloodDeep : DarkSlate),
                        Cover = 0.55f,
                    });
                }
            }

            int FindOrAllocSlot(int projectileId, bool boosted)
            {
                int free = 0;
                float lowestFade = float.PositiveInfinity;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].ProjectileId == projectileId)
                        return i;
                    if (slots[i].ProjectileId == 0) { free = i; lowestFade = -1f; }
                    else if (slots[i].FadeRemaining < lowestFade) { free = i; lowestFade = slots[i].FadeRemaining; }
                }
                slots[free] = new Slot
                {
                    ProjectileId = projectileId,
                    Boosted = boosted,
                    Phase = UnityEngine.Random.value * 4f,
                    FadeRemaining = DecayDuration,
                };
                return free;
            }
        }
    }
}
