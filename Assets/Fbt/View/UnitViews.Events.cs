using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal partial interface IUnitLoadoutView
        {
            void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden) { }
            void OnCastExecute(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden) { }
            void OnDashHit(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden) { }
            void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden) { }
            void OnBlink(UnitViews owner, Entry e, Unit unit, System.Numerics.Vector2 fromSim, bool fromVisible, bool hidden) { }
            void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden) { }
        }
        float ResolveUnitClock(int unitId) =>
            (uint)unitId < (uint)entries.Count && entries[unitId].Transform != null && entries[unitId].Transform.gameObject.activeSelf
                ? entries[unitId].CurrentTimeScale
                : ViewClock.GlobalTimeScale;

        internal Unit ResolveDrawnUnit(int unitId) =>
            (uint)unitId < (uint)entries.Count ? entries[unitId].CurrentUnit : null;

        internal bool TryGetPickCapsule(int unitId, Unit unit, out Vector3 bottom, out Vector3 top, out float radius)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            if (e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.UntargetableForHud)
            {
                bottom = top = default;
                radius = 0f;
                return false;
            }

            if (e.MeshHidden && IsOverheadBarHidden(unitId))
            {
                // Disguised flat ground circle (radius 65 sim = 0.65 m, outer rim ~0.73 m):
                // give a ground-hugging pick capsule matching the full visual circle so targeted clicks land reliably.
                radius = 0.78f;
                var circleBase = e.Transform.position;
                bottom = circleBase + Vector3.up * 0.05f;
                top = circleBase + Vector3.up * 0.45f;
                return true;
            }

            float bodyHeight;
            if (unit != null && unit.Kind == UnitKind.Ward)
            {
                bodyHeight = 1.15f;
                radius = 0.42f;
            }
            else if (unit != null && unit.Loadout == Loadouts.KnifeTrap)
            {
                var trapBase = e.Transform.position;
                radius = 0.54f;
                bottom = trapBase + Vector3.up * 0.65f;
                top = trapBase + Vector3.up * 1.65f;
                return true;
            }
            else if (unit != null && unit.Loadout == Loadouts.StrashilkaMine)
            {
                bodyHeight = 0.85f;
                radius = 0.45f;
            }
            else if (unit != null && unit.Loadout == Loadouts.Squash)
            {
                bodyHeight = 1.45f;
                radius = 0.65f;
            }
            else if (unit != null && unit.Loadout == Loadouts.BigPepsiCanVehicle)
            {
                bool small = BigPepsiCanVehicleModifier.Of(unit)?.IsSmall == true;
                bodyHeight = small ? 1.15f : 2.05f;
                radius = small ? 0.58f : 1.05f;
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

        internal void AddCallout(int unitId, Vector3 worldPosition, CombatCalloutKind kind)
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
            e.SeenCastSeq = unit.CastSeq;
            e.SeenExecuteSeq = unit.ExecuteSeq;
            e.SeenDashEndSeq = unit.DashEndSeq;
            e.SeenTeleportTick = e.SeenTurnTeleportTick = unit.LastTeleportTick;
            e.SeenTurnBlinkTick = unit.LastBlinkTick;
            e.SeenAttackTick = unit.LastAttackTick;
            e.PredictedEvents.MarkSeen(events, drawnWorld.Tick, unit.Id);

            EnsureLoadoutViewForUnit(e, unit);
            e.LoadoutView?.MarkSeen(drawnWorld, unit, e, resetActive);
        }

        // Per-frame O(Events) intrusive index grouping world.Events by SimEvent.UnitId in chronological order.
        int[] unitEventHead = System.Array.Empty<int>();
        int[] unitEventTail = System.Array.Empty<int>();
        int[] unitEventStamp = System.Array.Empty<int>();
        int[] unitEventNext = System.Array.Empty<int>();
        int unitEventFrameStamp;
        Simulation indexedEventsWorld;

        void BuildUnitEventIndex(Simulation world)
        {
            indexedEventsWorld = world;
            if (world == null) return;
            int unitCount = world.Units.Count;
            if (unitEventStamp.Length < unitCount)
            {
                int cap = Mathf.Max(unitCount, 32);
                unitEventHead = new int[cap];
                unitEventTail = new int[cap];
                unitEventStamp = new int[cap];
                unitEventFrameStamp = 0;
            }
            if (++unitEventFrameStamp == int.MaxValue)
            {
                System.Array.Clear(unitEventStamp, 0, unitEventStamp.Length);
                unitEventFrameStamp = 1;
            }
            var events = world.Events;
            int eventCount = events.Count;
            if (eventCount == 0) return;
            if (unitEventNext.Length < eventCount)
                unitEventNext = new int[Mathf.Max(eventCount, 64)];

            int stamp = unitEventFrameStamp;
            for (int i = 0; i < eventCount; i++)
            {
                int uid = events[i].UnitId;
                if ((uint)uid >= (uint)unitCount) continue;
                unitEventNext[i] = -1;
                if (unitEventStamp[uid] != stamp)
                {
                    unitEventStamp[uid] = stamp;
                    unitEventHead[uid] = i;
                    unitEventTail[uid] = i;
                }
                else
                {
                    unitEventNext[unitEventTail[uid]] = i;
                    unitEventTail[uid] = i;
                }
            }
        }

        /// <summary>
        /// A new cast start plays the ability's clip from its first frame; a new completion spawns its
        /// effect at the drawn unit.
        /// </summary>
        void ShowCastEvents(Entry e, Simulation drawnWorld, Unit unit, bool ownShake, bool hidden)
        {
            var events = drawnWorld.Events;
            var boostLook = AbilityVisual.BoostOf(unit);
            bool useIndex = ReferenceEquals(drawnWorld, indexedEventsWorld)
                && (uint)unit.Id < (uint)unitEventStamp.Length;
            if (useIndex)
            {
                if (unitEventStamp[unit.Id] == unitEventFrameStamp)
                {
                    for (int idx = unitEventHead[unit.Id]; idx >= 0; idx = unitEventNext[idx])
                    {
                        var ev = events[idx];
                        if (ev.Id <= e.SeenEventId) continue;
                        e.SeenEventId = ev.Id;
                        DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                    }
                }
            }
            else
            {
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id || ev.Id <= e.SeenEventId) continue;
                    e.SeenEventId = ev.Id;
                    DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                }
            }
            bool boosted = !hidden && unit.IsAlive && CombatBoostModifier.Of(unit) != null;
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

        bool CanHearMansionFoggedSound(Unit sourceUnit, System.Numerics.Vector2 simPos)
        {
            var world = boundClient?.World;
            if (world == null || !world.Rounds.TohnoMansionEvent.Active || sourceUnit == null || sourceUnit.IsHiddenFromMap)
                return false;
            var ownUnit = world.GetUnit(boundUnitId);
            if (ownUnit == null || world.IsInVoidTrial(ownUnit) || sourceUnit.Id == ownUnit.Id)
                return false;
            const float MaxHearDist = 2600f;
            return System.Numerics.Vector2.DistanceSquared(ownUnit.Position, simPos) <= MaxHearDist * MaxHearDist;
        }

        void DispatchSimEvent(Entry e, Unit unit, SimEvent ev, bool own, bool hidden, AbilityVisual boostLook)
        {
            switch (ev.Kind)
            {
                case SimEventKind.CastStart:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    var castAbility = (uint)ev.AbilityIndex < (uint)unit.Abilities.Count ? unit.Abilities[ev.AbilityIndex] : null;
                    if (!hidden) { PlaySound(e, visual?.CastSound); e.LoadoutView?.OnCastStart(this, e, unit, ev.AbilityIndex, hidden); }
                    else if (CanHearMansionFoggedSound(unit, unit.Position)) PlaySound(e, visual?.CastSound);
                    if (!hidden && visual != null && castAbility is Core.IkkiF)
                        ShowIkkiFCastStart(e, unit);
                    bool skipCastClip = (castAbility is Core.LiShuwenW lwStart && lwStart.Active)
                        || (castAbility != null && castAbility.SuppressesDefaultCastClip(unit));
                    float castRate = visual != null && castAbility != null ? visual.Rate * castAbility.CastAnimationRateScale(unit) : 1f;
                    if (!skipCastClip && unit.IsAlive && visual?.Clip != null && castAbility != null && PlayFromStart(e, visual.Clip, castRate * unit.TimeScale, unit.TimeScale, visual.CastFadeIn))
                    {
                        e.ActionBaseRate = castRate;
                        e.ActionRemaining = castAbility.CastTimeFor(unit) + visual.Tail;
                        e.PlayOutRate = visual.PlayOutRate;
                    }
                    break;
                }
                case SimEventKind.CastExecute:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    var execAbility = (uint)ev.AbilityIndex < (uint)unit.Abilities.Count ? unit.Abilities[ev.AbilityIndex] : null;
                    if (!hidden)
                    {
                        PlaySound(e, visual?.ExecuteSound);
                        e.LoadoutView?.OnCastExecute(this, e, unit, ev.AbilityIndex, hidden);
                        if (visual?.DashSound != null && (unit.Dash?.AbilityIndex == ev.AbilityIndex
                            || (unit.LastDashAbility == ev.AbilityIndex && unit.LastDashEndTick >= ev.Tick)))
                            PlaySound(e, visual.DashSoundAlt != null && Random.Range(0, 2) == 0 ? visual.DashSoundAlt : visual.DashSound);
                        if (visual?.Effect != null) Spawn(e, unit, visual.Effect, visual.EffectFollows, visual.SetControlPoints, visual.EffectAhead);
                        if (execAbility is Core.IkkiF)
                            ShowIkkiFExecute(e, unit);
                        if (execAbility is Core.LiShuwenQ or Core.LiShuwenE or Core.LiShuwenCombo)
                        {
                            bool isQ = execAbility is Core.LiShuwenQ;
                            bool isThrust = isQ || execAbility is Core.LiShuwenCombo;
                            ShowLiShuwenEExecute(e, unit, isThrust ? 1.25f : 1f);
                            if (isThrust) ShowLiShuwenComboThrust(e, unit, harmonyBlue: isQ && IsLiShuwenHarmonyDominant(unit));
                        }
                    }
                    else if (CanHearMansionFoggedSound(unit, unit.Position))
                    {
                        PlaySound(e, visual?.ExecuteSound);
                        if (visual?.DashSound != null && (unit.Dash?.AbilityIndex == ev.AbilityIndex
                            || (unit.LastDashAbility == ev.AbilityIndex && unit.LastDashEndTick >= ev.Tick)))
                            PlaySound(e, visual.DashSoundAlt != null && Random.Range(0, 2) == 0 ? visual.DashSoundAlt : visual.DashSound);
                    }
                    bool skipExecShake = execAbility is Core.LiShuwenW lwExec && lwExec.Active;
                    if (own && !skipExecShake && visual != null && visual.Shake > 0f) FollowCamera.Shake(visual.Shake, visual.ShakeSeconds);
                    if (visual?.DashClip != null && unit.Dash != null)
                        StartDashClip(e, unit, visual);
                    else if (visual != null && visual.Tail > 0f && (visual.TailRate >= 0f || !Mathf.Approximately(e.ActionBaseRate, visual.Rate))
                        && e.Clip == visual.Clip && e.Animation != null && e.Animation[visual.Clip] is AnimationState tailState)
                    {
                        float tailRate = visual.TailRate >= 0f ? visual.TailRate : visual.Rate;
                        e.ActionRemaining = visual.Tail;
                        e.ActionBaseRate = tailRate;
                        tailState.speed = tailRate * unit.TimeScale;
                    }
                    break;
                }
                case SimEventKind.DashEnd:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    bool finished = ev.DashEnd == DashEnd.Completed || ev.DashEnd == DashEnd.Hit;
                    if (finished && (!hidden || CanHearMansionFoggedSound(unit, unit.Position))) PlaySound(e, visual?.FinishSound);
                    if (visual?.DashClip != null && e.Clip == visual.DashClip && unit.LastCastTick < ev.Tick)
                    {
                        if (finished && unit.IsAlive)
                        {
                            e.ActionBaseRate = visual.RecoveryRate;
                            if (e.Animation != null && e.Animation[visual.DashClip] is AnimationState dashState)
                                dashState.speed = visual.RecoveryRate * unit.TimeScale;
                            e.ActionRemaining = visual.RecoveryLock;
                            e.PlayOutRate = visual.PlayOutRate;
                        }
                        else e.ActionRemaining = 0f;
                    }
                    if (!hidden && ev.DashEnd == DashEnd.Hit && visual?.HitEffect != null) Spawn(e, unit, visual.HitEffect, true, null);
                    if (!hidden && finished && visual?.FinishEffect != null) Spawn(e, unit, visual.FinishEffect, false, visual.SetFinishControlPoints);
                    if (finished && own && visual != null && visual.FinishShake > 0f) FollowCamera.Shake(visual.FinishShake, visual.FinishShakeSeconds);
                    break;
                }
                case SimEventKind.Parry:
                    if (ev.Position != default)
                    {
                        if (IsPointVisible(ev.Position))
                            VfxPlayer.Play(AbilityVisual.ParryEffect, WorldScale.ToWorld(ev.Position), Quaternion.identity)?.BindClock(unit.Id);
                    }
                    else if (!hidden)
                    {
                        Spawn(e, unit, AbilityVisual.ParryEffect, false, null);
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
                    if (ev.Position != default)
                    {
                        if (IsPointVisible(ev.Position))
                            AddCallout(unit.Id, WorldScale.ToWorld(ev.Position) + Vector3.up * 1.15f, CombatCalloutKind.Pierce);
                    }
                    else if (!hidden)
                    {
                        AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.78f), CombatCalloutKind.Pierce);
                    }
                    break;
                case SimEventKind.AttackClash:
                    if (ev.Position != default)
                    {
                        if (IsPointVisible(ev.Position))
                            AddCallout(unit.Id, WorldScale.ToWorld(ev.Position) + Vector3.up * 1.15f, CombatCalloutKind.Clash);
                    }
                    else if (!hidden)
                    {
                        AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.65f), CombatCalloutKind.Clash);
                    }
                    break;
                case SimEventKind.Blink:
                {
                    ResetIkkiBlinkTrailState(e);
                    if (hidden && unit.IsInvisible) break;
                    bool fromVisible = IsPointVisible(ev.Position);
                    if (!hidden) PlaySound(e, boostLook?.BlinkSound);
                    else if (fromVisible || CanHearMansionFoggedSound(unit, ev.Position != default ? ev.Position : unit.Position))
                        PlayPositionalSound(boostLook?.BlinkSound, WorldScale.ToWorld(ev.Position != default ? ev.Position : unit.Position), unit.TimeScale, unit.Id);
                    if (fromVisible)
                    {
                        if (boostLook?.BlinkEffect != null)
                        {
                            var from = WorldScale.ToWorld(ev.Position);
                            var away = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                            VfxPlayer.Play(boostLook.BlinkEffect, from, Quaternion.LookRotation(away))?.BindClock(unit.Id);
                        }
                        if (IkkiF.Of(unit) != null || boostLook != null)
                            ShowIkkiBlink(e, unit, ev.Position);
                    }
                    e.LoadoutView?.OnBlink(this, e, unit, ev.Position, fromVisible, hidden);
                    ShowLiShuwenBlink(e, unit.Id, unit, ev.Position, fromVisible, hidden);
                    break;
                }
                case SimEventKind.ItemUse:
                {
                    var itemId = (ItemId)ev.AbilityIndex;
                    if (itemId == ItemId.DoomShroom) break;
                    if (!hidden)
                    {
                        if (itemId == ItemId.ZelretchSword)
                        {
                            var followAt = e.HitLocation != null ? e.HitLocation : e.Transform;
                            var at = HitPos(e, 1f);
                            SpawnTimed("particles/items2_fx/refresher.vpcf", unit, unit.Id, followAt, 3f, at, e.Transform.rotation, positionOnly: true);
                            PlaySound(e, "Items/refresher");
                        }
                        else if (itemId == ItemId.FatePig || itemId == ItemId.MegaPigShroom)
                        {
                            PlaySound(e, "Items/fate_pig_summon");
                        }
                        else if (itemId == ItemId.TeterivBeer)
                        {
                            if (!e.HiddenByCamo)
                            {
                                PlaySound(e, "Items/teteriv_beer");
                                TriggerTeterivBeerUse(e, unit);
                            }
                        }
                        else if (itemId == ItemId.CraftBeer)
                        {
                            if (!e.HiddenByCamo)
                            {
                                var followAt = e.HitLocation != null ? e.HitLocation : e.Transform;
                                var at = HitPos(e, 1f);
                                SpawnTimed("particles/items2_fx/refresher.vpcf", unit, unit.Id, followAt, 2.2f, at, e.Transform.rotation, positionOnly: true);
                                PlaySound(e, "Items/teteriv_beer");
                            }
                        }
                        else if (itemId == ItemId.Kawarimi || itemId == ItemId.TohsakaTokiomi || itemId == ItemId.Bat)
                        {
                            Color ringFill = itemId == ItemId.Kawarimi
                                ? new Color(0.76f, 0.92f, 0.84f, 0.42f)
                                : itemId == ItemId.TohsakaTokiomi
                                    ? new Color(1.00f, 0.72f, 0.26f, 0.44f)
                                    : new Color(0.72f, 0.42f, 0.98f, 0.44f);
                            Color ringEdge = itemId == ItemId.Kawarimi
                                ? new Color(0.92f, 1.00f, 0.96f, 0.86f)
                                : itemId == ItemId.TohsakaTokiomi
                                    ? new Color(1.00f, 0.88f, 0.45f, 0.88f)
                                    : new Color(0.88f, 0.64f, 1.00f, 0.88f);
                            SpawnTimedAoeRingFlash(
                                unit.Id, e.Transform.position, 88f, 0.36f,
                                ringFill, ringEdge,
                                dashed: true, endScale: 1.35f);
                            PlayPositionalSound("Items/D_Tick", e.Transform.position, unit.TimeScale, unit.Id, volumeScale: 0.75f, minDist: 20f, maxDist: 75f);
                        }
                        else if (itemId == ItemId.Contract)
                        {
                            PlaySound(e, "Items/contract");
                        }
                        else if (itemId == ItemId.Kaleidoscope)
                        {
                            var markPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            SpawnTimedAoeRingFlash(
                                unit.Id, markPos, 86f, 0.42f,
                                new Color(0.32f, 0.82f, 1.00f, 0.60f),
                                new Color(0.68f, 0.94f, 1.00f, 0.88f),
                                dashed: true, endScale: 1.65f);
                        }
                        else if (itemId == ItemId.Squash)
                        {
                            var plantPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            var viewerHero = boundClient?.World?.GetUnit(boundUnitId);
                            bool squashFriendly = viewerHero == null || viewerHero.IsAlly(unit);
                            SpawnTimedAoeRingFlash(
                                unit.Id, plantPos, 70f, 0.36f,
                                squashFriendly ? new Color(0.38f, 0.88f, 0.24f, 0.58f) : new Color(0.96f, 0.26f, 0.16f, 0.62f),
                                squashFriendly ? new Color(0.68f, 1.00f, 0.36f, 0.86f) : new Color(1.00f, 0.46f, 0.24f, 0.92f),
                                dashed: false, endScale: 1.55f);
                            string plantClip = (ev.Id & 1u) == 0u ? "Items/Squash/plant" : "Items/Squash/plant2";
                            PlayPositionalSound(plantClip, plantPos, unit.TimeScale, unit.Id, volumeScale: 1.15f, minDist: 28f, maxDist: 110f);
                        }
                        else if (itemId == ItemId.HitogamiRat)
                        {
                            var spawnPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            SpawnTimedAoeRingFlash(
                                unit.Id, spawnPos, 95f, 0.42f,
                                new Color(0.28f, 0.92f, 0.22f, 0.56f),
                                new Color(0.62f, 1.00f, 0.36f, 0.90f),
                                dashed: false, endScale: 1.75f);
                            var puff = SpawnTimed(ItemVisual.HitogamiRatPoisonMdx, unit, -1, null, 1.4f, spawnPos + Vector3.up * 0.8f, Quaternion.identity);
                            if (puff != null)
                            {
                                puff.SetUniformScale(1.25f);
                                if (puff.Mdx != null) puff.Mdx.Tint = new System.Numerics.Vector4(0.55f, 1.45f, 0.34f, 0.90f);
                            }
                        }
                        else if (itemId == ItemId.MegaStrashilkaSquash)
                        {
                            var plantPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            SpawnTimedAoeRingFlash(
                                unit.Id, plantPos, 75f, 0.38f,
                                new Color(0.38f, 0.88f, 0.24f, 0.52f),
                                new Color(0.96f, 0.72f, 0.26f, 0.86f),
                                dashed: true, endScale: 1.65f);
                            PlayPositionalSound("Items/Squash/plant", plantPos, unit.TimeScale, unit.Id, volumeScale: 0.95f, minDist: 24f, maxDist: 90f);
                        }
                        else if (itemId == ItemId.MegaShadowGuard)
                        {
                            SpawnTimedAoeRingFlash(
                                unit.Id, e.Transform.position, 82f, 0.36f,
                                new Color(0.36f, 0.84f, 1.00f, 0.55f),
                                new Color(0.98f, 0.78f, 0.34f, 0.88f),
                                dashed: false, endScale: 1.50f);
                        }
                        else if (itemId == ItemId.DuelTagIn)
                        {
                            var arrivePos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            var fx = SpawnTimed(ItemVisual.KaleidoscopeArriveMdx, unit, -1, null, 1.4f, arrivePos, Quaternion.identity);
                            if (fx != null) { fx.SetUniformScale(1.45f); fx.Stop(); }
                            SpawnTimedAoeRingFlash(
                                unit.Id, arrivePos, 95f, 0.45f,
                                new Color(1.00f, 0.62f, 0.20f, 0.68f),
                                new Color(1.00f, 0.88f, 0.36f, 0.94f),
                                dashed: false, endScale: 1.85f);
                            PlayPositionalSound("Items/kawarimi", arrivePos, unit.TimeScale, unit.Id);
                        }
                        else if (itemId == ItemId.DuelSquashRain)
                        {
                            var rainCenter = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            PlayPositionalSound("Items/Squash/squash_hmm", rainCenter, unit.TimeScale, unit.Id, volumeScale: 1.9f, minDist: 50f, maxDist: 180f);
                            FollowCamera.Shake(7.5f, 0.26f);
                        }
                        else if (itemId == ItemId.DuelSquashSquad)
                        {
                            var zoneCenter = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            SpawnTimedAoeRingFlash(
                                unit.Id, zoneCenter, DuelState.SquashSquadRingRadius, 0.65f,
                                new Color(0.42f, 0.96f, 0.32f, 0.58f),
                                new Color(0.88f, 1.00f, 0.42f, 0.92f),
                                dashed: false, endScale: 1.08f);
                            PlayPositionalSound("Items/Squash/plant", zoneCenter, unit.TimeScale, unit.Id, volumeScale: 1.55f, minDist: 45f, maxDist: 170f);
                            FollowCamera.Shake(5.5f, 0.20f);
                        }
                        else if (itemId == ItemId.DuelBigBob || itemId == ItemId.BigBob)
                        {
                            var dropPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                            SpawnTimedAoeRingFlash(
                                unit.Id, dropPos, DuelState.BigBobImpactRadius, 0.65f,
                                new Color(0.42f, 0.96f, 0.28f, 0.62f),
                                new Color(0.92f, 1.00f, 0.44f, 0.94f),
                                dashed: false, endScale: 1.12f);
                            PlayPositionalSound("Items/Squash/squash_hmm", dropPos, unit.TimeScale, unit.Id, volumeScale: 2.0f, minDist: 55f, maxDist: 190f);
                            FollowCamera.Shake(7.0f, 0.24f);
                        }
                    }
                    else if (CanHearMansionFoggedSound(unit, ev.Position != default ? ev.Position : unit.Position))
                    {
                        var sfxPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                        if (itemId == ItemId.ZelretchSword) PlaySound(e, "Items/refresher");
                        else if (itemId == ItemId.FatePig || itemId == ItemId.MegaPigShroom) PlaySound(e, "Items/fate_pig_summon");
                        else if ((itemId == ItemId.TeterivBeer || itemId == ItemId.CraftBeer) && !e.HiddenByCamo) PlaySound(e, "Items/teteriv_beer");
                        else if (itemId == ItemId.Kawarimi || itemId == ItemId.TohsakaTokiomi || itemId == ItemId.Bat)
                            PlayPositionalSound("Items/D_Tick", sfxPos, unit.TimeScale, unit.Id, volumeScale: 0.75f, minDist: 20f, maxDist: 75f);
                        else if (itemId == ItemId.Contract) PlaySound(e, "Items/contract");
                        else if (itemId == ItemId.Squash)
                            PlayPositionalSound((ev.Id & 1u) == 0u ? "Items/Squash/plant" : "Items/Squash/plant2", sfxPos, unit.TimeScale, unit.Id, volumeScale: 1.15f, minDist: 28f, maxDist: 110f);
                        else if (itemId == ItemId.MegaStrashilkaSquash)
                            PlayPositionalSound("Items/Squash/plant", sfxPos, unit.TimeScale, unit.Id, volumeScale: 0.95f, minDist: 24f, maxDist: 90f);
                    }
                    break;
                }
                case SimEventKind.ItemCombined:
                {
                    bool hasWorldPos = ev.Position != default;
                    var worldPos = hasWorldPos ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                    bool posVisible = hasWorldPos ? IsPointVisible(ev.Position) : !hidden;
                    if (!hidden || own || posVisible || CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                    {
                        PlayPositionalSound("Items/refresher", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.72f, minDist: 24f, maxDist: 90f);
                        if (posVisible || own)
                        {
                            SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 76f, 0.42f,
                                new Color(0.28f, 0.86f, 1.00f, 0.62f),
                                new Color(1.00f, 0.78f, 0.30f, 0.92f),
                                dashed: false, endScale: 1.80f);
                            SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 110f, 0.48f,
                                new Color(0.98f, 0.60f, 0.22f, 0.44f),
                                new Color(0.45f, 0.92f, 1.00f, 0.82f),
                                dashed: true, endScale: 1.25f);
                        }
                    }
                    break;
                }
                case SimEventKind.ItemBroken:
                {
                    bool hasWorldPos = ev.Position != default;
                    var worldPos = hasWorldPos ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                    bool posVisible = hasWorldPos ? IsPointVisible(ev.Position) : !hidden;
                    if (!hidden || own || posVisible || CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                    {
                        PlayPositionalSound("MetalBat/Sfx/mb_sfx_prop_shatter", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.92f, minDist: 26f, maxDist: 95f);
                        if (posVisible || own)
                        {
                            SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 68f, 0.28f,
                                new Color(0.95f, 0.62f, 0.24f, 0.50f),
                                new Color(0.45f, 0.88f, 1.00f, 0.82f),
                                dashed: true, endScale: 1.45f);
                        }
                    }
                    break;
                }
                case SimEventKind.RelicAcquired:
                    if (!hidden && (ItemId)ev.AbilityIndex == ItemId.ZenitsuRelic)
                        PlaySound(e, "Items/zenitsu_relic");
                    break;
                case SimEventKind.ItemEffect:
                {
                    var itemId = (ItemId)ev.AbilityIndex;
                    bool hasWorldPos = ev.Position != default;
                    var worldPos = hasWorldPos ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                    bool posVisible = hasWorldPos ? IsPointVisible(ev.Position) : !hidden;
                    switch (itemId)
                    {
                        case ItemId.PigBrick:
                            if (!hidden || CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position)) PlaySound(e, "Items/pig_hit");
                            break;
                        case ItemId.FatePig:
                            if (posVisible)
                            {
                                var fx = SpawnTimed("particles/valve/techies/techies_land_mine_explode.vpcf", unit, -1, null, 3f, worldPos, Quaternion.identity);
                                fx?.SetControlPoint(0, worldPos, Quaternion.identity);
                                fx?.SetControlPoint(1, worldPos, Quaternion.identity);
                                PlayPositionalSound("Items/fate_pig_explosion", worldPos, unit.TimeScale, unit.Id);
                            }
                            else if (CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                            {
                                PlayPositionalSound("Items/fate_pig_explosion", worldPos, unit.TimeScale, unit.Id);
                            }
                            break;
                        case ItemId.MegaPigShroom:
                        {
                            var boomSimPos = hasWorldPos ? ev.Position : unit.Position;
                            if (posVisible)
                            {
                                var fx = SpawnTimed("particles/valve/techies/techies_land_mine_explode.vpcf", unit, -1, null, 3f, worldPos, Quaternion.identity);
                                fx?.SetControlPoint(0, worldPos, Quaternion.identity);
                                fx?.SetControlPoint(1, worldPos, Quaternion.identity);
                                PlayPositionalSound("Items/fate_pig_explosion", worldPos, unit.TimeScale, unit.Id);
                            }
                            if (IsDoomShroomEventVisible(unit, boomSimPos, own, hidden, isDetonation: true))
                            {
                                var boom = SpawnTimed(ItemVisual.DoomShroomBoomMdx, unit, -1, null, 5.0f, worldPos, Quaternion.identity);
                                if (boom != null)
                                {
                                    boom.SetUniformScale(1.30f);
                                    boom.Stop();
                                }
                                PlayPositionalSound("Items/doom_shroom_boom", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f, minDist: 35f, maxDist: 150f);
                                FollowCamera.Shake(22f, 0.55f);
                            }
                            break;
                        }
                        case ItemId.DoomShroom:
                        {
                            var boomSimPos = hasWorldPos ? ev.Position : unit.Position;
                            if (IsDoomShroomEventVisible(unit, boomSimPos, own, hidden, isDetonation: true))
                            {
                                var boom = SpawnTimed(ItemVisual.DoomShroomBoomMdx, unit, -1, null, 5.0f, worldPos, Quaternion.identity);
                                if (boom != null)
                                {
                                    boom.SetUniformScale(1.25f);
                                    boom.Stop();
                                }
                                PlayPositionalSound("Items/doom_shroom_boom", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f, minDist: 35f, maxDist: 150f);
                                FollowCamera.Shake(18f, 0.50f);
                            }
                            break;
                        }
                        case ItemId.HitogamiRat:
                        {
                            if (ev.SecondaryId == 1)
                            {
                                if (posVisible)
                                {
                                    if (e.VoiceAudio != null)
                                    {
                                        ConfigureAudioSource(e.VoiceAudio, spatial: true, minDist: 22f, maxDist: 95f);
                                        ViewClock.ApplyBulletTimeAudio(e.Audio, e.VoiceAudio, e.AudioLowPass, unit.TimeScale);
                                        PlayOneShotOn(e.VoiceAudio, "Items/HitogamiRat/im_about_to_blow");
                                    }
                                    else
                                    {
                                        PlayPositionalSound("Items/HitogamiRat/im_about_to_blow", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f, minDist: 22f, maxDist: 95f);
                                    }
                                }
                            }
                            else if (ev.SecondaryId == 2)
                            {
                                if (e.VoiceAudio != null && e.VoiceAudio.isPlaying)
                                    e.VoiceAudio.Stop();
                                if (posVisible)
                                {
                                    var acid = SpawnTimed(ItemVisual.HitogamiRatBlastMdx, unit, -1, null, 2.2f, worldPos + Vector3.up * 0.9f, Quaternion.identity);
                                    if (acid != null)
                                    {
                                        acid.SetUniformScale(2.35f);
                                        if (acid.Mdx != null) acid.Mdx.Tint = new System.Numerics.Vector4(0.55f, 1.45f, 0.32f, 1f);
                                        acid.Stop();
                                    }
                                    var splat = SpawnTimed("war3mapimported/bloodex2.mdx", unit, -1, null, 2.5f, worldPos + Vector3.up * 0.7f, Quaternion.identity);
                                    if (splat != null)
                                    {
                                        splat.SetUniformScale(1.55f);
                                        if (splat.Mdx != null) splat.Mdx.Tint = new System.Numerics.Vector4(0.32f, 1.35f, 0.25f, 1f);
                                        splat.Stop();
                                    }
                                    SpawnTimedAoeRingFlash(
                                        unit.Id, worldPos, ItemCatalog.HitogamiRatExplosionRadius, 0.50f,
                                        new Color(0.30f, 0.95f, 0.22f, 0.65f),
                                        new Color(0.68f, 1.00f, 0.34f, 0.95f),
                                        dashed: false, endScale: 1.12f);
                                    PlayPositionalSound("Items/doom_shroom_boom", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.05f, minDist: 28f, maxDist: 120f);
                                    FollowCamera.Shake(12f, 0.35f);
                                }
                            }
                            else if (ev.SecondaryId == 3)
                            {
                                if (posVisible)
                                {
                                    var puff = SpawnTimed(ItemVisual.HitogamiRatPoisonMdx, unit, -1, null, 1.6f, worldPos + Vector3.up * 0.6f, Quaternion.identity);
                                    if (puff != null)
                                    {
                                        puff.SetUniformScale(1.35f);
                                        if (puff.Mdx != null) puff.Mdx.Tint = new System.Numerics.Vector4(0.58f, 1.45f, 0.34f, 0.95f);
                                    }
                                    SpawnTimedAoeRingFlash(
                                        unit.Id, worldPos, 110f, 0.40f,
                                        new Color(0.34f, 0.94f, 0.22f, 0.54f),
                                        new Color(0.72f, 1.00f, 0.36f, 0.92f),
                                        dashed: false, endScale: 1.65f);
                                }
                            }
                            break;
                        }
                        case ItemId.Nanatsuyoru:
                        {
                            var localViewer = boundClient?.World != null && LocalOwnUnitId >= 0
                                ? boundClient.World.GetUnit(LocalOwnUnitId) : null;
                            bool viewerHasRiftPool = own || (posVisible && BuildingRiftGeometry.CanAccessBuildingRifts(localViewer));
                            if (viewerHasRiftPool)
                            {
                                Vector3 cutPos = hasWorldPos
                                    ? worldPos + Vector3.up * 1.65f
                                    : e.Transform.position + e.Transform.forward * 1.50f + Vector3.up * 1.65f;
                                var cutFx = SpawnTimed(ItemVisual.NanatsuyoruCutMdx, unit, -1, null, 0.44f,
                                    cutPos, e.Transform.rotation * Quaternion.Euler(0f, 0f, 90f), destroyImmediate: true);
                                if (cutFx != null) { cutFx.Scale = 3.20f; cutFx.BindClock(unit.Id, 1.15f); cutFx.TimeScale = 1.15f; }
                                if (own)
                                {
                                    PlaySound(e, ItemVisual.NanatsuyoruSliceSfx, 1.00f);
                                    FollowCamera.Shake(1.65f, 0.14f);
                                    GameHud.TriggerScreenFlash(
                                        new Color(0.92f, 0.08f, 0.16f, 0.24f),
                                        new Color(0f, 0f, 0f, 0f),
                                        0.16f);
                                }
                                else
                                {
                                    PlayPositionalSound(ItemVisual.NanatsuyoruSliceSfx, cutPos, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                                }
                            }
                            break;
                        }
                        case ItemId.TohsakaTokiomi:
                            if (posVisible)
                                SpawnTimed("particles/main/items/tohsaka_tokiomi/tohsaka_tokiomi.vpcf", unit, -1, null, 3f, worldPos, e.Transform.rotation);
                            break;
                        case ItemId.Bat:
                            if (posVisible)
                                SpawnTimed("particles/main/items/bat/phantom_assassin_phantom_strike_end.vpcf", unit, -1, null, 2f, worldPos, e.Transform.rotation);
                            break;
                        case ItemId.Kawarimi:
                            if (posVisible)
                            {
                                SpawnTimed("particles/main/items/kagebunshin/naruto_kagebunshin_poof.vpcf", unit, -1, null, 3f, worldPos, Quaternion.identity);
                                PlayPositionalSound("Items/kawarimi", worldPos, unit.TimeScale, unit.Id);
                            }
                            else if (CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                            {
                                PlayPositionalSound("Items/kawarimi", worldPos, unit.TimeScale, unit.Id);
                            }
                            break;
                        case ItemId.DanteClock:
                            if (!hidden || CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position)) PlaySound(e, "Items/dante_finish");
                            break;
                        case ItemId.Kaleidoscope:
                        {
                            bool isArrive = ev.SecondaryId == 1;
                            if (posVisible)
                            {
                                var fx = SpawnTimed(
                                    isArrive ? ItemVisual.KaleidoscopeArriveMdx : ItemVisual.KaleidoscopeDepartMdx,
                                    unit, -1, null, 1.5f, worldPos, Quaternion.identity);
                                if (fx != null)
                                {
                                    fx.SetUniformScale(1.5f);
                                    fx.Stop();
                                }
                                if (isArrive || hidden)
                                    PlayPositionalSound("Items/kaleidoscope_return", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f);
                            }
                            break;
                        }
                        case ItemId.Squash:
                        {
                            var sqAb = SquashAbility.Of(unit);
                            SquashAbility.UnpackEventSecondary(ev.SecondaryId, out int squashEvKind, out int evPrivTargetId, out bool evBigBob, out bool evStalkerRevealed);
                            bool isBigBob = evBigBob || sqAb?.IsBigBob == true;
                            int privTargetId = evPrivTargetId >= 0 ? evPrivTargetId
                                : (sqAb?.IsPrivateHallucination == true ? sqAb.PrivateTargetUnitId : -1);
                            bool isHallucination = privTargetId >= 0;
                            bool localHallucinationOwner = isHallucination && boundClient != null && boundClient.OwnUnitId == privTargetId;
                            if (squashEvKind == 3)
                            {
                                // Stamp any enemy killed by a direct Squash crush flat into a pancake corpse.
                                var slamSimPos = hasWorldPos ? ev.Position : unit.Position;
                                float dr = (isBigBob ? DuelState.BigBobDirectRadius : ItemCatalog.SquashDirectRadius) + 20f;
                                float dr2 = dr * dr;
                                for (int ei = 0; ei < entries.Count; ei++)
                                {
                                    var ve = entries[ei];
                                    var vu = ve.CurrentUnit;
                                    if (vu == null || vu.IsAlive || vu.IsAlly(unit) || vu.Kind != UnitKind.Hero) continue;
                                    if (isHallucination && vu.Id != privTargetId) continue;
                                    if (System.Numerics.Vector2.DistanceSquared(vu.Position, slamSimPos) <= dr2)
                                    {
                                        ve.SquashFlattenHold = 2.5f;
                                        ve.SquashFlattenElapsed = 0f;
                                    }
                                }
                            }
                            if (isHallucination)
                            {
                                if (!localHallucinationOwner)
                                    break;
                                var privUnit = (uint)privTargetId < (uint)entries.Count
                                    ? entries[privTargetId].CurrentUnit
                                    : boundClient?.World?.GetUnit(privTargetId);
                                bool hallucinationRevealedNow = evStalkerRevealed
                                    && (privUnit == null || !privUnit.IsAlive || Simulation.RevealsInvisibleStalkers(privUnit));
                                if (!hallucinationRevealedNow)
                                    break;
                            }
                            bool isInvisibleStalker = isHallucination && isBigBob;
                            if (!posVisible && hidden)
                            {
                                if (isInvisibleStalker)
                                {
                                    // Invisible Big Bob stalking from Fog of War while Mystic Eyes are open: distant "Hm?!" / heavy footsteps + distance-scaled tremor.
                                    Vector3 refPos = (uint)privTargetId < (uint)entries.Count && entries[privTargetId].Transform != null
                                        ? entries[privTargetId].Transform.position
                                        : (Own != null ? Own.position : worldPos);
                                    float distMeters = Vector3.Distance(worldPos, refPos);
                                    if (squashEvKind == 0)
                                    {
                                        string hmmClip = (ev.Id & 1u) == 0u ? "Items/Squash/squash_hmm" : "Items/Squash/squash_hmm2";
                                        PlayPositionalSound(hmmClip, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.95f, minDist: 44f, maxDist: 210f);
                                    }
                                    else if (squashEvKind == 2 || squashEvKind == 3)
                                    {
                                        PlayPositionalSound("Items/Squash/gargantuar_thump", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.65f, minDist: 46f, maxDist: 220f);
                                        float atten = Mathf.Clamp01(1f - distMeters / 26f);
                                        float amp = Mathf.Lerp(2.2f, squashEvKind == 3 ? 22f : 18f, atten * atten);
                                        FollowCamera.Shake(amp, 0.28f);
                                    }
                                    break;
                                }
                                // Sky-falling Duel Squash Rain & Big Bob slams still rumble the cavern camera even across Fog of War.
                                if (!isHallucination && (squashEvKind == 2 || squashEvKind == 3) && (sqAb?.FallingFromSky == true || isBigBob))
                                    FollowCamera.Shake(squashEvKind == 3 ? 12f : 8.5f, 0.24f);
                                break;
                            }
                            if (squashEvKind == 0)
                            {
                                SpawnTimedAoeRingFlash(
                                    unit.Id, worldPos, isBigBob ? 125f : 72f, 0.35f,
                                    new Color(0.86f, 0.96f, 0.22f, 0.55f),
                                    new Color(1.00f, 1.00f, 0.45f, 0.90f),
                                    dashed: false, endScale: 1.75f);
                                string hmmClip = (ev.Id & 1u) == 0u ? "Items/Squash/squash_hmm" : "Items/Squash/squash_hmm2";
                                PlayPositionalSound(hmmClip, worldPos, unit.TimeScale, unit.Id, volumeScale: isBigBob ? 2.0f : 1.85f, minDist: isBigBob ? 44f : 32f, maxDist: isBigBob ? 160f : 125f);
                            }
                            else if (squashEvKind == 1)
                            {
                                var dust = SpawnTimed(ItemVisual.SquashDustMdx, unit, -1, null, 0.70f, worldPos, Quaternion.identity);
                                if (dust != null) { dust.SetUniformScale(isBigBob ? 1.15f : 0.65f); dust.Stop(); }
                            }
                            else if (squashEvKind == 2)
                            {
                                // Miss / outer-splash impact: clean flat ground crater + crisp shockwave rings
                                // (for hallucination regular squashes, reveal a sharp crimson schizophrenia shatter!).
                                var crack = SpawnTimed(ItemVisual.SquashCrackMdx, unit, -1, null, 1.8f, worldPos, Quaternion.identity);
                                if (crack != null) { crack.SetUniformScale(isBigBob ? 1.38f : 0.85f); crack.Stop(); }
                                float r = isBigBob ? DuelState.BigBobImpactRadius : ItemCatalog.SquashImpactRadius;
                                float startR = isBigBob ? 140f : 95f;
                                if (isHallucination && !isBigBob)
                                {
                                    SpawnTimedAoeRingFlash(
                                        unit.Id, worldPos, startR, 0.34f,
                                        new Color(0.92f, 0.06f, 0.16f, 0.65f),
                                        new Color(1.00f, 0.32f, 0.42f, 0.94f),
                                        dashed: false, endScale: Mathf.Max(1.35f, r / startR));
                                    var dl = SpawnTimed(AbilityVisual.TohnoSajuDeathLineRedMdx, unit, -1, null, 0.36f, worldPos + Vector3.up * 0.65f, Quaternion.Euler(0f, (ev.Id * 37u) % 360u, -20f), destroyImmediate: true);
                                    if (dl != null) dl.Scale = 1.15f;
                                }
                                else
                                {
                                    SpawnTimedAoeRingFlash(
                                        unit.Id, worldPos, startR, 0.28f,
                                        new Color(0.56f, 0.94f, 0.24f, 0.55f),
                                        new Color(0.88f, 1.00f, 0.44f, 0.88f),
                                        dashed: false, endScale: r / startR);
                                    SpawnTimedAoeRingFlash(
                                        unit.Id, worldPos, r, 0.42f,
                                        new Color(0.95f, 0.62f, 0.20f, 0.42f),
                                        new Color(1.00f, 0.82f, 0.36f, 0.72f),
                                        dashed: true, endScale: 1.10f);
                                }
                                PlayPositionalSound("Items/Squash/gargantuar_thump", worldPos, unit.TimeScale, unit.Id, volumeScale: isBigBob ? 1.62f : 1.40f, minDist: isBigBob ? 46f : 34f, maxDist: isBigBob ? 170f : 135f);
                                FollowCamera.Shake(isBigBob ? 18f : 14f, isBigBob ? 0.36f : 0.32f);
                            }
                            else if (squashEvKind == 3)
                            {
                                // Direct hit pancake crush: reveal crimson shatter for hallucination regular squashes.
                                if (isHallucination && !isBigBob)
                                {
                                    var dl = SpawnTimed(AbilityVisual.TohnoSajuDeathLineRedMdx, unit, -1, null, 0.38f, worldPos + Vector3.up * 0.75f, Quaternion.Euler(0f, (ev.Id * 53u) % 360u, 22f), destroyImmediate: true);
                                    if (dl != null) dl.Scale = 1.25f;
                                }
                                PlayPositionalSound("Items/Squash/gargantuar_thump", worldPos, unit.TimeScale, unit.Id, volumeScale: isBigBob ? 1.68f : 1.45f, minDist: isBigBob ? 46f : 34f, maxDist: isBigBob ? 170f : 135f);
                                FollowCamera.Shake(isBigBob ? 22f : 18f, isBigBob ? 0.45f : 0.40f);
                            }
                            break;
                        }
                        case ItemId.BlinkDagger:
                            if (posVisible)
                            {
                                SpawnTimed("particles/main/items/bat/phantom_assassin_phantom_strike_end.vpcf", unit, -1, null, 2f, worldPos, e.Transform.rotation);
                                PlayPositionalSound("Items/kawarimi", worldPos, unit.TimeScale, unit.Id);
                            }
                            else if (CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                            {
                                PlayPositionalSound("Items/kawarimi", worldPos, unit.TimeScale, unit.Id);
                            }
                            break;
                        case ItemId.DustOfAppearance:
                            if (posVisible)
                            {
                                float dustRadius = ItemCatalog.DustRadius;
                                SpawnTimedAoeRingFlash(
                                    unit.Id, worldPos, 90f, 0.50f,
                                    new Color(0.45f, 0.85f, 1.00f, 0.72f),
                                    new Color(0.70f, 0.95f, 1.00f, 0.90f),
                                    dashed: false, endScale: dustRadius / 90f);
                                SpawnTimedAoeRingFlash(
                                    unit.Id, worldPos, 140f, 0.78f,
                                    new Color(0.76f, 0.56f, 1.00f, 0.60f),
                                    new Color(0.95f, 0.82f, 1.00f, 0.82f),
                                    dashed: true, endScale: dustRadius / 140f);
                                SpawnTimedAoeRingFlash(
                                    unit.Id, worldPos, dustRadius, 0.65f,
                                    new Color(0.55f, 0.82f, 1.00f, 0.36f),
                                    new Color(0.84f, 0.72f, 1.00f, 0.55f),
                                    dashed: true, endScale: 1.02f);
                                PlayPositionalSound("Items/dust_of_appearance", worldPos, unit.TimeScale, unit.Id);
                            }
                            else if (CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                            {
                                PlayPositionalSound("Items/dust_of_appearance", worldPos, unit.TimeScale, unit.Id);
                            }
                            break;
                        case ItemId.Contract:
                            if (!hidden)
                            {
                                var followAt = e.HitLocation != null ? e.HitLocation : e.Transform;
                                SpawnTimed("particles/items2_fx/refresher.vpcf", unit, unit.Id, followAt, 2f, HitPos(e, 1f), e.Transform.rotation, positionOnly: true);
                                PlaySound(e, "Items/contract");
                            }
                            else if (CanHearMansionFoggedSound(unit, hasWorldPos ? ev.Position : unit.Position))
                            {
                                PlaySound(e, "Items/contract");
                            }
                            break;
                        case ItemId.VespaRelic:
                            TriggerBleedBurstFx(e, unit, hidden, playSound: true);
                            break;
                        case ItemId.WardObserver:
                        case ItemId.WardSentry:
                            if (ev.SecondaryId == 1)
                            {
                                var viewerUnit = boundClient?.World?.GetUnit(boundUnitId);
                                bool ownTeamWard = viewerUnit != null && viewerUnit.IsAlly(unit);
                                if (ownTeamWard || posVisible)
                                    AddCallout(unit.Id, worldPos + Vector3.up * 1.65f, CombatCalloutKind.WardDestroyed);
                            }
                            break;
                    }
                    break;
                }
                case SimEventKind.DashHit:
                    EnsureLoadoutViewForUnit(e, unit);
                    e.LoadoutView?.OnDashHit(this, e, unit, in ev, own, hidden);
                    break;
                case SimEventKind.AbilityCue:
                    EnsureLoadoutViewForUnit(e, unit);
                    e.LoadoutView?.OnAbilityCue(this, e, unit, in ev, own, hidden);
                    break;
                case SimEventKind.PropShocked:
                    HandlePropShockedEvent(e, unit, in ev, own);
                    break;
                case SimEventKind.DuelCue:
                    DuelIntroTheaterView.OnDuelCue(this, unit, ev, ResolveHeroPrefab(Loadouts.LiShuwen), own);
                    break;
                case SimEventKind.PepsimanCue:
                    PepsimanRaceOverlayView.OnPepsimanCue(this, unit, ev, net?.Client?.World?.GetUnit(net.Client.OwnUnitId));
                    break;
            }
            e.LoadoutView?.OnSimEvent(this, e, unit, in ev, own, hidden);
        }

        sealed class ProjectileView
        {
            public VfxPlayer.Effect Effect;
            public VfxPlayer.Effect RiderEffect;
            public BillyBulletTrail BillyTrail;
            public VfxPlayer.Effect BoostTrailFx;
            public Vector3 LastPos;
            public Quaternion LastRot = Quaternion.identity;
            public bool NearEnd, Seen, StopOnDestroy, DestroyImmediately, IsBillyBullet;
            public BillyTrailStyle BillyTrailStyle;
            public BillyBulletTrajMode BillyMode;
            public Vector3 BillyStartWorld, BillyEndWorld, BillyBarrelOffsetXZ;
            public System.Numerics.Vector2 BillyOriginSim;
            public float BillyStartHeight, BillyEndHeight, BillyTotalDist, BillyFxLife;
            public float BillyScale = 1f;
            public int BillySourceId;
            public byte BillyBatBoostCount;
            public bool BillyParried;
        }

        readonly Dictionary<int, ProjectileView> ownProjectiles = new Dictionary<int, ProjectileView>();
        readonly Dictionary<int, ProjectileView> remoteProjectiles = new Dictionary<int, ProjectileView>();

        void SwitchControlledHero(ClientPrediction client)
        {
            boundUnitId = client.OwnUnitId;
            FollowCamera.ClearDisorient();
            ReassignProjectiles(client.World, boundUnitId);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.LoadoutView is ZenitsuLoadoutView zk && zk.RouteEffects.Count > 0)
                {
                    foreach (var beam in zk.RouteEffects) beam.Destroy();
                    zk.RouteEffects.Clear();
                    zk.ShownRouteCount = 0;
                }
                if (e.LoadoutView is MasterLoadoutView mv && mv.SealQPreview != null)
                {
                    mv.SealQPreview.Destroy();
                    mv.SealQPreview = null;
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
                if (target.TryGetValue(id, out var existing))
                {
                    existing.Effect?.Destroy();
                    existing.RiderEffect?.Destroy();
                    DetachBillyBulletTrail(existing.BillyTrail);
                    existing.BoostTrailFx?.Destroy();
                }
                target[id] = view;
            }
        }

        internal static float Median5(float a, float b, float c, float d, float e)
        {
            static void Order(ref float x, ref float y) { if (x > y) (x, y) = (y, x); }
            Order(ref a, ref b); Order(ref d, ref e);
            Order(ref a, ref c); Order(ref b, ref c);
            Order(ref a, ref d); Order(ref c, ref d);
            Order(ref b, ref e); Order(ref b, ref c);
            return c;
        }

        // Five-sample median along the flight line ignores 1-2 cell heightmap cracks/seams while preserving ramps and stairs.
        internal static float SampleGroundY(System.Numerics.Vector2 simPos, System.Numerics.Vector2 dir, System.Func<float, float, float> sampler)
        {
            var d = dir.LengthSquared() > 1e-6f ? dir / System.MathF.Sqrt(dir.LengthSquared()) : System.Numerics.Vector2.UnitX;
            const float step = 48f;
            float G(float offset) { var p = simPos + d * offset; return sampler(p.X, p.Y); }
            return Median5(G(-2f * step), G(-step), G(0f), G(step), G(2f * step));
        }

        internal static float SampleGroundY(System.Numerics.Vector2 simPos, System.Numerics.Vector2 dir) =>
            SampleGroundY(simPos, dir, static (sx, sy) => WorldScale.GroundY(sx * WorldScale.MetersPerUnit, sy * WorldScale.MetersPerUnit));

        internal static void EvaluateProjectileSlopeLookAhead(
            System.Numerics.Vector2 simPos,
            System.Numerics.Vector2 dir,
            float speed,
            System.Func<float, float, float> simGroundSampler,
            out float groundH,
            out System.Numerics.Vector2 targetSim,
            out float targetGroundH,
            out float slopeScale,
            float maxScale = 3f)
        {
            var d = dir.LengthSquared() > 1e-6f ? dir / System.MathF.Sqrt(dir.LengthSquared()) : System.Numerics.Vector2.UnitX;
            float lookAheadUnits = Mathf.Clamp(speed * 0.08f, 64f, 160f);
            groundH = SampleGroundY(simPos, d, simGroundSampler);
            targetSim = simPos + d * lookAheadUnits;
            targetGroundH = SampleGroundY(targetSim, d, simGroundSampler);
            float dz = targetGroundH - groundH;
            slopeScale = Mathf.Clamp(Mathf.Sqrt(1f + (dz / lookAheadUnits) * (dz / lookAheadUnits)), 1f, maxScale);
        }

        MapPropViews.ProjectilePosSampler cachedPropProjectileSampler;

        System.Numerics.Vector2 SamplePropProjectileSimPos(Projectile p, Simulation world, float t, bool own) =>
            SampleTrackedProjectileSimPos(p, world, t, own, out _, out _);

        void DrawAllProjectiles(Simulation ownWorld, float ownT, Simulation remoteWorld, float remoteT, int ownUnitId, bool worldPaused)
        {
            DrawProjectiles(ownWorld, ownT, ownProjectiles, ownUnitId, own: true);
            DrawProjectiles(remoteWorld, remoteT, remoteProjectiles, ownUnitId, own: false);
            mapPropViews.Sync(MapWorld.Current, ownWorld, ownT, remoteWorld, remoteT, ownUnitId, worldPaused,
                cachedPropProjectileSampler ??= SamplePropProjectileSimPos, statusDrawList, groundDecalDrawList);
            UpdateShiroWorldVisuals(ownWorld, remoteWorld, ownT, remoteT, ownUnitId, worldPaused);
        }

        void DrawProjectiles(Simulation world, float t, Dictionary<int, ProjectileView> projectileViews, int ownUnitId, bool own)
        {
            var visionWorld = boundClient?.World;
            var ownUnit = ownUnitId >= 0 && visionWorld != null ? visionWorld.GetUnit(ownUnitId) : null;
            int ownTeam = ownUnit?.Team ?? -1;
            foreach (var v in projectileViews.Values) v.Seen = false;
            var projectiles = world.Projectiles;
            bool hasMapProps = MapWorld.Current != null && MapWorld.Current.Nav.IsLoaded;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.MapPropId >= 0 && hasMapProps) continue;
                if (p.SourceItem == ItemId.PepsiCan || p.SourceItem == ItemId.ColaCan) continue;
                var source = world.GetUnit(p.SourceId);
                if (IsLocalOwned(world, source, ownUnitId) != own) continue;
                var visual = source != null ? Visual(source, p.AbilityIndex) : null;
                bool isBillyBullet = TryResolveBillyProjectile(source, p, out var billyBulletPath, out var billyTrailStyle, out var billyScale);
                float heightUnits = p.SourceItem == ItemId.DoomShroom ? 0f : p.SourceItem != ItemId.None ? 160f : isBillyBullet ? 135f : visual?.ProjectileHeight ?? 0f;
                float heightOffset = heightUnits * WorldScale.MetersPerUnit;
                if (!projectileViews.TryGetValue(p.Id, out var view))
                {
                    string path = isBillyBullet ? billyBulletPath : p.SourceItem switch
                    {
                        ItemId.PigBrick or ItemId.PigBrickPoint => "particles/main/items/pig_brick/pig_brick.vpcf",
                        ItemId.FatePig or ItemId.MegaPigShroom => "particles/main/items/fate_pig/pig_fate.vpcf",
                        ItemId.DoomShroom => ItemVisual.DoomShroomMdx,
                        _ => visual?.ProjectileEffect,
                    };
                    view = new ProjectileView
                    {
                        StopOnDestroy = isBillyBullet || visual?.ProjectileStopOnDestroy == true,
                        // shortcut: stock pig_balloon_fx has no pop clip, so end-cap would freeze the static mesh for 1-2s; switch back to Stop() if animations are imported.
                        DestroyImmediately = p.SourceItem != ItemId.None,
                        IsBillyBullet = isBillyBullet,
                        BillyTrailStyle = billyTrailStyle,
                        BillyScale = isBillyBullet ? billyScale : 1f,
                        BillyBatBoostCount = p.BatBoostCount,
                    };
                    Vector3 spawnPos;
                    Quaternion spawnRot;
                    Vector3 billyInitVel = default;
                    float billyInitLife = 1f;
                    if (isBillyBullet)
                    {
                        InitBillyBulletTrajectory(view, world, source, p, out spawnPos, out spawnRot, out billyInitVel, out billyInitLife);
                    }
                    else
                    {
                        spawnPos = WorldScale.ToWorldFlat(p.Position) + Vector3.up * (SampleGroundY(p.Position, p.Direction) + heightOffset);
                        var spawnDir = p.SourceItem == ItemId.DoomShroom
                            ? Vector3.back
                            : new Vector3(p.Direction.X, 0f, p.Direction.Y);
                        spawnRot = spawnDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(spawnDir) : Quaternion.identity;
                    }
                    var fx = path != null ? VfxPlayer.Play(path, spawnPos, spawnRot) : null;
                    if (fx != null && p.SourceItem == ItemId.DoomShroom)
                    {
                        fx.SetUniformScale(0.85f);
                        if (fx.Mdx != null)
                        {
                            var seqs = fx.Mdx.Definition.Sequences;
                            for (int s = 0; s < seqs.Count; s++)
                                if (string.Equals(seqs[s].Name, "Spell", System.StringComparison.OrdinalIgnoreCase))
                                { fx.Mdx.SetSequence(s); break; }
                        }
                    }
                    else
                    {
                        float effScale = isBillyBullet ? billyScale : (visual != null ? visual.ProjectileScale : 1f);
                        if (fx != null && effScale > 0f && effScale != 1f) fx.Scale = effScale;
                    }
                    float spawnSlow = world.ProjectileSpeedScale(p);
                    float spawnClockMult = p.Clock.Scale * spawnSlow;
                    fx?.BindClock(p.SourceId, spawnClockMult);
                    bool projIsEnemy = ownUnit != null
                        ? visionWorld != null && visionWorld.IsProjectileHostileTo(p, ownUnit)
                        : (ownTeam >= 0 && p.Team != ownTeam);
                    bool spawnConcealedByAbility = projIsEnemy && visionWorld != null && source != null
                        && p.SourceItem == ItemId.None
                        && (uint)p.AbilityIndex < (uint)source.Abilities.Count
                        && source.Abilities[p.AbilityIndex].IsProjectileHiddenFromEnemies(visionWorld, source, p, p.Position);
                    bool spawnHidden = spawnConcealedByAbility || (projIsEnemy && visionWorld != null
                        && !(FogOfWarView.TrySampleSimPointVisible(p.Position, out bool spawnVis, ownTeam)
                            ? spawnVis
                            : (ownUnit != null ? visionWorld.HasSightFor(ownUnit, p.Position) : visionWorld.HasTeamSight(p.Position, ownTeam))));
                    if (isBillyBullet)
                    {
                        ApplyBillyBulletControlPoints(fx, spawnPos, billyInitVel, billyInitLife, syncParticle: false);
                        view.BillyTrail = StartBillyBulletTrail(
                            billyTrailStyle, spawnPos, billyInitVel, p.SourceId, spawnClockMult, billyScale, spawnHidden,
                            slowScale: spawnSlow);
                    }
                    if (fx != null && spawnHidden) fx.Hidden = true;
                    view.Effect = fx;
                    if (p.SourceItem == ItemId.MegaPigShroom)
                    {
                        var riderPos = spawnPos + Vector3.up * 0.45f;
                        var rider = VfxPlayer.Play(ItemVisual.DoomShroomMdx, riderPos, Quaternion.LookRotation(Vector3.back));
                        if (rider != null)
                        {
                            rider.SetUniformScale(0.65f);
                            if (rider.Mdx != null)
                            {
                                var seqs = rider.Mdx.Definition.Sequences;
                                for (int s = 0; s < seqs.Count; s++)
                                    if (string.Equals(seqs[s].Name, "Spell", System.StringComparison.OrdinalIgnoreCase))
                                    { rider.Mdx.SetSequence(s); break; }
                            }
                            rider.BindClock(p.SourceId, spawnClockMult);
                            if (spawnHidden) rider.Hidden = true;
                        }
                        view.RiderEffect = rider;
                    }
                    view.LastPos = spawnPos;
                    view.LastRot = spawnRot;
                    projectileViews.Add(p.Id, view);
                }
                view.Seen = true;
                float sourceScale = source?.TimeScale ?? world.GlobalTimeScale;
                float extSlow = world.ProjectileSpeedScale(p);
                float clockMult = p.Clock.Scale * extSlow;
                float scale = sourceScale * clockMult;
                float tick = Simulation.TickDt * scale;
                var simPos = SampleTrackedProjectileSimPos(p, world, t, own, out bool pushed, out var actualStep);
                view.NearEnd = p.Duration - p.Elapsed <= 2f * tick || p.Distance - p.Traveled <= 2f * p.CurrentSpeed * tick;
                bool fxAlive = view.Effect != null && view.Effect.IsAlive;
                var drawProjectile = p.SourceItem == ItemId.None ? visual?.DrawProjectile : null;
                var drawProjectileState = p.SourceItem == ItemId.None ? visual?.DrawProjectileState : null;
                if (!view.IsBillyBullet && !fxAlive && drawProjectile == null && drawProjectileState == null) continue;
                bool projIsEnemyCur = ownUnit != null
                    ? visionWorld != null && visionWorld.IsProjectileHostileTo(p, ownUnit)
                    : (ownTeam >= 0 && p.Team != ownTeam);
                bool projConcealedByAbility = projIsEnemyCur && visionWorld != null && source != null
                    && p.SourceItem == ItemId.None
                    && (uint)p.AbilityIndex < (uint)source.Abilities.Count
                    && source.Abilities[p.AbilityIndex].IsProjectileHiddenFromEnemies(visionWorld, source, p, simPos);
                bool projHidden = projConcealedByAbility || (projIsEnemyCur && visionWorld != null
                    && !(FogOfWarView.TrySampleSimPointVisible(simPos, out bool projVis, ownTeam)
                        ? projVis
                        : (ownUnit != null ? visionWorld.HasSightFor(ownUnit, simPos) : visionWorld.HasTeamSight(simPos, ownTeam))));
                if (fxAlive)
                {
                    view.Effect.ClockMultiplier = clockMult;
                    view.Effect.TimeScale = scale;
                    view.Effect.Hidden = projHidden;
                }
                EvaluateProjectileSlopeLookAhead(
                    simPos, p.Direction, p.CurrentSpeed,
                    static (sx, sy) => WorldScale.GroundY(sx * WorldScale.MetersPerUnit, sy * WorldScale.MetersPerUnit) / WorldScale.MetersPerUnit,
                    out float groundH, out var targetSim, out float targetGroundH, out float slopeScale);
                float groundY = groundH * WorldScale.MetersPerUnit;
                float targetGroundY = targetGroundH * WorldScale.MetersPerUnit;
                var pos = WorldScale.ToWorldFlat(simPos) + Vector3.up * (groundY + heightOffset);
                var dir = p.SourceItem == ItemId.DoomShroom
                    ? Vector3.back
                    : new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                if (view.IsBillyBullet)
                    UpdateBillyBulletView(view, world, p, simPos, groundY, clockMult, extSlow, projHidden, out pos, out rot);
                if (!projHidden)
                {
                    if (drawProjectileState != null) drawProjectileState(pos, rot, p);
                    else drawProjectile?.Invoke(pos, rot, p.Elapsed);
                }
                view.LastPos = pos;
                view.LastRot = rot;
                if (p.BatBoostCount > 0)
                {
                    var boostTint = MetalBatEffectTintFor(world.GetUnit(p.SenderId) ?? source);
                    float boostScale = Mathf.Clamp((p.Params.Radius > 1f ? p.Params.Radius / 92f : 0.78f)
                        * (0.86f + 0.08f * Mathf.Min(p.BatBoostCount, 3)), 0.72f, 1.40f);
                    if (view.BoostTrailFx == null || !view.BoostTrailFx.IsAlive)
                    {
                        view.BoostTrailFx = VfxPlayer.Play(AbilityVisual.MetalBatProjTrailMdx, pos, rot);
                        if (view.BoostTrailFx != null)
                        {
                            view.BoostTrailFx.SetUniformScale(boostScale);
                            if (boostTint != Color.white) view.BoostTrailFx.SetTint(boostTint);
                            view.BoostTrailFx.BindClock(p.SourceId, clockMult);
                        }
                    }
                    if (view.BoostTrailFx != null && view.BoostTrailFx.IsAlive)
                    {
                        view.BoostTrailFx.SetUniformScale(boostScale);
                        view.BoostTrailFx.SetTint(boostTint);
                        view.BoostTrailFx.ClockMultiplier = clockMult;
                        view.BoostTrailFx.Hidden = projHidden;
                        view.BoostTrailFx.SetControlPoint(0, pos, rot);
                    }
                }
                else if (view.BoostTrailFx != null)
                {
                    if (view.BoostTrailFx.IsAlive) view.BoostTrailFx.Stop();
                    view.BoostTrailFx = null;
                }
                var cp1 = WorldScale.ToWorldFlat(targetSim) + Vector3.up * (targetGroundY + heightOffset);
                if (view.IsBillyBullet || !fxAlive)
                {
                    // Billy bullets updated above via UpdateBillyBulletView (full 3D trajectory + procedural bullet model + trails).
                }
                else if (view.Effect.Mdx != null)
                {
                    if (p.SourceItem == ItemId.DoomShroom)
                    {
                        float frac = p.Duration > 0f ? Mathf.Clamp01(p.Elapsed / p.Duration) : 1f;
                        view.Effect.SetUniformScale(Mathf.Lerp(0.85f, 2.60f, frac));
                        view.Effect.TimeScale = scale * 0.75f;
                        float pulse = 0.5f + 0.5f * Mathf.Sin(p.Elapsed * Mathf.Lerp(8f, 24f, frac));
                        float gb = Mathf.Lerp(1f, 0.18f, frac) * Mathf.Lerp(0.85f, 1f, pulse);
                        view.Effect.Mdx.Tint = new System.Numerics.Vector4(1.05f + 0.65f * frac, gb, gb, 1f);
                        if (!projHidden)
                        {
                            float innerR = ItemCatalog.DoomShroomInnerRadius;
                            float outerR = ItemCatalog.DoomShroomOuterRadius;
                            PushAoeZoneDecal(
                                pos, outerR,
                                new Color(0.58f, 0.16f, 0.85f, 0.28f + 0.14f * frac),
                                new Color(0.82f, 0.36f, 1.00f, 0.42f + 0.22f * frac),
                                yawDeg: p.Elapsed * 22f, dashed: true);
                            PushAoeZoneDecal(
                                pos, innerR,
                                new Color(0.95f, 0.14f, 0.22f, 0.26f + 0.26f * frac),
                                new Color(1.00f, 0.30f, 0.32f, 0.52f + 0.36f * frac),
                                yawDeg: -p.Elapsed * 35f, dashed: false);
                            PushAoeZoneDecal(
                                pos, Mathf.Lerp(60f, innerR, frac),
                                new Color(1.00f, 0.26f, 0.16f, 0.24f + 0.24f * frac),
                                new Color(1.00f, 0.68f, 0.28f, 0.55f + 0.35f * frac),
                                yawDeg: 0f, dashed: false);
                        }
                    }
                    view.Effect.SetControlPoint(0, pos, rot);
                }
                else if (pushed)
                {
                    // Sync single-particle projectile VFX (e.g. PigBrick) to the real pushed position so it never detaches forward!
                    view.Effect.SetControlPoint(3, pos, rot);
                    view.Effect.SetControlPoint(1, pos, Quaternion.identity);
                    float realSpeed = actualStep.Length() / Mathf.Max(1e-4f, Simulation.TickDt * Mathf.Max(0.1f, sourceScale));
                    VfxPlayer.SetControlPointValue(view.Effect, 2, new Vector3(realSpeed / Mathf.Max(0.1f, p.Clock.Scale), 0f, 0f));
                    if (view.Effect.System != null && view.Effect.System.Particles.Count == 1)
                    {
                        var srcPos = VfxPlayer.ToSource(pos);
                        view.Effect.System.Particles.Vectors(Fbt.Vfx.Field.Position)[0] = srcPos;
                        view.Effect.System.Particles.Vectors(Fbt.Vfx.Field.PositionPrevious)[0] = srcPos;
                    }
                }
                else
                {
                    view.Effect.SetControlPoint(3, pos, rot);
                    view.Effect.SetControlPoint(1, cp1, Quaternion.identity);
                    VfxPlayer.SetControlPointValue(view.Effect, 2, new Vector3(p.CurrentSpeed * slopeScale, 0f, 0f));
                }

                if (p.SourceItem == ItemId.MegaPigShroom)
                {
                    float frac = p.Duration > 0f ? Mathf.Clamp01(p.Elapsed / p.Duration) : 1f;
                    if (view.RiderEffect != null && view.RiderEffect.IsAlive)
                    {
                        var riderPos = pos + Vector3.up * Mathf.Lerp(0.42f, 0.72f, frac);
                        view.RiderEffect.SetUniformScale(Mathf.Lerp(0.65f, 2.35f, frac));
                        view.RiderEffect.ClockMultiplier = clockMult;
                        view.RiderEffect.TimeScale = scale * 0.75f;
                        view.RiderEffect.Hidden = projHidden;
                        if (view.RiderEffect.Mdx != null)
                        {
                            float pulse = 0.5f + 0.5f * Mathf.Sin(p.Elapsed * Mathf.Lerp(8f, 24f, frac));
                            float gb = Mathf.Lerp(1f, 0.18f, frac) * Mathf.Lerp(0.85f, 1f, pulse);
                            view.RiderEffect.Mdx.Tint = new System.Numerics.Vector4(1.05f + 0.65f * frac, gb, gb, 1f);
                        }
                        view.RiderEffect.SetControlPoint(0, riderPos, Quaternion.LookRotation(Vector3.back));
                    }
                    if (!projHidden)
                    {
                        var groundPos = WorldScale.ToWorldFlat(simPos) + Vector3.up * groundY;
                        float innerR = ItemCatalog.DoomShroomInnerRadius;
                        float outerR = ItemCatalog.DoomShroomOuterRadius;
                        PushAoeZoneDecal(
                            groundPos, outerR,
                            new Color(0.58f, 0.16f, 0.85f, 0.24f + 0.14f * frac),
                            new Color(0.82f, 0.36f, 1.00f, 0.38f + 0.22f * frac),
                            yawDeg: p.Elapsed * 22f, dashed: true);
                        PushAoeZoneDecal(
                            groundPos, innerR,
                            new Color(0.95f, 0.14f, 0.22f, 0.24f + 0.26f * frac),
                            new Color(1.00f, 0.30f, 0.32f, 0.48f + 0.36f * frac),
                            yawDeg: -p.Elapsed * 35f, dashed: false);
                        PushAoeZoneDecal(
                            groundPos, Mathf.Lerp(60f, innerR, frac),
                            new Color(1.00f, 0.26f, 0.16f, 0.22f + 0.24f * frac),
                            new Color(1.00f, 0.68f, 0.28f, 0.52f + 0.35f * frac),
                            yawDeg: 0f, dashed: false);
                    }
                }
            }
            deadProjectiles.Clear();
            foreach (var kv in projectileViews)
            {
                if (kv.Value.Seen) continue;
                deadProjectiles.Add(kv.Key);
                if (kv.Value.BoostTrailFx != null && kv.Value.BoostTrailFx.IsAlive) kv.Value.BoostTrailFx.Stop();
                if (kv.Value.RiderEffect != null && kv.Value.RiderEffect.IsAlive) kv.Value.RiderEffect.Destroy();
                if (kv.Value.IsBillyBullet && TryHandoffBillyGroundTrail(kv.Value)) continue;
                if (kv.Value.BillyTrail != null)
                {
                    DetachBillyBulletTrail(kv.Value.BillyTrail, completeSelfDriven: false, finalPos: kv.Value.LastPos);
                    kv.Value.BillyTrail = null;
                }
                var effect = kv.Value.Effect;
                if (effect == null || !effect.IsAlive) continue;
                if (!effect.Hidden && !kv.Value.DestroyImmediately && (kv.Value.NearEnd || kv.Value.StopOnDestroy)) effect.Stop();
                else effect.Destroy();
            }
            for (int i = 0; i < deadProjectiles.Count; i++) projectileViews.Remove(deadProjectiles[i]);
        }

        bool IsDoomShroomEventVisible(Unit owner, System.Numerics.Vector2 simPos, bool own, bool hidden, bool isDetonation)
        {
            if (own) return true;
            var world = boundClient?.World;
            var localHero = world != null && boundClient.OwnUnitId >= 0 ? world.GetUnit(boundClient.OwnUnitId) : null;
            if (localHero != null)
            {
                if (owner != null && localHero.IsAlly(owner)) return true;
                if (isDetonation)
                {
                    float audible = ItemCatalog.DoomShroomOuterRadius + 400f;
                    if (System.Numerics.Vector2.DistanceSquared(localHero.Position, simPos) <= audible * audible)
                        return true;
                }
            }
            return simPos != default ? IsPointVisible(simPos) : !hidden;
        }

        static void FreezeDashClip(Entry e, Unit unit)
        {
            if (!(unit.Dash is DashState d) || e.Animation == null) return;
            var visual = Visual(unit, d.AbilityIndex);
            if (visual?.DashClip == null || e.Clip != visual.DashClip) return;
            if (e.Animation[visual.DashClip] is AnimationState dashState)
                dashState.speed = visual.DashFreezeAt >= 0f && d.Elapsed >= visual.DashFreezeAt
                    ? 0f : visual.DashRate * unit.TimeScale * unit.DashSpeedMultiplier * d.Clock.Scale;
        }

        internal static void ClearActionClip(Entry e)
        {
            e.ActionRemaining = 0f;
            e.PlayOutRate = -1f;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
        }

        static bool ResolveClipActing(Entry e, Unit unit, bool isDead, bool specialActing, bool interrupted, bool worldPaused)
        {
            bool stunnedOut = Simulation.HasUndispellableStun(unit)
                || (Simulation.IsEffectivelyStunned(unit) && !e.ActionIgnoresStun);
            bool clipActing = !isDead && !specialActing && !stunnedOut && (!interrupted || e.ActionIgnoresInterrupt)
                && (e.ActionRemaining > 0f || PlayOut(e, unit));
            if (clipActing && e.ActionRemaining > 0f && !float.IsPositiveInfinity(e.ActionRemaining)
                && e.Clip != null && e.Animation != null && e.Animation[e.Clip] != null)
                e.Animation[e.Clip].speed = ResolveActionClipSpeed(e, unit);
            else if (!worldPaused && !clipActing && !specialActing)
                ClearActionClip(e);
            return clipActing;
        }

        internal static bool PlayOut(Entry e, Unit unit)
        {
            if (e.PlayOutRate < 0f) return false;
            var state = e.Animation != null && e.Clip != null ? e.Animation[e.Clip] : null;
            bool ordered = unit.MoveTarget != null || unit.Casting != null || unit.Dash != null;
            if (state == null || ordered || !e.Animation.IsPlaying(e.Clip) || state.time >= state.length)
            {
                e.PlayOutRate = -1f;
                return false;
            }
            state.speed = e.PlayOutRate * unit.TimeScale;
            return true;
        }

        internal static bool PlayFromStart(Entry e, string clip, float speed, float unitTimeScale = 1f, float fadeOverride = -1f)
        {
            var state = e.Animation != null ? e.Animation[clip] : null;
            if (state == null) return false;
            if (e.LoadoutView is IkkiLoadoutView ik) ik.IkkiSwordRibbon?.BreakStrip();
            e.PlayOutRate = -1f;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
            state.speed = speed;
            state.time = 0f;
            if (e.Bodygroups != null) e.Bodygroups.ApplyAt(state.clip, 0f);
            float fade = fadeOverride >= 0f ? fadeOverride : Fade(e);
            e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(fade, unitTimeScale));
            e.Clip = clip;
            return true;
        }

        internal void Spawn(Entry e, Unit unit, string path, bool follow, System.Action<VfxPlayer.Effect, Unit> setControlPoints, float ahead = 0f)
        {
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var at = e.Transform.position + facing.normalized * (ahead * WorldScale.MetersPerUnit);
            if (ahead != 0f)
                at.y += WorldScale.GroundY(at.x, at.z) - WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z);
            var effect = VfxPlayer.Play(path, at, Quaternion.LookRotation(facing));
            if (effect == null) return;
            effect.BindClock(unit.Id, unit.Dash?.Clock.Scale ?? 1f);
            BindParticleModel(effect, e);
            setControlPoints?.Invoke(effect, unit);
            if (follow) follows.Add((effect, e.Transform, e, unit.Id));
        }

        static float Fade(Entry e) => e.Fades != null && e.Clip != null ? e.Fades.FadeOut(e.Clip) : CrossFade;

        static AbilityVisual Visual(Unit unit, int index) =>
            index >= 0 && index < unit.Abilities.Count ? AbilityVisual.For(unit.Abilities[index], unit) : null;

        const float SameClipDedupWindow = 0.045f;

        internal static void PlaySound(Entry entry, string name, float volumeScale = 1f)
        {
            if (name == null || entry == null || entry.Audio == null || !entry.Audio.isActiveAndEnabled) return;
            if (PhantomSounds.ShouldSuppressRealSound()) return;
            var clip = LoadClip(name, defaultIkkiFolder: true);
            if (clip == null) return;
            float now = Time.unscaledTime;
            var clips = entry.RecentClips;
            var times = entry.RecentClipTimes;
            for (int i = 0; i < clips.Length; i++)
            {
                if (ReferenceEquals(clips[i], clip) && now >= times[i] && now - times[i] < SameClipDedupWindow)
                    return;
            }
            int slot = entry.RecentClipCursor;
            clips[slot] = clip;
            times[slot] = now;
            entry.RecentClipCursor = (slot + 1) % clips.Length;
            entry.Audio.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        internal static void PlayOneShotOn(AudioSource source, string clipPath)
        {
            if (source == null || string.IsNullOrEmpty(clipPath)) return;
            if (PhantomSounds.ShouldSuppressRealSound()) return;
            var clip = LoadClip(clipPath);
            if (clip != null) source.PlayOneShot(clip, GameSettings.Current.SfxVolume);
        }

        internal VfxPlayer.Effect SpawnTimed(string path, Unit owner, int targetId, Transform attachment, float seconds, Vector3 position, Quaternion rotation, bool boneAttachment = false, bool destroyImmediate = false, bool positionOnly = false, bool followDashClock = false, float clockMultiplier = 1f)
        {
            var effect = VfxPlayer.Play(path, attachment != null ? attachment.position : position,
                !positionOnly && attachment != null ? attachment.rotation : rotation, boneAttachment: !positionOnly && attachment != null && boneAttachment);
            if (effect == null) return null;
            if ((uint)targetId < (uint)entries.Count) BindParticleModel(effect, entries[targetId]);
            int ownerId = owner?.Id ?? -1;
            float baseMult = clockMultiplier > 0f ? clockMultiplier : 1f;
            effect.BindClock(ownerId, baseMult * (followDashClock ? (owner?.Dash?.Clock.Scale ?? 1f) : 1f));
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
                BaseClockMultiplier = baseMult,
                FollowDashClock = followDashClock,
                DestroyImmediate = destroyImmediate,
            });
            return effect;
        }

        internal static void BindParticleModel(VfxPlayer.Effect effect, Entry entry)
        {
            if (effect == null || !effect.IsAlive || effect.System?.Definition?.UsesControlPointModel != true || entry.ModelPrefab == null) return;
            if (entry.ParticleModel == null) entry.ParticleModel = new SceneModelObject(VfxLibrary.ModelOf(entry.ModelPrefab), entry.Transform.gameObject);
            entry.ParticleModel.UnitTimeScale = entry.CurrentTimeScale;
            effect.System.SetControlPointModel(0, entry.ParticleModel.Model, entry.ParticleModel);
        }

        static void RestoreAnimationChannelScale(Entry e)
        {
            if (e.LastAppliedAnimMult == 1f) return;
            if (e.Animation != null && !string.IsNullOrEmpty(e.ScaledAnimClip) && e.Animation[e.ScaledAnimClip] is AnimationState st
                && st.speed == e.LastAppliedAnimSpeed)
                st.speed = e.UnscaledAnimSpeed;
            e.LastAppliedAnimMult = 1f;
        }

        static void ApplyAnimationChannelScale(Entry e, Unit unit, bool allowChannelScale)
        {
            float mult = allowChannelScale ? unit.GetChannelMultiplier(TimeChannel.Animation) : 1f;
            if (mult == 1f || e.Animation == null || string.IsNullOrEmpty(e.Clip) || !(e.Animation[e.Clip] is AnimationState st))
            {
                e.ScaledAnimClip = null;
                e.LastAppliedAnimMult = 1f;
                return;
            }
            e.ScaledAnimClip = e.Clip;
            e.UnscaledAnimSpeed = st.speed;
            st.speed = e.UnscaledAnimSpeed * mult;
            e.LastAppliedAnimSpeed = st.speed;
            e.LastAppliedAnimMult = mult;
        }

        internal static bool TryConsumePredictedCastStart(IReadOnlyList<SimEvent> events, int index, int unitId, ref int seenCastSeq)
        {
            var ev = events[index];
            if (ev.SecondaryId <= seenCastSeq) return false;
            seenCastSeq = ev.SecondaryId;
            return !IsCancelledInEvents(events, index, unitId);
        }

        static bool IsCancelledInEvents(IReadOnlyList<SimEvent> events, int startIndex, int unitId)
        {
            for (int j = startIndex + 1; j < events.Count; j++)
            {
                var next = events[j];
                if (next.UnitId != unitId) continue;
                if (next.Kind == SimEventKind.CastCancel) return true;
                if (next.Kind == SimEventKind.CastStart || next.Kind == SimEventKind.CastExecute) return false;
            }
            return false;
        }
    }
}
