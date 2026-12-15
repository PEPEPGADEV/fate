using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum MetalBatCatchTargetKind : byte
    {
        None = 0,
        Projectile = 1,
        Hero = 2,
    }

    /// <summary>
    /// Metal Bat Active D (metal_bat_d_heavy_ball — Heavy Ball / «Тяжёлый мяч», unlocked by Yellow 2):
    /// Unit-targeted 0.26 s cast (accelerated by Fighting Spirit), 12.0 s CD, 350 u range, LVL 2.
    /// Immediately refreshes Q (or +1 Q charge with Pro Athlete) and uppercuts the target enemy high into the air
    /// (<see cref="MetalBatLaunchedModifier"/>, 1.15 s, 200 u peak) so Q can bat them like a street object
    /// (+1 LVL, 960 u sweeping bowling knockback carrying all collided enemies together!).
    /// </summary>
    public sealed class MetalBatDHeavyBall : Ability
    {
        public const string Name = "metal_bat_d_heavy_ball";
        public const int CueLaunch = 1;

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; private set; } = 350f;
        public float DamageMultiplier { get; private set; } = 1.2f;
        public float LaunchDuration { get; private set; } = MetalBatTalents.HeavyBallLaunchDuration;
        public float LaunchPeakHeight { get; private set; } = MetalBatTalents.HeavyBallPeakHeight;

        public static MetalBatDHeavyBall Of(Unit unit) => unit?.FindAbility<MetalBatDHeavyBall>();

        public static MetalBatDHeavyBall FromData()
        {
            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var v = kv != null ? Kv1.Block(kv, "AbilityValues") : null;
            return new MetalBatDHeavyBall
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.26f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 12.0f),
                CastRange = Math.Max(100f, Kv1.Float(v, "cast_range", 350f)),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.2f),
                LaunchDuration = Math.Max(0.4f, Kv1.Float(v, "launch_duration", MetalBatTalents.HeavyBallLaunchDuration)),
                LaunchPeakHeight = Math.Max(60f, Kv1.Float(v, "launch_peak_height", MetalBatTalents.HeavyBallPeakHeight)),
            };
        }

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime * MetalBatD.CastTimeScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => MetalBatD.CastSpeedMultiplierFor(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null && sim != null && caster != null
            && target.Unit.Team != caster.Team && sim.CanHitEnemy(caster, target.Unit, isDirect: true);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            MetalBatTalents.HasHeavyBall(caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var pt = caster.CastTarget.Unit != null ? caster.CastTarget.Unit.Position : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, pt, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            MetalBatQ.Of(caster)?.RefreshFromHeavyBall(caster);
            var enemy = target.Unit;
            if (enemy == null || !sim.CanHitEnemy(caster, enemy, isDirect: true)) return;
            var seen = sim.SeenPosition(caster, enemy);
            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = MetalBatD.AttackPower(caster) * DamageMultiplier;
            var def = sim.ResolveDefense(enemy, attackLvl, dir, caster.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float preHp = enemy.Health;
            float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);
            if (sim.WasHitCountered(caster, enemy, dealt)) return;

            if (enemy.Kind != UnitKind.Ward)
                MetalBatD.Of(caster)?.AddSpirit(caster, 8f);
            if (enemy.IsAlive && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
            {
                enemy.Knockback = null;
                var mod = sim.ApplyModifier<MetalBatLaunchedModifier>(enemy, caster, LaunchDuration);
                if (mod != null)
                {
                    mod.TotalDuration = LaunchDuration;
                    mod.PeakHeight = LaunchPeakHeight;
                }
            }

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: enemy.Position, secondaryId: CueLaunch);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => CancelActive(sim, caster);
    }

    public enum MetalBatUnbrokenStage : byte
    {
        None = 0,
        Stance = 1,
        Windup = 2,
    }

    /// <summary>
    /// Metal Bat Red 1 T (metal_bat_t_unbroken — «НЕ УПАЛ» / Never Went Down, unlocked by Unbroken Spirit):
    /// Usable ONLY while Undying (<see cref="MetalBatUndyingModifier"/>) or below 50% HP.
    /// Instant NoTarget 1.0 s counter stance (20 s CD): on enemy damage &gt;= <see cref="CounterMinDamage"/> (75),
    /// negates the hit, teleports directly behind the attacker's back, and enters a slow 0.58 s unstoppable charge
    /// (ignores dispellable stuns &amp; knockbacks + 360° LVL 3 defense, pausing Undying drain during windup) before
    /// consuming ALL Fighting Spirit to crash down with a massive 310 u ground-shattering slam (1.65×..3.9× STR
    /// missing-HP damage boosted by +0.75% per Spirit spent, 1.05 s stun, 320 u bowling knockback, LVL 3). Scoring
    /// a kill emits <see cref="CueUnbrokenKill"/> for a brutal arterial blood explosion!
    /// Also acts as the T-slot carrier that delegates to <see cref="MetalBatTCatch"/> when Red 2 Technicality is unlocked.
    /// </summary>
    public sealed class MetalBatTUnbroken : Ability
    {
        public const string Name = "metal_bat_t_unbroken";
        public const int CueUnbrokenSlam = 1;
        public const int CueUnbrokenKill = 2;
        public const int CueStanceStart = 3;
        public const int CueCounterProc = 4;
        public const float DefaultCounterMinDamage = 75f;

        public int CombatLevel { get; set; } = 3;
        public int ChargeDefenseLevel { get; private set; } = 3;
        public float StanceDuration { get; private set; } = 1.0f;
        public float CounterMinDamage { get; private set; } = DefaultCounterMinDamage;
        public float ChargeDuration { get; private set; } = 0.58f;
        public float BehindOffset { get; private set; } = 92f;
        public float SlamForwardOffset { get; private set; } = 105f;
        public float SlamRadius { get; private set; } = 310f;
        public float MinDamageMultiplier { get; private set; } = 1.65f;
        public float MaxDamageMultiplier { get; private set; } = 3.9f;
        public float SpiritDamagePctPerPoint { get; private set; } = 0.75f;
        public float StunDuration { get; private set; } = 1.05f;
        public float KnockbackDistance { get; private set; } = 320f;
        public float KnockbackDuration { get; private set; } = 0.28f;

        public MetalBatUnbrokenStage Stage { get; private set; }
        public bool Active => Stage != MetalBatUnbrokenStage.None;
        public float Timer { get; private set; }
        public int TargetId { get; private set; } = -1;
        public Vector2 StrikeDir { get; private set; } = Vector2.UnitX;

        long procTick = -1;
        int counterTargetId = -1;

        public MetalBatTCatch CatchForm { get; internal set; }

        public static MetalBatTUnbroken Of(Unit unit) => unit?.FindAbility<MetalBatTUnbroken>();

        public static MetalBatTUnbroken FromData()
        {
            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var v = kv != null ? Kv1.Block(kv, "AbilityValues") : null;
            return new MetalBatTUnbroken
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                ChargeDefenseLevel = Math.Max(1, (int)Kv1.Float(v, "charge_defense_level", 3f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.0f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 20.0f),
                StanceDuration = Math.Max(0.25f, Kv1.Float(v, "stance_duration", 1.0f)),
                CounterMinDamage = Math.Max(0f, Kv1.Float(v, "counter_min_damage", DefaultCounterMinDamage)),
                ChargeDuration = Math.Max(0.20f, Kv1.Float(v, "charge_duration", 0.58f)),
                BehindOffset = Math.Max(40f, Kv1.Float(v, "behind_offset", 92f)),
                SlamForwardOffset = Math.Max(0f, Kv1.Float(v, "slam_forward_offset", 105f)),
                SlamRadius = Math.Max(100f, Kv1.Float(v, "slam_radius", 310f)),
                MinDamageMultiplier = Kv1.Float(v, "min_damage_multiplier", 1.65f),
                MaxDamageMultiplier = Kv1.Float(v, "max_damage_multiplier", 3.9f),
                SpiritDamagePctPerPoint = Math.Max(0f, Kv1.Float(v, "spirit_damage_pct_per_point", 0.75f)),
                StunDuration = Math.Max(0f, Kv1.Float(v, "stun_duration", 1.05f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(v, "knockback_distance", 320f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.28f)),
            };
        }

        public float ResolveSpiritDamageScale(Unit caster)
        {
            var d = MetalBatD.Of(caster);
            return d != null && d.Spirit > 0f ? 1f + d.Spirit * (SpiritDamagePctPerPoint * 0.01f) : 1f;
        }

        public static bool IsLowHpConditionMet(Unit caster) =>
            caster != null && (MetalBatUndyingModifier.Of(caster) != null || caster.Health < caster.MaxHealth * 0.50f);

        public int EffectiveChargeDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, ChargeDefenseLevel);

        public float ChargeProgress =>
            Stage == MetalBatUnbrokenStage.Windup && ChargeDuration > 1e-4f
                ? Math.Clamp(1f - Timer / ChargeDuration, 0f, 1f)
                : 0f;

        public Vector2 CurrentSlamCenter(Unit caster)
        {
            if (caster == null) return default;
            var dir = Simulation.SafeForwardOr(StrikeDir, caster.Facing);
            return caster.Position + dir * SlamForwardOffset;
        }

        public float ResolveDamageMultiplier(Unit caster)
        {
            if (caster == null) return MinDamageMultiplier;
            if (MetalBatUndyingModifier.Of(caster) != null) return MaxDamageMultiplier;
            float hpFrac = Math.Clamp(caster.Health / Math.Max(1f, caster.MaxHealth), 0f, 1f);
            float t = Math.Clamp((0.50f - hpFrac) / 0.50f, 0f, 1f);
            return MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * t;
        }

        internal override bool IsHiddenSlot(Unit caster) =>
            !MetalBatTalents.HasUnbrokenSpirit(caster) && !MetalBatTalents.HasTechnicality(caster);
        internal override bool HasActiveForm => true;
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            MetalBatTalents.HasTechnicality(caster) && CatchForm != null ? CatchForm : this;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SlamForwardOffset + SlamRadius;
        public override float AreaHint => SlamRadius;
        public override bool IsCounterAbility(Unit caster) => true;
        internal override bool CollidesKnockbackWithUnits => true;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == MetalBatUnbrokenStage.Stance && StanceDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, Timer);
                return Math.Clamp(Timer / StanceDuration, 0f, 1f);
            }
            if (Stage == MetalBatUnbrokenStage.Windup && ChargeDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, Timer);
                return Math.Clamp(Timer / ChargeDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            MetalBatTalents.HasUnbrokenSpirit(caster)
            && Stage == MetalBatUnbrokenStage.None
            && IsLowHpConditionMet(caster);

        internal override bool BlocksActions(Unit caster) => Stage != MetalBatUnbrokenStage.None;
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage == MetalBatUnbrokenStage.Windup;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Stage == MetalBatUnbrokenStage.Windup && owner == target;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner) => procTick == sim.Tick;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            procTick == sim.Tick && (attacker == null || attacker.Id == counterTargetId);
        bool MeetsCounterDamageThreshold(float amount) =>
            CounterMinDamage > 0f ? amount >= CounterMinDamage - 1e-4f : amount > 0f;

        static bool HasBlockingDefense(Unit caster, Unit target, Vector2 attackPos, int attackLevel, int clampDelta)
        {
            if (target == null || attackLevel <= 0) return false;
            int effectiveAttack = Simulation.BoostLevelAgainst(caster, target, attackLevel, clampDelta);
            var travel = Simulation.SafeDirection(attackPos, target.Position, caster.Facing, out _);
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                if (target.modifiers[i] is not DefenseModifier d || d.ProjectilesOnly) continue;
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

        static bool CanStaggerCounterAttacker(Simulation sim, Unit owner, Unit attacker, Vector2 strikePos, int attackLevel, int clampDelta)
        {
            if (attacker == null || !attacker.IsAlive) return false;
            if (attacker.IsComboProtected || attacker.IsComboAnchored || attacker.IsAnchored) return false;
            if (ReactionCharmModifier.IsStunGuarded(attacker) || Simulation.IgnoresActiveStun(attacker)) return false;
            if (attacker.Casting != null && (attacker.Casting.IsCombo || attacker.Casting.IgnoresStunDuringCast(attacker))) return false;
            if (attacker.Dash != null && attacker.Dash.AbilityIndex >= 0 && attacker.Dash.AbilityIndex < attacker.abilities.Count)
            {
                var dashAb = attacker.abilities[attacker.Dash.AbilityIndex];
                if (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(attacker, attacker.Dash) || dashAb.IgnoresStunDuringActive(attacker))
                    return false;
            }
            for (int i = 0; i < attacker.abilities.Count; i++)
                if (attacker.abilities[i].IsCombo && attacker.abilities[i].IgnoresStunDuringActive(attacker))
                    return false;
            if (HasBlockingDefense(owner, attacker, strikePos, attackLevel, clampDelta)) return false;
            return true;
        }

        internal override bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) =>
            Stage == MetalBatUnbrokenStage.Stance && owner.IsAlive && source != null && source != owner && source.Team != owner.Team
            && MeetsCounterDamageThreshold(expectedDamage);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MoveTarget = null;
            Stage = MetalBatUnbrokenStage.Stance;
            Timer = StanceDuration;
            TargetId = -1;
            StrikeDir = Simulation.SafeForward(caster);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: caster.Position, secondaryId: CueStanceStart);
        }

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (Stage != MetalBatUnbrokenStage.Stance || !owner.IsAlive || source == null || source == owner || source.Team == owner.Team)
                return false;
            if (!MeetsCounterDamageThreshold(amount))
                return false;

            Unit attacker = source.IsAlive && source.IsTargetable && !source.IsComboProtected ? source : null;
            if (attacker == null)
            {
                var hero = sim.GetHero(source);
                if (hero != null && hero.IsAlive && hero.Team != owner.Team && hero.IsTargetable && !hero.IsComboProtected)
                    attacker = hero;
            }
            if (attacker == null) return false;

            var fromPos = owner.Position;
            var behindDir = -Simulation.SafeForward(attacker);
            var desiredBehind = attacker.Position + behindDir * BehindOffset;
            var blinkPos = ResolveSafeBlinkPoint(sim, owner, desiredBehind, attacker.Position);

            int attackLvl = Simulation.BoostCombatLevel(owner, CombatLevel, out int clampDelta);
            bool canStagger = CanStaggerCounterAttacker(sim, owner, attacker, blinkPos, attackLvl, clampDelta);

            // Halt any interruptible non-combo dash, cast, or momentum immediately so high-speed dashers (e.g. Zenitsu)
            // cannot zip past the counter, while respecting combos, stun-immune skills, Reaction Charm, and equal/higher defenses.
            if (canStagger)
            {
                if (attacker.Dash != null) sim.EndDash(attacker, DashEnd.Interrupted);
                if (attacker.Casting != null) sim.CancelCast(attacker, startCooldown: true);
                attacker.MoveTarget = null;
                if (!sim.IsKnockbackBlocked(attacker, owner)) attacker.Knockback = null;
                attacker.ClearBufferedOrders();
            }

            owner.Position = blinkPos;
            owner.LastTeleportTick = sim.Tick;
            owner.MoveTarget = null;
            owner.Knockback = null;
            owner.ClearBufferedOrders();

            var faceDir = Simulation.SafeDirection(owner.Position, attacker.Position, -behindDir, out _);
            Simulation.Face(owner, faceDir, instant: true);
            sim.SettleUnit(owner);

            // Counter-stagger stun locks interruptible attackers through the slow menacing windup (counterplay requires
            // strong dispel + escape, invulnerability, LVL 3+ defense, or an ally's undispellable stun on Metal Bat).
            if (canStagger)
                sim.ApplyModifier<StunModifier>(attacker, owner, ChargeDuration + 0.08f, isDirect: true);

            // Active 360° LVL 3 defense while slowly winding up the devastating overhead slam.
            sim.ApplyDefense(owner, owner, EffectiveChargeDefenseLevel(owner), ChargeDuration + 0.06f, 360f, ParryKind.None, source: this);

            Stage = MetalBatUnbrokenStage.Windup;
            Timer = ChargeDuration;
            TargetId = attacker.Id;
            StrikeDir = faceDir;
            procTick = sim.Tick;
            counterTargetId = attacker.Id;

            int idx = owner.abilities.IndexOf(this);
            sim.EmitEvent(owner.Id, SimEventKind.Blink, idx, position: fromPos);
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, idx, position: owner.Position, secondaryId: CueCounterProc);
            return true;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (Stage == MetalBatUnbrokenStage.None) return false;
            if (!caster.IsAlive)
            {
                StopSequence(sim, caster);
                return false;
            }
            if (Stage == MetalBatUnbrokenStage.Stance && caster.IsStunned)
            {
                StopSequence(sim, caster);
                return false;
            }
            if (Stage == MetalBatUnbrokenStage.Windup && Simulation.HasUndispellableStun(caster))
            {
                StopSequence(sim, caster);
                return false;
            }

            if (Stage == MetalBatUnbrokenStage.Stance)
            {
                Timer -= dt;
                if (Timer <= 1e-4f) StopSequence(sim, caster);
                return Stage != MetalBatUnbrokenStage.None;
            }

            // Slow menacing overhead charge: track visible attacker during the first 85% of windup, then lock crater aim!
            if (Timer > ChargeDuration * 0.15f)
            {
                var victim = sim.GetUnit(TargetId);
                if (victim != null && victim.IsAlive && victim.IsTargetable && !victim.IsHiddenByItem
                    && sim.IsVisibleTo(victim, caster))
                {
                    var trackDir = Simulation.SafeDirection(caster.Position, victim.Position, StrikeDir, out _);
                    StrikeDir = trackDir;
                    Simulation.Face(caster, trackDir, instant: true);
                }
            }
            else
            {
                Simulation.Face(caster, StrikeDir, instant: true);
            }

            Timer -= dt;
            if (Timer > 1e-4f) return true;

            ResolveSlam(sim, caster);
            return true;
        }

        void ResolveSlam(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeForwardOr(StrikeDir, caster.Facing);
            Simulation.Face(caster, dir, instant: true);
            var slamCenter = caster.Position + dir * SlamForwardOffset;

            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var d = MetalBatD.Of(caster);
            float mult = ResolveDamageMultiplier(caster);
            float spiritScale = ResolveSpiritDamageScale(caster);
            float rawDmg = MetalBatD.AttackPower(caster) * mult * spiritScale;
            float reachSq = (SlamRadius + Simulation.HullRadius) * (SlamRadius + Simulation.HullRadius);

            // Unleashing T «НЕ УПАЛ» consumes ALL Fighting Spirit on Metal Bat.
            if (d != null)
            {
                d.Spirit = 0f;
                d.OutOfCombatElapsed = 0f;
                d.SyncSpiritAura(sim, caster);
            }

            bool anyKilled = false;
            Vector2 cuePos = slamCenter;

            if (d != null) d.SuppressAbilitySpiritGain = true;
            try
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var enemy = units[i];
                    bool isDirectVictim = enemy.Id == TargetId;
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: isDirectVictim)) continue;
                    var seen = sim.SeenPosition(caster, enemy);
                    if (Vector2.DistanceSquared(slamCenter, seen) > reachSq) continue;

                    var outDir = Simulation.SafeDirection(caster.Position, seen, dir, out _);
                    var def = sim.ResolveDefense(enemy, attackLvl, outDir, caster.Position, canParry: false, out _, seen,
                        blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: false);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    bool wasAlive = enemy.IsAlive;
                    float preHp = enemy.Health;
                    float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: isDirectVictim);
                    if (sim.WasHitCountered(caster, enemy, dealt)) continue;

                    if (enemy.IsAlive && StunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, StunDuration, isDirect: isDirectVictim);
                    if (enemy.IsAlive && KnockbackDistance > 0f && KnockbackDuration > 0f
                        && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                    {
                        sim.ApplyKnockback(enemy, caster, outDir, KnockbackDistance, KnockbackDuration,
                            height: 120f, isDirect: isDirectVictim, source: this);
                    }

                    if (wasAlive && !enemy.IsAlive)
                    {
                        anyKilled = true;
                        cuePos = enemy.Position;
                    }
                }
            }
            finally
            {
                if (d != null) d.SuppressAbilitySpiritGain = false;
            }

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx,
                position: cuePos, secondaryId: anyKilled ? CueUnbrokenKill : CueUnbrokenSlam);

            StopSequence(sim, caster);
        }

        void RemoveOwnDefense(Unit caster)
        {
            if (caster == null) return;
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return;
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                if (caster.modifiers[i] is DefenseModifier dm && !dm.Persistent && dm.SourceAbility == idx)
                    caster.modifiers.RemoveAt(i);
        }

        void StopSequence(Simulation sim, Unit caster)
        {
            if (sim == null || sim.IsAuthority)
                RemoveOwnDefense(caster);
            Stage = MetalBatUnbrokenStage.None;
            Timer = 0f;
            TargetId = -1;
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        internal static Vector2 ResolveSafeBlinkPoint(Simulation sim, Unit caster, Vector2 desired, Vector2 fallback)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return desired;
            byte zone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
            if (zone == MapNavGrid.ZoneOutside) zone = MapNavGrid.ZoneArena;
            if (sim.Nav.IsTraversableInZone(desired.X, desired.Y, zone)) return desired;
            if (sim.Nav.IsTraversableInZone(fallback.X, fallback.Y, zone)) return fallback;
            return sim.Nav.NearestFree(desired, zone);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Stage == MetalBatUnbrokenStage.Stance
                || (Stage == MetalBatUnbrokenStage.Windup && Simulation.HasUndispellableStun(caster)))
                StopSequence(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => StopSequence(sim, caster);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
            StopSequence(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            Stage != MetalBatUnbrokenStage.None || Timer > 0f || TargetId != -1;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(Timer);
            w.Write(TargetId);
            w.Write(StrikeDir.X);
            w.Write(StrikeDir.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            float timer = r.ReadSingle();
            int targetId = r.ReadInt32();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (stage > (byte)MetalBatUnbrokenStage.Windup
                || !(timer >= 0f && timer <= 10f)
                || targetId < -1 || (targetId >= 0 && sim.GetUnit(targetId) == null)
                || !Simulation.IsFinite(dir))
                throw new InvalidDataException("Bad MetalBatTUnbroken snapshot state.");
            Stage = (MetalBatUnbrokenStage)stage;
            Timer = timer;
            TargetId = targetId;
            StrikeDir = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : Vector2.UnitX;
            procTick = -1;
            counterTargetId = -1;
        }

        internal override void ResetSnapshotState()
        {
            Stage = MetalBatUnbrokenStage.None;
            Timer = 0f;
            TargetId = -1;
            StrikeDir = Vector2.UnitX;
            procTick = -1;
            counterTargetId = -1;
        }
    }

    /// <summary>
    /// Metal Bat Red 2 T (metal_bat_t_catch — «ЛОВЛЮ!» / Catch, unlocked by Technicality):
    /// Tracks the last projectile, street object, or enemy hero launched/knocked back by Metal Bat (while in flight
    /// plus a 0.75 s grace window after hitting/landing).
    /// - Projectile / Object: zips right to it and slams the ground (280 u AoE, 1.8× STR, 0.65 s stun, 300 u knockback).
    /// - Hero (1st press): intercepts ahead of them, deals 1.2× STR, bats them BACK in the opposite direction (620 u
    ///   bowling knockback), and opens a 2nd-press recast window (Stage 1) with no cooldown until executed or expired.
    /// - Hero (2nd press): zips to them again and delivers the AoE ground slam!
    /// </summary>
    public sealed class MetalBatTCatch : Ability
    {
        public const string Name = "metal_bat_t_catch";
        public const int CueCatchSlam = 1;
        public const int CueCatchReverse = 2;

        public const float DefaultGraceDuration = 0.75f;
        public const float Stage1MaxDuration = 2.20f;

        public int CombatLevel { get; set; } = 2;
        public float MaxCatchRange { get; private set; } = 1650f;
        public float SlamRadius { get; private set; } = 280f;
        public float SlamDamageMultiplier { get; private set; } = 1.35f;
        public float SlamStunDuration { get; private set; } = 0.65f;
        public float SlamKnockbackDistance { get; private set; } = 300f;
        public float SlamKnockbackDuration { get; private set; } = 0.28f;
        public float ReverseDamageMultiplier { get; private set; } = 0.9f;
        public float ReverseStunDuration { get; private set; } = 0.30f;
        public float ReverseKnockbackDistance { get; private set; } = 620f;
        public float ReverseKnockbackDuration { get; private set; } = 0.42f;
        public float GraceDuration { get; private set; } = DefaultGraceDuration;

        public MetalBatCatchTargetKind TargetKind { get; private set; }
        public int TrackedId { get; private set; } = -1;
        public Vector2 LastKnownPos { get; private set; }
        public Vector2 LastTravelDir { get; private set; } = Vector2.UnitX;
        public float GraceRemaining { get; private set; }
        public byte CatchStage { get; private set; } // 0 = initial catch, 1 = hero reverse-batted (ready for follow-up slam)
        public float Stage1Remaining { get; private set; }

        bool deferCooldown;

        public static MetalBatTCatch Of(Unit unit) => unit?.FindAbility<MetalBatTCatch>();

        public static MetalBatTCatch FromData()
        {
            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var v = kv != null ? Kv1.Block(kv, "AbilityValues") : null;
            return new MetalBatTCatch
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.14f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 15.0f),
                MaxCatchRange = Math.Max(300f, Kv1.Float(v, "max_catch_range", 1650f)),
                SlamRadius = Math.Max(80f, Kv1.Float(v, "slam_radius", 280f)),
                SlamDamageMultiplier = Kv1.Float(v, "slam_damage_multiplier", 1.35f),
                SlamStunDuration = Math.Max(0f, Kv1.Float(v, "slam_stun_duration", 0.65f)),
                SlamKnockbackDistance = Math.Max(0f, Kv1.Float(v, "slam_knockback_distance", 300f)),
                SlamKnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "slam_knockback_duration", 0.28f)),
                ReverseDamageMultiplier = Kv1.Float(v, "reverse_damage_multiplier", 0.9f),
                ReverseStunDuration = Math.Max(0f, Kv1.Float(v, "reverse_stun_duration", 0.30f)),
                ReverseKnockbackDistance = Math.Max(0f, Kv1.Float(v, "reverse_knockback_distance", 620f)),
                ReverseKnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "reverse_knockback_duration", 0.42f)),
                GraceDuration = Math.Max(0.2f, Kv1.Float(v, "grace_duration", DefaultGraceDuration)),
            };
        }

        protected override float MinCastTime => CastTime * MetalBatD.MinCastSpeedScale;
        public override float CastTimeFor(Unit caster) => CastTime * MetalBatD.CastTimeScaleFor(caster);
        public override float CastAnimationRateScale(Unit caster) => MetalBatD.CastSpeedMultiplierFor(caster);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxCatchRange;
        public override float AreaHint => SlamRadius;
        internal override bool CollidesKnockbackWithUnits => true;
        public override bool CanBypassCooldown(Unit caster) => CatchStage == 1 && TargetKind == MetalBatCatchTargetKind.Hero;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (TargetKind != MetalBatCatchTargetKind.None && MetalBatTalents.HasTechnicality(caster))
            {
                if (CatchStage == 1)
                {
                    remainingSeconds = Stage1Remaining;
                    return Math.Clamp(Stage1Remaining / Stage1MaxDuration, 0f, 1f);
                }
                remainingSeconds = GraceRemaining;
                return Math.Clamp(GraceRemaining / Math.Max(0.1f, GraceDuration), 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal void TrackProjectile(int projectileId, Vector2 pos)
        {
            if (projectileId < 0 || CatchStage == 1) return;
            TargetKind = MetalBatCatchTargetKind.Projectile;
            TrackedId = projectileId;
            LastKnownPos = pos;
            GraceRemaining = GraceDuration;
            CatchStage = 0;
            Stage1Remaining = 0f;
        }

        internal void OnProjectileEnded(int projectileId, Vector2 finalPos)
        {
            if (TargetKind == MetalBatCatchTargetKind.Projectile && TrackedId == projectileId)
            {
                LastKnownPos = finalPos;
                GraceRemaining = Math.Max(GraceRemaining, GraceDuration);
            }
        }

        internal void TrackHero(int heroId, Vector2 pos, Vector2 knockDir)
        {
            if (heroId < 0 || CatchStage == 1) return;
            TargetKind = MetalBatCatchTargetKind.Hero;
            TrackedId = heroId;
            LastKnownPos = pos;
            LastTravelDir = Simulation.SafeForwardOr(knockDir, LastTravelDir);
            GraceRemaining = GraceDuration;
            CatchStage = 0;
            Stage1Remaining = 0f;
        }

        internal void ClearTracking()
        {
            TargetKind = MetalBatCatchTargetKind.None;
            TrackedId = -1;
            LastKnownPos = default;
            LastTravelDir = Vector2.UnitX;
            GraceRemaining = 0f;
            CatchStage = 0;
            Stage1Remaining = 0f;
            deferCooldown = false;
        }

        public bool TryResolveLiveTarget(Simulation sim, Unit caster, out Vector2 pos, out Unit hero)
        {
            pos = default;
            hero = null;
            if (sim == null || caster == null || !MetalBatTalents.HasTechnicality(caster)
                || TargetKind == MetalBatCatchTargetKind.None)
                return false;

            if (TargetKind == MetalBatCatchTargetKind.Projectile)
            {
                var proj = FindProjectile(sim, TrackedId);
                if (proj != null && proj.PendingEnd == null)
                {
                    pos = proj.Position;
                    return Vector2.Distance(caster.Position, pos) <= MaxCatchRange;
                }
                if (GraceRemaining > 1e-4f)
                {
                    pos = LastKnownPos;
                    return Vector2.Distance(caster.Position, pos) <= MaxCatchRange;
                }
                return false;
            }

            if (TargetKind == MetalBatCatchTargetKind.Hero)
            {
                var u = sim.GetUnit(TrackedId);
                if (u == null || !u.IsAlive || !sim.CanHitEnemy(caster, u, isDirect: false) || !sim.IsVisibleTo(u, caster))
                    return false;
                if (u.Knockback != null || GraceRemaining > 1e-4f)
                {
                    hero = u;
                    pos = u.Position;
                    return Vector2.Distance(caster.Position, pos) <= MaxCatchRange;
                }
            }
            return false;
        }

        static Projectile FindProjectile(Simulation sim, int id)
        {
            if (sim == null || id < 0) return null;
            var list = sim.Projectiles;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == id) return list[i];
            return null;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            TryResolveLiveTarget(sim, caster, out _, out _);

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            // Defer cooldown when 1st-pressing a knocked-back hero so Stage 1 follow-up slam is ready immediately!
            deferCooldown = TargetKind == MetalBatCatchTargetKind.Hero && CatchStage == 0;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (deferCooldown)
            {
                deferCooldown = false;
                CooldownRemaining = 0f;
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (TryResolveLiveTarget(sim, caster, out var pos, out _))
            {
                var dir = Simulation.SafeDirection(caster.Position, pos, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!TryResolveLiveTarget(sim, caster, out var targetPos, out var hero))
            {
                if (CatchStage == 1)
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                ClearTracking();
                return;
            }

            var fromPos = caster.Position;
            int attackLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);

            // Stage 0 on a knocked-back hero: intercept on their far side, bat them BACK in opposite direction, open Stage 1 slam!
            if (TargetKind == MetalBatCatchTargetKind.Hero && CatchStage == 0 && hero != null)
            {
                var travelDir = hero.Knockback is KnockbackState hkb
                    ? Simulation.SafeDirection(hkb.Start, hkb.End, LastTravelDir, out _)
                    : Simulation.SafeForwardOr(LastTravelDir, Simulation.SafeDirection(caster.Position, hero.Position, caster.Facing, out _));
                var reverseDir = -travelDir;

                var interceptDesired = hero.Position + travelDir * 72f;
                var blinkPos = MetalBatTUnbroken.ResolveSafeBlinkPoint(sim, caster, interceptDesired, hero.Position);
                caster.Knockback = null;
                caster.MoveTarget = null;
                caster.Position = blinkPos;
                caster.LastTeleportTick = sim.Tick;
                Simulation.Face(caster, reverseDir, instant: true);
                sim.SettleUnit(caster);
                sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: fromPos);

                float rawDmg = MetalBatD.AttackPower(caster) * ReverseDamageMultiplier;
                var def = sim.ResolveDefense(hero, attackLvl, reverseDir, caster.Position, canParry: false, out _, hero.Position,
                    blockedDamage: sim.EstimateHitDamage(caster, hero, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float preHp = hero.Health;
                    float dealt = sim.ApplyMagicalDamage(caster, hero, rawDmg);
                    if (!sim.WasHitCountered(caster, hero, dealt))
                    {
                        if (hero.Kind != UnitKind.Ward)
                            MetalBatD.Of(caster)?.AddSpirit(caster, 8f);
                        if (hero.IsAlive && ReverseStunDuration > 0f)
                            sim.ApplyModifier<StunModifier>(hero, caster, ReverseStunDuration);
                        if (hero.IsAlive && ReverseKnockbackDistance > 0f && sim.CanDisplaceAfterHit(caster, hero, preHp, dealt))
                        {
                            sim.ApplyKnockback(hero, caster, reverseDir, ReverseKnockbackDistance, ReverseKnockbackDuration,
                                height: 75f, source: this);
                        }
                    }
                }

                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                    position: hero.Position, secondaryId: CueCatchReverse);

                if (hero.IsAlive)
                {
                    CatchStage = 1;
                    TrackedId = hero.Id;
                    LastKnownPos = hero.Position;
                    LastTravelDir = reverseDir;
                    GraceRemaining = GraceDuration;
                    Stage1Remaining = Stage1MaxDuration;
                    CooldownRemaining = 0f;
                }
                else
                {
                    ClearTracking();
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                }
                return;
            }

            // Projectile / Object catch OR Hero Stage 1 follow-up: leap there and slam the ground!
            var approachDir = Simulation.SafeDirection(fromPos, targetPos, caster.Facing, out _);
            var desiredSlamPos = hero != null ? targetPos - approachDir * 52f : targetPos;
            var slamBlinkPos = MetalBatTUnbroken.ResolveSafeBlinkPoint(sim, caster, desiredSlamPos, targetPos);

            caster.Knockback = null;
            caster.MoveTarget = null;
            caster.Position = slamBlinkPos;
            caster.LastTeleportTick = sim.Tick;
            Simulation.Face(caster, approachDir, instant: true);
            sim.SettleUnit(caster);
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: fromPos);

            var slamCenter = hero != null ? hero.Position : slamBlinkPos;
            float slamRaw = MetalBatD.AttackPower(caster) * SlamDamageMultiplier;
            float reachSq = (SlamRadius + Simulation.HullRadius) * (SlamRadius + Simulation.HullRadius);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                if (Vector2.DistanceSquared(slamCenter, seen) > reachSq) continue;

                var outDir = Simulation.SafeDirection(slamCenter, seen, approachDir, out _);
                var def = sim.ResolveDefense(enemy, attackLvl, outDir, slamCenter, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, slamRaw, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, slamRaw);
                if (sim.WasHitCountered(caster, enemy, dealt)) continue;

                if (enemy.Kind != UnitKind.Ward)
                    MetalBatD.Of(caster)?.AddSpirit(caster, 6f);
                if (enemy.IsAlive && SlamStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(enemy, caster, SlamStunDuration);
                if (SlamKnockbackDistance > 0f && SlamKnockbackDuration > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt))
                    sim.ApplyKnockback(enemy, caster, outDir, SlamKnockbackDistance, SlamKnockbackDuration, height: 95f, source: this);
            }

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                position: slamCenter, secondaryId: CueCatchSlam);

            ClearTracking();
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (TargetKind == MetalBatCatchTargetKind.None) return;
            if (!MetalBatTalents.HasTechnicality(caster) || !caster.IsAlive)
            {
                ClearTracking();
                return;
            }

            if (TargetKind == MetalBatCatchTargetKind.Projectile)
            {
                var proj = FindProjectile(sim, TrackedId);
                if (proj != null && proj.PendingEnd == null)
                {
                    LastKnownPos = proj.Position;
                    LastTravelDir = Simulation.SafeForwardOr(proj.Direction, LastTravelDir);
                    GraceRemaining = GraceDuration;
                }
                else
                {
                    GraceRemaining -= dt;
                    if (GraceRemaining <= 1e-4f) ClearTracking();
                }
                return;
            }

            if (TargetKind == MetalBatCatchTargetKind.Hero)
            {
                var hero = sim.GetUnit(TrackedId);
                if (hero == null || !hero.IsAlive)
                {
                    if (CatchStage == 1) CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                    ClearTracking();
                    return;
                }

                LastKnownPos = hero.Position;
                if (hero.Knockback != null)
                {
                    LastTravelDir = Simulation.SafeDirection(hero.Knockback.Start, hero.Knockback.End, LastTravelDir, out _);
                    GraceRemaining = GraceDuration;
                }
                else
                {
                    GraceRemaining -= dt;
                }

                if (CatchStage == 1)
                {
                    Stage1Remaining -= dt;
                    if (Stage1Remaining <= 1e-4f || GraceRemaining <= 1e-4f)
                    {
                        CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                        ClearTracking();
                    }
                }
                else if (GraceRemaining <= 1e-4f)
                {
                    ClearTracking();
                }
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) =>
            MetalBatD.Of(caster)?.HandleWallSlam(sim, caster, this, target);
        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) =>
            MetalBatD.Of(caster)?.HandleUnitCollision(sim, caster, this, knocked, hitUnit);
        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) =>
            MetalBatD.Of(caster)?.HandlePropCollision(sim, caster, this, knocked, propId);

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearTracking();

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            deferCooldown = false;
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ClearTracking();
        }

        internal override bool HasSnapshotState =>
            TargetKind != MetalBatCatchTargetKind.None || TrackedId != -1
            || GraceRemaining > 0f || CatchStage != 0 || Stage1Remaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)TargetKind);
            w.Write(TrackedId);
            w.Write(LastKnownPos.X);
            w.Write(LastKnownPos.Y);
            w.Write(LastTravelDir.X);
            w.Write(LastTravelDir.Y);
            w.Write(GraceRemaining);
            w.Write(CatchStage);
            w.Write(Stage1Remaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte kindByte = r.ReadByte();
            int id = r.ReadInt32();
            var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float grace = r.ReadSingle();
            byte stage = r.ReadByte();
            float stage1 = r.ReadSingle();
            if (kindByte > (byte)MetalBatCatchTargetKind.Hero || id < -1
                || !Simulation.IsFinite(pos) || !Simulation.IsFinite(dir)
                || !(grace >= 0f && grace <= 10f) || stage > 1 || !(stage1 >= 0f && stage1 <= 10f))
                throw new InvalidDataException("Bad MetalBatTCatch snapshot state.");
            TargetKind = (MetalBatCatchTargetKind)kindByte;
            TrackedId = id;
            LastKnownPos = pos;
            LastTravelDir = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : Vector2.UnitX;
            GraceRemaining = grace;
            CatchStage = stage;
            Stage1Remaining = stage1;
        }

        internal override void ResetSnapshotState() => ClearTracking();
    }
}
