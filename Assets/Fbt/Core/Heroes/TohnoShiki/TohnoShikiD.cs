using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum TohnoEvolution : byte
    {
        None = 0,
        Satsujinki = 1,
        PureNanaya = 2,
        TrueTohno = 3,
    }

    public enum TohnoMindState : byte
    {
        Neutral = 0,
        Balance = 1,
        TohnoDominant = 2,
        NanayaDominant = 3,
    }

    /// <summary>
    /// Tohno Shiki D (<c>tohno_shiki_d</c>): active instant stance toggle swapping Q/W/E/F/R/G between
    /// the Tohno skillset and the Nanaya skillset, driving:
    /// <list type="bullet">
    /// <item>Match-persistent Tohno/Nanaya personality stacks (0–100, +25 non-burnable Len floor).</item>
    /// <item>Stance-Cancel rhythm: pressing D within 0.28 s after landing a skill hit cancels recovery lock,
    /// steps toward aim, grants +2 stacks to the target stance, and in Balance triggers <see cref="TohnoResonanceModifier"/>.</item>
    /// <item>Personality states: Balance (stronger Stance-Cancel), Tohno Dominant (upgraded Mystic Eyes slice + post-G Anemia),
    /// Nanaya Dominant (faster Nanaya dashes, kill CD refund, post-kill bloodlust stance lock).</item>
    /// <item>Automatic match-permanent evolution at 100 stacks: 100 Tohno → Satsujinki (<c>tohno_saju.fbx</c>, keeps both stances
    /// and fast blindfold G); 100 Nanaya → Pure Nanaya (<c>qiye1.fbx</c>, disables Tohno stance, unlocks <see cref="NanayaF"/>
    /// and <see cref="PureNanayaCombo"/>, empowers Nanaya dashes and kill reset on <see cref="NanayaQ"/>);
    /// True Tohno (disables stance swap, moves Mystic Eyes to D, unlocks <see cref="SatsujinkiF"/> on F and <see cref="TrueTohnoCombo"/> on G,
    /// passively stores deferred Death-Line damage).</item>
    /// </list>
    /// </summary>
    public sealed class TohnoShikiD : Ability, IHeroKillListener, ISandboxPresetAbility, IQteTrialAbility, ICaptureZoneExcludedAbility
    {
        public const string Name = "tohno_shiki_d";
        public const int CueSwapToNanaya = 1;
        public const int CueSwapToTohno = 2;
        public const int CueEvolveSatsujinki = 3;
        public const int CueEvolvePureNanaya = 4;
        public const int CueStanceCancel = 5;
        public const int CueEvolveTrueTohno = 6;
        public const int CueQteEnter = 7;
        public const int CueQteSuccess = 8;
        public const int CueQteFail = 9;
        public const int CueDeferredPop = 10;
        public const int DefaultMaxStacks = 100;

        public int MaxStacks { get; private set; } = DefaultMaxStacks;
        public int SkillHitStacks { get; private set; } = 1;
        public int KillTohnoPenalty { get; private set; } = 15;
        public int KillNanayaGain { get; private set; } = 15;
        public int DeathNanayaPenalty { get; private set; } = 15;
        public float MysticEyesStackInterval { get; private set; } = 1.0f;
        public int LenMasterNanayaBonus { get; private set; } = 25;

        public float StanceCancelWindowDuration { get; private set; } = 0.28f;
        public float StanceCancelStep { get; private set; } = 130f;
        public float BalanceStanceCancelStep { get; private set; } = 175f;
        public float BalanceStanceCancelCooldown { get; private set; } = 0.25f;
        public int StanceCancelBonusStacks { get; private set; } = 2;
        public int BalanceMinStacks { get; private set; } = 20;
        public int BalanceMaxDiff { get; private set; } = 15;
        public int DominanceMinStacks { get; private set; } = 25;
        public int DominanceMinLead { get; private set; } = 20;
        public float BalanceResonanceDamagePct { get; private set; } = 12f;
        public float BalanceResonanceDuration { get; private set; } = 2.5f;
        public float TohnoAnemiaTriggerTime { get; private set; } = 6.0f;
        public float TohnoAnemiaDuration { get; private set; } = 2.0f;
        public float TohnoAnemiaSlowPct { get; private set; } = 20f;
        public float TohnoAnemiaDamageAmpPct { get; private set; } = 15f;
        public float NanayaDomDashSpeedPct { get; private set; } = 12f;
        public float PureNanayaDashSpeedPct { get; private set; } = 20f;
        public float NanayaDomKillCdRefundPct { get; private set; } = 40f;
        public float NanayaBloodlustLockDuration { get; private set; } = 3.5f;
        public int QteFailStackPenalty { get; private set; } = 25;
        public float DeferredStorePct { get; private set; } = 30f;
        public float DeferredPopHitRatio { get; private set; } = 0.60f;
        public float DeferredPopMinFrac { get; private set; } = 0.08f;
        public float DeferredSettleDelay { get; private set; } = 0.28f;
        public float DeferredDecayDelay { get; private set; } = 5.0f;
        public float DeferredDecayPctPerSec { get; private set; } = 6.0f;

        public bool NanayaStance { get; internal set; }
        public int TohnoStacks { get; internal set; }
        public int NanayaBaseStacks { get; internal set; }
        public float MysticEyesStackTimer { get; internal set; }
        public TohnoEvolution Evolution { get; internal set; }
        public float StanceCancelWindow { get; internal set; }
        public float BloodlustLockRemaining { get; internal set; }
        public float MysticEyesContinuousTime { get; internal set; }
        public bool AnemiaArmed { get; internal set; }
        public TohnoQteTrial QteTrial { get; } = new TohnoQteTrial();

        internal Ability[] NanayaSkills { get; set; }

        public static TohnoShikiD Of(Unit caster) => caster?.FindAbility<TohnoShikiD>();

        public static bool IsNanayaStance(Unit caster)
        {
            var d = Of(caster);
            return d != null && (d.NanayaStance || d.Evolution == TohnoEvolution.PureNanaya);
        }

        public static bool IsSatsujinki(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.Satsujinki;

        public static bool IsPureNanaya(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.PureNanaya;

        public static bool IsTrueTohno(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.TrueTohno;

        public static bool IsInQteTrial(Unit caster) => Of(caster)?.QteTrial.Active == true;

        public static bool HasMasterLen(Unit caster) => LenPassiveModifier.Of(caster) != null;

        public int NanayaFloor(Unit caster) => HasMasterLen(caster) ? Math.Clamp(LenMasterNanayaBonus, 0, MaxStacks) : 0;

        public int NanayaStacks(Unit caster)
        {
            int floor = NanayaFloor(caster);
            return Math.Clamp(NanayaBaseStacks + floor, floor, MaxStacks);
        }

        public TohnoMindState GetMindState(Unit caster)
        {
            if (Evolution == TohnoEvolution.PureNanaya)
                return TohnoMindState.NanayaDominant;

            int tohno = TohnoStacks;
            int nanaya = NanayaStacks(caster);

            if (Evolution == TohnoEvolution.TrueTohno)
                return TohnoMindState.TohnoDominant;

            if (Evolution == TohnoEvolution.Satsujinki)
            {
                if (tohno >= BalanceMinStacks && nanaya >= BalanceMinStacks && Math.Abs(tohno - nanaya) <= BalanceMaxDiff)
                    return TohnoMindState.Balance;
                return TohnoMindState.TohnoDominant;
            }

            if (tohno >= DominanceMinStacks && tohno >= nanaya + DominanceMinLead)
                return TohnoMindState.TohnoDominant;
            if (nanaya >= DominanceMinStacks && nanaya >= tohno + DominanceMinLead)
                return TohnoMindState.NanayaDominant;
            if (tohno >= BalanceMinStacks && nanaya >= BalanceMinStacks && Math.Abs(tohno - nanaya) <= BalanceMaxDiff)
                return TohnoMindState.Balance;
            return TohnoMindState.Neutral;
        }

        public static float NanayaDashSpeedMultiplier(Unit caster)
        {
            var d = Of(caster);
            if (d == null) return 1f;
            if (d.Evolution == TohnoEvolution.PureNanaya)
                return 1f + d.PureNanayaDashSpeedPct * 0.01f;
            if (d.GetMindState(caster) == TohnoMindState.NanayaDominant)
                return 1f + d.NanayaDomDashSpeedPct * 0.01f;
            return 1f;
        }

        public static TohnoShikiD FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            int maxStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "max_stacks", DefaultMaxStacks)), 1, 1000);
            return new TohnoShikiD
            {
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, Kv1.Float(values, "custom_cooldown", 0.5f)),
                MaxStacks = maxStacks,
                SkillHitStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "skill_hit_stacks", 1f)), 0, maxStacks),
                KillTohnoPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "kill_tohno_penalty", 15f)), 0, maxStacks),
                KillNanayaGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "kill_nanaya_gain", 15f)), 0, maxStacks),
                DeathNanayaPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "death_nanaya_penalty", 15f)), 0, maxStacks),
                MysticEyesStackInterval = Math.Max(0.1f, Kv1.Float(values, "mystic_eyes_stack_interval", 1.0f)),
                LenMasterNanayaBonus = Math.Clamp((int)MathF.Round(Kv1.Float(values, "len_master_nanaya_bonus", 25f)), 0, maxStacks),
                StanceCancelWindowDuration = Math.Clamp(Kv1.Float(values, "stance_cancel_window", 0.28f), 0.05f, 2f),
                StanceCancelStep = Math.Max(0f, Kv1.Float(values, "stance_cancel_step", 130f)),
                BalanceStanceCancelStep = Math.Max(0f, Kv1.Float(values, "balance_stance_cancel_step", 175f)),
                BalanceStanceCancelCooldown = Math.Max(0f, Kv1.Float(values, "balance_stance_cancel_cd", 0.25f)),
                StanceCancelBonusStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "stance_cancel_bonus_stacks", 2f)), 0, 20),
                BalanceMinStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "balance_min_stacks", 20f)), 0, maxStacks),
                BalanceMaxDiff = Math.Clamp((int)MathF.Round(Kv1.Float(values, "balance_max_diff", 15f)), 0, maxStacks),
                DominanceMinStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "dominance_min_stacks", 25f)), 1, maxStacks),
                DominanceMinLead = Math.Clamp((int)MathF.Round(Kv1.Float(values, "dominance_min_lead", 20f)), 1, maxStacks),
                BalanceResonanceDamagePct = Math.Max(0f, Kv1.Float(values, "balance_resonance_damage_pct", 12f)),
                BalanceResonanceDuration = Math.Max(0.2f, Kv1.Float(values, "balance_resonance_duration", 2.5f)),
                TohnoAnemiaTriggerTime = Math.Max(0.5f, Kv1.Float(values, "tohno_anemia_trigger_time", 6.0f)),
                TohnoAnemiaDuration = Math.Max(0.2f, Kv1.Float(values, "tohno_anemia_duration", 2.0f)),
                TohnoAnemiaSlowPct = Math.Clamp(Kv1.Float(values, "tohno_anemia_slow_pct", 20f), 0f, 80f),
                TohnoAnemiaDamageAmpPct = Math.Clamp(Kv1.Float(values, "tohno_anemia_damage_amp_pct", 15f), 0f, 100f),
                NanayaDomDashSpeedPct = Math.Clamp(Kv1.Float(values, "nanaya_dom_dash_speed_pct", 12f), 0f, 100f),
                PureNanayaDashSpeedPct = Math.Clamp(Kv1.Float(values, "pure_nanaya_dash_speed_pct", 20f), 0f, 100f),
                NanayaDomKillCdRefundPct = Math.Clamp(Kv1.Float(values, "nanaya_dom_kill_cd_refund_pct", 40f), 0f, 100f),
                NanayaBloodlustLockDuration = Math.Max(0f, Kv1.Float(values, "nanaya_bloodlust_lock_duration", 3.5f)),
                QteFailStackPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "qte_fail_stack_penalty", 25f)), 1, maxStacks),
                DeferredStorePct = Math.Clamp(Kv1.Float(values, "deferred_store_pct", 30f), 0f, 100f),
                DeferredPopHitRatio = Math.Clamp(Kv1.Float(values, "deferred_pop_hit_ratio", 0.60f), 0.05f, 2f),
                DeferredPopMinFrac = Math.Clamp(Kv1.Float(values, "deferred_pop_min_frac", 0.08f), 0.01f, 1f),
                DeferredSettleDelay = Math.Clamp(Kv1.Float(values, "deferred_settle_delay", 0.28f), 0f, 3f),
                DeferredDecayDelay = Math.Clamp(Kv1.Float(values, "deferred_decay_delay", 5.0f), 0.5f, 30f),
                DeferredDecayPctPerSec = Math.Clamp(Kv1.Float(values, "deferred_decay_pct_per_sec", 6.0f), 0.5f, 50f),
            };
        }

        public override bool IsInstantToggle => true;
        public override bool IsPassiveFor(Unit caster) => Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.TrueTohno;
        public override bool CanUseWhileStunned => true;
        public override bool UsableInBuyPhase => true;
        internal override bool BypassesOrderBuffer => Evolution != TohnoEvolution.TrueTohno;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool IsHiddenFromMapActive(Unit caster) => QteTrial.Active;
        internal override bool IsComboProtectedActive(Unit caster) => QteTrial.Active;
        internal override bool IsComboAnchoredActive(Unit caster) => QteTrial.Active;
        internal override bool BlocksActions(Unit caster) => QteTrial.Active;
        internal override bool BlocksOrder(Unit caster, Order order) => QteTrial.Active && order.Kind != OrderKind.QteInput;

        bool ICaptureZoneExcludedAbility.IsExcludedFromCaptureZone(Unit caster) => QteTrial.Active;

        bool IQteTrialAbility.IsQteTrialActive(Unit caster) => QteTrial.Active;

        bool IQteTrialAbility.TryGetQteTrialState(Unit caster, out QteTrialHudState state)
        {
            if (!QteTrial.Active)
            {
                state = default;
                return false;
            }
            state = QteTrial.BuildHudState(QteFailStackPenalty);
            return true;
        }

        bool IQteTrialAbility.TryHandleQteInput(Simulation sim, Unit caster, QteKey key)
        {
            if (sim == null || caster == null || !caster.IsAlive || !QteTrial.Active)
                return false;
            return QteTrial.TryHandleInput(key);
        }

        public override bool IsToggleOn(Unit caster) => NanayaStance || Evolution == TohnoEvolution.PureNanaya;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (StanceCancelWindow > 1e-4f && Evolution != TohnoEvolution.PureNanaya && Evolution != TohnoEvolution.TrueTohno)
            {
                remainingSeconds = StanceCancelWindow;
                return Math.Clamp(StanceCancelWindow / Math.Max(0.05f, StanceCancelWindowDuration), 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !caster.HasModifierActionBlocker
            && Evolution != TohnoEvolution.PureNanaya
            && Evolution != TohnoEvolution.TrueTohno
            && BloodlustLockRemaining <= 1e-5f
            && !IsStanceSwapLocked(caster)
            && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this))
            && IsReadyFor(sim, caster) && CanCast(sim, caster);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null)
            {
                state = default;
                return false;
            }
            state = new ResourceBarState(ResourceBarStyle.Tohno, TohnoStacks, 0f, MaxStacks, stepTick: 25f);
            return true;
        }

        public override bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null)
            {
                state = default;
                return false;
            }
            int floor = NanayaFloor(caster);
            state = new ResourceBarState(ResourceBarStyle.Nanaya, NanayaStacks(caster), 0f, MaxStacks, t1: floor, stepTick: 25f);
            return true;
        }

        internal void ModifyTohnoStacks(int delta)
        {
            if (delta == 0) return;
            TohnoStacks = Math.Clamp(TohnoStacks + delta, 0, MaxStacks);
        }

        internal void ModifyNanayaStacks(Unit caster, int delta)
        {
            if (delta == 0) return;
            int floor = NanayaFloor(caster);
            int cur = Math.Clamp(NanayaBaseStacks + floor, floor, MaxStacks);
            int next = Math.Clamp(cur + delta, floor, MaxStacks);
            NanayaBaseStacks = next - floor;
        }

        static bool IsAnyOwnSkillInFlight(Unit caster) =>
            TohnoShikiW.Of(caster)?.Active == true
            || (TohnoShikiE.Of(caster) is TohnoShikiE te && te.Phase != TohnoEPhase.None)
            || (TohnoShikiR.Of(caster) is TohnoShikiR tr && tr.Phase != TohnoRPhase.None)
            || (NanayaW.Of(caster) is NanayaW nw && nw.Phase != NanayaWPhase.None)
            || (NanayaE.Of(caster) is NanayaE ne && ne.Phase != NanayaEPhase.None)
            || (NanayaQ2.Of(caster) is NanayaQ2 nq2 && nq2.IsActive)
            || (NanayaE2.Of(caster) is NanayaE2 ne2 && ne2.IsActive)
            || (NanayaR.Of(caster) is NanayaR nr && nr.Phase != NanayaRPhase.None)
            || (NanayaF.Of(caster) is NanayaF nf && nf.IsActive)
            || TrueTohnoCombo.Of(caster)?.Active == true
            || PureNanayaCombo.Of(caster)?.Active == true;

        bool CanEnterQteTrial(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive)
                return false;
            if (Evolution != TohnoEvolution.None || QteTrial.Active)
                return false;
            if (sim.Rounds.Duel.IsPreFight || sim.Rounds.Duel.IsIntro || sim.IsBenchedInDuel(caster))
                return false;
            if (caster.IsHiddenFromMap || caster.IsComboProtected || caster.IsComboAnchored)
                return false;
            if (caster.IsStunned || caster.Knockback != null || caster.Dash != null || caster.Casting != null)
                return false;
            if (IsStanceSwapLocked(caster) || IsAnyOwnSkillInFlight(caster))
                return false;
            return true;
        }

        internal bool StartQteTrial(
            Simulation sim,
            Unit caster,
            TohnoEvolution targetEvolution,
            TohnoQteOpponent opponent = TohnoQteOpponent.EnemyNanaya,
            bool forceFromSandbox = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive
                || (targetEvolution == TohnoEvolution.None && !TohnoQteTrial.IsPureMovie(opponent)))
                return false;
            if (QteTrial.Active)
                return false;
            if (!forceFromSandbox && !CanEnterQteTrial(sim, caster))
                return false;

            if (forceFromSandbox)
            {
                if (caster.Casting != null)
                    sim.CancelCast(caster, startCooldown: false);
                if (caster.Dash != null)
                    sim.EndDash(caster, DashEnd.Interrupted);
                caster.Knockback = null;
                caster.LockRemaining = 0f;
                TohnoShikiE.Of(caster)?.CancelActive(sim, caster);
                NanayaW.Of(caster)?.CancelActive(sim, caster);
                NanayaE.Of(caster)?.CancelActive(sim, caster);
                NanayaR.Of(caster)?.CancelActive(sim, caster);
                NanayaCombo.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoCombo.Of(caster)?.CancelActive(sim, caster);
                PureNanayaCombo.Of(caster)?.CancelActive(sim, caster);
                NanayaF.Of(caster)?.CancelActive(sim, caster);
                SatsujinkiF.Of(caster)?.CancelActive(sim, caster);
            }

            if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo combo && TohnoShikiCombo.IsActive(caster))
                combo.PutGlassesOn(sim, caster, startCooldown: false, triggerAnemia: false);

            TohnoShikiW.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiR.Of(caster)?.CancelActive(sim, caster);

            caster.ClearPendingItem();
            caster.ClearPendingCast();
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearBufferedOrders();
            StanceCancelWindow = 0f;

            QteTrial.Start(targetEvolution, opponent, caster.Position, caster.Facing);
            EmitSelfCue(sim, caster, CueQteEnter);
            return true;
        }

        internal void CompleteEvolution(Simulation sim, Unit caster, TohnoEvolution evo)
        {
            if (sim == null || !sim.IsAuthority || caster == null || evo == TohnoEvolution.None)
                return;

            Evolution = evo;
            BloodlustLockRemaining = 0f;

            if (evo == TohnoEvolution.Satsujinki)
            {
                EmitSelfCue(sim, caster, CueEvolveSatsujinki);
                return;
            }

            if (evo == TohnoEvolution.PureNanaya)
            {
                NanayaStance = true;
                StanceCancelWindow = 0f;
                AnemiaArmed = false;
                MysticEyesContinuousTime = 0f;

                if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo combo && TohnoShikiCombo.IsActive(caster))
                    combo.PutGlassesOn(sim, caster, startCooldown: false, triggerAnemia: false);

                NanayaCombo.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoCombo.Of(caster)?.CancelActive(sim, caster);

                if (caster.Casting is TohnoShikiQ || caster.Casting is TohnoShikiW
                    || caster.Casting is TohnoShikiE || caster.Casting is TohnoShikiR
                    || caster.Casting is TohnoShikiCombo || caster.Casting is NanayaCombo
                    || caster.Casting is TrueTohnoCombo)
                {
                    sim.CancelCast(caster, startCooldown: false);
                }

                EmitSelfCue(sim, caster, CueEvolvePureNanaya);
                return;
            }

            if (evo == TohnoEvolution.TrueTohno)
            {
                NanayaStance = false;
                StanceCancelWindow = 0f;
                AnemiaArmed = false;
                MysticEyesContinuousTime = 0f;

                NanayaW.Of(caster)?.CancelActive(sim, caster);
                NanayaE.Of(caster)?.CancelActive(sim, caster);
                NanayaR.Of(caster)?.CancelActive(sim, caster);
                NanayaF.Of(caster)?.CancelActive(sim, caster);
                NanayaQ2.Of(caster)?.CancelActive(sim, caster);
                NanayaE2.Of(caster)?.CancelActive(sim, caster);
                NanayaCombo.Of(caster)?.CancelActive(sim, caster);
                PureNanayaCombo.Of(caster)?.CancelActive(sim, caster);

                if (caster.Casting is NanayaQ || caster.Casting is NanayaW || caster.Casting is NanayaE
                    || caster.Casting is NanayaR || caster.Casting is NanayaF || caster.Casting is NanayaQ2
                    || caster.Casting is NanayaE2 || caster.Casting is NanayaCombo
                    || caster.Casting is PureNanayaCombo)
                {
                    sim.CancelCast(caster, startCooldown: false);
                }

                EmitSelfCue(sim, caster, CueEvolveTrueTohno);
            }
        }

        public static TohnoQteOpponent ResolveQteOpponent(TohnoEvolution target) => target switch
        {
            TohnoEvolution.PureNanaya => TohnoQteOpponent.EnemyNanaya,
            TohnoEvolution.TrueTohno => TohnoQteOpponent.EnemyTohno,
            TohnoEvolution.Satsujinki => TohnoQteOpponent.EnemyBoth,
            _ => TohnoQteOpponent.EnemyNanaya,
        };

        internal void CheckAutoEvolution(Simulation sim, Unit caster)
        {
            if (!CanEnterQteTrial(sim, caster))
                return;

            if (TohnoStacks >= MaxStacks)
            {
                StartQteTrial(sim, caster, TohnoEvolution.Satsujinki, ResolveQteOpponent(TohnoEvolution.Satsujinki));
                return;
            }

            if (NanayaStacks(caster) >= MaxStacks)
            {
                StartQteTrial(sim, caster, TohnoEvolution.PureNanaya, ResolveQteOpponent(TohnoEvolution.PureNanaya));
            }
        }

        internal void ArmStanceCancel(Unit caster)
        {
            if (caster == null || !caster.IsAlive || Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.TrueTohno)
                return;
            StanceCancelWindow = StanceCancelWindowDuration;
        }

        internal static void OnTrueTohnoSkillDamage(Simulation sim, Unit caster, Unit target, Ability sourceAbility, float dealt)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !(dealt > 0f))
                return;
            if (!IsTrueTohno(caster) || caster.ArePassivesDisabled)
                return;
            if (target == caster || target.Team == caster.Team || target.Kind != UnitKind.Hero)
                return;

            var d = Of(caster);
            if (d == null) return;

            bool isTrigger = (sourceAbility is TohnoShikiR) || TohnoShikiCombo.IsActive(caster);

            // Step 1: Gradual detonation of previously stored deferred wounds when hit by R or under Mystic Eyes.
            if (isTrigger && target.IsAlive)
            {
                var existing = TohnoDeferredDamageModifier.Of(target, caster);
                if (existing != null && existing.StoredDamage > 0.5f)
                {
                    float chunk = MathF.Min(existing.StoredDamage,
                        MathF.Max(dealt * d.DeferredPopHitRatio, existing.PeakDamage * d.DeferredPopMinFrac));
                    if (existing.StoredDamage - chunk < 1.0f)
                        chunk = existing.StoredDamage;
                    existing.StoredDamage = Math.Max(0f, existing.StoredDamage - chunk);

                    using (sim.BeginAbilityDamageScope(caster, d))
                        sim.ApplyStoredDamage(caster, target, chunk, isDirect: false, breaksInvisibility: false);

                    d.EmitCue(sim, caster, CueDeferredPop, target.Position);

                    if (existing.TotalDeferredDamage <= 0.5f)
                        target.modifiers.Remove(existing);
                }
            }

            // Step 2: Store a share of this skill hit's dealt damage as deferred Death-Line wounds.
            if (!target.IsAlive || d.DeferredStorePct <= 0f)
                return;

            float add = dealt * (d.DeferredStorePct * 0.01f);
            if (add <= 0.05f)
                return;

            var mod = TohnoDeferredDamageModifier.Of(target, caster)
                ?? sim.ApplyModifier<TohnoDeferredDamageModifier>(target, caster, 9999f);
            if (mod == null)
                return;

            mod.SettleDelay = d.DeferredSettleDelay;
            mod.DecayDelay = d.DeferredDecayDelay;
            mod.DecayPctPerSec = d.DeferredDecayPctPerSec;
            mod.DecayDelayRemaining = d.DeferredDecayDelay;

            if (isTrigger && d.DeferredSettleDelay > 1e-4f)
            {
                // Hold freshly generated wounds briefly while an R/Eyes flurry drains previously stored wounds.
                mod.PendingDamage += add;
                mod.SettleRemaining = d.DeferredSettleDelay;
            }
            else
            {
                mod.StoredDamage += add;
            }
            mod.PeakDamage = Math.Max(mod.PeakDamage, mod.TotalDeferredDamage);
        }

        internal static void EmitDeferredPopCue(Simulation sim, Unit caster, Vector2 pos)
        {
            var d = Of(caster);
            d?.EmitCue(sim, caster, CueDeferredPop, pos);
        }

        internal static void RecordTohnoSkillHit(Simulation sim, Unit caster, Unit target, int preTohnoStacks = -1, bool killedByHit = false, int bonusStacks = 0)
        {
            if (sim == null || caster == null || target == null
                || target == caster || target.Team == caster.Team || target.Kind == UnitKind.Ward)
                return;
            var d = Of(caster);
            if (d == null) return;
            d.ArmStanceCancel(caster);
            if (!sim.IsAuthority) return;
            int gain = d.SkillHitStacks + Math.Max(0, bonusStacks);
            if (gain <= 0) return;
            if (killedByHit && preTohnoStacks >= 0 && Simulation.IsRoundHero(target))
            {
                int afterHit = Math.Min(d.MaxStacks, preTohnoStacks + gain);
                d.TohnoStacks = Math.Clamp(afterHit - d.KillTohnoPenalty, 0, d.MaxStacks);
            }
            else
            {
                d.ModifyTohnoStacks(gain);
            }
            d.CheckAutoEvolution(sim, caster);
        }

        internal static void RecordNanayaSkillHit(Simulation sim, Unit caster, Unit target, int bonusStacks = 0)
        {
            if (sim == null || caster == null || target == null
                || target == caster || target.Team == caster.Team || target.Kind == UnitKind.Ward)
                return;
            var d = Of(caster);
            if (d == null) return;
            d.ArmStanceCancel(caster);
            if (!sim.IsAuthority) return;
            int gain = d.SkillHitStacks + Math.Max(0, bonusStacks);
            if (gain <= 0) return;
            d.ModifyNanayaStacks(caster, gain);
            d.CheckAutoEvolution(sim, caster);
        }

        internal static void GrantBonusTohnoStacks(Simulation sim, Unit caster, int amount)
        {
            if (sim == null || !sim.IsAuthority || caster == null || amount <= 0) return;
            var d = Of(caster);
            if (d == null) return;
            d.ModifyTohnoStacks(amount);
            d.CheckAutoEvolution(sim, caster);
        }

        internal void OnMysticEyesEnded(Simulation sim, Unit caster, bool triggerAnemia)
        {
            MysticEyesStackTimer = 0f;
            bool shouldTrigger = triggerAnemia && AnemiaArmed && caster != null && caster.IsAlive
                && Evolution != TohnoEvolution.PureNanaya && Evolution != TohnoEvolution.TrueTohno;
            MysticEyesContinuousTime = 0f;
            AnemiaArmed = false;

            if (shouldTrigger && sim != null && sim.IsAuthority && TohnoAnemiaDuration > 0f)
            {
                var anemia = sim.ApplyModifier<TohnoAnemiaModifier>(caster, caster, TohnoAnemiaDuration);
                if (anemia != null)
                {
                    anemia.MoveSpeedSlowPct = TohnoAnemiaSlowPct;
                    anemia.IncomingDamageAmpPct = TohnoAnemiaDamageAmpPct;
                    anemia.TotalDuration = TohnoAnemiaDuration;
                }
            }
        }

        static bool IsStanceSwapLocked(Unit caster) =>
            (Of(caster)?.QteTrial.Active == true)
            || NanayaCombo.Of(caster)?.Active == true
            || TrueTohnoCombo.Of(caster)?.Active == true
            || PureNanayaCombo.Of(caster)?.Active == true
            || caster.Casting is TohnoShikiCombo
            || caster.Casting is NanayaCombo
            || caster.Casting is TrueTohnoCombo
            || caster.Casting is PureNanayaCombo
            || (NanayaF.Of(caster) is NanayaF nf && nf.IsActive)
            || (SatsujinkiF.Of(caster) is SatsujinkiF sf && sf.Phase != SatsujinkiFPhase.None);

        internal bool Toggle(Simulation sim, Unit caster, CastTarget target = default)
        {
            if (caster == null || !caster.IsAlive || caster.HasModifierActionBlocker)
                return false;
            if (Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.TrueTohno || BloodlustLockRemaining > 1e-5f)
                return false;
            if (IsStanceSwapLocked(caster))
                return false;
            if (!IsReadyFor(sim, caster) || !CanCast(sim, caster))
                return false;

            var mindBefore = GetMindState(caster);
            bool didCancel = StanceCancelWindow > 1e-4f && !caster.IsStunned;

            NanayaStance = !NanayaStance;

            if (didCancel)
            {
                StanceCancelWindow = 0f;
                caster.LockRemaining = 0f;

                if (TohnoShikiW.Of(caster) is TohnoShikiW tw && tw.Active && tw.SlashesDone >= 3)
                    tw.CancelActive(sim, caster);
                if (TohnoShikiR.Of(caster) is TohnoShikiR tr && tr.Phase == TohnoRPhase.MissRecovery)
                    tr.CancelActive(sim, caster);

                float stepDist = mindBefore == TohnoMindState.Balance ? BalanceStanceCancelStep : StanceCancelStep;
                if (stepDist > 0f && !caster.IsRooted && caster.Dash == null && caster.Knockback == null && sim != null)
                {
                    var dir = target.Point != default && Vector2.DistanceSquared(caster.Position, target.Point) > 1e-2f
                        ? Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _)
                        : Simulation.SafeForward(caster);
                    var prev = caster.Position;
                    var desired = prev + dir * stepDist;
                    Vector2 landed;
                    if (sim.Nav != null && sim.Nav.IsLoaded)
                    {
                        landed = sim.Nav.TraceDashSegment(prev, desired, out var safe) ? desired : safe;
                        if (!sim.Nav.IsWalkablePoint(landed.X, landed.Y))
                            landed = sim.Nav.SettleDashPosition(landed, prev);
                    }
                    else
                    {
                        landed = sim.ClampBlink(prev, desired);
                    }
                    caster.Position = landed;
                    Simulation.Face(caster, dir, instant: true);
                    sim.RecordBlink(caster, prev);
                }

                if (sim != null && sim.IsAuthority)
                {
                    if (StanceCancelBonusStacks > 0)
                    {
                        if (NanayaStance) ModifyNanayaStacks(caster, StanceCancelBonusStacks);
                        else ModifyTohnoStacks(StanceCancelBonusStacks);
                        CheckAutoEvolution(sim, caster);
                    }
                    if (mindBefore == TohnoMindState.Balance && BalanceResonanceDamagePct > 0f)
                    {
                        var res = sim.ApplyModifier<TohnoResonanceModifier>(caster, caster, BalanceResonanceDuration);
                        if (res != null)
                        {
                            res.OutgoingDamagePct = BalanceResonanceDamagePct;
                            res.TotalDuration = BalanceResonanceDuration;
                        }
                    }
                }

                if (mindBefore == TohnoMindState.Balance)
                    CooldownRemaining = sim != null && sim.Wtf ? 0f : BalanceStanceCancelCooldown * caster.CooldownMultiplier;
                else
                    ApplyCompleteCooldown(sim, caster);

                EmitSelfCue(sim, caster, CueStanceCancel);
            }
            else
            {
                ApplyCompleteCooldown(sim, caster);
            }

            EmitSelfCue(sim, caster, NanayaStance ? CueSwapToNanaya : CueSwapToTohno);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Toggle(sim, caster, target);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Toggle(sim, caster, target);
            return true;
        }

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (slot == null) return null;

            if (Evolution == TohnoEvolution.TrueTohno)
            {
                if (slot == this) return TohnoShikiCombo.Of(caster);
                if (slot is TohnoShikiCombo) return TrueTohnoCombo.Of(caster);
                return null;
            }

            if (NanayaF.Of(caster) is NanayaF nf && nf.OverridePlanningSlot(slot) is Ability planSlot)
                return planSlot;

            if (NanayaW.Of(caster) is NanayaW nw && nw.OverridePostWSlot(caster, slot) is Ability postWSlot)
                return postWSlot;

            bool nanaya = NanayaStance || Evolution == TohnoEvolution.PureNanaya;
            if (nanaya)
            {
                if (Evolution == TohnoEvolution.PureNanaya && slot is TohnoShikiCombo)
                    return PureNanayaCombo.Of(caster);
                if (NanayaSkills == null) return null;
                for (int i = 0; i < NanayaSkills.Length; i++)
                {
                    var skill = NanayaSkills[i];
                    if (skill != null && skill.CastFrom == slot)
                    {
                        if (skill is NanayaF && Evolution != TohnoEvolution.PureNanaya)
                            return null;
                        return skill;
                    }
                }
                return null;
            }

            return null;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (QteTrial.Active)
            {
                if (caster == null || !caster.IsAlive)
                {
                    QteTrial.Reset();
                    return;
                }
                if (sim != null && (sim.Rounds.Duel.IsPreFight || sim.Rounds.Duel.IsIntro || sim.IsBenchedInDuel(caster)))
                {
                    QteTrial.Reset();
                    return;
                }

                if (QteTrial.Step(dt, out var outcome))
                {
                    var targetEvo = QteTrial.TargetEvolution;
                    var retPos = QteTrial.ReturnPosition;
                    var retFace = QteTrial.ReturnFacing;
                    QteTrial.Reset();

                    caster.Position = sim != null ? sim.SettleOnNav(retPos) : retPos;
                    Simulation.Face(caster, retFace, instant: true);
                    caster.ClearPendingItem();
                    caster.ClearPendingCast();
                    caster.MoveTarget = null;
                    caster.AttackWardId = -1;
                    caster.AttackSwingRemaining = 0f;
                    caster.ClearBufferedOrders();

                    if (sim != null && sim.IsAuthority)
                    {
                        if (outcome == QteTrialOutcome.Victory)
                        {
                            if (targetEvo != TohnoEvolution.None)
                            {
                                CompleteEvolution(sim, caster, targetEvo);
                                EmitSelfCue(sim, caster, CueQteSuccess);
                            }
                        }
                        else if (outcome == QteTrialOutcome.Failure)
                        {
                            if (targetEvo == TohnoEvolution.PureNanaya)
                            {
                                ModifyNanayaStacks(caster, -QteFailStackPenalty);
                            }
                            else if (targetEvo == TohnoEvolution.Satsujinki)
                            {
                                ModifyTohnoStacks(-QteFailStackPenalty);
                            }
                            else if (targetEvo == TohnoEvolution.TrueTohno)
                            {
                                ModifyTohnoStacks(-QteFailStackPenalty);
                                ModifyNanayaStacks(caster, -QteFailStackPenalty);
                            }
                            EmitSelfCue(sim, caster, CueQteFail);
                        }
                    }
                }
                return;
            }

            if (StanceCancelWindow > 0f)
                StanceCancelWindow = Math.Max(0f, StanceCancelWindow - dt);

            if (BloodlustLockRemaining > 0f)
                BloodlustLockRemaining = Math.Max(0f, BloodlustLockRemaining - dt);

            if (Evolution == TohnoEvolution.PureNanaya && !NanayaStance)
                NanayaStance = true;
            else if (Evolution == TohnoEvolution.TrueTohno && NanayaStance)
                NanayaStance = false;

            if (caster != null && caster.IsAlive && TohnoShikiCombo.IsActive(caster) && MysticEyesStackInterval > 0.01f)
            {
                MysticEyesStackTimer += dt;
                while (MysticEyesStackTimer + 1e-5f >= MysticEyesStackInterval)
                {
                    MysticEyesStackTimer = Math.Max(0f, MysticEyesStackTimer - MysticEyesStackInterval);
                    if (sim != null && sim.IsAuthority)
                    {
                        ModifyTohnoStacks(1);
                        CheckAutoEvolution(sim, caster);
                    }
                }

                if (GetMindState(caster) == TohnoMindState.TohnoDominant
                    && Evolution != TohnoEvolution.Satsujinki && Evolution != TohnoEvolution.TrueTohno)
                {
                    MysticEyesContinuousTime += dt;
                    if (MysticEyesContinuousTime >= TohnoAnemiaTriggerTime - 1e-5f)
                        AnemiaArmed = true;
                }
            }
            else if (MysticEyesStackTimer != 0f || MysticEyesContinuousTime != 0f)
            {
                MysticEyesStackTimer = 0f;
                MysticEyesContinuousTime = 0f;
            }

            if (sim != null && sim.IsAuthority && caster != null && Evolution == TohnoEvolution.None)
                CheckAutoEvolution(sim, caster);
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (killer != owner || victim == owner || victim.Team == owner.Team) return;

            ModifyTohnoStacks(-KillTohnoPenalty);
            ModifyNanayaStacks(owner, KillNanayaGain);
            CheckAutoEvolution(sim, owner);

            if (Evolution == TohnoEvolution.PureNanaya)
            {
                if (NanayaQ.Of(owner) is NanayaQ nq) nq.CooldownRemaining = 0f;
                return;
            }

            if (GetMindState(owner) == TohnoMindState.NanayaDominant)
            {
                float keepFactor = Math.Clamp(1f - NanayaDomKillCdRefundPct * 0.01f, 0f, 1f);
                if (NanayaQ.Of(owner) is NanayaQ nq) nq.CooldownRemaining *= keepFactor;
                if (NanayaW.Of(owner) is NanayaW nw) nw.CooldownRemaining *= keepFactor;
                if (NanayaE.Of(owner) is NanayaE ne) ne.CooldownRemaining *= keepFactor;
                if (NanayaF.Of(owner) is NanayaF nf) nf.CooldownRemaining *= keepFactor;

                if (NanayaBloodlustLockDuration > 0f && owner.IsAlive && !IsStanceSwapLocked(owner))
                {
                    bool wasTohno = !NanayaStance;
                    NanayaStance = true;
                    BloodlustLockRemaining = Math.Max(BloodlustLockRemaining, NanayaBloodlustLockDuration);
                    if (wasTohno)
                        EmitSelfCue(sim, owner, CueSwapToNanaya);
                }
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            QteTrial.Reset();
            NanayaStance = Evolution == TohnoEvolution.PureNanaya;
            MysticEyesStackTimer = 0f;
            MysticEyesContinuousTime = 0f;
            AnemiaArmed = false;
            StanceCancelWindow = 0f;
            BloodlustLockRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            QteTrial.Reset();
            NanayaStance = Evolution == TohnoEvolution.PureNanaya;
            MysticEyesStackTimer = 0f;
            MysticEyesContinuousTime = 0f;
            AnemiaArmed = false;
            StanceCancelWindow = 0f;
            BloodlustLockRemaining = 0f;
            if (sim != null && sim.IsAuthority && caster != null)
                ModifyNanayaStacks(caster, -DeathNanayaPenalty);
        }

        internal static Vector2 StepHorizontallySafe(Simulation sim, Vector2 from, Vector2 desired)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.TraceDashSegment(from, desired, out var safe) ? desired : safe;
            return sim.ClampBlink(from, desired);
        }

        internal static Vector2 SettleLanding(Simulation sim, Vector2 pos, Vector2 fallback)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
                return sim.Nav.IsWalkablePoint(pos.X, pos.Y)
                    ? pos
                    : sim.Nav.SettleDashPosition(pos, fallback);
            return sim.SettleOnNav(pos);
        }

        void EmitSelfCue(Simulation sim, Unit caster, int cueId)
        {
            if (caster != null) EmitCue(sim, caster, cueId, caster.Position);
        }

        internal override bool HasSnapshotState =>
            NanayaStance || TohnoStacks != 0 || NanayaBaseStacks != 0 || MysticEyesStackTimer != 0f
            || Evolution != TohnoEvolution.None || StanceCancelWindow != 0f
            || BloodlustLockRemaining != 0f || MysticEyesContinuousTime != 0f || AnemiaArmed
            || QteTrial.Active;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(NanayaStance);
            w.Write(TohnoStacks);
            w.Write(NanayaBaseStacks);
            w.Write(MysticEyesStackTimer);
            w.Write((byte)Evolution);
            w.Write(StanceCancelWindow);
            w.Write(BloodlustLockRemaining);
            w.Write(MysticEyesContinuousTime);
            w.Write(AnemiaArmed);
            QteTrial.Write(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool stance = r.ReadBoolean();
            int tohno = r.ReadInt32();
            int nanayaBase = r.ReadInt32();
            float timer = r.ReadSingle();
            byte evoRaw = r.ReadByte();
            float cancelWin = r.ReadSingle();
            float lockRem = r.ReadSingle();
            float contTime = r.ReadSingle();
            bool anemiaArmed = r.ReadBoolean();
            if (tohno < 0 || tohno > MaxStacks
                || nanayaBase < 0 || nanayaBase > MaxStacks
                || !float.IsFinite(timer) || timer < 0f || timer > 10f
                || evoRaw > (byte)TohnoEvolution.TrueTohno
                || !float.IsFinite(cancelWin) || cancelWin < 0f || cancelWin > 10f
                || !float.IsFinite(lockRem) || lockRem < 0f || lockRem > 30f
                || !float.IsFinite(contTime) || contTime < 0f || contTime > 3600f)
                throw new InvalidDataException("Bad TohnoShikiD state.");
            NanayaStance = stance;
            TohnoStacks = tohno;
            NanayaBaseStacks = nanayaBase;
            MysticEyesStackTimer = timer;
            Evolution = (TohnoEvolution)evoRaw;
            StanceCancelWindow = cancelWin;
            BloodlustLockRemaining = lockRem;
            MysticEyesContinuousTime = contTime;
            AnemiaArmed = anemiaArmed;
            QteTrial.Read(r);
        }

        internal override void ResetSnapshotState()
        {
            NanayaStance = false;
            TohnoStacks = 0;
            NanayaBaseStacks = 0;
            MysticEyesStackTimer = 0f;
            Evolution = TohnoEvolution.None;
            StanceCancelWindow = 0f;
            BloodlustLockRemaining = 0f;
            MysticEyesContinuousTime = 0f;
            AnemiaArmed = false;
            QteTrial.Reset();
        }

        string ISandboxPresetAbility.SandboxSectionTitle => "ТОНО / НАНАЯ — СТАКИ, QTE И ЭВОЛЮЦИЯ";

        int ISandboxPresetAbility.GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets)
        {
            if (caster == null || presets.Length < 13) return 0;
            var mind = GetMindState(caster);
            presets[0] = new SandboxPresetInfo("Сброс 0/0", "Сбросить стаки, эволюцию, QTE и потерю обзора G", Evolution == TohnoEvolution.None && TohnoStacks == 0 && NanayaBaseStacks == 0 && !QteTrial.Active);
            presets[1] = new SandboxPresetInfo("+25 Тоно", "Добавить +25 зарядов Тоно (на 100 — QTE-арена Сацудзинки)");
            presets[2] = new SandboxPresetInfo("+25 Наная", "Добавить +25 зарядов Нанаи (на 100 — QTE-арена Чистого Нанаи)");
            presets[3] = new SandboxPresetInfo("Баланс 30/30", "Выставить Равновесие (30 Тоно / 30 Наная)", Evolution == TohnoEvolution.None && mind == TohnoMindState.Balance);
            presets[4] = new SandboxPresetInfo("Тоно 60/10", "Выставить Перекос Тоно (60 / 10)", Evolution == TohnoEvolution.None && mind == TohnoMindState.TohnoDominant);
            presets[5] = new SandboxPresetInfo("Наная 10/60", "Выставить Кровь Нанаи (10 / 60)", Evolution == TohnoEvolution.None && mind == TohnoMindState.NanayaDominant);
            presets[6] = new SandboxPresetInfo("Сацудзинки", "Мгновенная эволюция в Сацудзинки (100 Тоно, обе стойки, быстрые глаза, без QTE)", Evolution == TohnoEvolution.Satsujinki);
            presets[7] = new SandboxPresetInfo("Чистый Наная", "Мгновенная эволюция в Чистого Нанаю (100 Нанаи, F — Сэнса, G — контр Кёкся · Наная)", Evolution == TohnoEvolution.PureNanaya);
            presets[8] = new SandboxPresetInfo("Истинный Тоно", "Мгновенная эволюция в Истинного Тоно (D — Глаза, F — Разлом Смерти, G — Смертельный выпад)", Evolution == TohnoEvolution.TrueTohno);
            presets[9] = new SandboxPresetInfo("QTE: Тоно vs Наная", "Запустить QTE-битву Тоно против Нанаи (12 актов + финал G2)", QteTrial.Active && QteTrial.TargetEvolution == TohnoEvolution.PureNanaya);
            presets[10] = new SandboxPresetInfo("QTE: Сацу", "Запустить QTE-арену Сацудзинки (бой 1 против 2: Наная и Тоно)", QteTrial.Active && QteTrial.TargetEvolution == TohnoEvolution.Satsujinki);
            presets[11] = new SandboxPresetInfo("QTE: Наная vs Тоно", "Запустить QTE-битву Нанаи против Тоно (12 актов + интерактивная G4)", QteTrial.Active && QteTrial.TargetEvolution == TohnoEvolution.TrueTohno);
            presets[12] = new SandboxPresetInfo("Мувик: Тоно vs Наная", "Запустить чистый мувик без QTE: попытка G Нанаи → перехват ножа Тоно → Last Arc (MBTL)", QteTrial.Active && QteTrial.Opponent == TohnoQteOpponent.TohnoLastArcMovie);
            return 13;
        }

        void ISandboxPresetAbility.ApplySandboxPreset(Simulation sim, Unit caster, int presetIndex)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var combo = TohnoShikiCombo.Of(caster);

            switch (presetIndex)
            {
                case 0: // Reset 0/0
                    if (combo != null)
                    {
                        combo.PutGlassesOn(sim, caster, startCooldown: false, triggerAnemia: false);
                        combo.ResetSnapshotState();
                    }
                    if (TrueTohnoCombo.Of(caster) is TrueTohnoCombo ttg)
                    {
                        ttg.CancelActive(sim, caster);
                        ttg.ResetSnapshotState();
                    }
                    if (PureNanayaCombo.Of(caster) is PureNanayaCombo png)
                    {
                        png.CancelActive(sim, caster);
                        png.ResetSnapshotState();
                    }
                    ResetSnapshotState();
                    NanayaF.Of(caster)?.CancelActive(sim, caster);
                    caster.modifiers.RemoveAll(m => m is TohnoMysticEyesModifier || m is TohnoAnemiaModifier || m is TohnoResonanceModifier);
                    for (int i = 0; i < sim.Units.Count; i++)
                        sim.Units[i].modifiers.RemoveAll(m => m is TohnoDeferredDamageModifier dm && (dm.Caster == null || dm.Caster == caster));
                    break;

                case 1: // +25 Tohno
                    ModifyTohnoStacks(25);
                    CheckAutoEvolution(sim, caster);
                    break;

                case 2: // +25 Nanaya
                    ModifyNanayaStacks(caster, 25);
                    CheckAutoEvolution(sim, caster);
                    break;

                case 3: // Balance 30/30
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    BloodlustLockRemaining = 0f;
                    TohnoStacks = 30;
                    NanayaBaseStacks = Math.Max(0, 30 - NanayaFloor(caster));
                    break;

                case 4: // Tohno 60/10
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    BloodlustLockRemaining = 0f;
                    NanayaStance = false;
                    TohnoStacks = 60;
                    NanayaBaseStacks = Math.Max(0, 10 - NanayaFloor(caster));
                    break;

                case 5: // Nanaya 10/60
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    BloodlustLockRemaining = 0f;
                    TohnoStacks = 10;
                    NanayaBaseStacks = Math.Max(0, 60 - NanayaFloor(caster));
                    break;

                case 6: // Satsujinki (100 Tohno, instant)
                    QteTrial.Reset();
                    NanayaStance = false;
                    TohnoStacks = MaxStacks;
                    CompleteEvolution(sim, caster, TohnoEvolution.Satsujinki);
                    break;

                case 7: // Pure Nanaya (100 Nanaya, instant)
                    QteTrial.Reset();
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya);
                    break;

                case 8: // True Tohno (instant)
                    QteTrial.Reset();
                    NanayaStance = false;
                    TohnoStacks = MaxStacks;
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    CompleteEvolution(sim, caster, TohnoEvolution.TrueTohno);
                    break;

                case 9: // QTE: Pure Nanaya vs Enemy Nanaya (7-beat + Clash duel of two selves)
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    StartQteTrial(sim, caster, TohnoEvolution.PureNanaya, ResolveQteOpponent(TohnoEvolution.PureNanaya), forceFromSandbox: true);
                    break;

                case 10: // QTE: Satsujinki vs Both (Nanaya & Tohno 2v1)
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoStacks = MaxStacks;
                    StartQteTrial(sim, caster, TohnoEvolution.Satsujinki, ResolveQteOpponent(TohnoEvolution.Satsujinki), forceFromSandbox: true);
                    break;

                case 11: // QTE: True Tohno vs Enemy Tohno
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoStacks = MaxStacks;
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    StartQteTrial(sim, caster, TohnoEvolution.TrueTohno, ResolveQteOpponent(TohnoEvolution.TrueTohno), forceFromSandbox: true);
                    break;

                case 12: // Pure non-QTE cinematic movie: Base Tohno vs Nanaya (PureNanaya G intercept -> MBTL Last Arc)
                    QteTrial.Reset();
                    StartQteTrial(sim, caster, TohnoEvolution.None, TohnoQteOpponent.TohnoLastArcMovie, forceFromSandbox: true);
                    break;
            }
        }
    }
}
