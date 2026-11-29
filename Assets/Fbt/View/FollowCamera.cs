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
        bool hasInitializedFocus;
        bool panDrag;
        internal const int MinDistancePercent = GameSettings.MinCameraDistance;
        internal const int MaxDistancePercent = GameSettings.MaxCameraDistance;

        /// <summary>Snaps the camera focus (including free camera) to a world position.</summary>
        public void CenterOn(Vector3 worldPos)
        {
            focusPosition = worldPos;
            hasInitializedFocus = true;
        }

        // Created by ChatGPT/Codex: the menu and wheel update the same local preference.
        internal int DistancePercent
        {
            get => GameSettings.Current.CameraDistancePercent;
            set => GameSettings.Current.CameraDistancePercent = value;
        }

        const float ShakeSampleInterval = 1f / 60f;
        static float shakeAmplitude, shakeRemaining, shakeStepAccum;
        static Vector3 shakeOffset;

        /// <summary>
        /// WC3 CameraSetEQNoiseForPlayer for the local player: source and target jitter by 2 × magnitude game
        /// units (Blizzard.j; sampled at 60 Hz simulation rate) until <paramref name="seconds"/> pass, then
        /// CameraClearNoiseForPlayer. A new shake replaces the old.
        /// </summary>
        public static void Shake(float magnitude, float seconds)
        {
            if (!GameSettings.Current.CameraShake) return;
            shakeAmplitude = 2f * magnitude * WorldScale.MetersPerUnit;
            shakeRemaining = seconds;
            shakeStepAccum = ShakeSampleInterval;
        }

        internal static void ClearShake()
        {
            shakeAmplitude = 0f;
            shakeRemaining = 0f;
            shakeOffset = Vector3.zero;
            shakeStepAccum = 0f;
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

        void OnDisable()
        {
            if (Cursor.lockState == CursorLockMode.Confined)
                Cursor.lockState = CursorLockMode.None;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && Cursor.lockState == CursorLockMode.Confined)
                Cursor.lockState = CursorLockMode.None;
        }

        internal static bool ShouldConfineCursor(bool focused, bool uiBlocking, bool hasOwn, bool cameraLock, bool edgePan) =>
            focused && !uiBlocking && hasOwn && !cameraLock && edgePan;

        internal static Vector3 ComputeEdgePan(Vector2 pos, int screenW, int screenH, int edgeWidth)
        {
            if (screenW <= 0 || screenH <= 0) return Vector3.zero;
            bool inViewport = pos.x >= 0f && pos.x <= screenW && pos.y >= 0f && pos.y <= screenH;
            if (!inViewport) return Vector3.zero;
            Vector3 pan = Vector3.zero;
            if (pos.x <= edgeWidth) pan.x -= 1f;
            else if (pos.x >= screenW - edgeWidth - 1) pan.x += 1f;
            if (pos.y <= edgeWidth) pan.z -= 1f;
            else if (pos.y >= screenH - edgeWidth - 1) pan.z += 1f;
            return pan;
        }

        void LateUpdate()
        {
            var settings = GameSettings.Current;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            var combo = units.OwnCombo;
            bool uiBlocking = hud != null && (hud.LobbyBlocking || hud.SuppressCombatInput);

            var own = units.Own;
            if (own == null)
                hasInitializedFocus = false;

            bool centerHeld = false;
            bool localConsumedWheel = false;

            if (!uiBlocking)
            {
                var toggleBind = settings.GetActionBind(ActionBinding.CameraToggle);
                if (toggleBind.WasPressedThisFrame(kb, mouse))
                {
                    if (toggleBind.UsesWheel) localConsumedWheel = true;
                    settings.CameraLock = !settings.CameraLock;
                }

                var centerBind = settings.GetActionBind(ActionBinding.CameraCenter);
                centerHeld = centerBind.IsHeld(kb, mouse);
                if (centerBind.WasPressedThisFrame(kb, mouse))
                {
                    if (centerBind.UsesWheel) localConsumedWheel = true;
                    if (own != null) CenterOn(own.position);
                }
            }

            var desiredLock = ShouldConfineCursor(Application.isFocused, uiBlocking, own != null, settings.CameraLock, settings.EdgePan)
                ? CursorLockMode.Confined
                : CursorLockMode.None;
            if (Cursor.lockState != desiredLock) Cursor.lockState = desiredLock;

            // Created by ChatGPT/Codex: wheel input belongs to the combo's route while the flight is active.
            if (settings.WheelCameraZoom && combo?.Active != true && !localConsumedWheel
                && !(playerInput?.ConsumedWheelThisFrame == true) && !(hud?.ConsumedWheelThisFrame == true) && mouse != null)
            {
                // The scroll unit differs by platform and Input System version (1 or 120 per notch): count a sign per frame.
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())))
                    DistancePercent = Mathf.RoundToInt(DistancePercent * Mathf.Pow(1f - ZoomPerNotch, Mathf.Sign(scroll)));
            }

            bool follow = settings.CameraLock || centerHeld || combo?.Active == true || units.RouteCamera.HasValue;

            bool snapInitial = false;
            if (own != null && !hasInitializedFocus)
            {
                focusPosition = own.position;
                hasInitializedFocus = true;
                snapInitial = true;
            }

            if (!uiBlocking && !follow && mouse != null && !IsMiddleMouseBound(settings))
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
                    }
                }
            }
            else
            {
                panDrag = false;
            }

            // Created by ChatGPT/Codex.
            if (own != null && follow)
            {
                focusPosition = units.RouteCamera ?? own.position;
            }
            else if (own != null && !uiBlocking)
            {
                var pan = ReadPanInput(kb, mouse, settings, hud);
                if (pan.sqrMagnitude > 0f)
                    focusPosition += pan * (settings.FreeCameraSpeed * WorldScale.MetersPerUnit * Time.unscaledDeltaTime);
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
            float camDt = Time.unscaledDeltaTime;
            float smooth = settings.CameraSmoothTime;
            transform.rotation = smooth > 0.0001f
                ? Quaternion.Slerp(transform.rotation, normalRotation, 1f - Mathf.Exp(-camDt / smooth))
                : normalRotation;
            // Created by ChatGPT/Codex: paired airborne moves keep both participants in the ground-centred view.
            if (MapWorld.Current != null)
            {
                focusPosition = MapWorld.Current.ClampFocus(focusPosition);
            }
            else
            {
                float maxBounds = Fbt.Core.ZenitsuCombo.ArenaHalfSize * WorldScale.MetersPerUnit;
                focusPosition.x = Mathf.Clamp(focusPosition.x, -maxBounds, maxBounds);
                focusPosition.z = Mathf.Clamp(focusPosition.z, -maxBounds, maxBounds);
            }
            focusPosition.y = WorldScale.GroundY(focusPosition.x, focusPosition.z);

            Vector3 renderFocus = MapWorld.Current != null ? MapWorld.Current.SoftenFocus(focusPosition) : focusPosition;
            renderFocus.y = WorldScale.GroundY(renderFocus.x, renderFocus.z);
            // Created by ChatGPT/Codex: every route endpoint recentres immediately, as Dota's camera anchor does.
            if (snapInitial || units.RouteCamera.HasValue || smooth <= 0.0001f || panDrag) { basePosition = renderFocus + offset * (DistancePercent / 100f); velocity = Vector3.zero; }
            else basePosition = Vector3.SmoothDamp(basePosition, renderFocus + offset * (DistancePercent / 100f), ref velocity, smooth, Mathf.Infinity, camDt);
            float shakeDt = VfxPlayer.Paused ? 0f : Time.deltaTime * ViewClock.GlobalTimeScale;
            if (shakeRemaining > 0f && shakeDt > 0f)
            {
                shakeRemaining = Mathf.Max(0f, shakeRemaining - shakeDt);
                shakeStepAccum += shakeDt;
                if (shakeStepAccum >= ShakeSampleInterval)
                {
                    shakeStepAccum %= ShakeSampleInterval;
                    shakeOffset = Random.insideUnitSphere * shakeAmplitude;
                }
            }
            bool allowShake = settings.CameraShake && shakeRemaining > 0f;
            transform.position = allowShake ? basePosition + shakeOffset : basePosition;
            MapWorld.Current?.UpdateView(transform.position, own != null && follow ? own.position : renderFocus, own != null, camDt);
        }

        static Vector3 ReadPanInput(Keyboard kb, Mouse mouse, GameSettings settings, GameHud hud)
        {
            Vector3 pan = Vector3.zero;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) pan.x -= 1f;
                if (kb.rightArrowKey.isPressed) pan.x += 1f;
                if (kb.upArrowKey.isPressed) pan.z += 1f;
                if (kb.downArrowKey.isPressed) pan.z -= 1f;
            }

            if (settings.EdgePan && Application.isFocused && mouse != null && hud?.IsPointerCaptured != true)
                pan += ComputeEdgePan(mouse.position.ReadValue(), Screen.width, Screen.height, settings.EdgePanWidth);
            if (pan.sqrMagnitude > 1f) pan.Normalize();
            return pan;
        }

        static readonly ActionBinding[] AllActionBindings = (ActionBinding[])System.Enum.GetValues(typeof(ActionBinding));

        static bool IsMiddleMouseBound(GameSettings settings)
        {
            for (int i = 0; i < GameSettings.SlotCount; i++)
                if (settings.GetSlotBind(i).Mouse == BindMouseButton.Middle) return true;
            for (int i = 0; i < GameSettings.ItemSlotCount; i++)
                if (settings.GetItemBind(i).Mouse == BindMouseButton.Middle) return true;
            for (int i = 0; i < AllActionBindings.Length; i++)
                if (settings.GetActionBind(AllActionBindings[i]).Mouse == BindMouseButton.Middle) return true;
            return false;
        }
    }
}
