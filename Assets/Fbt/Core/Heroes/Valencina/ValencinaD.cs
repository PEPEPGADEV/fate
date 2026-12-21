using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Which chain the rhythm scale is running for.</summary>
    public enum ValencinaRhythmChain : byte { None, Q, Cervo, W, F, R, G }

    /// <summary>One-shot View cues of Valencina's skills (<see cref="SimEventKind.AbilityCue"/> secondary id, low 6 bits).</summary>
    public enum ValencinaCue : byte
    {
        None, Spin, Pierce, Lunge, Cervo1, Cervo2, Cervo3, Evade, Graze,
        CounterWon, CounterTied, CounterLost, Read, ReadMiss, Foresight, Overheat, OverheatEnd, Stance, Coniglio1, Coniglio2,
        Blast1, Blast2, Blast3, Elefante1, Elefante2, Elefante3, Elefante4,
        Hunt, Disposal1, Disposal2, Disposal3, Disposal4, Disposal5,
        Slash1, Slash2, // the two cuts of her basic attack
        ReadSlash, ReadSlashHit, // the basic attack after a read: the start of its dash, and the cut through the target
        Crit, // a Poise crit, at the target; comes after the hit itself
        Overload, // a distraction (a clash with another hero during a hunt) that has no counter-hit cue of its own
        // A basic cut did damage: after its own cue, at the target. A cue apart, because a wrong guess of the client must not repeat the cut.
        SlashMark1, SlashMark2, ReadSlashMark,
        RhythmMiss, // a press outside the golden zone is paid for: the series is cut, AF falls by half
        Slip, // past an enemy skill under Foresight: it neither hits her nor is cancelled
        Incision, Tear, // the mark opens on an enemy, and the last hit of D or R tears it; both at the target
        Again, // Contrattempo: the second hit of a golden strike, at the target
        Reload, // E loaded the drum: its cast, or with Contrappunto only a read inside a series
        TremorBurst, // a Tremor Burst (or Scorch Burst) detonated on a target; encodes target id + part in upper bits
    }

    /// <summary>
    /// Valencina D. Passive: Eye of Precognition (only falls), Accelerating Future (AF; its peak burns the eye), Acceleration
    /// Round drum, golden presses and their price, counter-hits, evasion and overheat. Active: Sezionatura di Cervo, a lunge
    /// and three rhythm hits; a second press early in the lunge burns eye for Foresight.
    /// Every other Valencina skill reads and spends these resources through this class.
    /// </summary>
    public sealed partial class ValencinaD : Ability, IClashOutcomeListener, IIncomingHitInterceptor, IIncomingControlInterceptor, IUnbreakableAttack, IDashTargetFilter, IRhythmScale, IPressTiming
    {
        public const string Name = "valencina_d";
        const int CueMask = 0x3F, CueGolden = 0x40, CueSpent = 0x80;
        const int BurstPartShift = 8, BurstPartMask = 0x3, BurstTargetShift = 10;
        const float TimeEps = 1e-4f;

        /// <summary>One strike as it was started: what it costs, its clash LVL and its damage scale.</summary>
        internal struct Strike
        {
            public int Level, ClampDelta;
            /// <summary>Opener = the first strike of a skill; Spent = a round went off with it.</summary>
            public bool Opener, Golden, Spent, Unbreakable;
            /// <summary>The last hit of D or R: it tears an open Incision and never cuts one.</summary>
            public bool Tears;
            /// <summary>It hits each target twice (Contrattempo).</summary>
            public bool Doubled;
            public float Scale;
        }

        // ---- Numbers (KV) ----
        public int CombatLevel { get; private set; } = 1;
        public int EyeMax { get; private set; } = 30;
        public int EyeClear { get; private set; } = 20;
        public int EyeDim { get; private set; } = 10;
        /// <summary>Price of a clash with another hero during a hunt.</summary>
        public int DistractionEye { get; private set; } = 1;
        public int ClashLossEye { get; private set; } = 3;
        public int HitTakenEye { get; private set; } = 1;
        public int EvadeEye { get; private set; } = 1;
        public int GrazeEye { get; private set; } = 2;
        /// <summary>Her own mistakes cost eye only with a visible enemy hero this close: alone she cannot burn herself into overheat.</summary>
        public float FightRange { get; private set; } = 1400f;
        public float GrazeDamageReductionPct { get; private set; } = 50f;
        public float ReadRepeatWindow { get; private set; } = 1f;
        public int FutureMax { get; private set; } = 10;
        /// <summary>AF for the first strike of a skill that hit a hero.</summary>
        public int FutureOpenerGain { get; private set; } = 1;
        /// <summary>AF for a golden strike that hit a hero, a won or tied clash and a read: with a clear eye, and below it.</summary>
        public int FutureGainClear { get; private set; } = 2;
        public int FutureGain { get; private set; } = 1;
        /// <summary>At full AF the eye burns by 1 every so many seconds.</summary>
        public float PeakEyeInterval { get; private set; } = 1f;
        public float FutureDecayDelay { get; private set; } = 4f;
        public float FutureDecayInterval { get; private set; } = 1f;
        public float FutureCooldownPct { get; private set; } = 3f;
        public float FutureCastSpeedPct { get; private set; } = 3f;
        public float FutureRhythmPct { get; private set; } = 5f;
        public int LevelCap { get; private set; } = 3;
        public int DrumMax { get; private set; } = 10;
        public float RhythmLength { get; private set; } = 0.65f;
        public float RhythmZone { get; private set; } = 0.2f;
        /// <summary>Price of a press outside the golden zone, besides a share of AF and the rest of the series.</summary>
        public int MissEye { get; private set; } = 3;
        /// <summary>Share of AF such a press takes; what is left is rounded down.</summary>
        public float MissFuturePct { get; private set; } = 50f;
        public float MissStance { get; private set; } = 0.4f;
        public float GoldenDamagePct { get; private set; } = 30f;
        public float GoldenShieldDamagePct { get; private set; } = 150f;
        public float OverheatExit { get; private set; } = 30f;
        public float OverheatGainPerSecond { get; private set; } = 2f;
        public float OverheatClashGain { get; private set; } = 3f;
        public float OverheatDamageReductionPct { get; private set; } = 50f;
        public float UnbreakableLossDamagePct { get; private set; } = 50f;
        public float CounterBefore { get; private set; } = 0.12f;
        public float CounterAfter { get; private set; } = 0.15f;
        public int BurnStacksPerRound { get; private set; } = 1;
        public BurnParams Burn { get; private set; } = new BurnParams(12, 6f, 5f);
        public int TremorStacks { get; private set; } = 1;
        public TremorParams Tremor { get; private set; } = new TremorParams(10, 9f, 0.2f);

        // ---- Resources (snapshot state) ----
        /// <summary>Eye of Precognition, 0..<see cref="EyeMax"/>. Full only at round start and on leaving overheat.</summary>
        public int Eye { get; internal set; } = 30;
        /// <summary>Accelerating Future stacks, 0..<see cref="FutureMax"/>; none in overheat.</summary>
        public int Future { get; internal set; }
        public float FutureDecayRemaining { get; internal set; }
        /// <summary>Time at the peak since it last burned the eye.</summary>
        public float PeakElapsed { get; internal set; }
        /// <summary>The strike being made was pressed outside the zone: its price comes when it is over.</summary>
        internal bool MissPending { get; set; }
        public int Drum { get; internal set; } = 10;
        public bool Overheated { get; internal set; }
        /// <summary>Overheat exit counter, 0..<see cref="OverheatExit"/>.</summary>
        public float ExitProgress { get; internal set; }
        public ValencinaRhythmChain Rhythm { get; internal set; }
        /// <summary>Scale position in scale seconds; AF runs it faster, so the real-time zone narrows with it.</summary>
        public float RhythmElapsed { get; internal set; }
        public float RhythmZoneStart { get; internal set; }

        /// <summary>Full AF: the eye burns by itself. Candela holds AF full all the time, so there it waits for her first hit.</summary>
        public bool AtPeak => !Overheated && Future >= FutureMax && (!candle || Lit);
        /// <summary>What the AF bar shows in overheat: all of it red-hot at the start, cold at the exit. It gives nothing.</summary>
        public float Heat => Overheated ? FutureMax * Math.Clamp(1f - ExitProgress / OverheatExit, 0f, 1f) : 0f;
        /// <summary>A second chain on the same scale: the one that stayed open behind a free pass of E. A press of either ends both.</summary>
        public ValencinaRhythmChain RhythmSecond { get; internal set; }
        public float RhythmSecondStart { get; internal set; }
        /// <summary>A press of some open chain would be on the beat now.</summary>
        /// <summary>How much longer than the scale its window stays open on the server, in scale seconds: the last press on the player's screen is still on its way.</summary>
        public float RhythmGrace { get; internal set; }

        public bool InRhythmZone => InZone(Rhythm, RhythmZoneStart, RhythmElapsed) || InZone(RhythmSecond, RhythmSecondStart, RhythmElapsed);
        bool InZone(ValencinaRhythmChain chain, float start, float at) => chain != ValencinaRhythmChain.None
            && at >= start - TimeEps && at <= start + RhythmZone + TimeEps;

        // shortcut: one rate for the whole delay; AF or slow motion that changed inside it is ignored.
        float LagSeconds(Unit owner) => owner.PressLag * Simulation.TickDt * RhythmRate;
        float MaxGrace => Simulation.MaxPressLag * Simulation.TickDt * (1f + FutureMax * FutureRhythmPct * 0.01f);

        bool IPressTiming.IsPressBeforeItsTime(Unit owner, Ability pressed)
        {
            if (Overheated || Rhythm == ValencinaRhythmChain.None || RhythmElapsed - LagSeconds(owner) >= -TimeEps) return false;
            if (pressed != SlotOf(owner, Rhythm) && pressed != SlotOf(owner, RhythmSecond) && !(pressed is ValencinaE && CounterpointChain(owner) != ValencinaRhythmChain.None)) return false;
            return pressed != this || !CanForesee(owner);
        }

        public static ValencinaD Of(Unit unit) => unit?.FindAbility<ValencinaD>();

        public static ValencinaD FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            var d = new ValencinaD
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                Cooldown = Kv1.Float(v, "custom_cooldown", 17f),
                EyeMax = Math.Clamp((int)Kv1.Float(v, "eye_max", 30f), 1, 200),
                EyeClear = (int)Kv1.Float(v, "eye_clear", 20f),
                EyeDim = (int)Kv1.Float(v, "eye_dim", 10f),
                DistractionEye = (int)Kv1.Float(v, "distraction_eye", 1f),
                ClashLossEye = (int)Kv1.Float(v, "clash_loss_eye", 3f),
                HitTakenEye = (int)Kv1.Float(v, "hit_taken_eye", 1f),
                EvadeEye = (int)Kv1.Float(v, "evade_eye", 1f),
                GrazeEye = (int)Kv1.Float(v, "graze_eye", 2f),
                FightRange = Math.Max(0f, Kv1.Float(v, "fight_range", 1400f)),
                GrazeDamageReductionPct = Math.Clamp(Kv1.Float(v, "graze_damage_reduction_pct", 50f), 0f, 100f),
                ReadRepeatWindow = Math.Max(0f, Kv1.Float(v, "read_repeat_window", 1f)),
                FutureMax = Math.Clamp((int)Kv1.Float(v, "future_max", 10f), 1, 100),
                FutureOpenerGain = Math.Max(0, (int)Kv1.Float(v, "future_opener_gain", 1f)),
                FutureGainClear = Math.Max(0, (int)Kv1.Float(v, "future_gain_clear", 2f)),
                FutureGain = Math.Max(0, (int)Kv1.Float(v, "future_gain", 1f)),
                PeakEyeInterval = Math.Clamp(Kv1.Float(v, "peak_eye_interval", 1f), 0.1f, 60f),
                FutureDecayDelay = Math.Clamp(Kv1.Float(v, "future_decay_delay", 4f), 0.1f, 60f),
                FutureDecayInterval = Math.Clamp(Kv1.Float(v, "future_decay_interval", 1f), 0.1f, 60f),
                FutureCooldownPct = Math.Max(0f, Kv1.Float(v, "future_cooldown_pct", 3f)),
                FutureCastSpeedPct = Math.Max(0f, Kv1.Float(v, "future_cast_speed_pct", 3f)),
                FutureRhythmPct = Math.Max(0f, Kv1.Float(v, "future_rhythm_pct", 5f)),
                LevelCap = Math.Clamp((int)Kv1.Float(v, "level_cap", 3f), 1, 5),
                DrumMax = Math.Clamp((int)Kv1.Float(v, "drum_max", 10f), 1, 100),
                RhythmLength = Math.Clamp(Kv1.Float(v, "rhythm_length", 0.65f), 0.1f, 10f),
                RhythmZone = Math.Max(0.01f, Kv1.Float(v, "rhythm_zone", 0.2f)),
                SkillBeat = Math.Clamp(Kv1.Float(v, "skill_beat", 0.2f), 0f, 10f),
                MissEye = Math.Max(0, (int)Kv1.Float(v, "rhythm_miss_eye", 3f)),
                MissFuturePct = Math.Clamp(Kv1.Float(v, "rhythm_miss_future_pct", 50f), 0f, 100f),
                MissStance = Math.Clamp(Kv1.Float(v, "rhythm_miss_stance", 0.4f), 0f, 10f),
                GoldenDamagePct = Math.Max(0f, Kv1.Float(v, "golden_damage_pct", 30f)),
                GoldenShieldDamagePct = Math.Max(0f, Kv1.Float(v, "golden_shield_damage_pct", 150f)),
                OverheatExit = Math.Clamp(Kv1.Float(v, "overheat_exit", 30f), 1f, 1000f),
                OverheatGainPerSecond = Math.Max(0.01f, Kv1.Float(v, "overheat_gain_per_second", 2f)),
                OverheatClashGain = Math.Max(0f, Kv1.Float(v, "overheat_clash_gain", 3f)),
                OverheatDamageReductionPct = Math.Clamp(Kv1.Float(v, "overheat_damage_reduction_pct", 50f), 0f, 100f),
                UnbreakableLossDamagePct = Math.Clamp(Kv1.Float(v, "unbreakable_loss_damage_pct", 50f), 0f, 100f),
                CounterBefore = Math.Max(0f, Kv1.Float(v, "counter_before", 0.12f)),
                CounterAfter = Math.Max(0f, Kv1.Float(v, "counter_after", 0.15f)),
                BurnStacksPerRound = Math.Max(0, (int)Kv1.Float(v, "burn_stacks_per_round", 1f)),
                Burn = new BurnParams(Math.Max(1, (int)Kv1.Float(v, "burn_max_stacks", 12f)),
                    Kv1.Float(v, "burn_dps_per_stack", 6f), Math.Max(0.1f, Kv1.Float(v, "burn_duration", 5f))),
                TremorStacks = Math.Max(0, (int)Kv1.Float(v, "tremor_stacks", 1f)),
                Tremor = new TremorParams(Math.Max(1, (int)Kv1.Float(v, "tremor_max_stacks", 10f)),
                    Math.Max(0.1f, Kv1.Float(v, "tremor_duration", 9f)), Kv1.Float(v, "tremor_stun_per_stack", 0.2f)),
            };
            d.LoadCervo(v);
            d.LoadBasic(v);
            d.LoadPoise(v);
            d.LoadIncision(v);
            d.ResetSnapshotState();
            return d;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => performingLevel > 0 ? performingLevel : StrikeLevel(caster, CombatLevel, false, out _);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => LungeDistance;
        public override bool AimOnHudClick => true;
        public override (int current, int max) SlotCounter(Unit caster) => (Drum, DrumMax);

        /// <summary>Value = eye (or the exit counter), Reserve = AF (or the heat left), thresholds = full AF, drum, drum size; StepTick 1 = overheated.</summary>
        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            state = new ResourceBarState(ResourceBarStyle.Eye, Overheated ? ExitProgress : Eye, Overheated ? Heat : Future,
                Overheated ? OverheatExit : EyeMax, FutureMax, Drum, DrumMax, Overheated ? 1f : 0f);
            return true;
        }

        // ---- Resources ----

        internal static float CastRate(Unit caster) =>
            caster != null && !caster.ArePassivesDisabled && Of(caster) is ValencinaD d ? 1f + d.Future * d.FutureCastSpeedPct * 0.01f : 1f;

        /// <summary>The eye only falls; at 0 she overheats, whatever her AF.</summary>
        internal void LoseEye(Simulation sim, Unit owner, int amount)
        {
            if (Overheated || amount <= 0) return;
            Eye = Math.Max(0, Eye - amount);
            TryOverheat(sim, owner);
        }

        /// <summary>
        /// The price of her own mistake (a missed press, an empty read, Foresight): paid only in a fight, so that she cannot
        /// burn the eye alone before it and come into it with a full eye and G open.
        /// </summary>
        internal void LoseEyeInFight(Simulation sim, Unit owner, int amount)
        {
            if (InFight(sim, owner)) LoseEye(sim, owner, amount);
        }

        /// <summary>A living enemy hero her team sees is within <see cref="FightRange"/>.</summary>
        internal bool InFight(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return true;
            float range2 = FightRange * FightRange;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || u.Team == owner.Team || !u.IsAlive || !sim.IsVisibleToTeam(u, owner.Team)) continue;
                if (Vector2.DistanceSquared(owner.Position, sim.SeenPosition(owner, u)) <= range2) return true;
            }
            return false;
        }

        // An eye burnt out during Cervo or G, the draw of its blade included, overheats only after the series.
        internal void TryOverheat(Simulation sim, Unit owner)
        {
            if (Overheated || Eye > 0 || Stage != ValencinaCervoStage.None || owner.Casting is ValencinaG || ValencinaG.Of(owner)?.Running == true) return;
            Overheated = true;
            ExitProgress = 0f;
            DropFuture();
            MissPending = Lit = false;
            StopRhythm();
            EndStreak();
            ValencinaT.Of(owner)?.DropMark();
            owner.FindAbility<ValencinaE>()?.DropSlash();
            Cue(sim, owner, ValencinaCue.Overheat);
        }

        void GainFuture(int stacks)
        {
            if (Overheated || stacks <= 0) return;
            Future = Math.Min(FutureMax, Future + stacks);
            FutureDecayRemaining = FutureDecayDelay;
        }

        void DropFuture()
        {
            Future = 0;
            FutureDecayRemaining = PeakElapsed = 0f;
        }

        // The peak lasts as long as the eye: both sides count it.
        void StepPeak(Simulation sim, Unit owner, float dt)
        {
            if (!AtPeak)
            {
                PeakElapsed = 0f;
                CandleShade = 0f;
                return;
            }
            // Candela on the hunt: the candle is shaded, the eye does not burn (and does not come back either).
            if (CandleShade > 0f)
            {
                CandleShade = CandleShade - dt <= TimeEps ? 0f : CandleShade - dt;
                return;
            }
            PeakElapsed += dt;
            if (PeakElapsed < PeakEyeInterval - TimeEps) return;
            PeakElapsed = 0f;
            LoseEye(sim, owner, 1);
        }

        internal void ReloadDrum() => Drum = DrumMax;

        /// <summary>E loads the drum, with its sound.</summary>
        internal void Reload(Simulation sim, Unit owner)
        {
            ReloadDrum();
            Cue(sim, owner, ValencinaCue.Reload);
        }

        internal void Cue(Simulation sim, Unit owner, ValencinaCue cue, bool golden = false, bool spent = false, Vector2? at = null) =>
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this), position: at ?? owner.Position,
                secondaryId: (int)cue | (golden ? CueGolden : 0) | (spent ? CueSpent : 0));

        internal void CueBurst(Simulation sim, Unit owner, Unit target, int part, bool scorched) =>
            sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this), position: target.Position,
                secondaryId: EncodeBurstCue(target.Id, part, scorched));

        public static int EncodeBurstCue(int targetId, int part, bool scorched) =>
            (int)ValencinaCue.TremorBurst
            | (scorched ? CueSpent : 0)
            | ((part & BurstPartMask) << BurstPartShift)
            | (Math.Max(0, targetId) << BurstTargetShift);

        public static bool TryDecodeBurstCue(int secondaryId, out int targetId, out bool scorched)
        {
            if ((secondaryId & CueMask) != (int)ValencinaCue.TremorBurst)
            {
                targetId = -1;
                scorched = false;
                return false;
            }
            scorched = (secondaryId & CueSpent) != 0;
            targetId = (secondaryId & 0xFFFF) >> BurstTargetShift;
            return true;
        }

        public static ValencinaCue DecodeCue(int secondaryId, out bool golden, out bool spent)
        {
            golden = (secondaryId & CueGolden) != 0;
            spent = (secondaryId & CueSpent) != 0;
            int cue = secondaryId & CueMask;
            return cue <= (int)ValencinaCue.TremorBurst ? (ValencinaCue)cue : ValencinaCue.None;
        }

        // ---- Rhythm ----

        internal void StartRhythm(Unit owner, ValencinaRhythmChain chain, float zoneStart)
        {
            if (Overheated) { StopRhythm(); return; }
            DropEarlyPresses(owner, chain);
            Rhythm = chain;
            RhythmElapsed = 0f;
            RhythmReversed = TurnsScale(owner);
            RhythmZoneStart = ZoneStartOf(zoneStart);
            RhythmSecond = ValencinaRhythmChain.None;
            RhythmSecondStart = 0f;
        }

        /// <summary>Puts one more open chain on the scale: beside the one that has just started, or alone.</summary>
        void AddRhythm(Unit owner, ValencinaRhythmChain chain, float zoneStart)
        {
            if (Rhythm == ValencinaRhythmChain.None || Overheated)
            {
                StartRhythm(owner, chain, zoneStart);
                return;
            }
            DropEarlyPresses(owner, chain);
            RhythmSecond = chain;
            RhythmSecondStart = ZoneStartOf(zoneStart);
        }

        bool IRhythmScale.TryGetRhythmScale(Unit owner, out RhythmScaleState state)
        {
            state = new RhythmScaleState(RhythmElapsed, RhythmZoneStart, RhythmZoneStart + RhythmZone, RhythmLength, InZone(Rhythm, RhythmZoneStart, RhythmElapsed), Drum > 0, Drum, Streak, RhythmReversed);
            if (RhythmSecond != ValencinaRhythmChain.None)
                state = state.WithSecond(SlotOf(owner, Rhythm), SlotOf(owner, RhythmSecond), RhythmSecondStart, RhythmSecondStart + RhythmZone, InZone(RhythmSecond, RhythmSecondStart, RhythmElapsed));
            return Rhythm != ValencinaRhythmChain.None && RhythmElapsed < RhythmLength - TimeEps;
        }

        Ability SlotOf(Unit owner, ValencinaRhythmChain chain)
        {
            switch (chain)
            {
                case ValencinaRhythmChain.Cervo: return this;
                case ValencinaRhythmChain.Q: return ValencinaQ.Of(owner);
                case ValencinaRhythmChain.W: return ValencinaW.Of(owner);
            }
            for (int i = 0; i < owner.abilities.Count; i++)
                if (owner.abilities[i] is ValencinaSeries series && series.Chain == chain) return series;
            return null;
        }

        Ability IRhythmScale.StrikingOnBeat(Unit owner)
        {
            if (PressGolden) return this;
            for (int i = 0; i < owner.abilities.Count; i++)
                if (owner.abilities[i] is ValencinaPass { Golden: true } pass) return pass.CastFrom ?? pass;
            return null;
        }

        internal void StopRhythm()
        {
            Rhythm = ValencinaRhythmChain.None;
            RhythmSecond = ValencinaRhythmChain.None;
            RhythmElapsed = RhythmZoneStart = RhythmSecondStart = RhythmGrace = 0f;
            RhythmReversed = false;
        }

        // Nobody can hit a zone before the scale is there: presses queued during the strike are neither golden nor a miss.
        void DropEarlyPresses(Unit owner, ValencinaRhythmChain chain)
        {
            var slot = SlotOf(owner, chain);
            var read = chain != ValencinaRhythmChain.G && ValencinaTalents.HasContrappunto(owner) ? owner.FindAbility<ValencinaE>() : null;
            owner.bufferedOrders.RemoveAll(o => o.Kind == OrderKind.Cast && o.AbilityIndex >= 0 && o.AbilityIndex < owner.abilities.Count
                && (owner.abilities[o.AbilityIndex] == slot || (read != null && owner.abilities[o.AbilityIndex] == read)));
        }

        /// <summary>
        /// Judges a chain press by the frame its player saw, by the zone of that chain: true = golden, else a miss paid for after the
        /// strike. Without a scale (overheat, its first moments after) it is neither. Any press ends the scale.
        /// </summary>
        internal bool JudgePress(Unit owner, ValencinaRhythmChain chain)
        {
            MissPending = CutPending = PressDoubled = false;
            if (Overheated || (Rhythm != chain && RhythmSecond != chain)) return false;
            bool golden = InZone(chain, Rhythm == chain ? RhythmZoneStart : RhythmSecondStart, RhythmElapsed - LagSeconds(owner));
            PressDoubled = golden && RhythmReversed;
            StopRhythm();
            CountStreak(golden);
            MissPending = !golden;
            return golden;
        }

        /// <summary>The strike of a missed press is over: less AF, less eye and an open stance. True = the series is cut.</summary>
        internal bool PayMiss(Simulation sim, Unit owner)
        {
            if (!MissPending) return false;
            MissPending = false;
            if (!owner.IsAlive) return true;
            bool candela = ValencinaTalents.HasCandela(owner);
            if (!candela) Future = (int)(Future * (1f - MissFuturePct * 0.01f));
            if (Future == 0) DropFuture();
            if (Stage != ValencinaCervoStage.Stance) owner.LockRemaining = Math.Max(owner.LockRemaining, MissStance); // a Cervo hit has a stance of its own
            Cue(sim, owner, ValencinaCue.RhythmMiss);
            LoseEyeInFight(sim, owner, candela ? ValencinaTalents.CandelaMissEye : MissEye);
            return true;
        }

        // ---- Strikes ----

        /// <summary>Clash LVL of her strike: a golden one gets +1, capped at <see cref="LevelCap"/>; only outside bonuses go past the cap.</summary>
        internal int StrikeLevel(Unit caster, int baseLevel, bool golden, out int clampDelta)
        {
            return Simulation.BoostCombatLevel(caster, Math.Min(LevelCap, baseLevel + (golden ? 1 : 0)), out clampDelta);
        }

        /// <summary>
        /// Starts a strike. A golden one and a shot spend a round if there is one; gold on an empty drum keeps its LVL, AF and
        /// Poise but not its damage and Burn. In overheat every strike is unbreakable and shots cost no round.
        /// </summary>
        internal Strike BeginStrike(Unit caster, int baseLevel, bool golden, bool shoots = false, bool opener = false)
        {
            golden &= !Overheated;
            bool spent = Overheated ? shoots : Drum > 0 && (golden || shoots);
            if (spent && !Overheated) Drum--;
            critRoll = CritRoll.None;
            futureGiven = false;
            if (golden && !caster.ArePassivesDisabled)
            {
                AddPoise(PoisePerGolden); // before the roll: it raises its own chance
                if (ValencinaTalents.Has(caster, ValencinaTalents.InStep)) InStepRemaining = ValencinaTalents.InStepDuration;
            }
            int level = StrikeLevel(caster, baseLevel, golden, out int clampDelta);
            var strike = new Strike { Level = level, ClampDelta = clampDelta, Opener = opener, Golden = golden, Spent = spent, Unbreakable = Overheated, Scale = PendingScale, Doubled = golden && PressDoubled };
            PendingScale = 1f;
            PressDoubled = false;
            return strike;
        }

        internal float RawDamage(Unit caster, float multiplier, in Strike strike) =>
            caster.Agility * multiplier * strike.Scale * TalentDamage(caster)
                * (strike.Golden && strike.Spent ? 1f + GoldenDamagePct * 0.01f : 1f)
                * (Overheated ? 1f - OverheatDamageReductionPct * 0.01f : 1f);

        // One strike gives its AF once, whoever else it hits. Predicted with the hit itself: the next scale already runs at
        // the new pace, so the client cannot wait for a snapshot.
        bool futureGiven;

        void GainFromHit(Simulation sim, Unit caster, Unit target, in Strike strike)
        {
            if (caster.ArePassivesDisabled) return;
            LightCandle(target);
            if (strike.Golden) ShadeCandle(caster, target);
            if (futureGiven || target.Kind != UnitKind.Hero || !(strike.Golden || strike.Opener)) return;
            futureGiven = true;
            if (strike.Golden && ValencinaTalents.Has(caster, ValencinaTalents.Spada)) sim.Heal(caster, caster.MaxHealth * ValencinaTalents.SpadaHealPct * 0.01f);
            if (strike.Golden) CountFuoco(caster);
            GainFuture(strike.Golden ? BeatGain : FutureOpenerGain);
        }

        /// <summary>AF for a golden strike, a clash or a read: while the eye is clear she speeds up twice as fast.</summary>
        int BeatGain => Eye >= EyeClear ? FutureGainClear : FutureGain;

        // Golden hits break barriers faster: the part of the hit that meets the barrier is amplified, the rest is not.
        float AgainstBarrier(Simulation sim, Unit caster, Unit target, float raw, in Strike strike)
        {
            var pool = sim.HealthPoolUnit(target);
            float barrier = pool?.BarrierFor(caster, isDamageOverTime: false) ?? 0f;
            if (!strike.Golden || barrier <= 0f) return raw;
            float final = sim.EstimateHitDamage(caster, target, raw, magical: true);
            if (!(final > 0f)) return raw;
            float amp = 1f + GoldenShieldDamagePct * 0.01f;
            float total = final * amp <= barrier ? final * amp : barrier + final - barrier / amp;
            return raw * total / final;
        }

        /// <summary>Damage, statuses and the hit event of one strike on one enemy; false when the target evaded or countered it.</summary>
        internal bool DealStrike(Simulation sim, Unit caster, Ability source, Unit target, float multiplier, in Strike strike)
        {
            bool crit = RollCrit(sim, caster, target, strike);
            var incision = TearableIncision(sim, caster, target, strike);
            float raw = RawDamage(caster, WithTear(sim, caster, target, multiplier, strike), strike) * (crit ? 1f + CritDamagePct * 0.01f : 1f);
            using (sim.Acting(caster, source))
            {
                float dealt = sim.ApplyMagicalDamage(caster, target, AgainstBarrier(sim, caster, target, raw, strike));
                if (sim.WasHitCountered(caster, target, dealt)) return false;
                sim.EmitEvent(caster.Id, SimEventKind.DashHit, sim.activeDamageAbilityCode, position: target.Position, secondaryId: target.Id);
                if (crit) LandCrit(sim, caster, target, strike);
                if (IsDuelHit(sim, target, strike)) CloseDuel();
                if (incision != null) TearIncision(sim, caster, incision);
                GainFromHit(sim, caster, target, strike);
                if (strike.Doubled && target.IsAlive) StrikeAgain(sim, caster, target, raw, strike);
                if (target.IsAlive)
                {
                    StatusEffects.AddTremor(sim, caster, target, TremorStacks, Tremor);
                    if (strike.Spent && !Overheated) StatusEffects.ApplyBurn(sim, caster, target, BurnStacksPerRound, Burn, source: this);
                    CutIncision(sim, caster, target, strike);
                }
                return true;
            }
        }

        /// <summary>A saber arc around the caster; collects the enemies it really hit.</summary>
        internal void ExecuteArc(Simulation sim, Unit caster, Ability source, Vector2 dir, float radius, float angle, float multiplier,
            in Strike strike, List<Unit> hits = null)
        {
            hits?.Clear();
            float reach = radius + Simulation.HullRadius;
            float minDot = MathF.Cos(angle * MathF.PI / 360f);
            // Before the damage: an answer to this very hit already meets her active frames.
            RememberArc(dir, radius, angle, strike);
            performingLevel = strike.Level;
            try
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, enemy)) continue;
                    var seen = sim.SeenPosition(caster, enemy);
                    if (!InArc(caster.Position, dir, seen, reach, angle, minDot)) continue;
                    var def = sim.ResolveDefense(enemy, strike.Level, dir, caster.Position, canParry: false, out _, seen,
                        blockedDamage: sim.EstimateHitDamage(caster, enemy, RawDamage(caster, WithTear(sim, caster, enemy, multiplier, strike), strike), magical: true),
                        attackerAbility: source, attacker: caster, attackLevelClampDelta: strike.ClampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;
                    if (DealStrike(sim, caster, source, enemy, multiplier, strike)) hits?.Add(enemy);
                }
            }
            finally { performingLevel = 0; }
        }

        static bool InArc(Vector2 origin, Vector2 dir, Vector2 point, float reach, float angle, float minDot)
        {
            var offset = point - origin;
            float dist = offset.Length();
            return dist <= reach && (angle >= 360f || dist <= 1e-4f || Vector2.Dot(dir, offset) >= dist * minDot - 1e-6f);
        }

        // ---- Steps ----

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            SyncCandle(caster);
            if (Future > 0)
            {
                FutureDecayRemaining -= dt;
                if (FutureDecayRemaining <= TimeEps)
                {
                    Future--;
                    FutureDecayRemaining = FutureDecayInterval;
                }
                if (!caster.ArePassivesDisabled)
                    SpeedUpCooldowns(caster, cdDt * Future * FutureCooldownPct * 0.01f);
            }
            else FutureDecayRemaining = 0f;
            StepPeak(sim, caster, dt);
            StepPoise(dt);
            StepStreak(dt);
            StepTalents(dt);
            if (Overheated) StepOverheat(sim, caster, dt);
            // The only dash that leaves a scale running is the slash after a read: the scale waits for its end like the window.
            if (Rhythm != ValencinaRhythmChain.None && !IsDashing(caster))
            {
                RhythmElapsed += dt * RhythmRate;
                if (RhythmElapsed >= RhythmLength + RhythmGrace - TimeEps) StopRhythm();
            }
            StepBeat(caster, dt);
            StepCombat(sim, caster, dt);
            StepCervo(sim, caster, dt);
            TryOverheat(sim, caster);
        }

        static void SpeedUpCooldowns(Unit caster, float extra)
        {
            if (caster == null || caster.ArePassivesDisabled || !(extra > 0f)) return;
            foreach (var a in caster.abilities)
                if (a.TicksOrdinaryCooldown && a.CooldownRemaining > 0f)
                    a.CooldownRemaining = a.CooldownRemaining - extra <= TimeEps ? 0f : a.CooldownRemaining - extra;
        }

        void StepOverheat(Simulation sim, Unit caster, float dt)
        {
            ExitProgress = Math.Clamp(ExitProgress + OverheatGainPerSecond * dt, 0f, OverheatExit);
            if (ExitProgress < OverheatExit - TimeEps) return;
            Overheated = false;
            ExitProgress = 0f;
            Eye = EyeMax;
            ReloadDrum();
            ValencinaG.Of(caster)?.OnOverheatEnd(sim);
            Cue(sim, caster, ValencinaCue.OverheatEnd);
        }
    }
}
