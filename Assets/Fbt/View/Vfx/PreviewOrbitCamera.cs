using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    /// <summary>
    /// Fly camera for the VfxPreview scene, as in Valve's tools: hold right mouse to look, WASD to
    /// move (Q/E down/up, Shift faster), wheel dollies, middle mouse pans, F frames <see cref="focus"/>.
    /// </summary>
    public sealed class PreviewOrbitCamera : MonoBehaviour
    {
        [SerializeField] Transform focus;
        [SerializeField] float moveSpeed = 4f, fastMultiplier = 3f, lookSpeed = 0.15f, wheelStep = 0.5f, focusDistance = 6f;

        float yaw, pitch;

        void Start()
        {
            var e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        void LateUpdate()
        {
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            if (mouse == null || keys == null) return;
            var delta = mouse.delta.ReadValue();

            if (mouse.rightButton.isPressed)
            {
                yaw += delta.x * lookSpeed;
                pitch = Mathf.Clamp(pitch - delta.y * lookSpeed, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

                var move = Vector3.zero;
                if (keys.wKey.isPressed) move += Vector3.forward;
                if (keys.sKey.isPressed) move += Vector3.back;
                if (keys.dKey.isPressed) move += Vector3.right;
                if (keys.aKey.isPressed) move += Vector3.left;
                if (keys.eKey.isPressed) move += Vector3.up;
                if (keys.qKey.isPressed) move += Vector3.down;
                float speed = moveSpeed * (keys.leftShiftKey.isPressed ? fastMultiplier : 1f);
                transform.position += transform.rotation * move * (speed * Time.unscaledDeltaTime);
            }
            if (mouse.middleButton.isPressed)
                transform.position -= (transform.right * delta.x + transform.up * delta.y) * 0.01f;

            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) transform.position += transform.forward * (Mathf.Sign(wheel) * wheelStep);

            if (focus != null && keys.fKey.wasPressedThisFrame)
                transform.position = focus.position + Vector3.up - transform.forward * focusDistance;
        }
    }
}
