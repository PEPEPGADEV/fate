using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoHhaVoiceClip = "Bruno/Voice/Combat/S_PL_hha_01";
        const string BrunoHhaRushSfx = "Bruno/Sfx/S_std_rush";
        const string BrunoHitHeavySfx = "Bruno/Sfx/S_hit_std_L";
        const string BrunoDoubleHitSfx = "Bruno/Sfx/S_doubleHit";

        static readonly Color BrunoHiddenPlaceOuterStart = new Color(1.00f, 0.84f, 0.30f, 0.88f);
        static readonly Color BrunoMineReadyOuter = new Color(1.00f, 0.28f, 0.24f, 0.94f);
        static readonly Color BrunoMineReadyInner = new Color(1.00f, 0.82f, 0.26f, 0.92f);
        static readonly Color BrunoMineCooldownBack = new Color(0.18f, 0.22f, 0.30f, 0.58f);
        static readonly Color BrunoMineCooldownArcStart = new Color(0.95f, 0.42f, 0.22f, 0.94f);
        static readonly Color BrunoMineCooldownArcEnd = new Color(1.00f, 0.78f, 0.30f, 0.94f);

        static readonly (float heightFrac, float tiltDeg, float arcFrac)[] UnzipSlashPresets =
        {
            (0.72f, -32f, 0.56f),
            (0.46f, +34f, 0.58f),
            (0.58f, -8f,  0.54f),
            (0.34f, -26f, 0.52f),
            (0.78f, +22f, 0.50f),
        };

        sealed partial class BrunoLoadoutView
        {
            sealed class UnzipMarkEnemyVisual
            {
                public int VictimId;
                public readonly List<BrunoBodyZipperVfx.BodyZipperHandle> Slashes = new List<BrunoBodyZipperVfx.BodyZipperHandle>(5);
                public float LastOpenU;
            }

            public LineRenderer HiddenPlaceOuterRing;
            public LineRenderer HiddenPlaceInnerRing;
            public readonly LineRenderer[] MineReadyRings = new LineRenderer[BrunoD.MaxPortalsCap];
            public readonly LineRenderer[] MineCooldownBackRings = new LineRenderer[BrunoD.MaxPortalsCap];
            public readonly LineRenderer[] MineCooldownArcs = new LineRenderer[BrunoD.MaxPortalsCap];
            public BrunoZipperVfx.ZipperHandle HiddenPlaceZipperHandle;
            public System.Numerics.Vector2 HiddenPlaceZipperPos;
            public bool HiddenPlaceZipperIsWall;
            public Vector3 HiddenPlaceCenterWorld;
            public Vector3 HiddenPlaceNormalWorld = Vector3.up;
            readonly BrunoGroundRingCache hiddenPlaceGroundCache = new BrunoGroundRingCache();
            readonly List<UnzipMarkEnemyVisual> unzipMarkSlashes = new List<UnzipMarkEnemyVisual>(6);
            int lastBeatdownHitIdx;

            void EnsureBrunoTalentOverlays()
            {
                if (OverlayRoot == null) return;
                if (HiddenPlaceOuterRing == null)
                    HiddenPlaceOuterRing = CreateBrunoLine(OverlayRoot.transform, "HiddenPlaceOuterRing", 0.105f, loop: true);
                if (HiddenPlaceInnerRing == null)
                    HiddenPlaceInnerRing = CreateBrunoLine(OverlayRoot.transform, "HiddenPlaceInnerRing", 0.075f, loop: true);
                for (int i = 0; i < BrunoD.MaxPortalsCap; i++)
                {
                    if (MineReadyRings[i] == null)
                        MineReadyRings[i] = CreateBrunoLine(OverlayRoot.transform, $"MineReadyRing{i}", 0.095f, loop: true);
                    if (MineCooldownBackRings[i] == null)
                        MineCooldownBackRings[i] = CreateBrunoLine(OverlayRoot.transform, $"MineCdBackRing{i}", 0.055f, loop: true);
                    if (MineCooldownArcs[i] == null)
                        MineCooldownArcs[i] = CreateBrunoLine(OverlayRoot.transform, $"MineCdArc{i}", 0.095f, loop: false);
                }
            }

            void HideBrunoTalentOverlays()
            {
                SetLineActive(HiddenPlaceOuterRing, false);
                SetLineActive(HiddenPlaceInnerRing, false);
                for (int i = 0; i < BrunoD.MaxPortalsCap; i++)
                {
                    SetLineActive(MineReadyRings[i], false);
                    SetLineActive(MineCooldownBackRings[i], false);
                    SetLineActive(MineCooldownArcs[i], false);
                }
            }

            void ClearAllUnzipMarkSlashes()
            {
                if (BodyZipperVfx != null)
                {
                    for (int i = 0; i < unzipMarkSlashes.Count; i++)
                    {
                        var list = unzipMarkSlashes[i].Slashes;
                        for (int k = 0; k < list.Count; k++)
                            BodyZipperVfx.RemoveSlash(list[k]);
                    }
                }
                unzipMarkSlashes.Clear();
            }

            void MarkBrunoTalentsSeen(bool resetActive)
            {
                if (!resetActive) return;
                ClearAllUnzipMarkSlashes();
                HiddenPlaceZipperHandle = default;
                HiddenPlaceZipperPos = default;
                HiddenPlaceZipperIsWall = false;
                hiddenPlaceGroundCache.Invalidate();
                lastBeatdownHitIdx = 0;
            }

            void CleanupBrunoTalents()
            {
                ClearAllUnzipMarkSlashes();
                HiddenPlaceZipperHandle = default;
                HiddenPlaceZipperPos = default;
                HiddenPlaceZipperIsWall = false;
                hiddenPlaceGroundCache.Invalidate();
                HiddenPlaceOuterRing = HiddenPlaceInnerRing = null;
                System.Array.Clear(MineReadyRings, 0, MineReadyRings.Length);
                System.Array.Clear(MineCooldownBackRings, 0, MineCooldownBackRings.Length);
                System.Array.Clear(MineCooldownArcs, 0, MineCooldownArcs.Length);
                lastBeatdownHitIdx = 0;
            }

            public static bool IsHiddenPlacementVisible(UnitViews owner, BrunoD d, bool sameTeam)
            {
                if (d == null || !d.PendingHiddenPlacement) return false;
                if (sameTeam) return true;
                if (owner == null) return false;
                if (owner.IsPointVisible(d.HiddenPlacementPreviewPos)) return true;
                if (d.HiddenPlacementPreviewIsWall)
                {
                    var frontPos = d.HiddenPlacementPreviewPos + d.HiddenPlacementPreviewNormal * BrunoD.WallEntryStandOffset;
                    if (owner.IsPointVisible(frontPos)) return true;
                }
                return false;
            }

            public static void ResolveHiddenPlacementPose(BrunoD d, out Vector3 center, out Vector3 normal)
            {
                var surfPos = d.HiddenPlacementPreviewPos;
                var nrmSim = d.HiddenPlacementPreviewNormal;
                bool isWall = d.HiddenPlacementPreviewIsWall;
                var entryPos = isWall ? surfPos + nrmSim * BrunoD.WallEntryStandOffset : surfPos;
                var synthetic = new BrunoZipperPortal(0, entryPos, surfPos, nrmSim, isWall);
                ResolvePortalWorldPose(synthetic, out center, out normal);
            }

            bool IsBrunoPortalCueVisible(UnitViews owner, Unit unit, BrunoD d, int portalId, System.Numerics.Vector2 evPos, bool posVisible)
            {
                if (!posVisible) return false;
                if (!BrunoTalents.HasRandomBullshitGo(unit)) return true;
                var world = owner?.boundClient?.World;
                var ownUnit = world != null && owner.boundClient.OwnUnitId >= 0 ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
                if (ownUnit == null || ownUnit.Team == unit.Team) return true;
                if (d != null && d.TryGetPortalById(portalId, out var p))
                    return world.HasTrueSightAtPoint(p.Position, ownUnit.Team) || world.HasTrueSightAtPoint(p.SurfacePosition, ownUnit.Team);
                return world.HasTrueSightAtPoint(evPos, ownUnit.Team);
            }

            bool OnBrunoTalentAbilityCue(UnitViews owner, Entry e, Unit unit, BrunoD d, int cue, int portalId, in SimEvent ev, Vector3 worldPos, bool own, bool posVisible)
            {
                switch (cue)
                {
                    case BrunoD.CueHiddenPlacementStart:
                    {
                        bool cueVisible = posVisible || (d != null && d.HiddenPlacementPreviewIsWall
                            && owner.IsPointVisible(ev.Position + d.HiddenPlacementPreviewNormal * BrunoD.WallEntryStandOffset));
                        if (cueVisible)
                        {
                            Vector3 fxPos;
                            Vector3 fxNrm;
                            if (d != null && d.PendingHiddenPlacement)
                            {
                                ResolveHiddenPlacementPose(d, out fxPos, out fxNrm);
                                if (!d.HiddenPlacementPreviewIsWall) fxPos += Vector3.up * 0.15f;
                            }
                            else
                            {
                                bool isWall = d != null && d.HiddenPlacementPreviewIsWall;
                                fxPos = isWall ? worldPos + Vector3.up * 1.12f : worldPos + Vector3.up * 0.15f;
                                fxNrm = isWall
                                    ? new Vector3(d.HiddenPlacementPreviewNormal.X, 0f, d.HiddenPlacementPreviewNormal.Y)
                                    : Vector3.up;
                                if (fxNrm.sqrMagnitude < 1e-4f) fxNrm = Vector3.up;
                                else fxNrm.Normalize();
                            }
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, fxPos, unit.TimeScale, unit.Id, volumeScale: 0.96f, pitchScale: 0.62f);
                            ZipperVfx.SpawnBurstSparks(fxPos, fxNrm, Vector3.forward, 10, 0.88f);
                            KatakanaVfx.SpawnZipperCue(fxPos + fxNrm * 0.22f, Vector3.forward, count: 1, scale: 0.78f);
                        }
                        return true;
                    }

                    case BrunoD.CueHiddenZipperOpened:
                        if (IsBrunoPortalCueVisible(owner, unit, d, portalId, ev.Position, posVisible))
                        {
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.68f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 10, 0.98f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.25f, Vector3.forward, count: 1, scale: 0.90f);
                        }
                        return true;

                    case BrunoD.CueHiddenItemCast:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperOpenSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.86f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.20f, Vector3.up, Vector3.forward, 12, 0.95f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.35f, Vector3.forward, count: 1, scale: 0.84f);
                        }
                        return true;

                    case BrunoD.CueProjectileWarpIn:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.74f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 10, 0.90f);
                        }
                        return true;

                    case BrunoD.CueProjectileWarpOut:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperExitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.88f);
                            ZipperVfx.SpawnBurstSparks(worldPos, Vector3.up, Vector3.forward, 14, 1.05f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.25f, Vector3.forward, count: 1, scale: 0.85f);
                        }
                        return true;

                    case BrunoD.CueGrabBeatdownStart:
                        lastBeatdownHitIdx = 0;
                        if (posVisible)
                        {
                            int localOwnId = owner.boundClient != null ? owner.boundClient.OwnUnitId : -1;
                            owner.PlayPositionalSound(BrunoHhaVoiceClip, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.00f);
                            owner.PlayPositionalSound(BrunoHhaRushSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.92f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.20f, Vector3.up, Vector3.forward, 20, 1.22f);
                            KatakanaVfx.SpawnMenacingAura(worldPos + Vector3.up * 0.35f, radius: 0.85f, count: 3, scale: 0.95f);
                            if (own || (d != null && d.GrabVictimId == localOwnId))
                                FollowCamera.Shake(2.6f, 0.14f);
                        }
                        return true;

                    case BrunoD.CueGrabBeatdownHit:
                        lastBeatdownHitIdx++;
                        if (posVisible)
                        {
                            int localOwnId = owner.boundClient != null ? owner.boundClient.OwnUnitId : -1;
                            bool heavy = (lastBeatdownHitIdx % 3) == 0;
                            owner.PlayPositionalSound(heavy ? BrunoHitHeavySfx : BrunoHitMediumSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: heavy ? 1.05f : 0.88f);
                            if (heavy)
                                owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.72f);
                            Vector3 jitter = new Vector3(
                                Mathf.Sin(lastBeatdownHitIdx * 2.7f) * 0.45f,
                                0.22f + (heavy ? 0.18f : 0f),
                                Mathf.Cos(lastBeatdownHitIdx * 3.1f) * 0.45f);
                            ZipperVfx.SpawnBurstSparks(worldPos + jitter, Vector3.up, Vector3.forward, heavy ? 14 : 8, heavy ? 1.18f : 0.92f);
                            KatakanaVfx.SpawnImpactBurst(worldPos + jitter + Vector3.up * 0.25f, heavy: heavy, scale: heavy ? 1.05f : 0.82f);
                            if (own || (d != null && d.GrabVictimId == localOwnId))
                                FollowCamera.Shake(heavy ? 2.4f : 1.3f, 0.08f);
                        }
                        return true;

                    case BrunoD.CueZipperMineSnap:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoZipperEnterSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                            owner.PlayPositionalSound(BrunoDoubleHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.02f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.25f, Vector3.up, Vector3.forward, 26, 1.35f);
                            KatakanaVfx.SpawnImpactBurst(worldPos + Vector3.up * 0.55f, heavy: true, scale: 1.12f);
                            if (own) FollowCamera.Shake(3.0f, 0.14f);
                        }
                        return true;

                    case BrunoD.CueZipperMarksDetonate:
                    {
                        int localOwnId = owner.boundClient != null ? owner.boundClient.OwnUnitId : -1;
                        int stacks = (portalId >> 7) & 0x07;
                        int victimId = portalId & 0x7F;
                        Vector3 chestPos = ResolveVictimChestPos(owner, victimId, WorldScale.ToWorld(ev.Position));
                        if (posVisible || owner.IsPointVisible(ev.Position))
                        {
                            float scale = Mathf.Clamp(0.95f + stacks * 0.12f, 0.95f, 1.65f);
                            owner.PlayPositionalSound(BrunoZipperExitSfx, chestPos, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                            owner.PlayPositionalSound(BrunoDoubleHitSfx, chestPos, unit.TimeScale, unit.Id, volumeScale: 1.05f);
                            if (stacks >= 3)
                                owner.PlayPositionalSound(BrunoHitHeavySfx, chestPos, unit.TimeScale, unit.Id, volumeScale: 1.02f);
                            ZipperVfx.SpawnBurstSparks(chestPos, Vector3.up, Vector3.forward, Mathf.Clamp(14 + stacks * 5, 16, 42), scale);
                            KatakanaVfx.SpawnImpactBurst(chestPos + Vector3.up * 0.30f, heavy: stacks >= 3, scale: scale);
                            if (own || victimId == localOwnId)
                                FollowCamera.Shake(Mathf.Clamp(1.8f + stacks * 0.35f, 1.8f, 3.8f), 0.13f);
                        }
                        return true;
                    }

                    default:
                        return false;
                }
            }

            public bool HasLocalAllyHiddenInPortal(Simulation drawnWorld, Unit bruno, Unit viewer)
            {
                if (drawnWorld == null || bruno == null || viewer == null || viewer.Id == bruno.Id) return false;
                var m = BrunoAllyPortalModifier.Of(viewer);
                return m != null && m.Caster == bruno && m.Phase == BrunoAllyPortalPhase.Hidden;
            }

            public bool HasLocalAllyPortalHints(UnitViews owner, Unit bruno, BrunoD d, Unit viewer) =>
                TryResolveLocalAllyPortalHintState(owner, bruno, d, viewer, out _, out _, out _, out _);

            static bool TryResolveLocalAllyPortalHintState(
                UnitViews owner, Unit bruno, BrunoD d, Unit viewer,
                out bool attackArmed, out int hoveredPortalIdx, out int approachingPortalId, out bool onCooldown)
            {
                attackArmed = false;
                hoveredPortalIdx = -1;
                approachingPortalId = -1;
                onCooldown = false;
                if (owner == null || bruno == null || !bruno.IsAlive || d == null || d.PortalCount <= 0
                    || !BrunoTalents.HasRandomBullshitGo(bruno)
                    || viewer == null || viewer.Id == bruno.Id || !viewer.IsAlive
                    || viewer.Kind != UnitKind.Hero || viewer.Team != bruno.Team)
                    return false;

                var allyMod = BrunoAllyPortalModifier.Of(viewer);
                if (allyMod != null && allyMod.Phase != BrunoAllyPortalPhase.Approaching)
                    return false;

                onCooldown = BrunoAllyPortalCooldownModifier.Of(viewer) != null;
                if (allyMod != null && allyMod.Caster == bruno && allyMod.Phase == BrunoAllyPortalPhase.Approaching)
                    approachingPortalId = allyMod.ActivePortalId;

                var pi = owner.playerInput;
                if (pi != null)
                {
                    attackArmed = GameSettings.Current.GroundZoneInteractByAttackClick && pi.IsAttackArmed;
                    if (pi.HasGroundCursor)
                    {
                        var cursor = pi.GroundCursor;
                        float hitR2 = d.ClickRadius * d.ClickRadius;
                        float bestSq = hitR2;
                        for (int i = 0; i < d.PortalCount; i++)
                        {
                            var p = d.GetPortal(i);
                            if (p.IsMineSnapped) continue;
                            float distSq = Mathf.Min(
                                System.Numerics.Vector2.DistanceSquared(cursor, p.Position),
                                System.Numerics.Vector2.DistanceSquared(cursor, p.SurfacePosition));
                            if (distSq <= bestSq)
                            {
                                bestSq = distSq;
                                hoveredPortalIdx = i;
                            }
                        }
                    }
                }

                return attackArmed || hoveredPortalIdx >= 0 || approachingPortalId > 0;
            }

            public void SyncBrunoTalentUnitEffects(UnitViews owner, Simulation drawnWorld, Unit bruno, Unit viewer, float dt)
            {
                if (drawnWorld == null || owner == null || bruno == null)
                {
                    ClearAllUnzipMarkSlashes();
                    return;
                }

                // 1. Yellow 3 (Unzip your ass): prune expired/dead marked targets.
                for (int i = unzipMarkSlashes.Count - 1; i >= 0; i--)
                {
                    var mv = unzipMarkSlashes[i];
                    var victim = drawnWorld.GetUnit(mv.VictimId);
                    if (victim == null || !victim.IsAlive || BrunoZipperMarkModifier.Of(victim, bruno) == null)
                    {
                        if (BodyZipperVfx != null)
                            for (int k = 0; k < mv.Slashes.Count; k++)
                                BodyZipperVfx.RemoveSlash(mv.Slashes[k]);
                        unzipMarkSlashes.RemoveAt(i);
                    }
                }

                // 2. Attach / sync up to 5 draped 3D golden zipper slashes on each marked enemy.
                for (int i = 0; i < drawnWorld.Units.Count; i++)
                {
                    var u = drawnWorld.Units[i];
                    if (u == null || !u.IsAlive || u.Team == bruno.Team) continue;
                    var mod = BrunoZipperMarkModifier.Of(u, bruno);
                    if (mod == null || mod.Stacks <= 0) continue;
                    if ((uint)u.Id >= (uint)owner.entries.Count) continue;
                    var ve = owner.entries[u.Id];
                    if (ve == null || ve.Transform == null || ve.Renderers == null) continue;

                    UnzipMarkEnemyVisual vis = null;
                    for (int k = 0; k < unzipMarkSlashes.Count; k++)
                        if (unzipMarkSlashes[k].VictimId == u.Id) { vis = unzipMarkSlashes[k]; break; }

                    bool victimVisible = !ve.HiddenByFog && !ve.HiddenInSky && !ve.MeshHidden && ve.Transform.gameObject.activeSelf;
                    int wantSlashes = Mathf.Clamp(mod.Stacks, 1, UnzipSlashPresets.Length);

                    if (vis == null)
                    {
                        if (!victimVisible) continue;
                        vis = new UnzipMarkEnemyVisual { VictimId = u.Id, LastOpenU = 0.28f };
                        unzipMarkSlashes.Add(vis);
                    }

                    if (victimVisible && vis.Slashes.Count < wantSlashes)
                    {
                        EnsureBrunoEBodyVfx();
                        var victimSurface = BodyZipperVfx.CaptureBodySurface(ve.Renderers, ve.Ring);
                        if (victimSurface != null)
                        {
                            Vector3 frontDir = ve.Transform.forward;
                            frontDir.y = 0f;
                            if (frontDir.sqrMagnitude < 1e-4f) frontDir = Vector3.forward;
                            else frontDir.Normalize();

                            while (vis.Slashes.Count < wantSlashes)
                            {
                                var preset = UnzipSlashPresets[vis.Slashes.Count];
                                var h = BodyZipperVfx.AttachBodySlash(
                                    ve.Transform,
                                    ve.Renderers,
                                    ve.Ring,
                                    frontDir,
                                    heightFrac: preset.heightFrac,
                                    tiltDeg: preset.tiltDeg,
                                    arcFraction: preset.arcFrac,
                                    openFrontU: 0.28f,
                                    maxHalfWidth: 0.068f,
                                    toothScale: 0.30f,
                                    prebakedSurface: victimSurface);
                                if (!h.IsValid) break;
                                vis.Slashes.Add(h);
                            }
                        }
                    }

                    while (vis.Slashes.Count > wantSlashes)
                    {
                        int last = vis.Slashes.Count - 1;
                        BodyZipperVfx?.RemoveSlash(vis.Slashes[last]);
                        vis.Slashes.RemoveAt(last);
                    }

                    float distRatio = Mathf.Clamp01(System.Numerics.Vector2.Distance(u.Position, bruno.Position) / BrunoTalents.UnzipMarkDetonateRange);
                    float openU = Mathf.Lerp(0.24f, 0.92f, distRatio * distRatio);
                    if (distRatio >= 0.99f && mod.DetonateGraceRemaining > 0f && BrunoTalents.UnzipMarkDetonateGrace > 0f)
                    {
                        float graceFrac = 1f - Mathf.Clamp01(mod.DetonateGraceRemaining / BrunoTalents.UnzipMarkDetonateGrace);
                        openU = Mathf.Lerp(0.82f, 0.99f, graceFrac);
                    }
                    bool updateOpen = Mathf.Abs(openU - vis.LastOpenU) > 0.03f;
                    for (int s = 0; s < vis.Slashes.Count; s++)
                    {
                        BodyZipperVfx?.SetSlashVisible(vis.Slashes[s], victimVisible);
                        if (victimVisible && updateOpen)
                            BodyZipperVfx?.SetSlashOpenFront(vis.Slashes[s], openU, alpha: 1f);
                    }
                    if (victimVisible && updateOpen) vis.LastOpenU = openU;
                }
            }

            public void SyncBrunoTalentOverlays(UnitViews owner, Simulation drawnWorld, Unit unit, BrunoD d, bool ownHeroUnit, bool sameTeam, bool hiddenInside, Unit viewer)
            {
                if (d == null || unit == null || !unit.IsAlive) return;

                // 1. Red 1 (Old opezdal memories): pulsing golden forming-zipper ring during the 0.46 s enemy-visible hidden placement delay.
                if (IsHiddenPlacementVisible(owner, d, sameTeam))
                {
                    float total = Mathf.Max(0.01f, d.HiddenPlacementTotal);
                    float progress = Mathf.Clamp01(1f - d.HiddenPlacementRemaining / total);
                    Vector3 center;
                    Vector3 normal;
                    if (HiddenPlaceZipperHandle.IsValid
                        && System.Numerics.Vector2.DistanceSquared(HiddenPlaceZipperPos, d.HiddenPlacementPreviewPos) <= 1f
                        && HiddenPlaceZipperIsWall == d.HiddenPlacementPreviewIsWall)
                    {
                        center = HiddenPlaceCenterWorld;
                        normal = HiddenPlaceNormalWorld;
                    }
                    else
                    {
                        ResolveHiddenPlacementPose(d, out center, out normal);
                    }
                    if (d.HiddenPlacementPreviewIsWall)
                        center += normal * 0.04f;
                    else
                        center.y += 0.06f;

                    float pulse = 1f + 0.07f * Mathf.Sin(OverlayPhase * 18f);
                    float outerR = Mathf.Lerp(1.62f, 0.92f, progress) * pulse;
                    float innerR = Mathf.Lerp(0.28f, 0.92f, progress);
                    Color outerCol = Color.Lerp(BrunoHiddenPlaceOuterStart, BrunoExitGold, progress);
                    Color innerCol = Color.Lerp(BrunoExitSapphire, Color.white, progress * 0.55f);

                    bool sampleVisualGround = !d.HiddenPlacementPreviewIsWall;
                    if (sampleVisualGround)
                        hiddenPlaceGroundCache.EnsureSampled(center, band0R: 0.45f, band1R: 1.00f, band2R: 1.68f, moveEpsilon: 0.02f);

                    SetLineActive(HiddenPlaceOuterRing, true);
                    SetLineColor(HiddenPlaceOuterRing, outerCol, outerCol);
                    DrawBrunoCircle(HiddenPlaceOuterRing, center, normal, outerR, 32, OverlayPhase * 2.4f,
                        sampleVisualGround: sampleVisualGround, groundCache: sampleVisualGround ? hiddenPlaceGroundCache : null);

                    SetLineActive(HiddenPlaceInnerRing, true);
                    SetLineColor(HiddenPlaceInnerRing, innerCol, BrunoExitGold);
                    DrawBrunoCircle(HiddenPlaceInnerRing, center + normal * 0.02f, normal, innerR, 28, -OverlayPhase * 3.2f,
                        sampleVisualGround: sampleVisualGround, groundCache: sampleVisualGround ? hiddenPlaceGroundCache : null);
                }

                // 2. Yellow 4 (ZIPPER MINE): per-portal cooldown arc when recharging, or pulsing crimson-gold ready ring when an enemy stands on a ready portal.
                if (ownHeroUnit && BrunoTalents.HasZipperMine(unit) && drawnWorld != null)
                {
                    float pulse = 1f + 0.10f * Mathf.Sin(OverlayPhase * 10.5f);
                    float readyRadM = BrunoTalents.ZipperMineTriggerRadius * WorldScale.MetersPerUnit * pulse;
                    float cdRadM = 1.26f;
                    float totalCd = Mathf.Max(0.1f, BrunoTalents.ZipperMinePortalCooldown * unit.CooldownMultiplier);
                    bool canCastMine = d.IsReady && d.Charges > 0;
                    for (int i = 0; i < d.PortalCount && i < MineReadyRings.Length; i++)
                    {
                        var p = d.GetPortal(i);
                        if (p.IsMineOnCooldown)
                        {
                            GetCachedPortalPose(p, out Vector3 c, out Vector3 n);
                            float remFrac = Mathf.Clamp01(p.MineCooldownRemaining / totalCd);
                            var backLr = MineCooldownBackRings[i];
                            SetLineActive(backLr, true);
                            SetLineColor(backLr, BrunoMineCooldownBack, BrunoMineCooldownBack);
                            DrawBrunoCircle(backLr, c + n * 0.06f, n, cdRadM, 32, 0f);

                            var arcLr = MineCooldownArcs[i];
                            SetLineActive(arcLr, true);
                            SetLineColor(arcLr, BrunoMineCooldownArcStart, BrunoMineCooldownArcEnd);
                            DrawBrunoCooldownArc(arcLr, c + n * 0.09f, n, cdRadM, remFrac);
                            continue;
                        }
                        if (!canCastMine || !d.HasEnemyStandingOnPortal(drawnWorld, unit, p)) continue;
                        GetCachedPortalPose(p, out Vector3 rc, out Vector3 rn);
                        var lr = MineReadyRings[i];
                        SetLineActive(lr, true);
                        SetLineColor(lr, BrunoMineReadyOuter, BrunoMineReadyInner);
                        DrawBrunoCircle(lr, rc + rn * 0.08f, rn, readyRadM, 32, OverlayPhase * 2.6f);
                    }
                }

                // 3. Yellow 2 (Free taxi): when the local player is an ally hidden inside Bruno's portal, draw exit selector!
                if (!ownHeroUnit && viewer != null && HasLocalAllyHiddenInPortal(drawnWorld, unit, viewer))
                {
                    var allyMod = BrunoAllyPortalModifier.Of(viewer);
                    int selId = allyMod.SelectedExitPortalId;
                    if (!d.TryGetPortalById(selId, out var selPortal) || selPortal.IsMineSnapped)
                    {
                        if (!d.TryGetPortalById(allyMod.ActivePortalId, out selPortal) && d.PortalCount > 0)
                            selPortal = d.GetPortal(d.PortalCount - 1);
                    }
                    if (selPortal.Id > 0)
                    {
                        GetCachedPortalPose(selPortal, out Vector3 selCenter, out Vector3 selNrm);
                        float pulse = 1f + 0.08f * Mathf.Sin(OverlayPhase * 7.5f);
                        SetLineActive(SelectedRing, true);
                        SetLineColor(SelectedRing, BrunoExitGold, BrunoExitGold);
                        DrawBrunoCircle(SelectedRing, selCenter + selNrm * 0.06f, selNrm, 1.38f * pulse, 36, OverlayPhase * 1.1f);
                        SetLineActive(SelectedBeacon, true);
                        SetLineColor(SelectedBeacon, BrunoExitSapphire, BrunoExitGold);
                        DrawBrunoBeacon(SelectedBeacon, selCenter, selPortal.IsWall, selNrm, OverlayPhase);

                        for (int i = 0; i < d.PortalCount && i < SecondaryRings.Length; i++)
                        {
                            var p = d.GetPortal(i);
                            if (p.IsMineSnapped || p.Id == selPortal.Id) continue;
                            if (p.Id != allyMod.ActivePortalId && !d.CanTravelBetween(allyMod.ActivePortalId, p.Id, unit)) continue;
                            GetCachedPortalPose(p, out Vector3 oc, out Vector3 on);
                            SetLineActive(SecondaryRings[i], true);
                            SetLineColor(SecondaryRings[i], BrunoSecondaryRing, BrunoSecondaryRing);
                            DrawBrunoCircle(SecondaryRings[i], oc + on * 0.05f, on, 1.12f, 28, 0f);
                        }

                        if (selPortal.Id != allyMod.ActivePortalId && d.TryGetPortalById(allyMod.ActivePortalId, out var entryP))
                        {
                            GetCachedPortalPose(entryP, out Vector3 ec, out _);
                            SetLineActive(TravelArc, true);
                            DrawBrunoArc(TravelArc, ec, selCenter, OverlayPhase);
                        }
                    }
                }
                else if (!ownHeroUnit && viewer != null
                    && TryResolveLocalAllyPortalHintState(owner, unit, d, viewer,
                        out bool allyAttackArmed, out int allyHoveredIdx, out int allyApproachPortalId, out bool allyOnCd))
                {
                    for (int i = 0; i < d.PortalCount && i < AttackHintRings.Length; i++)
                    {
                        var p = d.GetPortal(i);
                        if (p.IsMineSnapped) continue;
                        bool isApproachTarget = allyApproachPortalId > 0 && p.Id == allyApproachPortalId;
                        bool isHovered = i == allyHoveredIdx;
                        if (!allyAttackArmed && !isHovered && !isApproachTarget) continue;

                        var lr = AttackHintRings[i];
                        GetCachedPortalPose(p, out Vector3 c, out Vector3 n);
                        SetLineActive(lr, true);
                        if (allyOnCd)
                            SetLineColor(lr, BrunoAttackCooldownRing, BrunoAttackCooldownRing);
                        else if (isApproachTarget)
                            SetLineColor(lr, BrunoExitGold, BrunoExitGold);
                        else
                            SetLineColor(lr, BrunoAttackHintRing, BrunoExitSapphire);
                        float scale = isHovered || isApproachTarget ? 0.96f : 0.90f;
                        DrawBrunoCircle(lr, c + n * 0.05f, n, d.ClickRadius * WorldScale.MetersPerUnit * scale, 32, OverlayPhase * 0.9f);
                    }
                }
            }

            static void DrawBrunoCooldownArc(LineRenderer lr, Vector3 center, Vector3 normal, float radius, float fraction)
            {
                if (lr == null) return;
                float clamped = Mathf.Clamp01(fraction);
                const int maxSegs = 36;
                int segs = Mathf.Clamp(Mathf.CeilToInt(maxSegs * clamped), 2, maxSegs);
                int count = segs + 1;
                if (lr.positionCount != count) lr.positionCount = count;
                if (s_brunoCirclePosBuf.Length < count) s_brunoCirclePosBuf = new Vector3[count];
                Vector3 n = normal.sqrMagnitude > 1e-5f ? normal.normalized : Vector3.up;
                Vector3 startAxis = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(n, startAxis).normalized;
                Vector3 fwd = Vector3.Cross(right, n).normalized;
                float totalAngle = Mathf.PI * 2f * clamped;
                for (int i = 0; i < count; i++)
                {
                    float a = totalAngle * (i / (float)segs);
                    Vector3 pt = center + (fwd * Mathf.Cos(a) + right * Mathf.Sin(a)) * radius;
                    if (n.y > 0.85f)
                        pt.y = Mathf.Max(WorldScale.GroundY(pt.x, pt.z), center.y - 0.08f) + 0.09f;
                    s_brunoCirclePosBuf[i] = pt;
                }
                lr.SetPositions(s_brunoCirclePosBuf);
            }

            void OnBrunoTalentsLateUpdate(UnitViews owner, Entry e)
            {
                var bruno = e?.CurrentUnit;
                if (owner == null || bruno == null) return;

                // 1. Yellow 4 (ZIPPER MINE): sink trapped enemies waist-deep into the clamped portal!
                // 2. Yellow 2 (Free taxi): smoothly sink/rise allied heroes during portal entry/exit.
                var d = BrunoD.Of(bruno);
                for (int i = 0; i < owner.entries.Count; i++)
                {
                    var ue = owner.entries[i];
                    var u = ue?.CurrentUnit;
                    if (u == null || !u.IsAlive || ue.Transform == null) continue;

                    var mine = BrunoZipperMineModifier.Of(u);
                    if (mine != null && mine.Caster == bruno)
                    {
                        BrunoZipperPortal mp = default;
                        bool isWall = d != null && d.TryGetPortalById(mine.PortalId, out mp) && mp.IsWall;
                        if (isWall)
                        {
                            var nrm = new Vector3(mp.Normal.X, 0f, mp.Normal.Y);
                            if (nrm.sqrMagnitude > 1e-4f)
                                ue.Transform.position -= nrm.normalized * 0.45f;
                        }
                        else
                        {
                            float shiver = Mathf.Sin(OverlayPhase * 34f + i) * 0.025f;
                            ue.Transform.position += new Vector3(shiver, -0.86f, 0f);
                        }
                    }

                    var ally = BrunoAllyPortalModifier.Of(u);
                    if (ally != null && ally.Caster == bruno)
                    {
                        if (ally.Phase == BrunoAllyPortalPhase.Entering)
                        {
                            float p = 1f - Mathf.Clamp01(ally.PhaseRemaining / Mathf.Max(0.05f, ally.PhaseTotalDuration));
                            float eased = p * p;
                            if (ally.EntryIsWall)
                            {
                                var nrm = new Vector3(ally.EntryNormal.X, 0f, ally.EntryNormal.Y);
                                if (nrm.sqrMagnitude > 1e-4f) ue.Transform.position -= nrm.normalized * (0.85f * eased);
                            }
                            else
                            {
                                ue.Transform.position += Vector3.up * (-1.35f * eased);
                            }
                        }
                        else if (ally.Phase == BrunoAllyPortalPhase.Exiting)
                        {
                            float p = 1f - Mathf.Clamp01(ally.PhaseRemaining / Mathf.Max(0.05f, ally.PhaseTotalDuration));
                            float rem = (1f - p) * (1f - p);
                            if (d != null && d.TryGetPortalById(ally.ActivePortalId, out var ep) && ep.IsWall)
                            {
                                var nrm = new Vector3(ep.Normal.X, 0f, ep.Normal.Y);
                                if (nrm.sqrMagnitude > 1e-4f) ue.Transform.position -= nrm.normalized * (0.75f * rem);
                            }
                            else
                            {
                                ue.Transform.position += Vector3.up * (-1.15f * rem);
                            }
                        }
                    }
                }
            }
        }

        void SyncBrunoPortals(BrunoLoadoutView bv, Simulation drawnWorld, Unit unit, BrunoD d, bool sameTeam, Unit viewer)
        {
            int count = d != null ? d.PortalCount : 0;
            bool stealthPortals = BrunoTalents.HasRandomBullshitGo(unit);

            for (int i = bv.Portals.Count - 1; i >= 0; i--)
            {
                int pid = bv.Portals[i].PortalId;
                bool exists = false;
                for (int k = 0; k < count; k++)
                    if (d.GetPortal(k).Id == pid) { exists = true; break; }
                if (!exists)
                {
                    bv.ZipperVfx.BeginClose(bv.Portals[i].Handle, 0.26f);
                    bv.Portals.RemoveAt(i);
                }
            }

            for (int k = 0; k < count; k++)
            {
                var portal = d.GetPortal(k);
                BrunoPortalVisual vis = null;
                int visIdx = -1;
                for (int i = 0; i < bv.Portals.Count; i++)
                    if (bv.Portals[i].PortalId == portal.Id) { vis = bv.Portals[i]; visIdx = i; break; }

                if (vis != null && (!bv.ZipperVfx.IsAlive(vis.Handle) || vis.IsWall != portal.IsWall))
                {
                    if (vis.Handle.IsValid) bv.ZipperVfx.Destroy(vis.Handle);
                    bv.Portals.RemoveAt(visIdx);
                    vis = null;
                }

                if (vis == null)
                {
                    BrunoZipperVfx.ZipperHandle handle;
                    Vector3 center;
                    Vector3 nrm;
                    if (bv.HiddenPlaceZipperHandle.IsValid
                        && bv.HiddenPlaceZipperIsWall == portal.IsWall
                        && System.Numerics.Vector2.DistanceSquared(portal.SurfacePosition, bv.HiddenPlaceZipperPos) <= 64f * 64f)
                    {
                        // Seamlessly adopt the already-unzipped forming zipper (one continuous slowed open, zero second unzip!).
                        handle = bv.HiddenPlaceZipperHandle;
                        center = bv.HiddenPlaceCenterWorld;
                        nrm = bv.HiddenPlaceNormalWorld;
                        bv.HiddenPlaceZipperHandle = default;
                        bv.ZipperVfx.SetOpenHold(handle);
                    }
                    else
                    {
                        ResolvePortalWorldPose(portal, out center, out nrm);
                        Vector3 fwd = portal.IsWall
                            ? Vector3.up
                            : new Vector3(portal.Normal.X, 0f, portal.Normal.Y).normalized;
                        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;

                        handle = portal.IsWall
                            ? bv.ZipperVfx.SpawnSurfaceZipper(center, nrm, Vector3.up,
                                length: 2.05f, maxHalfWidth: 0.44f, curveBend: 0f,
                                openDur: 0.26f, holdDur: 9999f, closeDur: 0.26f,
                                toothScale: 0.94f, sampleGround: false)
                            : bv.ZipperVfx.SpawnGroundZipper(center, fwd,
                                length: 2.35f, maxHalfWidth: 0.48f,
                                openDur: 0.26f, holdDur: 9999f, closeDur: 0.26f,
                                toothScale: 0.96f, curveBend: 0f, sampleGround: true);
                    }

                    if (!handle.IsValid) continue;

                    vis = new BrunoPortalVisual
                    {
                        PortalId = portal.Id,
                        Handle = handle,
                        CenterWorld = center,
                        NormalWorld = nrm,
                        IsWall = portal.IsWall,
                    };
                    bv.Portals.Add(vis);
                }

                bool visible;
                if (sameTeam)
                    visible = true;
                else if (stealthPortals)
                    visible = IsPointVisible(portal.Position)
                        && viewer != null && drawnWorld != null
                        && (drawnWorld.HasTrueSightAtPoint(portal.Position, viewer.Team)
                            || drawnWorld.HasTrueSightAtPoint(portal.SurfacePosition, viewer.Team));
                else
                    visible = IsPointVisible(portal.Position);

                bv.ZipperVfx.SetVisible(vis.Handle, visible);
                bv.ZipperVfx.SetIgnoreFow(vis.Handle, sameTeam);
                bv.ZipperVfx.SetAlphaMultiplier(vis.Handle, stealthPortals && sameTeam ? 0.58f : 1.0f);
                bv.ZipperVfx.SetWidthScale(vis.Handle, portal.IsMineSnapped ? 0.36f : 1.0f);
            }

            // Sync enemy-visible 3D slowed-unzip zipper during Red 1 (Old opezdal memories) 0.46 s hidden placement delay.
            bool formingActive = unit != null && unit.IsAlive && d != null && d.PendingHiddenPlacement;
            if (formingActive)
            {
                bool needsRespawn = !bv.HiddenPlaceZipperHandle.IsValid
                    || System.Numerics.Vector2.DistanceSquared(bv.HiddenPlaceZipperPos, d.HiddenPlacementPreviewPos) > 1f
                    || bv.HiddenPlaceZipperIsWall != d.HiddenPlacementPreviewIsWall;
                if (needsRespawn)
                {
                    if (bv.HiddenPlaceZipperHandle.IsValid)
                        bv.ZipperVfx.Destroy(bv.HiddenPlaceZipperHandle);

                    BrunoLoadoutView.ResolveHiddenPlacementPose(d, out Vector3 center, out Vector3 nrm);
                    Vector3 fwd = d.HiddenPlacementPreviewIsWall
                        ? Vector3.up
                        : new Vector3(d.HiddenPlacementPreviewNormal.X, 0f, d.HiddenPlacementPreviewNormal.Y).normalized;
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;

                    bv.HiddenPlaceZipperHandle = d.HiddenPlacementPreviewIsWall
                        ? bv.ZipperVfx.SpawnSurfaceZipper(center, nrm, Vector3.up,
                            length: 2.05f, maxHalfWidth: 0.44f, curveBend: 0f,
                            openDur: 0.26f, holdDur: 9999f, closeDur: 0.26f,
                            toothScale: 0.94f, sampleGround: false)
                        : bv.ZipperVfx.SpawnGroundZipper(center, fwd,
                            length: 2.35f, maxHalfWidth: 0.48f,
                            openDur: 0.26f, holdDur: 9999f, closeDur: 0.26f,
                            toothScale: 0.96f, curveBend: 0f, sampleGround: true);
                    bv.HiddenPlaceZipperPos = d.HiddenPlacementPreviewPos;
                    bv.HiddenPlaceZipperIsWall = d.HiddenPlacementPreviewIsWall;
                    bv.HiddenPlaceCenterWorld = center;
                    bv.HiddenPlaceNormalWorld = nrm;
                }

                bool formingVisible = BrunoLoadoutView.IsHiddenPlacementVisible(this, d, sameTeam);
                float total = Mathf.Max(0.01f, d.HiddenPlacementTotal);
                float progress = Mathf.Clamp01(1f - d.HiddenPlacementRemaining / total);
                float ripT = Mathf.Clamp01((progress - 0.06f) / 0.94f);
                float openU = 0.08f + 0.86f * (1f - (1f - ripT) * (1f - ripT));
                bv.ZipperVfx.SetVisible(bv.HiddenPlaceZipperHandle, formingVisible);
                bv.ZipperVfx.SetIgnoreFow(bv.HiddenPlaceZipperHandle, sameTeam);
                bv.ZipperVfx.SetWidthScale(bv.HiddenPlaceZipperHandle, Mathf.Lerp(0.45f, 1.0f, ripT));
                bv.ZipperVfx.SetAlphaMultiplier(bv.HiddenPlaceZipperHandle, 1.0f);
                bv.ZipperVfx.SetProgress(bv.HiddenPlaceZipperHandle,
                    openFrontU: openU,
                    closeTailU: 0f,
                    alpha: Mathf.Clamp01(progress * 8f + 0.45f));
            }
            else if (bv.HiddenPlaceZipperHandle.IsValid)
            {
                // Only reached when cancelled (Stop / hide expired) because completed portals adopt the handle above.
                bv.ZipperVfx.BeginClose(bv.HiddenPlaceZipperHandle, 0.14f);
                bv.HiddenPlaceZipperHandle = default;
            }
        }
    }
}
