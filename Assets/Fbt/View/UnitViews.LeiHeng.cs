using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float LeiHengCombatIdleDuration = 7.0f;

        sealed class LeiHengLoadoutView : IUnitLoadoutView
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

            public long SeenBurstTick = -1;
            public long SeenEHitStepTick = -1;
            public long SeenRSlamTick = -1;
            public long SeenComboPassTick = -1;
            public long SeenComboReIgniteTick = -1;
            public long SeenComboFinisherTick = -1;
            public LeiHengComboStage SeenComboStage = LeiHengComboStage.None;
            public int ComboCamSide;
            public float AfterimageAccum;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                SeenBurstTick = LeiHengD.Of(unit)?.LastBurstTick ?? -1;
                SeenEHitStepTick = LeiHengE.Of(unit)?.LastHitStepTick ?? -1;
                SeenRSlamTick = LeiHengR.Of(unit)?.LastSlamTick ?? -1;
                var gc = LeiHengCombo.Of(unit);
                SeenComboPassTick = gc?.LastPassTick ?? -1;
                SeenComboReIgniteTick = gc?.LastReIgniteTick ?? -1;
                SeenComboFinisherTick = gc?.LastFinisherTick ?? -1;
                SeenComboStage = gc?.Stage ?? LeiHengComboStage.None;
                ComboCamSide = 0;
                AfterimageAccum = 0f;
                if (resetActive)
                {
                    HideLeiHengShin(this);
                    HideLeiHengMang(this);
                }
                MarkLeiHengFxSeen(this, unit, resetActive);
                MarkLeiHengComboFxSeen(this, unit);
                MarkLeiHengAudioSeen(this, unit);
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

            public void OnSimEvent(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool h)
            {
                if (ev.Kind == SimEventKind.DashEnd && (ev.DashEnd == DashEnd.Completed || ev.DashEnd == DashEnd.Duration)
                    && (uint)ev.AbilityIndex < (uint)u.Abilities.Count && u.Abilities[ev.AbilityIndex] is LeiHengWEvade
                    && u.IsAlive && !u.IsStunned && u.Casting == null && e.Animation != null && e.Animation["skill_3"] != null)
                {
                    // Latch crisp waist-height spinning counter-slash (skill_3 f61..f72) right as Winged Step finishes!
                    var st = e.Animation["skill_3"];
                    e.Clip = "skill_3";
                    e.ActionRemaining = 0.24f;
                    e.ActionBaseRate = 1.55f;
                    e.PlayOutRate = -1f;
                    e.Animation.Play("skill_3");
                    st.time = 61f / 30f;
                    st.speed = 1.55f * u.TimeScale;
                    e.Animation.Sample();
                }
                o.OnLeiHengFxSimEvent(e, this, u, in ev, own, h);
                o.OnLeiHengAudioSimEvent(e, this, u, in ev, h);
            }

            public bool SnapsTurn(Unit unit) =>
                (unit.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[dash.AbilityIndex] is LeiHengQ or LeiHengWEvade or LeiHengR or LeiHengBlastVault or LeiHengCombo)
                || unit.Casting is LeiHengQRecast or LeiHengE or LeiHengR or LeiHengCombo
                || LeiHengW.Of(unit)?.StanceActive == true
                || LeiHengE.Of(unit)?.Stage != LeiHengEStage.None
                || LeiHengCombo.Of(unit)?.Active == true;

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                CleanupLeiHengFx(this);
                CleanupLeiHengComboFx(this);
                CleanupLeiHengAudio(this);
                if (GunbladeSmr != null)
                {
                    if (CylinderBlendIndex >= 0) GunbladeSmr.SetBlendShapeWeight(CylinderBlendIndex, 0f);
                    if (Shell1HideBlendIndex >= 0) GunbladeSmr.SetBlendShapeWeight(Shell1HideBlendIndex, 0f);
                    if (Shell2HideBlendIndex >= 0) GunbladeSmr.SetBlendShapeWeight(Shell2HideBlendIndex, 0f);
                }
                if (ShinRig != null)
                {
                    if (ShinRig.Root != null) Destroy(ShinRig.Root);
                    ShinRig = null;
                }
                if (MangRig != null)
                {
                    if (MangRig.Root != null) Destroy(MangRig.Root);
                    MangRig = null;
                }
                GunbladeSmr = null;
                CylinderBlendIndex = -1;
                Shell1HideBlendIndex = -1;
                Shell2HideBlendIndex = -1;
                GunbladeSearched = false;
                WeaponBone = null;
                WeaponBoneSearched = false;
            }
        }

        internal static bool IsLeiHengInCombat(Simulation world, Unit unit)
        {
            if (world == null || unit == null || !unit.IsAlive) return false;
            if (unit.Casting != null || unit.Dash != null || unit.AttackSwingRemaining > 0f) return true;
            var d = LeiHengD.Of(unit);
            if (d != null && d.ShinActive) return true;
            if (LeiHengOverdriveModifier.Of(unit) != null) return true;
            if (LeiHengW.Of(unit)?.StanceActive == true) return true;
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
                    if (all[i].name == "Weapon_R")
                    {
                        lv.WeaponBone = all[i];
                        break;
                    }
                }
            }
        }

        bool ShowLeiHeng(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool rollbackEvents, bool localOwned, bool hidden, Unit viewer)
        {
            if (unit.Loadout != Loadouts.LeiHeng && LeiHengD.Of(unit) == null) return false;
            if (!(e.LoadoutView is LeiHengLoadoutView lv)) return false;

            ResolveLeiHengGunblade(e, lv);

            // 1. Live revolver shell eject + slam-shut cylinder spin during D Reload cast
            // (physical cylinder swing-out is driven directly by the Gunblade_Yoke bone in the reload clip!).
            if (lv.GunbladeSmr != null)
            {
                float cylSpin = 0f;
                float shellHide = 0f;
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
                if (lv.CylinderBlendIndex >= 0)
                    lv.GunbladeSmr.SetBlendShapeWeight(lv.CylinderBlendIndex, cylSpin);
                if (lv.Shell1HideBlendIndex >= 0)
                    lv.GunbladeSmr.SetBlendShapeWeight(lv.Shell1HideBlendIndex, shellHide);
                if (lv.Shell2HideBlendIndex >= 0)
                    lv.GunbladeSmr.SetBlendShapeWeight(lv.Shell2HideBlendIndex, shellHide);
            }

            // 2. Tremor Burst / Tremor - Scorch callout & blast VFX
            var d = LeiHengD.Of(unit);
            if (d != null && ConsumePredictedTick(d.LastBurstTick, rollbackEvents, ref lv.SeenBurstTick))
            {
                TriggerLeiHengTremorBurstFx(unit.Id, d.LastBurstTargetId, d.LastBurstWasScorch);
                PlayLeiHengTremorBurstAudio(unit.Id, d.LastBurstTargetId, d.LastBurstWasScorch, unit.TimeScale);
            }

            // 3. E (Triple Slash - Blast) Hit 2 & Hit 3 SFX/VFX + Hit 3 guillotine slam latch!
            var le = LeiHengE.Of(unit);
            if (le != null && ConsumePredictedTick(le.LastHitStepTick, rollbackEvents, ref lv.SeenEHitStepTick))
            {
                TriggerLeiHengESlashStepFx(e, lv, unit, le, localOwned, hidden);
                PlayLeiHengESlashStepAudio(e, lv, unit, le, hidden);
                if (le.LastSlashIndex >= 3 && e.Animation != null && e.Animation["skill_2"] != null)
                {
                    // Latch the crushing 2H overhead guillotine slam (f 56..65) and smooth recovery playout (f 65..73)!
                    var st = e.Animation["skill_2"];
                    e.Clip = "skill_2";
                    e.ActionRemaining = 0.28f;
                    e.ActionBaseRate = 1.20f;
                    e.PlayOutRate = 1.15f;
                    e.Animation.Play("skill_2");
                    st.time = 56f / 30f;
                    st.speed = 1.20f * unit.TimeScale;
                    e.Animation.Sample();
                }
            }

            // 4. R (Tanglecleaver) Hijikata-Q2 live leap arc sync + ground-splitting slam VFX
            var lr = LeiHengR.Of(unit);
            if (lr != null && ConsumePredictedTick(lr.LastSlamTick, rollbackEvents, ref lv.SeenRSlamTick) && !hidden)
            {
                TriggerLeiHengRSlamFx(e, lv, unit, lr, localOwned, hidden);
                PlayLeiHengRSlamAudio(e, lv, unit, lr, hidden);
                // Immediately latch post-landing deep crater freeze (f 27..42 = 0.50s hang!) & heavy pull-out recovery (f 43..55)!
                if (e.Animation != null && e.Animation["tanglecleaver"] != null)
                {
                    var st = e.Animation["tanglecleaver"];
                    e.Clip = "tanglecleaver";
                    e.ActionRemaining = 0.65f;
                    e.ActionBaseRate = 1.0f;
                    e.PlayOutRate = 1.0f;
                    e.Animation.Play("tanglecleaver");
                    st.time = 27f / 30f;
                    st.speed = 1.0f * unit.TimeScale;
                    e.Animation.Sample();
                }
            }

            bool acting = false;

            // Live phase-locked 3-slash animation during LeiHengE cast + AfterHit1 + Hit3Coil so ALL 3 slashes
            // (Ignition crouch -> Slash 1 forehand -> Slash 2 rising backhand -> Slash 3 2H guillotine) play in exact sync!
            if (le != null && unit.IsAlive && !unit.IsStunned)
            {
                if (unit.Casting == le)
                {
                    acting = true;
                    float cf = Mathf.Clamp01(le.CastFraction(unit));
                    SampleLeiHengClipAt(e, "skill_2", Mathf.Lerp(0f, 19f, cf) / 30f);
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

            // Live Hijikata-Q2 animation phase lock during LeiHengR cast & parabolic leap so the top-to-bottom cleave
            // crashes into the earth on the EXACT frame he lands regardless of leap distance!
            if (lr != null && unit.IsAlive && !unit.IsStunned)
            {
                if (unit.Casting == lr)
                {
                    acting = true;
                    float cf = Mathf.Clamp01(lr.CastFraction(unit));
                    SampleLeiHengClipAt(e, "tanglecleaver", Mathf.Lerp(0f, 11f / 30f, cf));
                }
                else if (lr.Leaping && unit.Dash != null && unit.Dash.Params.Duration > 1e-4f)
                {
                    acting = true;
                    float p = Mathf.Clamp01(unit.Dash.Elapsed / unit.Dash.Params.Duration);
                    // First 70% of leap = suspended mid-air guillotine cock (f 11..20); final 30% = crushing downward cleave (f 20..27)!
                    float fIdx = p < 0.70f
                        ? Mathf.Lerp(11f, 20f, p / 0.70f)
                        : Mathf.Lerp(20f, 27f, (p - 0.70f) / 0.30f);
                    SampleLeiHengClipAt(e, "tanglecleaver", fIdx / 30f);
                }
            }

            // 5. W (Capo's Guard) directional shield hold + hex shield visual
            var lw = LeiHengW.Of(unit);
            if (lw != null && lw.StanceActive && unit.IsAlive && !unit.IsStunned)
            {
                acting = true;
                SampleLeiHengClipAt(e, "guard", 0.32f);
            }

            // 6. G Combo (Savage Tigerslayer's Perfected Flurry of Blades) heavy 6-coin staging + cinematic camera + afterimages + lethal decapitation!
            var gc = LeiHengCombo.Of(unit);
            if (gc != null)
            {
                bool isComboParticipant = viewer != null
                    && (viewer.Id == unit.Id || viewer.Id == gc.VictimId || viewer.Id == gc.LastFinisherVictimId);

                if (ConsumePredictedTick(gc.LastPassTick, rollbackEvents, ref lv.SeenComboPassTick))
                {
                    TriggerLeiHengComboPassFx(e, lv, unit, gc, localOwned, isComboParticipant, hidden);
                    PlayLeiHengComboPassAudio(e, lv, unit, gc, isComboParticipant, hidden);
                }
                if (ConsumePredictedTick(gc.LastReIgniteTick, rollbackEvents, ref lv.SeenComboReIgniteTick))
                {
                    TriggerLeiHengComboReIgniteFx(e, lv, unit, gc, hidden);
                    PlayLeiHengComboReIgniteAudio(e, lv, unit, isComboParticipant, hidden);
                }
                if (ConsumePredictedTick(gc.LastFinisherTick, rollbackEvents, ref lv.SeenComboFinisherTick))
                {
                    TriggerLeiHengComboFinisherFx(e, lv, unit, gc, localOwned, isComboParticipant, hidden);
                    PlayLeiHengComboFinisherAudio(e, lv, unit, gc, isComboParticipant, hidden);
                    int vid = gc.LastFinisherVictimId;
                    if (gc.LastFinisherLethal && (uint)vid < (uint)entries.Count)
                    {
                        var victimUnit = drawnWorld.GetUnit(vid);
                        if (victimUnit != null && entries[vid] != null && !entries[vid].HiddenByFog)
                            TriggerVerticalBisection(entries[vid], victimUnit, e.Transform.forward);
                    }
                }

                if (unit.IsAlive && unit.Casting == gc)
                {
                    acting = true;
                    lv.ComboCamSide = 0;
                    float cf = Mathf.Clamp01(gc.CastFraction(unit));
                    SampleLeiHengClipAt(e, "skill_3", Mathf.Lerp(0f, 17f, cf) / 30f);
                }
                else if (gc.Active && unit.IsAlive)
                {
                    acting = true;
                    float p = gc.StageProgress;
                    float frameIdx;
                    bool emitAfterimage = false;
                    switch (gc.Stage)
                    {
                        case LeiHengComboStage.Rush:
                            frameIdx = Mathf.Lerp(18f, 31f, p);
                            emitAfterimage = true;
                            break;
                        case LeiHengComboStage.FlurryPause:
                            frameIdx = gc.PassIndex switch
                            {
                                0 => Mathf.Lerp(32f, 44f, p),   // Coin 1: 1H high overhead Mang raise
                                1 => Mathf.Lerp(55f, 59f, p),   // Coin 2: low thruster coil
                                2 => Mathf.Lerp(76f, 92f, p),   // Coin 3: calm over-the-shoulder poise
                                3 => Mathf.Lerp(112f, 129f, p), // Coin 4: ultra-low sprinter crouch
                                _ => Mathf.Lerp(150f, 153f, p), // Coin 5: tight coil
                            };
                            break;
                        case LeiHengComboStage.FlurryPass:
                            // Snappy strike frames during active dash window, then frozen strike follow-through hold!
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
                                frameIdx = p < 0.16f ? Mathf.Lerp(154f, 158f, p / 0.16f)
                                    : p < 0.42f ? Mathf.Lerp(158f, 165f, (p - 0.16f) / 0.26f)
                                    : p < 0.68f ? Mathf.Lerp(166f, 174f, (p - 0.42f) / 0.26f)
                                    : Mathf.Lerp(174f, 181f, (p - 0.68f) / 0.32f);
                                emitAfterimage = p <= 0.16f || (p >= 0.42f && p <= 0.68f);
                            }
                            break;
                        case LeiHengComboStage.ReIgnite:
                            frameIdx = Mathf.Lerp(182f, 203f, p);
                            break;
                        case LeiHengComboStage.AerialBlitz:
                            // Sweeping horizontal torpedo arc (f204..211) -> overhead meteor whip (f211..216) -> guillotine plunge (f216..221)!
                            frameIdx = p < 0.46f
                                ? Mathf.Lerp(204f, 211f, p / 0.46f)
                                : p < 0.72f
                                    ? Mathf.Lerp(211f, 216f, (p - 0.46f) / 0.26f)
                                    : Mathf.Lerp(216f, 221f, (p - 0.72f) / 0.28f);
                            emitAfterimage = true;
                            break;
                        case LeiHengComboStage.FinisherHold:
                            // First 75% frozen crater hang (f 222..233), final 25% crisp Capo stand-up (f 233..239)!
                            frameIdx = p < 0.75f
                                ? Mathf.Lerp(222f, 233f, p / 0.75f)
                                : Mathf.Lerp(233f, 239f, (p - 0.75f) / 0.25f);
                            break;
                        default:
                            frameIdx = 18f;
                            break;
                    }
                    float sampleSec = frameIdx / 30f;
                    SampleLeiHengClipAt(e, "skill_3", sampleSec);

                    if (!hidden && !wasWorldPaused && emitAfterimage)
                    {
                        float interval = gc.Stage == LeiHengComboStage.FlurryPass ? 0.032f : 0.048f;
                        lv.AfterimageAccum += frameDt * unit.TimeScale;
                        if (lv.AfterimageAccum >= interval)
                        {
                            lv.AfterimageAccum = 0f;
                            var prefab = e.ModelPrefab != null ? e.ModelPrefab : ResolveHeroPrefab(Loadouts.LeiHeng);
                            SpawnAfterimage(prefab, e.Transform.position, e.Transform.rotation, "skill_3", sampleSec,
                                entryIndex, unit.TimeScale, animRate: 0f, freezeDuration: 0.08f, startAlpha: 0.56f,
                                fadeDuration: 0.30f, tint: new Color(0.95f, 0.22f, 0.24f, 1f), glow: new Color(2.2f, 0.45f, 0.18f, 1f));
                        }
                    }

                    if (gc.Stage >= LeiHengComboStage.FlurryPass && isComboParticipant)
                    {
                        QueueLeiHengComboCamera(e, lv, gc, drawnWorld);
                    }
                }
                else
                {
                    lv.ComboCamSide = 0;
                }
                lv.SeenComboStage = gc.Stage;
                StepLeiHengComboFx(e, entryIndex, drawnWorld, unit, lv, gc, localOwned, isComboParticipant, hidden);
            }

            // 7. Crimson speed afterimages during F Overdrive dash/sprint
            if (!hidden && !wasWorldPaused && unit.IsAlive && LeiHengOverdriveModifier.Of(unit) != null && unit.Dash != null)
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

            // 8. Live Shin (心) aura & single-ring Combo Mang (望) on Weapon_R!
            UpdateLeiHengShinAndMang(e, entryIndex, unit, lv, hidden);
            StepLeiHengFxUpdate(e, entryIndex, drawnWorld, unit, lv, localOwned, hidden);
            bool comboParticipant = gc != null && viewer != null && (viewer.Id == unit.Id || viewer.Id == gc.VictimId || viewer.Id == gc.LastFinisherVictimId);
            StepLeiHengAudio(e, drawnWorld, unit, lv, comboParticipant, hidden);

            return acting;
        }

        static void SampleLeiHengClipAt(Entry e, string clipName, float timeSec)
        {
            if (e.Animation == null || e.Animation[clipName] == null) return;
            var st = e.Animation[clipName];
            e.Clip = clipName;
            e.ActionRemaining = 0.05f;
            e.PlayOutRate = -1f;
            if (!e.Animation.IsPlaying(clipName)) e.Animation.Play(clipName);
            st.time = Mathf.Clamp(timeSec, 0f, st.length);
            st.speed = 0f;
            e.Animation.Sample();
        }

        void QueueLeiHengComboCamera(Entry casterEntry, LeiHengLoadoutView lv, LeiHengCombo gc, Simulation drawnWorld)
        {
            var victimPos = WorldScale.ToWorld(gc.VictimAnchor);
            var casterPos = casterEntry?.Transform != null ? casterEntry.Transform.position : victimPos;
            var lineDir = new Vector3(gc.RushDirection.X, 0f, gc.RushDirection.Y);
            if (lineDir.sqrMagnitude < 1e-4f) lineDir = Vector3.right;
            else lineDir.Normalize();

            var rightSide = new Vector3(-lineDir.z, 0f, lineDir.x);

            // Pick the cleanest unobstructed side once per combo capture so the camera never flips mid-combo.
            if (lv.ComboCamSide == 0)
            {
                var cam = Camera.main;
                Vector3 camVec = cam != null ? (cam.transform.position - victimPos) : new Vector3(0f, 0f, -1f);
                camVec.y = 0f;
                int preferred = Vector3.Dot(rightSide, camVec) >= 0f ? 1 : -1;

                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
                {
                    float prefClear = MeasureNavClearance(drawnWorld.Nav, gc.VictimAnchor, rightSide * preferred, 980f);
                    float altClear = MeasureNavClearance(drawnWorld.Nav, gc.VictimAnchor, rightSide * -preferred, 980f);
                    lv.ComboCamSide = (altClear > prefClear + 220f && prefClear < 650f) ? -preferred : preferred;
                }
                else
                {
                    lv.ComboCamSide = preferred;
                }
            }

            Vector3 sideDir = rightSide * lv.ComboCamSide;
            float maxClearMeters = 12.2f;
            if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
            {
                float navClear = MeasureNavClearance(drawnWorld.Nav, gc.VictimAnchor, sideDir, 1220f) * WorldScale.MetersPerUnit;
                maxClearMeters = Mathf.Clamp(navClear - 0.6f, 4.8f, 12.2f);
            }

            float sideDist, height, alongOffset, casterWeight, lookHeight, smoothRate;
            float p = gc.StageProgress;
            switch (gc.Stage)
            {
                case LeiHengComboStage.FlurryPause:
                    casterWeight = gc.PassIndex == 0 ? 0.45f : (gc.PassIndex == 2 || gc.PassIndex == 3 ? 0.65f : 0.35f);
                    sideDist = Mathf.Min(gc.PassIndex == 2 || gc.PassIndex == 3 ? 7.6f : 8.6f, maxClearMeters);
                    height = gc.PassIndex == 3 ? 1.55f : 1.85f;
                    alongOffset = 0f;
                    lookHeight = gc.PassIndex == 3 ? 0.96f : 1.22f;
                    smoothRate = 11f;
                    break;

                case LeiHengComboStage.FlurryPass:
                    // Wide low dramatic side profile framing active pass-through corridors (+/-5.4 m, Coin 5 to 7.4 m).
                    casterWeight = gc.PassIndex == 0 ? 0.38f : 0.24f;
                    sideDist = Mathf.Min(gc.PassIndex == 0 ? 8.8f : 11.4f, maxClearMeters);
                    height = 2.15f;
                    alongOffset = 0f;
                    lookHeight = 1.20f;
                    smoothRate = 13f;
                    break;

                case LeiHengComboStage.ReIgnite:
                {
                    // Iconic close zoom-in on ultra-low sprinter crouch igniting Mang & roaring Tigermark vents!
                    float zoom = Mathf.SmoothStep(0f, 1f, p);
                    casterWeight = Mathf.Lerp(0.75f, 0.94f, zoom);
                    sideDist = Mathf.Min(Mathf.Lerp(6.4f, 4.2f, zoom), maxClearMeters);
                    height = Mathf.Lerp(1.42f, 1.08f, zoom);
                    var toVictim = victimPos - casterPos;
                    toVictim.y = 0f;
                    float frontSign = Vector3.Dot(toVictim, lineDir) >= 0f ? 1f : -1f;
                    alongOffset = frontSign * 1.15f;
                    lookHeight = 0.88f;
                    smoothRate = 10f;
                    break;
                }

                case LeiHengComboStage.AerialBlitz:
                    // Wide rock-steady side shot framing the full 6.25 m forward parabolic leap arc from takeoff to front-of-victim slam!
                    casterWeight = Mathf.Lerp(0.42f, 0.34f, p);
                    sideDist = Mathf.Min(11.8f, maxClearMeters);
                    height = 2.05f;
                    alongOffset = 0f;
                    lookHeight = 1.35f + 0.65f * Mathf.Sin(p * Mathf.PI);
                    smoothRate = 12f;
                    break;

                case LeiHengComboStage.FinisherHold:
                default:
                    casterWeight = 0.42f;
                    sideDist = Mathf.Min(8.2f, maxClearMeters);
                    height = 1.72f;
                    alongOffset = 0f;
                    lookHeight = 1.15f;
                    smoothRate = 9f;
                    break;
            }

            Vector3 flatAnchor = Vector3.Lerp(victimPos, new Vector3(casterPos.x, victimPos.y, casterPos.z), casterWeight);
            Vector3 desiredXZ = flatAnchor + sideDir * sideDist + lineDir * alongOffset;
            float camGround = WorldScale.GroundY(desiredXZ.x, desiredXZ.z);
            float baseY = Mathf.Max(flatAnchor.y, camGround);
            var camPos = new Vector3(desiredXZ.x, baseY + height, desiredXZ.z);
            var lookTarget = new Vector3(flatAnchor.x, flatAnchor.y + lookHeight, flatAnchor.z);
            QueueSideComboCamera(camPos, lookTarget, smoothRate);
        }

        void UpdateLeiHengShinAndMang(Entry e, int entryIndex, Unit unit, LeiHengLoadoutView lv, bool hidden)
        {
            bool aliveVisible = unit != null && unit.IsAlive && !hidden && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                && e.Transform != null && e.Transform.gameObject.activeSelf;

            // Shin (心) flowing body & ground aura
            bool shinOn = aliveVisible && ShinModifier.Of(unit) != null;
            if (!shinOn)
            {
                HideLeiHengShin(lv);
            }
            else
            {
                if (lv.ShinRig == null) lv.ShinRig = CreateShinAuraRig(unit.Id, e.Transform);
                var sRig = lv.ShinRig;
                if (sRig != null && sRig.Root != null)
                {
                    if (sRig.Root.transform.parent != e.Transform)
                    {
                        sRig.Root.transform.SetParent(e.Transform, false);
                        sRig.Root.transform.localPosition = Vector3.zero;
                        sRig.Root.transform.localRotation = Quaternion.identity;
                        sRig.Root.transform.localScale = Vector3.one;
                    }
                    float clock = ResolveUnitClock(entryIndex);
                    if (!sRig.Visible)
                    {
                        sRig.Visible = true;
                        sRig.Root.SetActive(true);
                        for (int p = 0; p < sRig.Particles.Length; p++)
                        {
                            var ps = sRig.Particles[p];
                            if (ps == null) continue;
                            ps.Clear(true);
                            ps.Play(true);
                            ps.Simulate(0.45f, withChildren: true, restart: false, fixedTimeStep: false);
                            if (!wasWorldPaused) ps.Play(true);
                        }
                    }
                    if (!wasWorldPaused && frameDt > 0f)
                    {
                        sRig.Phase += frameDt * clock;
                        UpdateShinStreams(sRig);
                    }
                    block ??= new MaterialPropertyBlock();
                    block.Clear();
                    block.SetFloat(ShinPhaseId, sRig.Phase);
                    for (int s = 0; s < sRig.ShaderRenderers.Length; s++)
                        if (sRig.ShaderRenderers[s] != null) sRig.ShaderRenderers[s].SetPropertyBlock(block);
                }
            }

            // Single golden Mang (望) ring around Podao blade exclusively during G Combo!
            bool mangOn = aliveVisible && lv.WeaponBone != null
                && (MangModifier.Of(unit) != null || LeiHengCombo.Of(unit)?.Active == true || unit.Casting is LeiHengCombo);
            if (!mangOn)
            {
                HideLeiHengMang(lv);
            }
            else
            {
                if (lv.MangRig == null) lv.MangRig = CreateMangRingRig(unit.Id);
                var mRig = lv.MangRig;
                if (mRig != null && mRig.Root != null)
                {
                    if (mRig.BoundParent != lv.WeaponBone)
                    {
                        mRig.BoundParent = lv.WeaponBone;
                        mRig.Root.transform.SetParent(lv.WeaponBone, false);
                        mRig.Root.transform.localPosition = Vector3.zero;
                        mRig.Root.transform.localRotation = Quaternion.identity;
                        mRig.Root.transform.localScale = Vector3.one;
                    }
                    if (!mRig.Visible)
                    {
                        mRig.Visible = true;
                        mRig.Root.SetActive(true);
                    }
                    if (!wasWorldPaused && frameDt > 0f)
                        mRig.Phase += frameDt * ResolveUnitClock(entryIndex);

                    // Ring 0 active along +Y longitudinal axis of Weapon_R right above the revolver cylinder; Ring 1 always off!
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
                    var camRot = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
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
            }
        }

        static void HideLeiHengShin(LeiHengLoadoutView lv)
        {
            if (lv?.ShinRig == null || !lv.ShinRig.Visible) return;
            lv.ShinRig.Visible = false;
            if (lv.ShinRig.Particles != null)
                for (int p = 0; p < lv.ShinRig.Particles.Length; p++)
                    if (lv.ShinRig.Particles[p] != null)
                        lv.ShinRig.Particles[p].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (lv.ShinRig.Root != null) lv.ShinRig.Root.SetActive(false);
        }

        static void HideLeiHengMang(LeiHengLoadoutView lv)
        {
            if (lv?.MangRig == null || !lv.MangRig.Visible) return;
            lv.MangRig.Visible = false;
            if (lv.MangRig.Root != null) lv.MangRig.Root.SetActive(false);
        }
    }
}
