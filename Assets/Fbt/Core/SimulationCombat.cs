using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    internal enum DamageSourceKind : byte
    {
        Ability = 0,
        Item = 1,
        Master = 2,
        BasicAttack = 3,
        DamageOverTime = 4,
        Proc = 5,
    }

    public sealed partial class Simulation
    {
        /// <summary>Recent-damage window (simulated seconds) during which an enemy hero earns an assist on kill.</summary>
        public const float AssistWindowSeconds = 15f;

        internal const int ElectrifiedPropDamageCode = -10000;
        internal const int BleedDamageCode = -(int)ItemId.VespaRelic - 2;

        internal static int ItemDamageCode(ItemId itemId) => -(int)itemId - 2;

        internal int activeDamageAbilityCode = int.MinValue;
        internal bool activeDamageFromMaster;
        internal bool activeDamageIsCombo;
        internal bool IsCurrentActionCombo => activeDamageIsCombo;
        internal DamageSourceKind activeDamageSource;
        internal bool IsCurrentDamageOverTime => activeDamageSource == DamageSourceKind.DamageOverTime;
        internal bool activeDamageIsProjectile;
        internal Vector2? activeDamageTravelDir;
        readonly List<int> killAssisters = new List<int>(8);

        internal readonly struct DamageAttributionScope : IDisposable
        {
            readonly Simulation sim;
            readonly int prevCode;
            readonly bool prevMaster;
            readonly bool prevCombo;
            readonly ActiveHit prevHit;
            readonly DamageSourceKind prevSource;
            readonly bool restoreSource;

            internal DamageAttributionScope(Simulation sim, int code, bool fromMaster, bool isCombo)
            {
                this.sim = sim;
                prevHit = sim.activeHit;
                prevCode = sim.activeDamageAbilityCode;
                prevMaster = sim.activeDamageFromMaster;
                prevCombo = sim.activeDamageIsCombo;
                prevSource = sim.activeDamageSource;
                restoreSource = false;
                sim.activeDamageAbilityCode = code;
                sim.activeDamageFromMaster = fromMaster;
                sim.activeDamageIsCombo = isCombo;
            }

            internal DamageAttributionScope(Simulation sim, int code, bool fromMaster, bool isCombo, DamageSourceKind source)
            {
                this.sim = sim;
                prevHit = sim.activeHit;
                prevCode = sim.activeDamageAbilityCode;
                prevMaster = sim.activeDamageFromMaster;
                prevCombo = sim.activeDamageIsCombo;
                prevSource = sim.activeDamageSource;
                restoreSource = true;
                sim.activeDamageAbilityCode = code;
                sim.activeDamageFromMaster = fromMaster;
                sim.activeDamageIsCombo = isCombo;
                sim.activeDamageSource = source;
            }

            public void Dispose()
            {
                sim.activeDamageAbilityCode = prevCode;
                sim.activeDamageFromMaster = prevMaster;
                sim.activeDamageIsCombo = prevCombo;
                sim.activeHit = prevHit;
                if (restoreSource) sim.activeDamageSource = prevSource;
            }
        }

        /// <summary>
        /// Wraps every ability hook: the damage code, the combo flag and <see cref="activeHit"/> name the ability that strikes,
        /// even when the unit already does something else. A dash or projectile hit of the same ability keeps its LVL and cast.
        /// </summary>
        internal DamageAttributionScope BeginAbilityDamageScope(Unit owner, int abilityIndex)
        {
            bool isMaster = owner != null && owner.Kind == UnitKind.Master;
            bool isCombo = owner != null && abilityIndex >= 0 && abilityIndex < owner.abilities.Count
                && owner.abilities[abilityIndex].IsComboFor(owner);
            var scope = isMaster
                ? new DamageAttributionScope(this, abilityIndex, true, isCombo, DamageSourceKind.Master)
                : new DamageAttributionScope(this, abilityIndex, false, isCombo);
            ActFor(owner, abilityIndex);
            return scope;
        }

        internal DamageAttributionScope BeginAbilityDamageScope(Unit owner, Ability ability)
        {
            int index = owner != null && ability != null ? owner.abilities.IndexOf(ability) : int.MinValue;
            bool isMaster = owner != null && owner.Kind == UnitKind.Master;
            bool isCombo = ability != null && ability.IsComboFor(owner);
            var scope = isMaster
                ? new DamageAttributionScope(this, index, true, isCombo, DamageSourceKind.Master)
                : new DamageAttributionScope(this, index, false, isCombo);
            ActFor(owner, index);
            return scope;
        }

        /// <summary>Same as <see cref="BeginAbilityDamageScope(Unit, int)"/>.</summary>
        internal DamageAttributionScope Acting(Unit unit, int abilityIndex) => BeginAbilityDamageScope(unit, abilityIndex);

        internal DamageAttributionScope Acting(Unit unit, Ability ability) => BeginAbilityDamageScope(unit, ability);

        void ActFor(Unit owner, int abilityIndex)
        {
            if (owner == null || abilityIndex < 0) activeHit = default;
            else if (!activeHit.IsFrom(owner) || activeHit.AbilityIndex != abilityIndex)
                activeHit = new ActiveHit(HitVia.Acting, owner.Id, abilityIndex, 0, CastRef.None);
        }

        internal DamageAttributionScope BeginDamageScope(int code, bool fromMaster = false, bool isCombo = false) =>
            new DamageAttributionScope(this, code, fromMaster, isCombo);

        internal DamageAttributionScope BeginItemDamageScope(ItemId itemId, DamageSourceKind source = DamageSourceKind.Item) =>
            new DamageAttributionScope(this, ItemDamageCode(itemId), fromMaster: false, isCombo: false, source: source);

        internal DamageAttributionScope BeginMasterDamageScope(Unit master, Ability ability) =>
            new DamageAttributionScope(this, master != null && ability != null ? master.abilities.IndexOf(ability) : int.MinValue,
                fromMaster: true, isCombo: ability != null && ability.IsCombo, source: DamageSourceKind.Master);

        internal DamageAttributionScope BeginDamageSourceScope(DamageSourceKind source) =>
            new DamageAttributionScope(this, activeDamageAbilityCode, activeDamageFromMaster, activeDamageIsCombo, source);

        internal DamageAttributionScope BeginDamageScope(int code, DamageSourceKind source, bool fromMaster = false, bool isCombo = false) =>
            new DamageAttributionScope(this, code, fromMaster, isCombo, source);

        internal bool IsComboStun(Unit caster, Modifier stunModifier)
        {
            if (activeDamageIsCombo) return true;
            if (caster != null && activeDamageAbilityCode >= 0 && activeDamageAbilityCode < caster.abilities.Count
                && caster.abilities[activeDamageAbilityCode].IsComboFor(caster))
                return true;
            return false;
        }

        void RecordHeroKillStats(Unit victim, Unit killer)
        {
            victim.Deaths = (ushort)Math.Min(ushort.MaxValue, victim.Deaths + 1);
            int killerId = -1;
            if (killer != null)
            {
                killer.Kills = (ushort)Math.Min(ushort.MaxValue, killer.Kills + 1);
                killerId = killer.Id;
            }
            killAssisters.Clear();
            if (victim.recentDamageTicks.Count > 0)
            {
                long assistWindowTicks = (long)MathF.Ceiling(AssistWindowSeconds * TickRate);
                foreach (var kv in victim.recentDamageTicks)
                {
                    if (kv.Key == killerId || Tick - kv.Value > assistWindowTicks) continue;
                    var assister = GetUnit(kv.Key);
                    if (assister != null && IsRoundHero(assister) && AreHostile(assister, victim))
                    {
                        assister.Assists = (ushort)Math.Min(ushort.MaxValue, assister.Assists + 1);
                        killAssisters.Add(assister.Id);
                    }
                }
                victim.recentDamageTicks.Clear();
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IHeroKillListener listener)
                    {
                        using (BeginAbilityDamageScope(u, a))
                            listener.OnAnyHeroKilled(this, u, victim, killer, killAssisters);
                    }
            }
            killAssisters.Clear();
        }

        public void Dispel(Unit target, bool strong, bool buffs = false, bool debuffs = true)
        {
            if (!IsAuthority || target == null || !target.IsAlive) return;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
            {
                if (i >= target.modifiers.Count) continue;
                var m = target.modifiers[i];
                if (!m.CanDispel(strong, buffs, debuffs)) continue;
                target.modifiers.RemoveAt(i);
                m.OnDispelled(this, target);
            }
            if (debuffs)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (!AreHostile(units[i], target)) continue;
                    for (int a = 0; a < units[i].abilities.Count; a++)
                    {
                        using (BeginAbilityDamageScope(units[i], a))
                            units[i].abilities[a].OnEnemyDispelled(this, units[i], target, strong);
                    }
                }
            }
        }

        /// <summary>True when a modifier on <paramref name="attacker"/> forbids attacking or harming <paramref name="target"/>.</summary>
        public bool IsHarmPrevented(Unit attacker, Unit target)
        {
            if (attacker == null || target == null || attacker == target) return false;
            for (int i = 0; i < attacker.modifiers.Count; i++)
                if (attacker.modifiers[i].PreventsHarmingUnit(this, attacker, target))
                    return true;
            // A companion, master, or summon delivers attacks/effects on behalf of its owner hero.
            if (attacker.Kind != UnitKind.Hero && GetHero(attacker) is Unit owner && owner != attacker)
                return IsHarmPrevented(owner, target);
            return false;
        }

        /// <summary>True when a modifier on <paramref name="caster"/> disables <paramref name="ability"/> or forbids casting it with <paramref name="target"/>.</summary>
        public bool IsAbilityCastBlockedByModifiers(Unit caster, Ability ability, CastTarget target, out string reason)
        {
            reason = null;
            if (caster == null || ability == null) return false;
            int slotAbilityIndex = caster.abilities.IndexOf(ability.CastFrom ?? ability);
            if (slotAbilityIndex >= 0 && ActiveForm(caster, slotAbilityIndex) != ability)
            {
                for (int i = 0; i < caster.abilities.Count; i++)
                    if (ActiveForm(caster, i) == ability) { slotAbilityIndex = i; break; }
            }
            for (int i = 0; i < caster.modifiers.Count; i++)
            {
                var m = caster.modifiers[i];
                if (slotAbilityIndex >= 0 && m.DisablesAbilitySlot(caster, slotAbilityIndex, ability))
                {
                    reason = m.CastBlockReason(this, caster, ability, target) ?? "НАВЫК ВЫРВАН";
                    return true;
                }
                if (m.BlocksAbilityCast(this, caster, ability, target))
                {
                    reason = m.CastBlockReason(this, caster, ability, target) ?? "ЗАПРЕТ АТАКИ";
                    return true;
                }
            }
            if (caster.Kind == UnitKind.Master && GetHero(caster) is Unit owner && owner != caster)
            {
                for (int i = 0; i < owner.modifiers.Count; i++)
                {
                    var m = owner.modifiers[i];
                    if (m.BlocksAbilityCast(this, owner, ability, target))
                    {
                        reason = m.CastBlockReason(this, owner, ability, target) ?? "ЗАПРЕТ АТАКИ";
                        return true;
                    }
                }
            }
            return false;
        }

        // A shared-health companion delivers skills for its owner. Neither half may hit its own HP pool.
        bool SkillOpponent(Unit caster, Unit target)
        {
            if (caster == null || target == null || caster.SharesOwner(target)) return false;
            var effectiveCaster = caster.SharesOwnerHealth ? HealthPoolUnit(caster) : caster;
            var effectiveTarget = target.SharesOwnerHealth ? HealthPoolUnit(target) : target;
            if ((effectiveCaster != null && effectiveCaster.PossessedAttackTeam >= 0)
                || (effectiveTarget != null && effectiveTarget.PossessedAttackTeam >= 0))
                return (effectiveCaster ?? caster).IsSkillOpponent(effectiveTarget ?? target);
            return AreHostile(caster, target) || (effectiveCaster ?? caster).IsSkillOpponent(target);
        }

        /// <summary>
        /// Chance roll in [0, 1) of <paramref name="unit"/> on this tick: the same for the same <paramref name="salt"/>, unrelated for
        /// another one. Nothing to serialize, but only the authority may act on it and the client learns the result from the snapshot.
        /// </summary>
        internal float Roll(Unit unit, int salt)
        {
            uint h = unchecked((uint)Tick * 2654435761u ^ (uint)unit.Id * 2246822519u ^ (uint)salt * 3266489917u);
            h = unchecked((h ^ (h >> 16)) * 2246822507u);
            h = unchecked((h ^ (h >> 13)) * 3266489909u);
            h ^= h >> 16;
            return (h >> 8) * (1f / 16777216f);
        }

        /// <summary>Lua TargetingPolicy:CanAffect — unified filter across combo protection, invulnerability, and direct-only protection.</summary>
        public bool CanAffect(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false)
        {
            if (target == null || !target.IsAlive) return false;
            bool friendly = caster != null && !SkillOpponent(caster, target);
            if (!target.IsTargetable && !(friendly && bypassInvulnerability && target.IsHiddenFromMap && target.Kind == UnitKind.Hero))
                return false;
            if (!friendly && (Rounds.Duel.IsPreFight || IsCombatFrozenByRoundEvent || IsBenchedInDuel(target) || IsHarmPrevented(caster, target))) return false;
            if (!friendly && target.IsComboProtected) return false;
            if (!friendly && target.IsProtected && !(bypassInvulnerability && target.Kind == UnitKind.Hero)) return false;
            if (!friendly && target.SharesOwnerHealth && HealthPoolUnit(target) is Unit targetOwner && targetOwner != target)
            {
                if (targetOwner.IsComboProtected) return false;
                if (targetOwner.IsProtected && !bypassInvulnerability) return false;
            }
            if (caster != target && IsDirectOnlyFrom(target, caster) && !isDirect) return false;
            return true;
        }

        public bool CanHitEnemy(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false) =>
            SkillOpponent(caster, target)
            && CanAffect(caster, target, isDirect, bypassInvulnerability);

        public float Heal(Unit target, float amount, bool bypassInterceptors = false)
        {
            if (!IsAuthority || target == null || !target.IsAlive || !(amount > 0f))
                return 0f;
            if (target.SharesOwnerHealth)
                target = HealthPoolUnit(target);
            if (target == null || !target.IsAlive || target.HealingDisabled)
                return 0f;
            float effAmount = amount * target.HealingMultiplier * target.IncomingHealingMultiplier;
            if (!(effAmount > 0f)) return 0f;
            if (!bypassInterceptors && target.Kind == UnitKind.Hero)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == target || u.Kind != UnitKind.Hero || !u.IsAlive || !AreHostile(u, target) || u.ArePassivesDisabled)
                        continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                    {
                        if (u.abilities[a] is IEnemyHealInterceptorAbility interceptor)
                        {
                            using (Acting(u, a))
                            {
                                if (interceptor.TryInterceptEnemyHeal(this, u, target, effAmount))
                                    return 0f;
                            }
                        }
                    }
                }
            }
            float cleansed = 0f;
            float remainingHeal = effAmount;
            for (int i = target.modifiers.Count - 1; i >= 0 && remainingHeal > 1e-4f; i--)
            {
                float absorbed = target.modifiers[i].AbsorbIncomingHeal(this, target, remainingHeal);
                if (absorbed > 0f)
                {
                    cleansed += absorbed;
                    remainingHeal = Math.Max(0f, remainingHeal - absorbed);
                    if (i < target.modifiers.Count && target.modifiers[i].Remaining <= 0f && !target.modifiers[i].InfiniteDuration)
                        target.modifiers.RemoveAt(i);
                }
            }
            float before = target.Health;
            if (remainingHeal > 0f)
            {
                float ceiling = Math.Max(before, target.MaxHealth);
                target.Health = Math.Min(ceiling, target.Health + remainingHeal);
                SyncSharedCompanionHealth(target);
            }
            return (target.Health - before) + cleansed;
        }

        public void ApplyKnockback(Unit target, Unit caster, Vector2 direction, float distance, float duration, float height = 0f,
            bool isDirect = true, Ability source = null, bool passThroughTerrain = false, bool sweepEnemies = false, float startHeight = 0f)
        {
            if ((!IsAuthority && target != caster) || !CanAffect(caster, target, isDirect) || !(duration > 0f) || float.IsInfinity(duration)) return;
            if (target.IsAnchored || IsKnockbackBlocked(target, caster) || IsSkillControlIntercepted(caster, target, source)) return;
            if (target.Knockback is KnockbackState prevKb && prevKb.PassThroughTerrain && Nav != null && Nav.IsLoaded)
                target.Position = SettleOnNav(target.Position, prevKb.StartZone, prevKb.StartComponent);
            // Release vertical/elevated abilities first so they settle inside their safe takeoff component
            // before the generic nav fallback runs.
            DisplaceUnit(target);
            if (!passThroughTerrain && Nav != null && Nav.IsLoaded && !Nav.IsWalkablePoint(target.Position.X, target.Position.Y))
                target.Position = SettleOnNav(target.Position);
            direction = SafeForwardOr(direction, target.Facing);
            float safeDist = distance > 0f && float.IsFinite(distance) ? distance : 0f;
            float safeHeight = height > 0f && float.IsFinite(height) ? height : 0f;
            float safeStartHeight = startHeight > 0f && float.IsFinite(startHeight) ? Math.Min(startHeight, 1200f) : 0f;
            int sourceIdx = source != null && caster != null ? caster.abilities.IndexOf(source) : -1;
            byte startZone = 0;
            ushort startComp = 0;
            if (passThroughTerrain && Nav != null && Nav.IsLoaded)
                Nav.ResolveZoneAndComponent(target.Position, out startZone, out startComp);
            target.Knockback = target.ObtainKnockback(target.Position, target.Position + direction * safeDist, duration,
                caster?.Id ?? target.Id, 0f, safeHeight, sourceIdx, passThroughTerrain, startZone, startComp, sweepEnemies,
                startHeight: safeStartHeight);
        }

        internal bool IsCounterBlocked(Unit attacker, Unit target)
        {
            if (target == null) return false;
            if (target.AllyInterceptBlockTick == Tick && attacker != null && SkillOpponent(attacker, target))
                return true;
            for (int a = 0; a < target.abilities.Count; a++)
                if (target.abilities[a].BlocksSameTickCounterHit(this, target, attacker)) return true;
            return false;
        }

        /// <summary>True when an <see cref="IIncomingHitInterceptor"/> of <paramref name="target"/> intercepted the current enemy skill cast this tick (authority only).</summary>
        internal bool IsSkillFollowUpBlocked(Unit attacker, Unit target, bool includeGraze)
        {
            if (!IsAuthority || attacker == null || target == null
                || activeDamageSource != DamageSourceKind.Ability
                || activeDamageFromMaster || attacker.Kind == UnitKind.Master
                || activeDamageIsCombo) return false;
            int abilityIndex = AttackingAbilityIndex(attacker, null);
            if (abilityIndex < 0) return false;
            var cast = CastOfAttack(attacker, abilityIndex);
            for (int a = 0; a < target.abilities.Count; a++)
                if (target.abilities[a] is IIncomingHitInterceptor interceptor
                    && interceptor.BlocksSameTickAbilityFollowUp(this, target, attacker, abilityIndex, in cast, includeGraze))
                    return true;
            return false;
        }

        /// <summary>True when an <see cref="IIncomingHitInterceptor"/> of the target evaded or grazed the attacker's current skill hit this tick (authority only).</summary>
        internal bool WasHitIntercepted(Unit attacker, Unit target) =>
            IsSkillFollowUpBlocked(attacker, target, includeGraze: true);

        internal bool WasHitCountered(Unit attacker, Unit target, float dealt)
        {
            if (IsAuthority) return dealt <= 0f;
            if (attacker == null || target == null || !CanAffect(attacker, target, isDirect: true)) return true;
            if (IsCounterBlocked(attacker, target)) return true;
            float predictedAmount = lastPredictedDamageTick == Tick
                && lastPredictedDamageSourceId == attacker.Id
                && lastPredictedDamageTargetId == target.Id
                ? lastPredictedDamageAmount
                : float.PositiveInfinity;
            for (int a = 0; a < target.abilities.Count; a++)
                if (target.abilities[a].WillInterceptDamage(this, target, attacker, predictedAmount)) return true;
            return false;
        }

        /// <summary>
        /// True when <paramref name="target"/> is in an active combat dash that beats or ties an attack
        /// of <paramref name="attackLevel"/> (or is combo/stun-immune/deflecting), so non-dash hits or grabs
        /// must not cut or stun the dashing unit before its dash resolves.
        /// </summary>
        internal static bool IsProtectedByActiveDash(Unit caster, Unit target, int attackLevel, int clampDelta = 0,
            bool blocksEqualLevel = true)
        {
            if (target == null || !target.IsAlive || target.IsHiddenFromMap || target.Dash is not DashState td)
                return false;
            if (td.PendingEnd != null || IsEffectivelyStunned(target))
                return false;
            if (td.AbilityIndex >= 0 && td.AbilityIndex < target.abilities.Count)
            {
                var dashAb = target.abilities[td.AbilityIndex];
                if (dashAb.IsComboFor(target) || dashAb.IgnoresStunDuringDash(target, td) || dashAb.DeflectsClashingAttacks(target, td))
                    return true;
            }
            if (td.Params.Level <= 0 && !td.Params.ClashesAtZeroLevel)
                return false;
            int minAtk = caster != null && caster.CombatLevelBonus < 0 ? 0 : 1;
            int atkLvl = BoostLevelAgainst(caster, target, attackLevel, clampDelta, minLevel: minAtk);
            int dashLvl = BoostLevelAgainst(target, caster, td.Params.Level, td.Params.LevelClampDelta,
                minLevel: td.Params.ClashesAtZeroLevel ? 0 : 1);
            return dashLvl > atkLvl || (blocksEqualLevel && dashLvl == atkLvl);
        }

        // Targeted control is not a dash: it may interrupt only weaker, stoppable dashes.
        // Each skill resolves its own shield contact before checking these CC guards.
        internal static bool CanGrabEnemy(Simulation sim, Unit caster, Unit target, int combatLevel, int clampDelta = 0,
            bool maintainingLeash = false)
        {
            if (target == null || !target.IsAlive || target.IsHiddenFromMap) return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored || target.IsProtected)
                return false;
            if (target.Casting != null && target.Casting.IsComboFor(target))
                return false;
            if (IgnoresActiveStun(target) || ReactionCharmModifier.IsStunGuarded(target))
                return false;
            if (sim.IsKnockbackBlocked(target, caster))
                return false;
            // A previously attached leash can stop an equal-level escape at its boundary; acquiring a new hold requires strictly higher level.
            if (IsProtectedByActiveDash(caster, target, combatLevel, clampDelta, blocksEqualLevel: !maintainingLeash))
                return false;
            return true;
        }

        internal bool IsKnockbackBlocked(Unit target, Unit attacker = null)
        {
            if (IsCounterBlocked(attacker, target) || IsSkillFollowUpBlocked(attacker, target, includeGraze: true)) return true;
            EnsureAbilityCapabilities();
            if (!anyKnockbackBlocker) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
                if (!owner.hasKnockbackBlocker) continue;
                uint mask = owner.knockbackBlockerMask;
                while (mask != 0u)
                {
                    int a = TrailingZeroCount32(mask);
                    mask &= mask - 1u;
                    if (a >= owner.abilities.Count) break;
                    var ab = owner.abilities[a];
                    if (ab.BlocksTargetKnockback(owner, target)) return true;
                    if (!activeDamageIsCombo && ab is INonComboKnockbackGuardAbility kbGuard
                        && kbGuard.BlocksNonComboKnockback(this, owner, target))
                        return true;
                }
                if (owner.hasOverflowAbilities)
                {
                    for (int a = 32; a < owner.abilities.Count; a++)
                    {
                        var ab = owner.abilities[a];
                        if (ab.BlocksTargetKnockback(owner, target)) return true;
                        if (!activeDamageIsCombo && ab is INonComboKnockbackGuardAbility kbGuard
                            && kbGuard.BlocksNonComboKnockback(this, owner, target))
                            return true;
                    }
                }
            }
            return false;
        }

        internal void CaptureModifierSource(Unit caster, Ability explicitSource, out ModifierSourceKind kind, out short index)
        {
            if (explicitSource != null && caster != null)
            {
                int explicitIdx = caster.abilities.IndexOf(explicitSource);
                if (explicitIdx >= 0)
                {
                    kind = caster.Kind == UnitKind.Master ? ModifierSourceKind.MasterAbility : ModifierSourceKind.HeroAbility;
                    index = (short)explicitIdx;
                    return;
                }
            }

            int code = activeDamageAbilityCode;
            if (code != int.MinValue && code != ElectrifiedPropDamageCode)
            {
                if (code <= -2)
                {
                    int itemVal = -code - 2;
                    if (itemVal >= 1 && itemVal <= (int)ItemCatalog.MaxItemId)
                    {
                        kind = ModifierSourceKind.Item;
                        index = (short)itemVal;
                        return;
                    }
                }
                else if (code >= 0)
                {
                    kind = activeDamageFromMaster || activeDamageSource == DamageSourceKind.Master
                        ? ModifierSourceKind.MasterAbility
                        : ModifierSourceKind.HeroAbility;
                    index = (short)code;
                    return;
                }
            }

            if (caster != null)
            {
                int fallbackIdx = caster.Dash != null && caster.Dash.AbilityIndex >= 0
                    ? caster.Dash.AbilityIndex
                    : caster.LastExecuteTick == Tick && caster.LastExecuteAbility >= 0
                        ? caster.LastExecuteAbility
                        : -1;
                if (fallbackIdx >= 0)
                {
                    kind = caster.Kind == UnitKind.Master ? ModifierSourceKind.MasterAbility : ModifierSourceKind.HeroAbility;
                    index = (short)fallbackIdx;
                    return;
                }
            }

            kind = ModifierSourceKind.None;
            index = -1;
        }

        /// <summary>
        /// Lua CustomDefense:Apply: replaces the target's regular or persistent defense with a new one. A parry calls
        /// <paramref name="source"/>.OnDefenseParried (Lua on_parry) when the source is the target's own ability.
        /// </summary>
        public DefenseModifier ApplyDefense(Unit target, Unit caster, int level, float duration, float angle, ParryKind parry, Ability source = null, bool persistent = false, bool projectilesOnly = false, bool bypassedByUnitTarget = false, bool interceptsUnitTargetCasts = false)
        {
            bool degradedZero = level == 0 && caster != null && caster.AllowsZeroLevelReduction
                && (source != null ? caster.DefenseLevelBonus : caster.ItemDefenseLevelBonus) < 0;
            if (!IsAuthority || !target.IsAlive || !(duration > 0f) || (level <= 0 && !degradedZero) || !(angle > 0f && angle <= 360f)) return null;
            int cappedLevel = ClampUnitLevelCap(target, ClampUnitLevelCap(caster, Math.Min(level, 6)));
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is DefenseModifier dm && dm.Persistent == persistent)
                    target.modifiers.RemoveAt(i);
            CaptureModifierSource(caster, source, out var srcKind, out var srcIndex);
            var d = new DefenseModifier
            {
                Parent = target,
                Caster = caster,
                Remaining = duration,
                Level = cappedLevel,
                Angle = angle,
                Parry = parry,
                SourceAbility = source == null ? -1 : target.abilities.IndexOf(source),
                Persistent = persistent,
                ProjectilesOnly = projectilesOnly,
                BypassedByUnitTarget = bypassedByUnitTarget,
                InterceptsUnitTargetCasts = interceptsUnitTargetCasts,
                SourceKind = srcKind,
                SourceIndex = srcIndex,
            };
            target.modifiers.Add(d);
            return d;
        }

        internal void SyncAbilityDefense(Unit target, Ability source, int level, float angle)
        {
            if (!IsAuthority || target == null || source == null) return;
            int idx = target.abilities.IndexOf(source);
            if (idx < 0) return;
            int clampedLevel = ClampUnitLevelCap(target, Math.Min(level, 6));
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is DefenseModifier d && !d.Persistent && d.SourceAbility == idx)
                {
                    d.Level = clampedLevel;
                    d.Angle = angle;
                }
            }
        }

        /// <summary>Applies any hard unit-level combat/defense cap (e.g. Corrupted Hero LVL 1 cap), leaving LVL 0 untouched.</summary>
        public static int ClampUnitLevelCap(Unit unit, int level)
        {
            if (unit == null || level <= 0) return level;
            int cap = unit.HardCombatLevelCap;
            return cap < 6 && level > cap ? cap : level;
        }

        public static int BoostCombatLevel(Unit caster, int level) =>
            BoostCombatLevel(caster, level, out _);

        public static int BoostCombatLevel(Unit caster, int level, out int clampDelta) =>
            BoostCombatLevelInternal(caster, level, minLevel: 1, out clampDelta);

        public static int BoostWeakCombatLevel(Unit caster, int level) =>
            BoostCombatLevelInternal(caster, level, minLevel: 0, out _);

        public static int BoostWeakCombatLevel(Unit caster, int level, out int clampDelta) =>
            BoostCombatLevelInternal(caster, level, minLevel: 0, out clampDelta);

        static int BoostCombatLevelInternal(Unit caster, int level, int minLevel, out int clampDelta)
        {
            int lo = Math.Clamp(minLevel, 0, 1);
            if (level >= lo && level <= 5 && caster != null)
            {
                int bonus = caster.CombatLevelBonusFor(level);
                int effectiveLo = bonus < 0 && caster.AllowsZeroLevelReduction ? 0 : lo;
                int raw = level + bonus;
                int clamped = Math.Clamp(raw, effectiveLo, 5);
                clampDelta = raw - clamped;
                int leveled = TrainingDummyState.ApplyLevelMode(caster, clamped);
                int capped = ClampUnitLevelCap(caster, leveled);
                if (capped < leveled) clampDelta = 0;
                return capped;
            }
            clampDelta = 0;
            return ClampUnitLevelCap(caster, level);
        }

        public static int BoostDefenseLevel(Unit caster, int level)
        {
            if (level >= 1 && level <= 5 && caster != null)
            {
                int bonus = caster.DefenseLevelBonusFor(level);
                int clamped = bonus != 0 ? Math.Clamp(level + bonus, bonus < 0 && caster.AllowsZeroLevelReduction ? 0 : 1, 5) : level;
                return ClampUnitLevelCap(caster, TrainingDummyState.ApplyLevelMode(caster, clamped));
            }
            return ClampUnitLevelCap(caster, level);
        }

        public static int BoostItemCombatLevel(Unit caster, int level)
        {
            if (level >= 1 && level <= 5 && caster != null)
            {
                int bonus = caster.ItemCombatLevelBonusFor(level);
                int clamped = bonus != 0 ? Math.Clamp(level + bonus, bonus < 0 && caster.AllowsZeroLevelReduction ? 0 : 1, 5) : level;
                return ClampUnitLevelCap(caster, TrainingDummyState.ApplyLevelMode(caster, clamped));
            }
            return ClampUnitLevelCap(caster, level);
        }

        public static int BoostItemDefenseLevel(Unit caster, int level)
        {
            if (level >= 1 && level <= 5 && caster != null)
            {
                int bonus = caster.ItemDefenseLevelBonusFor(level);
                int clamped = bonus != 0 ? Math.Clamp(level + bonus, bonus < 0 && caster.AllowsZeroLevelReduction ? 0 : 1, 5) : level;
                return ClampUnitLevelCap(caster, TrainingDummyState.ApplyLevelMode(caster, clamped));
            }
            return ClampUnitLevelCap(caster, level);
        }

        internal static int MatchupLevelBonus(Unit actor, Unit opponent, bool isItem = false)
        {
            if (actor == null || opponent == null) return 0;
            int bonus = 0;
            for (int i = 0; i < opponent.modifiers.Count; i++)
            {
                var m = opponent.modifiers[i];
                if (m.Caster == actor && (!isItem || m.CombatLevelAppliesToItems)) bonus += m.CasterVsParentLevelBonus;
            }
            return bonus;
        }

        internal static int EffectiveProjectileLevel(Projectile p, Unit attacker, Unit opponent) =>
            p.Params.LevelLocked
                ? ClampUnitLevelCap(attacker, p.Params.Level)
                : BoostLevelAgainst(attacker, opponent, p.Params.Level, 0,
                    minLevel: p.Params.CollideWithAttacks ? 0 : 1,
                    isItem: p.SourceItem != ItemId.None);

        internal static int BoostLevelAgainst(Unit actor, Unit opponent, int level, int clampDelta = 0, int minLevel = 1, bool isItem = false)
        {
            int lo = Math.Clamp(minLevel, 0, 1);
            if (level < lo) return level;
            if (level > 5) return ClampUnitLevelCap(actor, level);
            int bonus = MatchupLevelBonus(actor, opponent, isItem);
            int effectiveLo = (bonus < 0 || clampDelta < 0) && actor != null && actor.AllowsZeroLevelReduction ? 0 : lo;
            int resolved = bonus != 0 || clampDelta != 0 ? Math.Clamp(level + clampDelta + bonus, effectiveLo, 5) : level;
            return ClampUnitLevelCap(actor, resolved);
        }

        /// <summary>
        /// Lua CustomDefense:ResolveHit across regular and persistent slots: the stronger defense meets the hit
        /// first; persistent defenses (Guard Charm) do not break when pierced. LVL 0 utility attacks ignore defenses
        /// unless <paramref name="zeroLevelBlocked"/> is set for weak combat LVL 0 attacks.
        /// </summary>
        public DefenseResult ResolveDefense(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, out Vector2 normal, Vector2? targetPosition = null, bool isProjectile = false, float blockedDamage = 0f, Ability attackerAbility = null, Unit attacker = null, int attackLevelClampDelta = 0, bool zeroLevelBlocked = false, bool isUnitTargeted = false)
        {
            bool targeted = isUnitTargeted || (attackerAbility != null && attackerAbility.RequiresUnitTarget);
            bool abilityHasLvl = attackerAbility == null || attackerAbility.HasCombatLevelFor(attacker);
            bool effectiveZeroBlocked = zeroLevelBlocked || (attackLevel == 0 && attackerAbility != null && abilityHasLvl);
            var result = ResolveDefenseInternal(target, attackLevel, travel, attackPosition, canParry, isProjectile, out normal, out var resolved, targetPosition, attacker, attackLevelClampDelta, effectiveZeroBlocked, targeted, allowDegradedZero: abilityHasLvl);
            if (result == DefenseResult.Blocked || result == DefenseResult.Parried)
                NotifyDefenseBlockedDamage(target, resolved, blockedDamage, result == DefenseResult.Parried, attackerAbility, attacker,
                    isProjectile: isProjectile, isDash: attacker?.Dash != null, attackLevel: attackLevel);
            int attackerIndex = AttackingAbilityIndex(attacker, attackerAbility);
            ReportDefenseClash(target, resolved, result, attacker, attackerIndex, CastOfAttack(attacker, attackerIndex));
            return result;
        }

        internal DefenseResult ResolveDefenseInternal(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, bool isProjectile, out Vector2 normal, out DefenseModifier resolvedDefense, Vector2? targetPosition = null, Unit attacker = null, int attackLevelClampDelta = 0, bool zeroLevelBlocked = false, bool isUnitTargeted = false, bool isItemAttack = false, bool ignoreMatchupLevelBonus = false, bool allowDegradedZero = true)
        {
            normal = default;
            resolvedDefense = null;
            bool degradedZero = allowDegradedZero && attackLevel == 0 && !zeroLevelBlocked && attacker != null
                && (isItemAttack ? attacker.ItemCombatLevelBonus : attacker.CombatLevelBonus) < 0;
            bool allowZero = zeroLevelBlocked || degradedZero;
            if (attackLevel < 0 || (attackLevel == 0 && !allowZero)) return DefenseResult.NoDefense;
            int effectiveAttack = ignoreMatchupLevelBonus
                ? ClampUnitLevelCap(attacker, attackLevel)
                : BoostLevelAgainst(attacker, target, attackLevel, attackLevelClampDelta, minLevel: allowZero ? 0 : 1, isItem: isItemAttack);
            DefenseModifier regular = null, persistent = null;
            foreach (var m in target.modifiers)
            {
                if (m is DefenseModifier dm)
                {
                    if (dm.Persistent) persistent = dm;
                    else regular = dm;
                }
            }
            var first = regular;
            var second = persistent;
            if (first == null || (second != null && BoostLevelAgainst(target, attacker, second.Level, minLevel: 0, isItem: second.SourceAbility < 0) > BoostLevelAgainst(target, attacker, first.Level, minLevel: 0, isItem: first.SourceAbility < 0)))
            {
                first = persistent;
                second = regular;
            }
            // resolvedDefense: the defense that blocked/parried, or the last one pierced (for clash outcome listeners).
            var result = ResolveSingleDefense(target, first, effectiveAttack, attacker, travel, attackPosition, canParry, isProjectile, isUnitTargeted, out normal, targetPosition);
            if (result != DefenseResult.NoDefense) resolvedDefense = first;
            if (result == DefenseResult.Blocked || result == DefenseResult.Parried) return result;
            if (second != null && (result == DefenseResult.NoDefense || (result == DefenseResult.Pierced && !second.Persistent)))
            {
                var next = ResolveSingleDefense(target, second, effectiveAttack, attacker, travel, attackPosition, canParry, isProjectile, isUnitTargeted, out var nextNormal, targetPosition);
                if (next != DefenseResult.NoDefense)
                {
                    normal = nextNormal;
                    resolvedDefense = second;
                    return next;
                }
            }
            if (result != DefenseResult.Blocked && result != DefenseResult.Parried)
            {
                var propShield = TryResolveAirbornePropShield(target, effectiveAttack, attacker, attackPosition, targetPosition);
                if (propShield != DefenseResult.NoDefense)
                {
                    resolvedDefense = null;
                    return propShield;
                }
            }
            return result;
        }

        DefenseResult ResolveSingleDefense(Unit target, DefenseModifier d, int attackLevel, Unit attacker, Vector2 travel, Vector2 attackPosition, bool canParry, bool isProjectile, bool isUnitTargeted, out Vector2 normal, Vector2? targetPosition)
        {
            normal = default;
            if (d == null) return DefenseResult.NoDefense;
            if (d.ProjectilesOnly && !isProjectile) return DefenseResult.NoDefense;
            if (d.Angle < 360f)
            {
                float length = travel.Length() * target.Facing.Length();
                if (length < 1e-6f) return DefenseResult.NoDefense;
                float dot = -Vector2.Dot(target.Facing, travel) / length;
                if (dot < MathF.Cos(d.Angle * MathF.PI / 360f) - 1e-6f) return DefenseResult.NoDefense;
            }
            if (attackLevel > BoostLevelAgainst(target, attacker, d.Level, minLevel: 0, isItem: d.SourceAbility < 0))
            {
                if (!d.Persistent) target.modifiers.Remove(d);
                EmitEvent(target.Id, SimEventKind.DefensePierced);
                if (!d.Persistent && d.SourceAbility >= 0 && d.SourceAbility < target.abilities.Count)
                {
                    using (BeginAbilityDamageScope(target, d.SourceAbility))
                        target.abilities[d.SourceAbility].OnDefensePierced(this, target);
                }
                return DefenseResult.Pierced;
            }
            if (d.BypassedByUnitTarget && isUnitTargeted) return DefenseResult.NoDefense;
            bool wantsParry = d.Parry != ParryKind.None && canParry
                && (d.Parry != ParryKind.ReflectProjectiles || isProjectile);
            if (!wantsParry)
            {
                EmitEvent(target.Id, SimEventKind.DefenseBlocked);
                return DefenseResult.Blocked;
            }
            normal = d.Parry == ParryKind.Deflect
                ? DeflectNormal(travel, attackPosition - (targetPosition ?? target.Position), (Tick + target.Id) % 2 == 0)
                : d.Angle < 360f ? target.Facing : -travel;
            // The normal is taken first, so the callback may turn the target or end the defense.
            if (d.SourceAbility >= 0 && d.SourceAbility < target.abilities.Count)
            {
                using (BeginAbilityDamageScope(target, d.SourceAbility))
                    target.abilities[d.SourceAbility].OnDefenseParried(this, target, travel);
            }
            EmitEvent(target.Id, SimEventKind.DefenseParried);
            return DefenseResult.Parried;
        }

        int activeDefenseAttackAbilityCode = int.MinValue;

        int ResolveDamageAbilityCode(Unit source, Unit attackerHero) =>
            activeDamageAbilityCode != int.MinValue
                ? activeDamageAbilityCode
                : source == attackerHero && source?.Dash != null ? source.Dash.AbilityIndex
                : source == attackerHero && source?.LastExecuteTick == Tick ? source.LastExecuteAbility
                : -1;

        internal void NotifyDefenseBlockedDamage(
            Unit target, DefenseModifier defense, float blockedDamage, bool parried,
            Ability attackerAbility = null, Unit attacker = null,
            bool isProjectile = false, bool isDash = false, int attackLevel = 0, Unit attackerAbilityOwner = null)
        {
            if (target == null) return;
            float safeDmg = Math.Max(0f, blockedDamage);
            var attackerHero = attacker == null ? null : (attacker.Kind == UnitKind.Hero ? attacker : GetHero(attacker));
            var abilityOwner = attackerAbilityOwner ?? attacker;
            int resolvedIdx = attackerAbility != null && abilityOwner != null
                ? abilityOwner.abilities.IndexOf(attackerAbility)
                : ResolveDamageAbilityCode(abilityOwner, attackerHero);
            if (resolvedIdx < 0 && attackerAbility != null && attackerHero != null && attackerHero != abilityOwner)
            {
                resolvedIdx = attackerHero.abilities.IndexOf(attackerAbility);
                if (resolvedIdx >= 0) abilityOwner = attackerHero;
            }
            var resolvedAbility = attackerAbility ?? (abilityOwner != null && resolvedIdx >= 0 && resolvedIdx < abilityOwner.abilities.Count
                ? abilityOwner.abilities[resolvedIdx]
                : null);
            if (resolvedAbility != null && resolvedAbility.TryResolveDelegatedAttackAbility(this, abilityOwner, out var delegatedOwner, out var delegatedAb)
                && delegatedOwner != null && delegatedAb != null)
            {
                int delegatedIdx = delegatedOwner.abilities.IndexOf(delegatedAb);
                if (delegatedIdx >= 0)
                {
                    abilityOwner = delegatedOwner;
                    resolvedAbility = delegatedAb;
                    resolvedIdx = delegatedIdx;
                }
            }
            int prevAttackCode = activeDefenseAttackAbilityCode;
            activeDefenseAttackAbilityCode = resolvedIdx;
            try
            {
                if (defense != null && defense.SourceAbility >= 0 && defense.SourceAbility < target.abilities.Count)
                {
                    var defAbility = target.abilities[defense.SourceAbility];
                    using (BeginAbilityDamageScope(target, defense.SourceAbility))
                    {
                        defAbility.OnDefenseBlocked(this, target, attacker, parried);
                        defAbility.OnDefenseBlockedAttack(this, target, attacker, abilityOwner, resolvedAbility, resolvedIdx,
                            parried, isProjectile, isDash, attackLevel > 0 ? attackLevel : (resolvedAbility?.EffectiveCombatLevel(abilityOwner) ?? 1));
                        if (safeDmg > 0f)
                            defAbility.OnDefenseBlockedDamage(this, target, safeDmg, parried, attacker);
                    }
                }
                for (int i = target.modifiers.Count - 1; i >= 0; i--)
                {
                    if (i >= target.modifiers.Count) continue;
                    target.modifiers[i].OnParentDefenseBlocked(this, target, attacker, parried);
                }
            }
            finally { activeDefenseAttackAbilityCode = prevAttackCode; }
            if (attackerAbility != null && attacker != null)
            {
                using (BeginAbilityDamageScope(attacker, attackerAbility))
                    attackerAbility.OnAttackBlockedByDefense(this, attacker, target, safeDmg, parried);
            }
        }

        /// <summary>
        /// Intercepts unit-targeted non-combo enemy casts executing directly onto a defender holding an active
        /// <see cref="DefenseModifier.InterceptsUnitTargetCasts"/> parry stance. Higher-LVL attacks pierce the stance.
        /// </summary>
        internal bool TryInterceptUnitTargetedCast(Unit caster, Ability ability, CastTarget target)
        {
            if (!IsAuthority || caster == null || ability == null || ability.IsCombo) return false;
            var defender = target.Unit;
            if (defender == null || !defender.IsAlive || !SkillOpponent(caster, defender)) return false;
            if (!ability.RequiresUnitTargetFor(caster)) return false;

            DefenseModifier parryDef = null;
            for (int i = 0; i < defender.modifiers.Count; i++)
            {
                if (defender.modifiers[i] is DefenseModifier dm && dm.InterceptsUnitTargetCasts
                    && !dm.ProjectilesOnly && !dm.BypassedByUnitTarget && dm.Parry != ParryKind.None)
                {
                    if (parryDef == null || dm.Level > parryDef.Level) parryDef = dm;
                }
            }
            if (parryDef == null) return false;

            int rawAtkLvl = Math.Max(0, ability.EffectiveCombatLevel(caster));
            int effAtkLvl = rawAtkLvl == 0 ? 0 : BoostLevelAgainst(caster, defender, rawAtkLvl, minLevel: 1, isItem: false);
            int effDefLvl = BoostLevelAgainst(defender, caster, parryDef.Level, minLevel: 0, isItem: parryDef.SourceAbility < 0);

            if (effAtkLvl > effDefLvl)
            {
                if (!parryDef.Persistent) defender.modifiers.Remove(parryDef);
                EmitEvent(defender.Id, SimEventKind.DefensePierced);
                if (!parryDef.Persistent && parryDef.SourceAbility >= 0 && parryDef.SourceAbility < defender.abilities.Count)
                {
                    using (BeginAbilityDamageScope(defender, parryDef.SourceAbility))
                        defender.abilities[parryDef.SourceAbility].OnDefensePierced(this, defender);
                }
                return false;
            }

            Vector2 travel = SafeDirection(caster.Position, defender.Position, caster.Facing, out _);
            if (parryDef.SourceAbility >= 0 && parryDef.SourceAbility < defender.abilities.Count)
            {
                using (BeginAbilityDamageScope(defender, parryDef.SourceAbility))
                    defender.abilities[parryDef.SourceAbility].OnDefenseParried(this, defender, travel);
            }
            EmitEvent(defender.Id, SimEventKind.DefenseParried);
            NotifyDefenseBlockedDamage(defender, parryDef, blockedDamage: 0f, parried: true,
                attackerAbility: ability, attacker: caster,
                isProjectile: false, isDash: false, attackLevel: Math.Max(1, effAtkLvl), attackerAbilityOwner: caster);
            return true;
        }

        /// <summary>Estimates post-mitigation damage that <paramref name="source"/> would deal to <paramref name="target"/> without mutating state.</summary>
        internal float EstimateHitDamage(Unit source, Unit target, float rawAmount, bool magical)
        {
            if (target == null || !(rawAmount > 0f)) return 0f;
            float amount = magical ? rawAmount * (1f - target.MagicResistance) : rawAmount;
            var sourceHero = source == null ? null : (source.Kind == UnitKind.Hero ? source : GetHero(source));
            var sourcePool = source != null && source.SharesOwnerHealth ? HealthPoolUnit(source) : null;
            bool isDoT = activeDamageSource == DamageSourceKind.DamageOverTime;
            bool isItem = activeDamageSource == DamageSourceKind.Item;
            amount *= source != null ? source.OutgoingDamageMultiplierFor(target, isDoT, isItem) : 1f;
            if (sourcePool != null && sourcePool != source)
                amount *= sourcePool.OutgoingDamageMultiplierFor(target, isDoT, isItem);
            float overtimeMult = Rounds.OvertimeDamageMultiplier;
            if (overtimeMult > 1f) amount *= overtimeMult;
            float dr = target.IncomingDamageReduction;
            if (dr > 0f) amount *= 1f - dr;
            float amp = target.IncomingDamageMultiplierFor(source, sourceHero);
            if (amp != 1f) amount *= amp;
            return Math.Max(0f, amount);
        }

        /// <summary>
        /// Lua CustomDefense:DeflectNormal: the mirror normal that turns an attack travelling along
        /// <paramref name="direction"/> 90 degrees aside, toward the side <paramref name="offset"/>
        /// (defender to attack) leans to; dead centre (under 1 unit) takes <paramref name="leftWhenCentred"/>.
        /// </summary>
        // shortcut: dead centre picks its side from the tick and unit id instead of Lua's RandomInt, so client and server agree.
        public static Vector2 DeflectNormal(Vector2 direction, Vector2 offset, bool leftWhenCentred)
        {
            if (direction.Length() < 0.001f) return Vector2.Zero;
            var forward = Vector2.Normalize(direction);
            var side = new Vector2(-forward.Y, forward.X);
            float lateral = Vector2.Dot(offset, side);
            if (MathF.Abs(lateral) < 1f) lateral = leftWhenCentred ? 1f : -1f;
            if (lateral < 0f) side = -side;
            return Vector2.Normalize(side - forward);
        }

        /// <summary>
        /// Non-mutating check matching <see cref="ResolveDefense"/>: returns true if <paramref name="target"/>
        /// currently has any <see cref="DefenseModifier"/> covering <paramref name="travel"/> whose boosted level
        /// is at least as high as <paramref name="attacker"/>'s boosted <paramref name="attackLevel"/>.
        /// </summary>
        internal static bool HasBlockingDefense(
            Unit target,
            Unit attacker,
            int attackLevel,
            Vector2 travel,
            bool isProjectile = false,
            bool isUnitTargeted = false,
            int attackLevelClampDelta = 0)
        {
            if (target == null || !target.IsAlive) return false;
            int effectiveAttack = BoostLevelAgainst(attacker, target, attackLevel, attackLevelClampDelta);
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is not DefenseModifier d) continue;
                if (d.ProjectilesOnly && !isProjectile) continue;
                if (d.BypassedByUnitTarget && isUnitTargeted) continue;
                if (d.Angle < 360f)
                {
                    float length = travel.Length() * target.Facing.Length();
                    if (length < 1e-6f) continue;
                    float dot = -Vector2.Dot(target.Facing, travel) / length;
                    if (dot < MathF.Cos(d.Angle * MathF.PI / 360f) - 1e-6f) continue;
                }
                int defLevel = BoostLevelAgainst(target, attacker, d.Level, minLevel: 0, isItem: d.SourceAbility < 0);
                if (defLevel >= effectiveAttack) return true;
            }
            return false;
        }

        /// <summary>Removes the target's defense if <paramref name="source"/> (its own ability) gave it.</summary>
        public void RemoveDefense(Unit target, Ability source)
        {
            int index = target.abilities.IndexOf(source);
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is DefenseModifier d && d.SourceAbility == index)
                    target.modifiers.RemoveAt(i);
        }

        /// <summary>Double-precision direction between two finite points so extreme coordinates never overflow to NaN.</summary>
        internal static bool TryDirection(Vector2 from, Vector2 to, out Vector2 direction, out double distance)
        {
            double dx = (double)to.X - from.X, dy = (double)to.Y - from.Y;
            distance = Math.Sqrt(dx * dx + dy * dy);
            if (!double.IsFinite(distance) || distance < 1e-3)
            {
                direction = default;
                return false;
            }
            direction = new Vector2((float)(dx / distance), (float)(dy / distance));
            return true;
        }

        public static Vector2 SafeForward(Unit unit) =>
            unit != null && IsFinite(unit.Facing) && unit.Facing.LengthSquared() > 1e-12f ? Vector2.Normalize(unit.Facing) : Vector2.UnitX;

        internal static Vector2 SafeForwardOr(Vector2 primary, Vector2 fallback)
        {
            if (IsFinite(primary))
            {
                float lenSq = primary.LengthSquared();
                if (float.IsFinite(lenSq) && lenSq > 1e-12f) return primary / MathF.Sqrt(lenSq);
            }
            if (IsFinite(fallback))
            {
                float lenSq = fallback.LengthSquared();
                if (float.IsFinite(lenSq) && lenSq > 1e-12f) return fallback / MathF.Sqrt(lenSq);
            }
            return Vector2.UnitX;
        }

        public static Vector2 SafeDirection(Vector2 from, Vector2 to, Vector2 fallback, out double distance) =>
            TryDirection(from, to, out var dir, out distance) ? dir : SafeForwardOr(fallback, Vector2.UnitX);

        internal static float RouteLength(Vector2 from, ReadOnlySpan<Vector2> points)
        {
            float length = 0f;
            for (int i = 0; i < points.Length; i++) { length += Vector2.Distance(from, points[i]); from = points[i]; }
            return length;
        }

        internal static float RouteLength(Vector2 from, List<Vector2> points)
        {
            float length = 0f;
            for (int i = 0; i < points.Count; i++) { length += Vector2.Distance(from, points[i]); from = points[i]; }
            return length;
        }

        /// <summary>Mirror-safe survivability check after a hit (accounts for Master Downed / LenLastStand transitions on both authority and mirror).</summary>
        internal bool SurvivedHit(Unit caster, Unit target, float preHitHealth, float finalDamage)
        {
            if (target == null) return false;
            if (IsAuthority) return target.IsTargetable;
            if (!target.IsTargetable) return false;
            if ((target.IsComboProtected || target.IsProtected) && (caster == null || SkillOpponent(caster, target))) return true;
            var hpPool = HealthPoolUnit(target);
            if (Dummy.IsInfiniteHpTarget(this, hpPool)) return true;
            if (target.Kind == UnitKind.Master)
            {
                float postHp = Math.Max(1f, preHitHealth - finalDamage);
                if (target.MasterState == MasterState.LenLastStand)
                    return MasterCoreAbility.Of(target)?.KeepsHealth == true && postHp > 1.0001f;
                return target.MasterState == MasterState.Active && (postHp > 1.0001f || target.Loadout == Loadouts.Len);
            }
            return preHitHealth + hpPool.Barrier > finalDamage;
        }

        /// <summary>Mirror-safe displacement check after a hit (false if a Master dropped into Downed or immovable LenLastStand).</summary>
        internal bool CanDisplaceAfterHit(Unit caster, Unit target, float preHitHealth, float finalDamage)
        {
            if (!SurvivedHit(caster, target, preHitHealth, finalDamage) || target.IsAnchored) return false;
            // A grazed hit still deals damage but cannot grab or launch. Other counters keep their own rules.
            if (IsAuthority) return !WasHitIntercepted(caster, target);
            if ((target.IsComboProtected || target.IsProtected) && (caster == null || SkillOpponent(caster, target))) return true;
            if (target.Kind == UnitKind.Master)
                return target.MasterState == MasterState.Active && Math.Max(1f, preHitHealth - finalDamage) > 1.0001f;
            return true;
        }

        /// <summary>Applies damage on authority; on the client mirror predicts whether the hit would deal damage without mutating HP.</summary>
        internal bool PredictDamageHit(Unit caster, Unit target, float amount, float preResistanceAmount = -1f, bool isDirect = true)
        {
            bool isDoT = activeDamageSource == DamageSourceKind.DamageOverTime;
            bool isItem = activeDamageSource == DamageSourceKind.Item;
            float scaled = amount * (caster?.OutgoingDamageMultiplierFor(target, isDoT, isItem) ?? 1f);
            if (IsAuthority) return ApplyDamage(caster, target, amount, preResistanceAmount: preResistanceAmount, isDirect: isDirect) > 0f;
            return scaled > 0f && CanAffect(caster, target, isDirect);
        }

        /// <summary>Sets where the unit turns to; a dash or a scripted turn faces at once.</summary>
        public static void Face(Unit unit, Vector2 direction, bool instant)
        {
            float lenSq = direction.LengthSquared();
            if (!float.IsFinite(lenSq) || lenSq < 1e-6f) return;
            unit.FacingGoal = Vector2.Normalize(direction);
            if (instant) unit.Facing = unit.FacingGoal;
        }

        /// <summary>Rotates unit vector <paramref name="current"/> toward unit vector <paramref name="goal"/> by at most <paramref name="maxStepRad"/> radians.</summary>
        internal static Vector2 StepDirectionToward(Vector2 current, Vector2 goal, float maxStepRad)
        {
            if (current == goal || !(maxStepRad > 0f)) return current;
            float curAng = MathF.Atan2(current.Y, current.X);
            float goalAng = MathF.Atan2(goal.Y, goal.X);
            float delta = goalAng - curAng;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            if (MathF.Abs(delta) <= maxStepRad) return goal;
            float a = curAng + MathF.Sign(delta) * maxStepRad;
            return new Vector2(MathF.Cos(a), MathF.Sin(a));
        }

        /// <summary>Clamps <paramref name="target"/> to stay within <paramref name="maxRange"/> of <paramref name="origin"/>.</summary>
        internal static Vector2 ClampPointInRange(Vector2 origin, Vector2 target, Vector2 fallbackDir, float maxRange)
        {
            if (!(maxRange > 0f)) return origin;
            var dir = SafeDirection(origin, target, fallbackDir, out double dist);
            return dist <= maxRange ? target : origin + dir * maxRange;
        }

        /// <summary>Returns the closest point on segment [<paramref name="a"/>, <paramref name="b"/>] to <paramref name="p"/> along with normalized parameter <paramref name="t"/> in [0, 1].</summary>
        internal static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 p, out float t)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 1e-6f)
            {
                t = 0f;
                return a;
            }
            t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
            return a + ab * t;
        }

        /// <summary>Turns Facing toward FacingGoal by the Dota turn rate (radians per 0.03 s).</summary>
        static void Turn(Unit unit, float dt)
        {
            if (unit.Facing == unit.FacingGoal) return;
            float step = unit.CurrentTurnRate / 0.03f * dt;
            unit.Facing = StepDirectionToward(unit.Facing, unit.FacingGoal, step);
        }

        /// <summary>Rotates Facing toward <paramref name="direction"/> at a scaled turn rate and syncs FacingGoal so standard turning does not snap ahead.</summary>
        internal static void StepFacingToward(Unit unit, Vector2 direction, float turnRateScale, float dt)
        {
            if (unit == null || !(dt > 0f)) return;
            float lenSq = direction.LengthSquared();
            if (!float.IsFinite(lenSq) || lenSq < 1e-6f) return;
            var goalDir = Vector2.Normalize(direction);
            float step = Math.Max(0f, unit.CurrentTurnRate * turnRateScale) / 0.03f * dt;
            unit.Facing = StepDirectionToward(unit.Facing, goalDir, step);
            unit.FacingGoal = unit.Facing;
        }

        internal bool IsStunBlocked(Unit target, Unit caster, Modifier stunModifier)
        {
            if (target.IsAnchored || ReactionCharmModifier.IsStunGuarded(target))
                return true;
            if (IsSkillFollowUpBlocked(caster, target, includeGraze: true))
                return true;
            for (int i = 0; i < target.abilities.Count; i++)
            {
                var a = target.abilities[i];
                if (a.BlocksSameTickCounterHit(this, target, caster)) return true;
                if (a is ISameTickStunGuardAbility guard && guard.BlocksSameTickStun(this, target, stunModifier)) return true;
            }
            return false;
        }

        static void RemoveVisibleVanishStep(Unit target)
        {
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is VanishStepModifier v && !v.Hidden)
                    target.modifiers.RemoveAt(i);
        }

        // Refreshing the same modifier type from the same caster keeps the later deadline.
        public T ApplyModifier<T>(Unit target, Unit caster, float duration, bool isDirect = true, bool bypassInvulnerability = false) where T : Modifier, new()
        {
            if (!IsAuthority || !(duration > 0f) || !CanAffect(caster, target, isDirect, bypassInvulnerability)) return null;
            if (SkillOpponent(caster, target) && (IsCounterBlocked(caster, target) || IsSkillFollowUpBlocked(caster, target, includeGraze: true)))
                return null;
            T existing = null;
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is T match && match.Caster == caster)
                {
                    existing = match;
                    break;
                }
            }
            if (existing != null)
            {
                if (existing.Stuns && (IsStunBlocked(target, caster, existing) || IsSkillControlIntercepted(caster, target, null)))
                    return null;
                bool extended = duration >= existing.Remaining;
                existing.Remaining = Math.Max(existing.Remaining, duration);
                if (existing is StunModifier existingStun)
                {
                    existingStun.CreatedTick = Tick;
                    if (extended || existingStun.SourceKind == ModifierSourceKind.None)
                    {
                        CaptureModifierSource(caster, null, out var srcKind, out var srcIdx);
                        if (srcKind != ModifierSourceKind.None) { existingStun.SourceKind = srcKind; existingStun.SourceIndex = srcIdx; }
                    }
                }
                else if (existing is InvisibleModifier existingInv && (extended || existingInv.SourceKind == ModifierSourceKind.None))
                {
                    CaptureModifierSource(caster, null, out var srcKind, out var srcIdx);
                    if (srcKind != ModifierSourceKind.None) { existingInv.SourceKind = srcKind; existingInv.SourceIndex = srcIdx; }
                }
                else if (existing is ElectrifiedPropSlowModifier existingSlow && (extended || existingSlow.SourceKind == ModifierSourceKind.None))
                {
                    CaptureModifierSource(caster, null, out var srcKind, out var srcIdx);
                    if (srcKind != ModifierSourceKind.None) { existingSlow.SourceKind = srcKind; existingSlow.SourceIndex = srcIdx; }
                }
                if (existing.Roots)
                {
                    target.MoveTarget = null;
                    target.ClearPendingCast();
                    if (target.Dash != null && !IsRootImmuneDash(target, target.Dash))
                        EndDash(target, DashEnd.Interrupted);
                }
                if (existing.Stuns)
                {
                    RemoveVisibleVanishStep(target);
                    if (SkillOpponent(caster, target))
                    {
                        for (int i = 0; i < target.abilities.Count; i++)
                        {
                            using (BeginAbilityDamageScope(target, i))
                                target.abilities[i].OnOwnerStunnedBy(this, target, caster, existing);
                        }
                    }
                }
                if (existing.Silences && target.Casting != null && SkillOpponent(caster, target))
                {
                    for (int i = 0; i < target.abilities.Count; i++)
                    {
                        using (BeginAbilityDamageScope(target, i))
                            target.abilities[i].OnOwnerCastInterruptedBy(this, target, caster);
                    }
                }
                return existing;
            }
            var modifier = new T { Parent = target, Caster = caster, Remaining = duration };
            if (modifier is StunModifier stun)
            {
                stun.CreatedTick = Tick;
                CaptureModifierSource(caster, null, out var srcKind, out var srcIdx);
                stun.SourceKind = srcKind;
                stun.SourceIndex = srcIdx;
            }
            else if (modifier is InvisibleModifier inv)
            {
                CaptureModifierSource(caster, null, out var srcKind, out var srcIdx);
                inv.SourceKind = srcKind;
                inv.SourceIndex = srcIdx;
            }
            else if (modifier is ElectrifiedPropSlowModifier propSlow)
            {
                CaptureModifierSource(caster, null, out var srcKind, out var srcIdx);
                propSlow.SourceKind = srcKind;
                propSlow.SourceIndex = srcIdx;
            }
            if (modifier.Stuns && (IsStunBlocked(target, caster, modifier) || IsSkillControlIntercepted(caster, target, null)))
                return null;
            target.modifiers.Add(modifier);
            if (modifier.Roots)
            {
                target.MoveTarget = null;
                target.ClearPendingCast();
                if (target.Dash != null && !IsRootImmuneDash(target, target.Dash))
                    EndDash(target, DashEnd.Interrupted);
            }
            if (modifier.Stuns)
                NotifyUnitStunned(target, caster, modifier);
            if (modifier.Silences && target.Casting != null && SkillOpponent(caster, target))
            {
                for (int i = 0; i < target.abilities.Count; i++)
                {
                    using (BeginAbilityDamageScope(target, i))
                        target.abilities[i].OnOwnerCastInterruptedBy(this, target, caster);
                }
            }
            return modifier;
        }

        internal void NotifyUnitStunned(Unit target, Unit caster, Modifier stunModifier)
        {
            if (target == null || stunModifier == null) return;
            RemoveVisibleVanishStep(target);
            for (int i = 0; i < target.abilities.Count; i++)
            {
                using (BeginAbilityDamageScope(target, i))
                    target.abilities[i].OnOwnerStunned(this, target, subTick: true);
            }
            if (SkillOpponent(caster, target))
            {
                for (int i = 0; i < target.abilities.Count; i++)
                {
                    using (BeginAbilityDamageScope(target, i))
                        target.abilities[i].OnOwnerStunnedBy(this, target, caster, stunModifier);
                }
            }
        }

        /// <summary>Applies shared skill-triggered Bleed stacks (Vespa / Ricardo) onto <paramref name="target"/>.</summary>
        public VespaBleedModifier ApplySkillBleed(Unit caster, Unit target, int stacks,
            float duration = 9f, int maxStacks = 20, float statMultiplier = 0.09f,
            int stackDecay = 2, bool scaleWithStrength = false, bool allowFriendly = false)
        {
            if (!IsAuthority || caster == null || target == null || stacks <= 0 || !target.IsAlive) return null;
            if (target.Kind != UnitKind.Hero || target == caster) return null;
            if (!allowFriendly && !SkillOpponent(caster, target)) return null;
            if (!CanAffect(caster, target, isDirect: true)) return null;
            if (SkillOpponent(caster, target) && (IsCounterBlocked(caster, target) || IsSkillFollowUpBlocked(caster, target, includeGraze: true))) return null;

            var existing = VespaBleedModifier.Of(target);
            if (existing != null)
            {
                existing.Caster = caster;
                existing.MaxStacks = Math.Max(existing.MaxStacks, maxStacks);
                existing.TotalDuration = Math.Max(existing.TotalDuration, duration);
                existing.AgiMultiplier = statMultiplier;
                existing.StackDecay = stackDecay;
                existing.ScaleWithStrength = scaleWithStrength;
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.Remaining = Math.Max(existing.Remaining, duration);
                return existing;
            }
            var bleed = new VespaBleedModifier
            {
                Parent = target,
                Caster = caster,
                Remaining = duration,
                Stacks = Math.Min(maxStacks, stacks),
                MaxStacks = maxStacks,
                TotalDuration = duration,
                AgiMultiplier = statMultiplier,
                StackDecay = stackDecay,
                ScaleWithStrength = scaleWithStrength,
            };
            target.modifiers.Add(bleed);
            return bleed;
        }

        public static bool HasUndispellableStun(Unit unit)
        {
            if (unit == null) return false;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                var m = unit.modifiers[i];
                if (m.Stuns && !m.CanDispel(strong: false, buffs: false, debuffs: true))
                    return true;
            }
            return false;
        }

        internal const int SharedDebuffTagTremor = 1;
        internal const int SharedDebuffTagBurn = 2;
        internal const int SharedDebuffTagBleed = 3;
        internal const int SharedDebuffTagMark = 4;

        struct SharedPairHit
        {
            public int OwnerId;
            public int FirstTargetId;
            public int SourceId;
            public int AbilityCode;
            public DamageSourceKind SourceKind;
            public float FirstDamage;
            public float FirstHpDealt;
            public float FirstBarrierDealt;
            public bool SplitDone;
        }

        struct SharedPairDebuffClaim
        {
            public int OwnerId;
            public int FirstOriginalTargetId;
            public int SourceId;
            public int AbilityCode;
            public int Tag;
        }

        readonly List<SharedPairHit> sharedPairTickHits = new List<SharedPairHit>(4);
        long sharedPairHitsTick = -1;
        readonly List<SharedPairDebuffClaim> sharedPairTickDebuffs = new List<SharedPairDebuffClaim>(4);
        long sharedPairDebuffsTick = -1;

        /// <summary>
        /// Redirects stacking debuffs/DoTs from a shared-health companion onto its owner hero and suppresses
        /// duplicate same-tick AoE applications from the same source ability across the pair.
        /// </summary>
        internal bool TryClaimSharedPairDebuff(Unit originalTarget, Unit source, int debuffTag, out Unit hostTarget)
        {
            hostTarget = originalTarget != null && originalTarget.SharesOwnerHealth ? HealthPoolUnit(originalTarget) : originalTarget;
            if (hostTarget == null || !hostTarget.IsAlive) return false;
            if (GetSharedHealthPartner(originalTarget) == null) return true;

            if (sharedPairDebuffsTick != Tick)
            {
                sharedPairDebuffsTick = Tick;
                sharedPairTickDebuffs.Clear();
            }
            var attackerHero = source == null ? null : (source.Kind == UnitKind.Hero ? source : GetHero(source));
            int sourceId = source?.Id ?? -1;
            int abilityCode = ResolveDamageAbilityCode(source, attackerHero);
            for (int i = 0; i < sharedPairTickDebuffs.Count; i++)
            {
                var prev = sharedPairTickDebuffs[i];
                if (prev.OwnerId == hostTarget.Id && prev.SourceId == sourceId
                    && prev.AbilityCode == abilityCode && prev.Tag == debuffTag)
                {
                    if (prev.FirstOriginalTargetId != originalTarget.Id)
                        return false;
                    return true;
                }
            }
            sharedPairTickDebuffs.Add(new SharedPairDebuffClaim
            {
                OwnerId = hostTarget.Id,
                FirstOriginalTargetId = originalTarget.Id,
                SourceId = sourceId,
                AbilityCode = abilityCode,
                Tag = debuffTag,
            });
            return true;
        }

        /// <summary>
        /// Coordinates same-tick AoE defense-blocked hits on a shared-health pair with any prior same-tick
        /// blocked or unblocked hit on the partner, returning true if the hit merged into a 50/50 split.
        /// </summary>
        internal bool TrySplitSharedPairBlockedHit(Unit hpUnit, Unit struckUnit, Unit attacker, float blockedDamage, out float extraDrain)
        {
            extraDrain = blockedDamage;
            if (!IsAuthority || hpUnit == null || !hpUnit.IsAlive || struckUnit == null || !(blockedDamage > 0f))
                return false;
            var partner = GetSharedHealthPartner(struckUnit);
            if (partner == null) return false;

            if (sharedPairHitsTick != Tick)
            {
                sharedPairHitsTick = Tick;
                sharedPairTickHits.Clear();
                return false;
            }
            var attackerHero = attacker == null ? null : (attacker.Kind == UnitKind.Hero ? attacker : GetHero(attacker));
            int attackerId = attacker?.Id ?? -1;
            int abilityCode = activeDefenseAttackAbilityCode != int.MinValue
                ? activeDefenseAttackAbilityCode
                : ResolveDamageAbilityCode(attacker, attackerHero);

            int matchedIdx = -1;
            for (int h = 0; h < sharedPairTickHits.Count; h++)
            {
                var prev = sharedPairTickHits[h];
                if (!prev.SplitDone && prev.OwnerId == hpUnit.Id && prev.FirstTargetId == partner.Id
                    && prev.SourceId == attackerId && prev.AbilityCode == abilityCode && prev.SourceKind == activeDamageSource)
                {
                    matchedIdx = h;
                    break;
                }
            }
            if (matchedIdx < 0) return false;

            var hit = sharedPairTickHits[matchedIdx];
            hit.SplitDone = true;
            sharedPairTickHits[matchedIdx] = hit;

            float desiredTotal = 0.5f * hit.FirstDamage + 0.5f * blockedDamage;
            float delta = desiredTotal - hit.FirstDamage;
            if (delta > 1e-4f)
            {
                extraDrain = delta;
                return true;
            }
            if (delta < -1e-4f && hpUnit.IsAlive)
            {
                float refund = -delta;
                float hpRefund = Math.Min(refund, hit.FirstHpDealt);
                if (hpRefund > 1e-4f)
                    hpUnit.Health = Math.Min(hpUnit.MaxHealth, hpUnit.Health + hpRefund);
                float barrierRefund = Math.Min(refund - hpRefund, hit.FirstBarrierDealt);
                if (barrierRefund > 1e-4f)
                    hpUnit.RefundBarrierDamage(barrierRefund);
                if (hpUnit.Kind == UnitKind.Hero && attackerHero != null && AreHostile(attackerHero, hpUnit))
                {
                    attackerHero.RoundDamageDealt = Math.Max(0f, attackerHero.RoundDamageDealt - refund);
                    attackerHero.TotalDamageDealt = Math.Max(0f, attackerHero.TotalDamageDealt - refund);
                    CreditSakuraEvolutionDamage(attackerHero, -refund);
                }
                SyncSharedCompanionHealth(hpUnit);
            }
            extraDrain = 0f;
            return true;
        }

        internal Unit GetSharedHealthPartner(Unit unit)
        {
            if (unit == null) return null;
            if (unit.SharesOwnerHealth)
            {
                var owner = HealthPoolUnit(unit);
                return owner != null && owner != unit && owner.IsAlive ? owner : null;
            }
            if (unit.IsHeroCombatant)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.IsAlive && u.OwnerUnitId == unit.Id && u.SharesOwnerHealth)
                        return u;
                }
            }
            return null;
        }

        internal void SyncSharedCompanionHealth(Unit owner)
        {
            if (owner == null || (owner.Kind != UnitKind.Hero && owner.Kind != UnitKind.Decoy)) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.IsAlive && u.OwnerUnitId == owner.Id && u.SharesOwnerHealth)
                {
                    u.BaseMaxHealth = owner.MaxHealth;
                    u.Health = owner.IsAlive ? owner.Health : 0f;
                }
            }
        }

        float SubtractHpPool(Unit hpUnit, Unit source, float amount, out float hpDealt, out float barrierDealt)
        {
            bool infiniteHp = Dummy.IsInfiniteHpTarget(this, hpUnit);
            bool isDoT = activeDamageSource == DamageSourceKind.DamageOverTime;
            float absorbed = hpUnit.AbsorbBarrierDamage(amount, source, isDoT, activeDamageTravelDir, this);
            barrierDealt = absorbed;
            float remaining = Math.Max(0f, amount - absorbed);
            bool preventDeath = infiniteHp;
            if (!preventDeath && remaining >= hpUnit.Health - 1e-4f)
            {
                for (int i = 0; i < hpUnit.modifiers.Count; i++)
                    if (hpUnit.modifiers[i].PreventsLethalDamage) { preventDeath = true; break; }
                if (!preventDeath)
                {
                    for (int i = 0; i < hpUnit.abilities.Count; i++)
                    {
                        using (BeginAbilityDamageScope(hpUnit, i))
                            if (hpUnit.abilities[i].TryPreventLethalDamage(this, hpUnit, source, remaining)) { preventDeath = true; break; }
                    }
                }
                if (!preventDeath && hpUnit.Kind == UnitKind.Hero && GetMaster(hpUnit) is Unit ownerMaster)
                {
                    for (int i = 0; i < ownerMaster.abilities.Count; i++)
                    {
                        using (BeginAbilityDamageScope(ownerMaster, i))
                            if (ownerMaster.abilities[i].TryPreventOwnerLethalDamage(this, ownerMaster, hpUnit, source, remaining)) { preventDeath = true; break; }
                    }
                }
            }
            if (preventDeath)
            {
                hpDealt = infiniteHp ? remaining : Math.Max(0f, hpUnit.Health - 1f);
                hpUnit.Health = Math.Max(1f, hpUnit.Health - remaining);
            }
            else
            {
                hpDealt = Math.Min(remaining, hpUnit.Health);
                hpUnit.Health -= hpDealt;
            }
            return absorbed + hpDealt;
        }

        /// <summary>
        /// Records damage absorbed by a damageable defense barrier (plus any overflow HP damage when the barrier breaks)
        /// without double-applying resistances or re-triggering barrier absorption.
        /// </summary>
        internal float RecordBlockedBarrierDamage(Unit attacker, Unit hpTarget, float barrierAbsorbed, float overflowDamage, Unit struckUnit = null, bool recordSharedPair = false)
        {
            if (!IsAuthority || hpTarget == null || !hpTarget.IsAlive) return 0f;
            float absorbed = Math.Max(0f, barrierAbsorbed);
            float overflow = Math.Max(0f, overflowDamage);
            float hpDealt = 0f;
            if (overflow > 1e-4f)
            {
                bool infiniteHp = Dummy.IsInfiniteHpTarget(this, hpTarget);
                bool preventDeath = infiniteHp;
                if (!preventDeath && overflow >= hpTarget.Health - 1e-4f)
                {
                    for (int i = 0; i < hpTarget.modifiers.Count; i++)
                        if (hpTarget.modifiers[i].PreventsLethalDamage) { preventDeath = true; break; }
                    if (!preventDeath)
                    {
                        for (int i = 0; i < hpTarget.abilities.Count; i++)
                        {
                            using (BeginAbilityDamageScope(hpTarget, i))
                                if (hpTarget.abilities[i].TryPreventLethalDamage(this, hpTarget, attacker, overflow)) { preventDeath = true; break; }
                        }
                    }
                    if (!preventDeath && hpTarget.Kind == UnitKind.Hero && GetMaster(hpTarget) is Unit ownerMaster)
                    {
                        for (int i = 0; i < ownerMaster.abilities.Count; i++)
                        {
                            using (BeginAbilityDamageScope(ownerMaster, i))
                                if (ownerMaster.abilities[i].TryPreventOwnerLethalDamage(this, ownerMaster, hpTarget, attacker, overflow)) { preventDeath = true; break; }
                        }
                    }
                }
                if (preventDeath)
                {
                    hpDealt = infiniteHp ? overflow : Math.Max(0f, hpTarget.Health - 1f);
                    hpTarget.Health = Math.Max(1f, hpTarget.Health - overflow);
                }
                else
                {
                    hpDealt = Math.Min(overflow, hpTarget.Health);
                    hpTarget.Health -= hpDealt;
                }
                SyncSharedCompanionHealth(hpTarget);
            }

            float total = absorbed + hpDealt;
            if (total > 1e-4f)
            {
                hpTarget.LastDamagedTick = Tick;
                if (struckUnit != null && struckUnit != hpTarget)
                    struckUnit.LastDamagedTick = Tick;
                var attackerHero = attacker == null ? null : (attacker.Kind == UnitKind.Hero ? attacker : GetHero(attacker));
                if (recordSharedPair)
                {
                    var hitUnit = struckUnit ?? hpTarget;
                    if (GetSharedHealthPartner(hitUnit) != null)
                    {
                        if (sharedPairHitsTick != Tick)
                        {
                            sharedPairHitsTick = Tick;
                            sharedPairTickHits.Clear();
                        }
                        int abilityCode = activeDefenseAttackAbilityCode != int.MinValue
                            ? activeDefenseAttackAbilityCode
                            : ResolveDamageAbilityCode(attacker, attackerHero);
                        sharedPairTickHits.Add(new SharedPairHit
                        {
                            OwnerId = hpTarget.Id,
                            FirstTargetId = hitUnit.Id,
                            SourceId = attacker?.Id ?? -1,
                            AbilityCode = abilityCode,
                            SourceKind = activeDamageSource,
                            FirstDamage = total,
                            FirstHpDealt = hpDealt,
                            FirstBarrierDealt = absorbed,
                            SplitDone = false,
                        });
                    }
                }
                if (hpTarget.Kind == UnitKind.Hero && attackerHero != null && AreHostile(attackerHero, hpTarget))
                {
                    attackerHero.RoundDamageDealt += total;
                    attackerHero.TotalDamageDealt += total;
                    CreditSakuraEvolutionDamage(attackerHero, total);
                    RecordHeroIncomingDamage(hpTarget, attacker, attackerHero, total, absorbed, preResistanceAmount: 0f);
                    for (int i = 0; i < units.Count; i++)
                    {
                        var ally = units[i];
                        if (ally == hpTarget || ally.Kind != UnitKind.Hero || !ally.IsAlive || !AreAllies(ally, hpTarget)) continue;
                        for (int a = 0; a < ally.abilities.Count; a++)
                            if (ally.abilities[a] is IAllyDamageListener listener)
                            {
                                using (Acting(ally, a)) listener.OnAllyHeroDamaged(this, ally, hpTarget, attackerHero, total);
                            }
                    }
                }
                if (Dummy.Enabled) Dummy.RecordHit(this, attackerHero, hpTarget, total);
                if (!hpTarget.IsAlive) KillWithCredit(hpTarget, attackerHero);
            }
            return total;
        }

        void RecordHeroIncomingDamage(Unit hpUnit, Unit source, Unit attackerHero, float dealt, float absorbed, float preResistanceAmount)
        {
            int resolvedCode = activeDamageAbilityCode != int.MinValue
                ? activeDamageAbilityCode
                : source == attackerHero && source.Dash != null ? source.Dash.AbilityIndex
                : source == attackerHero && source.LastExecuteTick == Tick ? source.LastExecuteAbility
                : -1;
            if (AreHostile(attackerHero, hpUnit))
            {
                hpUnit.LastDamageSourceHeroId = attackerHero.Id;
                hpUnit.recentDamageTicks[attackerHero.Id] = Tick;
                hpUnit.LastDamageAbilityCode = resolvedCode == ElectrifiedPropDamageCode ? -1 : resolvedCode;
            }

            var recapDmgType = activeDamageSource == DamageSourceKind.BasicAttack
                ? DeathRecapDamageType.Attack
                : preResistanceAmount > 0f
                    ? DeathRecapDamageType.Magical
                    : DeathRecapDamageType.Pure;
            DeathRecapSourceKind recapKind;
            short recapIdx;
            if (activeDamageSource == DamageSourceKind.BasicAttack)
            {
                recapKind = DeathRecapSourceKind.BasicAttack;
                recapIdx = -1;
            }
            else if (resolvedCode == ElectrifiedPropDamageCode)
            {
                recapKind = DeathRecapSourceKind.ElectrifiedProp;
                recapIdx = -1;
            }
            else if (activeDamageSource == DamageSourceKind.DamageOverTime && resolvedCode == BleedDamageCode)
            {
                recapKind = DeathRecapSourceKind.Bleed;
                recapIdx = -1;
            }
            else if (resolvedCode <= -2)
            {
                recapKind = DeathRecapSourceKind.Item;
                recapIdx = (short)(-resolvedCode - 2);
            }
            else if (activeDamageSource == DamageSourceKind.Master || activeDamageFromMaster)
            {
                recapKind = DeathRecapSourceKind.MasterAbility;
                recapIdx = (short)(resolvedCode >= 0 ? resolvedCode : 4);
            }
            else if (resolvedCode >= 0)
            {
                recapKind = DeathRecapSourceKind.HeroAbility;
                recapIdx = (short)resolvedCode;
            }
            else
            {
                recapKind = DeathRecapSourceKind.Unknown;
                recapIdx = -1;
            }
            hpUnit.RecordIncomingDamage(attackerHero.Id, recapKind, recapIdx, recapDmgType, dealt, absorbed, Tick);
        }

        bool inContractMirrorDamage;
        bool inAllyRedirectDamage;
        bool inStoredDamageDetonation;
        internal bool IsInRedirectedDamage => inAllyRedirectDamage;
        int lastPredictedDamageSourceId = -1;
        int lastPredictedDamageTargetId = -1;
        long lastPredictedDamageTick = -1;
        float lastPredictedDamageAmount;

        /// <summary>Applies redirected ally-intercept damage without re-triggering ally redirection.</summary>
        public float ApplyRedirectedDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false)
        {
            if (!IsAuthority || !(amount > 0f) || target == null || !target.IsAlive) return 0f;
            bool prev = inAllyRedirectDamage;
            inAllyRedirectDamage = true;
            try { return ApplyDamage(source, target, amount, bypassInvulnerability, preResistanceAmount: 0f, isDirect: false, breaksInvisibility: false); }
            finally { inAllyRedirectDamage = prev; }
        }

        /// <summary>Applies pre-mitigated deferred/stored damage without re-applying outgoing/incoming multipliers or re-deferring it.</summary>
        public float ApplyStoredDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false, bool isDirect = true, bool breaksInvisibility = true, bool triggerReactions = true)
        {
            if (!IsAuthority || !(amount > 0f) || target == null || !target.IsAlive) return 0f;
            bool prev = inStoredDamageDetonation;
            inStoredDamageDetonation = true;
            try { return ApplyDamage(source, target, amount, bypassInvulnerability, preResistanceAmount: amount, isDirect: isDirect, breaksInvisibility: breaksInvisibility, triggerReactions: triggerReactions); }
            finally { inStoredDamageDetonation = prev; }
        }

        /// <summary>Applies magical damage (reduced by target <see cref="Unit.MagicResistance"/>) while passing raw pre-resistance damage to reaction charms.</summary>
        public float ApplyMagicalDamage(Unit source, Unit target, float rawAmount, bool bypassInvulnerability = false, bool isDirect = true, bool breaksInvisibility = true, bool triggerReactions = true) =>
            ApplyDamage(source, target, rawAmount * (1f - (target?.MagicResistance ?? 0f)), bypassInvulnerability, rawAmount, isDirect, breaksInvisibility, triggerReactions);

        // Returns the damage actually dealt (including damage absorbed by all-damage barriers).
        public float ApplyDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false, float preResistanceAmount = -1f, bool isDirect = true, bool breaksInvisibility = true, bool triggerReactions = true)
        {
            if (!(amount > 0f) || !CanAffect(source, target, isDirect, bypassInvulnerability)) return 0f;
            bool isDoT = activeDamageSource == DamageSourceKind.DamageOverTime;
            bool isItem = activeDamageSource == DamageSourceKind.Item;
            var sourceHeroForMult = source == null ? null : (source.Kind == UnitKind.Hero ? source : GetHero(source));
            var sourcePoolForMult = source != null && source.SharesOwnerHealth ? HealthPoolUnit(source) : null;
            bool skipDamageScaling = inContractMirrorDamage || inStoredDamageDetonation;
            float mult = !skipDamageScaling && source != null ? source.OutgoingDamageMultiplierFor(target, isDoT, isItem) : 1f;
            if (!skipDamageScaling && sourcePoolForMult != null && sourcePoolForMult != source)
                mult *= sourcePoolForMult.OutgoingDamageMultiplierFor(target, isDoT, isItem);
            float overtimeMult = !skipDamageScaling ? Rounds.OvertimeDamageMultiplier : 1f;
            if (overtimeMult > 1f) mult *= overtimeMult;
            float charmAmount = (preResistanceAmount >= 0f ? preResistanceAmount : amount) * mult;
            amount *= mult;
            if (!skipDamageScaling)
            {
                float dr = target.IncomingDamageReduction;
                if (dr > 0f) amount *= 1f - dr;
                float amp = target.IncomingDamageMultiplierFor(source, sourceHeroForMult);
                if (amp != 1f) amount *= amp;
            }
            if (!IsAuthority)
            {
                lastPredictedDamageSourceId = source?.Id ?? -1;
                lastPredictedDamageTargetId = target.Id;
                lastPredictedDamageTick = Tick;
                lastPredictedDamageAmount = amount;
                return 0f;
            }
            if (triggerReactions && !inContractMirrorDamage && SkillOpponent(source, target))
            {
                if (IsCounterBlocked(source, target)) return 0f;
                for (int i = 0; i < target.abilities.Count; i++)
                {
                    using (BeginAbilityDamageScope(target, i))
                        if (target.abilities[i].TryInterceptDamage(this, target, source, amount)) return 0f;
                }
                // Deferred and redirected damage already met the interceptors (or was never aimed at this unit).
                if (!inStoredDamageDetonation && !inAllyRedirectDamage)
                {
                    float beforeHit = amount;
                    if (TryInterceptIncomingHit(source, target, ref amount, ref preResistanceAmount)) return 0f;
                    if (amount != beforeHit) charmAmount *= amount / beforeHit;
                }
                if (!inAllyRedirectDamage && AreHostile(source, target) && target.Kind == UnitKind.Hero)
                {
                    for (int i = 0; i < units.Count; i++)
                    {
                        var ally = units[i];
                        if (ally == target || ally.Kind != UnitKind.Hero || !ally.IsAlive || !AreAllies(ally, target)) continue;
                        for (int a = 0; a < ally.abilities.Count; a++)
                        {
                            if (ally.abilities[a] is IAllyDamageInterceptor interceptor)
                            {
                                using (BeginAbilityDamageScope(ally, a))
                                    if (interceptor.InterceptAllyHeroDamage(this, ally, target, source, ref amount, isDoT))
                                    {
                                        target.AllyInterceptBlockTick = Tick;
                                        return 0f;
                                    }
                            }
                        }
                        if (amount <= 1e-4f) return 0f;
                    }
                }
            }
            // Lua modifier_custom_invisible: dealing damage breaks invisibility (except independent clone hits).
            if (breaksInvisibility && source != null)
            {
                for (int i = source.modifiers.Count - 1; i >= 0; i--)
                    if (source.modifiers[i] is InvisibleModifier)
                        source.modifiers.RemoveAt(i);
            }
            if (target.Kind == UnitKind.Master)
            {
                float before = target.Health;
                target.Health = Math.Max(1f, target.Health - amount);
                float masterDealt = Math.Min(amount, before);
                if (target.Health < before) target.LastDamagedTick = Tick;
                if (masterDealt > 0f && source != null && source != target && SkillOpponent(source, target))
                {
                    for (int i = source.modifiers.Count - 1; i >= 0; i--)
                        if (source.modifiers[i].RemovedOnDealDamage)
                            source.modifiers.RemoveAt(i);
                    for (int i = 0; i < source.abilities.Count; i++)
                    {
                        using (BeginAbilityDamageScope(source, i))
                            source.abilities[i].OnOwnerDealtDamage(this, source, target, masterDealt);
                    }
                    var masterAttackerHero = source.Kind == UnitKind.Hero ? source : GetHero(source);
                    if (masterAttackerHero != null && AreHostile(masterAttackerHero, target))
                    {
                        for (int i = 0; i < units.Count; i++)
                        {
                            var ally = units[i];
                            if (ally.Kind != UnitKind.Hero || !ally.IsAlive || !AreAllies(ally, target)) continue;
                            for (int a = 0; a < ally.abilities.Count; a++)
                                if (ally.abilities[a] is IAllyDamageListener listener)
                                {
                                    using (Acting(ally, a)) listener.OnAllyHeroDamaged(this, ally, target, masterAttackerHero, masterDealt);
                                }
                        }
                    }
                }
                MasterCoreAbility.Of(target)?.OnMasterDamaged(this, target);
                return masterDealt;
            }

            bool isSharedCompanion = target.SharesOwnerHealth;
            Unit hpUnit = isSharedCompanion ? HealthPoolUnit(target) : target;
            if (hpUnit == null || !hpUnit.IsAlive) return 0f;
            if (isSharedCompanion && hpUnit != target && !bypassInvulnerability
                && (hpUnit.IsProtected || hpUnit.IsComboProtected))
                return 0f;
            Unit sharedPartner = GetSharedHealthPartner(target);
            var attackerHero = source == null ? null : (source.Kind == UnitKind.Hero ? source : GetHero(source));
            int dmgAbilityCode = ResolveDamageAbilityCode(source, attackerHero);
            int sourceId = source?.Id ?? -1;

            if (!inContractMirrorDamage && !inAllyRedirectDamage && !inStoredDamageDetonation
                && source != null && source != hpUnit && AreHostile(source, hpUnit) && hpUnit.Kind == UnitKind.Hero)
            {
                for (int i = 0; i < source.abilities.Count; i++)
                {
                    if (!(source.abilities[i] is IOutgoingDamageDeferrer deferrer)
                        || !deferrer.CanDeferOutgoingDamage(source, hpUnit, dmgAbilityCode, activeDamageSource))
                        continue;

                    bool pairMatched = false;
                    float deferAmount = amount;
                    if (sharedPartner != null)
                    {
                        if (sharedPairHitsTick != Tick)
                        {
                            sharedPairHitsTick = Tick;
                            sharedPairTickHits.Clear();
                        }
                        for (int h = 0; h < sharedPairTickHits.Count; h++)
                        {
                            var prev = sharedPairTickHits[h];
                            if (!prev.SplitDone && prev.OwnerId == hpUnit.Id && prev.FirstTargetId == sharedPartner.Id
                                && prev.SourceId == sourceId && prev.AbilityCode == dmgAbilityCode && prev.SourceKind == activeDamageSource)
                            {
                                pairMatched = true;
                                deferAmount = Math.Max(0f, 0.5f * amount - 0.5f * prev.FirstDamage);
                                prev.SplitDone = true;
                                sharedPairTickHits[h] = prev;
                                break;
                            }
                        }
                    }

                    bool deferred = pairMatched
                        ? (deferAmount <= 1e-4f || deferrer.TryDeferOutgoingDamage(this, source, hpUnit, deferAmount, dmgAbilityCode, activeDamageSource))
                        : deferrer.TryDeferOutgoingDamage(this, source, hpUnit, amount, dmgAbilityCode, activeDamageSource);
                    if (deferred)
                    {
                        if (sharedPartner != null && !pairMatched)
                        {
                            sharedPairTickHits.Add(new SharedPairHit
                            {
                                OwnerId = hpUnit.Id,
                                FirstTargetId = target.Id,
                                SourceId = sourceId,
                                AbilityCode = dmgAbilityCode,
                                SourceKind = activeDamageSource,
                                FirstDamage = amount,
                                FirstHpDealt = 0f,
                                FirstBarrierDealt = 0f,
                                SplitDone = false,
                            });
                        }
                        return pairMatched ? Math.Max(0f, 0.5f * amount) : amount;
                    }
                }
            }

            if (!inContractMirrorDamage && !inAllyRedirectDamage && !inStoredDamageDetonation && !isDoT
                && activeDamageSource != DamageSourceKind.Item
                && activeDamageSource != DamageSourceKind.Master
                && activeDamageSource != DamageSourceKind.Proc
                && source != null && source != hpUnit && AreHostile(source, hpUnit) && hpUnit.Kind == UnitKind.Hero
                && hpUnit.BarrierFor(source, isDoT, activeDamageTravelDir) > 1e-3f)
            {
                Unit breakerOwner = source.Kind == UnitKind.Hero ? source : attackerHero;
                if (breakerOwner != null && breakerOwner.IsAlive && !breakerOwner.ArePassivesDisabled)
                {
                    for (int i = 0; i < breakerOwner.abilities.Count; i++)
                    {
                        if (breakerOwner.abilities[i] is IBarrierBreakerAbility breaker)
                        {
                            using (BeginAbilityDamageScope(breakerOwner, i))
                            {
                                if (breaker.TryBreakTargetBarrier(this, breakerOwner, hpUnit, source, isDoT, activeDamageTravelDir))
                                    break;
                            }
                        }
                    }
                }
            }

            bool trackPairSplit = sharedPartner != null && !inContractMirrorDamage && !inAllyRedirectDamage;
            if (trackPairSplit)
            {
                if (sharedPairHitsTick != Tick)
                {
                    sharedPairHitsTick = Tick;
                    sharedPairTickHits.Clear();
                }
                int matchedIdx = -1;
                for (int h = 0; h < sharedPairTickHits.Count; h++)
                {
                    var prev = sharedPairTickHits[h];
                    if (!prev.SplitDone && prev.OwnerId == hpUnit.Id && prev.FirstTargetId == sharedPartner.Id
                        && prev.SourceId == sourceId && prev.AbilityCode == dmgAbilityCode && prev.SourceKind == activeDamageSource)
                    {
                        matchedIdx = h;
                        break;
                    }
                }
                if (matchedIdx >= 0)
                {
                    var prev = sharedPairTickHits[matchedIdx];
                    prev.SplitDone = true;
                    sharedPairTickHits[matchedIdx] = prev;
                    float desiredTotal = 0.5f * prev.FirstDamage + 0.5f * amount;
                    float delta = desiredTotal - prev.FirstDamage;
                    if (delta > 1e-4f)
                    {
                        float extraDealt = SubtractHpPool(hpUnit, source, delta, out _, out float extraBarrierDealt);
                        SyncSharedCompanionHealth(hpUnit);
                        if (extraDealt > 0f && hpUnit.Kind == UnitKind.Hero && attackerHero != null && AreHostile(attackerHero, hpUnit))
                        {
                            attackerHero.RoundDamageDealt += extraDealt;
                            attackerHero.TotalDamageDealt += extraDealt;
                            CreditSakuraEvolutionDamage(attackerHero, extraDealt);
                            RecordHeroIncomingDamage(hpUnit, source, attackerHero, extraDealt, extraBarrierDealt, preResistanceAmount);
                        }
                        if (extraDealt > 0f && Dummy.Enabled) Dummy.RecordHit(this, attackerHero, hpUnit, extraDealt);
                        if (extraDealt > 0f && Rounds.PepsimanRace.IsActive && hpUnit.Kind == UnitKind.Hero)
                            OnPepsimanHeroTookDamage(hpUnit, source, extraDealt);
                        if (extraDealt > 0f && Rounds.Duel.IsTriadFighting && hpUnit.Kind == UnitKind.Hero && hpUnit.IsAlive)
                            OnTriadDuelistTookDamage(hpUnit, source, extraDealt, isDoT);
                        if (!hpUnit.IsAlive) KillWithCredit(hpUnit, attackerHero);
                    }
                    else if (delta < -1e-4f && hpUnit.IsAlive)
                    {
                        float refund = -delta;
                        float hpRefund = Math.Min(refund, prev.FirstHpDealt);
                        if (hpRefund > 0f)
                            hpUnit.Health = Math.Min(hpUnit.MaxHealth, hpUnit.Health + hpRefund);
                        float barrierRefund = Math.Min(refund - hpRefund, prev.FirstBarrierDealt);
                        if (barrierRefund > 1e-4f)
                            hpUnit.RefundBarrierDamage(barrierRefund);
                        if (hpUnit.Kind == UnitKind.Hero && attackerHero != null && AreHostile(attackerHero, hpUnit))
                        {
                            attackerHero.RoundDamageDealt = Math.Max(0f, attackerHero.RoundDamageDealt - refund);
                            attackerHero.TotalDamageDealt = Math.Max(0f, attackerHero.TotalDamageDealt - refund);
                            CreditSakuraEvolutionDamage(attackerHero, -refund);
                        }
                        SyncSharedCompanionHealth(hpUnit);
                    }
                    target.LastDamagedTick = Tick;
                    float halfShare = Math.Max(0f, 0.5f * amount);
                    if (target.IsAlive)
                    {
                        for (int i = target.modifiers.Count - 1; i >= 0; i--)
                            if (target.modifiers[i].RemovedOnDamage(source, halfShare))
                                target.modifiers.RemoveAt(i);
                        for (int i = 0; i < target.abilities.Count; i++)
                        {
                            using (BeginAbilityDamageScope(target, i))
                                target.abilities[i].OnOwnerTookDamage(this, target, source, halfShare);
                        }
                    }
                    return halfShare;
                }
            }

            float dealt = SubtractHpPool(hpUnit, source, amount, out float hpDealt, out float barrierDealt);
            // A damage callback can deal a second, lethal hit and run Kill before control returns here.
            bool lethalHit = !hpUnit.IsAlive;
            SyncSharedCompanionHealth(hpUnit);
            if (trackPairSplit && dealt > 0f)
            {
                sharedPairTickHits.Add(new SharedPairHit
                {
                    OwnerId = hpUnit.Id,
                    FirstTargetId = target.Id,
                    SourceId = sourceId,
                    AbilityCode = dmgAbilityCode,
                    SourceKind = activeDamageSource,
                    FirstDamage = dealt,
                    FirstHpDealt = hpDealt,
                    FirstBarrierDealt = barrierDealt,
                    SplitDone = false,
                });
            }
            if (dealt > 0f)
            {
                target.LastDamagedTick = Tick;
                hpUnit.LastDamagedTick = Tick;
                if (hpUnit.Kind == UnitKind.Hero && attackerHero != null && attackerHero != hpUnit)
                {
                    if (AreHostile(attackerHero, hpUnit))
                    {
                        attackerHero.RoundDamageDealt += dealt;
                        attackerHero.TotalDamageDealt += dealt;
                        CreditSakuraEvolutionDamage(attackerHero, dealt);
                    }
                    RecordHeroIncomingDamage(hpUnit, source, attackerHero, dealt, barrierDealt, preResistanceAmount);
                }
                if (source != null && source != target && SkillOpponent(source, target))
                {
                    for (int i = source.modifiers.Count - 1; i >= 0; i--)
                        if (source.modifiers[i].RemovedOnDealDamage)
                            source.modifiers.RemoveAt(i);
                    for (int i = 0; i < source.abilities.Count; i++)
                        using (Acting(source, i)) source.abilities[i].OnOwnerDealtDamage(this, source, target, dealt);
                }
                if (target.IsAlive)
                {
                    for (int i = target.modifiers.Count - 1; i >= 0; i--)
                        if (target.modifiers[i].RemovedOnDamage(source, dealt))
                            target.modifiers.RemoveAt(i);
                    if (hpUnit == target)
                    {
                        for (int i = target.modifiers.Count - 1; i >= 0; i--)
                            if (i < target.modifiers.Count)
                                target.modifiers[i].OnParentTookDamage(this, target, source, dealt);
                    }
                    for (int i = 0; target.IsAlive && i < target.abilities.Count; i++)
                        using (Acting(target, i)) target.abilities[i].OnOwnerTookDamage(this, target, source, dealt);
                }
                if (hpUnit != target && hpUnit.IsAlive)
                {
                    for (int i = hpUnit.modifiers.Count - 1; i >= 0; i--)
                        if (hpUnit.modifiers[i].RemovedOnDamage(source, dealt))
                            hpUnit.modifiers.RemoveAt(i);
                    for (int i = hpUnit.modifiers.Count - 1; i >= 0; i--)
                        if (i < hpUnit.modifiers.Count)
                            hpUnit.modifiers[i].OnParentTookDamage(this, hpUnit, source, dealt);
                    for (int i = 0; hpUnit.IsAlive && i < hpUnit.abilities.Count; i++)
                    {
                        using (BeginAbilityDamageScope(hpUnit, i))
                            hpUnit.abilities[i].OnOwnerTookDamage(this, hpUnit, source, dealt);
                    }
                }
                if (hpUnit.Kind == UnitKind.Hero && attackerHero != null && AreHostile(attackerHero, hpUnit))
                {
                    if (dealt > 0f && attackerHero.IsAlive)
                    {
                        for (int i = attackerHero.modifiers.Count - 1; i >= 0; i--)
                            if (i < attackerHero.modifiers.Count)
                                attackerHero.modifiers[i].OnParentDealtHeroDamage(this, attackerHero, hpUnit, dealt);
                        for (int i = 0; attackerHero.IsAlive && hpUnit.IsAlive && i < attackerHero.abilities.Count; i++)
                            if (attackerHero.abilities[i] is IOwnerHeroDamageListener dmgListener)
                                dmgListener.OnOwnerDealtHeroDamage(this, attackerHero, hpUnit, dealt);
                    }
                    for (int i = 0; i < units.Count; i++)
                    {
                        var ally = units[i];
                        if (ally == hpUnit || ally.Kind != UnitKind.Hero || !ally.IsAlive || !AreAllies(ally, hpUnit)) continue;
                        for (int a = 0; a < ally.abilities.Count; a++)
                            if (ally.abilities[a] is IAllyDamageListener listener)
                            {
                                using (Acting(ally, a)) listener.OnAllyHeroDamaged(this, ally, hpUnit, attackerHero, dealt);
                            }
                    }
                }
                if (Dummy.Enabled) Dummy.RecordHit(this, attackerHero, hpUnit, dealt);
                if (Rounds.PepsimanRace.IsActive && hpUnit.Kind == UnitKind.Hero)
                    OnPepsimanHeroTookDamage(hpUnit, source, dealt);
                if (Rounds.Duel.IsTriadFighting && hpUnit.Kind == UnitKind.Hero && hpUnit.IsAlive)
                    OnTriadDuelistTookDamage(hpUnit, source, dealt, isDoT);
            }
            if (!hpUnit.IsAlive)
            {
                if (BigPepsiCanVehicleModifier.Of(hpUnit) != null)
                    DetonateBigPepsiCan(hpUnit);
                else if (lethalHit) KillWithCredit(hpUnit, attackerHero);
            }
            else if (triggerReactions && !inContractMirrorDamage && dealt > 0f && activeDamageSource != DamageSourceKind.DamageOverTime
                && (source == null || SkillOpponent(source, hpUnit))) OnReactionCharmDamage(source, hpUnit, charmAmount);
            if (!inContractMirrorDamage && dealt > 0f && hpUnit.Kind == UnitKind.Hero && sourceHeroForMult != null
                && sourceHeroForMult != hpUnit && sourceHeroForMult.IsAlive
                && ContractModifier.FindPartnerLink(hpUnit, sourceHeroForMult.Id) != null)
            {
                var prevKind = activeDamageSource;
                int prevCode = activeDamageAbilityCode;
                bool prevMaster = activeDamageFromMaster;
                inContractMirrorDamage = true;
                activeDamageSource = DamageSourceKind.Proc;
                activeDamageAbilityCode = -(int)ItemId.Contract - 2;
                activeDamageFromMaster = false;
                try
                {
                    float mirrorAmount = dealt * (ItemCatalog.ContractMirrorDamagePercent / 100f);
                    ApplyDamage(hpUnit, sourceHeroForMult, mirrorAmount, bypassInvulnerability: true, preResistanceAmount: 0f, isDirect: false, breaksInvisibility: false);
                }
                finally
                {
                    inContractMirrorDamage = false;
                    activeDamageSource = prevKind;
                    activeDamageAbilityCode = prevCode;
                    activeDamageFromMaster = prevMaster;
                }
            }
            return dealt;
        }

        /// <summary>
        /// Detonates <see cref="TremorModifier"/> on <paramref name="target"/> and dispatches every entangled
        /// <see cref="TremorFlavor"/> (Hemorrhage, Reverb, Scorch, or any combination) across allied listeners.
        /// A split burst (<paramref name="part"/>) removes <c>ceil(stacks / parts left)</c> stacks and keeps the rest;
        /// listeners scale their payload by <see cref="TremorBurstPart.Share"/>. <c>default</c> = whole burst.
        /// </summary>
        internal float DetonateTremorBurst(Unit burster, Unit target, bool allowFriendly, bool forceScorch,
            float maxStunDuration, out bool triggeredScorch, TremorBurstPart part = default)
        {
            triggeredScorch = false;
            if (!IsAuthority || burster == null || target == null) return 0f;
            if (IsCounterBlocked(burster, target) || IsSkillFollowUpBlocked(burster, target, includeGraze: true)) return 0f;
            bool canHit = allowFriendly
                ? (target != burster && !target.IsComboProtected && !target.IsProtected && CanAffect(burster, target, isDirect: false))
                : CanHitEnemy(burster, target, isDirect: false);
            if (!canHit) return 0f;

            var tremorHost = target.SharesOwnerHealth ? HealthPoolUnit(target) : target;
            if (tremorHost == null || !tremorHost.IsAlive) return 0f;
            var tremor = TremorModifier.Of(tremorHost);
            if (tremor == null || tremor.Stacks <= 0)
            {
                if (!forceScorch) return 0f;
                var scorchOnly = TremorFlavor.Scorch;
                DispatchTremorBurstToUnit(burster, burster, target, stacks: 0, ref scorchOnly, allowFriendly, forceScorch: true, part);
                triggeredScorch = scorchOnly != TremorFlavor.Scorch;
                return 0f;
            }

            int total = Math.Min(tremor.Stacks, tremor.MaxStacks);
            int stacks = part.PartsLeft <= 1
                ? total
                : (total >= part.PartsLeft ? Math.Min(total, (total + part.PartsLeft - 1) / part.PartsLeft) : 0);
            bool keepsRest = part.PartsLeft > 1 && total - stacks > 0;
            var flavors = tremor.Flavors;
            flavors |= CollectTremorFlavors(burster);
            if (tremor.Caster != null && tremor.Caster != burster && AreAllies(tremor.Caster, burster))
                flavors |= CollectTremorFlavors(tremor.Caster);
            if (forceScorch) flavors |= TremorFlavor.Scorch;

            float stun = stacks * tremor.StunPerStack;
            if (maxStunDuration > 0f && stun > 0f)
                stun = Math.Clamp(stun, 0.15f, maxStunDuration);

            var tremorCaster = tremor.Caster;
            int hemId = tremor.HemorrhageSourceId;
            int revId = tremor.ReverbSourceId;
            int scoId = tremor.ScorchSourceId;

            if (keepsRest) tremor.Stacks = total - stacks;
            else tremorHost.modifiers.Remove(tremor);
            if (stun > 0f)
                ApplyModifier<StunModifier>(target, burster, stun, isDirect: true);

            triggeredScorch = (flavors & TremorFlavor.Scorch) != 0;
            var remaining = flavors;
            if (remaining != TremorFlavor.None && target.IsAlive)
            {
                DispatchTremorBurstToUnit(burster, burster, target, stacks, ref remaining, allowFriendly, forceScorch, part);
                if (remaining != TremorFlavor.None && tremorCaster != null && tremorCaster != burster && AreAllies(tremorCaster, burster))
                    DispatchTremorBurstToUnit(tremorCaster, burster, target, stacks, ref remaining, allowFriendly, forceScorch: false, part);
                TryDispatchFlavorSource(hemId, burster, tremorCaster, target, stacks, ref remaining, allowFriendly, part);
                TryDispatchFlavorSource(revId, burster, tremorCaster, target, stacks, ref remaining, allowFriendly, part);
                TryDispatchFlavorSource(scoId, burster, tremorCaster, target, stacks, ref remaining, allowFriendly, part);
            }
            return stun;
        }

        static TremorFlavor CollectTremorFlavors(Unit unit)
        {
            if (unit == null) return TremorFlavor.None;
            var f = TremorFlavor.None;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is ITremorBurstListener listener)
                    f |= listener.ContributeTremorBurstFlavors(unit);
            return f;
        }

        void TryDispatchFlavorSource(int sourceId, Unit burster, Unit tremorCaster, Unit target, int stacks,
            ref TremorFlavor remaining, bool allowFriendly, TremorBurstPart part)
        {
            if (remaining == TremorFlavor.None || sourceId < 0) return;
            var src = GetUnit(sourceId);
            if (src == null || src == burster || src == tremorCaster || !AreAllies(src, burster)) return;
            DispatchTremorBurstToUnit(src, burster, target, stacks, ref remaining, allowFriendly, forceScorch: false, part);
        }

        void DispatchTremorBurstToUnit(Unit owner, Unit burster, Unit target, int stacks,
            ref TremorFlavor remaining, bool allowFriendly, bool forceScorch, TremorBurstPart part)
        {
            if (owner == null || remaining == TremorFlavor.None || !target.IsAlive) return;
            for (int i = 0; i < owner.abilities.Count && remaining != TremorFlavor.None; i++)
                if (owner.abilities[i] is ITremorBurstListener listener)
                {
                    using (BeginAbilityDamageScope(owner, i))
                        listener.OnTremorBurst(this, owner, burster, target, stacks, ref remaining, allowFriendly, forceScorch, part);
                }
        }
    }
}
