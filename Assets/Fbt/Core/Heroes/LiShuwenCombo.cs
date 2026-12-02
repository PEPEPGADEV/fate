using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen G combo (li_shuwen_combo — No Second Strike / wuerda): 2.5 s anchored Bajiquan kata windup
    /// (steerable until the final 0.25 s fist coil), followed by an explosive LVL 3 dash through buildings
    /// that halts on contact and blasts the struck enemy far away through buildings.
    /// </summary>
    public sealed class LiShuwenCombo : Ability
    {
        public const string Name = "li_shuwen_combo";

        public int CombatLevel { get; set; } = 3;
        public float DashDistance { get; private set; } = 1800f;
        public float DashSpeed { get; private set; } = 6000f;
        public float HitRadius { get; private set; } = 140f;
        public float CollisionRadius { get; private set; } = 120f;
        public float DamageMultiplier { get; private set; } = 14f;
        public float StunDuration { get; private set; } = 1.5f;
        public float KnockbackDistance { get; private set; } = 1400f;
        public float KnockbackDuration { get; private set; } = 0.45f;
        public float AimLockBeforeLaunch { get; private set; } = 0.25f;

        public int HitSeq { get; private set; }
        public int HitTargetId { get; private set; } = -1;

        public static LiShuwenCombo Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 7 && unit.Abilities[7] is LiShuwenCombo combo)
                return combo;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenCombo found) return found;
            return null;
        }

        public static LiShuwenCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 2.5f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 120f),
                DashDistance = Kv1.Float(values, "dash_distance", 1800f),
                DashSpeed = Kv1.Float(values, "dash_speed", 6000f),
                HitRadius = Kv1.Float(values, "hit_radius", 140f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 120f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 14f),
                StunDuration = Kv1.Float(values, "stun_duration", 1.5f),
                KnockbackDistance = Kv1.Float(values, "knockback_distance", 1400f),
                KnockbackDuration = Kv1.Float(values, "knockback_duration", 0.45f),
                AimLockBeforeLaunch = Kv1.Float(values, "aim_lock_before_launch", 0.25f),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;

        internal override bool IsComboAnchoredActive(Unit caster) => caster.IsAlive && caster.Casting == this;
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool IgnoresLowerLevelClash(Unit caster, DashState dash) => true;

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash is DashState d && d.AbilityIndex >= 0 && d.AbilityIndex < caster.Abilities.Count
                && caster.Abilities[d.AbilityIndex] == this)
                sim.EndDash(caster, DashEnd.Interrupted);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.Knockback = null;
            caster.MoveTarget = null;
            CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (caster.CastRemaining <= AimLockBeforeLaunch) return false;
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, Cooldown - CastTimeFor(caster));
            var dir = Simulation.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);

            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? DashDistance / DashSpeed + 0.1f : 0.4f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            LiShuwenTalents.EstimateSkillDamage(sim, caster, target, caster.Agility * DamageMultiplier);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Agility * DamageMultiplier);
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(target)?.Stage == LiShuwenFStage.Stance;
            if (countered) return;

            HitTargetId = target.Id;
            HitSeq++;

            if (target.IsAlive)
            {
                if (StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, StunDuration);
                if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                    sim.ApplyKnockback(target, caster, Simulation.SafeForward(caster), KnockbackDistance, KnockbackDuration,
                        height: 0f, isDirect: true, source: this, passThroughTerrain: true);
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            ResetSnapshotState();
        }

        internal override void ResetSnapshotState()
        {
            HitSeq = 0;
            HitTargetId = -1;
        }

        internal override bool HasSnapshotState => HitSeq != 0 || HitTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(HitSeq);
            w.Write(HitTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            HitSeq = r.ReadInt32();
            HitTargetId = r.ReadInt32();
            if (HitSeq < 0 || HitTargetId < -1 || (HitTargetId >= 0 && sim.GetUnit(HitTargetId) == null))
                throw new InvalidDataException("Bad LiShuwenCombo state.");
        }
    }
}
