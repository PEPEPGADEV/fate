using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Presentation controller for Ryougi Shiki (<c>shiki_ryougi.fbx</c>):
    /// drives FGO Arcade animations, MBAACC combat SFX &amp; Maaya Sakamoto voice lines (<see cref="RyougiShikiAudio"/>),
    /// 3D tanto &amp; minimalist ground gameplay markers (<see cref="RyougiShikiVfxEngine"/>),
    /// and stylized Kara no Kyoukai combat VFX (<see cref="RyougiShikiFx"/> — vertical slice on <c>R</c>).
    /// </summary>
    internal sealed class RyougiShikiLoadoutView : IUnitLoadoutView
    {
        struct DrawKnifeEntry
        {
            public Vector3 Pos;
            public float FacingRad;
            public float RemainingFrac;
            public float PickupRadiusMeters;
            public bool Highlighted;
        }

        struct DrawFallingEntry
        {
            public int FallingId;
            public Vector3 TargetPos;
            public float Elapsed;
            public float Duration;
            public float PeakHeightMeters;
            public bool Locked;
            public float PickupRadiusMeters;
        }

        struct DrawQPreviewEntry
        {
            public Vector3 P0, P1, P2, P3;
            public int PointCount;
            public bool WillSpawnKnife;
            public Vector3 LandingPos;
            public float LandingAngleRad;
            public float PickupRadiusMeters;
            public float Progress;
            public bool InFlight;
            public bool Ricocheted;
        }

        struct DrawLinearProjEntry
        {
            public int ProjectileId;
            public Vector3 Pos;
            public Quaternion Rot;
            public bool Flag;
            public float TraveledMeters;
        }

        readonly List<DrawKnifeEntry> knivesToDraw = new List<DrawKnifeEntry>(8);
        readonly List<DrawFallingEntry> fallingToDraw = new List<DrawFallingEntry>(4);
        readonly List<DrawQPreviewEntry> qPreviewsToDraw = new List<DrawQPreviewEntry>(4);
        readonly List<DrawLinearProjEntry> qProjTrails = new List<DrawLinearProjEntry>(4);
        readonly List<DrawLinearProjEntry> eProjTrails = new List<DrawLinearProjEntry>(4);
        readonly List<DrawLinearProjEntry> fProjTrails = new List<DrawLinearProjEntry>(4);
        Simulation lastDrawnWorld;
        readonly System.Numerics.Vector2[] fPreviewSimBuf = new System.Numerics.Vector2[21];
        readonly Vector3[] fPreviewWorldBuf = new Vector3[21];
        int fPreviewCount;
        int fPreviewHookStart;
        Vector3 fPreviewTarget;
        readonly RyougiShikiAudio.VoiceChannel voice = new RyougiShikiAudio.VoiceChannel();

        RyougiShikiFx fx;
        bool afterimagesPrewarmed;
        bool wasDashingW;
        float wGhostTimer;
        Vector3 wDashDir = Vector3.forward;
        bool wasInRAirVault;
        bool rAirThrowLandBlended;
        bool wasInEBackhop;
        bool eAirThrowLandBlended;

        static readonly Color WAfterimageTint = new Color(0.46f, 0.30f, 0.36f, 1f);
        static readonly Color WAfterimageGlow = new Color(0.62f, 0.04f, 0.10f, 1f);
        bool rVaultApexGlinted;
        bool lastActionWasBasicAttack;
        bool lastQWasRicocheted;
        float lastQRicoStickyTimer;
        float groundKnifeAmbientCooldown;
        bool moveCancelAfterBackhop;
        bool moveCancelAfterDashEnd;
        bool moveCancelAfterDLand;
        bool moveCancelAfterRLand;
        float pickupSlashLockRemaining;
        float lastUnitSpeed;
        string smoothExitClip;
        float smoothExitFade;

        // Live target & air-knife snapshots from StepHeroView so R cues anchor accurately in 3D space.
        bool hasTrackedRTarget;
        int trackedRTargetId = -1;
        bool trackedRTargetIsLocal;
        Vector3 trackedRTargetGround;
        float trackedRTargetHeightM;
        bool hasActiveRAirKnife;
        Vector3 activeRAirKnifePos;
        Quaternion activeRAirKnifeRot;

        bool ownsBoundaryArena;
        bool ownsBoundaryFlash;
        bool boundaryEyeChimePlayed;
        float fxClock;
        int voiceCounter;
        int aaCounter;

        RyougiShikiFx Fx(UnitViews owner) => fx ??= new RyougiShikiFx(owner != null ? owner.transform : null);

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            lastDrawnWorld = drawnWorld;
            if (!resetActive) return;
            knivesToDraw.Clear();
            fallingToDraw.Clear();
            qPreviewsToDraw.Clear();
            qProjTrails.Clear();
            eProjTrails.Clear();
            fProjTrails.Clear();
            fPreviewCount = 0;
            voice.Clear(e?.VoiceAudio);
            fx?.Clear();
            wasDashingW = false;
            wGhostTimer = 0f;
            wasInRAirVault = false;
            rAirThrowLandBlended = false;
            wasInEBackhop = false;
            eAirThrowLandBlended = false;
            rVaultApexGlinted = false;
            hasTrackedRTarget = false;
            hasActiveRAirKnife = false;
            pickupSlashLockRemaining = 0f;
            smoothExitClip = null;
            smoothExitFade = 0f;
            moveCancelAfterBackhop = false;
            moveCancelAfterDashEnd = false;
            moveCancelAfterDLand = false;
            moveCancelAfterRLand = false;
            lastActionWasBasicAttack = false;
            lastQWasRicocheted = false;
            lastQRicoStickyTimer = 0f;
            groundKnifeAmbientCooldown = 0f;
            if (ownsBoundaryArena)
            {
                ownsBoundaryArena = false;
                RyougiBoundaryArenaView.HideAll();
            }
            if (ownsBoundaryFlash)
            {
                ownsBoundaryFlash = false;
                GameHud.ClearScreenFlash();
            }
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            lastDrawnWorld = null;
            knivesToDraw.Clear();
            fallingToDraw.Clear();
            qPreviewsToDraw.Clear();
            qProjTrails.Clear();
            eProjTrails.Clear();
            fProjTrails.Clear();
            fPreviewCount = 0;
            voice.Clear(e?.VoiceAudio);
            fx?.Dispose();
            fx = null;
            if (owner != null && entryIndex >= 0) owner.HideIkkiAfterimagesFor(entryIndex);
            afterimagesPrewarmed = false;
            wasDashingW = false;
            wGhostTimer = 0f;
            wasInRAirVault = false;
            rAirThrowLandBlended = false;
            wasInEBackhop = false;
            eAirThrowLandBlended = false;
            rVaultApexGlinted = false;
            hasTrackedRTarget = false;
            hasActiveRAirKnife = false;
            pickupSlashLockRemaining = 0f;
            smoothExitClip = null;
            smoothExitFade = 0f;
            moveCancelAfterBackhop = false;
            moveCancelAfterDashEnd = false;
            moveCancelAfterDLand = false;
            moveCancelAfterRLand = false;
            lastActionWasBasicAttack = false;
            lastQWasRicocheted = false;
            lastQRicoStickyTimer = 0f;
            groundKnifeAmbientCooldown = 0f;
            if (ownsBoundaryArena)
            {
                ownsBoundaryArena = false;
                RyougiBoundaryArenaView.HideAll();
            }
            if (ownsBoundaryFlash)
            {
                ownsBoundaryFlash = false;
                GameHud.ClearScreenFlash();
            }
        }

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim) =>
            anim != null && anim["idle"] != null ? "idle" : null;

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            float speed = unit != null ? unit.CurrentMoveSpeed : 360f;
            speedMult = Mathf.Clamp(speed / 360f, 0.55f, 1.80f);
            return anim != null && anim["move"] != null ? "move" : null;
        }

        public bool SnapsTurn(Unit unit)
        {
            if (unit == null) return false;
            if (unit.Dash != null) return true;
            var d = RyougiShikiD.Of(unit);
            if (d != null && d.Phase == RyougiShikiDPhase.Vaulting) return true;
            var eAb = RyougiShikiE.Of(unit);
            if (eAb != null && eAb.Phase == RyougiShikiEPhase.Backhop) return true;
            var r = RyougiShikiR.Of(unit);
            return r != null && (r.Phase == RyougiShikiRPhase.Thrusts
                || r.Phase == RyougiShikiRPhase.LaunchFollowThrough
                || r.Phase == RyougiShikiRPhase.AirVault);
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            // Core HeroAttackPoint = 0.35s (pace = 1.0):
            //   atk_a02 peak slash @ 0.32s -> 0.32 / 0.92 = 0.348s exact!
            //   atk_ex01 lunge thrust @ 0.28s -> 0.28 / 0.80 = 0.350s exact!
            if (anim != null && anim["atk_a02"] != null && anim["atk_ex01"] != null)
            {
                clip = toggle ? "atk_ex01" : "atk_a02";
                rate = toggle ? 0.80f : 0.92f;
                duration = 0.48f;
                return true;
            }
            clip = null;
            rate = 1.25f;
            duration = 0.65f;
            return false;
        }

        public void OnAttackStart(UnitViews owner, Unit unit, int variant, float pace)
        {
            lastActionWasBasicAttack = true;
            moveCancelAfterBackhop = false;
            moveCancelAfterDashEnd = false;
            moveCancelAfterDLand = false;
            moveCancelAfterRLand = false;
            smoothExitClip = null;

            aaCounter++;
            if (unit != null && owner != null)
            {
                Vector3 pos = WorldScale.ToWorld(unit.Position) + Vector3.up * 1.0f;
                string swing = (variant & 1) == 0 ? RyougiShikiAudio.SfxSwingLight : RyougiShikiAudio.SfxSwingMed;
                RyougiShikiAudio.PlayPositional(owner, swing, pos, unit, volumeScale: 0.62f, pitchScale: Mathf.Lerp(0.95f, 1.08f, (aaCounter % 3) * 0.5f));
                if ((aaCounter % 3) == 0)
                {
                    string vo = RyougiShikiAudio.VoiceBasic[(aaCounter / 3) % RyougiShikiAudio.VoiceBasic.Length];
                    RyougiShikiAudio.PlayPositional(owner, vo, pos, unit, volumeScale: 0.58f);
                }
            }
        }

        public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || unit == null || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];
            float cast = Mathf.Max(0.06f, ab.CastTimeFor(unit));
            lastActionWasBasicAttack = false;
            moveCancelAfterBackhop = false;
            moveCancelAfterDashEnd = false;
            moveCancelAfterDLand = false;
            moveCancelAfterRLand = false;
            pickupSlashLockRemaining = 0f;
            smoothExitClip = null;

            if (ab is RyougiShikiQ)
            {
                // Dynamic overhead swirling windup (atk_ex01 0.48 -> 0.59s) into noble_mot 12.50s full-body throw on QThrow
                PlayClip(e, unit, "atk_ex01", 0.48f, cast + 0.04f, 0.50f, fade: 0.09f);
                if (e?.Transform != null)
                    Fx(owner).PlayQCastGlint(e.Transform.position, e.Transform.rotation);
            }
            else if (ab is RyougiShikiW)
            {
                PlayClip(e, unit, "dash_run", 0.00f, cast + 0.06f, 1.25f, fade: 0.03f);
                if (e?.Transform != null)
                    Fx(owner).PlayWCastGlint(e.Transform.position, e.Transform.rotation);
            }
            else if (ab is RyougiShikiE)
            {
                // Fallback if KV custom_cast_time > 0: coiled takeoff push-off into aerial backhop
                PlayClip(e, unit, "atk_b01", 0.30f, cast + 0.04f, 0.85f, fade: 0.03f);
                if (e?.Transform != null)
                    Fx(owner).Kit.PlayECastGlint(e.Transform.position, e.Transform.rotation);
            }
            else if (ab is RyougiShikiD)
                PlayClip(e, unit, "atk_sp01", 0.66f, cast + 0.08f, 1.65f, fade: 0.03f);
            else if (ab is RyougiShikiF)
            {
                // Upright wide right-flank forehand draw -> boomerang sling (noble_mot 7.22 -> 7.40s across 0.16s cast)
                PlayClip(e, unit, "noble_mot", 7.22f, cast + 0.04f, 1.12f, fade: 0.04f);
                if (e?.Transform != null)
                    Fx(owner).Kit.PlayFCastGlint(e.Transform.position, e.Transform.rotation);
            }
            else if (ab is RyougiShikiR)
            {
                // Windup 0.12s @ 0.85x reaches 0.256s at cast completion (0.16s) -> hits 0.28s thrust peak +28ms after RThrust1!
                PlayClip(e, unit, "atk_ex01", 0.12f, cast + 0.30f, 0.85f, fade: 0.04f);
                if (e?.Transform != null)
                    Fx(owner).PlayRCastGlint(e.Transform.position, e.Transform.rotation);
            }
            else if (ab is RyougiShikiG)
            {
                PlayClip(e, unit, "skl", 0.06f, cast + 0.55f, 1.15f, fade: 0.05f);
                if (e?.Transform != null)
                    Fx(owner).PlayRCastGlint(e.Transform.position, e.Transform.rotation);
            }
        }

        public bool StepHeroView(UnitViews owner, Entry e, int entryIndex, Simulation drawnWorld, Unit unit,
            bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            lastDrawnWorld = drawnWorld;
            knivesToDraw.Clear();
            fallingToDraw.Clear();
            qPreviewsToDraw.Clear();
            qProjTrails.Clear();
            eProjTrails.Clear();
            fProjTrails.Clear();
            fPreviewCount = 0;
            lastUnitSpeed = unitSpeed;
            if (drawnWorld == null || unit == null) return false;

            float dt = Time.deltaTime * Mathf.Max(0f, unit.TimeScale);
            if (dt <= 1e-6f) dt = Simulation.TickDt * Mathf.Max(0f, unit.TimeScale);
            voice.Step(e?.VoiceAudio, dt);

            if (lastActionWasBasicAttack && e != null && e.ActionRemaining > 0f
                && unitSpeed > 18f && unit.Casting == null && unit.Dash == null
                && unit.AttackSwingRemaining <= 0f && unit.LockRemaining <= 0f)
            {
                e.ActionRemaining = 0f;
                lastActionWasBasicAttack = false;
            }
            else if (e != null && e.ActionRemaining <= 0f)
            {
                lastActionWasBasicAttack = false;
            }

            if (lastQRicoStickyTimer > 0f)
            {
                lastQRicoStickyTimer -= dt;
                if (lastQRicoStickyTimer <= 0f) lastQWasRicocheted = false;
            }

            if (moveCancelAfterBackhop && e != null)
            {
                if (e.ActionRemaining <= 0f || e.Clip != "atk_b01")
                    moveCancelAfterBackhop = false;
                else if (unit.MoveTarget != null && unitSpeed > 18f && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["atk_b01"] != null) e.Animation["atk_b01"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    moveCancelAfterBackhop = false;
                }
            }

            if (moveCancelAfterRLand && e != null)
            {
                if (e.ActionRemaining <= 0f || e.Clip != "atk_b01")
                    moveCancelAfterRLand = false;
                else if (unit.MoveTarget != null && unitSpeed > 18f && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["atk_b01"] != null) e.Animation["atk_b01"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    moveCancelAfterRLand = false;
                }
            }

            if (moveCancelAfterDashEnd && e != null)
            {
                if (e.ActionRemaining <= 0f || e.Clip != "dash_end")
                    moveCancelAfterDashEnd = false;
                else if (e.ActionRemaining <= 0.28f && unit.MoveTarget != null && unitSpeed > 18f
                    && unit.Casting == null && unit.Dash == null)
                {
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    moveCancelAfterDashEnd = false;
                }
            }

            if (moveCancelAfterDLand && e != null)
            {
                if (e.ActionRemaining <= 0f || e.Clip != "atk_sp01")
                    moveCancelAfterDLand = false;
                else if (unit.MoveTarget != null && unitSpeed > 18f && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["atk_sp01"] != null) e.Animation["atk_sp01"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    moveCancelAfterDLand = false;
                }
            }

            if (!string.IsNullOrEmpty(smoothExitClip) && e != null)
            {
                if (e.Clip != smoothExitClip)
                {
                    smoothExitClip = null;
                }
                else if (smoothExitClip == "atk_q01" && unit.MoveTarget != null && unitSpeed > 18f
                    && unit.Casting == null && unit.Dash == null
                    && (RyougiShikiR.Of(unit)?.Phase ?? RyougiShikiRPhase.None) == RyougiShikiRPhase.None)
                {
                    if (e.Animation != null && e.Animation["atk_q01"] != null) e.Animation["atk_q01"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                }
                else if (smoothExitClip == "noble_mot" && e.ActionRemaining <= 0.15f && unit.MoveTarget != null && unitSpeed > 18f && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["noble_mot"] != null) e.Animation["noble_mot"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                }
                else if (smoothExitClip == "atk_q02" && e.ActionRemaining <= 0.20f && unit.MoveTarget != null && unitSpeed > 18f && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["atk_q02"] != null) e.Animation["atk_q02"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                }
                else if (e.ActionRemaining <= 0.02f)
                {
                    var anim = e.Animation;
                    if (anim != null && anim[smoothExitClip] != null)
                        anim[smoothExitClip].speed = 0f;
                    float exitFade = smoothExitFade;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    if (!hidden && unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.Dash == null
                        && unitSpeed <= 18f && unit.MoveTarget == null && anim != null && anim["idle"] != null)
                    {
                        e.Clip = "idle";
                        anim.CrossFade("idle", ViewClock.ScaledCrossFade(exitFade, unit.TimeScale));
                        anim["idle"].speed = unit.TimeScale;
                    }
                }
            }

            if (pickupSlashLockRemaining > 0f)
                pickupSlashLockRemaining = Mathf.Max(0f, pickupSlashLockRemaining - dt);

            var passive = RyougiShikiD.Of(unit);
            if (!hidden && unit.IsAlive && passive != null && passive.Phase == RyougiShikiDPhase.Vaulting && e?.Animation != null)
            {
                var st = e.Animation["atk_sp01"];
                if (st != null)
                {
                    float vDur = Mathf.Max(0.05f, passive.VaultDuration);
                    float u = Mathf.Clamp01(passive.VaultTimer / vDur);
                    float clipTime = Mathf.Lerp(0.76f, 1.22f, u);
                    float clipRate = 0.46f / vDur;
                    if (e.Clip != "atk_sp01" || !e.Animation.IsPlaying("atk_sp01"))
                        e.Animation.Play("atk_sp01");
                    st.time = clipTime;
                    st.speed = clipRate * unit.TimeScale;
                    e.Clip = "atk_sp01";
                    e.ActionRemaining = Mathf.Max(0.08f, vDur - passive.VaultTimer + 0.05f);
                    e.ActionBaseRate = clipRate;
                    e.PlayOutRate = -1f;
                    smoothExitClip = null;
                    moveCancelAfterDLand = false;
                }
            }
            var dashW = RyougiShikiW.Of(unit);
            bool wHighlightReady = ownHeroUnit && dashW != null && dashW.IsReadyFor(drawnWorld, unit) && !unit.IsRooted;
            float wRangeSq = dashW != null ? dashW.CastRange * dashW.CastRange : 0f;
            int viewerTeam = ownUnit != null ? ownUnit.Team : -1;
            bool friendlyToViewer = ownUnit == null || !ownUnit.IsSkillOpponent(unit);
            float pickupR = (passive?.PickupRadius ?? 95f) * WorldScale.MetersPerUnit;

            if (passive != null && passive.Knives.Count > 0)
            {
                var knives = passive.Knives;
                for (int i = 0; i < knives.Count; i++)
                {
                    var k = knives[i];
                    if (!friendlyToViewer && !IsPointVisibleToTeam(drawnWorld, viewerTeam, k.Position))
                        continue;
                    float frac = k.TotalDuration > 1e-4f ? Mathf.Clamp01(k.Remaining / k.TotalDuration) : 0f;
                    bool inDashRange = wHighlightReady
                        && System.Numerics.Vector2.DistanceSquared(unit.Position, k.Position) <= wRangeSq;
                    knivesToDraw.Add(new DrawKnifeEntry
                    {
                        Pos = WorldScale.ToWorld(k.Position),
                        FacingRad = k.FacingAngle,
                        RemainingFrac = frac,
                        PickupRadiusMeters = pickupR,
                        Highlighted = inDashRange,
                    });
                }
            }

            var tAb = RyougiShikiT.Of(unit);
            if (tAb != null && tAb.FallingKnives.Count > 0)
            {
                var falling = tAb.FallingKnives;
                float peakM = tAb.PeakHeight * WorldScale.MetersPerUnit;
                for (int i = 0; i < falling.Count; i++)
                {
                    var f = falling[i];
                    if (!friendlyToViewer && !IsPointVisibleToTeam(drawnWorld, viewerTeam, f.TargetPos))
                        continue;
                    fallingToDraw.Add(new DrawFallingEntry
                    {
                        FallingId = f.Id,
                        TargetPos = WorldScale.ToWorld(f.TargetPos),
                        Elapsed = f.Elapsed,
                        Duration = f.Duration,
                        PeakHeightMeters = peakM,
                        Locked = f.Locked,
                        PickupRadiusMeters = pickupR,
                    });
                }
            }

            if (!afterimagesPrewarmed && owner != null && e?.ModelPrefab != null)
            {
                afterimagesPrewarmed = true;
                owner.PrewarmAfterimageSlots(e.ModelPrefab, 6);
            }

            bool dashingW = !hidden && unit.IsAlive && unit.Dash != null
                && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is RyougiShikiW;
            fx?.SetRiding(dashingW);
            if (dashingW)
            {
                if (e != null && pickupSlashLockRemaining <= 0f)
                {
                    if (e.Clip != "dash_run")
                        PlayClip(e, unit, "dash_run", 0.00f, 0.24f, 1.25f, fade: 0.03f);
                    else if (e.ActionRemaining <= 0.08f)
                        // Extend without restarting st.time so long W dashes loop smoothly with zero micro-stutter
                        e.ActionRemaining = 0.18f;
                }

                if (e?.Transform != null)
                {
                    var liveFwd = unit.Facing.LengthSquared() > 1e-4f
                        ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized
                        : e.Transform.forward;
                    liveFwd.y = 0f;
                    if (liveFwd.sqrMagnitude > 1e-4f) wDashDir = liveFwd.normalized;

                    float liveFloorY = ResolveFloorY(unit, e, e.Transform.position);
                    Fx(owner).UpdateWDashAura(e.Transform.position, wDashDir, liveFloorY);
                    Fx(owner).EmitWDashTrailStep(e.Transform.position, wDashDir);
                    wGhostTimer -= dt;
                    if (wGhostTimer <= 0f && owner != null && e.ModelPrefab != null)
                    {
                        wGhostTimer = 0.095f;
                        float clipTime = e.Animation != null && e.Animation["dash_run"] != null ? e.Animation["dash_run"].time : 0.06f;
                        owner.SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position,
                            e.Transform.rotation,
                            "dash_run",
                            clipTime,
                            ownerEntryIndex: entryIndex,
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0.02f,
                            startAlpha: 0.38f,
                            fadeDelay: 0.00f,
                            fadeDuration: 0.15f,
                            tint: WAfterimageTint,
                            glow: WAfterimageGlow);
                    }
                }
            }
            else if (wasDashingW && !hidden && unit.IsAlive && e != null && pickupSlashLockRemaining <= 0f && e.Clip == "dash_run")
            {
                // Full seamless braking skid from dash_run lean (0.04s) into upright stand (0.67s), move-cancelable after 0.10s
                PlayClip(e, unit, "dash_end", 0.04f, 0.38f, 1.65f, fade: 0.04f);
                smoothExitClip = "dash_end";
                smoothExitFade = 0.16f;
                moveCancelAfterDashEnd = true;
            }
            wasDashingW = dashingW;

            var rAb = RyougiShikiR.Of(unit);
            hasTrackedRTarget = false;
            trackedRTargetId = -1;
            trackedRTargetIsLocal = false;
            if (rAb != null && rAb.PrimaryTargetId >= 0 && drawnWorld.GetUnit(rAb.PrimaryTargetId) is Unit rTarget && rTarget.IsAlive)
            {
                hasTrackedRTarget = true;
                trackedRTargetId = rTarget.Id;
                trackedRTargetIsLocal = ownUnit != null && rTarget.Id == ownUnit.Id;
                trackedRTargetGround = WorldScale.ToWorld(rTarget.Position);
                trackedRTargetHeightM = drawnWorld.UnitHeight(rTarget) * WorldScale.MetersPerUnit;
            }

            bool vaultingD = !hidden && unit.IsAlive && passive != null && passive.Phase == RyougiShikiDPhase.Vaulting && e?.Transform != null;
            if (vaultingD)
            {
                Vector3 bodyPos = e.HitLocation != null ? e.HitLocation.position : (e.Transform.position + Vector3.up * 1.15f);
                Fx(owner).Kit.UpdateDVaultAir(true, bodyPos, e.Transform.forward);
            }
            else
            {
                fx?.Kit.UpdateDVaultAir(false, default, default);
            }

            hasActiveRAirKnife = false;
            if (unit.IsAlive)
            {
                bool hostileToViewer = viewerTeam >= 0 && unit.Team != viewerTeam;
                float unitFloorY = e?.Transform != null
                    ? (e.Transform.position.y - drawnWorld.UnitHeight(unit) * WorldScale.MetersPerUnit)
                    : WorldScale.ToWorld(unit.Position).y;
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.SourceItem != ItemId.None) continue;
                    if ((uint)p.AbilityIndex >= (uint)unit.Abilities.Count) continue;
                    var pAb = unit.Abilities[p.AbilityIndex];
                    if (!hidden && pAb is RyougiShikiR && p.Variant == RyougiShikiR.VariantAirKnife)
                    {
                        float hM = 235f * WorldScale.MetersPerUnit;
                        activeRAirKnifePos = new Vector3(p.Position.X * WorldScale.MetersPerUnit, unitFloorY + hM, p.Position.Y * WorldScale.MetersPerUnit);
                        var d3 = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                        activeRAirKnifeRot = d3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d3, Vector3.up) : Quaternion.identity;
                        hasActiveRAirKnife = true;
                    }
                    else if (pAb is RyougiShikiQ || pAb is RyougiShikiE || pAb is RyougiShikiF)
                    {
                        if (hostileToViewer && !IsPointVisibleToTeam(drawnWorld, viewerTeam, p.Position)) continue;
                        float pFloorY = Application.isPlaying ? WorldScale.GroundY(p.Position.X * WorldScale.MetersPerUnit, p.Position.Y * WorldScale.MetersPerUnit) : unitFloorY;
                        float hM = (pAb is RyougiShikiF ? 110f : 122f) * WorldScale.MetersPerUnit;
                        var pPos = new Vector3(p.Position.X * WorldScale.MetersPerUnit, pFloorY + hM, p.Position.Y * WorldScale.MetersPerUnit);
                        var d3 = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                        var pRot = d3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d3, Vector3.up) : Quaternion.identity;
                        var entry = new DrawLinearProjEntry
                        {
                            ProjectileId = p.Id,
                            Pos = pPos,
                            Rot = pRot,
                            Flag = pAb is RyougiShikiQ ? p.Ricocheted : (pAb is RyougiShikiF && p.Variant == RyougiShikiF.VariantReturning),
                            TraveledMeters = p.Traveled * WorldScale.MetersPerUnit,
                        };
                        if (pAb is RyougiShikiQ)
                        {
                            qProjTrails.Add(entry);
                            if (p.Ricocheted)
                            {
                                lastQWasRicocheted = true;
                                lastQRicoStickyTimer = 0.25f;
                            }
                        }
                        else if (pAb is RyougiShikiE) eProjTrails.Add(entry);
                        else fProjTrails.Add(entry);
                    }
                }
            }

            bool inRAirVault = !hidden && unit.IsAlive && rAb != null && rAb.Phase == RyougiShikiRPhase.AirVault;
            if (inRAirVault && !rVaultApexGlinted && rAb.Timer >= rAb.VaultThrowTime * 0.56f && !rAb.KnifeThrown && e?.Transform != null)
            {
                rVaultApexGlinted = true;
                Fx(owner).PlayRVaultApexGlint(e.Transform.position, e.Transform.rotation);
            }
            // After mid-air dart throw follow-through (atk_a01 0.35 -> 0.48s), blend seamlessly into atk_b01's wide landing brace (0.72 -> 0.84s)
            if (inRAirVault && rAb.KnifeThrown && !rAirThrowLandBlended && !unit.IsStunned && e != null
                && rAb.Timer >= rAb.VaultThrowTime + 0.17f)
            {
                rAirThrowLandBlended = true;
                float remAir = Mathf.Max(0.06f, rAb.VaultDuration - rAb.Timer);
                PlayClip(e, unit, "atk_b01", 0.72f, remAir + 0.06f, 0.12f / remAir, fade: 0.08f);
            }
            if (!inRAirVault)
            {
                rVaultApexGlinted = false;
                rAirThrowLandBlended = false;
            }

            if (!inRAirVault && wasInRAirVault && !hidden && unit.IsAlive && !unit.IsStunned && e != null
                && pickupSlashLockRemaining <= 0f && string.IsNullOrEmpty(smoothExitClip))
            {
                // Smooth athletic rise out of atk_b01's wide landing stance into idle, immediately move-cancelable
                PlayClip(e, unit, "atk_b01", 1.24f, 0.28f, 1.25f, fade: 0.06f);
                smoothExitClip = "atk_b01";
                smoothExitFade = 0.16f;
                moveCancelAfterRLand = true;
            }
            wasInRAirVault = inRAirVault;

            var eAb = RyougiShikiE.Of(unit);
            bool inEBackhop = !hidden && unit.IsAlive && eAb != null && eAb.Phase == RyougiShikiEPhase.Backhop && eAb.IsHopping;
            // After mid-air E throw follow-through (atk_a01 0.35 -> 0.47s), blend smoothly into atk_b01 landing brace (0.72 -> 0.85s)
            if (inEBackhop && eAb.KnifeThrown && !eAirThrowLandBlended && !unit.IsStunned && e != null
                && eAb.Timer >= eAb.BackhopThrowTime + 0.11f)
            {
                eAirThrowLandBlended = true;
                float remAir = Mathf.Max(0.05f, eAb.BackhopDuration - eAb.Timer);
                PlayClip(e, unit, "atk_b01", 0.72f, remAir + 0.05f, 0.13f / remAir, fade: 0.055f);
            }
            if (!inEBackhop)
                eAirThrowLandBlended = false;

            if (!inEBackhop && wasInEBackhop && !hidden && unit.IsAlive && !unit.IsStunned && e != null
                && pickupSlashLockRemaining <= 0f && (eAb == null || eAb.Phase == RyougiShikiEPhase.None))
            {
                // Smooth athletic rise out of atk_b01's wide landing stance into idle, immediately move-cancelable
                PlayClip(e, unit, "atk_b01", 1.24f, 0.24f, 1.30f, fade: 0.05f);
                smoothExitClip = "atk_b01";
                smoothExitFade = 0.16f;
                moveCancelAfterBackhop = true;
            }
            wasInEBackhop = inEBackhop;

            // Owner-only predicted landing marker while Q is in flight
            if (ownHeroUnit)
            {
                var projectiles = drawnWorld.Projectiles;
                for (int i = 0; i < projectiles.Count; i++)
                {
                    var p = projectiles[i];
                    if (p.SourceId != unit.Id || p.SourceItem != ItemId.None || p.Parried) continue;
                    if ((uint)p.AbilityIndex >= (uint)unit.Abilities.Count) continue;
                    if (unit.Abilities[p.AbilityIndex] is RyougiShikiQ flyingQ
                        && flyingQ.PredictFromProjectile(drawnWorld, unit, p, out var flightPred)
                        && flightPred.WillSpawnKnife)
                    {
                        float flightProgress = flightPred.TotalFlightTime > 1e-4f
                            ? Mathf.Clamp01(1f - flightPred.RemainingTime / flightPred.TotalFlightTime)
                            : 1f;
                        AddQPreview(flightPred, pickupR, flightProgress, inFlight: true, ricocheted: p.Ricocheted);
                    }
                }
            }

            // Owner-only Q & F previews during cast windup (Quick Cast) and while aiming (Normal/Release Cast)
            if (ownHeroUnit && !hidden && unit.IsAlive)
            {
                var qAb = RyougiShikiQ.Of(unit);
                if (qAb != null)
                {
                    if (unit.Casting == qAb)
                    {
                        if (qAb.PredictFromAim(drawnWorld, unit, unit.CastTarget.Point, out var castPred) && castPred.WillSpawnKnife)
                            AddQPreview(castPred, pickupR, progress: 0.08f, inFlight: true, ricocheted: false);
                    }
                    else if (owner?.Input != null && !owner.Input.ControllingMaster && owner.Input.HasGroundCursor)
                    {
                        int armedSlot = owner.Input.ArmedSlot;
                        var slots = Loadouts.Slots(unit.Loadout);
                        if (armedSlot >= 0 && armedSlot < slots.Count && slots[armedSlot] >= 0
                            && drawnWorld.ActiveForm(unit, slots[armedSlot]) == qAb
                            && qAb.IsReadyFor(drawnWorld, unit)
                            && qAb.PredictFromAim(drawnWorld, unit, owner.Input.GroundCursor, out var aimPred))
                        {
                            AddQPreview(aimPred, pickupR, progress: 0.25f, inFlight: false, ricocheted: false);
                        }
                    }
                }

                var fAb = RyougiShikiF.Of(unit);
                if (fAb != null)
                {
                    bool previewF = false;
                    System.Numerics.Vector2 fAim = default;
                    if (unit.Casting == fAb)
                    {
                        previewF = true;
                        fAim = unit.CastTarget.Point;
                    }
                    else if (owner?.Input != null && !owner.Input.ControllingMaster && owner.Input.HasGroundCursor)
                    {
                        int armedSlot = owner.Input.ArmedSlot;
                        var slots = Loadouts.Slots(unit.Loadout);
                        if (armedSlot >= 0 && armedSlot < slots.Count && slots[armedSlot] >= 0
                            && drawnWorld.ActiveForm(unit, slots[armedSlot]) == fAb
                            && fAb.IsReadyFor(drawnWorld, unit))
                        {
                            previewF = true;
                            fAim = owner.Input.GroundCursor;
                        }
                    }
                    if (previewF)
                    {
                        int n = fAb.SamplePreviewPath(unit, fAim, fPreviewSimBuf, out int hookStart, out var targetSim);
                        if (n >= 3)
                        {
                            for (int i = 0; i < n; i++)
                                fPreviewWorldBuf[i] = WorldScale.ToWorld(fPreviewSimBuf[i]);
                            fPreviewHookStart = hookStart;
                            fPreviewTarget = WorldScale.ToWorld(targetSim);
                            fPreviewCount = n;
                        }
                    }
                }
            }

            StepBoundaryRealm(owner, drawnWorld, unit, ownHeroUnit, ownUnit);

            return false;
        }

        void StepBoundaryRealm(UnitViews owner, Simulation drawnWorld, Unit unit, bool ownHeroUnit, Unit ownUnit)
        {
            var g = RyougiShikiG.Of(unit);
            bool activeSpace = g != null && g.IsInsideSpace && unit.IsAlive;
            bool viewerInside = activeSpace
                && (ownHeroUnit
                    || (ownUnit != null && g.ContainsParticipant(ownUnit.Id))
                    || (MapWorld.Current != null && MapWorld.Current.ShownZone == MapWorld.VoidZone));

            if (!viewerInside)
            {
                if (ownsBoundaryArena)
                {
                    ownsBoundaryArena = false;
                    boundaryEyeChimePlayed = false;
                    RyougiBoundaryArenaView.HideAll();
                }
                return;
            }

            ownsBoundaryArena = true;
            if (g.Stage == RyougiShikiGStage.Preparing && g.PrepareProgress01 < 0.20f)
                boundaryEyeChimePlayed = false;
            else if (!boundaryEyeChimePlayed && g.Stage == RyougiShikiGStage.Preparing && g.PrepareProgress01 >= 0.34f)
            {
                boundaryEyeChimePlayed = true;
                bool localParticipant = ownHeroUnit || (ownUnit != null && g.ContainsParticipant(ownUnit.Id));
                RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticEyes, RyougiBoundaryArenaView.DefaultStageOrigin + Vector3.up * 2.0f, unit, volumeScale: 0.82f, pitchScale: 1.06f, spatial: !localParticipant);
                RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticGlint, RyougiBoundaryArenaView.DefaultStageOrigin + Vector3.up * 2.0f, unit, volumeScale: 0.72f, pitchScale: 1.12f, spatial: !localParticipant);
            }
            float frameDt = (owner != null && owner.wasWorldPaused)
                ? 0f
                : (Application.isPlaying ? Mathf.Min(Time.deltaTime, 0.05f) : Simulation.TickDt) * Mathf.Max(0f, drawnWorld.GlobalTimeScale);
            RyougiBoundaryArenaView.Step(owner, drawnWorld, unit, g, frameDt);

            if (owner != null && g.Stage != RyougiShikiGStage.Returning)
            {
                float strikeDip = g.Stage == RyougiShikiGStage.Striking
                    ? Mathf.Sin(Mathf.Clamp01(g.StrikeProgress01 / 0.55f) * Mathf.PI)
                    : 0f;
                // Elevated MOBA-first camera (~34 deg) preserves crisp 2D battlefield combat readability while
                // framing monumental Void Shiki & the Nirvana Kōhai mandala cleanly in the upper third of the screen.
                owner.SetGameplayCameraTilt(new GameplayCameraTiltState
                {
                    Active = true,
                    PitchDegrees = Mathf.Lerp(34.0f, 29.0f, strikeDip),
                    DistanceScale = Mathf.Lerp(1.04f, 1.00f, strikeDip),
                    FieldOfView = Mathf.Lerp(62f, 65f, strikeDip),
                    FocusNorthOffsetMeters = Mathf.Lerp(2.4f, 3.2f, strikeDip),
                    FarClipPlane = 360f,
                    BlendRate = strikeDip > 0.01f ? 5.5f : 4.0f,
                });
            }
        }

        void AddQPreview(in RyougiShikiQPrediction pred, float pickupRadiusMeters, float progress, bool inFlight, bool ricocheted)
        {
            qPreviewsToDraw.Add(new DrawQPreviewEntry
            {
                P0 = pred.PointCount > 0 ? WorldScale.ToWorld(pred.P0) : Vector3.zero,
                P1 = pred.PointCount > 1 ? WorldScale.ToWorld(pred.P1) : Vector3.zero,
                P2 = pred.PointCount > 2 ? WorldScale.ToWorld(pred.P2) : Vector3.zero,
                P3 = pred.PointCount > 3 ? WorldScale.ToWorld(pred.P3) : Vector3.zero,
                PointCount = pred.PointCount,
                WillSpawnKnife = pred.WillSpawnKnife,
                LandingPos = WorldScale.ToWorld(pred.LandingPoint),
                LandingAngleRad = pred.LandingAngle,
                PickupRadiusMeters = pickupRadiusMeters,
                Progress = progress,
                InFlight = inFlight,
                Ricocheted = ricocheted,
            });
        }

        static bool IsPointVisibleToTeam(Simulation world, int team, System.Numerics.Vector2 simPos)
        {
            if (team < 0) return true;
            if (FogOfWarView.TrySampleSimPointVisible(simPos, out bool vis, team)) return vis;
            return world.HasTeamSight(simPos, team);
        }

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            float rawDt = Application.isPlaying ? Mathf.Min(Time.deltaTime, 0.05f) : Simulation.TickDt;
            float frameDt = (owner != null && owner.wasWorldPaused) ? 0f : rawDt;
            float dt = frameDt * (e != null ? e.CurrentTimeScale : 1f);
            fxClock += dt;

            if (hasActiveRAirKnife && fx != null)
                fx.EmitAirKnifeWake(activeRAirKnifePos, activeRAirKnifeRot);

            if (qProjTrails.Count > 0 || eProjTrails.Count > 0 || fProjTrails.Count > 0 || fallingToDraw.Count > 0)
            {
                var inst = Fx(owner);
                for (int i = 0; i < qProjTrails.Count; i++)
                {
                    var qt = qProjTrails[i];
                    inst.EmitQKnifeTrail(qt.ProjectileId, qt.Pos, qt.Rot, qt.Flag, qt.TraveledMeters);
                }
                for (int i = 0; i < eProjTrails.Count; i++)
                {
                    var et = eProjTrails[i];
                    inst.Kit.EmitEKnifeTrail(et.ProjectileId, et.Pos, et.Rot, et.TraveledMeters);
                }
                for (int i = 0; i < fProjTrails.Count; i++)
                {
                    var ft = fProjTrails[i];
                    inst.Kit.EmitFBoomerangTrail(ft.ProjectileId, ft.Pos, ft.Rot, ft.Flag, ft.TraveledMeters);
                }
                for (int i = 0; i < fallingToDraw.Count; i++)
                {
                    var f = fallingToDraw[i];
                    float u = f.Duration > 1e-4f ? Mathf.Clamp01(f.Elapsed / f.Duration) : 1f;
                    if (u >= 0.52f)
                    {
                        Vector3 airPos = f.TargetPos + Vector3.up * RyougiShikiVfxEngine.FallingKnifeHeightAt(f.Elapsed, f.Duration, f.PeakHeightMeters);
                        inst.Kit.EmitTFallingPlungeTrail(f.FallingId, airPos, f.Locked);
                    }
                }
            }

            if (knivesToDraw.Count > 0 && dt > 1e-5f)
            {
                groundKnifeAmbientCooldown -= dt;
                if (groundKnifeAmbientCooldown <= 0f)
                {
                    groundKnifeAmbientCooldown = 0.085f;
                    var inst = Fx(owner);
                    for (int i = 0; i < knivesToDraw.Count; i++)
                    {
                        var k = knivesToDraw[i];
                        inst.EmitGroundKnifeAmbient(k.Pos, k.Highlighted, k.RemainingFrac < 0.25f);
                    }
                }
            }

            if (fx != null && e?.Transform != null)
            {
                var cam = Camera.main;
                bool heroVisible = !e.HiddenByFog && !e.MeshHidden && e.Transform.gameObject.activeSelf;
                bool hasVisibleProj = qProjTrails.Count > 0 || eProjTrails.Count > 0 || fProjTrails.Count > 0
                    || fallingToDraw.Count > 0 || knivesToDraw.Count > 0;
                bool visible = cam != null && !FollowCamera.BlackBackdropActive && (heroVisible || hasVisibleProj);
                fx.Step(dt, e.Transform.position, e.Transform.rotation, cam, visible);
            }

            Camera markerCam = Application.isPlaying ? null : Camera.main;

            for (int i = 0; i < knivesToDraw.Count; i++)
            {
                var k = knivesToDraw[i];
                RyougiShikiVfxEngine.DrawGroundKnife(k.Pos, k.FacingRad, k.RemainingFrac, k.PickupRadiusMeters, fxClock + i * 0.7f, k.Highlighted, markerCam);
            }

            for (int i = 0; i < fallingToDraw.Count; i++)
            {
                var f = fallingToDraw[i];
                RyougiShikiVfxEngine.DrawFallingKnife(f.TargetPos, f.Elapsed, f.Duration, f.PeakHeightMeters, f.Locked, f.PickupRadiusMeters, markerCam);
            }

            for (int i = 0; i < qPreviewsToDraw.Count; i++)
            {
                var qp = qPreviewsToDraw[i];
                RyougiShikiVfxEngine.DrawQDropPreview(
                    qp.P0, qp.P1, qp.P2, qp.P3, qp.PointCount,
                    qp.WillSpawnKnife, qp.LandingPos, qp.LandingAngleRad, qp.PickupRadiusMeters,
                    qp.Progress, qp.InFlight, qp.Ricocheted, fxClock, markerCam);
            }

            if (fPreviewCount >= 3)
                RyougiShikiVfxEngine.DrawBoomerangPreview(fPreviewWorldBuf, fPreviewCount, fPreviewHookStart, fPreviewTarget, fxClock, markerCam);
        }

        static bool TryFindUnitWorldPos(UnitViews owner, int unitId, out Vector3 worldPos)
        {
            worldPos = default;
            if (owner == null || unitId < 0) return false;
            var list = owner.entries;
            if ((uint)unitId < (uint)list.Count)
            {
                var direct = list[unitId];
                if (direct?.Transform != null && direct.CurrentUnit != null && direct.CurrentUnit.Id == unitId)
                {
                    worldPos = direct.Transform.position;
                    return true;
                }
            }
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item?.Transform != null && item.CurrentUnit != null && item.CurrentUnit.Id == unitId)
                {
                    worldPos = item.Transform.position;
                    return true;
                }
            }
            return false;
        }

        public void OnDashHit(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || unit == null || (uint)ev.AbilityIndex >= (uint)unit.Abilities.Count) return;
            if (!(unit.Abilities[ev.AbilityIndex] is RyougiShikiW)) return;

            // DashHit serializes secondaryId (victim id) rather than Position over the network,
            // so resolve the victim's live world position first and fall back to ev.Position.
            Vector3 hitPos;
            if (!TryFindUnitWorldPos(owner, ev.SecondaryId, out hitPos))
            {
                hitPos = ev.Position != default
                    ? WorldScale.ToWorld(ev.Position)
                    : (e?.Transform != null ? e.Transform.position : Vector3.zero);
            }
            float floorY = ResolveFloorY(unit, e, hitPos);
            Vector3 dir = wDashDir.sqrMagnitude > 1e-4f
                ? wDashDir
                : (e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y));

            Fx(owner).PlayWDashHit(owner, unit, hitPos, dir, floorY);
            RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutHeavy, hitPos + Vector3.up * 0.95f, unit, volumeScale: 0.94f, pitchScale: 1.04f);
            RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, hitPos + Vector3.up * 0.95f, unit, volumeScale: 0.76f, pitchScale: 1.06f);

            if (ev.SecondaryId >= 0)
                owner?.TriggerHitFlash(ev.SecondaryId, 0.125f);
            bool victimIsLocal = owner?.boundClient != null && ev.SecondaryId == owner.boundClient.OwnUnitId;
            if (own || victimIsLocal)
                FollowCamera.Shake(5.0f, 0.115f);
        }

        public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || unit == null) return;
            var pos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : (e?.Transform != null ? e.Transform.position : Vector3.zero);

            switch (ev.SecondaryId)
            {
                case RyougiShikiCues.KnifeSpawn:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Fx(owner).PlayKnifePlant(new Vector3(pos.x, floorY, pos.z));
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlant, pos, unit, volumeScale: 0.68f, pitchScale: 1.04f);
                    break;
                }

                case RyougiShikiCues.KnifePickup:
                {
                    Vector3 centerGround = new Vector3(pos.x, ResolveFloorY(unit, e, pos), pos.z);
                    Vector3 fwd = e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    float pickupUnits = RyougiShikiD.Of(unit)?.PickupSlashRadius ?? 210f;
                    float slashR = pickupUnits * WorldScale.MetersPerUnit;
                    var fxInst = Fx(owner);
                    fxInst.PlayKnifePickupSlash(owner, unit, centerGround, fwd, slashR);

                    bool anyEnemyHit = false;
                    bool victimIsLocal = false;
                    var world = owner?.boundClient?.World ?? lastDrawnWorld;
                    if (world != null)
                    {
                        var units = world.Units;
                        for (int i = 0; i < units.Count; i++)
                        {
                            var u = units[i];
                            if (u == unit || !u.IsAlive || u.Team == unit.Team) continue;
                            float maxR = pickupUnits + u.HullRadius;
                            if (System.Numerics.Vector2.DistanceSquared(u.Position, ev.Position) > maxR * maxR) continue;
                            anyEnemyHit = true;
                            owner?.TriggerHitFlash(u.Id, 0.115f);
                            if (owner?.boundClient != null && u.Id == owner.boundClient.OwnUnitId)
                                victimIsLocal = true;
                            Vector3 enemyPos = TryFindUnitWorldPos(owner, u.Id, out var ep) ? ep : WorldScale.ToWorld(u.Position);
                            float eFloorY = ResolveFloorY(unit, e, enemyPos);
                            enemyPos.y = eFloorY;
                            fxInst.PlayKnifePickupEnemyHit(owner, unit, enemyPos, centerGround, eFloorY);
                        }
                    }

                    if (own || victimIsLocal)
                        FollowCamera.Shake(anyEnemyHit ? 4.6f : 3.2f, anyEnemyHit ? 0.11f : 0.085f);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBladeSlash, pos + Vector3.up * 0.9f, unit, volumeScale: 0.94f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 0.9f, unit, volumeScale: 0.78f, pitchScale: 1.05f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoicePickup, priority: 2, volume: 0.88f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterRLand = false;
                    pickupSlashLockRemaining = 0.24f;
                    // Crisp complete 360-deg spin slash (0.44 -> 0.74s) without lingering into crouch windup
                    PlayClip(e, unit, "atk_q02", 0.44f, 0.26f, 1.15f, fade: 0.03f);
                    smoothExitClip = "atk_q02";
                    smoothExitFade = 0.16f;
                    break;
                }

                case RyougiShikiCues.DVault:
                {
                    var dVault = RyougiShikiD.Of(unit);
                    float dur = Mathf.Max(0.24f, dVault?.VaultDuration ?? 0.40f);
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 vFwd = e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    if (dVault != null)
                    {
                        var delta = dVault.VaultEndPos - dVault.VaultStartPos;
                        if (delta.LengthSquared() > 1f)
                            vFwd = new Vector3(delta.X, 0f, delta.Y).normalized;
                    }
                    Fx(owner).Kit.PlayDVaultTakeoff(owner, unit, pos, vFwd, floorY);
                    if (owner != null && e?.ModelPrefab != null)
                    {
                        int entryIdx = owner.entries.IndexOf(e);
                        owner.SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            new Vector3(pos.x, floorY, pos.z),
                            Quaternion.LookRotation(RyougiShikiFx.FlatDir(vFwd), Vector3.up),
                            "atk_sp01", 0.78f,
                            ownerEntryIndex: entryIdx, timeScale: unit.TimeScale, animRate: 0f,
                            freezeDuration: 0.03f, startAlpha: 0.42f, fadeDelay: 0.01f, fadeDuration: 0.16f,
                            tint: WAfterimageTint, glow: WAfterimageGlow);
                    }
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBackhop, pos + Vector3.up * 1.0f, unit, volumeScale: 0.82f, pitchScale: 1.06f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxVaultGust, pos + Vector3.up * 1.1f, unit, volumeScale: 0.56f, pitchScale: 1.18f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceE, priority: 2, volume: 0.84f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterBackhop = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterDLand = false;
                    smoothExitClip = null;
                    PlayClip(e, unit, "atk_sp01", 0.76f, dur + 0.04f, 0.46f / dur, fade: 0.02f);
                    break;
                }

                case RyougiShikiCues.DKnifeDrop:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 groundPos = new Vector3(pos.x, floorY, pos.z);
                    Vector3 airPos = e?.HitLocation != null
                        ? e.HitLocation.position
                        : (e?.Transform != null ? e.Transform.position + Vector3.up * 1.65f : groundPos + Vector3.up * 2.40f);
                    Vector3 vFwd = e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    Fx(owner).Kit.PlayDKnifeDrop(owner, unit, airPos, groundPos, vFwd);
                    if (own) FollowCamera.Shake(2.2f, 0.065f);
                    if (owner != null && e?.ModelPrefab != null && e.Transform != null)
                    {
                        int entryIdx = owner.entries.IndexOf(e);
                        float clipTime = e.Animation != null && e.Animation["atk_sp01"] != null ? e.Animation["atk_sp01"].time : 0.96f;
                        owner.SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position, e.Transform.rotation,
                            "atk_sp01", clipTime,
                            ownerEntryIndex: entryIdx, timeScale: unit.TimeScale, animRate: 0f,
                            freezeDuration: 0.03f, startAlpha: 0.38f, fadeDelay: 0.01f, fadeDuration: 0.16f,
                            tint: WAfterimageTint, glow: WAfterimageGlow);
                    }
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxTossFlick, pos + Vector3.up * 1.2f, unit, volumeScale: 0.78f, pitchScale: 1.12f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlunge, pos + Vector3.up * 0.4f, unit, volumeScale: 0.72f, pitchScale: 1.14f);
                    break;
                }

                case RyougiShikiCues.DLand:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 vFwd = e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    Fx(owner).Kit.PlayDLand(owner, unit, new Vector3(pos.x, floorY, pos.z), vFwd);
                    if (own) FollowCamera.Shake(2.6f, 0.075f);
                    if (!unit.IsStunned && pickupSlashLockRemaining <= 0f)
                    {
                        lastActionWasBasicAttack = false;
                        // Skip atk_sp01's static 1.24..1.58s floor hold and rise smoothly out of crouch (1.62 -> 2.15s)
                        PlayClip(e, unit, "atk_sp01", 1.62f, 0.30f, 1.75f, fade: 0.06f);
                        smoothExitClip = "atk_sp01";
                        smoothExitFade = 0.16f;
                        moveCancelAfterDLand = true;
                    }
                    break;
                }

                case RyougiShikiCues.FThrow:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveProjectileContext<RyougiShikiF>(owner, unit, ev.Position, e, out var launchDir, out _);
                    Fx(owner).Kit.PlayFThrow(owner, unit, pos, launchDir, floorY);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, pos + Vector3.up * 1.0f, unit, volumeScale: 0.88f, pitchScale: 0.96f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeWhistle, pos + Vector3.up * 1.0f, unit, volumeScale: 0.76f, pitchScale: 1.04f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceQ, priority: 2, volume: 0.84f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterBackhop = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterDLand = false;
                    moveCancelAfterRLand = false;
                    // Seamless continuation from right-flank forehand release (7.40s) through wide follow-through (7.51s)
                    ContinueOrPlayClip(e, unit, "noble_mot", 7.40f, 0.22f, 0.50f, fade: 0.02f);
                    smoothExitClip = "noble_mot";
                    smoothExitFade = 0.22f;
                    break;
                }

                case RyougiShikiCues.FTurn:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveProjectileContext<RyougiShikiF>(owner, unit, ev.Position, e, out var newDir, out _);
                    Fx(owner).Kit.PlayFTurn(owner, unit, pos, newDir, floorY);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeWhistle, pos + Vector3.up * 1.0f, unit, volumeScale: 0.74f, pitchScale: 1.24f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxTossFlick, pos + Vector3.up * 1.0f, unit, volumeScale: 0.58f, pitchScale: 1.18f);
                    break;
                }

                case RyougiShikiCues.FHitOut:
                case RyougiShikiCues.FHitReturn:
                {
                    bool returning = ev.SecondaryId == RyougiShikiCues.FHitReturn;
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveProjectileContext<RyougiShikiF>(owner, unit, ev.Position, e, out var flyDir, out _);
                    Fx(owner).Kit.PlayFHit(owner, unit, pos, flyDir, returning, floorY);

                    int victimId = FindClosestEnemyUnitId(owner, unit, ev.Position, 140f);
                    if (victimId >= 0)
                        owner?.TriggerHitFlash(victimId, returning ? 0.135f : 0.095f);
                    bool victimIsLocal = victimId >= 0 && owner?.boundClient != null && victimId == owner.boundClient.OwnUnitId;
                    if (own || victimIsLocal)
                        FollowCamera.Shake(returning ? 4.8f : 3.0f, returning ? 0.115f : 0.08f);

                    RyougiShikiAudio.PlayPositional(owner, returning ? RyougiShikiAudio.SfxCutHeavy : RyougiShikiAudio.SfxCutMed,
                        pos + Vector3.up * 1.0f, unit, volumeScale: returning ? 0.94f : 0.86f, pitchScale: returning ? 1.02f : 1.04f);
                    if (returning)
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 1.0f, unit, volumeScale: 0.74f, pitchScale: 1.06f);
                    break;
                }

                case RyougiShikiCues.FArrive:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Fx(owner).Kit.PlayFArrive(pos, floorY);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlunge, pos + Vector3.up * 0.6f, unit, volumeScale: 0.62f, pitchScale: 1.14f);
                    break;
                }

                case RyougiShikiCues.QThrow:
                {
                    lastQWasRicocheted = false;
                    lastQRicoStickyTimer = 0f;
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 throwFwd = unit.Facing.LengthSquared() > 1e-4f
                        ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized
                        : (e?.Transform != null ? e.Transform.forward : Vector3.forward);
                    Fx(owner).PlayQThrow(owner, unit, pos, throwFwd, floorY);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, pos + Vector3.up * 1.0f, unit, volumeScale: 0.86f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeWhistle, pos + Vector3.up * 1.0f, unit, volumeScale: 0.68f, pitchScale: 1.12f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceQ, priority: 2, volume: 0.86f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterBackhop = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterRLand = false;
                    // Wide-stance dynamic overhand release & follow-through (12.50 -> 12.65s) out of atk_ex01 overhead windup
                    PlayClip(e, unit, "noble_mot", 12.50f, 0.34f, 0.45f, fade: 0.09f);
                    smoothExitClip = "noble_mot";
                    smoothExitFade = 0.30f;
                    break;
                }

                case RyougiShikiCues.QRicochetWall:
                {
                    lastQWasRicocheted = true;
                    lastQRicoStickyTimer = 0.65f;
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveQProjectileContext(owner, unit, ev.Position, e, out var outDir, out _);
                    Fx(owner).PlayQRicochetWall(owner, unit, pos, outDir, floorY);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxRicochetWall, pos + Vector3.up * 0.9f, unit, volumeScale: 0.92f, pitchScale: 1.08f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxRicochetRing, pos + Vector3.up * 0.9f, unit, volumeScale: 0.62f, pitchScale: 1.16f);
                    break;
                }

                case RyougiShikiCues.QRicochetKnife:
                {
                    lastQWasRicocheted = true;
                    lastQRicoStickyTimer = 0.65f;
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveQProjectileContext(owner, unit, ev.Position, e, out var outDir, out _);
                    Fx(owner).PlayQRicochetKnife(owner, unit, pos, outDir, floorY);
                    if (own) FollowCamera.Shake(3.2f, 0.085f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxRicochetKnife, pos + Vector3.up * 0.9f, unit, volumeScale: 0.98f, pitchScale: 1.04f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, pos + Vector3.up * 0.9f, unit, volumeScale: 0.74f);
                    break;
                }

                case RyougiShikiCues.QHit:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    bool foundQ = ResolveQProjectileContext(owner, unit, ev.Position, e, out var flyDir, out bool ricocheted);
                    if (!foundQ && lastQWasRicocheted) ricocheted = true;
                    Fx(owner).PlayQHit(owner, unit, pos, flyDir, ricocheted, floorY);

                    int victimId = FindClosestEnemyUnitId(owner, unit, ev.Position, 130f);
                    if (victimId >= 0)
                        owner?.TriggerHitFlash(victimId, ricocheted ? 0.14f : 0.10f);
                    bool victimIsLocal = victimId >= 0 && owner?.boundClient != null && victimId == owner.boundClient.OwnUnitId;
                    if (own || victimIsLocal)
                        FollowCamera.Shake(ricocheted ? 5.2f : 3.2f, ricocheted ? 0.12f : 0.085f);

                    RyougiShikiAudio.PlayPositional(owner, ricocheted ? RyougiShikiAudio.SfxCutHeavy : RyougiShikiAudio.SfxCutMed,
                        pos + Vector3.up * 1.0f, unit, volumeScale: ricocheted ? 0.94f : 0.88f, pitchScale: 1.04f);
                    if (ricocheted)
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 1.0f, unit, volumeScale: 0.74f, pitchScale: 1.06f);
                    break;
                }

                case RyougiShikiCues.EHit:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveProjectileContext<RyougiShikiE>(owner, unit, ev.Position, e, out var flyDir, out _);
                    Fx(owner).Kit.PlayEHit(owner, unit, pos, flyDir, floorY);

                    int victimId = FindClosestEnemyUnitId(owner, unit, ev.Position, 130f);
                    if (victimId >= 0)
                        owner?.TriggerHitFlash(victimId, 0.125f);
                    bool victimIsLocal = victimId >= 0 && owner?.boundClient != null && victimId == owner.boundClient.OwnUnitId;
                    if (own || victimIsLocal)
                        FollowCamera.Shake(4.2f, 0.105f);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutHeavy, pos + Vector3.up * 1.0f, unit, volumeScale: 0.94f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 1.0f, unit, volumeScale: 0.72f, pitchScale: 1.08f);
                    break;
                }

                case RyougiShikiCues.WDash:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 dashStart = new Vector3(pos.x, floorY, pos.z);
                    Vector3 dashFwd = unit.Facing.LengthSquared() > 1e-4f
                        ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized
                        : (e?.Transform != null ? e.Transform.forward : Vector3.forward);
                    dashFwd.y = 0f;
                    wDashDir = dashFwd.sqrMagnitude > 1e-4f ? dashFwd.normalized : Vector3.forward;
                    wGhostTimer = 0.090f;

                    Fx(owner).PlayWDashStart(owner, unit, dashStart, wDashDir, floorY);
                    if (owner != null && e?.ModelPrefab != null)
                    {
                        int entryIdx = owner.entries.IndexOf(e);
                        owner.SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            dashStart,
                            Quaternion.LookRotation(wDashDir, Vector3.up),
                            "dash_run",
                            0.02f,
                            ownerEntryIndex: entryIdx,
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0.03f,
                            startAlpha: 0.44f,
                            fadeDelay: 0.01f,
                            fadeDuration: 0.16f,
                            tint: WAfterimageTint,
                            glow: WAfterimageGlow);
                    }
                    if (own) FollowCamera.Shake(2.4f, 0.075f);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDashWhoosh, pos + Vector3.up * 0.9f, unit, volumeScale: 0.88f, pitchScale: 1.10f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceW, priority: 2, volume: 0.88f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterRLand = false;
                    smoothExitClip = null;
                    pickupSlashLockRemaining = 0f;
                    ContinueOrPlayClip(e, unit, "dash_run", 0.00f, 0.24f, 1.25f, fade: 0.03f);
                    break;
                }

                case RyougiShikiCues.WRefresh:
                {
                    Vector3 heroPos = e?.Transform != null ? e.Transform.position : pos;
                    Quaternion heroRot = e?.Transform != null ? e.Transform.rotation : Quaternion.identity;
                    Fx(owner).PlayWRefreshCue(heroPos, heroRot);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxWRefresh, pos + Vector3.up * 1.1f, unit, volumeScale: own ? 0.62f : 0.36f, pitchScale: 1.08f, spatial: !own);
                    break;
                }

                case RyougiShikiCues.EBackhop:
                {
                    var eBack = RyougiShikiE.Of(unit);
                    bool hopping = eBack != null && eBack.IsHopping;
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 throwFwd = eBack != null && eBack.AimDir.LengthSquared() > 1e-4f
                        ? new Vector3(eBack.AimDir.X, 0f, eBack.AimDir.Y).normalized
                        : (unit.Facing.LengthSquared() > 1e-4f
                            ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized
                            : (e?.Transform != null ? e.Transform.forward : Vector3.forward));

                    lastActionWasBasicAttack = false;
                    moveCancelAfterBackhop = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterDLand = false;
                    moveCancelAfterRLand = false;
                    eAirThrowLandBlended = false;
                    smoothExitClip = null;

                    PlayCycleVoice(e, RyougiShikiAudio.VoiceE, priority: 2, volume: 0.84f);

                    if (hopping)
                    {
                        Fx(owner).Kit.PlayEBackhopTakeoff(owner, unit, pos, throwFwd, floorY);
                        if (owner != null && e?.ModelPrefab != null)
                        {
                            int entryIdx = owner.entries.IndexOf(e);
                            owner.SpawnIkkiAfterimage(
                                e.ModelPrefab,
                                new Vector3(pos.x, floorY, pos.z),
                                Quaternion.LookRotation(RyougiShikiFx.FlatDir(throwFwd), Vector3.up),
                                "atk_b01", 0.36f,
                                ownerEntryIndex: entryIdx, timeScale: unit.TimeScale, animRate: 0f,
                                freezeDuration: 0.03f, startAlpha: 0.42f, fadeDelay: 0.01f, fadeDuration: 0.16f,
                                tint: WAfterimageTint, glow: WAfterimageGlow);
                        }
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBackhop, pos + Vector3.up * 0.9f, unit, volumeScale: 0.82f);

                        // Immediate tucked backward leap (atk_b01 0.34 -> 0.43s across 0.10s), staying compact before mid-air throw
                        float throwT = Mathf.Max(0.06f, eBack.BackhopThrowTime);
                        PlayClip(e, unit, "atk_b01", 0.34f, throwT + 0.05f, 0.09f / throwT, fade: 0.03f);
                    }
                    else
                    {
                        if (e?.Transform != null)
                            Fx(owner).Kit.PlayECastGlint(e.Transform.position, e.Transform.rotation);
                        float throwT = Mathf.Max(0.06f, eBack?.BackhopThrowTime ?? 0.11f);
                        PlayClip(e, unit, "noble_mot", 12.478f, throwT + 0.05f, 0.044f / throwT, fade: 0.03f);
                    }
                    break;
                }

                case RyougiShikiCues.EThrow:
                {
                    var eThrow = RyougiShikiE.Of(unit);
                    bool airborne = eThrow != null && eThrow.IsHopping && eThrow.Phase == RyougiShikiEPhase.Backhop;
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 throwFwd = eThrow != null && eThrow.AimDir.LengthSquared() > 1e-4f
                        ? new Vector3(eThrow.AimDir.X, 0f, eThrow.AimDir.Y).normalized
                        : (unit.Facing.LengthSquared() > 1e-4f
                            ? new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized
                            : (e?.Transform != null ? e.Transform.forward : Vector3.forward));
                    Fx(owner).Kit.PlayEThrow(owner, unit, pos, throwFwd, floorY, airborne);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, pos + Vector3.up * 1.1f, unit, volumeScale: 0.88f, pitchScale: 1.06f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterRLand = false;
                    if (airborne)
                    {
                        // Explosive mid-air forward knife throw (atk_a01 0.35 -> 0.47s), then StepHeroView blends into atk_b01 landing brace
                        eAirThrowLandBlended = false;
                        smoothExitClip = null;
                        moveCancelAfterBackhop = false;
                        PlayClip(e, unit, "atk_a01", 0.35f, 0.16f, 1.05f, fade: 0.035f);
                    }
                    else
                    {
                        ContinueOrPlayClip(e, unit, "noble_mot", 12.52f, 0.24f, 0.48f, fade: 0.03f);
                        smoothExitClip = "noble_mot";
                        smoothExitFade = 0.24f;
                        moveCancelAfterBackhop = false;
                    }
                    break;
                }

                case RyougiShikiCues.TToss:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 heroPos = e?.Transform != null ? e.Transform.position : pos;
                    Quaternion heroRot = e?.Transform != null ? e.Transform.rotation : Quaternion.identity;
                    Fx(owner).Kit.PlayTToss(heroPos, heroRot, floorY);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxTossFlick, pos + Vector3.up * 1.3f, unit, volumeScale: 0.74f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticGlint, pos + Vector3.up * 1.4f, unit, volumeScale: 0.42f, pitchScale: 1.15f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceT, priority: 1, volume: 0.78f);

                    if (lastUnitSpeed <= 18f && unit.Dash == null && unit.Casting == null)
                    {
                        lastActionWasBasicAttack = false;
                        PlayClip(e, unit, "atk_q01", 0.675f, 0.18f, 0.55f, fade: 0.05f);
                        smoothExitClip = "atk_q01";
                        smoothExitFade = 0.28f;
                    }
                    break;
                }

                case RyougiShikiCues.TLand:
                {
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 vFwd = e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    Fx(owner).Kit.PlayTLand(owner, unit, new Vector3(pos.x, floorY, pos.z), vFwd);
                    if (own) FollowCamera.Shake(2.2f, 0.065f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlunge, pos, unit, volumeScale: 0.70f, pitchScale: 1.16f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlant, pos, unit, volumeScale: 0.82f);
                    break;
                }

                case RyougiShikiCues.RThrust1:
                case RyougiShikiCues.RThrust2:
                case RyougiShikiCues.RThrust3:
                {
                    int idx = ev.SecondaryId - RyougiShikiCues.RThrust1;
                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    smoothExitClip = null;

                    Vector3 casterWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    Vector3 aimFwd = ResolveRFwd(unit, e);
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveLiveRTarget(owner, unit, pos, floorY, out int rTargetId, out bool rTargetLocal, out Vector3 impactPos, out _);
                    Fx(owner).PlayRThrust(owner, unit, idx, new Vector3(casterWorld.x, floorY, casterWorld.z), aimFwd, impactPos, floorY);
                    if (rTargetId >= 0)
                        owner.TriggerHitFlash(rTargetId, idx == 0 ? 0.10f : (idx == 1 ? 0.115f : 0.15f));
                    if (own || rTargetLocal)
                        FollowCamera.Shake(idx == 0 ? 3.2f : (idx == 1 ? 4.4f : 6.4f), idx == 0 ? 0.085f : (idx == 1 ? 0.105f : 0.145f));

                    if (idx == 0)
                    {
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBladeSlash, pos + Vector3.up * 1.0f, unit, volumeScale: 0.84f, pitchScale: 1.06f);
                        RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRThrust1, priority: 4, volumeScale: 0.92f, allowSamePriorityOverride: true);
                        // Continues smoothly from cast windup (0.256s) through 0.28s thrust peak (+28ms after cue)
                        ContinueOrPlayClip(e, unit, "atk_ex01", 0.255f, 0.28f, 0.85f, fade: 0.03f);
                    }
                    else if (idx == 1)
                    {
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutHeavy, pos + Vector3.up * 1.0f, unit, volumeScale: 0.86f, pitchScale: 1.04f);
                        RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRThrust2, priority: 4, volumeScale: 0.92f, allowSamePriorityOverride: true);
                        // Synced to measured attach_weapon_end peak (0.90s) at ~+0.05s after cue
                        PlayClip(e, unit, "atk_q02", 0.855f, 0.28f, 0.88f, fade: 0.03f);
                    }
                    else
                    {
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutRip, pos + Vector3.up * 1.0f, unit, volumeScale: 0.92f);
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 1.0f, unit, volumeScale: 0.68f);
                        RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRThrust3, priority: 4, volumeScale: 0.94f, allowSamePriorityOverride: true);
                        // Synced to measured attach_weapon_end peak (0.58s) at ~+0.055s after cue
                        PlayClip(e, unit, "atk_b02", 0.525f, 0.32f, 0.95f, fade: 0.03f);
                    }
                    break;
                }

                case RyougiShikiCues.RLaunch:
                {
                    Vector3 casterWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    Vector3 aimFwd = ResolveRFwd(unit, e);
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveLiveRTarget(owner, unit, pos, floorY, out int rTargetId, out bool rTargetLocal, out Vector3 impactPos, out _);
                    Fx(owner).PlayRLaunch(owner, unit, new Vector3(casterWorld.x, floorY, casterWorld.z), aimFwd, impactPos, floorY);
                    if (rTargetId >= 0) owner.TriggerHitFlash(rTargetId, 0.18f);
                    if (own || rTargetLocal) FollowCamera.Shake(7.8f, 0.17f);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxLaunchSonic, pos + Vector3.up * 1.1f, unit, volumeScale: 0.92f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxLaunchBurst, pos + Vector3.up * 1.1f, unit, volumeScale: 0.78f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceRLaunch, priority: 5, volume: 0.94f, allowSamePriorityOverride: true);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    // Synced to measured atk_q01 rising uppercut peak (0.70s) at ~+0.048s after cue
                    PlayClip(e, unit, "atk_q01", 0.655f, 0.24f, 0.95f, fade: 0.03f);
                    smoothExitClip = "atk_q01";
                    smoothExitFade = 0.24f;
                    break;
                }

                case RyougiShikiCues.RVault:
                {
                    var rVault = RyougiShikiR.Of(unit);
                    Vector3 casterWorld = e?.Transform != null ? e.Transform.position : pos;
                    Vector3 aimFwd = ResolveRFwd(unit, e);
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 backDir = -aimFwd;
                    if (rVault != null)
                    {
                        var delta = rVault.VaultEndPos - rVault.VaultStartPos;
                        if (delta.LengthSquared() > 1f)
                            backDir = new Vector3(delta.X, 0f, delta.Y).normalized;
                    }
                    Fx(owner).PlayRVault(owner, unit, casterWorld, aimFwd, backDir, floorY);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBackhop, pos + Vector3.up * 1.2f, unit, volumeScale: 0.80f, pitchScale: 0.94f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxVaultGust, pos + Vector3.up * 1.2f, unit, volumeScale: 0.48f, pitchScale: 1.15f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterRLand = false;
                    rAirThrowLandBlended = false;
                    smoothExitClip = null;
                    // Airborne vault ascent (0.38 -> 0.575s across 0.30s): tucks legs cleanly & cocks knife high overhead at apex
                    PlayClip(e, unit, "atk_b01", 0.38f, 0.34f, 0.65f, fade: 0.055f);
                    break;
                }

                case RyougiShikiCues.RKnifeThrow:
                {
                    var rThrow = RyougiShikiR.Of(unit);
                    float h = (rThrow?.CasterHeight ?? 0f) * WorldScale.MetersPerUnit;
                    float floorY = ResolveFloorY(unit, e, pos);
                    Vector3 airPos = e?.Transform != null ? e.Transform.position : new Vector3(pos.x, floorY + h, pos.z);
                    Vector3 aimFwd = ResolveRFwd(unit, e);
                    float knifePlaneY = floorY + 235f * WorldScale.MetersPerUnit;
                    float targetDistM = hasTrackedRTarget
                        ? Vector3.Distance(new Vector3(airPos.x, 0f, airPos.z), new Vector3(trackedRTargetGround.x, 0f, trackedRTargetGround.z))
                        : 3.4f;
                    Fx(owner).PlayRKnifeThrow(owner, unit, airPos, aimFwd, knifePlaneY, targetDistM);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, airPos + Vector3.up * 0.9f, unit, volumeScale: 0.88f, pitchScale: 0.96f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticEyes, airPos + Vector3.up * 0.9f, unit, volumeScale: 0.56f, pitchScale: 1.14f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceRThrow, priority: 5, volume: 0.94f, allowSamePriorityOverride: true);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    moveCancelAfterRLand = false;
                    rAirThrowLandBlended = false;
                    smoothExitClip = null;
                    // Explosive full-reach mid-air dart throw (atk_a01 0.35 -> 0.40s release snap -> 0.48s recoil whip),
                    // then StepHeroView blends seamlessly into atk_b01 0.72..0.84s for wide athletic landing!
                    PlayClip(e, unit, "atk_a01", 0.35f, 0.22f, 0.80f, fade: 0.045f);
                    break;
                }

                case RyougiShikiCues.RKnifeHit:
                {
                    var rHit = RyougiShikiR.Of(unit);
                    float floorY = ResolveFloorY(unit, e, pos);
                    ResolveLiveRTarget(owner, unit, pos, floorY, out int rTargetId, out bool rTargetLocal, out Vector3 targetGround, out float liveTargetH);
                    float targetAirH = liveTargetH > 0.1f
                        ? liveTargetH
                        : ((rHit?.LaunchHeight ?? 220f) * WorldScale.MetersPerUnit * 0.88f);
                    Vector3 aimFwd = ResolveRFwd(unit, e);
                    Vector3 hitAirPos = targetGround + Vector3.up * (targetAirH + 0.95f);
                    float dropOffM = (rHit?.KnifeDropOffset ?? 45f) * WorldScale.MetersPerUnit;
                    Vector3 knifeDropGroundPos = targetGround + aimFwd * dropOffM;

                    Fx(owner).PlayRKnifeFinisher(owner, unit, hitAirPos, aimFwd, knifeDropGroundPos);
                    if (rTargetId >= 0) owner.TriggerHitFlash(rTargetId, 0.24f);
                    if (own || rTargetLocal) FollowCamera.Shake(11.5f, 0.24f);

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxFinisherSever, hitAirPos, unit, volumeScale: 0.96f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxFinisherCleave, hitAirPos, unit, volumeScale: 0.74f, pitchScale: 1.08f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, hitAirPos, unit, volumeScale: 0.62f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceRFinisher, priority: 6, volume: 0.96f, allowSamePriorityOverride: true);
                    break;
                }

                case RyougiShikiCues.GBoundaryCast:
                {
                    Vector3 casterWorld = e?.Transform != null ? e.Transform.position : pos;
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticEyes, casterWorld + Vector3.up * 1.1f, unit, volumeScale: 0.92f, pitchScale: 0.92f, spatial: !own);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, casterWorld + Vector3.up * 1.1f, unit, volumeScale: 0.78f, pitchScale: 0.88f, spatial: !own);
                    RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRFinisher[2], priority: 7, volumeScale: 1.0f, allowSamePriorityOverride: true);
                    var fxCast = owner.SpawnTimed(RyougiShikiFx.MdxMysticSever, unit, -1, null, 0.80f, casterWorld + Vector3.up * 1.05f, Quaternion.identity, destroyImmediate: false);
                    if (fxCast != null) fxCast.Scale = 1.45f;
                    if (own)
                    {
                        FollowCamera.Shake(5.5f, 0.18f);
                        ownsBoundaryFlash = true;
                        GameHud.TriggerScreenFlash(new Color(0.98f, 0.99f, 1.00f, 0.52f), new Color(0.84f, 0.88f, 0.94f, 0f), 0.38f);
                    }
                    break;
                }

                case RyougiShikiCues.GBoundaryEnter:
                {
                    var gEnter = RyougiShikiG.Of(unit);
                    bool localParticipant = own || (owner?.ActiveOwnUnit != null && gEnter != null && gEnter.ContainsParticipant(owner.ActiveOwnUnit.Id));
                    Vector3 arenaCenter = RyougiBoundaryArenaView.DefaultStageOrigin;
                    RyougiBoundaryArenaView.TriggerFloorRipple(arenaCenter, 1.5f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, arenaCenter + Vector3.up * 1.2f, unit, volumeScale: 0.95f, pitchScale: 0.82f, spatial: !localParticipant);
                    if (localParticipant)
                    {
                        FollowCamera.Shake(6.5f, 0.20f);
                        ownsBoundaryFlash = true;
                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.82f), new Color(0.88f, 0.91f, 0.96f, 0f), 0.45f);
                    }
                    break;
                }

                case RyougiShikiCues.GBoundaryStrike:
                {
                    var gStrike = RyougiShikiG.Of(unit);
                    bool localParticipant = own || (owner?.ActiveOwnUnit != null && gStrike != null && gStrike.ContainsParticipant(owner.ActiveOwnUnit.Id));
                    Vector3 arenaCenter = RyougiBoundaryArenaView.DefaultStageOrigin;
                    RyougiBoundaryArenaView.TriggerFloorRipple(arenaCenter, 2.0f);

                    var fxSever = owner.SpawnTimed(RyougiShikiFx.MdxMysticSever, unit, -1, null, 0.95f, arenaCenter + Vector3.up * 1.6f, Quaternion.identity, destroyImmediate: false);
                    if (fxSever != null) fxSever.Scale = 2.60f;
                    var fxLine = owner.SpawnTimed(RyougiShikiFx.MdxFlashLine, unit, -1, null, 0.65f, arenaCenter + Vector3.up * 1.4f, Quaternion.Euler(0f, 14f, 0f), destroyImmediate: false);
                    if (fxLine != null)
                    {
                        fxLine.Scale = 2.80f;
                        if (fxLine.Mdx != null) fxLine.Mdx.HueShift = RyougiShikiFx.CrimsonHueShiftFromBlue;
                    }

                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxFinisherCleave, arenaCenter + Vector3.up * 2.0f, unit, volumeScale: 1.0f, pitchScale: 0.86f, spatial: !localParticipant);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxFinisherSever, arenaCenter + Vector3.up * 2.0f, unit, volumeScale: 0.96f, pitchScale: 0.90f, spatial: !localParticipant);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, arenaCenter + Vector3.up * 2.0f, unit, volumeScale: 0.90f, pitchScale: 0.88f, spatial: !localParticipant);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, arenaCenter + Vector3.up * 2.0f, unit, volumeScale: 0.86f, pitchScale: 0.80f, spatial: !localParticipant);
                    if (localParticipant)
                    {
                        FollowCamera.Shake(11.5f, 0.30f);
                        ownsBoundaryFlash = true;
                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.90f), new Color(0.86f, 0.90f, 0.95f, 0f), 0.30f);
                    }
                    break;
                }

                case RyougiShikiCues.GBoundaryReturn:
                {
                    var gRet = RyougiShikiG.Of(unit);
                    bool localParticipant = own || (owner?.ActiveOwnUnit != null && gRet != null && gRet.ContainsParticipant(owner.ActiveOwnUnit.Id));
                    Vector3 arenaCenter = RyougiBoundaryArenaView.DefaultStageOrigin;
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticGlint, arenaCenter + Vector3.up * 1.5f, unit, volumeScale: 0.78f, pitchScale: 0.92f, spatial: !localParticipant);
                    if (localParticipant)
                    {
                        ownsBoundaryFlash = true;
                        GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, 0.55f), new Color(0.86f, 0.90f, 0.95f, 0f), 0.52f);
                    }
                    break;
                }
            }
        }

        bool ResolveQProjectileContext(UnitViews owner, Unit unit, System.Numerics.Vector2 cueSimPos, Entry e, out Vector3 dir, out bool ricocheted) =>
            ResolveProjectileContext<RyougiShikiQ>(owner, unit, cueSimPos, e, out dir, out ricocheted);

        bool ResolveProjectileContext<TAb>(UnitViews owner, Unit unit, System.Numerics.Vector2 cueSimPos, Entry e, out Vector3 dir, out bool ricocheted)
            where TAb : Ability
        {
            dir = e?.Transform != null ? e.Transform.forward : new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            ricocheted = false;
            var world = owner?.boundClient?.World ?? lastDrawnWorld;
            if (world != null)
            {
                var projs = world.Projectiles;
                float bestDistSq = float.PositiveInfinity;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.SourceItem != ItemId.None) continue;
                    if ((uint)p.AbilityIndex >= (uint)unit.Abilities.Count) continue;
                    if (!(unit.Abilities[p.AbilityIndex] is TAb)) continue;
                    float dSq = System.Numerics.Vector2.DistanceSquared(p.Position, cueSimPos);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        ricocheted = p.Ricocheted;
                        if (p.Direction.LengthSquared() > 1e-6f)
                            dir = new Vector3(p.Direction.X, 0f, p.Direction.Y).normalized;
                    }
                }
                if (bestDistSq < float.PositiveInfinity) return true;
            }
            if (e?.Transform != null && cueSimPos != default)
            {
                Vector3 delta = WorldScale.ToWorld(cueSimPos) - e.Transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 1e-4f) dir = delta.normalized;
            }
            return false;
        }

        void ResolveLiveRTarget(
            UnitViews owner, Unit unit, Vector3 fallbackPos, float floorY,
            out int targetId, out bool targetIsLocal, out Vector3 targetGround, out float targetHeightM)
        {
            if (hasTrackedRTarget && trackedRTargetId >= 0)
            {
                targetId = trackedRTargetId;
                targetIsLocal = trackedRTargetIsLocal;
                targetGround = new Vector3(trackedRTargetGround.x, floorY, trackedRTargetGround.z);
                targetHeightM = trackedRTargetHeightM;
                return;
            }

            targetId = -1;
            targetIsLocal = false;
            targetGround = new Vector3(fallbackPos.x, floorY, fallbackPos.z);
            targetHeightM = 0f;

            var rAb = RyougiShikiR.Of(unit);
            var world = owner?.boundClient?.World ?? lastDrawnWorld;
            if (rAb != null && rAb.PrimaryTargetId >= 0 && world?.GetUnit(rAb.PrimaryTargetId) is Unit rTarget)
            {
                targetId = rTarget.Id;
                targetIsLocal = owner?.boundClient != null && rTarget.Id == owner.boundClient.OwnUnitId;
                Vector3 g = TryFindUnitWorldPos(owner, rTarget.Id, out var livePos)
                    ? livePos
                    : WorldScale.ToWorld(rTarget.Position);
                targetGround = new Vector3(g.x, floorY, g.z);
                targetHeightM = world.UnitHeight(rTarget) * WorldScale.MetersPerUnit;
            }
        }

        int FindClosestEnemyUnitId(UnitViews owner, Unit caster, System.Numerics.Vector2 simPos, float maxRadiusUnits)
        {
            var world = owner?.boundClient?.World ?? lastDrawnWorld;
            if (world == null || caster == null) return -1;
            float bestSq = maxRadiusUnits * maxRadiusUnits;
            int bestId = -1;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || !u.IsAlive || u.Team == caster.Team) continue;
                float dSq = System.Numerics.Vector2.DistanceSquared(u.Position, simPos);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestId = u.Id;
                }
            }
            return bestId;
        }

        static Vector3 ResolveRFwd(Unit unit, Entry e)
        {
            var r = RyougiShikiR.Of(unit);
            if (r != null && r.AimDir.LengthSquared() > 1e-4f)
                return new Vector3(r.AimDir.X, 0f, r.AimDir.Y).normalized;
            if (e?.Transform != null)
            {
                var f = e.Transform.forward;
                f.y = 0f;
                if (f.sqrMagnitude > 1e-4f) return f.normalized;
            }
            return new Vector3(unit.Facing.X, 0f, unit.Facing.Y).normalized;
        }

        static float ResolveFloorY(Unit unit, Entry e, Vector3 cueWorldPos)
        {
            if (Application.isPlaying && MapWorld.Current != null)
                return WorldScale.GroundY(cueWorldPos.x, cueWorldPos.z);
            if (e?.Transform != null)
            {
                float casterH = Mathf.Max(
                    RyougiShikiR.Of(unit)?.CasterHeight ?? 0f,
                    Mathf.Max(
                        RyougiShikiD.Of(unit)?.CasterHeight ?? 0f,
                        RyougiShikiE.Of(unit)?.CasterHeight ?? 0f)) * WorldScale.MetersPerUnit;
                return e.Transform.position.y - casterH;
            }
            return cueWorldPos.y;
        }

        void PlayCycleVoice(Entry e, string[] pool, int priority, float volume, bool allowSamePriorityOverride = false)
        {
            if (pool == null || pool.Length == 0) return;
            string clip = pool[voiceCounter++ % pool.Length];
            RyougiShikiAudio.PlayVoice(e, voice, clip, priority, volume, allowSamePriorityOverride);
        }

        static void ContinueOrPlayClip(Entry e, Unit unit, string clip, float startSec, float duration, float rate, float fade = 0f)
        {
            if (e?.Animation == null || string.IsNullOrEmpty(clip)) return;
            var st = e.Animation[clip];
            if (st != null && e.Clip == clip && e.Animation.IsPlaying(clip) && Mathf.Abs(st.time - startSec) <= 0.15f)
            {
                e.ActionRemaining = duration;
                e.ActionBaseRate = rate;
                e.PlayOutRate = -1f;
                st.speed = rate * unit.TimeScale;
                return;
            }
            PlayClip(e, unit, clip, startSec, duration, rate, fade);
        }

        static void PlayClip(Entry e, Unit unit, string clip, float startSec, float duration, float rate, float fade = 0f)
        {
            if (e?.Animation == null || string.IsNullOrEmpty(clip)) return;
            float scaledFade = fade > 0f ? ViewClock.ScaledCrossFade(fade, unit != null ? unit.TimeScale : 1f) : 0f;
            if (e.Animation[clip] != null)
            {
                PlayActionClipAt(e, unit, clip, startSec, duration, rate, playOutRate: -1f, fade: scaledFade);
                return;
            }
            if (e.Animation["attack_1"] != null)
                PlayActionClipAt(e, unit, "attack_1", 0f, duration, rate, playOutRate: -1f, fade: scaledFade);
        }
    }
}
