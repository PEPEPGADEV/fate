using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static void CopyMasterCounters(Entry from, Entry to)
        {
            to.SeenEventId = from.SeenEventId;
            to.SeenCast = from.SeenCast;
            to.SeenExecute = from.SeenExecute;
            to.SeenCastAbility = from.SeenCastAbility;
            to.SeenExecuteAbility = from.SeenExecuteAbility;
            to.SeenDashEnd = from.SeenDashEnd;
            to.SeenDashAbility = from.SeenDashAbility;
            to.SeenSealQPreview = from.SeenSealQPreview;
            to.SeenSealQArrival = from.SeenSealQArrival;
            to.SeenSealW = from.SeenSealW;
            to.SeenSealE = from.SeenSealE;
            to.SeenSealD = from.SeenSealD;
            to.SeenLenSummon = from.SeenLenSummon;
            to.SeenLenCatDash = from.SeenLenCatDash;
            to.SeenLenCatHit = from.SeenLenCatHit;
            to.SeenLenPause = from.SeenLenPause;
            to.SeenLenCarry = from.SeenLenCarry;
            to.SeenLenTrapHit = from.SeenLenTrapHit;
            to.SeenLenSwap = from.SeenLenSwap;
            to.Resync = false;
        }


        void ShowKiritsuguMark(Entry e, Unit unit, bool hidden)
        {
            bool marked = !hidden && unit.IsTargetable && KiritsuguBulletModifier.Of(unit) != null;
            if (marked)
            {
                var overhead = e.Transform.position + Vector3.up * (e.HeadHeight + 0.35f);
                if (e.KiritsuguMark == null || !e.KiritsuguMark.IsAlive)
                {
                    e.KiritsuguMark = VfxPlayer.Play(AbilityVisual.KiritsuguMarkEffect, overhead, Quaternion.identity);
                    e.KiritsuguMark?.BindClock(unit.Id);
                }
                if (e.KiritsuguMark != null)
                    e.KiritsuguMark.SetControlPoint(0, overhead, Quaternion.identity);
            }
            else if (e.KiritsuguMark != null)
            {
                if (hidden || !unit.IsAlive) e.KiritsuguMark.Destroy();
                else e.KiritsuguMark.Stop();
                e.KiritsuguMark = null;
            }
        }

        bool ShowMasterAndCompanions(Entry e, Simulation drawnWorld, Unit unit, bool localOwned, bool hidden, Unit viewer, float unitSpeed)
        {
            if (unit.Kind == UnitKind.Summon && unit.Loadout == Loadouts.HeraclesSummon)
                return ShowHeraclesSummon(e, drawnWorld, unit, localOwned, hidden);
            if (unit.Kind == UnitKind.Decoy && unit.Loadout == Loadouts.HeroDecoy)
                return ShowHeroDecoy(e, drawnWorld, unit, hidden, unitSpeed);
            if (unit.Kind != UnitKind.Master) return false;

            var hero = drawnWorld.GetHero(unit);
            var heroEntry = hero != null && hero.Id >= 0 && hero.Id < entries.Count ? entries[hero.Id] : null;
            bool heroVisible = heroEntry != null && !heroEntry.HiddenByInvisibility && heroEntry.Transform.gameObject.activeSelf;

            // Common Command Seals (Q, W, E, D)
            if (SealDelayedTeleport.Of(unit) is SealDelayedTeleport sq)
            {
                if (sq.PreviewEvent < e.SeenSealQPreview) e.SeenSealQPreview = sq.PreviewEvent;
                if (sq.ArrivalEvent < e.SeenSealQArrival) e.SeenSealQArrival = sq.ArrivalEvent;
                bool allyView = viewer != null && unit.Team == viewer.Team;
                if (sq.PreviewEvent > e.SeenSealQPreview)
                {
                    e.SeenSealQPreview = sq.PreviewEvent;
                    e.SealQPreview?.Destroy();
                    e.SealQPreview = null;
                    if (allyView && sq.PendingRemaining > 0f && heroEntry != null)
                    {
                        var dest = WorldScale.ToWorld(sq.Destination);
                        var fwd = new Vector3(sq.PreviewFacing.X, 0f, sq.PreviewFacing.Y);
                        var rot = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd) : Quaternion.identity;
                        var fx = VfxPlayer.Play(AbilityVisual.SealQPreviewEffect, dest, rot);
                        if (fx != null)
                        {
                            fx.BindClock(hero.Id);
                            BindParticleModel(fx, heroEntry);
                            fx.SetControlPoint(0, dest, rot);
                            fx.SetControlPoint(1, dest, rot);
                            VfxPlayer.SetControlPointValue(fx, 2, Vector3.one * 255f);
                            VfxPlayer.SetControlPointValue(fx, 4, new Vector3(1f, 0f, 0f));
                            fx.SetControlPoint(5, dest, rot);
                            e.SealQPreview = fx;
                        }
                    }
                }
                if (sq.PendingRemaining <= 0f && e.SealQPreview != null)
                {
                    e.SealQPreview.Stop();
                    e.SealQPreview = null;
                }
                if (sq.ArrivalEvent > e.SeenSealQArrival)
                {
                    e.SeenSealQArrival = sq.ArrivalEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.SealQWEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
            }

            if (SealShortTeleport.Of(unit) is SealShortTeleport sw)
            {
                if (sw.TeleportEvent < e.SeenSealW) e.SeenSealW = sw.TeleportEvent;
                if (sw.TeleportEvent > e.SeenSealW)
                {
                    e.SeenSealW = sw.TeleportEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.SealQWEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
            }

            if (SealRecoveryBurst.Of(unit) is SealRecoveryBurst se)
            {
                if (se.BurstEvent < e.SeenSealE) e.SeenSealE = se.BurstEvent;
                if (se.BurstEvent > e.SeenSealE)
                {
                    e.SeenSealE = se.BurstEvent;
                    if (heroVisible)
                    {
                        PlaySound(heroEntry, "Masters/e_seal");
                        SpawnTimed(AbilityVisual.SealEEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                    }
                }
            }

            if (SealProtection.Of(unit) is SealProtection sd)
            {
                if (sd.ProtectEvent < e.SeenSealD) e.SeenSealD = sd.ProtectEvent;
                if (sd.ProtectEvent > e.SeenSealD)
                {
                    e.SeenSealD = sd.ProtectEvent;
                    if (heroVisible)
                    {
                        var hitAt = heroEntry.HitLocation != null ? heroEntry.HitLocation : heroEntry.Transform;
                        var fx = SpawnTimed(AbilityVisual.SealDEffect, hero, hero.Id, hitAt, 2f, hitAt.position, hitAt.rotation, boneAttachment: heroEntry.HitLocation != null);
                        fx?.SetControlPoint(1, hitAt.position, hitAt.rotation);
                    }
                }
            }

            // Kiritsugu
            if (KiritsuguShot.Of(unit) is KiritsuguShot ks)
            {
                if (ks.DashEvent < e.SeenKiritsuguDash) e.SeenKiritsuguDash = ks.DashEvent;
                if (ks.ShotEvent < e.SeenKiritsuguShot) e.SeenKiritsuguShot = ks.ShotEvent;
                if (ks.HitEvent < e.SeenKiritsuguHit) e.SeenKiritsuguHit = ks.HitEvent;

                if (ks.DashEvent > e.SeenKiritsuguDash)
                {
                    e.SeenKiritsuguDash = ks.DashEvent;
                    if (!hidden)
                    {
                        // kiritsugu_f.lua KIRITSUGU_DASH_HIDE_SOURCE: hide caster mesh 0.03s so the afterimage trail leads his arrival.
                        e.KiritsuguHideRemaining = 0.03f;
                        PlaySound(e, "Masters/kiritsugu_f");
                        var dashFx = SpawnTimed(AbilityVisual.KiritsuguDashEffect, unit, unit.Id, e.Transform, 1.0f, e.Transform.position, e.Transform.rotation, followDashClock: true);
                        if (dashFx != null)
                        {
                            BindParticleModel(dashFx, e);
                            dashFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                            dashFx.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        }
                        if (!ks.IsAmbush) PlayFromStart(e, "spell_5", (1.33f / 1.1f) * unit.TimeScale, unit.TimeScale);
                        else PlayFromStart(e, "spell_7", 0f, unit.TimeScale);
                    }
                }
                if (ks.ShotEvent > e.SeenKiritsuguShot)
                {
                    e.SeenKiritsuguShot = ks.ShotEvent;
                    if (!hidden)
                    {
                        var gun = e.Gun != null ? e.Gun : e.Transform;
                        var flash = SpawnTimed(AbilityVisual.KiritsuguBulletStartEffect, unit, unit.Id, gun, 0.8f, gun.position, e.Transform.rotation, boneAttachment: e.Gun != null);
                        flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        if (e.Clip == "spell_7" && e.Animation?["spell_7"] is AnimationState ambSt) ambSt.speed = unit.TimeScale;
                    }
                }
                if (ks.HitEvent > e.SeenKiritsuguHit)
                {
                    e.SeenKiritsuguHit = ks.HitEvent;
                    if (ks.LastHitUnitId >= 0 && ks.LastHitUnitId < entries.Count)
                    {
                        var vic = entries[ks.LastHitUnitId];
                        if (!vic.Hidden && vic.Transform.gameObject.activeSelf)
                        {
                            var hitPos = vic.HitLocation != null ? vic.HitLocation.position : vic.Transform.position + Vector3.up * 1.1f;
                            var back = new Vector3(-ks.LastHitDirection.X, 0f, -ks.LastHitDirection.Y);
                            var hitRot = back.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(back) : Quaternion.identity;
                            var blood = SpawnTimed(AbilityVisual.KiritsuguHitEffect, unit, -1, null, 2f, hitPos, hitRot);
                            blood?.SetControlPoint(1, hitPos, hitRot);
                        }
                    }
                }
                if (unit.MasterState == MasterState.Active && !unit.IsStunned
                    && (unit.Casting == ks || MasterCoreAbility.Of(unit)?.HasReturnTimer == true))
                {
                    if (unit.Casting == ks && ks.IsAmbush)
                    {
                        if (e.Clip != "spell_7") PlayFromStart(e, "spell_7", 0f, unit.TimeScale);
                        if (e.Animation?["spell_7"] is AnimationState st) { st.time = 0f; st.speed = 0f; }
                        return true;
                    }
                    string kClip = e.Clip == "spell_7" ? "spell_7" : "spell_5";
                    float kRate = (kClip == "spell_5" ? 1.33f / 1.1f : 1f) * unit.TimeScale;
                    if (e.Animation?[kClip] is AnimationState kSt)
                    {
                        if (e.Clip != kClip) PlayFromStart(e, kClip, kRate, unit.TimeScale);
                        kSt.speed = kRate;
                        return true;
                    }
                }
            }

            // Rin
            if (RinBarrage.Of(unit) is RinBarrage rb)
            {
                if (rb.CastStartEvent < e.SeenRinStart) e.SeenRinStart = rb.CastStartEvent;
                if (rb.ShotEvent < e.SeenRinShot) e.SeenRinShot = rb.ShotEvent;
                if (rb.StonesReleaseEvent < e.SeenRinStones) e.SeenRinStones = rb.StonesReleaseEvent;
                if (rb.HitEvent < e.SeenRinHit) e.SeenRinHit = rb.HitEvent;

                if (rb.CastStartEvent > e.SeenRinStart)
                {
                    e.SeenRinStart = rb.CastStartEvent;
                    e.SeenRinAnimCycle = -1;
                    if (!hidden)
                    {
                        PlaySound(e, rb.StonesMode ? "Masters/rin_f_gem_voice" : "Masters/rin_f_voice");
                        PlayFromStart(e, "rin2", 0.8f * unit.TimeScale, unit.TimeScale);
                    }
                }
                if (rb.ShotEvent > e.SeenRinShot)
                {
                    e.SeenRinShot = rb.ShotEvent;
                    if (!hidden)
                    {
                        PlaySound(e, "Masters/rin_f");
                        var gun = e.Gun != null ? e.Gun : e.Transform;
                        var flash = SpawnTimed(AbilityVisual.RinShotStartEffect, unit, -1, gun, 0.5f, gun.position, e.Transform.rotation, boneAttachment: e.Gun != null);
                        flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                    }
                }
                if (rb.StonesReleaseEvent > e.SeenRinStones)
                {
                    e.SeenRinStones = rb.StonesReleaseEvent;
                    if (!hidden) PlaySound(e, "Masters/rin_f_gem");
                }
                if (rb.HitEvent > e.SeenRinHit)
                {
                    e.SeenRinHit = rb.HitEvent;
                    if (rb.LastHitUnitId >= 0 && rb.LastHitUnitId < entries.Count && !entries[rb.LastHitUnitId].Hidden)
                        PlaySound(entries[rb.LastHitUnitId], "Masters/rin_f_hit");
                }
                if (unit.MasterState == MasterState.Active && unit.Casting == rb)
                {
                    float total = rb.StonesMode ? rb.StonesCastTime : rb.CastTime;
                    float elapsed = Mathf.Max(0f, total - unit.CastRemaining);
                    if (elapsed < RinBarrage.JumpDuration)
                    {
                        e.SeenRinAnimCycle = -1;
                        Play(e, "rin2", 0.8f * unit.TimeScale, unit.TimeScale);
                    }
                    else if (rb.StonesMode)
                    {
                        float stonesWindow = Mathf.Max(0.05f, rb.StonesCastTime - RinBarrage.JumpDuration);
                        float stonesRate = (RinBarrage.StonesReleaseTime / stonesWindow) * unit.TimeScale;
                        if (e.SeenRinAnimCycle != 10 || e.Clip != "rin_stones")
                        {
                            e.SeenRinAnimCycle = 10;
                            PlayFromStart(e, "rin_stones", stonesRate, unit.TimeScale);
                        }
                        else Play(e, "rin_stones", stonesRate, unit.TimeScale);
                    }
                    else
                    {
                        // rin_f.lua: shot 1 primes at 0.20s (rate 1.0); shots 2, 3, 4 restart rin_shot at 0.48s, 0.73s, 0.98s (rate 25/22).
                        const float firstRestart = 0.48f, shotInterval = 0.25f;
                        int cycle = elapsed < firstRestart ? 0
                            : Mathf.Min(3, 1 + Mathf.FloorToInt((elapsed - firstRestart) / shotInterval));
                        float shotRate = (cycle == 0 ? 1f : 25f / 22f) * unit.TimeScale;
                        if (e.SeenRinAnimCycle != cycle || e.Clip != "rin_shot")
                        {
                            e.SeenRinAnimCycle = cycle;
                            PlayFromStart(e, "rin_shot", shotRate, unit.TimeScale);
                        }
                        else if (e.Animation?["rin_shot"] is AnimationState rs)
                        {
                            rs.speed = shotRate;
                        }
                    }
                    return true;
                }
                e.SeenRinAnimCycle = -1;
            }

            // Ilyasviel
            if (IlyasvielBlessing.Of(unit) is IlyasvielBlessing ib)
            {
                if (ib.CastStartEvent < e.SeenIlyaStart) e.SeenIlyaStart = ib.CastStartEvent;
                if (ib.CompleteEvent < e.SeenIlyaComplete) e.SeenIlyaComplete = ib.CompleteEvent;
                float clipLen = e.Animation?["iliya_spell"] != null ? e.Animation["iliya_spell"].length : 0.7f;
                // ilyasviel_f.lua: rate_multiplier = math.max(0.1, clip_duration / cast_duration - 0.15).
                float ilyaRate = Mathf.Max(0.1f, clipLen / Mathf.Max(0.1f, ib.CastTime) - 0.15f) * unit.TimeScale;

                if (ib.CastStartEvent > e.SeenIlyaStart)
                {
                    e.SeenIlyaStart = ib.CastStartEvent;
                    if (!hidden) PlayFromStart(e, "iliya_spell", ilyaRate, unit.TimeScale);
                }
                bool fxOn = ib.CastFxActive && heroVisible;
                if (fxOn)
                {
                    if (e.IlyaCastFx == null || !e.IlyaCastFx.IsAlive)
                    {
                        e.IlyaCastFx = VfxPlayer.Play(AbilityVisual.IlyaCastEffect, heroEntry.Transform.position, heroEntry.Transform.rotation);
                        e.IlyaCastFx?.BindClock(unit.Id);
                    }
                    if (e.IlyaCastFx != null)
                        e.IlyaCastFx.SetControlPoint(0, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
                else if (e.IlyaCastFx != null)
                {
                    if (ib.CompleteEvent > e.SeenIlyaComplete) e.IlyaCastFx.Stop();
                    else e.IlyaCastFx.Destroy();
                    e.IlyaCastFx = null;
                }
                if (ib.CompleteEvent > e.SeenIlyaComplete)
                {
                    e.SeenIlyaComplete = ib.CompleteEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.IlyaCompleteEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
                if (unit.MasterState == MasterState.Active && unit.Casting == ib)
                {
                    Play(e, "iliya_spell", ilyaRate, unit.TimeScale);
                    return true;
                }
            }

            if (HeraclesCharge.Of(unit) is HeraclesCharge hc)
            {
                if (hc.SummonEvent < e.SeenHeraclesSummon) e.SeenHeraclesSummon = hc.SummonEvent;
                if (hc.SummonEvent > e.SeenHeraclesSummon)
                {
                    e.SeenHeraclesSummon = hc.SummonEvent;
                    if (!hidden) PlaySound(e, "Masters/iliya_q");
                }
            }

            // Len
            if (unit.Loadout == Loadouts.Len)
            {
                if (LenDream.Of(unit) is LenDream ld)
                {
                    if (ld.SummonEvent < e.SeenLenSummon) e.SeenLenSummon = ld.SummonEvent;
                    if (ld.SummonEvent > e.SeenLenSummon)
                    {
                        e.SeenLenSummon = ld.SummonEvent;
                        if (!hidden) PlaySound(e, "Masters/len_f");
                    }
                }
                if (LenSwap.Of(unit) is LenSwap ls)
                {
                    if (ls.SwapEvent < e.SeenLenSwap) e.SeenLenSwap = ls.SwapEvent;
                    if (ls.SwapEvent > e.SeenLenSwap) e.SeenLenSwap = ls.SwapEvent;
                }
                if (unit.MasterState == MasterState.LenLastStand)
                {
                    Play(e, "spell14", MasterCore.LenLastStandRate * unit.TimeScale, unit.TimeScale);
                    return true;
                }
                if (LenCatDash.Of(unit) is LenCatDash lcd)
                {
                    if (lcd.CatDashEvent < e.SeenLenCatDash) e.SeenLenCatDash = lcd.CatDashEvent;
                    if (lcd.CatHitEvent < e.SeenLenCatHit) e.SeenLenCatHit = lcd.CatHitEvent;
                    if (lcd.PauseEvent < e.SeenLenPause) e.SeenLenPause = lcd.PauseEvent;
                    if (lcd.CarryDashEvent < e.SeenLenCarry) e.SeenLenCarry = lcd.CarryDashEvent;
                    if (lcd.TrapHitEvent < e.SeenLenTrapHit) e.SeenLenTrapHit = lcd.TrapHitEvent;

                    if (lcd.CatDashEvent > e.SeenLenCatDash)
                    {
                        e.SeenLenCatDash = lcd.CatDashEvent;
                        if (!hidden)
                        {
                            var startPos = WorldScale.ToWorld(lcd.DashStartPosition);
                            var dir = new Vector3(lcd.Direction.X, 0f, lcd.Direction.Y);
                            var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : e.Transform.rotation;
                            SpawnTimed(AbilityVisual.LenDashEffect, unit, -1, null, 2f, startPos, rot, followDashClock: true);
                        }
                    }
                    if (lcd.CatHitEvent > e.SeenLenCatHit)
                    {
                        e.SeenLenCatHit = lcd.CatHitEvent;
                        if (!hidden)
                        {
                            PlaySound(e, "Masters/len_f_attack_6");
                            PlaySound(e, "Masters/len_f_attack_7");
                        }
                    }
                    if (lcd.PauseEvent > e.SeenLenPause)
                    {
                        e.SeenLenPause = lcd.PauseEvent;
                        if (!hidden)
                        {
                            PlayFromStart(e, "spell1", unit.TimeScale, unit.TimeScale);
                            SpawnTimed(AbilityVisual.LenSweepEffect, unit, unit.Id, e.Transform, 1.5f, e.Transform.position, e.Transform.rotation);
                        }
                    }
                    if (lcd.CarryDashEvent > e.SeenLenCarry)
                    {
                        e.SeenLenCarry = lcd.CarryDashEvent;
                        if (!hidden)
                        {
                            PlaySound(e, Random.Range(0, 2) == 0 ? "Masters/len_f_attack_1" : "Masters/len_f_attack_2");
                            PlaySound(e, "Masters/len_f_attack_3");
                            PlayFromStart(e, "spell14", 0.5f * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    if (lcd.TrapHitEvent > e.SeenLenTrapHit)
                    {
                        e.SeenLenTrapHit = lcd.TrapHitEvent;
                        if (lcd.LastTrapHitUnitId >= 0 && lcd.LastTrapHitUnitId < entries.Count)
                        {
                            var vic = entries[lcd.LastTrapHitUnitId];
                            if (!vic.Hidden && vic.Transform.gameObject.activeSelf)
                            {
                                PlaySound(vic, "Masters/len_f_attack_clones");
                                var at = vic.HitLocation != null ? vic.HitLocation : vic.Transform;
                                SpawnTimed(AbilityVisual.LenHitImpulseEffect, unit, lcd.LastTrapHitUnitId, at, 2f, at.position, at.rotation, boneAttachment: vic.HitLocation != null);
                            }
                        }
                    }
                    if (unit.MasterState == MasterState.Active && lcd.Stage != LenDashStage.None)
                    {
                        float dashScale = unit.Dash?.Clock.Scale ?? 1f;
                        if (lcd.Stage == LenDashStage.CatDash) Play(e, "walk", 0.5f * unit.TimeScale * dashScale, unit.TimeScale);
                        else if (lcd.Stage == LenDashStage.Pause) Play(e, "spell1", unit.TimeScale, unit.TimeScale);
                        else Play(e, "spell14", 0.5f * unit.TimeScale * dashScale, unit.TimeScale);
                        return true;
                    }
                }
            }
            return false;
        }

        bool ShowHeraclesSummon(Entry e, Simulation drawnWorld, Unit heracles, bool localOwned, bool hidden)
        {
            var master = drawnWorld.GetUnit(heracles.OwnerUnitId);
            var hc = HeraclesCharge.Of(master);
            if (hc == null || !heracles.IsAlive || hc.Stage == HeraclesStage.None)
            {
                e.HeraclesAppearFx?.Destroy(); e.HeraclesAppearFx = null;
                e.HeraclesRoarFx?.Destroy(); e.HeraclesRoarFx = null;
                e.HeraclesChargeFx?.Destroy(); e.HeraclesChargeFx = null;
                e.SeenHeraclesStage = HeraclesStage.None;
                return false;
            }
            if (hc.RoarEvent < e.SeenHeraclesRoar) e.SeenHeraclesRoar = hc.RoarEvent;
            if (hc.SlamEvent < e.SeenHeraclesSlam) e.SeenHeraclesSlam = hc.SlamEvent;

            if (hc.Stage == HeraclesStage.Appear)
            {
                if (!hidden && (e.HeraclesAppearFx == null || !e.HeraclesAppearFx.IsAlive))
                {
                    e.HeraclesAppearFx = VfxPlayer.Play(AbilityVisual.HeraclesAppearEffect, e.Transform.position, e.Transform.rotation);
                    e.HeraclesAppearFx?.BindClock(heracles.Id);
                    BindParticleModel(e.HeraclesAppearFx, e);
                }
                if (e.HeraclesAppearFx != null)
                    e.HeraclesAppearFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                Play(e, "stand", heracles.TimeScale, heracles.TimeScale);
                e.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (e.HeraclesAppearFx != null)
            {
                e.HeraclesAppearFx.Stop();
                e.HeraclesAppearFx = null;
            }

            if (hc.RoarEvent > e.SeenHeraclesRoar)
            {
                e.SeenHeraclesRoar = hc.RoarEvent;
                if (!hidden)
                {
                    PlaySound(e, Random.Range(0, 2) == 0 ? "Masters/pupugus_rage_1" : "Masters/pupugus_rage_2");
                    PlayFromStart(e, "spell_four", HeraclesCharge.RoarAnimRate * heracles.TimeScale, heracles.TimeScale);
                    e.HeraclesRoarFx?.Destroy();
                    e.HeraclesRoarFx = VfxPlayer.Play(AbilityVisual.HeraclesRoarEffect, e.Transform.position, e.Transform.rotation);
                    e.HeraclesRoarFx?.BindClock(heracles.Id);
                    if (localOwned) FollowCamera.Shake(16f, 0.8f);
                }
            }
            if (hc.Stage == HeraclesStage.Roar)
            {
                if (e.HeraclesRoarFx != null)
                    e.HeraclesRoarFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                Play(e, "spell_four", HeraclesCharge.RoarAnimRate * heracles.TimeScale, heracles.TimeScale);
                e.SeenHeraclesStage = hc.Stage;
                return true;
            }
            if (e.HeraclesRoarFx != null) { e.HeraclesRoarFx.Stop(); e.HeraclesRoarFx = null; }

            if (hc.Stage == HeraclesStage.Charge)
            {
                Play(e, "spell_two", heracles.TimeScale * (heracles.Dash?.Clock.Scale ?? 1f), heracles.TimeScale);
                e.SeenHeraclesStage = hc.Stage;
                return true;
            }

            string slamClip = hc.Carried ? "spell_five" : "spell_three";
            if (e.SeenHeraclesStage != hc.Stage && hc.Stage == HeraclesStage.StrikeWindup)
            {
                PlayFromStart(e, slamClip, HeraclesCharge.StrikeAnimRate * heracles.TimeScale, heracles.TimeScale);
                if (!hidden && hc.Carried)
                {
                    e.HeraclesChargeFx?.Destroy();
                    e.HeraclesChargeFx = VfxPlayer.Play(AbilityVisual.HeraclesChargeEffect, e.Transform.position, e.Transform.rotation);
                    e.HeraclesChargeFx?.BindClock(heracles.Id);
                }
            }
            if (hc.Stage == HeraclesStage.StrikeWindup && e.HeraclesChargeFx != null)
                e.HeraclesChargeFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            else if (e.HeraclesChargeFx != null)
            {
                e.HeraclesChargeFx.Stop();
                e.HeraclesChargeFx = null;
            }

            if (hc.SlamEvent > e.SeenHeraclesSlam)
            {
                e.SeenHeraclesSlam = hc.SlamEvent;
                if (!hidden)
                {
                    PlaySound(e, "Masters/pupugus_hit");
                    var hitWorld = !hc.Carried && e.HandHit != null
                        ? new Vector3(e.HandHit.position.x, WorldScale.GroundY(e.HandHit.position.x, e.HandHit.position.z), e.HandHit.position.z)
                        : WorldScale.ToWorld(hc.HitPosition);
                    SpawnTimed(AbilityVisual.HeraclesHitEffect, heracles, -1, null, 2f, hitWorld, Quaternion.identity);
                    if (localOwned) FollowCamera.Shake(22f, 0.45f);
                }
            }

            if (e.Animation?[slamClip] is AnimationState sState)
            {
                if (e.Clip != slamClip) Play(e, slamClip, HeraclesCharge.StrikeAnimRate * heracles.TimeScale, heracles.TimeScale);
                sState.speed = HeraclesCharge.StrikeAnimRate * heracles.TimeScale;
            }
            e.SeenHeraclesStage = hc.Stage;
            return true;
        }

        bool ShowHeroDecoy(Entry e, Simulation drawnWorld, Unit decoy, bool hidden, float unitSpeed)
        {
            if (!decoy.IsAlive || hidden) return false;
            var master = drawnWorld.GetUnit(decoy.OwnerUnitId);
            var hero = drawnWorld.GetHero(decoy);
            var swap = LenSwap.Of(master);
            if (swap != null && hero != null && swap.DecoyCastAbilityIndex >= 0 && swap.DecoyCastAbilityIndex < hero.Abilities.Count)
            {
                var ability = hero.Abilities[swap.DecoyCastAbilityIndex];
                bool boosted = CombatBoostModifier.Of(hero) != null;
                var vis = AbilityVisual.For(ability, boosted);
                string clip = ability is ZenitsuChargedDash || ability is ZenitsuF ? "spell9" : vis?.Clip;
                if (clip != null && e.Animation?[clip] is AnimationState st)
                {
                    float poseScale = ability is ZenitsuF f && f.ChargeCastDuration > 0.01f ? st.length / f.ChargeCastDuration
                        : ability is ZenitsuT zt && zt.CastTime > 0.01f ? st.length / zt.CastTime
                        : ability is ZenitsuCombo zg && zg.CastTime > 0.01f ? st.length / zg.CastTime
                        : vis?.Rate ?? 1f;
                    float rate = poseScale * decoy.TimeScale;
                    if (e.Clip != clip && PlayFromStart(e, clip, rate, decoy.TimeScale))
                    {
                        float elapsed = swap.DecoyCastElapsed + Mathf.Max(0f, swap.DecoyDuration - swap.DecoyRemaining);
                        st.time = Mathf.Min(elapsed * poseScale, Mathf.Max(0f, st.length - 0.01f));
                        e.Bodygroups?.ApplyAt(st.clip, st.time);
                    }
                    st.speed = rate;
                    return true;
                }
            }
            Play(e, unitSpeed > RunThreshold ? "walk" : "stand", decoy.TimeScale, decoy.TimeScale);
            return true;
        }

    }
}
