using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        bool fpMasterWasMoving;

        void StopFirstPersonMasterMoveIfNeeded(Simulation world, Unit commandHero)
        {
            if (!fpMasterWasMoving) return;
            fpMasterWasMoving = false;
            var master = world != null && commandHero != null ? world.GetMaster(commandHero) : null;
            if (master != null && master.MasterState == MasterState.Active && master.MasterIsLenCat && commandHero.IsAlive)
            {
                var catFwd = MasterCore.SafeForward(master);
                QueueCommandOrder(Order.StandFacing(Mathf.Atan2(catFwd.Y, catFwd.X)).WithNoCancel().WithMaster(true));
            }
        }

        static bool IsFirstPersonMoveBind(GameSettings settings, InputBind bind) =>
            !bind.IsEmpty
            && (bind == settings.GetFirstPersonBind(FirstPersonBinding.MoveForward)
                || bind == settings.GetFirstPersonBind(FirstPersonBinding.MoveBack)
                || bind == settings.GetFirstPersonBind(FirstPersonBinding.MoveLeft)
                || bind == settings.GetFirstPersonBind(FirstPersonBinding.MoveRight));

        static bool IsFirstPersonMasterLockedTargetInRange(
            Simulation world, Unit commandHero, Unit master, Unit lockedUnit, float activeItemRange)
        {
            var anchorHero = world.GetMasterTargetHero(master) ?? commandHero;
            var seenPos = world.SeenPosition(anchorHero, lockedUnit);
            float dist = System.Numerics.Vector2.Distance(anchorHero.Position, seenPos);
            float defaultRange = ItemCatalog.CastRange(ItemId.PigBrick);
            float baseItemRange = activeItemRange > 0f ? activeItemRange : (defaultRange > 0f ? defaultRange : 585f);
            if (dist <= baseItemRange) return true;

            var masterSlots = Loadouts.Slots(master.Loadout);
            for (int s = 0; s < masterSlots.Count; s++)
            {
                if (!TryGetFpSlotAbility(world, master, masterSlots, s, out _, out var ab)) continue;
                if (ab.RequiresUnitTargetFor(master) && ab.IsValidTarget(world, master, CastTarget.On(lockedUnit)))
                {
                    float unitRange = ab.UnitCastRangeFor(world, master, lockedUnit);
                    if (unitRange <= 0f) unitRange = ab.RangeHintFor(master);
                    var origin = ab.CenterRangeOnOwnerHero || master.MasterState != MasterState.Active
                        ? anchorHero.Position
                        : master.Position;
                    if (unitRange <= 0f || System.Numerics.Vector2.DistanceSquared(origin, seenPos) <= unitRange * unitRange)
                        return true;
                }
                if (ab.AllowsOptionalUnitTarget(master) && ab.IsValidTarget(world, master, CastTarget.On(lockedUnit)))
                    return true;
                if (ab.SnapsToLockedEnemyMaster(master)
                    && lockedUnit.Kind == UnitKind.Master
                    && lockedUnit.MasterState == MasterState.Active)
                {
                    float snapRange = ab.RangeHintFor(master);
                    float maxSnap = snapRange > 0f ? snapRange : 1200f;
                    if (dist <= maxSnap) return true;
                }
            }
            return false;
        }

        void ExecuteFirstPersonMasterHudSlotClick(
            Simulation world, Unit commandHero, Unit master, int slot, int abIdx, Ability ab, bool selfCast = false)
        {
            if (world == null || commandHero == null || master == null || ab == null || !commandHero.IsAlive)
                return;
            var anchorHero = world.GetMasterTargetHero(master) ?? commandHero;
            bool isLenCat = master.MasterState == MasterState.Active && master.MasterIsLenCat;
            ResolveFirstPersonCameraBasis(isLenCat ? master : anchorHero, out var camPos, out var camFwd, out var dir2, out _, out _);
            if (fpLockUpdateFrame != Time.frameCount)
            {
                PickFirstPersonLookTarget(world, commandHero, out int lockedId, out bool lockedInRange, out float lockedRange, master);
                SetFirstPersonLockedTarget(lockedId, lockedInRange, lockedRange);
            }
            ExecuteFirstPersonMasterSlotCast(world, commandHero, anchorHero, master, slot, abIdx, ab,
                camPos, camFwd, dir2, altHeld: selfCast, isLenCat);
        }

        void ExecuteFirstPersonMasterSlotCast(
            Simulation world, Unit commandHero, Unit anchorHero, Unit master,
            int slot, int abIdx, Ability ab,
            Vector3 camPos, Vector3 camFwd, System.Numerics.Vector2 dir2,
            bool altHeld, bool isLenCat)
        {
            if (TryOpenProjectionPicker(commandHero, master, abIdx, ab))
            {
                if (isLenCat) fpMasterWasMoving = false;
                return;
            }
            if (!ValidateSlotBeforeAim(world, commandHero, master, abIdx, ab, slot))
                return;

            bool stopsCatMove = isLenCat && !(ab is MasterAbilityBase mbStop && mbStop.BypassesMasterBusy);

            if (!ab.AimOnHudClickFor(master) && !ab.RequiresUnitTargetFor(master))
            {
                if (stopsCatMove) fpMasterWasMoving = false;
                var instantPos = isLenCat && !ab.CenterRangeOnOwnerHero ? master.Position : anchorHero.Position;
                QueueCommandOrder(Order.Cast(abIdx, instantPos).WithMaster(true));
                return;
            }

            if (ab.RequiresUnitTargetFor(master) && master.Casting != ab)
            {
                if (altHeld)
                {
                    var selfUnit = ResolveSelfCastTarget(world, master, anchorHero, ab, forMaster: true);
                    if (selfUnit != null)
                    {
                        string validTargetReason = AbilityVisual.For(ab)?.TargetRejectReason?.Invoke(world, commandHero, master, ab, selfUnit);
                        if (validTargetReason != null)
                        {
                            NotifyRejected(slot, validTargetReason);
                            return;
                        }
                        if (stopsCatMove) fpMasterWasMoving = false;
                        QueueCommandOrder(Order.CastOn(abIdx, selfUnit.Id, selfUnit.Position).WithMaster(true));
                        views?.FlashOrderRing(selfUnit.Id, isEnemy: false);
                        return;
                    }
                    if (!ab.AllowsPointTarget(master))
                    {
                        NotifyRejected(slot, "НЕЛЬЗЯ НА СЕБЯ");
                        return;
                    }
                }
                else
                {
                    int lockedEnemyId = FirstPersonLockedTargetId;
                    var eu = lockedEnemyId >= 0 ? world.GetUnit(lockedEnemyId) : null;
                    if (eu != null && IsValidFirstPersonEnemyTarget(world, anchorHero, eu))
                    {
                        if (ab.IsValidTarget(world, master, CastTarget.On(eu)))
                        {
                            string validTargetReason = AbilityVisual.For(ab)?.TargetRejectReason?.Invoke(world, commandHero, master, ab, eu);
                            if (validTargetReason != null)
                            {
                                NotifyRejected(slot, validTargetReason);
                                return;
                            }
                            var seenPos = world.SeenPosition(anchorHero, eu);
                            float unitRange = ab.UnitCastRangeFor(world, master, eu);
                            var origin = ab.CenterRangeOnOwnerHero || master.MasterState != MasterState.Active
                                ? anchorHero.Position
                                : master.Position;
                            if (unitRange > 0f && System.Numerics.Vector2.DistanceSquared(origin, seenPos) > unitRange * unitRange)
                            {
                                NotifyRejected(slot, "СЛИШКОМ ДАЛЕКО");
                                return;
                            }
                            if (stopsCatMove) fpMasterWasMoving = false;
                            QueueCommandOrder(Order.CastOn(abIdx, eu.Id, seenPos).WithMaster(true));
                            views?.FlashOrderRing(eu.Id, isEnemy: eu.Team != commandHero.Team);
                            return;
                        }
                        string targetReason = AbilityVisual.For(ab)?.TargetRejectReason?.Invoke(world, commandHero, master, ab, eu);
                        if (targetReason != null)
                        {
                            NotifyRejected(slot, targetReason);
                            return;
                        }
                    }
                    if (!ab.AllowsPointTarget(master))
                    {
                        NotifyRejected(slot, "НЕТ ЦЕЛИ");
                        return;
                    }
                }
            }

            if (altHeld)
            {
                if (ab.AllowsOptionalUnitTarget(master))
                {
                    var selfUnit = ResolveSelfCastTarget(world, master, anchorHero, ab, forMaster: true);
                    if (selfUnit != null)
                    {
                        if (stopsCatMove) fpMasterWasMoving = false;
                        QueueCommandOrder(Order.CastOn(abIdx, selfUnit.Id, selfUnit.Position).WithMaster(true));
                        views?.FlashOrderRing(selfUnit.Id, isEnemy: false);
                        return;
                    }
                }
                float closeDist = ab.CloseAlternateAimDistance(master);
                if (closeDist > 1f)
                {
                    if (stopsCatMove) fpMasterWasMoving = false;
                    var closeOrigin = isLenCat && !ab.CenterRangeOnOwnerHero ? master : anchorHero;
                    var closePt = closeOrigin.Position + dir2 * closeDist;
                    QueueCommandOrder(Order.Cast(abIdx, closePt).WithMaster(true));
                    return;
                }
                if (stopsCatMove) fpMasterWasMoving = false;
                var selfOrigin = isLenCat && !ab.CenterRangeOnOwnerHero ? master : anchorHero;
                QueueCommandOrder(Order.Cast(abIdx, selfOrigin.Position).WithMaster(true));
                return;
            }

            if (ab.AllowsOptionalUnitTarget(master))
            {
                int lockedEnemyId = FirstPersonLockedTargetId;
                if (lockedEnemyId >= 0 && world.GetUnit(lockedEnemyId) is Unit eu
                    && IsValidFirstPersonEnemyTarget(world, anchorHero, eu)
                    && ab.IsValidTarget(world, master, CastTarget.On(eu)))
                {
                    if (stopsCatMove) fpMasterWasMoving = false;
                    QueueCommandOrder(Order.CastOn(abIdx, eu.Id, world.SeenPosition(anchorHero, eu)).WithMaster(true));
                    views?.FlashOrderRing(eu.Id, isEnemy: true);
                    return;
                }

                int allyId = PickFirstPersonAllyHeroNearCrosshair(world, anchorHero, ab.RangeHintFor(master));
                if (allyId >= 0 && world.GetUnit(allyId) is Unit ally
                    && ab.IsValidTarget(world, master, CastTarget.On(ally)))
                {
                    if (stopsCatMove) fpMasterWasMoving = false;
                    QueueCommandOrder(Order.CastOn(abIdx, ally.Id, ally.Position).WithMaster(true));
                    views?.FlashOrderRing(ally.Id, isEnemy: false);
                    return;
                }
            }

            if (ab.SnapsToLockedEnemyMaster(master))
            {
                int lockedEnemyId = FirstPersonLockedTargetId;
                if (lockedEnemyId >= 0 && world.GetUnit(lockedEnemyId) is Unit lockedMaster
                    && lockedMaster.Kind == UnitKind.Master
                    && lockedMaster.MasterState == MasterState.Active
                    && IsValidFirstPersonEnemyTarget(world, anchorHero, lockedMaster))
                {
                    var seenPos = world.SeenPosition(anchorHero, lockedMaster);
                    float snapRange = ab.RangeHintFor(master);
                    float maxSnap = snapRange > 0f ? snapRange : 1200f;
                    if (System.Numerics.Vector2.DistanceSquared(anchorHero.Position, seenPos) <= maxSnap * maxSnap)
                    {
                        if (stopsCatMove) fpMasterWasMoving = false;
                        QueueCommandOrder(Order.Cast(abIdx, seenPos).WithMaster(true));
                        views?.FlashOrderRing(lockedMaster.Id, isEnemy: true);
                        return;
                    }
                }
            }

            float rawRange = ab.RangeHintFor(master);
            float maxRange = rawRange > 0f ? rawRange : 12000f;
            var aimOrigin = isLenCat && !ab.CenterRangeOnOwnerHero ? master : anchorHero;
            var point = ResolveFirstPersonPointItemPoint(aimOrigin, camPos, camFwd, dir2, maxRange);
            if (stopsCatMove) fpMasterWasMoving = false;
            QueueCommandOrder(Order.Cast(abIdx, point).WithMaster(true));
        }

        void HandleFirstPersonMasterInput(
            Simulation world, Unit commandHero, Unit master, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse,
            int[] skillSlotMap, int[] itemSlotMap)
        {
            ClearAimAndHoverState();
            ClearHoldChargeState();
            views?.SetFirstPersonInspectHeld(false);

            if (master == null || !commandHero.IsAlive)
            {
                ResetFirstPersonMoveState();
                return;
            }

            var anchorHero = world.GetMasterTargetHero(master) ?? commandHero;
            bool isLenCat = master.MasterState == MasterState.Active && master.MasterIsLenCat;
            ResolveFirstPersonCameraBasis(isLenCat ? master : anchorHero, out var camPos, out var camFwd, out var dir2, out var right2, out float lookYaw);

            if (fpWasMoving)
            {
                fpWasMoving = false;
                var heroStopFwd = isLenCat ? MasterCore.SafeForward(commandHero) : dir2;
                QueueCommandOrder(Order.StandFacing(Mathf.Atan2(heroStopFwd.Y, heroStopFwd.X)).WithNoCancel());
            }
            if (!isLenCat)
                fpMasterWasMoving = false;

            bool uiOpen = hud != null && (hud.LobbyBlocking || hud.SuppressCombatInput);
            bool freeCursor = hud != null && hud.FreeCursorActive;
            bool blockMouseSlots = hud != null && (hud.HasOpenHudPopover
                || hud.BlocksWorldInput(mouse != null ? mouse.position.ReadValue() : Vector2.zero));

            if (uiOpen || !Application.isFocused)
            {
                ClearFirstPersonLockedTarget();
                if (isLenCat && fpMasterWasMoving)
                {
                    fpMasterWasMoving = false;
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel().WithMaster(true));
                }
                return;
            }

            if (isLenCat)
            {
                HandleFirstPersonLenCatInput(world, commandHero, anchorHero, master, slots, settings, keyboard, mouse,
                    skillSlotMap, itemSlotMap, camPos, camFwd, dir2, right2, lookYaw, freeCursor, blockMouseSlots);
                return;
            }

            // Keep live crosshair lock-on updated even while holding Alt (no popover) so HUD and targeted Master casts stay consistent.
            PickFirstPersonLookTarget(world, commandHero, out int lockedId, out bool lockedInRange, out float lockedRange, master);
            SetFirstPersonLockedTarget(lockedId, lockedInRange, lockedRange);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int keySlot = 0; keySlot < GameSettings.SlotCount; keySlot++)
                {
                    int actualSlot = skillSlotMap != null && keySlot < skillSlotMap.Length ? skillSlotMap[keySlot] : keySlot;
                    if (!TryGetFpSlotAbility(world, master, slots, actualSlot, out int abIdx, out var ab))
                        continue;
                    var slotBind = settings.GetSlotBind(keySlot);
                    if (slotBind.IsEmpty) continue;
                    if (blockMouseSlots && slotBind.Mouse != BindMouseButton.None)
                        continue;
                    bool pressed = pass == 0
                        ? slotBind.WasPressedThisFrame(keyboard, mouse)
                        : settings.IsBindPressed(slotBind, keyboard, mouse);
                    if (!pressed)
                        continue;
                    if (slotBind.UsesWheel) ConsumedWheelThisFrame = true;

                    ExecuteFirstPersonMasterSlotCast(world, commandHero, anchorHero, master, actualSlot, abIdx, ab,
                        camPos, camFwd, dir2, altHeld: settings.IsSelfCastActiveFor(slotBind, keyboard, mouse), isLenCat: false);
                    return;
                }
            }

            if (!freeCursor)
            {
                var stopBind = settings.GetActionBind(ActionBinding.Stop);
                if (!stopBind.IsEmpty && settings.IsBindPressed(stopBind, keyboard, mouse))
                {
                    if (stopBind.UsesWheel) ConsumedWheelThisFrame = true;
                    QueueCommandOrder(Order.Stop().WithMaster(true));
                    return;
                }

                if (TryHandleFirstPersonItems(world, commandHero, settings, keyboard, mouse, itemSlotMap, camPos, camFwd, dir2))
                    return;

                if (!commandHero.HasActionBlocker && commandHero.Casting == null && commandHero.Dash == null
                    && commandHero.LockRemaining <= 0f && !commandHero.IsStunned)
                {
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel(), continuous: true);
                }
            }
        }

        void HandleFirstPersonLenCatInput(
            Simulation world, Unit commandHero, Unit anchorHero, Unit master, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse, int[] skillSlotMap, int[] itemSlotMap,
            Vector3 camPos, Vector3 camFwd, System.Numerics.Vector2 dir2, System.Numerics.Vector2 right2,
            float lookYaw, bool freeCursor, bool blockMouseSlots)
        {
            PickFirstPersonLookTarget(world, commandHero, out int lockedId, out bool lockedInRange, out float lockedRange, master);
            SetFirstPersonLockedTarget(lockedId, lockedInRange, lockedRange);

            var fireBind = settings.GetFirstPersonBind(FirstPersonBinding.Fire);
            if (!freeCursor && fireBind.WasPressedRaw(keyboard, mouse))
            {
                if (fireBind.UsesWheel) ConsumedWheelThisFrame = true;
                if (!master.HasActionBlocker && master.Dash == null && commandHero.IsAlive)
                {
                    fpMasterWasMoving = false;
                    var pounceTarget = master.Position + dir2 * 500f;
                    QueueCommandOrder(Order.AttackMove(pounceTarget).WithMaster(true));
                    return;
                }
            }

            for (int pass = 0; pass < 2; pass++)
            {
                for (int keySlot = 0; keySlot < GameSettings.SlotCount; keySlot++)
                {
                    int actualSlot = skillSlotMap != null && keySlot < skillSlotMap.Length ? skillSlotMap[keySlot] : keySlot;
                    if (!TryGetFpSlotAbility(world, master, slots, actualSlot, out int abIdx, out var ab))
                        continue;
                    var slotBind = settings.GetSlotBind(keySlot);
                    if (slotBind.IsEmpty || IsFirstPersonMoveBind(settings, slotBind) || slotBind == fireBind)
                        continue;
                    if (blockMouseSlots && slotBind.Mouse != BindMouseButton.None)
                        continue;
                    bool pressed = pass == 0
                        ? slotBind.WasPressedThisFrame(keyboard, mouse)
                        : settings.IsBindPressed(slotBind, keyboard, mouse);
                    if (!pressed)
                        continue;
                    if (slotBind.UsesWheel) ConsumedWheelThisFrame = true;

                    ExecuteFirstPersonMasterSlotCast(world, commandHero, anchorHero, master, actualSlot, abIdx, ab,
                        camPos, camFwd, dir2, altHeld: settings.IsSelfCastActiveFor(slotBind, keyboard, mouse), isLenCat: true);
                    return;
                }
            }

            if (freeCursor)
            {
                if (fpMasterWasMoving)
                {
                    fpMasterWasMoving = false;
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel().WithMaster(true));
                }
                return;
            }

            var stopBind = settings.GetActionBind(ActionBinding.Stop);
            if (!stopBind.IsEmpty && !IsFirstPersonMoveBind(settings, stopBind)
                && settings.IsBindPressed(stopBind, keyboard, mouse))
            {
                if (stopBind.UsesWheel) ConsumedWheelThisFrame = true;
                fpMasterWasMoving = false;
                QueueCommandOrder(Order.Stop().WithMaster(true));
                return;
            }

            if (TryHandleFirstPersonItems(world, commandHero, settings, keyboard, mouse, itemSlotMap, camPos, camFwd, dir2))
                return;

            var moveFwdBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveForward);
            var moveBackBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveBack);
            var moveLeftBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveLeft);
            var moveRightBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveRight);

            float fwdAxis = (moveFwdBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f) - (moveBackBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f);
            float rightAxis = (moveRightBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f) - (moveLeftBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f);
            bool wantMove = Mathf.Abs(fwdAxis) > 0.01f || Mathf.Abs(rightAxis) > 0.01f;
            var moveDir = wantMove ? System.Numerics.Vector2.Normalize(dir2 * fwdAxis + right2 * rightAxis) : dir2;

            if (!master.HasActionBlocker && master.Dash == null)
            {
                if (wantMove)
                {
                    fpMasterWasMoving = true;
                    QueueCommandOrder(Order.MoveFacing(master.Position + moveDir * 320f, lookYaw).WithMaster(true), continuous: true);
                }
                else if (fpMasterWasMoving)
                {
                    fpMasterWasMoving = false;
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel().WithMaster(true));
                }
                else if (master.Casting == null && master.LockRemaining <= 0f && !master.IsStunned)
                {
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel().WithMaster(true), continuous: true);
                }
            }
            else
            {
                fpMasterWasMoving = false;
            }
        }

        int PickFirstPersonAllyHeroNearCrosshair(Simulation world, Unit commandHero, float maxRange)
        {
            if (world == null || commandHero == null) return -1;

            var activeCam = cam != null ? cam : HudChrome.MainCamera;
            if (activeCam == null || Screen.width <= 0 || Screen.height <= 0) return -1;

            var screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float lockRadiusPx = ResolveFirstPersonLockRadiusPx();
            float acquireDist = maxRange > 0f ? maxRange : FirstPersonLockMaxAcquireDist;
            int directHitId = PickUnitByRay(world, commandHero, screenCenter, excludeUnitId: commandHero.Id,
                includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: false, preferEnemy: false);

            int bestId = -1;
            float bestScore = float.MaxValue;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == commandHero.Id || u.Kind != UnitKind.Hero || u.Team != commandHero.Team) continue;
                if (!u.IsAlive || !u.IsTargetable) continue;

                float dist = System.Numerics.Vector2.Distance(commandHero.Position, u.Position);
                if (dist > acquireDist) continue;

                bool isDirectHit = u.Id == directHitId;
                float score;
                if (isDirectHit)
                {
                    score = -10000f + dist * 0.002f;
                }
                else
                {
                    ResolveFirstPersonTargetVerticalSegment(world, views, u, u.Position, out var feetWorld, out var torsoWorld, out var headWorld);
                    if (!TryMeasureFirstPersonBodyScreenDistance(activeCam, screenCenter, feetWorld, torsoWorld, headWorld, out float segDist))
                        continue;
                    if (segDist > lockRadiusPx) continue;
                    score = segDist + dist * 0.002f;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestId = u.Id;
                }
            }

            return bestId;
        }
    }
}
