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
        static readonly int IdMysticEyesParams = Shader.PropertyToID("_MysticEyesParams");
        static readonly int IdMysticEyesFocus = Shader.PropertyToID("_MysticEyesFocus");
        static readonly int IdMysticEyesTexel = Shader.PropertyToID("_MysticEyesTexel");
        static readonly int IdMysticEyesPulse = Shader.PropertyToID("_MysticEyesPulse");
        static readonly int IdMysticEyesSchizo = Shader.PropertyToID("_MysticEyesSchizo");
        static readonly int IdMysticEyesVoronoiTex = Shader.PropertyToID("_MysticEyesVoronoiTex");

        static readonly int IdVoidVeilParams = Shader.PropertyToID("_VoidVeilParams");
        static readonly int IdVoidVeilFocus = Shader.PropertyToID("_VoidVeilFocus");
        static readonly int IdVoidVeilExit = Shader.PropertyToID("_VoidVeilExit");
        static readonly int IdVoidVeilTexel = Shader.PropertyToID("_VoidVeilTexel");
        static readonly int IdMansionEventParams = Shader.PropertyToID("_MansionEventParams");
        static readonly int IdMansionEventCenter = Shader.PropertyToID("_MansionEventCenter");
        static readonly int IdEchoParams = Shader.PropertyToID("_EchoParams");
        static readonly int IdEchoOrigin = Shader.PropertyToID("_EchoOrigin");
        static readonly int IdWaveCenter = Shader.PropertyToID("_WaveCenter");
        static readonly int IdWaveProgress = Shader.PropertyToID("_WaveProgress");
        static readonly int IdWavePulse = Shader.PropertyToID("_WavePulse");

        internal struct MansionHeartbeatEchoEntry
        {
            public Renderer[] Renderers;
            public Material[][] EchoMaterials;
            public Vector3 WorldOrigin;
            public float Alpha;
            public float BeatPulse;
            public float Dissolve;
            public float Phase;
            public float Wave1Prog;
            public float Wave1Alpha;
            public float Wave2Prog;
            public float Wave2Alpha;
            public float LingerAlpha;
            public float MaxWaveRadiusM;
        }

        static readonly List<MansionHeartbeatEchoEntry> mansionEchoEntries = new List<MansionHeartbeatEchoEntry>(6);

        const int MysticEyesLutSize = 512;
        const int MysticEyesLutPeriod = 6;
        static Texture2D mysticEyesVoronoiLut;
        static bool mysticEyesReloadHooked;

        static float mysticEyesIntensity;
        static float mysticEyesStrain;
        static float mysticEyesPhase;
        static Vector3 mysticEyesFocusWorld;
        static float mysticEyesVisionMeters = 18f;
        static float mysticEyesPulse;
        static float mysticEyesShockProgress;
        static float mysticEyesChromatic;
        static float mysticEyesDerealization;
        static float mysticEyesLensCrack;
        static float mysticEyesAnemia;
        static float mysticEyesEclipse;
        static float mysticEyesCombinedSchizo;

        static float voidVeilActive;
        static float voidVeilReveal;
        static float voidVeilWaveRadius;
        static float voidVeilWavePulse;
        static Vector3 voidVeilFocusWorld;
        static float voidVeilHorizonMeters = 19.5f;
        static Vector3 voidVeilExitWorld;
        static float voidVeilPhase;
        static float voidVeilEscapeLift;
        static float voidVeilBaseHorizonMeters;

        static float mansionEventAtmActive;
        static float mansionEventFire01;
        static float mansionEventSafeRadiusM;
        static float mansionEventPhase;
        static Vector2 mansionEventSafeCenterXZ;
        static Vector2 mansionEventOwnXZ;

        internal static bool HasMysticEyes =>
            mysticEyesIntensity > 0.001f
            || (mysticEyesPulse > 0.001f && mysticEyesShockProgress > 0.001f)
            || mysticEyesChromatic > 0.001f
            || mysticEyesDerealization > 0.001f
            || mysticEyesLensCrack > 0.001f
            || mysticEyesAnemia > 0.001f
            || mysticEyesEclipse > 0.001f;
        internal static bool HasMysticEyesLines => mysticEyesIntensity > 0.05f;
        internal static bool HasVoidMansionVeil => voidVeilActive > 0.5f;
        internal static bool HasMansionEventAtmosphere => mansionEventAtmActive > 0.5f;
        internal static bool HasMansionHeartbeatEchoes => mansionEchoEntries.Count > 0;

        internal static void SetMansionHeartbeatEchoes(List<MansionHeartbeatEchoEntry> entries)
        {
            mansionEchoEntries.Clear();
            if (entries != null && entries.Count > 0)
                mansionEchoEntries.AddRange(entries);
        }

        internal static void ClearMansionHeartbeatEchoes() => mansionEchoEntries.Clear();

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
            if (!mysticEyesReloadHooked)
            {
                mysticEyesReloadHooked = true;
#if UNITY_EDITOR
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeMysticEyesResources;
#endif
            }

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

        internal static void PrewarmMysticEyesLut()
        {
            _ = EnsureMysticEyesVoronoiLut();
        }

        internal static Texture2D GetMysticEyesVoronoiLut() => EnsureMysticEyesVoronoiLut();

        internal static void DisposeMysticEyesResources()
        {
            ClearVoidMansionVeil();
            ClearMansionEventAtmosphere();
            ClearMansionHeartbeatEchoes();
            if (mysticEyesVoronoiLut != null)
            {
                CoreUtils.Destroy(mysticEyesVoronoiLut);
                mysticEyesVoronoiLut = null;
            }
        }

        internal static void SetMansionEventAtmosphere(
            float active,
            float fire01,
            float safeRadiusMeters,
            Vector2 safeCenterXZ,
            Vector2 ownXZ,
            float phase)
        {
            if (active <= 0.5f)
            {
                ClearMansionEventAtmosphere();
                return;
            }
            mansionEventAtmActive = 1f;
            mansionEventFire01 = Mathf.Clamp01(fire01);
            mansionEventSafeRadiusM = Mathf.Max(0f, safeRadiusMeters);
            mansionEventSafeCenterXZ = safeCenterXZ;
            mansionEventOwnXZ = ownXZ;
            mansionEventPhase = phase;
        }

        internal static void ClearMansionEventAtmosphere()
        {
            mansionEventAtmActive = 0f;
            mansionEventFire01 = 0f;
            mansionEventSafeRadiusM = 0f;
        }

        internal static void SetVoidMansionVeil(
            float active,
            float reveal,
            float waveRadiusMeters,
            float wavePulse,
            Vector3 focusWorld,
            float horizonMeters,
            Vector3 exitWorld,
            float phase,
            float escapeLift = 0f,
            float baseHorizonMeters = 0f)
        {
            if (active <= 0.5f)
            {
                ClearVoidMansionVeil();
                return;
            }
            voidVeilActive = 1f;
            voidVeilReveal = Mathf.Clamp01(reveal);
            voidVeilWaveRadius = Mathf.Max(0f, waveRadiusMeters);
            voidVeilWavePulse = Mathf.Clamp01(wavePulse);
            voidVeilFocusWorld = focusWorld;
            voidVeilHorizonMeters = Mathf.Max(2.4f, horizonMeters);
            voidVeilExitWorld = exitWorld;
            voidVeilPhase = phase;
            voidVeilEscapeLift = Mathf.Clamp01(escapeLift);
            voidVeilBaseHorizonMeters = Mathf.Max(0f, baseHorizonMeters);
        }

        internal static void ClearVoidMansionVeil()
        {
            voidVeilActive = 0f;
            voidVeilReveal = 0f;
            voidVeilWaveRadius = 0f;
            voidVeilWavePulse = 0f;
            voidVeilEscapeLift = 0f;
            voidVeilBaseHorizonMeters = 0f;
        }

        internal static void SetMysticEyes(
            float intensity,
            float strain,
            float phase,
            Vector3 focusWorld,
            float visionMeters,
            float pulse = 0f,
            float shockProgress = 0f,
            float chromatic = 0f,
            float derealization = 0f,
            float lensCrack = 0f,
            float anemia = 0f,
            float eclipse = 0f,
            float combinedSchizo = 0f)
        {
            if (intensity <= 0.001f && !(pulse > 0.001f && shockProgress > 0.001f) && chromatic <= 0.001f
                && derealization <= 0.001f && lensCrack <= 0.001f
                && anemia <= 0.001f && eclipse <= 0.001f)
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
            mysticEyesChromatic = Mathf.Clamp01(chromatic);
            mysticEyesDerealization = Mathf.Clamp01(derealization);
            mysticEyesLensCrack = Mathf.Clamp01(lensCrack);
            mysticEyesAnemia = Mathf.Clamp01(anemia);
            mysticEyesEclipse = Mathf.Clamp01(eclipse);
            mysticEyesCombinedSchizo = Mathf.Clamp01(combinedSchizo);
        }

        internal static void ClearMysticEyes()
        {
            mysticEyesIntensity = 0f;
            mysticEyesStrain = 0f;
            mysticEyesPhase = 0f;
            mysticEyesPulse = 0f;
            mysticEyesShockProgress = 0f;
            mysticEyesChromatic = 0f;
            mysticEyesDerealization = 0f;
            mysticEyesLensCrack = 0f;
            mysticEyesAnemia = 0f;
            mysticEyesEclipse = 0f;
            mysticEyesCombinedSchizo = 0f;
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
                public Vector4 Schizo;
                public Vector4 VoidParams;
                public Vector4 VoidFocus;
                public Vector4 VoidExit;
                public Vector4 VoidTexel;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Material == null || !HasMysticEyes) return;

                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);
                float aspect = (float)w / h;

                bool swappedColor = RecordColorSwapOrCopy(
                    renderGraph, resources, cameraData,
                    "_FbtMysticEyesOut", "_FbtMysticEyesCopy", "Fbt Mystic Eyes Copy",
                    out var compositeSrc, out var compositeDst);

                Material.SetTexture(IdMysticEyesVoronoiTex, EnsureMysticEyesVoronoiLut());

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("Fbt Mystic Eyes Composite", out var data))
                {
                    data.Source = compositeSrc;
                    data.Material = Material;
                    data.Params = new Vector4(mysticEyesIntensity, mysticEyesStrain, mysticEyesPhase, aspect);
                    data.Focus = new Vector4(mysticEyesFocusWorld.x, mysticEyesFocusWorld.y, mysticEyesFocusWorld.z, mysticEyesVisionMeters);
                    data.Texel = new Vector4(1f / w, 1f / h, mysticEyesCombinedSchizo, 0f);
                    data.Pulse = new Vector4(mysticEyesPulse, mysticEyesShockProgress, mysticEyesChromatic, mansionEventAtmActive);
                    data.Schizo = new Vector4(mysticEyesDerealization, mysticEyesLensCrack, mysticEyesAnemia, mysticEyesEclipse);
                    data.VoidParams = new Vector4(voidVeilActive, voidVeilReveal, voidVeilWaveRadius, voidVeilWavePulse);
                    data.VoidFocus = new Vector4(voidVeilFocusWorld.x, voidVeilFocusWorld.y, voidVeilFocusWorld.z, voidVeilHorizonMeters);
                    data.VoidExit = new Vector4(voidVeilExitWorld.x, voidVeilExitWorld.y, voidVeilExitWorld.z, voidVeilPhase);
                    data.VoidTexel = new Vector4(1f / w, 1f / h, voidVeilEscapeLift, voidVeilBaseHorizonMeters);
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
                        ctx.cmd.SetGlobalVector(IdMysticEyesSchizo, d.Schizo);
                        ctx.cmd.SetGlobalVector(IdVoidVeilParams, d.VoidParams);
                        ctx.cmd.SetGlobalVector(IdVoidVeilFocus, d.VoidFocus);
                        ctx.cmd.SetGlobalVector(IdVoidVeilExit, d.VoidExit);
                        ctx.cmd.SetGlobalVector(IdVoidVeilTexel, d.VoidTexel);
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, 0);
                    });
                }

                if (swappedColor)
                    resources.cameraColor = compositeDst;
            }
        }

        sealed class VoidMansionVeilPass : ScriptableRenderPass
        {
            public Material Material;

            sealed class VeilData
            {
                public TextureHandle Source;
                public Material Material;
                public int PassIndex;
                public Vector4 Params;
                public Vector4 Focus;
                public Vector4 Exit;
                public Vector4 Texel;
                public Vector4 MansionParams;
                public Vector4 MansionCenter;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                bool useVoid = HasVoidMansionVeil;
                bool useMansionEvent = !useVoid && HasMansionEventAtmosphere;
                if (Material == null || (!useVoid && !useMansionEvent)) return;

                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid() || !resources.activeDepthTexture.IsValid()) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                int w = Mathf.Max(1, colorDesc.width);
                int h = Mathf.Max(1, colorDesc.height);

                var copyDesc = cameraData.cameraTargetDescriptor;
                copyDesc.depthBufferBits = 0;
                copyDesc.msaaSamples = 1;
                copyDesc.bindMS = false;
                var copyTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, copyDesc, "_FbtVoidMansionCopy", false, FilterMode.Bilinear);
                renderGraph.AddBlitPass(resources.activeColorTexture, copyTex, Vector2.one, Vector2.zero, passName: "Fbt Void Mansion Copy");

                Material.SetTexture(IdMysticEyesVoronoiTex, EnsureMysticEyesVoronoiLut());

                using (var builder = renderGraph.AddRasterRenderPass<VeilData>(useVoid ? "Fbt Void Mansion Veil" : "Fbt Mansion Event Atmosphere", out var data))
                {
                    data.Source = copyTex;
                    data.Material = Material;
                    data.PassIndex = useVoid ? 1 : 2;
                    data.Params = new Vector4(voidVeilActive, voidVeilReveal, voidVeilWaveRadius, voidVeilWavePulse);
                    data.Focus = new Vector4(voidVeilFocusWorld.x, voidVeilFocusWorld.y, voidVeilFocusWorld.z, voidVeilHorizonMeters);
                    data.Exit = new Vector4(voidVeilExitWorld.x, voidVeilExitWorld.y, voidVeilExitWorld.z, voidVeilPhase);
                    data.Texel = new Vector4(1f / w, 1f / h, voidVeilEscapeLift, voidVeilBaseHorizonMeters);
                    data.MansionParams = new Vector4(mansionEventAtmActive, mansionEventFire01, mansionEventSafeRadiusM, mansionEventPhase);
                    data.MansionCenter = new Vector4(mansionEventSafeCenterXZ.x, mansionEventSafeCenterXZ.y, mansionEventOwnXZ.x, mansionEventOwnXZ.y);
                    builder.UseTexture(copyTex, AccessFlags.Read);
                    if (resources.cameraDepthTexture.IsValid())
                        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (VeilData d, RasterGraphContext ctx) =>
                    {
                        if (d.PassIndex == 1)
                        {
                            ctx.cmd.SetGlobalVector(IdVoidVeilParams, d.Params);
                            ctx.cmd.SetGlobalVector(IdVoidVeilFocus, d.Focus);
                            ctx.cmd.SetGlobalVector(IdVoidVeilExit, d.Exit);
                            ctx.cmd.SetGlobalVector(IdVoidVeilTexel, d.Texel);
                        }
                        else
                        {
                            ctx.cmd.SetGlobalVector(IdMansionEventParams, d.MansionParams);
                            ctx.cmd.SetGlobalVector(IdMansionEventCenter, d.MansionCenter);
                        }
                        Blitter.BlitTexture(ctx.cmd, d.Source, FullBlitScaleBias, d.Material, d.PassIndex);
                    });
                }
            }
        }

        sealed class MansionHeartbeatEchoPass : ScriptableRenderPass
        {
            public Material WaveMaterial;
            readonly List<MansionHeartbeatEchoEntry> drawEntries = new List<MansionHeartbeatEchoEntry>(6);
            readonly List<MaterialPropertyBlock> waveBlocks = new List<MaterialPropertyBlock>(6);

            sealed class EchoPassData
            {
                public List<MansionHeartbeatEchoEntry> Entries;
                public List<MaterialPropertyBlock> WaveBlocks;
                public Material WaveMaterial;
                public Texture2D VoronoiTex;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (WaveMaterial == null || mansionEchoEntries.Count == 0) return;

                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid()) return;

                drawEntries.Clear();
                for (int i = 0; i < mansionEchoEntries.Count; i++)
                {
                    var e = mansionEchoEntries[i];
                    bool hasWave = e.Wave1Alpha > 0.002f || e.Wave2Alpha > 0.002f || e.LingerAlpha > 0.002f;
                    bool hasModel = e.Alpha > 0.002f && e.Renderers != null && e.EchoMaterials != null;
                    if (hasWave || hasModel)
                        drawEntries.Add(e);
                }
                if (drawEntries.Count == 0) return;

                while (waveBlocks.Count < drawEntries.Count)
                    waveBlocks.Add(new MaterialPropertyBlock());

                for (int i = 0; i < drawEntries.Count; i++)
                {
                    var e = drawEntries[i];
                    var wb = waveBlocks[i];
                    wb.Clear();
                    float halfSize = Mathf.Max(2.5f, e.MaxWaveRadiusM + 1.4f);
                    wb.SetVector(IdWaveCenter, new Vector4(e.WorldOrigin.x, e.WorldOrigin.y + 0.14f, e.WorldOrigin.z, halfSize));
                    wb.SetVector(IdWaveProgress, new Vector4(e.Wave1Prog, e.Wave2Prog, e.LingerAlpha, e.Phase));
                    wb.SetVector(IdWavePulse, new Vector4(e.Wave1Alpha, e.Wave2Alpha, e.BeatPulse, e.MaxWaveRadiusM));
                }

                var cameraData = frameData.Get<UniversalCameraData>();
                var colorDesc = renderGraph.GetTextureDesc(resources.activeColorTexture);
                var depthDesc = cameraData.cameraTargetDescriptor;
                depthDesc.width = Mathf.Max(1, colorDesc.width);
                depthDesc.height = Mathf.Max(1, colorDesc.height);
                depthDesc.msaaSamples = Mathf.Max(1, (int)colorDesc.msaaSamples);
                depthDesc.bindMS = colorDesc.bindTextureMS;
                depthDesc.graphicsFormat = GraphicsFormat.None;
                depthDesc.depthStencilFormat = SystemInfo.IsFormatSupported(GraphicsFormat.D24_UNorm_S8_UInt, GraphicsFormatUsage.Render)
                    ? GraphicsFormat.D24_UNorm_S8_UInt
                    : GraphicsFormat.D16_UNorm;
                var echoDepth = UniversalRenderer.CreateRenderGraphTexture(renderGraph, depthDesc, "_FbtMansionEchoDepth", clear: true);

                var voronoiTex = EnsureMysticEyesVoronoiLut();
                WaveMaterial.SetTexture(IdMysticEyesVoronoiTex, voronoiTex);
                Shader.SetGlobalTexture(IdMysticEyesVoronoiTex, voronoiTex);

                using (var builder = renderGraph.AddRasterRenderPass<EchoPassData>("Fbt Mansion Heartbeat Echoes", out var data))
                {
                    data.Entries = drawEntries;
                    data.WaveBlocks = waveBlocks;
                    data.WaveMaterial = WaveMaterial;
                    data.VoronoiTex = voronoiTex;
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(echoDepth, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (EchoPassData d, RasterGraphContext ctx) =>
                    {
                        // 1. Expanding Mystic Eyes activation wavefront rings + Death-Line wakes underneath the ghost silhouettes.
                        for (int i = 0; i < d.Entries.Count; i++)
                        {
                            var e = d.Entries[i];
                            if (e.Wave1Alpha <= 0.002f && e.Wave2Alpha <= 0.002f && e.LingerAlpha <= 0.002f) continue;
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, d.WaveMaterial, 2, MeshTopology.Triangles, 6, 1, d.WaveBlocks[i]);
                        }

                        // 2. Clean self-occluding silhouette depth pass into transient echo depth RT (ignores walls & FoW).
                        for (int i = 0; i < d.Entries.Count; i++)
                        {
                            var e = d.Entries[i];
                            if (e.Alpha <= 0.002f || e.Renderers == null || e.EchoMaterials == null) continue;
                            ctx.cmd.SetGlobalVector(IdEchoParams, new Vector4(e.Alpha, e.BeatPulse, e.Dissolve, e.Phase));
                            ctx.cmd.SetGlobalVector(IdEchoOrigin, new Vector4(e.WorldOrigin.x, e.WorldOrigin.y, e.WorldOrigin.z, 1f));
                            int count = Mathf.Min(e.Renderers.Length, e.EchoMaterials.Length);
                            for (int rIdx = 0; rIdx < count; rIdx++)
                            {
                                var r = e.Renderers[rIdx];
                                var mats = e.EchoMaterials[rIdx];
                                if (r == null || mats == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                                for (int s = 0; s < mats.Length; s++)
                                    if (mats[s] != null)
                                        ctx.cmd.DrawRenderer(r, mats[s], s, 0);
                            }
                        }

                        // 3. Front-surface crimson blood-silhouette + scarlet Fresnel rim + 3D Death Lines pass.
                        for (int i = 0; i < d.Entries.Count; i++)
                        {
                            var e = d.Entries[i];
                            if (e.Alpha <= 0.002f || e.Renderers == null || e.EchoMaterials == null) continue;
                            ctx.cmd.SetGlobalVector(IdEchoParams, new Vector4(e.Alpha, e.BeatPulse, e.Dissolve, e.Phase));
                            ctx.cmd.SetGlobalVector(IdEchoOrigin, new Vector4(e.WorldOrigin.x, e.WorldOrigin.y, e.WorldOrigin.z, 1f));
                            int count = Mathf.Min(e.Renderers.Length, e.EchoMaterials.Length);
                            for (int rIdx = 0; rIdx < count; rIdx++)
                            {
                                var r = e.Renderers[rIdx];
                                var mats = e.EchoMaterials[rIdx];
                                if (r == null || mats == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                                for (int s = 0; s < mats.Length; s++)
                                    if (mats[s] != null)
                                        ctx.cmd.DrawRenderer(r, mats[s], s, 1);
                            }
                        }
                    });
                }
            }
        }
    }
}
