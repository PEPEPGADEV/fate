using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // The world. Everything advances only in Step(), in unit spawn order.
    public sealed partial class Simulation
    {
        // 60 Hz: hero duels need fine timing (parry/combo windows, dash contact); see DECISIONS.md.
        // Durations are in seconds everywhere, so nothing else depends on this number.
        public const int TickRate = 60;
        public const float TickDt = 1f / TickRate;
        /// <summary>How long gameplay events remain in snapshots (0.5 s: survives 15 lost 30 Hz snapshots).</summary>
        public const int EventRetentionTicks = TickRate / 2;
        public const int MaxEvents = 64;
        // Absorbs float drift when a duration is counted down tick by tick (far below one tick).
        const float Epsilon = 1e-4f;

        readonly List<Unit> units = new List<Unit>();
        readonly List<SimEvent> events = new List<SimEvent>();
        readonly NavPathfinder pathfinder = new NavPathfinder();
        uint nextEventId = 1;

        public IReadOnlyList<SimEvent> Events => events;
        public MapNavGrid Nav { get; set; }

        void EmitEvent(int unitId, SimEventKind kind, int abilityIndex = -1, DashEnd dashEnd = default, Vector2 position = default)
        {
            if (events.Count >= MaxEvents) events.RemoveAt(0);
            events.Add(new SimEvent(nextEventId++, Tick, unitId, kind, abilityIndex, dashEnd, position));
        }

        internal void RecordCastStart(Unit unit, int abilityIndex)
        {
            unit.LastCastAbility = abilityIndex;
            unit.LastCastTick = Tick;
            EmitEvent(unit.Id, SimEventKind.CastStart, abilityIndex);
        }

        internal void RecordCastExecute(Unit unit, int abilityIndex)
        {
            unit.LastExecuteAbility = abilityIndex;
            unit.LastExecuteTick = Tick;
            EmitEvent(unit.Id, SimEventKind.CastExecute, abilityIndex);
        }

        internal void RecordDashEnd(Unit unit, int abilityIndex, DashEnd reason)
        {
            unit.LastDashAbility = abilityIndex;
            unit.LastDashEnd = reason;
            unit.LastDashEndTick = Tick;
            EmitEvent(unit.Id, SimEventKind.DashEnd, abilityIndex, reason);
        }

        internal void RecordParry(Unit unit)
        {
            unit.LastParriedTick = Tick;
            EmitEvent(unit.Id, SimEventKind.Parry);
        }

        internal void RecordBlink(Unit unit, Vector2 from)
        {
            unit.LastBlinkFrom = from;
            unit.LastBlinkTick = Tick;
            EmitEvent(unit.Id, SimEventKind.Blink, position: from);
        }

        public Simulation(bool isAuthority = true, MapNavGrid nav = null)
        {
            IsAuthority = isAuthority;
            Nav = nav;
        }

        internal Vector2 ClampBlink(Vector2 from, Vector2 desired) =>
            Nav != null && Nav.IsLoaded ? Nav.ClampBlink(from, desired) : desired;

        public void GetArenaBounds(Vector2 referencePos, out Vector2 min, out Vector2 max)
        {
            if (Nav != null && Nav.IsLoaded)
            {
                byte zone = Nav.ZoneId(referencePos.X, referencePos.Y);
                if (zone == MapNavGrid.ZoneOutside) zone = MapNavGrid.ZoneArena;
                if (Nav.TryGetZoneWalkBounds(zone, out min, out max)) return;
            }
            min = new Vector2(-ZenitsuCombo.ArenaHalfSize);
            max = new Vector2(ZenitsuCombo.ArenaHalfSize);
        }

        /// <summary>False on a client mirror: it predicts motion but never decides damage or modifiers.</summary>
        public bool IsAuthority { get; }
        public long Tick { get; private set; }

        /// <summary>
        /// Lua CustomCooldown.SetWtfEnabled (test panel "wtf"): no cooldown starts, and turning it on
        /// ends every running one. In snapshots, so clients predict the same.
        /// </summary>
        public bool Wtf
        {
            get => wtf;
            set
            {
                wtf = value;
                if (wtf) foreach (var u in units) foreach (var a in u.abilities) a.CooldownRemaining = 0f;
            }
        }
        bool wtf;
        public IReadOnlyList<Unit> Units => units;

        public Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed, string loadout = null)
        {
            var unit = new Unit(units.Count, team, position, maxHealth, moveSpeed, loadout);
            units.Add(unit);
            Loadouts.Apply(unit);
            return unit;
        }

        public Unit GetUnit(int id) => id >= 0 && id < units.Count ? units[id] : null;

        // Entry point for player input, local or from the network.
        public bool Apply(Unit unit, Order order)
        {
            if (!IsFinite(order.Point) || !float.IsFinite(order.Angle)) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].BlocksOrder(unit, order)) return false;
            switch (order.Kind)
            {
                case OrderKind.Move:
                    return TryBufferOrder(unit, order) || IssueMove(unit, order.Point);
                case OrderKind.AttackMove:
                    return TryBufferOrder(unit, order) || IssueAttackMove(unit, order.Point);
                case OrderKind.Cast:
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
            float h = 0f;
            for (int i = 0; i < units.Count; i++)
            {
                var owner = units[i];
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
            // Created by ChatGPT/Codex: Dota F cancels on ordinary movement orders and refunds gathered charge.
            ZenitsuF.Of(unit)?.CancelCharge(this, unit);
            // Created by ChatGPT/Codex: book W releases movement on the next order.
            CancelBookW(unit);
            // shortcut: orders during a cast or dash are dropped; add the source's two-slot order buffer when a hero needs it.
            if (!CanAct(unit)) return false;
            if (Nav != null && Nav.IsLoaded)
            {
                if (unit.MoveTarget is Vector2 curTarget && unit.moveWaypoints.Count > 0)
                {
                    byte zone = Nav.ZoneId(unit.Position.X, unit.Position.Y);
                    if (zone == MapNavGrid.ZoneOutside)
                    {
                        var free = Nav.NearestFree(unit.Position, MapNavGrid.ZoneOutside);
                        zone = Nav.ZoneId(free.X, free.Y);
                    }
                    var clampedStart = Nav.NearestFree(unit.Position, zone);
                    ushort startComp = Nav.ComponentId(clampedStart.X, clampedStart.Y);
                    var clampedGoal = startComp != 0
                        ? Nav.NearestFreeInComponent(point, startComp, zone)
                        : Nav.NearestFree(point, zone);
                    var currentFinalGoal = unit.moveWaypoints[unit.moveWaypoints.Count - 1];
                    if (Vector2.DistanceSquared(currentFinalGoal, clampedGoal) <= 16f * 16f
                        && Nav.LineFree(unit.Position, curTarget))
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
            if (!unit.HasAbility(ability) || ability.IsPassive || !ability.CanTarget(this, unit, target)) return false;
            // Created by ChatGPT/Codex: combo Q runs outside an ordinary cast without releasing the flight lock.
            if (ability is ZenitsuComboDash comboDash) return comboDash.Owner.TryDash(this, unit, target);
            if (ZenitsuCombo.Of(unit)?.Active == true || target.Unit?.IsComboProtected == true && target.Unit.Team != unit.Team) return false;
            // Created by ChatGPT/Codex: route actions execute without replacing F's ongoing cast.
            if (ability is ZenitsuRouteOrder route) return route.Owner.RouteOrder(this, unit, route.IsRelease, target.Point);
            ZenitsuF.Of(unit)?.CancelCharge(this, unit);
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
            if (!CanAct(unit) || !ability.IsReady || !ability.CanCast(this, unit)) return false;

            // Lua modifier_custom_invisible: starting any cast breaks invisibility.
            unit.modifiers.RemoveAll(m => m is InvisibleModifier);
            unit.MoveTarget = null;
            // WC3 staging: the facing freezes at cast start (SetUnitFacing to itself). Dota's Stop() keeps an
            // unfinished move turn going, an engine side effect the addon itself works around for book W.
            unit.FacingGoal = unit.Facing;
            RecordCastStart(unit, unit.abilities.IndexOf(ability));
            float castTime = ability.CastTimeFor(unit);
            // Created by ChatGPT/Codex: register before reactions so a counter can interrupt the new cast.
            unit.Casting = ability;
            unit.CastTarget = target;
            unit.CastRemaining = castTime;
            // Created by ChatGPT/Codex: W with full reserve only sends its release event.
            if (!(ability is ZenitsuW && ZenitsuD.Of(unit)?.StoredCharge >= castTime)) NotifyCastStarted(unit);
            // Created by ChatGPT/Codex: ordinary instant casts still execute after start listeners, as CustomCastAbility does.
            if (!unit.IsAlive || (castTime > 0f && unit.IsStunned) || unit.Casting != ability)
            {
                if (unit.Casting == ability)
                {
                    unit.Casting = null;
                    ability.CooldownRemaining = Wtf ? 0f : ability.Cooldown;
                    ability.OnCastInterrupted(this, unit);
                }
                return true;
            }
            ability.OnCastStart(this, unit);
            if (castTime <= 0f)
            {
                unit.Casting = null;
                Complete(unit, ability, target);
                return true;
            }
            return true;
        }

        /// <summary>
        /// Lua DOTA_UNIT_ORDER_ATTACK_MOVE: a unit under Ikki's Combat Boost blinks toward the point
        /// (AbilityOrderBuffer late consumer); otherwise a move, as there are no auto-attacks yet.
        /// </summary>
        // shortcut: no auto-attacks: attack-move is a plain move unless something consumes it.
        public bool IssueAttackMove(Unit unit, Vector2 point)
        {
            // Created by ChatGPT/Codex: cancellation happens before Combat Boost can consume the order.
            CancelBookW(unit);
            if (CanAct(unit) && CombatBoostModifier.Of(unit) is CombatBoostModifier boost && boost.TryBlink(this, point)) return true;
            return IssueMove(unit, point);
        }


        /// <summary>
        /// Lua ScaledModifier:ApplyKnockback without lift: pushes <paramref name="target"/> along
        /// <paramref name="direction"/> by <paramref name="distance"/> over <paramref name="duration"/>
        /// seconds of <paramref name="caster"/>'s clock. Replaces a running knockback; a dash goes on
        /// (Lua modifier_scaled_knockback leaves DashManager alone).
        /// </summary>
        public void ApplyKnockback(Unit target, Unit caster, Vector2 direction, float distance, float duration)
        {
            if (!IsAuthority || !target.IsAlive || duration <= 0f) return;
            // Created by ChatGPT/Codex: the charge window anchors motion before full protection begins.
            if (ZenitsuCombo.Of(target)?.Active == true) return;
            // Created by ChatGPT/Codex: the airborne modifier owns motion until it ends or a teleport/dash replaces it.
            if (ZenitsuR.BlocksKnockback(this, target)) return;
            // Created by ChatGPT/Codex: the newest motion owns the target.
            DisplaceUnit(target);
            if (direction.LengthSquared() < 1e-12f) direction = target.Facing;
            direction = Vector2.Normalize(direction);
            target.Knockback = new KnockbackState(target.Position, target.Position + direction * Math.Max(0f, distance), duration, caster?.Id ?? target.Id);
        }

        /// <summary>
        /// Lua CustomDefense:Apply: replaces the target's defense with a new one. A parry calls
        /// <paramref name="source"/>.OnDefenseParried (Lua on_parry) when the source is the target's own ability.
        /// </summary>
        public DefenseModifier ApplyDefense(Unit target, Unit caster, int level, float duration, float angle, ParryKind parry, Ability source = null)
        {
            if (!IsAuthority || !target.IsAlive || duration <= 0f || level <= 0 || !(angle > 0f && angle <= 360f)) return null;
            target.modifiers.RemoveAll(m => m is DefenseModifier);
            var d = new DefenseModifier { Parent = target, Caster = caster, Remaining = duration, Level = Math.Min(level, 6), Angle = angle, Parry = parry, SourceAbility = source == null ? -1 : target.abilities.IndexOf(source) };
            target.modifiers.Add(d);
            return d;
        }

        /// <summary>
        /// Lua CustomDefense:ResolveHit for the regular slot: an attack of <paramref name="attackLevel"/>
        /// travelling along <paramref name="travel"/> meets the target's defense. Outside the arc or
        /// without a defense: NoDefense. Level at most the defense's: Blocked, or Parried with the
        /// surface <paramref name="normal"/> when the defense parries and the caller can bounce the
        /// attack. Stronger: Pierced, and the defense is gone. LVL 0 attacks ignore defenses.
        /// <paramref name="targetPosition"/>: where the attacker saw the target (lag compensation), else its position.
        /// </summary>
        public DefenseResult ResolveDefense(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, out Vector2 normal, Vector2? targetPosition = null)
        {
            normal = default;
            if (attackLevel <= 0) return DefenseResult.NoDefense;
            DefenseModifier d = null;
            foreach (var m in target.modifiers) if (m is DefenseModifier dm) { d = dm; break; }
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
                if (IsAuthority) target.modifiers.Remove(d);
                return DefenseResult.Pierced;
            }
            if (d.Parry == ParryKind.None || !canParry) return DefenseResult.Blocked;
            normal = d.Parry == ParryKind.Deflect
                ? DeflectNormal(travel, attackPosition - (targetPosition ?? target.Position), (Tick + target.Id) % 2 == 0)
                : d.Angle < 360f ? target.Facing : -travel;
            // The normal is taken first, so the callback may turn the target or end the defense.
            if (d.SourceAbility >= 0) target.abilities[d.SourceAbility].OnDefenseParried(this, target, travel);
            return DefenseResult.Parried;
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

        /// <summary>Lua CustomCast.Complete: finishes the unit's running cast now.</summary>
        public void CompleteCast(Unit unit)
        {
            var ability = unit.Casting;
            if (ability == null) return;
            unit.Casting = null;
            Complete(unit, ability, unit.CastTarget);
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

        /// <summary>Mirror-safe survivability check after a predicted hit (on authority, target.IsAlive is already updated).</summary>
        internal bool WouldSurvive(Unit target, float damage) =>
            IsAuthority ? target.IsAlive : target.IsAlive && target.Health > damage;

        /// <summary>Applies damage on authority; on the client mirror predicts whether the hit would deal damage without mutating HP.</summary>
        internal bool PredictDamageHit(Unit caster, Unit target, float amount)
        {
            if (IsAuthority) return ApplyDamage(caster, target, amount) > 0f;
            return target.IsAlive && amount > 0f && !(target.IsComboProtected && caster?.Team != target.Team);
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
        public T ApplyModifier<T>(Unit target, Unit caster, float duration) where T : Modifier, new()
        {
            if (!IsAuthority || !target.IsAlive || duration <= 0f) return null;
            // Created by ChatGPT/Codex: charge blocks stuns; launch and flight reject enemy effects.
            if (target.IsComboProtected && caster?.Team != target.Team) return null;
            var modifier = new T { Parent = target, Caster = caster, Remaining = duration };
            if (modifier.Stuns && ZenitsuCombo.Of(target)?.Active == true) return null;
            foreach (var m in target.modifiers)
            {
                if (m is T existing && existing.Caster == caster)
                {
                    existing.Remaining = Math.Max(existing.Remaining, duration);
                    return existing;
                }
            }
            target.modifiers.Add(modifier);
            // Created by ChatGPT/Codex: even a stun shorter than a tick removes the finisher lock.
            if (modifier.Stuns && ZenitsuD.Of(target) is ZenitsuD d && d.Finishing) d.CancelFinisher(target);
            // Created by ChatGPT/Codex: even a sub-tick external stun starts E's safe fall.
            if (modifier.Stuns) ZenitsuE.Of(target)?.InterruptFall(this, target);
            // Created by ChatGPT/Codex: even a sub-tick stun interrupts F's charge.
            if (modifier.Stuns) ZenitsuF.Of(target)?.CancelCharge(this, target);
            // Created by ChatGPT/Codex: even a sub-tick stun interrupts R between its dashes.
            if (modifier.Stuns) ZenitsuR.Of(target)?.Cancel(this, target);
            // Created by ChatGPT/Codex: even a sub-tick stun ends the dance's windup.
            if (modifier.Stuns) ZenitsuT.Of(target)?.Cancel(this, target);
            return modifier;
        }

        // Returns the damage actually dealt.
        public float ApplyDamage(Unit source, Unit target, float amount)
        {
            if (!IsAuthority || !target.IsAlive || amount <= 0f) return 0f;
            // Created by ChatGPT/Codex: Dota's combo invulnerability has no enemy piercing exception.
            if (target.IsComboProtected && source?.Team != target.Team) return 0f;
            float dealt = Math.Min(amount, target.Health);
            target.Health -= dealt;
            // Lua modifier_custom_invisible: dealing damage breaks invisibility.
            source?.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (!target.IsAlive) Kill(target);
            return dealt;
        }

        public IEnumerable<Unit> UnitsInRadius(Vector2 center, float radius)
        {
            float r2 = radius * radius;
            foreach (var u in units)
                if (u.IsAlive && Vector2.DistanceSquared(u.Position, center) <= r2)
                    yield return u;
        }

        public void Step()
        {
            Tick++;
            BeginDashTick();
            // Created by ChatGPT/Codex: check watched attacks after movement and before collisions.
            StepPassiveCooldowns();
            // Created by ChatGPT/Codex: delayed T hits keep the caster's ordinary clock, also after death.
            foreach (var unit in units) IkkiT.Of(unit)?.StepSecondHits(this, unit);
            // Created by ChatGPT/Codex: a launched victim keeps falling after its caster dies.
            foreach (var unit in units) if (!unit.IsAlive) ZenitsuR.Of(unit)?.Step(this, unit, TickDt * unit.TimeScale);
            foreach (var unit in units)
                if (unit.IsAlive) StepUnit(unit);
            StepProjectiles();
            CheckMovingAttacks();
            ResolveDashClashes();
            FinishDashes();
            // Created by ChatGPT/Codex: follow the final dash position after clashes and hits have resolved.
            foreach (var unit in units) ZenitsuE.Of(unit)?.FollowDrag(this, unit);
            projectiles.RemoveAll(p => p.Distance - p.Traveled <= 1e-6f || p.Elapsed >= p.Duration - Epsilon);
            int drop = 0;
            while (drop < events.Count && Tick - events[drop].Tick > EventRetentionTicks) drop++;
            if (drop > 0) events.RemoveRange(0, drop);
            RecordHistory();
        }

        void StepUnit(Unit unit)
        {
            // Every duration runs on the unit's own clock, so a time-scale change never makes it jump.
            float dt = TickDt * unit.TimeScale;

            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
            {
                var m = unit.modifiers[i];
                m.Remaining -= dt;
                if (m.Remaining <= Epsilon) unit.modifiers.RemoveAt(i);
            }
            foreach (var a in unit.abilities)
                if (!(a is IkkiD) && a.CooldownRemaining > 0f)
                    a.CooldownRemaining = a.CooldownRemaining - dt <= Epsilon ? 0f : a.CooldownRemaining - dt;
            if (unit.LockRemaining > 0f) unit.LockRemaining = unit.LockRemaining - dt <= Epsilon ? 0f : unit.LockRemaining - dt;
            // Created by ChatGPT/Codex: land before D bursts, also while the caster is stunned.
            ZenitsuE.Of(unit)?.StepAir(this, unit, dt);
            // Created by ChatGPT/Codex: Dota's release timer continues through stun; the dash then obeys stun normally.
            ZenitsuF.Of(unit)?.StepRelease(this, unit, dt);
            // Created by ChatGPT/Codex: R's lift and staged route use the caster's clock.
            ZenitsuR.Of(unit)?.Step(this, unit, dt);
            // Created by ChatGPT/Codex: T pulses and windups run on the caster's clock.
            ZenitsuT.Of(unit)?.Step(this, unit, dt);
            // Created by ChatGPT/Codex: launch, flight, charge pulses and lightning use the caster's clock.
            ZenitsuCombo.Of(unit)?.Step(this, unit, dt);
            // Created by ChatGPT/Codex: queued R toggles wait for casts and soft locks.
            IkkiR.Of(unit)?.Step(unit);
            // Created by ChatGPT/Codex: a miss keeps the frozen pose for 0.2 s even during its self-stun.
            IkkiFF.Of(unit)?.StepHold(unit, dt);

            // A knockback moves the unit even while stunned, on its caster's clock.
            bool knocked = unit.Knockback != null;
            if (knocked) StepKnockback(unit, unit.Knockback);

            if (unit.IsStunned)
            {
                // Source rule: a stun-interrupted cast still pays its full cooldown.
                if (unit.Casting is Ability cast)
                {
                    cast.CooldownRemaining = Wtf ? 0f : cast.Cooldown;
                    unit.Casting = null;
                    cast.OnCastInterrupted(this, unit);
                }
                unit.MoveTarget = null;
                // Created by ChatGPT/Codex: stun releases T's lock and removes its pre-strike slows.
                IkkiT.Of(unit)?.Cancel(this, unit);
                // Created by ChatGPT/Codex: an external stun ends a successful F-F hold; a miss keeps its short pose.
                if (IkkiFF.Of(unit) is IkkiFF ff && ff.Stage == BoostDashStage.Hold && ff.Hit) ff.Cancel(unit);
                // Created by ChatGPT/Codex: the mirror also cancels a finisher when it sees a stun.
                if (ZenitsuD.Of(unit) is ZenitsuD d && d.Finishing) d.CancelFinisher(unit);
                EndDash(unit, DashEnd.Stunned);
                return;
            }

            Turn(unit, dt);
            // Created by ChatGPT/Codex: a replayed buffered order starts on this tick without aging its cast twice.
            if (IkkiT.Of(unit)?.StepSequence(this, unit, dt) == true) return;
            // Created by ChatGPT/Codex: replay F-F's newest two orders once control is released.
            if (IkkiFF.Of(unit)?.StepOrders(this, unit) == true) return;
            // Created by ChatGPT/Codex: burst before replaying the latest order.
            if (ZenitsuD.Of(unit)?.StepFinisher(this, unit) == true) return;

            if (unit.Dash != null)
            {
                MoveDash(unit, unit.Dash, dt * unit.Dash.Clock.Advance(this));
                return;
            }

            if (unit.Casting != null)
            {
                unit.CastRemaining -= dt;
                if (unit.CastRemaining <= Epsilon)
                {
                    var ability = unit.Casting;
                    unit.Casting = null;
                    Complete(unit, ability, unit.CastTarget);
                }
                return;
            }

            // shortcut: units move while still turning; Dota waits until they face within ~11 degrees.
            if (!knocked && unit.MoveTarget.HasValue)
                StepMove(unit, dt);
        }

        void StepMove(Unit unit, float dt)
        {
            float budget = unit.CurrentMoveSpeed * dt;
            if (Nav == null || !Nav.IsLoaded)
            {
                var goal = unit.MoveTarget.Value;
                if (TryDirection(unit.Position, goal, out var dir, out _)) Face(unit, dir, instant: false);
                if (MoveToward(unit, goal, budget)) unit.MoveTarget = null;
                return;
            }

            while (budget > Epsilon && unit.MoveTarget is Vector2 goal)
            {
                if (!TryDirection(unit.Position, goal, out var dir, out double dist))
                {
                    AdvanceMoveWaypoint(unit);
                    continue;
                }
                Face(unit, dir, instant: false);
                bool arrived = dist <= budget;
                var desired = arrived ? goal : unit.Position + dir * budget;
                if (Nav.TraceSegment(unit.Position, desired, out var safe))
                {
                    unit.Position = desired;
                    budget -= (float)Math.Min(dist, budget);
                    if (arrived) AdvanceMoveWaypoint(unit);
                }
                else
                {
                    float moved = Vector2.Distance(unit.Position, safe);
                    unit.Position = safe;
                    if (unit.moveWaypoints.Count == 0 && TrySlideMove(unit, goal - unit.Position, budget - moved, out var slid))
                    {
                        unit.Position = slid;
                        break;
                    }
                    if (unit.moveWaypoints.Count > 0)
                    {
                        AdvanceMoveWaypoint(unit);
                        break;
                    }
                    if (moved <= 1e-4f) unit.MoveTarget = null;
                    break;
                }
            }
        }

        static void AdvanceMoveWaypoint(Unit unit)
        {
            if (unit.moveWaypoints.Count > 0)
            {
                var next = unit.moveWaypoints[0];
                unit.moveWaypoints.RemoveAt(0);
                unit.MoveTarget = next;
            }
            else
            {
                unit.MoveTarget = null;
            }
        }

        bool TrySlideMove(Unit unit, Vector2 remainingDelta, float stepBudget, out Vector2 slid)
        {
            if (stepBudget <= 1e-4f)
            {
                slid = unit.Position;
                return false;
            }
            if (MathF.Abs(remainingDelta.X) > 1e-4f)
            {
                var stepX = new Vector2(unit.Position.X + MathF.Sign(remainingDelta.X) * Math.Min(MathF.Abs(remainingDelta.X), stepBudget), unit.Position.Y);
                if (Nav.TraceSegment(unit.Position, stepX, out var safeX) || Vector2.DistanceSquared(unit.Position, safeX) > 1e-4f)
                {
                    slid = safeX;
                    return true;
                }
            }
            if (MathF.Abs(remainingDelta.Y) > 1e-4f)
            {
                var stepY = new Vector2(unit.Position.X, unit.Position.Y + MathF.Sign(remainingDelta.Y) * Math.Min(MathF.Abs(remainingDelta.Y), stepBudget));
                if (Nav.TraceSegment(unit.Position, stepY, out var safeY) || Vector2.DistanceSquared(unit.Position, safeY) > 1e-4f)
                {
                    slid = safeY;
                    return true;
                }
            }
            slid = unit.Position;
            return false;
        }

        void StepKnockback(Unit unit, KnockbackState k)
        {
            var owner = GetUnit(k.ClockOwnerId) ?? unit;
            k.Elapsed += TickDt * owner.TimeScale;
            float progress = Math.Min(1f, k.Elapsed / k.Duration);
            var desired = k.Start + (k.End - k.Start) * progress;
            if (Nav != null && Nav.IsLoaded && !Nav.TraceSegment(unit.Position, desired, out var safe))
            {
                unit.Position = safe;
                unit.Knockback = null;
                return;
            }
            unit.Position = desired;
            if (progress >= 1f - Epsilon) unit.Knockback = null;
        }

        // Returns true when the unit arrived.
        static bool MoveToward(Unit unit, Vector2 goal, float step)
        {
            if (!TryDirection(unit.Position, goal, out var dir, out double dist) || dist <= step)
            {
                unit.Position = goal;
                return true;
            }
            unit.Position += dir * step;
            return false;
        }

        internal static bool CanAct(Unit unit) =>
            unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.Dash == null && unit.LockRemaining <= 0f
                && ZenitsuCombo.Of(unit)?.Active != true;

        public static bool CanUnitAct(Unit unit) => unit != null && CanAct(unit);

        public bool IsSlotVisible(Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0 || abilityIndex >= unit.abilities.Count) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].HidesOtherSlots(unit, abilityIndex)) return false;
            return true;
        }

        public int QueuedCountForSlot(Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0) return 0;
            int total = 0;
            for (int i = 0; i < unit.abilities.Count; i++)
                total += unit.abilities[i].QueuedOrderCount(unit, abilityIndex);
            return total;
        }

        public bool TryGetResourceBar(Unit unit, out ResourceBarState state)
        {
            state = default;
            if (unit == null) return false;
            for (int i = unit.abilities.Count - 1; i >= 0; i--)
                if (unit.abilities[i].TryGetResourceBar(unit, out state)) return true;
            return false;
        }

        public void RestoreTrainingUnits()
        {
            if (!IsAuthority) return;
            projectiles.Clear();
            foreach (var u in units)
            {
                if (u.Loadout == null) continue;
                u.Health = u.MaxHealth;
                u.modifiers.Clear();
                u.Casting = null;
                u.MoveTarget = null;
                u.Dash = null;
                u.Knockback = null;
                u.LockRemaining = 0f;
                foreach (var a in u.abilities)
                {
                    a.CooldownRemaining = 0f;
                    a.ResetSnapshotState();
                }
            }
        }

        internal static bool IsFinite(Vector2 v) =>
            !float.IsNaN(v.X) && !float.IsInfinity(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.Y);

        void Complete(Unit caster, Ability ability, CastTarget target)
        {
            ability.CooldownRemaining = Wtf ? 0f : ability.Cooldown;
            // Created by ChatGPT/Codex: W release can trigger a counter, just like the start of its charge.
            if (ability is ZenitsuW)
            {
                NotifyCastStarted(caster);
                if (!caster.IsAlive || caster.IsStunned)
                {
                    ability.OnCastInterrupted(this, caster);
                    return;
                }
            }
            RecordCastExecute(caster, caster.abilities.IndexOf(ability));
            ability.Execute(this, caster, target);
        }

        void Kill(Unit unit)
        {
            for (int i = 0; i < unit.abilities.Count; i++) unit.abilities[i].OnOwnerKilled(this, unit);
            DisplaceUnit(unit);
            if (unit.Casting is ZenitsuChargedDash charge) charge.OnCastInterrupted(this, unit);
            // shortcut: every projectile dies with its source (Lua ikki_e OnOwnerDied); let an ability opt out when one must outlive its caster.
            projectiles.RemoveAll(p => p.SourceId == unit.Id);
            unit.modifiers.Clear();
            unit.Casting = null;
            unit.MoveTarget = null;
            unit.Dash = null;
            unit.Knockback = null;
            unit.LockRemaining = 0f;
        }

        // Created by ChatGPT/Codex.
        void CancelBookW(Unit unit)
        {
            if (IkkiBookDash.IsBackward(unit)) EndDash(unit, DashEnd.Interrupted);
        }
    }

    public enum DefenseResult : byte { NoDefense, Blocked, Parried, Pierced }
}
