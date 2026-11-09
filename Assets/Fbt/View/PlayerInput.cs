using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    // Right mouse (hold) = move; Q / W / E cast at the ground cursor.
    public sealed class PlayerInput : MonoBehaviour
    {
        [SerializeField] GameNet net;
        [SerializeField] Camera cam;
        ConnectionHud hud;

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            if (cam == null) cam = Camera.main;
            hud = FindFirstObjectByType<ConnectionHud>();
        }

        void Update()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (net.Client == null || mouse == null || keyboard == null) return;
            if (hud != null && hud.BlocksWorldInput(mouse.position.ReadValue())) return;
            if (!CursorOnGround(mouse, out var point)) return;

            if (keyboard.qKey.wasPressedThisFrame) net.QueueOrder(Order.Cast(0, point));
            else if (keyboard.wKey.wasPressedThisFrame) net.QueueOrder(Order.Cast(1, point));
            else if (keyboard.eKey.wasPressedThisFrame) net.QueueOrder(Order.Cast(2, point));
            else if (mouse.rightButton.isPressed) net.QueueOrder(Order.Move(point));
        }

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
