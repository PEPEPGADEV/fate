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
    /// Instant unstoppable walk stance (3.0 s, 170 fixed move speed, 35% incoming damage reduction,
    /// immune to normal dispellable stuns and knockbacks). Approaching within melee trigger radius of an enemy
    /// — or pressing T again manually — plants his feet, raises his right fist point-blank against the chest
    /// with a crimson qi flash (0.50 s), and unleashes a 4-tick escalating LVL 2 piercing shockwave cone that
    /// shatters LVL ≤ 2 blocks, applies 4 shred stacks via <see cref="LiShuwenD"/>, and blasts enemies backward.
    /// </summary>
    public sealed class LiShuwenT : Ability, ISameTickStunGuardAbility
    {
        public const string Name = "li_shuwen_t";

        public const short CueChargeStart = 1;
        public const short CueCrimsonFlash = 2;
        public const short CueBurstTickBase = 10; // 10 + tickIndex (0..2)
        public const short CueBurstFinal = 20;
        public const short CueVictimHitBase = 100; // 100 + tickIndex * 64 + (victimId & 63)

        static readonly float[] EscalatingWeights = { 0.15f, 0.20f, 0.25f, 0.40f };

        public int CombatLevel { get; set; } = 2;
        public float WalkDuration { get; private set; } = 3.0f;
        public float WalkMoveSpeed { get; private set; } = 170f;
        public float DamageReduction { get; private set; } = 0.35f;
        public float TriggerRadius { get; private set; } = 105f;
        public float ManualSnapRadius { get; private set; } = 200f;
        public float ChargeDuration { get; private set; } = 0.42f;
        public float ChargeFlashDelay { get; private set; } = 0.20f;
        public float ChargeLeashRange { get; private set; } = 220f;
        public int BurstTicks { get; private set; } = 4;
        public float BurstTickInterval { get; private set; } = 0.085f;
        public float RecoveryDuration { get; private set; } = 0.24f;
        public float ConeLength { get; private set; } = 680f;
        public float ConeNearWidth { get; private set; } = 150f;
        public float ConeFarWidth { get; private set; } = 340f;
        public float DamageMultiplier { get; private set; } = 6.0f;
        public float TickStunDuration { get; private set; } = 0.22f;
        public float FinalStunDuration { get; private set; } = 0.85f;
        public float KnockbackDistance { get; private set; } = 580f;
        public float KnockbackDuration { get; private set; } = 0.30f;

        public LiShuwenTStage Stage { get; private set; }
        public bool Active => Stage != LiShuwenTStage.None;
        public float Timer { get; private set; }
        public bool FlashEmitted { get; private set; }
        public int BurstTicksDone { get; private set; }
        public int PrimaryTargetId { get; private set; } = -1;
        public Vector2 StrikeDir { get; private set; }
        bool blinkGranted;

        public static LiShuwenT Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 8 && unit.Abilities[8] is LiShuwenT t)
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
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 22f),
                WalkDuration = Math.Max(0.2f, Kv1.Float(values, "walk_duration", 3.0f)),
                WalkMoveSpeed = Math.Max(40f, Kv1.Float(values, "walk_move_speed", 170f)),
                DamageReduction = Math.Clamp(Kv1.Float(values, "damage_reduction_percent", 35f) / 100f, 0f, 0.9f),
                TriggerRadius = Math.Max(40f, Kv1.Float(values, "trigger_radius", 105f)),
                ManualSnapRadius = Math.Max(60f, Kv1.Float(values, "manual_snap_radius", 200f)),
                ChargeDuration = Math.Max(0.1f, Kv1.Float(values, "charge_duration", 0.42f)),
                ChargeFlashDelay = Math.Max(0.05f, Kv1.Float(values, "charge_flash_delay", 0.20f)),
                ChargeLeashRange = Math.Max(80f, Kv1.Float(values, "charge_leash_range", 220f)),
                BurstTicks = Math.Clamp((int)Kv1.Float(values, "burst_ticks", 4f), 1, 8),
                BurstTickInterval = Math.Max(0.03f, Kv1.Float(values, "burst_tick_interval", 0.085f)),
                RecoveryDuration = Math.Max(0f, Kv1.Float(values, "recovery_duration", 0.24f)),
                ConeLength = Math.Max(120f, Kv1.Float(values, "cone_length", 680f)),
                ConeNearWidth = Math.Max(60f, Kv1.Float(values, "cone_near_width", 150f)),
                ConeFarWidth = Math.Max(80f, Kv1.Float(values, "cone_far_width", 340f)),
                DamageMultiplier = Math.Max(0f, Kv1.Float(values, "damage_multiplier", 6.0f)),
                TickStunDuration = Math.Max(0f, Kv1.Float(values, "tick_stun_duration", 0.22f)),
                FinalStunDuration = Math.Max(0f, Kv1.Float(values, "final_stun_duration", 0.85f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(values, "knockback_distance", 580f)),
                KnockbackDuration = Math.Max(0f, Kv1.Float(values, "knockback_duration", 0.30f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override float RangeHint => ConeLength;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == LiShuwenTStage.Walk && WalkDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, Timer);
                return Math.Clamp(Timer / WalkDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Stage == LiShuwenTStage.Walk
                ? Simulation.CanAct(caster) && !caster.IsSilenced
                : base.CanUseInCurrentState(sim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) => Stage == LiShuwenTStage.None;
        internal override bool PreservesMoveOnCast => true;
        internal override bool BlocksActions(Unit caster) => Stage == LiShuwenTStage.Charge || Stage == LiShuwenTStage.Burst;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) => owner != null && owner == target && Active;

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
        {
            if (Stage == LiShuwenTStage.Walk)
                StopAll(sim, caster, startCooldown: true);
        }

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            Active && stun != null && stun.CanDispel(strong: true, buffs: false, debuffs: true);

        // Cooldown begins when Walk exits into punch, expires, or is cancelled by another cast.
        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (Stage != LiShuwenTStage.Walk)
            {
                handled = false;
                return false;
            }
            handled = true;
            if (!caster.IsAlive || caster.IsStunned || caster.HasActionBlocker || caster.HasModifierActionBlocker
                || caster.Dash != null || caster.Casting != null)
                return false;

            var near = FindNearestEnemy(sim, caster, ManualSnapRadius);
            if (near != null)
            {
                BeginCharge(sim, caster, near, sim.SeenPosition(caster, near));
            }
            else
            {
                var aim = target.Unit != null ? sim.SeenPosition(caster, target.Unit) : target.Point;
                BeginCharge(sim, caster, null, aim);
            }
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Stage = LiShuwenTStage.Walk;
            Timer = WalkDuration;
            FlashEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = -1;
            StrikeDir = Simulation.SafeForward(caster);
            blinkGranted = false;

            if (sim.IsAuthority)
            {
                var mod = sim.ApplyModifier<LiShuwenTStanceModifier>(caster, caster, WalkDuration, isDirect: true);
                if (mod != null)
                {
                    mod.SlowMoveSpeed = WalkMoveSpeed;
                    mod.DamageReduction = DamageReduction;
                    mod.TotalDuration = WalkDuration;
                    mod.Remaining = WalkDuration;
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage != LiShuwenTStage.Walk) return;
            if (!caster.IsAlive || caster.Casting != null || caster.Dash != null)
            {
                StopAll(sim, caster, startCooldown: true);
                return;
            }

            Timer -= dt;
            var mod = LiShuwenTStanceModifier.Of(caster);
            if (mod != null) mod.Remaining = Math.Max(0.05f, Timer);

            if (Timer <= 1e-4f)
                StopAll(sim, caster, startCooldown: true);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (Stage != LiShuwenTStage.Walk || !caster.IsAlive || caster.IsStunned
                || caster.Casting != null || caster.Dash != null || caster.HasActionBlocker)
                return;

            var near = FindNearestEnemy(sim, caster, TriggerRadius);
            if (near != null)
                BeginCharge(sim, caster, near, sim.SeenPosition(caster, near));
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage != LiShuwenTStage.Charge && Stage != LiShuwenTStage.Burst) return false;
            if (!caster.IsAlive)
            {
                StopAll(sim, caster, startCooldown: false);
                return false;
            }

            if (Stage == LiShuwenTStage.Charge)
            {
                float elapsed = ChargeDuration - Timer;
                // Keep facing locked primary target while within point-blank leash, and take a tiny smooth
                // closing step during the fist-raise beat so the punch lands flush against the enemy's chest (~88 u).
                if (PrimaryTargetId >= 0)
                {
                    var victim = sim.GetUnit(PrimaryTargetId);
                    if (victim != null && victim.IsAlive && victim.IsTargetable && !victim.IsHiddenByItem)
                    {
                        var seen = sim.SeenPosition(caster, victim);
                        var dir = Simulation.SafeDirection(caster.Position, seen, StrikeDir, out double dist);
                        if (dist <= ChargeLeashRange)
                        {
                            StrikeDir = dir;
                            Simulation.Face(caster, dir, instant: true);
                            const float ChestContactDistance = 88f;
                            if (elapsed < ChargeFlashDelay + 0.02f && dist > ChestContactDistance)
                            {
                                float step = Math.Min((float)dist - ChestContactDistance, WalkMoveSpeed * 1.25f * dt);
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

                Timer -= dt;
                float newElapsed = ChargeDuration - Timer;
                if (!FlashEmitted && newElapsed >= ChargeFlashDelay - 1e-4f && elapsed < ChargeDuration)
                {
                    FlashEmitted = true;
                    EmitCue(sim, caster, CueCrimsonFlash, caster.Position + StrikeDir * 58f);
                }

                if (Timer <= 1e-4f)
                {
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

            StopAll(sim, caster, startCooldown: false);
            return false;
        }

        void BeginCharge(Simulation sim, Unit caster, Unit primaryTarget, Vector2 aimPoint)
        {
            RemoveStanceModifier(caster);
            if (!sim.Wtf) CooldownRemaining = EffectiveCooldown(caster);

            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();

            var dir = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            Stage = LiShuwenTStage.Charge;
            Timer = ChargeDuration;
            FlashEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = primaryTarget != null ? primaryTarget.Id : -1;
            StrikeDir = dir;
            blinkGranted = false;

            if (sim.IsAuthority)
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

            EmitCue(sim, caster, isFinal ? CueBurstFinal : (short)(CueBurstTickBase + tickIndex), dir);

            float weight = ResolveTickWeight(tickIndex, BurstTicks);
            float tickRaw = caster.Agility * DamageMultiplier * weight;
            int effLevel = EffectiveCombatLevel(caster);
            // LVL 2 base pierces blocks of LVL <= 2 (blocked only by LVL 3+); Red 1 LVL 1 pierces LVL 1.
            int defenseAttackLevel = Math.Min(6, effLevel + 1);

            var right = new Vector2(-dir.Y, dir.X);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!enemy.IsAlive) continue;

                var seen = sim.SeenPosition(caster, enemy);
                var rel = seen - caster.Position;
                float along = Vector2.Dot(rel, dir);
                if (along < -35f || along > ConeLength + Simulation.HullRadius) continue;

                float t = ConeLength > 1e-4f ? Math.Clamp(along / ConeLength, 0f, 1f) : 0f;
                float halfWidth = (ConeNearWidth + (ConeFarWidth - ConeNearWidth) * t) * 0.5f;
                float perp = MathF.Abs(Vector2.Dot(rel, right));
                if (perp > halfWidth + Simulation.HullRadius) continue;

                bool isDirect = enemy.Id == PrimaryTargetId || along <= TriggerRadius + 45f;
                if (!sim.CanHitEnemy(caster, enemy, isDirect: isDirect)) continue;

                var def = sim.ResolveDefense(enemy, defenseAttackLevel, dir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, enemy, tickRaw, caster.Position));
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, enemy, tickRaw, out bool landed,
                    isDirect: isDirect, attackOrigin: caster.Position, grantBlink: !blinkGranted, multiTickOnRed2: false);
                if (landed) blinkGranted = true;
                bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(enemy)?.Stage == LiShuwenFStage.Stance;
                if (countered) continue;

                EmitCue(sim, caster, (short)(CueVictimHitBase + tickIndex * 64 + (enemy.Id & 63)), enemy.Position);

                if (!enemy.IsAlive) continue;
                if (isFinal)
                {
                    if (FinalStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, FinalStunDuration, isDirect: isDirect);
                    if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                        sim.ApplyKnockback(enemy, caster, dir, KnockbackDistance, KnockbackDuration,
                            height: 0f, isDirect: isDirect, source: this);
                }
                else if (TickStunDuration > 0f)
                {
                    sim.ApplyModifier<StunModifier>(enemy, caster, TickStunDuration, isDirect: isDirect);
                }
            }

            Timer = isFinal ? RecoveryDuration : BurstTickInterval;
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

        void StopAll(Simulation sim, Unit caster, bool startCooldown)
        {
            bool wasWalk = Stage == LiShuwenTStage.Walk;
            Stage = LiShuwenTStage.None;
            Timer = 0f;
            FlashEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = -1;
            RemoveStanceModifier(caster);
            if (startCooldown && wasWalk && sim != null && !sim.Wtf && CooldownRemaining <= 0f)
                CooldownRemaining = EffectiveCooldown(caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Active && caster.IsStunned)
                StopAll(sim, caster, startCooldown: Stage == LiShuwenTStage.Walk);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => StopAll(sim, caster, startCooldown: false);
        internal override void CancelActive(Simulation sim, Unit caster) => StopAll(sim, caster, startCooldown: Stage == LiShuwenTStage.Walk);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            StopAll(sim, caster, startCooldown: false);
            ResetSnapshotState();
        }

        internal override void ResetSnapshotState()
        {
            Stage = LiShuwenTStage.None;
            Timer = 0f;
            FlashEmitted = false;
            BurstTicksDone = 0;
            PrimaryTargetId = -1;
            StrikeDir = default;
            blinkGranted = false;
        }

        internal override bool HasSnapshotState =>
            Stage != LiShuwenTStage.None || Timer > 0f || FlashEmitted || BurstTicksDone != 0 || PrimaryTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(Timer);
            w.Write(FlashEmitted);
            w.Write((byte)BurstTicksDone);
            w.Write(PrimaryTargetId);
            w.Write(StrikeDir.X);
            w.Write(StrikeDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            Timer = r.ReadSingle();
            FlashEmitted = r.ReadBoolean();
            BurstTicksDone = r.ReadByte();
            PrimaryTargetId = r.ReadInt32();
            float dx = r.ReadSingle(), dy = r.ReadSingle();

            if (stage > (byte)LiShuwenTStage.Burst
                || !(Timer >= 0f && Timer <= 30f)
                || BurstTicksDone > 16
                || PrimaryTargetId < -1 || (PrimaryTargetId >= 0 && sim.GetUnit(PrimaryTargetId) == null)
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
}
