using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public void CancelCast(Unit unit, bool startCooldown)
        {
            var cast = unit?.Casting;
            if (cast == null) return;
            unit.Casting = null;
            if (cast is ZenitsuF zf)
            {
                if (startCooldown) zf.CooldownRemaining = Wtf ? 0f : zf.Cooldown;
                zf.OnCastInterrupted(this, unit);
                return;
            }
            if (startCooldown && !(cast is MasterCastAbility))
                cast.CooldownRemaining = Wtf ? 0f : cast is MasterAbilityBase mb ? mb.EffectiveCooldown(unit) : cast.Cooldown;
            else if (!startCooldown && cast is MasterCastAbility)
                cast.CooldownRemaining = 0f;
            cast.OnCastInterrupted(this, unit);
        }


        public bool Apply(Unit unit, Order order)
        {
            if (Paused || unit == null || !IsFinite(order.Point) || !float.IsFinite(order.Angle)) return false;
            if (order.Kind == OrderKind.UseItem)
                return UseItem(unit.Kind == UnitKind.Hero ? unit : GetHero(unit), order.AbilityIndex, order.Point, order.TargetUnitId);
            if (order.ForMaster && unit.Kind == UnitKind.Hero)
            {
                var master = GetMaster(unit);
                if (master == null) return false;
                master.ViewLag = unit.ViewLag;
                unit = master;
                order = order.WithMaster(false);
            }
            if (unit.Kind == UnitKind.Master && order.Kind == OrderKind.AttackMove
                && unit.Loadout == Loadouts.Len && unit.MasterState == MasterState.Active && unit.MasterIsLenCat)
            {
                if (unit.Dash != null) return true;
                var catDash = LenCatDash.Of(unit);
                return catDash != null && IssueCast(unit, catDash, CastTarget.At(order.Point));
            }
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].BlocksOrder(unit, order)) return false;
            switch (order.Kind)
            {
                case OrderKind.Move:
                    return TryBufferOrder(unit, order) || IssueMove(unit, order.Point);
                case OrderKind.AttackMove:
                    if (unit.Kind == UnitKind.Hero && order.TargetUnitId >= 0
                        && GetUnit(order.TargetUnitId) is Unit attackTarget
                        && IsValidAttackTarget(unit, attackTarget))
                        return IssueAttackTarget(unit, attackTarget);
                    return TryBufferOrder(unit, order) || IssueAttackMove(unit, order.Point);
                case OrderKind.Cast:
                    if (Rounds.InBuyPhase) return false;
                    if (order.AbilityIndex < 0 || order.AbilityIndex >= unit.abilities.Count) return false;
                    // Created by ChatGPT/Codex: resolve and validate a unit target on the authoritative world.
                    if (order.TargetUnitId < -1 || (order.TargetUnitId >= 0 && GetUnit(order.TargetUnitId) == null)) return false;
                    // Created by ChatGPT/Codex: scripted recoveries buffer validated orders.
                    if (!unit.abilities[order.AbilityIndex].IsPassive && !(unit.abilities[order.AbilityIndex] is IkkiR)
                        && TryBufferOrder(unit, order)) return true;
                    return IssueCast(unit, ActiveForm(unit, order.AbilityIndex), new CastTarget(order.Point, GetUnit(order.TargetUnitId), order.Angle));
                default:
                    return false;
            }
        }

        static bool TryBufferOrder(Unit unit, Order order)
        {
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].TryBufferOrder(unit, order)) return true;
            return false;
        }

        /// <summary>Height in game units of <paramref name="unit"/> from whichever ability currently owns its vertical motion.</summary>
        public float UnitHeight(Unit unit)
        {
            if (unit == null) return 0f;
            float h = Math.Max(LenJuggleModifier.Of(unit)?.CurrentHeight ?? 0f, unit.Knockback?.CurrentHeight ?? 0f);
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
                if (owner.Loadout != null && owner.Loadout != Loadouts.Zenitsu && owner.Loadout != Loadouts.Rin)
                    continue;
                for (int j = 0; j < owner.abilities.Count; j++)
                {
                    float candidate = owner.abilities[j].UnitHeight(this, owner, unit);
                    if (candidate > h) h = candidate;
                }
            }
            return h;
        }

        /// <summary>Releases any vertical/forced-motion claim on <paramref name="unit"/> when a newer motion takes over.</summary>
        internal void DisplaceUnit(Unit unit, Ability source = null)
        {
            if (unit != null && !(source is LenCatDash))
                unit.modifiers.RemoveAll(m => m is LenJuggleModifier);
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
                for (int j = 0; j < owner.abilities.Count; j++)
                    owner.abilities[j].OnUnitDisplaced(this, owner, unit, source);
            }
        }

        /// <summary>
        /// The ability an order for slot <paramref name="index"/> casts now (<see cref="Ability.ActiveForm"/>);
        /// while a recast cast through that slot runs, that recast.
        /// </summary>
        public Ability ActiveForm(Unit unit, int index)
        {
            var slot = unit.abilities[index];
            // Created by ChatGPT/Codex: the combo exposes only its edge-to-edge Q during flight.
            if (ZenitsuCombo.Of(unit) is ZenitsuCombo combo && combo.InFlight && combo.DashAbility.CastFrom == slot) return combo.DashAbility;
            // Created by ChatGPT/Codex: F's route actions retain the running charge and its cast event.
            if (unit.Casting is ZenitsuF route)
            {
                if (route.RouteQ.CastFrom == slot) return route.RouteQ;
                if (route.RouteW.CastFrom == slot) return route.RouteW;
            }
            // Created by ChatGPT/Codex: book swaps take precedence over the parked E recast.
            if (IkkiR.Of(unit) is IkkiR book && book.Open)
                foreach (var dash in book.Dashes) if (dash.CastFrom == slot) return dash;
            return unit.Casting != null && unit.Casting.CastFrom == slot ? unit.Casting : slot.ActiveForm(this, unit);
        }

        public bool IssueMove(Unit unit, Vector2 point)
        {
            if (Paused) return false;
            if (unit.Kind == UnitKind.Master && (unit.MasterState != MasterState.Active || unit.MasterCastFacingLocked))
                return false;
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsCombo && !unit.IsStunned)
                CancelCast(unit, startCooldown: false);
            else
                // Created by ChatGPT/Codex: Dota F cancels on ordinary movement orders and refunds gathered charge.
                ZenitsuF.Of(unit)?.CancelCharge(this, unit);
            // Created by ChatGPT/Codex: book W releases movement on the next order.
            CancelBookW(unit);
            // shortcut: orders during a cast or dash are dropped; add the source's two-slot order buffer when a hero needs it.
            if (!CanAct(unit)) return false;
            if (Rounds.InBuyPhase && (unit.Team == 0 || unit.Team == 1))
            {
                var spawn = Rounds.SpawnOf(unit.Team);
                float maxRadius = RoundState.BaseShopRadius - 40f;
                var offset = point - spawn;
                float len = offset.Length();
                if (len > maxRadius && len > 1e-4f)
                    point = spawn + offset / len * maxRadius;
                if (Nav != null && Nav.IsLoaded)
                    point = Nav.NearestFree(point, MapNavGrid.ZoneArena);
            }
            if (Nav != null && Nav.IsLoaded)
            {
                if (unit.MoveTarget is Vector2 curTarget)
                {
                    byte zone = Nav.ZoneId(unit.Position.X, unit.Position.Y);
                    if (zone == MapNavGrid.ZoneOutside)
                    {
                        var free = Nav.NearestFree(unit.Position, MapNavGrid.ZoneOutside);
                        zone = Nav.ZoneId(free.X, free.Y);
                    }
                    var clampedStart = Nav.NearestFree(unit.Position, zone);
                    ushort startComp = Nav.ComponentId(clampedStart.X, clampedStart.Y);
                    var clampedGoal = Nav.ResolveMoveGoal(clampedStart, point, startComp, zone, out _);
                    var currentFinalGoal = unit.moveWaypoints.Count > 0
                        ? unit.moveWaypoints[unit.moveWaypoints.Count - 1]
                        : curTarget;
                    if (Vector2.DistanceSquared(currentFinalGoal, clampedGoal) <= 16f * 16f
                        && Nav.LineFree(unit.Position, curTarget))
                    {
                        if (unit.moveWaypoints.Count == 0)
                        {
                            if (Nav.LineFree(unit.Position, clampedGoal))
                            {
                                unit.MoveTarget = clampedGoal;
                                Face(unit, clampedGoal - unit.Position, instant: false);
                                return true;
                            }
                        }
                        else
                        {
                            var prev = unit.moveWaypoints.Count >= 2 ? unit.moveWaypoints[unit.moveWaypoints.Count - 2] : curTarget;
                            if (Nav.LineFree(prev, clampedGoal))
                            {
                                unit.moveWaypoints[unit.moveWaypoints.Count - 1] = clampedGoal;
                                Face(unit, curTarget - unit.Position, instant: false);
                                return true;
                            }
                        }
                    }
                }
                unit.moveWaypoints.Clear();
                if (pathfinder.FindPath(Nav, unit.Position, point, unit.moveWaypoints, out var firstTarget))
                {
                    unit.MoveTarget = firstTarget;
                    Face(unit, firstTarget - unit.Position, instant: false);
                }
                else
                {
                    unit.MoveTarget = null;
                    Face(unit, point - unit.Position, instant: false);
                }
                return true;
            }
            unit.MoveTarget = point;
            Face(unit, point - unit.Position, instant: false);
            return true;
        }

        public bool IssueCast(Unit unit, Ability ability, CastTarget target)
        {
            if (Paused || Rounds.InBuyPhase) return false;
            if (!unit.HasAbility(ability) || ability.IsPassive || !ability.CanTarget(this, unit, target) || unit.IsSilenced) return false;
            // Created by ChatGPT/Codex: combo Q runs outside an ordinary cast without releasing the flight lock.
            if (ability is ZenitsuComboDash comboDash) return comboDash.Owner.TryDash(this, unit, target);
            if (ZenitsuCombo.Of(unit)?.Active == true
                || (target.Unit != null && target.Unit.Team != unit.Team
                    && (target.Unit.IsComboProtected || target.Unit.IsProtected || !IsVisibleToTeam(target.Unit, unit.Team))))
                return false;
            // Created by ChatGPT/Codex: route actions execute without replacing F's ongoing cast.
            if (ability is ZenitsuRouteOrder route) return route.Owner.RouteOrder(this, unit, route.IsRelease, target.Point);
            if (ability is MasterAbilityBase bypass && bypass.BypassesMasterBusy)
            {
                if (!unit.IsAlive || unit.IsStunned || !ability.IsReady || !ability.CanCast(this, unit))
                    return false;
                if (!Wtf) unit.MasterMana = Math.Max(0, unit.MasterMana - bypass.ManaCost(unit));
                if (!bypass.IsCommonSeal) unit.modifiers.RemoveAll(m => m is InvisibleModifier);
                int idx = unit.abilities.IndexOf(ability);
                RecordCastStart(unit, idx);
                RecordCastExecute(unit, idx);
                ability.Execute(this, unit, target);
                return true;
            }
            // Created by ChatGPT/Codex: the second Q or W releases the cast at its original aim.
            if (ability is ZenitsuChargedDash && unit.Casting == ability && unit.IsAlive && !unit.IsStunned)
            {
                CompleteCast(unit);
                return true;
            }
            // Created by ChatGPT/Codex: R preserves movement and the active animation.
            if (ability is IkkiR book) return book.Toggle(unit);
            CancelBookW(unit);
            if (ability is IkkiBookDash dash && dash.Recast(this, unit)) return true;
            if (HasLenOrderCancel(unit) && unit.Casting != null && unit.Casting != ability && !unit.Casting.IsCombo && !unit.IsStunned
                && ability.IsReady && ability.CanCast(this, unit))
                CancelCast(unit, startCooldown: false);
            else
                ZenitsuF.Of(unit)?.CancelCharge(this, unit);
            if (!CanAct(unit) || !ability.IsReady || !ability.CanCast(this, unit)) return false;

            if (ability is MasterAbilityBase masterAbility && !Wtf)
                unit.MasterMana = Math.Max(0, unit.MasterMana - masterAbility.ManaCost(unit));

            // Lua modifier_custom_invisible: starting any cast breaks invisibility.
            unit.modifiers.RemoveAll(m => m is InvisibleModifier);
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.MoveTarget = null;
            // WC3 staging: the facing freezes at cast start (SetUnitFacing to itself). Dota's Stop() keeps an
            // unfinished move turn going, an engine side effect the addon itself works around for book W.
            unit.FacingGoal = unit.Facing;
            RecordCastStart(unit, unit.abilities.IndexOf(ability));
            unit.CastTarget = target;
            float castTime = ability.CastTimeFor(unit);
            // Created by ChatGPT/Codex: register before reactions so a counter can interrupt the new cast.
            unit.Casting = ability;
            unit.CastRemaining = castTime;
            // Created by ChatGPT/Codex: W with full reserve only sends its release event.
            if (!(ability is ZenitsuW && ZenitsuD.Of(unit)?.StoredCharge >= castTime)) NotifyCastStarted(unit);
            // Created by ChatGPT/Codex: ordinary instant casts still execute after start listeners, as CustomCastAbility does.
            if (!unit.IsAlive || (castTime > 0f && unit.IsStunned) || unit.Casting != ability)
            {
                if (unit.Casting == ability)
                {
                    unit.Casting = null;
                    if (!(ability is MasterAbilityBase))
                        ability.CooldownRemaining = Wtf ? 0f : ability.Cooldown;
                    else if (ability is MasterAbilityBase mb)
                        mb.StartMasterCooldown(this, unit);
                    ability.OnCastInterrupted(this, unit);
                }
                return true;
            }
            ability.OnCastStart(this, unit);
            if (unit.Casting == ability && unit.CastRemaining <= 0f)
            {
                unit.Casting = null;
                Complete(unit, ability, target);
                return true;
            }
            return true;
        }

        /// <summary>
        /// Lua DOTA_UNIT_ORDER_ATTACK_MOVE: a unit under Ikki's Combat Boost blinks toward the point
        /// (AbilityOrderBuffer late consumer); otherwise engages the nearest visible enemy near the click or moves there.
        /// </summary>
        public bool IssueAttackMove(Unit unit, Vector2 point)
        {
            if (Paused) return false;
            // Created by ChatGPT/Codex: cancellation happens before Combat Boost can consume the order.
            CancelBookW(unit);
            if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsCombo && !unit.IsStunned)
                CancelCast(unit, startCooldown: false);
            if (!Rounds.InBuyPhase && CanAct(unit) && CombatBoostModifier.Of(unit) is CombatBoostModifier boost && boost.TryBlink(this, point)) return true;
            if (!Rounds.InBuyPhase && unit.Kind == UnitKind.Hero && CanAct(unit)
                && FindAttackMoveTarget(unit, point) is Unit target)
                return IssueAttackTarget(unit, target);
            return IssueMove(unit, point);
        }


        /// <summary>
        /// Lua ScaledModifier:ApplyKnockback without lift: pushes <paramref name="target"/> along
        /// <paramref name="direction"/> by <paramref name="distance"/> over <paramref name="duration"/>
        /// seconds of <paramref name="caster"/>'s clock. Replaces a running knockback; a dash goes on
        /// (Lua modifier_scaled_knockback leaves DashManager alone).
        /// </summary>

        public void CompleteCast(Unit unit)
        {
            var ability = unit.Casting;
            if (ability == null) return;
            unit.Casting = null;
            Complete(unit, ability, unit.CastTarget);
        }

        /// <summary>Double-precision direction between two finite points so extreme coordinates never overflow to NaN.</summary>
    }
}
