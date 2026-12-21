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

    /// <summary>
    /// Tohno Shiki D (<c>tohno_shiki_d</c>): active instant stance toggle swapping Q/W/E/R between
    /// the Tohno skillset and the Nanaya skillset (Mystic Eyes live on F in both base stances), driving:
    /// <list type="bullet">
    /// <item>Match-persistent Tohno/Nanaya personality stacks (0–100, +25 non-burnable Len floor).</item>
    /// <item>Instant match-permanent evolution when one side leads by at least <see cref="EvolutionStackDiff"/> (30) points,
    /// or automatically at the start of round <see cref="AutoEvolutionRound"/> (6) in favor of whichever side has more points
    /// (current stance breaks exact ties): True Tohno disables stance swap, moves upgraded Mystic Eyes to D, unlocks
    /// <see cref="SatsujinkiF"/> on F and <see cref="TrueTohnoCombo"/> on G, and passively stores 50% deferred Death-Line damage;
    /// Pure Nanaya (<c>qiye1.fbx</c>) disables Tohno stance, unlocks <see cref="NanayaF"/> on F and <see cref="PureNanayaCombo"/> on G,
    /// empowers Nanaya dashes and kill reset on <see cref="NanayaQ"/>.</item>
    /// </list>
    /// </summary>
    public sealed class TohnoShikiD : Ability, IPassiveStatsAbility, IHeroKillListener, ISandboxPresetAbility, IQteTrialAbility, ICaptureZoneExcludedAbility, ILocalIllusionAbility, ICastAndItemObserver, IVoidTrialAbility
    {
        public const string Name = "tohno_shiki_d";
        public const int CueSwapToNanaya = 1;
        public const int CueSwapToTohno = 2;
        public const int CueEvolveSatsujinki = 3;
        public const int CueEvolvePureNanaya = 4;
        public const int CueEvolveTrueTohno = 6;
        public const int CueQteEnter = 7;
        public const int CueQteSuccess = 8;
        public const int CueQteFail = 9;
        public const int CueDeferredPop = 10;
        public const int CueSchizoStart = 11;
        public const int CueSchizoQteWin = 12;
        public const int CueSchizoQteFail = 13;
        public const int CueSchizoPulse = 14;
        public const int CueVoidEnter = 15;
        public const int CueVoidEscape = 16;
        public const int CueVoidFail = 17;
        public const int DefaultMaxStacks = 100;
        public const int DefaultEvolutionStackDiff = 30;
        public const int DefaultAutoEvolutionRound = 6;
        public const float DefaultBaseVisionRadius = 2100f;
        // Exact 1-to-1 jo_fbt QY_G (A0AV, Gawol Sipya) visual-only awakening timings at 60 Hz (0.00 -> 13.50 s = 810 ticks).
        public const int AwakeningMontageStartTick = 60;  // 1.00 s: orgia mode6.mdx attaches + first QY-*.blp CG flash
        public const int AwakeningStandUpTick = 690;      // 11.50 s: stand up as Pure Nanaya, restore cam/HUD, Black_mask fade, sitting ghost
        public const int AwakeningAuraEndTick = 750;      // 12.50 s: orgia mode6.mdx stops (plays 0.633 s Death sequence)
        public const int AwakeningTotalTicks = 810;       // 13.50 s: awakening ends and hero regains control
        public const float AwakeningTotalDuration = AwakeningTotalTicks * Simulation.TickDt;

        public float BaseVisionRadius { get; private set; } = DefaultBaseVisionRadius;
        public int MaxStacks { get; private set; } = DefaultMaxStacks;
        public int EvolutionStackDiff { get; private set; } = DefaultEvolutionStackDiff;
        public int AutoEvolutionRound { get; private set; } = DefaultAutoEvolutionRound;
        public int TohnoCastGain { get; private set; } = 1;
        public int TohnoCastNanayaPenalty { get; private set; } = 1;
        public int NanayaCastGain { get; private set; } = 1;
        public int KillNanayaGain { get; private set; } = 5;
        public int DeathNanayaPenalty { get; private set; } = 10;
        public float MysticEyesStackInterval { get; private set; } = 1.0f;
        public float PassiveTohnoStackInterval { get; private set; } = 15.0f;
        public int LenMasterNanayaBonus { get; private set; } = 25;

        public float PureNanayaDashSpeedPct { get; private set; } = 20f;
        public int QteFailStackPenalty { get; private set; } = 25;
        public float DeferredStorePct { get; private set; } = 50f;
        public float DeferredPopHitRatio { get; private set; } = 0.60f;
        public float DeferredPopMinFrac { get; private set; } = 0.08f;
        public float DeferredSettleDelay { get; private set; } = 0.28f;
        public float DeferredDecayDelay { get; private set; } = 5.0f;
        public float DeferredDecayPctPerSec { get; private set; } = 6.0f;

        public bool NanayaStance { get; internal set; }
        public int TohnoStacks { get; internal set; }
        public int NanayaBaseStacks { get; internal set; }
        public float MysticEyesStackTimer { get; internal set; }
        public float PassiveTohnoStackTimer { get; internal set; }
        public TohnoEvolution Evolution { get; internal set; }
        /// <summary>0 = inactive; 1..AwakeningTotalTicks = active tick (elapsed tick = value - 1).</summary>
        public ushort PureNanayaAwakeningTicks { get; internal set; }
        public bool IsPureNanayaAwakening => PureNanayaAwakeningTicks > 0;
        public int PureNanayaAwakeningElapsedTicks => PureNanayaAwakeningTicks > 0 ? PureNanayaAwakeningTicks - 1 : 0;
        public float PureNanayaAwakeningElapsed => PureNanayaAwakeningElapsedTicks * Simulation.TickDt;
        public bool IsPureNanayaAwakeningSeated => PureNanayaAwakeningTicks > 0 && PureNanayaAwakeningElapsedTicks < AwakeningStandUpTick;
        public TohnoQteTrial QteTrial { get; } = new TohnoQteTrial();
        public TohnoSchizophreniaState Schizophrenia { get; } = new TohnoSchizophreniaState();
        public TohnoVoidTrial VoidTrial { get; } = new TohnoVoidTrial();

        internal Ability[] NanayaSkills { get; set; }

        public static TohnoShikiD Of(Unit caster) => caster?.FindAbility<TohnoShikiD>();
        public static bool IsVoidTrialActive(Unit caster) => Of(caster)?.VoidTrial.IsActive == true;

        public static bool IsNanayaStance(Unit caster)
        {
            var d = Of(caster);
            return d != null && (d.NanayaStance || d.Evolution == TohnoEvolution.PureNanaya);
        }

        public static bool IsSatsujinki(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.Satsujinki;

        public static bool IsPureNanaya(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.PureNanaya;

        public static bool IsPureNanayaAwakeningActive(Unit caster) => Of(caster)?.IsPureNanayaAwakening == true;

        public static bool IsTrueTohno(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.TrueTohno;

        public static bool IsInQteTrial(Unit caster) => Of(caster)?.QteTrial.Active == true;

        public static bool HasMasterLen(Unit caster) => LenPassiveModifier.Of(caster) != null;

        public int NanayaFloor(Unit caster) => HasMasterLen(caster) ? Math.Clamp(LenMasterNanayaBonus, 0, MaxStacks) : 0;

        public int NanayaStacks(Unit caster)
        {
            int floor = NanayaFloor(caster);
            return Math.Clamp(NanayaBaseStacks + floor, floor, MaxStacks);
        }

        public static float NanayaDashSpeedMultiplier(Unit caster)
        {
            var d = Of(caster);
            if (d == null) return 1f;
            if (d.Evolution == TohnoEvolution.PureNanaya)
                return 1f + d.PureNanayaDashSpeedPct * 0.01f;
            return 1f;
        }

        public static TohnoShikiD FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            int maxStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "max_stacks", DefaultMaxStacks)), 1, 1000);
            var d = new TohnoShikiD
            {
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, Kv1.Float(values, "custom_cooldown", 0.5f)),
                BaseVisionRadius = Math.Clamp(Kv1.Float(values, "base_vision_radius", DefaultBaseVisionRadius), 200f, 5000f),
                MaxStacks = maxStacks,
                EvolutionStackDiff = Math.Clamp((int)MathF.Round(Kv1.Float(values, "evolution_stack_diff", DefaultEvolutionStackDiff)), 1, maxStacks),
                AutoEvolutionRound = Math.Clamp((int)MathF.Round(Kv1.Float(values, "auto_evolution_round", DefaultAutoEvolutionRound)), 1, 99),
                TohnoCastGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "tohno_cast_gain", 1f)), 0, maxStacks),
                TohnoCastNanayaPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "tohno_cast_nanaya_penalty", 1f)), 0, maxStacks),
                NanayaCastGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "nanaya_cast_gain", 1f)), 0, maxStacks),
                KillNanayaGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "kill_nanaya_gain", 5f)), 0, maxStacks),
                DeathNanayaPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "death_nanaya_penalty", 10f)), 0, maxStacks),
                MysticEyesStackInterval = Math.Max(0.1f, Kv1.Float(values, "mystic_eyes_stack_interval", 1.0f)),
                PassiveTohnoStackInterval = Math.Max(0.5f, Kv1.Float(values, "passive_tohno_stack_interval", 15.0f)),
                LenMasterNanayaBonus = Math.Clamp((int)MathF.Round(Kv1.Float(values, "len_master_nanaya_bonus", 25f)), 0, maxStacks),
                PureNanayaDashSpeedPct = Math.Clamp(Kv1.Float(values, "pure_nanaya_dash_speed_pct", 20f), 0f, 100f),
                QteFailStackPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "qte_fail_stack_penalty", 25f)), 1, maxStacks),
                DeferredStorePct = Math.Clamp(Kv1.Float(values, "deferred_store_pct", 50f), 0f, 100f),
                DeferredPopHitRatio = Math.Clamp(Kv1.Float(values, "deferred_pop_hit_ratio", 0.60f), 0.05f, 2f),
                DeferredPopMinFrac = Math.Clamp(Kv1.Float(values, "deferred_pop_min_frac", 0.08f), 0.01f, 1f),
                DeferredSettleDelay = Math.Clamp(Kv1.Float(values, "deferred_settle_delay", 0.28f), 0f, 3f),
                DeferredDecayDelay = Math.Clamp(Kv1.Float(values, "deferred_decay_delay", 5.0f), 0.5f, 30f),
                DeferredDecayPctPerSec = Math.Clamp(Kv1.Float(values, "deferred_decay_pct_per_sec", 6.0f), 0.5f, 50f),
            };
            var s = d.Schizophrenia;
            s.MinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_min_nanaya_stacks", 50f)), 1, maxStacks);
            s.ChairProximityRadius = Math.Max(80f, Kv1.Float(values, "schizo_chair_radius", 260f));
            s.ChairStackInterval = Math.Max(0.25f, Kv1.Float(values, "schizo_chair_interval", 1.0f));
            s.ChairMaxStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_chair_max_stacks", 10f)), 1, 50);
            s.PhantomAloneRadius = Math.Max(150f, Kv1.Float(values, "schizo_phantom_alone_radius", 900f));
            s.PhantomQteWindow = Math.Clamp(Kv1.Float(values, "schizo_phantom_qte_window", 1.25f), 0.5f, 4.0f);
            s.PhantomRewardStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_phantom_reward", 3f)), 0, 25);
            s.PhantomPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_phantom_penalty", 3f)), 0, 25);
            s.PhantomFailDamage = Math.Clamp(Kv1.Float(values, "schizo_phantom_fail_damage", 120f), 0f, 1000f);
            s.PhantomFailStunDuration = Math.Clamp(Kv1.Float(values, "schizo_phantom_fail_stun", 0.55f), 0f, 3.0f);
            s.HeartbeatAloneRadius = Math.Max(150f, Kv1.Float(values, "schizo_heartbeat_alone_radius", 750f));
            s.HeartbeatCalmDuration = Math.Clamp(Kv1.Float(values, "schizo_heartbeat_calm_time", 3.5f), 0.5f, 12f);
            s.HeartbeatCalmRewardStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_heartbeat_reward", 4f)), 0, 25);
            s.FakeGankBaitPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_fake_gank_penalty", 4f)), 0, 25);
            s.FakeGankCalmRewardStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_fake_gank_reward", 3f)), 0, 25);
            s.AllyParanoiaCalmRewardStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_paranoia_reward", 3f)), 0, 25);
            s.FakeSquashCount = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_count", 3f)), 1, 6);
            s.FakeSquashMaxActive = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_max_active", 6f)), 1, 12);
            s.FakeSquashLifetime = Math.Clamp(Kv1.Float(values, "schizo_squash_lifetime", 90.0f), 10f, 180f);
            s.FakeSquashMinDist = Math.Max(ItemCatalog.SquashDetectionRadius + 130f, Kv1.Float(values, "schizo_squash_min_dist", 520f));
            s.FakeSquashMaxDist = Math.Max(s.FakeSquashMinDist + 200f, Kv1.Float(values, "schizo_squash_max_dist", 1750f));
            s.FakeSquashHitPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_hit_penalty", 3f)), 0, 25);
            s.FakeSquashDodgeRewardStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_dodge_reward", 2f)), 0, 25);
            s.FakeSquashMaxDodgeReward = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_dodge_max_reward", 4f)), 0, 25);
            s.BigBobMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_bigbob_min_nanaya_stacks", 75f)), 1, maxStacks);
            s.BigBobSpawnDelay = Math.Clamp(Kv1.Float(values, "schizo_bigbob_spawn_delay", 4.5f), 0.5f, 30f);
            s.BigBobSpawnMinDist = Math.Max(450f, Kv1.Float(values, "schizo_bigbob_spawn_min_dist", 1350f));
            s.BigBobSpawnMaxDist = Math.Max(s.BigBobSpawnMinDist + 150f, Kv1.Float(values, "schizo_bigbob_spawn_max_dist", 1950f));
            s.BigBobHitPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_bigbob_hit_penalty", 2f)), 0, 25);
            return d;
        }

        public override bool IsInstantToggle => true;
        public override bool IsPassiveFor(Unit caster) => Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.TrueTohno;
        public override bool CanUseWhileStunned => true;
        public override bool UsableInBuyPhase => true;
        internal override bool BypassesOrderBuffer => Evolution != TohnoEvolution.TrueTohno;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool IsHiddenFromMapActive(Unit caster) => QteTrial.Active || VoidTrial.IsActive;
        internal override bool IsComboProtectedActive(Unit caster) => QteTrial.Active || VoidTrial.IsActive || IsPureNanayaAwakening;
        internal override bool IsComboAnchoredActive(Unit caster) => QteTrial.Active || VoidTrial.IsActive || IsPureNanayaAwakening;
        internal override bool BlocksActions(Unit caster) => QteTrial.Active || IsPureNanayaAwakening;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            (QteTrial.Active && order.Kind != OrderKind.QteInput) || IsPureNanayaAwakening;

        float IPassiveStatsAbility.VisionRadiusBonus(Unit owner) => BaseVisionRadius - Simulation.HeroVisionRange;

        bool ICaptureZoneExcludedAbility.IsExcludedFromCaptureZone(Unit caster) =>
            QteTrial.Active || VoidTrial.IsActive || IsPureNanayaAwakening;

        bool IVoidTrialAbility.IsVoidTrialActive(Unit caster) => VoidTrial.IsActive;

        bool IVoidTrialAbility.AllowsAbilityDuringVoidTrial(Unit caster, Ability ability) =>
            VoidTrial.IsSearching && ability is TohnoShikiCombo;

        bool IVoidTrialAbility.TryGetVoidTrialState(Unit caster, out VoidTrialViewState state) =>
            VoidTrial.TryBuildViewState(caster, this, out state);

        int IVoidTrialAbility.CopyVoidTrailPoints(Unit caster, Span<Vector2> buffer) =>
            VoidTrial.CopyWaypoints(buffer);

        // Round 8 Void Trial is disabled in live matches until the Satsujinki branch (remains available via F10 sandbox preset).
        bool IVoidTrialAbility.TryEnterRound8Event(Simulation sim, Unit caster) => false;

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

        bool ILocalIllusionAbility.TryGetLocalIllusionState(Unit caster, out LocalIllusionState state) =>
            Schizophrenia.TryBuildIllusionState(caster, this, out state);

        bool ILocalIllusionAbility.TryHandleFieldQteInput(Simulation sim, Unit caster, QteKey key) =>
            Schizophrenia.TryHandleFieldQteInput(sim, caster, this, key);

        void ILocalIllusionAbility.OnHallucinationSquashLanded(Simulation sim, Unit owner, bool hitOwner, bool directHit, bool isBigBob, Vector2 landPos) =>
            Schizophrenia.OnHallucinationSquashLanded(sim, owner, this, hitOwner, directHit, isBigBob, landPos);

        bool ILocalIllusionAbility.RevealsInvisibleStalkers(Unit caster) =>
            TohnoShikiCombo.IsActive(caster);

        void ICastAndItemObserver.OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability)
        {
            if (owner == null || caster != owner) return;
            Schizophrenia.OnOwnerAbilityCastStarted(sim, owner, ability, this);
            if (sim != null && sim.IsAuthority && Evolution == TohnoEvolution.None)
                RecordCastStacks(sim, owner, ability);
        }

        void RecordCastStacks(Simulation sim, Unit caster, Ability ability)
        {
            if (ability == null) return;
            if (ability is TohnoShikiQ || ability is TohnoShikiW || ability is TohnoShikiE || ability is TohnoShikiR)
            {
                if (TohnoCastGain > 0) ModifyTohnoStacks(TohnoCastGain);
                if (TohnoCastNanayaPenalty > 0) ModifyNanayaStacks(caster, -TohnoCastNanayaPenalty);
                CheckAutoEvolution(sim, caster);
                return;
            }
            if (ability is NanayaQ || ability is NanayaW || ability is NanayaE || ability is NanayaR
                || ability is NanayaQ2 || ability is NanayaE2 || ability is NanayaF || ability is NanayaCombo)
            {
                if (NanayaCastGain > 0) ModifyNanayaStacks(caster, NanayaCastGain);
                CheckAutoEvolution(sim, caster);
            }
        }

        void ICastAndItemObserver.OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId)
        {
            if (owner != null && user == owner)
                Schizophrenia.OnOwnerItemUsed(sim, owner, itemId, this);
        }

        public override bool IsToggleOn(Unit caster) =>
            Evolution != TohnoEvolution.TrueTohno && Evolution != TohnoEvolution.PureNanaya && NanayaStance;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !caster.HasModifierActionBlocker
            && Evolution != TohnoEvolution.PureNanaya
            && Evolution != TohnoEvolution.TrueTohno
            && !IsStanceSwapLocked(caster)
            && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this))
            && IsReadyFor(sim, caster) && CanCast(sim, caster);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null || Evolution != TohnoEvolution.None)
            {
                state = default;
                return false;
            }
            state = new ResourceBarState(ResourceBarStyle.Tohno, TohnoStacks, 0f, MaxStacks, stepTick: 25f);
            return true;
        }

        public override bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null || Evolution != TohnoEvolution.None)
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

        public static bool IsAnyOwnSkillInFlightPublic(Unit caster) => IsAnyOwnSkillInFlight(caster);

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
                combo.PutGlassesOn(sim, caster, startCooldown: false);

            TohnoShikiW.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiR.Of(caster)?.CancelActive(sim, caster);

            caster.ClearPendingItem();
            caster.ClearPendingCast();
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearBufferedOrders();
            Schizophrenia.Reset(sim: sim, caster: caster);

            QteTrial.Start(targetEvolution, opponent, caster.Position, caster.Facing);
            EmitSelfCue(sim, caster, CueQteEnter);
            return true;
        }

        static bool CanStartPureNanayaAwakeningNow(Simulation sim, Unit caster, bool allowWhileDead)
        {
            if (sim == null || caster == null || (!allowWhileDead && !caster.IsAlive))
                return false;
            if (sim.Rounds.Duel.IsPreFight || sim.Rounds.Duel.IsIntro || sim.IsBenchedInDuel(caster))
                return false;
            // Never interrupt enemy combos, stuns, or our own mid-air/mid-dash skills.
            if (caster.IsHiddenFromMap || caster.IsComboProtected || caster.IsComboAnchored)
                return false;
            if (caster.IsStunned || caster.Knockback != null || caster.Dash != null || caster.Casting != null)
                return false;
            if (IsStanceSwapLocked(caster) || IsAnyOwnSkillInFlight(caster))
                return false;
            return true;
        }

        void StartPureNanayaAwakening(Unit caster)
        {
            caster.ClearPendingItem();
            caster.ClearPendingCast();
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearBufferedOrders();
            PureNanayaAwakeningTicks = 1;
        }

        internal void CompleteEvolution(Simulation sim, Unit caster, TohnoEvolution evo, bool playAwakening = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || evo == TohnoEvolution.None)
                return;

            Evolution = evo;
            TohnoShikiTalents.SyncEvolutionTalents(caster, evo);
            Schizophrenia.Reset(sim: sim, caster: caster);

            if (evo == TohnoEvolution.Satsujinki)
            {
                PureNanayaAwakeningTicks = 0;
                EmitSelfCue(sim, caster, CueEvolveSatsujinki);
                return;
            }

            if (evo == TohnoEvolution.PureNanaya)
            {
                NanayaStance = true;

                if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo combo && TohnoShikiCombo.IsActive(caster))
                    combo.PutGlassesOn(sim, caster, startCooldown: false);

                NanayaCombo.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoCombo.Of(caster)?.CancelActive(sim, caster);

                if (caster.Casting is TohnoShikiQ || caster.Casting is TohnoShikiW
                    || caster.Casting is TohnoShikiE || caster.Casting is TohnoShikiR
                    || caster.Casting is TohnoShikiCombo || caster.Casting is NanayaCombo
                    || caster.Casting is TrueTohnoCombo)
                {
                    sim.CancelCast(caster, startCooldown: false);
                }

                if (playAwakening)
                    StartPureNanayaAwakening(caster);
                else
                    PureNanayaAwakeningTicks = 0;

                EmitSelfCue(sim, caster, CueEvolvePureNanaya);
                return;
            }

            if (evo == TohnoEvolution.TrueTohno)
            {
                PureNanayaAwakeningTicks = 0;
                NanayaStance = false;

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

                if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo eyes)
                {
                    eyes.CooldownRemaining = Math.Min(eyes.CooldownRemaining, eyes.EffectiveCooldown(caster));
                    if (TohnoMysticEyesModifier.Of(caster) is TohnoMysticEyesModifier eyesMod)
                    {
                        eyesMod.VisionDecayPerSecond = eyes.EffectiveVisionDecayPerSecond(caster);
                        eyesMod.MoveSpeedPct = eyes.EffectiveMoveSpeedPercent(caster);
                    }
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

        internal void CheckAutoEvolution(Simulation sim, Unit caster, bool allowWhileDead = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || (!allowWhileDead && !caster.IsAlive))
                return;
            if (Evolution != TohnoEvolution.None || QteTrial.Active || VoidTrial.IsActive)
                return;

            int tohno = TohnoStacks;
            int nanaya = NanayaStacks(caster);
            int diff = tohno - nanaya;

            if (diff >= EvolutionStackDiff)
            {
                CompleteEvolution(sim, caster, TohnoEvolution.TrueTohno);
                return;
            }

            if (-diff >= EvolutionStackDiff)
            {
                if (CanStartPureNanayaAwakeningNow(sim, caster, allowWhileDead))
                    CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: true);
                return;
            }

            if (sim.Rounds.Enabled && sim.Rounds.RoundNumber >= AutoEvolutionRound)
            {
                var evo = tohno > nanaya
                    ? TohnoEvolution.TrueTohno
                    : (nanaya > tohno
                        ? TohnoEvolution.PureNanaya
                        : (NanayaStance ? TohnoEvolution.PureNanaya : TohnoEvolution.TrueTohno));
                if (evo == TohnoEvolution.PureNanaya)
                {
                    if (CanStartPureNanayaAwakeningNow(sim, caster, allowWhileDead))
                        CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: true);
                }
                else
                {
                    CompleteEvolution(sim, caster, evo);
                }
            }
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

        internal static void GrantBonusTohnoStacks(Simulation sim, Unit caster, int amount)
        {
            if (sim == null || !sim.IsAuthority || caster == null || amount <= 0) return;
            var d = Of(caster);
            if (d == null) return;
            d.ModifyTohnoStacks(amount);
            d.CheckAutoEvolution(sim, caster);
        }

        internal void OnMysticEyesEnded()
        {
            MysticEyesStackTimer = 0f;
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
            if (Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.TrueTohno)
                return false;
            if (IsStanceSwapLocked(caster))
                return false;
            if (!IsReadyFor(sim, caster) || !CanCast(sim, caster))
                return false;

            NanayaStance = !NanayaStance;
            ApplyCompleteCooldown(sim, caster);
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
                if (slot is TohnoShikiCombo) return SatsujinkiF.Of(caster);
                return null;
            }

            if (NanayaF.Of(caster) is NanayaF nf && nf.OverridePlanningSlot(slot) is Ability planSlot)
                return planSlot;

            if (NanayaW.Of(caster) is NanayaW nw && nw.OverridePostWSlot(caster, slot) is Ability postWSlot)
                return postWSlot;

            if (NanayaQ.Of(caster) is NanayaQ nq && nq.OverridePostQSlot(caster, slot) is Ability postQSlot)
                return postQSlot;

            bool nanaya = NanayaStance || Evolution == TohnoEvolution.PureNanaya;
            if (nanaya)
            {
                if (Evolution == TohnoEvolution.PureNanaya)
                {
                    if (slot is TohnoShikiCombo) return NanayaF.Of(caster);
                    if (slot is TrueTohnoCombo) return PureNanayaCombo.Of(caster);
                }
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
            if (IsPureNanayaAwakening)
            {
                if (caster == null || !caster.IsAlive
                    || (sim != null && (sim.Rounds.Duel.IsPreFight || sim.Rounds.Duel.IsIntro || sim.IsBenchedInDuel(caster))))
                {
                    PureNanayaAwakeningTicks = 0;
                    return;
                }
                caster.MoveTarget = null;
                caster.AttackWardId = -1;
                if (PureNanayaAwakeningTicks >= AwakeningTotalTicks)
                {
                    PureNanayaAwakeningTicks = 0;
                    caster.ClearPendingItem();
                    caster.ClearPendingCast();
                    caster.ClearBufferedOrders();
                }
                else
                {
                    PureNanayaAwakeningTicks++;
                }
                return;
            }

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
                            else if (targetEvo == TohnoEvolution.TrueTohno || targetEvo == TohnoEvolution.Satsujinki)
                            {
                                ModifyTohnoStacks(-QteFailStackPenalty);
                            }
                            EmitSelfCue(sim, caster, CueQteFail);
                        }
                    }
                }
                return;
            }

            if (Evolution == TohnoEvolution.PureNanaya && !NanayaStance)
                NanayaStance = true;
            else if (Evolution == TohnoEvolution.TrueTohno && NanayaStance)
                NanayaStance = false;

            if (sim != null && sim.IsAuthority && caster != null)
                TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);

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
            }
            else if (MysticEyesStackTimer != 0f)
            {
                MysticEyesStackTimer = 0f;
            }

            if (VoidTrial.IsActive)
            {
                if (Schizophrenia.IsActive) Schizophrenia.Reset(sim: sim, caster: caster);
                VoidTrial.Step(sim, caster, this, dt);
                return;
            }

            if (sim != null && caster != null && caster.IsAlive && Evolution == TohnoEvolution.None
                && PassiveTohnoStackInterval > 0.1f
                && (!sim.Rounds.Enabled || (sim.Rounds.Active && !sim.Rounds.InBuyPhase))
                && !sim.Rounds.Duel.IsPreFight && !sim.Rounds.Duel.IsIntro && !sim.IsBenchedInDuel(caster))
            {
                PassiveTohnoStackTimer += dt;
                while (PassiveTohnoStackTimer + 1e-5f >= PassiveTohnoStackInterval)
                {
                    PassiveTohnoStackTimer = Math.Max(0f, PassiveTohnoStackTimer - PassiveTohnoStackInterval);
                    if (sim.IsAuthority)
                    {
                        ModifyTohnoStacks(1);
                        CheckAutoEvolution(sim, caster);
                    }
                }
            }

            if (sim != null && caster != null && Evolution == TohnoEvolution.None
                && (Schizophrenia.AutoTriggersEnabled || Schizophrenia.IsActive
                    || Schizophrenia.HasActiveFakeSquashes || Schizophrenia.HasActiveBigBob))
                Schizophrenia.Step(sim, caster, this, dt);
            else if (Schizophrenia.IsActive)
                Schizophrenia.Reset(sim: sim, caster: caster);

            if (sim != null && sim.IsAuthority && caster != null && Evolution == TohnoEvolution.None)
                CheckAutoEvolution(sim, caster);
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (killer != owner || victim == owner || victim.Team == owner.Team) return;

            ModifyNanayaStacks(owner, KillNanayaGain);
            CheckAutoEvolution(sim, owner);

            bool isNanaya = Evolution == TohnoEvolution.PureNanaya
                || (Evolution != TohnoEvolution.TrueTohno && NanayaStance);
            if (isNanaya && sim.IsNight)
            {
                RefreshNanayaAbilities(owner);
            }
            else if (Evolution == TohnoEvolution.PureNanaya)
            {
                if (NanayaQ.Of(owner) is NanayaQ nq) nq.CooldownRemaining = 0f;
            }
        }

        static void RefreshNanayaAbilities(Unit owner)
        {
            if (owner == null) return;
            for (int i = 0; i < owner.abilities.Count; i++)
            {
                var ab = owner.abilities[i];
                if (ab == null || ab.IsCombo) continue;
                if (ab is NanayaQ || ab is NanayaW || ab is NanayaE || ab is NanayaR
                    || ab is NanayaF || ab is NanayaQ2 || ab is NanayaE2)
                {
                    ab.CooldownRemaining = 0f;
                }
                else if (ab is TohnoShikiCombo && !TohnoShikiCombo.IsActive(owner))
                {
                    ab.CooldownRemaining = 0f;
                }
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            QteTrial.Reset();
            PureNanayaAwakeningTicks = 0;
            MysticEyesStackTimer = 0f;
            PassiveTohnoStackTimer = 0f;
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true);
            VoidTrial.Reset();
            if (sim != null && sim.IsAuthority && caster != null && Evolution == TohnoEvolution.None
                && sim.Rounds.Enabled && sim.Rounds.RoundNumber >= AutoEvolutionRound)
            {
                CheckAutoEvolution(sim, caster, allowWhileDead: true);
            }
            if (sim != null && sim.IsAuthority && caster != null)
                TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
            NanayaStance = Evolution == TohnoEvolution.PureNanaya;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            QteTrial.Reset();
            PureNanayaAwakeningTicks = 0;
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: sim != null && !sim.Rounds.Enabled);
            VoidTrial.Reset();
            NanayaStance = Evolution == TohnoEvolution.PureNanaya;
            MysticEyesStackTimer = 0f;
            PassiveTohnoStackTimer = 0f;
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

        internal void EmitSchizoCue(Simulation sim, Unit caster, int cueId, Vector2 pos)
        {
            if (caster != null) EmitCue(sim, caster, cueId, pos);
        }

        internal override bool HasSnapshotState =>
            NanayaStance || TohnoStacks != 0 || NanayaBaseStacks != 0 || MysticEyesStackTimer != 0f
            || PassiveTohnoStackTimer != 0f || Evolution != TohnoEvolution.None
            || PureNanayaAwakeningTicks != 0
            || QteTrial.Active || Schizophrenia.HasSnapshotState || VoidTrial.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(NanayaStance);
            w.Write(TohnoStacks);
            w.Write(NanayaBaseStacks);
            w.Write(MysticEyesStackTimer);
            w.Write(PassiveTohnoStackTimer);
            w.Write((byte)Evolution);
            w.Write(PureNanayaAwakeningTicks);
            QteTrial.Write(w);
            Schizophrenia.Write(w);
            VoidTrial.Write(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool stance = r.ReadBoolean();
            int tohno = r.ReadInt32();
            int nanayaBase = r.ReadInt32();
            float timer = r.ReadSingle();
            float passiveTimer = r.ReadSingle();
            byte evoRaw = r.ReadByte();
            ushort awakeningTicks = r.ReadUInt16();
            if (tohno < 0 || tohno > MaxStacks
                || nanayaBase < 0 || nanayaBase > MaxStacks
                || !float.IsFinite(timer) || timer < 0f || timer > 10f
                || !float.IsFinite(passiveTimer) || passiveTimer < 0f || passiveTimer > 120f
                || evoRaw > (byte)TohnoEvolution.TrueTohno
                || awakeningTicks > AwakeningTotalTicks)
                throw new InvalidDataException("Bad TohnoShikiD state.");
            NanayaStance = stance;
            TohnoStacks = tohno;
            NanayaBaseStacks = nanayaBase;
            MysticEyesStackTimer = timer;
            PassiveTohnoStackTimer = passiveTimer;
            Evolution = (TohnoEvolution)evoRaw;
            PureNanayaAwakeningTicks = awakeningTicks;
            QteTrial.Read(r);
            Schizophrenia.Read(r);
            VoidTrial.Read(r);
        }

        internal override void ResetSnapshotState()
        {
            NanayaStance = false;
            TohnoStacks = 0;
            NanayaBaseStacks = 0;
            MysticEyesStackTimer = 0f;
            PassiveTohnoStackTimer = 0f;
            Evolution = TohnoEvolution.None;
            PureNanayaAwakeningTicks = 0;
            QteTrial.Reset();
            Schizophrenia.Reset(resetRoundFlags: true);
            VoidTrial.Reset();
        }

        string ISandboxPresetAbility.SandboxSectionTitle => "ТОНО / НАНАЯ — СТАКИ И ЭВОЛЮЦИЯ";

        int ISandboxPresetAbility.GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets)
        {
            if (caster == null || presets.Length < 13) return 0;
            presets[0] = new SandboxPresetInfo("Сброс 0/0", "Сбросить стаки, эволюцию, QTE и потерю обзора глаз", Evolution == TohnoEvolution.None && TohnoStacks == 0 && NanayaBaseStacks == 0 && !QteTrial.Active);
            presets[1] = new SandboxPresetInfo("+10 Тоно", $"Добавить +10 зарядов Тоно (эволюция в Истинного Тоно при отрыве ≥{EvolutionStackDiff} или на {AutoEvolutionRound} раунде)");
            presets[2] = new SandboxPresetInfo("+10 Наная", $"Добавить +10 зарядов Нанаи (эволюция в Чистого Нанаю при отрыве ≥{EvolutionStackDiff} или на {AutoEvolutionRound} раунде)");
            presets[3] = new SandboxPresetInfo("50 / 50", "Выставить 50 Тоно / 50 Наная (равенство, разница 0)", Evolution == TohnoEvolution.None && TohnoStacks == 50 && NanayaStacks(caster) == 50);
            presets[4] = new SandboxPresetInfo("Тоно +25", "Выставить 25 Тоно / 0 Наная (за 5 очков до Истинного Тоно)", Evolution == TohnoEvolution.None && TohnoStacks == 25 && NanayaStacks(caster) == 0);
            presets[5] = new SandboxPresetInfo("Наная +25", "Выставить 0 Тоно / 25 Наная (за 5 очков до Чистого Нанаи)", Evolution == TohnoEvolution.None && TohnoStacks == 0 && NanayaStacks(caster) == 25);
            presets[6] = new SandboxPresetInfo("Сацудзинки", "Мгновенная эволюция в Сацудзинки (только F10)", Evolution == TohnoEvolution.Satsujinki);
            presets[7] = new SandboxPresetInfo("Чистый Наная", "Пробуждение в Чистого Нанаю (сцена jo_fbt QY_G · F — Сэнса, G — контр Кёкся · Наная)", Evolution == TohnoEvolution.PureNanaya);
            presets[8] = new SandboxPresetInfo("Истинный Тоно", "Мгновенная эволюция в Истинного Тоно (D — Глаза, F — Разлом Смерти, G — Смертельный выпад)", Evolution == TohnoEvolution.TrueTohno);
            presets[9] = new SandboxPresetInfo("QTE: Тоно vs Наная", "Запустить QTE-битву Тоно против Нанаи (12 актов + финал G2)", QteTrial.Active && QteTrial.TargetEvolution == TohnoEvolution.PureNanaya);
            presets[10] = new SandboxPresetInfo("QTE: Сацу", "Запустить QTE-арену Сацудзинки (бой 1 против 2: Наная и Тоно)", QteTrial.Active && QteTrial.TargetEvolution == TohnoEvolution.Satsujinki);
            presets[11] = new SandboxPresetInfo("QTE: Наная vs Тоно", "Запустить QTE-битву Нанаи против Тоно (12 актов + интерактивная G4)", QteTrial.Active && QteTrial.TargetEvolution == TohnoEvolution.TrueTohno);
            presets[12] = new SandboxPresetInfo("Мувик: Тоно vs Наная", "Запустить чистый мувик без QTE: попытка G Нанаи → перехват ножа Тоно → Last Arc (MBTL)", QteTrial.Active && QteTrial.Opponent == TohnoQteOpponent.TohnoLastArcMovie);
            return 13;
        }

        string ISandboxPresetAbility.SandboxExtraSectionTitle => "ШИЗОФРЕНИЯ (РЕЗЕРВ САЦУ) И ПУСТОТА";

        int ISandboxPresetAbility.GetSandboxExtraPresets(Unit caster, Span<SandboxPresetInfo> presets)
        {
            if (caster == null || presets.Length < 9) return 0;
            presets[0] = new SandboxPresetInfo("Стулья", "Все объекты и здания на карте становятся стульями (+1 стак Нанаи/с рядом, откат после 10)", Schizophrenia.ActiveKind == TohnoSchizoKind.Chairs);
            presets[1] = new SandboxPresetInfo("Фантом Наная (QTE)", "Призвать фантомного Нанаю с быстрым QTE (−3 / +3 стака Нанаи)", Schizophrenia.ActiveKind == TohnoSchizoKind.PhantomNanaya);
            presets[2] = new SandboxPresetInfo("Сердцебиение", "Приглушить все звуки и включить сердцебиение (отойди от всех и замри для −4 стаков)", Schizophrenia.ActiveKind == TohnoSchizoKind.Heartbeat);
            presets[3] = new SandboxPresetInfo("Мнимая угроза", "Фальшивый враг выходит из тумана войны и делает выпад (−3 за выдержку / +4 за потраченный навык)", Schizophrenia.ActiveKind == TohnoSchizoKind.FakeGank);
            presets[4] = new SandboxPresetInfo("17 кусков (союзник)", "Паранойя: союзник выглядит как враг (красный HP-бар и контур, −3 за разрыв дистанции)", Schizophrenia.ActiveKind == TohnoSchizoKind.AllyParanoia);
            presets[5] = new SandboxPresetInfo("Кабачки (в тумане)", "Незаметно расставить фейковые вражеские кабачки в тумане войны (видны и слышны только с Мистическими Глазами, реально наносят урон и оглушают)", Schizophrenia.HasActiveFakeSquashes);
            presets[6] = new SandboxPresetInfo("Невидимый Боб (75+)", "Призвать невидимого Большого Боба, идущего за Тоно (сам Боб, его звуки и эффекты видны только с Мистическими Глазами; появляется каждый раунд с 75+ Нанаи)", Schizophrenia.HasActiveBigBob);
            presets[7] = new SandboxPresetInfo("Выкл. шизу", "Немедленно завершить текущее видение шизофрении, убрать кабачков/Боба или выйти из Пустоты", !Schizophrenia.IsActive && !Schizophrenia.HasActiveFakeSquashes && !Schizophrenia.HasActiveBigBob && !VoidTrial.IsActive);
            presets[8] = new SandboxPresetInfo("Ивент 8 раунда (Пустота)", "Перенести Тоно в чёрное пространство со следами к выходу (видны только с Мистическими Глазами)", VoidTrial.IsActive);
            return 9;
        }

        void ISandboxPresetAbility.ApplySandboxExtraPreset(Simulation sim, Unit caster, int presetIndex)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            if (presetIndex == 7)
            {
                Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: false);
                Schizophrenia.BigBobSpawnedThisRound = true;
                if (VoidTrial.IsActive) VoidTrial.ExitImmediate(sim, caster);
                return;
            }
            if (presetIndex == 8)
            {
                if (VoidTrial.IsActive)
                    VoidTrial.ExitImmediate(sim, caster);
                else
                    VoidTrial.TryEnter(sim, caster, this, forceSandbox: true);
                return;
            }
            if (presetIndex == 6)
            {
                if (Schizophrenia.HasActiveBigBob)
                {
                    Schizophrenia.StopInvisibleBigBob(sim, caster);
                    return;
                }
                if (VoidTrial.IsActive) VoidTrial.ExitImmediate(sim, caster);
                QteTrial.Reset();
                Evolution = TohnoEvolution.None;
                TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                if (NanayaStacks(caster) < Schizophrenia.BigBobMinNanayaStacks)
                    NanayaBaseStacks = Math.Max(0, Schizophrenia.BigBobMinNanayaStacks - NanayaFloor(caster));
                if (Math.Abs(TohnoStacks - NanayaStacks(caster)) >= EvolutionStackDiff)
                    TohnoStacks = NanayaStacks(caster);
                Schizophrenia.TryStartInvisibleBigBob(sim, caster, this, forceSandbox: true);
                return;
            }
            if (presetIndex < 0 || presetIndex > 5) return;

            if (VoidTrial.IsActive) VoidTrial.ExitImmediate(sim, caster);
            QteTrial.Reset();
            Evolution = TohnoEvolution.None;
            TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
            if (NanayaStacks(caster) < Schizophrenia.MinNanayaStacks)
                NanayaBaseStacks = Math.Max(0, 60 - NanayaFloor(caster));
            if (Math.Abs(TohnoStacks - NanayaStacks(caster)) >= EvolutionStackDiff)
                TohnoStacks = NanayaStacks(caster);
            var kind = (TohnoSchizoKind)(presetIndex + 1);
            Schizophrenia.TryStartVision(sim, caster, this, kind, ignoreAloneCheck: true, forceSandbox: true);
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
                        combo.PutGlassesOn(sim, caster, startCooldown: false);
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
                    Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true);
                    ResetSnapshotState();
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    NanayaF.Of(caster)?.CancelActive(sim, caster);
                    caster.modifiers.RemoveAll(m => m is TohnoMysticEyesModifier || m is TohnoResonanceModifier);
                    for (int i = 0; i < sim.Units.Count; i++)
                        sim.Units[i].modifiers.RemoveAll(m => m is TohnoDeferredDamageModifier dm && (dm.Caster == null || dm.Caster == caster));
                    break;

                case 1: // +10 Tohno
                    ModifyTohnoStacks(10);
                    CheckAutoEvolution(sim, caster);
                    break;

                case 2: // +10 Nanaya
                    ModifyNanayaStacks(caster, 10);
                    CheckAutoEvolution(sim, caster);
                    break;

                case 3: // 50 / 50
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    TohnoStacks = 50;
                    NanayaBaseStacks = Math.Max(0, 50 - NanayaFloor(caster));
                    break;

                case 4: // Tohno +25 (5 below evolution threshold)
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    NanayaStance = false;
                    TohnoStacks = Math.Max(0, EvolutionStackDiff - 5);
                    NanayaBaseStacks = 0;
                    break;

                case 5: // Nanaya +25 (5 below evolution threshold)
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    TohnoStacks = 0;
                    NanayaBaseStacks = Math.Max(0, EvolutionStackDiff - 5 - NanayaFloor(caster));
                    break;

                case 6: // Satsujinki (instant, F10 only)
                    QteTrial.Reset();
                    NanayaStance = false;
                    TohnoStacks = MaxStacks;
                    CompleteEvolution(sim, caster, TohnoEvolution.Satsujinki);
                    break;

                case 7: // Pure Nanaya (with jo_fbt QY_G awakening visual)
                    QteTrial.Reset();
                    if (!caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsHiddenFromMap)
                    {
                        if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
                        if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
                        caster.Knockback = null;
                        caster.LockRemaining = 0f;
                        TohnoShikiW.Of(caster)?.CancelActive(sim, caster);
                        TohnoShikiE.Of(caster)?.CancelActive(sim, caster);
                        TohnoShikiR.Of(caster)?.CancelActive(sim, caster);
                        NanayaW.Of(caster)?.CancelActive(sim, caster);
                        NanayaE.Of(caster)?.CancelActive(sim, caster);
                        NanayaR.Of(caster)?.CancelActive(sim, caster);
                        NanayaF.Of(caster)?.CancelActive(sim, caster);
                        NanayaQ2.Of(caster)?.CancelActive(sim, caster);
                        NanayaE2.Of(caster)?.CancelActive(sim, caster);
                        PureNanayaCombo.Of(caster)?.CancelActive(sim, caster);
                        SatsujinkiF.Of(caster)?.CancelActive(sim, caster);
                    }
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya,
                        playAwakening: !caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsHiddenFromMap);
                    break;

                case 8: // True Tohno (instant)
                    QteTrial.Reset();
                    NanayaStance = false;
                    TohnoStacks = MaxStacks;
                    CompleteEvolution(sim, caster, TohnoEvolution.TrueTohno);
                    break;

                case 9: // QTE: Pure Nanaya vs Enemy Nanaya
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    TohnoStacks = Math.Max(0, MaxStacks - EvolutionStackDiff);
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    StartQteTrial(sim, caster, TohnoEvolution.PureNanaya, ResolveQteOpponent(TohnoEvolution.PureNanaya), forceFromSandbox: true);
                    break;

                case 10: // QTE: Satsujinki vs Both (Nanaya & Tohno 2v1)
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    TohnoStacks = MaxStacks;
                    NanayaBaseStacks = Math.Max(0, MaxStacks - NanayaFloor(caster));
                    StartQteTrial(sim, caster, TohnoEvolution.Satsujinki, ResolveQteOpponent(TohnoEvolution.Satsujinki), forceFromSandbox: true);
                    break;

                case 11: // QTE: True Tohno vs Enemy Tohno
                    QteTrial.Reset();
                    Evolution = TohnoEvolution.None;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                    TohnoStacks = MaxStacks;
                    NanayaBaseStacks = Math.Max(0, MaxStacks - EvolutionStackDiff - NanayaFloor(caster));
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
