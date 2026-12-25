using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for the neutral <see cref="Loadouts.Pepsiman"/> containment-breach anomaly:
    /// - During the 30 s pre-breach countdown: projects a large Pepsi emblem on the ground at the zone center,
    ///   hides Pepsiman underground, and plays Pepsiman Theme spatially across the arena.
    /// - At 30 s breach: Pepsiman bursts upward out of the ground logo, switches music permanently to Second Warning
    ///   (never toggling back), and sprints after heroes with stand/run/drink animations.
    /// </summary>
    internal sealed class PepsimanUnitView : UnitViews.IUnitLoadoutView
    {
        const string ModelResourcePath = "Events/Pepsiman/pepsiman";
        const string PepsiCanResourcePath = "Events/Pepsiman/PepsiCan/pepsi_can";
        const string PreBreachMusicPath = "Audio/Events/Pepsiman/Music/pepsiman_theme_shimoji";
        const string ActiveMusicPath = "Audio/Events/Pepsiman/Music/pepsiman_second_warning";
        const string GroundLogoPath = "Hud/pepsiman_ground_logo";
        const string SfxCanOpen = "Audio/Events/Pepsiman/Sfx/pepsiman_can_open";
        const string SfxDrinkGulp = "Audio/Items/teteriv_beer";

        const float TargetModelScale = 1.25f;
        const float EmergeDuration = 0.78f;

        static GameObject cachedPrefab;
        static GameObject cachedCanPrefab;
        static AudioClip cachedPreBreachMusic;
        static AudioClip cachedActiveMusic;
        static Texture2D cachedGroundLogo;
        static Texture2D cachedTeamRingTex;

        AudioSource musicSource;
        bool musicIsBreached;
        bool musicConfigured;
        bool isPaused;

        GameObject headBeacon;
        Material headBeaconMat;

        readonly List<Transform> modelChildren = new List<Transform>(4);
        readonly List<Vector3> baseChildScales = new List<Vector3>(4);
        readonly List<Vector3> baseChildPositions = new List<Vector3>(4);
        bool modelChildrenCaptured;

        bool wasBreached;
        float emergeElapsed = EmergeDuration;

        // Mid-fight Pepsi drink state
        bool drinking;
        float drinkElapsed;
        byte drinkSfxStage;
        Transform rightHandBone;
        Transform rightIndexBone;
        Transform rightMiddle1Bone;
        Transform rightMiddle2Bone;
        Transform rightPinkyBone;
        GameObject drinkCanRoot;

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
            speedMult = Mathf.Clamp(live / PepsimanRaceState.BaseSpeed, 0.70f, 2.20f);
            return anim != null && anim.GetClip("run") != null ? "run" : null;
        }

        public bool StepHeroView(UnitViews owner, UnitViews.Entry e, int entryIndex, Simulation drawnWorld,
            Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            if (unit == null || !unit.IsAlive)
            {
                StopMusic();
                StopDrinking();
                if (headBeacon != null) headBeacon.SetActive(false);
                wasBreached = false;
                emergeElapsed = EmergeDuration;
                return false;
            }

            CaptureModelChildren(e);

            var race = drawnWorld.Rounds.PepsimanRace;
            var mod = PepsimanRunnerModifier.Of(unit);
            bool breached = race.HasBreached;
            bool isDrinking = breached && ((mod != null && mod.IsDrinking) || race.IsDrinking);

            // Detect breach transition to trigger the ground-emerge animation from the center Pepsi logo!
            if (breached && !wasBreached)
            {
                wasBreached = true;
                // Only play the rising emerge animation if we were watching pre-breach (or right at breach start).
                emergeElapsed = race.ElapsedEventSeconds < 1.2f ? 0f : EmergeDuration;
            }
            else if (!breached)
            {
                wasBreached = false;
                emergeElapsed = 0f;
            }

            // Music: Pepsiman Theme for the first 30 s pre-breach, then Second Warning permanently after activation.
            EnsureMusicSource(e, breached);
            if (musicSource != null)
            {
                bool shouldPlay = !isPaused && unit.IsAlive && race.IsActive;
                if (shouldPlay && !musicSource.isPlaying && musicSource.clip != null)
                    musicSource.Play();
                else if (!shouldPlay && musicSource.isPlaying)
                    musicSource.Pause();

                float duck = isDrinking ? 0.35f : 1f;
                float vol = GameSettings.Current.SfxVolume * (breached ? 0.75f : 0.62f) * duck;
                if (Mathf.Abs(musicSource.volume - vol) > 0.01f)
                    musicSource.volume = vol;
            }

            UpdateModelEmergePose(breached);
            UpdateGroundLogoDecal(owner, e, drawnWorld, unit, mod, breached, isDrinking, hidden);

            if (!breached)
            {
                if (drinking) StopDrinking();
                return false;
            }

            if (isDrinking)
            {
                StepMidFightDrink(e, race);
                return true;
            }
            if (drinking)
                StopDrinking();
            return false;
        }

        void CaptureModelChildren(UnitViews.Entry e)
        {
            if (modelChildrenCaptured || e?.Transform == null) return;
            modelChildren.Clear();
            baseChildScales.Clear();
            baseChildPositions.Clear();
            for (int i = 0; i < e.Transform.childCount; i++)
            {
                var ch = e.Transform.GetChild(i);
                if (ch.name == "PepsimanSpatialMusic" || ch.name == "PepsimanHeadBeacon" || ch.name == "PepsimanDrinkCan")
                    continue;
                modelChildren.Add(ch);
                baseChildScales.Add(ch.localScale);
                baseChildPositions.Add(ch.localPosition);
            }
            modelChildrenCaptured = modelChildren.Count > 0;
        }

        void UpdateModelEmergePose(bool breached)
        {
            if (!modelChildrenCaptured) return;
            if (!breached)
            {
                // Underground beneath the center Pepsi logo until the 30 s breach fires.
                for (int i = 0; i < modelChildren.Count; i++)
                {
                    if (modelChildren[i] == null) continue;
                    modelChildren[i].localPosition = baseChildPositions[i] + new Vector3(0f, -3.0f, 0f);
                    modelChildren[i].localScale = Vector3.zero;
                }
                return;
            }

            if (emergeElapsed < EmergeDuration && !isPaused)
                emergeElapsed = Mathf.Min(EmergeDuration, emergeElapsed + Time.deltaTime);

            float t = Mathf.Clamp01(emergeElapsed / EmergeDuration);
            float rise = EaseOutBack(t);
            float yOffset = Mathf.Lerp(-2.4f, 0f, rise);
            float scaleMult = TargetModelScale * Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, t));

            for (int i = 0; i < modelChildren.Count; i++)
            {
                if (modelChildren[i] == null) continue;
                modelChildren[i].localPosition = baseChildPositions[i] + new Vector3(0f, yOffset, 0f);
                modelChildren[i].localScale = baseChildScales[i] * scaleMult;
            }
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float inv = t - 1f;
            return 1f + c3 * inv * inv * inv + c1 * inv * inv;
        }

        void EnsureMusicSource(UnitViews.Entry e, bool breached)
        {
            if (e?.Transform == null) return;
            if (musicSource == null)
            {
                var host = new GameObject("PepsimanSpatialMusic");
                host.transform.SetParent(e.Transform, false);
                host.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                musicSource = UnitViews.AddAudioSource(host, spatial: true, minDist: 16f, maxDist: 62f, priority: 48);
                musicSource.loop = true;
                musicConfigured = false;
            }

            if (!musicConfigured || musicIsBreached != breached)
            {
                musicIsBreached = breached;
                musicConfigured = true;
                if (!breached)
                {
                    if (cachedPreBreachMusic == null) cachedPreBreachMusic = Resources.Load<AudioClip>(PreBreachMusicPath);
                    musicSource.clip = cachedPreBreachMusic;
                }
                else
                {
                    if (cachedActiveMusic == null) cachedActiveMusic = Resources.Load<AudioClip>(ActiveMusicPath);
                    musicSource.clip = cachedActiveMusic;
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

        void UpdateGroundLogoDecal(UnitViews owner, UnitViews.Entry e, Simulation world, Unit unit,
            PepsimanRunnerModifier mod, bool breached, bool isDrinking, bool hidden)
        {
            if (e?.Transform == null)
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

            var race = world.Rounds.PepsimanRace;

            // Pre-breach (0..30 s): giant pulsing Pepsi emblem right on the ground at the center of the zone,
            // telegraphing where Pepsiman is about to burst out!
            if (!breached)
            {
                if (headBeacon != null) headBeacon.SetActive(false);
                if (owner == null || cachedGroundLogo == null) return;

                float frac = 1f - Mathf.Clamp01(race.StartDelayRemaining / PepsimanRaceState.StartDelay);
                bool urgent = race.StartDelayRemaining <= 6f;
                float pulseFreq = urgent ? 12f : 4.5f;
                float pulseAmp = urgent ? 0.10f : 0.04f;
                float pulse = 1f + pulseAmp * Mathf.Sin(Time.time * pulseFreq);
                Vector3 portalCenter = WorldScale.ToWorld(race.ArenaCenter);

                Color ringCol = Color.Lerp(new Color(0.18f, 0.72f, 1f, 0.92f), new Color(1f, 0.22f, 0.24f, 0.98f), frac);
                float outerDia = Mathf.Lerp(5.4f, 4.9f, frac) * pulse;
                float innerTimerDia = Mathf.Lerp(5.2f, 1.4f, frac);

                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = portalCenter,
                    Diameter = 4.4f * pulse,
                    Height = 3.6f,
                    YawDeg = (Time.time * (urgent ? 55f : 18f)) % 360f,
                    Texture = cachedGroundLogo,
                    Tint = new Color(1f, 1f, 1f, 0.94f),
                    Additive = false,
                });

                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = portalCenter,
                    Diameter = outerDia,
                    Height = 3.6f,
                    YawDeg = 0f,
                    Texture = GetTeamRingTexture(),
                    Tint = ringCol,
                    Additive = true,
                });

                // Shrinking countdown ring converging onto the Pepsi logo as breach approaches!
                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = portalCenter,
                    Diameter = innerTimerDia,
                    Height = 3.6f,
                    YawDeg = 0f,
                    Texture = GetTeamRingTexture(),
                    Tint = new Color(1f, 0.88f, 0.35f, 0.78f),
                    Additive = true,
                });
                return;
            }

            if (hidden)
            {
                if (headBeacon != null) headBeacon.SetActive(false);
                return;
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

            bool enraged = mod != null && mod.IsEnraged;
            Color col = isDrinking ? new Color(0.28f, 0.92f, 1f, 0.96f)
                : enraged ? new Color(1f, 0.14f, 0.18f, 0.98f)
                : new Color(1f, 0.45f, 0.16f, 0.92f);

            float actPulseFreq = enraged ? 13f : 7f;
            float actPulseAmp = enraged ? 0.14f : 0.06f;
            float actPulse = 1f + actPulseAmp * Mathf.Sin(Time.time * actPulseFreq);
            Vector3 center = e.Transform.position;
            float yawDeg = e.Transform.eulerAngles.y;

            if (owner != null && cachedGroundLogo != null)
            {
                Color logoTint = enraged
                    ? new Color(1f, 0.62f, 0.62f, 0.92f)
                    : new Color(1f, 1f, 1f, 0.88f);
                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = 2.45f * actPulse,
                    Height = 3.2f,
                    YawDeg = yawDeg,
                    Texture = cachedGroundLogo,
                    Tint = logoTint,
                    Additive = false,
                });

                owner.QueueGroundDecal(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = (enraged ? 3.25f : 2.95f) * actPulse,
                    Height = 3.2f,
                    YawDeg = 0f,
                    Texture = GetTeamRingTexture(),
                    Tint = new Color(col.r, col.g, col.b, enraged ? 0.98f : 0.84f),
                    Additive = true,
                });
            }

            headBeacon.SetActive(true);
            float bob = 2.95f + 0.18f * Mathf.Sin(Time.time * (enraged ? 9.5f : 5.5f));
            headBeacon.transform.localPosition = new Vector3(0f, bob, 0f);
            headBeacon.transform.localRotation = Quaternion.Euler(45f, (Time.time * (enraged ? 240f : 130f)) % 360f, 45f);
            headBeacon.transform.localScale = Vector3.one * (enraged ? 0.46f : 0.34f);
            if (headBeaconMat != null) headBeaconMat.color = col;
        }

        void StepMidFightDrink(UnitViews.Entry e, PepsimanRaceState race)
        {
            if (e?.Transform == null) return;
            if (!drinking)
            {
                drinking = true;
                drinkElapsed = Mathf.Max(0f, PepsimanRaceState.PepsiDrinkDuration - race.DrinkRemaining);
                drinkSfxStage = 0;
                rightHandBone = FindBone(e.Transform, "hand.r") ?? FindBone(e.Transform, "hand_r");
                rightIndexBone = FindBone(e.Transform, "index1.r") ?? FindBone(e.Transform, "index1_r");
                rightMiddle1Bone = FindBone(e.Transform, "middle1.r") ?? FindBone(e.Transform, "middle1_r");
                rightMiddle2Bone = FindBone(e.Transform, "middle2.r") ?? FindBone(e.Transform, "middle2_r");
                rightPinkyBone = FindBone(e.Transform, "pinky1.r") ?? FindBone(e.Transform, "pinky1_r");

                if (e.Animation != null && e.Animation.GetClip("drink") != null)
                {
                    var st = e.Animation["drink"];
                    if (st != null) st.wrapMode = WrapMode.ClampForever;
                    UnitViews.PlayFromStart(e, "drink", 1.85f, 1f);
                }
            }
            else if (!isPaused)
            {
                drinkElapsed += Time.deltaTime;
            }

            if (drinkCanRoot == null)
            {
                drinkCanRoot = new GameObject("PepsimanDrinkCanRoot");
                if (cachedCanPrefab == null) cachedCanPrefab = Resources.Load<GameObject>(PepsiCanResourcePath);
                var canModel = cachedCanPrefab != null
                    ? Object.Instantiate(cachedCanPrefab, drinkCanRoot.transform)
                    : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                if (cachedCanPrefab == null) canModel.transform.SetParent(drinkCanRoot.transform, false);
                canModel.name = "PepsimanDrinkCan";
                const float canScale = 0.68f;
                canModel.transform.localScale = Vector3.one * canScale;
                canModel.transform.localPosition = new Vector3(0f, -0.18f * canScale, 0f);
                canModel.transform.localRotation = Quaternion.identity;
            }

            if (drinkCanRoot != null)
            {
                ResolveHandGripPose(e.Transform, out Vector3 gripPos, out Quaternion gripRot);
                drinkCanRoot.transform.position = gripPos;
                drinkCanRoot.transform.rotation = gripRot;
            }

            if (drinkSfxStage < 1 && drinkElapsed >= 0.35f)
            {
                drinkSfxStage = 1;
                PepsimanRaceOverlayView.Play3D(SfxCanOpen, e.Transform.position, 0.95f);
            }
            if (drinkSfxStage < 2 && drinkElapsed >= 0.68f)
            {
                drinkSfxStage = 2;
                PepsimanRaceOverlayView.Play3D(SfxDrinkGulp, e.Transform.position, 0.95f);
            }
        }

        void ResolveHandGripPose(Transform unitRoot, out Vector3 gripPos, out Quaternion gripRot)
        {
            if (rightIndexBone != null && rightPinkyBone != null && rightMiddle1Bone != null && rightMiddle2Bone != null)
            {
                Vector3 canUp = (rightIndexBone.position - rightPinkyBone.position).normalized;
                Vector3 alongFingers = (rightMiddle2Bone.position - rightMiddle1Bone.position).normalized;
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

        void StopDrinking()
        {
            drinking = false;
            drinkElapsed = 0f;
            drinkSfxStage = 0;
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
            StopDrinking();
            if (musicSource != null) { Object.Destroy(musicSource.gameObject); musicSource = null; }
            if (headBeacon != null) { Object.Destroy(headBeacon); headBeacon = null; }
            if (headBeaconMat != null) { Object.Destroy(headBeaconMat); headBeaconMat = null; }
            modelChildren.Clear();
            baseChildScales.Clear();
            baseChildPositions.Clear();
            modelChildrenCaptured = false;
            wasBreached = false;
        }
    }
}
