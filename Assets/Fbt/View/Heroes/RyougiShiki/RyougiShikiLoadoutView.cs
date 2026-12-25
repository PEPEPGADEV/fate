using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Presentation controller for Ryougi Shiki (<c>shiki_ryougi.fbx</c>):
    /// drives FGO Arcade animations, MBAACC combat SFX &amp; Maaya Sakamoto voice lines (<see cref="RyougiShikiAudio"/>),
    /// and 3D tanto &amp; minimalist ground gameplay markers (<see cref="RyougiShikiVfxEngine"/>).
    /// Combat skill VFX are intentionally omitted pending next-session design.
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

        readonly List<DrawKnifeEntry> knivesToDraw = new List<DrawKnifeEntry>(8);
        readonly List<DrawFallingEntry> fallingToDraw = new List<DrawFallingEntry>(4);
        readonly List<DrawQPreviewEntry> qPreviewsToDraw = new List<DrawQPreviewEntry>(4);
        readonly RyougiShikiAudio.VoiceChannel voice = new RyougiShikiAudio.VoiceChannel();

        bool wasDashingW;
        bool wasInRAirVault;
        bool lastActionWasBasicAttack;
        bool moveCancelAfterBackhop;
        bool moveCancelAfterDashEnd;
        float pickupSlashLockRemaining;
        float lastUnitSpeed;
        string smoothExitClip;
        float smoothExitFade;

        float fxClock;
        int voiceCounter;
        int aaCounter;

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            if (!resetActive) return;
            knivesToDraw.Clear();
            fallingToDraw.Clear();
            qPreviewsToDraw.Clear();
            voice.Clear(e?.VoiceAudio);
            wasDashingW = false;
            wasInRAirVault = false;
            pickupSlashLockRemaining = 0f;
            smoothExitClip = null;
            smoothExitFade = 0f;
            moveCancelAfterBackhop = false;
            moveCancelAfterDashEnd = false;
            lastActionWasBasicAttack = false;
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            knivesToDraw.Clear();
            fallingToDraw.Clear();
            qPreviewsToDraw.Clear();
            voice.Clear(e?.VoiceAudio);
            wasDashingW = false;
            wasInRAirVault = false;
            pickupSlashLockRemaining = 0f;
            smoothExitClip = null;
            smoothExitFade = 0f;
            moveCancelAfterBackhop = false;
            moveCancelAfterDashEnd = false;
            lastActionWasBasicAttack = false;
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
            var r = RyougiShikiR.Of(unit);
            return r != null && (r.Phase == RyougiShikiRPhase.Thrusts
                || r.Phase == RyougiShikiRPhase.LaunchFollowThrough
                || r.Phase == RyougiShikiRPhase.AirVault);
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            if (anim != null && anim["atk_a02"] != null && anim["atk_b02"] != null)
            {
                clip = toggle ? "atk_b02" : "atk_a02";
                rate = toggle ? 0.82f : 1.00f;
                duration = toggle ? 0.36f : 0.44f;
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
            pickupSlashLockRemaining = 0f;
            smoothExitClip = null;

            if (ab is RyougiShikiQ)
                PlayClip(e, unit, "atk_ex01", 0.48f, cast + 0.04f, 0.50f, fade: 0.09f);
            else if (ab is RyougiShikiW)
                PlayClip(e, unit, "dash_run", 0.00f, cast + 0.06f, 1.20f, fade: 0.03f);
            else if (ab is RyougiShikiE)
                PlayClip(e, unit, "noble_mot", 12.37f, cast + 0.04f, 1.00f, fade: 0.045f);
            else if (ab is RyougiShikiR)
                PlayClip(e, unit, "atk_ex01", 0.06f, cast + 0.30f, 0.88f, fade: 0.04f);
        }

        public bool StepHeroView(UnitViews owner, Entry e, int entryIndex, Simulation drawnWorld, Unit unit,
            bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            knivesToDraw.Clear();
            fallingToDraw.Clear();
            qPreviewsToDraw.Clear();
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

            if (moveCancelAfterBackhop && e != null)
            {
                if (e.ActionRemaining <= 0f || e.Clip != "atk_sp01")
                    moveCancelAfterBackhop = false;
                else if (unit.Knockback == null && unit.MoveTarget != null && e.ActionRemaining <= 0.12f
                    && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["atk_sp01"] != null) e.Animation["atk_sp01"].speed = 0f;
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    moveCancelAfterBackhop = false;
                }
            }

            if (moveCancelAfterDashEnd && e != null)
            {
                if (e.ActionRemaining <= 0f || e.Clip != "dash_end")
                    moveCancelAfterDashEnd = false;
                else if (e.ActionRemaining <= 0.26f && unit.MoveTarget != null && unitSpeed > 18f
                    && unit.Casting == null && unit.Dash == null)
                {
                    smoothExitClip = null;
                    e.ActionRemaining = 0f;
                    moveCancelAfterDashEnd = false;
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
                else if (smoothExitClip == "noble_mot" && e.ActionRemaining <= 0.19f && unit.MoveTarget != null && unitSpeed > 18f && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Animation != null && e.Animation["noble_mot"] != null) e.Animation["noble_mot"].speed = 0f;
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
                        TargetPos = WorldScale.ToWorld(f.TargetPos),
                        Elapsed = f.Elapsed,
                        Duration = f.Duration,
                        PeakHeightMeters = peakM,
                        Locked = f.Locked,
                        PickupRadiusMeters = pickupR,
                    });
                }
            }

            bool dashingW = !hidden && unit.IsAlive && unit.Dash != null
                && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is RyougiShikiW;
            if (dashingW)
            {
                if (e != null && pickupSlashLockRemaining <= 0f && (e.Clip != "dash_run" || e.ActionRemaining <= 0.04f))
                    PlayClip(e, unit, "dash_run", 0.00f, 0.24f, 1.25f, fade: 0.03f);
            }
            else if (wasDashingW && !hidden && unit.IsAlive && e != null && pickupSlashLockRemaining <= 0f && e.Clip == "dash_run")
            {
                PlayClip(e, unit, "dash_end", 0.24f, 0.36f, 1.25f, fade: 0.04f);
                moveCancelAfterDashEnd = true;
            }
            wasDashingW = dashingW;

            var rAb = RyougiShikiR.Of(unit);
            bool inRAirVault = !hidden && unit.IsAlive && rAb != null && rAb.Phase == RyougiShikiRPhase.AirVault;
            if (!inRAirVault && wasInRAirVault && !hidden && unit.IsAlive && !unit.IsStunned && e != null && string.IsNullOrEmpty(smoothExitClip))
            {
                PlayClip(e, unit, "dash_end", 0.38f, 0.34f, 1.00f, fade: 0.08f);
                smoothExitClip = "dash_end";
                smoothExitFade = 0.24f;
                moveCancelAfterDashEnd = true;
            }
            wasInRAirVault = inRAirVault;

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

            // Owner-only Q landing preview during cast windup (Quick Cast) and while aiming Q (Normal/Release Cast)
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
            }

            return false;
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
            float frameDt = (owner != null && owner.wasWorldPaused) ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
            float dt = frameDt * (e != null ? e.CurrentTimeScale : 1f);
            fxClock += dt;

            for (int i = 0; i < knivesToDraw.Count; i++)
            {
                var k = knivesToDraw[i];
                RyougiShikiVfxEngine.DrawGroundKnife(k.Pos, k.FacingRad, k.RemainingFrac, k.PickupRadiusMeters, fxClock + i * 0.7f, k.Highlighted);
            }

            for (int i = 0; i < fallingToDraw.Count; i++)
            {
                var f = fallingToDraw[i];
                RyougiShikiVfxEngine.DrawFallingKnife(f.TargetPos, f.Elapsed, f.Duration, f.PeakHeightMeters, f.Locked, f.PickupRadiusMeters);
            }

            for (int i = 0; i < qPreviewsToDraw.Count; i++)
            {
                var qp = qPreviewsToDraw[i];
                RyougiShikiVfxEngine.DrawQDropPreview(
                    qp.P0, qp.P1, qp.P2, qp.P3, qp.PointCount,
                    qp.WillSpawnKnife, qp.LandingPos, qp.LandingAngleRad, qp.PickupRadiusMeters,
                    qp.Progress, qp.InFlight, qp.Ricocheted, fxClock);
            }
        }

        public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || unit == null) return;
            var pos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : (e?.Transform != null ? e.Transform.position : Vector3.zero);

            switch (ev.SecondaryId)
            {
                case RyougiShikiCues.KnifeSpawn:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlant, pos, unit, volumeScale: 0.62f, pitchScale: 1.05f);
                    break;

                case RyougiShikiCues.KnifePickup:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBladeSlash, pos + Vector3.up * 0.9f, unit, volumeScale: 0.88f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 0.9f, unit, volumeScale: 0.68f, pitchScale: 1.06f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoicePickup, priority: 2, volume: 0.86f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    smoothExitClip = null;
                    pickupSlashLockRemaining = 0.35f;
                    PlayClip(e, unit, "atk_q02", 0.42f, 0.35f, 1.20f, fade: 0.03f);
                    break;

                case RyougiShikiCues.QThrow:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, pos + Vector3.up * 1.0f, unit, volumeScale: 0.80f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeWhistle, pos + Vector3.up * 1.0f, unit, volumeScale: 0.62f, pitchScale: 1.12f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceQ, priority: 2, volume: 0.84f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterBackhop = false;
                    moveCancelAfterDashEnd = false;
                    PlayClip(e, unit, "noble_mot", 12.50f, 0.34f, 0.45f, fade: 0.11f);
                    smoothExitClip = "noble_mot";
                    smoothExitFade = 0.32f;
                    break;

                case RyougiShikiCues.QRicochetWall:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxRicochetWall, pos + Vector3.up * 0.9f, unit, volumeScale: 0.88f, pitchScale: 1.08f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxRicochetRing, pos + Vector3.up * 0.9f, unit, volumeScale: 0.52f, pitchScale: 1.18f);
                    break;

                case RyougiShikiCues.QRicochetKnife:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxRicochetKnife, pos + Vector3.up * 0.9f, unit, volumeScale: 0.95f, pitchScale: 1.05f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, pos + Vector3.up * 0.9f, unit, volumeScale: 0.64f);
                    break;

                case RyougiShikiCues.QHit:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutMed, pos + Vector3.up * 1.0f, unit, volumeScale: 0.82f, pitchScale: 1.04f);
                    break;

                case RyougiShikiCues.EHit:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutHeavy, pos + Vector3.up * 1.0f, unit, volumeScale: 0.88f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 1.0f, unit, volumeScale: 0.56f, pitchScale: 1.10f);
                    break;

                case RyougiShikiCues.WDash:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDashWhoosh, pos + Vector3.up * 0.9f, unit, volumeScale: 0.82f, pitchScale: 1.12f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceW, priority: 2, volume: 0.86f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    smoothExitClip = null;
                    pickupSlashLockRemaining = 0f;
                    PlayClip(e, unit, "dash_run", 0.00f, 0.24f, 1.25f, fade: 0.03f);
                    break;

                case RyougiShikiCues.WRefresh:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxWRefresh, pos + Vector3.up * 1.1f, unit, volumeScale: own ? 0.62f : 0.36f, pitchScale: 1.08f, spatial: !own);
                    break;

                case RyougiShikiCues.EThrow:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBackhop, pos + Vector3.up * 0.9f, unit, volumeScale: 0.80f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, pos + Vector3.up * 1.0f, unit, volumeScale: 0.78f, pitchScale: 1.06f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceE, priority: 2, volume: 0.84f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    if (unit.Knockback != null)
                    {
                        PlayClip(e, unit, "atk_sp01", 0.80f, 0.46f, 1.24f, fade: 0.055f);
                        smoothExitClip = "atk_sp01";
                        smoothExitFade = 0.30f;
                        moveCancelAfterBackhop = true;
                    }
                    else
                    {
                        PlayClip(e, unit, "noble_mot", 12.52f, 0.28f, 0.45f, fade: 0.03f);
                        smoothExitClip = "noble_mot";
                        smoothExitFade = 0.30f;
                        moveCancelAfterBackhop = false;
                    }
                    break;

                case RyougiShikiCues.TToss:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxTossFlick, pos + Vector3.up * 1.3f, unit, volumeScale: 0.74f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticGlint, pos + Vector3.up * 1.4f, unit, volumeScale: 0.42f, pitchScale: 1.15f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceT, priority: 1, volume: 0.78f);

                    if (lastUnitSpeed <= 18f && unit.Dash == null && unit.Casting == null)
                    {
                        lastActionWasBasicAttack = false;
                        PlayClip(e, unit, "atk_q01", 0.68f, 0.20f, 0.40f, fade: 0.08f);
                        smoothExitClip = "atk_q01";
                        smoothExitFade = 0.38f;
                    }
                    break;

                case RyougiShikiCues.TLand:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlunge, pos, unit, volumeScale: 0.60f, pitchScale: 1.18f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifePlant, pos, unit, volumeScale: 0.76f);
                    break;

                case RyougiShikiCues.RThrust1:
                case RyougiShikiCues.RThrust2:
                case RyougiShikiCues.RThrust3:
                {
                    int idx = ev.SecondaryId - RyougiShikiCues.RThrust1;
                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    smoothExitClip = null;

                    if (idx == 0)
                    {
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBladeSlash, pos + Vector3.up * 1.0f, unit, volumeScale: 0.84f, pitchScale: 1.06f);
                        RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRThrust1, priority: 4, volumeScale: 0.92f, allowSamePriorityOverride: true);
                        ContinueOrPlayClip(e, unit, "atk_ex01", 0.20f, 0.30f, 0.82f, fade: 0.03f);
                    }
                    else if (idx == 1)
                    {
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutHeavy, pos + Vector3.up * 1.0f, unit, volumeScale: 0.86f, pitchScale: 1.04f);
                        RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRThrust2, priority: 4, volumeScale: 0.92f, allowSamePriorityOverride: true);
                        PlayClip(e, unit, "atk_q02", 0.78f, 0.30f, 1.00f, fade: 0.05f);
                    }
                    else
                    {
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxCutRip, pos + Vector3.up * 1.0f, unit, volumeScale: 0.92f);
                        RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxDeathLineCut, pos + Vector3.up * 1.0f, unit, volumeScale: 0.68f);
                        RyougiShikiAudio.PlayVoice(e, voice, RyougiShikiAudio.VoiceRThrust3, priority: 4, volumeScale: 0.94f, allowSamePriorityOverride: true);
                        PlayClip(e, unit, "atk_b02", 0.48f, 0.34f, 1.05f, fade: 0.05f);
                    }
                    break;
                }

                case RyougiShikiCues.RLaunch:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxLaunchSonic, pos + Vector3.up * 1.1f, unit, volumeScale: 0.92f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxLaunchBurst, pos + Vector3.up * 1.1f, unit, volumeScale: 0.78f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceRLaunch, priority: 5, volume: 0.94f, allowSamePriorityOverride: true);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    PlayClip(e, unit, "atk_q01", 0.55f, 0.26f, 0.95f, fade: 0.05f);
                    smoothExitClip = "atk_q01";
                    smoothExitFade = 0.26f;
                    break;

                case RyougiShikiCues.RVault:
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxBackhop, pos + Vector3.up * 1.2f, unit, volumeScale: 0.80f, pitchScale: 0.94f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxVaultGust, pos + Vector3.up * 1.2f, unit, volumeScale: 0.48f, pitchScale: 1.15f);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    smoothExitClip = null;
                    PlayClip(e, unit, "atk_b01", 0.36f, 0.34f, 0.72f, fade: 0.06f);
                    break;

                case RyougiShikiCues.RKnifeThrow:
                {
                    float h = (RyougiShikiR.Of(unit)?.CasterHeight ?? 0f) * WorldScale.MetersPerUnit;
                    Vector3 airPos = pos + Vector3.up * h;
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxKnifeThrow, airPos + Vector3.up * 0.9f, unit, volumeScale: 0.88f, pitchScale: 0.96f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticEyes, airPos + Vector3.up * 0.9f, unit, volumeScale: 0.56f, pitchScale: 1.14f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceRThrow, priority: 5, volume: 0.94f, allowSamePriorityOverride: true);

                    lastActionWasBasicAttack = false;
                    moveCancelAfterDashEnd = false;
                    smoothExitClip = null;
                    PlayClip(e, unit, "noble_mot", 12.46f, 0.42f, 0.50f, fade: 0.08f);
                    break;
                }

                case RyougiShikiCues.RKnifeHit:
                {
                    float hitH = (RyougiShikiR.Of(unit)?.LaunchHeight ?? 220f) * WorldScale.MetersPerUnit;
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxFinisherSever, pos + Vector3.up * hitH, unit, volumeScale: 0.96f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxFinisherCleave, pos + Vector3.up * hitH, unit, volumeScale: 0.74f, pitchScale: 1.08f);
                    RyougiShikiAudio.PlayPositional(owner, RyougiShikiAudio.SfxMysticShatter, pos + Vector3.up * hitH, unit, volumeScale: 0.62f);
                    PlayCycleVoice(e, RyougiShikiAudio.VoiceRFinisher, priority: 6, volume: 0.96f, allowSamePriorityOverride: true);
                    break;
                }
            }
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
