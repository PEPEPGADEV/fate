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
    /// Lei Heng E (lei_heng_e — Triple Slash - Blast [爆]):
    /// Steerable 0.42 s ignition crouch windup into a committed 3-hit advancing slash combo.
    /// Each slash spends up to 1 loaded round for bonus blast damage and Burn stacks, applies Tremor,
    /// and triggers Unbreakable chip if blocked while Unbreakable is active.
    /// Hit 3 coils for 0.22 s before an LVL 2 upward propellant cleave that knocks targets airborne
    /// and detonates Tremor Burst (or Tremor - Scorch with a Savage round).
    /// </summary>
    public sealed class LeiHengE : Ability
    {
        public const string Name = "lei_heng_e";
        const float MeleeStandOff = 64f;
        const float BodyBlockHalfWidth = 135f;
        const float Hit3KnockupPush = 60f;

        public int CombatLevel { get; set; } = 1;
        public int Hit3CombatLevel { get; private set; } = 2;
        public float Hit1Step { get; private set; } = 180f;
        public float Hit2Step { get; private set; } = 180f;
        public float Hit3Step { get; private set; } = 260f;
        public float SlashRadius { get; private set; } = 270f;
        public float SlashAngle { get; private set; } = 190f;
        public float Hit1Interval { get; private set; } = 0.24f;
        public float Hit3Coil { get; private set; } = 0.34f;
        public float Hit1Multiplier { get; private set; } = 1.35f;
        public float Hit2Multiplier { get; private set; } = 1.45f;
        public float Hit3Multiplier { get; private set; } = 2.40f;
        public float BlastBonusPerHit { get; private set; } = 0.55f;
        public float SavageBonusPerHit { get; private set; } = 0.95f;
        public float Hit3KnockupDuration { get; private set; } = 0.38f;
        public float Hit3KnockupHeight { get; private set; } = 140f;
        public int BurnPerBlast { get; private set; } = 2;
        public int SavageBurnPerBlast { get; private set; } = 3;
        public int TremorPerHit { get; private set; } = 1;

        public LeiHengEStage Stage { get; private set; } = LeiHengEStage.None;
        public float StageRemaining { get; private set; }
        public Vector2 AimDirection { get; private set; }
        public Vector2 SlashDirection { get; private set; }
        public long LastHitStepTick { get; private set; } = -1;
        public LeiHengAmmoKind LastHitAmmo { get; private set; }
        public int LastSlashIndex { get; private set; }

        public static LeiHengE Of(Unit unit) => unit?.FindAbility<LeiHengE>();

        public static LeiHengE FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengE
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.42f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 12.5f),
                Hit3CombatLevel = Math.Max(1, (int)Kv1.Float(v, "hit3_combat_level", 2f)),
                Hit1Step = Kv1.Float(v, "hit1_step", 180f),
                Hit2Step = Kv1.Float(v, "hit2_step", 180f),
                Hit3Step = Kv1.Float(v, "hit3_step", 260f),
                SlashRadius = Kv1.Float(v, "slash_radius", 270f),
                SlashAngle = Kv1.Float(v, "slash_angle", 190f),
                Hit1Interval = Kv1.Float(v, "hit1_interval", 0.24f),
                Hit3Coil = Kv1.Float(v, "hit3_coil", 0.34f),
                Hit1Multiplier = Kv1.Float(v, "hit1_multiplier", 1.35f),
                Hit2Multiplier = Kv1.Float(v, "hit2_multiplier", 1.45f),
                Hit3Multiplier = Kv1.Float(v, "hit3_multiplier", 2.40f),
                BlastBonusPerHit = Kv1.Float(v, "blast_bonus_per_hit", 0.55f),
                SavageBonusPerHit = Kv1.Float(v, "savage_bonus_per_hit", 0.95f),
                Hit3KnockupDuration = Kv1.Float(v, "hit3_knockup_duration", 0.38f),
                Hit3KnockupHeight = Kv1.Float(v, "hit3_knockup_height", 140f),
                BurnPerBlast = Math.Max(0, (int)Kv1.Float(v, "burn_per_blast", 2f)),
                SavageBurnPerBlast = Math.Max(0, (int)Kv1.Float(v, "savage_burn_per_blast", 3f)),
                TremorPerHit = Math.Max(0, (int)Kv1.Float(v, "tremor_per_hit", 1f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;

        public int Hits12Level(Unit caster) =>
            Simulation.BoostCombatLevel(caster, CombatLevel + (LeiHengTalents.HasPerfectedFlurry(caster) ? 1 : 0));

        public int EffectiveHit3Level(Unit caster) =>
            Simulation.BoostCombatLevel(caster, Hit3CombatLevel);

        public override int EffectiveCombatLevel(Unit caster) => Hits12Level(caster);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => Hit1Step + Hit2Step + Hit3Step + SlashRadius;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        internal override bool CancelsOnMoveOrOtherCast => false;
        internal override bool BlocksActions(Unit caster) => Stage != LeiHengEStage.None;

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

            PerformSlash(sim, caster, Hit1Step, Hit1Multiplier, Hits12Level(caster), slashIndex: 1, isFinisher: false);
            Stage = LeiHengEStage.AfterHit1;
            StageRemaining = Hit1Interval;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage == LeiHengEStage.None) return false;
            if (!caster.IsAlive || caster.IsStunned)
            {
                CancelSequence();
                return false;
            }

            Simulation.Face(caster, Simulation.SafeForwardOr(SlashDirection, caster.Facing), instant: true);
            StageRemaining -= dt;
            if (StageRemaining > 1e-4f) return true;

            if (Stage == LeiHengEStage.AfterHit1)
            {
                LastHitStepTick = sim.Tick;
                PerformSlash(sim, caster, Hit2Step, Hit2Multiplier, Hits12Level(caster), slashIndex: 2, isFinisher: false);
                Stage = LeiHengEStage.Hit3Coil;
                StageRemaining = Hit3Coil;
                return true;
            }

            LastHitStepTick = sim.Tick;
            PerformSlash(sim, caster, Hit3Step, Hit3Multiplier, EffectiveHit3Level(caster), slashIndex: 3, isFinisher: true);
            CancelSequence();
            return true;
        }

        void PerformSlash(Simulation sim, Unit caster, float stepDist, float damageMult, int attackLevel, int slashIndex, bool isFinisher)
        {
            var dir = Simulation.SafeForwardOr(SlashDirection, caster.Facing);
            SlashDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            StepForward(sim, caster, dir, stepDist);

            var d = LeiHengD.Of(caster);
            var ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            LastHitAmmo = ammo;
            LastSlashIndex = slashIndex;

            float rawDmg = LeiHengD.AttackPower(caster) * (damageMult + BlastBonus(ammo));
            int burnStacks = BurnStacksFor(ammo);
            float minDot = MathF.Cos(SlashAngle * MathF.PI / 360f);
            bool damagedHero = false;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var toEnemy = seen - caster.Position;
                float dist = toEnemy.Length();
                if (dist > SlashRadius) continue;
                if (dist > 1e-4f && Vector2.Dot(dir, toEnemy) < dist * minDot - 1e-6f) continue;

                var travel = dist > 1e-4f ? toEnemy : dir;
                var def = sim.ResolveDefense(enemy, attackLevel, travel, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    LeiHengD.TryDealUnbreakableChip(sim, caster, enemy, rawDmg, ammo);
                    continue;
                }

                float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                bool hitLanded = sim.IsAuthority
                    ? dealt > 0f
                    : (sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true) > 0f && sim.CanAffect(caster, enemy, isDirect: true));
                if (hitLanded && enemy.Kind == UnitKind.Hero)
                    damagedHero = true;

                if (enemy.IsAlive)
                {
                    d?.AddTremor(sim, caster, enemy, TremorPerHit);
                    if (burnStacks > 0)
                        d?.ApplyBurn(sim, caster, enemy, burnStacks);
                    if (isFinisher)
                    {
                        sim.ApplyKnockback(enemy, caster, dir, Hit3KnockupPush, Hit3KnockupDuration,
                            height: Hit3KnockupHeight, source: this);
                        d?.TriggerTremorBurst(sim, caster, enemy, isScorch: ammo == LeiHengAmmoKind.Savage);
                    }
                }
            }

            if (isFinisher && damagedHero && LeiHengTalents.HasPerfectedFlurry(caster))
                d?.RefundAmmo(caster, 1, upgradeToSavage: ammo == LeiHengAmmoKind.Savage);
        }

        static void StepForward(Simulation sim, Unit caster, Vector2 dir, float stepDistance)
        {
            caster.MoveTarget = null;
            caster.Knockback = null;
            if (stepDistance <= 1e-4f) return;

            float allowedStep = stepDistance;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleToTeam(u, caster.Team)) continue;
                var rel = u.Position - caster.Position;
                float along = Vector2.Dot(rel, dir);
                if (along <= 0f) continue;
                float perp = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                if (perp <= BodyBlockHalfWidth)
                    allowedStep = Math.Min(allowedStep, Math.Max(0f, along - MeleeStandOff));
            }
            if (allowedStep <= 1e-4f) return;

            var origin = caster.Position;
            var moved = Simulation.SlidePath(sim.Nav, origin, dir, allowedStep);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte startZone = sim.Nav.ZoneId(origin.X, origin.Y);
                ushort startComp = sim.Nav.ComponentId(origin.X, origin.Y);
                moved = sim.Nav.SettleDashPosition(moved, origin, startZone, startComp);
            }
            caster.Position = sim.FindClearSpace(caster, moved);
        }

        void CancelSequence()
        {
            Stage = LeiHengEStage.None;
            StageRemaining = 0f;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => CancelSequence();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelSequence();
        internal override void CancelActive(Simulation sim, Unit caster) => CancelSequence();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelSequence();
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            Stage != LeiHengEStage.None || StageRemaining != 0f
            || AimDirection != default || SlashDirection != default
            || LastHitStepTick >= 0 || LastHitAmmo != LeiHengAmmoKind.None || LastSlashIndex != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageRemaining);
            w.Write(AimDirection.X);
            w.Write(AimDirection.Y);
            w.Write(SlashDirection.X);
            w.Write(SlashDirection.Y);
            w.Write(LastHitStepTick);
            w.Write((byte)LastHitAmmo);
            w.Write((byte)LastSlashIndex);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle();
            var aim = new Vector2(r.ReadSingle(), r.ReadSingle());
            var slash = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastHitStepTick = r.ReadInt64();
            byte ammoByte = r.ReadByte();
            byte slashIdx = r.ReadByte();

            if (stageByte > (byte)LeiHengEStage.Hit3Coil
                || !(StageRemaining >= 0f && StageRemaining <= 10f)
                || !Simulation.IsFinite(aim)
                || !Simulation.IsFinite(slash)
                || LastHitStepTick < -1 || LastHitStepTick > sim.Tick
                || ammoByte > (byte)LeiHengAmmoKind.Savage
                || slashIdx > 3)
                throw new InvalidDataException("Bad LeiHengE snapshot state.");

            Stage = (LeiHengEStage)stageByte;
            AimDirection = aim.LengthSquared() > 1e-6f ? Vector2.Normalize(aim) : default;
            SlashDirection = slash.LengthSquared() > 1e-6f ? Vector2.Normalize(slash) : default;
            LastHitAmmo = (LeiHengAmmoKind)ammoByte;
            LastSlashIndex = slashIdx;
        }

        internal override void ResetSnapshotState()
        {
            Stage = LeiHengEStage.None;
            StageRemaining = 0f;
            AimDirection = default;
            SlashDirection = default;
            LastHitStepTick = -1;
            LastHitAmmo = LeiHengAmmoKind.None;
            LastSlashIndex = 0;
        }
    }
}
