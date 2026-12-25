using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        const float FirstPersonLockMinRadiusPx = 150f;
        const float FirstPersonLockHeightFraction = 0.175f;
        const float FirstPersonLockMaxAcquireDist = 2200f;
        const float FirstPersonCenterAssistMinRadiusPx = 32f;
        const float FirstPersonCenterAssistHeightFraction = 0.04f;

        static float ResolveFirstPersonLockRadiusPx() =>
            Mathf.Max(FirstPersonLockMinRadiusPx, Screen.height * FirstPersonLockHeightFraction);

        bool fpWasMoving;
        readonly int[] fpSkillSlotMap = new int[GameSettings.SlotCount];
        readonly int[] fpItemSlotMap = new int[GameSettings.ItemSlotCount];
        int fpLockedTargetId = -1;
        bool fpLockedTargetInItemRange;
        float fpLockedTargetMaxRange;
        int fpLockUpdateFrame = -1;

        public int FirstPersonLockedTargetId =>
            fpLockUpdateFrame == Time.frameCount ? fpLockedTargetId : -1;
        public bool FirstPersonLockedTargetInItemRange =>
            fpLockUpdateFrame == Time.frameCount && fpLockedTargetInItemRange;
        public float FirstPersonLockedTargetMaxRange =>
            fpLockUpdateFrame == Time.frameCount ? fpLockedTargetMaxRange : 0f;

        void ResetFirstPersonMoveState()
        {
            fpWasMoving = false;
            fpMasterWasMoving = false;
            ClearFirstPersonLockedTarget();
        }

        void StopFirstPersonMovesOnExit(Simulation world, Unit commandHero, bool combatActive)
        {
            ClearFirstPersonLockedTarget();
            bool canStop = world != null && !world.IsSimulationPaused && commandHero != null && commandHero.IsAlive && !CanCommandInspected;
            if (fpWasMoving)
            {
                fpWasMoving = false;
                if (canStop && (combatActive || hud != null) && (Simulation.HasFirstPersonMode(commandHero) || world.IsInVoidTrial(commandHero)))
                {
                    var heroFwd = MasterCore.SafeForward(commandHero);
                    QueueCommandOrder(Order.StandFacing(Mathf.Atan2(heroFwd.Y, heroFwd.X)).WithNoCancel());
                }
            }
            if (canStop)
                StopFirstPersonMasterMoveIfNeeded(world, commandHero);
            else
                fpMasterWasMoving = false;
        }

        void ClearFirstPersonLockedTarget()
        {
            fpLockedTargetId = -1;
            fpLockedTargetInItemRange = false;
            fpLockedTargetMaxRange = 0f;
            fpLockUpdateFrame = -1;
        }

        void SetFirstPersonLockedTarget(int targetId, bool inItemRange, float maxRange)
        {
            fpLockedTargetId = targetId;
            fpLockedTargetInItemRange = targetId >= 0 && inItemRange;
            fpLockedTargetMaxRange = maxRange;
            fpLockUpdateFrame = Time.frameCount;
        }

        bool TryFindVoidTrial(Unit unit, out VoidTrialViewState state)
        {
            state = default;
            if (unit == null) return false;
            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                if (unit.Abilities[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(unit, out state) && state.Active)
                    return true;
            }
            return false;
        }

        void HandleVoidFirstPersonInput(
            Simulation world, Unit commandHero, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse,
            in VoidTrialViewState voidState)
        {
            ClearAimAndHoverState();
            ClearHoldChargeState();
            ClearFirstPersonLockedTarget();
            StopFirstPersonMasterMoveIfNeeded(world, commandHero);

            if (!commandHero.IsAlive)
            {
                fpWasMoving = false;
                return;
            }

            ResolveFirstPersonCameraBasis(commandHero, out _, out _, out var dir2, out var right2, out float lookYaw);
            var fpLookFarPoint = commandHero.Position + dir2 * 2500f;

            bool freeCursor = hud != null && hud.FreeCursorActive;
            if (freeCursor || !Application.isFocused)
            {
                if (fpWasMoving)
                {
                    fpWasMoving = false;
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel());
                }
                return;
            }

            // Camera-relative WASD + Arrow keys movement inside the Void Mansion.
            var moveFwdBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveForward);
            var moveBackBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveBack);
            var moveLeftBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveLeft);
            var moveRightBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveRight);

            bool holdFwd = moveFwdBind.IsHeldRaw(keyboard, mouse) || (keyboard != null && keyboard.upArrowKey.isPressed);
            bool holdBack = moveBackBind.IsHeldRaw(keyboard, mouse) || (keyboard != null && keyboard.downArrowKey.isPressed);
            bool holdLeft = moveLeftBind.IsHeldRaw(keyboard, mouse) || (keyboard != null && keyboard.leftArrowKey.isPressed);
            bool holdRight = moveRightBind.IsHeldRaw(keyboard, mouse) || (keyboard != null && keyboard.rightArrowKey.isPressed);

            float fwdAxis = (holdFwd ? 1f : 0f) - (holdBack ? 1f : 0f);
            float rightAxis = (holdRight ? 1f : 0f) - (holdLeft ? 1f : 0f);
            bool wantMove = Mathf.Abs(fwdAxis) > 0.01f || Mathf.Abs(rightAxis) > 0.01f;
            var moveDir = wantMove ? System.Numerics.Vector2.Normalize(dir2 * fwdAxis + right2 * rightAxis) : dir2;

            // Toggle the Void's sight-reveal ability (Mystic Eyes) via LMB, RMB, F, or the ability's own non-WASD slot bind.
            bool togglePressed = false;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                togglePressed = true;
            if (!togglePressed && keyboard != null && keyboard.fKey.wasPressedThisFrame
                && !IsFirstPersonMoveBind(settings, InputBind.FromKey(Key.F)))
                togglePressed = true;
            if (!togglePressed && voidState.ToggleSlotIndex >= 0 && voidState.ToggleSlotIndex < GameSettings.SlotCount)
            {
                var slotBind = settings.GetSlotBind(voidState.ToggleSlotIndex);
                if (!IsFirstPersonMoveBind(settings, slotBind) && slotBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (slotBind.UsesWheel) ConsumedWheelThisFrame = true;
                    togglePressed = true;
                }
            }
            if (togglePressed)
            {
                int toggleAbilityIdx = -1;
                if (slots != null && voidState.ToggleSlotIndex >= 0 && voidState.ToggleSlotIndex < slots.Count && slots[voidState.ToggleSlotIndex] >= 0)
                {
                    int cand = slots[voidState.ToggleSlotIndex];
                    if (cand < commandHero.Abilities.Count && world.AllowsAbilityInVoidTrial(commandHero, commandHero.Abilities[cand]))
                        toggleAbilityIdx = cand;
                }
                if (toggleAbilityIdx < 0)
                {
                    for (int i = 0; i < commandHero.Abilities.Count; i++)
                    {
                        if (world.AllowsAbilityInVoidTrial(commandHero, commandHero.Abilities[i]))
                        {
                            toggleAbilityIdx = i;
                            break;
                        }
                    }
                }
                if (toggleAbilityIdx >= 0)
                {
                    if (!voidState.RevealTrail && voidState.EyesCooldownRemaining > 0.05f)
                    {
                        LocalIllusionOverlay.NotifyVoidEyesCooldownRejected();
                    }
                    else
                    {
                        QueueCommandOrder(Order.Cast(toggleAbilityIdx, fpLookFarPoint));
                        return;
                    }
                }
            }

            bool holdCrouch = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed);
            bool holdSprint = !holdCrouch && keyboard != null && keyboard.leftShiftKey.isPressed;

            if (wantMove)
            {
                var moveGoal = commandHero.Position + moveDir * 180f;
                QueueCommandOrder(Order.MoveFacing(moveGoal, lookYaw, crouch: holdCrouch, sprint: holdSprint).WithNoCancel(), continuous: true);
                fpWasMoving = true;
            }
            else if (fpWasMoving)
            {
                fpWasMoving = false;
                QueueCommandOrder(Order.StandFacing(lookYaw, crouch: holdCrouch).WithNoCancel());
            }
            else if (commandHero.Casting == null)
            {
                QueueCommandOrder(Order.StandFacing(lookYaw, crouch: holdCrouch).WithNoCancel(), continuous: true);
            }
        }

        bool TryFindFirstPersonMode(Unit unit, out IFirstPersonModeAbility fpMode)
        {
            fpMode = null;
            var curWorld = net != null ? net.Client?.World : null;
            if (curWorld != null && curWorld.Rounds.Duel.IsTriadArena)
            {
                ClearFirstPersonLockedTarget();
                return false;
            }
            if (unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i] is IFirstPersonModeAbility cand && cand.IsFirstPersonModeActive(unit))
                    {
                        fpMode = cand;
                        return true;
                    }
                }
            }
            ClearFirstPersonLockedTarget();
            return false;
        }

        void HandleFirstPersonModeInput(
            Simulation world, Unit commandHero, IReadOnlyList<int> slots,
            GameSettings settings, Keyboard keyboard, Mouse mouse,
            int[] itemSlotMap)
        {
            ClearAimAndHoverState();
            ClearHoldChargeState();
            StopFirstPersonMasterMoveIfNeeded(world, commandHero);

            if (!commandHero.IsAlive)
            {
                fpWasMoving = false;
                ClearFirstPersonLockedTarget();
                return;
            }

            ResolveFirstPersonCameraBasis(commandHero, out var camPos, out var camFwd, out var dir2, out var right2, out float lookYaw);
            var fpLookFarPoint = commandHero.Position + dir2 * 2500f;

            bool freeCursor = hud != null && hud.FreeCursorActive;
            if (freeCursor || !Application.isFocused)
            {
                ClearFirstPersonLockedTarget();
                views?.SetFirstPersonInspectHeld(false);
                if (fpWasMoving)
                {
                    fpWasMoving = false;
                    QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel());
                }
                return;
            }

            // Update live targeted-item lock-on before any early ability/item returns so HUD never flickers.
            PickFirstPersonLookTarget(world, commandHero, out int lockedId, out bool lockedInItemRange, out float lockedItemRange);
            SetFirstPersonLockedTarget(lockedId, lockedInItemRange, lockedItemRange);

            // Compute ground/wall-aimed point along center reticle ray (used by W shatter distance).
            var fpAimPoint = ResolveFirstPersonAimPoint(commandHero, camPos, camFwd, dir2, fpLookFarPoint);

            var fpPingBind = settings.GetActionBind(ActionBinding.Ping);
            if (!fpPingBind.IsEmpty && !IsBoundInFirstPerson(settings, fpPingBind) && fpPingBind.WasPressedRaw(keyboard, mouse))
            {
                if (fpPingBind.UsesWheel) ConsumedWheelThisFrame = true;
                var pingPos = fpAimPoint;
                var pingKind = Fbt.Net.MapPingKind.Normal;
                if (lockedId >= 0 && world.GetUnit(lockedId) is Unit lockedUnit)
                {
                    pingPos = lockedUnit.Position;
                    if (world.AreHostile(lockedUnit, commandHero)) pingKind = Fbt.Net.MapPingKind.Danger;
                }
                hud?.SendQuickMapPing(pingKind, pingPos, lockedId);
            }

            // Only honour MOBA Stop key if it does not overlap any FPS bind (default Stop is S == MoveBack!).
            var stopBind = settings.GetActionBind(ActionBinding.Stop);
            if (!stopBind.IsEmpty && !IsBoundInFirstPerson(settings, stopBind) && stopBind.WasPressedThisFrame(keyboard, mouse))
            {
                if (stopBind.UsesWheel) ConsumedWheelThisFrame = true;
                fpWasMoving = false;
                QueueCommandOrder(Order.Stop());
                return;
            }

            // Camera-relative WASD movement.
            var moveFwdBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveForward);
            var moveBackBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveBack);
            var moveLeftBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveLeft);
            var moveRightBind = settings.GetFirstPersonBind(FirstPersonBinding.MoveRight);

            float fwdAxis = (moveFwdBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f) - (moveBackBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f);
            float rightAxis = (moveRightBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f) - (moveLeftBind.IsHeldRaw(keyboard, mouse) ? 1f : 0f);
            bool wantMove = Mathf.Abs(fwdAxis) > 0.01f || Mathf.Abs(rightAxis) > 0.01f;
            var moveDir = wantMove ? System.Numerics.Vector2.Normalize(dir2 * fwdAxis + right2 * rightAxis) : dir2;

            bool freshMovePress = moveFwdBind.WasPressedRaw(keyboard, mouse)
                || moveBackBind.WasPressedRaw(keyboard, mouse)
                || moveLeftBind.WasPressedRaw(keyboard, mouse)
                || moveRightBind.WasPressedRaw(keyboard, mouse);

            bool inBlockedStance = commandHero.HasActionBlocker;

            // Authoritative Revolver <-> Knife weapon switch and CS2-style inspect / spin.
            var switchWeaponBind = settings.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon);
            bool switchedWeapon = false;
            if (!inBlockedStance && switchWeaponBind.WasPressedRaw(keyboard, mouse))
            {
                if (switchWeaponBind.UsesWheel) ConsumedWheelThisFrame = true;
                QueueCommandOrder(Order.WeaponSwitch(0));
                switchedWeapon = true;
            }
            var inspectBind = settings.GetFirstPersonBind(FirstPersonBinding.InspectWeapon);
            bool inspectHeld = !inBlockedStance && inspectBind.IsHeldRaw(keyboard, mouse);
            views?.SetFirstPersonInspectHeld(inspectHeld);
            if (!inBlockedStance && inspectBind.WasPressedRaw(keyboard, mouse))
            {
                if (inspectBind.UsesWheel) ConsumedWheelThisFrame = true;
                views?.TriggerFirstPersonInspect(commandHero, freshPress: true);
            }

            // Network-synced FPS jump & bunny-hop input (sent via Order.MoveFacing(..., jump: true)).
            var jumpBind = settings.GetFirstPersonBind(FirstPersonBinding.Jump);
            bool jumpPressed = !inBlockedStance && !commandHero.IsStunned && !commandHero.IsHiddenByItem
                && jumpBind.WasPressedRaw(keyboard, mouse);
            bool jumpHeld = !inBlockedStance && !commandHero.IsStunned && !commandHero.IsHiddenByItem
                && jumpBind.IsHeldRaw(keyboard, mouse);
            bool wantJump = jumpPressed || jumpHeld;
            if (wantJump && jumpBind.UsesWheel) ConsumedWheelThisFrame = true;

            // Ability triggers (separate FPS bindings; D slot 3 is permanently passive/armed).
            var fireBind = settings.GetFirstPersonBind(FirstPersonBinding.Fire);
            var altFireBind = settings.GetFirstPersonBind(FirstPersonBinding.AltFire);
            var dashBind = settings.GetFirstPersonBind(FirstPersonBinding.Dash);
            var reloadBind = settings.GetFirstPersonBind(FirstPersonBinding.Reload);
            var highnoonBind = settings.GetFirstPersonBind(FirstPersonBinding.Highnoon);
            var thundererBind = settings.GetFirstPersonBind(FirstPersonBinding.Thunderer);
            var comboBind = settings.GetFirstPersonBind(FirstPersonBinding.Combo);

            // 1. Combo (G -> slot 7)
            if (comboBind.WasPressedRaw(keyboard, mouse) && TryGetFpSlotAbility(world, commandHero, slots, 7, out int gIdx, out var gAb))
            {
                if (comboBind.UsesWheel) ConsumedWheelThisFrame = true;
                if (ValidateSlotBeforeAim(world, commandHero, commandHero, gIdx, gAb, 7))
                {
                    QueueFirstPersonAbilityCast(world, commandHero, 7, gIdx, gAb, fpLookFarPoint, bypassUnitTarget: false);
                    return;
                }
            }

            // 2. Reload (default R -> slot 4 F) — also supports CS2 FR-cancel of weapon/knife inspect!
            bool knifeOut = Simulation.IsFirstPersonSecondaryWeapon(commandHero);
            if (reloadBind.WasPressedRaw(keyboard, mouse))
            {
                if (reloadBind.UsesWheel) ConsumedWheelThisFrame = true;
                bool ammoFull = true;
                for (int i = 0; i < commandHero.Abilities.Count; i++)
                {
                    if (commandHero.Abilities[i] is IAmmoDrumAbility drum && drum.MaxAmmo > 0)
                    {
                        ammoFull = drum.Ammo >= drum.MaxAmmo;
                        break;
                    }
                }

                bool inspecting = views != null && views.IsFirstPersonInspecting;
                if (knifeOut && (inspecting || ammoFull || world.Rounds.InBuyPhase))
                {
                    views?.CancelFirstPersonInspectWithReload(commandHero);
                    return;
                }
                if (!knifeOut && inspecting && (ammoFull || world.Rounds.InBuyPhase))
                {
                    views?.CancelFirstPersonInspectWithReload(commandHero);
                    return;
                }
                if (TryGetFpSlotAbility(world, commandHero, slots, 4, out int fIdx, out var fAb))
                {
                    if (inBlockedStance || ValidateSlotBeforeAim(world, commandHero, commandHero, fIdx, fAb, 4))
                    {
                        QueueFirstPersonAbilityCast(world, commandHero, 4, fIdx, fAb, fpLookFarPoint, bypassUnitTarget: inBlockedStance);
                        return;
                    }
                }
                else if (inspecting)
                {
                    views?.CancelFirstPersonInspectWithReload(commandHero);
                    return;
                }
            }

            // 3. Dash / Skedaddle (default Shift -> slot 2 E; dashes along held WASD, or backward when standing still)
            if (dashBind.WasPressedRaw(keyboard, mouse) && TryGetFpSlotAbility(world, commandHero, slots, 2, out int eIdx, out var eAb))
            {
                if (dashBind.UsesWheel) ConsumedWheelThisFrame = true;
                if (inBlockedStance || ValidateSlotBeforeAim(world, commandHero, commandHero, eIdx, eAb, 2))
                {
                    if (!inBlockedStance && eAb.RequiresUnitTargetFor(commandHero) && commandHero.Casting != eAb)
                    {
                        QueueFirstPersonAbilityCast(world, commandHero, 2, eIdx, eAb, fpLookFarPoint, bypassUnitTarget: false);
                    }
                    else if (wantMove)
                    {
                        float dashAngle = Mathf.Atan2(moveDir.Y, moveDir.X);
                        QueueCommandOrder(Order.CastVector(eIdx, fpLookFarPoint, dashAngle));
                    }
                    else
                    {
                        QueueCommandOrder(Order.Cast(eIdx, fpLookFarPoint));
                    }
                    return;
                }
            }

            // 4. Highnoon (default E -> slot 5 R)
            if (highnoonBind.WasPressedRaw(keyboard, mouse) && TryGetFpSlotAbility(world, commandHero, slots, 5, out int rIdx, out var rAb))
            {
                if (highnoonBind.UsesWheel) ConsumedWheelThisFrame = true;
                if (inBlockedStance || ValidateSlotBeforeAim(world, commandHero, commandHero, rIdx, rAb, 5))
                {
                    QueueFirstPersonAbilityCast(world, commandHero, 5, rIdx, rAb, fpLookFarPoint, bypassUnitTarget: inBlockedStance);
                    return;
                }
            }

            // 5. Thunderer (default T -> slot 6 T)
            if (thundererBind.WasPressedRaw(keyboard, mouse) && TryGetFpSlotAbility(world, commandHero, slots, 6, out int tIdx, out var tAb))
            {
                if (thundererBind.UsesWheel) ConsumedWheelThisFrame = true;
                if (inBlockedStance || ValidateSlotBeforeAim(world, commandHero, commandHero, tIdx, tAb, 6))
                {
                    QueueFirstPersonAbilityCast(world, commandHero, 6, tIdx, tAb, fpLookFarPoint, bypassUnitTarget: inBlockedStance);
                    return;
                }
            }

            if (!switchedWeapon && knifeOut && !inBlockedStance)
            {
                bool fireTap = fireBind.WasPressedRaw(keyboard, mouse);
                bool fireHold = fireBind.IsHeldRaw(keyboard, mouse);
                bool altTap = altFireBind.WasPressedRaw(keyboard, mouse);
                bool altHold = altFireBind.IsHeldRaw(keyboard, mouse);
                if (fireTap || altTap || fireHold || altHold)
                {
                    bool heavy = altTap || (!fireTap && !fireHold && altHold);
                    if (heavy && altFireBind.UsesWheel) ConsumedWheelThisFrame = true;
                    else if (!heavy && fireBind.UsesWheel) ConsumedWheelThisFrame = true;

                    if (world.Rounds.InBuyPhase)
                    {
                        if (fireTap || altTap)
                            views?.TriggerFirstPersonKnifeSwing(commandHero, heavy: heavy);
                    }
                    else
                    {
                        float cd = Simulation.FirstPersonSecondaryCooldown(commandHero);
                        bool allowSwing = (heavy ? altTap : fireTap) ? cd <= 0.04f : cd <= 0.001f;
                        if (allowSwing)
                        {
                            QueueCommandOrder(Order.Cast(heavy ? 1 : 0, fpLookFarPoint));
                            return;
                        }
                    }
                }
            }
            else if (!switchedWeapon)
            {
                // 6. Alt-Fire / Shatter Shot (default RMB -> slot 1 W)
                if (altFireBind.WasPressedRaw(keyboard, mouse) && TryGetFpSlotAbility(world, commandHero, slots, 1, out int wIdx, out var wAb))
                {
                    if (altFireBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (inBlockedStance || ValidateSlotBeforeAim(world, commandHero, commandHero, wIdx, wAb, 1))
                    {
                        if (!inBlockedStance && wAb.RequiresUnitTargetFor(commandHero) && commandHero.Casting != wAb)
                        {
                            QueueFirstPersonAbilityCast(world, commandHero, 1, wIdx, wAb, fpAimPoint, bypassUnitTarget: false);
                            return;
                        }
                        var wPoint = fpAimPoint;
                        int enemyId = PickCenterCrosshairEnemy(world, commandHero, wAb.RangeHintFor(commandHero));
                        if (enemyId >= 0 && world.GetUnit(enemyId) is Unit eu)
                            wPoint = eu.Position;
                        QueueCommandOrder(Order.Cast(wIdx, wPoint));
                        return;
                    }
                }

                // 7. Primary Fire (default LMB -> slot 0 Q; supports tap or hold-to-fire; fresh tap releases R/T)
                bool fireTapped = fireBind.WasPressedRaw(keyboard, mouse);
                bool fireHeld = !inBlockedStance && fireBind.IsHeldRaw(keyboard, mouse);
                if ((fireTapped || fireHeld) && TryGetFpSlotAbility(world, commandHero, slots, 0, out int qIdx, out var qAb))
                {
                    if (fireBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (inBlockedStance)
                    {
                        if (fireTapped)
                        {
                            QueueCommandOrder(Order.Cast(qIdx, fpLookFarPoint));
                            return;
                        }
                    }
                    else if (qAb.IsReady && commandHero.Casting == null && commandHero.Dash == null)
                    {
                        if (!qAb.CanUseInCurrentState(world, commandHero))
                        {
                            if (fireTapped)
                            {
                                string rKey = reloadBind.FormatShort();
                                if (string.IsNullOrEmpty(rKey)) rKey = "R";
                                NotifyRejected(0, $"НЕТ ПАТРОНОВ ({rKey})");
                            }
                        }
                        else if (qAb.RequiresUnitTargetFor(commandHero))
                        {
                            if (fireTapped)
                            {
                                QueueFirstPersonAbilityCast(world, commandHero, 0, qIdx, qAb, fpLookFarPoint, bypassUnitTarget: false);
                                return;
                            }
                        }
                        else
                        {
                            float shotPitch = ResolveFirstPersonShotPitch(camFwd);
                            QueueCommandOrder(Order.CastVector(qIdx, fpLookFarPoint, shotPitch));
                            return;
                        }
                    }
                    else if (fireTapped && !qAb.IsReady && !qAb.CanUseInCurrentState(world, commandHero) && !qAb.RequiresUnitTargetFor(commandHero))
                    {
                        // Allow buffering a tap slightly before the 0.45 s shot cooldown ends.
                        float shotPitch = ResolveFirstPersonShotPitch(camFwd);
                        QueueCommandOrder(Order.CastVector(qIdx, fpLookFarPoint, shotPitch));
                        return;
                    }
                }
            }

            // 8. Items (1..6, normal item binds; targeted items require a locked in-range enemy, point items fire where you look)
            if (TryHandleFirstPersonItems(world, commandHero, settings, keyboard, mouse, itemSlotMap, camPos, camFwd, dir2))
                return;

            // 9. Apply continuous WASD movement or standing look-aim.
            if (inBlockedStance)
            {
                fpWasMoving = false;
                if (freshMovePress && wantMove)
                {
                    var moveGoal = commandHero.Position + moveDir * 180f;
                    QueueCommandOrder(Order.MoveFacing(moveGoal, lookYaw));
                }
                return;
            }

            if (wantMove)
            {
                var moveGoal = commandHero.Position + moveDir * 180f;
                QueueCommandOrder(Order.MoveFacing(moveGoal, lookYaw, jump: wantJump), continuous: !jumpPressed);
                fpWasMoving = true;
            }
            else if (wantJump)
            {
                fpWasMoving = false;
                QueueCommandOrder(Order.StandFacing(lookYaw, jump: true), continuous: !jumpPressed);
            }
            else if (fpWasMoving)
            {
                fpWasMoving = false;
                QueueCommandOrder(Order.StandFacing(lookYaw).WithNoCancel());
            }
            else
            {
                QueueCommandOrder(Order.Aim(fpLookFarPoint), continuous: true);
            }
        }

        void ResolveFirstPersonCameraBasis(
            Unit fallbackUnit, out Vector3 camPos, out Vector3 camFwd,
            out System.Numerics.Vector2 dir2, out System.Numerics.Vector2 right2, out float lookYaw)
        {
            camPos = followCam != null && followCam.IsFirstPersonActive
                ? followCam.FirstPersonCameraPos
                : (cam != null ? cam.transform.position : WorldScale.ToWorld(fallbackUnit.Position) + Vector3.up * 1.5f);
            camFwd = followCam != null && followCam.IsFirstPersonActive
                ? followCam.FirstPersonForward
                : (cam != null ? cam.transform.forward : new Vector3(fallbackUnit.Facing.X, 0f, fallbackUnit.Facing.Y));

            dir2 = new System.Numerics.Vector2(camFwd.x, camFwd.z);
            if (dir2.LengthSquared() < 1e-5f) dir2 = MasterCore.SafeForward(fallbackUnit);
            else dir2 = System.Numerics.Vector2.Normalize(dir2);
            right2 = new System.Numerics.Vector2(dir2.Y, -dir2.X);
            lookYaw = Mathf.Atan2(dir2.Y, dir2.X);
        }

        bool TryHandleFirstPersonItems(
            Simulation world, Unit commandHero, GameSettings settings,
            Keyboard keyboard, Mouse mouse, int[] itemSlotMap,
            Vector3 camPos, Vector3 camFwd, System.Numerics.Vector2 dir2)
        {
            for (int keySlot = 0; keySlot < GameSettings.ItemSlotCount; keySlot++)
            {
                var itemBind = settings.GetItemBind(keySlot);
                if (!itemBind.WasPressedRaw(keyboard, mouse)) continue;
                if (itemBind.UsesWheel) ConsumedWheelThisFrame = true;
                bool selfCast = settings.IsSelfCastActiveFor(itemBind, keyboard, mouse);

                int actualSlot = itemSlotMap != null && keySlot < itemSlotMap.Length ? itemSlotMap[keySlot] : keySlot;
                if (actualSlot < 0 || actualSlot >= ItemCatalog.MainSlotCount) continue;
                var slotData = commandHero.Inventory[actualSlot];
                if (slotData.IsEmpty || !ItemCatalog.IsActive(slotData.Id)) continue;
                if (world.Rounds.InBuyPhase && !ItemCatalog.UsableInBuyPhase(slotData.Id))
                {
                    NotifyRejected(-1, "ФАЗА ПОКУПКИ");
                    return true;
                }

                float inputLead = RemoteInputLeadSeconds();
                var targetKind = ItemCatalog.TargetKindOf(slotData.Id);
                if (targetKind == ItemTargetKind.NoTarget)
                {
                    if (IsHardStunned(commandHero)) { NotifyRejected(-1, "ОГЛУШЕНИЕ"); return true; }
                    if (IsHardSilenced(commandHero)) { NotifyRejected(-1, "БЕЗМОЛВИЕ"); return true; }
                    bool batRecastReady = slotData.Id == ItemId.Bat && BatRecastModifier.Of(commandHero)?.CanRecastNow == true;
                    if (!slotData.IsReady && !batRecastReady && (inputLead <= 0f || slotData.CooldownRemaining > inputLead))
                    {
                        NotifyRejected(-1, "ПЕРЕЗАРЯДКА");
                        return true;
                    }
                    QueueCommandOrder(Order.UseItem(actualSlot));
                    return true;
                }
                if (targetKind == ItemTargetKind.EnemyHeroPicker)
                {
                    if (selfCast)
                    {
                        NotifyRejected(-1, "НЕЛЬЗЯ НА СЕБЯ");
                        return true;
                    }
                    hud?.ToggleContractPicker(commandHero, actualSlot);
                    return true;
                }
                if (targetKind == ItemTargetKind.Point)
                {
                    if (IsHardStunned(commandHero)) { NotifyRejected(-1, "ОГЛУШЕНИЕ"); return true; }
                    if (IsHardSilenced(commandHero)) { NotifyRejected(-1, "БЕЗМОЛВИЕ"); return true; }
                    if (!slotData.IsReady && (inputLead <= 0f || slotData.CooldownRemaining > inputLead))
                    {
                        NotifyRejected(-1, "ПЕРЕЗАРЯДКА");
                        return true;
                    }
                    System.Numerics.Vector2 itemPoint;
                    if (selfCast)
                    {
                        itemPoint = commandHero.Position;
                    }
                    else if (slotData.Id == ItemId.PigBrickPoint || slotData.Id == ItemId.FatePig || slotData.Id == ItemId.MegaPigShroom)
                    {
                        float maxRange = ItemCatalog.CastRange(slotData.Id);
                        if (maxRange <= 0f) maxRange = Mathf.Max(ItemCatalog.PigBrickPointDistance, 1200f);
                        itemPoint = commandHero.Position + dir2 * maxRange;
                    }
                    else
                    {
                        float maxRange = ItemCatalog.CastRange(slotData.Id);
                        if (maxRange <= 0f) maxRange = 1200f;
                        itemPoint = ResolveFirstPersonPointItemPoint(commandHero, camPos, camFwd, dir2, maxRange);
                    }
                    QueueCommandOrder(Order.UseItem(actualSlot, itemPoint));
                    return true;
                }
                if (targetKind == ItemTargetKind.Building)
                {
                    if (selfCast)
                    {
                        NotifyRejected(-1, "НЕЛЬЗЯ НА СЕБЯ");
                        return true;
                    }
                    if (IsHardStunned(commandHero)) { NotifyRejected(-1, "ОГЛУШЕНИЕ"); return true; }
                    if (IsHardSilenced(commandHero)) { NotifyRejected(-1, "БЕЗМОЛВИЕ"); return true; }
                    if (!slotData.IsReady && (inputLead <= 0f || slotData.CooldownRemaining > inputLead))
                    {
                        NotifyRejected(-1, "ПЕРЕЗАРЯДКА");
                        return true;
                    }
                    float maxRange = ItemCatalog.CastRange(slotData.Id);
                    var fallbackPt = ResolveFirstPersonPointItemPoint(commandHero, camPos, camFwd, dir2, maxRange > 0f ? maxRange : 600f);
                    if (MapWorld.Current == null
                        || !MapWorld.Current.TryPickBuilding(new Ray(camPos, camFwd), fallbackPt, out int bId, out _)
                        || !(world.Nav?.GetBuilding(bId) is MapBuildingDef fpBuilding))
                    {
                        NotifyRejected(-1, "НУЖНО ЗДАНИЕ");
                        return true;
                    }
                    if (world.HasTeamInfestedBuilding(commandHero, bId))
                    {
                        NotifyRejected(-1, "УЖЕ ЗАРАЖЕНО");
                        return true;
                    }
                    if (maxRange > 0f && fpBuilding.DistanceToEdgeSq(commandHero.Position, world.Nav.Cell * 0.5f, out _) > maxRange * maxRange)
                    {
                        NotifyRejected(-1, "ВНЕ ДАЛЬНОСТИ");
                        return true;
                    }
                    QueueCommandOrder(Order.UseItem(actualSlot, fpBuilding.Center));
                    return true;
                }
                if (targetKind == ItemTargetKind.UnitEnemy)
                {
                    if (selfCast)
                    {
                        NotifyRejected(-1, "НЕЛЬЗЯ НА СЕБЯ");
                        return true;
                    }
                    int targetId = FirstPersonLockedTargetId;
                    var target = targetId >= 0 ? world.GetUnit(targetId) : null;
                    if (target == null || !world.AreHostile(commandHero, target) || !IsValidFirstPersonEnemyTarget(world, commandHero, target))
                    {
                        NotifyRejected(-1, "НЕТ ЦЕЛИ");
                        return true;
                    }
                    float range = ItemCatalog.CastRange(slotData.Id);
                    var seenPos = world.SeenPosition(commandHero, target);
                    if (range > 0f && System.Numerics.Vector2.DistanceSquared(commandHero.Position, seenPos) > range * range)
                    {
                        NotifyRejected(-1, "ЦЕЛЬ ВНЕ ДАЛЬНОСТИ");
                        return true;
                    }
                    if (IsHardStunned(commandHero)) { NotifyRejected(-1, "ОГЛУШЕНИЕ"); return true; }
                    if (IsHardSilenced(commandHero)) { NotifyRejected(-1, "БЕЗМОЛВИЕ"); return true; }
                    if (!slotData.IsReady && (inputLead <= 0f || slotData.CooldownRemaining > inputLead))
                    {
                        NotifyRejected(-1, "ПЕРЕЗАРЯДКА");
                        return true;
                    }
                    QueueCommandOrder(Order.UseItem(actualSlot, seenPos, targetId));
                    views?.FlashOrderRing(targetId, isEnemy: true);
                    return true;
                }
            }
            return false;
        }

        static float ResolveFirstPersonShotPitch(Vector3 camFwd) =>
            Mathf.Clamp(Mathf.Asin(Mathf.Clamp(camFwd.y, -0.97f, 0.97f)), -1.32f, 1.32f);

        System.Numerics.Vector2 ResolveFirstPersonAimPoint(
            Unit hero, Vector3 camPos, Vector3 camFwd, System.Numerics.Vector2 dir2, System.Numerics.Vector2 fallbackFar)
        {
            const float maxAimRange = 2500f;
            if (TryRayFirstPersonGroundOrWall(camPos, camFwd, maxAimRange, out var hitSim))
            {
                float distSim = System.Numerics.Vector2.Distance(hero.Position, hitSim);
                if (distSim <= maxAimRange)
                    return distSim < 60f ? hero.Position + dir2 * 60f : hitSim;
            }
            return fallbackFar;
        }

        static System.Numerics.Vector2 ResolveFirstPersonPointItemPoint(
            Unit hero, Vector3 camPos, Vector3 camFwd, System.Numerics.Vector2 dir2, float maxRange)
        {
            if (TryRayFirstPersonGroundOrWall(camPos, camFwd, maxRange, out var hitSim))
            {
                float distSim = System.Numerics.Vector2.Distance(hero.Position, hitSim);
                if (distSim <= maxRange)
                    return distSim < 40f ? hero.Position + dir2 * 40f : hitSim;
            }
            return hero.Position + dir2 * maxRange;
        }

        static bool TryRayFirstPersonGroundOrWall(
            Vector3 camPos, Vector3 camFwd, float maxSimRange, out System.Numerics.Vector2 hitSim)
        {
            hitSim = default;
            var ray = new Ray(camPos, camFwd);
            if (MapWorld.Current != null)
                return MapWorld.Current.RayGroundOrWall(ray, maxSimRange, out hitSim);

            if (camFwd.y < -0.01f)
            {
                float heroGroundY = WorldScale.GroundY(camPos.x, camPos.z);
                var plane = new Plane(Vector3.up, new Vector3(0f, heroGroundY, 0f));
                if (plane.Raycast(ray, out float distM) && distM > 0.1f)
                {
                    hitSim = WorldScale.ToSim(ray.GetPoint(distM));
                    return true;
                }
            }
            return false;
        }

        static bool IsValidFirstPersonEnemyTarget(Simulation world, Unit commandHero, Unit target)
        {
            if (world == null || commandHero == null || target == null) return false;
            if (target.Id == commandHero.Id || !target.IsAlive || !target.IsTargetable) return false;
            if (target.Kind == UnitKind.Ward) return false;
            if (target.Kind == UnitKind.Master && target.MasterState == MasterState.Parked) return false;
            if (!world.CanHitEnemy(commandHero, target, isDirect: true)) return false;
            if (!world.IsVisibleTo(target, commandHero) || world.IsCamouflagedFrom(target, commandHero)) return false;
            return true;
        }

        void QueueFirstPersonAbilityCast(
            Simulation world, Unit commandHero, int slot, int abilityIndex, Ability ab,
            System.Numerics.Vector2 fallbackPoint, bool bypassUnitTarget)
        {
            if (!bypassUnitTarget && ab != null && ab.RequiresUnitTargetFor(commandHero) && commandHero.Casting != ab)
            {
                int targetId = FirstPersonLockedTargetId;
                var target = targetId >= 0 ? world.GetUnit(targetId) : null;
                if (target != null && ab.IsValidTarget(world, commandHero, CastTarget.On(target)))
                {
                    var seenPos = world.SeenPosition(commandHero, target);
                    float range = ab.UnitCastRangeFor(commandHero);
                    if (range <= 0f) range = ab.RangeHintFor(commandHero);
                    if (range <= 0f || System.Numerics.Vector2.DistanceSquared(commandHero.Position, seenPos) <= range * range)
                    {
                        QueueCommandOrder(Order.CastOn(abilityIndex, targetId, seenPos));
                        views?.FlashOrderRing(targetId, isEnemy: commandHero.IsSkillOpponent(target));
                    }
                    else
                    {
                        NotifyRejected(slot, "ЦЕЛЬ ВНЕ ДАЛЬНОСТИ");
                    }
                    return;
                }
                if (!ab.AllowsPointTarget(commandHero))
                {
                    NotifyRejected(slot, "НЕТ ЦЕЛИ");
                    return;
                }
            }
            QueueCommandOrder(Order.Cast(abilityIndex, fallbackPoint));
        }

        void PickFirstPersonLookTarget(
            Simulation world, Unit commandHero,
            out int lockedId, out bool inItemRange, out float itemRange,
            Unit master = null)
        {
            lockedId = -1;
            inItemRange = false;
            itemRange = 0f;

            if (world == null || commandHero == null) return;
            var anchorHero = master != null ? (world.GetMasterTargetHero(master) ?? commandHero) : commandHero;

            float activeItemRange = 0f;
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
            {
                var slot = commandHero.Inventory[s];
                if (slot.IsEmpty || !ItemCatalog.IsActive(slot.Id)) continue;
                if (ItemCatalog.TargetKindOf(slot.Id) != ItemTargetKind.UnitEnemy) continue;
                float r = ItemCatalog.CastRange(slot.Id);
                if (r > activeItemRange) activeItemRange = r;
            }
            itemRange = activeItemRange;

            bool hasMasterTargetAbility = false;
            if (master != null)
            {
                var masterSlots = Loadouts.Slots(master.Loadout);
                for (int s = 0; s < masterSlots.Count; s++)
                {
                    if (!TryGetFpSlotAbility(world, master, masterSlots, s, out _, out var ab)) continue;
                    if (!ab.RequiresUnitTargetFor(master) && !ab.AllowsOptionalUnitTarget(master) && !ab.SnapsToLockedEnemyMaster(master)) continue;
                    hasMasterTargetAbility = true;
                    float r = ab.UnitCastRangeFor(master);
                    if (r <= 0f) r = ab.RangeHintFor(master);
                    if (r > itemRange) itemRange = r;
                }
            }
            else if (itemRange <= 0f)
            {
                for (int i = 0; i < commandHero.Abilities.Count; i++)
                {
                    var ab = world.ActiveForm(commandHero, i);
                    if (ab == null || ab.IsPassiveFor(commandHero) || !ab.RequiresUnitTargetFor(commandHero)) continue;
                    float r = ab.UnitCastRangeFor(commandHero);
                    if (r <= 0f) r = ab.RangeHintFor(commandHero);
                    if (r > itemRange) itemRange = r;
                }
            }
            if (itemRange <= 0f)
                itemRange = ItemCatalog.CastRange(ItemId.PigBrick);
            if (itemRange <= 0f)
                itemRange = 585f;

            lockedId = PickFirstPersonEnemyNearCrosshair(
                world, anchorHero,
                lockRadiusPx: ResolveFirstPersonLockRadiusPx(),
                maxAcquireDist: Mathf.Max(FirstPersonLockMaxAcquireDist, itemRange),
                preferredRange: itemRange,
                out inItemRange);

            if (master != null && hasMasterTargetAbility && lockedId >= 0 && world.GetUnit(lockedId) is Unit lockedUnit)
                inItemRange = IsFirstPersonMasterLockedTargetInRange(world, commandHero, master, lockedUnit, activeItemRange);
        }

        int PickFirstPersonEnemyNearCrosshair(
            Simulation world, Unit commandHero,
            float lockRadiusPx, float maxAcquireDist, float preferredRange,
            out bool inPreferredRange)
        {
            inPreferredRange = false;
            if (world == null || commandHero == null) return -1;

            var activeCam = cam != null ? cam : HudChrome.MainCamera;
            if (activeCam == null || Screen.width <= 0 || Screen.height <= 0) return -1;

            var screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            int directHitId = TargetUnderCursor(world, commandHero, screenCenter, commandHero.Id);

            int bestId = -1;
            bool bestInRange = false;
            float bestScore = float.MaxValue;

            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidFirstPersonEnemyTarget(world, commandHero, u)) continue;

                var seenPos = world.SeenPosition(commandHero, u);
                float dist = System.Numerics.Vector2.Distance(commandHero.Position, seenPos);
                if (dist > maxAcquireDist) continue;

                bool isDirectHit = u.Id == directHitId;
                bool inRange = preferredRange > 0f && dist <= preferredRange;
                float score;
                if (isDirectHit)
                {
                    // Direct 3D capsule hit under center crosshair always takes top priority inside tight clusters.
                    score = -10000f + dist * 0.002f;
                }
                else
                {
                    ResolveFirstPersonTargetVerticalSegment(world, views, u, seenPos, out var feetWorld, out var torsoWorld, out var headWorld);
                    if (!TryMeasureFirstPersonBodyScreenDistance(activeCam, screenCenter, feetWorld, torsoWorld, headWorld, out float segDist))
                        continue;
                    if (segDist > lockRadiusPx) continue;
                    score = segDist - (inRange ? 4f : 0f) + dist * 0.002f;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestId = u.Id;
                    bestInRange = inRange;
                }
            }

            inPreferredRange = bestInRange;
            return bestId;
        }

        internal static void ResolveFirstPersonTargetVerticalSegment(
            Simulation world, UnitViews unitViews, Unit target, System.Numerics.Vector2 seenPos,
            out Vector3 feetWorld, out Vector3 torsoWorld, out Vector3 headWorld)
        {
            float headM = target.Kind == UnitKind.Master && target.MasterIsLenCat
                ? 0.90f
                : Mathf.Max(1.15f, Loadouts.HeadHeight(target.Loadout) * WorldScale.MetersPerUnit);
            float torsoOffsetM = target.Kind == UnitKind.Master && target.MasterIsLenCat
                ? 0.45f
                : Mathf.Max(0.65f, headM * 0.55f);
            Vector3 basePos;
            if (unitViews != null && unitViews.Drawn(target.Id, out _) is Transform tr && tr != null && tr.gameObject.activeSelf)
            {
                basePos = tr.position;
            }
            else
            {
                float unitHeightM = world != null ? world.UnitHeight(target) * WorldScale.MetersPerUnit : 0f;
                basePos = WorldScale.ToWorld(seenPos) + Vector3.up * unitHeightM;
            }
            feetWorld = basePos;
            torsoWorld = basePos + Vector3.up * torsoOffsetM;
            headWorld = basePos + Vector3.up * headM;
        }

        static bool TryMeasureFirstPersonBodyScreenDistance(
            Camera activeCam, Vector2 screenCenter,
            Vector3 feetWorld, Vector3 torsoWorld, Vector3 headWorld,
            out float segDist)
        {
            segDist = float.MaxValue;
            var camPos = activeCam.transform.position;
            var camFwd = activeCam.transform.forward;
            float clipDist = Mathf.Max(activeCam.nearClipPlane + 0.05f, 0.12f);

            Vector3 a = feetWorld;
            Vector3 b = headWorld;
            float za = Vector3.Dot(a - camPos, camFwd);
            float zb = Vector3.Dot(b - camPos, camFwd);
            if (za <= clipDist && zb <= clipDist)
                return false;

            if (za < clipDist)
            {
                float t = (clipDist - za) / Mathf.Max(1e-5f, zb - za);
                a = Vector3.Lerp(a, b, Mathf.Clamp01(t));
            }
            else if (zb < clipDist)
            {
                float t = (clipDist - zb) / Mathf.Max(1e-5f, za - zb);
                b = Vector3.Lerp(b, a, Mathf.Clamp01(t));
            }

            Vector3 sa3 = activeCam.WorldToScreenPoint(a);
            Vector3 sb3 = activeCam.WorldToScreenPoint(b);
            bool valid = false;
            if (sa3.z > 0.05f && sb3.z > 0.05f)
            {
                segDist = DistancePointToSegment2D(screenCenter, new Vector2(sa3.x, sa3.y), new Vector2(sb3.x, sb3.y));
                valid = true;
            }
            if (Vector3.Dot(torsoWorld - camPos, camFwd) > clipDist)
            {
                Vector3 st3 = activeCam.WorldToScreenPoint(torsoWorld);
                if (st3.z > 0.05f)
                {
                    float torsoDist = Vector2.Distance(new Vector2(st3.x, st3.y), screenCenter);
                    if (!valid || torsoDist < segDist)
                    {
                        segDist = torsoDist;
                        valid = true;
                    }
                }
            }
            return valid;
        }

        static float DistancePointToSegment2D(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float abLenSq = ab.sqrMagnitude;
            if (abLenSq <= 1e-6f)
                return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        int PickCenterCrosshairEnemy(Simulation world, Unit commandHero, float maxRange)
        {
            float assistRadiusPx = Mathf.Max(FirstPersonCenterAssistMinRadiusPx, Screen.height * FirstPersonCenterAssistHeightFraction);
            float acquireDist = maxRange > 0f ? maxRange : FirstPersonLockMaxAcquireDist;
            return PickFirstPersonEnemyNearCrosshair(world, commandHero, assistRadiusPx, acquireDist, preferredRange: 0f, out _);
        }

        static bool TryGetFpSlotAbility(Simulation world, Unit caster, IReadOnlyList<int> slots, int slot, out int abilityIndex, out Ability active)
        {
            abilityIndex = -1;
            active = null;
            if (slots == null || slot < 0 || slot >= slots.Count) return false;
            int idx = slots[slot];
            if (idx < 0 || idx >= caster.Abilities.Count || !world.IsSlotVisible(caster, idx)) return false;
            var ab = world.ActiveForm(caster, idx);
            if (ab == null || ab.IsPassiveFor(caster)) return false;
            abilityIndex = idx;
            active = ab;
            return true;
        }

        static bool IsBoundInFirstPerson(GameSettings settings, InputBind bind)
        {
            for (int i = 0; i < GameSettings.FirstPersonBindCount; i++)
                if (settings.GetFirstPersonBind((FirstPersonBinding)i) == bind)
                    return true;
            return false;
        }
    }
}
