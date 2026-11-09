using UnityEngine;

namespace Fbt.View
{
    /// <summary>Keeps the camera's scene offset from the world origin, centred on the own unit.</summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        // Seconds for the camera to close most of the gap; small enough to feel attached.
        [SerializeField] float smoothTime = 0.08f;
        [SerializeField] UnitViews units;

        Vector3 offset;
        Vector3 velocity;
        Vector3 basePosition;

        static float shakeAmplitude, shakeUntil;

        /// <summary>
        /// WC3 CameraSetEQNoiseForPlayer for the local player: source and target jitter by 2 × magnitude game
        /// units (Blizzard.j; its noise speed is so high that it reads as a new offset every frame) until
        /// <paramref name="seconds"/> pass, then CameraClearNoiseForPlayer. A new shake replaces the old.
        /// </summary>
        public static void Shake(float magnitude, float seconds)
        {
            shakeAmplitude = 2f * magnitude * WorldScale.MetersPerUnit;
            shakeUntil = Time.time + seconds;
        }

        void Awake()
        {
            hud = FindFirstObjectByType<ConnectionHud>();
            if (units == null) units = FindFirstObjectByType<UnitViews>();
            offset = transform.position;
            basePosition = transform.position;
        }

        // Mouse wheel scales the scene offset along its own direction (closer or farther, same angle).
        const float MinZoom = 0.15f, MaxZoom = 2f, ZoomPerNotch = 0.1f;
        float zoom = 1f;
        ConnectionHud hud;

        void LateUpdate()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())))
            {
                // The scroll unit differs by platform and Input System version (1 or 120 per notch): count a sign per frame.
                float notches = Mathf.Sign(mouse.scroll.ReadValue().y) * (mouse.scroll.ReadValue().y != 0f ? 1f : 0f);
                if (notches != 0f) zoom = Mathf.Clamp(zoom * Mathf.Pow(1f - ZoomPerNotch, notches), MinZoom, MaxZoom);
            }
            var own = units.Own;
            if (own != null) basePosition = Vector3.SmoothDamp(basePosition, own.position + offset * zoom, ref velocity, smoothTime);
            transform.position = Time.time < shakeUntil ? basePosition + Random.insideUnitSphere * shakeAmplitude : basePosition;
        }
    }
}
