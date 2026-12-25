using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Private owner-only visual presentation for sliced Fuyuki building rifts (<see cref="IBuildingRiftAbility"/>):
    /// splits each targeted building along its cut plane using <see cref="MeshBisector.SliceBuildingRenderers"/>
    /// (preserving all 4 UV channels for <c>_VERTEX_PALETTE</c> facades and night windows), stages a 4-beat
    /// Tsukihime / Kara no Kyoukai Mystic Eyes severing sequence (initial scalpel cut-plane flash -&gt; conceptual shear
    /// with parallax obsidian Death-Line cross-sections, calligraphic ground fracture crack, and suspended corridor
    /// Death-Line filaments -&gt; pre-close reality-stitch tremor &amp; reverse-seal flash), caches sliced halves for zero-cost
    /// Eye toggles, and restores original renderers cleanly whenever Eyes close, another player is spectated, the
    /// zone/backdrop changes, or the round resets.
    /// </summary>
    internal sealed class MapBuildingRiftView
    {
        const float CarveHalfGapMeters = 0.42f;      // 0.84 m carved out of building center on impact
        const float SplitHalfDistanceMeters = 0.58f; // + 1.16 m outward shear = 2.00 m clear corridor
        const float RightHalfSlipDropMeters = 0.028f;// subtle 2.8 cm architectural shear settle
        const float HitStopDuration = 0.075f;        // crisp Type-Moon scalpel-trace tension before halves shear apart
        const float OpenShearDuration = 0.21f;       // explosive ease-out shear apart after hit-stop
        const float BladeSweepDuration = 0.095f;     // longitudinal scalpel sweep across building span
        const float BladeFadeEnd = 0.30f;            // cut-plane light sheet dissolves into open corridor
        const float CloseAnimDuration = 0.18f;       // crisp reality snap-back when rift expires or Eyes close
        const float ClosingWarnSeconds = 0.85f;      // pre-close destabilization & tremor window
        const int MaxRiftsBuffer = 16;

        static readonly int VoronoiTexId = Shader.PropertyToID("_MysticEyesVoronoiTex");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int OpenId = Shader.PropertyToID("_Open");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int BladeProgressId = Shader.PropertyToID("_BladeProgress");
        static readonly int DestabilizeId = Shader.PropertyToID("_Destabilize");
        static readonly int WallHalfOffsetId = Shader.PropertyToID("_WallHalfOffset");
        static readonly int SeedId = Shader.PropertyToID("_Seed");

        static Material sharedCapMat;
        static Material sharedBladeMat;
        static Material sharedGroundMat;
        static Material sharedFilamentMat;

#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        sealed class RiftVisual
        {
            public int RiftId;
            public int BuildingId;
            public float Seed;
            public Vector3 Origin;
            public Vector3 CutFwd;
            public Vector3 CutRight;
            public GameObject RootGo;
            public GameObject LeftGo;
            public GameObject RightGo;
            public GameObject GroundGo;
            public GameObject BladeGo;
            public GameObject FilamentsGo;
            public MeshRenderer GroundRenderer;
            public MeshRenderer BladeRenderer;
            public MeshRenderer FilamentsRenderer;
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(8);
            public readonly List<Renderer> HiddenOriginals = new List<Renderer>(4);
            public readonly List<MeshRenderer> CapRenderers = new List<MeshRenderer>(4);
            public float OpenFraction;
            public float CutElapsed;
            public float RemainingSeconds;
            public bool IsFreshCut;
            public bool TargetOpen;
            public bool OriginalsHidden;
            public bool SeenThisFrame;
        }

        readonly Dictionary<long, RiftVisual> visualsByRiftId = new Dictionary<long, RiftVisual>(8);
        readonly List<long> removeScratch = new List<long>(8);
        readonly List<MeshBisector.BisectPart> leftScratch = new List<MeshBisector.BisectPart>(8);
        readonly List<MeshBisector.BisectPart> rightScratch = new List<MeshBisector.BisectPart>(8);
        readonly BuildingRiftViewEntry[] riftsScratch = new BuildingRiftViewEntry[MaxRiftsBuffer];
        readonly long[] riftKeysScratch = new long[MaxRiftsBuffer];

        readonly struct SliceableBuildingMesh
        {
            public readonly MeshRenderer Renderer;
            public readonly Bounds WorldBounds;

            public SliceableBuildingMesh(MeshRenderer renderer, Bounds worldBounds)
            {
                Renderer = renderer;
                WorldBounds = worldBounds;
            }
        }

        readonly List<SliceableBuildingMesh> sliceableBuildingCache = new List<SliceableBuildingMesh>(160);
        readonly List<Renderer> matchedRenderersScratch = new List<Renderer>(8);
        MapWorld sliceableCacheMap;

        GameObject rootGo;
        MapWorld boundMap;
        int boundRoundNumber = -1;
        int boundOwnerId = -1;
        MaterialPropertyBlock mpb;

        static void EnsureStaticAssets()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeStaticAssets;
            }
#endif
            Texture2D voronoiLut = HoverOutlineRenderFeature.GetMysticEyesVoronoiLut();
            if (sharedCapMat != null && sharedBladeMat != null
                && sharedGroundMat != null && sharedFilamentMat != null)
            {
                // Rebind LUT if HoverOutlineRenderFeature recreated it across reloads.
                if (voronoiLut != null && sharedCapMat.GetTexture(VoronoiTexId) == null)
                    BindVoronoiLutToAll(voronoiLut);
                return;
            }

            var capShader = Resources.Load<Shader>("BuildingDeathRiftCap")
                ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/BuildingDeathRiftCap", "Universal Render Pipeline/Lit");
            var fxShader = Resources.Load<Shader>("BuildingDeathRiftFx")
                ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/BuildingDeathRiftFx", "Universal Render Pipeline/Unlit");

            if (sharedCapMat == null)
            {
                sharedCapMat = new Material(capShader) { name = "BuildingDeathRiftCap_Crimson", hideFlags = HideFlags.HideAndDontSave };
                ConfigureCapMaterial(sharedCapMat, voronoiLut);
            }
            if (sharedBladeMat == null)
            {
                sharedBladeMat = new Material(fxShader) { name = "BuildingDeathRiftBlade_Crimson", hideFlags = HideFlags.HideAndDontSave };
                ConfigureFxMaterial(sharedBladeMat, mode: 0f, voronoiLut);
            }
            if (sharedGroundMat == null)
            {
                sharedGroundMat = new Material(fxShader) { name = "BuildingDeathRiftGround_Crimson", hideFlags = HideFlags.HideAndDontSave };
                ConfigureFxMaterial(sharedGroundMat, mode: 1f, voronoiLut);
            }
            if (sharedFilamentMat == null)
            {
                sharedFilamentMat = new Material(fxShader) { name = "BuildingDeathRiftFilaments_Crimson", hideFlags = HideFlags.HideAndDontSave };
                ConfigureFxMaterial(sharedFilamentMat, mode: 2f, voronoiLut);
            }
        }

        static void BindVoronoiLutToAll(Texture2D lut)
        {
            if (sharedCapMat != null) sharedCapMat.SetTexture(VoronoiTexId, lut);
            if (sharedBladeMat != null) sharedBladeMat.SetTexture(VoronoiTexId, lut);
            if (sharedGroundMat != null) sharedGroundMat.SetTexture(VoronoiTexId, lut);
            if (sharedFilamentMat != null) sharedFilamentMat.SetTexture(VoronoiTexId, lut);
        }

        static void GetPalette(
            out Color voidCol,
            out Color deepCol,
            out Color haloCol,
            out Color lineCol,
            out Color coreCol)
        {
            // Satsujinki surgical blood-crimson / velvet scarlet matching MysticEyes.shader.
            voidCol = new Color(0.028f, 0.005f, 0.011f, 1f);
            deepCol = new Color(0.145f, 0.011f, 0.026f, 1f);
            haloCol = new Color(0.86f, 0.018f, 0.052f, 1f);
            lineCol = new Color(2.05f, 0.035f, 0.088f, 1f);
            coreCol = new Color(3.10f, 0.62f, 0.72f, 1f);
        }

        static void ConfigureCapMaterial(Material mat, Texture2D voronoiLut)
        {
            if (mat == null) return;
            GetPalette(out var voidCol, out var deepCol, out var haloCol, out var lineCol, out var coreCol);
            if (voronoiLut != null && mat.HasProperty(VoronoiTexId)) mat.SetTexture(VoronoiTexId, voronoiLut);
            if (mat.HasProperty("_ColorVoid")) mat.SetColor("_ColorVoid", voidCol);
            if (mat.HasProperty("_ColorDeep")) mat.SetColor("_ColorDeep", deepCol);
            if (mat.HasProperty("_ColorHalo")) mat.SetColor("_ColorHalo", haloCol);
            if (mat.HasProperty("_ColorLine")) mat.SetColor("_ColorLine", lineCol);
            if (mat.HasProperty("_ColorCore")) mat.SetColor("_ColorCore", coreCol);
        }

        static void ConfigureFxMaterial(Material mat, float mode, Texture2D voronoiLut)
        {
            if (mat == null) return;
            GetPalette(out _, out _, out var haloCol, out var lineCol, out var coreCol);
            if (voronoiLut != null && mat.HasProperty(VoronoiTexId)) mat.SetTexture(VoronoiTexId, voronoiLut);
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", mode);
            if (mat.HasProperty("_ColorHalo")) mat.SetColor("_ColorHalo", haloCol);
            if (mat.HasProperty("_ColorLine")) mat.SetColor("_ColorLine", lineCol);
            if (mat.HasProperty("_ColorCore")) mat.SetColor("_ColorCore", coreCol);
            // Render order: ground crack first (3005), corridor filaments above ground (3010), scalpel blade on top (3015).
            mat.renderQueue = mode < 0.5f ? 3015 : (mode < 1.5f ? 3005 : 3010);
        }

        internal static void PrewarmAssets()
        {
            EnsureStaticAssets();
            VfxPlayer.EnqueueMaterialWarmup(sharedCapMat);
            VfxPlayer.EnqueueMaterialWarmup(sharedBladeMat);
            VfxPlayer.EnqueueMaterialWarmup(sharedGroundMat);
            VfxPlayer.EnqueueMaterialWarmup(sharedFilamentMat);
        }

        internal static void DisposeStaticAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedCapMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBladeMat);
            ViewRuntimeUtils.DestroySafe(ref sharedGroundMat);
            ViewRuntimeUtils.DestroySafe(ref sharedFilamentMat);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStaticState() => DisposeStaticAssets();

        public void Sync(MapWorld map, Simulation ownWorld, Unit ownUnit, string activeZone)
        {
            bool inArena = map != null && ownWorld != null && string.Equals(activeZone, MapWorld.ArenaZone, StringComparison.Ordinal);
            int roundNum = ownWorld != null && ownWorld.Rounds.Enabled ? ownWorld.Rounds.RoundNumber : 0;
            int ownerId = ownUnit != null ? ownUnit.Id : -1;

            if (!inArena || map != boundMap || roundNum != boundRoundNumber || ownerId != boundOwnerId)
            {
                ClearAllVisuals();
                boundMap = inArena ? map : null;
                boundRoundNumber = roundNum;
                boundOwnerId = ownerId;
                if (!inArena) return;
            }

            IBuildingRiftAbility ownRiftAbility = FindBuildingRiftSource(ownUnit);
            bool canSeeSharedRifts = BuildingRiftGeometry.CanAccessBuildingRifts(ownUnit);
            int count = 0;
            if (canSeeSharedRifts)
            {
                var worldUnits = ownWorld.Units;
                for (int uIdx = 0; uIdx < worldUnits.Count && count < riftsScratch.Length; uIdx++)
                {
                    var u = worldUnits[uIdx];
                    if (u == null) continue;
                    var abs = u.Abilities;
                    for (int a = 0; a < abs.Count && count < riftsScratch.Length; a++)
                    {
                        if (abs[a] is IBuildingRiftAbility bra)
                        {
                            int added = bra.CopyActiveBuildingRifts(riftsScratch.AsSpan(count));
                            for (int k = 0; k < added; k++)
                                riftKeysScratch[count + k] = ((long)u.Id << 32) | (uint)riftsScratch[count + k].Id;
                            count += added;
                        }
                    }
                    if (count < riftsScratch.Length
                        && BuildingRiftModifier.Of(u) is BuildingRiftModifier modRifts
                        && modRifts.HasActiveRifts)
                    {
                        int added = modRifts.CopyRifts(riftsScratch.AsSpan(count));
                        for (int k = 0; k < added; k++)
                            riftKeysScratch[count + k] = ((long)u.Id << 32) | (uint)riftsScratch[count + k].Id;
                        count += added;
                    }
                }
            }

            foreach (var v in visualsByRiftId.Values)
            {
                v.SeenThisFrame = false;
                v.TargetOpen = false;
            }

            if (count > 0)
            {
                EnsureRoot();
                EnsureStaticAssets();
                for (int i = 0; i < count; i++)
                {
                    var entry = riftsScratch[i];
                    long key = riftKeysScratch[i];
                    if (!visualsByRiftId.TryGetValue(key, out var vis))
                    {
                        vis = CreateRiftVisual(map, entry);
                        if (vis == null) continue;
                        visualsByRiftId[key] = vis;
                    }
                    else
                    {
                        if (!vis.TargetOpen && entry.Age >= 0.30f)
                            vis.IsFreshCut = false;
                        vis.CutElapsed = entry.Age;
                    }
                    vis.SeenThisFrame = true;
                    vis.TargetOpen = true;
                    vis.RemainingSeconds = entry.Remaining;
                }
            }

            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            float simDt = ownWorld.Paused ? 0f : dt * ownWorld.GlobalTimeScale;
            float phase = Time.time * 1.15f;
            mpb ??= new MaterialPropertyBlock();

            removeScratch.Clear();
            foreach (var kv in visualsByRiftId)
            {
                var v = kv.Value;
                if (!v.SeenThisFrame)
                    v.RemainingSeconds = Mathf.Max(0f, v.RemainingSeconds - simDt);

                bool keepCached = v.SeenThisFrame || (!canSeeSharedRifts && ownRiftAbility != null && v.RemainingSeconds > 0.05f);

                // Beat 1 -> Beat 2 -> Beat 3 -> Beat 4 animation staging:
                // Fresh cuts hold taut in a 0.075 s scalpel hit-stop while the vertical blade sheet flashes,
                // then shear crisply open over 0.21 s; re-opening Eyes mid-duration skips Beat 1 cleanly.
                float bladeProgress = 1.25f;
                float bladeFlash = 0f;
                float capFlash = 0f;

                if (v.TargetOpen)
                {
                    if (v.IsFreshCut && v.CutElapsed < HitStopDuration + OpenShearDuration + 0.05f)
                    {
                        float shearT = Mathf.Clamp01((v.CutElapsed - HitStopDuration) / OpenShearDuration);
                        float targetOpen = Mathf.Max(0.035f, shearT);
                        v.OpenFraction = Mathf.Max(v.OpenFraction, targetOpen);

                        bladeProgress = Mathf.Clamp01(v.CutElapsed / BladeSweepDuration) * 1.15f;
                        if (v.CutElapsed < HitStopDuration)
                        {
                            bladeFlash = Mathf.SmoothStep(0.65f, 1.0f, v.CutElapsed / HitStopDuration);
                            capFlash = 1.0f;
                        }
                        else
                        {
                            float fadeT = Mathf.Clamp01((v.CutElapsed - HitStopDuration) / Mathf.Max(0.04f, BladeFadeEnd - HitStopDuration));
                            bladeFlash = (1f - fadeT) * (1f - fadeT);
                            capFlash = Mathf.Pow(1f - fadeT, 1.8f);
                        }
                    }
                    else
                    {
                        v.IsFreshCut = false;
                        v.OpenFraction = Mathf.MoveTowards(v.OpenFraction, 1f, dt / OpenShearDuration);
                    }
                }
                else
                {
                    v.IsFreshCut = false;
                    v.OpenFraction = Mathf.MoveTowards(v.OpenFraction, 0f, dt / CloseAnimDuration);
                    if (v.OpenFraction > 0.002f)
                    {
                        // Reverse-seal hairline flash as reality stitches the sliced halves back together!
                        bladeProgress = 1.15f;
                        bladeFlash = Mathf.Sin(v.OpenFraction * Mathf.PI) * 0.78f;
                        capFlash = bladeFlash * 0.65f;
                    }
                }

                bool showSplit = v.OpenFraction > 0.002f || bladeFlash > 0.004f;
                if (showSplit)
                {
                    if (!v.OriginalsHidden)
                        SetOriginalsHidden(v, hide: true);
                    else
                        KeepOriginalsHidden(v);

                    if (v.RootGo != null && !v.RootGo.activeSelf) v.RootGo.SetActive(true);

                    float eased = EaseOutQuart(v.OpenFraction);
                    float warn01 = v.TargetOpen && v.RemainingSeconds < ClosingWarnSeconds
                        ? Mathf.Clamp01(1f - v.RemainingSeconds / ClosingWarnSeconds)
                        : 0f;
                    float tremor = warn01 > 0f
                        ? Mathf.Sin(Time.time * 52f + v.Seed) * (0.032f * warn01) - 0.065f * warn01
                        : 0f;
                    float shift = Mathf.Max(0f, eased * SplitHalfDistanceMeters + tremor);
                    float slipDrop = eased * RightHalfSlipDropMeters * (1f - warn01 * 0.6f);

                    if (v.LeftGo != null)
                        v.LeftGo.transform.position = v.Origin - v.CutRight * shift;
                    if (v.RightGo != null)
                        v.RightGo.transform.position = v.Origin + v.CutRight * shift - Vector3.up * slipDrop;

                    float wallHalfOffset = CarveHalfGapMeters + shift;

                    if (v.FilamentsGo != null)
                    {
                        bool showFilaments = eased > 0.12f;
                        if (v.FilamentsGo.activeSelf != showFilaments) v.FilamentsGo.SetActive(showFilaments);
                        if (showFilaments)
                            v.FilamentsGo.transform.localScale = new Vector3(Mathf.Lerp(0.38f, 1f, eased), 1f, 1f);
                    }

                    if (v.BladeGo != null)
                    {
                        bool showBlade = bladeFlash > 0.004f;
                        if (v.BladeGo.activeSelf != showBlade) v.BladeGo.SetActive(showBlade);
                    }

                    mpb.SetFloat(PhaseId, phase);
                    mpb.SetFloat(OpenId, eased);
                    mpb.SetFloat(FlashId, capFlash);
                    mpb.SetFloat(DestabilizeId, warn01);
                    mpb.SetFloat(WallHalfOffsetId, wallHalfOffset);
                    mpb.SetFloat(SeedId, v.Seed);
                    mpb.SetFloat(BladeProgressId, bladeProgress);

                    for (int c = 0; c < v.CapRenderers.Count; c++)
                    {
                        var cr = v.CapRenderers[c];
                        if (cr != null) cr.SetPropertyBlock(mpb);
                    }
                    if (v.GroundRenderer != null)
                        v.GroundRenderer.SetPropertyBlock(mpb);
                    if (v.FilamentsRenderer != null && v.FilamentsGo != null && v.FilamentsGo.activeSelf)
                        v.FilamentsRenderer.SetPropertyBlock(mpb);
                    if (v.BladeRenderer != null && v.BladeGo != null && v.BladeGo.activeSelf)
                    {
                        mpb.SetFloat(FlashId, bladeFlash);
                        v.BladeRenderer.SetPropertyBlock(mpb);
                    }
                }
                else
                {
                    if (v.OriginalsHidden)
                        SetOriginalsHidden(v, hide: false);
                    if (v.RootGo != null && v.RootGo.activeSelf) v.RootGo.SetActive(false);
                    if (!keepCached)
                        removeScratch.Add(kv.Key);
                }
            }

            for (int i = 0; i < removeScratch.Count; i++)
            {
                long id = removeScratch[i];
                if (visualsByRiftId.TryGetValue(id, out var v))
                {
                    DestroyVisual(v);
                    visualsByRiftId.Remove(id);
                }
            }
        }

        /// <summary>Immediately restores original buildings when the arena backdrop is hidden (e.g. Mansion finale/podium).</summary>
        public void HideForBackdrop()
        {
            foreach (var v in visualsByRiftId.Values)
            {
                v.TargetOpen = false;
                v.IsFreshCut = false;
                v.OpenFraction = 0f;
                if (v.OriginalsHidden) SetOriginalsHidden(v, hide: false);
                if (v.RootGo != null && v.RootGo.activeSelf) v.RootGo.SetActive(false);
            }
        }

        public void Dispose()
        {
            ClearAllVisuals();
            ViewRuntimeUtils.DestroySafe(ref rootGo);
            sliceableBuildingCache.Clear();
            sliceableCacheMap = null;
            boundMap = null;
            boundRoundNumber = -1;
            boundOwnerId = -1;
        }

        void EnsureSliceableBuildingCache(MapWorld map)
        {
            if (map == null || sliceableCacheMap == map) return;
            sliceableCacheMap = map;
            sliceableBuildingCache.Clear();
            CollectSliceableMeshesUnder(map.transform.Find("ArenaBase"));
            CollectSliceableMeshesUnder(map.transform.Find("CityDress"));
        }

        void CollectSliceableMeshesUnder(Transform root)
        {
            if (root == null) return;
            var mrs = root.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < mrs.Length; i++)
            {
                var mr = mrs[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                string nm = mr.gameObject.name;
                if (!IsSliceableBuildingMeshName(nm)) continue;
                var wb = mr.bounds;
                if (wb.size.y < 1.5f) continue;
                float maxHoriz = Mathf.Max(wb.size.x, wb.size.z);
                if (maxHoriz < 1.0f || maxHoriz > 36f) continue;
                sliceableBuildingCache.Add(new SliceableBuildingMesh(mr, wb));
            }
        }

        static bool IsSliceableBuildingMeshName(string nm)
        {
            if (string.IsNullOrEmpty(nm)) return false;
            if (nm.Contains("ShadowProxy") || nm.Contains("StaticShadow") || nm.Contains("StaticBatch")
                || nm.Contains("_OptChunks"))
                return false;
            if (nm.StartsWith("o_light_pole", StringComparison.Ordinal)
                || nm.StartsWith("o_jp_fountain", StringComparison.Ordinal)
                || nm.StartsWith("o_jp_arch_bridge", StringComparison.Ordinal)
                || nm.StartsWith("o_jp_miyama_arcade", StringComparison.Ordinal)
                || nm.StartsWith("o_unnamed_7226_7_hammer_mesh_", StringComparison.Ordinal)
                || string.Equals(nm, "o_unnamed_7235_8_hammer_mesh_0_653", StringComparison.Ordinal))
                return false;
            if (nm.StartsWith("o_", StringComparison.Ordinal))
                return true;
            if (nm.StartsWith("Emiya", StringComparison.Ordinal)
                || nm.StartsWith("MatouMansion_", StringComparison.Ordinal)
                || nm.StartsWith("GraveyardMausoleum", StringComparison.Ordinal)
                || nm.StartsWith("NEPortContainer", StringComparison.Ordinal))
                return true;
            return false;
        }

        Renderer[] ResolveCutBuildingRenderers(MapWorld map, int buildingId, Vector3 entryW, Vector3 exitW)
        {
            EnsureSliceableBuildingCache(map);
            matchedRenderersScratch.Clear();

            for (int i = 0; i < sliceableBuildingCache.Count; i++)
            {
                var item = sliceableBuildingCache[i];
                if (item.Renderer == null) continue;
                if (SegmentIntersectsBoundsXZ(entryW, exitW, item.WorldBounds, pad: 0.12f))
                    matchedRenderersScratch.Add(item.Renderer);
            }

            if (matchedRenderersScratch.Count == 0)
            {
                var fallback = map.GetBuildingRenderers(buildingId);
                if (fallback != null && fallback.Length > 0)
                {
                    for (int i = 0; i < fallback.Length; i++)
                    {
                        var r = fallback[i];
                        if (r != null && SegmentIntersectsBoundsXZ(entryW, exitW, r.bounds, pad: 0.35f))
                            matchedRenderersScratch.Add(r);
                    }
                    if (matchedRenderersScratch.Count == 0)
                        return fallback;
                }
            }

            return matchedRenderersScratch.Count > 0 ? matchedRenderersScratch.ToArray() : Array.Empty<Renderer>();
        }

        static bool SegmentIntersectsBoundsXZ(Vector3 a, Vector3 b, Bounds bounds, float pad)
        {
            float minX = bounds.min.x - pad;
            float maxX = bounds.max.x + pad;
            float minZ = bounds.min.z - pad;
            float maxZ = bounds.max.z + pad;

            float tMin = 0f;
            float tMax = 1f;
            float dx = b.x - a.x;
            float dz = b.z - a.z;

            if (Mathf.Abs(dx) < 1e-6f)
            {
                if (a.x < minX || a.x > maxX) return false;
            }
            else
            {
                float inv = 1f / dx;
                float t1 = (minX - a.x) * inv;
                float t2 = (maxX - a.x) * inv;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                tMin = Mathf.Max(tMin, t1);
                tMax = Mathf.Min(tMax, t2);
                if (tMin > tMax) return false;
            }

            if (Mathf.Abs(dz) < 1e-6f)
            {
                if (a.z < minZ || a.z > maxZ) return false;
            }
            else
            {
                float inv = 1f / dz;
                float t1 = (minZ - a.z) * inv;
                float t2 = (maxZ - a.z) * inv;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                tMin = Mathf.Max(tMin, t1);
                tMax = Mathf.Min(tMax, t2);
                if (tMin > tMax) return false;
            }

            return tMax >= tMin;
        }

        static IBuildingRiftAbility FindBuildingRiftSource(Unit unit)
        {
            if (unit == null) return null;
            var abs = unit.Abilities;
            for (int i = 0; i < abs.Count; i++)
                if (abs[i] is IBuildingRiftAbility bra) return bra;
            return null;
        }

        void EnsureRoot()
        {
            if (rootGo != null) return;
            rootGo = new GameObject("MapBuildingRifts_Runtime") { hideFlags = HideFlags.DontSave };
        }

        RiftVisual CreateRiftVisual(MapWorld map, in BuildingRiftViewEntry entry)
        {
            Vector3 entryW = WorldScale.ToWorld(entry.EntryA);
            Vector3 exitW = WorldScale.ToWorld(entry.ExitB);
            var renderers = ResolveCutBuildingRenderers(map, entry.BuildingId, entryW, exitW);
            float groundY = Mathf.Min(entryW.y, exitW.y);
            if (map.Nav != null && map.Nav.IsLoaded && map.Nav.GetBuilding(entry.BuildingId) is MapBuildingDef def)
                groundY = def.GroundZ * WorldScale.MetersPerUnit;

            Vector3 origin = new Vector3(
                entry.CutOrigin.X * WorldScale.MetersPerUnit,
                groundY,
                entry.CutOrigin.Y * WorldScale.MetersPerUnit);
            Vector3 cutFwd = new Vector3(entry.CutDir.X, 0f, entry.CutDir.Y);
            cutFwd = cutFwd.sqrMagnitude > 1e-6f ? cutFwd.normalized : Vector3.forward;
            Vector3 cutRight = Vector3.Cross(Vector3.up, cutFwd).normalized;

            Material capMat = sharedCapMat;
            Material bladeMat = sharedBladeMat;
            Material groundMat = sharedGroundMat;
            Material filamentMat = sharedFilamentMat;

            bool isFresh = entry.Age < BladeFadeEnd;
            float initOpen = isFresh
                ? Mathf.Max(0.035f, Mathf.Clamp01((entry.Age - HitStopDuration) / OpenShearDuration))
                : 1f;

            var vis = new RiftVisual
            {
                RiftId = entry.Id,
                BuildingId = entry.BuildingId,
                Seed = (entry.Id * 3.719f + entry.BuildingId * 1.37f) % 97.0f,
                Origin = origin,
                CutFwd = cutFwd,
                CutRight = cutRight,
                CutElapsed = entry.Age,
                IsFreshCut = isFresh,
                OpenFraction = initOpen,
                RemainingSeconds = entry.Remaining,
                TargetOpen = true,
            };

            vis.RootGo = new GameObject($"BuildingRift_{entry.Id}_B{entry.BuildingId}") { hideFlags = HideFlags.DontSave };
            vis.RootGo.transform.SetParent(rootGo.transform, false);

            int buildingLayer = 0;
            float minCutU = 0f, maxCutU = 0f, maxCutY = 0f;
            bool hasCutBounds = false;
            if (renderers != null && renderers.Length > 0)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        vis.HiddenOriginals.Add(renderers[i]);
                        buildingLayer = renderers[i].gameObject.layer;
                    }
                }

                if (MeshBisector.SliceBuildingRenderers(
                    renderers,
                    origin,
                    cutFwd,
                    cutRight,
                    capMat,
                    leftScratch,
                    rightScratch,
                    out minCutU,
                    out maxCutU,
                    out maxCutY,
                    carveHalfGap: CarveHalfGapMeters))
                {
                    hasCutBounds = maxCutU > minCutU + 0.20f;
                    vis.LeftGo = BuildHalfObject($"RiftHalfL_{entry.Id}", vis.RootGo.transform, origin, buildingLayer, leftScratch, vis);
                    vis.RightGo = BuildHalfObject($"RiftHalfR_{entry.Id}", vis.RootGo.transform, origin, buildingLayer, rightScratch, vis);
                }
                leftScratch.Clear();
                rightScratch.Clear();
            }

            float zStart, zEnd;
            if (hasCutBounds)
            {
                zStart = minCutU;
                zEnd = maxCutU;
            }
            else
            {
                float chordHalf = 0.5f * Vector3.Distance(
                    new Vector3(entryW.x, 0f, entryW.z),
                    new Vector3(exitW.x, 0f, exitW.z));
                zStart = -chordHalf;
                zEnd = chordHalf;
            }
            float cutHeight = hasCutBounds && maxCutY > 0.8f ? Mathf.Clamp(maxCutY, 2.2f, 14f) : 4.5f;
            float maxWallHalfOffset = CarveHalfGapMeters + SplitHalfDistanceMeters;
            Quaternion cutRot = Quaternion.LookRotation(cutFwd, Vector3.up);

            // 1. Calligraphic Ground Death-Line Crack & radiating pavement fracture capillaries (transparent premultiplied).
            Mesh groundMesh = BuildGroundFractureMesh(zStart, zEnd, maxWallHalfOffset);
            if (groundMesh != null)
            {
                vis.OwnedMeshes.Add(groundMesh);
                vis.GroundGo = CreateFxChild($"RiftGround_{entry.Id}", vis.RootGo.transform, origin + Vector3.up * 0.036f, cutRot, buildingLayer, groundMesh, groundMat, out vis.GroundRenderer);
            }

            // 2. Initial Severing Cut-Plane Scalpel Blade & roofline flash ribbon (Beat 1 blaze + closing reverse-seal flash).
            Mesh bladeMesh = BuildCutBladeMesh(zStart, zEnd, cutHeight);
            if (bladeMesh != null)
            {
                vis.OwnedMeshes.Add(bladeMesh);
                vis.BladeGo = CreateFxChild($"RiftBlade_{entry.Id}", vis.RootGo.transform, origin, cutRot, buildingLayer, bladeMesh, bladeMat, out vis.BladeRenderer);
            }

            // 3. Suspended Corridor Death-Line Filaments & drifting void motes inside the severed air gap.
            Mesh filamentMesh = BuildCorridorFilamentsMesh(zStart, zEnd, cutHeight, maxWallHalfOffset);
            if (filamentMesh != null)
            {
                vis.OwnedMeshes.Add(filamentMesh);
                vis.FilamentsGo = CreateFxChild($"RiftFilaments_{entry.Id}", vis.RootGo.transform, origin, cutRot, buildingLayer, filamentMesh, filamentMat, out vis.FilamentsRenderer);
            }

            return vis;
        }

        static GameObject CreateFxChild(
            string name,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            int layer,
            Mesh mesh,
            Material mat,
            out MeshRenderer renderer)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.layer = layer;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        static GameObject BuildHalfObject(
            string name,
            Transform parent,
            Vector3 origin,
            int layer,
            List<MeshBisector.BisectPart> parts,
            RiftVisual vis)
        {
            var halfGo = new GameObject(name) { hideFlags = HideFlags.DontSave };
            halfGo.transform.SetParent(parent, false);
            halfGo.transform.position = origin;
            halfGo.transform.rotation = Quaternion.identity;
            halfGo.layer = layer;

            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p.Mesh == null) continue;
                vis.OwnedMeshes.Add(p.Mesh);
                var child = new GameObject(p.UsesCutMaterial ? "CutCap" : $"Part_{i}") { hideFlags = HideFlags.DontSave };
                child.transform.SetParent(halfGo.transform, false);
                child.layer = layer;
                var mf = child.AddComponent<MeshFilter>();
                mf.sharedMesh = p.Mesh;
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.Materials;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                if (p.UsesCutMaterial)
                    vis.CapRenderers.Add(mr);
            }
            return halfGo;
        }

        /// <summary>
        /// Single transparent decal quad along local +Z for calligraphic ground Death-Line crack and pavement capillaries.
        /// Real Fuyuki tiles stay visible underneath; shader renders razor ink + HDR line with zero hard edges.
        /// </summary>
        static Mesh BuildGroundFractureMesh(float zStart, float zEnd, float maxWallHalfOffset)
        {
            float z0 = zStart - 1.25f;
            float z1 = zEnd + 1.25f;
            if (z1 - z0 < 0.30f) return null;
            float halfW = maxWallHalfOffset + 0.65f;

            var m = new Mesh { name = "BuildingRiftGroundFracture", hideFlags = HideFlags.DontSave };
            m.SetVertices(new[]
            {
                new Vector3(-halfW, 0f, z0),
                new Vector3(+halfW, 0f, z0),
                new Vector3(+halfW, 0f, z1),
                new Vector3(-halfW, 0f, z1),
            });
            m.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetUVs(0, new[]
            {
                new Vector2(0f, -1f),
                new Vector2(0f, +1f),
                new Vector2(1f, +1f),
                new Vector2(1f, -1f),
            });
            m.SetUVs(1, new[]
            {
                new Vector2(z0, -halfW),
                new Vector2(z0, +halfW),
                new Vector2(z1, +halfW),
                new Vector2(z1, -halfW),
            });
            m.SetColors(new[]
            {
                new Color32(255, 0, 0, 255),
                new Color32(255, 0, 0, 255),
                new Color32(255, 0, 0, 255),
                new Color32(255, 0, 0, 255),
            });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0, false);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Combined 2-quad scalpel cut-plane blade: a tall vertical severing sheet + a horizontal roofline flash ribbon
        /// so the Beat 1 cutting flash reads dramatically from both top-down isometric and oblique views.
        /// </summary>
        static Mesh BuildCutBladeMesh(float zStart, float zEnd, float cutHeight)
        {
            float z0 = zStart - 0.85f;
            float z1 = zEnd + 0.85f;
            if (z1 - z0 < 0.30f) return null;
            float yBot = 0.04f;
            float yTop = cutHeight + 0.25f;
            float roofY = cutHeight + 0.08f;
            const float roofHalfW = 0.34f;

            var verts = new Vector3[8];
            var uv0 = new Vector2[8];
            var uv1 = new Vector2[8];
            var cols = new Color32[8];

            // Quad 0: Vertical severing light sheet (color.r = 0).
            verts[0] = new Vector3(0f, yBot, z0);
            verts[1] = new Vector3(0f, yTop, z0);
            verts[2] = new Vector3(0f, yTop, z1);
            verts[3] = new Vector3(0f, yBot, z1);
            uv0[0] = new Vector2(0f, 0f);
            uv0[1] = new Vector2(0f, 1f);
            uv0[2] = new Vector2(1f, 1f);
            uv0[3] = new Vector2(1f, 0f);
            uv1[0] = new Vector2(z0, yBot);
            uv1[1] = new Vector2(z0, yTop);
            uv1[2] = new Vector2(z1, yTop);
            uv1[3] = new Vector2(z1, yBot);
            var vertCol = new Color32(0, 0, 0, 255);
            cols[0] = cols[1] = cols[2] = cols[3] = vertCol;

            // Quad 1: Horizontal roofline flash ribbon (color.r = 255).
            verts[4] = new Vector3(-roofHalfW, roofY, z0);
            verts[5] = new Vector3(+roofHalfW, roofY, z0);
            verts[6] = new Vector3(+roofHalfW, roofY, z1);
            verts[7] = new Vector3(-roofHalfW, roofY, z1);
            uv0[4] = new Vector2(0f, 0f);
            uv0[5] = new Vector2(0f, 1f);
            uv0[6] = new Vector2(1f, 1f);
            uv0[7] = new Vector2(1f, 0f);
            uv1[4] = new Vector2(z0, -roofHalfW);
            uv1[5] = new Vector2(z0, +roofHalfW);
            uv1[6] = new Vector2(z1, +roofHalfW);
            uv1[7] = new Vector2(z1, -roofHalfW);
            var roofCol = new Color32(255, 0, 0, 255);
            cols[4] = cols[5] = cols[6] = cols[7] = roofCol;

            var m = new Mesh { name = "BuildingRiftCutBlade", hideFlags = HideFlags.DontSave };
            m.SetVertices(verts);
            m.SetUVs(0, uv0);
            m.SetUVs(1, uv1);
            m.SetColors(cols);
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 }, 0, false);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Single lightweight 3-card mesh inside the severed gap holding gossamer floating Death-Line filaments
        /// and rising ink/luminous motes, tilted to read cleanly from the isometric game camera without blocking hero clarity.
        /// </summary>
        static Mesh BuildCorridorFilamentsMesh(float zStart, float zEnd, float cutHeight, float maxWallHalfOffset)
        {
            float z0 = zStart + 0.05f;
            float z1 = zEnd - 0.05f;
            if (z1 - z0 < 0.35f) return null;

            float yBot = 0.25f;
            float yTop = Mathf.Clamp(cutHeight * 0.82f, 2.0f, 5.4f);
            float canopyY = Mathf.Clamp(cutHeight * 0.68f, 1.8f, 3.8f);
            float canopyW = Mathf.Max(0.45f, maxWallHalfOffset * 0.80f);

            var verts = new Vector3[12];
            var uv0 = new Vector2[12];
            var uv1 = new Vector2[12];
            var cols = new Color32[12];

            void AddTiltedCard(int baseIdx, float xBot, float xTop, float yb, float yt, byte weight, byte seedByte)
            {
                verts[baseIdx + 0] = new Vector3(xBot, yb, z0);
                verts[baseIdx + 1] = new Vector3(xTop, yt, z0);
                verts[baseIdx + 2] = new Vector3(xTop, yt, z1);
                verts[baseIdx + 3] = new Vector3(xBot, yb, z1);
                uv0[baseIdx + 0] = new Vector2(0f, 0f);
                uv0[baseIdx + 1] = new Vector2(0f, 1f);
                uv0[baseIdx + 2] = new Vector2(1f, 1f);
                uv0[baseIdx + 3] = new Vector2(1f, 0f);
                uv1[baseIdx + 0] = new Vector2(z0, yb);
                uv1[baseIdx + 1] = new Vector2(z0, yt);
                uv1[baseIdx + 2] = new Vector2(z1, yt);
                uv1[baseIdx + 3] = new Vector2(z1, yb);
                var c = new Color32(weight, seedByte, 0, 255);
                cols[baseIdx + 0] = cols[baseIdx + 1] = cols[baseIdx + 2] = cols[baseIdx + 3] = c;
            }

            // Card 0 & 1: Two softly tilted vertical curtains hugging the inner corridor flanks.
            AddTiltedCard(0, -0.52f, -0.14f, yBot, yTop, weight: 200, seedByte: 42);
            AddTiltedCard(4, +0.52f, +0.14f, yBot, yTop, weight: 200, seedByte: 157);

            // Card 2: Delicate horizontal suspended filament veil across the upper gap (reads directly from top-down camera).
            verts[8] = new Vector3(-canopyW, canopyY, z0);
            verts[9] = new Vector3(+canopyW, canopyY, z0);
            verts[10] = new Vector3(+canopyW, canopyY, z1);
            verts[11] = new Vector3(-canopyW, canopyY, z1);
            uv0[8] = new Vector2(0f, 0f);
            uv0[9] = new Vector2(0f, 1f);
            uv0[10] = new Vector2(1f, 1f);
            uv0[11] = new Vector2(1f, 0f);
            uv1[8] = new Vector2(z0, -canopyW);
            uv1[9] = new Vector2(z0, +canopyW);
            uv1[10] = new Vector2(z1, +canopyW);
            uv1[11] = new Vector2(z1, -canopyW);
            var canopyCol = new Color32(150, 224, 0, 255);
            cols[8] = cols[9] = cols[10] = cols[11] = canopyCol;

            var m = new Mesh { name = "BuildingRiftFilaments", hideFlags = HideFlags.DontSave };
            m.SetVertices(verts);
            m.SetUVs(0, uv0);
            m.SetUVs(1, uv1);
            m.SetColors(cols);
            m.SetTriangles(new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7,
                8, 10, 9, 8, 11, 10,
            }, 0, false);
            m.RecalculateBounds();
            return m;
        }

        static void SetOriginalsHidden(RiftVisual v, bool hide)
        {
            v.OriginalsHidden = hide;
            for (int i = 0; i < v.HiddenOriginals.Count; i++)
            {
                var r = v.HiddenOriginals[i];
                if (r != null) r.enabled = !hide;
            }
        }

        static void KeepOriginalsHidden(RiftVisual v)
        {
            for (int i = 0; i < v.HiddenOriginals.Count; i++)
            {
                var r = v.HiddenOriginals[i];
                if (r != null && r.enabled) r.enabled = false;
            }
        }

        void ClearAllVisuals()
        {
            foreach (var v in visualsByRiftId.Values)
                DestroyVisual(v);
            visualsByRiftId.Clear();
        }

        static void DestroyVisual(RiftVisual v)
        {
            if (v == null) return;
            if (v.OriginalsHidden) SetOriginalsHidden(v, hide: false);
            for (int i = 0; i < v.OwnedMeshes.Count; i++)
                ViewRuntimeUtils.DestroySafe(v.OwnedMeshes[i]);
            v.OwnedMeshes.Clear();
            ViewRuntimeUtils.DestroySafe(ref v.RootGo);
        }

        static float EaseOutQuart(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            float inv2 = inv * inv;
            return 1f - inv2 * inv2;
        }
    }
}
