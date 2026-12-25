using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum OkadaComboStage : byte
    {
        None = 0,
        Dashing = 1,
        StandoffWait = 2,
        StandoffFlash = 3,
        Executing = 4,
    }

    /// <summary>
    /// Okada G — Shimatsuken: Hitokiri Verdict («Симацукэн: Приговор Хитокири»).
    /// Requires <see cref="ItemId.OkadaRelic"/> and is once per round in round matches (240 s CD, LVL 3).
    /// 1) Dashing: LVL 3 rush (750 u at 2500 u/s) capturing the first enemy hero or active Master.
    /// 2) StandoffWait: force-ends enemy combos, seats Okada in his low FGO hitokiri crouch opposite the victim
    ///    for a hidden random delay (1.15..2.35 s). Okada may trigger up to 2 cold-white blade bluffs; if the victim
    ///    flinches before the true crimson flash, Okada immediately punishes with an empowered (+15%) full FGO NP.
    /// 3) StandoffFlash: crimson "ТЭНТЮ!" flash opens a 0.55 s ping-compensated (<see cref="Unit.PressLag"/>) reaction race.
    /// 4) Executing (3 FGO branches):
    ///    - VictimFalseStart / CasterWon: sharp spring-up from crouch into the full FGO Shimatsuken sequence
    ///      (front/side slashes -> back impale -> upward rip -> 4-tick blood burst -> maniacal laugh + Manslayer).
    ///    - Clash (within 65 ms): steel sparks clash into a 2-slash dirty flurry (~65% damage + 0.50 s stun).
    ///    - VictimWon: victim deflects the draw, taking a ~38% Pure graze with zero stun and immediate freedom,
    ///      while Okada automatically steals one of the victim's active skills into R (<see cref="OkadaShimatsuken"/>).
    /// </summary>
    public sealed class OkadaCombo : Ability, IStandoffDuelProvider
    {
        public const string Name = "okada_combo";
        const float EarlyFlinchPenalty = 0.22f;
        const float SingleSidedLagGrace = 0.32f;
        const float PreFlashFalseStartTolerance = 0.025f;
        const float ResolvedBannerDuration = 0.95f;

        // KV-backed tuning
        public float DashRange { get; private set; } = 750f;
        public float DashSpeed { get; private set; } = 2500f;
        public float DashRadius { get; private set; } = 120f;
        public float StandoffDistance { get; private set; } = 360f;
        public float FlashMinDelay { get; private set; } = 2.20f;
        public float FlashMaxDelay { get; private set; } = 4.20f;
        public float InputGrace { get; private set; } = 0.55f;
        public float ReactionWindow { get; private set; } = 0.65f;
        public float ClashTolerance { get; private set; } = 0.065f;
        public int MaxBluffs { get; private set; } = 3;
        public float BluffCooldownDuration { get; private set; } = 0.42f;
        public float DamageReductionPercent { get; private set; } = 50f;
        public float SlashAgiMult { get; private set; } = 2.20f;
        public float LastTotalAgiMult { get; private set; } = 7.20f;
        public int LastTicks { get; private set; } = 4;
        public float LastTickInterval { get; private set; } = 0.50f;
        public float FalseStartBonusPercent { get; private set; } = 15f;
        public float ClashDamagePercent { get; private set; } = 65f;
        public float DeflectDamagePercent { get; private set; } = 50f;
        public float ExecuteDuration { get; private set; } = 5.55f;
        public float ClashDuration { get; private set; } = 1.05f;
        public float DeflectDuration { get; private set; } = 0.62f;

        // Snapshot-serialized runtime state
        public OkadaComboStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public int TargetId { get; private set; } = -1;
        public byte ExecStep { get; private set; }
        public StandoffDuelOutcome Outcome { get; private set; }
        public float FlashDelay { get; private set; } = 1.65f;
        public byte BluffsUsed { get; private set; }
        public float BluffCooldown { get; private set; }
        public int BluffSeq { get; private set; }
        public bool CasterEarlyFlinch { get; private set; }
        public float CasterReactTime { get; private set; } = -1f;
        public float VictimReactTime { get; private set; } = -1f;
        public Vector2 StandoffAxis { get; private set; } = Vector2.UnitX;
        public bool UsedThisRound { get; private set; }

        public bool Active => Stage != OkadaComboStage.None;
        public bool IsInStandoff => Stage == OkadaComboStage.StandoffWait || Stage == OkadaComboStage.StandoffFlash;
        public float FullBaseAgiMult => 4f * SlashAgiMult + LastTotalAgiMult;

        public int CombatLevel { get; private set; } = 3;
        public override int BaseCombatLevel => CombatLevel;
        public override bool IsCombo => true;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool HasCombatLevel => true;
        public override float RangeHint => DashRange;
        internal override bool HasSnapshotState => true;
        internal override bool AllowsDashWhileComboAnchored => true;
        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => Stage == OkadaComboStage.Dashing;
        internal override bool IsComboAnchoredActive(Unit caster) =>
            Stage == OkadaComboStage.Dashing
            || Stage == OkadaComboStage.StandoffWait
            || Stage == OkadaComboStage.StandoffFlash
            || (Stage == OkadaComboStage.Executing && Outcome != StandoffDuelOutcome.VictimWon);
        internal override bool IgnoresStunDuringActive(Unit caster) => IsComboAnchoredActive(caster);

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.OkadaRelic));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Active
            && !caster.IsRooted
            && (!sim.Rounds.Enabled || (caster.HasItem(ItemId.OkadaRelic) && (!UsedThisRound || sim.Wtf)));

        public static OkadaCombo FromData() => new OkadaCombo
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 3f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            DashRange = HeroData.Value(Name, "dash_range"),
            DashSpeed = HeroData.Value(Name, "dash_speed"),
            DashRadius = HeroData.Value(Name, "dash_radius"),
            StandoffDistance = HeroData.Value(Name, "standoff_distance"),
            FlashMinDelay = HeroData.Value(Name, "flash_min_delay"),
            FlashMaxDelay = HeroData.Value(Name, "flash_max_delay"),
            InputGrace = HeroData.Value(Name, "input_grace"),
            ReactionWindow = HeroData.Value(Name, "reaction_window"),
            ClashTolerance = HeroData.Value(Name, "clash_tolerance"),
            MaxBluffs = Math.Max(0, (int)HeroData.Value(Name, "max_bluffs")),
            BluffCooldownDuration = HeroData.Value(Name, "bluff_cooldown"),
            DamageReductionPercent = HeroData.Value(Name, "dmg_reduct"),
            SlashAgiMult = HeroData.Value(Name, "slash_agi_mult"),
            LastTotalAgiMult = HeroData.Value(Name, "last_total_agi_mult"),
            LastTicks = Math.Max(1, (int)HeroData.Value(Name, "last_ticks")),
            LastTickInterval = HeroData.Value(Name, "last_tick_interval"),
            FalseStartBonusPercent = HeroData.Value(Name, "false_start_bonus_pct"),
            ClashDamagePercent = HeroData.Value(Name, "clash_damage_pct"),
            DeflectDamagePercent = HeroData.Value(Name, "deflect_damage_pct"),
            ExecuteDuration = HeroData.Value(Name, "execute_duration"),
            ClashDuration = HeroData.Value(Name, "clash_duration"),
            DeflectDuration = HeroData.Value(Name, "deflect_duration"),
        };

        public static OkadaCombo Of(Unit u) => u?.FindAbility<OkadaCombo>();

        public float CurrentBranchDuration() => Outcome switch
        {
            StandoffDuelOutcome.Clash => ClashDuration,
            StandoffDuelOutcome.VictimWon => DeflectDuration,
            _ => ExecuteDuration,
        };

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == OkadaComboStage.StandoffWait)
            {
                float maxD = MathF.Max(0.1f, FlashMaxDelay);
                remainingSeconds = MathF.Max(0f, maxD - StageElapsed);
                return Math.Clamp(remainingSeconds / maxD, 0f, 1f);
            }
            if (Stage == OkadaComboStage.StandoffFlash)
            {
                float rw = MathF.Max(0.1f, ReactionWindow);
                remainingSeconds = MathF.Max(0f, rw - StageElapsed);
                return Math.Clamp(remainingSeconds / rw, 0f, 1f);
            }
            if (Stage == OkadaComboStage.Executing)
            {
                float dur = MathF.Max(0.1f, CurrentBranchDuration());
                remainingSeconds = MathF.Max(0f, dur - StageElapsed);
                return Math.Clamp(remainingSeconds / dur, 0f, 1f);
            }
            remainingSeconds = 0f;
            return 0f;
        }

        // --- IStandoffDuelProvider (caster side) ---

        public bool IsStandoffDuelActive(Simulation sim, Unit unit) =>
            Stage == OkadaComboStage.StandoffWait
            || Stage == OkadaComboStage.StandoffFlash
            || (Stage == OkadaComboStage.Executing && StageElapsed <= ResolvedBannerDuration);

        public bool TryGetStandoffDuelState(Simulation sim, Unit unit, out StandoffDuelState state)
        {
            var victim = sim?.GetUnit(TargetId);
            return TryBuildStandoffStateFor(unit, victim, isCaster: true, out state);
        }

        internal bool TryBuildStandoffStateFor(Unit caster, Unit victim, bool isCaster, out StandoffDuelState state)
        {
            if (caster == null || Stage == OkadaComboStage.None || Stage == OkadaComboStage.Dashing)
            {
                state = default;
                return false;
            }

            StandoffDuelPhase phase;
            float phaseDur;
            if (Stage == OkadaComboStage.StandoffWait)
            {
                phase = StandoffDuelPhase.Waiting;
                phaseDur = FlashMaxDelay;
            }
            else if (Stage == OkadaComboStage.StandoffFlash)
            {
                phase = StandoffDuelPhase.Flash;
                phaseDur = ReactionWindow;
            }
            else if (Stage == OkadaComboStage.Executing && StageElapsed <= ResolvedBannerDuration)
            {
                phase = StandoffDuelPhase.Resolved;
                phaseDur = ResolvedBannerDuration;
            }
            else
            {
                state = default;
                return false;
            }

            float graceRem = Stage == OkadaComboStage.StandoffWait
                ? MathF.Max(0f, InputGrace - StageElapsed)
                : 0f;

            state = new StandoffDuelState(
                isActive: true,
                isCaster: isCaster,
                phase: phase,
                outcome: Outcome,
                phaseElapsed: StageElapsed,
                phaseDuration: phaseDur,
                inputGraceRemaining: graceRem,
                bluffsRemaining: Math.Max(0, MaxBluffs - BluffsUsed),
                bluffsMax: MaxBluffs,
                bluffSeq: BluffSeq,
                casterReacted: CasterReactTime >= 0f,
                victimReacted: VictimReactTime >= 0f,
                casterEarlyFlinch: CasterEarlyFlinch,
                casterUnitId: caster.Id,
                victimUnitId: victim != null ? victim.Id : TargetId);
            return true;
        }

        public bool TryHandleStandoffInput(Simulation sim, Unit unit, QteKey key) =>
            HandleParticipantInput(sim, unit, sim?.GetUnit(TargetId), isCaster: true, key);

        internal bool HandleParticipantInput(Simulation sim, Unit caster, Unit victim, bool isCaster, QteKey key)
        {
            if (sim == null || caster == null) return false;
            if (Stage != OkadaComboStage.StandoffWait && Stage != OkadaComboStage.StandoffFlash) return false;
            if (key == QteKey.None || key == QteKey.CameraLookAway || key == QteKey.CameraLookAt) return false;

            // Ignore inputs during initial anti-misclick entry grace.
            if (Stage == OkadaComboStage.StandoffWait && StageElapsed < InputGrace)
                return true;

            if (!sim.IsAuthority) return true;

            var target = victim ?? sim.GetUnit(TargetId);
            if (target == null || !target.IsAlive)
            {
                ForceEndCombo(sim, caster);
                return true;
            }

            if (Stage == OkadaComboStage.StandoffWait)
            {
                if (isCaster)
                {
                    if (key == QteKey.W || key == QteKey.E)
                    {
                        if (BluffsUsed < MaxBluffs && BluffCooldown <= 1e-4f && StageElapsed <= FlashDelay - 0.16f)
                        {
                            BluffsUsed++;
                            BluffCooldown = BluffCooldownDuration;
                            BluffSeq++;
                            EmitCue(sim, caster, OkadaCues.GStandoffBluff, caster.Position);
                        }
                    }
                    else if (!CasterEarlyFlinch)
                    {
                        // 1st caster mistake: loses all remaining bluffs + heavy +0.22 s reaction penalty!
                        CasterEarlyFlinch = true;
                        BluffsUsed = (byte)Math.Clamp(MaxBluffs, 0, byte.MaxValue);
                        EmitCue(sim, caster, OkadaCues.GCasterFlinch, caster.Position);
                    }
                    else
                    {
                        // 2nd caster mistake before flash: blows the draw completely -> victim deflects!
                        StartExecution(sim, caster, target, StandoffDuelOutcome.VictimWon);
                    }
                }
                else if (key == QteKey.Space)
                {
                    // Victim flinched on Space before the true crimson flash -> False Start (+15% punish)!
                    StartExecution(sim, caster, target, StandoffDuelOutcome.VictimFalseStart);
                }
                return true;
            }

            // Stage == StandoffFlash
            if (isCaster)
            {
                if (CasterReactTime < 0f)
                {
                    float rawReact = StageElapsed - caster.PressLag * Simulation.TickDt;
                    bool isBluffKey = key == QteKey.W || key == QteKey.E;
                    if (rawReact < -PreFlashFalseStartTolerance)
                    {
                        // Pre-flash bluff arriving late via ping is harmless; pre-flash strike is a caster flinch.
                        if (!isBluffKey)
                        {
                            if (!CasterEarlyFlinch)
                            {
                                CasterEarlyFlinch = true;
                                BluffsUsed = (byte)Math.Clamp(MaxBluffs, 0, byte.MaxValue);
                                EmitCue(sim, caster, OkadaCues.GCasterFlinch, caster.Position);
                            }
                            else
                            {
                                StartExecution(sim, caster, target, StandoffDuelOutcome.VictimWon);
                            }
                        }
                        return true;
                    }
                    if (isBluffKey)
                    {
                        // Wrong button on crimson flash (pressed bluff instead of strike!):
                        // 1st fumble -> +0.22 s penalty; 2nd fumble -> blows draw (VictimWon)!
                        if (!CasterEarlyFlinch)
                        {
                            CasterEarlyFlinch = true;
                            BluffsUsed = (byte)Math.Clamp(MaxBluffs, 0, byte.MaxValue);
                            EmitCue(sim, caster, OkadaCues.GCasterFlinch, caster.Position);
                        }
                        else
                        {
                            StartExecution(sim, caster, target, StandoffDuelOutcome.VictimWon);
                        }
                        return true;
                    }
                    if (rawReact > ReactionWindow)
                        return true;
                    float lagComp = MathF.Max(0f, rawReact);
                    CasterReactTime = lagComp + (CasterEarlyFlinch ? EarlyFlinchPenalty : 0f);
                }
            }
            else
            {
                if (VictimReactTime < 0f)
                {
                    float rawReact = StageElapsed - target.PressLag * Simulation.TickDt;
                    if (key != QteKey.Space)
                    {
                        // Wrong button pressed during crimson flash (LMB / Q / W / E / R / D / F / G instead of Space):
                        // ignore only if pressed before flash on victim's screen (laggy stray click), otherwise instant punish!
                        if (rawReact >= -PreFlashFalseStartTolerance)
                            StartExecution(sim, caster, target, StandoffDuelOutcome.CasterWon);
                        return true;
                    }
                    if (rawReact < -PreFlashFalseStartTolerance)
                    {
                        // Player pressed Space before the crimson flash appeared on their screen -> genuine False Start.
                        StartExecution(sim, caster, target, StandoffDuelOutcome.VictimFalseStart);
                        return true;
                    }
                    if (rawReact > ReactionWindow)
                        return true;
                    VictimReactTime = MathF.Max(0f, rawReact);
                }
            }

            if (CasterReactTime >= 0f && VictimReactTime >= 0f)
                ResolveFlashOutcome(sim, caster, target);

            return true;
        }

        // --- Cast & Dash Capture ---

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!CanCast(sim, caster)) return;
            OkadaR.Of(caster)?.CancelActive(sim, caster);
            if (sim.Rounds.Enabled && !sim.Wtf) UsedThisRound = true;

            Vector2 origin = caster.Position;
            Vector2 dir = OkadaCommon.SafeDir(target.Point - origin, caster.Facing);
            Simulation.Face(caster, dir, instant: true);

            Stage = OkadaComboStage.Dashing;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            Outcome = StandoffDuelOutcome.None;
            BluffsUsed = 0;
            BluffCooldown = 0f;
            BluffSeq = 0;
            CasterEarlyFlinch = false;
            CasterReactTime = -1f;
            VictimReactTime = -1f;
            StandoffAxis = dir;

            Vector2 dest = origin + dir * DashRange;
            var dp = DashParams.Default(DashRadius);
            dp.Level = Simulation.BoostCombatLevel(caster, BaseCombatLevel, out int clampDelta);
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.CollisionRadius = DashRadius;
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            dp.Duration = DashRange / MathF.Max(1f, DashSpeed) + Simulation.TickDt;
            sim.StartDash(caster, this, dest, DashSpeed, dp);
            EmitCue(sim, caster, OkadaCues.GDashStart, origin);

            if (caster.Dash == null)
                Stage = OkadaComboStage.None;
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (sim == null || caster == null || target == null) return 0f;
            return sim.EstimateHitDamage(caster, target, caster.Agility * FullBaseAgiMult, magical: false);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Stage != OkadaComboStage.Dashing || caster == null || target == null) return;
            if (!target.IsAlive || !caster.IsSkillOpponent(target) || target.IsHiddenByItem) return;
            bool validVictim = target.Kind == UnitKind.Hero
                || (target.Kind == UnitKind.Master && target.MasterState == MasterState.Active);
            if (!validVictim) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: true)) return;

            EnterStandoff(sim, caster, target);
            sim.EndDash(caster, DashEnd.Interrupted);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Stage != OkadaComboStage.Dashing) return;
            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
        }

        void EnterStandoff(Simulation sim, Unit caster, Unit target)
        {
            if (sim.IsAuthority)
            {
                sim.ForceEndHeroCombos(target);
                target.MoveTarget = null;
                target.Knockback = null;
                sim.CancelCast(target, startCooldown: false);
                sim.EndDash(target, DashEnd.Interrupted);
            }

            caster.MoveTarget = null;
            caster.Knockback = null;

            Vector2 axis = OkadaCommon.SafeDir(target.Position - caster.Position, StandoffAxis);
            Vector2 desiredOkadaPos = target.Position - axis * StandoffDistance;
            Vector2 okadaPos = sim.FindClearSpace(caster, sim.ClampBlink(target.Position, desiredOkadaPos));
            caster.SnapPosition(okadaPos, sim.Tick);

            axis = OkadaCommon.SafeDir(target.Position - okadaPos, axis);
            StandoffAxis = axis;
            Simulation.Face(caster, axis, instant: true);
            if (sim.IsAuthority)
                Simulation.Face(target, -axis, instant: true);

            // Deterministic pseudo-random delay within [FlashMinDelay, FlashMaxDelay]
            uint seed = (uint)(sim.Tick * 2654435761L)
                ^ (uint)(caster.Id * 73856093)
                ^ (uint)(target.Id * 19349663)
                ^ (uint)(caster.CastSeq * 83492791)
                ^ (uint)(MathF.Round(okadaPos.X) * 2971);
            seed ^= seed >> 16;
            seed *= 0x7feb352d;
            seed ^= seed >> 15;
            float u = (seed & 0xFFFFu) / 65535f;
            FlashDelay = FlashMinDelay + (FlashMaxDelay - FlashMinDelay) * u;

            Stage = OkadaComboStage.StandoffWait;
            StageElapsed = 0f;
            TargetId = target.Id;
            ExecStep = 0;
            Outcome = StandoffDuelOutcome.None;
            BluffsUsed = 0;
            BluffCooldown = 0f;
            BluffSeq = 0;
            CasterEarlyFlinch = false;
            CasterReactTime = -1f;
            VictimReactTime = -1f;

            float maxLockDur = FlashMaxDelay + ReactionWindow + SingleSidedLagGrace + ExecuteDuration + 1.0f;
            var prot = sim.ApplyModifier<OkadaComboProtectModifier>(caster, caster, maxLockDur, isDirect: true);
            if (prot != null)
            {
                prot.DamageReduction = DamageReductionPercent;
                prot.TotalDuration = maxLockDur;
            }

            if (sim.IsAuthority)
            {
                var hold = sim.ApplyModifier<OkadaComboHoldModifier>(target, caster, maxLockDur, isDirect: true, bypassInvulnerability: true);
                if (hold != null)
                {
                    hold.TotalDuration = maxLockDur;
                    hold.InStandoff = true;
                    hold.DamageReduction = DamageReductionPercent;
                }
            }

            EmitCue(sim, caster, OkadaCues.GStandoffStart, target.Position);
        }

        void ResolveFlashOutcome(Simulation sim, Unit caster, Unit target)
        {
            StandoffDuelOutcome resolved;
            bool casterHit = CasterReactTime >= 0f;
            bool victimHit = VictimReactTime >= 0f;

            if (!casterHit && !victimHit)
            {
                // Passive / AFK target never wins Okada's Relic combo.
                resolved = StandoffDuelOutcome.CasterWon;
            }
            else if (casterHit && !victimHit)
            {
                resolved = StandoffDuelOutcome.CasterWon;
            }
            else if (!casterHit && victimHit)
            {
                resolved = StandoffDuelOutcome.VictimWon;
            }
            else
            {
                float diff = CasterReactTime - VictimReactTime;
                if (MathF.Abs(diff) <= ClashTolerance)
                    resolved = StandoffDuelOutcome.Clash;
                else if (diff < 0f)
                    resolved = StandoffDuelOutcome.CasterWon;
                else
                    resolved = StandoffDuelOutcome.VictimWon;
            }

            StartExecution(sim, caster, target, resolved);
        }

        void StartExecution(Simulation sim, Unit caster, Unit target, StandoffDuelOutcome outcome)
        {
            Stage = OkadaComboStage.Executing;
            StageElapsed = 0f;
            Outcome = outcome;
            ExecStep = 0;

            float branchDur = CurrentBranchDuration();
            float protDur = outcome == StandoffDuelOutcome.VictimWon ? 0.36f : branchDur;
            OkadaCommon.RemoveModifiers<OkadaComboProtectModifier>(caster);
            var prot = sim.ApplyModifier<OkadaComboProtectModifier>(caster, caster, protDur, isDirect: true);
            if (prot != null)
            {
                prot.DamageReduction = DamageReductionPercent;
                prot.TotalDuration = protDur;
            }

            if (sim.IsAuthority && target != null)
            {
                if (outcome == StandoffDuelOutcome.VictimWon)
                {
                    OkadaCommon.RemoveModifiers<OkadaComboHoldModifier>(target);
                }
                else
                {
                    var hold = target.FindModifier<OkadaComboHoldModifier>();
                    float holdDur = outcome == StandoffDuelOutcome.Clash ? 0.62f : branchDur - 0.35f;
                    if (hold != null)
                    {
                        hold.InStandoff = false;
                        hold.Remaining = MathF.Max(0.25f, holdDur);
                        hold.TotalDuration = hold.Remaining;
                    }
                    else
                    {
                        hold = sim.ApplyModifier<OkadaComboHoldModifier>(target, caster, MathF.Max(0.25f, holdDur), isDirect: true, bypassInvulnerability: true);
                        if (hold != null)
                        {
                            hold.InStandoff = false;
                            hold.TotalDuration = hold.Remaining;
                        }
                    }
                }
            }

            if (outcome == StandoffDuelOutcome.CasterWon || outcome == StandoffDuelOutcome.VictimFalseStart)
            {
                // Beat 1 (t = 0.00..0.24 s): Okada sharply springs UP out of his seated FGO pose before blitzing in!
                Simulation.Face(caster, OkadaCommon.SafeDir(target.Position - caster.Position, StandoffAxis), instant: true);
                EmitCue(sim, caster, OkadaCues.GSpringUp, caster.Position);
                ExecStep = 1;
            }
            else if (outcome == StandoffDuelOutcome.Clash)
            {
                // Steel clash in center + first dirty slash!
                TeleportAround(sim, caster, target, -StandoffAxis * 145f);
                float clashTotal = FullBaseAgiMult * (ClashDamagePercent * 0.01f);
                DealComboSlash(sim, caster, target, clashTotal * 0.32f);
                EmitCue(sim, caster, OkadaCues.GClashImpact, (caster.Position + target.Position) * 0.5f);
                ExecStep = 1;
            }
            else // VictimWon
            {
                // Victim deflects the draw: big clang sparks, graze Pure damage, immediate freedom for victim,
                // and Okada automatically steals one of the victim's active skills into R!
                Vector2 mid = (caster.Position + target.Position) * 0.5f;
                Vector2 recoilPos = sim.FindClearSpace(caster, sim.ClampBlink(caster.Position, target.Position - StandoffAxis * 250f));
                caster.SnapPosition(recoilPos, sim.Tick);
                Simulation.Face(caster, StandoffAxis, instant: true);

                float grazeMult = FullBaseAgiMult * (DeflectDamagePercent * 0.01f);
                DealComboSlash(sim, caster, target, grazeMult);
                TryAutoStealFromTarget(sim, caster, target);
                EmitCue(sim, caster, OkadaCues.GVictimDeflect, mid);
                ExecStep = 1;
            }
        }

        void TryAutoStealFromTarget(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || caster == null || target == null) return;
            var shim = OkadaShimatsuken.Of(caster);
            if (shim == null) return;

            Ability best = null;
            int bestIdx = -1;
            int bestScore = -1;
            for (int i = 0; i < target.Abilities.Count; i++)
            {
                var ab = target.Abilities[i];
                if (ab == null || ab.IsComboFor(target) || ab.IsPassiveFor(target) || ab.IsHiddenSlot(target) || ab.Cooldown <= 0f) continue;
                int score = ab.EffectiveCombatLevel(target) * 10
                    + (ab.DamageKindFor(target) != DamageKind.None ? 5 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = ab;
                    bestIdx = i;
                }
            }
            if (best == null) return;
            shim.StealFromParry(sim, caster, target, target, best, bestIdx,
                isProjectile: false, isDash: false, attackLevel: Math.Max(1, best.EffectiveCombatLevel(target)));
        }

        void TeleportAround(Simulation sim, Unit caster, Unit target, Vector2 offset)
        {
            if (target == null) return;
            Vector2 pos = sim.ClampBlink(caster.Position, target.Position + offset);
            caster.SnapPosition(pos, sim.Tick);
            Simulation.Face(caster, OkadaCommon.SafeDir(target.Position - pos, caster.Facing), instant: true);
        }

        void DealComboSlash(Simulation sim, Unit caster, Unit target, float agiMult)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            float raw = caster.Agility * agiMult;
            // Respect Master D Seal (ProtectionModifier) invulnerability so damage can be dodged even while anchored in hold.
            sim.ApplyDamage(caster, target, raw, bypassInvulnerability: false, isDirect: true, triggerReactions: false);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage == OkadaComboStage.None) return;
            if (!caster.IsAlive)
            {
                ForceEndCombo(sim, caster);
                return;
            }

            StageElapsed += dt;
            if (BluffCooldown > 0f)
                BluffCooldown = MathF.Max(0f, BluffCooldown - dt);

            if (Stage == OkadaComboStage.Dashing)
                return;

            var target = sim.GetUnit(TargetId);

            if (Stage == OkadaComboStage.StandoffWait)
            {
                if (target == null || !target.IsAlive)
                {
                    ForceEndCombo(sim, caster);
                    return;
                }

                // Keep facing locked cleanly during the crouch standoff.
                Simulation.Face(caster, StandoffAxis, instant: true);
                if (sim.IsAuthority)
                    Simulation.Face(target, -StandoffAxis, instant: true);

                if (sim.IsAuthority && StageElapsed >= FlashDelay)
                {
                    Stage = OkadaComboStage.StandoffFlash;
                    StageElapsed = 0f;
                    CasterReactTime = -1f;
                    VictimReactTime = -1f;
                    EmitCue(sim, caster, OkadaCues.GStandoffFlash, (caster.Position + target.Position) * 0.5f);
                }
                return;
            }

            if (Stage == OkadaComboStage.StandoffFlash)
            {
                if (target == null || !target.IsAlive)
                {
                    ForceEndCombo(sim, caster);
                    return;
                }

                if (sim.IsAuthority)
                {
                    bool both = CasterReactTime >= 0f && VictimReactTime >= 0f;
                    bool oneTimedOut = false;
                    if (CasterReactTime >= 0f && VictimReactTime < 0f && StageElapsed >= CasterReactTime + SingleSidedLagGrace)
                        oneTimedOut = true;
                    else if (VictimReactTime >= 0f && CasterReactTime < 0f && StageElapsed >= VictimReactTime + SingleSidedLagGrace)
                        oneTimedOut = true;

                    if (both || oneTimedOut || StageElapsed >= ReactionWindow + SingleSidedLagGrace)
                        ResolveFlashOutcome(sim, caster, target);
                }
                return;
            }

            if (Stage == OkadaComboStage.Executing)
            {
                if (Outcome == StandoffDuelOutcome.CasterWon || Outcome == StandoffDuelOutcome.VictimFalseStart)
                    StepFullFgoExecution(sim, caster, target);
                else if (Outcome == StandoffDuelOutcome.Clash)
                    StepClashExecution(sim, caster, target);
                else
                    StepDeflectExecution(sim, caster);
            }
        }

        void StepFullFgoExecution(Simulation sim, Unit caster, Unit target)
        {
            float mult = Outcome == StandoffDuelOutcome.VictimFalseStart
                ? 1f + FalseStartBonusPercent * 0.01f
                : 1f;
            // Preserve total 16.0x AGI base Pure damage across the full unhurried FGO Arcade sequence:
            // Beat 2 blitz pass (20%), Beat 3 heavy back-impale (22.5%),
            // Beat 4 4 slow blade-grind/upward-saw ticks (26%), Beat 5 violent vertical rip-out finisher (31.5%).
            float totalBase = FullBaseAgiMult * mult;

            // Beat 2 (t = 0.42 s): Single blinding blitz pass straight through the victim right after springing up
            if (ExecStep == 1 && StageElapsed >= 0.42f)
            {
                if (target != null && target.IsAlive)
                {
                    Vector2 front = OkadaCommon.SafeDir(target.Facing, -StandoffAxis) * 145f;
                    TeleportAround(sim, caster, target, front);
                    DealComboSlash(sim, caster, target, totalBase * 0.20f);
                    EmitCue(sim, caster, OkadaCues.GSlash1, target.Position);
                }
                ExecStep = 2;
            }
            // Beat 3a (t = 0.72 s): Snap point-blank right behind victim's spine and launch full FGO Arcade noble_rip (f=470..860)!
            if (ExecStep == 2 && StageElapsed >= 0.72f)
            {
                if (target != null && target.IsAlive)
                {
                    Vector2 back = -OkadaCommon.SafeDir(target.Facing, -StandoffAxis) * 90f;
                    TeleportAround(sim, caster, target, back);
                    EmitCue(sim, caster, OkadaCues.GSlash3, target.Position);
                }
                ExecStep = 3;
            }
            // Beat 3b (t = 1.17 s, src f=505): Heavy plunge — katana driven ALL the way through the back & out the chest!
            if (ExecStep == 3 && StageElapsed >= 1.17f)
            {
                if (target != null && target.IsAlive)
                {
                    Simulation.Face(caster, OkadaCommon.SafeDir(target.Position - caster.Position, caster.Facing), instant: true);
                    DealComboSlash(sim, caster, target, totalBase * 0.225f);
                    EmitCue(sim, caster, OkadaCues.GPierce4, target.Position);
                }
                ExecStep = 4;
            }

            // Beat 4 (t = 2.45, 2.95, 3.45, 3.95 s; src f=670..762): Slow-mo upward sawing through torso
            // (fires ONLY once Okada actually begins lifting the blade, NOT during the silent 1.17..2.30 s impaled hold!)
            int maxGrindStep = 4 + LastTicks;
            while (ExecStep >= 4 && ExecStep < maxGrindStep)
            {
                int tickIdx = ExecStep - 4;
                float tickTime = 2.45f + tickIdx * LastTickInterval;
                if (StageElapsed < tickTime) break;

                if (target != null && target.IsAlive)
                {
                    EmitCue(sim, caster, OkadaCues.GFinisherWindup, target.Position);
                    DealComboSlash(sim, caster, target, (totalBase * 0.26f) / LastTicks);
                }
                ExecStep++;
            }

            // Beat 5 (t = 4.35 s, src f=762): Violent vertical rip-out slash + blood-crimson silhouette climax!
            if (ExecStep == maxGrindStep && StageElapsed >= 4.35f)
            {
                if (target != null && target.IsAlive)
                {
                    EmitCue(sim, caster, OkadaCues.GBloodFinisher, target.Position);
                    if (sim.IsAuthority)
                        OkadaD.Of(caster)?.GrantManslayer(sim, caster, 4.5f);
                    DealComboSlash(sim, caster, target, totalBase * 0.315f);
                }
                else
                {
                    EmitCue(sim, caster, OkadaCues.GBloodFinisher, caster.Position);
                    if (sim.IsAuthority)
                        OkadaD.Of(caster)?.GrantManslayer(sim, caster, 4.5f);
                }
                ExecStep++;
            }

            // Beat 6 (t = 4.80 s, src f=792..860): Arms-wide maniacal laugh tail inside noble_rip
            if (ExecStep == maxGrindStep + 1 && StageElapsed >= 4.80f)
            {
                EmitCue(sim, caster, OkadaCues.GLaughOutro, caster.Position);
                ExecStep++;
            }

            if (StageElapsed >= ExecuteDuration)
                FinishExecution(sim, caster, target);
        }

        void StepClashExecution(Simulation sim, Unit caster, Unit target)
        {
            float clashTotal = FullBaseAgiMult * (ClashDamagePercent * 0.01f);

            if (ExecStep == 1 && StageElapsed >= 0.30f)
            {
                if (target != null && target.IsAlive)
                {
                    Vector2 right = OkadaCommon.RightOf(StandoffAxis);
                    TeleportAround(sim, caster, target, right * 150f);
                    DealComboSlash(sim, caster, target, clashTotal * 0.34f);
                    EmitCue(sim, caster, OkadaCues.GSlash1, target.Position);
                }
                ExecStep = 2;
            }
            if (ExecStep == 2 && StageElapsed >= 0.60f)
            {
                if (target != null && target.IsAlive)
                {
                    TeleportAround(sim, caster, target, -StandoffAxis * 165f);
                    DealComboSlash(sim, caster, target, clashTotal * 0.34f);
                    EmitCue(sim, caster, OkadaCues.GSlash2, target.Position);
                    if (sim.IsAuthority)
                    {
                        OkadaCommon.RemoveModifiers<OkadaComboHoldModifier>(target);
                        sim.ApplyModifier<StunModifier>(target, caster, 0.50f, isDirect: true);
                        if (!sim.IsKnockbackBlocked(target, caster))
                            sim.ApplyKnockback(target, caster, StandoffAxis, 220f, 0.22f, 40f, isDirect: true, source: this);
                    }
                }
                ExecStep = 3;
            }

            if (StageElapsed >= ClashDuration)
                FinishExecution(sim, caster, target);
        }

        void StepDeflectExecution(Simulation sim, Unit caster)
        {
            if (StageElapsed >= DeflectDuration)
                FinishExecution(sim, caster, null);
        }

        void FinishExecution(Simulation sim, Unit caster, Unit target)
        {
            if (sim.IsAuthority && target != null)
                OkadaCommon.RemoveModifiers<OkadaComboHoldModifier>(target);
            OkadaCommon.RemoveModifiers<OkadaComboProtectModifier>(caster);

            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            Outcome = StandoffDuelOutcome.None;
            BluffsUsed = 0;
            BluffCooldown = 0f;
            CasterEarlyFlinch = false;
            CasterReactTime = -1f;
            VictimReactTime = -1f;

            if (caster.IsAlive)
            {
                Vector2 settled = sim.FindClearSpace(caster, caster.Position);
                if (settled != caster.Position) caster.SnapPosition(settled, sim.Tick);
            }
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (sim != null && sim.IsAuthority && TargetId >= 0)
            {
                var target = sim.GetUnit(TargetId);
                if (target != null)
                    OkadaCommon.RemoveModifiers<OkadaComboHoldModifier>(target);
            }
            if (sim != null && Stage == OkadaComboStage.Dashing && caster?.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);

            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            Outcome = StandoffDuelOutcome.None;
            BluffsUsed = 0;
            BluffCooldown = 0f;
            CasterEarlyFlinch = false;
            CasterReactTime = -1f;
            VictimReactTime = -1f;
            if (caster != null)
                OkadaCommon.RemoveModifiers<OkadaComboProtectModifier>(caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ForceEndCombo(sim, caster);

        internal override void ResetRoundUsage() => UsedThisRound = false;

        internal override void ResetSnapshotState()
        {
            Stage = OkadaComboStage.None;
            StageElapsed = 0f;
            TargetId = -1;
            ExecStep = 0;
            Outcome = StandoffDuelOutcome.None;
            FlashDelay = 1.65f;
            BluffsUsed = 0;
            BluffCooldown = 0f;
            BluffSeq = 0;
            CasterEarlyFlinch = false;
            CasterReactTime = -1f;
            VictimReactTime = -1f;
            StandoffAxis = Vector2.UnitX;
            UsedThisRound = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(UsedThisRound);
            if (Stage == OkadaComboStage.None) return;
            w.Write(StageElapsed);
            w.Write(TargetId);
            w.Write(ExecStep);
            w.Write((byte)Outcome);
            w.Write(FlashDelay);
            w.Write(BluffsUsed);
            w.Write(BluffCooldown);
            w.Write(BluffSeq);
            w.Write(CasterEarlyFlinch);
            w.Write(CasterReactTime);
            w.Write(VictimReactTime);
            w.Write(StandoffAxis.X);
            w.Write(StandoffAxis.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ResetSnapshotState();
            byte raw = r.ReadByte();
            if (raw > (byte)OkadaComboStage.Executing) throw new InvalidDataException("Bad OkadaCombo stage.");
            Stage = (OkadaComboStage)raw;
            UsedThisRound = r.ReadBoolean();
            if (Stage == OkadaComboStage.None) return;
            StageElapsed = r.ReadSingle();
            TargetId = r.ReadInt32();
            ExecStep = r.ReadByte();
            byte outRaw = r.ReadByte();
            if (outRaw > (byte)StandoffDuelOutcome.VictimWon) throw new InvalidDataException("Bad OkadaCombo outcome.");
            Outcome = (StandoffDuelOutcome)outRaw;
            FlashDelay = r.ReadSingle();
            BluffsUsed = r.ReadByte();
            BluffCooldown = r.ReadSingle();
            BluffSeq = r.ReadInt32();
            CasterEarlyFlinch = r.ReadBoolean();
            CasterReactTime = r.ReadSingle();
            VictimReactTime = r.ReadSingle();
            StandoffAxis = OkadaCommon.ReadFiniteDir(r);
            if (!(StageElapsed >= 0f && StageElapsed <= 30f)
                || !(FlashDelay >= 0f && FlashDelay <= 20f)
                || !(BluffCooldown >= 0f && BluffCooldown <= 20f))
                throw new InvalidDataException("Bad OkadaCombo state.");
        }
    }
}
