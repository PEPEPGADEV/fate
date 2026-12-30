using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    public sealed partial class HoverOutlineRenderFeature
    {
        static readonly int IdDelusionDecayParams = Shader.PropertyToID("_DelusionDecayParams");
        static readonly int IdDelusionWorldParams = Shader.PropertyToID("_FbtDelusionWorldParams");
        static readonly int IdDelusionWorldOrigin = Shader.PropertyToID("_FbtDelusionWorldOrigin");

        static float delusionDecayProgress;
        static float delusionShatterFlash;
        static float delusionDecayPhase;

        internal static bool HasDelusionDecay =>
            delusionDecayProgress > 0.001f || delusionShatterFlash > 0.001f;

        internal static void SetDelusionDecay(float decay01, float shatter01, float phase, Vector3 worldOrigin)
        {
            if (decay01 <= 0.001f && shatter01 <= 0.001f)
            {
                ClearDelusionDecay();
                return;
            }
            delusionDecayProgress = Mathf.Clamp01(decay01);
            delusionShatterFlash = Mathf.Clamp01(shatter01);
            delusionDecayPhase = phase;
            Shader.SetGlobalVector(IdDelusionWorldParams, new Vector4(delusionDecayProgress, phase, delusionShatterFlash, 0f));
            Shader.SetGlobalVector(IdDelusionWorldOrigin, new Vector4(worldOrigin.x, worldOrigin.y, worldOrigin.z, 0f));
        }

        internal static void ClearDelusionDecay()
        {
            delusionDecayProgress = 0f;
            delusionShatterFlash = 0f;
            Shader.SetGlobalVector(IdDelusionWorldParams, Vector4.zero);
            Shader.SetGlobalVector(IdDelusionWorldOrigin, Vector4.zero);
        }

        sealed class DelusionDecayPass : ScriptableRenderPass
        {
            sealed class CompositeData
            {
                public TextureHandle Source;
                public Material Material;
                public Vector4 Params;
            }

            public Material Material;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasDelusionDecay) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);
                float aspect = (float)w / h;

                bool swappedColor = RecordColorSwapOrCopy(
                    renderGraph, resources, cameraData,
                    "_FbtDelusionDecayOut", "_FbtDelusionDecayCopy", "Fbt Delusion Decay Copy",
                    out var compositeSrc, out var compositeDst);

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Delusion Decay Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Material = Material;
                    data.Params = new Vector4(delusionDecayProgress, delusionShatterFlash, delusionDecayPhase, aspect);
                    builder.UseTexture(compositeSrc, AccessFlags.Read);
                    builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdDelusionDecayParams, d.Params);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 0);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }
    }
}
