using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa F (vespa_f — Lightning Fast): 1.0s castpoint (static pose), 32s cooldown.
    /// Grants a 3s non-dispellable speed surge locked at 1500 move speed (immune to slows).
    /// Every 400 units traveled grants +1 Lightning Fast stack (max 5). Coming within 175 units of
    /// an enemy with at least 3 stacks (after movement or after finishing a skill/dash) consumes all
    /// stacks (ending the speed buff) and performs one ultra-fast LVL 1 piercing slash dash through
    /// the target per stack (with a brief 0.1s stand-and-turn pause between consecutive dashes),
    /// dealing 0.95x AGI + 1 Tremor to every enemy along each narrow line.
    /// </summary>
    public sealed class VespaF : Ability
    {
        public const string Name = "vespa_f";
        const float PassOvershoot = 360f;
        const float OrbitalOffsetRatio = 0.28f;
        const float FlurryMaxTargetJump = 450f;
        const float FlurryMaxLeashExtra = 300f;

        public int CombatLevel { get; set; } = 1;
        public float BuffDuration { get; private set; } = 3f;
        public float FixedMoveSpeed { get; private set; } = 1500f;
        public float DistancePerStack { get; private set; } = 400f;
        public int MaxStacks { get; private set; } = 5;
        public int MinTriggerStacks { get; private set; } = 3;
        public float TriggerRadius { get; private set; } = 175f;
        public float StandResetTime { get; private set; } = 0.5f;
        public float DashDistance { get; private set; } = 700f;
        public float DashSpeed { get; private set; } = 8400f;
        public float PassPauseDuration { get; private set; } = 0.1f;
        public float HitRadius { get; private set; } = 115f;
        public float CollisionRadius { get; private set; } = 95f;
        public float DamageMultiplier { get; private set; } = 0.95f;
        public float FinisherDamageMultiplier { get; private set; } = 1.75f;
        public int TremorStacks { get; private set; } = 1;

        public float BuffRemaining { get; private set; }
        public int Stacks { get; private set; }
        public float DistanceAccum { get; private set; }
        public float StandTime { get; private set; }
        public bool WasMoving { get; private set; }
        public bool HasMovedOnce { get; private set; }
        public bool HasLastPos { get; private set; }
        public Vector2 LastPos { get; private set; }

        public int TotalPasses { get; private set; }
        public int CompletedPasses { get; private set; }
        public int RemainingPasses { get; private set; }
        public int PassIndex { get; private set; }
        public float PassPauseRemaining { get; private set; }
        public int FlurryTargetId { get; private set; } = -1;
        Vector2 flurryTargetPos;
        long flurryStartTeleportTick = -1;
        long flurryStartBlinkTick = -1;
        public Vector2 LastPassStart { get; private set; }
        public Vector2 LastPassDir { get; private set; }
        public long LastPassTick { get; private set; } = -1;
        public long LastMoveBurstTick { get; private set; } = -1;
        public Vector2 MoveBurstDir { get; private set; }
        public long LastFinisherTick { get; private set; } = -1;
        public int LastFinisherTargetId { get; private set; } = -1;
        public Vector2 LastFinisherPos { get; private set; }

        public bool BuffActive => BuffRemaining > 1e-4f;
        public bool FlurryActive => RemainingPasses > 0 || FlurryTargetId >= 0 || PassPauseRemaining > 1e-4f;
        public bool HasFreePathing(Unit caster) =>
            BuffActive && VespaTalents.HasMaximizeSpeed(caster);
        internal override bool GrantsFreePathingActive(Unit caster) => HasFreePathing(caster);
        bool flurryHitDealt;

        internal static bool HitDealtSkillDamage(Simulation sim, Unit caster, Unit target, float dealt, float rawAmount) =>
            sim.IsAuthority
                ? dealt > 0f
                : rawAmount > 0f && caster != null && caster.OutgoingDamageMultiplier > 0f
                    && sim.CanHitEnemy(caster, target, isDirect: true)
                    && !sim.WasHitCountered(caster, target, 0f);

        internal static void OnSkillDamageDealt(Unit caster)
        {
            if (!VespaTalents.HasMaximizeSpeed(caster)) return;
            var f = Of(caster);
            if (f != null && f.CooldownRemaining > 0f)
                f.CooldownRemaining = Math.Max(0f, f.CooldownRemaining - VespaTalents.MaximizeSpeedCooldownReduction);
        }

        public static VespaF Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 8 && unit.Abilities[8] is VespaF f)
                return f;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaF found) return found;
            return null;
        }

        public static VespaF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaF
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time", 1f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 32f),
                BuffDuration = Kv1.Float(values, "buff_duration", 3f),
                FixedMoveSpeed = Kv1.Float(values, "fixed_move_speed", 1500f),
                DistancePerStack = Kv1.Float(values, "distance_per_stack", 400f),
                MaxStacks = Math.Max(1, (int)Kv1.Float(values, "max_stacks", 5f)),
                MinTriggerStacks = Math.Max(1, (int)Kv1.Float(values, "min_trigger_stacks", 3f)),
                TriggerRadius = Kv1.Float(values, "trigger_radius", 175f),
                StandResetTime = Kv1.Float(values, "stand_reset_time", 0.5f),
                DashDistance = Kv1.Float(values, "dash_distance", 700f),
                DashSpeed = Kv1.Float(values, "dash_speed", 8400f),
                PassPauseDuration = Kv1.Float(values, "pass_pause_duration", 0.1f),
                HitRadius = Kv1.Float(values, "hit_radius", 115f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 95f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 0.95f),
                FinisherDamageMultiplier = Kv1.Float(values, "finisher_damage_multiplier", 1.75f),
                TremorStacks = (int)Kv1.Float(values, "tremor_stacks", 1f),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;

        public override (int current, int max) SlotCounter(Unit caster) =>
            BuffActive ? (Stacks, MaxStacks) : (0, 0);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (BuffActive && BuffDuration > 0f)
            {
                remainingSeconds = BuffRemaining;
                return Math.Clamp(BuffRemaining / BuffDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            BuffRemaining = BuffDuration;
            Stacks = 0;
            DistanceAccum = 0f;
            StandTime = 0f;
            WasMoving = false;
            HasMovedOnce = false;
            HasLastPos = true;
            LastPos = caster.Position;
            TotalPasses = 0;
            CompletedPasses = 0;
            RemainingPasses = 0;
            PassIndex = 0;
            PassPauseRemaining = 0f;
            FlurryTargetId = -1;
            flurryTargetPos = default;
            flurryStartTeleportTick = -1;
            flurryStartBlinkTick = -1;
            flurryHitDealt = false;

            if (sim.IsAuthority)
            {
                var mod = sim.ApplyModifier<LightningFastModifier>(caster, caster, BuffDuration, isDirect: true);
                if (mod != null)
                {
                    mod.Stacks = 0;
                    mod.MaxStacks = MaxStacks;
                    mod.MinTriggerStacks = MinTriggerStacks;
                    mod.FixedMoveSpeed = FixedMoveSpeed;
                    mod.TotalDuration = BuffDuration;
                    mod.Remaining = BuffDuration;
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!BuffActive) return;

            bool wasFreePathing = HasFreePathing(caster);
            BuffRemaining -= dt;
            if (BuffRemaining <= 1e-4f || !caster.IsAlive)
            {
                ClearBuff(caster);
                if (wasFreePathing && caster.IsAlive)
                    sim.SettleAfterFreePathing(caster);
                return;
            }

            var mod = LightningFastModifier.Of(caster);
            if (mod != null)
            {
                mod.Stacks = Stacks;
                mod.Remaining = BuffRemaining;
            }
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (!BuffActive || !caster.IsAlive) return;

            float dt = Simulation.TickDt * caster.TimeScale;
            var prevPos = HasLastPos ? LastPos : caster.Position;
            bool teleported = (caster.LastTeleportTick >= 0 && (caster.LastTeleportTick == sim.Tick || caster.LastTeleportTick == sim.Tick - 1))
                || (caster.LastBlinkTick >= 0 && (caster.LastBlinkTick == sim.Tick || caster.LastBlinkTick == sim.Tick - 1));
            var delta = teleported ? Vector2.Zero : caster.Position - prevPos;
            float stepDist = delta.Length();
            LastPos = caster.Position;
            HasLastPos = true;

            // Movement-start burst: triggers on first movement under buff, and again after standing still >= 0.5s.
            bool moving = stepDist > 0.05f;
            if (!moving)
            {
                StandTime += dt;
                WasMoving = false;
            }
            else
            {
                if (!HasMovedOnce || (!WasMoving && StandTime >= StandResetTime - 1e-4f))
                {
                    LastMoveBurstTick = sim.Tick;
                    MoveBurstDir = delta / stepDist;
                }
                HasMovedOnce = true;
                WasMoving = true;
                StandTime = 0f;
            }

            if (DistancePerStack > 1e-3f && Stacks < MaxStacks)
            {
                DistanceAccum += stepDist;
                while (DistanceAccum >= DistancePerStack && Stacks < MaxStacks)
                {
                    DistanceAccum -= DistancePerStack;
                    Stacks++;
                }
            }

            var mod = LightningFastModifier.Of(caster);
            if (mod != null)
            {
                mod.Stacks = Stacks;
                mod.Remaining = BuffRemaining;
            }

            // Trigger flurry immediately after walking OR finishing any skill/dash (Q/Q2/W/E/E2/T)
            // whenever an enemy is within TriggerRadius with >= MinTriggerStacks.
            if (Stacks >= MinTriggerStacks && !caster.IsStunned && caster.Casting == null && caster.Dash == null
                && caster.LockRemaining <= 0f && !caster.IsComboAnchored
                && !caster.HasActionBlocker && !caster.IsHiddenByItem)
            {
                Unit closest = null;
                float bestDistSq = TriggerRadius * TriggerRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    var seen = sim.SeenPosition(caster, u);
                    float dSq = Vector2.DistanceSquared(caster.Position, seen);
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        closest = u;
                    }
                }
                if (closest != null)
                {
                    bool wasFreePathing = HasFreePathing(caster);
                    TotalPasses = Stacks;
                    CompletedPasses = 0;
                    RemainingPasses = Stacks;
                    PassIndex = 0;
                    FlurryTargetId = closest.Id;
                    flurryTargetPos = sim.SeenPosition(caster, closest);
                    flurryStartTeleportTick = closest.LastTeleportTick;
                    flurryStartBlinkTick = closest.LastBlinkTick;
                    ClearBuff(caster);
                    LaunchNextPass(sim, caster);
                    if (wasFreePathing && caster.Dash == null)
                        sim.SettleAfterFreePathing(caster);
                }
            }
        }

        internal override bool BlocksOrder(Unit caster, Order order) => PassPauseRemaining > 1e-4f;
        internal override bool BlocksActions(Unit caster) => PassPauseRemaining > 1e-4f;

        bool HasFlurryTargetEscaped(Simulation sim, Unit caster)
        {
            if (FlurryTargetId < 0) return false;
            var target = sim.GetUnit(FlurryTargetId);
            // Dead target preserves cached death spot so 5-stack flurry still finishes lightning strike there.
            if (target == null || !target.IsAlive) return false;
            if (target.LastTeleportTick != flurryStartTeleportTick || target.LastBlinkTick != flurryStartBlinkTick)
                return true;
            if (!sim.IsVisibleToTeam(target, caster.Team))
                return true;
            var seen = sim.SeenPosition(caster, target);
            if (Vector2.DistanceSquared(seen, flurryTargetPos) > FlurryMaxTargetJump * FlurryMaxTargetJump)
                return true;
            float maxLeash = DashDistance + FlurryMaxLeashExtra;
            if (Vector2.DistanceSquared(caster.Position, seen) > maxLeash * maxLeash)
                return true;
            return false;
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (!FlurryActive || displaced == null || displaced.Id != FlurryTargetId || !displaced.IsAlive) return;
            CancelFlurry();
            if (owner?.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < owner.Abilities.Count
                && owner.Abilities[dash.AbilityIndex] == this)
            {
                sim.EndDash(owner, DashEnd.Interrupted);
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (PassPauseRemaining <= 1e-4f) return false;
            if (!caster.IsAlive || caster.IsStunned || RemainingPasses <= 0 || HasFlurryTargetEscaped(sim, caster))
            {
                CancelFlurry();
                return false;
            }
            caster.MoveTarget = null;
            ComputeNextPassGeometry(sim, caster, out var aimDir, out _);
            Simulation.Face(caster, aimDir, instant: false);
            PassPauseRemaining -= dt;
            if (PassPauseRemaining <= 1e-4f)
            {
                PassPauseRemaining = 0f;
                LaunchNextPass(sim, caster);
            }
            return true;
        }

        void ComputeNextPassGeometry(Simulation sim, Unit caster, out Vector2 dir, out float passDist)
        {
            var target = sim.GetUnit(FlurryTargetId);
            passDist = DashDistance;
            bool hasTargetPos = false;
            Vector2 targetPos = default;
            if (target != null && target.IsAlive)
            {
                targetPos = sim.SeenPosition(caster, target);
                if (Vector2.DistanceSquared(targetPos, flurryTargetPos) <= FlurryMaxTargetJump * FlurryMaxTargetJump)
                    flurryTargetPos = targetPos;
                hasTargetPos = true;
            }
            else if (FlurryTargetId >= 0)
            {
                targetPos = flurryTargetPos;
                hasTargetPos = true;
            }

            if (hasTargetPos)
            {
                var fallback = PassIndex == 0
                    ? Simulation.SafeForward(caster)
                    : (LastPassDir.LengthSquared() > 1e-6f ? -LastPassDir : -Simulation.SafeForward(caster));
                var rawDir = Simulation.SafeDirection(caster.Position, targetPos, fallback, out double distToTarget);
                if (PassIndex > 0)
                {
                    // Consistent clockwise chord offset (< HitRadius) rotates ~32-36 deg per pass around the target,
                    // carving a dramatic 5-pointed star/circle around the enemy while still reliably hitting every pass.
                    var perp = new Vector2(rawDir.Y, -rawDir.X);
                    float maxSafeOffset = Math.Max(20f, HitRadius - 12f);
                    float side = Math.Clamp((float)distToTarget * OrbitalOffsetRatio, 28f, maxSafeOffset);
                    dir = Simulation.SafeDirection(caster.Position, targetPos + perp * side, rawDir, out _);
                    float closestAlong = (float)Math.Sqrt(Math.Max(0.0, distToTarget * distToTarget - side * side));
                    passDist = Math.Clamp(closestAlong + PassOvershoot, DashDistance * 0.80f, DashDistance * 1.15f);
                }
                else
                {
                    dir = rawDir;
                    passDist = Math.Clamp((float)distToTarget + PassOvershoot, DashDistance * 0.65f, DashDistance * 1.10f);
                }
            }
            else
            {
                dir = PassIndex == 0
                    ? Simulation.SafeForward(caster)
                    : (LastPassDir.LengthSquared() > 1e-6f ? -LastPassDir : -Simulation.SafeForward(caster));
            }
        }

        void LaunchNextPass(Simulation sim, Unit caster)
        {
            if (RemainingPasses <= 0 || !caster.IsAlive || caster.IsStunned || HasFlurryTargetEscaped(sim, caster))
            {
                CancelFlurry();
                return;
            }

            RemainingPasses--;
            PassPauseRemaining = 0f;
            ComputeNextPassGeometry(sim, caster, out var dir, out float passDist);

            LastPassStart = caster.Position;
            LastPassDir = dir;
            LastPassTick = sim.Tick;
            PassIndex++;

            Simulation.Face(caster, dir, instant: true);
            caster.Knockback = null;
            var dp = new DashParams
            {
                Duration = DashSpeed > 0f ? passDist / DashSpeed + 0.08f : 0.25f,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = false,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            sim.StartDash(caster, this, caster.Position + dir * passDist, DashSpeed, dp);
            if (caster.Dash == null)
                CancelFlurry();
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (target.Id == FlurryTargetId)
                flurryTargetPos = target.Position;
            float raw = caster.Agility * DamageMultiplier;
            float dealt = sim.ApplyMagicalDamage(caster, target, raw);
            if (sim.WasHitCountered(caster, target, dealt)) return;
            if (!flurryHitDealt && (caster.Dash == null || !caster.Dash.Parried) && HitDealtSkillDamage(sim, caster, target, dealt, raw))
            {
                flurryHitDealt = true;
                OnSkillDamageDealt(caster);
            }
            VespaD.ApplyTremor(sim, caster, target, TremorStacks);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            bool interrupted = reason == DashEnd.Stunned || reason == DashEnd.Collide || reason == DashEnd.Parried
                || reason == DashEnd.Blocked || reason == DashEnd.Interrupted || (dash != null && dash.Parried)
                || !caster.IsAlive || caster.IsStunned || HasFlurryTargetEscaped(sim, caster);
            if (!interrupted)
                CompletedPasses++;
            if (interrupted || RemainingPasses <= 0)
            {
                if (!interrupted && CompletedPasses >= MaxStacks)
                {
                    var target = sim.GetUnit(FlurryTargetId);
                    if (target != null && sim.CanHitEnemy(caster, target, isDirect: false))
                    {
                        var seen = sim.SeenPosition(caster, target);
                        flurryTargetPos = target.Position;
                        float maxRange = DashDistance + HitRadius;
                        if (Vector2.DistanceSquared(caster.Position, seen) <= maxRange * maxRange)
                        {
                            var dir = Simulation.SafeDirection(caster.Position, seen, Simulation.SafeForward(caster), out _);
                            float rawFin = caster.Agility * FinisherDamageMultiplier;
                            var def = sim.ResolveDefense(target, EffectiveCombatLevel(caster), dir, caster.Position, canParry: false, out _, seen,
                                blockedDamage: sim.EstimateHitDamage(caster, target, rawFin, magical: true), attacker: caster);
                            if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                            {
                                float dealtFin = sim.ApplyMagicalDamage(caster, target, rawFin);
                                if (!sim.WasHitCountered(caster, target, dealtFin))
                                {
                                    if (!flurryHitDealt && HitDealtSkillDamage(sim, caster, target, dealtFin, rawFin))
                                    {
                                        flurryHitDealt = true;
                                        OnSkillDamageDealt(caster);
                                    }
                                    VespaD.TriggerTremorBurst(sim, caster, target);
                                    LastFinisherTick = sim.Tick;
                                    LastFinisherTargetId = target.Id;
                                    LastFinisherPos = target.Position;
                                }
                            }
                        }
                    }
                    else if (FlurryTargetId >= 0)
                    {
                        LastFinisherTick = sim.Tick;
                        LastFinisherTargetId = -1;
                        LastFinisherPos = flurryTargetPos;
                    }
                }
                CancelFlurry();
                return;
            }
            if (PassPauseDuration > 1e-4f)
            {
                PassPauseRemaining = PassPauseDuration;
                caster.MoveTarget = null;
                ComputeNextPassGeometry(sim, caster, out var aimDir, out _);
                Simulation.Face(caster, aimDir, instant: false);
                return;
            }
            LaunchNextPass(sim, caster);
        }

        void ClearBuff(Unit caster)
        {
            BuffRemaining = 0f;
            Stacks = 0;
            DistanceAccum = 0f;
            StandTime = 0f;
            WasMoving = false;
            HasMovedOnce = false;
            HasLastPos = false;
            flurryHitDealt = false;
            if (caster != null)
                caster.modifiers.RemoveAll(m => m is LightningFastModifier);
        }

        void CancelFlurry()
        {
            TotalPasses = 0;
            CompletedPasses = 0;
            RemainingPasses = 0;
            PassIndex = 0;
            PassPauseRemaining = 0f;
            FlurryTargetId = -1;
            flurryTargetPos = default;
            flurryStartTeleportTick = -1;
            flurryStartBlinkTick = -1;
            flurryHitDealt = false;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => CancelFlurry();

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ClearBuff(caster);
            CancelFlurry();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearBuff(caster);
            CancelFlurry();
            LastPassTick = -1;
            LastMoveBurstTick = -1;
            LastFinisherTick = -1;
            LastFinisherTargetId = -1;
            LastFinisherPos = default;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => CancelFlurry();

        internal override bool HasSnapshotState =>
            BuffRemaining > 0f || Stacks != 0 || DistanceAccum != 0f || StandTime != 0f
            || WasMoving || HasMovedOnce || HasLastPos || LastPos != default
            || TotalPasses != 0 || CompletedPasses != 0 || RemainingPasses != 0 || PassIndex != 0
            || PassPauseRemaining > 0f || FlurryTargetId >= 0 || flurryTargetPos != default
            || flurryStartTeleportTick >= 0 || flurryStartBlinkTick >= 0 || flurryHitDealt
            || LastPassStart != default || LastPassDir != default || LastPassTick >= 0
            || LastMoveBurstTick >= 0 || MoveBurstDir != default
            || LastFinisherTick >= 0 || LastFinisherTargetId >= 0 || LastFinisherPos != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(BuffRemaining);
            w.Write(Stacks);
            w.Write(DistanceAccum);
            w.Write(StandTime);
            byte flags = (byte)((WasMoving ? 1 : 0) | (HasMovedOnce ? 2 : 0) | (HasLastPos ? 4 : 0) | (flurryHitDealt ? 8 : 0));
            w.Write(flags);
            w.Write(LastPos.X);
            w.Write(LastPos.Y);
            w.Write(TotalPasses);
            w.Write(CompletedPasses);
            w.Write(RemainingPasses);
            w.Write(PassIndex);
            w.Write(PassPauseRemaining);
            w.Write(FlurryTargetId);
            w.Write(flurryTargetPos.X);
            w.Write(flurryTargetPos.Y);
            w.Write(flurryStartTeleportTick);
            w.Write(flurryStartBlinkTick);
            w.Write(LastPassStart.X);
            w.Write(LastPassStart.Y);
            w.Write(LastPassDir.X);
            w.Write(LastPassDir.Y);
            w.Write(LastPassTick);
            w.Write(LastMoveBurstTick);
            w.Write(MoveBurstDir.X);
            w.Write(MoveBurstDir.Y);
            w.Write(LastFinisherTick);
            w.Write(LastFinisherTargetId);
            w.Write(LastFinisherPos.X);
            w.Write(LastFinisherPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            BuffRemaining = r.ReadSingle();
            Stacks = r.ReadInt32();
            DistanceAccum = r.ReadSingle();
            StandTime = r.ReadSingle();
            byte flags = r.ReadByte();
            WasMoving = (flags & 1) != 0;
            HasMovedOnce = (flags & 2) != 0;
            HasLastPos = (flags & 4) != 0;
            flurryHitDealt = (flags & 8) != 0;
            LastPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            TotalPasses = r.ReadInt32();
            CompletedPasses = r.ReadInt32();
            RemainingPasses = r.ReadInt32();
            PassIndex = r.ReadInt32();
            PassPauseRemaining = r.ReadSingle();
            FlurryTargetId = r.ReadInt32();
            flurryTargetPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            flurryStartTeleportTick = r.ReadInt64();
            flurryStartBlinkTick = r.ReadInt64();
            LastPassStart = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastPassDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastPassTick = r.ReadInt64();
            LastMoveBurstTick = r.ReadInt64();
            MoveBurstDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            LastFinisherTick = r.ReadInt64();
            LastFinisherTargetId = r.ReadInt32();
            LastFinisherPos = new Vector2(r.ReadSingle(), r.ReadSingle());

            if (!(BuffRemaining >= 0f && BuffRemaining <= 60f) || Stacks < 0 || Stacks > 20
                || !(DistanceAccum >= 0f && DistanceAccum <= 10000f)
                || !(StandTime >= 0f && StandTime <= 60f)
                || !Simulation.IsFinite(LastPos)
                || TotalPasses < 0 || TotalPasses > 20 || CompletedPasses < 0 || CompletedPasses > 20
                || RemainingPasses < 0 || RemainingPasses > 20 || PassIndex < 0 || PassIndex > 20
                || !(PassPauseRemaining >= 0f && PassPauseRemaining <= 10f)
                || FlurryTargetId < -1 || (FlurryTargetId >= 0 && sim.GetUnit(FlurryTargetId) == null)
                || !Simulation.IsFinite(flurryTargetPos)
                || flurryStartTeleportTick < -1 || flurryStartTeleportTick > sim.Tick
                || flurryStartBlinkTick < -1 || flurryStartBlinkTick > sim.Tick
                || !Simulation.IsFinite(LastPassStart) || !Simulation.IsFinite(LastPassDir)
                || LastPassTick < -1 || LastPassTick > sim.Tick
                || LastMoveBurstTick < -1 || LastMoveBurstTick > sim.Tick
                || !Simulation.IsFinite(MoveBurstDir)
                || LastFinisherTick < -1 || LastFinisherTick > sim.Tick
                || LastFinisherTargetId < -1 || (LastFinisherTargetId >= 0 && sim.GetUnit(LastFinisherTargetId) == null)
                || !Simulation.IsFinite(LastFinisherPos))
                throw new InvalidDataException("Bad VespaF state.");
        }

        internal override void ResetSnapshotState()
        {
            BuffRemaining = 0f;
            Stacks = 0;
            DistanceAccum = 0f;
            StandTime = 0f;
            WasMoving = false;
            HasMovedOnce = false;
            HasLastPos = false;
            LastPos = default;
            TotalPasses = 0;
            CompletedPasses = 0;
            RemainingPasses = 0;
            PassIndex = 0;
            PassPauseRemaining = 0f;
            FlurryTargetId = -1;
            flurryTargetPos = default;
            flurryStartTeleportTick = -1;
            flurryStartBlinkTick = -1;
            flurryHitDealt = false;
            LastPassStart = default;
            LastPassDir = default;
            LastPassTick = -1;
            LastMoveBurstTick = -1;
            MoveBurstDir = default;
            LastFinisherTick = -1;
            LastFinisherTargetId = -1;
            LastFinisherPos = default;
        }
    }
}
