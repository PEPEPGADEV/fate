using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    // Right mouse (hold) = move; slot binds cast at the ground cursor; attack-move + left click = attack-move.
    [DefaultExecutionOrder(0)]
    public sealed partial class PlayerInput : MonoBehaviour
    {
        [SerializeField] GameNet net;
        [SerializeField] Camera cam;
        GameHud hud;
        UnitViews views;
        FollowCamera followCam;
        int aimingW = -1;
        int lastOwnId = -1;
        string lastOwnLoadout;
        float comboAngle;
        int armedSlot = -1;
        int armedItemSlot = -1;
        int releaseAimSlot = -1;
        int releaseAimItemSlot = -1;
        bool attackArmed;
        bool attackReleaseArmed;
        bool suppressRmbMoveUntilRelease;
        bool controllingMaster;
        int inspectedUnitId = -1;
        float nextHeldMovePulseTime;
        float nextHeldMoveSendTime;
        System.Numerics.Vector2 lastHeldMovePoint;

        const float HeldMovePulseInterval = 0.18f;

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        public int ArmedSlot => armedSlot >= 0 ? armedSlot : releaseAimSlot;
        public int ArmedItemSlot => armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;
        public bool IsAttackArmed => attackArmed || attackReleaseArmed;
        public bool ControllingMaster => controllingMaster;
        public int InspectedUnitId => inspectedUnitId;
        public int HoveredSlot { get; internal set; } = -1;
        public int HoveredItemSlot { get; internal set; } = -1;
        public bool ConsumedWheelThisFrame { get; private set; }

        public void InspectUnit(int unitId)
        {
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            var master = own != null && world != null ? world.GetMaster(own) : null;
            if (own != null && unitId == own.Id) SetControllingMaster(false);
            else if (master != null && unitId == master.Id) SetControllingMaster(true);
            else inspectedUnitId = unitId;
            if (views != null && unitId >= 0)
            {
                var target = world?.GetUnit(unitId);
                views.FlashOrderRing(unitId, isEnemy: target != null && own != null && target.Team != own.Team);
            }
        }

        public bool TryClearInspect()
        {
            if (inspectedUnitId < 0) return false;
            inspectedUnitId = -1;
            return true;
        }

        public void SetControllingMaster(bool value)
        {
            inspectedUnitId = -1;
            if (controllingMaster == value) return;
            controllingMaster = value;
            attackArmed = false;
            attackReleaseArmed = false;
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimItemSlot = -1;
            aimingW = -1;
            HoveredSlot = -1;
            HoveredItemSlot = -1;
            if (hud != null)
            {
                hud.ClearDashRoute();
                hud.ClearRangeCircle();
                hud.ClearCursorRing();
            }
        }

        public void ToggleMasterControl() => SetControllingMaster(!controllingMaster);

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            if (cam == null) cam = Camera.main;
            hud = FindFirstObjectByType<GameHud>();
            views = FindFirstObjectByType<UnitViews>();
            followCam = cam != null ? cam.GetComponent<FollowCamera>() : null;
            if (followCam == null) followCam = FindFirstObjectByType<FollowCamera>();
        }

        void Update()
        {
            ConsumedWheelThisFrame = false;
            var settings = GameSettings.Current;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.isPressed)
                suppressRmbMoveUntilRelease = false;

            // Text entry in a dock setting takes precedence over ability keys.
            bool hudAlive = hud != null;
            var keyboard = hudAlive && hud.SuppressCombatInput ? null : Keyboard.current;
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            int ownId = own?.Id ?? -1;
            string ownLoadout = own?.Loadout;
            if (ownId != lastOwnId || ownLoadout != lastOwnLoadout)
            {
                lastOwnId = ownId;
                lastOwnLoadout = ownLoadout;
                controllingMaster = false;
                inspectedUnitId = -1;
                attackArmed = false;
                attackReleaseArmed = false;
                armedSlot = -1;
                armedItemSlot = -1;
                releaseAimSlot = -1;
                releaseAimItemSlot = -1;
                aimingW = -1;
                HoveredItemSlot = -1;
            }

            var master = own != null && world != null ? world.GetMaster(own) : null;
            if (own != null && !(hudAlive && hud.LobbyBlocking) && !(hudAlive && hud.SuppressCombatInput))
            {
                var selectHeroBind = settings.GetActionBind(ActionBinding.SelectHero);
                if (selectHeroBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (selectHeroBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (controllingMaster || inspectedUnitId >= 0)
                        SetControllingMaster(false);
                    else if (views != null && followCam != null && views.Drawn(own.Id, out _) is Transform heroTr && heroTr != null)
                        followCam.CenterOn(heroTr.position);
                    if (views != null) views.FlashOrderRing(own.Id, isEnemy: false);
                }

                if (master != null)
                {
                    var selectMasterBind = settings.GetActionBind(ActionBinding.SelectMaster);
                    if (selectMasterBind.WasPressedThisFrame(keyboard, mouse))
                    {
                        if (selectMasterBind.UsesWheel) ConsumedWheelThisFrame = true;
                        if (!controllingMaster || inspectedUnitId >= 0)
                            SetControllingMaster(true);
                        else if (master.MasterState == MasterState.Active && views != null && followCam != null
                            && views.Drawn(master.Id, out _) is Transform masterTr && masterTr != null)
                            followCam.CenterOn(masterTr.position);
                        if (views != null && master.MasterState != MasterState.Parked) views.FlashOrderRing(master.Id, isEnemy: false);
                    }

                    var switchBind = settings.GetActionBind(ActionBinding.SwitchControl);
                    if (switchBind.WasPressedThisFrame(keyboard, mouse))
                    {
                        if (switchBind.UsesWheel) ConsumedWheelThisFrame = true;
                        ToggleMasterControl();
                    }
                }
            }
            if (controllingMaster && master == null) controllingMaster = false;
            ValidateInspectedUnit(world, own, master);

            var controlled = controllingMaster && master != null ? master : own;
            bool forMaster = controlled != null && controlled.Kind == UnitKind.Master;

            if (controlled == null || !controlled.IsAlive || controlled.IsStunned
                || (forMaster && (own == null || !own.IsAlive || controlled.MasterState == MasterState.Downed)))
            {
                attackArmed = false;
                attackReleaseArmed = false;
                armedSlot = -1;
                armedItemSlot = -1;
                releaseAimSlot = -1;
                releaseAimItemSlot = -1;
            }

            var slots = Loadouts.Slots(controlled?.Loadout);
            var mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            var point = default(System.Numerics.Vector2);
            bool overWorld = net.Client != null && mouse != null && (hud == null || !hud.BlocksWorldInput(mousePos));
            bool worldInput = overWorld && CursorOnGround(mouse, out point);

            bool comboFlight = !forMaster && ZenitsuCombo.Of(own)?.InFlight == true;
            var w = !forMaster && !comboFlight && own?.Loadout == Loadouts.Zenitsu && world != null
                ? world.ActiveForm(own, slots[1]) as ZenitsuW : null;
            bool releaseW = comboFlight || forMaster ? false : UpdateWAim(world, own, w, settings, keyboard, mouse, worldInput, point);

            if (comboFlight)
            {
                aimingW = -1;
                if (armedSlot != 0) armedSlot = -1;
                if (releaseAimSlot != 0) releaseAimSlot = -1;
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                attackArmed = false;
                attackReleaseArmed = false;
                if (worldInput)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll != 0f) comboAngle = (comboAngle + Mathf.Sign(scroll) * 5f * Mathf.Deg2Rad) % (2f * Mathf.PI);
                    world.GetArenaBounds(own.Position, out var boundsMin, out var boundsMax);
                    if (ZenitsuCombo.CalculateRoute(point, comboAngle, boundsMin, boundsMax, out var from, out var to))
                    {
                        System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                        route[0] = to;
                        if (hudAlive) hud.ShowDashRoute(from, route);
                    }
                    else if (hudAlive) hud.ClearDashRoute();
                }
                else if (hudAlive) hud.ClearDashRoute();
            }
            else if (forMaster)
            {
                if (hudAlive) hud.ClearDashRoute();
            }

            bool combatActive = own != null && controlled != null && world != null && !(hudAlive && hud.LobbyBlocking) && !(hudAlive && hud.SuppressCombatInput);
            if (!combatActive)
                TryCancelArmedOrder();

            bool hasAimPoint = worldInput || (combatActive && CursorOnGround(mouse, out point));
            var originUnit = forMaster && controlled != null && controlled.MasterState == MasterState.Active ? controlled : own;
            var castPoint = hasAimPoint ? point : (originUnit != null ? originUnit.Position + MasterCore.SafeForward(originUnit) * 200f : default);

            if (combatActive)
            {
                var stopBind = settings.GetActionBind(ActionBinding.Stop);
                if (stopBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (stopBind.UsesWheel) ConsumedWheelThisFrame = true;
                    TryCancelArmedOrder();
                    aimingW = -1;
                    if (hudAlive && !comboFlight) hud.ClearDashRoute();
                    releaseW = false;
                    if (mouse != null && mouse.rightButton.isPressed)
                        suppressRmbMoveUntilRelease = true;
                    net.QueueOrder(Order.Stop().WithMaster(forMaster));
                }

                if (attackReleaseArmed)
                {
                    var heldAtk = settings.GetActionBind(ActionBinding.AttackMove);
                    if (heldAtk.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        attackReleaseArmed = false;
                        ExecuteAttackMove(world, own, castPoint, mousePos, forMaster);
                    }
                    else if (!IsBaseBindHeld(heldAtk, keyboard, mouse))
                    {
                        attackReleaseArmed = false;
                    }
                }

                var attackBind = settings.GetActionBind(ActionBinding.AttackMove);
                if (attackBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (attackBind.UsesWheel) ConsumedWheelThisFrame = true;
                    armedSlot = -1;
                    armedItemSlot = -1;
                    releaseAimSlot = -1;
                    releaseAimItemSlot = -1;
                    var atkMode = settings.GetEffectiveAttackMoveCastMode();
                    if (atkMode == CastMode.Normal)
                    {
                        attackArmed = !attackArmed;
                        attackReleaseArmed = false;
                    }
                    else if (atkMode == CastMode.QuickRelease && !attackBind.UsesWheel)
                    {
                        attackReleaseArmed = true;
                        attackArmed = false;
                    }
                    else
                    {
                        attackArmed = false;
                        attackReleaseArmed = false;
                        ExecuteAttackMove(world, own, castPoint, mousePos, forMaster);
                    }
                }

                var wBind = settings.GetSlotBind(1);
                bool skipWPress = !forMaster && w != null && own.Casting != w && !wBind.IsEmpty
                    && !wBind.UsesWheel && settings.GetEffectiveSlotCastMode(1) == CastMode.QuickRelease;

                if (releaseW)
                    TryCastSlot(world, own, controlled, slots, 1, castPoint, mousePos, comboFlight, forMaster);

                if (releaseAimSlot >= 0)
                {
                    var heldBind = settings.GetSlotBind(releaseAimSlot);
                    if (heldBind.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        int slot = releaseAimSlot;
                        releaseAimSlot = -1;
                        TryCastSlot(world, own, controlled, slots, slot, castPoint, mousePos, comboFlight, forMaster);
                    }
                    else if (!IsBaseBindHeld(heldBind, keyboard, mouse))
                    {
                        releaseAimSlot = -1;
                    }
                }

                for (int i = 0; i < GameSettings.SlotCount; i++)
                {
                    if (skipWPress && i == 1) continue;
                    var bind = settings.GetSlotBind(i);
                    if (!bind.WasPressedThisFrame(keyboard, mouse)) continue;
                    if (bind.UsesWheel) ConsumedWheelThisFrame = true;

                    if (i >= slots.Count || slots[i] < 0) continue;
                    int index = slots[i];
                    if (controlled.Abilities[index].IsPassive || !world.IsSlotVisible(controlled, index)) continue;

                    var active = world.ActiveForm(controlled, index);
                    bool needsAim = (active.AimOnHudClick || active.RequiresUnitTarget) && controlled.Casting != active;
                    var mode = settings.GetEffectiveSlotCastMode(i);

                    if (needsAim && mode == CastMode.Normal)
                    {
                        if ((!forMaster && comboFlight && i == 0) || ValidateSlotBeforeAim(world, own, controlled, index, active, i))
                        {
                            armedSlot = armedSlot == i ? -1 : i;
                            armedItemSlot = -1;
                            releaseAimSlot = -1;
                            releaseAimItemSlot = -1;
                            attackArmed = false;
                            attackReleaseArmed = false;
                        }
                    }
                    else if (needsAim && mode == CastMode.QuickRelease && !bind.UsesWheel)
                    {
                        if ((!forMaster && comboFlight && i == 0) || ValidateSlotBeforeAim(world, own, controlled, index, active, i))
                        {
                            releaseAimSlot = i;
                            armedSlot = -1;
                            armedItemSlot = -1;
                            releaseAimItemSlot = -1;
                            attackArmed = false;
                            attackReleaseArmed = false;
                        }
                    }
                    else
                    {
                        armedItemSlot = -1;
                        releaseAimItemSlot = -1;
                        TryCastSlot(world, own, controlled, slots, i, castPoint, mousePos, comboFlight, forMaster);
                    }
                }

                if (releaseAimItemSlot >= 0)
                {
                    var heldItemBind = settings.GetItemBind(releaseAimItemSlot);
                    if (heldItemBind.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        int slot = releaseAimItemSlot;
                        releaseAimItemSlot = -1;
                        ExecuteTargetedItemSlot(world, own, slot, castPoint, mousePos);
                    }
                    else if (!IsBaseBindHeld(heldItemBind, keyboard, mouse))
                    {
                        releaseAimItemSlot = -1;
                    }
                }

                for (int i = 0; i < GameSettings.ItemSlotCount; i++)
                {
                    var itemBind = settings.GetItemBind(i);
                    if (!itemBind.WasPressedThisFrame(keyboard, mouse)) continue;
                    if (itemBind.UsesWheel) ConsumedWheelThisFrame = true;
                    TriggerItemSlot(i, fromHudClick: false, castPoint, mousePos, itemBind);
                }
            }

            UpdateOverlays(world, own, controlled, slots, settings, mousePos, overWorld, worldInput, point);

            if (!worldInput || mouse == null) return;

            if (armedItemSlot >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int slot = armedItemSlot;
                armedItemSlot = -1;
                ExecuteTargetedItemSlot(world, own, slot, point, mousePos);
            }
            else if (armedSlot >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int slot = armedSlot;
                armedSlot = -1;
                TryCastSlot(world, own, controlled, slots, slot, point, mousePos, comboFlight, forMaster);
            }
            else if (attackArmed && mouse.leftButton.wasPressedThisFrame)
            {
                attackArmed = false;
                ExecuteAttackMove(world, own, point, mousePos, forMaster);
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                int picked = SelectUnitUnderCursor(world, own, mousePos);
                if (picked >= 0 && own != null && picked == own.Id)
                {
                    SetControllingMaster(false);
                    if (views != null) views.FlashOrderRing(picked, isEnemy: false);
                }
                else if (picked >= 0 && master != null && picked == master.Id)
                {
                    SetControllingMaster(true);
                    if (views != null) views.FlashOrderRing(picked, isEnemy: false);
                }
                else if (picked >= 0)
                {
                    inspectedUnitId = picked;
                    var pickedUnit = world.GetUnit(picked);
                    if (views != null) views.FlashOrderRing(picked, isEnemy: pickedUnit != null && own != null && pickedUnit.Team != own.Team);
                }
                else if (inspectedUnitId >= 0)
                {
                    inspectedUnitId = -1;
                }
            }
            else
            {
                bool rmbDown = mouse.rightButton.wasPressedThisFrame;
                bool rmbHeld = settings.AutoRepeatRightMouse && mouse.rightButton.isPressed && !suppressRmbMoveUntilRelease;
                if (rmbDown || rmbHeld)
                {
                    bool hadAim = armedSlot >= 0 || armedItemSlot >= 0 || releaseAimSlot >= 0
                        || releaseAimItemSlot >= 0 || attackArmed || attackReleaseArmed || aimingW >= 0;
                    attackArmed = false;
                    attackReleaseArmed = false;
                    armedSlot = -1;
                    armedItemSlot = -1;
                    releaseAimSlot = -1;
                    releaseAimItemSlot = -1;
                    if (aimingW >= 0)
                    {
                        aimingW = -1;
                        if (hudAlive) hud.ClearDashRoute();
                    }
                    if (rmbDown && hadAim && settings.RightClickCancelsAim)
                    {
                        suppressRmbMoveUntilRelease = true;
                        return;
                    }
                    if ((!hadAim || !settings.RightClickCancelsAim) && !suppressRmbMoveUntilRelease)
                    {
                        int attackTargetId = rmbDown && !forMaster ? EnemyAttackTargetUnderCursor(world, own, mousePos) : -1;
                        if (attackTargetId >= 0)
                        {
                            net.QueueOrder(Order.AttackUnit(attackTargetId, point));
                            if (views != null) views.FlashOrderRing(attackTargetId, isEnemy: true);
                            suppressRmbMoveUntilRelease = true;
                        }
                        else
                        {
                            int allyClickId = -1;
                            if (rmbDown && own != null)
                            {
                                int hoveredRmb = HoverUnitUnderCursor(world, own, mousePos);
                                if (hoveredRmb >= 0 && (controlled == null || hoveredRmb != controlled.Id)
                                    && world.GetUnit(hoveredRmb) is Unit rmbUnit && rmbUnit.Team == own.Team)
                                    allyClickId = hoveredRmb;
                            }
                            if (rmbDown
                                || (point - lastHeldMovePoint).LengthSquared() >= 16f
                                || Time.unscaledTime >= nextHeldMoveSendTime)
                            {
                                lastHeldMovePoint = point;
                                nextHeldMoveSendTime = Time.unscaledTime + 0.05f;
                                net.QueueOrder(Order.Move(point).WithMaster(forMaster), continuous: !rmbDown);
                            }
                            if (rmbDown)
                            {
                                if (allyClickId >= 0 && views != null)
                                    views.FlashOrderRing(allyClickId, isEnemy: false);
                                else if (hudAlive)
                                    hud.ShowGroundClick(point, GameHud.GroundClickKind.Move, 1f);
                                nextHeldMovePulseTime = Time.unscaledTime + HeldMovePulseInterval;
                            }
                            else if (Time.unscaledTime >= nextHeldMovePulseTime)
                            {
                                if (hudAlive) hud.ShowGroundClick(point, GameHud.GroundClickKind.Move, 0.72f);
                                nextHeldMovePulseTime = Time.unscaledTime + HeldMovePulseInterval;
                            }
                        }
                    }
                }
            }
        }

        void NotifyRejected(int slot, string reason)
        {
            if (hud != null) hud.NotifySlotRejected(slot, reason);
        }

        void ExecuteAttackMove(Simulation world, Unit own, System.Numerics.Vector2 point, Vector2 mousePos, bool forMaster)
        {
            bool boostBlinkReady = !forMaster && CombatBoostModifier.Of(own)?.BlinkReady == true;
            int targetId = !forMaster && !boostBlinkReady ? EnemyAttackTargetUnderCursor(world, own, mousePos) : -1;
            if (targetId >= 0)
            {
                net.QueueOrder(Order.AttackUnit(targetId, point));
                if (views != null) views.FlashOrderRing(targetId, isEnemy: true);
                return;
            }
            net.QueueOrder(Order.AttackMove(point).WithMaster(forMaster));
            if (hud != null) hud.ShowGroundClick(point, GameHud.GroundClickKind.AttackMove, 1.05f);
        }

        internal void ClickItemSlot(int slot) =>
            TriggerItemSlot(slot, fromHudClick: true, default, Vector2.zero, default);

        void TriggerItemSlot(int slot, bool fromHudClick, System.Numerics.Vector2 point, Vector2 mousePos, InputBind bind)
        {
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            if (world == null || own == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return;
            var item = own.Inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id)) return;
            if (!own.IsAlive) { NotifyRejected(-1, "ГЕРОЙ ПОГИБ"); return; }
            if (own.IsStunned) { NotifyRejected(-1, "ОГЛУШЕНИЕ"); return; }
            if (own.IsSilenced) { NotifyRejected(-1, "БЕЗМОЛВИЕ"); return; }
            if (!item.IsReady) { NotifyRejected(-1, "ПЕРЕЗАРЯДКА"); return; }

            var targetKind = ItemCatalog.TargetKindOf(item.Id);
            if (targetKind == ItemTargetKind.NoTarget)
            {
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                net.QueueOrder(Order.UseItem(slot));
                return;
            }
            var mode = GameSettings.Current.GetEffectiveItemCastMode(slot);
            if (fromHudClick || mode == CastMode.Normal)
            {
                armedItemSlot = armedItemSlot == slot ? -1 : slot;
                releaseAimItemSlot = -1;
                armedSlot = -1;
                releaseAimSlot = -1;
                attackArmed = false;
                attackReleaseArmed = false;
                return;
            }
            if (mode == CastMode.QuickRelease && !bind.UsesWheel)
            {
                releaseAimItemSlot = slot;
                armedItemSlot = -1;
                armedSlot = -1;
                releaseAimSlot = -1;
                attackArmed = false;
                attackReleaseArmed = false;
                return;
            }
            armedItemSlot = -1;
            releaseAimItemSlot = -1;
            ExecuteTargetedItemSlot(world, own, slot, point, mousePos);
        }

        void ExecuteTargetedItemSlot(Simulation world, Unit own, int slot, System.Numerics.Vector2 point, Vector2 mousePos)
        {
            if (world == null || own == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return;
            var item = own.Inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id) || !item.IsReady) return;
            var targetKind = ItemCatalog.TargetKindOf(item.Id);
            if (targetKind == ItemTargetKind.UnitEnemy)
            {
                int target = TargetUnderCursor(mousePos, own.Id);
                var unitTarget = target >= 0 ? world.GetUnit(target) : null;
                if (unitTarget == null || unitTarget.Team == own.Team)
                {
                    NotifyRejected(-1, "НЕТ ЦЕЛИ");
                    return;
                }
                float range = ItemCatalog.CastRange(item.Id);
                if (range > 0f && System.Numerics.Vector2.DistanceSquared(own.Position, unitTarget.Position) > range * range)
                {
                    NotifyRejected(-1, "ВНЕ ДАЛЬНОСТИ");
                    return;
                }
                net.QueueOrder(Order.UseItem(slot, point, target));
                if (views != null) views.FlashOrderRing(target, isEnemy: true);
                return;
            }
            net.QueueOrder(Order.UseItem(slot, point));
        }

        internal void ClickHudSlot(int slot)
        {
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            if (world == null || own == null) return;
            var controlled = controllingMaster ? world.GetMaster(own) ?? own : own;
            bool forMaster = controlled.Kind == UnitKind.Master;
            var slots = Loadouts.Slots(controlled.Loadout);
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (controlled.Abilities[index].IsPassive) return;
            if (!world.IsSlotVisible(controlled, index)) return;
            var active = world.ActiveForm(controlled, index);

            if (ValidateSlotBeforeAim(world, own, controlled, index, active, slot))
            {
                if ((active.AimOnHudClick || active.RequiresUnitTarget) && controlled.Casting != active)
                {
                    armedSlot = armedSlot == slot ? -1 : slot;
                    releaseAimSlot = -1;
                    armedItemSlot = releaseAimItemSlot = -1;
                    attackArmed = attackReleaseArmed = false;
                    return;
                }
                armedSlot = -1;
                releaseAimSlot = -1;
                armedItemSlot = releaseAimItemSlot = -1;
                attackArmed = attackReleaseArmed = false;
                var originUnit = forMaster && controlled.MasterState == MasterState.Active ? controlled : own;
                var aim = originUnit.Position + MasterCore.SafeForward(originUnit) * 200f;
                if (!forMaster && ZenitsuCombo.Of(own)?.InFlight == true && slot == 0)
                    net.QueueOrder(Order.CastLine(index, own.Position, comboAngle));
                else
                    net.QueueOrder(Order.Cast(index, aim).WithMaster(forMaster));
            }
        }

        void TryCastSlot(Simulation world, Unit own, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            int slot, System.Numerics.Vector2 point, Vector2 mousePos, bool comboFlight, bool forMaster)
        {
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (caster.Abilities[index].IsPassive) return;
            if (!world.IsSlotVisible(caster, index)) return;

            armedSlot = -1;
            releaseAimSlot = -1;
            attackArmed = false;
            var active = world.ActiveForm(caster, index);

            if (!forMaster && comboFlight && slot == 0)
            {
                if (!active.CanUseInCurrentState(world, own))
                {
                    NotifyRejected(slot, "НЕ ГОТОВО");
                    return;
                }
                net.QueueOrder(Order.CastLine(index, point, comboAngle));
                return;
            }

            if (!ValidateSlotBeforeAim(world, own, caster, index, active, slot)) return;

            if (active.RequiresUnitTarget && caster.Casting != active)
            {
                int target = TargetUnderCursor(mousePos, caster.Id);
                if (target < 0)
                {
                    NotifyRejected(slot, "НЕТ ЦЕЛИ");
                    return;
                }
                var unitTarget = world.GetUnit(target);
                if (unitTarget != null && !active.IsValidTarget(world, caster, CastTarget.On(unitTarget)))
                {
                    NotifyRejected(slot, "ВНЕ ДАЛЬНОСТИ");
                    return;
                }
                net.QueueOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                if (views != null) views.FlashOrderRing(target, isEnemy: unitTarget != null && own != null && unitTarget.Team != own.Team);
                return;
            }

            net.QueueOrder(Order.Cast(index, point).WithMaster(forMaster));
        }

        bool ValidateSlotBeforeAim(Simulation world, Unit own, Unit caster, int index, Ability active, int slot)
        {
            if (!own.IsAlive) { NotifyRejected(slot, "ГЕРОЙ ПОГИБ"); return false; }
            var vis = AbilityVisual.For(active);
            if (caster.Kind == UnitKind.Master)
            {
                if (caster.MasterState == MasterState.Downed) { NotifyRejected(slot, "МАСТЕР ПОВЕРЖЕН"); return false; }
                if (caster.IsStunned) { NotifyRejected(slot, "ОГЛУШЕНИЕ"); return false; }
                if (caster.IsSilenced) { NotifyRejected(slot, "БЕЗМОЛВИЕ"); return false; }
                if (active is MasterAbilityBase mb)
                {
                    if (mb.IsCommonSeal ? own.AreSealsRevoked : own.AreMasterAbilitiesRevoked)
                    {
                        NotifyRejected(slot, "ПЕЧАТИ БЛОКИРОВАНЫ");
                        return false;
                    }
                    if (!mb.IsCommonSeal && caster.MasterState == MasterState.LenLastStand)
                    {
                        NotifyRejected(slot, "НЕДОСТУПНО");
                        return false;
                    }
                    if (mb.RequiresHeroUnstunned && own.IsStunned)
                    {
                        NotifyRejected(slot, "ГЕРОЙ ОГЛУШЁН");
                        return false;
                    }
                    if (!active.IsReady)
                    {
                        NotifyRejected(slot, "ПЕРЕЗАРЯДКА");
                        return false;
                    }
                    if (!world.Wtf && caster.MasterMana < mb.ManaCost(caster))
                    {
                        NotifyRejected(slot, "НЕТ ПЕЧАТЕЙ");
                        return false;
                    }
                }
                string masterReason = vis?.RejectReason?.Invoke(world, own, caster, active);
                if (masterReason != null) { NotifyRejected(slot, masterReason); return false; }
                return true;
            }

            if (own.IsStunned && !active.CanUseWhileStunned) { NotifyRejected(slot, "ОГЛУШЕНИЕ"); return false; }
            if (own.IsSilenced) { NotifyRejected(slot, "БЕЗМОЛВИЕ"); return false; }
            if (active.IsLocked(world, own)) { NotifyRejected(slot, "НУЖНА РЕЛИКВИЯ"); return false; }
            if (active.IsExhausted(world, own)) { NotifyRejected(slot, "ИСЧЕРПАНО"); return false; }
            if (!active.IsReady && !active.CanBypassCooldown(own) && own.Casting != active)
            {
                NotifyRejected(slot, "ПЕРЕЗАРЯДКА");
                return false;
            }
            string heroReason = vis?.RejectReason?.Invoke(world, own, caster, active);
            if (heroReason != null) { NotifyRejected(slot, heroReason); return false; }
            return true;
        }


        void ValidateInspectedUnit(Simulation world, Unit own, Unit master)
        {
            if (inspectedUnitId < 0) return;
            if (world == null || own == null || inspectedUnitId == own.Id || (master != null && inspectedUnitId == master.Id))
            {
                inspectedUnitId = -1;
                return;
            }
            var drawnSim = (net != null ? net.Client?.Remote.World : null) ?? world;
            if (drawnSim.GetUnit(inspectedUnitId) == null)
                inspectedUnitId = -1;
        }

        void OnDisable()
        {
            inspectedUnitId = -1;
            aimingW = -1;
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimItemSlot = -1;
            attackArmed = false;
            attackReleaseArmed = false;
            suppressRmbMoveUntilRelease = false;
            HoveredSlot = -1;
            HoveredItemSlot = -1;
            if (hud != null)
            {
                hud.ClearDashRoute();
                hud.ClearRangeCircle();
                hud.ClearCursorRing();
                hud.ClearHoverRing();
                hud.ClearGroundClicks();
            }
            if (views != null) views.ClearHoveredUnit();
            GameCursor.Reset();
        }

        bool CursorOnGround(Mouse mouse, out System.Numerics.Vector2 point)
        {
            if (mouse == null || cam == null) { point = default; return false; }
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (MapWorld.Current != null && MapWorld.Current.RayGround(ray, out point))
                return true;
            if (Ground.Raycast(ray, out float distance))
            {
                point = WorldScale.ToSim(ray.GetPoint(distance));
                return true;
            }
            point = default;
            return false;
        }
    }
}
