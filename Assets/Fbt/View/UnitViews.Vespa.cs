using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class VespaLoadoutView : IUnitLoadoutView
        {
            public long SeenPokeStartTick = -1;
            public long SeenPokeHitTick = -1;
            public long SeenWSlashTick = -1;
            public long SeenBurstTick = -1;
            public long SeenFMoveBurstTick = -1;
            public long SeenFPassTick = -1;
            public long SeenFFinisherTick = -1;
            public long SeenComboThrowTick = -1;
            public long SeenComboCatchTick = -1;
            public long SeenComboSlashTick = -1;
            public long SeenComboRendCutTick = -1;
            public long SeenComboRendTick = -1;
            public long SeenGuardBlockTick = -1;
            public long SeenHwandoDHitTick = -1;
            public long SeenHwandoDReflectTick = -1;
            public VespaComboStage SeenComboStage = VespaComboStage.None;
            public readonly VespaGuardPoseState GuardPose = new VespaGuardPoseState();
            public readonly VespaHwandoPoseState HwandoPose = new VespaHwandoPoseState();
            public VfxPlayer.BladeRibbon HwandoBladeRibbon;
            public Transform HwandoBladeBase, HwandoBladeTip;
            public VfxPlayer.Effect GuardHexShieldFx;
            public AudioSource ComboGlobalAudio;
            public GameObject ComboGlintObj;
            public VespaComboPoseRig ComboPoseRig;
            public float ComboAfterimageAccum;
            public int ComboCamSide;
            public int SeenExecuteSeq;
            public VespaHarpoonState SeenHarpoonState = VespaHarpoonState.InHand;
            public readonly VespaHarpoonPoseState HarpoonPose = new VespaHarpoonPoseState();
            public Renderer HarpoonRenderer;
            public bool HarpoonRendererSearched;
            public GameObject HarpoonWorldInstance;
            public readonly List<Material> HarpoonMaterials = new List<Material>();
            public VfxPlayer.Effect CastRiftFx;
            public VfxPlayer.Effect ShieldFx;
            public VfxPlayer.Effect R1ShieldFx;
            public VfxPlayer.Effect DashTrailFx;
            public VfxPlayer.Effect HarpoonOutlineFx;
            public VfxPlayer.Effect HarpoonTrailFx;
            public VfxPlayer.Effect HarpoonLightningFx;
            public TrailRenderer FSpeedLine;
            public Material FSpeedLineMaterial;
            public Vector3 LastSpeedLinePos;
            public bool HasLastSpeedLinePos;
            public float AfterimageAccum;
            public Vector3 AfterimageLastPos;
            public bool AfterimageHasPos;
            public Vector3 HarpoonTrailOrigin;
            public Vector3 LastImpaledPos;
            public Vector3 LastImpaledGroundPos;
            public bool HasLastImpaledPos;
            public int LastImpaledTargetId = -1, LastSlashSoundIdx = -1;
            public int SeenHarpoonProjId = -1, SeenHarpoonProjSenderId = -1;
            public Transform KatanaBone, HarpoonBone, HandRBone, ScabbardBone, HeadBone, EyeLBone, EyeRBone;
            public bool WeaponBonesSearched;
            public MangRingRig MangRig;
            public ShinAuraRig ShinRig;
            public EyeLaserRig EyeLasers;
            public VespaShinPhase SeenEyeLaserShinPhase = VespaShinPhase.Charging;
            public VespaVoiceState Voice;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                var w = VespaW.Of(unit);
                SeenPokeStartTick = w?.LastPokeStartTick ?? -1;
                SeenPokeHitTick = w?.LastPokeHitTick ?? -1;
                SeenWSlashTick = w?.LastSlashTick ?? -1;
                var d = VespaD.Of(unit);
                SeenBurstTick = d?.LastBurstTick ?? -1;
                SeenEyeLaserShinPhase = d?.ShinPhase ?? VespaShinPhase.Charging;
                MarkVespaVoiceSeen(this, unit);
                var f = VespaF.Of(unit);
                SeenFMoveBurstTick = f?.LastMoveBurstTick ?? -1;
                SeenFPassTick = f?.LastPassTick ?? -1;
                SeenFFinisherTick = f?.LastFinisherTick ?? -1;
                var vc = VespaCombo.Of(unit);
                SeenComboThrowTick = vc?.LastThrowTick ?? -1;
                SeenComboCatchTick = vc?.LastCatchTick ?? -1;
                SeenComboSlashTick = vc?.LastSlashTick ?? -1;
                SeenComboRendCutTick = vc?.LastRendSpaceCutTick ?? -1;
                SeenComboRendTick = vc?.LastRendSpaceTick ?? -1;
                SeenGuardBlockTick = VespaGuard.Of(unit)?.LastBlockTick ?? -1;
                var hd = VespaHwandoD.Of(unit);
                SeenHwandoDHitTick = hd?.LastHitTick ?? -1;
                SeenHwandoDReflectTick = hd?.LastReflectTick ?? -1;
                SeenComboStage = vc?.Stage ?? VespaComboStage.None;
                GuardPose.Reset();
                HwandoPose.Reset();
                ComboAfterimageAccum = 0f;
                ComboCamSide = 0;
                SeenExecuteSeq = unit.ExecuteSeq;
                SeenHarpoonState = VespaT.Of(unit)?.State ?? VespaHarpoonState.InHand;
                HarpoonPose.Reset(hideRig: true);
                HasLastImpaledPos = false; LastImpaledTargetId = -1;
                SeenHarpoonProjId = -1; SeenHarpoonProjSenderId = -1;
                HasLastSpeedLinePos = false;
                AfterimageAccum = 0f;
                AfterimageHasPos = false;
                if (resetActive) StopActiveFx(destroy: true);
            }

            public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
            {
                string desired = IsVespaInCombat(world, unit) ? "lancer2_idle" : "lancer2_idle_true";
                return anim == null || anim[desired] != null ? desired : "stand";
            }

            public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
            {
                float moveSpeed = unit != null ? unit.CurrentMoveSpeed : 320f;
                if (moveSpeed >= 500f)
                {
                    speedMult = 1.5f;
                    return "lancer2_walk1";
                }
                speedMult = Mathf.Clamp(moveSpeed / 320f, 0.75f, 1.5f);
                return "lancer2_walk";
            }

            public bool SnapsTurn(Unit unit) =>
                (unit.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[dash.AbilityIndex] is VespaQ or VespaQRecast or VespaW or VespaEStinger or VespaTDash or VespaF)
                || unit.Casting is VespaE or VespaEStinger or VespaT or VespaCombo
                || VespaGuard.Of(unit)?.StanceActive == true
                || VespaCombo.Of(unit)?.Active == true
                || VespaW.Of(unit)?.PendingStrikeTargetId >= 0
                || VespaW.Of(unit)?.FlurryActive == true;

            public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden) =>
                PlayVespaCastStartVoice(e, unit, abilityIndex);

            public void OnCastExecute(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden) =>
                PlayVespaExecuteVoice(e, unit, abilityIndex);

            public void OnBlink(UnitViews owner, Entry e, Unit unit, System.Numerics.Vector2 fromSim, bool fromVisible, bool hidden) =>
                owner.ShowVespaBlink(e, unit, fromSim, fromVisible, hidden);

            public void OnDashHit(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count || !(unit.Abilities[ev.AbilityIndex] is VespaEStinger))
                    return;
                if ((uint)ev.SecondaryId >= (uint)owner.entries.Count) return;
                var victim = owner.entries[ev.SecondaryId];
                if (victim.HiddenByFog || victim.Transform == null || !victim.Transform.gameObject.activeSelf) return;
                var casterRot = e.Transform != null ? e.Transform.rotation : WorldScale.ToRotation(unit.Facing, Quaternion.identity);
                owner.SpawnVespaMdx(unit, AbilityVisual.VespaThrustImpactMdx, HitPos(victim, 0.95f), casterRot, 0.68f, 1.15f, 0.85f);
                if (own) FollowCamera.Shake(7.5f, 0.24f);
            }

            public void StopActiveFx(bool destroy)
            {
                ReleaseFx(ref CastRiftFx, destroy);
                ReleaseFx(ref ShieldFx, destroy);
                ReleaseFx(ref R1ShieldFx, destroy);
                ReleaseFx(ref GuardHexShieldFx, destroy);
                ReleaseFx(ref DashTrailFx, destroy);
                ReleaseFx(ref HarpoonOutlineFx, destroy);
                ReleaseFx(ref HarpoonTrailFx, destroy);
                ReleaseFx(ref HarpoonLightningFx, destroy);
                if (FSpeedLine != null)
                {
                    FSpeedLine.emitting = false;
                    if (destroy) FSpeedLine.Clear();
                }
                if (HwandoBladeRibbon != null)
                {
                    HwandoBladeRibbon.Emitting = false;
                    if (destroy) HwandoBladeRibbon.Clear();
                }
                if (destroy) { EyeLasers?.Stop(); HideMangRig(this); HideShinRig(this); StopVespaVoice(this); HideComboGlint(this); HideVespaHarpoonHandRig(HarpoonPose); }
                else { EyeLasers?.SetVisible(false); }
            }

            static void ReleaseFx(ref VfxPlayer.Effect fx, bool destroy)
            {
                if (fx == null) return;
                if (destroy) fx.Destroy();
                else if (fx.IsAlive) fx.Stop();
                fx = null;
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                StopActiveFx(destroy: true);
                if (FSpeedLine != null)
                {
                    Destroy(FSpeedLine.gameObject);
                    FSpeedLine = null;
                }
                if (FSpeedLineMaterial != null)
                {
                    Destroy(FSpeedLineMaterial);
                    FSpeedLineMaterial = null;
                }
                HasLastSpeedLinePos = false;
                AfterimageAccum = 0f;
                AfterimageHasPos = false;
                if (HarpoonWorldInstance != null)
                {
                    Destroy(HarpoonWorldInstance);
                    HarpoonWorldInstance = null;
                }
                for (int i = 0; i < HarpoonMaterials.Count; i++)
                {
                    if (HarpoonMaterials[i] != null) Destroy(HarpoonMaterials[i]);
                }
                HarpoonMaterials.Clear();
                HarpoonRenderer = null;
                HarpoonRendererSearched = false;
                HasLastImpaledPos = false; LastImpaledTargetId = -1;
                SeenHarpoonProjId = -1; SeenHarpoonProjSenderId = -1;
                CleanupMangRig(this); CleanupShinRig(this); CleanupVespaVoice(this); CleanupVespaCombo(this); CleanupVespaHarpoonPose(this);
                EyeLasers?.Destroy(); EyeLasers = null;
                if (HwandoBladeRibbon != null) { HwandoBladeRibbon.Destroy(); HwandoBladeRibbon = null; }
                if (HwandoBladeBase != null) { Destroy(HwandoBladeBase.gameObject); HwandoBladeBase = null; }
                if (HwandoBladeTip != null) { Destroy(HwandoBladeTip.gameObject); HwandoBladeTip = null; }
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) =>
                owner.UpdateVespaEyeLasers(e, entryIndex, e.CurrentUnit, this);
        }

        static EyeLaserAnchor MakeVespaEyeAnchor(VespaLoadoutView vv) =>
            EyeLaserAnchor.FromEyeBones(vv.HeadBone, vv.EyeLBone, vv.EyeRBone, forwardOffset: 0.066f, upOffset: 0.005f);

        void UpdateVespaEyeLasers(Entry e, int entryIndex, Unit unit, VespaLoadoutView vv)
        {
            if (vv.EyeLasers == null || !vv.EyeLasers.IsActive) return;

            bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                && e.Transform != null && e.Transform.gameObject.activeSelf;
            if (aliveVisible) ResolveVespaWeaponBones(e, vv);

            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            var eyeAnchor = MakeVespaEyeAnchor(vv);
            StepHeroEyeLasers(vv.EyeLasers, e, entryIndex, unit, aliveVisible, in eyeAnchor, cam, camRot);
        }

        static VespaLoadoutView EnsureVespa(Entry e)
        {
            if (e.LoadoutView is VespaLoadoutView vv) return vv;
            vv = new VespaLoadoutView();
            e.LoadoutView = vv;
            return vv;
        }

        static bool NewVespaEvent(long tick, bool usePredicted, ref long seen, int shiftWindowTicks = 6) =>
            ConsumePredictedTick(tick, usePredicted, ref seen, shiftWindowTicks);

        internal const float VespaCombatIdleDuration = 4f;

        /// <summary>
        /// Mirrors fate addon <c>modifier_cu_idle_animation</c>: switches Vespa's idle activity modifier between
        /// <c>not_in_fight</c> (<c>lancer2_idle_true</c>) and <c>in_fight</c> (<c>lancer2_idle</c>) for 4 seconds
        /// after taking damage, attacking, casting/dashing, parrying, or while the harpoon is thrown/impaled.
        /// </summary>
        internal static bool IsVespaInCombat(Simulation world, Unit unit)
        {
            if (world == null || unit == null) return false;
            if (unit.Casting != null || unit.Dash != null) return true;
            var t = VespaT.Of(unit);
            if (t != null && t.State != VespaHarpoonState.InHand) return true;
            var f = VespaF.Of(unit);
            if (f != null && (f.BuffActive || f.FlurryActive)) return true;
            var vc = VespaCombo.Of(unit);
            if (vc != null && vc.Active) return true;
            var vg = VespaGuard.Of(unit);
            if (vg != null && vg.StanceActive) return true;
            var vhd = VespaHwandoD.Of(unit);
            if (vhd != null && vhd.SpinActive) return true;

            long lastCombatTick = System.Math.Max(
                System.Math.Max(unit.LastDamagedTick, unit.LastAttackTick),
                System.Math.Max(
                    System.Math.Max(unit.LastCastTick, unit.LastExecuteTick),
                    System.Math.Max(unit.LastDashEndTick, unit.LastParriedTick)));
            var w = VespaW.Of(unit);
            if (w != null && w.FlurryActive) return true;
            if (w != null && w.LastPokeHitTick > lastCombatTick) lastCombatTick = w.LastPokeHitTick;
            if (w != null && w.LastSlashTick > lastCombatTick) lastCombatTick = w.LastSlashTick;
            var d = VespaD.Of(unit);
            if (d != null && d.LastBurstTick > lastCombatTick) lastCombatTick = d.LastBurstTick;

            if (lastCombatTick < 0) return false;
            long windowTicks = Mathf.RoundToInt(VespaCombatIdleDuration / Simulation.TickDt);
            long elapsed = world.Tick - lastCombatTick;
            return elapsed >= 0 && elapsed < windowTicks;
        }

        static void StartDashClip(Entry e, Unit unit, AbilityVisual visual)
        {
            float speed = visual.DashRate * unit.TimeScale * unit.DashSpeedMultiplier * unit.Dash.Clock.Scale;
            if (visual.DashContinuesClip && e.Animation != null && e.Clip == visual.DashClip
                && e.Animation[visual.DashClip] is AnimationState state && e.Animation.IsPlaying(visual.DashClip))
            {
                e.PlayOutRate = -1f;
                if (visual.DashMinStartTime >= 0f && state.time < visual.DashMinStartTime)
                {
                    state.time = visual.DashMinStartTime;
                    e.Bodygroups?.ApplyAt(state.clip, state.time);
                }
                state.speed = speed;
                e.ActionBaseRate = visual.DashRate;
                e.ActionRemaining = float.PositiveInfinity;
                return;
            }
            if (PlayFromStart(e, visual.DashClip, speed, unit.TimeScale))
            {
                if (visual.DashMinStartTime > 0f && e.Animation != null && e.Animation[visual.DashClip] is AnimationState st)
                {
                    st.time = visual.DashMinStartTime;
                    e.Bodygroups?.ApplyAt(st.clip, st.time);
                }
                e.ActionBaseRate = visual.DashRate;
                e.ActionRemaining = float.PositiveInfinity;
            }
        }

        void ShowVespaExecute(Entry e, VespaLoadoutView vv, Simulation drawnWorld, Unit unit, bool hidden)
        {
            if (unit.ExecuteSeq < vv.SeenExecuteSeq) vv.SeenExecuteSeq = unit.ExecuteSeq;
            if (unit.ExecuteSeq <= vv.SeenExecuteSeq) return;
            vv.SeenExecuteSeq = unit.ExecuteSeq;
            if (unit.LastExecuteAbility < 0 || unit.LastExecuteAbility >= unit.Abilities.Count) return;

            var ab = unit.Abilities[unit.LastExecuteAbility];
            if (hidden || !unit.IsAlive || e.Transform == null) return;
            var ground = e.Transform.position;
            var rot = e.Transform.rotation;
            var fwd = rot * Vector3.forward;

            if (ab is VespaE eAb)
            {
                // Always aim E VFX along the actual simulation strike direction (unit.Facing), never stale smoothed transform rotation.
                var strikeDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (strikeDir.sqrMagnitude > 1e-6f) strikeDir.Normalize();
                else strikeDir = fwd;
                var strikeRot = Quaternion.LookRotation(strikeDir, Vector3.up);
                e.Transform.rotation = strikeRot;

                // Spawn the cleave at the post-step landing point (wall-clamped) rather than the pre-step origin.
                var startSim = WorldScale.ToSim(ground);
                var endSim = unit.Knockback != null
                    ? unit.Knockback.End
                    : startSim + new System.Numerics.Vector2(strikeDir.x, strikeDir.z) * eAb.ForwardStep;
                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded
                    && !drawnWorld.Nav.TraceSegment(startSim, endSim, out var safeEnd))
                    endSim = safeEnd;
                var slashGround = WorldScale.ToWorld(endSim);

                if (VespaTalents.HasHwando(unit))
                {
                    vv.HwandoPose.TriggerSlash();
                    var circ = VfxPlayer.Play(AbilityVisual.VespaCircularSlashMdx, slashGround, strikeRot);
                    if (circ != null)
                    {
                        circ.Scale = 2.65f;
                        circ.BindClock(unit.Id);
                    }
                    SpawnVespaLinearSlash(unit, slashGround + strikeDir * 1.85f + Vector3.up * 0.95f, strikeRot, 8, 2.35f);
                    PlaySound(e, PickVespaSlashSound(vv));
                }
                else
                {
                    // Wide yellow lightning circular slash matching 360u / 220-deg cleave + horizontal linear accent.
                    var circ = VfxPlayer.Play(AbilityVisual.VespaCircularSlashMdx, slashGround, strikeRot);
                    if (circ != null)
                    {
                        circ.Scale = 1.85f;
                        circ.BindClock(unit.Id);
                    }
                    SpawnVespaLinearSlash(unit, slashGround + strikeDir * 1.45f + Vector3.up * 1.05f, strikeRot, 8, 1.75f);
                    PlaySound(e, PickVespaSlashSound(vv));
                }
            }
            else if (ab is VespaQ || ab is VespaQRecast)
            {
                ResolveVespaDashLine(drawnWorld, unit, ground, fwd, 8.0f, VespaHarpoonHeight,
                    out var startPos, out var endPos, out var slopeRot, out float dashLen);
                float ratio = Mathf.Clamp(dashLen / 6.0f, 0.20f, 1.45f);
                var slopeFwd = slopeRot * Vector3.forward;
                var slopeUp = slopeRot * Vector3.up;
                // Both dash layers share the exact wall-clamped 3D terrain line & height (white dash mesh sits +27.3 WC3u = +0.18m high and pivots at -445 WC3u).
                SpawnVespaMdx(unit, AbilityVisual.VespaLightningDashMdx, startPos, slopeRot, 0.88f * ratio, 1.0f, 0.72f);
                SpawnVespaMdx(unit, AbilityVisual.VespaWhiteDashSlashMdx,
                    startPos + slopeFwd * (2.90f * ratio) - slopeUp * (0.18f * ratio),
                    slopeRot, 0.88f * ratio, 0.85f, 0.55f);
                // Opposite diagonal slash on Q1 (seq 10) vs Q2 (seq 14) forming an X-cut.
                SpawnVespaLinearSlash(unit, startPos + slopeFwd * Mathf.Min(1.4f, dashLen * 0.45f), slopeRot,
                    ab is VespaQ ? 10 : 14, ab is VespaQ ? 1.50f : 1.60f);
            }
            else if (ab is VespaW)
            {
                ResolveVespaDashLine(drawnWorld, unit, ground, fwd, 3.75f, 0.90f,
                    out var startPos, out _, out var slopeRot, out float dashLen);
                var slopeFwd = slopeRot * Vector3.forward;
                // Crisp small wind-ring + speed-streak dash effect aligned to the actual terrain slope.
                SpawnVespaMdx(unit, AbilityVisual.VespaWDashMdx, startPos + slopeFwd * Mathf.Min(0.45f, dashLen * 0.25f),
                    slopeRot, 0.42f, 1.35f, 0.62f);
            }
            else if (ab is VespaHwandoD hd)
            {
                vv.HwandoPose.TriggerDSpin(hd.SpinDuration);
                SpawnVespaMdx(unit, AbilityVisual.VespaHwandoDSpinMdx, ground, rot, 1.12f, 1.65f, 1.05f);
                PlaySound(e, PickVespaSlashSound(vv));
                PlaySound(e, "Vespa/vespa_w_dash", 0.78f);
            }
            else if (ab is VespaEStinger || ab is VespaTDash)
            {
                ResolveVespaDashLine(drawnWorld, unit, ground, fwd, ab is VespaTDash ? 10.0f : 6.0f, VespaHarpoonHeight,
                    out var startPos, out var endPos, out var slopeRot, out float dashLen);
                var slopeFwd = slopeRot * Vector3.forward;
                // All beam layers share the exact same 3D start->end centerline above the terrain.
                if (dashLen >= 2.2f)
                    SpawnVespaPierceLine(unit, startPos, endPos, slopeRot, 1.4f);
                SpawnVespaDashSlash(unit, startPos, endPos, slopeRot, 1.2f);
                SpawnVespaCrossSlash(unit, startPos + slopeFwd * Mathf.Min(1.8f, dashLen * 0.45f), slopeRot, 10, 14, 1.80f);
            }
        }

        bool ShowVespa(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool usePredicted, bool ownShake, bool hidden, Unit viewer, float unitSpeed)
        {
            if (unit.Loadout != Loadouts.Vespa && VespaD.Of(unit) == null) return false;
            var vv = EnsureVespa(e);

            ShowVespaExecute(e, vv, drawnWorld, unit, hidden);
            StepVespaPassiveVoice(e, vv, unit, hidden);
            var vd = VespaD.Of(unit);
            if (!unit.IsAlive)
            {
                vv.SeenEyeLaserShinPhase = vd?.ShinPhase ?? VespaShinPhase.Charging;
            }
            else if (vd != null)
            {
                var prevPhase = vv.SeenEyeLaserShinPhase;
                var curPhase = vd.ShinPhase;
                vv.SeenEyeLaserShinPhase = curPhase;
                if (curPhase == VespaShinPhase.DualMang && prevPhase != VespaShinPhase.DualMang && !hidden)
                {
                    ResolveVespaWeaponBones(e, vv);
                    var eyeAnchor = MakeVespaEyeAnchor(vv);
                    TriggerHeroEyeLasers(ref vv.EyeLasers, EyeLaserStyle.Gold, e, unit, in eyeAnchor);
                }
            }

            // 1. Cast windup golden reality rift (T, E2, & Combo prep) + 360-deg golden shield (E2 cast).
            bool casterVisible = !hidden && unit.IsAlive && e.Transform != null && e.Transform.gameObject.activeSelf;
            var casterGround = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var casterRot = e.Transform != null ? e.Transform.rotation : Quaternion.identity;

            var combo = VespaCombo.Of(unit);
            bool castRiftActive = casterVisible && (unit.Casting is VespaT or VespaEStinger or VespaCombo
                || combo?.Stage == VespaComboStage.FinisherWindup);
            SyncLoopEffect(ref vv.CastRiftFx, castRiftActive, AbilityVisual.VespaCastRiftEffect, unit.Id,
                casterGround, casterRot, destroyOnEnd: hidden);
            if (vv.CastRiftFx != null && vv.CastRiftFx.IsAlive)
            {
                vv.CastRiftFx.SetControlPoint(1, casterGround, casterRot);
                vv.CastRiftFx.SetControlPoint(2, casterGround, casterRot);
            }

            bool e2Dashing = unit.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is VespaEStinger;
            bool tDashing = unit.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is VespaTDash;

            // E2 only (no shield sphere on W). immunity_sphere_buff_red.vpcf already offsets +100u (+1.0m) up from CP0;
            // destroyOnEnd: true prevents its m_bEndCap Linken's-break orb (immunity_sphere_red) from detonating behind Vespa when she dashes.
            bool shieldActive = casterVisible && unit.Casting is VespaEStinger;
            SyncLoopEffect(ref vv.ShieldFx, shieldActive, AbilityVisual.VespaShieldEffect, unit.Id,
                casterGround, casterRot, destroyOnEnd: true);

            ShowVespaHwandoVisuals(e, vv, unit, usePredicted, ownShake, hidden, casterVisible, casterGround, casterRot);

            // E2 Stinger & Gungnir D-dash blazing golden spear trail during the piercing dash.
            bool dashTrailActive = casterVisible && (e2Dashing || tDashing);
            var dashTrailPos = casterGround + Vector3.up * VespaHarpoonHeight;
            bool spawnedDashTrail = SyncLoopEffect(ref vv.DashTrailFx, dashTrailActive, AbilityVisual.VespaSpearTrailEffect, unit.Id,
                dashTrailPos, casterRot, destroyOnEnd: hidden);
            if (vv.DashTrailFx != null && vv.DashTrailFx.IsAlive)
            {
                if (spawnedDashTrail)
                    vv.DashTrailFx.SetControlPoint(0, dashTrailPos, casterRot);
                vv.DashTrailFx.SetControlPoint(1, dashTrailPos + casterRot * Vector3.forward * 6f, casterRot);
                vv.DashTrailFx.SetControlPoint(3, dashTrailPos, casterRot);
                vv.DashTrailFx.ClockMultiplier = unit.Dash?.Clock.Scale ?? 1f;
            }

            // 2. W delayed spear poke aimed straight from Vespa toward the struck enemy (no slashes on W).
            if (VespaW.Of(unit) is VespaW w)
            {
                if (NewVespaEvent(w.LastPokeStartTick, usePredicted, ref vv.SeenPokeStartTick)
                    && !hidden && unit.IsAlive && !unit.IsStunned)
                {
                    Vector3 pokeDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    Vector3 pokeOrigin = casterGround + Vector3.up * VespaHarpoonHeight;
                    Vector3 pokeTip = default;
                    bool hasTargetTip = false;
                    if (w.PendingStrikeTargetId >= 0 && w.PendingStrikeTargetId < entries.Count)
                    {
                        var targetEntry = entries[w.PendingStrikeTargetId];
                        if (!targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf)
                        {
                            var toTarget = targetEntry.Transform.position - casterGround;
                            toTarget.y = 0f;
                            if (toTarget.sqrMagnitude > 1e-4f)
                            {
                                pokeDir = toTarget.normalized;
                                pokeTip = HitPos(targetEntry, VespaHarpoonHeight);
                                hasTargetTip = true;
                            }
                        }
                    }
                    if (pokeDir.sqrMagnitude > 1e-6f)
                        pokeDir.Normalize();
                    else
                        pokeDir = casterRot * Vector3.forward;

                    if (unit.Casting == null && unit.Dash == null)
                    {
                        if (e.Transform != null) e.Transform.rotation = Quaternion.LookRotation(pokeDir);
                        if (PlayFromStart(e, "lancer2_jump_pierce", 3.0f * unit.TimeScale, unit.TimeScale))
                        {
                            e.ActionBaseRate = 3.0f;
                            e.ActionRemaining = 0.21f;
                            e.PlayOutRate = -1f;
                        }
                    }
                    if (hasTargetTip)
                    {
                        var delta = pokeTip - pokeOrigin;
                        var pokeRot = delta.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(delta.normalized, Vector3.up) : Quaternion.LookRotation(pokeDir);
                        SpawnVespaPierceLine(unit, pokeOrigin, pokeTip, pokeRot, 1.0f);
                    }
                    else
                    {
                        SpawnVespaPierce(unit, casterGround, pokeDir, 2.6f, 1.0f);
                    }
                }
                if (NewVespaEvent(w.LastPokeHitTick, usePredicted, ref vv.SeenPokeHitTick)
                    && w.LastPokeHitTargetId >= 0 && w.LastPokeHitTargetId < entries.Count)
                {
                    var victim = entries[w.LastPokeHitTargetId];
                    if (!victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                    {
                        PlaySound(victim, "Vespa/vespa_pierce_1_1"); PlaySound(victim, "Vespa/vespa_w_strike");
                        var hitDir = victim.Transform.position - casterGround;
                        hitDir.y = 0f;
                        SpawnVespaBlood(unit, HitPos(victim, 0.95f),
                            hitDir.sqrMagnitude > 1e-4f ? hitDir : casterRot * Vector3.forward, 1.2f);
                    }
                }
            }

            // 3. D Tremor Burst (yellow recolored WC3 impact + ground cracks + cross slash).
            if (VespaD.Of(unit) is VespaD d)
            {
                if (NewVespaEvent(d.LastBurstTick, usePredicted, ref vv.SeenBurstTick)
                    && d.LastBurstTargetId >= 0 && d.LastBurstTargetId < entries.Count)
                {
                    var victim = entries[d.LastBurstTargetId];
                    if (!victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                    {
                        PlaySound(victim, "Vespa/vespa_jump_crash");
                        var vGround = victim.Transform.position;
                        var vHit = HitPos(victim, 0.95f);
                        AddCallout(d.LastBurstTargetId, vGround + Vector3.up * (victim.HeadHeight * 0.82f),
                            CombatCalloutKind.TremorBurst);
                        SpawnVespaMdx(unit, AbilityVisual.VespaTremorBurstMdx, vHit, casterRot, 0.95f, 1.15f, 0.95f);
                        SpawnTimed(AbilityVisual.VespaCracksEffect, unit, -1, null, 2.2f, vGround, Quaternion.identity);
                        SpawnVespaCrossSlash(unit, vHit, casterRot, 8, 12, 1.50f);
                    }
                }
            }

            // 4. F Lightning Fast: movement-start burst, flurry speed ribbon + LVL 3 orbital slash passes,
            //    and 5-hit golden lightning strike finisher (running phase uses Ikki-style afterimage clones, no body aura/trail).
            if (VespaF.Of(unit) is VespaF f)
            {
                bool fFlurryDashVis = casterVisible && ((unit.Dash != null
                    && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[unit.Dash.AbilityIndex] is VespaF or VespaTDash)
                    || (combo != null && (combo.Stage == VespaComboStage.Pursuit
                        || combo.Stage == VespaComboStage.SlashDash
                        || combo.Stage == VespaComboStage.FinisherDash)));
                SyncVespaSpeedLine(vv, e, fFlurryDashVis, HitPos(e, 0.85f));

                if (NewVespaEvent(f.LastMoveBurstTick, usePredicted, ref vv.SeenFMoveBurstTick) && casterVisible)
                {
                    var burstDir = new Vector3(f.MoveBurstDir.X, 0f, f.MoveBurstDir.Y);
                    var burstRot = burstDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(burstDir.normalized, Vector3.up) : casterRot;
                    SpawnVespaMdx(unit, AbilityVisual.VespaFStartDashMdx, casterGround, burstRot, 0.95f, 1.0f, 0.72f);
                    PlayVespaVoicePool(e, vv, VespaVoiceW, priority: 0);
                }

                if (NewVespaEvent(f.LastPassTick, usePredicted, ref vv.SeenFPassTick))
                {
                    if (unit.Dash != null && AbilityVisual.For(f) is AbilityVisual fVis && fVis.DashClip != null)
                        StartDashClip(e, unit, fVis);
                    if (casterVisible)
                    {
                        var passDir = new Vector3(f.LastPassDir.X, 0f, f.LastPassDir.Y);
                        if (passDir.sqrMagnitude > 1e-6f) passDir.Normalize();
                        else passDir = casterRot * Vector3.forward;
                        var passRot = Quaternion.LookRotation(passDir, Vector3.up);
                        e.Transform.rotation = passRot;

                        var passStartGround = WorldScale.ToWorld(f.LastPassStart);
                        ResolveVespaDashLine(drawnWorld, unit, passStartGround, passDir,
                            f.DashDistance * WorldScale.MetersPerUnit, 0.35f,
                            out var startPos, out var endPos, out var slopeRot, out float dashLen);
                        var midPos = (startPos + endPos) * 0.5f;
                        float slashScale = Mathf.Clamp(dashLen / 2.60f, 0.65f, 3.10f);
                        SpawnVespaMdx(unit, AbilityVisual.VespaFSlashMdx, midPos, slopeRot, slashScale, 1.35f, 1.05f);
                        SpawnVespaLinearSlash(unit, midPos + Vector3.up * 0.55f, slopeRot,
                            (f.PassIndex % 2 == 1) ? 10 : 14, 1.55f);
                        PlaySound(e, PickVespaSlashSound(vv));
                        if (f.PassIndex == 1) PlayVespaVoicePool(e, vv, VespaVoiceFFlurry, priority: 1);
                    }
                    if (ownShake) FollowCamera.Shake(5.0f, 0.16f);
                }

                if (NewVespaEvent(f.LastFinisherTick, usePredicted, ref vv.SeenFFinisherTick))
                {
                    Vector3 strikeGround = WorldScale.ToWorld(f.LastFinisherPos);
                    bool strikeVis = false;
                    Entry victimEntry = null;
                    if (f.LastFinisherTargetId >= 0 && f.LastFinisherTargetId < entries.Count)
                    {
                        var cand = entries[f.LastFinisherTargetId];
                        if (!cand.HiddenByFog && cand.Transform != null && cand.Transform.gameObject.activeSelf)
                        {
                            victimEntry = cand;
                            strikeGround = cand.Transform.position;
                            strikeVis = true;
                        }
                    }
                    else
                    {
                        strikeVis = viewer == null || unit.Team == viewer.Team || IsPointVisible(f.LastFinisherPos);
                    }
                    if (strikeVis)
                    {
                        SpawnVespaMdx(unit, AbilityVisual.VespaFStrikeMdx, strikeGround, Quaternion.identity, 0.60f, 1.0f, 2.15f);
                        if (victimEntry != null || casterVisible)
                        {
                            PlaySound(victimEntry ?? e, "Vespa/vespa_pierce_2");
                            PlaySound(victimEntry ?? e, "Vespa/vespa_jump_crash");
                            PlaySound(victimEntry ?? e, "Vespa/vespa_f_thunder_tail", 0.65f);
                            PlayVespaVoicePool(e, vv, VespaVoiceFFinisher, priority: 2);
                        }
                        else
                        {
                            PlayPositionalSound("Vespa/vespa_pierce_2", strikeGround, unit.TimeScale, unit.Id);
                            PlayPositionalSound("Vespa/vespa_jump_crash", strikeGround, unit.TimeScale, unit.Id);
                            PlayPositionalSound("Vespa/vespa_f_thunder_tail", strikeGround, unit.TimeScale, unit.Id);
                        }
                    }
                    if (ownShake) FollowCamera.Shake(9.0f, 0.30f);
                }
            }

            // 5. T / T2 & Combo Harpoon model + throw / impale / return VFX & standing R2 Recall/Catch poses.
            bool harpoonPoseActing = ShowVespaHarpoon(e, vv, drawnWorld, unit, ownShake, hidden, viewer, casterVisible, casterGround, casterRot, unitSpeed);

            // 6. T Cautious Movement defensive guard stance + yellow-black hexagon shield wall.
            bool guardActing = ShowVespaGuard(e, vv, unit, usePredicted, hidden, casterVisible, casterGround, casterRot);

            // 6b. Hwando E grounded heavy draw-and-cleave pose.
            bool hwandoEActing = ShowVespaHwandoEPose(e, vv, unit, casterVisible);

            // 7. G Rend Space combo staging, global audio, slashes, 3D rift shards, screen shear & decapitation.
            bool comboActing = ShowVespaCombo(e, entryIndex, vv, drawnWorld, unit, usePredicted, ownShake, hidden, viewer, casterVisible, casterGround, casterRot);

            // 8. Ground indicators (electric-gold palette: R harpoon tether + planted timer, F 175u ring, Q2 return arrow).
            PushVespaGroundIndicators(e, drawnWorld, unit, hidden, viewer);
            return comboActing || guardActing || hwandoEActing || harpoonPoseActing;
        }
    }
}
