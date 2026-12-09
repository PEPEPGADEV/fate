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

        Vector2 lastGrapplePreviewMouse;
        Vector3 lastGrapplePreviewCaster;
        float nextGrapplePreviewTime;

        void ClearGrapplePreview()
        {
            HasGrapplePreview = false;
            GrapplePreviewValid = false;
            HasGrappleCursorGround = false;
            nextGrapplePreviewTime = 0f;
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
            out bool from3DMesh)
        {
            anchorXY = default;
            anchorZ = 0f;
            worldHit = default;
            worldNormal = Vector3.up;
            from3DMesh = false;
            if (world == null || caster == null || grapple == null) return false;

            float maxRangeMeters = grapple.GrappleMaxRange(caster) * WorldScale.MetersPerUnit;
            var casterWorld = views != null && views.Drawn(caster.Id, out _) is Transform tr && tr != null
                ? tr.position
                : WorldScale.ToWorld(caster.Position);

            if (cam != null && MapWorld.Current != null)
            {
                var ray = cam.ScreenPointToRay(mousePos);
                bool hit = useSnap
                    ? MapWorld.Current.TryRayObstacleWithSnap(ray, casterWorld, maxRangeMeters, out worldHit, out worldNormal)
                    : MapWorld.Current.TryRayObstacle(ray, casterWorld, maxRangeMeters, out worldHit, out worldNormal);
                if (hit)
                {
                    anchorXY = WorldScale.ToSim(worldHit);
                    anchorZ = worldHit.y / WorldScale.MetersPerUnit;
                    from3DMesh = true;
                    return true;
                }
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
                // While airborne: clicking a NEW 3D obstacle chains like Spider-Man; open air dismounts toward cursor!
                bool hasCurrent = grapple.TryGetGrappleAnchor(caster, out var curAnchorXY, out _);
                if (ResolveGrappleAnchor(world, caster, grapple, mousePos, groundPoint, useSnap: true,
                    out var chainXY, out float chainZ, out _, out _, out bool chainFrom3D)
                    && (!hasCurrent || System.Numerics.Vector2.DistanceSquared(chainXY, curAnchorXY) > 110f * 110f))
                {
                    var chainOrder = chainFrom3D
                        ? Order.CastVector(abilityIndex, chainXY, chainZ)
                        : Order.Cast(abilityIndex, chainXY);
                    QueueCommandOrder(chainOrder.WithMaster(forMaster));
                    return true;
                }

                QueueCommandOrder(Order.Cast(abilityIndex, groundPoint).WithMaster(forMaster));
                return true;
            }

            if (ResolveGrappleAnchor(world, caster, grapple, mousePos, groundPoint, useSnap: true,
                out var anchorXY, out float anchorZ, out _, out _, out bool from3D))
            {
                var order = from3D
                    ? Order.CastVector(abilityIndex, anchorXY, anchorZ)
                    : Order.Cast(abilityIndex, anchorXY);
                QueueCommandOrder(order.WithMaster(forMaster));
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
                out _, out _, out var worldHit, out var worldNormal, out _))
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
    }
}
