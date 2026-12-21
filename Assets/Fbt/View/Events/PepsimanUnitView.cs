using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for <see cref="Loadouts.Pepsiman"/> race runners:
    /// loads pepsiman.fbx (stand/run clips), scales sprint speed to live runner speed,
    /// plays 3D spatial looping theme (Pepsiman Theme for allied, Second Warning for enemy),
    /// and displays a blue/red speed status ring under the runner's feet.
    /// </summary>
    internal sealed class PepsimanUnitView : UnitViews.IUnitLoadoutView
    {
        const string ModelResourcePath = "Events/Pepsiman/pepsiman";
        const string PepsiCanResourcePath = "Events/Pepsiman/PepsiCan/pepsi_can";
        const string AlliedMusicPath = "Audio/Events/Pepsiman/Music/pepsiman_theme_shimoji";
        const string EnemyMusicPath = "Audio/Events/Pepsiman/Music/pepsiman_second_warning";
        const string GroundLogoPath = "Hud/pepsiman_ground_logo";
        const string SfxVendingDrop = "Audio/Events/Pepsiman/Sfx/pepsiman_can_pickup";
        const string SfxCanOpen = "Audio/Events/Pepsiman/Sfx/pepsiman_can_open";
        const string SfxDrinkGulp = "Audio/Items/teteriv_beer";
        const string SfxVictoryShout = "Audio/Events/Pepsiman/Sfx/pepsiman_shout_stinger";

        static GameObject cachedPrefab;
        static GameObject cachedCanPrefab;
        static AudioClip cachedAlliedMusic;
        static AudioClip cachedEnemyMusic;
        static Texture2D cachedGroundLogo;
        static Texture2D cachedTeamRingTex;

        AudioSource musicSource;
        bool musicIsAllied;
        bool musicConfigured;
        bool isPaused;

        GameObject headBeacon;
        Material headBeaconMat;
        bool scaledUp;

        // End-of-round victory drink celebration state
        bool celebrating;
        float celebrationElapsed;
        byte celebrationSfxStage;
        Transform rightHandBone;
        Transform rightIndexBone;
        Transform rightMiddle1Bone;
        Transform rightMiddle2Bone;
        Transform rightPinkyBone;
        GameObject drinkCanRoot;
        bool drinkCanTossed;
        bool drinkCanBounced;
        Vector3 tossOrigin;
        Vector3 tossVelocity;
        Quaternion tossStartRot;
        float tossElapsed;
        float victoryCamSideSign = 1f;

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit)
        {
            if (cachedPrefab == null)
                cachedPrefab = Resources.Load<GameObject>(ModelResourcePath);
            return cachedPrefab;
        }

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive) { }

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim) =>
            anim != null && anim.GetClip("stand") != null ? "stand" : null;

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            var mod = PepsimanRunnerModifier.Of(unit);
            float live = mod != null ? mod.LiveSpeed : PepsimanRaceState.BaseSpeed;
            speedMult = Mathf.Clamp(live / PepsimanRaceState.BaseSpeed, 0.45f, 3.2f);
            return anim != null && anim.GetClip("run") != null ? "run" : null;
        }

        public bool StepHeroView(UnitViews owner, UnitViews.Entry e, int entryIndex, Simulation drawnWorld,
            Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            if (unit == null || !unit.IsAlive)
            {
                StopMusic();
                StopCelebration();
                if (headBeacon != null) headBeacon.SetActive(false);
                return false;
            }

            if (!scaledUp && e?.Transform != null)
            {
                for (int i = 0; i < e.Transform.childCount; i++)
                {
                    var ch = e.Transform.GetChild(i);
                    if (ch.name != "PepsimanSpatialMusic" && ch.name != "PepsimanHeadBeacon" && ch.name != "PepsimanDrinkCan")
                        ch.localScale *= 1.18f;
                }
                scaledUp = true;
            }

            var race = drawnWorld.Rounds.PepsimanRace;
            bool isWinnerCelebrating = race.IsVictoryCelebration && race.VictoryTeam == unit.Team;

            // Determine ally vs enemy relative to local player (spectators treat Team 0 as allied theme).
            int localTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            bool isAllied = unit.Team == localTeam;

            EnsureMusicSource(e, isAllied);
            if (musicSource != null)
            {
                bool shouldPlay = !isPaused && unit.IsAlive && race.IsActive;
                if (shouldPlay && !musicSource.isPlaying && musicSource.clip != null)
                    musicSource.Play();
                else if (!shouldPlay && musicSource.isPlaying)
                    musicSource.Pause();

                float duck = race.IsVictoryCelebration ? 0.16f : 1f;
                float vol = GameSettings.Current.SfxVolume * 0.72f * duck;
                if (Mathf.Abs(musicSource.volume - vol) > 0.01f)
                    musicSource.volume = vol;
            }

            UpdateGroundLogoDecal(owner, e, drawnWorld, unit, hidden);
            if (isWinnerCelebrating)
            {
                StepVictoryDrink(owner, e, drawnWorld, unit);
                return true;
            }
            if (celebrating)
                StopCelebration();
            return false;
        }

        void EnsureMusicSource(UnitViews.Entry e, bool isAllied)
        {
            if (e?.Transform == null) return;
            if (musicSource == null)
            {
                var host = new GameObject("PepsimanSpatialMusic");
                host.transform.SetParent(e.Transform, false);
                host.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                // Local 3D spatial sound around Pepsiman (audible nearby, not map-wide).
                musicSource = UnitViews.AddAudioSource(host, spatial: true, minDist: 10f, maxDist: 45f, priority: 48);
                musicSource.loop = true;
                musicConfigured = false;
            }

            if (!musicConfigured || musicIsAllied != isAllied)
            {
                musicIsAllied = isAllied;
                musicConfigured = true;
                if (isAllied)
                {
                    if (cachedAlliedMusic == null) cachedAlliedMusic = Resources.Load<AudioClip>(AlliedMusicPath);
                    musicSource.clip = cachedAlliedMusic;
                }
                else
                {
                    if (cachedEnemyMusic == null) cachedEnemyMusic = Resources.Load<AudioClip>(EnemyMusicPath);
                    musicSource.clip = cachedEnemyMusic;
                }
                musicSource.Stop();
            }
        }

        static Texture2D GetTeamRingTexture()
        {
            if (cachedTeamRingTex != null) return cachedTeamRingTex;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PepsimanGroundRingTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var cols = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Crisp neon rim around the Pepsi globe (r in 0.74..0.98)
                    float dist = Mathf.Abs(r - 0.87f);
                    float a = Mathf.Clamp01(1f - dist / 0.11f);
                    a = a * a;
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    cols[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            cachedTeamRingTex = tex;
            return tex;
        }

        void UpdateGroundLogoDecal(UnitViews owner, UnitViews.Entry e, Simulation world, Unit unit, bool hidden)
        {
            var race = world.Rounds.PepsimanRace;
            float pepsi = race.PepsiRemainingOf(unit.Team);
            float cola = race.ColaRemainingOf(unit.Team);
            bool showBoost = pepsi > 0.01f;
            bool showSlow = cola > 0.01f;
            if (hidden || e?.Transform == null)
            {
                if (headBeacon != null) headBeacon.SetActive(false);
                return;
            }

            if (cachedGroundLogo == null)
            {
                cachedGroundLogo = Resources.Load<Texture2D>(GroundLogoPath);
                if (cachedGroundLogo != null)
                {
                    cachedGroundLogo.wrapMode = TextureWrapMode.Clamp;
                    cachedGroundLogo.filterMode = FilterMode.Bilinear;
                }
            }

            if (headBeacon == null)
            {
                headBeacon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                headBeacon.name = "PepsimanHeadBeacon";
                Object.Destroy(headBeacon.GetComponent<Collider>());
                headBeacon.transform.SetParent(e.Transform, false);
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                headBeaconMat = new Material(shader);
                var r = headBeacon.GetComponent<Renderer>();
                r.sharedMaterial = headBeaconMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Color baseTeam = unit.Team == 0 ? new Color(0.18f, 0.70f, 1f, 0.90f) : new Color(0.98f, 0.24f, 0.28f, 0.90f);
            Color col = race.WipeFastForwardActive ? new Color(1f, 0.82f, 0.24f, 0.96f)
                : showBoost && !showSlow ? new Color(0.24f, 0.92f, 1f, 0.96f)
                : showSlow && !showBoost ? new Color(1f, 0.20f, 0.22f, 0.96f)
                : baseTeam;

            float pulse = 1f + (showBoost || showSlow || race.WipeFastForwardActive ? 0.10f : 0.04f) * Mathf.Sin(Time.time * 7.5f);
            Vector3 center = e.Transform.position;
            float yawDeg = e.Transform.eulerAngles.y;

            // Depth-projected Pepsi globe decal under Pepsiman's feet (conforms cleanly to slopes, curbs & stairs!).
            if (owner != null && cachedGroundLogo != null)
            {
                Color logoTint = showSlow && !showBoost
                    ? new Color(1f, 0.72f, 0.72f, 0.86f)
                    : new Color(1f, 1f, 1f, 0.88f);
                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = 2.35f * pulse,
                    Height = 3.2f,
                    YawDeg = yawDeg,
                    Texture = cachedGroundLogo,
                    Tint = logoTint,
                    Additive = false,
                });

                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = 2.90f * pulse,
                    Height = 3.2f,
                    YawDeg = 0f,
                    Texture = GetTeamRingTexture(),
                    Tint = new Color(col.r, col.g, col.b, showBoost || showSlow || race.WipeFastForwardActive ? 0.95f : 0.78f),
                    Additive = true,
                });
            }

            headBeacon.SetActive(true);
            float bob = 2.75f + 0.18f * Mathf.Sin(Time.time * 5.5f);
            headBeacon.transform.localPosition = new Vector3(0f, bob, 0f);
            headBeacon.transform.localRotation = Quaternion.Euler(45f, (Time.time * 130f) % 360f, 45f);
            headBeacon.transform.localScale = Vector3.one * (showBoost || race.WipeFastForwardActive ? 0.42f : 0.34f);
            if (headBeaconMat != null) headBeaconMat.color = col;
        }

        void StepVictoryDrink(UnitViews owner, UnitViews.Entry e, Simulation world, Unit unit)
        {
            if (e?.Transform == null) return;
            var race = world.Rounds.PepsimanRace;
            Vector3 runnerPos = e.Transform.position;
            Vector3 machinePos = WorldScale.ToWorld(unit.Team == 0 ? race.Target0Pos : race.Target1Pos);

            if (!celebrating)
            {
                celebrating = true;
                celebrationElapsed = Mathf.Max(0f, PepsimanRaceState.VictoryDuration - race.VictoryRemaining);
                celebrationSfxStage = 0;
                drinkCanTossed = false;
                drinkCanBounced = false;
                tossElapsed = 0f;
                rightHandBone = FindBone(e.Transform, "hand.r") ?? FindBone(e.Transform, "hand_r");
                rightIndexBone = FindBone(e.Transform, "index1.r") ?? FindBone(e.Transform, "index1_r");
                rightMiddle1Bone = FindBone(e.Transform, "middle1.r") ?? FindBone(e.Transform, "middle1_r");
                rightMiddle2Bone = FindBone(e.Transform, "middle2.r") ?? FindBone(e.Transform, "middle2_r");
                rightPinkyBone = FindBone(e.Transform, "pinky1.r") ?? FindBone(e.Transform, "pinky1_r");

                // Choose whichever lateral side around Pepsiman & the vending machine has more open clearance for the camera.
                Vector3 toMach = machinePos - runnerPos;
                toMach.y = 0f;
                Vector3 fwd = toMach.sqrMagnitude > 1e-4f ? toMach.normalized : e.Transform.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float clearR = UnitViews.MeasureSideCameraNavClearance(world.Nav, unit.Position, (right * 0.85f + fwd * 0.52f).normalized, 4.2f);
                float clearL = UnitViews.MeasureSideCameraNavClearance(world.Nav, unit.Position, (-right * 0.85f + fwd * 0.52f).normalized, 4.2f);
                victoryCamSideSign = clearR >= clearL ? 1f : -1f;

                // Play the authored drink animation clip from frame 0 and hold the victory pose at the end
                if (e.Animation != null && e.Animation.GetClip("drink") != null)
                {
                    var st = e.Animation["drink"];
                    if (st != null) st.wrapMode = WrapMode.ClampForever;
                    UnitViews.PlayFromStart(e, "drink", 1f, 1f);
                }
            }
            else if (!isPaused)
            {
                celebrationElapsed += Time.deltaTime;
            }

            // Drive a close-up cinematic 3/4 camera orbiting gently around Pepsiman & his target vending machine!
            if (owner != null)
            {
                Vector3 toMach = machinePos - runnerPos;
                toMach.y = 0f;
                Vector3 fwd = toMach.sqrMagnitude > 1e-4f ? toMach.normalized : e.Transform.forward;
                Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized * victoryCamSideSign;

                float phaseT = Mathf.Clamp01(celebrationElapsed / PepsimanRaceState.VictoryDuration);
                // Smoothly orbit from side-3/4 (showing vending machine + grab) to closer heroic front-3/4 (drink + toss!).
                float orbitDeg = Mathf.Lerp(-12f, 24f, Mathf.SmoothStep(0f, 1f, phaseT)) * victoryCamSideSign;
                Vector3 camDir = Quaternion.AngleAxis(orbitDeg, Vector3.up) * (side * 0.82f + fwd * 0.57f).normalized;
                float camDist = celebrationElapsed < 1.3f ? 3.55f
                    : celebrationElapsed < 2.65f ? Mathf.Lerp(3.55f, 2.85f, Mathf.Clamp01((celebrationElapsed - 1.3f) / 0.8f))
                    : Mathf.Lerp(2.85f, 3.65f, Mathf.Clamp01((celebrationElapsed - 2.65f) / 0.7f));
                float maxClear = UnitViews.MeasureSideCameraNavClearance(world.Nav, unit.Position, camDir, camDist);
                float safeDist = Mathf.Max(2.15f, maxClear - 0.35f);

                Vector3 pivot = Vector3.Lerp(runnerPos, machinePos, celebrationElapsed < 1.1f ? 0.28f : 0.10f);
                Vector3 camPos = pivot + camDir * safeDist + Vector3.up * Mathf.Lerp(1.85f, 1.55f, phaseT);
                Vector3 lookTarget = pivot + Vector3.up * Mathf.Lerp(1.18f, 1.32f, phaseT);

                owner.QueueSideComboCamera(new UnitViews.SideComboCamera
                {
                    Active = true,
                    Position = camPos,
                    LookTarget = lookTarget,
                    SmoothRate = 7.5f,
                    SnapOnEnter = true,
                    FieldOfView = 42f,
                    HideHud = true,
                });
            }

            // Spawn the 3D Pepsi can wrapped in a centered world-space root (immune to armature 0.01 scale quirks).
            if (drinkCanRoot == null && celebrationElapsed >= 0.14f)
            {
                drinkCanRoot = new GameObject("PepsimanDrinkCanRoot");
                if (cachedCanPrefab == null) cachedCanPrefab = Resources.Load<GameObject>(PepsiCanResourcePath);
                var canModel = cachedCanPrefab != null
                    ? Object.Instantiate(cachedCanPrefab, drinkCanRoot.transform)
                    : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                if (cachedCanPrefab == null) canModel.transform.SetParent(drinkCanRoot.transform, false);
                canModel.name = "PepsimanDrinkCan";
                // Center the 0.359 m tall can around drinkCanRoot's origin at a natural hand-held size (~0.22 m).
                const float canScale = 0.62f;
                canModel.transform.localScale = Vector3.one * canScale;
                canModel.transform.localPosition = new Vector3(0f, -0.18f * canScale, 0f);
                canModel.transform.localRotation = Quaternion.identity;
            }

            if (drinkCanRoot != null)
            {
                ResolveHandGripPose(e.Transform, out Vector3 gripPos, out Quaternion gripRot);
                if (celebrationElapsed < 0.50f)
                {
                    // Slide/pop out of the target vending machine dispenser straight into Pepsiman's reaching hand!
                    float t = Mathf.Clamp01((celebrationElapsed - 0.14f) / 0.36f);
                    Vector3 slotPos = machinePos + Vector3.up * 0.65f;
                    Vector3 pos = Vector3.Lerp(slotPos, gripPos, t);
                    pos.y += Mathf.Sin(t * Mathf.PI) * 0.25f;
                    drinkCanRoot.transform.position = pos;
                    drinkCanRoot.transform.rotation = Quaternion.Slerp(
                        Quaternion.Euler(t * 220f, e.Transform.eulerAngles.y, 0f), gripRot, t * t);
                }
                else if (celebrationElapsed < 2.71f)
                {
                    drinkCanRoot.transform.position = gripPos;
                    drinkCanRoot.transform.rotation = gripRot;
                }
                else
                {
                    // Frame 125 (2.71 s): fingers open and Pepsiman tosses the empty can aside with spin & ground bounce!
                    if (!drinkCanTossed)
                    {
                        drinkCanTossed = true;
                        tossOrigin = gripPos;
                        tossStartRot = gripRot;
                        tossVelocity = e.Transform.right * 2.1f + e.Transform.forward * 1.1f + Vector3.up * 2.7f;
                        tossElapsed = 0f;
                    }
                    else if (!isPaused)
                    {
                        tossElapsed += Time.deltaTime;
                    }
                    Vector3 p = tossOrigin + tossVelocity * tossElapsed + Vector3.down * (4.9f * tossElapsed * tossElapsed);
                    float floorY = runnerPos.y + 0.08f;
                    if (p.y <= floorY)
                    {
                        if (!drinkCanBounced)
                        {
                            drinkCanBounced = true;
                            tossOrigin = new Vector3(p.x, floorY, p.z);
                            tossVelocity = new Vector3(tossVelocity.x * 0.45f, 1.35f, tossVelocity.z * 0.45f);
                            tossElapsed = 0f;
                            p = tossOrigin;
                            PepsimanRaceOverlayView.Play2D(SfxVendingDrop, 0.72f);
                        }
                        else
                        {
                            p.y = floorY;
                        }
                    }
                    drinkCanRoot.transform.position = p;
                    float spin = drinkCanBounced ? 420f : 720f;
                    drinkCanRoot.transform.rotation = tossStartRot * Quaternion.Euler(tossElapsed * spin, tossElapsed * 360f, tossElapsed * 240f);
                }
            }

            // Timed satisfying SFX & splash rings synced with the animation beats!
            if (celebrationSfxStage < 1 && celebrationElapsed >= 0.22f)
            {
                celebrationSfxStage = 1;
                PepsimanRaceOverlayView.Play2D(SfxVendingDrop, 0.95f);
            }
            if (celebrationSfxStage < 2 && celebrationElapsed >= 0.92f)
            {
                celebrationSfxStage = 2;
                PepsimanRaceOverlayView.Play2D(SfxCanOpen, 1.0f);
                PepsimanRaceOverlayView.SpawnTransientRing(runnerPos + Vector3.up * 1.2f, 1.4f, 0.35f, new Color(0.28f, 0.88f, 1f, 0.95f));
            }
            if (celebrationSfxStage < 3 && celebrationElapsed >= 1.22f)
            {
                celebrationSfxStage = 3;
                PepsimanRaceOverlayView.Play2D(SfxDrinkGulp, 1.0f);
            }
            if (celebrationSfxStage < 4 && celebrationElapsed >= 2.70f)
            {
                celebrationSfxStage = 4;
                PepsimanRaceOverlayView.Play2D(SfxVictoryShout, 0.95f);
                Color winCol = unit.Team == 0 ? new Color(0.20f, 0.78f, 1f, 1f) : new Color(1f, 0.28f, 0.30f, 1f);
                PepsimanRaceOverlayView.SpawnTransientRing(runnerPos, 3.8f, 0.65f, winCol);
                PepsimanRaceOverlayView.SpawnTransientRing(runnerPos, 2.5f, 0.45f, Color.white);
            }
        }

        void ResolveHandGripPose(Transform unitRoot, out Vector3 gripPos, out Quaternion gripRot)
        {
            if (rightIndexBone != null && rightPinkyBone != null && rightMiddle1Bone != null && rightMiddle2Bone != null)
            {
                // Cylinder up-axis runs from pinky knuckle toward index/thumb side (exact in any coordinate space!)
                Vector3 canUp = (rightIndexBone.position - rightPinkyBone.position).normalized;
                Vector3 alongFingers = (rightMiddle2Bone.position - rightMiddle1Bone.position).normalized;
                // In Unity's left-handed coords, Cross(canUp, alongFingers) points out of back of right hand -> negate for palm interior.
                Vector3 intoPalm = -Vector3.Cross(canUp, alongFingers);
                if (intoPalm.sqrMagnitude < 1e-4f) intoPalm = unitRoot.forward;
                else intoPalm.Normalize();

                gripPos = rightMiddle1Bone.position + alongFingers * 0.022f + intoPalm * 0.048f;
                gripRot = Quaternion.LookRotation(intoPalm, canUp);
                return;
            }
            if (rightHandBone != null)
            {
                gripPos = rightHandBone.position + unitRoot.forward * 0.06f;
                gripRot = rightHandBone.rotation;
                return;
            }
            gripPos = unitRoot.position + unitRoot.forward * 0.45f + Vector3.up * 1.45f;
            gripRot = unitRoot.rotation;
        }

        static Transform FindBone(Transform root, string exactName)
        {
            if (root == null) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindBone(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        void StopCelebration()
        {
            celebrating = false;
            celebrationElapsed = 0f;
            celebrationSfxStage = 0;
            drinkCanTossed = false;
            drinkCanBounced = false;
            tossElapsed = 0f;
            if (drinkCanRoot != null) { Object.Destroy(drinkCanRoot); drinkCanRoot = null; }
        }

        void StopMusic()
        {
            if (musicSource != null && musicSource.isPlaying)
                musicSource.Stop();
        }

        public void OnPauseChanged(UnitViews owner, UnitViews.Entry e, bool paused)
        {
            isPaused = paused;
            if (musicSource == null) return;
            if (paused && musicSource.isPlaying) musicSource.Pause();
            else if (!paused && musicSource.clip != null) musicSource.UnPause();
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            StopMusic();
            StopCelebration();
            if (musicSource != null) { Object.Destroy(musicSource.gameObject); musicSource = null; }
            if (headBeacon != null) { Object.Destroy(headBeacon); headBeacon = null; }
            if (headBeaconMat != null) { Object.Destroy(headBeaconMat); headBeaconMat = null; }
        }
    }
}
