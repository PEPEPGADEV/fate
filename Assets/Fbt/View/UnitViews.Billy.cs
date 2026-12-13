using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class BillyLoadoutView : IUnitLoadoutView
        {
            public Transform GunAttach;
            public Transform HeadAttach;
            public bool AttachmentsSearched;

            public VfxPlayer.Effect RConeFloor, RConeWallL, RConeWallR, RConeTip;
            public readonly Dictionary<int, VfxPlayer.Effect> RCrosshairs = new Dictionary<int, VfxPlayer.Effect>(8);
            public readonly List<int> RCrosshairDrop = new List<int>(8);
            public HighnoonStage PrevRStage;

            public VfxPlayer.Effect TConeFloor, TConeWallL, TConeWallR, TConeTip;
            public float TFlashRemaining;
            public VfxPlayer.Effect TAura1, TAura2, TWind, TDust;
            public ThundererStage PrevTStage;
            public bool WasSkedaddleShootDash;
            public bool WasJumping;
            public float PrevJumpVelocity;
            public float JumpLandRemaining;

            public VfxPlayer.Effect WantedMarkFx, WantedLineFx, WantedShieldFx;
            public System.Numerics.Vector2 WantedPingSimPos;
            public float WantedPingLastRemaining;
            public bool WantedPingRestartPending;

            public VfxPlayer.Effect ETargetLockFx;
            public int ETargetLockUnitId = -1;

            public readonly BillyThirdPersonKnifeState Knife3p = new BillyThirdPersonKnifeState();

            public bool TriggerThirdPersonKnifeSwing(bool heavy) => Knife3p.TriggerSwing(heavy);

            public void EnsureAttachments(Entry e)
            {
                if (AttachmentsSearched || e?.Transform == null) return;
                AttachmentsSearched = true;
                var all = e.Transform.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    string n = all[i].name;
                    if (GunAttach == null && n == "attach_attack1") GunAttach = all[i];
                    else if (HeadAttach == null && n == "attach_head") HeadAttach = all[i];
                }
                EnsureBilly3pKnifeRigBindings(e, this);
            }

            public Vector3 GunWorldPos(Entry e)
            {
                EnsureAttachments(e);
                if (GunAttach != null) return GunAttach.position;
                return e != null && e.Transform != null
                    ? e.Transform.position + Vector3.up * 1.45f + e.Transform.forward * 0.45f
                    : Vector3.zero;
            }

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                if (resetActive)
                {
                    DestroyRCone(immediate: true);
                    ClearRCrosshairs(immediate: true);
                    DestroyTCone(immediate: true);
                    StopTAura(immediate: true);
                    StopWantedPing(immediate: true);
                    StopETargetLock(immediate: true);
                    TFlashRemaining = 0f;
                    PrevRStage = BillyR.Of(unit)?.Stage ?? HighnoonStage.None;
                    PrevTStage = BillyT.Of(unit)?.Stage ?? ThundererStage.None;
                    WasSkedaddleShootDash = false;
                    WasJumping = false;
                    PrevJumpVelocity = 0f;
                    JumpLandRemaining = 0f;
                    Knife3p.ResetPoseAndRibbon();
                }
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                DestroyRCone(immediate: true);
                ClearRCrosshairs(immediate: true);
                DestroyTCone(immediate: true);
                StopTAura(immediate: true);
                StopWantedPing(immediate: true);
                StopETargetLock(immediate: true);
                TFlashRemaining = 0f;
                WasSkedaddleShootDash = false;
                WasJumping = false;
                PrevJumpVelocity = 0f;
                JumpLandRemaining = 0f;
                CleanupBilly3pKnife(this);
                GunAttach = null;
                HeadAttach = null;
                AttachmentsSearched = false;
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) =>
                owner.StepBillyThirdPersonKnifeLateUpdate(e, this, entryIndex);

            public void DestroyRCone(bool immediate)
            {
                StopAndClearFx(ref RConeFloor, immediate);
                StopAndClearFx(ref RConeWallL, immediate);
                StopAndClearFx(ref RConeWallR, immediate);
                StopAndClearFx(ref RConeTip, immediate);
            }

            public void ClearRCrosshairs(bool immediate)
            {
                foreach (var kv in RCrosshairs)
                {
                    if (kv.Value != null && kv.Value.IsAlive)
                    {
                        if (immediate) kv.Value.Destroy();
                        else kv.Value.Stop();
                    }
                }
                RCrosshairs.Clear();
            }

            public void DestroyTCone(bool immediate)
            {
                StopAndClearFx(ref TConeFloor, immediate);
                StopAndClearFx(ref TConeWallL, immediate);
                StopAndClearFx(ref TConeWallR, immediate);
                StopAndClearFx(ref TConeTip, immediate);
            }

            public void StopTAura(bool immediate)
            {
                StopAndClearFx(ref TAura1, immediate);
                StopAndClearFx(ref TAura2, immediate);
                StopAndClearFx(ref TWind, immediate);
                StopAndClearFx(ref TDust, immediate);
            }

            public void StopWantedPing(bool immediate)
            {
                StopAndClearFx(ref WantedMarkFx, immediate);
                StopAndClearFx(ref WantedLineFx, immediate);
                StopAndClearFx(ref WantedShieldFx, immediate);
                if (immediate)
                {
                    WantedPingLastRemaining = 0f;
                    WantedPingRestartPending = false;
                }
            }

            public void StopETargetLock(bool immediate)
            {
                StopAndClearFx(ref ETargetLockFx, immediate);
                ETargetLockUnitId = -1;
            }

            public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
            {
                if (anim == null) return "idle";
                if (unit != null && unit.IsStunned && anim["stun"] != null) return "stun";
                if (BillyE.Of(unit)?.InStance == true && anim["bullet_idle"] != null)
                    return "bullet_idle";
                if (!Simulation.IsFirstPersonSecondaryWeapon(unit))
                {
                    var d = BillyD.Of(unit);
                    if (d != null && d.Armed && d.Bullets > 0 && anim["bullet_idle"] != null)
                        return "bullet_idle";
                }
                return anim["idle"] != null ? "idle" : null;
            }

            public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
            {
                float ms = unit != null ? unit.CurrentMoveSpeed : 330f;
                bool running = ms >= 500f;
                speedMult = running ? Mathf.Clamp(ms / 500f, 0.85f, 1.6f) : Mathf.Clamp(ms / 330f, 0.75f, 1.55f);
                if (anim == null) return "walk";
                if (!Simulation.IsFirstPersonSecondaryWeapon(unit))
                {
                    var d = BillyD.Of(unit);
                    bool armed = d != null && d.Armed && d.Bullets > 0;
                    if (armed)
                    {
                        string c = running ? "bullet_run" : "bullet_walk";
                        if (anim[c] != null) return c;
                    }
                }
                string baseClip = running ? "run" : "walk";
                return anim[baseClip] != null ? baseClip : (anim["walk"] != null ? "walk" : null);
            }

            public bool SnapsTurn(Unit unit) =>
                (BillyE.Of(unit) is BillyE e && e.InStance)
                || (BillyR.Of(unit) is BillyR r && r.Stage != HighnoonStage.None)
                || (BillyT.Of(unit) is BillyT t && t.Stage != ThundererStage.None)
                || (BillyCombo.Of(unit) is BillyCombo g && g.Active);

            public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
            {
                if (hidden || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
                var ab = unit.Abilities[abilityIndex];
                if (ab is BillyT)
                {
                    PlaySound(e, "Billy/billy_combo_cock");
                    PlayBillyVoice(e, "Billy/billy_np_kuraina", 0.9f);
                }
                else if (ab is BillyR)
                {
                    PlaySound(e, "Billy/billy_highnoon_start");
                    PlayBillyVoice(e, "Billy/s105_selectnp", 0.85f);
                }
                else if (ab is BillyCombo)
                {
                    PlaySound(e, "Billy/billy_combo_cock");
                    PlayBillyVoice(e, "Billy/billy_np_duel", 0.95f);
                }
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if ((uint)ev.AbilityIndex >= (uint)unit.Abilities.Count) return;
                var ab = unit.Abilities[ev.AbilityIndex];
                owner.HandleBillyCue(this, e, unit, ab, in ev, own, hidden);
            }
        }

        bool ShowBilly(Entry e, int entryIndex, Simulation world, Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, bool lenStealthEnemy)
        {
            if (!(e.LoadoutView is BillyLoadoutView bv)) return false;
            bv.EnsureAttachments(e);
            bool alive = unit.IsAlive;
            bool acting = false;
            bool enemyViewer = ownUnit != null && unit.Team != ownUnit.Team;
            bool invisibleToViewer = enemyViewer && (unit.IsHiddenFromMap
                || (unit.IsInvisible && !world.HasTrueSight(unit, ownUnit.Team))
                || world.IsCamouflagedFrom(unit, ownUnit.Team));
            bool hideTelegraphCone = lenStealthEnemy || invisibleToViewer;

            // E Skedaddle: switch dash clip to skedaddle_shoot when D spent a bullet, and let landing play out smoothly
            if (alive && unit.Dash is DashState dash && (uint)dash.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[dash.AbilityIndex] is BillyE be && be.LastDashUsedD)
            {
                bv.WasSkedaddleShootDash = true;
                if (e.Clip != "skedaddle_shoot" && e.Animation != null && e.Animation["skedaddle_shoot"] != null)
                {
                    PlayFromStart(e, "skedaddle_shoot", 1.0f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.05f);
                    e.ActionBaseRate = 1.0f;
                    e.ActionRemaining = float.PositiveInfinity;
                    e.PlayOutRate = 1.0f;
                }
            }
            else if (bv.WasSkedaddleShootDash && unit.Dash == null)
            {
                bv.WasSkedaddleShootDash = false;
                if (alive && e.Clip == "skedaddle_shoot" && unit.Casting == null)
                {
                    e.ActionBaseRate = 1.0f;
                    e.ActionRemaining = 0.08f;
                    e.PlayOutRate = 1.0f;
                }
            }

            // R Highnoon: narrowing red standoff cone + overhead target crosshairs + channel/fire clips
            var br = BillyR.Of(unit);
            if (br != null && alive && br.Stage != HighnoonStage.None)
            {
                acting = true;
                if (br.Stage == HighnoonStage.Channeling)
                {
                    if (e.Animation != null && e.Animation["highnoon_aim"] != null)
                    {
                        var st = e.Animation["highnoon_aim"];
                        st.wrapMode = WrapMode.ClampForever;
                        Play(e, "highnoon_aim", unit.TimeScale, unit.TimeScale);
                    }
                    UpdateBillyStandoffCone(
                        ref bv.RConeFloor, ref bv.RConeWallL, ref bv.RConeWallR, ref bv.RConeTip,
                        unit.Id, e.Transform.position, br.AimDir, br.Radius, br.CurrentConeAngle,
                        AbilityVisual.BillyHighnoonWallFx,
                        BillyHighnoonFloorColor, BillyHighnoonWallColor, BillyHighnoonEdgeColor,
                        hidden: hideTelegraphCone);
                    if (hideTelegraphCone)
                        bv.ClearRCrosshairs(immediate: false);
                    else
                        SyncBillyHighnoonCrosshairs(bv, world, unit, br, ownUnit);
                }
                else
                {
                    bv.DestroyRCone(immediate: false);
                    bv.ClearRCrosshairs(immediate: false);
                    if (bv.PrevRStage != HighnoonStage.Firing && e.Animation != null && e.Animation["attack"] != null)
                        PlayFromStart(e, "attack", 1.45f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.05f);
                }
                bv.PrevRStage = br.Stage;
            }
            else
            {
                if (bv.RConeFloor != null) bv.DestroyRCone(immediate: false);
                if (bv.RCrosshairs.Count > 0) bv.ClearRCrosshairs(immediate: false);
                if (bv.PrevRStage == HighnoonStage.Firing && alive && e.Clip == "attack" && unit.Casting == null && unit.Dash == null)
                    e.PlayOutRate = 1.0f;
                bv.PrevRStage = HighnoonStage.None;
            }

            // T Thunderer: ambush blue growing cone + aura/wind/dust + white trigger flash + 3-shot firing clip
            var bt = BillyT.Of(unit);
            bool tAuraActive = alive && !hidden && (unit.Casting is BillyT || (bt != null && bt.Stage == ThundererStage.Ambush));
            SyncLoopEffect(ref bv.TAura1, tAuraActive, AbilityVisual.BillyComboAuraFx, unit.Id, e.Transform.position, e.Transform.rotation);
            SyncLoopEffect(ref bv.TAura2, tAuraActive, AbilityVisual.BillyComboAuraFx, unit.Id, e.Transform.position, e.Transform.rotation);
            SyncLoopEffect(ref bv.TWind, tAuraActive, AbilityVisual.BillyComboWindFx, unit.Id, e.Transform.position, e.Transform.rotation);
            SyncLoopEffect(ref bv.TDust, tAuraActive, AbilityVisual.BillyComboDustFx, unit.Id, e.Transform.position, e.Transform.rotation);

            if (bt != null && alive && bt.Stage != ThundererStage.None)
            {
                acting = true;
                if (bt.Stage == ThundererStage.Ambush)
                {
                    bv.TFlashRemaining = 0f;
                    if (e.Animation != null && e.Animation["combo_hold"] != null)
                        Play(e, "combo_hold", unit.TimeScale, unit.TimeScale);
                    UpdateBillyStandoffCone(
                        ref bv.TConeFloor, ref bv.TConeWallL, ref bv.TConeWallR, ref bv.TConeTip,
                        unit.Id, e.Transform.position, bt.AimDir, Mathf.Max(16f, bt.CurrentRange), bt.ConeAngle,
                        AbilityVisual.BillyStandoffWallFx,
                        BillyComboFloorColor, BillyComboWallColor, BillyComboEdgeColor,
                        hidden: hideTelegraphCone);
                }
                else
                {
                    if (bv.PrevTStage != ThundererStage.Firing)
                    {
                        bv.TFlashRemaining = 0.12f;
                        if (bv.TConeFloor != null)
                        {
                            SetBillyConeColors(bv.TConeFloor, bv.TConeWallL, bv.TConeWallR, bv.TConeTip,
                                BillyFlashColor, BillyFlashColor, BillyFlashColor);
                        }
                        if (e.Animation != null)
                        {
                            string fireClip = e.Animation["thunderer_fire"] != null ? "thunderer_fire" : "attack";
                            if (e.Animation[fireClip] != null)
                                PlayFromStart(e, fireClip, (fireClip == "thunderer_fire" ? 1.0f : 1.25f) * unit.TimeScale, unit.TimeScale, fadeOverride: 0.05f);
                        }
                    }
                    if (bv.TFlashRemaining > 0f)
                    {
                        bv.TFlashRemaining -= frameDt * unit.TimeScale;
                        if (bv.TFlashRemaining <= 0f) bv.DestroyTCone(immediate: false);
                    }
                }
                bv.PrevTStage = bt.Stage;
            }
            else
            {
                if (bv.TFlashRemaining > 0f)
                {
                    bv.TFlashRemaining -= frameDt * unit.TimeScale;
                    if (bv.TFlashRemaining <= 0f) bv.DestroyTCone(immediate: false);
                }
                else if (bv.TConeFloor != null)
                {
                    bv.DestroyTCone(immediate: false);
                }
                if (bv.PrevTStage == ThundererStage.Firing && alive && e.Clip == "thunderer_fire" && unit.Casting == null && unit.Dash == null)
                    e.PlayOutRate = 1.0f;
                bv.PrevTStage = ThundererStage.None;
            }

            SyncBillyWantedPing(bv, e, unit, ownHeroUnit);
            SyncBillyQuickdrawTargetLock(bv, world, unit, br, ownHeroUnit);

            if (ShowBillyCombo(e, bv, world, unit, hidden, ownHeroUnit))
                acting = true;

            // Third-person jump animations when Billy hops in Red 1 FPS mode:
            // "jump_gun" while wielding loaded revolver (matches bullet_idle/walk/run), "jump" with knife or holstered.
            var jumpD = BillyD.Of(unit);
            float curJumpVel = jumpD != null ? jumpD.JumpVelocity : 0f;
            bool canJumpAnim = !acting && alive && unit.Dash == null && unit.Casting == null
                && !unit.IsStunned && e.ActionRemaining <= 0f && jumpD != null && e.Animation != null;
            bool airborne = canJumpAnim && jumpD.IsAirborne;
            if (airborne)
            {
                bool gunOut = !Simulation.IsFirstPersonSecondaryWeapon(unit) && jumpD.Armed && jumpD.Bullets > 0;
                string preferred = gunOut ? "jump_gun" : "jump";
                string fallback = gunOut ? "jump" : "jump_gun";
                string jumpClip = e.Animation[preferred] != null ? preferred
                    : (e.Animation[fallback] != null ? fallback
                    : (e.Animation["skedaddle"] != null ? "skedaddle" : null));
                if (jumpClip != null)
                {
                    bool freshTakeoff = !bv.WasJumping || (curJumpVel > 300f && bv.PrevJumpVelocity <= 100f);
                    bool needSyncClip = freshTakeoff || e.Clip != jumpClip || !e.Animation.IsPlaying(jumpClip);
                    if (needSyncClip)
                    {
                        float fade = freshTakeoff ? 0.04f : 0.06f;
                        PlayFromStart(e, jumpClip, unit.TimeScale, unit.TimeScale, fadeOverride: fade);
                    }
                    if (e.Animation[jumpClip] is AnimationState jst)
                    {
                        // Frame 18 precedes the final extension. Hold it while the ground is still far below.
                        const float lastAirPose = 0.56f;
                        bool longFall = curJumpVel < 0f && jumpD.JumpHeight > -curJumpVel * (0.667f - lastAirPose);
                        if (needSyncClip)
                            jst.time = Mathf.Clamp((BillyTalents.FirstPersonJumpVelocity - curJumpVel)
                                / BillyTalents.FirstPersonJumpGravity, 0f, longFall ? lastAirPose : 0.667f);
                        if (longFall && jst.time >= lastAirPose)
                        {
                            jst.time = lastAirPose;
                            jst.speed = 0f;
                        }
                        else jst.speed = unit.TimeScale;
                    }
                    acting = true;
                }
                bv.WasJumping = true;
                bv.JumpLandRemaining = 0.20f;
            }
            else
            {
                if (!canJumpAnim)
                {
                    bv.WasJumping = false;
                    bv.JumpLandRemaining = 0f;
                }
                else
                {
                    bool justLanded = bv.WasJumping;
                    bv.WasJumping = false;
                    // On landing while standing still, let frames 20..26 finish the squash/stand-up recovery;
                    // while moving, yield right away to walk/run so bhopping and strafing stay snappy.
                    if (bv.JumpLandRemaining > 0f && !unit.MoveTarget.HasValue
                        && (e.Clip == "jump" || e.Clip == "jump_gun"))
                    {
                        if (justLanded && e.Animation[e.Clip] is AnimationState landing)
                            landing.time = 0.667f;
                        if (!justLanded) bv.JumpLandRemaining = Mathf.Max(0f, bv.JumpLandRemaining - frameDt * unit.TimeScale);
                        if (bv.JumpLandRemaining > 0f && e.Animation[e.Clip] is AnimationState lst && lst.time < lst.length - 0.01f)
                        {
                            lst.speed = 1.0f * unit.TimeScale;
                            acting = true;
                        }
                        else
                        {
                            bv.JumpLandRemaining = 0f;
                        }
                    }
                    else
                    {
                        bv.JumpLandRemaining = 0f;
                    }
                }
            }
            bv.PrevJumpVelocity = curJumpVel;

            bv.Knife3p.BlockedByActing = acting;
            return acting;
        }

        static readonly Vector3 BillyWantedLineColor = new Vector3(255f, 205f, 90f);
        const float BillyWantedMarkHeight = 1.5f;
        const float BillyWantedShieldFallbackHeight = 2.0f;

        void SyncBillyWantedPing(BillyLoadoutView bv, Entry e, Unit unit, bool ownHeroUnit)
        {
            var bd = BillyD.Of(unit);
            bool active = ownHeroUnit && unit.IsAlive && bd != null && bd.WantedPingActive && bd.WantedPingRemaining > 0f;
            if (!active)
            {
                bv.StopWantedPing(immediate: false);
                bv.WantedPingLastRemaining = 0f;
                bv.WantedPingRestartPending = false;
                return;
            }

            var simPos = bd.WantedPingPos;
            bool needRestart = bv.WantedPingRestartPending
                || bd.WantedPingRemaining > bv.WantedPingLastRemaining + 0.05f
                || System.Numerics.Vector2.DistanceSquared(simPos, bv.WantedPingSimPos) > 1f
                || bv.WantedMarkFx == null || !bv.WantedMarkFx.IsAlive
                || bv.WantedLineFx == null || !bv.WantedLineFx.IsAlive
                || bv.WantedShieldFx == null || !bv.WantedShieldFx.IsAlive;

            var spotWorld = WorldScale.ToWorld(simPos);
            if (needRestart)
            {
                bv.StopWantedPing(immediate: false);
                bv.WantedPingRestartPending = false;
                bv.WantedPingSimPos = simPos;

                var markPos = spotWorld + Vector3.up * BillyWantedMarkHeight;
                bv.WantedMarkFx = VfxPlayer.Play(AbilityVisual.BillyWantedMarkFx, markPos, Quaternion.identity);
                bv.WantedMarkFx?.BindClock(unit.Id);
                bv.WantedMarkFx?.SetControlPoint(0, markPos, Quaternion.identity);

                float shieldH = BillyWantedShieldFallbackHeight;
                int targetId = bd.WantedTargetId;
                if ((uint)targetId < (uint)entries.Count && entries[targetId] is Entry te && te.HeadHeight > 0.1f)
                    shieldH = Mathf.Max(BillyWantedShieldFallbackHeight, te.HeadHeight + 0.35f);
                var shieldPos = spotWorld + Vector3.up * shieldH;
                bv.WantedShieldFx = VfxPlayer.Play(AbilityVisual.BillyWantedPingFx, shieldPos, Quaternion.identity);
                bv.WantedShieldFx?.BindClock(unit.Id);
                bv.WantedShieldFx?.SetControlPoint(0, shieldPos, Quaternion.identity);

                var billyPos = e.Transform.position;
                bv.WantedLineFx = VfxPlayer.Play(AbilityVisual.BillyWantedLineFx, billyPos, Quaternion.identity);
                bv.WantedLineFx?.BindClock(unit.Id);
                if (bv.WantedLineFx != null)
                {
                    bv.WantedLineFx.SetControlPoint(0, billyPos, Quaternion.identity);
                    bv.WantedLineFx.SetControlPoint(1, billyPos, Quaternion.identity);
                    bv.WantedLineFx.SetControlPoint(2, spotWorld, Quaternion.identity);
                    VfxPlayer.SetControlPointValue(bv.WantedLineFx, 5, BillyWantedLineColor);
                }
            }

            bv.WantedPingLastRemaining = bd.WantedPingRemaining;

            if (bv.WantedMarkFx != null && bv.WantedMarkFx.IsAlive)
                bv.WantedMarkFx.Hidden = false;
            if (bv.WantedShieldFx != null && bv.WantedShieldFx.IsAlive)
                bv.WantedShieldFx.Hidden = false;
            if (bv.WantedLineFx != null && bv.WantedLineFx.IsAlive)
            {
                bv.WantedLineFx.Hidden = false;
                var billyPos = e.Transform.position;
                bv.WantedLineFx.SetControlPoint(0, billyPos, Quaternion.identity);
                bv.WantedLineFx.SetControlPoint(1, billyPos, Quaternion.identity);
                bv.WantedLineFx.SetControlPoint(2, spotWorld, Quaternion.identity);
            }
        }

        void SyncBillyQuickdrawTargetLock(BillyLoadoutView bv, Simulation world, Unit unit, BillyR br, bool ownHeroUnit)
        {
            var be = BillyE.Of(unit);
            int lockId = -1;
            Entry targetEntry = null;
            if (ownHeroUnit && unit.IsAlive && BillyTalents.HasQuickdraw(unit) && be != null
                && be.IsReady && !be.InStance && !be.StancePending && be.CanUseInCurrentState(world, unit)
                && (br == null || br.Stage == HighnoonStage.None)
                && (uint)hoveredUnitId < (uint)entries.Count)
            {
                var te = entries[hoveredUnitId];
                var targetUnit = world.GetUnit(hoveredUnitId);
                if (te != null && te.Transform != null && !te.HiddenByFog
                    && targetUnit != null && targetUnit.IsAlive && !targetUnit.IsProtected && !targetUnit.IsComboProtected
                    && be.IsValidTarget(world, unit, CastTarget.On(targetUnit))
                    && System.Numerics.Vector2.Distance(unit.Position, targetUnit.Position) <= be.RangeHintFor(unit))
                {
                    lockId = hoveredUnitId;
                    targetEntry = te;
                }
            }

            if (lockId < 0 || targetEntry == null)
            {
                bv.StopETargetLock(immediate: false);
                return;
            }

            var headPos = targetEntry.Transform.position + Vector3.up * (targetEntry.HeadHeight + 0.35f);
            if (bv.ETargetLockUnitId != lockId || bv.ETargetLockFx == null || !bv.ETargetLockFx.IsAlive)
            {
                bv.StopETargetLock(immediate: true);
                bv.ETargetLockUnitId = lockId;
                bv.ETargetLockFx = VfxPlayer.Play(AbilityVisual.BillyCrosshairFx, headPos, Quaternion.identity);
                bv.ETargetLockFx?.BindClock(unit.Id);
            }
            if (bv.ETargetLockFx != null && bv.ETargetLockFx.IsAlive)
                bv.ETargetLockFx.SetControlPoint(0, headPos, Quaternion.identity);
        }

        void SyncBillyHighnoonCrosshairs(BillyLoadoutView bv, Simulation world, Unit caster, BillyR br, Unit ownUnit)
        {
            var marks = br.Marks;
            // Remove crosshairs no longer marked or dead/hidden
            bv.RCrosshairDrop.Clear();
            foreach (var kv in bv.RCrosshairs)
            {
                bool keep = false;
                for (int i = 0; i < marks.Count; i++)
                    if (marks[i].UnitId == kv.Key && marks[i].InCone) { keep = true; break; }
                var te = (uint)kv.Key < (uint)entries.Count ? entries[kv.Key] : null;
                if (!keep || te == null || te.CurrentUnit == null || !te.CurrentUnit.IsAlive || te.HiddenByFog)
                    bv.RCrosshairDrop.Add(kv.Key);
            }
            for (int i = 0; i < bv.RCrosshairDrop.Count; i++)
            {
                int id = bv.RCrosshairDrop[i];
                if (bv.RCrosshairs.TryGetValue(id, out var fx) && fx != null && fx.IsAlive) fx.Stop();
                bv.RCrosshairs.Remove(id);
            }

            for (int i = 0; i < marks.Count; i++)
            {
                if (!marks[i].InCone) continue;
                int id = marks[i].UnitId;
                var te = (uint)id < (uint)entries.Count ? entries[id] : null;
                if (te == null || te.CurrentUnit == null || !te.CurrentUnit.IsAlive || te.HiddenByFog || te.Transform == null)
                    continue;
                var headPos = te.Transform.position + Vector3.up * (te.HeadHeight + 0.35f);
                if (!bv.RCrosshairs.TryGetValue(id, out var fx) || fx == null || !fx.IsAlive)
                {
                    fx = VfxPlayer.Play(AbilityVisual.BillyCrosshairFx, headPos, Quaternion.identity);
                    fx?.BindClock(caster.Id);
                    bv.RCrosshairs[id] = fx;
                }
                if (fx != null && fx.IsAlive)
                    fx.SetControlPoint(0, headPos, Quaternion.identity);
            }
        }
    }
}
