using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        const float VectorHoldDelaySeconds = 0.16f;
        const float VectorDragPixels = 32f;
        const float VectorUnitDragPixels = 14f;
        const float VectorPassThroughDragPixels = 44f;
        const float VectorSteerMinSimDist = 36f;
        const float VectorPassThroughDragNormalDot = 0.15f;
        const float VectorBounceNormalDot = 0.08f;

        int vectorSlot = -1;
        int vectorKeySlot = -1;
        int vectorAbilityIndex = -1;
        int vectorUnitTargetId = -1;
        bool vectorMouseDrag;
        bool vectorEngaged;
        bool vectorAnchorHitWall;
        float vectorPressTime;
        Vector2 vectorStartMouse;
        System.Numerics.Vector2 vectorAnchorPoint;
        bool vectorPreviewHasBounce;
        System.Numerics.Vector2 vectorPreviewBouncePoint;
        float vectorPreviewRingRadius;

        bool IsVectorAiming => vectorSlot >= 0;
        bool HasVectorRoutePreview => vectorPreviewHasBounce || (vectorSlot >= 0 && vectorEngaged);
        internal bool IsVectorAimingAbility(int abilityIndex) =>
            vectorSlot >= 0 && vectorAbilityIndex == abilityIndex && vectorEngaged;

        internal bool TryGetVectorAnchorPoint(out System.Numerics.Vector2 anchor)
        {
            anchor = vectorAnchorPoint;
            return vectorSlot >= 0 && vectorEngaged;
        }

        bool TryGetVectorBouncePoint(out System.Numerics.Vector2 bouncePoint, out float ringRadius)
        {
            bouncePoint = vectorPreviewBouncePoint;
            ringRadius = vectorPreviewRingRadius > 0f ? vectorPreviewRingRadius : 52f;
            return vectorPreviewHasBounce;
        }

        void CancelVectorAim()
        {
            bool had = vectorSlot >= 0 || vectorPreviewHasBounce;
            vectorSlot = -1;
            vectorKeySlot = -1;
            vectorAbilityIndex = -1;
            vectorUnitTargetId = -1;
            vectorMouseDrag = false;
            vectorEngaged = false;
            vectorAnchorHitWall = false;
            vectorPreviewHasBounce = false;
            vectorPreviewRingRadius = 0f;
            if (had && hud != null)
            {
                hud.ClearDashRoute();
                hud.ClearVectorFanPreview();
            }
        }

        bool TryBeginVectorKeyHold(Simulation world, Unit commandHero, Unit controlled, IReadOnlyList<int> slots,
            int slot, int keySlot, int abilityIndex, Ability active, InputBind bind, CastMode mode,
            bool comboFlight, bool forMaster, System.Numerics.Vector2 castPoint, Vector2 mousePos,
            Keyboard keyboard, Mouse mouse)
        {
            if (forMaster || comboFlight || mode == CastMode.Normal || bind.UsesWheel) return false;
            if (controlled == null || controlled.Casting != null) return false;

            if (active is IUnitVectorTargetAbility uv)
            {
                if (!ValidateSlotBeforeAim(world, commandHero, controlled, abilityIndex, active, slot)) return true;
                if (!uv.CanUnitVectorCast(world, controlled)) return false;

                int targetId = TargetUnderCursorForAbility(world, commandHero, controlled, active, mousePos);
                var unitTarget = targetId >= 0 ? world.GetUnit(targetId) : null;
                if (unitTarget == null || !active.IsValidTarget(world, controlled, CastTarget.On(unitTarget)))
                {
                    NotifyRejected(slot, "НЕТ ЦЕЛИ");
                    return true;
                }
                if (world.IsAbilityCastBlockedByModifiers(controlled, active, CastTarget.On(unitTarget), out string blockReason))
                {
                    NotifyRejected(slot, blockReason);
                    return true;
                }

                if (bind.BaseWasReleasedThisFrame(keyboard, mouse) || !IsBaseBindHeld(bind, keyboard, mouse))
                {
                    CancelVectorAim();
                    if (uv.ComputeUnitVectorRoute(world, controlled, unitTarget, castPoint, hasDrag: false, out var sPt, out var ePt, out _))
                    {
                        var dir = ePt - sPt;
                        float angle = dir.LengthSquared() > 1e-4f ? MathF.Atan2(dir.Y, dir.X) : 0f;
                        QueueCommandOrder(Order.CastUnitVector(abilityIndex, targetId, ePt, angle));
                        if (views != null) views.FlashOrderRing(targetId, isEnemy: commandHero.IsSkillOpponent(unitTarget));
                    }
                    return true;
                }

                ClearReadOnlyInspect();
                StartUnitVectorHold(slot, keySlot, abilityIndex, targetId, mouseDrag: false, unitTarget.Position, mousePos);
                return true;
            }

            if (!(active is IVectorBounceAbility vb) || !vb.CanVectorCast(controlled)) return false;
            if (vb.VectorPreviewStartsAtHit && !vb.ComputeVectorRoute(world, controlled, castPoint, null, out _, out _, out _))
                return false;
            if (!ValidateSlotBeforeAim(world, commandHero, controlled, abilityIndex, active, slot)) return true;

            if (bind.BaseWasReleasedThisFrame(keyboard, mouse) || !IsBaseBindHeld(bind, keyboard, mouse))
            {
                CancelVectorAim();
                aimingW = -1;
                armedItemSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
                attackReleaseArmed = false;
                TryCastSlot(world, commandHero, controlled, slots, slot, castPoint, mousePos, comboFlight, forMaster);
                return true;
            }

            ClearReadOnlyInspect();
            StartVectorHold(world, controlled, slot, keySlot, abilityIndex, mouseDrag: false, castPoint, mousePos, vb);
            return true;
        }

        bool TryBeginVectorMouseDrag(Simulation world, Unit commandHero, Unit controlled, IReadOnlyList<int> slots,
            int slot, System.Numerics.Vector2 point, Vector2 mousePos, bool comboFlight, bool forMaster, Mouse mouse)
        {
            if (forMaster || comboFlight || controlled == null || controlled.Casting != null || slot < 0 || slot >= slots.Count || slots[slot] < 0)
                return false;
            int index = slots[slot];
            if (!world.IsSlotVisible(controlled, index)) return false;
            var active = world.ActiveForm(controlled, index);

            if (active is IUnitVectorTargetAbility uv)
            {
                if (!ValidateSlotBeforeAim(world, commandHero, controlled, index, active, slot))
                {
                    armedSlot = -1;
                    return true;
                }
                if (!uv.CanUnitVectorCast(world, controlled)) return false;

                int targetId = TargetUnderCursorForAbility(world, commandHero, controlled, active, mousePos);
                var unitTarget = targetId >= 0 ? world.GetUnit(targetId) : null;
                if (unitTarget == null || !active.IsValidTarget(world, controlled, CastTarget.On(unitTarget)))
                {
                    NotifyRejected(slot, "НЕТ ЦЕЛИ");
                    return true;
                }
                if (world.IsAbilityCastBlockedByModifiers(controlled, active, CastTarget.On(unitTarget), out string blockReason))
                {
                    NotifyRejected(slot, blockReason);
                    return true;
                }
                if (mouse == null || mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
                {
                    if (uv.ComputeUnitVectorRoute(world, controlled, unitTarget, point, hasDrag: false, out var sPt, out var ePt, out _))
                    {
                        var dir = ePt - sPt;
                        float angle = dir.LengthSquared() > 1e-4f ? MathF.Atan2(dir.Y, dir.X) : 0f;
                        QueueCommandOrder(Order.CastUnitVector(index, targetId, ePt, angle));
                        if (views != null) views.FlashOrderRing(targetId, isEnemy: commandHero.IsSkillOpponent(unitTarget));
                    }
                    return true;
                }
                ClearReadOnlyInspect();
                StartUnitVectorHold(slot, slot, index, targetId, mouseDrag: true, unitTarget.Position, mousePos);
                return true;
            }

            if (!(active is IVectorBounceAbility vb) || !vb.CanVectorCast(controlled))
                return false;
            if (vb.VectorPreviewStartsAtHit && !vb.ComputeVectorRoute(world, controlled, point, null, out _, out _, out _))
                return false;
            if (!ValidateSlotBeforeAim(world, commandHero, controlled, index, active, slot))
            {
                armedSlot = -1;
                return true;
            }
            if (mouse == null || mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
                return false;
            ClearReadOnlyInspect();
            StartVectorHold(world, controlled, slot, slot, index, mouseDrag: true, point, mousePos, vb);
            return true;
        }

        void StartUnitVectorHold(int slot, int keySlot, int abilityIndex, int targetUnitId,
            bool mouseDrag, System.Numerics.Vector2 anchorPoint, Vector2 mousePos)
        {
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimKeySlot = -1;
            releaseAimItemSlot = -1;
            releaseAimItemKeySlot = -1;
            attackArmed = false;
            attackReleaseArmed = false;
            aimingW = -1;

            vectorSlot = slot;
            vectorKeySlot = keySlot;
            vectorAbilityIndex = abilityIndex;
            vectorUnitTargetId = targetUnitId;
            vectorMouseDrag = mouseDrag;
            vectorEngaged = true;
            vectorAnchorHitWall = true;
            vectorPressTime = Time.unscaledTime;
            vectorStartMouse = mousePos;
            vectorAnchorPoint = anchorPoint;
        }

        void StartVectorHold(Simulation world, Unit controlled, int slot, int keySlot, int abilityIndex,
            bool mouseDrag, System.Numerics.Vector2 castPoint, Vector2 mousePos, IVectorBounceAbility vb)
        {
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimKeySlot = -1;
            releaseAimItemSlot = -1;
            releaseAimItemKeySlot = -1;
            attackArmed = false;
            attackReleaseArmed = false;
            aimingW = -1;

            vectorSlot = slot;
            vectorKeySlot = keySlot;
            vectorAbilityIndex = abilityIndex;
            vectorUnitTargetId = -1;
            vectorMouseDrag = mouseDrag;
            vectorEngaged = false;
            vectorPressTime = Time.unscaledTime;
            vectorStartMouse = mousePos;
            vectorAnchorPoint = castPoint;
            vectorAnchorHitWall = vb.AlwaysEngagesVector || vb.ComputeVectorRoute(world, controlled, castPoint, null, out _, out _, out _);
            if (vectorAnchorHitWall && vb.VectorPreviewStartsAtHit)
                vectorEngaged = true;
        }

        void UpdateVectorAimAndPreview(Simulation world, Unit commandHero, Unit controlled, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse, bool combatActive, bool worldInput,
            System.Numerics.Vector2 castPoint, Vector2 mousePos, bool comboFlight, bool forMaster)
        {
            vectorPreviewHasBounce = false;
            vectorPreviewRingRadius = 0f;
            if (!combatActive || forMaster || comboFlight || world == null || controlled == null || !controlled.IsAlive || IsHardStunned(controlled))
            {
                if (vectorSlot >= 0) CancelVectorAim();
                return;
            }

            if (vectorSlot >= 0 && vectorUnitTargetId >= 0)
            {
                if (controlled.Casting != null || vectorAbilityIndex < 0 || vectorAbilityIndex >= controlled.Abilities.Count)
                {
                    CancelVectorAim();
                    return;
                }
                var activeAb = world.ActiveForm(controlled, vectorAbilityIndex);
                var anchorUnit = world.GetUnit(vectorUnitTargetId);
                if (!(activeAb is IUnitVectorTargetAbility uv) || !uv.CanUnitVectorCast(world, controlled)
                    || anchorUnit == null || !activeAb.IsValidTarget(world, controlled, CastTarget.On(anchorUnit)))
                {
                    CancelVectorAim();
                    return;
                }

                bool released;
                bool stillHeld;
                if (vectorMouseDrag)
                {
                    released = mouse != null && mouse.leftButton.wasReleasedThisFrame;
                    stillHeld = mouse != null && mouse.leftButton.isPressed;
                }
                else
                {
                    var heldBind = settings.GetSlotBind(vectorKeySlot >= 0 ? vectorKeySlot : vectorSlot);
                    released = heldBind.BaseWasReleasedThisFrame(keyboard, mouse);
                    stillHeld = IsBaseBindHeld(heldBind, keyboard, mouse);
                }

                float dragSq = (mousePos - vectorStartMouse).sqrMagnitude;
                bool hasDrag = worldInput && dragSq >= VectorUnitDragPixels * VectorUnitDragPixels;
                bool hasRoute = uv.ComputeUnitVectorRoute(world, controlled, anchorUnit, castPoint, hasDrag,
                    out var startPt, out var endPt, out float impactRadius);
                vectorAnchorPoint = startPt;

                if (released)
                {
                    int slot = vectorSlot;
                    int index = vectorAbilityIndex;
                    int targetId = vectorUnitTargetId;
                    CancelVectorAim();

                    if (hasRoute)
                    {
                        var dir = endPt - startPt;
                        float finalAngle = dir.LengthSquared() > 1e-4f ? MathF.Atan2(dir.Y, dir.X) : 0f;
                        var castOrder = Order.CastUnitVector(index, targetId, endPt, finalAngle);
                        if (world.IsAbilityCastBlockedByModifiers(controlled, activeAb, CastTarget.On(anchorUnit), out string blockReason))
                        {
                            NotifyRejected(slot, blockReason);
                            return;
                        }
                        QueueCommandOrder(castOrder);
                        if (views != null) views.FlashOrderRing(targetId, isEnemy: commandHero.IsSkillOpponent(anchorUnit));
                    }
                    return;
                }

                if (!stillHeld)
                {
                    CancelVectorAim();
                    return;
                }

                if (hasRoute && hud != null)
                {
                    hud.ClearVectorFanPreview();
                    Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                    route[0] = endPt;
                    hud.ShowDashRoute(startPt, route);
                    vectorPreviewHasBounce = true;
                    vectorPreviewBouncePoint = endPt;
                    vectorPreviewRingRadius = impactRadius > 0f ? impactRadius : 52f;
                }
                return;
            }

            if (vectorSlot >= 0)
            {
                if (controlled.Casting != null || vectorAbilityIndex < 0 || vectorAbilityIndex >= controlled.Abilities.Count
                    || !(world.ActiveForm(controlled, vectorAbilityIndex) is IVectorBounceAbility vb) || !vb.CanVectorCast(controlled))
                {
                    CancelVectorAim();
                    return;
                }

                bool released;
                bool stillHeld;
                if (vectorMouseDrag)
                {
                    released = mouse != null && mouse.leftButton.wasReleasedThisFrame;
                    stillHeld = mouse != null && mouse.leftButton.isPressed;
                }
                else
                {
                    var heldBind = settings.GetSlotBind(vectorKeySlot >= 0 ? vectorKeySlot : vectorSlot);
                    released = heldBind.BaseWasReleasedThisFrame(keyboard, mouse);
                    stillHeld = IsBaseBindHeld(heldBind, keyboard, mouse);
                }

                bool passesThrough = vb.PassesThroughTerrain(controlled);
                float dragSq = (mousePos - vectorStartMouse).sqrMagnitude;
                if (!vectorEngaged)
                {
                    bool heldLong = (Time.unscaledTime - vectorPressTime) >= VectorHoldDelaySeconds;
                    float engageDrag = passesThrough ? VectorPassThroughDragPixels : VectorDragPixels;
                    bool dragged = dragSq >= engageDrag * engageDrag;
                    if (heldLong || dragged) vectorEngaged = true;
                }

                if (!passesThrough && vectorEngaged && !vectorAnchorHitWall)
                {
                    vectorAnchorPoint = castPoint;
                    if (vb.ComputeVectorRoute(world, controlled, castPoint, null, out _, out _, out _))
                        vectorAnchorHitWall = true;
                }

                bool hasBouncePreview = false;
                System.Numerics.Vector2 bounceHit = default, bounceEnd = default;
                if (vectorEngaged && vectorAnchorHitWall)
                {
                    hasBouncePreview = passesThrough
                        ? TryComputePassThroughBounceRoute(world, controlled, vb, vectorAnchorPoint, castPoint, dragSq, out bounceHit, out bounceEnd)
                        : TryComputePreviewRoute(world, controlled, vb, vectorAnchorPoint, castPoint, dragSq, out bounceHit, out bounceEnd);
                }

                if (released)
                {
                    int slot = vectorSlot;
                    int index = vectorAbilityIndex;
                    var anchor = vectorAnchorPoint;
                    bool hadStartAtHitDrag = !passesThrough && vb.VectorPreviewStartsAtHit
                        && dragSq >= VectorUnitDragPixels * VectorUnitDragPixels;
                    bool treatAsTap = !passesThrough && vb.AlwaysEngagesVector && vb.VectorPreviewStartsAtHit && !hadStartAtHitDrag;
                    CancelVectorAim();

                    if (hasBouncePreview && !treatAsTap)
                    {
                        var d2 = bounceEnd - bounceHit;
                        float finalAngle = d2.LengthSquared() > 1e-4f ? MathF.Atan2(d2.Y, d2.X) : 0f;
                        QueueCommandOrder(Order.CastVector(index, anchor, finalAngle));
                    }
                    else
                    {
                        TryCastSlot(world, commandHero, controlled, slots, slot, anchor, mousePos, comboFlight, forMaster);
                    }
                    return;
                }

                if (!stillHeld)
                {
                    CancelVectorAim();
                    return;
                }

                if (vectorEngaged && hud != null)
                {
                    var ab = world.ActiveForm(controlled, vectorAbilityIndex);
                    var originPos = DrawnSimPos(controlled);
                    if (hasBouncePreview)
                    {
                        if (vb.TryGetVectorFanPreview(controlled, out int rayCount, out float spreadDeg, out float rayLen))
                        {
                            Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                            route[0] = bounceHit;
                            hud.ShowDashRoute(originPos, route);
                            var fanDir = Simulation.SafeDirection(bounceHit, bounceEnd, controlled.Facing, out _);
                            hud.ShowVectorFanPreview(bounceHit, fanDir, rayCount, spreadDeg, rayLen, new Color(1.00f, 0.72f, 0.24f, 0.94f));
                        }
                        else if (vb.VectorPreviewStartsAtHit)
                        {
                            hud.ClearVectorFanPreview();
                            Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                            route[0] = bounceEnd;
                            hud.ShowDashRoute(bounceHit, route);
                        }
                        else
                        {
                            hud.ClearVectorFanPreview();
                            Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[2];
                            route[0] = bounceHit;
                            route[1] = bounceEnd;
                            hud.ShowDashRoute(originPos, route);
                        }
                        vectorPreviewHasBounce = true;
                        vectorPreviewBouncePoint = bounceHit;
                        vectorPreviewRingRadius = 52f;
                    }
                    else
                    {
                        hud.ClearVectorFanPreview();
                        float range = ab.RangeHintFor(controlled);
                        var dir = Simulation.SafeDirection(originPos, castPoint, controlled.Facing, out _);
                        Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                        route[0] = originPos + dir * (range > 0f ? range : 1200f);
                        hud.ShowDashRoute(originPos, route);
                    }
                }
                return;
            }

            // While charging/winding up a unit-vector-targeted ability, keep displaying its locked throw route + landing AoE.
            if (hud != null && controlled.Casting is IUnitVectorTargetAbility activeUv && controlled.CastTarget.Unit != null
                && activeUv.ComputeLockedUnitVectorRoute(world, controlled, controlled.CastTarget, out var lockedStart, out var lockedEnd, out float lockedImpactRadius))
            {
                hud.ClearVectorFanPreview();
                Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                route[0] = lockedEnd;
                hud.ShowDashRoute(lockedStart, route);
                vectorPreviewHasBounce = true;
                vectorPreviewBouncePoint = lockedEnd;
                vectorPreviewRingRadius = lockedImpactRadius > 0f ? lockedImpactRadius : 52f;
            }
            // While charging/winding up a point-vector-targeted ability, keep displaying its locked route/fan.
            else if (hud != null && controlled.Casting is IVectorBounceAbility activeVb && controlled.CastTarget.IsVector
                && activeVb.ComputeVectorRoute(world, controlled, controlled.CastTarget.Point, controlled.CastTarget.Angle, out var lockedHit, out _, out var lockedEnd2))
            {
                if (activeVb.TryGetVectorFanPreview(controlled, out int rayCount, out float spreadDeg, out float rayLen))
                {
                    Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                    route[0] = lockedHit;
                    hud.ShowDashRoute(DrawnSimPos(controlled), route);
                    var fanDir = Simulation.SafeDirection(lockedHit, lockedEnd2, controlled.Facing, out _);
                    hud.ShowVectorFanPreview(lockedHit, fanDir, rayCount, spreadDeg, rayLen, new Color(1.00f, 0.72f, 0.24f, 0.94f));
                }
                else if (activeVb.VectorPreviewStartsAtHit)
                {
                    hud.ClearVectorFanPreview();
                    Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                    route[0] = lockedEnd2;
                    hud.ShowDashRoute(lockedHit, route);
                }
                else
                {
                    hud.ClearVectorFanPreview();
                    Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[2];
                    route[0] = lockedHit;
                    route[1] = lockedEnd2;
                    hud.ShowDashRoute(DrawnSimPos(controlled), route);
                }
                vectorPreviewHasBounce = true;
                vectorPreviewBouncePoint = lockedHit;
                vectorPreviewRingRadius = 52f;
            }
            else if (hud != null)
            {
                hud.ClearVectorFanPreview();
            }
        }

        static bool TryComputePreviewRoute(Simulation world, Unit controlled, IVectorBounceAbility vb,
            System.Numerics.Vector2 anchor, System.Numerics.Vector2 cursor, float dragSq,
            out System.Numerics.Vector2 hit1, out System.Numerics.Vector2 end2)
        {
            if (!vb.ComputeVectorRoute(world, controlled, anchor, null, out hit1, out _, out end2))
                return false;
            float? steerAngle = null;
            if (vb.VectorPreviewStartsAtHit)
            {
                bool hasDragged = dragSq >= VectorUnitDragPixels * VectorUnitDragPixels;
                if (hasDragged && System.Numerics.Vector2.DistanceSquared(cursor, hit1) >= 18f * 18f)
                    steerAngle = MathF.Atan2(cursor.Y - hit1.Y, cursor.X - hit1.X);
            }
            else if (System.Numerics.Vector2.DistanceSquared(cursor, anchor) >= VectorSteerMinSimDist * VectorSteerMinSimDist
                && System.Numerics.Vector2.DistanceSquared(cursor, hit1) >= VectorSteerMinSimDist * VectorSteerMinSimDist)
            {
                steerAngle = MathF.Atan2(cursor.Y - hit1.Y, cursor.X - hit1.X);
            }
            return vb.ComputeVectorRoute(world, controlled, anchor, steerAngle, out hit1, out _, out end2);
        }

        static bool TryComputePassThroughBounceRoute(Simulation world, Unit controlled, IVectorBounceAbility vb,
            System.Numerics.Vector2 anchor, System.Numerics.Vector2 cursor, float mouseDragSq,
            out System.Numerics.Vector2 hit1, out System.Numerics.Vector2 end2)
        {
            hit1 = default;
            end2 = default;
            if (mouseDragSq < VectorPassThroughDragPixels * VectorPassThroughDragPixels)
                return false;
            if (!vb.ComputeVectorRoute(world, controlled, anchor, null, out hit1, out var hitNormal, out end2))
                return false;
            var drag = cursor - anchor;
            float dragLenSq = drag.LengthSquared();
            if (dragLenSq < VectorSteerMinSimDist * VectorSteerMinSimDist)
                return false;
            var fromHit = cursor - hit1;
            float fromHitLenSq = fromHit.LengthSquared();
            if (fromHitLenSq < VectorSteerMinSimDist * VectorSteerMinSimDist)
                return false;
            float normalLenSq = hitNormal.LengthSquared();
            if (normalLenSq <= 1e-6f)
                return false;
            var normal = hitNormal / MathF.Sqrt(normalLenSq);
            var dragDir = drag / MathF.Sqrt(dragLenSq);
            var fromHitDir = fromHit / MathF.Sqrt(fromHitLenSq);
            if (System.Numerics.Vector2.Dot(dragDir, normal) < VectorPassThroughDragNormalDot
                || System.Numerics.Vector2.Dot(fromHitDir, normal) < VectorBounceNormalDot)
                return false;
            float steerAngle = MathF.Atan2(fromHit.Y, fromHit.X);
            return vb.ComputeVectorRoute(world, controlled, anchor, steerAngle, out hit1, out _, out end2);
        }
    }
}
