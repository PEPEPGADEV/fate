using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RicardoFStage : byte
    {
        None = 0,
        Guard = 1,
        CounterDash = 2,
        CounterRecovery = 3,
    }

    /// <summary>
    /// Ricardo F (ricardo_f — Iron Stance / «Железная стойка»): LVL 2 counter guard.
    /// Intercepting non-DoT enemy hero damage puts F on cooldown, grants a missing-HP barrier, self-dispels debuffs,
    /// and counters based on current Vengeance stacks: 0–4 stacks executes a direct counter-dash punch; 5–9 stacks
    /// procs a free E («Береги спину»); 10 stacks procs a free in-place T («Мои купоны на стрижку!!»), halting
    /// interruptible non-combo enemy dashes instead of teleporting Ricardo. Countering a marked attacker consumes
    /// their mark and extends counter stun.
    /// </summary>
    public sealed class RicardoF : Ability
    {
        public const string Name = "ricardo_f";

        public const int CueGuardStart = 1;
        public const int CueCounterE = 2;
        public const int CueCounterT = 3;
        public const int CueMarkReset = 4;
        public const int CueCounterTrigger = 5;
        public const int CueCounterHitBase = 100;
        public const float CounterEBaseStun = 0.40f;
        public const float DefaultCounterMinDamage = 75f;

        public int CombatLevel { get; set; } = 2;
        public float GuardDuration { get; private set; } = 1.50f;
        public float BarrierMissingHpPct { get; private set; } = 18f;
        public float BarrierMinAmount { get; private set; } = 140f;
        public float BarrierDuration { get; private set; } = 3.0f;
        public float CounterMinDamage { get; private set; } = DefaultCounterMinDamage;
        public float CounterMaxRange { get; private set; } = 950f;
        public float CounterDashSpeed { get; private set; } = 1850f;
        public float CounterDashMaxDuration { get; private set; } = 0.50f;
        public float CounterContactDistance { get; private set; } = 105f;
        public float CounterDamageMultiplier { get; private set; } = 0.78f;
        public float CounterEDamageScale { get; private set; } = 0.75f;
        public float CounterStun { get; private set; } = 0.25f;
        public float MarkBonusStun { get; private set; } = 0.55f;
        public float CounterRecovery { get; private set; } = 0.30f;

        public RicardoFStage Stage { get; private set; }
        public int TargetUnitId { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public float StageDuration { get; private set; }
        public float CounterExtraStun { get; private set; }
        public bool CounterHadMark { get; private set; }
        long counterBlockTick = -1;

        public bool Active => Stage != RicardoFStage.None;
        public bool Guarding => Stage == RicardoFStage.Guard;
        internal bool IsCounterLocking(int unitId) => Stage == RicardoFStage.CounterDash && TargetUnitId == unitId;

        public static RicardoF Of(Unit unit) => unit?.FindAbility<RicardoF>();

        public static RicardoF FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RicardoF
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0.02f, Kv1.Float(v, "custom_cast_time", 0.05f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 30.0f)),
                GuardDuration = Math.Max(0.3f, Kv1.Float(v, "guard_duration", 1.50f)),
                BarrierMissingHpPct = Math.Clamp(Kv1.Float(v, "barrier_missing_hp_pct", 18f), 0f, 80f),
                BarrierMinAmount = Math.Max(0f, Kv1.Float(v, "barrier_min_amount", 140f)),
                BarrierDuration = Math.Max(0.5f, Kv1.Float(v, "barrier_duration", 3.0f)),
                CounterMinDamage = Math.Max(0f, Kv1.Float(v, "counter_min_damage", DefaultCounterMinDamage)),
                CounterMaxRange = Math.Max(200f, Kv1.Float(v, "counter_max_range", 950f)),
                CounterDashSpeed = Math.Max(500f, Kv1.Float(v, "counter_dash_speed", 1850f)),
                CounterDashMaxDuration = Math.Max(0.15f, Kv1.Float(v, "counter_dash_max_duration", 0.50f)),
                CounterContactDistance = Math.Max(50f, Kv1.Float(v, "counter_contact_distance", 105f)),
                CounterDamageMultiplier = Math.Max(0f, Kv1.Float(v, "counter_damage_multiplier", 0.78f)),
                CounterEDamageScale = Math.Clamp(Kv1.Float(v, "counter_e_damage_scale", 0.75f), 0f, 2f),
                CounterStun = Math.Max(0f, Kv1.Float(v, "counter_stun", 0.25f)),
                MarkBonusStun = Math.Max(0f, Kv1.Float(v, "mark_bonus_stun", 0.55f)),
                CounterRecovery = Math.Max(0.05f, Kv1.Float(v, "counter_recovery", 0.30f)),
            };
        }

        public static int EncodeCounterHitCue(int victimUnitId) => CueCounterHitBase + (victimUnitId & 63);

        public static bool TryDecodeCounterHitCue(int secondaryId, out int victimUnitId)
        {
            if (secondaryId >= CueCounterHitBase && secondaryId < CueCounterHitBase + 64)
            {
                victimUnitId = secondaryId - CueCounterHitBase;
                return true;
            }
            victimUnitId = -1;
            return false;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CounterMaxRange;
        public override bool IsCounterAbility(Unit caster) => true;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == RicardoFStage.Guard && StageDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StageDuration - Elapsed);
                return Math.Clamp(remainingSeconds / StageDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active && !(Stage == RicardoFStage.Guard && order.Kind == OrderKind.Stop);
        internal override bool IsComboProtectedActive(Unit caster) => Stage == RicardoFStage.CounterDash;
        internal override bool GrantsFreePathingActive(Unit caster) => Stage == RicardoFStage.CounterDash;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            target != null && IsCounterLocking(target.Id) && RicardoGrabHoldModifier.Of(target, owner) != null;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner) =>
            sim != null && counterBlockTick == sim.Tick;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            sim != null && counterBlockTick == sim.Tick;

        internal override bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float amount) =>
            CanCounterSource(sim, owner, source, amount);

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (!CanCounterSource(sim, owner, source, amount)) return false;
            var attackerHero = source.Kind == UnitKind.Hero ? source : sim.GetHero(source);
            if (attackerHero == null || !attackerHero.IsAlive) return false;

            counterBlockTick = sim.Tick;

            ExecuteCounter(sim, owner, attackerHero);
            if (!sim.Wtf && CooldownRemaining <= 1e-4f)
                CooldownRemaining = EffectiveCooldown(owner);
            return true;
        }

        bool MeetsCounterDamageThreshold(float amount) =>
            CounterMinDamage > 0f ? amount >= CounterMinDamage - 1e-4f : amount > 0f;

        /// <summary>Invoked by Red talent "The Family" («БРАТАААН!») when protecting an ally at 10 stacks.</summary>
        internal void TriggerFreeCounterFromFamily(Simulation sim, Unit caster, Unit attacker, float receivedDamage)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsStunned || caster.IsSilenced || attacker == null) return;
            if (!MeetsCounterDamageThreshold(receivedDamage) || sim.activeDamageSource == DamageSourceKind.DamageOverTime) return;
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetHero(attacker);
            if (attackerHero == null || !attackerHero.IsAlive || attackerHero.Team == caster.Team) return;
            if (!sim.CanHitEnemy(caster, attackerHero, isDirect: true)) return;
            if (Vector2.DistanceSquared(caster.Position, attackerHero.Position) > CounterMaxRange * CounterMaxRange) return;

            counterBlockTick = sim.Tick;

            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            ExecuteCounter(sim, caster, attackerHero);
        }

        void ExecuteCounter(Simulation sim, Unit caster, Unit attackerHero)
        {
            if (sim.IsAuthority)
            {
                sim.Dispel(caster, strong: false, buffs: false, debuffs: true);
                GrantCounterBarrier(sim, caster);
            }

            Stage = RicardoFStage.None;
            TargetUnitId = -1;
            Elapsed = 0f;
            StageDuration = 0f;
            CounterExtraStun = 0f;
            CounterHadMark = false;
            caster.MoveTarget = null;
            caster.Knockback = null;

            if (!sim.CanHitEnemy(caster, attackerHero, isDirect: true))
                return;

            var d = RicardoD.Of(caster);
            int stacks = d?.Stacks ?? 0;
            bool targetHadMark = d != null && d.HasMark(caster, attackerHero);
            int selfIdx = caster.abilities.IndexOf(this);
            var t = stacks >= 10 ? RicardoT.Of(caster) : null;
            var e = t == null && stacks >= 5 ? RicardoE.Of(caster) : null;

            int counterLevel = Simulation.BoostCombatLevel(caster,
                t != null ? t.CombatLevel : (e != null ? e.CombatLevel : CombatLevel), out int clampDelta);
            bool isUnitTargeted = t == null;
            float maxLockRange = t != null ? t.AoeRadius : float.PositiveInfinity;
            float lockDuration = t != null ? RicardoT.CounterSlamDelay + 0.10f : 1.50f;

            // Halt any interruptible non-combo dash at contact and lock interruptible attackers until
            // the counter follow-up lands, without overriding combos, stun-immune skills, or blocking shields.
            bool lockedTarget = sim.IsAuthority
                && ApplyCounterLock(sim, caster, attackerHero, lockDuration, counterLevel, clampDelta, isUnitTargeted, maxLockRange);

            if (Simulation.TryDirection(caster.Position, attackerHero.Position, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);

            bool inReachForMark = t == null || lockedTarget
                || Vector2.DistanceSquared(caster.Position, attackerHero.Position) <= t.AoeRadius * t.AoeRadius;
            if (targetHadMark && inReachForMark)
                d.TryConsumeEmpowered(sim, caster, attackerHero, out _, forceConsumeMark: true);

            float extraStun = targetHadMark && inReachForMark ? MarkBonusStun : 0f;

            if (t != null)
            {
                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueCounterT);
                t.ExecuteFreeCounterSlam(sim, caster, attackerHero, extendStun: targetHadMark && lockedTarget,
                    extraStun: extraStun, lockTarget: lockedTarget);
                return;
            }
            if (e != null)
            {
                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueCounterE);
                e.ExecuteFreeCounterStrike(sim, caster, attackerHero,
                    extendStun: targetHadMark,
                    extraStun: targetHadMark ? extraStun : CounterEBaseStun);
                return;
            }

            Stage = RicardoFStage.CounterDash;
            TargetUnitId = attackerHero.Id;
            Elapsed = 0f;
            StageDuration = CounterDashMaxDuration;
            CounterExtraStun = extraStun;
            CounterHadMark = targetHadMark;

            if (selfIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueCounterTrigger);
        }

        bool CanCounterSource(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (Stage != RicardoFStage.Guard || owner == null || !owner.IsAlive || source == null || !MeetsCounterDamageThreshold(amount)) return false;
            if (sim.activeDamageSource == DamageSourceKind.DamageOverTime) return false;
            if (source.Team == owner.Team) return false;
            var attackerHero = source.Kind == UnitKind.Hero ? source : sim.GetHero(source);
            if (attackerHero == null || !attackerHero.IsAlive || attackerHero.Team == owner.Team) return false;
            if (Vector2.DistanceSquared(owner.Position, attackerHero.Position) <= CounterMaxRange * CounterMaxRange)
                return true;
            return TryFindDashInterceptSegment(owner, attackerHero, out _, out _, out float dashDist)
                && dashDist <= CounterMaxRange;
        }

        internal static bool IsUnitInComboAction(Unit unit)
        {
            if (unit == null) return false;
            if (unit.IsComboProtected || unit.IsComboAnchored) return true;
            if (unit.Casting != null && unit.Casting.IsCombo) return true;
            if (unit.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.abilities.Count
                && unit.abilities[unit.Dash.AbilityIndex].IsCombo)
                return true;
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                var a = unit.abilities[i];
                if (a.IsCombo && a.IgnoresStunDuringActive(unit)) return true;
            }
            return false;
        }

        internal static bool IsUnstoppableDash(Unit target, DashState dash)
        {
            if (target == null || dash == null) return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored) return true;
            if (dash.AbilityIndex >= 0 && dash.AbilityIndex < target.abilities.Count)
            {
                var a = target.abilities[dash.AbilityIndex];
                if (a.IsCombo || a.IgnoresStunDuringDash(target, dash) || a.IgnoresStunDuringActive(target))
                    return true;
            }
            return false;
        }

        internal static bool HasBlockingDefense(Simulation sim, Unit caster, Unit target, int attackLevel, int attackLevelClampDelta, bool isUnitTargeted)
        {
            if (sim == null || target == null || attackLevel <= 0) return false;
            int effectiveAttack = Simulation.BoostLevelAgainst(caster, target, attackLevel, attackLevelClampDelta);
            var travel = caster != null ? Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out _) : Vector2.UnitX;
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is not DefenseModifier d || d.ProjectilesOnly) continue;
                if (d.BypassedByUnitTarget && isUnitTargeted) continue;
                if (d.Angle < 360f)
                {
                    float len = travel.Length() * target.Facing.Length();
                    if (len < 1e-6f) continue;
                    float dot = -Vector2.Dot(target.Facing, travel) / len;
                    if (dot < MathF.Cos(d.Angle * MathF.PI / 360f) - 1e-6f) continue;
                }
                if (effectiveAttack <= Simulation.BoostLevelAgainst(target, caster, d.Level, isItem: d.SourceAbility < 0))
                    return true;
            }
            return false;
        }

        internal static bool CanBeInterruptedByRicardo(Simulation sim, Unit caster, Unit target, int attackLevel, int attackLevelClampDelta, bool isUnitTargeted)
        {
            if (sim == null || caster == null || target == null || !target.IsAlive) return false;
            if (!sim.CanHitEnemy(caster, target, isDirect: isUnitTargeted)) return false;
            if (IsUnitInComboAction(target)) return false;
            if (target.IsAnchored || ReactionCharmModifier.IsStunGuarded(target)) return false;
            if (sim.IsKnockbackBlocked(target, caster)) return false;
            if (Simulation.IgnoresActiveStun(target)) return false;
            if (HasBlockingDefense(sim, caster, target, attackLevel, attackLevelClampDelta, isUnitTargeted)) return false;
            return true;
        }

        static bool TryFindDashInterceptSegment(Unit owner, Unit attacker, out Vector2 segFrom, out Vector2 segTo, out float minDist)
        {
            segFrom = default;
            segTo = default;
            minDist = float.PositiveInfinity;
            var dash = attacker?.Dash;
            if (owner == null || dash == null) return false;
            var segs = dash.Segments;
            if (segs != null && segs.Count > 0)
            {
                for (int i = 0; i < segs.Count; i++)
                {
                    var s = segs[i];
                    if (s.Index < 0) break;
                    float d = Simulation.DistanceToSegment(owner.Position, s.From, s.To);
                    if (d < minDist) { minDist = d; segFrom = s.From; segTo = s.To; }
                }
                return float.IsFinite(minDist);
            }
            segFrom = dash.From;
            segTo = attacker.Position;
            minDist = Simulation.DistanceToSegment(owner.Position, segFrom, segTo);
            return true;
        }

        bool ApplyCounterLock(Simulation sim, Unit caster, Unit attacker, float duration,
            int counterLevel, int clampDelta, bool isUnitTargeted, float maxLockRange)
        {
            if (!CanBeInterruptedByRicardo(sim, caster, attacker, counterLevel, clampDelta, isUnitTargeted))
                return false;

            bool hasStoppableDash = attacker.Dash != null && !IsUnstoppableDash(attacker, attacker.Dash);
            Vector2 segFrom = default;
            bool snapDashContact = hasStoppableDash
                && TryFindDashInterceptSegment(caster, attacker, out segFrom, out _, out float dashDist)
                && dashDist <= 240f;
            if (!snapDashContact && float.IsFinite(maxLockRange)
                && Vector2.DistanceSquared(caster.Position, attacker.Position) > maxLockRange * maxLockRange)
                return false;

            var fallbackApproach = -Simulation.SafeForward(attacker);

            if (attacker.Casting != null && !attacker.Casting.IsCombo && !attacker.Casting.IgnoresStunDuringCast(attacker))
                sim.CancelCast(attacker, startCooldown: true);
            if (hasStoppableDash)
                sim.EndDash(attacker, DashEnd.Stunned);
            attacker.MoveTarget = null;
            attacker.Knockback = null;
            attacker.ClearPendingCast();
            attacker.ClearPendingItem();
            attacker.ClearBufferedOrders();
            sim.DisplaceUnit(attacker, this);
            for (int i = attacker.modifiers.Count - 1; i >= 0; i--)
                if (attacker.modifiers[i] is VanishStepModifier v && !v.Hidden) attacker.modifiers.RemoveAt(i);

            if (snapDashContact)
            {
                var approachDir = Simulation.SafeDirection(caster.Position, segFrom, fallbackApproach, out _);
                var desired = caster.Position + approachDir * 95f;
                var stopPos = sim.FindClearSpace(attacker, sim.ClampBlink(caster.Position, desired));
                attacker.Position = stopPos;
                attacker.LastTeleportTick = sim.Tick;
                if (Simulation.TryDirection(stopPos, caster.Position, out var towardCaster, out _))
                    Simulation.Face(attacker, towardCaster, instant: true);
            }

            var existing = RicardoGrabHoldModifier.Of(attacker, caster);
            if (existing != null)
            {
                existing.AllowKnockback = false;
                existing.AllowSupportTeleport = true;
                existing.Remaining = Math.Max(existing.Remaining, duration);
            }
            else
            {
                attacker.modifiers.Add(new RicardoGrabHoldModifier
                {
                    Parent = attacker,
                    Caster = caster,
                    AllowKnockback = false,
                    AllowSupportTeleport = true,
                    Remaining = duration,
                });
                for (int i = 0; i < attacker.abilities.Count; i++)
                    attacker.abilities[i].OnOwnerStunned(sim, attacker, subTick: true);
            }
            return true;
        }

        internal static void ReleaseCounterLock(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is RicardoGrabHoldModifier m && (m.Caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Stage = RicardoFStage.Guard;
            TargetUnitId = -1;
            Elapsed = 0f;
            StageDuration = GuardDuration;
            CounterExtraStun = 0f;
            CounterHadMark = false;
            caster.MoveTarget = null;
            caster.Knockback = null;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueGuardStart);
        }

        void GrantCounterBarrier(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive) return;
            bool iron = RicardoTalents.HasIronGuard(caster);
            float missingPct = BarrierMissingHpPct + (iron ? RicardoTalents.IronGuardBarrierMissingHpPctBonus : 0f);
            float minBarrier = BarrierMinAmount + (iron ? RicardoTalents.IronGuardBarrierMinBonus : 0f);
            float missing = Math.Max(0f, caster.MaxHealth - caster.Health);
            float shield = Math.Max(minBarrier, missing * (missingPct / 100f));
            GrantBarrier(sim, caster, shield, BarrierDuration);
        }

        static void GrantBarrier(Simulation sim, Unit owner, float amount, float duration)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !(amount > 0f) || !(duration > 0f)) return;
            var existing = RicardoBarrierModifier.Of(owner);
            if (existing == null)
            {
                owner.modifiers.Add(new RicardoBarrierModifier
                {
                    Parent = owner,
                    Caster = owner,
                    CurrentAmount = amount,
                    MaxAmount = amount,
                    Remaining = duration,
                    TotalDuration = duration,
                });
            }
            else
            {
                existing.CurrentAmount = Math.Max(existing.CurrentAmount, amount);
                existing.MaxAmount = Math.Max(existing.MaxAmount, existing.CurrentAmount);
                existing.Remaining = Math.Max(existing.Remaining, duration);
                existing.TotalDuration = Math.Max(existing.TotalDuration, duration);
            }
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (Stage == RicardoFStage.Guard && order.Kind == OrderKind.Stop)
            {
                End(sim, caster);
                return true;
            }
            return false;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive)
            {
                End(sim, caster);
                return;
            }
            if (Stage == RicardoFStage.Guard && caster.IsStunned)
            {
                End(sim, caster);
                return;
            }

            Elapsed += dt;
            if (Stage == RicardoFStage.Guard)
            {
                if (Elapsed >= StageDuration)
                    End(sim, caster);
                return;
            }

            if (Stage == RicardoFStage.CounterDash)
            {
                var victim = sim.GetUnit(TargetUnitId);
                if (victim == null || !victim.IsAlive || !sim.CanAffect(caster, victim, isDirect: true))
                {
                    End(sim, caster);
                    return;
                }

                var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out double dist);
                Simulation.Face(caster, dir, instant: true);

                if (dist > CounterContactDistance)
                {
                    float move = (float)Math.Min(CounterDashSpeed * dt, Math.Max(0.0, dist - CounterContactDistance * 0.72));
                    if (sim.Nav != null && sim.Nav.IsLoaded)
                        caster.Position = Simulation.SlideStep(sim.Nav, caster.Position, dir, move);
                    else
                        caster.Position += dir * move;
                    dist = Vector2.Distance(caster.Position, victim.Position);
                }

                if (dist <= CounterContactDistance)
                {
                    DeliverCounterStrike(sim, caster, victim, dir);
                    return;
                }

                if (Elapsed >= StageDuration)
                    End(sim, caster);
                return;
            }

            if (Elapsed >= StageDuration)
                End(sim, caster);
        }

        void DeliverCounterStrike(Simulation sim, Unit caster, Unit victim, Vector2 dir)
        {
            ReleaseCounterLock(victim, caster);
            var d = RicardoD.Of(caster);
            float rawDmg = caster.Strength * CounterDamageMultiplier;
            float scaledDmg = d != null ? d.ScaleSkillDamage(caster, victim, rawDmg, CounterHadMark) : rawDmg;
            var seen = sim.SeenPosition(caster, victim);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var def = sim.ResolveDefense(victim, lvl, dir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, scaledDmg, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position,
                    secondaryId: EncodeCounterHitCue(victim.Id));

            if (def != DefenseResult.Blocked && def != DefenseResult.Parried && sim.CanHitEnemy(caster, victim, isDirect: true))
            {
                float preHp = victim.Health;
                float dealt = sim.ApplyMagicalDamage(caster, victim, scaledDmg, isDirect: true);
                bool lethalSaved = dealt <= 0f && victim.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, victim);
                if (victim.IsAlive && (lethalSaved || !sim.WasHitCountered(caster, victim, dealt)))
                {
                    float totalStun = CounterStun + CounterExtraStun;
                    if (totalStun > 0f)
                        sim.ApplyModifier<StunModifier>(victim, caster, totalStun, isDirect: true);
                    d?.ApplyBleed(sim, caster, victim, 1, CounterHadMark);
                }
            }

            Stage = RicardoFStage.CounterRecovery;
            Elapsed = 0f;
            StageDuration = CounterRecovery;
        }

        void End(Simulation sim, Unit caster)
        {
            if (TargetUnitId >= 0)
                ReleaseCounterLock(sim?.GetUnit(TargetUnitId), caster);
            Stage = RicardoFStage.None;
            TargetUnitId = -1;
            Elapsed = 0f;
            StageDuration = 0f;
            CounterExtraStun = 0f;
            CounterHadMark = false;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                caster.Position = sim.SettleOnNav(caster.Position);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Stage == RicardoFStage.CounterDash && displaced != null && displaced.Id == TargetUnitId && source != this)
            {
                ReleaseCounterLock(displaced, owner);
                End(sim, owner);
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit owner, bool subTick)
        {
            if (Stage == RicardoFStage.Guard || Stage == RicardoFStage.CounterRecovery)
                End(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit owner) => End(sim, owner);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (Active) End(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            counterBlockTick = -1;
            End(sim, caster);
        }

        internal override bool HasSnapshotState => Stage != RicardoFStage.None || CounterExtraStun > 0f || CounterHadMark;

        internal override void ResetSnapshotState()
        {
            Stage = RicardoFStage.None;
            TargetUnitId = -1;
            Elapsed = 0f;
            StageDuration = 0f;
            CounterExtraStun = 0f;
            CounterHadMark = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(TargetUnitId);
            w.Write(Elapsed);
            w.Write(StageDuration);
            w.Write(CounterExtraStun);
            w.Write(CounterHadMark);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (RicardoFStage)r.ReadByte();
            TargetUnitId = r.ReadInt32();
            Elapsed = r.ReadSingle();
            StageDuration = r.ReadSingle();
            CounterExtraStun = r.ReadSingle();
            CounterHadMark = r.ReadBoolean();
            if ((byte)Stage > (byte)RicardoFStage.CounterRecovery
                || !(Elapsed >= 0f && Elapsed <= 10f)
                || !(StageDuration >= 0f && StageDuration <= 10f)
                || !(CounterExtraStun >= 0f && CounterExtraStun <= 10f))
                throw new InvalidDataException("Bad Ricardo F state.");
        }
    }
}
