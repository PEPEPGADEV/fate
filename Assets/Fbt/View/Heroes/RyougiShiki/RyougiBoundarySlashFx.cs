using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Camera-locked 2D anime overlay canvas (<c>Fbt/RyougiBoundaryCanvas</c>) for
    /// <see cref="RyougiBoundaryArenaView"/>:
    /// <list type="bullet">
    /// <item>Act II horizontal Mystic Eyes cut-in frame hairlines &amp; Act III-b blade/eye apex diamond glint.</item>
    /// <item>Act IV-a full-screen MBAACC monochrome sumi-e dry-brush crescent ink slash on warm rice-paper white.</item>
    /// <item>Entry &amp; Return luminous sunlit warm-ivory mist dissolve.</item>
    /// </list>
    /// </summary>
    internal sealed class RyougiBoundarySlashFx
    {
        static readonly int IdSlashTex = Shader.PropertyToID("_SlashTex");
        static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int IdCanvasParams = Shader.PropertyToID("_CanvasParams");
        static readonly int IdExtra = Shader.PropertyToID("_Extra");
        static readonly int IdGlintUV = Shader.PropertyToID("_GlintUV");
        static readonly int IdAspect = Shader.PropertyToID("_Aspect");

        readonly GameObject rootGo;
        Material canvasMat;
        readonly MeshRenderer canvasRenderer;
        Mesh canvasMesh;

        public RyougiBoundarySlashFx(Transform parent)
        {
            rootGo = new GameObject("RyougiBoundary2DCanvasRoot") { hideFlags = HideFlags.DontSave };
            rootGo.transform.SetParent(parent, false);

            var brushTex = HudAssets.LoadTexture("Vfx/LeiHeng/Fx_T_Shape_Slash_09_hw")
                ?? HudAssets.LoadTexture("Vfx/Valencina/Fx_T_Shape_Slash_05_hw_Blur");
            var noiseTex = HudAssets.LoadTexture("Vfx/LeiHeng/fx_t_noise_16_hw")
                ?? HudAssets.LoadTexture("Vfx/Valencina/fx_t_noise_21_hw");

            var canvasSh = ViewRuntimeUtils.ResolveShader("Vfx/RyougiShiki/RyougiBoundaryCanvas", "Fbt/RyougiBoundaryCanvas");
            if (canvasSh != null)
            {
                canvasMat = new Material(canvasSh)
                {
                    name = "RyougiBoundaryCanvasMat",
                    hideFlags = HideFlags.HideAndDontSave,
                    renderQueue = (int)RenderQueue.Transparent + 60,
                };
                if (brushTex != null) canvasMat.SetTexture(IdSlashTex, brushTex);
                if (noiseTex != null) canvasMat.SetTexture(IdNoiseTex, noiseTex);

                canvasMesh = BuildFullscreenQuadMesh("RyougiBoundaryCanvasMesh");
                var cGo = new GameObject("Boundary2DCanvas") { hideFlags = HideFlags.DontSave };
                cGo.transform.SetParent(rootGo.transform, false);
                cGo.AddComponent<MeshFilter>().sharedMesh = canvasMesh;
                canvasRenderer = cGo.AddComponent<MeshRenderer>();
                canvasRenderer.sharedMaterial = canvasMat;
                canvasRenderer.shadowCastingMode = ShadowCastingMode.Off;
                canvasRenderer.receiveShadows = false;
                canvasRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
        }

        public void SetVisible(bool visible)
        {
            if (rootGo != null && rootGo.activeSelf != visible)
                rootGo.SetActive(visible);
        }

        static float Smooth01(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        public void SyncToCamera(
            float animTime,
            RyougiShikiGStage stage,
            float charge01,
            float strike01,
            float return01,
            float realmAlpha,
            float eyeStrip01,
            float stripMinV,
            float stripMaxV,
            float apexGlint01,
            Vector2 glintUV,
            Vector3 camWorldPos,
            Quaternion camWorldRot,
            float camFovDeg,
            float camAspect)
        {
            if (canvasRenderer == null || canvasMat == null) return;

            float mode = 0f;
            float prog = 0f;
            float canvasAlpha = 0f;

            // Beat IV-a (Striking 0.00..0.16, ~0.32 s): Iconic MBAACC full-screen monochrome sumi-e crescent ink slash on pure white!
            if (stage == RyougiShikiGStage.Striking && strike01 < 0.165f)
            {
                mode = 1f;
                prog = Mathf.Clamp01(strike01 / 0.155f);
                canvasAlpha = 1f - Smooth01(0.128f, 0.165f, strike01);
            }
            // Act V (Returning 0.00..1.00): MBAACC luminous sunlit warm-white bloom enveloping the return to Fuyuki
            else if (stage == RyougiShikiGStage.Returning)
            {
                mode = 2f;
                prog = return01;
                float rise = Smooth01(0.0f, 0.36f, return01);
                float fall = 1f - Smooth01(0.62f, 1.0f, return01);
                canvasAlpha = rise * fall * 0.92f;
            }
            // Entry dissolve (Preparing 0.00..0.08): gentle warm-white mist opening into the serene void
            else if (stage == RyougiShikiGStage.Preparing && charge01 < 0.08f)
            {
                mode = 2f;
                prog = charge01 / 0.08f;
                canvasAlpha = (1f - Smooth01(0.0f, 0.08f, charge01)) * 0.85f;
            }
            // Serene 2D framing + Act II Mystic Eyes horizontal panel lines + Act III-b apex diamond glint
            else if (realmAlpha > 0.01f)
            {
                mode = 0f;
                prog = charge01;
                canvasAlpha = realmAlpha;
            }

            canvasRenderer.enabled = canvasAlpha > 0.003f;
            if (!canvasRenderer.enabled) return;

            float dist = 0.55f;
            float h = 2f * dist * Mathf.Tan(Mathf.Clamp(camFovDeg, 20f, 100f) * 0.5f * Mathf.Deg2Rad) * 1.04f;
            float aspect = Mathf.Clamp(camAspect, 1.0f, 3.0f);
            float w = h * aspect;

            var tr = canvasRenderer.transform;
            tr.position = camWorldPos + (camWorldRot * Vector3.forward) * dist;
            tr.rotation = camWorldRot;
            tr.localScale = new Vector3(w, h, 1f);

            canvasMat.SetVector(IdCanvasParams, new Vector4(animTime, prog, canvasAlpha, mode));
            canvasMat.SetVector(IdExtra, new Vector4(eyeStrip01, stripMinV, stripMaxV, apexGlint01));
            canvasMat.SetVector(IdGlintUV, new Vector4(glintUV.x, glintUV.y, 1.0f + apexGlint01 * 0.45f, 0f));
            canvasMat.SetFloat(IdAspect, aspect);
        }

        static Mesh BuildFullscreenQuadMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            ViewRuntimeUtils.DestroySafe(ref canvasMesh);
            ViewRuntimeUtils.DestroySafe(ref canvasMat);
            if (rootGo != null)
            {
                var go = rootGo;
                ViewRuntimeUtils.DestroySafe(ref go);
            }
        }
    }
}
