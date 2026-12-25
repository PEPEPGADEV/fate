using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum RyougiShikiRPhase : byte
    {
        None = 0,
        Thrusts = 1,
        AirVault = 2,
        MissRecovery = 3,
        FallingInterrupted = 4,
        LaunchFollowThrough = 5,
    }

    /// <summary>
    /// Ryougi Shiki R (<c>ryougi_shiki_r</c>): performs 3 rapid forward lunging thrusts, then on the 4th strike
    /// launches the enemy upward, vaults backwards off them in mid-air, and throws a knife into the airborne
    /// target (dropping a ground knife on hit).
    /// </summary>
    public sealed class RyougiShikiR : Ability
    {
        public const string Name = "ryougi_shiki_r";
        public const byte VariantAirKnife = 1;

        const float InterruptedFallDuration = 0.16f;

        public int CombatLevel { get; set; } = 2;
        public float CastRange { get; set; } = 200f;
        public float LeashRange { get; set; } = 320f;
        public int ThrustCount { get; set; } = 3;
        public float ThrustInterval { get; set; } = 0.28f;
        public float LaunchDelay { get; set; } = 0.32f;
        public float LaunchVaultDelay { get; set; } = 0.20f;
        public float ThrustStepDistance { get; set; } = 45f;
        public float ThrustOffset { get; set; } = 75f;
        public float ThrustRadius { get; set; } = 95f;
        public float ThrustAgiMult { get; set; } = 0.70f;
        public float ThrustStunDuration { get; set; } = 0.38f;
        public float ThrustPushDistance { get; set; } = 35f;
        public float LaunchStepDistance { get; set; } = 50f;
        public float LaunchOffset { get; set; } = 80f;
        public float LaunchRadius { get; set; } = 105f;
        public float LaunchAgiMult { get; set; } = 1.15f;
        public float LaunchPushDistance { get; set; } = 125f;
        public float LaunchAirDuration { get; set; } = 0.98f;
        public float LaunchHeight { get; set; } = 220f;
        public float LaunchStunDuration { get; set; } = 0.85f;
        public float VaultDistance { get; set; } = 320f;
        public float VaultDuration { get; set; } = 0.64f;
        public float VaultPeakHeight { get; set; } = 155f;
        public float VaultThrowTime { get; set; } = 0.30f;
        public float KnifeSpeed { get; set; } = 2200f;
        public float KnifeRange { get; set; } = 950f;
        public float KnifeHitRadius { get; set; } = 56f;
        public float KnifeAgiMult { get; set; } = 1.45f;
        public float KnifeDropOffset { get; set; } = 45f;
        public float MissRecoveryDuration { get; set; } = 0.24f;

        // Snapshot-serialized runtime state
        public RyougiShikiRPhase Phase { get; internal set; }
        public byte StrikesDone { get; internal set; }
        public float Timer { get; internal set; }
        public Vector2 AimDir { get; internal set; } = Vector2.UnitX;
        public int PrimaryTargetId { get; internal set; } = -1;
        public Vector2 VaultStartPos { get; internal set; }
        public Vector2 VaultEndPos { get; internal set; }
        public Vector2 VaultAimPoint { get; internal set; }
        public float CasterHeight { get; internal set; }
        public float FallStartHeight { get; internal set; }
        public bool KnifeThrown { get; internal set; }

        public static RyougiShikiR Of(Unit unit) => unit?.FindAbility<RyougiShikiR>();

        public static RyougiShikiR FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RyougiShikiR
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.16f)),
                Cooldown = Math.Max(1f, Kv1.Float(v, "custom_cooldown", 18.0f)),
                CastRange = Math.Max(80f, Kv1.Float(v, "cast_range", 200f)),
                LeashRange = Math.Max(120f, Kv1.Float(v, "leash_range", 320f)),
                ThrustCount = Math.Clamp((int)MathF.Round(Kv1.Float(v, "thrust_count", 3f)), 1, 6),
                ThrustInterval = Math.Max(0.04f, Kv1.Float(v, "thrust_interval", 0.28f)),
                LaunchDelay = Math.Max(0.04f, Kv1.Float(v, "launch_delay", 0.32f)),
                LaunchVaultDelay = Math.Max(0.02f, Kv1.Float(v, "launch_vault_delay", 0.20f)),
                ThrustStepDistance = Math.Max(0f, Kv1.Float(v, "thrust_step_distance", 45f)),
                ThrustOffset = Math.Max(20f, Kv1.Float(v, "thrust_offset", 75f)),
                ThrustRadius = Math.Max(40f, Kv1.Float(v, "thrust_radius", 95f)),
                ThrustAgiMult = Math.Max(0f, Kv1.Float(v, "thrust_agi_mult", 0.70f)),
                ThrustStunDuration = Math.Max(0f, Kv1.Float(v, "thrust_stun_duration", 0.38f)),
                ThrustPushDistance = Math.Max(0f, Kv1.Float(v, "thrust_push_distance", 35f)),
                LaunchStepDistance = Math.Max(0f, Kv1.Float(v, "launch_step_distance", 50f)),
                LaunchOffset = Math.Max(20f, Kv1.Float(v, "launch_offset", 80f)),
                LaunchRadius = Math.Max(40f, Kv1.Float(v, "launch_radius", 105f)),
                LaunchAgiMult = Math.Max(0f, Kv1.Float(v, "launch_agi_mult", 1.15f)),
                LaunchPushDistance = Math.Max(0f, Kv1.Float(v, "launch_push_distance", 125f)),
                LaunchAirDuration = Math.Max(0.15f, Kv1.Float(v, "launch_air_duration", 0.98f)),
                LaunchHeight = Math.Max(40f, Kv1.Float(v, "launch_height", 220f)),
                LaunchStunDuration = Math.Max(0f, Kv1.Float(v, "launch_stun_duration", 0.85f)),
                VaultDistance = Math.Max(0f, Kv1.Float(v, "vault_distance", 320f)),
                VaultDuration = Math.Max(0.10f, Kv1.Float(v, "vault_duration", 0.64f)),
                VaultPeakHeight = Math.Max(40f, Kv1.Float(v, "vault_peak_height", 155f)),
                VaultThrowTime = Math.Max(0.03f, Kv1.Float(v, "vault_throw_time", 0.30f)),
                KnifeSpeed = Math.Max(400f, Kv1.Float(v, "knife_speed", 2200f)),
                KnifeRange = Math.Max(200f, Kv1.Float(v, "knife_range", 950f)),
                KnifeHitRadius = Math.Max(20f, Kv1.Float(v, "knife_hit_radius", 56f)),
                KnifeAgiMult = Math.Max(0f, Kv1.Float(v, "knife_agi_mult", 1.45f)),
                KnifeDropOffset = Math.Max(0f, Kv1.Float(v, "knife_drop_offset", 45f)),
                MissRecoveryDuration = Math.Max(0.02f, Kv1.Float(v, "miss_recovery_duration", 0.24f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        public override bool AimOnHudClick => true;

        protected internal override bool CanCast(Simulation sim, Unit caster) => Phase == RyougiShikiRPhase.None;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.Casting == this) return true;
            return target.Unit != null
                && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleTo(target.Unit, caster);
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            return target.Unit != null
                && sim.CanHitEnemy(caster, target.Unit, isDirect: true)
                && sim.IsVisibleTo(target.Unit, caster)
                && Vector2.DistanceSquared(caster.Position, sim.SeenPosition(caster, target.Unit)) <= LeashRange * LeashRange;
        }

        internal override bool PreservesAirArcOnWallHit => true;
        internal override bool AffectsUnitHeight => true;

        internal override bool BlocksActions(Unit caster) =>
            Phase == RyougiShikiRPhase.Thrusts
            || Phase == RyougiShikiRPhase.LaunchFollowThrough
            || Phase == RyougiShikiRPhase.AirVault
            || Phase == RyougiShikiRPhase.MissRecovery;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            unit == owner && (Phase == RyougiShikiRPhase.AirVault || Phase == RyougiShikiRPhase.FallingInterrupted)
                ? Math.Max(0f, CasterHeight)
                : 0f;

        public float RawThrustDamage(Unit caster) => (caster?.Agility ?? 0f) * ThrustAgiMult;
        public float RawLaunchDamage(Unit caster) => (caster?.Agility ?? 0f) * LaunchAgiMult;
        public float RawKnifeDamage(Unit caster) => (caster?.Agility ?? 0f) * KnifeAgiMult;
        public float RawTotalDamage(Unit caster) => RawThrustDamage(caster) * ThrustCount + RawLaunchDamage(caster) + RawKnifeDamage(caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            var aim = target != null ? sim.SeenPosition(caster, target) : caster.CastTarget.Point;
            var dir = Simulation.SafeDirection(caster.Position, aim, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = target.Unit;
            if (victim == null)
            {
                CooldownRemaining = 0f;
                return;
            }
            var aimPos = sim.SeenPosition(caster, victim);
            var dir = Simulation.SafeDirection(caster.Position, aimPos, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            Phase = RyougiShikiRPhase.Thrusts;
            StrikesDone = 0;
            Timer = 0f;
            AimDir = dir;
            PrimaryTargetId = victim.Id;
            VaultStartPos = caster.Position;
            VaultEndPos = caster.Position;
            VaultAimPoint = aimPos;
            CasterHeight = 0f;
            FallStartHeight = 0f;
            KnifeThrown = false;

            PerformThrust(sim, caster, 0);
            StrikesDone = 1;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == RyougiShikiRPhase.None || !(dt > 0f)) return;

            if (Phase == RyougiShikiRPhase.Thrusts)
            {
                Timer += dt;
                float nextThreshold = StrikesDone < ThrustCount ? ThrustInterval : LaunchDelay;
                if (Timer >= nextThreshold)
                {
                    Timer -= nextThreshold;
                    if (StrikesDone < ThrustCount)
                    {
                        byte idx = StrikesDone;
                        StrikesDone++;
                        PerformThrust(sim, caster, idx);
                    }
                    else
                    {
                        PerformLaunchStrike(sim, caster);
                    }
                }
                return;
            }

            if (Phase == RyougiShikiRPhase.LaunchFollowThrough)
            {
                Timer += dt;
                var lookTarget = ResolveTrackedTargetPosition(sim, VaultAimPoint);
                var lookDir = Simulation.SafeDirection(caster.Position, lookTarget, AimDir, out _);
                Simulation.Face(caster, lookDir, instant: true);

                if (Timer >= LaunchVaultDelay)
                {
                    var toLaunchApex = Simulation.SafeDirection(caster.Position, lookTarget, AimDir, out _);
                    var awayDir = Vector2.Dot(toLaunchApex, AimDir) > 0.1f ? -toLaunchApex : -AimDir;
                    VaultStartPos = caster.Position;
                    if (caster.IsRooted || VaultDistance <= 0.5f)
                    {
                        VaultEndPos = caster.Position;
                    }
                    else
                    {
                        var rawEnd = caster.Position + awayDir * VaultDistance;
                        if (sim.Nav != null && sim.Nav.IsLoaded)
                        {
                            if (!sim.Nav.TraceDashSegment(caster.Position, rawEnd, out var safe))
                                rawEnd = safe;
                            rawEnd = sim.SettleOnNav(rawEnd);
                        }
                        VaultEndPos = rawEnd;
                    }
                    Phase = RyougiShikiRPhase.AirVault;
                    Timer = 0f;
                    CasterHeight = 12f;
                    KnifeThrown = false;
                    EmitCue(sim, caster, RyougiShikiCues.RVault, caster.Position);
                }
                return;
            }

            if (Phase == RyougiShikiRPhase.AirVault)
            {
                Timer += dt;
                float u = Math.Clamp(Timer / Math.Max(0.01f, VaultDuration), 0f, 1f);
                // Smooth ease-out horizontal vault away from the launched target.
                float horizU = 1f - (1f - u) * (1f - u);
                if (!caster.IsRooted)
                {
                    var desired = VaultStartPos + (VaultEndPos - VaultStartPos) * horizU;
                    caster.Position = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(desired) : desired;
                }
                // Parabolic mid-air arc with gentle takeoff impulse and clean touchdown at u=1.
                float arc = 4f * u * (1f - u);
                float liftStart = (1f - u) * (1f - u) * 12f;
                CasterHeight = Math.Max(0f, VaultPeakHeight * arc + liftStart);

                // Keep facing the launched enemy during the back-vault.
                var lookTarget = ResolveTrackedTargetPosition(sim, VaultAimPoint);
                var lookDir = Simulation.SafeDirection(caster.Position, lookTarget, AimDir, out _);
                Simulation.Face(caster, lookDir, instant: true);

                if (!KnifeThrown && Timer >= VaultThrowTime)
                {
                    KnifeThrown = true;
                    LaunchAirKnife(sim, caster, lookTarget, lookDir);
                }

                if (Timer >= VaultDuration)
                {
                    ResetState();
                }
                return;
            }

            if (Phase == RyougiShikiRPhase.MissRecovery)
            {
                Timer += dt;
                if (Timer >= MissRecoveryDuration)
                    ResetState();
                return;
            }

            if (Phase == RyougiShikiRPhase.FallingInterrupted)
            {
                Timer += dt;
                float u = Math.Clamp(Timer / InterruptedFallDuration, 0f, 1f);
                CasterHeight = Math.Max(0f, FallStartHeight * (1f - u * u));
                if (u >= 1f)
                    ResetState();
            }
        }

        void LungeForward(Simulation sim, Unit caster, float stepDist)
        {
            if (caster.IsRooted || stepDist <= 0.5f) return;
            float clampedStep = stepDist;
            if (PrimaryTargetId >= 0 && sim.GetUnit(PrimaryTargetId) is Unit primary && primary.IsAlive)
            {
                float along = Vector2.Dot(primary.Position - caster.Position, AimDir);
                if (along > 0f)
                {
                    float minGap = caster.HullRadius + primary.HullRadius + 16f;
                    clampedStep = Math.Min(clampedStep, Math.Max(0f, along - minGap));
                }
            }
            if (clampedStep <= 0.5f) return;
            var desired = caster.Position + AimDir * clampedStep;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (!sim.Nav.TraceDashSegment(caster.Position, desired, out var safe))
                    desired = safe;
                desired = sim.SettleOnNav(desired);
            }
            caster.Position = desired;
        }

        void RefreshAimTowardPrimary(Simulation sim, Unit caster)
        {
            if (PrimaryTargetId < 0) return;
            var primary = sim.GetUnit(PrimaryTargetId);
            if (primary == null || !primary.IsAlive || !sim.CanHitEnemy(caster, primary, isDirect: false))
                return;
            if (Vector2.DistanceSquared(caster.Position, primary.Position) <= 240f * 240f)
            {
                AimDir = Simulation.SafeDirection(caster.Position, primary.Position, AimDir, out _);
                Simulation.Face(caster, AimDir, instant: true);
            }
        }

        void PerformThrust(Simulation sim, Unit caster, byte thrustIdx)
        {
            if (thrustIdx > 0) RefreshAimTowardPrimary(sim, caster);
            LungeForward(sim, caster, ThrustStepDistance);
            Simulation.Face(caster, AimDir, instant: true);

            int cue = thrustIdx == 0 ? RyougiShikiCues.RThrust1
                : thrustIdx == 1 ? RyougiShikiCues.RThrust2
                : RyougiShikiCues.RThrust3;
            var hitCenter = caster.Position + AimDir * ThrustOffset;
            EmitCue(sim, caster, cue, hitCenter);

            int atkLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawThrustDamage(caster);
            var units = sim.Units;
            float closestSq = float.PositiveInfinity;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                float reach = ThrustRadius + u.HullRadius;
                float dSq = Vector2.DistanceSquared(hitCenter, u.Position);
                if (dSq > reach * reach) continue;
                if (Simulation.IsProtectedByActiveDash(caster, u, atkLvl, clampDelta)) continue;

                var def = sim.ResolveDefense(u, atkLvl, AimDir, caster.Position, canParry: false, out _,
                    blockedDamage: sim.EstimateHitDamage(caster, u, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: false);
                if (dealt > 0f && !sim.WasHitIntercepted(caster, u))
                {
                    if (ThrustStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(u, caster, ThrustStunDuration, isDirect: false);
                    if (ThrustPushDistance > 0f)
                        sim.ApplyKnockback(u, caster, AimDir, ThrustPushDistance, 0.14f, height: 0f, isDirect: false, source: this);
                }

                if ((dealt > 0f || !sim.IsAuthority) && dSq < closestSq)
                {
                    closestSq = dSq;
                    PrimaryTargetId = u.Id;
                }
            }
        }

        void PerformLaunchStrike(Simulation sim, Unit caster)
        {
            RefreshAimTowardPrimary(sim, caster);
            LungeForward(sim, caster, LaunchStepDistance);
            Simulation.Face(caster, AimDir, instant: true);

            var hitCenter = caster.Position + AimDir * LaunchOffset;
            EmitCue(sim, caster, RyougiShikiCues.RLaunch, hitCenter);

            int atkLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawLaunchDamage(caster);
            var units = sim.Units;
            float closestSq = float.PositiveInfinity;
            Unit primaryHit = null;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == caster || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                float reach = LaunchRadius + u.HullRadius;
                float dSq = Vector2.DistanceSquared(hitCenter, u.Position);
                if (dSq > reach * reach) continue;
                if (Simulation.IsProtectedByActiveDash(caster, u, atkLvl, clampDelta)) continue;

                var def = sim.ResolveDefense(u, atkLvl, AimDir, caster.Position, canParry: false, out _,
                    blockedDamage: sim.EstimateHitDamage(caster, u, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: false);
                bool landed = (dealt > 0f && !sim.WasHitIntercepted(caster, u))
                    || (!sim.IsAuthority && !sim.WasHitCountered(caster, u, dealt));
                if (landed)
                {
                    if (LaunchStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(u, caster, LaunchStunDuration, isDirect: false);
                    sim.ApplyKnockback(u, caster, AimDir, LaunchPushDistance, LaunchAirDuration,
                        height: LaunchHeight, isDirect: false, source: this);

                    if (dSq < closestSq)
                    {
                        closestSq = dSq;
                        primaryHit = u;
                    }
                }
            }

            if (primaryHit != null)
            {
                PrimaryTargetId = primaryHit.Id;
                VaultAimPoint = primaryHit.Position + AimDir * LaunchPushDistance;
                VaultStartPos = caster.Position;
                VaultEndPos = caster.Position;
                Phase = RyougiShikiRPhase.LaunchFollowThrough;
                Timer = 0f;
                CasterHeight = 0f;
                KnifeThrown = false;
            }
            else
            {
                Phase = RyougiShikiRPhase.MissRecovery;
                Timer = 0f;
            }
        }

        Vector2 ResolveTrackedTargetPosition(Simulation sim, Vector2 fallback)
        {
            if (PrimaryTargetId >= 0 && sim.GetUnit(PrimaryTargetId) is Unit u && u.IsAlive)
                return u.Position;
            return fallback;
        }

        void LaunchAirKnife(Simulation sim, Unit caster, Vector2 targetPos, Vector2 dir)
        {
            float dur = KnifeSpeed > 1f ? KnifeRange / KnifeSpeed + 0.10f : 0.5f;
            var pp = ProjectileParams.Linear(radius: KnifeHitRadius, level: EffectiveCombatLevel(caster), destroyOnHit: true);
            pp.StopOnTerrain = true;
            pp.StopOnProps = false;

            var proj = sim.LaunchProjectile(caster, this, dir, KnifeSpeed, KnifeRange, dur, pp);
            if (proj != null)
                proj.Variant = VariantAirKnife;
            EmitCue(sim, caster, RyougiShikiCues.RKnifeThrow, caster.Position);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            return sim.EstimateHitDamage(attacker, target, RawKnifeDamage(attacker) * projectile.DamageScale, magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float raw = RawKnifeDamage(attacker) * projectile.DamageScale;
            float dealt = sim.ApplyMagicalDamage(attacker, target, raw, isDirect: false);
            bool landed = (dealt > 0f && !sim.WasHitIntercepted(attacker, target))
                || (!sim.IsAuthority && !sim.WasHitCountered(attacker, target, dealt));
            if (landed && !projectile.Parried && source != null && source.IsAlive)
            {
                var dropPos = target.Position + projectile.Direction * KnifeDropOffset;
                float angle = MathF.Atan2(projectile.Direction.Y, projectile.Direction.X);
                RyougiShikiD.Of(source)?.SpawnKnife(sim, source, dropPos, angle, armDelay: 0.06f);
                EmitCue(sim, source, RyougiShikiCues.RKnifeHit, target.Position);
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase == RyougiShikiRPhase.None) return;
            if (Phase == RyougiShikiRPhase.AirVault && CasterHeight > 1f)
            {
                Phase = RyougiShikiRPhase.FallingInterrupted;
                FallStartHeight = CasterHeight;
                Timer = 0f;
                KnifeThrown = true;
            }
            else if (Phase != RyougiShikiRPhase.FallingInterrupted)
            {
                ResetState();
            }
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced != owner || source == this || Phase == RyougiShikiRPhase.None) return;
            if (Phase == RyougiShikiRPhase.AirVault && CasterHeight > 1f)
            {
                Phase = RyougiShikiRPhase.FallingInterrupted;
                FallStartHeight = CasterHeight;
                Timer = 0f;
                KnifeThrown = true;
            }
            else if (Phase != RyougiShikiRPhase.FallingInterrupted)
            {
                ResetState();
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetState();
        internal override void CancelActive(Simulation sim, Unit caster) => ResetState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetState();

        void ResetState()
        {
            Phase = RyougiShikiRPhase.None;
            StrikesDone = 0;
            Timer = 0f;
            AimDir = Vector2.UnitX;
            PrimaryTargetId = -1;
            VaultStartPos = default;
            VaultEndPos = default;
            VaultAimPoint = default;
            CasterHeight = 0f;
            FallStartHeight = 0f;
            KnifeThrown = false;
        }

        internal override bool HasSnapshotState => Phase != RyougiShikiRPhase.None || CasterHeight > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(StrikesDone);
            w.Write(Timer);
            w.Write(AimDir.X);
            w.Write(AimDir.Y);
            w.Write(PrimaryTargetId);
            w.Write(VaultStartPos.X);
            w.Write(VaultStartPos.Y);
            w.Write(VaultEndPos.X);
            w.Write(VaultEndPos.Y);
            w.Write(VaultAimPoint.X);
            w.Write(VaultAimPoint.Y);
            w.Write(CasterHeight);
            w.Write(FallStartHeight);
            w.Write(KnifeThrown);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseByte = r.ReadByte();
            byte strikes = r.ReadByte();
            float timer = r.ReadSingle();
            float ax = r.ReadSingle();
            float ay = r.ReadSingle();
            int targetId = r.ReadInt32();
            float vsx = r.ReadSingle();
            float vsy = r.ReadSingle();
            float vex = r.ReadSingle();
            float vey = r.ReadSingle();
            float vax = r.ReadSingle();
            float vay = r.ReadSingle();
            float ch = r.ReadSingle();
            float fh = r.ReadSingle();
            bool thrown = r.ReadBoolean();

            if (phaseByte > (byte)RyougiShikiRPhase.LaunchFollowThrough
                || strikes > 10
                || !float.IsFinite(timer) || timer < 0f
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || targetId < -1
                || !float.IsFinite(vsx) || !float.IsFinite(vsy)
                || !float.IsFinite(vex) || !float.IsFinite(vey)
                || !float.IsFinite(vax) || !float.IsFinite(vay)
                || !float.IsFinite(ch) || ch < 0f
                || !float.IsFinite(fh) || fh < 0f)
                throw new InvalidDataException("Corrupt RyougiShikiR snapshot state.");

            Phase = (RyougiShikiRPhase)phaseByte;
            StrikesDone = strikes;
            Timer = timer;
            AimDir = new Vector2(ax, ay);
            PrimaryTargetId = targetId;
            VaultStartPos = new Vector2(vsx, vsy);
            VaultEndPos = new Vector2(vex, vey);
            VaultAimPoint = new Vector2(vax, vay);
            CasterHeight = ch;
            FallStartHeight = fh;
            KnifeThrown = thrown;
        }

        internal override void ResetSnapshotState() => ResetState();
    }
}
