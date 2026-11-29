using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        float ResolveUnitClock(int unitId) =>
            (uint)unitId < (uint)entries.Count && entries[unitId].Transform != null && entries[unitId].Transform.gameObject.activeSelf
                ? entries[unitId].CurrentTimeScale
                : ViewClock.GlobalTimeScale;

        Unit ResolveDrawnUnit(int unitId) =>
            (uint)unitId < (uint)entries.Count ? entries[unitId].CurrentUnit : null;

        internal bool TryGetPickCapsule(int unitId, Unit unit, out Vector3 bottom, out Vector3 top, out float radius)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            if (e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.Hidden)
            {
                bottom = top = default;
                radius = 0f;
                return false;
            }

            float bodyHeight;
            if (unit != null && unit.Kind == UnitKind.Ward)
            {
                bodyHeight = 1.15f;
                radius = 0.42f;
            }
            else if (unit != null && unit.Loadout == Loadouts.StrashilkaMine)
            {
                bodyHeight = 0.85f;
                radius = 0.45f;
            }
            else if (unit != null && unit.Kind == UnitKind.Master && unit.MasterIsLenCat)
            {
                bodyHeight = 0.90f;
                radius = 0.45f;
            }
            else if (unit != null && unit.Kind == UnitKind.Master)
            {
                bodyHeight = Mathf.Clamp(e.HeadHeight - 0.35f, 1.50f, 2.30f);
                radius = 0.50f;
            }
            else
            {
                bodyHeight = Mathf.Clamp(e.HeadHeight - 0.35f, 1.65f, 2.50f);
                radius = 0.58f;
            }

            var basePos = e.Transform.position;
            bottom = basePos + Vector3.up * radius;
            top = basePos + Vector3.up * Mathf.Max(radius, bodyHeight - radius);
            return true;
        }

        public void ConsumeCallouts(List<CombatCallout> target)
        {
            target.Clear();
            if (pendingCallouts.Count == 0) return;
            target.AddRange(pendingCallouts);
            pendingCallouts.Clear();
        }

        void AddCallout(int unitId, Vector3 worldPosition, CombatCalloutKind kind)
        {
            if (pendingCallouts.Count >= 24) pendingCallouts.RemoveAt(0);
            pendingCallouts.Add(new CombatCallout(unitId, worldPosition, kind));
        }

        static void MarkSeen(Entry e, Simulation drawnWorld, Unit unit, bool resetActive = true)
        {
            uint maxEventId = 0;
            var events = drawnWorld.Events;
            for (int i = 0; i < events.Count; i++)
                if (events[i].UnitId == unit.Id && events[i].Id > maxEventId) maxEventId = events[i].Id;
            e.SeenEventId = maxEventId;
            e.SeenCast = unit.LastCastTick;
            e.SeenExecute = unit.LastExecuteTick;
            e.SeenCastAbility = unit.LastCastAbility;
            e.SeenExecuteAbility = unit.LastExecuteAbility;
            e.SeenDashEnd = unit.LastDashEndTick;
            e.SeenDashAbility = unit.LastDashAbility;
            e.SeenParry = unit.LastParriedTick;
            e.SeenBlink = unit.LastBlinkTick;
            e.SeenTeleportTick = unit.LastTeleportTick;
            e.SeenAttackTick = unit.LastAttackTick;
            e.SeenDefenseTick = drawnWorld.Tick;
            e.SeenItemUseTick = drawnWorld.Tick;
            e.SeenItemUseId = -1;
            e.SeenRelicTick = drawnWorld.Tick;
            e.SeenItemEffectTick = drawnWorld.Tick;
            e.SeenItemEffectId = -1;
            // Created by ChatGPT/Codex.
            e.SeenPassiveProc = IkkiD.Of(unit)?.LastProcTick ?? -1;
            // Created by ChatGPT/Codex: joining or changing controlled heroes does not replay old T impacts.
            var t = IkkiT.Of(unit);
            e.SeenTCastId = t?.CastId ?? 0;
            e.SeenTStrike = t?.StrikeEvent ?? 0;
            e.SeenTSecond = t?.SecondHitEvent ?? 0;
            if (resetActive)
            {
                e.SeenTStrikeCastId = 0;
                e.TGhostRemaining = 0;
                e.TStage = HeavySlashStage.None;
            }
            // Created by ChatGPT/Codex: don't replay old F-F bursts when joining or switching test heroes.
            var ff = IkkiFF.Of(unit);
            e.SeenFFSequence = ff?.SequenceId ?? 0; e.SeenFFStrike = ff?.StrikeEvent ?? 0;
            if (resetActive) e.FFStage = BoostDashStage.None;
            var ikkiG = IkkiCombo.Of(unit);
            e.SeenIkkiComboCast = ikkiG?.CastEvent ?? 0;
            e.SeenIkkiComboActivate = ikkiG?.ActivateEvent ?? 0;
            if (resetActive) e.IkkiComboCasting = false;
            // Created by ChatGPT/Codex: historical contacts are silent on join and when switching test heroes.
            if (resetActive) e.HeardFFVictims.Clear();
            if (ff != null) e.HeardFFVictims.UnionWith(ff.HitTargetIds);
            // Created by ChatGPT/Codex: binding to a unit is silent for already-observed finishers.
            var d = ZenitsuD.Of(unit);
            e.SeenZenitsuFinisher = d?.LastFinisherTick ?? -1;
            e.SeenZenitsuBurst = d?.LastBurstTick ?? -1;
            // Created by ChatGPT/Codex.
            var air = ZenitsuE.Of(unit);
            e.SeenEHit = air?.LastHitTick ?? -1;
            e.SeenEAir = air?.LastAirTick ?? -1;
            e.SeenEDrop = air?.Falling == true ? air.LastAirTick : -1;
            e.SeenELand = air?.LastLandTick ?? -1;
            // Created by ChatGPT/Codex: joining does not replay R's old impacts.
            var launch = ZenitsuR.Of(unit);
            e.SeenRAir = launch?.LastAirTick ?? -1;
            e.SeenRRelease = unit.LastExecuteTick;
            e.RHitCount = launch?.HitTargets.Count ?? 0;
            // Created by ChatGPT/Codex: historical T events stay silent when joining.
            var dance = ZenitsuT.Of(unit);
            e.SeenDanceRelease = dance?.LastReleaseTick ?? -1;
            e.SeenDanceOpening = dance?.LastOpeningTick ?? -1;
            e.DanceHitCount = dance?.HitTargets.Count ?? 0;
            // Created by ChatGPT/Codex: joining or switching heroes does not replay combo explosions.
            var combo = ZenitsuCombo.Of(unit);
            e.SeenComboBlink = combo?.BlinkEvent ?? 0;
            e.SeenComboBlast = combo?.LastBlastTick ?? -1;
            e.SeenComboLightning = combo?.LastLightningTick ?? -1;
            e.SeenComboCast = unit.LastCastTick;
            // Created by ChatGPT/Codex: old release/strike sounds stay silent on join and control transfer.
            var godspeed = ZenitsuF.Of(unit);
            e.SeenFRelease = godspeed?.LastReleaseTick ?? -1;
            e.SeenFStrike = godspeed?.LastStrikeTick ?? -1;
            if (resetActive) e.HeardGodspeedVictims.Clear();
            if (godspeed != null) e.HeardGodspeedVictims.UnionWith(godspeed.HitTargets);

            e.SeenSealQPreview = SealDelayedTeleport.Of(unit)?.PreviewEvent ?? 0;
            e.SeenSealQArrival = SealDelayedTeleport.Of(unit)?.ArrivalEvent ?? 0;
            e.SeenSealW = SealShortTeleport.Of(unit)?.TeleportEvent ?? 0;
            e.SeenSealE = SealRecoveryBurst.Of(unit)?.BurstEvent ?? 0;
            e.SeenSealD = SealProtection.Of(unit)?.ProtectEvent ?? 0;

            var ks = KiritsuguShot.Of(unit);
            e.SeenKiritsuguDash = ks?.DashEvent ?? 0;
            e.SeenKiritsuguShot = ks?.ShotEvent ?? 0;
            e.SeenKiritsuguHit = ks?.HitEvent ?? 0;
            if (resetActive) e.KiritsuguHideRemaining = 0f;

            var rb = RinBarrage.Of(unit);
            e.SeenRinStart = rb?.CastStartEvent ?? 0;
            e.SeenRinShot = rb?.ShotEvent ?? 0;
            e.SeenRinStones = rb?.StonesReleaseEvent ?? 0;
            e.SeenRinHit = rb?.HitEvent ?? 0;
            if (resetActive) e.SeenRinAnimCycle = -1;

            var ib = IlyasvielBlessing.Of(unit);
            e.SeenIlyaStart = ib?.CastStartEvent ?? 0;
            e.SeenIlyaComplete = ib?.CompleteEvent ?? 0;

            var hc = HeraclesCharge.Of(unit);
            e.SeenHeraclesSummon = hc?.SummonEvent ?? 0;
            e.SeenHeraclesRoar = hc?.RoarEvent ?? 0;
            e.SeenHeraclesSlam = hc?.SlamEvent ?? 0;
            e.SeenHeraclesStage = hc?.Stage ?? HeraclesStage.None;

            var ld = LenDream.Of(unit);
            var lcd = LenCatDash.Of(unit);
            var ls = LenSwap.Of(unit);
            e.SeenLenSummon = ld?.SummonEvent ?? 0;
            e.SeenLenCatDash = lcd?.CatDashEvent ?? 0;
            e.SeenLenCatHit = lcd?.CatHitEvent ?? 0;
            e.SeenLenPause = lcd?.PauseEvent ?? 0;
            e.SeenLenCarry = lcd?.CarryDashEvent ?? 0;
            e.SeenLenTrapHit = lcd?.TrapHitEvent ?? 0;
            e.SeenLenSwap = ls?.SwapEvent ?? 0;
        }

        /// <summary>
        /// A new cast start plays the ability's clip from its first frame; a new completion spawns its
        /// effect at the drawn unit. Re-simulated predictions repeat the same ticks, so each shows once.
        /// </summary>
        // shortcut: a cast the server later rejects (mispredicted) still shows its clip and effect.
        void ShowCastEvents(Entry e, Simulation drawnWorld, Unit unit, bool usePredicted, bool ownShake, bool hidden)
        {
            var events = drawnWorld.Events;
            var boostLook = AbilityVisual.BoostOf(unit);
            if (!usePredicted)
            {
                // Remote units run on a monotonic interpolated timeline: SimEvent.Id delivers every rapid cue in order,
                // even across 30 Hz snapshot gaps, skipped frames or packet loss bursts.
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id || ev.Id <= e.SeenEventId) continue;
                    e.SeenEventId = ev.Id;
                    DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                }
            }
            else
            {
                // Predicted units run on a mirror whose timeline can shift by a few ticks on reconciliation:
                // consume events in order with per-kind shift guards so adjacent instant casts fire without double-playing.
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id) continue;
                    switch (ev.Kind)
                    {
                        case SimEventKind.CastStart:
                            if (IsNew(unit, ev.AbilityIndex, ev.Tick, ref e.SeenCastAbility, ref e.SeenCast))
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            break;
                        case SimEventKind.CastExecute:
                            if (IsNew(unit, ev.AbilityIndex, ev.Tick, ref e.SeenExecuteAbility, ref e.SeenExecute))
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            break;
                        case SimEventKind.DashEnd:
                            if (IsNew(unit, ev.AbilityIndex, ev.Tick, ref e.SeenDashAbility, ref e.SeenDashEnd))
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            break;
                        case SimEventKind.Parry:
                            if (ev.Tick > e.SeenParry)
                            {
                                bool shifted = e.SeenParry >= 0 && ev.Tick - e.SeenParry < ParryRepeatSeconds / Simulation.TickDt;
                                e.SeenParry = ev.Tick;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.Blink:
                            if (ev.Tick > e.SeenBlink)
                            {
                                bool shifted = e.SeenBlink >= 0 && ev.Tick - e.SeenBlink < 6;
                                e.SeenBlink = ev.Tick;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.DefenseBlocked:
                        case SimEventKind.DefenseParried:
                        case SimEventKind.DefensePierced:
                            if (ev.Tick > e.SeenDefenseTick || ev.Kind != e.SeenDefenseKind)
                            {
                                bool shifted = ev.Kind == e.SeenDefenseKind && e.SeenDefenseTick >= 0 && ev.Tick - e.SeenDefenseTick < 6;
                                e.SeenDefenseTick = ev.Tick;
                                e.SeenDefenseKind = ev.Kind;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.ItemUse:
                            if (ev.Tick > e.SeenItemUseTick || ev.AbilityIndex != e.SeenItemUseId)
                            {
                                bool shifted = ev.AbilityIndex == e.SeenItemUseId && e.SeenItemUseTick >= 0 && ev.Tick - e.SeenItemUseTick < 6;
                                e.SeenItemUseTick = ev.Tick;
                                e.SeenItemUseId = ev.AbilityIndex;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.RelicAcquired:
                            if (ev.Tick > e.SeenRelicTick)
                            {
                                e.SeenRelicTick = ev.Tick;
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.ItemEffect:
                            if (ev.Tick > e.SeenItemEffectTick || ev.AbilityIndex != e.SeenItemEffectId)
                            {
                                bool shifted = ev.AbilityIndex == e.SeenItemEffectId && e.SeenItemEffectTick >= 0 && ev.Tick - e.SeenItemEffectTick < 6;
                                e.SeenItemEffectTick = ev.Tick;
                                e.SeenItemEffectId = ev.AbilityIndex;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                    }
                }
            }
            bool boosted = !hidden && CombatBoostModifier.Of(unit) != null;
            if (boosted && e.BoostFx == null && boostLook?.BoostEffect != null)
            {
                e.BoostFx = VfxPlayer.Play(boostLook.BoostEffect, e.Transform.position, e.Transform.rotation);
                if (e.BoostFx != null)
                {
                    e.BoostFx.BindClock(unit.Id);
                    follows.Add((e.BoostFx, e.Transform, e, unit.Id));
                }
            }
            else if (!boosted && e.BoostFx != null)
            {
                if (e.BoostFx.IsAlive) e.BoostFx.Stop();
                e.BoostFx = null;
            }
            // A dash that ends without an event the view saw (resync) must not hold its clip forever.
            if (float.IsPositiveInfinity(e.ActionRemaining) && unit.Dash == null) e.ActionRemaining = 0f;
        }

        void DispatchSimEvent(Entry e, Unit unit, SimEvent ev, bool own, bool hidden, AbilityVisual boostLook)
        {
            switch (ev.Kind)
            {
                case SimEventKind.CastStart:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    if (!hidden) PlaySound(e, visual?.CastSound);
                    if (!hidden && visual != null && ev.AbilityIndex >= 0 && unit.Abilities[ev.AbilityIndex] is ZenitsuD)
                        SpawnTimed(ZenitsuBreath, unit, unit.Id, e.Breath, 1.6f, e.Transform.position, e.Transform.rotation, boneAttachment: e.Breath != null);
                    if (!hidden && visual != null && ev.AbilityIndex >= 0 && unit.Abilities[ev.AbilityIndex] is Core.IkkiF)
                        ShowIkkiFCastStart(e, unit);
                    if (visual?.Clip != null && ev.AbilityIndex >= 0 && PlayFromStart(e, visual.Clip, visual.Rate * unit.TimeScale, unit.TimeScale))
                    {
                        e.ActionBaseRate = visual.Rate;
                        e.ActionRemaining = unit.Abilities[ev.AbilityIndex].CastTimeFor(unit) + visual.Tail;
                        e.PlayOutRate = visual.PlayOutRate;
                    }
                    break;
                }
                case SimEventKind.CastExecute:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    if (!hidden)
                    {
                        PlaySound(e, visual?.ExecuteSound);
                        if (visual?.DashSound != null && (unit.Dash?.AbilityIndex == ev.AbilityIndex
                            || (unit.LastDashAbility == ev.AbilityIndex && unit.LastDashEndTick >= ev.Tick)))
                            PlaySound(e, visual.DashSoundAlt != null && Random.Range(0, 2) == 0 ? visual.DashSoundAlt : visual.DashSound);
                        if (visual?.Effect != null) Spawn(e, unit, visual.Effect, visual.EffectFollows, visual.SetControlPoints, visual.EffectAhead);
                        if (ev.AbilityIndex >= 0 && unit.Abilities[ev.AbilityIndex] is Core.IkkiF)
                            ShowIkkiFExecute(e, unit);
                    }
                    if (own && visual != null && visual.Shake > 0f) FollowCamera.Shake(visual.Shake, visual.ShakeSeconds);
                    if (visual?.DashClip != null && unit.Dash != null
                        && PlayFromStart(e, visual.DashClip, visual.DashRate * unit.TimeScale * unit.Dash.Clock.Scale, unit.TimeScale))
                        e.ActionRemaining = float.PositiveInfinity;
                    break;
                }
                case SimEventKind.DashEnd:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    bool finished = ev.DashEnd == DashEnd.Completed || ev.DashEnd == DashEnd.Hit;
                    if (finished && !hidden) PlaySound(e, visual?.FinishSound);
                    if (visual?.DashClip != null && e.Clip == visual.DashClip && unit.LastCastTick < ev.Tick)
                    {
                        if (finished && unit.IsAlive)
                        {
                            e.ActionBaseRate = visual.RecoveryRate;
                            e.Animation[visual.DashClip].speed = visual.RecoveryRate * unit.TimeScale;
                            e.ActionRemaining = visual.RecoveryLock;
                            e.PlayOutRate = visual.PlayOutRate;
                        }
                        else e.ActionRemaining = 0f;
                    }
                    if (!hidden && ev.DashEnd == DashEnd.Collide)
                        AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.65f), CombatCalloutKind.Clash);
                    if (!hidden && ev.DashEnd == DashEnd.Hit && visual?.HitEffect != null) Spawn(e, unit, visual.HitEffect, true, null);
                    if (!hidden && finished && visual?.FinishEffect != null) Spawn(e, unit, visual.FinishEffect, false, visual.SetFinishControlPoints);
                    if (finished && own && visual != null && visual.FinishShake > 0f) FollowCamera.Shake(visual.FinishShake, visual.FinishShakeSeconds);
                    break;
                }
                case SimEventKind.Parry:
                    if (!hidden)
                    {
                        if (ev.Position != default)
                            VfxPlayer.Play(AbilityVisual.ParryEffect, WorldScale.ToWorld(ev.Position), Quaternion.identity)?.BindClock(unit.Id);
                        else Spawn(e, unit, AbilityVisual.ParryEffect, false, null);
                    }
                    break;
                case SimEventKind.DefenseBlocked:
                    if (!hidden) AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.72f), CombatCalloutKind.Block);
                    break;
                case SimEventKind.DefenseParried:
                    if (!hidden)
                    {
                        Spawn(e, unit, AbilityVisual.ParryEffect, false, null);
                        AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.78f), CombatCalloutKind.Parry);
                    }
                    break;
                case SimEventKind.DefensePierced:
                    if (!hidden) AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.78f), CombatCalloutKind.Pierce);
                    break;
                case SimEventKind.Blink:
                    if (!hidden)
                    {
                        PlaySound(e, boostLook?.BlinkSound);
                        if (boostLook?.BlinkEffect != null)
                        {
                            var from = WorldScale.ToWorld(ev.Position);
                            var away = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                            VfxPlayer.Play(boostLook.BlinkEffect, from, Quaternion.LookRotation(away))?.BindClock(unit.Id);
                        }
                        if (IkkiF.Of(unit) != null || boostLook != null)
                            ShowIkkiBlink(e, unit, ev.Position);
                    }
                    break;
                case SimEventKind.ItemUse:
                    if (!hidden)
                    {
                        var itemId = (ItemId)ev.AbilityIndex;
                        if (itemId == ItemId.ZelretchSword)
                        {
                            var followAt = e.HitLocation != null ? e.HitLocation : e.Transform;
                            var at = e.HitLocation != null ? e.HitLocation.position : e.Transform.position + Vector3.up;
                            SpawnTimed("particles/items2_fx/refresher.vpcf", unit, unit.Id, followAt, 3f, at, e.Transform.rotation, positionOnly: true);
                            PlaySound(e, "Items/refresher");
                        }
                        else if (itemId == ItemId.HolyGrailAntiStun)
                        {
                            PlaySound(e, "Items/black_king_bar");
                        }
                        else if (itemId == ItemId.FatePig)
                        {
                            PlaySound(e, "Items/fate_pig_summon");
                        }
                    }
                    break;
                case SimEventKind.RelicAcquired:
                    if (!hidden && (ItemId)ev.AbilityIndex == ItemId.ZenitsuRelic)
                        PlaySound(e, "Items/zenitsu_relic");
                    break;
                case SimEventKind.ItemEffect:
                {
                    var itemId = (ItemId)ev.AbilityIndex;
                    var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                    switch (itemId)
                    {
                        case ItemId.PigBrick:
                            if (!hidden) PlaySound(e, "Items/pig_hit");
                            break;
                        case ItemId.FatePig:
                        {
                            var fx = SpawnTimed("particles/valve/techies/techies_land_mine_explode.vpcf", unit, -1, null, 3f, worldPos, Quaternion.identity);
                            fx?.SetControlPoint(0, worldPos, Quaternion.identity);
                            fx?.SetControlPoint(1, worldPos, Quaternion.identity);
                            PlaySound(e, "Items/fate_pig_explosion");
                            break;
                        }
                        case ItemId.TohsakaTokiomi:
                            if (!hidden)
                                SpawnTimed("particles/main/items/tohsaka_tokiomi/tohsaka_tokiomi.vpcf", unit, -1, null, 3f, worldPos, e.Transform.rotation);
                            break;
                        case ItemId.Bat:
                            if (!hidden)
                                SpawnTimed("particles/main/items/bat/phantom_assassin_phantom_strike_end.vpcf", unit, -1, null, 2f, worldPos, e.Transform.rotation);
                            break;
                        case ItemId.Kawarimi:
                            SpawnTimed("particles/main/items/kagebunshin/naruto_kagebunshin_poof.vpcf", unit, -1, null, 3f, worldPos, Quaternion.identity);
                            PlaySound(e, "Items/kawarimi");
                            break;
                        case ItemId.DanteClock:
                            if (!hidden) PlaySound(e, "Items/dante_finish");
                            break;
                    }
                    break;
                }
            }
        }

        sealed class ProjectileView
        {
            public VfxPlayer.Effect Effect;
            public Vector3 LastPos;
            public Quaternion LastRot = Quaternion.identity;
            public bool NearEnd, Seen, StopOnDestroy, DestroyImmediately, IsRinShot;
        }

        // Separate maps: ids are the same counter in both worlds, a round trip apart, so they can collide.
        readonly Dictionary<int, ProjectileView> ownProjectiles = new Dictionary<int, ProjectileView>();
        readonly Dictionary<int, ProjectileView> remoteProjectiles = new Dictionary<int, ProjectileView>();

        // Local training hero switch stays in the same world: keep active clips/VFX and only move timeline ownership.
        void SwitchControlledHero(ClientPrediction client)
        {
            boundUnitId = client.OwnUnitId;
            ReassignProjectiles(client.World, boundUnitId);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                e.WasPairedWithOwn = false;
                e.PredictedUntilTick = -1;
                if (e.RouteEffects.Count > 0)
                {
                    foreach (var beam in e.RouteEffects) beam.Destroy();
                    e.RouteEffects.Clear();
                    e.ShownRouteCount = 0;
                }
            }
        }

        void ReassignProjectiles(Simulation world, int ownUnitId)
        {
            if (ownProjectiles.Count == 0 && remoteProjectiles.Count == 0) return;
            var all = new List<(int id, ProjectileView view)>(ownProjectiles.Count + remoteProjectiles.Count);
            foreach (var kv in ownProjectiles) all.Add((kv.Key, kv.Value));
            foreach (var kv in remoteProjectiles) all.Add((kv.Key, kv.Value));
            ownProjectiles.Clear();
            remoteProjectiles.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var (id, view) = all[i];
                Projectile p = null;
                for (int j = 0; j < world.Projectiles.Count; j++)
                    if (world.Projectiles[j].Id == id) { p = world.Projectiles[j]; break; }
                var target = p != null && IsLocalOwned(world, world.GetUnit(p.SourceId), ownUnitId)
                    ? ownProjectiles : remoteProjectiles;
                if (target.TryGetValue(id, out var existing)) existing.Effect?.Destroy();
                target[id] = view;
            }
        }

        static float Median5(float a, float b, float c, float d, float e)
        {
            static void Order(ref float x, ref float y) { if (x > y) (x, y) = (y, x); }
            Order(ref a, ref b); Order(ref d, ref e);
            Order(ref a, ref c); Order(ref b, ref c);
            Order(ref a, ref d); Order(ref c, ref d);
            Order(ref b, ref e); Order(ref b, ref c);
            return c;
        }

        // Five-sample median along the flight line ignores 1–2 cell heightmap cracks/seams while preserving ramps and stairs.
        static float SampleGroundY(System.Numerics.Vector2 simPos, System.Numerics.Vector2 dir)
        {
            var d = dir.LengthSquared() > 1e-6f ? dir / System.MathF.Sqrt(dir.LengthSquared()) : System.Numerics.Vector2.UnitX;
            const float step = 48f;
            float G(float offset)
            {
                var p = simPos + d * offset;
                return WorldScale.GroundY(p.X * WorldScale.MetersPerUnit, p.Y * WorldScale.MetersPerUnit);
            }
            return Median5(G(-2f * step), G(-step), G(0f), G(step), G(2f * step));
        }

        /// <summary>
        /// Each projectile's effect, moved on between ticks: own ones from the predicted world, others' from the
        /// interpolated server state, on their caster's timeline. A projectile that ran out of distance or time ends
        /// its effect (endcap); one removed early (recast, death) drops it at once (Lua Destroy with bSilent).
        /// </summary>
        // t: ticks past world.Tick to draw at (a tick fraction for the predicted world, up to a snapshot interval for the remote one).
        void DrawProjectiles(Simulation world, float t, Dictionary<int, ProjectileView> projectileViews, int ownUnitId, bool own)
        {
            var visionWorld = boundClient?.World;
            int ownTeam = ownUnitId >= 0 && visionWorld != null ? (visionWorld.GetUnit(ownUnitId)?.Team ?? -1) : -1;
            foreach (var v in projectileViews.Values) v.Seen = false;
            foreach (var p in world.Projectiles)
            {
                var source = world.GetUnit(p.SourceId);
                if (IsLocalOwned(world, source, ownUnitId) != own) continue;
                var visual = source != null ? Visual(source, p.AbilityIndex) : null;
                // Dota ProjectileManagerEx DEFAULT_HEIGHT = 160 applies to item projectiles on every tick.
                float heightUnits = p.SourceItem != ItemId.None ? 160f : visual?.ProjectileHeight ?? 0f;
                float heightOffset = heightUnits * WorldScale.MetersPerUnit;
                if (!projectileViews.TryGetValue(p.Id, out var view))
                {
                    string path = p.SourceItem switch
                    {
                        ItemId.PigBrick or ItemId.PigBrickPoint => "particles/main/items/pig_brick/pig_brick.vpcf",
                        ItemId.FatePig => "particles/main/items/fate_pig/pig_fate.vpcf",
                        _ => visual?.ProjectileEffect,
                    };
                    bool isRinShot = false;
                    if (source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.Abilities.Count
                        && source.Abilities[p.AbilityIndex] is RinBarrage rb)
                    {
                        bool stone = Mathf.Abs(p.Params.Radius - rb.StonesRadius) < 0.5f;
                        path = stone ? AbilityVisual.RinStoneEffect : AbilityVisual.RinShotEffect;
                        isRinShot = !stone;
                    }
                    var spawnPos = WorldScale.ToWorldFlat(p.Position) + Vector3.up * (SampleGroundY(p.Position, p.Direction) + heightOffset);
                    var spawnDir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                    var spawnRot = spawnDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(spawnDir) : Quaternion.identity;
                    var fx = path != null ? VfxPlayer.Play(path, spawnPos, spawnRot) : null;
                    fx?.BindClock(p.SourceId, p.Clock.Scale);
                    if (fx != null && ownTeam >= 0 && p.Team != ownTeam && visionWorld != null)
                        fx.Hidden = !visionWorld.HasTeamSight(p.Position, ownTeam);
                    view = new ProjectileView
                    {
                        Effect = fx,
                        LastPos = spawnPos,
                        LastRot = spawnRot,
                        StopOnDestroy = visual?.ProjectileStopOnDestroy == true,
                        // shortcut: stock pig_balloon_fx has no pop clip, so end-cap would freeze the static mesh for 1-2s; switch back to Stop() if animations are imported.
                        DestroyImmediately = p.SourceItem != ItemId.None,
                        IsRinShot = isRinShot,
                    };
                    projectileViews.Add(p.Id, view);
                }
                view.Seen = true;
                float scale = (source?.TimeScale ?? world.GlobalTimeScale) * p.Clock.Scale;
                float tick = Simulation.TickDt * scale;
                view.NearEnd = p.Duration - p.Elapsed <= 2f * tick || p.Distance - p.Traveled <= 2f * p.CurrentSpeed * tick;
                if (view.Effect == null || !view.Effect.IsAlive) continue;
                // Created by ChatGPT/Codex: attached particles slow with the projectile, including their lifetime.
                view.Effect.ClockMultiplier = p.Clock.Scale;
                view.Effect.TimeScale = scale;
                var simPos = p.Position + p.Direction * System.Math.Min(p.CurrentSpeed * tick * t, p.Distance - p.Traveled);
                view.Effect.Hidden = ownTeam >= 0 && p.Team != ownTeam && visionWorld != null && !visionWorld.HasTeamSight(simPos, ownTeam);
                float groundY = SampleGroundY(simPos, p.Direction);
                var pos = WorldScale.ToWorldFlat(simPos) + Vector3.up * (groundY + heightOffset);
                var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                view.LastPos = pos;
                view.LastRot = rot;
                float lookAheadUnits = Mathf.Clamp(p.CurrentSpeed * 0.08f, 64f, 160f);
                var targetSim = simPos + p.Direction * lookAheadUnits;
                float targetGroundY = SampleGroundY(targetSim, p.Direction);
                var cp1 = WorldScale.ToWorldFlat(targetSim) + Vector3.up * (targetGroundY + heightOffset);
                float dz = (targetGroundY - groundY) / WorldScale.MetersPerUnit;
                float slopeScale = Mathf.Clamp(Mathf.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, 3f);
                view.Effect.SetControlPoint(3, pos, rot);
                view.Effect.SetControlPoint(1, cp1, rot);
                VfxPlayer.SetControlPointValue(view.Effect, 2, new Vector3(p.CurrentSpeed * slopeScale, 0f, 0f));
            }
            deadProjectiles.Clear();
            foreach (var kv in projectileViews)
            {
                if (kv.Value.Seen) continue;
                deadProjectiles.Add(kv.Key);
                var effect = kv.Value.Effect;
                if (effect == null || !effect.IsAlive) continue;
                if (kv.Value.IsRinShot && !kv.Value.NearEnd)
                    effect.SetControlPoint(4, kv.Value.LastPos, kv.Value.LastRot);
                if (!effect.Hidden && !kv.Value.DestroyImmediately && (kv.Value.NearEnd || kv.Value.StopOnDestroy)) effect.Stop();
                else effect.Destroy();
            }
            for (int i = 0; i < deadProjectiles.Count; i++) projectileViews.Remove(deadProjectiles[i]);
        }

        // Lua ANIMATION_FREEZE_DELAY: the dash clip stops moving after that much of the dash.
        static void FreezeDashClip(Entry e, Unit unit)
        {
            if (!(unit.Dash is DashState d) || e.Animation == null) return;
            var visual = Visual(unit, d.AbilityIndex);
            if (visual?.DashClip == null || e.Clip != visual.DashClip) return;
            e.Animation[visual.DashClip].speed = visual.DashFreezeAt >= 0f && d.Elapsed >= visual.DashFreezeAt
                ? 0f : visual.DashRate * unit.TimeScale * d.Clock.Scale;
        }

        // WC3 staging: after its pause the action clip runs on until the next order (or its own end).
        static bool PlayOut(Entry e, Unit unit)
        {
            if (e.PlayOutRate < 0f) return false;
            var state = e.Animation != null && e.Clip != null ? e.Animation[e.Clip] : null;
            bool ordered = unit.MoveTarget != null || unit.Casting != null || unit.Dash != null;
            if (state == null || ordered || !e.Animation.IsPlaying(e.Clip) || state.time >= state.length)
            {
                e.PlayOutRate = -1f;
                e.PlayingOut = false;
                return false;
            }
            state.speed = e.PlayOutRate * unit.TimeScale;
            e.PlayingOut = true;
            return true;
        }

        static bool PlayFromStart(Entry e, string clip, float speed, float unitTimeScale = 1f)
        {
            var state = e.Animation != null ? e.Animation[clip] : null;
            if (state == null) return false;
            e.IkkiSwordRibbon?.BreakStrip();
            e.PlayOutRate = -1f;
            e.PlayingOut = false;
            state.speed = speed;
            state.time = 0f;
            e.Bodygroups?.ApplyAt(state.clip, 0f);
            e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(Fade(e), unitTimeScale));
            e.Clip = clip;
            return true;
        }

        void Spawn(Entry e, Unit unit, string path, bool follow, System.Action<VfxPlayer.Effect, Unit> setControlPoints, float ahead = 0f)
        {
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var at = e.Transform.position + facing.normalized * (ahead * WorldScale.MetersPerUnit);
            if (ahead != 0f)
                at.y += WorldScale.GroundY(at.x, at.z) - WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z);
            var effect = VfxPlayer.Play(path, at, Quaternion.LookRotation(facing));
            if (effect == null) return;
            effect.BindClock(unit.Id, unit.Dash?.Clock.Scale ?? 1f);
            // Created by ChatGPT/Codex.
            BindParticleModel(effect, e);
            setControlPoints?.Invoke(effect, unit);
            if (follow) follows.Add((effect, e.Transform, e, unit.Id));
        }
        // A later tick of the same ability closer than it can recast is the shown event re-predicted on a
        // shifted client timeline (connection start, jitter): moved, not repeated. Under WTF a recast can come
        // right after the cast, so only the cast time counts.
        bool IsNew(Unit unit, int ability, long tick, ref int seenAbility, ref long seenTick)
        {
            if (tick <= seenTick) return false;
            bool shifted = ability == seenAbility && seenTick >= 0 && ability >= 0 && ability < unit.Abilities.Count
                && tick - seenTick < unit.Abilities[ability].MinRecastTicks(unit.TimeScale, boundClient != null && boundClient.World.Wtf);
            seenAbility = ability;
            seenTick = tick;
            return !shifted;
        }

        // Blend time of a switch: the outgoing clip's vmdl fade_out_time.
        static float Fade(Entry e) => e.Fades != null && e.Clip != null ? e.Fades.FadeOut(e.Clip) : CrossFade;

        static AbilityVisual Visual(Unit unit, int index) =>
            index >= 0 && index < unit.Abilities.Count ? AbilityVisual.For(unit.Abilities[index], CombatBoostModifier.Of(unit) != null) : null;

        // Created by ChatGPT/Codex: Dota's EmitSoundOn translated to a one-shot on the drawn unit.
        static void PlaySound(Entry entry, string name)
        {
            if (name == null || entry.Audio == null || !entry.Audio.isActiveAndEnabled) return;
            if (!soundClips.TryGetValue(name, out var clip))
            {
                // Created by ChatGPT/Codex: an impact can use Ikki's cue on another hero's emitter.
                clip = Resources.Load<AudioClip>((name.Contains("/") ? "Audio/" : "Audio/Ikki/") + name);
                soundClips.Add(name, clip);
                if (clip == null) Debug.LogWarning($"Missing ability audio: {name}");
            }
            if (clip != null) entry.Audio.PlayOneShot(clip, GameSettings.Current.SfxVolume);
        }


        static void Play(Entry e, string clip, float speed = 1f, float unitTimeScale = 1f)
        {
            if (e.Animation == null) return;
            if (e.Animation[clip] == null)
            {
                if (clip != "stand" && e.Animation["stand"] != null) clip = "stand";
                else return;
            }
            if (e.Clip != clip)
            {
                float fade = ViewClock.ScaledCrossFade(Fade(e), unitTimeScale);
                e.Clip = clip;
                e.Bodygroups?.ApplyAt(e.Animation[clip].clip, 0f);
                e.Animation.CrossFade(clip, fade);
            }
            e.Animation[clip].speed = speed;
        }

        VfxPlayer.Effect SpawnTimed(string path, Unit owner, int targetId, Transform attachment, float seconds, Vector3 position, Quaternion rotation, bool boneAttachment = false, bool destroyImmediate = false, bool positionOnly = false, bool followDashClock = false)
        {
            var effect = VfxPlayer.Play(path, attachment != null ? attachment.position : position,
                !positionOnly && attachment != null ? attachment.rotation : rotation, boneAttachment: !positionOnly && attachment != null && boneAttachment);
            if (effect == null) return null;
            // Created by ChatGPT/Codex: particle model inputs read the actual target entity, not the clock owner.
            // World-origin effects (targetId < 0) carry no CP0 model, matching Dota's PATTACH_WORLDORIGIN.
            if ((uint)targetId < (uint)entries.Count) BindParticleModel(effect, entries[targetId]);
            int ownerId = owner?.Id ?? -1;
            effect.BindClock(ownerId, followDashClock ? (owner?.Dash?.Clock.Scale ?? 1f) : 1f);
            effect.Attachment = attachment;
            effect.AttachmentIsBone = !positionOnly && attachment != null && boneAttachment;
            effect.AttachmentPositionOnly = positionOnly && attachment != null;
            timedEffects.Add(new TimedEffect
            {
                Effect = effect,
                ClockUnitId = ownerId,
                TargetId = targetId,
                Attachment = attachment,
                Remaining = seconds,
                FollowDashClock = followDashClock,
                DestroyImmediate = destroyImmediate,
            });
            return effect;
        }

        // Created by ChatGPT/Codex: supplying the model alone would leave particles following its bind pose.
        static void BindParticleModel(VfxPlayer.Effect effect, Entry entry)
        {
            if (effect == null || !effect.IsAlive || effect.System == null || entry.ModelPrefab == null) return;
            if (entry.ParticleModel == null) entry.ParticleModel = new SceneModelObject(VfxLibrary.ModelOf(entry.ModelPrefab), entry.Transform.gameObject);
            entry.ParticleModel.UnitTimeScale = entry.CurrentTimeScale;
            effect.System.SetControlPointModel(0, entry.ParticleModel.Model, entry.ParticleModel);
        }

        // Created by ChatGPT/Codex: CP1.x carries the ring radius; it persists through death like Dota.
    }
}
