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
    public sealed class MapWorld : MonoBehaviour
    {
        public const string ArenaZone = "arena";
        public const float FadedAlpha = 0.22f;
        public const float FadeOutSpeed = 10f;
        public const float FadeInSpeed = 5.5f;
        public const float FadeHoldSeconds = 0.12f;
        public const float OccluderCheckInterval = 1f / 30f;
        public const float OccluderPadMeters = 0.12f;
        public const float RayStepUnits = 24f;
        public const float RayMaxUnits = 12000f;
        public const float CityOccluderMarginUnits = 500f;

        // Arena camera view insets (Source units) so the hero doesn't slide under HUD edges.
        public const float ViewInsetSide = 420f;
        public const float ViewInsetBottom = 260f;
        public const float ViewInsetTop = 300f;
        public const float ViewSoft = 320f;

        static readonly Num.Vector3[] HeroProbesUnits =
        {
            new Num.Vector3(0f, 0f, 20f),
            new Num.Vector3(0f, 0f, 90f),
            new Num.Vector3(0f, 0f, 170f),
            new Num.Vector3(-55f, 0f, 90f),
            new Num.Vector3(55f, 0f, 90f),
        };

        static readonly int FadeAlphaId = Shader.PropertyToID("_FadeAlpha");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        static readonly int BlendId = Shader.PropertyToID("_Blend");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        sealed class OccluderEntry
        {
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public string Zone;
            public Bounds WorldBounds;
            public float Alpha = 1f;
            public bool Faded;
            public bool Blocking;
            public float Hold;
            public ShadowCastingMode OrigShadow;
            public Material[] OrigMaterials;
            public Material[] FadeMaterials;
            public GameObject ShadowTwin;
            public Vector3[] CachedVerts;
            public int[] CachedTris;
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
        readonly Dictionary<Mesh, (Vector3[] verts, int[] tris)> meshGeomCache = new Dictionary<Mesh, (Vector3[], int[])>();
        readonly Vector3[] probePointsWorld = new Vector3[HeroProbesUnits.Length];

        float occluderTimer;
        string shownZone = "";

        public MapNavGrid Nav => nav;
        public MapMetadata Metadata => metadata;
        public string ShownZone => shownZone;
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
            if (Current == this) Current = null;
            if (GameNet.SpawnResolver == ResolveSpawn) GameNet.SpawnResolver = null;
            if (GameNet.MatchGeometryResolver == ResolveMatchGeometry) GameNet.MatchGeometryResolver = null;
            GameNet.ClearActiveNav(nav);
        }

        void OnDestroy()
        {
            foreach (var copy in fadedCopies.Values)
            {
                if (copy != null) Destroy(copy);
            }
            fadedCopies.Clear();
        }

        public void ReloadNav()
        {
            LoadNav();
            if (enabled && Current == this) GameNet.SetActiveNav(nav.IsLoaded ? nav : null);
        }

        void LoadNav()
        {
            if (navAsset == null) return;
            if (!nav.TryLoadBytes(navAsset.bytes, out var err))
                Debug.LogWarning($"MapWorld: failed to load navAsset ({err})");
        }

        public float GroundHeightSim(Num.Vector2 simPos) =>
            nav.IsLoaded ? nav.GroundHeight(simPos.X, simPos.Y) : 0f;

        public float GroundHeightSim(float simX, float simY) =>
            nav.IsLoaded ? nav.GroundHeight(simX, simY) : 0f;

        public float GroundHeightWorld(float worldX, float worldZ) =>
            nav.IsLoaded ? nav.GroundHeight(worldX / WorldScale.MetersPerUnit, worldZ / WorldScale.MetersPerUnit) * WorldScale.MetersPerUnit : 0f;

        public bool RayGround(Ray ray, out Num.Vector2 simPoint)
        {
            var start = new Num.Vector3(ray.origin.x, ray.origin.z, ray.origin.y) / WorldScale.MetersPerUnit;
            var d = ray.direction.normalized;
            var along = new Num.Vector3(d.x, d.z, d.y);

            if (!nav.IsLoaded)
            {
                if (MathF.Abs(along.Z) < 0.0001f) { simPoint = default; return false; }
                var flat = start - along * (start.Z / along.Z);
                simPoint = new Num.Vector2(flat.X, flat.Y);
                return true;
            }

            float travelled = 0f;
            float previous = 0f;
            bool hit = false;
            while (travelled < RayMaxUnits)
            {
                var pt = start + along * travelled;
                if (pt.Z <= nav.GroundHeight(pt.X, pt.Y)) { hit = true; break; }
                previous = travelled;
                travelled += RayStepUnits;
            }
            if (!hit)
            {
                if (MathF.Abs(along.Z) < 0.0001f) { simPoint = default; return false; }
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

            var finalPt = start + along * travelled;
            simPoint = new Num.Vector2(finalPt.X, finalPt.Y);
            return true;
        }

        public Vector3 ClampFocus(Vector3 focusWorld)
        {
            if (metadata == null) return focusWorld;
            Rect walk = metadata.WalkBounds;
            if (!string.IsNullOrEmpty(shownZone) && metadata.Zones != null)
            {
                for (int i = 0; i < metadata.Zones.Length; i++)
                {
                    if (metadata.Zones[i].Name == shownZone && metadata.Zones[i].WalkBounds.width > 0f)
                    {
                        walk = metadata.Zones[i].WalkBounds;
                        break;
                    }
                }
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

        public void ShowZone(string zoneName)
        {
            if (string.IsNullOrEmpty(zoneName) || zoneName == shownZone) return;
            if (arenaLayers.Count == 0) CollectLayers();
            shownZone = zoneName;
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
        }

        public void UpdateView(Vector3 camPos, Vector3 watchedWorld, bool hasHero, float dt)
        {
            string zone = ArenaZone;
            if (metadata != null && metadata.Zones != null)
            {
                var sim = WorldScale.ToSim(watchedWorld);
                var pt = new Vector2(sim.X, sim.Y);
                for (int i = 0; i < metadata.Zones.Length; i++)
                {
                    var z = metadata.Zones[i];
                    if (z.Name != ArenaZone && z.Bounds.Contains(pt))
                    {
                        zone = z.Name;
                        break;
                    }
                }
            }
            ShowZone(zone);

            occluderTimer -= dt;
            bool recheck = occluderTimer <= 0f;
            if (recheck)
            {
                occluderTimer = OccluderCheckInterval;
                if (hasHero)
                {
                    for (int i = 0; i < HeroProbesUnits.Length; i++)
                    {
                        var o = HeroProbesUnits[i];
                        probePointsWorld[i] = watchedWorld + new Vector3(o.X, o.Z, o.Y) * WorldScale.MetersPerUnit;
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
                if (entry.Zone != zone) continue;

                if (recheck)
                {
                    bool hit = hasHero && BlocksCamera(entry, camPos, probePointsWorld);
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

        (Num.Vector2 team0Spawn, Num.Vector2 team1Spawn, Num.Vector2? zoneCenter, Num.Vector2? secretShop)? ResolveMatchGeometry()
        {
            if (!TryGetTeamSpawnCenter(0, out var s0) || !TryGetTeamSpawnCenter(1, out var s1))
                return null;
            Num.Vector2? zone = metadata != null && metadata.OverrideCaptureZone
                ? new Num.Vector2(metadata.CaptureZoneCenter.x, metadata.CaptureZoneCenter.y)
                : (s0 + s1) * 0.5f;
            Num.Vector2? shop = metadata != null && metadata.HasSecretShop
                ? new Num.Vector2(metadata.SecretShop.x, metadata.SecretShop.y)
                : (Num.Vector2?)null;
            return (s0, s1, zone, shop);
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
            occluders.Clear();
            if (arenaBase != null) CollectOccludersUnder(arenaBase, ArenaZone, filterToArenaWalk: false);
            if (cityDress != null) CollectOccludersUnder(cityDress, ArenaZone, filterToArenaWalk: true);
            foreach (var kv in extraZones)
            {
                if (kv.Value != null) CollectOccludersUnder(kv.Value, kv.Key, filterToArenaWalk: false);
            }
        }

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
                if (mr == null || !mr.gameObject.activeSelf) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

                var role = mr.GetComponent<MapSurfaceRole>();
                bool isOcc = role != null ? role.IsOccluder : mr.gameObject.name.StartsWith("o_", StringComparison.Ordinal);
                if (!isOcc) continue;

                var wb = mr.bounds;
                if (checkWalk)
                {
                    var simCenter = WorldScale.ToSim(wb.center);
                    if (!allowed.Contains(new Vector2(simCenter.X, simCenter.Y))) continue;
                }

                wb.Expand(OccluderPadMeters * 2f);
                occluders.Add(new OccluderEntry
                {
                    Renderer = mr,
                    Mesh = mf.sharedMesh,
                    Zone = zoneName,
                    WorldBounds = wb,
                });
            }
        }

        bool BlocksCamera(OccluderEntry entry, Vector3 camPos, Vector3[] probes)
        {
            var wb = entry.WorldBounds;
            bool invReady = false;
            Matrix4x4 worldToLocal = Matrix4x4.identity;
            Vector3 localCam = camPos;

            for (int i = 0; i < probes.Length; i++)
            {
                var probe = probes[i];
                var dir = probe - camPos;
                float len = dir.magnitude;
                if (len < 1e-4f) continue;
                var ray = new Ray(camPos, dir / len);
                if (!wb.IntersectRay(ray, out float dist) || dist > len) continue;

                if (!invReady)
                {
                    worldToLocal = entry.Renderer.transform.worldToLocalMatrix;
                    localCam = worldToLocal.MultiplyPoint3x4(camPos);
                    invReady = true;
                }

                if (entry.CachedVerts == null)
                {
                    if (!meshGeomCache.TryGetValue(entry.Mesh, out var geom))
                    {
                        geom = (entry.Mesh.vertices, entry.Mesh.triangles);
                        meshGeomCache[entry.Mesh] = geom;
                    }
                    entry.CachedVerts = geom.verts;
                    entry.CachedTris = geom.tris;
                }

                Vector3 localProbe = worldToLocal.MultiplyPoint3x4(probe);
                if (SegmentHitsTriangles(localCam, localProbe, entry.CachedVerts, entry.CachedTris))
                    return true;
            }
            return false;
        }

        static bool SegmentHitsTriangles(Vector3 a, Vector3 b, Vector3[] verts, int[] tris)
        {
            Vector3 ab = b - a;
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 v0 = verts[tris[t]];
                Vector3 v1 = verts[tris[t + 1]];
                Vector3 v2 = verts[tris[t + 2]];
                Vector3 e1 = v1 - v0;
                Vector3 e2 = v2 - v0;
                Vector3 pvec = Vector3.Cross(ab, e2);
                float det = Vector3.Dot(e1, pvec);
                if (Mathf.Abs(det) < 1e-6f) continue;
                float invDet = 1f / det;
                Vector3 tvec = a - v0;
                float u = Vector3.Dot(tvec, pvec) * invDet;
                if (u < 0f || u > 1f) continue;
                Vector3 qvec = Vector3.Cross(tvec, e1);
                float v = Vector3.Dot(ab, qvec) * invDet;
                if (v < 0f || u + v > 1f) continue;
                float hitT = Vector3.Dot(e2, qvec) * invDet;
                if (hitT >= 0f && hitT <= 1f) return true;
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
                    entry.OrigShadow = r.shadowCastingMode;
                    entry.OrigMaterials = r.sharedMaterials;
                    entry.FadeMaterials = new Material[entry.OrigMaterials.Length];
                    for (int s = 0; s < entry.OrigMaterials.Length; s++)
                        entry.FadeMaterials[s] = GetFadedCopy(entry.OrigMaterials[s]);
                }

                r.sharedMaterials = fading ? entry.FadeMaterials : entry.OrigMaterials;
                r.shadowCastingMode = fading ? ShadowCastingMode.Off : entry.OrigShadow;

                bool wantShadow = fading && entry.OrigShadow != ShadowCastingMode.Off;
                if (wantShadow && entry.ShadowTwin == null)
                {
                    var twin = new GameObject("ShadowTwin");
                    twin.transform.SetParent(r.transform, false);
                    var mf = twin.AddComponent<MeshFilter>();
                    mf.sharedMesh = entry.Mesh;
                    var mr = twin.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = entry.OrigMaterials;
                    mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    entry.ShadowTwin = twin;
                }
                if (entry.ShadowTwin != null) entry.ShadowTwin.SetActive(wantShadow);
            }

            if (fading && entry.FadeMaterials != null)
            {
                for (int s = 0; s < entry.FadeMaterials.Length; s++)
                {
                    var mat = entry.FadeMaterials[s];
                    if (mat == null) continue;
                    if (mat.HasProperty(FadeAlphaId))
                        mat.SetFloat(FadeAlphaId, alpha);
                    else if (mat.HasProperty(BaseColorId))
                    {
                        var orig = entry.OrigMaterials[s];
                        Color c = orig != null && orig.HasProperty(BaseColorId) ? orig.GetColor(BaseColorId) : Color.white;
                        c.a *= alpha;
                        mat.SetColor(BaseColorId, c);
                    }
                }
            }
        }

        Material GetFadedCopy(Material orig)
        {
            if (orig == null) return null;
            if (fadedCopies.TryGetValue(orig, out var cached)) return cached;

            var copy = new Material(orig) { name = orig.name + " (Faded)" };
            if (copy.HasProperty(FadeAlphaId))
            {
                copy.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                copy.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
                copy.SetFloat(ZWriteId, 1f);
                copy.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (copy.shader != null && copy.shader.name.Contains("Universal Render Pipeline/Lit"))
            {
                copy.SetFloat(SurfaceId, 1f); // Transparent
                copy.SetFloat(BlendId, 0f);   // Alpha
                copy.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                copy.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
                copy.SetFloat(ZWriteId, 1f);
                copy.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                copy.renderQueue = (int)RenderQueue.Transparent;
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
