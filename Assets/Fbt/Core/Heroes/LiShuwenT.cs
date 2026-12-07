using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LiShuwenTStage : byte
    {
        None = 0,
        Walk = 1,
        Charge = 2,
        Burst = 3,
    }

    /// <summary>
    /// Li Shuwen T (li_shuwen_t — One-Inch Punch / Cun Jin):
    /// Direct point-blank cast: plants his feet (resisting knockbacks), raises his right fist with a crimson qi flash,
    /// and unleashes a 4-tick escalating no-LVL shockwave cone (340 u) scaling with Agility + Strength, applying
    /// 4 shred stacks via <see cref="LiShuwenD"/> and blasting enemies backward.
    /// </summary>
    public sealed class LiShuwenT : Ability, ISameTickStunGuardAbility
    {
        public const string Name = "li_shuwen_t";

        public const short CueChargeStart = 1;
        public const short CueCrimsonFlash = 2;
        public const short CuePunchJab = 3;
        public const short CueBurstTickBase = 10; // 10 + tickIndex (0..2)
        public const short CueBurstFinal = 20;
        public const short CueLockedBurstTickBase = 30; // 30 + tickIndex (0..2)
        public const short CueLockedBurstFinal = 40;
        public const short CueVictimHitBase = 100; // 100 + tickIndex * 64 + (victimId & 63)
        public const short CueLockedVictimHitBase = 1000; // 1000 + tickIndex * 64 + (victimId & 63)

        static readonly float[] EscalatingWeights = { 0.15f, 0.20f, 0.25f, 0.40f };

        public const float BackstabMultiplier = 1.5f;

        public int CombatLevel { get; set; } = 0;
        public float WalkDuration { get; private set; } = 3.0f;
        public float WalkMoveSpeed { get; private set; } = 170f;
        public float DamageReduction { get; private set; } = 0f;
        public float TriggerRadius { get; private set; } = 105f;
        public float ManualSnapRadius { get; private set; } = 250f;
        public float ChargeDuration { get; private set; } = 0.928f;
        public float ChargeFlashDelay { get; private set; } = 0.064f;
        public float PostJabDelay { get; private set; } = 0.48f;
        public float ChargeLeashRange { get; private set; } = 330f;
        public int BurstTicks { get; private set; } = 4;
        public float BurstTickInterval { get; private set; } = 0.068f;
        public float RecoveryDuration { get; private set; } = 0.208f;
        public float ConeLength { get; private set; } = 400f;
        public float ConeNearWidth { get; private set; } = 135f;
        public float ConeFarWidth { get; private set; } = 220f;
        public float DamageMultiplier { get; private set; } = 6.0f;
        public float FirstHitStunDuration { get; private set; } = 0.3f;
        public float TickStunDuration { get; private set; } = 0.22f;
        public float FinalStunDuration { get; private set; } = 0.85f;
        public float KnockbackDistance { get; private set; } = 580f;
        public float KnockbackDuration { get; private set; } = 0.30f;
        public float HarmonySlowBasePercent { get; private set; } = 25f;
        public float HarmonySlowMaxPercent { get; private set; } = 95f;

        public LiShuwenTStage Stage { get; private set; }
        public bool Active => Stage != LiShuwenTStage.None;
        public float Timer { get; private set; }
        public bool FlashEmitted { get; private set; }
        public bool JabEmitted { get; private set; }
        public int BurstTicksDone { get; private set; }
        public int PrimaryTargetId { get; private set; } = -1;
        public int LockedTargetId { get; private set; } = -1;
        public Vector2 StrikeDir { get; private set; }

        public float DestructionJabRange => TriggerRadius + 45f;

        public float HarmonySlowPercentFor(Unit caster)
        {
            float harmony = LiShuwenD.Of(caster)?.Harmony ?? 0f;
            return Math.Clamp(HarmonySlowBasePercent + harmony, 0f, HarmonySlowMaxPercent);
        }

        public static LiShuwenT Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 7 && unit.Abilities[7] is LiShuwenT t)
                return t;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenT found) return found;
            return null;
        }

        public static LiShuwenT FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenT
            {
                CombatLevel = Math.Max(0, (int)Kv1.Float(kv, "CombatLevel", 0f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 26.3f),
                WalkDuration = Math.Max(0.2f, Kv1.Float(values, "walk_duration", 3.0f)),
                WalkMoveSpeed = Math.Max(40f, Kv1.Float(values, "walk_move_speed", 170f)),
                DamageReduction = Math.Clamp(Kv1.Float(values, "damage_reduction_percent", 0f) / 100f, 0f, 0.9f),
                TriggerRadius = Math.Max(40f, Kv1.Float(values, "trigger_radius", 105f)),
                ManualSnapRadius = Math.Max(60f, Kv1.Float(values, "manual_snap_radius", 250f)),
                ChargeDuration = Math.Max(0.1f, Kv1.Float(values, "charge_duration", 0.928f)),
                ChargeFlashDelay = Math.Max(0.04f, Kv1.Float(values, "charge_flash_delay", 0.064f)),
                PostJabDelay = Math.Max(0.05f, Kv1.Float(values, "post_jab_delay", 0.48f)),
                ChargeLeashRange = Math.Max(80f, Kv1.Float(values, "charge_leash_range", 330f)),
                BurstTicks = Math.Clamp((int)Kv1.Float(values, "burst_ticks", 4f), 1, 8),
                BurstTickInterval = Math.Max(0.03f, Kv1.Float(values, "burst_tick_interval", 0.068f)),
                RecoveryDuration = Math.Max(0f, Kv1.Float(values, "recovery_duration", 0.208f)),
                ConeLength = Math.Max(120f, Kv1.Float(values, "cone_length", 400f)),
                ConeNearWidth = Math.Max(60f, Kv1.Float(values, "cone_near_width", 135f)),
                ConeFarWidth = Math.Max(80f, Kv1.Float(values, "cone_far_width", 220f)),
                DamageMultiplier = Math.Max(0f, Kv1.Float(values, "damage_multiplier", 6.0f)),
                FirstHitStunDuration = Math.Max(0f, Kv1.Float(values, "first_hit_stun_duration", 0.3f)),
                TickStunDuration = Math.Max(0f, Kv1.Float(values, "tick_stun_duration", 0.22f)),
                FinalStunDuration = Math.Max(0f, Kv1.Float(values, "final_stun_duration", 0.85f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(values, "knockback_distance", 580f)),
                KnockbackDuration = Math.Max(0f, Kv1.Float(values, "knockback_duration", 0.30f)),
                HarmonySlowBasePercent = Math.Clamp(Kv1.Float(values, "harmony_slow_base_percent", 25f), 0f, 100f),
                HarmonySlowMaxPercent = Math.Clamp(Kv1.Float(values, "harmony_slow_max_percent", 95f), 0f, 100f),
            };
        }

        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (LiShuwenTalents.HasOneInchPower(caster) ? LiShuwenTalents.OneInchDamageBonus : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override bool RequiresUnitTarget => true;
        public override bool RequiresUnitTargetFor(Unit caster) => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override float UnitCastRangeFor(Unit caster) => ManualSnapRadius;
        public override float RangeHint => ConeLength;
        public override float RangeHintFor(Unit caster) => ConeLength;
        public override bool AimOnHudClick => true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null) return true;
            return sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) => Stage == LiShuwenTStage.None;
        internal override bool BlocksActions(Unit caster) => Stage == LiShuwenTStage.Charge || Stage == LiShuwenTStage.Burst;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) => owner != null && owner == target && Active;
        internal override bool IgnoresStunDuringActive(Unit caster) => Active && LiShuwenTalents.HasGrandmasterFlow(caster);
        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            Active && LiShuwenTalents.HasGrandmasterFlow(target);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Unit snap = null;
            if (target.Unit != null && target.Unit.IsAlive && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleToTeam(target.Unit, caster.Team)
                && Vector2.Distance(caster.Position, sim.SeenPosition(caster, target.Unit)) <= ManualSnapRadius + Simulation.HullRadius)
            {
                snap = target.Unit;
            }
            else if (target.Unit == null)
            {
                snap = FindNearestEnemy(sim, caster, ManualSnapRadius);
            }

            var aim = snap != null
                ? sim.SeenPosition(caster, snap)
                : (target.Unit != null ? sim.SeenPosition(caster, target.Unit) : target.Point);
            BeginCharge(sim, caster, snap, aim);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage != LiShuwenTStage.Charge && Stage != LiShuwenTStage.Burst) return false;
            if (!caster.IsAlive)
            {
                StopAll(sim, caster);
                return false;
            }

            if (Stage == LiShuwenTStage.Charge)
            {
                float elapsed = ChargeDuration - Timer;
                // Keep facing locked primary target while within point-blank leash, cancel any knockback on caught target,
                // and take a tiny smooth closing step during the fist-raise beat so the punch lands flush against the chest (~86 u).
                if (PrimaryTargetId >= 0)
                {
                    var victim = sim.GetUnit(PrimaryTargetId);
                    if (victim != null && victim.IsAlive && victim.IsTargetable && !victim.IsHiddenByItem)
                    {
                        var seen = sim.SeenPosition(caster, victim);
                        var dir = Simulation.SafeDirection(caster.Position, seen, StrikeDir, out double dist);
                        if (dist <= ChargeLeashRange)
                        {
                            if (victim.Knockback != null && sim.CanHitEnemy(caster, victim, isDirect: true))
                                StopCaughtKnockback(sim, victim);
                            StrikeDir = dir;
                            Simulation.Face(caster, dir, instant: true);
                            const float ChestContactDistance = 86f;
                            if (elapsed < 0.176f && dist > ChestContactDistance)
                            {
                                float step = Math.Min((float)dist - ChestContactDistance, WalkMoveSpeed * 2.00f * dt);
                                if (step > 1e-3f)
                                {
                                    var desired = caster.Position + dir * step;
                                    if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(caster.Position, desired, out var safe))
                                        desired = safe;
                                    caster.Position = desired;
                                }
                            }
                        }
                    }
                }
                else
                {
                    TryCatchKnockedEnemyInCharge(sim, caster);
                }

                SyncHarmonySlow(sim, caster);

                Timer -= dt;
                float newElapsed = ChargeDuration - Timer;
                if (!FlashEmitted && newElapsed >= ChargeFlashDelay - 1e-4f && elapsed < ChargeDuration)
                {
                    FlashEmitted = true;
                    EmitCue(sim, caster, CueCrimsonFlash, caster.Position + StrikeDir * 58f);
                }
                float jabTime = Math.Max(ChargeFlashDelay + 0.04f, ChargeDuration - PostJabDelay);
                if (!JabEmitted && newElapsed >= jabTime - 1e-4f && elapsed < ChargeDuration)
                {
                    JabEmitted = true;
                    bool lockedDestructionTarget = false;
                    if (LiShuwenTalents.HasLethalShadow(caster))
                    {
                        var locked = FindDestructionJabTarget(sim, caster);
                        if (locked != null)
                        {
                            lockedDestructionTarget = true;
                            LockedTargetId = locked.Id;
                            StopCaughtKnockback(sim, locked);
                            if (FirstHitStunDuration > 0f)
                                sim.ApplyModifier<StunModifier>(locked, caster, FirstHitStunDuration, isDirect: true);
                        }
                    }
                    if (!lockedDestructionTarget && FirstHitStunDuration > 0f)
                    {
                        var dir = Simulation.SafeForwardOr(StrikeDir, Simulation.SafeForward(caster));
                        var right = new Vector2(-dir.Y, dir.X);
                        var units = sim.Units;
                        for (int i = 0; i < units.Count; i++)
                        {
                            var enemy = units[i];
                            if (!enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: true)) continue;
                            if (!IsInPointBlankJabRange(sim, caster, enemy, dir, right)) continue;
                            StopCaughtKnockback(sim, enemy);
                            sim.ApplyModifier<StunModifier>(enemy, caster, FirstHitStunDuration, isDirect: true);
                        }
                    }
                    EmitCue(sim, caster, CuePunchJab, caster.Position + StrikeDir * 58f);
                }

                if (Timer <= 1e-4f)
                {
                    ClearHarmonySlow(sim, caster);
                    Stage = LiShuwenTStage.Burst;
                    BurstTicksDone = 0;
                    ExecuteBurstTick(sim, caster);
                }
                return true;
            }

            // Stage == Burst
            Timer -= dt;
            if (Timer > 1e-4f) return true;

            if (BurstTicksDone < BurstTicks)
            {
                ExecuteBurstTick(sim, caster);
                return true;
            }

            StopAll(sim, caster);
            return false;
        }

        void BeginCharge(Simulation sim, Unit caster, Unit primaryTarget, Vector2 aimPoint)
        {
            RemoveStanceModifier(caster);
            ClearHarmonySlow(sim, caster);

            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();

            if (primaryTarget != null)
                StopCaughtKnockback(sim, primaryTarget);

            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            Stage = LiShuwenTStage.Charge;
            Timer = ChargeDuration;
            FlashEmitted = false;
            JabEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = primaryTarget != null ? primaryTarget.Id : -1;
            LockedTargetId = -1;
            StrikeDir = dir;

            if (sim.IsAuthority && (DamageReduction > 1e-4f || LiShuwenTalents.HasGrandmasterFlow(caster)))
            {
                float punchDur = ChargeDuration + Math.Max(0, BurstTicks - 1) * BurstTickInterval + RecoveryDuration + 0.05f;
                var mod = sim.ApplyModifier<LiShuwenTStanceModifier>(caster, caster, punchDur, isDirect: true);
                if (mod != null)
                {
                    mod.SlowMoveSpeed = -1f;
                    mod.DamageReduction = DamageReduction;
                    mod.TotalDuration = punchDur;
                    mod.Remaining = punchDur;
                }
            }

            SyncHarmonySlow(sim, caster);
            EmitCue(sim, caster, CueChargeStart, caster.Position);
        }

        void ExecuteBurstTick(Simulation sim, Unit caster)
        {
            int tickIndex = BurstTicksDone;
            bool isFinal = tickIndex + 1 >= BurstTicks;
            BurstTicksDone = tickIndex + 1;

            var dir = Simulation.SafeForwardOr(StrikeDir, Simulation.SafeForward(caster));
            StrikeDir = dir;
            Simulation.Face(caster, dir, instant: true);

            float weight = ResolveTickWeight(tickIndex, BurstTicks);
            float tickRaw = (caster.Agility + caster.Strength) * EffectiveDamageMultiplier(caster) * weight;
            int effLevel = EffectiveCombatLevel(caster);
            int defenseAttackLevel = effLevel > 0 ? Math.Min(6, effLevel + 1) : 0;

            if (LockedTargetId >= 0)
            {
                var locked = sim.GetUnit(LockedTargetId);
                if (locked == null || !locked.IsAlive)
                {
                    BurstTicksDone = BurstTicks;
                    Timer = RecoveryDuration;
                    return;
                }

                EmitCue(sim, caster, isFinal ? CueLockedBurstFinal : (short)(CueLockedBurstTickBase + tickIndex), dir);

                if (sim.CanHitEnemy(caster, locked, isDirect: true))
                {
                    var seen = sim.SeenPosition(caster, locked);
                    var hitDir = Simulation.SafeDirection(caster.Position, seen, dir, out _);
                    var def = sim.ResolveDefense(locked, defenseAttackLevel, hitDir, caster.Position, canParry: false, out _, seen,
                        blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, locked, tickRaw, caster.Position, backstabMultiplier: BackstabMultiplier), attacker: caster);
                    if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                    {
                        float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, locked, tickRaw,
                            isDirect: true, attackOrigin: caster.Position, multiTickOnRed2: false, sourceAbility: this, backstabMultiplier: BackstabMultiplier);
                        bool countered = sim.WasHitCountered(caster, locked, dealt);
                        if (!countered)
                        {
                            EmitCue(sim, caster, (short)(CueLockedVictimHitBase + tickIndex * 64 + (locked.Id & 63)), locked.Position);
                            ApplyBurstHitControl(sim, caster, locked, hitDir, isFinal, isDirect: true);
                        }
                    }
                }

                if (!locked.IsAlive)
                {
                    BurstTicksDone = BurstTicks;
                    Timer = RecoveryDuration;
                    return;
                }

                Timer = isFinal ? RecoveryDuration : BurstTickInterval;
                return;
            }

            EmitCue(sim, caster, isFinal ? CueBurstFinal : (short)(CueBurstTickBase + tickIndex), dir);

            var right = new Vector2(-dir.Y, dir.X);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive) continue;
                if (!IsInCone(sim, caster, enemy, dir, right, out float along)) continue;

                bool isDirect = enemy.Id == PrimaryTargetId || along <= TriggerRadius + 45f;
                if (!sim.CanHitEnemy(caster, enemy, isDirect: isDirect)) continue;

                var seen = sim.SeenPosition(caster, enemy);
                var def = sim.ResolveDefense(enemy, defenseAttackLevel, dir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, enemy, tickRaw, caster.Position, backstabMultiplier: BackstabMultiplier), attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, enemy, tickRaw,
                    isDirect: isDirect, attackOrigin: caster.Position, multiTickOnRed2: false, sourceAbility: this, backstabMultiplier: BackstabMultiplier);
                bool countered = sim.WasHitCountered(caster, enemy, dealt);
                if (countered) continue;

                EmitCue(sim, caster, (short)(CueVictimHitBase + tickIndex * 64 + (enemy.Id & 63)), enemy.Position);
                ApplyBurstHitControl(sim, caster, enemy, dir, isFinal, isDirect);
            }

            Timer = isFinal ? RecoveryDuration : BurstTickInterval;
        }

        void ApplyBurstHitControl(Simulation sim, Unit caster, Unit enemy, Vector2 knockDir, bool isFinal, bool isDirect)
        {
            if (!enemy.IsAlive) return;
            if (isFinal)
            {
                if (FinalStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, FinalStunDuration, isDirect: isDirect);
                if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                    LiShuwenTalents.ApplyScaledKnockback(sim, enemy, caster, knockDir, KnockbackDistance, KnockbackDuration,
                        height: 0f, isDirect: isDirect, source: this);
                return;
            }

            StopCaughtKnockback(sim, enemy);
            if (TickStunDuration > 0f)
                sim.ApplyModifier<StunModifier>(enemy, caster, TickStunDuration, isDirect: isDirect);
        }

        bool IsInCone(Simulation sim, Unit caster, Unit enemy, Vector2 dir, Vector2 right, out float along, bool useLivePos = false)
        {
            var pos = useLivePos ? enemy.Position : sim.SeenPosition(caster, enemy);
            var rel = pos - caster.Position;
            along = Vector2.Dot(rel, dir);
            if (along < -35f || along > ConeLength + Simulation.HullRadius) return false;

            float t = ConeLength > 1e-4f ? Math.Clamp(along / ConeLength, 0f, 1f) : 0f;
            float halfWidth = (ConeNearWidth + (ConeFarWidth - ConeNearWidth) * t) * 0.5f;
            float perp = MathF.Abs(Vector2.Dot(rel, right));
            return perp <= halfWidth + Simulation.HullRadius;
        }

        void TryCatchKnockedEnemyInCharge(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeForwardOr(StrikeDir, Simulation.SafeForward(caster));
            var right = new Vector2(-dir.Y, dir.X);
            float maxAlong = ManualSnapRadius + Simulation.HullRadius;
            float bestDistSq = float.MaxValue;
            Unit best = null;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive || enemy.Knockback == null) continue;
                if (!sim.CanHitEnemy(caster, enemy, isDirect: true) || !sim.IsVisibleToTeam(enemy, caster.Team)) continue;
                if (!IsInCone(sim, caster, enemy, dir, right, out float along, useLivePos: true) || along > maxAlong) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, enemy));
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = enemy;
                }
            }
            if (best == null) return;
            PrimaryTargetId = best.Id;
            StopCaughtKnockback(sim, best);
            var faceDir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, best), dir, out _);
            StrikeDir = faceDir;
            Simulation.Face(caster, faceDir, instant: true);
        }

        bool IsInPointBlankJabRange(Simulation sim, Unit caster, Unit enemy, Vector2 dir, Vector2 right)
        {
            if (!IsInCone(sim, caster, enemy, dir, right, out float along)) return false;
            float maxRange = DestructionJabRange;
            if (along > maxRange) return false;
            var seen = sim.SeenPosition(caster, enemy);
            return Vector2.DistanceSquared(caster.Position, seen) <= maxRange * maxRange;
        }

        Unit FindDestructionJabTarget(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeForwardOr(StrikeDir, Simulation.SafeForward(caster));
            var right = new Vector2(-dir.Y, dir.X);
            if (PrimaryTargetId >= 0)
            {
                var primary = sim.GetUnit(PrimaryTargetId);
                if (primary != null && primary.IsAlive && sim.CanHitEnemy(caster, primary, isDirect: true)
                    && IsInPointBlankJabRange(sim, caster, primary, dir, right))
                    return primary;
            }
            float bestDistSq = float.MaxValue;
            Unit best = null;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: true)) continue;
                if (!IsInPointBlankJabRange(sim, caster, enemy, dir, right)) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, enemy));
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = enemy;
                }
            }
            return best;
        }

        static void StopCaughtKnockback(Simulation sim, Unit victim)
        {
            if (victim == null || victim.Knockback == null) return;
            victim.Knockback = null;
            sim.SettleUnit(victim);
        }

        void SyncHarmonySlow(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority) return;
            if (Stage != LiShuwenTStage.Charge || !LiShuwenTalents.HasGrandmasterFlow(caster))
            {
                ClearHarmonySlow(sim, caster);
                return;
            }

            float slowPercent = HarmonySlowPercentFor(caster);
            var dir = Simulation.SafeForwardOr(StrikeDir, Simulation.SafeForward(caster));
            var right = new Vector2(-dir.Y, dir.X);
            float remain = Math.Max(Timer, Simulation.TickDt * 2f);
            float total = Math.Max(ChargeDuration, remain);
            bool syncTime = false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                float along = 0f;
                bool inZone = enemy.IsAlive && IsInCone(sim, caster, enemy, dir, right, out along, useLivePos: true);
                bool isDirect = inZone && (enemy.Id == PrimaryTargetId || along <= TriggerRadius + 45f);
                if (inZone && sim.CanHitEnemy(caster, enemy, isDirect: isDirect))
                {
                    var existing = LiShuwenTSlowModifier.OfFrom(enemy, caster);
                    bool wasAbsent = existing == null;
                    float prevPct = existing?.SlowPercent ?? 0f;
                    var mod = sim.ApplyModifier<LiShuwenTSlowModifier>(enemy, caster, remain, isDirect: isDirect);
                    if (mod != null)
                    {
                        mod.SlowPercent = slowPercent;
                        mod.Remaining = remain;
                        mod.TotalDuration = total;
                        if (wasAbsent || MathF.Abs(prevPct - slowPercent) > 1e-4f)
                            syncTime = true;
                    }
                }
                else if (RemoveHarmonySlowFrom(enemy, caster))
                {
                    syncTime = true;
                }
            }
            if (syncTime) sim.SyncTimeScales();
        }

        internal void ClearHarmonySlow(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            bool removed = false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (RemoveHarmonySlowFrom(units[i], caster))
                    removed = true;
            if (removed) sim.SyncTimeScales();
        }

        static bool RemoveHarmonySlowFrom(Unit unit, Unit caster)
        {
            var mods = unit.modifiers;
            bool removed = false;
            for (int j = mods.Count - 1; j >= 0; j--)
            {
                if (mods[j] is LiShuwenTSlowModifier && mods[j].Caster == caster)
                {
                    mods.RemoveAt(j);
                    removed = true;
                }
            }
            return removed;
        }

        static float ResolveTickWeight(int tickIndex, int totalTicks)
        {
            if (totalTicks == EscalatingWeights.Length)
                return EscalatingWeights[Math.Clamp(tickIndex, 0, EscalatingWeights.Length - 1)];
            return totalTicks > 0 ? 1f / totalTicks : 1f;
        }

        Unit FindNearestEnemy(Simulation sim, Unit caster, float radius)
        {
            float bestSq = (radius + Simulation.HullRadius) * (radius + Simulation.HullRadius);
            Unit best = null;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive || !sim.CanHitEnemy(caster, enemy, isDirect: true)) continue;
                if (!sim.IsVisibleToTeam(enemy, caster.Team)) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, enemy));
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = enemy;
                }
            }
            return best;
        }

        void EmitCue(Simulation sim, Unit caster, short cue, Vector2 pos)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        static void RemoveStanceModifier(Unit caster) =>
            caster?.modifiers.RemoveAll(m => m is LiShuwenTStanceModifier);

        void StopAll(Simulation sim, Unit caster)
        {
            Stage = LiShuwenTStage.None;
            Timer = 0f;
            FlashEmitted = false;
            JabEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = -1;
            LockedTargetId = -1;
            StrikeDir = default;
            RemoveStanceModifier(caster);
            ClearHarmonySlow(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Active && caster.IsStunned && (!LiShuwenTalents.HasGrandmasterFlow(caster) || Simulation.HasUndispellableStun(caster)))
                StopAll(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => StopAll(sim, caster);
        internal override void CancelActive(Simulation sim, Unit caster) => StopAll(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            StopAll(sim, caster);
            ResetSnapshotState();
        }

        internal override void ResetSnapshotState()
        {
            Stage = LiShuwenTStage.None;
            Timer = 0f;
            FlashEmitted = false;
            JabEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = -1;
            LockedTargetId = -1;
            StrikeDir = default;
        }

        internal override bool HasSnapshotState =>
            Stage != LiShuwenTStage.None || Timer > 0f || FlashEmitted || JabEmitted || BurstTicksDone != 0
            || PrimaryTargetId >= 0 || LockedTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(Timer);
            w.Write((byte)((FlashEmitted ? 1 : 0) | (JabEmitted ? 2 : 0)));
            w.Write((byte)BurstTicksDone);
            w.Write(PrimaryTargetId);
            w.Write(LockedTargetId);
            w.Write(StrikeDir.X);
            w.Write(StrikeDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            Timer = r.ReadSingle();
            byte flags = r.ReadByte();
            FlashEmitted = (flags & 1) != 0;
            JabEmitted = (flags & 2) != 0;
            BurstTicksDone = r.ReadByte();
            PrimaryTargetId = r.ReadInt32();
            LockedTargetId = r.ReadInt32();
            float dx = r.ReadSingle(), dy = r.ReadSingle();

            if (stage > (byte)LiShuwenTStage.Burst
                || (flags & ~3) != 0
                || !(Timer >= 0f && Timer <= 30f)
                || BurstTicksDone > 16
                || PrimaryTargetId < -1 || (PrimaryTargetId >= 0 && sim.GetUnit(PrimaryTargetId) == null)
                || LockedTargetId < -1 || (LockedTargetId >= 0 && sim.GetUnit(LockedTargetId) == null)
                || !float.IsFinite(dx) || !float.IsFinite(dy))
                throw new InvalidDataException("Bad LiShuwenT state.");

            Stage = (LiShuwenTStage)stage;
            var d = new Vector2(dx, dy);
            StrikeDir = d.LengthSquared() > 1e-6f ? Vector2.Normalize(d) : default;
        }
    }

    /// <summary>
    /// Unstoppable walk &amp; punch stance modifier for <see cref="LiShuwenT"/>: fixes movement speed during the slow
    /// approach and reduces incoming damage while active. Non-dispellable.
    /// </summary>
    public sealed class LiShuwenTStanceModifier : Modifier
    {
        public float SlowMoveSpeed { get; internal set; } = 170f;
        public float DamageReduction { get; internal set; } = 0.35f;
        public float TotalDuration { get; internal set; } = 3.0f;

        public override float MoveSpeedAbsolute => SlowMoveSpeed;
        public override float IncomingDamageReductionPercent => DamageReduction * 100f;
        public override bool Disarms => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static LiShuwenTStanceModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenTStanceModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowMoveSpeed);
            w.Write(DamageReduction);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SlowMoveSpeed = r.ReadSingle();
            DamageReduction = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!float.IsFinite(SlowMoveSpeed) || SlowMoveSpeed < -2f || SlowMoveSpeed > 5000f
                || !float.IsFinite(DamageReduction) || DamageReduction < 0f || DamageReduction > 0.99f
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad LiShuwenTStance modifier.");
        }
    }

    /// <summary>
    /// Frontal Harmony time-slow field applied throughout <see cref="LiShuwenT"/> charge with <see cref="LiShuwenTalents.GrandmasterFlow"/>:
    /// slows the enemy's entire time scale (movement, dashes, casts, turns, animations) by 25% + Harmony (1:1, capped at 95%)
    /// while inside T's frontal cone, clearing immediately upon leaving the cone or starting the burst strikes.
    /// </summary>
    public sealed class LiShuwenTSlowModifier : Modifier
    {
        public float SlowPercent { get; internal set; } = 25f;
        public float TotalDuration { get; internal set; } = 0.928f;

        public override float UnitTimeScaleFactor => Math.Max(0.0001f, 1f - Math.Clamp(SlowPercent, 0f, 99.9f) / 100f);
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            bool expired = base.StepModifier(sim, unit, dt, ref syncTime);
            if (expired) syncTime = true;
            return expired;
        }

        internal override void OnDispelled(Simulation sim, Unit target) => sim?.SyncTimeScales();

        public static LiShuwenTSlowModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenTSlowModifier m) return m;
            return null;
        }

        internal static LiShuwenTSlowModifier OfFrom(Unit unit, Unit caster)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is LiShuwenTSlowModifier m && m.Caster == caster) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(SlowPercent);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            SlowPercent = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            if (!float.IsFinite(SlowPercent) || SlowPercent < 0f || SlowPercent > 100f
                || !(TotalDuration > 0f && TotalDuration <= 60f))
                throw new InvalidDataException("Bad LiShuwenTSlow modifier.");
        }
    }
}
