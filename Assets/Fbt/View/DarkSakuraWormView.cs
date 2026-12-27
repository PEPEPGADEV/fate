using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Heaven's Feel visual presentation for Dark Sakura Stage 4+ lethal-save morph
    /// (<see cref="DarkSakuraCrestWormModifier"/> / <see cref="DarkSakuraProvisionPassive"/>):
    /// <list type="bullet">
    /// <item>Articulated procedural 3D Matou Crest Worm replacing the morphed hero's mesh: corrugated
    /// obsidian-violet chitin carapace, dorsal crest spines, skittering legs, curved pincer mandibles,
    /// glowing HDR blood-crimson Grail eyes &amp; veins, sinuous S-wave undulation scaled to 800 MS fleeing.</item>
    /// <item>Golden-crimson invulnerability aura &amp; shield ring during the initial 0.5 s protection window.</item>
    /// <item>Ground-hugging Grail-mud slither trail ribbon and rising crimson ink wisps behind the worm.</item>
    /// <item>Explosive abyssal shadow burst on lethal-save morph (<see cref="DarkSakuraProvisionPassive.CueWormStart"/>)
    /// and shadow reform surge on surviving 2.5 s (<see cref="DarkSakuraProvisionPassive.CueWormEnd"/>).</item>
    /// </list>
    /// Standalone helper (never a <see cref="UnitViews"/> partial).
    /// </summary>
    internal static class DarkSakuraWormView
    {
        const int SpineRings = 24;
        const int RadialSegs = 14;
        const int TrailHistoryCount = 16;
        const int WispCount = 6;
        const int BurstCrownSegs = 48;
        const int BurstShardCount = 8;

        const float WormLengthM = 1.92f;
        const float WormMaxRadiusM = 0.205f;
        const float WormHeightScale = 0.84f;

        const float StartBurstDuration = 0.85f;
        const float StartCrownDuration = 0.44f;
        const float ReformBurstDuration = 0.72f;
        const float ReformCrownDuration = 0.42f;
        const float StartSplashRadiusSim = 175f;
        const float ReformSplashRadiusSim = 155f;

        const float TrailSampleMinDistSq = 0.04f; // 20 cm

        static readonly int IdBodyColor = Shader.PropertyToID("_BodyColor");
        static readonly int IdRidgeColor = Shader.PropertyToID("_RidgeColor");
        static readonly int IdVeinColor = Shader.PropertyToID("_VeinColor");
        static readonly int IdRimColor = Shader.PropertyToID("_RimColor");
        static readonly int IdInvulnColor = Shader.PropertyToID("_InvulnColor");
        static readonly int IdInvuln = Shader.PropertyToID("_Invuln");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");

        static readonly Color AllyVeinHdr = new Color(1.75f, 0.08f, 0.22f, 1f);
        static readonly Color EnemyVeinHdr = new Color(2.05f, 0.06f, 0.09f, 1f);
        static readonly Color AllyRimColor = new Color(0.85f, 0.14f, 0.34f, 1f);
        static readonly Color EnemyRimColor = new Color(1.05f, 0.12f, 0.12f, 1f);
        static readonly Color InvulnGoldHdr = new Color(2.15f, 1.50f, 0.42f, 1f);
        static readonly Color InvulnRingPrimary = new Color(0.08f, 0.015f, 0.03f, 0.78f);

        enum BurstKind : byte
        {
            MorphStart,
            ReformEnd,
        }

        sealed class WormSlot
        {
            public GameObject RootGo;
            public GameObject BodyGo;
            public MeshRenderer BodyRenderer;
            public Mesh BodyMesh;
            public MaterialPropertyBlock BodyProps;
            public Vector3[] BodyVerts;
            public Vector3[] BodyNormals;
            public Vector2[] BodyUvs;
            public Color[] BodyColors;

            public GameObject InvulnRingGo;
            public MeshRenderer InvulnRingRenderer;
            public Mesh InvulnRingMesh;
            public MaterialPropertyBlock InvulnRingProps;
            public Vector3[] InvulnRingVerts;
            public Color[] InvulnRingColors;

            public GameObject TrailGo;
            public MeshRenderer TrailRenderer;
            public Mesh TrailMesh;
            public MaterialPropertyBlock TrailProps;
            public Vector3[] TrailVerts;
            public Color[] TrailColors;
            public readonly Vector3[] TrailPts = new Vector3[TrailHistoryCount];
            public int TrailCount;

            public GameObject WispGo;
            public MeshRenderer WispRenderer;
            public Mesh WispMesh;
            public MaterialPropertyBlock WispProps;
            public Vector3[] WispVerts;
            public Color[] WispColors;

            public Vector3 LastPosWorld;
            public Vector3 SmoothForward = Vector3.forward;
            public bool HasLastPos;
            public float Phase;
            public float DistanceTraveled;
            public bool SeenThisFrame;
        }

        sealed class BurstSlot
        {
            public BurstKind Kind;
            public MapNavGrid Nav;
            public Num.Vector2 CenterSim;
            public Vector3 CenterWorld;
            public float RadiusSim;
            public float Elapsed;
            public float Duration;
            public bool IsFriendly;
            public float Seed;

            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;

            public GameObject CrownGo;
            public MeshRenderer CrownRenderer;
            public Mesh CrownMesh;
            public MaterialPropertyBlock CrownProps;
            public Vector3[] CrownVerts;
            public Color[] CrownColors;

            public GameObject ShardGo;
            public MeshRenderer ShardRenderer;
            public Mesh ShardMesh;
            public MaterialPropertyBlock ShardProps;
            public Vector3[] ShardVerts;
            public Color[] ShardColors;
        }

        // Precomputed topology constants for the procedural Crest Worm mesh:
        // 1) Main segmented body tube + head/tail caps: (SpineRings + 1) * (RadialSegs + 1) verts
        // 2) 2 curved pincer mandibles: 2 * 6 * 2 quads -> 2 * 14 verts
        // 3) 4 glowing eye pyramids/diamonds on head brow: 4 * 5 verts
        // 4) 7 dorsal chitin spikes along upper spine: 7 * 4 verts
        // 5) 6 skittering chitin legs (3 pairs): 6 * 6 verts
        const int BodyVertCount = (SpineRings + 1) * (RadialSegs + 1);
        const int MandibleSegs = 5;
        const int MandibleVertsPerSide = (MandibleSegs + 1) * 4;
        const int MandibleStartVert = BodyVertCount;
        const int EyeCount = 4;
        const int EyeStartVert = MandibleStartVert + MandibleVertsPerSide * 2;
        const int SpikeCount = 9;
        const int SpikeStartVert = EyeStartVert + EyeCount * 5;
        const int LegPairs = 4;
        const int LegStartVert = SpikeStartVert + SpikeCount * 4;
        const int TotalWormVerts = LegStartVert + LegPairs * 2 * 6;

        static int[] cachedWormTriangles;
        static Vector2[] cachedWormUvs;
        static readonly Vector3[] scratchSpinePos = new Vector3[SpineRings + 1];
        static readonly Vector3[] scratchSpineRight = new Vector3[SpineRings + 1];
        static readonly float[] scratchSpineRad = new float[SpineRings + 1];
        static Material wormMat;

        static readonly Dictionary<int, WormSlot> activeWorms = new Dictionary<int, WormSlot>(4);
        static readonly List<int> staleIds = new List<int>(4);
        static readonly List<BurstSlot> activeBursts = new List<BurstSlot>(4);
        static readonly Stack<BurstSlot> burstPool = new Stack<BurstSlot>(4);
        static Simulation trackedWorld;
        static int trackedRound = -1;
        static bool reloadHooked;

        static bool EnsureWormMaterial()
        {
            if (wormMat != null) return true;
            var shader = ViewRuntimeUtils.ResolveShader("DarkSakuraWorm", "Fbt/DarkSakuraWorm");
            if (shader == null) return false;
            wormMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            HookReload();
            return true;
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }

        static void EnsureWormTopology()
        {
            if (cachedWormTriangles != null) return;

            var tris = new List<int>(SpineRings * RadialSegs * 6 + 512);
            var uvs = new Vector2[TotalWormVerts];

            // 1) Body tube
            int stride = RadialSegs + 1;
            for (int r = 0; r <= SpineRings; r++)
            {
                float v = r / (float)SpineRings;
                for (int c = 0; c <= RadialSegs; c++)
                {
                    float u = c / (float)RadialSegs;
                    uvs[r * stride + c] = new Vector2(u, v);
                }
            }
            for (int r = 0; r < SpineRings; r++)
            {
                for (int c = 0; c < RadialSegs; c++)
                {
                    int i00 = r * stride + c;
                    int i01 = i00 + 1;
                    int i10 = i00 + stride;
                    int i11 = i10 + 1;
                    tris.Add(i00); tris.Add(i10); tris.Add(i01);
                    tris.Add(i01); tris.Add(i10); tris.Add(i11);
                }
            }

            // 2) Two curved 3D pincer mandibles (4-sided tapered prisms)
            for (int side = 0; side < 2; side++)
            {
                int baseV = MandibleStartVert + side * MandibleVertsPerSide;
                for (int s = 0; s <= MandibleSegs; s++)
                {
                    float t = s / (float)MandibleSegs;
                    for (int k = 0; k < 4; k++)
                        uvs[baseV + s * 4 + k] = new Vector2(k * 0.25f, t);
                }
                for (int s = 0; s < MandibleSegs; s++)
                {
                    int a = baseV + s * 4;
                    int b = a + 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int k2 = (k + 1) & 3;
                        tris.Add(a + k); tris.Add(b + k); tris.Add(a + k2);
                        tris.Add(a + k2); tris.Add(b + k); tris.Add(b + k2);
                    }
                }
            }

            // 3) 4 glowing eye domes (4-face pyramid each: apex + 4 base)
            for (int e = 0; e < EyeCount; e++)
            {
                int b = EyeStartVert + e * 5;
                uvs[b] = new Vector2(0.5f, 0.5f);
                for (int k = 1; k <= 4; k++) uvs[b + k] = new Vector2(0.5f, 0.5f);
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) & 3;
                    tris.Add(b); tris.Add(b + 1 + k); tris.Add(b + 1 + k2);
                }
            }

            // 4) 7 dorsal chitin crest spikes (2 triangles each: base-front, base-left, base-right, tip)
            for (int s = 0; s < SpikeCount; s++)
            {
                int b = SpikeStartVert + s * 4;
                uvs[b] = new Vector2(0.5f, 0f);
                uvs[b + 1] = new Vector2(0f, 0.3f);
                uvs[b + 2] = new Vector2(1f, 0.3f);
                uvs[b + 3] = new Vector2(0.5f, 1f);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 3);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }

            // 5) 6 skittering chitin legs (2-segment tapered ribbon/prism per leg: 6 verts = 2 pairs of quads)
            for (int l = 0; l < LegPairs * 2; l++)
            {
                int b = LegStartVert + l * 6;
                for (int k = 0; k < 6; k++) uvs[b + k] = new Vector2((k & 1), (k / 2) * 0.5f);
                tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                tris.Add(b + 2); tris.Add(b + 4); tris.Add(b + 3);
                tris.Add(b + 3); tris.Add(b + 4); tris.Add(b + 5);
            }

            cachedWormTriangles = tris.ToArray();
            cachedWormUvs = uvs;
        }

        internal static void SpawnTransformStart(Simulation world, Num.Vector2 posSim, bool isFriendly) =>
            SpawnBurst(BurstKind.MorphStart, world, posSim, isFriendly);

        internal static void SpawnReformBurst(Simulation world, Num.Vector2 posSim, bool isFriendly) =>
            SpawnBurst(BurstKind.ReformEnd, world, posSim, isFriendly);

        static void SpawnBurst(BurstKind kind, Simulation world, Num.Vector2 posSim, bool isFriendly)
        {
            var groundMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var crownMat = DarkSakuraCorruptionView.GetCrownMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (groundMat == null || crownMat == null || aerialMat == null) return;

            HookReload();
            var slot = burstPool.Count > 0 ? burstPool.Pop() : CreateBurstSlot(groundMat, crownMat, aerialMat);
            slot.Kind = kind;
            slot.Nav = world?.Nav;
            slot.CenterSim = posSim;
            slot.CenterWorld = WorldScale.ToWorld(posSim);
            slot.RadiusSim = kind == BurstKind.MorphStart ? StartSplashRadiusSim : ReformSplashRadiusSim;
            slot.Elapsed = 0f;
            slot.Duration = kind == BurstKind.MorphStart ? StartBurstDuration : ReformBurstDuration;
            slot.IsFriendly = isFriendly;
            slot.Seed = (posSim.X * 0.017f + posSim.Y * 0.029f + activeBursts.Count * 1.73f) % 100f;

            DarkSakuraCorruptionView.RebuildTerrainDiscMesh(slot.GroundMesh, slot.Nav, posSim, slot.RadiusSim, 44, 8);
            slot.GroundGo.transform.position = Vector3.zero;
            slot.GroundGo.SetActive(true);
            slot.CrownGo.SetActive(true);
            slot.ShardGo.SetActive(true);
            activeBursts.Add(slot);
        }

        static BurstSlot CreateBurstSlot(Material groundMat, Material crownMat, Material aerialMat)
        {
            var s = new BurstSlot();
            s.GroundGo = DarkSakuraCorruptionView.CreateVfxMeshObject("SakuraWormBurstGround", groundMat, out s.GroundMesh, out s.GroundRenderer);
            s.GroundProps = new MaterialPropertyBlock();

            s.CrownGo = DarkSakuraCorruptionView.CreateCrownObject("SakuraWormBurstCrown", crownMat, BurstCrownSegs, out s.CrownMesh, out s.CrownRenderer, out s.CrownVerts, out s.CrownColors);
            s.CrownProps = new MaterialPropertyBlock();

            s.ShardGo = DarkSakuraCorruptionView.CreateVfxMeshObject("SakuraWormBurstShards", aerialMat, out s.ShardMesh, out s.ShardRenderer);
            s.ShardProps = new MaterialPropertyBlock();
            InitQuadMesh(s.ShardMesh, BurstShardCount, out s.ShardVerts, out s.ShardColors);

            return s;
        }

        static void InitQuadMesh(Mesh mesh, int quadCount, out Vector3[] verts, out Color[] colors)
        {
            verts = new Vector3[quadCount * 4];
            colors = new Color[quadCount * 4];
            var uvs = new Vector2[quadCount * 4];
            var tris = new int[quadCount * 6];
            for (int i = 0; i < quadCount; i++)
            {
                int v = i * 4;
                int t = i * 6;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);
                tris[t + 0] = v + 0; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 0; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
        }

        static void InitRibbonMesh(Mesh mesh, int segments, out Vector3[] verts, out Color[] colors)
        {
            int vertCount = segments * 2;
            verts = new Vector3[vertCount];
            colors = new Color[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[(segments - 1) * 6];
            for (int i = 0; i < segments; i++)
            {
                float u = segments > 1 ? i / (float)(segments - 1) : 0f;
                uvs[i * 2 + 0] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }
            for (int i = 0; i < segments - 1; i++)
            {
                int v = i * 2;
                int t = i * 6;
                tris[t + 0] = v + 0; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
        }

        static WormSlot CreateWormSlot()
        {
            EnsureWormTopology();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();

            var s = new WormSlot();
            s.RootGo = new GameObject("DarkSakuraCrestWormRoot") { hideFlags = HideFlags.HideAndDontSave };

            s.BodyGo = new GameObject("CrestWormBody") { hideFlags = HideFlags.HideAndDontSave };
            s.BodyGo.transform.SetParent(s.RootGo.transform, false);
            var mf = s.BodyGo.AddComponent<MeshFilter>();
            s.BodyMesh = new Mesh { name = "DarkSakuraCrestWormMesh", hideFlags = HideFlags.HideAndDontSave };
            s.BodyMesh.MarkDynamic();
            s.BodyVerts = new Vector3[TotalWormVerts];
            s.BodyNormals = new Vector3[TotalWormVerts];
            s.BodyUvs = cachedWormUvs;
            s.BodyColors = new Color[TotalWormVerts];
            s.BodyMesh.vertices = s.BodyVerts;
            s.BodyMesh.normals = s.BodyNormals;
            s.BodyMesh.uv = s.BodyUvs;
            s.BodyMesh.colors = s.BodyColors;
            s.BodyMesh.triangles = cachedWormTriangles;
            mf.sharedMesh = s.BodyMesh;

            s.BodyRenderer = s.BodyGo.AddComponent<MeshRenderer>();
            s.BodyRenderer.sharedMaterial = wormMat;
            s.BodyRenderer.shadowCastingMode = ShadowCastingMode.On;
            s.BodyRenderer.receiveShadows = true;
            s.BodyProps = new MaterialPropertyBlock();

            if (aerialMat != null)
            {
                s.InvulnRingGo = DarkSakuraCorruptionView.CreateVfxMeshObject("CrestWormInvulnRing", aerialMat, out s.InvulnRingMesh, out s.InvulnRingRenderer);
                s.InvulnRingGo.transform.SetParent(s.RootGo.transform, false);
                s.InvulnRingProps = new MaterialPropertyBlock();
                InitRibbonMesh(s.InvulnRingMesh, 33, out s.InvulnRingVerts, out s.InvulnRingColors);

                s.TrailGo = DarkSakuraCorruptionView.CreateVfxMeshObject("CrestWormSlitherTrail", aerialMat, out s.TrailMesh, out s.TrailRenderer);
                s.TrailProps = new MaterialPropertyBlock();
                InitRibbonMesh(s.TrailMesh, TrailHistoryCount, out s.TrailVerts, out s.TrailColors);

                s.WispGo = DarkSakuraCorruptionView.CreateVfxMeshObject("CrestWormWisps", aerialMat, out s.WispMesh, out s.WispRenderer);
                s.WispProps = new MaterialPropertyBlock();
                InitQuadMesh(s.WispMesh, WispCount, out s.WispVerts, out s.WispColors);
            }

            return s;
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool inMatchWorld, float frameDt)
        {
            if (world == null || !inMatchWorld)
            {
                HideAll();
                return;
            }

            int roundNum = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            if (trackedWorld != world || trackedRound != roundNum)
            {
                trackedWorld = world;
                trackedRound = roundNum;
                ClearBursts();
                HideWorms();
            }

            float dt = Mathf.Clamp(frameDt, 0f, 0.1f);
            int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);

            foreach (var kv in activeWorms) kv.Value.SeenThisFrame = false;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || !u.IsAlive) continue;
                var worm = DarkSakuraCrestWormModifier.Of(u);
                if (worm == null) continue;

                bool hidden = false;
                Vector3 posWorld;
                if (views != null)
                {
                    var tr = views.Drawn(u.Id, out hidden);
                    if (hidden || tr == null) continue;
                    posWorld = tr.position;
                }
                else
                {
                    posWorld = WorldScale.ToWorld(u.Position);
                }

                if (!EnsureWormMaterial()) continue;

                if (!activeWorms.TryGetValue(u.Id, out var slot))
                {
                    slot = CreateWormSlot();
                    activeWorms.Add(u.Id, slot);
                }
                slot.SeenThisFrame = true;

                bool friendly = ownUnit != null ? ownUnit.IsAlly(u) : u.Team == ownTeam;
                var facingSim = u.Facing;
                Vector3 targetFwd = facingSim.LengthSquared() > 1e-4f
                    ? new Vector3(facingSim.X, 0f, facingSim.Y).normalized
                    : Vector3.forward;

                if (!slot.HasLastPos)
                {
                    slot.LastPosWorld = posWorld;
                    slot.SmoothForward = targetFwd;
                    slot.HasLastPos = true;
                    slot.TrailCount = 1;
                    slot.TrailPts[0] = posWorld;
                }
                else
                {
                    Vector3 delta = posWorld - slot.LastPosWorld;
                    float horizDist = new Vector2(delta.x, delta.z).magnitude;
                    if (horizDist > 4.5f)
                    {
                        // Teleported/snapped: reset trail history
                        slot.TrailCount = 1;
                        slot.TrailPts[0] = posWorld;
                    }
                    else
                    {
                        slot.DistanceTraveled += horizDist;
                        if (horizDist > 0.005f)
                        {
                            Vector3 moveDir = new Vector3(delta.x, 0f, delta.z).normalized;
                            targetFwd = moveDir;
                        }
                        Vector3 lastTrail = slot.TrailPts[0];
                        Vector3 td = posWorld - lastTrail;
                        if (td.x * td.x + td.z * td.z >= TrailSampleMinDistSq)
                        {
                            int nextCount = Mathf.Min(TrailHistoryCount, slot.TrailCount + 1);
                            for (int k = nextCount - 1; k > 0; k--)
                                slot.TrailPts[k] = slot.TrailPts[k - 1];
                            slot.TrailPts[0] = posWorld;
                            slot.TrailCount = nextCount;
                        }
                    }
                    slot.LastPosWorld = posWorld;
                }

                slot.SmoothForward = Vector3.Slerp(slot.SmoothForward, targetFwd, Mathf.Clamp01(dt * 18f));
                if (slot.SmoothForward.sqrMagnitude < 1e-4f) slot.SmoothForward = Vector3.forward;
                slot.SmoothForward.Normalize();

                float simSpeed = u.MoveTarget.HasValue ? u.CurrentMoveSpeed : 0f;
                float speedFrac = Mathf.Clamp01(simSpeed / 800f);
                float animRate = Mathf.Lerp(5.5f, 19.5f, speedFrac) * u.TimeScale;
                slot.Phase += dt * animRate;

                float invuln = worm.IsInvulnerable && worm.InvulnDuration > 1e-4f
                    ? Mathf.Clamp01(0.45f + 0.55f * (worm.InvulnRemaining / worm.InvulnDuration))
                    : 0f;

                float fadeOutScale = worm.Remaining < 0.14f ? Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(worm.Remaining / 0.14f)) : 1f;
                float popInScale = worm.Elapsed < 0.12f ? Mathf.Lerp(0.42f, 1.08f, Mathf.Clamp01(worm.Elapsed / 0.12f)) : 1f;
                float scale = fadeOutScale * popInScale;

                UpdateWormVisuals(slot, world.Nav, posWorld, slot.SmoothForward, scale, slot.Phase, speedFrac, invuln, friendly);
            }

            staleIds.Clear();
            foreach (var kv in activeWorms)
                if (!kv.Value.SeenThisFrame) staleIds.Add(kv.Key);
            for (int i = 0; i < staleIds.Count; i++)
            {
                var slot = activeWorms[staleIds[i]];
                SetWormSlotActive(slot, false);
                slot.HasLastPos = false;
                slot.TrailCount = 0;
            }

            UpdateBursts(dt);
        }

        static void UpdateWormVisuals(
            WormSlot slot, MapNavGrid nav, Vector3 posWorld, Vector3 forward,
            float scale, float phase, float speedFrac, float invuln, bool friendly)
        {
            SetWormSlotActive(slot, true);

            float groundY = DarkSakuraCorruptionView.SampleGroundY(nav, posWorld.x, posWorld.z);
            Vector3 anchor = new Vector3(posWorld.x, Mathf.Max(posWorld.y, groundY), posWorld.z);
            slot.RootGo.transform.position = anchor;
            slot.RootGo.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            slot.RootGo.transform.localScale = Vector3.one * scale;

            BuildWormPose(slot, phase, speedFrac, invuln);

            slot.BodyProps.SetColor(IdVeinColor, friendly ? AllyVeinHdr : EnemyVeinHdr);
            slot.BodyProps.SetColor(IdRimColor, friendly ? AllyRimColor : EnemyRimColor);
            slot.BodyProps.SetColor(IdInvulnColor, InvulnGoldHdr);
            slot.BodyProps.SetFloat(IdInvuln, invuln);
            slot.BodyProps.SetFloat(IdPhase, phase);
            slot.BodyRenderer.SetPropertyBlock(slot.BodyProps);

            // Golden-crimson protective barrier ring during the 0.5 s invuln window
            if (slot.InvulnRingGo != null)
            {
                bool showInvuln = invuln > 0.02f;
                slot.InvulnRingGo.SetActive(showInvuln);
                if (showInvuln)
                {
                    UpdateInvulnShieldRing(slot, phase, invuln);
                    slot.InvulnRingProps.SetColor(IdPrimaryColor, InvulnRingPrimary);
                    slot.InvulnRingProps.SetColor(IdAccentColor, InvulnGoldHdr);
                    slot.InvulnRingProps.SetFloat(IdMode, 1f);
                    slot.InvulnRingProps.SetFloat(IdProgress, 0.35f);
                    slot.InvulnRingProps.SetFloat(IdAlpha, invuln * 0.92f);
                    slot.InvulnRingProps.SetFloat(IdSeed, phase * 0.35f);
                    slot.InvulnRingRenderer.SetPropertyBlock(slot.InvulnRingProps);
                }
            }

            // Ground-hugging slither trail ribbon behind the fleeing worm
            if (slot.TrailGo != null)
            {
                bool showTrail = slot.TrailCount >= 2;
                slot.TrailGo.SetActive(showTrail);
                if (showTrail)
                {
                    UpdateSlitherTrail(slot, nav, anchor, forward, scale);
                    slot.TrailProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                    slot.TrailProps.SetColor(IdAccentColor, friendly ? DarkSakuraCorruptionView.AllyCrimson : DarkSakuraCorruptionView.EnemyCrimson);
                    slot.TrailProps.SetFloat(IdMode, 1f);
                    slot.TrailProps.SetFloat(IdProgress, 0.45f);
                    slot.TrailProps.SetFloat(IdAlpha, 0.88f);
                    slot.TrailProps.SetFloat(IdSeed, phase * 0.25f);
                    slot.TrailRenderer.SetPropertyBlock(slot.TrailProps);
                }
            }

            // Rising crimson-black shadow wisps curling off the worm
            if (slot.WispGo != null)
            {
                slot.WispGo.SetActive(true);
                UpdateWormWisps(slot, anchor, forward, phase, invuln);
                slot.WispProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                slot.WispProps.SetColor(IdAccentColor, invuln > 0.15f
                    ? Color.Lerp(friendly ? DarkSakuraCorruptionView.AllyCrimson : DarkSakuraCorruptionView.EnemyCrimson, InvulnGoldHdr, invuln * 0.7f)
                    : (friendly ? DarkSakuraCorruptionView.AllyCrimson : DarkSakuraCorruptionView.EnemyCrimson));
                slot.WispProps.SetFloat(IdMode, 2f);
                slot.WispProps.SetFloat(IdProgress, 0.35f);
                slot.WispProps.SetFloat(IdAlpha, 0.82f);
                slot.WispProps.SetFloat(IdSeed, phase * 0.19f);
                slot.WispRenderer.SetPropertyBlock(slot.WispProps);
            }
        }

        static void BuildWormPose(WormSlot slot, float phase, float speedFrac, float invuln)
        {
            var verts = slot.BodyVerts;
            var norms = slot.BodyNormals;
            var cols = slot.BodyColors;
            int stride = RadialSegs + 1;

            float waveAmp = Mathf.Lerp(0.14f, 0.29f, speedFrac);
            float halfLen = WormLengthM * 0.5f;

            // Compute spine centerline + local right vectors for each ring (zero per-frame allocs)
            // r = 0 is nose/head (+Z), r = SpineRings is tail tip (-Z)
            var spinePos = scratchSpinePos;
            var spineRight = scratchSpineRight;
            var spineRad = scratchSpineRad;

            for (int r = 0; r <= SpineRings; r++)
            {
                float t = r / (float)SpineRings; // 0 = head, 1 = tail
                float z = Mathf.Lerp(halfLen, -halfLen, t);

                // Sinuous serpentine slither along the spine
                float lateralEnvelope = Mathf.Lerp(0.28f, 1.25f, t);
                float x = Mathf.Sin(t * 8.4f - phase) * waveAmp * lateralEnvelope;

                // Subtle vertical caterpillar arch pulse
                float arch = Mathf.Max(0f, Mathf.Sin(t * 6.4f - phase * 1.15f)) * Mathf.Lerp(0.025f, 0.085f, speedFrac) * Mathf.Sin(t * Mathf.PI);

                // Sleek segmented Matou Crest Worm profile: rounded armored head -> sinuous ribbed torso -> whip-sharp barbed tail
                float baseProfile;
                if (t < 0.06f)
                    baseProfile = Mathf.Lerp(0.05f, 0.72f, Mathf.Sin((t / 0.06f) * (Mathf.PI * 0.5f)));
                else if (t < 0.24f)
                    baseProfile = Mathf.Lerp(0.72f, 1.00f, Mathf.SmoothStep(0f, 1f, (t - 0.06f) / 0.18f));
                else if (t < 0.52f)
                    baseProfile = Mathf.Lerp(1.00f, 0.86f, (t - 0.24f) / 0.28f);
                else
                    baseProfile = Mathf.Pow(Mathf.Clamp01(1f - (t - 0.52f) / 0.48f), 0.78f) * 0.86f + 0.03f;

                float ribCorrugation = r == 0 || r == SpineRings ? 1.0f : (1.0f + 0.12f * Mathf.Sin(t * SpineRings * Mathf.PI));
                float peristalsis = 1.0f + 0.06f * Mathf.Sin(t * 10.5f - phase * 1.3f);
                float rad = WormMaxRadiusM * baseProfile * ribCorrugation * peristalsis;

                float y = rad * WormHeightScale * 0.82f + arch + 0.025f;
                spinePos[r] = new Vector3(x, y, z);
                spineRad[r] = rad;
            }

            for (int r = 0; r <= SpineRings; r++)
            {
                Vector3 tang = r == 0
                    ? (spinePos[0] - spinePos[1])
                    : r == SpineRings
                        ? (spinePos[r - 1] - spinePos[r])
                        : (spinePos[r - 1] - spinePos[r + 1]);
                tang.y = 0f;
                if (tang.sqrMagnitude < 1e-6f) tang = Vector3.forward;
                tang.Normalize();
                spineRight[r] = new Vector3(tang.z, 0f, -tang.x);
            }

            // 1) Body tube vertices
            // Vertex color: R = direct emissive (eyes/mandible tips/thin dorsal seam), G = chitin plate ridge, B = groove glow weight
            for (int r = 0; r <= SpineRings; r++)
            {
                float t = r / (float)SpineRings;
                Vector3 cPos = spinePos[r];
                Vector3 right = spineRight[r];
                float rad = spineRad[r];
                float ridge = (r & 1) == 0 ? 0.92f : 0.20f;

                for (int c = 0; c <= RadialSegs; c++)
                {
                    float ang = (c / (float)RadialSegs) * (Mathf.PI * 2f);
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);

                    float yOff = sa < 0f ? sa * rad * 0.58f : sa * rad * WormHeightScale;
                    float xOff = ca * rad * (1.0f + 0.06f * Mathf.Abs(ca));
                    Vector3 offset = right * xOff + Vector3.up * yOff;
                    Vector3 n = (right * ca + Vector3.up * (sa / WormHeightScale)).normalized;
                    if (r == 0) n = (new Vector3(-right.z, 0f, right.x) * 0.75f + n * 0.25f).normalized;

                    int idx = r * stride + c;
                    verts[idx] = cPos + offset;
                    norms[idx] = n;

                    // Keep body deeply dark obsidian-plum; ONLY thin dorsal-flank vein line & groove seams emit crimson!
                    float thinFlankLine = sa > 0.22f && sa < 0.48f && Mathf.Abs(ca) > 0.58f && Mathf.Abs(ca) < 0.76f ? 0.42f : 0f;
                    float grooveWeight = sa > -0.15f && t > 0.08f && t < 0.92f ? 0.85f : 0.15f;
                    cols[idx] = new Color(thinFlankLine, ridge, grooveWeight, 1f);
                }
            }

            // 2) Curved chitin pincer mandibles jutting from head (spinePos[1])
            Vector3 headPos = spinePos[1];
            Vector3 headRight = spineRight[1];
            Vector3 headFwd = new Vector3(-headRight.z, 0f, headRight.x);
            float snap = Mathf.Sin(phase * 1.8f) * 0.14f;

            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? -1f : 1f;
                int baseV = MandibleStartVert + side * MandibleVertsPerSide;
                for (int s = 0; s <= MandibleSegs; s++)
                {
                    float u = s / (float)MandibleSegs;
                    float reach = u * 0.38f;
                    float flare = (0.09f + Mathf.Sin(u * Mathf.PI * 0.85f) * (0.13f + snap * 0.14f) - u * u * 0.11f) * sgn;
                    float lift = -0.02f + Mathf.Sin(u * Mathf.PI) * 0.04f;
                    Vector3 center = headPos + headFwd * (0.06f + reach) + headRight * flare + Vector3.up * lift;
                    float mRad = Mathf.Lerp(0.038f, 0.006f, u);

                    int vIdx = baseV + s * 4;
                    verts[vIdx + 0] = center + headRight * (mRad * sgn);
                    verts[vIdx + 1] = center + Vector3.up * mRad;
                    verts[vIdx + 2] = center - headRight * (mRad * sgn);
                    verts[vIdx + 3] = center - Vector3.up * mRad;
                    norms[vIdx + 0] = headRight * sgn;
                    norms[vIdx + 1] = Vector3.up;
                    norms[vIdx + 2] = -headRight * sgn;
                    norms[vIdx + 3] = Vector3.down;

                    // Dark chitin base -> glowing crimson pincer tips!
                    float tipGlow = u > 0.65f ? Mathf.Clamp01((u - 0.65f) / 0.35f) * 0.95f : 0f;
                    Color mc = new Color(tipGlow, 0.85f, 0f, 1f);
                    cols[vIdx + 0] = mc; cols[vIdx + 1] = mc; cols[vIdx + 2] = mc; cols[vIdx + 3] = mc;
                }
            }

            // 3) 4 glowing HDR crimson eyes clustered on the head carapace
            Vector3 browPos = Vector3.Lerp(spinePos[1], spinePos[2], 0.55f);
            Vector3 browRight = spineRight[2];
            Vector3 browFwd = new Vector3(-browRight.z, 0f, browRight.x);
            float browR = spineRad[2];

            for (int e = 0; e < EyeCount; e++)
            {
                float sgn = (e & 1) == 0 ? -1f : 1f;
                bool outer = e >= 2;
                float lat = (outer ? 0.66f : 0.32f) * browR * sgn;
                float fwdOff = outer ? -0.02f : 0.07f;
                float heightOff = (outer ? 0.52f : 0.70f) * browR * WormHeightScale;
                float eyeRad = outer ? 0.036f : 0.046f;

                Vector3 eBase = browPos + browRight * lat + browFwd * fwdOff + Vector3.up * heightOff;
                Vector3 eOut = (browRight * (sgn * 0.45f) + browFwd * 0.55f + Vector3.up * 0.70f).normalized;
                Vector3 eSide = Vector3.Cross(Vector3.up, eOut).normalized;
                Vector3 eUp = Vector3.Cross(eOut, eSide).normalized;

                int b = EyeStartVert + e * 5;
                verts[b + 0] = eBase + eOut * (eyeRad * 0.75f);
                verts[b + 1] = eBase + eSide * eyeRad;
                verts[b + 2] = eBase + eUp * eyeRad;
                verts[b + 3] = eBase - eSide * eyeRad;
                verts[b + 4] = eBase - eUp * eyeRad;
                for (int k = 0; k < 5; k++)
                {
                    norms[b + k] = eOut;
                    cols[b + k] = new Color(1.35f, 1.0f, 0f, 1f); // Bright glowing blood-crimson eyes!
                }
            }

            // 4) 9 sleek swept-back dorsal chitin spines embedded cleanly along the spine crest
            for (int s = 0; s < SpikeCount; s++)
            {
                int r = 3 + s * 2;
                if (r > SpineRings - 3) r = SpineRings - 3;
                Vector3 cPos = spinePos[r];
                Vector3 right = spineRight[r];
                Vector3 fwd = new Vector3(-right.z, 0f, right.x);
                float rad = spineRad[r];
                float spikeH = rad * Mathf.Lerp(0.82f, 0.58f, s / (float)SpikeCount);
                Vector3 topBase = cPos + Vector3.up * (rad * WormHeightScale * 0.74f);

                int b = SpikeStartVert + s * 4;
                verts[b + 0] = topBase + fwd * (rad * 0.42f);
                verts[b + 1] = topBase - fwd * (rad * 0.20f) - right * (rad * 0.16f);
                verts[b + 2] = topBase - fwd * (rad * 0.20f) + right * (rad * 0.16f);
                verts[b + 3] = topBase - fwd * (rad * 0.65f) + Vector3.up * spikeH;
                norms[b + 0] = Vector3.up;
                norms[b + 1] = (-right + Vector3.up).normalized;
                norms[b + 2] = (right + Vector3.up).normalized;
                norms[b + 3] = (Vector3.up - fwd * 0.35f).normalized;
                cols[b + 0] = new Color(0f, 0.85f, 0f, 1f);
                cols[b + 1] = new Color(0f, 0.80f, 0f, 1f);
                cols[b + 2] = new Color(0f, 0.80f, 0f, 1f);
                cols[b + 3] = new Color(0.85f, 1.00f, 0f, 1f); // Subtle crimson spine tips
            }

            // 5) 4 pairs of sleek skittering chitin legs rowing outward
            for (int p = 0; p < LegPairs; p++)
            {
                int r = 4 + p * 3;
                Vector3 cPos = spinePos[r];
                Vector3 right = spineRight[r];
                Vector3 fwd = new Vector3(-right.z, 0f, right.x);
                float rad = spineRad[r];

                for (int side = 0; side < 2; side++)
                {
                    float sgn = side == 0 ? -1f : 1f;
                    float legPhase = phase * 2.1f + p * 1.65f + side * Mathf.PI;
                    float strideZ = Mathf.Sin(legPhase) * Mathf.Lerp(0.05f, 0.17f, speedFrac);
                    float liftY = Mathf.Max(0f, Mathf.Cos(legPhase)) * Mathf.Lerp(0.02f, 0.07f, speedFrac);

                    Vector3 root = cPos + right * (rad * 0.72f * sgn) + Vector3.up * (rad * 0.10f);
                    Vector3 knee = root + right * (rad * 0.95f * sgn) + fwd * (strideZ * 0.45f) + Vector3.up * (0.11f + liftY);
                    Vector3 tip = root + right * (rad * 1.68f * sgn) + fwd * (strideZ - 0.12f) + Vector3.up * (0.01f + liftY * 0.30f);

                    Vector3 thick = fwd * 0.032f;
                    int b = LegStartVert + (p * 2 + side) * 6;
                    verts[b + 0] = root - thick;
                    verts[b + 1] = root + thick;
                    verts[b + 2] = knee - thick * 0.68f;
                    verts[b + 3] = knee + thick * 0.68f;
                    verts[b + 4] = tip - thick * 0.18f;
                    verts[b + 5] = tip + thick * 0.18f;

                    Vector3 ln = (right * sgn + Vector3.up * 0.65f).normalized;
                    for (int k = 0; k < 6; k++)
                    {
                        norms[b + k] = ln;
                        cols[b + k] = new Color(k >= 4 ? 0.65f : 0f, 0.85f, 0f, 1f);
                    }
                }
            }

            slot.BodyMesh.vertices = verts;
            slot.BodyMesh.normals = norms;
            slot.BodyMesh.colors = cols;
            slot.BodyMesh.RecalculateBounds();
        }

        static void UpdateInvulnShieldRing(WormSlot slot, float phase, float invuln)
        {
            const int segs = 32;
            var verts = slot.InvulnRingVerts;
            var cols = slot.InvulnRingColors;
            float rOuter = Mathf.Lerp(1.06f, 0.86f, invuln) + Mathf.Sin(phase * 3.0f) * 0.04f;
            float rInner = rOuter * 0.58f;
            float yOuter = 0.28f;
            float yInner = 0.06f;

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * (Mathf.PI * 2f) + phase * 0.45f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                verts[i * 2 + 0] = new Vector3(ca * rInner, yInner, sa * rInner);
                verts[i * 2 + 1] = new Vector3(ca * rOuter, yOuter, sa * rOuter);
                Color cIn = new Color(1f, 0.92f, 0.65f, invuln * 0.85f);
                Color cOut = new Color(1f, 0.75f, 0.35f, invuln * 0.95f);
                cols[i * 2 + 0] = cIn;
                cols[i * 2 + 1] = cOut;
            }
            slot.InvulnRingMesh.vertices = verts;
            slot.InvulnRingMesh.colors = cols;
            slot.InvulnRingMesh.RecalculateBounds();
        }

        static void UpdateSlitherTrail(WormSlot slot, MapNavGrid nav, Vector3 anchor, Vector3 forward, float scale)
        {
            var verts = slot.TrailVerts;
            var cols = slot.TrailColors;
            int count = slot.TrailCount;

            for (int i = 0; i < TrailHistoryCount; i++)
            {
                int sampleIdx = Mathf.Min(i, count - 1);
                Vector3 p = sampleIdx == 0 ? anchor : slot.TrailPts[sampleIdx];
                float gy = DarkSakuraCorruptionView.SampleGroundY(nav, p.x, p.z);
                p.y = Mathf.Max(p.y, gy) + 0.055f;

                Vector3 tang;
                if (i == 0)
                    tang = forward;
                else
                {
                    Vector3 prev = slot.TrailPts[Mathf.Min(i - 1, count - 1)];
                    tang = prev - p;
                    tang.y = 0f;
                    if (tang.sqrMagnitude < 1e-5f) tang = forward;
                    else tang.Normalize();
                }

                Vector3 side = new Vector3(tang.z, 0f, -tang.x);
                float frac = i / (float)(TrailHistoryCount - 1);
                float halfW = Mathf.Lerp(0.36f, 0.08f, frac) * scale;
                float alpha = i < count ? Mathf.Pow(1f - frac, 1.15f) * 0.96f : 0f;

                verts[i * 2 + 0] = p - side * halfW;
                verts[i * 2 + 1] = p + side * halfW;
                Color col = new Color(1f, 1f, 1f, alpha);
                cols[i * 2 + 0] = col;
                cols[i * 2 + 1] = col;
            }

            slot.TrailMesh.vertices = verts;
            slot.TrailMesh.colors = cols;
            slot.TrailMesh.RecalculateBounds();
        }

        static void UpdateWormWisps(WormSlot slot, Vector3 anchor, Vector3 forward, float phase, float invuln)
        {
            var verts = slot.WispVerts;
            var cols = slot.WispColors;
            var cam = Camera.main;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;
            Vector3 side = new Vector3(forward.z, 0f, -forward.x);

            for (int w = 0; w < WispCount; w++)
            {
                float cycle = (phase * 0.14f + w / (float)WispCount) % 1f;
                float angle = w * 2.1f + phase * 0.55f;
                float r = Mathf.Lerp(0.28f, 0.72f, cycle);
                float along = Mathf.Lerp(0.45f, -0.75f, cycle);
                Vector3 center = anchor
                    + forward * along
                    + side * (Mathf.Sin(angle) * r)
                    + Vector3.up * (0.14f + cycle * (0.95f + invuln * 0.35f));

                float size = Mathf.Sin(cycle * Mathf.PI) * Mathf.Lerp(0.32f, 0.50f, invuln);
                float alpha = Mathf.Sin(cycle * Mathf.PI) * 0.85f;
                Vector3 rx = camRight * (size * 0.5f);
                Vector3 ry = camUp * (size * 0.65f);

                int v = w * 4;
                verts[v + 0] = center - rx - ry;
                verts[v + 1] = center + rx - ry;
                verts[v + 2] = center + rx + ry;
                verts[v + 3] = center - rx + ry;
                Color c = new Color(1f, 1f, 1f, alpha);
                cols[v + 0] = c; cols[v + 1] = c; cols[v + 2] = c; cols[v + 3] = c;
            }

            slot.WispMesh.vertices = verts;
            slot.WispMesh.colors = cols;
            slot.WispMesh.RecalculateBounds();
        }

        static void UpdateBursts(float dt)
        {
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                var s = activeBursts[i];
                s.Elapsed += dt;
                if (s.Elapsed >= s.Duration)
                {
                    ReturnBurstToPool(s);
                    activeBursts.RemoveAt(i);
                    continue;
                }

                bool isStart = s.Kind == BurstKind.MorphStart;
                float prog = Mathf.Clamp01(s.Elapsed / s.Duration);
                float crownDur = isStart ? StartCrownDuration : ReformCrownDuration;
                float crownProg = Mathf.Clamp01(s.Elapsed / crownDur);
                Color accent = s.IsFriendly ? DarkSakuraCorruptionView.AllyCrimson : DarkSakuraCorruptionView.EnemyCrimson;

                // 1) Ground Grail mud splash
                float groundAlpha = prog < 0.14f
                    ? Mathf.SmoothStep(0f, 1f, prog / 0.14f)
                    : Mathf.Pow(1f - Mathf.Clamp01((prog - 0.14f) / 0.86f), 1.35f);
                s.GroundProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                s.GroundProps.SetColor(IdAccentColor, isStart ? Color.Lerp(accent, InvulnGoldHdr, Mathf.Max(0f, 1f - prog * 2.4f) * 0.45f) : accent);
                s.GroundProps.SetFloat(IdMode, 0f);
                s.GroundProps.SetFloat(IdProgress, prog);
                s.GroundProps.SetFloat(IdAlpha, groundAlpha * 0.94f);
                s.GroundProps.SetFloat(IdSeed, s.Seed);
                s.GroundRenderer.SetPropertyBlock(s.GroundProps);

                // 2) Abyssal shadow crown burst
                bool crownActive = s.Elapsed < crownDur;
                s.CrownGo.SetActive(crownActive);
                if (crownActive)
                {
                    float easeOut = 1f - Mathf.Pow(1f - crownProg, 2.2f);
                    float baseR = isStart ? Mathf.Lerp(0.45f, 1.75f, easeOut) : Mathf.Lerp(1.50f, 0.55f, easeOut);
                    float topFlare = isStart ? Mathf.Lerp(0.20f, 0.95f, easeOut) : Mathf.Lerp(0.65f, 0.15f, easeOut);
                    float height = isStart
                        ? Mathf.Sin(crownProg * Mathf.PI) * 1.95f + 0.25f
                        : Mathf.Sin(crownProg * Mathf.PI) * 2.45f + 0.30f;
                    float crownAlpha = Mathf.Sin(crownProg * Mathf.PI);

                    DarkSakuraCorruptionView.UpdateCrownMesh(
                        s.CrownMesh, s.CrownVerts, s.CrownColors, BurstCrownSegs, s.Nav,
                        s.CenterWorld, baseR, topFlare, height, s.Seed);

                    s.CrownProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                    s.CrownProps.SetColor(IdAccentColor, accent);
                    s.CrownProps.SetFloat(IdProgress, crownProg);
                    s.CrownProps.SetFloat(IdAlpha, crownAlpha * 0.95f);
                    s.CrownProps.SetFloat(IdSeed, s.Seed);
                    s.CrownRenderer.SetPropertyBlock(s.CrownProps);
                }

                // 3) Outward radial obsidian-crimson shards
                float shardAlpha = prog < 0.65f ? Mathf.Pow(1f - prog / 0.65f, 1.25f) : 0f;
                s.ShardGo.SetActive(shardAlpha > 0.02f);
                if (shardAlpha > 0.02f)
                {
                    float tSh = Mathf.Clamp01(prog / 0.65f);
                    float ease = 1f - Mathf.Pow(1f - tSh, 2.0f);
                    for (int k = 0; k < BurstShardCount; k++)
                    {
                        float a = (k / (float)BurstShardCount) * (Mathf.PI * 2f) + s.Seed * 0.13f;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                        float dist = isStart ? Mathf.Lerp(0.35f, 2.45f, ease) : Mathf.Lerp(1.95f, 0.45f, ease);
                        float y = 0.25f + Mathf.Sin(tSh * Mathf.PI) * (isStart ? 1.15f : 1.75f);
                        float len = Mathf.Lerp(0.85f, 0.32f, tSh);
                        float w = Mathf.Lerp(0.20f, 0.07f, tSh);
                        Vector3 p = s.CenterWorld + dir * dist + Vector3.up * y;

                        int v = k * 4;
                        s.ShardVerts[v + 0] = p - dir * (len * 0.5f) - side * w;
                        s.ShardVerts[v + 1] = p - dir * (len * 0.5f) + side * w;
                        s.ShardVerts[v + 2] = p + dir * (len * 0.5f) + side * (w * 0.35f) + Vector3.up * 0.22f;
                        s.ShardVerts[v + 3] = p + dir * (len * 0.5f) - side * (w * 0.35f) + Vector3.up * 0.22f;
                        Color c = new Color(1f, 1f, 1f, shardAlpha);
                        s.ShardColors[v + 0] = c; s.ShardColors[v + 1] = c; s.ShardColors[v + 2] = c; s.ShardColors[v + 3] = c;
                    }
                    s.ShardMesh.vertices = s.ShardVerts;
                    s.ShardMesh.colors = s.ShardColors;
                    s.ShardMesh.RecalculateBounds();

                    s.ShardProps.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                    s.ShardProps.SetColor(IdAccentColor, accent);
                    s.ShardProps.SetFloat(IdMode, 5f);
                    s.ShardProps.SetFloat(IdProgress, tSh);
                    s.ShardProps.SetFloat(IdAlpha, shardAlpha);
                    s.ShardProps.SetFloat(IdSeed, s.Seed);
                    s.ShardRenderer.SetPropertyBlock(s.ShardProps);
                }
            }
        }

        /// <summary>EditMode visual audit helper: poses a Crest Worm + optional burst directly at world coordinates.</summary>
        internal static void RenderAuditSnapshot(
            MapNavGrid nav, Vector3 posWorld, Vector3 forward,
            float phase, float speedFrac, float invuln, bool friendly,
            float burstElapsed = -1f, bool reformBurst = false)
        {
            if (!EnsureWormMaterial()) return;
            const int auditId = -9001;
            if (!activeWorms.TryGetValue(auditId, out var slot))
            {
                slot = CreateWormSlot();
                activeWorms.Add(auditId, slot);
            }
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();

            slot.TrailCount = TrailHistoryCount;
            for (int i = 0; i < TrailHistoryCount; i++)
            {
                float back = i * 0.28f;
                float wiggle = Mathf.Sin(i * 0.55f - phase * 0.4f) * 0.14f;
                Vector3 side = new Vector3(forward.z, 0f, -forward.x);
                slot.TrailPts[i] = posWorld - forward * back + side * wiggle;
            }
            UpdateWormVisuals(slot, nav, posWorld, forward, 1f, phase, speedFrac, invuln, friendly);

            ClearBursts();
            if (burstElapsed >= 0f)
            {
                var posSim = WorldScale.ToSim(posWorld);
                SpawnBurst(reformBurst ? BurstKind.ReformEnd : BurstKind.MorphStart, null, posSim, friendly);
                if (activeBursts.Count > 0)
                {
                    activeBursts[0].CenterWorld = posWorld;
                    activeBursts[0].Nav = nav;
                    UpdateBursts(burstElapsed);
                }
            }
        }

        static void SetWormSlotActive(WormSlot slot, bool active)
        {
            if (slot.RootGo != null && slot.RootGo.activeSelf != active) slot.RootGo.SetActive(active);
            if (!active)
            {
                if (slot.TrailGo != null && slot.TrailGo.activeSelf) slot.TrailGo.SetActive(false);
                if (slot.WispGo != null && slot.WispGo.activeSelf) slot.WispGo.SetActive(false);
            }
        }

        static void HideWorms()
        {
            foreach (var kv in activeWorms)
            {
                SetWormSlotActive(kv.Value, false);
                kv.Value.HasLastPos = false;
                kv.Value.TrailCount = 0;
            }
        }

        static void ReturnBurstToPool(BurstSlot s)
        {
            if (s.GroundGo != null) s.GroundGo.SetActive(false);
            if (s.CrownGo != null) s.CrownGo.SetActive(false);
            if (s.ShardGo != null) s.ShardGo.SetActive(false);
            burstPool.Push(s);
        }

        static void ClearBursts()
        {
            for (int i = 0; i < activeBursts.Count; i++)
                ReturnBurstToPool(activeBursts[i]);
            activeBursts.Clear();
        }

        internal static void HideAll()
        {
            HideWorms();
            ClearBursts();
        }

        internal static void Dispose()
        {
            foreach (var kv in activeWorms)
            {
                var s = kv.Value;
                ViewRuntimeUtils.DestroySafe(s.BodyMesh);
                ViewRuntimeUtils.DestroySafe(s.InvulnRingMesh);
                ViewRuntimeUtils.DestroySafe(s.TrailMesh);
                ViewRuntimeUtils.DestroySafe(s.WispMesh);
                ViewRuntimeUtils.DestroySafe(s.TrailGo);
                ViewRuntimeUtils.DestroySafe(s.WispGo);
                ViewRuntimeUtils.DestroySafe(s.RootGo);
            }
            activeWorms.Clear();

            void DestroyBurst(BurstSlot s)
            {
                ViewRuntimeUtils.DestroySafe(s.GroundMesh);
                ViewRuntimeUtils.DestroySafe(s.CrownMesh);
                ViewRuntimeUtils.DestroySafe(s.ShardMesh);
                ViewRuntimeUtils.DestroySafe(s.GroundGo);
                ViewRuntimeUtils.DestroySafe(s.CrownGo);
                ViewRuntimeUtils.DestroySafe(s.ShardGo);
            }

            for (int i = 0; i < activeBursts.Count; i++) DestroyBurst(activeBursts[i]);
            activeBursts.Clear();
            while (burstPool.Count > 0) DestroyBurst(burstPool.Pop());

            ViewRuntimeUtils.DestroySafe(wormMat);
            wormMat = null;
            trackedWorld = null;
            trackedRound = -1;
        }
    }
}
