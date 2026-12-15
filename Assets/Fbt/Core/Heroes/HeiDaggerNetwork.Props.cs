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
            float segMinX = MathF.Min(from.X, to.X) - extraRadius;
            float segMaxX = MathF.Max(from.X, to.X) + extraRadius;
            float segMinY = MathF.Min(from.Y, to.Y) - extraRadius;
            float segMaxY = MathF.Max(from.Y, to.Y) + extraRadius;

            var dynProps = sim.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float r = dp.Radius;
                if (dp.Position.X + r < segMinX || dp.Position.X - r > segMaxX || dp.Position.Y + r < segMinY || dp.Position.Y - r > segMaxY)
                    continue;
                float reach = r + extraRadius;
                var closest = ClosestPointOnSegment(dp.Position, from, to);
                if (Vector2.DistanceSquared(dp.Position, closest) > reach * reach) continue;
                TryElectrifyConductiveProp(sim, caster, dp.Id, dp.Position, shockDamage, ref abilityIdx);
            }

            var nav = sim.Nav;
            if (nav == null || nav.PropCount <= 0) return;
            bool allowClutter = sim.HasInteractivePropBatter();
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var pr = props[i];
                if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                float r = pr.Radius;
                if (pr.Position.X + r < segMinX || pr.Position.X - r > segMaxX || pr.Position.Y + r < segMinY || pr.Position.Y - r > segMaxY)
                    continue;
                if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                float reach = r + extraRadius;
                var closest = ClosestPointOnSegment(pr.Position, from, to);
                if (Vector2.DistanceSquared(pr.Position, closest) > reach * reach) continue;
                if (sim.FindDynamicProp(pr.Id) != null) continue;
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
            bool allowClutter = sim.HasInteractivePropBatter();
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var pr = props[i];
                if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                float reach = pr.Radius + extraRadius;
                if (Vector2.DistanceSquared(point, pr.Position) > reach * reach) continue;
                if (sim.FindDynamicProp(pr.Id) != null) continue;
                TryElectrifyConductiveProp(sim, caster, pr.Id, pr.Position, shockDamage, ref abilityIdx);
            }
        }

        static ulong ComputeDisplacedPropMaskHash(Simulation sim)
        {
            var mask = sim.appliedDisplacedStaticProps;
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < mask.Length; i++)
                h = (h ^ mask[i]) * 1099511628211UL;
            return h;
        }

        void ElectrifyConductivePropsFromNetwork(Simulation sim, Unit caster)
        {
            int count = daggers.Count;
            if (count == 0) return;

            int groundedCount = 0;
            float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
            ulong daggerHash = 14695981039346656037UL;
            for (int i = 0; i < count; i++)
            {
                var d = daggers[i];
                if (d.Height >= 95f || d.LaunchDuration > 1e-4f) continue;
                groundedCount++;
                if (d.Position.X < minX) minX = d.Position.X;
                if (d.Position.X > maxX) maxX = d.Position.X;
                if (d.Position.Y < minY) minY = d.Position.Y;
                if (d.Position.Y > maxY) maxY = d.Position.Y;
                daggerHash = (daggerHash ^ (uint)d.Seq) * 1099511628211UL;
                daggerHash = (daggerHash ^ (uint)BitConverter.SingleToInt32Bits(d.Position.X)) * 1099511628211UL;
                daggerHash = (daggerHash ^ (uint)BitConverter.SingleToInt32Bits(d.Position.Y)) * 1099511628211UL;
            }
            if (groundedCount == 0) return;
            daggerHash = (daggerHash ^ (uint)groundedCount) * 1099511628211UL;

            float maxTouch = MathF.Max(NodeRadius, WireTouchRadius);
            minX -= maxTouch;
            minY -= maxTouch;
            maxX += maxTouch;
            maxY += maxTouch;

            float shockDamage = caster.Agility * HeiTalents.DaggerPropElectrifyAgiMult;
            int abilityIdx = -1;

            var dynProps = sim.DynamicProps;
            int dynCount = dynProps.Count;
            for (int i = 0; i < dynCount; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float r = dp.Radius;
                if (dp.Position.X + r < minX || dp.Position.X - r > maxX || dp.Position.Y + r < minY || dp.Position.Y - r > maxY)
                    continue;
                if (IsGroundedNetworkTouchingProp(sim, dp.Position, r))
                    TryElectrifyConductiveProp(sim, caster, dp.Id, dp.Position, shockDamage, ref abilityIdx);
            }

            var nav = sim.Nav;
            if (nav == null || nav.PropCount <= 0) return;

            ulong maskHash = ComputeDisplacedPropMaskHash(sim);
            bool periodicRescan = lastStaticPropScanTick == long.MinValue
                || sim.Tick < lastStaticPropScanTick
                || sim.Tick - lastStaticPropScanTick >= 10;
            if (!periodicRescan
                && daggerHash == lastStaticPropDaggerHash
                && dynCount == lastStaticPropDynCount
                && maskHash == lastStaticPropMaskHash)
                return;

            lastStaticPropScanTick = sim.Tick;
            lastStaticPropDaggerHash = daggerHash;
            lastStaticPropDynCount = dynCount;
            lastStaticPropMaskHash = maskHash;

            bool allowClutter = sim.HasInteractivePropBatter();
            var props = nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                var pr = props[i];
                if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                float r = pr.Radius;
                if (pr.Position.X + r < minX || pr.Position.X - r > maxX || pr.Position.Y + r < minY || pr.Position.Y - r > maxY)
                    continue;
                if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                if (!IsGroundedNetworkTouchingProp(sim, pr.Position, r)) continue;
                if (sim.FindDynamicProp(pr.Id) != null) continue;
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
                HeiTalents.DaggerPropElectrifyStun);
            if (abilityIdx < 0)
                abilityIdx = caster.abilities.IndexOf(this);
            if (abilityIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIdx, position: propPos, secondaryId: CueDaggerPropElectrify);
        }
    }
}
