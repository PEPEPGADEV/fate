using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    // Right mouse (hold) = move; slot keys (SlotKeys) cast at the ground cursor; A + left click = attack-move.
    public sealed class PlayerInput : MonoBehaviour
    {
        [SerializeField] GameNet net;
        [SerializeField] Camera cam;
        GameHud hud;
        // Created by ChatGPT/Codex: picking uses the same transforms the player sees.
        UnitViews views;
        // Created by ChatGPT/Codex: only the hero that began aiming can cast W on key release.
        int aimingW = -1;
        // Created by ChatGPT/Codex: the wheel changes the combo line independently of its cursor position.
        float comboAngle;

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            if (cam == null) cam = Camera.main;
            hud = FindFirstObjectByType<GameHud>();
            views = FindFirstObjectByType<UnitViews>();
        }

        void Update()
        {
            var mouse = Mouse.current;
            // Created by ChatGPT/Codex: text entry in a dock setting takes precedence over ability keys.
            var keyboard = hud?.EditingMenuText == true ? null : Keyboard.current;
            // Created by ChatGPT/Codex: update the W aim before the HUD can swallow a key release.
            var own = net.Client?.OwnUnit;
            var slots = Loadouts.Slots(own?.Loadout);
            var point = default(System.Numerics.Vector2);
            bool worldInput = net.Client != null && mouse != null
                && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())) && CursorOnGround(mouse, out point);
            var w = own?.Loadout == Loadouts.Zenitsu ? net.Client.World.ActiveForm(own, slots[1]) as ZenitsuW : null;
            bool releaseW = UpdateWAim(own, w, keyboard, worldInput, point);
            // Created by ChatGPT/Codex: the active flight previews the exact clipped route used by Core.
            bool comboFlight = ZenitsuCombo.Of(own)?.InFlight == true;
            if (comboFlight && worldInput)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f) comboAngle = (comboAngle + Mathf.Sign(scroll) * 5f * Mathf.Deg2Rad) % (2f * Mathf.PI);
                if (ZenitsuCombo.CalculateRoute(point, comboAngle, out var from, out var to))
                {
                    System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                    route[0] = to; hud?.ShowDashRoute(cam, from, route);
                }
                else hud?.ClearDashRoute();
            }
            if (!worldInput) return;

            if (keyboard?.aKey.wasPressedThisFrame == true) attackArmed = true;
            if (keyboard?.escapeKey.wasPressedThisFrame == true) attackArmed = false;

            int slot = keyboard == null ? -1 : releaseW ? 1 : PressedSlot(keyboard, w != null && own.Casting != w);
            if (slot >= 0)
            {
                // Created by ChatGPT/Codex: loadouts can leave keys unbound.
                if (slot < slots.Count && slots[slot] >= 0)
                {
                    // Created by ChatGPT/Codex: quick-cast unit abilities on the visible hero under the cursor.
                    int index = slots[slot];
                    // Created by ChatGPT/Codex.
                    if (comboFlight && slot == 0) { net.QueueOrder(Order.CastLine(index, point, comboAngle)); return; }
                    // Created by ChatGPT/Codex: D is a passive HUD slot, never a cast order.
                    if (own.Abilities[index].IsPassive) return;
                    // Created by ChatGPT/Codex: a held unit-target charge releases with its captured target.
                    if (net.Client.World.ActiveForm(own, index).RequiresUnitTarget && own.Casting != own.Abilities[index])
                    {
                        int target = TargetUnderCursor(mouse.position.ReadValue(), own.Id);
                        if (target >= 0) net.QueueOrder(Order.CastOn(index, target, point));
                    }
                    else net.QueueOrder(Order.Cast(index, point));
                }
            }
            else if (attackArmed && mouse.leftButton.wasPressedThisFrame)
            {
                attackArmed = false;
                net.QueueOrder(Order.AttackMove(point));
            }
            // Created by ChatGPT/Codex: selecting a test hero changes HUD, camera and normal skill keys together.
            else if (net.CanPreview && mouse.leftButton.wasPressedThisFrame)
            {
                int target = TargetUnderCursor(mouse.position.ReadValue(), own?.Id ?? -1);
                if (target >= 0) net.SelectTestHero(target);
            }
            else if (mouse.rightButton.isPressed)
            {
                attackArmed = false;
                net.QueueOrder(Order.Move(point));
            }
        }

        /// <summary>Keys of the ability slots, in <see cref="Loadouts.Slots"/> order.</summary>
        public static readonly Key[] SlotKeys = { Key.Q, Key.W, Key.E, Key.R, Key.D, Key.F, Key.T, Key.G };

        // Created by ChatGPT/Codex: use the drawn world, including remote interpolation and invisibility.
        int TargetUnderCursor(Vector2 cursor, int ownId)
        {
            int target = -1;
            float nearest = 48f * 48f;
            if (views == null) return target;
            foreach (var unit in net.Client.World.Units)
            {
                if (unit.Id == ownId || !unit.IsAlive) continue;
                var drawn = views.Drawn(unit.Id, out bool hidden);
                if (drawn == null || hidden) continue;
                var screen = cam.WorldToScreenPoint(drawn.position + Vector3.up * 0.8f);
                float distance = ((Vector2)screen - cursor).sqrMagnitude;
                if (screen.z <= 0f || distance >= nearest) continue;
                nearest = distance;
                target = unit.Id;
            }
            return target;
        }

        static int PressedSlot(Keyboard keyboard, bool aimW)
        {
            for (int i = 0; i < SlotKeys.Length; i++)
                if (!(aimW && SlotKeys[i] == Key.W) && keyboard[SlotKeys[i]].wasPressedThisFrame) return i;
            return -1;
        }

        // Created by ChatGPT/Codex: first W chooses the cursor on key-up; a second press releases the charge.
        bool UpdateWAim(Unit own, ZenitsuW ability, Keyboard keyboard, bool worldInput, System.Numerics.Vector2 point)
        {
            if (ability == null || keyboard == null || !own.IsAlive || own.IsStunned || keyboard.escapeKey.wasPressedThisFrame)
            {
                aimingW = -1;
                hud?.ClearDashRoute();
                return false;
            }
            var key = keyboard.wKey;
            bool charging = own.Casting == ability;
            if (worldInput && key.wasPressedThisFrame && !charging) aimingW = own.Id;
            bool release = worldInput && key.wasReleasedThisFrame && aimingW == own.Id && !charging;
            if (!key.isPressed || aimingW != own.Id || charging) aimingW = -1;
            if (hud != null && (charging ? !hud.LobbyBlocking : worldInput && aimingW == own.Id && ability.IsReady))
            {
                float progress = charging ? ability.Progress(own) : Mathf.Clamp01(ZenitsuD.Of(own).StoredCharge / ability.CastTime);
                System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[ability.JumpCount(progress)];
                ability.Route(own.Position, charging ? own.CastTarget.Point : point, own.Facing, route);
                hud.ShowDashRoute(cam, own.Position, route);
            }
            else hud?.ClearDashRoute();
            return release;
        }

        // Created by ChatGPT/Codex.
        void OnDisable()
        {
            aimingW = -1;
            hud?.ClearDashRoute();
        }

        // Dota attack-move: A arms it, the next left click orders it (Esc or a right click cancels).
        bool attackArmed;

        bool CursorOnGround(Mouse mouse, out System.Numerics.Vector2 point)
        {
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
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
