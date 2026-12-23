using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Opponent route staged inside Tohno Shiki's isolated Mindscape QTE arena:
    /// <list type="bullet">
    /// <item><see cref="EnemyNanaya"/> — Pure Nanaya route: multi-phase duel of two "selves" against Nanaya (<c>qiye1.fbx</c>).</item>
    /// <item><see cref="EnemyTohno"/> — True Tohno route: mirror duel against Tohno (<c>toono_shiki2.fbx</c>).</item>
    /// <item><see cref="EnemyBoth"/> — Satsujinki route: 2v1 crucible against both Nanaya and Tohno simultaneously.</item>
    /// </list>
    /// </summary>
    public enum TohnoQteOpponent : byte
    {
        None = 0,
        EnemyNanaya = 1,
        EnemyTohno = 2,
        EnemyBoth = 3,
        TohnoLastArcMovie = 4,
        TohnoInterceptMovie = 5,
    }

    /// <summary>
    /// Authoritative cinematic phase of Tohno Shiki's evolution QTE trial.
    /// Individual opponent routes use 1..12 timing beats (<see cref="Beat1"/>..<see cref="Beat12"/>) before optional <see cref="Clash"/>.
    /// Non-beat sentinels (<see cref="Clash"/>, <see cref="OutroWin"/>, <see cref="OutroFail"/>) use stable high byte IDs so adding beats never shifts HUD phase checks.
    /// </summary>
    public enum TohnoQtePhase : byte
    {
        None = 0,
        Intro = 1,
        Beat1 = 2,
        Beat2 = 3,
        Beat3 = 4,
        Beat4 = 5,
        Beat5 = 6,
        Beat6 = 7,
        Beat7 = 8,
        Beat8 = 9,
        Beat9 = 10,
        Beat10 = 11,
        Beat11 = 12,
        Beat12 = 13,
        Clash = 240,
        OutroWin = 241,
        OutroFail = 242,
    }

    /// <summary>
    /// Deterministic, snapshot-serializable state machine for Tohno Shiki's isolated evolution QTE trial.
    /// Owned by <see cref="TohnoShikiD"/>: pulls Tohno off Fuyuki into an isolated Mindscape duel across
    /// opponent-specific timing-ring QTE exchanges (<c>Q/W/E/R</c>) and a final blade-clash mash (<c>Space</c>).
    /// Passing completes <see cref="TargetEvolution"/>; failing returns Tohno unevolved with a stack rollback.
    /// </summary>
    public sealed class TohnoQteTrial
    {
        public readonly struct BeatSpec
        {
            public readonly QteKey Key;
            public readonly float TotalDuration;
            public readonly float WindowStart;
            public readonly float WindowEnd;
            public readonly float SweetSpotCenter;
            public readonly float PerfectHalfWidth;
            public readonly float GoodHalfWidth;
            public readonly float AftermathDuration;
            public readonly float AnchorX;
            public readonly float AnchorY;
            public readonly QtePromptRole Role;

            public BeatSpec(
                QteKey key,
                float totalDuration,
                float windowStart,
                float windowEnd,
                float sweetSpotCenter,
                float perfectHalfWidth,
                float goodHalfWidth,
                float aftermathDuration,
                float anchorX,
                float anchorY,
                QtePromptRole role = QtePromptRole.Defense)
            {
                Key = key;
                TotalDuration = totalDuration;
                WindowStart = windowStart;
                WindowEnd = windowEnd;
                SweetSpotCenter = sweetSpotCenter;
                PerfectHalfWidth = perfectHalfWidth;
                GoodHalfWidth = goodHalfWidth;
                AftermathDuration = aftermathDuration;
                AnchorX = anchorX;
                AnchorY = anchorY;
                Role = role;
            }
        }

        public const float IntroDuration = 1.65f;
        public const float NanayaIntroDuration = 1.25f;
        public const float PureMovieDuration = 9.40f;
        public const float InterceptMovieDuration = 11.60f;
        public const float PureMovieOutroDuration = 0.45f;
        public const float ClashDuration = 2.80f;
        public const float ClashMinFinishTime = 0.55f;
        public const float ClashTapGain = 0.115f;
        public const float ClashBaseDrainPerSec = 0.24f;
        public const float ClashMissDrainBonus = 0.022f;
        public const float ClashPerfectDrainRelief = 0.010f;
        public const float OutroWinDuration = 1.90f;
        public const float NanayaOutroWinDuration = 1.95f;
        public const float OutroFailDuration = 1.65f;
        public const float InputGraceTime = 0.05f;
        public const int MaxTimingBeats = 12;

        // 12-act 4-chapter two-way reference duel vs Nanaya (Q->Q->W->W->E->E->Q->E->W->Q->W->R, NO static Space Clash; ~19-20 s total):
        //   Ch.1 Contact & Counter: Beat1 [Q Def], Beat2 [Q Def] rapid double-parry -> Beat3 [W Off], Beat4 [W Off] lunge thrust & low cross-sweep
        //   Ch.2 Sky & Steel:       Beat5 [E Def] Sensaa diving plunge -> Beat6 [E Off] heroic side-kick -> Beat7 [Q Off] rapid steel flurry
        //   Ch.3 Mirage & Eyes:     Beat8 [E Def] Kyokushi decoy backstab -> Beat9 [W Off] frontal Mystic Eyes portrait & awakened breakthrough
        //   Ch.4 Death-Line Climax: Beat10 [Q Def] relentless high kick -> Beat11 [W Off] guard shatter -> Beat12 [R Finisher] knife throw -> intercept -> jo_fbt Tohno G2 -> OutroWin!
        // Varied chapter cadence (0.72 s opening -> 0.62 s rebound -> 0.60 s flurry -> 0.58 s climax) + full G2 HitStop headroom (WindowEnd + Aftermath <= TotalDuration).
        static readonly BeatSpec[] EnemyNanayaBeats =
        {
            new BeatSpec(QteKey.Q, 1.56f, 0.28f, 1.00f, 0.72f, 0.11f, 0.24f, 0.54f, 0.52f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.Q, 1.36f, 0.20f, 0.82f, 0.72f, 0.11f, 0.24f, 0.52f, 0.50f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.W, 1.48f, 0.26f, 0.94f, 0.72f, 0.11f, 0.24f, 0.52f, 0.56f, 0.46f, QtePromptRole.Offense),
            new BeatSpec(QteKey.W, 1.42f, 0.22f, 0.88f, 0.72f, 0.11f, 0.24f, 0.54f, 0.55f, 0.44f, QtePromptRole.Offense),
            new BeatSpec(QteKey.E, 1.66f, 0.34f, 1.06f, 0.72f, 0.11f, 0.24f, 0.58f, 0.52f, 0.42f, QtePromptRole.Defense),
            new BeatSpec(QteKey.E, 1.42f, 0.22f, 0.86f, 0.72f, 0.11f, 0.24f, 0.54f, 0.52f, 0.46f, QtePromptRole.Offense),
            new BeatSpec(QteKey.Q, 1.30f, 0.20f, 0.80f, 0.72f, 0.11f, 0.24f, 0.50f, 0.50f, 0.48f, QtePromptRole.Offense),
            new BeatSpec(QteKey.E, 1.64f, 0.38f, 1.04f, 0.72f, 0.11f, 0.24f, 0.56f, 0.50f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.W, 2.16f, 0.86f, 1.54f, 0.72f, 0.11f, 0.24f, 0.58f, 0.54f, 0.46f, QtePromptRole.Offense),
            new BeatSpec(QteKey.Q, 1.28f, 0.20f, 0.78f, 0.72f, 0.11f, 0.24f, 0.50f, 0.50f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.W, 1.28f, 0.20f, 0.78f, 0.72f, 0.11f, 0.24f, 0.50f, 0.54f, 0.46f, QtePromptRole.Offense),
            new BeatSpec(QteKey.R, 4.80f, 0.42f, 1.14f, 0.72f, 0.10f, 0.24f, 3.55f, 0.50f, 0.46f, QtePromptRole.Finisher),
        };

        // 12-act 4-chapter Nanaya-vs-Tohno duel transitioning into interactive jo_fbt G4 (Q->Q->W->E -> Q->Q->W -> E -> E->W->Q->R, NO static Space Clash):
        //   Ch.1 Predator Kit Blitz: Beat1 [Q Off] Sensaa dash slash -> Beat2 [Q Def] rebound spin parry -> Beat3 [W Off] knife throw + vertical axe-kick -> Beat4 [E Off] Kyokushi blink backstab
        //   Ch.2 Steel & Mystic Eyes: Beat5 [Q Def] duck kick + rising uppercut -> Beat6 [Q Off] close-quarters dagger flurry -> Beat7 [W Def] Tohno removes glasses + first Death-Line clash
        //   Ch.3 G4 Shadow Vanish:   Beat8 [E Def] deflect twin Death-Lines -> authentic jo_fbt G4 backward shadow-ghost fadeout!
        //   Ch.4 Interactive G4:     Beat9 [E Off] flank clones -> Beat10 [W Off] dual orbit + scissor-leap crimson launch -> Beat11 [Q Off] aerial void barrage -> Beat12 [R Finisher] giant vertical cleave + suspended blood burst + ground slam -> OutroWin!
        static readonly BeatSpec[] EnemyTohnoBeats =
        {
            new BeatSpec(QteKey.Q, 1.54f, 0.26f, 0.96f, 0.72f, 0.11f, 0.24f, 0.56f, 0.54f, 0.48f, QtePromptRole.Offense),
            new BeatSpec(QteKey.Q, 1.38f, 0.20f, 0.84f, 0.72f, 0.11f, 0.24f, 0.52f, 0.48f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.W, 1.62f, 0.34f, 1.00f, 0.72f, 0.11f, 0.24f, 0.58f, 0.54f, 0.42f, QtePromptRole.Offense),
            new BeatSpec(QteKey.E, 1.64f, 0.36f, 1.00f, 0.72f, 0.11f, 0.24f, 0.60f, 0.58f, 0.46f, QtePromptRole.Offense),
            new BeatSpec(QteKey.Q, 1.48f, 0.24f, 0.88f, 0.72f, 0.11f, 0.24f, 0.56f, 0.48f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.Q, 1.44f, 0.26f, 0.88f, 0.72f, 0.11f, 0.24f, 0.54f, 0.50f, 0.46f, QtePromptRole.Offense),
            new BeatSpec(QteKey.W, 2.24f, 0.90f, 1.54f, 0.72f, 0.11f, 0.24f, 0.64f, 0.50f, 0.46f, QtePromptRole.Defense),
            new BeatSpec(QteKey.E, 1.88f, 0.24f, 0.86f, 0.72f, 0.11f, 0.24f, 0.96f, 0.48f, 0.48f, QtePromptRole.Defense),
            new BeatSpec(QteKey.E, 1.50f, 0.28f, 0.88f, 0.72f, 0.11f, 0.24f, 0.58f, 0.50f, 0.48f, QtePromptRole.Offense),
            new BeatSpec(QteKey.W, 2.34f, 0.70f, 1.28f, 0.72f, 0.11f, 0.24f, 1.00f, 0.50f, 0.44f, QtePromptRole.Offense),
            new BeatSpec(QteKey.Q, 1.44f, 0.26f, 0.82f, 0.72f, 0.11f, 0.24f, 0.58f, 0.50f, 0.44f, QtePromptRole.Offense),
            new BeatSpec(QteKey.R, 4.72f, 0.38f, 1.08f, 0.72f, 0.10f, 0.24f, 3.52f, 0.50f, 0.46f, QtePromptRole.Finisher),
        };

        // Interim 4-beat table for Satsujinki (2v1 vs Nanaya & Tohno).

        static readonly BeatSpec[] EnemyBothBeats =
        {
            new BeatSpec(QteKey.Q, 1.90f, 0.24f, 1.24f, 0.72f, 0.11f, 0.24f, 0.54f, 0.55f, 0.48f),
            new BeatSpec(QteKey.W, 1.90f, 0.26f, 1.22f, 0.72f, 0.11f, 0.24f, 0.56f, 0.47f, 0.42f),
            new BeatSpec(QteKey.E, 1.85f, 0.24f, 1.18f, 0.72f, 0.11f, 0.24f, 0.54f, 0.59f, 0.47f),
            new BeatSpec(QteKey.R, 1.90f, 0.26f, 1.18f, 0.72f, 0.10f, 0.23f, 0.58f, 0.50f, 0.46f),
        };

        public bool Active { get; internal set; }
        public TohnoEvolution TargetEvolution { get; internal set; }
        public TohnoQteOpponent Opponent { get; internal set; }
        public TohnoQtePhase Phase { get; internal set; }
        public float PhaseElapsed { get; internal set; }
        public float PhaseDuration { get; internal set; }
        public float TotalElapsed { get; internal set; }
        public float ResolvedAtElapsed { get; internal set; }
        public bool PromptResolved { get; internal set; }
        public QteJudge LastJudge { get; internal set; }
        public int JudgeSeq { get; internal set; }
        public int ClashTapSeq { get; internal set; }
        public float ClashMeter { get; internal set; }
        public int HitsLanded { get; internal set; }
        public int PerfectCount { get; internal set; }
        public int MissCount { get; internal set; }
        public Vector2 ReturnPosition { get; internal set; }
        public Vector2 ReturnFacing { get; internal set; }
        public QteTrialOutcome Outcome { get; internal set; }

        static BeatSpec[] ResolveBeatTable(TohnoQteOpponent opponent) => opponent switch
        {
            TohnoQteOpponent.EnemyTohno => EnemyTohnoBeats,
            TohnoQteOpponent.EnemyBoth => EnemyBothBeats,
            TohnoQteOpponent.TohnoLastArcMovie => Array.Empty<BeatSpec>(),
            TohnoQteOpponent.TohnoInterceptMovie => Array.Empty<BeatSpec>(),
            _ => EnemyNanayaBeats,
        };

        public static bool IsPureMovie(TohnoQteOpponent opponent) =>
            opponent == TohnoQteOpponent.TohnoLastArcMovie
            || opponent == TohnoQteOpponent.TohnoInterceptMovie;

        public static bool UsesClashPhase(TohnoQteOpponent opponent) =>
            opponent != TohnoQteOpponent.EnemyNanaya
            && opponent != TohnoQteOpponent.EnemyTohno
            && !IsPureMovie(opponent);

        public static int GetTimingBeatCount(TohnoQteOpponent opponent) => ResolveBeatTable(opponent).Length;

        public static int GetTotalBeats(TohnoQteOpponent opponent) =>
            GetTimingBeatCount(opponent) + (UsesClashPhase(opponent) ? 1 : 0);

        public static int GetMaxMisses(TohnoQteOpponent opponent)
        {
            if (IsPureMovie(opponent)) return 0;
            int count = GetTimingBeatCount(opponent);
            return count >= 10 ? 5 : (count >= 6 ? 4 : 3);
        }

        public static float GetIntroDuration(TohnoQteOpponent opponent) =>
            opponent == TohnoQteOpponent.TohnoLastArcMovie
                ? PureMovieDuration
                : (opponent == TohnoQteOpponent.TohnoInterceptMovie
                    ? InterceptMovieDuration
                    : ((opponent == TohnoQteOpponent.EnemyNanaya || opponent == TohnoQteOpponent.EnemyTohno) ? NanayaIntroDuration : IntroDuration));

        public static float GetOutroWinDuration(TohnoQteOpponent opponent) =>
            IsPureMovie(opponent)
                ? PureMovieOutroDuration
                : ((opponent == TohnoQteOpponent.EnemyNanaya || opponent == TohnoQteOpponent.EnemyTohno) ? NanayaOutroWinDuration : OutroWinDuration);

        public static bool IsTimingBeat(TohnoQtePhase phase) =>
            phase >= TohnoQtePhase.Beat1 && phase <= TohnoQtePhase.Beat12;

        public static int TimingBeatIndex(TohnoQtePhase phase) =>
            IsTimingBeat(phase) ? (int)phase - (int)TohnoQtePhase.Beat1 : -1;

        public static bool TryGetBeatSpec(TohnoQteOpponent opponent, TohnoQtePhase phase, out BeatSpec spec)
        {
            int idx = TimingBeatIndex(phase);
            var table = ResolveBeatTable(opponent);
            if (idx >= 0 && idx < table.Length)
            {
                spec = table[idx];
                return true;
            }
            spec = default;
            return false;
        }

        public int CurrentTimingBeatCount => GetTimingBeatCount(Opponent);
        public int CurrentTotalBeats => GetTotalBeats(Opponent);
        public int CurrentMaxMisses => GetMaxMisses(Opponent);

        public bool IsBulletTimeActive
        {
            get
            {
                if (!Active || PromptResolved) return false;
                if (!TryGetBeatSpec(Opponent, Phase, out var beat)) return false;
                return PhaseElapsed >= beat.WindowStart && PhaseElapsed < beat.WindowEnd;
            }
        }

        public float CurrentWindowProgress
        {
            get
            {
                if (!Active || !TryGetBeatSpec(Opponent, Phase, out var beat)) return -1f;
                float span = MathF.Max(0.05f, beat.WindowEnd - beat.WindowStart);
                if (PhaseElapsed < beat.WindowStart) return -1f;
                return Math.Clamp((PhaseElapsed - beat.WindowStart) / span, 0f, 1f);
            }
        }

        public int CompletedBeats
        {
            get
            {
                if (!Active) return 0;
                int timingCount = CurrentTimingBeatCount;
                int total = CurrentTotalBeats;
                if (Phase == TohnoQtePhase.Intro) return 0;
                if (IsTimingBeat(Phase))
                {
                    int idx = TimingBeatIndex(Phase);
                    return Math.Clamp(PromptResolved ? idx + 1 : idx, 0, timingCount);
                }
                if (Phase == TohnoQtePhase.Clash) return timingCount;
                if (Phase == TohnoQtePhase.OutroWin) return total;
                if (Phase == TohnoQtePhase.OutroFail) return Math.Clamp(HitsLanded + MissCount, 0, total);
                return 0;
            }
        }

        internal void Start(TohnoEvolution targetEvolution, TohnoQteOpponent opponent, Vector2 returnPos, Vector2 returnFacing)
        {
            Active = true;
            TargetEvolution = targetEvolution;
            Opponent = opponent == TohnoQteOpponent.None ? TohnoQteOpponent.EnemyNanaya : opponent;
            Phase = TohnoQtePhase.Intro;
            PhaseElapsed = 0f;
            PhaseDuration = GetIntroDuration(Opponent);
            TotalElapsed = 0f;
            ResolvedAtElapsed = -1f;
            PromptResolved = false;
            LastJudge = QteJudge.None;
            JudgeSeq = 0;
            ClashTapSeq = 0;
            ClashMeter = 0.42f;
            HitsLanded = 0;
            PerfectCount = 0;
            MissCount = 0;
            ReturnPosition = returnPos;
            ReturnFacing = returnFacing.LengthSquared() > 1e-6f ? Vector2.Normalize(returnFacing) : Vector2.UnitX;
            Outcome = QteTrialOutcome.None;
        }

        /// <summary>Populates a transient View-side playback mirror for the Round 10 Mansion Finale movie.</summary>
        public void SyncFromMansionFinale(bool isVictory, float elapsed, float totalDuration)
        {
            var opp = isVictory ? TohnoQteOpponent.TohnoInterceptMovie : TohnoQteOpponent.TohnoLastArcMovie;
            float introDur = GetIntroDuration(opp);
            float outroDur = MathF.Max(0.05f, totalDuration > introDur ? totalDuration - introDur : GetOutroWinDuration(opp));
            float clamped = MathF.Max(0f, elapsed);
            bool inOutro = clamped >= introDur;

            Active = true;
            TargetEvolution = isVictory ? TohnoEvolution.Satsujinki : TohnoEvolution.PureNanaya;
            Opponent = opp;
            Phase = inOutro ? TohnoQtePhase.OutroWin : TohnoQtePhase.Intro;
            PhaseElapsed = inOutro ? MathF.Min(outroDur, clamped - introDur) : clamped;
            PhaseDuration = inOutro ? outroDur : introDur;
            TotalElapsed = clamped;
            ResolvedAtElapsed = inOutro ? 0f : -1f;
            PromptResolved = inOutro;
            LastJudge = inOutro ? QteJudge.Perfect : QteJudge.None;
            JudgeSeq = 0;
            ClashTapSeq = 0;
            ClashMeter = 0f;
            HitsLanded = 0;
            PerfectCount = 0;
            MissCount = 0;
            Outcome = inOutro ? QteTrialOutcome.Victory : QteTrialOutcome.None;
        }

        internal void Reset()
        {
            Active = false;
            TargetEvolution = TohnoEvolution.None;
            Opponent = TohnoQteOpponent.None;
            Phase = TohnoQtePhase.None;
            PhaseElapsed = 0f;
            PhaseDuration = 0f;
            TotalElapsed = 0f;
            ResolvedAtElapsed = -1f;
            PromptResolved = false;
            LastJudge = QteJudge.None;
            JudgeSeq = 0;
            ClashTapSeq = 0;
            ClashMeter = 0f;
            HitsLanded = 0;
            PerfectCount = 0;
            MissCount = 0;
            ReturnPosition = default;
            ReturnFacing = default;
            Outcome = QteTrialOutcome.None;
        }

        internal bool TryHandleInput(QteKey key)
        {
            if (!Active || key == QteKey.None || IsPureMovie(Opponent))
                return false;

            if (Phase == TohnoQtePhase.Clash)
            {
                if (key != QteKey.Space)
                    return false;
                ClashMeter = Math.Clamp(ClashMeter + ClashTapGain, 0f, 1f);
                ClashTapSeq++;
                return true;
            }

            if (!TryGetBeatSpec(Opponent, Phase, out var beat))
                return false;
            if (PromptResolved)
                return false;
            if (PhaseElapsed < beat.WindowStart + InputGraceTime || PhaseElapsed >= beat.WindowEnd)
                return false;

            float span = MathF.Max(0.05f, beat.WindowEnd - beat.WindowStart);
            float progress = Math.Clamp((PhaseElapsed - beat.WindowStart) / span, 0f, 1f);

            if (key != beat.Key)
            {
                ResolveTimingBeat(beat, QteJudge.WrongKey, isMiss: true);
                return true;
            }

            float err = MathF.Abs(progress - beat.SweetSpotCenter);
            if (err <= beat.PerfectHalfWidth)
                ResolveTimingBeat(beat, QteJudge.Perfect, isMiss: false);
            else if (err <= beat.GoodHalfWidth)
                ResolveTimingBeat(beat, QteJudge.Good, isMiss: false);
            else if (progress < beat.SweetSpotCenter)
                ResolveTimingBeat(beat, QteJudge.Early, isMiss: true);
            else
                ResolveTimingBeat(beat, QteJudge.Miss, isMiss: true);

            return true;
        }

        void ResolveTimingBeat(in BeatSpec beat, QteJudge judge, bool isMiss)
        {
            PromptResolved = true;
            ResolvedAtElapsed = PhaseElapsed;
            LastJudge = judge;
            JudgeSeq++;
            if (isMiss)
            {
                MissCount++;
            }
            else
            {
                HitsLanded++;
                if (judge == QteJudge.Perfect)
                    PerfectCount++;
            }
            bool cappedFinisherMiss = (Opponent == TohnoQteOpponent.EnemyNanaya || Opponent == TohnoQteOpponent.EnemyTohno)
                && Phase == TohnoQtePhase.Beat12 && isMiss;
            float aftermath = cappedFinisherMiss ? 0.78f : beat.AftermathDuration;
            PhaseDuration = MathF.Min(PhaseDuration, PhaseElapsed + aftermath);
        }

        /// <summary>
        /// Advances the trial by <paramref name="dt"/> simulated seconds.
        /// Returns <c>true</c> on the exact tick the trial finishes (<see cref="Outcome"/> is Victory or Failure).
        /// </summary>
        internal bool Step(float dt, out QteTrialOutcome finishedOutcome)
        {
            finishedOutcome = QteTrialOutcome.None;
            if (!Active || dt <= 0f)
                return false;

            TotalElapsed += dt;
            PhaseElapsed += dt;

            if (Phase == TohnoQtePhase.Intro)
            {
                if (PhaseElapsed >= PhaseDuration - 1e-5f)
                {
                    if (IsPureMovie(Opponent))
                        EnterOutro(victory: true);
                    else
                        EnterPhase(TohnoQtePhase.Beat1);
                }
                return false;
            }

            if (IsTimingBeat(Phase) && TryGetBeatSpec(Opponent, Phase, out var beat))
            {
                if (!PromptResolved && PhaseElapsed >= beat.WindowEnd - 1e-5f)
                    ResolveTimingBeat(beat, QteJudge.Miss, isMiss: true);

                if (PhaseElapsed >= PhaseDuration - 1e-5f)
                {
                    int beatIdx = TimingBeatIndex(Phase);
                    int beatCount = CurrentTimingBeatCount;
                    if (MissCount >= CurrentMaxMisses)
                    {
                        EnterOutro(victory: false);
                    }
                    else if (beatIdx + 1 < beatCount)
                    {
                        EnterPhase((TohnoQtePhase)((byte)TohnoQtePhase.Beat1 + beatIdx + 1));
                    }
                    else if (UsesClashPhase(Opponent))
                    {
                        EnterClash();
                    }
                    else
                    {
                        EnterOutro(victory: true);
                    }
                }
                return false;
            }

            if (Phase == TohnoQtePhase.Clash)
            {
                float drain = MathF.Max(0.10f, ClashBaseDrainPerSec + MissCount * ClashMissDrainBonus - PerfectCount * ClashPerfectDrainRelief);
                ClashMeter = Math.Clamp(ClashMeter - drain * dt, 0f, 1f);

                if (PhaseElapsed >= ClashMinFinishTime && ClashMeter >= 1f - 1e-4f)
                {
                    EnterOutro(victory: true);
                    return false;
                }
                if (PhaseElapsed >= ClashMinFinishTime && ClashMeter <= 1e-4f)
                {
                    EnterOutro(victory: false);
                    return false;
                }
                if (PhaseElapsed >= PhaseDuration - 1e-5f)
                {
                    EnterOutro(victory: ClashMeter >= 0.50f);
                }
                return false;
            }

            if (Phase == TohnoQtePhase.OutroWin || Phase == TohnoQtePhase.OutroFail)
            {
                if (PhaseElapsed >= PhaseDuration - 1e-5f)
                {
                    finishedOutcome = Phase == TohnoQtePhase.OutroWin ? QteTrialOutcome.Victory : QteTrialOutcome.Failure;
                    Outcome = finishedOutcome;
                    return true;
                }
            }

            return false;
        }

        void EnterPhase(TohnoQtePhase next)
        {
            Phase = next;
            PhaseElapsed = 0f;
            PromptResolved = false;
            ResolvedAtElapsed = -1f;
            if (TryGetBeatSpec(Opponent, next, out var beat))
                PhaseDuration = beat.TotalDuration;
            else
                PhaseDuration = GetIntroDuration(Opponent);
        }

        void EnterClash()
        {
            Phase = TohnoQtePhase.Clash;
            PhaseElapsed = 0f;
            PhaseDuration = ClashDuration;
            PromptResolved = false;
            ResolvedAtElapsed = -1f;
            ClashMeter = Math.Clamp(0.40f + PerfectCount * 0.035f - MissCount * 0.065f, 0.22f, 0.68f);
        }

        void EnterOutro(bool victory)
        {
            Phase = victory ? TohnoQtePhase.OutroWin : TohnoQtePhase.OutroFail;
            PhaseElapsed = 0f;
            PhaseDuration = victory ? GetOutroWinDuration(Opponent) : OutroFailDuration;
            PromptResolved = true;
            ResolvedAtElapsed = 0f;
            Outcome = victory ? QteTrialOutcome.Victory : QteTrialOutcome.Failure;
            // Do not increment JudgeSeq here: Outro shows the Outcome Banner, not a stale timing-ring callout.
            if (Phase == TohnoQtePhase.OutroWin)
                LastJudge = QteJudge.Perfect;
            else if (LastJudge == QteJudge.None || LastJudge == QteJudge.Perfect || LastJudge == QteJudge.Good)
                LastJudge = QteJudge.Miss;
        }

        public QteTrialHudState BuildHudState(int failStackPenalty)
        {
            if (!Active)
                return default;

            QtePromptKind promptKind = QtePromptKind.None;
            QtePromptRole promptRole = QtePromptRole.Defense;
            QteKey expectedKey = QteKey.None;
            float windowProgress = -1f;
            float sweetSpot = 0.72f;
            float perfHalf = 0.11f;
            float goodHalf = 0.24f;
            float anchorX = 0.50f;
            float anchorY = 0.50f;

            if (TryGetBeatSpec(Opponent, Phase, out var beat))
            {
                expectedKey = beat.Key;
                promptRole = beat.Role;
                sweetSpot = beat.SweetSpotCenter;
                perfHalf = beat.PerfectHalfWidth;
                goodHalf = beat.GoodHalfWidth;
                anchorX = beat.AnchorX;
                anchorY = beat.AnchorY;
                if (PhaseElapsed >= beat.WindowStart)
                {
                    promptKind = QtePromptKind.TimingRing;
                    float span = MathF.Max(0.05f, beat.WindowEnd - beat.WindowStart);
                    float sampleTime = PromptResolved && ResolvedAtElapsed >= 0f ? ResolvedAtElapsed : PhaseElapsed;
                    windowProgress = Math.Clamp((sampleTime - beat.WindowStart) / span, 0f, 1f);
                }
            }
            else if (Phase == TohnoQtePhase.Clash)
            {
                promptKind = QtePromptKind.ClashMash;
                expectedKey = QteKey.Space;
                windowProgress = PhaseDuration > 1e-4f ? Math.Clamp(PhaseElapsed / PhaseDuration, 0f, 1f) : 0f;
                anchorX = 0.50f;
                anchorY = 0.56f;
            }

            return new QteTrialHudState(
                isActive: true,
                branchId: (byte)TargetEvolution,
                opponentId: (byte)Opponent,
                phaseId: (byte)Phase,
                phaseElapsed: PhaseElapsed,
                phaseDuration: PhaseDuration,
                promptKind: promptKind,
                expectedKey: expectedKey,
                windowProgress: windowProgress,
                sweetSpotCenter: sweetSpot,
                perfectHalfWidth: perfHalf,
                goodHalfWidth: goodHalf,
                promptResolved: PromptResolved,
                lastJudge: LastJudge,
                judgeSeq: JudgeSeq,
                clashTapSeq: ClashTapSeq,
                clashMeter: ClashMeter,
                completedBeats: CompletedBeats,
                totalBeats: CurrentTotalBeats,
                perfectCount: PerfectCount,
                missCount: MissCount,
                maxMisses: CurrentMaxMisses,
                screenAnchorX: anchorX,
                screenAnchorY: anchorY,
                outcome: Outcome,
                failStackPenalty: failStackPenalty,
                promptRole: promptRole);
        }

        internal void Write(BinaryWriter w)
        {
            w.Write(Active);
            if (!Active) return;
            w.Write((byte)TargetEvolution);
            w.Write((byte)Opponent);
            w.Write((byte)Phase);
            w.Write(PhaseElapsed);
            w.Write(PhaseDuration);
            w.Write(TotalElapsed);
            w.Write(ResolvedAtElapsed);
            w.Write(PromptResolved);
            w.Write((byte)LastJudge);
            w.Write(JudgeSeq);
            w.Write(ClashTapSeq);
            w.Write(ClashMeter);
            w.Write(HitsLanded);
            w.Write(PerfectCount);
            w.Write(MissCount);
            w.Write(ReturnPosition.X);
            w.Write(ReturnPosition.Y);
            w.Write(ReturnFacing.X);
            w.Write(ReturnFacing.Y);
            w.Write((byte)Outcome);
        }

        internal void Read(BinaryReader r)
        {
            bool active = r.ReadBoolean();
            if (!active)
            {
                Reset();
                return;
            }
            byte targetEvo = r.ReadByte();
            byte opponent = r.ReadByte();
            byte phase = r.ReadByte();
            float phaseElapsed = r.ReadSingle();
            float phaseDuration = r.ReadSingle();
            float totalElapsed = r.ReadSingle();
            float resolvedAt = r.ReadSingle();
            bool promptResolved = r.ReadBoolean();
            byte lastJudge = r.ReadByte();
            int judgeSeq = r.ReadInt32();
            int clashTapSeq = r.ReadInt32();
            float clashMeter = r.ReadSingle();
            int hits = r.ReadInt32();
            int perfects = r.ReadInt32();
            int misses = r.ReadInt32();
            var retPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var retFace = new Vector2(r.ReadSingle(), r.ReadSingle());
            byte outcome = r.ReadByte();

            bool validPhase = phase <= (byte)TohnoQtePhase.Beat12
                || (phase >= (byte)TohnoQtePhase.Clash && phase <= (byte)TohnoQtePhase.OutroFail);
            if (targetEvo > (byte)TohnoEvolution.TrueTohno
                || opponent > (byte)TohnoQteOpponent.TohnoInterceptMovie
                || !validPhase
                || !float.IsFinite(phaseElapsed) || phaseElapsed < 0f || phaseElapsed > 60f
                || !float.IsFinite(phaseDuration) || phaseDuration < 0f || phaseDuration > 60f
                || !float.IsFinite(totalElapsed) || totalElapsed < 0f || totalElapsed > 120f
                || !float.IsFinite(resolvedAt) || resolvedAt < -2f || resolvedAt > 60f
                || lastJudge > (byte)QteJudge.WrongKey
                || judgeSeq < 0 || clashTapSeq < 0
                || !float.IsFinite(clashMeter) || clashMeter < 0f || clashMeter > 1f
                || hits < 0 || hits > 32 || perfects < 0 || perfects > 32 || misses < 0 || misses > 32
                || !Simulation.IsFinite(retPos) || !Simulation.IsFinite(retFace)
                || outcome > (byte)QteTrialOutcome.Failure)
                throw new InvalidDataException("Bad TohnoQteTrial state.");

            Active = true;
            TargetEvolution = (TohnoEvolution)targetEvo;
            Opponent = (TohnoQteOpponent)opponent;
            Phase = (TohnoQtePhase)phase;
            PhaseElapsed = phaseElapsed;
            PhaseDuration = phaseDuration;
            TotalElapsed = totalElapsed;
            ResolvedAtElapsed = resolvedAt;
            PromptResolved = promptResolved;
            LastJudge = (QteJudge)lastJudge;
            JudgeSeq = judgeSeq;
            ClashTapSeq = clashTapSeq;
            ClashMeter = clashMeter;
            HitsLanded = hits;
            PerfectCount = perfects;
            MissCount = misses;
            ReturnPosition = retPos;
            ReturnFacing = retFace;
            Outcome = (QteTrialOutcome)outcome;
        }
    }
}
