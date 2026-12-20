using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    public sealed partial class HoverOutlineRenderFeature
    {
        static readonly int IdMangaParams = Shader.PropertyToID("_MangaParams");
        static readonly int IdMangaExtra = Shader.PropertyToID("_MangaExtra");

        static float mangaDrawIntensity;
        static float mangaDrawBrushMode;
        static float mangaDrawPhase;

        internal static bool HasMangaDraw => mangaDrawIntensity > 0.001f;

        internal static void SetMangaDraw(float intensity, int brushMode, float phase)
        {
            if (intensity <= 0.001f)
            {
                ClearMangaDraw();
                return;
            }
            mangaDrawIntensity = Mathf.Clamp01(intensity);
            mangaDrawBrushMode = brushMode;
            mangaDrawPhase = phase;
        }

        internal static void ClearMangaDraw()
        {
            mangaDrawIntensity = 0f;
            mangaDrawBrushMode = 0f;
        }

        sealed class MangaDrawPass : ScriptableRenderPass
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
                if (Material == null || !HasMangaDraw) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);
                float aspect = (float)w / h;

                bool swappedColor = RecordColorSwapOrCopy(
                    renderGraph, resources, cameraData,
                    "_FbtMangaDrawOut", "_FbtMangaDrawCopy", "Fbt MangaDraw Copy",
                    out var compositeSrc, out var compositeDst);

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt MangaDraw Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Material = Material;
                    data.Params = new Vector4(mangaDrawIntensity, mangaDrawBrushMode, mangaDrawPhase, 0f);
                    data.Extra = new Vector4(aspect, 1f / w, 1f / h, w);
                    builder.UseTexture(compositeSrc, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid())
                        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdMangaParams, d.Params);
                        ctx.cmd.SetGlobalVector(IdMangaExtra, d.Extra);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 0);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }
    }
}
