using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    public sealed partial class HoverOutlineRenderFeature
    {
        static readonly int IdMysticEyesParams = Shader.PropertyToID("_MysticEyesParams");
        static readonly int IdMysticEyesFocus = Shader.PropertyToID("_MysticEyesFocus");
        static readonly int IdMysticEyesTexel = Shader.PropertyToID("_MysticEyesTexel");
        static readonly int IdMysticEyesPulse = Shader.PropertyToID("_MysticEyesPulse");
        static readonly int IdMysticEyesVoronoiTex = Shader.PropertyToID("_MysticEyesVoronoiTex");

        const int MysticEyesLutSize = 256;
        const int MysticEyesLutPeriod = 6;
        static Texture2D mysticEyesVoronoiLut;

        static float mysticEyesIntensity;
        static float mysticEyesStrain;
        static float mysticEyesPhase;
        static Vector3 mysticEyesFocusWorld;
        static float mysticEyesVisionMeters = 18f;
        static float mysticEyesPulse;
        static float mysticEyesShockProgress;

        internal static bool HasMysticEyes => mysticEyesIntensity > 0.001f;

        static Vector2 MysticHash22(float px, float py)
        {
            float x = px * 0.1031f; x -= Mathf.Floor(x);
            float y = py * 0.1030f; y -= Mathf.Floor(y);
            float z = px * 0.0973f; z -= Mathf.Floor(z);
            float d = x * (y + 33.33f) + y * (z + 33.33f) + z * (x + 33.33f);
            x += d; y += d; z += d;
            float rx = (x + y) * z; rx -= Mathf.Floor(rx);
            float ry = (x + z) * y; ry -= Mathf.Floor(ry);
            return new Vector2(rx, ry);
        }

        static Texture2D EnsureMysticEyesVoronoiLut()
        {
            if (mysticEyesVoronoiLut != null) return mysticEyesVoronoiLut;

            var format = SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)
                ? TextureFormat.RGBAHalf
                : TextureFormat.RGBA32;
            var tex = new Texture2D(MysticEyesLutSize, MysticEyesLutSize, format, mipChain: false, linear: true)
            {
                name = "FbtMysticEyesVoronoiLut",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pts = new Vector2[MysticEyesLutPeriod * MysticEyesLutPeriod];
            for (int cy = 0; cy < MysticEyesLutPeriod; cy++)
            {
                for (int cx = 0; cx < MysticEyesLutPeriod; cx++)
                {
                    var h = MysticHash22(cx, cy);
                    pts[cy * MysticEyesLutPeriod + cx] = new Vector2(0.14f + 0.72f * h.x, 0.14f + 0.72f * h.y);
                }
            }

            var pixels = new Color[MysticEyesLutSize * MysticEyesLutSize];
            const float invSize = (float)MysticEyesLutPeriod / MysticEyesLutSize;
            for (int py = 0; py < MysticEyesLutSize; py++)
            {
                float v = (py + 0.5f) * invSize;
                int ny = (int)Mathf.Floor(v);
                float fy = v - ny;
                int rowOff = py * MysticEyesLutSize;

                for (int px = 0; px < MysticEyesLutSize; px++)
                {
                    float u = (px + 0.5f) * invSize;
                    int nx = (int)Mathf.Floor(u);
                    float fx = u - nx;

                    float d1 = 8f, d2 = 8f, d3 = 8f, idHash = 0f;
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        int cy = (ny + dj + MysticEyesLutPeriod) % MysticEyesLutPeriod;
                        int cyOff = cy * MysticEyesLutPeriod;
                        for (int di = -1; di <= 1; di++)
                        {
                            int cx = (nx + di + MysticEyesLutPeriod) % MysticEyesLutPeriod;
                            var o = pts[cyOff + cx];
                            float rx = di + o.x - fx;
                            float ry = dj + o.y - fy;
                            float d = rx * rx + ry * ry;
                            if (d < d1)
                            {
                                d3 = d2;
                                d2 = d1;
                                d1 = d;
                                idHash = o.x;
                            }
                            else if (d < d2)
                            {
                                d3 = d2;
                                d2 = d;
                            }
                            else if (d < d3)
                            {
                                d3 = d;
                            }
                        }
                    }

                    float s1 = Mathf.Sqrt(d1);
                    float edge = Mathf.Clamp01(Mathf.Sqrt(d2) - s1);
                    float junc = Mathf.Clamp01(Mathf.Sqrt(d3) - s1);
                    pixels[rowOff + px] = new Color(edge, junc, idHash, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            mysticEyesVoronoiLut = tex;
            return tex;
        }

        static void DisposeMysticEyesResources()
        {
            if (mysticEyesVoronoiLut != null)
            {
                CoreUtils.Destroy(mysticEyesVoronoiLut);
                mysticEyesVoronoiLut = null;
            }
        }

        internal static void SetMysticEyes(
            float intensity,
            float strain,
            float phase,
            Vector3 focusWorld,
            float visionMeters,
            float pulse = 0f,
            float shockProgress = 0f)
        {
            if (intensity <= 0.001f)
            {
                ClearMysticEyes();
                return;
            }
            mysticEyesIntensity = Mathf.Clamp01(intensity);
            mysticEyesStrain = Mathf.Clamp01(strain);
            mysticEyesPhase = phase;
            mysticEyesFocusWorld = focusWorld;
            mysticEyesVisionMeters = Mathf.Max(1.5f, visionMeters);
            mysticEyesPulse = Mathf.Clamp01(pulse);
            mysticEyesShockProgress = Mathf.Clamp01(shockProgress);
        }

        internal static void ClearMysticEyes()
        {
            mysticEyesIntensity = 0f;
            mysticEyesStrain = 0f;
            mysticEyesPhase = 0f;
            mysticEyesPulse = 0f;
            mysticEyesShockProgress = 0f;
        }

        sealed class MysticEyesPass : ScriptableRenderPass
        {
            public Material Material;

            sealed class CompositeData
            {
                public TextureHandle Source;
                public Material Material;
                public Vector4 Params;
                public Vector4 Focus;
                public Vector4 Texel;
                public Vector4 Pulse;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasMysticEyes) return;

                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;

                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);
                float aspect = (float)w / h;

                bool swappedColor = false;
                TextureHandle compositeSrc = resources.activeColorTexture;
                TextureHandle compositeDst;

                if (resources.activeColorTexture.Equals(resources.cameraColor))
                {
                    var dstDesc = colorDesc;
                    dstDesc.name = "_FbtMysticEyesOut";
                    dstDesc.depthBufferBits = DepthBits.None;
                    dstDesc.clearBuffer = false;
                    compositeDst = renderGraph.CreateTexture(dstDesc);
                    swappedColor = true;
                }
                else
                {
                    var copyDesc = colorDesc;
                    copyDesc.name = "_FbtMysticEyesCopy";
                    copyDesc.depthBufferBits = DepthBits.None;
                    copyDesc.msaaSamples = MSAASamples.None;
                    copyDesc.bindTextureMS = false;
                    copyDesc.clearBuffer = false;
                    copyDesc.filterMode = FilterMode.Bilinear;
                    var copyTex = renderGraph.CreateTexture(copyDesc);
                    renderGraph.AddBlitPass(resources.activeColorTexture, copyTex, Vector2.one, Vector2.zero, passName: "Fbt Mystic Eyes Copy");
                    compositeSrc = copyTex;
                    compositeDst = resources.activeColorTexture;
                }

                Material.SetTexture(IdMysticEyesVoronoiTex, EnsureMysticEyesVoronoiLut());

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Mystic Eyes Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Material = Material;
                    data.Params = new Vector4(mysticEyesIntensity, mysticEyesStrain, mysticEyesPhase, aspect);
                    data.Focus = new Vector4(mysticEyesFocusWorld.x, mysticEyesFocusWorld.y, mysticEyesFocusWorld.z, mysticEyesVisionMeters);
                    data.Texel = new Vector4(1f / w, 1f / h, 0f, 0f);
                    data.Pulse = new Vector4(mysticEyesPulse, mysticEyesShockProgress, 0f, 0f);
                    builder.UseTexture(compositeSrc, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid())
                        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdMysticEyesParams, d.Params);
                        ctx.cmd.SetGlobalVector(IdMysticEyesFocus, d.Focus);
                        ctx.cmd.SetGlobalVector(IdMysticEyesTexel, d.Texel);
                        ctx.cmd.SetGlobalVector(IdMysticEyesPulse, d.Pulse);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 0);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }
    }
}
