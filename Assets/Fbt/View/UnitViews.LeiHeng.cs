using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float LeiHengCombatIdleDuration = 7.0f;

        sealed partial class LeiHengLoadoutView : IUnitLoadoutView
        {
            public SkinnedMeshRenderer GunbladeSmr;
            public int CylinderBlendIndex = -1;
            public int Shell1HideBlendIndex = -1;
            public int Shell2HideBlendIndex = -1;
            public bool GunbladeSearched;
            public Transform WeaponBone;
            public bool WeaponBoneSearched;

            public ShinAuraRig ShinRig;
            public MangRingRig MangRig;
            public LeiHengAudioState Audio;
            public LeiHengFxState Fx;
            public LeiHengComboFxState ComboFx;

            public int ComboCamSide;
            public float AfterimageAccum;
            public float PrevAttackCooldown;
            public long SeenAttackLandTick = -1;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                ComboCamSide = 0;
                AfterimageAccum = 0f;
                PrevAttackCooldown = unit?.WardAttackCooldown ?? 0f;
                SeenAttackLandTick = unit?.LastAttackTick ?? -1;
                if (resetActive)
                {
                    HideShinAuraRig(ShinRig);
                    HideLeiHengMang(this);
                }
                MarkLeiHengFxSeen(this, unit, resetActive);
                MarkLeiHengComboFxSeen(this, unit);
                MarkLeiHengAudioSeen(this, unit, e, resetActive);
            }

            public void OnPauseChanged(UnitViews owner, Entry e, bool paused)
            {
                if (Audio == null) return;
                PauseSource(Audio.Voice3D, paused);
                PauseSource(Audio.ComboVoice2D, paused);
                PauseSource(Audio.ComboSfx2D, paused);
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
            {
                var cam = Camera.main;
                Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
                owner.block ??= new MaterialPropertyBlock();
                var unit = e.CurrentUnit;
                owner.UpdateLeiHengShinAndMang(e, entryIndex, unit, this, camRot);
                owner.UpdateLeiHengBoneRigs(e, entryIndex, unit, this, cam, camRot);
                owner.StepLeiHengTargetStatusRigsOnce(cam, camRot);
            }

            public string ResolveIdleClip(Simulation world, Unit unit, Animation anim) =>
                anim != null && anim["wield_idle"] != null ? (IsLeiHengInCombat(world, unit) ? "wield_idle" : "stand") : "stand";

            public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
            {
                float ms = unit != null ? unit.CurrentMoveSpeed : 320f;
                int stacks = LeiHengInnerStrengthModifier.Of(unit)?.Stacks ?? 0;
                if (anim != null && anim["run"] != null
                    && (ms >= 410f || stacks >= 5 || LeiHengShinModifier.Of(unit) != null || ShinModifier.Of(unit) != null))
                {
                    speedMult = Mathf.Clamp(ms / 400f, 0.98f, 1.50f);
                    return "run";
                }
                speedMult = Mathf.Clamp(ms / 285f, 0.88f, 1.36f);
                if (anim != null && anim["walk_calm"] != null && !IsLeiHengInCombat(world, unit))
                    return "walk_calm";
                return "walk";
            }

            public void OnCastStart(UnitViews o, Entry e, Unit u, int idx, bool h)
            {
                o.OnLeiHengFxCastStart(e, this, u, idx, h);
                o.OnLeiHengAudioCastStart(e, this, u, idx, h);
                if (idx >= 0 && idx < u.Abilities.Count && u.Abilities[idx] is LeiHengCombo)
                    o.OnLeiHengComboCastStart(e, this, u, h);
            }

            public void OnCastExecute(UnitViews o, Entry e, Unit u, int idx, bool h)
            {
                o.OnLeiHengFxCastExecute(e, this, u, idx, h);
                o.OnLeiHengAudioCastExecute(e, this, u, idx, h);
                if (idx >= 0 && idx < u.Abilities.Count && u.Abilities[idx] is LeiHengCombo)
                    o.OnLeiHengComboExecute(e, this, u, h);
            }

            public void OnDashHit(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool h)
            {
                o.OnLeiHengFxDashHit(e, this, u, in ev, own, h);
                o.OnLeiHengAudioDashHit(e, this, u, in ev, h);
                if (ev.AbilityIndex >= 0 && ev.AbilityIndex < u.Abilities.Count && u.Abilities[ev.AbilityIndex] is LeiHengCombo)
                    o.OnLeiHengComboDashHit(e, this, u, in ev, h);
            }

            public void OnAbilityCue(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool h)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= u.Abilities.Count) return;
                var ab = u.Abilities[ev.AbilityIndex];
                if (ab is LeiHengCombo gc)
                {
                    o.HandleLeiHengComboCue(e, this, u, gc, in ev, own, h);
                    return;
                }
                if (ab is LeiHengD && LeiHengD.TryDecodeBurstCue(ev.SecondaryId, out int targetId, out bool wasScorch))
                {
                    o.TriggerLeiHengTremorBurstFx(u.Id, targetId, wasScorch);
                    o.PlayLeiHengTremorBurstAudio(u.Id, targetId, wasScorch, u.TimeScale);
                    return;
                }
                if (ab is LeiHengE)
                {
                    LeiHengSlashDashBase.DecodeSlashCue(ev.SecondaryId, out int slashIdx, out var ammo);
                    EnsureLeiHengFxState(this).LastEAmmo = ammo;
                    o.TriggerLeiHengESlashStepFx(e, this, u, slashIdx, ammo, own, h);
                    o.PlayLeiHengESlashStepAudio(e, this, u, slashIdx, ammo, h);
                    if (slashIdx >= 3 && u.IsAlive && !Simulation.HasUndispellableStun(u))
                        PlayLeiHengActionClipAt(e, u, "skill_2", 56f / 30f, 0.28f, 1.20f, 1.15f,
                            ignoresStun: LeiHengShinModifier.Of(u) != null, ignoresInterrupt: true);
                    return;
                }
                if (ab is LeiHengR)
                {
                    var ammo = (uint)ev.SecondaryId <= (uint)LeiHengAmmoKind.Savage
                        ? (LeiHengAmmoKind)ev.SecondaryId
                        : LeiHengAmmoKind.None;
                    EnsureLeiHengFxState(this).LastRSlamAmmo = ammo;
                    o.TriggerLeiHengRSlamFx(e, this, u, ev.Position, ammo, own, h);
                    o.PlayLeiHengRSlamAudio(e, this, u, ev.Position, ammo, h);
                    if (u.IsAlive)
                        PlayLeiHengActionClipAt(e, u, "tanglecleaver", 27f / 30f, 0.65f, 1.0f, 1.0f,
                            ignoresStun: false, ignoresInterrupt: false);
                    return;
                }
                if (ab is LeiHengSlashDashBase or LeiHengQRecast or LeiHengWRecast or LeiHengD)
                {
                    LeiHengSlashDashBase.DecodeSlashCue(ev.SecondaryId, out int slashIdx, out var ammo);
                    if (u.IsAlive && !Simulation.HasUndispellableStun(u))
                    {
                        string clip = slashIdx >= 3 ? "skill_2" : (slashIdx % 2 == 1 ? "skill_1_q1" : "skill_1_q2");
                        float startSec = slashIdx >= 3 ? 56f / 30f : (slashIdx % 2 == 1 ? 0.24f : 0.08f);
                        float rate = slashIdx >= 3 ? 1.30f : 1.60f;
                        PlayLeiHengActionClipAt(e, u, clip, startSec, slashIdx >= 3 ? 0.28f : 0.24f, rate, 1.15f,
                            ignoresStun: LeiHengShinModifier.Of(u) != null, ignoresInterrupt: true);
                    }
                    o.TriggerLeiHengSlashCueFx(e, this, u, ab, slashIdx, ammo, own, h);
                    o.PlayLeiHengSlashCueAudio(e, this, u, ab, slashIdx, ammo, h);
                }
            }

            public void OnSimEvent(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool h)
            {
                o.OnLeiHengFxSimEvent(e, this, u, in ev, own, h);
                o.OnLeiHengAudioSimEvent(e, this, u, in ev, h);
            }

            public bool SnapsTurn(Unit unit) =>
                (unit.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[dash.AbilityIndex] is LeiHengSlashDashBase or LeiHengR or LeiHengT or LeiHengCombo)
                || unit.Casting is LeiHengSlashDashBase or LeiHengQRecast or LeiHengWRecast or LeiHengE or LeiHengR or LeiHengCombo
                || LeiHengQ.Of(unit)?.FlurryHitsRemaining > 0
                || LeiHengW.Of(unit)?.FlurryHitsRemaining > 0
                || LeiHengWRecast.Of(unit)?.PendingSecondSlash == true
                || LeiHengD.Of(unit)?.CounterHitsRemaining > 0
                || LeiHengE.Of(unit)?.Stage != LeiHengEStage.None
                || LeiHengCombo.Of(unit)?.Active == true;

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                CleanupLeiHengFx(this);
                CleanupLeiHengComboFx(this);
                CleanupLeiHengAudio(e, this);
                if (GunbladeSmr != null)
                {
                    if (CylinderBlendIndex >= 0) GunbladeSmr.SetBlendShapeWeight(CylinderBlendIndex, 0f);
                    if (Shell1HideBlendIndex >= 0) GunbladeSmr.SetBlendShapeWeight(Shell1HideBlendIndex, 0f);
                    if (Shell2HideBlendIndex >= 0) GunbladeSmr.SetBlendShapeWeight(Shell2HideBlendIndex, 0f);
                }
                CleanupShinAuraRig(ref ShinRig);
                if (MangRig != null)
                {
                    if (MangRig.Root != null) Destroy(MangRig.Root);
                    MangRig = null;
                }
                GunbladeSmr = null;
                CylinderBlendIndex = Shell1HideBlendIndex = Shell2HideBlendIndex = -1;
                GunbladeSearched = false;
                WeaponBone = null;
                WeaponBoneSearched = false;
                owner.HideLeiHengTargetRigsIfNoOtherLeiHeng(entryIndex);
            }
        }

        static bool IsLeiHengComboLocalParticipant(Unit caster, LeiHengCombo gc, Unit viewer) =>
            viewer != null && caster != null && gc != null
            && (viewer.Id == caster.Id
                || viewer.Id == gc.VictimId
                || LeiHengCombo.HasComboHoldFrom(viewer, caster)
                || (gc.Stage == LeiHengComboStage.FinisherHold && viewer.Id == gc.LastFinisherVictimId));

        bool IsLeiHengComboLocalParticipant(Unit caster, LeiHengCombo gc)
        {
            var viewer = boundClient != null && boundClient.OwnUnitId >= 0
                ? boundClient.World?.GetUnit(boundClient.OwnUnitId)
                : null;
            return IsLeiHengComboLocalParticipant(caster, gc, viewer);
        }

        static bool ConsumeLeiHengBasicAttackLanded(Unit unit, bool rollbackEvents, ref float prevAttackCd, ref long seenAttackLandTick)
        {
            if (unit == null || !unit.IsAlive)
            {
                prevAttackCd = 0f;
                return false;
            }
            float curAttackCd = unit.WardAttackCooldown;
            bool landed = curAttackCd > prevAttackCd + 0.15f && !unit.IsStunned;
            prevAttackCd = curAttackCd;
            if (unit.LastAttackTick < seenAttackLandTick) seenAttackLandTick = unit.LastAttackTick;
            if (!landed || unit.LastAttackTick <= seenAttackLandTick) return false;
            bool shifted = rollbackEvents && seenAttackLandTick >= 0 && unit.LastAttackTick - seenAttackLandTick < 6;
            seenAttackLandTick = unit.LastAttackTick;
            return !shifted;
        }

        internal static bool IsLeiHengInCombat(Simulation world, Unit unit)
        {
            if (world == null || unit == null || !unit.IsAlive) return false;
            if (unit.Casting != null || unit.Dash != null || unit.AttackSwingRemaining > 0f) return true;
            if (LeiHengInnerStrengthModifier.Of(unit)?.Stacks > 0 || LeiHengShinModifier.Of(unit) != null) return true;
            if (LeiHengQ.Of(unit)?.FlurryHitsRemaining > 0 || LeiHengW.Of(unit)?.FlurryHitsRemaining > 0
                || LeiHengD.Of(unit)?.CounterHitsRemaining > 0) return true;
            if (LeiHengWRecast.Of(unit)?.PendingSecondSlash == true) return true;
            if (LeiHengE.Of(unit)?.Stage != LeiHengEStage.None) return true;
            if (LeiHengCombo.Of(unit)?.Active == true) return true;

            long lastTick = System.Math.Max(
                System.Math.Max(unit.LastDamagedTick, unit.LastAttackTick),
                System.Math.Max(unit.LastCastTick, System.Math.Max(unit.LastExecuteTick, unit.LastDashEndTick)));
            if (lastTick < 0) return false;
            long windowTicks = Mathf.RoundToInt(LeiHengCombatIdleDuration / Simulation.TickDt);
            long elapsed = world.Tick - lastTick;
            return elapsed >= 0 && elapsed < windowTicks;
        }

        static void ResolveLeiHengGunblade(Entry e, LeiHengLoadoutView lv)
        {
            if (!lv.GunbladeSearched && e.Transform != null)
            {
                lv.GunbladeSearched = true;
                var smrs = e.Transform.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++)
                {
                    if (smrs[i] != null && smrs[i].sharedMesh != null && smrs[i].name == "Gunblade")
                    {
                        lv.GunbladeSmr = smrs[i];
                        lv.CylinderBlendIndex = smrs[i].sharedMesh.GetBlendShapeIndex("Cylinder_1");
                        lv.Shell1HideBlendIndex = smrs[i].sharedMesh.GetBlendShapeIndex("Shell_1_hide");
                        lv.Shell2HideBlendIndex = smrs[i].sharedMesh.GetBlendShapeIndex("Shell_2_hide");
                        break;
                    }
                }
            }
            if (!lv.WeaponBoneSearched && e.Transform != null)
            {
                lv.WeaponBoneSearched = true;
                var all = e.Transform.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name == "Weapon_R") { lv.WeaponBone = all[i]; break; }
                }
            }
        }

        bool ShowLeiHeng(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool rollbackEvents, bool localOwned, bool hidden, Unit viewer)
        {
            if (unit.Loadout != Loadouts.LeiHeng && LeiHengD.Of(unit) == null) return false;
            if (!(e.LoadoutView is LeiHengLoadoutView lv)) return false;

            ResolveLeiHengGunblade(e, lv);

            // 1. Live revolver shell eject + slam-shut cylinder spin during D Reload cast
            if (lv.GunbladeSmr != null)
            {
                float cylSpin = 0f, shellHide = 0f;
                if (unit.IsAlive && unit.Casting is LeiHengD reloadAb)
                {
                    float frac = Mathf.Clamp01(reloadAb.CastFraction(unit));
                    if (frac >= 0.26f && frac < 0.34f)
                        shellHide = Mathf.SmoothStep(0f, 100f, (frac - 0.26f) / 0.08f);
                    else if (frac >= 0.34f && frac < 0.48f)
                        shellHide = 100f;
                    else if (frac >= 0.48f && frac < 0.54f)
                        shellHide = Mathf.SmoothStep(100f, 0f, (frac - 0.48f) / 0.06f);

                    if (frac >= 0.66f && frac <= 0.78f)
                        cylSpin = Mathf.Sin((frac - 0.66f) / 0.12f * Mathf.PI) * 65f;
                }
                if (lv.CylinderBlendIndex >= 0) lv.GunbladeSmr.SetBlendShapeWeight(lv.CylinderBlendIndex, cylSpin);
                if (lv.Shell1HideBlendIndex >= 0) lv.GunbladeSmr.SetBlendShapeWeight(lv.Shell1HideBlendIndex, shellHide);
                if (lv.Shell2HideBlendIndex >= 0) lv.GunbladeSmr.SetBlendShapeWeight(lv.Shell2HideBlendIndex, shellHide);
            }

            bool basicAttackLanded = ConsumeLeiHengBasicAttackLanded(unit, rollbackEvents, ref lv.PrevAttackCooldown, ref lv.SeenAttackLandTick);
            bool acting = false;
            bool dashOrComboAfterimageActive = false;

            // 2. Phase-locked 3-slash animation during LeiHengE cast + AfterHit1 + Hit3Coil
            var le = LeiHengE.Of(unit);
            if (le != null && unit.IsAlive && !Simulation.IsEffectivelyStunned(unit))
            {
                if (unit.Casting == le)
                {
                    acting = true;
                    SampleLeiHengClipAt(e, "skill_2", Mathf.Lerp(0f, 19f, Mathf.Clamp01(le.CastFraction(unit))) / 30f);
                }
                else if (le.Stage == LeiHengEStage.AfterHit1)
                {
                    acting = true;
                    float p1 = Mathf.Clamp01(1f - le.StageRemaining / Mathf.Max(0.01f, le.Hit1Interval));
                    SampleLeiHengClipAt(e, "skill_2", Mathf.Lerp(19f, 34f, p1) / 30f);
                }
                else if (le.Stage == LeiHengEStage.Hit3Coil)
                {
                    acting = true;
                    float p2 = Mathf.Clamp01(1f - le.StageRemaining / Mathf.Max(0.01f, le.Hit3Coil));
                    SampleLeiHengClipAt(e, "skill_2", Mathf.Lerp(34f, 56f, p2) / 30f);
                }
            }

            // 3. Phase-locked animation during LeiHengR cast (skill_3 f0..17) & parabolic leap (tanglecleaver f11..27)
            var lr = LeiHengR.Of(unit);
            if (lr != null && unit.IsAlive && !unit.IsStunned)
            {
                if (unit.Casting == lr)
                {
                    acting = true;
                    SampleLeiHengClipAt(e, "skill_3", Mathf.Lerp(0f, 17f, Mathf.Clamp01(lr.CastFraction(unit))) / 30f);
                }
                else if (lr.Leaping && unit.Dash != null && unit.Dash.Params.Duration > 1e-4f)
                {
                    acting = true;
                    float p = Mathf.Clamp01(unit.Dash.Elapsed / unit.Dash.Params.Duration);
                    float fIdx = p < 0.70f ? Mathf.Lerp(11f, 20f, p / 0.70f) : Mathf.Lerp(20f, 27f, (p - 0.70f) / 0.30f);
                    SampleLeiHengClipAt(e, "tanglecleaver", fIdx / 30f);
                }
            }

            // 4. Q/W charge crouch & piercing rush + T jet dash
            if (unit.IsAlive && !Simulation.IsEffectivelyStunned(unit))
            {
                if (unit.Casting is LeiHengSlashDashBase sdCast)
                {
                    acting = true;
                    float cf = Mathf.Clamp01(sdCast.CastFraction(unit));
                    if (sdCast.ActiveCastMode == LeiHengSlashCastMode.ChargeDash)
                        SampleLeiHengClipAt(e, "skill_3", Mathf.Lerp(0f, 17f, cf) / 30f);
                    else
                        SampleLeiHengClipAt(e, "skill_1_q1", Mathf.Lerp(0f, 10f, cf) / 30f);
                }
                else if (unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                    && unit.Abilities[unit.Dash.AbilityIndex] is LeiHengSlashDashBase sdDash && unit.Dash.Params.Duration > 1e-4f)
                {
                    acting = true;
                    float sampleSec = Mathf.Lerp(18f, 31f, Mathf.Clamp01(unit.Dash.Elapsed / unit.Dash.Params.Duration)) / 30f;
                    SampleLeiHengClipAt(e, "skill_3", sampleSec);
                    if (StepLeiHengDashAfterimage(e, lv, entryIndex, unit, hidden, "skill_3", sampleSec, sdDash.ActiveDashAmmo))
                        dashOrComboAfterimageActive = true;
                }
                else if (unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                    && unit.Abilities[unit.Dash.AbilityIndex] is LeiHengT tDash && unit.Dash.Params.Duration > 1e-4f)
                {
                    acting = true;
                    float sampleSec = Mathf.Lerp(21f, 28f, Mathf.Clamp01(unit.Dash.Elapsed / unit.Dash.Params.Duration)) / 30f;
                    SampleLeiHengClipAt(e, "skill_3", sampleSec);
                    if (StepLeiHengDashAfterimage(e, lv, entryIndex, unit, hidden, "skill_3", sampleSec, tDash.ActiveDashAmmo))
                        dashOrComboAfterimageActive = true;
                }
            }

            // 5. G Combo 6-coin staging + cinematic camera + afterimages
            var gc = LeiHengCombo.Of(unit);
            bool isComboParticipant = IsLeiHengComboLocalParticipant(unit, gc, viewer);
            if (gc != null)
            {
                if (unit.IsAlive && unit.Casting == gc)
                {
                    acting = true;
                    lv.ComboCamSide = 0;
                    SampleLeiHengClipAt(e, "skill_3", Mathf.Lerp(0f, 17f, Mathf.Clamp01(gc.CastFraction(unit))) / 30f);
                }
                else if (gc.Active && unit.IsAlive)
                {
                    acting = true;
                    float p = gc.StageProgress;
                    ResolveLeiHengComboPose(gc, p, out string clipName, out float frameIdx, out bool emitAfterimage);
                    float sampleSec = frameIdx / 30f;
                    SampleLeiHengClipAt(e, clipName, sampleSec);

                    if (emitAfterimage)
                    {
                        dashOrComboAfterimageActive = true;
                        if (!hidden && !wasWorldPaused)
                        {
                            float interval = gc.Stage == LeiHengComboStage.FlurryPass ? 0.032f
                                : (gc.Stage == LeiHengComboStage.AerialBlitz ? (p >= 0.62f ? 0.016f : 0.026f) : 0.044f);
                            lv.AfterimageAccum += frameDt * unit.TimeScale;
                            if (lv.AfterimageAccum >= interval)
                            {
                                lv.AfterimageAccum = 0f;
                                var prefab = e.ModelPrefab != null ? e.ModelPrefab : ResolveHeroPrefab(Loadouts.LeiHeng);
                                SpawnAfterimage(prefab, e.Transform.position, e.Transform.rotation, clipName, sampleSec,
                                    entryIndex, unit.TimeScale, animRate: 0f, freezeDuration: 0.08f, startAlpha: 0.56f,
                                    fadeDuration: 0.30f, tint: new Color(0.95f, 0.20f, 0.42f, 1f), glow: new Color(2.4f, 0.28f, 0.65f, 1f));
                            }
                        }
                    }
                    var podiumWorld = boundClient?.World ?? drawnWorld;
                    bool suppressComboCam = net != null && (net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch
                        || (podiumWorld != null && podiumWorld.Rounds.Enabled && podiumWorld.Rounds.MatchEnded)
                        || (net.CanPreview && net.PreviewPodium));
                    if (gc.Stage >= LeiHengComboStage.FlurryPass && isComboParticipant && !suppressComboCam)
                        QueueLeiHengComboCamera(e, lv, gc, drawnWorld);
                }
                else lv.ComboCamSide = 0;

                StepLeiHengComboFx(e, entryIndex, drawnWorld, unit, lv, gc, localOwned, isComboParticipant, hidden);
            }

            // 6. Crimson speed afterimages at >= 10 Inner Strength stacks during dashes (skipped if dash/combo already emitted)
            if (!dashOrComboAfterimageActive && !hidden && !wasWorldPaused && unit.IsAlive
                && (LeiHengInnerStrengthModifier.Of(unit)?.Stacks ?? 0) >= 10 && unit.Dash != null)
            {
                lv.AfterimageAccum += frameDt * unit.TimeScale;
                if (lv.AfterimageAccum >= 0.055f && e.Clip != null && e.Animation != null && e.Animation[e.Clip] != null)
                {
                    lv.AfterimageAccum = 0f;
                    var prefab = e.ModelPrefab != null ? e.ModelPrefab : ResolveHeroPrefab(Loadouts.LeiHeng);
                    SpawnAfterimage(prefab, e.Transform.position, e.Transform.rotation, e.Clip, e.Animation[e.Clip].time,
                        entryIndex, unit.TimeScale, animRate: 0f, freezeDuration: 0.05f, startAlpha: 0.45f,
                        fadeDuration: 0.24f, tint: new Color(0.92f, 0.30f, 0.22f, 1f));
                }
            }

            StepLeiHengFxUpdate(e, entryIndex, drawnWorld, unit, lv, basicAttackLanded, hidden);
            PushLeiHengGroundIndicators(e, drawnWorld, unit, lr, hidden, viewer);
            PushLeiHengComboGroundIndicator(drawnWorld, unit, gc, hidden, viewer);
            StepLeiHengAudio(e, drawnWorld, unit, lv, isComboParticipant, basicAttackLanded, hidden);
            return acting;
        }

        static void ResolveLeiHengComboPose(LeiHengCombo gc, float p, out string clipName, out float frameIdx, out bool emitAfterimage)
        {
            clipName = "skill_3";
            emitAfterimage = false;
            switch (gc.Stage)
            {
                case LeiHengComboStage.Rush:
                    frameIdx = Mathf.Lerp(18f, 31f, p);
                    emitAfterimage = true;
                    break;
                case LeiHengComboStage.FlurryPause:
                    if (gc.PassIndex == 4) { clipName = "skill_2"; frameIdx = Mathf.Lerp(26f, 34f, p); }
                    else
                    {
                        frameIdx = gc.PassIndex switch
                        {
                            0 => Mathf.Lerp(32f, 44f, p),
                            1 => Mathf.Lerp(55f, 59f, p),
                            2 => Mathf.Lerp(76f, 92f, p),
                            _ => Mathf.Lerp(112f, 129f, p),
                        };
                    }
                    break;
                case LeiHengComboStage.FlurryPass:
                    if (gc.PassIndex == 0)
                    {
                        frameIdx = p < 0.28f ? Mathf.Lerp(45f, 49f, p / 0.28f) : Mathf.Lerp(49f, 54f, (p - 0.28f) / 0.72f);
                        emitAfterimage = p <= 0.28f;
                    }
                    else if (gc.PassIndex == 1)
                    {
                        frameIdx = p < 0.32f ? Mathf.Lerp(60f, 67f, p / 0.32f) : Mathf.Lerp(67f, 75f, (p - 0.32f) / 0.68f);
                        emitAfterimage = p <= 0.32f;
                    }
                    else if (gc.PassIndex == 2)
                    {
                        frameIdx = p < 0.33f ? Mathf.Lerp(93f, 102f, p / 0.33f) : Mathf.Lerp(102f, 111f, (p - 0.33f) / 0.67f);
                        emitAfterimage = p <= 0.33f;
                    }
                    else if (gc.PassIndex == 3)
                    {
                        frameIdx = p < 0.33f ? Mathf.Lerp(130f, 140f, p / 0.33f) : Mathf.Lerp(140f, 149f, (p - 0.33f) / 0.67f);
                        emitAfterimage = p <= 0.33f;
                    }
                    else
                    {
                        clipName = "skill_2";
                        frameIdx = p < 0.42f ? Mathf.Lerp(34f, 41f, p / 0.42f) : Mathf.Lerp(41f, 44f, (p - 0.42f) / 0.58f);
                        emitAfterimage = p <= 0.44f;
                    }
                    break;
                case LeiHengComboStage.ReIgnite:
                    frameIdx = Mathf.Lerp(0f, 17f, p);
                    break;
                case LeiHengComboStage.AerialBlitz:
                    clipName = "tanglecleaver";
                    frameIdx = p < 0.62f ? Mathf.Lerp(11f, 20f, p / 0.62f) : Mathf.Lerp(20f, 27f, (p - 0.62f) / 0.38f);
                    emitAfterimage = true;
                    break;
                case LeiHengComboStage.FinisherHold:
                    clipName = "tanglecleaver";
                    frameIdx = p < 0.65f ? Mathf.Lerp(27f, 42f, p / 0.65f) : Mathf.Lerp(42f, 55f, (p - 0.65f) / 0.35f);
                    break;
                default:
                    frameIdx = 18f;
                    break;
            }
        }

        static void PlayLeiHengActionClipAt(Entry e, Unit unit, string clip, float startSec, float duration,
            float rate, float playOutRate, bool ignoresStun, bool ignoresInterrupt)
        {
            if (e?.Animation == null || e.Animation[clip] == null) return;
            var st = e.Animation[clip];
            float clampedTime = Mathf.Clamp(startSec, 0f, st.length);
            e.Clip = clip;
            e.ActionRemaining = duration;
            e.ActionBaseRate = rate;
            e.PlayOutRate = playOutRate;
            e.ActionIgnoresStun = ignoresStun;
            e.ActionIgnoresInterrupt = ignoresInterrupt;
            e.Bodygroups?.ApplyAt(st.clip, clampedTime);
            e.Animation.Stop();
            e.Animation.Play(clip);
            st.time = clampedTime;
            st.speed = rate * unit.TimeScale;
            e.Animation.Sample();
        }

        static void SampleLeiHengClipAt(Entry e, string clipName, float timeSec)
        {
            if (e.Animation == null || e.Animation[clipName] == null) return;
            var st = e.Animation[clipName];
            float clampedTime = Mathf.Clamp(timeSec, 0f, st.length);
            bool switching = e.Clip != clipName;
            e.Clip = clipName;
            ClearActionClip(e);
            e.ActionBaseRate = 0f;
            e.Bodygroups?.ApplyAt(st.clip, clampedTime);
            if (switching || !e.Animation.IsPlaying(clipName) || st.weight < 0.999f)
            {
                e.Animation.Stop();
                e.Animation.Play(clipName);
            }
            st.time = clampedTime;
            st.speed = 0f;
            e.Animation.Sample();
        }

        bool StepLeiHengDashAfterimage(Entry e, LeiHengLoadoutView lv, int entryIndex, Unit unit, bool hidden,
            string clipName, float sampleSec, LeiHengAmmoKind ammo)
        {
            if (ammo == LeiHengAmmoKind.None) return false;
            if (hidden || wasWorldPaused) return true;
            lv.AfterimageAccum += frameDt * unit.TimeScale;
            if (lv.AfterimageAccum < 0.045f) return true;
            lv.AfterimageAccum = 0f;
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : ResolveHeroPrefab(Loadouts.LeiHeng);
            SpawnAfterimage(prefab, e.Transform.position, e.Transform.rotation, clipName, sampleSec,
                entryIndex, unit.TimeScale, animRate: 0f, freezeDuration: 0.05f, startAlpha: 0.44f,
                fadeDuration: 0.22f, tint: ammo == LeiHengAmmoKind.Savage
                    ? new Color(0.98f, 0.22f, 0.52f, 1f) : new Color(0.98f, 0.56f, 0.16f, 1f));
            return true;
        }

        void UpdateLeiHengShinAndMang(Entry e, int entryIndex, Unit unit, LeiHengLoadoutView lv, Quaternion camRot)
        {
            bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                && e.Transform != null && e.Transform.gameObject.activeSelf;

            bool shinOn = aliveVisible && (LeiHengShinModifier.Of(unit) != null || ShinModifier.Of(unit) != null);
            StepShinAuraRig(ref lv.ShinRig, e, entryIndex, unit, shinOn);

            bool mangOn = aliveVisible && lv.WeaponBone != null
                && (MangModifier.Of(unit) != null || LeiHengCombo.Of(unit)?.Active == true || unit.Casting is LeiHengCombo);
            if (!mangOn)
            {
                HideLeiHengMang(lv);
                return;
            }

            if (lv.MangRig == null) lv.MangRig = CreateMangRingRig(unit.Id);
            var mRig = lv.MangRig;
            if (mRig == null || mRig.Root == null) return;
            if (mRig.BoundParent != lv.WeaponBone)
            {
                mRig.BoundParent = lv.WeaponBone;
                mRig.Root.transform.SetParent(lv.WeaponBone, false);
                mRig.Root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                mRig.Root.transform.localScale = Vector3.one;
            }
            if (!mRig.Visible) { mRig.Visible = true; mRig.Root.SetActive(true); }
            if (!wasWorldPaused && frameDt > 0f) mRig.Phase += frameDt * ResolveUnitClock(entryIndex);

            if (mRig.Rings.Length > 1 && mRig.Rings[1] != null && mRig.Rings[1].gameObject.activeSelf)
                mRig.Rings[1].gameObject.SetActive(false);

            var ringTr = mRig.Rings[0];
            if (!ringTr.gameObject.activeSelf) ringTr.gameObject.SetActive(true);
            float radius = 0.21f * (1f + 0.04f * Mathf.Sin(mRig.Phase * 4.2f));
            ringTr.localPosition = new Vector3(0f, 0.56f, 0f);
            ringTr.localRotation = Quaternion.Euler(3.5f * Mathf.Sin(mRig.Phase * 2.4f), 0f, 90f + 3.5f * Mathf.Cos(mRig.Phase * 2.1f));
            ringTr.localScale = Vector3.one * radius;

            block ??= new MaterialPropertyBlock();
            var renderers = mRig.RingRenderers[0];
            for (int l = 0; l < renderers.Length; l++)
            {
                block.Clear();
                block.SetFloat(MangPhaseId, mRig.Phase);
                block.SetFloat(MangIntensityId, MangShellBaseIntensities[l] * 1.25f);
                renderers[l].SetPropertyBlock(block);
            }
            var motes = mRig.Motes[0];
            for (int m = 0; m < motes.Length; m++)
            {
                float ang = mRig.MoteBaseAngles[m] + mRig.Phase * mRig.MoteSpeeds[m];
                float radial = mRig.MoteRadialOffsets[m] + 0.08f * Mathf.Sin(mRig.Phase * 3.1f + m);
                float axial = mRig.MoteAxialOffsets[m] + 0.07f * Mathf.Cos(mRig.Phase * 2.7f + m * 1.3f);
                motes[m].localPosition = new Vector3(axial, Mathf.Cos(ang) * radial, Mathf.Sin(ang) * radial);
                motes[m].rotation = camRot;
                float twinkle = 0.65f + 0.35f * Mathf.Sin(mRig.Phase * 6.5f + m * 2.1f);
                motes[m].localScale = Vector3.one * (mRig.MoteSizes[m] * twinkle / Mathf.Max(0.05f, radius));
            }
        }

        static void HideLeiHengMang(LeiHengLoadoutView lv)
        {
            if (lv?.MangRig == null || !lv.MangRig.Visible) return;
            lv.MangRig.Visible = false;
            if (lv.MangRig.Root != null) lv.MangRig.Root.SetActive(false);
        }
    }
}
