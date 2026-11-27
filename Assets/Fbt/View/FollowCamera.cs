using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    /// <summary>Keeps the camera's scene offset from the world origin, centred on the own unit or free-panned.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] UnitViews units;

        Camera cam;
        GameHud hud;
        PlayerInput playerInput;
        Vector3 offset;
        Vector3 velocity;
        Vector3 basePosition;
        // Created by ChatGPT/Codex: a combo temporarily owns the pose without changing the saved zoom.
        Quaternion normalRotation, cinematicRotation;
        Vector3 cinematicPosition;
        bool wasCinematic;

        // Created by ChatGPT/Codex: retain the last followed point so distance is adjustable in the lobby.
        Vector3 focusPosition;
        bool cameraFree;
        bool panDrag;
        internal const int MinDistancePercent = GameSettings.MinCameraDistance;
        internal const int MaxDistancePercent = GameSettings.MaxCameraDistance;

        // Created by ChatGPT/Codex: the menu and wheel update the same local preference.
        internal int DistancePercent
        {
            get => GameSettings.Current.CameraDistancePercent;
            set => GameSettings.Current.CameraDistancePercent = value;
        }

        static float shakeAmplitude, shakeUntil;

        /// <summary>
        /// WC3 CameraSetEQNoiseForPlayer for the local player: source and target jitter by 2 × magnitude game
        /// units (Blizzard.j; its noise speed is so high that it reads as a new offset every frame) until
        /// <paramref name="seconds"/> pass, then CameraClearNoiseForPlayer. A new shake replaces the old.
        /// </summary>
        public static void Shake(float magnitude, float seconds)
        {
            if (!GameSettings.Current.CameraShake) return;
            shakeAmplitude = 2f * magnitude * WorldScale.MetersPerUnit;
            shakeUntil = Time.time + seconds;
        }

        internal static void ClearShake()
        {
            shakeAmplitude = 0f;
            shakeUntil = 0f;
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            hud = FindFirstObjectByType<GameHud>();
            playerInput = FindFirstObjectByType<PlayerInput>();
            if (units == null) units = FindFirstObjectByType<UnitViews>();
            offset = transform.position;
            // Created by ChatGPT/Codex.
            normalRotation = transform.rotation;
            basePosition = offset * (DistancePercent / 100f);
            transform.position = basePosition;
        }

        // Mouse wheel scales the scene offset along its own direction (closer or farther, same angle).
        const float ZoomPerNotch = 0.1f;

        void LateUpdate()
        {
            var settings = GameSettings.Current;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            var combo = units.OwnCombo;
            bool uiBlocking = hud != null && (hud.LobbyBlocking || hud.SuppressCombatInput);

            // Created by ChatGPT/Codex: wheel input belongs to the combo's route while the flight is active.
            if (settings.WheelCameraZoom && combo?.Active != true && !(playerInput?.ConsumedWheelThisFrame == true) && mouse != null)
            {
                // The scroll unit differs by platform and Input System version (1 or 120 per notch): count a sign per frame.
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())))
                    DistancePercent = Mathf.RoundToInt(DistancePercent * Mathf.Pow(1f - ZoomPerNotch, Mathf.Sign(scroll)));
            }

            var own = units.Own;
            bool centerHeld = false;

            if (!uiBlocking)
            {
                if (settings.GetActionBind(ActionBinding.CameraToggle).WasPressedThisFrame(kb, mouse))
                {
                    settings.CameraLock = !settings.CameraLock;
                    cameraFree = false;
                }

                var centerBind = settings.GetActionBind(ActionBinding.CameraCenter);
                centerHeld = centerBind.IsHeld(kb, mouse);
                if (centerBind.WasPressedThisFrame(kb, mouse) && own != null)
                {
                    cameraFree = false;
                    focusPosition = own.position;
                }

                if (mouse != null && !IsMiddleMouseBound(settings))
                {
                    if (mouse.middleButton.wasPressedThisFrame && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())))
                        panDrag = true;
                    if (!mouse.middleButton.isPressed)
                        panDrag = false;
                    if (panDrag)
                    {
                        var delta = mouse.delta.ReadValue();
                        if (delta.sqrMagnitude > 0.0001f)
                        {
                            float dragScale = (DistancePercent / 100f) * 0.025f;
                            focusPosition -= new Vector3(delta.x, 0f, delta.y) * dragScale;
                            cameraFree = true;
                        }
                    }
                }
                else
                {
                    panDrag = false;
                }
            }
            else
            {
                panDrag = false;
            }

            bool follow = (settings.CameraLock && !cameraFree) || centerHeld || combo?.Active == true || units.RouteCamera.HasValue;
            // Created by ChatGPT/Codex.
            if (own != null && follow)
            {
                focusPosition = units.RouteCamera ?? own.position;
            }
            else if (own != null && !uiBlocking)
            {
                var pan = ReadPanInput(kb, mouse, settings);
                if (pan.sqrMagnitude > 0f)
                {
                    focusPosition += pan * (settings.FreeCameraSpeed * WorldScale.MetersPerUnit * Time.deltaTime);
                    cameraFree = true;
                }
            }

            // Created by ChatGPT/Codex: frame the actual arena through Unity's field of view and aspect ratio.
            bool cinematic = combo?.Stage >= Fbt.Core.ThunderComboStage.Cinematic;
            if (cinematic)
            {
                if (!wasCinematic) { cinematicPosition = transform.position; cinematicRotation = transform.rotation; }
                float distance = Fbt.Core.ZenitsuCombo.CameraDistance * WorldScale.MetersPerUnit;
                Vector3 targetPos = Vector3.up * distance;
                if (MapWorld.Current != null && MapWorld.Current.Metadata != null)
                {
                    Rect walk = MapWorld.Current.Metadata.WalkBounds;
                    string zone = MapWorld.Current.ShownZone;
                    if (!string.IsNullOrEmpty(zone) && MapWorld.Current.Metadata.Zones != null)
                    {
                        foreach (var z in MapWorld.Current.Metadata.Zones)
                            if (z.Name == zone && z.WalkBounds.width > 0f) { walk = z.WalkBounds; break; }
                    }
                    if (walk.width > 0f && walk.height > 0f)
                    {
                        float halfW = walk.width * 0.5f * WorldScale.MetersPerUnit;
                        float halfH = walk.height * 0.5f * WorldScale.MetersPerUnit;
                        if (cam != null)
                        {
                            float tanHalfFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                            float neededY = Mathf.Max(halfH / tanHalfFov, halfW / (tanHalfFov * Mathf.Max(0.1f, cam.aspect)));
                            distance = Mathf.Max(distance, neededY * 1.08f);
                        }
                        var c = walk.center;
                        float groundY = WorldScale.GroundY(c.x * WorldScale.MetersPerUnit, c.y * WorldScale.MetersPerUnit);
                        targetPos = new Vector3(c.x * WorldScale.MetersPerUnit, groundY + distance, c.y * WorldScale.MetersPerUnit);
                    }
                }
                else if (cam != null)
                {
                    distance = Mathf.Max(distance, Fbt.Core.ZenitsuCombo.ArenaHalfSize * WorldScale.MetersPerUnit
                        / (Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Min(1f, cam.aspect)) * 1.15f);
                    targetPos = Vector3.up * distance;
                }
                float progress = combo.Stage == Fbt.Core.ThunderComboStage.Cinematic
                    ? Mathf.SmoothStep(0f, 1f, 1f - combo.StageRemaining / Fbt.Core.ZenitsuCombo.CameraDuration) : 1f;
                basePosition = Vector3.Lerp(cinematicPosition, targetPos, progress);
                transform.SetPositionAndRotation(basePosition, Quaternion.Slerp(cinematicRotation, Quaternion.Euler(90f, 0f, 0f), progress));
                velocity = Vector3.zero; wasCinematic = true;
                return;
            }
            wasCinematic = false;
            float smooth = settings.CameraSmoothTime;
            transform.rotation = smooth > 0.0001f
                ? Quaternion.Slerp(transform.rotation, normalRotation, 1f - Mathf.Exp(-Time.deltaTime / smooth))
                : normalRotation;
            // Created by ChatGPT/Codex: paired airborne moves keep both participants in the ground-centred view.
            focusPosition.y = WorldScale.GroundY(focusPosition.x, focusPosition.z);
            if (MapWorld.Current != null) focusPosition = MapWorld.Current.SoftenFocus(focusPosition);
            // Created by ChatGPT/Codex: every route endpoint recentres immediately, as Dota's camera anchor does.
            if (units.RouteCamera.HasValue || smooth <= 0.0001f || panDrag) { basePosition = focusPosition + offset * (DistancePercent / 100f); velocity = Vector3.zero; }
            else basePosition = Vector3.SmoothDamp(basePosition, focusPosition + offset * (DistancePercent / 100f), ref velocity, smooth);
            bool allowShake = settings.CameraShake && Time.time < shakeUntil;
            transform.position = allowShake ? basePosition + Random.insideUnitSphere * shakeAmplitude : basePosition;
            MapWorld.Current?.UpdateView(transform.position, own != null && follow ? own.position : focusPosition, own != null, Time.deltaTime);
        }

        static Vector3 ReadPanInput(Keyboard kb, Mouse mouse, GameSettings settings)
        {
            Vector3 pan = Vector3.zero;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) pan.x -= 1f;
                if (kb.rightArrowKey.isPressed) pan.x += 1f;
                if (kb.upArrowKey.isPressed) pan.z += 1f;
                if (kb.downArrowKey.isPressed) pan.z -= 1f;
            }

            if (settings.EdgePan && Application.isFocused && mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                int edge = settings.EdgePanWidth;
                if (pos.x <= edge) pan.x -= 1f;
                else if (pos.x >= Screen.width - edge - 1) pan.x += 1f;
                if (pos.y <= edge) pan.z -= 1f;
                else if (pos.y >= Screen.height - edge - 1) pan.z += 1f;
            }
            return pan;
        }

        static bool IsMiddleMouseBound(GameSettings settings)
        {
            for (int i = 0; i < GameSettings.SlotCount; i++)
                if (settings.GetSlotBind(i).Mouse == BindMouseButton.Middle) return true;
            foreach (ActionBinding a in System.Enum.GetValues(typeof(ActionBinding)))
                if (settings.GetActionBind(a).Mouse == BindMouseButton.Middle) return true;
            return false;
        }
    }
}
