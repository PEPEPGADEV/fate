using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Attack-vs-attack clashes of one tick: active dashes and attacking projectiles.
    public sealed partial class Simulation
    {
        readonly List<MovingAttack> clashAttacks = new List<MovingAttack>();
        readonly List<(float t, int lowId, int highId, int a, int b)> clashes = new List<(float, int, int, int, int)>();
        readonly HashSet<int> deflectedDashUnitIds = new HashSet<int>();

        readonly struct MovingAttack
        {
            public readonly bool IsProjectile;
            public readonly int Index;
            public readonly Projectile Projectile;
            public readonly int AttackId;
            public readonly int Team;
            public readonly int Level;
            public readonly float CollisionRadius;

            public MovingAttack(bool isProjectile, int index, Projectile projectile, int attackId, int team, int level, float collisionRadius)
            {
                IsProjectile = isProjectile;
                Index = index;
                Projectile = projectile;
                AttackId = attackId;
                Team = team;
                Level = level;
                CollisionRadius = collisionRadius;
            }
        }

        // Lua CombatColliderManager:Resolve across all active dashes and attacking projectiles:
        // earliest contact first; Book W deflects equal/lower LVL dashes and projectiles without losing to higher LVL;
        // otherwise equal LVL cancels both and higher LVL cancels only the lower. An unbreakable dash is never
        // cancelled (a lost clash scales its damage). Outcomes reach both sides' listeners after the whole pass.
        // shortcut: clashes are not lag-compensated (both attacks move now); revisit if duels feel unfair at high ping.
        void ResolveAttackClashes()
        {
            clashAttacks.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                var d = u.Dash;
                if (d != null && (d.Params.Level > 0 || d.Params.ClashesAtZeroLevel) && d.PendingEnd == null
                    && u.IsAlive && !IsEffectivelyStunned(u) && !u.IsHiddenFromMap
                    && (!u.IsComboProtected || AllowsComboDash(u, d)))
                    clashAttacks.Add(new MovingAttack(false, i, null, d.Clock.Id, u.Team, d.Params.Level, d.Params.CollisionRadius));
            }
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.Params.CollideWithAttacks && p.Params.Level >= 0 && p.PendingEnd == null)
                    clashAttacks.Add(new MovingAttack(true, i, p, p.Clock.Id, p.Team, p.Params.Level, p.EffectiveCollisionRadius));
            }

            clashes.Clear();
            for (int i = 0; i < clashAttacks.Count; i++)
            for (int j = i + 1; j < clashAttacks.Count; j++)
            {
                var a = clashAttacks[i];
                var b = clashAttacks[j];
                if (!AreAttacksOpposing(a, b)) continue;
                if (IsDashProtectedFrom(a, b) || IsDashProtectedFrom(b, a)) continue;
                if (AttackContactTime(a, b) is float t)
                {
                    int low = Math.Min(a.AttackId, b.AttackId);
                    int high = Math.Max(a.AttackId, b.AttackId);
                    clashes.Add((t, low, high, i, j));
                }
            }
            if (clashes.Count > 1)
                clashes.Sort((x, y) => x.t != y.t ? x.t.CompareTo(y.t) : x.lowId != y.lowId ? x.lowId.CompareTo(y.lowId) : x.highId.CompareTo(y.highId));

            foreach (var (t, _, _, ai, bi) in clashes)
            {
                var a = clashAttacks[ai];
                var b = clashAttacks[bi];
                if (!IsAttackActive(a, out int teamA, out int la) || !IsAttackActive(b, out int teamB, out int lb)) continue;
                var ua = a.IsProjectile ? EffectiveProjectileAttacker(a.Projectile, GetUnit(a.Projectile.SourceId)) : units[a.Index];
                var ub = b.IsProjectile ? EffectiveProjectileAttacker(b.Projectile, GetUnit(b.Projectile.SourceId)) : units[b.Index];
                if (teamA == teamB && (ua == null || ub == null || ua == ub || (!SkillOpponent(ua, ub) && !SkillOpponent(ub, ua)))) continue;
                if (IsDashProtectedFrom(a, b) || IsDashProtectedFrom(b, a) || AlreadyClashed(a, b)) continue;
                if (IsHarmPrevented(ua, ub) || IsHarmPrevented(ub, ua)) continue;
                la = BoostLevelAgainst(ua, ub, la, a.IsProjectile ? 0 : units[a.Index].Dash.Params.LevelClampDelta, a.IsProjectile ? (a.Projectile.Params.CollideWithAttacks ? 0 : 1) : (units[a.Index].Dash.Params.ClashesAtZeroLevel ? 0 : 1), isItem: a.IsProjectile && a.Projectile.SourceItem != ItemId.None);
                lb = BoostLevelAgainst(ub, ua, lb, b.IsProjectile ? 0 : units[b.Index].Dash.Params.LevelClampDelta, b.IsProjectile ? (b.Projectile.Params.CollideWithAttacks ? 0 : 1) : (units[b.Index].Dash.Params.ClashesAtZeroLevel ? 0 : 1), isItem: b.IsProjectile && b.Projectile.SourceItem != ItemId.None);

                // Full-charge dashes only clash with attacks of their own LVL or higher (unless the lower projectile opts in, e.g. Stage 7 Shirou swords).
                if ((!a.IsProjectile && la > lb && IgnoresLowerClash(units[a.Index]) && !(b.IsProjectile && ProjectileEngagesIgnoringHigherClash(b.Projectile)))
                    || (!b.IsProjectile && lb > la && IgnoresLowerClash(units[b.Index]) && !(a.IsProjectile && ProjectileEngagesIgnoringHigherClash(a.Projectile)))) continue;

                if (EvadesClash(a, ua, la, b, ub, lb) || EvadesClash(b, ub, lb, a, ua, la)) continue;

                // Deflecting dashes parry dashes and projectiles without losing a clash to a stronger attack.
                if (!a.IsProjectile && !b.IsProjectile)
                {
                    if (la == lb && DeflectsClashes(ua) && DeflectsClashes(ub))
                    {
                        if (!KeepsUnbreakableDash(ua, lost: false, b.AttackId)) CancelAtContact(ua, t, DashEnd.Parried);
                        if (!KeepsUnbreakableDash(ub, lost: false, a.AttackId)) CancelAtContact(ub, t, DashEnd.Parried);
                        EmitEvent(ua.Id, SimEventKind.DefenseParried);
                        EmitEvent(ub.Id, SimEventKind.DefenseParried);
                        QueueClashOutcome(ua, ua.Dash, ClashOutcome.Tied, ub, ub.Dash, viaDefense: true);
                        continue;
                    }
                    if (la >= lb ? (DashDeflectClash(ua, ub, t, la, lb) || DashDeflectClash(ub, ua, t, lb, la)) : (DashDeflectClash(ub, ua, t, lb, la) || DashDeflectClash(ua, ub, t, la, lb))) continue;
                }
                else if (!a.IsProjectile && b.IsProjectile && DashDeflectProjectile(units[a.Index], b.Projectile, t, la, lb)) continue;
                else if (a.IsProjectile && !b.IsProjectile && DashDeflectProjectile(units[b.Index], a.Projectile, t, lb, la)) continue;

                // Described before the cancel: a cancelled dash keeps its state until FinishDashes.
                MovingAttackSource(a, ua, out int ia, out var ca);
                MovingAttackSource(b, ub, out int ib, out var cb);
                bool aIsCombo = IsMovingAttackCombo(ua, ia);
                bool bIsCombo = IsMovingAttackCombo(ub, ib);
                bool silentA = la < lb && a.IsProjectile && NotifyProjectileLostClash(a.Projectile, b.IsProjectile ? b.Projectile : null, b.IsProjectile ? null : units[b.Index], t);
                bool silentB = lb < la && b.IsProjectile && NotifyProjectileLostClash(b.Projectile, a.IsProjectile ? a.Projectile : null, a.IsProjectile ? null : units[a.Index], t);
                if (la <= lb) CancelAttackAtContact(a, t, la == lb, b.AttackId, silentA, opponentIsCombo: bIsCombo);
                if (lb <= la) CancelAttackAtContact(b, t, la == lb, a.AttackId, silentB, opponentIsCombo: aIsCombo);
                QueueClashOutcome(ua, ia, ca, la > lb ? ClashOutcome.Won : la == lb ? ClashOutcome.Tied : ClashOutcome.Lost, ub, ib, cb, viaDefense: false);
            }
            FlushClashOutcomes();
        }

        bool AreAttacksOpposing(MovingAttack a, MovingAttack b)
        {
            if (a.Team != b.Team) return true;
            var ua = a.IsProjectile ? EffectiveProjectileAttacker(a.Projectile, GetUnit(a.Projectile.SourceId)) : units[a.Index];
            var ub = b.IsProjectile ? EffectiveProjectileAttacker(b.Projectile, GetUnit(b.Projectile.SourceId)) : units[b.Index];
            return ua != null && ub != null && ua != ub && (SkillOpponent(ua, ub) || SkillOpponent(ub, ua));
        }

        static bool IsMovingAttackCombo(Unit attacker, int abilityIndex) =>
            attacker != null && abilityIndex >= 0 && abilityIndex < attacker.abilities.Count
            && attacker.abilities[abilityIndex].IsComboFor(attacker);

        static bool AllowsComboDash(Unit u, DashState d) =>
            d.AbilityIndex >= 0 && u.abilities[d.AbilityIndex].AllowsDashWhileComboAnchored;

        bool IsDashProtectedFrom(MovingAttack dashSide, MovingAttack other) =>
            !dashSide.IsProjectile && units[dashSide.Index].IsProtected
            && !(other.IsProjectile && other.Projectile.Params.BypassInvulnerability && units[dashSide.Index].Kind == UnitKind.Hero);

        // An unbreakable dash resolves each opposing attack once (overlapping bodies would otherwise clash every tick).
        bool AlreadyClashed(MovingAttack a, MovingAttack b) =>
            (!a.IsProjectile && units[a.Index].Dash is DashState da && da.clashedAttackIds.Contains(b.AttackId))
            || (!b.IsProjectile && units[b.Index].Dash is DashState db && db.clashedAttackIds.Contains(a.AttackId));

        bool EvadesClash(MovingAttack own, Unit unit, int level, MovingAttack other, Unit opponent, int opponentLevel)
        {
            if (own.IsProjectile) return false;
            MovingAttackSource(other, opponent, out int ability, out var cast);
            return EvadesClash(unit, level, opponent, ability, cast, other.AttackId, opponentLevel);
        }

        static bool IgnoresLowerClash(Unit u) =>
            u.Dash is DashState d && d.AbilityIndex >= 0 && u.abilities[d.AbilityIndex].IgnoresLowerLevelClash(u, d);

        static bool DeflectsClashes(Unit u) =>
            u.Dash is DashState d && d.AbilityIndex >= 0 && u.abilities[d.AbilityIndex].DeflectsClashingAttacks(u, d);

        void MovingAttackSource(MovingAttack m, Unit attacker, out int abilityIndex, out CastRef cast)
        {
            if (m.IsProjectile) { DescribeProjectileAttack(m.Projectile, out _, out abilityIndex, out cast); return; }
            var d = attacker?.Dash;
            abilityIndex = d?.AbilityIndex ?? -1;
            cast = d?.Cast ?? CastRef.None;
        }

        bool IsAttackActive(MovingAttack m, out int team, out int level)
        {
            if (m.IsProjectile)
            {
                var p = m.Projectile;
                team = p.Team;
                level = p.Params.Level;
                return p.PendingEnd == null && p.IsActiveInList;
            }
            var u = units[m.Index];
            team = u.Team;
            level = u.Dash?.Params.Level ?? 0;
            return u.IsAlive && !IsEffectivelyStunned(u) && u.Dash != null && u.Dash.PendingEnd == null
                && !deflectedDashUnitIds.Contains(u.Id);
        }

        float? AttackContactTime(MovingAttack a, MovingAttack b)
        {
            if (!a.IsProjectile && !b.IsProjectile)
                return DashContactTime(units[a.Index], units[b.Index], Math.Max(a.CollisionRadius, b.CollisionRadius) + HullRadius + 1f);
            if (a.IsProjectile && b.IsProjectile)
            {
                var pa = a.Projectile;
                var pb = b.Projectile;
                return ContactTime(pa.From, pa.Position, pb.From, pb.Position, a.CollisionRadius + b.CollisionRadius);
            }
            var dashUnit = a.IsProjectile ? units[b.Index] : units[a.Index];
            var proj = a.IsProjectile ? a.Projectile : b.Projectile;
            // Lua combat_collision.lua: a projectile meets the dashing body, not the dash's wider hit reach.
            return DashProjectileContactTime(dashUnit, proj, proj.EffectiveCollisionRadius + HullRadius + 1f);
        }

        static float? DashProjectileContactTime(Unit dashUnit, Projectile proj, float radius)
        {
            var segments = dashUnit.Dash.Segments;
            if (segments == null || segments.Count == 0)
                return ContactTime(dashUnit.Dash.From, dashUnit.Position, proj.From, proj.Position, radius);
            var pDelta = proj.Position - proj.From;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                var pStart = proj.From + pDelta * seg.Start;
                var pEnd = proj.From + pDelta * seg.End;
                if (ContactTime(seg.From, seg.To, pStart, pEnd, radius) is float t)
                    return seg.Start + (seg.End - seg.Start) * t;
            }
            return null;
        }

        void CancelAttackAtContact(MovingAttack m, float t, bool equalLevel, int opponentAttackId, bool silent = false, bool opponentIsCombo = false)
        {
            var kind = equalLevel ? SimEventKind.AttackClash : SimEventKind.DefensePierced;
            if (m.IsProjectile)
            {
                var p = m.Projectile;
                p.PendingEnd = ProjectileEnd.Collide;
                p.Position = p.From + (p.Position - p.From) * t;
                if (!silent) EmitEvent(p.SourceId, kind, position: p.Position);
            }
            else
            {
                var u = units[m.Index];
                if (!KeepsUnbreakableDash(u, lost: !equalLevel, opponentAttackId, opponentIsCombo)) CancelAtContact(u, t);
                if (!silent) EmitEvent(u.Id, kind);
            }
        }

        bool DashDeflectProjectile(Unit defender, Projectile proj, float t, int defLevel, int projLevel)
        {
            if (!DeflectsClashes(defender)) return false;
            var own = defender.Dash;
            if (projLevel > defLevel) return true;
            DescribeProjectileAttack(proj, out var projAttacker, out int projAbility, out var projCast);
            var projAt = proj.From + (proj.Position - proj.From) * t;
            var defAt = DashPositionAt(defender, t, out _);
            var normal = DeflectNormal(proj.Direction, projAt - defAt, (Tick + defender.Id) % 2 == 0);
            Unit redirectTarget = null;
            if (own.AbilityIndex >= 0 && own.AbilityIndex < defender.abilities.Count
                && defender.abilities[own.AbilityIndex] is IParryRedirectAbility redirector)
                redirector.TryChooseParryRedirectTarget(this, defender, EffectiveProjectileAttacker(proj, GetUnit(proj.SourceId)), projAt, out redirectTarget);
            proj.Position = projAt;
            if (ParryProjectile(proj, defender.Team, normal, defender, redirectTarget))
            {
                EmitEvent(defender.Id, SimEventKind.DefenseParried);
                QueueClashOutcome(defender, own.AbilityIndex, own.Cast, ClashOutcome.Won, projAttacker, projAbility, projCast, viaDefense: true, defLevel);
                if (own.AbilityIndex >= 0)
                {
                    using (BeginAbilityDamageScope(defender, own.AbilityIndex))
                        defender.abilities[own.AbilityIndex].OnDefenseParried(this, defender, proj.Direction);
                }
                if (projLevel == defLevel && own.PendingEnd == null) own.PendingEnd = DashEnd.Parried;
                return true;
            }
            return projLevel < defLevel;
        }

        // Deflect protection stays until FinishDashes, including an equal-LVL parry.
        bool DashDeflectClash(Unit defender, Unit attacker, float t, int defLevel, int atkLevel)
        {
            if (!DeflectsClashes(defender)) return false;
            var own = defender.Dash;
            var other = attacker.Dash;
            if (atkLevel > defLevel) return !DeflectsClashes(attacker);
            if (other.Parried) return true;
            QueueClashOutcome(defender, own, ClashOutcome.Won, attacker, other, viaDefense: true, defLevel);
            if (KeepsUnbreakableDash(attacker, lost: atkLevel < defLevel, own.Clock.Id, opponentIsCombo: IsMovingAttackCombo(defender, own.AbilityIndex)))
            {
                EmitEvent(defender.Id, SimEventKind.DefenseParried);
                if (own.AbilityIndex >= 0 && own.AbilityIndex < defender.abilities.Count)
                {
                    var headingDir = other.Destination - DashPositionAt(attacker, t, out _);
                    using (BeginAbilityDamageScope(defender, own.AbilityIndex))
                        defender.abilities[own.AbilityIndex].OnDefenseParried(this, defender, headingDir);
                }
                if (atkLevel < defLevel)
                {
                    other.hitIds.Add(defender.Id);
                    if (GetSharedHealthPartner(defender) is Unit sharedPartner)
                        other.hitIds.Add(sharedPartner.Id);
                }
                if (atkLevel == defLevel && own.PendingEnd == null) own.PendingEnd = DashEnd.Parried;
                return true;
            }
            var attackerAt = DashPositionAt(attacker, t, out int segIndex);
            var defenderAt = DashPositionAt(defender, t, out _);
            if (segIndex >= 0 && other.Waypoints != null && segIndex < other.Waypoints.Length)
            {
                other.WaypointIndex = segIndex;
                other.Destination = other.Waypoints[segIndex];
                if (other.Arrived && (segIndex + 1 < other.Waypoints.Length || Vector2.DistanceSquared(attackerAt, other.Destination) > 1f))
                    other.Arrived = false;
            }
            else if (other.Arrived && Vector2.DistanceSquared(attackerAt, other.Destination) > 1f)
            {
                other.Arrived = false;
            }
            var heading = other.Destination - attackerAt;
            if (heading.LengthSquared() < 1e-6f && other.Waypoints != null && other.WaypointIndex + 1 < other.Waypoints.Length)
            {
                other.Destination = other.Waypoints[++other.WaypointIndex];
                heading = other.Destination - attackerAt;
            }
            var normal = DeflectNormal(heading, attackerAt - defenderAt, (Tick + defender.Id) % 2 == 0);
            Unit redirectTarget = null;
            if (own.AbilityIndex >= 0 && own.AbilityIndex < defender.abilities.Count
                && defender.abilities[own.AbilityIndex] is IParryRedirectAbility redirector)
                redirector.TryChooseParryRedirectTarget(this, defender, attacker, attackerAt, out redirectTarget);
            attacker.Position = attackerAt;
            other.From = attackerAt;
            other.Segments?.Clear();
            if (ParryDash(attacker, other, normal, defender, redirectTarget))
            {
                deflectedDashUnitIds.Add(attacker.Id);
                EmitEvent(defender.Id, SimEventKind.DefenseParried);
                if (own.AbilityIndex >= 0)
                {
                    using (BeginAbilityDamageScope(defender, own.AbilityIndex))
                        defender.abilities[own.AbilityIndex].OnDefenseParried(this, defender, heading);
                }
            }
            else
                CancelAtContact(attacker, t);
            if (atkLevel == defLevel && own.PendingEnd == null) own.PendingEnd = DashEnd.Parried;
            return true;
        }

        internal static Vector2 DashPositionAt(Unit unit, float t, out int segmentIndex)
        {
            var d = unit.Dash;
            segmentIndex = -1;
            if (d.Segments != null)
                foreach (var segment in d.Segments)
                    if (t <= segment.End) { segmentIndex = segment.Index; return segment.At(t); }
            return d.From + (unit.Position - d.From) * t;
        }

        static void CancelAtContact(Unit unit, float t, DashEnd reason = DashEnd.Collide)
        {
            unit.Dash.PendingEnd = reason;
            unit.Position = DashPositionAt(unit, t, out _);
        }

        static float? DashContactTime(Unit a, Unit b, float radius)
        {
            var first = a.Dash.Segments;
            var second = b.Dash.Segments;
            int firstCount = first != null && first.Count > 0 ? first.Count : 1;
            int secondCount = second != null && second.Count > 0 ? second.Count : 1;
            if ((first == null || first.Count == 0) && (second == null || second.Count == 0))
                return ContactTime(a.Dash.From, a.Position, b.Dash.From, b.Position, radius);

            int i = 0, j = 0;
            while (i < firstCount && j < secondCount)
            {
                var x = first != null && first.Count > 0 ? first[i] : new DashSegment(a.Dash.From, a.Position, 0f, 1f, 0);
                var y = second != null && second.Count > 0 ? second[j] : new DashSegment(b.Dash.From, b.Position, 0f, 1f, 0);
                float start = Math.Max(x.Start, y.Start), end = Math.Min(x.End, y.End);
                if (ContactTime(x.At(start), x.At(end), y.At(start), y.At(end), radius) is float t)
                    return start + (end - start) * t;
                if (x.End <= y.End) i++;
                if (y.End <= x.End) j++;
            }
            return null;
        }
    }
}
