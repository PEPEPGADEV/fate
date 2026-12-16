using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    /// <summary>
    /// Draws <see cref="VfxPlayer"/>'s effects after the transparents, in its own order (Unity would
    /// otherwise sort each draw by distance and break the order of systems inside an effect). Asks URP
    /// for the depth and opaque textures while a live effect feathers or refracts. Added to the URP
    /// renderer assets in Assets/Settings.
    /// </summary>
    public sealed class VfxRenderFeature : ScriptableRendererFeature
    {
        sealed class Pass : ScriptableRenderPass
        {
            sealed class Data
            {
                public System.Collections.Generic.List<VfxPlayer.DrawCall> Draws;
                public VfxPlayer.CameraGlobals Globals;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                var draws = VfxPlayer.Collect(camera.camera, out var globals);
                if (draws == null || draws.Count == 0) return;
                var resources = frameData.Get<UniversalResourceData>();
                using var builder = renderGraph.AddRasterRenderPass<Data>("Fbt VFX", out var data);
                data.Draws = draws;
                data.Globals = globals;
                builder.SetRenderAttachment(resources.activeColorTexture, 0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, globals.HasDepthWrite ? AccessFlags.ReadWrite : AccessFlags.Read);
                if (VfxPlayer.WantsSceneDepth && resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                if (VfxPlayer.CameraWantsSceneColor(camera.camera) && resources.cameraOpaqueTexture.IsValid())
                    builder.UseTexture(resources.cameraOpaqueTexture, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((Data d, RasterGraphContext ctx) =>
                {
                    VfxPlayer.BindGlobals(ctx.cmd, d.Globals);
                    int lastBase = -1;
                    int lastStride = 0;
                    for (int i = 0; i < d.Draws.Count; i++)
                    {
                        var draw = d.Draws[i];
                        if (draw.RecordBase != lastBase)
                        {
                            ctx.cmd.SetGlobalFloat(VfxPlayer.IdRecordBase, draw.RecordBase);
                            lastBase = draw.RecordBase;
                        }
                        if (draw.InstanceCount > 1)
                        {
                            if (draw.VertexStride != lastStride)
                            {
                                ctx.cmd.SetGlobalFloat(VfxPlayer.IdWc3VertexStride, draw.VertexStride);
                                lastStride = draw.VertexStride;
                            }
                            ctx.cmd.DrawProcedural(draw.IndexBuffer, Matrix4x4.identity, draw.Material, 0, MeshTopology.Triangles, draw.VertexCount, draw.InstanceCount, draw.Properties);
                        }
                        else if (draw.IndexBuffer != null)
                        {
                            ctx.cmd.DrawProcedural(draw.IndexBuffer, Matrix4x4.identity, draw.Material, 0, MeshTopology.Triangles, draw.VertexCount, 1, draw.Properties);
                        }
                        else if (draw.Indexed && d.Globals.QuadIndexBuffer != null)
                        {
                            ctx.cmd.DrawProcedural(d.Globals.QuadIndexBuffer, Matrix4x4.identity, draw.Material, 0, MeshTopology.Triangles, draw.VertexCount, 1, draw.Properties);
                        }
                        else
                        {
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, draw.Material, 0, MeshTopology.Triangles, draw.VertexCount, 1, draw.Properties);
                        }
                    }
                });
            }
        }

        Pass pass;

        public override void Create() => pass = new Pass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 1 };

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!VfxPlayer.HasActiveEffects) return;
            var type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;
            if (renderingData.cameraData.renderType != CameraRenderType.Base) return;
            var input = ScriptableRenderPassInput.None;
            if (VfxPlayer.WantsSceneDepth) input |= ScriptableRenderPassInput.Depth;
            if (VfxPlayer.CameraWantsSceneColor(renderingData.cameraData.camera)) input |= ScriptableRenderPassInput.Color;
            pass.ConfigureInput(input);
            renderer.EnqueuePass(pass);
        }
    }
}
