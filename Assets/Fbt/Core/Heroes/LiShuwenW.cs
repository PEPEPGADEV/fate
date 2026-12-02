using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen W (li_shuwen_w): short 0.2s unit-targeted shoulder strike within CastRange
    /// (leashed to LeashRange on completion), dealing magical damage, stun, and knockback.
    /// With <see cref="LiShuwenTalents.FlurryOfStrikes"/> (Yellow talent), transforms into 3 rapid
    /// strikes (matching R Phase 1 cadence &amp; animations) followed by a powerful two-handed palm finisher (ktp).
    /// </summary>
    public sealed class LiShuwenW : Ability
    {
        public const string Name = "li_shuwen_w";
        public const int FinisherAnimIndex = LiShuwenR.AnimCount; // 5 = ktp double-palm finisher
        // Matches R Phase 1 strike animation cadence: attack_1 -> zp2 -> attack_3.
        static readonly int[] FlurryAnimOrder = { 0, 4, 2 };

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; }
        public float LeashRange { get; private set; }
        public float DamageMultiplier { get; private set; }
        public float StunDuration { get; private set; }
        public float KnockbackDistance { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float WallStunDuration { get; private set; } = 1.25f;
        public float WallDamageMultiplier { get; private set; } = 2.0f;

        public int FlurryStrikes { get; private set; } = 3;
        public float FlurryStrikeWindup { get; private set; } = 0.10f;
        public float FlurryStrikeInterval { get; private set; } = 0.175f;
        public float FlurryStrikeDamageMultiplier { get; private set; } = 0.85f;
        public float FlurryStrikeKnockbackDistance { get; private set; } = 60f;
        public float FlurryStrikeKnockbackDuration { get; private set; } = 0.08f;
        public float FlurryStrikeStunDuration { get; private set; } = 0.28f;
        public float FlurryFinisherWindup { get; private set; } = 0.20f;
        public float FlurryFinisherDamageMultiplier { get; private set; } = 2.2f;
        public float FlurryFinisherKnockbackDistance { get; private set; } = 550f;
        public float FlurryFinisherKnockbackDuration { get; private set; } = 0.28f;
        public float FlurryFinisherStunDuration { get; private set; } = 0.65f;
        public float FlurryLeashRange { get; private set; } = 450f;

        public bool Active { get; private set; }
        public int TargetId { get; private set; } = -1;
        public int StrikeIndex { get; private set; }
        public bool WaitingHit { get; private set; }
        public float Timer { get; private set; }
        public Vector2 StrikeAxis { get; private set; }
        public int StrikeSeq { get; private set; }
        public int CurrentAnimIndex { get; private set; } = -1;
        public int HitSeq { get; private set; }
        public int HitTargetId { get; private set; } = -1;
        public int WallHitSeq { get; private set; }
        public int WallHitTargetId { get; private set; } = -1;
        bool flurryBlinkGranted;
        public bool LastHitWasFlurry { get; private set; }
        public bool LastHitWasFinisher { get; private set; }
        public int LastHitStrikeIndex { get; private set; }

        public bool IsFinisherStrike => StrikeIndex >= FlurryStrikes;
        public float CurrentStrikeWindup => IsFinisherStrike ? FlurryFinisherWindup : FlurryStrikeWindup;

        public static LiShuwenW Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 1 && unit.Abilities[1] is LiShuwenW w)
                return w;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenW found) return found;
            return null;
        }

        public static LiShuwenW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenW
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = Kv1.Float(values, "custom_cast_time"),
                Cooldown = Kv1.Float(values, "custom_cooldown"),
                CastRange = Kv1.Float(values, "cast_range"),
                LeashRange = Kv1.Float(values, "leash_range"),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier"),
                StunDuration = Kv1.Float(values, "stun_duration"),
                KnockbackDistance = Kv1.Float(values, "knockback_distance"),
                KnockbackDuration = Kv1.Float(values, "knockback_duration"),
                WallStunDuration = Kv1.Float(values, "wall_stun_duration", 1.25f),
                WallDamageMultiplier = Kv1.Float(values, "wall_damage_multiplier", 2.0f),
                FlurryStrikes = Math.Max(1, (int)Kv1.Float(values, "flurry_strikes", 3f)),
                FlurryStrikeWindup = Kv1.Float(values, "flurry_strike_windup", 0.10f),
                FlurryStrikeInterval = Kv1.Float(values, "flurry_strike_interval", 0.175f),
                FlurryStrikeDamageMultiplier = Kv1.Float(values, "flurry_strike_damage_multiplier", 0.85f),
                FlurryStrikeKnockbackDistance = Kv1.Float(values, "flurry_strike_knockback_distance", 60f),
                FlurryStrikeKnockbackDuration = Kv1.Float(values, "flurry_strike_knockback_duration", 0.08f),
                FlurryStrikeStunDuration = Kv1.Float(values, "flurry_strike_stun_duration", 0.28f),
                FlurryFinisherWindup = Kv1.Float(values, "flurry_finisher_windup", 0.20f),
                FlurryFinisherDamageMultiplier = Kv1.Float(values, "flurry_finisher_damage_multiplier", 2.2f),
                FlurryFinisherKnockbackDistance = Kv1.Float(values, "flurry_finisher_knockback_distance", 550f),
                FlurryFinisherKnockbackDuration = Kv1.Float(values, "flurry_finisher_knockback_duration", 0.28f),
                FlurryFinisherStunDuration = Kv1.Float(values, "flurry_finisher_stun_duration", 0.65f),
                FlurryLeashRange = Kv1.Float(values, "flurry_leash_range", 450f),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override float CastTimeFor(Unit caster) => LiShuwenTalents.HasFlurryOfStrikes(caster) ? 0f : CastTime;
        protected override float MinCastTime => 0f;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => Active;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && sim.IsVisibleToTeam(target.Unit, caster.Team);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
            && sim.IsVisibleToTeam(target.Unit, caster.Team)
            && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= LeashRange * LeashRange;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target == null) return;
            var dir = Simulation.SafeDirection(caster.Position, sim.SeenPosition(caster, target), caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null || !sim.CanHitEnemy(caster, victim, isDirect: true)) return;
            var seen = sim.SeenPosition(caster, victim);
            if (Vector2.Distance(caster.Position, seen) > LeashRange) return;
            var strikeDir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, strikeDir, instant: true);

            if (LiShuwenTalents.HasFlurryOfStrikes(caster))
            {
                TargetId = victim.Id;
                StrikeAxis = strikeDir;
                Active = true;
                StrikeIndex = 0;
                flurryBlinkGranted = false;
                caster.MoveTarget = null;
                caster.ClearBufferedOrders();
                BeginStrike();
                return;
            }

            var defense = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Agility * DamageMultiplier));
            if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried) return;
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Agility * DamageMultiplier,
                multiTickOnRed2: true);
            bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(victim)?.Stage == LiShuwenFStage.Stance;
            if (countered) return;
            HitTargetId = victim.Id;
            LastHitWasFlurry = false;
            LastHitWasFinisher = false;
            LastHitStrikeIndex = 0;
            HitSeq++;
            if (victim.IsAlive)
            {
                if (StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
                if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                    sim.ApplyKnockback(victim, caster, strikeDir, KnockbackDistance, KnockbackDuration, height: 0f, isDirect: true, source: this);
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!Active) return false;
            var victim = sim.GetUnit(TargetId);
            if (!caster.IsAlive || caster.IsStunned || victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem)
            {
                StopSequence();
                return false;
            }

            float leash = MathF.Max(FlurryLeashRange, LeashRange);
            if (Vector2.DistanceSquared(caster.Position, victim.Position) > leash * leash)
            {
                StopSequence();
                return false;
            }

            var faceDir = Simulation.SafeDirection(caster.Position, victim.Position, StrikeAxis, out _);
            Simulation.Face(caster, faceDir, instant: true);

            // Step smoothly into contact during each strike's windup, then plant feet solid on impact (matches R Phase 1).
            float windup = CurrentStrikeWindup;
            if (WaitingHit && windup > 1e-4f)
            {
                float ahead = Vector2.Dot(victim.Position - caster.Position, faceDir);
                const float contactSep = 105f;
                float budget = ahead - contactSep;
                float lungeDist = StrikeIndex == 0 ? MathF.Max(FlurryStrikeKnockbackDistance, 145f) : FlurryStrikeKnockbackDistance;
                float speed = lungeDist / windup;
                if (speed > 0f && budget > 1e-3f)
                {
                    float step = Math.Min(budget, speed * dt);
                    var desired = caster.Position + faceDir * step;
                    if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(caster.Position, desired, out var safe))
                        desired = safe;
                    caster.Position = sim.FindClearSpace(caster, desired);
                }
            }

            Timer -= dt;
            if (Timer > 1e-4f) return true;

            if (WaitingHit)
            {
                bool finisher = IsFinisherStrike;
                var seen = sim.SeenPosition(caster, victim);
                var strikeDir = Simulation.SafeDirection(caster.Position, seen, faceDir, out _);
                Simulation.Face(caster, strikeDir, instant: true);
                StrikeAxis = strikeDir;

                float dmgMult = finisher ? FlurryFinisherDamageMultiplier : FlurryStrikeDamageMultiplier;
                float stunDur = finisher ? FlurryFinisherStunDuration : FlurryStrikeStunDuration;
                float kbDist = finisher ? FlurryFinisherKnockbackDistance : FlurryStrikeKnockbackDistance;
                float kbDur = finisher ? FlurryFinisherKnockbackDuration : FlurryStrikeKnockbackDuration;

                var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Agility * dmgMult));
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Agility * dmgMult,
                        out bool landed, grantBlink: !flurryBlinkGranted);
                    if (landed) flurryBlinkGranted = true;
                    bool countered = sim.IsAuthority ? dealt <= 0f : LiShuwenF.Of(victim)?.Stage == LiShuwenFStage.Stance;
                    if (!countered)
                    {
                        HitTargetId = victim.Id;
                        LastHitWasFlurry = true;
                        LastHitWasFinisher = finisher;
                        LastHitStrikeIndex = StrikeIndex;
                        HitSeq++;
                        if (victim.IsAlive)
                        {
                            if (stunDur > 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, stunDur);
                            if (kbDist > 0f && kbDur > 0f)
                                sim.ApplyKnockback(victim, caster, strikeDir, kbDist, kbDur, height: 0f, isDirect: true, source: finisher ? this : null);
                        }
                    }
                }

                if (!victim.IsAlive || finisher)
                {
                    StopSequence();
                    return true;
                }
                WaitingHit = false;
                Timer = FlurryStrikeInterval;
                return true;
            }

            StrikeIndex++;
            BeginStrike();
            return true;
        }

        void BeginStrike()
        {
            bool finisher = IsFinisherStrike;
            CurrentAnimIndex = finisher ? FinisherAnimIndex : FlurryAnimOrder[StrikeIndex % FlurryAnimOrder.Length];
            StrikeSeq++;
            WaitingHit = true;
            Timer = CurrentStrikeWindup;
        }

        void StopSequence()
        {
            Active = false;
            TargetId = -1;
            StrikeIndex = 0;
            WaitingHit = false;
            Timer = 0f;
            StrikeAxis = default;
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!target.IsAlive) return;
            WallHitTargetId = target.Id;
            WallHitSeq++;
            sim.ApplyModifier<StunModifier>(target, caster, WallStunDuration, isDirect: false);
            LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Agility * WallDamageMultiplier, isDirect: false, grantBlink: false);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => StopSequence();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => StopSequence();
        internal override void CancelActive(Simulation sim, Unit caster) => StopSequence();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            StopSequence();
            StrikeSeq = 0;
            CurrentAnimIndex = -1;
            HitSeq = 0;
            HitTargetId = -1;
            WallHitSeq = 0;
            WallHitTargetId = -1;
            LastHitWasFlurry = false;
            LastHitWasFinisher = false;
            LastHitStrikeIndex = 0;
        }

        internal override bool HasSnapshotState =>
            Active || StrikeSeq != 0 || CurrentAnimIndex >= 0 || HitSeq != 0 || HitTargetId >= 0
            || WallHitSeq != 0 || WallHitTargetId >= 0
            || LastHitWasFlurry || LastHitWasFinisher || LastHitStrikeIndex != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(TargetId);
            w.Write((byte)StrikeIndex);
            w.Write(WaitingHit);
            w.Write(Timer);
            w.Write(StrikeAxis.X);
            w.Write(StrikeAxis.Y);
            w.Write(StrikeSeq);
            w.Write((sbyte)CurrentAnimIndex);
            w.Write(HitSeq);
            w.Write(HitTargetId);
            w.Write(WallHitSeq);
            w.Write(WallHitTargetId);
            w.Write(LastHitWasFlurry);
            w.Write(LastHitWasFinisher);
            w.Write((byte)LastHitStrikeIndex);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Active = r.ReadBoolean();
            TargetId = r.ReadInt32();
            StrikeIndex = r.ReadByte();
            WaitingHit = r.ReadBoolean();
            Timer = r.ReadSingle();
            float ax = r.ReadSingle();
            float ay = r.ReadSingle();
            StrikeSeq = r.ReadInt32();
            CurrentAnimIndex = r.ReadSByte();
            HitSeq = r.ReadInt32();
            HitTargetId = r.ReadInt32();
            WallHitSeq = r.ReadInt32();
            WallHitTargetId = r.ReadInt32();
            LastHitWasFlurry = r.ReadBoolean();
            LastHitWasFinisher = r.ReadBoolean();
            LastHitStrikeIndex = r.ReadByte();

            if (!(Timer >= 0f && Timer <= 10f)
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || StrikeIndex > 16 || LastHitStrikeIndex > 16
                || CurrentAnimIndex < -1 || CurrentAnimIndex > FinisherAnimIndex
                || StrikeSeq < 0 || HitSeq < 0 || WallHitSeq < 0
                || TargetId < -1 || (TargetId >= 0 && sim.GetUnit(TargetId) == null)
                || HitTargetId < -1 || (HitTargetId >= 0 && sim.GetUnit(HitTargetId) == null)
                || WallHitTargetId < -1 || (WallHitTargetId >= 0 && sim.GetUnit(WallHitTargetId) == null)
                || (Active && TargetId < 0))
                throw new InvalidDataException("Bad LiShuwenW state.");

            var axis = new Vector2(ax, ay);
            StrikeAxis = axis.LengthSquared() > 1e-6f ? Vector2.Normalize(axis) : default;
        }
    }
}
