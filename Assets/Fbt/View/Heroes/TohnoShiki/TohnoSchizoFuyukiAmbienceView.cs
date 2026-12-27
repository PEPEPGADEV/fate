using System;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only Fuyuki street micro-anomalies and atmospheric 3D staging for Tohno Shiki's
    /// 3rd (Schizophrenic) route:
    /// <list type="bullet">
    /// <item><b>Peripheral Stalker (60+)</b>: immobile dark silhouette standing at the edge of vision / street corners
    /// that dissolves into crimson mist the instant Tohno approaches or turns the camera directly onto it.</item>
    /// <item><b>Alien Shadow (75+)</b>: brief delayed Nanaya knife shadow slipping half a step behind Tohno.</item>
    /// <item><b>Mansion Flashback Watcher</b>: immobile shadowy Nanaya figure standing down the dark hall during <see cref="TohnoSchizoKind.MansionFlashback"/>.</item>
    /// <item><b>Blood Eclipse Edge Runners</b>: 3 dark silhouettes darting across the compressed darkness horizon during <see cref="TohnoSchizoKind.BloodEclipse"/>.</item>
    /// <item><b>25th-Frame Subliminal Bleed (80+)</b>: ultra-brief Tsukihime consciousness flash + wood creak outside combat.</item>
    /// <item><b>3D Fog-of-War Phantom Sounds (65+)</b> &amp; <b>Ghost Minimap Ping (70+)</b>: subtle spatial paranoia cues outside combat.</item>
    /// </list>
    /// Zero gameplay impact and zero network traffic; other players see and hear nothing.
    /// </summary>
    internal sealed class TohnoSchizoFuyukiAmbienceView
    {
        const string SfxWhisperCalm = "TohnoShiki/YY-F2";
        const string SfxDistantBeat = "TohnoShiki/QY-T2";
        const string SfxDistantTaunt = "TohnoShiki/QY_YX_GW";
        const string SfxEyesSlice = "TohnoShiki/214-KJ";
        const string SfxPhantomDash = "TohnoShiki/LTL-SC";
        const string SfxFakePing = "TohnoShiki/Hit-D2";

        static readonly string[] SubliminalWords =
        {
            "ГОЛОВА",
            "ЭТОТ СТУЛ",
            "ПОМЕСТЬЕ",
            "НЕ СМОТРИ",
            "ОПЯТЬ...",
            "УБЕЙ",
            "КРОВЬ",
        };

        static readonly Color StalkerTint = new Color(0.035f, 0.015f, 0.035f, 1f);
        static readonly Color StalkerGlow = new Color(0.78f, 0.04f, 0.10f, 1f);
        static readonly Color WatcherTint = new Color(0.06f, 0.04f, 0.09f, 1f);
        static readonly Color WatcherGlow = new Color(0.84f, 0.05f, 0.12f, 1f);
        static readonly Color EclipseRunnerTint = new Color(0.05f, 0.02f, 0.05f, 1f);
        static readonly Color EclipseRunnerGlow = new Color(0.82f, 0.03f, 0.09f, 1f);

        const int EclipseRunnerCount = 3;

        sealed class EclipseRunnerSlot
        {
            public TohnoComboCloneRig Rig;
            public Vector3 StartWorld;
            public Vector3 DirWorld;
            public float Speed;
            public float Age;
            public float Duration;
            public float Cooldown;
            public float AnimClock;
            public bool Active;
        }

        // Peripheral stalker ("corner of the eye")
        TohnoComboCloneRig stalkerRig;
        GameObject stalkerPrefab;
        Vector3 stalkerWorldPos;
        float stalkerCooldown = 4.2f;
        float stalkerAge;
        float stalkerMaxLife;
        float stalkerGazeTimer;
        bool stalkerDissolving;
        float stalkerDissolveAge;
        float stalkerAnimClock;
        bool stalkerActive;

        // Mansion flashback watcher
        TohnoComboCloneRig mansionWatcherRig;
        Vector3 mansionWatcherPos;
        bool mansionWatcherPlaced;
        bool mansionWatcherSteppedCloser;
        float mansionWatcherClock;
        public bool MansionWatcherStepBlink { get; private set; }

        // Blood Eclipse running silhouettes at the edge of darkness
        readonly EclipseRunnerSlot[] eclipseRunners = new EclipseRunnerSlot[EclipseRunnerCount];
        bool eclipseRunnersInitialized;

        // Ambient 25th-frame subliminal flash, 3D fog sounds, ghost minimap ping, alien shadow
        float subliminalTimer = 11f;
        int subliminalCursor;
        float fogSoundTimer = 9f;
        float minimapGhostTimer = 14f;
        float minimapGhostRemaining;
        bool minimapGhostShown;
        float alienShadowTimer = 5.5f;
        int rngStep;

        // 3D positional audio host (distinct from TohnoSchizophreniaView's 2D audioHost)
        GameObject spatialAudioGo;
        AudioSource spatialAudio;
        bool paused;

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            if (spatialAudio != null)
            {
                if (isPaused && spatialAudio.isPlaying) spatialAudio.Pause();
                else if (!isPaused) spatialAudio.UnPause();
            }
        }

        public void Step(
            UnitViews owner,
            UnitViews.Entry e,
            Simulation drawnWorld,
            Unit unit,
            TohnoShikiD d,
            bool busyInCombat,
            bool anyVisionActive,
            TohnoSchizoKind activeKind,
            float udt,
            Func<AudioClip> getWoodCreakClip,
            Action<GameObject, Vector3, Quaternion, string, float, Color, Color, float, float, Vector3> spawnAfterimage,
            out float extraChromaSpike,
            out float extraLinesLeak)
        {
            extraChromaSpike = 0f;
            extraLinesLeak = 0f;

            if (owner == null || e?.Transform == null || unit == null || !unit.IsAlive || d == null
                || !d.SchizoRouteActive || d.Evolution != TohnoEvolution.None || d.QteTrial.Active || d.VoidTrial.IsActive
                || d.IsSchizophreniaSuppressed(drawnWorld))
            {
                HideAll(owner);
                return;
            }

            int stacks = d.NanayaStacks(unit);
            bool inMansionFlashback = anyVisionActive && activeKind == TohnoSchizoKind.MansionFlashback;
            bool inBloodEclipse = anyVisionActive && activeKind == TohnoSchizoKind.BloodEclipse;
            bool inArena = MapWorld.Current != null
                && string.Equals(MapWorld.Current.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);

            // 1. Blood Eclipse edge runners (active only during BloodEclipse on Fuyuki).
            if (inBloodEclipse && inArena)
                StepEclipseRunners(owner, e.Transform.position, drawnWorld, udt, getWoodCreakClip);
            else
                HideEclipseRunners();

            // 2. Mansion Flashback dark-corridor watcher (handled in SyncMansionWatcherLateUpdate using smoothed MansionWorldPos).
            if (!inMansionFlashback)
                HideMansionWatcher();

            // 3. Peripheral Stalker ("corner of the eye") on Fuyuki streets at 60+ Nanaya (suppressed during 3D visions & close combat).
            bool allowStreetAnomalies = inArena && !inMansionFlashback && !inBloodEclipse
                && (!anyVisionActive || (activeKind != TohnoSchizoKind.PhantomNanaya && activeKind != TohnoSchizoKind.FakeGank && activeKind != TohnoSchizoKind.SilhouetteGaze));
            if (allowStreetAnomalies && stacks >= 60)
                StepPeripheralStalker(owner, e, drawnWorld, unit, stacks, busyInCombat, TohnoShikiCombo.IsActive(unit), udt, getWoodCreakClip, ref extraChromaSpike, ref extraLinesLeak);
            else
                HideStalker();

            // 4. Alien Nanaya Shadow (75+ Nanaya, outside combat & outside mansion).
            if (inArena && !inMansionFlashback && !busyInCombat && !unit.IsStunned && stacks >= 75 && udt > 0f)
            {
                alienShadowTimer -= udt;
                if (alienShadowTimer <= 0f)
                {
                    float t75 = Mathf.Clamp01((stacks - 75f) / 25f);
                    alienShadowTimer = Mathf.Lerp(10.5f, 5.2f, t75) + NextHash01() * 2.5f;
                    var nanayaPrefab = owner.ResolveTohnoShikiModel(1);
                    if (nanayaPrefab != null && spawnAfterimage != null)
                    {
                        var heroPos = e.Transform.position;
                        var fwdRot = e.Transform.rotation;
                        var fwd = fwdRot * Vector3.forward;
                        var right = fwdRot * Vector3.right;
                        float side = (rngStep & 1) == 0 ? 1f : -1f;
                        var shadowPos = heroPos - fwd * 0.48f + right * (side * 0.28f);
                        string clip = unit.MoveTarget.HasValue ? "walk" : "stand";
                        spawnAfterimage(
                            nanayaPrefab,
                            shadowPos,
                            fwdRot,
                            clip,
                            0.16f,
                            new Color(0.14f, 0.05f, 0.09f, 1f),
                            new Color(0.80f, 0.05f, 0.12f, 1f),
                            0.24f,
                            0.46f,
                            -fwd * 0.55f + right * (side * 0.18f));
                        extraChromaSpike = Mathf.Max(extraChromaSpike, 0.24f);
                    }
                }
            }

            // 5. 3D Positional Fog-of-War Phantom Sounds (65+ Nanaya, outside combat — mixes eerie sounds with real match-enemy skill audio!).
            if (inArena && !inMansionFlashback && !busyInCombat && stacks >= 65 && udt > 0f)
            {
                fogSoundTimer -= udt;
                if (fogSoundTimer <= 0f)
                {
                    float t65 = Mathf.Clamp01((stacks - 65f) / 35f);
                    fogSoundTimer = Mathf.Lerp(17.5f, 9.2f, t65) + NextHash01() * 4.2f;
                    float ang = NextHash01() * Mathf.PI * 2f;
                    float dist = 8.5f + NextHash01() * 5.0f;
                    var hp = e.Transform.position;
                    var soundPos = new Vector3(hp.x + Mathf.Cos(ang) * dist, hp.y + 1.0f, hp.z + Mathf.Sin(ang) * dist);
                    int kind = rngStep % 5;
                    if (kind == 0 && TryPickEnemySkillSound(drawnWorld, unit, out string enemyClip))
                        PlaySpatial3D(enemyClip, soundPos, 0.34f, 0.88f + NextHash01() * 0.14f);
                    else if (kind == 1 && getWoodCreakClip != null)
                        PlaySpatial3DClip(getWoodCreakClip(), soundPos, 0.36f, 0.78f + NextHash01() * 0.18f);
                    else if (kind == 2)
                        PlaySpatial3D(SfxWhisperCalm, soundPos, 0.34f, 0.72f + NextHash01() * 0.16f);
                    else if (kind == 3)
                        PlaySpatial3D(SfxPhantomDash, soundPos, 0.28f, 0.80f + NextHash01() * 0.18f);
                    else
                        PlaySpatial3D(stacks >= 80 ? SfxDistantTaunt : SfxDistantBeat, soundPos, 0.30f, 0.76f + NextHash01() * 0.14f);
                }
            }

            // 6. Ghost Minimap Ping (70+ Nanaya, outside combat & outside mansion).
            if (minimapGhostRemaining > 0f && udt > 0f)
            {
                minimapGhostRemaining -= udt;
                if (minimapGhostRemaining <= 0f || busyInCombat || inMansionFlashback || !inArena)
                    ClearMinimapGhost(owner);
            }
            if (inArena && !inMansionFlashback && !busyInCombat && !anyVisionActive && stacks >= 70 && udt > 0f)
            {
                minimapGhostTimer -= udt;
                if (minimapGhostTimer <= 0f)
                {
                    float t70 = Mathf.Clamp01((stacks - 70f) / 30f);
                    minimapGhostTimer = Mathf.Lerp(25f, 14.5f, t70) + NextHash01() * 6f;
                    var nav = drawnWorld?.Nav;
                    var heroSim = unit.Position;
                    float ang = NextHash01() * Mathf.PI * 2f;
                    float distU = 1150f + NextHash01() * 900f;
                    var cand = new System.Numerics.Vector2(heroSim.X + Mathf.Cos(ang) * distU, heroSim.Y + Mathf.Sin(ang) * distU);
                    if (nav == null || !nav.IsLoaded || nav.IsWalkablePoint(cand.X, cand.Y))
                    {
                        lastOwner = owner;
                        owner.SetAmbientMinimapGhost(true, cand);
                        minimapGhostShown = true;
                        minimapGhostRemaining = 1.55f;
                        // Subtle muffled fake warning ping chime from the ghost blip's direction.
                        var ghostWorld = WorldScale.ToWorld(cand);
                        PlaySpatial3D(SfxFakePing, ghostWorld + Vector3.up, 0.18f, 1.48f);
                    }
                }
            }
            else if (minimapGhostShown && (busyInCombat || inMansionFlashback || !inArena))
            {
                ClearMinimapGhost(owner);
            }

            // 7. 25th-Frame Subliminal Bleed (80+ Nanaya, outside combat & outside active visions) + rare 85+ glasses-breakthrough pulse.
            if (inArena && !anyVisionActive && !busyInCombat && stacks >= 80 && udt > 0f)
            {
                subliminalTimer -= udt;
                if (subliminalTimer <= 0f)
                {
                    float t80 = Mathf.Clamp01((stacks - 80f) / 20f);
                    subliminalTimer = Mathf.Lerp(20.5f, 11.5f, t80) + NextHash01() * 4.5f;
                    string word = SubliminalWords[subliminalCursor++ % SubliminalWords.Length];
                    LocalIllusionOverlay.TriggerSubliminalFlash(word, 0.17f);
                    GameHud.TriggerScreenFlash(new Color(0.05f, 0.005f, 0.018f, 0.42f), new Color(0.60f, 0.02f, 0.08f, 0f), 0.15f);
                    extraChromaSpike = Mathf.Max(extraChromaSpike, 0.56f);
                    if (stacks >= 85)
                        extraLinesLeak = 0.28f;
                    if (getWoodCreakClip != null)
                        PlaySpatial3DClip(getWoodCreakClip(), e.Transform.position + Vector3.up, 0.28f, 0.74f);
                }
            }
        }

        public void SyncMansionWatcherLateUpdate(UnitViews owner, Vector3 mansionWorldPos, Quaternion heroRot, float udt)
        {
            if (owner == null || !owner.IllusionCameraFocus.MansionFlashbackActive)
            {
                HideMansionWatcher();
                return;
            }
            if (!mansionWatcherPlaced)
            {
                var fwd = heroRot * Vector3.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                fwd.Normalize();
                var right = new Vector3(fwd.z, 0f, -fwd.x);
                float side = (NextHash01() - 0.5f) * 3.2f;
                float dist = 8.6f + NextHash01() * 2.4f;
                float s = WorldScale.MetersPerUnit;
                float minX = (MapNavGrid.MansionCenter.X - (MapNavGrid.MansionHalfWidth - 220f)) * s;
                float maxX = (MapNavGrid.MansionCenter.X + (MapNavGrid.MansionHalfWidth - 220f)) * s;
                float minZ = (MapNavGrid.MansionCenter.Y - (MapNavGrid.MansionHalfDepth - 220f)) * s;
                float maxZ = (MapNavGrid.MansionCenter.Y + (MapNavGrid.MansionHalfDepth - 220f)) * s;
                float wx = Mathf.Clamp(mansionWorldPos.x + fwd.x * dist + right.x * side, minX, maxX);
                float wz = Mathf.Clamp(mansionWorldPos.z + fwd.z * dist + right.z * side, minZ, maxZ);
                float wy = MapNavGrid.SampleMansionHeight(wx / s, wz / s) * s;
                mansionWatcherPos = new Vector3(wx, wy, wz);
                mansionWatcherPlaced = true;
                mansionWatcherSteppedCloser = false;
                mansionWatcherClock = 0f;
                MansionWatcherStepBlink = false;
            }

            mansionWatcherClock += udt;
            // After 2.2 s in the dark hall, the corridor light briefly blacks out (0.14 s) and the Watcher jumps 2.6 m closer!
            MansionWatcherStepBlink = mansionWatcherClock >= 2.15f && mansionWatcherClock <= 2.31f;
            if (!mansionWatcherSteppedCloser && mansionWatcherClock >= 2.24f)
            {
                mansionWatcherSteppedCloser = true;
                var toward = mansionWorldPos - mansionWatcherPos;
                toward.y = 0f;
                if (toward.sqrMagnitude > 20f)
                {
                    var stepPos = mansionWatcherPos + toward.normalized * 2.6f;
                    float s = WorldScale.MetersPerUnit;
                    stepPos.y = MapNavGrid.SampleMansionHeight(stepPos.x / s, stepPos.z / s) * s;
                    mansionWatcherPos = stepPos;
                }
            }

            // Dismiss watcher if Tohno walks right up to it.
            float dSq = (mansionWatcherPos.x - mansionWorldPos.x) * (mansionWatcherPos.x - mansionWorldPos.x)
                + (mansionWatcherPos.z - mansionWorldPos.z) * (mansionWatcherPos.z - mansionWorldPos.z);
            if (dSq < 12f)
            {
                if (mansionWatcherRig?.Root != null && mansionWatcherRig.Root.activeSelf)
                    mansionWatcherRig.Root.SetActive(false);
                return;
            }

            if (mansionWatcherRig == null)
            {
                var prefab = owner.ResolveTohnoShikiModel(1);
                if (prefab == null) return;
                mansionWatcherRig = TohnoComboCloneRig.Spawn(prefab, "TohnoSchizoMansionWatcher", isTohnoCaster: false);
            }
            if (mansionWatcherRig?.Root == null) return;

            var toHero = mansionWorldPos - mansionWatcherPos;
            toHero.y = 0f;
            var lookRot = toHero.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toHero.normalized, Vector3.up) : Quaternion.identity;
            mansionWatcherRig.Root.transform.SetPositionAndRotation(mansionWatcherPos, lookRot);
            string clip = TohnoComboCloneRig.PickClip(mansionWatcherRig.Anim, "stand", "stand_ready", "walk");
            var st = !string.IsNullOrEmpty(clip) ? mansionWatcherRig.Anim[clip] : null;
            float len = st != null && st.length > 0.05f ? st.length : 1f;
            mansionWatcherRig.Sample(clip, (mansionWatcherClock * 0.72f) % len);
            float fadeIn = Mathf.Clamp01(mansionWatcherClock / 0.65f);
            float pulse = 0.86f + 0.14f * Mathf.Sin(mansionWatcherClock * 3.1f);
            var wGlow = mansionWatcherSteppedCloser ? new Color(1.00f, 0.06f, 0.14f, 1f) : WatcherGlow;
            mansionWatcherRig.SetTintedAlpha((mansionWatcherSteppedCloser ? 0.90f : 0.76f) * fadeIn * pulse, WatcherTint, wGlow, depthPrepass: true, forceFadeMaterial: true);
        }

        void StepPeripheralStalker(
            UnitViews owner,
            UnitViews.Entry e,
            Simulation drawnWorld,
            Unit unit,
            int stacks,
            bool busyInCombat,
            bool glassesOff,
            float udt,
            Func<AudioClip> getWoodCreakClip,
            ref float extraChromaSpike,
            ref float extraLinesLeak)
        {
            if (udt <= 0f) return;
            var heroPos = e.Transform.position;
            var heroFwd = e.Transform.rotation * Vector3.forward;
            heroFwd.y = 0f;
            if (heroFwd.sqrMagnitude > 1e-4f) heroFwd.Normalize();

            if (!stalkerActive)
            {
                if (busyInCombat) return;
                stalkerCooldown -= udt;
                if (stalkerCooldown > 0f) return;

                float t60 = Mathf.Clamp01((stacks - 60f) / 40f);
                stalkerCooldown = Mathf.Lerp(9.5f, 4.8f, t60) + NextHash01() * 2.4f;

                if (!TryPickPeripheralSpot(drawnWorld, heroPos, heroFwd, out var spotWorld))
                    return;

                var prefab = PickStalkerPrefab(owner, drawnWorld, unit);
                if (prefab == null) return;
                if (stalkerRig == null || stalkerPrefab != prefab)
                {
                    stalkerRig?.DestroyRig();
                    stalkerRig = TohnoComboCloneRig.Spawn(prefab, "TohnoSchizoPeripheralStalker", isTohnoCaster: false);
                    stalkerPrefab = prefab;
                }
                if (stalkerRig?.Root == null) return;

                stalkerWorldPos = spotWorld;
                stalkerAge = 0f;
                stalkerMaxLife = 4.2f + NextHash01() * 1.4f;
                stalkerGazeTimer = 0f;
                stalkerDissolving = false;
                stalkerDissolveAge = 0f;
                stalkerAnimClock = 0f;
                stalkerActive = true;
            }

            if (stalkerRig?.Root == null)
            {
                stalkerActive = false;
                return;
            }

            stalkerAge += udt;
            stalkerAnimClock += udt;

            var toStalker = stalkerWorldPos - heroPos;
            toStalker.y = 0f;
            float dist = toStalker.magnitude;
            Vector3 toStalkerDir = dist > 1e-3f ? toStalker / dist : Vector3.forward;

            if (!stalkerDissolving)
            {
                bool tooClose = dist < 5.8f || dist > 20f;
                bool facingDirectly = heroFwd.sqrMagnitude > 0.5f && Vector3.Dot(heroFwd, toStalkerDir) > 0.72f;
                bool cameraCentered = false;
                var cam = HudChrome.MainCamera;
                if (cam != null)
                {
                    var vp = cam.WorldToViewportPoint(stalkerWorldPos + Vector3.up * 1.1f);
                    cameraCentered = vp.z > 0.5f && Mathf.Abs(vp.x - 0.5f) < 0.15f && Mathf.Abs(vp.y - 0.5f) < 0.15f;
                }
                if (facingDirectly || cameraCentered)
                    stalkerGazeTimer += udt;
                else
                    stalkerGazeTimer = Mathf.Max(0f, stalkerGazeTimer - udt * 0.5f);

                if (glassesOff && dist < 17f)
                {
                    // Mystic Eyes cut the peripheral hallucination immediately with a crimson flash & slice audio.
                    stalkerDissolving = true;
                    stalkerDissolveAge = 0f;
                    extraChromaSpike = Mathf.Max(extraChromaSpike, 0.42f);
                    extraLinesLeak = Mathf.Max(extraLinesLeak, 0.52f);
                    PlaySpatial3D(SfxEyesSlice, stalkerWorldPos + Vector3.up, 0.38f, 1.18f);
                }
                else if (tooClose || busyInCombat || stalkerAge >= stalkerMaxLife || stalkerGazeTimer >= 0.24f)
                {
                    stalkerDissolving = true;
                    stalkerDissolveAge = 0f;
                    if (tooClose || stalkerGazeTimer >= 0.24f)
                    {
                        if (getWoodCreakClip != null)
                            PlaySpatial3DClip(getWoodCreakClip(), stalkerWorldPos + Vector3.up, 0.28f, 1.12f);
                    }
                }
            }

            float alpha;
            Vector3 renderPos = stalkerWorldPos;
            if (stalkerDissolving)
            {
                stalkerDissolveAge += udt;
                float u = Mathf.Clamp01(stalkerDissolveAge / 0.19f);
                alpha = 0.88f * (1f - u);
                renderPos += toStalkerDir * (u * 0.55f);
                if (u >= 1f)
                {
                    HideStalker();
                    return;
                }
            }
            else
            {
                float fadeIn = Mathf.Clamp01(stalkerAge / 0.35f);
                alpha = 0.88f * fadeIn;
            }

            var lookRot = Quaternion.LookRotation(-toStalkerDir, Vector3.up);
            stalkerRig.Root.transform.SetPositionAndRotation(renderPos, lookRot);
            string clip = TohnoComboCloneRig.PickClip(stalkerRig.Anim, "stand", "stand_ready", "idle", "walk");
            var st = !string.IsNullOrEmpty(clip) ? stalkerRig.Anim[clip] : null;
            float len = st != null && st.length > 0.05f ? st.length : 1f;
            stalkerRig.Sample(clip, (stalkerAnimClock * 0.65f) % len);
            stalkerRig.SetTintedAlpha(alpha, StalkerTint, StalkerGlow, depthPrepass: true, forceFadeMaterial: true);
        }

        bool TryPickPeripheralSpot(Simulation world, Vector3 heroWorld, Vector3 heroFwd, out Vector3 spotWorld)
        {
            spotWorld = default;
            var nav = world?.Nav;
            float baseAngle = Mathf.Atan2(heroFwd.z, heroFwd.x);
            // Bias toward peripheral flank / rear angles (±75..165 deg from facing) so the figure sits in the corner of the eye.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float side = ((rngStep + attempt) & 1) == 0 ? 1f : -1f;
                float offsetRad = side * Mathf.Lerp(1.25f, 2.85f, NextHash01());
                float ang = baseAngle + offsetRad;
                float dist = 8.4f + NextHash01() * 4.0f;
                float wx = heroWorld.x + Mathf.Cos(ang) * dist;
                float wz = heroWorld.z + Mathf.Sin(ang) * dist;
                float sx = wx / WorldScale.MetersPerUnit;
                float sz = wz / WorldScale.MetersPerUnit;
                if (nav != null && nav.IsLoaded)
                {
                    if (!nav.IsWalkablePoint(sx, sz)) continue;
                    byte z = nav.ZoneId(sx, sz);
                    if (z == MapNavGrid.ZoneMansion || z == MapNavGrid.ZoneDuel || z == MapNavGrid.ZoneSnow) continue;
                }
                float wy = WorldScale.GroundY(wx, wz);
                if (Mathf.Abs(wy - heroWorld.y) > 2.2f) continue;
                spotWorld = new Vector3(wx, wy, wz);
                return true;
            }
            return false;
        }

        bool TryPickEnemySkillSound(Simulation world, Unit ownUnit, out string clipPath)
        {
            clipPath = null;
            if (world == null || ownUnit == null) return false;
            int found = 0;
            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (u == null || u == ownUnit || u.Kind != UnitKind.Hero || u.IsAlly(ownUnit)) continue;
                for (int a = 0; a < u.Abilities.Count; a++)
                {
                    var vis = AbilityVisual.For(u.Abilities[a]);
                    if (vis == null) continue;
                    string sfx = !string.IsNullOrEmpty(vis.CastSound) ? vis.CastSound : vis.DashSound;
                    if (string.IsNullOrEmpty(sfx)) continue;
                    found++;
                    if (clipPath == null || ((rngStep + found) & 1) == 0)
                        clipPath = sfx;
                }
            }
            return !string.IsNullOrEmpty(clipPath);
        }

        GameObject PickStalkerPrefab(UnitViews owner, Simulation world, Unit ownUnit)
        {
            // 65% Nanaya silhouette; 35% a random other hero in the match so Fuyuki feels haunted by everyone.
            if (world != null && NextHash01() < 0.35f)
            {
                for (int i = 0; i < world.Units.Count; i++)
                {
                    var u = world.Units[i];
                    if (u == null || u == ownUnit || u.Kind != UnitKind.Hero) continue;
                    var p = owner.ResolveHeroPrefab(u.Loadout);
                    if (p != null) return p;
                }
            }
            return owner.ResolveTohnoShikiModel(1);
        }

        void StepEclipseRunners(UnitViews owner, Vector3 heroWorld, Simulation world, float udt, Func<AudioClip> getWoodCreakClip)
        {
            if (!eclipseRunnersInitialized)
            {
                eclipseRunnersInitialized = true;
                for (int i = 0; i < EclipseRunnerCount; i++)
                    eclipseRunners[i] = new EclipseRunnerSlot { Cooldown = 0.25f + i * 0.65f };
            }

            var prefab = owner.ResolveTohnoShikiModel(1);
            if (prefab == null || udt <= 0f) return;

            for (int i = 0; i < EclipseRunnerCount; i++)
            {
                var slot = eclipseRunners[i];
                if (!slot.Active)
                {
                    slot.Cooldown -= udt;
                    if (slot.Cooldown > 0f) continue;

                    var nav = world?.Nav;
                    bool foundSpot = false;
                    Vector3 start = default;
                    Vector3 tangent = Vector3.forward;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        float ang = NextHash01() * Mathf.PI * 2f;
                        float radius = 6.9f + NextHash01() * 1.9f;
                        float dirSign = ((rngStep + attempt) & 1) == 0 ? 1f : -1f;
                        var radialDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        tangent = new Vector3(-radialDir.z * dirSign, 0f, radialDir.x * dirSign);
                        start = heroWorld + radialDir * radius - tangent * 3.4f;
                        if (nav != null && nav.IsLoaded)
                        {
                            float sx = start.x / WorldScale.MetersPerUnit;
                            float sz = start.z / WorldScale.MetersPerUnit;
                            var mid = start + tangent * 3.4f;
                            if (!nav.IsWalkablePoint(sx, sz) || nav.ZoneId(sx, sz) != MapNavGrid.ZoneArena) continue;
                            if (!nav.IsWalkablePoint(mid.x / WorldScale.MetersPerUnit, mid.z / WorldScale.MetersPerUnit)) continue;
                        }
                        foundSpot = true;
                        break;
                    }
                    if (!foundSpot)
                    {
                        slot.Cooldown = 0.35f;
                        continue;
                    }
                    start.y = WorldScale.GroundY(start.x, start.z);

                    if (slot.Rig == null)
                        slot.Rig = TohnoComboCloneRig.Spawn(prefab, $"TohnoSchizoEclipseRunner_{i}", isTohnoCaster: false);
                    if (slot.Rig?.Root == null) continue;

                    slot.StartWorld = start;
                    slot.DirWorld = tangent;
                    slot.Speed = 7.4f + NextHash01() * 1.8f;
                    slot.Age = 0f;
                    slot.Duration = 1.05f + NextHash01() * 0.40f;
                    slot.AnimClock = NextHash01() * 0.5f;
                    slot.Active = true;

                    if (i == 0 && getWoodCreakClip != null)
                        PlaySpatial3D(SfxWhisperCalm, start + Vector3.up, 0.30f, 0.78f + NextHash01() * 0.16f);
                }

                slot.Age += udt;
                slot.AnimClock += udt;
                if (slot.Age >= slot.Duration || slot.Rig?.Root == null)
                {
                    slot.Active = false;
                    slot.Cooldown = 0.65f + NextHash01() * 1.15f;
                    if (slot.Rig?.Root != null && slot.Rig.Root.activeSelf)
                        slot.Rig.Root.SetActive(false);
                    continue;
                }

                float u = slot.Age / slot.Duration;
                float fade = Mathf.Sin(u * Mathf.PI);
                var pos = slot.StartWorld + slot.DirWorld * (slot.Speed * slot.Age);
                var navCheck = world?.Nav;
                if (navCheck != null && navCheck.IsLoaded)
                {
                    float sx = pos.x / WorldScale.MetersPerUnit;
                    float sz = pos.z / WorldScale.MetersPerUnit;
                    if (!navCheck.IsWalkablePoint(sx, sz) || navCheck.ZoneId(sx, sz) != MapNavGrid.ZoneArena)
                    {
                        // Dissolve cleanly when darting behind a wall/building instead of walking through geometry!
                        slot.Active = false;
                        slot.Cooldown = 0.55f + NextHash01() * 0.85f;
                        if (slot.Rig?.Root != null && slot.Rig.Root.activeSelf)
                            slot.Rig.Root.SetActive(false);
                        continue;
                    }
                }
                pos.y = WorldScale.GroundY(pos.x, pos.z);
                var rot = Quaternion.LookRotation(slot.DirWorld, Vector3.up);
                slot.Rig.Root.transform.SetPositionAndRotation(pos, rot);
                string clip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "walk", "run", "stand");
                var st = !string.IsNullOrEmpty(clip) ? slot.Rig.Anim[clip] : null;
                float len = st != null && st.length > 0.05f ? st.length : 0.7f;
                slot.Rig.Sample(clip, (slot.AnimClock * 1.45f) % len);
                slot.Rig.SetTintedAlpha(0.68f * fade, EclipseRunnerTint, EclipseRunnerGlow, depthPrepass: true, forceFadeMaterial: true);
            }
        }

        void PlaySpatial3D(string clipPath, Vector3 worldPos, float volume, float pitch)
        {
            var clip = UnitViews.LoadClip(clipPath);
            if (clip != null)
                PlaySpatial3DClip(clip, worldPos, volume, pitch);
        }

        void PlaySpatial3DClip(AudioClip clip, Vector3 worldPos, float volume, float pitch)
        {
            if (clip == null) return;
            EnsureSpatialAudio();
            if (spatialAudio == null) return;
            spatialAudioGo.transform.position = worldPos;
            spatialAudio.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            spatialAudio.PlayOneShot(clip, Mathf.Clamp01(volume) * GameSettings.Current.MasterVolume * GameSettings.Current.SfxVolume);
        }

        void EnsureSpatialAudio()
        {
            if (spatialAudio != null) return;
            spatialAudioGo = new GameObject("TohnoSchizoSpatialAudio") { hideFlags = HideFlags.DontSave };
            spatialAudio = spatialAudioGo.AddComponent<AudioSource>();
            spatialAudio.spatialBlend = 1f;
            spatialAudio.rolloffMode = AudioRolloffMode.Linear;
            spatialAudio.minDistance = 4.5f;
            spatialAudio.maxDistance = 24f;
            spatialAudio.playOnAwake = false;
            spatialAudio.priority = 72;
        }

        float NextHash01()
        {
            unchecked
            {
                uint x = (uint)(++rngStep) * 747796405u + 2891336453u;
                x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFu) / 65535f;
            }
        }

        UnitViews lastOwner;

        void ClearMinimapGhost(UnitViews owner)
        {
            minimapGhostRemaining = 0f;
            if (minimapGhostShown)
            {
                minimapGhostShown = false;
                (owner ?? lastOwner)?.SetAmbientMinimapGhost(false, default);
            }
            lastOwner = null;
        }

        void HideStalker()
        {
            stalkerActive = false;
            stalkerDissolving = false;
            if (stalkerRig?.Root != null && stalkerRig.Root.activeSelf)
                stalkerRig.Root.SetActive(false);
        }

        void HideMansionWatcher()
        {
            mansionWatcherPlaced = false;
            mansionWatcherSteppedCloser = false;
            MansionWatcherStepBlink = false;
            if (mansionWatcherRig?.Root != null && mansionWatcherRig.Root.activeSelf)
                mansionWatcherRig.Root.SetActive(false);
        }

        void HideEclipseRunners()
        {
            if (!eclipseRunnersInitialized) return;
            for (int i = 0; i < EclipseRunnerCount; i++)
            {
                var slot = eclipseRunners[i];
                if (slot == null) continue;
                slot.Active = false;
                if (slot.Rig?.Root != null && slot.Rig.Root.activeSelf)
                    slot.Rig.Root.SetActive(false);
            }
        }

        void HideAll(UnitViews owner)
        {
            HideStalker();
            HideMansionWatcher();
            HideEclipseRunners();
            ClearMinimapGhost(owner);
        }

        public void Reset(bool destroyImmediate, UnitViews owner = null)
        {
            HideAll(owner);
            if (spatialAudio != null) spatialAudio.Stop();
            stalkerCooldown = 8.5f;
            subliminalTimer = 11f;
            fogSoundTimer = 9f;
            minimapGhostTimer = 14f;
            alienShadowTimer = 5.5f;
            if (destroyImmediate)
            {
                stalkerRig?.DestroyRig();
                stalkerRig = null;
                stalkerPrefab = null;
                mansionWatcherRig?.DestroyRig();
                mansionWatcherRig = null;
                if (eclipseRunnersInitialized)
                {
                    for (int i = 0; i < EclipseRunnerCount; i++)
                    {
                        eclipseRunners[i]?.Rig?.DestroyRig();
                        eclipseRunners[i] = null;
                    }
                    eclipseRunnersInitialized = false;
                }
                ViewRuntimeUtils.DestroySafe(ref spatialAudioGo);
                spatialAudio = null;
            }
        }
    }
}
