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
    /// Ricardo F (ricardo_f — Iron Stance / «Железная стойка»): LVL 2 counter guard granting a missing-HP barrier.
    /// Intercepting non-DoT enemy hero damage self-dispels debuffs and counters based on current Vengeance stacks:
    /// 0–4 stacks executes a direct counter-dash punch; 5–9 stacks procs a free E («Береги спину»); 10 stacks
    /// procs a free T («Мои купоны на стрижку!!»). Countering a marked attacker activates/consumes their mark,
    /// extends counter stun, and resets F's cooldown to 0.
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

        public int CombatLevel { get; set; } = 2;
        public float GuardDuration { get; private set; } = 1.50f;
        public float BarrierMissingHpPct { get; private set; } = 18f;
        public float BarrierMinAmount { get; private set; } = 140f;
        public float BarrierDuration { get; private set; } = 3.0f;
        public float CounterMaxRange { get; private set; } = 950f;
        public float CounterDashSpeed { get; private set; } = 1850f;
        public float CounterDashMaxDuration { get; private set; } = 0.50f;
        public float CounterContactDistance { get; private set; } = 105f;
        public float CounterDamageMultiplier { get; private set; } = 1.15f;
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
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 15.0f)),
                GuardDuration = Math.Max(0.3f, Kv1.Float(v, "guard_duration", 1.50f)),
                BarrierMissingHpPct = Math.Clamp(Kv1.Float(v, "barrier_missing_hp_pct", 18f), 0f, 80f),
                BarrierMinAmount = Math.Max(0f, Kv1.Float(v, "barrier_min_amount", 140f)),
                BarrierDuration = Math.Max(0.5f, Kv1.Float(v, "barrier_duration", 3.0f)),
                CounterMaxRange = Math.Max(200f, Kv1.Float(v, "counter_max_range", 950f)),
                CounterDashSpeed = Math.Max(500f, Kv1.Float(v, "counter_dash_speed", 1850f)),
                CounterDashMaxDuration = Math.Max(0.15f, Kv1.Float(v, "counter_dash_max_duration", 0.50f)),
                CounterContactDistance = Math.Max(50f, Kv1.Float(v, "counter_contact_distance", 105f)),
                CounterDamageMultiplier = Math.Max(0f, Kv1.Float(v, "counter_damage_multiplier", 1.15f)),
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
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) => target != null && IsCounterLocking(target.Id);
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
            return true;
        }

        /// <summary>Invoked by Red talent "The Family" («БРАТАААН!») when protecting an ally at 10 stacks.</summary>
        internal void TriggerFreeCounterFromFamily(Simulation sim, Unit caster, Unit attacker)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsStunned || caster.IsSilenced || attacker == null) return;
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
                sim.Dispel(caster, strong: false, buffs: false, debuffs: true);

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

            // Halt any in-flight dash (e.g. Zenitsu dashing through Ricardo) at contact and lock the attacker
            // until the counter strike/E/T lands (blocking movement, dashes, and skills, while allowing Master W escape).
            if (sim.IsAuthority)
                ApplyCounterLock(sim, caster, attackerHero, 1.50f);

            if (Simulation.TryDirection(caster.Position, attackerHero.Position, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);

            var d = RicardoD.Of(caster);
            int stacks = d?.Stacks ?? 0;
            bool targetHadMark = d != null && d.HasMark(caster, attackerHero);
            int selfIdx = caster.abilities.IndexOf(this);

            if (targetHadMark)
            {
                d.TryConsumeEmpowered(sim, caster, attackerHero, out _, forceConsumeMark: true);
                CooldownRemaining = 0f;
                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueMarkReset);
            }

            float extraStun = targetHadMark ? MarkBonusStun : 0f;

            if (stacks >= 10)
            {
                var t = RicardoT.Of(caster);
                if (t != null)
                {
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueCounterT);
                    t.ExecuteFreeCounterSlam(sim, caster, attackerHero, extendStun: targetHadMark, extraStun: extraStun);
                    return;
                }
            }
            else if (stacks >= 5)
            {
                var e = RicardoE.Of(caster);
                if (e != null)
                {
                    if (selfIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx, position: caster.Position, secondaryId: CueCounterE);
                    e.ExecuteFreeCounterStrike(sim, caster, attackerHero,
                        extendStun: targetHadMark,
                        extraStun: targetHadMark ? extraStun : CounterEBaseStun);
                    return;
                }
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
            if (Stage != RicardoFStage.Guard || owner == null || !owner.IsAlive || source == null || !(amount > 0f)) return false;
            if (sim.activeDamageSource == DamageSourceKind.DamageOverTime) return false;
            if (source.Team == owner.Team) return false;
            var attackerHero = source.Kind == UnitKind.Hero ? source : sim.GetHero(source);
            if (attackerHero == null || !attackerHero.IsAlive || attackerHero.Team == owner.Team) return false;
            if (Vector2.DistanceSquared(owner.Position, attackerHero.Position) <= CounterMaxRange * CounterMaxRange)
                return true;
            return TryFindDashInterceptSegment(owner, attackerHero, out _, out _, out float dashDist)
                && dashDist <= CounterMaxRange;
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

        void ApplyCounterLock(Simulation sim, Unit caster, Unit attacker, float duration)
        {
            if (sim == null || caster == null || attacker == null || !attacker.IsAlive) return;

            bool snapDashContact = TryFindDashInterceptSegment(caster, attacker, out var segFrom, out _, out float dashDist)
                && dashDist <= 240f;
            var fallbackApproach = -Simulation.SafeForward(attacker);

            if (attacker.Casting != null && !attacker.Casting.IsCombo)
                sim.CancelCast(attacker, startCooldown: true);
            if (attacker.Dash != null)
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

            if (sim.IsAuthority)
            {
                bool iron = RicardoTalents.HasIronGuard(caster);
                float missingPct = BarrierMissingHpPct + (iron ? RicardoTalents.IronGuardBarrierMissingHpPctBonus : 0f);
                float minBarrier = BarrierMinAmount + (iron ? RicardoTalents.IronGuardBarrierMinBonus : 0f);
                float missing = Math.Max(0f, caster.MaxHealth - caster.Health);
                float shield = Math.Max(minBarrier, missing * (missingPct / 100f));
                GrantBarrier(sim, caster, shield, BarrierDuration);
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueGuardStart);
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
