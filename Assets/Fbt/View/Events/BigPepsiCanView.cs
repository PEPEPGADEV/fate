using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for <see cref="Loadouts.BigPepsiCanVehicle"/>:
    /// scales the Pepsi Can into a giant horizontal steamroller barrel (or agile 0.5x mini barrel via W/E)
    /// rolling cleanly on top of the ground, drives fizzy spray, dual barrel tracks, drift sparks,
    /// urgent detonation steam, ground blast decal, continuous PS1-style rolling aluminum can audio,
    /// and 3D spatial Pepsiman chase music.
    /// </summary>
    internal sealed class BigPepsiCanView : UnitViews.IUnitLoadoutView
    {
        const string CanResourcePath = "Events/Pepsiman/PepsiCan/pepsi_can";
        const string ChaseMusicPath = "Audio/Events/Pepsiman/Music/pepsiman_ps1_chase";
        const string RollLoopSfxPath = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_roll_loop";

        // Raw pepsi_can mesh: radius 0.10 m, height 0.36 m (bottom at y=0, top at y=0.36).
        // Giant (1.0x): scale 9.0 -> height 1.80 m, width 3.24 m. Small (0.5x via W): scale 4.5 -> height 0.90 m, width 1.62 m.
        const float GiantScale = 9.0f;
        const float RawCylinderRadius = 0.10f;
        const float RawHalfCanHeight = 0.18f;
        const float GroundClearanceMeters = 0.03f;

        static GameObject cachedPrefab;
        static AudioClip cachedChaseMusic;
        static AudioClip cachedRollLoop;
        static Texture2D sharedSoftDiscTex;

        Transform rollPivot;
        Transform modelChild;
        Transform fxRoot;
        TrailRenderer leftTrail;
        TrailRenderer rightTrail;
        ParticleSystem sprayPs;
        ParticleSystem driftPs;
        ParticleSystem steamPs;
        Material trailMat;
        Material sprayMat;
        Material sparkMat;
        AudioSource chaseAudio;
        AudioSource rollAudio;
        float visualScaleFactor = 1f;
        float rollAngleDeg;
        float lastRolledDistance = -1f;
        bool isPaused;
        bool wasHidden;

        internal static GameObject LoadPrefab()
        {
            if (cachedPrefab == null)
                cachedPrefab = Resources.Load<GameObject>(CanResourcePath);
            return cachedPrefab;
        }

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit) => LoadPrefab();

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive) { }

        public bool SnapsTurn(Unit unit) => true;

        public bool StepHeroView(UnitViews owner, UnitViews.Entry e, int entryIndex, Simulation drawnWorld,
            Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            if (unit == null || !unit.IsAlive || e?.Transform == null)
            {
                SetEffectsVisible(false);
                StopAudio();
                return false;
            }

            var vm = BigPepsiCanVehicleModifier.Of(unit);
            if (vm == null)
            {
                SetEffectsVisible(false);
                StopAudio();
                return false;
            }

            EnsureRollPivot(e);
            EnsureEffects(e);
            EnsureAudio(e);

            // Smoothly animate shrink (0.5x) <-> grow (1.0x) transitions.
            float targetFactor = vm.ScaleFactor;
            if (!isPaused)
                visualScaleFactor = Mathf.MoveTowards(visualScaleFactor, targetFactor, 3.8f * Time.deltaTime);
            float curScale = GiantScale * visualScaleFactor;
            float curRadius = RawCylinderRadius * curScale;
            float curHalfHeight = RawHalfCanHeight * curScale;

            float speedFrac = Mathf.Clamp01(
                (vm.CurrentSpeed - BigPepsiCanVehicleModifier.MinSpeed)
                / Mathf.Max(1f, BigPepsiCanVehicleModifier.MaxSpeed - BigPepsiCanVehicleModifier.MinSpeed));
            bool moving = vm.SteeringActive && vm.CurrentSpeed > 40f;
            float absTurn = Mathf.Abs(vm.TurnSharpness);

            // Integrate incremental roll angle using live radius so shrinking/growing never causes a sudden angle snap!
            if (lastRolledDistance < 0f || vm.RolledDistance < lastRolledDistance)
                lastRolledDistance = vm.RolledDistance;
            float deltaDistMeters = Mathf.Max(0f, (vm.RolledDistance - lastRolledDistance) * WorldScale.MetersPerUnit);
            lastRolledDistance = vm.RolledDistance;
            rollAngleDeg = (rollAngleDeg + (deltaDistMeters / Mathf.Max(0.08f, curRadius)) * Mathf.Rad2Deg) % 360f;

            if (rollPivot != null && modelChild != null)
            {
                modelChild.localScale = Vector3.one * curScale;
                modelChild.localPosition = new Vector3(0f, -curHalfHeight, 0f);

                float driftYaw = -vm.TurnSharpness * 18f;
                float rumbleY = moving && !isPaused
                    ? Mathf.Abs(Mathf.Sin(vm.RolledDistance * WorldScale.MetersPerUnit * 4.5f)) * (0.025f + 0.03f * speedFrac) * visualScaleFactor
                    : 0f;

                rollPivot.localPosition = new Vector3(0f, curRadius + GroundClearanceMeters + rumbleY, 0f);
                // Lay upright +Y cylinder onto horizontal -X axis, roll forward around +X, then apply drift yaw around +Y.
                rollPivot.localRotation =
                    Quaternion.AngleAxis(driftYaw, Vector3.up)
                    * Quaternion.AngleAxis(rollAngleDeg, Vector3.right)
                    * Quaternion.AngleAxis(90f, Vector3.forward);
            }

            UpdateEffects(owner, e, vm, hidden, moving, speedFrac, absTurn, visualScaleFactor);
            UpdateAudio(hidden, moving, speedFrac, vm.Remaining, visualScaleFactor);
            return false;
        }

        void EnsureRollPivot(UnitViews.Entry e)
        {
            if (rollPivot != null || e?.Transform == null || e.Renderers == null || e.Renderers.Length == 0)
                return;

            // Strictly find a direct child model node inside e.Transform; NEVER ascend past e.Transform!
            Transform modelTf = null;
            Transform ringTf = e.Ring != null ? e.Ring.transform : null;
            for (int i = 0; i < e.Renderers.Length; i++)
            {
                var r = e.Renderers[i];
                if (r == null) continue;
                var t = r.transform;
                if (t == e.Transform || !t.IsChildOf(e.Transform)) continue;
                while (t.parent != null && t.parent != e.Transform)
                    t = t.parent;
                if (t.parent == e.Transform && t != ringTf)
                {
                    modelTf = t;
                    break;
                }
            }
            if (modelTf == null) return;

            var pivotGo = new GameObject("BigCanRollPivot");
            pivotGo.transform.SetParent(e.Transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, RawCylinderRadius * GiantScale + GroundClearanceMeters, 0f);
            rollPivot = pivotGo.transform;

            modelTf.SetParent(rollPivot, false);
            modelTf.localScale = Vector3.one * GiantScale;
            modelTf.localPosition = new Vector3(0f, -RawHalfCanHeight * GiantScale, 0f);
            modelTf.localRotation = Quaternion.identity;
            modelChild = modelTf;
        }

        void EnsureEffects(UnitViews.Entry e)
        {
            if (fxRoot != null || e?.Transform == null) return;

            var tex = GetSoftDiscTexture();
            var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            trailMat = CreateParticleMaterial(particleShader, tex, additive: false, new Color(0.24f, 0.72f, 1f, 0.42f));
            sprayMat = CreateParticleMaterial(particleShader, tex, additive: false, new Color(0.76f, 0.94f, 1f, 0.72f));
            sparkMat = CreateParticleMaterial(particleShader, tex, additive: true, new Color(0.45f, 0.88f, 1f, 0.95f));

            var rootGo = new GameObject("BigCanFxRoot");
            rootGo.transform.SetParent(e.Transform, false);
            fxRoot = rootGo.transform;

            leftTrail = CreateBarrelTrail("BigCanTrailL", fxRoot, new Vector3(-1.22f, 0.06f, -0.15f), trailMat);
            rightTrail = CreateBarrelTrail("BigCanTrailR", fxRoot, new Vector3(1.22f, 0.06f, -0.15f), trailMat);
            sprayPs = CreateSprayParticles(fxRoot, sprayMat);
            driftPs = CreateDriftParticles(fxRoot, sparkMat);
            steamPs = CreateSteamParticles(fxRoot, sparkMat);
        }

        void UpdateEffects(UnitViews owner, UnitViews.Entry e, BigPepsiCanVehicleModifier vm,
            bool hidden, bool moving, float speedFrac, float absTurn, float scaleFrac)
        {
            if (hidden)
            {
                if (!wasHidden)
                {
                    wasHidden = true;
                    SetEffectsVisible(false);
                }
                return;
            }
            if (wasHidden)
            {
                wasHidden = false;
                if (leftTrail != null) leftTrail.Clear();
                if (rightTrail != null) rightTrail.Clear();
            }
            if (fxRoot != null && !fxRoot.gameObject.activeSelf)
                fxRoot.gameObject.SetActive(true);

            bool drifting = moving && absTurn > 0.20f;
            bool urgent = vm.Remaining <= 3.5f;

            // Ground-conforming 500 u explosion danger ring via UnitViews ground decals.
            float blink = urgent ? (0.5f + 0.5f * Mathf.Sin(Time.time * 16f)) : 0.7f;
            Color baseCol = urgent
                ? new Color(1f, 0.24f, 0.14f, 0.24f + 0.22f * blink)
                : new Color(0.16f, 0.68f, 1f, 0.16f + 0.08f * speedFrac);
            Color glowCol = urgent
                ? new Color(1f, 0.42f * blink + 0.2f, 0.18f, 0.92f)
                : new Color(0.32f, 0.84f, 1f, 0.58f + 0.24f * speedFrac);
            owner.PushAoeZoneDecal(
                e.Transform.position,
                BigPepsiCanVehicleModifier.ExplodeRadius,
                baseCol,
                glowCol,
                yawDeg: Time.time * (urgent ? 42f : 14f),
                dashed: !urgent);

            // Dual barrel trails adapted to live scale
            if (leftTrail != null && rightTrail != null)
            {
                float edgeX = 1.22f * scaleFrac;
                leftTrail.transform.localPosition = new Vector3(-edgeX, 0.06f, -0.15f * scaleFrac);
                rightTrail.transform.localPosition = new Vector3(edgeX, 0.06f, -0.15f * scaleFrac);
                leftTrail.emitting = moving && !isPaused;
                rightTrail.emitting = moving && !isPaused;
                float w = (Mathf.Lerp(0.46f, 0.78f, speedFrac) + (drifting ? 0.18f : 0f)) * scaleFrac;
                leftTrail.startWidth = w;
                rightTrail.startWidth = w;
                if (trailMat != null)
                {
                    Color tc = drifting
                        ? new Color(0.68f, 0.94f, 1f, 0.62f)
                        : Color.Lerp(new Color(0.12f, 0.52f, 0.92f, 0.32f), new Color(0.36f, 0.82f, 1f, 0.54f), speedFrac);
                    SetMaterialColor(trailMat, tc);
                }
            }

            // Rolling soda spray & foam
            if (sprayPs != null)
            {
                sprayPs.transform.localPosition = new Vector3(0f, 0.22f * scaleFrac, -0.72f * scaleFrac);
                var shape = sprayPs.shape;
                shape.scale = new Vector3(2.85f * scaleFrac, 0.25f * scaleFrac, 0.28f * scaleFrac);
                var em = sprayPs.emission;
                em.rateOverTime = moving && !isPaused ? Mathf.Lerp(16f, 68f, speedFrac) * (0.6f + 0.4f * scaleFrac) : 0f;
                var main = sprayPs.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(
                    Mathf.Lerp(1.2f, 3.4f, speedFrac),
                    Mathf.Lerp(2.4f, 6.0f, speedFrac));
            }

            // Drift foam/sparks on outer edge of turn
            if (driftPs != null)
            {
                float sideX = (vm.TurnSharpness >= 0f ? 1.45f : -1.45f) * scaleFrac;
                driftPs.transform.localPosition = new Vector3(sideX, 0.35f * scaleFrac, -0.25f * scaleFrac);
                var em = driftPs.emission;
                em.rateOverTime = drifting && !isPaused ? Mathf.Lerp(22f, 75f, absTurn) : 0f;
            }

            // Detonation warning steam
            if (steamPs != null)
            {
                steamPs.transform.localPosition = new Vector3(0f, 1.45f * scaleFrac, 0f);
                var em = steamPs.emission;
                em.rateOverTime = urgent && !isPaused ? Mathf.Lerp(28f, 65f, 1f - Mathf.Clamp01(vm.Remaining / 3.5f)) : 0f;
            }
        }

        void EnsureAudio(UnitViews.Entry e)
        {
            if (e?.Transform == null) return;
            if (chaseAudio == null)
            {
                var host = new GameObject("BigCanChaseAudio");
                host.transform.SetParent(e.Transform, false);
                host.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                chaseAudio = UnitViews.AddAudioSource(host, spatial: true, minDist: 12f, maxDist: 52f, priority: 44);
                chaseAudio.loop = true;
                if (cachedChaseMusic == null)
                    cachedChaseMusic = Resources.Load<AudioClip>(ChaseMusicPath);
                chaseAudio.clip = cachedChaseMusic;
            }
            if (rollAudio == null)
            {
                var rollHost = new GameObject("BigCanRollAudio");
                rollHost.transform.SetParent(e.Transform, false);
                rollHost.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                rollAudio = UnitViews.AddAudioSource(rollHost, spatial: true, minDist: 10f, maxDist: 44f, priority: 40);
                rollAudio.loop = true;
                if (cachedRollLoop == null)
                    cachedRollLoop = Resources.Load<AudioClip>(RollLoopSfxPath);
                rollAudio.clip = cachedRollLoop;
            }
        }

        void UpdateAudio(bool hidden, bool moving, float speedFrac, float remaining, float scaleFrac)
        {
            float sfxVol = GameSettings.Current.SfxVolume;
            float urgentBoost = remaining <= 3.5f ? 0.08f : 0f;

            if (chaseAudio != null && chaseAudio.clip != null)
            {
                bool shouldPlay = !isPaused && !hidden;
                if (shouldPlay && !chaseAudio.isPlaying) chaseAudio.Play();
                else if (!shouldPlay && chaseAudio.isPlaying) chaseAudio.Pause();

                float targetVol = sfxVol * (moving ? 0.48f : 0.34f);
                if (Mathf.Abs(chaseAudio.volume - targetVol) > 0.01f)
                    chaseAudio.volume = targetVol;
                chaseAudio.pitch = Mathf.Lerp(0.95f, 1.12f, speedFrac) + urgentBoost;
            }

            if (rollAudio != null && rollAudio.clip != null)
            {
                bool shouldRoll = !isPaused && !hidden && moving;
                if (shouldRoll && !rollAudio.isPlaying) rollAudio.Play();
                else if (!shouldRoll && rollAudio.isPlaying) rollAudio.Pause();

                float targetRollVol = shouldRoll ? sfxVol * Mathf.Lerp(0.55f, 0.92f, speedFrac) : 0f;
                if (Mathf.Abs(rollAudio.volume - targetRollVol) > 0.01f)
                    rollAudio.volume = targetRollVol;

                // Deep heavy barrel rumble when big (scaleFrac ~ 1.0), lighter zippy tin can roll when shrunk (scaleFrac ~ 0.5).
                float sizePitch = Mathf.Lerp(1.38f, 0.88f, Mathf.Clamp01((scaleFrac - 0.5f) * 2f));
                rollAudio.pitch = sizePitch * Mathf.Lerp(0.88f, 1.28f, speedFrac);
            }
        }

        void SetEffectsVisible(bool visible)
        {
            if (fxRoot != null) fxRoot.gameObject.SetActive(visible);
            if (!visible)
            {
                if (leftTrail != null) { leftTrail.emitting = false; leftTrail.Clear(); }
                if (rightTrail != null) { rightTrail.emitting = false; rightTrail.Clear(); }
                if (sprayPs != null) sprayPs.Clear();
                if (driftPs != null) driftPs.Clear();
                if (steamPs != null) steamPs.Clear();
            }
        }

        void StopAudio()
        {
            if (chaseAudio != null && chaseAudio.isPlaying) chaseAudio.Stop();
            if (rollAudio != null && rollAudio.isPlaying) rollAudio.Stop();
        }

        public void OnPauseChanged(UnitViews owner, UnitViews.Entry e, bool paused)
        {
            isPaused = paused;
            if (chaseAudio != null)
            {
                if (paused && chaseAudio.isPlaying) chaseAudio.Pause();
                else if (!paused && chaseAudio.clip != null && !wasHidden) chaseAudio.UnPause();
            }
            if (rollAudio != null)
            {
                if (paused && rollAudio.isPlaying) rollAudio.Pause();
                else if (!paused && rollAudio.clip != null && !wasHidden) rollAudio.UnPause();
            }
            PausePs(sprayPs, paused);
            PausePs(driftPs, paused);
            PausePs(steamPs, paused);
        }

        static void PausePs(ParticleSystem ps, bool paused)
        {
            if (ps == null) return;
            if (paused) ps.Pause(true);
            else ps.Play(true);
        }

        static TrailRenderer CreateBarrelTrail(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.58f;
            tr.minVertexDistance = 0.22f;
            tr.startWidth = 0.55f;
            tr.endWidth = 0.08f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.alignment = LineAlignment.TransformZ;
            tr.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            tr.sharedMaterial = mat;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.55f, 0.90f, 1f), 0f), new GradientColorKey(new Color(0.10f, 0.45f, 0.92f), 1f) },
                new[] { new GradientAlphaKey(0.62f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
            tr.emitting = false;
            return tr;
        }

        static ParticleSystem CreateSprayParticles(Transform parent, Material mat)
        {
            var go = new GameObject("BigCanSprayPs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.22f, -0.72f);
            go.transform.localRotation = Quaternion.Euler(-24f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.68f);
            main.gravityModifier = 0.65f;
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.28f, 0.78f, 1f, 0.85f),
                new Color(0.92f, 0.98f, 1f, 0.90f));

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.85f, 0.25f, 0.28f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.35f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.45f, 0.85f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem CreateDriftParticles(Transform parent, Material mat)
        {
            var go = new GameObject("BigCanDriftPs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(1.45f, 0.35f, -0.25f);
            go.transform.localRotation = Quaternion.Euler(-38f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.46f);
            main.gravityModifier = 0.9f;
            main.maxParticles = 100;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.90f, 1f, 1f),
                new Color(1f, 0.42f, 0.46f, 0.95f));

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.4f, 0.85f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem CreateSteamParticles(Transform parent, Material mat)
        {
            var go = new GameObject("BigCanSteamPs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.maxParticles = 80;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.35f, 0.22f, 0.95f),
                new Color(1f, 0.92f, 0.72f, 0.95f));

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.55f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        internal static Texture2D GetSoftDiscTexture()
        {
            if (sharedSoftDiscTex != null) return sharedSoftDiscTex;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "BigCanSoftDisc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            sharedSoftDiscTex = tex;
            return sharedSoftDiscTex;
        }

        internal static Material CreateParticleMaterial(Shader shader, Texture2D tex, bool additive, Color color)
        {
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            SetMaterialColor(mat, color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        static void SetMaterialColor(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            StopAudio();
            if (chaseAudio != null) { Object.Destroy(chaseAudio.gameObject); chaseAudio = null; }
            if (rollAudio != null) { Object.Destroy(rollAudio.gameObject); rollAudio = null; }
            if (fxRoot != null) { Object.Destroy(fxRoot.gameObject); fxRoot = null; }
            leftTrail = rightTrail = null;
            sprayPs = driftPs = steamPs = null;
            if (trailMat != null) { Object.Destroy(trailMat); trailMat = null; }
            if (sprayMat != null) { Object.Destroy(sprayMat); sprayMat = null; }
            if (sparkMat != null) { Object.Destroy(sparkMat); sparkMat = null; }
            modelChild = null;
            if (rollPivot != null) { Object.Destroy(rollPivot.gameObject); rollPivot = null; }
        }
    }
}
