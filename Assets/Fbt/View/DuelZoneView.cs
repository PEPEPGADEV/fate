using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;
using Object = UnityEngine.Object;

namespace Fbt.View
{
    /// <summary>
    /// Renders the Round 8 Duel Sanctum overlays:
    /// - Glowing arcane Entry Seals &amp; Pig Merchant highlights in the Waiting Rooms during Selection;
    /// - 3D hexagonal Bounded Field start barrier walls (<c>Fbt/BaseZoneBarrier</c> + <c>Fbt/BaseZoneGround</c>,
    ///   reusing <see cref="BaseZoneView"/>'s shared mesh builder) around both Duelist spawn shrines during the
    ///   5 s pre-duel <see cref="DuelPhase.Intro"/> delay, shattering smoothly on fight start;
    /// - Subtle organic flicker on baked cavern brazier/crystal point lights and Pig Merchant bobbing.
    /// </summary>
    internal static class DuelZoneView
    {
        const int AngularSegments = 96;
        const int RadialRings = 5;
        const float GroundHoverM = 0.055f;
        const float IntroBarrierRadiusSim = 275f;
        const float IntroBarrierWallHeightM = 3.60f;
        const float BarrierEnterDuration = 0.24f;
        const float BarrierDissolveDuration = 0.55f;
        const float UrgencyWindowSeconds = 1.80f;

        static readonly float[] RadialFrac = { 0.0f, 0.25f, 0.50f, 0.72f, 0.88f, 1.0f };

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

        static readonly Color SealIdlePrimary = new Color(0.98f, 0.78f, 0.24f, 0.96f);
        static readonly Color SealIdleAccent = new Color(0.24f, 0.74f, 1.00f, 0.88f);
        static readonly Color SealClaimedPrimary = new Color(0.26f, 0.98f, 0.70f, 1.00f);
        static readonly Color SealClaimedAccent = new Color(1.00f, 0.86f, 0.30f, 1.00f);
        static readonly Color EnemySealPrimary = new Color(0.96f, 0.30f, 0.34f, 0.86f);
        static readonly Color EnemySealAccent = new Color(0.98f, 0.62f, 0.26f, 0.78f);
        static readonly Color MerchantPrimary = new Color(1.00f, 0.78f, 0.22f, 0.92f);
        static readonly Color MerchantAccent = new Color(0.98f, 0.36f, 0.20f, 0.84f);
        static readonly Color MirrorIdlePrimary = new Color(0.92f, 0.24f, 0.44f, 0.92f);
        static readonly Color MirrorIdleAccent = new Color(0.42f, 0.86f, 1.00f, 0.86f);
        static readonly Color MirrorActivePrimary = new Color(0.34f, 0.96f, 1.00f, 1.00f);
        static readonly Color MirrorActiveAccent = new Color(1.00f, 0.84f, 0.36f, 0.98f);
        static readonly Color ArenaFallbackPrimary = new Color(0.86f, 0.70f, 0.34f, 0.76f);
        static readonly Color ArenaFallbackAccent = new Color(0.32f, 0.64f, 0.92f, 0.65f);

        // Intro start barrier palette (matching normal Buy Phase Bounded Field walls).
        static readonly Color OwnBarrierColor = new Color(0.20f, 0.72f, 1.00f, 1.00f);
        static readonly Color OwnBarrierTrim = new Color(1.00f, 0.84f, 0.40f, 1.00f);
        static readonly Color OwnBarrierImpact = new Color(1.00f, 0.62f, 0.12f, 1.00f);
        static readonly Color EnemyBarrierColor = new Color(0.98f, 0.24f, 0.28f, 1.00f);
        static readonly Color EnemyBarrierTrim = new Color(1.00f, 0.64f, 0.38f, 1.00f);
        static readonly Color EnemyBarrierImpact = new Color(1.00f, 0.82f, 0.46f, 1.00f);

        sealed class RingSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public MaterialPropertyBlock Props;
            public bool HasGeom;
            public MapNavGrid LastNav;
            public float LastCx, LastCy, LastRx, LastRy;
        }

        sealed class BarrierSlot
        {
            public GameObject GroundGo;
            public MeshRenderer GroundRenderer;
            public Mesh GroundMesh;
            public MaterialPropertyBlock GroundProps;
            public GameObject WallGo;
            public MeshRenderer WallRenderer;
            public Mesh WallMesh;
            public MaterialPropertyBlock WallProps;
            public bool HasGeom;
            public MapNavGrid LastNav;
            public float LastCx, LastCy;
        }

        // 0 = Team 0 Entry Seal, 1 = Team 1 Entry Seal, 2 = SampleScene fallback arena boundary,
        // 3 = Team 0 Pig Merchant counter glow, 4 = Team 1 Pig Merchant counter glow,
        // 5 = Team 0 Void Mirror viewing ring, 6 = Team 1 Void Mirror viewing ring.
        static readonly RingSlot[] rings = new RingSlot[7];
        static readonly BarrierSlot[] introBarriers = new BarrierSlot[2];
        static readonly Transform[] cachedPigs = new Transform[2];
        static readonly Vector3[] pigBasePos = new Vector3[2];
        static readonly Quaternion[] pigBaseRot = new Quaternion[2];
        static readonly List<(Light light, float baseIntensity, bool isCrystal, float phase)> cachedLights =
            new List<(Light, float, bool, float)>(16);
        static MapWorld cachedPigWorld;
        static Material groundMat;
        static bool ownsGroundMat;
        static int[] indices;
        static Vector2[] uv0;
        static bool reloadHooked;

        static bool wasInIntro;
        static float barrierEnterT = 1f;
        static float barrierDissolveT = -1f;

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
        {
            if (!active || world == null || !world.Rounds.Enabled || !world.Rounds.Duel.IsActive)
            {
                HideAll();
                wasInIntro = false;
                barrierDissolveT = -1f;
                return;
            }
            if (MapWorld.Current != null
                && !string.IsNullOrEmpty(MapWorld.Current.ShownZone)
                && !string.Equals(MapWorld.Current.ShownZone, MapWorld.DuelZone, StringComparison.Ordinal))
            {
                HideAll();
                return;
            }
            if (!EnsureMaterial())
            {
                HideAll();
                return;
            }

            var duel = world.Rounds.Duel;
            int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            bool isSpectator = ownUnit == null;
            Vector4 heroPosWs = new Vector4(0f, -9999f, 0f, 0f);
            if (ownUnit != null && ownUnit.IsAlive)
            {
                var tr = views != null ? views.Drawn(ownUnit.Id, out _) : null;
                Vector3 wp = tr != null ? tr.position : WorldScale.ToWorld(ownUnit.Position);
                heroPosWs = new Vector4(wp.x, wp.y, wp.z, 1f);
            }

            for (int team = 0; team < 2; team++)
            {
                bool showTeamLobby = isSpectator || team == ownTeam;
                var voidAlly = showTeamLobby && duel.IsVoidMirrorActive ? world.FindTeamVoidMansionHero(team) : null;
                bool viewerNearMirror = voidAlly != null && ownUnit != null && ownUnit.Team == team
                    && ownUnit.Id != voidAlly.Id && ownUnit.IsAlive && !world.IsInVoidTrial(ownUnit)
                    && DuelState.IsNearTeamVoidMirror(team, ownUnit.Position);
                DuelVoidMirrorView.UpdateTeamMirror(world, team, voidAlly, visible: voidAlly != null, viewerNearMirror: viewerNearMirror, dt: dt);
                if (voidAlly != null)
                {
                    var mirrorStand = MapNavGrid.DuelLobbyVoidMirrorStandCenter(team);
                    float mPulse = viewerNearMirror
                        ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.6f)
                        : 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 2.8f);
                    DrawRing(5 + team, world.Nav, mirrorStand, DuelState.VoidMirrorInteractRadius, DuelState.VoidMirrorInteractRadius, 0.55f, 0.14f,
                        viewerNearMirror ? MirrorActivePrimary : MirrorIdlePrimary,
                        viewerNearMirror ? MirrorActiveAccent : MirrorIdleAccent,
                        viewerNearMirror ? 1.0f : 0.72f,
                        viewerNearMirror ? 0.35f : 0.15f,
                        mPulse, heroPosWs);
                }
                else
                {
                    HideSlot(5 + team);
                }

                bool showSeal = duel.IsSelection && showTeamLobby;
                if (!showSeal)
                {
                    HideSlot(team);
                    HideSlot(3 + team);
                    continue;
                }

                bool isFriendly = isSpectator ? team == 0 : team == ownTeam;
                bool claimed = duel.CandidateOf(team) >= 0;
                var sealCenter = MapNavGrid.DuelLobbySealCenter(team);
                Color primary = !isFriendly ? EnemySealPrimary : (claimed ? SealClaimedPrimary : SealIdlePrimary);
                Color accent = !isFriendly ? EnemySealAccent : (claimed ? SealClaimedAccent : SealIdleAccent);
                float activeWeight = claimed ? 1f : 0.45f;
                float lockWeight = claimed ? 0.35f : 0f;
                float pulse = claimed ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f) : 0f;

                DrawRing(team, world.Nav, sealCenter, DuelState.SealRadius, DuelState.SealRadius, 0.65f, 0.14f,
                    primary, accent, activeWeight, lockWeight, pulse, heroPosWs);

                if (!duel.IsTriad)
                {
                    var merchPos = MapNavGrid.DuelLobbyMerchantCenter(team) + new Num.Vector2(0f, -120f);
                    float merchPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.4f);
                    DrawRing(3 + team, world.Nav, merchPos, 220f, 220f, 0.50f, 0.12f,
                        MerchantPrimary, MerchantAccent, 0.78f, 0.20f, merchPulse, heroPosWs);
                }
                else
                {
                    HideSlot(3 + team);
                }
            }

            UpdateIntroBarrierWalls(world, duel, ownTeam, isSpectator, heroPosWs, dt);
            AnimateMerchantPigs();

            // Fallback arena boundary ring when playing on flat SampleScene without MapWorld.
            if (MapWorld.Current == null && (duel.IsIntro || duel.IsFighting))
            {
                DrawRing(2, world.Nav, MapNavGrid.DuelArenaCenter, MapNavGrid.DuelArenaWalkRadiusX, MapNavGrid.DuelArenaWalkRadiusY, 1.25f, 0.20f,
                    ArenaFallbackPrimary, ArenaFallbackAccent, 0.5f, 0f, 0f, heroPosWs);
            }
            else
            {
                HideSlot(2);
            }
        }

        static void UpdateIntroBarrierWalls(Simulation world, DuelState duel, int ownTeam, bool isSpectator, Vector4 heroPosWs, float dt)
        {
            float stepDt = Mathf.Clamp(dt, 0f, 0.1f);
            bool inIntro = duel.IsIntro && !world.IsEventBriefingPaused;

            if (inIntro && !wasInIntro)
            {
                barrierEnterT = 0f;
                barrierDissolveT = -1f;
            }
            else if (!inIntro && wasInIntro)
            {
                barrierDissolveT = duel.IsFighting ? 0f : -1f;
            }
            wasInIntro = inIntro;

            if (inIntro)
            {
                if (barrierEnterT < 1f)
                    barrierEnterT = Mathf.Min(1f, barrierEnterT + stepDt / BarrierEnterDuration);
            }
            else if (barrierDissolveT >= 0f)
            {
                barrierDissolveT += stepDt / BarrierDissolveDuration;
                if (barrierDissolveT >= 1f) barrierDissolveT = -1f;
            }

            bool showWall = inIntro || barrierDissolveT >= 0f;
            if (!showWall || !BaseZoneView.TryGetSharedMaterials(out var sharedGround, out var sharedBarrier))
            {
                HideIntroBarriers();
                return;
            }

            float vis = inIntro ? Mathf.SmoothStep(0f, 1f, barrierEnterT) : 1f;
            float dissolve = barrierDissolveT >= 0f ? Mathf.Clamp01(barrierDissolveT) : 0f;
            float urgency = inIntro
                ? Mathf.Clamp01(1f - duel.IntroRemaining / UrgencyWindowSeconds)
                : 0f;
            float unlockPulse = barrierDissolveT >= 0f ? Mathf.Clamp01(1f - barrierDissolveT) : 0f;

            for (int team = 0; team < 2; team++)
            {
                var slot = EnsureBarrierSlot(team, sharedGround, sharedBarrier);
                var sp = DuelState.ArenaSpawnOf(team);
                if (!slot.HasGeom || slot.LastNav != world.Nav
                    || Mathf.Abs(slot.LastCx - sp.X) > 1e-2f
                    || Mathf.Abs(slot.LastCy - sp.Y) > 1e-2f)
                {
                    BaseZoneView.BuildBoundedFieldMeshes(world.Nav, sp, IntroBarrierRadiusSim, IntroBarrierWallHeightM, slot.GroundMesh, slot.WallMesh);
                    slot.HasGeom = true;
                    slot.LastNav = world.Nav;
                    slot.LastCx = sp.X;
                    slot.LastCy = sp.Y;
                }

                bool isFriendly = isSpectator ? team == 0 : team == ownTeam;
                Color gPrimary = isFriendly ? OwnBarrierColor : EnemyBarrierColor;
                Color gAccent = isFriendly ? OwnBarrierTrim : EnemyBarrierTrim;

                slot.GroundProps.SetColor(IdPrimaryColor, gPrimary);
                slot.GroundProps.SetColor(IdAccentColor, gAccent);
                slot.GroundProps.SetFloat(IdShopActive, 0.85f);
                slot.GroundProps.SetFloat(IdLockWeight, inIntro ? 1f : 0f);
                slot.GroundProps.SetFloat(IdUnlockPulse, unlockPulse);
                slot.GroundProps.SetVector(IdHeroPosWS, heroPosWs);
                slot.GroundRenderer.SetPropertyBlock(slot.GroundProps);
                if (!slot.GroundGo.activeSelf) slot.GroundGo.SetActive(true);

                slot.WallProps.SetColor(IdBarrierColor, isFriendly ? OwnBarrierColor : EnemyBarrierColor);
                slot.WallProps.SetColor(IdTrimColor, isFriendly ? OwnBarrierTrim : EnemyBarrierTrim);
                slot.WallProps.SetColor(IdImpactColor, isFriendly ? OwnBarrierImpact : EnemyBarrierImpact);
                slot.WallProps.SetFloat(IdVisibility, vis);
                slot.WallProps.SetFloat(IdDissolve, dissolve);
                slot.WallProps.SetFloat(IdUrgency, urgency);
                slot.WallProps.SetFloat(IdRadiusMeters, IntroBarrierRadiusSim * WorldScale.MetersPerUnit);
                slot.WallProps.SetVector(IdHeroPosWS, heroPosWs);
                slot.WallRenderer.SetPropertyBlock(slot.WallProps);
                if (!slot.WallGo.activeSelf) slot.WallGo.SetActive(true);
            }
        }

        internal static bool TryHitMerchantStall(Ray ray, Simulation world, Unit ownUnit)
        {
            if (world == null || !world.Rounds.Enabled || !world.Rounds.Duel.IsSelection || world.Rounds.Duel.IsTriad || ownUnit == null)
                return false;
            int team = ownUnit.Team;
            if (team != 0 && team != 1) return false;
            var mSim = MapNavGrid.DuelLobbyMerchantCenter(team);
            Vector3 center = WorldScale.ToWorld(mSim);
            var stallBounds = new Bounds(center + new Vector3(0f, 2.0f, 0.2f), new Vector3(5.6f, 4.4f, 3.6f));
            return stallBounds.IntersectRay(ray);
        }

        static void AnimateMerchantPigs()
        {
            var mw = MapWorld.Current;
            if (mw == null) return;
            if (mw != cachedPigWorld)
            {
                cachedPigWorld = mw;
                cachedPigs[0] = cachedPigs[1] = null;
                cachedLights.Clear();
                var all = mw.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < all.Length; i++)
                {
                    string nm = all[i].name;
                    if (nm == "m_duel_pig_0")
                    {
                        cachedPigs[0] = all[i];
                        pigBasePos[0] = all[i].localPosition;
                        pigBaseRot[0] = all[i].localRotation;
                    }
                    else if (nm == "m_duel_pig_1")
                    {
                        cachedPigs[1] = all[i];
                        pigBasePos[1] = all[i].localPosition;
                        pigBaseRot[1] = all[i].localRotation;
                    }
                    else if (nm.StartsWith("m_duel_light_", StringComparison.Ordinal))
                    {
                        var l = all[i].GetComponent<Light>();
                        if (l != null)
                        {
                            bool isCrystal = nm.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0;
                            cachedLights.Add((l, l.intensity, isCrystal, cachedLights.Count * 1.37f));
                        }
                    }
                }
            }
            float t = Time.unscaledTime;
            for (int i = 0; i < 2; i++)
            {
                var tr = cachedPigs[i];
                if (tr == null) continue;
                float bob = Mathf.Sin(t * 2.8f + i * 1.4f) * 0.08f;
                float sway = Mathf.Sin(t * 1.6f + i * 2.1f) * 8.5f;
                tr.localPosition = pigBasePos[i] + new Vector3(0f, bob, 0f);
                tr.localRotation = pigBaseRot[i] * Quaternion.Euler(0f, sway, 0f);
            }
            for (int i = 0; i < cachedLights.Count; i++)
            {
                var e = cachedLights[i];
                if (e.light == null) continue;
                float mul = e.isCrystal
                    ? 0.93f + 0.07f * Mathf.Sin(t * 1.8f + e.phase)
                    : 0.90f + 0.07f * Mathf.Sin(t * 6.4f + e.phase) + 0.04f * Mathf.Sin(t * 13.7f + e.phase * 2.3f);
                e.light.intensity = e.baseIntensity * mul;
            }
        }

        static void DrawRing(
            int slotIndex, MapNavGrid nav, Num.Vector2 centerSim, float radiusXSim, float radiusYSim,
            float innerOffsetM, float outerOffsetM,
            Color primary, Color accent, float shopActive, float lockWeight, float unlockPulse, Vector4 heroPosWs)
        {
            var slot = EnsureSlot(slotIndex);
            if (!slot.HasGeom || slot.LastNav != nav
                || Mathf.Abs(slot.LastCx - centerSim.X) > 1e-2f
                || Mathf.Abs(slot.LastCy - centerSim.Y) > 1e-2f
                || Mathf.Abs(slot.LastRx - radiusXSim) > 1e-2f
                || Mathf.Abs(slot.LastRy - radiusYSim) > 1e-2f)
            {
                RebuildMesh(slot, centerSim, radiusXSim, radiusYSim, innerOffsetM, outerOffsetM);
                slot.HasGeom = true;
                slot.LastNav = nav;
                slot.LastCx = centerSim.X;
                slot.LastCy = centerSim.Y;
                slot.LastRx = radiusXSim;
                slot.LastRy = radiusYSim;
            }

            slot.Props.SetColor(IdPrimaryColor, primary);
            slot.Props.SetColor(IdAccentColor, accent);
            slot.Props.SetFloat(IdShopActive, shopActive);
            slot.Props.SetFloat(IdLockWeight, lockWeight);
            slot.Props.SetFloat(IdUnlockPulse, unlockPulse);
            slot.Props.SetVector(IdHeroPosWS, heroPosWs);
            slot.Renderer.SetPropertyBlock(slot.Props);
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        }

        static void RebuildMesh(RingSlot slot, Num.Vector2 centerSim, float radiusXSim, float radiusYSim, float innerOffsetM, float outerOffsetM)
        {
            EnsureTopology();
            int ringCols = AngularSegments + 1;
            int ringRows = RadialRings + 1;
            int vertCount = ringCols * ringRows;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var cols = new Color[vertCount];

            float cx = centerSim.X * WorldScale.MetersPerUnit;
            float cz = centerSim.Y * WorldScale.MetersPerUnit;
            float baseRx = radiusXSim * WorldScale.MetersPerUnit;
            float baseRy = radiusYSim * WorldScale.MetersPerUnit;
            float rxMin = Mathf.Max(0.15f, baseRx - innerOffsetM);
            float rxMax = baseRx + outerOffsetM;
            float ryMin = Mathf.Max(0.15f, baseRy - innerOffsetM);
            float ryMax = baseRy + outerOffsetM;

            for (int r = 0; r < ringRows; r++)
            {
                float radX = Mathf.Lerp(rxMin, rxMax, RadialFrac[r]);
                float radY = Mathf.Lerp(ryMin, ryMax, RadialFrac[r]);
                int rowOff = r * ringCols;
                for (int a = 0; a < ringCols; a++)
                {
                    float ang = (a % AngularSegments) * (Mathf.PI * 2f / AngularSegments);
                    float wx = cx + Mathf.Cos(ang) * radX;
                    float wz = cz + Mathf.Sin(ang) * radY;
                    float wy = WorldScale.GroundY(wx, wz) + GroundHoverM;
                    int idx = rowOff + a;
                    verts[idx] = new Vector3(wx, wy, wz);
                    norms[idx] = Vector3.up;
                    cols[idx] = Color.white;
                }
            }

            var mesh = slot.Mesh;
            mesh.Clear();
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uv0;
            mesh.colors = cols;
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
        }

        static void EnsureTopology()
        {
            if (indices != null) return;
            int cols = AngularSegments + 1;
            int rows = RadialRings + 1;
            uv0 = new Vector2[cols * rows];
            for (int r = 0; r < rows; r++)
            {
                float u = RadialFrac[r];
                for (int a = 0; a < cols; a++)
                    uv0[r * cols + a] = new Vector2(u, a / (float)AngularSegments);
            }
            indices = new int[AngularSegments * RadialRings * 6];
            int k = 0;
            for (int r = 0; r < RadialRings; r++)
            {
                for (int a = 0; a < AngularSegments; a++)
                {
                    int i00 = r * cols + a;
                    int i10 = i00 + 1;
                    int i01 = i00 + cols;
                    int i11 = i01 + 1;
                    indices[k++] = i00; indices[k++] = i10; indices[k++] = i11;
                    indices[k++] = i00; indices[k++] = i11; indices[k++] = i01;
                }
            }
        }

        static RingSlot EnsureSlot(int index)
        {
            var slot = rings[index];
            if (slot != null && slot.Go != null) return slot;
            slot = new RingSlot
            {
                Go = new GameObject($"DuelZoneRing_{index}") { hideFlags = HideFlags.HideAndDontSave },
                Mesh = new Mesh { name = $"DuelZoneRingMesh_{index}", hideFlags = HideFlags.HideAndDontSave },
                Props = new MaterialPropertyBlock(),
            };
            var mf = slot.Go.AddComponent<MeshFilter>();
            mf.sharedMesh = slot.Mesh;
            slot.Renderer = slot.Go.AddComponent<MeshRenderer>();
            slot.Renderer.sharedMaterial = groundMat;
            slot.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            slot.Renderer.receiveShadows = false;
            slot.Go.SetActive(false);
            rings[index] = slot;
            return slot;
        }

        static BarrierSlot EnsureBarrierSlot(int team, Material sharedGround, Material sharedBarrier)
        {
            var slot = introBarriers[team];
            if (slot != null && slot.GroundGo != null && slot.WallGo != null) return slot;

            var gGo = new GameObject($"DuelIntroBarrierGround_{team}") { hideFlags = HideFlags.HideAndDontSave };
            var gMesh = new Mesh { name = $"DuelIntroBarrierGroundMesh_{team}", hideFlags = HideFlags.HideAndDontSave };
            gGo.AddComponent<MeshFilter>().sharedMesh = gMesh;
            var gMr = BaseZoneView.ConfigureSharedRenderer(gGo.AddComponent<MeshRenderer>(), sharedGround);
            gGo.SetActive(false);

            var wGo = new GameObject($"DuelIntroBarrierWall_{team}") { hideFlags = HideFlags.HideAndDontSave };
            var wMesh = new Mesh { name = $"DuelIntroBarrierWallMesh_{team}", hideFlags = HideFlags.HideAndDontSave };
            wGo.AddComponent<MeshFilter>().sharedMesh = wMesh;
            var wMr = BaseZoneView.ConfigureSharedRenderer(wGo.AddComponent<MeshRenderer>(), sharedBarrier);
            wGo.SetActive(false);

            slot = new BarrierSlot
            {
                GroundGo = gGo,
                GroundRenderer = gMr,
                GroundMesh = gMesh,
                GroundProps = new MaterialPropertyBlock(),
                WallGo = wGo,
                WallRenderer = wMr,
                WallMesh = wMesh,
                WallProps = new MaterialPropertyBlock(),
            };
            introBarriers[team] = slot;
            return slot;
        }

        static bool EnsureMaterial()
        {
            HookReload();
            if (groundMat != null) return true;
            if (BaseZoneView.TryGetSharedMaterials(out var sharedGround, out _))
            {
                groundMat = sharedGround;
                ownsGroundMat = false;
                return true;
            }
            var shader = Resources.Load<Shader>("BaseZoneGround") ?? Shader.Find("Fbt/BaseZoneGround");
            if (shader == null) return false;
            groundMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            ownsGroundMat = true;
            return true;
        }

        static void HideSlot(int index)
        {
            var s = rings[index];
            if (s != null && s.Go != null && s.Go.activeSelf)
                s.Go.SetActive(false);
        }

        static void HideIntroBarriers()
        {
            for (int i = 0; i < introBarriers.Length; i++)
            {
                var b = introBarriers[i];
                if (b == null) continue;
                if (b.GroundGo != null && b.GroundGo.activeSelf) b.GroundGo.SetActive(false);
                if (b.WallGo != null && b.WallGo.activeSelf) b.WallGo.SetActive(false);
            }
        }

        internal static void HideAll()
        {
            for (int i = 0; i < rings.Length; i++) HideSlot(i);
            HideIntroBarriers();
            DuelVoidMirrorView.HideAll();
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
            Application.quitting += Dispose;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }

        internal static void Dispose()
        {
            for (int i = 0; i < rings.Length; i++)
            {
                var s = rings[i];
                if (s == null) continue;
                ViewRuntimeUtils.DestroySafe(s.Go);
                ViewRuntimeUtils.DestroySafe(s.Mesh);
                rings[i] = null;
            }
            for (int i = 0; i < introBarriers.Length; i++)
            {
                var b = introBarriers[i];
                if (b == null) continue;
                ViewRuntimeUtils.DestroySafe(b.GroundGo);
                ViewRuntimeUtils.DestroySafe(b.GroundMesh);
                ViewRuntimeUtils.DestroySafe(b.WallGo);
                ViewRuntimeUtils.DestroySafe(b.WallMesh);
                introBarriers[i] = null;
            }
            if (ownsGroundMat) ViewRuntimeUtils.DestroySafe(ref groundMat);
            else groundMat = null;
            ownsGroundMat = false;
            cachedLights.Clear();
            cachedPigWorld = null;
            DuelVoidMirrorView.Dispose();
        }
    }
}
