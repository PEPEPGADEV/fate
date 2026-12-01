using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class MasterLoadoutView : IUnitLoadoutView
        {
            public Transform Gun, HandHit;
            public VfxPlayer.Effect SealQPreview, IlyaCastFx, HeraclesAppearFx, HeraclesRoarFx, HeraclesChargeFx;
            public int SeenSealQPreview, SeenSealQArrival, SeenSealW, SeenSealE, SeenSealD;
            public int SeenKiritsuguDash, SeenKiritsuguShot, SeenKiritsuguHit;
            public float KiritsuguHideRemaining;
            public int SeenRinStart, SeenRinShot, SeenRinStones, SeenRinHit;
            public int SeenRinAnimCycle = -1;
            public int SeenIlyaStart, SeenIlyaComplete;
            public int SeenHeraclesSummon, SeenHeraclesRoar, SeenHeraclesSlam;
            public HeraclesStage SeenHeraclesStage;
            public int SeenLenSummon, SeenLenCatDash, SeenLenCatHit, SeenLenPause, SeenLenCarry, SeenLenTrapHit;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                SeenSealQPreview = SealDelayedTeleport.Of(unit)?.PreviewEvent ?? 0;
                SeenSealQArrival = SealDelayedTeleport.Of(unit)?.ArrivalEvent ?? 0;
                SeenSealW = SealShortTeleport.Of(unit)?.TeleportEvent ?? 0;
                SeenSealE = SealRecoveryBurst.Of(unit)?.BurstEvent ?? 0;
                SeenSealD = SealProtection.Of(unit)?.ProtectEvent ?? 0;

                var ks = KiritsuguShot.Of(unit);
                SeenKiritsuguDash = ks?.DashEvent ?? 0;
                SeenKiritsuguShot = ks?.ShotEvent ?? 0;
                SeenKiritsuguHit = ks?.HitEvent ?? 0;
                if (resetActive) KiritsuguHideRemaining = 0f;

                var rb = RinBarrage.Of(unit);
                SeenRinStart = rb?.CastStartEvent ?? 0;
                SeenRinShot = rb?.ShotEvent ?? 0;
                SeenRinStones = rb?.StonesReleaseEvent ?? 0;
                SeenRinHit = rb?.HitEvent ?? 0;
                if (resetActive) SeenRinAnimCycle = -1;

                var ib = IlyasvielBlessing.Of(unit);
                SeenIlyaStart = ib?.CastStartEvent ?? 0;
                SeenIlyaComplete = ib?.CompleteEvent ?? 0;

                var hc = HeraclesCharge.Of(unit);
                SeenHeraclesSummon = hc?.SummonEvent ?? 0;
                SeenHeraclesRoar = hc?.RoarEvent ?? 0;
                SeenHeraclesSlam = hc?.SlamEvent ?? 0;
                SeenHeraclesStage = hc?.Stage ?? HeraclesStage.None;

                var ld = LenDream.Of(unit);
                var lcd = LenCatDash.Of(unit);
                SeenLenSummon = ld?.SummonEvent ?? 0;
                SeenLenCatDash = lcd?.CatDashEvent ?? 0;
                SeenLenCatHit = lcd?.CatHitEvent ?? 0;
                SeenLenPause = lcd?.PauseEvent ?? 0;
                SeenLenCarry = lcd?.CarryDashEvent ?? 0;
                SeenLenTrapHit = lcd?.TrapHitEvent ?? 0;
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                SealQPreview?.Destroy(); SealQPreview = null;
                IlyaCastFx?.Destroy(); IlyaCastFx = null;
                HeraclesAppearFx?.Destroy(); HeraclesAppearFx = null;
                HeraclesRoarFx?.Destroy(); HeraclesRoarFx = null;
                HeraclesChargeFx?.Destroy(); HeraclesChargeFx = null;
                KiritsuguHideRemaining = 0f;
                SeenRinAnimCycle = -1;
            }
        }

        static MasterLoadoutView EnsureMaster(Entry e)
        {
            if (e.LoadoutView is MasterLoadoutView mv) return mv;
            mv = new MasterLoadoutView();
            e.LoadoutView = mv;
            return mv;
        }

        static void CopyMasterCounters(Entry from, Entry to)
        {
            to.SeenEventId = from.SeenEventId;
            to.SeenCastSeq = from.SeenCastSeq;
            to.SeenExecuteSeq = from.SeenExecuteSeq;
            to.SeenDashEndSeq = from.SeenDashEndSeq;
            if (from.LoadoutView is MasterLoadoutView src)
            {
                var dst = EnsureMaster(to);
                dst.SeenSealQPreview = src.SeenSealQPreview;
                dst.SeenSealQArrival = src.SeenSealQArrival;
                dst.SeenSealW = src.SeenSealW;
                dst.SeenSealE = src.SeenSealE;
                dst.SeenSealD = src.SeenSealD;
                dst.SeenLenSummon = src.SeenLenSummon;
                dst.SeenLenCatDash = src.SeenLenCatDash;
                dst.SeenLenCatHit = src.SeenLenCatHit;
                dst.SeenLenPause = src.SeenLenPause;
                dst.SeenLenCarry = src.SeenLenCarry;
                dst.SeenLenTrapHit = src.SeenLenTrapHit;
            }
            to.Resync = false;
        }

        void ShowKiritsuguMark(Entry e, Unit unit, bool hidden)
        {
            bool marked = !hidden && unit.IsTargetable && KiritsuguBulletModifier.Of(unit) != null;
            var overhead = e.Transform.position + Vector3.up * (e.HeadHeight + 0.35f);
            SyncLoopEffect(ref e.KiritsuguMark, marked, AbilityVisual.KiritsuguMarkEffect, unit.Id,
                overhead, Quaternion.identity, destroyOnEnd: hidden || !unit.IsAlive);
        }

        bool ShowMasterAndCompanions(Entry e, Simulation drawnWorld, Unit unit, bool localOwned, bool hidden, Unit viewer, float unitSpeed)
        {
            if (unit.Kind == UnitKind.Summon && unit.Loadout == Loadouts.HeraclesSummon)
                return ShowHeraclesSummon(e, drawnWorld, unit, localOwned, hidden);
            if (unit.Kind == UnitKind.Decoy && unit.Loadout == Loadouts.HeroDecoy)
                return ShowHeroDecoy(e, drawnWorld, unit, hidden, unitSpeed);
            if (unit.Kind != UnitKind.Master) return false;

            var mv = EnsureMaster(e);
            var hero = drawnWorld.GetHero(unit);
            var heroEntry = hero != null && hero.Id >= 0 && hero.Id < entries.Count ? entries[hero.Id] : null;
            bool heroVisible = heroEntry != null && !heroEntry.HiddenByFog && heroEntry.Transform.gameObject.activeSelf;

            if (SealDelayedTeleport.Of(unit) is SealDelayedTeleport sq)
            {
                if (sq.PreviewEvent < mv.SeenSealQPreview) mv.SeenSealQPreview = sq.PreviewEvent;
                if (sq.ArrivalEvent < mv.SeenSealQArrival) mv.SeenSealQArrival = sq.ArrivalEvent;
                bool allyView = viewer != null && unit.Team == viewer.Team;
                if (sq.PreviewEvent > mv.SeenSealQPreview)
                {
                    mv.SeenSealQPreview = sq.PreviewEvent;
                    mv.SealQPreview?.Destroy();
                    mv.SealQPreview = null;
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
                            mv.SealQPreview = fx;
                        }
                    }
                }
                if (sq.PendingRemaining <= 0f && mv.SealQPreview != null)
                {
                    mv.SealQPreview.Stop();
                    mv.SealQPreview = null;
                }
                if (sq.ArrivalEvent > mv.SeenSealQArrival)
                {
                    mv.SeenSealQArrival = sq.ArrivalEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.SealQWEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
            }

            if (SealShortTeleport.Of(unit) is SealShortTeleport sw)
            {
                if (sw.TeleportEvent < mv.SeenSealW) mv.SeenSealW = sw.TeleportEvent;
                if (sw.TeleportEvent > mv.SeenSealW)
                {
                    mv.SeenSealW = sw.TeleportEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.SealQWEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
            }

            if (SealRecoveryBurst.Of(unit) is SealRecoveryBurst se)
            {
                if (se.BurstEvent < mv.SeenSealE) mv.SeenSealE = se.BurstEvent;
                if (se.BurstEvent > mv.SeenSealE)
                {
                    mv.SeenSealE = se.BurstEvent;
                    if (heroVisible)
                    {
                        PlaySound(heroEntry, "Masters/e_seal");
                        SpawnTimed(AbilityVisual.SealEEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                    }
                }
            }

            if (SealProtection.Of(unit) is SealProtection sd)
            {
                if (sd.ProtectEvent < mv.SeenSealD) mv.SeenSealD = sd.ProtectEvent;
                if (sd.ProtectEvent > mv.SeenSealD)
                {
                    mv.SeenSealD = sd.ProtectEvent;
                    if (heroVisible)
                    {
                        var hitAt = heroEntry.HitLocation != null ? heroEntry.HitLocation : heroEntry.Transform;
                        var fx = SpawnTimed(AbilityVisual.SealDEffect, hero, hero.Id, hitAt, 2f, hitAt.position, hitAt.rotation, boneAttachment: heroEntry.HitLocation != null);
                        fx?.SetControlPoint(1, hitAt.position, hitAt.rotation);
                    }
                }
            }

            if (KiritsuguShot.Of(unit) is KiritsuguShot ks)
            {
                if (ks.DashEvent < mv.SeenKiritsuguDash) mv.SeenKiritsuguDash = ks.DashEvent;
                if (ks.ShotEvent < mv.SeenKiritsuguShot) mv.SeenKiritsuguShot = ks.ShotEvent;
                if (ks.HitEvent < mv.SeenKiritsuguHit) mv.SeenKiritsuguHit = ks.HitEvent;

                if (ks.DashEvent > mv.SeenKiritsuguDash)
                {
                    mv.SeenKiritsuguDash = ks.DashEvent;
                    if (!hidden)
                    {
                        mv.KiritsuguHideRemaining = 0.03f;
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
                if (ks.ShotEvent > mv.SeenKiritsuguShot)
                {
                    mv.SeenKiritsuguShot = ks.ShotEvent;
                    if (!hidden)
                    {
                        var gun = mv.Gun != null ? mv.Gun : e.Transform;
                        var flash = SpawnTimed(AbilityVisual.KiritsuguBulletStartEffect, unit, unit.Id, gun, 0.8f, gun.position, e.Transform.rotation, boneAttachment: mv.Gun != null);
                        flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        if (e.Clip == "spell_7" && e.Animation != null && e.Animation["spell_7"] != null) e.Animation["spell_7"].speed = unit.TimeScale;
                    }
                }
                if (ks.HitEvent > mv.SeenKiritsuguHit)
                {
                    mv.SeenKiritsuguHit = ks.HitEvent;
                    if (ks.LastHitUnitId >= 0 && ks.LastHitUnitId < entries.Count)
                    {
                        var vic = entries[ks.LastHitUnitId];
                        if (!vic.HiddenByFog && vic.Transform.gameObject.activeSelf)
                        {
                            var hitPos = HitPos(vic, 1.1f);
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
                        if (e.Animation != null && e.Animation["spell_7"] != null) { e.Animation["spell_7"].time = 0f; e.Animation["spell_7"].speed = 0f; }
                        return true;
                    }
                    string kClip = e.Clip == "spell_7" ? "spell_7" : "spell_5";
                    float kRate = (kClip == "spell_5" ? 1.33f / 1.1f : 1f) * unit.TimeScale;
                    if (e.Animation != null && e.Animation[kClip] != null)
                    {
                        if (e.Clip != kClip) PlayFromStart(e, kClip, kRate, unit.TimeScale);
                        e.Animation[kClip].speed = kRate;
                        return true;
                    }
                }
            }

            if (RinBarrage.Of(unit) is RinBarrage rb)
            {
                if (rb.CastStartEvent < mv.SeenRinStart) mv.SeenRinStart = rb.CastStartEvent;
                if (rb.ShotEvent < mv.SeenRinShot) mv.SeenRinShot = rb.ShotEvent;
                if (rb.StonesReleaseEvent < mv.SeenRinStones) mv.SeenRinStones = rb.StonesReleaseEvent;
                if (rb.HitEvent < mv.SeenRinHit) mv.SeenRinHit = rb.HitEvent;

                if (rb.CastStartEvent > mv.SeenRinStart)
                {
                    mv.SeenRinStart = rb.CastStartEvent;
                    mv.SeenRinAnimCycle = -1;
                    if (!hidden)
                    {
                        PlaySound(e, rb.StonesMode ? "Masters/rin_f_gem_voice" : "Masters/rin_f_voice");
                        PlayFromStart(e, "rin2", 0.8f * unit.TimeScale, unit.TimeScale);
                    }
                }
                if (rb.ShotEvent > mv.SeenRinShot)
                {
                    mv.SeenRinShot = rb.ShotEvent;
                    if (!hidden)
                    {
                        PlaySound(e, "Masters/rin_f");
                        var gun = mv.Gun != null ? mv.Gun : e.Transform;
                        var flash = SpawnTimed(AbilityVisual.RinShotStartEffect, unit, unit.Id, gun, 0.5f, gun.position, e.Transform.rotation, boneAttachment: mv.Gun != null);
                        flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                    }
                }
                if (rb.StonesReleaseEvent > mv.SeenRinStones)
                {
                    mv.SeenRinStones = rb.StonesReleaseEvent;
                    if (!hidden) PlaySound(e, "Masters/rin_f_gem");
                }
                if (rb.HitEvent > mv.SeenRinHit)
                {
                    mv.SeenRinHit = rb.HitEvent;
                    if (rb.LastHitUnitId >= 0 && rb.LastHitUnitId < entries.Count && !entries[rb.LastHitUnitId].HiddenByFog)
                        PlaySound(entries[rb.LastHitUnitId], "Masters/rin_f_hit");
                }
                if (unit.MasterState == MasterState.Active && unit.Casting == rb)
                {
                    float total = rb.StonesMode ? rb.StonesCastTime : rb.CastTime;
                    float elapsed = Mathf.Max(0f, total - unit.CastRemaining);
                    if (elapsed < RinBarrage.JumpDuration)
                    {
                        mv.SeenRinAnimCycle = -1;
                        Play(e, "rin2", 0.8f * unit.TimeScale, unit.TimeScale);
                    }
                    else if (rb.StonesMode)
                    {
                        float stonesWindow = Mathf.Max(0.05f, rb.StonesCastTime - RinBarrage.JumpDuration);
                        float stonesRate = (RinBarrage.StonesReleaseTime / stonesWindow) * unit.TimeScale;
                        if (mv.SeenRinAnimCycle != 10 || e.Clip != "rin_stones")
                        {
                            mv.SeenRinAnimCycle = 10;
                            PlayFromStart(e, "rin_stones", stonesRate, unit.TimeScale);
                        }
                        else Play(e, "rin_stones", stonesRate, unit.TimeScale);
                    }
                    else
                    {
                        const float firstRestart = 0.48f, shotInterval = 0.25f;
                        int cycle = elapsed < firstRestart ? 0
                            : Mathf.Min(3, 1 + Mathf.FloorToInt((elapsed - firstRestart) / shotInterval));
                        float shotRate = (cycle == 0 ? 1f : 25f / 22f) * unit.TimeScale;
                        if (mv.SeenRinAnimCycle != cycle || e.Clip != "rin_shot")
                        {
                            mv.SeenRinAnimCycle = cycle;
                            PlayFromStart(e, "rin_shot", shotRate, unit.TimeScale);
                        }
                        else if (e.Animation != null && e.Animation["rin_shot"] != null)
                        {
                            e.Animation["rin_shot"].speed = shotRate;
                        }
                    }
                    return true;
                }
                mv.SeenRinAnimCycle = -1;
            }

            if (IlyasvielBlessing.Of(unit) is IlyasvielBlessing ib)
            {
                if (ib.CastStartEvent < mv.SeenIlyaStart) mv.SeenIlyaStart = ib.CastStartEvent;
                if (ib.CompleteEvent < mv.SeenIlyaComplete) mv.SeenIlyaComplete = ib.CompleteEvent;
                float clipLen = e.Animation != null && e.Animation["iliya_spell"] != null ? e.Animation["iliya_spell"].length : 0.7f;
                float ilyaRate = Mathf.Max(0.1f, clipLen / Mathf.Max(0.1f, ib.CastTime) - 0.15f) * unit.TimeScale;

                if (ib.CastStartEvent > mv.SeenIlyaStart)
                {
                    mv.SeenIlyaStart = ib.CastStartEvent;
                    if (!hidden) PlayFromStart(e, "iliya_spell", ilyaRate, unit.TimeScale);
                }
                bool fxOn = ib.CastFxActive && heroVisible;
                SyncLoopEffect(ref mv.IlyaCastFx, fxOn, AbilityVisual.IlyaCastEffect, unit.Id,
                    heroEntry != null ? heroEntry.Transform.position : e.Transform.position,
                    heroEntry != null ? heroEntry.Transform.rotation : e.Transform.rotation,
                    destroyOnEnd: ib.CompleteEvent <= mv.SeenIlyaComplete);
                if (ib.CompleteEvent > mv.SeenIlyaComplete)
                {
                    mv.SeenIlyaComplete = ib.CompleteEvent;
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
                if (hc.SummonEvent < mv.SeenHeraclesSummon) mv.SeenHeraclesSummon = hc.SummonEvent;
                if (hc.SummonEvent > mv.SeenHeraclesSummon)
                {
                    mv.SeenHeraclesSummon = hc.SummonEvent;
                    if (!hidden) PlaySound(e, "Masters/iliya_q");
                }
            }

            if (unit.Loadout == Loadouts.Len)
            {
                if (LenDream.Of(unit) is LenDream ld)
                {
                    if (ld.SummonEvent < mv.SeenLenSummon) mv.SeenLenSummon = ld.SummonEvent;
                    if (ld.SummonEvent > mv.SeenLenSummon)
                    {
                        mv.SeenLenSummon = ld.SummonEvent;
                        if (!hidden) PlaySound(e, "Masters/len_f");
                    }
                }
                if (unit.MasterState == MasterState.LenLastStand)
                {
                    Play(e, "spell14", MasterCore.LenLastStandRate * unit.TimeScale, unit.TimeScale);
                    return true;
                }
                if (LenCatDash.Of(unit) is LenCatDash lcd)
                {
                    if (lcd.CatDashEvent < mv.SeenLenCatDash) mv.SeenLenCatDash = lcd.CatDashEvent;
                    if (lcd.CatHitEvent < mv.SeenLenCatHit) mv.SeenLenCatHit = lcd.CatHitEvent;
                    if (lcd.PauseEvent < mv.SeenLenPause) mv.SeenLenPause = lcd.PauseEvent;
                    if (lcd.CarryDashEvent < mv.SeenLenCarry) mv.SeenLenCarry = lcd.CarryDashEvent;
                    if (lcd.TrapHitEvent < mv.SeenLenTrapHit) mv.SeenLenTrapHit = lcd.TrapHitEvent;

                    if (lcd.CatDashEvent > mv.SeenLenCatDash)
                    {
                        mv.SeenLenCatDash = lcd.CatDashEvent;
                        if (IsPointVisible(lcd.DashStartPosition))
                        {
                            var startPos = WorldScale.ToWorld(lcd.DashStartPosition);
                            var dir = new Vector3(lcd.Direction.X, 0f, lcd.Direction.Y);
                            var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : e.Transform.rotation;
                            SpawnTimed(AbilityVisual.LenDashEffect, unit, -1, null, 2f, startPos, rot, followDashClock: true);
                        }
                    }
                    if (lcd.CatHitEvent > mv.SeenLenCatHit)
                    {
                        mv.SeenLenCatHit = lcd.CatHitEvent;
                        if (!hidden)
                        {
                            PlaySound(e, "Masters/len_f_attack_6");
                            PlaySound(e, "Masters/len_f_attack_7");
                        }
                    }
                    if (lcd.PauseEvent > mv.SeenLenPause)
                    {
                        mv.SeenLenPause = lcd.PauseEvent;
                        if (!hidden)
                        {
                            PlayFromStart(e, "spell1", unit.TimeScale, unit.TimeScale);
                            SpawnTimed(AbilityVisual.LenSweepEffect, unit, unit.Id, e.Transform, 1.5f, e.Transform.position, e.Transform.rotation);
                        }
                    }
                    if (lcd.CarryDashEvent > mv.SeenLenCarry)
                    {
                        mv.SeenLenCarry = lcd.CarryDashEvent;
                        if (!hidden)
                        {
                            PlaySound(e, Random.Range(0, 2) == 0 ? "Masters/len_f_attack_1" : "Masters/len_f_attack_2");
                            PlaySound(e, "Masters/len_f_attack_3");
                            PlayFromStart(e, "spell14", 0.5f * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    if (lcd.TrapHitEvent > mv.SeenLenTrapHit)
                    {
                        mv.SeenLenTrapHit = lcd.TrapHitEvent;
                        if (lcd.LastTrapHitUnitId >= 0 && lcd.LastTrapHitUnitId < entries.Count)
                        {
                            var vic = entries[lcd.LastTrapHitUnitId];
                            if (!vic.HiddenByFog && vic.Transform.gameObject.activeSelf)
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
            var mv = EnsureMaster(e);
            var master = drawnWorld.GetUnit(heracles.OwnerUnitId);
            var hc = HeraclesCharge.Of(master);
            if (hc == null || !heracles.IsAlive || hc.Stage == HeraclesStage.None)
            {
                mv.HeraclesAppearFx?.Destroy(); mv.HeraclesAppearFx = null;
                mv.HeraclesRoarFx?.Destroy(); mv.HeraclesRoarFx = null;
                mv.HeraclesChargeFx?.Destroy(); mv.HeraclesChargeFx = null;
                mv.SeenHeraclesStage = HeraclesStage.None;
                return false;
            }
            if (hc.RoarEvent < mv.SeenHeraclesRoar) mv.SeenHeraclesRoar = hc.RoarEvent;
            if (hc.SlamEvent < mv.SeenHeraclesSlam) mv.SeenHeraclesSlam = hc.SlamEvent;

            if (hc.Stage == HeraclesStage.Appear)
            {
                if (SyncLoopEffect(ref mv.HeraclesAppearFx, !hidden, AbilityVisual.HeraclesAppearEffect, heracles.Id,
                    e.Transform.position, e.Transform.rotation, destroyOnEnd: hidden))
                    BindParticleModel(mv.HeraclesAppearFx, e);
                Play(e, "stand", heracles.TimeScale, heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (mv.HeraclesAppearFx != null)
            {
                if (hidden) mv.HeraclesAppearFx.Destroy();
                else mv.HeraclesAppearFx.Stop();
                mv.HeraclesAppearFx = null;
            }

            if (hc.RoarEvent > mv.SeenHeraclesRoar)
            {
                mv.SeenHeraclesRoar = hc.RoarEvent;
                if (!hidden)
                {
                    PlaySound(e, Random.Range(0, 2) == 0 ? "Masters/pupugus_rage_1" : "Masters/pupugus_rage_2");
                    PlayFromStart(e, "spell_four", HeraclesCharge.RoarAnimRate * heracles.TimeScale, heracles.TimeScale);
                    mv.HeraclesRoarFx?.Destroy();
                    mv.HeraclesRoarFx = VfxPlayer.Play(AbilityVisual.HeraclesRoarEffect, e.Transform.position, e.Transform.rotation);
                    mv.HeraclesRoarFx?.BindClock(heracles.Id);
                    if (localOwned) FollowCamera.Shake(16f, 0.8f);
                }
            }
            if (hc.Stage == HeraclesStage.Roar)
            {
                if (!hidden) mv.HeraclesRoarFx?.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                else if (mv.HeraclesRoarFx != null) { mv.HeraclesRoarFx.Destroy(); mv.HeraclesRoarFx = null; }
                Play(e, "spell_four", HeraclesCharge.RoarAnimRate * heracles.TimeScale, heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }
            if (mv.HeraclesRoarFx != null)
            {
                if (hidden) mv.HeraclesRoarFx.Destroy();
                else mv.HeraclesRoarFx.Stop();
                mv.HeraclesRoarFx = null;
            }

            if (hc.Stage == HeraclesStage.Charge)
            {
                Play(e, "spell_two", heracles.TimeScale * (heracles.Dash?.Clock.Scale ?? 1f), heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            string slamClip = hc.Carried ? "spell_five" : "spell_three";
            if (mv.SeenHeraclesStage != hc.Stage && hc.Stage == HeraclesStage.StrikeWindup)
            {
                PlayFromStart(e, slamClip, HeraclesCharge.StrikeAnimRate * heracles.TimeScale, heracles.TimeScale);
                if (!hidden && hc.Carried)
                {
                    mv.HeraclesChargeFx?.Destroy();
                    mv.HeraclesChargeFx = VfxPlayer.Play(AbilityVisual.HeraclesChargeEffect, e.Transform.position, e.Transform.rotation);
                    mv.HeraclesChargeFx?.BindClock(heracles.Id);
                }
            }
            if (hc.Stage == HeraclesStage.StrikeWindup && !hidden && mv.HeraclesChargeFx != null)
                mv.HeraclesChargeFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            else if (mv.HeraclesChargeFx != null)
            {
                if (hidden) mv.HeraclesChargeFx.Destroy();
                else mv.HeraclesChargeFx.Stop();
                mv.HeraclesChargeFx = null;
            }

            if (hc.SlamEvent > mv.SeenHeraclesSlam)
            {
                mv.SeenHeraclesSlam = hc.SlamEvent;
                if (!hidden)
                {
                    PlaySound(e, "Masters/pupugus_hit");
                    var hitWorld = !hc.Carried && mv.HandHit != null
                        ? new Vector3(mv.HandHit.position.x, WorldScale.GroundY(mv.HandHit.position.x, mv.HandHit.position.z), mv.HandHit.position.z)
                        : WorldScale.ToWorld(hc.HitPosition);
                    SpawnTimed(AbilityVisual.HeraclesHitEffect, heracles, -1, null, 2f, hitWorld, Quaternion.identity);
                    if (localOwned) FollowCamera.Shake(22f, 0.45f);
                }
            }

            if (e.Animation != null && e.Animation[slamClip] != null)
            {
                if (e.Clip != slamClip) Play(e, slamClip, HeraclesCharge.StrikeAnimRate * heracles.TimeScale, heracles.TimeScale);
                e.Animation[slamClip].speed = HeraclesCharge.StrikeAnimRate * heracles.TimeScale;
            }
            mv.SeenHeraclesStage = hc.Stage;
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
                var st = clip != null && e.Animation != null ? e.Animation[clip] : null;
                if (st != null)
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
                        if (e.Bodygroups != null) e.Bodygroups.ApplyAt(st.clip, st.time);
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
