using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace Fbt.View
{
    /// <summary>
    /// Renders a MOBA-style screen-space silhouette outline and subtle inner rim around the currently
    /// hovered unit (red for enemies, green for allies), plus surface status FX overlays (hit-flash,
    /// invulnerability, silence, stealth). Skips RenderGraph passes with zero cost when idle.
    /// </summary>
    public sealed partial class HoverOutlineRenderFeature : ScriptableRendererFeature
    {
        internal struct StatusDrawEntry
        {
            public Renderer[] Renderers;
            public Renderer Skip;
            public Color Fill;
            public Color Rim;
            public float RimPower;
            public int SubmeshLimit;
        }

        internal struct TranslucentDepthEntry
        {
            public Renderer[] Renderers;
            public Renderer Skip;
            public bool Chameleon;
        }

        internal struct GroundDecalEntry
        {
            public Vector3 Center;
            public float Diameter;
            public float Length;
            public float Height;
            public float YawDeg;
            public Texture Texture;
            public Color Tint;
            public bool Additive;
        }

        internal struct GroundDecalOccluderEntry
        {
            public Renderer[] Renderers;
            public Renderer Skip;
        }

        static readonly int IdHoverColor = Shader.PropertyToID("_HoverColor");
        static readonly int IdHoverTexelSize = Shader.PropertyToID("_HoverTexelSize");
        static readonly int IdHoverOutlineWidth = Shader.PropertyToID("_HoverOutlineWidth");
        static readonly int IdHoverUseDepth = Shader.PropertyToID("_HoverUseDepth");
        static readonly int IdStatusFillColor = Shader.PropertyToID("_StatusFillColor");
        static readonly int IdStatusRimColor = Shader.PropertyToID("_StatusRimColor");
        static readonly int IdStatusRimPower = Shader.PropertyToID("_StatusRimPower");
        static readonly int IdFowTex = Shader.PropertyToID("_FbtFowTex");
        static readonly int IdFowBounds = Shader.PropertyToID("_FbtFowBounds");
        static readonly int IdFowTexelSize = Shader.PropertyToID("_FbtFowTexelSize");
        static readonly int IdFowColor = Shader.PropertyToID("_FbtFowColor");
        static readonly int IdRendSpaceLine = Shader.PropertyToID("_RendSpaceLine");
        static readonly int IdRendSpaceParams = Shader.PropertyToID("_RendSpaceParams");
        static readonly int IdRendSpaceExtra = Shader.PropertyToID("_RendSpaceExtra");
        static readonly int IdChameleonBgTex = Shader.PropertyToID("_FbtChameleonBgTex");
        static readonly int IdChameleonBgScale = Shader.PropertyToID("_FbtChameleonBgScale");
        static readonly int IdGroundDecalTex = Shader.PropertyToID("_GroundDecalTex");
        static readonly int IdGroundDecalCenter = Shader.PropertyToID("_GroundDecalCenter");
        static readonly int IdGroundDecalAxes = Shader.PropertyToID("_GroundDecalAxes");
        static readonly int IdGroundDecalLength = Shader.PropertyToID("_GroundDecalLength");
        static readonly int IdGroundDecalTint = Shader.PropertyToID("_GroundDecalTint");
        static readonly int IdHeroInkTexelSize = Shader.PropertyToID("_HeroInkTexelSize");
        static readonly Vector4 FullBlitScaleBias = new Vector4(1f, 1f, 0f, 0f);

        static Renderer[] targetRenderers;
        static Renderer skipRenderer;
        static Color targetColor;
        static bool hasTarget;
        static readonly List<StatusDrawEntry> statusEntries = new List<StatusDrawEntry>(8);
        static readonly List<TranslucentDepthEntry> translucentEntries = new List<TranslucentDepthEntry>(8);
        static bool hasChameleonEntries;
        static readonly List<GroundDecalEntry> groundDecals = new List<GroundDecalEntry>(8);
        static readonly List<GroundDecalOccluderEntry> groundDecalOccluders = new List<GroundDecalOccluderEntry>(8);
        static bool requireHeroStencil;
        static Texture fowTexture;
        static Vector4 fowBounds;
        static Vector4 fowTexelSize;
        static Color fowColor;
        static bool hasFogOfWar;
        static int cachedHoverMaskR8 = -1;
        static Vector2 rendSpaceCenter = new Vector2(0.5f, 0.5f);
        static Vector2 rendSpaceDir = new Vector2(0.985f, -0.174f);
        static float rendSpaceIntensity;
        static float rendSpaceShear;
        static float rendSpaceGap;
        static float rendSpaceVignette;
        static float rendSpaceFlash;
        static float rendSpacePhase;

        [SerializeField] Shader outlineShader;
        [SerializeField, Range(1f, 5f)] float outlineWidth = 3.0f;

        Material material;
        Material noirAimMaterial;
        Material mangaDrawMaterial;
        Material mysticEyesMaterial;
        Material mansionEchoWaveMaterial;
        Material chromaticSeverMaterial;
        Material delusionDecayMaterial;
        Pass pass;
        TranslucentHeroPass translucentHeroPass;
        RendSpacePass rendSpacePass;
        SumiEPass sumiEPass;
        NoirAimPass noirAimPass;
        MangaDrawPass mangaDrawPass;
        MysticEyesPass mysticEyesPass;
        VoidMansionVeilPass voidMansionVeilPass;
        MansionHeartbeatEchoPass mansionHeartbeatEchoPass;
        ChromaticSeverPass chromaticSeverPass;
        DelusionDecayPass delusionDecayPass;

        internal static void SetTarget(Renderer[] renderers, Renderer skip, Color color)
        {
            if (renderers == null || renderers.Length == 0) { Clear(); return; }
            targetRenderers = renderers; skipRenderer = skip; targetColor = color; hasTarget = true;
        }

        internal static void Clear() { hasTarget = false; targetRenderers = null; skipRenderer = null; }

        internal static void SetStatusEntries(List<StatusDrawEntry> entries)
        {
            statusEntries.Clear();
            if (entries != null && entries.Count > 0) statusEntries.AddRange(entries);
        }

        internal static void ClearStatusEntries() => statusEntries.Clear();

        internal static void SetTranslucentEntries(List<TranslucentDepthEntry> entries)
        {
            translucentEntries.Clear();
            hasChameleonEntries = false;
            if (entries == null || entries.Count == 0) return;
            translucentEntries.AddRange(entries);
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Chameleon) { hasChameleonEntries = true; break; }
        }

        internal static void ClearTranslucentEntries() { translucentEntries.Clear(); hasChameleonEntries = false; }

        internal static void SetGroundDecals(List<GroundDecalEntry> decals, List<GroundDecalOccluderEntry> occluders, bool requireStencil = false)
        {
            groundDecals.Clear();
            groundDecalOccluders.Clear();
            requireHeroStencil = requireStencil;
            bool hasDecals = decals != null && decals.Count > 0;
            if (hasDecals) groundDecals.AddRange(decals);
            if ((hasDecals || requireStencil) && occluders != null && occluders.Count > 0)
                groundDecalOccluders.AddRange(occluders);
        }

        internal static void ClearGroundDecals() { groundDecals.Clear(); groundDecalOccluders.Clear(); requireHeroStencil = false; }

        internal static void SetFogOfWar(Texture tex, Vector4 bounds, Vector4 texelSize, Color color)
        {
            if (tex == null) { ClearFogOfWar(); return; }
            fowTexture = tex; fowBounds = bounds; fowTexelSize = texelSize; fowColor = color; hasFogOfWar = true;
        }

        internal static void ClearFogOfWar() { hasFogOfWar = false; fowTexture = null; }

        internal static void SetRendSpace(Vector2 centerViewport, Vector2 cutDirAspect, float intensity, float shear, float halfGap, float vignette, float flash, float phase)
        {
            if (intensity <= 0.001f) { ClearRendSpace(); return; }
            rendSpaceCenter = centerViewport;
            rendSpaceDir = cutDirAspect.sqrMagnitude > 1e-4f ? cutDirAspect.normalized : new Vector2(0.985f, -0.174f);
            rendSpaceIntensity = Mathf.Clamp01(intensity);
            rendSpaceShear = Mathf.Clamp(shear, 0f, 0.35f);
            rendSpaceGap = Mathf.Clamp(halfGap, 0f, 0.16f);
            rendSpaceVignette = Mathf.Clamp01(vignette);
            rendSpaceFlash = Mathf.Clamp01(flash);
            rendSpacePhase = phase;
        }

        internal static void ClearRendSpace() =>
            rendSpaceIntensity = rendSpaceShear = rendSpaceGap = rendSpaceVignette = rendSpaceFlash = 0f;

        internal static bool HasActiveTarget => hasTarget && targetRenderers != null && targetRenderers.Length > 0;
        internal static bool HasStatusEntries => statusEntries.Count > 0;
        internal static bool HasTranslucentEntries => translucentEntries.Count > 0;
        internal static bool HasGroundDecals => groundDecals.Count > 0 || (requireHeroStencil && groundDecalOccluders.Count > 0);
        internal static bool HasFogOfWar => hasFogOfWar && fowTexture != null;
        internal static bool HasRendSpace => rendSpaceIntensity > 0.001f;
        static bool SuppressesWorldOverlays => FollowCamera.BlackBackdropActive;

        sealed class Pass : ScriptableRenderPass
        {
            readonly ShaderTagId heroMaskTag = new ShaderTagId("FbtHeroMask");
            readonly List<Renderer> drawList = new List<Renderer>(8);
            readonly List<Material> matScratch = new List<Material>(8);
            readonly List<StatusDrawEntry> statusScratch = new List<StatusDrawEntry>(8);
            readonly List<Renderer> decalOccluderList = new List<Renderer>(16);
            readonly List<MaterialPropertyBlock> decalBlocks = new List<MaterialPropertyBlock>(8);
            Texture lastFowTex;
            Material lastFowMat;

            sealed class HeroInkMaskData
            {
                public RendererListHandle MaskList;
            }

            sealed class HeroInkData
            {
                public TextureHandle Mask;
                public Material Material;
                public Vector4 TexelSize;
            }

            sealed class GroundDecalsData
            {
                public List<Renderer> Occluders;
                public List<Material> MatScratch;
                public List<MaterialPropertyBlock> Blocks;
                public int DecalCount;
                public Material Material;
            }

            sealed class FogData
            {
                public Material Material;
                public Vector4 Bounds;
                public Vector4 TexelSize;
                public Color Color;
            }

            sealed class StatusData
            {
                public List<StatusDrawEntry> Entries;
                public List<Material> MatScratch;
                public Material Material;
                public bool UseDepth;
            }

            sealed class MaskData
            {
                public List<Renderer> Renderers;
                public List<Material> MatScratch;
                public Material Material;
                public bool UseDepth;
            }

            sealed class CompositeData
            {
                public TextureHandle Mask;
                public Material Material;
                public Color Color;
                public Vector4 TexelSize;
                public float OutlineWidth;
                public bool UseScissor;
                public Rect ScissorRect;
            }

            public Material Material;
            public float OutlineWidth = 3.0f;
            public bool DrawHeroInk;

            static bool TryComputeScissorRect(Camera cam, List<Renderer> renderers, int width, int height, int padPx, out Rect scissor)
            {
                Bounds wb = renderers[0].bounds;
                for (int i = 1; i < renderers.Count; i++)
                    wb.Encapsulate(renderers[i].bounds);

                Vector3 c = wb.center;
                Vector3 e = wb.extents;
                float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
                float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
                bool anyInFront = false;

                for (int mask = 0; mask < 8; mask++)
                {
                    Vector3 corner = new Vector3(
                        c.x + ((mask & 1) != 0 ? e.x : -e.x),
                        c.y + ((mask & 2) != 0 ? e.y : -e.y),
                        c.z + ((mask & 4) != 0 ? e.z : -e.z));
                    Vector3 sp = cam.WorldToViewportPoint(corner);
                    if (sp.z <= 0f)
                    {
                        scissor = default;
                        return false;
                    }
                    anyInFront = true;
                    float px = sp.x * width;
                    float py = sp.y * height;
                    if (px < minX) minX = px;
                    if (px > maxX) maxX = px;
                    if (py < minY) minY = py;
                    if (py > maxY) maxY = py;
                }

                if (!anyInFront)
                {
                    scissor = default;
                    return false;
                }

                int x0 = Mathf.Clamp(Mathf.FloorToInt(minX) - padPx, 0, width);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(minY) - padPx, 0, height);
                int x1 = Mathf.Clamp(Mathf.CeilToInt(maxX) + padPx, 0, width);
                int y1 = Mathf.Clamp(Mathf.CeilToInt(maxY) + padPx, 0, height);
                scissor = new Rect(x0, y0, Mathf.Max(0, x1 - x0), Mathf.Max(0, y1 - y0));
                return true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                if (DrawHeroInk && resources.cameraDepthTexture.IsValid() && resources.activeDepthTexture.IsValid())
                    RecordHeroInkPass(renderGraph, frameData.Get<UniversalRenderingData>(), frameData.Get<UniversalCameraData>(), resources);

                bool voidStencilOnly = SuppressesWorldOverlays && HasVoidMansionVeil;
                if ((!SuppressesWorldOverlays || voidStencilOnly) && HasGroundDecals
                    && resources.cameraDepthTexture.IsValid() && resources.activeDepthTexture.IsValid())
                    RecordGroundDecalsPass(renderGraph, resources, stencilOnly: voidStencilOnly);

                if (!SuppressesWorldOverlays && HasFogOfWar && !SuppressesFogOfWar && resources.cameraDepthTexture.IsValid())
                    RecordFogPass(renderGraph, resources);

                if (statusEntries.Count > 0)
                    RecordStatusPass(renderGraph, resources);

                if (!SuppressesWorldOverlays && hasTarget && targetRenderers != null)
                    RecordHoverPasses(renderGraph, frameData.Get<UniversalCameraData>(), resources);
            }

            void RecordHeroInkPass(
                RenderGraph renderGraph,
                UniversalRenderingData renderingData,
                UniversalCameraData cameraData,
                UniversalResourceData resources)
            {
                var camDesc = cameraData.cameraTargetDescriptor;
                int w = Mathf.Max(1, camDesc.width);
                int h = Mathf.Max(1, camDesc.height);

                if (cachedHoverMaskR8 < 0)
                    cachedHoverMaskR8 = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Render) ? 1 : 0;

                var maskDesc = camDesc;
                maskDesc.depthBufferBits = 0;
                maskDesc.bindMS = false;
                maskDesc.graphicsFormat = cachedHoverMaskR8 != 0
                    ? GraphicsFormat.R8_UNorm
                    : GraphicsFormat.R8G8B8A8_UNorm;
                var heroMaskTex = UniversalRenderer.CreateRenderGraphTexture(
                    renderGraph, maskDesc, "_FbtHeroInkMask", true, FilterMode.Bilinear);

                var maskListDesc = new RendererListDesc(heroMaskTag, renderingData.cullResults, cameraData.camera)
                {
                    renderQueueRange = RenderQueueRange.opaque,
                    sortingCriteria = SortingCriteria.CommonOpaque,
                };
                var maskList = renderGraph.CreateRendererList(maskListDesc);

                using (var maskBuilder = renderGraph.AddRasterRenderPass<HeroInkMaskData>("Fbt Hero Ink Mask", out var md))
                {
                    md.MaskList = maskList;
                    maskBuilder.UseRendererList(maskList);
                    maskBuilder.SetRenderAttachment(heroMaskTex, 0, AccessFlags.Write);
                    maskBuilder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    maskBuilder.AllowPassCulling(false);
                    maskBuilder.SetRenderFunc(static (HeroInkMaskData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.ClearRenderTarget(false, true, Color.clear);
                        ctx.cmd.DrawRendererList(d.MaskList);
                    });
                }

                using (var builder = renderGraph.AddRasterRenderPass<HeroInkData>("Fbt Hero Character Ink", out var data))
                {
                    data.Mask = heroMaskTex;
                    data.Material = Material;
                    data.TexelSize = new Vector4(1f / w, 1f / h, w, h);
                    builder.UseTexture(heroMaskTex, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (HeroInkData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdHeroInkTexelSize, d.TexelSize);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 10, MeshTopology.Triangles, 3, 1);
                        Blitter.BlitTexture(ctx.cmd, d.Mask, FullBlitScaleBias, d.Material, 11);
                    });
                }
            }

            void RecordGroundDecalsPass(RenderGraph renderGraph, UniversalResourceData resources, bool stencilOnly = false)
            {
                const float OccluderProjectionPadXZ = 1.5f;
                const float OccluderProjectionPadY = 2.5f;

                int decalCount = 0;
                float minX = float.PositiveInfinity, minY = float.PositiveInfinity, minZ = float.PositiveInfinity;
                float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity, maxZ = float.NegativeInfinity;
                if (!stencilOnly)
                for (int i = 0; i < groundDecals.Count; i++)
                {
                    var e = groundDecals[i];
                    if (e.Texture == null || e.Diameter <= 0.01f || e.Height <= 0.01f || e.Tint.a <= 0.002f) continue;
                    if (decalCount >= decalBlocks.Count) decalBlocks.Add(new MaterialPropertyBlock());
                    var block = decalBlocks[decalCount];
                    block.Clear();
                    float yawRad = e.YawDeg * Mathf.Deg2Rad;
                    float cosYaw = Mathf.Cos(yawRad);
                    float sinYaw = -Mathf.Sin(yawRad);
                    float length = e.Length > 0.01f ? e.Length : e.Diameter;
                    block.SetTexture(IdGroundDecalTex, e.Texture);
                    block.SetVector(IdGroundDecalCenter, new Vector4(e.Center.x, e.Center.y, e.Center.z, e.Diameter));
                    block.SetVector(IdGroundDecalAxes, new Vector4(cosYaw, sinYaw, e.Height, e.Additive ? 1f : 0f));
                    block.SetFloat(IdGroundDecalLength, length);
                    block.SetColor(IdGroundDecalTint, e.Tint);

                    float halfX = 0.5f * (Mathf.Abs(cosYaw) * e.Diameter + Mathf.Abs(sinYaw) * length) + OccluderProjectionPadXZ;
                    float halfZ = 0.5f * (Mathf.Abs(sinYaw) * e.Diameter + Mathf.Abs(cosYaw) * length) + OccluderProjectionPadXZ;
                    float halfY = 0.5f * e.Height + OccluderProjectionPadY;
                    float x0 = e.Center.x - halfX, x1 = e.Center.x + halfX;
                    float y0 = e.Center.y - halfY, y1 = e.Center.y + halfY;
                    float z0 = e.Center.z - halfZ, z1 = e.Center.z + halfZ;
                    if (x0 < minX) minX = x0;
                    if (x1 > maxX) maxX = x1;
                    if (y0 < minY) minY = y0;
                    if (y1 > maxY) maxY = y1;
                    if (z0 < minZ) minZ = z0;
                    if (z1 > maxZ) maxZ = z1;
                    decalCount++;
                }
                bool writeAllOccluders = requireHeroStencil;
                if (decalCount == 0 && !writeAllOccluders) return;

                decalOccluderList.Clear();
                for (int i = 0; i < groundDecalOccluders.Count; i++)
                {
                    var entry = groundDecalOccluders[i];
                    if (entry.Renderers == null) continue;
                    for (int rIdx = 0; rIdx < entry.Renderers.Length; rIdx++)
                    {
                        var r = entry.Renderers[rIdx];
                        if (r == null || r == entry.Skip || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                        if (!writeAllOccluders)
                        {
                            var rb = r.bounds;
                            var rMin = rb.min;
                            var rMax = rb.max;
                            if (rMax.x < minX || rMin.x > maxX || rMax.y < minY || rMin.y > maxY || rMax.z < minZ || rMin.z > maxZ)
                                continue;
                        }
                        decalOccluderList.Add(r);
                    }
                }
                if (decalCount == 0 && decalOccluderList.Count == 0) return;

                using (var builder = renderGraph.AddRasterRenderPass<GroundDecalsData>("Fbt Ground Decals", out var data))
                {
                    data.Occluders = decalOccluderList;
                    data.MatScratch = matScratch;
                    data.Blocks = decalBlocks;
                    data.DecalCount = decalCount;
                    data.Material = Material;
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((GroundDecalsData d, RasterGraphContext ctx) =>
                    {
                        for (int i = 0; i < d.Occluders.Count; i++)
                        {
                            var r = d.Occluders[i];
                            if (r == null) continue;
                            r.GetSharedMaterials(d.MatScratch);
                            int subCount = Mathf.Max(1, d.MatScratch.Count);
                            for (int s = 0; s < subCount; s++)
                                ctx.cmd.DrawRenderer(r, d.Material, s, 6);
                        }
                        for (int i = 0; i < d.DecalCount; i++)
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 7, MeshTopology.Triangles, 36, 1, d.Blocks[i]);
                    });
                }
            }

            void RecordFogPass(RenderGraph renderGraph, UniversalResourceData resources)
            {
                if (lastFowTex != fowTexture || lastFowMat != Material)
                {
                    Material.SetTexture(IdFowTex, fowTexture);
                    lastFowTex = fowTexture;
                    lastFowMat = Material;
                }
                using (var builder = renderGraph.AddRasterRenderPass<FogData>("Fbt Fog Of War", out var data))
                {
                    data.Material = Material;
                    data.Bounds = fowBounds;
                    data.TexelSize = fowTexelSize;
                    data.Color = fowColor;
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((FogData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdFowBounds, d.Bounds);
                        ctx.cmd.SetGlobalVector(IdFowTexelSize, d.TexelSize);
                        ctx.cmd.SetGlobalColor(IdFowColor, d.Color);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 3, MeshTopology.Triangles, 3, 1);
                    });
                }
            }

            void RecordStatusPass(RenderGraph renderGraph, UniversalResourceData resources)
            {
                statusScratch.Clear();
                for (int i = 0; i < statusEntries.Count; i++)
                {
                    var entry = statusEntries[i];
                    if (entry.Renderers == null) continue;
                    bool anyVisible = false;
                    for (int rIdx = 0; rIdx < entry.Renderers.Length; rIdx++)
                    {
                        var r = entry.Renderers[rIdx];
                        if (r != null && r != entry.Skip && r.enabled && r.gameObject.activeInHierarchy)
                        {
                            anyVisible = true;
                            break;
                        }
                    }
                    if (anyVisible) statusScratch.Add(entry);
                }
                if (statusScratch.Count == 0) return;

                bool useActiveDepth = resources.activeDepthTexture.IsValid();
                bool useSampleDepth = !useActiveDepth && resources.cameraDepthTexture.IsValid();
                using (var builder = renderGraph.AddRasterRenderPass<StatusData>("Fbt Unit Status FX", out var data))
                {
                    data.Entries = statusScratch;
                    data.MatScratch = matScratch;
                    data.Material = Material;
                    data.UseDepth = useSampleDepth;
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    if (useActiveDepth)
                        builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    else if (useSampleDepth)
                        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((StatusData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalFloat(IdHoverUseDepth, d.UseDepth ? 1f : 0f);
                        for (int i = 0; i < d.Entries.Count; i++)
                        {
                            var entry = d.Entries[i];
                            if (entry.Renderers == null) continue;
                            ctx.cmd.SetGlobalColor(IdStatusFillColor, entry.Fill);
                            ctx.cmd.SetGlobalColor(IdStatusRimColor, entry.Rim);
                            ctx.cmd.SetGlobalFloat(IdStatusRimPower, entry.RimPower);
                            for (int rIdx = 0; rIdx < entry.Renderers.Length; rIdx++)
                            {
                                var r = entry.Renderers[rIdx];
                                if (r == null || r == entry.Skip || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                                r.GetSharedMaterials(d.MatScratch);
                                int subCount = Mathf.Max(1, d.MatScratch.Count);
                                if (entry.SubmeshLimit > 0 && entry.SubmeshLimit < subCount) subCount = entry.SubmeshLimit;
                                for (int s = 0; s < subCount; s++)
                                    ctx.cmd.DrawRenderer(r, d.Material, s, 2);
                            }
                        }
                    });
                }
            }

            void RecordHoverPasses(RenderGraph renderGraph, UniversalCameraData cameraData, UniversalResourceData resources)
            {
                drawList.Clear();
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    var r = targetRenderers[i];
                    if (r != null && r != skipRenderer && r.enabled && r.gameObject.activeInHierarchy)
                        drawList.Add(r);
                }
                if (drawList.Count == 0) return;

                int rtW = Mathf.Max(1, cameraData.cameraTargetDescriptor.width);
                int rtH = Mathf.Max(1, cameraData.cameraTargetDescriptor.height);
                float scaledWidth = OutlineWidth * Mathf.Clamp(rtH / 1080f, 0.75f, 1.75f);
                int padPx = Mathf.CeilToInt(scaledWidth) + 6;

                Rect scissorRect = default;
                bool hasScissor = cameraData.camera != null
                    && TryComputeScissorRect(cameraData.camera, drawList, rtW, rtH, padPx, out scissorRect);
                if (hasScissor && (scissorRect.width <= 0f || scissorRect.height <= 0f))
                    return;

                var desc = cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                desc.bindMS = false;
                if (cachedHoverMaskR8 < 0)
                    cachedHoverMaskR8 = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Render) ? 1 : 0;
                desc.graphicsFormat = cachedHoverMaskR8 != 0
                    ? GraphicsFormat.R8_UNorm
                    : GraphicsFormat.R8G8B8A8_UNorm;

                var maskTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_FbtHoverMask", true, FilterMode.Bilinear);
                bool useDepth = resources.cameraDepthTexture.IsValid();

                using (var builder = renderGraph.AddRasterRenderPass<MaskData>("Fbt Hover Mask", out var data))
                {
                    data.Renderers = drawList;
                    data.MatScratch = matScratch;
                    data.Material = Material;
                    data.UseDepth = useDepth;
                    builder.SetRenderAttachment(maskTex, 0, AccessFlags.Write);
                    if (useDepth)
                        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((MaskData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalFloat(IdHoverUseDepth, d.UseDepth ? 1f : 0f);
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

                float w = rtW;
                float h = rtH;

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Hover Outline", out var data))
                {
                    data.Mask = maskTex;
                    data.Material = Material;
                    data.Color = targetColor;
                    data.TexelSize = new Vector4(1f / w, 1f / h, w, h);
                    data.OutlineWidth = scaledWidth;
                    data.UseScissor = hasScissor;
                    data.ScissorRect = scissorRect;
                    builder.UseTexture(maskTex, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalColor(IdHoverColor, d.Color);
                        ctx.cmd.SetGlobalVector(IdHoverTexelSize, d.TexelSize);
                        ctx.cmd.SetGlobalFloat(IdHoverOutlineWidth, d.OutlineWidth);
                        if (d.UseScissor) ctx.cmd.EnableScissorRect(d.ScissorRect);
                        Blitter.BlitTexture(ctx.cmd, d.Mask, FullBlitScaleBias, d.Material, 1);
                        if (d.UseScissor) ctx.cmd.DisableScissorRect();
                    });
                }
            }
        }

        /// <summary>
        /// Draws translucent heroes (<c>Fbt/HeroTranslucent</c>) right after RenderTransparents (skybox,
        /// water, selection rings) and before VfxRenderFeature: writes whole-unit depth first, then shades
        /// the outer silhouette once per pixel with full URP PBR lighting and shadows.
        /// </summary>
        sealed class TranslucentHeroPass : ScriptableRenderPass
        {
            readonly ShaderTagId depthTag = new ShaderTagId("FbtHeroDepthPrepass");
            readonly ShaderTagId colorTag = new ShaderTagId("FbtHeroTranslucent");

            sealed class HeroData
            {
                public RendererListHandle DepthList;
                public RendererListHandle ColorList;
                public TextureHandle ChameleonBg;
                public bool HasChameleon;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (!HasTranslucentEntries) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid() || !resources.activeDepthTexture.IsValid()) return;

                var renderingData = frameData.Get<UniversalRenderingData>();
                var cameraData = frameData.Get<UniversalCameraData>();

                TextureHandle chameleonBg = default;
                if (hasChameleonEntries)
                {
                    var desc = cameraData.cameraTargetDescriptor;
                    desc.depthBufferBits = 0;
                    desc.msaaSamples = 1;
                    desc.bindMS = false;
                    chameleonBg = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_FbtChameleonBgTex", false, FilterMode.Bilinear);

                    using (var copyBuilder = renderGraph.AddBlitPass(resources.activeColorTexture, chameleonBg, Vector2.one, Vector2.zero,
                        returnBuilder: true, passName: "Fbt Chameleon Scene Copy"))
                    {
                        copyBuilder.SetGlobalTextureAfterPass(chameleonBg, IdChameleonBgTex);
                    }
                }

                var depthDesc = new RendererListDesc(depthTag, renderingData.cullResults, cameraData.camera)
                {
                    renderQueueRange = RenderQueueRange.transparent,
                    sortingCriteria = SortingCriteria.CommonOpaque,
                };
                var colorDesc = new RendererListDesc(colorTag, renderingData.cullResults, cameraData.camera)
                {
                    renderQueueRange = RenderQueueRange.transparent,
                    sortingCriteria = SortingCriteria.CommonTransparent,
                    rendererConfiguration = PerObjectData.LightProbe | PerObjectData.LightData
                        | PerObjectData.LightIndices | PerObjectData.ReflectionProbes,
                };

                var depthList = renderGraph.CreateRendererList(depthDesc);
                var colorList = renderGraph.CreateRendererList(colorDesc);

                using (var builder = renderGraph.AddRasterRenderPass<HeroData>("Fbt Translucent Heroes", out var data))
                {
                    data.DepthList = depthList;
                    data.ColorList = colorList;
                    data.ChameleonBg = chameleonBg;
                    data.HasChameleon = hasChameleonEntries && chameleonBg.IsValid();
                    builder.UseRendererList(depthList);
                    builder.UseRendererList(colorList);
                    builder.UseAllGlobalTextures(true);
                    if (data.HasChameleon)
                    {
                        builder.UseTexture(chameleonBg, AccessFlags.Read);
                        builder.AllowGlobalStateModification(true);
                    }
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((HeroData d, RasterGraphContext ctx) =>
                    {
                        if (d.HasChameleon)
                        {
                            RTHandle bg = d.ChameleonBg;
                            Vector4 bgScale = bg != null && bg.useScaling
                                ? new Vector4(bg.rtHandleProperties.rtHandleScale.x, bg.rtHandleProperties.rtHandleScale.y, 0f, 0f)
                                : new Vector4(1f, 1f, 0f, 0f);
                            ctx.cmd.SetGlobalVector(IdChameleonBgScale, bgScale);
                        }
                        ctx.cmd.DrawRendererList(d.DepthList);
                        ctx.cmd.DrawRendererList(d.ColorList);
                    });
                }
            }
        }

        sealed class ColorCopyPassData
        {
            public TextureHandle Source;
        }

        static bool RecordColorSwapOrCopy(
            RenderGraph renderGraph,
            UniversalResourceData resources,
            UniversalCameraData cameraData,
            string outTextureName,
            string copyTextureName,
            string copyPassName,
            out TextureHandle compositeSrc,
            out TextureHandle compositeDst)
        {
            if (!resources.isActiveTargetBackBuffer
                && cameraData.resolveFinalTarget
                && cameraData.renderType == CameraRenderType.Base
                && resources.cameraColor.IsValid())
            {
                var srcDesc = renderGraph.GetTextureDesc(resources.cameraColor);
                if (srcDesc.msaaSamples == MSAASamples.None && !srcDesc.bindTextureMS)
                {
                    srcDesc.name = outTextureName;
                    srcDesc.depthBufferBits = DepthBits.None;
                    srcDesc.clearBuffer = false;
                    srcDesc.filterMode = FilterMode.Bilinear;
                    compositeSrc = resources.cameraColor;
                    compositeDst = renderGraph.CreateTexture(srcDesc);
                    return true;
                }
            }

            var copyDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
            copyDesc.name = copyTextureName;
            copyDesc.depthBufferBits = DepthBits.None;
            copyDesc.msaaSamples = MSAASamples.None;
            copyDesc.bindTextureMS = false;
            copyDesc.clearBuffer = false;
            copyDesc.filterMode = FilterMode.Bilinear;
            var copyTex = renderGraph.CreateTexture(copyDesc);

            using (var builder = renderGraph.AddRasterRenderPass<ColorCopyPassData>(copyPassName, out var data))
            {
                data.Source = resources.activeColorTexture;
                builder.UseTexture(data.Source, AccessFlags.Read);
                builder.SetRenderAttachment(copyTex, 0, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (ColorCopyPassData d, RasterGraphContext ctx) =>
                {
                    Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, 0, false);
                });
            }

            compositeSrc = copyTex;
            compositeDst = resources.activeColorTexture;
            return false;
        }

        sealed class RendSpacePass : ScriptableRenderPass
        {
            sealed class CompositeData
            {
                public TextureHandle Source;
                public Material Material;
                public Vector4 Line;
                public Vector4 Params;
                public Vector4 Extra;
            }

            public Material Material;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasRendSpace) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                float aspect = colorDesc.height > 0 ? (float)colorDesc.width / colorDesc.height : 16f / 9f;

                bool swappedColor = RecordColorSwapOrCopy(
                    renderGraph, resources, cameraData,
                    "_FbtRendSpaceOut", "_FbtRendSpaceCopy", "Fbt RendSpace Copy",
                    out var compositeSrc, out var compositeDst);

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt RendSpace Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Material = Material;
                    data.Line = new Vector4(rendSpaceCenter.x, rendSpaceCenter.y, rendSpaceDir.x, rendSpaceDir.y);
                    data.Params = new Vector4(rendSpaceIntensity, rendSpaceShear, rendSpaceGap, rendSpaceVignette);
                    data.Extra = new Vector4(rendSpaceFlash, aspect, rendSpacePhase, 0f);
                    builder.UseTexture(compositeSrc, AccessFlags.Read);
                    builder.SetRenderAttachment(compositeDst, 0, AccessFlags.Write);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(IdRendSpaceLine, d.Line);
                        ctx.cmd.SetGlobalVector(IdRendSpaceParams, d.Params);
                        ctx.cmd.SetGlobalVector(IdRendSpaceExtra, d.Extra);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 5);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }

        public override void Create()
        {
            if (outlineShader == null) outlineShader = Shader.Find("Fbt/HoverOutline");
            if (outlineShader != null && material == null)
                material = CoreUtils.CreateEngineMaterial(outlineShader);
            pass = new Pass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques,
                Material = material,
                OutlineWidth = outlineWidth,
            };
            translucentHeroPass = new TranslucentHeroPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents,
            };
            rendSpacePass = new RendSpacePass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 2,
                requiresIntermediateTexture = true,
                Material = material,
            };
            sumiEPass = new SumiEPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 2,
                requiresIntermediateTexture = true,
                Material = material,
            };
            var noirShader = Resources.Load<Shader>("NoirAim") ?? Shader.Find("Fbt/NoirAim");
            if (noirShader != null && noirAimMaterial == null)
                noirAimMaterial = CoreUtils.CreateEngineMaterial(noirShader);
            noirAimPass = new NoirAimPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 2,
                requiresIntermediateTexture = true,
                Material = noirAimMaterial,
            };
            var mangaShader = Resources.Load<Shader>("MangaDraw") ?? Shader.Find("Fbt/MangaDraw");
            if (mangaShader != null && mangaDrawMaterial == null)
                mangaDrawMaterial = CoreUtils.CreateEngineMaterial(mangaShader);
            mangaDrawPass = new MangaDrawPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 2,
                requiresIntermediateTexture = true,
                Material = mangaDrawMaterial,
            };
            var mysticShader = Resources.Load<Shader>("MysticEyes") ?? Shader.Find("Fbt/MysticEyes");
            if (mysticShader != null && mysticEyesMaterial == null)
                mysticEyesMaterial = CoreUtils.CreateEngineMaterial(mysticShader);
            mysticEyesPass = new MysticEyesPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 2,
                requiresIntermediateTexture = true,
                Material = mysticEyesMaterial,
            };
            voidMansionVeilPass = new VoidMansionVeilPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques + 1,
                Material = mysticEyesMaterial,
            };
            var echoShader = Resources.Load<Shader>("MansionHeartbeatEcho") ?? Shader.Find("Fbt/MansionHeartbeatEcho");
            if (echoShader != null && mansionEchoWaveMaterial == null)
                mansionEchoWaveMaterial = CoreUtils.CreateEngineMaterial(echoShader);
            mansionHeartbeatEchoPass = new MansionHeartbeatEchoPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 3,
                WaveMaterial = mansionEchoWaveMaterial,
            };
            var chromaticShader = Resources.Load<Shader>("ChromaticSever") ?? Shader.Find("Fbt/ChromaticSever");
            if (chromaticShader != null && chromaticSeverMaterial == null)
                chromaticSeverMaterial = CoreUtils.CreateEngineMaterial(chromaticShader);
            chromaticSeverPass = new ChromaticSeverPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 4,
                requiresIntermediateTexture = true,
                Material = chromaticSeverMaterial,
            };
            var delusionDecayShader = Resources.Load<Shader>("DelusionDecay") ?? Shader.Find("Fbt/DelusionDecay");
            if (delusionDecayShader != null && delusionDecayMaterial == null)
                delusionDecayMaterial = CoreUtils.CreateEngineMaterial(delusionDecayShader);
            delusionDecayPass = new DelusionDecayPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 5,
                requiresIntermediateTexture = true,
                Material = delusionDecayMaterial,
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            bool runVoidMansionVeil = HasVoidMansionVeil || HasMansionEventAtmosphere;
            bool runHeroInk = !HasSumiE && !HasAnyNoirPass && !HasMangaDraw;
            bool runOpaquePass = runHeroInk
                || (!SuppressesWorldOverlays && ((HasFogOfWar && !SuppressesFogOfWar) || HasActiveTarget || HasGroundDecals))
                || (runVoidMansionVeil && HasGroundDecals)
                || HasStatusEntries;
            bool runTranslucentHeroes = HasTranslucentEntries;
            bool runRendSpace = HasRendSpace;
            bool runSumiE = HasSumiE;
            bool runNoirAim = HasAnyNoirPass;
            bool runMangaDraw = HasMangaDraw;
            bool runMysticEyes = HasMysticEyes;
            bool runMansionEchoes = !SuppressesWorldOverlays && HasMansionHeartbeatEchoes;
            bool runChromaticSever = HasChromaticSever;
            bool runDelusionDecay = HasDelusionDecay;
            if (!runOpaquePass && !runVoidMansionVeil && !runTranslucentHeroes && !runRendSpace && !runSumiE && !runNoirAim && !runMangaDraw && !runMysticEyes && !runMansionEchoes && !runChromaticSever && !runDelusionDecay) return;
            if (renderingData.cameraData.cameraType != CameraType.Game) return;
            if (renderingData.cameraData.renderType != CameraRenderType.Base) return;
            if (runOpaquePass || runRendSpace || runSumiE)
            {
                if (material == null)
                {
                    if (outlineShader == null) outlineShader = Shader.Find("Fbt/HoverOutline");
                    if (outlineShader != null) material = CoreUtils.CreateEngineMaterial(outlineShader);
                }
            }
            if (runNoirAim && noirAimMaterial == null)
            {
                var noirShader = Resources.Load<Shader>("NoirAim") ?? Shader.Find("Fbt/NoirAim");
                if (noirShader != null) noirAimMaterial = CoreUtils.CreateEngineMaterial(noirShader);
            }
            if (runMangaDraw && mangaDrawMaterial == null)
            {
                var mangaShader = Resources.Load<Shader>("MangaDraw") ?? Shader.Find("Fbt/MangaDraw");
                if (mangaShader != null) mangaDrawMaterial = CoreUtils.CreateEngineMaterial(mangaShader);
            }
            if ((runMysticEyes || runVoidMansionVeil) && mysticEyesMaterial == null)
            {
                var mysticShader = Resources.Load<Shader>("MysticEyes") ?? Shader.Find("Fbt/MysticEyes");
                if (mysticShader != null) mysticEyesMaterial = CoreUtils.CreateEngineMaterial(mysticShader);
            }
            if (runMansionEchoes && mansionEchoWaveMaterial == null)
            {
                var echoShader = Resources.Load<Shader>("MansionHeartbeatEcho") ?? Shader.Find("Fbt/MansionHeartbeatEcho");
                if (echoShader != null) mansionEchoWaveMaterial = CoreUtils.CreateEngineMaterial(echoShader);
            }
            if (runChromaticSever && chromaticSeverMaterial == null)
            {
                var chromaticShader = Resources.Load<Shader>("ChromaticSever") ?? Shader.Find("Fbt/ChromaticSever");
                if (chromaticShader != null) chromaticSeverMaterial = CoreUtils.CreateEngineMaterial(chromaticShader);
            }
            if (runDelusionDecay && delusionDecayMaterial == null)
            {
                var delusionDecayShader = Resources.Load<Shader>("DelusionDecay") ?? Shader.Find("Fbt/DelusionDecay");
                if (delusionDecayShader != null) delusionDecayMaterial = CoreUtils.CreateEngineMaterial(delusionDecayShader);
            }
            if (runOpaquePass && material != null)
            {
                pass.Material = material;
                pass.OutlineWidth = outlineWidth;
                pass.DrawHeroInk = runHeroInk;
                pass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(pass);
            }
            if (runVoidMansionVeil && mysticEyesMaterial != null)
            {
                voidMansionVeilPass.Material = mysticEyesMaterial;
                voidMansionVeilPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(voidMansionVeilPass);
            }
            if (runTranslucentHeroes)
                renderer.EnqueuePass(translucentHeroPass);
            if (runRendSpace && material != null)
            {
                rendSpacePass.Material = material;
                renderer.EnqueuePass(rendSpacePass);
            }
            if (runSumiE && material != null)
            {
                sumiEPass.Material = material;
                renderer.EnqueuePass(sumiEPass);
            }
            if (runNoirAim && noirAimMaterial != null)
            {
                noirAimPass.Material = noirAimMaterial;
                noirAimPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(noirAimPass);
            }
            if (runMangaDraw && mangaDrawMaterial != null)
            {
                mangaDrawPass.Material = mangaDrawMaterial;
                mangaDrawPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(mangaDrawPass);
            }
            if (runMysticEyes && mysticEyesMaterial != null)
            {
                mysticEyesPass.Material = mysticEyesMaterial;
                mysticEyesPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(mysticEyesPass);
            }
            if (runMansionEchoes && mansionEchoWaveMaterial != null)
            {
                mansionHeartbeatEchoPass.WaveMaterial = mansionEchoWaveMaterial;
                renderer.EnqueuePass(mansionHeartbeatEchoPass);
            }
            if (runChromaticSever && chromaticSeverMaterial != null)
            {
                chromaticSeverPass.Material = chromaticSeverMaterial;
                renderer.EnqueuePass(chromaticSeverPass);
            }
            if (runDelusionDecay && delusionDecayMaterial != null)
            {
                delusionDecayPass.Material = delusionDecayMaterial;
                renderer.EnqueuePass(delusionDecayPass);
            }
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
            CoreUtils.Destroy(noirAimMaterial);
            noirAimMaterial = null;
            CoreUtils.Destroy(mangaDrawMaterial);
            mangaDrawMaterial = null;
            CoreUtils.Destroy(mysticEyesMaterial);
            mysticEyesMaterial = null;
            CoreUtils.Destroy(mansionEchoWaveMaterial);
            mansionEchoWaveMaterial = null;
            CoreUtils.Destroy(chromaticSeverMaterial);
            chromaticSeverMaterial = null;
            CoreUtils.Destroy(delusionDecayMaterial);
            delusionDecayMaterial = null;
            DisposeMysticEyesResources();
        }
    }
}
