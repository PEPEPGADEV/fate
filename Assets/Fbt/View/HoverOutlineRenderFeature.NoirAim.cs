using System.Collections.Generic;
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
        internal struct NoirGunPart
        {
            public Mesh Mesh;
            public Matrix4x4 Matrix;
            public int Submesh;
            public Texture Texture;
            /// <summary>x = metallic (0..1), y = smoothness (0..1), z = albedoBoost (0 => 1), w = rimStrength.</summary>
            public Vector4 MatParams;
        }

        static readonly int IdNoirXRayTex = Shader.PropertyToID("_FbtNoirXRayTex");
        static readonly int IdNoirUseSceneDepth = Shader.PropertyToID("_NoirUseSceneDepth");
        static readonly int IdNoirAimParams = Shader.PropertyToID("_NoirAimParams");
        static readonly int IdNoirAimExtra = Shader.PropertyToID("_NoirAimExtra");
        static readonly int IdNoirGunTex = Shader.PropertyToID("_NoirGunTex");
        static readonly int IdNoirGunParams = Shader.PropertyToID("_NoirGunParams");
        static readonly int IdNoirGunMatParams = Shader.PropertyToID("_NoirGunMatParams");
        static readonly Vector4 DefaultGunMatParams = new Vector4(0.55f, 0.55f, 1.0f, 0.20f);

        static readonly List<Renderer> noirEnemyRenderers = new List<Renderer>(32);
        static readonly List<NoirGunPart> noirGunParts = new List<NoirGunPart>(8);
        static Texture noirGunTexture;
        static Matrix4x4 noirGunViewMatrix = Matrix4x4.identity;
        static Matrix4x4 noirGunProjMatrix = Matrix4x4.identity;
        static float noirAimIntensity;
        static float noirAimVignette;
        static float noirAimShotFlash;
        static float noirAimMuzzleGlow;
        static float noirAimEdgeStrength = 1.0f;
        static float noirAimPhase;
        static float noirGunAlpha;
        static bool noirGunNoirStyle = true;
        static bool noirSuppressFog;

        internal static bool HasNoirAim => noirAimIntensity > 0.001f;
        internal static bool HasGunViewmodel => noirGunParts.Count > 0 && noirGunAlpha > 0.04f;
        internal static bool HasAnyNoirPass => HasNoirAim || HasGunViewmodel;
        internal static bool SuppressesFogOfWar => noirSuppressFog && noirAimIntensity > 0.35f;

        internal static void SetNoirAim(
            List<Renderer> enemyRenderers,
            List<NoirGunPart> gunParts,
            Texture gunTexture,
            Matrix4x4 gunViewMatrix,
            Matrix4x4 gunProjMatrix,
            float intensity,
            float vignette,
            float shotFlash,
            float muzzleGlow,
            float phase,
            bool suppressFog = true,
            float edgeStrength = 1.0f,
            float gunAlpha = -1f)
        {
            if (intensity <= 0.001f)
            {
                if (gunAlpha > 0.04f && gunParts != null && gunParts.Count > 0)
                    SetFirstPersonGun(gunParts, gunTexture, gunViewMatrix, gunProjMatrix, gunAlpha, muzzleGlow, phase);
                else
                    ClearNoirAim();
                return;
            }
            noirEnemyRenderers.Clear();
            if (enemyRenderers != null)
            {
                for (int i = 0; i < enemyRenderers.Count; i++)
                {
                    var r = enemyRenderers[i];
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                        noirEnemyRenderers.Add(r);
                }
            }
            noirGunParts.Clear();
            if (gunParts != null)
            {
                for (int i = 0; i < gunParts.Count; i++)
                {
                    if (gunParts[i].Mesh != null)
                        noirGunParts.Add(gunParts[i]);
                }
            }
            noirGunTexture = gunTexture;
            noirGunViewMatrix = gunViewMatrix;
            noirGunProjMatrix = gunProjMatrix;
            noirAimIntensity = Mathf.Clamp01(intensity);
            noirGunAlpha = gunAlpha >= 0f ? Mathf.Clamp01(gunAlpha) : noirAimIntensity;
            noirGunNoirStyle = true;
            noirAimVignette = Mathf.Clamp01(vignette);
            noirAimShotFlash = Mathf.Clamp01(shotFlash);
            noirAimMuzzleGlow = Mathf.Clamp01(muzzleGlow);
            noirAimPhase = phase;
            noirSuppressFog = suppressFog;
            noirAimEdgeStrength = Mathf.Clamp(edgeStrength, 0.2f, 2.0f);
        }

        /// <summary>Renders the first-person revolver viewmodel with its natural lit textures and NO Noir monochrome/X-ray filter.</summary>
        internal static void SetFirstPersonGun(
            List<NoirGunPart> gunParts,
            Texture gunTexture,
            Matrix4x4 gunViewMatrix,
            Matrix4x4 gunProjMatrix,
            float alpha,
            float muzzleGlow,
            float phase)
        {
            if (gunParts == null || gunParts.Count == 0 || alpha <= 0.04f)
            {
                ClearNoirAim();
                return;
            }
            noirEnemyRenderers.Clear();
            noirAimIntensity = 0f;
            noirAimVignette = 0f;
            noirAimShotFlash = 0f;
            noirSuppressFog = false;

            noirGunParts.Clear();
            for (int i = 0; i < gunParts.Count; i++)
                if (gunParts[i].Mesh != null)
                    noirGunParts.Add(gunParts[i]);

            noirGunTexture = gunTexture;
            noirGunViewMatrix = gunViewMatrix;
            noirGunProjMatrix = gunProjMatrix;
            noirGunAlpha = Mathf.Clamp01(alpha);
            noirGunNoirStyle = false;
            noirAimMuzzleGlow = Mathf.Clamp01(muzzleGlow);
            noirAimPhase = phase;
        }

        internal static void ClearNoirAim()
        {
            noirEnemyRenderers.Clear();
            noirGunParts.Clear();
            noirGunTexture = null;
            noirAimIntensity = 0f;
            noirGunAlpha = 0f;
            noirGunNoirStyle = true;
            noirAimVignette = 0f;
            noirAimShotFlash = 0f;
            noirAimMuzzleGlow = 0f;
            noirSuppressFog = false;
        }

        sealed class NoirAimPass : ScriptableRenderPass
        {
            readonly List<Renderer> enemyScratch = new List<Renderer>(32);
            readonly List<Material> matScratch = new List<Material>(8);
            readonly List<NoirGunPart> gunScratch = new List<NoirGunPart>(12);
            readonly List<MaterialPropertyBlock> gunPartMpbs = new List<MaterialPropertyBlock>(12);
            Texture lastGunTex;
            Material lastGunMat;

            sealed class XRayData
            {
                public List<Renderer> Renderers;
                public List<Material> MatScratch;
                public Material Material;
                public bool UseSceneDepth;
            }

            sealed class CompositeData
            {
                public TextureHandle Source;
                public TextureHandle XRayTex;
                public Material Material;
                public Vector4 Params;
                public Vector4 Extra;
            }

            sealed class GunViewmodelData
            {
                public List<NoirGunPart> Parts;
                public List<MaterialPropertyBlock> PartMpbs;
                public Texture DefaultTex;
                public Material Material;
                public Matrix4x4 GunView;
                public Matrix4x4 GunProj;
                public Matrix4x4 CamView;
                public Matrix4x4 CamProj;
                public Vector4 GunParams;
            }

            public Material Material;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasAnyNoirPass) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);
                float aspect = (float)w / h;

                TextureHandle gunTarget = resources.activeColorTexture;
                bool swappedColor = false;

                if (HasNoirAim)
                {
                    // 1. Collect active enemy renderers for X-ray / vivid-color pass.
                    enemyScratch.Clear();
                    for (int i = 0; i < noirEnemyRenderers.Count; i++)
                    {
                        var r = noirEnemyRenderers[i];
                        if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                            enemyScratch.Add(r);
                    }

                    TextureHandle xrayTex;
                    if (enemyScratch.Count > 0)
                    {
                        var xrayDesc = colorDesc;
                        xrayDesc.name = "_FbtNoirXRayTex";
                        xrayDesc.colorFormat = GraphicsFormat.R8G8B8A8_UNorm;
                        xrayDesc.depthBufferBits = DepthBits.None;
                        xrayDesc.msaaSamples = MSAASamples.None;
                        xrayDesc.bindTextureMS = false;
                        xrayDesc.clearBuffer = true;
                        xrayDesc.clearColor = Color.clear;
                        xrayDesc.filterMode = FilterMode.Bilinear;
                        xrayTex = renderGraph.CreateTexture(xrayDesc);

                        var depthDesc = colorDesc;
                        depthDesc.name = "_FbtNoirXRayDepth";
                        depthDesc.colorFormat = GraphicsFormat.None;
                        depthDesc.depthBufferBits = DepthBits.Depth24;
                        depthDesc.msaaSamples = MSAASamples.None;
                        depthDesc.bindTextureMS = false;
                        depthDesc.clearBuffer = true;
                        var xrayDepth = renderGraph.CreateTexture(depthDesc);

                        bool useSceneDepth = resources.cameraDepthTexture.IsValid();
                        using (var builder = renderGraph.AddRasterRenderPass<XRayData>("Fbt Noir XRay Enemies", out var data))
                        {
                            data.Renderers = enemyScratch;
                            data.MatScratch = matScratch;
                            data.Material = Material;
                            data.UseSceneDepth = useSceneDepth;
                            builder.SetRenderAttachment(xrayTex, 0, AccessFlags.Write);
                            builder.SetRenderAttachmentDepth(xrayDepth, AccessFlags.Write);
                            if (useSceneDepth)
                                builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                            builder.AllowGlobalStateModification(true);
                            builder.AllowPassCulling(false);
                            builder.SetRenderFunc(static (XRayData d, RasterGraphContext ctx) =>
                            {
                                ctx.cmd.SetGlobalFloat(IdNoirUseSceneDepth, d.UseSceneDepth ? 1f : 0f);
                                for (int i = 0; i < d.Renderers.Count; i++)
                                {
                                    var r = d.Renderers[i];
                                    if (r == null) continue;
                                    r.GetSharedMaterials(d.MatScratch);
                                    int subCount = Mathf.Max(1, d.MatScratch.Count);
                                    for (int s = 0; s < subCount; s++)
                                        ctx.cmd.DrawRenderer(r, d.Material, s, 0);
                                }
                            });
                        }
                    }
                    else
                    {
                        xrayTex = renderGraph.defaultResources.blackTexture;
                    }

                    // 2. Fullscreen noir monochrome + enemy color-pop / through-wall X-ray composite.
                    TextureHandle compositeSrc;
                    TextureHandle compositeDst;
                    if (!resources.isActiveTargetBackBuffer
                        && cameraData.resolveFinalTarget
                        && cameraData.renderType == CameraRenderType.Base
                        && resources.cameraColor.IsValid())
                    {
                        var srcDesc = renderGraph.GetTextureDesc(resources.cameraColor);
                        if (srcDesc.msaaSamples == MSAASamples.None && !srcDesc.bindTextureMS)
                        {
                            srcDesc.name = "_FbtNoirAimOut";
                            srcDesc.clearBuffer = false;
                            srcDesc.filterMode = FilterMode.Bilinear;
                            compositeSrc = resources.cameraColor;
                            compositeDst = renderGraph.CreateTexture(srcDesc);
                            swappedColor = true;
                        }
                        else
                        {
                            compositeSrc = default;
                            compositeDst = default;
                        }
                    }
                    else
                    {
                        compositeSrc = default;
                        compositeDst = default;
                    }

                    if (!swappedColor)
                    {
                        var copyDesc = colorDesc;
                        copyDesc.name = "_FbtNoirAimCopy";
                        copyDesc.depthBufferBits = DepthBits.None;
                        copyDesc.msaaSamples = MSAASamples.None;
                        copyDesc.bindTextureMS = false;
                        copyDesc.clearBuffer = false;
                        copyDesc.filterMode = FilterMode.Bilinear;
                        var copyTex = renderGraph.CreateTexture(copyDesc);
                        renderGraph.AddBlitPass(resources.activeColorTexture, copyTex, Vector2.one, Vector2.zero, passName: "Fbt Noir Aim Copy");
                        compositeSrc = copyTex;
                        compositeDst = resources.activeColorTexture;
                    }

                    using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Noir Aim Composite", out var data))
                    {
                        data.Source = compositeSrc;
                        data.XRayTex = xrayTex;
                        data.Material = Material;
                        data.Params = new Vector4(noirAimIntensity, noirAimVignette, noirAimShotFlash, noirAimPhase);
                        data.Extra = new Vector4(aspect, 1f / w, 1f / h, noirAimMuzzleGlow);
                        builder.UseTexture(compositeSrc, AccessFlags.Read);
                        builder.UseTexture(xrayTex, AccessFlags.Read);
                        builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                        builder.AllowGlobalStateModification(true);
                        builder.AllowPassCulling(false);
                        builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                        {
                            ctx.cmd.SetGlobalTexture(IdNoirXRayTex, d.XRayTex);
                            ctx.cmd.SetGlobalVector(IdNoirAimParams, d.Params);
                            ctx.cmd.SetGlobalVector(IdNoirAimExtra, d.Extra);
                            Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 1);
                        });
                    }
                    gunTarget = compositeDst;
                }

                // 3. Render first-person revolver viewmodel on top with dedicated depth & projection (never clips walls!).
                gunScratch.Clear();
                for (int i = 0; i < noirGunParts.Count; i++)
                    if (noirGunParts[i].Mesh != null) gunScratch.Add(noirGunParts[i]);

                if (gunScratch.Count > 0 && noirGunAlpha > 0.04f)
                {
                    var tex = noirGunTexture != null ? noirGunTexture : Texture2D.whiteTexture;
                    if (lastGunTex != tex || lastGunMat != Material)
                    {
                        Material.SetTexture(IdNoirGunTex, tex);
                        lastGunTex = tex;
                        lastGunMat = Material;
                    }

                    var gunTargetDesc = renderGraph.GetTextureDesc(gunTarget);
                    var vmDepthDesc = gunTargetDesc;
                    vmDepthDesc.name = "_FbtNoirGunDepth";
                    vmDepthDesc.colorFormat = GraphicsFormat.None;
                    vmDepthDesc.depthBufferBits = DepthBits.Depth24;
                    vmDepthDesc.msaaSamples = gunTargetDesc.msaaSamples;
                    vmDepthDesc.bindTextureMS = false;
                    vmDepthDesc.clearBuffer = true;
                    var vmDepth = renderGraph.CreateTexture(vmDepthDesc);

                    Matrix4x4 camView = cameraData.GetViewMatrix();
                    Matrix4x4 camProj = cameraData.GetProjectionMatrix();

                    while (gunPartMpbs.Count < gunScratch.Count)
                        gunPartMpbs.Add(new MaterialPropertyBlock());

                    using (var builder = renderGraph.AddRasterRenderPass<GunViewmodelData>("Fbt Revolver Viewmodel", out var data))
                    {
                        data.Parts = gunScratch;
                        data.PartMpbs = gunPartMpbs;
                        data.DefaultTex = tex;
                        data.Material = Material;
                        data.GunView = noirGunViewMatrix;
                        data.GunProj = noirGunProjMatrix;
                        data.CamView = camView;
                        data.CamProj = camProj;
                        data.GunParams = new Vector4(noirGunAlpha, noirAimMuzzleGlow, noirGunNoirStyle ? noirAimEdgeStrength : 0f, noirAimPhase);
                        builder.SetRenderAttachment(gunTarget, 0, AccessFlags.ReadWrite);
                        builder.SetRenderAttachmentDepth(vmDepth, AccessFlags.Write);
                        builder.AllowGlobalStateModification(true);
                        builder.AllowPassCulling(false);
                        builder.SetRenderFunc(static (GunViewmodelData d, RasterGraphContext ctx) =>
                        {
                            ctx.cmd.SetGlobalVector(IdNoirGunParams, d.GunParams);
                            ctx.cmd.SetViewProjectionMatrices(d.GunView, d.GunProj);
                            for (int i = 0; i < d.Parts.Count; i++)
                            {
                                var part = d.Parts[i];
                                if (part.Mesh == null) continue;
                                var mpb = d.PartMpbs[i];
                                mpb.SetTexture(IdNoirGunTex, part.Texture != null ? part.Texture : d.DefaultTex);
                                mpb.SetVector(IdNoirGunMatParams, part.MatParams.z > 0.001f ? part.MatParams : DefaultGunMatParams);
                                ctx.cmd.DrawMesh(part.Mesh, part.Matrix, d.Material, part.Submesh, 2, mpb);
                            }
                            ctx.cmd.SetViewProjectionMatrices(d.CamView, d.CamProj);
                        });
                    }
                }

                if (swappedColor)
                    resources.cameraColor = gunTarget;
            }
        }
    }
}
