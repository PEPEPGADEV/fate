using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ricardo D (ricardo_d — Book of Vengeance / «Книга мести»):
    /// passive Vengeance stacks (0..10, +2 STR/stack, 1 per 200 dmg taken by Ricardo or allies within 600 u),
    /// Mark of Vengeance (<see cref="RicardoVendettaModifier"/>), shared Strength-scaled Bleed, wall-slam bonus,
    /// White/Yellow/Red talent passives (Vengeance, Brush it Off, Strict Rules, The Family, The Middle),
    /// and Red-talent active D form swapping (<see cref="FamilyForm"/> / <see cref="MiddleForm"/>).
    /// </summary>
    public sealed class RicardoD : Ability,
        IPassiveStatsAbility, IAllyDamageListener, IAllyDamageInterceptor,
        ICastAndItemObserver, IRoundRuleAbility, IAttackMoveBlinkAbility,
        IUniqueResourceRefillAbility, IRewindableResourceAbility
    {
        public const string Name = "ricardo_d";

        public const int CueFullStacks = 1;
        public const int CueStacksLost = 2;
        public const int CueMarkAppliedBase = 100;
        public const int CueMarkConsumedBase = 200;
        public const int CueWallSlamBase = 300;
        public const int CueStrictRuleActivatedBase = 400;
        public const int CueStrictRuleViolatedBase = 500;
        public const int CueFamilyInterceptBase = 600;
        public const int CueTattooOverload = 700;
        public const int CueTattooCrash = 701;
        public const int CueVengeanceProcBase = 800;
        public const int CueStrictRuleBlinkBase = 900;

        internal const int MaxTrackedUnits = 16;

        readonly List<(int unitId, float damage)> roundDamageToRicardo = new List<(int, float)>(8);
        readonly List<(int unitId, float remaining)> vengeanceCooldowns = new List<(int, float)>(8);
        readonly List<(int unitId, float remaining)> markedEnemyCache = new List<(int, float)>(8);
        readonly RicardoStrictRules strictRules = new RicardoStrictRules();

        float selfDamageAccum, allyDamageAccum;
        int pendingNemesisUnitId = -1;

        // Same-tick redirect scratch (never spans ticks)
        bool inFamilyGuardRedirect;
        long lastPassiveRedirectTick = -1;
        int lastPassiveRedirectVictimId = -1;

        public RicardoDFamily FamilyForm { get; internal set; }
        public RicardoDMiddle MiddleForm { get; internal set; }

        public int Stacks { get; internal set; }
        public int MaxStacks { get; set; } = 10;
        public bool IsFullStacks => Stacks >= MaxStacks;
        public float MaxStackDecayRemaining { get; internal set; }
        public bool AllAlliesInRange { get; internal set; }

        public float DamagePerStack { get; set; } = 200f;
        public float StrengthPerStack { get; set; } = 2f;
        public float AllyMarkRadius { get; set; } = 600f;
        public float MarkDuration { get; set; } = 10f;
        public float MaxStackDecayDuration { get; set; } = 10f;
        public float BleedDuration { get; set; } = 9f;
        public int BleedMaxStacks { get; set; } = 10;
        public float BleedStrMultiplier { get; set; } = 0.15f;
        public int BleedStackDecay { get; set; } = 2;
        public float MarkedDamageBonusPct { get; set; } = 10f;

        public static RicardoD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Ricardo && unit.Abilities.Count > 3 && unit.Abilities[3] is RicardoD d)
                return d;
            return unit.FindAbility<RicardoD>();
        }

        public static RicardoD FromData()
        {
            var v = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new RicardoD
            {
                DamagePerStack = Math.Max(20f, Kv1.Float(v, "damage_per_mark", 200f)),
                StrengthPerStack = Math.Max(0f, Kv1.Float(v, "strength_per_stack", 2f)),
                AllyMarkRadius = Math.Max(100f, Kv1.Float(v, "ally_mark_radius", 600f)),
                MaxStacks = Math.Clamp((int)Kv1.Float(v, "max_marks", 10f), 1, 20),
                MarkDuration = Math.Max(5f, Kv1.Float(v, "mark_duration", 10f)),
                MaxStackDecayDuration = Math.Max(2f, Kv1.Float(v, "max_stack_decay", 10f)),
                BleedDuration = Math.Max(2f, Kv1.Float(v, "bleed_duration", 9f)),
                BleedMaxStacks = Math.Clamp((int)Kv1.Float(v, "bleed_max_stacks", 10f), 1, 30),
                BleedStrMultiplier = Math.Max(0f, Kv1.Float(v, "bleed_str_multiplier", 0.15f)),
                BleedStackDecay = Math.Clamp((int)Kv1.Float(v, "bleed_stack_decay", 2f), 1, 10),
                MarkedDamageBonusPct = Math.Clamp(Kv1.Float(v, "marked_damage_bonus_pct", 10f), 0f, 100f),
            };
        }

        public static int EncodeMarkAppliedCue(int id) => CueMarkAppliedBase + (id & 63);
        public static int EncodeMarkConsumedCue(int id) => CueMarkConsumedBase + (id & 63);
        public static int EncodeWallSlamCue(int id) => CueWallSlamBase + (id & 63);
        public static int EncodeStrictRuleActivatedCue(int ruleId) => CueStrictRuleActivatedBase + (ruleId & 63);
        public static int EncodeStrictRuleViolatedCue(int id) => CueStrictRuleViolatedBase + (id & 63);
        public static int EncodeFamilyInterceptCue(int id) => CueFamilyInterceptBase + (id & 63);
        public static int EncodeVengeanceProcCue(int id) => CueVengeanceProcBase + (id & 63);
        public static int EncodeStrictRuleBlinkCue(int id) => CueStrictRuleBlinkBase + (id & 63);

        public static bool TryDecodeMarkAppliedCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueMarkAppliedBase, out unitId);
        public static bool TryDecodeMarkConsumedCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueMarkConsumedBase, out unitId);
        public static bool TryDecodeWallSlamCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueWallSlamBase, out unitId);
        public static bool TryDecodeStrictRuleActivatedCue(int secondaryId, out int ruleId) => TryDecode(secondaryId, CueStrictRuleActivatedBase, out ruleId);
        public static bool TryDecodeStrictRuleViolatedCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueStrictRuleViolatedBase, out unitId);
        public static bool TryDecodeFamilyInterceptCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueFamilyInterceptBase, out unitId);
        public static bool TryDecodeVengeanceProcCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueVengeanceProcBase, out unitId);
        public static bool TryDecodeStrictRuleBlinkCue(int secondaryId, out int unitId) => TryDecode(secondaryId, CueStrictRuleBlinkBase, out unitId);

        static bool TryDecode(int secondaryId, int baseCode, out int payload)
        {
            if (secondaryId >= baseCode && secondaryId < baseCode + 64) { payload = secondaryId - baseCode; return true; }
            payload = -1;
            return false;
        }

        public override bool IsPassive => true;
        internal override bool HasActiveForm => true;
        public override float RangeHint => AllyMarkRadius;
        public override float RangeHintFor(Unit caster) => EffectiveAllyRadius(caster);
        public override (int current, int max) SlotCounter(Unit caster) => (Stacks, MaxStacks);

        public float EffectiveAllyRadius(Unit caster) =>
            RicardoTalents.HasTheFamily(caster)
                ? Math.Max(AllyMarkRadius, RicardoTalents.TheFamilyAuraRadius)
                : AllyMarkRadius;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (FamilyForm != null && RicardoTalents.HasTheFamily(caster)) return FamilyForm;
            if (MiddleForm != null && RicardoTalents.HasTheMiddle(caster)) return MiddleForm;
            return this;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsFullStacks && MaxStackDecayRemaining > 0f)
            {
                remainingSeconds = MaxStackDecayRemaining;
                return Math.Clamp(remainingSeconds / Math.Max(0.1f, EffectiveMaxStackDecayDuration(caster)), 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            state = new ResourceBarState(ResourceBarStyle.Vengeance, Stacks, 0f, MaxStacks, t1: 5f, stepTick: 1f);
            return true;
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            for (int i = 0; i < markedEnemyCache.Count; i++)
                if (markedEnemyCache[i].unitId == targetId) { remainingSeconds = markedEnemyCache[i].remaining; return true; }
            remainingSeconds = 0f;
            return false;
        }

        float IPassiveStatsAbility.StrengthBonus(Unit owner) =>
            (owner != null && !owner.ArePassivesDisabled ? Stacks * StrengthPerStack : 0f)
            + (RicardoTalents.HasHeavyKnuckles(owner) ? RicardoTalents.HeavyKnucklesStrBonus : 0f)
            + (AllAlliesInRange && RicardoTalents.HasTheFamily(owner) ? RicardoTalents.TheFamilyAllAlliesStrBonus : 0f);
        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            RicardoTalents.HasThickSkin(owner) ? RicardoTalents.ThickSkinHpBonus : 0f;
        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            RicardoTalents.HasStreetStride(owner) ? RicardoTalents.StreetStrideMsBonus : 0f;

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (owner == null || !owner.IsAlive || !(fraction > 0f)) return false;
            int add = Math.Max(1, (int)MathF.Ceiling(MaxStacks * Math.Clamp(fraction, 0f, 1f) - 1e-4f));
            if (sim != null && sim.IsAuthority) GrantStacks(sim, owner, add);
            return true;
        }

        float IRewindableResourceAbility.CaptureClockResource() => Stacks;
        void IRewindableResourceAbility.RestoreClockResource(float saved)
        {
            Stacks = Math.Clamp((int)MathF.Round(saved), 0, MaxStacks);
            MaxStackDecayRemaining = IsFullStacks ? Math.Max(MaxStackDecayRemaining, MaxStackDecayDuration) : 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        public float EffectiveMarkDuration(Unit caster) =>
            MarkDuration + (RicardoTalents.HasLongGrudge(caster) ? RicardoTalents.LongGrudgeMarkDurationBonus : 0f);

        public float EffectiveMaxStackDecayDuration(Unit caster) =>
            MaxStackDecayDuration + (RicardoTalents.HasLongGrudge(caster) ? RicardoTalents.LongGrudgeDecayDurationBonus : 0f);

        public bool HasMark(Unit caster, Unit target)
        {
            if (target == null) return false;
            if (RicardoVendettaModifier.Of(target, caster)?.Stacks > 0) return true;
            var strict = RicardoStrictRulePenaltyModifier.Of(target);
            return strict != null && strict.HasStrictMark && (caster == null || caster.IsSkillOpponent(target));
        }

        public bool IsEmpoweredTarget(Unit caster, Unit target) =>
            IsFullStacks || HasMark(caster, target);

        public bool TryConsumeEmpowered(Simulation sim, Unit caster, Unit target, out bool hadActualMark, bool forceConsumeMark = false)
        {
            hadActualMark = HasMark(caster, target);
            if (!IsFullStacks && !hadActualMark) return false;

            if (sim != null && sim.IsAuthority && hadActualMark && (!IsFullStacks || forceConsumeMark))
            {
                var vendetta = RicardoVendettaModifier.Of(target, caster);
                if (vendetta != null && vendetta.Stacks > 0)
                {
                    vendetta.Stacks--;
                    if (vendetta.Stacks <= 0) target.modifiers.Remove(vendetta);
                }
                EmitCue(sim, caster, target.Position, EncodeMarkConsumedCue(target.Id));
                RefreshMarkedEnemies(sim, caster);
            }
            return true;
        }

        public float ScaleSkillDamage(Unit caster, Unit target, float rawDamage, bool targetWasMarked)
        {
            if (!targetWasMarked) return rawDamage;
            float bonusPct = MarkedDamageBonusPct
                + (RicardoTalents.HasVengeance(caster) ? RicardoTalents.VengeanceMarkedDamagePct : 0f);
            return bonusPct > 0f ? rawDamage * (1f + bonusPct / 100f) : rawDamage;
        }

        public void ApplyBleed(Simulation sim, Unit caster, Unit target, int baseStacks = 2, bool targetWasMarked = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || caster.ArePassivesDisabled || baseStacks <= 0)
                return;
            int stacks = baseStacks + (RicardoTalents.HasJaggedStrikes(caster) ? RicardoTalents.JaggedStrikesExtraBleed : 0);
            if (targetWasMarked && RicardoTalents.HasVengeance(caster))
                stacks *= RicardoTalents.VengeanceMarkedBleedMultiplier;
            sim.ApplySkillBleed(caster, target, stacks, duration: BleedDuration, maxStacks: BleedMaxStacks,
                statMultiplier: BleedStrMultiplier, stackDecay: BleedStackDecay, scaleWithStrength: true);
        }

        public void ApplyVendettaMark(Simulation sim, Unit caster, Unit target, int addStacks = 1, bool permanentUntilConsumed = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || addStacks <= 0) return;
            if (!permanentUntilConsumed && (!caster.IsAlive || caster.ArePassivesDisabled)) return;
            if (target.Kind != UnitKind.Hero || !caster.IsSkillOpponent(target) || !target.IsAlive) return;

            int maxMarks = RicardoTalents.HasTheMiddle(caster) ? RicardoTalents.TheMiddleMaxMarks : 1;
            float dur = EffectiveMarkDuration(caster);
            var existing = RicardoVendettaModifier.Of(target, caster);
            if (existing != null)
            {
                existing.MaxStacks = Math.Max(existing.MaxStacks, maxMarks);
                existing.TotalDuration = dur;
                existing.Remaining = Math.Max(existing.Remaining, dur);
                if (permanentUntilConsumed)
                {
                    existing.PermanentUntilConsumed = true;
                    existing.Stacks = Math.Min(existing.MaxStacks, Math.Max(existing.Stacks, addStacks));
                }
                else
                {
                    existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + addStacks);
                }
            }
            else
            {
                target.modifiers.Add(new RicardoVendettaModifier
                {
                    Parent = target, Caster = caster, Stacks = Math.Min(maxMarks, addStacks), MaxStacks = maxMarks,
                    TotalDuration = dur, Remaining = dur, PermanentUntilConsumed = permanentUntilConsumed,
                });
            }
            EmitCue(sim, caster, target.Position, EncodeMarkAppliedCue(target.Id));
            RefreshMarkedEnemies(sim, caster);
        }

        public void GrantStacks(Simulation sim, Unit caster, int count)
        {
            if (sim == null || !sim.IsAuthority || caster == null || count <= 0) return;
            bool wasFull = IsFullStacks;
            Stacks = Math.Min(MaxStacks, Stacks + count);
            if (IsFullStacks) MaxStackDecayRemaining = EffectiveMaxStackDecayDuration(caster);
            if (!wasFull && IsFullStacks) EmitCue(sim, caster, caster.Position, CueFullStacks);
        }

        public void ApplyWallSlamBonus(Simulation sim, Unit caster, Unit target, float baseStrMult, float baseStun, bool wasMarked)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !target.IsAlive) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: true)) return;

            float mult = baseStrMult * (RicardoTalents.HasCrushingImpact(caster) ? 1f + RicardoTalents.CrushingImpactWallDamagePct / 100f : 1f);
            float stun = baseStun + (RicardoTalents.HasCrushingImpact(caster) ? RicardoTalents.CrushingImpactWallStunBonus : 0f);
            float raw = ScaleSkillDamage(caster, target, caster.Strength * mult, wasMarked);
            float preHp = target.Health;
            float dealt = raw > 0f ? sim.ApplyMagicalDamage(caster, target, raw, isDirect: true) : 0f;
            bool lethalSaved = dealt <= 0f && target.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, target);
            if (target.IsAlive && stun > 0f && (lethalSaved || !sim.WasHitCountered(caster, target, dealt)))
                sim.ApplyModifier<StunModifier>(target, caster, stun, isDirect: true);
            EmitCue(sim, caster, target.Position, EncodeWallSlamCue(target.Id));
        }

        public void EmitTattooCrashCue(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null) EmitCue(sim, caster, caster.Position, CueTattooCrash);
        }

        internal void OnTalentsReset(Simulation sim, Unit caster)
        {
            strictRules.ClearRuleKeepRoundElapsed();
            AllAlliesInRange = false;
            vengeanceCooldowns.Clear();
            if (sim == null || !sim.IsAuthority || caster == null) return;

            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                if (caster.modifiers[i] is RicardoTattooOverloadModifier or RicardoTattooCrashModifier)
                    caster.modifiers.RemoveAt(i);

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                {
                    var mod = u.modifiers[m];
                    if ((mod is RicardoFamilyGuardModifier or RicardoStrictRulePenaltyModifier) && mod.Caster == caster)
                        u.modifiers.RemoveAt(m);
                    else if (mod is RicardoVendettaModifier v && v.Caster == caster && !RicardoTalents.HasTheMiddle(caster))
                    {
                        v.MaxStacks = 1;
                        v.Stacks = Math.Min(1, v.Stacks);
                        v.PermanentUntilConsumed = false;
                    }
                }
            }
            RefreshMarkedEnemies(sim, caster);
        }

        internal void OnStrictRulesUnlocked(Simulation sim, Unit caster) => strictRules.ClearRuleKeepRoundElapsed();

        internal void ClearStacksFromSelfViolation()
        {
            Stacks = 0;
            MaxStackDecayRemaining = 0f;
        }

        // --- Stepping & passive ticks ---

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            RefreshMarkedEnemies(sim, caster);
            strictRules.StepAlways(sim, caster, this);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            for (int i = vengeanceCooldowns.Count - 1; i >= 0; i--)
            {
                float rem = vengeanceCooldowns[i].remaining - dt;
                if (rem <= 1e-4f) vengeanceCooldowns.RemoveAt(i);
                else vengeanceCooldowns[i] = (vengeanceCooldowns[i].unitId, rem);
            }

            if (IsFullStacks)
            {
                if (RicardoTattooOverloadModifier.Of(caster) != null || RicardoCombo.Of(caster)?.Active == true)
                {
                    MaxStackDecayRemaining = EffectiveMaxStackDecayDuration(caster);
                }
                else
                {
                    MaxStackDecayRemaining = Math.Max(0f, MaxStackDecayRemaining - dt);
                    if (MaxStackDecayRemaining <= 1e-4f)
                    {
                        Stacks = 0;
                        MaxStackDecayRemaining = 0f;
                        if (sim.IsAuthority) EmitCue(sim, caster, caster.Position, CueStacksLost);
                    }
                }
            }
            else if (MaxStackDecayRemaining > 0f)
            {
                MaxStackDecayRemaining = 0f;
            }

            // Red 1 (The Family): +20 STR when all living allied heroes are within ally radius
            if (RicardoTalents.HasTheFamily(caster) && caster.IsAlive && !caster.ArePassivesDisabled)
            {
                float r = EffectiveAllyRadius(caster);
                float rSq = r * r;
                int aliveAllies = 0;
                bool allIn = true;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u == caster || u.Kind != UnitKind.Hero || u.Team != caster.Team || !u.IsAlive) continue;
                    aliveAllies++;
                    if (Vector2.DistanceSquared(caster.Position, u.Position) > rSq) { allIn = false; break; }
                }
                AllAlliesInRange = aliveAllies > 0 && allIn;
            }
            else
            {
                AllAlliesInRange = false;
            }

            // Brush it Off constantly heals while alive and passives are not disabled.
            if (sim.IsAuthority && RicardoTalents.HasBrushItOff(caster) && caster.IsAlive && !caster.ArePassivesDisabled
                && caster.Health < caster.MaxHealth)
            {
                sim.Heal(caster, caster.MaxHealth * (RicardoTalents.BrushItOffRegenPctPerSec / 100f) * dt);
            }
        }

        // --- Damage & Vengeance hooks ---

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || owner == null || !(damage > 0f)) return;
            strictRules.OnOwnerTookDamage(sim, owner, source, damage, this);
            if (!owner.IsAlive || owner.ArePassivesDisabled) return;
            if (sim.IsInRedirectedDamage && !inFamilyGuardRedirect) return;
            var attackerHero = ResolveEnemyHero(sim, owner, source);
            if (attackerHero == null) return;

            RecordRoundDamageFrom(attackerHero.Id, damage);
            if (IsFullStacks) MaxStackDecayRemaining = EffectiveMaxStackDecayDuration(owner);

            if (!(DamagePerStack > 1e-3f)) return;
            selfDamageAccum += damage * owner.ResourceGainMultiplier;
            int gained = (int)(selfDamageAccum / DamagePerStack);
            if (gained <= 0) return;
            selfDamageAccum -= gained * DamagePerStack;
            GrantStacks(sim, owner, gained);
            ApplyVendettaMark(sim, owner, attackerHero, 1);
        }

        void IAllyDamageListener.OnAllyHeroDamaged(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || owner.ArePassivesDisabled || !(damage > 0f)) return;
            if (allyVictim == null || attacker == null || attacker.Team == owner.Team) return;
            float allyRad = EffectiveAllyRadius(owner);
            if (Vector2.DistanceSquared(owner.Position, allyVictim.Position) > allyRad * allyRad) return;

            float preRedirectDmg = damage;
            if (lastPassiveRedirectTick == sim.Tick && lastPassiveRedirectVictimId == allyVictim.Id)
            {
                float keep = 1f - RicardoTalents.TheFamilyPassiveRedirectPct / 100f;
                if (keep > 0.01f) preRedirectDmg = damage / keep;
                lastPassiveRedirectTick = -1;
                lastPassiveRedirectVictimId = -1;
            }

            if (!(DamagePerStack > 1e-3f)) return;
            allyDamageAccum += preRedirectDmg * owner.ResourceGainMultiplier;
            int thresholds = (int)(allyDamageAccum / DamagePerStack);
            if (thresholds <= 0) return;
            allyDamageAccum -= thresholds * DamagePerStack;
            int mult = RicardoTalents.HasTheFamily(owner) ? RicardoTalents.TheFamilyAllyStackMultiplier : 1;
            GrantStacks(sim, owner, thresholds * mult);
            ApplyVendettaMark(sim, owner, attacker, 1);
        }

        bool IAllyDamageInterceptor.InterceptAllyHeroDamage(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, ref float amount, bool isDoT)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || allyVictim == null || !(amount > 0f)) return false;

            // 1) Red 1 active D ("БРАТАААН!"): full intercept, teleport in, push ally away, free F counter at 10 stacks
            var guard = RicardoFamilyGuardModifier.Of(allyVictim, owner);
            if (guard != null && !owner.IsComboProtected && !owner.IsAnchored && !owner.IsTeleportLocked
                && !owner.IsHiddenByItem && !owner.IsStunned)
            {
                allyVictim.modifiers.Remove(guard);
                Vector2 oldPos = owner.Position, allyPos = allyVictim.Position;
                sim.CancelHeroActiveState(owner, cancelCastWithCooldown: false);
                Vector2 dest = sim.FindClearSpace(owner, sim.ClampBlink(oldPos, allyPos));
                sim.DisplaceUnit(owner);
                owner.LastTeleportTick = sim.Tick;
                owner.Position = dest;
                owner.MoveTarget = null;
                sim.RecordBlink(owner, oldPos);
                if (attacker != null && Simulation.TryDirection(owner.Position, attacker.Position, out var toAttacker, out _))
                    Simulation.Face(owner, toAttacker, instant: true);

                float pushDist = FamilyForm?.PushDistance ?? RicardoTalents.TheFamilyPushDistance;
                float pushDur = FamilyForm?.PushDuration ?? RicardoTalents.TheFamilyPushDuration;
                Vector2 pushDir = ResolveFamilyPushDirection(sim, owner, allyVictim, allyPos, oldPos, attacker, pushDist);
                sim.ApplyKnockback(allyVictim, owner, pushDir, pushDist, pushDur, height: 65f, isDirect: false, source: FamilyForm ?? (Ability)this);

                float received = 0f;
                inFamilyGuardRedirect = true;
                try { received = sim.ApplyRedirectedDamage(attacker, owner, amount); }
                finally { inFamilyGuardRedirect = false; }

                EmitCue(sim, owner, allyPos, EncodeFamilyInterceptCue(allyVictim.Id));
                if (!isDoT && IsFullStacks && owner.IsAlive && !owner.IsStunned && !owner.IsSilenced)
                    RicardoF.Of(owner)?.TriggerFreeCounterFromFamily(sim, owner, attacker, received);
                return true;
            }

            // 2) Red 1 passive: redirect 10% of damage taken by allies in range onto Ricardo
            if (RicardoTalents.HasTheFamily(owner) && !owner.ArePassivesDisabled && !owner.IsProtected && !owner.IsComboProtected)
            {
                float allyRad = EffectiveAllyRadius(owner);
                if (Vector2.DistanceSquared(owner.Position, allyVictim.Position) <= allyRad * allyRad)
                {
                    float share = amount * (RicardoTalents.TheFamilyPassiveRedirectPct / 100f);
                    if (share > 0f)
                    {
                        amount -= share;
                        lastPassiveRedirectTick = sim.Tick;
                        lastPassiveRedirectVictimId = allyVictim.Id;
                        sim.ApplyRedirectedDamage(attacker, owner, share);
                    }
                }
            }
            return false;
        }

        internal override void OnOwnerStunnedBy(Simulation sim, Unit owner, Unit attacker, Modifier stun) =>
            TryTriggerVengeance(sim, owner, attacker);

        internal override void OnOwnerCastInterruptedBy(Simulation sim, Unit owner, Unit attacker) =>
            TryTriggerVengeance(sim, owner, attacker);

        void TryTriggerVengeance(Simulation sim, Unit owner, Unit attacker)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || owner.ArePassivesDisabled) return;
            if (!RicardoTalents.HasVengeance(owner) || attacker == null) return;
            var attackerHero = ResolveEnemyHero(sim, owner, attacker);
            if (attackerHero == null || !attackerHero.IsAlive) return;

            int idx = -1;
            for (int i = 0; i < vengeanceCooldowns.Count; i++)
                if (vengeanceCooldowns[i].unitId == attackerHero.Id) { if (vengeanceCooldowns[i].remaining > 1e-4f) return; idx = i; break; }
            if (idx >= 0) vengeanceCooldowns[idx] = (attackerHero.Id, RicardoTalents.VengeanceTriggerCooldown);
            else if (vengeanceCooldowns.Count < MaxTrackedUnits)
                vengeanceCooldowns.Add((attackerHero.Id, RicardoTalents.VengeanceTriggerCooldown));

            ApplyVendettaMark(sim, owner, attackerHero, 1);
            GrantStacks(sim, owner, RicardoTalents.VengeanceTriggerStacks);
            EmitCue(sim, owner, attackerHero.Position, EncodeVengeanceProcCue(attackerHero.Id));
        }

        // --- Yellow 4 (Strict Rules) forwarding ---

        bool IRoundRuleAbility.TrySelectRoundRule(Simulation sim, Unit owner, int ruleId, int activationSeconds) =>
            strictRules.TrySelect(sim, owner, ruleId, activationSeconds);

        bool IRoundRuleAbility.TryGetRoundRuleState(Simulation sim, Unit owner, out RoundRuleViewState state) =>
            strictRules.TryGetViewState(sim, owner, out state);

        IReadOnlyList<int> IRoundRuleAbility.RoundRuleViolatorIds => strictRules.ViolatorIds;

        void ICastAndItemObserver.OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability) =>
            strictRules.OnAbilityCastStarted(sim, owner, caster, ability, this);

        void ICastAndItemObserver.OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId) =>
            strictRules.OnItemUsed(sim, owner, user, itemId, this);

        bool IAttackMoveBlinkAbility.HasAttackMoveBlinkReady(Simulation sim, Unit caster, out float range)
        {
            if (CanStrictRuleBlinkCaster(caster) && HasAnyStrictRuleBlinkTarget(sim, caster))
            {
                range = RicardoTalents.StrictRuleBlinkRange;
                return true;
            }
            range = 0f;
            return false;
        }

        bool IAttackMoveBlinkAbility.TryAttackMoveBlink(Simulation sim, Unit caster, Vector2 point)
        {
            if (sim == null || !CanStrictRuleBlinkCaster(caster)) return false;
            var target = FindStrictRuleBlinkTargetForPoint(sim, caster, point, out var penalty);
            if (target == null || penalty == null) return false;

            float clickToTargetSq = Vector2.DistanceSquared(point, target.Position);
            bool nearTarget = clickToTargetSq <= 320f * 320f;
            if (!nearTarget)
            {
                if (!Simulation.TryDirection(caster.Position, target.Position, out var dirToTarget, out _)
                    || !Simulation.TryDirection(caster.Position, point, out var dirToClick, out _)
                    || Vector2.Dot(dirToTarget, dirToClick) < 0.5f)
                    return false;
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == target || !sim.IsValidAttackTarget(caster, u) || !sim.IsVisibleToTeam(u, caster.Team)) continue;
                    if (Vector2.DistanceSquared(point, u.Position) < clickToTargetSq)
                        return false;
                }
            }

            Vector2 oldPos = caster.Position;
            Vector2 toTarget = Simulation.SafeDirection(oldPos, target.Position, caster.Facing, out _);
            Vector2 desired = target.Position - toTarget * 85f;
            Vector2 dest = sim.FindClearSpace(caster, sim.ClampBlink(oldPos, desired));
            sim.DisplaceUnit(caster);
            caster.Knockback = null;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.LastTeleportTick = sim.Tick;
            sim.RecordBlink(caster, oldPos);
            caster.Position = dest;
            if (Simulation.TryDirection(dest, target.Position, out var faceDir, out _))
                Simulation.Face(caster, faceDir, instant: true);

            penalty.BlinkCooldownRemaining = sim.Wtf ? 0f : RicardoTalents.StrictRuleBlinkCooldown;
            EmitCue(sim, caster, oldPos, EncodeStrictRuleBlinkCue(target.Id));
            return true;
        }

        static bool CanStrictRuleBlinkCaster(Unit caster) =>
            caster != null && caster.IsAlive && !caster.IsStunned && !Simulation.IsEffectivelyStunned(caster)
            && !caster.IsAnchored && !caster.IsTeleportLocked && !caster.IsHiddenByItem && !caster.HasModifierActionBlocker;

        static bool IsValidStrictRuleBlinkTarget(Simulation sim, Unit caster, Unit u, out RicardoStrictRulePenaltyModifier penalty)
        {
            penalty = null;
            if (u == null || u.Kind != UnitKind.Hero || u.Team == caster.Team || !u.IsAlive) return false;
            if (!u.IsTargetable || u.IsProtected || u.IsComboProtected || u.IsHiddenByItem) return false;
            if (!sim.IsVisibleToTeam(u, caster.Team)) return false;
            var pen = RicardoStrictRulePenaltyModifier.Of(u);
            if (pen == null || pen.Caster != caster || !pen.HasStrictMark || !pen.BlinkAvailable) return false;
            penalty = pen;
            return true;
        }

        static bool HasAnyStrictRuleBlinkTarget(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (IsValidStrictRuleBlinkTarget(sim, caster, units[i], out _))
                    return true;
            return false;
        }

        static Unit FindStrictRuleBlinkTargetForPoint(Simulation sim, Unit caster, Vector2 point, out RicardoStrictRulePenaltyModifier penalty)
        {
            penalty = null;
            if (sim == null || caster == null) return null;
            float maxDistSq = RicardoTalents.StrictRuleBlinkRange * RicardoTalents.StrictRuleBlinkRange;
            Unit best = null;
            RicardoStrictRulePenaltyModifier bestPen = null;
            float bestClickDistSq = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidStrictRuleBlinkTarget(sim, caster, u, out var pen)) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > maxDistSq) continue;
                float clickDistSq = Vector2.DistanceSquared(point, u.Position);
                if (clickDistSq < bestClickDistSq)
                {
                    bestClickDistSq = clickDistSq;
                    best = u;
                    bestPen = pen;
                }
            }
            penalty = bestPen;
            return best;
        }

        // --- Round & death lifecycle ---

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (sim != null && sim.IsAuthority && caster != null && roundDamageToRicardo.Count == 0 && caster.LastDamageSourceHeroId >= 0)
            {
                var killer = sim.GetUnit(caster.LastDamageSourceHeroId);
                if (killer != null && killer.Kind == UnitKind.Hero && killer.Team != caster.Team)
                    RecordRoundDamageFrom(killer.Id, 1f);
            }
            Stacks = 0;
            MaxStackDecayRemaining = 0f;
            AllAlliesInRange = false;
            selfDamageAccum = allyDamageAccum = 0f;
        }

        internal override void OnRoundEnded(Simulation sim, Unit caster, int winnerTeam)
        {
            if (!sim.IsAuthority || caster == null) return;
            int bestId = -1;
            float bestDmg = 0f;
            for (int i = 0; i < roundDamageToRicardo.Count; i++)
            {
                var e = roundDamageToRicardo[i];
                if (e.damage > bestDmg || (e.damage == bestDmg && bestDmg > 0f && (bestId < 0 || e.unitId < bestId)))
                {
                    bestDmg = e.damage;
                    bestId = e.unitId;
                }
            }
            pendingNemesisUnitId = bestId;
            roundDamageToRicardo.Clear();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            // Preserve pendingNemesisUnitId across OnRoundEnded -> ReturnRoundHeroes -> PrepareRoundHeroes -> OnRoundStarted.
            Stacks = 0;
            MaxStackDecayRemaining = 0f;
            AllAlliesInRange = false;
            selfDamageAccum = allyDamageAccum = 0f;
            roundDamageToRicardo.Clear();
            vengeanceCooldowns.Clear();
            strictRules.Reset();
            markedEnemyCache.Clear();
            inFamilyGuardRedirect = false;
            lastPassiveRedirectTick = -1;
            lastPassiveRedirectVictimId = -1;
        }

        internal override void OnRoundStarted(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null) return;
            strictRules.PromoteNextRoundRule(caster);
            int nemesisId = pendingNemesisUnitId;
            pendingNemesisUnitId = -1;
            roundDamageToRicardo.Clear();
            if (nemesisId >= 0 && RicardoTalents.HasTheMiddle(caster))
            {
                var nemesis = sim.GetUnit(nemesisId);
                if (nemesis != null && nemesis.Kind == UnitKind.Hero && nemesis.Team != caster.Team && nemesis.IsAlive)
                    ApplyVendettaMark(sim, caster, nemesis, RicardoTalents.TheMiddleMaxMarks, permanentUntilConsumed: true);
            }
        }

        // --- Helpers ---

        static Unit ResolveEnemyHero(Simulation sim, Unit owner, Unit source)
        {
            if (source == null || source.Team == owner.Team) return null;
            var hero = source.Kind == UnitKind.Hero ? source : sim.GetHero(source);
            return hero != null && hero.Kind == UnitKind.Hero && hero.Team != owner.Team ? hero : null;
        }

        static Vector2 ResolveFamilyPushDirection(Simulation sim, Unit owner, Unit ally, Vector2 allyPos, Vector2 oldPos, Unit attacker, float pushDist)
        {
            Vector2 awayFromAttacker = Vector2.Zero;
            bool hasAway = attacker != null && Simulation.TryDirection(attacker.Position, allyPos, out awayFromAttacker, out _);
            bool hasTowardOld = Simulation.TryDirection(allyPos, oldPos, out var towardOld, out double oldDist);

            // When Ricardo was already right next to the ally, push away from the attacker instead of a noisy short vector.
            Vector2 preferred = hasTowardOld && oldDist >= 120.0
                ? towardOld
                : hasAway
                    ? awayFromAttacker
                    : hasTowardOld ? towardOld : -Simulation.SafeForward(owner);

            bool hasNav = sim.Nav != null && sim.Nav.IsLoaded;
            Vector2 start = hasNav && !sim.Nav.IsWalkablePoint(allyPos.X, allyPos.Y)
                ? sim.SettleOnNav(allyPos)
                : allyPos;

            float MeasureClear(Vector2 dir)
            {
                var target = start + dir * pushDist;
                var end = target;
                if (hasNav && !sim.Nav.TraceDashSegment(start, end, out var navSafe))
                    end = navSafe;
                if (sim.TraceDynamicObstacleSegment(ally, start, end, Simulation.HullRadius * 0.65f, out var obsSafe, out _))
                    end = obsSafe;
                return Vector2.Distance(start, end);
            }

            float prefClear = MeasureClear(preferred);
            if (prefClear >= pushDist * 0.75f)
                return preferred;

            Vector2 bestDir = preferred;
            float bestClear = prefClear;
            float bestScore = prefClear + (hasAway ? Vector2.Dot(preferred, awayFromAttacker) * 40f : 0f);

            if (hasAway)
            {
                float awayClear = MeasureClear(awayFromAttacker);
                float awayScore = awayClear + 40f;
                if (awayClear > bestClear + 20f || (awayClear >= bestClear - 5f && awayScore > bestScore))
                {
                    bestDir = awayFromAttacker;
                    bestClear = awayClear;
                    bestScore = awayScore;
                }
            }

            float baseAngle = MathF.Atan2(preferred.Y, preferred.X);
            ReadOnlySpan<float> offsetsDeg = stackalloc float[]
            {
                20f, -20f, 40f, -40f, 60f, -60f, 80f, -80f,
                100f, -100f, 120f, -120f, 145f, -145f, 180f,
            };
            for (int i = 0; i < offsetsDeg.Length; i++)
            {
                float rad = baseAngle + offsetsDeg[i] * (MathF.PI / 180f);
                var cand = new Vector2(MathF.Cos(rad), MathF.Sin(rad));
                float clear = MeasureClear(cand);
                float awayBonus = hasAway ? Vector2.Dot(cand, awayFromAttacker) * 40f : 0f;
                float score = clear + awayBonus - MathF.Abs(offsetsDeg[i]) * 0.25f;
                if (clear > bestClear + 25f || (clear >= bestClear - 5f && score > bestScore))
                {
                    bestDir = cand;
                    bestClear = clear;
                    bestScore = score;
                    if (clear >= pushDist * 0.90f && (!hasAway || Vector2.Dot(cand, awayFromAttacker) >= -0.25f))
                        break;
                }
            }
            return bestDir;
        }

        void RecordRoundDamageFrom(int attackerHeroId, float damage)
        {
            if (attackerHeroId < 0 || !(damage > 0f)) return;
            for (int i = 0; i < roundDamageToRicardo.Count; i++)
                if (roundDamageToRicardo[i].unitId == attackerHeroId)
                {
                    roundDamageToRicardo[i] = (attackerHeroId, Math.Min(1_000_000f, roundDamageToRicardo[i].damage + damage));
                    return;
                }
            if (roundDamageToRicardo.Count < MaxTrackedUnits)
                roundDamageToRicardo.Add((attackerHeroId, Math.Min(1_000_000f, damage)));
        }

        internal void EmitCue(Simulation sim, Unit caster, Vector2 position, int secondaryId)
        {
            if (sim == null || caster == null) return;
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0) sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: position, secondaryId: secondaryId);
        }

        internal void RefreshMarkedEnemies(Simulation sim, Unit caster)
        {
            markedEnemyCache.Clear();
            if (sim == null || caster == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || !caster.IsSkillOpponent(u) || u.Kind != UnitKind.Hero) continue;
                float bestRem = -2f;
                var vendetta = RicardoVendettaModifier.Of(u, caster);
                if (vendetta != null && vendetta.Stacks > 0)
                    bestRem = vendetta.PermanentUntilConsumed ? -1f : Math.Max(0f, vendetta.Remaining);
                var strict = RicardoStrictRulePenaltyModifier.Of(u);
                if (strict != null && strict.HasStrictMark)
                {
                    float sr = Math.Max(0f, strict.Remaining);
                    if (bestRem < -1.5f || (bestRem >= 0f && sr > bestRem)) bestRem = sr;
                }
                if (bestRem >= -1.5f) markedEnemyCache.Add((u.Id, bestRem));
            }
        }

        // --- Snapshot serialization ---

        internal override bool HasSnapshotState =>
            Stacks > 0 || MaxStackDecayRemaining > 0f || AllAlliesInRange
            || selfDamageAccum > 0f || allyDamageAccum > 0f || pendingNemesisUnitId >= 0
            || roundDamageToRicardo.Count > 0 || vengeanceCooldowns.Count > 0 || strictRules.HasSnapshotState;

        internal override void ResetSnapshotState()
        {
            pendingNemesisUnitId = -1;
            strictRules.ResetAll();
            OnRoundReset(null, null);
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Stacks);
            w.Write(MaxStackDecayRemaining);
            w.Write(AllAlliesInRange);
            w.Write(selfDamageAccum);
            w.Write(allyDamageAccum);
            w.Write(pendingNemesisUnitId);

            int rdCount = Math.Min(roundDamageToRicardo.Count, MaxTrackedUnits);
            w.Write((byte)rdCount);
            for (int i = 0; i < rdCount; i++) { w.Write(roundDamageToRicardo[i].unitId); w.Write(roundDamageToRicardo[i].damage); }

            int vcCount = Math.Min(vengeanceCooldowns.Count, MaxTrackedUnits);
            w.Write((byte)vcCount);
            for (int i = 0; i < vcCount; i++) { w.Write(vengeanceCooldowns[i].unitId); w.Write(vengeanceCooldowns[i].remaining); }

            strictRules.Write(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stacks = r.ReadInt32();
            MaxStackDecayRemaining = r.ReadSingle();
            AllAlliesInRange = r.ReadBoolean();
            selfDamageAccum = r.ReadSingle();
            allyDamageAccum = r.ReadSingle();
            pendingNemesisUnitId = r.ReadInt32();
            if (Stacks < 0 || Stacks > 20 || !(MaxStackDecayRemaining >= 0f && MaxStackDecayRemaining <= 60f)
                || !(selfDamageAccum >= 0f && selfDamageAccum <= 100_000f) || !(allyDamageAccum >= 0f && allyDamageAccum <= 100_000f)
                || pendingNemesisUnitId < -1 || pendingNemesisUnitId > 10_000)
                throw new InvalidDataException("Bad Ricardo D core state.");

            int rdCount = r.ReadByte();
            if (rdCount > MaxTrackedUnits) throw new InvalidDataException("Bad Ricardo D round damage count.");
            roundDamageToRicardo.Clear();
            for (int i = 0; i < rdCount; i++)
            {
                int uid = r.ReadInt32();
                float dmg = r.ReadSingle();
                if (uid < 0 || !(dmg >= 0f && dmg <= 1_000_000f)) throw new InvalidDataException("Bad Ricardo D round damage entry.");
                roundDamageToRicardo.Add((uid, dmg));
            }

            int vcCount = r.ReadByte();
            if (vcCount > MaxTrackedUnits) throw new InvalidDataException("Bad Ricardo D vengeance cooldown count.");
            vengeanceCooldowns.Clear();
            for (int i = 0; i < vcCount; i++)
            {
                int uid = r.ReadInt32();
                float rem = r.ReadSingle();
                if (uid < 0 || !(rem >= 0f && rem <= 60f)) throw new InvalidDataException("Bad Ricardo D vengeance cooldown entry.");
                vengeanceCooldowns.Add((uid, rem));
            }

            strictRules.Read(r);
            inFamilyGuardRedirect = false;
            lastPassiveRedirectTick = -1;
            lastPassiveRedirectVictimId = -1;
        }
    }
}
