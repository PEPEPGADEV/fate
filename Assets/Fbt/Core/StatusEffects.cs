using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Applier's Burn numbers (from its KV): stack cap, magical DPS per stack, and refresh duration.</summary>
    public readonly struct BurnParams
    {
        public readonly int MaxStacks;
        public readonly float DpsPerStack;
        public readonly float Duration;

        public BurnParams(int maxStacks, float dpsPerStack, float duration)
        {
            MaxStacks = maxStacks;
            DpsPerStack = dpsPerStack;
            Duration = duration;
        }
    }

    /// <summary>Applier's Tremor numbers (from its KV): stack cap, refresh duration, and burst stun per stack.</summary>
    public readonly struct TremorParams
    {
        public readonly int MaxStacks;
        public readonly float Duration;
        public readonly float StunPerStack;

        public TremorParams(int maxStacks, float duration, float stunPerStack)
        {
            MaxStacks = maxStacks;
            Duration = duration;
            StunPerStack = stunPerStack;
        }
    }

    /// <summary>Shared stacking Burn debuff: magical DoT every <see cref="TickInterval"/>; optional Choke slows and cuts healing.</summary>
    public sealed class BurnModifier : Modifier
    {
        public const float TickInterval = 0.5f;
        public const float ChokeMoveSlowPct = 10f;
        public const float ChokeHealReductionPct = 25f;

        public int Stacks { get; internal set; }
        public int MaxStacks { get; internal set; } = 20;
        public float DpsPerStack { get; internal set; } = 7f;
        public float TotalDuration { get; internal set; } = 5f;
        public float TickAccum { get; internal set; }
        public bool ChokeActive { get; internal set; }
        // Authority only: the ability the damage over time belongs to (death recap, damage codes).
        internal int SourceAbility = -1;

        public override float MoveSpeedPercent => Stacks > 0 && ChokeActive ? -ChokeMoveSlowPct : 0f;
        public override float IncomingHealingReductionPercent => Stacks > 0 && ChokeActive ? ChokeHealReductionPct : 0f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;
        internal override int DamageRecapAbilityIndex(Unit caster) => SourceAbility;

        public static BurnModifier Of(Unit unit)
        {
            if (unit != null) foreach (var m in unit.modifiers) if (m is BurnModifier b) return b;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            TickAccum += dt;
            while (TickAccum >= TickInterval - 1e-5f)
            {
                TickAccum = Math.Max(0f, TickAccum - TickInterval);
                if (sim.IsAuthority && Stacks > 0 && unit.IsAlive && !unit.IsComboProtected && !unit.IsProtected)
                {
                    float raw = Stacks * DpsPerStack * TickInterval;
                    var prevSource = sim.activeDamageSource;
                    sim.activeDamageSource = DamageSourceKind.DamageOverTime;
                    try
                    {
                        sim.ApplyMagicalDamage(Caster, unit, raw, isDirect: false, breaksInvisibility: false);
                    }
                    finally
                    {
                        sim.activeDamageSource = prevSource;
                    }
                }
            }
            return Remaining <= 1e-4f || Stacks <= 0;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStacks);
            w.Write(DpsPerStack);
            w.Write(TotalDuration);
            w.Write(TickAccum);
            w.Write(ChokeActive);
        }

        internal override void Read(BinaryReader r)
        {
            Stacks = r.ReadInt32();
            MaxStacks = r.ReadInt32();
            DpsPerStack = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            TickAccum = r.ReadSingle();
            ChokeActive = r.ReadBoolean();
            SourceAbility = -1;
            if (Stacks < 0 || Stacks > 100 || MaxStacks <= 0 || MaxStacks > 100
                || !(DpsPerStack >= 0f && DpsPerStack <= 500f)
                || !(TotalDuration > 0f && TotalDuration <= 60f)
                || !(TickAccum >= 0f && TickAccum <= 10f))
                throw new InvalidDataException("Bad burn modifier.");
        }
    }

    /// <summary>Authority-only appliers for the shared stacking statuses (<see cref="BurnModifier"/>; <see cref="TremorModifier"/> lives in SharedStatusModifiers.cs).</summary>
    public static class StatusEffects
    {
        /// <summary>
        /// Hit gate shared by status appliers: enemies via <see cref="Simulation.CanHitEnemy"/>, or with
        /// <paramref name="allowFriendly"/> any other unprotected unit <see cref="Simulation.CanAffect"/> accepts.
        /// </summary>
        public static bool CanApplyStatus(Simulation sim, Unit caster, Unit target, bool isDirect, bool allowFriendly)
        {
            if (caster == null || target == null || target == caster) return false;
            if (sim.IsCounterBlocked(caster, target) || sim.IsSkillFollowUpBlocked(caster, target, includeGraze: true)) return false;
            return allowFriendly
                ? !target.IsComboProtected && !target.IsProtected && sim.CanAffect(caster, target, isDirect)
                : sim.CanHitEnemy(caster, target, isDirect);
        }

        /// <summary>
        /// Adds <paramref name="stacks"/> Burn (clamped to the larger of the existing and new cap). Reapplying takes
        /// the caster, keeps the higher cap and DPS, sets the new total duration and refreshes all stacks to at least it;
        /// <paramref name="choke"/> turns Choke on (never off). A shared-health companion passes the stacks to its hero, once for both per
        /// tick and ability. <paramref name="source"/> owns the damage in the death recap. Returns false when the target was not affected.
        /// </summary>
        public static bool ApplyBurn(Simulation sim, Unit caster, Unit target, int stacks, in BurnParams p,
            bool allowFriendly = false, bool isDirect = false, bool choke = false, Ability source = null)
        {
            if (!sim.IsAuthority || stacks <= 0) return false;
            if (!CanApplyStatus(sim, caster, target, isDirect, allowFriendly)) return false;
            if (!sim.TryClaimSharedPairDebuff(target, caster, Simulation.SharedDebuffTagBurn, out var host)) return false;
            int sourceAbility = source != null ? caster.abilities.IndexOf(source) : -1;
            var existing = BurnModifier.Of(host);
            if (existing == null)
            {
                host.modifiers.Add(new BurnModifier
                {
                    Parent = host, Caster = caster, Stacks = Math.Min(p.MaxStacks, stacks), MaxStacks = p.MaxStacks,
                    DpsPerStack = p.DpsPerStack, TotalDuration = p.Duration, Remaining = p.Duration, ChokeActive = choke,
                    SourceAbility = sourceAbility,
                });
            }
            else
            {
                existing.Caster = caster;
                existing.MaxStacks = Math.Max(existing.MaxStacks, p.MaxStacks);
                existing.DpsPerStack = Math.Max(existing.DpsPerStack, p.DpsPerStack);
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.TotalDuration = p.Duration;
                existing.Remaining = Math.Max(existing.Remaining, p.Duration);
                existing.SourceAbility = sourceAbility;
                if (choke) existing.ChokeActive = true;
            }
            return true;
        }

        /// <summary>
        /// Damage of one Scorch Burst part: <paramref name="damagePerBurn"/> magical for each Burn stack on the target, times the
        /// share of the part. A proc: nothing evades or reads it and it is no skill hit. The bonus Burn is the caller's, on the final part.
        /// </summary>
        public static void DealScorch(Simulation sim, Unit owner, Unit target, float damagePerBurn, TremorBurstPart part)
        {
            int burn = BurnModifier.Of(sim.HealthPoolUnit(target))?.Stacks ?? 0;
            if (burn <= 0 || !(damagePerBurn > 0f)) return;
            var previous = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Proc;
            try { sim.ApplyMagicalDamage(owner, target, burn * damagePerBurn * part.Share, isDirect: true); }
            finally { sim.activeDamageSource = previous; }
        }

        /// <summary>
        /// Adds <paramref name="stacks"/> Tremor. Reapplying takes the caster and keeps the larger cap, duration,
        /// stun per stack, and remaining time; <paramref name="addedFlavors"/> are OR-merged and each added flavor
        /// stamps the caster as its source id (Reverb also keeps the larger <paramref name="reverbAmpPerStack"/>).
        /// Returns false when the target was not affected.
        /// </summary>
        public static bool AddTremor(Simulation sim, Unit caster, Unit target, int stacks, in TremorParams p,
            TremorFlavor addedFlavors = TremorFlavor.None, float reverbAmpPerStack = 0f,
            bool allowFriendly = false, bool isDirect = false)
        {
            if (!sim.IsAuthority || stacks <= 0) return false;
            if (!CanApplyStatus(sim, caster, target, isDirect, allowFriendly)) return false;
            bool hemorrhage = (addedFlavors & TremorFlavor.Hemorrhage) != 0;
            bool reverb = (addedFlavors & TremorFlavor.Reverb) != 0;
            bool scorch = (addedFlavors & TremorFlavor.Scorch) != 0;

            if (!sim.TryClaimSharedPairDebuff(target, caster, Simulation.SharedDebuffTagTremor, out var host)) return false;
            var existing = TremorModifier.Of(host);
            if (existing == null)
            {
                host.modifiers.Add(new TremorModifier
                {
                    Parent = host, Caster = caster, Remaining = p.Duration,
                    Stacks = Math.Min(p.MaxStacks, stacks), MaxStacks = p.MaxStacks,
                    TotalDuration = p.Duration, StunPerStack = p.StunPerStack,
                    Flavors = addedFlavors, ReverbAmpPerStack = reverbAmpPerStack,
                    HemorrhageSourceId = hemorrhage ? caster.Id : -1,
                    ReverbSourceId = reverb ? caster.Id : -1,
                    ScorchSourceId = scorch ? caster.Id : -1,
                });
                return true;
            }

            existing.Caster = caster;
            existing.MaxStacks = Math.Max(existing.MaxStacks, p.MaxStacks);
            existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
            existing.StunPerStack = Math.Max(existing.StunPerStack, p.StunPerStack);
            existing.TotalDuration = Math.Max(existing.TotalDuration, p.Duration);
            existing.Remaining = Math.Max(existing.Remaining, p.Duration);
            existing.Flavors |= addedFlavors;
            if (hemorrhage) existing.HemorrhageSourceId = caster.Id;
            if (reverb)
            {
                existing.ReverbSourceId = caster.Id;
                existing.ReverbAmpPerStack = Math.Max(existing.ReverbAmpPerStack, reverbAmpPerStack);
            }
            if (scorch) existing.ScorchSourceId = caster.Id;
            return true;
        }
    }
}
