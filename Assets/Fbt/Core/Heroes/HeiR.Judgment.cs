using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiR
    {
        const int MaxTrackedEnemies = 16;

        struct PulledPropCandidate
        {
            public int PropId;
            public float DistSq;
        }

        readonly List<int> targetedEnemyIds = new List<int>(8);
        readonly List<int> scratchTrackedIds = new List<int>(8);
        readonly List<PulledPropCandidate> scratchPulledProps = new List<PulledPropCandidate>(32);

        public IReadOnlyList<int> TargetedEnemyIds => targetedEnemyIds;

        public bool HasTargetedEnemyBefore(int unitId)
        {
            if (unitId < 0) return false;
            for (int i = 0; i < targetedEnemyIds.Count; i++)
                if (targetedEnemyIds[i] == unitId)
                    return true;
            return false;
        }

        void RecordTargetedEnemy(int unitId)
        {
            if (unitId < 0 || HasTargetedEnemyBefore(unitId)) return;
            if (targetedEnemyIds.Count >= MaxTrackedEnemies)
                targetedEnemyIds.RemoveAt(0);
            targetedEnemyIds.Add(unitId);
        }

        public static bool HasNearbyAlliedHero(Simulation sim, Unit target, float radius)
        {
            if (sim == null || target == null || radius <= 0f) return false;
            float r2 = radius * radius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u == target || !u.IsAlive || u.IsHiddenFromMap) continue;
                if (!sim.AreAllies(target, u) || u.Kind != UnitKind.Hero) continue;
                if (Vector2.DistanceSquared(target.Position, u.Position) <= r2)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Evaluates the 5 Red 1 (<see cref="HeiTalents.ContractorJudgment"/>) lightning conditions for
        /// <paramref name="caster"/> against <paramref name="target"/> and returns the stack count (0..5) and bitmask.
        /// </summary>
        public int EvaluateLightningConditions(Simulation sim, Unit caster, Unit target, out byte conditionMask)
        {
            conditionMask = 0;
            if (sim == null || caster == null || target == null || target == caster || !target.IsAlive || !sim.AreHostile(caster, target))
                return 0;

            int count = 0;

            // 1 - target has less than half HP.
            if (target.MaxHealth > 0f && target.Health < target.MaxHealth * 0.5f)
            {
                conditionMask |= CondLowHp;
                count++;
            }

            // 2 - no allied hero nearby target.
            if (!HasNearbyAlliedHero(sim, target, HeiTalents.RedRIsolationRadius))
            {
                conditionMask |= CondIsolated;
                count++;
            }

            // 3 - target cannot currently see Hei (never count Hei's own R-vanish/shadow banish IsHiddenFromMap as stealth).
            if (!caster.IsHiddenFromMap && !sim.IsVisibleTo(caster, target))
            {
                conditionMask |= CondUnseen;
                count++;
            }

            // 4 - night (natural night round or forced night blackout).
            if (sim.IsNight)
            {
                conditionMask |= CondNight;
                count++;
            }

            // 5 - targeted R has already been cast at least once on this enemy.
            if (HasTargetedEnemyBefore(target.Id))
            {
                conditionMask |= CondPreviouslyTargeted;
                count++;
            }

            return count;
        }

        public bool TryGetTargetConditionBar(Simulation sim, Unit owner, Unit target, out TargetConditionBarState state)
        {
            if (sim == null || owner == null || !owner.IsAlive
                || !HeiTalents.HasContractorJudgment(owner)
                || target == null || !target.IsAlive || !sim.AreHostile(owner, target)
                || target.Kind != UnitKind.Hero)
            {
                state = default;
                return false;
            }

            // While actively casting, infiltrating, or storming this target, display the locked stacks of the active R
            // instead of jumping from stealth break, R-vanish IsHiddenFromMap, or mid-R Condition 5 recording.
            if (owner.Casting == this && CastIsTargeted && owner.CastTarget.Unit != null && owner.CastTarget.Unit.Id == target.Id)
            {
                int locked = Math.Clamp(CastLightningStacks, 0, 5);
                state = new TargetConditionBarState(5, locked, CastLightningMask, empoweredTier: locked >= 4, maxTier: locked >= 5);
                return true;
            }
            if (ShadowActive && ShadowHostId == target.Id)
            {
                int locked = Math.Clamp(ShadowLightningStacks, 0, 5);
                state = new TargetConditionBarState(5, locked, 0, empoweredTier: locked >= 4, maxTier: locked >= 5);
                return true;
            }
            if (Vanished && LockedTargetId == target.Id)
            {
                int locked = Math.Clamp(StormLightningStacks, 0, 5);
                state = new TargetConditionBarState(5, locked, 0, empoweredTier: locked >= 4, maxTier: locked >= 5);
                return true;
            }

            int count = EvaluateLightningConditions(sim, owner, target, out byte mask);
            state = new TargetConditionBarState(5, count, mask, empoweredTier: count >= 4, maxTier: count >= 5);
            return true;
        }

        public bool CanCastRFromW(Unit caster) =>
            HeiTalents.HasContractorJudgment(caster)
            && HeiW.Of(caster) is HeiW w
            && w.IsAirborne
            && w.State != HeiGrappleState.StunFall
            && !w.IsAirComboActive
            && !w.TowSpinActive
            && !w.DaggerDiveActive
            && !w.AirTDropActive;

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (ShadowActive)
            {
                if (sim == null || caster == null || sim.Rounds.InBuyPhase || !caster.IsAlive
                    || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced || caster.HasModifierActionBlocker)
                {
                    handled = false;
                    return true;
                }
                TriggerShadowStormRelease(sim, caster);
                handled = true;
                return true;
            }

            if (sim == null || caster == null || Vanished || !CanCastRFromW(caster))
                return false;

            var w = HeiW.Of(caster);
            if (!IsReady || !CanCast(sim, caster) || !caster.IsAlive
                || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced
                || caster.HasModifierActionBlocker || caster.Casting != null || caster.LockRemaining > 0f
                || HeiQ.HasNonGrappleActionBlocker(caster, w))
            {
                handled = false;
                return true;
            }

            // Airborne W -> R is strictly targeted onto an enemy unit (never non-targeted AoE in mid-air).
            if (target.Unit == null || target.Unit == caster || !IsValidStormLockTarget(sim, caster, target.Unit))
            {
                handled = false;
                return true;
            }
            float range = UnitCastRangeFor(sim, caster, target.Unit);
            if (range > 0f && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) > range * range)
            {
                handled = false;
                return true;
            }

            // Preserve mid-air height across the 0.8 s windup when truly airborne, or settle cleanly on ground
            // when cancelling a low-anchor ground pull, then hand off to standard IssueCastInternal
            // (so PrepareCast evaluates Condition 3 before breaking stealth, etc.).
            float airH = MathF.Max(0f, sim.UnitHeight(caster));
            if (airH > 12f)
            {
                pendingFromW = true;
                pendingAirHeight = airH;
                w.CancelActiveWithoutSettle(sim, caster);
            }
            else
            {
                pendingFromW = false;
                pendingAirHeight = 0f;
                w.CancelActive(sim, caster);
            }
            return false;
        }

        void ElectrifyAndPullConductiveProps(Simulation sim, Unit caster, Vector2 origin)
        {
            if (sim == null || caster == null || !caster.IsAlive)
                return;

            float pullR2 = HeiTalents.RedR5PullRadius * HeiTalents.RedR5PullRadius;
            float shockDmg = caster.Agility * HeiTalents.RedR5PropShockAgiMult;

            // Step 1: electrify all conductive map props within RedR5ElectrifyRadius (750 u).
            HeiDaggerNetwork.ElectrifyConductivePropsInRadius(
                sim, caster, origin,
                HeiTalents.RedR5ElectrifyRadius,
                HeiTalents.RedR5PropElectrifyDuration,
                HeiTalents.RedR5PropShockRange,
                shockDmg,
                HeiTalents.RedR5PropShockStun);

            // Step 2: pull all electrified conductive map props within RedR5PullRadius (1500 u) toward the target.
            var dyn = sim.DynamicProps;
            var nav = sim.Nav;
            scratchPulledProps.Clear();
            bool globalElectrified = sim.AreConductivePropsElectrified;

            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State != DynamicPropState.Resting && dp.State != DynamicPropState.Airborne) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float dSq = Vector2.DistanceSquared(origin, dp.Position);
                if (dSq <= pullR2 && (globalElectrified || sim.IsPropElectrified(dp.Id)))
                    scratchPulledProps.Add(new PulledPropCandidate { PropId = dp.Id, DistSq = dSq });
            }

            if (nav != null && nav.PropCount > 0)
            {
                bool allowClutter = sim.HasInteractivePropBatter();
                var staticProps = nav.Props;
                foreach (int i in nav.QueryPropsInRadius(origin, HeiTalents.RedR5PullRadius))
                {
                    var def = staticProps[i];
                    if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                    float dSq = Vector2.DistanceSquared(origin, def.Position);
                    if (dSq > pullR2 || !(globalElectrified || sim.IsPropElectrified(def.Id))) continue;
                    if (MapPropDef.IsProceduralClutterKind(def.Kind) && !allowClutter) continue;
                    if (sim.FindDynamicProp(def.Id) != null) continue;
                    scratchPulledProps.Add(new PulledPropCandidate { PropId = def.Id, DistSq = dSq });
                }
            }

            if (scratchPulledProps.Count == 0)
                return;

            // Deterministic nearest-first order (tie-break by PropId).
            scratchPulledProps.Sort((a, b) =>
            {
                int cmp = a.DistSq.CompareTo(b.DistSq);
                return cmp != 0 ? cmp : a.PropId.CompareTo(b.PropId);
            });

            int limit = Math.Min(scratchPulledProps.Count, HeiTalents.RedR5PropMaxLaunchCount);
            int level = Simulation.BoostCombatLevel(caster, CombatLevel);
            int launched = 0;

            for (int i = 0; i < limit; i++)
            {
                int propId = scratchPulledProps[i].PropId;
                var dp = sim.TakeMapPropForLaunch(propId, out _);
                if (dp == null) continue;

                var propPos = dp.Position;
                var dir = Simulation.SafeDirection(propPos, origin, Simulation.SafeForward(caster), out double rawDist);
                float dist = (float)rawDist;
                float speed = Math.Clamp(
                    HeiTalents.RedR5PropSpeedMin + dist * 0.45f,
                    HeiTalents.RedR5PropSpeedMin,
                    HeiTalents.RedR5PropSpeedMax);
                float travelDist = MathF.Max(dist, 24f);
                float maxDur = MathF.Max(travelDist / speed + 0.25f, 0.35f);
                bool heavy = IsHeavyConductiveProp(dp.Kind);

                sim.ElectrifyMapProp(
                    propId, caster,
                    HeiTalents.RedR5PropElectrifyDuration,
                    HeiTalents.RedR5PropShockRange,
                    shockDmg,
                    HeiTalents.RedR5PropShockStun,
                    shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                    shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);

                var pp = ProjectileParams.Linear(
                    radius: heavy ? 72f : 54f,
                    level: level,
                    destroyOnHit: true,
                    dieWithSource: false);
                pp.CollisionRadius = heavy ? 56f : 42f;
                pp.CollideWithAttacks = true;
                pp.StopOnTerrain = false;

                var proj = sim.LaunchProjectile(caster, this, dir, speed, travelDist, maxDur, pp, origin: propPos);
                if (proj != null)
                {
                    proj.MapPropId = propId;
                    proj.Variant = 0;
                    launched++;
                }
                else
                {
                    sim.LandMapProp(propId, propPos, dp.YawRad);
                }
            }

            scratchPulledProps.Clear();
            if (launched > 0)
                EmitCue(sim, caster, origin, CuePropsLaunch);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || target == null || projectile.MapPropId < 0)
                return 0f;
            var kind = sim.GetMapPropKind(projectile.MapPropId);
            return sim.EstimateHitDamage(source, target, RawPulledPropDamage(source, kind) * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (sim == null || source == null || target == null || projectile.MapPropId < 0)
                return;
            if (!target.IsAlive || !target.IsTargetable) return;

            var kind = sim.GetMapPropKind(projectile.MapPropId);
            float rawDmg = RawPulledPropDamage(source, kind) * projectile.DamageScale;
            float dealt = ApplyAbilityMagicalDamage(sim, source, target, rawDmg);
            if (rawDmg > 0f && sim.WasHitCountered(source, target, dealt))
                return;

            float stun = IsHeavyConductiveProp(kind) ? HeiTalents.RedR5PropHeavyStun : HeiTalents.RedR5PropLightStun;
            if (sim.IsAuthority && target.IsAlive && target.IsTargetable && stun > 0f)
                sim.ApplyModifier<StunModifier>(target, source, stun, isDirect: true);

            EmitCue(sim, source, target.Position, CuePropImpact);
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (sim == null || projectile.MapPropId < 0 || !sim.IsMapPropIntact(projectile.MapPropId)) return;
            float yaw = projectile.Direction.LengthSquared() > 1e-4f
                ? MathF.Atan2(projectile.Direction.Y, projectile.Direction.X)
                : 0f;
            sim.LandMapProp(projectile.MapPropId, projectile.Position, yaw);
            if (source != null)
            {
                sim.ElectrifyMapProp(
                    projectile.MapPropId, source,
                    HeiTalents.RedR5PropElectrifyDuration,
                    HeiTalents.RedR5PropShockRange,
                    source.Agility * HeiTalents.RedR5PropShockAgiMult,
                    HeiTalents.RedR5PropShockStun,
                    shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                    shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
            }
        }

        void WriteTrackedEnemies(BinaryWriter w)
        {
            int count = Math.Min(targetedEnemyIds.Count, MaxTrackedEnemies);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
                w.Write(targetedEnemyIds[i]);
        }

        void ReadTrackedEnemies(BinaryReader r)
        {
            int count = r.ReadByte();
            if (count > MaxTrackedEnemies)
                throw new InvalidDataException("Bad HeiR tracked enemy count.");
            scratchTrackedIds.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                if (id < 0)
                {
                    scratchTrackedIds.Clear();
                    throw new InvalidDataException("Bad HeiR tracked enemy id.");
                }
                scratchTrackedIds.Add(id);
            }
            targetedEnemyIds.Clear();
            for (int i = 0; i < scratchTrackedIds.Count; i++)
                targetedEnemyIds.Add(scratchTrackedIds[i]);
            scratchTrackedIds.Clear();
        }
    }
}
