using System;
using System.IO;

namespace Fbt.Core
{
    public enum VespaShinPhase : byte
    {
        Charging = 0,
        ShinActive = 1,
        DualMang = 2,
    }

    /// <summary>
    /// Vespa D passive (vespa_d_passive): Tremor / Tremor Burst plus the Shin (心) and Mang (望)
    /// resource cycle (0..1000 charge from damage dealt and taken -> Shin + 1 Mang -> drain by
    /// hits (-50) and damage taken (1:1) -> Dual Mang -> 8s out of combat drops 2nd Mang and
    /// immediately restores full 1000 Shin + Shin effect).
    /// </summary>
    public sealed class VespaD : Ability
    {
        public const string Name = "vespa_d_passive";

        public float TremorDuration { get; private set; }
        public int MaxTremorStacks { get; private set; }
        public float StunPerStack { get; private set; }
        public float ShinMax { get; private set; } = 1000f;
        public float ShinHitDrain { get; private set; } = 50f;
        public float ShinDamageReductionPercent { get; private set; } = 10f;
        public float ShinMoveSpeedBonus { get; private set; } = 50f;
        public int ShinShieldLevelBonus { get; private set; } = 1;
        public float MangAgilityPerStack { get; private set; } = 10f;
        public float DualMangOutOfCombatTime { get; private set; } = 8f;

        public VespaShinPhase ShinPhase { get; private set; } = VespaShinPhase.Charging;
        public float ShinCharge { get; private set; }
        public int MangStacks { get; private set; }
        public float OutOfCombatTime { get; private set; }
        public long LastBurstTick { get; private set; } = -1;
        public int LastBurstTargetId { get; private set; } = -1;

        public override bool IsPassive => true;
        public float DualMangDecayRemaining => ShinPhase == VespaShinPhase.DualMang
            ? Math.Max(0f, DualMangOutOfCombatTime - OutOfCombatTime)
            : 0f;

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            var style = ShinPhase == VespaShinPhase.ShinActive
                ? ResourceBarStyle.ShinActive
                : ResourceBarStyle.Shin;
            state = new ResourceBarState(style, ShinCharge, 0f, ShinMax, stepTick: 200f);
            return true;
        }

        public static VespaD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 5 && unit.Abilities[5] is VespaD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaD found) return found;
            return null;
        }

        public static VespaD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new VespaD
            {
                TremorDuration = Kv1.Float(values, "tremor_duration", 9f),
                MaxTremorStacks = Math.Max(1, (int)Kv1.Float(values, "max_tremor_stacks", 10f)),
                StunPerStack = Kv1.Float(values, "stun_per_stack", 0.2f),
                ShinMax = Math.Max(1f, Kv1.Float(values, "shin_max", 1000f)),
                ShinHitDrain = Math.Max(0f, Kv1.Float(values, "shin_hit_drain", 50f)),
                ShinDamageReductionPercent = Math.Clamp(Kv1.Float(values, "shin_damage_reduction_pct", 10f), 0f, 90f),
                ShinMoveSpeedBonus = Math.Max(0f, Kv1.Float(values, "shin_move_speed_bonus", 50f)),
                ShinShieldLevelBonus = Math.Max(0, (int)Kv1.Float(values, "shin_shield_level_bonus", 1f)),
                MangAgilityPerStack = Math.Max(0f, Kv1.Float(values, "mang_agility_per_stack", 10f)),
                DualMangOutOfCombatTime = Math.Max(0.1f, Kv1.Float(values, "dual_mang_out_of_combat_time", 8f)),
            };
        }

        void EnterShinActive()
        {
            ShinPhase = VespaShinPhase.ShinActive;
            ShinCharge = ShinMax;
            if (MangStacks < 1) MangStacks = 1;
            OutOfCombatTime = 0f;
        }

        void EnterDualMang()
        {
            ShinPhase = VespaShinPhase.DualMang;
            ShinCharge = 0f;
            MangStacks = 2;
            OutOfCombatTime = 0f;
        }

        void SyncShinAndMangModifiers(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null) return;
            bool wantShin = caster.IsAlive && ShinPhase == VespaShinPhase.ShinActive;
            var shin = ShinModifier.Of(caster);
            if (!wantShin)
            {
                if (shin != null) caster.modifiers.Remove(shin);
            }
            else if (shin != null)
            {
                shin.DamageReductionPercent = ShinDamageReductionPercent;
                shin.MoveSpeedFlatBonus = ShinMoveSpeedBonus;
                shin.ShieldLevelBonus = ShinShieldLevelBonus;
            }
            else
            {
                caster.modifiers.Add(new ShinModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = 1f,
                    DamageReductionPercent = ShinDamageReductionPercent,
                    MoveSpeedFlatBonus = ShinMoveSpeedBonus,
                    ShieldLevelBonus = ShinShieldLevelBonus,
                });
            }

            int wantMang = caster.IsAlive ? Math.Clamp(MangStacks, 0, 2) : 0;
            var mang = MangModifier.Of(caster);
            if (wantMang <= 0)
            {
                if (mang != null) caster.modifiers.Remove(mang);
            }
            else if (mang != null)
            {
                mang.Stacks = wantMang;
                mang.AgilityPerStack = MangAgilityPerStack;
            }
            else
            {
                caster.modifiers.Add(new MangModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = 1f,
                    Stacks = wantMang,
                    AgilityPerStack = MangAgilityPerStack,
                });
            }
        }

        void ClearShinAndMang(Simulation sim, Unit caster)
        {
            ShinPhase = VespaShinPhase.Charging;
            ShinCharge = 0f;
            MangStacks = 0;
            OutOfCombatTime = 0f;
            SyncShinAndMangModifiers(sim, caster);
        }

        internal static void ApplyTremor(Simulation sim, Unit caster, Unit target, int stacks)
        {
            if (!sim.IsAuthority || stacks <= 0 || caster == null || caster.ArePassivesDisabled) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: true)) return;

            var passive = Of(caster);
            float duration = passive != null ? passive.TremorDuration : 9f;
            int maxStacks = passive != null ? passive.MaxTremorStacks : 10;
            float stunPerStack = passive != null ? passive.StunPerStack : 0.2f;

            var existing = TremorModifier.Of(target);
            if (existing != null)
            {
                existing.Caster = caster;
                existing.Stacks = Math.Min(maxStacks, existing.Stacks + stacks);
                existing.MaxStacks = maxStacks;
                existing.StunPerStack = stunPerStack;
                existing.TotalDuration = duration;
                existing.Remaining = Math.Max(existing.Remaining, duration);
            }
            else
            {
                target.modifiers.Add(new TremorModifier
                {
                    Parent = target,
                    Caster = caster,
                    Remaining = duration,
                    Stacks = Math.Min(maxStacks, stacks),
                    MaxStacks = maxStacks,
                    TotalDuration = duration,
                    StunPerStack = stunPerStack,
                });
            }

            if (caster.HasItem(ItemId.VespaRelic))
                ApplyBleed(sim, caster, target, stacks);
        }

        internal static void ApplyBleed(Simulation sim, Unit caster, Unit target, int stacks)
        {
            if (!sim.IsAuthority || stacks <= 0 || caster == null || !sim.CanHitEnemy(caster, target, isDirect: true))
                return;

            float duration = ItemCatalog.VespaRelicBleedDuration;
            int maxStacks = ItemCatalog.VespaRelicBleedMaxStacks;
            float agiMult = ItemCatalog.VespaRelicBleedAgiMultiplier;
            int stackDecay = ItemCatalog.VespaRelicBleedStackDecay;

            var existing = VespaBleedModifier.Of(target);
            if (existing != null)
            {
                existing.Caster = caster;
                existing.Stacks = Math.Min(maxStacks, existing.Stacks + stacks);
                existing.MaxStacks = maxStacks;
                existing.TotalDuration = duration;
                existing.Remaining = Math.Max(existing.Remaining, duration);
                existing.AgiMultiplier = agiMult;
                existing.StackDecay = stackDecay;
                return;
            }

            target.modifiers.Add(new VespaBleedModifier
            {
                Parent = target,
                Caster = caster,
                Remaining = duration,
                Stacks = Math.Min(maxStacks, stacks),
                MaxStacks = maxStacks,
                TotalDuration = duration,
                AgiMultiplier = agiMult,
                StackDecay = stackDecay,
            });
        }

        internal static float TriggerTremorBurst(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || !sim.CanHitEnemy(caster, target, isDirect: false)) return 0f;
            var tremor = TremorModifier.Of(target);
            if (tremor == null || tremor.Stacks <= 0) return 0f;

            int stacks = Math.Min(tremor.Stacks, tremor.MaxStacks);
            float stun = stacks * tremor.StunPerStack;
            target.modifiers.Remove(tremor);
            if (stun > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, stun, isDirect: true);

            if (caster != null && caster.HasItem(ItemId.VespaRelic) && target.IsAlive)
            {
                int bonusBleed = (int)MathF.Floor(stacks * ItemCatalog.VespaRelicBleedTremorBurstRatio + 1e-4f);
                if (bonusBleed > 0)
                    ApplyBleed(sim, caster, target, bonusBleed);
            }

            if (Of(caster) is VespaD passive)
            {
                passive.LastBurstTick = sim.Tick;
                passive.LastBurstTargetId = target.Id;
            }
            return stun;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || damage <= 0f) return;
            OutOfCombatTime = 0f;
            if (ShinPhase == VespaShinPhase.Charging)
            {
                ShinCharge = Math.Min(ShinMax, ShinCharge + damage * owner.ResourceGainMultiplier);
                if (ShinCharge >= ShinMax - 1e-4f) EnterShinActive();
            }
            else if (ShinPhase == VespaShinPhase.ShinActive)
            {
                ShinCharge = Math.Max(0f, ShinCharge - ShinHitDrain);
                if (ShinCharge <= 1e-4f) EnterDualMang();
            }
            SyncShinAndMangModifiers(sim, owner);
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || damage <= 0f) return;
            OutOfCombatTime = 0f;
            if (ShinPhase == VespaShinPhase.Charging)
            {
                ShinCharge = Math.Min(ShinMax, ShinCharge + damage * owner.ResourceGainMultiplier);
                if (ShinCharge >= ShinMax - 1e-4f) EnterShinActive();
            }
            else if (ShinPhase == VespaShinPhase.ShinActive)
            {
                ShinCharge = Math.Max(0f, ShinCharge - damage);
                if (ShinCharge <= 1e-4f) EnterDualMang();
            }
            SyncShinAndMangModifiers(sim, owner);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (ShinPhase == VespaShinPhase.DualMang)
            {
                OutOfCombatTime += dt;
                if (OutOfCombatTime >= DualMangOutOfCombatTime - 1e-4f)
                {
                    MangStacks = 1;
                    EnterShinActive();
                }
            }
            SyncShinAndMangModifiers(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearShinAndMang(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearShinAndMang(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            ShinPhase != VespaShinPhase.Charging || ShinCharge > 0f || MangStacks > 0 || OutOfCombatTime > 0f
            || LastBurstTick >= 0 || LastBurstTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)ShinPhase);
            w.Write(ShinCharge);
            w.Write(MangStacks);
            w.Write(OutOfCombatTime);
            w.Write(LastBurstTick);
            w.Write(LastBurstTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseByte = r.ReadByte();
            ShinCharge = r.ReadSingle();
            MangStacks = r.ReadInt32();
            OutOfCombatTime = r.ReadSingle();
            LastBurstTick = r.ReadInt64();
            LastBurstTargetId = r.ReadInt32();
            if (phaseByte > (byte)VespaShinPhase.DualMang
                || !(ShinCharge >= 0f && ShinCharge <= ShinMax + 1f)
                || MangStacks < 0 || MangStacks > 2
                || !(OutOfCombatTime >= 0f && OutOfCombatTime <= 60f)
                || LastBurstTick < -1 || LastBurstTick > sim.Tick
                || LastBurstTargetId < -1
                || (LastBurstTargetId >= 0 && sim.GetUnit(LastBurstTargetId) == null))
                throw new InvalidDataException("Bad VespaD state.");
            ShinPhase = (VespaShinPhase)phaseByte;
        }

        internal override void ResetSnapshotState()
        {
            ShinPhase = VespaShinPhase.Charging;
            ShinCharge = 0f;
            MangStacks = 0;
            OutOfCombatTime = 0f;
            LastBurstTick = -1;
            LastBurstTargetId = -1;
        }
    }

    /// <summary>
    /// Vespa personal relic Bleed debuff: lasts 5s (refreshed on re-application, max 10 stacks).
    /// Every skill cast by the afflicted unit deals 0.2 * Vespa Agility * Stacks magical damage
    /// and reduces Stacks by 2.
    /// </summary>
    public sealed class VespaBleedModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 10;
        public float TotalDuration { get; internal set; } = 5f;
        public float AgiMultiplier { get; internal set; } = 0.2f;
        public int StackDecay { get; internal set; } = 2;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static VespaBleedModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is VespaBleedModifier b) return b;
            return null;
        }

        internal void TriggerOnSkillCast(Simulation sim, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive || Stacks <= 0) return;
            if (!sim.CanAffect(Caster, target, isDirect: true)) return;

            int stacks = Stacks;
            float rawDamage = (Caster?.Agility ?? 0f) * AgiMultiplier * stacks;

            Stacks -= StackDecay;
            if (Stacks <= 0)
                target.modifiers.Remove(this);

            sim.EmitEvent(target.Id, SimEventKind.ItemEffect, (int)ItemId.VespaRelic, position: target.Position);

            if (rawDamage > 0f)
            {
                sim.activeDamageAbilityCode = -(int)ItemId.VespaRelic - 2;
                try { sim.ApplyMagicalDamage(Caster, target, rawDamage, isDirect: true); }
                finally { sim.activeDamageAbilityCode = int.MinValue; }
            }
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(TotalDuration);
            w.Write(AgiMultiplier);
            w.Write(StackDecay);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            AgiMultiplier = r.ReadSingle();
            StackDecay = r.ReadInt32();
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(TotalDuration > 0f && TotalDuration <= 120f)
                || !(AgiMultiplier >= 0f && AgiMultiplier <= 10f)
                || StackDecay < 1 || StackDecay > 100)
                throw new InvalidDataException("Bad Vespa bleed modifier.");
        }
    }
}
