using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public struct RyougiShikiQPrediction
    {
        public bool WillSpawnKnife;
        public Vector2 LandingPoint;
        public float LandingAngle;
        public float RemainingTime;
        public float TotalFlightTime;
        public byte PointCount;
        public Vector2 P0;
        public Vector2 P1;
        public Vector2 P2;
        public Vector2 P3;

        public Vector2 GetPoint(int index) => index switch
        {
            0 => P0,
            1 => P1,
            2 => P2,
            _ => P3,
        };

        internal void AddPoint(Vector2 p)
        {
            switch (PointCount)
            {
                case 0: P0 = p; PointCount = 1; break;
                case 1: P1 = p; PointCount = 2; break;
                case 2: P2 = p; PointCount = 3; break;
                case 3: P3 = p; PointCount = 4; break;
                default: P3 = p; break;
            }
        }
    }

    /// <summary>
    /// Ryougi Shiki Q (<c>ryougi_shiki_q</c>): throws a linear piercing knife.
    /// Does NOT ricochet off units, but ricochets off solid terrain, map props, and Ryougi's own ground knives.
    /// Spawns a new knife on the ground at its landing spot ONLY if it ricocheted at least once.
    /// </summary>
    public sealed class RyougiShikiQ : Ability
    {
        public const string Name = "ryougi_shiki_q";
        public const byte VariantBase = 0;
        public const byte VariantRicocheted = 1;

        const int HardMaxTracked = 8;

        struct ActiveKnife
        {
            public int ProjectileId;
            public byte RicochetCount;
            public int LastKnifeId;
        }

        public int CombatLevel { get; set; } = 1;
        public float Range { get; set; } = 850f;
        public float Speed { get; set; } = 1850f;
        public float HitRadius { get; set; } = 48f;
        public float DamageAgiMult { get; set; } = 1.45f;
        public float RicochetDamageAgiMult { get; set; } = 1.85f;
        public float RicochetRange { get; set; } = 560f;
        public int MaxRicochets { get; set; } = 2;
        public float KnifeBounceRadius { get; set; } = 64f;
        public float KnifeSeekRadius { get; set; } = 680f;

        readonly List<ActiveKnife> activeKnives = new List<ActiveKnife>(4);

        public static RyougiShikiQ Of(Unit unit) => unit?.FindAbility<RyougiShikiQ>();

        public static RyougiShikiQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RyougiShikiQ
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.22f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 6.5f)),
                Range = Math.Max(150f, Kv1.Float(v, "range", 850f)),
                Speed = Math.Max(300f, Kv1.Float(v, "speed", 1850f)),
                HitRadius = Math.Max(16f, Kv1.Float(v, "hit_radius", 48f)),
                DamageAgiMult = Math.Max(0f, Kv1.Float(v, "damage_agi_mult", 1.45f)),
                RicochetDamageAgiMult = Math.Max(0f, Kv1.Float(v, "ricochet_damage_agi_mult", 1.85f)),
                RicochetRange = Math.Max(150f, Kv1.Float(v, "ricochet_range", 560f)),
                MaxRicochets = Math.Clamp((int)MathF.Round(Kv1.Float(v, "max_ricochets", 2f)), 1, 6),
                KnifeBounceRadius = Math.Max(20f, Kv1.Float(v, "knife_bounce_radius", 64f)),
                KnifeSeekRadius = Math.Max(100f, Kv1.Float(v, "knife_seek_radius", 680f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Range;
        public override bool AimOnHudClick => true;

        public float RawBaseDamage(Unit caster) => (caster?.Agility ?? 0f) * DamageAgiMult;
        public float RawRicochetDamage(Unit caster) => (caster?.Agility ?? 0f) * RicochetDamageAgiMult;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float dur = Speed > 1f ? Range / Speed + 0.12f : 0.6f;
            var pp = ProjectileParams.Linear(radius: HitRadius, level: EffectiveCombatLevel(caster), destroyOnHit: false);
            pp.StopOnTerrain = true;
            pp.StopOnProps = true;

            var proj = sim.LaunchProjectile(caster, this, dir, Speed, Range, dur, pp);
            if (proj == null) return;
            proj.Variant = VariantBase;

            while (activeKnives.Count >= HardMaxTracked)
                activeKnives.RemoveAt(0);
            activeKnives.Add(new ActiveKnife
            {
                ProjectileId = proj.Id,
                RicochetCount = 0,
                LastKnifeId = -1,
            });
            EmitCue(sim, caster, RyougiShikiCues.QThrow, caster.Position);
        }

        int FindTrackedIndex(int projectileId)
        {
            for (int i = 0; i < activeKnives.Count; i++)
                if (activeKnives[i].ProjectileId == projectileId) return i;
            return -1;
        }

        /// <summary>Predicts Q's ricochet trajectory and final ground-knife landing spot from an aim point (owner-only preview).</summary>
        public bool PredictFromAim(Simulation sim, Unit source, Vector2 aimPoint, out RyougiShikiQPrediction prediction)
        {
            prediction = default;
            if (sim == null || source == null) return false;
            var dir = Simulation.SafeDirection(source.Position, aimPoint, source.Facing, out _);
            return PredictPath(sim, source, source.Position, dir, Range, Speed, elapsed: 0f, ricochetsDone: 0, lastKnifeId: -1, out prediction);
        }

        /// <summary>Predicts the remaining trajectory and final ground-knife landing spot of an in-flight Q projectile.</summary>
        public bool PredictFromProjectile(Simulation sim, Unit source, Projectile projectile, out RyougiShikiQPrediction prediction)
        {
            prediction = default;
            if (sim == null || source == null || projectile == null || projectile.Parried) return false;
            int idx = FindTrackedIndex(projectile.Id);
            byte bounces = idx >= 0
                ? activeKnives[idx].RicochetCount
                : (projectile.Ricocheted ? (byte)1 : (byte)0);
            int lastKnife = idx >= 0 ? activeKnives[idx].LastKnifeId : -1;
            float remDist = Math.Max(0f, projectile.Distance - projectile.Traveled);
            float spd = projectile.Speed > 1f ? projectile.Speed : Speed;
            return PredictPath(sim, source, projectile.Position, projectile.Direction, remDist, spd, projectile.Elapsed, bounces, lastKnife, out prediction);
        }

        bool PredictPath(Simulation sim, Unit source, Vector2 startPos, Vector2 startDir, float remainingDist, float speed,
            float elapsed, byte ricochetsDone, int lastKnifeId, out RyougiShikiQPrediction result)
        {
            result = default;
            var dir = startDir.LengthSquared() > 1e-6f ? Vector2.Normalize(startDir) : Vector2.UnitX;
            var pos = startPos;
            float rem = Math.Max(0f, remainingDist);
            int bounces = ricochetsDone;
            int lastKnife = lastKnifeId;
            float totalDist = 0f;
            float propRad = Math.Max(16f, HitRadius * 0.5f);
            float knifeRadSq = KnifeBounceRadius * KnifeBounceRadius;
            var passive = RyougiShikiD.Of(source);

            result.AddPoint(pos);

            int maxSteps = Math.Clamp(MaxRicochets, 1, 6) + 2;
            for (int seg = 0; seg < maxSteps && rem > 0.5f; seg++)
            {
                var endPos = pos + dir * rem;

                // 1. Solid terrain hit
                bool hasObs = false;
                Vector2 obsPos = endPos;
                Vector2 obsNormal = -dir;
                float obsDist = float.PositiveInfinity;
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(pos, endPos, out var hitSafe))
                {
                    hasObs = true;
                    obsPos = hitSafe;
                    sim.Nav.TraceDashSegmentWithNormal(pos, endPos, out _, out obsNormal);
                    obsDist = Vector2.Distance(pos, hitSafe);
                }

                // 2. Map prop hit
                if (sim.TryFindPropSegmentHit(pos, endPos, propRad, out _, out var propPos, out var propNormal))
                {
                    float pd = Vector2.Distance(pos, propPos);
                    if (!hasObs || pd < obsDist)
                    {
                        hasObs = true;
                        obsPos = propPos;
                        obsNormal = propNormal;
                        obsDist = pd;
                    }
                }

                // 3. Own ground knife ricochet (only when bounces remain)
                bool hasKnife = false;
                int hitKnifeIdx = -1;
                float knifeDist = float.PositiveInfinity;
                Vector2 knifeContact = endPos;
                if (bounces < MaxRicochets && passive != null && passive.Knives.Count > 0)
                {
                    var knives = passive.Knives;
                    for (int i = 0; i < knives.Count; i++)
                    {
                        var k = knives[i];
                        if (k.Id == lastKnife) continue;
                        float proj = Vector2.Dot(k.Position - pos, dir);
                        float clamped = Math.Clamp(proj, 0f, rem);
                        var closest = pos + dir * clamped;
                        float perpSq = Vector2.DistanceSquared(k.Position, closest);
                        if (perpSq > knifeRadSq) continue;
                        float halfChord = MathF.Sqrt(Math.Max(0f, knifeRadSq - perpSq));
                        float enterDist = Math.Clamp(proj - halfChord, 0f, rem);
                        if (enterDist < knifeDist)
                        {
                            knifeDist = enterDist;
                            hitKnifeIdx = i;
                            knifeContact = pos + dir * enterDist;
                            hasKnife = true;
                        }
                    }
                }

                if (hasKnife && (!hasObs || knifeDist <= obsDist))
                {
                    var hitKnife = passive.Knives[hitKnifeIdx];
                    totalDist += Vector2.Distance(pos, hitKnife.Position);
                    result.AddPoint(hitKnife.Position);
                    var bounceDir = ResolveKnifeRicochetDirection(sim, source, dir, hitKnife.Position, knifeContact);
                    pos = hitKnife.Position + bounceDir * 8f;
                    dir = bounceDir;
                    bounces++;
                    lastKnife = hitKnife.Id;
                    rem = RicochetRange;
                    continue;
                }

                if (hasObs)
                {
                    totalDist += obsDist;
                    if (bounces < MaxRicochets)
                    {
                        result.AddPoint(obsPos);
                        var n = obsNormal.LengthSquared() > 1e-6f ? Vector2.Normalize(obsNormal) : -dir;
                        float dot = Vector2.Dot(dir, n);
                        var refl = dot < 0f ? dir - n * (2f * dot) : n;
                        if (refl.LengthSquared() <= 1e-6f) refl = -dir;
                        refl = Vector2.Normalize(refl);
                        pos = obsPos + n * 6f;
                        dir = refl;
                        bounces++;
                        lastKnife = -1;
                        rem = RicochetRange;
                        continue;
                    }
                    pos = obsPos;
                    break;
                }

                totalDist += rem;
                pos = endPos;
                break;
            }

            bool willSpawn = bounces > 0;
            var settled = willSpawn && sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(pos) : pos;
            result.WillSpawnKnife = willSpawn;
            result.LandingPoint = settled;
            result.LandingAngle = MathF.Atan2(dir.Y, dir.X);
            result.RemainingTime = speed > 1f ? totalDist / speed : 0f;
            result.TotalFlightTime = Math.Max(result.RemainingTime, elapsed + result.RemainingTime);
            result.AddPoint(settled);
            return true;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = projectile.Ricocheted ? RawRicochetDamage(attacker) : RawBaseDamage(attacker);
            return sim.EstimateHitDamage(attacker, target, raw * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = (projectile.Ricocheted ? RawRicochetDamage(attacker) : RawBaseDamage(attacker)) * projectile.DamageScale;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, isDirect: false);
            if (dealt > 0f || !sim.IsAuthority)
                EmitCue(sim, source ?? attacker, RyougiShikiCues.QHit, target.Position);
        }

        protected internal override bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
        {
            if (sim == null || projectile == null || projectile.Parried) return false;
            int idx = FindTrackedIndex(projectile.Id);
            if (idx < 0) return false;
            var entry = activeKnives[idx];
            if (entry.RicochetCount >= MaxRicochets) return false;

            var n = hitNormal.LengthSquared() > 1e-6f ? Vector2.Normalize(hitNormal) : -projectile.Direction;
            float dot = Vector2.Dot(projectile.Direction, n);
            var reflected = dot < 0f ? projectile.Direction - n * (2f * dot) : n;
            if (reflected.LengthSquared() <= 1e-6f) reflected = -projectile.Direction;
            reflected = Vector2.Normalize(reflected);

            ApplyRicochet(projectile, hitPos + n * 6f, reflected);
            entry.RicochetCount++;
            entry.LastKnifeId = -1;
            activeKnives[idx] = entry;

            EmitCue(sim, source, RyougiShikiCues.QRicochetWall, hitPos);
            return true;
        }

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
        {
            if (sim == null || source == null || projectile == null || projectile.Parried) return;
            int idx = FindTrackedIndex(projectile.Id);
            if (idx < 0) return;
            var entry = activeKnives[idx];
            if (entry.RicochetCount >= MaxRicochets) return;

            var passive = RyougiShikiD.Of(source);
            if (passive == null || passive.Knives.Count == 0) return;

            var seg = toPos - fromPos;
            float lenSq = seg.LengthSquared();
            float hitRadSq = KnifeBounceRadius * KnifeBounceRadius;
            float bestT = float.PositiveInfinity;
            int bestKnifeIdx = -1;
            Vector2 bestClosest = toPos;

            var knives = passive.Knives;
            for (int i = 0; i < knives.Count; i++)
            {
                var k = knives[i];
                if (k.Id == entry.LastKnifeId) continue;
                float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(k.Position - fromPos, seg) / lenSq, 0f, 1f) : 0f;
                var closest = fromPos + seg * t;
                if (Vector2.DistanceSquared(closest, k.Position) <= hitRadSq && t < bestT)
                {
                    bestT = t;
                    bestKnifeIdx = i;
                    bestClosest = closest;
                }
            }

            if (bestKnifeIdx < 0) return;

            var hitKnife = knives[bestKnifeIdx];
            var bounceDir = ResolveKnifeRicochetDirection(sim, source, projectile.Direction, hitKnife.Position, bestClosest);

            ApplyRicochet(projectile, hitKnife.Position + bounceDir * 8f, bounceDir);
            entry.RicochetCount++;
            entry.LastKnifeId = hitKnife.Id;
            activeKnives[idx] = entry;

            EmitCue(sim, source, RyougiShikiCues.QRicochetKnife, hitKnife.Position);
        }

        Vector2 ResolveKnifeRicochetDirection(Simulation sim, Unit source, Vector2 incomingDir, Vector2 knifePos, Vector2 contactPoint)
        {
            // Smart bank-shot toward the nearest visible enemy in range (with clear path when nav is loaded).
            float bestDistSq = KnifeSeekRadius * KnifeSeekRadius;
            Unit bestEnemy = null;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(source, u, isDirect: false)) continue;
                if (!sim.IsVisibleToTeam(u, source.Team)) continue;
                float dSq = Vector2.DistanceSquared(knifePos, u.Position);
                if (dSq >= bestDistSq || dSq <= 1f) continue;
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(knifePos, u.Position, out _))
                    continue;
                bestDistSq = dSq;
                bestEnemy = u;
            }
            if (bestEnemy != null)
                return Simulation.SafeDirection(knifePos, bestEnemy.Position, -incomingDir, out _);

            // Geometric reflection off the planted blade when no enemy is within seek range.
            var rel = contactPoint - knifePos;
            if (rel.LengthSquared() > 16f)
            {
                var n = Vector2.Normalize(rel);
                float dot = Vector2.Dot(incomingDir, n);
                var refl = dot < 0f ? incomingDir - n * (2f * dot) : n;
                if (refl.LengthSquared() > 1e-6f)
                    return Vector2.Normalize(refl);
            }
            return incomingDir.LengthSquared() > 1e-6f ? -Vector2.Normalize(incomingDir) : Vector2.UnitX;
        }

        void ApplyRicochet(Projectile projectile, Vector2 newPos, Vector2 newDir)
        {
            projectile.Position = newPos;
            projectile.From = newPos;
            projectile.Direction = newDir;
            projectile.Ricocheted = true;
            projectile.Variant = VariantRicocheted;
            projectile.Traveled = 0f;
            projectile.Distance = RicochetRange;
            projectile.Duration = projectile.Elapsed + (projectile.Speed > 1f ? RicochetRange / projectile.Speed + 0.08f : 0.45f);
            projectile.hitTimes.Clear();
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            int idx = FindTrackedIndex(projectile.Id);
            if (idx >= 0) activeKnives.RemoveAt(idx);

            // Spawn a ground knife ONLY if the knife ricocheted at least once off terrain/prop/ground knife.
            if (!projectile.Ricocheted || projectile.Parried || source == null || !source.IsAlive)
                return;
            if (reason != ProjectileEnd.Distance && reason != ProjectileEnd.Duration && reason != ProjectileEnd.Blocked)
                return;

            float angle = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
            RyougiShikiD.Of(source)?.SpawnKnife(sim, source, projectile.Position, angle, armDelay: 0.06f);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            activeKnives.Clear();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            activeKnives.Clear();
        }

        internal override bool HasSnapshotState => activeKnives.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            int count = Math.Min(activeKnives.Count, HardMaxTracked);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var e = activeKnives[i];
                w.Write(e.ProjectileId);
                w.Write(e.RicochetCount);
                w.Write(e.LastKnifeId);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            activeKnives.Clear();
            byte count = r.ReadByte();
            if (count > HardMaxTracked)
                throw new InvalidDataException($"Corrupt RyougiShikiQ active count {count}.");
            for (int i = 0; i < count; i++)
            {
                int projId = r.ReadInt32();
                byte bounces = r.ReadByte();
                int lastKnife = r.ReadInt32();
                if (projId <= 0 || bounces > 16 || lastKnife < -1)
                    throw new InvalidDataException("Corrupt RyougiShikiQ tracked projectile.");
                activeKnives.Add(new ActiveKnife
                {
                    ProjectileId = projId,
                    RicochetCount = bounces,
                    LastKnifeId = lastKnife,
                });
            }
        }

        internal override void ResetSnapshotState() => activeKnives.Clear();
    }
}
