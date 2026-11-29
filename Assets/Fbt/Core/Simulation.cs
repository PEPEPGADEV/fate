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
        public bool Paused { get; set; }
        public sbyte PauseTeam { get; set; } = -1;
        public TrainingDummyState Dummy { get; } = new TrainingDummyState();

        void EmitEvent(int unitId, SimEventKind kind, int abilityIndex = -1, DashEnd dashEnd = default, Vector2 position = default, int secondaryId = -1)
        {
            if (events.Count >= MaxEvents) events.RemoveAt(0);
            events.Add(new SimEvent(nextEventId++, Tick, unitId, kind, abilityIndex, dashEnd, position, secondaryId));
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
        /// <summary>Product of all active global time-slow factors (e.g. Ikki G combo), clamped to >= 0.0001.</summary>
        public float GlobalTimeScale { get; private set; } = 1f;

        /// <summary>Recomputes <see cref="GlobalTimeScale"/> and each unit's effective <see cref="Unit.TimeScale"/>.</summary>
        internal void SyncTimeScales()
        {
            float global = 1f;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive) continue;
                var slow = IkkiComboTimeSlowModifier.Of(u);
                if (slow != null) global *= slow.GlobalFactor;
            }
            GlobalTimeScale = Math.Max(0.0001f, global);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                var slow = u.IsAlive ? IkkiComboTimeSlowModifier.Of(u) : null;
                u.SetEffectiveTimeScale(slow != null ? slow.PinnedScale : u.BaseTimeScale * GlobalTimeScale);
            }
        }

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
                if (wtf)
                    foreach (var u in units)
                    {
                        foreach (var a in u.abilities)
                            if (!(a is ManaRestoreAbility)) a.CooldownRemaining = 0f;
                        ResetOncePerRound(u);
                        for (int s = 0; s < u.inventory.Length; s++)
                            if (!u.inventory[s].IsEmpty) u.inventory[s].CooldownRemaining = 0f;
                    }
            }
        }
        bool wtf;
        public IReadOnlyList<Unit> Units => units;

        public static int BoostCombatLevel(Unit caster, int level) =>
            level >= 1 && level <= 5 && caster != null && caster.CombatLevelBonus != 0
                ? Math.Clamp(level + caster.CombatLevelBonus, 1, 5)
                : level;

        public Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed, string loadout = null)
        {
            var unit = new Unit(units.Count, team, position, maxHealth, moveSpeed, loadout);
            units.Add(unit);
            Loadouts.Apply(unit);
            return unit;
        }

        public Unit GetUnit(int id) => id >= 0 && id < units.Count ? units[id] : null;


        public void Step()
        {
            if (Paused) return;
            Tick++;
            SyncTimeScales();
            BeginDashTick();
            BeginProjectileTick();
            // Created by ChatGPT/Codex: check watched attacks after movement and before collisions.
            StepPassiveCooldowns();
            StepItemCooldowns();
            // Created by ChatGPT/Codex: delayed T hits keep the caster's ordinary clock, also after death.
            for (int i = 0; i < units.Count; i++) IkkiT.Of(units[i])?.StepSecondHits(this, units[i]);
            // Created by ChatGPT/Codex: a launched victim keeps falling after its caster dies; Dante's Clock ticks while dead.
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!unit.IsAlive)
                {
                    ZenitsuR.Of(unit)?.Step(this, unit, TickDt * unit.TimeScale);
                    StepDeadDanteClock(unit);
                }
            }
            int activeCount = units.Count;
            for (int i = 0; i < activeCount; i++)
                if (units[i].IsAlive) StepUnit(units[i]);
            StepProjectiles();
            CheckMovingAttacks();
            ResolveAttackClashes();
            FinishProjectiles();
            FinishDashes();
            // Created by ChatGPT/Codex: follow the final dash position after clashes and hits have resolved.
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                ZenitsuE.Of(unit)?.FollowDrag(this, unit);
                if (unit.Kind == UnitKind.Master)
                    for (int a = 0; a < unit.abilities.Count; a++)
                        unit.abilities[a].FollowMasterMotion(this, unit);
            }
            int drop = 0;
            while (drop < events.Count && Tick - events[drop].Tick > EventRetentionTicks) drop++;
            if (drop > 0) events.RemoveRange(0, drop);
            StepRound();
            if (IsAuthority && Dummy.Enabled) Dummy.Step(this);
            RecordHistory();
        }

        void StepItemCooldowns()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                float dt = TickDt * u.TimeScale;
                for (int s = 0; s < u.inventory.Length; s++)
                {
                    if (u.inventory[s].IsEmpty || u.inventory[s].CooldownRemaining <= 0f) continue;
                    u.inventory[s].CooldownRemaining = u.inventory[s].CooldownRemaining - dt <= Epsilon
                        ? 0f
                        : u.inventory[s].CooldownRemaining - dt;
                }
            }
        }

        void StepUnit(Unit unit)
        {
            // Every duration runs on the unit's own clock, so a time-scale change never makes it jump.
            float dt = TickDt * unit.TimeScale;

            bool removeBoost = false, syncTime = false;
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
            {
                var m = unit.modifiers[i];
                if (m.InfiniteDuration) continue;
                if (m is ReactionCharmModifier charm && charm.Triggered)
                {
                    charm.TriggerDelayRemaining -= TickDt;
                    if (charm.TriggerDelayRemaining <= Epsilon)
                    {
                        unit.modifiers.RemoveAt(i);
                        ExecuteReactionCharm(unit, charm);
                    }
                    continue;
                }
                m.Remaining -= dt;
                if (m is IkkiComboTimeSlowModifier timeSlow)
                {
                    if (m.Remaining <= Epsilon)
                    {
                        timeSlow.SpendHealthThrough(this, timeSlow.TotalDuration);
                        unit.modifiers.RemoveAt(i);
                        removeBoost = true;
                        syncTime = true;
                    }
                    else timeSlow.StepHealthLoss(this, dt);
                    continue;
                }
                if (m is VanishStepModifier vanish && m.Remaining <= Epsilon)
                {
                    if (!vanish.Hidden)
                    {
                        ActivateVanishHide(unit, vanish);
                    }
                    else
                    {
                        unit.modifiers.RemoveAt(i);
                    }
                    continue;
                }
                if (m is DanteClockModifier dante && m.Remaining <= Epsilon)
                {
                    unit.modifiers.RemoveAt(i);
                    FinishDanteClock(unit, dante);
                    continue;
                }
                if (m is WardModifier && m.Remaining <= Epsilon)
                {
                    unit.modifiers.RemoveAt(i);
                    if (IsAuthority) unit.Health = 0f;
                    continue;
                }
                if (m.Remaining <= Epsilon) unit.modifiers.RemoveAt(i);
            }
            if (removeBoost) unit.modifiers.RemoveAll(x => x is CombatBoostModifier);
            if (syncTime) SyncTimeScales();
            if (!unit.IsAlive) return;
            float cdDt = unit.Kind == UnitKind.Master
                ? TickDt * (GetHero(unit)?.TimeScale ?? unit.TimeScale)
                : dt;
            foreach (var a in unit.abilities)
                if (!(a is IkkiD) && !(a is ManaRestoreAbility) && a.CooldownRemaining > 0f)
                    a.CooldownRemaining = a.CooldownRemaining - cdDt <= Epsilon ? 0f : a.CooldownRemaining - cdDt;
            if (unit.LockRemaining > 0f) unit.LockRemaining = unit.LockRemaining - dt <= Epsilon ? 0f : unit.LockRemaining - dt;
            LenJuggleModifier.Of(unit)?.Step(this, unit);
            if (unit.Kind == UnitKind.Master)
            {
                for (int i = 0; i < unit.abilities.Count; i++)
                    unit.abilities[i].StepMaster(this, unit, dt, cdDt);
            }
            else if (unit.Kind == UnitKind.Summon)
            {
                StrashilkaMineAbility.Of(unit)?.Step(this, unit, dt);
                StrashilkaHunterAbility.Of(unit)?.Step(this, unit, dt);
            }
            else if (unit.Kind == UnitKind.Hero && unit.WardAttackCooldown > 0f)
            {
                unit.WardAttackCooldown = unit.WardAttackCooldown - dt <= Epsilon ? 0f : unit.WardAttackCooldown - dt;
            }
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
            IkkiCombo.Of(unit)?.Step(this, unit, dt);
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
                    if (!(cast is MasterCastAbility))
                        cast.CooldownRemaining = Wtf ? 0f : cast is MasterAbilityBase mb ? mb.EffectiveCooldown(unit) : cast.Cooldown;
                    unit.Casting = null;
                    cast.OnCastInterrupted(this, unit);
                }
                unit.MoveTarget = null;
                unit.AttackWardId = -1;
                unit.AttackSwingRemaining = 0f;
                // Created by ChatGPT/Codex: stun releases T's lock and removes its pre-strike slows.
                IkkiT.Of(unit)?.Cancel(this, unit);
                // Created by ChatGPT/Codex: an external stun ends a successful F-F hold; a miss keeps its short pose.
                if (IkkiFF.Of(unit) is IkkiFF ff && ff.Stage == BoostDashStage.Hold && ff.Hit) ff.Cancel(unit);
                // Created by ChatGPT/Codex: the mirror also cancels a finisher when it sees a stun.
                if (ZenitsuD.Of(unit) is ZenitsuD d && d.Finishing) d.CancelFinisher(unit);
                EndDash(unit, DashEnd.Stunned);
                return;
            }

            if (unit.Kind == UnitKind.Master && unit.MasterState != MasterState.Active) return;

            if (!unit.MasterCastFacingLocked) Turn(unit, dt);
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
                float castDt = (unit.Casting is ZenitsuChargedDash || unit.Casting is ZenitsuF)
                    ? dt * unit.ResourceGainMultiplier
                    : dt;
                unit.CastRemaining -= castDt;
                if (unit.CastRemaining <= Epsilon)
                {
                    var ability = unit.Casting;
                    unit.Casting = null;
                    Complete(unit, ability, unit.CastTarget);
                }
                return;
            }

            if (unit.Kind == UnitKind.Hero && unit.AttackWardId >= 0 && StepWardAttack(unit, dt))
                return;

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
                && VanishStepModifier.Of(unit) == null && ZenitsuCombo.Of(unit)?.Active != true;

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
            Dummy.ResetCombo();
            foreach (var u in units)
            {
                if (u.Loadout == null) continue;
                u.modifiers.Clear();
                u.Casting = null;
                u.MoveTarget = null;
                u.Dash = null;
                u.Knockback = null;
                u.LockRemaining = 0f;
                u.BaseTimeScale = 1f;
                u.LastDamagedTick = -1;
                if (u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy || u.Kind == UnitKind.Ward)
                {
                    u.Health = 0f;
                    foreach (var a in u.abilities) { a.CooldownRemaining = 0f; a.ResetSnapshotState(); }
                    continue;
                }
                u.AttackWardId = -1;
                u.WardAttackCooldown = 0f;
                u.AttackSwingRemaining = 0f;
                u.LastAttackTick = -1;
                u.RoundRevivePending = false;
                u.Health = u.MaxHealth;
                if (u.Kind == UnitKind.Master)
                {
                    var hold = MasterCoreAbility.Of(u)?.HoldingPosition ?? u.Position;
                    u.MasterState = MasterState.Parked;
                    u.MasterIsLenCat = false;
                    u.MasterCastFacingLocked = false;
                    u.MasterMana = u.MasterMaxMana;
                    foreach (var a in u.abilities)
                    {
                        a.CooldownRemaining = a is ManaRestoreAbility ? a.Cooldown : 0f;
                        a.ResetSnapshotState();
                    }
                    if (MasterCoreAbility.Of(u) is MasterCoreAbility core) core.HoldingPosition = hold;
                    MasterCore.SnapUnit(this, u, hold);
                    continue;
                }
                foreach (var a in u.abilities)
                {
                    a.CooldownRemaining = 0f;
                    a.ResetSnapshotState();
                }
                ResetOncePerRound(u);
                for (int s = 0; s < u.inventory.Length; s++)
                    if (!u.inventory[s].IsEmpty) u.inventory[s].CooldownRemaining = 0f;
            }
            SyncTimeScales();
        }

        internal static bool IsFinite(Vector2 v) =>
            !float.IsNaN(v.X) && !float.IsInfinity(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.Y);

        void Complete(Unit caster, Ability ability, CastTarget target)
        {
            if (!(ability is MasterAbilityBase))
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
            for (int i = 0; i < projectiles.Count; )
            {
                var p = projectiles[i];
                if (p.SourceId == unit.Id && p.Params.DieWithSource)
                {
                    projectiles.RemoveAt(i);
                    NotifyProjectileFinish(p, ProjectileEnd.SourceLost);
                }
                else i++;
            }
            unit.modifiers.RemoveAll(m => !m.SurvivesDeath);
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.Casting = null;
            unit.MoveTarget = null;
            unit.Dash = null;
            unit.Knockback = null;
            unit.LockRemaining = 0f;
            SyncTimeScales();
            if (IsRoundHero(unit))
            {
                unit.Deaths = (ushort)Math.Min(ushort.MaxValue, unit.Deaths + 1);
                var rawKiller = GetUnit(unit.LastDamageSourceHeroId);
                var killer = rawKiller != null && IsRoundHero(rawKiller) && rawKiller.Team != unit.Team ? rawKiller : null;
                if (killer != null)
                    killer.Kills = (ushort)Math.Min(ushort.MaxValue, killer.Kills + 1);
                EmitEvent(unit.Id, SimEventKind.HeroKilled, killer != null ? unit.LastDamageAbilityCode : -1,
                    secondaryId: killer != null ? killer.Id : -1);
                unit.LastDamageSourceHeroId = -1;
                unit.LastDamageAbilityCode = -1;
            }
            NotifyRoundHeroKilled(unit);
        }

        // Created by ChatGPT/Codex.
        void CancelBookW(Unit unit)
        {
            if (IkkiBookDash.IsBackward(unit)) EndDash(unit, DashEnd.Interrupted);
        }
    }

    public enum DefenseResult : byte { NoDefense, Blocked, Parried, Pierced }
}
