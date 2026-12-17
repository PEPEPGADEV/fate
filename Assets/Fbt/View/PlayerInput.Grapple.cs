using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        internal bool HasGrapplePreview { get; private set; }
        internal Vector3 GrapplePreviewWorld { get; private set; }
        internal Vector3 GrapplePreviewNormal { get; private set; } = Vector3.up;
        internal bool GrapplePreviewValid { get; private set; }
        internal bool HasGrappleCursorGround { get; private set; }
        internal System.Numerics.Vector2 GrappleCursorGround { get; private set; }

        internal bool HasSurfacePreview { get; private set; }
        internal Vector3 SurfacePreviewWorld { get; private set; }
        internal Vector3 SurfacePreviewNormal { get; private set; } = Vector3.up;
        internal bool SurfacePreviewIsWall { get; private set; }
        internal System.Numerics.Vector2 SurfacePreviewEntrySim { get; private set; }

        Vector2 lastGrapplePreviewMouse;
        Vector3 lastGrapplePreviewCaster;
        float nextGrapplePreviewTime;

        Vector2 lastSurfacePreviewMouse;
        Vector3 lastSurfacePreviewCaster;
        Vector3 lastSurfacePreviewCamPos;
        Quaternion lastSurfacePreviewCamRot;
        Camera lastSurfacePreviewCam;
        ISurfaceAnchorAbility lastSurfacePreviewAbility;
        float nextSurfacePreviewTime;

        void ClearGrapplePreview()
        {
            HasGrapplePreview = false;
            GrapplePreviewValid = false;
            HasGrappleCursorGround = false;
            nextGrapplePreviewTime = 0f;
        }

        void ClearSurfacePreview()
        {
            HasSurfacePreview = false;
            SurfacePreviewIsWall = false;
            nextSurfacePreviewTime = 0f;
            lastSurfacePreviewAbility = null;
            lastSurfacePreviewCam = null;
        }

        bool TrySnapToPriorityAirPoints(
            Vector2 mousePos, System.Numerics.Vector2 groundPoint,
            System.ReadOnlySpan<System.Numerics.Vector3> airPoints, bool useSnap,
            out System.Numerics.Vector3 best)
        {
            best = default;
            if (airPoints.Length == 0) return false;
            Ray? camRay = cam != null ? cam.ScreenPointToRay(mousePos) : (Ray?)null;
            float bestScore = float.PositiveInfinity;
            int bestIdx = -1;
            float rayTol = useSnap ? 2.55f : 1.55f;
            float groundTolSq = useSnap ? 225f * 225f : 145f * 145f;
            for (int i = 0; i < airPoints.Length; i++)
            {
                var a = airPoints[i];
                var aXY = new System.Numerics.Vector2(a.X, a.Y);
                var aWorld = new Vector3(a.X * WorldScale.MetersPerUnit, a.Z * WorldScale.MetersPerUnit, a.Y * WorldScale.MetersPerUnit);
                bool matched = false;
                float score = float.PositiveInfinity;
                if (camRay.HasValue)
                {
                    var r = camRay.Value;
                    Vector3 toA = aWorld - r.origin;
                    float along = Vector3.Dot(toA, r.direction);
                    if (along > 0f)
                    {
                        float perp = Vector3.Cross(r.direction, toA).magnitude;
                        if (perp <= rayTol)
                        {
                            matched = true;
                            score = perp;
                        }
                    }
                }
                float gDistSq = System.Numerics.Vector2.DistanceSquared(groundPoint, aXY);
                if (gDistSq <= groundTolSq)
                {
                    matched = true;
                    float gScore = Mathf.Sqrt(gDistSq) * WorldScale.MetersPerUnit + 0.5f;
                    if (gScore < score) score = gScore;
                }
                if (matched && score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0) return false;
            best = airPoints[bestIdx];
            return true;
        }

        System.Numerics.Vector2 ResolvePriorityAirPointAim(
            Simulation world, Unit caster, IPriorityAirPointAbility airPoint,
            Vector2 mousePos, System.Numerics.Vector2 groundPoint)
        {
            if (world == null || caster == null || airPoint == null) return groundPoint;
            System.Span<System.Numerics.Vector3> pts = stackalloc System.Numerics.Vector3[8];
            int count = airPoint.GetPriorityAirPoints(world, caster, pts);
            if (count > 0 && TrySnapToPriorityAirPoints(mousePos, groundPoint, pts.Slice(0, count), useSnap: true, out var best))
                return new System.Numerics.Vector2(best.X, best.Y);
            return groundPoint;
        }

        bool ResolveGrappleAnchor(
            Simulation world,
            Unit caster,
            IGrappleAnchorAbility grapple,
            Vector2 mousePos,
            System.Numerics.Vector2 groundPoint,
            bool useSnap,
            out System.Numerics.Vector2 anchorXY,
            out float anchorZ,
            out Vector3 worldHit,
            out Vector3 worldNormal,
            out bool from3DMesh,
            out int anchorUnitId)
        {
            anchorXY = default;
            anchorZ = 0f;
            worldHit = default;
            worldNormal = Vector3.up;
            from3DMesh = false;
            anchorUnitId = -1;
            if (world == null || caster == null || grapple == null) return false;

            bool airOnly = grapple.OnlyPriorityAirAnchors(world, caster);

            // If grapple allows unit anchors (allies & enemies) and cursor directly hovers a valid unit, prefer it cleanly.
            if (!airOnly && grapple.CanGrappleUnits(caster))
            {
                int hovered = TargetUnderCursor(world, caster, mousePos, caster.Id);
                if (hovered >= 0
                    && grapple.ResolveUnitAnchor(world, caster, groundPoint, hovered, out anchorUnitId, out anchorXY, out anchorZ))
                {
                    worldHit = views != null && views.Drawn(anchorUnitId, out _) is Transform unitTr && unitTr != null
                        ? unitTr.position + Vector3.up * 1.05f
                        : new Vector3(anchorXY.X * WorldScale.MetersPerUnit, anchorZ * WorldScale.MetersPerUnit, anchorXY.Y * WorldScale.MetersPerUnit);
                    worldNormal = Vector3.up;
                    return true;
                }
            }

            float maxRangeMeters = grapple.GrappleMaxRange(caster) * WorldScale.MetersPerUnit;
            var casterWorld = views != null && views.Drawn(caster.Id, out _) is Transform tr && tr != null
                ? tr.position
                : WorldScale.ToWorld(caster.Position);

            // Priority elevated anchors (e.g. Q2-launched hovering airborne daggers): snap via 3D screen ray OR ground ring!
            System.Span<System.Numerics.Vector3> airAnchors = stackalloc System.Numerics.Vector3[8];
            int airCount = grapple.GetPriorityAirAnchors(world, caster, airAnchors);
            if (airCount > 0 && TrySnapToPriorityAirPoints(mousePos, groundPoint, airAnchors.Slice(0, airCount), useSnap, out var best))
            {
                anchorXY = new System.Numerics.Vector2(best.X, best.Y);
                anchorZ = best.Z;
                worldHit = new Vector3(best.X * WorldScale.MetersPerUnit, best.Z * WorldScale.MetersPerUnit, best.Y * WorldScale.MetersPerUnit);
                worldNormal = Vector3.up;
                from3DMesh = true;
                return true;
            }

            if (airOnly) return false;

            if (cam != null && MapWorld.Current != null)
            {
                var ray = cam.ScreenPointToRay(mousePos);
                Vector3 clickGroundWorld = WorldScale.ToWorld(groundPoint);
                bool hit = MapWorld.Current.TryFindHighestObstacleAtClick(ray, clickGroundWorld, casterWorld, maxRangeMeters, useSnap, out worldHit, out worldNormal);
                if (hit)
                {
                    anchorXY = WorldScale.ToSim(worldHit);
                    anchorZ = worldHit.y / WorldScale.MetersPerUnit;
                    from3DMesh = true;
                    return true;
                }
                if (TryResolveDynamicPropAnchor(world, caster, ray, maxRangeMeters, useSnap,
                    out anchorXY, out anchorZ, out worldHit, out worldNormal))
                {
                    from3DMesh = true;
                    return true;
                }
            }

            if (grapple.CanGrappleUnits(caster)
                && grapple.ResolveUnitAnchor(world, caster, groundPoint, -1, out anchorUnitId, out anchorXY, out anchorZ))
            {
                worldHit = views != null && views.Drawn(anchorUnitId, out _) is Transform unitTr && unitTr != null
                    ? unitTr.position + Vector3.up * 1.05f
                    : new Vector3(anchorXY.X * WorldScale.MetersPerUnit, anchorZ * WorldScale.MetersPerUnit, anchorXY.Y * WorldScale.MetersPerUnit);
                worldNormal = Vector3.up;
                return true;
            }

            if (grapple.ResolveFallbackAnchor(world, caster, groundPoint, out anchorXY, out anchorZ))
            {
                worldHit = new Vector3(
                    anchorXY.X * WorldScale.MetersPerUnit,
                    anchorZ * WorldScale.MetersPerUnit,
                    anchorXY.Y * WorldScale.MetersPerUnit);
                worldNormal = Vector3.up;
                return true;
            }
            return false;
        }

        static bool TryResolveDynamicPropAnchor(
            Simulation world,
            Unit caster,
            Ray ray,
            float maxRangeMeters,
            bool useSnap,
            out System.Numerics.Vector2 anchorXY,
            out float anchorZ,
            out Vector3 worldHit,
            out Vector3 worldNormal)
        {
            anchorXY = default;
            anchorZ = 0f;
            worldHit = default;
            worldNormal = Vector3.up;
            var dynProps = world?.DynamicProps;
            if (dynProps == null || dynProps.Count == 0 || caster == null) return false;

            float s = WorldScale.MetersPerUnit;
            float maxRangeUnits = maxRangeMeters / s + 65f;
            const float minRangeUnits = 70f;
            var nav = world.Nav;
            bool hasNav = nav != null && nav.IsLoaded;
            byte casterZone = hasNav ? nav.ZoneId(caster.Position.X, caster.Position.Y) : MapNavGrid.ZoneOutside;
            int casterSnowSlot = casterZone == MapNavGrid.ZoneSnow
                ? MapNavGrid.SnowArenaSlotOf(caster.Position.X, caster.Position.Y)
                : -1;

            Vector3 r0 = ray.origin;
            Vector3 rd = ray.direction.normalized;
            float bestPerp = float.PositiveInfinity;
            float bestTopY = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (hasNav && casterZone != MapNavGrid.ZoneOutside)
                {
                    byte pz = nav.ZoneId(dp.Position.X, dp.Position.Y);
                    if (pz != MapNavGrid.ZoneOutside && pz != casterZone) continue;
                    if (casterSnowSlot >= 0 && MapNavGrid.SnowArenaSlotOf(dp.Position.X, dp.Position.Y) != casterSnowSlot) continue;
                }

                float dCaster = System.Numerics.Vector2.Distance(caster.Position, dp.Position);
                if (dCaster < minRangeUnits || dCaster > maxRangeUnits) continue;

                float wx = dp.Position.X * s;
                float wz = dp.Position.Y * s;
                float gy = WorldScale.GroundY(wx, wz);
                float baseY = gy + dp.CurrentHeight * s;
                float hUnits = hasNav && dp.Id >= 0 && dp.Id < nav.PropCount
                    ? nav.Props[dp.Id].Height
                    : MapPropDef.DefaultHeight(dp.Kind);
                float topY = baseY + Mathf.Max(0.45f, hUnits * s);

                // Closest distance between camera ray and the prop's vertical 3D silhouette segment [baseY..topY].
                Vector3 a = new Vector3(wx, baseY, wz);
                Vector3 ab = new Vector3(0f, topY - baseY, 0f);
                float abLenSq = ab.y * ab.y;
                float dDotAb = rd.y * ab.y;
                float denom = abLenSq - dDotAb * dDotAb;
                Vector3 w0 = r0 - a;
                float tRay, tSeg;
                if (denom > 1e-5f)
                {
                    float b = Vector3.Dot(rd, w0);
                    float c = ab.y * w0.y;
                    tSeg = Mathf.Clamp((c - b * dDotAb) / denom, 0f, 1f);
                    tRay = Mathf.Max(0f, tSeg * dDotAb - b);
                }
                else
                {
                    tSeg = 0.5f;
                    tRay = Mathf.Max(0f, Vector3.Dot(a + ab * 0.5f - r0, rd));
                }
                if (tRay <= 0.1f) continue;

                Vector3 closestRay = r0 + rd * tRay;
                Vector3 closestSeg = new Vector3(wx, baseY + tSeg * ab.y, wz);
                float perp = (closestRay - closestSeg).magnitude;

                float silhouetteR = Mathf.Max(0.55f, dp.Radius * s * 1.15f);
                if (dp.Kind == MapPropKind.Tree && dp.IsUpright) silhouetteR += 0.55f;
                float tol = silhouetteR + (useSnap ? 0.85f : 0.40f);
                if (perp > tol) continue;

                if (!found || topY > bestTopY + 0.35f || (Mathf.Abs(topY - bestTopY) <= 0.35f && perp < bestPerp))
                {
                    found = true;
                    bestPerp = perp;
                    bestTopY = topY;
                    anchorXY = dp.Position;
                    anchorZ = topY / s;
                    worldHit = new Vector3(wx, topY, wz);
                    worldNormal = Vector3.up;
                }
            }
            return found;
        }

        bool TryCastGrappleAbility(
            Simulation world,
            Unit caster,
            int slot,
            int abilityIndex,
            IGrappleAnchorAbility grapple,
            System.Numerics.Vector2 groundPoint,
            Vector2 mousePos,
            bool forMaster)
        {
            if (grapple.IsGrappleActive(caster))
            {
                // While airborne: clicking a NEW 3D obstacle or unit chains like Spider-Man; open air dismounts toward cursor!
                bool hasCurrent = grapple.TryGetGrappleAnchor(caster, out var curAnchorXY, out _);
                if (ResolveGrappleAnchor(world, caster, grapple, mousePos, groundPoint, useSnap: true,
                    out var chainXY, out float chainZ, out _, out _, out bool chainFrom3D, out int chainUnitId)
                    && (chainUnitId >= 0 || !hasCurrent || System.Numerics.Vector2.DistanceSquared(chainXY, curAnchorXY) > 110f * 110f))
                {
                    var chainOrder = chainUnitId >= 0
                        ? Order.CastOn(abilityIndex, chainUnitId, chainXY)
                        : chainFrom3D
                            ? Order.CastVector(abilityIndex, chainXY, chainZ)
                            : Order.Cast(abilityIndex, chainXY);
                    QueueCommandOrder(chainOrder.WithMaster(forMaster));
                    if (chainUnitId >= 0 && views != null)
                        views.FlashOrderRing(chainUnitId, isEnemy: world.GetUnit(chainUnitId) is Unit cu && cu.Team != caster.Team);
                    return true;
                }

                QueueCommandOrder(Order.Cast(abilityIndex, groundPoint).WithMaster(forMaster));
                return true;
            }

            if (ResolveGrappleAnchor(world, caster, grapple, mousePos, groundPoint, useSnap: true,
                out var anchorXY, out float anchorZ, out _, out _, out bool from3D, out int targetUnitId))
            {
                var order = targetUnitId >= 0
                    ? Order.CastOn(abilityIndex, targetUnitId, anchorXY)
                    : from3D
                        ? Order.CastVector(abilityIndex, anchorXY, anchorZ)
                        : Order.Cast(abilityIndex, anchorXY);
                QueueCommandOrder(order.WithMaster(forMaster));
                if (targetUnitId >= 0 && views != null)
                    views.FlashOrderRing(targetUnitId, isEnemy: world.GetUnit(targetUnitId) is Unit tu && tu.Team != caster.Team);
                return true;
            }

            NotifyRejected(slot, "НЕТ ОПОРЫ");
            return false;
        }

        void UpdateGrapplePreviewOverlay(
            Simulation world,
            Unit caster,
            IReadOnlyList<int> slots,
            Vector2 mousePos,
            bool overWorld,
            bool worldInput,
            System.Numerics.Vector2 groundPoint,
            int aimSlot)
        {
            if (!overWorld || world == null || caster == null || !caster.IsAlive || slots == null)
            {
                ClearGrapplePreview();
                return;
            }

            IGrappleAnchorAbility grapple = null;
            bool explicitAim = false;
            int inspectSlot = aimSlot >= 0 ? aimSlot : HoveredSlot;
            if (inspectSlot >= 0 && inspectSlot < slots.Count && slots[inspectSlot] >= 0
                && world.ActiveForm(caster, slots[inspectSlot]) is IGrappleAnchorAbility aimedGrapple)
            {
                grapple = aimedGrapple;
                explicitAim = true;
            }

            // Only run 3D grapple preview when actively aiming W or currently airborne/swinging (zero idle CPU cost).
            if (grapple == null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] < 0) continue;
                    if (world.ActiveForm(caster, slots[i]) is IGrappleAnchorAbility g && g.IsGrappleActive(caster))
                    {
                        grapple = g;
                        break;
                    }
                }
            }

            if (grapple == null)
            {
                ClearGrapplePreview();
                return;
            }

            HasGrappleCursorGround = worldInput;
            GrappleCursorGround = groundPoint;

            var casterWorld = views != null && views.Drawn(caster.Id, out _) is Transform tr && tr != null
                ? tr.position
                : WorldScale.ToWorld(caster.Position);
            float now = Time.unscaledTime;
            if (HasGrapplePreview
                && now < nextGrapplePreviewTime
                && (mousePos - lastGrapplePreviewMouse).sqrMagnitude < 9f
                && (casterWorld - lastGrapplePreviewCaster).sqrMagnitude < 0.04f)
                return;

            lastGrapplePreviewMouse = mousePos;
            lastGrapplePreviewCaster = casterWorld;
            nextGrapplePreviewTime = now + (1f / 30f);

            if (ResolveGrappleAnchor(world, caster, grapple, mousePos, worldInput ? groundPoint : caster.Position, useSnap: false,
                out _, out _, out var worldHit, out var worldNormal, out _, out _))
            {
                HasGrapplePreview = true;
                GrapplePreviewWorld = worldHit;
                GrapplePreviewNormal = worldNormal;
                GrapplePreviewValid = true;
                return;
            }

            if (explicitAim && worldInput)
            {
                HasGrapplePreview = true;
                GrapplePreviewWorld = WorldScale.ToWorld(groundPoint) + Vector3.up * 0.12f;
                GrapplePreviewNormal = Vector3.up;
                GrapplePreviewValid = false;
                return;
            }

            ClearGrapplePreview();
        }

        bool TryResolveSurfaceWallHit(
            Simulation world,
            Unit caster,
            Ability ability,
            float maxRangeUnits,
            Vector2 mousePos,
            out System.Numerics.Vector2 wallSimPos,
            out float wallNormalAngle,
            out Vector3 worldHit,
            out Vector3 worldNormal)
        {
            wallSimPos = default;
            wallNormalAngle = 0f;
            worldHit = default;
            worldNormal = Vector3.up;
            if (caster == null || cam == null || MapWorld.Current == null) return false;

            var casterWorld = ability != null && ability.TryGetRangeOrigin(world, caster, out var customOrigin)
                ? WorldScale.ToWorld(customOrigin)
                : (views != null && views.Drawn(caster.Id, out _) is Transform tr && tr != null
                    ? tr.position
                    : WorldScale.ToWorld(caster.Position));
            float maxRangeMeters = Mathf.Max(1f, maxRangeUnits * WorldScale.MetersPerUnit);
            var ray = cam.ScreenPointToRay(mousePos);
            if (!MapWorld.Current.TryRayObstacle(ray, casterWorld, maxRangeMeters, out var hit, out var nrm))
                return false;

            // If cursor hovered a building's sloped roof/overhang instead of its facade, shoot horizontally from Bruno
            // at chest height to cleanly hit the building's true front exterior wall instead of falling back to jagged nav cells.
            if (Mathf.Abs(nrm.y) >= 0.48f)
            {
                Vector3 toRoof = new Vector3(hit.x - casterWorld.x, 0f, hit.z - casterWorld.z);
                if (toRoof.sqrMagnitude < 0.25f) return false;
                float cNavG = WorldScale.GroundY(casterWorld.x, casterWorld.z);
                float cGroundY = MapWorld.Current.TrySampleVisualGroundY(casterWorld.x, casterWorld.z, cNavG, out float cVisG) ? cVisG : cNavG;
                var horizRay = new Ray(new Vector3(casterWorld.x, cGroundY + 1.12f, casterWorld.z), toRoof.normalized);
                if (!MapWorld.Current.TryRayObstacle(horizRay, casterWorld, maxRangeMeters, out hit, out nrm))
                    return false;
                if (Mathf.Abs(nrm.y) >= 0.48f)
                    return false;
            }

            // Enforce exact core cast range (TryRayObstacle allows +0.65 m slack for grapples).
            Vector2 toHit = new Vector2(hit.x - casterWorld.x, hit.z - casterWorld.z);
            float horizDistSq = toHit.sqrMagnitude;
            if (horizDistSq < 0.16f || horizDistSq > maxRangeMeters * maxRangeMeters)
                return false;

            var horizN = new Vector2(nrm.x, nrm.z);
            if (horizN.sqrMagnitude < 1e-4f) return false;
            horizN.Normalize();

            // Wall face must actually face toward Bruno (never back-facing or edge-on sideways cheeks).
            if (Vector2.Dot(horizN, toHit / Mathf.Sqrt(horizDistSq)) > -0.25f)
                return false;

            float sx = hit.x + horizN.x * 0.55f;
            float sz = hit.z + horizN.y * 0.55f;
            float navG = WorldScale.GroundY(sx, sz);
            float groundY = MapWorld.Current.TrySampleVisualGroundY(sx, sz, navG, out float visG) ? visG : navG;
            float relY = hit.y - groundY;
            if (relY < 0.12f || relY > 4.2f)
                return false;

            // Reject thin poles, lampposts, tree trunks, narrow pillars, and balcony side cheeks; snap flat onto the real facade!
            if (!MapWorld.Current.TryValidateFlatWallFace(hit, new Vector3(horizN.x, 0f, horizN.y), groundY, 0.42f, out var flatHit, out var flatN))
                return false;

            Vector2 snappedToHit = new Vector2(flatHit.x - casterWorld.x, flatHit.z - casterWorld.z);
            if (snappedToHit.sqrMagnitude > maxRangeMeters * maxRangeMeters)
                return false;

            wallSimPos = WorldScale.ToSim(flatHit);
            wallNormalAngle = Mathf.Atan2(flatN.z, flatN.x);
            worldHit = new Vector3(flatHit.x, groundY + 1.12f, flatHit.z);
            worldNormal = new Vector3(flatN.x, 0f, flatN.z);
            return true;
        }

        bool TryCastSurfaceAnchorAbility(
            Simulation world,
            Unit caster,
            int abilityIndex,
            ISurfaceAnchorAbility surfaceAnchor,
            System.Numerics.Vector2 groundPoint,
            Vector2 mousePos,
            bool forMaster)
        {
            float range = surfaceAnchor.SurfaceMaxRange(caster);
            var active = surfaceAnchor as Ability;
            if (surfaceAnchor.WantsSurfacePreview(caster)
                && TryResolveSurfaceWallHit(world, caster, active, range, mousePos, out var wallSimPos, out float wallAngle, out _, out _))
            {
                QueueCommandOrder(Order.CastVector(abilityIndex, wallSimPos, wallAngle).WithMaster(forMaster));
                return true;
            }
            QueueCommandOrder(Order.Cast(abilityIndex, groundPoint).WithMaster(forMaster));
            return true;
        }

        void UpdateSurfacePreviewOverlay(
            Simulation world,
            Unit caster,
            IReadOnlyList<int> slots,
            Vector2 mousePos,
            bool overWorld,
            bool worldInput,
            System.Numerics.Vector2 groundPoint,
            int aimSlot)
        {
            if (!overWorld || world == null || caster == null || !caster.IsAlive || slots == null)
            {
                ClearSurfacePreview();
                return;
            }
            int inspectSlot = aimSlot >= 0 ? aimSlot : -1;
            if (inspectSlot < 0 || inspectSlot >= slots.Count || slots[inspectSlot] < 0
                || !(world.ActiveForm(caster, slots[inspectSlot]) is ISurfaceAnchorAbility surface)
                || !surface.WantsSurfacePreview(caster))
            {
                ClearSurfacePreview();
                return;
            }
            var active = surface as Ability;
            var casterWorld = active != null && active.TryGetRangeOrigin(world, caster, out var rangeOrigin)
                ? WorldScale.ToWorld(rangeOrigin)
                : (views != null && views.Drawn(caster.Id, out _) is Transform tr && tr != null
                    ? tr.position
                    : WorldScale.ToWorld(caster.Position));
            var camTr = cam != null ? cam.transform : null;
            bool sameCam = lastSurfacePreviewCam == cam
                && (camTr == null || SameCameraTransform(camTr, lastSurfacePreviewCamPos, lastSurfacePreviewCamRot));
            float now = Time.unscaledTime;
            if (HasSurfacePreview
                && ReferenceEquals(surface, lastSurfacePreviewAbility)
                && now < nextSurfacePreviewTime
                && sameCam
                && (mousePos - lastSurfacePreviewMouse).sqrMagnitude < 9f
                && (casterWorld - lastSurfacePreviewCaster).sqrMagnitude < 0.04f)
                return;

            lastSurfacePreviewAbility = surface;
            lastSurfacePreviewMouse = mousePos;
            lastSurfacePreviewCaster = casterWorld;
            lastSurfacePreviewCam = cam;
            if (camTr != null)
            {
                lastSurfacePreviewCamPos = camTr.position;
                lastSurfacePreviewCamRot = camTr.rotation;
            }
            nextSurfacePreviewTime = now + (1f / 30f);

            float range = surface.SurfaceMaxRange(caster);
            if (TryResolveSurfaceWallHit(world, caster, active, range, mousePos, out var wallSimPos, out _, out var wallHit, out var wallNrm))
            {
                HasSurfacePreview = true;
                SurfacePreviewWorld = wallHit;
                SurfacePreviewNormal = wallNrm;
                SurfacePreviewIsWall = true;
                SurfacePreviewEntrySim = wallSimPos + new System.Numerics.Vector2(wallNrm.x, wallNrm.z) * 48f;
                return;
            }
            if (worldInput)
            {
                var origin = active != null && active.TryGetRangeOrigin(world, caster, out var customOrigin)
                    ? customOrigin
                    : caster.Position;
                var dir = Simulation.SafeDirection(origin, groundPoint, caster.Facing, out double rawDist);
                float dist = (float)System.Math.Min(rawDist, range);
                var clamped = dist > 1e-3f ? origin + dir * dist : origin + dir * 120f;
                Vector3 w = WorldScale.ToWorld(clamped);
                if (MapWorld.Current != null && MapWorld.Current.TrySampleVisualGroundY(w.x, w.z, w.y, out float visY))
                    w.y = visY;
                HasSurfacePreview = true;
                SurfacePreviewWorld = w;
                SurfacePreviewNormal = Vector3.up;
                SurfacePreviewIsWall = false;
                SurfacePreviewEntrySim = clamped;
                return;
            }
            ClearSurfacePreview();
        }
    }
}
