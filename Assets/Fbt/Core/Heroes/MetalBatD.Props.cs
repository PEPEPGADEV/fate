using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class MetalBatD
    {
        public const float PointBlankPropGraceExtra = 52f;
        const int MaxTrackedProjCastGroups = 32;
        const int MaxTrackedUnitCastKnockbacks = 16;

        int propHitLevel = -1;
        internal override int HitLevel(Unit caster) =>
            propHitLevel >= 0 ? propHitLevel : Simulation.BoostCombatLevel(caster, 1);

        struct ProjCastGroup
        {
            public int ProjId;
            public uint GroupId;
        }

        struct UnitCastKnockback
        {
            public int UnitId;
            public uint GroupId;
        }

        uint nextCastKnockbackGroup;
        readonly List<ProjCastGroup> projCastGroups = new List<ProjCastGroup>(8);
        readonly List<UnitCastKnockback> unitCastKnockbacks = new List<UnitCastKnockback>(8);

        internal uint BeginCastKnockbackGroup()
        {
            nextCastKnockbackGroup++;
            if (nextCastKnockbackGroup == 0) nextCastKnockbackGroup = 1;
            return nextCastKnockbackGroup;
        }

        internal bool HasCastKnockback(int unitId, uint groupId)
        {
            if (groupId == 0) return false;
            for (int i = 0; i < unitCastKnockbacks.Count; i++)
                if (unitCastKnockbacks[i].UnitId == unitId && unitCastKnockbacks[i].GroupId == groupId)
                    return true;
            return false;
        }

        internal void MarkCastKnockback(int unitId, uint groupId)
        {
            if (groupId == 0) return;
            for (int i = 0; i < unitCastKnockbacks.Count; i++)
            {
                if (unitCastKnockbacks[i].UnitId == unitId)
                {
                    unitCastKnockbacks[i] = new UnitCastKnockback { UnitId = unitId, GroupId = groupId };
                    return;
                }
            }
            if (unitCastKnockbacks.Count >= MaxTrackedUnitCastKnockbacks)
                unitCastKnockbacks.RemoveAt(0);
            unitCastKnockbacks.Add(new UnitCastKnockback { UnitId = unitId, GroupId = groupId });
        }

        void SetProjectileCastGroup(int projId, uint groupId)
        {
            if (projId <= 0 || groupId == 0) return;
            for (int i = 0; i < projCastGroups.Count; i++)
            {
                if (projCastGroups[i].ProjId == projId)
                {
                    projCastGroups[i] = new ProjCastGroup { ProjId = projId, GroupId = groupId };
                    return;
                }
            }
            if (projCastGroups.Count >= MaxTrackedProjCastGroups)
                projCastGroups.RemoveAt(0);
            projCastGroups.Add(new ProjCastGroup { ProjId = projId, GroupId = groupId });
        }

        uint FindProjectileCastGroup(int projId)
        {
            for (int i = 0; i < projCastGroups.Count; i++)
                if (projCastGroups[i].ProjId == projId) return projCastGroups[i].GroupId;
            return 0;
        }

        void RemoveProjectileCastGroup(int projId)
        {
            for (int i = projCastGroups.Count - 1; i >= 0; i--)
                if (projCastGroups[i].ProjId == projId) projCastGroups.RemoveAt(i);
        }

        /// <summary>
        /// Read-only query matching <see cref="BatEverythingInArc"/> &amp; Heavy Ball Q logic:
        /// true when at least one battable street/airborne prop, projectile, or Heavy-Ball-launched enemy lies inside the swing arc.
        /// </summary>
        public bool HasObjectOrBallInArc(Simulation sim, Unit caster, Vector2 aimDir, float radius, float angle, int maxEnemyProjLevel)
        {
            if (sim == null || caster == null || !caster.IsAlive || !(radius > 0f)) return false;
            var dir = Simulation.SafeForwardOr(aimDir, caster.Facing);
            float minDot = angle < 360f ? MathF.Cos(angle * MathF.PI / 360f) : -2f;

            // 1. Dynamic props (airborne W/R or resting street objects).
            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                var offset = dp.Position - caster.Position;
                float dist = offset.Length();
                if (dist > radius + dp.Radius) continue;
                if (angle < 360f && dist > dp.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                return true;
            }

            // 2. Untouched static map props.
            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                foreach (int i in sim.Nav.QueryPropsInRadius(caster.Position, radius))
                {
                    var prop = props[i];
                    var offset = prop.Position - caster.Position;
                    float dist = offset.Length();
                    if (dist > radius + prop.Radius) continue;
                    if (angle < 360f && dist > prop.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                    if (sim.FindDynamicProp(prop.Id) != null) continue;
                    return true;
                }
            }

            // 3. Battable projectiles in arc.
            var projs = sim.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.PendingEnd != null || !p.Params.HitUnits) continue;
                bool isEnemy = IsEnemyProjectile(sim, caster, p);
                if (isEnemy && (p.Params.Level < 0 || (p.Params.Level == 0 && !p.Params.CollideWithAttacks) || p.Params.Level > maxEnemyProjLevel))
                    continue;
                var offset = p.Position - caster.Position;
                float dist = offset.Length();
                if (dist > radius + p.Params.Radius) continue;
                if (angle < 360f && dist > p.Params.Radius + Simulation.HullRadius + 8f && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                return true;
            }

            // 4. Enemy hero launched airborne by Yellow 2 Heavy Ball (Q bats them like a heavy baseball!).
            float maxHeroReach = radius + Simulation.HullRadius;
            const float pointBlankGrace = Simulation.HullRadius * 2.2f;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy) || MetalBatLaunchedModifier.Of(enemy) == null) continue;
                var offset = enemy.Position - caster.Position;
                float dist = offset.Length();
                if (dist > maxHeroReach) continue;
                if (angle < 360f && dist > pointBlankGrace && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                return true;
            }

            return false;
        }

        int LaunchPropsInArc(Simulation sim, Unit caster, Vector2 center, Vector2 dir, float radius, float angle,
            int maxProps, Vector2? clickPoint = null, bool fromQ = false, List<int> outLaunchedProjIds = null, uint castGroup = 0)
        {
            if (maxProps <= 0) return 0;
            float minDot = angle < 360f ? MathF.Cos(angle * MathF.PI / 360f) : -2f;
            scratchPropCandidates.Clear();

            // 1. Dynamic props (Resting & Airborne W/R objects).
            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                var offset = dp.Position - center;
                float dist = offset.Length();
                if (dist > radius + dp.Radius) continue;
                if (angle < 360f && dist > dp.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                scratchPropCandidates.Add((dp.Id, offset.LengthSquared(), dp.State == DynamicPropState.Airborne));
            }

            // 2. Untouched static map props.
            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                foreach (int i in sim.Nav.QueryPropsInRadius(center, radius))
                {
                    var prop = props[i];
                    var offset = prop.Position - center;
                    float dist = offset.Length();
                    if (dist > radius + prop.Radius) continue;
                    if (angle < 360f && dist > prop.Radius + PointBlankPropGraceExtra && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;
                    if (sim.FindDynamicProp(prop.Id) != null) continue;
                    scratchPropCandidates.Add((prop.Id, offset.LengthSquared(), false));
                }
            }

            return SortAndLaunchCandidates(sim, caster, dir, maxProps, clickPoint, fromQ, outLaunchedProjIds, castGroup);
        }

        internal int LaunchPropsInRadius(Simulation sim, Unit caster, Vector2 center, float radius, Vector2 launchDir, int maxProps, Vector2? clickPoint = null, uint castGroup = 0)
        {
            if (maxProps <= 0) return 0;
            var dir = Simulation.SafeForwardOr(launchDir, caster.Facing);
            scratchPropCandidates.Clear();

            var dyn = sim.DynamicProps;
            for (int i = 0; i < dyn.Count; i++)
            {
                var dp = dyn[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                float d = Vector2.Distance(center, dp.Position);
                if (d <= radius + dp.Radius)
                    scratchPropCandidates.Add((dp.Id, d * d, dp.State == DynamicPropState.Airborne));
            }
            if (sim.Nav != null && sim.Nav.PropCount > 0)
            {
                var props = sim.Nav.Props;
                foreach (int i in sim.Nav.QueryPropsInRadius(center, radius))
                {
                    var pr = props[i];
                    float d = Vector2.Distance(center, pr.Position);
                    if (d <= radius + pr.Radius && sim.FindDynamicProp(pr.Id) == null)
                        scratchPropCandidates.Add((pr.Id, d * d, false));
                }
            }

            return SortAndLaunchCandidates(sim, caster, dir, maxProps, clickPoint, fromQ: false, outLaunchedProjIds: null, castGroup: castGroup);
        }

        int SortAndLaunchCandidates(Simulation sim, Unit caster, Vector2 dir, int maxProps, Vector2? clickPoint,
            bool fromQ, List<int> outLaunchedProjIds, uint castGroup = 0)
        {
            if (scratchPropCandidates.Count == 0) return 0;

            // Insertion sort: Airborne W/R props first, then nearest distance, then deterministic Id tie-break.
            for (int i = 1; i < scratchPropCandidates.Count; i++)
            {
                var key = scratchPropCandidates[i];
                int j = i - 1;
                while (j >= 0)
                {
                    var cur = scratchPropCandidates[j];
                    bool curBeforeKey = (cur.airborne && !key.airborne)
                        || (cur.airborne == key.airborne && (cur.distSq < key.distSq || (cur.distSq == key.distSq && cur.propId <= key.propId)));
                    if (curBeforeKey) break;
                    scratchPropCandidates[j + 1] = cur;
                    j--;
                }
                scratchPropCandidates[j + 1] = key;
            }

            int launched = 0, limit = Math.Min(maxProps, scratchPropCandidates.Count);
            for (int i = 0; i < limit; i++)
                if (LaunchPropById(sim, caster, scratchPropCandidates[i].propId, dir, clickPoint: clickPoint,
                    fromQ: fromQ, outLaunchedProjIds: outLaunchedProjIds, castGroup: castGroup) != null) launched++;
            scratchPropCandidates.Clear();
            return launched;
        }

        static Vector2 ResolvePropLaunchOrigin(Simulation sim, Unit caster, Vector2 propPos, Vector2 launchDir)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return propPos;
            var nav = sim.Nav;
            if (nav.IsDashTraversablePoint(propPos.X, propPos.Y)
                && nav.TraceDashSegment(propPos, propPos + launchDir * 72f, out _))
                return propPos;

            // Step clear along launchDir for props anchored on fence plinths, curbs, or wall edges.
            for (float d = 32f; d <= 128f; d += 32f)
            {
                var cand = propPos + launchDir * d;
                if (nav.IsDashTraversablePoint(cand.X, cand.Y)
                    && nav.TraceDashSegment(cand, cand + launchDir * 64f, out _))
                    return cand;
            }
            // Pull back toward caster's walkable arena position so corner-flush props exit cleanly.
            for (float t = 0.35f; t <= 1.0f; t += 0.325f)
            {
                var cand = Vector2.Lerp(propPos, caster.Position, Math.Min(1f, t));
                if (nav.IsDashTraversablePoint(cand.X, cand.Y)
                    && nav.TraceDashSegment(cand, cand + launchDir * 64f, out _))
                    return cand;
            }
            var ahead = caster.Position + launchDir * 48f;
            if (nav.IsDashTraversablePoint(ahead.X, ahead.Y)) return ahead;
            return nav.IsDashTraversablePoint(caster.Position.X, caster.Position.Y) ? caster.Position : propPos;
        }

        public Projectile LaunchPropById(Simulation sim, Unit caster, int propId, Vector2 dir, float speedScale = 1f,
            Vector2? clickPoint = null, bool fromQ = false, List<int> outLaunchedProjIds = null, uint castGroup = 0)
        {
            if (sim == null || caster == null || !caster.IsAlive) return null;
            var dp = sim.TakeMapPropForLaunch(propId, out bool wasAirborne);
            if (dp == null) return null;

            (float radius, int baseLvl, float baseSpeed, float range, float dur) = dp.Kind switch
            {
                MapPropKind.Car => (145f, 1, 1750f, 1450f, 1.3f),
                MapPropKind.Tree => (125f, 1, 1850f, 1500f, 1.3f),
                MapPropKind.Bench => (108f, 1, 2200f, 1500f, 1.15f),
                MapPropKind.VendingMachine => (104f, 1, 2150f, 1550f, 1.2f),
                MapPropKind.StreetLamp => (94f, 1, 2650f, 1750f, 1.1f),
                MapPropKind.Manhole => (92f, 1, 2600f, 1750f, 1.15f),
                MapPropKind.Crate => (90f, 1, 2300f, 1600f, 1.15f),
                MapPropKind.TrashBin => (88f, 1, 2400f, 1650f, 1.15f),
                MapPropKind.Tire => (88f, 1, 2500f, 1700f, 1.15f),
                MapPropKind.Hydrant => (86f, 1, 2350f, 1600f, 1.15f),
                MapPropKind.Cone => (82f, 1, 2600f, 1700f, 1.1f),
                _ => (88f, 1, 2400f, 1650f, 1.15f), // TrashBin
            };

            // Batting an airborne W/R object keeps its own damage/knockback and LVL 1 while upgrading speed and width.
            if (wasAirborne)
            {
                radius = Math.Max(radius, 92f);
                baseSpeed = Math.Max(baseSpeed, 2550f);
                range = Math.Max(range, 1700f);
            }

            int level = Simulation.BoostCombatLevel(caster, baseLvl);
            float speed = baseSpeed * (MetalBatTalents.HasUrbanArsenal(caster) ? MetalBatTalents.UrbanArsenalSpeedScale : 1f) * Math.Max(0.05f, speedScale);

            var pp = ProjectileParams.Linear(radius: radius, level: level, destroyOnHit: true, dieWithSource: false);
            pp.StopOnTerrain = true;
            pp.CollideWithAttacks = true;

            var launchDir = ResolveAimedLaunchDir(caster, dp.Position, clickPoint, dir);
            var launchOrigin = ResolvePropLaunchOrigin(sim, caster, dp.Position, launchDir);
            var proj = sim.LaunchProjectile(caster, this, launchDir, speed, range, dur, pp, origin: launchOrigin);
            proj.MapPropId = dp.Id;
            if (wasAirborne) proj.BatBoostCount = 1;
            if (castGroup != 0) SetProjectileCastGroup(proj.Id, castGroup);
            if (outLaunchedProjIds != null && !outLaunchedProjIds.Contains(proj.Id))
                outLaunchedProjIds.Add(proj.Id);

            ApplyBatReward(sim, caster, launchOrigin, emitHomeRunCue: false, grantSpirit: false);

            // Yellow 1 (Baseball): batting an airborne W/R object resets Q CD (at 0 charges w/ Pro Athlete) and applies
            // -20%..-60% diminishing damage to rapid Baseball-funded Q throws within 1.0 s.
            if (wasAirborne && MetalBatTalents.HasBaseball(caster) && MetalBatQ.Of(caster) is MetalBatQ q)
            {
                if (fromQ)
                    proj.DamageScale = q.ConsumeBaseballLaunchScale(caster);
                q.RefundFromBaseball(caster, startChainWindow: fromQ);
            }

            // Red 2 (Technicality): arm T Catch on this launched object!
            MetalBatTCatch.Of(caster)?.TrackProjectile(proj.Id, proj.Position);

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: launchOrigin, secondaryId: wasAirborne ? CueBatHomeRun : CuePropLaunch);
            return proj;
        }

        static void ComputePropHitStats(Unit attacker, Projectile p, MapPropKind kind,
            out float rawDmg, out float stunDur, out float kbDist, out float kbDur)
        {
            float mult;
            (mult, stunDur, kbDist, kbDur) = kind switch
            {
                MapPropKind.Car => (1.43f, 0f, 320f, 0.28f),
                MapPropKind.Tree => (1.25f, 0f, 290f, 0.26f),
                MapPropKind.VendingMachine => (0.86f, 0f, 240f, 0.24f),
                MapPropKind.Manhole => (0.86f, 0f, 240f, 0.22f),
                MapPropKind.Bench => (0.78f, 0f, 220f, 0.22f),
                MapPropKind.Hydrant => (0.78f, 0f, 220f, 0.22f),
                MapPropKind.Crate => (0.78f, 0f, 220f, 0.22f),
                MapPropKind.Tire => (0.78f, 0f, 220f, 0.22f),
                MapPropKind.StreetLamp => (0.69f, 0f, 200f, 0.20f),
                MapPropKind.Cone => (0.69f, 0f, 200f, 0.20f),
                _ => (0.78f, 0f, 220f, 0.22f), // TrashBin
            };
            if (MetalBatTalents.HasTechnicality(attacker))
                stunDur = MetalBatTalents.TechnicalityPropStunDuration;
            if (p != null && p.Ricocheted)
                mult *= 1f + MetalBatTalents.CurbRicochetBankDamageBonus;
            float dmgScale = p != null ? p.DamageScale : 1f;
            rawDmg = AttackPower(attacker) * mult * dmgScale;
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (sim == null || projectile == null || projectile.MapPropId < 0 || projectile.Ricocheted)
                return false;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            if (!MetalBatTalents.HasCurbRicochet(attacker))
                return false;

            var n = hitNormal.LengthSquared() > 1e-6f ? Vector2.Normalize(hitNormal) : -projectile.Direction;
            float dot = Vector2.Dot(projectile.Direction, n);
            var reflected = dot < 0f ? projectile.Direction - n * (2f * dot) : n;
            if (reflected.LengthSquared() <= 1e-6f) reflected = -projectile.Direction;
            reflected = Vector2.Normalize(reflected);

            projectile.Position = hitPos;
            projectile.From = hitPos;
            projectile.Direction = reflected;
            projectile.Ricocheted = true;
            projectile.Traveled = 0f;
            projectile.Distance = Math.Max(projectile.Distance * 0.65f, MetalBatTalents.CurbRicochetMinRange);
            projectile.Duration = Math.Max(projectile.Duration, projectile.Elapsed + 0.9f);

            var cueUnit = source ?? attacker;
            if (cueUnit != null)
                sim.EmitEvent(cueUnit.Id, SimEventKind.AbilityCue, cueUnit.abilities.IndexOf(this),
                    position: hitPos, secondaryId: CuePropImpact);
            return true;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            ComputePropHitStats(attacker, projectile, sim.GetMapPropKind(projectile.MapPropId), out float rawDmg, out _, out _, out _);
            return sim.EstimateHitDamage(attacker, target, rawDmg, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var kind = sim.GetMapPropKind(projectile.MapPropId);
            ComputePropHitStats(attacker, projectile, kind, out float rawDmg, out float stunDur, out float kbDist, out float kbDur);

            float preHp = target.Health;
            inOwnPropHit = true;
            float dealt;
            try { dealt = sim.ApplyMagicalDamage(attacker, target, rawDmg); }
            finally { inOwnPropHit = false; }

            bool lethalSavedAtOneHp = dealt <= 0f && target.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(attacker, target);
            if (lethalSavedAtOneHp || !sim.WasHitCountered(attacker, target, dealt))
            {
                if (!projectile.Parried && sim.AreHostile(attacker, target) && target.Kind != UnitKind.Ward)
                    Of(attacker)?.AddBatSpirit(attacker);
                if (target.IsAlive && stunDur > 0f) sim.ApplyModifier<StunModifier>(target, attacker, stunDur);
                uint castGroup = !projectile.Parried ? FindProjectileCastGroup(projectile.Id) : 0;
                bool alreadyKnockedBySameCast = castGroup != 0 && HasCastKnockback(target.Id, castGroup);
                bool keepExistingKb = target.Knockback is KnockbackState curKb
                    && (curKb.SweepEnemies || Vector2.Distance(target.Position, curKb.End) > kbDist + 1f);
                if (!alreadyKnockedBySameCast && !keepExistingKb && kbDist > 0f && sim.CanDisplaceAfterHit(attacker, target, preHp, dealt))
                {
                    sim.ApplyKnockback(target, attacker, projectile.Direction, kbDist, kbDur, source: this);
                    if (castGroup != 0) MarkCastKnockback(target.Id, castGroup);
                    MetalBatTCatch.Of(attacker)?.TrackHero(target.Id, target.Position, projectile.Direction);
                }
            }

            if (kind == MapPropKind.Car)
            {
                DealPropShrapnelSplash(sim, attacker, projectile.Position, rawDmg * 0.65f, 0f, 260f, excludeUnitId: target.Id);
            }
            else if (MetalBatTalents.HasUrbanArsenal(attacker))
            {
                DealPropShrapnelSplash(sim, attacker, projectile.Position,
                    rawDmg * MetalBatTalents.UrbanArsenalShrapnelDamageRatio,
                    MetalBatTalents.UrbanArsenalShrapnelStun,
                    MetalBatTalents.UrbanArsenalShrapnelRadius,
                    excludeUnitId: target.Id);
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            RemoveProjectileCastGroup(projectile.Id);
            if (projectile.MapPropId < 0) return;

            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            MetalBatTCatch.Of(attacker)?.OnProjectileEnded(projectile.Id, projectile.Position);

            // Prop already destroyed/detonated mid-flight or on impact (e.g. a mined prop blast): skip landing/shatter cues.
            if (!sim.IsMapPropIntact(projectile.MapPropId)) return;

            var kind = sim.GetMapPropKind(projectile.MapPropId);
            bool isCar = kind == MapPropKind.Car;
            bool hitEnemy = projectile.HitEnemy || reason == ProjectileEnd.Hit;

            if (reason == ProjectileEnd.Blocked && isCar)
            {
                ComputePropHitStats(attacker, projectile, kind, out float rawDmg, out _, out _, out _);
                int prevPropHitLevel = propHitLevel;
                propHitLevel = projectile.Params.Level;
                try { DealPropShrapnelSplash(sim, attacker, projectile.Position, rawDmg * 0.65f, 0f, 260f, excludeUnitId: -1, excludeHitTimes: projectile.hitTimes); }
                finally { propHitLevel = prevPropHitLevel; }
            }

            // Cars ALWAYS remain permanently where they stop; all smaller props shatter on enemy collision and stay on miss/wall!
            if (!isCar && hitEnemy)
            {
                sim.BreakMapProp(projectile.MapPropId);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this),
                    position: projectile.Position, secondaryId: CuePropShatter);
            }
            else
            {
                float landYaw = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
                sim.LandMapProp(projectile.MapPropId, projectile.Position, landYaw);
                sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this),
                    position: projectile.Position, secondaryId: CuePropImpact);
            }
        }

        void DealPropShrapnelSplash(Simulation sim, Unit attacker, Vector2 center, float rawSplashDmg, float stunDur, float radius, int excludeUnitId, ProjectileHitTable excludeHitTimes = null)
        {
            if (sim == null || attacker == null || !(rawSplashDmg > 0f)) return;
            int excludePartnerId = excludeUnitId >= 0 && sim.GetUnit(excludeUnitId) is Unit excluded
                ? (sim.GetSharedHealthPartner(excluded)?.Id ?? -1)
                : -1;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == excludeUnitId || u.Id == excludePartnerId) continue;
                if (excludeHitTimes != null && excludeHitTimes.ContainsKey(u.Id)) continue;
                if (!sim.CanHitEnemy(attacker, u, isDirect: false)) continue;
                float reach = radius + u.HullRadius;
                if (Vector2.DistanceSquared(center, sim.SeenPosition(attacker, u)) > reach * reach) continue;
                inOwnPropHit = true;
                float dealt;
                try { dealt = sim.ApplyMagicalDamage(attacker, u, rawSplashDmg, isDirect: false); }
                finally { inOwnPropHit = false; }
                if (!sim.WasHitCountered(attacker, u, dealt) && u.IsAlive && stunDur > 0f)
                    sim.ApplyModifier<StunModifier>(u, attacker, stunDur, isDirect: false);
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            HandlePropCollision(sim, caster, this, knocked, propId);

        public void HandleWallSlam(Simulation sim, Unit caster, Ability source, Unit victim)
        {
            if (sim == null || caster == null || victim == null || !victim.IsAlive) return;
            float dmg = AttackPower(caster) * WallSlamDamageMult;
            float stun = WallSlamStun;

            float dealt = sim.ApplyMagicalDamage(caster, victim, dmg);
            if (sim.WasHitCountered(caster, victim, dealt)) return;

            if (victim.IsAlive && stun > 0f) sim.ApplyModifier<StunModifier>(victim, caster, stun);
            if (victim.IsAlive && MetalBatTalents.HasTemperedBat(caster))
            {
                var crip = sim.ApplyModifier<MetalBatCrippledModifier>(victim, caster, MetalBatTalents.TemperedBatCrippleDuration);
                if (crip != null)
                {
                    crip.TotalDuration = MetalBatTalents.TemperedBatCrippleDuration;
                    crip.SlowPct = MetalBatTalents.TemperedBatSlowPct;
                }
            }

            if (victim.Kind != UnitKind.Ward) AddSpirit(caster, 8f);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: victim.Position, secondaryId: CueWallSlam);
        }

        public void HandleUnitCollision(Simulation sim, Unit caster, Ability source, Unit knocked, Unit hitUnit)
        {
            if (sim == null || caster == null || knocked == null || hitUnit == null) return;
            float dmg = AttackPower(caster) * UnitCollisionDamageMult;
            float stun = UnitCollisionStun;
            bool isSweep = knocked.Knockback?.SweepEnemies == true;

            var mid = (knocked.Position + hitUnit.Position) * 0.5f;
            var impactDir = Simulation.SafeDirection(knocked.Position, hitUnit.Position,
                Simulation.SafeDirection(caster.Position, hitUnit.Position, caster.Facing, out _), out _);

            bool anyHit = false;
            if (!isSweep && knocked.IsAlive)
            {
                float d1 = sim.ApplyMagicalDamage(caster, knocked, dmg);
                if (!sim.WasHitCountered(caster, knocked, d1))
                {
                    if (knocked.Kind != UnitKind.Ward) anyHit = true;
                    if (knocked.IsAlive && stun > 0f) sim.ApplyModifier<StunModifier>(knocked, caster, stun);
                }
            }
            if (hitUnit.IsAlive)
            {
                float preHp2 = hitUnit.Health;
                float d2 = sim.ApplyMagicalDamage(caster, hitUnit, dmg);
                if (!sim.WasHitCountered(caster, hitUnit, d2))
                {
                    if (hitUnit.Kind != UnitKind.Ward) anyHit = true;
                    if (hitUnit.IsAlive && stun > 0f) sim.ApplyModifier<StunModifier>(hitUnit, caster, stun);
                    if (!isSweep && UnitCollisionBumpDist > 0f && sim.CanDisplaceAfterHit(caster, hitUnit, preHp2, d2))
                        sim.ApplyKnockback(hitUnit, caster, impactDir, UnitCollisionBumpDist, UnitCollisionBumpDur, source: null);
                }
            }

            if (anyHit) AddSpirit(caster, 8f);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: mid, secondaryId: CueUnitCollision);
        }

        public void HandlePropCollision(Simulation sim, Unit caster, Ability source, Unit knocked, int propId)
        {
            if (sim == null || caster == null || knocked == null || !knocked.IsAlive) return;
            bool validProp = sim.TryGetMapPropInfo(propId, out _, out var propPos, out _, out _);
            if (!validProp) propPos = knocked.Position;

            float dealt = sim.ApplyMagicalDamage(caster, knocked, AttackPower(caster) * PropCollisionDamageMult);
            if (sim.WasHitCountered(caster, knocked, dealt)) return;

            if (knocked.IsAlive && PropCollisionStun > 0f)
                sim.ApplyModifier<StunModifier>(knocked, caster, PropCollisionStun);
            if (knocked.Kind != UnitKind.Ward) AddSpirit(caster, 8f);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: propPos, secondaryId: CuePropImpact);
        }
    }
}
