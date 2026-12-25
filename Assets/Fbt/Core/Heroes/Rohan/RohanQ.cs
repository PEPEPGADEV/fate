using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class RohanQ : Ability, ISlotHighlightAbility
    {
        public const string Name = "rohan_q";
        public const int CuePaperHit = 1;
        public RohanMeleeQ Melee { get; private set; }
        public int CombatLevel { get; private set; }
        public float Range { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float MarkDuration { get; private set; }
        public int HitsRequired { get; private set; }
        public float MeleeRange { get; private set; }
        public float EmpoweredRange { get; private set; }

        public static RohanQ Of(Unit owner) => owner?.FindAbility<RohanQ>();

        public static RohanQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanQ
            {
                Melee = RohanMeleeQ.FromData(),
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.16f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 2f),
                Range = Kv1.Float(values, "range", 1050f),
                Speed = Kv1.Float(values, "speed", 1500f),
                HitRadius = Kv1.Float(values, "hit_radius", 65f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.0f),
                MarkDuration = Kv1.Float(values, "mark_duration", 6f),
                HitsRequired = Math.Clamp((int)Kv1.Float(values, "hits_required", 3f), 1, byte.MaxValue),
                MeleeRange = Kv1.Float(values, "melee_range", 250f),
                EmpoweredRange = Kv1.Float(values, "empowered_range", 600f),
            };
        }

        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.WindBlade;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override float RangeHint => Range;
        public override float AmbientRangeHintFor(Unit caster) =>
            caster != null && !Melee.IsActive && FindEmpoweredMark(caster.ownerSim, caster) != null
                ? EmpoweredRange
                : 0f;
        public override float InnerRangeHintFor(Unit caster) =>
            caster != null && FindEmpoweredMark(caster.ownerSim, caster) != null
                ? EmpoweredRange
                : 0f;
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var mark = FindEmpoweredMark(sim, caster);
            if (mark != null && mark.TotalDuration > 1e-4f)
            {
                remainingSeconds = mark.Remaining;
                return Math.Clamp(mark.Remaining / mark.TotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }
        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            FindEmpoweredMark(sim, caster) != null;
        public override bool AimOnHudClick => true;
        internal override bool HasActiveForm => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) => Melee;
        public override bool ShowsDualCooldownSlot(Simulation sim, Unit caster) => Melee != null;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) return this;
            return Melee.IsActive || RohanE.Of(caster)?.RipFromMelee == true
                || FindMeleeTarget(sim, caster) != null ? Melee : this;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null && !target.IsVector && FindMeleeTarget(sim, caster) == null;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            var shot = ProjectileParams.Linear(HitRadius, EffectiveCombatLevel(caster));
            sim.LaunchProjectile(caster, this, dir, Speed, Range, Range / Speed + Simulation.TickDt, shot);
        }

        protected internal override void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 from, Vector2 to)
        {
            if (projectile == null || source == null || projectile.Parried
                || (sim?.GetUnit(projectile.SenderId) is Unit sender && !sim.AreAllies(sender, source)))
                return;
            if (!RohanTalents.HasManuscriptDetonation(source))
                return;
            RohanPaperStack.Of(source)?.TryDetonateStacksAlongSegment(
                sim, source, from, to, projectile.EffectiveCollisionRadius, projectile.Direction);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, attacker.Intelligence * DamageMultiplier, magical: !RohanCombo.IsAwakened(attacker));
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float dealt = RohanCombo.ApplyRohanDamage(sim, attacker, target, attacker.Intelligence * DamageMultiplier, isDirect: false);
            if (sim.WasHitCountered(attacker, target, dealt)) return;
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, projectile.AbilityIndex,
                position: target.Position, secondaryId: CuePaperHit);

            // A reflected sheet deals damage for its new owner, never charging the original thrower's Q.
            if (!sim.IsAuthority || attacker != source || !target.IsAlive || !source.IsAlive) return;
            ApplyPaperMark(sim, source, target, 1);
        }

        internal void ApplyPaperMark(Simulation sim, Unit source, Unit target, int stacks = 1)
        {
            if (sim == null || !sim.IsAuthority || source == null || target == null
                || !source.IsAlive || !target.IsAlive || stacks <= 0)
                return;
            if (!sim.TryClaimSharedPairDebuff(target, source, Simulation.SharedDebuffTagMark, out var host)) return;
            var mark = sim.ApplyModifier<RohanPaperMarkModifier>(host, source, MarkDuration, isDirect: false);
            if (mark != null)
            {
                mark.Hits = Math.Min(HitsRequired, mark.Hits + stacks);
                mark.TotalDuration = MarkDuration;
            }
        }

        public bool IsEmpowered(Unit caster, Unit victim) =>
            RohanPaperMarkModifier.Of(victim, caster)?.Hits >= HitsRequired;

        public RohanPaperMarkModifier FindEmpoweredMark(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive) return null;
            RohanPaperMarkModifier best = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy == null || !enemy.IsAlive || !sim.CanHitEnemy(caster, enemy)
                    || !sim.IsVisibleTo(enemy, caster) || sim.IsCamouflagedFrom(enemy, caster)) continue;
                var mark = RohanPaperMarkModifier.Of(enemy, caster);
                if (mark == null || mark.Hits < HitsRequired || mark.Remaining <= 0f) continue;
                if (best == null || mark.Remaining > best.Remaining) best = mark;
            }
            return best;
        }

        public Unit FindMeleeTarget(Simulation sim, Unit caster)
        {
            Unit best = null;
            bool bestMarked = false;
            float bestDistance = float.MaxValue;
            float maxRange = Math.Max(MeleeRange, EmpoweredRange);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy == null || !enemy.IsAlive) continue;
                float distance = Vector2.DistanceSquared(caster.Position, enemy.Position);
                if (distance > maxRange * maxRange) continue;
                bool marked = IsEmpowered(caster, enemy);
                float reach = marked ? EmpoweredRange : MeleeRange;
                if (distance > reach * reach || !sim.CanHitEnemy(caster, enemy)
                    || !sim.IsVisibleTo(enemy, caster) || sim.IsCamouflagedFrom(enemy, caster)) continue;
                if (bestMarked && !marked) continue;
                if (marked == bestMarked && distance >= bestDistance) continue;
                best = enemy;
                bestMarked = marked;
                bestDistance = distance;
            }
            return best;
        }
    }

    public sealed class RohanPaperMarkModifier : Modifier
    {
        public int Hits { get; internal set; }
        public float TotalDuration { get; internal set; }

        public static RohanPaperMarkModifier Of(Unit victim, Unit caster)
        {
            if (victim == null || caster == null) return null;
            for (int i = 0; i < victim.Modifiers.Count; i++)
                if (victim.Modifiers[i] is RohanPaperMarkModifier mark && mark.Caster == caster)
                    return mark;
            return null;
        }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Hits);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Hits = r.ReadByte();
            TotalDuration = r.ReadSingle();
            if (Hits == 0 || Hits > RohanQ.Of(Caster)?.HitsRequired
                || !(TotalDuration > 0f) || !float.IsFinite(TotalDuration) || TotalDuration > 120f)
                throw new InvalidDataException("Invalid paper mark state.");
        }
    }
}
