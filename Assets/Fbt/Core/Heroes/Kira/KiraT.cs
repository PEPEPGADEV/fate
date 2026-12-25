using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum KiraSuperPhase : byte
    {
        None = 0,
        Armed = 1,
        Clicking = 2,
    }

    /// <summary>
    /// Yoshikage Kira T — First Bomb: Execution:
    /// LVL 2 Stand lunge strike (380 u) that brands a single valid enemy hero with 3 manual First Bomb charges.
    /// ZERO automatic explosions: nothing ever detonates unless the player presses D (or T) by hand.
    /// Every manual detonation snaps Killer Queen's thumb (0.10 s click windup) and erupts into a slow, heavy,
    /// escalating 3D explosion that PHYSICALLY LAUNCHES the enemy in the aimed direction (280 / 350 / 460 u)
    /// and chains cleanly into pre-laid mines on impact.
    /// Strict invariants:
    /// 1) ZERO automatic detonation — if the 3.0 s execution window expires, remaining charges end silently.
    /// 2) Every blast physically knocks back the victim with real parabolic flight &amp; pinball mine collision.
    /// 3) Applies <see cref="KiraHeatMarkModifier"/> (never <see cref="BurnModifier"/>).
    /// 4) Regular non-combo skill (<see cref="IsCombo"/> == false): respects all combo, stun-immunity, charm, shield, and higher-LVL guards.
    /// </summary>
    public sealed class KiraT : Ability, IDashStopFilter, ISlotHighlightAbility
    {
        public const string Name = "kira_t";

        public int CombatLevel { get; set; } = 2;
        public float DashDistance { get; private set; } = 380f;
        public float DashSpeed { get; private set; } = 1750f;
        public float GrabRadius { get; private set; } = 96f;
        public int JuggleBlasts { get; private set; } = 3;
        public float WindowDuration { get; private set; } = 3.0f;
        public float WindowRefreshDuration { get; private set; } = 2.5f;
        public float InitialArmDelay { get; private set; } = 0.20f;
        public float MinBlastInterval { get; private set; } = 0.0f;
        public float ThumbClickWindup { get; private set; } = 0.10f;
        public float MaxDetonateRange { get; private set; } = 1350f;
        public float GrabStunDuration { get; private set; } = 0.48f;
        public float GrabKnockbackDistance { get; private set; } = 90f;
        public float Blast1DamageMultiplier { get; private set; } = 0.90f;
        public float Blast2DamageMultiplier { get; private set; } = 1.15f;
        public float Blast3DamageMultiplier { get; private set; } = 1.50f;
        public float Blast1StunDuration { get; private set; } = 0.28f;
        public float Blast2StunDuration { get; private set; } = 0.30f;
        public float Blast1LaunchDistance { get; private set; } = 280f;
        public float Blast2LaunchDistance { get; private set; } = 350f;
        public float FinisherLaunchDistance { get; private set; } = 460f;
        public float FinisherLaunchDuration { get; private set; } = 0.52f;
        public float FinisherLaunchHeight { get; private set; } = 235f;
        public float FinisherStunDuration { get; private set; } = 0.65f;

        // Backwards-compatible aliases for tooltips/tests.
        public float JuggleDamageMultiplier => Blast1DamageMultiplier;
        public float FinisherDamageMultiplier => Blast3DamageMultiplier;

        public KiraSuperPhase Phase { get; internal set; }
        public int VictimUnitId { get; internal set; } = -1;
        public int BlastsDone { get; internal set; }
        /// <summary>Remaining seconds until next manual click can fire (in <see cref="KiraSuperPhase.Armed"/>) or until thumb-click erupts (in <see cref="KiraSuperPhase.Clicking"/>).</summary>
        public float PhaseTimer { get; internal set; }
        /// <summary>Remaining seconds before unused Execution charges expire silently without exploding.</summary>
        public float WindowRemaining { get; internal set; }
        /// <summary>True when the player pressed D/T slightly before <see cref="PhaseTimer"/> expired, firing on the exact armed tick.</summary>
        public bool ManualTriggerBuffered { get; internal set; }
        public float SequenceElapsed { get; internal set; }
        public float StageElapsed { get; internal set; }
        public Vector2 AimedLaunchDirection { get; internal set; } = Vector2.UnitX;
        public bool BonusFourthBlastUnlocked { get; internal set; }
        int wallBlastVictimId = -1;
        int wallBlastArmedForBlastNum;

        public bool IsExecutionActive => Phase != KiraSuperPhase.None && VictimUnitId >= 0;
        public bool IsJuggling => IsExecutionActive;
        public int HeldVictimId => IsExecutionActive ? VictimUnitId : -1;
        public int BlastsCompleted => BlastsDone;
        public int EffectiveMaxBlasts => JuggleBlasts + (BonusFourthBlastUnlocked ? 1 : 0);
        public int BlastsRemaining => IsExecutionActive ? Math.Max(0, EffectiveMaxBlasts - BlastsDone) : 0;
        public bool IsNextBlastArmed => Phase == KiraSuperPhase.Armed && PhaseTimer <= Simulation.Epsilon;

        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (caster != null && caster.HasTalent(KiraTalents.RelentlessRush) ? KiraTalents.RelentlessRushBonusRangeRT : 0f);

        public static KiraT Of(Unit owner) => owner?.FindAbility<KiraT>();

        public static KiraT FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new KiraT
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0f, F("custom_cast_time", 0.16f)),
                Cooldown = Math.Max(0.5f, F("custom_cooldown", 28.0f)),
                DashDistance = Math.Clamp(F("dash_distance", 380f), 80f, 1200f),
                DashSpeed = Math.Clamp(F("dash_speed", 1750f), 400f, 4000f),
                GrabRadius = Math.Clamp(F("grab_radius", 96f), 40f, 240f),
                JuggleBlasts = Math.Clamp((int)MathF.Round(F("juggle_blasts", 3f)), 1, 6),
                WindowDuration = Math.Clamp(F("window_duration", 3.0f), 1.0f, 15.0f),
                WindowRefreshDuration = Math.Clamp(F("window_refresh_duration", 2.5f), 0.5f, 10.0f),
                InitialArmDelay = Math.Clamp(F("initial_arm_delay", 0.20f), 0.05f, 1.0f),
                MinBlastInterval = Math.Clamp(F("min_blast_interval", 0.0f), 0.0f, 2.0f),
                ThumbClickWindup = Math.Clamp(F("thumb_click_windup", 0.10f), 0.02f, 0.40f),
                MaxDetonateRange = Math.Clamp(F("max_detonate_range", 1350f), 400f, 5000f),
                GrabStunDuration = Math.Clamp(F("grab_stun_duration", 0.48f), 0.15f, 2.5f),
                GrabKnockbackDistance = Math.Clamp(F("grab_knockback_distance", 90f), 0f, 300f),
                Blast1DamageMultiplier = Math.Max(0f, F("blast1_damage_multiplier", 0.90f)),
                Blast2DamageMultiplier = Math.Max(0f, F("blast2_damage_multiplier", 1.15f)),
                Blast3DamageMultiplier = Math.Max(0f, F("blast3_damage_multiplier", 1.50f)),
                Blast1StunDuration = Math.Clamp(F("blast1_stun_duration", 0.28f), 0f, 2.5f),
                Blast2StunDuration = Math.Clamp(F("blast2_stun_duration", 0.30f), 0f, 2.5f),
                Blast1LaunchDistance = Math.Clamp(F("blast1_launch_distance", 280f), 80f, 800f),
                Blast2LaunchDistance = Math.Clamp(F("blast2_launch_distance", 350f), 80f, 900f),
                FinisherLaunchDistance = Math.Clamp(F("finisher_launch_distance", 460f), 120f, 1200f),
                FinisherLaunchDuration = Math.Clamp(F("finisher_launch_duration", 0.52f), 0.15f, 1.2f),
                FinisherLaunchHeight = Math.Clamp(F("finisher_launch_height", 235f), 40f, 450f),
                FinisherStunDuration = Math.Clamp(F("finisher_stun_duration", 0.65f), 0.10f, 2.5f),
            };
        }

        public static int UnpackCueId(int secondaryId) => secondaryId & 0xFF;

        public static int PackThumbClickCue(int blastNumber) =>
            KiraCue.SuperThumbClick | ((Math.Clamp(blastNumber, 1, 6) & 0xF) << 8);

        public static int PackJuggleBlastCue(int blastNumber, Vector2 direction = default)
        {
            int q = QuantizeAngle8(direction);
            return KiraCue.SuperJuggleBlast | ((Math.Clamp(blastNumber, 1, 6) & 0xF) << 8) | ((q & 0xFF) << 12);
        }

        public static int UnpackJuggleBlastIndex(int secondaryId) => (secondaryId >> 8) & 0xF;

        public static int PackVectorFinisherCue(Vector2 direction)
        {
            int q = QuantizeAngle8(direction);
            return KiraCue.SuperVectorFinisher | (3 << 8) | ((q & 0xFF) << 12);
        }

        public static float UnpackVectorFinisherAngle(int secondaryId) =>
            ((secondaryId >> 12) & 0xFF) * (MathF.PI * 2f / 256f);

        static int QuantizeAngle8(Vector2 direction)
        {
            var dir = Simulation.SafeForwardOr(direction, Vector2.UnitX);
            float angle = MathF.Atan2(dir.Y, dir.X);
            if (angle < 0f) angle += MathF.PI * 2f;
            return (int)MathF.Round(angle / (MathF.PI * 2f) * 256f) & 0xFF;
        }

        public float ResolveBlastDamageMultiplier(int blastNumber) => blastNumber switch
        {
            1 => Blast1DamageMultiplier,
            2 => Blast2DamageMultiplier,
            3 => Blast3DamageMultiplier,
            _ => KiraTalents.DetonatorShowTBlast4DamageMult,
        };

        public float ResolveBlastLaunchDistance(int blastNumber) => blastNumber switch
        {
            1 => Blast1LaunchDistance,
            2 => Blast2LaunchDistance,
            3 => FinisherLaunchDistance,
            _ => KiraTalents.DetonatorShowTBlast4LaunchDist,
        };

        public float ResolveBlastLaunchDuration(int blastNumber) => blastNumber switch
        {
            1 => 0.42f,
            2 => 0.46f,
            _ => FinisherLaunchDuration,
        };

        public float ResolveBlastLaunchHeight(int blastNumber) => blastNumber switch
        {
            1 => 145f,
            2 => 190f,
            3 => FinisherLaunchHeight,
            _ => FinisherLaunchHeight + 25f,
        };

        public float ResolveBlastStunDuration(int blastNumber) => blastNumber switch
        {
            1 => Blast1StunDuration,
            2 => Blast2StunDuration,
            3 => FinisherStunDuration,
            _ => KiraTalents.DetonatorShowTBlast4Stun,
        };

        public override bool IsCombo => false;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);

        // Unmistakable HUD recast & active window indicators on T (mirrored onto D as well!)
        public bool IsSlotHighlighted(Simulation sim, Unit caster) => IsExecutionActive;
        public override bool CanBypassCooldown(Unit caster) => IsExecutionActive;
        public override bool IsToggleOn(Unit caster) => IsExecutionActive;
        public override bool AimOnHudClickFor(Unit caster) => !IsExecutionActive && base.AimOnHudClickFor(caster);
        public override (int current, int max) SlotCounter(Unit caster) =>
            IsExecutionActive ? (BlastsRemaining, EffectiveMaxBlasts) : (0, 0);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsExecutionActive && WindowDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, WindowRemaining);
                return Math.Clamp(remainingSeconds / WindowDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            if (IsExecutionActive)
            {
                if (Phase == KiraSuperPhase.Armed && PhaseTimer > 1e-4f)
                {
                    remaining = PhaseTimer;
                    total = Math.Max(0.1f, BlastsDone == 0 ? InitialArmDelay : MinBlastInterval);
                }
                else
                {
                    remaining = 0f;
                    total = 0f;
                }
                return;
            }
            base.GetDisplayedCooldown(sim, caster, out remaining, out total);
        }

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            if (IsExecutionActive && targetId == VictimUnitId && WindowRemaining > 0f)
            {
                remainingSeconds = WindowRemaining;
                return true;
            }
            remainingSeconds = 0f;
            return false;
        }

        public override bool IsReadyFor(Unit caster) =>
            IsExecutionActive || (base.IsReadyFor(caster) && KiraCombo.Of(caster)?.LocksStand != true);

        public override bool IsReadyFor(Simulation sim, Unit caster) => IsReadyFor(caster);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (IsExecutionActive)
                return caster != null && caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this));
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !IsExecutionActive && KiraCombo.Of(caster)?.LocksStand != true;

        // Kira stays FREE to walk, reposition, throw coins/bubbles, and manually press D/T whenever they want!
        internal override bool BlocksActions(Unit caster) => false;
        public override bool CanSteerActive(Unit caster) => IsExecutionActive;

        public void SteerActive(Unit caster, Vector2 point)
        {
            if (!IsExecutionActive || caster == null) return;
            UpdateAimTowardPoint(caster.ownerSim, caster, point);
        }

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (!IsExecutionActive || caster == null) return false;
            UpdateAimTowardPoint(sim, caster, point);
            return true;
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (!IsExecutionActive || caster == null) return false;

            // Intercept D or T cast orders to detonate manually WITHOUT interrupting Kira's movement!
            if (order.Kind == OrderKind.Cast
                && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count)
            {
                var ab = caster.abilities[order.AbilityIndex];
                if (ab == this || ab is KiraD)
                {
                    if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
                        return false;
                    return TriggerManualBlast(sim, caster, order.Point);
                }
            }

            return false;
        }

        internal bool TriggerManualBlast(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (!IsExecutionActive || sim == null || caster == null || !caster.IsAlive) return false;
            if (Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced) return false;

            if (Simulation.IsFinite(aimPoint))
                UpdateAimTowardPoint(sim, caster, aimPoint);

            if (Phase == KiraSuperPhase.Clicking)
            {
                if (PhaseTimer <= ThumbClickWindup * 0.5f)
                    ManualTriggerBuffered = true;
                return true;
            }
            if (Phase != KiraSuperPhase.Armed)
                return true;

            if (PhaseTimer <= Simulation.Epsilon)
                BeginThumbClick(sim, caster);
            else
                ManualTriggerBuffered = true;
            return true;
        }

        void BeginThumbClick(Simulation sim, Unit caster)
        {
            int nextBlast = BlastsDone + 1;
            Phase = KiraSuperPhase.Clicking;
            PhaseTimer = ThumbClickWindup;
            ManualTriggerBuffered = false;

            var victim = VictimUnitId >= 0 ? sim.GetUnit(VictimUnitId) : null;
            var facePoint = victim != null && victim.IsAlive ? victim.Position : caster.Position + AimedLaunchDirection * 200f;

            EmitCue(sim, caster, PackThumbClickCue(nextBlast), caster.Position);
            if (KiraStandController.Of(caster) is KiraStandController standCtrl
                && !standCtrl.IsStandLockedByBtd(caster))
            {
                var faceDir = Simulation.SafeDirection(caster.Position, facePoint, Simulation.SafeForward(caster), out _);
                standCtrl.CommandStand(sim, caster, caster.Position + faceDir * 68f, faceDir, KiraStandAction.ThumbClick, 0.42f, respectLeash: true);
            }
        }

        void UpdateAimTowardPoint(Simulation sim, Unit caster, Vector2 point)
        {
            if (caster == null || !Simulation.IsFinite(point)) return;
            var victim = sim != null && VictimUnitId >= 0 ? sim.GetUnit(VictimUnitId) : null;
            if (victim != null && victim.IsAlive)
            {
                var awayFromKira = Simulation.SafeDirection(caster.Position, victim.Position, Simulation.SafeForward(caster), out _);
                var delta = point - victim.Position;
                if (delta.LengthSquared() > 60f * 60f)
                {
                    AimedLaunchDirection = Vector2.Normalize(delta);
                    return;
                }
                AimedLaunchDirection = awayFromKira;
                return;
            }
            var fallback = point - caster.Position;
            if (fallback.LengthSquared() > 16f)
                AimedLaunchDirection = Vector2.Normalize(fallback);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            if (IsExecutionActive)
            {
                TriggerManualBlast(sim, caster, target.Point);
                return;
            }
            if (KiraCombo.Of(caster)?.LocksStand == true) return;

            var dir = Simulation.SafeDirection(caster.Position, target.Point, Simulation.SafeForward(caster), out _);
            Simulation.Face(caster, dir, instant: true);
            AimedLaunchDirection = dir;

            EmitCue(sim, caster, KiraCue.SuperDashStart, caster.Position);

            var standCtrl = KiraStandController.Of(caster);
            float effDashDist = EffectiveDashDistance(caster);
            float dashDuration = effDashDist / Math.Max(1f, DashSpeed);
            standCtrl?.CommandStand(sim, caster, caster.Position + dir * 75f, dir, KiraStandAction.SuperUppercut, dashDuration + 0.20f, respectLeash: true);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dp = new DashParams
            {
                Duration = dashDuration + 0.08f,
                HitRadius = GrabRadius,
                ForwardRadius = -1f,
                FrontOnly = false,
                CollisionRadius = Math.Min(GrabRadius, 85f),
                Level = lvl,
                LevelClampDelta = (sbyte)clampDelta,
                StopOnHit = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, caster.Position + dir * effDashDist, DashSpeed, dp);
        }

        public bool DashStopsAt(Unit caster, DashState dash, Unit target)
        {
            if (caster == null || target == null || !target.IsAlive) return false;
            var sim = caster.ownerSim;
            if (sim != null && !sim.CanHitEnemy(caster, target, isDirect: true)) return false;
            if (target.Kind != UnitKind.Hero) return false;
            if (target.IsProtected || target.IsComboProtected || target.IsComboAnchored) return false;
            if (target.Dash != null)
            {
                int enemyDashLvl = Simulation.BoostLevelAgainst(target, caster, target.Dash.Params.Level, target.Dash.Params.LevelClampDelta,
                    minLevel: target.Dash.Params.ClashesAtZeroLevel ? 0 : 1);
                int myLvl = Simulation.BoostLevelAgainst(caster, target, dash != null ? dash.Params.Level : EffectiveCombatLevel(caster),
                    dash != null ? dash.Params.LevelClampDelta : 0, minLevel: 1);
                if (enemyDashLvl > myLvl) return false;
            }
            return true;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim != null && caster != null && target != null
                ? sim.EstimateHitDamage(caster, target, Blast1DamageMultiplier * caster.Intelligence, magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null || !caster.IsAlive || !target.IsAlive) return;
            if (IsExecutionActive || caster.Dash?.Parried == true) return;
            if (target.Kind != UnitKind.Hero) return;
            int lvl = EffectiveCombatLevel(caster);
            if (!KiraD.CanInterruptOrPushEnemy(sim, caster, target, lvl, this))
                return;

            var launchDir = Simulation.SafeForwardOr(
                AimedLaunchDirection,
                Simulation.SafeDirection(caster.Position, target.Position, Simulation.SafeForward(caster), out _));
            AimedLaunchDirection = launchDir;

            VictimUnitId = target.Id;
            BlastsDone = 0;
            BonusFourthBlastUnlocked = false;
            wallBlastVictimId = -1;
            wallBlastArmedForBlastNum = 0;
            Phase = KiraSuperPhase.Armed;
            PhaseTimer = InitialArmDelay;
            WindowRemaining = WindowDuration;
            ManualTriggerBuffered = false;
            SequenceElapsed = 0f;
            StageElapsed = 0f;

            if (sim.IsAuthority)
            {
                // Opening First Bomb brand stagger: brief stun + crisp initial recoil knock-up (NO auto-explosion!).
                if (GrabStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, GrabStunDuration, isDirect: true);
                if (GrabKnockbackDistance > 1f
                    && target.IsAlive
                    && !target.IsAnchored
                    && !target.IsComboAnchored
                    && !sim.IsKnockbackBlocked(target, caster))
                {
                    sim.ApplyKnockback(target, caster, launchDir, GrabKnockbackDistance, 0.26f, height: 95f, isDirect: true, source: this);
                }
            }

            if (KiraStandController.Of(caster) is KiraStandController standCtrl
                && !standCtrl.IsStandLockedByBtd(caster))
            {
                standCtrl.CommandStand(sim, caster, caster.Position + launchDir * 64f, launchDir, KiraStandAction.SuperDetonating, 0.35f, respectLeash: true);
            }

            EmitCue(sim, caster, KiraCue.SuperGrabHit, target.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (sim != null && sim.IsAuthority && caster != null && caster.IsAlive
                && wallBlastVictimId >= 0 && caster.HasTalent(KiraTalents.DetonatorShow))
            {
                var flyingVictim = sim.GetUnit(wallBlastVictimId);
                int selfIdx = caster.abilities.IndexOf(this);
                if (flyingVictim != null && flyingVictim.IsAlive && flyingVictim.Knockback is KnockbackState kb
                    && kb.ClockOwnerId == caster.Id && kb.SourceAbilityIndex == selfIdx)
                {
                    int popped = KiraD.Of(caster)?.DetonateMinesInRadius(
                        sim, caster, flyingVictim.Position, 95f, AimedLaunchDirection, applyKnockback: false, sourceAbility: this) ?? 0;
                    if (popped > 0)
                        UnlockBonusFourthBlastIfEligible(caster, flyingVictim);
                }
                else
                {
                    wallBlastVictimId = -1;
                    wallBlastArmedForBlastNum = 0;
                }
            }

            if (!IsExecutionActive) return;

            if (caster == null || !caster.IsAlive || KiraCombo.Of(caster)?.LocksStand == true)
            {
                ClearExecutionState(sim, caster);
                return;
            }

            var victim = VictimUnitId >= 0 ? sim.GetUnit(VictimUnitId) : null;
            if (victim == null || !victim.IsAlive || victim.IsHiddenFromMap || victim.IsComboProtected)
            {
                ClearExecutionState(sim, caster);
                return;
            }

            if (Vector2.DistanceSquared(caster.Position, victim.Position) > MaxDetonateRange * MaxDetonateRange)
            {
                ClearExecutionState(sim, caster);
                return;
            }

            SequenceElapsed += dt;
            StageElapsed += dt;
            WindowRemaining -= dt;

            if (Phase == KiraSuperPhase.Armed)
            {
                if (PhaseTimer > 0f)
                    PhaseTimer = MathF.Max(0f, PhaseTimer - dt);

                // Buffered manual press fires cleanly on the exact tick PhaseTimer reaches zero.
                if (PhaseTimer <= Simulation.Epsilon
                    && ManualTriggerBuffered
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced)
                {
                    BeginThumbClick(sim, caster);
                    return;
                }

                // ZERO AUTOMATIC EXPLOSION: if the player never clicks D/T before WindowRemaining expires, end silently!
                if (WindowRemaining <= Simulation.Epsilon)
                    ClearExecutionState(sim, caster);
                return;
            }

            if (Phase == KiraSuperPhase.Clicking)
            {
                if (Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced)
                {
                    Phase = KiraSuperPhase.Armed;
                    PhaseTimer = 0f;
                    ManualTriggerBuffered = false;
                    return;
                }
                PhaseTimer -= dt;
                if (PhaseTimer <= Simulation.Epsilon)
                    ExecuteDetonationBlast(sim, caster, victim);
            }
        }

        void UnlockBonusFourthBlastIfEligible(Unit caster, Unit victim)
        {
            if (BonusFourthBlastUnlocked || caster == null || !caster.IsAlive || victim == null || !victim.IsAlive)
                return;
            if (!caster.HasTalent(KiraTalents.DetonatorShow))
                return;

            if (IsExecutionActive && VictimUnitId == victim.Id)
            {
                BonusFourthBlastUnlocked = true;
                WindowRemaining = MathF.Max(WindowRemaining, WindowRefreshDuration);
            }
            else if (!IsExecutionActive && wallBlastArmedForBlastNum == JuggleBlasts)
            {
                BonusFourthBlastUnlocked = true;
                VictimUnitId = victim.Id;
                BlastsDone = JuggleBlasts;
                Phase = KiraSuperPhase.Armed;
                PhaseTimer = MinBlastInterval;
                WindowRemaining = WindowRefreshDuration;
                ManualTriggerBuffered = false;
            }
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || target == null || !target.IsAlive)
                return;
            if (target.Id != wallBlastVictimId || !caster.HasTalent(KiraTalents.DetonatorShow))
                return;

            int fromBlastNum = wallBlastArmedForBlastNum;
            wallBlastVictimId = -1;
            wallBlastArmedForBlastNum = 0;

            var blastPos = target.Position;
            int lvl = EffectiveCombatLevel(caster);
            float rawDmg = KiraTalents.DetonatorShowTWallDamageMult * caster.Intelligence;
            float rad = KiraTalents.DetonatorShowRWallRadius;
            var kiraD = KiraD.Of(caster);

            EmitCue(sim, caster, KiraCue.WallBlast, blastPos);
            using (sim.Acting(caster, this))
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: false) || enemy.IsProtected || enemy.IsComboProtected)
                        continue;
                    float reach = rad + enemy.HullRadius;
                    if (Vector2.DistanceSquared(blastPos, enemy.Position) > reach * reach) continue;

                    var hitDir = Simulation.SafeDirection(blastPos, enemy.Position, AimedLaunchDirection, out _);
                    var def = sim.ResolveDefense(
                        enemy, lvl, hitDir, blastPos, canParry: false, out _, enemy.Position,
                        blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                        attackerAbility: this, attacker: caster);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    float dealt = sim.ApplyMagicalDamage(caster, enemy, rawDmg, isDirect: false);
                    if (sim.WasHitCountered(caster, enemy, dealt) || sim.WasHitIntercepted(caster, enemy)) continue;
                    kiraD?.ApplyHeatMark(sim, caster, enemy);
                }
                kiraD?.DetonateMinesInRadius(sim, caster, blastPos, rad, AimedLaunchDirection, applyKnockback: false, sourceAbility: this);
            }
            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastPos);

            if (fromBlastNum <= JuggleBlasts)
            {
                wallBlastArmedForBlastNum = fromBlastNum;
                UnlockBonusFourthBlastIfEligible(caster, target);
                wallBlastArmedForBlastNum = 0;
            }
        }

        void ExecuteDetonationBlast(Simulation sim, Unit caster, Unit victim)
        {
            int blastNum = BlastsDone + 1;
            bool hasDetonatorShow = caster.HasTalent(KiraTalents.DetonatorShow);
            int lvl = EffectiveCombatLevel(caster);
            var launchDir = Simulation.SafeForwardOr(
                AimedLaunchDirection,
                Simulation.SafeDirection(caster.Position, victim.Position, Simulation.SafeForward(caster), out _));

            Vector2 blastPos = victim.Position;
            var kiraD = KiraD.Of(caster);
            if (sim.IsAuthority && victim.IsAlive && !victim.IsProtected && !victim.IsComboProtected && !victim.IsComboAnchored)
            {
                float rawDmg = ResolveBlastDamageMultiplier(blastNum) * caster.Intelligence;
                var def = sim.ResolveDefense(
                    victim,
                    lvl,
                    launchDir,
                    caster.Position,
                    canParry: false,
                    out _,
                    victim.Position,
                    blockedDamage: sim.EstimateHitDamage(caster, victim, rawDmg, magical: true),
                    attackerAbility: this,
                    attacker: caster);

                if (def != DefenseResult.Blocked && def != DefenseResult.Parried)
                {
                    float dealt = sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true);
                    bool countered = sim.WasHitCountered(caster, victim, dealt) || sim.WasHitIntercepted(caster, victim);
                    if (!countered)
                    {
                        kiraD?.ApplyHeatMark(sim, caster, victim);

                        if (victim.IsAlive && KiraD.CanInterruptOrPushEnemy(sim, caster, victim, lvl, this))
                        {
                            float stunDur = ResolveBlastStunDuration(blastNum);
                            if (stunDur > 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, stunDur, isDirect: true);

                            if (victim.IsAlive
                                && !victim.IsAnchored
                                && !victim.IsComboAnchored
                                && !sim.IsKnockbackBlocked(victim, caster))
                            {
                                float prevAirHeight = sim.UnitHeight(victim);
                                float launchDist = ResolveBlastLaunchDistance(blastNum);
                                float launchDur = ResolveBlastLaunchDuration(blastNum);
                                float launchHeight = ResolveBlastLaunchHeight(blastNum);
                                if (prevAirHeight > 10f)
                                {
                                    // Mid-air juggle escalation: launch continuously from current altitude and boost arc + hang-time.
                                    launchHeight += MathF.Min(prevAirHeight * 0.40f, 140f);
                                    launchDur += Math.Clamp(prevAirHeight / 700f, 0.05f, 0.30f);
                                }
                                sim.ApplyKnockback(
                                    victim,
                                    caster,
                                    launchDir,
                                    launchDist,
                                    launchDur,
                                    launchHeight,
                                    isDirect: true,
                                    source: this,
                                    startHeight: prevAirHeight);
                                if (victim.Knockback != null)
                                {
                                    kiraD?.RegisterExternalPinballFlight(victim.Id, launchDir);
                                    if (hasDetonatorShow)
                                    {
                                        wallBlastVictimId = victim.Id;
                                        wallBlastArmedForBlastNum = blastNum;
                                    }
                                }
                            }
                        }
                    }
                }

                KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastPos);

                if (hasDetonatorShow)
                {
                    float splashRaw = rawDmg * KiraTalents.DetonatorShowTSplashRatio;
                    float aoeRad = KiraTalents.DetonatorShowTAoeRadius;
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var other = sim.Units[i];
                        if (other == victim || !sim.CanHitEnemy(caster, other, isDirect: false)) continue;
                        if (other.IsProtected || other.IsComboProtected) continue;
                        float reach = aoeRad + other.HullRadius;
                        if (Vector2.DistanceSquared(blastPos, other.Position) > reach * reach) continue;
                        var hitDir = Simulation.SafeDirection(blastPos, other.Position, launchDir, out _);
                        var otherDef = sim.ResolveDefense(
                            other, lvl, hitDir, blastPos, canParry: false, out _, other.Position,
                            blockedDamage: sim.EstimateHitDamage(caster, other, splashRaw, magical: true),
                            attackerAbility: this, attacker: caster);
                        if (otherDef == DefenseResult.Blocked || otherDef == DefenseResult.Parried) continue;
                        float splashDealt = sim.ApplyMagicalDamage(caster, other, splashRaw, isDirect: false);
                        if (!sim.WasHitCountered(caster, other, splashDealt) && !sim.WasHitIntercepted(caster, other))
                            kiraD?.ApplyHeatMark(sim, caster, other);
                    }

                    int poppedMines = kiraD?.DetonateMinesInRadius(sim, caster, blastPos, aoeRad, launchDir, applyKnockback: false, sourceAbility: this) ?? 0;
                    if (poppedMines > 0 && !BonusFourthBlastUnlocked)
                        BonusFourthBlastUnlocked = true;
                }
            }

            bool isFinal = blastNum >= EffectiveMaxBlasts;
            if (isFinal)
                EmitCue(sim, caster, PackVectorFinisherCue(launchDir), blastPos);
            else
                EmitCue(sim, caster, PackJuggleBlastCue(blastNum, launchDir), blastPos);

            bool bufferedNext = ManualTriggerBuffered;
            BlastsDone = blastNum;
            StageElapsed = 0f;
            ManualTriggerBuffered = false;

            if (isFinal || !victim.IsAlive)
            {
                ClearExecutionState(sim, caster);
                return;
            }

            Phase = KiraSuperPhase.Armed;
            PhaseTimer = MinBlastInterval;
            ManualTriggerBuffered = bufferedNext;
            WindowRemaining = MathF.Max(WindowRemaining, WindowRefreshDuration);
        }

        void ClearExecutionState(Simulation sim, Unit caster)
        {
            Phase = KiraSuperPhase.None;
            VictimUnitId = -1;
            BlastsDone = 0;
            PhaseTimer = 0f;
            WindowRemaining = 0f;
            ManualTriggerBuffered = false;
            SequenceElapsed = 0f;
            StageElapsed = 0f;
            BonusFourthBlastUnlocked = false;
        }

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit target, bool strong)
        {
            if (target == null) return;
            if (IsExecutionActive && target.Id == VictimUnitId)
                ClearExecutionState(sim, owner);
            if (wallBlastVictimId == target.Id)
            {
                wallBlastVictimId = -1;
                wallBlastArmedForBlastNum = 0;
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            wallBlastVictimId = -1;
            wallBlastArmedForBlastNum = 0;
            ClearExecutionState(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ClearExecutionState(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            wallBlastVictimId = -1;
            wallBlastArmedForBlastNum = 0;
            ClearExecutionState(sim, caster);
            CooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState =>
            Phase != KiraSuperPhase.None
            || VictimUnitId >= 0
            || BlastsDone > 0
            || PhaseTimer > 0f
            || WindowRemaining > 0f
            || ManualTriggerBuffered
            || BonusFourthBlastUnlocked
            || wallBlastVictimId >= 0;

        internal override void ResetSnapshotState()
        {
            Phase = KiraSuperPhase.None;
            VictimUnitId = -1;
            BlastsDone = 0;
            PhaseTimer = 0f;
            WindowRemaining = 0f;
            ManualTriggerBuffered = false;
            SequenceElapsed = 0f;
            StageElapsed = 0f;
            AimedLaunchDirection = Vector2.UnitX;
            BonusFourthBlastUnlocked = false;
            wallBlastVictimId = -1;
            wallBlastArmedForBlastNum = 0;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(VictimUnitId);
            w.Write((byte)Math.Clamp(BlastsDone, 0, 16));
            w.Write(PhaseTimer);
            w.Write(WindowRemaining);
            byte flags = 0;
            if (ManualTriggerBuffered) flags |= 1 << 0;
            if (BonusFourthBlastUnlocked) flags |= 1 << 1;
            w.Write(flags);
            w.Write(SequenceElapsed);
            w.Write(StageElapsed);
            Simulation.Write(w, AimedLaunchDirection);
            w.Write(wallBlastVictimId);
            w.Write((byte)Math.Clamp(wallBlastArmedForBlastNum, 0, 16));
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawPhase = r.ReadByte();
            if (rawPhase > (byte)KiraSuperPhase.Clicking)
                throw new InvalidDataException("Bad KiraT phase.");
            Phase = (KiraSuperPhase)rawPhase;
            VictimUnitId = r.ReadInt32();
            BlastsDone = r.ReadByte();
            PhaseTimer = r.ReadSingle();
            WindowRemaining = r.ReadSingle();
            byte flags = r.ReadByte();
            if ((flags & ~0x03) != 0)
                throw new InvalidDataException("Bad KiraT flags.");
            ManualTriggerBuffered = (flags & (1 << 0)) != 0;
            BonusFourthBlastUnlocked = (flags & (1 << 1)) != 0;
            SequenceElapsed = r.ReadSingle();
            StageElapsed = r.ReadSingle();
            if (VictimUnitId < -1 || VictimUnitId >= sim.Units.Count
                || !float.IsFinite(PhaseTimer) || PhaseTimer < -0.5f || PhaseTimer > 15f
                || !float.IsFinite(WindowRemaining) || WindowRemaining < -0.5f || WindowRemaining > 30f
                || !float.IsFinite(SequenceElapsed) || SequenceElapsed < -0.5f || SequenceElapsed > 60f
                || !float.IsFinite(StageElapsed) || StageElapsed < -0.5f || StageElapsed > 30f)
                throw new InvalidDataException("Bad KiraT timers.");
            AimedLaunchDirection = Simulation.ReadFiniteVector(r, "kiraT aim");
            wallBlastVictimId = r.ReadInt32();
            wallBlastArmedForBlastNum = r.ReadByte();
            if (wallBlastVictimId < -1 || wallBlastVictimId >= sim.Units.Count || wallBlastArmedForBlastNum > 16)
                throw new InvalidDataException("Bad KiraT wall-blast state.");
        }
    }
}
