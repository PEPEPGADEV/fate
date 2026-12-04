using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        /// <summary>Recent-damage window (simulated seconds) during which an enemy hero earns an assist on kill.</summary>
        public const float AssistWindowSeconds = 15f;

        internal int activeDamageAbilityCode = int.MinValue;

        void RecordHeroKillStats(Unit victim, Unit killer)
        {
            victim.Deaths = (ushort)Math.Min(ushort.MaxValue, victim.Deaths + 1);
            int killerId = -1;
            if (killer != null)
            {
                killer.Kills = (ushort)Math.Min(ushort.MaxValue, killer.Kills + 1);
                killerId = killer.Id;
            }
            if (victim.recentDamageTicks.Count > 0)
            {
                long assistWindowTicks = (long)MathF.Ceiling(AssistWindowSeconds * TickRate);
                foreach (var kv in victim.recentDamageTicks)
                {
                    if (kv.Key == killerId || Tick - kv.Value > assistWindowTicks) continue;
                    var assister = GetUnit(kv.Key);
                    if (assister != null && IsRoundHero(assister) && assister.Team != victim.Team)
                        assister.Assists = (ushort)Math.Min(ushort.MaxValue, assister.Assists + 1);
                }
                victim.recentDamageTicks.Clear();
            }
        }

        public void Dispel(Unit target, bool strong, bool buffs = false, bool debuffs = true)
        {
            if (!IsAuthority || target == null || !target.IsAlive) return;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
            {
                var m = target.modifiers[i];
                if (!m.CanDispel(strong, buffs, debuffs)) continue;
                target.modifiers.RemoveAt(i);
                m.OnDispelled(this, target);
            }
            if (debuffs)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i].Team == target.Team) continue;
                    for (int a = 0; a < units[i].abilities.Count; a++)
                        units[i].abilities[a].OnEnemyDispelled(units[i], target, strong);
                }
            }
        }

        /// <summary>Lua TargetingPolicy:CanAffect — unified filter across combo protection, invulnerability, and direct-only protection.</summary>
        public bool CanAffect(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false)
        {
            if (target == null || !target.IsTargetable) return false;
            bool friendly = caster != null && caster.Team == target.Team;
            if (!friendly && target.IsComboProtected) return false;
            if (!friendly && target.IsProtected && !(bypassInvulnerability && target.Kind == UnitKind.Hero)) return false;
            if (caster != target && target.IsDirectOnly && !isDirect) return false;
            return true;
        }

        public bool CanHitEnemy(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false) =>
            caster != null && target != null && target != caster && target.Team != caster.Team
            && CanAffect(caster, target, isDirect, bypassInvulnerability);

        public float Heal(Unit target, float amount)
        {
            if (!IsAuthority || target == null || !target.IsAlive || target.HealingDisabled || !(amount > 0f))
                return 0f;
            float before = target.Health;
            target.Health = Math.Min(target.MaxHealth, target.Health + amount);
            return target.Health - before;
        }

        public void ApplyKnockback(Unit target, Unit caster, Vector2 direction, float distance, float duration, float height = 0f,
            bool isDirect = true, Ability source = null, bool passThroughTerrain = false)
        {
            if ((!IsAuthority && target != caster) || !CanAffect(caster, target, isDirect) || !(duration > 0f)) return;
            if (target.IsAnchored || IsKnockbackBlocked(target)) return;
            DisplaceUnit(target);
            direction = SafeForwardOr(direction, target.Facing);
            float safeDist = distance > 0f ? distance : 0f;
            float safeHeight = height > 0f ? height : 0f;
            int sourceIdx = source != null && caster != null ? caster.abilities.IndexOf(source) : -1;
            byte startZone = 0;
            ushort startComp = 0;
            if (passThroughTerrain && Nav != null && Nav.IsLoaded)
                Nav.ResolveZoneAndComponent(target.Position, out startZone, out startComp);
            target.Knockback = new KnockbackState(target.Position, target.Position + direction * safeDist, duration,
                caster?.Id ?? target.Id, 0f, safeHeight, sourceIdx, passThroughTerrain, startZone, startComp);
        }

        bool IsKnockbackBlocked(Unit target)
        {
            for (int a = 0; a < target.abilities.Count; a++)
                if (target.abilities[a].BlocksSameTickCounterHit(this, target)) return true;
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
                for (int a = 0; a < owner.abilities.Count; a++)
                    if (owner.abilities[a].BlocksTargetKnockback(owner, target)) return true;
            }
            return false;
        }

        /// <summary>
        /// Lua CustomDefense:Apply: replaces the target's regular or persistent defense with a new one. A parry calls
        /// <paramref name="source"/>.OnDefenseParried (Lua on_parry) when the source is the target's own ability.
        /// </summary>
        public DefenseModifier ApplyDefense(Unit target, Unit caster, int level, float duration, float angle, ParryKind parry, Ability source = null, bool persistent = false)
        {
            if (!IsAuthority || !target.IsAlive || !(duration > 0f) || level <= 0 || !(angle > 0f && angle <= 360f)) return null;
            target.modifiers.RemoveAll(m => m is DefenseModifier dm && dm.Persistent == persistent);
            var d = new DefenseModifier { Parent = target, Caster = caster, Remaining = duration, Level = Math.Min(level, 6), Angle = angle, Parry = parry, SourceAbility = source == null ? -1 : target.abilities.IndexOf(source), Persistent = persistent };
            target.modifiers.Add(d);
            return d;
        }

        internal void SyncAbilityDefense(Unit target, Ability source, int level, float angle)
        {
            if (!IsAuthority || target == null || source == null) return;
            int idx = target.abilities.IndexOf(source);
            if (idx < 0) return;
            int clampedLevel = Math.Min(level, 6);
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is DefenseModifier d && !d.Persistent && d.SourceAbility == idx)
                {
                    d.Level = clampedLevel;
                    d.Angle = angle;
                }
            }
        }

        /// <summary>
        /// Lua CustomDefense:ResolveHit across regular and persistent slots: the stronger defense meets the hit
        /// first; persistent defenses (Guard Charm) do not break when pierced. LVL 0 attacks ignore defenses.
        /// </summary>
        public DefenseResult ResolveDefense(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, out Vector2 normal, Vector2? targetPosition = null, bool isProjectile = false, float blockedDamage = 0f, Ability attackerAbility = null, Unit attacker = null)
        {
            var result = ResolveDefenseInternal(target, attackLevel, travel, attackPosition, canParry, isProjectile, out normal, out var resolved, targetPosition);
            if (result == DefenseResult.Blocked || result == DefenseResult.Parried)
                NotifyDefenseBlockedDamage(target, resolved, blockedDamage, result == DefenseResult.Parried, attackerAbility, attacker);
            return result;
        }

        internal DefenseResult ResolveDefenseInternal(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, bool isProjectile, out Vector2 normal, out DefenseModifier resolvedDefense, Vector2? targetPosition = null)
        {
            normal = default;
            resolvedDefense = null;
            if (attackLevel <= 0) return DefenseResult.NoDefense;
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
            if (first == null || (second != null && second.Level > first.Level))
            {
                first = persistent;
                second = regular;
            }
            var result = ResolveSingleDefense(target, first, attackLevel, travel, attackPosition, canParry, isProjectile, out normal, targetPosition);
            if (result == DefenseResult.Blocked || result == DefenseResult.Parried)
            {
                resolvedDefense = first;
                return result;
            }
            if (second != null && (result == DefenseResult.NoDefense || result == DefenseResult.Pierced))
            {
                var next = ResolveSingleDefense(target, second, attackLevel, travel, attackPosition, canParry, isProjectile, out var nextNormal, targetPosition);
                if (next != DefenseResult.NoDefense)
                {
                    normal = nextNormal;
                    if (next == DefenseResult.Blocked || next == DefenseResult.Parried)
                        resolvedDefense = second;
                    return next;
                }
            }
            return result;
        }

        DefenseResult ResolveSingleDefense(Unit target, DefenseModifier d, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, bool isProjectile, out Vector2 normal, Vector2? targetPosition)
        {
            normal = default;
            if (d == null) return DefenseResult.NoDefense;
            if (d.Angle < 360f)
            {
                float length = travel.Length() * target.Facing.Length();
                if (length < 1e-6f) return DefenseResult.NoDefense;
                float dot = -Vector2.Dot(target.Facing, travel) / length;
                if (dot < MathF.Cos(d.Angle * MathF.PI / 360f) - 1e-6f) return DefenseResult.NoDefense;
            }
            if (attackLevel > d.Level)
            {
                if (IsAuthority && !d.Persistent) target.modifiers.Remove(d);
                EmitEvent(target.Id, SimEventKind.DefensePierced);
                if (!d.Persistent && d.SourceAbility >= 0 && d.SourceAbility < target.abilities.Count)
                    target.abilities[d.SourceAbility].OnDefensePierced(this, target);
                return DefenseResult.Pierced;
            }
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
                target.abilities[d.SourceAbility].OnDefenseParried(this, target, travel);
            EmitEvent(target.Id, SimEventKind.DefenseParried);
            return DefenseResult.Parried;
        }

        internal void NotifyDefenseBlockedDamage(Unit target, DefenseModifier defense, float blockedDamage, bool parried, Ability attackerAbility = null, Unit attacker = null)
        {
            if (target == null) return;
            float safeDmg = Math.Max(0f, blockedDamage);
            if (defense != null && defense.SourceAbility >= 0 && defense.SourceAbility < target.abilities.Count && safeDmg > 0f)
                target.abilities[defense.SourceAbility].OnDefenseBlockedDamage(this, target, safeDmg, parried);
            if (attackerAbility != null && attacker != null)
                attackerAbility.OnAttackBlockedByDefense(this, attacker, target, safeDmg, parried);
        }

        /// <summary>Estimates post-mitigation damage that <paramref name="source"/> would deal to <paramref name="target"/> without mutating state.</summary>
        internal float EstimateHitDamage(Unit source, Unit target, float rawAmount, bool magical)
        {
            if (target == null || !(rawAmount > 0f)) return 0f;
            float amount = magical ? rawAmount * (1f - target.MagicResistance) : rawAmount;
            amount *= source != null ? source.OutgoingDamageMultiplier : 1f;
            float dr = target.IncomingDamageReduction;
            if (dr > 0f) amount *= 1f - dr;
            float amp = target.IncomingDamageMultiplier;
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

        /// <summary>Removes the target's defense if <paramref name="source"/> (its own ability) gave it.</summary>
        public void RemoveDefense(Unit target, Ability source)
        {
            int index = target.abilities.IndexOf(source);
            target.modifiers.RemoveAll(m => m is DefenseModifier d && d.SourceAbility == index);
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
            unit != null && unit.Facing.LengthSquared() > 1e-12f ? Vector2.Normalize(unit.Facing) : Vector2.UnitX;

        internal static Vector2 SafeForwardOr(Vector2 primary, Vector2 fallback) =>
            primary.LengthSquared() > 1e-12f ? Vector2.Normalize(primary)
            : fallback.LengthSquared() > 1e-12f ? Vector2.Normalize(fallback)
            : Vector2.UnitX;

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
            if ((target.IsComboProtected || target.IsProtected) && caster?.Team != target.Team) return true;
            if (Dummy.IsInfiniteHpTarget(this, target)) return true;
            if (target.Kind == UnitKind.Master)
            {
                float postHp = Math.Max(1f, preHitHealth - finalDamage);
                if (target.MasterState == MasterState.LenLastStand)
                    return MasterCoreAbility.Of(target)?.KeepsHealth == true && postHp > 1.0001f;
                return target.MasterState == MasterState.Active && (postHp > 1.0001f || target.Loadout == Loadouts.Len);
            }
            return preHitHealth + target.Barrier > finalDamage;
        }

        /// <summary>Mirror-safe displacement check after a hit (false if a Master dropped into Downed or immovable LenLastStand).</summary>
        internal bool CanDisplaceAfterHit(Unit caster, Unit target, float preHitHealth, float finalDamage)
        {
            if (!SurvivedHit(caster, target, preHitHealth, finalDamage) || target.IsAnchored) return false;
            if (IsAuthority) return true;
            if ((target.IsComboProtected || target.IsProtected) && caster?.Team != target.Team) return true;
            if (target.Kind == UnitKind.Master)
                return target.MasterState == MasterState.Active && Math.Max(1f, preHitHealth - finalDamage) > 1.0001f;
            return true;
        }

        /// <summary>Applies damage on authority; on the client mirror predicts whether the hit would deal damage without mutating HP.</summary>
        internal bool PredictDamageHit(Unit caster, Unit target, float amount, float preResistanceAmount = -1f, bool isDirect = true)
        {
            float scaled = amount * (caster?.OutgoingDamageMultiplier ?? 1f);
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

        /// <summary>Turns Facing toward FacingGoal by the Dota turn rate (radians per 0.03 s).</summary>
        static void Turn(Unit unit, float dt)
        {
            float step = unit.CurrentTurnRate / 0.03f * dt;
            float current = MathF.Atan2(unit.Facing.Y, unit.Facing.X);
            float goal = MathF.Atan2(unit.FacingGoal.Y, unit.FacingGoal.X);
            float delta = goal - current;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            if (MathF.Abs(delta) <= step) { unit.Facing = unit.FacingGoal; return; }
            float a = current + MathF.Sign(delta) * step;
            unit.Facing = new Vector2(MathF.Cos(a), MathF.Sin(a));
        }

        // Refreshing the same modifier type from the same caster keeps the later deadline.
        public T ApplyModifier<T>(Unit target, Unit caster, float duration, bool isDirect = true) where T : Modifier, new()
        {
            if (!IsAuthority || !(duration > 0f) || !CanAffect(caster, target, isDirect)) return null;
            var modifier = new T { Parent = target, Caster = caster, Remaining = duration };
            if (modifier is StunModifier stun) stun.CreatedTick = Tick;
            if (modifier.Stuns)
            {
                if (target.IsAnchored || target.IsAntiStunned || ReactionCharmModifier.IsStunGuarded(target))
                    return null;
                for (int i = 0; i < target.abilities.Count; i++)
                {
                    var a = target.abilities[i];
                    if (a.BlocksSameTickCounterHit(this, target)) return null;
                    if (a is ISameTickStunGuardAbility guard && guard.BlocksSameTickStun(this, target, modifier)) return null;
                }
            }
            foreach (var m in target.modifiers)
            {
                if (m is T existing && existing.Caster == caster)
                {
                    existing.Remaining = Math.Max(existing.Remaining, duration);
                    if (existing is StunModifier existingStun) existingStun.CreatedTick = Tick;
                    if (modifier.Stuns)
                        target.modifiers.RemoveAll(mod => mod is VanishStepModifier v && !v.Hidden);
                    return existing;
                }
            }
            target.modifiers.Add(modifier);
            if (modifier.Stuns)
            {
                target.modifiers.RemoveAll(m => m is VanishStepModifier v && !v.Hidden);
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnOwnerStunned(this, target, subTick: true);
            }
            return modifier;
        }

        /// <summary>Applies magical damage (reduced by target <see cref="Unit.MagicResistance"/>) while passing raw pre-resistance damage to reaction charms.</summary>
        public float ApplyMagicalDamage(Unit source, Unit target, float rawAmount, bool bypassInvulnerability = false, bool isDirect = true) =>
            ApplyDamage(source, target, rawAmount * (1f - (target?.MagicResistance ?? 0f)), bypassInvulnerability, rawAmount, isDirect);

        // Returns the damage actually dealt (including damage absorbed by all-damage barriers).
        public float ApplyDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false, float preResistanceAmount = -1f, bool isDirect = true)
        {
            if (!IsAuthority || !(amount > 0f) || !CanAffect(source, target, isDirect, bypassInvulnerability)) return 0f;
            if (source != null && source != target && source.Team != target.Team)
            {
                for (int i = 0; i < target.abilities.Count; i++)
                    if (target.abilities[i].TryInterceptDamage(this, target, source, amount)) return 0f;
            }
            float mult = source != null ? source.OutgoingDamageMultiplier : 1f;
            float charmAmount = (preResistanceAmount >= 0f ? preResistanceAmount : amount) * mult;
            amount *= mult;
            float dr = target.IncomingDamageReduction;
            if (dr > 0f) amount *= 1f - dr;
            float amp = target.IncomingDamageMultiplier;
            if (amp != 1f) amount *= amp;
            // Lua modifier_custom_invisible: dealing damage breaks invisibility.
            source?.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (target.Kind == UnitKind.Master)
            {
                float before = target.Health;
                target.Health = Math.Max(1f, target.Health - amount);
                float masterDealt = Math.Min(amount, before);
                if (target.Health < before) target.LastDamagedTick = Tick;
                if (masterDealt > 0f && source != null && source != target && source.Team != target.Team)
                {
                    for (int i = 0; i < source.abilities.Count; i++)
                        source.abilities[i].OnOwnerDealtDamage(this, source, target, masterDealt);
                }
                MasterCoreAbility.Of(target)?.OnMasterDamaged(this, target);
                return masterDealt;
            }
            bool infiniteHp = Dummy.IsInfiniteHpTarget(this, target);
            float absorbed = target.AbsorbBarrierDamage(amount);
            float remaining = Math.Max(0f, amount - absorbed);
            float hpDealt;
            if (infiniteHp)
            {
                hpDealt = remaining;
                target.Health = Math.Max(1f, target.Health - remaining);
            }
            else
            {
                hpDealt = Math.Min(remaining, target.Health);
                target.Health -= hpDealt;
            }
            float dealt = absorbed + hpDealt;
            if (dealt > 0f)
            {
                target.LastDamagedTick = Tick;
                var attackerHero = source == null ? null : (source.Kind == UnitKind.Hero ? source : GetHero(source));
                if (target.Kind == UnitKind.Hero && attackerHero != null && attackerHero.Team != target.Team)
                {
                    attackerHero.RoundDamageDealt += dealt;
                    attackerHero.TotalDamageDealt += dealt;
                    target.LastDamageSourceHeroId = attackerHero.Id;
                    target.recentDamageTicks[attackerHero.Id] = Tick;
                    target.LastDamageAbilityCode = activeDamageAbilityCode != int.MinValue
                        ? activeDamageAbilityCode
                        : source == attackerHero && source.Dash != null ? source.Dash.AbilityIndex
                        : source == attackerHero && source.LastExecuteTick == Tick ? source.LastExecuteAbility
                        : -1;
                }
                if (source != null && source != target && source.Team != target.Team)
                {
                    for (int i = 0; i < source.abilities.Count; i++)
                        source.abilities[i].OnOwnerDealtDamage(this, source, target, dealt);
                }
                if (target.IsAlive)
                {
                    for (int i = 0; i < target.abilities.Count; i++)
                        target.abilities[i].OnOwnerTookDamage(this, target, source, dealt);
                }
                if (Dummy.Enabled) Dummy.RecordHit(this, attackerHero, target, dealt);
            }
            if (!target.IsAlive) Kill(target);
            else if (dealt > 0f) OnReactionCharmDamage(source, target, charmAmount);
            return dealt;
        }
    }
}
