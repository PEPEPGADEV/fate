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
            int lastWarmupFrame = -1;

            sealed class Data
            {
                public System.Collections.Generic.List<VfxPlayer.DrawCall> Draws;
                public VfxPlayer.CameraGlobals Globals;
                public System.Collections.Generic.List<VfxPlayer.GpuWarmupItem> Warmups;
                public VfxPlayer.GpuWarmupResources WarmupResources;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                VfxPlayer.CameraGlobals globals = default;
                var draws = VfxPlayer.HasActiveEffects ? VfxPlayer.Collect(camera.camera, out globals) : null;
                System.Collections.Generic.List<VfxPlayer.GpuWarmupItem> warmups = null;
                VfxPlayer.GpuWarmupResources warmupResources = default;
                int frame = Time.frameCount;
                if (!StartupIntroVideo.SuppressBackgroundWork && IsWarmupCamera(camera.cameraType, camera.camera) && lastWarmupFrame != frame && VfxPlayer.HasPendingGpuWarmup)
                {
                    warmups = VfxPlayer.TakeGpuWarmupBatch(out warmupResources);
                    if (warmups != null && warmups.Count > 0)
                        lastWarmupFrame = frame;
                }

                bool hasDraws = draws != null && draws.Count > 0;
                bool hasWarmups = warmups != null && warmups.Count > 0;
                if (!hasDraws && !hasWarmups) return;

                var resources = frameData.Get<UniversalResourceData>();
                using var builder = renderGraph.AddRasterRenderPass<Data>("Fbt VFX", out var data);
                data.Draws = hasDraws ? draws : null;
                data.Globals = globals;
                data.Warmups = hasWarmups ? warmups : null;
                data.WarmupResources = warmupResources;
                builder.SetRenderAttachment(resources.activeColorTexture, 0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, (globals.HasDepthWrite || hasWarmups) ? AccessFlags.ReadWrite : AccessFlags.Read);
                if ((VfxPlayer.WantsSceneDepth || hasWarmups) && resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                if ((VfxPlayer.CameraWantsSceneColor(camera.camera) || (hasWarmups && warmupResources.WantsSceneColor)) && resources.cameraOpaqueTexture.IsValid())
                    builder.UseTexture(resources.cameraOpaqueTexture, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((Data d, RasterGraphContext ctx) =>
                {
                    if (d.Draws != null && d.Draws.Count > 0)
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
                    }
                    if (d.Warmups != null && d.Warmups.Count > 0)
                        VfxPlayer.IssueGpuWarmupDraws(ctx.cmd, d.Warmups, d.WarmupResources);
                });
            }
        }

        Pass pass;

        public override void Create() => pass = new Pass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 1 };

        static bool IsWarmupCamera(CameraType type, Camera camera)
        {
            if (type != CameraType.Game) return false;
            var main = HudChrome.MainCamera;
            return main == null || !main.isActiveAndEnabled || camera == main;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;
            if (renderingData.cameraData.renderType != CameraRenderType.Base) return;
            bool hasEffects = VfxPlayer.HasActiveEffects;
            bool hasWarmup = IsWarmupCamera(type, renderingData.cameraData.camera) && VfxPlayer.HasPendingGpuWarmup;
            if (!hasEffects && !hasWarmup) return;
            var input = ScriptableRenderPassInput.None;
            if (VfxPlayer.WantsSceneDepth || hasWarmup) input |= ScriptableRenderPassInput.Depth;
            if (VfxPlayer.CameraWantsSceneColor(renderingData.cameraData.camera) || (hasWarmup && VfxPlayer.NextWarmupBatchWantsSceneColor))
                input |= ScriptableRenderPassInput.Color;
            pass.ConfigureInput(input);
            renderer.EnqueuePass(pass);
        }
    }
}
