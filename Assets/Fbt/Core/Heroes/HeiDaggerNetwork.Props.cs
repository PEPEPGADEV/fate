using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiDaggerNetwork
    {
        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            if (sim == null || source == null || !source.IsAlive || projectile == null
                || projectile.PendingEnd != null || projectile.Parried || sim.Rounds.InBuyPhase)
                return;
            ElectrifyConductivePropsOnSegment(sim, source, fromPos, toPos, MathF.Max(52f, projectile.Params.Radius));
        }

        void ElectrifyConductivePropsOnSegment(Simulation sim, Unit caster, Vector2 from, Vector2 to, float extraRadius)
        {
            if (sim == null || caster == null || sim.Rounds.InBuyPhase || !Simulation.IsFinite(from) || !Simulation.IsFinite(to))
                return;

            float shockDamage = caster.Agility * HeiTalents.DaggerPropElectrifyAgiMult;
            int abilityIdx = -1;

            var dynProps = sim.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float reach = dp.Radius + extraRadius;
                var closest = ClosestPointOnSegment(dp.Position, from, to);
                if (Vector2.DistanceSquared(dp.Position, closest) > reach * reach) continue;
                TryElectrifyConductiveProp(sim, caster, dp.Id, dp.Position, shockDamage, ref abilityIdx);
            }

            var nav = sim.Nav;
            if (nav == null || nav.PropCount <= 0) return;
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var pr = props[i];
                if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                float reach = pr.Radius + extraRadius;
                var closest = ClosestPointOnSegment(pr.Position, from, to);
                if (Vector2.DistanceSquared(pr.Position, closest) > reach * reach) continue;
                if (sim.FindDynamicProp(pr.Id) != null || !sim.IsMapPropAvailable(pr.Id)) continue;
                TryElectrifyConductiveProp(sim, caster, pr.Id, pr.Position, shockDamage, ref abilityIdx);
            }
        }

        void ElectrifyConductivePropsNearPoint(Simulation sim, Unit caster, Vector2 point, float extraRadius)
        {
            if (sim == null || caster == null || sim.Rounds.InBuyPhase || !Simulation.IsFinite(point))
                return;

            float shockDamage = caster.Agility * HeiTalents.DaggerPropElectrifyAgiMult;
            int abilityIdx = -1;

            var dynProps = sim.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float reach = dp.Radius + extraRadius;
                if (Vector2.DistanceSquared(point, dp.Position) > reach * reach) continue;
                TryElectrifyConductiveProp(sim, caster, dp.Id, dp.Position, shockDamage, ref abilityIdx);
            }

            var nav = sim.Nav;
            if (nav == null || nav.PropCount <= 0) return;
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var pr = props[i];
                if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                float reach = pr.Radius + extraRadius;
                if (Vector2.DistanceSquared(point, pr.Position) > reach * reach) continue;
                if (sim.FindDynamicProp(pr.Id) != null || !sim.IsMapPropAvailable(pr.Id)) continue;
                TryElectrifyConductiveProp(sim, caster, pr.Id, pr.Position, shockDamage, ref abilityIdx);
            }
        }

        void ElectrifyConductivePropsFromNetwork(Simulation sim, Unit caster)
        {
            int count = daggers.Count;
            if (count == 0) return;

            bool anyGrounded = false;
            for (int i = 0; i < count; i++)
            {
                if (daggers[i].Height < 95f && daggers[i].LaunchDuration <= 1e-4f)
                {
                    anyGrounded = true;
                    break;
                }
            }
            if (!anyGrounded) return;

            float shockDamage = caster.Agility * HeiTalents.DaggerPropElectrifyAgiMult;
            int abilityIdx = -1;

            var dynProps = sim.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                if (IsGroundedNetworkTouchingProp(sim, dp.Position, dp.Radius))
                    TryElectrifyConductiveProp(sim, caster, dp.Id, dp.Position, shockDamage, ref abilityIdx);
            }

            var nav = sim.Nav;
            if (nav == null || nav.PropCount <= 0) return;
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var pr = props[i];
                if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                if (!IsGroundedNetworkTouchingProp(sim, pr.Position, pr.Radius)) continue;
                if (sim.FindDynamicProp(pr.Id) != null || !sim.IsMapPropAvailable(pr.Id)) continue;
                TryElectrifyConductiveProp(sim, caster, pr.Id, pr.Position, shockDamage, ref abilityIdx);
            }
        }

        bool IsGroundedNetworkTouchingProp(Simulation sim, Vector2 propPos, float propRadius)
        {
            int count = daggers.Count;
            float nodeReach = NodeRadius + propRadius;
            float nodeReachSq = nodeReach * nodeReach;
            for (int i = 0; i < count; i++)
            {
                var d = daggers[i];
                if (d.Height >= 95f || d.LaunchDuration > 1e-4f) continue;
                if (Vector2.DistanceSquared(propPos, d.Position) <= nodeReachSq)
                    return true;
            }
            if (count >= 2)
            {
                float wireReach = WireTouchRadius + propRadius;
                float wireReachSq = wireReach * wireReach;
                for (int i = 0; i < count; i++)
                {
                    var a = daggers[i];
                    if (a.Height >= 95f || a.LaunchDuration > 1e-4f) continue;
                    for (int j = i + 1; j < count; j++)
                    {
                        var b = daggers[j];
                        if (b.Height >= 95f || b.LaunchDuration > 1e-4f) continue;
                        if (!CanLinkDaggers(sim, a.Position, b.Position)) continue;
                        var pt = ClosestPointOnSegment(propPos, a.Position, b.Position);
                        if (Vector2.DistanceSquared(propPos, pt) <= wireReachSq)
                            return true;
                    }
                }
            }
            return false;
        }

        void TryElectrifyConductiveProp(Simulation sim, Unit caster, int propId, Vector2 propPos, float shockDamage, ref int abilityIdx)
        {
            if (sim.TryGetElectrifiedProp(propId, out var ep) && ep.CasterId == caster.Id && ep.Remaining > 0.25f)
                return;
            sim.ElectrifyMapProp(
                propId,
                caster,
                HeiTalents.DaggerPropElectrifyDuration,
                HeiTalents.DaggerPropElectrifyShockRange,
                shockDamage,
                HeiTalents.DaggerPropElectrifyStun,
                shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
            if (abilityIdx < 0)
                abilityIdx = caster.abilities.IndexOf(this);
            if (abilityIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIdx, position: propPos, secondaryId: CueDaggerPropElectrify);
        }

        // ── Shared Conductive Prop Radius Electrification ────────────────────

        internal static int ElectrifyConductivePropsInRadius(
            Simulation sim, Unit caster, Vector2 origin, float radius,
            float duration, float shockRange, float shockDmg, float shockStun)
        {
            if (sim == null || caster == null || !caster.IsAlive || !(radius > 0f) || !Simulation.IsFinite(origin))
                return 0;

            float rSq = radius * radius;
            int count = 0;

            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                if (Vector2.DistanceSquared(origin, dp.Position) > rSq) continue;
                sim.ElectrifyMapProp(
                    dp.Id, caster, duration, shockRange, shockDmg, shockStun,
                    shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                    shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
                count++;
            }

            var staticProps = sim.Nav != null ? sim.Nav.Props : ReadOnlySpan<MapPropDef>.Empty;
            for (int i = 0; i < staticProps.Length; i++)
            {
                var def = staticProps[i];
                if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                if (sim.FindDynamicProp(def.Id) != null || !sim.IsMapPropAvailable(def.Id)) continue;
                if (Vector2.DistanceSquared(origin, def.Position) > rSq) continue;
                sim.ElectrifyMapProp(
                    def.Id, caster, duration, shockRange, shockDmg, shockStun,
                    shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                    shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
                count++;
            }

            return count;
        }

        // ── ITeamVisionSpotsAbility (Yellow 2 Fake Death) ────────────────────

        public bool HasTeamVisionSpotAt(Simulation sim, Unit owner, Vector2 point)
        {
            if (sim == null || owner == null || !HeiTalents.HasFakeDeath(owner))
                return false;
            float r = HeiTalents.FakeDeathDaggerVisionRadius;
            float rSq = r * r;

            for (int i = 0; i < daggers.Count; i++)
            {
                if (Vector2.DistanceSquared(daggers[i].Position, point) <= rSq)
                    return true;
            }

            var projs = sim.Projectiles;
            int selfIdx = owner.abilities.IndexOf(this);
            if (selfIdx >= 0)
            {
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId == owner.Id && p.AbilityIndex == selfIdx && p.PendingEnd == null
                        && Vector2.DistanceSquared(p.Position, point) <= rSq)
                        return true;
                }
            }
            return false;
        }

        public void CollectTeamVisionSpots(Simulation sim, Unit owner, System.Collections.Generic.List<AbilityVisionSpot> dest)
        {
            if (sim == null || owner == null || dest == null || !HeiTalents.HasFakeDeath(owner))
                return;
            float r = HeiTalents.FakeDeathDaggerVisionRadius;

            for (int i = 0; i < daggers.Count; i++)
            {
                var d = daggers[i];
                dest.Add(new AbilityVisionSpot(d.Seq & 0x3FFF, d.Position, r, unobstructed: true));
            }

            var projs = sim.Projectiles;
            int selfIdx = owner.abilities.IndexOf(this);
            if (selfIdx >= 0)
            {
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId == owner.Id && p.AbilityIndex == selfIdx && p.PendingEnd == null)
                        dest.Add(new AbilityVisionSpot(0x4000 | (p.Id & 0x3FFF), p.Position, r, unobstructed: true));
                }
            }
        }
    }
}
