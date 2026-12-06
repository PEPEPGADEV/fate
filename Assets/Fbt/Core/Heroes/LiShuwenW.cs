using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen W (li_shuwen_w): short 0.2s unit-targeted shoulder strike within CastRange
    /// (leashed to LeashRange on completion), dealing magical damage, stun, and knockback.
    /// With <see cref="LiShuwenTalents.FlurryOfStrikes"/> (Yellow talent), summons an independent clone
    /// that performs 3 rapid strikes followed by a two-handed palm finisher (ktp) while Li Shuwen stays free.
    /// </summary>
    public sealed class LiShuwenW : Ability
    {
        public const string Name = "li_shuwen_w";
        public const int FinisherAnimIndex = LiShuwenR.AnimCount; // 5 = ktp double-palm finisher
        const float ContactSep = 105f;
        // Matches R Phase 1 strike animation cadence: attack_1 -> zp2 -> attack_3.
        static readonly int[] FlurryAnimOrder = { 0, 4, 2 };

        public int CombatLevel { get; set; } = 0;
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
        public Vector2 ClonePos { get; private set; }
        public Vector2 StrikeAxis { get; private set; }
        public Vector2 HitPos { get; private set; }
        public int StrikeSeq { get; private set; }
        public int CurrentAnimIndex { get; private set; } = -1;
        public int HitSeq { get; private set; }
        public int HitTargetId { get; private set; } = -1;
        public int WallHitSeq { get; private set; }
        public int WallHitTargetId { get; private set; } = -1;
        public bool LastHitWasFlurry { get; private set; }
        public bool LastHitWasFinisher { get; private set; }
        public int LastHitStrikeIndex { get; private set; }
        long targetStartTeleportTick = -1;
        long targetStartBlinkTick = -1;
        bool applyingOwnKnockback;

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
                CombatLevel = Math.Max(0, (int)Kv1.Float(kv, "CombatLevel", 0f)),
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

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (LiShuwenTalents.HasCloseQuarters(caster) ? LiShuwenTalents.CloseQuartersCastRangeBonus : 0f);
        public float EffectiveWallDamageMultiplier(Unit caster) =>
            LiShuwenTalents.EffectiveWallDamageMultiplier(caster, WallDamageMultiplier);
        public float EffectiveWallStunDuration(Unit caster) =>
            LiShuwenTalents.EffectiveWallStunDuration(caster, WallStunDuration);

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float UnitCastRangeFor(Unit caster) => EffectiveCastRange(caster);
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override float EffectiveCooldown(Unit caster) =>
            LiShuwenTalents.EffectiveReducedCooldown(caster, Cooldown,
                LiShuwenTalents.HasCloseQuarters(caster) ? LiShuwenTalents.CloseQuartersWCooldownReduction : 0f);
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => LiShuwenTalents.EffectiveSkillLevel(caster, CombatLevel);
        public override float CastTimeFor(Unit caster) => LiShuwenTalents.HasFlurryOfStrikes(caster) ? 0f : CastTime;
        protected override float MinCastTime => 0f;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !Active;
        internal override bool BlocksActions(Unit caster) => false;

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
                targetStartTeleportTick = victim.LastTeleportTick;
                targetStartBlinkTick = victim.LastBlinkTick;
                ClonePos = caster.Position;
                StrikeAxis = strikeDir;
                Active = true;
                StrikeIndex = 0;
                BeginStrike(sim, caster, victim);
                return;
            }

            var defense = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, caster.Position, canParry: false, out _, seen,
                blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, caster.Strength * DamageMultiplier), attacker: caster);
            if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried) return;
            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, caster.Strength * DamageMultiplier,
                multiTickOnRed2: true, sourceAbility: this);
            bool countered = sim.WasHitCountered(caster, victim, dealt);
            if (countered) return;
            HitTargetId = victim.Id;
            HitPos = caster.Position;
            LastHitWasFlurry = false;
            LastHitWasFinisher = false;
            LastHitStrikeIndex = 0;
            HitSeq++;
            if (victim.IsAlive)
            {
                if (StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
                if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                    LiShuwenTalents.ApplyScaledKnockback(sim, victim, caster, strikeDir, KnockbackDistance, KnockbackDuration, height: 0f, isDirect: true, source: this);
            }
        }

        bool IsTargetInvalidForFlurry(Simulation sim, Unit caster, Unit victim)
        {
            if (victim == null || !victim.IsAlive || !victim.IsTargetable || victim.IsHiddenByItem)
                return true;
            if (victim.LastTeleportTick != targetStartTeleportTick || victim.LastBlinkTick != targetStartBlinkTick)
                return true;
            if (!sim.IsVisibleToTeam(victim, caster.Team))
                return true;
            if (Vector2.DistanceSquared(ClonePos, victim.Position) > FlurryLeashRange * FlurryLeashRange)
                return true;
            return false;
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (!Active || applyingOwnKnockback || displaced == null || displaced.Id != TargetId) return;
            StopSequence();
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (!Active) return;
            var victim = sim.GetUnit(TargetId);
            if (IsTargetInvalidForFlurry(sim, caster, victim))
            {
                StopSequence();
                return;
            }

            float dt = Simulation.TickDt * (caster.IsAlive ? caster.TimeScale : sim.GlobalTimeScale);
            bool inFinisher = IsFinisherStrike;
            Vector2 faceDir;
            if (inFinisher && caster.IsAlive && Simulation.TryDirection(victim.Position, caster.Position, out var toHero, out double heroDist) && heroDist > 10.0)
                faceDir = toHero;
            else
                faceDir = Simulation.SafeDirection(ClonePos, victim.Position, StrikeAxis, out _);
            StrikeAxis = faceDir;

            // Clone steps smoothly into contact during each strike's windup, then plants feet solid on impact.
            float windup = CurrentStrikeWindup;
            if (WaitingHit && windup > 1e-4f)
            {
                if (inFinisher)
                {
                    var desired = LiShuwenR.FindTeleportSpot(sim, caster, victim, -faceDir, ContactSep);
                    var toSpot = desired - ClonePos;
                    float distToSpot = toSpot.Length();
                    float maxStep = 650f * dt;
                    if (distToSpot > 1e-3f)
                        ClonePos = distToSpot <= maxStep ? desired : ClonePos + (toSpot / distToSpot) * maxStep;
                }
                else
                {
                    float ahead = Vector2.Dot(victim.Position - ClonePos, faceDir);
                    float budget = ahead - ContactSep;
                    float scaledStep = FlurryStrikeKnockbackDistance * LiShuwenTalents.KnockbackDistanceMultiplier(caster, victim);
                    float lungeDist = StrikeIndex == 0 ? MathF.Max(scaledStep, 145f) : scaledStep;
                    float speed = lungeDist / windup;
                    if (speed > 0f && budget > 1e-3f)
                    {
                        float step = Math.Min(budget, speed * dt);
                        var desired = ClonePos + faceDir * step;
                        if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceSegment(ClonePos, desired, out var safe))
                            desired = safe;
                        ClonePos = sim.FindClearSpace(caster, desired);
                    }
                }
            }

            Timer -= dt;
            if (Timer > 1e-4f) return;

            if (WaitingHit)
            {
                if (IsTargetInvalidForFlurry(sim, caster, victim))
                {
                    StopSequence();
                    return;
                }
                bool finisher = IsFinisherStrike;
                var seen = sim.SeenPosition(caster, victim);
                if (Vector2.DistanceSquared(ClonePos, seen) > FlurryLeashRange * FlurryLeashRange)
                {
                    StopSequence();
                    return;
                }
                var strikeDir = finisher && caster.IsAlive
                    && Simulation.TryDirection(seen, caster.Position, out var toCaster, out double dCaster) && dCaster > 10.0
                    ? toCaster
                    : Simulation.SafeDirection(ClonePos, seen, faceDir, out _);
                StrikeAxis = strikeDir;

                float dmgMult = finisher ? FlurryFinisherDamageMultiplier : FlurryStrikeDamageMultiplier;
                float rawDmg = (finisher ? caster.Strength : caster.Agility) * dmgMult;
                float stunDur = finisher ? FlurryFinisherStunDuration : FlurryStrikeStunDuration;
                float kbDist = finisher ? FlurryFinisherKnockbackDistance : FlurryStrikeKnockbackDistance;
                float kbDur = finisher ? FlurryFinisherKnockbackDuration : FlurryStrikeKnockbackDuration;

                var def = sim.ResolveDefense(victim, EffectiveCombatLevel(caster), strikeDir, ClonePos, canParry: false, out _, seen,
                    blockedDamage: LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, rawDmg, ClonePos), attacker: caster);
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, victim, rawDmg,
                        attackOrigin: ClonePos, breaksInvisibility: false, sourceAbility: this);
                    bool countered = sim.WasHitCountered(caster, victim, dealt);
                    if (!countered)
                    {
                        HitTargetId = victim.Id;
                        HitPos = ClonePos;
                        LastHitWasFlurry = true;
                        LastHitWasFinisher = finisher;
                        LastHitStrikeIndex = StrikeIndex;
                        HitSeq++;
                        if (victim.IsAlive)
                        {
                            if (stunDur > 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, stunDur);
                            if (kbDist > 0f && kbDur > 0f)
                            {
                                applyingOwnKnockback = true;
                                try
                                {
                                    LiShuwenTalents.ApplyScaledKnockback(sim, victim, caster, strikeDir, kbDist, kbDur, height: 0f, isDirect: true, source: finisher ? this : null);
                                }
                                finally
                                {
                                    applyingOwnKnockback = false;
                                }
                            }
                        }
                    }
                }

                if (!victim.IsAlive || finisher)
                {
                    StopSequence();
                    return;
                }
                WaitingHit = false;
                Timer = FlurryStrikeInterval;
                return;
            }

            StrikeIndex++;
            BeginStrike(sim, caster, victim);
        }

        void BeginStrike(Simulation sim, Unit caster, Unit victim)
        {
            bool finisher = IsFinisherStrike;
            if (finisher && victim != null)
            {
                var toHero = caster != null && caster.IsAlive
                    && Simulation.TryDirection(victim.Position, caster.Position, out var toward, out double dist) && dist > 10.0
                    ? toward
                    : StrikeAxis;
                ClonePos = LiShuwenR.FindTeleportSpot(sim, caster, victim, -toHero, ContactSep);
                StrikeAxis = toHero;
            }
            CurrentAnimIndex = finisher ? FinisherAnimIndex : FlurryAnimOrder[StrikeIndex % FlurryAnimOrder.Length];
            StrikeSeq++;
            WaitingHit = true;
            Timer = CurrentStrikeWindup;
        }

        void StopSequence()
        {
            Active = false;
            TargetId = -1;
            targetStartTeleportTick = -1;
            targetStartBlinkTick = -1;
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
            float wallStun = EffectiveWallStunDuration(caster);
            if (wallStun > 0f)
                sim.ApplyModifier<StunModifier>(target, caster, wallStun, isDirect: false);
            float wallDmg = EffectiveWallDamageMultiplier(caster);
            if (wallDmg > 0f)
                LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Strength * wallDmg, isDirect: false, sourceAbility: this);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => StopSequence();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void ResetSnapshotState()
        {
            StopSequence();
            ClonePos = default;
            HitPos = default;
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
            || LastHitWasFlurry || LastHitWasFinisher || LastHitStrikeIndex != 0
            || targetStartTeleportTick >= 0 || targetStartBlinkTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Active);
            w.Write(TargetId);
            w.Write((byte)StrikeIndex);
            w.Write(WaitingHit);
            w.Write(Timer);
            w.Write(ClonePos.X);
            w.Write(ClonePos.Y);
            w.Write(StrikeAxis.X);
            w.Write(StrikeAxis.Y);
            w.Write(HitPos.X);
            w.Write(HitPos.Y);
            w.Write(StrikeSeq);
            w.Write((sbyte)CurrentAnimIndex);
            w.Write(HitSeq);
            w.Write(HitTargetId);
            w.Write(WallHitSeq);
            w.Write(WallHitTargetId);
            w.Write(LastHitWasFlurry);
            w.Write(LastHitWasFinisher);
            w.Write((byte)LastHitStrikeIndex);
            w.Write(targetStartTeleportTick);
            w.Write(targetStartBlinkTick);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Active = r.ReadBoolean();
            TargetId = r.ReadInt32();
            StrikeIndex = r.ReadByte();
            WaitingHit = r.ReadBoolean();
            Timer = r.ReadSingle();
            float cx = r.ReadSingle(), cy = r.ReadSingle();
            float ax = r.ReadSingle(), ay = r.ReadSingle();
            float hx = r.ReadSingle(), hy = r.ReadSingle();
            StrikeSeq = r.ReadInt32();
            CurrentAnimIndex = r.ReadSByte();
            HitSeq = r.ReadInt32();
            HitTargetId = r.ReadInt32();
            WallHitSeq = r.ReadInt32();
            WallHitTargetId = r.ReadInt32();
            LastHitWasFlurry = r.ReadBoolean();
            LastHitWasFinisher = r.ReadBoolean();
            LastHitStrikeIndex = r.ReadByte();
            targetStartTeleportTick = r.ReadInt64();
            targetStartBlinkTick = r.ReadInt64();

            if (!(Timer >= 0f && Timer <= 10f)
                || !float.IsFinite(cx) || !float.IsFinite(cy)
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(hx) || !float.IsFinite(hy)
                || StrikeIndex > 16 || LastHitStrikeIndex > 16
                || CurrentAnimIndex < -1 || CurrentAnimIndex > FinisherAnimIndex
                || StrikeSeq < 0 || HitSeq < 0 || WallHitSeq < 0
                || TargetId < -1 || (TargetId >= 0 && sim.GetUnit(TargetId) == null)
                || HitTargetId < -1 || (HitTargetId >= 0 && sim.GetUnit(HitTargetId) == null)
                || WallHitTargetId < -1 || (WallHitTargetId >= 0 && sim.GetUnit(WallHitTargetId) == null)
                || (Active && TargetId < 0)
                || targetStartTeleportTick < -1 || targetStartTeleportTick > sim.Tick
                || targetStartBlinkTick < -1 || targetStartBlinkTick > sim.Tick)
                throw new InvalidDataException("Bad LiShuwenW state.");

            ClonePos = new Vector2(cx, cy);
            HitPos = new Vector2(hx, hy);
            var axis = new Vector2(ax, ay);
            StrikeAxis = axis.LengthSquared() > 1e-6f ? Vector2.Normalize(axis) : default;
        }
    }
}
