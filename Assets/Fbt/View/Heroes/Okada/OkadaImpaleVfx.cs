using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Authentic Fate/Grand Order Arcade Shimatsuken graphic cut shader &amp; silhouette director:
    /// linear-calibrated deep arterial blood-crimson radial backdrops (zero pink/purple washout),
    /// MPB-immune pitch-black hero silhouettes, bold jet-black sumi-e calligraphy sweeping arcs,
    /// razor-thin blood-red/white cut gleams, and dark Bakumatsu night ash motes.
    /// </summary>
    internal static class OkadaImpaleVfx
    {
        static Mesh fullQuadMesh;
        static Material matRadialBg;
        static Material matOverlayAlpha;
        static Material matOverlayAdd;
        static Material matSilhouette;
        static MaterialPropertyBlock mpb;

        static readonly int IdBrushTex = Shader.PropertyToID("_BrushTex");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdMode = Shader.PropertyToID("_Mode");

        static void EnsureAssets()
        {
            if (fullQuadMesh == null)
            {
                fullQuadMesh = new Mesh { name = "OkadaFgoScreenQuad", hideFlags = HideFlags.HideAndDontSave };
                fullQuadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                };
                fullQuadMesh.uv = new[]
                {
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                };
                fullQuadMesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
                fullQuadMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200000f);
            }

            if (matSilhouette == null)
            {
                var shSil = ViewRuntimeUtils.ResolveShader("Vfx/Okada/OkadaSilhouette", "Fbt/OkadaSilhouette");
                if (shSil != null)
                    matSilhouette = new Material(shSil) { name = "OkadaFgoBlackSilhouette", hideFlags = HideFlags.HideAndDontSave };
            }

            if (matRadialBg != null && matOverlayAlpha != null && matOverlayAdd != null) return;
            var brush = OkadaVfxEngine.BrushTex;
            var sh = ViewRuntimeUtils.ResolveShader("Vfx/Okada/OkadaImpaleRip", "Fbt/OkadaImpaleRip");
            if (sh == null || brush == null) return;

            if (matRadialBg == null)
                matRadialBg = CreateMat(sh, brush, "OkadaFgoRadialBg", 3050, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, CompareFunction.LessEqual);
            if (matOverlayAlpha == null)
                matOverlayAlpha = CreateMat(sh, brush, "OkadaFgoOverlayAlpha", 3072, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, CompareFunction.Always);
            if (matOverlayAdd == null)
                matOverlayAdd = CreateMat(sh, brush, "OkadaFgoOverlayAdd", 3074, BlendMode.SrcAlpha, BlendMode.One, CompareFunction.Always);
        }

        static Material CreateMat(Shader sh, Texture2D brush, string name, int queue, BlendMode src, BlendMode dst, CompareFunction zTest)
        {
            var m = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            m.SetTexture(IdBrushTex, brush);
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_ZTest", (float)zTest);
            return m;
        }

        public static void PrewarmAssets()
        {
            EnsureAssets();
            if (matRadialBg != null) VfxPlayer.EnqueueMaterialWarmup(matRadialBg);
            if (matOverlayAlpha != null) VfxPlayer.EnqueueMaterialWarmup(matOverlayAlpha);
            if (matOverlayAdd != null) VfxPlayer.EnqueueMaterialWarmup(matOverlayAdd);
            if (matSilhouette != null) VfxPlayer.EnqueueMaterialWarmup(matSilhouette);
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref fullQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref matRadialBg);
            ViewRuntimeUtils.DestroySafe(ref matOverlayAlpha);
            ViewRuntimeUtils.DestroySafe(ref matOverlayAdd);
            ViewRuntimeUtils.DestroySafe(ref matSilhouette);
        }

        public static void ApplyPitchBlackSilhouette(UnitViews.Entry entry, List<(Renderer renderer, Material[] original)> saved)
        {
            if (entry?.Renderers == null || saved == null) return;
            EnsureAssets();
            if (matSilhouette == null) return;

            for (int i = 0; i < entry.Renderers.Length; i++)
            {
                var r = entry.Renderers[i];
                if (r == null || r == entry.Ring || !r.enabled) continue;
                var orig = r.sharedMaterials;
                if (orig == null || orig.Length == 0) continue;
                if (orig[0] == matSilhouette) continue;
                saved.Add((r, orig));
                var mats = new Material[orig.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = matSilhouette;
                r.sharedMaterials = mats;
            }
        }

        public static void RestoreSilhouettes(List<(Renderer renderer, Material[] original)> saved)
        {
            if (saved == null || saved.Count == 0) return;
            for (int i = 0; i < saved.Count; i++)
            {
                var (r, orig) = saved[i];
                if (r != null && orig != null) r.sharedMaterials = orig;
            }
            saved.Clear();
        }

        /// <summary>
        /// Draws crisp, zero-lag clip-space FGO Arcade graphic cut layers synchronized to the exact beats:
        /// - 1.17..1.38 s: Punchy 0.21 s deep blood-crimson impale impact frame + diagonal razor gleam along the real katana.
        /// - 1.38..4.30 s: Deep Bakumatsu midnight vignette + crimson horizon mist + drifting white ash motes.
        /// - 4.30..4.78 s: Snappy 0.48 s blood-crimson silhouette climax: bold jet-black ink arc -> razor blood-red cut line!
        /// - 4.78..5.55 s: Drifting ash motes fading cleanly out on the live arena laugh outro.
        /// </summary>
        public static void DrawFgoArcadeCut(float execElapsed, float timePhase)
        {
            var cam = Camera.main;
            if (cam == null) return;
            EnsureAssets();
            if (fullQuadMesh == null || matRadialBg == null || matOverlayAlpha == null || matOverlayAdd == null) return;
            mpb ??= new MaterialPropertyBlock();

            // 1. Punchy 0.21 s blood-crimson impale impact frame (1.17..1.38 s)
            if (execElapsed >= 1.17f && execElapsed < 1.38f)
            {
                float p = Mathf.Clamp01((execElapsed - 1.17f) / 0.21f);
                DrawScreenQuad(cam, matRadialBg, mode: 0f, progress: p, alpha: 0.98f, phase: timePhase);
                DrawScreenQuad(cam, matOverlayAdd, mode: 4f, progress: p, alpha: 1.0f, phase: timePhase);
                return;
            }

            // 2. Impaled hold + slow-mo upward cutting (1.38..4.35 s): deep midnight Bakumatsu vignette + low crimson mist + ash motes
            if (execElapsed >= 1.38f && execElapsed < 4.35f)
            {
                float p = Mathf.Clamp01((execElapsed - 1.38f) / 2.97f);
                DrawScreenQuad(cam, matOverlayAlpha, mode: 3f, progress: p, alpha: 0.92f, phase: timePhase);
                return;
            }

            // 3. Rip-out Climax (4.35..4.82 s — crisp 0.47 s blood-crimson silhouette cut, zero washed-out fade!)
            if (execElapsed >= 4.35f && execElapsed < 4.82f)
            {
                DrawScreenQuad(cam, matRadialBg, mode: 0f, progress: Mathf.Clamp01((execElapsed - 4.35f) / 0.47f), alpha: 1.0f, phase: timePhase);

                // Bold jet-black sumi-e ink calligraphy arc sweeping overhead (4.35..4.62 s)
                if (execElapsed < 4.64f)
                {
                    float arcP = Mathf.Clamp01((execElapsed - 4.35f) / 0.29f);
                    float arcFade = 1f - Mathf.SmoothStep(4.54f, 4.64f, execElapsed);
                    DrawScreenQuad(cam, matOverlayAlpha, mode: 1f, progress: arcP, alpha: arcFade, phase: timePhase);
                }

                // Razor-thin blood-red/white horizontal cut gleam + diamond glint (4.56..4.82 s)
                if (execElapsed >= 4.56f)
                {
                    float glareP = Mathf.Clamp01((execElapsed - 4.56f) / 0.26f);
                    float glareAlpha = Mathf.SmoothStep(0f, 0.12f, glareP) * (1f - Mathf.SmoothStep(0.75f, 1f, glareP));
                    DrawScreenQuad(cam, matOverlayAdd, mode: 2f, progress: glareP, alpha: glareAlpha, phase: timePhase);
                }
                return;
            }

            // 4. Laugh outro (4.82..5.55 s): drifting ash motes fading cleanly out
            if (execElapsed >= 4.82f && execElapsed <= 5.55f)
            {
                float p = Mathf.Clamp01((execElapsed - 4.82f) / 0.73f);
                float fadeOut = 1f - Mathf.SmoothStep(0.50f, 1f, p);
                DrawScreenQuad(cam, matOverlayAlpha, mode: 3f, progress: p, alpha: 0.78f * fadeOut, phase: timePhase);
            }
        }

        static void DrawScreenQuad(Camera cam, Material mat, float mode, float progress, float alpha, float phase)
        {
            if (alpha <= 1e-3f) return;
            mpb.Clear();
            mpb.SetFloat(IdMode, mode);
            mpb.SetFloat(IdProgress, progress);
            mpb.SetFloat(IdAlpha, alpha);
            mpb.SetFloat(IdPhase, phase);
            Graphics.DrawMesh(fullQuadMesh, Matrix4x4.identity, mat, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }
    }
}
