using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class MasterLoadoutView : IUnitLoadoutView
        {
            public Transform Gun, HandHit, Gems;
            public VfxPlayer.Effect SealQPreview, IlyaCastFx, HeraclesAppearFx, HeraclesRoarFx;
            public int SeenSealQPreview, SeenSealQArrival, SeenSealD;
            public int SeenKiritsuguDash, SeenKiritsuguShot, SeenKiritsuguHit;
            public float KiritsuguHideRemaining;
            public bool RinCastAnimActive;
            public int SeenIlyaStart, SeenIlyaComplete;
            public int SeenHeraclesSummon, SeenHeraclesRoar, SeenHeraclesCharge, SeenHeraclesGrab, SeenHeraclesFollowup, SeenHeraclesSlam;
            public HeraclesStage SeenHeraclesStage;
            public bool HeraclesFollowupRingSpawned;
            public float HeraclesDragDustAccum;
            public int SeenLenSummon, SeenLenCatDash, SeenLenCatHit, SeenLenPause, SeenLenCarry, SeenLenTrapHit;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                SeenSealQPreview = SealDelayedTeleport.Of(unit)?.PreviewEvent ?? 0;
                SeenSealQArrival = SealDelayedTeleport.Of(unit)?.ArrivalEvent ?? 0;
                SeenSealD = SealProtection.Of(unit)?.ProtectEvent ?? 0;

                var ks = KiritsuguShot.Of(unit);
                SeenKiritsuguDash = ks?.DashEvent ?? 0;
                SeenKiritsuguShot = ks?.ShotEvent ?? 0;
                SeenKiritsuguHit = ks?.HitEvent ?? 0;
                if (resetActive) { KiritsuguHideRemaining = 0f; RinCastAnimActive = false; }

                var ib = IlyasvielBlessing.Of(unit);
                SeenIlyaStart = ib?.CastStartEvent ?? 0;
                SeenIlyaComplete = ib?.CompleteEvent ?? 0;

                var hc = HeraclesCharge.Of(unit) ?? HeraclesCharge.Of(drawnWorld?.GetUnit(unit.OwnerUnitId));
                SeenHeraclesSummon = hc?.SummonEvent ?? 0;
                SeenHeraclesRoar = hc?.RoarEvent ?? 0;
                SeenHeraclesCharge = hc?.ChargeEvent ?? 0;
                SeenHeraclesGrab = hc?.GrabEvent ?? 0;
                SeenHeraclesFollowup = hc?.FollowupStartEvent ?? 0;
                SeenHeraclesSlam = hc?.SlamEvent ?? 0;
                SeenHeraclesStage = hc?.Stage ?? HeraclesStage.None;
                if (resetActive)
                {
                    HeraclesFollowupRingSpawned = hc != null && hc.Stage == HeraclesStage.FollowupSlam
                        && hc.StageElapsed >= HeraclesCharge.FollowupRingTime;
                    HeraclesDragDustAccum = 0f;
                }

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
                HeraclesFollowupRingSpawned = false; HeraclesDragDustAccum = 0f;
                KiritsuguHideRemaining = 0f;
                RinCastAnimActive = false;
                CleanupShiro();
            }

            static void HandleRinFieldCue(
                UnitViews owner, MasterLoadoutView mv, Entry e, Unit unit,
                RinBoundedField rf, in SimEvent ev, bool own, bool hidden)
            {
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = owner.boundClient?.World?.GetUnit(owner.boundClient.OwnUnitId);
                int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
                bool friendly = own || unit.Team == ownTeam;

                switch (ev.SecondaryId)
                {
                    case RinBoundedField.CueCastStart:
                    {
                        if (!hidden)
                            PlaySound(e, "Masters/rin_f_gem_voice");
                        if (posVisible)
                        {
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, rf.FieldRadius, Mathf.Max(0.25f, rf.CastTimeFor(unit)),
                                friendly ? new Color(0.18f, 0.76f, 1.00f, 0.48f) : new Color(0.98f, 0.16f, 0.22f, 0.48f),
                                friendly ? new Color(0.42f, 0.96f, 0.88f, 0.84f) : new Color(1.00f, 0.54f, 0.22f, 0.84f),
                                dashed: true, endScale: 1.0f);
                        }
                        break;
                    }
                    case RinBoundedField.CueFieldDeploy:
                    {
                        if (!hidden)
                        {
                            var hand = mv.Gems != null ? mv.Gems : (mv.Gun != null ? mv.Gun : e.Transform);
                            bool isBone = mv.Gems != null || mv.Gun != null;
                            var flash = owner.SpawnTimed(AbilityVisual.RinShotStartEffect, unit, unit.Id, hand, 0.45f, hand.position, e.Transform.rotation, boneAttachment: isBone);
                            flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        }
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_gem", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, minDist: 22f, maxDist: 105f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, rf.FieldRadius, 0.42f,
                                friendly ? new Color(0.18f, 0.76f, 1.00f, 0.62f) : new Color(0.98f, 0.14f, 0.18f, 0.62f),
                                friendly ? new Color(0.98f, 0.88f, 0.44f, 0.92f) : new Color(1.00f, 0.56f, 0.24f, 0.92f),
                                dashed: false, endScale: 1.08f);
                        }
                        break;
                    }
                    case RinBoundedField.CueBoundaryBlast:
                    {
                        RinBoundedFieldView.NotifyImpact(unit.Id, worldPos);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_hit", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, minDist: 20f, maxDist: 95f);
                            SpawnRinGemExplosion(owner, unit, worldPos + Vector3.up * 0.85f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 115f, 0.36f,
                                friendly ? new Color(0.22f, 0.82f, 1.00f, 0.70f) : new Color(1.00f, 0.18f, 0.22f, 0.70f),
                                friendly ? new Color(0.96f, 0.92f, 0.54f, 0.96f) : new Color(1.00f, 0.62f, 0.26f, 0.96f),
                                dashed: false, endScale: 1.45f);
                        }
                        break;
                    }
                    case RinBoundedField.CueBoundaryBreak:
                    {
                        RinBoundedFieldView.NotifyImpact(unit.Id, worldPos);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_hit", worldPos, unit.TimeScale * 1.15f, unit.Id, volumeScale: 0.92f, minDist: 20f, maxDist: 95f);
                            owner.SpawnTimed(AbilityVisual.RinShotStartEffect, unit, -1, null, 0.45f, worldPos + Vector3.up * 1.10f, Quaternion.identity, destroyImmediate: false);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 110f, 0.36f,
                                new Color(1.00f, 0.84f, 0.44f, 0.58f),
                                new Color(1.00f, 0.96f, 0.78f, 0.94f),
                                dashed: true, endScale: 1.60f);
                        }
                        break;
                    }
                    case RinBoundedField.CueProjectileBlocked:
                    {
                        RinBoundedFieldView.NotifyImpact(unit.Id, worldPos);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_hit", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.62f, minDist: 16f, maxDist: 80f);
                            owner.SpawnTimed(AbilityVisual.RinShotStartEffect, unit, -1, null, 0.40f, worldPos + Vector3.up * 1.15f, Quaternion.identity, destroyImmediate: false);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 72f, 0.26f,
                                friendly ? new Color(0.24f, 0.90f, 0.94f, 0.55f) : new Color(0.98f, 0.14f, 0.28f, 0.55f),
                                friendly ? new Color(0.86f, 0.98f, 1.00f, 0.90f) : new Color(1.00f, 0.60f, 0.30f, 0.90f),
                                dashed: false, endScale: 1.35f);
                        }
                        break;
                    }
                }
            }

            // RinStoneEffect's root particle is the intact flying gem model (lifespan 99s), while all 7 shatter/fire
            // explosion children live on EndCap. Trigger EndCap immediately and clear the root gem so only the burst plays.
            static void SpawnRinGemExplosion(UnitViews owner, Unit unit, Vector3 worldPos)
            {
                var fx = owner.SpawnTimed(AbilityVisual.RinStoneEffect, unit, -1, null, 1.5f, worldPos, Quaternion.identity, destroyImmediate: true);
                if (fx != null)
                {
                    fx.Stop();
                    fx.System?.Particles.Clear();
                }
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
                return ShowHeraclesSummon(e, drawnWorld, unit, localOwned, hidden, viewer);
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

            if (RinBoundedField.Of(unit) is RinBoundedField rf)
            {
                bool activeStanding = unit.MasterState == MasterState.Active && !unit.IsStunned;
                bool casting = activeStanding && unit.Casting == rf;
                bool lingering = activeStanding && mv.RinCastAnimActive && MasterCoreAbility.Of(unit)?.HasReturnTimer == true;
                if (casting || lingering)
                {
                    float castDur = Mathf.Max(0.05f, rf.CastTimeFor(unit));
                    float rate = (casting ? 0.34f / castDur : 1.0f) * unit.TimeScale;
                    if (!mv.RinCastAnimActive || e.Clip != "rin_stones")
                    {
                        mv.RinCastAnimActive = true;
                        if (PlayFromStart(e, "rin_stones", rate, unit.TimeScale, fadeOverride: 0f)
                            && e.Animation != null && e.Animation["rin_stones"] is AnimationState st)
                            st.wrapMode = WrapMode.ClampForever;
                    }
                    else if (e.Animation != null && e.Animation["rin_stones"] is AnimationState st)
                    {
                        st.wrapMode = WrapMode.ClampForever;
                        st.speed = rate;
                    }
                    return true;
                }
                mv.RinCastAnimActive = false;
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
            if (ShowShiroMaster(e, mv, unit, hidden)) return true;
            return false;
        }

        const float HeraclesDragDustInterval = 0.04f;
        const float HeraclesGroundVfxLift = 0.08f;

        void SpawnHeraclesChargeStartFx(Entry e, Unit heracles)
        {
            float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
            var pos = e.Transform.position;
            var rot = e.Transform.rotation;
            var fwd = rot * Vector3.forward;

            PlaySound(e, "Masters/Heracles/LTL-SC");
            PlaySound(e, "Masters/Heracles/YR-E");

            var dust = SpawnTimed(AbilityVisual.HeraclesDashDustEffect, heracles, -1, null, 1.55f, pos, rot);
            if (dust != null) { dust.Scale = 1.10f; dust.SetSequence(0); }

            var backPos = pos - fwd * (200f * wc3Meters);
            backPos.y = WorldScale.GroundY(backPos.x, backPos.z) + HeraclesGroundVfxLift;

            var cf = SpawnTimed(AbilityVisual.HeraclesDashBurstEffect, heracles, -1, null, 1.00f, backPos, rot);
            if (cf != null) { cf.Scale = 0.80f; cf.SetSequence(0); }

            var wave = SpawnTimed(AbilityVisual.HeraclesDashWaveEffect, heracles, -1, null, 3.00f, backPos, rot);
            if (wave != null) { wave.Scale = 0.80f; wave.SetSequence(0); }

            var ringPos = pos + Vector3.up * (85f * wc3Meters);
            var ring = SpawnTimed(AbilityVisual.HeraclesDashRingEffect, heracles, -1, null, 0.65f, ringPos, rot * Quaternion.Euler(90f, 0f, 0f));
            if (ring != null) { ring.Scale = 1.15f; ring.SetSequence(0); }
        }

        void SpawnHeraclesChestHit(Unit heracles, int targetId)
        {
            Entry victim = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                SpawnWc3ChestEffect(AbilityVisual.HeraclesHitChestEffect, heracles, targetId, victim, 1.20f);
        }

        void SpawnHeraclesSlamChestHits(Simulation drawnWorld, Unit heracles, HeraclesCharge hc)
        {
            if (drawnWorld == null || hc == null) return;
            float r2 = hc.AoeRadius * hc.AoeRadius;
            var units = drawnWorld.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || !u.IsTargetable || u.Team == heracles.Team) continue;
                if (System.Numerics.Vector2.DistanceSquared(u.Position, hc.HitPosition) > r2) continue;
                SpawnHeraclesChestHit(heracles, u.Id);
            }
        }

        void SpawnHeraclesFollowupSlamFx(Entry e, Simulation drawnWorld, Unit heracles, HeraclesCharge hc, Vector3 hitWorld, Quaternion rot)
        {
            PlaySound(e, "Masters/Heracles/YR-Hit4");
            var groundPos = hitWorld + Vector3.up * HeraclesGroundVfxLift;
            var crack = SpawnTimed(AbilityVisual.HeraclesSlamCrackEffect, heracles, -1, null, 3.55f, groundPos, rot);
            if (crack != null) { crack.Scale = 2.23f; crack.SetSequence(0); }

            var crater = SpawnTimed(AbilityVisual.HeraclesFollowupCraterEffect, heracles, -1, null, 5.50f, groundPos, rot);
            if (crater != null) { crater.Scale = 1.55f; crater.SetSequence(0); }

            SpawnHeraclesSlamChestHits(drawnWorld, heracles, hc);
        }

        void SpawnHeraclesRSlamFx(Entry e, Simulation drawnWorld, Unit heracles, HeraclesCharge hc, Vector3 hitWorld, Quaternion rot)
        {
            PlaySound(e, "Masters/Heracles/YR-Hit4");
            var groundPos = hitWorld + Vector3.up * HeraclesGroundVfxLift;
            var crack = SpawnTimed(AbilityVisual.HeraclesSlamCrackEffect, heracles, -1, null, 3.55f, groundPos, rot);
            if (crack != null) { crack.Scale = 2.30f; crack.SetSequence(0); }

            var sandy = SpawnTimed(AbilityVisual.HeraclesSlamSandyCrackEffect, heracles, -1, null, 5.10f, groundPos, rot);
            if (sandy != null) { sandy.Scale = 1.65f; sandy.SetSequence(0); }

            var crater = SpawnTimed(AbilityVisual.HeraclesFollowupCraterEffect, heracles, -1, null, 5.50f, groundPos, rot);
            if (crater != null) { crater.Scale = 1.65f; crater.SetSequence(0); }

            SpawnHeraclesSlamChestHits(drawnWorld, heracles, hc);
        }

        static Quaternion HeraclesFacingRot(System.Numerics.Vector2 facing, Quaternion fallback) =>
            WorldScale.ToRotation(facing, fallback);

        bool ShowHeraclesSummon(Entry e, Simulation drawnWorld, Unit heracles, bool localOwned, bool hidden, Unit viewer)
        {
            var mv = EnsureMaster(e);
            var master = drawnWorld.GetUnit(heracles.OwnerUnitId);
            var hc = HeraclesCharge.Of(master);
            if (hc != null)
            {
                if (hc.RoarEvent < mv.SeenHeraclesRoar) mv.SeenHeraclesRoar = hc.RoarEvent;
                if (hc.ChargeEvent < mv.SeenHeraclesCharge) mv.SeenHeraclesCharge = hc.ChargeEvent;
                if (hc.GrabEvent < mv.SeenHeraclesGrab) mv.SeenHeraclesGrab = hc.GrabEvent;
                if (hc.FollowupStartEvent < mv.SeenHeraclesFollowup) mv.SeenHeraclesFollowup = hc.FollowupStartEvent;
                if (hc.SlamEvent < mv.SeenHeraclesSlam) mv.SeenHeraclesSlam = hc.SlamEvent;
            }
            if (hc == null || !heracles.IsAlive || hc.Stage == HeraclesStage.None)
            {
                mv.HeraclesAppearFx?.Destroy(); mv.HeraclesAppearFx = null;
                mv.HeraclesRoarFx?.Destroy(); mv.HeraclesRoarFx = null;
                mv.SeenHeraclesStage = HeraclesStage.None;
                mv.HeraclesFollowupRingSpawned = false;
                mv.HeraclesDragDustAccum = 0f;
                return false;
            }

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
                    if (localOwned) FollowCamera.Shake(16f, 0.8f);
                }
            }
            if (hc.Stage == HeraclesStage.Roar)
            {
                SyncLoopEffect(ref mv.HeraclesRoarFx, !hidden, AbilityVisual.HeraclesRoarEffect, heracles.Id,
                    e.Transform.position, e.Transform.rotation, destroyOnEnd: hidden);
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

            if (hc.ChargeEvent > mv.SeenHeraclesCharge)
            {
                mv.SeenHeraclesCharge = hc.ChargeEvent;
                if (!hidden)
                {
                    SpawnHeraclesChargeStartFx(e, heracles);
                    PlayFromStart(e, "spell_two", heracles.TimeScale * (heracles.Dash?.Clock.Scale ?? 1f), heracles.TimeScale);
                    if (localOwned) FollowCamera.Shake(6f, 0.35f);
                }
            }
            if (hc.Stage == HeraclesStage.Charge)
            {
                Play(e, "spell_two", heracles.TimeScale * (heracles.Dash?.Clock.Scale ?? 1f), heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (hc.GrabEvent > mv.SeenHeraclesGrab)
            {
                mv.SeenHeraclesGrab = hc.GrabEvent;
                mv.HeraclesDragDustAccum = 0f;
                if (!hidden)
                {
                    PlaySound(e, "Masters/Heracles/YR-W3");
                    PlaySound(e, "Items/Strashilka/K-UW-W2ZQ");
                    SpawnHeraclesChestHit(heracles, hc.GrabbedUnitId);
                    PlayFromStart(e, "spell_two", heracles.TimeScale, heracles.TimeScale);
                }
            }
            if (hc.Stage == HeraclesStage.GrabDrag)
            {
                if (!hidden && hc.StageElapsed <= HeraclesCharge.GrabDragMoveDuration)
                {
                    mv.HeraclesDragDustAccum += frameDt * heracles.TimeScale;
                    if (mv.HeraclesDragDustAccum >= HeraclesDragDustInterval)
                    {
                        mv.HeraclesDragDustAccum %= HeraclesDragDustInterval;
                        Entry victim = hc.GrabOwned && (uint)hc.GrabbedUnitId < (uint)entries.Count ? entries[hc.GrabbedUnitId] : null;
                        var dustPos = victim != null && victim.Transform != null
                            ? victim.Transform.position
                            : e.Transform.position + e.Transform.forward * (HeraclesCharge.GrabCarryOffset * WorldScale.MetersPerUnit);
                        dustPos.y = WorldScale.GroundY(dustPos.x, dustPos.z);
                        var dust = SpawnTimed(AbilityVisual.HeraclesDragDustEffect, heracles, -1, null, 2.10f, dustPos,
                            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                        if (dust != null) dust.Stop();
                    }
                }

                Play(e, "spell_two", heracles.TimeScale, heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (hc.FollowupStartEvent > mv.SeenHeraclesFollowup)
            {
                mv.SeenHeraclesFollowup = hc.FollowupStartEvent;
                mv.HeraclesFollowupRingSpawned = false;
                if (!hidden)
                {
                    PlaySound(e, "Masters/Heracles/YR-W3");
                    PlayFromStart(e, "spell_five", heracles.TimeScale, heracles.TimeScale);
                }
            }
            if (hc.Stage == HeraclesStage.FollowupSlam)
            {
                if (!mv.HeraclesFollowupRingSpawned && hc.StageElapsed >= HeraclesCharge.FollowupRingTime)
                {
                    mv.HeraclesFollowupRingSpawned = true;
                    if (!hidden)
                    {
                        float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
                        var rot = HeraclesFacingRot(hc.EndFacing, e.Transform.rotation);
                        var ringPos = e.Transform.position + Vector3.up * (10f * wc3Meters);
                        var ring = SpawnTimed(AbilityVisual.HeraclesFollowupRingEffect, heracles, -1, null, 0.50f, ringPos, rot);
                        if (ring != null) { ring.Scale = 4.10f; ring.SetSequence(0); }
                    }
                }

                if (hc.SlamEvent > mv.SeenHeraclesSlam)
                {
                    mv.SeenHeraclesSlam = hc.SlamEvent;
                    if (!hidden)
                    {
                        var hitWorld = WorldScale.ToWorld(hc.HitPosition);
                        var rot = HeraclesFacingRot(hc.EndFacing, e.Transform.rotation);
                        SpawnHeraclesFollowupSlamFx(e, drawnWorld, heracles, hc, hitWorld, rot);
                        if (localOwned || (viewer != null && hc.GrabbedUnitId == viewer.Id))
                            FollowCamera.Shake(24f, 0.55f);
                    }
                }

                float ewRate = hc.StageElapsed >= HeraclesCharge.FollowupSlamTime
                    ? HeraclesCharge.GrabHitstopRate
                    : hc.StageElapsed >= HeraclesCharge.FollowupFreezeStart && hc.StageElapsed < HeraclesCharge.FollowupFreezeEnd
                        ? HeraclesCharge.FollowupFreezeRate
                        : 1.0f;
                float ewSpeed = ewRate * heracles.TimeScale;
                if (e.Animation != null && e.Animation["spell_five"] != null)
                {
                    if (e.Clip != "spell_five") Play(e, "spell_five", ewSpeed, heracles.TimeScale);
                    e.Animation["spell_five"].speed = ewSpeed;
                }
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            const string plainSlamClip = "spell_three";
            if (mv.SeenHeraclesStage != hc.Stage && hc.Stage == HeraclesStage.StrikeWindup)
                PlayFromStart(e, plainSlamClip, HeraclesCharge.StrikeAnimRate * heracles.TimeScale, heracles.TimeScale);

            if (hc.SlamEvent > mv.SeenHeraclesSlam)
            {
                mv.SeenHeraclesSlam = hc.SlamEvent;
                if (!hidden)
                {
                    var hitWorld = WorldScale.ToWorld(hc.HitPosition);
                    var rot = HeraclesFacingRot(hc.EndFacing, e.Transform.rotation);
                    SpawnHeraclesRSlamFx(e, drawnWorld, heracles, hc, hitWorld, rot);
                    if (localOwned) FollowCamera.Shake(20f, 0.50f);
                }
            }

            float plainSpeed = (hc.Stage == HeraclesStage.Linger ? HeraclesCharge.GrabHitstopRate : HeraclesCharge.StrikeAnimRate) * heracles.TimeScale;
            if (e.Animation != null && e.Animation[plainSlamClip] != null)
            {
                if (e.Clip != plainSlamClip) Play(e, plainSlamClip, plainSpeed, heracles.TimeScale);
                e.Animation[plainSlamClip].speed = plainSpeed;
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
