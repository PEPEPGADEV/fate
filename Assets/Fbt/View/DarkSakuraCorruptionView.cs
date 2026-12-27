using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Heaven's Feel Grail Corruption world VFX for Dark Sakura R (<see cref="DarkSakuraCorruption"/>),
    /// Dark Sakura's manifested shadow aura, Grail shard devour vortices, plus shared curb/wall-safe
    /// terrain disc, 2-pass 3D crown mesh builders, and strictly queue-layered materials reused by
    /// <see cref="DarkSakuraShadowGiantView"/> so overlapping effects NEVER z-fight or flicker.
    /// Standalone helper (never a <see cref="UnitViews"/> partial).
    /// </summary>
    internal static class DarkSakuraCorruptionView
    {
        const float GeomEps = 1.5f;
        const float PersistentPuddleRadiusSim = 114f;
        const float SakuraManifestPuddleRadiusSim = 104f;
        const float RaisableCorpsePuddleRadiusSim = 118f;
        const float CastPoolRadiusSim = 215f;
        const float SummonPortalRadiusSim = 232f;
        const float GrailDevourRadiusSim = 195f;
        const float DeathSplashRadiusSim = 195f;

        const float SummonPortalDuration = 1.32f;
        const float SummonCrownDuration = 0.60f;
        const float SummonRibbonDuration = 0.78f;
        const float GrailDevourDuration = 0.95f;
        const float DeathDissolveDuration = 0.92f;

        const int PortalRibbonCount = 6;
        const int DevourRibbonCount = 8;
        const int MaxBurstRibbons = 8;
        const int PersistentWispCount = 8;
        const int SakuraWispCount = 5;
        const int SummonCrownSegs = 64;
        internal const int CrownHeightRings = 5;

        const int QueueAuraGround = (int)RenderQueue.Transparent + 12;
        const int QueueBurstGround = (int)RenderQueue.Transparent + 14;
        const int QueueCrown = (int)RenderQueue.Transparent + 17;
        const int QueueAerial = (int)RenderQueue.Transparent + 18;

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");
        static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        static readonly int IdSmokeTex = Shader.PropertyToID("_SmokeTex");
        static readonly int IdCrackTex = Shader.PropertyToID("_CrackTex");

        // Ufotable Heaven's Feel palette: opaque abyssal pitch-black Grail oil + pure deep blood-crimson veins.
        internal static readonly Color MudObsidian = new Color(0.007f, 0.002f, 0.006f, 0.99f);
        internal static readonly Color AllyCrimson = new Color(1.70f, 0.030f, 0.038f, 1f);
        internal static readonly Color EnemyCrimson = new Color(1.95f, 0.045f, 0.030f, 1f);
        internal static readonly Color RibbonObsidian = new Color(0.008f, 0.002f, 0.006f, 0.985f);

        enum BurstKind : byte
        {
            CastPool,
            GrailDevour,
            SummonPortal,
            DeathDissolve,
        }

        sealed class BurstSlot
        {
            public BurstKind Kind;
            public int OwnerMasterId = -1;
            public bool CastAborted;
            public float AbortFade;
            public bool SeamlessFromCast;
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

            public GameObject RibbonGo;
            public MeshRenderer RibbonRenderer;
            public Mesh RibbonMesh;
            public MaterialPropertyBlock RibbonProps;
            public Vector3[] RibbonVerts;
            public Color[] RibbonColors;
        }

        sealed class AuraSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;
            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastCenterX;
            public float LastCenterY;
            public float LastRadiusSim;

            public GameObject WispGo;
            public MeshRenderer WispRenderer;
            public Mesh WispMesh;
            public MaterialPropertyBlock WispProps;
            public Vector3[] WispVerts;
            public Color[] WispColors;

            public float Phase;
            public bool SeenThisFrame;
        }

        static Material auraGroundMat;
        static Material burstGroundMat;
        static Material crownMat;
        static Material aerialVfxMat;

        static readonly List<BurstSlot> activeBursts = new List<BurstSlot>(8);
        static readonly Stack<BurstSlot> burstPool = new Stack<BurstSlot>(8);
        static readonly Dictionary<int, AuraSlot> unitAuras = new Dictionary<int, AuraSlot>(6);
        static readonly List<int> staleAuraIds = new List<int>(6);
        static Simulation trackedWorld;
        static int trackedRound = -1;
        static bool reloadHooked;

        static bool EnsureMaterials()
        {
            if (auraGroundMat != null && burstGroundMat != null && aerialVfxMat != null && crownMat != null)
                return true;

            var mainShader = ViewRuntimeUtils.ResolveShader("DarkSakuraCorruptionVfx", "Fbt/DarkSakuraCorruptionVfx");
            if (mainShader == null) return false;

            var noiseTex = Resources.Load<Texture2D>("Vfx/LeiHeng/fx_t_noise_12");
            var smokeTex = Resources.Load<Texture2D>("Vfx/Angra/angra_fog");
            var crackTex = Resources.Load<Texture2D>("Vfx/LeiHeng/Fx_T_Shape_Crack_03");
            void BindTextures(Material m)
            {
                if (noiseTex != null) m.SetTexture(IdNoiseTex, noiseTex);
                if (smokeTex != null) m.SetTexture(IdSmokeTex, smokeTex);
                if (crackTex != null) m.SetTexture(IdCrackTex, crackTex);
            }

            if (auraGroundMat == null)
            {
                auraGroundMat = new Material(mainShader)
                {
                    name = "DarkSakuraAuraGroundMat",
                    renderQueue = QueueAuraGround,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                BindTextures(auraGroundMat);
                VfxPlayer.EnqueueMaterialWarmup(auraGroundMat);
            }
            if (burstGroundMat == null)
            {
                burstGroundMat = new Material(mainShader)
                {
                    name = "DarkSakuraBurstGroundMat",
                    renderQueue = QueueBurstGround,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                BindTextures(burstGroundMat);
                VfxPlayer.EnqueueMaterialWarmup(burstGroundMat);
            }
            if (aerialVfxMat == null)
            {
                aerialVfxMat = new Material(mainShader)
                {
                    name = "DarkSakuraAerialVfxMat",
                    renderQueue = QueueAerial,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                BindTextures(aerialVfxMat);
                VfxPlayer.EnqueueMaterialWarmup(aerialVfxMat);
            }
            if (crownMat == null)
            {
                var crownShader = ViewRuntimeUtils.ResolveShader("DarkSakuraCrownVfx", "Fbt/DarkSakuraCrownVfx") ?? mainShader;
                crownMat = new Material(crownShader)
                {
                    name = "DarkSakuraCrownVfxMat",
                    renderQueue = QueueCrown,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                VfxPlayer.EnqueueMaterialWarmup(crownMat);
            }
            return true;
        }

        internal static Material GetAuraGroundMaterial() => EnsureMaterials() ? auraGroundMat : null;
        internal static Material GetBurstGroundMaterial() => EnsureMaterials() ? burstGroundMat : null;
        internal static Material GetCrownMaterial() => EnsureMaterials() ? crownMat : null;
        internal static Material GetAerialMaterial() => EnsureMaterials() ? aerialVfxMat : null;

        static void EnsureReloadHook()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
        }

        internal static void SpawnCastPool(Simulation world, int masterUnitId, Num.Vector2 posSim, float castDuration, bool isFriendly)
        {
            RetireCastPoolsForMaster(masterUnitId);
            SpawnBurst(world, BurstKind.CastPool, masterUnitId, posSim, CastPoolRadiusSim, Mathf.Max(0.25f, castDuration + 0.12f), isFriendly, seamlessFromCast: false);
        }

        internal static void SpawnGrailDevour(Simulation world, Num.Vector2 posSim, bool isFriendly) =>
            SpawnBurst(world, BurstKind.GrailDevour, -1, posSim, GrailDevourRadiusSim, GrailDevourDuration, isFriendly, seamlessFromCast: false);

        internal static void SpawnSummonPortal(Simulation world, int masterUnitId, Num.Vector2 posSim, bool isFriendly)
        {
            bool hadCast = RetireCastPoolsForMaster(masterUnitId);
            SpawnBurst(world, BurstKind.SummonPortal, masterUnitId, posSim, SummonPortalRadiusSim, SummonPortalDuration, isFriendly, seamlessFromCast: hadCast);
        }

        internal static void SpawnDeathDissolve(Simulation world, Num.Vector2 posSim, bool isFriendly) =>
            SpawnBurst(world, BurstKind.DeathDissolve, -1, posSim, DeathSplashRadiusSim, DeathDissolveDuration, isFriendly, seamlessFromCast: false);

        static bool RetireCastPoolsForMaster(int masterUnitId)
        {
            if (masterUnitId < 0) return false;
            bool removed = false;
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                var b = activeBursts[i];
                if (b.Kind == BurstKind.CastPool && b.OwnerMasterId == masterUnitId)
                {
                    SetBurstActive(b, false);
                    burstPool.Push(b);
                    activeBursts.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        static void SpawnBurst(
            Simulation world, BurstKind kind, int masterUnitId, Num.Vector2 posSim,
            float radiusSim, float duration, bool isFriendly, bool seamlessFromCast)
        {
            if (!EnsureMaterials()) return;
            EnsureReloadHook();

            var nav = world?.Nav;
            var slot = burstPool.Count > 0 ? burstPool.Pop() : CreateBurstSlot();
            slot.Kind = kind;
            slot.OwnerMasterId = masterUnitId;
            slot.CastAborted = false;
            slot.AbortFade = 1f;
            slot.SeamlessFromCast = seamlessFromCast;
            slot.Nav = nav;
            slot.CenterSim = posSim;
            slot.CenterWorld = new Vector3(
                posSim.X * WorldScale.MetersPerUnit,
                SampleGroundY(nav, posSim.X * WorldScale.MetersPerUnit, posSim.Y * WorldScale.MetersPerUnit),
                posSim.Y * WorldScale.MetersPerUnit);
            slot.RadiusSim = radiusSim;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.IsFriendly = isFriendly;
            slot.Seed = (posSim.X * 0.013f + posSim.Y * 0.017f) % 19.3f;

            RebuildTerrainDiscMesh(slot.GroundMesh, nav, posSim, radiusSim, 56, 12, 0.072f);
            slot.RibbonGo.transform.position = slot.CenterWorld;
            UpdateBurstVisual(slot);
            activeBursts.Add(slot);
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool inMatchWorld, float frameDt)
        {
            if (!inMatchWorld || world == null || views == null)
            {
                HideAll();
                ResetTracking();
                return;
            }

            if (!EnsureMaterials())
            {
                HideAll();
                return;
            }
            EnsureReloadHook();

            int roundNum = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            if (!ReferenceEquals(trackedWorld, world) || trackedRound != roundNum)
            {
                trackedWorld = world;
                trackedRound = roundNum;
                HideAll();
            }

            float dt = Mathf.Clamp(frameDt, 0f, 0.1f);
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                var b = activeBursts[i];
                b.Elapsed += dt;

                // If Dark Sakura's R cast was cancelled/interrupted before summoning, smoothly dissolve the CastPool.
                if (b.Kind == BurstKind.CastPool && b.OwnerMasterId >= 0)
                {
                    var m = world.GetUnit(b.OwnerMasterId);
                    bool stillCastingR = m != null && m.MasterState == MasterState.Active && m.Casting is DarkSakuraCorruption;
                    if (!stillCastingR && b.Elapsed > 0.04f)
                        b.CastAborted = true;
                    if (b.CastAborted)
                        b.AbortFade = Mathf.Max(0f, b.AbortFade - dt / 0.16f);
                }

                if (b.Elapsed >= b.Duration || (b.CastAborted && b.AbortFade <= 0.005f))
                {
                    SetBurstActive(b, false);
                    burstPool.Push(b);
                    activeBursts.RemoveAt(i);
                    continue;
                }

                bool vis = b.IsFriendly || views.IsPointVisible(b.CenterSim);
                if (!vis)
                {
                    SetBurstActive(b, false);
                    continue;
                }
                UpdateBurstVisual(b);
            }

            int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            foreach (var kv in unitAuras) kv.Value.SeenThisFrame = false;

            var cam = Camera.main;
            var camRight = cam != null ? cam.transform.right : Vector3.right;
            var camUp = cam != null ? cam.transform.up : Vector3.up;

            var ownMaster = ownUnit != null ? world.GetMaster(ownUnit) : null;
            var ownCorr = ownMaster != null && ownMaster.Loadout == Loadouts.DarkSakura
                && !world.Rounds.Duel.IsTriadArena
                && world.Rounds.AngraMainyu.IsGrailCorruptionUnlocked
                ? DarkSakuraCorruption.Of(ownMaster)
                : null;
            bool canHighlightCorpses = ownCorr != null && ownUnit != null && ownUnit.IsAlive
                && ownMaster.MasterState != MasterState.Downed
                && ownCorr.IsReadyFor(world, ownMaster);

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                bool isCorrupted = u.IsAlive && u.IsCorruptedHero;
                bool isActiveSakura = u.IsAlive && u.Kind == UnitKind.Master
                    && u.Loadout == Loadouts.DarkSakura && u.MasterState == MasterState.Active;
                bool isRaisableCorpse = !isCorrupted && !isActiveSakura && canHighlightCorpses
                    && ownCorr.IsRaisableCorpse(world, ownMaster, u);
                if (!isCorrupted && !isActiveSakura && !isRaisableCorpse) continue;

                bool isFriendly = ownUnit != null ? ownUnit.IsAlly(u) : u.Team == ownTeam;
                var drawnTr = views.Drawn(u.Id, out _);
                bool visible = drawnTr != null && drawnTr.gameObject.activeInHierarchy
                    && (isFriendly || views.IsPointVisible(u.Position));
                if (!visible)
                {
                    if (unitAuras.TryGetValue(u.Id, out var hidden)) HideAuraSlot(hidden);
                    continue;
                }

                var aura = EnsureAuraSlot(u.Id);
                aura.SeenThisFrame = true;
                aura.Phase += dt * (isRaisableCorpse ? 1f : u.TimeScale);

                float targetRadius = isCorrupted ? PersistentPuddleRadiusSim
                    : isActiveSakura ? SakuraManifestPuddleRadiusSim
                    : RaisableCorpsePuddleRadiusSim;
                var worldPos = drawnTr.position;
                var simPos = WorldScale.ToSim(worldPos);
                if (!aura.HasCachedGeom || aura.LastNav != world.Nav
                    || Mathf.Abs(simPos.X - aura.LastCenterX) > GeomEps
                    || Mathf.Abs(simPos.Y - aura.LastCenterY) > GeomEps
                    || Mathf.Abs(targetRadius - aura.LastRadiusSim) > GeomEps)
                {
                    RebuildTerrainDiscMesh(aura.GroundMesh, world.Nav, simPos, targetRadius, 48, 10, 0.064f);
                    aura.HasCachedGeom = true;
                    aura.LastNav = world.Nav;
                    aura.LastCenterX = simPos.X;
                    aura.LastCenterY = simPos.Y;
                    aura.LastRadiusSim = targetRadius;
                }

                var accent = isFriendly ? AllyCrimson : EnemyCrimson;
                float unitSeed = u.Id * 3.17f + 1.3f;

                if (isCorrupted)
                {
                    float hpFrac = u.MaxHealth > 0f ? Mathf.Clamp01(u.Health / u.MaxHealth) : 0f;
                    float cmElapsed = CorruptedHeroModifier.Of(u) is CorruptedHeroModifier cm ? cm.Elapsed : 5f;
                    // Delay underfoot puddle fade-in until SummonPortal is dissolving (0.55..1.15 s) so the two
                    // ground discs NEVER overlap as a double seam or flicker during summon!
                    float groundEmerge = ViewRuntimeUtils.SmoothRange01(0.55f, 1.15f, cmElapsed);
                    float wispEmerge = Mathf.Clamp01(cmElapsed / 0.25f);
                    float baseStrength = 0.72f + 0.24f * hpFrac;
                    float groundAlpha = baseStrength * groundEmerge;
                    float wispAlpha = baseStrength * wispEmerge;

                    if (groundAlpha > 0.01f)
                    {
                        aura.GroundGo.SetActive(true);
                        aura.GroundProps.Clear();
                        aura.GroundProps.SetColor(IdPrimaryColor, MudObsidian);
                        aura.GroundProps.SetColor(IdAccentColor, accent);
                        aura.GroundProps.SetFloat(IdMode, 0f);
                        aura.GroundProps.SetFloat(IdProgress, 0f);
                        aura.GroundProps.SetFloat(IdAlpha, groundAlpha);
                        aura.GroundProps.SetFloat(IdSeed, unitSeed);
                        aura.GroundRenderer.SetPropertyBlock(aura.GroundProps);
                    }
                    else if (aura.GroundGo.activeSelf)
                    {
                        aura.GroundGo.SetActive(false);
                    }

                    aura.WispGo.SetActive(wispAlpha > 0.01f);
                    if (aura.WispGo.activeSelf)
                    {
                        aura.WispGo.transform.position = worldPos;
                        UpdatePersistentWisps(aura, PersistentWispCount, camRight, camUp, accent, wispAlpha, unitSeed, 1.0f);
                    }
                }
                else if (isActiveSakura)
                {
                    // Dark Sakura manifested shadow presence: sleek dark Grail oil underfoot + drifting shadow curls.
                    // Suppress underfoot puddle while DarkSakuraDevourView owns the single abyssal vortex/gulp pool
                    // under this Master so two black puddles NEVER stack concentrically.
                    bool casting = u.Casting != null;
                    float alpha = casting ? 0.90f : 0.72f;
                    bool devourOwnsPool = u.Casting is DarkSakuraDevourCorpse || DarkSakuraDevourView.HasActiveOriginPoolFor(u.Id);
                    if (devourOwnsPool)
                    {
                        if (aura.GroundGo.activeSelf) aura.GroundGo.SetActive(false);
                    }
                    else
                    {
                        aura.GroundGo.SetActive(true);
                        aura.GroundProps.Clear();
                        aura.GroundProps.SetColor(IdPrimaryColor, MudObsidian);
                        aura.GroundProps.SetColor(IdAccentColor, accent);
                        aura.GroundProps.SetFloat(IdMode, 0f);
                        aura.GroundProps.SetFloat(IdProgress, 0f);
                        aura.GroundProps.SetFloat(IdAlpha, alpha);
                        aura.GroundProps.SetFloat(IdSeed, unitSeed);
                        aura.GroundRenderer.SetPropertyBlock(aura.GroundProps);
                    }

                    aura.WispGo.SetActive(true);
                    aura.WispGo.transform.position = worldPos;
                    UpdatePersistentWisps(aura, SakuraWispCount, camRight, camUp, accent, alpha * 0.85f, unitSeed, 0.84f);
                }
                else
                {
                    // Subtle Dark Sakura-only Grail beacon under a fallen ally's body when R is ready to raise them.
                    float inRange = Num.Vector2.DistanceSquared(ownUnit.Position, u.Position) <= ownCorr.CastRange * ownCorr.CastRange ? 1f : 0.55f;
                    float pulse = 0.42f + 0.16f * Mathf.Sin(aura.Phase * 2.4f + unitSeed);
                    float alpha = pulse * inRange;
                    aura.GroundGo.SetActive(true);
                    aura.GroundProps.Clear();
                    aura.GroundProps.SetColor(IdPrimaryColor, MudObsidian);
                    aura.GroundProps.SetColor(IdAccentColor, AllyCrimson);
                    aura.GroundProps.SetFloat(IdMode, 0f);
                    aura.GroundProps.SetFloat(IdProgress, 0f);
                    aura.GroundProps.SetFloat(IdAlpha, alpha);
                    aura.GroundProps.SetFloat(IdSeed, unitSeed);
                    aura.GroundRenderer.SetPropertyBlock(aura.GroundProps);

                    aura.WispGo.SetActive(true);
                    aura.WispGo.transform.position = worldPos;
                    UpdatePersistentWisps(aura, 3, camRight, camUp, AllyCrimson, alpha * 0.80f, unitSeed, 0.72f);
                }
            }

            staleAuraIds.Clear();
            foreach (var kv in unitAuras)
                if (!kv.Value.SeenThisFrame) staleAuraIds.Add(kv.Key);
            for (int i = 0; i < staleAuraIds.Count; i++)
                HideAuraSlot(unitAuras[staleAuraIds[i]]);
        }

        internal static void RenderAuditSnapshot(
            MapNavGrid nav, Num.Vector2 centerSim, bool isFriendly, float portalElapsed,
            Vector3 heroWorldPos, float heroPhase, Vector3 camRight, Vector3 camUp,
            bool showCastPool = false, float castElapsed = 0.25f, bool showHeroPuddle = true)
        {
            if (!EnsureMaterials()) return;
            EnsureReloadHook();

            if (showCastPool)
            {
                var slot = burstPool.Count > 0 ? burstPool.Pop() : CreateBurstSlot();
                slot.Kind = BurstKind.CastPool;
                slot.OwnerMasterId = -1;
                slot.CastAborted = false;
                slot.AbortFade = 1f;
                slot.SeamlessFromCast = false;
                slot.Nav = nav;
                slot.CenterSim = centerSim;
                slot.CenterWorld = new Vector3(centerSim.X * WorldScale.MetersPerUnit, SampleGroundY(nav, centerSim.X * WorldScale.MetersPerUnit, centerSim.Y * WorldScale.MetersPerUnit), centerSim.Y * WorldScale.MetersPerUnit);
                slot.RadiusSim = CastPoolRadiusSim;
                slot.Elapsed = castElapsed;
                slot.Duration = 0.45f;
                slot.IsFriendly = isFriendly;
                slot.Seed = 1.7f;
                RebuildTerrainDiscMesh(slot.GroundMesh, nav, centerSim, CastPoolRadiusSim, 56, 12, 0.072f);
                slot.RibbonGo.transform.position = slot.CenterWorld;
                UpdateBurstVisual(slot);
                activeBursts.Add(slot);
            }
            else if (portalElapsed >= 0f)
            {
                var slot = burstPool.Count > 0 ? burstPool.Pop() : CreateBurstSlot();
                slot.Kind = BurstKind.SummonPortal;
                slot.OwnerMasterId = -1;
                slot.CastAborted = false;
                slot.AbortFade = 1f;
                slot.SeamlessFromCast = true;
                slot.Nav = nav;
                slot.CenterSim = centerSim;
                slot.CenterWorld = new Vector3(centerSim.X * WorldScale.MetersPerUnit, SampleGroundY(nav, centerSim.X * WorldScale.MetersPerUnit, centerSim.Y * WorldScale.MetersPerUnit), centerSim.Y * WorldScale.MetersPerUnit);
                slot.RadiusSim = SummonPortalRadiusSim;
                slot.Elapsed = portalElapsed;
                slot.Duration = SummonPortalDuration;
                slot.IsFriendly = isFriendly;
                slot.Seed = 1.7f;
                RebuildTerrainDiscMesh(slot.GroundMesh, nav, centerSim, SummonPortalRadiusSim, 56, 12, 0.072f);
                slot.RibbonGo.transform.position = slot.CenterWorld;
                UpdateBurstVisual(slot);
                activeBursts.Add(slot);
            }

            if (heroPhase >= 0f)
            {
                var aura = EnsureAuraSlot(-999);
                aura.Phase = heroPhase;
                var simPos = WorldScale.ToSim(heroWorldPos);
                var accent = isFriendly ? AllyCrimson : EnemyCrimson;
                if (showHeroPuddle)
                {
                    RebuildTerrainDiscMesh(aura.GroundMesh, nav, simPos, PersistentPuddleRadiusSim, 48, 10, 0.064f);
                    aura.GroundGo.SetActive(true);
                    aura.GroundProps.Clear();
                    aura.GroundProps.SetColor(IdPrimaryColor, MudObsidian);
                    aura.GroundProps.SetColor(IdAccentColor, accent);
                    aura.GroundProps.SetFloat(IdMode, 0f);
                    aura.GroundProps.SetFloat(IdProgress, 0f);
                    aura.GroundProps.SetFloat(IdAlpha, 0.94f);
                    aura.GroundProps.SetFloat(IdSeed, 4.2f);
                    aura.GroundRenderer.SetPropertyBlock(aura.GroundProps);
                }
                else
                {
                    aura.GroundGo.SetActive(false);
                }

                aura.WispGo.SetActive(true);
                aura.WispGo.transform.position = heroWorldPos;
                UpdatePersistentWisps(aura, PersistentWispCount, camRight, camUp, accent, 0.92f, 4.2f, 1.0f);
            }
        }

        static void UpdateBurstVisual(BurstSlot b)
        {
            float p = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.05f, b.Duration));
            var accent = b.IsFriendly ? AllyCrimson : EnemyCrimson;

            if (b.Kind == BurstKind.CastPool)
            {
                // Calm expanding Heaven's Feel ritual mud pool (_Mode = 7): opens smoothly across cast duration
                // and hands off seamlessly into SummonPortal on completion (zero blinking or coplanar Z-fighting).
                float fadeIn = Mathf.Clamp01(p / 0.20f);
                float fadeOut = b.CastAborted ? b.AbortFade : 1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.86f) / 0.14f));
                float alpha = fadeIn * fadeOut * 0.96f;
                b.GroundGo.SetActive(alpha > 0.01f);
                if (b.GroundGo.activeSelf)
                {
                    b.GroundProps.Clear();
                    b.GroundProps.SetColor(IdPrimaryColor, MudObsidian);
                    b.GroundProps.SetColor(IdAccentColor, accent);
                    b.GroundProps.SetFloat(IdMode, 7f);
                    b.GroundProps.SetFloat(IdProgress, p);
                    b.GroundProps.SetFloat(IdAlpha, alpha);
                    b.GroundProps.SetFloat(IdSeed, b.Seed);
                    b.GroundRenderer.SetPropertyBlock(b.GroundProps);
                }
                b.CrownGo.SetActive(false);
                b.RibbonGo.SetActive(false);
                return;
            }

            // Seamless handoff from CastPool: SummonPortal starts ALREADY materialized (no dip to 0 alpha!).
            float groundFadeIn = (b.Kind == BurstKind.SummonPortal && b.SeamlessFromCast) ? 1f : Mathf.Clamp01(p / 0.09f);
            float groundFadeOut = 1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((p - 0.56f) / 0.44f));
            float groundAlpha = groundFadeIn * groundFadeOut;

            b.GroundGo.SetActive(groundAlpha > 0.01f);
            if (b.GroundGo.activeSelf)
            {
                b.GroundProps.Clear();
                b.GroundProps.SetColor(IdPrimaryColor, MudObsidian);
                b.GroundProps.SetColor(IdAccentColor, accent);
                b.GroundProps.SetFloat(IdMode, 0f);
                b.GroundProps.SetFloat(IdProgress, b.Kind == BurstKind.SummonPortal ? p : 0f);
                b.GroundProps.SetFloat(IdAlpha, groundAlpha * (b.Kind == BurstKind.SummonPortal ? 0.98f : 0.92f));
                b.GroundProps.SetFloat(IdSeed, b.Seed);
                b.GroundRenderer.SetPropertyBlock(b.GroundProps);
            }

            // Heaven's Feel 2-pass ordered 3D liquid-shadow eruption crown on R SummonPortal:
            // smooth graceful swell (no 1-frame flash pop), framing the Corrupted Hero cleanly without clipping legs.
            if (b.Kind == BurstKind.SummonPortal && b.Elapsed < SummonCrownDuration)
            {
                float cp = Mathf.Clamp01(b.Elapsed / SummonCrownDuration);
                float easeOut = 1f - Mathf.Pow(1f - cp, 2.3f);
                float radiusM = b.RadiusSim * WorldScale.MetersPerUnit;
                float baseR = Mathf.Lerp(radiusM * 0.44f, radiusM * 0.88f, easeOut);
                float flareM = Mathf.Lerp(0.36f, 1.05f, easeOut);
                float heightEnv = cp < 0.22f
                    ? Mathf.Lerp(0.28f, 1.0f, ViewRuntimeUtils.SmoothStep01(cp / 0.22f))
                    : Mathf.Cos(((cp - 0.22f) / 0.78f) * Mathf.PI * 0.5f);
                float heightM = 1.80f * Mathf.Clamp01(heightEnv);
                float crownAlpha = ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01(cp / 0.14f))
                    * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((cp - 0.48f) / 0.52f)));
                if (crownAlpha > 0.01f && heightM > 0.05f)
                {
                    UpdateCrownMesh(
                        b.CrownMesh, b.CrownVerts, b.CrownColors, SummonCrownSegs,
                        b.Nav, b.CenterWorld, baseR, flareM, heightM, b.Seed + 3.1f);
                    b.CrownGo.SetActive(true);
                    b.CrownProps.Clear();
                    b.CrownProps.SetColor(IdPrimaryColor, RibbonObsidian);
                    b.CrownProps.SetColor(IdAccentColor, accent);
                    b.CrownProps.SetFloat(IdProgress, cp);
                    b.CrownProps.SetFloat(IdAlpha, crownAlpha * 0.96f);
                    b.CrownProps.SetFloat(IdSeed, b.Seed + 1.9f);
                    b.CrownRenderer.SetPropertyBlock(b.CrownProps);
                }
                else
                {
                    b.CrownGo.SetActive(false);
                }
            }
            else
            {
                b.CrownGo.SetActive(false);
            }

            // Sleek spiraling liquid-ink shadow ribbons framing the burst (never stabbing through center).
            float ribbonDur = b.Kind == BurstKind.SummonPortal ? SummonRibbonDuration : b.Duration * 0.88f;
            if (b.Elapsed >= ribbonDur)
            {
                b.RibbonGo.SetActive(false);
                return;
            }

            b.RibbonGo.SetActive(true);
            float rpAll = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.05f, ribbonDur));
            int ribbonCount = b.Kind == BurstKind.GrailDevour ? DevourRibbonCount : PortalRibbonCount;
            const int segs = 8;
            int vertsPerRibbon = (segs + 1) * 2;
            float maxR = b.RadiusSim * WorldScale.MetersPerUnit * 0.90f;

            for (int r = 0; r < MaxBurstRibbons; r++)
            {
                bool enabled = r < ribbonCount;
                float baseAng = (r / (float)Mathf.Max(1, ribbonCount)) * Mathf.PI * 2f + b.Seed * 0.4f;
                float phaseOffset = (r * 0.07f) % 0.16f;
                float rp = Mathf.Clamp01((rpAll - phaseOffset) / (1f - phaseOffset));
                float rAlpha = enabled
                    ? ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01(rp / 0.15f))
                      * (1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((rp - 0.52f) / 0.48f)))
                    : 0f;

                float radiusBase;
                float heightMax;
                float spiralTwist;
                bool inward = b.Kind == BurstKind.GrailDevour;
                if (inward)
                {
                    radiusBase = Mathf.Lerp(maxR * 0.96f, 0.24f, Mathf.Pow(rp, 0.85f));
                    heightMax = Mathf.Lerp(0.42f, 2.45f, Mathf.Pow(rp, 0.72f));
                    spiralTwist = 2.8f;
                }
                else if (b.Kind == BurstKind.SummonPortal)
                {
                    float ease = 1f - Mathf.Pow(1f - rp, 2.2f);
                    radiusBase = Mathf.Lerp(maxR * 0.60f, maxR * 0.96f, ease);
                    heightMax = Mathf.Lerp(0.40f, 2.35f, Mathf.Sin(rp * Mathf.PI * 0.72f));
                    spiralTwist = 1.55f * ((r & 1) == 0 ? 1f : -1f);
                }
                else
                {
                    radiusBase = Mathf.Lerp(0.45f, maxR * 1.08f, Mathf.Pow(rp, 0.55f));
                    heightMax = Mathf.Lerp(1.50f, 0.20f, rp);
                    spiralTwist = 1.15f;
                }

                float halfWidth = b.Kind == BurstKind.SummonPortal ? 0.14f : 0.125f;
                for (int s = 0; s <= segs; s++)
                {
                    float v = s / (float)segs;
                    float ang = baseAng + v * spiralTwist + rp * 1.25f;
                    float rad = radiusBase * Mathf.Lerp(1.0f, inward ? 0.22f : 0.78f, v);
                    float sway = Mathf.Sin(v * 4.2f + rp * 4.2f + r) * 0.10f * v;
                    float y = 0.06f + v * heightMax;
                    var center = new Vector3(Mathf.Cos(ang) * (rad + sway), y, Mathf.Sin(ang) * (rad + sway));
                    var tangent = new Vector3(-Mathf.Sin(ang), 0.44f, Mathf.Cos(ang)).normalized;
                    var radialOut = new Vector3(Mathf.Cos(ang), 0.14f, Mathf.Sin(ang)).normalized;
                    var side = Vector3.Cross(tangent, radialOut).normalized * (halfWidth * Mathf.Lerp(1.0f, 0.18f, v));

                    int vi = r * vertsPerRibbon + s * 2;
                    b.RibbonVerts[vi] = center - side;
                    b.RibbonVerts[vi + 1] = center + side;
                    var col = new Color(1f, 1f, 1f, rAlpha);
                    b.RibbonColors[vi] = col;
                    b.RibbonColors[vi + 1] = col;
                }
            }

            b.RibbonMesh.vertices = b.RibbonVerts;
            b.RibbonMesh.colors = b.RibbonColors;
            b.RibbonMesh.RecalculateBounds();

            b.RibbonProps.Clear();
            b.RibbonProps.SetColor(IdPrimaryColor, RibbonObsidian);
            b.RibbonProps.SetColor(IdAccentColor, accent);
            b.RibbonProps.SetFloat(IdMode, 1f);
            b.RibbonProps.SetFloat(IdProgress, rpAll);
            b.RibbonProps.SetFloat(IdAlpha, 0.95f);
            b.RibbonProps.SetFloat(IdSeed, b.Seed);
            b.RibbonRenderer.SetPropertyBlock(b.RibbonProps);
        }

        static void UpdatePersistentWisps(
            AuraSlot aura, int activeCount, Vector3 camRight, Vector3 camUp,
            Color accent, float alpha, float constantSeed, float sizeScale)
        {
            for (int w = 0; w < PersistentWispCount; w++)
            {
                bool enabled = w < activeCount;
                float cycle = (aura.Phase * 0.52f + w / (float)Mathf.Max(1, activeCount)) % 1f;
                float fade = enabled ? Mathf.Sin(cycle * Mathf.PI) : 0f;
                float ang = w * 2.39996f + aura.Phase * 0.75f + constantSeed * 0.3f;
                float rad = Mathf.Lerp(0.58f, 0.86f, cycle) * sizeScale;
                float y = 0.14f + cycle * 1.95f * sizeScale;
                float size = Mathf.Lerp(0.16f, 0.26f, fade) * ((w & 1) == 0 ? 1.0f : 0.78f) * sizeScale;
                var center = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                var rx = camRight * size;
                var uy = camUp * (size * 1.65f);

                int vi = w * 4;
                aura.WispVerts[vi + 0] = center - rx - uy;
                aura.WispVerts[vi + 1] = center + rx - uy;
                aura.WispVerts[vi + 2] = center + rx + uy;
                aura.WispVerts[vi + 3] = center - rx + uy;
                var col = new Color(1f, 1f, 1f, fade * 0.92f);
                aura.WispColors[vi + 0] = col;
                aura.WispColors[vi + 1] = col;
                aura.WispColors[vi + 2] = col;
                aura.WispColors[vi + 3] = col;
            }

            aura.WispMesh.vertices = aura.WispVerts;
            aura.WispMesh.colors = aura.WispColors;
            aura.WispMesh.RecalculateBounds();

            aura.WispProps.Clear();
            aura.WispProps.SetColor(IdPrimaryColor, RibbonObsidian);
            aura.WispProps.SetColor(IdAccentColor, accent);
            aura.WispProps.SetFloat(IdMode, 2f);
            aura.WispProps.SetFloat(IdProgress, 0.85f);
            aura.WispProps.SetFloat(IdAlpha, alpha * 0.92f);
            // Constant per-unit seed (NEVER phase-varying!) eliminates high-frequency spark strobing.
            aura.WispProps.SetFloat(IdSeed, constantSeed);
            aura.WispRenderer.SetPropertyBlock(aura.WispProps);
        }

        static BurstSlot CreateBurstSlot()
        {
            var groundGo = CreateVfxMeshObject("DarkSakuraCorruptGround", burstGroundMat, out var groundMesh, out var gMr);
            var crownGo = CreateCrownObject("DarkSakuraCorruptCrown", crownMat, SummonCrownSegs, out var crownMesh, out var cMr, out var crownVerts, out var crownCols);

            const int segs = 8;
            int vertsPerRibbon = (segs + 1) * 2;
            int totalVerts = MaxBurstRibbons * vertsPerRibbon;
            var verts = new Vector3[totalVerts];
            var uvs = new Vector2[totalVerts];
            var colors = new Color[totalVerts];
            var tris = new int[MaxBurstRibbons * segs * 6];
            int ti = 0;
            for (int r = 0; r < MaxBurstRibbons; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    int vi = r * vertsPerRibbon + s * 2;
                    float v = s / (float)segs;
                    uvs[vi] = new Vector2(0f, v);
                    uvs[vi + 1] = new Vector2(1f, v);
                    if (s < segs)
                    {
                        tris[ti++] = vi;
                        tris[ti++] = vi + 1;
                        tris[ti++] = vi + 2;
                        tris[ti++] = vi + 1;
                        tris[ti++] = vi + 3;
                        tris[ti++] = vi + 2;
                    }
                }
            }

            var ribbonGo = CreateVfxMeshObject("DarkSakuraCorruptRibbons", aerialVfxMat, out var ribbonMesh, out var rMr);
            ribbonMesh.MarkDynamic();
            ribbonMesh.vertices = verts;
            ribbonMesh.uv = uvs;
            ribbonMesh.colors = colors;
            ribbonMesh.triangles = tris;

            return new BurstSlot
            {
                GroundGo = groundGo,
                GroundRenderer = gMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
                CrownGo = crownGo,
                CrownRenderer = cMr,
                CrownMesh = crownMesh,
                CrownProps = new MaterialPropertyBlock(),
                CrownVerts = crownVerts,
                CrownColors = crownCols,
                RibbonGo = ribbonGo,
                RibbonRenderer = rMr,
                RibbonMesh = ribbonMesh,
                RibbonProps = new MaterialPropertyBlock(),
                RibbonVerts = verts,
                RibbonColors = colors,
            };
        }

        static AuraSlot EnsureAuraSlot(int unitId)
        {
            if (unitAuras.TryGetValue(unitId, out var slot) && slot.GroundGo != null && slot.WispGo != null)
                return slot;

            var groundGo = CreateVfxMeshObject($"DarkSakuraCorruptAura_{unitId}", auraGroundMat, out var groundMesh, out var gMr);

            int vCount = PersistentWispCount * 4;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var colors = new Color[vCount];
            var tris = new int[PersistentWispCount * 6];
            for (int w = 0; w < PersistentWispCount; w++)
            {
                int vi = w * 4;
                int ti = w * 6;
                uvs[vi + 0] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(1f, 1f);
                uvs[vi + 3] = new Vector2(0f, 1f);
                tris[ti + 0] = vi + 0;
                tris[ti + 1] = vi + 2;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 0;
                tris[ti + 4] = vi + 3;
                tris[ti + 5] = vi + 2;
            }

            var wispGo = CreateVfxMeshObject($"DarkSakuraCorruptWisps_{unitId}", aerialVfxMat, out var wispMesh, out var wMr);
            wispMesh.MarkDynamic();
            wispMesh.vertices = verts;
            wispMesh.uv = uvs;
            wispMesh.colors = colors;
            wispMesh.triangles = tris;

            slot = new AuraSlot
            {
                GroundGo = groundGo,
                GroundRenderer = gMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
                WispGo = wispGo,
                WispRenderer = wMr,
                WispMesh = wispMesh,
                WispProps = new MaterialPropertyBlock(),
                WispVerts = verts,
                WispColors = colors,
            };
            unitAuras[unitId] = slot;
            return slot;
        }

        internal static GameObject CreateVfxMeshObject(string name, Material mat, out Mesh mesh, out MeshRenderer mr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            var mf = go.AddComponent<MeshFilter>();
            mr = go.AddComponent<MeshRenderer>();
            mesh = new Mesh { name = name + "Mesh", hideFlags = HideFlags.HideAndDontSave };
            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        internal static GameObject CreateCrownObject(
            string name, Material mat, int segs,
            out Mesh mesh, out MeshRenderer mr, out Vector3[] verts, out Color[] colors)
        {
            var go = CreateVfxMeshObject(name, mat, out mesh, out mr);
            mesh.MarkDynamic();

            int cols = segs + 1;
            int rows = CrownHeightRings + 1;
            int vertCount = cols * rows;
            verts = new Vector3[vertCount];
            colors = new Color[vertCount];
            var uvs = new Vector2[vertCount];
            for (int r = 0; r < rows; r++)
            {
                float vf = r / (float)CrownHeightRings;
                for (int a = 0; a < cols; a++)
                {
                    float af = a / (float)segs;
                    uvs[r * cols + a] = new Vector2(af, vf);
                }
            }

            // Outward-facing winding (clockwise from outside in Unity LH coords -> Cull Back shows front, Cull Front shows interior back).
            var tris = new int[segs * CrownHeightRings * 6];
            int ti = 0;
            for (int r = 0; r < CrownHeightRings; r++)
            {
                int row0 = r * cols;
                int row1 = (r + 1) * cols;
                for (int a = 0; a < segs; a++)
                {
                    int v00 = row0 + a;
                    int v01 = row0 + a + 1;
                    int v10 = row1 + a;
                    int v11 = row1 + a + 1;
                    tris[ti++] = v00;
                    tris[ti++] = v01;
                    tris[ti++] = v11;
                    tris[ti++] = v00;
                    tris[ti++] = v11;
                    tris[ti++] = v10;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            return go;
        }

        internal static void UpdateCrownMesh(
            Mesh mesh, Vector3[] verts, Color[] colors, int segs, MapNavGrid nav,
            Vector3 centerWorld, float baseRadiusM, float topFlareM, float heightM, float seed)
        {
            int cols = segs + 1;
            int rows = CrownHeightRings + 1;
            float centerY = centerWorld.y;

            for (int a = 0; a < cols; a++)
            {
                float af = a / (float)segs;
                float ang = af * Mathf.PI * 2f;
                float cosA = Mathf.Cos(ang);
                float sinA = Mathf.Sin(ang);
                float radWobble = 1f + 0.055f * Mathf.Sin(ang * 5f + seed) + 0.035f * Mathf.Cos(ang * 11f - seed * 1.4f);

                float footX = centerWorld.x + cosA * baseRadiusM * radWobble;
                float footZ = centerWorld.z + sinA * baseRadiusM * radWobble;
                float footGy = SampleGroundY(nav, footX, footZ);
                float heightDelta = Mathf.Abs(footGy - centerY);
                bool validGround = heightDelta <= 0.90f;
                float colAlpha = validGround ? 1f : 1f - ViewRuntimeUtils.SmoothRange01(0.90f, 1.45f, heightDelta);
                float clampedGy = Mathf.Clamp(footGy, centerY - 0.50f, centerY + 0.70f);

                for (int r = 0; r < rows; r++)
                {
                    float vf = r / (float)CrownHeightRings;
                    float curR = (baseRadiusM + topFlareM * Mathf.Pow(vf, 1.45f)) * radWobble;
                    float wx = centerWorld.x + cosA * curR;
                    float wz = centerWorld.z + sinA * curR;
                    float wy = clampedGy + 0.04f + heightM * vf;

                    int idx = r * cols + a;
                    verts[idx] = new Vector3(wx, wy, wz);
                    colors[idx] = new Color(1f, 1f, 1f, colAlpha);
                }
            }

            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.RecalculateBounds();
        }

        internal static float SampleGroundY(MapNavGrid nav, float worldX, float worldZ)
        {
            if (nav != null && nav.IsLoaded)
                return nav.GroundHeight(worldX / WorldScale.MetersPerUnit, worldZ / WorldScale.MetersPerUnit) * WorldScale.MetersPerUnit;
            return WorldScale.GroundY(worldX, worldZ);
        }

        static Vector3[] discVerts;
        static Vector2[] discUvs;
        static Color[] discColors;
        static float[] discHeights;
        static int[] discTris;

        internal static void RebuildTerrainDiscMesh(
            Mesh groundMesh, MapNavGrid nav, Num.Vector2 centerSim, float radiusSim,
            int segs = 48, int rings = 10, float groundLift = 0.068f)
        {
            float cx = centerSim.X * WorldScale.MetersPerUnit;
            float cz = centerSim.Y * WorldScale.MetersPerUnit;
            float centerY = SampleGroundY(nav, cx, cz);
            float radiusM = radiusSim * WorldScale.MetersPerUnit;
            float stepRad = Mathf.PI * 2f / segs;

            int cols = segs + 1;
            int rows = rings + 1;
            int vertCount = cols * rows;
            int triCount = segs * rings * 6;
            if (discVerts == null || discVerts.Length < vertCount)
            {
                discVerts = new Vector3[vertCount];
                discUvs = new Vector2[vertCount];
                discColors = new Color[vertCount];
                discHeights = new float[vertCount];
            }
            bool sameTopology = groundMesh.vertexCount == vertCount && groundMesh.GetIndexCount(0) == (uint)triCount;
            var verts = discVerts;
            var uvs = discUvs;
            var colsArr = discColors;
            var heights = discHeights;
            bool hasNav = nav != null && nav.IsLoaded;

            for (int r = 0; r < rows; r++)
            {
                float rf = r / (float)rings;
                float radM = radiusM * rf;
                for (int a = 0; a < cols; a++)
                {
                    float af = a / (float)segs;
                    float ang = a == segs ? Mathf.PI * 2f : a * stepRad;
                    float wx = cx + Mathf.Cos(ang) * radM;
                    float wz = cz + Mathf.Sin(ang) * radM;
                    float wy = SampleGroundY(nav, wx, wz);
                    int idx = r * cols + a;
                    heights[idx] = wy;
                    verts[idx] = new Vector3(wx, wy + groundLift, wz);
                    if (!sameTopology) uvs[idx] = new Vector2(rf, af);
                    colsArr[idx] = Color.white;
                }
            }

            float dr = Mathf.Max(0.05f, radiusM / rings);
            float invM = 1f / WorldScale.MetersPerUnit;
            for (int r = 0; r < rows; r++)
            {
                float rf = r / (float)rings;
                float radM = radiusM * rf;
                float tanStep = Mathf.Max(0.05f, radM * stepRad);
                for (int a = 0; a < cols; a++)
                {
                    int idx = r * cols + a;
                    float h = heights[idx];
                    float wx = verts[idx].x;
                    float wz = verts[idx].z;

                    int aPrev = a == 0 ? segs - 1 : a - 1;
                    int aNext = a == segs ? 1 : a + 1;
                    float tanSlope = radM > 0.01f
                        ? Mathf.Max(Mathf.Abs(h - heights[r * cols + aPrev]), Mathf.Abs(h - heights[r * cols + aNext])) / tanStep
                        : 0f;

                    float radSlope = 0f;
                    if (r > 0) radSlope = Mathf.Max(radSlope, Mathf.Abs(h - heights[(r - 1) * cols + a]) / dr);
                    if (r < rows - 1) radSlope = Mathf.Max(radSlope, Mathf.Abs(h - heights[(r + 1) * cols + a]) / dr);
                    float slope = Mathf.Max(tanSlope, radSlope);

                    // Probe walkable ground at both 0.30 m and 0.65 m (spanning a full nav HeightCell) to catch concrete curb stones
                    // whose 3D mesh rises sharply above the smoothed road-sidewalk heightmap transition.
                    float hiWalkable = h;
                    ProbeWalkableMax(nav, hasNav, wx, wz, 0.30f, h, ref hiWalkable);
                    ProbeWalkableMax(nav, hasNav, wx, wz, 0.65f, h, ref hiWalkable);
                    float localStep = hiWalkable - h;

                    bool walkable = !hasNav || nav.IsWalkablePoint(wx * invM, wz * invM);
                    float heightDelta = Mathf.Abs(h - centerY);

                    if (walkable && (localStep > 0.02f || slope > 0.06f))
                    {
                        float lift = Mathf.Min(0.28f, Mathf.Max(localStep + 0.045f, slope * 0.24f));
                        verts[idx].y = h + groundLift + lift;
                    }

                    // Smoothly mask out non-walkable walls, fences, and building roofs so detached chunks never appear.
                    float alpha = 1f;
                    if (!walkable)
                    {
                        float slopeFade = 1f - ViewRuntimeUtils.SmoothRange01(0.32f, 1.05f, slope);
                        float elevationFade = 1f - ViewRuntimeUtils.SmoothRange01(0.45f, 0.95f, heightDelta);
                        bool nearWalkable = hasNav && (
                            nav.IsWalkablePoint((wx + 0.38f) * invM, wz * invM)
                            || nav.IsWalkablePoint((wx - 0.38f) * invM, wz * invM)
                            || nav.IsWalkablePoint(wx * invM, (wz + 0.38f) * invM)
                            || nav.IsWalkablePoint(wx * invM, (wz - 0.38f) * invM));
                        alpha = nearWalkable ? slopeFade * elevationFade : slopeFade * elevationFade * 0.15f;
                        if (heightDelta > 0.65f)
                        {
                            verts[idx].y = Mathf.Clamp(h, centerY - 0.35f, centerY + 0.45f) + groundLift;
                            alpha = 0f;
                        }
                        else if (localStep > 0.02f && nearWalkable)
                        {
                            verts[idx].y = h + groundLift + Mathf.Min(0.26f, localStep + 0.045f);
                        }
                    }
                    else if (heightDelta > 1.20f)
                    {
                        alpha = 1f - ViewRuntimeUtils.SmoothRange01(1.20f, 1.85f, heightDelta);
                    }

                    colsArr[idx] = new Color(1f, 1f, 1f, alpha);
                }
            }

            if (sameTopology)
            {
                groundMesh.SetVertices(verts, 0, vertCount);
                groundMesh.SetColors(colsArr, 0, vertCount);
                groundMesh.RecalculateNormals();
                groundMesh.RecalculateBounds();
                return;
            }

            if (discTris == null || discTris.Length < triCount)
                discTris = new int[triCount];
            var tris = discTris;
            int k = 0;
            for (int r = 0; r < rings; r++)
            {
                int row0 = r * cols;
                int row1 = (r + 1) * cols;
                for (int a = 0; a < segs; a++)
                {
                    int v00 = row0 + a;
                    int v01 = row0 + a + 1;
                    int v10 = row1 + a;
                    int v11 = row1 + a + 1;
                    tris[k++] = v00;
                    tris[k++] = v10;
                    tris[k++] = v11;
                    tris[k++] = v00;
                    tris[k++] = v11;
                    tris[k++] = v01;
                }
            }

            groundMesh.Clear();
            groundMesh.SetVertices(verts, 0, vertCount);
            groundMesh.SetUVs(0, uvs, 0, vertCount);
            groundMesh.SetColors(colsArr, 0, vertCount);
            groundMesh.SetTriangles(tris, 0, triCount, 0);
            groundMesh.RecalculateNormals();
            groundMesh.RecalculateBounds();
        }

        static void ProbeWalkableMax(MapNavGrid nav, bool hasNav, float wx, float wz, float probe, float baseH, ref float hi)
        {
            float invM = 1f / WorldScale.MetersPerUnit;
            TryProbe(nav, hasNav, wx + probe, wz, invM, baseH, ref hi);
            TryProbe(nav, hasNav, wx - probe, wz, invM, baseH, ref hi);
            TryProbe(nav, hasNav, wx, wz + probe, invM, baseH, ref hi);
            TryProbe(nav, hasNav, wx, wz - probe, invM, baseH, ref hi);
        }

        static void TryProbe(MapNavGrid nav, bool hasNav, float px, float pz, float invM, float baseH, ref float hi)
        {
            if (hasNav && !nav.IsWalkablePoint(px * invM, pz * invM)) return;
            float ph = SampleGroundY(nav, px, pz);
            if (ph > hi && ph - baseH <= 0.42f) hi = ph;
        }

        static void SetBurstActive(BurstSlot b, bool active)
        {
            if (b == null) return;
            if (b.GroundGo != null && b.GroundGo.activeSelf != active) b.GroundGo.SetActive(active);
            if (b.CrownGo != null && b.CrownGo.activeSelf != active) b.CrownGo.SetActive(active);
            if (b.RibbonGo != null && b.RibbonGo.activeSelf != active) b.RibbonGo.SetActive(active);
        }

        static void HideAuraSlot(AuraSlot slot)
        {
            if (slot == null) return;
            if (slot.GroundGo != null && slot.GroundGo.activeSelf) slot.GroundGo.SetActive(false);
            if (slot.WispGo != null && slot.WispGo.activeSelf) slot.WispGo.SetActive(false);
        }

        internal static void HideAll()
        {
            for (int i = activeBursts.Count - 1; i >= 0; i--)
            {
                var b = activeBursts[i];
                SetBurstActive(b, false);
                burstPool.Push(b);
            }
            activeBursts.Clear();
            foreach (var kv in unitAuras) HideAuraSlot(kv.Value);
        }

        internal static void ResetTracking()
        {
            trackedWorld = null;
            trackedRound = -1;
        }

        internal static void Dispose()
        {
            for (int i = 0; i < activeBursts.Count; i++) DestroyBurst(activeBursts[i]);
            activeBursts.Clear();
            while (burstPool.Count > 0) DestroyBurst(burstPool.Pop());

            foreach (var kv in unitAuras)
            {
                var a = kv.Value;
                if (a.GroundGo != null) ViewRuntimeUtils.DestroySafe(a.GroundGo);
                if (a.GroundMesh != null) ViewRuntimeUtils.DestroySafe(a.GroundMesh);
                if (a.WispGo != null) ViewRuntimeUtils.DestroySafe(a.WispGo);
                if (a.WispMesh != null) ViewRuntimeUtils.DestroySafe(a.WispMesh);
            }
            unitAuras.Clear();

            ViewRuntimeUtils.DestroySafe(auraGroundMat); auraGroundMat = null;
            ViewRuntimeUtils.DestroySafe(burstGroundMat); burstGroundMat = null;
            ViewRuntimeUtils.DestroySafe(crownMat); crownMat = null;
            ViewRuntimeUtils.DestroySafe(aerialVfxMat); aerialVfxMat = null;
            ResetTracking();
        }

        static void DestroyBurst(BurstSlot b)
        {
            if (b == null) return;
            if (b.GroundGo != null) ViewRuntimeUtils.DestroySafe(b.GroundGo);
            if (b.GroundMesh != null) ViewRuntimeUtils.DestroySafe(b.GroundMesh);
            if (b.CrownGo != null) ViewRuntimeUtils.DestroySafe(b.CrownGo);
            if (b.CrownMesh != null) ViewRuntimeUtils.DestroySafe(b.CrownMesh);
            if (b.RibbonGo != null) ViewRuntimeUtils.DestroySafe(b.RibbonGo);
            if (b.RibbonMesh != null) ViewRuntimeUtils.DestroySafe(b.RibbonMesh);
        }
    }
}
