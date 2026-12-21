using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum LiShuwenComboStage : byte
    {
        None = 0,
        Stance = 1,
        Dash = 2,
        Chamber = 3,
        StrikeImpact = 4,
        CrimsonPierce = 5,
        SumiEFreeze = 6,
    }

    /// <summary>
    /// Li Shuwen G combo (li_shuwen_combo — No Second Strike / Zesshou: Mouko Kouhaizan):
    /// 0.75 s anchored, globally telegraphed Bajiquan aura stance (steerable until final 0.20 s),
    /// launching a LVL 3 flaming footwork dash (1250 u at 4200 u/s) through obstacles.
    /// Connecting on an enemy hero or active Master locks them in unpurgable <see cref="LiShuwenComboHoldModifier"/>
    /// and enters the 4-stage cinematic strike: Chamber -> StrikeImpact (single devastating 20x AGI blow) ->
    /// CrimsonPierce -> SumiEFreeze (staggered calligraphy stamps & ink-shatter detonation, blasting any
    /// surviving victim back on release).
    /// </summary>
    public sealed class LiShuwenCombo : Ability
    {
        public const string Name = "li_shuwen_combo";
        public const int AbilitySlotIndex = 8;

        public const short CueStanceStart = 1;
        public const short CueDashLaunch = 2;
        public const short CueLockHit = 3;
        public const short CueStrikePunch = 4;
        public const short CueStrikeTick = 5;
        public const short CueCrimsonPierce = 6;
        public const short CueSumiEStart = 7;
        public const short CueSumiEFinisher = 8;
        public const short CueSurvivorBlast = 9;

        const float StrikeLungeDuration = 0.14f;
        const float ChamberSlideFraction = 0.25f;

        public int CombatLevel { get; set; } = 3;
        public float AimLockBeforeLaunch { get; private set; } = 0.20f;
        public float DashDistance { get; private set; } = 1250f;
        public float DashSpeed { get; private set; } = 4200f;
        public float HitRadius { get; private set; } = 135f;
        public float CollisionRadius { get; private set; } = 120f;
        public float ApproachOffset { get; private set; } = 255f;
        public float StompOffset { get; private set; } = 180f;
        public float StrikeOffset { get; private set; } = 115f;
        public float StrikeRecoilDistance { get; private set; } = 12f;
        public float SumiEDriftDistance { get; private set; } = 135f;
        public float ChamberDuration { get; private set; } = 1.65f;
        public float StrikeDuration { get; private set; } = 1.30f;
        public int StrikeTicks { get; private set; } = 1;
        public float PierceDuration { get; private set; } = 0.68f;
        public float SumiEDuration { get; private set; } = 2.55f;
        public float SumiEDetonateTime { get; private set; } = 1.54f;
        public float HitDamageMultiplier { get; private set; } = 0f;
        public float StrikeDamageMultiplier { get; private set; } = 0f;
        public float FinisherDamageMultiplier { get; private set; } = 7.15f;
        public float BonusDamagePercentPerStack { get; private set; } = 0.01f;
        public float SurvivorStunDuration { get; private set; } = 1.2f;
        public float SurvivorKnockbackDistance { get; private set; } = 560f;
        public float SurvivorKnockbackDuration { get; private set; } = 0.28f;

        public LiShuwenComboStage Stage { get; private set; } = LiShuwenComboStage.None;
        public float StageRemaining { get; private set; }
        public float StageDuration { get; private set; }
        public int VictimId { get; private set; } = -1;
        public Vector2 VictimAnchor { get; private set; }
        public Vector2 AttackDir { get; private set; }
        public Vector2 ApproachPos { get; private set; }
        public Vector2 StrikePos { get; private set; }
        public byte OriginZone { get; private set; }
        public byte StrikeTicksDone { get; private set; }
        public bool FinisherDetonated { get; private set; }
        public bool FinisherWasLethal { get; private set; }

        public bool Active => Stage != LiShuwenComboStage.None;
        public bool Protected => Stage >= LiShuwenComboStage.Chamber;
        public float StageProgress => StageDuration > 1e-4f
            ? Math.Clamp(1f - StageRemaining / StageDuration, 0f, 1f)
            : 1f;
        /// <summary>0..1 ease-out recoil progress as the victim starts flying back during SumiEFreeze after detonation.</summary>
        public float SumiEDriftProgress
        {
            get
            {
                if (Stage != LiShuwenComboStage.SumiEFreeze) return 0f;
                float elapsed = Math.Max(0f, StageDuration - StageRemaining);
                if (elapsed <= SumiEDetonateTime) return 0f;
                float span = Math.Max(0.25f, StageDuration - SumiEDetonateTime - 0.16f);
                float t = Math.Clamp((elapsed - SumiEDetonateTime) / span, 0f, 1f);
                return 1f - (1f - t) * (1f - t);
            }
        }
        public float TotalDamageMultiplier => HitDamageMultiplier + StrikeDamageMultiplier + FinisherDamageMultiplier;

        public static int EncodeCue(short cue, int targetId = -1, bool flag = false) =>
            (cue & 31) | (((targetId + 1) & 127) << 5) | (flag ? (1 << 12) : 0);

        public static void DecodeCue(int secondaryId, out short cue, out int targetId, out bool flag)
        {
            cue = (short)(secondaryId & 31);
            targetId = ((secondaryId >> 5) & 127) - 1;
            flag = (secondaryId & (1 << 12)) != 0;
        }

        public static LiShuwenCombo Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > AbilitySlotIndex
                && unit.Abilities[AbilitySlotIndex] is LiShuwenCombo combo)
                return combo;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenCombo found) return found;
            return null;
        }

        public static LiShuwenCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LiShuwenCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.75f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 120f),
                AimLockBeforeLaunch = Kv1.Float(values, "aim_lock_before_launch", 0.20f),
                DashDistance = Kv1.Float(values, "dash_distance", 1250f),
                DashSpeed = Kv1.Float(values, "dash_speed", 4200f),
                HitRadius = Kv1.Float(values, "hit_radius", 135f),
                CollisionRadius = Kv1.Float(values, "collision_radius", 120f),
                ApproachOffset = Kv1.Float(values, "approach_offset", 255f),
                StompOffset = Kv1.Float(values, "stomp_offset", 180f),
                StrikeOffset = Kv1.Float(values, "strike_offset", 115f),
                StrikeRecoilDistance = Math.Max(0f, Kv1.Float(values, "strike_recoil_distance", 12f)),
                SumiEDriftDistance = Math.Max(0f, Kv1.Float(values, "sumie_drift_distance", 135f)),
                ChamberDuration = Math.Max(0.15f, Kv1.Float(values, "chamber_duration", 1.65f)),
                StrikeDuration = Math.Max(0.20f, Kv1.Float(values, "strike_duration", 1.30f)),
                StrikeTicks = Math.Clamp((int)Kv1.Float(values, "strike_ticks", 1f), 1, 6),
                PierceDuration = Math.Max(0.15f, Kv1.Float(values, "pierce_duration", 0.68f)),
                SumiEDuration = Math.Max(0.50f, Kv1.Float(values, "sumie_duration", 2.55f)),
                SumiEDetonateTime = Math.Max(0.05f, Kv1.Float(values, "sumie_detonate_time", 1.54f)),
                HitDamageMultiplier = Math.Max(0f, Kv1.Float(values, "hit_damage_multiplier", 0f)),
                StrikeDamageMultiplier = Math.Max(0f, Kv1.Float(values, "strike_damage_multiplier", 0f)),
                FinisherDamageMultiplier = Math.Max(0f, Kv1.Float(values, "finisher_damage_multiplier", 7.15f)),
                BonusDamagePercentPerStack = Math.Max(0f, Kv1.Float(values, "bonus_damage_percent_per_stack", 1.0f)) / 100f,
                SurvivorStunDuration = Math.Max(0f, Kv1.Float(values, "survivor_stun_duration", 1.2f)),
                SurvivorKnockbackDistance = Math.Max(0f, Kv1.Float(values, "survivor_knockback_distance", 560f)),
                SurvivorKnockbackDuration = Math.Max(0f, Kv1.Float(values, "survivor_knockback_duration", 0.28f)),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => LiShuwenTalents.SkillDamageKind(caster);
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override bool CanSteerCast => true;

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.LiShuwenRelic));

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active && (!sim.Rounds.Enabled || caster.HasItem(ItemId.LiShuwenRelic));
        internal override bool BlocksActions(Unit caster) => Active;
        internal override bool BlocksOrder(Unit caster, Order order) => Active;
        internal override bool IsComboAnchoredActive(Unit caster) => Active || (caster.IsAlive && caster.Casting == this);
        internal override bool IsComboProtectedActive(Unit caster) => Protected;
        internal override bool RevealsOwnerToEnemiesActive(Unit caster) => Active || (caster.IsAlive && caster.Casting == this);
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool IgnoresLowerLevelClash(Unit caster, DashState dash) => true;
        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Protected && VictimId >= 0 && target != null && target.Id == VictimId;

        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Stage != LiShuwenComboStage.SumiEFreeze || unit == null || unit.Id != VictimId) return 0f;
            float drift = SumiEDriftProgress;
            return drift > 0f ? MathF.Sin(drift * MathF.PI * 0.72f) * 12f : 0f;
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            else End(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => End(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForceEndCombo(sim, caster);
            ResetSnapshotState();
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.Knockback = null;
            caster.MoveTarget = null;
            CooldownRemaining = sim.Wtf ? 0f : Cooldown;
            AttackDir = dir;
            OriginZone = ResolveZone(sim, caster.Position);
            VictimId = -1;
            StrikeTicksDone = 0;
            FinisherDetonated = false;
            FinisherWasLethal = false;
            EnterStage(LiShuwenComboStage.Stance, CastTimeFor(caster));
            EmitCue(sim, caster, CueStanceStart, caster.Position);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => End(sim, caster);

        protected internal override bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (caster.CastRemaining <= AimLockBeforeLaunch) return false;
            if (!Simulation.TryDirection(caster.Position, point, out var dir, out _)) return false;
            Simulation.Face(caster, dir, instant: false);
            caster.CastTarget = CastTarget.At(point);
            AttackDir = Simulation.SafeForward(caster);
            return true;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, Cooldown - CastTimeFor(caster));
            var dir = Simulation.SafeForward(caster);
            Simulation.Face(caster, dir, instant: true);
            AttackDir = dir;
            OriginZone = ResolveZone(sim, caster.Position);

            float dashDur = DashSpeed > 0f ? DashDistance / DashSpeed + 0.10f : 0.40f;
            var dp = new DashParams
            {
                Duration = dashDur,
                HitRadius = HitRadius,
                ForwardRadius = -1f,
                CollisionRadius = CollisionRadius,
                Level = EffectiveCombatLevel(caster),
                StopOnHit = true,
                TerrainMode = DashTerrainMode.PassThroughAndSettle,
            };
            caster.Knockback = null;
            EnterStage(LiShuwenComboStage.Dash, dashDur);
            sim.StartDash(caster, this, caster.Position + dir * DashDistance, DashSpeed, dp);
            if (caster.Dash == null) { End(sim, caster); return; }
            EmitCue(sim, caster, CueDashLaunch, caster.Position);
        }

        float StackDamageMultiplier(Unit target)
        {
            var shred = target != null ? LiShuwenShredModifier.Of(target) : null;
            // Destruction (Red #1) shred stacks already apply +1%/stack via target IncomingDamageMultiplier;
            // skip G's own per-stack multiplier there so stacks never double-scale.
            if (shred == null || shred.Stacks <= 0 || shred.DamageAmpPercentPerStack > 1e-4f)
                return 1f;
            return 1f + shred.Stacks * BonusDamagePercentPerStack;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            LiShuwenTalents.EstimateSkillDamage(sim, caster, target, caster.Agility * Math.Max(1f, TotalDamageMultiplier) * StackDamageMultiplier(target), allowBackstab: false);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage != LiShuwenComboStage.Dash) return;

            if (!IsVictimValidForCombo(target))
            {
                LiShuwenTalents.DealSkillDamage(sim, caster, target, caster.Agility * Math.Max(1f, HitDamageMultiplier),
                    out bool landed, isDirect: true, allowBackstab: false);
                if (landed)
                {
                    var d = LiShuwenD.Of(caster);
                    d?.BreakHarmonyStealth();
                    d?.TryApplyHarmonyCooldownReduction(sim, caster, target, this);
                }
                return;
            }

            // Let an opposing counter stance (e.g. LiShuwenF or LeiHengD Capo IIII) intercept the dash cleanly via
            // TryInterceptDamage before applying combo hold, while keeping non-countered locks at zero chip damage (single-strike NP).
            if (HasActiveCounterStance(sim, caster, target))
            {
                float probeRaw = Math.Max(1f, caster.Agility * Math.Max(1f, TotalDamageMultiplier) * StackDamageMultiplier(target));
                if (sim.IsAuthority)
                    LiShuwenTalents.DealSkillDamage(sim, caster, target, probeRaw, out _,
                        isDirect: true, attackOrigin: caster.Position, multiTickOnRed2: false, allowBackstab: false);
                End(sim, caster);
                return;
            }
            if (HitDamageMultiplier > 0f)
            {
                ApplyComboDamage(sim, caster, target, caster.Agility * HitDamageMultiplier, lethal: false, out bool countered);
                if (countered || (sim.IsAuthority && !IsVictimValidForCombo(target)))
                {
                    End(sim, caster);
                    return;
                }
            }
            var liD = LiShuwenD.Of(caster);
            liD?.BreakHarmonyStealth();
            liD?.TryApplyHarmonyCooldownReduction(sim, caster, target, this);
            ApplyComboHold(sim, caster, target);

            var lockDir = Simulation.SafeDirection(caster.Position, target.Position, AttackDir, out _);
            AttackDir = lockDir;
            VictimId = target.Id;
            VictimAnchor = target.Position;
            ApproachPos = ClampOnRay(sim, VictimAnchor, -AttackDir, ApproachOffset, OriginZone);
            StrikePos = ClampOnRay(sim, VictimAnchor, -AttackDir, StrikeOffset, OriginZone);

            caster.Position = ApproachPos;
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            Simulation.Face(caster, AttackDir, instant: true);
            if (sim.IsAuthority)
                Simulation.Face(target, -AttackDir, instant: true);

            StrikeTicksDone = 0;
            FinisherDetonated = false;
            FinisherWasLethal = false;
            EnterStage(LiShuwenComboStage.Chamber, ChamberDuration);
            EmitCue(sim, caster, CueLockHit, VictimAnchor, target.Id);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Stage == LiShuwenComboStage.Dash)
                End(sim, caster);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!Active) return;
            if (!caster.IsAlive)
            {
                End(sim, caster);
                return;
            }

            if (Stage == LiShuwenComboStage.Stance)
            {
                if (caster.Casting != this)
                {
                    End(sim, caster);
                    return;
                }
                StageRemaining = Math.Max(0f, caster.CastRemaining);
                AttackDir = Simulation.SafeForward(caster);
                return;
            }

            if (Stage == LiShuwenComboStage.Dash)
            {
                if (caster.Dash == null || caster.Dash.AbilityIndex < 0
                    || caster.Dash.AbilityIndex >= caster.Abilities.Count
                    || caster.Abilities[caster.Dash.AbilityIndex] != this)
                    End(sim, caster);
                else
                    StageRemaining = Math.Max(0f, StageRemaining - dt);
                return;
            }

            caster.MoveTarget = null;
            caster.Knockback = null;

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            bool needLiveVictim = !FinisherDetonated;
            if (needLiveVictim)
            {
                if (victim == null || (sim.IsAuthority && !IsVictimValidForCombo(victim)))
                {
                    End(sim, caster);
                    return;
                }
                KeepVictimHeld(sim, caster, victim, AttackDir);
            }
            else if (!FinisherWasLethal && victim != null && victim.IsAlive)
            {
                KeepVictimHeld(sim, caster, victim, AttackDir);
            }

            StageRemaining = Math.Max(0f, StageRemaining - dt);
            float elapsed = Math.Max(0f, StageDuration - StageRemaining);

            if (Stage == LiShuwenComboStage.Chamber)
            {
                var stompPos = ClampOnRay(sim, VictimAnchor, -AttackDir, StompOffset, OriginZone);
                float slideU = StageDuration > 1e-4f ? Math.Clamp(elapsed / (StageDuration * ChamberSlideFraction), 0f, 1f) : 1f;
                float decel = 1f - (1f - slideU) * (1f - slideU) * (1f - slideU);
                caster.Position = Vector2.Lerp(ApproachPos, stompPos, decel);
                Simulation.Face(caster, AttackDir, instant: true);
                if (victim != null) victim.Position = VictimAnchor;
                if (StageRemaining <= 1e-4f)
                {
                    StrikeTicksDone = 0;
                    EnterStage(LiShuwenComboStage.StrikeImpact, StrikeDuration);
                }
                return;
            }

            if (Stage == LiShuwenComboStage.StrikeImpact)
            {
                var stompPos = ClampOnRay(sim, VictimAnchor, -AttackDir, StompOffset, OriginZone);
                float lungeT = StrikeLungeDuration > 1e-4f ? Math.Clamp(elapsed / StrikeLungeDuration, 0f, 1f) : 1f;
                caster.Position = Vector2.Lerp(stompPos, StrikePos, lungeT * lungeT * (3f - 2f * lungeT));
                Simulation.Face(caster, AttackDir, instant: true);

                StepStrikeTicks(sim, caster, victim, elapsed);
                if (victim != null && !(FinisherWasLethal && victim.IsAlive))
                {
                    float recoilStart = StrikeDuration * 0.60f;
                    float recoilT = StrikeDuration > recoilStart + 1e-4f ? Math.Clamp((elapsed - recoilStart) / (StrikeDuration - recoilStart), 0f, 1f) : 1f;
                    victim.Position = ClampOnRay(sim, VictimAnchor, AttackDir, StrikeRecoilDistance * recoilT * (2f - recoilT), OriginZone);
                }
                if (StageRemaining <= 1e-4f)
                {
                    caster.Position = StrikePos;
                    EnterStage(LiShuwenComboStage.CrimsonPierce, PierceDuration);
                    EmitCue(sim, caster, CueCrimsonPierce, victim != null ? victim.Position : VictimAnchor, VictimId);
                }
                return;
            }

            if (Stage == LiShuwenComboStage.CrimsonPierce)
            {
                caster.Position = StrikePos;
                Simulation.Face(caster, AttackDir, instant: true);
                if (victim != null && !(FinisherWasLethal && victim.IsAlive))
                    victim.Position = ClampOnRay(sim, VictimAnchor, AttackDir, StrikeRecoilDistance, OriginZone);
                if (StageRemaining <= 1e-4f)
                {
                    EnterStage(LiShuwenComboStage.SumiEFreeze, SumiEDuration);
                    EmitCue(sim, caster, CueSumiEStart, victim != null ? victim.Position : VictimAnchor, VictimId);
                }
                return;
            }

            // Stage == SumiEFreeze
            caster.Position = StrikePos;
            Simulation.Face(caster, AttackDir, instant: true);

            if (StrikeTicksDone < 3 && elapsed >= SumiEDetonateTime - 1e-4f)
            {
                StrikeTicksDone = 3;
                if (!FinisherDetonated)
                    ResolveSingleStrike(sim, caster, victim);
                EmitCue(sim, caster, CueSumiEFinisher, VictimAnchor, VictimId, flag: FinisherWasLethal);
            }

            // After kanji ink-shatter detonation, blow the victim visibly backward in slow-motion (even on lethal kill!)
            // so the two Sumi-E silhouettes separate dramatically away from Li Shuwen's outstretched palm (0:11.2 -> 0:12.5).
            if (victim != null && !(FinisherWasLethal && victim.IsAlive))
            {
                float dist = StrikeRecoilDistance + SumiEDriftDistance * SumiEDriftProgress;
                victim.Position = ClampOnRay(sim, VictimAnchor, AttackDir, dist, OriginZone);
            }

            if (StageRemaining <= 1e-4f)
            {
                if (!FinisherDetonated)
                    ResolveSingleStrike(sim, caster, victim);

                var blastDir = AttackDir;
                bool wasLethal = FinisherWasLethal;
                // End combo state first so our own BlocksTargetKnockback & LiShuwenComboHoldModifier are cleared before survivor blast.
                End(sim, caster);

                if (!wasLethal && victim != null && IsVictimValidForCombo(victim))
                {
                    if (SurvivorStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(victim, caster, SurvivorStunDuration, isDirect: true);
                    if (SurvivorKnockbackDistance > 0f && SurvivorKnockbackDuration > 0f)
                        LiShuwenTalents.ApplyScaledKnockback(sim, victim, caster, blastDir, SurvivorKnockbackDistance, SurvivorKnockbackDuration,
                            height: 0f, isDirect: true, source: this, passThroughTerrain: LiShuwenTalents.HasGhostLunge(caster));
                    EmitCue(sim, caster, CueSurvivorBlast, victim.Position, victim.Id);
                }
            }
        }

        void StepStrikeTicks(Simulation sim, Unit caster, Unit victim, float elapsed)
        {
            // "No Second Strike": 1) fist contact slow-mo tension cue (0 dmg), 2) ONE SINGLE devastating 20x AGI detonation strike!
            float contactTime = Math.Min(StrikeLungeDuration, StrikeDuration * 0.08f);
            float detonateTime = StrikeDuration * 0.60f;
            if (StrikeTicksDone == 0 && elapsed >= contactTime - 1e-4f)
            {
                StrikeTicksDone = 1;
                EmitCue(sim, caster, CueStrikePunch, victim != null ? victim.Position : VictimAnchor, VictimId);
            }
            if (StrikeTicksDone == 1 && elapsed >= detonateTime - 1e-4f)
            {
                StrikeTicksDone = 2;
                if (!FinisherDetonated)
                    ResolveSingleStrike(sim, caster, victim);
                EmitCue(sim, caster, CueStrikeTick, victim != null ? victim.Position : VictimAnchor, VictimId, flag: true);
            }
        }

        void ResolveSingleStrike(Simulation sim, Unit caster, Unit victim)
        {
            FinisherDetonated = true;
            bool lethal = false;
            if (IsVictimValidForCombo(victim))
            {
                float raw = caster.Agility * (StrikeDamageMultiplier + FinisherDamageMultiplier) * StackDamageMultiplier(victim);
                float preHp = victim.Health;
                float expectedFinal = LiShuwenTalents.EstimateSkillDamage(sim, caster, victim, raw, caster.Position, allowBackstab: false);
                ApplyComboDamage(sim, caster, victim, raw, lethal: true, out _);
                lethal = sim.IsAuthority
                    ? (!victim.IsAlive || (victim.Kind == UnitKind.Master && victim.MasterState == MasterState.Downed))
                    : !sim.SurvivedHit(caster, victim, preHp, expectedFinal);
                if (lethal)
                    ClearComboHold(sim, caster, victim);
            }
            FinisherWasLethal = lethal;
        }

        float ApplyComboDamage(Simulation sim, Unit caster, Unit target, float rawAmount, bool lethal, out bool countered)
        {
            countered = false;
            if (target == null || !target.IsAlive || !(rawAmount > 0f)) return 0f;

            if (!sim.IsAuthority)
            {
                countered = sim.WasHitCountered(caster, target, 0f);
                if (countered) return 0f;
                LiShuwenTalents.DealSkillDamage(sim, caster, target, rawAmount,
                    isDirect: true, attackOrigin: caster.Position, allowBackstab: false);
                return rawAmount;
            }

            float adjustedRaw = rawAmount;
            if (!lethal && !sim.Dummy.IsInfiniteHpTarget(sim, target))
            {
                bool red1 = LiShuwenTalents.HasLethalShadow(caster);
                float mrScale = red1 ? 1f : (1f - target.MagicResistance);
                float effScale = mrScale * caster.OutgoingDamageMultiplier
                    * (1f - target.IncomingDamageReduction) * target.IncomingDamageMultiplier;
                float maxFinal;
                if (target.Kind == UnitKind.Master)
                {
                    bool anyHitDowns = target.MasterState == MasterState.LenLastStand
                        && MasterCoreAbility.Of(target)?.KeepsHealth != true;
                    maxFinal = anyHitDowns ? 0f : Math.Max(0f, target.Health - 2f);
                }
                else
                {
                    maxFinal = Math.Max(0f, target.Health + target.Barrier - 1f);
                }
                adjustedRaw = effScale > 1e-5f ? Math.Min(rawAmount, maxFinal / effScale) : 0f;
            }

            if (adjustedRaw <= 0f)
            {
                // Still let an active counter stance intercept a 1-HP non-lethal opening hit cleanly.
                if (HasActiveCounterStance(sim, caster, target))
                {
                    float probeRaw = Math.Max(1f, rawAmount);
                    LiShuwenTalents.DealSkillDamage(sim, caster, target, probeRaw,
                        isDirect: true, attackOrigin: caster.Position, multiTickOnRed2: false, allowBackstab: false);
                    countered = true;
                }
                return 0f;
            }

            float dealt = LiShuwenTalents.DealSkillDamage(sim, caster, target, adjustedRaw,
                isDirect: true, attackOrigin: caster.Position, multiTickOnRed2: false, allowBackstab: false);
            countered = sim.WasHitCountered(caster, target, dealt);
            return dealt;
        }

        static bool HasActiveCounterStance(Simulation sim, Unit caster, Unit target)
        {
            if (target == null) return false;
            for (int i = 0; i < target.abilities.Count; i++)
                if (target.abilities[i].WillInterceptDamage(sim, target, caster)) return true;
            return false;
        }

        static bool IsVictimValidForCombo(Unit victim) =>
            victim != null && victim.IsAlive
            && (victim.Kind == UnitKind.Hero
                || (victim.Kind == UnitKind.Master
                    && (victim.MasterState == MasterState.Active || victim.MasterState == MasterState.LenLastStand)));

        static void ApplyComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            sim.ForceEndHeroCombos(target);
            if (target.Casting != null) sim.CancelCast(target, startCooldown: true);
            if (target.Dash != null) sim.EndDash(target, DashEnd.Stunned);
            target.Knockback = null;
            target.MoveTarget = null;
            target.ClearPendingCast();
            target.ClearPendingItem();
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
                if (target.modifiers[i] is VanishStepModifier v && !v.Hidden) target.modifiers.RemoveAt(i);

            var existing = LiShuwenComboHoldModifier.Of(target, caster.Id);
            if (existing != null)
            {
                existing.Remaining = 5.0f;
            }
            else
            {
                target.modifiers.Add(new LiShuwenComboHoldModifier
                {
                    Parent = target,
                    Caster = caster,
                    SourceUnitId = caster.Id,
                    Remaining = 5.0f,
                });
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnOwnerStunned(sim, target, subTick: true);
            }
        }

        static void KeepVictimHeld(Simulation sim, Unit caster, Unit target, Vector2 attackDir)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            target.MoveTarget = null;
            target.Knockback = null;
            Simulation.Face(target, -attackDir, instant: true);
            var hold = LiShuwenComboHoldModifier.Of(target, caster.Id);
            if (hold != null) hold.Remaining = Math.Max(hold.Remaining, 2.0f);
        }

        static void ClearComboHold(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || target == null) return;
            int id = caster.Id;
            var mods = target.modifiers;
            for (int i = mods.Count - 1; i >= 0; i--)
                if (mods[i] is LiShuwenComboHoldModifier h && h.SourceUnitId == id)
                    mods.RemoveAt(i);
        }

        internal void End(Simulation sim, Unit caster)
        {
            if (caster.Dash is DashState d && d.AbilityIndex >= 0 && d.AbilityIndex < caster.Abilities.Count
                && caster.Abilities[d.AbilityIndex] == this)
                sim?.EndDash(caster, DashEnd.Interrupted);
            if (VictimId >= 0 && sim?.GetUnit(VictimId) is Unit victim)
                ClearComboHold(sim, caster, victim);

            bool wasProtected = Protected;
            Stage = LiShuwenComboStage.None;
            StageRemaining = 0f;
            StageDuration = 0f;
            VictimId = -1;
            StrikeTicksDone = 0;
            FinisherDetonated = false;
            FinisherWasLethal = false;

            if (caster.Casting == this) caster.Casting = null;
            if (wasProtected && sim != null && caster.IsAlive)
            {
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    caster.Position = sim.Nav.NearestFree(caster.Position, OriginZone);
                sim.SettleUnit(caster);
            }
        }

        void EnterStage(LiShuwenComboStage next, float duration)
        {
            Stage = next;
            StageDuration = Math.Max(0f, duration);
            StageRemaining = StageDuration;
        }

        void EmitCue(Simulation sim, Unit caster, short cue, Vector2 pos, int targetId = -1, bool flag = false)
        {
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: EncodeCue(cue, targetId, flag));
        }

        static byte ResolveZone(Simulation sim, Vector2 pos)
        {
            if (sim?.Nav == null || !sim.Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte z = sim.Nav.ZoneId(pos.X, pos.Y);
            return z == MapNavGrid.ZoneOutside ? MapNavGrid.ZoneArena : z;
        }

        static Vector2 ClampOnRay(Simulation sim, Vector2 anchor, Vector2 dir, float distance, byte zone)
        {
            var d = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            var desired = anchor + d * distance;
            if (sim?.Nav == null || !sim.Nav.IsLoaded || IsWalkableInZone(sim.Nav, desired, zone)) return desired;
            for (float dist = distance - 16f; dist >= 48f; dist -= 16f)
            {
                var p = anchor + d * dist;
                if (IsWalkableInZone(sim.Nav, p, zone)) return p;
            }
            return !sim.Nav.TraceSegment(anchor, desired, out var safeEnd) ? safeEnd : sim.Nav.NearestFree(desired, zone);
        }

        static bool IsWalkableInZone(MapNavGrid nav, Vector2 p, byte zone) =>
            nav.IsWalkablePoint(p.X, p.Y) && (zone == MapNavGrid.ZoneOutside || nav.ZoneId(p.X, p.Y) == zone);

        internal override bool HasSnapshotState =>
            Stage != LiShuwenComboStage.None || StageRemaining != 0f || StageDuration != 0f
            || VictimId >= 0 || VictimAnchor != default || AttackDir != default
            || ApproachPos != default || StrikePos != default || OriginZone != 0
            || StrikeTicksDone != 0 || FinisherDetonated || FinisherWasLethal;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage); w.Write(StageRemaining); w.Write(StageDuration); w.Write(VictimId);
            w.Write(VictimAnchor.X); w.Write(VictimAnchor.Y); w.Write(AttackDir.X); w.Write(AttackDir.Y);
            w.Write(ApproachPos.X); w.Write(ApproachPos.Y); w.Write(StrikePos.X); w.Write(StrikePos.Y);
            w.Write(OriginZone); w.Write(StrikeTicksDone);
            w.Write((byte)((FinisherDetonated ? 1 : 0) | (FinisherWasLethal ? 2 : 0)));
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            StageRemaining = r.ReadSingle();
            StageDuration = r.ReadSingle();
            VictimId = r.ReadInt32();
            VictimAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
            AttackDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            ApproachPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            StrikePos = new Vector2(r.ReadSingle(), r.ReadSingle());
            OriginZone = r.ReadByte();
            StrikeTicksDone = r.ReadByte();
            byte flags = r.ReadByte();

            if (stageByte > (byte)LiShuwenComboStage.SumiEFreeze
                || !(StageRemaining >= 0f && StageRemaining <= 30f)
                || !(StageDuration >= 0f && StageDuration <= 30f)
                || VictimId < -1 || (VictimId >= 0 && sim.GetUnit(VictimId) == null)
                || !Simulation.IsFinite(VictimAnchor)
                || !Simulation.IsFinite(AttackDir)
                || !Simulation.IsFinite(ApproachPos)
                || !Simulation.IsFinite(StrikePos)
                || OriginZone > MapNavGrid.MaxZoneId
                || StrikeTicksDone > 16
                || (flags & ~3) != 0)
                throw new InvalidDataException("Bad LiShuwenCombo state.");

            Stage = (LiShuwenComboStage)stageByte;
            if (AttackDir.LengthSquared() > 1e-6f) AttackDir = Vector2.Normalize(AttackDir);
            FinisherDetonated = (flags & 1) != 0;
            FinisherWasLethal = (flags & 2) != 0;
        }

        internal override void ResetSnapshotState()
        {
            Stage = LiShuwenComboStage.None;
            StageRemaining = 0f;
            StageDuration = 0f;
            VictimId = -1;
            VictimAnchor = default;
            AttackDir = default;
            ApproachPos = default;
            StrikePos = default;
            OriginZone = 0;
            StrikeTicksDone = 0;
            FinisherDetonated = false;
            FinisherWasLethal = false;
        }

        internal override void ValidateSnapshotState(Unit caster)
        {
            if (Active && !caster.IsAlive)
                throw new InvalidDataException("Active LiShuwenCombo on dead caster.");
            if (Stage == LiShuwenComboStage.Stance != (caster.Casting == this))
                throw new InvalidDataException("LiShuwenCombo Stance stage does not match caster.Casting.");
        }
    }
}
