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
        None, Spin, Pierce, Lunge, Cervo1, Cervo2, Cervo3,
        Evade /* unused since passive auto-dodge was removed; kept so the cue numbers stay */,
        Graze /* unused since passive auto-dodge was removed; kept so the cue numbers stay */,
        CounterWon, CounterTied, CounterLost, Read, ReadMiss, Foresight, Overheat, OverheatEnd, Stance, Coniglio1, Coniglio2,
        Blast1, Blast2, Blast3, Elefante1, Elefante2, Elefante3, Elefante4,
        Hunt /* unused since T was removed; kept so the cue numbers stay */, Disposal1, Disposal2, Disposal3, Disposal4, Disposal5,
        Slash1, Slash2, // the two cuts of her basic attack
        ReadSlash, ReadSlashHit, // the basic attack after a read: the start of its dash, and the cut through the target
        Crit, // a Poise crit, at the target; comes after the hit itself
        Overload, // unused since the hunt lost its distraction; kept so the cue numbers stay
        // A basic cut did damage: after its own cue, at the target. A cue apart, because a wrong guess of the client must not repeat the cut.
        SlashMark1, SlashMark2, ReadSlashMark,
        RhythmMiss, // a press outside the golden zone is paid for: the series is cut, AF falls by half
        Slip, // unused since Foresight is gone; kept so the cue numbers stay
        Incision, Tear, // the mark opens on an enemy, and the last hit of D or R tears it; both at the target
        Again, // Contrattempo: the second hit of a golden strike, at the target
        Reload, // unused since the drum is gone; kept so the cue numbers stay
        TremorBurst, // a Tremor Burst (or Scorch Burst) detonated on a target; encodes target id + part in upper bits
    }

    /// <summary>
    /// Valencina D. Passive: Eye of Precognition (only falls), Accelerating Future (AF; its peak burns the eye), golden presses
    /// and their price, counter-hits and overheat. Active: Sezionatura di Cervo, a lunge and three rhythm hits.
    /// Every other Valencina skill reads and spends these resources through this class.
    /// </summary>
    public sealed partial class ValencinaD : Ability, IClashOutcomeListener, IIncomingHitInterceptor, IIncomingControlInterceptor, IUnbreakableAttack, IRhythmScale, IPressTiming
    {
        public const string Name = "valencina_d";
        const int CueMask = 0x3F, CueGolden = 0x40, CueSpent = 0x80;
        const int BurstPartShift = 8, BurstPartMask = 0x3, BurstTargetShift = 10;
        const float TimeEps = 1e-4f;

        /// <summary>One strike as it was started: what it costs, its clash LVL and its damage scale.</summary>
        internal struct Strike
        {
            public int Level, ClampDelta;
            /// <summary>Opener = the first strike of a skill; Spent = a shot went off with it (a golden strike or a shooting pass).</summary>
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

        public int ClashLossEye { get; private set; } = 3;
        public int HitTakenEye { get; private set; } = 1;
        /// <summary>Her own mistakes cost eye only with an enemy hero this close: alone she cannot burn herself into overheat.</summary>
        public float FightRange { get; private set; } = 1400f;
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
        public int BurnStacksPerShot { get; private set; } = 1;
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

        // Server-only exact per-tick rhythm scale history so PressLag sampling stays exact across TimeScale, AF changes, and ReadSlash dash pauses.
        const int RhythmHistoryLength = Simulation.MaxPressLag + 2;
        internal const float RhythmGraceJitterTicks = 8f;
        long rhythmStartTick = -1;
        long rhythmHistoryLastTick = -1;
        readonly float[] rhythmHistory = new float[RhythmHistoryLength];

        float MaxGrace => Simulation.MaxPressLag * Simulation.TickDt * (1f + FutureMax * FutureRhythmPct * 0.01f);

        void RecordRhythmHistory(Simulation sim, float elapsed)
        {
            if (sim == null) return;
            long tick = sim.Tick;
            if (rhythmStartTick < 0) rhythmStartTick = tick;
            rhythmHistory[(int)(((tick % RhythmHistoryLength) + RhythmHistoryLength) % RhythmHistoryLength)] = elapsed;
            rhythmHistoryLastTick = tick;
        }

        void ClearRhythmHistory()
        {
            rhythmStartTick = -1;
            rhythmHistoryLastTick = -1;
        }

        float HistoryValueAt(Simulation sim, long tick)
        {
            if (tick >= sim.Tick) return RhythmElapsed;
            return rhythmHistory[(int)(((tick % RhythmHistoryLength) + RhythmHistoryLength) % RhythmHistoryLength)];
        }

        float SampleRhythmElapsed(Simulation sim, Unit owner, out bool beforeStart)
        {
            beforeStart = false;
            float pressLag = owner != null ? owner.PressLag : 0f;
            if (!(pressLag > 0f)) return RhythmElapsed;
            if (sim != null && rhythmStartTick >= 0 && rhythmHistoryLastTick >= rhythmStartTick
                && sim.Tick >= rhythmStartTick && sim.Tick - rhythmHistoryLastTick <= 1)
            {
                double viewTick = sim.Tick - (double)pressLag;
                if (viewTick < rhythmStartTick - 1e-4)
                {
                    beforeStart = true;
                    return -1f;
                }
                long oldestRecorded = Math.Max(rhythmStartTick, rhythmHistoryLastTick - (RhythmHistoryLength - 1));
                if (viewTick >= oldestRecorded - 1e-4)
                {
                    double clamped = Math.Clamp(viewTick, oldestRecorded, sim.Tick);
                    long t0 = (long)Math.Floor(clamped);
                    long t1 = Math.Min(sim.Tick, t0 + 1);
                    float frac = (float)(clamped - t0);
                    float v0 = HistoryValueAt(sim, t0);
                    float v1 = t1 == t0 ? v0 : HistoryValueAt(sim, t1);
                    return v0 + (v1 - v0) * frac;
                }
            }
            float fallback = RhythmElapsed - pressLag * Simulation.TickDt * RhythmRate * (owner?.TimeScale ?? 1f);
            if (fallback < -TimeEps) beforeStart = true;
            return fallback;
        }

        bool IPressTiming.IsPressOutsideWindow(Simulation sim, Unit owner, Ability pressed)
        {
            if (NoRhythm || Rhythm == ValencinaRhythmChain.None) return false;
            float at = SampleRhythmElapsed(sim, owner, out bool beforeStart);
            bool isChainKey = pressed == SlotOf(owner, Rhythm) || pressed == SlotOf(owner, RhythmSecond);
            if (beforeStart)
                return isChainKey || (pressed is ValencinaE && Rhythm != ValencinaRhythmChain.G && ValencinaTalents.HasContrappunto(owner));
            // With Candela in overheat the chain stays open for its full overheatWindow past RhythmLength (as a free non-golden recast).
            return !Overheated && isChainKey && at >= RhythmLength - TimeEps;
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
                ClashLossEye = (int)Kv1.Float(v, "clash_loss_eye", 3f),
                HitTakenEye = (int)Kv1.Float(v, "hit_taken_eye", 1f),
                FightRange = Math.Max(0f, Kv1.Float(v, "fight_range", 1400f)),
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
                BurnStacksPerShot = Math.Max(0, (int)Kv1.Float(v, "burn_stacks_per_golden", 1f)),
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

        /// <summary>Value = eye (or the exit counter), Reserve = AF (or the heat left), threshold 1 = full AF; StepTick 1 = overheated.</summary>
        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            state = new ResourceBarState(ResourceBarStyle.Eye, Overheated ? ExitProgress : Eye, Overheated ? Heat : Future,
                Overheated ? OverheatExit : EyeMax, FutureMax, 0f, 0f, Overheated ? 1f : 0f);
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
        /// The price of her own mistake (a missed press, an empty read): paid only in a fight, so that she cannot
        /// burn the eye alone before it and come into it with a full eye and G open.
        /// </summary>
        internal void LoseEyeInFight(Simulation sim, Unit owner, int amount)
        {
            if (InFight(sim, owner)) LoseEye(sim, owner, amount);
        }

        /// <summary>
        /// A living enemy hero is within <see cref="FightRange"/> and in her sight. One who hides there by a skill or an item
        /// (invisible, off the map) counts as well: the fight has begun, only its enemy cannot be touched. Fog and walls do not.
        /// </summary>
        internal bool InFight(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null) return true;
            float range2 = FightRange * FightRange;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !sim.AreHostile(owner, u) || !u.IsAlive) continue;
                if (!sim.IsVisibleTo(u, owner)
                    && !((u.IsInvisible || u.IsHiddenFromMap) && !sim.IsBenchedInDuel(u) && sim.HasSightFor(owner, u.Position))) continue;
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
            if (NoRhythm) StopRhythm();
            EndStreak();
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
                return;
            }

            PeakElapsed += dt;
            if (PeakElapsed < EyeBurnInterval - TimeEps) return;
            PeakElapsed = 0f;
            LoseEye(sim, owner, 1);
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

        internal void StartRhythm(Unit owner, ValencinaRhythmChain chain, float zoneStart) =>
            StartRhythm(owner?.ownerSim, owner, chain, zoneStart);

        internal void StartRhythm(Simulation sim, Unit owner, ValencinaRhythmChain chain, float zoneStart)
        {
            if (NoRhythm) { StopRhythm(); return; }
            DropEarlyPresses(owner, chain);
            Rhythm = chain;
            RhythmElapsed = 0f;
            RhythmReversed = TurnsScale(owner);
            RhythmZoneStart = ZoneStartOf(zoneStart);
            RhythmSecond = ValencinaRhythmChain.None;
            RhythmSecondStart = 0f;
            ClearRhythmHistory();
            RecordRhythmHistory(sim ?? owner?.ownerSim, 0f);
        }

        /// <summary>Puts one more open chain on the scale: beside the one that has just started, or alone.</summary>
        void AddRhythm(Simulation sim, Unit owner, ValencinaRhythmChain chain, float zoneStart)
        {
            if (Rhythm == ValencinaRhythmChain.None || NoRhythm)
            {
                StartRhythm(sim, owner, chain, zoneStart);
                return;
            }
            DropEarlyPresses(owner, chain);
            RhythmSecond = chain;
            RhythmSecondStart = ZoneStartOf(zoneStart);
        }

        bool IRhythmScale.TryGetRhythmScale(Unit owner, out RhythmScaleState state)
        {
            float ratePerTick = Rhythm != ValencinaRhythmChain.None && owner != null && !IsDashing(owner)
                ? Simulation.TickDt * owner.TimeScale * RhythmRate
                : 0f;
            state = new RhythmScaleState(RhythmElapsed, RhythmZoneStart, RhythmZoneStart + RhythmZone, RhythmLength, InZone(Rhythm, RhythmZoneStart, RhythmElapsed), true, ScaleRounds, Streak, RhythmReversed, ratePerTick);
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

        bool IRhythmScale.TryMatchScalePress(Unit owner, Ability pressed, in RhythmScaleState state, out Ability matchedSlot, out bool inZone)
        {
            matchedSlot = null;
            inZone = false;
            if (NoRhythm || Rhythm == ValencinaRhythmChain.None || owner == null || pressed == null) return false;
            var primary = SlotOf(owner, Rhythm);
            if (MatchesSlot(primary, pressed))
            {
                matchedSlot = primary;
                inZone = state.InZone;
                return true;
            }
            if (RhythmSecond != ValencinaRhythmChain.None)
            {
                var second = SlotOf(owner, RhythmSecond);
                if (MatchesSlot(second, pressed))
                {
                    matchedSlot = second;
                    inZone = state.InSecond;
                    return true;
                }
            }
            if (pressed is ValencinaE && !Overheated && Rhythm != ValencinaRhythmChain.G && ValencinaTalents.HasContrappunto(owner))
            {
                matchedSlot = primary;
                inZone = state.InZone;
                return true;
            }
            return false;
        }

        static bool MatchesSlot(Ability slot, Ability pressed) =>
            slot != null && (pressed == slot
                || (pressed is ValencinaPass { CastFrom: Ability castFrom } && castFrom == slot)
                || (pressed is ValencinaQRecast qr && qr.Primary == slot)
                || (pressed is ValencinaWRecast wr && wr.Primary == slot));

        internal void StopRhythm()
        {
            Rhythm = ValencinaRhythmChain.None;
            RhythmSecond = ValencinaRhythmChain.None;
            RhythmElapsed = RhythmZoneStart = RhythmSecondStart = RhythmGrace = 0f;
            RhythmReversed = false;
            ClearRhythmHistory();
        }

        // Nobody can hit a zone before the scale is there: presses queued during the strike are neither golden nor a miss.
        void DropEarlyPresses(Unit owner, ValencinaRhythmChain chain)
        {
            var slot = SlotOf(owner, chain);
            var read = chain != ValencinaRhythmChain.G && ValencinaTalents.HasContrappunto(owner) ? owner.FindAbility<ValencinaE>() : null;
            for (int i = owner.bufferedOrders.Count - 1; i >= 0; i--)
            {
                var o = owner.bufferedOrders[i];
                if (o.Kind == OrderKind.Cast && o.AbilityIndex >= 0 && o.AbilityIndex < owner.abilities.Count)
                {
                    var ab = owner.abilities[o.AbilityIndex];
                    if (ab == slot || (read != null && ab == read))
                        owner.RemoveBufferedOrderAt(i);
                }
            }
        }

        /// <summary>
        /// Judges a chain press by the frame its player saw, by the zone of that chain: true = golden, else a miss paid for after the
        /// strike. Without a scale (overheat, its first moments after) it is neither; on the scale Candela keeps in overheat a
        /// press outside the zone is free. Any press ends the scale.
        /// </summary>
        internal bool JudgePress(Simulation sim, Unit owner, ValencinaRhythmChain chain)
        {
            MissPending = CutPending = PressDoubled = false;
            if (NoRhythm || (Rhythm != chain && RhythmSecond != chain)) return false;
            float at = SampleRhythmElapsed(sim, owner, out _);
            bool golden = InZone(chain, Rhythm == chain ? RhythmZoneStart : RhythmSecondStart, at);
            PressDoubled = golden && RhythmReversed;
            StopRhythm();
            CountStreak(golden);
            MissPending = !golden && !Overheated;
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

        /// <summary>The revolver on the rhythm scale is a picture: always loaded, a golden hit fires one.</summary>
        const int ScaleRounds = 10;

        /// <summary>
        /// Starts a strike. A golden one fires (more damage and Burn), so does a shooting pass on any press. In overheat every
        /// strike is unbreakable and nothing is golden but the presses on the scale of Candela.
        /// </summary>
        internal Strike BeginStrike(Unit caster, int baseLevel, bool golden, bool shoots = false, bool opener = false)
        {
            golden &= !NoRhythm;
            bool spent = golden || shoots;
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
                * (strike.Golden ? 1f + GoldenDamagePct * 0.01f : 1f)
                * (Overheated ? 1f - OverheatDamageReductionPct * 0.01f : 1f);

        // One strike gives its AF once, whoever else it hits. Predicted with the hit itself: the next scale already runs at
        // the new pace, so the client cannot wait for a snapshot.
        bool futureGiven;

        void GainFromHit(Simulation sim, Unit caster, Unit target, in Strike strike)
        {
            if (caster.ArePassivesDisabled) return;
            LightCandle(target);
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
                    if (strike.Spent && (!Overheated || strike.Golden)) StatusEffects.ApplyBurn(sim, caster, target, BurnStacksPerShot, Burn, source: this);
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
            if (Rhythm != ValencinaRhythmChain.None)
            {
                if (!IsDashing(caster))
                {
                    RhythmElapsed += dt * RhythmRate;
                    if (RhythmElapsed >= RhythmLength + RhythmGrace - TimeEps) StopRhythm();
                    else RecordRhythmHistory(sim, RhythmElapsed);
                }
                else
                {
                    RecordRhythmHistory(sim, RhythmElapsed);
                }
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
            ValencinaG.Of(caster)?.OnOverheatEnd(sim);
            Cue(sim, caster, ValencinaCue.OverheatEnd);
        }
    }
}
