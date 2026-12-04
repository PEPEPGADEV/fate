using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LeiHengTargetFxRig
        {
            public GameObject Root;
            public ParticleSystem BurnPs;
            public LeiHengPreyRig Prey;
            public int LastBurnTier;
            public float Phase;
            public bool BurnVisible, WasPaused;
        }

        readonly Dictionary<int, LeiHengTargetFxRig> lhTargetFx = new Dictionary<int, LeiHengTargetFxRig>(8);
        readonly List<int> lhStaleTargetIds = new List<int>(8);
        int lhTargetStatusFrame = -1;

        /// <summary>
        /// Limbus Company Lei Heng Prey mark rig (<c>FX_Mon_Cp8_NH_DBuff1</c> / <c>FX_Mon_Cp8_NH_DBuff2</c>):
        /// pulsing crimson-white tiger jaws (<c>FX_T_Shape_Cp8_NH_Buff1</c>) over dual soft crimson glow halos
        /// (<c>FX_T_Shape_Cp8_NH_Buff2</c>) and a subtle dark-crimson smoldering aura (<c>Trail_SubFire1</c>).
        /// </summary>
        sealed class LeiHengPreyRig
        {
            public MeshRenderer GlowBackMr, GlowAddMr, TeethMr, TeethGlintMr;
            public ParticleSystem SmokePs;
            public float Elapsed;
            public bool Visible;
        }

        const string LhPreyTeethTex = "FX_T_Shape_Cp8_NH_Buff1";
        const string LhPreyGlowTex = "FX_T_Shape_Cp8_NH_Buff2";
        const float LhPreyBaseScale = 1.88f;
        const float LhPreyCenterHeight = 1.16f;
        const float LhPreyBreathPeriod = 1.15f;
        const float LhPreySnapDuration = 0.22f;

        static Material lhPreySmokePsMat;
        static Material lhPreyGlowBackMat;
        static Material lhPreyGlowAddMat;
        static Material lhPreyTeethMat;
        static Material lhPreyTeethGlintMat;
        static Gradient lhGradPreySmoke;

        static void EnsureLeiHengPreyMaterials()
        {
            EnsureSharedLeiHengVfxAssets();
            if (lhPreySmokePsMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengVfx", "Vfx/LeiHengVfxRef");
                lhPreySmokePsMat = MakeLhMode3Mat(sh, "LeiHengPreySmokePs", 3047, false, "Fx_T_Shape_Fire_01_2x2_0",
                    new Color(1.05f, 0.09f, 0.12f, 1f), new Color(0.16f, 0.01f, 0.025f, 1f), 1.10f, "fx_t_noise_20_hw", 0.22f);

                lhPreyGlowBackMat = MakeLeiHengMat(sh, "LeiHengPreyGlowBack", 3051);
                lhPreyGlowBackMat.SetFloat("_Mode", 3f);
                lhPreyGlowBackMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhPreyGlowBackMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

                lhPreyGlowAddMat = MakeLeiHengMat(sh, "LeiHengPreyGlowAdd", 3057);
                lhPreyGlowAddMat.SetFloat("_Mode", 3f);
                lhPreyGlowAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhPreyGlowAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhPreyTeethMat = MakeLeiHengMat(sh, "LeiHengPreyTeeth", 3059);
                lhPreyTeethMat.SetFloat("_Mode", 3f);
                lhPreyTeethMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhPreyTeethMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

                lhPreyTeethGlintMat = MakeLeiHengMat(sh, "LeiHengPreyTeethGlint", 3060);
                lhPreyTeethGlintMat.SetFloat("_Mode", 3f);
                lhPreyTeethGlintMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhPreyTeethGlintMat.SetFloat("_DstBlend", (float)BlendMode.One);
            }
            if (lhGradPreySmoke == null)
            {
                lhGradPreySmoke = BuildLhGradient(
                    new Color(0.92f, 0.06f, 0.09f), 0.36f,
                    new Color(0.38f, 0.015f, 0.04f), 0.26f,
                    new Color(0.10f, 0.006f, 0.018f), 0.08f);
            }
        }

        static void DisposeLeiHengPreyAssets()
        {
            DestroyRuntimeObj(ref lhPreySmokePsMat);
            DestroyRuntimeObj(ref lhPreyGlowBackMat);
            DestroyRuntimeObj(ref lhPreyGlowAddMat);
            DestroyRuntimeObj(ref lhPreyTeethMat);
            DestroyRuntimeObj(ref lhPreyTeethGlintMat);
        }

        static LeiHengPreyRig CreateLeiHengPreyRig(Transform parent)
        {
            EnsureLeiHengPreyMaterials();
            var smokePs = CreateLeiHengPs(parent, "PreyAuraSmoke", new Vector3(0f, LhPreyCenterHeight, 0f),
                Quaternion.Euler(-90f, 0f, 0f), lhPreySmokePsMat, false,
                1.1f, 1.8f, 0.10f, 0.36f, 0.85f, 1.35f, 3.0f, 14,
                ParticleSystemShapeType.Sphere, new Vector3(0.28f, 0f, 0f),
                lhGradPreySmoke, LhCurve3(0.45f, 0.45f, 1.0f, 1.22f), 0f, 0.22f, 1.8f, 0.70f, 0.45f);

            var glowBack = CreateLeiHengRigRenderer(parent, "PreyGlowBack", lhQuadMesh, lhPreyGlowBackMat, Vector3.up * LhPreyCenterHeight);
            var glowAdd = CreateLeiHengRigRenderer(parent, "PreyGlowAdd", lhQuadMesh, lhPreyGlowAddMat, Vector3.up * LhPreyCenterHeight);
            var teeth = CreateLeiHengRigRenderer(parent, "PreyTeeth", lhQuadMesh, lhPreyTeethMat, Vector3.up * LhPreyCenterHeight);
            var glint = CreateLeiHengRigRenderer(parent, "PreyTeethGlint", lhQuadMesh, lhPreyTeethGlintMat, Vector3.up * LhPreyCenterHeight);

            glowBack.gameObject.SetActive(false);
            glowAdd.gameObject.SetActive(false);
            teeth.gameObject.SetActive(false);
            glint.gameObject.SetActive(false);

            return new LeiHengPreyRig
            {
                GlowBackMr = glowBack,
                GlowAddMr = glowAdd,
                TeethMr = teeth,
                TeethGlintMr = glint,
                SmokePs = smokePs,
            };
        }

        static void HideLeiHengPreyRig(LeiHengPreyRig rig)
        {
            if (rig == null) return;
            rig.Visible = false;
            rig.Elapsed = 0f;
            SetRigActive(rig.GlowBackMr, false);
            SetRigActive(rig.GlowAddMr, false);
            SetRigActive(rig.TeethMr, false);
            SetRigActive(rig.TeethGlintMr, false);
            StopPs(rig.SmokePs);
        }

        void ApplyLhPreyMpb(MeshRenderer mr, string tex, Color core, Color outer, float intensity, float alpha)
        {
            block.Clear();
            block.SetTexture(LhMainTexId, LoadLeiHengTex(tex));
            block.SetColor(LhCoreColorId, core);
            block.SetColor(LhOuterColorId, outer);
            block.SetFloat(LhIntensityId, intensity);
            block.SetFloat(LhAlphaId, alpha);
            block.SetFloat(LhUseLumaAlphaId, 1f);
            block.SetFloat(LhDissolveAmountId, 0f);
            block.SetFloat(LhWarpStrengthId, 0f);
            mr.SetPropertyBlock(block);
        }

        void StepLeiHengPreyRig(LeiHengPreyRig rig, Vector3 targetWorldPos, bool active, bool worldPaused, bool wasPaused, float unitDt, float clock, Camera cam, Quaternion camRot)
        {
            if (rig == null) return;
            if (!active)
            {
                if (rig.Visible) HideLeiHengPreyRig(rig);
                return;
            }

            if (!rig.Visible) rig.Elapsed = 0f;
            rig.Visible = true;
            rig.Elapsed += unitDt;

            SetRigActive(rig.GlowBackMr, true);
            SetRigActive(rig.GlowAddMr, true);
            SetRigActive(rig.TeethMr, true);
            SetRigActive(rig.TeethGlintMr, true);
            SyncLeiHengPs(rig.SmokePs, true, worldPaused, wasPaused, clock);

            Vector3 center = targetWorldPos + Vector3.up * LhPreyCenterHeight;
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            float camDist = cam != null ? Vector3.Distance(cam.transform.position, center) : 18f;
            float frontPull = Mathf.Min(0.62f, camDist * 0.085f);

            // Brief snap-on bite clamp (1.42x -> 1.0x over 0.22 s), then continuous Limbus 1.0 -> 0.935 -> 1.0 breathing loop.
            float snapT = Mathf.Clamp01(rig.Elapsed / LhPreySnapDuration);
            float snapEase = 1f - Mathf.Pow(1f - snapT, 3f);
            float snapScale = Mathf.Lerp(1.42f, 1f, snapEase);
            float snapFlash = 1f + 0.55f * (1f - snapEase);
            float snapAlpha = Mathf.Clamp01(rig.Elapsed / 0.055f);

            float breathWave = 0.5f - 0.5f * Mathf.Cos(rig.Elapsed * (Mathf.PI * 2f / LhPreyBreathPeriod));
            float jawScale = LhPreyBaseScale * snapScale * (1f - 0.065f * breathWave);
            float pulse = (1f + 0.14f * breathWave) * snapFlash;

            // Layer 0 (behind target torso): dark crimson smoldering smoke wisps (Trail_SubFire1)
            if (rig.SmokePs != null)
                rig.SmokePs.transform.position = center + camFwd * 0.24f;

            // Layer 1: Deep-crimson alpha halo backing centered tightly on each fang (FX_T_Shape_Cp8_NH_Buff2 — Main2 (2))
            rig.GlowBackMr.transform.SetPositionAndRotation(center - camFwd * (frontPull - 0.03f), camRot);
            rig.GlowBackMr.transform.localScale = Vector3.one * (jawScale * 1.07f);
            ApplyLhPreyMpb(rig.GlowBackMr, LhPreyGlowTex,
                new Color(1.05f, 0.05f, 0.08f, 1f), new Color(0.58f, 0.01f, 0.04f, 1f),
                1.05f * pulse, 1.22f * snapAlpha);

            // Layer 2: Intense inner neon-red additive bloom locked onto tooth centers (FX_T_Shape_Cp8_NH_Buff2 — Main2)
            rig.GlowAddMr.transform.SetPositionAndRotation(center - camFwd * (frontPull - 0.01f), camRot);
            rig.GlowAddMr.transform.localScale = Vector3.one * (jawScale * 1.025f);
            ApplyLhPreyMpb(rig.GlowAddMr, LhPreyGlowTex,
                new Color(2.45f, 0.14f, 0.18f, 1f), new Color(1.50f, 0.02f, 0.06f, 1f),
                1.38f * pulse, 1.10f * snapAlpha);

            // Layer 3: Crisp glowing white-pink faceted tiger fangs (FX_T_Shape_Cp8_NH_Buff1 — Main1)
            rig.TeethMr.transform.SetPositionAndRotation(center - camFwd * frontPull, camRot);
            rig.TeethMr.transform.localScale = Vector3.one * jawScale;
            ApplyLhPreyMpb(rig.TeethMr, LhPreyTeethTex,
                new Color(1.16f, 0.94f, 0.96f, 1f), new Color(1.04f, 0.18f, 0.22f, 1f),
                1.06f * pulse, 2.65f * snapAlpha);

            // Layer 4: Subtle additive luminous highlight on the brightest fang facets
            rig.TeethGlintMr.transform.SetPositionAndRotation(center - camFwd * (frontPull + 0.01f), camRot);
            rig.TeethGlintMr.transform.localScale = Vector3.one * jawScale;
            ApplyLhPreyMpb(rig.TeethGlintMr, LhPreyTeethTex,
                new Color(1.35f, 1.02f, 1.06f, 1f), new Color(1.10f, 0.10f, 0.15f, 1f),
                0.28f * pulse, 0.95f * snapAlpha);
        }

        void ClearLeiHengTargetStatusFx()
        {
            ClearPreviewActorFx();
            foreach (var kv in lhTargetFx) if (kv.Value != null && kv.Value.Root != null) Destroy(kv.Value.Root);
            lhTargetFx.Clear();
            lhStaleTargetIds.Clear();
            lhTargetStatusFrame = -1;
        }

        void HideLeiHengTargetRigsIfNoOtherLeiHeng(int excludingEntryIndex)
        {
            if (lhTargetFx.Count == 0) return;
            for (int i = 0; i < entries.Count; i++)
                if (i != excludingEntryIndex && entries[i]?.LoadoutView is LeiHengLoadoutView) return;
            foreach (var kv in lhTargetFx)
            {
                var rig = kv.Value;
                if (rig == null) continue;
                if (rig.BurnVisible) { rig.BurnVisible = false; StopPs(rig.BurnPs); }
                HideLeiHengPreyRig(rig.Prey);
                if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
            }
        }

        void StepLeiHengTargetStatusRigsOnce(Camera cam, Quaternion camRot)
        {
            int f = Time.frameCount;
            if (lhTargetStatusFrame == f) return;
            lhTargetStatusFrame = f;
            StepLeiHengTargetStatusRigs(cam, camRot);
        }

        void StepLeiHengTargetStatusRigs(Camera cam, Quaternion camRot)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i]; var unit = e?.CurrentUnit;
                bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden && e.Transform != null && e.Transform.gameObject.activeSelf;
                var burn = aliveVisible ? LeiHengBurnModifier.Of(unit) : null;
                int burnStacks = burn != null && burn.Stacks > 0 ? burn.Stacks : 0;
                bool hasPrey = aliveVisible && LeiHengPreyModifier.Of(unit) != null;

                if (burnStacks == 0 && !hasPrey)
                {
                    if (lhTargetFx.TryGetValue(i, out var oldRig))
                    {
                        if (oldRig.BurnVisible) { oldRig.BurnVisible = false; StopPs(oldRig.BurnPs); }
                        HideLeiHengPreyRig(oldRig.Prey);
                        if (oldRig.Root != null && oldRig.Root.activeSelf) oldRig.Root.SetActive(false);
                        oldRig.WasPaused = wasWorldPaused;
                    }
                    continue;
                }

                EnsureLeiHengFxMaterials(); EnsureLeiHengPreyMaterials();
                if (!lhTargetFx.TryGetValue(i, out var rig) || rig.Root == null) lhTargetFx[i] = rig = CreateLeiHengTargetRig(i, e.Transform);
                if (rig.Root.transform.parent != e.Transform) { rig.Root.transform.SetParent(e.Transform, false); rig.Root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); rig.Root.transform.localScale = Vector3.one; }
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);

                float clock = ResolveUnitClock(i); float unitDt = wasWorldPaused ? 0f : frameDt * clock; rig.Phase += unitDt;
                bool burnOn = burnStacks > 0;
                if (burnOn)
                {
                    int tier = burnStacks >= 12 ? 3 : burnStacks >= 6 ? 2 : 1;
                    if (tier != rig.LastBurnTier)
                    {
                        rig.LastBurnTier = tier;
                        var main = rig.BurnPs.main;
                        main.startSize = tier == 3 ? new ParticleSystem.MinMaxCurve(0.62f, 0.96f) : tier == 2 ? new ParticleSystem.MinMaxCurve(0.46f, 0.76f) : new ParticleSystem.MinMaxCurve(0.32f, 0.54f);
                        var col = rig.BurnPs.colorOverLifetime; col.color = tier == 3 ? lhGradBurnWhiteHeat : tier == 2 ? lhGradBurnMid : lhGradBurnLow;
                    }
                    var em = rig.BurnPs.emission; em.rateOverTime = burnStacks >= 12 ? 42f : Mathf.Lerp(10f, 34f, Mathf.Clamp01((burnStacks - 1f) / 10f));
                }
                SyncLeiHengPs(rig.BurnPs, burnOn, wasWorldPaused, rig.WasPaused, clock); rig.BurnVisible = burnOn;

                StepLeiHengPreyRig(rig.Prey, e.Transform.position, hasPrey, wasWorldPaused, rig.WasPaused, unitDt, clock, cam, camRot);
                rig.WasPaused = wasWorldPaused;
            }
            if (lhTargetFx.Count == 0) return;
            lhStaleTargetIds.Clear();
            foreach (var kv in lhTargetFx) if (kv.Key >= entries.Count || kv.Value == null || kv.Value.Root == null) lhStaleTargetIds.Add(kv.Key);
            for (int k = 0; k < lhStaleTargetIds.Count; k++) { int id = lhStaleTargetIds[k]; if (lhTargetFx[id]?.Root != null) Destroy(lhTargetFx[id].Root); lhTargetFx.Remove(id); }
        }

        static LeiHengTargetFxRig CreateLeiHengTargetRig(int unitId, Transform targetRoot)
        {
            var root = new GameObject($"LeiHengTargetFx_{unitId}"); root.transform.SetParent(targetRoot, false);
            var burnPs = CreateLeiHengPs(root.transform, "BurnFlames", new Vector3(0f, 0.55f, 0f), Quaternion.Euler(-90f, 0f, 0f), lhBladeFlamePsMat, false, 0.40f, 0.68f, 1.05f, 1.85f, 0.35f, 0.60f, 14f, 64, ParticleSystemShapeType.ConeVolume, new Vector3(8f, 0.42f, 0.65f), lhGradBurnLow, LhCurve3(0.48f, 0.30f, 1.12f, 0.18f), 0f, 0.28f, 2.0f, 1.2f, 0f);
            var prey = CreateLeiHengPreyRig(root.transform);
            return new LeiHengTargetFxRig { Root = root, BurnPs = burnPs, Prey = prey };
        }
    }
}
