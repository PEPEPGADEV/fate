using System;
using System.Collections.Generic;

namespace Fbt.Core
{
    /// <summary>
    /// How the hit being applied reached its target. Dash and projectile hits carry their own LVL and cast;
    /// Acting = any other hook of an ability (a delayed strike, a landing), which only names the ability.
    /// </summary>
    internal enum HitVia : byte { None, Dash, Projectile, Acting }

    /// <summary>The ability whose hook is running now, with the dash or projectile hit behind it if there is one.</summary>
    internal readonly struct ActiveHit
    {
        public readonly HitVia Via;
        public readonly int SourceId;
        public readonly int AbilityIndex;
        public readonly int Level;
        public readonly CastRef Cast;
        public readonly bool LevelLocked;

        public ActiveHit(HitVia via, int sourceId, int abilityIndex, int level, CastRef cast, bool levelLocked = false)
        {
            Via = via;
            SourceId = sourceId;
            AbilityIndex = abilityIndex;
            Level = level;
            Cast = cast;
            LevelLocked = levelLocked;
        }

        public bool IsFrom(Unit unit) => Via != HitVia.None && unit != null && SourceId == unit.Id;
        public bool IsMovingFrom(Unit unit) => Via != HitVia.Acting && IsFrom(unit);
    }

    // Generic combat hooks (CombatHooks.cs): cast identity, clash outcomes for both sides, unbreakable attacks,
    // incoming-hit and control interceptors and kill listeners. No hero code here: abilities opt in through the role interfaces.
    public sealed partial class Simulation
    {
        internal ActiveHit activeHit;
        readonly List<(int ownerId, int abilityIndex, ClashInfo info)> pendingClashOutcomes = new List<(int, int, ClashInfo)>();

        internal ActiveHit PushActiveHit(HitVia via, int sourceId, int abilityIndex, int level, CastRef cast, bool levelLocked = false)
        {
            var previous = activeHit;
            activeHit = new ActiveHit(via, sourceId, abilityIndex, level, cast, levelLocked);
            return previous;
        }

        // A late strike belongs to its own cast even after the unit cast something else; older casts are forgotten
        // (a passive part of an ability may strike long after it).
        const int CastMemoryTicks = 10 * TickRate;

        void NoteCast(Ability ability, Unit target)
        {
            ability.LastCastTick = Tick;
            ability.LastCastTargetId = target?.Id ?? -1;
        }

        /// <summary>
        /// Identity of <paramref name="unit"/>'s cast of ability <paramref name="abilityIndex"/>: the tick that cast started
        /// (<see cref="Unit.LastCastTick"/>; on the authority also after the unit cast something else), else the current tick. Every dash, projectile
        /// and hit of one cast (recasts through <see cref="Ability.TryInterceptCast"/> included) reports the same value.
        /// </summary>
        public CastRef CurrentCast(Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0 || abilityIndex >= unit.abilities.Count) return CastRef.None;
            long tick = unit.LastCastAbility == abilityIndex && unit.LastCastTick >= 0 ? unit.LastCastTick : Tick;
            long own = unit.abilities[abilityIndex].LastCastTick;
            if (tick == Tick && IsAuthority && own >= 0 && Tick - own <= CastMemoryTicks) tick = own;
            return new CastRef(unit.Id, abilityIndex, (int)tick);
        }

        public CastRef CurrentCast(Unit unit, Ability ability) =>
            unit == null || ability == null ? CastRef.None : CurrentCast(unit, unit.abilities.IndexOf(ability));

        /// <summary>The ability behind <paramref name="attacker"/>'s current hit, or -1 (outside ability hooks only a guess).</summary>
        internal int AttackingAbilityIndex(Unit attacker, Ability hint)
        {
            if (attacker == null) return -1;
            int index = hint != null ? attacker.abilities.IndexOf(hint) : -1;
            if (index >= 0) return index;
            if (activeHit.IsMovingFrom(attacker)) return activeHit.AbilityIndex;
            // Same chain as Unit.LastDamageAbilityCode in ApplyDamage, then a running cast. A code of another unit's hook is not ours.
            if (CodeNames(attacker)) return activeDamageAbilityCode;
            if (activeHit.IsFrom(attacker)) return activeHit.AbilityIndex;
            if (attacker.Dash != null && attacker.Dash.AbilityIndex >= 0) return attacker.Dash.AbilityIndex;
            if (attacker.LastExecuteTick == Tick && attacker.LastExecuteAbility >= 0) return attacker.LastExecuteAbility;
            return attacker.Casting != null ? attacker.abilities.IndexOf(attacker.Casting) : -1;
        }

        bool CodeNames(Unit attacker) =>
            activeDamageAbilityCode >= 0 && activeDamageAbilityCode < attacker.abilities.Count
            && (activeHit.Via == HitVia.None || activeHit.IsFrom(attacker));

        CastRef CastOfAttack(Unit attacker, int abilityIndex)
        {
            if (attacker == null || abilityIndex < 0) return CastRef.None;
            if (activeHit.IsFrom(attacker) && activeHit.AbilityIndex == abilityIndex && activeHit.Cast.IsValid) return activeHit.Cast;
            if (attacker.Dash is DashState d && d.AbilityIndex == abilityIndex && d.Cast.IsValid) return d.Cast;
            return CurrentCast(attacker, abilityIndex);
        }

        // ---- Incoming hit interceptors (evasion / counters) ----

        // Skill hits, and item hits for those who want them: damage over time, basic attacks, passive procs and Master
        // skills never ask (DamageSourceKind). Masters never intercept. Authority-only like ApplyDamage itself.
        bool TryInterceptIncomingHit(Unit source, Unit target, ref float amount, ref float preResistanceAmount)
        {
            bool item = activeDamageSource == DamageSourceKind.Item;
            if ((!item && activeDamageSource != DamageSourceKind.Ability)
                || activeDamageFromMaster || source == null || source.Kind == UnitKind.Master
                || target.Kind == UnitKind.Master) return false;
            float before = amount;
            bool asked = false;
            IncomingHit hit = default;
            for (int i = 0; i < target.abilities.Count; i++)
            {
                if (!(target.abilities[i] is IIncomingHitInterceptor interceptor) || (item && !interceptor.InterceptsItems)) continue;
                if (!asked) { hit = item ? DescribeItemHit(source) : DescribeIncomingHit(source, target); asked = true; }
                if (interceptor.InterceptHit(this, target, in hit, ref amount)) return true;
            }
            if (!asked || amount == before) return false;
            if (!(amount > 0f) || float.IsInfinity(amount)) return true;
            if (preResistanceAmount >= 0f) preResistanceAmount *= amount / before;
            return false;
        }

        /// <summary>
        /// Stuns and knockbacks of an enemy skill, with or without damage (<see cref="IIncomingControlInterceptor"/>). The engine asks
        /// by itself; a grab that moves its victim or adds its hold past <see cref="ApplyModifier{T}"/> must ask here first.
        /// </summary>
        internal bool IsSkillControlIntercepted(Unit source, Unit target, Ability sourceAbility)
        {
            if (!IsAuthority || source == null || target == null || !SkillOpponent(source, target)
                || activeDamageFromMaster || source.Kind == UnitKind.Master
                || activeDamageSource != DamageSourceKind.Ability || target.Kind == UnitKind.Master) return false;
            bool asked = false;
            IncomingHit hit = default;
            for (int i = 0; i < target.abilities.Count; i++)
            {
                if (!(target.abilities[i] is IIncomingControlInterceptor interceptor)) continue;
                if (!asked)
                {
                    int index = ControlAbilityIndex(source, sourceAbility);
                    if (index < 0) return false;
                    hit = DescribeIncomingHit(source, target, index);
                    asked = true;
                }
                if (interceptor.InterceptControl(this, target, in hit)) return true;
            }
            return false;
        }

        // shortcut: item and Master control carries no source kind, so only certain attributions count (no running dash
        // or cast guess); an item stun landing inside a skill hook or on the tick its hero executes a skill is read as that skill.
        int ControlAbilityIndex(Unit source, Ability sourceAbility)
        {
            int index = sourceAbility != null ? source.abilities.IndexOf(sourceAbility) : -1;
            if (index >= 0) return index;
            if (activeHit.IsMovingFrom(source)) return activeHit.AbilityIndex;
            if (CodeNames(source)) return activeDamageAbilityCode;
            if (activeHit.IsFrom(source)) return activeHit.AbilityIndex;
            return source.LastExecuteTick == Tick ? source.LastExecuteAbility : -1;
        }

        // The thrower may be in the middle of a skill: an item hit never names it.
        IncomingHit DescribeItemHit(Unit source) =>
            new IncomingHit(source, -1, activeHit.IsMovingFrom(source) && activeHit.Level > 0 ? activeHit.Level : IncomingHit.UnknownLevel,
                targeted: false, CastRef.None, DamageSourceKind.Item);

        IncomingHit DescribeIncomingHit(Unit source, Unit target) =>
            DescribeIncomingHit(source, target, AttackingAbilityIndex(source, null));

        IncomingHit DescribeIncomingHit(Unit source, Unit target, int index)
        {
            bool moving = activeHit.IsMovingFrom(source);
            var ability = index >= 0 && index < source.abilities.Count ? source.abilities[index] : null;
            int level = moving ? activeHit.Level : ability?.HitLevel(source) ?? IncomingHit.UnknownLevel;
            if (level <= 0 && ability?.HasCombatLevelFor(source) != true) level = IncomingHit.UnknownLevel;
            else if (level >= 0 && !(moving && activeHit.LevelLocked))
            {
                int clampDelta = moving && activeHit.Via == HitVia.Dash && source.Dash != null ? source.Dash.Params.LevelClampDelta : 0;
                level = BoostLevelAgainst(source, target, level, clampDelta, minLevel: 0);
            }
            // shortcut: "targeted" = the ability's latest cast had this unit as its unit target and the hit is not a dash
            // or projectile hit; an area hit of a unit-targeted cast also counts when it lands on that unit.
            bool targeted = !moving && ability != null && ability.LastCastTargetId == target.Id
                && !(source.Dash != null && source.Dash.AbilityIndex == index);
            return new IncomingHit(source, index, level, targeted, CastOfAttack(source, index), activeDamageSource);
        }

        // ---- Kill listeners ----

        // Read before Kill: it clears LastDamageAbilityCode. Listeners run after it (victim dead, HeroKilled emitted).
        void KillWithCredit(Unit victim, Unit attackerHero)
        {
            int ability = victim.LastDamageAbilityCode;
            Kill(victim);
            if (!victim.IsAlive && victim.Kind == UnitKind.Objective && victim.Loadout == Loadouts.AngraGrail)
                OnAngraBossKilled(victim, attackerHero);
            if (!victim.IsAlive && attackerHero != null && victim.Kind == UnitKind.Hero && AreHostile(attackerHero, victim))
                NotifyKillListeners(attackerHero, victim, ability);
        }

        void NotifyKillListeners(Unit killer, Unit victim, int abilityIndex)
        {
            for (int i = 0; i < killer.abilities.Count; i++)
                if (killer.abilities[i] is IKillListener listener)
                    listener.OnOwnerKilledUnit(this, killer, victim, abilityIndex);
            var master = GetMaster(killer);
            if (master != null && !MasterCore.IsPermanentlyDead(master))
            {
                for (int i = 0; i < master.abilities.Count; i++)
                    if (master.abilities[i] is IKillListener masterListener)
                        masterListener.OnOwnerKilledUnit(this, killer, victim, abilityIndex);
            }
        }

        // ---- Unbreakable attacks ----

        /// <summary>
        /// True when <paramref name="unit"/>'s dash is unbreakable and so survives this clash; a lost clash scales its
        /// damage (<see cref="DashState.ClashDamageScale"/>, min with earlier losses). <paramref name="opponentAttackId"/>
        /// (an attack clock id, or -1 for a defense) is remembered so the pair never clashes again.
        /// </summary>
        internal bool KeepsUnbreakableDash(Unit unit, bool lost, int opponentAttackId, bool opponentIsCombo = false)
        {
            var dash = unit?.Dash;
            if (dash == null || dash.AbilityIndex < 0 || dash.AbilityIndex >= unit.abilities.Count
                || !(unit.abilities[dash.AbilityIndex] is IUnbreakableAttack attack) || !attack.IsUnbreakable(unit, dash))
                return false;
            if (opponentIsCombo && !unit.abilities[dash.AbilityIndex].IsComboFor(unit))
                return false;
            if (lost)
            {
                float scale = attack.LostClashDamageScale(unit, dash);
                dash.ClashDamageScale = Math.Min(dash.ClashDamageScale, scale >= 0f ? scale : 0f);
            }
            if (opponentAttackId > 0 && dash.clashedAttackIds.Count < MaxDashClashedAttacks && !dash.clashedAttackIds.Contains(opponentAttackId))
                dash.clashedAttackIds.Add(opponentAttackId);
            return true;
        }

        // ---- Evaded clashes (IClashEvader) ----

        internal bool EvadesClash(Unit unit, int level, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentAttackId, int opponentLevel)
        {
            if (!IsAuthority || opponent == null || opponent.Kind == UnitKind.Master || !(unit?.Dash is DashState dash)) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (!(unit.abilities[i] is IClashEvader evader) || !evader.EvadesClash(this, unit, level, opponent, opponentAbility, in opponentCast, opponentLevel)) continue;
                if (opponentAttackId > 0 && dash.clashedAttackIds.Count < MaxDashClashedAttacks && !dash.clashedAttackIds.Contains(opponentAttackId))
                    dash.clashedAttackIds.Add(opponentAttackId);
                return true;
            }
            return false;
        }

        // ---- Clash outcomes ----

        static ClashOutcome Opposite(ClashOutcome outcome) =>
            outcome == ClashOutcome.Won ? ClashOutcome.Lost : outcome == ClashOutcome.Lost ? ClashOutcome.Won : ClashOutcome.Tied;

        void DescribeProjectileAttack(Projectile p, out Unit attacker, out int abilityIndex, out CastRef cast)
        {
            var source = GetUnit(p.SourceId);
            attacker = EffectiveProjectileAttacker(p, source);
            // A parried projectile attacks for its parrier, whose ability did not launch it.
            bool own = attacker != null && attacker == source && p.SourceItem == ItemId.None;
            abilityIndex = own ? p.AbilityIndex : -1;
            cast = own ? p.Cast : CastRef.None;
        }

        internal void QueueClashOutcome(Unit a, DashState da, ClashOutcome aOutcome, Unit b, DashState db, bool viaDefense, int defenseLevel = 0) =>
            QueueClashOutcome(a, da?.AbilityIndex ?? -1, da?.Cast ?? CastRef.None, aOutcome, b, db?.AbilityIndex ?? -1, db?.Cast ?? CastRef.None, viaDefense, defenseLevel);

        // Attack clashes are queued and delivered after the whole clash pass (listeners may start or end attacks).
        internal void QueueClashOutcome(Unit a, int aAbility, CastRef aCast, ClashOutcome aOutcome, Unit b, int bAbility, CastRef bCast, bool viaDefense, int defenseLevel = 0)
        {
            if (a == null || b == null) return;
            pendingClashOutcomes.Add((a.Id, aAbility, new ClashInfo(b.Id, bAbility, bCast, aOutcome, viaDefense, defenseLevel)));
            pendingClashOutcomes.Add((b.Id, bAbility, new ClashInfo(a.Id, aAbility, aCast, Opposite(aOutcome), viaDefense, defenseLevel)));
        }

        internal void ClearPendingClashOutcomes() => pendingClashOutcomes.Clear();

        internal void FlushClashOutcomes()
        {
            if (pendingClashOutcomes.Count == 0) return;
            int idx = 0;
            try
            {
                while (idx < pendingClashOutcomes.Count)
                {
                    var (ownerId, abilityIndex, info) = pendingClashOutcomes[idx++];
                    NotifyClashListeners(GetUnit(ownerId), abilityIndex, info);
                }
            }
            finally
            {
                pendingClashOutcomes.Clear();
            }
        }

        /// <summary>
        /// An attack met a defense (dash, projectile or <see cref="ResolveDefense"/> hit): block/parry = the defender
        /// won, pierce = the attacker won. Delivered at once, like the defense's own parry/pierce callbacks.
        /// </summary>
        void ReportDefenseClash(Unit defender, DefenseModifier defense, DefenseResult result, Unit attacker, int attackerAbility, CastRef attackerCast)
        {
            if (defender == null || attacker == null || defense == null || result == DefenseResult.NoDefense) return;
            var defenderOutcome = result == DefenseResult.Pierced ? ClashOutcome.Lost : ClashOutcome.Won;
            int defenseAbility = defense.SourceAbility >= 0 && defense.SourceAbility < defender.abilities.Count ? defense.SourceAbility : -1;
            var defenseCast = CurrentCast(defender, defenseAbility);
            int defenseLevel = BoostLevelAgainst(defender, attacker, defense.Level, minLevel: 0, isItem: defense.SourceAbility < 0);
            NotifyClashListeners(defender, defenseAbility, new ClashInfo(attacker.Id, attackerAbility, attackerCast, defenderOutcome, viaDefense: true, defenseLevel));
            NotifyClashListeners(attacker, attackerAbility, new ClashInfo(defender.Id, defenseAbility, defenseCast, Opposite(defenderOutcome), viaDefense: true, defenseLevel));
        }

        void NotifyClashListeners(Unit owner, int ownAbilityIndex, in ClashInfo info)
        {
            if (owner == null) return;
            var own = ownAbilityIndex >= 0 && ownAbilityIndex < owner.abilities.Count ? owner.abilities[ownAbilityIndex] : null;
            for (int i = 0; i < owner.abilities.Count; i++)
                if (owner.abilities[i] is IClashOutcomeListener listener)
                    listener.OnClashOutcome(this, owner, own, in info);
        }
    }
}
