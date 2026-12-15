using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoStandSwingSfx = "Bruno/Sfx/S_std_swing02";
        const string BrunoStandHitHeavySfx = "Bruno/Sfx/S_hit_std_L";

        static readonly Color BrunoPortalReachIdle = new Color(0.28f, 0.68f, 1.00f, 0.30f);
        static readonly Color BrunoPortalReachReady = new Color(0.38f, 0.86f, 1.00f, 0.72f);
        static readonly Color BrunoPortalVectorTargetGold = new Color(1.00f, 0.84f, 0.30f, 0.88f);

        sealed partial class BrunoLoadoutView
        {
            public BrunoZipperArmVfx ArmVfx;
            public BrunoZipperArmVfx PortalArmVfx;
            public bool LastSameTeam = true;
            public float LastArmDt;
            public SkinnedMeshRenderer LastHiddenStandArmRenderer;

            public readonly LineRenderer[] PortalReachRings = new LineRenderer[BrunoD.MaxPortalsCap];
            public readonly LineRenderer[] PortalVectorTargetRings = new LineRenderer[BrunoD.MaxPortalsCap];
            public LineRenderer PortalVectorArc;
            readonly int[] cachedReachPortalIds = new int[BrunoD.MaxPortalsCap];
            readonly float[] cachedReachRadii = new float[BrunoD.MaxPortalsCap];
            readonly int[] cachedTargetPortalIds = new int[BrunoD.MaxPortalsCap];
            readonly float[] cachedTargetRadii = new float[BrunoD.MaxPortalsCap];

            void ResetBrunoQOverlayCache()
            {
                for (int i = 0; i < BrunoD.MaxPortalsCap; i++)
                {
                    cachedReachPortalIds[i] = -1;
                    cachedReachRadii[i] = -1f;
                    cachedTargetPortalIds[i] = -1;
                    cachedTargetRadii[i] = -1f;
                }
            }

            void EnsureBrunoQOverlays()
            {
                if (OverlayRoot == null || PortalReachRings[0] != null) return;
                for (int i = 0; i < BrunoD.MaxPortalsCap; i++)
                {
                    PortalReachRings[i] = CreateBrunoLine(OverlayRoot.transform, $"PortalReachRing{i}", 0.055f, loop: true);
                    PortalVectorTargetRings[i] = CreateBrunoLine(OverlayRoot.transform, $"PortalVectorTargetRing{i}", 0.075f, loop: true);
                }
                PortalVectorArc = CreateBrunoLine(OverlayRoot.transform, "PortalVectorArc", 0.065f, loop: false);
                ResetBrunoQOverlayCache();
            }

            void HideBrunoQOverlays()
            {
                for (int i = 0; i < BrunoD.MaxPortalsCap; i++)
                {
                    SetLineActive(PortalReachRings[i], false);
                    SetLineActive(PortalVectorTargetRings[i], false);
                }
                SetLineActive(PortalVectorArc, false);
            }

            void RestoreHiddenStandForearm()
            {
                if (LastHiddenStandArmRenderer != null)
                {
                    LastHiddenStandArmRenderer.enabled = true;
                    LastHiddenStandArmRenderer = null;
                }
            }

            void MarkBrunoQSeen(bool resetActive)
            {
                if (!resetActive) return;
                ArmVfx?.Hide();
                PortalArmVfx?.Hide();
                RestoreHiddenStandForearm();
                ResetBrunoQOverlayCache();
            }

            void CleanupBrunoQ()
            {
                RestoreHiddenStandForearm();
                ArmVfx?.Dispose();
                ArmVfx = null;
                PortalArmVfx?.Dispose();
                PortalArmVfx = null;
                System.Array.Clear(PortalReachRings, 0, PortalReachRings.Length);
                System.Array.Clear(PortalVectorTargetRings, 0, PortalVectorTargetRings.Length);
                PortalVectorArc = null;
                ResetBrunoQOverlayCache();
            }

            public void SyncBrunoQPortalOverlays(UnitViews owner, Unit unit, BrunoD d, bool ownHeroUnit)
            {
                if (!ownHeroUnit || d == null || d.PortalCount <= 0
                    || d.Phase == BrunoZipperPhase.Hidden
                    || d.Phase == BrunoZipperPhase.UppercutWindup
                    || d.Phase == BrunoZipperPhase.GrabWindup)
                    return;

                var q = BrunoQ.Of(unit);
                if (q == null) return;

                EnsureBrunoQOverlays();
                bool hasStandby = q.TryGetActivePortalStandby(unit, out var entryPortal, out var exitPortal);
                bool qReady = q.IsReady && q.Phase == BrunoQPhase.None;
                float reachSq = q.PortalReachRadius * q.PortalReachRadius;
                float reachM = q.PortalReachRadius * WorldScale.MetersPerUnit;
                float pulse = 0.82f + 0.18f * Mathf.Sin(OverlayPhase * 5.2f);
                int count = Mathf.Min(d.PortalCount, BrunoD.MaxPortalsCap);

                for (int i = 0; i < count; i++)
                {
                    var p = d.GetPortal(i);
                    var lr = PortalReachRings[i];
                    float dPosSq = System.Numerics.Vector2.DistanceSquared(unit.Position, p.Position);
                    float dSurfSq = System.Numerics.Vector2.DistanceSquared(unit.Position, p.SurfacePosition);
                    bool isActiveEntry = hasStandby && (p.Id == entryPortal.Id || (Mathf.Min(dPosSq, dSurfSq) <= reachSq && d.IsPortalLinked(p.Id, unit)));
                    SetLineActive(lr, true);
                    if (isActiveEntry && qReady)
                    {
                        var colA = new Color(BrunoPortalReachReady.r, BrunoPortalReachReady.g, BrunoPortalReachReady.b, BrunoPortalReachReady.a * pulse);
                        var colB = new Color(BrunoPortalVectorTargetGold.r, BrunoPortalVectorTargetGold.g, BrunoPortalVectorTargetGold.b, 0.78f * pulse);
                        SetLineColor(lr, colA, colB);
                    }
                    else if (isActiveEntry)
                    {
                        SetLineColor(lr, new Color(BrunoPortalReachReady.r, BrunoPortalReachReady.g, BrunoPortalReachReady.b, 0.42f), BrunoPortalReachIdle);
                    }
                    else
                    {
                        SetLineColor(lr, BrunoPortalReachIdle, BrunoPortalReachIdle);
                    }

                    // Portals are static: sample ground-conformed ring geometry ONCE per portal id (0 raycasts/frame steady state!).
                    if (cachedReachPortalIds[i] != p.Id || Mathf.Abs(cachedReachRadii[i] - reachM) > 0.01f)
                    {
                        Vector3 groundCenter = WorldScale.ToWorld(p.Position);
                        DrawBrunoCircle(lr, groundCenter, Vector3.up, reachM, 44, 0f, sampleVisualGround: true);
                        cachedReachPortalIds[i] = p.Id;
                        cachedReachRadii[i] = reachM;
                    }
                }

                if (hasStandby && qReady)
                {
                    float aimM = q.PortalAimRadius * WorldScale.MetersPerUnit;
                    var goldA = new Color(BrunoPortalVectorTargetGold.r, BrunoPortalVectorTargetGold.g, BrunoPortalVectorTargetGold.b, 0.85f * pulse);
                    var goldB = new Color(BrunoExitSapphire.r, BrunoExitSapphire.g, BrunoExitSapphire.b, 0.78f * pulse);

                    for (int j = 0; j < count; j++)
                    {
                        var pExit = d.GetPortal(j);
                        bool reachableAsExit = false;
                        for (int i = 0; i < count; i++)
                        {
                            if (i == j) continue;
                            var pIn = d.GetPortal(i);
                            if (!d.CanTravelBetween(pIn.Id, pExit.Id, unit)) continue;
                            float dIn = Mathf.Min(
                                System.Numerics.Vector2.DistanceSquared(unit.Position, pIn.Position),
                                System.Numerics.Vector2.DistanceSquared(unit.Position, pIn.SurfacePosition));
                            if (dIn <= reachSq)
                            {
                                reachableAsExit = true;
                                break;
                            }
                        }
                        if (!reachableAsExit) continue;

                        var targetLr = PortalVectorTargetRings[j];
                        SetLineActive(targetLr, true);
                        SetLineColor(targetLr, goldA, goldB);
                        if (cachedTargetPortalIds[j] != pExit.Id || Mathf.Abs(cachedTargetRadii[j] - aimM) > 0.01f)
                        {
                            Vector3 exitGround = WorldScale.ToWorld(pExit.Position);
                            DrawBrunoCircle(targetLr, exitGround, Vector3.up, aimM, 36, 0f, sampleVisualGround: true);
                            cachedTargetPortalIds[j] = pExit.Id;
                            cachedTargetRadii[j] = aimM;
                        }
                    }

                    int qIdx = IndexOfAbility(unit, q);
                    bool aimingQVector = owner.playerInput != null
                        && (owner.playerInput.IsVectorAimingAbility(qIdx)
                            || (unit.Casting == q && unit.CastTarget.IsVector));
                    if (aimingQVector)
                    {
                        var arcEntry = entryPortal;
                        var arcExit = exitPortal;
                        if (unit.Casting == q && unit.CastTarget.IsVector)
                            q.TryResolvePortalPair(unit, unit.CastTarget.Point, out arcEntry, out arcExit, q.PortalReachRadius + 40f, q.PortalAimRadius + 40f);
                        else if (owner.playerInput != null && owner.playerInput.TryGetVectorAnchorPoint(out var vecAnchor))
                            q.TryResolvePortalPair(unit, vecAnchor, out arcEntry, out arcExit);

                        GetCachedPortalPose(arcEntry, out Vector3 entryCenter, out _);
                        GetCachedPortalPose(arcExit, out Vector3 exitCenter, out _);
                        SetLineActive(PortalVectorArc, true);
                        DrawBrunoArc(PortalVectorArc, entryCenter, exitCenter, OverlayPhase);
                    }
                }
            }

            bool OnBrunoQAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var q = BrunoQ.Of(unit);
                int qIdx = q != null ? IndexOfAbility(unit, q) : -1;
                if (qIdx < 0 || ev.AbilityIndex != qIdx) return false;

                Vector3 worldPos = WorldScale.ToWorld(ev.Position) + Vector3.up * 1.15f;
                bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                EnsureVfx();

                switch (ev.SecondaryId)
                {
                    case BrunoQ.CueLaunch:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            owner.PlayPositionalSound(BrunoStandSwingSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.95f);
                            owner.PlayPositionalSound((ev.Id & 1u) == 0u ? BrunoSkillVoice1 : BrunoSkillVoice2,
                                e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.80f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 14, 1.05f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.25f, Vector3.forward, count: 2, scale: 0.92f);
                        }
                        break;
                    case BrunoQ.CuePortalLaunch:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 18, 1.22f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.35f, Vector3.forward, count: 2, scale: 1.02f);
                        }
                        break;
                    case BrunoQ.CuePortalTransit:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 18, 1.20f);
                        }
                        break;
                    case BrunoQ.CueHookHit:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandHitHeavySfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f);
                            owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 18, 1.25f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.35f, Vector3.forward, count: 2, scale: 1.04f);
                            if (own) FollowCamera.Shake(2.2f, 0.11f);
                        }
                        break;
                    case BrunoQ.CueHookLaunch:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.12f);
                            owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 22, 1.32f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.45f, Vector3.forward, count: 3, scale: 1.12f);
                            if (own) FollowCamera.Shake(3.0f, 0.14f);
                        }
                        break;
                    case BrunoQ.CueHookRetract:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.82f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 8, 0.85f);
                        }
                        break;
                }
                return true;
            }

            Vector3 ResolveLiveOrCachedPortalCenter(int portalId, System.Numerics.Vector2 surfaceSim, System.Numerics.Vector2 standSim, bool isWall, System.Numerics.Vector2 normalSim, out Vector3 portalNormal)
            {
                for (int i = 0; i < Portals.Count; i++)
                {
                    if (Portals[i].PortalId == portalId)
                    {
                        portalNormal = Portals[i].NormalWorld;
                        return Portals[i].CenterWorld;
                    }
                }
                var fallback = new BrunoZipperPortal(portalId, standSim, surfaceSim, normalSim, isWall);
                ResolvePortalWorldPose(fallback, out var center, out portalNormal);
                return center;
            }

            void OnBrunoQLateUpdate(UnitViews owner, Entry e)
            {
                var unit = e.CurrentUnit;
                var q = BrunoQ.Of(unit);
                if (unit == null || !unit.IsAlive || q == null || q.Phase == BrunoQPhase.None)
                {
                    ArmVfx?.Hide();
                    PortalArmVfx?.Hide();
                    RestoreHiddenStandForearm();
                    return;
                }

                var standCtrl = BrunoStandController.Of(unit);
                int standId = standCtrl != null ? standCtrl.StandUnitId : -1;
                Entry standEntry = standId >= 0 && standId < owner.entries.Count ? owner.entries[standId] : null;
                Transform standTr = standEntry != null && standEntry.CurrentUnit != null && standEntry.CurrentUnit.IsAlive
                    ? standEntry.Transform
                    : null;

                if (standTr == null)
                {
                    ArmVfx?.Hide();
                    PortalArmVfx?.Hide();
                    RestoreHiddenStandForearm();
                    return;
                }

                // Resolve Stand's live right forearm/bicep cut bone and dedicated ASBR right-arm SkinnedMeshRenderer!
                Transform forearmBone = null;
                SkinnedMeshRenderer armRenderer = null;
                if (standEntry.LoadoutView is BrunoStandLoadoutView sv)
                {
                    if (sv.RightForearmBone == null)
                        sv.RightForearmBone = BrunoZipperArmVfx.FindStandRightForearm(standTr);
                    if (sv.RightArmRenderer == null)
                        sv.RightArmRenderer = BrunoZipperArmVfx.FindStandRightArmRenderer(standTr);
                    forearmBone = sv.RightForearmBone;
                    armRenderer = sv.RightArmRenderer;
                }

                Vector3 hookFwd = new Vector3(q.HookDirection.X, 0f, q.HookDirection.Y);
                if (hookFwd.sqrMagnitude < 1e-4f) hookFwd = standTr.forward;
                else hookFwd.Normalize();

                Vector3 elbowWorld = forearmBone != null
                    ? forearmBone.position
                    : standTr.position + Vector3.up * 1.38f + hookFwd * 0.25f;

                // Resolve smooth world position of the flying detached fist!
                Vector3 tipWorld;
                if ((q.Phase == BrunoQPhase.Pulling || q.Phase == BrunoQPhase.PortalTransit)
                    && q.VictimId >= 0 && q.VictimId < owner.entries.Count
                    && owner.entries[q.VictimId].Transform != null && owner.entries[q.VictimId].CurrentUnit != null
                    && owner.entries[q.VictimId].CurrentUnit.IsAlive)
                {
                    tipWorld = owner.entries[q.VictimId].Transform.position + Vector3.up * 1.18f;
                }
                else
                {
                    var tipSim = q.HookTip;
                    if (q.Phase == BrunoQPhase.Extending && q.ProjectileId >= 0 && owner.net != null && owner.net.Client != null)
                    {
                        var client = owner.net.Client;
                        var projs = client.World.Projectiles;
                        for (int i = 0; i < projs.Count; i++)
                        {
                            if (projs[i].Id == q.ProjectileId)
                            {
                                if (!client.IsLocalHost && client.Remote.TryGetProjectilePosition(projs[i].Id, out var rp))
                                    tipSim = rp;
                                else
                                    tipSim = owner.SampleTrackedProjectileSimPos(projs[i], client.World, owner.frameInterpT, own: true, out _, out _);
                                break;
                            }
                        }
                    }
                    Vector3 tipGround = WorldScale.ToWorld(tipSim);
                    tipWorld = new Vector3(tipGround.x, Mathf.Max(tipGround.y + 1.25f, elbowWorld.y - 0.15f), tipGround.z);
                }

                if (!q.ViaPortal)
                {
                    PortalArmVfx?.Hide();
                    bool visible = LastSameTeam
                        || (!e.HiddenByFog)
                        || (standEntry != null && !standEntry.HiddenByFog)
                        || owner.IsPointVisible(q.HookTip);
                    if (!visible)
                    {
                        ArmVfx?.Hide();
                        RestoreHiddenStandForearm();
                        return;
                    }

                    HideStandRightArm(armRenderer);
                    if (ArmVfx == null) ArmVfx = new BrunoZipperArmVfx();
                    ArmVfx.UpdateArm(
                        standTr,
                        elbowWorld,
                        tipWorld,
                        hookFwd,
                        pulling: q.Phase == BrunoQPhase.Pulling,
                        retracting: q.Phase == BrunoQPhase.Retracting,
                        ignoreFow: LastSameTeam,
                        dt: LastArmDt,
                        cam: Camera.main,
                        showElbowCuff: true,
                        showFist: true);
                    return;
                }

                // Dual-segment Portal-Vector Q:
                // Segment 1: Sticky Fingers' unzipped bicep -> into Entry Portal A's dark void.
                bool entryVisible = LastSameTeam || !e.HiddenByFog || !standEntry.HiddenByFog || owner.IsPointVisible(q.EntryPortalStandPos);
                if (entryVisible)
                {
                    HideStandRightArm(armRenderer);
                    Vector3 entryCenter = ResolveLiveOrCachedPortalCenter(
                        q.EntryPortalId, q.EntryPortalPos, q.EntryPortalStandPos, q.EntryPortalIsWall, q.EntryPortalNormal, out Vector3 entryNrm);
                    Vector3 entrySink = q.EntryPortalIsWall
                        ? entryCenter - entryNrm * 0.22f
                        : entryCenter + Vector3.down * 0.12f;
                    Vector3 entryFwd = (entrySink - elbowWorld).sqrMagnitude > 1e-4f
                        ? (entrySink - elbowWorld).normalized
                        : standTr.forward;
                    if (ArmVfx == null) ArmVfx = new BrunoZipperArmVfx();
                    ArmVfx.UpdateArm(
                        standTr,
                        elbowWorld,
                        entrySink,
                        entryFwd,
                        pulling: q.Phase == BrunoQPhase.Pulling || q.Phase == BrunoQPhase.PortalTransit,
                        retracting: q.Phase == BrunoQPhase.Retracting,
                        ignoreFow: LastSameTeam,
                        dt: LastArmDt,
                        cam: Camera.main,
                        showElbowCuff: true,
                        showFist: false);
                }
                else
                {
                    ArmVfx?.Hide();
                    RestoreHiddenStandForearm();
                }

                // Segment 2: Exit Portal B's mouth -> flying detached Sticky Fingers fist / pulled victim.
                Vector3 exitCenter = ResolveLiveOrCachedPortalCenter(
                    q.ExitPortalId, q.ExitPortalPos, q.ExitPortalStandPos, q.ExitPortalIsWall, q.ExitPortalNormal, out Vector3 exitNrm);

                if (q.Phase == BrunoQPhase.PortalTransit)
                {
                    PortalArmVfx?.Hide();
                    // Sink the hooked victim cleanly into Exit Portal B during transit before popping out of Entry Portal A!
                    if (q.VictimId >= 0 && q.VictimId < owner.entries.Count)
                    {
                        var ve = owner.entries[q.VictimId];
                        if (ve != null && ve.Transform != null && ve.CurrentUnit != null && ve.CurrentUnit.IsAlive)
                        {
                            float p = Mathf.Clamp01(q.PhaseElapsed / Mathf.Max(0.05f, q.PortalPullTransitDuration));
                            float eased = p * p;
                            if (q.ExitPortalIsWall)
                                ve.Transform.position -= exitNrm * (0.95f * eased);
                            else
                                ve.Transform.position += Vector3.down * (1.35f * eased);
                        }
                    }
                    return;
                }

                bool exitVisible = LastSameTeam || owner.IsPointVisible(q.ExitPortalStandPos) || owner.IsPointVisible(q.HookTip);
                if (exitVisible)
                {
                    Vector3 exitMouth = q.ExitPortalIsWall ? exitCenter : (exitCenter + Vector3.up * 0.22f);
                    // Adjust tip height smoothly relative to exit portal ground/wall height!
                    if (q.Phase != BrunoQPhase.Pulling)
                    {
                        Vector3 tipG = WorldScale.ToWorld(q.HookTip);
                        tipWorld = new Vector3(tipG.x, Mathf.Max(tipG.y + 1.22f, exitMouth.y), tipG.z);
                    }
                    if (PortalArmVfx == null) PortalArmVfx = new BrunoZipperArmVfx();
                    PortalArmVfx.UpdateArm(
                        standTr,
                        exitMouth,
                        tipWorld,
                        hookFwd,
                        pulling: q.Phase == BrunoQPhase.Pulling,
                        retracting: q.Phase == BrunoQPhase.Retracting,
                        ignoreFow: LastSameTeam,
                        dt: LastArmDt,
                        cam: Camera.main,
                        showElbowCuff: false,
                        showFist: true);
                }
                else
                {
                    PortalArmVfx?.Hide();
                }
            }

            void HideStandRightArm(SkinnedMeshRenderer armRenderer)
            {
                if (armRenderer == null) return;
                if (LastHiddenStandArmRenderer != null && LastHiddenStandArmRenderer != armRenderer)
                    LastHiddenStandArmRenderer.enabled = true;
                armRenderer.enabled = false;
                LastHiddenStandArmRenderer = armRenderer;
            }
        }
    }
}
