using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen D passive (li_shuwen_d_passive): standing still enters Meditation, restoring Health per second
    /// with a Yin-Yang aura, and every damage tick dealt shreds 1 STR/AGI/INT and 0.5% Magic Resistance on the target.
    /// With <see cref="LiShuwenTalents.LethalShadow"/> (Red #1), Meditation HP regen is replaced by 2 Attack-Move blinks
    /// that refresh whenever a skill lands.
    /// </summary>
    public sealed class LiShuwenD : Ability, IAttackMoveBlinkAbility
    {
        public const string Name = "li_shuwen_d_passive";

        public float StandDelay { get; private set; } = 0.5f;
        public float HealPerSecond { get; private set; } = 50f;
        public float ShredStatPerTick { get; private set; } = 1f;
        public float ShredMagicResistPerTick { get; private set; } = 0.005f;
        public float ShredDuration { get; private set; } = 10f;
        public int ShredMaxStacks { get; private set; } = 50;
        public int RedBlinkMaxCharges { get; private set; } = 2;
        public float RedBlinkRange { get; private set; } = 500f;
        public float Red2MeditationCdPerSecond { get; private set; } = 0.5f;
        public float Red2ShredStatPerTick { get; private set; } = 1.5f;
        public float Red2ShredMagicResistPerTick { get; private set; } = 0.01f;
        public int Red2MultiHitTicks { get; private set; } = 3;

        public float EffectiveShredStatPerTick(Unit caster) =>
            LiShuwenTalents.HasGrandmasterFlow(caster) ? Red2ShredStatPerTick : ShredStatPerTick;

        public float EffectiveShredMagicResistPerTick(Unit caster) =>
            LiShuwenTalents.HasGrandmasterFlow(caster) ? Red2ShredMagicResistPerTick : ShredMagicResistPerTick;

        public float StillTime { get; private set; }
        public bool IsMeditating { get; private set; }
        public bool HasLastPosition { get; private set; }
        public Vector2 LastPosition { get; private set; }
        public int BlinkCharges { get; private set; }

        public override bool IsPassive => true;

        public bool HasBlinkReady(Unit caster) =>
            caster != null && caster.IsAlive && !caster.ArePassivesDisabled
            && LiShuwenTalents.HasLethalShadow(caster) && BlinkCharges > 0;

        public override (int current, int max) SlotCounter(Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) ? (BlinkCharges, RedBlinkMaxCharges) : (0, 0);

        public static LiShuwenD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new LiShuwenD
            {
                StandDelay = Math.Max(0f, Kv1.Float(values, "stand_delay", 0.5f)),
                HealPerSecond = Math.Max(0f, Kv1.Float(values, "heal_per_second", 50f)),
                ShredStatPerTick = Math.Max(0f, Kv1.Float(values, "shred_stat_per_tick", 1f)),
                ShredMagicResistPerTick = Math.Max(0f, Kv1.Float(values, "shred_mr_percent_per_tick", 0.5f)) / 100f,
                ShredDuration = Math.Max(0.1f, Kv1.Float(values, "shred_duration", 10f)),
                ShredMaxStacks = Math.Max(1, (int)Kv1.Float(values, "shred_max_stacks", 50f)),
                RedBlinkMaxCharges = Math.Max(1, (int)Kv1.Float(values, "red_blink_charges", 2f)),
                RedBlinkRange = Math.Max(50f, Kv1.Float(values, "red_blink_range", 500f)),
                Red2MeditationCdPerSecond = Math.Max(0f, Kv1.Float(values, "red2_meditation_cd_per_second", 0.5f)),
                Red2ShredStatPerTick = Math.Max(0f, Kv1.Float(values, "red2_shred_stat_per_tick", 1.5f)),
                Red2ShredMagicResistPerTick = Math.Max(0f, Kv1.Float(values, "red2_shred_mr_percent_per_tick", 1.0f)) / 100f,
                Red2MultiHitTicks = Math.Max(1, (int)Kv1.Float(values, "red2_multi_hit_ticks", 3f)),
            };
        }

        public static LiShuwenD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 5 && unit.Abilities[5] is LiShuwenD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenD found) return found;
            return null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal void SyncTalents(Unit caster)
        {
            if (LiShuwenTalents.HasLethalShadow(caster))
            {
                StillTime = 0f;
                IsMeditating = false;
                BlinkCharges = RedBlinkMaxCharges;
            }
            else
            {
                BlinkCharges = 0;
            }
        }

        internal void GrantRedBlink(Unit caster)
        {
            if (LiShuwenTalents.HasLethalShadow(caster) && BlinkCharges < RedBlinkMaxCharges)
                BlinkCharges++;
        }

        bool IAttackMoveBlinkAbility.TryAttackMoveBlink(Simulation sim, Unit caster, Vector2 point) =>
            TryRedBlink(sim, caster, point);

        internal bool TryRedBlink(Simulation sim, Unit caster, Vector2 point)
        {
            if (!HasBlinkReady(caster) || !Simulation.TryDirection(caster.Position, point, out var direction, out double distance))
                return false;
            caster.Knockback = null;
            sim.DisplaceUnit(caster);
            sim.RecordBlink(caster, caster.Position);
            var dest = caster.Position + direction * (float)Math.Min(distance, RedBlinkRange);
            caster.Position = sim.FindClearSpace(caster, sim.ClampBlink(caster.Position, dest));
            caster.MoveTarget = null;
            Simulation.Face(caster, direction, instant: true);
            BlinkCharges = Math.Max(0, BlinkCharges - 1);
            return true;
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (!sim.IsAuthority || owner == null || target == null || target == owner || target.Team == owner.Team
                || !target.IsAlive || !(damage > 0f) || owner.ArePassivesDisabled)
                return;
            float statPerTick = EffectiveShredStatPerTick(owner);
            float mrPerTick = EffectiveShredMagicResistPerTick(owner);
            if (statPerTick <= 0f && mrPerTick <= 0f) return;

            var mod = LiShuwenShredModifier.Of(target);
            if (mod == null)
            {
                target.modifiers.Add(new LiShuwenShredModifier
                {
                    Parent = target,
                    Caster = owner,
                    Remaining = ShredDuration,
                    TotalDuration = ShredDuration,
                    Stacks = 1,
                    MaxStacks = ShredMaxStacks,
                    StatReductionPerStack = statPerTick,
                    MagicResistReductionPerStack = mrPerTick,
                });
                return;
            }
            mod.Caster = owner;
            mod.Remaining = Math.Max(mod.Remaining, ShredDuration);
            mod.TotalDuration = Math.Max(mod.TotalDuration, ShredDuration);
            mod.MaxStacks = Math.Max(mod.MaxStacks, ShredMaxStacks);
            mod.StatReductionPerStack = statPerTick;
            mod.MagicResistReductionPerStack = mrPerTick;
            if (mod.Stacks < mod.MaxStacks) mod.Stacks++;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearState();
                return;
            }

            if (LiShuwenTalents.HasLethalShadow(caster))
            {
                StillTime = 0f;
                IsMeditating = false;
                LastPosition = caster.Position;
                HasLastPosition = true;
                return;
            }

            bool moved = HasLastPosition && Vector2.DistanceSquared(caster.Position, LastPosition) > 1e-2f;
            LastPosition = caster.Position;
            HasLastPosition = true;

            bool canMeditate = !caster.ArePassivesDisabled
                && !caster.IsStunned
                && caster.Dash == null
                && caster.Knockback == null
                && caster.Casting == null
                && !caster.MoveTarget.HasValue
                && !caster.HasPendingCast
                && !caster.HasPendingItem
                && caster.AttackSwingRemaining <= 0f
                && caster.AttackWardId < 0
                && !caster.HasActionBlocker
                && !moved;

            if (!canMeditate)
            {
                StillTime = 0f;
                IsMeditating = false;
                return;
            }

            if (!IsMeditating)
            {
                StillTime += dt;
                if (StillTime >= StandDelay - 1e-4f)
                {
                    StillTime = StandDelay;
                    IsMeditating = true;
                }
            }

            if (IsMeditating)
            {
                if (sim.IsAuthority && HealPerSecond > 0f)
                    sim.Heal(caster, HealPerSecond * dt);
                if (LiShuwenTalents.HasGrandmasterFlow(caster) && Red2MeditationCdPerSecond > 0f && cdDt > 0f)
                {
                    float cdStep = Red2MeditationCdPerSecond * cdDt;
                    for (int i = 0; i < caster.abilities.Count; i++)
                    {
                        var ab = caster.abilities[i];
                        if (!ab.IsCombo && !ab.IsPassive && ab.CooldownRemaining > 0f)
                            ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - cdStep);
                    }
                }
            }
        }

        void ClearState()
        {
            StillTime = 0f;
            IsMeditating = false;
            HasLastPosition = false;
            LastPosition = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            StillTime = 0f;
            IsMeditating = false;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearState();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearState();
            BlinkCharges = LiShuwenTalents.HasLethalShadow(caster) ? RedBlinkMaxCharges : 0;
        }

        internal override void ResetSnapshotState()
        {
            ClearState();
            BlinkCharges = 0;
        }

        internal override bool HasSnapshotState => StillTime > 0f || IsMeditating || HasLastPosition || BlinkCharges > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StillTime);
            w.Write(IsMeditating);
            w.Write(HasLastPosition);
            w.Write(LastPosition.X);
            w.Write(LastPosition.Y);
            w.Write((byte)Math.Clamp(BlinkCharges, 0, 255));
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StillTime = r.ReadSingle();
            IsMeditating = r.ReadBoolean();
            HasLastPosition = r.ReadBoolean();
            float px = r.ReadSingle(), py = r.ReadSingle();
            BlinkCharges = r.ReadByte();
            if (!(StillTime >= 0f && StillTime <= 60f) || !float.IsFinite(px) || !float.IsFinite(py) || BlinkCharges > 32)
                throw new InvalidDataException("Bad LiShuwenD state.");
            LastPosition = new Vector2(px, py);
        }
    }

    /// <summary>
    /// Stacking debuff applied by <see cref="LiShuwenD"/> on every damage tick dealt:
    /// reduces Strength, Agility, Intelligence by 1 and Magic Resistance by 0.5% per stack.
    /// </summary>
    public sealed class LiShuwenShredModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 50;
        public float StatReductionPerStack { get; internal set; } = 1f;
        public float MagicResistReductionPerStack { get; internal set; } = 0.005f;
        public float TotalDuration { get; internal set; } = 10f;

        public float TotalStatReduction => Stacks * StatReductionPerStack;
        public float TotalMagicResistReduction => Stacks * MagicResistReductionPerStack;

        public override float StrengthBonus => -TotalStatReduction;
        public override float AgilityBonus => -TotalStatReduction;
        public override float IntelligenceBonus => -TotalStatReduction;
        public override float MagicResistanceBonus => -TotalMagicResistReduction;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static LiShuwenShredModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenShredModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(StatReductionPerStack);
            w.Write(MagicResistReductionPerStack);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            StatReductionPerStack = r.ReadSingle();
            MagicResistReductionPerStack = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (Stacks < 0 || Stacks > 200 || MaxStacks <= 0 || MaxStacks > 200
                || !(StatReductionPerStack >= 0f && StatReductionPerStack <= 100f)
                || !(MagicResistReductionPerStack >= 0f && MagicResistReductionPerStack <= 1f)
                || !(TotalDuration > 0f && TotalDuration <= 120f))
                throw new InvalidDataException("Bad LiShuwenShred modifier.");
        }
    }
}
