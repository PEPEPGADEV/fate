using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Renders active and telegraphing <see cref="RinBoundedField"/> crystal cages by reusing
    /// <see cref="BaseZoneView"/>'s terrain-draped arcane ground perimeter (<c>Fbt/BaseZoneGround</c>)
    /// and hexagonal Bounded Field barrier wall (<c>Fbt/BaseZoneBarrier</c>) with Rin's ruby-gold jewel palette.
    /// </summary>
    internal static class RinBoundedFieldView
    {
        const float WallHeightM = 3.10f;
        const float EnterDuration = 0.16f;
        const float DissolveDuration = 0.36f;
        const float DeployPulseDuration = 0.50f;
        const float ImpactRippleDuration = 0.48f;
        const float UrgencyWindowSeconds = 1.0f;
        const float GeomEps = 1e-2f;

        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdShopActive = Shader.PropertyToID("_ShopActive");
        static readonly int IdLockWeight = Shader.PropertyToID("_LockWeight");
        static readonly int IdUnlockPulse = Shader.PropertyToID("_UnlockPulse");
        static readonly int IdHeroPosWS = Shader.PropertyToID("_HeroPosWS");

        static readonly int IdBarrierColor = Shader.PropertyToID("_BarrierColor");
        static readonly int IdTrimColor = Shader.PropertyToID("_TrimColor");
        static readonly int IdImpactColor = Shader.PropertyToID("_ImpactColor");
        static readonly int IdVisibility = Shader.PropertyToID("_Visibility");
        static readonly int IdDissolve = Shader.PropertyToID("_Dissolve");
        static readonly int IdUrgency = Shader.PropertyToID("_Urgency");
        static readonly int IdRadiusMeters = Shader.PropertyToID("_RadiusMeters");
        static readonly int IdBreachMask = Shader.PropertyToID("_BreachMask");

        // Friendly Rin Bounded Field: Sapphire-Cyan Jewel & Gold trim (clearly distinct from enemy crimson; upgraded shifts to luminous Aquamarine & Diamond-Gold).
        static readonly Color AllyGroundPri = new Color(0.18f, 0.76f, 0.98f, 0.96f);
        static readonly Color AllyGroundAcc = new Color(0.32f, 0.94f, 0.76f, 0.94f);
        static readonly Color AllyBarrierBase = new Color(0.16f, 0.70f, 1.00f, 1.00f);
        static readonly Color AllyBarrierUp = new Color(0.24f, 0.90f, 0.92f, 1.00f);
        static readonly Color AllyTrimBase = new Color(1.00f, 0.86f, 0.40f, 1.00f);
        static readonly Color AllyTrimUp = new Color(0.84f, 0.98f, 1.00f, 1.00f);
        static readonly Color AllyImpact = new Color(0.56f, 0.95f, 1.00f, 1.00f);

        // Enemy Rin Bounded Field: Deep Blood-Crimson & Scarlet-Amber warning trim.
        static readonly Color EnemyGroundPri = new Color(0.98f, 0.14f, 0.18f, 0.96f);
        static readonly Color EnemyGroundAcc = new Color(1.00f, 0.46f, 0.16f, 0.94f);
        static readonly Color EnemyBarrierBase = new Color(0.98f, 0.12f, 0.16f, 1.00f);
        static readonly Color EnemyBarrierUp = new Color(1.00f, 0.08f, 0.28f, 1.00f);
        static readonly Color EnemyTrim = new Color(1.00f, 0.50f, 0.22f, 1.00f);
        static readonly Color EnemyImpact = new Color(1.00f, 0.72f, 0.30f, 1.00f);

        sealed class FieldSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;

            public GameObject WallGo;
            public MeshRenderer WallRenderer;
            public Mesh WallMesh;
            public MaterialPropertyBlock WallProps;

            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastCenterX;
            public float LastCenterY;
            public float LastRadiusSim;

            public bool WasActive;
            public bool LastFriendly;
            public bool LastUpgraded;
            public ushort LastBreachedSectors;
            public float EnterT = 1f;
            public float DissolveT = -1f;
            public float DeployPulseT = -1f;
            public Vector3 ImpactPosWs;
            public float ImpactRemaining;
            public bool SeenThisFrame;
        }

        static readonly Dictionary<int, FieldSlot> slots = new Dictionary<int, FieldSlot>(4);
        static readonly List<int> staleIds = new List<int>(4);
        static Simulation trackedWorld;
        static int trackedRound = -1;
        static bool reloadHooked;

        internal static void NotifyImpact(int masterUnitId, Vector3 worldPos)
        {
            if (slots.TryGetValue(masterUnitId, out var slot))
            {
                slot.ImpactPosWs = worldPos;
                slot.ImpactRemaining = ImpactRippleDuration;
            }
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool inMatchWorld, float frameDt)
        {
            if (!inMatchWorld || world == null || views == null)
            {
                HideAll();
                ResetTracking();
                return;
            }

            if (!BaseZoneView.TryGetSharedMaterials(out var groundMat, out var barrierMat))
            {
                HideAll();
                return;
            }

#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif

            int roundNum = world.Rounds.Enabled ? world.Rounds.RoundNumber : 0;
            if (!ReferenceEquals(trackedWorld, world) || trackedRound != roundNum)
            {
                trackedWorld = world;
                trackedRound = roundNum;
                HideAll();
                foreach (var kv in slots)
                {
                    kv.Value.WasActive = false;
                    kv.Value.DissolveT = -1f;
                    kv.Value.DeployPulseT = -1f;
                    kv.Value.ImpactRemaining = 0f;
                    kv.Value.LastBreachedSectors = 0;
                }
            }

            float dt = world.IsSimulationPaused ? 0f : Mathf.Clamp(frameDt, 0f, 0.1f);
            int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);

            foreach (var kv in slots) kv.Value.SeenThisFrame = false;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master || u.Loadout != Loadouts.Rin) continue;
                var field = RinBoundedField.Of(u);
                if (field == null) continue;

                bool castingTelegraph = u.MasterState == MasterState.Active && u.Casting == field && u.CastRemaining > 0f;
                bool active = field.FieldActive && field.FieldRemaining > 0f;
                bool hasDissolve = slots.TryGetValue(u.Id, out var existing) && existing.DissolveT >= 0f && existing.DissolveT < 1f;

                if (!active && !castingTelegraph && !hasDissolve)
                {
                    if (existing != null)
                    {
                        if (existing.WasActive)
                        {
                            existing.WasActive = false;
                            existing.DissolveT = 0f;
                            hasDissolve = true;
                        }
                        else
                        {
                            HideSlot(existing);
                            continue;
                        }
                    }
                    else
                    {
                        continue;
                    }
                }

                var slot = EnsureSlot(u.Id, groundMat, barrierMat);
                slot.SeenThisFrame = true;

                bool isFriendly = u.Team == ownTeam;
                if (active)
                {
                    if (!slot.WasActive)
                    {
                        slot.EnterT = 0f;
                        slot.DissolveT = -1f;
                        slot.DeployPulseT = 0f;
                    }
                    slot.WasActive = true;
                    slot.LastFriendly = isFriendly;
                    slot.LastUpgraded = field.FieldUpgraded;
                    slot.LastBreachedSectors = field.BreachedSectors;

                    if (slot.EnterT < 1f && dt > 0f)
                        slot.EnterT = Mathf.Min(1f, slot.EnterT + dt / EnterDuration);
                    if (slot.DeployPulseT >= 0f && dt > 0f)
                    {
                        slot.DeployPulseT += dt / DeployPulseDuration;
                        if (slot.DeployPulseT >= 1f) slot.DeployPulseT = -1f;
                    }
                }
                else if (slot.WasActive)
                {
                    slot.WasActive = false;
                    slot.DissolveT = 0f;
                }

                if (slot.DissolveT >= 0f && !active)
                {
                    if (dt > 0f) slot.DissolveT += dt / DissolveDuration;
                    if (slot.DissolveT >= 1f)
                    {
                        slot.DissolveT = -1f;
                        if (!castingTelegraph)
                        {
                            HideSlot(slot);
                            continue;
                        }
                    }
                }

                if (slot.ImpactRemaining > 0f && dt > 0f)
                    slot.ImpactRemaining = Mathf.Max(0f, slot.ImpactRemaining - dt);

                Num.Vector2 centerSim = active
                    ? field.FieldCenter
                    : (castingTelegraph ? field.AimCenter : new Num.Vector2(slot.LastCenterX, slot.LastCenterY));
                float radiusSim = field.FieldRadius;

                RebuildIfNeeded(slot, world.Nav, centerSim, radiusSim);

                bool upgraded = active ? field.FieldUpgraded : (castingTelegraph ? u.MasterUpgraded : slot.LastUpgraded);
                float radiusM = radiusSim * WorldScale.MetersPerUnit;
                Vector4 impactWs = slot.ImpactRemaining > 0f
                    ? new Vector4(slot.ImpactPosWs.x, slot.ImpactPosWs.y, slot.ImpactPosWs.z, 1f)
                    : Vector4.zero;

                // Ground arcane ring: visible during active field, cast telegraph, and fadeout.
                float groundAlphaScale = 1f;
                float lockWeight = 0.85f;
                float pulseVal = slot.DeployPulseT >= 0f ? Mathf.Clamp01(slot.DeployPulseT) : 0f;
                if (!active && castingTelegraph)
                {
                    float castTotal = Mathf.Max(0.05f, field.CastTimeFor(u));
                    float castProg = Mathf.Clamp01(1f - u.CastRemaining / castTotal);
                    groundAlphaScale = 0.45f + 0.45f * castProg;
                    lockWeight = castProg;
                    pulseVal = castProg;
                }
                else if (!active && slot.DissolveT >= 0f)
                {
                    groundAlphaScale = Mathf.Clamp01(1f - slot.DissolveT);
                }

                Color gPri = isFriendly ? AllyGroundPri : EnemyGroundPri;
                Color gAcc = isFriendly ? AllyGroundAcc : EnemyGroundAcc;
                gPri.a *= groundAlphaScale;
                gAcc.a *= groundAlphaScale;

                float breachMask = active
                    ? field.BreachedSectors
                    : (castingTelegraph ? 0f : slot.LastBreachedSectors);

                slot.GroundProps.Clear();
                slot.GroundProps.SetColor(IdPrimaryColor, gPri);
                slot.GroundProps.SetColor(IdAccentColor, gAcc);
                slot.GroundProps.SetFloat(IdShopActive, upgraded ? 1f : 0.7f);
                slot.GroundProps.SetFloat(IdLockWeight, lockWeight);
                slot.GroundProps.SetFloat(IdUnlockPulse, pulseVal);
                slot.GroundProps.SetVector(IdHeroPosWS, impactWs);
                slot.GroundProps.SetFloat(IdBreachMask, breachMask);
                slot.GroundRenderer.SetPropertyBlock(slot.GroundProps);
                if (!slot.GroundGo.activeSelf) slot.GroundGo.SetActive(true);

                // Vertical hex crystal barrier wall: visible while active or shattering out.
                bool showWall = active || (slot.DissolveT >= 0f && slot.DissolveT < 1f);
                float wallVis = active
                    ? SmoothStep01(slot.EnterT)
                    : (slot.DissolveT >= 0f ? Mathf.Clamp01(1f - slot.DissolveT * 0.45f) : 0f);
                float wallDissolve = active ? 0f : Mathf.Clamp01(slot.DissolveT);
                float wallUrgency = active && field.FieldRemaining <= UrgencyWindowSeconds
                    ? Mathf.Clamp01(1f - field.FieldRemaining / UrgencyWindowSeconds)
                    : 0f;

                if (showWall && wallVis > 0.002f)
                {
                    Color bCol = isFriendly ? (upgraded ? AllyBarrierUp : AllyBarrierBase) : (upgraded ? EnemyBarrierUp : EnemyBarrierBase);
                    Color tCol = isFriendly ? (upgraded ? AllyTrimUp : AllyTrimBase) : EnemyTrim;
                    Color iCol = isFriendly ? AllyImpact : EnemyImpact;

                    slot.WallProps.Clear();
                    slot.WallProps.SetColor(IdBarrierColor, bCol);
                    slot.WallProps.SetColor(IdTrimColor, tCol);
                    slot.WallProps.SetColor(IdImpactColor, iCol);
                    slot.WallProps.SetFloat(IdVisibility, wallVis);
                    slot.WallProps.SetFloat(IdDissolve, wallDissolve);
                    slot.WallProps.SetFloat(IdUrgency, wallUrgency);
                    slot.WallProps.SetFloat(IdRadiusMeters, radiusM);
                    slot.WallProps.SetVector(IdHeroPosWS, impactWs);
                    slot.WallProps.SetFloat(IdBreachMask, breachMask);
                    slot.WallRenderer.SetPropertyBlock(slot.WallProps);
                    if (!slot.WallGo.activeSelf) slot.WallGo.SetActive(true);
                }
                else if (slot.WallGo.activeSelf)
                {
                    slot.WallGo.SetActive(false);
                }
            }

            staleIds.Clear();
            foreach (var kv in slots)
                if (!kv.Value.SeenThisFrame) staleIds.Add(kv.Key);
            for (int i = 0; i < staleIds.Count; i++)
            {
                var slot = slots[staleIds[i]];
                slot.WasActive = false;
                slot.DissolveT = -1f;
                HideSlot(slot);
            }
        }

        internal static void HideAll()
        {
            foreach (var kv in slots) HideSlot(kv.Value);
        }

        internal static void Dispose()
        {
            ResetTracking();
            foreach (var kv in slots)
            {
                var s = kv.Value;
                DestroyRuntime(s.GroundMesh);
                DestroyRuntime(s.GroundGo);
                DestroyRuntime(s.WallMesh);
                DestroyRuntime(s.WallGo);
            }
            slots.Clear();
        }

        static void ResetTracking()
        {
            trackedWorld = null;
            trackedRound = -1;
        }

        static void HideSlot(FieldSlot slot)
        {
            if (slot == null) return;
            if (slot.GroundGo != null && slot.GroundGo.activeSelf) slot.GroundGo.SetActive(false);
            if (slot.WallGo != null && slot.WallGo.activeSelf) slot.WallGo.SetActive(false);
        }

        static FieldSlot EnsureSlot(int masterUnitId, Material groundMat, Material barrierMat)
        {
            if (slots.TryGetValue(masterUnitId, out var existing) && existing.GroundGo != null && existing.WallGo != null)
                return existing;

            var groundGo = new GameObject($"RinFieldGround_{masterUnitId}") { hideFlags = HideFlags.HideAndDontSave };
            var groundMf = groundGo.AddComponent<MeshFilter>();
            var groundMr = BaseZoneView.ConfigureSharedRenderer(groundGo.AddComponent<MeshRenderer>(), groundMat);
            var groundMesh = new Mesh { name = $"RinFieldGroundMesh_{masterUnitId}", hideFlags = HideFlags.HideAndDontSave };
            groundMf.sharedMesh = groundMesh;

            var wallGo = new GameObject($"RinFieldBarrier_{masterUnitId}") { hideFlags = HideFlags.HideAndDontSave };
            var wallMf = wallGo.AddComponent<MeshFilter>();
            var wallMr = BaseZoneView.ConfigureSharedRenderer(wallGo.AddComponent<MeshRenderer>(), barrierMat);
            var wallMesh = new Mesh { name = $"RinFieldBarrierMesh_{masterUnitId}", hideFlags = HideFlags.HideAndDontSave };
            wallMf.sharedMesh = wallMesh;

            var slot = new FieldSlot
            {
                GroundGo = groundGo,
                GroundRenderer = groundMr,
                GroundMesh = groundMesh,
                GroundProps = new MaterialPropertyBlock(),
                WallGo = wallGo,
                WallRenderer = wallMr,
                WallMesh = wallMesh,
                WallProps = new MaterialPropertyBlock(),
            };
            slots[masterUnitId] = slot;
            return slot;
        }

        static void RebuildIfNeeded(FieldSlot slot, MapNavGrid nav, Num.Vector2 centerSim, float radiusSim)
        {
            if (slot.HasCachedGeom
                && slot.LastNav == nav
                && Mathf.Abs(centerSim.X - slot.LastCenterX) <= GeomEps
                && Mathf.Abs(centerSim.Y - slot.LastCenterY) <= GeomEps
                && Mathf.Abs(radiusSim - slot.LastRadiusSim) <= GeomEps)
            {
                return;
            }

            BaseZoneView.BuildBoundedFieldMeshes(nav, centerSim, radiusSim, WallHeightM, slot.GroundMesh, slot.WallMesh);
            slot.HasCachedGeom = true;
            slot.LastNav = nav;
            slot.LastCenterX = centerSim.X;
            slot.LastCenterY = centerSim.Y;
            slot.LastRadiusSim = radiusSim;
        }

        static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static void DestroyRuntime(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
