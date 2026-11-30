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

        static Vector3 HitPos(Entry e, float fallbackHeight = 0.9f) =>
            e.HitLocation != null ? e.HitLocation.position : e.Transform.position + Vector3.up * fallbackHeight;

        static bool SyncLoopEffect(
            ref VfxPlayer.Effect fx, bool active, string path, int clockUnitId,
            Vector3 pos, Quaternion rot, bool destroyOnEnd = false,
            System.Action<VfxPlayer.Effect> onSpawn = null)
        {
            bool spawned = false;
            if (active)
            {
                if (fx == null || !fx.IsAlive)
                {
                    fx = VfxPlayer.Play(path, pos, rot);
                    if (fx != null)
                    {
                        fx.BindClock(clockUnitId);
                        onSpawn?.Invoke(fx);
                        spawned = true;
                    }
                }
                fx?.SetControlPoint(0, pos, rot);
            }
            else if (fx != null)
            {
                if (destroyOnEnd) fx.Destroy();
                else if (fx.IsAlive) fx.Stop();
                fx = null;
            }
            return spawned;
        }

        static AudioClip LoadClip(string name, bool defaultIkkiFolder = false)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!soundClips.TryGetValue(name, out var clip))
            {
                string path = defaultIkkiFolder && !name.Contains("/") ? "Audio/Ikki/" + name : "Audio/" + name;
                clip = Resources.Load<AudioClip>(path);
                soundClips[name] = clip;
                if (clip == null && defaultIkkiFolder) Debug.LogWarning($"Missing ability audio: {name}");
            }
            return clip;
        }

        static AudioSource ConfigureAudioSource(AudioSource source, bool spatial, float minDist = 12f, float maxDist = 95f)
        {
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = minDist;
                source.maxDistance = maxDist;
            }
            return source;
        }

        static AudioSource AddAudioSource(GameObject host, bool spatial, float minDist = 12f, float maxDist = 95f) =>
            ConfigureAudioSource(host.AddComponent<AudioSource>(), spatial, minDist, maxDist);

        internal bool TryGetPickCapsule(int unitId, Unit unit, out Vector3 bottom, out Vector3 top, out float radius)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            if (e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.UntargetableForHud)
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

        static void EnsureLoadoutViewForUnit(Entry e, Unit unit)
        {
            if (unit == null || e.LoadoutView != null) return;
            if (unit.Loadout == Loadouts.Ikki || IkkiT.Of(unit) != null) e.LoadoutView = new IkkiLoadoutView();
            else if (unit.Loadout == Loadouts.Zenitsu || ZenitsuD.Of(unit) != null) e.LoadoutView = new ZenitsuLoadoutView();
            else if (unit.Loadout == Loadouts.Vespa || VespaD.Of(unit) != null) e.LoadoutView = new VespaLoadoutView();
            else if (unit.Kind == UnitKind.Master || unit.Loadout == Loadouts.HeraclesSummon) e.LoadoutView = new MasterLoadoutView();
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

            EnsureLoadoutViewForUnit(e, unit);
            e.LoadoutView?.MarkSeen(drawnWorld, unit, e, resetActive);
        }

        /// <summary>
        /// A new cast start plays the ability's clip from its first frame; a new completion spawns its
        /// effect at the drawn unit. Re-simulated predictions repeat the same sequence numbers, so each shows once.
        /// </summary>
        // shortcut: a cast the server later rejects (mispredicted) still shows its clip and effect.
        void ShowCastEvents(Entry e, Simulation drawnWorld, Unit unit, bool usePredicted, bool ownShake, bool hidden)
        {
            var events = drawnWorld.Events;
            var boostLook = AbilityVisual.BoostOf(unit);
            if (!usePredicted)
            {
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
                if (unit.CastSeq < e.SeenCastSeq) e.SeenCastSeq = unit.CastSeq;
                if (unit.ExecuteSeq < e.SeenExecuteSeq) e.SeenExecuteSeq = unit.ExecuteSeq;
                if (unit.DashEndSeq < e.SeenDashEndSeq) e.SeenDashEndSeq = unit.DashEndSeq;
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id) continue;
                    switch (ev.Kind)
                    {
                        case SimEventKind.CastStart:
                            if (TryConsumePredictedCastStart(events, i, unit.Id, ref e.SeenCastSeq))
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            break;
                        case SimEventKind.CastExecute:
                            if (ev.SecondaryId > e.SeenExecuteSeq)
                            {
                                e.SeenExecuteSeq = ev.SecondaryId;
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.DashEnd:
                            if (ev.SecondaryId > e.SeenDashEndSeq)
                            {
                                e.SeenDashEndSeq = ev.SecondaryId;
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.Parry:
                            if (ev.Tick < e.SeenParry) e.SeenParry = ev.Tick;
                            if (ev.Tick > e.SeenParry)
                            {
                                bool shifted = e.SeenParry >= 0 && ev.Tick - e.SeenParry < ParryRepeatSeconds / Simulation.TickDt;
                                e.SeenParry = ev.Tick;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.Blink:
                            if (ev.Tick < e.SeenBlink) e.SeenBlink = ev.Tick;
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
                            if (ev.Tick < e.SeenDefenseTick) e.SeenDefenseTick = ev.Tick;
                            if (ev.Tick > e.SeenDefenseTick || ev.Kind != e.SeenDefenseKind)
                            {
                                bool shifted = ev.Kind == e.SeenDefenseKind && e.SeenDefenseTick >= 0 && ev.Tick - e.SeenDefenseTick < 6;
                                e.SeenDefenseTick = ev.Tick;
                                e.SeenDefenseKind = ev.Kind;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.ItemUse:
                            if (ev.Tick < e.SeenItemUseTick) { e.SeenItemUseTick = ev.Tick; e.SeenItemUseId = -1; }
                            if (ev.Tick > e.SeenItemUseTick || ev.AbilityIndex != e.SeenItemUseId)
                            {
                                bool shifted = ev.AbilityIndex == e.SeenItemUseId && e.SeenItemUseTick >= 0 && ev.Tick - e.SeenItemUseTick < 6;
                                e.SeenItemUseTick = ev.Tick;
                                e.SeenItemUseId = ev.AbilityIndex;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.RelicAcquired:
                            if (ev.Tick < e.SeenRelicTick) e.SeenRelicTick = ev.Tick;
                            if (ev.Tick > e.SeenRelicTick)
                            {
                                e.SeenRelicTick = ev.Tick;
                                DispatchSimEvent(e, unit, ev, own: ownShake, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.ItemEffect:
                            if (ev.Tick < e.SeenItemEffectTick) { e.SeenItemEffectTick = ev.Tick; e.SeenItemEffectId = -1; }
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
                    {
                        var breath = e.LoadoutView is ZenitsuLoadoutView zk ? zk.Breath : null;
                        SpawnTimed(ZenitsuBreath, unit, unit.Id, breath, 1.6f, e.Transform.position, e.Transform.rotation, boneAttachment: breath != null);
                    }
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
                    if (visual?.DashClip != null && unit.Dash != null)
                        StartDashClip(e, unit, visual);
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
                    if (!hidden) AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.78f), CombatCalloutKind.Pierce);
                    break;
                case SimEventKind.Blink:
                {
                    ResetIkkiBlinkTrailState(e);
                    bool fromVisible = IsPointVisible(ev.Position);
                    if (!hidden) PlaySound(e, boostLook?.BlinkSound);
                    else if (fromVisible) PlayPositionalSound(boostLook?.BlinkSound, WorldScale.ToWorld(ev.Position), unit.TimeScale, unit.Id);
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
                    break;
                }
                case SimEventKind.ItemUse:
                    if (!hidden)
                    {
                        var itemId = (ItemId)ev.AbilityIndex;
                        if (itemId == ItemId.ZelretchSword)
                        {
                            var followAt = e.HitLocation != null ? e.HitLocation : e.Transform;
                            var at = HitPos(e, 1f);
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
                    bool hasWorldPos = ev.Position != default;
                    var worldPos = hasWorldPos ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                    bool posVisible = hasWorldPos ? IsPointVisible(ev.Position) : !hidden;
                    switch (itemId)
                    {
                        case ItemId.PigBrick:
                            if (!hidden) PlaySound(e, "Items/pig_hit");
                            break;
                        case ItemId.FatePig:
                            if (posVisible)
                            {
                                var fx = SpawnTimed("particles/valve/techies/techies_land_mine_explode.vpcf", unit, -1, null, 3f, worldPos, Quaternion.identity);
                                fx?.SetControlPoint(0, worldPos, Quaternion.identity);
                                fx?.SetControlPoint(1, worldPos, Quaternion.identity);
                                PlayPositionalSound("Items/fate_pig_explosion", worldPos, unit.TimeScale, unit.Id);
                            }
                            break;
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

        readonly Dictionary<int, ProjectileView> ownProjectiles = new Dictionary<int, ProjectileView>();
        readonly Dictionary<int, ProjectileView> remoteProjectiles = new Dictionary<int, ProjectileView>();

        void SwitchControlledHero(ClientPrediction client)
        {
            boundUnitId = client.OwnUnitId;
            ReassignProjectiles(client.World, boundUnitId);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                e.WasPairedWithOwn = false;
                e.PredictedUntilTick = -1;
                if (e.LoadoutView is ZenitsuLoadoutView zk && zk.RouteEffects.Count > 0)
                {
                    foreach (var beam in zk.RouteEffects) beam.Destroy();
                    zk.RouteEffects.Clear();
                    zk.ShownRouteCount = 0;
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

        void DrawProjectiles(Simulation world, float t, Dictionary<int, ProjectileView> projectileViews, int ownUnitId, bool own)
        {
            var visionWorld = boundClient?.World;
            int ownTeam = ownUnitId >= 0 && visionWorld != null ? (visionWorld.GetUnit(ownUnitId)?.Team ?? -1) : -1;
            foreach (var v in projectileViews.Values) v.Seen = false;
            var projectiles = world.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                var source = world.GetUnit(p.SourceId);
                if (IsLocalOwned(world, source, ownUnitId) != own) continue;
                var visual = source != null ? Visual(source, p.AbilityIndex) : null;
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
                view.Effect.ClockMultiplier = p.Clock.Scale;
                view.Effect.TimeScale = scale;
                var simPos = p.Position + p.Direction * System.Math.Min(p.CurrentSpeed * tick * t, p.Distance - p.Traveled);
                view.Effect.Hidden = ownTeam >= 0 && p.Team != ownTeam && visionWorld != null && !visionWorld.HasTeamSight(simPos, ownTeam);
                EvaluateProjectileSlopeLookAhead(
                    simPos, p.Direction, p.CurrentSpeed,
                    static (sx, sy) => WorldScale.GroundY(sx * WorldScale.MetersPerUnit, sy * WorldScale.MetersPerUnit) / WorldScale.MetersPerUnit,
                    out float groundH, out var targetSim, out float targetGroundH, out float slopeScale);
                float groundY = groundH * WorldScale.MetersPerUnit;
                float targetGroundY = targetGroundH * WorldScale.MetersPerUnit;
                var pos = WorldScale.ToWorldFlat(simPos) + Vector3.up * (groundY + heightOffset);
                var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                view.LastPos = pos;
                view.LastRot = rot;
                var cp1 = WorldScale.ToWorldFlat(targetSim) + Vector3.up * (targetGroundY + heightOffset);
                view.Effect.SetControlPoint(3, pos, rot);
                view.Effect.SetControlPoint(1, cp1, Quaternion.identity);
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

        static void FreezeDashClip(Entry e, Unit unit)
        {
            if (!(unit.Dash is DashState d) || e.Animation == null) return;
            var visual = Visual(unit, d.AbilityIndex);
            if (visual?.DashClip == null || e.Clip != visual.DashClip) return;
            e.Animation[visual.DashClip].speed = visual.DashFreezeAt >= 0f && d.Elapsed >= visual.DashFreezeAt
                ? 0f : visual.DashRate * unit.TimeScale * d.Clock.Scale;
        }

        static bool PlayOut(Entry e, Unit unit)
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

        static bool PlayFromStart(Entry e, string clip, float speed, float unitTimeScale = 1f)
        {
            var state = e.Animation != null ? e.Animation[clip] : null;
            if (state == null) return false;
            if (e.LoadoutView is IkkiLoadoutView ik) ik.IkkiSwordRibbon?.BreakStrip();
            e.PlayOutRate = -1f;
            state.speed = speed;
            state.time = 0f;
            if (e.Bodygroups != null) e.Bodygroups.ApplyAt(state.clip, 0f);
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
            BindParticleModel(effect, e);
            setControlPoints?.Invoke(effect, unit);
            if (follow) follows.Add((effect, e.Transform, e, unit.Id));
        }

        static float Fade(Entry e) => e.Fades != null && e.Clip != null ? e.Fades.FadeOut(e.Clip) : CrossFade;

        static AbilityVisual Visual(Unit unit, int index) =>
            index >= 0 && index < unit.Abilities.Count ? AbilityVisual.For(unit.Abilities[index], CombatBoostModifier.Of(unit) != null) : null;

        static void PlaySound(Entry entry, string name)
        {
            if (name == null || entry == null || entry.Audio == null || !entry.Audio.isActiveAndEnabled) return;
            var clip = LoadClip(name, defaultIkkiFolder: true);
            if (clip != null) entry.Audio.PlayOneShot(clip, GameSettings.Current.SfxVolume);
        }

        static void PlayOneShotOn(AudioSource source, string clipPath)
        {
            if (source == null || string.IsNullOrEmpty(clipPath)) return;
            var clip = LoadClip(clipPath);
            if (clip != null) source.PlayOneShot(clip, GameSettings.Current.SfxVolume);
        }

        static string ResolveClip(Animation anim, string clip)
        {
            if (anim == null || string.IsNullOrEmpty(clip)) return null;
            if (anim[clip] != null) return clip;
            string mapped = clip switch
            {
                "stand" => anim["lancer2_idle_true"] != null ? "lancer2_idle_true" : "lancer2_idle",
                "walk" => "lancer2_walk",
                "death" => "lancer2_death",
                "attack_1" => "lancer2_attack_poke",
                "attack_2" => "lancer2_attack_thrash",
                "spell_one" => "lancer2_rush_attack",
                _ => null,
            };
            if (mapped != null && anim[mapped] != null) return mapped;
            if (clip == "walk" && anim["lancer2_walk1"] != null) return "lancer2_walk1";
            if (anim["stand"] != null) return "stand";
            if (anim["lancer2_idle"] != null) return "lancer2_idle";
            return null;
        }

        static void Play(Entry e, string clip, float speed = 1f, float unitTimeScale = 1f)
        {
            if (e.Animation == null) return;
            string resolved = ResolveClip(e.Animation, clip);
            if (resolved == null) return;
            clip = resolved;
            if (e.Clip != clip)
            {
                float fade = ViewClock.ScaledCrossFade(Fade(e), unitTimeScale);
                e.Clip = clip;
                if (e.Bodygroups != null) e.Bodygroups.ApplyAt(e.Animation[clip].clip, 0f);
                e.Animation.CrossFade(clip, fade);
            }
            e.Animation[clip].speed = speed;
        }

        VfxPlayer.Effect SpawnTimed(string path, Unit owner, int targetId, Transform attachment, float seconds, Vector3 position, Quaternion rotation, bool boneAttachment = false, bool destroyImmediate = false, bool positionOnly = false, bool followDashClock = false)
        {
            var effect = VfxPlayer.Play(path, attachment != null ? attachment.position : position,
                !positionOnly && attachment != null ? attachment.rotation : rotation, boneAttachment: !positionOnly && attachment != null && boneAttachment);
            if (effect == null) return null;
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

        static void BindParticleModel(VfxPlayer.Effect effect, Entry entry)
        {
            if (effect == null || !effect.IsAlive || effect.System == null || entry.ModelPrefab == null) return;
            if (entry.ParticleModel == null) entry.ParticleModel = new SceneModelObject(VfxLibrary.ModelOf(entry.ModelPrefab), entry.Transform.gameObject);
            entry.ParticleModel.UnitTimeScale = entry.CurrentTimeScale;
            effect.System.SetControlPointModel(0, entry.ParticleModel.Model, entry.ParticleModel);
        }
    }
}
