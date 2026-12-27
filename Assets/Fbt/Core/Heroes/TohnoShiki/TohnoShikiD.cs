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
    /// (current stance breaks exact ties): True Tohno disables stance swap, puts <see cref="SatsujinkiF"/> on D, keeps
    /// upgraded Mystic Eyes on F, unlocks <see cref="TrueTohnoT"/> on T and <see cref="TrueTohnoCombo"/> on G, and passively stores 50% deferred Death-Line damage;
    /// Pure Nanaya (<c>qiye1.fbx</c>) disables Tohno stance, unlocks <see cref="NanayaF"/> on F and <see cref="PureNanayaCombo"/> on G,
    /// empowers Nanaya dashes and kill reset on <see cref="NanayaQ"/>.</item>
    /// </list>
    /// </summary>
    public sealed class TohnoShikiD : Ability, IPassiveStatsAbility, IHeroKillListener, ISandboxPresetAbility, IQteTrialAbility, ICaptureZoneExcludedAbility, ILocalIllusionAbility, ICastAndItemObserver, IVoidTrialAbility, IDuelReplacementMasterAbility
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
        public const int CueVoidPhantomHit = 18;
        public const int CueVoidFakeDoorBump = 19;
        public const int CueVoidShardPickup = 20;
        public const int CueVoidKeyPickup = 21;
        public const int CueVoidExitLocked = 22;
        public const int CueSchizoRouteEnter = 23;
        public const int CueVoidStrashilkaAppear = 24;
        public const int CueVoidStrashilkaJumpscare = 25;
        public const int CueVoidDecoyShardHit = 26;
        public const int CueVoidSanctuaryPickup = 27;
        public const int CueVoidDoorWarp = 29;
        public const int CueVoidDoorSlamTrap = 30;
        public const int CueVoidExitUnlockStart = 31;
        public const int CueVoidSquashHop = 32;
        public const int CueVoidSquashHmm = 33;
        public const int CueVoidSquashHit = 34;
        public const int CueVoidSquashSlam = 37;
        public const int CueVoidSequenceDoorLocked = 38;
        public const int CueVoidSequenceDoorUnlock = 39;
        public const int CueSchizoQtePartialWin = 40;
        public const int CueSchizoBigBobSpawn = 41;
        public const int CueSatsujinkiMasterAppear = 42;
        public const int CueVoidNextbotSpot = 43;
        public const int CueVoidNextbotCatch = 44;
        public const int DefaultMaxStacks = 100;
        public const int DefaultEvolutionStackDiff = 30;
        public const int DefaultAutoEvolutionRound = 10;
        public const int DefaultMysticEyesTohnoCap = 25;
        /// <summary>When true, reaching 50 Tohno / 50 Nanaya before Round 10 enters the 3rd (Schizophrenic) route in live matches as well as Solo Polygon.</summary>
        public const bool SchizoRouteAutoEntryEnabled = true;
        public const int SchizoRouteMinStacks = 50;
        public const float DefaultSchizoPassiveBaseInterval = 35f;
        public const float DefaultSchizoPassiveMaxBaseInterval = 90f;
        public const float DefaultSchizoPassiveMinInterval = 5f;
        public const float DefaultSchizoPassiveRoundReduction = 5f;
        public const float DefaultSchizoPassivePer10NanayaReduction = 5f;
        public const float DefaultSchizoPassiveKillBonusCd = 5f;
        public const float DefaultSchizoPassiveDamageBase = 1100f;
        public const float DefaultSchizoPassiveDamagePerRound = 100f;
        public const float DefaultSchizoPassiveDamageBonusCd = 5f;
        public const float BaseMansionChancePercent = 20.0f;
        public const int MaxRoundDiffBonusRounds = 6;
        public const float ChancePerRoundDiffPercent = 2.5f;
        public const float ChancePerSchizoRoundPercent = 3.5f;
        public const int MaxMemoryShards = TohnoVoidTrial.MaxMemoryShards;
        public const float ChancePerShardPercent = 1.75f;
        public const float VoidEscapeChancePercent = 5.0f;
        public const int MadnessTier1Stacks = 80;
        public const float MadnessTier1ChancePercent = 5.0f;
        public const int MadnessTier2Stacks = 90;
        public const float MadnessTier2ChancePercent = 10.0f;
        public const float LowVisionThreshold = 900f;
        public const float LowVisionChancePercent = 5.0f;
        public const float DefaultBaseVisionRadius = 2100f;
        // Exact 1-to-1 jo_fbt QY_G (A0AV, Gawol Sipya) visual-only awakening timings at 60 Hz (0.00 -> 13.50 s = 810 ticks).
        public const int AwakeningMontageStartTick = 60;  // 1.00 s: orgia mode6.mdx attaches + first QY-*.blp CG flash
        public const int AwakeningStandUpTick = 690;      // 11.50 s: stand up as Pure Nanaya, restore cam/HUD, Black_mask fade, sitting ghost
        public const int AwakeningAuraEndTick = 750;      // 12.50 s: orgia mode6.mdx stops (plays 0.633 s Death sequence)
        public const int AwakeningTotalTicks = 810;       // 13.50 s: awakening ends and hero regains control
        public const float AwakeningTotalDuration = AwakeningTotalTicks * Simulation.TickDt;
        public const int SatsujinkiAwakeningFinalSnapTick = SatsujinkiAwakeningSchedule.FinalSnapTick;
        public const int SatsujinkiAwakeningMasterAppearTick = SatsujinkiAwakeningFinalSnapTick + 9; // 12.15 s: paired Master materializes in front of Satsujinki before True Tohno G execution
        public const int SatsujinkiAwakeningTotalTicks = SatsujinkiAwakeningSchedule.TotalTicks;
        public const float SatsujinkiAwakeningTotalDuration = SatsujinkiAwakeningSchedule.TotalDurationSec;

        public float BaseVisionRadius { get; private set; } = DefaultBaseVisionRadius;
        public int MaxStacks { get; private set; } = DefaultMaxStacks;
        public int EvolutionStackDiff { get; private set; } = DefaultEvolutionStackDiff;
        public int AutoEvolutionRound { get; private set; } = DefaultAutoEvolutionRound;
        public int TohnoCastGain { get; private set; } = 1;
        public int TohnoCastNanayaPenalty { get; private set; } = 1;
        public int NanayaCastGain { get; private set; } = 1;
        public int KillNanayaGain { get; private set; } = 10;
        public int DeathNanayaPenalty { get; private set; } = 0;
        public float MysticEyesStackInterval { get; private set; } = 1.0f;
        public int MysticEyesTohnoCap { get; private set; } = DefaultMysticEyesTohnoCap;
        public float PassiveTohnoStackInterval { get; private set; } = 15.0f;
        public int LenMasterNanayaBonus { get; private set; } = 25;
        public float SchizoPassiveBaseInterval { get; private set; } = DefaultSchizoPassiveBaseInterval;
        public float SchizoPassiveMaxBaseInterval { get; private set; } = DefaultSchizoPassiveMaxBaseInterval;
        public float SchizoPassiveMinInterval { get; private set; } = DefaultSchizoPassiveMinInterval;
        public float SchizoPassiveRoundReduction { get; private set; } = DefaultSchizoPassiveRoundReduction;
        public float SchizoPassivePer10NanayaReduction { get; private set; } = DefaultSchizoPassivePer10NanayaReduction;
        public float SchizoPassiveKillBonusCd { get; private set; } = DefaultSchizoPassiveKillBonusCd;
        public float SchizoPassiveDamageBase { get; private set; } = DefaultSchizoPassiveDamageBase;
        public float SchizoPassiveDamagePerRound { get; private set; } = DefaultSchizoPassiveDamagePerRound;
        public float SchizoPassiveDamageBonusCd { get; private set; } = DefaultSchizoPassiveDamageBonusCd;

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
        /// <summary>1-bit-per-ability mask armed on completed cast execute and consumed on the first enemy-hero hit so misses grant zero stacks and multi-hit skills grant at most once per cast.</summary>
        internal uint PendingHitStackMask { get; set; }
        // Transient same-tick causality tracking so a killing Tohno skill hit deducts Nanaya before the kill bonus rather than eating into +KillNanayaGain above floor.
        long lastKillStackTick = -1L;
        int lastKillVictimId = -1;
        int preKillNanayaBase;
        public float MysticEyesStackTimer { get; internal set; }
        /// <summary>Match-persistent count of Tohno stacks earned from active Mystic Eyes (capped at <see cref="MysticEyesTohnoCap"/>).</summary>
        public int MysticEyesTohnoGained { get; internal set; }
        public float PassiveTohnoStackTimer { get; internal set; }
        public TohnoEvolution Evolution { get; internal set; }
        /// <summary>True once Tohno hits &gt;= 50 Tohno &amp; &gt;= 50 Nanaya before Round 6 (3rd route: Schizophrenia + Round 8 Void + Round 10 Mansion Event chance).</summary>
        public bool SchizoRouteActive { get; internal set; }
        /// <summary>True once Tohno enters the Round 10 Mansion Event: disables his personal Schizophrenia visions, ambient madness, and personality stack ticks.</summary>
        public bool MansionEventReached { get; internal set; }
        /// <summary>Match-persistent base cooldown (starts at 35 s, +5 s per kill or round damage threshold, max 90 s) for passive +1 Nanaya in Schizophrenia route.</summary>
        public float SchizoPassiveBaseCooldown { get; internal set; }
        /// <summary>Accumulated effective seconds toward the next passive +1 Nanaya stack in Schizophrenia route (ticks while alive or dead outside Buy Phase, Duel pre-fight/intro, Void Trial, QTE, and Mansion Event; persists across rounds).</summary>
        public float SchizoPassiveNanayaElapsed { get; internal set; }
        /// <summary>Completed rounds spent in Schizophrenia route since entry (0 in entry round; each new round applies −5 s CD and +100 damage threshold).</summary>
        public int SchizoRoundsCount { get; internal set; }
        /// <summary>Last round number counted toward <see cref="SchizoRoundsCount"/> so RestartRound never double-counts.</summary>
        public int SchizoLastCountedRound { get; internal set; }
        /// <summary>Hero damage dealt in the current round toward the next +5 s base CD bonus in Schizophrenia route.</summary>
        public float SchizoRoundDamageAccum { get; internal set; }
        /// <summary>True once the per-round +5 s passive base CD bonus from hero damage threshold has been granted this round.</summary>
        public bool SchizoRoundDamageBonusGranted { get; internal set; }
        /// <summary>True once the per-round +5 s passive base CD bonus from a hero kill has been granted this round.</summary>
        public bool SchizoRoundKillBonusGranted { get; internal set; }
        /// <summary>True once both per-round Bloodlust conditions (hero damage threshold AND hero kill) have been completed this round.</summary>
        public bool SchizoRoundCdBonusGranted => SchizoRoundDamageBonusGranted && SchizoRoundKillBonusGranted;
        /// <summary>Match-persistent count of Memory Shards collected inside the Void Mansion (0..10; +1.75% Round 10 Mansion Event chance each).</summary>
        public int MemoryShardsCollected { get; internal set; }
        /// <summary>Match-persistent flag: true once Tohno unlocks the Exit with the Key and escapes the Void Mansion (+5% Round 10 Mansion Event chance).</summary>
        public bool VoidMansionEscaped { get; internal set; }
        /// <summary>0 = inactive; 1..AwakeningTotalTicks = active tick (elapsed tick = value - 1).</summary>
        public ushort PureNanayaAwakeningTicks { get; internal set; }
        public bool IsPureNanayaAwakening => PureNanayaAwakeningTicks > 0;
        public int PureNanayaAwakeningElapsedTicks => PureNanayaAwakeningTicks > 0 ? PureNanayaAwakeningTicks - 1 : 0;
        public float PureNanayaAwakeningElapsed => PureNanayaAwakeningElapsedTicks * Simulation.TickDt;
        public bool IsPureNanayaAwakeningSeated => PureNanayaAwakeningTicks > 0 && PureNanayaAwakeningElapsedTicks < AwakeningStandUpTick;
        /// <summary>0 = inactive; 1..SatsujinkiAwakeningTotalTicks = active tick (elapsed tick = value - 1).</summary>
        public ushort SatsujinkiAwakeningTicks { get; internal set; }
        /// <summary>Armed on Round 10 Mansion victory so the accelerating Satsujinki awakening runs at the start of Round 11 on Fuyuki.</summary>
        public bool PendingSatsujinkiAwakening { get; internal set; }
        public bool IsSatsujinkiAwakening => SatsujinkiAwakeningTicks > 0;
        public int SatsujinkiAwakeningElapsedTicks => SatsujinkiAwakeningTicks > 0 ? SatsujinkiAwakeningTicks - 1 : 0;
        public float SatsujinkiAwakeningElapsed => SatsujinkiAwakeningElapsedTicks * Simulation.TickDt;
        public bool IsSatsujinkiAwakeningFinalRevealed => SatsujinkiAwakeningTicks > 0 && SatsujinkiAwakeningElapsedTicks >= SatsujinkiAwakeningFinalSnapTick;
        public bool IsAnyAwakeningActive => IsPureNanayaAwakening || IsSatsujinkiAwakening;
        public TohnoDisguiseStacks DisguiseStacks;
        public TohnoQteTrial QteTrial { get; } = new TohnoQteTrial();
        public TohnoSchizophreniaState Schizophrenia { get; } = new TohnoSchizophreniaState();
        public TohnoVoidTrial VoidTrial { get; } = new TohnoVoidTrial();

        internal Ability[] NanayaSkills { get; set; }

        public static TohnoShikiD Of(Unit caster) => caster?.FindAbility<TohnoShikiD>();
        public static bool IsVoidTrialActive(Unit caster) => Of(caster)?.VoidTrial.IsActive == true;

        /// <summary>
        /// Match-long personality stacks, Round 10 / diff auto-evolution, awakenings, QTE/Void trials,
        /// and Schizophrenia apply strictly to real hero Tohno Shiki units — never to temporary
        /// Dark Sakura R corrupted copies (<see cref="Unit.IsCorruptedHero"/> / <see cref="UnitKind.Decoy"/>).
        /// </summary>
        static bool CanTrackEvolution(Unit caster) =>
            caster != null && caster.Kind == UnitKind.Hero && !caster.IsCorruptedHero;

        public static bool IsNanayaStance(Unit caster)
        {
            var d = Of(caster);
            return d != null && (d.NanayaStance || d.Evolution == TohnoEvolution.PureNanaya);
        }

        public static bool IsSatsujinki(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.Satsujinki;

        public static bool IsPureNanaya(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.PureNanaya;

        public static bool HasTrueTohnoPowers(Unit caster) => IsTrueTohno(caster) || IsSatsujinki(caster);

        public static bool HasPureNanayaPowers(Unit caster) => IsPureNanaya(caster) || IsSatsujinki(caster);

        public static bool HasNanayaFollowUps(Unit caster) => HasPureNanayaPowers(caster);

        public static bool IsPureNanayaAwakeningActive(Unit caster) => Of(caster)?.IsPureNanayaAwakening == true;

        public static bool IsSatsujinkiAwakeningActive(Unit caster) => Of(caster)?.IsSatsujinkiAwakening == true;

        public static bool IsTrueTohno(Unit caster) => Of(caster)?.Evolution == TohnoEvolution.TrueTohno;

        public static bool IsSchizoRoute(Unit caster) => Of(caster)?.SchizoRouteActive == true;

        /// <summary>Schizophrenia route &amp; Satsujinki (whose own Master is permanently dead): in the Round 8/16 Duel the allied Duelist's own Master stays fully open as a replacement Master (seals usable once per duel).</summary>
        public bool OpensAllyDuelistMaster(Simulation sim, Unit owner) =>
            CanTrackEvolution(owner) && (SchizoRouteActive || Evolution == TohnoEvolution.Satsujinki);

        public bool IsSchizophreniaSuppressed(Simulation sim = null) =>
            MansionEventReached || (sim != null && sim.Rounds.TohnoMansionEvent.Active);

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
            if (d.Evolution == TohnoEvolution.PureNanaya || d.Evolution == TohnoEvolution.Satsujinki)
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
                KillNanayaGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "kill_nanaya_gain", 10f)), 0, maxStacks),
                DeathNanayaPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "death_nanaya_penalty", 0f)), 0, maxStacks),
                MysticEyesStackInterval = Math.Max(0.1f, Kv1.Float(values, "mystic_eyes_stack_interval", 1.0f)),
                MysticEyesTohnoCap = Math.Clamp((int)MathF.Round(Kv1.Float(values, "mystic_eyes_tohno_cap", DefaultMysticEyesTohnoCap)), 0, maxStacks),
                PassiveTohnoStackInterval = Math.Max(0.5f, Kv1.Float(values, "passive_tohno_stack_interval", 15.0f)),
                LenMasterNanayaBonus = Math.Clamp((int)MathF.Round(Kv1.Float(values, "len_master_nanaya_bonus", 25f)), 0, maxStacks),
                SchizoPassiveBaseInterval = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_base_cd", DefaultSchizoPassiveBaseInterval), 5f, 180f),
                SchizoPassiveMaxBaseInterval = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_max_cd", DefaultSchizoPassiveMaxBaseInterval), 10f, 300f),
                SchizoPassiveMinInterval = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_min_cd", DefaultSchizoPassiveMinInterval), 1f, 60f),
                SchizoPassiveRoundReduction = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_round_reduction", DefaultSchizoPassiveRoundReduction), 0f, 60f),
                SchizoPassivePer10NanayaReduction = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_per10_reduction", DefaultSchizoPassivePer10NanayaReduction), 0f, 60f),
                SchizoPassiveKillBonusCd = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_kill_bonus", DefaultSchizoPassiveKillBonusCd), 0f, 60f),
                SchizoPassiveDamageBase = Math.Max(50f, Kv1.Float(values, "schizo_passive_nanaya_dmg_base", DefaultSchizoPassiveDamageBase)),
                SchizoPassiveDamagePerRound = Math.Max(0f, Kv1.Float(values, "schizo_passive_nanaya_dmg_per_round", DefaultSchizoPassiveDamagePerRound)),
                SchizoPassiveDamageBonusCd = Math.Clamp(Kv1.Float(values, "schizo_passive_nanaya_dmg_bonus", DefaultSchizoPassiveDamageBonusCd), 0f, 60f),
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
            s.CooldownMin = Math.Clamp(Kv1.Float(values, "schizo_cooldown_min", 40.0f), 4.0f, 180.0f);
            s.CooldownMax = Math.Clamp(Kv1.Float(values, "schizo_cooldown_max", s.CooldownMin), s.CooldownMin, 180.0f);
            s.CooldownRoundReduction = Math.Clamp(Kv1.Float(values, "schizo_cooldown_round_reduction", 1.5f), 0f, 30.0f);
            s.CooldownRoundReductionCap = Math.Clamp(Kv1.Float(values, "schizo_cooldown_round_reduction_max", 15.0f), 0f, 120.0f);
            s.ChairProximityRadius = Math.Max(80f, Kv1.Float(values, "schizo_chair_radius", 260f));
            s.ChairStackInterval = Math.Max(0.25f, Kv1.Float(values, "schizo_chair_interval", 1.0f));
            s.ChairMaxStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_chair_max_stacks", 5f)), 1, 50);
            s.ChairMaxDuration = Math.Clamp(Kv1.Float(values, "schizo_chair_max_duration", 10.0f), 3.0f, 60.0f);
            s.PhantomAloneRadius = Math.Max(150f, Kv1.Float(values, "schizo_phantom_alone_radius", 900f));
            s.PhantomQteWindow = Math.Clamp(Kv1.Float(values, "schizo_phantom_qte_window", 0.95f), 0.5f, 4.0f);
            s.PhantomDoubleMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_phantom_double_min_nanaya_stacks", 75f)), 1, maxStacks);
            s.PhantomDoubleQteWindow = Math.Clamp(Kv1.Float(values, "schizo_phantom_double_qte_window", 1.25f), s.PhantomQteWindow, 4.5f);
            s.PhantomWrongKeyGraceDuration = Math.Clamp(Kv1.Float(values, "schizo_phantom_wrong_key_grace", 0.35f), 0f, s.PhantomQteWindow);
            s.PhantomPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_phantom_penalty", 3f)), 0, 25);
            s.PhantomFailDamage = Math.Clamp(Kv1.Float(values, "schizo_phantom_fail_damage", 120f), 0f, 1000f);
            s.PhantomFailStunDuration = Math.Clamp(Kv1.Float(values, "schizo_phantom_fail_stun", 0.55f), 0f, 3.0f);
            s.HeartbeatAloneRadius = Math.Max(150f, Kv1.Float(values, "schizo_heartbeat_alone_radius", 750f));
            s.HeartbeatCalmDuration = Math.Clamp(Kv1.Float(values, "schizo_heartbeat_calm_time", 3.5f), 0.5f, 12f);
            s.FakeGankBaitPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_fake_gank_penalty", 3f)), 0, 25);
            s.FakeSquashCount = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_count", 3f)), 1, 6);
            s.FakeSquashMaxActive = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_max_active", 6f)), 1, 12);
            s.FakeSquashLifetime = Math.Clamp(Kv1.Float(values, "schizo_squash_lifetime", 90.0f), 10f, 180f);
            s.FakeSquashMinDist = Math.Max(ItemCatalog.SquashDetectionRadius + 130f, Kv1.Float(values, "schizo_squash_min_dist", 520f));
            s.FakeSquashMaxDist = Math.Max(s.FakeSquashMinDist + 200f, Kv1.Float(values, "schizo_squash_max_dist", 1750f));
            s.FakeSquashHitPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_squash_hit_penalty", 3f)), 0, 25);
            s.BigBobMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_bigbob_min_nanaya_stacks", 60f)), 1, maxStacks);
            s.BigBobSpawnDelay = Math.Clamp(Kv1.Float(values, "schizo_bigbob_spawn_delay", 4.5f), 0.5f, 30f);
            s.BigBobSpawnMinDist = Math.Max(450f, Kv1.Float(values, "schizo_bigbob_spawn_min_dist", 1350f));
            s.BigBobSpawnMaxDist = Math.Max(s.BigBobSpawnMinDist + 200f, Kv1.Float(values, "schizo_bigbob_spawn_max_dist", 1950f));
            s.BigBobHitPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_bigbob_hit_penalty", 2f)), 0, 25);
            s.SkillObsessionGraceDuration = Math.Clamp(Kv1.Float(values, "schizo_skill_lock_grace", 1.0f), 0.25f, 5.0f);
            s.SkillObsessionActiveDuration = Math.Clamp(Kv1.Float(values, "schizo_skill_lock_duration", 4.5f), 1.0f, 15.0f);
            s.SkillObsessionPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_skill_lock_penalty", 4f)), 0, 25);
            s.MirrorControlsMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_mirror_min_nanaya_stacks", 80f)), 1, maxStacks);
            s.MirrorControlsWarnDuration = Math.Clamp(Kv1.Float(values, "schizo_mirror_warn", 1.0f), 0.25f, 5.0f);
            s.MirrorControlsActiveDuration = Math.Clamp(Kv1.Float(values, "schizo_mirror_duration", 3.5f), 1.0f, 12.0f);
            s.RoundCameraFlipChance = Math.Clamp(Kv1.Float(values, "schizo_round_flip_chance", 0.45f), 0f, 1f);
            s.RoundCameraFlipMinRound = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_round_flip_min_round", 6f)), 1, 20);
            s.RoundCameraFlipGuaranteeRound = Math.Max(s.RoundCameraFlipMinRound, (int)MathF.Round(Kv1.Float(values, "schizo_round_flip_guarantee_round", 9f)));
            s.SilhouetteGazeDuration = Math.Clamp(Kv1.Float(values, "schizo_silhouette_duration", 9.0f), 3.0f, 20.0f);
            s.SilhouetteGazeAwayNeed = Math.Clamp(Kv1.Float(values, "schizo_silhouette_away_need", 1.8f), 0.5f, 6.0f);
            s.SilhouetteGazeSafeCamDist = Math.Max(600f, Kv1.Float(values, "schizo_silhouette_safe_dist", 1350f));
            s.MansionFlashbackMinDuration = Math.Clamp(Kv1.Float(values, "schizo_mansion_flash_min", 4.5f), 1.5f, 15.0f);
            s.MansionFlashbackMaxDuration = Math.Max(s.MansionFlashbackMinDuration, Kv1.Float(values, "schizo_mansion_flash_max", 6.5f));
            s.BloodEclipseMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_blood_eclipse_min_stacks", 65f)), 1, maxStacks);
            s.BloodEclipseDuration = Math.Clamp(Kv1.Float(values, "schizo_blood_eclipse_duration", 7.5f), 2.5f, 18.0f);
            s.AnemiaDuration = Math.Clamp(Kv1.Float(values, "schizo_anemia_duration", 6.5f), 2.0f, 16.0f);
            s.AnemiaGraceDuration = Math.Clamp(Kv1.Float(values, "schizo_anemia_grace", 1.2f), 0.3f, 5.0f);
            s.AnemiaTickInterval = Math.Clamp(Kv1.Float(values, "schizo_anemia_tick_interval", 1.6f), 0.4f, 6.0f);
            s.AnemiaMaxGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_anemia_max_gain", 3f)), 1, 10);
            s.StreetBlackoutMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_blackout_min_stacks", 65f)), 1, maxStacks);
            s.StreetBlackoutDuration = Math.Clamp(Kv1.Float(values, "schizo_blackout_duration", 7.5f), 3.0f, 18.0f);
            s.StreetBlackoutSafeRadius = Math.Max(120f, Kv1.Float(values, "schizo_blackout_safe_radius", 215f));
            s.StreetBlackoutHoldNeed = Math.Clamp(Kv1.Float(values, "schizo_blackout_hold_need", 1.45f), 0.4f, 4.0f);
            s.StreetBlackoutPenaltyStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_blackout_penalty", 2f)), 0, 10);
            s.HostileAlliesMinNanayaStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_hostile_allies_min_stacks", 50f)), 1, maxStacks);
            s.HostileAlliesTriggerRadius = Math.Max(400f, Kv1.Float(values, "schizo_hostile_allies_trigger_radius", 2600f));
            s.HostileAlliesGraceDuration = Math.Clamp(Kv1.Float(values, "schizo_hostile_allies_grace", 1.5f), 0.25f, 5.0f);
            s.HostileAlliesDuration = Math.Clamp(Kv1.Float(values, "schizo_hostile_allies_duration", 9.0f), 2.5f, 20.0f);
            s.HostileAlliesMaxGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "schizo_hostile_allies_max_gain", 5f)), 0, 20);
            return d;
        }

        public override bool IsInstantToggle => true;
        public override bool IsPassiveFor(Unit caster) => Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.TrueTohno;
        public override bool CanUseWhileStunned => true;
        public override bool UsableInBuyPhase => true;
        internal override bool BypassesOrderBuffer => Evolution != TohnoEvolution.TrueTohno;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool IsHiddenFromMapActive(Unit caster) => QteTrial.Active || VoidTrial.IsActive;
        internal override bool IsComboProtectedActive(Unit caster) => QteTrial.Active || VoidTrial.IsActive || IsAnyAwakeningActive;
        internal override bool PausesDefeatTimer(Unit caster) => QteTrial.Active || IsAnyAwakeningActive;
        internal override bool IsComboAnchoredActive(Unit caster) => QteTrial.Active || VoidTrial.IsActive || IsAnyAwakeningActive;
        internal override bool BlocksActions(Unit caster) => QteTrial.Active || IsAnyAwakeningActive;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            (QteTrial.Active && order.Kind != OrderKind.QteInput) || IsAnyAwakeningActive;

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (sim != null && caster != null && caster.IsAlive && !caster.IsStunned
                && !caster.HasActionBlocker && !caster.IsComboProtected)
            {
                if (order.Kind == OrderKind.Cast && !order.ForMaster
                    && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count
                    && sim.IsSlotVisible(caster, order.AbilityIndex))
                {
                    var ab = sim.ActiveForm(caster, order.AbilityIndex);
                    if (ab != null && !ab.IsPassiveFor(caster) && ab.CanUseInCurrentState(sim, caster)
                        && Schizophrenia.TryInterceptSkillObsessionCast(sim, caster, this))
                    {
                        return true;
                    }
                }
                if (order.Kind == OrderKind.UseItem && !caster.IsSilenced
                    && order.AbilityIndex >= 0 && order.AbilityIndex < ItemCatalog.MainSlotCount)
                {
                    var slot = caster.inventory[order.AbilityIndex];
                    if (!slot.IsEmpty && ItemCatalog.IsActive(slot.Id) && slot.IsReady
                        && sim.SharedCooldownRemaining(caster, slot.Id) <= 0f
                        && Schizophrenia.TryInterceptSkillObsessionCast(sim, caster, this))
                    {
                        return true;
                    }
                }
            }
            return base.TryInterceptOrder(sim, caster, order);
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (VoidTrial.IsActive)
            {
                if (order.Kind == OrderKind.Move)
                    VoidTrial.SetMovementIntent(order.RequestsCrouch, order.RequestsSprint);
                else if (order.Kind == OrderKind.Stop)
                    VoidTrial.SetMovementIntent(false, false);
            }
            return base.OnOwnerOrder(sim, caster, order);
        }

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            VoidTrial.IsActive ? VoidTrial.MoveSpeedDelta : 0f;

        float IPassiveStatsAbility.VisionRadiusBonus(Unit owner) => BaseVisionRadius - Simulation.HeroVisionRange;

        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (VoidTrial.IsActive && !TohnoShikiCombo.IsActive(owner))
            {
                profile = VisionProfile.Circle(Math.Min(baseRadius, TohnoVoidTrial.VoidGlassesOnVisionRadius), unobstructed: false);
                return true;
            }
            profile = default;
            return false;
        }

        bool ICaptureZoneExcludedAbility.IsExcludedFromCaptureZone(Unit caster) =>
            QteTrial.Active || VoidTrial.IsActive || IsAnyAwakeningActive
            || TrueTohnoCombo.Of(caster)?.IsMasterExecution == true;

        bool IVoidTrialAbility.IsVoidTrialActive(Unit caster) => VoidTrial.IsActive;

        bool IVoidTrialAbility.AllowsAbilityDuringVoidTrial(Unit caster, Ability ability) =>
            VoidTrial.IsSearching && ability is TohnoShikiCombo;

        bool IVoidTrialAbility.TryGetVoidTrialState(Unit caster, out VoidTrialViewState state) =>
            VoidTrial.TryBuildViewState(caster, this, out state);

        int IVoidTrialAbility.CopyVoidTrailPoints(Unit caster, Span<Vector2> buffer) =>
            VoidTrial.CopyWaypoints(buffer);

        int IVoidTrialAbility.CopyVoidPhantoms(Unit caster, Span<VoidPhantomViewState> buffer) =>
            VoidTrial.CopyPhantoms(buffer);

        int IVoidTrialAbility.CopyVoidGuideEchoes(Unit caster, Span<VoidGuideEchoViewState> buffer) =>
            VoidTrial.CopyGuideEchoes(buffer);

        int IVoidTrialAbility.CopyVoidFakeDoors(Unit caster, Span<VoidFakeDoorViewState> buffer) =>
            VoidTrial.CopyFakeDoors(buffer);

        int IVoidTrialAbility.CopyVoidShards(Unit caster, Span<VoidShardViewState> buffer) =>
            VoidTrial.CopyShards(buffer);

        int IVoidTrialAbility.CopyVoidDecoyShards(Unit caster, Span<VoidDecoyShardViewState> buffer) =>
            VoidTrial.CopyDecoyShards(buffer);

        int IVoidTrialAbility.CopyVoidSequenceDoors(Unit caster, Span<VoidSequenceDoorViewState> buffer) =>
            VoidTrial.CopySequenceDoors(buffer);

        // Round 8 Void Trial triggers automatically in live matches when Tohno is on the 3rd (Schizophrenic) route.
        bool IVoidTrialAbility.TryEnterRound8Event(Simulation sim, Unit caster) =>
            CanTrackEvolution(caster) && SchizoRouteActive && Evolution == TohnoEvolution.None && VoidTrial.TryEnter(sim, caster, this, forceSandbox: false);

        void IVoidTrialAbility.OnRound8DuelFinished(Simulation sim, Unit caster, float escapeSeconds)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !VoidTrial.IsActive) return;
            VoidTrial.BeginDuelEndedEscapeCountdown(escapeSeconds);
        }

        bool IVoidTrialAbility.TryGetVoidEscapeRemaining(Unit caster, out float remaining)
        {
            if (VoidTrial.IsActive)
            {
                remaining = VoidTrial.TimeRemaining;
                return true;
            }
            remaining = 0f;
            return false;
        }

        void IVoidTrialAbility.ExitVoidTrialImmediate(Simulation sim, Unit caster)
        {
            if (VoidTrial.IsActive)
                VoidTrial.ExitImmediate(sim, caster);
        }

        bool IVoidTrialAbility.TryGetRound10MansionEventChance(Simulation sim, Unit caster, out float chancePercent)
        {
            if (!CanTrackEvolution(caster) || !SchizoRouteActive || Evolution != TohnoEvolution.None)
            {
                chancePercent = 0f;
                return false;
            }
            chancePercent = ComputeTohnoMansionEventChance(sim, caster);
            return true;
        }

        bool IVoidTrialAbility.HasMansionFullVision(Unit caster) =>
            caster != null && (TohnoShikiCombo.IsLockedOn(caster) || SchizoRouteActive);

        void IVoidTrialAbility.GetMansionFinaleDurations(out float defeatDuration, out float victoryDuration)
        {
            defeatDuration = TohnoQteTrial.GetIntroDuration(TohnoQteOpponent.TohnoLastArcMovie)
                + TohnoQteTrial.GetOutroWinDuration(TohnoQteOpponent.TohnoLastArcMovie);
            victoryDuration = TohnoQteTrial.GetIntroDuration(TohnoQteOpponent.TohnoInterceptMovie)
                + TohnoQteTrial.GetOutroWinDuration(TohnoQteOpponent.TohnoInterceptMovie);
        }

        void IVoidTrialAbility.PrepareForForcedMansionEvent(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster)) return;
            if (VoidTrial.IsActive) VoidTrial.ExitImmediate(sim, caster);
            QteTrial.Reset();
            PureNanayaAwakeningTicks = 0;
            SatsujinkiAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;
            MansionEventReached = false;
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true);

            bool wasEvolved = Evolution != TohnoEvolution.None;
            if (wasEvolved)
            {
                Evolution = TohnoEvolution.None;
                NanayaStance = false;
                TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
            }

            if (!SchizoRouteActive)
            {
                if (TohnoStacks < SchizoRouteMinStacks)
                    TohnoStacks = SchizoRouteMinStacks;
                if (NanayaStacks(caster) < SchizoRouteMinStacks)
                    NanayaBaseStacks = Math.Max(NanayaBaseStacks, SchizoRouteMinStacks - NanayaFloor(caster));
                EnterSchizoRoute(sim, caster);
            }

            if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo eyes
                && (wasEvolved || eyes.PermanentVisionRadius <= eyes.MinVisionRadius + 1f))
            {
                eyes.RestoreVisionRadius(caster, eyes.StartVisionRadius - eyes.PermanentVisionRadius, clearCooldown: true);
            }
        }

        void IVoidTrialAbility.OnMansionEventStarted(Simulation sim, Unit caster, bool isTriggerUnit)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster) || !caster.IsAlive) return;
            PureNanayaAwakeningTicks = 0;
            SatsujinkiAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;
            if (!isTriggerUnit && !SchizoRouteActive) return;
            MansionEventReached = true;
            Schizophrenia.AutoTriggersEnabled = false;
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true);
            SchizoPassiveNanayaElapsed = 0f;
            SchizoRoundDamageAccum = 0f;
            SchizoRoundDamageBonusGranted = false;
            SchizoRoundKillBonusGranted = false;
            MysticEyesStackTimer = 0f;
            PassiveTohnoStackTimer = 0f;
            TohnoShikiCombo.Of(caster)?.LockMysticEyesForMansionEvent(sim, caster);
        }

        void IVoidTrialAbility.OnMansionEventEnded(Simulation sim, Unit caster, int mansionOutcome, bool isTriggerUnit, bool restarted, bool immediateAwakening)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster)) return;
            TohnoShikiCombo.Of(caster)?.UnlockMysticEyesAfterMansionEvent(sim, caster);
            if ((isTriggerUnit || SchizoRouteActive) && Evolution == TohnoEvolution.None)
            {
                if (restarted)
                {
                    MansionEventReached = false;
                    Schizophrenia.AutoTriggersEnabled = SchizoRouteActive;
                }
                else if (mansionOutcome > 0)
                    CompleteEvolution(sim, caster, TohnoEvolution.Satsujinki,
                        playAwakening: immediateAwakening,
                        deferAwakeningToNextRound: !immediateAwakening);
                else if (mansionOutcome == 0)
                    CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: false);
            }
        }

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

        bool ILocalIllusionAbility.TryGetLocalIllusionState(Unit caster, out LocalIllusionState state)
        {
            if (IsSatsujinkiAwakening && caster != null && caster.IsAlive)
            {
                var sample = SatsujinkiAwakeningSchedule.Sample(SatsujinkiAwakeningElapsed);
                state = new LocalIllusionState(
                    active: sample.InProc,
                    replacePropsWithChairs: false,
                    chairStrain01: 0f,
                    chairsStacksGained: 0,
                    chairsStacksMax: Schizophrenia.ChairMaxStacks,
                    audioMuffle01: sample.AudioMuffle01,
                    heartbeatIntensity01: sample.HeartbeatIntensity01,
                    heartbeatCalming: false,
                    hasPhantomMinimap: false,
                    phantomMinimapPos: default,
                    hasPhantomUnit: false,
                    phantomUnitPos: default,
                    phantomMimicUnitId: -1,
                    phantomUnitAlpha: 0f,
                    hostileDisguiseUnitId: -1,
                    paranoiaStrain01: 0f,
                    cursorPullActive: false,
                    cursorPullTargetPos: default,
                    cursorPullStrength01: 0f,
                    cameraFocusActive: false,
                    cameraFocusPos: default,
                    cameraFocusZoom: 1f,
                    cameraFocusWeight: 0f,
                    deathLinesIntensity01: 0f,
                    hasDeathLinesTarget: false,
                    deathLinesTargetPos: default,
                    fieldQteActive: false,
                    fieldQteBlocksSkillKeys: false,
                    fieldQteExpectedKey: QteKey.None,
                    fieldQteProgress: 0f,
                    fieldQteSweetSpot: 0.72f,
                    fieldQteLastJudge: QteJudge.None,
                    fieldQteJudgeSeq: 0,
                    fieldQteWorldAnchor: default,
                    fieldQteHasWorldAnchor: false,
                    hint: LocalIllusionHint.None,
                    hintProgress01: 0f,
                    chromaticShift01: sample.Chromatic01,
                    schizoRouteAmbient: false,
                    madnessLevel01: sample.Madness01 * sample.ProcEnvelope01,
                    worldDerealization01: sample.SchizoDereal01,
                    glassesOffActive: sample.InProc,
                    snapAtmosphere: true);
                return true;
            }
            return Schizophrenia.TryBuildIllusionState(caster, this, out state);
        }

        bool ILocalIllusionAbility.TryHandleFieldQteInput(Simulation sim, Unit caster, QteKey key) =>
            Schizophrenia.TryHandleFieldQteInput(sim, caster, this, key);

        void ILocalIllusionAbility.OnHallucinationSquashLanded(Simulation sim, Unit owner, bool hitOwner, bool directHit, bool isBigBob, Vector2 landPos) =>
            Schizophrenia.OnHallucinationSquashLanded(sim, owner, this, hitOwner, directHit, isBigBob, landPos);

        bool ILocalIllusionAbility.RevealsInvisibleStalkers(Unit caster) =>
            TohnoShikiCombo.IsActive(caster);

        bool ILocalIllusionAbility.AllowsFriendlyFire(Unit caster) =>
            caster != null && caster.IsAlive
            && Evolution == TohnoEvolution.None
            && !QteTrial.Active
            && !MansionEventReached
            && Schizophrenia.IsFriendlyFireActive;

        void ICastAndItemObserver.OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability)
        {
            if (owner == null || caster != owner) return;
            Schizophrenia.OnOwnerAbilityCastStarted(sim, owner, ability, this);
        }

        internal override void OnOwnerOtherCastExecute(Simulation sim, Unit caster, Ability executed)
        {
            if (!CanTrackEvolution(caster) || executed == null) return;
            Schizophrenia.OnOwnerAbilityCastExecuted(sim, caster, executed, this);
            if (sim != null && sim.IsAuthority && Evolution == TohnoEvolution.None
                && !IsSchizophreniaSuppressed(sim) && IsStackTrackedSkill(executed))
            {
                int idx = caster.abilities.IndexOf(executed);
                if ((uint)idx < 32u)
                    PendingHitStackMask |= 1u << idx;
            }
        }

        static bool IsStackTrackedSkill(Ability ability) =>
            ability is TohnoShikiQ || ability is TohnoShikiW || ability is TohnoShikiE || ability is TohnoShikiR
            || ability is NanayaQ || ability is NanayaW || ability is NanayaE || ability is NanayaR
            || ability is NanayaQ2 || ability is NanayaE2 || ability is NanayaF || ability is NanayaCombo;

        internal static void NotifySkillHit(Simulation sim, Unit caster, Unit target, Ability sourceAbility)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster) || target == null || sourceAbility == null)
                return;
            if (target == caster || !sim.AreHostile(caster, target) || target.Kind != UnitKind.Hero)
                return;
            var d = Of(caster);
            if (d == null || d.Evolution != TohnoEvolution.None || d.IsSchizophreniaSuppressed(sim))
                return;
            int idx = caster.abilities.IndexOf(sourceAbility);
            if ((uint)idx >= 32u)
                return;
            uint bit = 1u << idx;
            if ((d.PendingHitStackMask & bit) == 0u)
                return;
            d.PendingHitStackMask &= ~bit;
            d.RecordCastStacks(sim, caster, sourceAbility, target);
        }

        void RecordCastStacks(Simulation sim, Unit caster, Ability ability, Unit target = null)
        {
            if (ability == null || IsSchizophreniaSuppressed(sim)) return;
            if (ability is TohnoShikiQ || ability is TohnoShikiW || ability is TohnoShikiE || ability is TohnoShikiR)
            {
                if (TohnoCastGain > 0) ModifyTohnoStacks(TohnoCastGain);
                if (SchizoRouteActive)
                    DisguiseStacks.Apply(TohnoCastGain, -TohnoCastNanayaPenalty, NanayaFloor(caster), MaxStacks, EvolutionStackDiff - 2);
                else if (TohnoCastNanayaPenalty > 0)
                {
                    int penalty = TohnoCastNanayaPenalty;
                    if (target != null && target.Id == lastKillVictimId && sim.Tick == lastKillStackTick)
                        penalty = Math.Min(penalty, Math.Max(0, preKillNanayaBase));
                    if (penalty > 0)
                        ModifyNanayaStacks(caster, -penalty);
                }
                CheckAutoEvolution(sim, caster, deferPureNanayaAwakening: true);
                return;
            }
            if (ability is NanayaQ || ability is NanayaW || ability is NanayaE || ability is NanayaR
                || ability is NanayaQ2 || ability is NanayaE2 || ability is NanayaF || ability is NanayaCombo)
            {
                if (SchizoRouteActive)
                    DisguiseStacks.Apply(0, NanayaCastGain, NanayaFloor(caster), MaxStacks, EvolutionStackDiff - 2);
                else if (NanayaCastGain > 0)
                    ModifyNanayaStacks(caster, NanayaCastGain);
                CheckAutoEvolution(sim, caster, deferPureNanayaAwakening: true);
            }
        }

        void ICastAndItemObserver.OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId) { }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (sim != null && sim.IsAuthority && caster != null && Evolution == TohnoEvolution.None
                && !IsSchizophreniaSuppressed(sim)
                && Schizophrenia.ActiveKind == TohnoSchizoKind.FakeGank)
            {
                Schizophrenia.StepFakeGankAfterDashes(sim, caster, this);
            }
        }

        static TohnoShikiD ActiveFakeGankOwner(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return null;
            var d = Of(caster);
            return d != null && d.Evolution == TohnoEvolution.None && !d.IsSchizophreniaSuppressed(sim)
                && d.Schizophrenia.ActiveKind == TohnoSchizoKind.FakeGank
                ? d
                : null;
        }

        internal static void NotifyFakeGankCircleHit(Simulation sim, Unit caster, Vector2 center, float radius)
        {
            if (ActiveFakeGankOwner(sim, caster) is TohnoShikiD d)
                d.Schizophrenia.TryHitFakeGankCircle(sim, caster, d, center, radius);
        }

        internal static void NotifyFakeGankConeHit(Simulation sim, Unit caster, Vector2 origin, Vector2 forward, float radius, float angleDeg)
        {
            if (ActiveFakeGankOwner(sim, caster) is TohnoShikiD d)
                d.Schizophrenia.TryHitFakeGankCone(sim, caster, d, origin, forward, radius, angleDeg);
        }

        internal static void NotifyFakeGankSegmentHit(Simulation sim, Unit caster, Vector2 from, Vector2 to, float radius)
        {
            if (ActiveFakeGankOwner(sim, caster) is TohnoShikiD d)
                d.Schizophrenia.TryHitFakeGankSegment(sim, caster, d, from, to, radius);
        }

        internal static void NotifyFakeGankDashStep(Simulation sim, Unit caster, DashState dash, Vector2 from, Vector2 to)
        {
            if (ActiveFakeGankOwner(sim, caster) is TohnoShikiD d)
                d.Schizophrenia.TryHitFakeGankDashStep(sim, caster, d, dash, from, to);
        }

        internal static void NotifyFakeGankProjectileStep(Simulation sim, Unit caster, Projectile proj, Vector2 from, Vector2 to)
        {
            if (ActiveFakeGankOwner(sim, caster) is TohnoShikiD d)
                d.Schizophrenia.TryHitFakeGankProjectileStep(sim, caster, d, proj, from, to);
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

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state) =>
            TryGetResourceBar(caster, out state, isOwnerViewer: true);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state, bool isOwnerViewer)
        {
            if (!CanTrackEvolution(caster) || Evolution != TohnoEvolution.None || MansionEventReached)
            {
                state = default;
                return false;
            }
            if (SchizoRouteActive)
            {
                if (!isOwnerViewer)
                {
                    state = new ResourceBarState(ResourceBarStyle.Tohno, DisguiseStacks.Tohno, 0f, MaxStacks, stepTick: 25f);
                    return true;
                }
                int floor = NanayaFloor(caster);
                int stacks = NanayaStacks(caster);
                float interval = MathF.Max(0.1f, CurrentSchizoPassiveInterval(caster));
                float remaining = stacks < MaxStacks
                    ? MathF.Max(0f, interval - SchizoPassiveNanayaElapsed)
                    : 0f;
                bool tickRunning = stacks < MaxStacks && IsSchizoPassiveTickRunning(caster.ownerSim, caster);
                state = new ResourceBarState(
                    ResourceBarStyle.Nanaya,
                    value: stacks,
                    reserve: Math.Clamp(SchizoPassiveNanayaElapsed, 0f, interval),
                    max: MaxStacks,
                    t1: floor,
                    t2: MadnessTier1Stacks,
                    t3: MadnessTier2Stacks,
                    stepTick: interval,
                    cooldownRemaining: remaining,
                    tickRunning: tickRunning);
                return true;
            }
            state = new ResourceBarState(ResourceBarStyle.Tohno, TohnoStacks, 0f, MaxStacks, stepTick: 25f);
            return true;
        }

        public override bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state) =>
            TryGetSecondaryResourceBar(caster, out state, isOwnerViewer: true);

        public override bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state, bool isOwnerViewer)
        {
            if (!CanTrackEvolution(caster) || Evolution != TohnoEvolution.None || MansionEventReached)
            {
                state = default;
                return false;
            }
            if (SchizoRouteActive)
            {
                if (!isOwnerViewer)
                {
                    int dFloor = NanayaFloor(caster);
                    state = new ResourceBarState(ResourceBarStyle.Nanaya, DisguiseStacks.Nanaya(dFloor, MaxStacks), 0f, MaxStacks, t1: dFloor, stepTick: 25f);
                    return true;
                }
                float threshold = MathF.Max(1f, CurrentSchizoDamageThreshold());
                float dealt = Math.Clamp(SchizoRoundDamageAccum, 0f, threshold);
                float interval = CurrentSchizoPassiveInterval(caster);
                float nextTickRem = NanayaStacks(caster) < MaxStacks
                    ? MathF.Max(0f, interval - SchizoPassiveNanayaElapsed)
                    : 0f;
                int bonusMask = (SchizoRoundDamageBonusGranted ? 1 : 0) | (SchizoRoundKillBonusGranted ? 2 : 0);
                state = new ResourceBarState(
                    ResourceBarStyle.Bloodlust,
                    value: dealt,
                    reserve: bonusMask,
                    max: threshold,
                    t1: SchizoPassiveKillBonusCd,
                    t2: interval,
                    t3: EffectiveSchizoPassiveBaseCooldown,
                    stepTick: SchizoPassiveMaxBaseInterval,
                    cooldownRemaining: nextTickRem);
                return true;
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
            || (SatsujinkiF.Of(caster) is SatsujinkiF sf && sf.Phase != SatsujinkiFPhase.None)
            || NanayaCombo.Of(caster)?.Active == true
            || TrueTohnoCombo.Of(caster)?.Active == true
            || TrueTohnoT.Of(caster)?.IsActive == true
            || PureNanayaCombo.Of(caster)?.Active == true;

        bool CanEnterQteTrial(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster) || !caster.IsAlive)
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
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster) || !caster.IsAlive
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
                NanayaQ2.Of(caster)?.CancelActive(sim, caster);
                NanayaE2.Of(caster)?.CancelActive(sim, caster);
                NanayaR.Of(caster)?.CancelActive(sim, caster);
                NanayaCombo.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoCombo.Of(caster)?.CancelActive(sim, caster);
                PureNanayaCombo.Of(caster)?.CancelActive(sim, caster);
                NanayaF.Of(caster)?.CancelActive(sim, caster);
                SatsujinkiF.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoT.Of(caster)?.CancelActive(sim, caster);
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
            PureNanayaAwakeningTicks = 0;
            SatsujinkiAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;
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
            SatsujinkiAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;
            PureNanayaAwakeningTicks = 1;
        }

        void StartSatsujinkiAwakening(Unit caster)
        {
            caster.ClearPendingItem();
            caster.ClearPendingCast();
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearBufferedOrders();
            PureNanayaAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;
            SatsujinkiAwakeningTicks = 1;
        }

        internal void CompleteEvolution(Simulation sim, Unit caster, TohnoEvolution evo, bool playAwakening = false, bool deferAwakeningToNextRound = false)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster) || evo == TohnoEvolution.None)
                return;

            Evolution = evo;
            PendingHitStackMask = 0u;
            SchizoRouteActive = false;
            MansionEventReached = false;
            SchizoPassiveBaseCooldown = 0f;
            SchizoPassiveNanayaElapsed = 0f;
            SchizoRoundsCount = 0;
            SchizoLastCountedRound = 0;
            SchizoRoundDamageAccum = 0f;
            SchizoRoundDamageBonusGranted = false;
            SchizoRoundKillBonusGranted = false;
            VoidMansionEscaped = false;
            Schizophrenia.AutoTriggersEnabled = false;
            TohnoShikiTalents.SyncEvolutionTalents(caster, evo);
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true, resetMatchFlags: true);

            if (evo == TohnoEvolution.Satsujinki)
            {
                PureNanayaAwakeningTicks = 0;
                if (sim.HideSecretSoloSandboxContent)
                {
                    playAwakening = false;
                    deferAwakeningToNextRound = false;
                }

                NanayaF.Of(caster)?.CancelActive(sim, caster);
                if (caster.Casting is NanayaF)
                    sim.CancelCast(caster, startCooldown: false);

                if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo eyesSaju)
                {
                    if ((playAwakening || deferAwakeningToNextRound) && TohnoShikiCombo.IsActive(caster))
                        eyesSaju.PutGlassesOn(sim, caster, startCooldown: false);
                    eyesSaju.CooldownRemaining = Math.Min(eyesSaju.CooldownRemaining, eyesSaju.EffectiveCooldown(caster));
                    if (TohnoMysticEyesModifier.Of(caster) is TohnoMysticEyesModifier eyesMod)
                    {
                        eyesMod.VisionDecayPerSecond = eyesSaju.EffectiveVisionDecayPerSecond(caster);
                        eyesMod.OutgoingDamagePct = eyesSaju.EffectiveOutgoingDamagePercent(caster);
                        eyesMod.MoveSpeedPct = eyesSaju.EffectiveMoveSpeedPercent(caster);
                    }
                }

                if (deferAwakeningToNextRound)
                {
                    SatsujinkiAwakeningTicks = 0;
                    PendingSatsujinkiAwakening = true;
                }
                else if (playAwakening)
                {
                    StartSatsujinkiAwakening(caster);
                }
                else
                {
                    SatsujinkiAwakeningTicks = 0;
                    PendingSatsujinkiAwakening = false;
                    EnsureSatsujinkiMasterKilled(sim, caster);
                }

                if (!playAwakening && !deferAwakeningToNextRound)
                    EmitSelfCue(sim, caster, CueEvolveSatsujinki);
                return;
            }

            SatsujinkiAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;

            if (evo == TohnoEvolution.PureNanaya)
            {
                NanayaStance = true;

                if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo combo)
                {
                    if (TohnoShikiCombo.IsActive(caster))
                        combo.PutGlassesOn(sim, caster, startCooldown: false, forceUnlock: true);
                    combo.ResetVisionDebuff(caster);
                }

                TohnoShikiW.Of(caster)?.CancelActive(sim, caster);
                TohnoShikiE.Of(caster)?.CancelActive(sim, caster);
                TohnoShikiR.Of(caster)?.CancelActive(sim, caster);
                NanayaCombo.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoCombo.Of(caster)?.CancelActive(sim, caster);
                TrueTohnoT.Of(caster)?.CancelActive(sim, caster);

                if (caster.Dash != null
                    && caster.Dash.AbilityIndex >= 0 && caster.Dash.AbilityIndex < caster.abilities.Count
                    && (caster.abilities[caster.Dash.AbilityIndex] is TohnoShikiQ
                        || caster.abilities[caster.Dash.AbilityIndex] is TohnoShikiW
                        || caster.abilities[caster.Dash.AbilityIndex] is TohnoShikiE
                        || caster.abilities[caster.Dash.AbilityIndex] is TohnoShikiR))
                {
                    sim.EndDash(caster, DashEnd.Interrupted);
                }

                if (caster.Casting is TohnoShikiQ || caster.Casting is TohnoShikiW
                    || caster.Casting is TohnoShikiE || caster.Casting is TohnoShikiR
                    || caster.Casting is TohnoShikiCombo || caster.Casting is NanayaCombo
                    || caster.Casting is TrueTohnoCombo || caster.Casting is TrueTohnoT)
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
                        eyesMod.OutgoingDamagePct = eyes.EffectiveOutgoingDamagePercent(caster);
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

        public readonly struct TohnoMansionChanceBreakdown
        {
            public readonly float BaseChancePct;
            public readonly float RoundDiffPct;
            public readonly float SchizoRoundsPct;
            public readonly float ShardPct;
            public readonly float VoidEscapePct;
            public readonly float MadnessPct;
            public readonly float LowVisionPct;
            public readonly float TotalChancePct;

            public TohnoMansionChanceBreakdown(
                float baseChancePct,
                float roundDiffPct,
                float schizoRoundsPct,
                float shardPct,
                float voidEscapePct,
                float madnessPct,
                float lowVisionPct,
                float totalChancePct)
            {
                BaseChancePct = baseChancePct;
                RoundDiffPct = roundDiffPct;
                SchizoRoundsPct = schizoRoundsPct;
                ShardPct = shardPct;
                VoidEscapePct = voidEscapePct;
                MadnessPct = madnessPct;
                LowVisionPct = lowVisionPct;
                TotalChancePct = totalChancePct;
            }
        }

        internal static float CurrentMysticEyesVisionRadius(Unit caster)
        {
            var combo = TohnoShikiCombo.Of(caster);
            if (combo == null) return DefaultBaseVisionRadius;
            var mod = TohnoMysticEyesModifier.Of(caster);
            return mod != null && mod.Active ? mod.CurrentVisionRadius : combo.PermanentVisionRadius;
        }

        public TohnoMansionChanceBreakdown ComputeTohnoMansionEventChanceBreakdown(Simulation sim, Unit caster)
        {
            if (!SchizoRouteActive || Evolution != TohnoEvolution.None || caster == null)
                return default;

            int ownScore = sim != null && sim.Rounds.Enabled ? sim.Rounds.ScoreOf(caster.Team) : 0;
            int enemyScore = sim != null && sim.Rounds.Enabled ? sim.Rounds.ScoreOf(1 - caster.Team) : 0;
            int deficit = Math.Clamp(enemyScore - ownScore, 0, MaxRoundDiffBonusRounds);
            float roundDiffPct = deficit * ChancePerRoundDiffPercent;

            int schizoRounds = Math.Max(0, SchizoRoundsCount);
            float schizoRoundsPct = schizoRounds * ChancePerSchizoRoundPercent;

            int shards = Math.Clamp(MemoryShardsCollected, 0, MaxMemoryShards);
            float shardPct = shards * ChancePerShardPercent;

            float voidEscapePct = VoidMansionEscaped ? VoidEscapeChancePercent : 0f;

            int nanaya = NanayaStacks(caster);
            float madnessPct = nanaya >= MadnessTier2Stacks
                ? MadnessTier2ChancePercent
                : (nanaya >= MadnessTier1Stacks ? MadnessTier1ChancePercent : 0f);

            float vision = CurrentMysticEyesVisionRadius(caster);
            float lowVisionPct = vision < LowVisionThreshold ? LowVisionChancePercent : 0f;

            float baseChancePct = BaseMansionChancePercent;

            float total = Math.Clamp(
                baseChancePct + roundDiffPct + schizoRoundsPct + shardPct + voidEscapePct + madnessPct + lowVisionPct,
                0f, 100f);

            return new TohnoMansionChanceBreakdown(
                baseChancePct,
                roundDiffPct,
                schizoRoundsPct,
                shardPct,
                voidEscapePct,
                madnessPct,
                lowVisionPct,
                total);
        }

        public float ComputeTohnoMansionEventChance(Simulation sim, Unit caster) =>
            ComputeTohnoMansionEventChanceBreakdown(sim, caster).TotalChancePct;

        internal void AddMemoryShard(Simulation sim, Unit caster)
        {
            if (MemoryShardsCollected < MaxMemoryShards)
                MemoryShardsCollected++;
        }

        internal void MarkVoidMansionEscaped(Simulation sim, Unit caster)
        {
            VoidMansionEscaped = true;
        }

        public float EffectiveSchizoPassiveBaseCooldown =>
            SchizoPassiveBaseCooldown > 0.1f
                ? Math.Clamp(SchizoPassiveBaseCooldown, SchizoPassiveMinInterval, SchizoPassiveMaxBaseInterval)
                : Math.Clamp(SchizoPassiveBaseInterval, SchizoPassiveMinInterval, SchizoPassiveMaxBaseInterval);

        public float CurrentSchizoDamageThreshold() =>
            SchizoPassiveDamageBase + Math.Max(0, SchizoRoundsCount) * SchizoPassiveDamagePerRound;

        public float CurrentSchizoPassiveInterval(Unit caster)
        {
            float baseCd = EffectiveSchizoPassiveBaseCooldown;
            int nanaya = caster != null ? NanayaStacks(caster) : SchizoRouteMinStacks;
            int nanayaSteps = Math.Max(0, nanaya - SchizoRouteMinStacks) / 10;
            float effective = baseCd
                - Math.Max(0, SchizoRoundsCount) * SchizoPassiveRoundReduction
                - nanayaSteps * SchizoPassivePer10NanayaReduction;
            return Math.Clamp(effective, SchizoPassiveMinInterval, SchizoPassiveMaxBaseInterval);
        }

        internal void AddSchizoPassiveBaseCooldown(float bonusSeconds)
        {
            if (!(bonusSeconds > 0f)) return;
            float cur = EffectiveSchizoPassiveBaseCooldown;
            SchizoPassiveBaseCooldown = Math.Clamp(cur + bonusSeconds, SchizoPassiveMinInterval, SchizoPassiveMaxBaseInterval);
        }

        internal void EnterSchizoRoute(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || sim.HideSecretSoloSandboxContent || !CanTrackEvolution(caster) || Evolution != TohnoEvolution.None)
                return;
            if (SchizoRouteActive) return;
            SchizoRouteActive = true;
            DisguiseStacks.Seed(TohnoStacks, NanayaBaseStacks, NanayaFloor(caster), MaxStacks, EvolutionStackDiff - 2);
            PendingHitStackMask = 0u;
            MansionEventReached = false;
            SchizoPassiveBaseCooldown = Math.Clamp(SchizoPassiveBaseInterval, SchizoPassiveMinInterval, SchizoPassiveMaxBaseInterval);
            SchizoPassiveNanayaElapsed = 0f;
            SchizoRoundsCount = 0;
            SchizoLastCountedRound = sim.Rounds.Enabled ? sim.Rounds.RoundNumber : 0;
            SchizoRoundDamageAccum = 0f;
            SchizoRoundDamageBonusGranted = false;
            SchizoRoundKillBonusGranted = false;
            VoidMansionEscaped = false;
            Schizophrenia.AutoTriggersEnabled = true;
            if (TohnoShikiCombo.Of(caster) is TohnoShikiCombo eyesSchizo
                && TohnoMysticEyesModifier.Of(caster) is TohnoMysticEyesModifier eyesMod
                && !eyesMod.LockedOn)
            {
                eyesMod.VisionDecayPerSecond = eyesSchizo.EffectiveVisionDecayPerSecond(caster);
            }
            EmitSelfCue(sim, caster, CueSchizoRouteEnter);
        }

        internal void CheckAutoEvolution(Simulation sim, Unit caster, bool allowWhileDead = false, bool deferPureNanayaAwakening = false)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(caster) || (!allowWhileDead && !caster.IsAlive))
                return;
            if (Evolution != TohnoEvolution.None || QteTrial.Active || VoidTrial.IsActive)
                return;
            if (sim.Rounds.TohnoMansionEvent.Active || sim.IsStartingForcedTohnoMansionEvent)
                return;

            // Once locked onto the 3rd (Schizophrenic) route, suppress Round 6 & ±30 diff auto-evolution
            // so Shiki stays on the route through Round 8 Void Trial & 80+/90+ Nanaya madness for Round 10 Mansion Event.
            // Reaching 100 (MaxStacks) Nanaya means Tohno lost control: terminate the route and auto-evolve into Pure Nanaya.
            if (SchizoRouteActive)
            {
                if (NanayaStacks(caster) >= MaxStacks)
                {
                    if (!deferPureNanayaAwakening && CanStartPureNanayaAwakeningNow(sim, caster, allowWhileDead))
                        CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: true);
                    return;
                }
                return;
            }

            int tohno = TohnoStacks;
            int nanaya = NanayaStacks(caster);
            bool beforeRound6 = !sim.Rounds.Enabled || sim.Rounds.RoundNumber < AutoEvolutionRound;

            // 3rd Route (Schizophrenic Route): >= 50 Tohno AND >= 50 Nanaya reached before AutoEvolutionRound
            // (disabled in live matches while SchizoRouteAutoEntryEnabled is false; still allowed in Solo Polygon when AllowSoloSecretShowcase is true).
            bool allowSchizoAutoEntry = SchizoRouteAutoEntryEnabled || (sim.IsSoloSandbox && !sim.HideSecretSoloSandboxContent);
            if (allowSchizoAutoEntry && !sim.HideSecretSoloSandboxContent && beforeRound6 && tohno >= SchizoRouteMinStacks && nanaya >= SchizoRouteMinStacks)
            {
                EnterSchizoRoute(sim, caster);
                return;
            }

            int diff = tohno - nanaya;

            if (diff >= EvolutionStackDiff)
            {
                CompleteEvolution(sim, caster, TohnoEvolution.TrueTohno);
                return;
            }

            if (-diff >= EvolutionStackDiff)
            {
                if (!deferPureNanayaAwakening && CanStartPureNanayaAwakeningNow(sim, caster, allowWhileDead))
                    CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: true);
                return;
            }

            if (sim.Rounds.Enabled && sim.Rounds.RoundNumber >= AutoEvolutionRound)
            {
                // Failing to enter the Schizophrenic Route before Round 6 breaks ties into Pure Nanaya.
                var evo = tohno > nanaya
                    ? TohnoEvolution.TrueTohno
                    : TohnoEvolution.PureNanaya;
                bool duelRound = sim.Rounds.Enabled && (sim.Rounds.Duel.IsActive || DuelState.IsEventRound(sim.Rounds.RoundNumber));
                if (evo == TohnoEvolution.PureNanaya)
                {
                    if (duelRound)
                        CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: false);
                    else if (CanStartPureNanayaAwakeningNow(sim, caster, allowWhileDead))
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
            if (target == caster || !sim.AreHostile(caster, target) || target.Kind != UnitKind.Hero)
                return;

            NotifySkillHit(sim, caster, target, sourceAbility);

            if (!HasTrueTohnoPowers(caster) || caster.ArePassivesDisabled)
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

        /// <summary>
        /// Directly adds pre-computed deferred Death-Line wounds (<see cref="TohnoDeferredDamageModifier.StoredDamage"/>)
        /// onto an enemy hero (e.g., healing/regeneration killed by Satsujinki's Mystic Eyes), capped at the target's MaxHealth.
        /// </summary>
        internal static float AddDirectDeferredDamage(Simulation sim, Unit caster, Unit target, float amount)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !(amount > 1e-4f))
                return 0f;
            if (!HasTrueTohnoPowers(caster) || caster.ArePassivesDisabled)
                return 0f;
            if (!target.IsAlive || target == caster || !sim.AreHostile(caster, target) || target.Kind != UnitKind.Hero)
                return 0f;

            var d = Of(caster);
            if (d == null) return 0f;

            var existing = TohnoDeferredDamageModifier.Of(target, caster);
            float already = existing != null ? existing.TotalDeferredDamage : 0f;
            float room = Math.Max(0f, target.MaxHealth - already);
            float add = MathF.Min(amount, room);
            if (add <= 1e-4f)
                return 0f;

            var mod = existing ?? sim.ApplyModifier<TohnoDeferredDamageModifier>(target, caster, 9999f);
            if (mod == null)
                return 0f;

            mod.SettleDelay = d.DeferredSettleDelay;
            mod.DecayDelay = d.DeferredDecayDelay;
            mod.DecayPctPerSec = d.DeferredDecayPctPerSec;
            mod.DecayDelayRemaining = d.DeferredDecayDelay;
            mod.StoredDamage += add;
            mod.PeakDamage = Math.Max(mod.PeakDamage, mod.TotalDeferredDamage);
            return add;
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
            || (SatsujinkiF.Of(caster) is SatsujinkiF sf && sf.Phase != SatsujinkiFPhase.None)
            || (NanayaQ2.Of(caster) is NanayaQ2 nq2 && nq2.IsActive)
            || (NanayaE2.Of(caster) is NanayaE2 ne2 && ne2.IsActive)
            || caster.Casting is NanayaQ2
            || caster.Casting is NanayaE2
            || (TrueTohnoT.Of(caster) is TrueTohnoT ttt && (ttt.IsActive || ttt.IsOurDash(caster)))
            || caster.Casting is TrueTohnoT;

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
                if (slot == this) return SatsujinkiF.Of(caster);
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
                else if (Evolution == TohnoEvolution.Satsujinki)
                {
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

            if (Evolution == TohnoEvolution.Satsujinki && slot is TohnoShikiCombo)
                return SatsujinkiF.Of(caster);

            return null;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!CanTrackEvolution(caster))
            {
                if (MysticEyesStackTimer != 0f) MysticEyesStackTimer = 0f;
                if (PassiveTohnoStackTimer != 0f) PassiveTohnoStackTimer = 0f;
                return;
            }

            if (IsSatsujinkiAwakening)
            {
                if (caster == null || !caster.IsAlive
                    || (sim != null && (sim.Rounds.Duel.IsPreFight || sim.Rounds.Duel.IsIntro || sim.IsBenchedInDuel(caster))))
                {
                    SatsujinkiAwakeningTicks = 0;
                    EnsureSatsujinkiMasterKilled(sim, caster);
                    return;
                }
                caster.MoveTarget = null;
                caster.AttackWardId = -1;

                if (SatsujinkiAwakeningElapsedTicks == SatsujinkiAwakeningMasterAppearTick && sim != null)
                {
                    var master = sim.GetMaster(caster);
                    if (master != null && !MasterCore.IsPermanentlyDead(master))
                    {
                        TrueTohnoCombo.ResolveMasterExecutionPlacement(
                            sim, caster.Position, caster.Facing,
                            out var dir, out var anchorPos, out var masterPos);
                        caster.Position = anchorPos;
                        for (int h = 0; h < caster.history.Length; h++) caster.history[h] = anchorPos;
                        Simulation.Face(caster, dir, instant: true);
                        if (MasterCore.PrepareForExecution(sim, master, masterPos, -dir))
                            EmitCue(sim, caster, CueSatsujinkiMasterAppear, masterPos);
                    }
                }

                if (SatsujinkiAwakeningTicks >= SatsujinkiAwakeningTotalTicks)
                {
                    SatsujinkiAwakeningTicks = 0;
                    caster.ClearPendingItem();
                    caster.ClearPendingCast();
                    caster.ClearBufferedOrders();
                    StartSatsujinkiMasterExecution(sim, caster);
                }
                else
                {
                    SatsujinkiAwakeningTicks++;
                }
                return;
            }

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

            if (sim != null && sim.IsAuthority && caster != null
                && sim.Rounds.TohnoMansionEvent.Active
                && (sim.Rounds.TohnoMansionEvent.TriggerUnitId == caster.Id || MansionEventReached || SchizoRouteActive))
            {
                MansionEventReached = true;
                if (caster.IsAlive && !TohnoShikiCombo.IsLockedOn(caster))
                    TohnoShikiCombo.Of(caster)?.LockMysticEyesForMansionEvent(sim, caster, applyMinFloor: false);
            }
            bool schizoSuppressed = IsSchizophreniaSuppressed(sim);

            if (caster != null && caster.IsAlive && Evolution == TohnoEvolution.None && !schizoSuppressed
                && TohnoShikiCombo.IsActive(caster) && MysticEyesStackInterval > 0.01f
                && MysticEyesTohnoGained < MysticEyesTohnoCap)
            {
                MysticEyesStackTimer += dt;
                while (MysticEyesStackTimer + 1e-5f >= MysticEyesStackInterval && MysticEyesTohnoGained < MysticEyesTohnoCap)
                {
                    MysticEyesStackTimer = Math.Max(0f, MysticEyesStackTimer - MysticEyesStackInterval);
                    if (sim != null && sim.IsAuthority)
                    {
                        MysticEyesTohnoGained++;
                        ModifyTohnoStacks(1);
                        if (SchizoRouteActive)
                            DisguiseStacks.Apply(1, 0, NanayaFloor(caster), MaxStacks, EvolutionStackDiff - 2);
                        CheckAutoEvolution(sim, caster);
                    }
                }
                if (MysticEyesTohnoGained >= MysticEyesTohnoCap)
                    MysticEyesStackTimer = 0f;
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

            if (sim != null && sim.IsAuthority && caster != null && SchizoRouteActive)
            {
                Schizophrenia.AutoTriggersEnabled = Evolution == TohnoEvolution.None && !schizoSuppressed;
            }

            if (sim != null && caster != null && caster.IsAlive && Evolution == TohnoEvolution.None && !schizoSuppressed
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
                        if (SchizoRouteActive)
                            DisguiseStacks.Apply(1, 0, NanayaFloor(caster), MaxStacks, EvolutionStackDiff - 2);
                        CheckAutoEvolution(sim, caster);
                    }
                }
            }
            else if (schizoSuppressed && PassiveTohnoStackTimer != 0f)
            {
                PassiveTohnoStackTimer = 0f;
            }

            StepSchizoPassiveNanaya(sim, caster, dt);

            if (sim != null && caster != null && Evolution == TohnoEvolution.None && !schizoSuppressed
                && (Schizophrenia.AutoTriggersEnabled || Schizophrenia.IsActive
                    || Schizophrenia.HasActiveFakeSquashes || Schizophrenia.HasActiveBigBob))
                Schizophrenia.Step(sim, caster, this, dt);
            else if (Schizophrenia.IsActive || Schizophrenia.HasActiveFakeSquashes
                || Schizophrenia.HasActiveBigBob || Schizophrenia.RoundCameraFlipped)
                Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true);

            if (sim != null && sim.IsAuthority && caster != null && Evolution == TohnoEvolution.None)
                CheckAutoEvolution(sim, caster);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            StepSchizoPassiveNanaya(sim, caster, dt);
        }

        internal bool IsSchizoPassiveTickRunning(Simulation sim, Unit caster) =>
            sim != null && CanTrackEvolution(caster) && Evolution == TohnoEvolution.None && SchizoRouteActive
            && !IsSchizophreniaSuppressed(sim) && !VoidTrial.IsActive && !QteTrial.Active
            && (!sim.Rounds.Enabled || (sim.Rounds.Active && !sim.Rounds.InBuyPhase))
            && !sim.Rounds.Duel.IsPreFight && !sim.Rounds.Duel.IsIntro;

        void StepSchizoPassiveNanaya(Simulation sim, Unit caster, float dt)
        {
            bool schizoSuppressed = IsSchizophreniaSuppressed(sim);
            if (IsSchizoPassiveTickRunning(sim, caster))
            {
                if (NanayaStacks(caster) < MaxStacks)
                {
                    float interval = CurrentSchizoPassiveInterval(caster);
                    SchizoPassiveNanayaElapsed += dt;
                    while (SchizoPassiveNanayaElapsed + 1e-5f >= interval && NanayaStacks(caster) < MaxStacks)
                    {
                        SchizoPassiveNanayaElapsed = MathF.Max(0f, SchizoPassiveNanayaElapsed - interval);
                        if (sim.IsAuthority)
                        {
                            ModifyNanayaStacks(caster, 1);
                            if (caster.IsAlive)
                                EmitSchizoCue(sim, caster, CueSchizoPulse, caster.Position);
                        }
                        interval = CurrentSchizoPassiveInterval(caster);
                    }
                    if (NanayaStacks(caster) >= MaxStacks)
                        SchizoPassiveNanayaElapsed = 0f;
                }
                else if (SchizoPassiveNanayaElapsed != 0f)
                {
                    SchizoPassiveNanayaElapsed = 0f;
                }
            }
            else if (schizoSuppressed && SchizoPassiveNanayaElapsed != 0f)
            {
                SchizoPassiveNanayaElapsed = 0f;
            }
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (sim == null || !sim.IsAuthority || !CanTrackEvolution(owner) || target == null || !(damage > 0f)) return;
            if (target != owner && sim.AreAllies(owner, target) && target.Kind == UnitKind.Hero)
            {
                Schizophrenia.OnOwnerDamagedAlly(sim, owner, target, this, damage);
                return;
            }
            if (!SchizoRouteActive || Evolution != TohnoEvolution.None || IsSchizophreniaSuppressed(sim)) return;
            if (SchizoRoundDamageBonusGranted) return;
            if (target == owner || !sim.AreHostile(owner, target) || target.Kind != UnitKind.Hero) return;

            float threshold = CurrentSchizoDamageThreshold();
            SchizoRoundDamageAccum += damage;
            if (threshold > 1f && SchizoRoundDamageAccum + 1e-4f >= threshold)
            {
                SchizoRoundDamageAccum = threshold;
                SchizoRoundDamageBonusGranted = true;
                AddSchizoPassiveBaseCooldown(SchizoPassiveDamageBonusCd);
            }
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (killer != owner || victim == owner || !sim.AreHostile(owner, victim)) return;

            if (CanTrackEvolution(owner) && !IsSchizophreniaSuppressed(sim))
            {
                if (!SchizoRouteActive)
                {
                    lastKillStackTick = sim.Tick;
                    lastKillVictimId = victim.Id;
                    preKillNanayaBase = NanayaBaseStacks;
                    ModifyNanayaStacks(owner, KillNanayaGain);
                }
                else if (Evolution == TohnoEvolution.None)
                {
                    DisguiseStacks.Apply(0, KillNanayaGain, NanayaFloor(owner), MaxStacks, EvolutionStackDiff - 2);
                    if (!SchizoRoundKillBonusGranted)
                    {
                        SchizoRoundKillBonusGranted = true;
                        AddSchizoPassiveBaseCooldown(SchizoPassiveKillBonusCd);
                    }
                }
                CheckAutoEvolution(sim, owner);
            }

            bool nightRefresh = Evolution == TohnoEvolution.PureNanaya
                || Evolution == TohnoEvolution.Satsujinki
                || (Evolution != TohnoEvolution.TrueTohno && NanayaStance);
            if (nightRefresh && sim.IsNight)
            {
                RefreshNanayaAbilities(owner);
            }
            else if (Evolution == TohnoEvolution.PureNanaya || Evolution == TohnoEvolution.Satsujinki)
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
            bool abortedSajuAwakening = IsSatsujinkiAwakening;
            QteTrial.Reset();
            PureNanayaAwakeningTicks = 0;
            SatsujinkiAwakeningTicks = 0;
            if (abortedSajuAwakening && Evolution == TohnoEvolution.Satsujinki && !PendingSatsujinkiAwakening)
                EnsureSatsujinkiMasterKilled(sim, caster);
            MysticEyesStackTimer = 0f;
            PassiveTohnoStackTimer = 0f;
            PendingHitStackMask = 0u;
            SchizoRoundDamageAccum = 0f;
            SchizoRoundDamageBonusGranted = false;
            SchizoRoundKillBonusGranted = false;
            if (SchizoRouteActive && Evolution == TohnoEvolution.None && !IsSchizophreniaSuppressed(sim)
                && sim != null && sim.Rounds.Enabled
                && sim.Rounds.RoundNumber > SchizoLastCountedRound)
            {
                if (SchizoLastCountedRound > 0)
                    SchizoRoundsCount = Math.Min(99, SchizoRoundsCount + 1);
                SchizoLastCountedRound = sim.Rounds.RoundNumber;
            }
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true);
            bool keepVoid = sim != null && sim.ShouldCarryVoidTrialAcrossRound(caster);
            if (!keepVoid)
                VoidTrial.Reset(sim);
            if (sim != null && sim.IsAuthority && CanTrackEvolution(caster) && Evolution == TohnoEvolution.None)
            {
                if (!keepVoid && SchizoRouteActive && !IsSchizophreniaSuppressed(sim) && NanayaStacks(caster) >= MaxStacks)
                    CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya, playAwakening: false);
                else if (sim.Rounds.Enabled && sim.Rounds.RoundNumber >= AutoEvolutionRound)
                    CheckAutoEvolution(sim, caster, allowWhileDead: true);
            }
            if (sim != null && sim.IsAuthority && CanTrackEvolution(caster))
            {
                TohnoShikiTalents.SyncEvolutionTalents(caster, Evolution);
                Schizophrenia.TryRollRoundCameraFlip(sim, caster, this);
            }
            NanayaStance = Evolution == TohnoEvolution.PureNanaya;
            if (PendingSatsujinkiAwakening && (sim == null || !sim.Rounds.Enabled || sim.Rounds.Active))
            {
                PendingSatsujinkiAwakening = false;
                bool willBeAlive = caster != null && (caster.IsAlive || (sim != null && sim.Rounds.Enabled && sim.Rounds.Active));
                if (Evolution == TohnoEvolution.Satsujinki && willBeAlive
                    && (sim == null || (!sim.HideSecretSoloSandboxContent && !sim.Rounds.MatchEnded && !sim.Rounds.Duel.IsPreFight && !sim.Rounds.Duel.IsIntro && !sim.IsBenchedInDuel(caster))))
                {
                    StartSatsujinkiAwakening(caster);
                }
                else if (Evolution == TohnoEvolution.Satsujinki)
                {
                    EnsureSatsujinkiMasterKilled(sim, caster);
                }
            }
        }

        static void StartSatsujinkiMasterExecution(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            var master = sim.GetMaster(caster);
            if (master == null || MasterCore.IsPermanentlyDead(master)) return;
            if (TrueTohnoCombo.Of(caster) is TrueTohnoCombo gCombo && gCombo.StartMasterExecution(sim, caster, master))
                return;
            MasterCore.KillMasterPermanently(sim, master);
        }

        static void EnsureSatsujinkiMasterKilled(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            var master = sim.GetMaster(caster);
            if (master != null && !MasterCore.IsPermanentlyDead(master))
                MasterCore.KillMasterPermanently(sim, master);
        }

        internal override void OnRoundStarted(Simulation sim, Unit caster)
        {
            if (sim != null && sim.IsAuthority && caster != null && caster.IsAlive && VoidTrial.IsActive && !sim.Rounds.Duel.IsActive)
                VoidTrial.EnsureBaseDecoy(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            bool abortedSajuAwakening = IsSatsujinkiAwakening;
            QteTrial.Reset();
            PureNanayaAwakeningTicks = 0;
            SatsujinkiAwakeningTicks = 0;
            if (abortedSajuAwakening && Evolution == TohnoEvolution.Satsujinki && !PendingSatsujinkiAwakening)
                EnsureSatsujinkiMasterKilled(sim, caster);
            Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: sim != null && !sim.Rounds.Enabled);
            VoidTrial.Reset(sim);
            NanayaStance = Evolution == TohnoEvolution.PureNanaya;
            MysticEyesStackTimer = 0f;
            PassiveTohnoStackTimer = 0f;
            PendingHitStackMask = 0u;
            if (sim != null && sim.IsAuthority && caster != null && !SchizoRouteActive && !IsSchizophreniaSuppressed(sim) && DeathNanayaPenalty > 0)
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
            NanayaStance || TohnoStacks != 0 || NanayaBaseStacks != 0 || PendingHitStackMask != 0u || MysticEyesStackTimer != 0f
            || MysticEyesTohnoGained != 0 || PassiveTohnoStackTimer != 0f || Evolution != TohnoEvolution.None
            || SchizoRouteActive || MansionEventReached || SchizoPassiveBaseCooldown != 0f || SchizoPassiveNanayaElapsed != 0f
            || SchizoRoundsCount != 0 || SchizoLastCountedRound != 0 || SchizoRoundDamageAccum != 0f
            || SchizoRoundDamageBonusGranted || SchizoRoundKillBonusGranted
            || MemoryShardsCollected != 0 || VoidMansionEscaped || PureNanayaAwakeningTicks != 0
            || SatsujinkiAwakeningTicks != 0 || PendingSatsujinkiAwakening || DisguiseStacks.HasSnapshotState
            || QteTrial.Active || Schizophrenia.HasSnapshotState || VoidTrial.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(NanayaStance);
            w.Write(TohnoStacks);
            w.Write(NanayaBaseStacks);
            w.Write(PendingHitStackMask);
            w.Write(MysticEyesStackTimer);
            w.Write((ushort)Math.Clamp(MysticEyesTohnoGained, 0, MaxStacks));
            w.Write(PassiveTohnoStackTimer);
            w.Write((byte)Evolution);
            w.Write(SchizoRouteActive);
            w.Write(MansionEventReached);
            w.Write(SchizoPassiveBaseCooldown);
            w.Write(SchizoPassiveNanayaElapsed);
            w.Write((byte)Math.Clamp(SchizoRoundsCount, 0, 99));
            w.Write((byte)Math.Clamp(SchizoLastCountedRound, 0, 99));
            w.Write(SchizoRoundDamageAccum);
            w.Write((byte)((SchizoRoundDamageBonusGranted ? 1 : 0) | (SchizoRoundKillBonusGranted ? 2 : 0)));
            w.Write((byte)Math.Clamp(MemoryShardsCollected, 0, MaxMemoryShards));
            w.Write(VoidMansionEscaped);
            w.Write(PureNanayaAwakeningTicks);
            w.Write(SatsujinkiAwakeningTicks);
            w.Write(PendingSatsujinkiAwakening);
            DisguiseStacks.Write(w);
            QteTrial.Write(w);
            Schizophrenia.Write(w);
            VoidTrial.Write(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool stance = r.ReadBoolean();
            int tohno = r.ReadInt32();
            int nanayaBase = r.ReadInt32();
            uint pendingHitMask = r.ReadUInt32();
            float timer = r.ReadSingle();
            ushort eyesGained = r.ReadUInt16();
            float passiveTimer = r.ReadSingle();
            byte evoRaw = r.ReadByte();
            bool schizoRoute = r.ReadBoolean();
            bool mansionReached = r.ReadBoolean();
            float schizoBaseCd = r.ReadSingle();
            float schizoElapsed = r.ReadSingle();
            byte schizoRounds = r.ReadByte();
            byte schizoLastRound = r.ReadByte();
            float schizoDmg = r.ReadSingle();
            byte schizoRoundCdBonusMask = r.ReadByte();
            byte shards = r.ReadByte();
            bool voidEscaped = r.ReadBoolean();
            ushort awakeningTicks = r.ReadUInt16();
            ushort sajuAwakeningTicks = r.ReadUInt16();
            bool pendingSajuAwakening = r.ReadBoolean();
            if (tohno < 0 || tohno > MaxStacks
                || nanayaBase < 0 || nanayaBase > MaxStacks
                || !float.IsFinite(timer) || timer < 0f || timer > 10f
                || eyesGained > MaxStacks
                || !float.IsFinite(passiveTimer) || passiveTimer < 0f || passiveTimer > 120f
                || evoRaw > (byte)TohnoEvolution.TrueTohno
                || !float.IsFinite(schizoBaseCd) || schizoBaseCd < 0f || schizoBaseCd > 300f
                || !float.IsFinite(schizoElapsed) || schizoElapsed < 0f || schizoElapsed > 300f
                || schizoRounds > 99 || schizoLastRound > 99
                || !float.IsFinite(schizoDmg) || schizoDmg < 0f || schizoDmg > 1000000f
                || schizoRoundCdBonusMask > 3
                || shards > MaxMemoryShards
                || awakeningTicks > AwakeningTotalTicks
                || sajuAwakeningTicks > SatsujinkiAwakeningTotalTicks)
                throw new InvalidDataException("Bad TohnoShikiD state.");
            NanayaStance = stance;
            TohnoStacks = tohno;
            NanayaBaseStacks = nanayaBase;
            PendingHitStackMask = pendingHitMask;
            MysticEyesStackTimer = timer;
            MysticEyesTohnoGained = eyesGained;
            PassiveTohnoStackTimer = passiveTimer;
            Evolution = (TohnoEvolution)evoRaw;
            SchizoRouteActive = schizoRoute;
            MansionEventReached = mansionReached;
            SchizoPassiveBaseCooldown = schizoBaseCd;
            SchizoPassiveNanayaElapsed = schizoElapsed;
            SchizoRoundsCount = schizoRounds;
            SchizoLastCountedRound = schizoLastRound;
            SchizoRoundDamageAccum = schizoDmg;
            SchizoRoundDamageBonusGranted = (schizoRoundCdBonusMask & 1) != 0;
            SchizoRoundKillBonusGranted = (schizoRoundCdBonusMask & 2) != 0;
            MemoryShardsCollected = shards;
            VoidMansionEscaped = voidEscaped;
            PureNanayaAwakeningTicks = awakeningTicks;
            SatsujinkiAwakeningTicks = sajuAwakeningTicks;
            PendingSatsujinkiAwakening = pendingSajuAwakening;
            DisguiseStacks.Read(r, MaxStacks);
            QteTrial.Read(r);
            Schizophrenia.Read(r);
            VoidTrial.Read(r);
        }

        internal override void ResetSnapshotState()
        {
            NanayaStance = false;
            TohnoStacks = 0;
            NanayaBaseStacks = 0;
            PendingHitStackMask = 0u;
            lastKillStackTick = -1L;
            lastKillVictimId = -1;
            preKillNanayaBase = 0;
            MysticEyesStackTimer = 0f;
            MysticEyesTohnoGained = 0;
            PassiveTohnoStackTimer = 0f;
            Evolution = TohnoEvolution.None;
            SchizoRouteActive = false;
            MansionEventReached = false;
            SchizoPassiveBaseCooldown = 0f;
            SchizoPassiveNanayaElapsed = 0f;
            SchizoRoundsCount = 0;
            SchizoLastCountedRound = 0;
            SchizoRoundDamageAccum = 0f;
            SchizoRoundDamageBonusGranted = false;
            SchizoRoundKillBonusGranted = false;
            MemoryShardsCollected = 0;
            VoidMansionEscaped = false;
            Schizophrenia.AutoTriggersEnabled = false;
            PureNanayaAwakeningTicks = 0;
            SatsujinkiAwakeningTicks = 0;
            PendingSatsujinkiAwakening = false;
            DisguiseStacks.Reset();
            QteTrial.Reset();
            Schizophrenia.Reset(resetRoundFlags: true, resetMatchFlags: true);
            VoidTrial.Reset();
        }

        string ISandboxPresetAbility.SandboxSectionTitle => "ТОНО / НАНАЯ — СТАКИ И ЭВОЛЮЦИЯ";

        int ISandboxPresetAbility.GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets) =>
            TohnoSandboxPresets.GetPresets(this, caster, presets, isSoloSandbox: false);

        int ISandboxPresetAbility.GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets, bool isSoloSandbox) =>
            TohnoSandboxPresets.GetPresets(this, caster, presets, isSoloSandbox);

        string ISandboxPresetAbility.SandboxExtraSectionTitle => "3-Й РУТ ШИЗОФРЕНИКА И ПУСТОТА";

        int ISandboxPresetAbility.GetSandboxExtraPresets(Unit caster, Span<SandboxPresetInfo> presets, bool isSoloSandbox) =>
            TohnoSandboxPresets.GetExtraPresets(this, caster, presets, isSoloSandbox);

        int ISandboxPresetAbility.GetSandboxExtraPresets(Unit caster, Span<SandboxPresetInfo> presets) =>
            TohnoSandboxPresets.GetExtraPresets(this, caster, presets, isSoloSandbox: false);

        void ISandboxPresetAbility.ApplySandboxExtraPreset(Simulation sim, Unit caster, int presetIndex) =>
            TohnoSandboxPresets.ApplyExtraPreset(this, sim, caster, presetIndex);

        void ISandboxPresetAbility.ApplySandboxPreset(Simulation sim, Unit caster, int presetIndex) =>
            TohnoSandboxPresets.ApplyPreset(this, sim, caster, presetIndex);
    }
}
