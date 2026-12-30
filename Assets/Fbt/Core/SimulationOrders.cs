using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public void CancelCast(Unit unit, bool startCooldown) =>
            CancelCastCore(unit, startCooldown, beforeCastStart: false);

        void CancelCastCore(Unit unit, bool startCooldown, bool beforeCastStart)
        {
            var cast = unit?.Casting;
            if (cast == null) return;
            unit.Casting = null;
            cast.LastCastTick = -1;
            cast.LastCastTargetId = -1;
            EmitEvent(unit.Id, SimEventKind.CastCancel, unit.abilities.IndexOf(cast));
            cast.ApplyInterruptCooldown(this, unit, startCooldown, beforeCastStart);
            cast.OnCastInterrupted(this, unit);
        }

        void CancelDashOnOrder(Unit unit)
        {
            if (unit?.Dash is DashState d && d.AbilityIndex >= 0 && unit.abilities[d.AbilityIndex].CancelsDashOnOrder(unit))
                EndDash(unit, DashEnd.Interrupted);
        }

        internal static bool CanCancelDashOnCast(Unit unit) =>
            unit?.Dash is DashState d && d.AbilityIndex >= 0 && d.AbilityIndex < unit.abilities.Count
                && unit.abilities[d.AbilityIndex].CancelsDashOnCast(unit);

        internal static bool CanActForCast(Unit unit) =>
            CanAct(unit) || (unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.LockRemaining <= 0f
                && !unit.HasActionBlocker && CanCancelDashOnCast(unit));

        // Alive and busy with nothing; a stun is asked about separately.
        static bool IsFree(Unit unit) =>
            unit.IsAlive && unit.Casting == null && unit.Dash == null && unit.LockRemaining <= 0f && !unit.HasActionBlocker;

        /// <summary>True when <paramref name="ability"/> may start although <paramref name="unit"/> is stunned or silenced (<see cref="ICastsThroughControl"/>).</summary>
        public static bool CanCastThroughControl(Unit unit, Ability ability) =>
            ability is ICastsThroughControl through && through.CastsThroughControl(unit)
            && !unit.HasModifierActionBlocker && !HasUndispellableStun(unit);

        bool IsMasterWithDeadHero(Unit unit) =>
            unit.Kind == UnitKind.Master && (GetMasterTargetHero(unit) is not Unit h || !h.IsAlive);

        public bool ToggleAbilityMode(Unit unit, int abilityIndex)
        {
            if (!IsAuthority || unit == null) return false;
            if (unit.PossessedByHeroId >= 0) return false;
            if (unit.Kind == UnitKind.Hero && GetPossessedUnit(unit) is Unit possessedForToggle)
                unit = possessedForToggle;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting) return false;
                if (unit.Kind == UnitKind.Master)
                {
                    var owner = GetHero(unit);
                    if (owner == null || Rounds.Duel.GetTriadRole(owner) != TriadRole.Hands) return false;
                    unit = GetTriadControlledMaster(owner);
                }
                else if (unit.Kind == UnitKind.Hero)
                {
                    if (Rounds.Duel.GetTriadRole(unit) != TriadRole.Head) return false;
                    unit = GetTriadControlledHero(unit);
                }
                else return false;
                if (unit == null) return false;
            }
            if (abilityIndex < 0 || abilityIndex >= unit.abilities.Count) return false;
            if (unit.Kind == UnitKind.Master && IsMasterBlockedInMansionEvent(unit)) return false;
            var active = ActiveForm(unit, abilityIndex);
            if (active is IRightClickToggleAbility toggle && toggle.CanRightClickToggle(unit))
                return toggle.ToggleRightClickMode(this, unit);
            var baseAb = unit.abilities[abilityIndex];
            if (baseAb != active && baseAb is IRightClickToggleAbility baseToggle && baseToggle.CanRightClickToggle(unit))
                return baseToggle.ToggleRightClickMode(this, unit);
            return false;
        }

        public bool SelectBountyTarget(Unit unit, int targetUnitId)
        {
            if (!IsAuthority || unit == null || unit.Kind != UnitKind.Hero || unit.PossessedByHeroId >= 0) return false;
            if (GetPossessedUnit(unit) is Unit possessedForBounty) unit = possessedForBounty;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(unit) != TriadRole.Head) return false;
                unit = GetTriadControlledHero(unit);
                if (unit == null) return false;
            }
            var target = GetUnit(targetUnitId);
            if (target == null || target.Kind != UnitKind.Hero) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IBountyHunterAbility bounty && bounty.TryPickBountyTarget(this, unit, target))
                    return true;
            return false;
        }

        public bool SelectRoundRule(Unit unit, int ruleId, int activationSeconds)
        {
            if (!IsAuthority || unit == null || unit.Kind != UnitKind.Hero || unit.PossessedByHeroId >= 0 || IsInVoidTrial(unit)) return false;
            if (GetPossessedUnit(unit) is Unit possessedForRule) unit = possessedForRule;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(unit) != TriadRole.Head) return false;
                unit = GetTriadControlledHero(unit);
                if (unit == null) return false;
            }
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IRoundRuleAbility picker && picker.TrySelectRoundRule(this, unit, ruleId, activationSeconds))
                    return true;
            return false;
        }

        public bool PrepareCommandBook(Unit unit, int condSlot, int effSlot, int powSlot, int slotIndex = -1)
        {
            if (!IsAuthority || unit == null || unit.Kind != UnitKind.Hero || unit.PossessedByHeroId >= 0 || IsInVoidTrial(unit)) return false;
            if (GetPossessedUnit(unit) is Unit possessedForBook) unit = possessedForBook;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(unit) != TriadRole.Head) return false;
                unit = GetTriadControlledHero(unit);
                if (unit == null) return false;
            }
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is ICommandBookAbility book && book.TryPrepareBookCommand(this, unit, slotIndex, condSlot, effSlot, powSlot))
                    return true;
            return false;
        }

        public bool SelectCommandBookSlot(Unit unit, int slotIndex)
        {
            if (!IsAuthority || unit == null || unit.Kind != UnitKind.Hero || unit.PossessedByHeroId >= 0 || IsInVoidTrial(unit)) return false;
            if (GetPossessedUnit(unit) is Unit possessedForBookSlot) unit = possessedForBookSlot;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || Rounds.Duel.GetTriadRole(unit) != TriadRole.Head) return false;
                unit = GetTriadControlledHero(unit);
                if (unit == null) return false;
            }
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is ICommandBookAbility book && book.TrySelectBookSlot(this, unit, slotIndex))
                    return true;
            return false;
        }

        public bool SelectMasterRoute(Unit unit, int routeId)
        {
            if (!IsAuthority || unit == null) return false;
            var hero = unit.Kind == UnitKind.Hero ? unit : GetHero(unit);
            if (hero != null && (hero.PossessedByHeroId >= 0 || GetPossessedUnit(hero) != null)) return false;
            if (IsInVoidTrial(hero) || IsMasterBlockedInMansionEvent(hero)) return false;
            Unit master;
            if (Rounds.Duel.IsTriadArena)
            {
                if (!Rounds.Duel.IsTriadFighting || hero == null || Rounds.Duel.GetTriadRole(hero) != TriadRole.Hands) return false;
                master = GetTriadControlledMaster(hero);
            }
            else
            {
                master = unit.Kind == UnitKind.Master ? unit : GetMaster(unit);
            }
            if (master == null || master.Kind != UnitKind.Master) return false;
            for (int i = 0; i < master.abilities.Count; i++)
                if (master.abilities[i] is IMasterRouteAbility route && route.TrySelectRoute(this, master, routeId))
                    return true;
            return false;
        }

        /// <summary>True when hero Combo (G) is blocked by an active round event (Duel or Round 10 Tohno Mansion) or unit corruption modifier.</summary>
        public bool IsAbilityBlockedInDuel(Unit unit, Ability ability) =>
            ability != null && ability.IsComboFor(unit) && unit != null
            && (unit.BlocksComboAbilities
                || ((Rounds.Duel.IsActive || DuelIntrusionModifier.Of(unit) != null || Rounds.TohnoMansionEvent.Active)
                    && !AllowsAbilityInVoidTrial(unit, ability)));

        public bool IsInVoidTrial(Unit unit)
        {
            if (unit == null) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IVoidTrialAbility vt && vt.IsVoidTrialActive(unit))
                    return true;
            return false;
        }

        static bool HasMirroredMove(Unit unit)
        {
            if (unit == null) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is ILocalIllusionAbility ill
                    && ill.TryGetLocalIllusionState(unit, out var st)
                    && st.Active && st.MirrorMoveActive)
                    return true;
            return false;
        }

        static Vector2 MirrorPointIfActive(Unit unit, Vector2 point) =>
            HasMirroredMove(unit) ? unit.Position * 2f - point : point;

        public bool AllowsAbilityInVoidTrial(Unit unit, Ability ability)
        {
            if (unit == null || ability == null) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IVoidTrialAbility vt && vt.IsVoidTrialActive(unit))
                    return vt.AllowsAbilityDuringVoidTrial(unit, ability);
            return false;
        }

        public bool Apply(Unit unit, Order order)
        {
            if (IsSimulationPaused || IsMansionFinaleActive || IsAngraIntroActive || unit == null || !IsFinite(order.Point) || !float.IsFinite(order.Angle)) return false;
            // Possessed victim's own real player inputs do nothing while their mind is trapped in a delusion illusion.
            if (unit.PossessedByHeroId >= 0) return false;
            // Possessor's orders transparently pilot the possessed victim hero (Master & companion switches blocked).
            if (unit.Kind == UnitKind.Hero && GetPossessedUnit(unit) is Unit possessed)
            {
                if (order.ForMaster || order.ForCompanion) return false;
                possessed.ViewLag = unit.ViewLag;
                possessed.PressLag = unit.PressLag;
                return ApplyInternal(possessed, order);
            }
            if (Rounds.Duel.IsTriadArena && unit.Kind == UnitKind.Hero && (unit.Team == 0 || unit.Team == 1))
                return ApplyTriadOrder(unit, order);
            return ApplyInternal(unit, order);
        }

        int ValidateTriadHoverTarget(int team, int targetUnitId)
        {
            if (targetUnitId < 0) return -1;
            var target = GetUnit(targetUnitId);
            if (target == null || !target.IsAlive) return -1;
            if (target.Team != team && !IsVisibleToTeam(target, team)) return -1;
            return targetUnitId;
        }

        bool IsValidTriadCastTarget(Unit duelist, Ability ability, Unit candidate)
        {
            if (duelist == null || ability == null || candidate == null || !candidate.IsAlive) return false;
            if (candidate != duelist && IsCamouflagedFrom(candidate, duelist)) return false;
            if (duelist.IsSkillOpponent(candidate)
                && (candidate.IsComboProtected || candidate.IsProtected || IsHarmPrevented(duelist, candidate) || !IsVisibleTo(candidate, duelist)))
                return false;
            return ability.CanTarget(this, duelist, CastTarget.On(candidate));
        }

        /// <summary>
        /// Resolves the authoritative unit target for a Head cast in Round 16 Triad Duel using Hands' hovered unit
        /// or a generous snap search (<see cref="DuelState.TriadCursorTargetSnapRadius"/>) around Hands' cursor.
        /// </summary>
        public int ResolveTriadCastTargetId(Unit duelist, Ability ability, Vector2 handsPos, int handsHoverId)
        {
            if (duelist == null || ability == null) return -1;
            if (handsHoverId >= 0 && GetUnit(handsHoverId) is Unit hovered && IsValidTriadCastTarget(duelist, ability, hovered))
                return hovered.Id;
            if (!(ability.RequiresUnitTargetFor(duelist) || ability.AllowsOptionalUnitTarget(duelist) || ability is IUnitVectorTargetAbility))
                return -1;
            float maxR2 = DuelState.TriadCursorTargetSnapRadius * DuelState.TriadCursorTargetSnapRadius;
            int bestId = -1;
            float bestD2 = float.PositiveInfinity;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidTriadCastTarget(duelist, ability, u)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, handsPos);
                if (d2 > maxR2) continue;
                if (bestId < 0 || d2 < bestD2 - 1e-3f || (MathF.Abs(d2 - bestD2) <= 1e-3f && u.Kind == UnitKind.Hero))
                {
                    bestId = u.Id;
                    bestD2 = d2;
                }
            }
            return bestId;
        }

        Vector2 ResolveTriadCursorPoint(Unit duelist) =>
            Rounds.Duel.HasTriadCursorOf(duelist.Team)
                ? Rounds.Duel.TriadCursorOf(duelist.Team)
                : duelist.Position + (duelist.Facing.LengthSquared() > 1e-4f ? Vector2.Normalize(duelist.Facing) : Vector2.UnitX) * 300f;

        Order RewriteTriadHeadCastOrder(Unit duelist, Order order)
        {
            if (order.AbilityIndex < 0 || order.AbilityIndex >= duelist.abilities.Count) return order;
            var handsPos = ResolveTriadCursorPoint(duelist);
            int handsHoverId = Rounds.Duel.TriadHoverTargetOf(duelist.Team);
            var activeForm = ActiveForm(duelist, order.AbilityIndex);
            var previewTarget = new CastTarget(handsPos, GetUnit(handsHoverId), order.Angle, order.IsVector);
            var activeAbility = activeForm.ResolveCastAbility(this, duelist, previewTarget);

            int targetId;
            if (activeAbility is ICommandBookAbility topBarBook && topBarBook.CanCastGloballyViaTopBar(this, duelist)
                && order.TargetUnitId >= 0 && GetUnit(order.TargetUnitId) is Unit topTarget && topTarget.Kind == UnitKind.Hero && duelist.IsSkillOpponent(topTarget))
            {
                targetId = topTarget.Id;
            }
            else
            {
                targetId = ResolveTriadCastTargetId(duelist, activeAbility, handsPos, handsHoverId);
            }

            float angle = order.Angle;
            bool isVector = order.IsVector;
            if (activeAbility is IVectorBounceAbility || activeAbility is IUnitVectorTargetAbility)
            {
                var dir = handsPos - duelist.Position;
                if (dir.LengthSquared() <= 1e-4f) dir = duelist.Facing;
                angle = dir.LengthSquared() > 1e-4f ? MathF.Atan2(dir.Y, dir.X) : 0f;
                isVector = true;
            }
            return new Order(OrderKind.Cast, handsPos, order.AbilityIndex, targetId, angle, forMaster: false, noCancel: order.NoCancel, isVector: isVector);
        }

        /// <summary>
        /// Resolves the authoritative enemy target for a Head unit-targeted item in Round 16 Triad Duel
        /// using Hands' hovered unit or a snap search (<see cref="DuelState.TriadCursorTargetSnapRadius"/>) around Hands' scope.
        /// </summary>
        public int ResolveTriadItemEnemyTargetId(Unit duelist, Vector2 handsPos, int handsHoverId)
        {
            if (duelist == null) return -1;
            if (handsHoverId >= 0 && GetUnit(handsHoverId) is Unit hovered && hovered.IsAlive
                && CanHitEnemy(duelist, hovered, isDirect: true) && IsVisibleTo(hovered, duelist))
                return hovered.Id;
            float maxR2 = DuelState.TriadCursorTargetSnapRadius * DuelState.TriadCursorTargetSnapRadius;
            int bestId = -1;
            float bestD2 = float.PositiveInfinity;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || !CanHitEnemy(duelist, u, isDirect: true) || !IsVisibleTo(u, duelist)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, handsPos);
                if (d2 > maxR2) continue;
                if (bestId < 0 || d2 < bestD2 - 1e-3f || (MathF.Abs(d2 - bestD2) <= 1e-3f && u.Kind == UnitKind.Hero))
                {
                    bestId = u.Id;
                    bestD2 = d2;
                }
            }
            return bestId;
        }

        Order RewriteTriadHeadItemOrder(Unit duelist, Order order)
        {
            int slot = order.AbilityIndex;
            if (duelist == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return order;
            var item = duelist.inventory[slot];
            if (item.IsEmpty) return order;
            var handsPos = ResolveTriadCursorPoint(duelist);
            int handsHoverId = Rounds.Duel.TriadHoverTargetOf(duelist.Team);
            var targetKind = ItemCatalog.TargetKindOf(item.Id);
            switch (targetKind)
            {
                case ItemTargetKind.UnitEnemy:
                    return new Order(OrderKind.UseItem, handsPos, slot, ResolveTriadItemEnemyTargetId(duelist, handsPos, handsHoverId), order.Angle, false, order.NoCancel);
                case ItemTargetKind.Point:
                case ItemTargetKind.Building:
                {
                    var pt = order.TargetUnitId == duelist.Id ? duelist.Position : handsPos;
                    return new Order(OrderKind.UseItem, pt, slot, -1, order.Angle, false, order.NoCancel);
                }
                case ItemTargetKind.EnemyHeroPicker:
                case ItemTargetKind.PepsimanTarget:
                    return order;
                default:
                    return new Order(OrderKind.UseItem, handsPos, slot, order.TargetUnitId, order.Angle, false, order.NoCancel);
            }
        }

        bool ApplyTriadOrder(Unit actor, Order order)
        {
            var role = Rounds.Duel.GetTriadRole(actor);
            var duelist = GetTriadControlledHero(actor);
            if (role == TriadRole.None || duelist == null) return false;
            var duelistMaster = GetMaster(duelist);

            if (Rounds.Duel.IsIntro)
            {
                if (role == TriadRole.Hands && order.Kind == OrderKind.Aim)
                {
                    Rounds.Duel.SetTriadCursor(actor.Team, order.Point, ValidateTriadHoverTarget(actor.Team, order.TargetUnitId));
                    return true;
                }
                if (role == TriadRole.Head && !order.ForMaster && order.Kind == OrderKind.Aim)
                {
                    return Rounds.Duel.SetTriadCamera(actor.Team, order.Point, order.TriadCameraZoomPercent, order.TriadCameraLocked);
                }
                return false;
            }

            if (!Rounds.Duel.IsTriadFighting) return false;

            switch (role)
            {
                case TriadRole.Hands:
                {
                    if (order.Kind == OrderKind.Aim)
                    {
                        Rounds.Duel.SetTriadCursor(actor.Team, order.Point, ValidateTriadHoverTarget(actor.Team, order.TargetUnitId));
                        if (order.ForMaster && duelistMaster != null)
                            IssueCastAim(duelistMaster, MirrorPointIfActive(duelistMaster, order.Point));
                        IssueCastAim(duelist, MirrorPointIfActive(duelist, order.Point));
                        return true;
                    }
                    if (order.ForMaster)
                    {
                        if (duelistMaster == null) return false;
                        if (order.Kind == OrderKind.Cast || order.Kind == OrderKind.ReleaseCast
                            || order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove
                            || order.Kind == OrderKind.Interact || order.Kind == OrderKind.RemoveZone)
                        {
                            Rounds.Duel.SetTriadCursor(actor.Team, order.Point, ValidateTriadHoverTarget(actor.Team, order.TargetUnitId));
                        }
                        return ApplyInternal(duelistMaster, order.WithMaster(false));
                    }
                    if (order.Kind == OrderKind.DrawStroke)
                    {
                        Rounds.Duel.SetTriadCursor(actor.Team, order.Point, -1);
                        return ApplyInternal(duelist, order);
                    }
                    return false;
                }
                case TriadRole.Head:
                {
                    if (order.ForMaster) return false;
                    switch (order.Kind)
                    {
                        case OrderKind.Cast:
                            return ApplyInternal(duelist, RewriteTriadHeadCastOrder(duelist, order));
                        case OrderKind.ReleaseCast:
                        {
                            var handsPos = ResolveTriadCursorPoint(duelist);
                            var rel = new Order(OrderKind.ReleaseCast, handsPos, order.AbilityIndex, -1, order.Angle, false, order.NoCancel);
                            return ApplyInternal(duelist, rel);
                        }
                        case OrderKind.UseItem:
                            return ApplyInternal(duelist, RewriteTriadHeadItemOrder(duelist, order));
                        case OrderKind.RemoveZone:
                            return ApplyInternal(duelist, Order.RemoveZone(ResolveTriadCursorPoint(duelist)));
                        case OrderKind.WeaponSwitch:
                        case OrderKind.QteInput:
                            return ApplyInternal(duelist, order);
                        case OrderKind.Stop:
                            return IssueTriadHeadStop(duelist);
                        case OrderKind.Aim:
                            return Rounds.Duel.SetTriadCamera(actor.Team, order.Point, order.TriadCameraZoomPercent, order.TriadCameraLocked);
                        default:
                            return false;
                    }
                }
                case TriadRole.Legs:
                {
                    if (order.ForMaster) return false;
                    switch (order.Kind)
                    {
                        case OrderKind.Move:
                            // Triad Legs moves exclusively via WASD/arrow directional input, never click-to-move.
                            if (!order.IsDirectionalMove) return false;
                            return ApplyInternal(duelist, order.WithNoCancel(true));
                        case OrderKind.AttackMove:
                        case OrderKind.Interact:
                            // Prevent Legs' continuous walk/attack inputs from cancelling Head's active cast windup or channel.
                            return ApplyInternal(duelist, order.WithNoCancel(true));
                        case OrderKind.Stop:
                            return IssueTriadLegsStop(duelist);
                        default:
                            return false;
                    }
                }
                default:
                    return false;
            }
        }

        bool IssueTriadHeadStop(Unit unit)
        {
            if (Paused || unit == null || !unit.IsAlive) return false;
            bool hadBuffered = false;
            for (int i = unit.bufferedOrders.Count - 1; i >= 0; i--)
            {
                var k = unit.bufferedOrders[i].Kind;
                if (k == OrderKind.Cast || k == OrderKind.ReleaseCast || k == OrderKind.RemoveZone || k == OrderKind.WeaponSwitch || k == OrderKind.QteInput)
                {
                    unit.RemoveBufferedOrderAt(i);
                    hadBuffered = true;
                }
            }
            var stop = Order.Stop();
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].BlocksOrder(unit, stop)) return hadBuffered;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                using (BeginAbilityDamageScope(unit, i))
                    if (unit.abilities[i].TryInterceptOrder(this, unit, stop)) return true;
            }
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                if (i < unit.modifiers.Count && unit.modifiers[i].TryInterceptParentOrder(this, unit, stop)) return true;
            unit.ClearPendingCast();
            CancelAbilityShadow(unit);
            CancelDashOnOrder(unit);
            if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit) && !unit.IsStunned)
                CancelCast(unit, startCooldown: false);
            else if (unit.Casting != null && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                CancelCast(unit, startCooldown: true);
            return true;
        }

        bool IssueTriadLegsStop(Unit unit)
        {
            if (Paused || unit == null || !unit.IsAlive) return false;
            for (int i = unit.bufferedOrders.Count - 1; i >= 0; i--)
            {
                var k = unit.bufferedOrders[i].Kind;
                if (k == OrderKind.Move || k == OrderKind.AttackMove || k == OrderKind.Interact)
                    unit.RemoveBufferedOrderAt(i);
            }
            unit.MoveTarget = null;
            unit.moveWaypoints.Clear();
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.ClearPendingCast();
            if (unit.Casting == null && unit.Dash == null && !unit.MasterCastFacingLocked)
                unit.FacingGoal = unit.Facing;
            return true;
        }

        bool ApplyInternal(Unit unit, Order order)
        {
            if (IsSimulationPaused || IsMansionFinaleActive || IsAngraIntroActive || unit == null || !IsFinite(order.Point) || !float.IsFinite(order.Angle)) return false;
            bool inVoidTrial = IsInVoidTrial(unit);
            if (!inVoidTrial && Rounds.Duel.IsVoidEscapeHold) return false;
            bool mansionBuyPause = Rounds.TohnoMansionEvent.Active && Rounds.InBuyPhase;
            if (order.Kind == OrderKind.UseItem)
            {
                if (inVoidTrial || Rounds.Duel.IsPreFight || mansionBuyPause) return false;
                var itemHero = unit.Kind == UnitKind.Hero ? unit : GetHero(unit);
                if (itemHero != null)
                {
                    for (int i = 0; i < itemHero.modifiers.Count; i++)
                        if (itemHero.modifiers[i].BlocksParentOrder(itemHero, order)) return false;
                    for (int i = 0; i < itemHero.abilities.Count; i++)
                    {
                        using (BeginAbilityDamageScope(itemHero, i))
                            if (itemHero.abilities[i].TryInterceptOrder(this, itemHero, order)) return true;
                    }
                }
                if (IsBenchedInDuel(itemHero))
                {
                    if (order.AbilityIndex < 0 || order.AbilityIndex >= ItemCatalog.MainSlotCount
                        || !ItemCatalog.IsDuelExclusiveItem(itemHero.inventory[order.AbilityIndex].Id))
                        return false;
                }
                return UseItem(itemHero, order.AbilityIndex, MirrorPointIfActive(itemHero, order.Point), order.TargetUnitId);
            }
            if (order.ForCompanion && unit.Kind == UnitKind.Hero)
            {
                if (inVoidTrial || Rounds.Duel.IsPreFight || mansionBuyPause) return false;
                var companion = GetControlledCompanion(unit);
                if (companion == null || !companion.IsAlive) return false;
                companion.ViewLag = unit.ViewLag;
                unit = companion;
                order = order.WithCompanion(false);
            }
            if (order.ForMaster && unit.Kind == UnitKind.Hero)
            {
                if (inVoidTrial || Rounds.Duel.IsPreFight || mansionBuyPause || IsMasterBlockedInMansionEvent(unit)) return false;
                var master = GetMaster(unit);
                if (master == null) return false;
                master.ViewLag = unit.ViewLag;
                unit = master;
                order = order.WithMaster(false);
            }
            if ((Rounds.Duel.IsPreFight || mansionBuyPause || IsMasterBlockedInMansionEvent(unit)) && unit.Kind == UnitKind.Master) return false;
            if (!inVoidTrial && Rounds.Duel.IsIntro && order.Kind != OrderKind.Stop) return false;
            if (order.Kind == OrderKind.Aim)
                return IssueCastAim(unit, MirrorPointIfActive(unit, order.Point));
            if (order.Kind == OrderKind.WeaponSwitch)
            {
                if (inVoidTrial || IsMasterWithDeadHero(unit)) return false;
                for (int i = 0; i < unit.abilities.Count; i++)
                    if (unit.abilities[i] is IFirstPersonModeAbility fp && fp.TrySwitchFirstPersonWeapon(this, unit, order.AbilityIndex))
                        return true;
                return false;
            }
            if (order.Kind == OrderKind.DrawStroke)
            {
                if (inVoidTrial || IsMasterWithDeadHero(unit)) return false;
                for (int i = 0; i < unit.abilities.Count; i++)
                {
                    if (unit.abilities[i] is IInkDrawingAbility drawer)
                    {
                        using (BeginAbilityDamageScope(unit, i))
                            if (drawer.HandleDrawStroke(this, unit, order.Point, order.AbilityIndex))
                                return true;
                    }
                }
                return false;
            }
            if (order.Kind == OrderKind.RemoveZone)
            {
                if (inVoidTrial || Rounds.Duel.IsPreFight || mansionBuyPause || IsMasterWithDeadHero(unit) || IsBenchedInDuel(unit)) return false;
                return TryApplyGroundZoneRemove(unit, order.Point);
            }
            if (order.Kind == OrderKind.QteInput)
            {
                if (inVoidTrial || IsMasterWithDeadHero(unit)) return false;
                if (order.AbilityIndex <= (int)QteKey.None || order.AbilityIndex > (int)QteKey.CameraLookAt) return false;
                var qteKey = (QteKey)order.AbilityIndex;
                for (int i = 0; i < unit.abilities.Count; i++)
                    if (unit.abilities[i] is IQteTrialAbility qte && qte.TryHandleQteInput(this, unit, qteKey))
                        return true;
                for (int i = 0; i < unit.abilities.Count; i++)
                    if (unit.abilities[i] is IStandoffDuelProvider standoff && standoff.TryHandleStandoffInput(this, unit, qteKey))
                        return true;
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                    if (i < unit.modifiers.Count && unit.modifiers[i] is IStandoffDuelProvider standoffMod && standoffMod.TryHandleStandoffInput(this, unit, qteKey))
                        return true;
                for (int i = 0; i < unit.abilities.Count; i++)
                    if (unit.abilities[i] is ILocalIllusionAbility ill && ill.TryHandleFieldQteInput(this, unit, qteKey))
                        return true;
                if (Rounds.TohnoMansionEvent.TryHandleFieldQteInput(this, unit, qteKey))
                    return true;
                return false;
            }
            bool isInstantToggleCast = order.Kind == OrderKind.Cast
                && order.AbilityIndex >= 0 && order.AbilityIndex < unit.abilities.Count
                && ActiveForm(unit, order.AbilityIndex).IsInstantToggle;
            if (!isInstantToggleCast && (order.Kind == OrderKind.Stop || order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove || order.Kind == OrderKind.Cast))
            {
                for (int i = 0; i < unit.abilities.Count; i++)
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (unit.abilities[i].OnOwnerOrder(this, unit, order)) return true;
                }
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                    if (i < unit.modifiers.Count && unit.modifiers[i].OnParentOrder(this, unit, order)) return true;
            }
            if (order.Kind == OrderKind.Stop)
            {
                if (inVoidTrial) return false;
                for (int i = 0; i < unit.abilities.Count; i++)
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (unit.abilities[i].TryInterceptOrder(this, unit, order)) return true;
                }
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                    if (i < unit.modifiers.Count && unit.modifiers[i].TryInterceptParentOrder(this, unit, order)) return true;
                return IssueStop(unit);
            }
            if (unit.Kind == UnitKind.Master && order.Kind == OrderKind.AttackMove
                && unit.MasterState == MasterState.Active && unit.MasterIsLenCat)
            {
                if (IsMasterWithDeadHero(unit)) return false;
                if (unit.Dash != null) return true;
                var catDash = LenCatDash.Of(unit);
                return catDash != null && IssueCast(unit, catDash, CastTarget.At(order.Point));
            }
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].BlocksOrder(unit, order)) return false;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i].BlocksParentOrder(unit, order)) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                using (BeginAbilityDamageScope(unit, i))
                    if (unit.abilities[i].TryInterceptOrder(this, unit, order)) return true;
            }
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                if (i < unit.modifiers.Count && unit.modifiers[i].TryInterceptParentOrder(this, unit, order)) return true;
            bool allowCancel = !order.NoCancel;
            switch (order.Kind)
            {
                case OrderKind.Move:
                    if (mansionBuyPause || IsMasterWithDeadHero(unit)) return false;
                    if (!CanMoveOrInteract(unit) && !OrderCancelsCurrentAction(unit, null, allowCancel) && CanBufferOrder(unit))
                    {
                        unit.BufferOrder(order, applyingViewTick);
                        return true;
                    }
                    Vector2 movePoint;
                    if (order.IsStandFacing)
                    {
                        movePoint = unit.Position;
                    }
                    else if (order.IsDirectionalMove)
                    {
                        float lenSq = order.Point.LengthSquared();
                        if (lenSq <= 1e-6f)
                            return Rounds.Duel.IsTriadArena ? IssueTriadLegsStop(unit) : IssueStop(unit);
                        var dir = order.Point / MathF.Sqrt(lenSq);
                        movePoint = MirrorPointIfActive(unit, unit.Position + dir * 240f);
                    }
                    else
                    {
                        movePoint = MirrorPointIfActive(unit, order.Point);
                    }
                    return IssueMove(unit, movePoint, allowCancel,
                        hasFacingAngle: order.HasFirstPersonFacing,
                        facingAngle: order.Angle,
                        jumpRequested: order.RequestsJump,
                        directDirectionalMove: order.IsDirectionalMove);
                case OrderKind.AttackMove:
                    if (inVoidTrial || Rounds.Duel.IsPreFight || mansionBuyPause || IsMasterWithDeadHero(unit) || IsBenchedInDuel(unit)) return false;
                    if (!OrderCancelsCurrentAction(unit, null, allowCancel) && CanBufferOrder(unit))
                    {
                        unit.BufferOrder(order, applyingViewTick);
                        return true;
                    }
                    if (unit.IsHeroCombatant && order.TargetUnitId >= 0)
                    {
                        if (GetUnit(order.TargetUnitId) is Unit attackTarget)
                        {
                            if (IsHarmPrevented(unit, attackTarget)) return false;
                            if (!unit.IsDisarmed && IsValidAttackTarget(unit, attackTarget))
                                return IssueAttackTarget(unit, attackTarget, allowCancel, fromAttackCommand: order.IsExplicitAttackCommand);
                        }
                    }
                    var attackMovePoint = MirrorPointIfActive(unit, order.Point);
                    return IssueAttackMove(unit, attackMovePoint, allowCancel);
                case OrderKind.Cast:
                    if (!inVoidTrial && IsBenchedInDuel(unit)) return false;
                    if (order.AbilityIndex < 0 || order.AbilityIndex >= unit.abilities.Count) return false;
                    if (order.TargetUnitId < -1 || (order.TargetUnitId >= 0 && GetUnit(order.TargetUnitId) == null)) return false;
                    var slotAbility = unit.abilities[order.AbilityIndex];
                    bool mirrorCast = HasMirroredMove(unit);
                    var castPoint = mirrorCast ? unit.Position * 2f - order.Point : order.Point;
                    float castAngle = mirrorCast && order.IsVector ? order.Angle + MathF.PI : order.Angle;
                    var castTarget = new CastTarget(castPoint, GetUnit(order.TargetUnitId), castAngle, order.IsVector);
                    var activeAbility = ActiveForm(unit, order.AbilityIndex).ResolveCastAbility(this, unit, castTarget);
                    if (inVoidTrial)
                    {
                        if (!AllowsAbilityInVoidTrial(unit, activeAbility)) return false;
                    }
                    else
                    {
                        if (Rounds.Duel.IsPreFight) return false;
                        if (IsAbilityBlockedInDuel(unit, activeAbility)) return false;
                        if (Rounds.InBuyPhase && !activeAbility.UsableInBuyPhaseFor(unit)) return false;
                    }
                    if (activeAbility.IsPassiveFor(unit)) return false;
                    return IssueCastInternal(unit, activeAbility,
                        castTarget,
                        bufferOnBusy: !slotAbility.BypassesOrderBuffer && !activeAbility.BypassesOrderBuffer,
                        rawOrder: order,
                        allowCancel: allowCancel);
                case OrderKind.ReleaseCast:
                    if (inVoidTrial || Rounds.InBuyPhase || Rounds.Duel.IsPreFight || IsBenchedInDuel(unit)) return false;
                    if (order.AbilityIndex < 0 || order.AbilityIndex >= unit.abilities.Count) return false;
                    var releaseAbility = ActiveForm(unit, order.AbilityIndex);
                    if (unit.Casting != releaseAbility) return false;
                    using (BeginAbilityDamageScope(unit, releaseAbility))
                        return releaseAbility.TryInterceptCast(this, unit, CastTarget.At(MirrorPointIfActive(unit, order.Point)), out bool releaseHandled)
                            && releaseHandled;
                case OrderKind.Interact:
                    if (inVoidTrial || Rounds.InBuyPhase || Rounds.Duel.IsPreFight || IsMasterWithDeadHero(unit) || IsBenchedInDuel(unit)) return false;
                    if (!CanMoveOrInteract(unit) && !OrderCancelsCurrentAction(unit, null, allowCancel) && CanBufferOrder(unit))
                    {
                        unit.BufferOrder(order, applyingViewTick);
                        return true;
                    }
                    if (allowCancel)
                    {
                        if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit) && !unit.IsStunned)
                        {
                            unit.ClearBufferedOrders();
                            CancelCast(unit, startCooldown: false);
                        }
                        else if (unit.Casting != null && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                        {
                            unit.ClearBufferedOrders();
                            CancelCast(unit, startCooldown: true);
                        }
                        CancelDashOnOrder(unit);
                    }
                    return TryApplyGroundZoneInteract(unit, order.Point, order.AbilityIndex);
                default:
                    return false;
            }
        }

        bool TryApplyGroundZoneInteract(Unit unit, Vector2 point, int abilityIndex = -1)
        {
            if (abilityIndex == Order.InteractAllyAbilityIndex)
                return TryApplyAllyGroundZoneInteract(unit, point);
            if (abilityIndex >= 0)
            {
                if (abilityIndex >= unit.abilities.Count || !(unit.abilities[abilityIndex] is IGroundZoneInteractAbility targeted))
                    return false;
                using (BeginAbilityDamageScope(unit, abilityIndex))
                    return targeted.TryInteractGroundZone(this, unit, point);
            }
            if (abilityIndex != -1)
                return false;

            int bestIdx = -1;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (!(unit.abilities[i] is IGroundZoneInteractAbility zone)) continue;
                float dSq = zone.InteractiveZoneDistanceSq(unit, point);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }
            if (bestIdx >= 0)
            {
                using (BeginAbilityDamageScope(unit, bestIdx))
                    if (((IGroundZoneInteractAbility)unit.abilities[bestIdx]).TryInteractGroundZone(this, unit, point))
                        return true;
            }
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (i == bestIdx) continue;
                if (unit.abilities[i] is IGroundZoneInteractAbility zone)
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (zone.TryInteractGroundZone(this, unit, point))
                            return true;
                }
            }
            return TryApplyAllyGroundZoneInteract(unit, point);
        }

        bool TryApplyGroundZoneRemove(Unit unit, Vector2 point)
        {
            int bestIdx = -1;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (!(unit.abilities[i] is IGroundZoneRemoveAbility zone) || !zone.CanRemoveZone(this, unit))
                    continue;
                float dSq = zone.RemovableZoneDistanceSq(unit, point);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }
            if (bestIdx >= 0)
            {
                using (BeginAbilityDamageScope(unit, bestIdx))
                    if (((IGroundZoneRemoveAbility)unit.abilities[bestIdx]).TryRemoveGroundZone(this, unit, point))
                        return true;
            }
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (i == bestIdx) continue;
                if (unit.abilities[i] is IGroundZoneRemoveAbility zone && zone.CanRemoveZone(this, unit))
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (zone.TryRemoveGroundZone(this, unit, point))
                            return true;
                }
            }
            return false;
        }

        bool TryApplyAllyGroundZoneInteract(Unit unit, Vector2 point, bool requireAttackMoveFallback = false)
        {
            Unit bestAllyOwner = null;
            int bestAllyAbilityIdx = -1;
            IAllyGroundZoneInteractAbility bestAllyZone = null;
            float bestAllyDistSq = float.PositiveInfinity;
            for (int u = 0; u < units.Count; u++)
            {
                var owner = units[u];
                if (owner == null || owner == unit || !owner.IsAlive || !AreAllies(owner, unit)) continue;
                for (int a = 0; a < owner.abilities.Count; a++)
                {
                    if (!(owner.abilities[a] is IAllyGroundZoneInteractAbility allyZone) || !allyZone.CanAllyInteract(this, owner, unit))
                        continue;
                    if (requireAttackMoveFallback && !allyZone.AcceptsAllyAttackMoveFallback(owner))
                        continue;
                    float dSq = allyZone.AllyInteractiveZoneDistanceSq(this, owner, unit, point);
                    if (dSq < bestAllyDistSq)
                    {
                        bestAllyDistSq = dSq;
                        bestAllyOwner = owner;
                        bestAllyAbilityIdx = a;
                        bestAllyZone = allyZone;
                    }
                }
            }
            if (bestAllyZone != null)
            {
                using (BeginAbilityDamageScope(bestAllyOwner, bestAllyAbilityIdx))
                    if (bestAllyZone.TryAllyInteractGroundZone(this, bestAllyOwner, unit, point))
                        return true;
            }
            return false;
        }

        bool IssueCastAim(Unit unit, Vector2 point)
        {
            if (Paused || unit == null || !unit.IsAlive || IsEffectivelyStunned(unit))
                return false;
            if (unit.Casting != null && unit.Casting.CanSteerCast)
            {
                using (BeginAbilityDamageScope(unit, unit.Casting))
                    return unit.Casting.OnCastAim(this, unit, point);
            }
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].CanSteerActive(unit))
                {
                    using (BeginAbilityDamageScope(unit, i))
                        return unit.abilities[i].OnActiveAim(this, unit, point);
                }
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i].CanSteerParentActive(unit))
                    return unit.modifiers[i].OnParentAim(this, unit, point);
            return false;
        }

        public bool IssueStop(Unit unit)
        {
            if (Paused || unit == null || !unit.IsAlive) return false;
            bool hadBuffered = unit.bufferedOrders.Count > 0;
            unit.ClearBufferedOrders();
            if (unit.Kind == UnitKind.Master && unit.MasterState != MasterState.Active) return hadBuffered;
            var stop = Order.Stop();
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].BlocksOrder(unit, stop)) return hadBuffered;
            unit.ClearPendingItem();
            unit.ClearPendingCast();
            unit.MoveTarget = null;
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            CancelAbilityShadow(unit);
            if (!unit.MasterCastFacingLocked) unit.FacingGoal = unit.Facing;
            CancelDashOnOrder(unit);
            if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit) && !unit.IsStunned)
                CancelCast(unit, startCooldown: false);
            else if (unit.Casting != null && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                CancelCast(unit, startCooldown: true);
            return true;
        }

        internal static bool CanBufferOrder(Unit unit, bool throughControl = false)
        {
            if (unit == null || !unit.IsAlive || (unit.IsStunned && !throughControl) || unit.HasModifierActionBlocker) return false;
            if (unit.Kind == UnitKind.Master && (unit.MasterState != MasterState.Active || unit.MasterCastFacingLocked)) return false;
            if (unit.Casting == null && unit.Dash == null && unit.LockRemaining <= 0f && !unit.HasActionBlocker) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (!unit.abilities[i].AllowsOrderBuffering(unit)) return false;
            return true;
        }

        bool OrderCancelsCurrentAction(Unit unit, Ability incomingCast, bool allowCancel = true)
        {
            if (!allowCancel) return false;
            if (unit.Dash is DashState d && d.AbilityIndex >= 0 && unit.abilities[d.AbilityIndex].CancelsDashOnOrder(unit))
                return true;
            if (unit.Casting != null && unit.Casting != incomingCast)
            {
                if (unit.Casting.CancelsOnMoveOrOtherCastFor(unit)) return true;
                if (HasLenOrderCancel(unit) && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit) && !unit.IsStunned
                    && (incomingCast == null || (incomingCast.IsReadyFor(this, unit) && incomingCast.CanCast(this, unit))))
                    return true;
            }
            return false;
        }

        static bool IsCastDelayed(Unit unit, Ability cast)
        {
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].DelaysCast(unit, cast)) return true;
            return false;
        }

        bool IsCastThroughControl(Unit unit, Order order) =>
            order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < unit.abilities.Count
            && CanCastThroughControl(unit, ActiveForm(unit, order.AbilityIndex));

        // A stun drops the queued presses, except those it does not prevent.
        void DropStunnedOrders(Unit unit)
        {
            for (int i = unit.bufferedOrders.Count - 1; i >= 0; i--)
                if (!IsCastThroughControl(unit, unit.bufferedOrders[i])) unit.RemoveBufferedOrderAt(i);
        }

        bool ReplayBufferedOrder(Unit unit)
        {
            for (int next = 0; next < unit.bufferedOrders.Count && IsFree(unit);)
            {
                var order = unit.bufferedOrders[next]; // past a delayed cast only a cast that does not wait
                if ((IsEffectivelyStunned(unit) && !IsCastThroughControl(unit, order)) || (next > 0 && order.Kind != OrderKind.Cast)) return false;
                if (order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < unit.abilities.Count
                    && IsCastDelayed(unit, ActiveForm(unit, order.AbilityIndex))) { next++; continue; }
                order = unit.DequeueBufferedOrderAt(next, out double bufferedViewTick);
                if (Rounds.Duel.IsTriadFighting && unit.Kind == UnitKind.Hero && Rounds.Duel.IsDuelist(unit))
                {
                    if (order.Kind == OrderKind.Cast)
                        order = RewriteTriadHeadCastOrder(unit, order);
                    else if (order.Kind == OrderKind.ReleaseCast)
                        order = new Order(OrderKind.ReleaseCast, ResolveTriadCursorPoint(unit), order.AbilityIndex, -1, order.Angle, false, order.NoCancel);
                    else if (order.Kind == OrderKind.UseItem)
                        order = RewriteTriadHeadItemOrder(unit, order);
                }
                if (bufferedViewTick >= 0.0)
                {
                    float prevPressLag = unit.PressLag;
                    double prevViewTick = applyingViewTick;
                    float replayedLag = (float)Math.Clamp(Tick - bufferedViewTick, 0.0, MaxPressLag);
                    unit.PressLag = replayedLag;
                    applyingViewTick = bufferedViewTick;
                    try
                    {
                        if (replayedLag > 0f && IsPressOutsideWindow(unit, order)) continue;
                        if (ApplyInternal(unit, order)) return true;
                    }
                    finally
                    {
                        applyingViewTick = prevViewTick;
                        unit.PressLag = prevPressLag;
                    }
                }
                else if (ApplyInternal(unit, order)) return true;
            }
            return false;
        }

        /// <summary>Height in game units of <paramref name="unit"/> from whichever ability or modifier currently owns its vertical motion.</summary>
        public float UnitHeight(Unit unit)
        {
            if (unit == null) return 0f;
            EnsureAbilityCapabilities();
            float h = unit.Knockback?.CurrentHeight ?? 0f;
            if (!anyUnitHasHeightAbility && unit.modifiers.Count == 0)
                return h;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                float mh = unit.modifiers[i].VerticalOffset;
                if (mh > h) h = mh;
            }
            if (!anyUnitHasHeightAbility) return h;
            uint selfMask = unit.selfHeightAbilityMask;
            while (selfMask != 0u)
            {
                int idx = TrailingZeroCount32(selfMask);
                selfMask &= selfMask - 1u;
                if (idx >= unit.abilities.Count) break;
                float candidate = unit.abilities[idx].UnitHeight(this, unit, unit);
                if (candidate > h) h = candidate;
            }
            if (unit.hasOverflowAbilities)
            {
                for (int j = 32; j < unit.abilities.Count; j++)
                {
                    float candidate = unit.abilities[j].UnitHeight(this, unit, unit);
                    if (candidate > h) h = candidate;
                }
            }
            int crossCount = crossUnitHeightSources.Count;
            for (int i = 0; i < crossCount; i++)
            {
                var (owner, ab) = crossUnitHeightSources[i];
                if (owner == unit) continue;
                float candidate = ab.UnitHeight(this, owner, unit);
                if (candidate > h) h = candidate;
            }
            return h;
        }

        /// <summary>Releases any vertical/forced-motion claim on <paramref name="unit"/> when a newer motion takes over.</summary>
        internal void DisplaceUnit(Unit unit, Ability source = null)
        {
            if (unit != null)
            {
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                {
                    if (i >= unit.modifiers.Count) continue;
                    var m = unit.modifiers[i];
                    if (!m.RemovedOnDisplace(source)) continue;
                    unit.modifiers.RemoveAt(i);
                    m.OnDisplaced(this, unit);
                }
            }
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
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].OverrideSlotForm(this, unit, slot) is Ability ov)
                    return ov;
            return unit.Casting != null && unit.Casting.CastFrom == slot ? unit.Casting : slot.ActiveForm(this, unit);
        }

        public static bool HasFirstPersonMode(Unit unit) => ActiveFirstPersonMode(unit) != null;

        static IFirstPersonModeAbility ActiveFirstPersonMode(Unit unit)
        {
            if (unit == null || !unit.hasFirstPersonAbility) return null;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IFirstPersonModeAbility fp && fp.IsFirstPersonModeActive(unit))
                    return fp;
            return null;
        }

        public static bool IsFirstPersonSecondaryWeapon(Unit unit)
        {
            if (unit == null || !unit.hasFirstPersonAbility) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IFirstPersonModeAbility fp && fp.IsFirstPersonModeActive(unit) && fp.IsSecondaryWeaponActive(unit))
                    return true;
            return false;
        }

        public static float FirstPersonSecondaryCooldown(Unit unit)
        {
            if (unit == null || !unit.hasFirstPersonAbility) return 0f;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IFirstPersonModeAbility fp && fp.IsFirstPersonModeActive(unit))
                    return fp.SecondaryWeaponCooldownRemaining(unit);
            return 0f;
        }

        static bool UsesDirectFirstPersonMovement(Unit unit)
        {
            if (unit == null || !unit.hasFirstPersonAbility) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IFirstPersonModeAbility fp && fp.UsesDirectFirstPersonMovement(unit))
                    return true;
            return false;
        }

        public bool IssueMove(Unit unit, Vector2 point, bool allowCancel = true, bool hasFacingAngle = false, float facingAngle = 0f, bool jumpRequested = false, bool directDirectionalMove = false)
        {
            if (Paused) return false;
            if (unit.Kind == UnitKind.Master)
            {
                if (unit.MasterState != MasterState.Active || IsMasterWithDeadHero(unit))
                    return false;
                if (unit.MasterCastFacingLocked)
                {
                    if (allowCancel && unit.Casting != null && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                    {
                        unit.ClearBufferedOrders();
                        CancelCast(unit, startCooldown: true);
                        return true;
                    }
                    return false;
                }
            }
            if (allowCancel)
            {
                if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit) && !unit.IsStunned)
                {
                    unit.ClearBufferedOrders();
                    CancelCast(unit, startCooldown: false);
                }
                else if (unit.Casting != null && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                {
                    unit.ClearBufferedOrders();
                    CancelCast(unit, startCooldown: true);
                }
                CancelDashOnOrder(unit);
            }
            if (!CanMoveOrInteract(unit)) return false;
            if (unit.IsRooted)
            {
                unit.MoveTarget = null;
                return false;
            }
            CancelAbilityShadow(unit);
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.ClearPendingItem();
            unit.ClearPendingCast();
            if (!IsInVoidTrial(unit))
            {
                if (Rounds.Duel.IsSelection && (unit.Team == 0 || unit.Team == 1))
                {
                    point = ClampToDuelLobbyBox(unit.Team, point);
                    if (Nav != null && Nav.IsLoaded)
                        point = Nav.NearestFree(point, MapNavGrid.DuelLobbyZone(unit.Team));
                }
                else if (IsBenchedInDuel(unit))
                {
                    point = ClampToDuelLobbyBox(unit.Team, point);
                    if (Nav != null && Nav.IsLoaded)
                        point = Nav.NearestFree(point, MapNavGrid.DuelLobbyZone(unit.Team));
                }
                else if (Rounds.InBuyPhase && Rounds.TohnoMansionEvent.Active)
                {
                    unit.MoveTarget = null;
                    return false;
                }
                else if (Rounds.InBuyPhase && (unit.Team == 0 || unit.Team == 1))
                {
                    var spawn = Rounds.SpawnOf(unit.Team);
                    float maxRadius = RoundState.BaseShopRadius - 40f;
                    if (TryDirection(spawn, point, out var buyDir, out double buyDist) && buyDist > maxRadius)
                        point = spawn + buyDir * maxRadius;
                    if (Nav != null && Nav.IsLoaded)
                        point = Nav.NearestFree(point, MapNavGrid.ZoneArena);
                }
                else if (Rounds.Duel.IsFighting && (Nav == null || !Nav.IsLoaded)
                    && (Rounds.Duel.IsDuelist(unit) || DuelIntrusionModifier.Of(unit) != null || unit.Kind == UnitKind.Master))
                {
                    point = ClampBlink(unit.Position, point);
                }
            }
            bool directMasterFpsMove = hasFacingAngle
                && unit.Kind == UnitKind.Master
                && unit.MasterState == MasterState.Active
                && UsesDirectFirstPersonMovement(GetHero(unit));
            bool directVoidFpsMove = hasFacingAngle && IsInVoidTrial(unit);
            bool directFpsMove = UsesDirectFirstPersonMovement(unit) || directMasterFpsMove || directVoidFpsMove;
            if (unit.Kind == UnitKind.Master)
                unit.MasterDirectFacingMove = directMasterFpsMove;
            if (directFpsMove || directDirectionalMove)
            {
                unit.moveWaypoints.Clear();
                if (Vector2.DistanceSquared(unit.Position, point) <= 1f)
                    unit.MoveTarget = null;
                else
                    unit.MoveTarget = point;
                if (hasFacingAngle)
                    Face(unit, new Vector2(MathF.Cos(facingAngle), MathF.Sin(facingAngle)), instant: true);
                else if (unit.MoveTarget.HasValue)
                    Face(unit, point - unit.Position, instant: false);
                if (jumpRequested)
                {
                    for (int i = 0; i < unit.abilities.Count; i++)
                        if (unit.abilities[i] is IFirstPersonModeAbility fp && fp.IsFirstPersonModeActive(unit))
                            fp.RequestFirstPersonJump(this, unit);
                }
                return true;
            }
            bool insideUnwalkableBypass = Nav != null && Nav.IsLoaded
                && !Nav.IsWalkablePoint(unit.Position.X, unit.Position.Y)
                && IsPointInTerrainBypass(unit, unit.Position);
            if (Nav != null && Nav.IsLoaded && (unit.HasFreePathing
                || insideUnwalkableBypass
                || IsPointInTerrainBypass(unit, point)
                || CanDirectTraverseWithTerrainBypass(unit, unit.Position, point)))
            {
                byte zone = ResolveUnitZone(unit.Position);
                if (Nav.IsExterior(point.X, point.Y, zone))
                {
                    var clampedStart = Nav.NearestFree(unit.Position, zone);
                    point = Nav.ResolveMoveGoal(clampedStart, point, requiredComponent: 0, zone, out _);
                }
                unit.moveWaypoints.Clear();
                if (!unit.HasFreePathing
                    && !CanDirectTraverseWithTerrainBypass(unit, unit.Position, point)
                    && TryBuildTerrainBypassPath(unit, unit.Position, point, unit.moveWaypoints)
                    && unit.moveWaypoints.Count > 0)
                {
                    unit.MoveTarget = unit.moveWaypoints[0];
                    unit.moveWaypoints.RemoveAt(0);
                    Face(unit, unit.MoveTarget.Value - unit.Position, instant: false);
                    return true;
                }
                unit.MoveTarget = point;
                Face(unit, point - unit.Position, instant: false);
                return true;
            }
            if (Nav != null && Nav.IsLoaded && HasActiveTerrainBypass(unit)
                && !Nav.LineFreeForPath(unit.Position, point))
            {
                byte zone = ResolveUnitZone(unit.Position);
                var targetPt = point;
                if (Nav.IsExterior(targetPt.X, targetPt.Y, zone))
                {
                    var clampedStart = Nav.NearestFree(unit.Position, zone);
                    targetPt = Nav.ResolveMoveGoal(clampedStart, targetPt, requiredComponent: 0, zone, out _);
                }
                unit.moveWaypoints.Clear();
                if (TryBuildTerrainBypassPath(unit, unit.Position, targetPt, unit.moveWaypoints)
                    && unit.moveWaypoints.Count > 0)
                {
                    unit.MoveTarget = unit.moveWaypoints[0];
                    unit.moveWaypoints.RemoveAt(0);
                    Face(unit, unit.MoveTarget.Value - unit.Position, instant: false);
                    return true;
                }
            }
            if (Nav != null && Nav.IsLoaded)
            {
                byte zone = Nav.ZoneId(unit.Position.X, unit.Position.Y);
                if (zone == MapNavGrid.ZoneOutside)
                {
                    var free = Nav.NearestFree(unit.Position, MapNavGrid.ZoneOutside);
                    zone = Nav.ZoneId(free.X, free.Y);
                }
                var clampedStart = Nav.NearestFree(unit.Position, zone);
                ushort startComp = Nav.ComponentId(clampedStart.X, clampedStart.Y);
                var clampedGoal = Nav.ResolveMoveGoal(clampedStart, point, startComp, zone, out bool isExterior);

                if (unit.MoveTarget is Vector2 curTarget)
                {
                    var currentFinalGoal = unit.moveWaypoints.Count > 0
                        ? unit.moveWaypoints[unit.moveWaypoints.Count - 1]
                        : curTarget;
                    float goalDeltaSq = Vector2.DistanceSquared(currentFinalGoal, clampedGoal);
                    bool curLegFree = Nav.LineFreeForPath(unit.Position, curTarget);
                    // Reuse existing path when the goal stays close (< 1 nav cell on multi-waypoint paths).
                    float reuseToleranceSq = unit.moveWaypoints.Count > 0 ? 48f * 48f : 16f * 16f;
                    if (goalDeltaSq <= reuseToleranceSq && curLegFree)
                    {
                        if (unit.moveWaypoints.Count == 0)
                        {
                            if (Nav.LineFreeForPath(unit.Position, clampedGoal))
                            {
                                unit.MoveTarget = clampedGoal;
                                Face(unit, clampedGoal - unit.Position, instant: false);
                                return true;
                            }
                        }
                        else
                        {
                            var prev = unit.moveWaypoints.Count >= 2 ? unit.moveWaypoints[unit.moveWaypoints.Count - 2] : curTarget;
                            if (Nav.LineFreeForPath(prev, clampedGoal))
                            {
                                unit.moveWaypoints[unit.moveWaypoints.Count - 1] = clampedGoal;
                                Face(unit, curTarget - unit.Position, instant: false);
                                return true;
                            }
                        }
                    }

                    // Throttle rapid full A* re-searches during continuous held-RMB drags around obstacles:
                    // keep following the valid multi-waypoint path for a brief cooldown when the updated goal
                    // stays nearby in a similar direction and isn't directly reachable by straight-line LOS.
                    const long RepathCooldownTicks = 5;
                    const float NearbyGoalDistSq = 256f * 256f;
                    if (unit.moveWaypoints.Count > 0
                        && curLegFree
                        && goalDeltaSq <= NearbyGoalDistSq
                        && unit.lastPathfindTick >= 0
                        && Tick >= unit.lastPathfindTick
                        && (Tick - unit.lastPathfindTick) < RepathCooldownTicks
                        && !(Nav.IsWalkablePoint(unit.Position.X, unit.Position.Y) && Nav.LineFreeForPath(unit.Position, clampedGoal)))
                    {
                        var toOld = currentFinalGoal - unit.Position;
                        var toNew = clampedGoal - unit.Position;
                        float oldLenSq = toOld.LengthSquared();
                        float newLenSq = toNew.LengthSquared();
                        float dot = Vector2.Dot(toOld, toNew);
                        bool sameDirection = oldLenSq > 1e-4f && newLenSq > 1e-4f
                            && dot > 0f && dot * dot >= 0.5f * oldLenSq * newLenSq;
                        if (sameDirection)
                        {
                            Face(unit, curTarget - unit.Position, instant: false);
                            return true;
                        }
                    }
                }
                unit.moveWaypoints.Clear();
                if (pathfinder.FindPathResolved(Nav, unit.Position, point, clampedStart, clampedGoal, startComp, isExterior, unit.moveWaypoints, out var firstTarget))
                {
                    unit.MoveTarget = firstTarget;
                    unit.lastPathfindTick = unit.moveWaypoints.Count > 0 ? Tick : -1;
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

        public bool IssueCast(Unit unit, Ability ability, CastTarget target) =>
            IssueCastInternal(unit, ability, target, bufferOnBusy: false, rawOrder: Order.None);

        bool IssueCastInternal(Unit unit, Ability ability, CastTarget target, bool bufferOnBusy, Order rawOrder, bool allowCancel = true)
        {
            if (IsSimulationPaused || IsMansionFinaleActive || IsAngraIntroActive) return false;
            ability = ability.ResolveCastAbility(this, unit, target);
            bool allowedInVoid = IsInVoidTrial(unit) && AllowsAbilityInVoidTrial(unit, ability);
            if (!allowedInVoid)
            {
                if (Rounds.Duel.IsPreFight || Rounds.Duel.IsVoidEscapeHold || IsBenchedInDuel(unit)) return false;
                if (Rounds.InBuyPhase && !ability.UsableInBuyPhaseFor(unit)) return false;
            }
            bool controlled = (unit.IsStunned || unit.IsSilenced) && !CanCastThroughControl(unit, ability);
            if (!unit.HasAbility(ability) || ability.IsPassiveFor(unit) || (unit.IsSilenced && controlled)) return false;
            if (IsAbilityCastBlockedByModifiers(unit, ability, target, out _)) return false;
            bool canFallbackToPoint = target.Unit != null
                && ability.AllowsOptionalUnitTarget(unit) && ability.AllowsPointTarget(unit);
            bool topBarBookCast = ability is ICommandBookAbility topBarBook
                && topBarBook.CanCastGloballyViaTopBar(this, unit)
                && target.Unit != null && target.Unit.Kind == UnitKind.Hero && unit.IsSkillOpponent(target.Unit);
            bool invalidUnitTarget = target.Unit != null && (
                (!topBarBookCast && target.Unit != unit && IsCamouflagedFrom(target.Unit, unit))
                || (unit.IsSkillOpponent(target.Unit) && (target.Unit.IsComboProtected || target.Unit.IsProtected || IsHarmPrevented(unit, target.Unit) || (!topBarBookCast && !IsVisibleTo(target.Unit, unit))))
                || !ability.CanTarget(this, unit, target));
            if (invalidUnitTarget)
            {
                if (canFallbackToPoint) target = CastTarget.At(target.Point);
                else return false;
            }
            else if (target.Unit == null && !ability.CanTarget(this, unit, target))
            {
                return false;
            }
            if (ability is MasterAbilityBase bypass && bypass.BypassesMasterBusy)
            {
                if (unit.HasModifierActionBlocker || !unit.IsAlive || unit.IsStunned || !ability.IsReadyFor(this, unit) || !ability.CanCast(this, unit))
                    return false;
                float bypassRange = ability.UnitCastRangeFor(this, unit, target.Unit);
                if (target.Unit != null && unit.IsSkillOpponent(target.Unit) && target.Unit.MaxHostileUnitTargetRange > 0f)
                    bypassRange = bypassRange > 0f ? Math.Min(bypassRange, target.Unit.MaxHostileUnitTargetRange) : target.Unit.MaxHostileUnitTargetRange;
                if ((ability.RequiresUnitTargetFor(unit) || ability.AllowsOptionalUnitTarget(unit)) && target.Unit != null && bypassRange > 0f)
                {
                    var bypassOrigin = ability.CenterRangeOnOwnerHero
                        && (unit.Kind == UnitKind.Master ? GetMasterTargetHero(unit) : GetHero(unit)) is Unit bypassHero
                        ? bypassHero.Position
                        : unit.Position;
                    if (Vector2.DistanceSquared(bypassOrigin, SeenPosition(unit, target.Unit)) > bypassRange * bypassRange)
                        return false;
                }
                MasterCore.SpendMana(unit, bypass.EffectiveManaCost(this, unit), Wtf);
                NotifyDuelMasterAbilityUsed(unit, bypass);
                if (!bypass.IsCommonSeal)
                {
                    for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                        if (unit.modifiers[i] is InvisibleModifier) unit.modifiers.RemoveAt(i);
                }
                int idx = unit.abilities.IndexOf(ability);
                RecordCastStart(unit, idx);
                NotifyCastObservers(unit, ability);
                TriggerBleedOnSkillCast(unit);
                if (!unit.IsAlive) return true;
                RecordCastExecute(unit, idx);
                if (!TryInterceptUnitTargetedCast(unit, ability, target))
                {
                    using (Acting(unit, idx)) ability.Execute(this, unit, target);
                    NotifyAbilityExecutedModifiers(unit, ability);
                }
                return true;
            }
            if (unit.IsAlive && !unit.HasModifierActionBlocker && !(IsEffectivelyStunned(unit) && controlled)
                && IsCastDelayed(unit, ability)
                && ((ability.IsReadyFor(this, unit) && ability.CanCast(this, unit)) || ability.CanInterceptCast(this, unit)))
            {
                if (bufferOnBusy) unit.BufferOrder(rawOrder, applyingViewTick);
                return bufferOnBusy;
            }
            using (BeginAbilityDamageScope(unit, ability))
                if (ability.TryInterceptCast(this, unit, target, out bool handled)) return handled;
            if (unit.HasModifierActionBlocker) return false;
            bool canCast = ability.IsReadyFor(this, unit) && ability.CanCast(this, unit);
            if (canCast && unit.IsAlive && !unit.IsStunned && unit.LockRemaining <= 0f && !unit.HasActionBlocker)
            {
                if (allowCancel)
                {
                    CancelDashOnOrder(unit);
                    if (HasLenOrderCancel(unit) && unit.Casting != null && unit.Casting != ability && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit))
                    {
                        unit.ClearBufferedOrders();
                        CancelCast(unit, startCooldown: false);
                    }
                    else if (unit.Casting != null && unit.Casting != ability && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                    {
                        unit.ClearBufferedOrders();
                        CancelCast(unit, startCooldown: true);
                    }
                }
                if (CanCancelDashOnCast(unit))
                {
                    unit.ClearBufferedOrders();
                    EndDash(unit, DashEnd.Interrupted);
                }
            }
            if (!IsFree(unit) || (IsEffectivelyStunned(unit) && controlled))
            {
                if (bufferOnBusy && CanBufferOrder(unit, throughControl: !controlled))
                {
                    unit.BufferOrder(rawOrder, applyingViewTick);
                    return true;
                }
                return false;
            }
            if (!ability.IsReadyFor(this, unit) || !ability.CanCast(this, unit)) return false;

            float castRange = ability.UnitCastRangeFor(this, unit, target.Unit);
            if (!topBarBookCast && target.Unit != null && unit.IsSkillOpponent(target.Unit) && target.Unit.MaxHostileUnitTargetRange > 0f)
                castRange = castRange > 0f ? Math.Min(castRange, target.Unit.MaxHostileUnitTargetRange) : target.Unit.MaxHostileUnitTargetRange;
            Vector2 rangeOrigin = ability.CenterRangeOnOwnerHero
                && (unit.Kind == UnitKind.Master ? GetMasterTargetHero(unit) : GetHero(unit)) is Unit ownerHero
                ? ownerHero.Position
                : unit.Position;
            if ((ability.RequiresUnitTargetFor(unit) || ability.AllowsOptionalUnitTarget(unit)) && target.Unit != null && castRange > 0f
                && Vector2.DistanceSquared(rangeOrigin, SeenPosition(unit, target.Unit)) > castRange * castRange)
            {
                if (canFallbackToPoint)
                {
                    target = CastTarget.At(target.Point);
                }
                else
                {
                    if (unit.Kind == UnitKind.Master && (unit.MasterState != MasterState.Active || ability.CenterRangeOnOwnerHero))
                        return false;
                    int abilityIndex = unit.abilities.IndexOf(ability);
                    if (IssueMove(unit, target.Unit.Position) && unit.MoveTarget.HasValue)
                    {
                        unit.PendingCastAbilityIndex = abilityIndex;
                        unit.PendingCastTargetId = target.Unit.Id;
                        unit.PendingCastIsVector = target.IsVector;
                        unit.PendingCastAngle = target.IsVector ? target.Angle : 0f;
                        unit.PendingCastVectorOffset = target.IsVector ? (target.Point - target.Unit.Position) : default;
                        return true;
                    }
                    return false;
                }
            }

            if (ability is MasterAbilityBase masterAbility)
            {
                MasterCore.SpendMana(unit, masterAbility.EffectiveManaCost(this, unit), Wtf);
                NotifyDuelMasterAbilityUsed(unit, masterAbility);
            }

            // Lua modifier_custom_invisible: starting a cast breaks invisibility unless the ability preserves stealth.
            if (ability.BreaksInvisibilityOnCast)
            {
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                    if (unit.modifiers[i] is InvisibleModifier) unit.modifiers.RemoveAt(i);
            }
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.ClearPendingItem();
            unit.ClearPendingCast();
            if (!ability.PreservesMoveOnCastFor(unit))
            {
                unit.MoveTarget = null;
                // WC3 staging: the facing freezes at cast start (SetUnitFacing to itself). Dota's Stop() keeps an
                // unfinished move turn going, an engine side effect the addon itself works around for book W.
                unit.FacingGoal = unit.Facing;
            }
            int startAbIdx = unit.abilities.IndexOf(ability);
            RecordCastStart(unit, startAbIdx);
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] != ability)
                {
                    using (BeginAbilityDamageScope(unit, i))
                        unit.abilities[i].OnOwnerOtherCastStart(this, unit, ability);
                }
            unit.CastTarget = target;
            NoteCast(ability, target.Unit);
            using (BeginAbilityDamageScope(unit, startAbIdx))
                ability.PrepareCast(this, unit, target);
            float castTime = ability.CastTimeFor(unit, target);

            // Register before reactions so a counter can interrupt the new cast.
            unit.Casting = ability;
            unit.CastRemaining = castTime;
            if (!ability.SuppressStartReaction(unit, castTime)) NotifyCastStarted(unit);
            NotifyCastObservers(unit, ability);
            TriggerBleedOnSkillCast(unit);
            // Ordinary instant casts still execute after start listeners, as CustomCastAbility does.
            if (!unit.IsAlive || (castTime > 0f && IsEffectivelyStunned(unit)) || unit.Casting != ability)
            {
                if (unit.Casting == ability)
                    CancelCastCore(unit, startCooldown: true, beforeCastStart: true);
                return true;
            }
            using (BeginAbilityDamageScope(unit, startAbIdx))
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
        public bool IssueAttackMove(Unit unit, Vector2 point, bool allowCancel = true)
        {
            if (Paused || IsMasterWithDeadHero(unit)) return false;
            if (allowCancel)
            {
                if (HasLenOrderCancel(unit) && unit.Casting != null && !unit.Casting.IsComboFor(unit) && !unit.Casting.IgnoresStunDuringCast(unit) && !unit.IsStunned)
                {
                    unit.ClearBufferedOrders();
                    CancelCast(unit, startCooldown: false);
                }
                else if (unit.Casting != null && unit.Casting.CancelsOnMoveOrOtherCastFor(unit))
                {
                    unit.ClearBufferedOrders();
                    CancelCast(unit, startCooldown: true);
                }
                CancelDashOnOrder(unit);
            }
            if (!Rounds.InBuyPhase && CanAct(unit) && TryAbilityAttackMoveBlink(unit, point))
            {
                unit.ClearPendingItem();
                unit.ClearPendingCast();
                return true;
            }
            if (!Rounds.InBuyPhase && CanAct(unit) && TryAbilityAttackMoveGround(unit, point))
                return true;
            if (!Rounds.InBuyPhase && unit.IsHeroCombatant && CanAct(unit)
                && TryApplyAllyGroundZoneInteract(unit, point, requireAttackMoveFallback: true))
                return true;
            if (!Rounds.InBuyPhase && unit.IsHeroCombatant && CanAct(unit)
                && FindAttackMoveTarget(unit, point) is Unit target)
                return IssueAttackTarget(unit, target, allowCancel, fromAttackCommand: true);
            if (Rounds.Duel.IsTriadFighting && unit.Kind == UnitKind.Hero && Rounds.Duel.IsDuelist(unit))
                return false;
            return IssueMove(unit, point, allowCancel);
        }

        internal bool StepChaseMove(Unit unit, Vector2 goal)
        {
            var finalGoal = unit.moveWaypoints.Count > 0
                ? unit.moveWaypoints[unit.moveWaypoints.Count - 1]
                : (unit.MoveTarget ?? unit.Position);
            if (unit.MoveTarget.HasValue && Vector2.DistanceSquared(finalGoal, goal) <= 48f * 48f)
                return true;
            return IssueMove(unit, goal) && unit.MoveTarget.HasValue;
        }

        bool StepPendingCast(Unit unit)
        {
            if (!unit.HasPendingCast) return false;
            if (Rounds.InBuyPhase || !CanAct(unit) || unit.IsSilenced
                || (unit.Kind == UnitKind.Master && (unit.MasterState != MasterState.Active || unit.MasterCastFacingLocked || IsMasterWithDeadHero(unit))))
            {
                unit.ClearPendingCast();
                if (unit.Casting == null && unit.Dash == null) unit.MoveTarget = null;
                return false;
            }
            int abilityIndex = unit.PendingCastAbilityIndex;
            int targetId = unit.PendingCastTargetId;
            bool pendingIsVector = unit.PendingCastIsVector;
            float pendingAngle = unit.PendingCastAngle;
            var pendingOffset = unit.PendingCastVectorOffset;
            if (abilityIndex < 0 || abilityIndex >= unit.abilities.Count)
            {
                unit.ClearPendingCast();
                unit.MoveTarget = null;
                return false;
            }
            var ability = unit.abilities[abilityIndex];
            var target = GetUnit(targetId);
            var castTarget = target != null
                ? (pendingIsVector
                    ? new CastTarget(target.Position + pendingOffset, target, pendingAngle, isVector: true)
                    : CastTarget.On(target))
                : CastTarget.None;
            if (target == null || !(ability.RequiresUnitTargetFor(unit) || ability.AllowsOptionalUnitTarget(unit)) || ability.IsPassiveFor(unit)
                || !ability.IsReadyFor(this, unit) || !ability.CanCast(this, unit)
                || !ability.CanTarget(this, unit, castTarget)
                || IsAbilityCastBlockedByModifiers(unit, ability, castTarget, out _)
                || (target != unit && IsCamouflagedFrom(target, unit))
                || (unit.IsSkillOpponent(target) && (target.IsComboProtected || target.IsProtected || IsHarmPrevented(unit, target) || !IsVisibleTo(target, unit))))
            {
                unit.ClearPendingCast();
                unit.MoveTarget = null;
                return false;
            }
            var pendingOrder = pendingIsVector
                ? Order.CastUnitVector(abilityIndex, targetId, target.Position + pendingOffset, pendingAngle)
                : Order.CastOn(abilityIndex, targetId, target.Position);
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                if (unit.abilities[i].BlocksOrder(unit, pendingOrder))
                {
                    unit.ClearPendingCast();
                    unit.MoveTarget = null;
                    return false;
                }
            }
            float range = ability.UnitCastRangeFor(this, unit, target);
            Vector2 pendingOrigin = ability.CenterRangeOnOwnerHero
                && (unit.Kind == UnitKind.Master ? GetMasterTargetHero(unit) : GetHero(unit)) is Unit pendingHero
                ? pendingHero.Position
                : unit.Position;
            if (range <= 0f || Vector2.DistanceSquared(pendingOrigin, SeenPosition(unit, target)) <= range * range)
            {
                if (IsCastDelayed(unit, ability)) return false;
                unit.ClearPendingCast();
                return IssueCastInternal(unit, ability, castTarget, bufferOnBusy: false, rawOrder: Order.None);
            }
            if (StepChaseMove(unit, target.Position))
            {
                unit.PendingCastAbilityIndex = abilityIndex;
                unit.PendingCastTargetId = targetId;
                unit.PendingCastIsVector = pendingIsVector;
                unit.PendingCastAngle = pendingAngle;
                unit.PendingCastVectorOffset = pendingOffset;
            }
            else
            {
                unit.ClearPendingCast();
                unit.MoveTarget = null;
            }
            return false;
        }

        bool TryAbilityAttackMoveBlink(Unit unit, Vector2 point)
        {
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IAttackMoveBlinkAbility blink)
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (blink.TryAttackMoveBlink(this, unit, point))
                            return true;
                }
            return false;
        }

        bool TryAbilityAttackMoveGround(Unit unit, Vector2 point)
        {
            if (unit == null || unit.IsDisarmed) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IAttackMoveGroundAbility ground
                    && ground.HasGroundAttackReady(this, unit))
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (ground.TryExecuteAttackMoveGround(this, unit, point))
                            return true;
                }
            return false;
        }

        internal void TriggerBleedOnSkillCast(Unit unit)
        {
            if (!IsAuthority || unit == null || !unit.IsAlive) return;
            for (int i = unit.modifiers.Count - 1; i >= 0 && unit.IsAlive; i--)
                if (i < unit.modifiers.Count) unit.modifiers[i].OnParentSkillCast(this, unit);
        }

        void NotifyAbilityExecutedModifiers(Unit unit, Ability ability)
        {
            if (!IsAuthority || unit == null || !unit.IsAlive || ability == null) return;
            for (int i = unit.modifiers.Count - 1; i >= 0 && unit.IsAlive; i--)
                if (i < unit.modifiers.Count) unit.modifiers[i].OnParentAbilityExecuted(this, unit, ability);
        }

        internal void NotifyCastStarted(Unit caster)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || !u.IsAlive) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IEnemyCastReactionAbility reaction)
                    {
                        using (BeginAbilityDamageScope(u, a))
                            reaction.OnEnemyCastStarted(this, u, caster, isItem: false);
                    }
            }
        }

        internal void NotifyCastObservers(Unit caster, Ability ability)
        {
            if (!IsAuthority || caster == null || ability == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is ICastAndItemObserver observer)
                    {
                        using (BeginAbilityDamageScope(u, a))
                            observer.OnAnyAbilityCastStarted(this, u, caster, ability);
                    }
            }
        }

        internal void NotifyItemUsed(Unit caster, ItemId itemId = ItemId.None)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.IsAlive && u != caster)
                {
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a] is IEnemyCastReactionAbility reaction)
                        {
                            using (BeginAbilityDamageScope(u, a))
                                reaction.OnEnemyCastStarted(this, u, caster, isItem: true);
                        }
                }
                if (IsAuthority && itemId != ItemId.None) NotifyItemObservers(u, caster, itemId);
            }
        }

        void NotifyItemObservers(Unit owner, Unit caster, ItemId itemId)
        {
            if (owner.Kind != UnitKind.Hero) return;
            for (int a = 0; a < owner.abilities.Count; a++)
                if (owner.abilities[a] is ICastAndItemObserver observer)
                {
                    using (BeginAbilityDamageScope(owner, a))
                        observer.OnAnyItemUsed(this, owner, caster, itemId);
                }
        }

        /// <summary>Lua CustomCast.Complete: finishes the unit's running cast now.</summary>
        public void CompleteCast(Unit unit, bool notifyReaction = false)
        {
            var ability = unit.Casting;
            if (ability == null) return;
            unit.Casting = null;
            Complete(unit, ability, unit.CastTarget, notifyReaction);
        }

        void AbortInvalidCast(Unit unit, Ability ability, CastTarget target)
        {
            CancelCast(unit, startCooldown: false);
            TryResumePendingCast(unit, ability, target);
        }

        void TryResumePendingCast(Unit unit, Ability ability, CastTarget target)
        {
            if (unit == null || ability == null || !(target.Unit is Unit targetUnit)) return;
            float range = ability.UnitCastRangeFor(this, unit, targetUnit);
            if (unit.IsSkillOpponent(targetUnit) && targetUnit.MaxHostileUnitTargetRange > 0f)
                range = range > 0f ? Math.Min(range, targetUnit.MaxHostileUnitTargetRange) : targetUnit.MaxHostileUnitTargetRange;
            if (!(ability.RequiresUnitTargetFor(unit) || ability.AllowsOptionalUnitTarget(unit)) || range <= 0f) return;
            if (Rounds.InBuyPhase || !CanAct(unit) || unit.IsSilenced) return;
            if (unit.Kind == UnitKind.Master && (unit.MasterState != MasterState.Active || unit.MasterCastFacingLocked || IsMasterWithDeadHero(unit)))
                return;
            if (!ability.IsReadyFor(this, unit) || !ability.CanCast(this, unit)) return;
            var castTarget = CastTarget.On(targetUnit);
            if (!ability.CanTarget(this, unit, castTarget)) return;
            if (IsAbilityCastBlockedByModifiers(unit, ability, castTarget, out _)) return;
            if (targetUnit != unit && IsCamouflagedFrom(targetUnit, unit)) return;
            if (unit.IsSkillOpponent(targetUnit) && (targetUnit.IsComboProtected || targetUnit.IsProtected || IsHarmPrevented(unit, targetUnit) || !IsVisibleTo(targetUnit, unit)))
                return;
            if (Vector2.DistanceSquared(unit.Position, SeenPosition(unit, targetUnit)) <= range * range) return;
            int abilityIndex = unit.abilities.IndexOf(ability);
            if (abilityIndex < 0) return;
            var pendingOrder = Order.CastOn(abilityIndex, targetUnit.Id, targetUnit.Position);
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].BlocksOrder(unit, pendingOrder)) return;
            if (IssueMove(unit, targetUnit.Position) && unit.MoveTarget.HasValue)
            {
                unit.PendingCastAbilityIndex = abilityIndex;
                unit.PendingCastTargetId = targetUnit.Id;
            }
        }

        internal void ForceCompleteCast(Unit caster, Ability ability)
        {
            if (caster == null || ability == null || !caster.IsAlive || caster.Casting != ability) return;
            var target = caster.CastTarget;
            caster.Casting = null;
            caster.CastRemaining = 0f;
            Complete(caster, ability, target);
        }

        void Complete(Unit caster, Ability ability, CastTarget target, bool notifyReaction = false)
        {
            if (!ability.CanCompleteCast(this, caster, target))
            {
                EmitEvent(caster.Id, SimEventKind.CastCancel, caster.abilities.IndexOf(ability));
                ability.OnCastInterrupted(this, caster);
                TryResumePendingCast(caster, ability, target);
                return;
            }
            ability.ApplyCompleteCooldown(this, caster);
            if (ability.NotifiesReactionOnComplete || notifyReaction)
            {
                NotifyCastStarted(caster);
                if (!caster.IsAlive || IsEffectivelyStunned(caster))
                {
                    ability.OnCastInterrupted(this, caster);
                    return;
                }
            }
            int execIdx = caster.abilities.IndexOf(ability);
            RecordCastExecute(caster, execIdx);
            for (int i = 0; i < caster.abilities.Count; i++)
                if (caster.abilities[i] != ability)
                {
                    using (BeginAbilityDamageScope(caster, i))
                        caster.abilities[i].OnOwnerOtherCastExecute(this, caster, ability);
                }
            var prePos = caster.Position;
            var preKb = caster.Knockback;
            if (!TryInterceptUnitTargetedCast(caster, ability, target))
            {
                using (Acting(caster, execIdx)) ability.Execute(this, caster, target);
                NotifyAbilityExecutedModifiers(caster, ability);
            }
            if (caster.IsRooted && !ability.IsCombo && !caster.IsComboAnchored
                && caster.LastTeleportTick != Tick && caster.LastBlinkTick != Tick)
            {
                if (caster.Position != prePos)
                    caster.Position = prePos;
                if (preKb != null && preKb.ClockOwnerId != caster.Id && caster.Knockback == null
                    && !caster.IsHiddenFromMap && !caster.IsComboProtected && !caster.IsAnchored
                    && (caster.Dash == null || !IsRootImmuneDash(caster, caster.Dash)))
                    caster.Knockback = preKb;
            }
        }

        byte[] hullCollisionScratch = Array.Empty<byte>();

        bool HasCachedUnitCollision(int index, Unit other)
        {
            byte state = hullCollisionScratch[index];
            if (state != 0) return state == 2;
            bool solid = HasUnitCollision(other);
            hullCollisionScratch[index] = solid ? (byte)2 : (byte)1;
            return solid;
        }

        bool IsGoalOccupiedByBlockingUnit(Unit unit, Vector2 desired, Vector2 goal)
        {
            if (!HasUnitCollision(unit)) return false;
            float minDist = HullRadius * 2f;
            float minDistSq = minDist * minDist;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other == unit || !other.IsAlive) continue;
                if (Vector2.DistanceSquared(goal, other.Position) >= minDistSq
                    || Vector2.DistanceSquared(desired, other.Position) >= minDistSq)
                    continue;
                if (HasUnitCollision(other))
                    return true;
            }
            return false;
        }

        // Resolves walking hull overlap against other solid units so heroes slide around each other.
        Vector2 ResolveWalkHullStep(Unit unit, Vector2 from, Vector2 desired, out bool blockedByHull, bool allowTangentSlide = true)
        {
            blockedByHull = false;
            if (!HasUnitCollision(unit)) return desired;
            int unitCount = units.Count;
            if (hullCollisionScratch.Length < unitCount)
                hullCollisionScratch = new byte[Math.Max(unitCount, 32)];
            Array.Clear(hullCollisionScratch, 0, unitCount);
            float minDist = HullRadius * 2f;
            float minDistSq = minDist * minDist;
            var pos = desired;
            for (int pass = 0; pass < 2; pass++)
            {
                bool pushed = false;
                for (int i = 0; i < unitCount; i++)
                {
                    var other = units[i];
                    if (other == unit || !other.IsAlive) continue;
                    var d = pos - other.Position;
                    float dSq = d.LengthSquared();
                    if (dSq >= minDistSq) continue;
                    if (!HasCachedUnitCollision(i, other)) continue;
                    // Only resist walking closer when already overlapping from spawn.
                    float fromSq = Vector2.DistanceSquared(from, other.Position);
                    if (fromSq < minDistSq && dSq > fromSq) continue;
                    blockedByHull = true;
                    pushed = true;
                    Vector2 pushDir;
                    if (dSq > 1e-4f) pushDir = d / MathF.Sqrt(dSq);
                    else if (TryDirection(other.Position, from, out var fromDir, out _)) pushDir = fromDir;
                    else pushDir = SafeForwardOr(-unit.Facing, Vector2.UnitX);
                    pos = other.Position + pushDir * minDist;
                }
                if (!pushed) break;
            }
            if (blockedByHull)
            {
                if (Nav != null && Nav.IsLoaded && !Nav.TraceSegment(from, pos, out var safe))
                    pos = safe;
                float stepLenSq = Vector2.DistanceSquared(from, desired);
                if (allowTangentSlide && stepLenSq > 1e-8f && Vector2.DistanceSquared(from, pos) < 0.25f * stepLenSq
                    && TryTangentHullSlide(unit, from, desired, MathF.Sqrt(stepLenSq), minDist, minDistSq, out var tangent))
                    return tangent;
            }
            return pos;
        }

        bool TryTangentHullSlide(Unit unit, Vector2 from, Vector2 desired, float stepLen, float minDist, float minDistSq, out Vector2 slid)
        {
            Unit blocker = null;
            float closestSq = minDistSq;
            int unitCount = units.Count;
            for (int i = 0; i < unitCount; i++)
            {
                var other = units[i];
                if (other == unit || !other.IsAlive) continue;
                float d2 = Vector2.DistanceSquared(desired, other.Position);
                if (d2 >= closestSq) continue;
                if (!HasCachedUnitCollision(i, other)) continue;
                closestSq = d2;
                blocker = other;
            }
            if (blocker == null) { slid = from; return false; }

            var stepDir = (desired - from) / stepLen;
            var perp = new Vector2(-stepDir.Y, stepDir.X);
            var radial = from - blocker.Position;
            float sideDot = Vector2.Dot(radial, perp);
            float pref = MathF.Abs(sideDot) > 1e-3f ? MathF.Sign(sideDot) : ((unit.Id & 1) == 0 ? 1f : -1f);
            float blockerMinSq = (minDist - 0.1f) * (minDist - 0.1f);
            bool hasNav = Nav != null && Nav.IsLoaded;

            bool hasBest = false, bestClear = false;
            float bestProgress = float.NegativeInfinity;
            Vector2 bestCand = from;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? pref : -pref;
                var dir = radial + perp * (s * stepLen);
                if (dir.LengthSquared() <= 1e-6f) continue;
                var cand = blocker.Position + Vector2.Normalize(dir) * minDist;
                if (hasNav && !Nav.TraceSegment(from, cand, out var safe)) cand = safe;
                if (Vector2.DistanceSquared(from, cand) <= 1e-6f) continue;
                if (Vector2.DistanceSquared(cand, blocker.Position) < blockerMinSq || HasHullOverlapExcept(unit, blocker, cand)) continue;

                var flank = blocker.Position + perp * (s * minDist);
                bool sideClear = !HasHullOverlapExcept(unit, blocker, flank) && (!hasNav || (Nav.IsWalkablePoint(flank.X, flank.Y) && Nav.TraceSegment(cand, flank, out _)));
                float progress = Vector2.Dot(cand - from, stepDir);
                if (!sideClear && progress <= 1e-4f) continue;

                // i == 0 is pref, so require strictly better progress on i == 1 to break ties by pref.
                if (!hasBest || (sideClear && !bestClear) || (sideClear == bestClear && progress > bestProgress + 1e-4f))
                { hasBest = true; bestClear = sideClear; bestProgress = progress; bestCand = cand; }
            }
            slid = bestCand;
            return hasBest;
        }

        bool HasHullOverlapExcept(Unit unit, Unit ignored, Vector2 pos)
        {
            float minDistSq = (HullRadius * 2f - 0.1f) * (HullRadius * 2f - 0.1f);
            int unitCount = units.Count;
            for (int i = 0; i < unitCount; i++)
            {
                var other = units[i];
                if (other == unit || other == ignored || !other.IsAlive) continue;
                if (Vector2.DistanceSquared(other.Position, pos) >= minDistSq) continue;
                if (HasCachedUnitCollision(i, other)) return true;
            }
            return false;
        }

        readonly List<Vector2> scratchFollowPath = new List<Vector2>(16);

        internal bool TryStartAbilityShadow(Unit unit, Unit target, bool fromAttackCommand = false)
        {
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IAttackUnitShadowAbility shadow
                    && (!shadow.RequiresExplicitAttackCommand || fromAttackCommand))
                {
                    using (BeginAbilityDamageScope(unit, i))
                        if (shadow.TryStartAttackUnitShadow(this, unit, target))
                            return true;
                }
            return false;
        }

        internal void CancelAbilityShadow(Unit unit)
        {
            if (unit == null) return;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IAttackUnitShadowAbility shadow) shadow.CancelShadow(unit);
        }

        internal bool StepFollowToward(Unit unit, Vector2 goal, float speed, float dt, out Vector2 moveDir, bool updateFacing = true)
        {
            bool hasWp = false;
            Vector2 wp = default, wpGoal = default;
            byte repathTicks = 0;
            return StepFollowToward(unit, goal, speed, dt, out moveDir, ref hasWp, ref wp, ref wpGoal, ref repathTicks, updateFacing);
        }

        internal bool StepFollowToward(Unit unit, Vector2 goal, float speed, float dt, out Vector2 moveDir,
            ref bool hasCachedWaypoint, ref Vector2 cachedWaypoint, ref Vector2 cachedGoal, ref byte repathTicks,
            bool updateFacing = true)
        {
            moveDir = default;
            float budget = speed * dt;
            if (budget <= Epsilon) return false;
            var target = goal;
            if (Nav != null && Nav.IsLoaded)
            {
                if (Nav.TraceSegment(unit.Position, goal, out _))
                {
                    hasCachedWaypoint = false;
                    cachedWaypoint = default;
                    cachedGoal = default;
                    repathTicks = 0;
                }
                else if (hasCachedWaypoint && repathTicks > 0
                    && Vector2.DistanceSquared(cachedGoal, goal) <= 48f * 48f
                    && Vector2.DistanceSquared(unit.Position, cachedWaypoint) > 16f * 16f
                    && Nav.TraceSegment(unit.Position, cachedWaypoint, out _))
                {
                    repathTicks--;
                    target = cachedWaypoint;
                }
                else
                {
                    scratchFollowPath.Clear();
                    if (pathfinder.FindPath(Nav, unit.Position, goal, scratchFollowPath, out var firstStep))
                    {
                        target = firstStep;
                        hasCachedWaypoint = true;
                        cachedWaypoint = firstStep;
                        cachedGoal = goal;
                        repathTicks = 4;
                    }
                    else
                    {
                        hasCachedWaypoint = false;
                        cachedWaypoint = default;
                        cachedGoal = default;
                        repathTicks = 0;
                    }
                }
            }
            else if (hasCachedWaypoint)
            {
                hasCachedWaypoint = false;
                cachedWaypoint = default;
                cachedGoal = default;
                repathTicks = 0;
            }
            if (!TryDirection(unit.Position, target, out var dir, out double dist)) return false;
            moveDir = dir;
            if (updateFacing) Face(unit, dir, instant: false);
            var desired = dist <= budget ? target : unit.Position + dir * budget;
            if (Nav != null && Nav.IsLoaded && !Nav.TraceSegment(unit.Position, desired, out var safe)) desired = safe;
            unit.Position = ResolveWalkHullStep(unit, unit.Position, desired, out _, allowTangentSlide: true);
            return true;
        }

        public bool TryGetSecondaryResourceBar(Unit unit, out ResourceBarState state, bool isOwnerViewer = true)
        {
            state = default;
            if (unit == null) return false;
            for (int i = unit.abilities.Count - 1; i >= 0; i--) if (unit.abilities[i].TryGetSecondaryResourceBar(unit, out state, isOwnerViewer)) return true;
            if (unit.SharesOwnerHealth)
            {
                var owner = HealthPoolUnit(unit);
                if (owner != null && owner != unit)
                    return TryGetSecondaryResourceBar(owner, out state, isOwnerViewer);
            }
            return false;
        }
    }
}
