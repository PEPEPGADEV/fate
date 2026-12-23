using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only 3D &amp; audio presentation for Tohno Shiki's Schizophrenia mode:
    /// <list type="bullet">
    /// <item><b>Phantom Nanaya</b>: high-speed F-W aerial leap (<c>spell_throw_five</c>) with trailing afterimages,
    /// dramatic mid-air bullet-time deceleration right before Tohno's throat, and either a cyan parry recoil (WIN)
    /// or full slash-through with blood burst and maniacal laugh (FAIL).</item>
    /// <item><b>Fake Gank</b>: genuine opaque, shadow-casting enemy hero clone emerging from real Fog of War along
    /// <see cref="MapNavGrid"/> paths with authentic hero run/windup/dash animations, real cast/dash audio, terrain-hugging
    /// red selection ring, and a visceral twin-split schizophrenia shatter right before impact (or on bait).</item>
    /// <item><b>Heartbeat</b>: unmuffled <c>jo_fbt</c> <c>QY-T2.mp3</c> (Gawol Sipya / QY_G) layered over <see cref="ViewClock.SetMentalMuffle"/>.</item>
    /// </list>
    /// Other players see and hear nothing.
    /// </summary>
    internal sealed class TohnoSchizophreniaView
    {
        // UnitViews.LoadClip automatically prepends "Audio/" — never double-prefix!
        const string SfxHeartbeat = "TohnoShiki/QY-T2";
        const string SfxIllusionShatter = "TohnoShiki/YY-F4";
        const string SfxNanayaTaunt = "TohnoShiki/QY_YX_W2";
        const string SfxNanayaTease = "TohnoShiki/QY_YX_GW";
        const string SfxDashFallback = "TohnoShiki/LTL-SC";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxParrySlice = "TohnoShiki/214-KJ";
        const string SfxCalm = "TohnoShiki/YY-F2";
        const string SfxNanayaVoice = "TohnoShiki/QY_YX_W";
        const string SfxRouteOnset = "TohnoShiki/QY-T1";
        const string SfxSquashThump = "Items/Squash/gargantuar_thump";
        const string SfxSquashHmm = "Items/Squash/squash_hmm";
        const string SfxSquashHmm2 = "Items/Squash/squash_hmm2";

        // Shared Schizophrenia VFX constants (PhantomNanaya-specific VFX live in TohnoPhantomNanayaView).
        const string MdxSprintRing = "war3mapimported/sprint_cast_base.mdx";
        const string MdxDeathLineRed = AbilityVisual.TohnoSajuDeathLineRedMdx;
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";

        static readonly Color GhostTint = Color.white;
        static readonly Color GhostGlow = new Color(0.32f, 0.36f, 0.44f, 1f);
        static readonly Color DangerGlintTint = new Color(1.00f, 0.24f, 0.34f, 1f);
        static readonly Color RouteCrimsonTint = new Color(1.00f, 0.14f, 0.22f, 1.00f);
        static readonly Color BigBobOmenRingTint = new Color(0.74f, 0.96f, 0.24f, 1.00f);
        static readonly Color BigBobOmenBodyTint = new Color(0.56f, 0.68f, 0.44f, 1.00f);
        static readonly Color BigBobOmenLandGlow = new Color(0.38f, 0.80f, 0.16f, 1.00f);
        static readonly Color BigBobOmenGlareGlow = new Color(0.92f, 0.16f, 0.20f, 1.00f);
        static readonly Color RouteSplitTint = new Color(0.10f, 0.03f, 0.07f, 1f);
        static readonly Color RouteSplitGlow = new Color(1.00f, 0.10f, 0.18f, 1f);

        const float RouteEnterFxDuration = 1.95f;
        const float RouteEnterMuffleHold = 0.68f;
        const float BigBobOmenDuration = 1.50f;
        const float BigBobOmenHmmDelay = 0.30f;
        const int MaxAfterimages = 14;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        static Mesh sharedRingMesh;
        static Material sharedRingMat;
        static AudioClip sharedWoodCreakClip;
        static AudioClip sharedRouteEnterClip;
        static AudioClip sharedHorrorDroneClip;
#if UNITY_EDITOR
        static bool ringReloadHooked;
#endif

        sealed class AfterimageSlot
        {
            public TohnoComboCloneRig Rig;
            public GameObject Prefab;
            public float Age;
            public float Lifetime;
            public float StartAlpha;
            public Color Tint;
            public Color Glow;
            public Vector3 Velocity;
            public bool Active;
        }

        GameObject audioHost;
        AudioSource heartbeatSource;
        AudioSource stingerSource;
        AudioSource horrorDroneSource;
        float heartbeatTimer;

        TohnoComboCloneRig phantomRig;
        TohnoSchizoKind phantomRigKind;
        string phantomRigLoadout;
        GameObject phantomRigPrefab;
        float phantomAnimClock;
        TohnoSchizoSubPhase lastPhantomSubPhase;
        float phantomHitStopRemaining;
        readonly TohnoPhantomNanayaView phantomNanayaView = new TohnoPhantomNanayaView();
        AbilityVisual fakeGankEngageVisual;
        string fakeGankWalkClip;
        float fakeGankWalkSpeedMult = 1f;
        string fakeGankWindupClip;
        string fakeGankDashClip;
        bool fakeGankDashTriggered;
        bool fakeGankShatterSpawned;
        string fakeGankLastClip;
        float fakeGankLastClipTime;
        Quaternion fakeGankSmoothedRot = Quaternion.identity;
        bool fakeGankHasRot;
        int afterimageCursor;
        readonly AfterimageSlot[] afterimages = new AfterimageSlot[MaxAfterimages];

        // Strictly local visual staging on Tohno's own rig during Phantom Nanaya QTE (facing + parry lunge / hit recoil).
        bool hasHeroPose;
        bool appliedHeroPose;
        Vector3 heroPoseBasePos;
        Vector3 heroPoseOffset;
        Quaternion heroPoseRot = Quaternion.identity;

        GameObject fakeRingGo;
        MeshRenderer fakeRingRenderer;
        MaterialPropertyBlock ringPropBlock;

        GameObject mansionLightGo;
        Light mansionLight;
        CharacterDouble mansionEchoDouble;
        Transform mansionEchoSource;
        bool mansionEchoActive;
        readonly TohnoSchizoFuyukiAmbienceView fuyukiAmbience = new TohnoSchizoFuyukiAmbienceView();
        readonly TohnoSchizoFuyukiDistricts fuyukiDistricts = new TohnoSchizoFuyukiDistricts();
        readonly TohnoSchizoEventFxView eventFx = new TohnoSchizoEventFxView();
        readonly TohnoSchizoFakeSquashView fakeSquashView = new TohnoSchizoFakeSquashView();
        UnitViews fakeSquashOwner;
        Simulation fakeSquashWorld;
        Unit fakeSquashUnit;
        bool fakeSquashEligible;
        float ambientLinesLeakRemaining;

        bool ownsMentalMuffle;
        bool ownsMentalDistortion;
        bool paused;
        float schizoPulseClock;
        float pendingVisionShockPulse;
        float ambientChromaSpike;
        float routeEnterFxRemaining;
        int lastMadnessTier = -1;

        // Strictly local arrival omen when Invisible Big Bob (60+ stacks) begins stalking Tohno on Fuyuki.
        TohnoComboCloneRig bigBobOmenRig;
        float bigBobOmenElapsed = -1f;
        bool bigBobOmenHmmPlayed;
        int bigBobOmenHmmToggle;
        Vector3 bigBobOmenDir = Vector3.back;

        public float SchizoVisionBlend { get; private set; }
        public float SchizoVisionStrain { get; private set; }
        public float SchizoChromaticShift { get; private set; }
        public float SchizoDerealization { get; private set; }
        public float SchizoLensCrack { get; private set; }
        public float SchizoAnemia { get; private set; }
        public float SchizoBloodEclipse { get; private set; }
        public bool OwnsHeroAnimation { get; private set; }

        public void OnSchizoRouteEnter(UnitViews owner, UnitViews.Entry e, Unit unit, bool own)
        {
            if (!own) return;
            routeEnterFxRemaining = RouteEnterFxDuration;
            TriggerVisionShock(1.00f);
            ambientChromaSpike = 1.00f;

            // Dedicated 2D unmuffled Tsukihime spectacles-crack + dark bell + heartbeat stinger layered with QY-T1 onset.
            PlayLocal2DStinger(EnsureRouteEnterClip(), 0.98f);
            PlayLocal2D(SfxRouteOnset, 0.54f, pitch: 0.94f);

            FollowCamera.Shake(1.25f, 0.16f);
            GameHud.TriggerScreenFlash(new Color(0.86f, 0.04f, 0.14f, 0.42f), new Color(0.06f, 0.005f, 0.02f, 0f), 0.42f);
            LocalIllusionOverlay.NotifyRouteUnlock(
                "3-Й ПУТЬ ОТКРЫТ · 50 / 50",
                "РУТ ШИЗОФРЕНИИ",
                "«...Кто сейчас смотрит моими глазами?..»",
                kanjiCell: 6,
                duration: 4.8f);

            // Strictly local 3D fracture burst + twin crimson-rimmed Nanaya split-silhouettes peeling out of Tohno.
            if (owner != null && unit != null)
            {
                var casterWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                var fwdRot = e?.Transform != null ? e.Transform.rotation : FacingRot(unit);
                var right = fwdRot * Vector3.right;
                var back = -(fwdRot * Vector3.forward);

                var ring = SpawnLocalMdx(owner, unit, MdxSprintRing, casterWorld + Vector3.up * 0.08f, fwdRot, 1.65f, 0.64f, destroyImmediate: true);
                if (ring != null) { ring.SetTint(RouteCrimsonTint); ring.TimeScale = 1.55f; }

                var burst = SpawnLocalMdx(owner, unit, MdxBurst, casterWorld + Vector3.up * 0.14f, fwdRot, 1.25f, 0.54f, destroyImmediate: true);
                if (burst != null) { burst.SetTint(RouteCrimsonTint); burst.TimeScale = 1.80f; }

                var nanayaPrefab = owner.ResolveTohnoShikiModel(1);
                if (nanayaPrefab != null)
                {
                    string splitClip = unit.MoveTarget.HasValue ? "walk" : "stand";
                    SpawnAfterimage(
                        nanayaPrefab,
                        casterWorld + right * 0.42f + back * 0.14f,
                        fwdRot,
                        splitClip,
                        0.08f,
                        RouteSplitTint,
                        RouteSplitGlow,
                        0.78f,
                        0.95f,
                        right * 1.85f + back * 0.28f);
                    SpawnAfterimage(
                        nanayaPrefab,
                        casterWorld - right * 0.42f + back * 0.14f,
                        fwdRot,
                        splitClip,
                        0.16f,
                        RouteSplitTint,
                        RouteSplitGlow,
                        0.70f,
                        0.86f,
                        -right * 1.85f + back * 0.28f);
                }
            }
        }

        public bool ConsumeVisionShock(out float pulse)
        {
            pulse = pendingVisionShockPulse;
            pendingVisionShockPulse = 0f;
            return pulse > 0.01f;
        }

        internal void TriggerVisionShock(float pulse)
        {
            if (pulse > pendingVisionShockPulse)
                pendingVisionShockPulse = pulse;
        }

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            fuyukiAmbience.OnPauseChanged(isPaused);
            fuyukiDistricts.OnPauseChanged(isPaused);
            eventFx.OnPauseChanged(isPaused);
            if (heartbeatSource != null)
            {
                if (isPaused && heartbeatSource.isPlaying) heartbeatSource.Pause();
                else if (!isPaused) heartbeatSource.UnPause();
            }
            if (horrorDroneSource != null)
            {
                if (isPaused && horrorDroneSource.isPlaying) horrorDroneSource.Pause();
                else if (!isPaused && ownsMentalDistortion && horrorDroneSource.volume > 0.002f) horrorDroneSource.UnPause();
            }
            if (stingerSource != null)
            {
                if (isPaused && stingerSource.isPlaying) stingerSource.Pause();
                else if (!isPaused) stingerSource.UnPause();
            }
        }

        public void OnModelSwapped()
        {
            ReleaseMansionEcho();
        }

        public void OnLateUpdate(UnitViews.Entry e)
        {
            if (fakeSquashEligible && e != null && !e.HiddenByFog)
                fakeSquashView.StepLateUpdate(fakeSquashOwner, e, fakeSquashWorld, fakeSquashUnit, schizoPulseClock);
            else
                fakeSquashView.HideAll();

            if (e == null || e.Transform == null)
                return;
            if (!hasHeroPose)
            {
                RestoreHeroPoseIfApplied(e, e.CurrentUnit);
                return;
            }
            ApplyHeroPosePreservingRing(e, heroPoseBasePos + heroPoseOffset, heroPoseRot);
            appliedHeroPose = true;
        }

        public void Step(UnitViews owner, UnitViews.Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool ownHeroUnit)
        {
            SchizoVisionBlend = 0f;
            SchizoVisionStrain = 0f;
            SchizoChromaticShift = 0f;
            SchizoDerealization = 0f;
            SchizoLensCrack = 0f;
            SchizoAnemia = 0f;
            SchizoBloodEclipse = 0f;
            OwnsHeroAnimation = false;
            hasHeroPose = false;
            heroPoseOffset = Vector3.zero;
            fakeSquashEligible = false;
            fakeSquashOwner = null;
            fakeSquashWorld = null;
            fakeSquashUnit = null;
            float udt = paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            schizoPulseClock += udt;
            StepAfterimages(udt);
            phantomNanayaView.TickUnscaled(udt);
            if (phantomHitStopRemaining > 0f && udt > 0f)
                phantomHitStopRemaining = Mathf.Max(0f, phantomHitStopRemaining - udt);
            if (ambientChromaSpike > 0f && udt > 0f)
                ambientChromaSpike = Mathf.Max(0f, ambientChromaSpike - udt * 1.15f);
            if (routeEnterFxRemaining > 0f && udt > 0f)
                routeEnterFxRemaining = Mathf.Max(0f, routeEnterFxRemaining - udt);
            if (ambientLinesLeakRemaining > 0f && udt > 0f)
                ambientLinesLeakRemaining = Mathf.Max(0f, ambientLinesLeakRemaining - udt);

            if (!ownHeroUnit || unit == null || !unit.IsAlive)
            {
                ReleaseMuffleIfOwned(udt, immediate: !ownHeroUnit);
                ReleaseDistortionIfOwned();
                DestroyPhantomRig();
                phantomNanayaView.Reset();
                HideBigBobOmen();
                HideFakeRing();
                ReleaseMansionEcho();
                fuyukiAmbience.Reset(destroyImmediate: false, owner);
                fuyukiDistricts.Reset(destroyImmediate: false);
                eventFx.Reset(destroyImmediate: false);
                fakeSquashView.HideAll();
                owner?.SetAmbientWorldLinesPulse(0f);
                RestoreHeroPoseIfApplied(e, unit);
                lastMadnessTier = -1;
                return;
            }

            var d = TohnoShikiD.Of(unit);
            if (d == null || d.Evolution != TohnoEvolution.None || d.QteTrial.Active || d.VoidTrial.IsActive
                || d.IsSchizophreniaSuppressed(drawnWorld))
            {
                ReleaseMuffleIfOwned(udt, immediate: false);
                ReleaseDistortionIfOwned();
                DestroyPhantomRig();
                phantomNanayaView.Reset();
                HideBigBobOmen();
                HideFakeRing();
                ReleaseMansionEcho();
                fuyukiAmbience.Reset(destroyImmediate: false, owner);
                fuyukiDistricts.Reset(destroyImmediate: false);
                eventFx.Reset(destroyImmediate: false);
                fakeSquashView.HideAll();
                owner?.SetAmbientWorldLinesPulse(0f);
                RestoreHeroPoseIfApplied(e, unit);
                heartbeatTimer = 0f;
                lastPhantomSubPhase = TohnoSchizoSubPhase.None;
                phantomHitStopRemaining = 0f;
                ResetFakeGankVisualState();
                lastMadnessTier = -1;
                return;
            }

            if (d.SchizoRouteActive)
                UpdateAmbientMadnessTier(d, unit);
            else
                lastMadnessTier = -1;

            StepBigBobOmen(e, unit, udt);
            if (d.Schizophrenia.ActiveKind != TohnoSchizoKind.MansionFlashback
                && !Simulation.RevealsInvisibleStalkers(unit))
            {
                fakeSquashEligible = true;
                fakeSquashOwner = owner;
                fakeSquashWorld = drawnWorld;
                fakeSquashUnit = unit;
            }
            else
            {
                fakeSquashView.HideAll();
            }

            bool busy = IsHeroBusyWithCombatSkill(unit);
            bool activeVision = d.Schizophrenia.IsActive;
            if (d.SchizoRouteActive)
            {
                fuyukiAmbience.Step(
                    owner, e, drawnWorld, unit, d, busy, activeVision, d.Schizophrenia.ActiveKind, udt,
                    EnsureWoodCreakClip,
                    SpawnAfterimage,
                    out float ambChroma,
                    out float ambLeak);
                if (ambChroma > ambientChromaSpike) ambientChromaSpike = ambChroma;
                if (ambLeak > 0.01f) ambientLinesLeakRemaining = Mathf.Max(ambientLinesLeakRemaining, 0.24f);
                ((ILocalIllusionAbility)d).TryGetLocalIllusionState(unit, out var illSt);
                fuyukiDistricts.Step(
                    drawnWorld, unit, d, e.Transform.position, e.Transform.rotation,
                    busy, activeVision, d.Schizophrenia.ActiveKind, illSt, udt, EnsureWoodCreakClip);
                bool inArena = MapWorld.Current != null
                    && string.Equals(MapWorld.Current.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);
                eventFx.Step(drawnWorld, unit, d.Schizophrenia, e.Transform.position, udt, illSt.MadnessLevel01, inArena);
                owner.SetAmbientWorldLinesPulse(ambientLinesLeakRemaining > 0f ? Mathf.Clamp01(ambientLinesLeakRemaining / 0.24f) : 0f);
                UpdateMentalDistortionAndDrone(unit, d, busy, activeVision, udt);
            }
            else
            {
                fuyukiAmbience.Reset(destroyImmediate: false, owner);
                fuyukiDistricts.Reset(destroyImmediate: false);
                if (activeVision)
                {
                    bool inArena = MapWorld.Current != null
                        && string.Equals(MapWorld.Current.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);
                    eventFx.Step(drawnWorld, unit, d.Schizophrenia, e.Transform.position, udt, ambientMadness01: 0f, inArena: inArena);
                }
                else
                {
                    eventFx.Reset(destroyImmediate: false);
                }
                owner.SetAmbientWorldLinesPulse(0f);
                ReleaseDistortionIfOwned();
            }

            if (!activeVision)
            {
                if (routeEnterFxRemaining > RouteEnterFxDuration - RouteEnterMuffleHold)
                {
                    ViewClock.SetMentalMuffle(0.58f, udt);
                    ownsMentalMuffle = true;
                }
                else
                {
                    ReleaseMuffleIfOwned(udt, immediate: false);
                }
                DestroyPhantomRig();
                phantomNanayaView.Reset();
                HideFakeRing();
                ReleaseMansionEcho();
                RestoreHeroPoseIfApplied(e, unit);
                heartbeatTimer = 0f;
                lastPhantomSubPhase = TohnoSchizoSubPhase.None;
                phantomHitStopRemaining = 0f;
                ResetFakeGankVisualState();
                if (d.SchizoRouteActive)
                    StepAmbientSchizoMadness(owner, e, unit, d, udt);
                return;
            }

            var s = d.Schizophrenia;
            float dt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * unit.TimeScale;

            // 1. Heartbeat muffle + unmuffled 2D QY-T2 heartbeat, OR bullet-time muffle during Phantom Nanaya QTE.
            if (s.ActiveKind == TohnoSchizoKind.Heartbeat && s.SubPhase == TohnoSchizoSubPhase.Active)
            {
                float muffle = Mathf.Clamp01(s.SecondaryAccum);
                float intensity = Mathf.Clamp01(1f - s.Accumulator);
                ViewClock.SetMentalMuffle(muffle, udt);
                ownsMentalMuffle = true;
                StepHeartbeatAudio(intensity, udt);
            }
            else if (s.ActiveKind == TohnoSchizoKind.PhantomNanaya
                && s.SubPhase == TohnoSchizoSubPhase.FieldQte)
            {
                ViewClock.SetMentalMuffle(0.48f, udt);
                ownsMentalMuffle = true;
                heartbeatTimer = 0f;
            }
            else
            {
                ReleaseMuffleIfOwned(udt, immediate: false);
                heartbeatTimer = 0f;
            }

            // 2. 3D Phantom Staging (Aerial Nanaya ambush, genuine-looking Fake Gank, or Dark Mansion Flashback echo).
            if (s.ActiveKind == TohnoSchizoKind.PhantomNanaya)
            {
                DestroyPhantomRig();
                HideFakeRing();
                ReleaseMansionEcho();
                phantomNanayaView.Step(this, owner, e, unit, s, dt);
            }
            else if (s.ActiveKind == TohnoSchizoKind.FakeGank)
            {
                phantomNanayaView.Reset();
                ReleaseMansionEcho();
                StepFakeGankVisual(owner, drawnWorld, unit, s, dt);
            }
            else if (s.ActiveKind == TohnoSchizoKind.MansionFlashback && s.SubPhase == TohnoSchizoSubPhase.Active)
            {
                DestroyPhantomRig();
                phantomNanayaView.Reset();
                HideFakeRing();
                StepMansionFlashbackVisual(e, unit, d);
            }
            else
            {
                DestroyPhantomRig();
                phantomNanayaView.Reset();
                HideFakeRing();
                ReleaseMansionEcho();
                lastPhantomSubPhase = TohnoSchizoSubPhase.None;
                phantomHitStopRemaining = 0f;
                ResetFakeGankVisualState();
            }

            // 3. Fullscreen pulsating crimson Death-Lines & madness atmosphere (MysticEyes.shader) across all Schizophrenia visions!
            if (d.SchizoRouteActive)
                ApplyBaseRouteAtmosphere(unit, d, busy);
            UpdateSchizoVisionEffect(drawnWorld, s);
            if (ambientChromaSpike > SchizoChromaticShift)
                SchizoChromaticShift = Mathf.Clamp01(ambientChromaSpike);
        }

        void ApplyBaseRouteAtmosphere(Unit unit, TohnoShikiD d, bool busy)
        {
            int stacks = d.NanayaStacks(unit);
            float madness01 = Mathf.Clamp01((stacks - d.Schizophrenia.MinNanayaStacks)
                / Math.Max(1f, (float)(d.MaxStacks - d.Schizophrenia.MinNanayaStacks)));
            bool glassesOff = TohnoShikiCombo.IsActive(unit);
            // Keep Fuyuki derealized even while fighting (slightly cleaner in combat so enemy VFX pop cleanly).
            SchizoDerealization = Mathf.Clamp01(0.32f + 0.68f * madness01) * (busy ? 0.85f : 1f);
            if (!glassesOff && stacks >= 64)
                SchizoLensCrack = Mathf.Clamp01((stacks - 62f) / 34f) * (busy ? 0.65f : 1f);
            if (routeEnterFxRemaining > 0f)
            {
                float enterU = Mathf.Clamp01(routeEnterFxRemaining / RouteEnterFxDuration);
                SchizoVisionStrain = Mathf.Max(SchizoVisionStrain, 0.52f * enterU);
                if (!glassesOff)
                    SchizoLensCrack = Mathf.Max(SchizoLensCrack, 0.88f * enterU * enterU);
            }
        }

        void UpdateAmbientMadnessTier(TohnoShikiD d, Unit unit)
        {
            int stacks = d.NanayaStacks(unit);
            int tier = stacks >= 90 ? 3 : (stacks >= 80 ? 2 : (stacks >= 75 ? 1 : 0));
            if (lastMadnessTier >= 0 && tier > lastMadnessTier && tier >= 2)
            {
                TriggerVisionShock(tier >= 3 ? 0.96f : 0.84f);
                ambientChromaSpike = Mathf.Max(ambientChromaSpike, tier >= 3 ? 0.72f : 0.56f);
                PlayLocal2D(SfxHeartbeat, tier >= 3 ? 0.78f : 0.64f, pitch: tier >= 3 ? 0.84f : 0.92f);
                PlayLocal2D(SfxCalm, 0.52f, pitch: tier >= 3 ? 0.76f : 0.84f);
            }
            lastMadnessTier = tier;
        }

        void StepAmbientSchizoMadness(UnitViews owner, UnitViews.Entry e, Unit unit, TohnoShikiD d, float udt)
        {
            int stacks = d.NanayaStacks(unit);
            float madness01 = Mathf.Clamp01((stacks - d.Schizophrenia.MinNanayaStacks)
                / Mathf.Max(1f, (float)(d.MaxStacks - d.Schizophrenia.MinNanayaStacks)));
            bool busy = IsHeroBusyWithCombatSkill(unit);
            bool glassesOff = TohnoShikiCombo.IsActive(unit);

            // Distinct Glasses-ON vs Glasses-OFF Fuyuki perception:
            // - With glasses ON, Aoko's lenses suppress the world-space red Lines of Death, leaving Fuyuki in cold,
            //   alienating derealization (50->99) + peripheral spectacle stress fractures (80+) + rare involuntary leaks (85+).
            // - With glasses OFF, derealization amplifies Mystic Eyes into predatory noir + phantom death-point clusters.
            ApplyBaseRouteAtmosphere(unit, d, busy);

            if (!busy)
            {
                float microWave = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(schizoPulseClock * 6.7f) * Mathf.Sin(schizoPulseClock * 1.9f)), 4f);
                if (!glassesOff)
                {
                    if (ambientLinesLeakRemaining > 0f && stacks >= 85)
                    {
                        float leakFade = Mathf.Clamp01(ambientLinesLeakRemaining / 0.24f);
                        SchizoVisionBlend = 0.28f * leakFade;
                        SchizoVisionStrain = 0.34f * leakFade;
                    }
                    if (stacks >= 85)
                        SchizoChromaticShift = 0.14f + 0.22f * microWave;
                    else if (stacks >= 72)
                        SchizoChromaticShift = 0.08f + 0.14f * microWave;
                    else if (stacks >= 62)
                        SchizoChromaticShift = 0.04f + 0.06f * microWave;
                }
                else if (stacks >= 80)
                {
                    SchizoVisionStrain = Mathf.Max(SchizoVisionStrain, 0.24f + 0.22f * madness01);
                    SchizoChromaticShift = 0.04f + 0.08f * microWave;
                }
            }

            if (ambientChromaSpike > SchizoChromaticShift)
                SchizoChromaticShift = Mathf.Clamp01(busy ? ambientChromaSpike * 0.45f : ambientChromaSpike);
        }

        void UpdateSchizoVisionEffect(Simulation drawnWorld, TohnoSchizophreniaState s)
        {
            // Organic double-beat madness pulse (never static flat tint).
            float p1 = 0.5f + 0.5f * Mathf.Sin(schizoPulseClock * 4.6f);
            float p2 = 0.5f + 0.5f * Mathf.Sin(schizoPulseClock * 9.2f - 0.8f);
            float throb = 0.78f + 0.16f * p1 + 0.06f * p2;

            switch (s.ActiveKind)
            {
                case TohnoSchizoKind.PhantomNanaya:
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                    if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
                    {
                        SchizoVisionBlend = Mathf.Lerp(0.58f, 0.90f, u) * throb;
                        SchizoVisionStrain = Mathf.Lerp(0.62f, 0.82f, u);
                    }
                    else if (s.SubPhase == TohnoSchizoSubPhase.FieldQte)
                    {
                        SchizoVisionBlend = 0.96f * throb;
                        SchizoVisionStrain = 0.92f;
                    }
                    else
                    {
                        bool won = s.QteLastJudge == QteJudge.Perfect || s.QteLastJudge == QteJudge.Good;
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoVisionBlend = (won ? 0.55f : 0.95f) * fade;
                        SchizoVisionStrain = (won ? 0.40f : 0.95f) * fade;
                    }
                    break;
                }

                case TohnoSchizoKind.AllyParanoia:
                {
                    var ally = drawnWorld?.GetUnit(s.TargetUnitId);
                    if (ally != null && ally.IsAlive && s.SubPhase == TohnoSchizoSubPhase.Active)
                    {
                        float p = Mathf.Clamp01(s.Accumulator / Math.Max(0.1f, s.AllyParanoiaTickInterval));
                        SchizoVisionBlend = (0.72f + 0.28f * p) * throb;
                        SchizoVisionStrain = 0.76f + 0.24f * p;
                    }
                    break;
                }

                case TohnoSchizoKind.Chairs:
                {
                    if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    {
                        float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoVisionBlend = 0.94f * fade * throb;
                        SchizoVisionStrain = 0.92f * fade;
                        SchizoChromaticShift = 0.72f * fade;
                    }
                    else if (!s.CombatPaused)
                    {
                        float cs = Mathf.Clamp01(s.SecondaryAccum);
                        float stackRatio = s.ChairMaxStacks > 0
                            ? Mathf.Clamp01(s.StacksDeltaCount / (float)s.ChairMaxStacks)
                            : 0f;
                        SchizoVisionBlend = (0.34f + 0.22f * stackRatio + 0.40f * cs) * throb;
                        SchizoVisionStrain = Mathf.Clamp01(0.42f + 0.22f * stackRatio + 0.36f * cs);
                        if (cs > 0.25f)
                            SchizoChromaticShift = (cs - 0.25f) * (0.14f + 0.22f * stackRatio);
                    }
                    break;
                }

                case TohnoSchizoKind.Heartbeat:
                {
                    if (s.SubPhase == TohnoSchizoSubPhase.Active)
                    {
                        float intensity = Mathf.Clamp01(1f - s.Accumulator);
                        float ramp = Mathf.Clamp01(s.SecondaryAccum * 1.15f);
                        SchizoVisionBlend = ramp * (0.28f + 0.68f * intensity) * throb;
                        SchizoVisionStrain = ramp * (0.35f + 0.62f * intensity);
                    }
                    break;
                }

                case TohnoSchizoKind.FakeGank:
                {
                    // Zero crimson tell while approaching or lunging so Fake Gank looks 100% real!
                    // Reveal schizophrenia distortion ONLY on Aftermath shatter.
                    if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    {
                        float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoVisionBlend = (s.FakeGankBaited ? 0.78f : 0.26f) * fade * throb;
                        SchizoVisionStrain = (s.FakeGankBaited ? 0.85f : 0.22f) * fade;
                    }
                    break;
                }

                case TohnoSchizoKind.SkillObsession:
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                    if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
                    {
                        SchizoVisionBlend = Mathf.Lerp(0.28f, 0.56f, u) * throb;
                        SchizoVisionStrain = Mathf.Lerp(0.30f, 0.55f, u);
                    }
                    else if (s.SubPhase == TohnoSchizoSubPhase.Active)
                    {
                        SchizoVisionBlend = 0.80f * throb;
                        SchizoVisionStrain = 0.78f;
                    }
                    else if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    {
                        bool failed = s.StacksDeltaCount > 0;
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoVisionBlend = (failed ? 0.92f : 0.34f) * fade * throb;
                        SchizoVisionStrain = (failed ? 0.90f : 0.25f) * fade;
                    }
                    break;
                }

                case TohnoSchizoKind.MirrorControls:
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                    if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
                    {
                        SchizoChromaticShift = Mathf.Lerp(0.24f, 0.56f, u) * throb;
                        SchizoVisionBlend = Mathf.Lerp(0.18f, 0.34f, u) * throb;
                        SchizoVisionStrain = Mathf.Lerp(0.22f, 0.44f, u);
                    }
                    else if (s.SubPhase == TohnoSchizoSubPhase.Active)
                    {
                        SchizoChromaticShift = 0.88f + 0.12f * p1;
                        SchizoVisionBlend = 0.44f * throb;
                        SchizoVisionStrain = 0.68f;
                    }
                    else if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    {
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoChromaticShift = fade;
                        SchizoVisionBlend = 0.34f * fade;
                        SchizoVisionStrain = 0.42f * fade;
                    }
                    break;
                }

                case TohnoSchizoKind.SilhouetteGaze:
                {
                    float ramp = s.SilhouetteGazeRampDuration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.SilhouetteGazeRampDuration) : 1f;
                    if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    {
                        float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoVisionBlend = 0.48f * fade;
                        SchizoVisionStrain = 0.56f * fade;
                        SchizoChromaticShift = 0.22f * fade;
                    }
                    else
                    {
                        float awayDuck = s.SilhouetteCamAway ? 0.55f : 1f;
                        SchizoVisionBlend = (0.28f + 0.36f * ramp) * throb * awayDuck;
                        SchizoVisionStrain = (0.44f + 0.40f * ramp) * awayDuck;
                        SchizoChromaticShift = 0.16f * ramp * awayDuck;
                    }
                    break;
                }

                case TohnoSchizoKind.MansionFlashback:
                {
                    float entryChroma = s.Elapsed < 0.45f ? 0.78f * (1f - s.Elapsed / 0.45f) : 0.14f;
                    SchizoVisionBlend = 0.24f * throb;
                    SchizoVisionStrain = 0.46f;
                    SchizoChromaticShift = entryChroma;
                    break;
                }

                case TohnoSchizoKind.BloodEclipse:
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                    float e01 = s.SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                        : (s.SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
                    SchizoBloodEclipse = e01;
                    SchizoVisionStrain = 0.46f * e01 * throb;
                    SchizoChromaticShift = 0.14f * e01;
                    break;
                }

                case TohnoSchizoKind.AnemiaAttack:
                {
                    float a01 = s.SubPhase == TohnoSchizoSubPhase.Active
                        ? Mathf.Clamp01(0.28f + 0.72f * Mathf.Clamp01(s.Elapsed / 0.85f))
                        : (s.Duration > 1e-4f ? Mathf.Clamp01(1f - s.Elapsed / s.Duration) * 0.6f : 0f);
                    SchizoAnemia = a01;
                    SchizoVisionStrain = 0.50f * a01 * throb;
                    SchizoChromaticShift = 0.16f * a01;
                    break;
                }

                case TohnoSchizoKind.StreetBlackout:
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                    float bo = s.SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                        : (s.SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
                    SchizoVisionStrain = 0.42f * bo * throb;
                    SchizoChromaticShift = s.SubPhase == TohnoSchizoSubPhase.Telegraph ? (0.34f * (1f - u)) : (0.10f * bo);
                    break;
                }

                case TohnoSchizoKind.HostileAllies:
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                    if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
                    {
                        SchizoVisionBlend = Mathf.Lerp(0.18f, 0.42f, u) * throb;
                        SchizoVisionStrain = Mathf.Lerp(0.24f, 0.52f, u);
                        SchizoChromaticShift = s.Elapsed < 0.30f ? 0.42f * (1f - s.Elapsed / 0.30f) : (0.12f * u);
                    }
                    else if (s.SubPhase == TohnoSchizoSubPhase.Active)
                    {
                        SchizoVisionBlend = 0.48f * throb;
                        SchizoVisionStrain = 0.62f * throb;
                        SchizoChromaticShift = s.Elapsed < 0.30f ? 0.56f * (1f - s.Elapsed / 0.30f) : 0.14f;
                    }
                    else
                    {
                        float fade = 1f - Mathf.SmoothStep(0f, 1f, u);
                        SchizoVisionBlend = 0.48f * fade * throb;
                        SchizoVisionStrain = 0.62f * fade * throb;
                        SchizoChromaticShift = 0.14f * fade;
                    }
                    break;
                }
            }
        }

        public bool OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own)
        {
            if (ev.SecondaryId == TohnoShikiD.CueSchizoRouteEnter)
            {
                OnSchizoRouteEnter(owner, e, unit, own);
                return true;
            }
            bool isSchizoCue = ev.SecondaryId == TohnoShikiD.CueSchizoQtePartialWin
                || ev.SecondaryId == TohnoShikiD.CueSchizoBigBobSpawn
                || (ev.SecondaryId >= TohnoShikiD.CueSchizoStart && ev.SecondaryId <= TohnoShikiD.CueSchizoPulse);
            if (!isSchizoCue)
                return false;
            if (!own || unit == null)
                return true; // Strictly private to local Tohno!

            var d = TohnoShikiD.Of(unit);
            if (d != null && d.MansionEventReached)
                return true;
            var activeKind = d != null ? d.Schizophrenia.ActiveKind : TohnoSchizoKind.None;
            var cueWorld = ev.Position != default ? WorldScale.ToWorld(ev.Position) : WorldScale.ToWorld(unit.Position);
            var heroWorld = WorldScale.ToWorld(unit.Position);
            var fwdRot = FacingRot(unit);

            switch (ev.SecondaryId)
            {
                case TohnoShikiD.CueSchizoStart:
                    // FakeGank must NEVER leak a shockwave, heartbeat, or flash on spawn — it enters from FoW like a real hero!
                    if (activeKind == TohnoSchizoKind.FakeGank)
                        break;
                    // Unleash an expanding crimson Death-Lines shockwave on every Schizophrenia proc!
                    TriggerVisionShock(0.95f);
                    if (activeKind == TohnoSchizoKind.PhantomNanaya)
                    {
                        bool doubleQte = d != null && d.Schizophrenia.QteIsDouble;
                        // Eerie heartbeat thump + Nanaya voice (NO dash sound LTL-SC!).
                        PlayLocal2D(SfxHeartbeat, doubleQte ? 0.94f : 0.85f, pitch: doubleQte ? 0.86f : 0.92f);
                        PlayLocal2D(SfxNanayaVoice, doubleQte ? 0.84f : 0.80f, pitch: 1.00f);
                        if (doubleQte)
                            PlayLocal2D(SfxNanayaTease, 0.44f, pitch: 0.92f);
                        FollowCamera.Shake(doubleQte ? 0.62f : 0.45f, doubleQte ? 0.08f : 0.06f);
                    }
                    else if (activeKind == TohnoSchizoKind.SkillObsession)
                    {
                        PlayLocal2D(SfxHeartbeat, 0.78f, pitch: 0.90f);
                        PlayLocal2D(SfxCalm, 0.64f, pitch: 0.86f);
                        FollowCamera.Shake(0.42f, 0.06f);
                    }
                    else if (activeKind == TohnoSchizoKind.MirrorControls)
                    {
                        PlayLocal2D(SfxHeartbeat, 0.76f, pitch: 0.86f);
                        PlayLocal2D(SfxCalm, 0.64f, pitch: 0.80f);
                        FollowCamera.Shake(0.38f, 0.06f);
                    }
                    else if (activeKind == TohnoSchizoKind.SilhouetteGaze)
                    {
                        PlayLocal2D(SfxHeartbeat, 0.78f, pitch: 0.82f);
                        PlayLocal2D(SfxCalm, 0.58f, pitch: 0.70f);
                        FollowCamera.Shake(0.36f, 0.06f);
                    }
                    else if (activeKind == TohnoSchizoKind.MansionFlashback)
                    {
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.82f);
                        GameHud.TriggerScreenFlash(new Color(0.02f, 0.01f, 0.05f, 0.76f), new Color(0.14f, 0.02f, 0.06f, 0f), 0.28f);
                        PlayLocal2D(SfxIllusionShatter, 0.72f, pitch: 0.84f);
                        PlayLocal2D(SfxHeartbeat, 0.76f, pitch: 0.80f);
                        FollowCamera.Shake(0.65f, 0.10f);
                    }
                    else if (activeKind == TohnoSchizoKind.BloodEclipse)
                    {
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.74f);
                        GameHud.TriggerScreenFlash(new Color(0.28f, 0.01f, 0.04f, 0.56f), new Color(0.04f, 0.004f, 0.012f, 0f), 0.34f);
                        PlayLocal2D(SfxIllusionShatter, 0.66f, pitch: 0.74f);
                        PlayLocal2D(SfxHeartbeat, 0.80f, pitch: 0.78f);
                        FollowCamera.Shake(0.55f, 0.09f);
                    }
                    else if (activeKind == TohnoSchizoKind.AnemiaAttack)
                    {
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.52f);
                        GameHud.TriggerScreenFlash(new Color(0.82f, 0.86f, 0.94f, 0.36f), new Color(0.02f, 0.02f, 0.05f, 0f), 0.28f);
                        PlayLocal2D(SfxHeartbeat, 0.82f, pitch: 0.82f);
                        PlayLocal2D(SfxCalm, 0.56f, pitch: 0.70f);
                        FollowCamera.Shake(0.40f, 0.08f);
                    }
                    else if (activeKind == TohnoSchizoKind.StreetBlackout)
                    {
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.62f);
                        GameHud.TriggerScreenFlash(new Color(0.015f, 0.020f, 0.045f, 0.68f), new Color(0.96f, 0.76f, 0.32f, 0f), 0.32f);
                        PlayLocal2D(SfxHeavySlam, 0.56f, pitch: 0.62f);
                        PlayLocal2D(SfxHeartbeat, 0.72f, pitch: 0.78f);
                        FollowCamera.Shake(0.60f, 0.09f);
                    }
                    else if (activeKind == TohnoSchizoKind.Chairs)
                    {
                        PlayLocal2DClip(EnsureWoodCreakClip(), 0.62f, pitch: 0.86f);
                        PlayLocal2D(SfxHeartbeat, 0.72f, pitch: 0.86f);
                        PlayLocal2D(SfxCalm, 0.48f, pitch: 0.78f);
                        FollowCamera.Shake(0.45f, 0.08f);
                    }
                    else if (activeKind == TohnoSchizoKind.HostileAllies)
                    {
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.68f);
                        GameHud.TriggerScreenFlash(new Color(0.86f, 0.04f, 0.12f, 0.30f), new Color(0.10f, 0.005f, 0.02f, 0f), 0.24f);
                        PlayLocal2D(SfxHeartbeat, 0.84f, pitch: 0.84f);
                        PlayLocal2D(SfxNanayaVoice, 0.64f, pitch: 0.94f);
                        FollowCamera.Shake(0.55f, 0.08f);
                    }
                    else
                    {
                        PlayLocal2D(SfxHeartbeat, 0.72f, pitch: 0.88f);
                        PlayLocal2D(SfxCalm, 0.56f, pitch: 0.94f);
                    }
                    break;

                case TohnoShikiD.CueSchizoPulse:
                    TriggerVisionShock(0.82f);
                    if (activeKind == TohnoSchizoKind.Chairs)
                    {
                        float stackRatio = d != null && d.Schizophrenia.ChairMaxStacks > 0
                            ? Mathf.Clamp01(d.Schizophrenia.StacksDeltaCount / (float)d.Schizophrenia.ChairMaxStacks)
                            : 0f;
                        PlayLocal2DClip(EnsureWoodCreakClip(), 0.68f, pitch: 0.94f + stackRatio * 0.24f);
                        PlayLocal2D(SfxHeartbeat, 0.76f, pitch: 1.00f + stackRatio * 0.16f);
                        SpawnLocalMdx(owner, unit, MdxDeathLineRed, cueWorld + Vector3.up * 0.90f, fwdRot * Quaternion.Euler(0f, 0f, -18f), 0.92f + 0.22f * stackRatio, 0.30f, destroyImmediate: true);
                        FollowCamera.Shake(0.45f + 0.35f * stackRatio, 0.06f);
                    }
                    else if (activeKind == TohnoSchizoKind.AllyParanoia)
                    {
                        // Crimson Death-Line fracture burst right on the disguised ally!
                        PlayLocal2D(SfxHeartbeat, 0.78f, pitch: 1.06f);
                        SpawnLocalMdx(owner, unit, MdxDeathLineRed, cueWorld + Vector3.up * 1.05f, fwdRot * Quaternion.Euler(0f, 0f, -22f), 1.05f, 0.30f, destroyImmediate: true);
                        FollowCamera.Shake(0.45f, 0.06f);
                    }
                    else if (activeKind == TohnoSchizoKind.MirrorControls)
                    {
                        // Crisp violet-crimson snap as the 1 s warning finishes and movement inversion engages.
                        GameHud.TriggerScreenFlash(new Color(0.68f, 0.10f, 0.88f, 0.24f), new Color(0.22f, 0.02f, 0.18f, 0f), 0.16f);
                        PlayLocal2D(SfxIllusionShatter, 0.56f, pitch: 1.14f);
                        FollowCamera.Shake(0.65f, 0.08f);
                    }
                    else if (activeKind == TohnoSchizoKind.SkillObsession)
                    {
                        // Sharp lock-in snap as the 1.0 s grace period ends and pressing any skill becomes fatal!
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.58f);
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.08f, 0.18f, 0.24f), new Color(0.16f, 0.01f, 0.04f, 0f), 0.14f);
                        PlayLocal2D(SfxParrySlice, 0.52f, pitch: 1.24f);
                        PlayLocal2D(SfxHeartbeat, 0.80f, pitch: 1.08f);
                        FollowCamera.Shake(0.55f, 0.07f);
                    }
                    else if (activeKind == TohnoSchizoKind.StreetBlackout)
                    {
                        // Final blackout lock-in pulse as all surrounding streetlights extinguish.
                        GameHud.TriggerScreenFlash(new Color(0.01f, 0.012f, 0.028f, 0.45f), new Color(0f, 0f, 0f, 0f), 0.18f);
                        PlayLocal2D(SfxHeavySlam, 0.40f, pitch: 0.58f);
                        FollowCamera.Shake(0.38f, 0.07f);
                    }
                    else if (activeKind == TohnoSchizoKind.SilhouetteGaze)
                    {
                        PlayLocal2D(SfxHeartbeat, 0.82f, pitch: 1.08f);
                        FollowCamera.Shake(0.50f, 0.07f);
                    }
                    else if (activeKind == TohnoSchizoKind.HostileAllies)
                    {
                        bool lockIn = d != null && d.Schizophrenia.StacksDeltaCount == 0 && d.Schizophrenia.Elapsed <= 0.10f;
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.64f);
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.06f, 0.14f, 0.24f), new Color(0.12f, 0f, 0.03f, 0f), 0.16f);
                        PlayLocal2D(SfxHeartbeat, 0.82f, pitch: 1.08f);
                        if (lockIn)
                        {
                            PlayLocal2D(SfxParrySlice, 0.54f, pitch: 1.18f);
                        }
                        else
                        {
                            SpawnLocalMdx(owner, unit, MdxDeathLineRed, cueWorld + Vector3.up * 1.05f, fwdRot * Quaternion.Euler(0f, 0f, -24f), 1.12f, 0.32f, destroyImmediate: true);
                        }
                        FollowCamera.Shake(0.58f, 0.07f);
                    }
                    else
                    {
                        PlayLocal2D(SfxHeartbeat, 0.74f, pitch: 1.04f);
                        FollowCamera.Shake(0.45f, 0.06f);
                    }
                    break;

                case TohnoShikiD.CueSchizoBigBobSpawn:
                    OnBigBobSpawnOmen(owner, e, unit, cueWorld, fwdRot);
                    break;

                case TohnoShikiD.CueSchizoQtePartialWin:
                    if (d != null && activeKind == TohnoSchizoKind.PhantomNanaya)
                        phantomNanayaView.OnParryCue(this, owner, e, unit, d.Schizophrenia, ev.Position, isFinalWin: false);
                    break;

                case TohnoShikiD.CueSchizoQteWin:
                {
                    if (activeKind == TohnoSchizoKind.FakeGank)
                    {
                        // Tohno saw through the fake ambush calmly: crisp illusion shatter + mental dispel chime.
                        PlayLocal2D(SfxIllusionShatter, 0.44f, pitch: 1.18f);
                        PlayLocal2D(SfxCalm, 0.62f, pitch: 1.06f);
                        FollowCamera.Shake(0.35f, 0.06f);
                        break;
                    }
                    if (activeKind == TohnoSchizoKind.SkillObsession
                        || activeKind == TohnoSchizoKind.MirrorControls
                        || activeKind == TohnoSchizoKind.SilhouetteGaze
                        || activeKind == TohnoSchizoKind.BloodEclipse
                        || activeKind == TohnoSchizoKind.HostileAllies)
                    {
                        PlayLocal2D(SfxCalm, 0.66f, pitch: 1.09f);
                        FollowCamera.Shake(0.25f, 0.05f);
                        break;
                    }
                    if (activeKind == TohnoSchizoKind.AnemiaAttack)
                    {
                        // Removing Aoko's glasses cleanly slices through the anemia haze.
                        GameHud.TriggerScreenFlash(new Color(0.84f, 0.12f, 0.20f, 0.34f), new Color(0.35f, 0.85f, 1.00f, 0f), 0.22f);
                        PlayLocal2D(SfxParrySlice, 0.58f, pitch: 1.12f);
                        PlayLocal2D(SfxCalm, 0.60f, pitch: 1.10f);
                        FollowCamera.Shake(0.32f, 0.06f);
                        break;
                    }
                    if (activeKind == TohnoSchizoKind.StreetBlackout)
                    {
                        bool slicedWithEyes = TohnoShikiCombo.IsActive(unit);
                        if (slicedWithEyes)
                        {
                            GameHud.TriggerScreenFlash(new Color(0.88f, 0.10f, 0.18f, 0.34f), new Color(0.40f, 0.88f, 1.00f, 0f), 0.22f);
                            PlayLocal2D(SfxParrySlice, 0.62f, pitch: 1.12f);
                        }
                        else
                        {
                            GameHud.TriggerScreenFlash(new Color(1.00f, 0.88f, 0.54f, 0.28f), new Color(0.80f, 0.94f, 1.00f, 0f), 0.20f);
                            PlayLocal2D(SfxCalm, 0.68f, pitch: 1.12f);
                        }
                        FollowCamera.Shake(0.30f, 0.05f);
                        break;
                    }
                    if (activeKind == TohnoSchizoKind.MansionFlashback)
                    {
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.68f);
                        GameHud.TriggerScreenFlash(new Color(0.06f, 0.02f, 0.08f, 0.52f), new Color(0.90f, 0.14f, 0.22f, 0f), 0.20f);
                        PlayLocal2D(SfxIllusionShatter, 0.68f, pitch: 1.14f);
                        PlayLocal2D(SfxCalm, 0.56f, pitch: 1.04f);
                        FollowCamera.Shake(0.45f, 0.07f);
                        break;
                    }
                    if (d != null && activeKind == TohnoSchizoKind.PhantomNanaya)
                    {
                        phantomNanayaView.OnParryCue(this, owner, e, unit, d.Schizophrenia, ev.Position, isFinalWin: true);
                    }
                    else
                    {
                        // Heartbeat / Ally Paranoia calm resolution: clean relief sound without bogus sword clash VFX.
                        PlayLocal2D(SfxCalm, 0.70f, pitch: 1.05f);
                    }
                    break;
                }

                case TohnoShikiD.CueSchizoQteFail:
                {
                    TriggerVisionShock(activeKind == TohnoSchizoKind.FakeGank ? 0.90f : 1.00f);
                    if (d != null && activeKind == TohnoSchizoKind.PhantomNanaya)
                    {
                        phantomNanayaView.OnFailCue(this, owner, e, unit, d.Schizophrenia);
                    }
                    else if (activeKind == TohnoSchizoKind.FakeGank)
                    {
                        // Tohno panicked & struck a hallucination: crisp illusion glass shatter + mocking Nanaya taunt.
                        phantomHitStopRemaining = 0.045f;
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.08f, 0.18f, 0.24f), new Color(0.14f, 0f, 0.04f, 0f), 0.15f);
                        PlayLocal2D(SfxIllusionShatter, 0.86f, pitch: 1.00f);
                        PlayLocal2D(SfxNanayaTaunt, 0.74f, pitch: 0.96f);
                        FollowCamera.Shake(0.95f, 0.10f);
                    }
                    else if (activeKind == TohnoSchizoKind.Chairs)
                    {
                        // 10-stack Chairs obsession climax: triple crimson Death-Line burst + wood crack + mocking Nanaya whisper!
                        ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.82f);
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.06f, 0.14f, 0.36f), new Color(0.14f, 0f, 0.04f, 0f), 0.24f);
                        PlayLocal2D(SfxIllusionShatter, 0.86f, pitch: 0.92f);
                        PlayLocal2D(SfxNanayaTease, 0.76f, pitch: 0.94f);
                        PlayLocal2DClip(EnsureWoodCreakClip(), 0.72f, pitch: 1.24f);
                        SpawnLocalMdx(owner, unit, MdxDeathLineRed, cueWorld + Vector3.up * 0.95f, fwdRot * Quaternion.Euler(0f, 0f, -26f), 1.42f, 0.44f, destroyImmediate: true);
                        SpawnLocalMdx(owner, unit, MdxDeathLineRed, cueWorld + Vector3.up * 0.95f, fwdRot * Quaternion.Euler(0f, 90f, 24f), 1.32f, 0.44f, destroyImmediate: true);
                        SpawnLocalMdx(owner, unit, MdxDeathLineRed, cueWorld + Vector3.up * 1.15f, fwdRot * Quaternion.Euler(0f, 45f, -40f), 1.26f, 0.42f, destroyImmediate: true);
                        SpawnLocalMdx(owner, unit, MdxBurst, cueWorld + Vector3.up * 0.25f, Quaternion.identity, 0.88f, 0.34f, destroyImmediate: true);
                        FollowCamera.Shake(1.25f, 0.13f);
                    }
                    else if (activeKind == TohnoSchizoKind.SkillObsession)
                    {
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.08f, 0.18f, 0.28f), new Color(0.14f, 0f, 0.04f, 0f), 0.18f);
                        PlayLocal2D(SfxIllusionShatter, 0.84f, pitch: 0.96f);
                        PlayLocal2D(SfxNanayaTease, 0.78f, pitch: 0.96f);
                        FollowCamera.Shake(0.95f, 0.10f);
                    }
                    else
                    {
                        PlayLocal2D(SfxIllusionShatter, 0.76f, pitch: 0.94f);
                        PlayLocal2D(SfxNanayaTaunt, 0.70f, pitch: 0.96f);
                        FollowCamera.Shake(1.05f, 0.11f);
                    }
                    break;
                }
            }
            return true;
        }

        void StepHeartbeatAudio(float intensity, float udt)
        {
            if (udt <= 0f || intensity <= 0.03f) return;
            EnsureAudioSources();
            if (heartbeatSource == null) return;

            heartbeatTimer -= udt;
            if (heartbeatTimer <= 0f)
            {
                PlayHeartbeatThump(intensity, pitch: 0.94f + 0.08f * intensity);
                TriggerVisionShock(0.45f + 0.55f * intensity);
                heartbeatTimer = Mathf.Lerp(1.12f, 0.54f, intensity);
                FollowCamera.Shake(0.38f * intensity, 0.07f);
            }
        }

        void PlayHeartbeatThump(float intensity, float pitch)
        {
            var clip = UnitViews.LoadClip(SfxHeartbeat);
            if (clip == null || heartbeatSource == null) return;
            heartbeatSource.pitch = pitch;
            float vol = GameSettings.Current.SfxVolume * Mathf.Clamp01(0.35f + 0.65f * intensity);
            heartbeatSource.PlayOneShot(clip, vol);
        }

        internal void PlayLocal2D(string clipPath, float volumeScale, float pitch = 1f)
        {
            EnsureAudioSources();
            var clip = UnitViews.LoadClip(clipPath);
            if (clip == null || heartbeatSource == null) return;
            heartbeatSource.pitch = pitch;
            heartbeatSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        void PlayLocal2DClip(AudioClip clip, float volumeScale, float pitch = 1f)
        {
            if (clip == null) return;
            EnsureAudioSources();
            if (heartbeatSource == null) return;
            heartbeatSource.pitch = pitch;
            heartbeatSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        void PlayLocal2DStinger(AudioClip clip, float volumeScale)
        {
            if (clip == null) return;
            EnsureAudioSources();
            if (stingerSource == null) return;
            stingerSource.pitch = 1f;
            stingerSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        static AudioClip EnsureRouteEnterClip()
        {
            if (sharedRouteEnterClip != null) return sharedRouteEnterClip;
#if UNITY_EDITOR
            if (!ringReloadHooked)
            {
                ringReloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            sharedRouteEnterClip = TohnoVoidAudioSynth.BuildSchizoRouteEnterClip();
            return sharedRouteEnterClip;
        }

        static AudioClip EnsureWoodCreakClip()
        {
            if (sharedWoodCreakClip != null) return sharedWoodCreakClip;
#if UNITY_EDITOR
            if (!ringReloadHooked)
            {
                ringReloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            const int sr = 22050;
            const float dur = 0.42f;
            int n = Mathf.RoundToInt(sr * dur);
            var data = new float[n];
            uint rng = 0x51A7C3D1u;
            float phase1 = 0f;
            float phase2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.08f)) * Mathf.Pow(1f - u, 1.45f);
                // Dry wooden chair stick-slip groan: decelerating creak pulses + hollow wood resonance.
                float slipRate = Mathf.Lerp(46f, 18f, u);
                float slip = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * slipRate * Mathf.PI * 2f)), 3f);
                float f1 = Mathf.Lerp(175f, 92f, u);
                float f2 = Mathf.Lerp(590f, 320f, u);
                phase1 += f1 / sr;
                phase2 += f2 / sr;
                rng = rng * 1664525u + 1013904223u;
                float noise = ((rng >> 16) / 32767.5f) - 1f;
                float crack = u < 0.09f ? noise * (1f - u / 0.09f) * 0.42f : 0f;
                float tone = (Mathf.Sin(phase1 * Mathf.PI * 2f) * 0.65f + Mathf.Sin(phase2 * Mathf.PI * 2f) * 0.35f) * (0.28f + 0.72f * slip);
                data[i] = Mathf.Clamp((tone * 0.85f + crack + noise * 0.06f * slip) * env, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("TohnoChairCreak", n, 1, sr, stream: false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(data, 0);
            sharedWoodCreakClip = clip;
            return clip;
        }

        static AudioClip EnsureHorrorDroneClip()
        {
            if (sharedHorrorDroneClip != null) return sharedHorrorDroneClip;
#if UNITY_EDITOR
            if (!ringReloadHooked)
            {
                ringReloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            sharedHorrorDroneClip = TohnoVoidAudioSynth.BuildAmbientDroneClip();
            return sharedHorrorDroneClip;
        }

        void UpdateMentalDistortionAndDrone(Unit unit, TohnoShikiD d, bool busy, bool activeVision, float udt)
        {
            int stacks = d.NanayaStacks(unit);
            float madness01 = Mathf.Clamp01((stacks - d.Schizophrenia.MinNanayaStacks)
                / Math.Max(1f, (float)(d.MaxStacks - d.Schizophrenia.MinNanayaStacks)));
            bool deceptiveFakeGank = activeVision
                && d.Schizophrenia.ActiveKind == TohnoSchizoKind.FakeGank
                && d.Schizophrenia.SubPhase != TohnoSchizoSubPhase.Aftermath;
            float shockBoost = deceptiveFakeGank
                ? 0f
                : Mathf.Clamp01(ambientChromaSpike) * 0.14f + (activeVision ? 0.08f : 0f);
            float targetDistortion = Mathf.Clamp01(0.10f + 0.90f * madness01 + shockBoost);

            ViewClock.SetMentalDistortion(targetDistortion, udt);
            ownsMentalDistortion = true;

            // Subtle procedural gothic horror sub-drone creeping in past 54 stacks (ducked in combat & during muffle).
            float droneLevel = Mathf.Clamp01((madness01 - 0.08f) / 0.92f);
            float combatDuck = busy ? 0.52f : 1.0f;
            float muffleDuck = Mathf.Lerp(1.0f, 0.35f, ViewClock.EnvironmentMuffle);
            float targetVol = paused
                ? 0f
                : GameSettings.Current.SfxVolume * (0.24f * droneLevel * droneLevel) * combatDuck * muffleDuck;

            if (targetVol <= 0.002f)
            {
                if (horrorDroneSource != null && horrorDroneSource.isPlaying)
                {
                    horrorDroneSource.volume = Mathf.MoveTowards(horrorDroneSource.volume, 0f, udt * 0.45f);
                    if (horrorDroneSource.volume <= 0.001f) horrorDroneSource.Stop();
                }
                return;
            }

            EnsureAudioSources();
            if (horrorDroneSource == null) return;
            var clip = EnsureHorrorDroneClip();
            if (clip == null) return;
            if (horrorDroneSource.clip != clip)
                horrorDroneSource.clip = clip;
            if (!horrorDroneSource.isPlaying)
                horrorDroneSource.Play();

            float breath = 0.88f + 0.12f * Mathf.Sin(schizoPulseClock * 1.05f);
            horrorDroneSource.volume = Mathf.MoveTowards(horrorDroneSource.volume, targetVol * breath, udt * 0.25f);
            float targetPitch = Mathf.Lerp(0.96f, 0.78f, madness01) + Mathf.Sin(schizoPulseClock * 0.67f) * (0.025f * madness01);
            horrorDroneSource.pitch = Mathf.Clamp(targetPitch, 0.70f, 1.02f);
        }

        void ReleaseDistortionIfOwned()
        {
            if (ownsMentalDistortion)
            {
                ViewClock.SetMentalDistortion(0f, -1f);
                ownsMentalDistortion = false;
            }
            if (horrorDroneSource != null && horrorDroneSource.isPlaying)
            {
                horrorDroneSource.Stop();
                horrorDroneSource.volume = 0f;
            }
        }

        void EnsureAudioSources()
        {
            if (audioHost != null) return;
            audioHost = new GameObject("TohnoSchizoAudio") { hideFlags = HideFlags.DontSave };
            heartbeatSource = audioHost.AddComponent<AudioSource>();
            heartbeatSource.playOnAwake = false;
            heartbeatSource.spatialBlend = 0f;
            heartbeatSource.bypassListenerEffects = true;
            heartbeatSource.priority = 24;

            stingerSource = audioHost.AddComponent<AudioSource>();
            stingerSource.playOnAwake = false;
            stingerSource.spatialBlend = 0f;
            stingerSource.bypassListenerEffects = true;
            stingerSource.priority = 8;

            horrorDroneSource = audioHost.AddComponent<AudioSource>();
            horrorDroneSource.playOnAwake = false;
            horrorDroneSource.spatialBlend = 0f;
            horrorDroneSource.loop = true;
            horrorDroneSource.bypassListenerEffects = true;
            horrorDroneSource.priority = 32;
            horrorDroneSource.volume = 0f;
        }

        internal void SetHeroPose(Vector3 basePos, Vector3 offset, Quaternion rot, bool ownsAnim)
        {
            heroPoseBasePos = basePos;
            heroPoseOffset = offset;
            heroPoseRot = rot;
            hasHeroPose = true;
            if (ownsAnim) OwnsHeroAnimation = true;
        }

        internal static bool IsHeroBusyWithCombatSkill(Unit unit) =>
            unit == null || unit.Casting != null || unit.Dash != null || unit.Knockback != null
            || TohnoShikiD.IsAnyOwnSkillInFlightPublic(unit);

        void RestoreHeroPoseIfApplied(UnitViews.Entry e, Unit unit)
        {
            if (!appliedHeroPose) return;
            appliedHeroPose = false;
            if (e?.Transform == null) return;
            var upright = unit != null ? FacingRot(unit) : Quaternion.identity;
            ApplyHeroPosePreservingRing(e, e.Transform.position, upright);
        }

        static void ApplyHeroPosePreservingRing(UnitViews.Entry e, Vector3 worldPos, Quaternion worldRot)
        {
            var ringTr = e.Ring != null ? e.Ring.transform : null;
            Vector3 savedRingPos = default;
            Quaternion savedRingRot = default;
            if (ringTr != null)
            {
                savedRingPos = ringTr.position;
                savedRingRot = ringTr.rotation;
            }
            e.Transform.SetPositionAndRotation(worldPos, worldRot);
            if (ringTr != null)
                ringTr.SetPositionAndRotation(savedRingPos, savedRingRot);
        }

        void ResetFakeGankVisualState()
        {
            fakeGankEngageVisual = null;
            fakeGankWalkClip = null;
            fakeGankWalkSpeedMult = 1f;
            fakeGankWindupClip = null;
            fakeGankDashClip = null;
            fakeGankDashTriggered = false;
            fakeGankShatterSpawned = false;
            fakeGankLastClip = null;
            fakeGankLastClipTime = 0f;
            fakeGankHasRot = false;
        }

        void ResolveFakeGankProfile(Simulation drawnWorld, Unit mimicked, Animation anim)
        {
            fakeGankEngageVisual = null;
            fakeGankWalkClip = mimicked != null
                ? UnitViews.ResolveWalkClip(drawnWorld, mimicked, anim, out fakeGankWalkSpeedMult)
                : null;
            if (string.IsNullOrEmpty(fakeGankWalkClip) || anim == null || anim[fakeGankWalkClip] == null)
            {
                fakeGankWalkClip = TohnoComboCloneRig.PickClip(anim, "walk", "run", "lancer2_walk", "walk_1", "move", "stand");
                fakeGankWalkSpeedMult = 1f;
            }

            AbilityVisual bestDash = null;
            AbilityVisual bestCast = null;
            if (mimicked != null && anim != null)
            {
                var slots = Loadouts.Slots(mimicked.Loadout);
                int check = Mathf.Min(4, slots.Count);
                for (int si = 0; si < check; si++)
                {
                    var av = AbilityVisual.ForSlot(drawnWorld, mimicked, slots[si], out _);
                    if (av == null) continue;
                    bool hasDash = !string.IsNullOrEmpty(av.DashClip) && anim[av.DashClip] != null;
                    bool hasClip = !string.IsNullOrEmpty(av.Clip) && anim[av.Clip] != null;
                    bool clipLooksLikeDash = hasClip && (av.Clip.IndexOf("dash", StringComparison.OrdinalIgnoreCase) >= 0
                        || av.Clip.IndexOf("lunge", StringComparison.OrdinalIgnoreCase) >= 0
                        || av.Clip.IndexOf("charge", StringComparison.OrdinalIgnoreCase) >= 0);
                    if ((hasDash || clipLooksLikeDash) && bestDash == null) bestDash = av;
                    if (hasClip && bestCast == null) bestCast = av;
                }
            }

            fakeGankEngageVisual = bestDash ?? bestCast;
            if (fakeGankEngageVisual != null && anim != null)
            {
                fakeGankWindupClip = !string.IsNullOrEmpty(fakeGankEngageVisual.Clip) && anim[fakeGankEngageVisual.Clip] != null
                    ? fakeGankEngageVisual.Clip
                    : fakeGankEngageVisual.DashClip;
                fakeGankDashClip = !string.IsNullOrEmpty(fakeGankEngageVisual.DashClip) && anim[fakeGankEngageVisual.DashClip] != null
                    ? fakeGankEngageVisual.DashClip
                    : fakeGankWindupClip;
            }
            else
            {
                fakeGankWindupClip = TohnoComboCloneRig.PickClip(anim, "spell_four", "attack_1", "attack", "stand");
                fakeGankDashClip = TohnoComboCloneRig.PickClip(anim, "spell_two", "spell_throw_five", "spell_four", "attack_1", "walk");
            }
        }

        static string ResolveFakeGankFallbackDashSound(string loadout) => loadout switch
        {
            Loadouts.TohnoShiki => SfxDashFallback,
            Loadouts.Hei => "Vespa/vespa_slash_1",
            Loadouts.LeiHeng => "LeiHeng/Sfx/eomcapo_1_1-0",
            Loadouts.Valencina => "Valencina/Sfx/thumbfather_2_2-1",
            Loadouts.MetalBat => "MetalBat/Sfx/mb_sfx_dash_wind",
            Loadouts.Billy => "Billy/billy_jump",
            Loadouts.Ricardo => "Ricardo/Sfx/ricardo_1_1",
            Loadouts.Bruno => "Bruno/Sfx/S_5bct_zipper1",
            Loadouts.Kira => "Kira/Sfx/S_flash1",
            _ => SfxDashFallback,
        };

        void StepFakeGankVisual(UnitViews owner, Simulation drawnWorld, Unit unit, TohnoSchizophreniaState s, float dt)
        {
            var mimicked = s.TargetUnitId >= 0 ? drawnWorld?.GetUnit(s.TargetUnitId) : null;
            string desiredLoadout = mimicked != null ? mimicked.Loadout : Loadouts.TohnoShiki;

            if (phantomRig == null || phantomRigKind != TohnoSchizoKind.FakeGank || phantomRigLoadout != desiredLoadout)
            {
                DestroyPhantomRig();
                ResetFakeGankVisualState();
                var prefab = mimicked != null
                    ? owner?.ResolveHeroPrefab(desiredLoadout)
                    : owner?.ResolveTohnoShikiModel(1);
                if (prefab == null) prefab = owner?.ResolveTohnoShikiModel(1);
                if (prefab == null) return;
                phantomRig = TohnoComboCloneRig.Spawn(prefab, "TohnoSchizoFakeGank", isTohnoCaster: false);
                phantomRigKind = TohnoSchizoKind.FakeGank;
                phantomRigLoadout = desiredLoadout;
                phantomRigPrefab = prefab;
                phantomAnimClock = 0f;
                ResolveFakeGankProfile(drawnWorld, mimicked, phantomRig?.Anim);
            }
            if (phantomRig?.Root == null) return;

            phantomAnimClock += dt;
            var worldPos = WorldScale.ToWorld(s.AnchorPos);
            var heroPos = WorldScale.ToWorld(unit.Position);
            var toHero = heroPos - worldPos;
            toHero.y = 0f;

            Vector3 desiredFwd = s.SubPhase == TohnoSchizoSubPhase.Active && s.FakeGankFacing.LengthSquared() > 1e-4f
                ? new Vector3(s.FakeGankFacing.X, 0f, s.FakeGankFacing.Y).normalized
                : (toHero.sqrMagnitude > 1e-4f ? toHero.normalized : Vector3.forward);
            var targetRot = Quaternion.LookRotation(desiredFwd, Vector3.up);
            if (!fakeGankHasRot)
            {
                fakeGankSmoothedRot = targetRot;
                fakeGankHasRot = true;
            }
            else if (dt > 0f)
            {
                fakeGankSmoothedRot = Quaternion.Slerp(fakeGankSmoothedRot, targetRot, Mathf.Clamp01(dt * 16f));
            }
            var rot = fakeGankSmoothedRot;

            // Respect real Fog of War while approaching/lunging: completely hidden until crossing into Tohno's sight!
            if (s.SubPhase != TohnoSchizoSubPhase.Aftermath && !s.FakeGankInSight)
            {
                phantomRig.SetOpaqueSolid(false);
                HideFakeRing();
                lastPhantomSubPhase = s.SubPhase;
                return;
            }

            if (s.SubPhase == TohnoSchizoSubPhase.Active)
            {
                // 100% solid, lit, shadow-casting enemy hero sprinting with its exact real walk animation & ring!
                fakeGankDashTriggered = false;
                fakeGankShatterSpawned = false;
                string clip = fakeGankWalkClip;
                var st = !string.IsNullOrEmpty(clip) ? phantomRig.Anim[clip] : null;
                float len = st != null && st.length > 0.05f ? st.length : 0.75f;
                float runSpeed = mimicked != null && mimicked.CurrentMoveSpeed > 120f
                    ? Mathf.Clamp(mimicked.CurrentMoveSpeed, 320f, 520f)
                    : s.FakeGankSpeed;
                float walkRate = Mathf.Clamp((runSpeed / 320f) * fakeGankWalkSpeedMult, 0.85f, 1.85f);
                float clipTime = (phantomAnimClock * walkRate) % len;
                fakeGankLastClip = clip;
                fakeGankLastClipTime = clipTime;

                phantomRig.Root.transform.SetPositionAndRotation(worldPos, rot);
                phantomRig.Sample(clip, clipTime);
                phantomRig.SetOpaqueSolid(true);
                ShowFakeEnemyRing(worldPos, 1f);
                lastPhantomSubPhase = s.SubPhase;
                return;
            }

            if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                // Real-looking hero engage feint: authentic cast windup (0..36%) -> explosive gap-closer dash (36..100%)!
                fakeGankShatterSpawned = false;
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                float windupDur = s.Duration * 0.36f;
                string clip;
                float clipTime;

                if (lastPhantomSubPhase != TohnoSchizoSubPhase.Telegraph)
                {
                    fakeGankDashTriggered = false;
                    string castSfx = fakeGankEngageVisual?.CastSound;
                    if (!string.IsNullOrEmpty(castSfx))
                        owner?.PlayPositionalSound(castSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.92f, minDist: 16f, maxDist: 95f);
                }

                if (u < 0.36f)
                {
                    clip = fakeGankWindupClip;
                    float rate = fakeGankEngageVisual != null && fakeGankEngageVisual.Rate > 0.05f ? fakeGankEngageVisual.Rate : 1.15f;
                    var st = !string.IsNullOrEmpty(clip) ? phantomRig.Anim[clip] : null;
                    float maxT = st != null && st.length > 0.02f ? st.length - 0.01f : 0.40f;
                    clipTime = Mathf.Clamp(s.Elapsed * rate, 0f, maxT);
                }
                else
                {
                    if (!fakeGankDashTriggered)
                    {
                        fakeGankDashTriggered = true;
                        string dashSfx = !string.IsNullOrEmpty(fakeGankEngageVisual?.DashSound)
                            ? fakeGankEngageVisual.DashSound
                            : (!string.IsNullOrEmpty(fakeGankEngageVisual?.ExecuteSound)
                                ? fakeGankEngageVisual.ExecuteSound
                                : ResolveFakeGankFallbackDashSound(desiredLoadout));
                        if (!string.IsNullOrEmpty(dashSfx))
                            owner?.PlayPositionalSound(dashSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 0.95f, minDist: 18f, maxDist: 100f);

                        if (!string.IsNullOrEmpty(fakeGankEngageVisual?.Effect))
                        {
                            var fxPos = worldPos + desiredFwd * (fakeGankEngageVisual.EffectAhead * WorldScale.MetersPerUnit);
                            owner?.SpawnTimed(fakeGankEngageVisual.Effect, unit, -1, null, 0.65f, fxPos, rot, destroyImmediate: false);
                        }
                        // Deliberately NO synthetic Tohno MDX glint/ring or generic afterimages here:
                        // any foreign VFX on another hero immediately exposes FakeGank as a hallucination!
                    }

                    clip = fakeGankDashClip;
                    float dashElapsed = Mathf.Max(0f, s.Elapsed - windupDur);
                    float dashRate = fakeGankEngageVisual != null && fakeGankEngageVisual.DashRate > 0.05f
                        ? fakeGankEngageVisual.DashRate
                        : (fakeGankEngageVisual != null && fakeGankEngageVisual.Rate > 0.05f ? fakeGankEngageVisual.Rate : 1.35f);
                    float startOffset = 0f;
                    if (fakeGankEngageVisual != null)
                    {
                        if (fakeGankEngageVisual.DashContinuesClip && clip == fakeGankWindupClip)
                            startOffset = windupDur * Mathf.Max(0.1f, fakeGankEngageVisual.Rate);
                        if (fakeGankEngageVisual.DashMinStartTime > startOffset)
                            startOffset = fakeGankEngageVisual.DashMinStartTime;
                    }
                    var st = !string.IsNullOrEmpty(clip) ? phantomRig.Anim[clip] : null;
                    float maxT = st != null && st.length > 0.02f ? st.length - 0.01f : 0.45f;
                    clipTime = Mathf.Clamp(startOffset + dashElapsed * dashRate, 0f, maxT);
                    if (fakeGankEngageVisual != null && fakeGankEngageVisual.DashFreezeAt >= 0f)
                        clipTime = Mathf.Min(clipTime, fakeGankEngageVisual.DashFreezeAt);
                }

                fakeGankLastClip = clip;
                fakeGankLastClipTime = clipTime;
                phantomRig.Root.transform.SetPositionAndRotation(worldPos, rot);
                phantomRig.Sample(clip, clipTime);
                phantomRig.SetOpaqueSolid(true);
                ShowFakeEnemyRing(worldPos, 1f);
                lastPhantomSubPhase = s.SubPhase;
                return;
            }

            // Aftermath: visceral schizophrenia glitch-shatter!
            HideFakeRing();
            float afterU = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
            string shatterClip = !string.IsNullOrEmpty(fakeGankLastClip)
                ? fakeGankLastClip
                : TohnoComboCloneRig.PickClip(phantomRig.Anim, "attack_1", "attack", "walk", "stand");
            float shatterTime = fakeGankLastClipTime;
            var right = rot * Vector3.right;
            var fwd = rot * Vector3.forward;

            if (!fakeGankShatterSpawned)
            {
                fakeGankShatterSpawned = true;
                bool baited = s.FakeGankBaited;
                ambientChromaSpike = Mathf.Max(ambientChromaSpike, baited ? 0.86f : 0.46f);
                // 3-way RGB chromatic schizophrenia tear: cyan left, crimson right, dark-crimson core recoil!
                float splitLife = baited ? 0.52f : 0.40f;
                float splitAlpha = baited ? 0.74f : 0.56f;
                if (phantomRigPrefab != null)
                {
                    SpawnAfterimage(phantomRigPrefab, worldPos + right * 0.26f, rot, shatterClip, shatterTime,
                        new Color(1.00f, 0.22f, 0.32f, 1f), new Color(0.98f, 0.06f, 0.16f, 1f), splitLife, splitAlpha, velocity: right * 2.05f - fwd * 0.75f);
                    SpawnAfterimage(phantomRigPrefab, worldPos - right * 0.26f, rot, shatterClip, shatterTime,
                        baited ? new Color(0.55f, 0.86f, 1.00f, 1f) : new Color(0.68f, 0.72f, 0.86f, 1f),
                        baited ? new Color(0.28f, 0.64f, 0.96f, 1f) : new Color(0.36f, 0.18f, 0.28f, 1f), splitLife * 0.92f, splitAlpha * 0.92f, velocity: -right * 2.05f - fwd * 0.75f);
                    SpawnAfterimage(phantomRigPrefab, worldPos - fwd * 0.22f, rot, shatterClip, shatterTime,
                        new Color(0.18f, 0.04f, 0.08f, 1f), new Color(0.88f, 0.04f, 0.12f, 1f), splitLife * 1.05f, splitAlpha * 0.84f, velocity: -fwd * 1.85f);
                }
                if (baited)
                {
                    SpawnLocalMdx(owner, unit, MdxDeathLineRed, worldPos + Vector3.up * 1.12f, rot * Quaternion.Euler(0f, 0f, -26f), 1.48f, 0.44f, destroyImmediate: true);
                    SpawnLocalMdx(owner, unit, MdxDeathLineRed, worldPos + Vector3.up * 0.96f, rot * Quaternion.Euler(0f, 24f, 22f), 1.28f, 0.40f, destroyImmediate: true);
                    SpawnLocalMdx(owner, unit, MdxDeathLineRed, worldPos + Vector3.up * 1.24f, rot * Quaternion.Euler(0f, -34f, 52f), 1.18f, 0.38f, destroyImmediate: true);
                    var burst = SpawnLocalMdx(owner, unit, MdxBurst, worldPos + Vector3.up * 0.92f, rot * Quaternion.Euler(-90f, 0f, 0f), 0.92f, 0.32f, destroyImmediate: true);
                    burst?.SetTint(DangerGlintTint);
                }
                else
                {
                    SpawnLocalMdx(owner, unit, MdxDeathLineRed, worldPos + Vector3.up * 1.04f, rot * Quaternion.Euler(0f, 0f, 16f), 1.08f, 0.34f, destroyImmediate: true);
                    SpawnLocalMdx(owner, unit, MdxDeathLineRed, worldPos + Vector3.up * 0.94f, rot * Quaternion.Euler(0f, 40f, -22f), 0.96f, 0.32f, destroyImmediate: true);
                }
            }

            // High-frequency horizontal static glitch jitter + rapid shutter flicker before dissolving to nothing.
            float jitterPhase = s.Elapsed * 55f;
            float jitterMag = afterU < 0.32f ? (1f - afterU / 0.32f) * 0.16f : 0f;
            float jitterSign = Mathf.Sin(jitterPhase) >= 0f ? 1f : -1f;
            var shatterPos = worldPos + right * (jitterSign * jitterMag) - fwd * (afterU * 0.42f);
            float flicker = afterU < 0.28f
                ? ((Mathf.FloorToInt(s.Elapsed * 36f) & 1) == 0 ? 0.88f : 0.28f)
                : Mathf.Lerp(0.76f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((afterU - 0.28f) / 0.72f)));
            Color shatterTint = s.FakeGankBaited
                ? Color.Lerp(Color.white, new Color(0.95f, 0.20f, 0.28f, 1f), Mathf.Clamp01(afterU * 1.6f))
                : Color.Lerp(new Color(0.86f, 0.82f, 0.86f, 1f), new Color(0.32f, 0.24f, 0.28f, 1f), afterU);
            Color shatterGlow = s.FakeGankBaited
                ? new Color(0.92f, 0.08f, 0.16f, 1f)
                : new Color(0.36f, 0.10f, 0.16f, 1f);

            phantomRig.Root.transform.SetPositionAndRotation(shatterPos, rot);
            phantomRig.Sample(shatterClip, shatterTime);
            phantomRig.SetTintedAlpha(flicker, shatterTint, shatterGlow);
            lastPhantomSubPhase = s.SubPhase;
        }

        internal void SpawnAfterimage(GameObject prefab, Vector3 pos, Quaternion rot, string clip, float clipTime, Color tint, Color glow, float lifetime, float startAlpha = 0.52f, Vector3 velocity = default)
        {
            int idx = afterimageCursor++ % MaxAfterimages;
            var slot = afterimages[idx] ??= new AfterimageSlot();
            if (slot.Rig == null || slot.Prefab != prefab)
            {
                slot.Rig?.DestroyRig();
                slot.Rig = TohnoComboCloneRig.Spawn(prefab, $"TohnoSchizoAfterimage_{idx}", isTohnoCaster: false);
                slot.Prefab = prefab;
            }
            if (slot.Rig?.Root == null) return;
            slot.Rig.Root.SetActive(true);
            slot.Rig.Root.transform.SetPositionAndRotation(pos, rot);
            slot.Rig.Sample(clip, clipTime);
            slot.Tint = tint;
            slot.Glow = glow;
            slot.StartAlpha = startAlpha;
            slot.Age = 0f;
            slot.Lifetime = Mathf.Max(0.1f, lifetime);
            slot.Velocity = velocity;
            slot.Active = true;
            slot.Rig.SetTintedAlpha(startAlpha, tint, glow);
        }

        void StepAfterimages(float udt)
        {
            for (int i = 0; i < afterimages.Length; i++)
            {
                var slot = afterimages[i];
                if (slot == null || !slot.Active || slot.Rig?.Root == null) continue;
                slot.Age += udt;
                if (slot.Age >= slot.Lifetime)
                {
                    slot.Active = false;
                    slot.Rig.Root.SetActive(false);
                    continue;
                }
                if (slot.Velocity.sqrMagnitude > 1e-5f && udt > 0f)
                {
                    float damp = Mathf.Clamp01(1f - slot.Age / slot.Lifetime);
                    slot.Rig.Root.transform.position += slot.Velocity * (udt * damp);
                }
                float t = 1f - slot.Age / slot.Lifetime;
                slot.Rig.SetTintedAlpha(slot.StartAlpha * t * t, slot.Tint, slot.Glow);
            }
        }

        void DestroyAfterimages()
        {
            for (int i = 0; i < afterimages.Length; i++)
            {
                var slot = afterimages[i];
                if (slot == null) continue;
                slot.Active = false;
                slot.Prefab = null;
                slot.Velocity = Vector3.zero;
                if (slot.Rig != null)
                {
                    slot.Rig.DestroyRig();
                    slot.Rig = null;
                }
            }
        }

        void ShowFakeEnemyRing(Vector3 worldPos, float alpha)
        {
            if (!GameSettings.Current.SelectionRings || alpha <= 0.01f)
            {
                HideFakeRing();
                return;
            }
            EnsureFakeRing();
            if (fakeRingGo == null || fakeRingRenderer == null) return;
            if (!fakeRingGo.activeSelf) fakeRingGo.SetActive(true);

            // Match UnitViews.PlaceSelectionRing slope-conforming ground hug and exact enemy red palette.
            const float diameter = 1.28f;
            float r = diameter * 0.44f;
            float hL = WorldScale.GroundY(worldPos.x - r, worldPos.z);
            float hR = WorldScale.GroundY(worldPos.x + r, worldPos.z);
            float hD = WorldScale.GroundY(worldPos.x, worldPos.z - r);
            float hU = WorldScale.GroundY(worldPos.x, worldPos.z + r);
            float maxSlope = r * 0.8f;
            var normal = new Vector3(
                Mathf.Clamp(hL - hR, -maxSlope, maxSlope),
                2f * r,
                Mathf.Clamp(hD - hU, -maxSlope, maxSlope)).normalized;
            float ringY = Mathf.Max(worldPos.y, 0.25f * (hL + hR + hD + hU)) + 0.045f;
            fakeRingGo.transform.SetPositionAndRotation(new Vector3(worldPos.x, ringY, worldPos.z), Quaternion.FromToRotation(Vector3.up, normal));

            ringPropBlock ??= new MaterialPropertyBlock();
            ringPropBlock.SetColor(BaseColorId, new Color(0.96f, 0.30f, 0.26f, 0.94f * Mathf.Clamp01(alpha)));
            fakeRingRenderer.SetPropertyBlock(ringPropBlock);
        }

        void HideMansionLight()
        {
            if (mansionLightGo != null && mansionLightGo.activeSelf)
                mansionLightGo.SetActive(false);
        }

        void ReleaseMansionEcho()
        {
            mansionEchoActive = false;
            CharacterDouble.Release(ref mansionEchoDouble);
            mansionEchoSource = null;
            HideMansionLight();
        }

        void StepMansionFlashbackVisual(UnitViews.Entry e, Unit unit, TohnoShikiD d)
        {
            if (d == null || !((ILocalIllusionAbility)d).TryGetLocalIllusionState(unit, out var ill) || !ill.MansionFlashbackActive)
            {
                ReleaseMansionEcho();
                return;
            }
            mansionEchoActive = true;
            if (e != null && e.Transform != null && (mansionEchoDouble == null || mansionEchoSource != e.Transform))
            {
                CharacterDouble.Release(ref mansionEchoDouble);
                mansionEchoDouble = new CharacterDouble(e);
                mansionEchoSource = e.Transform;
            }
        }

        /// <summary>
        /// Mirrors the live Tohno rig's exact post-animation skeleton, crossfades, skill/attack clips, smooth turn,
        /// and geosets (glasses/blindfold) into the dark mansion during <see cref="TohnoSchizoKind.MansionFlashback"/>.
        /// Must run in <c>LateUpdate</c> after <see cref="TohnoShikiLoadoutView"/> applies geoset overrides.
        /// </summary>
        public void SyncMansionEchoLateUpdate(UnitViews owner, UnitViews.Entry e)
        {
            if (!mansionEchoActive || owner == null || !owner.IllusionCameraFocus.MansionFlashbackActive || e == null || e.Transform == null)
            {
                mansionEchoDouble?.Hide();
                HideMansionLight();
                return;
            }
            if (mansionEchoDouble == null || mansionEchoSource != e.Transform)
            {
                CharacterDouble.Release(ref mansionEchoDouble);
                mansionEchoDouble = new CharacterDouble(e);
                mansionEchoSource = e.Transform;
            }

            var icf = owner.IllusionCameraFocus;
            var worldPos = icf.MansionWorldPos;
            mansionEchoDouble.CopyPoseAt(e, worldPos, showRing: true, ringGroundY: icf.MansionGroundY);

            if (mansionLightGo == null)
            {
                mansionLightGo = new GameObject("TohnoSchizoMansionLight") { hideFlags = HideFlags.DontSave };
                mansionLight = mansionLightGo.AddComponent<Light>();
                mansionLight.type = LightType.Point;
                mansionLight.range = 8.4f;
                mansionLight.intensity = 1.65f;
                mansionLight.color = new Color(0.68f, 0.76f, 0.96f, 1f);
                mansionLight.shadows = LightShadows.None;
            }
            if (!mansionLightGo.activeSelf)
                mansionLightGo.SetActive(true);
            mansionLightGo.transform.position = worldPos + Vector3.up * 2.15f;
            // Unstable cold hallway bulb flicker (brief momentary brownout dips that mask the Watcher stepping closer!).
            float flickWave = Mathf.Sin(schizoPulseClock * 11.4f) * Mathf.Sin(schizoPulseClock * 4.7f);
            bool deepDip = fuyukiAmbience.MansionWatcherStepBlink;
            mansionLight.intensity = deepDip ? 0.18f : (flickWave > 0.72f ? 0.58f : (1.52f + 0.18f * flickWave));
            mansionLight.color = deepDip
                ? new Color(0.88f, 0.22f, 0.30f, 1f)
                : new Color(0.66f, 0.76f, 0.96f, 1f);

            float udt = paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            fuyukiAmbience.SyncMansionWatcherLateUpdate(owner, worldPos, e.Transform.rotation, udt);
        }

        void HideFakeRing()
        {
            if (fakeRingGo != null && fakeRingGo.activeSelf)
                fakeRingGo.SetActive(false);
        }

        void EnsureFakeRing()
        {
            if (fakeRingGo != null) return;
            EnsureSharedRingAssets();
            if (sharedRingMesh == null || sharedRingMat == null) return;
            fakeRingGo = new GameObject("TohnoSchizoFakeEnemyRing") { hideFlags = HideFlags.DontSave };
            fakeRingGo.transform.localScale = new Vector3(1.28f, 1f, 1.28f);
            var mf = fakeRingGo.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedRingMesh;
            fakeRingRenderer = fakeRingGo.AddComponent<MeshRenderer>();
            fakeRingRenderer.sharedMaterial = sharedRingMat;
            fakeRingRenderer.shadowCastingMode = ShadowCastingMode.Off;
            fakeRingRenderer.receiveShadows = false;
        }

        static void EnsureSharedRingAssets()
        {
            if (sharedRingMesh != null && sharedRingMat != null) return;
#if UNITY_EDITOR
            if (!ringReloadHooked)
            {
                ringReloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            sharedRingMesh = new Mesh
            {
                name = "TohnoSchizoRingQuad",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            sharedRingMesh.RecalculateBounds();

            var shader = ViewRuntimeUtils.ResolveShader("SelectionRing", "Fbt/SelectionRing");
            if (shader != null)
                sharedRingMat = new Material(shader) { name = "TohnoSchizoSelectionRing", hideFlags = HideFlags.HideAndDontSave };
        }

        static Quaternion FacingRot(Unit unit)
        {
            var dir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            return dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;
        }

        internal static VfxPlayer.Effect SpawnLocalMdx(UnitViews owner, Unit unit, string mdxPath, Vector3 worldPos, Quaternion rot, float scale, float duration, bool destroyImmediate = false)
        {
            var fx = owner != null
                ? owner.SpawnTimed(mdxPath, unit, -1, null, duration, worldPos, rot, destroyImmediate: destroyImmediate)
                : VfxPlayer.Play(mdxPath, worldPos, rot);
            if (fx != null) fx.Scale = scale;
            return fx;
        }

        internal static void SpawnCleanSlashMdx(UnitViews owner, Unit unit, string mdxPath, Vector3 worldPos, Quaternion rot, float scale, float duration, float rate)
        {
            var fx = owner != null
                ? owner.SpawnTimed(mdxPath, unit, -1, null, duration, worldPos, rot, destroyImmediate: true)
                : VfxPlayer.Play(mdxPath, worldPos, rot);
            if (fx == null) return;
            fx.Scale = scale;
            fx.TimeScale = rate;
            fx.SetSuppressParticles(true);
        }

        void ReleaseMuffleIfOwned(float udt, bool immediate)
        {
            if (!ownsMentalMuffle) return;
            if (immediate)
            {
                ViewClock.SetMentalMuffle(0f, -1f);
                ownsMentalMuffle = false;
                return;
            }
            ViewClock.SetMentalMuffle(0f, udt);
            if (ViewClock.EnvironmentMuffle <= 0.002f)
                ownsMentalMuffle = false;
        }

        void OnBigBobSpawnOmen(UnitViews owner, UnitViews.Entry e, Unit unit, Vector3 spawnWorld, Quaternion fwdRot)
        {
            var heroWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var toSpawn = spawnWorld - heroWorld;
            toSpawn.y = 0f;
            var dir = toSpawn.sqrMagnitude > 1e-4f ? toSpawn.normalized : -(fwdRot * Vector3.forward);
            bigBobOmenDir = dir;
            bigBobOmenElapsed = 0f;
            bigBobOmenHmmPlayed = false;

            // Unmistakable seismic arrival audio (deep thud + heartbeat; eerie low "Hm?!" follows at +0.30 s).
            TriggerVisionShock(0.92f);
            ambientChromaSpike = Mathf.Max(ambientChromaSpike, 0.72f);
            PlayLocal2D(SfxSquashThump, 0.90f, pitch: 0.74f);
            PlayLocal2D(SfxHeartbeat, 0.72f, pitch: 0.78f);
            FollowCamera.Shake(1.85f, 0.26f);
            GameHud.TriggerScreenFlash(new Color(0.24f, 0.38f, 0.08f, 0.28f), new Color(0.76f, 0.06f, 0.14f, 0f), 0.32f);
            LocalIllusionOverlay.NotifyVoidWhisper(
                "«...Глухой удар из тумана... Иногда стоит проверять очки...»",
                new Color(0.86f, 0.96f, 0.44f, 1f),
                4.0f,
                kanjiCell: 0,
                important: true);

            // Ground tremor under Tohno + phantom Big Bob landing impact 3.35 m toward the fog direction.
            var omenGround = heroWorld + dir * 3.35f;
            omenGround.y = WorldScale.GroundY(omenGround.x, omenGround.z);
            var faceTohnoRot = Quaternion.LookRotation(-dir, Vector3.up);

            SpawnLocalMdx(owner, unit, MdxGroundStomp, heroWorld + Vector3.up * 0.04f, Quaternion.identity, 1.05f, 0.80f, destroyImmediate: true);
            var heroRing = SpawnLocalMdx(owner, unit, MdxSprintRing, heroWorld + Vector3.up * 0.08f, faceTohnoRot, 1.55f, 0.62f, destroyImmediate: true);
            if (heroRing != null) { heroRing.SetTint(BigBobOmenRingTint); heroRing.TimeScale = 1.40f; }

            SpawnLocalMdx(owner, unit, MdxGroundStomp, omenGround + Vector3.up * 0.04f, Quaternion.identity, 1.25f, 0.90f, destroyImmediate: true);
            var omenBurst = SpawnLocalMdx(owner, unit, MdxBurst, omenGround + Vector3.up * 0.14f, faceTohnoRot, 1.05f, 0.56f, destroyImmediate: true);
            if (omenBurst != null) { omenBurst.SetTint(BigBobOmenRingTint); omenBurst.TimeScale = 1.50f; }

            EnsureBigBobOmenRig();
            UpdateBigBobOmenTransform(heroWorld, 0f);
        }

        void EnsureBigBobOmenRig()
        {
            if (bigBobOmenRig?.Root != null) return;
            var prefab = TohnoVoidSquashView.ResolveSquashPrefab();
            if (prefab == null) return;
            bigBobOmenRig = TohnoComboCloneRig.Spawn(prefab, "TohnoSchizoBigBobOmen", isTohnoCaster: false);
            if (bigBobOmenRig?.Root == null) return;
            foreach (var c in bigBobOmenRig.Root.GetComponentsInChildren<Collider>(true))
                ViewRuntimeUtils.DestroySafe(c);
            foreach (var l in bigBobOmenRig.Root.GetComponentsInChildren<Light>(true))
                ViewRuntimeUtils.DestroySafe(l);
            foreach (var a in bigBobOmenRig.Root.GetComponentsInChildren<AudioSource>(true))
                ViewRuntimeUtils.DestroySafe(a);
            foreach (var t in bigBobOmenRig.Root.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t != bigBobOmenRig.Root.transform
                    && t.name.IndexOf("Christmas", StringComparison.OrdinalIgnoreCase) >= 0)
                    t.gameObject.SetActive(false);
            }
        }

        void StepBigBobOmen(UnitViews.Entry e, Unit unit, float udt)
        {
            if (bigBobOmenElapsed < 0f) return;
            bigBobOmenElapsed += udt;
            if (!bigBobOmenHmmPlayed && bigBobOmenElapsed >= BigBobOmenHmmDelay)
            {
                bigBobOmenHmmPlayed = true;
                string hmmClip = (bigBobOmenHmmToggle++ & 1) == 0 ? SfxSquashHmm : SfxSquashHmm2;
                PlayLocal2D(hmmClip, 0.86f, pitch: 0.78f);
            }
            if (bigBobOmenElapsed >= BigBobOmenDuration)
            {
                HideBigBobOmen();
                return;
            }
            var heroWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            UpdateBigBobOmenTransform(heroWorld, bigBobOmenElapsed);
        }

        void UpdateBigBobOmenTransform(Vector3 heroWorld, float elapsed)
        {
            if (bigBobOmenRig?.Root == null) return;
            float baseScale = DuelState.BigBobVisualScale;
            var pos = heroWorld + bigBobOmenDir * 3.35f;
            pos.y = WorldScale.GroundY(pos.x, pos.z);

            float dropY = 0f;
            float sxz = 1f;
            float sy = 1f;
            float tiltZ = 0f;
            if (elapsed < 0.22f)
            {
                float t = elapsed / 0.22f;
                float fall = t * t;
                dropY = Mathf.Lerp(1.45f, 0f, fall);
                sy = t < 0.72f ? Mathf.Lerp(1.16f, 1.04f, t / 0.72f) : Mathf.Lerp(1.04f, 0.74f, (t - 0.72f) / 0.28f);
                sxz = t < 0.72f ? Mathf.Lerp(0.90f, 0.98f, t / 0.72f) : Mathf.Lerp(0.98f, 1.24f, (t - 0.72f) / 0.28f);
            }
            else if (elapsed < 0.42f)
            {
                float t = (elapsed - 0.22f) / 0.20f;
                float ease = t * t * (3f - 2f * t);
                sy = Mathf.Lerp(0.74f, 1.0f, ease);
                sxz = Mathf.Lerp(1.24f, 1.0f, ease);
            }

            // Iconic PvZ Squash "Hm?!" brow head-cock synced with the +0.30 s audio cue!
            float glare01 = 0f;
            if (elapsed >= 0.26f && elapsed <= 0.98f)
            {
                float u = (elapsed - 0.26f) / 0.72f;
                float cock = u < 0.20f ? (u / 0.20f) : (u < 0.78f ? 1f : 1f - (u - 0.78f) / 0.22f);
                glare01 = cock * cock * (3f - 2f * cock);
                tiltZ = 13f * glare01;
            }

            float fadeIn = Mathf.Clamp01(elapsed / 0.14f);
            float fadeOut = elapsed > 0.85f ? 1f - Mathf.SmoothStep(0f, 1f, (elapsed - 0.85f) / (BigBobOmenDuration - 0.85f)) : 1f;
            float alpha = 0.74f * fadeIn * fadeOut;
            float mistLift = elapsed > 0.85f ? Mathf.SmoothStep(0f, 0.28f, (elapsed - 0.85f) / (BigBobOmenDuration - 0.85f)) : 0f;

            var rot = Quaternion.LookRotation(-bigBobOmenDir, Vector3.up) * Quaternion.Euler(0f, 0f, tiltZ);
            if (!bigBobOmenRig.Root.activeSelf) bigBobOmenRig.Root.SetActive(true);
            bigBobOmenRig.Root.transform.SetPositionAndRotation(new Vector3(pos.x, pos.y + dropY + mistLift, pos.z), rot);
            bigBobOmenRig.Root.transform.localScale = new Vector3(baseScale * sxz, baseScale * sy, baseScale * sxz);
            var glow = Color.Lerp(BigBobOmenLandGlow, BigBobOmenGlareGlow, glare01);
            bigBobOmenRig.SetTintedAlpha(alpha, BigBobOmenBodyTint, glow);
        }

        void HideBigBobOmen()
        {
            bigBobOmenElapsed = -1f;
            bigBobOmenHmmPlayed = false;
            if (bigBobOmenRig?.Root != null && bigBobOmenRig.Root.activeSelf)
                bigBobOmenRig.Root.SetActive(false);
        }

        void DestroyBigBobOmenRig()
        {
            bigBobOmenElapsed = -1f;
            bigBobOmenHmmPlayed = false;
            if (bigBobOmenRig != null)
            {
                bigBobOmenRig.DestroyRig();
                bigBobOmenRig = null;
            }
        }

        void DestroyPhantomRig()
        {
            if (phantomRig != null)
            {
                phantomRig.DestroyRig();
                phantomRig = null;
            }
            phantomRigKind = TohnoSchizoKind.None;
            phantomRigLoadout = null;
            phantomRigPrefab = null;
        }

        public void Reset(bool destroyImmediate, UnitViews.Entry e = null, UnitViews owner = null)
        {
            if (heartbeatSource != null) heartbeatSource.Stop();
            if (stingerSource != null) stingerSource.Stop();
            if (horrorDroneSource != null) horrorDroneSource.Stop();
            ReleaseMuffleIfOwned(0f, immediate: true);
            ReleaseDistortionIfOwned();
            DestroyPhantomRig();
            phantomNanayaView.Reset();
            if (destroyImmediate) DestroyBigBobOmenRig();
            else HideBigBobOmen();
            DestroyAfterimages();
            HideFakeRing();
            ReleaseMansionEcho();
            fuyukiAmbience.Reset(destroyImmediate, owner);
            fuyukiDistricts.Reset(destroyImmediate);
            eventFx.Reset(destroyImmediate);
            fakeSquashEligible = false;
            fakeSquashOwner = null;
            fakeSquashWorld = null;
            fakeSquashUnit = null;
            fakeSquashView.Reset(destroyImmediate);
            hasHeroPose = false;
            OwnsHeroAnimation = false;
            RestoreHeroPoseIfApplied(e, e?.CurrentUnit);
            heartbeatTimer = 0f;
            SchizoVisionBlend = 0f;
            SchizoVisionStrain = 0f;
            SchizoChromaticShift = 0f;
            SchizoDerealization = 0f;
            SchizoLensCrack = 0f;
            SchizoAnemia = 0f;
            SchizoBloodEclipse = 0f;
            ambientLinesLeakRemaining = 0f;
            pendingVisionShockPulse = 0f;
            ambientChromaSpike = 0f;
            routeEnterFxRemaining = 0f;
            lastMadnessTier = -1;
            lastPhantomSubPhase = TohnoSchizoSubPhase.None;
            phantomHitStopRemaining = 0f;
            ResetFakeGankVisualState();
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref fakeRingGo);
                fakeRingRenderer = null;
                ViewRuntimeUtils.DestroySafe(ref mansionLightGo);
                mansionLight = null;
                ViewRuntimeUtils.DestroySafe(ref audioHost);
                heartbeatSource = null;
                stingerSource = null;
                horrorDroneSource = null;
            }
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedRingMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedRingMat);
            ViewRuntimeUtils.DestroySafe(ref sharedWoodCreakClip);
            ViewRuntimeUtils.DestroySafe(ref sharedRouteEnterClip);
            ViewRuntimeUtils.DestroySafe(ref sharedHorrorDroneClip);
        }
    }
}
