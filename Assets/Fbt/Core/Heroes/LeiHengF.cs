using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng F (lei_heng_f — Chachihu [揷翅虎]):
    /// - Passive Inner Strength [底力] (or Extreme Strength [極力] with Red 1): gains +1 stack per own-skill hit + 1 per
    ///   10% missing HP (cap 15; cap 20, never decreases, +0.5% MR &amp; +1.5% dash speed/stack, plus 1%/s HP regen after 5 s
    ///   out of combat with Red 1). Each stack grants +7 Strength and +10 move speed. Without Red 1, earned stacks reset
    ///   after 10 s out of combat (own skills / enemy dmg).
    /// - Active (instant unit-targeted, once per round by default; repeatable with 15 s CD, fog reveal, undispellable,
    ///   and 3 s enemy Master escape trap with Yellow 4): marks target with Prey (+1 LVL in skill clashes).
    /// </summary>
    public sealed class LeiHengF : Ability
    {
        public const string Name = "lei_heng_f";

        public float PreyCastRange { get; private set; } = 1600f;
        public float PreyDuration { get; private set; } = 10f;
        public int InnerStrengthMaxStacks { get; private set; } = 15;
        public float InnerStrengthStrengthPerStack { get; private set; } = 7f;
        public float InnerStrengthMoveSpeedPerStack { get; private set; } = 10f;
        public float InnerStrengthOutOfCombatTime { get; private set; } = 10f;

        public int EarnedStacks { get; internal set; }
        public int PeakMissingHpStacks { get; internal set; }
        public float OutOfCombatTime { get; internal set; }
        public int MarkedPreyId { get; internal set; } = -1;
        public bool UsedThisRound { get; internal set; }

        public float InnerStrengthDecayRemaining =>
            EarnedStacks > 0 ? Math.Max(0f, InnerStrengthOutOfCombatTime - OutOfCombatTime) : 0f;

        public static LeiHengF Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengF found) return found;
            return null;
        }

        public static LeiHengF FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengF
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 10f),
                PreyCastRange = Kv1.Float(v, "cast_range", 1600f),
                PreyDuration = Kv1.Float(v, "prey_duration", 10f),
                InnerStrengthMaxStacks = Math.Clamp((int)Kv1.Float(v, "inner_strength_max_stacks", 15f), 1, 50),
                InnerStrengthStrengthPerStack = Math.Max(0f, Kv1.Float(v, "inner_strength_str_per_stack", 7f)),
                InnerStrengthMoveSpeedPerStack = Math.Max(0f, Kv1.Float(v, "inner_strength_ms_per_stack", 10f)),
                InnerStrengthOutOfCombatTime = Math.Clamp(Kv1.Float(v, "inner_strength_out_of_combat_time", 10f), 0.1f, 60f),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => PreyCastRange;
        public override float RangeHint => PreyCastRange;
        public override bool AimOnHudClick => true;

        public override float EffectiveCooldown(Unit caster) =>
            (LeiHengTalents.HasUnrelentingHunt(caster) ? LeiHengTalents.UnrelentingHuntCooldown : Cooldown)
            * (caster?.CooldownMultiplier ?? 1f);

        public int EffectiveMaxStacks(Unit owner) =>
            LeiHengTalents.HasLeiHengRed(owner) ? LeiHengTalents.ExtremeStrengthMaxStacks : InnerStrengthMaxStacks;

        public int MissingHpStacks(Unit owner)
        {
            if (owner == null || !owner.IsAlive || !(owner.MaxHealth > 0f)) return 0;
            float missingRatio = Math.Clamp(1f - owner.Health / owner.MaxHealth, 0f, 1f);
            return Math.Max(0, (int)MathF.Floor(missingRatio * 10f + 1e-4f));
        }

        public int CurrentStacks(Unit owner)
        {
            if (owner == null || !owner.IsAlive) return 0;
            int missing = LeiHengTalents.HasLeiHengRed(owner)
                ? Math.Max(PeakMissingHpStacks, MissingHpStacks(owner))
                : MissingHpStacks(owner);
            return Math.Min(EffectiveMaxStacks(owner), Math.Max(0, EarnedStacks) + missing);
        }

        public override (int current, int max) SlotCounter(Unit caster) =>
            (CurrentStacks(caster), EffectiveMaxStacks(caster));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            (sim == null || !sim.Wtf) && !LeiHengTalents.HasUnrelentingHunt(caster) && UsedThisRound;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            sim.Wtf || LeiHengTalents.HasUnrelentingHunt(caster) || !UsedThisRound;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null
            && target.Unit.Kind != UnitKind.Ward
            && (target.Unit.Kind != UnitKind.Master || LeiHengTalents.HasUnrelentingHunt(caster))
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && sim.IsVisibleTo(target.Unit, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (MarkedPreyId >= 0 && sim?.GetUnit(MarkedPreyId) is Unit prey)
            {
                for (int i = 0; i < prey.Modifiers.Count; i++)
                {
                    if (prey.Modifiers[i] is LeiHengPreyModifier mod && mod.Caster == caster && mod.Remaining > 0f && mod.TotalDuration > 0f)
                    {
                        remainingSeconds = mod.Remaining;
                        return Math.Clamp(mod.Remaining / mod.TotalDuration, 0f, 1f);
                    }
                }
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool RevealsTargetWithTrueSight(Unit owner, Unit target) =>
            LeiHengTalents.HasUnrelentingHunt(owner) && LeiHengPreyModifier.HasFrom(target, owner);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!sim.Wtf && !LeiHengTalents.HasUnrelentingHunt(caster))
                UsedThisRound = true;

            var prey = target.Unit;
            if (prey != null && Simulation.TryDirection(caster.Position, sim.SeenPosition(caster, prey), out var dir, out _))
                Simulation.Face(caster, dir, instant: true);

            if (!sim.IsAuthority || !caster.IsAlive || prey == null || !sim.CanHitEnemy(caster, prey, isDirect: true))
                return;

            ClearOwnPreyMarksExcept(sim, caster, prey);
            var mod = sim.ApplyModifier<LeiHengPreyModifier>(prey, caster, PreyDuration, isDirect: true);
            if (mod != null)
            {
                bool upgraded = LeiHengTalents.HasUnrelentingHunt(caster);
                mod.DamageAmpPercent = 0f;
                mod.TotalDuration = PreyDuration;
                mod.Remaining = PreyDuration;
                mod.Undispellable = upgraded;
                mod.MasterTrapRemaining = upgraded && prey.Kind == UnitKind.Master ? LeiHengTalents.PreyMasterTrapDuration : 0f;
                MarkedPreyId = prey.Id;
            }
        }

        internal static void ClearOwnPreyMarksExcept(Simulation sim, Unit caster, Unit keep)
        {
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == keep) continue;
                var mods = u.modifiers;
                for (int m = mods.Count - 1; m >= 0; m--)
                    if (mods[m] is LeiHengPreyModifier p && p.Caster == caster)
                        mods.RemoveAt(m);
            }
        }

        internal void SyncTalents(Simulation sim, Unit owner)
        {
            if (owner == null) return;
            if (LeiHengTalents.HasLeiHengRed(owner))
                PeakMissingHpStacks = Math.Max(PeakMissingHpStacks, MissingHpStacks(owner));
            else
            {
                PeakMissingHpStacks = 0;
                EarnedStacks = Math.Min(EarnedStacks, InnerStrengthMaxStacks);
            }
            if (sim != null) SyncInnerStrength(sim, owner);
        }

        void SyncInnerStrength(Simulation sim, Unit owner)
        {
            if (!sim.IsAuthority || owner == null) return;
            bool red1 = LeiHengTalents.HasLeiHengRed(owner);
            if (red1)
                PeakMissingHpStacks = Math.Max(PeakMissingHpStacks, MissingHpStacks(owner));
            int total = CurrentStacks(owner);
            var existing = LeiHengInnerStrengthModifier.Of(owner);
            if (total <= 0 || !owner.IsAlive)
            {
                if (existing != null) owner.modifiers.Remove(existing);
                return;
            }
            if (existing == null)
            {
                existing = new LeiHengInnerStrengthModifier
                {
                    Parent = owner,
                    Caster = owner,
                    Remaining = 1f,
                };
                owner.modifiers.Add(existing);
            }
            existing.Stacks = total;
            existing.StrengthPerStack = InnerStrengthStrengthPerStack;
            existing.MoveSpeedPerStack = InnerStrengthMoveSpeedPerStack;
            existing.MagicResistancePerStack = red1 ? LeiHengTalents.ExtremeStrengthMrPerStack : 0f;
            existing.IsExtremeStrength = red1;
        }

        internal void NotifySkillCombat(Simulation sim, Unit owner, Unit target)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive) return;
            if (target == null || target.Kind == UnitKind.Ward || !sim.AreHostile(owner, target)) return;
            OutOfCombatTime = 0f;
            if (LeiHengOverheatModifier.Of(owner) is LeiHengOverheatModifier oh) oh.OutOfCombatElapsed = 0f;
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (!sim.IsAuthority || !(damage > 0f)) return;
            if (sim.activeDamageSource != DamageSourceKind.Ability) return;
            if (owner == null || !owner.IsAlive) return;
            if (target == null || target.Kind == UnitKind.Ward || !sim.AreHostile(owner, target)) return;
            OutOfCombatTime = 0f;
            if (LeiHengOverheatModifier.Of(owner) is LeiHengOverheatModifier oh) oh.OutOfCombatElapsed = 0f;
            if (owner.ArePassivesDisabled) return;
            int max = EffectiveMaxStacks(owner);
            if (EarnedStacks < max)
                EarnedStacks++;
            SyncInnerStrength(sim, owner);
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !(damage > 0f)) return;
            if (source != null && source != owner && sim.AreHostile(owner, source))
            {
                OutOfCombatTime = 0f;
                if (LeiHengOverheatModifier.Of(owner) is LeiHengOverheatModifier oh) oh.OutOfCombatElapsed = 0f;
            }
            SyncInnerStrength(sim, owner);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (MarkedPreyId >= 0)
            {
                var marked = sim.GetUnit(MarkedPreyId);
                if (marked == null || !LeiHengPreyModifier.HasFrom(marked, caster))
                    MarkedPreyId = -1;
            }
            if (sim.IsAuthority && caster.IsAlive)
            {
                bool red1 = LeiHengTalents.HasLeiHengRed(caster);
                bool red2 = LeiHengTalents.HasTiantuiStar(caster);
                bool trackOoc = EarnedStacks > 0 || red1;
                if (trackOoc)
                    OutOfCombatTime = Math.Min(60f, OutOfCombatTime + dt);
                else
                    OutOfCombatTime = 0f;

                if (red1)
                {
                    if (OutOfCombatTime >= LeiHengTalents.OutOfCombatRegenDelay - 1e-4f)
                        sim.Heal(caster, caster.MaxHealth * (LeiHengTalents.OutOfCombatRegenPctPerSec * 0.01f) * dt);
                }
                else if (EarnedStacks > 0 && OutOfCombatTime >= InnerStrengthOutOfCombatTime - 1e-4f)
                {
                    EarnedStacks = 0;
                    OutOfCombatTime = 0f;
                }

                if (red2 && LeiHengOverheatModifier.Of(caster) is LeiHengOverheatModifier oh)
                {
                    oh.OutOfCombatElapsed = Math.Min(60f, oh.OutOfCombatElapsed + dt);
                    if (oh.OutOfCombatElapsed >= LeiHengTalents.OverheatOutOfCombatClearTime - 1e-4f)
                        caster.modifiers.Remove(oh);
                }
            }
            SyncInnerStrength(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this)
                sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void ResetRoundUsage() => UsedThisRound = false;

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            EarnedStacks = 0;
            PeakMissingHpStacks = 0;
            OutOfCombatTime = 0f;
            MarkedPreyId = -1;
            if (sim.IsAuthority)
            {
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is LeiHengInnerStrengthModifier) caster.modifiers.RemoveAt(i);
                ClearOwnPreyMarksExcept(sim, caster, keep: null);
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            EarnedStacks = 0;
            PeakMissingHpStacks = 0;
            OutOfCombatTime = 0f;
            MarkedPreyId = -1;
            UsedThisRound = false;
            if (sim.IsAuthority)
            {
                for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                    if (caster.modifiers[i] is LeiHengInnerStrengthModifier) caster.modifiers.RemoveAt(i);
                ClearOwnPreyMarksExcept(sim, caster, keep: null);
            }
        }

        internal override bool HasSnapshotState =>
            EarnedStacks > 0 || PeakMissingHpStacks > 0 || OutOfCombatTime > 0f || MarkedPreyId >= 0 || UsedThisRound;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(EarnedStacks);
            w.Write(PeakMissingHpStacks);
            w.Write(OutOfCombatTime);
            w.Write(MarkedPreyId);
            w.Write(UsedThisRound);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            EarnedStacks = r.ReadInt32();
            PeakMissingHpStacks = r.ReadInt32();
            OutOfCombatTime = r.ReadSingle();
            MarkedPreyId = r.ReadInt32();
            UsedThisRound = r.ReadBoolean();
            if (EarnedStacks < 0 || EarnedStacks > 100
                || PeakMissingHpStacks < 0 || PeakMissingHpStacks > 20
                || !float.IsFinite(OutOfCombatTime) || OutOfCombatTime < 0f || OutOfCombatTime > 60f
                || MarkedPreyId < -1 || (MarkedPreyId >= 0 && sim.GetUnit(MarkedPreyId) == null))
                throw new InvalidDataException("Bad LeiHengF snapshot state.");
        }

        internal override void ResetSnapshotState()
        {
            EarnedStacks = 0;
            PeakMissingHpStacks = 0;
            OutOfCombatTime = 0f;
            MarkedPreyId = -1;
            UsedThisRound = false;
        }
    }
}
