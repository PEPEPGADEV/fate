using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LiShuwenFStage : byte
    {
        None = 0,
        Stance = 1,
        Windup = 2,
        FrozenHold = 3,
    }

    /// <summary>
    /// Li Shuwen F: 1.0 s counter stance (sp). On any enemy damage, negates the hit, teleports behind the
    /// attacker, plays cqq and lands a freezing strike at 0.30 s; 0.60 s later unfreezes the victim with a
    /// delayed QQQQQ push and unleashes a 1.0 s stationary wind tornado that seamlessly picks up and carries enemies.
    /// </summary>
    public sealed class LiShuwenF : Ability
    {
        public const short CueTornadoHitBase = 100;

        const float MaxStrikeLeash = 450f;
        const float FreezeTimeScale = 0.0001f;
        const float TornadoOriginOffset = 45f;
        const float TornadoTickStunDuration = 0.15f;
        const float TornadoEaseDuration = 0.28f;

        public const float DefaultProcAccumulatedDamage = 150f;

        public int CombatLevel { get; private set; }
        public float StanceDuration { get; private set; }
        public float ProcHarmonyRestore { get; private set; } = 100f;
        public float ProcMinDamage { get; private set; } = 50f;
        public float ProcAccumulatedDamage { get; private set; } = DefaultProcAccumulatedDamage;
        public float BehindOffset { get; private set; }
        public float StrikeDelay { get; private set; }
        public float BurstDelay { get; private set; }
        public float StrikeDamageMultiplier { get; private set; }
        public float BurstDamageMultiplier { get; private set; }
        public float BurstKnockbackDistance { get; private set; }
        public float BurstKnockbackDuration { get; private set; }
        public float TornadoDelay { get; private set; }
        public float TornadoDuration { get; private set; }
        public float TornadoLength { get; private set; }
        public float TornadoWidth { get; private set; }
        public float TornadoPushSpeed { get; private set; }
        public float TornadoDamageMultiplier { get; private set; }
        public float TornadoDamageInterval { get; private set; }
        public float TornadoStunDuration { get; private set; }

        public LiShuwenFStage Stage { get; private set; }
        public bool Active => Stage != LiShuwenFStage.None;
        public float Timer { get; private set; }
        public float AccumulatedDamage { get; private set; }
        public int TargetId { get; private set; } = -1;
        public int FrozenTargetId { get; private set; } = -1;
        public Vector2 StrikeDir { get; private set; }
        public int StanceSeq { get; private set; }
        public int ProcSeq { get; private set; }
        public int StrikeSeq { get; private set; }
        public int BurstSeq { get; private set; }
        public int TornadoSeq { get; private set; }
        public float TornadoDelayRemaining { get; private set; }
        public float TornadoRemaining { get; private set; }
        public Vector2 TornadoOrigin { get; private set; }
        public Vector2 TornadoDir { get; private set; }
        float tornadoDamageTimer;
        int tornadoDamageTicksDone;
        int tornadoBurstTargetId = -1;
        float tornadoBurstEaseElapsed = -1f;
        float tornadoBurstPeakSpeed;
        float burstKbRemBeforeTick = -1f;
        long tornadoBurstTick = -1;
        long procTick = -1;
        int counterTargetId = -1;

        public const string Name = "li_shuwen_f";

        /// <summary>Red #1 (<see cref="LiShuwenTalents.LethalShadow"/>) shadow-clone F cast through this slot.</summary>
        public LiShuwenShadowF ShadowClone { get; internal set; }

        public static LiShuwenF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenF
            {
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 2f),
                StanceDuration = Kv1.Float(values, "stance_duration"),
                ProcHarmonyRestore = Math.Max(0f, Kv1.Float(values, "proc_harmony_restore", 100f)),
                ProcMinDamage = Math.Max(0f, Kv1.Float(values, "proc_min_damage", 50f)),
                ProcAccumulatedDamage = Math.Max(0f, Kv1.Float(values, "proc_accumulated_damage", DefaultProcAccumulatedDamage)),
                BehindOffset = Kv1.Float(values, "behind_offset"),
                StrikeDelay = Kv1.Float(values, "strike_delay"),
                BurstDelay = Kv1.Float(values, "burst_delay"),
                StrikeDamageMultiplier = Kv1.Float(values, "strike_damage_multiplier"),
                BurstDamageMultiplier = Kv1.Float(values, "burst_damage_multiplier"),
                BurstKnockbackDistance = Kv1.Float(values, "burst_knockback_distance"),
                BurstKnockbackDuration = Kv1.Float(values, "burst_knockback_duration"),
                TornadoDelay = Kv1.Float(values, "tornado_delay", 0.12f),
                TornadoDuration = Kv1.Float(values, "tornado_duration"),
                TornadoLength = Kv1.Float(values, "tornado_length"),
                TornadoWidth = Kv1.Float(values, "tornado_width"),
                TornadoPushSpeed = Kv1.Float(values, "tornado_push_speed"),
                TornadoDamageMultiplier = Kv1.Float(values, "tornado_damage_multiplier"),
                TornadoDamageInterval = Kv1.Float(values, "tornado_damage_interval", 0.1f),
                TornadoStunDuration = Kv1.Float(values, "tornado_stun_duration"),
            };
        }

        public static LiShuwenF Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 4 && unit.Abilities[4] is LiShuwenF f)
                return f;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenF found) return found;
            return null;
        }

        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override float RangeHint => TornadoLength;
        public override bool IsCounterAbility(Unit caster) => true;
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == LiShuwenFStage.Stance && StanceDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, Timer);
                return Math.Clamp(Timer / StanceDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool HasActiveForm => ShadowClone != null;
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            LiShuwenTalents.HasLethalShadow(caster) && ShadowClone != null ? ShadowClone : this;

        internal override bool IsHiddenSlot(Unit caster) =>
            !LiShuwenTalents.HasGrandmasterFlow(caster) && !LiShuwenTalents.HasLethalShadow(caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            LiShuwenTalents.HasGrandmasterFlow(caster) && Stage == LiShuwenFStage.None;
        internal override bool BlocksActions(Unit caster) => Stage != LiShuwenFStage.None;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner) => procTick == sim.Tick;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            procTick == sim.Tick && (attacker == null || attacker.Id == counterTargetId);
        bool MeetsCounterDamageThreshold(float amount)
        {
            if (!(amount > 0f)) return false;
            if (ProcMinDamage <= 0f || amount >= ProcMinDamage - 1e-4f) return true;
            return ProcAccumulatedDamage > 0f && AccumulatedDamage + amount >= ProcAccumulatedDamage - 1e-4f;
        }

        internal override bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) =>
            Stage == LiShuwenFStage.Stance && owner.IsAlive && source != null && source != owner && sim.AreHostile(owner, source)
            && MeetsCounterDamageThreshold(expectedDamage);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MoveTarget = null;
            Stage = LiShuwenFStage.Stance;
            Timer = StanceDuration;
            AccumulatedDamage = 0f;
            TargetId = -1;
            StanceSeq++;
        }

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (Stage != LiShuwenFStage.Stance || !owner.IsAlive || source == null || source == owner || !sim.AreHostile(owner, source))
                return false;
            if (!(amount > 0f))
                return false;
            if (!MeetsCounterDamageThreshold(amount))
            {
                if (ProcAccumulatedDamage > 0f)
                    AccumulatedDamage = Math.Min(ProcAccumulatedDamage, AccumulatedDamage + amount);
                return false;
            }

            Unit attacker = source.IsAlive && source.IsTargetable && !source.IsComboProtected ? source : null;
            if (attacker == null)
            {
                var hero = sim.GetHero(source);
                if (hero != null && hero.IsAlive && sim.AreHostile(owner, hero) && hero.IsTargetable && !hero.IsComboProtected)
                    attacker = hero;
            }
            if (attacker == null)
            {
                if (ProcAccumulatedDamage > 0f)
                    AccumulatedDamage = Math.Min(ProcAccumulatedDamage, AccumulatedDamage + amount);
                return false;
            }

            AccumulatedDamage = 0f;

            var behindDir = -Simulation.SafeForward(attacker);
            var desired = attacker.Position + behindDir * BehindOffset;
            owner.Position = sim.FindClearSpace(owner, desired);
            owner.LastTeleportTick = sim.Tick;
            owner.MoveTarget = null;
            owner.Knockback = null;
            owner.ClearBufferedOrders();
            var faceDir = Simulation.SafeDirection(owner.Position, attacker.Position, -behindDir, out _);
            Simulation.Face(owner, faceDir, instant: true);

            // Stop & stun the attacker on counter proc so dashes/casts halt cleanly before the 0.30s follow-up strike,
            // without stripping movement/knockback if stun/control is blocked by Reaction Charm, combos, or knockback guards.
            bool controlBlocked = attacker.IsComboProtected || attacker.IsComboAnchored || attacker.IsAnchored
                || Simulation.IgnoresActiveStun(attacker)
                || ReactionCharmModifier.IsStunGuarded(attacker)
                || sim.IsKnockbackBlocked(attacker, owner);
            var stun = sim.ApplyModifier<StunModifier>(attacker, owner, StrikeDelay + 0.08f);
            if (!controlBlocked && (!sim.IsAuthority || stun != null))
            {
                attacker.MoveTarget = null;
                attacker.Knockback = null;
            }

            Stage = LiShuwenFStage.Windup;
            Timer = StrikeDelay;
            TargetId = attacker.Id;
            StrikeDir = faceDir;
            procTick = sim.Tick;
            counterTargetId = attacker.Id;
            ProcSeq++;
            if (sim.IsAuthority && ProcHarmonyRestore > 0f)
                LiShuwenD.Of(owner)?.AddHarmony(owner, ProcHarmonyRestore);
            return true;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage == LiShuwenFStage.None) return false;
            if (!caster.IsAlive || (Stage == LiShuwenFStage.Stance && caster.IsStunned))
            {
                StopSequence(sim);
                return false;
            }

            if (Stage == LiShuwenFStage.Stance)
            {
                Timer -= dt;
                if (Timer <= 1e-4f) StopSequence(sim);
                return Stage != LiShuwenFStage.None;
            }

            var victim = sim.GetUnit(TargetId);
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem)
            {
                StopSequence(sim);
                return false;
            }
            if (Stage == LiShuwenFStage.FrozenHold && sim.IsAuthority && FrozenTargetId == victim.Id && !victim.IsStunned)
            {
                StopSequence(sim);
                return false;
            }

            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, StrikeDir, out _);
            Simulation.Face(caster, faceDir, instant: true);

            Timer -= dt;
            if (Timer > 1e-4f) return true;

            if (Stage == LiShuwenFStage.Windup)
            {
                ResolveStrike(sim, caster, victim);
                return true;
            }

            ResolveBurstAndTornado(sim, caster, victim);
            return true;
        }

        void ResolveStrike(Simulation sim, Unit caster, Unit victim)
        {
            var seen = sim.SeenPosition(caster, victim);
            var dir = Simulation.SafeDirection(caster.Position, seen, StrikeDir, out double dist);
            if (!sim.CanHitEnemy(caster, victim, isDirect: true) || dist > MaxStrikeLeash)
            {
                StopSequence(sim);
                return;
            }

            Simulation.Face(caster, dir, instant: true);
            var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), dir, caster.Position, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Agility * StrikeDamageMultiplier), attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                StopSequence(sim);
                return;
            }

            StrikeSeq++;
            StrikeDir = dir;
            LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Agility * StrikeDamageMultiplier, sourceAbility: this);
            if (!victim.IsAlive)
            {
                StopSequence(sim);
                return;
            }

            if (sim.IsAuthority)
            {
                var stun = sim.ApplyModifier<StunModifier>(victim, caster, Math.Max(BurstDelay + 0.10f, 0.25f));
                if (stun != null)
                {
                    victim.MoveTarget = null;
                    victim.Knockback = null;
                    victim.BaseTimeScale = FreezeTimeScale;
                    sim.SyncTimeScales();
                    FrozenTargetId = victim.Id;
                }
            }

            Stage = LiShuwenFStage.FrozenHold;
            Timer = BurstDelay;
        }

        void ResolveBurstAndTornado(Simulation sim, Unit caster, Unit victim)
        {
            UnfreezeVictim(sim);
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, StrikeDir, out _);
            StrikeDir = dir;

            float burstScaledDur = BurstKnockbackDuration;
            tornadoBurstPeakSpeed = 0f;
            bool hitBurst = victim.IsAlive && sim.CanHitEnemy(caster, victim, isDirect: true)
                && Vector2.Distance(caster.Position, victim.Position) <= MaxStrikeLeash;
            if (hitBurst)
            {
                LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Agility * BurstDamageMultiplier, sourceAbility: this);
                if (victim.IsAlive)
                {
                    if (TornadoStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(victim, caster, TornadoStunDuration);
                    if (BurstKnockbackDistance > 0f && BurstKnockbackDuration > 0f)
                    {
                        LiShuwenTalents.ScaleKnockback(caster, victim, BurstKnockbackDistance, BurstKnockbackDuration, out float scaledDist, out burstScaledDur);
                        tornadoBurstPeakSpeed = burstScaledDur > 1e-4f ? scaledDist / burstScaledDur : 0f;
                        LiShuwenTalents.ApplyScaledKnockback(sim, victim, caster, dir, BurstKnockbackDistance, BurstKnockbackDuration);
                    }
                }
            }

            TornadoOrigin = caster.Position + dir * TornadoOriginOffset;
            TornadoDir = dir;
            tornadoBurstTargetId = hitBurst && victim.IsAlive ? victim.Id : -1;
            tornadoBurstEaseElapsed = -1f;
            burstKbRemBeforeTick = -1f;
            tornadoBurstTick = sim.Tick;
            float effectiveDelay = Math.Min(TornadoDelay, burstScaledDur);
            if (effectiveDelay > 1e-4f)
            {
                TornadoDelayRemaining = effectiveDelay;
                TornadoRemaining = 0f;
                tornadoDamageTimer = 0f;
                tornadoDamageTicksDone = 0;
            }
            else
            {
                TornadoDelayRemaining = 0f;
                TornadoRemaining = TornadoDuration;
                tornadoDamageTimer = 0f;
                tornadoDamageTicksDone = 0;
                TornadoSeq++;
            }
            BurstSeq++;
            StopSequence(sim);
        }

        int TotalTornadoDamageTicks =>
            TornadoDuration > 1e-4f && TornadoDamageInterval > 1e-4f
                ? Math.Max(1, (int)MathF.Round(TornadoDuration / TornadoDamageInterval))
                : 1;

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (tornadoBurstTargetId >= 0 && (TornadoDelayRemaining > 0f || TornadoRemaining > 0f)
                && sim.GetUnit(tornadoBurstTargetId)?.Knockback is KnockbackState k)
                burstKbRemBeforeTick = Math.Max(0f, k.Duration - k.Elapsed);
            else
                burstKbRemBeforeTick = -1f;
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (tornadoBurstTick == sim.Tick) return;
            if (TornadoDelayRemaining <= 0f && TornadoRemaining <= 0f) return;
            float clock = caster.IsAlive ? caster.TimeScale : sim.GlobalTimeScale;
            float dt = Simulation.TickDt * clock;
            if (TornadoDelayRemaining > 0f)
            {
                TornadoDelayRemaining -= dt;
                if (TornadoDelayRemaining > 1e-4f) return;
                dt = Math.Max(0f, -TornadoDelayRemaining);
                TornadoDelayRemaining = 0f;
                TornadoRemaining = TornadoDuration;
                tornadoDamageTimer = 0f;
                tornadoDamageTicksDone = 0;
                TornadoSeq++;
                if (dt <= 1e-5f) return;
            }

            float stepDt = Math.Min(dt, TornadoRemaining);
            TornadoRemaining -= dt;
            float elapsed = Math.Max(0f, TornadoDuration - Math.Max(0f, TornadoRemaining));

            if (sim.IsAuthority && stepDt > 0f && TornadoDuration > 1e-4f)
                StepTornadoPush(sim, caster, stepDt, elapsed);

            if (TornadoRemaining <= 1e-4f)
            {
                TornadoRemaining = 0f;
                tornadoDamageTimer = 0f;
                tornadoDamageTicksDone = 0;
                tornadoBurstTargetId = -1;
                tornadoBurstEaseElapsed = -1f;
                tornadoBurstPeakSpeed = 0f;
                burstKbRemBeforeTick = -1f;
            }
        }

        void StepTornadoPush(Simulation sim, Unit caster, float stepDt, float elapsed)
        {
            var dir = Simulation.SafeForwardOr(TornadoDir, Vector2.UnitX);
            var right = new Vector2(-dir.Y, dir.X);
            float halfWidth = TornadoWidth * 0.5f;

            int tickIndex = -1;
            float tickDmg = 0f;
            float interval = TornadoDamageInterval > 1e-4f ? TornadoDamageInterval : 0.1f;
            int totalTicks = TotalTornadoDamageTicks;
            if (tornadoDamageTicksDone < totalTicks)
            {
                tornadoDamageTimer -= stepDt;
                if (tornadoDamageTimer <= 1e-4f)
                {
                    tickIndex = tornadoDamageTicksDone++;
                    tornadoDamageTimer = Math.Max(0f, tornadoDamageTimer + interval);
                    tickDmg = caster.Agility * TornadoDamageMultiplier / totalTicks;
                }
            }

            // Match burst knockback exit velocity at exact handoff, then ease smoothly down to steady tornado carry speed.
            float basePeakSpeed = BurstKnockbackDuration > 1e-4f
                ? Math.Max(TornadoPushSpeed, BurstKnockbackDistance / BurstKnockbackDuration)
                : TornadoPushSpeed;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;

                var rel = enemy.Position - TornadoOrigin;
                float along = Vector2.Dot(rel, dir);
                if (along < -Simulation.HullRadius || along > TornadoLength + Simulation.HullRadius) continue;
                float perp = MathF.Abs(Vector2.Dot(rel, right));
                if (perp > halfWidth + Simulation.HullRadius) continue;

                // Snapshot speed multiplier before this tick's DealSkillDamage adds a new stack so the
                // burst->tornado handoff tick matches burst knockback's exact velocity with zero spike.
                float speedMult = LiShuwenTalents.KnockbackSpeedMultiplier(caster, enemy);

                if (tickDmg > 0f)
                {
                    LiShuwenTalents.DealSkillDamage(sim, caster, enemy, tickDmg, out bool landed,
                        isDirect: false, attackOrigin: TornadoOrigin, sourceAbility: this);
                    if (landed)
                        EmitTornadoHitCue(sim, caster, enemy, tickIndex);
                }
                if (!enemy.IsAlive) continue;

                sim.ApplyModifier<StunModifier>(enemy, caster, TornadoTickStunDuration, isDirect: false);
                if (!enemy.IsAnchored && enemy.Knockback == null)
                {
                    bool isBurstTarget = enemy.Id == tornadoBurstTargetId;
                    float carryDt = stepDt;
                    float sinceEaseStart = elapsed;
                    if (isBurstTarget)
                    {
                        if (tornadoBurstEaseElapsed < 0f)
                        {
                            // On the exact tick the burst knockback ends, carry only the un-moved remainder of this tick.
                            carryDt = burstKbRemBeforeTick >= 0f ? Math.Clamp(stepDt - burstKbRemBeforeTick, 0f, stepDt) : stepDt;
                            tornadoBurstEaseElapsed = 0f;
                        }
                        sinceEaseStart = tornadoBurstEaseElapsed;
                        tornadoBurstEaseElapsed += carryDt;
                    }
                    if (carryDt > 1e-5f)
                    {
                        float steadySpeed = TornadoPushSpeed * speedMult;
                        float peakSpeed = isBurstTarget && tornadoBurstPeakSpeed > 1e-3f
                            ? tornadoBurstPeakSpeed
                            : basePeakSpeed * speedMult;
                        float ease = sinceEaseStart < TornadoEaseDuration ? 1f - sinceEaseStart / TornadoEaseDuration : 0f;
                        float pushStep = (steadySpeed + (peakSpeed - steadySpeed) * ease * ease) * carryDt;
                        if (pushStep > 0f)
                        {
                            var desired = enemy.Position + dir * pushStep;
                            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(enemy.Position, desired, out var safe))
                                desired = safe;
                            enemy.Position = sim.FindClearSpace(enemy, desired);
                            enemy.MoveTarget = null;
                            sim.DisplaceUnit(enemy, this);
                        }
                    }
                }
            }
        }

        void EmitTornadoHitCue(Simulation sim, Unit caster, Unit enemy, int tickIndex)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return;
            short cue = (short)(CueTornadoHitBase + (tickIndex & 63) * 64 + (enemy.Id & 63));
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: enemy.Position, secondaryId: cue);
        }

        void UnfreezeVictim(Simulation sim)
        {
            if (FrozenTargetId < 0) return;
            var frozen = sim?.GetUnit(FrozenTargetId);
            FrozenTargetId = -1;
            if (frozen != null)
            {
                frozen.BaseTimeScale = 1f;
                sim.SyncTimeScales();
            }
        }

        void StopSequence(Simulation sim)
        {
            UnfreezeVictim(sim);
            Stage = LiShuwenFStage.None;
            Timer = 0f;
            AccumulatedDamage = 0f;
            TargetId = -1;
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit unit, Ability source)
        {
            if (owner == unit && source != this && (Stage == LiShuwenFStage.Windup || Stage == LiShuwenFStage.FrozenHold))
                StopSequence(sim);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => StopSequence(sim);

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => StopSequence(sim);
        internal override void CancelActive(Simulation sim, Unit caster) => StopSequence(sim);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            StopSequence(sim);
            ResetSnapshotState();
        }

        internal override void ResetSnapshotState()
        {
            Stage = LiShuwenFStage.None;
            Timer = 0f;
            AccumulatedDamage = 0f;
            TargetId = -1;
            FrozenTargetId = -1;
            StrikeDir = default;
            procTick = -1;
            counterTargetId = -1;
            StanceSeq = 0;
            ProcSeq = 0;
            StrikeSeq = 0;
            BurstSeq = 0;
            TornadoSeq = 0;
            TornadoDelayRemaining = 0f;
            TornadoRemaining = 0f;
            TornadoOrigin = default;
            TornadoDir = default;
            tornadoDamageTimer = 0f;
            tornadoDamageTicksDone = 0;
            tornadoBurstTargetId = -1;
            tornadoBurstEaseElapsed = -1f;
            tornadoBurstPeakSpeed = 0f;
            burstKbRemBeforeTick = -1f;
            tornadoBurstTick = -1;
        }

        internal override bool HasSnapshotState =>
            Stage != LiShuwenFStage.None || AccumulatedDamage > 0f || FrozenTargetId >= 0 || TornadoDelayRemaining > 0f || TornadoRemaining > 0f
            || tornadoBurstPeakSpeed != 0f
            || StanceSeq != 0 || ProcSeq != 0 || StrikeSeq != 0 || BurstSeq != 0 || TornadoSeq != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(Timer);
            w.Write(AccumulatedDamage);
            w.Write(TargetId);
            w.Write(FrozenTargetId);
            w.Write(StrikeDir.X);
            w.Write(StrikeDir.Y);
            w.Write(StanceSeq);
            w.Write(ProcSeq);
            w.Write(StrikeSeq);
            w.Write(BurstSeq);
            w.Write(TornadoSeq);
            w.Write(TornadoDelayRemaining);
            w.Write(TornadoRemaining);
            w.Write(TornadoOrigin.X);
            w.Write(TornadoOrigin.Y);
            w.Write(TornadoDir.X);
            w.Write(TornadoDir.Y);
            w.Write(tornadoDamageTimer);
            w.Write((short)tornadoDamageTicksDone);
            w.Write(tornadoBurstTargetId);
            w.Write(tornadoBurstEaseElapsed);
            w.Write(tornadoBurstPeakSpeed);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            Timer = r.ReadSingle();
            float accumDmg = r.ReadSingle();
            TargetId = r.ReadInt32();
            FrozenTargetId = r.ReadInt32();
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            StanceSeq = r.ReadInt32();
            ProcSeq = r.ReadInt32();
            StrikeSeq = r.ReadInt32();
            BurstSeq = r.ReadInt32();
            TornadoSeq = r.ReadInt32();
            TornadoDelayRemaining = r.ReadSingle();
            TornadoRemaining = r.ReadSingle();
            float ox = r.ReadSingle(), oy = r.ReadSingle();
            float dx = r.ReadSingle(), dy = r.ReadSingle();
            float dmgTimer = r.ReadSingle();
            short dmgTicks = r.ReadInt16();
            int burstTargetId = r.ReadInt32();
            float burstEase = r.ReadSingle();
            float burstPeakSpeed = r.ReadSingle();

            if (stage > (byte)LiShuwenFStage.FrozenHold
                || !(Timer >= 0f && Timer <= 10f)
                || !(accumDmg >= 0f && accumDmg <= 10000f)
                || TargetId < -1 || (TargetId >= 0 && sim.GetUnit(TargetId) == null)
                || FrozenTargetId < -1 || (FrozenTargetId >= 0 && sim.GetUnit(FrozenTargetId) == null)
                || burstTargetId < -1 || (burstTargetId >= 0 && sim.GetUnit(burstTargetId) == null)
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || StanceSeq < 0 || ProcSeq < 0 || StrikeSeq < 0 || BurstSeq < 0 || TornadoSeq < 0
                || !(TornadoDelayRemaining >= 0f && TornadoDelayRemaining <= 10f)
                || !(TornadoRemaining >= 0f && TornadoRemaining <= 10f)
                || !float.IsFinite(ox) || !float.IsFinite(oy)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || !(dmgTimer >= 0f && dmgTimer <= 10f)
                || dmgTicks < 0 || dmgTicks > 1000
                || !(burstEase >= -1f && burstEase <= 10f)
                || !(burstPeakSpeed >= 0f && burstPeakSpeed <= 20000f))
                throw new InvalidDataException("Bad LiShuwenF state.");

            Stage = (LiShuwenFStage)stage;
            AccumulatedDamage = accumDmg;
            var s = new Vector2(sx, sy);
            StrikeDir = s.LengthSquared() > 1e-6f ? Vector2.Normalize(s) : default;
            TornadoOrigin = new Vector2(ox, oy);
            var d = new Vector2(dx, dy);
            TornadoDir = d.LengthSquared() > 1e-6f ? Vector2.Normalize(d) : default;
            tornadoDamageTimer = dmgTimer;
            tornadoDamageTicksDone = dmgTicks;
            tornadoBurstTargetId = burstTargetId;
            tornadoBurstEaseElapsed = burstEase;
            tornadoBurstPeakSpeed = burstPeakSpeed;
            burstKbRemBeforeTick = -1f;
            tornadoBurstTick = -1;
            procTick = -1;
            counterTargetId = -1;
        }
    }
}
