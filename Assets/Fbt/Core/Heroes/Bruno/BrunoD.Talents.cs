using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class BrunoD
    {
        public const int CueHiddenPlacementStart = 13;
        public const int CueHiddenZipperOpened = 14;
        public const int CueHiddenItemCast = 15;
        public const int CueProjectileWarpIn = 16;
        public const int CueProjectileWarpOut = 17;
        public const int CueGrabBeatdownStart = 18;
        public const int CueGrabBeatdownHit = 19;
        public const int CueZipperMineSnap = 20;
        public const int CueZipperMarksDetonate = 21;

        public int EnterCharges { get; internal set; } = 1;
        public int GrabBeatdownHitsDone { get; internal set; }
        public Vector2 ExitPortalPosition { get; internal set; }
        public Vector2 ExitPortalSurface { get; internal set; }
        public Vector2 ExitPortalNormal { get; internal set; } = Vector2.UnitX;
        public bool ExitPortalIsWall { get; internal set; }

        public bool PendingHiddenPlacement { get; internal set; }
        public float HiddenPlacementRemaining { get; internal set; }
        public float HiddenPlacementTotal { get; internal set; }
        public Vector2 HiddenPlacementTargetPoint { get; internal set; }
        public bool HiddenPlacementTargetIsVector { get; internal set; }
        public float HiddenPlacementTargetAngle { get; internal set; }
        public Vector2 HiddenPlacementPreviewPos { get; internal set; }
        public bool HiddenPlacementPreviewIsWall { get; internal set; }
        public Vector2 HiddenPlacementPreviewNormal { get; internal set; } = Vector2.UnitX;

        public bool CanPlacePortalWhileHidden(Unit caster) =>
            Phase == BrunoZipperPhase.Hidden && BrunoTalents.HasOldOpezdalMemories(caster);

        int cachedMaxZippers = 3;
        float cachedLinkMaxRange = 2000f;

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (BrunoTalents.HasRandomBullshitGo(caster) ? BrunoTalents.RandomBullshitBonusCastRange : 0f);

        public float EffectiveMaxHideDuration(Unit caster) =>
            MaxHideDuration + (BrunoTalents.HasOldOpezdalMemories(caster) ? BrunoTalents.OldOpezdalBonusHideDuration : 0f);

        public int MaxEnterCharges(Unit caster) =>
            BrunoTalents.HasOldOpezdalMemories(caster) ? BrunoTalents.OldOpezdalEnterCharges : 1;

        public int EffectiveMaxZippers(Unit caster) =>
            Math.Clamp(MaxZippers + (BrunoTalents.HasDeepPocket(caster) ? BrunoTalents.DeepPocketBonusPortals : 0), 1, MaxPortalsCap);

        public float EffectiveLinkMaxRange(Unit caster) =>
            LinkMaxRange + (BrunoTalents.HasDeepPocket(caster) ? BrunoTalents.DeepPocketLinkRangeBonus : 0f);

        public float EffectiveUppercutDamageMultiplier(Unit caster) =>
            UppercutDamageMultiplier + (BrunoTalents.HasDeepPocket(caster) ? BrunoTalents.DeepPocketExitDamageAgiBonus : 0f);

        public float EffectiveGrabDamageMultiplier(Unit caster) =>
            GrabDamageMultiplier + (BrunoTalents.HasDeepPocket(caster) ? BrunoTalents.DeepPocketExitDamageAgiBonus : 0f);

        public float EffectiveAreYouPreparedFinisherMultiplier(Unit caster) =>
            BrunoTalents.AreYouPreparedFinisherAgiMult + (BrunoTalents.HasDeepPocket(caster) ? BrunoTalents.DeepPocketExitDamageAgiBonus : 0f);

        int ResolveMaxZippers(Unit owner) =>
            owner != null ? EffectiveMaxZippers(owner) : Math.Clamp(cachedMaxZippers > 0 ? cachedMaxZippers : MaxZippers, 1, MaxPortalsCap);

        float ResolveLinkRange(Unit owner) =>
            owner != null ? EffectiveLinkMaxRange(owner) : (cachedLinkMaxRange > 0f ? cachedLinkMaxRange : LinkMaxRange);

        void SyncCachedPortalLimits(Unit owner)
        {
            if (owner == null) return;
            cachedMaxZippers = EffectiveMaxZippers(owner);
            cachedLinkMaxRange = EffectiveLinkMaxRange(owner);
        }

        internal void OnTalentsChanged(Simulation sim, Unit hero, int unlockedNode)
        {
            SyncCachedPortalLimits(hero);
            int portalLimit = EffectiveMaxZippers(hero);
            while (portalCount > portalLimit)
                RemovePortalAt(sim, hero, 0);

            int maxCast = EffectiveMaxCharges(hero);
            float castTotal = EffectiveChargeRestoreTime(hero);
            lastChargeRestoreTotal = castTotal;
            if (unlockedNode == BrunoTalents.DeepPocket)
                Charges = Math.Min(maxCast, Charges + BrunoTalents.DeepPocketBonusPortals);
            else
                Charges = Math.Clamp(Charges, 0, maxCast);

            if (Charges >= maxCast) ChargeRestoreRemaining = 0f;
            else if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = castTotal;
            else if (ChargeRestoreRemaining > castTotal) ChargeRestoreRemaining = castTotal;

            int max = MaxEnterCharges(hero);
            if (unlockedNode == BrunoTalents.OldOpezdalMemories)
            {
                EnterCharges = Math.Min(max, EnterCharges + 1);
                if (EnterCharges >= max) ReenterCooldownRemaining = 0f;
            }
            else
            {
                EnterCharges = Math.Clamp(EnterCharges, 0, max);
                if (EnterCharges >= max) ReenterCooldownRemaining = 0f;
                else if (ReenterCooldownRemaining <= 0f) ReenterCooldownRemaining = ReenterCooldown;
            }
            if (!BrunoTalents.HasOldOpezdalMemories(hero))
                ClearPendingHiddenPlacement();
        }

        // ── IChargeAbility (Zelretch's Sword / round refresh) ────────────────

        public float RefillCharges(Unit caster)
        {
            float rem = 0f;

            int maxCast = EffectiveMaxCharges(caster);
            float castTotal = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = castTotal;
            int missingCast = Math.Max(0, maxCast - Charges);
            if (missingCast > 0)
                rem += (ChargeRestoreRemaining > 0f ? ChargeRestoreRemaining : castTotal)
                    + Math.Max(0, missingCast - 1) * castTotal;
            Charges = maxCast;
            ChargeRestoreRemaining = 0f;

            int maxEnter = MaxEnterCharges(caster);
            int missingEnter = Math.Max(0, maxEnter - EnterCharges);
            if (missingEnter > 0)
                rem += (ReenterCooldownRemaining > 0f ? ReenterCooldownRemaining : ReenterCooldown)
                    + Math.Max(0, missingEnter - 1) * ReenterCooldown;
            EnterCharges = maxEnter;
            ReenterCooldownRemaining = 0f;

            return rem;
        }

        // ── IOverheadChargeBarAbility (small segmented bar near Bruno's HP bar) ─

        public bool HasOverheadChargeBar(Unit owner) => owner != null && owner.IsAlive;

        public int OverheadChargeCount(Unit owner) =>
            Math.Clamp(EnterCharges, 0, MaxEnterCharges(owner));

        public int OverheadChargeMax(Unit owner) => MaxEnterCharges(owner);

        public float OverheadChargeProgress(Unit owner)
        {
            int max = MaxEnterCharges(owner);
            if (EnterCharges >= max || ReenterCooldown <= 0f) return 1f;
            return Math.Clamp(1f - ReenterCooldownRemaining / ReenterCooldown, 0f, 1f);
        }

        void ConsumeEnterCharge(Simulation sim, Unit owner)
        {
            int max = MaxEnterCharges(owner);
            if (sim != null && sim.Wtf)
            {
                EnterCharges = max;
                ReenterCooldownRemaining = 0f;
                return;
            }
            EnterCharges = Math.Clamp(EnterCharges, 0, max);
            if (EnterCharges > 0) EnterCharges--;
            if (EnterCharges < max && ReenterCooldownRemaining <= 0f)
                ReenterCooldownRemaining = ReenterCooldown;
        }

        void StepEnterChargeRecharge(Simulation sim, Unit caster, float cdDt)
        {
            int max = MaxEnterCharges(caster);
            if (sim != null && sim.Wtf)
            {
                EnterCharges = max;
                ReenterCooldownRemaining = 0f;
                return;
            }
            if (EnterCharges > max) EnterCharges = max;
            if (EnterCharges >= max)
            {
                ReenterCooldownRemaining = 0f;
                return;
            }
            // Pause portal recharge while Bruno is actively inside or emerging from a zipper (matches base post-exit CD).
            bool pausedInZipper = Phase == BrunoZipperPhase.Hidden
                || Phase == BrunoZipperPhase.Exiting
                || Phase == BrunoZipperPhase.UppercutWindup
                || Phase == BrunoZipperPhase.GrabWindup
                || Phase == BrunoZipperPhase.GrabPulling
                || Phase == BrunoZipperPhase.GrabTransit
                || Phase == BrunoZipperPhase.GrabBeatdown;
            if (ReenterCooldownRemaining <= 0f)
                ReenterCooldownRemaining = ReenterCooldown;
            if (pausedInZipper) return;

            ReenterCooldownRemaining = Math.Max(0f, ReenterCooldownRemaining - cdDt);
            if (ReenterCooldownRemaining <= 1e-4f)
            {
                EnterCharges = Math.Min(max, EnterCharges + 1);
                ReenterCooldownRemaining = EnterCharges < max ? ReenterCooldown : 0f;
            }
        }

        void StepSnappedPortals(Simulation sim, Unit caster, float dt)
        {
            for (int i = portalCount - 1; i >= 0; i--)
            {
                var p = portals[i];
                if (!p.IsMineSnapped) continue;
                float rem = p.ClosingRemaining - dt;
                if (rem <= 1e-4f)
                {
                    RemovePortalAt(sim, caster, i);
                }
                else
                {
                    portals[i] = new BrunoZipperPortal(p.Id, p.Position, p.SurfacePosition, p.Normal, p.IsWall, rem);
                }
            }
        }

        void RemovePortalAt(Simulation sim, Unit caster, int idx)
        {
            if (idx < 0 || idx >= portalCount) return;
            var evicted = portals[idx];
            for (int i = idx + 1; i < portalCount; i++)
                portals[i - 1] = portals[i];
            portalCount--;
            EmitCue(sim, caster, CueZipperClosed, evicted.SurfacePosition, evicted.Id);
            EjectAlliesFromPortal(sim, caster, evicted.Id, withHop: false);
            if (ActiveZipperId == evicted.Id && Phase == BrunoZipperPhase.Approaching)
                ClearTransientPhase();
        }

        // ── Red 1: Old opezdal memories (place portals from inside a portal with castpoint delay) ─

        void ClearPendingHiddenPlacement()
        {
            PendingHiddenPlacement = false;
            HiddenPlacementRemaining = 0f;
            HiddenPlacementTotal = 0f;
            HiddenPlacementTargetPoint = default;
            HiddenPlacementTargetIsVector = false;
            HiddenPlacementTargetAngle = 0f;
            HiddenPlacementPreviewPos = default;
            HiddenPlacementPreviewIsWall = false;
            HiddenPlacementPreviewNormal = Vector2.UnitX;
        }

        /// <summary>
        /// Finds the nearest reachable linked portal to <paramref name="aimPoint"/> while Bruno is hidden,
        /// used as the cast origin for Red 1 (<see cref="BrunoTalents.OldOpezdalMemories"/>) hidden portal placement.
        /// </summary>
        public Vector2 ResolveHiddenPlacementOrigin(Unit caster, Vector2 aimPoint)
        {
            if (Simulation.IsFinite(aimPoint) && portalCount > 0)
            {
                bool found = false;
                float bestDistSq = float.PositiveInfinity;
                Vector2 bestPos = EntryPosition;
                for (int i = 0; i < portalCount; i++)
                {
                    var p = portals[i];
                    if (p.IsMineSnapped) continue;
                    if (p.Id != ActiveZipperId && !CanTravelBetween(ActiveZipperId, p.Id, caster)) continue;
                    float d = Math.Min(
                        Vector2.DistanceSquared(aimPoint, p.Position),
                        Vector2.DistanceSquared(aimPoint, p.SurfacePosition));
                    if (d < bestDistSq)
                    {
                        bestDistSq = d;
                        bestPos = p.Position;
                        found = true;
                    }
                }
                if (found) return bestPos;
            }

            if (SelectedExitZipperId > 0 && TryGetPortalById(SelectedExitZipperId, out var sel)
                && !sel.IsMineSnapped && (sel.Id == ActiveZipperId || CanTravelBetween(ActiveZipperId, sel.Id, caster)))
                return sel.Position;
            if (ActiveZipperId > 0 && TryGetPortalById(ActiveZipperId, out var act) && !act.IsMineSnapped)
                return act.Position;
            return EntryPosition;
        }

        public float EffectiveHiddenPlacementDelay(Unit caster) =>
            Math.Max(0.01f, CastTimeFor(caster) + BrunoTalents.OldOpezdalHiddenPlaceExtraDelay);

        void BeginHiddenPlacement(Simulation sim, Unit caster, CastTarget target)
        {
            float castDur = EffectiveHiddenPlacementDelay(caster);
            var aimPt = Simulation.IsFinite(target.Point)
                ? target.Point
                : (HasAimPoint ? AimPoint : new Vector2(float.NaN, float.NaN));
            var origin = ResolveHiddenPlacementOrigin(caster, aimPt);
            var safePoint = Simulation.IsFinite(target.Point) ? target.Point : origin + caster.Facing * 120f;
            var safeTarget = new CastTarget(safePoint, target.Unit, float.IsFinite(target.Angle) ? target.Angle : 0f, target.IsVector);
            ResolvePlacement(sim, caster, safeTarget, origin, out _, out var surfacePos, out var normal, out bool isWall);

            PendingHiddenPlacement = true;
            HiddenPlacementRemaining = castDur;
            HiddenPlacementTotal = castDur;
            HiddenPlacementTargetPoint = safeTarget.Point;
            HiddenPlacementTargetIsVector = safeTarget.IsVector;
            HiddenPlacementTargetAngle = safeTarget.Angle;
            HiddenPlacementPreviewPos = surfacePos;
            HiddenPlacementPreviewIsWall = isWall;
            HiddenPlacementPreviewNormal = normal;
            EmitCue(sim, caster, CueHiddenPlacementStart, surfacePos, 0);
        }

        // ── Red 2: Random bullshit go (hidden item cast + wall projectile warp) ──

        static bool IsTeleportItemBlockedInPortal(Unit caster, ItemId itemId)
        {
            if (itemId == ItemId.BlinkDagger || itemId == ItemId.MegaBlinkShroom
                || itemId == ItemId.VanishStep || itemId == ItemId.MegaShadowGuard
                || itemId == ItemId.Kaleidoscope)
                return true;
            if (itemId == ItemId.Bat && BatRecastModifier.Of(caster)?.CanRecastNow == true)
                return true;
            return false;
        }

        public bool CanCastItemWhileHidden(Simulation sim, Unit caster, ItemId itemId) =>
            Phase == BrunoZipperPhase.Hidden
            && BrunoTalents.HasRandomBullshitGo(caster)
            && !IsTeleportItemBlockedInPortal(caster, itemId);

        public bool TryGetHiddenItemCastOrigin(Simulation sim, Unit caster, Vector2 targetPoint, out Vector2 origin, out Vector2 defaultForward)
        {
            origin = default;
            defaultForward = caster != null ? caster.Facing : Vector2.UnitX;
            if (Phase != BrunoZipperPhase.Hidden || !BrunoTalents.HasRandomBullshitGo(caster))
                return false;

            if (Simulation.IsFinite(targetPoint) && targetPoint.LengthSquared() > 1e-4f)
                UpdateAimSelection(targetPoint, caster);

            var portal = ResolveSelectedExitPortal(out bool found, caster);
            if (!found && EntryPortalId <= 0)
                return false;

            origin = portal.Position;
            defaultForward = Simulation.SafeForwardOr(portal.Normal, defaultForward);
            return true;
        }

        public void OnHiddenItemCast(Simulation sim, Unit caster, ItemId itemId, Vector2 origin)
        {
            int pid = SelectedExitZipperId > 0 ? SelectedExitZipperId : Math.Max(0, ActiveZipperId);
            EmitCue(sim, caster, CueHiddenItemCast, origin, pid);
        }

        bool IProjectilePortalRedirectAbility.TryRedirectAllyProjectile(
            Simulation sim, Unit owner, Projectile projectile, Vector2 fromPos, Vector2 toPos, out Vector2 exitPos)
        {
            exitPos = default;
            if (sim == null || owner == null || projectile == null || projectile.PortalTeleported) return false;
            if (!BrunoTalents.HasRandomBullshitGo(owner) || portalCount < 2) return false;

            // Skip Bruno's own Q hook projectile (BrunoQ already has its dedicated portal-vector mechanic).
            if (projectile.SourceId == owner.Id && projectile.SourceItem == ItemId.None
                && projectile.AbilityIndex >= 0 && projectile.AbilityIndex < owner.abilities.Count
                && owner.abilities[projectile.AbilityIndex] is BrunoQ)
                return false;

            float touchR = BrunoTalents.RandomBullshitWallPortalTouchRadius + projectile.Params.Radius * 0.45f;
            float touchR2 = touchR * touchR;
            int entryIdx = -1;
            float bestDistSq = touchR2;

            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (!p.IsWall || p.IsMineSnapped) continue;
                // Do not immediately re-capture a projectile spawned inside this very wall portal (e.g. hidden item cast).
                if (projectile.Traveled < 36f && Vector2.DistanceSquared(fromPos, p.Position) <= 44f * 44f) continue;
                // Only catch projectiles moving into or alongside the wall portal face (not flying straight out of it).
                if (Vector2.Dot(projectile.Direction, p.Normal) >= 0.45f) continue;

                float dSurf = SegmentPointDistSq(fromPos, toPos, p.SurfacePosition);
                float dPos = SegmentPointDistSq(fromPos, toPos, p.Position);
                float d = Math.Min(dSurf, dPos);
                if (d <= bestDistSq)
                {
                    bestDistSq = d;
                    entryIdx = i;
                }
            }
            if (entryIdx < 0) return false;

            var entry = portals[entryIdx];
            BrunoZipperPortal exitPortal = default;
            bool foundExit = false;

            // If Bruno is hidden inside a portal, prefer the linked portal currently under his cursor (if different from entry).
            if (Phase == BrunoZipperPhase.Hidden && SelectedExitZipperId > 0 && SelectedExitZipperId != entry.Id
                && TryGetPortalById(SelectedExitZipperId, out var cursorPortal)
                && !cursorPortal.IsMineSnapped && CanTravelBetween(entry.Id, cursorPortal.Id, owner))
            {
                exitPortal = cursorPortal;
                foundExit = true;
            }
            else
            {
                float bestExitDistSq = float.PositiveInfinity;
                for (int i = 0; i < portalCount; i++)
                {
                    if (i == entryIdx) continue;
                    var cand = portals[i];
                    if (cand.IsMineSnapped || !CanTravelBetween(entry.Id, cand.Id, owner)) continue;
                    float d2 = Vector2.DistanceSquared(entry.Position, cand.Position);
                    if (d2 < bestExitDistSq)
                    {
                        bestExitDistSq = d2;
                        exitPortal = cand;
                        foundExit = true;
                    }
                }
            }

            if (!foundExit) return false;

            var candidateExit = exitPortal.Position + projectile.Direction * 14f;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(candidateExit.X, candidateExit.Y))
                candidateExit = exitPortal.Position;
            exitPos = candidateExit;

            EmitCue(sim, owner, CueProjectileWarpIn, entry.SurfacePosition, entry.Id);
            EmitCue(sim, owner, CueProjectileWarpOut, exitPortal.SurfacePosition, exitPortal.Id);
            return true;
        }

        static float SegmentPointDistSq(Vector2 a, Vector2 b, Vector2 pt)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 1e-6f) return Vector2.DistanceSquared(a, pt);
            float t = Math.Clamp(Vector2.Dot(pt - a, ab) / lenSq, 0f, 1f);
            var closest = a + ab * t;
            return Vector2.DistanceSquared(closest, pt);
        }

        // ── Yellow 2: Free taxi (allied heroes use portals on 20 s personal CD) ─

        public bool AcceptsAllyAttackMoveFallback(Unit owner) => BrunoTalents.HasFreeTaxi(owner);

        internal bool MatchesAllyPortalPoint(Vector2 point) => FindClickedPortalIndex(point) >= 0;

        public bool CanAllyInteract(Simulation sim, Unit owner, Unit ally)
        {
            if (sim == null || owner == null || !owner.IsAlive || portalCount <= 0 || !BrunoTalents.HasFreeTaxi(owner))
                return false;
            if (ally == null || ally == owner || !ally.IsAlive || ally.Kind != UnitKind.Hero || ally.Team != owner.Team)
                return false;
            var existing = BrunoAllyPortalModifier.Of(ally);
            if (existing != null && existing.Phase != BrunoAllyPortalPhase.Approaching)
                return false;
            return BrunoAllyPortalCooldownModifier.Of(ally) == null
                && !Simulation.IsEffectivelyStunned(ally)
                && !ally.IsAnchored && !ally.IsHiddenFromMap && !ally.IsHiddenByItem && !ally.IsComboProtected;
        }

        public float AllyInteractiveZoneDistanceSq(Simulation sim, Unit owner, Unit ally, Vector2 point)
        {
            if (!CanAllyInteract(sim, owner, ally)) return float.PositiveInfinity;
            float hitR2 = ClickRadius * ClickRadius;
            float best = float.PositiveInfinity;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float d = Math.Min(Vector2.DistanceSquared(point, p.Position), Vector2.DistanceSquared(point, p.SurfacePosition));
                if (d <= hitR2 && d < best) best = d;
            }
            return best;
        }

        public int GetAllyInteractiveZones(Simulation sim, Unit owner, Unit ally, Span<Vector4> zones)
        {
            if (!CanAllyInteract(sim, owner, ally) || portalCount <= 0) return 0;
            int written = 0;
            for (int i = 0; i < portalCount && written < zones.Length; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float zH = p.IsWall ? WallClickHeightUnits : 10f;
                zones[written++] = new Vector4(p.SurfacePosition.X, p.SurfacePosition.Y, zH, ClickRadius);
            }
            return written;
        }

        public bool TryAllyInteractGroundZone(Simulation sim, Unit owner, Unit ally, Vector2 point)
        {
            if (!CanAllyInteract(sim, owner, ally) || !Simulation.CanAct(ally)) return false;
            int idx = FindClickedPortalIndex(point);
            if (idx < 0) return false;
            var portal = portals[idx];

            ally.AttackWardId = -1;
            ally.AttackSwingRemaining = 0f;
            ally.ClearPendingCast();
            ally.ClearPendingItem();

            var mod = BrunoAllyPortalModifier.Of(ally);
            if (mod == null)
            {
                mod = new BrunoAllyPortalModifier { Parent = ally };
                ally.modifiers.Add(mod);
            }
            mod.Caster = owner;
            mod.Remaining = 10f;
            mod.ActivePortalId = portal.Id;
            mod.SelectedExitPortalId = portal.Id;
            mod.EntryPosition = portal.Position;
            mod.EntrySurfacePosition = portal.SurfacePosition;
            mod.EntryNormal = portal.Normal;
            mod.EntryIsWall = portal.IsWall;

            float distSq = Math.Min(
                Vector2.DistanceSquared(ally.Position, portal.Position),
                Vector2.DistanceSquared(ally.Position, portal.SurfacePosition));
            if (distSq <= EnterRange * EnterRange)
            {
                mod.BeginEntering(sim, ally, this, portal);
            }
            else
            {
                mod.Phase = BrunoAllyPortalPhase.Approaching;
                if (!sim.IssueMove(ally, portal.Position) || !ally.MoveTarget.HasValue)
                {
                    ally.modifiers.Remove(mod);
                    return false;
                }
            }
            return true;
        }

        internal int ResolveAllyExitPortalId(int activePortalId, Vector2 aimPoint, Unit owner = null)
        {
            if (portalCount <= 0) return activePortalId;
            int bestId = activePortalId;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                if (p.Id != activePortalId && !CanTravelBetween(activePortalId, p.Id, owner)) continue;
                float d = Math.Min(
                    Vector2.DistanceSquared(aimPoint, p.Position),
                    Vector2.DistanceSquared(aimPoint, p.SurfacePosition));
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    bestId = p.Id;
                }
            }
            return bestId;
        }

        internal void EmitAllyPortalCue(Simulation sim, Unit bruno, int cue, Vector2 pos, int portalId)
        {
            if (sim != null && bruno != null)
                EmitCue(sim, bruno, cue, pos, portalId);
        }

        void EjectAlliesFromPortal(Simulation sim, Unit bruno, int portalId, bool withHop, Vector2 hopDir = default)
        {
            if (sim == null || bruno == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var ally = sim.Units[i];
                var allyMod = BrunoAllyPortalModifier.Of(ally);
                if (allyMod == null || allyMod.Caster != bruno || allyMod.ActivePortalId != portalId) continue;
                if (allyMod.Phase == BrunoAllyPortalPhase.Hidden || allyMod.Phase == BrunoAllyPortalPhase.Entering)
                    allyMod.EmergencyEject(sim, ally, withHop: withHop, hopDir: hopDir);
                ally.modifiers.Remove(allyMod);
            }
        }

        void EjectAlliesFromAllPortals(Simulation sim, Unit bruno)
        {
            if (sim == null || bruno == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                var m = BrunoAllyPortalModifier.Of(u);
                if (m != null && m.Caster == bruno)
                {
                    if (m.Phase == BrunoAllyPortalPhase.Hidden)
                        m.EmergencyEject(sim, u, withHop: false);
                    u.modifiers.Remove(m);
                }
            }
        }

        // ── Yellow 3: Unzip your ass detonation cue ──────────────────────────

        internal void EmitZipperMarksDetonateCue(Simulation sim, Unit bruno, Unit victim, int stacks)
        {
            if (sim == null || bruno == null || victim == null) return;
            int idx = bruno.abilities.IndexOf(this);
            if (idx < 0) return;
            int packed = (CueZipperMarksDetonate << 10) | (Math.Clamp(stacks, 0, 7) << 7) | (victim.Id & 0x7F);
            sim.EmitEvent(bruno.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: packed);
        }

        // ── Yellow 4: ZIPPER MINE (F snaps portal on enemy standing on it) ───

        /// <summary>True when at least one eligible visible enemy is currently standing on portal <paramref name="portal"/>.</summary>
        public bool HasEnemyStandingOnPortal(Simulation sim, Unit caster, in BrunoZipperPortal portal)
        {
            if (sim == null || caster == null || portal.IsMineSnapped) return false;
            float r2 = BrunoTalents.ZipperMineTriggerRadius * BrunoTalents.ZipperMineTriggerRadius;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (!sim.IsVisibleTo(u, caster)) continue;
                if (!IsEnemyOnPortal(portal, u, r2)) continue;
                return true;
            }
            return false;
        }

        static bool IsEnemyOnPortal(in BrunoZipperPortal portal, Unit u, float r2)
        {
            if (portal.IsWall)
            {
                float side = Vector2.Dot(u.Position - portal.SurfacePosition, portal.Normal);
                if (side < -35f) return false;
            }
            float dPos = Vector2.DistanceSquared(u.Position, portal.Position);
            float dSurf = Vector2.DistanceSquared(u.Position, portal.SurfacePosition);
            return Math.Min(dPos, dSurf) <= r2;
        }

        public bool HasAnyZipperMineTarget(Simulation sim, Unit caster) =>
            FindZipperMinePortalIndex(sim, caster, default, anyPortalFallback: true) >= 0;

        internal int FindZipperMinePortalIndex(Simulation sim, Unit caster, Vector2 clickPoint, bool anyPortalFallback)
        {
            if (sim == null || caster == null || !BrunoTalents.HasZipperMine(caster) || portalCount <= 0)
                return -1;

            float clickR2 = BrunoTalents.ZipperMineClickRadius * BrunoTalents.ZipperMineClickRadius;
            int bestNearIdx = -1;
            float bestNearDistSq = clickR2;
            int bestAnyIdx = -1;
            float bestAnyDistSq = float.PositiveInfinity;

            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped || !HasEnemyStandingOnPortal(sim, caster, p)) continue;

                float dClick = Simulation.IsFinite(clickPoint)
                    ? Math.Min(Vector2.DistanceSquared(clickPoint, p.Position), Vector2.DistanceSquared(clickPoint, p.SurfacePosition))
                    : float.PositiveInfinity;
                if (dClick <= bestNearDistSq)
                {
                    bestNearDistSq = dClick;
                    bestNearIdx = i;
                }
                if (anyPortalFallback && dClick < bestAnyDistSq)
                {
                    bestAnyDistSq = dClick;
                    bestAnyIdx = i;
                }
            }

            if (bestNearIdx >= 0) return bestNearIdx;
            if (anyPortalFallback && bestAnyIdx >= 0) return bestAnyIdx;
            if (anyPortalFallback)
            {
                for (int i = 0; i < portalCount; i++)
                    if (!portals[i].IsMineSnapped && HasEnemyStandingOnPortal(sim, caster, portals[i]))
                        return i;
            }
            return -1;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (sim == null || caster == null || !caster.IsAlive)
                return false;

            bool hidden = Phase == BrunoZipperPhase.Hidden;
            bool hasMine = BrunoTalents.HasZipperMine(caster);
            bool hasOldOpezdal = BrunoTalents.HasOldOpezdalMemories(caster);
            if (!hasMine && !(hidden && hasOldOpezdal))
                return false;

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && !standCtrl.CanUseStandSkill(sim, caster, this))
            {
                handled = false;
                return hidden;
            }

            if (hasMine)
            {
                bool mineEligible = IsReady && Charges > 0 && !Simulation.IsEffectivelyStunned(caster) && !caster.IsSilenced
                    && (!hidden || !PendingHiddenPlacement);
                if (mineEligible && !hidden)
                {
                    if ((Phase != BrunoZipperPhase.None && Phase != BrunoZipperPhase.Approaching)
                        || !Simulation.CanAct(caster) || caster.IsHiddenByItem
                        || (BrunoQ.Of(caster)?.Phase ?? BrunoQPhase.None) != BrunoQPhase.None
                        || BrunoStandBarrier.IsHolding(caster) || BrunoCombo.Of(caster)?.IsControllingStand == true
                        || BrunoE.Of(caster)?.IsDashing == true
                        || (BrunoW.Of(caster)?.Phase ?? BrunoWPhase.None) is not (BrunoWPhase.None or BrunoWPhase.Approaching)
                        || (BrunoR.Of(caster)?.Phase ?? BrunoRPhase.None) != BrunoRPhase.None
                        || (BrunoT.Of(caster)?.Phase ?? BrunoTPhase.None) != BrunoTPhase.None
                        || (BrunoTArrivederci.Of(caster)?.Phase ?? BrunoArrivederciPhase.None) != BrunoArrivederciPhase.None)
                    {
                        mineEligible = false;
                    }
                }

                if (mineEligible)
                {
                    var aimPt = Simulation.IsFinite(target.Point) ? target.Point : (HasAimPoint ? AimPoint : caster.Position);
                    int portalIdx = FindZipperMinePortalIndex(sim, caster, aimPt, anyPortalFallback: hidden && !hasOldOpezdal);
                    if (portalIdx >= 0)
                    {
                        handled = true;
                        TriggerZipperMine(sim, caster, portalIdx);
                        return true;
                    }
                    if (hidden && !hasOldOpezdal)
                    {
                        handled = true;
                        return true;
                    }
                }
            }

            if (hidden && hasOldOpezdal)
            {
                handled = true;
                if (!IsReady || Charges <= 0 || PendingHiddenPlacement || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
                    return true;
                BeginHiddenPlacement(sim, caster, target);
                return true;
            }

            return false;
        }

        void TriggerZipperMine(Simulation sim, Unit caster, int portalIdx)
        {
            var portal = portals[portalIdx];
            SpendCastCharge(sim, caster);

            var ejectDir = Simulation.SafeForwardOr(portal.Normal, caster.Facing);

            // 1. Eject Bruno harmlessly if he is inside/entering this portal.
            bool brunoInPortal = (Phase == BrunoZipperPhase.Hidden && EntryPortalId == portal.Id)
                || (Phase == BrunoZipperPhase.Entering && ActiveZipperId == portal.Id);
            if (brunoInPortal)
            {
                var dest = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(caster, sim.SettleOnNav(portal.Position))
                    : sim.FindClearSpace(caster, portal.Position);
                caster.Position = dest;
                caster.LastTeleportTick = sim.Tick;
                caster.MoveTarget = null;
                caster.Knockback = null;
                ClearTransientPhase();
                if (caster.IsAlive && !caster.IsAnchored && !caster.IsComboProtected)
                {
                    sim.ApplyKnockback(caster, caster, ejectDir, BrunoTalents.ZipperMineEjectDistance,
                        BrunoTalents.ZipperMineEjectDuration, height: BrunoTalents.ZipperMineEjectHeight, isDirect: false, source: this);
                }
            }
            else if (Phase == BrunoZipperPhase.Approaching && ActiveZipperId == portal.Id)
            {
                ClearTransientPhase();
            }

            // 2. Eject any allied hero inside/entering this portal harmlessly (no damage, no stun).
            EjectAlliesFromPortal(sim, caster, portal.Id, withHop: true, hopDir: -ejectDir);

            // 3. Snap zipper shut on every eligible enemy standing on the portal (1.5 s waist-deep stun + magic dmg).
            float r2 = BrunoTalents.ZipperMineTriggerRadius * BrunoTalents.ZipperMineTriggerRadius;
            int lvl = Simulation.BoostCombatLevel(caster, BrunoTalents.ZipperMineCombatLevel, out int clampDelta);
            float dmg = caster.Agility * BrunoTalents.ZipperMineDamageAgiMult;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master) continue;
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (!IsEnemyOnPortal(portal, u, r2)) continue;

                var atkDir = Simulation.SafeDirection(portal.SurfacePosition, u.Position, ejectDir, out _);
                float estDmg = sim.EstimateHitDamage(caster, u, dmg, magical: true);
                var def = sim.ResolveDefense(u, lvl, atkDir, portal.SurfacePosition, canParry: false, out _,
                    blockedDamage: estDmg, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = dmg > 0f ? sim.ApplyMagicalDamage(caster, u, dmg, isDirect: false) : 0f;
                if (sim.WasHitCountered(caster, u, dealt) || !u.IsAlive) continue;

                if (CanTrapMineVictim(sim, caster, u, lvl) && sim.IsAuthority)
                {
                    var trap = sim.ApplyModifier<BrunoZipperMineModifier>(u, caster, BrunoTalents.ZipperMineStunDuration, isDirect: false);
                    if (trap != null)
                    {
                        trap.PortalId = portal.Id;
                        trap.PortalPosition = portal.SurfacePosition;
                        trap.TotalDuration = BrunoTalents.ZipperMineStunDuration;
                        sim.DisplaceUnit(u, this);
                        u.Position = portal.Position;
                        u.LastTeleportTick = sim.Tick;
                        u.MoveTarget = null;
                        u.Knockback = null;
                        u.AttackWardId = -1;
                        u.AttackSwingRemaining = 0f;
                    }
                }
            }

            // 4. Mark portal to vanish after the 1.5 s trap stun completes.
            portals[portalIdx] = new BrunoZipperPortal(
                portal.Id, portal.Position, portal.SurfacePosition, portal.Normal, portal.IsWall,
                closingRemaining: BrunoTalents.ZipperMineStunDuration);
            EmitCue(sim, caster, CueZipperMineSnap, portal.SurfacePosition, portal.Id);
        }

        static bool CanTrapMineVictim(Simulation sim, Unit caster, Unit target, int mineLevel)
        {
            if (target == null || !target.IsAlive || target.IsHiddenFromMap) return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored || target.IsProtected) return false;
            if (target.Casting != null && target.Casting.IsCombo) return false;
            if (Simulation.IgnoresActiveStun(target) || ReactionCharmModifier.IsStunGuarded(target)) return false;
            if (target.Dash is DashState d)
            {
                if (d.AbilityIndex >= 0 && d.AbilityIndex < target.abilities.Count)
                {
                    var dashAb = target.abilities[d.AbilityIndex];
                    if (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(target, d) || dashAb.DeflectsClashingAttacks(target, d))
                        return false;
                }
                if (d.Params.Level > mineLevel) return false;
            }
            return true;
        }

        // ── Talent snapshot helpers ──────────────────────────────────────────

        void WriteTalentSnapshot(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(EnterCharges, 0, 8));
            w.Write((byte)Math.Clamp(GrabBeatdownHitsDone, 0, 64));
            byte tFlags = 0;
            if (ExitPortalIsWall) tFlags |= 1 << 0;
            if (PendingHiddenPlacement) tFlags |= 1 << 1;
            if (Phase != BrunoZipperPhase.None) tFlags |= 1 << 2;
            if (PendingHiddenPlacement && HiddenPlacementTargetIsVector) tFlags |= 1 << 3;
            if (PendingHiddenPlacement && HiddenPlacementPreviewIsWall) tFlags |= 1 << 4;
            w.Write(tFlags);
            if (Phase != BrunoZipperPhase.None)
            {
                w.Write(ExitPortalPosition.X); w.Write(ExitPortalPosition.Y);
                w.Write(ExitPortalSurface.X); w.Write(ExitPortalSurface.Y);
                w.Write(ExitPortalNormal.X); w.Write(ExitPortalNormal.Y);
            }
            if (PendingHiddenPlacement)
            {
                w.Write(HiddenPlacementRemaining);
                w.Write(HiddenPlacementTotal);
                w.Write(HiddenPlacementTargetPoint.X); w.Write(HiddenPlacementTargetPoint.Y);
                w.Write(HiddenPlacementTargetAngle);
                w.Write(HiddenPlacementPreviewPos.X); w.Write(HiddenPlacementPreviewPos.Y);
                w.Write(HiddenPlacementPreviewNormal.X); w.Write(HiddenPlacementPreviewNormal.Y);
            }
        }

        void ReadTalentSnapshot(BinaryReader r)
        {
            byte enterCharges = r.ReadByte();
            byte beatHits = r.ReadByte();
            byte tFlags = r.ReadByte();
            if (enterCharges > 8 || beatHits > 64 || (tFlags & ~0x1F) != 0)
                throw new InvalidDataException("Bad BrunoD talent state.");

            Vector2 exitPos = default, exitSurf = default, exitNorm = Vector2.UnitX;
            if ((tFlags & (1 << 2)) != 0)
            {
                float px = r.ReadSingle(), py = r.ReadSingle();
                float sx = r.ReadSingle(), sy = r.ReadSingle();
                float nx = r.ReadSingle(), ny = r.ReadSingle();
                if (!float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(nx) || !float.IsFinite(ny))
                    throw new InvalidDataException("Bad BrunoD exit portal snapshot.");
                exitPos = new Vector2(px, py);
                exitSurf = new Vector2(sx, sy);
                exitNorm = Simulation.SafeForwardOr(new Vector2(nx, ny), Vector2.UnitX);
            }

            bool pending = (tFlags & (1 << 1)) != 0;
            float hpRem = 0f, hpTotal = 0f, hpAngle = 0f;
            Vector2 hpTarget = default, hpPreviewPos = default, hpPreviewNorm = Vector2.UnitX;
            if (pending)
            {
                hpRem = r.ReadSingle();
                hpTotal = r.ReadSingle();
                float tx = r.ReadSingle(), ty = r.ReadSingle();
                hpAngle = r.ReadSingle();
                float ppx = r.ReadSingle(), ppy = r.ReadSingle();
                float pnx = r.ReadSingle(), pny = r.ReadSingle();
                if (!(hpRem >= 0f && hpRem <= 15f)
                    || !(hpTotal >= 0f && hpTotal <= 15f)
                    || !float.IsFinite(tx) || !float.IsFinite(ty)
                    || !float.IsFinite(hpAngle)
                    || !float.IsFinite(ppx) || !float.IsFinite(ppy)
                    || !float.IsFinite(pnx) || !float.IsFinite(pny))
                    throw new InvalidDataException("Bad BrunoD hidden placement snapshot.");
                hpTarget = new Vector2(tx, ty);
                hpPreviewPos = new Vector2(ppx, ppy);
                hpPreviewNorm = Simulation.SafeForwardOr(new Vector2(pnx, pny), Vector2.UnitX);
            }
            else if ((tFlags & ((1 << 3) | (1 << 4))) != 0)
            {
                throw new InvalidDataException("Bad BrunoD hidden placement flags.");
            }

            EnterCharges = enterCharges;
            GrabBeatdownHitsDone = beatHits;
            ExitPortalIsWall = (tFlags & (1 << 0)) != 0;
            ExitPortalPosition = exitPos;
            ExitPortalSurface = exitSurf;
            ExitPortalNormal = exitNorm;
            PendingHiddenPlacement = pending;
            HiddenPlacementRemaining = hpRem;
            HiddenPlacementTotal = hpTotal;
            HiddenPlacementTargetPoint = hpTarget;
            HiddenPlacementTargetIsVector = pending && (tFlags & (1 << 3)) != 0;
            HiddenPlacementTargetAngle = hpAngle;
            HiddenPlacementPreviewPos = hpPreviewPos;
            HiddenPlacementPreviewIsWall = pending && (tFlags & (1 << 4)) != 0;
            HiddenPlacementPreviewNormal = hpPreviewNorm;
        }
    }
}
