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

        static float mysticEyesIntensity;
        static float mysticEyesStrain;
        static float mysticEyesPhase;
        static Vector3 mysticEyesFocusWorld;
        static float mysticEyesVisionMeters = 18f;
        static float mysticEyesPulse;
        static float mysticEyesShockProgress;

        internal static bool HasMysticEyes => mysticEyesIntensity > 0.001f;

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
