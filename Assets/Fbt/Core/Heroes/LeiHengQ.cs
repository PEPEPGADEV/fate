using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng Q (lei_heng_q — Tigermark Thrust):
    /// 0.22 s cast, 6.5 s cooldown, LVL 1 linear dash (540 u unpowered, 720 u when spending 1 round)
    /// that slides along walls, deals magical damage + Tremor (plus Burn when spending Tigermark/Savage ammo,
    /// or Unbreakable chip damage through blocks when Overdrive/Prey/Unbreakable Tiantui is active),
    /// and opens a 2.5 s recast window for <see cref="LeiHengQRecast"/>.
    /// </summary>
    public sealed class LeiHengQ : Ability
    {
        public const string Name = "lei_heng_q";

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; private set; } = 540f;
        public float BlastDashDistance { get; private set; } = 720f;
        public float DashSpeed { get; private set; } = 2450f;
        public float HitRadius { get; private set; } = 125f;
        public float CollisionRadius { get; private set; } = 100f;
        public float DamageMultiplier { get; private set; } = 1.85f;
        public float TigermarkBonusMultiplier { get; private set; } = 0.65f;
        public float SavageBonusMultiplier { get; private set; } = 1.15f;
        public float RecastWindow { get; private set; } = 2.5f;
        public int BurnStacks { get; private set; } = 2;
        public int SavageBurnStacks { get; private set; } = 3;
        public int TremorStacks { get; private set; } = 1;
        public LeiHengQRecast Recast { get; internal set; }

        public float RecastRemaining { get; internal set; }
        public LeiHengAmmoKind ActiveDashAmmo { get; internal set; }
        public bool RecastOpen => RecastRemaining > 1e-4f;

        public static LeiHengQ Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 0 && unit.Abilities[0] is LeiHengQ q)
                return q;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengQ found) return found;
            return null;
        }

        public static LeiHengQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LeiHengQ
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.22f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 6.5f),
                DashDistance = Kv1.Float(values, "dash_distance", 540f),
                BlastDashDistance = Kv1.Float(values, "blast_dash_distance", 720f),
                DashSpeed = Kv1.Float(values, "dash_speed", 2450f),
                HitRadius = Kv1.Float(values, "hit_radius", 125f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 100f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.85f),
                TigermarkBonusMultiplier = Kv1.Float(values, "tigermark_bonus_multiplier", 0.65f),
                SavageBonusMultiplier = Kv1.Float(values, "savage_bonus_multiplier", 1.15f),
                RecastWindow = Kv1.Float(values, "recast_window", 2.5f),
                BurnStacks = Math.Max(0, (int)Kv1.Float(values, "burn_stacks", 2f)),
                SavageBurnStacks = Math.Max(0, (int)Kv1.Float(values, "savage_burn_stacks", 3f)),
                TremorStacks = Math.Max(0, (int)Kv1.Float(values, "tremor_stacks", 1f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) =>
            (LeiHengD.Of(caster)?.Ammo ?? 0) > 0 ? BlastDashDistance : DashDistance;
        public override bool AimOnHudClick => true;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastRemaining > 0f && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (RecastRemaining > 0f && RecastWindow > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public float RawDashDamage(Unit caster, LeiHengAmmoKind ammo)
        {
            float bonus = ammo == LeiHengAmmoKind.Savage
                ? SavageBonusMultiplier
                : ammo == LeiHengAmmoKind.Tigermark
                    ? TigermarkBonusMultiplier
                    : 0f;
            return LeiHengD.AttackPower(caster) * (DamageMultiplier + bonus);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var ammo = LeiHengD.Of(caster)?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            ActiveDashAmmo = ammo;

            float dist = Math.Max(1f, ammo != LeiHengAmmoKind.None ? BlastDashDistance : DashDistance);
            float speed = Math.Max(1f, DashSpeed);
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            var dp = new DashParams
            {
                Duration = dist / speed,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = false,
                TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * dist, speed, dp);
            if (caster.Dash == null)
                ActiveDashAmmo = LeiHengAmmoKind.None;

            RecastRemaining = RecastWindow;
            if (Recast != null)
                Recast.CooldownRemaining = 0f;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, RawDashDamage(caster, ActiveDashAmmo), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            sim.ApplyMagicalDamage(caster, target, RawDashDamage(caster, ActiveDashAmmo));
            sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                position: target.Position, secondaryId: target.Id);
            var d = LeiHengD.Of(caster);
            d?.AddTremor(sim, caster, target, TremorStacks);
            if (ActiveDashAmmo != LeiHengAmmoKind.None)
            {
                int burn = ActiveDashAmmo == LeiHengAmmoKind.Savage ? SavageBurnStacks : BurnStacks;
                d?.ApplyBurn(sim, caster, target, burn);
            }
        }

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried)
        {
            LeiHengD.TryDealUnbreakableChip(sim, caster, defender, RawDashDamage(caster, ActiveDashAmmo), ActiveDashAmmo);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            ActiveDashAmmo = LeiHengAmmoKind.None;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining > 0f)
            {
                RecastRemaining -= dt;
                if (RecastRemaining <= 1e-4f)
                    RecastRemaining = 0f;
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            RecastRemaining = 0f;
            ActiveDashAmmo = LeiHengAmmoKind.None;
            if (caster?.Casting == this)
                sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            RecastRemaining = 0f;
            ActiveDashAmmo = LeiHengAmmoKind.None;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => RecastRemaining > 0f || ActiveDashAmmo != LeiHengAmmoKind.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(RecastRemaining);
            w.Write((byte)ActiveDashAmmo);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            RecastRemaining = r.ReadSingle();
            byte rawAmmo = r.ReadByte();
            if (!float.IsFinite(RecastRemaining) || RecastRemaining < 0f || RecastRemaining > 60f
                || rawAmmo > (byte)LeiHengAmmoKind.Savage)
                throw new InvalidDataException("Bad LeiHengQ snapshot state.");
            ActiveDashAmmo = (LeiHengAmmoKind)rawAmmo;
        }

        internal override void ResetSnapshotState()
        {
            RecastRemaining = 0f;
            ActiveDashAmmo = LeiHengAmmoKind.None;
        }
    }

    /// <summary>
    /// Lei Heng Q recast (lei_heng_q_recast — Blazing Follow-Up):
    /// 0.16 s cast, steps forward 160 u and sweeps a 200-degree frontal arc (275 u radius, LVL 1).
    /// Spending a round adds bonus magical damage, Burn, and knockback; Savage rounds also shred magic resistance,
    /// and <see cref="LeiHengTalents.TremorScorchMastery"/> detonates Tremor Burst / Tremor - Scorch.
    /// </summary>
    public sealed class LeiHengQRecast : Ability
    {
        public const string Name = "lei_heng_q_recast";

        public int CombatLevel { get; set; } = 1;
        public float StepDistance { get; private set; } = 160f;
        public float SlashRadius { get; private set; } = 275f;
        public float SlashAngle { get; private set; } = 200f;
        public float DamageMultiplier { get; private set; } = 1.95f;
        public float TigermarkBonusMultiplier { get; private set; } = 0.70f;
        public float SavageBonusMultiplier { get; private set; } = 1.25f;
        public float KnockbackDistance { get; private set; } = 200f;
        public float KnockbackDuration { get; private set; } = 0.20f;
        public int BurnStacks { get; private set; } = 2;
        public int SavageBurnStacks { get; private set; } = 4;
        public float SavageMrShred { get; private set; } = 0.12f;
        public float SavageMrShredDuration { get; private set; } = 4.0f;
        public LeiHengQ Primary { get; internal set; }

        public LeiHengAmmoKind LastExecutedAmmo { get; internal set; }

        public static LeiHengQRecast Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengQRecast found) return found;
            return null;
        }

        public static LeiHengQRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LeiHengQRecast
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.16f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 0f),
                StepDistance = Kv1.Float(values, "step_distance", 160f),
                SlashRadius = Kv1.Float(values, "slash_radius", 275f),
                SlashAngle = Kv1.Float(values, "slash_angle", 200f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.95f),
                TigermarkBonusMultiplier = Kv1.Float(values, "tigermark_bonus_multiplier", 0.70f),
                SavageBonusMultiplier = Kv1.Float(values, "savage_bonus_multiplier", 1.25f),
                KnockbackDistance = Kv1.Float(values, "knockback_distance", 200f),
                KnockbackDuration = Kv1.Float(values, "knockback_duration", 0.20f),
                BurnStacks = Math.Max(0, (int)Kv1.Float(values, "burn_stacks", 2f)),
                SavageBurnStacks = Math.Max(0, (int)Kv1.Float(values, "savage_burn_stacks", 4f)),
                SavageMrShred = Kv1.Float(values, "savage_mr_shred", 0.12f),
                SavageMrShredDuration = Kv1.Float(values, "savage_mr_shred_duration", 4.0f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SlashRadius;
        public override float AreaHint => SlashRadius;
        public override bool AimOnHudClick => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.RecastRemaining > 0f;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null)
                return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        public float RawSlashDamage(Unit caster, LeiHengAmmoKind ammo)
        {
            float bonus = ammo == LeiHengAmmoKind.Savage
                ? SavageBonusMultiplier
                : ammo == LeiHengAmmoKind.Tigermark
                    ? TigermarkBonusMultiplier
                    : 0f;
            return LeiHengD.AttackPower(caster) * (DamageMultiplier + bonus);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Primary != null)
                Primary.RecastRemaining = 0f;

            var d = LeiHengD.Of(caster);
            var ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            LastExecutedAmmo = ammo;

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            if (StepDistance > 0f)
            {
                caster.Knockback = null;
                var dest = Simulation.SlidePath(sim.Nav, caster.Position, dir, StepDistance);
                caster.Position = dest;
                sim.SettleUnit(caster);
            }

            float maxReach = SlashRadius + Simulation.HullRadius;
            float minDot = MathF.Cos(SlashAngle * MathF.PI / 360f);
            float rawDmg = RawSlashDamage(caster, ammo);
            int level = EffectiveCombatLevel(caster);
            bool masteryBurst = LeiHengTalents.HasTremorScorchMastery(caster);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > maxReach) continue;
                if (SlashAngle < 360f && dist > 1e-4f && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f)
                    continue;

                var def = sim.ResolveDefense(enemy, level, dir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    LeiHengD.TryDealUnbreakableChip(sim, caster, enemy, rawDmg, ammo);
                    continue;
                }

                float preHitHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);

                if (ammo != LeiHengAmmoKind.None)
                {
                    int burn = ammo == LeiHengAmmoKind.Savage ? SavageBurnStacks : BurnStacks;
                    d?.ApplyBurn(sim, caster, enemy, burn);

                    if (KnockbackDistance > 0f && KnockbackDuration > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHitHp, dealt))
                        sim.ApplyKnockback(enemy, caster, dir, KnockbackDistance, KnockbackDuration, source: this);

                    if (ammo == LeiHengAmmoKind.Savage && sim.IsAuthority && enemy.IsAlive && SavageMrShredDuration > 0f)
                    {
                        var shred = sim.ApplyModifier<LeiHengMrShredModifier>(enemy, caster, SavageMrShredDuration);
                        if (shred != null)
                        {
                            shred.ShredAmount = SavageMrShred;
                            shred.TotalDuration = SavageMrShredDuration;
                            shred.Remaining = Math.Max(shred.Remaining, SavageMrShredDuration);
                        }
                    }
                }

                if (masteryBurst && enemy.IsAlive)
                    d?.TriggerTremorBurst(sim, caster, enemy, isScorch: ammo == LeiHengAmmoKind.Savage);
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this)
                sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => LastExecutedAmmo != LeiHengAmmoKind.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)LastExecutedAmmo);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawAmmo = r.ReadByte();
            if (rawAmmo > (byte)LeiHengAmmoKind.Savage)
                throw new InvalidDataException("Bad LeiHengQRecast snapshot state.");
            LastExecutedAmmo = (LeiHengAmmoKind)rawAmmo;
        }

        internal override void ResetSnapshotState()
        {
            LastExecutedAmmo = LeiHengAmmoKind.None;
        }
    }
}
