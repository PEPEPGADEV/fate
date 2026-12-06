using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    public sealed partial class HoverOutlineRenderFeature
    {
        static readonly int IdSumiEMaskTex = Shader.PropertyToID("_FbtSumiEMaskTex");
        static readonly int IdSumiEKanjiTex = Shader.PropertyToID("_FbtSumiEKanjiTex");
        static readonly int IdSumiEParams = Shader.PropertyToID("_SumiEParams");
        static readonly int IdSumiEStamps = Shader.PropertyToID("_SumiEStamps");
        static readonly int IdSumiEExtra = Shader.PropertyToID("_SumiEExtra");
        static readonly int IdSumiEAnim = Shader.PropertyToID("_SumiEAnim");
        static readonly int IdSumiEInk = Shader.PropertyToID("_SumiEInk");

        static readonly List<Renderer> sumiERenderers = new List<Renderer>(32);
        static Texture sumiEKanjiTexture;
        static float sumiEIntensity;
        static float sumiECrimsonTint;
        static float sumiEVignette;
        static float sumiEFlash;
        static float sumiEStampZesshou;
        static float sumiEStampMouko;
        static float sumiEStampKouhaizan;
        static float sumiEPhase;
        static float sumiEEmbers;
        static Vector4 sumiEAnim;
        static Vector4 sumiEInk;

        internal static bool HasSumiE =>
            sumiEIntensity > 0.001f || sumiECrimsonTint > 0.001f || sumiEFlash > 0.001f;

        internal static void SetSumiE(
            List<Renderer> fighterRenderers,
            Texture kanjiTexture,
            float intensity,
            float crimsonTint,
            float vignette,
            float flash,
            float zesshouAlpha,
            float moukoAlpha,
            float kouhaizanAlpha,
            float phase,
            float embers,
            Vector4 anim = default,
            Vector4 ink = default)
        {
            if (intensity <= 0.001f && crimsonTint <= 0.001f && flash <= 0.001f)
            {
                ClearSumiE();
                return;
            }
            sumiERenderers.Clear();
            if (fighterRenderers != null)
            {
                for (int i = 0; i < fighterRenderers.Count; i++)
                {
                    var r = fighterRenderers[i];
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                        sumiERenderers.Add(r);
                }
            }
            sumiEKanjiTexture = kanjiTexture;
            sumiEIntensity = Mathf.Clamp01(intensity);
            sumiECrimsonTint = Mathf.Clamp01(crimsonTint);
            sumiEVignette = Mathf.Clamp01(vignette);
            sumiEFlash = Mathf.Clamp01(flash);
            sumiEStampZesshou = Mathf.Clamp01(zesshouAlpha);
            sumiEStampMouko = Mathf.Clamp01(moukoAlpha);
            sumiEStampKouhaizan = Mathf.Clamp01(kouhaizanAlpha);
            sumiEPhase = phase;
            sumiEEmbers = Mathf.Clamp01(embers);
            sumiEAnim = anim;
            sumiEInk = ink;
        }

        internal static void ClearSumiE()
        {
            sumiERenderers.Clear();
            sumiEKanjiTexture = null;
            sumiEIntensity = 0f;
            sumiECrimsonTint = 0f;
            sumiEVignette = 0f;
            sumiEFlash = 0f;
            sumiEStampZesshou = 0f;
            sumiEStampMouko = 0f;
            sumiEStampKouhaizan = 0f;
            sumiEEmbers = 0f;
            sumiEAnim = new Vector4(-1f, -1f, -1f, 0f);
            sumiEInk = new Vector4(-1f, 0f, 0f, 0f);
        }

        sealed class SumiEPass : ScriptableRenderPass
        {
            readonly List<Renderer> maskScratch = new List<Renderer>(32);
            readonly List<Material> matScratch = new List<Material>(8);
            Texture lastKanjiTex;
            Material lastKanjiMat;

            sealed class MaskData
            {
                public List<Renderer> Renderers;
                public List<Material> MatScratch;
                public Material Material;
            }

            sealed class CopyData
            {
                public TextureHandle Source;
            }

            sealed class CompositeData
            {
                public TextureHandle Source;
                public TextureHandle Mask;
                public Material Material;
                public Vector4 Params;
                public Vector4 Stamps;
                public Vector4 Extra;
                public Vector4 Anim;
                public Vector4 Ink;
            }

            public Material Material;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasSumiE) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var desc = cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                desc.bindMS = false;
                int w = Mathf.Max(1, desc.width);
                int h = Mathf.Max(1, desc.height);
                float aspect = (float)w / h;

                bool needMask = sumiERenderers.Count > 0 && (sumiEIntensity > 0.001f || sumiEInk.z > 0.55f);
                TextureHandle maskTex = default;
                if (needMask)
                {
                    maskScratch.Clear();
                    for (int i = 0; i < sumiERenderers.Count; i++)
                    {
                        var r = sumiERenderers[i];
                        if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                            maskScratch.Add(r);
                    }
                    needMask = maskScratch.Count > 0;
                }

                if (needMask)
                {
                    var maskDesc = desc;
                    if (cachedHoverMaskR8 < 0)
                        cachedHoverMaskR8 = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Render) ? 1 : 0;
                    maskDesc.graphicsFormat = cachedHoverMaskR8 != 0
                        ? GraphicsFormat.R8_UNorm
                        : GraphicsFormat.R8G8B8A8_UNorm;
                    maskTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, maskDesc, "_FbtSumiEMask", true, FilterMode.Bilinear);

                    using (var builder = renderGraph.AddRasterRenderPass<MaskData>("Fbt Sumi-E Silhouette Mask", out var data))
                    {
                        data.Renderers = maskScratch;
                        data.MatScratch = matScratch;
                        data.Material = Material;
                        builder.SetRenderAttachment(maskTex, 0, AccessFlags.Write);
                        builder.AllowPassCulling(false);
                        builder.SetRenderFunc((MaskData d, RasterGraphContext ctx) =>
                        {
                            for (int i = 0; i < d.Renderers.Count; i++)
                            {
                                var r = d.Renderers[i];
                                if (r == null) continue;
                                r.GetSharedMaterials(d.MatScratch);
                                int subCount = Mathf.Max(1, d.MatScratch.Count);
                                for (int s = 0; s < subCount; s++)
                                    ctx.cmd.DrawRenderer(r, d.Material, s, 8);
                            }
                        });
                    }
                }
                else
                {
                    maskTex = renderGraph.defaultResources.blackTexture;
                }

                TextureHandle compositeSrc = default;
                TextureHandle compositeDst = default;
                bool swappedColor = false;
                if (!resources.isActiveTargetBackBuffer
                    && cameraData.resolveFinalTarget
                    && cameraData.renderType == CameraRenderType.Base
                    && resources.cameraColor.IsValid())
                {
                    var srcDesc = renderGraph.GetTextureDesc(resources.cameraColor);
                    if (srcDesc.msaaSamples == MSAASamples.None && !srcDesc.bindTextureMS)
                    {
                        srcDesc.name = "_FbtSumiEOut";
                        srcDesc.clearBuffer = false;
                        srcDesc.filterMode = FilterMode.Bilinear;
                        compositeSrc = resources.cameraColor;
                        compositeDst = renderGraph.CreateTexture(srcDesc);
                        swappedColor = true;
                    }
                }

                if (!swappedColor)
                {
                    var copyTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_FbtSumiECopy", false, FilterMode.Bilinear);
                    using (var builder = renderGraph.AddRasterRenderPass<CopyData>("Fbt Sumi-E Copy", out var data))
                    {
                        data.Source = resources.activeColorTexture;
                        builder.UseTexture(data.Source, AccessFlags.Read);
                        builder.SetRenderAttachment(copyTex, 0, AccessFlags.Write);
                        builder.AllowPassCulling(false);
                        builder.SetRenderFunc((CopyData d, RasterGraphContext ctx) =>
                        {
                            Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, 0, false);
                        });
                    }
                    compositeSrc = copyTex;
                    compositeDst = resources.activeColorTexture;
                }

                var kanjiTex = sumiEKanjiTexture != null ? sumiEKanjiTexture : Texture2D.blackTexture;
                if (lastKanjiTex != kanjiTex || lastKanjiMat != Material)
                {
                    Material.SetTexture(IdSumiEKanjiTex, kanjiTex);
                    lastKanjiTex = kanjiTex;
                    lastKanjiMat = Material;
                }

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Sumi-E Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Mask = maskTex;
                    data.Material = Material;
                    data.Params = new Vector4(sumiEIntensity, sumiECrimsonTint, sumiEVignette, sumiEFlash);
                    data.Stamps = new Vector4(sumiEStampZesshou, sumiEStampMouko, sumiEStampKouhaizan, sumiEPhase);
                    data.Extra = new Vector4(aspect, 1f / w, 1f / h, sumiEEmbers);
                    data.Anim = sumiEAnim;
                    data.Ink = sumiEInk;
                    builder.UseTexture(compositeSrc, AccessFlags.Read);
                    builder.UseTexture(maskTex, AccessFlags.Read);
                    builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalTexture(IdSumiEMaskTex, d.Mask);
                        ctx.cmd.SetGlobalVector(IdSumiEParams, d.Params);
                        ctx.cmd.SetGlobalVector(IdSumiEStamps, d.Stamps);
                        ctx.cmd.SetGlobalVector(IdSumiEExtra, d.Extra);
                        ctx.cmd.SetGlobalVector(IdSumiEAnim, d.Anim);
                        ctx.cmd.SetGlobalVector(IdSumiEInk, d.Ink);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 9);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }
    }
}
