using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Runtime controller for a ported map (e.g. Fuyuki): loads FNAV nav/height grid, provides
    /// ground height &amp; raycast queries, soft-clamps camera focus inside walk bounds, switches
    /// active duel zones (arena / aotk / ubw), and fades tall o_* buildings between camera and hero.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public sealed partial class MapWorld : MonoBehaviour
    {
        public const string ArenaZone = "arena";
        public const string SnowZone = "snow";
        public const string DuelZone = "duel";
        public const string VoidZone = "void";
        public const string MansionZone = "mansion";
        public static readonly Rect MansionZoneWalkBounds = new Rect(
            MapNavGrid.MansionCenter.X - MapNavGrid.MansionHalfWidth,
            MapNavGrid.MansionCenter.Y - MapNavGrid.MansionHalfDepth,
            MapNavGrid.MansionHalfWidth * 2f,
            MapNavGrid.MansionHalfDepth * 2f);
        public static readonly Rect MansionZoneBounds = new Rect(
            MapNavGrid.MansionCenter.X - MapNavGrid.MansionHalfWidth - 192f,
            MapNavGrid.MansionCenter.Y - MapNavGrid.MansionHalfDepth - 192f,
            (MapNavGrid.MansionHalfWidth + 192f) * 2f,
            (MapNavGrid.MansionHalfDepth + 192f) * 2f);
        public static readonly Rect VoidZoneWalkBounds = new Rect(
            MapNavGrid.VoidArenaCenter.X - MapNavGrid.VoidArenaWalkRadius,
            MapNavGrid.VoidArenaCenter.Y - MapNavGrid.VoidArenaWalkRadius,
            MapNavGrid.VoidArenaWalkRadius * 2f,
            MapNavGrid.VoidArenaWalkRadius * 2f);
        public static readonly Rect SnowZoneBounds = new Rect(-8192f, -7424f, 4608f, 4608f);
        public static readonly Rect SnowZoneWalkBounds = new Rect(
            MapNavGrid.SnowArenaCenter.X - MapNavGrid.SnowArenaWalkRadius,
            MapNavGrid.SnowArenaCenter.Y - MapNavGrid.SnowArenaWalkRadius,
            MapNavGrid.SnowArenaWalkRadius * 2f,
            MapNavGrid.SnowArenaWalkRadius * 2f);

        public static Rect SnowZoneBoundsOf(int slot)
        {
            float shiftX = MapNavGrid.SnowSlotOffsetX(slot);
            return shiftX != 0f
                ? new Rect(SnowZoneBounds.x - shiftX, SnowZoneBounds.y, SnowZoneBounds.width, SnowZoneBounds.height)
                : SnowZoneBounds;
        }

        public static Rect SnowZoneWalkBoundsOf(int slot)
        {
            float shiftX = MapNavGrid.SnowSlotOffsetX(slot);
            return shiftX != 0f
                ? new Rect(SnowZoneWalkBounds.x - shiftX, SnowZoneWalkBounds.y, SnowZoneWalkBounds.width, SnowZoneWalkBounds.height)
                : SnowZoneWalkBounds;
        }
        public static readonly Rect DuelZoneBounds = new Rect(-9216f, 7680f, 18432f, 6400f);
        public static readonly Rect DuelZoneWalkBounds = new Rect(-8256f, 8192f, 16512f, 5376f);
        public static readonly Rect DuelArenaOnlyWalkBounds = new Rect(
            MapNavGrid.DuelArenaCenter.X - MapNavGrid.DuelArenaWalkRadiusX,
            MapNavGrid.DuelArenaCenter.Y - MapNavGrid.DuelArenaWalkRadiusY,
            MapNavGrid.DuelArenaWalkRadiusX * 2f,
            MapNavGrid.DuelArenaWalkRadiusY * 2f);
        public static bool DuelArenaOnlyCamera { get; set; }

        public static string ZoneNameForId(byte zoneId) => zoneId switch
        {
            MapNavGrid.ZoneAotk => "aotk",
            MapNavGrid.ZoneUbw => "ubw",
            MapNavGrid.ZoneSnow => SnowZone,
            MapNavGrid.ZoneDuel => DuelZone,
            MapNavGrid.ZoneDuelLobby0 => DuelZone,
            MapNavGrid.ZoneDuelLobby1 => DuelZone,
            MapNavGrid.ZoneVoid => VoidZone,
            MapNavGrid.ZoneMansion => MansionZone,
            _ => ArenaZone,
        };
        public const float FadedAlpha = 0.22f;
        public const float FadeOutSpeed = 10f;
        public const float FadeInSpeed = 5.5f;
        public const float FadeHoldSeconds = 0.12f;
        public const float OccluderCheckInterval = 1f / 30f;
        public const float OccluderPadMeters = 0.12f;
        public const float MinOccluderHeightMeters = 2.2f;
        public const float RayStepUnits = 24f;
        public const float RayMaxUnits = 12000f;
        public const float RaySkySkipCeilingUnits = 950f;
        public const float CityOccluderMarginUnits = 500f;

        // Arena camera view insets (Source units) so the hero doesn't slide under HUD edges.
        public const float ViewInsetSide = 420f;
        public const float ViewInsetBottom = 260f;
        public const float ViewInsetTop = 300f;
        public const float ViewSoft = 320f;

        // Torso probe first so occluded buildings early-out on the very first OBB ray test.
        static readonly Num.Vector3[] HeroProbesUnits =
        {
            new Num.Vector3(0f, 0f, 90f),
            new Num.Vector3(0f, 0f, 170f),
            new Num.Vector3(0f, 0f, 20f),
            new Num.Vector3(-55f, 0f, 90f),
            new Num.Vector3(55f, 0f, 90f),
        };

        static readonly int FadeAlphaId = Shader.PropertyToID("_FadeAlpha");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        static readonly int CullId = Shader.PropertyToID("_Cull");
        static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        struct ProbeRay
        {
            public Vector3 Point;
            public Ray Ray;
            public float Length;
        }

        sealed class OccluderEntry
        {
            public MeshRenderer Renderer;
            public string Zone;
            public Bounds WorldBounds;
            public Bounds LocalBounds;
            public float Alpha = 1f;
            public bool Faded;
            public bool Blocking;
            public float Hold;
            public Material[] OrigMaterials;
            public Material[] FadeMaterials;
        }

        public static MapWorld Current { get; private set; }

        [SerializeField] TextAsset navAsset;
        [SerializeField] MapMetadata metadata;
        [SerializeField] Transform arenaBase;
        [SerializeField] Transform relief;
        [SerializeField] Transform river;
        [SerializeField] Transform cityDress;
        [SerializeField] Transform trees;
        [SerializeField] Transform outskirtsPort;
        [SerializeField] Transform zonesExtra;
        [SerializeField] Transform streetLamps;
        [SerializeField] Transform spawnsRoot;

        readonly MapNavGrid nav = new MapNavGrid();
        readonly List<Transform> arenaLayers = new List<Transform>();
        readonly Dictionary<string, Transform> extraZones = new Dictionary<string, Transform>(StringComparer.Ordinal);
        readonly List<OccluderEntry> occluders = new List<OccluderEntry>();
        readonly Dictionary<Material, Material> fadedCopies = new Dictionary<Material, Material>();
        readonly ProbeRay[] probeRays = new ProbeRay[HeroProbesUnits.Length];
        MaterialPropertyBlock fadeBlock;
        Shader ditherBuildingShader;

        float occluderTimer;
        string shownZone = "";
        int shownSnowSlot;
        bool backdropHidden;
        readonly List<Renderer> hiddenBackdropRenderers = new List<Renderer>(512);
        bool mansionVoidMode;
        readonly List<Renderer> hiddenMansionVoidRenderers = new List<Renderer>(4);
        readonly List<(Light Light, float OrigIntensity)> dimmedMansionVoidLights = new List<(Light, float)>(32);

        public MapNavGrid Nav => nav;
        public MapMetadata Metadata => metadata;
        public string ShownZone => shownZone;
        public int ShownSnowSlot => shownZone == SnowZone ? shownSnowSlot : 0;
        internal bool IsBackdropHidden => backdropHidden;
        public TextAsset NavAsset { get => navAsset; set => navAsset = value; }
        public Transform ArenaBase => arenaBase;
        public Transform Relief => relief;
        public Transform River => river;
        public Transform CityDress => cityDress;
        public Transform Trees => trees;
        public Transform OutskirtsPort => outskirtsPort;
        public Transform ZonesExtra => zonesExtra;
        public Transform StreetLamps => streetLamps;
        public Transform SpawnsRoot => spawnsRoot;

        public void Configure(
            TextAsset navBytes,
            MapMetadata meta,
            Transform arenaBaseRoot,
            Transform reliefRoot,
            Transform riverRoot,
            Transform cityDressRoot,
            Transform treesRoot,
            Transform outskirtsPortRoot,
            Transform zonesExtraRoot,
            Transform streetLampsRoot,
            Transform spawns)
        {
            navAsset = navBytes;
            metadata = meta;
            arenaBase = arenaBaseRoot;
            relief = reliefRoot;
            river = riverRoot;
            cityDress = cityDressRoot;
            trees = treesRoot;
            outskirtsPort = outskirtsPortRoot;
            zonesExtra = zonesExtraRoot;
            streetLamps = streetLampsRoot;
            spawnsRoot = spawns;
        }

        void OnEnable()
        {
            Current = this;
            GameNet.SpawnResolver = ResolveSpawn;
            GameNet.MatchGeometryResolver = ResolveMatchGeometry;
            LoadNav();
            GameNet.SetActiveNav(nav.IsLoaded ? nav : null);
            CollectLayers();
            CollectOccluders();
            ShowZone(ArenaZone);
        }

        void OnDisable()
        {
            SetMansionVoidMode(false);
            SetBackdropHidden(false);
            RestoreAllOccluders();
            ClearGrappleObstacles();
            ClearBuildingVisualCache();
            if (Current == this) Current = null;
            if (GameNet.SpawnResolver == ResolveSpawn) GameNet.SpawnResolver = null;
            if (GameNet.MatchGeometryResolver == ResolveMatchGeometry) GameNet.MatchGeometryResolver = null;
            GameNet.ClearActiveNav(nav);
        }

        void OnDestroy()
        {
            SetMansionVoidMode(false);
            SetBackdropHidden(false);
            RestoreAllOccluders();
            foreach (var copy in fadedCopies.Values)
            {
                if (copy != null) Destroy(copy);
            }
            fadedCopies.Clear();
        }

        internal void SetMansionVoidMode(bool active)
        {
            if (active == mansionVoidMode) return;
            mansionVoidMode = active;
            if (active)
            {
                hiddenMansionVoidRenderers.Clear();
                dimmedMansionVoidLights.Clear();
                if (extraZones.TryGetValue(MansionZone, out var mansionRoot) && mansionRoot != null)
                {
                    var rends = mansionRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
                    for (int i = 0; i < rends.Length; i++)
                    {
                        var r = rends[i];
                        if (r != null && r.enabled
                            && (string.Equals(r.gameObject.name, "m_mansion_sun_patch", StringComparison.Ordinal)
                                || string.Equals(r.gameObject.name, "m_mansion_fire_ember", StringComparison.Ordinal)))
                        {
                            r.enabled = false;
                            hiddenMansionVoidRenderers.Add(r);
                        }
                    }
                    var lights = mansionRoot.GetComponentsInChildren<Light>(includeInactive: true);
                    for (int i = 0; i < lights.Length; i++)
                    {
                        var l = lights[i];
                        if (l == null) continue;
                        dimmedMansionVoidLights.Add((l, l.intensity));
                        l.intensity *= 0.10f;
                    }
                }
            }
            else
            {
                for (int i = 0; i < hiddenMansionVoidRenderers.Count; i++)
                {
                    var r = hiddenMansionVoidRenderers[i];
                    if (r != null) r.enabled = true;
                }
                hiddenMansionVoidRenderers.Clear();
                for (int i = 0; i < dimmedMansionVoidLights.Count; i++)
                {
                    var (l, orig) = dimmedMansionVoidLights[i];
                    if (l != null) l.intensity = orig;
                }
                dimmedMansionVoidLights.Clear();
            }
        }

        internal void SetBackdropHidden(bool hide)
        {
            if (hide == backdropHidden) return;
            backdropHidden = hide;
            if (hide)
            {
                hiddenBackdropRenderers.Clear();
                var rends = GetComponentsInChildren<Renderer>(includeInactive: true);
                for (int i = 0; i < rends.Length; i++)
                {
                    var r = rends[i];
                    if (r != null && r.enabled)
                    {
                        r.enabled = false;
                        hiddenBackdropRenderers.Add(r);
                    }
                }
            }
            else
            {
                for (int i = 0; i < hiddenBackdropRenderers.Count; i++)
                {
                    var r = hiddenBackdropRenderers[i];
                    if (r != null) r.enabled = true;
                }
                hiddenBackdropRenderers.Clear();
            }
        }

        internal void ResetOccluderMaterialCache()
        {
            RestoreAllOccluders();
            for (int i = 0; i < occluders.Count; i++)
            {
                occluders[i].OrigMaterials = null;
                occluders[i].FadeMaterials = null;
            }
        }

        void RestoreAllOccluders()
        {
            for (int i = 0; i < occluders.Count; i++)
            {
                var entry = occluders[i];
                if (!entry.Faded) continue;
                entry.Faded = false;
                entry.Alpha = 1f;
                entry.Blocking = false;
                entry.Hold = 0f;
                if (entry.Renderer != null)
                {
                    if (entry.OrigMaterials != null) entry.Renderer.sharedMaterials = entry.OrigMaterials;
                    entry.Renderer.SetPropertyBlock(null);
                }
            }
        }

        public void ReloadNav()
        {
            LoadNav();
            ClearBuildingVisualCache();
            if (enabled && Current == this) GameNet.SetActiveNav(nav.IsLoaded ? nav : null);
        }

        void LoadNav()
        {
            if (navAsset == null) return;
            if (!nav.TryLoadBytes(navAsset.bytes, out var err))
                Debug.LogWarning($"MapWorld: failed to load navAsset ({err})");
        }

        public float GroundHeightSim(float simX, float simY) =>
            nav.IsLoaded ? nav.GroundHeight(simX, simY) : 0f;

        public float GroundHeightWorld(float worldX, float worldZ) =>
            nav.IsLoaded ? nav.GroundHeight(worldX / WorldScale.MetersPerUnit, worldZ / WorldScale.MetersPerUnit) * WorldScale.MetersPerUnit : 0f;

        public bool RayGround(Ray ray, out Num.Vector2 simPoint)
        {
            const float invScale = 1f / WorldScale.MetersPerUnit;
            var start = new Num.Vector3(ray.origin.x * invScale, ray.origin.z * invScale, ray.origin.y * invScale);
            var d = ray.direction;
            float dSqr = d.sqrMagnitude;
            if (MathF.Abs(dSqr - 1f) > 1e-4f && dSqr > 1e-12f)
                d /= MathF.Sqrt(dSqr);
            var along = new Num.Vector3(d.x, d.z, d.y);

            var activeNav = shownZone == MansionZone && nav.MansionSubGrid != null ? nav.MansionSubGrid : nav;
            var heights = activeNav.Heights;
            int hw = activeNav.HeightWidth;
            int hh = activeNav.HeightHeight;
            if (!activeNav.IsLoaded || hw < 1 || hh < 1 || heights.Length != hw * hh)
            {
                if (MathF.Abs(along.Z) < 0.0001f) { simPoint = default; return false; }
                var flat = start - along * (start.Z / along.Z);
                simPoint = new Num.Vector2(flat.X, flat.Y);
                return true;
            }

            // Skip empty sky above max Fuyuki elevation (~9.5m) before stepping at 24u.
            float travelled = 0f;
            if (start.Z > RaySkySkipCeilingUnits && along.Z < -0.001f)
                travelled = MathF.Max(0f, (RaySkySkipCeilingUnits - start.Z) / along.Z);

            float previous = travelled;
            bool hit = false;

            if (hw >= 2 && hh >= 2)
            {
                float invCell = 1f / activeNav.HeightCell;
                float rayShiftX = shownZone == SnowZone && shownSnowSlot > 0 ? MapNavGrid.SnowSlotOffsetX(shownSnowSlot) : 0f;
                float fxStart = (start.X + rayShiftX - activeNav.OriginX) * invCell - 0.5f;
                float fyStart = (start.Y - activeNav.OriginY) * invCell - 0.5f;
                float dfx = along.X * invCell;
                float dfy = along.Y * invCell;
                float stepFx = dfx * RayStepUnits;
                float stepFy = dfy * RayStepUnits;
                float stepZ = along.Z * RayStepUnits;
                int maxCol = hw - 2;
                int maxRow = hh - 2;

                float fx = fxStart + dfx * travelled;
                float fy = fyStart + dfy * travelled;
                float z = start.Z + along.Z * travelled;
                while (travelled < RayMaxUnits)
                {
                    if (z <= SampleHeightSpan(heights, hw, maxCol, maxRow, fx, fy)) { hit = true; break; }
                    previous = travelled;
                    travelled += RayStepUnits;
                    fx += stepFx;
                    fy += stepFy;
                    z += stepZ;
                }
                if (!hit)
                {
                    if (along.Z >= -0.01f)
                    {
                        float hLen = MathF.Sqrt(along.X * along.X + along.Y * along.Y);
                        if (hLen < 1e-4f) { simPoint = default; return false; }
                        simPoint = new Num.Vector2(start.X + along.X / hLen * 2400f, start.Y + along.Y / hLen * 2400f);
                        return true;
                    }
                    var flat = start - along * (start.Z / along.Z);
                    simPoint = new Num.Vector2(flat.X, flat.Y);
                    return true;
                }

                for (int i = 0; i < 8; i++)
                {
                    float mid = (previous + travelled) * 0.5f;
                    float midZ = start.Z + along.Z * mid;
                    if (midZ <= SampleHeightSpan(heights, hw, maxCol, maxRow, fxStart + dfx * mid, fyStart + dfy * mid))
                        travelled = mid;
                    else
                        previous = mid;
                }
            }
            else
            {
                while (travelled < RayMaxUnits)
                {
                    var pt = start + along * travelled;
                    if (pt.Z <= nav.GroundHeight(pt.X, pt.Y)) { hit = true; break; }
                    previous = travelled;
                    travelled += RayStepUnits;
                }
                if (!hit)
                {
                    if (along.Z >= -0.01f)
                    {
                        float hLen = MathF.Sqrt(along.X * along.X + along.Y * along.Y);
                        if (hLen < 1e-4f) { simPoint = default; return false; }
                        simPoint = new Num.Vector2(start.X + along.X / hLen * 2400f, start.Y + along.Y / hLen * 2400f);
                        return true;
                    }
                    var flat = start - along * (start.Z / along.Z);
                    simPoint = new Num.Vector2(flat.X, flat.Y);
                    return true;
                }

                for (int i = 0; i < 8; i++)
                {
                    float mid = (previous + travelled) * 0.5f;
                    var pt = start + along * mid;
                    if (pt.Z <= nav.GroundHeight(pt.X, pt.Y)) travelled = mid;
                    else previous = mid;
                }
            }

            simPoint = new Num.Vector2(start.X + along.X * travelled, start.Y + along.Y * travelled);
            return true;
        }

        public bool RayGroundOrWall(Ray ray, float maxSimRange, out Num.Vector2 simPoint, float wallBackoffSim = 24f)
        {
            simPoint = default;
            if (maxSimRange <= 0f) return false;
            var d = ray.direction;
            float dSqr = d.sqrMagnitude;
            if (dSqr < 1e-12f) return false;
            if (MathF.Abs(dSqr - 1f) > 1e-4f)
                d /= MathF.Sqrt(dSqr);

            const float invScale = 1f / WorldScale.MetersPerUnit;
            const float scale = WorldScale.MetersPerUnit;
            var unitRay = new Ray(ray.origin, d);
            var start = new Num.Vector3(ray.origin.x * invScale, ray.origin.z * invScale, ray.origin.y * invScale);
            var along = new Num.Vector3(d.x, d.z, d.y);
            float horizSpeed = MathF.Sqrt(along.X * along.X + along.Y * along.Y);
            var dir2D = horizSpeed > 1e-5f ? new Num.Vector2(along.X / horizSpeed, along.Y / horizSpeed) : default;
            float maxTravelSim = horizSpeed > 1e-5f
                ? MathF.Min(maxSimRange / horizSpeed, maxSimRange * 2.5f)
                : maxSimRange * 2.5f;

            bool hasHit = false;
            float bestT = maxTravelSim;
            bool bestIsWall = false;
            Num.Vector2 bestPoint = default;

            // (a) Active zone building occluders: AABB early-out then local OBB test.
            string activeZone = string.IsNullOrEmpty(shownZone) ? ArenaZone : shownZone;
            float maxTravelMeters = bestT * scale;
            for (int i = 0; i < occluders.Count; i++)
            {
                var entry = occluders[i];
                if (entry.Renderer == null || entry.Zone != activeZone || !entry.Renderer.gameObject.activeInHierarchy)
                    continue;
                if (!entry.WorldBounds.IntersectRay(unitRay, out float worldDist) || worldDist > maxTravelMeters)
                    continue;

                var worldToLocal = entry.Renderer.transform.worldToLocalMatrix;
                Vector3 localOrigin = worldToLocal.MultiplyPoint3x4(unitRay.origin);
                Vector3 localDir = worldToLocal.MultiplyVector(unitRay.direction);
                float localDirLen = localDir.magnitude;
                if (localDirLen < 1e-6f) continue;

                var localRay = new Ray(localOrigin, localDir / localDirLen);
                if (!entry.LocalBounds.IntersectRay(localRay, out float localDist) || localDist <= 1e-4f)
                    continue;

                float hitDistMeters = localDist / localDirLen;
                float hitSimT = hitDistMeters * invScale;
                if (hitSimT > 0f && hitSimT < bestT)
                {
                    bestT = hitSimT;
                    maxTravelMeters = hitDistMeters;
                    hasHit = true;
                    bestIsWall = true;
                    bestPoint = new Num.Vector2(start.X + along.X * hitSimT, start.Y + along.Y * hitSimT);
                }
            }

            // (b) Terrain height + (c) Nav blocked wall cells up to closest occluder hit.
            bool hasWalkable = false;
            Num.Vector2 lastWalkable = default;
            if (!nav.IsLoaded)
            {
                if (along.Z < -1e-4f && start.Z > 0f)
                {
                    float flatT = -start.Z / along.Z;
                    if (flatT > 0f && flatT <= bestT)
                    {
                        bestT = flatT;
                        hasHit = true;
                        bestIsWall = false;
                        bestPoint = new Num.Vector2(start.X + along.X * flatT, start.Y + along.Y * flatT);
                    }
                }
            }
            else
            {
                const float stepSim = 16f;
                const float navWallHeightSim = 220f;
                var heights = nav.Heights;
                int hw = nav.HeightWidth;
                int hh = nav.HeightHeight;
                bool fastHeight = hw >= 2 && hh >= 2 && heights.Length == hw * hh;
                float invCell = fastHeight ? 1f / nav.HeightCell : 0f;
                int maxCol = fastHeight ? hw - 2 : 0;
                int maxRow = fastHeight ? hh - 2 : 0;

                float marchLimit = bestT;
                hasWalkable = !nav.IsBlocked(start.X, start.Y);
                lastWalkable = new Num.Vector2(start.X, start.Y);
                float prevT = 0f;
                float t = 0f;

                while (t < marchLimit)
                {
                    float nextT = t + stepSim;
                    if (nextT > marchLimit) nextT = marchLimit;

                    float px = start.X + along.X * nextT;
                    float py = start.Y + along.Y * nextT;
                    float pz = start.Z + along.Z * nextT;
                    float groundZ = SampleNavGround(nav, heights, hw, maxCol, maxRow, invCell, fastHeight, px, py);

                    bool blocked = nav.IsBlocked(px, py);
                    if (blocked && pz <= groundZ + navWallHeightSim && (hasWalkable || nextT >= 48f))
                    {
                        float lo = prevT;
                        float hi = nextT;
                        if (hasWalkable)
                        {
                            for (int b = 0; b < 5; b++)
                            {
                                float mid = (lo + hi) * 0.5f;
                                float mx = start.X + along.X * mid;
                                float my = start.Y + along.Y * mid;
                                if (nav.IsBlocked(mx, my)) hi = mid;
                                else lo = mid;
                            }
                        }
                        if (hi <= bestT)
                        {
                            var wallPt = new Num.Vector2(start.X + along.X * hi, start.Y + along.Y * hi);
                            float backDist = wallBackoffSim > 0f && horizSpeed > 1e-5f
                                ? MathF.Min(wallBackoffSim, hi * horizSpeed)
                                : 0f;
                            var backed = backDist > 0f ? wallPt - dir2D * backDist : wallPt;
                            if (nav.IsBlocked(backed.X, backed.Y) && hasWalkable)
                                backed = lastWalkable;
                            bestT = hi;
                            hasHit = true;
                            bestIsWall = false;
                            bestPoint = backed;
                        }
                        break;
                    }

                    if (pz <= groundZ)
                    {
                        float lo = prevT;
                        float hi = nextT;
                        for (int b = 0; b < 6; b++)
                        {
                            float mid = (lo + hi) * 0.5f;
                            float mx = start.X + along.X * mid;
                            float my = start.Y + along.Y * mid;
                            float mz = start.Z + along.Z * mid;
                            if (mz <= SampleNavGround(nav, heights, hw, maxCol, maxRow, invCell, fastHeight, mx, my))
                                hi = mid;
                            else
                                lo = mid;
                        }
                        if (hi <= bestT)
                        {
                            bestT = hi;
                            hasHit = true;
                            bestIsWall = false;
                            bestPoint = new Num.Vector2(start.X + along.X * hi, start.Y + along.Y * hi);
                        }
                        break;
                    }

                    if (!blocked)
                    {
                        hasWalkable = true;
                        lastWalkable = new Num.Vector2(px, py);
                    }

                    prevT = nextT;
                    t = nextT;
                }
            }

            if (!hasHit) return false;
            if (bestIsWall && wallBackoffSim > 0f && horizSpeed > 1e-5f)
            {
                float backDist = MathF.Min(wallBackoffSim, bestT * horizSpeed);
                bestPoint -= dir2D * backDist;
                if (nav.IsLoaded && nav.IsBlocked(bestPoint.X, bestPoint.Y) && hasWalkable)
                    bestPoint = lastWalkable;
            }
            if (horizSpeed > 1e-5f)
            {
                float dx = bestPoint.X - start.X;
                float dy = bestPoint.Y - start.Y;
                float limit = maxSimRange + 1f;
                if (dx * dx + dy * dy > limit * limit) return false;
            }
            simPoint = bestPoint;
            return true;
        }

        static float SampleNavGround(
            MapNavGrid grid, ReadOnlySpan<float> heights, int hw, int maxCol, int maxRow,
            float invCell, bool fastHeight, float sx, float sy)
        {
            if (fastHeight)
            {
                if (grid.MansionSubGrid != null && MapNavGrid.IsInsideMansionBounds(sx, sy, 512f))
                    return grid.MansionSubGrid.GroundHeight(sx, sy);
                if (grid.HasSnowZone && MapNavGrid.TryGetShiftedSnowOffsetX(sx, sy, out float sdx))
                    sx += sdx;
                return SampleHeightSpan(heights, hw, maxCol, maxRow,
                    (sx - grid.OriginX) * invCell - 0.5f,
                    (sy - grid.OriginY) * invCell - 0.5f);
            }
            return grid.GroundHeight(sx, sy);
        }

        static float SampleHeightSpan(ReadOnlySpan<float> heights, int hw, int maxCol, int maxRow, float fx, float fy)
        {
            int col = !(fx > 0f) ? 0 : (fx >= maxCol ? maxCol : (int)fx);
            int row = !(fy > 0f) ? 0 : (fy >= maxRow ? maxRow : (int)fy);
            float tx = fx - col;
            tx = !(tx > 0f) ? 0f : (tx > 1f ? 1f : tx);
            float ty = fy - row;
            ty = !(ty > 0f) ? 0f : (ty > 1f ? 1f : ty);
            int at = row * hw + col;
            float h00 = heights[at];
            float low = h00 + (heights[at + 1] - h00) * tx;
            float h10 = heights[at + hw];
            float high = h10 + (heights[at + hw + 1] - h10) * tx;
            return low + (high - low) * ty;
        }

        public Vector3 ClampFocus(Vector3 focusWorld)
        {
            if (metadata == null) return focusWorld;
            Rect walk = metadata.WalkBounds;
            if (!string.IsNullOrEmpty(shownZone))
            {
                bool found = false;
                if (metadata.Zones != null)
                {
                    for (int i = 0; i < metadata.Zones.Length; i++)
                    {
                        if (metadata.Zones[i].Name == shownZone && metadata.Zones[i].WalkBounds.width > 0f)
                        {
                            walk = metadata.Zones[i].WalkBounds;
                            found = true;
                            break;
                        }
                    }
                }
                if (!found && shownZone == SnowZone)
                    walk = SnowZoneWalkBoundsOf(shownSnowSlot);
                else if (found && shownZone == SnowZone && shownSnowSlot > 0)
                    walk = new Rect(walk.x - MapNavGrid.SnowSlotOffsetX(shownSnowSlot), walk.y, walk.width, walk.height);
                else if (!found && shownZone == DuelZone)
                    walk = DuelArenaOnlyCamera ? DuelArenaOnlyWalkBounds : DuelZoneWalkBounds;
                else if (!found && shownZone == VoidZone)
                    walk = VoidZoneWalkBounds;
                else if (!found && shownZone == MansionZone)
                    walk = MansionZoneWalkBounds;
            }
            if (walk.width <= 0f || walk.height <= 0f) return focusWorld;
            float s = WorldScale.MetersPerUnit;
            float x = Mathf.Clamp(focusWorld.x, walk.xMin * s, walk.xMax * s);
            float z = Mathf.Clamp(focusWorld.z, walk.yMin * s, walk.yMax * s);
            return new Vector3(x, focusWorld.y, z);
        }

        public Vector3 SoftenFocus(Vector3 focusWorld)
        {
            if (metadata == null || shownZone != ArenaZone || metadata.WalkBounds.width <= 0f)
                return focusWorld;

            Rect walk = metadata.WalkBounds;
            float x = SoftClamp(focusWorld.x / WorldScale.MetersPerUnit, walk.xMin + ViewInsetSide, walk.xMax - ViewInsetSide);
            float y = SoftClamp(focusWorld.z / WorldScale.MetersPerUnit, walk.yMin + ViewInsetBottom, walk.yMax - ViewInsetTop);
            return new Vector3(x * WorldScale.MetersPerUnit, focusWorld.y, y * WorldScale.MetersPerUnit);
        }

        static float SoftClamp(float value, float low, float high)
        {
            if (low >= high) return (low + high) * 0.5f;
            if (value < low + ViewSoft)
                return low + ViewSoft * MathF.Exp(-(low + ViewSoft - value) / ViewSoft);
            if (value > high - ViewSoft)
                return high - ViewSoft * MathF.Exp(-(value - (high - ViewSoft)) / ViewSoft);
            return value;
        }

        public void ShowZone(string zoneName, int snowSlot = 0)
        {
            if (string.IsNullOrEmpty(zoneName)) return;
            int nextSlot = zoneName == SnowZone && snowSlot > 0 && snowSlot < MapNavGrid.MaxSnowArenaSlots ? snowSlot : 0;
            if (zoneName == shownZone && nextSlot == shownSnowSlot) return;
            if (arenaLayers.Count == 0) CollectLayers();
            bool leavingSnow = shownZone == SnowZone && zoneName != SnowZone;
            shownZone = zoneName;
            shownSnowSlot = nextSlot;
            bool isArena = zoneName == ArenaZone;
            foreach (var layer in arenaLayers)
            {
                if (layer != null) layer.gameObject.SetActive(isArena);
            }
            if (zonesExtra != null)
            {
                zonesExtra.gameObject.SetActive(!isArena);
                foreach (var kv in extraZones)
                {
                    if (kv.Value != null) kv.Value.gameObject.SetActive(!isArena && kv.Key == zoneName);
                }
            }
            if (zoneName == SnowZone)
                LenSnowArenaView.RelocateIfActive(shownSnowSlot);
            else if (leavingSnow)
                LenSnowArenaView.OnZoneLeft();
        }

        public void ShowZoneForWorld(Vector3 worldPos) => ShowZoneForSimPoint(WorldScale.ToSim(worldPos));

        public void ShowZoneForSimPoint(Num.Vector2 sim)
        {
            string zone = ArenaZone;
            int snowSlot = 0;
            var zonePt = new Vector2(sim.X, sim.Y);
            if (MansionZoneBounds.Contains(zonePt))
            {
                zone = MansionZone;
            }
            else if (metadata != null && metadata.Zones != null)
            {
                for (int i = 0; i < metadata.Zones.Length; i++)
                {
                    var z = metadata.Zones[i];
                    if (z.Name != ArenaZone && z.Bounds.Contains(zonePt))
                    {
                        zone = z.Name;
                        break;
                    }
                }
            }
            int detectedSnowSlot = MapNavGrid.SnowArenaSlotOf(sim.X, sim.Y);
            if (zone == ArenaZone && detectedSnowSlot >= 0)
            {
                zone = SnowZone;
                snowSlot = detectedSnowSlot;
            }
            else if (zone == ArenaZone && DuelZoneBounds.Contains(zonePt))
            {
                zone = DuelZone;
            }
            else if (zone == ArenaZone && VoidZoneWalkBounds.Contains(zonePt))
            {
                zone = VoidZone;
            }
            ShowZone(zone, snowSlot);
        }

        public void UpdateView(Vector3 camPos, Vector3 watchedWorld, bool hasHero, float dt)
        {
            int perfTok = Fbt.Core.PerfSpikeTracker.BeginScope(Fbt.Core.PerfScope.Map);
            try { UpdateViewCore(camPos, watchedWorld, hasHero, dt); }
            finally { Fbt.Core.PerfSpikeTracker.EndScope(Fbt.Core.PerfScope.Map, perfTok); }
        }

        void UpdateViewCore(Vector3 camPos, Vector3 watchedWorld, bool hasHero, float dt)
        {
            ShowZoneForWorld(watchedWorld);

            occluderTimer -= dt;
            bool recheck = occluderTimer <= 0f;
            int probeCount = 0;
            float rayMinX = camPos.x, rayMaxX = camPos.x;
            float rayMinY = camPos.y, rayMaxY = camPos.y;
            float rayMinZ = camPos.z, rayMaxZ = camPos.z;
            if (recheck)
            {
                occluderTimer = OccluderCheckInterval;
                if (hasHero)
                {
                    for (int i = 0; i < HeroProbesUnits.Length; i++)
                    {
                        var o = HeroProbesUnits[i];
                        var pt = watchedWorld + new Vector3(o.X, o.Z, o.Y) * WorldScale.MetersPerUnit;
                        var dir = pt - camPos;
                        float len = dir.magnitude;
                        if (len < 1e-4f) continue;
                        probeRays[probeCount++] = new ProbeRay
                        {
                            Point = pt,
                            Ray = new Ray(camPos, dir / len),
                            Length = len,
                        };
                        if (pt.x < rayMinX) rayMinX = pt.x;
                        if (pt.x > rayMaxX) rayMaxX = pt.x;
                        if (pt.y < rayMinY) rayMinY = pt.y;
                        if (pt.y > rayMaxY) rayMaxY = pt.y;
                        if (pt.z < rayMinZ) rayMinZ = pt.z;
                        if (pt.z > rayMaxZ) rayMaxZ = pt.z;
                    }
                }
            }

            float fadeOut = 1f - MathF.Exp(-dt * FadeOutSpeed);
            float fadeIn = 1f - MathF.Exp(-dt * FadeInSpeed);

            for (int i = occluders.Count - 1; i >= 0; i--)
            {
                var entry = occluders[i];
                if (entry.Renderer == null)
                {
                    occluders.RemoveAt(i);
                    continue;
                }
                if (entry.Zone != shownZone) continue;

                if (recheck)
                {
                    bool hit = false;
                    if (probeCount > 0)
                    {
                        var wb = entry.WorldBounds;
                        var bMin = wb.min;
                        var bMax = wb.max;
                        // Keep rooftops solid when the watched hero stands on or above this building (including pitched roofs with antennas).
                        bool heroAboveRoof = hasHero
                            && (watchedWorld.y >= bMax.y - 0.65f
                                || (watchedWorld.x >= bMin.x && watchedWorld.x <= bMax.x
                                    && watchedWorld.z >= bMin.z && watchedWorld.z <= bMax.z
                                    && watchedWorld.y >= bMax.y - 2.25f
                                    && watchedWorld.y >= GroundHeightWorld(watchedWorld.x, watchedWorld.z) + 1.10f));
                        if (!heroAboveRoof
                            && bMax.x >= rayMinX && bMin.x <= rayMaxX
                            && bMax.y >= rayMinY && bMin.y <= rayMaxY
                            && bMax.z >= rayMinZ && bMin.z <= rayMaxZ)
                        {
                            hit = BlocksCamera(entry, camPos, probeRays, probeCount);
                        }
                    }
                    entry.Blocking = hit;
                    if (hit) entry.Hold = FadeHoldSeconds;
                }

                float hold = MathF.Max(0f, entry.Hold - dt);
                if (entry.Blocking) hold = FadeHoldSeconds;
                entry.Hold = hold;

                float target = hold > 0f ? FadedAlpha : 1f;
                if (Mathf.Approximately(entry.Alpha, target)) continue;

                entry.Alpha = Mathf.Lerp(entry.Alpha, target, hold > 0f ? fadeOut : fadeIn);
                if (Mathf.Abs(entry.Alpha - target) < 0.005f) entry.Alpha = target;
                ApplyFade(entry, entry.Alpha);
            }
        }

        public bool TryGetSpawn(int team, int slotIndex, out Num.Vector2 simPos)
        {
            if (spawnsRoot != null)
            {
                string groupName = (team % 2 == 0) ? "Left" : "Right";
                var group = spawnsRoot.Find(groupName);
                if (group != null && group.childCount > 0)
                {
                    var child = group.GetChild(Mathf.Abs(slotIndex) % group.childCount);
                    simPos = WorldScale.ToSim(child.position);
                    return true;
                }
            }
            if (metadata != null)
            {
                var list = (team % 2 == 0) ? metadata.LeftSpawns : metadata.RightSpawns;
                if (list != null && list.Length > 0)
                {
                    var s = list[Mathf.Abs(slotIndex) % list.Length];
                    simPos = new Num.Vector2(s.x, s.y);
                    return true;
                }
            }
            simPos = default;
            return false;
        }

        Num.Vector2? ResolveSpawn(int team, int slotIndex) =>
            TryGetSpawn(team, slotIndex, out var pos) ? pos : (Num.Vector2?)null;

        public bool TryGetTeamSpawnCenter(int team, out Num.Vector2 center)
        {
            if (spawnsRoot != null)
            {
                string groupName = (team % 2 == 0) ? "Left" : "Right";
                var group = spawnsRoot.Find(groupName);
                if (group != null && group.childCount > 0)
                {
                    Num.Vector2 sum = default;
                    for (int i = 0; i < group.childCount; i++)
                        sum += WorldScale.ToSim(group.GetChild(i).position);
                    center = sum / group.childCount;
                    return true;
                }
            }
            if (metadata != null)
            {
                var list = (team % 2 == 0) ? metadata.LeftSpawns : metadata.RightSpawns;
                if (list != null && list.Length > 0)
                {
                    Num.Vector2 sum = default;
                    for (int i = 0; i < list.Length; i++)
                        sum += new Num.Vector2(list[i].x, list[i].y);
                    center = sum / list.Length;
                    return true;
                }
            }
            center = default;
            return false;
        }

        (Num.Vector2 team0Spawn, Num.Vector2 team1Spawn, Num.Vector2? zoneCenter, Num.Vector2[] zoneGrid)? ResolveMatchGeometry()
        {
            if (!TryGetTeamSpawnCenter(0, out var s0) || !TryGetTeamSpawnCenter(1, out var s1))
                return null;
            if (metadata != null && metadata.OverrideCaptureZone)
                return (s0, s1, new Num.Vector2(metadata.CaptureZoneCenter.x, metadata.CaptureZoneCenter.y), null);
            Num.Vector2[] grid = null;
            if (metadata != null && metadata.CaptureZonePositions != null && metadata.CaptureZonePositions.Length == RoundState.ZoneSlotCount)
            {
                grid = new Num.Vector2[RoundState.ZoneSlotCount];
                for (int i = 0; i < grid.Length; i++)
                    grid[i] = new Num.Vector2(metadata.CaptureZonePositions[i].x, metadata.CaptureZonePositions[i].y);
            }
            return (s0, s1, null, grid);
        }

        void CollectLayers()
        {
            arenaLayers.Clear();
            AddArenaLayer(arenaBase);
            AddArenaLayer(relief);
            AddArenaLayer(river);
            AddArenaLayer(cityDress);
            AddArenaLayer(trees);
            AddArenaLayer(outskirtsPort);
            AddArenaLayer(streetLamps);

            extraZones.Clear();
            if (zonesExtra != null)
            {
                for (int i = 0; i < zonesExtra.childCount; i++)
                {
                    var child = zonesExtra.GetChild(i);
                    extraZones[child.name] = child;
                }
            }
        }

        void AddArenaLayer(Transform t)
        {
            if (t != null) arenaLayers.Add(t);
        }

        void CollectOccluders()
        {
            ClearBuildingVisualCache();
            occluders.Clear();
            if (arenaBase != null) CollectOccludersUnder(arenaBase, ArenaZone, filterToArenaWalk: false);
            if (cityDress != null) CollectOccludersUnder(cityDress, ArenaZone, filterToArenaWalk: true);
            foreach (var kv in extraZones)
            {
                if (kv.Value != null) CollectOccludersUnder(kv.Value, kv.Key, filterToArenaWalk: false);
            }
        }

        static bool IsExcludedOccluderName(string nm) =>
            nm.StartsWith("o_light_pole", StringComparison.Ordinal)
            || nm.StartsWith("o_jp_fountain", StringComparison.Ordinal)
            || nm.StartsWith("o_jp_arch_bridge", StringComparison.Ordinal)
            || nm.StartsWith("jp_", StringComparison.Ordinal);

        void CollectOccludersUnder(Transform root, string zoneName, bool filterToArenaWalk)
        {
            Rect walk = metadata != null ? metadata.WalkBounds : default;
            bool checkWalk = filterToArenaWalk && walk.width > 0f;
            Rect allowed = checkWalk
                ? new Rect(walk.xMin - CityOccluderMarginUnits, walk.yMin - CityOccluderMarginUnits,
                    walk.width + CityOccluderMarginUnits * 2f, walk.height + CityOccluderMarginUnits * 2f)
                : default;

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in renderers)
            {
                if (mr == null || !mr.enabled || !mr.gameObject.activeSelf) continue;
                string nm = mr.gameObject.name;
                var role = mr.GetComponent<MapSurfaceRole>();
                bool explicitOcc = role != null && role.IsOccluder;
                bool isOcc = role != null ? role.IsOccluder : (nm.StartsWith("o_", StringComparison.Ordinal) && !IsExcludedOccluderName(nm));
                if (!isOcc) continue;

                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                var wb = mr.bounds;
                if (wb.size.sqrMagnitude < 1e-4f)
                    wb = TransformMeshBounds(mr.transform.localToWorldMatrix, mf.sharedMesh.bounds);
                if (!explicitOcc && wb.size.y < MinOccluderHeightMeters) continue;
                if (checkWalk)
                {
                    var simCenter = WorldScale.ToSim(wb.center);
                    if (!allowed.Contains(new Vector2(simCenter.X, simCenter.Y))) continue;
                }

                wb.Expand(OccluderPadMeters * 2f);
                var lb = mf.sharedMesh.bounds;
                // Slight inset on X/Z so grazing roof-eave rays don't prematurely fade adjacent houses.
                Vector3 shrink = new Vector3(
                    Mathf.Min(lb.size.x * 0.12f, 0.25f),
                    0f,
                    Mathf.Min(lb.size.z * 0.12f, 0.25f));
                lb.size = Vector3.Max(lb.size - shrink, new Vector3(0.1f, 0.1f, 0.1f));

                occluders.Add(new OccluderEntry
                {
                    Renderer = mr,
                    Zone = zoneName,
                    WorldBounds = wb,
                    LocalBounds = lb,
                });
            }
        }

        static bool BlocksCamera(OccluderEntry entry, Vector3 camPos, ProbeRay[] probes, int probeCount)
        {
            var wb = entry.WorldBounds;
            bool invReady = false;
            Matrix4x4 worldToLocal = Matrix4x4.identity;
            Vector3 localCam = camPos;

            for (int i = 0; i < probeCount; i++)
            {
                ref readonly var p = ref probes[i];
                if (!wb.IntersectRay(p.Ray, out float dist) || dist > p.Length) continue;

                if (!invReady)
                {
                    worldToLocal = entry.Renderer.transform.worldToLocalMatrix;
                    localCam = worldToLocal.MultiplyPoint3x4(camPos);
                    invReady = true;
                }

                Vector3 localDelta = worldToLocal.MultiplyPoint3x4(p.Point) - localCam;
                float localLen = localDelta.magnitude;
                if (localLen < 1e-4f) continue;
                var localRay = new Ray(localCam, localDelta / localLen);
                if (entry.LocalBounds.IntersectRay(localRay, out float localDist) && localDist <= localLen)
                    return true;
            }
            return false;
        }

        void ApplyFade(OccluderEntry entry, float alpha)
        {
            var r = entry.Renderer;
            bool fading = alpha < 0.999f;
            if (fading != entry.Faded)
            {
                entry.Faded = fading;
                if (entry.OrigMaterials == null)
                {
                    entry.OrigMaterials = r.sharedMaterials;
                    entry.FadeMaterials = new Material[entry.OrigMaterials.Length];
                    for (int s = 0; s < entry.OrigMaterials.Length; s++)
                        entry.FadeMaterials[s] = GetFadedCopy(entry.OrigMaterials[s]);
                }

                r.sharedMaterials = fading ? entry.FadeMaterials : entry.OrigMaterials;
                if (!fading)
                    r.SetPropertyBlock(null);
            }

            if (fading)
            {
                fadeBlock ??= new MaterialPropertyBlock();
                fadeBlock.Clear();
                fadeBlock.SetFloat(FadeAlphaId, alpha);
                r.SetPropertyBlock(fadeBlock);
            }
        }

        Material GetFadedCopy(Material orig)
        {
            if (orig == null) return null;
            if (fadedCopies.TryGetValue(orig, out var cached)) return cached;

            Material copy;
            if (orig.shader != null && orig.shader.name.Contains("Universal Render Pipeline/Lit", StringComparison.Ordinal))
            {
                if (ditherBuildingShader == null)
                    ditherBuildingShader = Shader.Find("Fbt/Map/FuyukiBuilding");
                copy = ditherBuildingShader != null
                    ? new Material(ditherBuildingShader) { name = orig.name + " (DitherFade)" }
                    : new Material(orig) { name = orig.name + " (DitherFade)" };

                if (orig.HasProperty(BaseMapId))
                {
                    var tex = orig.GetTexture(BaseMapId);
                    if (tex != null) copy.SetTexture(BaseMapId, tex);
                    copy.SetTextureScale(BaseMapId, orig.GetTextureScale(BaseMapId));
                    copy.SetTextureOffset(BaseMapId, orig.GetTextureOffset(BaseMapId));
                }
                if (orig.HasProperty(BaseColorId)) copy.SetColor(BaseColorId, orig.GetColor(BaseColorId));
                if (orig.HasProperty(SmoothnessId)) copy.SetFloat(SmoothnessId, orig.GetFloat(SmoothnessId));
                if (orig.HasProperty(MetallicId)) copy.SetFloat(MetallicId, orig.GetFloat(MetallicId));
                if (orig.HasProperty(CullId)) copy.SetFloat(CullId, orig.GetFloat(CullId));
                if (orig.IsKeywordEnabled("_ALPHATEST_ON"))
                {
                    copy.EnableKeyword("_ALPHATEST_ON");
                    if (orig.HasProperty(CutoffId)) copy.SetFloat(CutoffId, orig.GetFloat(CutoffId));
                }
                if (orig.IsKeywordEnabled("_NORMALMAP") && orig.HasProperty(BumpMapId))
                {
                    var bump = orig.GetTexture(BumpMapId);
                    if (bump != null)
                    {
                        copy.SetTexture(BumpMapId, bump);
                        if (orig.HasProperty(BumpScaleId)) copy.SetFloat(BumpScaleId, orig.GetFloat(BumpScaleId));
                        copy.EnableKeyword("_NORMALMAP");
                    }
                }
                if (orig.IsKeywordEnabled("_EMISSION") && orig.HasProperty(EmissionColorId))
                {
                    copy.SetColor(EmissionColorId, orig.GetColor(EmissionColorId));
                    if (orig.HasProperty(EmissionMapId))
                    {
                        var emTex = orig.GetTexture(EmissionMapId);
                        if (emTex != null) copy.SetTexture(EmissionMapId, emTex);
                    }
                    copy.EnableKeyword("_EMISSION");
                }
                copy.EnableKeyword("_FBT_DITHER_FADE");
                copy.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                copy = new Material(orig) { name = orig.name + " (DitherFade)" };
                if (copy.HasProperty(SrcBlendId)) copy.SetFloat(SrcBlendId, (float)BlendMode.One);
                if (copy.HasProperty(DstBlendId)) copy.SetFloat(DstBlendId, (float)BlendMode.Zero);
                if (copy.HasProperty(ZWriteId)) copy.SetFloat(ZWriteId, 1f);
                copy.EnableKeyword("_FBT_DITHER_FADE");
                copy.renderQueue = (int)RenderQueue.AlphaTest;
            }

            fadedCopies[orig] = copy;
            return copy;
        }

        void OnDrawGizmosSelected()
        {
            if (metadata == null) return;
            Gizmos.color = Color.green;
            DrawSimRect(metadata.WalkBounds, 4f);
            if (metadata.Zones != null)
            {
                Gizmos.color = Color.cyan;
                foreach (var z in metadata.Zones)
                {
                    if (z.Name != ArenaZone) DrawSimRect(z.WalkBounds, 4f);
                }
            }
            if (metadata.LeftSpawns != null)
            {
                Gizmos.color = new Color(0.25f, 0.6f, 1f);
                foreach (var s in metadata.LeftSpawns)
                    Gizmos.DrawSphere(new Vector3(s.x, s.z, s.y) * WorldScale.MetersPerUnit, 0.5f);
            }
            if (metadata.RightSpawns != null)
            {
                Gizmos.color = new Color(1f, 0.35f, 0.25f);
                foreach (var s in metadata.RightSpawns)
                    Gizmos.DrawSphere(new Vector3(s.x, s.z, s.y) * WorldScale.MetersPerUnit, 0.5f);
            }
            if (metadata.CaptureZonePositions != null && metadata.CaptureZonePositions.Length == RoundState.ZoneSlotCount)
            {
                float u = WorldScale.MetersPerUnit;
                float r = RoundState.DefaultZoneRadius * u;
                for (int i = 0; i < metadata.CaptureZonePositions.Length; i++)
                {
                    int col = i / RoundState.ZoneRowCount;
                    Gizmos.color = col < 2 ? new Color(0.35f, 0.72f, 1f, 0.85f)
                        : col == 2 ? new Color(1f, 0.86f, 0.32f, 0.9f)
                        : new Color(1f, 0.45f, 0.35f, 0.85f);
                    var p = metadata.CaptureZonePositions[i];
                    var c = new Vector3(p.x * u, 4f, p.y * u);
                    DrawSimCircle(c, r, 32);
                }
            }
        }

        static void DrawSimCircle(Vector3 center, float radius, int segs)
        {
            float step = Mathf.PI * 2f / segs;
            var prev = center + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segs; i++)
            {
                float a = i * step;
                var next = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        static void DrawSimRect(Rect r, float heightMeters)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            float u = WorldScale.MetersPerUnit;
            var a = new Vector3(r.xMin * u, heightMeters, r.yMin * u);
            var b = new Vector3(r.xMax * u, heightMeters, r.yMin * u);
            var c = new Vector3(r.xMax * u, heightMeters, r.yMax * u);
            var d = new Vector3(r.xMin * u, heightMeters, r.yMax * u);
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }
    }
}
