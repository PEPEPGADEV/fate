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
            var seenPos = world.SeenPosition(commandHero, lockedUnit);
            float dist = System.Numerics.Vector2.Distance(commandHero.Position, seenPos);
            float defaultRange = ItemCatalog.CastRange(ItemId.PigBrick);
            float baseItemRange = activeItemRange > 0f ? activeItemRange : (defaultRange > 0f ? defaultRange : 585f);
            if (dist <= baseItemRange) return true;

            var masterSlots = Loadouts.Slots(master.Loadout);
            for (int s = 0; s < masterSlots.Count; s++)
            {
                if (!TryGetFpSlotAbility(world, master, masterSlots, s, out _, out var ab)) continue;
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

        void HandleFirstPersonMasterInput(
            Simulation world, Unit commandHero, Unit master, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse,
            int[] itemSlotMap)
        {
            ClearAimAndHoverState();
            ClearHoldChargeState();
            views?.SetFirstPersonInspectHeld(false);

            if (master == null || !commandHero.IsAlive)
            {
                ResetFirstPersonMoveState();
                return;
            }

            bool isLenCat = master.MasterState == MasterState.Active && master.MasterIsLenCat;
            ResolveFirstPersonCameraBasis(isLenCat ? master : commandHero, out var camPos, out var camFwd, out var dir2, out var right2, out float lookYaw);

            if (fpWasMoving)
            {
                fpWasMoving = false;
                var heroStopFwd = isLenCat ? MasterCore.SafeForward(commandHero) : dir2;
                QueueCommandOrder(Order.StandFacing(Mathf.Atan2(heroStopFwd.Y, heroStopFwd.X)).WithNoCancel());
            }
            if (!isLenCat)
                fpMasterWasMoving = false;

            bool uiOpen = hud != null && (hud.HasOpenHudPopover || hud.LobbyBlocking || hud.SuppressCombatInput);
            bool freeCursor = hud != null && hud.FreeCursorActive;
            bool altHeld = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);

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
                HandleFirstPersonLenCatInput(world, commandHero, master, slots, settings, keyboard, mouse, itemSlotMap,
                    camPos, camFwd, dir2, right2, lookYaw, freeCursor);
                return;
            }

            // Keep live crosshair lock-on updated even while holding Alt (no popover) so HUD and targeted Master casts stay consistent.
            PickFirstPersonLookTarget(world, commandHero, out int lockedId, out bool lockedInRange, out float lockedRange, master);
            SetFirstPersonLockedTarget(lockedId, lockedInRange, lockedRange);

            int slotLimit = slots != null ? Mathf.Min(slots.Count, GameSettings.SlotCount) : 0;
            for (int keySlot = 0; keySlot < slotLimit; keySlot++)
            {
                if (!TryGetFpSlotAbility(world, master, slots, keySlot, out int abIdx, out var ab))
                    continue;
                var slotBind = settings.GetSlotBind(keySlot);
                if (freeCursor && slotBind.Mouse != BindMouseButton.None)
                    continue;
                if (!slotBind.WasPressedRaw(keyboard, mouse))
                    continue;
                if (slotBind.UsesWheel) ConsumedWheelThisFrame = true;

                if (TryOpenProjectionPicker(commandHero, master, abIdx, ab))
                    return;
                if (!ValidateSlotBeforeAim(world, commandHero, master, abIdx, ab, keySlot))
                    return;

                if (!ab.AimOnHudClickFor(master))
                {
                    QueueCommandOrder(Order.Cast(abIdx, commandHero.Position).WithMaster(true));
                    return;
                }

                if (altHeld)
                {
                    if (ab.AllowsOptionalUnitTarget(master) && ab.IsValidTarget(world, master, CastTarget.On(commandHero)))
                    {
                        QueueCommandOrder(Order.CastOn(abIdx, commandHero.Id, commandHero.Position).WithMaster(true));
                        views?.FlashOrderRing(commandHero.Id, isEnemy: false);
                        return;
                    }
                    float closeDist = ab.CloseAlternateAimDistance(master);
                    if (closeDist > 1f)
                    {
                        var closePt = commandHero.Position + dir2 * closeDist;
                        QueueCommandOrder(Order.Cast(abIdx, closePt).WithMaster(true));
                        return;
                    }
                }

                if (ab.AllowsOptionalUnitTarget(master))
                {
                    int lockedEnemyId = FirstPersonLockedTargetId;
                    if (lockedEnemyId >= 0 && world.GetUnit(lockedEnemyId) is Unit eu
                        && IsValidFirstPersonEnemyTarget(world, commandHero, eu)
                        && ab.IsValidTarget(world, master, CastTarget.On(eu)))
                    {
                        QueueCommandOrder(Order.CastOn(abIdx, eu.Id, world.SeenPosition(commandHero, eu)).WithMaster(true));
                        views?.FlashOrderRing(eu.Id, isEnemy: true);
                        return;
                    }

                    int allyId = PickFirstPersonAllyHeroNearCrosshair(world, commandHero, ab.RangeHintFor(master));
                    if (allyId >= 0 && world.GetUnit(allyId) is Unit ally
                        && ab.IsValidTarget(world, master, CastTarget.On(ally)))
                    {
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
                        && IsValidFirstPersonEnemyTarget(world, commandHero, lockedMaster))
                    {
                        var seenPos = world.SeenPosition(commandHero, lockedMaster);
                        float snapRange = ab.RangeHintFor(master);
                        float maxSnap = snapRange > 0f ? snapRange : 1200f;
                        if (System.Numerics.Vector2.DistanceSquared(commandHero.Position, seenPos) <= maxSnap * maxSnap)
                        {
                            QueueCommandOrder(Order.Cast(abIdx, seenPos).WithMaster(true));
                            views?.FlashOrderRing(lockedMaster.Id, isEnemy: true);
                            return;
                        }
                    }
                }

                float rawRange = ab.RangeHintFor(master);
                float maxRange = rawRange > 0f ? rawRange : 12000f;
                var point = ResolveFirstPersonPointItemPoint(commandHero, camPos, camFwd, dir2, maxRange);
                QueueCommandOrder(Order.Cast(abIdx, point).WithMaster(true));
                return;
            }

            if (!freeCursor)
            {
                var stopBind = settings.GetActionBind(ActionBinding.Stop);
                if (!stopBind.IsEmpty && stopBind.WasPressedThisFrame(keyboard, mouse))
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
            Simulation world, Unit commandHero, Unit master, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse, int[] itemSlotMap,
            Vector3 camPos, Vector3 camFwd, System.Numerics.Vector2 dir2, System.Numerics.Vector2 right2,
            float lookYaw, bool freeCursor)
        {
            if (freeCursor)
            {
                if (fpMasterWasMoving)
                {
                    fpMasterWasMoving = false;
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel().WithMaster(true));
                }
                ClearFirstPersonLockedTarget();
                return;
            }

            PickFirstPersonLookTarget(world, commandHero, out int lockedId, out bool lockedInRange, out float lockedRange, master);
            SetFirstPersonLockedTarget(lockedId, lockedInRange, lockedRange);

            var fireBind = settings.GetFirstPersonBind(FirstPersonBinding.Fire);
            if (fireBind.WasPressedRaw(keyboard, mouse))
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

            if (TryGetFpSlotAbility(world, master, slots, 4, out int fIdx, out var fAb))
            {
                var fBind = settings.GetSlotBind(4);
                if (!fBind.IsEmpty && !IsFirstPersonMoveBind(settings, fBind) && fBind.WasPressedRaw(keyboard, mouse))
                {
                    if (fBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (ValidateSlotBeforeAim(world, commandHero, master, fIdx, fAb, 4))
                    {
                        fpMasterWasMoving = false;
                        QueueCommandOrder(Order.Cast(fIdx, master.Position).WithMaster(true));
                        return;
                    }
                }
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
