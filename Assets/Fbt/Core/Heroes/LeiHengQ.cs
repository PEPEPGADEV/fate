using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LeiHengSlashCastMode : byte { None = 0, ChargeDash = 1, CloseFlurry = 2 }

    /// <summary>
    /// Shared base for Lei Heng Q (<see cref="LeiHengQ"/> — Double Slash - Blast [爆]) and
    /// W (<see cref="LeiHengW"/> — Triple Slash - Blast [爆]):
    /// - Distant cast: enters charge pose (0.5 s min .. 1.0 s max). Longer charge = faster dash; faster dash = higher
    ///   damage (Tigermark Rounds add +30% dash speed and inflict Burn). Cuts through all targets along the path;
    ///   pressing any other ready skill (including this skill's recast) stops the dash at the current position and
    ///   immediately casts that skill.
    /// - Close-range alt cast: if a visible enemy is standing within <see cref="CloseRange"/> at cast start, skips the
    ///   dash and performs a melee slash series instead (2 hits for Q, 3 hits for W), spending 1 round per hit.
    /// </summary>
    public abstract class LeiHengSlashDashBase : Ability
    {
        protected const float MeleeStandOff = 64f;
        protected const float BodyBlockHalfWidth = 135f;
        public const float SpeedBonusDamageRatio = 1.0f;
        public const float MaxSpeedBonusDamagePct = 100f;

        public int CombatLevel { get; set; } = 1;
        public float MinChargeTime { get; protected set; } = 0.5f;
        public float CloseRange { get; protected set; } = 280f;
        public float CloseCastTime { get; protected set; } = 0.20f;
        public float CloseHitInterval { get; protected set; } = 0.22f;
        public float CloseStepDistance { get; protected set; } = 125f;
        public float CloseSlashRadius { get; protected set; } = 275f;
        public float CloseSlashAngle { get; protected set; } = 200f;
        public float CloseDamageMultiplier { get; protected set; } = 1.10f;
        public float CloseBlastBonusMultiplier { get; protected set; } = 0.25f;
        public float CloseHitKnockbackDistance { get; protected set; } = 100f;
        public float CloseHitKnockbackDuration { get; protected set; } = 0.12f;
        public float CloseFinalKnockbackDistance { get; protected set; } = 160f;
        public float CloseFinalKnockbackDuration { get; protected set; } = 0.16f;
        public float MinDashDistance { get; protected set; } = 750f;
        public float MaxDashDistance { get; protected set; } = 1150f;
        public float MinDashSpeed { get; protected set; } = 1900f;
        public float MaxDashSpeed { get; protected set; } = 3400f;
        public float HitRadius { get; protected set; } = 130f;
        public float CollisionRadius { get; protected set; } = 100f;
        public float MinDamageMultiplier { get; protected set; } = 0.80f;
        public float MaxDamageMultiplier { get; protected set; } = 1.60f;
        public float RecastWindow { get; protected set; } = 2.5f;
        public int BurnStacks { get; protected set; } = 2;
        public int SavageBurnStacks { get; protected set; } = 4;
        public int TremorStacks { get; protected set; } = 1;

        public LeiHengSlashCastMode ActiveCastMode { get; internal set; }
        public bool ReleaseQueued { get; internal set; }
        public float RecastRemaining { get; internal set; }
        public LeiHengAmmoKind ActiveDashAmmo { get; internal set; }
        public float ActiveDashChargeT { get; internal set; }
        public float ActiveDashSpeedMult { get; internal set; }
        public int FlurryHitsRemaining { get; internal set; }
        public float FlurryStepRemaining { get; internal set; }
        public int FlurrySlashIndex { get; internal set; }
        public Vector2 FlurryDirection { get; internal set; }

        public bool RecastOpen => RecastRemaining > 1e-4f;
        public bool IsChargingDash(Unit caster) => caster?.Casting == this && ActiveCastMode == LeiHengSlashCastMode.ChargeDash;
        public bool IsCloseFlurryActive(Unit caster) =>
            FlurryHitsRemaining > 0 || (caster?.Casting == this && ActiveCastMode == LeiHengSlashCastMode.CloseFlurry);

        public abstract int CloseHitCount { get; }
        protected abstract Ability RecastAbility { get; }

        public static int EncodeSlashCue(int slashIndex, LeiHengAmmoKind ammo) =>
            (slashIndex & 0xF) | (((int)ammo & 0x3) << 4);

        public static void DecodeSlashCue(int secondaryId, out int slashIndex, out LeiHengAmmoKind ammo)
        {
            slashIndex = secondaryId & 0xF;
            int rawAmmo = (secondaryId >> 4) & 0x3;
            ammo = rawAmmo <= (int)LeiHengAmmoKind.Savage ? (LeiHengAmmoKind)rawAmmo : LeiHengAmmoKind.None;
        }

        protected void LoadSharedData(string name, int defaultLevel, float defaultCooldown, float defaultCloseMult, float defaultMinMult, float defaultMaxMult)
        {
            var kv = HeroData.Ability(name);
            var v = Kv1.Block(kv, "AbilityValues");
            CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", defaultLevel));
            CastTime = Math.Max(0.5f, Kv1.Float(v, "custom_cast_time", 1.0f));
            MinChargeTime = Math.Clamp(Kv1.Float(v, "min_charge_time", 0.5f), 0.1f, CastTime);
            Cooldown = Kv1.Float(v, "custom_cooldown", defaultCooldown);
            CloseRange = Math.Max(1f, Kv1.Float(v, "close_range", 280f));
            CloseCastTime = Math.Max(0.05f, Kv1.Float(v, "close_cast_time", 0.20f));
            CloseHitInterval = Math.Max(0.05f, Kv1.Float(v, "close_hit_interval", 0.22f));
            CloseStepDistance = Math.Max(0f, Kv1.Float(v, "close_step_distance", 125f));
            CloseSlashRadius = Math.Max(50f, Kv1.Float(v, "close_slash_radius", 275f));
            CloseSlashAngle = Math.Clamp(Kv1.Float(v, "close_slash_angle", 200f), 30f, 360f);
            CloseDamageMultiplier = Kv1.Float(v, "close_damage_multiplier", defaultCloseMult);
            CloseBlastBonusMultiplier = Kv1.Float(v, "close_blast_bonus_multiplier", 0.25f);
            CloseHitKnockbackDistance = Math.Max(0f, Kv1.Float(v, "close_hit_knockback_distance", 100f));
            CloseHitKnockbackDuration = Math.Max(0f, Kv1.Float(v, "close_hit_knockback_duration", 0.12f));
            CloseFinalKnockbackDistance = Math.Max(0f, Kv1.Float(v, "close_final_knockback_distance", 160f));
            CloseFinalKnockbackDuration = Math.Max(0f, Kv1.Float(v, "close_final_knockback_duration", 0.16f));
            MinDashDistance = Math.Max(100f, Kv1.Float(v, "min_dash_distance", 750f));
            MaxDashDistance = Math.Max(MinDashDistance, Kv1.Float(v, "max_dash_distance", 1150f));
            MinDashSpeed = Math.Max(100f, Kv1.Float(v, "min_dash_speed", 1900f));
            MaxDashSpeed = Math.Max(MinDashSpeed, Kv1.Float(v, "max_dash_speed", 3400f));
            HitRadius = Math.Max(20f, Kv1.Float(v, "hit_radius", 130f));
            CollisionRadius = Math.Max(20f, Kv1.Float(v, "collision_radius", 100f));
            MinDamageMultiplier = Kv1.Float(v, "min_damage_multiplier", defaultMinMult);
            MaxDamageMultiplier = Math.Max(MinDamageMultiplier, Kv1.Float(v, "max_damage_multiplier", defaultMaxMult));
            RecastWindow = Math.Max(0.5f, Kv1.Float(v, "recast_window", 2.5f));
            BurnStacks = Math.Max(0, (int)Kv1.Float(v, "burn_stacks", 2f));
            SavageBurnStacks = Math.Max(0, (int)Kv1.Float(v, "savage_burn_stacks", 4f));
            TremorStacks = Math.Max(0, (int)Kv1.Float(v, "tremor_stacks", 1f));
        }

        static bool HasUnstoppableStrikes(Unit caster) => LeiHengShinModifier.Of(caster) != null;

        protected override float MinCastTime => Math.Min(MinChargeTime, CloseCastTime);
        public override float CastTimeFor(Unit caster) =>
            ActiveCastMode == LeiHengSlashCastMode.CloseFlurry ? CloseCastTime : CastTime;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxDashDistance;
        public override float InnerRangeHintFor(Unit caster) => CloseRange;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;
        public override bool SupportsHoldChargeRelease(Unit caster) => true;
        public override bool CastCountsUp => ActiveCastMode != LeiHengSlashCastMode.CloseFlurry;
        internal override bool CancelsDashOnOrder(Unit caster) => false;
        internal override bool CancelsDashOnCast(Unit caster) => true;
        internal override bool BlocksActions(Unit caster) => FlurryHitsRemaining > 0;
        internal override bool IgnoresStunDuringCast(Unit caster) => ActiveCastMode == LeiHengSlashCastMode.CloseFlurry && HasUnstoppableStrikes(caster);
        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => HasUnstoppableStrikes(caster);
        internal override bool IgnoresStunDuringActive(Unit caster) => FlurryHitsRemaining > 0 && HasUnstoppableStrikes(caster);

        public float ChargeElapsed(Unit caster) =>
            caster == null ? 0f : Math.Clamp(CastTime - caster.CastRemaining, 0f, CastTime);

        public override float CastFraction(Unit caster)
        {
            if (caster == null) return -1f;
            if (ActiveCastMode == LeiHengSlashCastMode.CloseFlurry)
                return CloseCastTime > 0f ? Math.Clamp(1f - caster.CastRemaining / CloseCastTime, 0f, 1f) : 1f;
            return CastTime > 0f ? Math.Clamp(ChargeElapsed(caster) / CastTime, 0f, 1f) : 1f;
        }

        public override float CastDisplayValue(Unit caster) =>
            ActiveCastMode == LeiHengSlashCastMode.CloseFlurry ? (caster?.CastRemaining ?? 0f) : ChargeElapsed(caster);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            (IsChargingDash(caster) && caster.IsAlive && !caster.IsStunned) || base.CanUseInCurrentState(sim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) => FlurryHitsRemaining == 0;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            RecastRemaining > 0f && RecastAbility != null ? RecastAbility : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (RecastRemaining > 0f && RecastWindow > 0f)
            {
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public float BaseChargeDamageMultiplier(float chargeT) =>
            MinDamageMultiplier + (MaxDamageMultiplier - MinDamageMultiplier) * Math.Clamp(chargeT, 0f, 1f);

        public static float DashSpeedDamageFactor(float speedMult) =>
            1f + Math.Clamp(speedMult - 1f, 0f, MaxSpeedBonusDamagePct * 0.01f / SpeedBonusDamageRatio) * SpeedBonusDamageRatio;

        public float DashDamageMultiplier(float chargeT, float speedMult) =>
            BaseChargeDamageMultiplier(chargeT) * DashSpeedDamageFactor(speedMult);

        public float DashDamageMultiplier(float speed)
        {
            if (speed <= MaxDashSpeed)
            {
                float span = Math.Max(1f, MaxDashSpeed - MinDashSpeed);
                float chargeT = Math.Clamp((speed - MinDashSpeed) / span, 0f, 1f);
                return DashDamageMultiplier(chargeT, 1f);
            }
            float speedMult = MaxDashSpeed > 0f ? speed / MaxDashSpeed : 1f;
            return DashDamageMultiplier(1f, speedMult);
        }

        public float RawDashDamage(Unit caster, float speed) =>
            LeiHengD.AttackPower(caster) * DashDamageMultiplier(speed);

        public float RawDashDamage(Unit caster, float chargeT, float speedMult) =>
            LeiHengD.AttackPower(caster) * DashDamageMultiplier(chargeT, speedMult);

        float ActiveDashMultiplier(DashState dash) =>
            ActiveDashSpeedMult > 0f
                ? DashDamageMultiplier(ActiveDashChargeT, ActiveDashSpeedMult)
                : DashDamageMultiplier(dash?.Speed ?? MinDashSpeed);

        protected Unit FindNearestCloseEnemy(Simulation sim, Unit caster)
        {
            float r2 = CloseRange * CloseRange;
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind == UnitKind.Ward || !sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster))
                    continue;
                var seen = sim.SeenPosition(caster, u);
                float d2 = Vector2.DistanceSquared(caster.Position, seen);
                if (d2 <= r2 && d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = u;
                }
            }
            return best;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (IsChargingDash(caster) && caster.IsAlive && !caster.IsStunned)
            {
                if (Simulation.TryDirection(caster.Position, target.Point, out var dir, out _))
                {
                    Simulation.Face(caster, dir, instant: true);
                    caster.CastTarget = target;
                }
                if (ChargeElapsed(caster) >= MinChargeTime - 1e-4f)
                    sim.CompleteCast(caster, notifyReaction: true);
                else
                    ReleaseQueued = true;
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            ReleaseQueued = false;
            var nearby = FindNearestCloseEnemy(sim, caster);
            if (nearby != null)
            {
                ActiveCastMode = LeiHengSlashCastMode.CloseFlurry;
                var aimPoint = Vector2.DistanceSquared(caster.Position, target.Point) > 16f
                    ? target.Point
                    : sim.SeenPosition(caster, nearby);
                FlurryDirection = Simulation.SafeDirection(caster.Position, aimPoint, caster.Facing, out _);
                return;
            }
            ActiveCastMode = LeiHengSlashCastMode.ChargeDash;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            ReleaseQueued = false;
            if (ActiveCastMode == LeiHengSlashCastMode.CloseFlurry)
            {
                caster.CastRemaining = CloseCastTime;
                Simulation.Face(caster, Simulation.SafeForwardOr(FlurryDirection, caster.Facing), instant: true);
                return;
            }
            if (ActiveCastMode == LeiHengSlashCastMode.None)
                ActiveCastMode = LeiHengSlashCastMode.ChargeDash;
            caster.CastRemaining = CastTime;
            var chargeDir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, chargeDir, instant: true);
        }

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            if (ActiveCastMode == LeiHengSlashCastMode.CloseFlurry)
                FlurryDirection = dir;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            return true;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            ActiveCastMode = LeiHengSlashCastMode.None;
            ReleaseQueued = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var mode = ActiveCastMode;
            ActiveCastMode = LeiHengSlashCastMode.None;
            ReleaseQueued = false;

            if (mode == LeiHengSlashCastMode.CloseFlurry)
            {
                var fallback = FlurryDirection.LengthSquared() > 1e-6f ? FlurryDirection : caster.Facing;
                FlurryDirection = Simulation.SafeDirection(caster.Position, target.Point, fallback, out _);
                Simulation.Face(caster, FlurryDirection, instant: true);

                if (CloseHitCount > 1)
                {
                    FlurryHitsRemaining = CloseHitCount - 1;
                    FlurryStepRemaining = CloseHitInterval;
                    FlurrySlashIndex = 1;
                }
                PerformCloseSlash(sim, caster, slashIndex: 1, isFinal: CloseHitCount <= 1);
                return;
            }

            if (!caster.IsAlive || caster.IsComboAnchored) return;

            float chargeTime = Math.Clamp(ChargeElapsed(caster), MinChargeTime, CastTime);
            float chargeSpan = Math.Max(1e-4f, CastTime - MinChargeTime);
            float chargeT = CastTime > MinChargeTime ? Math.Clamp((chargeTime - MinChargeTime) / chargeSpan, 0f, 1f) : 1f;

            var d = LeiHengD.Of(caster);
            int dashLevel = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            ActiveDashAmmo = ammo;

            float extraDashPct = chargeT >= 0.99f && LeiHengTalents.HasLetsDance(caster)
                ? LeiHengTalents.LetsDanceDashSpeedBonusPct
                : 0f;
            float speedMult = LeiHengD.ComputeDashSpeedMultiplier(caster, ammo, extraDashPct);
            float baseSpeed = MinDashSpeed + (MaxDashSpeed - MinDashSpeed) * chargeT;
            float speed = Math.Max(1f, baseSpeed * speedMult);
            float dist = Math.Max(1f, MinDashDistance + (MaxDashDistance - MinDashDistance) * chargeT);

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            ActiveDashChargeT = chargeT;
            ActiveDashSpeedMult = speedMult;

            var dp = new DashParams
            {
                Duration = dist / speed, HitRadius = HitRadius, ForwardRadius = -1f, CollisionRadius = CollisionRadius,
                Level = dashLevel, LevelClampDelta = (sbyte)clampDelta, StopOnHit = false, TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + dir * dist, speed, dp);
            if (caster.Dash == null)
            {
                ActiveDashAmmo = LeiHengAmmoKind.None;
                ActiveDashChargeT = 0f;
                ActiveDashSpeedMult = 0f;
            }

            RecastRemaining = RecastWindow;
            if (RecastAbility != null) RecastAbility.CooldownRemaining = 0f;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (FlurryHitsRemaining <= 0) return false;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                CancelFlurry();
                return false;
            }

            Simulation.Face(caster, Simulation.SafeForwardOr(FlurryDirection, caster.Facing), instant: true);
            FlurryStepRemaining -= dt;
            if (FlurryStepRemaining > 1e-4f) return true;

            FlurrySlashIndex++;
            FlurryHitsRemaining--;
            PerformCloseSlash(sim, caster, FlurrySlashIndex, isFinal: FlurryHitsRemaining == 0);
            if (FlurryHitsRemaining > 0) FlurryStepRemaining = CloseHitInterval;
            else CancelFlurry();
            return true;
        }

        void PerformCloseSlash(Simulation sim, Unit caster, int slashIndex, bool isFinal)
        {
            var dir = Simulation.SafeForwardOr(FlurryDirection, caster.Facing);
            FlurryDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            int slashLevel = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            StepForwardMelee(sim, caster, dir, CloseStepDistance, attackLevel: slashLevel, attackLevelClampDelta: clampDelta);

            var d = LeiHengD.Of(caster);
            var ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: EncodeSlashCue(slashIndex, ammo));

            float bonus = ammo != LeiHengAmmoKind.None ? CloseBlastBonusMultiplier : 0f;
            float rawDmg = LeiHengD.AttackPower(caster) * (CloseDamageMultiplier + bonus);
            int burn = ammo == LeiHengAmmoKind.Savage ? SavageBurnStacks : ammo == LeiHengAmmoKind.Tigermark ? BurnStacks : 0;
            float kbDist = isFinal ? CloseFinalKnockbackDistance : CloseHitKnockbackDistance;
            float kbDur = isFinal ? CloseFinalKnockbackDuration : CloseHitKnockbackDuration;
            ExecuteArcSlash(sim, caster, this, dir, CloseSlashRadius, CloseSlashAngle, rawDmg, slashLevel,
                burn, TremorStacks, kbDist, kbDur, clampDelta: clampDelta);
        }

        internal static void StepForwardMelee(Simulation sim, Unit caster, Vector2 dir, float stepDistance, int directTargetId = -1, bool useLivePositions = false, int attackLevel = 0, int attackLevelClampDelta = 0)
        {
            caster.MoveTarget = null;
            caster.Knockback = null;
            if (stepDistance <= 1e-4f) return;

            float allowedStep = stepDistance;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                bool isDirect = u.Id == directTargetId;
                if (!sim.CanHitEnemy(caster, u, isDirect: isDirect) || (!isDirect && !sim.IsVisibleTo(u, caster))) continue;
                var pos = useLivePositions ? u.Position : sim.SeenPosition(caster, u);
                var rel = pos - caster.Position;
                float along = Vector2.Dot(rel, dir);
                if (along <= 0f) continue;
                float perp = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                if (perp <= BodyBlockHalfWidth)
                    allowedStep = Math.Min(allowedStep, Math.Max(0f, along - MeleeStandOff));
            }
            if (allowedStep <= 1e-4f) return;

            var origin = caster.Position;
            var moved = sim.SlidePath(caster, origin, dir, allowedStep, attackLevel, attackLevelClampDelta);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte startZone = sim.Nav.ZoneId(origin.X, origin.Y);
                ushort startComp = sim.Nav.ComponentId(origin.X, origin.Y);
                moved = sim.Nav.SettleDashPosition(moved, origin, startZone, startComp);
            }
            caster.Position = sim.FindClearSpace(caster, moved);
        }

        internal static void ExecuteArcSlash(Simulation sim, Unit caster, Ability source, Vector2 dir, float radius, float angle,
            float rawDmg, int level, int burnStacks, int tremorStacks, float knockbackDist, float knockbackDur, float stunDuration = 0f, int clampDelta = 0, int directTargetId = -1, bool useLivePositions = false)
        {
            var d = LeiHengD.Of(caster);
            d?.TriggerBladeDeflection(sim, caster, dir, radius, angle);
            float maxReach = radius + Simulation.HullRadius;
            float minDot = MathF.Cos(angle * MathF.PI / 360f);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                bool isDirect = enemy.Id == directTargetId;
                if (!sim.CanHitEnemy(caster, enemy, isDirect: isDirect)) continue;
                var seen = useLivePositions ? enemy.Position : sim.SeenPosition(caster, enemy);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > maxReach) continue;
                if (angle < 360f && dist > 1e-4f && Vector2.Dot(dir, offset) < dist * minDot - 1e-6f) continue;

                var def = sim.ResolveDefense(enemy, level, dir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: source, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHitHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                if (sim.WasHitCountered(caster, enemy, dealt)) continue;
                if (enemy.IsAlive)
                {
                    if (stunDuration > 0f) sim.ApplyModifier<StunModifier>(enemy, caster, stunDuration);
                    if (tremorStacks > 0) d?.AddTremor(sim, caster, enemy, tremorStacks, isDirect: isDirect);
                    if (burnStacks > 0) d?.ApplyBurn(sim, caster, enemy, burnStacks, isDirect: isDirect);
                }
                if (knockbackDist > 0f && knockbackDur > 0f && sim.CanDisplaceAfterHit(caster, enemy, preHitHp, dealt))
                    sim.ApplyKnockback(enemy, caster, dir, knockbackDist, knockbackDur, source: source);
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, LeiHengD.AttackPower(caster) * ActiveDashMultiplier(dash), magical: true);

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float dealt = sim.ApplyMagicalDamage(caster, target, LeiHengD.AttackPower(caster) * ActiveDashMultiplier(caster.Dash));
            if (sim.WasHitCountered(caster, target, dealt)) return;
            sim.EmitEvent(caster.Id, SimEventKind.DashHit, caster.Dash?.AbilityIndex ?? caster.abilities.IndexOf(this),
                position: target.Position, secondaryId: target.Id);
            if (target.IsAlive)
            {
                if (LeiHengTalents.HasStaggeringStrength(caster))
                    sim.ApplyModifier<StunModifier>(target, caster, LeiHengTalents.StaggeringStrengthStunDuration);
                var d = LeiHengD.Of(caster);
                if (TremorStacks > 0) d?.AddTremor(sim, caster, target, TremorStacks);
                if (ActiveDashAmmo != LeiHengAmmoKind.None)
                {
                    int burn = ActiveDashAmmo == LeiHengAmmoKind.Savage ? SavageBurnStacks : BurnStacks;
                    d?.ApplyBurn(sim, caster, target, burn);
                }
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            ActiveDashAmmo = LeiHengAmmoKind.None;
            ActiveDashChargeT = 0f;
            ActiveDashSpeedMult = 0f;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining > 0f)
            {
                RecastRemaining -= dt;
                if (RecastRemaining <= 1e-4f) RecastRemaining = 0f;
            }
            if (caster.Casting != this && ActiveCastMode != LeiHengSlashCastMode.None)
            {
                ActiveCastMode = LeiHengSlashCastMode.None;
                ReleaseQueued = false;
            }
            else if (IsChargingDash(caster) && ReleaseQueued && caster.IsAlive && !caster.IsStunned
                && ChargeElapsed(caster) >= MinChargeTime - 1e-4f)
            {
                ReleaseQueued = false;
                sim.CompleteCast(caster, notifyReaction: true);
            }
        }

        void CancelFlurry() { FlurryHitsRemaining = 0; FlurryStepRemaining = 0f; FlurrySlashIndex = 0; }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster)) CancelFlurry();
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ActiveCastMode = LeiHengSlashCastMode.None; ReleaseQueued = false; RecastRemaining = 0f;
            ActiveDashAmmo = LeiHengAmmoKind.None; ActiveDashChargeT = 0f; ActiveDashSpeedMult = 0f; CancelFlurry();
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ActiveCastMode = LeiHengSlashCastMode.None; ReleaseQueued = false; RecastRemaining = 0f;
            ActiveDashAmmo = LeiHengAmmoKind.None; ActiveDashChargeT = 0f; ActiveDashSpeedMult = 0f; CancelFlurry();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) { CancelActive(sim, caster); ResetSnapshotState(); }

        internal override bool HasSnapshotState =>
            ActiveCastMode != LeiHengSlashCastMode.None || ReleaseQueued
            || RecastRemaining > 0f || ActiveDashAmmo != LeiHengAmmoKind.None
            || ActiveDashChargeT != 0f || ActiveDashSpeedMult != 0f
            || FlurryHitsRemaining > 0 || FlurryStepRemaining > 0f
            || FlurrySlashIndex != 0 || FlurryDirection != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)ActiveCastMode); w.Write(ReleaseQueued); w.Write(RecastRemaining); w.Write((byte)ActiveDashAmmo);
            w.Write(ActiveDashChargeT); w.Write(ActiveDashSpeedMult);
            w.Write((byte)Math.Clamp(FlurryHitsRemaining, 0, 8)); w.Write(FlurryStepRemaining);
            w.Write((byte)Math.Clamp(FlurrySlashIndex, 0, 8)); w.Write(FlurryDirection.X); w.Write(FlurryDirection.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte modeByte = r.ReadByte(); ReleaseQueued = r.ReadBoolean(); RecastRemaining = r.ReadSingle();
            byte rawAmmo = r.ReadByte(); float dashChargeT = r.ReadSingle(); float dashSpeedMult = r.ReadSingle();
            byte flurryRem = r.ReadByte(); FlurryStepRemaining = r.ReadSingle();
            byte flurryIdx = r.ReadByte(); var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (modeByte > (byte)LeiHengSlashCastMode.CloseFlurry
                || !float.IsFinite(RecastRemaining) || RecastRemaining < 0f || RecastRemaining > 60f
                || rawAmmo > (byte)LeiHengAmmoKind.Savage
                || !float.IsFinite(dashChargeT) || dashChargeT < 0f || dashChargeT > 1f
                || !float.IsFinite(dashSpeedMult) || dashSpeedMult < 0f || dashSpeedMult > 5f
                || flurryRem > 8
                || !float.IsFinite(FlurryStepRemaining) || FlurryStepRemaining < 0f || FlurryStepRemaining > 10f
                || flurryIdx > 8 || !Simulation.IsFinite(dir))
                throw new InvalidDataException("Bad LeiHengSlashDash snapshot state.");
            ActiveCastMode = (LeiHengSlashCastMode)modeByte; ActiveDashAmmo = (LeiHengAmmoKind)rawAmmo;
            ActiveDashChargeT = dashChargeT; ActiveDashSpeedMult = dashSpeedMult;
            FlurryHitsRemaining = flurryRem; FlurrySlashIndex = flurryIdx;
            FlurryDirection = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : default;
        }

        internal override void ResetSnapshotState()
        {
            ActiveCastMode = LeiHengSlashCastMode.None; ReleaseQueued = false; RecastRemaining = 0f;
            ActiveDashAmmo = LeiHengAmmoKind.None; ActiveDashChargeT = 0f; ActiveDashSpeedMult = 0f;
            FlurryHitsRemaining = 0; FlurryStepRemaining = 0f;
            FlurrySlashIndex = 0; FlurryDirection = default;
        }
    }

    /// <summary>
    /// Lei Heng Q (lei_heng_q — Double Slash - Blast [爆]):
    /// Charged piercing dash (0.5..1.0 s charge) opening 1-slash recast <see cref="LeiHengQRecast"/>,
    /// or 2-hit melee slash series if an enemy stands nearby.
    /// </summary>
    public sealed class LeiHengQ : LeiHengSlashDashBase
    {
        public const string Name = "lei_heng_q";

        public LeiHengQRecast Recast { get; internal set; }
        public override int CloseHitCount => 2;
        protected override Ability RecastAbility => Recast;

        public static LeiHengQ Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 0 && unit.Abilities[0] is LeiHengQ q)
                return q;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengQ found) return found;
            return null;
        }

        public static LeiHengQ FromData()
        {
            var q = new LeiHengQ();
            q.LoadSharedData(Name, defaultLevel: 1, defaultCooldown: 8.5f, defaultCloseMult: 1.10f, defaultMinMult: 0.80f, defaultMaxMult: 1.60f);
            return q;
        }
    }

    /// <summary>
    /// Lei Heng Q recast (lei_heng_q_recast — Double Slash - Blast [爆] follow-up):
    /// Single frontal slash (can interrupt Q's dash mid-flight at the current point), spending 1 round to apply Burn.
    /// </summary>
    public sealed class LeiHengQRecast : Ability
    {
        public const string Name = "lei_heng_q_recast";

        public int CombatLevel { get; set; } = 1;
        public float StepDistance { get; private set; } = 145f;
        public float SlashRadius { get; private set; } = 275f;
        public float SlashAngle { get; private set; } = 200f;
        public float DamageMultiplier { get; private set; } = 1.20f;
        public float TigermarkBonusMultiplier { get; private set; } = 0.30f;
        public float SavageBonusMultiplier { get; private set; } = 0.55f;
        public float KnockbackDistance { get; private set; } = 180f;
        public float KnockbackDuration { get; private set; } = 0.18f;
        public int BurnStacks { get; private set; } = 2;
        public int SavageBurnStacks { get; private set; } = 4;
        public int TremorStacks { get; private set; } = 1;
        public LeiHengQ Primary { get; internal set; }

        public LeiHengAmmoKind LastExecutedAmmo { get; internal set; }

        public static LeiHengQRecast Of(Unit unit) => unit?.FindAbility<LeiHengQRecast>();

        public static LeiHengQRecast FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new LeiHengQRecast
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.14f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0f),
                StepDistance = Kv1.Float(v, "step_distance", 145f),
                SlashRadius = Kv1.Float(v, "slash_radius", 275f),
                SlashAngle = Kv1.Float(v, "slash_angle", 200f),
                DamageMultiplier = Kv1.Float(v, "damage_multiplier", 1.20f),
                TigermarkBonusMultiplier = Kv1.Float(v, "tigermark_bonus_multiplier", 0.30f),
                SavageBonusMultiplier = Kv1.Float(v, "savage_bonus_multiplier", 0.55f),
                KnockbackDistance = Kv1.Float(v, "knockback_distance", 180f),
                KnockbackDuration = Kv1.Float(v, "knockback_duration", 0.18f),
                BurnStacks = Math.Max(0, (int)Kv1.Float(v, "burn_stacks", 2f)),
                SavageBurnStacks = Math.Max(0, (int)Kv1.Float(v, "savage_burn_stacks", 4f)),
                TremorStacks = Math.Max(0, (int)Kv1.Float(v, "tremor_stacks", 1f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => SlashRadius;
        public override float AreaHint => SlashRadius;
        public override float ConeAngleHintFor(Unit caster) => SlashAngle;
        public override bool AimOnHudClick => true;
        internal override bool IgnoresStunDuringCast(Unit caster) => LeiHengShinModifier.Of(caster) != null;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null && Primary.RecastRemaining > 0f;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Primary != null)
                return Primary.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        public float RawSlashDamage(Unit caster, LeiHengAmmoKind ammo)
        {
            float bonus = ammo == LeiHengAmmoKind.Savage ? SavageBonusMultiplier
                : ammo == LeiHengAmmoKind.Tigermark ? TigermarkBonusMultiplier
                : 0f;
            return LeiHengD.AttackPower(caster) * (DamageMultiplier + bonus);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Primary != null)
                Primary.RecastRemaining = 0f;

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            int slashLevel = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            LeiHengSlashDashBase.StepForwardMelee(sim, caster, dir, StepDistance, attackLevel: slashLevel, attackLevelClampDelta: clampDelta);

            var ammo = LeiHengD.Of(caster)?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            LastExecutedAmmo = ammo;
            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: LeiHengSlashDashBase.EncodeSlashCue(1, ammo));

            int burn = ammo == LeiHengAmmoKind.Savage ? SavageBurnStacks : ammo == LeiHengAmmoKind.Tigermark ? BurnStacks : 0;
            LeiHengSlashDashBase.ExecuteArcSlash(sim, caster, this, dir, SlashRadius, SlashAngle,
                RawSlashDamage(caster, ammo), slashLevel, burn, TremorStacks, KnockbackDistance, KnockbackDuration, clampDelta: clampDelta);
        }

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) { CancelActive(sim, caster); ResetSnapshotState(); }

        internal override bool HasSnapshotState => LastExecutedAmmo != LeiHengAmmoKind.None;
        internal override void WriteState(BinaryWriter w) => w.Write((byte)LastExecutedAmmo);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawAmmo = r.ReadByte();
            if (rawAmmo > (byte)LeiHengAmmoKind.Savage) throw new InvalidDataException("Bad LeiHengQRecast snapshot state.");
            LastExecutedAmmo = (LeiHengAmmoKind)rawAmmo;
        }
        internal override void ResetSnapshotState() => LastExecutedAmmo = LeiHengAmmoKind.None;
    }
}
