using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Shared skill-triggered Bleed debuff (used by Vespa and Ricardo): lasts 9s (refreshed on re-application, max 10 stacks).
    /// Every skill cast by the afflicted unit deals stat * Multiplier * Stacks magical damage and reduces Stacks by 2.
    /// </summary>
    public sealed class VespaBleedModifier : Modifier
    {
        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 10;
        public float TotalDuration { get; internal set; } = 9f;
        public float AgiMultiplier { get; internal set; } = 0.15f;
        public int StackDecay { get; internal set; } = 2;
        public bool ScaleWithStrength { get; internal set; }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static VespaBleedModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is VespaBleedModifier b) return b;
            return null;
        }

        internal override void OnParentSkillCast(Simulation sim, Unit parent) => TriggerOnSkillCast(sim, parent);

        internal void TriggerOnSkillCast(Simulation sim, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive || Stacks <= 0) return;
            if (target.IsProtected || target.IsComboProtected || !sim.CanAffect(Caster, target, isDirect: true)) return;

            int stacks = Stacks;
            float stat = ScaleWithStrength ? (Caster?.Strength ?? 0f) : (Caster?.Agility ?? 0f);
            float rawDamage = stat * AgiMultiplier * stacks;

            Stacks -= StackDecay;
            if (Stacks <= 0)
                target.modifiers.Remove(this);

            sim.EmitEvent(target.Id, SimEventKind.ItemEffect, (int)ItemId.VespaRelic, position: target.Position);

            if (rawDamage > 0f)
            {
                var prevSource = sim.activeDamageSource;
                int prevCode = sim.activeDamageAbilityCode;
                sim.activeDamageAbilityCode = -(int)ItemId.VespaRelic - 2;
                sim.activeDamageSource = DamageSourceKind.DamageOverTime;
                try { sim.ApplyMagicalDamage(Caster, target, rawDamage, isDirect: true); }
                finally
                {
                    sim.activeDamageAbilityCode = prevCode;
                    sim.activeDamageSource = prevSource;
                }
            }
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(TotalDuration);
            w.Write(AgiMultiplier);
            w.Write(StackDecay);
            w.Write(ScaleWithStrength);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            TotalDuration = r.ReadSingle();
            AgiMultiplier = r.ReadSingle();
            StackDecay = r.ReadInt32();
            ScaleWithStrength = r.ReadBoolean();
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(TotalDuration > 0f && TotalDuration <= 120f)
                || !(AgiMultiplier >= 0f && AgiMultiplier <= 10f)
                || StackDecay < 1 || StackDecay > 100)
                throw new InvalidDataException("Bad Vespa bleed modifier.");
        }
    }
}
