using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only 3D &amp; audio presentation for contagious hallucinations inside the
    /// Round 10 Tohno Mansion Event (<see cref="MansionIllusionSlot"/>):
    /// <list type="bullet">
    /// <item><b>Fake Gank</b>: solid opaque enemy hero clone emerging from real Fog of War along
    /// nav paths with authentic walk/windup/lunge animations, enemy selection ring, and RGB glitch shatter.</item>
    /// <item><b>Phantom Nanaya QTE</b>: high-speed aerial dive from fog with translucent afterimages,
    /// mid-air QTE lock-in &amp; danger glint, and parry recoil (win) or slash-through (fail).</item>
    /// </list>
    /// Hero-agnostic shared View class (zero references to concrete hero types or <c>Loadouts.&lt;Hero&gt;</c>).
    /// </summary>
    internal static class TohnoMansionIllusionView
    {
        const int MaxAfterimages = 10;

        // UnitViews.LoadClip automatically prepends "Audio/".
        const string SfxHeartbeat = "TohnoShiki/QY-T2";
        const string SfxDashFallback = "TohnoShiki/LTL-SC";
        const string SfxFinalSlice = "TohnoShiki/QY-FKJ";
        const string SfxParryClash = "TohnoShiki/QY-ClaHit";

        const string VfxHitSlash = "particles/main/heroes/nanaya/nanaya_f2/test_part_small1.vpcf";
        const string MdxSprintRing = "war3mapimported/sprint_cast_base.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxPaBlood = "war3mapimported/phantomassassin_c1.mdx";

        static readonly Color GhostTint = Color.white;
        static readonly Color GhostGlow = new Color(0.32f, 0.36f, 0.44f, 1f);
        static readonly Color ParryTint = new Color(0.78f, 0.95f, 1.00f, 1f);
        static readonly Color ParryGlow = new Color(0.28f, 0.78f, 0.98f, 1f);
        static readonly Color DangerGlintTint = new Color(1.00f, 0.24f, 0.34f, 1f);
        static readonly Color ParryStarTint = new Color(0.45f, 0.94f, 1.00f, 1f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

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

        static Mesh sharedRingMesh;
        static Material sharedRingMat;
        static AudioClip mirrorCrackClip;
        static AudioClip nanayaWhisperClip;
        static AudioClip heartbeatSynthClip;
        static MaterialPropertyBlock ringPropBlock;

        static GameObject fakeRingGo;
        static MeshRenderer fakeRingRenderer;
        static GameObject audioHost;
        static AudioSource localAudioSource;

        sealed class PhantomRigState
        {
            public bool LaunchVfxDone;
            public bool FailExitDone;
            public int WinRecoilGhosts;
            public float HitStopRemaining;
            public bool HasLastGhostPos;
            public Vector3 LastGhostPos;

            public void Reset()
            {
                LaunchVfxDone = false;
                FailExitDone = false;
                WinRecoilGhosts = 0;
                HitStopRemaining = 0f;
                HasLastGhostPos = false;
            }

            public bool TryStepGhostDistance(Vector3 curPos, float spacingMeters)
            {
                if (!HasLastGhostPos)
                {
                    LastGhostPos = curPos;
                    HasLastGhostPos = true;
                    return false;
                }
                float dist = Vector3.Distance(LastGhostPos, curPos);
                if (dist > 10f)
                {
                    LastGhostPos = curPos;
                    return false;
                }
                if (dist < spacingMeters) return false;
                LastGhostPos = curPos;
                return true;
            }
        }

        static TohnoComboCloneRig activeRig;
        static TohnoComboCloneRig secondaryPhantomRig;
        static MansionIllusionKind rigKind;
        static string rigLoadout;
        static GameObject rigPrefab;

        static readonly AfterimageSlot[] afterimages = new AfterimageSlot[MaxAfterimages];
        static int afterimageCursor;

        // FakeGank runtime state.
        static AbilityVisual fakeEngageVisual;
        static string fakeWalkClip;
        static float fakeWalkSpeedMult = 1f;
        static string fakeWindupClip;
        static string fakeDashClip;
        static string fakeLastClip;
        static float fakeLastClipTime;
        static bool fakeDashTriggered;
        static bool fakeShatterSpawned;
        static bool fakeHasRot;
        static Quaternion fakeSmoothedRot = Quaternion.identity;

        // PhantomNanaya runtime state (primary + burning-phase opposite-side twin).
        static float animClock;
        static MansionIllusionPhase lastPhase;
        static readonly PhantomRigState primaryPhantom = new PhantomRigState();
        static readonly PhantomRigState secondaryPhantom = new PhantomRigState();

        // Event consumption state (strictly local victim cues).
        static Simulation lastCueWorld;
        static uint lastSeenCueId;
        static bool lastPaused;

#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
        {
            bool paused = VfxPlayer.Paused;
            if (paused != lastPaused)
            {
                UnitViews.PauseSource(localAudioSource, paused);
                lastPaused = paused;
            }

            float stepDt = paused ? 0f : Mathf.Clamp(dt, 0f, 0.08f);
            float unscaledDt = paused ? 0f : Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            if (primaryPhantom.HitStopRemaining > 0f)
                primaryPhantom.HitStopRemaining = Mathf.Max(0f, primaryPhantom.HitStopRemaining - unscaledDt);
            if (secondaryPhantom.HitStopRemaining > 0f)
                secondaryPhantom.HitStopRemaining = Mathf.Max(0f, secondaryPhantom.HitStopRemaining - unscaledDt);
            StepAfterimages(stepDt);

            bool eventActive = active && world != null && world.Rounds.TohnoMansionEvent.Active
                && !world.Rounds.TohnoMansionEvent.FinaleActive
                && ownUnit != null && ownUnit.IsAlive && !world.IsInVoidTrial(ownUnit);

            if (!eventActive)
            {
                if (world != null) AdvanceSeenCueId(world);
                else
                {
                    lastCueWorld = null;
                    lastSeenCueId = 0u;
                }
                HideActiveRig();
                return;
            }

            ConsumeLocalIllusionCues(world, ownUnit, views);

            var slot = world.Rounds.TohnoMansionEvent.FindIllusionSlot(ownUnit.Id);
            if (slot == null || !slot.IsActive)
            {
                HideActiveRig();
                lastPhase = MansionIllusionPhase.None;
                return;
            }

            if (slot.Kind == MansionIllusionKind.FakeGank)
                StepFakeGank(world, ownUnit, views, slot, stepDt);
            else if (slot.Kind == MansionIllusionKind.PhantomNanaya)
                StepPhantomNanaya(world, ownUnit, views, slot, stepDt);
            else
                HideActiveRig();
        }

        internal static void HideAll()
        {
            HideActiveRig();
            for (int i = 0; i < afterimages.Length; i++)
            {
                var a = afterimages[i];
                if (a == null) continue;
                a.Active = false;
                if (a.Rig?.Root != null && a.Rig.Root.activeSelf)
                    a.Rig.Root.SetActive(false);
            }
            if (localAudioSource != null && localAudioSource.isPlaying)
                localAudioSource.Stop();
            lastCueWorld = null;
            lastSeenCueId = 0u;
            lastPhase = MansionIllusionPhase.None;
            lastPaused = false;
        }

        internal static void DisposeSharedAssets()
        {
            HideAll();
            DestroyActiveRig();
            for (int i = 0; i < afterimages.Length; i++)
            {
                var a = afterimages[i];
                if (a == null) continue;
                a.Active = false;
                a.Prefab = null;
                a.Rig?.DestroyRig();
                a.Rig = null;
            }
            ViewRuntimeUtils.DestroySafe(ref fakeRingGo);
            fakeRingRenderer = null;
            ViewRuntimeUtils.DestroySafe(ref audioHost);
            localAudioSource = null;
            ViewRuntimeUtils.DestroySafe(ref sharedRingMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedRingMat);
            ViewRuntimeUtils.DestroySafe(ref mirrorCrackClip);
            ViewRuntimeUtils.DestroySafe(ref nanayaWhisperClip);
            ViewRuntimeUtils.DestroySafe(ref heartbeatSynthClip);
            ringPropBlock = null;
        }

        static void HideActiveRig()
        {
            if (activeRig?.Root != null && activeRig.Root.activeSelf)
                activeRig.Root.SetActive(false);
            if (secondaryPhantomRig?.Root != null && secondaryPhantomRig.Root.activeSelf)
                secondaryPhantomRig.Root.SetActive(false);
            HideFakeRing();
            primaryPhantom.Reset();
            secondaryPhantom.Reset();
            fakeHasRot = false;
        }

        static void DestroyActiveRig()
        {
            activeRig?.DestroyRig();
            activeRig = null;
            secondaryPhantomRig?.DestroyRig();
            secondaryPhantomRig = null;
            rigKind = MansionIllusionKind.None;
            rigLoadout = null;
            rigPrefab = null;
            ResetFakeGankState();
            primaryPhantom.Reset();
            secondaryPhantom.Reset();
        }

        static void ResetFakeGankState()
        {
            fakeEngageVisual = null;
            fakeWalkClip = null;
            fakeWalkSpeedMult = 1f;
            fakeWindupClip = null;
            fakeDashClip = null;
            fakeLastClip = null;
            fakeLastClipTime = 0f;
            fakeDashTriggered = false;
            fakeShatterSpawned = false;
            fakeHasRot = false;
        }

        static void StepFakeGank(Simulation world, Unit ownUnit, UnitViews views, MansionIllusionSlot slot, float dt)
        {
            var mimicked = slot.TargetMimicUnitId >= 0 ? world.GetUnit(slot.TargetMimicUnitId) : null;
            string desiredLoadout = mimicked != null ? mimicked.Loadout : string.Empty;

            if (activeRig == null || rigKind != MansionIllusionKind.FakeGank || rigLoadout != desiredLoadout)
            {
                DestroyActiveRig();
                GameObject prefab = !string.IsNullOrEmpty(desiredLoadout)
                    ? views?.ResolveHeroPrefab(desiredLoadout)
                    : null;
                if (prefab == null) prefab = views?.ResolveTohnoShikiModel(1);
                if (prefab == null) return;

                activeRig = TohnoComboCloneRig.Spawn(prefab, "MansionIllusionFakeGank", isTohnoCaster: false);
                rigKind = MansionIllusionKind.FakeGank;
                rigLoadout = desiredLoadout;
                rigPrefab = prefab;
                animClock = 0f;
                lastPhase = MansionIllusionPhase.None;
                ResolveFakeGankProfile(world, mimicked, activeRig?.Anim);
            }
            if (activeRig?.Root == null) return;

            animClock += dt;
            Vector3 worldPos = WorldScale.ToWorld(slot.AnchorPos);
            Vector3 heroPos = WorldScale.ToWorld(ownUnit.Position);
            Vector3 toHero = heroPos - worldPos;
            toHero.y = 0f;

            Vector3 desiredFwd = slot.Phase == MansionIllusionPhase.Active && slot.Facing.LengthSquared() > 1e-4f
                ? new Vector3(slot.Facing.X, 0f, slot.Facing.Y).normalized
                : (toHero.sqrMagnitude > 1e-4f ? toHero.normalized : Vector3.forward);
            Quaternion targetRot = Quaternion.LookRotation(desiredFwd, Vector3.up);
            if (!fakeHasRot)
            {
                fakeSmoothedRot = targetRot;
                fakeHasRot = true;
            }
            else if (dt > 0f)
            {
                fakeSmoothedRot = Quaternion.Slerp(fakeSmoothedRot, targetRot, Mathf.Clamp01(dt * 16f));
            }
            Quaternion rot = fakeSmoothedRot;

            // Strictly hidden while approaching in Fog of War until crossing into own sight.
            if (slot.Phase != MansionIllusionPhase.Aftermath && !slot.FakeGankInSight)
            {
                activeRig.SetOpaqueSolid(false);
                HideFakeRing();
                lastPhase = slot.Phase;
                return;
            }

            if (slot.Phase == MansionIllusionPhase.Active)
            {
                fakeDashTriggered = false;
                fakeShatterSpawned = false;
                string clip = fakeWalkClip;
                var st = !string.IsNullOrEmpty(clip) ? activeRig.Anim?[clip] : null;
                float len = st != null && st.length > 0.05f ? st.length : 0.75f;
                float runSpeed = mimicked != null && mimicked.CurrentMoveSpeed > 120f
                    ? Mathf.Clamp(mimicked.CurrentMoveSpeed, 320f, 520f)
                    : TohnoMansionEventState.IllusionFakeGankSpeed;
                float walkRate = Mathf.Clamp((runSpeed / 320f) * fakeWalkSpeedMult, 0.85f, 1.85f);
                float clipTime = (animClock * walkRate) % len;
                fakeLastClip = clip;
                fakeLastClipTime = clipTime;

                activeRig.Root.transform.SetPositionAndRotation(worldPos, rot);
                activeRig.Sample(clip, clipTime);
                activeRig.SetOpaqueSolid(true);
                ShowFakeEnemyRing(worldPos, 1f);
                lastPhase = slot.Phase;
                return;
            }

            if (slot.Phase == MansionIllusionPhase.Telegraph)
            {
                fakeShatterSpawned = false;
                float u = slot.Duration > 1e-4f ? Mathf.Clamp01(slot.Elapsed / slot.Duration) : 1f;
                float windupDur = slot.Duration * 0.36f;
                string clip;
                float clipTime;

                if (lastPhase != MansionIllusionPhase.Telegraph)
                {
                    fakeDashTriggered = false;
                    string castSfx = fakeEngageVisual?.CastSound;
                    if (!string.IsNullOrEmpty(castSfx))
                        views?.PlayPositionalSound(castSfx, worldPos, ownUnit.TimeScale, ownUnit.Id, volumeScale: 0.90f, minDist: 14f, maxDist: 70f, bypassEnvironmentMuffle: true);
                }

                if (u < 0.36f)
                {
                    clip = fakeWindupClip;
                    float rate = fakeEngageVisual != null && fakeEngageVisual.Rate > 0.05f ? fakeEngageVisual.Rate : 1.15f;
                    var st = !string.IsNullOrEmpty(clip) ? activeRig.Anim?[clip] : null;
                    float maxT = st != null && st.length > 0.02f ? st.length - 0.01f : 0.40f;
                    clipTime = Mathf.Clamp(slot.Elapsed * rate, 0f, maxT);
                }
                else
                {
                    if (!fakeDashTriggered)
                    {
                        fakeDashTriggered = true;
                        string dashSfx = !string.IsNullOrEmpty(fakeEngageVisual?.DashSound)
                            ? fakeEngageVisual.DashSound
                            : (!string.IsNullOrEmpty(fakeEngageVisual?.ExecuteSound) ? fakeEngageVisual.ExecuteSound : SfxDashFallback);
                        if (!string.IsNullOrEmpty(dashSfx))
                            views?.PlayPositionalSound(dashSfx, worldPos, ownUnit.TimeScale, ownUnit.Id, volumeScale: 0.92f, minDist: 14f, maxDist: 75f, bypassEnvironmentMuffle: true);

                        if (!string.IsNullOrEmpty(fakeEngageVisual?.Effect))
                        {
                            Vector3 fxPos = worldPos + desiredFwd * (fakeEngageVisual.EffectAhead * WorldScale.MetersPerUnit);
                            views?.SpawnTimed(fakeEngageVisual.Effect, ownUnit, -1, null, 0.65f, fxPos, rot, destroyImmediate: false);
                        }
                    }

                    clip = fakeDashClip;
                    float dashElapsed = Mathf.Max(0f, slot.Elapsed - windupDur);
                    float dashRate = fakeEngageVisual != null && fakeEngageVisual.DashRate > 0.05f
                        ? fakeEngageVisual.DashRate
                        : (fakeEngageVisual != null && fakeEngageVisual.Rate > 0.05f ? fakeEngageVisual.Rate : 1.35f);
                    float startOffset = 0f;
                    if (fakeEngageVisual != null)
                    {
                        if (fakeEngageVisual.DashContinuesClip && clip == fakeWindupClip)
                            startOffset = windupDur * Mathf.Max(0.1f, fakeEngageVisual.Rate);
                        if (fakeEngageVisual.DashMinStartTime > startOffset)
                            startOffset = fakeEngageVisual.DashMinStartTime;
                    }
                    var st = !string.IsNullOrEmpty(clip) ? activeRig.Anim?[clip] : null;
                    float maxT = st != null && st.length > 0.02f ? st.length - 0.01f : 0.45f;
                    clipTime = Mathf.Clamp(startOffset + dashElapsed * dashRate, 0f, maxT);
                    if (fakeEngageVisual != null && fakeEngageVisual.DashFreezeAt >= 0f)
                        clipTime = Mathf.Min(clipTime, fakeEngageVisual.DashFreezeAt);
                }

                fakeLastClip = clip;
                fakeLastClipTime = clipTime;
                activeRig.Root.transform.SetPositionAndRotation(worldPos, rot);
                activeRig.Sample(clip, clipTime);
                activeRig.SetOpaqueSolid(true);
                ShowFakeEnemyRing(worldPos, 1f);
                lastPhase = slot.Phase;
                return;
            }

            // Aftermath: crimson/cyan chromatic glitch shatter and rapid dissolve.
            HideFakeRing();
            float afterU = slot.Duration > 1e-4f ? Mathf.Clamp01(slot.Elapsed / slot.Duration) : 1f;
            string shatterClip = !string.IsNullOrEmpty(fakeLastClip)
                ? fakeLastClip
                : TohnoComboCloneRig.PickClip(activeRig.Anim, "attack_1", "attack", "walk", "stand");
            float shatterTime = fakeLastClipTime;
            Vector3 right = rot * Vector3.right;
            Vector3 fwd = rot * Vector3.forward;

            if (!fakeShatterSpawned)
            {
                fakeShatterSpawned = true;
                bool baited = slot.FakeGankBaited;
                float splitLife = baited ? 0.52f : 0.38f;
                float splitAlpha = baited ? 0.76f : 0.56f;
                if (rigPrefab != null)
                {
                    SpawnAfterimage(rigPrefab, worldPos + right * 0.26f, rot, shatterClip, shatterTime,
                        new Color(1.00f, 0.22f, 0.32f, 1f), new Color(0.98f, 0.06f, 0.16f, 1f),
                        splitLife, splitAlpha, velocity: right * 2.05f - fwd * 0.75f);
                    SpawnAfterimage(rigPrefab, worldPos - right * 0.26f, rot, shatterClip, shatterTime,
                        baited ? new Color(0.55f, 0.86f, 1.00f, 1f) : new Color(0.68f, 0.72f, 0.86f, 1f),
                        baited ? new Color(0.28f, 0.64f, 0.96f, 1f) : new Color(0.36f, 0.18f, 0.28f, 1f),
                        splitLife * 0.92f, splitAlpha * 0.92f, velocity: -right * 2.05f - fwd * 0.75f);
                    SpawnAfterimage(rigPrefab, worldPos - fwd * 0.22f, rot, shatterClip, shatterTime,
                        new Color(0.18f, 0.04f, 0.08f, 1f), new Color(0.88f, 0.04f, 0.12f, 1f),
                        splitLife * 1.05f, splitAlpha * 0.84f, velocity: -fwd * 1.85f);
                }
                if (baited)
                {
                    SpawnLocalMdx(views, ownUnit, AbilityVisual.TohnoSajuDeathLineRedMdx, worldPos + Vector3.up * 1.12f, rot * Quaternion.Euler(0f, 0f, -26f), 1.45f, 0.44f);
                    SpawnLocalMdx(views, ownUnit, AbilityVisual.TohnoSajuDeathLineRedMdx, worldPos + Vector3.up * 0.96f, rot * Quaternion.Euler(0f, 24f, 22f), 1.24f, 0.38f);
                    var burst = SpawnLocalMdx(views, ownUnit, MdxBurst, worldPos + Vector3.up * 0.92f, rot * Quaternion.Euler(-90f, 0f, 0f), 0.92f, 0.32f);
                    burst?.SetTint(DangerGlintTint);
                }
                else
                {
                    SpawnLocalMdx(views, ownUnit, AbilityVisual.TohnoSajuDeathLineRedMdx, worldPos + Vector3.up * 1.04f, rot * Quaternion.Euler(0f, 0f, 16f), 1.05f, 0.32f);
                }
            }

            float jitterMag = afterU < 0.32f ? (1f - afterU / 0.32f) * 0.16f : 0f;
            float jitterSign = Mathf.Sin(slot.Elapsed * 55f) >= 0f ? 1f : -1f;
            Vector3 shatterPos = worldPos + right * (jitterSign * jitterMag) - fwd * (afterU * 0.42f);
            float flicker = afterU < 0.28f
                ? ((Mathf.FloorToInt(slot.Elapsed * 36f) & 1) == 0 ? 0.88f : 0.28f)
                : Mathf.Lerp(0.76f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((afterU - 0.28f) / 0.72f)));
            Color shatterTint = slot.FakeGankBaited
                ? Color.Lerp(Color.white, new Color(0.95f, 0.20f, 0.28f, 1f), Mathf.Clamp01(afterU * 1.6f))
                : Color.Lerp(new Color(0.86f, 0.82f, 0.86f, 1f), new Color(0.32f, 0.24f, 0.28f, 1f), afterU);
            Color shatterGlow = slot.FakeGankBaited
                ? new Color(0.92f, 0.08f, 0.16f, 1f)
                : new Color(0.36f, 0.10f, 0.16f, 1f);

            activeRig.Root.transform.SetPositionAndRotation(shatterPos, rot);
            activeRig.Sample(shatterClip, shatterTime);
            activeRig.SetTintedAlpha(flicker, shatterTint, shatterGlow);
            lastPhase = slot.Phase;
        }

        static void StepPhantomNanaya(Simulation world, Unit ownUnit, UnitViews views, MansionIllusionSlot slot, float dt)
        {
            HideFakeRing();
            GameObject prefab = views?.ResolveTohnoShikiModel(1);
            if (activeRig == null || rigKind != MansionIllusionKind.PhantomNanaya)
            {
                DestroyActiveRig();
                if (prefab == null) return;
                activeRig = TohnoComboCloneRig.Spawn(prefab, "MansionIllusionPhantomNanaya", isTohnoCaster: false);
                rigKind = MansionIllusionKind.PhantomNanaya;
                rigLoadout = string.Empty;
                rigPrefab = prefab;
                animClock = 0f;
                lastPhase = MansionIllusionPhase.None;
                primaryPhantom.Reset();
                secondaryPhantom.Reset();
            }
            if (activeRig?.Root == null) return;

            animClock += dt;
            bool enteredQte = lastPhase != MansionIllusionPhase.FieldQte && slot.Phase == MansionIllusionPhase.FieldQte;
            if (enteredQte)
            {
                PlayLocal2DPathOrSynth(SfxHeartbeat, heartbeatSynthClip,
                    volume: slot.QteIsDouble ? 0.94f : 0.88f,
                    pitch: slot.QteIsDouble ? 1.16f : 1.12f);
            }

            Vector3 anchor1World = WorldScale.ToWorld(slot.AnchorPos);
            Vector3 startWorld = WorldScale.ToWorld(slot.AnchorStartPos);
            var ownTr = views?.Drawn(ownUnit.Id, out _);
            Vector3 heroWorld = ownTr != null ? ownTr.position : WorldScale.ToWorld(ownUnit.Position);
            Vector3 flightDir = heroWorld - startWorld;
            flightDir.y = 0f;
            Vector3 dir1 = flightDir.sqrMagnitude > 1e-4f
                ? flightDir.normalized
                : (slot.Facing.LengthSquared() > 1e-4f ? new Vector3(slot.Facing.X, 0f, slot.Facing.Y).normalized : Vector3.forward);

            bool wholeWin = slot.Phase == MansionIllusionPhase.Aftermath
                && (slot.QteLastJudge == QteJudge.Perfect || slot.QteLastJudge == QteJudge.Good);

            StepPhantomNanayaSlot(ownUnit, views, prefab, activeRig, primaryPhantom, slot,
                heroWorld, anchor1World, dir1,
                isParried: slot.QteKey1Done || wholeWin,
                parryAge: slot.QteKey1Done ? slot.QteParry1Age : slot.Elapsed,
                enteredQte, playLaunchAudio: true);

            if (slot.QteIsDouble)
            {
                if (secondaryPhantomRig == null && prefab != null)
                {
                    secondaryPhantomRig = TohnoComboCloneRig.Spawn(prefab, "MansionIllusionPhantomNanaya_2", isTohnoCaster: false);
                    secondaryPhantom.Reset();
                }
                if (secondaryPhantomRig?.Root != null)
                {
                    Vector3 anchor2World = WorldScale.ToWorld(slot.GetPhantomSecondaryPos(ownUnit));
                    StepPhantomNanayaSlot(ownUnit, views, prefab, secondaryPhantomRig, secondaryPhantom, slot,
                        heroWorld, anchor2World, -dir1,
                        isParried: slot.QteKey2Done || wholeWin,
                        parryAge: slot.QteKey2Done ? slot.QteParry2Age : slot.Elapsed,
                        enteredQte, playLaunchAudio: false);
                }
            }
            else if (secondaryPhantomRig?.Root != null && secondaryPhantomRig.Root.activeSelf)
            {
                secondaryPhantomRig.Root.SetActive(false);
                secondaryPhantom.Reset();
            }

            lastPhase = slot.Phase;
        }

        static void StepPhantomNanayaSlot(
            Unit ownUnit,
            UnitViews views,
            GameObject prefab,
            TohnoComboCloneRig rig,
            PhantomRigState state,
            MansionIllusionSlot slot,
            Vector3 heroWorld,
            Vector3 anchorWorld,
            Vector3 dirNorm,
            bool isParried,
            float parryAge,
            bool enteredQte,
            bool playLaunchAudio)
        {
            Quaternion baseYawRot = Quaternion.LookRotation(dirNorm, Vector3.up);
            float refGroundY = heroWorld.y;
            float heightY;
            float pitchDeg;
            float alpha;
            Color tint;
            Color glow;
            string clip;
            float clipTime;
            Vector3 worldPos = new Vector3(anchorWorld.x, refGroundY, anchorWorld.z);

            if (isParried)
            {
                float dur = Mathf.Max(0.10f, TohnoMansionEventState.IllusionPhantomAftermath);
                float u = Mathf.Clamp01(parryAge / dur);
                alpha = Mathf.Lerp(0.96f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.16f) / 0.84f)));
                state.HasLastGhostPos = false;
                state.LaunchVfxDone = false;
                if (alpha <= 0.004f)
                {
                    if (rig.Root.activeSelf) rig.Root.SetActive(false);
                    return;
                }

                if (state.HitStopRemaining > 0f)
                {
                    worldPos = new Vector3(heroWorld.x, refGroundY, heroWorld.z) - dirNorm * 1.35f;
                    heightY = 0.92f;
                    pitchDeg = 14f;
                    tint = new Color(0.86f, 0.96f, 1.00f, 1f);
                    glow = new Color(0.45f, 0.90f, 1.00f, 1f);
                    clip = TohnoComboCloneRig.PickClip(rig.Anim, "spell_throw_five", "stand_hit_1");
                    clipTime = 0.94f;
                }
                else
                {
                    float postU = Mathf.Clamp01((parryAge - 0.065f) / Mathf.Max(0.10f, dur - 0.065f));
                    float push = 1f - (1f - postU) * (1f - postU);
                    Vector3 clashBase = new Vector3(heroWorld.x, refGroundY, heroWorld.z) - dirNorm * 1.35f;
                    worldPos = clashBase - dirNorm * (push * 2.85f);
                    heightY = Mathf.Lerp(0.92f, 0.25f, postU) + Mathf.Sin(postU * Mathf.PI) * 0.42f;
                    pitchDeg = Mathf.Lerp(-16f, -4f, postU);
                    tint = ParryTint;
                    glow = ParryGlow;
                    clip = TohnoComboCloneRig.PickClip(rig.Anim, "stand_hit_1", "stand", "spell_four");
                    clipTime = 0.04f + postU * 0.42f;

                    if (prefab != null && state.WinRecoilGhosts < 2 && postU >= (state.WinRecoilGhosts == 0 ? 0.14f : 0.36f))
                    {
                        state.WinRecoilGhosts++;
                        SpawnAfterimage(prefab, new Vector3(worldPos.x, refGroundY + heightY, worldPos.z),
                            baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                            ParryTint, ParryGlow, 0.34f, startAlpha: 0.48f);
                    }
                }
            }
            else if (slot.Phase == MansionIllusionPhase.Telegraph)
            {
                float u = slot.Duration > 1e-4f ? Mathf.Clamp01(slot.Elapsed / slot.Duration) : 1f;
                heightY = Mathf.Lerp(3.10f, 1.45f, u);
                pitchDeg = Mathf.Lerp(12f, 16f, u);
                alpha = Mathf.Lerp(0.08f, 0.96f, Mathf.Clamp01(u * 2.8f));
                tint = Color.white;
                glow = new Color(0.55f, 0.14f, 0.22f, 1f);
                clip = TohnoComboCloneRig.PickClip(rig.Anim, "spell_throw_five", "spell_four", "attack");
                clipTime = clip == "spell_throw_five" ? Mathf.Lerp(0.45f, 0.78f, u) : (0.10f + u * 0.30f);
                state.FailExitDone = false;
                state.WinRecoilGhosts = 0;

                Vector3 airPos = new Vector3(worldPos.x, refGroundY + heightY, worldPos.z);
                if (!state.LaunchVfxDone)
                {
                    state.LaunchVfxDone = true;
                    Vector3 launchAir = airPos + Vector3.up * 0.50f;
                    Quaternion vertRot = baseYawRot * Quaternion.Euler(-90f, 0f, 0f);
                    SpawnLocalMdx(views, ownUnit, MdxSprintRing, launchAir, vertRot, 0.90f, 0.32f);
                    var launchBurst = SpawnLocalMdx(views, ownUnit, MdxBurst, launchAir, vertRot, 0.52f, 0.32f);
                    if (launchBurst != null) { launchBurst.BindClock(ownUnit.Id, 2.50f); launchBurst.TimeScale = 2.50f; }
                    SpawnLocalMdx(views, ownUnit, MdxSonicCone, launchAir + dirNorm * 0.18f, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), 1.02f, 0.28f);
                    if (playLaunchAudio)
                    {
                        EnsureSharedAudio();
                        PlayLocal2DClip(nanayaWhisperClip, volume: 0.72f, pitch: slot.QteIsDouble ? 1.08f : 1.04f);
                    }
                }

                if (prefab != null && state.TryStepGhostDistance(airPos, spacingMeters: 0.85f))
                {
                    SpawnAfterimage(prefab, airPos, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                        GhostTint, new Color(0.65f, 0.14f, 0.22f, 1f), 0.38f, startAlpha: 0.56f);
                }
            }
            else if (slot.Phase == MansionIllusionPhase.FieldQte)
            {
                float u = slot.Duration > 1e-4f ? Mathf.Clamp01(slot.Elapsed / slot.Duration) : 0.5f;
                float ease = 1f - (1f - u) * (1f - u);
                heightY = Mathf.Lerp(1.45f, 0.85f, ease);
                pitchDeg = Mathf.Lerp(16f, 18f, ease);
                alpha = 0.96f;
                tint = Color.white;
                glow = new Color(0.75f, 0.14f, 0.24f, 1f);
                clip = TohnoComboCloneRig.PickClip(rig.Anim, "spell_throw_five", "spell_four", "attack");
                clipTime = clip == "spell_throw_five" ? Mathf.Lerp(0.78f, 0.98f, u) : (0.28f + u * 0.20f);
                state.FailExitDone = false;
                state.WinRecoilGhosts = 0;

                Vector3 airPos = new Vector3(worldPos.x, refGroundY + heightY, worldPos.z);
                if (enteredQte)
                {
                    var glint = SpawnLocalMdx(views, ownUnit, MdxStarFlash, airPos + dirNorm * 0.45f + Vector3.up * 0.35f, baseYawRot, 1.05f, 0.30f);
                    glint?.SetTint(DangerGlintTint);
                }

                if (prefab != null && state.TryStepGhostDistance(airPos, spacingMeters: 0.85f))
                {
                    SpawnAfterimage(prefab, airPos, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                        GhostTint, new Color(0.72f, 0.16f, 0.24f, 1f), 0.36f, startAlpha: 0.48f);
                }
            }
            else
            {
                // Fail Aftermath: slash-through landing & lingering exit clone.
                float u = slot.Duration > 1e-4f ? Mathf.Clamp01(slot.Elapsed / slot.Duration) : 1f;
                bool inHitStop = state.HitStopRemaining > 0f;
                alpha = Mathf.Lerp(0.96f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.16f) / 0.84f)));
                state.HasLastGhostPos = false;
                state.LaunchVfxDone = false;

                float postElapsed = Mathf.Max(0f, slot.Elapsed - 0.055f);
                float dashT = inHitStop ? 0.10f : Mathf.Clamp01(postElapsed / 0.16f);
                float dashEase = 1f - (1f - dashT) * (1f - dashT);
                Vector3 throughEnd = heroWorld + dirNorm * 2.25f;
                worldPos = Vector3.Lerp(anchorWorld, throughEnd, dashEase);
                worldPos.y = WorldScale.GroundY(worldPos.x, worldPos.z);
                heightY = Mathf.Lerp(0.85f, 0f, dashEase);
                pitchDeg = Mathf.Lerp(14f, 0f, dashEase);
                tint = Color.white;
                glow = GhostGlow;
                clip = TohnoComboCloneRig.PickClip(rig.Anim, "spell_slam_five", "spell_throw_six", "spell_six");
                clipTime = clip == "spell_slam_five" ? (0.24f + u * 0.34f) : 0.06f;

                if (prefab != null && !state.FailExitDone && !inHitStop && dashT > 0.20f)
                {
                    state.FailExitDone = true;
                    Vector3 clonePos = heroWorld + dirNorm * 0.65f;
                    clonePos.y = WorldScale.GroundY(clonePos.x, clonePos.z);
                    string exitClip = TohnoComboCloneRig.PickClip(rig.Anim, "spell_throw_six", "spell_six", "spell_four");
                    float exitTime = exitClip == "spell_throw_six" ? 0.06f : 0.22f;
                    SpawnAfterimage(prefab, clonePos, baseYawRot, exitClip, exitTime,
                        GhostTint, new Color(0.68f, 0.14f, 0.22f, 1f), 0.54f, startAlpha: 0.58f);
                }
            }

            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            Quaternion rot = baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f);
            rig.Root.transform.SetPositionAndRotation(new Vector3(worldPos.x, worldPos.y + heightY, worldPos.z), rot);
            rig.Sample(clip, clipTime);
            rig.SetTintedAlpha(alpha, tint, glow);
        }

        static void AdvanceSeenCueId(Simulation world)
        {
            if (!ReferenceEquals(world, lastCueWorld))
            {
                lastCueWorld = world;
                lastSeenCueId = 0u;
            }
            var events = world.Events;
            for (int i = events.Count - 1; i >= 0; i--)
            {
                if (events[i].Id > lastSeenCueId)
                {
                    lastSeenCueId = events[i].Id;
                    break;
                }
            }
        }

        static void ConsumeLocalIllusionCues(Simulation world, Unit ownUnit, UnitViews views)
        {
            if (!ReferenceEquals(world, lastCueWorld))
            {
                lastCueWorld = world;
                lastSeenCueId = 0u;
            }

            var events = world.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Id <= lastSeenCueId) continue;
                lastSeenCueId = ev.Id;
                if (ev.Kind != SimEventKind.MansionCue || ev.UnitId != ownUnit.Id) continue;

                EnsureSharedAudio();
                Vector3 cueWorld = WorldScale.ToWorld(ev.Position != default ? ev.Position : ownUnit.Position);
                Vector3 heroWorld = WorldScale.ToWorld(ownUnit.Position);

                switch (ev.SecondaryId)
                {
                    case TohnoMansionEventState.CueIllusionQtePartialWin:
                    case TohnoMansionEventState.CueIllusionQteWin:
                    {
                        bool isFinalWin = ev.SecondaryId == TohnoMansionEventState.CueIllusionQteWin;
                        var slot = world.Rounds.TohnoMansionEvent.FindIllusionSlot(ownUnit.Id);
                        bool isDouble = slot != null && slot.QteIsDouble;
                        if (slot != null)
                        {
                            if (!isDouble)
                            {
                                primaryPhantom.HitStopRemaining = 0.065f;
                                primaryPhantom.WinRecoilGhosts = 0;
                            }
                            else
                            {
                                var cueSim = ev.Position != default ? ev.Position : slot.AnchorPos;
                                float d1 = Num.Vector2.DistanceSquared(cueSim, slot.AnchorPos);
                                float d2 = Num.Vector2.DistanceSquared(cueSim, slot.GetPhantomSecondaryPos(ownUnit));
                                var hitState = d1 <= d2 ? primaryPhantom : secondaryPhantom;
                                hitState.HitStopRemaining = 0.065f;
                                hitState.WinRecoilGhosts = 0;
                                if (isFinalWin)
                                {
                                    if (slot.QteKey1Done && slot.QteParry1Age < 0.08f && primaryPhantom.HitStopRemaining <= 0f)
                                        primaryPhantom.HitStopRemaining = 0.065f;
                                    if (slot.QteKey2Done && slot.QteParry2Age < 0.08f && secondaryPhantom.HitStopRemaining <= 0f)
                                        secondaryPhantom.HitStopRemaining = 0.065f;
                                }
                            }
                        }

                        float pitchBoost = isFinalWin && isDouble ? 0.06f : 0f;
                        PlayLocal2DPathOrSynth(SfxParryClash, mirrorCrackClip, volume: 0.90f, pitch: 1.04f + pitchBoost);
                        PlayLocal2DClip(mirrorCrackClip, volume: isFinalWin ? 0.52f : 0.42f, pitch: 1.18f + pitchBoost);
                        Vector3 clashPos = Vector3.Lerp(heroWorld, cueWorld, 0.45f) + Vector3.up * 1.15f;
                        var star = SpawnLocalMdx(views, ownUnit, MdxStarFlash, clashPos, Quaternion.identity, 1.45f, 0.34f);
                        star?.SetTint(ParryStarTint);
                        var wave = SpawnLocalMdx(views, ownUnit, MdxBurst, clashPos, Quaternion.Euler(-90f, 0f, 0f), 0.78f, 0.32f);
                        wave?.SetTint(ParryStarTint);
                        GameHud.TriggerScreenFlash(new Color(0.68f, 0.96f, 1.00f, isFinalWin ? 0.24f : 0.16f), new Color(0.40f, 0.90f, 1.00f, 0f), 0.10f);
                        FollowCamera.Shake(isFinalWin ? 5.5f : 4.2f, isFinalWin ? 0.16f : 0.12f);
                        break;
                    }
                    case TohnoMansionEventState.CueIllusionQteFail:
                    {
                        var slot = world.Rounds.TohnoMansionEvent.FindIllusionSlot(ownUnit.Id);
                        bool hit1 = slot == null || !slot.QteIsDouble || !slot.QteKey1Done;
                        bool hit2 = slot != null && slot.QteIsDouble && !slot.QteKey2Done;
                        if (!hit1 && !hit2) hit1 = true;
                        bool twinHit = hit1 && hit2;

                        Vector3 refOrigin = slot != null && slot.AnchorStartPos != default
                            ? WorldScale.ToWorld(slot.AnchorStartPos)
                            : cueWorld;
                        Vector3 slashDir = heroWorld - refOrigin;
                        slashDir.y = 0f;
                        if (slashDir.sqrMagnitude < 1e-4f) slashDir = Vector3.forward;
                        else slashDir.Normalize();

                        PlayLocal2DPathOrSynth(SfxFinalSlice, mirrorCrackClip, volume: 0.92f, pitch: 0.96f);
                        if (twinHit)
                            PlayLocal2DPathOrSynth(SfxFinalSlice, mirrorCrackClip, volume: 0.78f, pitch: 1.12f);
                        PlayLocal2DClip(nanayaWhisperClip, volume: 0.78f, pitch: 0.94f);
                        if (hit1)
                        {
                            primaryPhantom.HitStopRemaining = 0.055f;
                            SpawnHitSlashVfx(views, ownUnit, heroWorld, slashDir);
                            SpawnLocalMdx(views, ownUnit, MdxPaBlood, heroWorld + Vector3.up * 1.0f, Quaternion.LookRotation(slashDir, Vector3.up), 1.15f, 0.48f);
                        }
                        if (hit2)
                        {
                            secondaryPhantom.HitStopRemaining = 0.055f;
                            SpawnHitSlashVfx(views, ownUnit, heroWorld, -slashDir);
                            SpawnLocalMdx(views, ownUnit, MdxPaBlood, heroWorld + Vector3.up * 1.0f, Quaternion.LookRotation(-slashDir, Vector3.up), 1.15f, 0.48f);
                        }
                        FollowCamera.Shake(twinHit ? 11.5f : 9.5f, twinHit ? 0.28f : 0.24f);
                        break;
                    }
                    case TohnoMansionEventState.CueIllusionFakeGankBaited:
                    {
                        PlayLocal2DClip(mirrorCrackClip, volume: 0.86f, pitch: 1.02f);
                        PlayLocal2DClip(nanayaWhisperClip, volume: 0.76f, pitch: 1.08f);
                        FollowCamera.Shake(4.2f, 0.14f);
                        break;
                    }
                    case TohnoMansionEventState.CueIllusionFakeGankSawThrough:
                    {
                        PlayLocal2DClip(mirrorCrackClip, volume: 0.55f, pitch: 0.85f);
                        break;
                    }
                }
            }
        }

        static void SpawnHitSlashVfx(UnitViews views, Unit ownUnit, Vector3 victimGround, Vector3 dashDir)
        {
            Vector3 victimChest = victimGround + Vector3.up * 1.05f;
            float pitchRad = 38f * Mathf.Deg2Rad;
            Vector3 diveDir3D = (dashDir * Mathf.Cos(pitchRad) - Vector3.up * Mathf.Sin(pitchRad)).normalized;
            const float beamLength = 7.2f;
            Vector3 startPos = victimChest - diveDir3D * (beamLength * 0.52f);
            Vector3 endPos = victimChest + diveDir3D * (beamLength * 0.48f);
            Quaternion rot = Quaternion.LookRotation(dashDir, Vector3.up);

            var fx = views != null
                ? views.SpawnTimed(VfxHitSlash, ownUnit, -1, null, 0.52f, victimChest, rot, destroyImmediate: false)
                : VfxPlayer.Play(VfxHitSlash, victimChest, rot);
            if (fx != null)
            {
                fx.SetControlPoint(3, startPos, rot);
                fx.SetControlPoint(5, endPos, rot);
            }
        }

        static VfxPlayer.Effect SpawnLocalMdx(UnitViews views, Unit ownUnit, string path, Vector3 pos, Quaternion rot, float scale, float duration)
        {
            var fx = views != null
                ? views.SpawnTimed(path, ownUnit, -1, null, duration, pos, rot, destroyImmediate: true)
                : VfxPlayer.Play(path, pos, rot);
            if (fx != null) fx.Scale = scale;
            return fx;
        }

        static void ResolveFakeGankProfile(Simulation world, Unit mimicked, Animation anim)
        {
            fakeEngageVisual = null;
            fakeWalkClip = mimicked != null
                ? UnitViews.ResolveWalkClip(world, mimicked, anim, out fakeWalkSpeedMult)
                : null;
            if (string.IsNullOrEmpty(fakeWalkClip) || anim == null || anim[fakeWalkClip] == null)
            {
                fakeWalkClip = TohnoComboCloneRig.PickClip(anim, "walk", "run", "lancer2_walk", "walk_1", "move", "stand");
                fakeWalkSpeedMult = 1f;
            }

            AbilityVisual bestDash = null;
            AbilityVisual bestCast = null;
            if (mimicked != null && anim != null)
            {
                var slots = Loadouts.Slots(mimicked.Loadout);
                int check = Mathf.Min(4, slots.Count);
                for (int si = 0; si < check; si++)
                {
                    var av = AbilityVisual.ForSlot(world, mimicked, slots[si], out _);
                    if (av == null) continue;
                    bool hasDash = !string.IsNullOrEmpty(av.DashClip) && anim[av.DashClip] != null;
                    bool hasClip = !string.IsNullOrEmpty(av.Clip) && anim[av.Clip] != null;
                    bool looksLikeDash = hasClip && (av.Clip.IndexOf("dash", StringComparison.OrdinalIgnoreCase) >= 0
                        || av.Clip.IndexOf("lunge", StringComparison.OrdinalIgnoreCase) >= 0
                        || av.Clip.IndexOf("charge", StringComparison.OrdinalIgnoreCase) >= 0);
                    if ((hasDash || looksLikeDash) && bestDash == null) bestDash = av;
                    if (hasClip && bestCast == null) bestCast = av;
                }
            }

            fakeEngageVisual = bestDash ?? bestCast;
            if (fakeEngageVisual != null && anim != null)
            {
                fakeWindupClip = !string.IsNullOrEmpty(fakeEngageVisual.Clip) && anim[fakeEngageVisual.Clip] != null
                    ? fakeEngageVisual.Clip
                    : fakeEngageVisual.DashClip;
                fakeDashClip = !string.IsNullOrEmpty(fakeEngageVisual.DashClip) && anim[fakeEngageVisual.DashClip] != null
                    ? fakeEngageVisual.DashClip
                    : fakeWindupClip;
            }
            else
            {
                fakeWindupClip = TohnoComboCloneRig.PickClip(anim, "spell_four", "attack_1", "attack", "stand");
                fakeDashClip = TohnoComboCloneRig.PickClip(anim, "spell_two", "spell_throw_five", "spell_four", "attack_1", "walk");
            }
        }

        static void SpawnAfterimage(GameObject prefab, Vector3 pos, Quaternion rot, string clip, float clipTime,
            Color tint, Color glow, float lifetime, float startAlpha, Vector3 velocity = default)
        {
            HookEditorReload();
            int idx = afterimageCursor++ % MaxAfterimages;
            var slot = afterimages[idx] ??= new AfterimageSlot();
            if (slot.Rig == null || slot.Prefab != prefab)
            {
                slot.Rig?.DestroyRig();
                slot.Rig = TohnoComboCloneRig.Spawn(prefab, $"MansionIllusionGhost_{idx}", isTohnoCaster: false);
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

        static void StepAfterimages(float dt)
        {
            for (int i = 0; i < afterimages.Length; i++)
            {
                var slot = afterimages[i];
                if (slot == null || !slot.Active || slot.Rig?.Root == null) continue;
                slot.Age += dt;
                if (slot.Age >= slot.Lifetime)
                {
                    slot.Active = false;
                    slot.Rig.Root.SetActive(false);
                    continue;
                }
                if (slot.Velocity.sqrMagnitude > 1e-5f && dt > 0f)
                {
                    float damp = Mathf.Clamp01(1f - slot.Age / slot.Lifetime);
                    slot.Rig.Root.transform.position += slot.Velocity * (dt * damp);
                }
                float t = 1f - slot.Age / slot.Lifetime;
                slot.Rig.SetTintedAlpha(slot.StartAlpha * t * t, slot.Tint, slot.Glow);
            }
        }

        static void ShowFakeEnemyRing(Vector3 worldPos, float alpha)
        {
            if (!GameSettings.Current.SelectionRings || alpha <= 0.01f)
            {
                HideFakeRing();
                return;
            }
            EnsureFakeRing();
            if (fakeRingGo == null || fakeRingRenderer == null) return;
            if (!fakeRingGo.activeSelf) fakeRingGo.SetActive(true);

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
            ringPropBlock.Clear();
            Color col = new Color(0.96f, 0.30f, 0.26f, 0.94f * Mathf.Clamp01(alpha));
            ringPropBlock.SetColor(BaseColorId, col);
            ringPropBlock.SetColor(ColorId, col);
            fakeRingRenderer.SetPropertyBlock(ringPropBlock);
        }

        static void HideFakeRing()
        {
            if (fakeRingGo != null && fakeRingGo.activeSelf)
                fakeRingGo.SetActive(false);
        }

        static void EnsureFakeRing()
        {
            if (fakeRingGo != null) return;
            HookEditorReload();
            if (sharedRingMesh == null)
            {
                sharedRingMesh = new Mesh
                {
                    name = "MansionIllusionRingQuad",
                    hideFlags = HideFlags.HideAndDontSave,
                    vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                    uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                    normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 },
                };
                sharedRingMesh.RecalculateBounds();
            }
            if (sharedRingMat == null)
            {
                var shader = ViewRuntimeUtils.ResolveShader("SelectionRing", "Fbt/SelectionRing", "Sprites/Default");
                if (shader != null)
                    sharedRingMat = new Material(shader) { name = "MansionIllusionRingMat", hideFlags = HideFlags.HideAndDontSave };
            }
            if (sharedRingMesh == null || sharedRingMat == null) return;

            fakeRingGo = new GameObject("MansionIllusionFakeEnemyRing") { hideFlags = HideFlags.DontSave };
            fakeRingGo.transform.localScale = new Vector3(1.28f, 1f, 1.28f);
            fakeRingGo.AddComponent<MeshFilter>().sharedMesh = sharedRingMesh;
            fakeRingRenderer = fakeRingGo.AddComponent<MeshRenderer>();
            fakeRingRenderer.sharedMaterial = sharedRingMat;
            fakeRingRenderer.shadowCastingMode = ShadowCastingMode.Off;
            fakeRingRenderer.receiveShadows = false;
            fakeRingGo.SetActive(false);
        }

        static void EnsureSharedAudio()
        {
            HookEditorReload();
            if (mirrorCrackClip == null) mirrorCrackClip = TohnoVoidAudioSynth.BuildMirrorCrackClip();
            if (nanayaWhisperClip == null) nanayaWhisperClip = TohnoVoidAudioSynth.BuildNanayaWhisperClip();
            if (heartbeatSynthClip == null) heartbeatSynthClip = TohnoVoidAudioSynth.BuildHeartbeatClip();
            if (audioHost == null)
            {
                audioHost = new GameObject("MansionIllusionAudio") { hideFlags = HideFlags.DontSave };
                localAudioSource = audioHost.AddComponent<AudioSource>();
                localAudioSource.playOnAwake = false;
                localAudioSource.spatialBlend = 0f;
                localAudioSource.bypassListenerEffects = true;
                localAudioSource.priority = 32;
            }
        }

        static void PlayLocal2DPathOrSynth(string clipPath, AudioClip fallbackSynth, float volume, float pitch)
        {
            EnsureSharedAudio();
            var clip = !string.IsNullOrEmpty(clipPath) ? UnitViews.LoadClip(clipPath) : null;
            PlayLocal2DClip(clip != null ? clip : fallbackSynth, volume, pitch);
        }

        static void PlayLocal2DClip(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || localAudioSource == null || !Application.isPlaying) return;
            localAudioSource.pitch = pitch;
            localAudioSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volume);
        }

        static void HookEditorReload()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
        }
    }
}
