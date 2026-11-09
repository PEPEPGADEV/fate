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

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            if (cam == null) cam = Camera.main;
            hud = FindFirstObjectByType<GameHud>();
        }

        void Update()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (net.Client == null || mouse == null || keyboard == null) return;
            if (hud != null && hud.BlocksWorldInput(mouse.position.ReadValue())) return;
            if (!CursorOnGround(mouse, out var point)) return;

            if (keyboard.aKey.wasPressedThisFrame) attackArmed = true;
            if (keyboard.escapeKey.wasPressedThisFrame) attackArmed = false;

            int slot = PressedSlot(keyboard);
            var own = net.Client.World.GetUnit(net.Client.OwnUnitId);
            var slots = Loadouts.Slots(own?.Loadout);
            if (slot >= 0)
            {
                if (slot < slots.Count) net.QueueOrder(Order.Cast(slots[slot], point));
            }
            else if (attackArmed && mouse.leftButton.wasPressedThisFrame)
            {
                attackArmed = false;
                net.QueueOrder(Order.AttackMove(point));
            }
            else if (mouse.rightButton.isPressed)
            {
                attackArmed = false;
                net.QueueOrder(Order.Move(point));
            }
        }

        /// <summary>Keys of the ability slots, in <see cref="Loadouts.Slots"/> order.</summary>
        public static readonly Key[] SlotKeys = { Key.Q, Key.W, Key.E, Key.F };

        static int PressedSlot(Keyboard keyboard)
        {
            for (int i = 0; i < SlotKeys.Length; i++) if (keyboard[SlotKeys[i]].wasPressedThisFrame) return i;
            return -1;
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
