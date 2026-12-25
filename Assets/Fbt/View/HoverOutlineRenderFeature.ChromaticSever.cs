using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    public sealed partial class HoverOutlineRenderFeature
    {
        static readonly int IdChromaticSeverParams = Shader.PropertyToID("_ChromaticSeverParams");
        static readonly int IdChromaticSeverExtra = Shader.PropertyToID("_ChromaticSeverExtra");

        static float chromaticSeverCuts;
        static float chromaticSeverHueMask;
        static float chromaticSeverFlash;
        static float chromaticSeverVoidBlack;
        static float chromaticSeverWeight;
        static float chromaticSeverPhase;

        internal static bool HasChromaticSever =>
            chromaticSeverWeight > 0.001f && (chromaticSeverCuts > 0.001f || chromaticSeverVoidBlack > 0.001f);

        internal static void SetChromaticSever(int cutCount, int hueMask, float severFlash, float voidBlack, float screenWeight, float phase)
        {
            if (screenWeight <= 0.001f || (cutCount <= 0 && voidBlack <= 0.001f))
            {
                ClearChromaticSever();
                return;
            }
            chromaticSeverCuts = Mathf.Clamp(cutCount, 0, 10);
            chromaticSeverHueMask = hueMask & 0x3FF;
            chromaticSeverFlash = Mathf.Clamp01(severFlash);
            chromaticSeverVoidBlack = Mathf.Clamp01(voidBlack);
            chromaticSeverWeight = Mathf.Clamp01(screenWeight);
            chromaticSeverPhase = phase;
        }

        internal static void ClearChromaticSever()
        {
            chromaticSeverCuts = 0f;
            chromaticSeverHueMask = 0f;
            chromaticSeverFlash = 0f;
            chromaticSeverVoidBlack = 0f;
            chromaticSeverWeight = 0f;
        }

        sealed class ChromaticSeverPass : ScriptableRenderPass
        {
            sealed class CompositeData
            {
                public TextureHandle Source;
                public Material Material;
                public Vector4 Params;
                public Vector4 Extra;
            }

            public Material Material;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasChromaticSever) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);
                float aspect = (float)w / h;

                bool swappedColor = RecordColorSwapOrCopy(
                    renderGraph, resources, cameraData,
                    "_FbtChromaticSeverOut", "_FbtChromaticSeverCopy", "Fbt Chromatic Sever Copy",
                    out var compositeSrc, out var compositeDst);

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Chromatic Sever Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Material = Material;
                    data.Params = new Vector4(chromaticSeverCuts, chromaticSeverHueMask, chromaticSeverFlash, chromaticSeverVoidBlack);
                    data.Extra = new Vector4(aspect, chromaticSeverPhase, chromaticSeverWeight, 0f);
                    builder.UseTexture(compositeSrc, AccessFlags.Read);
                    builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdChromaticSeverParams, d.Params);
                        ctx.cmd.SetGlobalVector(IdChromaticSeverExtra, d.Extra);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 0);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }
    }
}
