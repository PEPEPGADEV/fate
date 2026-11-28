using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    // Right mouse (hold) = move; slot binds cast at the ground cursor; attack-move + left click = attack-move.
    [DefaultExecutionOrder(0)]
    public sealed class PlayerInput : MonoBehaviour
    {
        [SerializeField] GameNet net;
        [SerializeField] Camera cam;
        GameHud hud;
        // Created by ChatGPT/Codex: picking uses the same transforms the player sees.
        UnitViews views;
        // Created by ChatGPT/Codex: only the hero that began aiming can cast W on key release.
        int aimingW = -1;
        int lastOwnId = -1;
        // Created by ChatGPT/Codex: the wheel changes the combo line independently of its cursor position.
        float comboAngle;
        int armedSlot = -1;
        int releaseAimSlot = -1;
        bool attackArmed;
        bool controllingMaster;

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);
        static readonly Key[] ItemHotkeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };

        public int ArmedSlot => armedSlot >= 0 ? armedSlot : releaseAimSlot;
        public bool IsAttackArmed => attackArmed;
        public bool ControllingMaster => controllingMaster;
        public int HoveredSlot { get; internal set; } = -1;
        public bool ConsumedWheelThisFrame { get; private set; }

        public void SetControllingMaster(bool value)
        {
            if (controllingMaster == value) return;
            controllingMaster = value;
            attackArmed = false;
            armedSlot = -1;
            releaseAimSlot = -1;
            aimingW = -1;
            HoveredSlot = -1;
            hud?.ClearDashRoute();
            hud?.ClearRangeCircle();
            hud?.ClearCursorRing();
            hud?.ClearAimReticle();
        }

        public void ToggleMasterControl() => SetControllingMaster(!controllingMaster);

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            if (cam == null) cam = Camera.main;
            hud = FindFirstObjectByType<GameHud>();
            views = FindFirstObjectByType<UnitViews>();
        }

        void Update()
        {
            ConsumedWheelThisFrame = false;
            var settings = GameSettings.Current;
            var mouse = Mouse.current;
            // Created by ChatGPT/Codex: text entry in a dock setting takes precedence over ability keys.
            var keyboard = hud?.SuppressCombatInput == true ? null : Keyboard.current;
            var world = net.Client?.World;
            var own = net.Client?.OwnUnit;
            int ownId = own?.Id ?? -1;
            if (ownId != lastOwnId)
            {
                lastOwnId = ownId;
                controllingMaster = false;
                attackArmed = false;
                armedSlot = -1;
                releaseAimSlot = -1;
                aimingW = -1;
            }

            var master = own != null && world != null ? world.GetMaster(own) : null;
            if (own != null && master != null && !(hud?.LobbyBlocking == true) && !(hud?.SuppressCombatInput == true))
            {
                var switchBind = settings.GetActionBind(ActionBinding.SwitchControl);
                if (switchBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (switchBind.UsesWheel) ConsumedWheelThisFrame = true;
                    ToggleMasterControl();
                }
            }
            if (controllingMaster && master == null) controllingMaster = false;

            var controlled = controllingMaster && master != null ? master : own;
            bool forMaster = controlled != null && controlled.Kind == UnitKind.Master;

            if (controlled == null || !controlled.IsAlive || controlled.IsStunned
                || (forMaster && (own == null || !own.IsAlive || controlled.MasterState == MasterState.Downed)))
            {
                attackArmed = false;
                armedSlot = -1;
                releaseAimSlot = -1;
            }

            var slots = Loadouts.Slots(controlled?.Loadout);
            var mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            var point = default(System.Numerics.Vector2);
            bool overWorld = net.Client != null && mouse != null && (hud == null || !hud.BlocksWorldInput(mousePos));
            bool worldInput = overWorld && CursorOnGround(mouse, out point);

            bool comboFlight = !forMaster && ZenitsuCombo.Of(own)?.InFlight == true;
            var w = !forMaster && !comboFlight && own?.Loadout == Loadouts.Zenitsu && world != null
                ? world.ActiveForm(own, slots[1]) as ZenitsuW : null;
            bool releaseW = comboFlight || forMaster ? false : UpdateWAim(own, w, settings, keyboard, mouse, worldInput, point);

            if (comboFlight)
            {
                aimingW = -1;
                armedSlot = -1;
                releaseAimSlot = -1;
                if (worldInput)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll != 0f) comboAngle = (comboAngle + Mathf.Sign(scroll) * 5f * Mathf.Deg2Rad) % (2f * Mathf.PI);
                    world.GetArenaBounds(own.Position, out var boundsMin, out var boundsMax);
                    if (ZenitsuCombo.CalculateRoute(point, comboAngle, boundsMin, boundsMax, out var from, out var to))
                    {
                        System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                        route[0] = to;
                        hud?.ShowDashRoute(from, route);
                    }
                    else hud?.ClearDashRoute();
                }
                else hud?.ClearDashRoute();
            }
            else if (forMaster)
            {
                hud?.ClearDashRoute();
            }

            bool combatActive = own != null && controlled != null && world != null && !(hud?.LobbyBlocking == true) && !(hud?.SuppressCombatInput == true);
            bool hasAimPoint = worldInput || CursorOnGround(mouse, out point);
            var originUnit = forMaster && controlled != null && controlled.MasterState == MasterState.Active ? controlled : own;
            var castPoint = hasAimPoint ? point : (originUnit != null ? originUnit.Position + MasterCore.SafeForward(originUnit) * 200f : default);

            if (combatActive)
            {
                var attackBind = settings.GetActionBind(ActionBinding.AttackMove);
                if (attackBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (attackBind.UsesWheel) ConsumedWheelThisFrame = true;
                    attackArmed = true;
                    armedSlot = -1;
                    releaseAimSlot = -1;
                }

                bool skipWPress = !forMaster && w != null && own.Casting != w && settings.GetEffectiveSlotCastMode(1) != CastMode.Normal;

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
                }

                for (int i = 0; i < GameSettings.SlotCount; i++)
                {
                    if (skipWPress && i == 1) continue;
                    var bind = settings.GetSlotBind(i);
                    if (!bind.WasPressedThisFrame(keyboard, mouse)) continue;
                    if (bind.UsesWheel) ConsumedWheelThisFrame = true;

                    if (!forMaster && comboFlight && i == 0)
                    {
                        TryCastSlot(world, own, controlled, slots, i, castPoint, mousePos, comboFlight, forMaster);
                        continue;
                    }

                    if (i >= slots.Count || slots[i] < 0) continue;
                    int index = slots[i];
                    if (controlled.Abilities[index].IsPassive || !world.IsSlotVisible(controlled, index)) continue;

                    var active = world.ActiveForm(controlled, index);
                    bool needsAim = (active.AimOnHudClick || active.RequiresUnitTarget) && controlled.Casting != active;
                    var mode = settings.GetEffectiveSlotCastMode(i);

                    if (needsAim && mode == CastMode.Normal)
                    {
                        if (ValidateSlotBeforeAim(world, own, controlled, index, active, i))
                        {
                            armedSlot = armedSlot == i ? -1 : i;
                            releaseAimSlot = -1;
                            attackArmed = false;
                        }
                    }
                    else if (needsAim && mode == CastMode.QuickRelease && !bind.UsesWheel)
                    {
                        if (ValidateSlotBeforeAim(world, own, controlled, index, active, i))
                        {
                            releaseAimSlot = i;
                            armedSlot = -1;
                            attackArmed = false;
                        }
                    }
                    else
                    {
                        TryCastSlot(world, own, controlled, slots, i, castPoint, mousePos, comboFlight, forMaster);
                    }
                }
                if (keyboard != null)
                {
                    for (int i = 0; i < ItemHotkeys.Length; i++)
                    {
                        var key = ItemHotkeys[i];
                        if (!keyboard[key].wasPressedThisFrame) continue;
                        bool claimedBySlot = false;
                        for (int s = 0; s < GameSettings.SlotCount; s++)
                            if (settings.GetSlotBind(s).Key == key) { claimedBySlot = true; break; }
                        if (!claimedBySlot) ClickItemSlot(i);
                    }
                }
            }

            UpdateOverlays(world, own, controlled, slots, settings, mousePos, overWorld, worldInput, point);

            if (!worldInput || mouse == null) return;

            if (armedSlot >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int slot = armedSlot;
                armedSlot = -1;
                TryCastSlot(world, own, controlled, slots, slot, point, mousePos, comboFlight, forMaster);
            }
            else if (attackArmed && mouse.leftButton.wasPressedThisFrame)
            {
                attackArmed = false;
                net.QueueOrder(Order.AttackMove(point).WithMaster(forMaster));
            }
            else if (net.CanPreview && !forMaster && mouse.leftButton.wasPressedThisFrame)
            {
                int target = TargetUnderCursor(mousePos, own?.Id ?? -1);
                if (target >= 0 && world?.GetUnit(target)?.Kind == UnitKind.Hero) net.SelectTestHero(target);
            }
            else
            {
                bool rmbDown = mouse.rightButton.wasPressedThisFrame;
                bool rmbHeld = settings.AutoRepeatRightMouse && mouse.rightButton.isPressed;
                if (rmbDown || rmbHeld)
                {
                    bool hadAim = armedSlot >= 0 || releaseAimSlot >= 0 || attackArmed;
                    attackArmed = false;
                    armedSlot = -1;
                    releaseAimSlot = -1;
                    if (rmbDown && hadAim && settings.RightClickCancelsAim)
                        return;
                    if (!hadAim || !settings.RightClickCancelsAim)
                        net.QueueOrder(Order.Move(point).WithMaster(forMaster), continuous: !rmbDown);
                }
            }
        }

        internal void ClickItemSlot(int slot)
        {
            var world = net.Client?.World;
            var own = net.Client?.OwnUnit;
            if (world == null || own == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return;
            var item = own.Inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id)) return;
            if (!own.IsAlive) { hud?.NotifySlotRejected(-1, "ГЕРОЙ ПОГИБ"); return; }
            if (own.IsStunned) { hud?.NotifySlotRejected(-1, "ОГЛУШЕНИЕ"); return; }
            if (own.IsSilenced) { hud?.NotifySlotRejected(-1, "БЕЗМОЛВИЕ"); return; }
            if (!item.IsReady) { hud?.NotifySlotRejected(-1, "ПЕРЕЗАРЯДКА"); return; }
            net.QueueOrder(Order.UseItem(slot));
        }

        internal void ClickHudSlot(int slot)
        {
            var world = net.Client?.World;
            var own = net.Client?.OwnUnit;
            if (world == null || own == null) return;
            var controlled = controllingMaster ? world.GetMaster(own) ?? own : own;
            bool forMaster = controlled.Kind == UnitKind.Master;
            var slots = Loadouts.Slots(controlled.Loadout);
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (controlled.Abilities[index].IsPassive) return;
            var active = world.ActiveForm(controlled, index);

            if (ValidateSlotBeforeAim(world, own, controlled, index, active, slot))
            {
                if ((active.AimOnHudClick || active.RequiresUnitTarget) && controlled.Casting != active)
                {
                    armedSlot = armedSlot == slot ? -1 : slot;
                    releaseAimSlot = -1;
                    attackArmed = false;
                    return;
                }
                armedSlot = -1;
                releaseAimSlot = -1;
                attackArmed = false;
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
                    hud?.NotifySlotRejected(slot, "НЕ ГОТОВО");
                    return;
                }
                net.QueueOrder(Order.CastLine(index, point, comboAngle));
                return;
            }

            if (!ValidateSlotBeforeAim(world, own, caster, index, active, slot)) return;

            if (active.RequiresUnitTarget && caster.Casting != caster.Abilities[index])
            {
                int target = TargetUnderCursor(mousePos, caster.Id);
                if (target < 0)
                {
                    hud?.NotifySlotRejected(slot, "НЕТ ЦЕЛИ");
                    return;
                }
                var unitTarget = world.GetUnit(target);
                if (unitTarget != null && !active.IsValidTarget(world, caster, CastTarget.On(unitTarget)))
                {
                    hud?.NotifySlotRejected(slot, "ВНЕ ДАЛЬНОСТИ");
                    return;
                }
                net.QueueOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                return;
            }

            net.QueueOrder(Order.Cast(index, point).WithMaster(forMaster));
        }

        bool ValidateSlotBeforeAim(Simulation world, Unit own, Unit caster, int index, Ability active, int slot)
        {
            if (!own.IsAlive) { hud?.NotifySlotRejected(slot, "ГЕРОЙ ПОГИБ"); return false; }
            if (caster.Kind == UnitKind.Master)
            {
                if (caster.MasterState == MasterState.Downed) { hud?.NotifySlotRejected(slot, "МАСТЕР ПОВЕРЖЕН"); return false; }
                if (caster.IsStunned) { hud?.NotifySlotRejected(slot, "ОГЛУШЕНИЕ"); return false; }
                if (caster.IsSilenced) { hud?.NotifySlotRejected(slot, "БЕЗМОЛВИЕ"); return false; }
                if (active is MasterAbilityBase mb)
                {
                    if (mb.IsCommonSeal ? own.AreSealsRevoked : own.AreMasterAbilitiesRevoked)
                    {
                        hud?.NotifySlotRejected(slot, "ПЕЧАТИ БЛОКИРОВАНЫ");
                        return false;
                    }
                    if (!mb.IsCommonSeal && caster.MasterState == MasterState.LenLastStand)
                    {
                        hud?.NotifySlotRejected(slot, "НЕДОСТУПНО");
                        return false;
                    }
                    if (mb.RequiresHeroUnstunned && own.IsStunned)
                    {
                        hud?.NotifySlotRejected(slot, "ГЕРОЙ ОГЛУШЁН");
                        return false;
                    }
                    if (!active.IsReady)
                    {
                        hud?.NotifySlotRejected(slot, "ПЕРЕЗАРЯДКА");
                        return false;
                    }
                    if (!world.Wtf && caster.MasterMana < mb.ManaCost(caster))
                    {
                        hud?.NotifySlotRejected(slot, "НЕТ ПЕЧАТЕЙ");
                        return false;
                    }
                    if (active is SealShortTeleport && (own.IsAnchored || own.IsComboProtected))
                    {
                        hud?.NotifySlotRejected(slot, "ГЕРОЙ ЗАКРЕПЛЁН");
                        return false;
                    }
                    if (active is LenDream && caster.MasterState != MasterState.Parked)
                    {
                        hud?.NotifySlotRejected(slot, "УЖЕ ПРИЗВАНА");
                        return false;
                    }
                    if (active is HeraclesCharge hc && hc.Stage != HeraclesStage.None)
                    {
                        hud?.NotifySlotRejected(slot, "УЖЕ АКТИВНО");
                        return false;
                    }
                    if (active is LenSwap && !active.CanUseInCurrentState(world, caster))
                    {
                        hud?.NotifySlotRejected(slot, "ГЕРОЙ ЗАНЯТ");
                        return false;
                    }
                }
                return true;
            }

            if (own.IsStunned) { hud?.NotifySlotRejected(slot, "ОГЛУШЕНИЕ"); return false; }
            if (own.IsSilenced) { hud?.NotifySlotRejected(slot, "БЕЗМОЛВИЕ"); return false; }
            if (active.IsLocked(world, own)) { hud?.NotifySlotRejected(slot, "НУЖНА РЕЛИКВИЯ"); return false; }
            if (active.IsExhausted(world, own)) { hud?.NotifySlotRejected(slot, "ИСЧЕРПАНО"); return false; }
            if (!active.IsReady && !(active is IkkiBookDash bd && bd.CanRecastNow(own)) && own.Casting != active)
            {
                hud?.NotifySlotRejected(slot, "ПЕРЕЗАРЯДКА");
                return false;
            }
            if (active is IkkiCombo && CombatBoostModifier.Of(own) == null)
            {
                hud?.NotifySlotRejected(slot, "НУЖНА ШУРА (F)");
                return false;
            }
            return true;
        }

        void UpdateOverlays(Simulation world, Unit own, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            GameSettings settings, Vector2 mousePos, bool overWorld, bool worldInput, System.Numerics.Vector2 point)
        {
            if (hud == null) return;
            if (world == null || own == null || caster == null || !own.IsAlive || hud.LobbyBlocking)
            {
                hud.ClearRangeCircle();
                hud.ClearCursorRing();
                hud.ClearAimReticle();
                hud.ClearHoverRing();
                return;
            }

            // Hover unit highlight ring
            if (overWorld && settings.HoverHighlight)
            {
                int hoveredId = TargetUnderCursor(mousePos, -1);
                if (hoveredId >= 0 && world.GetUnit(hoveredId) is Unit hoveredUnit)
                {
                    var remoteUnit = net.Client?.Remote.World.GetUnit(hoveredId);
                    var shownUnit = hoveredUnit.Id == own.Id ? hoveredUnit : (remoteUnit ?? hoveredUnit);
                    bool enemy = shownUnit.Team != own.Team;
                    hud.ShowHoverRing(shownUnit.Position, 70f,
                        enemy ? new Color(0.9f, 0.35f, 0.3f, 0.9f) : new Color(0.4f, 0.85f, 0.45f, 0.9f));
                }
                else hud.ClearHoverRing();
            }
            else hud.ClearHoverRing();

            int aimSlot = armedSlot >= 0 ? armedSlot : releaseAimSlot;

            // Range circle
            bool showedRange = false;
            if (attackArmed && settings.RangeOnAim)
            {
                if (caster.Kind == UnitKind.Hero && CombatBoostModifier.Of(caster) is CombatBoostModifier boost && boost.BlinkReady)
                {
                    hud.ShowRangeCircle(caster.Position, boost.TeleportRange, new Color(1f, 0.72f, 0.25f, 0.65f));
                    showedRange = true;
                }
                else if (caster.Kind == UnitKind.Master && caster.Loadout == Loadouts.Len
                    && caster.MasterState == MasterState.Active && caster.MasterIsLenCat
                    && LenDream.Of(caster) is LenDream dream)
                {
                    hud.ShowRangeCircle(caster.Position, dream.DashDistance, new Color(0.45f, 0.86f, 1f, 0.52f));
                    showedRange = true;
                }
            }
            else
            {
                int inspectSlot = aimSlot >= 0 ? aimSlot : HoveredSlot;
                bool allowRange = aimSlot >= 0 ? settings.RangeOnAim : settings.RangeOnHover;
                if (allowRange && inspectSlot >= 0 && inspectSlot < slots.Count && slots[inspectSlot] >= 0)
                {
                    var active = world.ActiveForm(caster, slots[inspectSlot]);
                    float hint = active.RangeHintFor(caster);
                    if (hint > 0f)
                    {
                        var origin = active is ZenitsuRouteOrder ro && ro.Owner.Points.Count > 0
                            ? ro.Owner.Points[ro.Owner.Points.Count - 1]
                            : active.CenterRangeOnOwnerHero || (caster.Kind == UnitKind.Master && caster.MasterState == MasterState.Parked)
                                ? own.Position
                                : caster.Position;
                        hud.ShowRangeCircle(origin, hint, new Color(0.45f, 0.86f, 1f, 0.52f));
                        showedRange = true;
                    }
                }
            }
            if (!showedRange) hud.ClearRangeCircle();

            // Cursor AoE ring or targeting reticle
            if (worldInput && attackArmed)
            {
                hud.ShowCursorRing(point, 60f, new Color(0.95f, 0.25f, 0.2f, 0.9f));
                hud.ClearAimReticle();
            }
            else if (aimSlot >= 0 && aimSlot < slots.Count && slots[aimSlot] >= 0)
            {
                var active = world.ActiveForm(caster, slots[aimSlot]);
                float area = settings.AoeOnAim ? active.AreaHint : 0f;
                if (worldInput && area > 0f)
                {
                    hud.ShowCursorRing(point, area, new Color(0.95f, 0.45f, 0.4f, 0.9f));
                    hud.ClearAimReticle();
                }
                else if (overWorld)
                {
                    hud.ClearCursorRing();
                    hud.ShowAimReticle(mousePos);
                }
                else
                {
                    hud.ClearCursorRing();
                    hud.ClearAimReticle();
                }
            }
            else
            {
                hud.ClearCursorRing();
                hud.ClearAimReticle();
            }
        }

        /// <summary>Cancels an armed attack-move, HUD/normal/release slot aim, or W aim on Escape; returns true if something was cancelled.</summary>
        internal bool TryCancelArmedOrder()
        {
            bool cancelled = attackArmed || armedSlot >= 0 || releaseAimSlot >= 0 || aimingW >= 0;
            attackArmed = false;
            armedSlot = -1;
            releaseAimSlot = -1;
            if (aimingW >= 0)
            {
                aimingW = -1;
                hud?.ClearDashRoute();
            }
            return cancelled;
        }

        /// <summary>Keys of the ability slots, in <see cref="Loadouts.Slots"/> order.</summary>
        public static Key[] SlotKeys => GameSettings.Current.SlotKeys;

        // Created by ChatGPT/Codex: use the drawn world, including remote interpolation and invisibility.
        int TargetUnderCursor(Vector2 cursor, int ownId)
        {
            int target = -1;
            float maxDist = Mathf.Max(20f, GameSettings.Current.PickRadius);
            float nearest = maxDist * maxDist;
            if (views == null || net.Client == null) return target;
            var remote = net.Client.Remote.World;
            foreach (var predicted in net.Client.World.Units)
            {
                if (predicted.Id == ownId) continue;
                var unit = predicted.Id == net.Client.OwnUnitId ? predicted : (remote.GetUnit(predicted.Id) ?? predicted);
                if (!unit.IsTargetable || unit.IsProtected) continue;
                var drawn = views.Drawn(unit.Id, out bool hidden);
                if (drawn == null || hidden) continue;
                var foot = cam.WorldToScreenPoint(drawn.position + Vector3.up * 0.4f);
                var head = cam.WorldToScreenPoint(drawn.position + Vector3.up * 1.8f);
                if (foot.z <= 0f || head.z <= 0f) continue;
                float distance = DistanceToSegmentSqr(cursor, foot, head);
                if (distance >= nearest) continue;
                nearest = distance;
                target = unit.Id;
            }
            return target;
        }

        static float DistanceToSegmentSqr(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float lenSqr = ab.sqrMagnitude;
            float t = lenSqr > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSqr) : 0f;
            return (p - (a + ab * t)).sqrMagnitude;
        }

        // Created by ChatGPT/Codex: first W chooses the cursor on key-up; a second press releases the charge.
        bool UpdateWAim(Unit own, ZenitsuW ability, GameSettings settings, Keyboard keyboard, Mouse mouse, bool worldInput, System.Numerics.Vector2 point)
        {
            if (ability == null || !own.IsAlive || own.IsStunned)
            {
                aimingW = -1;
                hud?.ClearDashRoute();
                return false;
            }
            var slotBind = settings.GetSlotBind(1);
            if (slotBind.IsEmpty) return false;

            bool charging = own.Casting == ability;
            bool normalArmed = armedSlot == 1;
            if (!normalArmed && settings.GetEffectiveSlotCastMode(1) != CastMode.Normal)
            {
                if (worldInput && slotBind.WasPressedThisFrame(keyboard, mouse) && !charging) aimingW = own.Id;
                bool release = worldInput && slotBind.BaseWasReleasedThisFrame(keyboard, mouse) && aimingW == own.Id && !charging;
                if (!slotBind.IsHeld(keyboard, mouse) || aimingW != own.Id || charging) aimingW = -1;
                if (hud != null && (charging ? !hud.LobbyBlocking : worldInput && aimingW == own.Id && ability.IsReady))
                {
                    float progress = charging ? ability.Progress(own) : Mathf.Clamp01(ZenitsuD.Of(own).StoredCharge / ability.CastTime);
                    System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[ability.JumpCount(progress)];
                    ability.Route(own.Position, charging ? own.CastTarget.Point : point, own.Facing, route);
                    hud.ShowDashRoute(own.Position, route);
                }
                else hud?.ClearDashRoute();
                return release;
            }

            aimingW = -1;
            if (hud != null && (charging || (normalArmed && worldInput && ability.IsReady)))
            {
                float progress = charging ? ability.Progress(own) : Mathf.Clamp01(ZenitsuD.Of(own).StoredCharge / ability.CastTime);
                System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[ability.JumpCount(progress)];
                ability.Route(own.Position, charging ? own.CastTarget.Point : point, own.Facing, route);
                hud.ShowDashRoute(own.Position, route);
            }
            else hud?.ClearDashRoute();
            return false;
        }

        void OnDisable()
        {
            aimingW = -1;
            armedSlot = -1;
            releaseAimSlot = -1;
            attackArmed = false;
            HoveredSlot = -1;
            hud?.ClearDashRoute();
            hud?.ClearRangeCircle();
            hud?.ClearCursorRing();
            hud?.ClearAimReticle();
            hud?.ClearHoverRing();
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
