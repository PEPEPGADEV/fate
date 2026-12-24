using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LeiHengEStage : byte
    {
        None = 0,
        AfterHit1 = 1,
        Hit3Coil = 2,
    }

    /// <summary>
    /// Lei Heng E (lei_heng_e — Blasting Shatterslash [爆碎斬]):
    /// Steerable 0.42 s ignition crouch windup into a committed 3-hit advancing slash combo.
    /// Each slash spends up to 1 loaded round for bonus blast damage and Burn stacks, and applies Tremor.
    /// Hit 3 coils for 0.34 s before an LVL 3 upward propellant cleave that knocks targets airborne
    /// and detonates Tremor Burst (entangling Tremor - Scorch with Tiantui Star's Blade).
    /// </summary>
    public sealed class LeiHengE : Ability
    {
        public const string Name = "lei_heng_e";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;

        public int CombatLevel { get; set; } = 2;
        public int Hit3CombatLevel { get; private set; } = 3;
        public float Hit1Step { get; private set; } = 180f;
        public float Hit2Step { get; private set; } = 180f;
        public float Hit3Step { get; private set; } = 260f;
        public float SlashRadius { get; private set; } = 270f;
        public float SlashAngle { get; private set; } = 190f;
        public float Hit1Interval { get; private set; } = 0.24f;
        public float Hit3Coil { get; private set; } = 0.34f;
        public float Hit1Multiplier { get; private set; } = 0.76f;
        public float Hit2Multiplier { get; private set; } = 0.85f;
        public float Hit3Multiplier { get; private set; } = 1.30f;
        public float BlastBonusPerHit { get; private set; } = 0.27f;
        public float SavageBonusPerHit { get; private set; } = 0.45f;
        public float Hit1KnockbackDistance { get; private set; } = 120f;
        public float Hit1KnockbackDuration { get; private set; } = 0.13f;
        public float Hit2KnockbackDistance { get; private set; } = 130f;
        public float Hit2KnockbackDuration { get; private set; } = 0.14f;
        public float Hit3KnockbackDistance { get; private set; } = 130f;
        public float Hit3KnockupDuration { get; private set; } = 0.38f;
        public float Hit3KnockupHeight { get; private set; } = 140f;
        public int BurnPerBlast { get; private set; } = 2;
        public int SavageBurnPerBlast { get; private set; } = 4;
        public int TremorPerHit { get; private set; } = 1;

        public LeiHengEStage Stage { get; private set; } = LeiHengEStage.None;
        public float StageRemaining { get; private set; }
        public Vector2 AimDirection { get; private set; }
        public Vector2 SlashDirection { get; private set; }

        public static LeiHengE Of(Unit unit) => unit?.FindAbility<LeiHengE>();

        public static LeiHengE FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengE
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.42f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 15.0f),
                Hit3CombatLevel = Math.Max(1, (int)Kv1.Float(v, "hit3_combat_level", 3f)),
                Hit1Step = Kv1.Float(v, "hit1_step", 180f),
                Hit2Step = Kv1.Float(v, "hit2_step", 180f),
                Hit3Step = Kv1.Float(v, "hit3_step", 260f),
                SlashRadius = Kv1.Float(v, "slash_radius", 270f),
                SlashAngle = Kv1.Float(v, "slash_angle", 190f),
                Hit1Interval = Kv1.Float(v, "hit1_interval", 0.24f),
                Hit3Coil = Kv1.Float(v, "hit3_coil", 0.34f),
                Hit1Multiplier = Kv1.Float(v, "hit1_multiplier", 0.76f),
                Hit2Multiplier = Kv1.Float(v, "hit2_multiplier", 0.85f),
                Hit3Multiplier = Kv1.Float(v, "hit3_multiplier", 1.30f),
                BlastBonusPerHit = Kv1.Float(v, "blast_bonus_per_hit", 0.27f),
                SavageBonusPerHit = Kv1.Float(v, "savage_bonus_per_hit", 0.45f),
                Hit1KnockbackDistance = Math.Max(0f, Kv1.Float(v, "hit1_knockback_distance", 120f)),
                Hit1KnockbackDuration = Math.Max(0f, Kv1.Float(v, "hit1_knockback_duration", 0.13f)),
                Hit2KnockbackDistance = Math.Max(0f, Kv1.Float(v, "hit2_knockback_distance", 130f)),
                Hit2KnockbackDuration = Math.Max(0f, Kv1.Float(v, "hit2_knockback_duration", 0.14f)),
                Hit3KnockbackDistance = Math.Max(0f, Kv1.Float(v, "hit3_knockback_distance", 130f)),
                Hit3KnockupDuration = Kv1.Float(v, "hit3_knockup_duration", 0.38f),
                Hit3KnockupHeight = Kv1.Float(v, "hit3_knockup_height", 140f),
                BurnPerBlast = Math.Max(0, (int)Kv1.Float(v, "burn_per_blast", 2f)),
                SavageBurnPerBlast = Math.Max(0, (int)Kv1.Float(v, "savage_burn_per_blast", 4f)),
                TremorPerHit = Math.Max(0, (int)Kv1.Float(v, "tremor_per_hit", 1f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;

        public int Hits12Level(Unit caster) =>
            Simulation.BoostCombatLevel(caster, CombatLevel);

        public int EffectiveHit3Level(Unit caster) =>
            Simulation.BoostCombatLevel(caster, Hit3CombatLevel);

        public override int EffectiveCombatLevel(Unit caster) => Hits12Level(caster);
        int slashLevel = -1;
        internal override int HitLevel(Unit caster) => slashLevel >= 0 ? slashLevel : EffectiveCombatLevel(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Hit1Step + Hit2Step + Hit3Step + SlashRadius;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        internal override bool CancelsOnMoveOrOtherCast => false;
        internal override bool BlocksActions(Unit caster) => Stage != LeiHengEStage.None;
        internal override bool IgnoresStunDuringCast(Unit caster) => LeiHengShinModifier.Of(caster) != null;
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage != LeiHengEStage.None && LeiHengShinModifier.Of(caster) != null;

        protected internal override bool CanCast(Simulation sim, Unit caster) => Stage == LeiHengEStage.None;

        public float BlastBonus(LeiHengAmmoKind ammo) =>
            ammo == LeiHengAmmoKind.Savage ? SavageBonusPerHit
            : ammo == LeiHengAmmoKind.Tigermark ? BlastBonusPerHit
            : 0f;

        int BurnStacksFor(LeiHengAmmoKind ammo) =>
            ammo == LeiHengAmmoKind.Savage ? SavageBurnPerBlast
            : ammo == LeiHengAmmoKind.Tigermark ? BurnPerBlast
            : 0;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            AimDirection = dir;
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            AimDirection = dir;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            SlashDirection = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            AimDirection = SlashDirection;
            Simulation.Face(caster, SlashDirection, instant: true);

            Stage = LeiHengEStage.AfterHit1;
            StageRemaining = Hit1Interval;
            PerformSlash(sim, caster, Hit1Step, Hit1Multiplier, CombatLevel, slashIndex: 1, isFinisher: false);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage == LeiHengEStage.None) return false;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                CancelSequence();
                return false;
            }

            Simulation.Face(caster, Simulation.SafeForwardOr(SlashDirection, caster.Facing), instant: true);
            StageRemaining -= dt;
            if (StageRemaining > 1e-4f) return true;

            if (Stage == LeiHengEStage.AfterHit1)
            {
                Stage = LeiHengEStage.Hit3Coil;
                StageRemaining = Hit3Coil;
                PerformSlash(sim, caster, Hit2Step, Hit2Multiplier, CombatLevel, slashIndex: 2, isFinisher: false);
                return true;
            }

            PerformSlash(sim, caster, Hit3Step, Hit3Multiplier, Hit3CombatLevel, slashIndex: 3, isFinisher: true);
            CancelSequence();
            return true;
        }

        void PerformSlash(Simulation sim, Unit caster, float stepDist, float damageMult, int baseLevel, int slashIndex, bool isFinisher)
        {
            var dir = Simulation.SafeForwardOr(SlashDirection, caster.Facing);
            SlashDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            int prevSlashLevel = slashLevel;
            int attackLevel = slashLevel = Simulation.BoostCombatLevel(caster, baseLevel, out int clampDelta);
            try
            {
                LeiHengSlashDashBase.StepForwardMelee(sim, caster, dir, stepDist, attackLevel: attackLevel, attackLevelClampDelta: clampDelta);

                var d = LeiHengD.Of(caster);
                d?.TriggerBladeDeflection(sim, caster, dir, SlashRadius, SlashAngle);
                var ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                    position: caster.Position, secondaryId: LeiHengSlashDashBase.EncodeSlashCue(slashIndex, ammo));

                float rawDmg = LeiHengD.AttackPower(caster) * (damageMult + BlastBonus(ammo));
                int burnStacks = BurnStacksFor(ammo);
                float maxReach = SlashRadius + Simulation.HullRadius;
                float minDot = MathF.Cos(SlashAngle * MathF.PI / 360f);
                float kbDist = isFinisher ? Hit3KnockbackDistance : slashIndex == 2 ? Hit2KnockbackDistance : Hit1KnockbackDistance;
                float kbDur = isFinisher ? Hit3KnockupDuration : slashIndex == 2 ? Hit2KnockbackDuration : Hit1KnockbackDuration;
                float kbHeight = isFinisher ? Hit3KnockupHeight : 0f;

                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var enemy = units[i];
                    if (!sim.CanHitEnemy(caster, enemy)) continue;
                    var seen = sim.SeenPosition(caster, enemy);
                    var toEnemy = seen - caster.Position;
                    float dist = toEnemy.Length();
                    if (dist > maxReach) continue;
                    if (dist > 1e-4f && Vector2.Dot(dir, toEnemy) < dist * minDot - 1e-6f) continue;

                    var travel = dist > 1e-4f ? toEnemy : dir;
                    var def = sim.ResolveDefense(enemy, attackLevel, travel, caster.Position, canParry: false, out _, seen,
                        blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;

                    float preHitHp = enemy.Health;
                    float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                    if (sim.WasHitCountered(caster, enemy, dealt)) continue;

                    if (enemy.IsAlive)
                    {
                        d?.AddTremor(sim, caster, enemy, TremorPerHit);
                        if (burnStacks > 0)
                            d?.ApplyBurn(sim, caster, enemy, burnStacks);
                    }
                    if ((kbDist > 0f || kbHeight > 0f) && kbDur > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHitHp, dealt))
                        sim.ApplyKnockback(enemy, caster, dir, kbDist, kbDur, height: kbHeight, source: this);
                    if (isFinisher && enemy.IsAlive)
                        d?.TriggerTremorBurst(sim, caster, enemy, isScorch: false);
                }
            }
            finally { slashLevel = prevSlashLevel; }
        }

        void CancelSequence()
        {
            Stage = LeiHengEStage.None;
            StageRemaining = 0f;
        }

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster))
                CancelSequence();
        }
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelSequence();
        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
            CancelSequence();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelSequence();
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            Stage != LeiHengEStage.None || StageRemaining != 0f
            || AimDirection != default || SlashDirection != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(AimDirection.X);
            w.Write(AimDirection.Y);
            w.Write(SlashDirection.X);
            w.Write(SlashDirection.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle();
            var aim = new Vector2(r.ReadSingle(), r.ReadSingle());
            var slash = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (stageByte > (byte)LeiHengEStage.Hit3Coil
                || !(StageRemaining >= 0f && StageRemaining <= 10f)
                || !Simulation.IsFinite(aim)
                || !Simulation.IsFinite(slash))
                throw new InvalidDataException("Bad LeiHengE snapshot state.");

            Stage = (LeiHengEStage)stageByte;
            AimDirection = aim.LengthSquared() > 1e-6f ? Vector2.Normalize(aim) : default;
            SlashDirection = slash.LengthSquared() > 1e-6f ? Vector2.Normalize(slash) : default;
        }

        internal override void ResetSnapshotState()
        {
            Stage = LeiHengEStage.None;
            StageRemaining = 0f;
            AimDirection = default;
            SlashDirection = default;
        }
    }
}
