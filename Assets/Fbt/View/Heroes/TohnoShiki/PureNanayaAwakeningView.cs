using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 visual-only presentation of <c>jo_fbt</c> Nanaya G (<c>A0AV</c> / <c>Trig_QY_G</c>,
    /// Gawol Sipya, <c>13.50 s</c> = <c>810</c> ticks @ 60 Hz) triggered on evolving into
    /// <see cref="TohnoEvolution.PureNanaya"/>:
    /// <list type="bullet">
    /// <item><c>0.00–1.00 s</c> (ticks <c>0–60</c>): Base Tohno (<c>toono_shiki2.fbx</c>) sits down
    /// (<c>death</c>, WC3 seq #4, <c>1.133 s</c>), owner camera drops to <c>AoA 0°</c>, <c>dist 260u</c>,
    /// <c>FoV 90°</c> (4:3 Hor+), orbiting <c>rot +150°→+180°</c>, <c>z 110→80u</c>, <c>roll 8°→0°</c> over <c>5.00 s</c>
    /// with HUD hidden, <c>DreamFilter_Mask</c> fade, and <c>QY-T1.mp3</c>.</item>
    /// <item><c>1.00–11.50 s</c> (ticks <c>60–690</c>): <c>war3mapimported/orgia mode6.mdx</c> attaches to
    /// origin (visible to all out of fog) while 22 accelerating fullscreen <c>QY-0..13</c> CG flashes and
    /// <c>QY-T2.mp3</c> heartbeats play for the owning player, culminating in a <c>1.00 s</c> hold on
    /// <c>qy_13</c> (<c>―――さあ、殺し合おう。</c>).</item>
    /// <item><c>11.50–13.50 s</c> (ticks <c>690–810</c>): Pure Nanaya (<c>qiye1.fbx</c>) stands up
    /// (<c>stand</c>), camera and HUD restore immediately (<c>ResetToGameCamera 0.00 s</c>), <c>Black_mask</c>
    /// fades from black over <c>2.50 s</c>, <c>QY-T3</c> + <c>QY-T2</c> + <c>YY-F3</c> + <c>QY-T</c>
    /// (<c>さあ、殺し合おう</c>) play, a white sitting ghost (<c>death @ 0.70 s</c>) fades from alpha
    /// <c>150/255 → 0</c> over <c>11.60–12.20 s</c>, and <c>orgia mode6.mdx</c> stops into its native
    /// <c>0.633 s</c> <c>Death</c> sequence at <c>12.50 s</c>.</item>
    /// </list>
    /// </summary>
    internal sealed class PureNanayaAwakeningView
    {
        const float Wc3ToMeters = PureNanayaCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        const float Aspect4x3 = 4f / 3f;

        const string MdxOrgiaAura = AbilityVisual.TrueTohnoOrgiaMdx;
        const float OrgiaAuraScale = 0.95f; // WC3 UnitUI.slk E01L modelScale = 0.95 (A03N origin attachment)
        const string MaskDreamFilter = "Hud/CameraMasks/dream_filter_mask";
        const string SfxStart = "TohnoShiki/QY-T1";
        const string SfxHeartbeat = "TohnoShiki/QY-T2";
        const string SfxRevealClick = "TohnoShiki/QY-T3";
        const string SfxRevealBurst = "TohnoShiki/YY-F3";
        const string SfxRevealVoice = "TohnoShiki/QY-T";

        // Allow normal first-frame sync (StepAbility increments tick 1->2 before LateUpdate) to still fire T=0 / T=11.50 cues,
        // while genuine late-join/reconnect snapshots past this grace skip already-elapsed audio cues.
        const int LateJoinGraceTicks = 15; // 0.25 s @ 60 Hz

        const string ClipSit = "death";   // WC3 qiye1 / Toono shiki2 seq #4 (1.133 s)
        const string ClipStand = "stand"; // WC3 qiye1 seq #0 (2.000 s)

        // Exact WC3 ghost parameters (war3map.j:134398-134403 & 133843-133864):
        // anim #4 @ 7.00x for 0.10 s -> frozen at 0.70 s; white alpha 150 -> 0 by -5 / 0.02 s = 0.60 s.
        const float GhostSampleTime = 0.70f;
        const float GhostRevealStartSec = (TohnoShikiD.AwakeningStandUpTick + 6) * Simulation.TickDt; // 11.60 s
        const float GhostFadeDuration = 0.60f;
        const float GhostStartAlpha = 150f / 255f;

        const float CameraOrbitDuration = 5.00f;
        const float BlackFadeDuration = 2.50f;
        const float DreamFilterDuration = 2.50f;
        const float MontageFilterDuration = 100.0f;

        static readonly Color FlashBlackOpaque = Color.black;
        static readonly Color FlashBlackClear = new Color(0f, 0f, 0f, 0f);
        static readonly Color FlashWhiteOpaque = Color.white;
        static readonly Color GhostTint = Color.white;
        static readonly Color GhostGlow = new Color(0.10f, 0.12f, 0.18f, 1f);

        struct FlashBeat
        {
            public readonly int Tick;
            public readonly string MaskPath;

            public FlashBeat(int tick, string maskPath)
            {
                Tick = tick;
                MaskPath = maskPath;
            }
        }

        // Exact 22-beat schedule from H:\jo_fbt\war3map.j Trig_QY_GFunc006Func021T (1.00 s) + Func009T (0.70..9.50 s).
        static readonly FlashBeat[] MontageFlashes =
        {
            new FlashBeat(60,  "Hud/CameraMasks/qy_12"), //  1.00 s (t2 0.00)
            new FlashBeat(102, "Hud/CameraMasks/qy_11"), //  1.70 s (t2 0.70)
            new FlashBeat(144, "Hud/CameraMasks/qy_9"),  //  2.40 s (t2 1.40)
            new FlashBeat(186, "Hud/CameraMasks/qy_8"),  //  3.10 s (t2 2.10)
            new FlashBeat(228, "Hud/CameraMasks/qy_7"),  //  3.80 s (t2 2.80)
            new FlashBeat(270, "Hud/CameraMasks/qy_6"),  //  4.50 s (t2 3.50)
            new FlashBeat(300, "Hud/CameraMasks/qy_5"),  //  5.00 s (t2 4.00)
            new FlashBeat(330, "Hud/CameraMasks/qy_11"), //  5.50 s (t2 4.50)
            new FlashBeat(360, "Hud/CameraMasks/qy_4"),  //  6.00 s (t2 5.00)
            new FlashBeat(390, "Hud/CameraMasks/qy_3"),  //  6.50 s (t2 5.50)
            new FlashBeat(420, "Hud/CameraMasks/qy_2"),  //  7.00 s (t2 6.00)
            new FlashBeat(450, "Hud/CameraMasks/qy_7"),  //  7.50 s (t2 6.50)
            new FlashBeat(474, "Hud/CameraMasks/qy_1"),  //  7.90 s (t2 6.90)
            new FlashBeat(498, "Hud/CameraMasks/qy_5"),  //  8.30 s (t2 7.30)
            new FlashBeat(522, "Hud/CameraMasks/qy_7"),  //  8.70 s (t2 7.70)
            new FlashBeat(540, "Hud/CameraMasks/qy_9"),  //  9.00 s (t2 8.00)
            new FlashBeat(558, "Hud/CameraMasks/qy_2"),  //  9.30 s (t2 8.30)
            new FlashBeat(576, "Hud/CameraMasks/qy_0"),  //  9.60 s (t2 8.60)
            new FlashBeat(594, "Hud/CameraMasks/qy_12"), //  9.90 s (t2 8.90)
            new FlashBeat(606, "Hud/CameraMasks/qy_9"),  // 10.10 s (t2 9.10)
            new FlashBeat(618, "Hud/CameraMasks/qy_7"),  // 10.30 s (t2 9.30)
            new FlashBeat(630, "Hud/CameraMasks/qy_13"), // 10.50 s (t2 9.50) — 1.00 s hold on "―――さあ、殺し合おう。"
        };

        TohnoComboCloneRig sitRig;
        TohnoComboCloneRig standRig;
        TohnoComboCloneRig ghostRig;
        VfxPlayer.Effect auraFx;

        bool active;
        bool ownsOpaqueMontageFlash;
        bool isPaused;
        bool startCueFired;
        bool revealCueFired;
        bool auraStopped;
        int nextFlashIndex;
        int lastElapsedTicks = -1;
        float visualElapsed;

        public bool HidesCasterMesh => active;

        internal static void PrewarmMasks()
        {
            HudAssets.LoadTexture(MaskDreamFilter);
            for (int i = 0; i < MontageFlashes.Length; i++)
                HudAssets.LoadTexture(MontageFlashes[i].MaskPath);
        }

        public void Reset(bool destroyImmediate)
        {
            if (ownsOpaqueMontageFlash)
            {
                ownsOpaqueMontageFlash = false;
                GameHud.ClearScreenFlash();
            }
            ReleaseAura(destroyImmediate);
            DestroyClones();
            active = false;
            startCueFired = false;
            revealCueFired = false;
            auraStopped = false;
            nextFlashIndex = 0;
            lastElapsedTicks = -1;
            visualElapsed = 0f;
        }

        public void OnPauseChanged(bool paused)
        {
            isPaused = paused;
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            // Clones own independent toono_shiki2 / qiye1 instances preserved across model swaps.
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit)
        {
            var d = unit != null ? TohnoShikiD.Of(unit) : null;
            if (d == null || !d.IsPureNanayaAwakening || !unit.IsAlive)
            {
                if (active)
                {
                    // Natural finish at 13.50 s lets the remaining 0.50 s of Black_mask fade complete smoothly on GameHud;
                    // early exit/death/round reset/sandbox reset clears any active montage or black flash immediately.
                    bool naturalFinish = revealCueFired
                        && lastElapsedTicks >= TohnoShikiD.AwakeningTotalTicks - 2
                        && unit != null && unit.IsAlive;
                    if (naturalFinish)
                        ownsOpaqueMontageFlash = false;
                    Reset(destroyImmediate: !naturalFinish);
                }
                return false;
            }

            int elapsedTicks = d.PureNanayaAwakeningElapsedTicks;
            if (!active || (lastElapsedTicks >= 0 && elapsedTicks < lastElapsedTicks))
            {
                Reset(destroyImmediate: true);
                active = true;
                // Only treat as mid-cutscene late-join past LateJoinGraceTicks (0.25 s):
                // normal start reaches LateUpdate at elapsedTicks >= 1 after StepAbility ticks 1 -> 2.
                if (elapsedTicks >= LateJoinGraceTicks)
                {
                    startCueFired = true;
                    int lastPassedFlash = -1;
                    while (nextFlashIndex < MontageFlashes.Length && MontageFlashes[nextFlashIndex].Tick < elapsedTicks)
                    {
                        lastPassedFlash = nextFlashIndex;
                        nextFlashIndex++;
                    }
                    if (elapsedTicks > TohnoShikiD.AwakeningStandUpTick + LateJoinGraceTicks)
                    {
                        revealCueFired = true;
                    }
                    else if (ownHeroUnit && lastPassedFlash >= 0 && elapsedTicks < TohnoShikiD.AwakeningStandUpTick)
                    {
                        ownsOpaqueMontageFlash = true;
                        GameHud.TriggerScreenFlash(FlashWhiteOpaque, FlashBlackClear, MontageFilterDuration, MontageFlashes[lastPassedFlash].MaskPath);
                    }
                }
            }

            float simElapsed = d.PureNanayaAwakeningElapsed;
            if (isPaused || lastElapsedTicks < 0 || elapsedTicks < lastElapsedTicks)
            {
                visualElapsed = simElapsed;
            }
            else if (elapsedTicks != lastElapsedTicks)
            {
                visualElapsed = Mathf.Clamp(
                    visualElapsed + Time.deltaTime * Mathf.Max(0f, unit.TimeScale),
                    simElapsed,
                    simElapsed + Simulation.TickDt * 0.99f);
            }
            else
            {
                visualElapsed = Mathf.Min(
                    simElapsed + Simulation.TickDt * 0.99f,
                    visualElapsed + Time.deltaTime * Mathf.Max(0f, unit.TimeScale));
            }
            lastElapsedTicks = elapsedTicks;

            Vector3 groundPos = WorldScale.ToWorld(unit.Position);
            Vector3 fwd = ResolveFacing(unit.Facing);
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);

            // Hide HP bar & hover outline like WC3 Locust 'A00B' during the entire cutscene.
            owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);

            bool standing = elapsedTicks >= TohnoShikiD.AwakeningStandUpTick;
            bool sceneVisible = ownHeroUnit || !hidden;

            // 1. Visual actor rigs: Base Tohno (toono_shiki2) sits 0..11.50 s, Pure Nanaya (qiye1) stands 11.50..13.50 s.
            UpdateActorRigs(owner, groundPos, fwdRot, visualElapsed, standing, sceneVisible);

            // 2. Orgia Mode aura (war3mapimported/orgia mode6.mdx) attached to origin for 1.00..12.50 s (then native 0.633 s Death fade).
            UpdateOrgiaAura(unit, groundPos, elapsedTicks, sceneVisible);

            // 3. Exact 1-to-1 QY_G timed cues (DreamFilter, 22 QY-*.png flashes, Black_mask fade, SFX).
            StepCues(owner, unit, groundPos, elapsedTicks, ownHeroUnit, sceneVisible);

            // 4. Owner-only WC3 camera (0.00..11.50 s); at 11.50 s stops queuing so FollowCamera & HUD restore immediately.
            if (ownHeroUnit && !standing)
                QueueAwakeningCamera(owner, groundPos, fwd, visualElapsed);

            return true;
        }

        void UpdateActorRigs(
            UnitViews owner,
            Vector3 groundPos,
            Quaternion fwdRot,
            float elapsed,
            bool standing,
            bool visible)
        {
            if (!standing)
            {
                if (standRig != null) standRig.SetOpaqueSolid(false);
                if (ghostRig != null) ghostRig.SetOpaqueSolid(false);
                if (!visible)
                {
                    if (sitRig != null) sitRig.SetOpaqueSolid(false);
                    return;
                }
                if (sitRig == null)
                {
                    var tohnoPrefab = owner.ResolveTohnoShikiModel(0);
                    sitRig = TohnoComboCloneRig.Spawn(tohnoPrefab, "PureNanayaAwakening_Sit", isTohnoCaster: true);
                }
                if (sitRig != null)
                {
                    sitRig.Root.transform.SetPositionAndRotation(groundPos, fwdRot);
                    sitRig.SetOpaqueSolid(true);
                    sitRig.Sample(ClipSit, elapsed, forceGlassesOff: false);
                }
                return;
            }

            // Standing phase (11.50..13.50 s): Pure Nanaya stands upright while sitting Tohno ghost fades out (11.60..12.20 s).
            if (sitRig != null) sitRig.SetOpaqueSolid(false);
            if (!visible)
            {
                if (standRig != null) standRig.SetOpaqueSolid(false);
                if (ghostRig != null) ghostRig.SetOpaqueSolid(false);
                return;
            }

            if (standRig == null)
            {
                var qiyePrefab = owner.ResolveTohnoShikiModel(1);
                standRig = TohnoComboCloneRig.Spawn(qiyePrefab, "PureNanayaAwakening_Stand", isTohnoCaster: false);
            }
            if (standRig != null)
            {
                standRig.Root.transform.SetPositionAndRotation(groundPos, fwdRot);
                standRig.SetOpaqueSolid(true);
                float standElapsed = Mathf.Max(0f, elapsed - TohnoShikiD.AwakeningStandUpTick * Simulation.TickDt);
                float standLen = standRig.Anim != null && standRig.Anim[ClipStand] != null
                    ? Mathf.Max(0.1f, standRig.Anim[ClipStand].length)
                    : 2.0f;
                standRig.Sample(ClipStand, Mathf.Repeat(standElapsed, standLen), forceGlassesOff: false);
            }

            if (elapsed >= GhostRevealStartSec && elapsed < GhostRevealStartSec + GhostFadeDuration)
            {
                if (ghostRig == null)
                {
                    var ghostPrefab = owner.ResolveTohnoShikiModel(0) ?? owner.ResolveTohnoShikiModel(1);
                    ghostRig = TohnoComboCloneRig.Spawn(ghostPrefab, "PureNanayaAwakening_SitGhost", isTohnoCaster: true);
                }
                if (ghostRig != null)
                {
                    ghostRig.Root.transform.SetPositionAndRotation(groundPos, fwdRot);
                    ghostRig.Sample(ClipSit, GhostSampleTime, forceGlassesOff: false);
                    float fadeT = Mathf.Clamp01((elapsed - GhostRevealStartSec) / GhostFadeDuration);
                    float alpha = GhostStartAlpha * (1f - fadeT);
                    ghostRig.SetTintedAlpha(alpha, GhostTint, GhostGlow, depthPrepass: true, forceFadeMaterial: true);
                }
            }
            else if (ghostRig != null)
            {
                ghostRig.SetOpaqueSolid(false);
            }
        }

        void UpdateOrgiaAura(Unit unit, Vector3 groundPos, int elapsedTicks, bool visible)
        {
            bool shouldHaveAura = elapsedTicks >= TohnoShikiD.AwakeningMontageStartTick
                && elapsedTicks < TohnoShikiD.AwakeningAuraEndTick;

            if (!shouldHaveAura)
            {
                if (!auraStopped && auraFx != null)
                {
                    auraStopped = true;
                    if (auraFx.IsAlive) auraFx.Stop(); // plays native 0.633 s Death fade
                    auraFx = null;
                }
                return;
            }

            if (!visible)
            {
                ReleaseAura(destroyImmediate: true);
                return;
            }

            if (auraFx == null || !auraFx.IsAlive)
            {
                auraStopped = false;
                auraFx = VfxPlayer.Play(MdxOrgiaAura, groundPos, Quaternion.identity);
                if (auraFx != null)
                {
                    auraFx.Scale = OrgiaAuraScale;
                    auraFx.BindClock(unit.Id, 1.0f);
                    auraFx.TimeScale = Mathf.Max(0f, unit.TimeScale);
                }
            }
            else
            {
                auraFx.SetControlPoint(0, groundPos, Quaternion.identity);
                auraFx.TimeScale = Mathf.Max(0f, unit.TimeScale);
            }
        }

        void StepCues(
            UnitViews owner,
            Unit unit,
            Vector3 groundPos,
            int elapsedTicks,
            bool ownHeroUnit,
            bool sceneVisible)
        {
            // 0.00 s (tick 0): DreamFilter_Mask (black vignette 1 -> 0 over 2.50 s) + QY-T1.mp3.
            if (!startCueFired)
            {
                startCueFired = true;
                if (ownHeroUnit)
                {
                    ownsOpaqueMontageFlash = true;
                    GameHud.TriggerScreenFlash(FlashBlackOpaque, FlashBlackClear, DreamFilterDuration, MaskDreamFilter);
                }
                if (sceneVisible)
                    PlayAwakeningSound(owner, unit, SfxStart, groundPos, ownHeroUnit, 1.00f);
            }

            // 1.00..10.50 s (ticks 60..630): 22 accelerating QY-*.png fullscreen flashes + QY-T2.mp3 heartbeats.
            while (nextFlashIndex < MontageFlashes.Length && elapsedTicks >= MontageFlashes[nextFlashIndex].Tick)
            {
                var beat = MontageFlashes[nextFlashIndex];
                nextFlashIndex++;
                if (ownHeroUnit)
                {
                    ownsOpaqueMontageFlash = true;
                    GameHud.TriggerScreenFlash(FlashWhiteOpaque, FlashBlackClear, MontageFilterDuration, beat.MaskPath);
                    PlayAwakeningSound(owner, unit, SfxHeartbeat, groundPos, ownHeroUnit: true, volume: 1.00f);
                }
                else if (sceneVisible)
                {
                    PlayAwakeningSound(owner, unit, SfxHeartbeat, groundPos, ownHeroUnit: false, volume: 0.45f);
                }
            }

            // 11.50 s (tick 690): Reveal — Black_mask 2.50 s fade + QY-T3 + QY-T2 + YY-F3 + QY-T ("さあ、殺し合おう").
            if (!revealCueFired && elapsedTicks >= TohnoShikiD.AwakeningStandUpTick)
            {
                revealCueFired = true;
                if (ownHeroUnit)
                {
                    ownsOpaqueMontageFlash = false; // Black_mask fades out naturally in 2.50 s even after 13.50 s unlock
                    GameHud.TriggerScreenFlash(FlashBlackOpaque, FlashBlackClear, BlackFadeDuration);
                }
                if (sceneVisible)
                {
                    PlayAwakeningSound(owner, unit, SfxRevealClick, groundPos, ownHeroUnit, 1.00f);
                    PlayAwakeningSound(owner, unit, SfxHeartbeat, groundPos, ownHeroUnit, ownHeroUnit ? 1.00f : 0.55f);
                    PlayAwakeningSound(owner, unit, SfxRevealBurst, groundPos, ownHeroUnit, ownHeroUnit ? 0.85f : 0.75f);
                    PlayAwakeningSound(owner, unit, SfxRevealVoice, groundPos, ownHeroUnit, ownHeroUnit ? 1.00f : 0.90f);
                }
            }
        }

        void QueueAwakeningCamera(UnitViews owner, Vector3 anchor, Vector3 fwd, float elapsed)
        {
            // Exact jo_fbt Trig_QY_GActions camera (war3map.j:134556-134566):
            //   AoA = 0.00°, Dist = 260u, FoV = 90° (4:3 Hor+), Z = 110 -> 80u / 5.00 s,
            //   Rot = facing + 150° -> +180° / 5.00 s, Roll = 8° -> 0° / 5.00 s, FarZ = 10000 (live map).
            float u = Mathf.Clamp01(elapsed / CameraOrbitDuration);
            float baseAngleRad = Mathf.Atan2(fwd.z, fwd.x);
            float rotOffsetDeg = Mathf.Lerp(150f, 180f, u);
            float zWc3 = Mathf.Lerp(110f, 80f, u);
            float rollDeg = Mathf.Lerp(8f, 0f, u);
            float distMeters = 260f * Wc3ToMeters;

            float rotRad = baseAngleRad + rotOffsetDeg * Mathf.Deg2Rad;
            Vector3 lookDir = new Vector3(Mathf.Cos(rotRad), 0f, Mathf.Sin(rotRad));
            float floorY = anchor.y;
            Vector3 lookTarget = new Vector3(anchor.x, floorY + zWc3 * Wc3ToMeters, anchor.z);
            Vector3 camPos = lookTarget - lookDir * distMeters;

            float camGroundY = WorldScale.GroundY(camPos.x, camPos.z);
            float minY = (camGroundY > floorY + 1.2f ? floorY : camGroundY) + 0.35f;
            if (camPos.y < minY) camPos.y = minY;

            float vFovDeg = 2f * Mathf.Atan(Mathf.Tan(90f * 0.5f * Mathf.Deg2Rad) / Aspect4x3) * Mathf.Rad2Deg;

            owner.QueueSideComboCamera(new UnitViews.SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = isPaused ? 0f : 80f,
                SnapOnEnter = true,
                SnapOnExit = true,
                SnapImmediate = false,
                FieldOfView = vFovDeg,
                DutchRollDegrees = rollDeg,
                FarClipPlane = 0f,
                BlackBackdrop = false,
                HideHud = true,
            });
        }

        void ReleaseAura(bool destroyImmediate)
        {
            if (auraFx != null)
            {
                if (auraFx.IsAlive)
                {
                    if (destroyImmediate) auraFx.Destroy();
                    else auraFx.Stop();
                }
                auraFx = null;
            }
        }

        void DestroyClones()
        {
            sitRig?.DestroyRig();
            sitRig = null;
            standRig?.DestroyRig();
            standRig = null;
            ghostRig?.DestroyRig();
            ghostRig = null;
        }

        static Vector3 ResolveFacing(System.Numerics.Vector2 facing)
        {
            var v = new Vector3(facing.X, 0f, facing.Y);
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static void PlayAwakeningSound(UnitViews owner, Unit unit, string clipPath, Vector3 worldPos, bool ownHeroUnit, float volume)
        {
            owner.PlayPositionalSound(clipPath, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1,
                volumeScale: volume, spatial: !ownHeroUnit, bypassEnvironmentMuffle: ownHeroUnit);
        }
    }
}
