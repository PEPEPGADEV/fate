using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Persistent conditional blessing inscribed onto an allied hero (or Awakened self) by Kishibe Rohan's D
    /// with Red talent «Искусство во благо» (<see cref="RohanTalents.BeneficialArt"/>).
    /// Remains until triggered, replaced, target or caster death, talent removal, or round reset.
    /// </summary>
    public sealed class RohanAllyRuleModifier : Modifier
    {
        public RohanAllyCondition Condition { get; internal set; }
        public RohanAllyEffect Effect { get; internal set; }
        public RohanBookPower Power { get; internal set; }
        public byte RuleSlot { get; internal set; }
        public float ArmRemaining { get; internal set; }
        public float SustainedSeconds { get; internal set; }
        public float DamageTaken { get; internal set; }
        public int LastAttackerId { get; internal set; } = -1;

        public static RohanAllyRuleModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanAllyRuleModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        internal override bool RemovedOnCasterLoadoutChange => true;

        internal override void OnParentTookDamage(Simulation sim, Unit parent, Unit source, float dealtDamage)
        {
            if (sim == null || !sim.IsAuthority || parent == null || source == null || !(dealtDamage > 0f))
                return;
            var attackerHero = source.Kind == UnitKind.Hero ? source : sim.GetHero(source);
            if (attackerHero == null || !sim.AreHostile(attackerHero, parent))
                return;

            LastAttackerId = attackerHero.Id;
            if (Condition == RohanAllyCondition.UnderFire && ArmRemaining <= 0f)
            {
                DamageTaken += dealtDamage;
                if (DamageTaken >= RohanTalents.BeneficialArtHitDamageThreshold)
                {
                    var book = RohanStandController.Of(Caster);
                    if (book != null && Caster != null && Caster.IsAlive)
                        book.TriggerAllyRule(sim, Caster, parent, this, LastAttackerId);
                }
            }
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (sim == null || !sim.IsAuthority) return false;
            if (Caster == null || !Caster.IsAlive || unit == null || !unit.IsAlive
                || !sim.AreAllies(Caster, unit)
                || !RohanTalents.HasBeneficialArt(Caster))
                return true;

            if (ArmRemaining > 0f)
            {
                ArmRemaining = ArmRemaining - dt <= 1e-4f ? 0f : ArmRemaining - dt;
                if (ArmRemaining > 0f) return false;
                dt = 0f;
            }

            if (Condition == RohanAllyCondition.TrumpCard) return false;
            if (unit.IsHiddenFromMap)
            {
                SustainedSeconds = 0f;
                return false;
            }

            var book = RohanStandController.Of(Caster);
            if (book == null) return true;

            bool paused = Simulation.IsEffectivelyStunned(unit) || unit.Knockback != null
                || RohanThrowCarryModifier.Of(unit) != null;

            bool triggered = Condition switch
            {
                RohanAllyCondition.OnTheBrink => CheckOnTheBrink(sim, unit, dt, paused),
                RohanAllyCondition.DiveIn => HasVisibleEnemyWithin(sim, unit, RohanTalents.BeneficialArtEngageDistance),
                RohanAllyCondition.UnderFire => CheckUnderFire(sim, unit),
                RohanAllyCondition.SideBySide => CheckSideBySide(sim, unit, book),
                RohanAllyCondition.DuelGaze => !paused && Sustained(
                    FacesVisibleEnemy(sim, unit, RohanTalents.BeneficialArtDuelRange, back: false),
                    dt, RohanTalents.BeneficialArtDuelSeconds),
                _ => false,
            };

            if (triggered)
                book.TriggerAllyRule(sim, Caster, unit, this, LastAttackerId);
            return triggered;
        }

        bool CheckOnTheBrink(Simulation sim, Unit unit, float dt, bool paused)
        {
            if (unit.MaxHealth > 0f && unit.Health / unit.MaxHealth < RohanTalents.BeneficialArtLowHpFraction)
                return true;
            if (paused) return false;
            return Sustained(
                FacesVisibleEnemy(sim, unit, RohanTalents.BeneficialArtRetreatRange, back: true),
                dt, RohanTalents.BeneficialArtRetreatSeconds);
        }

        bool CheckUnderFire(Simulation sim, Unit unit)
        {
            if (DamageTaken >= RohanTalents.BeneficialArtHitDamageThreshold)
                return true;

            if (unit.LastHostileForcedMoveTick == sim.Tick)
                return true;

            if (unit.Knockback != null && sim.GetUnit(unit.Knockback.ClockOwnerId) is Unit kbSrc && sim.AreHostile(kbSrc, unit))
            {
                var kbHero = kbSrc.Kind == UnitKind.Hero ? kbSrc : sim.GetHero(kbSrc);
                if (kbHero != null) LastAttackerId = kbHero.Id;
                return true;
            }

            if (RohanThrowCarryModifier.Of(unit) is RohanThrowCarryModifier carry && carry.IsEnemyGrab)
            {
                if (carry.Caster != null) LastAttackerId = carry.Caster.Id;
                return true;
            }

            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                var m = unit.modifiers[i];
                if (!m.Stuns && !m.Silences && !m.Roots) continue;
                if (m.Caster != null && sim.AreAllies(m.Caster, unit)) continue;
                if (m.Caster != null)
                {
                    var ccHero = m.Caster.Kind == UnitKind.Hero ? m.Caster : sim.GetHero(m.Caster);
                    if (ccHero != null) LastAttackerId = ccHero.Id;
                }
                return true;
            }
            return false;
        }

        bool CheckSideBySide(Simulation sim, Unit unit, RohanStandController book)
        {
            float rSq = RohanTalents.BeneficialArtRegroupDistance * RohanTalents.BeneficialArtRegroupDistance;
            if (unit == Caster)
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var other = units[i];
                    if (other == unit || other.Kind != UnitKind.Hero || !sim.AreAllies(other, unit)
                        || !other.IsAlive || other.IsHiddenFromMap)
                        continue;
                    if (!LenSnowstorm.AreInSameArena(sim, unit, other))
                        continue;
                    if (Vector2.DistanceSquared(unit.Position, other.Position) <= rSq)
                        return true;
                }
                return false;
            }
            if (!Caster.IsHiddenFromMap && Vector2.DistanceSquared(unit.Position, Caster.Position) <= rSq)
                return true;
            var stand = book.GetActiveStand(sim);
            return stand != null && stand.IsAlive && !stand.IsHiddenFromMap
                && Vector2.DistanceSquared(unit.Position, stand.Position) <= rSq;
        }

        bool Sustained(bool active, float dt, float limit)
        {
            SustainedSeconds = active ? SustainedSeconds + dt : 0f;
            return SustainedSeconds >= limit - 1e-4f;
        }

        static bool HasVisibleEnemyWithin(Simulation sim, Unit unit, float maxDist)
        {
            float rSq = maxDist * maxDist;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other.Kind != UnitKind.Hero || !sim.AreHostile(other, unit) || !other.IsAlive || other.IsHiddenFromMap)
                    continue;
                if (Vector2.DistanceSquared(unit.Position, other.Position) <= rSq
                    && sim.IsVisibleTo(other, unit) && !sim.IsCamouflagedFrom(other, unit))
                    return true;
            }
            return false;
        }

        static bool FacesVisibleEnemy(Simulation sim, Unit unit, float maxDist, bool back)
        {
            var fwd = Simulation.SafeForward(unit);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other.Kind != UnitKind.Hero || !sim.AreHostile(other, unit) || !other.IsAlive || other.IsHiddenFromMap)
                    continue;
                var dir = Simulation.SafeDirection(unit.Position, other.Position, default, out double dist);
                if (dist < 1e-3 || dist > maxDist) continue;
                float dot = Vector2.Dot(fwd, dir);
                if ((back ? -dot : dot) >= RohanBookData.FacingDot
                    && sim.IsVisibleTo(other, unit) && !sim.IsCamouflagedFrom(other, unit))
                    return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((byte)Condition);
            w.Write((byte)Effect);
            w.Write((byte)Power);
            w.Write(RuleSlot);
            w.Write(ArmRemaining);
            w.Write(SustainedSeconds);
            w.Write(DamageTaken);
            w.Write(LastAttackerId);
        }

        internal override void Read(BinaryReader r)
        {
            byte cond = r.ReadByte();
            byte eff = r.ReadByte();
            byte pow = r.ReadByte();
            byte ruleSlot = r.ReadByte();
            float arm = r.ReadSingle();
            float sustained = r.ReadSingle();
            float dmgTaken = r.ReadSingle();
            int lastAtk = r.ReadInt32();
            if (!RohanBookData.IsValidAllyCondition(cond)
                || !RohanBookData.IsValidAllyEffect(eff)
                || !RohanBookData.IsValidPower(pow)
                || ruleSlot > RohanBookData.HandSize
                || !(arm >= 0f && arm <= 10f)
                || !(sustained >= 0f && sustained <= 10f)
                || !(dmgTaken >= 0f && dmgTaken <= 100000f)
                || lastAtk < -1)
                throw new InvalidDataException("Bad RohanAllyRuleModifier state.");
            Condition = (RohanAllyCondition)cond;
            Effect = (RohanAllyEffect)eff;
            Power = (RohanBookPower)pow;
            RuleSlot = ruleSlot;
            ArmRemaining = arm;
            SustainedSeconds = sustained;
            DamageTaken = dmgTaken;
            LastAttackerId = lastAtk;
        }
    }

    /// <summary>Shared barrier base for Rohan's Beneficial Art shields (Plot Armor &amp; W ally throw barrier).</summary>
    public abstract class RohanBarrierBuffModifier : Modifier
    {
        public float Barrier { get; internal set; }
        public float MaxBarrier { get; internal set; }
        public float TotalDuration { get; internal set; }

        public override float BarrierAmount => Barrier;
        public override float BarrierMaxAmount => MaxBarrier;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override float AbsorbBarrier(float amount)
        {
            if (!(amount > 0f) || !(Barrier > 0f)) return 0f;
            float absorbed = Math.Min(Barrier, amount);
            Barrier -= absorbed;
            if (Barrier <= 1e-4f) Barrier = 0f;
            return absorbed;
        }

        internal override float RefundBarrier(float amount)
        {
            if (!(amount > 0f) || !(MaxBarrier > 0f)) return 0f;
            float space = Math.Max(0f, MaxBarrier - Barrier);
            float refunded = Math.Min(space, amount);
            Barrier += refunded;
            return refunded;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Barrier <= 1e-4f) return true;
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Barrier);
            w.Write(MaxBarrier);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float b = r.ReadSingle();
            float mb = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(b >= 0f && b <= 100000f) || !(mb >= 0f && mb <= 100000f) || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanBarrierBuffModifier state.");
            Barrier = b;
            MaxBarrier = mb;
            TotalDuration = total;
        }
    }

    /// <summary>«Сюжетная броня» (Plot Armor): 4.5x INT damage barrier (6 s) from Beneficial Art.</summary>
    public sealed class RohanPlotArmorModifier : RohanBarrierBuffModifier
    {
        public static RohanPlotArmorModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanPlotArmorModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }
    }

    /// <summary>3.0x INT ally throw barrier (3 s) granted by Rohan W when Beneficial Art is unlocked.</summary>
    public sealed class RohanWAllyBarrierModifier : RohanBarrierBuffModifier
    {
        public static RohanWAllyBarrierModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanWAllyBarrierModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }
    }

    /// <summary>«Протагонист» (Protagonist): +15 all stats and +1 LVL on the next non-combo combat skill/dash (6 s).</summary>
    public sealed class RohanProtagonistModifier : Modifier
    {
        public float AllStatsBonusValue { get; internal set; } = RohanTalents.ProtagonistAllStatsBonus;
        public int LevelBonusValue { get; internal set; } = RohanTalents.ProtagonistLevelBonus;
        public bool LevelChargeAvailable { get; internal set; } = true;
        public float TotalDuration { get; internal set; } = RohanTalents.BeneficialArtDuration;

        public static RohanProtagonistModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanProtagonistModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float StrengthBonus => AllStatsBonusValue;
        public override float AgilityBonus => AllStatsBonusValue;
        public override float IntelligenceBonus => AllStatsBonusValue;
        public override int CombatLevelBonus => LevelChargeAvailable ? LevelBonusValue : 0;
        public override bool CombatLevelAppliesToItems => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void OnParentAbilityExecuted(Simulation sim, Unit parent, Ability ability)
        {
            if (!LevelChargeAvailable || ability == null || ability.IsCombo || parent == null) return;
            if (ability.EffectiveCombatLevel(parent) == 0 && parent.CombatLevelBonusFor(0) > 0) return;
            bool isCombatOrDash = ability.HasCombatLevel
                || ability.DamageKindFor(parent) != DamageKind.None
                || (parent.Dash != null && parent.Dash.AbilityIndex == parent.abilities.IndexOf(ability));
            if (isCombatOrDash)
                LevelChargeAvailable = false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(AllStatsBonusValue);
            w.Write((byte)Math.Clamp(LevelBonusValue, 0, 5));
            w.Write(LevelChargeAvailable);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float stats = r.ReadSingle();
            byte lvl = r.ReadByte();
            bool charge = r.ReadBoolean();
            float total = r.ReadSingle();
            if (!(stats >= 0f && stats <= 1000f) || lvl > 5 || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanProtagonistModifier state.");
            AllStatsBonusValue = stats;
            LevelBonusValue = lvl;
            LevelChargeAvailable = charge;
            TotalDuration = total;
        }
    }

    /// <summary>«Монтаж» (Montage): 1.6x cooldown recovery rate and +40 move speed (6 s).</summary>
    public sealed class RohanMontageModifier : Modifier
    {
        public float CooldownRate { get; internal set; } = RohanTalents.MontageCooldownRate;
        public float MoveSpeedBonusValue { get; internal set; } = RohanTalents.MontageMoveSpeedBonus;
        public float TotalDuration { get; internal set; } = RohanTalents.BeneficialArtDuration;

        public static RohanMontageModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanMontageModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float CooldownTickRateMultiplier => CooldownRate;
        public override float MoveSpeedBonus => MoveSpeedBonusValue;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(CooldownRate);
            w.Write(MoveSpeedBonusValue);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float rate = r.ReadSingle();
            float ms = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(rate >= 0.1f && rate <= 10f) || !(ms >= 0f && ms <= 2000f) || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanMontageModifier state.");
            CooldownRate = rate;
            MoveSpeedBonusValue = ms;
            TotalDuration = total;
        }
    }

    /// <summary>«Второе дыхание» (Second Wind): 30% hero-damage lifesteal (6 s) paired with an instant 4x INT heal.</summary>
    public sealed class RohanSecondWindModifier : Modifier
    {
        public float LifestealFraction { get; internal set; } = RohanTalents.SecondWindLifestealFraction;
        public float TotalDuration { get; internal set; } = RohanTalents.BeneficialArtDuration;

        public static RohanSecondWindModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanSecondWindModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void OnParentDealtHeroDamage(Simulation sim, Unit parent, Unit victimHero, float dealtDamage)
        {
            if (sim == null || !sim.IsAuthority || parent == null || !parent.IsAlive || !(dealtDamage > 0f)) return;
            if (LifestealFraction > 0f)
                sim.Heal(parent, dealtDamage * LifestealFraction);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(LifestealFraction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float ls = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(ls >= 0f && ls <= 5f) || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanSecondWindModifier state.");
            LifestealFraction = ls;
            TotalDuration = total;
        }
    }

    /// <summary>«За кадром» (Offscreen): 2.5 s stealth + running ink decoy, plus 6 s +25% move speed &amp; slow immunity.</summary>
    public sealed class RohanOffscreenModifier : Modifier
    {
        public float MoveSpeedBonusPercent { get; internal set; } = RohanTalents.OffscreenMoveSpeedPercent;
        public int DecoyUnitId { get; internal set; } = -1;
        public float DecoyRemaining { get; internal set; }
        public float TotalDuration { get; internal set; } = RohanTalents.BeneficialArtDuration;

        public static RohanOffscreenModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanOffscreenModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float MoveSpeedPercent => MoveSpeedBonusPercent;
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (DecoyRemaining > 0f)
            {
                DecoyRemaining = Math.Max(0f, DecoyRemaining - dt);
                if (DecoyRemaining <= 1e-4f)
                    DismissDecoy(sim);
            }
            bool ended = base.StepModifier(sim, unit, dt, ref syncTime);
            if (ended) DismissDecoy(sim);
            return ended;
        }

        internal override void OnDispelled(Simulation sim, Unit target) => DismissDecoy(sim);

        void DismissDecoy(Simulation sim)
        {
            if (sim != null && sim.IsAuthority && DecoyUnitId >= 0
                && sim.GetUnit(DecoyUnitId) is Unit decoy
                && decoy.Kind == UnitKind.Decoy && decoy.Loadout == Loadouts.HeroDecoy)
            {
                decoy.MoveTarget = null;
                decoy.Health = 0f;
            }
            DecoyUnitId = -1;
            DecoyRemaining = 0f;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MoveSpeedBonusPercent);
            w.Write(DecoyUnitId);
            w.Write(DecoyRemaining);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float ms = r.ReadSingle();
            int decoyId = r.ReadInt32();
            float decoyRem = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(ms >= 0f && ms <= 500f) || decoyId < -1
                || !(decoyRem >= 0f && decoyRem <= 60f) || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanOffscreenModifier state.");
            MoveSpeedBonusPercent = ms;
            DecoyUnitId = decoyId;
            DecoyRemaining = decoyRem;
            TotalDuration = total;
        }
    }

    /// <summary>«Всеведущий сценарий» (Omniscient Script): 750 u True Sight aura and +15% damage vs visible enemies (6 s).</summary>
    public sealed class RohanOmniscientModifier : Modifier
    {
        public float TrueSightRadius { get; internal set; } = RohanTalents.OmniscientTrueSightRadius;
        public float VisibleDamagePercent { get; internal set; } = RohanTalents.OmniscientVisibleDamagePercent;
        public float TotalDuration { get; internal set; } = RohanTalents.BeneficialArtDuration;

        public static RohanOmniscientModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RohanOmniscientModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        public override float TrueSightAuraRadius => TrueSightRadius;
        public override float OutgoingDamageFactorAgainst(Unit target)
        {
            var sim = Parent?.ownerSim;
            if (sim != null && target != null && sim.AreHostile(Parent, target)
                && sim.IsVisibleTo(target, Parent) && !sim.IsCamouflagedFrom(target, Parent))
                return 1f + VisibleDamagePercent * 0.01f;
            return 1f;
        }
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs;

        internal override void Write(BinaryWriter w)
        {
            w.Write(TrueSightRadius);
            w.Write(VisibleDamagePercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float ts = r.ReadSingle();
            float dmg = r.ReadSingle();
            float total = r.ReadSingle();
            if (!(ts >= 0f && ts <= 3000f) || !(dmg >= 0f && dmg <= 500f) || !(total >= 0f && total <= 120f))
                throw new InvalidDataException("Bad RohanOmniscientModifier state.");
            TrueSightRadius = ts;
            VisibleDamagePercent = dmg;
            TotalDuration = total;
        }
    }
}
