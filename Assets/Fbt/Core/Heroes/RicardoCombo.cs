using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RicardoComboStage : byte
    {
        None = 0, Dashing = 1, Holding = 2, ThrowFollow = 3, Charging = 4, SkyLeap = 5, Dive = 6, Recovery = 7,
    }

    /// <summary>
    /// Ricardo G combo (ricardo_combo — COMPLETE AND TOTAL EXTERMINATION): LVL 4 Relic-locked
    /// once-per-round finisher. First cast immediately grants max Vengeance stacks (10) and launches
    /// a cursor-steerable grab dash that locks the victim in front of Ricardo for up to 2.0 s while
    /// he aims and recasts G (or auto-throws on expiry), hurling them through enemies and walls,
    /// charging energy on the ground, then leaping skyward and crashing down in a massive meteor AoE slam.
    /// </summary>
    public sealed class RicardoCombo : Ability, ICaptureZoneExcludedAbility
    {
        public const string Name = "ricardo_combo";

        public const int CueDashStart = 1;
        public const int CueGrab = 2;
        public const int CueThrow = 3;
        public const int CueChargeStart = 4;
        public const int CueChargePulse = 5;
        public const int CueSkyLeap = 6;
        public const int CueDiveStart = 7;
        public const int CueImpact = 8;
        public const int CueThrowCollideBase = 100; // 100 + (hitUnitId & 63)

        const float PrimaryCoreRadius = 140f;
        const float HoldVictimDistance = 104f;
        const float HoldVictimHeight = 36f;

        public int CombatLevel { get; set; } = 4;
        public float DashDistance { get; private set; } = 820f;
        public float DashSpeed { get; private set; } = 2400f;
        public float CatchRadius { get; private set; } = 140f;
        public float HoldDuration { get; private set; } = 2.00f;
        public float ThrowDistance { get; private set; } = 1350f;
        public float ThrowDuration { get; private set; } = 0.62f;
        public float ThrowHeight { get; private set; } = 160f;
        public float ThrowHitDamageMultiplier { get; private set; } = 2.40f;
        public float ThrowHitStun { get; private set; } = 1.60f;
        public float WallSlamDamageMultiplier { get; private set; } = 1.40f;
        public float WallSlamStun { get; private set; } = 0.85f;
        public float LeapDelay { get; private set; } = 0.35f;
        public float ChargeDuration { get; private set; } = 0.95f;
        public float LeapDuration { get; private set; } = 0.95f;
        public float LeapHeight { get; private set; } = 560f;
        public float DiveDuration { get; private set; } = 0.28f;
        public float RecoveryDuration { get; private set; } = 0.60f;
        public float LandingPrimaryDamageMultiplier { get; private set; } = 5.20f;
        public float LandingSplashDamageMultiplier { get; private set; } = 3.40f;
        public float MarkedBonusDamageMultiplier { get; private set; } = 1.20f;
        public float LandingRadius { get; private set; } = 360f;
        public float LandingPrimaryStun { get; private set; } = 1.75f;
        public float LandingSplashStun { get; private set; } = 1.10f;

        public RicardoComboStage Stage { get; private set; }
        public int VictimId { get; private set; } = -1;
        public float Elapsed { get; private set; }
        public float HoldRemaining { get; private set; }
        public float Traveled { get; private set; }
        public Vector2 MoveDir { get; private set; } = Vector2.UnitX;
        public Vector2 AimPoint { get; private set; }
        public Vector2 LeapStartPos { get; private set; }
        public Vector2 DiveStartPos { get; private set; }
        public Vector2 LandingPoint { get; private set; }
        public bool GrabEmpowered { get; private set; }
        public bool GrabHadMark { get; private set; }
        public bool ThrowHitEnemyDone { get; private set; }
        public bool VictimStopped { get; private set; }
        public bool ChargePulseEmitted { get; private set; }
        public bool UsedThisRound { get; internal set; }

        public bool Active => Stage != RicardoComboStage.None;
        public bool Protected =>
            Stage >= RicardoComboStage.Holding && Stage <= RicardoComboStage.Dive;

        public static RicardoCombo Of(Unit unit) => unit?.FindAbility<RicardoCombo>();
        public static int EncodeThrowCollideCue(int hitUnitId) => CueThrowCollideBase + (hitUnitId & 63);

        public static bool TryDecodeThrowCollideCue(int secondaryId, out int hitUnitId)
        {
            if (secondaryId >= CueThrowCollideBase && secondaryId < CueThrowCollideBase + 64)
            {
                hitUnitId = secondaryId - CueThrowCollideBase;
                return true;
            }
            hitUnitId = -1;
            return false;
        }

        public static RicardoCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new RicardoCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 4f)),
                CastTime = Math.Max(0.02f, F("custom_cast_time", 0.10f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 240.0f)),
                DashDistance = Math.Max(200f, F("dash_distance", 820f)),
                DashSpeed = Math.Max(600f, F("dash_speed", 2400f)),
                CatchRadius = Math.Max(60f, F("catch_radius", 140f)),
                HoldDuration = Math.Max(0.4f, F("hold_duration", 2.00f)),
                ThrowDistance = Math.Max(150f, F("throw_distance", 1350f)),
                ThrowDuration = Math.Max(0.12f, F("throw_duration", 0.62f)),
                ThrowHeight = Math.Max(20f, F("throw_height", 160f)),
                ThrowHitDamageMultiplier = Math.Max(0f, F("throw_hit_damage_multiplier", 2.40f)),
                ThrowHitStun = Math.Max(0f, F("throw_hit_stun", 1.60f)),
                WallSlamDamageMultiplier = Math.Max(0f, F("wall_slam_damage_multiplier", 1.40f)),
                WallSlamStun = Math.Max(0f, F("wall_slam_stun", 0.85f)),
                LeapDelay = Math.Max(0.05f, F("leap_delay", 0.35f)),
                ChargeDuration = Math.Max(0.10f, F("charge_duration", 0.95f)),
                LeapDuration = Math.Max(0.20f, F("leap_duration", 0.95f)),
                LeapHeight = Math.Max(120f, F("leap_height", 560f)),
                DiveDuration = Math.Max(0.10f, F("dive_duration", 0.28f)),
                RecoveryDuration = Math.Max(0.05f, F("recovery_duration", 0.60f)),
                LandingPrimaryDamageMultiplier = Math.Max(0f, F("landing_primary_damage_multiplier", 5.20f)),
                LandingSplashDamageMultiplier = Math.Max(0f, F("landing_splash_damage_multiplier", 3.40f)),
                MarkedBonusDamageMultiplier = Math.Max(0f, F("marked_bonus_damage_multiplier", 1.20f)),
                LandingRadius = Math.Max(100f, F("landing_radius", 360f)),
                LandingPrimaryStun = Math.Max(0f, F("landing_primary_stun", 1.75f)),
                LandingSplashStun = Math.Max(0f, F("landing_splash_stun", 1.10f)),
            };
        }

        public bool IsExcludedFromCaptureZone(Unit caster) =>
            Stage == RicardoComboStage.SkyLeap || Stage == RicardoComboStage.Dive;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool IsCombo => true;
        public override bool AimOnHudClick => true;
        public override float RangeHint => Stage == RicardoComboStage.Holding ? ThrowDistance : DashDistance;
        public override float AreaHint => LandingRadius;
        public override bool CanSteerActive(Unit caster) =>
            Stage == RicardoComboStage.Dashing || Stage == RicardoComboStage.Holding;
        internal override bool AffectsUnitHeight => true;
        internal override bool CollidesKnockbackWithUnits => true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.RicardoRelic));
        public override bool IsExhausted(Simulation sim, Unit caster) =>
            UsedThisRound && !Active && (sim == null || !sim.Wtf);
        public override bool CanBypassCooldown(Unit caster) => Stage == RicardoComboStage.Holding;
        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            (Stage == RicardoComboStage.Holding && caster != null && caster.IsAlive) || base.CanUseInCurrentState(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == RicardoComboStage.Holding && HoldDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, HoldRemaining);
                return Math.Clamp(HoldRemaining / HoldDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.RicardoRelic) && (!UsedThisRound || sim.Wtf)));

        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool AllowsOrderBuffering(Unit caster) => !Active && caster?.Casting != this;
        internal override bool IsComboProtectedActive(Unit caster) => Protected;
        internal override bool IgnoresStunDuringActive(Unit caster) => Protected;
        internal override bool GrantsFreePathingActive(Unit caster) => Protected;
        internal override bool IsComboAnchoredActive(Unit caster) =>
            Active || (caster != null && caster.IsAlive && caster.Casting == this);
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Active || (caster != null && caster.Casting == this);
        // Only the throw itself can start a knockback. No other hit can replace its trajectory.
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Protected && target?.Id == VictimId
            && (Stage != RicardoComboStage.ThrowFollow || VictimStopped || target.Knockback != null);

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (!Active) return false;
            if (order.Kind == OrderKind.Aim && CanSteerActive(caster)) return false;
            if (Stage == RicardoComboStage.Holding)
            {
                if (order.Kind == OrderKind.Move) return false;
                if (order.Kind == OrderKind.Cast && caster != null && order.AbilityIndex == caster.abilities.IndexOf(this))
                    return false;
            }
            return true;
        }

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!CanSteerActive(caster) || !Simulation.IsFinite(point)) return false;
            AimPoint = point;
            if (Stage == RicardoComboStage.Holding
                && Simulation.TryDirection(caster.Position, point, out var dir, out double dist) && dist > 12.0)
            {
                MoveDir = dir;
                Simulation.Face(caster, dir, instant: true);
            }
            return true;
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (Stage != RicardoComboStage.Holding || order.Kind != OrderKind.Move || !Simulation.IsFinite(order.Point))
                return false;
            AimPoint = order.Point;
            if (Simulation.TryDirection(caster.Position, order.Point, out var dir, out _))
            {
                MoveDir = dir;
                Simulation.Face(caster, dir, instant: true);
            }
            return true;
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (Stage == RicardoComboStage.Holding && caster != null && caster.IsAlive)
            {
                var throwDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
                BeginThrow(sim, caster, throwDir);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit == null) return 0f;
            if (unit != owner)
                return Stage == RicardoComboStage.Holding && VictimId >= 0 && unit.Id == VictimId ? HoldVictimHeight : 0f;
            if (Stage == RicardoComboStage.SkyLeap)
            {
                float p = Math.Clamp(Elapsed / Math.Max(0.1f, LeapDuration), 0f, 1f);
                return LeapHeight * MathF.Sin(p * MathF.PI * 0.5f);
            }
            if (Stage == RicardoComboStage.Dive)
            {
                float p = Math.Clamp(Elapsed / Math.Max(0.05f, DiveDuration), 0f, 1f);
                return LeapHeight * (1f - p * p);
            }
            return 0f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            AimPoint = caster.CastTarget.Point;
            caster.MoveTarget = null;
            caster.Knockback = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;

            MoveDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            AimPoint = target.Point;
            Simulation.Face(caster, MoveDir, instant: true);
            Stage = RicardoComboStage.Dashing;
            VictimId = -1;
            Elapsed = 0f;
            HoldRemaining = 0f;
            Traveled = 0f;
            GrabEmpowered = false;
            GrabHadMark = false;
            ThrowHitEnemyDone = false;
            VictimStopped = false;
            ChargePulseEmitted = false;
            LandingPoint = caster.Position;
            caster.MoveTarget = null;
            caster.Knockback = null;

            // Grant max Vengeance stacks immediately on combo activation so Ricardo's OST + empowered state trigger.
            var passive = RicardoD.Of(caster);
            if (passive != null && sim.IsAuthority)
                passive.GrantStacks(sim, caster, passive.MaxStacks);

            EmitCue(sim, caster, CueDashStart, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive || ((Stage == RicardoComboStage.Dashing || Stage == RicardoComboStage.Recovery)
                && Simulation.HasUndispellableStun(caster)))
            {
                End(sim, caster);
                return;
            }

            Elapsed += dt;
            switch (Stage)
            {
                case RicardoComboStage.Dashing: StepDash(sim, caster, dt); break;
                case RicardoComboStage.Holding: StepHolding(sim, caster, dt); break;
                case RicardoComboStage.ThrowFollow: StepThrowFollow(sim, caster); break;
                case RicardoComboStage.Charging: StepCharging(sim, caster); break;
                case RicardoComboStage.SkyLeap: StepSkyLeap(sim, caster); break;
                case RicardoComboStage.Dive: StepDive(sim, caster); break;
                case RicardoComboStage.Recovery:
                    if (Elapsed >= RecoveryDuration) End(sim, caster);
                    break;
            }
        }

        void StepDash(Simulation sim, Unit caster, float dt)
        {
            MoveDir = RicardoR.SteerDirection(caster, MoveDir, AimPoint, 3.4f, dt);
            float step = Math.Min(DashSpeed * dt, Math.Max(0f, DashDistance - Traveled));
            var start = caster.Position;
            bool hitWall = RicardoR.StepDashSlide(sim, caster, MoveDir, step);
            Traveled += step;

            var caught = RicardoR.FindCatchTarget(sim, caster, start, caster.Position, CatchRadius);
            if (caught != null)
            {
                int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                if (RicardoR.ResolveGrabDashClash(sim, caster, caught, lvl, clampDelta, MoveDir, isComboGrab: true) == RicardoGrabClash.Abort)
                {
                    End(sim, caster);
                    return;
                }

                var passive = RicardoD.Of(caster);
                bool previewEmp = passive != null && passive.IsEmpoweredTarget(caster, caught);
                bool previewMark = passive != null && passive.HasMark(caster, caught);
                float rawEst = caster.Strength * (LandingPrimaryDamageMultiplier + (previewEmp ? MarkedBonusDamageMultiplier : 0f));
                float estDmg = passive != null ? passive.ScaleSkillDamage(caster, caught, rawEst, previewMark) : rawEst;

                var seen = sim.SeenPosition(caster, caught);
                var def = sim.ResolveDefense(caught, lvl, MoveDir, caster.Position,
                    canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, caught, estDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) { End(sim, caster); return; }

                bool grabEmp = previewEmp, grabMark = previewMark;
                if (passive != null && sim.IsAuthority)
                    grabEmp = passive.TryConsumeEmpowered(sim, caster, caught, out grabMark);

                VictimId = caught.Id;
                GrabEmpowered = grabEmp;
                GrabHadMark = grabMark;
                Stage = RicardoComboStage.Holding;
                Elapsed = 0f;
                HoldRemaining = HoldDuration;
                MoveDir = Simulation.SafeForwardOr(MoveDir, caster.Facing);
                AimPoint = caster.Position + MoveDir * 300f;
                Simulation.Face(caster, MoveDir, instant: true);

                caught.MoveTarget = null;
                caught.Knockback = null;
                if (sim.IsAuthority)
                    RicardoR.ApplyComboGrabHold(sim, caster, caught,
                        HoldDuration + LeapDelay + ChargeDuration + LeapDuration + DiveDuration, this);
                PositionHeldVictim(sim, caster, caught);
                EmitCue(sim, caster, CueGrab, caught.Position);
                return;
            }

            if (hitWall || Traveled >= DashDistance - 1f) End(sim, caster);
        }

        void StepHolding(Simulation sim, Unit caster, float dt)
        {
            var victim = sim.GetUnit(VictimId);
            if (!RicardoR.CanCarry(victim)) { End(sim, caster); return; }

            if (Simulation.TryDirection(caster.Position, AimPoint, out var desired, out double dist) && dist > 12.0)
                MoveDir = desired;
            Simulation.Face(caster, MoveDir, instant: true);
            PositionHeldVictim(sim, caster, victim);

            HoldRemaining = Math.Max(0f, HoldRemaining - dt);
            if (HoldRemaining <= 1e-4f) BeginThrow(sim, caster, MoveDir);
        }

        void BeginThrow(Simulation sim, Unit caster, Vector2 throwDir)
        {
            var victim = sim.GetUnit(VictimId);
            if (!RicardoR.CanCarry(victim)) { End(sim, caster); return; }

            MoveDir = Simulation.SafeForwardOr(throwDir, caster.Facing);
            Simulation.Face(caster, MoveDir, instant: true);

            Stage = RicardoComboStage.ThrowFollow;
            Elapsed = HoldRemaining = 0f;
            ThrowHitEnemyDone = VictimStopped = ChargePulseEmitted = false;

            var hold = RicardoGrabHoldModifier.Of(victim, caster);
            if (hold != null)
            {
                hold.AllowKnockback = true;
                hold.Remaining = LeapDelay + ChargeDuration + LeapDuration + DiveDuration;
            }

            var predicted = caster.Position + MoveDir * ThrowDistance;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(victim.Position, predicted, out var safeEnd))
                predicted = safeEnd;
            LandingPoint = RicardoR.ResolveWalkable(sim, predicted);

            sim.ApplyKnockback(victim, caster, MoveDir, ThrowDistance, ThrowDuration,
                height: ThrowHeight, isDirect: true, source: this);
            EmitCue(sim, caster, CueThrow, caster.Position);
        }

        void StepThrowFollow(Simulation sim, Unit caster)
        {
            TrackThrownVictim(sim, caster);
            Simulation.Face(caster, MoveDir, instant: true);
            if (Elapsed < LeapDelay) return;
            Stage = RicardoComboStage.Charging;
            Elapsed = 0f;
            ChargePulseEmitted = false;
            EmitCue(sim, caster, CueChargeStart, caster.Position);
        }

        void StepCharging(Simulation sim, Unit caster)
        {
            TrackThrownVictim(sim, caster);
            if (Simulation.TryDirection(caster.Position, LandingPoint, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
            else
                Simulation.Face(caster, MoveDir, instant: true);

            if (!ChargePulseEmitted && Elapsed >= ChargeDuration * 0.50f)
            {
                ChargePulseEmitted = true;
                EmitCue(sim, caster, CueChargePulse, caster.Position);
            }

            if (Elapsed < ChargeDuration) return;
            LeapStartPos = caster.Position;
            Stage = RicardoComboStage.SkyLeap;
            Elapsed = 0f;
            EmitCue(sim, caster, CueSkyLeap, caster.Position);
        }

        void StepSkyLeap(Simulation sim, Unit caster)
        {
            TrackThrownVictim(sim, caster);
            float p = Math.Clamp(Elapsed / Math.Max(0.1f, LeapDuration), 0f, 1f);
            caster.Position = RicardoR.ClampToArena(sim, caster.Position, Vector2.Lerp(LeapStartPos, LandingPoint, 0.55f * p));
            if (Simulation.TryDirection(caster.Position, LandingPoint, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
            if (Elapsed < LeapDuration) return;
            DiveStartPos = caster.Position;
            Stage = RicardoComboStage.Dive;
            Elapsed = 0f;
            EmitCue(sim, caster, CueDiveStart, LandingPoint);
        }

        void StepDive(Simulation sim, Unit caster)
        {
            float p = Math.Clamp(Elapsed / Math.Max(0.05f, DiveDuration), 0f, 1f);
            caster.Position = RicardoR.ClampToArena(sim, caster.Position, Vector2.Lerp(DiveStartPos, LandingPoint, p));
            if (Simulation.TryDirection(DiveStartPos, LandingPoint, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
            if (Elapsed < DiveDuration) return;

            var impactPos = RicardoR.ResolveWalkable(sim, LandingPoint);
            LandingPoint = impactPos;
            caster.Position = sim.FindClearSpace(caster, impactPos);
            EmitCue(sim, caster, CueImpact, impactPos);
            var victim = sim.GetUnit(VictimId);
            if (sim.IsAuthority)
            {
                // Unanchor only for the synchronous impact pass so IsStunBlocked allows LandingPrimaryStun,
                // while Stuns/BlocksActions/DisablesTeleport remain active until ReleaseGrabHold runs right after.
                var hold = RicardoGrabHoldModifier.Of(victim, caster);
                if (hold != null) hold.AllowKnockback = true;
                ApplyDiveImpact(sim, caster, impactPos);
            }
            ReleaseGrabHold(victim, caster);
            Stage = RicardoComboStage.Recovery;
            Elapsed = 0f;
        }

        void ApplyDiveImpact(Simulation sim, Unit caster, Vector2 impactPos)
        {
            var d = RicardoD.Of(caster);
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float radSq = LandingRadius * LandingRadius;
            float coreSq = PrimaryCoreRadius * PrimaryCoreRadius;
            var units = sim.Units;

            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                float distSq = Vector2.DistanceSquared(impactPos, seen);
                if (distSq > radSq) continue;

                bool isPrimary = enemy.Id == VictimId || distSq <= coreSq;
                bool uHasMark = d != null && d.HasMark(caster, enemy);
                bool hadMark = (enemy.Id == VictimId && GrabHadMark) || uHasMark;
                bool empowered = GrabEmpowered || (d != null && d.IsEmpoweredTarget(caster, enemy));

                float mult = isPrimary
                    ? LandingPrimaryDamageMultiplier + (empowered ? MarkedBonusDamageMultiplier : 0f)
                    : LandingSplashDamageMultiplier;
                float raw = caster.Strength * mult;
                float dmg = d != null ? d.ScaleSkillDamage(caster, enemy, raw, hadMark) : raw;

                var dir = Simulation.SafeDirection(impactPos, seen, MoveDir, out _);
                var def = sim.ResolveDefense(enemy, lvl, dir, impactPos, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, dmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float preHp = enemy.Health;
                float dealt = sim.ApplyMagicalDamage(caster, enemy, dmg, isDirect: isPrimary);
                bool lethalSaved = dealt <= 0f && enemy.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, enemy);
                if (enemy.IsAlive && (lethalSaved || !sim.WasHitCountered(caster, enemy, dealt)))
                {
                    float stun = isPrimary ? LandingPrimaryStun : LandingSplashStun;
                    if (stun > 0f) sim.ApplyModifier<StunModifier>(enemy, caster, stun, isDirect: isPrimary);
                    d?.ApplyBleed(sim, caster, enemy, isPrimary ? 4 : 3, hadMark);
                }
            }
        }

        void StopThrow(Unit caster, Unit victim)
        {
            VictimStopped = true;
            var hold = RicardoGrabHoldModifier.Of(victim, caster);
            if (hold != null) hold.AllowKnockback = false;
        }

        void TrackThrownVictim(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || VictimStopped) return;
            var victim = sim.GetUnit(VictimId);
            if (RicardoR.CanCarry(victim))
                LandingPoint = RicardoR.ResolveWalkable(sim, victim.Position);
            if (victim?.Knockback == null) StopThrow(caster, victim);
        }

        protected internal override void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit)
        {
            if (knocked == null || knocked.Id != VictimId) return;
            if (ThrowHitEnemyDone || hitUnit == null || hitUnit == knocked) return;

            if (!sim.CanHitEnemy(caster, hitUnit, isDirect: true)
                || (hitUnit.Kind == UnitKind.Master && hitUnit.MasterState == MasterState.Downed))
                return;

            ThrowHitEnemyDone = true;
            StopThrow(caster, knocked);
            knocked.Knockback = null;
            knocked.Position = sim.FindClearSpace(knocked, knocked.Position);
            LandingPoint = RicardoR.ResolveWalkable(sim, hitUnit.Position);

            EmitCue(sim, caster, EncodeThrowCollideCue(hitUnit.Id), hitUnit.Position);
            if (!sim.IsAuthority) return;

            var d = RicardoD.Of(caster);
            bool hitHadMark = d != null && d.HasMark(caster, hitUnit);
            float raw = caster.Strength * ThrowHitDamageMultiplier;
            float dmg = d != null ? d.ScaleSkillDamage(caster, hitUnit, raw, hitHadMark) : raw;
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var seen = sim.SeenPosition(caster, hitUnit);
            var def = sim.ResolveDefense(hitUnit, lvl, MoveDir, knocked.Position, canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, hitUnit, dmg, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
            {
                float preHp = hitUnit.Health;
                float dealt = sim.ApplyMagicalDamage(caster, hitUnit, dmg, isDirect: true);
                bool lethalSaved = dealt <= 0f && hitUnit.IsAlive && preHp <= 1.001f && !sim.IsCounterBlocked(caster, hitUnit);
                if (hitUnit.IsAlive && (lethalSaved || !sim.WasHitCountered(caster, hitUnit, dealt)))
                {
                    if (ThrowHitStun > 0f) sim.ApplyModifier<StunModifier>(hitUnit, caster, ThrowHitStun, isDirect: true);
                    d?.ApplyBleed(sim, caster, hitUnit, 2, hitHadMark);
                }
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (target == null || target.Id != VictimId) return;
            LandingPoint = RicardoR.ResolveWalkable(sim, target.Position);
            if (sim.IsAuthority && target.IsAlive)
                RicardoD.Of(caster)?.ApplyWallSlamBonus(sim, caster, target, WallSlamDamageMultiplier, WallSlamStun, GrabHadMark);
            StopThrow(caster, target);
        }

        protected internal override void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId)
        {
            if (knocked == null || knocked.Id != VictimId) return;
            StopThrow(caster, knocked);
            LandingPoint = RicardoR.ResolveWalkable(sim, knocked.Position);
        }

        void PositionHeldVictim(Simulation sim, Unit caster, Unit victim)
        {
            var holdTarget = caster.Position + MoveDir * HoldVictimDistance;
            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(caster.Position, holdTarget, out var safeHold))
                holdTarget = safeHold;
            victim.Position = holdTarget;
            victim.MoveTarget = null;
            victim.Knockback = null;
        }

        static void ReleaseGrabHold(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is RicardoGrabHoldModifier m && (m.Caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0) sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        void End(Simulation sim, Unit caster)
        {
            if (VictimId >= 0)
            {
                var victim = sim.GetUnit(VictimId);
                ReleaseGrabHold(victim, caster);
                if (RicardoR.CanCarry(victim))
                    victim.Position = RicardoR.ResolveWalkable(sim, victim.Position);
            }
            Stage = RicardoComboStage.None;
            VictimId = -1;
            Elapsed = 0f;
            HoldRemaining = 0f;
            Traveled = 0f;
            GrabEmpowered = false;
            GrabHadMark = false;
            ThrowHitEnemyDone = false;
            VictimStopped = false;
            ChargePulseEmitted = false;
            caster.Position = RicardoR.ResolveWalkable(sim, caster.Position);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => End(sim, caster);
        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }
        internal override void ResetRoundUsage() => UsedThisRound = false;
        internal override void OnOwnerKilled(Simulation sim, Unit owner) => End(sim, owner);
        internal override void OnRoundReset(Simulation sim, Unit caster) { ForceEndCombo(sim, caster); UsedThisRound = false; }

        internal override bool HasSnapshotState => Stage != RicardoComboStage.None || UsedThisRound;
        internal override void ResetSnapshotState()
        {
            Stage = RicardoComboStage.None;
            VictimId = -1;
            Elapsed = HoldRemaining = Traveled = 0f;
            MoveDir = Vector2.UnitX;
            AimPoint = LeapStartPos = DiveStartPos = LandingPoint = default;
            GrabEmpowered = GrabHadMark = ThrowHitEnemyDone = VictimStopped = ChargePulseEmitted = UsedThisRound = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(VictimId);
            w.Write(Elapsed);
            w.Write(HoldRemaining);
            w.Write(Traveled);
            RicardoR.WriteVec(w, MoveDir);
            RicardoR.WriteVec(w, AimPoint);
            RicardoR.WriteVec(w, LeapStartPos);
            RicardoR.WriteVec(w, DiveStartPos);
            RicardoR.WriteVec(w, LandingPoint);
            w.Write(GrabEmpowered);
            w.Write(GrabHadMark);
            w.Write(ThrowHitEnemyDone);
            w.Write(VictimStopped);
            w.Write(ChargePulseEmitted);
            w.Write(UsedThisRound);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Stage = (RicardoComboStage)r.ReadByte();
            VictimId = r.ReadInt32();
            Elapsed = r.ReadSingle();
            HoldRemaining = r.ReadSingle();
            Traveled = r.ReadSingle();
            MoveDir = RicardoR.ReadVec(r);
            AimPoint = RicardoR.ReadVec(r);
            LeapStartPos = RicardoR.ReadVec(r);
            DiveStartPos = RicardoR.ReadVec(r);
            LandingPoint = RicardoR.ReadVec(r);
            GrabEmpowered = r.ReadBoolean();
            GrabHadMark = r.ReadBoolean();
            ThrowHitEnemyDone = r.ReadBoolean();
            VictimStopped = r.ReadBoolean();
            ChargePulseEmitted = r.ReadBoolean();
            UsedThisRound = r.ReadBoolean();
            if ((byte)Stage > (byte)RicardoComboStage.Recovery || VictimId < -1
                || !(Elapsed >= 0f && Elapsed <= 10f)
                || !(HoldRemaining >= 0f && HoldRemaining <= 10f)
                || !(Traveled >= 0f && Traveled <= 5000f)
                || !Simulation.IsFinite(MoveDir) || !Simulation.IsFinite(AimPoint)
                || !Simulation.IsFinite(LeapStartPos) || !Simulation.IsFinite(DiveStartPos)
                || !Simulation.IsFinite(LandingPoint))
                throw new InvalidDataException("Bad Ricardo Combo state.");
        }
    }
}
