using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Metal Bat Q (metal_bat_q — Home Run Swing):
    /// Direction-locked 0.28 s cast (accelerated by Fighting Spirit and +20% faster w/ Yellow 4 Pro Athlete), 4.5 s CD
    /// (3.0 s w/ Red 2 Technicality; 2 charges w/ Pro Athlete), LVL 1 (gains +1 LVL against an enemy launched airborne
    /// by Yellow 2 D Heavy Ball). Sweeps a 195° 290 u horizontal arc that bats ALL projectiles and at most 1 street/airborne
    /// object (prioritizing airborne W/R props; Yellow 1 Baseball resets Q CD when at 0 charges with -20%..-60% damage on
    /// subsequent rapid Baseball throws within 1.0 s), deals 1.2 × STR magical damage (1.5 × STR w/ Technicality), applies
    /// 0.20 s hitstun + 400 u (+100 u w/ Tempered Bat) bowling knockback (aimed toward clicked point with Pro Athlete),
    /// and launches Heavy Ball airborne enemies 960 u (+Tempered Bat) with sweeping bowling.
    /// </summary>
    public sealed class MetalBatQ : Ability, IChargeAbility
    {
        public const string Name = "metal_bat_q";
        public const int CueSwing = 1;
        public const int CueSwingBoosted = 2;
        public const int CueSwingHit = 3;

        public int CombatLevel { get; set; } = 1;
        public int MaxCharges { get; private set; } = 1;
        public float SwingRadius { get; private set; } = 290f;
        public float SwingAngle { get; private set; } = 195f;
        public float DamageMultiplier { get; private set; } = 1.2f;
        public float KnockbackDistance { get; private set; } = 400f;
        public float KnockbackDuration { get; private set; } = 0.42f;
        public float KnockbackStunDuration { get; private set; } = 0.20f;
        public float SpiritOnHit { get; private set; } = 6f;

        public bool SwingToggle { get; private set; }
        public int Charges { get; private set; } = 1;
        public float ChargeRestoreRemaining { get; private set; }
        public bool NextCastBaseballFunded { get; private set; }
        public float BaseballWindowRemaining { get; private set; }
        public byte BaseballPenaltySteps { get; private set; }
        float lastChargeRestoreTotal = 4.5f;
        bool currentExecuteBaseballFunded;

        public static MetalBatQ Of(Unit unit) => unit?.FindAbility<MetalBatQ>();

        public static MetalBatQ FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float cd = Kv1.Float(v, "custom_cooldown", 4.5f);
            return new MetalBatQ
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.28f),
                Cooldown = cd,
                lastChargeRestoreTotal = Math.Max(0.5f, cd),
                SwingRadius = Math.Max(50f, Kv1.Float(v, "swing_radius", 290f)),
                SwingAngle = Math.Clamp(Kv1.Float(v, "swing_angle", 195f), 30f, 360f),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.2f),
                KnockbackDistance = Math.Max(0f, Kv1.Float(v, "knockback_distance", 400f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.42f)),
                KnockbackStunDuration = Math.Max(0f, Kv1.Float(v, "knockback_stun_duration", 0.20f)),
                SpiritOnHit = Math.Max(0f, Kv1.Float(v, "spirit_on_hit", 6f)),
            };
        }

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges + (MetalBatTalents.HasProAthlete(caster) ? MetalBatTalents.ProAthleteBonusQCharges : 0);

        public override float EffectiveCooldown(Unit caster)
        {
            float baseCd = Math.Max(0.5f, Cooldown - (MetalBatTalents.HasTechnicality(caster) ? MetalBatTalents.TechnicalityQCooldownReduction : 0f));
            return caster != null ? baseCd * caster.CooldownMultiplier : baseCd;
        }

        public float EffectiveDamageMultiplier(Unit caster) =>
            MetalBatTalents.HasTechnicality(caster) ? MetalBatTalents.TechnicalityQDamageMultiplier : DamageMultiplier;

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, EffectiveCooldown(caster));

        public float EffectiveSwingRadius(Unit caster) => SwingRadius;
        public float EffectiveKnockbackDistance(Unit caster) =>
            KnockbackDistance + (MetalBatTalents.HasTemperedBat(caster) ? MetalBatTalents.TemperedBatKnockbackBonus : 0f);

        static float CastSpeedScaleFor(Unit caster) =>
            MetalBatD.CastSpeedMultiplierFor(caster) * (MetalBatTalents.HasProAthlete(caster) ? MetalBatTalents.ProAthleteQCastSpeedScale : 1f);

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale / MetalBatTalents.ProAthleteQCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime / CastSpeedScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => CastSpeedScaleFor(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SwingRadius;
        public override float AreaHint => SwingRadius;
        public override float ConeAngleHintFor(Unit caster) => SwingAngle;
        public override float InteractivePropReach(Unit caster) => SwingRadius;
        public override bool AimOnHudClick => true;
        internal override bool CollidesKnockbackWithUnits => true;
        public override (int current, int max) SlotCounter(Unit caster)
        {
            int max = EffectiveMaxCharges(caster);
            return max > 1 ? (Charges, max) : (0, 0);
        }
        public override (float remaining, float total) ChargeCooldown =>
            ChargeRestoreRemaining > 0f ? (ChargeRestoreRemaining, lastChargeRestoreTotal) : (0f, 0f);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            EffectiveMaxCharges(caster) <= 1 || Charges > 0;

        void SpendChargeOrCooldown(Simulation sim, Unit caster, bool fromComplete)
        {
            currentExecuteBaseballFunded = fromComplete && NextCastBaseballFunded;
            NextCastBaseballFunded = false;
            int max = EffectiveMaxCharges(caster);
            if (max <= 1)
            {
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return;
            }
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            CooldownRemaining = 0f;
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= max) ChargeRestoreRemaining = total;
            Charges = Math.Max(0, Charges - 1);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) =>
            SpendChargeOrCooldown(sim, caster, fromComplete: true);

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown) SpendChargeOrCooldown(sim, caster, fromComplete: false);
        }

        internal float ConsumeBaseballLaunchScale(Unit caster)
        {
            if (!MetalBatTalents.HasBaseball(caster)) return 1f;
            if (currentExecuteBaseballFunded && BaseballWindowRemaining > 1e-4f)
            {
                if (BaseballPenaltySteps < MetalBatTalents.BaseballMaxPenaltySteps)
                    BaseballPenaltySteps++;
                return Math.Max(0.1f, 1f - BaseballPenaltySteps * MetalBatTalents.BaseballDamagePenaltyStep);
            }
            BaseballPenaltySteps = 0;
            return 1f;
        }

        internal void RefundFromBaseball(Unit caster, bool startChainWindow)
        {
            int max = EffectiveMaxCharges(caster);
            if (max > 1)
            {
                // With 2 Q charges (Pro Athlete), Baseball only activates once 0 charges remain.
                if (Charges > 0) return;
                Charges = 1;
                if (Charges >= max) ChargeRestoreRemaining = 0f;
            }
            else
            {
                if (CooldownRemaining <= 1e-4f) return;
                CooldownRemaining = 0f;
            }

            if (startChainWindow)
            {
                NextCastBaseballFunded = true;
                BaseballWindowRemaining = MetalBatTalents.BaseballChainWindow;
            }
        }

        internal void RefreshFromHeavyBall(Unit caster)
        {
            NextCastBaseballFunded = false;
            int max = EffectiveMaxCharges(caster);
            if (max > 1)
            {
                if (Charges < max) Charges++;
                if (Charges >= max) ChargeRestoreRemaining = 0f;
            }
            else
            {
                CooldownRemaining = 0f;
            }
        }

        internal void SyncTalents(Unit caster, bool grantBonusCharge)
        {
            if (!MetalBatTalents.HasBaseball(caster))
            {
                NextCastBaseballFunded = false;
                BaseballWindowRemaining = 0f;
                BaseballPenaltySteps = 0;
            }
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (max <= 1)
            {
                if (Charges <= 0 && ChargeRestoreRemaining > 0f)
                    CooldownRemaining = Math.Max(CooldownRemaining, ChargeRestoreRemaining);
                if (CooldownRemaining > total) CooldownRemaining = total;
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return;
            }

            if (grantBonusCharge)
            {
                if (CooldownRemaining > 0f)
                {
                    ChargeRestoreRemaining = Math.Min(total, CooldownRemaining);
                    CooldownRemaining = 0f;
                    Charges = Math.Min(max, MetalBatTalents.ProAthleteBonusQCharges);
                }
                else
                {
                    Charges = Math.Min(max, Charges + MetalBatTalents.ProAthleteBonusQCharges);
                }
                NextCastBaseballFunded = false;
            }
            else if (Charges > max)
            {
                Charges = max;
            }

            if (Charges >= max) ChargeRestoreRemaining = 0f;
            else if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = total;
            else if (ChargeRestoreRemaining > total) ChargeRestoreRemaining = total;
        }

        public float RefillCharges(Unit caster = null)
        {
            NextCastBaseballFunded = false;
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (max <= 1)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return 0f;
            }
            int missing = Math.Max(0, max - Charges);
            float restored = missing > 0
                ? (ChargeRestoreRemaining > 0f ? ChargeRestoreRemaining : total) + Math.Max(0, missing - 1) * total
                : 0f;
            Charges = max;
            ChargeRestoreRemaining = 0f;
            return restored;
        }

        void StepCharges(Simulation sim, Unit caster, float cdDt)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (max <= 1)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                NextCastBaseballFunded = false;
                return;
            }
            if (Charges >= max)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                NextCastBaseballFunded = false;
                return;
            }
            if (ChargeRestoreRemaining <= 0f) ChargeRestoreRemaining = total;
            ChargeRestoreRemaining -= cdDt;
            while (Charges < max && ChargeRestoreRemaining <= 1e-4f)
            {
                Charges++;
                NextCastBaseballFunded = false;
                if (Charges < max) ChargeRestoreRemaining += total;
                else ChargeRestoreRemaining = 0f;
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) =>
            StepCharges(sim, caster, Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            StepCharges(sim, caster, cdDt);
            if (BaseballWindowRemaining > 0f)
            {
                BaseballWindowRemaining -= dt;
                if (BaseballWindowRemaining <= 1e-4f)
                {
                    BaseballWindowRemaining = 0f;
                    BaseballPenaltySteps = 0;
                }
            }
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            SwingToggle = !SwingToggle;
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            float radius = EffectiveSwingRadius(caster);
            int baseAttackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int baseClampDelta);
            var d = MetalBatD.Of(caster);
            var catchAbility = MetalBatTCatch.Of(caster);
            uint castGroup = d != null ? d.BeginCastKnockbackGroup() : 0;

            // Q ALWAYS bats at most 1 street/airborne object per swing (plus all projectiles in arc).
            int batted;
            try
            {
                batted = d != null
                    ? d.BatEverythingInArc(sim, caster, this, dir, radius, SwingAngle, baseAttackLvl + 1,
                        includeMapProps: true, maxProps: 1, clickPoint: target.Point, castGroup: castGroup)
                    : 0;
            }
            finally
            {
                currentExecuteBaseballFunded = false;
            }

            float baseDmgMult = EffectiveDamageMultiplier(caster);
            float baseKbDist = EffectiveKnockbackDistance(caster);
            float heavyBallKbDist = MetalBatTalents.HeavyBallQKnockbackDistance
                + (MetalBatTalents.HasTemperedBat(caster) ? MetalBatTalents.TemperedBatKnockbackBonus : 0f);
            float maxReach = radius + Simulation.HullRadius;
            float minDot = MathF.Cos(SwingAngle * MathF.PI / 360f);
            const float pointBlankGrace = Simulation.HullRadius * 2.2f;
            bool hitHeavyBall = false;
            bool hitHero = false;
            Vector2 hitPos = caster.Position;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > maxReach) continue;
                if (SwingAngle < 360f && dist > pointBlankGrace && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f)
                    continue;

                // Yellow 2 (Heavy Ball): hitting a launched airborne enemy treats them like a batted object (+1 LVL, longer sweeping launch!).
                var launched = MetalBatLaunchedModifier.Of(enemy);
                bool isHeavyBallHit = launched != null;
                int attackLvl, clampDelta;
                if (isHeavyBallHit)
                {
                    attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel + 1, out clampDelta);
                }
                else
                {
                    attackLvl = baseAttackLvl;
                    clampDelta = baseClampDelta;
                }

                float mult = baseDmgMult + (isHeavyBallHit ? MetalBatTalents.HeavyBallQBonusDamageMult : 0f);
                float rawDmg = MetalBatD.AttackPower(caster) * mult;
                var kbDir = MetalBatD.ResolveAimedLaunchDir(caster, enemy.Position, target.Point, dir);

                var def = sim.ResolveDefense(enemy, attackLvl, kbDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                bool lethalSavedAtOneHp = dealt <= 0f && enemy.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, enemy);
                if (!lethalSavedAtOneHp && sim.WasHitCountered(caster, enemy, dealt)) continue;
                if (!hitHero) { hitHero = true; hitPos = seen; }

                if (enemy.Kind != UnitKind.Ward)
                    d?.AddSpirit(caster, isHeavyBallHit ? SpiritOnHit + 6f : SpiritOnHit);
                if (isHeavyBallHit)
                {
                    hitHeavyBall = true;
                    if (sim.IsAuthority) enemy.modifiers.Remove(launched);
                }

                float stunDur = isHeavyBallHit ? MetalBatTalents.HeavyBallQStunDuration : KnockbackStunDuration;
                float kbDist = isHeavyBallHit ? heavyBallKbDist : baseKbDist;
                float kbDur = isHeavyBallHit ? MetalBatTalents.HeavyBallQKnockbackDuration : KnockbackDuration;
                float kbHeight = isHeavyBallHit ? MetalBatTalents.HeavyBallQKnockbackHeight : 0f;

                if (enemy.IsAlive && stunDur > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, stunDur);
                if (kbDist > 0f && kbDur > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                {
                    sim.ApplyKnockback(enemy, caster, kbDir, kbDist, kbDur, height: kbHeight,
                        source: this, sweepEnemies: isHeavyBallHit);
                    d?.MarkCastKnockback(enemy.Id, castGroup);
                    catchAbility?.TrackHero(enemy.Id, enemy.Position, kbDir);
                }
            }

            if (hitHeavyBall && d != null)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(d),
                    position: caster.Position + dir * 110f, secondaryId: MetalBatD.CueBatHomeRun);

            int swingCue = (batted > 0 || hitHeavyBall) ? CueSwingBoosted : hitHero ? CueSwingHit : CueSwing;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: hitHero ? hitPos : caster.Position, secondaryId: swingCue);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            currentExecuteBaseballFunded = false;
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            SwingToggle = false;
            Charges = EffectiveMaxCharges(caster);
            ChargeRestoreRemaining = 0f;
            NextCastBaseballFunded = false;
            BaseballWindowRemaining = 0f;
            BaseballPenaltySteps = 0;
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
        }

        internal override bool HasSnapshotState =>
            SwingToggle || Charges != MaxCharges || ChargeRestoreRemaining > 0f
            || NextCastBaseballFunded || BaseballWindowRemaining > 0f || BaseballPenaltySteps != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(SwingToggle);
            w.Write((byte)Math.Clamp(Charges, 0, 8));
            w.Write(ChargeRestoreRemaining);
            w.Write(NextCastBaseballFunded);
            w.Write(BaseballWindowRemaining);
            w.Write(BaseballPenaltySteps);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            SwingToggle = r.ReadBoolean();
            int charges = r.ReadByte();
            float rem = r.ReadSingle();
            bool baseballFunded = r.ReadBoolean();
            float baseballWin = r.ReadSingle();
            byte baseballSteps = r.ReadByte();
            if (charges > 8 || !(rem >= 0f && rem <= 60f)
                || !(baseballWin >= 0f && baseballWin <= 10f)
                || baseballSteps > MetalBatTalents.BaseballMaxPenaltySteps)
                throw new InvalidDataException("Bad MetalBatQ snapshot state.");
            Charges = charges;
            ChargeRestoreRemaining = rem;
            NextCastBaseballFunded = baseballFunded;
            BaseballWindowRemaining = baseballWin;
            BaseballPenaltySteps = baseballSteps;
            currentExecuteBaseballFunded = false;
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
        }

        internal override void ResetSnapshotState()
        {
            SwingToggle = false;
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            NextCastBaseballFunded = false;
            BaseballWindowRemaining = 0f;
            BaseballPenaltySteps = 0;
            currentExecuteBaseballFunded = false;
        }
    }
}
