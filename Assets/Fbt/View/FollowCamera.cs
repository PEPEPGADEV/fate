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
        Vector3 smoothedFocus;
        float smoothedZoom, zoomVelocity;
        float flightZoom;
        Vector3 flightLead;
        float cameraTiltWeight;
        float cameraTiltPitch = 55f;
        float cameraTiltDistScale = 1f;
        float cameraTiltFov = 60f;
        float cameraTiltNorthOffset;
        bool cameraTiltFarApplied;
        bool hasSmoothedFocus;
        Quaternion normalRotation, baseRotation, cinematicRotation;
        float normalFov = 60f;
        float normalNearClip = 0.3f;
        float normalFarClip = 1000f;
        CameraClearFlags normalClearFlags = CameraClearFlags.Skybox;
        Color normalBgColor = Color.black;
        bool normalOcclusionCulling = true;
        bool normalFogEnabled;
        bool sideBackdropActive;
        bool blackBackdropHidesWorld;
        bool sideZoneBackdropActive;
        internal static bool BlackBackdropActive { get; private set; }
        internal float NormalFov => normalFov;
        Vector3 cinematicPosition;
        bool wasCinematic, wasVespaSide, wasFirstPerson, wasVoidBlack;
        float sideExitRevealZoom, sideExitRevealFov;
        bool sideSnapOnExit;
        float fpYaw, fpPitch;
        ushort lastFpWarpSeq;
        Vector3 fpEntryPos;
        Quaternion fpEntryRot;

        internal bool IsFirstPersonActive => wasFirstPerson;
        internal Vector3 FirstPersonForward { get; private set; } = Vector3.forward;
        internal Quaternion FirstPersonRotation { get; private set; } = Quaternion.identity;
        internal Vector2 FirstPersonMouseDelta { get; private set; }
        internal Vector3 FirstPersonCameraPos { get; private set; }

        const float DisorientSnapRate = 24f;
        const float DisorientUnwindWindow = 0.60f;
        const float DisorientFallbackUnwindRate = 10f;
        static int disorientResetGen;
        int seenDisorientResetGen;
        int seenDisorientHitSeq;
        float disorientYaw;
        float disorientTargetYaw;
        bool disorientWasUnwinding;
        float disorientUnwindStartYaw;
        float illusionOrbitYawDeg;
        bool wasMansionFlashback;
        bool wasSilhouettePull;
        bool wasForcedHeroLock;

        Vector3 focusPosition;
        internal Vector3 FocusPosition => focusPosition;
        bool hasInitializedFocus;
        bool panDrag;
        bool isTriadCameraFollower;
        bool isTriadHandsScope;
        bool wasTriadHandsScope;
        float triadScopeZoomPercent = DefaultTriadScopeZoom;
        bool triadHeadFollowingDuelist;
        internal bool IsTriadCameraFollowerActive => isTriadCameraFollower;
        internal bool IsTriadHandsScopeActive => isTriadHandsScope;
        internal float TriadHandsScopeZoomPercent => triadScopeZoomPercent;

        const float DefaultTriadScopeZoom = 72f;
        const float MinTriadScopeZoom = 45f;
        const float MaxTriadScopeZoom = 92f;
        const float TriadScopeMouseScale = 1.15f;

        internal float TriadHandsScopeVisibleRadiusMeters
        {
            get
            {
                float fov = cam != null ? cam.fieldOfView : normalFov;
                float dist = offset.magnitude * (triadScopeZoomPercent / 100f);
                float screenWorldH = 2f * dist * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                return screenWorldH * TriadScopeOverlay.LensHeightFraction;
            }
        }
        byte lastOwnZone = Fbt.Core.MapNavGrid.ZoneOutside;
        int lastOwnSnowSlot = -1;
        int lastOwnUnitId = -1;
        bool wasOwnDead;
        int spectateUnitId = -1;
        float spectateEdgePanUnlockTime;
        Fbt.Core.DuelPhase lastDuelPhase = Fbt.Core.DuelPhase.Inactive;
        bool lastMansionEventActive;
        bool lastOwnIntruding;
        internal const int MinDistancePercent = GameSettings.MinCameraDistance;
        internal const int MaxDistancePercent = GameSettings.MaxCameraDistance;

        internal bool TryGetTriadHeadCameraState(out Vector3 focusWorld, out int zoomPercent, out bool lockedOnHero)
        {
            if (!hasInitializedFocus || (lastDuelPhase != Fbt.Core.DuelPhase.Intro && lastDuelPhase != Fbt.Core.DuelPhase.Fighting))
            {
                focusWorld = default;
                zoomPercent = Fbt.Core.DuelState.DefaultTriadCameraZoom;
                lockedOnHero = false;
                return false;
            }
            focusWorld = focusPosition;
            zoomPercent = DistancePercent;
            lockedOnHero = triadHeadFollowingDuelist;
            return true;
        }

        /// <summary>Snaps the camera focus (including free camera) to a world position.</summary>
        public void CenterOn(Vector3 worldPos)
        {
            if (isTriadCameraFollower) return;
            spectateUnitId = -1;
            CenterOnCore(worldPos);
        }

        internal void SpectateUnit(int unitId, Vector3 worldPos)
        {
            if (isTriadCameraFollower) return;
            spectateUnitId = unitId;
            spectateEdgePanUnlockTime = Time.unscaledTime + 0.30f;
            CenterOnCore(worldPos);
        }

        internal void ClearSpectateUnit() => spectateUnitId = -1;

        void CenterOnCore(Vector3 worldPos)
        {
            string prevZone = MapWorld.Current != null ? MapWorld.Current.ShownZone : null;
            int prevSnowSlot = MapWorld.Current != null ? MapWorld.Current.ShownSnowSlot : 0;
            focusPosition = worldPos;
            hasInitializedFocus = true;
            if (MapWorld.Current != null)
            {
                MapWorld.Current.ShowZoneForWorld(worldPos);
                if (MapWorld.Current.ShownZone != prevZone || MapWorld.Current.ShownSnowSlot != prevSnowSlot)
                {
                    hasSmoothedFocus = false;
                    velocity = Vector3.zero;
                }
            }
        }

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

        internal static void ClearDisorient() => disorientResetGen++;

        void Awake()
        {
            cam = GetComponent<Camera>();
            hud = FindFirstObjectByType<GameHud>();
            playerInput = FindFirstObjectByType<PlayerInput>();
            if (units == null) units = FindFirstObjectByType<UnitViews>();
            offset = transform.position;
            normalRotation = transform.rotation;
            if (cam != null)
            {
                normalFov = cam.fieldOfView;
                normalNearClip = cam.nearClipPlane;
                normalFarClip = cam.farClipPlane;
                normalClearFlags = cam.clearFlags;
                normalBgColor = cam.backgroundColor;
                normalOcclusionCulling = cam.useOcclusionCulling;
            }
            baseRotation = normalRotation;
            smoothedZoom = DistancePercent / 100f;
            basePosition = offset * smoothedZoom;
            transform.position = basePosition;
        }

        // Mouse wheel scales the scene offset along its own direction (closer or farther, same angle).
        const float ZoomPerNotch = 0.1f;

        void OnDisable()
        {
            if (Cursor.lockState == CursorLockMode.Confined || Cursor.lockState == CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
            wasFirstPerson = false;
            isTriadCameraFollower = false;
            isTriadHandsScope = false;
            wasTriadHandsScope = false;
            triadHeadFollowingDuelist = false;
            if (cam != null) cam.nearClipPlane = normalNearClip;
            RestoreSideBackdrop();
        }

        void SetSideBlackBackdrop(bool active, bool hideWorldBackdrop = true)
        {
            bool effectiveHide = active && hideWorldBackdrop;
            if (active == BlackBackdropActive && effectiveHide == blackBackdropHidesWorld) return;
            bool wasActive = BlackBackdropActive;
            BlackBackdropActive = active;
            blackBackdropHidesWorld = effectiveHide;
            MapWorld.Current?.SetBackdropHidden(effectiveHide);
            if (active && !wasActive)
            {
                normalFogEnabled = RenderSettings.fog;
                RenderSettings.fog = false;
            }
            else if (!active && wasActive)
            {
                RenderSettings.fog = normalFogEnabled;
            }
        }

        void RestoreSideBackdrop()
        {
            bool wasBlack = BlackBackdropActive;
            SetSideBlackBackdrop(false);
            if (sideBackdropActive)
            {
                sideBackdropActive = false;
                if (cam != null)
                {
                    cam.nearClipPlane = normalNearClip;
                    cam.farClipPlane = normalFarClip;
                    cam.clearFlags = normalClearFlags;
                    cam.backgroundColor = normalBgColor;
                    cam.useOcclusionCulling = normalOcclusionCulling;
                }
            }
            if (wasBlack)
                MapSky.Current?.ReapplyBackdropToCamera();
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && (Cursor.lockState == CursorLockMode.Confined || Cursor.lockState == CursorLockMode.Locked))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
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
            if (hud != null && hud.IsStageCameraActive)
            {
                RestoreSideBackdrop();
                if (Cursor.lockState == CursorLockMode.Confined || Cursor.lockState == CursorLockMode.Locked)
                    Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
                panDrag = false;
                isTriadCameraFollower = false;
                isTriadHandsScope = false;
                wasTriadHandsScope = false;
                triadHeadFollowingDuelist = false;
                wasCinematic = false;
                wasVespaSide = false;
                sideSnapOnExit = false;
                wasFirstPerson = false;
                FirstPersonMouseDelta = Vector2.zero;
                hasSmoothedFocus = false;
                hasInitializedFocus = false;
                lastOwnZone = Fbt.Core.MapNavGrid.ZoneOutside;
                lastOwnSnowSlot = -1;
                lastOwnUnitId = -1;
                wasOwnDead = false;
                spectateUnitId = -1;
                lastDuelPhase = Fbt.Core.DuelPhase.Inactive;
                velocity = Vector3.zero;
                zoomVelocity = 0f;
                flightZoom = 0f;
                flightLead = Vector3.zero;
                baseRotation = normalRotation;
                disorientYaw = 0f;
                disorientTargetYaw = 0f;
                disorientWasUnwinding = false;
                disorientUnwindStartYaw = 0f;
                seenDisorientHitSeq = 0;
                ClearShake();
                return;
            }
            if (units == null) return;
            if (!units.ActiveFirstPersonCamera.Active && cam != null)
            {
                if (cam.fieldOfView != normalFov)
                    cam.fieldOfView = Mathf.MoveTowards(cam.fieldOfView, normalFov, 140f * Time.unscaledDeltaTime);
                if (cam.nearClipPlane != normalNearClip)
                    cam.nearClipPlane = normalNearClip;
            }

            var settings = GameSettings.Current;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            var combo = units.OwnCombo;
            bool uiBlocking = hud != null && (hud.LobbyBlocking || hud.SuppressCombatInput);

            var curWorld = units.ActiveWorld;
            var ownCoreUnit = units.ActiveOwnUnit;
            var own = units.Own;
            bool ownDead = ownCoreUnit != null && !ownCoreUnit.IsAlive;
            bool forcedHeroLock = own != null && units.OwnLocksCameraOnHero;
            bool controllingCompanion = playerInput != null && playerInput.ControllingCompanion && playerInput.InspectedUnitId < 0;
            Transform spectateTarget = null;
            if (spectateUnitId >= 0)
            {
                if (!ownDead || curWorld == null || forcedHeroLock || controllingCompanion)
                {
                    spectateUnitId = -1;
                }
                else
                {
                    var specUnit = curWorld.GetUnit(spectateUnitId);
                    bool validSpec = specUnit != null
                        && specUnit.Kind == Fbt.Core.UnitKind.Hero
                        && specUnit.Id != ownCoreUnit.Id
                        && specUnit.IsAlive
                        && curWorld.AreAllies(specUnit, ownCoreUnit)
                        && !specUnit.IsHiddenFromMap
                        && (!curWorld.HidesOutOfSightAllies(ownCoreUnit) || curWorld.IsVisibleTo(specUnit, ownCoreUnit));
                    if (validSpec)
                        spectateTarget = units.Drawn(spectateUnitId, out _);
                    else
                        spectateUnitId = -1;
                }
            }
            var duelistFocus = forcedHeroLock ? null : units.DuelistFocusTransform;
            var focusTarget = spectateTarget ?? duelistFocus ?? own;
            bool hasWorld = units.HasWorld;
            if (own == null && !hasWorld)
            {
                hasInitializedFocus = false;
                wasForcedHeroLock = false;
                isTriadCameraFollower = false;
                isTriadHandsScope = false;
                wasTriadHandsScope = false;
                triadHeadFollowingDuelist = false;
                lastOwnZone = Fbt.Core.MapNavGrid.ZoneOutside;
                lastOwnSnowSlot = -1;
                lastOwnUnitId = -1;
                wasOwnDead = false;
                spectateUnitId = -1;
                lastDuelPhase = Fbt.Core.DuelPhase.Inactive;
            }

            var curDuelPhase = curWorld != null && curWorld.Rounds.Enabled
                ? curWorld.Rounds.Duel.Phase
                : Fbt.Core.DuelPhase.Inactive;
            bool triadArenaActive = curWorld != null && curWorld.Rounds.Enabled && curWorld.Rounds.Duel.IsTriadArena;
            var triadActorUnit = triadArenaActive && playerInput != null && playerInput.LocalTriadActorHeroId >= 0
                ? (curWorld.GetUnit(playerInput.LocalTriadActorHeroId) ?? ownCoreUnit)
                : ownCoreUnit;
            var localTriadRole = triadArenaActive
                ? (playerInput != null ? playerInput.LocalTriadRole : curWorld.GetTriadRole(triadActorUnit))
                : Fbt.Core.TriadRole.None;
            bool triadHandsScope = triadArenaActive && localTriadRole == Fbt.Core.TriadRole.Hands;
            bool triadCameraFollower = triadArenaActive && localTriadRole == Fbt.Core.TriadRole.Legs;
            isTriadCameraFollower = triadCameraFollower;
            isTriadHandsScope = triadHandsScope;

            bool centerHeld = false;
            bool localConsumedWheel = false;
            bool triadLegsKeyboardMove = playerInput != null && playerInput.IsTriadLegsMoveActive;

            if (!uiBlocking && !units.ActiveFirstPersonCamera.Active && !units.ActiveSideCamera.Active && !forcedHeroLock && !triadCameraFollower)
            {
                if (!triadHandsScope)
                {
                    var toggleBind = settings.GetActionBind(ActionBinding.CameraToggle);
                    if (!(triadLegsKeyboardMove && PlayerInput.IsTriadLegsMoveBind(toggleBind)) && toggleBind.WasPressedThisFrame(kb, mouse))
                    {
                        if (toggleBind.UsesWheel) localConsumedWheel = true;
                        settings.CameraLock = !settings.CameraLock;
                    }
                }

                var centerBind = settings.GetActionBind(ActionBinding.CameraCenter);
                bool centerBlocked = triadLegsKeyboardMove && PlayerInput.IsTriadLegsMoveBind(centerBind);
                centerHeld = !centerBlocked && !triadHandsScope && centerBind.IsHeld(kb, mouse);
                if (!centerBlocked && centerBind.WasPressedThisFrame(kb, mouse))
                {
                    if (centerBind.UsesWheel) localConsumedWheel = true;
                    if (focusTarget != null) CenterOn(focusTarget.position);
                }
            }

            var fp = units.ActiveFirstPersonCamera;
            if (fp.Active)
            {
                float fpDt = Time.unscaledDeltaTime;
                float minPitch = fp.MinPitch < -0.1f ? fp.MinPitch : -32f;
                float maxPitch = fp.MaxPitch > 0.1f ? fp.MaxPitch : 32f;
                if (!wasFirstPerson)
                {
                    fpEntryPos = transform.position;
                    fpEntryRot = transform.rotation;
                    var initFwd = fp.InitialForward;
                    initFwd.y = 0f;
                    if (initFwd.sqrMagnitude < 1e-5f) initFwd = Vector3.forward;
                    else initFwd.Normalize();
                    fpYaw = Mathf.Atan2(initFwd.x, initFwd.z) * Mathf.Rad2Deg;
                    fpPitch = 0f;
                    lastFpWarpSeq = fp.WarpSeq;
                    wasFirstPerson = true;
                }
                else if (fp.WarpSeq != lastFpWarpSeq)
                {
                    lastFpWarpSeq = fp.WarpSeq;
                    var warpFwd = fp.WarpForward;
                    warpFwd.y = 0f;
                    if (warpFwd.sqrMagnitude > 1e-5f)
                    {
                        warpFwd.Normalize();
                        fpYaw = Mathf.Atan2(warpFwd.x, warpFwd.z) * Mathf.Rad2Deg;
                    }
                }

                bool freeCursor = fp.IsFreeMode && hud != null && hud.FreeCursorActive;
                bool allowMouseLook = Application.isFocused && !uiBlocking && !freeCursor && !VfxPlayer.Paused && mouse != null;
                if (allowMouseLook)
                {
                    if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
                    if (Cursor.visible) Cursor.visible = false;
                    var delta = mouse.delta.ReadValue();
                    float dx = Mathf.Clamp(delta.x, -120f, 120f);
                    float dy = Mathf.Clamp(delta.y, -120f, 120f);
                    float mouseSensitivity = settings.FirstPersonMouseSensitivity;
                    fpYaw = Mathf.Repeat(fpYaw + dx * mouseSensitivity, 360f);
                    fpPitch = Mathf.Clamp(fpPitch - dy * mouseSensitivity, minPitch, maxPitch);
                    FirstPersonMouseDelta = new Vector2(dx, dy);
                }
                else
                {
                    if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
                    if (!Cursor.visible) Cursor.visible = true;
                    fpPitch = Mathf.Clamp(fpPitch, minPitch, maxPitch);
                    FirstPersonMouseDelta = Vector2.zero;
                }

                Quaternion aimRot = Quaternion.Euler(fpPitch, fpYaw, 0f);
                FirstPersonRotation = aimRot;
                FirstPersonForward = aimRot * Vector3.forward;

                Quaternion visualRot = Quaternion.Euler(
                    Mathf.Clamp(fpPitch - fp.RecoilPitch, minPitch - 14f, maxPitch + 14f),
                    fpYaw + fp.RecoilYaw,
                    fp.RecoilRoll);

                float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fp.Blend));
                basePosition = Vector3.Lerp(fpEntryPos, fp.EyePosition, b);
                baseRotation = Quaternion.Slerp(fpEntryRot, visualRot, b);
                if (cam != null)
                {
                    cam.fieldOfView = Mathf.Lerp(normalFov, fp.TargetFov > 1f ? fp.TargetFov : 62f, b);
                    cam.nearClipPlane = Mathf.Min(normalNearClip, 0.14f);
                }

                float fpShakeDt = VfxPlayer.Paused ? 0f : Time.deltaTime * ViewClock.OwnTimeScale;
                if (shakeRemaining > 0f && fpShakeDt > 0f)
                {
                    shakeRemaining = Mathf.Max(0f, shakeRemaining - fpShakeDt);
                    shakeStepAccum += fpShakeDt;
                    if (shakeStepAccum >= ShakeSampleInterval)
                    {
                        shakeStepAccum %= ShakeSampleInterval;
                        shakeOffset = Random.insideUnitSphere * shakeAmplitude;
                    }
                }
                bool allowFpShake = settings.CameraShake && shakeRemaining > 0f;
                Vector3 finalPos = allowFpShake ? basePosition + shakeOffset * 0.16f : basePosition;
                transform.SetPositionAndRotation(finalPos, baseRotation);
                FirstPersonCameraPos = finalPos;
                velocity = Vector3.zero;
                panDrag = false;
                isTriadCameraFollower = false;
                isTriadHandsScope = false;
                wasTriadHandsScope = false;
                triadHeadFollowingDuelist = false;
                wasCinematic = false;
                wasVespaSide = false;
                bool fpVoidBlack = units.VoidBlackBackdropActive;
                if (fpVoidBlack)
                {
                    wasVoidBlack = true;
                    if (cam != null)
                    {
                        if (!sideBackdropActive)
                        {
                            normalClearFlags = cam.clearFlags;
                            normalBgColor = cam.backgroundColor;
                            sideBackdropActive = true;
                        }
                        cam.clearFlags = CameraClearFlags.SolidColor;
                        cam.backgroundColor = Color.black;
                        SetSideBlackBackdrop(true, hideWorldBackdrop: !units.VoidMansionModeActive);
                    }
                }
                else
                {
                    wasVoidBlack = false;
                    RestoreSideBackdrop();
                }
                hasSmoothedFocus = false;
                if (own != null) focusPosition = own.position;
                if (MapWorld.Current != null)
                {
                    Vector3 watchedWorld = units.VoidMansionModeActive ? finalPos : finalPos + FirstPersonForward * 10f;
                    MapWorld.Current.UpdateView(finalPos, watchedWorld, hasHero: false, fpDt);
                }
                return;
            }
            if (wasFirstPerson)
            {
                wasFirstPerson = false;
                FirstPersonMouseDelta = Vector2.zero;
                if (cam != null) cam.nearClipPlane = normalNearClip;
                if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
                if (own != null) focusPosition = own.position;
                hasSmoothedFocus = false;
            }

            bool triadFreeCursor = hud != null && hud.FreeCursorActive;
            bool allowHandsScopeAim = triadHandsScope && Application.isFocused && !uiBlocking && !triadFreeCursor && !VfxPlayer.Paused && mouse != null;
            bool hideTriadOwnCursor = triadArenaActive
                && (localTriadRole == Fbt.Core.TriadRole.Head || localTriadRole == Fbt.Core.TriadRole.Legs)
                && Application.isFocused && !uiBlocking && !triadFreeCursor && !VfxPlayer.Paused;

            if (triadHandsScope)
            {
                if (allowHandsScopeAim)
                {
                    if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
                    if (Cursor.visible) Cursor.visible = false;
                }
                else
                {
                    if (Cursor.lockState == CursorLockMode.Locked || Cursor.lockState == CursorLockMode.Confined)
                        Cursor.lockState = CursorLockMode.None;
                    if (!Cursor.visible) Cursor.visible = true;
                }
            }
            else
            {
                if (wasTriadHandsScope)
                {
                    wasTriadHandsScope = false;
                    if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
                }
                var desiredLock = ShouldConfineCursor(Application.isFocused, uiBlocking, own != null || hasWorld, (settings.CameraLock || forcedHeroLock || triadCameraFollower) && own != null, settings.EdgePan)
                    ? CursorLockMode.Confined
                    : CursorLockMode.None;
                if (Cursor.lockState != desiredLock) Cursor.lockState = desiredLock;
                bool desiredVisible = !hideTriadOwnCursor;
                if (Cursor.visible != desiredVisible) Cursor.visible = desiredVisible;
            }

            if (triadHandsScope)
            {
                if (allowHandsScopeAim && !forcedHeroLock && combo?.Active != true && !units.ActiveSideCamera.Active && !localConsumedWheel
                    && !(playerInput != null && playerInput.ConsumedWheelThisFrame) && !(hud != null && hud.ConsumedWheelThisFrame))
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll != 0f)
                        triadScopeZoomPercent = Mathf.Clamp(triadScopeZoomPercent * Mathf.Pow(1f - 0.12f, Mathf.Sign(scroll)), MinTriadScopeZoom, MaxTriadScopeZoom);
                }
            }
            else if (settings.WheelCameraZoom && !forcedHeroLock && !triadCameraFollower && combo?.Active != true && !units.ActiveSideCamera.Active && !localConsumedWheel
                && !(playerInput != null && playerInput.ConsumedWheelThisFrame) && !(hud != null && hud.ConsumedWheelThisFrame) && mouse != null)
            {
                // The scroll unit differs by platform and Input System version (1 or 120 per notch): count a sign per frame.
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue())))
                    DistancePercent = Mathf.RoundToInt(DistancePercent * Mathf.Pow(1f - ZoomPerNotch, Mathf.Sign(scroll)));
            }

            if (spectateTarget != null && !uiBlocking && !settings.CameraLock)
            {
                bool manualDrag = mouse != null && !IsMiddleMouseBound(settings)
                    && mouse.middleButton.wasPressedThisFrame
                    && (hud == null || !hud.BlocksWorldInput(mouse.position.ReadValue()));
                bool arrowPan = kb != null
                    && (kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed || kb.upArrowKey.isPressed || kb.downArrowKey.isPressed);
                bool edgePan = settings.EdgePan && Application.isFocused && mouse != null
                    && Time.unscaledTime >= spectateEdgePanUnlockTime
                    && (hud == null || (!hud.IsPointerCaptured && !hud.BlocksWorldInput(mouse.position.ReadValue())))
                    && ComputeEdgePan(mouse.position.ReadValue(), Screen.width, Screen.height, settings.EdgePanWidth).sqrMagnitude > 0f;
                if (manualDrag || arrowPan || edgePan)
                {
                    spectateUnitId = -1;
                    spectateTarget = null;
                    focusTarget = duelistFocus ?? own;
                }
            }

            bool spectateFollow = spectateTarget != null;
            bool follow = focusTarget != null && (spectateFollow || (settings.CameraLock && !ownDead) || forcedHeroLock || centerHeld || combo?.Active == true || units.ActiveSideCamera.Active || units.RouteCamera.HasValue);

            bool snapInitial = false;
            if (wasOwnDead && !ownDead && own != null)
            {
                MapWorld.Current?.ShowZoneForWorld(own.position);
                focusPosition = focusTarget != null ? focusTarget.position : own.position;
                hasInitializedFocus = true;
                snapInitial = true;
            }
            wasOwnDead = ownDead;
            if (forcedHeroLock && !wasForcedHeroLock)
            {
                focusPosition = own.position;
                hasInitializedFocus = true;
                snapInitial = true;
            }
            wasForcedHeroLock = forcedHeroLock;
            if (focusTarget != null && !hasInitializedFocus)
            {
                focusPosition = focusTarget.position;
                hasInitializedFocus = true;
                snapInitial = true;
            }
            MapWorld.DuelArenaOnlyCamera = curWorld != null && curWorld.Rounds.Enabled
                && (curDuelPhase == Fbt.Core.DuelPhase.Intro || curDuelPhase == Fbt.Core.DuelPhase.Fighting)
                && ownCoreUnit != null && (curWorld.Rounds.Duel.IsTriadArena || curWorld.Rounds.Duel.IsDuelist(ownCoreUnit));
            if (curDuelPhase != lastDuelPhase)
            {
                var prevDuelPhase = lastDuelPhase;
                lastDuelPhase = curDuelPhase;
                if (curDuelPhase == Fbt.Core.DuelPhase.Intro || curDuelPhase == Fbt.Core.DuelPhase.Fighting)
                {
                    if (MapWorld.Current != null) MapWorld.Current.ShowZone(MapWorld.DuelZone);
                    if (prevDuelPhase != Fbt.Core.DuelPhase.Intro || curDuelPhase == Fbt.Core.DuelPhase.Intro)
                    {
                        if (focusTarget != null)
                            focusPosition = focusTarget.position;
                        else
                            focusPosition = WorldScale.ToWorld(Fbt.Core.MapNavGrid.DuelArenaCenter);
                        hasInitializedFocus = true;
                        snapInitial = true;
                    }
                }
                else if (curDuelPhase == Fbt.Core.DuelPhase.Selection)
                {
                    if (MapWorld.Current != null) MapWorld.Current.ShowZone(MapWorld.DuelZone);
                    if (own != null) focusPosition = own.position;
                    else focusPosition = WorldScale.ToWorld(Fbt.Core.MapNavGrid.DuelArenaCenter);
                    hasInitializedFocus = true;
                    snapInitial = true;
                }
                else if (prevDuelPhase != Fbt.Core.DuelPhase.Inactive)
                {
                    if (own != null)
                    {
                        focusPosition = own.position;
                        snapInitial = true;
                    }
                    else if (MapWorld.Current != null)
                    {
                        MapWorld.Current.ShowZone(MapWorld.ArenaZone);
                        focusPosition = Vector3.zero;
                        snapInitial = true;
                    }
                }
            }
            bool curMansionEventActive = curWorld != null && curWorld.Rounds.Enabled && curWorld.Rounds.TohnoMansionEvent.Active;
            if (curMansionEventActive != lastMansionEventActive)
            {
                lastMansionEventActive = curMansionEventActive;
                if (!curMansionEventActive && own == null && MapWorld.Current != null
                    && string.Equals(MapWorld.Current.ShownZone, MapWorld.MansionZone, System.StringComparison.Ordinal))
                {
                    MapWorld.Current.ShowZone(MapWorld.ArenaZone);
                    focusPosition = Vector3.zero;
                    snapInitial = true;
                }
            }
            bool curIntruding = ownCoreUnit != null && Fbt.Core.DuelIntrusionModifier.Of(ownCoreUnit) != null;
            if (curIntruding != lastOwnIntruding)
            {
                lastOwnIntruding = curIntruding;
                if (curIntruding && own != null)
                {
                    focusPosition = own.position;
                    snapInitial = true;
                }
                else if (!curIntruding && focusTarget != null && curDuelPhase == Fbt.Core.DuelPhase.Fighting)
                {
                    focusPosition = focusTarget.position;
                    snapInitial = true;
                }
            }
            if (own != null && MapWorld.Current != null && MapWorld.Current.Nav.IsLoaded)
            {
                var ownSim = WorldScale.ToSim(own.position);
                byte curZone = MapWorld.Current.Nav.ZoneId(ownSim.X, ownSim.Y);
                int curSnowSlot = curZone == Fbt.Core.MapNavGrid.ZoneSnow
                    ? Fbt.Core.MapNavGrid.SnowArenaSlotOf(ownSim.X, ownSim.Y)
                    : -1;
                int curOwnId = ownCoreUnit?.Id ?? -1;
                if (curZone != Fbt.Core.MapNavGrid.ZoneOutside)
                {
                    bool zoneChanged = lastOwnZone != Fbt.Core.MapNavGrid.ZoneOutside && curZone != lastOwnZone;
                    bool snowSlotChanged = curZone == Fbt.Core.MapNavGrid.ZoneSnow
                        && lastOwnSnowSlot >= 0 && curSnowSlot >= 0 && curSnowSlot != lastOwnSnowSlot;
                    bool heroSwitched = lastOwnUnitId >= 0 && curOwnId >= 0 && curOwnId != lastOwnUnitId;
                    if (zoneChanged || snowSlotChanged || heroSwitched)
                    {
                        MapWorld.Current.ShowZone(MapWorld.ZoneNameForId(curZone), curSnowSlot > 0 ? curSnowSlot : 0);
                        focusPosition = focusTarget != null ? focusTarget.position : own.position;
                        snapInitial = true;
                    }
                    lastOwnZone = curZone;
                    lastOwnSnowSlot = curSnowSlot;
                    lastOwnUnitId = curOwnId;
                }
            }
            else if (own == null)
            {
                lastOwnZone = Fbt.Core.MapNavGrid.ZoneOutside;
                lastOwnSnowSlot = -1;
                lastOwnUnitId = -1;
                if (curWorld != null && MapWorld.Current != null
                    && string.Equals(MapWorld.Current.ShownZone, MapWorld.SnowZone, System.StringComparison.Ordinal)
                    && !Fbt.Core.LenSnowstorm.IsSnowSlotActive(curWorld, MapWorld.Current.ShownSnowSlot))
                {
                    MapWorld.Current.ShowZone(MapWorld.ArenaZone);
                    focusPosition = Vector3.zero;
                    snapInitial = true;
                }
            }

            float camDt = Time.unscaledDeltaTime;
            UpdateDisorientYaw(VfxPlayer.Paused ? 0f : camDt);
            Quaternion orbitYaw = Mathf.Abs(illusionOrbitYawDeg) > 0.001f
                ? Quaternion.AngleAxis(illusionOrbitYawDeg, Vector3.up)
                : Quaternion.identity;
            float anemiaVal = units != null ? Mathf.Clamp01(units.IllusionCameraFocus.AnemiaIntensity01) : 0f;
            float anemiaRollDeg = anemiaVal > 0.01f
                ? Mathf.Sin(Time.unscaledTime * 1.65f) * (2.35f * anemiaVal)
                : 0f;
            float madDerealVal = units != null && !units.IllusionCameraFocus.SnapAtmosphere
                ? Mathf.Clamp01(units.IllusionCameraFocus.WorldDerealization01)
                : 0f;
            float madTilt01 = anemiaVal <= 0.05f && madDerealVal > 0.56f
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((madDerealVal - 0.56f) / 0.44f))
                : 0f;
            float madRollDeg = madTilt01 > 0.001f
                ? Mathf.Sin(Time.unscaledTime * 0.38f) * (1.15f * madTilt01)
                : 0f;
            float totalRollDeg = disorientYaw + anemiaRollDeg + madRollDeg;
            Quaternion disorientRoll = Mathf.Abs(totalRollDeg) > 0.001f
                ? Quaternion.AngleAxis(totalRollDeg, Vector3.forward)
                : Quaternion.identity;
            Quaternion panRot = orbitYaw * baseRotation * disorientRoll;
            Vector3 panRight = FlattenPanAxis(panRot * Vector3.right, Vector3.right);
            Vector3 panForward = FlattenPanAxis(panRot * Vector3.up, Vector3.forward);

            bool mansionFlash = units != null && units.IllusionCameraFocus.MansionFlashbackActive;
            bool silhouettePull = !mansionFlash && units != null && units.IllusionCameraFocus.PullActive;
            if (mansionFlash)
            {
                if (!wasMansionFlashback)
                {
                    wasMansionFlashback = true;
                    snapInitial = true;
                }
                MapWorld.Current?.ShowZone(MapWorld.MansionZone);
                focusPosition = units.IllusionCameraFocus.MansionWorldPos;
                panDrag = false;
            }
            else if (wasMansionFlashback)
            {
                wasMansionFlashback = false;
                if (own != null)
                {
                    MapWorld.Current?.ShowZoneForWorld(own.position);
                    focusPosition = focusTarget != null ? focusTarget.position : own.position;
                    snapInitial = true;
                }
            }

            int triadTeam = triadActorUnit != null ? triadActorUnit.Team : -1;
            bool triadHandsGunDamaged = triadHandsScope && (triadTeam == 0 || triadTeam == 1)
                && curWorld.Rounds.Duel.HasTriadMalfunction(triadTeam, Fbt.Core.TriadMalfunction.HandsGunDamaged);
            bool hasHeadTriadCam = triadCameraFollower && (triadTeam == 0 || triadTeam == 1) && curWorld.Rounds.Duel.HasTriadCameraOf(triadTeam);
            bool headTriadCamLocked = hasHeadTriadCam && curWorld.Rounds.Duel.TriadCameraLockedOf(triadTeam);
            float effectiveDistancePercent = triadHandsScope
                ? triadScopeZoomPercent
                : (hasHeadTriadCam ? curWorld.Rounds.Duel.TriadCameraZoomOf(triadTeam) : DistancePercent);

            bool effectiveFollow = follow && !silhouettePull && !triadHandsScope;
            if (!mansionFlash)
            {
                if (triadHandsScope)
                {
                    panDrag = false;
                    effectiveFollow = false;
                    if (!wasTriadHandsScope)
                    {
                        wasTriadHandsScope = true;
                        triadScopeZoomPercent = DefaultTriadScopeZoom;
                        if ((triadTeam == 0 || triadTeam == 1) && curWorld.Rounds.Duel.HasTriadCursorOf(triadTeam))
                            focusPosition = WorldScale.ToWorld(curWorld.Rounds.Duel.TriadCursorOf(triadTeam));
                        else if (focusTarget != null)
                            focusPosition = focusTarget.position;
                        hasInitializedFocus = true;
                        snapInitial = true;
                    }
                    if (allowHandsScopeAim)
                    {
                        var delta = mouse.delta.ReadValue();
                        float dx = Mathf.Clamp(delta.x, -140f, 140f);
                        float dy = Mathf.Clamp(delta.y, -140f, 140f);
                        if (dx * dx + dy * dy > 0.0001f)
                        {
                            float fov = cam != null ? cam.fieldOfView : normalFov;
                            float distM = offset.magnitude * (triadScopeZoomPercent / 100f);
                            float metersPerPx = (2f * distM * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) / Mathf.Max(480f, Screen.height);
                            float scale = metersPerPx * TriadScopeMouseScale;
                            if (triadHandsGunDamaged)
                                scale *= 0.14f;
                            Vector3 step = (panRight * dx + panForward * dy) * scale;
                            if (triadHandsGunDamaged)
                            {
                                float maxStep = 3.2f * Mathf.Clamp(camDt, 0.004f, 0.05f);
                                float stepSq = step.sqrMagnitude;
                                if (stepSq > maxStep * maxStep)
                                    step *= maxStep / Mathf.Sqrt(stepSq);
                            }
                            focusPosition += step;
                        }
                    }
                }
                else if (triadCameraFollower)
                {
                    panDrag = false;
                    if (hasHeadTriadCam)
                    {
                        if (headTriadCamLocked && focusTarget != null)
                        {
                            focusPosition = focusTarget.position;
                            effectiveFollow = true;
                        }
                        else
                        {
                            focusPosition = WorldScale.ToWorld(curWorld.Rounds.Duel.TriadCameraOf(triadTeam));
                            effectiveFollow = false;
                        }
                        hasInitializedFocus = true;
                    }
                    else if (focusTarget != null)
                    {
                        focusPosition = focusTarget.position;
                        effectiveFollow = true;
                        hasInitializedFocus = true;
                    }
                }
                else
                {
                    if (!uiBlocking && !effectiveFollow && mouse != null && !IsMiddleMouseBound(settings))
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
                                focusPosition -= (panRight * delta.x + panForward * delta.y) * dragScale;
                            }
                        }
                    }
                    else
                    {
                        panDrag = false;
                    }

                    if (focusTarget != null && effectiveFollow)
                    {
                        focusPosition = units.RouteCamera ?? focusTarget.position;
                    }
                    else if (!uiBlocking && (own != null || hasWorld))
                    {
                        var pan = ReadPanInput(kb, mouse, settings, hud, allowArrowPan: !triadLegsKeyboardMove);
                        if (pan.sqrMagnitude > 0f)
                            focusPosition += (panRight * pan.x + panForward * pan.z) * (settings.FreeCameraSpeed * WorldScale.MetersPerUnit * camDt);
                    }
                }

                if (!triadCameraFollower && !triadHandsScope && silhouettePull && !VfxPlayer.Paused)
                {
                    Vector3 pullTarget = units.TryFindNearestVisibleHeroSilhouetteWorldPos(focusPosition, out var liveSil)
                        ? liveSil
                        : units.IllusionCameraFocus.PullTargetPos;
                    Vector3 toSil = pullTarget - focusPosition;
                    toSil.y = 0f;
                    float dist = toSil.magnitude;
                    if (dist > 0.35f)
                    {
                        float pullSpeed = Mathf.Lerp(4.2f, 8.2f, Mathf.Clamp01(units.IllusionCameraFocus.PullStrength01));
                        focusPosition += (toSil / dist) * Mathf.Min(dist, pullSpeed * camDt);
                    }
                    wasSilhouettePull = true;
                }
                else if (wasSilhouettePull)
                {
                    wasSilhouettePull = false;
                    if (!triadCameraFollower && !triadHandsScope && follow && focusTarget != null)
                        focusPosition = focusTarget.position;
                }
            }
            triadHeadFollowingDuelist = !triadCameraFollower && !triadHandsScope && !mansionFlash && effectiveFollow && !units.RouteCamera.HasValue && focusTarget != null;

            if (units.ActiveSideCamera.Active)
            {
                float sideDt = camDt;
                var sc = units.ActiveSideCamera;
                float alpha = 1f - Mathf.Exp(-Mathf.Max(1f, sc.SmoothRate) * sideDt);
                bool enteredSide = !wasVespaSide;
                bool snapNow = (enteredSide && sc.SnapOnEnter) || sc.SnapImmediate;
                if (enteredSide)
                {
                    basePosition = snapNow ? sc.Position : transform.position;
                    wasVespaSide = true;
                }
                else if (sc.SnapImmediate)
                {
                    basePosition = sc.Position;
                }
                else
                {
                    basePosition = Vector3.Lerp(basePosition, sc.Position, alpha);
                }
                Vector3 lookDir = sc.LookTarget - basePosition;
                Quaternion targetRot = lookDir.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                    : transform.rotation;
                if (Mathf.Abs(sc.DutchRollDegrees) > 0.001f)
                    targetRot *= Quaternion.AngleAxis(sc.DutchRollDegrees, Vector3.forward);
                transform.rotation = snapNow
                    ? targetRot
                    : Quaternion.Slerp(transform.rotation, targetRot, alpha);
                baseRotation = transform.rotation;
                if (cam != null)
                {
                    float desiredFov = sc.FieldOfView > 1f ? sc.FieldOfView : normalFov;
                    float fovAlpha = 1f - Mathf.Exp(-Mathf.Max(26f, sc.SmoothRate * 2.5f) * sideDt);
                    cam.fieldOfView = snapNow
                        ? desiredFov
                        : Mathf.Lerp(cam.fieldOfView, desiredFov, fovAlpha);
                    bool hasZoneBackdrop = !string.IsNullOrEmpty(sc.BackdropZone);
                    if (sc.BlackBackdrop || sc.FarClipPlane > 0.5f || sc.NearClipPlane > 0.001f || hasZoneBackdrop)
                    {
                        if (!sideBackdropActive)
                        {
                            normalClearFlags = cam.clearFlags;
                            normalBgColor = cam.backgroundColor;
                            sideBackdropActive = true;
                        }
                        if (sc.BlackBackdrop || hasZoneBackdrop)
                        {
                            cam.clearFlags = CameraClearFlags.SolidColor;
                            cam.backgroundColor = hasZoneBackdrop
                                ? new Color(0.012f, 0.018f, 0.044f, 1f)
                                : (sc.BackdropColor.a > 0.01f ? sc.BackdropColor : Color.black);
                            cam.useOcclusionCulling = hasZoneBackdrop ? false : normalOcclusionCulling;
                            SetSideBlackBackdrop(true, hideWorldBackdrop: !hasZoneBackdrop);
                            sideZoneBackdropActive = hasZoneBackdrop;
                        }
                        else
                        {
                            bool wasBlack = BlackBackdropActive;
                            SetSideBlackBackdrop(false);
                            sideZoneBackdropActive = false;
                            cam.clearFlags = normalClearFlags;
                            cam.backgroundColor = normalBgColor;
                            if (wasBlack)
                                MapSky.Current?.ReapplyBackdropToCamera();
                        }
                        cam.nearClipPlane = sc.NearClipPlane > 0.001f ? sc.NearClipPlane : normalNearClip;
                        cam.farClipPlane = sc.FarClipPlane > 0.5f ? sc.FarClipPlane : normalFarClip;
                    }
                    else if (sideBackdropActive)
                    {
                        sideZoneBackdropActive = false;
                        RestoreSideBackdrop();
                    }
                }
                sideExitRevealZoom = sc.ExitRevealZoom;
                sideExitRevealFov = sc.ExitRevealFov;
                sideSnapOnExit = sc.SnapOnExit;
                hasSmoothedFocus = false;

                float sideShakeDt = VfxPlayer.Paused ? 0f : Time.deltaTime * ViewClock.OwnTimeScale;
                if (shakeRemaining > 0f && sideShakeDt > 0f)
                {
                    shakeRemaining = Mathf.Max(0f, shakeRemaining - sideShakeDt);
                    shakeStepAccum += sideShakeDt;
                    if (shakeStepAccum >= ShakeSampleInterval)
                    {
                        shakeStepAccum %= ShakeSampleInterval;
                        shakeOffset = Random.insideUnitSphere * shakeAmplitude;
                    }
                }
                bool allowSideShake = settings.CameraShake && shakeRemaining > 0f;
                transform.position = allowSideShake ? basePosition + shakeOffset : basePosition;
                velocity = Vector3.zero;
                wasCinematic = false;
                if (own != null) focusPosition = own.position;
                if (MapWorld.Current != null)
                {
                    if (!string.IsNullOrEmpty(sc.BackdropZone))
                    {
                        MapWorld.Current.ShowZone(sc.BackdropZone);
                        MapWorld.Current.UpdateView(transform.position, sc.LookTarget, hasHero: false, sideDt);
                    }
                    else if (!BlackBackdropActive)
                    {
                        MapWorld.Current.UpdateView(transform.position, sc.LookTarget, own != null, sideDt);
                    }
                }
                return;
            }
            bool justExitedSideReveal = false;
            float exitRevealZoom = 0f;
            bool voidBlack = units != null && units.VoidBlackBackdropActive;
            if (voidBlack)
            {
                if (!wasVoidBlack && own != null)
                {
                    focusPosition = own.position;
                    snapInitial = true;
                }
                wasVoidBlack = true;
                wasVespaSide = false;
                sideSnapOnExit = false;
                if (cam != null)
                {
                    if (!sideBackdropActive)
                    {
                        normalClearFlags = cam.clearFlags;
                        normalBgColor = cam.backgroundColor;
                        sideBackdropActive = true;
                    }
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = Color.black;
                    SetSideBlackBackdrop(true, hideWorldBackdrop: !units.VoidMansionModeActive);
                }
            }
            else if (wasVespaSide || sideBackdropActive || BlackBackdropActive)
            {
                if (wasVoidBlack && own != null)
                {
                    focusPosition = own.position;
                    snapInitial = true;
                }
                wasVoidBlack = false;
                bool exitedSide = wasVespaSide;
                bool exitedZoneBackdrop = sideZoneBackdropActive;
                wasVespaSide = false;
                sideZoneBackdropActive = false;
                RestoreSideBackdrop();
                if (exitedZoneBackdrop && own != null)
                {
                    MapWorld.Current?.ShowZoneForWorld(own.position);
                    focusPosition = focusTarget != null ? focusTarget.position : own.position;
                    snapInitial = true;
                }
                if (exitedSide && sideSnapOnExit)
                {
                    baseRotation = normalRotation;
                    snapInitial = true;
                    if (cam != null) cam.fieldOfView = normalFov;
                    if (own != null) focusPosition = own.position;
                }
                else if (exitedSide && sideExitRevealZoom > 0.05f)
                {
                    justExitedSideReveal = true;
                    exitRevealZoom = sideExitRevealZoom;
                    var ne = normalRotation.eulerAngles;
                    baseRotation = Quaternion.Euler(Mathf.Max(22f, ne.x - 18f), ne.y, 0f);
                    if (cam != null && sideExitRevealFov > 1f)
                        cam.fieldOfView = sideExitRevealFov;
                }
                sideExitRevealZoom = 0f;
                sideExitRevealFov = 0f;
                sideSnapOnExit = false;
            }

            bool cinematic = combo?.Stage >= Fbt.Core.ThunderComboStage.Cinematic;
            if (cinematic && cam != null && Mathf.Abs(cam.fieldOfView - normalFov) > 0.05f)
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, normalFov, 1f - Mathf.Exp(-10f * camDt));
            if (cinematic)
            {
                if (!wasCinematic) { cinematicPosition = transform.position; cinematicRotation = transform.rotation; }
                float distance = Fbt.Core.ZenitsuCombo.CameraDistance * WorldScale.MetersPerUnit;
                Vector3 targetPos = Vector3.up * distance;
                if (curDuelPhase == Fbt.Core.DuelPhase.Fighting)
                {
                    var walk = MapWorld.DuelArenaOnlyWalkBounds;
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
                else if (MapWorld.Current != null && MapWorld.Current.Metadata != null)
                {
                    Rect walk = MapWorld.Current.Metadata.WalkBounds;
                    string zone = MapWorld.Current.ShownZone;
                    if (!string.IsNullOrEmpty(zone) && MapWorld.Current.Metadata.Zones != null)
                    {
                        foreach (var z in MapWorld.Current.Metadata.Zones)
                            if (z.Name == zone && z.WalkBounds.width > 0f) { walk = z.WalkBounds; break; }
                    }
                    if (zone == MapWorld.DuelZone)
                        walk = MapWorld.DuelArenaOnlyCamera ? MapWorld.DuelArenaOnlyWalkBounds : MapWorld.DuelZoneWalkBounds;
                    else if (zone == MapWorld.SnowZone)
                        walk = MapWorld.SnowZoneWalkBoundsOf(MapWorld.Current.ShownSnowSlot);
                    else if (zone == MapWorld.MansionZone)
                        walk = MapWorld.MansionZoneWalkBounds;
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
                baseRotation = Quaternion.Slerp(cinematicRotation, Quaternion.Euler(90f, 0f, 0f), progress);
                transform.SetPositionAndRotation(basePosition, baseRotation);
                velocity = Vector3.zero; wasCinematic = true;
                hasSmoothedFocus = false;
                return;
            }
            wasCinematic = false;
            float smooth = settings.CameraSmoothTime;
            float rotRate = smooth > 0.0001f ? 1f - Mathf.Exp(-camDt / Mathf.Max(smooth, 0.14f)) : 1f;

            var tilt = units != null ? units.GameplayCameraTilt : default;
            float tiltRate = tilt.Active
                ? Mathf.Max(1.5f, tilt.BlendRate > 0.01f ? tilt.BlendRate : 5.5f)
                : 6.5f;
            float tiltAlpha = 1f - Mathf.Exp(-tiltRate * camDt);
            if (tilt.Active)
            {
                cameraTiltWeight = Mathf.Lerp(cameraTiltWeight, 1f, tiltAlpha);
                float desiredPitch = Mathf.Clamp(tilt.PitchDegrees, 8f, 75f);
                float desiredDist = tilt.DistanceScale > 0.1f ? tilt.DistanceScale : 1f;
                float desiredFov = tilt.FieldOfView > 10f ? tilt.FieldOfView : normalFov;
                if (cameraTiltWeight < 0.05f)
                {
                    cameraTiltPitch = desiredPitch;
                    cameraTiltDistScale = desiredDist;
                    cameraTiltFov = desiredFov;
                    cameraTiltNorthOffset = tilt.FocusNorthOffsetMeters;
                }
                else
                {
                    cameraTiltPitch = Mathf.Lerp(cameraTiltPitch, desiredPitch, tiltAlpha);
                    cameraTiltDistScale = Mathf.Lerp(cameraTiltDistScale, desiredDist, tiltAlpha);
                    cameraTiltFov = Mathf.Lerp(cameraTiltFov, desiredFov, tiltAlpha);
                    cameraTiltNorthOffset = Mathf.Lerp(cameraTiltNorthOffset, tilt.FocusNorthOffsetMeters, tiltAlpha);
                }
                if (cam != null && tilt.FarClipPlane > normalFarClip)
                {
                    cam.farClipPlane = tilt.FarClipPlane;
                    cameraTiltFarApplied = true;
                }
            }
            else if (cameraTiltWeight > 0.0005f || cameraTiltFarApplied)
            {
                cameraTiltWeight = Mathf.Lerp(cameraTiltWeight, 0f, tiltAlpha);
                if (cameraTiltWeight < 0.002f)
                {
                    cameraTiltWeight = 0f;
                    if (cameraTiltFarApplied && cam != null)
                    {
                        cam.farClipPlane = normalFarClip;
                        cameraTiltFarApplied = false;
                    }
                }
            }

            Quaternion desiredBaseRot = normalRotation;
            if (cameraTiltWeight > 0.0005f)
            {
                Vector3 ne = normalRotation.eulerAngles;
                Quaternion tiltedRot = Quaternion.Euler(cameraTiltPitch, ne.y, 0f);
                desiredBaseRot = Quaternion.Slerp(normalRotation, tiltedRot, cameraTiltWeight);
            }
            baseRotation = smooth > 0.0001f
                ? Quaternion.Slerp(baseRotation, desiredBaseRot, Mathf.Max(rotRate, cameraTiltWeight > 0.0005f ? tiltAlpha : 0f))
                : desiredBaseRot;
            transform.rotation = orbitYaw * baseRotation * disorientRoll;
            float targetFov = cameraTiltWeight > 0.0005f
                ? Mathf.Lerp(normalFov, cameraTiltFov, cameraTiltWeight)
                : normalFov;
            if (units != null && !units.IllusionCameraFocus.SnapAtmosphere && units.IllusionCameraFocus.HeartbeatIntensity > 0.02f)
            {
                float hb = units.IllusionCameraFocus.HeartbeatIntensity;
                float beatRate = Mathf.Lerp(5.5f, 10.5f, hb);
                float thump = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * beatRate), 4f);
                targetFov = normalFov - 1.6f * hb * thump;
            }
            if (anemiaVal > 0.01f)
            {
                float swayFov = Mathf.Sin(Time.unscaledTime * 2.1f) * 1.85f + 0.9f;
                targetFov += swayFov * anemiaVal;
            }
            if (cam != null && Mathf.Abs(cam.fieldOfView - targetFov) > 0.02f)
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-8.5f * camDt));
            if (MapWorld.Current != null)
            {
                if (!mansionFlash && (follow || triadCameraFollower || triadHandsScope || snapInitial || justExitedSideReveal))
                {
                    string prevZone = MapWorld.Current.ShownZone;
                    int prevSnowSlot = MapWorld.Current.ShownSnowSlot;
                    MapWorld.Current.ShowZoneForWorld(focusPosition);
                    if (MapWorld.Current.ShownZone != prevZone || MapWorld.Current.ShownSnowSlot != prevSnowSlot)
                        snapInitial = true;
                }
                focusPosition = MapWorld.Current.ClampFocus(focusPosition);
            }
            else if (curDuelPhase != Fbt.Core.DuelPhase.Inactive)
            {
                var walk = MapWorld.DuelArenaOnlyCamera ? MapWorld.DuelArenaOnlyWalkBounds : MapWorld.DuelZoneWalkBounds;
                float s = WorldScale.MetersPerUnit;
                focusPosition.x = Mathf.Clamp(focusPosition.x, walk.xMin * s, walk.xMax * s);
                focusPosition.z = Mathf.Clamp(focusPosition.z, walk.yMin * s, walk.yMax * s);
            }
            else
            {
                float maxBounds = Fbt.Core.ZenitsuCombo.ArenaHalfSize * WorldScale.MetersPerUnit;
                focusPosition.x = Mathf.Clamp(focusPosition.x, -maxBounds, maxBounds);
                focusPosition.z = Mathf.Clamp(focusPosition.z, -maxBounds, maxBounds);
            }
            focusPosition.y = mansionFlash ? units.IllusionCameraFocus.MansionGroundY : WorldScale.GroundY(focusPosition.x, focusPosition.z);

            float targetFlightZoom = units.FlightZoomBoost;
            float zoomBreathRate = targetFlightZoom > flightZoom ? 4.5f : 3.0f;
            flightZoom = Mathf.Lerp(flightZoom, targetFlightZoom, 1f - Mathf.Exp(-zoomBreathRate * camDt));
            if (Mathf.Abs(flightZoom) < 0.0005f && targetFlightZoom == 0f) flightZoom = 0f;

            Vector3 targetLead = !mansionFlash && effectiveFollow && !units.RouteCamera.HasValue ? units.FlightLookAhead : Vector3.zero;
            flightLead = Vector3.Lerp(flightLead, targetLead, 1f - Mathf.Exp(-4.8f * camDt));
            if (flightLead.sqrMagnitude < 1e-5f && targetLead == Vector3.zero) flightLead = Vector3.zero;

            Vector3 renderFocus = !mansionFlash && MapWorld.Current != null ? MapWorld.Current.SoftenFocus(focusPosition) : focusPosition;
            if (triadHandsGunDamaged && !VfxPlayer.Paused)
            {
                float tt = Time.unscaledTime;
                float zoomScale = Mathf.Clamp(triadScopeZoomPercent / 72f, 0.65f, 1.45f);
                float jx = (Mathf.Sin(tt * 17.3f) * 0.24f
                    + Mathf.Sin(tt * 29.7f + 1.4f) * 0.14f
                    + Mathf.Sin(tt * 5.2f + 0.7f) * 0.48f) * zoomScale;
                float jz = (Mathf.Cos(tt * 19.1f + 0.6f) * 0.24f
                    + Mathf.Cos(tt * 33.4f + 2.3f) * 0.14f
                    + Mathf.Cos(tt * 4.6f + 1.9f) * 0.48f) * zoomScale;
                renderFocus += panRight * jx + panForward * jz;
            }
            renderFocus += flightLead;
            if (cameraTiltWeight > 0.0005f)
                renderFocus += Vector3.forward * (cameraTiltNorthOffset * cameraTiltWeight);
            float targetZoom = effectiveDistancePercent / 100f + flightZoom;
            if (!mansionFlash && units != null && units.IllusionCameraFocus.Active)
            {
                var icf = units.IllusionCameraFocus;
                float w = Mathf.Clamp01(icf.Weight);
                renderFocus = Vector3.Lerp(renderFocus, icf.Position, w * 0.68f);
                targetZoom *= Mathf.Lerp(1f, icf.ZoomScale, w);
            }
            renderFocus.y = mansionFlash ? focusPosition.y : WorldScale.GroundY(renderFocus.x, renderFocus.z);
            float focusSmooth = triadHandsScope ? 0f : (hasHeadTriadCam && !headTriadCamLocked ? Mathf.Max(smooth, 0.045f) : smooth);
            float zoomSmoothBase = triadHandsScope ? 0.06f : (hasHeadTriadCam ? Mathf.Max(smooth, 0.08f) : smooth);
            if (justExitedSideReveal)
            {
                smoothedFocus = renderFocus;
                velocity = Vector3.zero;
                smoothedZoom = targetZoom * exitRevealZoom;
                zoomVelocity = 0f;
                hasSmoothedFocus = true;
            }
            else if (snapInitial || !hasSmoothedFocus || units.RouteCamera.HasValue || focusSmooth <= 0.0001f || panDrag)
            {
                smoothedFocus = renderFocus;
                velocity = Vector3.zero;
                if (snapInitial || !hasSmoothedFocus || zoomSmoothBase <= 0.0001f)
                {
                    smoothedZoom = targetZoom;
                    zoomVelocity = 0f;
                }
                else
                {
                    smoothedZoom = Mathf.SmoothDamp(smoothedZoom, targetZoom, ref zoomVelocity, zoomSmoothBase, Mathf.Infinity, camDt);
                }
                hasSmoothedFocus = true;
            }
            else
            {
                smoothedFocus = Vector3.SmoothDamp(smoothedFocus, renderFocus, ref velocity, focusSmooth, Mathf.Infinity, camDt);
                float zoomSmooth = Mathf.Abs(smoothedZoom - targetZoom) > 0.15f ? Mathf.Max(zoomSmoothBase, 0.22f) : zoomSmoothBase;
                smoothedZoom = Mathf.SmoothDamp(smoothedZoom, targetZoom, ref zoomVelocity, zoomSmooth, Mathf.Infinity, camDt);
            }
            Vector3 activeOffset = offset;
            if (cameraTiltWeight > 0.0005f)
            {
                float pitchRad = cameraTiltPitch * Mathf.Deg2Rad;
                float distM = offset.magnitude * cameraTiltDistScale;
                Vector3 tiltedOffset = new Vector3(0f, Mathf.Sin(pitchRad) * distM, -Mathf.Cos(pitchRad) * distM);
                activeOffset = Vector3.Lerp(offset, tiltedOffset, cameraTiltWeight);
            }
            basePosition = smoothedFocus + (orbitYaw * activeOffset) * smoothedZoom;
            float shakeDt = VfxPlayer.Paused ? 0f : Time.deltaTime * ViewClock.OwnTimeScale;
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
            if (MapWorld.Current != null && (!BlackBackdropActive || (units != null && units.VoidMansionModeActive)))
                MapWorld.Current.UpdateView(transform.position, focusTarget != null && effectiveFollow && !mansionFlash ? focusTarget.position : renderFocus, own != null, camDt);
        }

        void UpdateDisorientYaw(float dt)
        {
            if (seenDisorientResetGen != disorientResetGen)
            {
                seenDisorientResetGen = disorientResetGen;
                seenDisorientHitSeq = 0;
                disorientYaw = 0f;
                disorientTargetYaw = 0f;
                disorientWasUnwinding = false;
                disorientUnwindStartYaw = 0f;
                illusionOrbitYawDeg = 0f;
            }

            float targetIllusionOrbit = units != null ? units.IllusionCameraFocus.CameraOrbitYawDegrees : 0f;
            if (Mathf.Abs(targetIllusionOrbit - illusionOrbitYawDeg) > 90f && dt > 0f && Mathf.Abs(illusionOrbitYawDeg) < 1f)
                Shake(0.55f, 0.14f);
            if (dt > 0f)
            {
                illusionOrbitYawDeg = Mathf.Lerp(illusionOrbitYawDeg, targetIllusionOrbit, 1f - Mathf.Exp(-7.5f * dt));
                if (Mathf.Abs(targetIllusionOrbit) < 0.01f && Mathf.Abs(illusionOrbitYawDeg) < 0.1f)
                    illusionOrbitYawDeg = 0f;
            }

            var dc = units != null ? units.DisorientCamera : default;
            if (dc.Active)
            {
                if (dc.HitSeq == 0 || dc.HitSeq < seenDisorientHitSeq)
                    seenDisorientHitSeq = 0;
                if (dc.HitSeq > seenDisorientHitSeq)
                {
                    int prevSeq = seenDisorientHitSeq;
                    seenDisorientHitSeq = dc.HitSeq;
                    disorientWasUnwinding = false;
                    float rawNext = (prevSeq > 0 && dc.HitSeq == prevSeq + 1 ? disorientTargetYaw : disorientYaw) + dc.LastStepDegrees;
                    disorientTargetYaw = rawNext + Mathf.DeltaAngle(rawNext, dc.YawDegrees);
                }

                float unwindWindow = Mathf.Min(DisorientUnwindWindow, dc.TotalDuration * 0.45f);
                if (unwindWindow > 0.01f && dc.Remaining <= unwindWindow)
                {
                    if (!disorientWasUnwinding)
                    {
                        disorientWasUnwinding = true;
                        disorientUnwindStartYaw = Mathf.DeltaAngle(0f, disorientYaw);
                    }
                    float t = 1f - Mathf.Clamp01(dc.Remaining / unwindWindow);
                    disorientYaw = Mathf.Lerp(disorientUnwindStartYaw, 0f, Mathf.SmoothStep(0f, 1f, t));
                }
                else
                {
                    disorientWasUnwinding = false;
                    if (dt > 0f)
                        disorientYaw = Mathf.Lerp(disorientYaw, disorientTargetYaw, 1f - Mathf.Exp(-DisorientSnapRate * dt));
                }
                return;
            }

            seenDisorientHitSeq = 0;
            disorientWasUnwinding = false;
            if (Mathf.Abs(disorientYaw) > 0.001f && dt > 0f)
            {
                disorientYaw = Mathf.DeltaAngle(0f, disorientYaw);
                disorientYaw = Mathf.Lerp(disorientYaw, 0f, 1f - Mathf.Exp(-DisorientFallbackUnwindRate * dt));
                if (Mathf.Abs(disorientYaw) < 0.05f) disorientYaw = 0f;
            }
            disorientTargetYaw = disorientYaw;
        }

        static Vector3 FlattenPanAxis(Vector3 axis, Vector3 fallback)
        {
            axis.y = 0f;
            return axis.sqrMagnitude > 1e-6f ? axis.normalized : fallback;
        }

        static Vector3 ReadPanInput(Keyboard kb, Mouse mouse, GameSettings settings, GameHud hud, bool allowArrowPan = true)
        {
            Vector3 pan = Vector3.zero;
            if (kb != null && allowArrowPan)
            {
                if (kb.leftArrowKey.isPressed) pan.x -= 1f;
                if (kb.rightArrowKey.isPressed) pan.x += 1f;
                if (kb.upArrowKey.isPressed) pan.z += 1f;
                if (kb.downArrowKey.isPressed) pan.z -= 1f;
            }

            if (settings.EdgePan && Application.isFocused && mouse != null && (hud == null || !hud.IsPointerCaptured))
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
