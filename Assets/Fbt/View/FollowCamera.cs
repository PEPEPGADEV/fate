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
        // Created by ChatGPT/Codex: a combo temporarily owns the pose without changing the saved zoom.
        Quaternion normalRotation, cinematicRotation;
        Vector3 cinematicPosition;
        bool wasCinematic;

        // Created by ChatGPT/Codex: retain the last followed point so distance is adjustable in the lobby.
        Vector3 focusPosition;
        internal const int MinDistancePercent = 15, MaxDistancePercent = 200;
        const string DistanceKey = "Fbt.CameraDistancePercent";
        int distancePercent = 100;

        // Created by ChatGPT/Codex: the menu and wheel update the same local preference.
        internal int DistancePercent
        {
            get => distancePercent;
            set
            {
                int percent = Mathf.Clamp(value, MinDistancePercent, MaxDistancePercent);
                if (percent == distancePercent) return;
                distancePercent = percent;
                PlayerPrefs.SetInt(DistanceKey, percent);
            }
        }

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
            hud = FindFirstObjectByType<GameHud>();
            if (units == null) units = FindFirstObjectByType<UnitViews>();
            offset = transform.position;
            // Created by ChatGPT/Codex.
            normalRotation = transform.rotation;
            // Created by ChatGPT/Codex.
            distancePercent = Mathf.Clamp(PlayerPrefs.GetInt(DistanceKey, 100), MinDistancePercent, MaxDistancePercent);
            basePosition = offset * (distancePercent / 100f);
            transform.position = basePosition;
        }

        // Mouse wheel scales the scene offset along its own direction (closer or farther, same angle).
        const float ZoomPerNotch = 0.1f;
        GameHud hud;

        void LateUpdate()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            // Created by ChatGPT/Codex: wheel input belongs to the combo's route while the flight is active.
            var combo = units.OwnCombo;
            if (combo?.Active != true && mouse != null && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())))
            {
                // The scroll unit differs by platform and Input System version (1 or 120 per notch): count a sign per frame.
                // Created by ChatGPT/Codex.
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f)
                    DistancePercent = Mathf.RoundToInt(DistancePercent * Mathf.Pow(1f - ZoomPerNotch, Mathf.Sign(scroll)));
            }
            var own = units.Own;
            // Created by ChatGPT/Codex.
            if (own != null) focusPosition = units.RouteCamera ?? own.position;
            // Created by ChatGPT/Codex: frame the actual arena through Unity's field of view and aspect ratio.
            bool cinematic = combo?.Stage >= Fbt.Core.ThunderComboStage.Cinematic;
            if (cinematic)
            {
                if (!wasCinematic) { cinematicPosition = transform.position; cinematicRotation = transform.rotation; }
                var camera = GetComponent<Camera>();
                float distance = Fbt.Core.ZenitsuCombo.CameraDistance * WorldScale.MetersPerUnit;
                if (camera != null)
                    distance = Mathf.Max(distance, Fbt.Core.ZenitsuCombo.ArenaHalfSize * WorldScale.MetersPerUnit
                        / (Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Min(1f, camera.aspect)) * 1.15f);
                float progress = combo.Stage == Fbt.Core.ThunderComboStage.Cinematic
                    ? Mathf.SmoothStep(0f, 1f, 1f - combo.StageRemaining / Fbt.Core.ZenitsuCombo.CameraDuration) : 1f;
                basePosition = Vector3.Lerp(cinematicPosition, Vector3.up * distance, progress);
                transform.SetPositionAndRotation(basePosition, Quaternion.Slerp(cinematicRotation, Quaternion.Euler(90f, 0f, 0f), progress));
                velocity = Vector3.zero; wasCinematic = true;
                return;
            }
            wasCinematic = false;
            transform.rotation = Quaternion.Slerp(transform.rotation, normalRotation, 1f - Mathf.Exp(-Time.deltaTime / smoothTime));
            // Created by ChatGPT/Codex: paired airborne moves keep both participants in the ground-centred view.
            focusPosition.y = 0f;
            // Created by ChatGPT/Codex: every route endpoint recentres immediately, as Dota's camera anchor does.
            if (units.RouteCamera.HasValue) { basePosition = focusPosition + offset * (DistancePercent / 100f); velocity = Vector3.zero; }
            else basePosition = Vector3.SmoothDamp(basePosition, focusPosition + offset * (DistancePercent / 100f), ref velocity, smoothTime);
            transform.position = Time.time < shakeUntil ? basePosition + Random.insideUnitSphere * shakeAmplitude : basePosition;
        }
    }
}
