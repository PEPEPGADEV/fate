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
        const string SfxFinalSlice = "TohnoShiki/QY-FKJ";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxParryClash = "TohnoShiki/QY-ClaHit";
        const string SfxParrySlice = "TohnoShiki/214-KJ";
        const string SfxTohnoParryVoice = "TohnoShiki/YY-Q";
        const string SfxCalm = "TohnoShiki/YY-F2";
        const string SfxNanayaVoice = "TohnoShiki/QY_YX_W";

        // Exact 1-to-1 Nanaya F-W (NanayaFView.CueFinalStrike) + QTE clash VFX palette.
        const string VfxHitSlash = "particles/main/heroes/nanaya/nanaya_f2/test_part_small1.vpcf";
        const string MdxSprintRing = "war3mapimported/sprint_cast_base.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxSlashArc = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxDeathLineRed = AbilityVisual.TohnoSajuDeathLineRedMdx;
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx";
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";

        static readonly Color FinalSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);
        static readonly Color GhostTint = Color.white;
        static readonly Color GhostGlow = new Color(0.32f, 0.36f, 0.44f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.94f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.56f, 0.92f, 1f);
        static readonly Color ParryStarTint = new Color(0.45f, 0.94f, 1.00f, 1f);
        static readonly Color DangerGlintTint = new Color(1.00f, 0.24f, 0.34f, 1f);

        const int MaxAfterimages = 8;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        static Mesh sharedRingMesh;
        static Material sharedRingMat;
        static AudioClip sharedWoodCreakClip;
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
        float heartbeatTimer;

        TohnoComboCloneRig phantomRig;
        TohnoSchizoKind phantomRigKind;
        string phantomRigLoadout;
        GameObject phantomRigPrefab;
        float phantomAnimClock;
        TohnoSchizoSubPhase lastPhantomSubPhase;
        bool phantomLaunchVfxDone;
        bool phantomFailExitCloneDone;
        int phantomWinRecoilGhosts;
        float phantomHitStopRemaining;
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
        bool hasLastPhantomGhostPos;
        Vector3 lastPhantomGhostPos;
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
        float ambientLinesLeakRemaining;

        bool ownsMentalMuffle;
        bool paused;
        float schizoPulseClock;
        float pendingVisionShockPulse;
        float ambientChromaSpike;
        int lastMadnessTier = -1;

        public float SchizoVisionBlend { get; private set; }
        public float SchizoVisionStrain { get; private set; }
        public float SchizoChromaticShift { get; private set; }
        public float SchizoDerealization { get; private set; }
        public float SchizoLensCrack { get; private set; }
        public float SchizoAnemia { get; private set; }
        public float SchizoBloodEclipse { get; private set; }
        public bool OwnsHeroAnimation { get; private set; }

        public void OnSchizoRouteEnter(bool own)
        {
            if (!own) return;
            TriggerVisionShock(1.00f);
            ambientChromaSpike = 0.90f;
            PlayLocal2D(SfxIllusionShatter, 0.72f, pitch: 0.86f);
        }

        public bool ConsumeVisionShock(out float pulse)
        {
            pulse = pendingVisionShockPulse;
            pendingVisionShockPulse = 0f;
            return pulse > 0.01f;
        }

        void TriggerVisionShock(float pulse)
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
        }

        public void OnModelSwapped()
        {
            ReleaseMansionEcho();
        }

        public void OnLateUpdate(UnitViews.Entry e)
        {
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
            float udt = paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            schizoPulseClock += udt;
            StepAfterimages(udt);
            if (phantomHitStopRemaining > 0f && udt > 0f)
                phantomHitStopRemaining = Mathf.Max(0f, phantomHitStopRemaining - udt);
            if (ambientChromaSpike > 0f && udt > 0f)
                ambientChromaSpike = Mathf.Max(0f, ambientChromaSpike - udt * 1.35f);
            if (ambientLinesLeakRemaining > 0f && udt > 0f)
                ambientLinesLeakRemaining = Mathf.Max(0f, ambientLinesLeakRemaining - udt);

            if (!ownHeroUnit || unit == null || !unit.IsAlive)
            {
                ReleaseMuffleIfOwned(udt, immediate: !ownHeroUnit);
                DestroyPhantomRig();
                HideFakeRing();
                ReleaseMansionEcho();
                fuyukiAmbience.Reset(destroyImmediate: false, owner);
                fuyukiDistricts.Reset(destroyImmediate: false);
                eventFx.Reset(destroyImmediate: false);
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
                DestroyPhantomRig();
                HideFakeRing();
                ReleaseMansionEcho();
                fuyukiAmbience.Reset(destroyImmediate: false, owner);
                fuyukiDistricts.Reset(destroyImmediate: false);
                eventFx.Reset(destroyImmediate: false);
                owner?.SetAmbientWorldLinesPulse(0f);
                RestoreHeroPoseIfApplied(e, unit);
                heartbeatTimer = 0f;
                lastPhantomSubPhase = TohnoSchizoSubPhase.None;
                phantomLaunchVfxDone = false;
                phantomFailExitCloneDone = false;
                phantomWinRecoilGhosts = 0;
                phantomHitStopRemaining = 0f;
                ResetFakeGankVisualState();
                hasLastPhantomGhostPos = false;
                lastMadnessTier = -1;
                return;
            }

            if (d.SchizoRouteActive)
                UpdateAmbientMadnessTier(d, unit);
            else
                lastMadnessTier = -1;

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
            }
            else
            {
                fuyukiAmbience.Reset(destroyImmediate: false, owner);
                fuyukiDistricts.Reset(destroyImmediate: false);
                eventFx.Reset(destroyImmediate: false);
                owner.SetAmbientWorldLinesPulse(0f);
            }

            if (!activeVision)
            {
                ReleaseMuffleIfOwned(udt, immediate: false);
                DestroyPhantomRig();
                HideFakeRing();
                ReleaseMansionEcho();
                RestoreHeroPoseIfApplied(e, unit);
                heartbeatTimer = 0f;
                lastPhantomSubPhase = TohnoSchizoSubPhase.None;
                phantomLaunchVfxDone = false;
                phantomFailExitCloneDone = false;
                phantomWinRecoilGhosts = 0;
                phantomHitStopRemaining = 0f;
                ResetFakeGankVisualState();
                hasLastPhantomGhostPos = false;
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
                HideFakeRing();
                ReleaseMansionEcho();
                StepPhantomNanayaVisual(owner, e, entryIndex, unit, s, dt);
            }
            else if (s.ActiveKind == TohnoSchizoKind.FakeGank)
            {
                ReleaseMansionEcho();
                StepFakeGankVisual(owner, drawnWorld, unit, s, dt);
            }
            else if (s.ActiveKind == TohnoSchizoKind.MansionFlashback && s.SubPhase == TohnoSchizoSubPhase.Active)
            {
                DestroyPhantomRig();
                HideFakeRing();
                StepMansionFlashbackVisual(e, unit, d);
            }
            else
            {
                DestroyPhantomRig();
                HideFakeRing();
                ReleaseMansionEcho();
                lastPhantomSubPhase = TohnoSchizoSubPhase.None;
                phantomLaunchVfxDone = false;
                phantomFailExitCloneDone = false;
                phantomWinRecoilGhosts = 0;
                phantomHitStopRemaining = 0f;
                ResetFakeGankVisualState();
                hasLastPhantomGhostPos = false;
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
            }
        }

        public bool OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own)
        {
            if (ev.SecondaryId < TohnoShikiD.CueSchizoStart || ev.SecondaryId > TohnoShikiD.CueSchizoPulse)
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
                        // Eerie heartbeat thump + Nanaya voice (NO dash sound LTL-SC!).
                        PlayLocal2D(SfxHeartbeat, 0.85f, pitch: 0.92f);
                        PlayLocal2D(SfxNanayaVoice, 0.80f, pitch: 1.00f);
                        FollowCamera.Shake(0.45f, 0.06f);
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
                    else
                    {
                        PlayLocal2D(SfxHeartbeat, 0.74f, pitch: 1.04f);
                        FollowCamera.Shake(0.45f, 0.06f);
                    }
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
                        || activeKind == TohnoSchizoKind.BloodEclipse)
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
                    var clashPos = heroWorld;
                    var clashRot = fwdRot;
                    float clashHeight = 1.05f;
                    if (d != null && activeKind == TohnoSchizoKind.PhantomNanaya)
                    {
                        var anchorW = WorldScale.ToWorld(d.Schizophrenia.AnchorPos);
                        var toPhantom = anchorW - heroWorld;
                        toPhantom.y = 0f;
                        var toDir = toPhantom.sqrMagnitude > 1e-4f ? toPhantom.normalized : (fwdRot * Vector3.forward);
                        clashRot = Quaternion.LookRotation(toDir, Vector3.up);
                        clashPos = heroWorld + toDir * 0.85f;
                        clashHeight = 1.12f;
                        phantomHitStopRemaining = 0.065f;
                        phantomWinRecoilGhosts = 0;

                        // Play Tohno's real forward parry lunge (attack_1 0.18 -> 0.62s) + cyan counter afterimage!
                        if (!IsHeroBusyWithCombatSkill(unit) && e != null)
                        {
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "attack_1", 0.18f, 1.90f, 0.42f, 1.25f, 0.03f, fallbackClip: "attack");
                            if (owner != null && e.ModelPrefab != null)
                            {
                                owner.SpawnIkkiAfterimage(
                                    e.ModelPrefab,
                                    heroWorld,
                                    clashRot,
                                    "attack_1",
                                    0.28f,
                                    ownerEntryIndex: -1,
                                    timeScale: unit.TimeScale,
                                    animRate: 0f,
                                    freezeDuration: 0.06f,
                                    startAlpha: 0.50f,
                                    fadeDelay: 0.04f,
                                    fadeDuration: 0.28f,
                                    tint: TohnoGhostTint,
                                    glow: TohnoGhostGlow,
                                    hideWithOwner: false);
                            }
                        }

                        var star = SpawnLocalMdx(owner, unit, MdxStarFlash, clashPos + Vector3.up * clashHeight, clashRot, 1.45f, 0.34f, destroyImmediate: true);
                        star?.SetTint(ParryStarTint);
                        var wave = SpawnLocalMdx(owner, unit, MdxBurst, clashPos + Vector3.up * clashHeight, clashRot * Quaternion.Euler(-90f, 0f, 0f), 0.78f, 0.32f, destroyImmediate: true);
                        if (wave != null)
                        {
                            wave.SetTint(ParryStarTint);
                            wave.BindClock(unit.Id, 2.40f);
                            wave.TimeScale = 2.40f;
                        }
                        GameHud.TriggerScreenFlash(new Color(0.68f, 0.96f, 1.00f, 0.28f), new Color(0.40f, 0.90f, 1.00f, 0f), 0.11f);
                        PlayLocal2D(SfxTohnoParryVoice, 0.72f, pitch: 1.04f);
                        PlayLocal2D(SfxParryClash, 0.96f, pitch: 1.06f);
                        PlayLocal2D(SfxParrySlice, 0.84f, pitch: 1.08f);
                        SpawnLocalMdx(owner, unit, MdxHitSpark, clashPos + Vector3.up * clashHeight, clashRot, 1.60f, 0.38f, destroyImmediate: true);
                        SpawnCleanSlashMdx(owner, unit, MdxSlashArc, clashPos + Vector3.up * (clashHeight - 0.10f), clashRot, 2.45f, 0.30f, 1.75f);
                        FollowCamera.Shake(1.65f, 0.12f);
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
                        // Exact 1-to-1 copy of Nanaya F-W final dive strike (NanayaFView.CueFinalStrike) + Tohno hit recoil!
                        var startW = WorldScale.ToWorld(d.Schizophrenia.AnchorStartPos);
                        var attackVec = heroWorld - startW;
                        attackVec.y = 0f;
                        var dashFwd = attackVec.sqrMagnitude > 1e-4f ? attackVec.normalized : (fwdRot * Vector3.forward);
                        var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
                        var hitCenter = heroWorld + Vector3.up * 0.95f;
                        var diveOrigin = WorldScale.ToWorld(d.Schizophrenia.AnchorPos) + Vector3.up * 1.45f;
                        phantomHitStopRemaining = 0.055f;

                        // Play Tohno's sharp stagger recoil (stand_hit_2) ignoring the phantom stun so he doesn't snap to stand!
                        if (!IsHeroBusyWithCombatSkill(unit) && e != null)
                        {
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "stand_hit_2", 0.04f, 1.10f, 0.44f, 1.00f, 0.02f, fallbackClip: "stand_hit_1");
                            e.ActionIgnoresStun = true;
                        }

                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.28f), new Color(1.00f, 1.00f, 1.00f, 0.00f), 0.11f);

                        SpawnNanayaFinalHitSlash(owner, unit, heroWorld, dashFwd, diveOrigin);

                        SpawnLocalMdx(owner, unit, MdxHitSpark, hitCenter, dashRot, 1.30f, 0.38f, destroyImmediate: true);
                        SpawnLocalMdx(owner, unit, MdxPaBlood1, hitCenter, dashRot * Quaternion.Euler(0f, -90f, 0f), 0.88f, 0.52f, destroyImmediate: true);
                        SpawnLocalMdx(owner, unit, MdxPaBlood2, hitCenter, dashRot, 0.88f, 0.52f, destroyImmediate: true);

                        var arc = owner != null
                            ? owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f, heroWorld - dashFwd * 0.29f + Vector3.up * 0.81f, dashRot, destroyImmediate: true)
                            : VfxPlayer.Play(MdxSlashArc, heroWorld - dashFwd * 0.29f + Vector3.up * 0.81f, dashRot);
                        if (arc != null)
                        {
                            arc.Scale = 2.65f;
                            arc.SetTint(FinalSlashTint);
                            arc.BindClock(unit.Id, 1.75f);
                            arc.TimeScale = 1.75f;
                            arc.SetSuppressParticles(true);
                        }

                        SpawnLocalMdx(owner, unit, MdxGroundStomp, heroWorld + Vector3.up * 0.04f, Quaternion.identity, 0.92f, 0.72f, destroyImmediate: true);
                        var burst = owner != null
                            ? owner.SpawnTimed(MdxBurst, unit, -1, null, 0.36f, heroWorld + Vector3.up * 0.06f, Quaternion.identity, destroyImmediate: true)
                            : VfxPlayer.Play(MdxBurst, heroWorld + Vector3.up * 0.06f, Quaternion.identity);
                        if (burst != null)
                        {
                            burst.Scale = 1.10f;
                            burst.BindClock(unit.Id, 1.85f);
                            burst.TimeScale = 1.85f;
                        }

                        PlayLocal2D(SfxFinalSlice, 0.90f, pitch: 1.00f);
                        PlayLocal2D(SfxHeavySlam, 0.58f, pitch: 1.00f);
                        FollowCamera.Shake(1.75f, 0.14f);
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

        void PlayLocal2D(string clipPath, float volumeScale, float pitch = 1f)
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

        void EnsureAudioSources()
        {
            if (audioHost != null) return;
            audioHost = new GameObject("TohnoSchizoAudio") { hideFlags = HideFlags.DontSave };
            heartbeatSource = audioHost.AddComponent<AudioSource>();
            heartbeatSource.playOnAwake = false;
            heartbeatSource.spatialBlend = 0f;
            heartbeatSource.bypassListenerEffects = true;
            heartbeatSource.priority = 24;
        }

        void StepPhantomNanayaVisual(UnitViews owner, UnitViews.Entry e, int entryIndex, Unit unit, TohnoSchizophreniaState s, float dt)
        {
            _ = entryIndex;
            var prefab = owner != null ? owner.ResolveTohnoShikiModel(1) : null;
            if (phantomRig == null || phantomRigKind != TohnoSchizoKind.PhantomNanaya)
            {
                DestroyPhantomRig();
                if (prefab == null) return;
                phantomRig = TohnoComboCloneRig.Spawn(prefab, "TohnoSchizoPhantomNanaya", isTohnoCaster: false);
                phantomRigKind = TohnoSchizoKind.PhantomNanaya;
                phantomRigLoadout = Loadouts.TohnoShiki;
                phantomAnimClock = 0f;
                phantomLaunchVfxDone = false;
                phantomFailExitCloneDone = false;
                phantomWinRecoilGhosts = 0;
                phantomHitStopRemaining = 0f;
                hasLastPhantomGhostPos = false;
            }
            if (phantomRig?.Root == null) return;

            phantomAnimClock += dt;
            var anchorWorld = WorldScale.ToWorld(s.AnchorPos);
            var startWorld = WorldScale.ToWorld(s.AnchorStartPos);
            var heroWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var flightDir = heroWorld - startWorld;
            flightDir.y = 0f;
            var dirNorm = flightDir.sqrMagnitude > 1e-4f ? flightDir.normalized : Vector3.forward;
            var baseYawRot = Quaternion.LookRotation(dirNorm, Vector3.up);
            var heroToPhantomRot = Quaternion.LookRotation(-dirNorm, Vector3.up);
            bool heroBusy = IsHeroBusyWithCombatSkill(unit);

            // Use hero's ground elevation as the reference plane so the high aerial dive from fog of war
            // never dips awkwardly into distant rooftops or drops under the street.
            float refGroundY = heroWorld.y;
            float heightY;
            float pitchDeg;
            float alpha;
            Color tint;
            Color glow;
            string clip;
            float clipTime;
            Vector3 worldPos = new Vector3(anchorWorld.x, refGroundY, anchorWorld.z);

            if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                // Emerging from fog of war ALREADY airborne in exact Nanaya F-W dive clip (spell_throw_five 0.45..0.78s)
                // with pure-white translucent F-W afterimages + launch burst + chongfeng2 sonic cone.
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                heightY = Mathf.Lerp(3.10f, 1.45f, u);
                pitchDeg = Mathf.Lerp(12f, 16f, u);
                alpha = Mathf.Lerp(0.05f, 0.96f, Mathf.Clamp01(u * 2.8f));
                tint = Color.white;
                glow = new Color(0.24f, 0.28f, 0.36f, 1f);
                clip = TohnoComboCloneRig.PickClip(phantomRig.Anim, "spell_throw_five", "spell_four", "attack");
                clipTime = clip == "spell_throw_five" ? Mathf.Lerp(0.45f, 0.78f, u) : (0.10f + u * 0.30f);
                phantomFailExitCloneDone = false;
                phantomWinRecoilGhosts = 0;

                if (!phantomLaunchVfxDone)
                {
                    phantomLaunchVfxDone = true;
                    // Exact NanayaFView.CueDashSegment takeoff ring + bbb + chongfeng2 cone along the dive vector.
                    var launchAir = new Vector3(worldPos.x, refGroundY + heightY + 0.55f, worldPos.z);
                    var vertRot = baseYawRot * Quaternion.Euler(-90f, 0f, 0f);
                    SpawnLocalMdx(owner, unit, MdxSprintRing, launchAir, vertRot, 0.92f, 0.32f, destroyImmediate: true);
                    var launchBurst = SpawnLocalMdx(owner, unit, MdxBurst, launchAir, vertRot, 0.52f, 0.32f, destroyImmediate: true);
                    if (launchBurst != null) { launchBurst.BindClock(unit.Id, 2.50f); launchBurst.TimeScale = 2.50f; }
                    SpawnLocalMdx(owner, unit, MdxSonicCone, launchAir + dirNorm * 0.18f, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), 1.05f, 0.28f, destroyImmediate: true);
                }

                // In the final third of Telegraph, Tohno senses the ambush and turns to face the incoming blade!
                if (!heroBusy && unit.MoveTarget == null && u > 0.62f && e?.Transform != null)
                {
                    float turnT = Mathf.SmoothStep(0f, 1f, (u - 0.62f) / 0.38f);
                    heroPoseBasePos = heroWorld;
                    heroPoseOffset = Vector3.zero;
                    heroPoseRot = Quaternion.Slerp(e.Transform.rotation, heroToPhantomRot, turnT);
                    hasHeroPose = true;
                }

                var airPos = new Vector3(worldPos.x, refGroundY + heightY, worldPos.z);
                if (prefab != null && TryStepGhostDistance(airPos, spacingMeters: 0.85f))
                {
                    SpawnAfterimage(prefab, airPos, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                        GhostTint, GhostGlow, 0.38f, startAlpha: 0.56f);
                }
            }
            else if (s.SubPhase == TohnoSchizoSubPhase.FieldQte)
            {
                // Mid-air bullet-time dive right before impact + atmospheric Mystic Eyes strain + Tohno poised guard coil!
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 0.5f;
                float ease = 1f - (1f - u) * (1f - u);
                heightY = Mathf.Lerp(1.45f, 0.85f, ease);
                pitchDeg = Mathf.Lerp(16f, 18f, ease);
                alpha = 0.96f;
                tint = Color.white;
                glow = new Color(0.28f, 0.32f, 0.42f, 1f);
                clip = TohnoComboCloneRig.PickClip(phantomRig.Anim, "spell_throw_five", "spell_four", "attack");
                clipTime = clip == "spell_throw_five" ? Mathf.Lerp(0.78f, 0.98f, u) : (0.28f + u * 0.20f);
                phantomFailExitCloneDone = false;
                phantomWinRecoilGhosts = 0;

                var airPos = new Vector3(worldPos.x, refGroundY + heightY, worldPos.z);
                if (lastPhantomSubPhase != TohnoSchizoSubPhase.FieldQte)
                {
                    // Sharp heartbeat lock-in + crimson shockwave + blade glint on diving Nanaya (zero teleport/dash SFX).
                    TriggerVisionShock(0.90f);
                    PlayLocal2D(SfxHeartbeat, 0.88f, pitch: 1.12f);
                    var glint = SpawnLocalMdx(owner, unit, MdxStarFlash, airPos + dirNorm * 0.45f + Vector3.up * 0.35f, baseYawRot, 1.05f, 0.30f, destroyImmediate: true);
                    glint?.SetTint(DangerGlintTint);
                }

                // Put Tohno into his poised counter-parry stance (verified attack_1 @ 0.10..0.18s) facing Nanaya when standing!
                if (!heroBusy && unit.MoveTarget == null && e?.Animation != null)
                {
                    string guardClip = e.Animation["attack_1"] != null ? "attack_1" : "attack";
                    if (e.Animation[guardClip] is AnimationState gst)
                    {
                        float guardT = Mathf.Lerp(0.10f, 0.18f, ease);
                        gst.wrapMode = WrapMode.ClampForever;
                        gst.time = guardT;
                        gst.speed = 0f;
                        if (e.Clip != guardClip || !e.Animation.IsPlaying(guardClip))
                        {
                            e.Animation.CrossFade(guardClip, 0.06f, PlayMode.StopSameLayer);
                            e.Clip = guardClip;
                        }
                        e.ActionBaseRate = 0f;
                        e.ActionRemaining = 0.08f;
                        e.PlayOutRate = -1f;
                        OwnsHeroAnimation = true;
                    }
                    heroPoseBasePos = heroWorld;
                    heroPoseOffset = Vector3.zero;
                    heroPoseRot = heroToPhantomRot;
                    hasHeroPose = true;
                }

                if (prefab != null && TryStepGhostDistance(airPos, spacingMeters: 0.85f))
                {
                    SpawnAfterimage(prefab, airPos, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                        GhostTint, GhostGlow, 0.36f, startAlpha: 0.48f);
                }
            }
            else
            {
                // Aftermath: WIN crisp HitStop + Tohno parry lunge + Nanaya aerial knockback vs FAIL HitStop + F-W flash-through!
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                bool won = s.QteLastJudge == QteJudge.Perfect || s.QteLastJudge == QteJudge.Good;
                bool inHitStop = phantomHitStopRemaining > 0f;
                alpha = Mathf.Lerp(0.96f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.18f) / 0.82f)));
                hasLastPhantomGhostPos = false;

                if (won)
                {
                    if (!heroBusy && e?.Transform != null)
                    {
                        // Tohno lunges forward +0.42m into the parry slash, then smoothly settles back.
                        float lungeCurve = u < 0.18f
                            ? Mathf.SmoothStep(0f, 1f, u / 0.18f)
                            : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.18f) / 0.82f);
                        float rotHold = u < 0.65f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.65f) / 0.35f);
                        heroPoseBasePos = heroWorld;
                        heroPoseOffset = -dirNorm * (0.42f * lungeCurve);
                        heroPoseRot = Quaternion.Slerp(e.Transform.rotation, heroToPhantomRot, rotHold);
                        hasHeroPose = true;
                        if (u < 0.62f) OwnsHeroAnimation = true;
                    }

                    if (inHitStop)
                    {
                        // Blade-lock freeze frame right at Tohno's parry blade!
                        worldPos = new Vector3(heroWorld.x, refGroundY, heroWorld.z) - dirNorm * 1.35f;
                        heightY = 0.92f;
                        pitchDeg = 14f;
                        tint = new Color(0.86f, 0.96f, 1.00f, 1f);
                        glow = new Color(0.45f, 0.90f, 1.00f, 1f);
                        clip = TohnoComboCloneRig.PickClip(phantomRig.Anim, "spell_throw_five", "stand_hit_1");
                        clipTime = 0.94f;
                    }
                    else
                    {
                        float postU = Mathf.Clamp01((s.Elapsed - 0.065f) / Mathf.Max(0.10f, s.Duration - 0.065f));
                        float push = 1f - (1f - postU) * (1f - postU);
                        var clashBase = new Vector3(heroWorld.x, refGroundY, heroWorld.z) - dirNorm * 1.35f;
                        worldPos = clashBase - dirNorm * (push * 2.85f);
                        heightY = Mathf.Lerp(0.92f, 0.25f, postU) + Mathf.Sin(postU * Mathf.PI) * 0.42f;
                        pitchDeg = Mathf.Lerp(-16f, -4f, postU);
                        tint = new Color(0.76f, 0.94f, 1.00f, 1f);
                        glow = new Color(0.36f, 0.86f, 1.00f, 1f);
                        clip = TohnoComboCloneRig.PickClip(phantomRig.Anim, "stand_hit_1", "stand", "spell_four");
                        clipTime = 0.04f + postU * 0.42f;

                        if (prefab != null && phantomWinRecoilGhosts < 2 && postU >= (phantomWinRecoilGhosts == 0 ? 0.14f : 0.36f))
                        {
                            phantomWinRecoilGhosts++;
                            SpawnAfterimage(prefab, new Vector3(worldPos.x, refGroundY + heightY, worldPos.z),
                                baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                                TohnoGhostTint, TohnoGhostGlow, 0.34f, startAlpha: 0.46f);
                        }
                    }
                }
                else
                {
                    if (!heroBusy && e?.Transform != null)
                    {
                        // Tohno reels back 0.38m from the F-W impact, then recovers.
                        float recoilCurve = u < 0.16f
                            ? Mathf.SmoothStep(0f, 1f, u / 0.16f)
                            : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.16f) / 0.84f);
                        float rotHold = u < 0.60f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.60f) / 0.40f);
                        heroPoseBasePos = heroWorld;
                        heroPoseOffset = dirNorm * (0.38f * recoilCurve);
                        heroPoseRot = Quaternion.Slerp(e.Transform.rotation, heroToPhantomRot, rotHold);
                        hasHeroPose = true;
                        if (u < 0.60f) OwnsHeroAnimation = true;
                    }

                    // Exact Nanaya F-W flash-through (2.25 m past victim) + grounded spell_slam_five finish pose
                    // + frozen pure-white spell_throw_six exit clone right behind Tohno!
                    float postElapsed = Mathf.Max(0f, s.Elapsed - 0.055f);
                    float dashT = inHitStop ? 0.10f : Mathf.Clamp01(postElapsed / 0.14f);
                    float dashEase = 1f - (1f - dashT) * (1f - dashT);
                    var throughEnd = heroWorld + dirNorm * 2.25f;
                    worldPos = Vector3.Lerp(anchorWorld, throughEnd, dashEase);
                    worldPos.y = WorldScale.GroundY(worldPos.x, worldPos.z);
                    heightY = Mathf.Lerp(0.85f, 0f, dashEase);
                    pitchDeg = Mathf.Lerp(14f, 0f, dashEase);
                    tint = Color.white;
                    glow = GhostGlow;
                    clip = TohnoComboCloneRig.PickClip(phantomRig.Anim, "spell_slam_five", "spell_throw_six", "spell_six");
                    clipTime = clip == "spell_slam_five" ? (0.24f + u * 0.34f) : 0.06f;

                    if (prefab != null && !phantomFailExitCloneDone && !inHitStop)
                    {
                        phantomFailExitCloneDone = true;
                        var clonePos = heroWorld + dirNorm * 0.65f;
                        clonePos.y = WorldScale.GroundY(clonePos.x, clonePos.z);
                        string exitClip = TohnoComboCloneRig.PickClip(phantomRig.Anim, "spell_throw_six", "spell_six", "spell_four");
                        float exitTime = exitClip == "spell_throw_six" ? 0.06f : 0.22f;
                        SpawnAfterimage(prefab, clonePos, baseYawRot, exitClip, exitTime,
                            GhostTint, GhostGlow, 0.56f, startAlpha: 0.58f);
                    }
                }
            }

            lastPhantomSubPhase = s.SubPhase;
            var rot = baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f);
            phantomRig.Root.transform.SetPositionAndRotation(new Vector3(worldPos.x, worldPos.y + heightY, worldPos.z), rot);
            phantomRig.Sample(clip, clipTime);
            phantomRig.SetTintedAlpha(alpha, tint, glow);
        }

        static bool IsHeroBusyWithCombatSkill(Unit unit) =>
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

        bool TryStepGhostDistance(Vector3 curPos, float spacingMeters)
        {
            if (!hasLastPhantomGhostPos)
            {
                lastPhantomGhostPos = curPos;
                hasLastPhantomGhostPos = true;
                return false;
            }
            float dist = Vector3.Distance(lastPhantomGhostPos, curPos);
            if (dist > 10f)
            {
                lastPhantomGhostPos = curPos;
                return false;
            }
            if (dist < spacingMeters)
                return false;
            lastPhantomGhostPos = curPos;
            return true;
        }

        static void SpawnNanayaFinalHitSlash(UnitViews owner, Unit unit, Vector3 victimGround, Vector3 dashFwd, Vector3 diveOrigin)
        {
            var dir = dashFwd.sqrMagnitude > 1e-4f ? dashFwd.normalized : Vector3.forward;
            var victimChest = victimGround + Vector3.up * 1.05f;
            float downwardPitchRad = 36f * Mathf.Deg2Rad;
            var fromToVictim = victimChest - diveOrigin;
            float horiz = Mathf.Sqrt(fromToVictim.x * fromToVictim.x + fromToVictim.z * fromToVictim.z);
            if (horiz > 0.25f && horiz < 24f)
            {
                float realDrop = diveOrigin.y - victimChest.y;
                if (realDrop > 0f)
                    downwardPitchRad = Mathf.Clamp(Mathf.Atan2(realDrop, horiz), 30f * Mathf.Deg2Rad, 54f * Mathf.Deg2Rad);
            }

            var diveDir3D = (dir * Mathf.Cos(downwardPitchRad) - Vector3.up * Mathf.Sin(downwardPitchRad)).normalized;
            const float beamLength = 7.4f;
            var startPos = victimChest - diveDir3D * (beamLength * 0.533f);
            var endPos = victimChest + diveDir3D * (beamLength * 0.467f);
            var slashRot = Quaternion.LookRotation(dir, Vector3.up);

            var fx = owner != null
                ? owner.SpawnTimed(VfxHitSlash, unit, -1, null, 0.52f, victimChest, slashRot, destroyImmediate: false)
                : VfxPlayer.Play(VfxHitSlash, victimChest, slashRot);
            if (fx != null)
            {
                fx.SetControlPoint(3, startPos, slashRot);
                fx.SetControlPoint(5, endPos, slashRot);
            }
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
                hasLastPhantomGhostPos = false;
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
                    hasLastPhantomGhostPos = false;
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
                        hasLastPhantomGhostPos = false;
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

        void SpawnAfterimage(GameObject prefab, Vector3 pos, Quaternion rot, string clip, float clipTime, Color tint, Color glow, float lifetime, float startAlpha = 0.52f, Vector3 velocity = default)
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

        static VfxPlayer.Effect SpawnLocalMdx(UnitViews owner, Unit unit, string mdxPath, Vector3 worldPos, Quaternion rot, float scale, float duration, bool destroyImmediate = false)
        {
            var fx = owner != null
                ? owner.SpawnTimed(mdxPath, unit, -1, null, duration, worldPos, rot, destroyImmediate: destroyImmediate)
                : VfxPlayer.Play(mdxPath, worldPos, rot);
            if (fx != null) fx.Scale = scale;
            return fx;
        }

        static void SpawnCleanSlashMdx(UnitViews owner, Unit unit, string mdxPath, Vector3 worldPos, Quaternion rot, float scale, float duration, float rate)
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

        public void Reset(bool destroyImmediate, UnitViews.Entry e = null)
        {
            ReleaseMuffleIfOwned(0f, immediate: true);
            DestroyPhantomRig();
            DestroyAfterimages();
            HideFakeRing();
            ReleaseMansionEcho();
            fuyukiAmbience.Reset(destroyImmediate);
            fuyukiDistricts.Reset(destroyImmediate);
            eventFx.Reset(destroyImmediate);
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
            lastMadnessTier = -1;
            lastPhantomSubPhase = TohnoSchizoSubPhase.None;
            phantomLaunchVfxDone = false;
            phantomFailExitCloneDone = false;
            phantomWinRecoilGhosts = 0;
            phantomHitStopRemaining = 0f;
            ResetFakeGankVisualState();
            hasLastPhantomGhostPos = false;
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref fakeRingGo);
                fakeRingRenderer = null;
                ViewRuntimeUtils.DestroySafe(ref mansionLightGo);
                mansionLight = null;
                ViewRuntimeUtils.DestroySafe(ref audioHost);
                heartbeatSource = null;
            }
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedRingMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedRingMat);
            ViewRuntimeUtils.DestroySafe(ref sharedWoodCreakClip);
        }
    }
}
