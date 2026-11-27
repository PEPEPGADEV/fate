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

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        public int ArmedSlot => armedSlot >= 0 ? armedSlot : releaseAimSlot;
        public bool IsAttackArmed => attackArmed;
        public int HoveredSlot { get; internal set; } = -1;
        public bool ConsumedWheelThisFrame { get; private set; }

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
            var own = net.Client?.OwnUnit;
            int ownId = own?.Id ?? -1;
            if (ownId != lastOwnId)
            {
                lastOwnId = ownId;
                attackArmed = false;
                armedSlot = -1;
                releaseAimSlot = -1;
                aimingW = -1;
            }
            if (own == null || !own.IsAlive || own.IsStunned)
            {
                attackArmed = false;
                armedSlot = -1;
                releaseAimSlot = -1;
            }

            var world = net.Client?.World;
            var slots = Loadouts.Slots(own?.Loadout);
            var mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            var point = default(System.Numerics.Vector2);
            bool overWorld = net.Client != null && mouse != null && (hud == null || !hud.BlocksWorldInput(mousePos));
            bool worldInput = overWorld && CursorOnGround(mouse, out point);

            bool comboFlight = ZenitsuCombo.Of(own)?.InFlight == true;
            var w = !comboFlight && own?.Loadout == Loadouts.Zenitsu && world != null
                ? world.ActiveForm(own, slots[1]) as ZenitsuW : null;
            bool releaseW = comboFlight ? false : UpdateWAim(own, w, settings, keyboard, mouse, worldInput, point);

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

            bool combatActive = own != null && world != null && !(hud?.LobbyBlocking == true) && !(hud?.SuppressCombatInput == true);
            bool hasAimPoint = worldInput || CursorOnGround(mouse, out point);
            var castPoint = hasAimPoint ? point : (own != null ? own.Position + own.Facing * 200f : default);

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

                bool skipWPress = w != null && own.Casting != w && settings.GetEffectiveSlotCastMode(1) != CastMode.Normal;

                if (releaseW)
                    TryCastSlot(world, own, slots, 1, castPoint, mousePos, comboFlight);

                if (releaseAimSlot >= 0)
                {
                    var heldBind = settings.GetSlotBind(releaseAimSlot);
                    if (heldBind.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        int slot = releaseAimSlot;
                        releaseAimSlot = -1;
                        TryCastSlot(world, own, slots, slot, castPoint, mousePos, comboFlight);
                    }
                }

                for (int i = 0; i < GameSettings.SlotCount; i++)
                {
                    if (skipWPress && i == 1) continue;
                    var bind = settings.GetSlotBind(i);
                    if (!bind.WasPressedThisFrame(keyboard, mouse)) continue;
                    if (bind.UsesWheel) ConsumedWheelThisFrame = true;

                    if (comboFlight && i == 0)
                    {
                        TryCastSlot(world, own, slots, i, castPoint, mousePos, comboFlight);
                        continue;
                    }

                    if (i >= slots.Count || slots[i] < 0) continue;
                    int index = slots[i];
                    if (own.Abilities[index].IsPassive || !world.IsSlotVisible(own, index)) continue;

                    var active = world.ActiveForm(own, index);
                    bool needsAim = (active.AimOnHudClick || active.RequiresUnitTarget) && own.Casting != active;
                    var mode = settings.GetEffectiveSlotCastMode(i);

                    if (needsAim && mode == CastMode.Normal)
                    {
                        if (ValidateSlotBeforeAim(world, own, index, active, i))
                        {
                            armedSlot = armedSlot == i ? -1 : i;
                            releaseAimSlot = -1;
                            attackArmed = false;
                        }
                    }
                    else if (needsAim && mode == CastMode.QuickRelease && !bind.UsesWheel)
                    {
                        if (ValidateSlotBeforeAim(world, own, index, active, i))
                        {
                            releaseAimSlot = i;
                            armedSlot = -1;
                            attackArmed = false;
                        }
                    }
                    else
                    {
                        TryCastSlot(world, own, slots, i, castPoint, mousePos, comboFlight);
                    }
                }
            }

            UpdateOverlays(world, own, slots, settings, mousePos, overWorld, worldInput, point);

            if (!worldInput || mouse == null) return;

            if (armedSlot >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int slot = armedSlot;
                armedSlot = -1;
                TryCastSlot(world, own, slots, slot, point, mousePos, comboFlight);
            }
            else if (attackArmed && mouse.leftButton.wasPressedThisFrame)
            {
                attackArmed = false;
                net.QueueOrder(Order.AttackMove(point));
            }
            else if (net.CanPreview && mouse.leftButton.wasPressedThisFrame)
            {
                int target = TargetUnderCursor(mousePos, own?.Id ?? -1);
                if (target >= 0) net.SelectTestHero(target);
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
                        net.QueueOrder(Order.Move(point), continuous: !rmbDown);
                }
            }
        }

        internal void ClickHudSlot(int slot)
        {
            var world = net.Client?.World;
            var own = net.Client?.OwnUnit;
            if (world == null || own == null) return;
            var slots = Loadouts.Slots(own.Loadout);
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (own.Abilities[index].IsPassive) return;
            var active = world.ActiveForm(own, index);

            if (ValidateSlotBeforeAim(world, own, index, active, slot))
            {
                if ((active.AimOnHudClick || active.RequiresUnitTarget) && own.Casting != active)
                {
                    armedSlot = armedSlot == slot ? -1 : slot;
                    releaseAimSlot = -1;
                    attackArmed = false;
                    return;
                }
                armedSlot = -1;
                releaseAimSlot = -1;
                attackArmed = false;
                var aim = own.Position + own.Facing * 200f;
                if (ZenitsuCombo.Of(own)?.InFlight == true && slot == 0)
                    net.QueueOrder(Order.CastLine(index, own.Position, comboAngle));
                else
                    net.QueueOrder(Order.Cast(index, aim));
            }
        }

        void TryCastSlot(Simulation world, Unit own, System.Collections.Generic.IReadOnlyList<int> slots,
            int slot, System.Numerics.Vector2 point, Vector2 mousePos, bool comboFlight)
        {
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (own.Abilities[index].IsPassive) return;
            if (!world.IsSlotVisible(own, index)) return;

            armedSlot = -1;
            releaseAimSlot = -1;
            attackArmed = false;
            var active = world.ActiveForm(own, index);

            if (comboFlight && slot == 0)
            {
                if (!active.CanUseInCurrentState(world, own))
                {
                    hud?.NotifySlotRejected(slot, "НЕ ГОТОВО");
                    return;
                }
                net.QueueOrder(Order.CastLine(index, point, comboAngle));
                return;
            }

            if (!ValidateSlotBeforeAim(world, own, index, active, slot)) return;

            if (active.RequiresUnitTarget && own.Casting != own.Abilities[index])
            {
                int target = TargetUnderCursor(mousePos, own.Id);
                if (target < 0)
                {
                    hud?.NotifySlotRejected(slot, "НЕТ ЦЕЛИ");
                    return;
                }
                var unitTarget = world.GetUnit(target);
                if (unitTarget != null && !active.IsValidTarget(world, own, CastTarget.On(unitTarget)))
                {
                    hud?.NotifySlotRejected(slot, "ВНЕ ДАЛЬНОСТИ");
                    return;
                }
                net.QueueOrder(Order.CastOn(index, target, point));
                return;
            }

            net.QueueOrder(Order.Cast(index, point));
        }

        bool ValidateSlotBeforeAim(Simulation world, Unit own, int index, Ability active, int slot)
        {
            if (!own.IsAlive) { hud?.NotifySlotRejected(slot, "ГЕРОЙ ПОГИБ"); return false; }
            if (own.IsStunned) { hud?.NotifySlotRejected(slot, "ОГЛУШЕНИЕ"); return false; }
            if (active.IsExhausted(world, own)) { hud?.NotifySlotRejected(slot, "ИСЧЕРПАНО"); return false; }
            if (!active.IsReady && !(active is IkkiBookDash bd && bd.CanRecastNow(own)) && own.Casting != active)
            {
                hud?.NotifySlotRejected(slot, "ПЕРЕЗАРЯДКА");
                return false;
            }
            return true;
        }

        void UpdateOverlays(Simulation world, Unit own, System.Collections.Generic.IReadOnlyList<int> slots,
            GameSettings settings, Vector2 mousePos, bool overWorld, bool worldInput, System.Numerics.Vector2 point)
        {
            if (hud == null) return;
            if (world == null || own == null || !own.IsAlive || hud.LobbyBlocking)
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
            if (attackArmed && settings.RangeOnAim && CombatBoostModifier.Of(own) is CombatBoostModifier boost && boost.BlinkReady)
            {
                hud.ShowRangeCircle(own.Position, boost.TeleportRange, new Color(1f, 0.72f, 0.25f, 0.65f));
                showedRange = true;
            }
            else
            {
                int inspectSlot = aimSlot >= 0 ? aimSlot : HoveredSlot;
                bool allowRange = aimSlot >= 0 ? settings.RangeOnAim : settings.RangeOnHover;
                if (allowRange && inspectSlot >= 0 && inspectSlot < slots.Count && slots[inspectSlot] >= 0)
                {
                    var active = world.ActiveForm(own, slots[inspectSlot]);
                    if (active.RangeHint > 0f)
                    {
                        var origin = active is ZenitsuRouteOrder ro && ro.Owner.Points.Count > 0
                            ? ro.Owner.Points[ro.Owner.Points.Count - 1]
                            : own.Position;
                        hud.ShowRangeCircle(origin, active.RangeHint, new Color(0.45f, 0.86f, 1f, 0.52f));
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
                var active = world.ActiveForm(own, slots[aimSlot]);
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
                if (!unit.IsAlive) continue;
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
