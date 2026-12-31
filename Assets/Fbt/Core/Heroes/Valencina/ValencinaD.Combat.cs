using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    // Clashes, counter-hits and E reads. Everything here that moves eye or AF runs on the authority only: the mirror
    // learns both from snapshots. One enemy cast has one outcome, decided by its first contact.
    public sealed partial class ValencinaD : IClashEvader
    {
        enum Verdict : byte { Taken, Read, Won, Tied, Lost }

        struct JudgedCast
        {
            public int SourceId, AbilityIndex, CastTick;
            public long JudgedTick, LastTick;
            public Verdict Verdict;
        }

        /// <summary>The strike an enemy hit can meet right now; Pending = it has not landed yet and can still be cancelled.</summary>
        struct ActiveStrike
        {
            public bool Found, Pending, Unbreakable;
            public int Level, ClampDelta;
        }

        const int MaxJudged = 24;
        const int UnreadableLevel = 6;
        const float DashCounterForwardReach = 160f;

        // Authority-only bookkeeping, not snapshot state: the mirror never judges hits.
        readonly List<JudgedCast> judged = new List<JudgedCast>();
        float arcRemaining, arcRadius, arcAngle;
        Vector2 arcDirection;
        int arcLevel, arcClampDelta;
        int performingLevel;
        long lastReadableHitTick = -1;

        /// <summary>Damage scale of the next strike after an unbreakable one lost its clash in the windup.</summary>
        internal float PendingScale { get; set; } = 1f;

        static bool Negates(Verdict v) => v == Verdict.Read || v == Verdict.Won || v == Verdict.Tied;

        bool IIncomingHitInterceptor.InterceptsItems => true;

        bool IIncomingHitInterceptor.InterceptHit(Simulation sim, Unit owner, in IncomingHit hit, ref float amount)
        {
            if (hit.SourceKind == DamageSourceKind.Item) return ReadsItem(sim, owner, hit);
            return Negates(Judge(sim, owner, hit));
        }

        bool IIncomingControlInterceptor.InterceptControl(Simulation sim, Unit owner, in IncomingHit hit) =>
            Negates(Judge(sim, owner, hit));

        /// <summary>A read or countered skill cast also loses the stuns, pushes and statuses that follow it on the same tick.</summary>
        bool IIncomingHitInterceptor.BlocksSameTickAbilityFollowUp(Simulation sim, Unit owner, Unit attacker, int abilityIndex, in CastRef cast, bool includeGraze)
        {
            if (!sim.IsAuthority || attacker == null) return false;
            for (int i = judged.Count - 1; i >= 0; i--)
            {
                var entry = judged[i];
                if (entry.LastTick != sim.Tick || entry.SourceId != attacker.Id || entry.AbilityIndex != abilityIndex) continue;
                if (cast.IsValid && entry.CastTick != cast.Tick) continue;
                if (Negates(entry.Verdict)) return true;
            }
            return false;
        }

        Verdict Judge(Simulation sim, Unit owner, in IncomingHit hit)
        {
            int known = FindJudged(sim, hit.Source, hit.AbilityIndex, hit.Cast);
            if (known >= 0)
            {
                var entry = judged[known];
                entry.LastTick = sim.Tick;
                judged[known] = entry;
                return entry.Verdict;
            }
            var ability = hit.AbilityIndex >= 0 && hit.AbilityIndex < hit.Source.abilities.Count ? hit.Source.abilities[hit.AbilityIndex] : null;
            bool isCombo = sim.IsCurrentActionCombo || (ability != null && ability.IsComboFor(hit.Source));
            // A hit without a known LVL, or any enemy G Combo, is never read or countered.
            int level = hit.Level < 0 || isCombo ? UnreadableLevel : hit.Level;
            var verdict = Decide(sim, owner, hit, level);
            Remember(sim, hit.Source.Id, hit.AbilityIndex, hit.Cast, verdict);
            return verdict;
        }

        // Items meet E alone: they are not countered and cost no eye.
        bool ReadsItem(Simulation sim, Unit owner, in IncomingHit hit)
        {
            if (hit.Level < 0 || !TryRead(sim, owner, hit.Source, hit.Level))
            {
                if (sim.IsAuthority && hit.Level >= 0 && hit.Level < UnreadableLevel && hit.Source != null && hit.Source.Kind != UnitKind.Master)
                    lastReadableHitTick = sim.Tick;
                return false;
            }
            Remember(sim, hit.Source.Id, hit.AbilityIndex, hit.Cast, Verdict.Read); // its stun and push are dropped too
            return true;
        }

        /// <summary>
        /// True when a readable enemy hit landed on the server AFTER the frame this remote player pressed E on:
        /// prevents double-punishing a late-arriving standalone E with -3 Eye on top of the hit already eaten.
        /// </summary>
        internal bool WasHitAfterPress(Simulation sim, Unit owner)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !(owner.PressLag > 0f) || lastReadableHitTick < 0)
                return false;
            if (sim.Tick - lastReadableHitTick > Simulation.MaxPressLag) return false;
            double viewTick = sim.Tick - (double)owner.PressLag;
            return viewTick < lastReadableHitTick - 1e-4;
        }

        bool TryRead(Simulation sim, Unit owner, Unit source, int level)
        {
            if (source == null || source.Kind == UnitKind.Master || level >= UnreadableLevel) return false;
            var read = owner.FindAbility<ValencinaE>();
            if (read == null || !read.WindowOpen || level > read.ReadLevel(this)) return false;
            CompleteRead(sim, owner, source, read, gains: true);
            return true;
        }

        // gains = false: a clash read by Contrappunto, already paid for by the clash itself.
        void CompleteRead(Simulation sim, Unit owner, Unit source, ValencinaE read, bool gains)
        {
            bool inSeries = read.Chain != ValencinaRhythmChain.None || source == null;
            if (!inSeries) ValencinaW.Of(owner)?.QueueCounter(sim, source); // inside a series she is already striking
            read.Succeed(sim);
            if (!owner.ArePassivesDisabled)
            {
                if (gains)
                {
                    GainFuture(BeatGain);
                    AddPoise(PoisePerClash);
                }
                if (ValencinaTalents.Has(owner, ValencinaTalents.BorrowedBeat)) GainFuture(ValencinaTalents.BorrowedBeatFuture);
            }
            Cue(sim, owner, ValencinaCue.Read);
        }

        static bool IsComboAttack(Unit opponent, int opponentAbility) =>
            opponent != null && opponentAbility >= 0 && opponentAbility < opponent.abilities.Count
            && opponent.abilities[opponentAbility].IsComboFor(opponent);

        // A clash of two dashes is decided before either hits, so a read answers there too.
        bool IClashEvader.EvadesClash(Simulation sim, Unit owner, int ownLevel, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentLevel)
        {
            if (opponent == null || opponent.Kind == UnitKind.Master || IsComboAttack(opponent, opponentAbility)) return false;
            int known = FindJudged(sim, opponent, opponentAbility, opponentCast);
            // One cast has one outcome: a dash that E has read does not meet the free pass that answers it.
            if (known >= 0) return judged[known].Verdict == Verdict.Read;
            return ReadsClash(sim, owner, opponent, opponentAbility, in opponentCast, opponentLevel);
        }

        Verdict Decide(Simulation sim, Unit owner, in IncomingHit hit, int level)
        {
            if (level >= UnreadableLevel)
            {
                LoseEye(sim, owner, HitTakenEye);
                return Verdict.Taken;
            }
            if (TryRead(sim, owner, hit.Source, level)) return Verdict.Read;

            var strike = FindActiveStrike(sim, owner, hit.Source);
            if (strike.Found) return Counter(sim, owner, hit.Source, level, strike);

            if (sim.IsAuthority && hit.Source != null && hit.Source.Kind != UnitKind.Master)
                lastReadableHitTick = sim.Tick;
            LoseEye(sim, owner, HitTakenEye);
            return Verdict.Taken;
        }

        // Her strike and the enemy's meet: the higher LVL goes through, equal LVLs cancel both.
        Verdict Counter(Simulation sim, Unit owner, Unit attacker, int level, in ActiveStrike strike)
        {
            if (level >= UnreadableLevel)
            {
                LoseEye(sim, owner, HitTakenEye);
                return Verdict.Taken;
            }
            int own = Simulation.BoostLevelAgainst(owner, attacker, strike.Level, strike.ClampDelta);
            // IncomingHit.Level is already boosted by DescribeIncomingHit.
            int their = level;
            var outcome = own > their ? ClashOutcome.Won : own == their ? ClashOutcome.Tied : ClashOutcome.Lost;
            PayClash(sim, owner, attacker, outcome);
            CountClashAsRead(sim, owner, attacker, outcome);
            if (strike.Pending && outcome != ClashOutcome.Won)
            {
                if (!strike.Unbreakable) CancelStrike(sim, owner);
                else if (outcome == ClashOutcome.Lost) WeakenStrike(owner);
            }
            Cue(sim, owner, outcome == ClashOutcome.Won ? ValencinaCue.CounterWon
                : outcome == ClashOutcome.Tied ? ValencinaCue.CounterTied : ValencinaCue.CounterLost,
                at: (owner.Position + attacker.Position) * 0.5f);
            return VerdictOf(outcome);
        }

        static Verdict VerdictOf(ClashOutcome outcome) =>
            outcome == ClashOutcome.Won ? Verdict.Won : outcome == ClashOutcome.Tied ? Verdict.Tied : Verdict.Lost;

        // ---- Judged casts ----

        int FindJudged(Simulation sim, Unit source, int abilityIndex, in CastRef cast)
        {
            // An attack without a recorded cast gets a new CastRef every tick: such hits share an outcome for a second.
            bool recorded = cast.IsValid && (cast.Tick != (int)sim.Tick || (source.LastCastAbility == abilityIndex && source.LastCastTick == sim.Tick));
            long window = (long)MathF.Ceiling(ReadRepeatWindow * Simulation.TickRate);
            for (int i = judged.Count - 1; i >= 0; i--)
            {
                var entry = judged[i];
                if (entry.SourceId != source.Id || entry.AbilityIndex != abilityIndex) continue;
                if (cast.IsValid && entry.CastTick == cast.Tick) return i;
                if (!recorded && sim.Tick - entry.JudgedTick < window) return i;
            }
            return -1;
        }

        void Remember(Simulation sim, int sourceId, int abilityIndex, in CastRef cast, Verdict verdict)
        {
            if (judged.Count >= MaxJudged) judged.RemoveAt(0);
            judged.Add(new JudgedCast
            {
                SourceId = sourceId, AbilityIndex = abilityIndex, CastTick = cast.IsValid ? cast.Tick : -1,
                JudgedTick = sim.Tick, LastTick = sim.Tick, Verdict = verdict,
            });
        }

        // ---- Clash prices ----

        // A won or tied clash is free and gives AF, a lost one gives none and costs eye. In overheat every clash, a lost one
        // too, cools her faster.
        void PayClash(Simulation sim, Unit owner, Unit opponent, ClashOutcome outcome)
        {
            bool passiveOn = !owner.ArePassivesDisabled;
            if (passiveOn)
            {
                if (outcome != ClashOutcome.Lost) AddPoise(PoisePerClash);
                else if (ValencinaTalents.Has(owner, ValencinaTalents.CoolHead)) AddPoise(ValencinaTalents.CoolHeadPoise);
                if (outcome == ClashOutcome.Won) OpenDuel(sim, owner, opponent);
            }
            if (Overheated)
            {
                ExitProgress = Math.Min(OverheatExit, ExitProgress + OverheatClashGain);
                return;
            }
            if (Future > 0) FutureDecayRemaining = FutureDecayDelay;
            if (outcome == ClashOutcome.Lost) LoseEye(sim, owner, ClashLossEye);
            else if (passiveOn) GainFuture(BeatGain);
        }

        void IClashOutcomeListener.OnClashOutcome(Simulation sim, Unit owner, Ability ownAbility, in ClashInfo info)
        {
            if (!sim.IsAuthority || !(ownAbility is ValencinaD || ownAbility is ValencinaQ || ownAbility is ValencinaPass)) return;
            var opponent = sim.GetUnit(info.OpponentId);
            if (opponent == null || FindJudged(sim, opponent, info.OpponentAbilityIndex, info.OpponentCast) >= 0) return;
            var outcome = info.Outcome;
            // The engine calls an equal-LVL block a loss for the attacker; for her it is a tie.
            if (info.ViaDefense && outcome == ClashOutcome.Lost && info.DefenseLevel <= OwnAttackLevel(owner, opponent))
                outcome = ClashOutcome.Tied;
            PayClash(sim, owner, opponent, outcome);
            if (!IsComboAttack(opponent, info.OpponentAbilityIndex)) CountClashAsRead(sim, owner, opponent, outcome);
            Remember(sim, opponent.Id, info.OpponentAbilityIndex, info.OpponentCast, VerdictOf(outcome));
        }

        int OwnAttackLevel(Unit owner, Unit opponent) =>
            performingLevel > 0 ? Simulation.BoostLevelAgainst(owner, opponent, performingLevel, arcClampDelta)
            : owner.Dash != null ? Simulation.BoostLevelAgainst(owner, opponent, owner.Dash.Params.Level, owner.Dash.Params.LevelClampDelta) : 0;

        // ---- Active frames ----

        void RememberArc(Vector2 dir, float radius, float angle, in Strike strike)
        {
            arcRemaining = CounterAfter;
            arcDirection = dir;
            arcRadius = radius;
            arcAngle = angle;
            arcLevel = strike.Level;
            arcClampDelta = strike.ClampDelta;
        }

        ActiveStrike FindActiveStrike(Simulation sim, Unit owner, Unit attacker)
        {
            if (Simulation.IsEffectivelyStunned(owner)) return default;
            var at = sim.SeenPosition(owner, attacker);
            if (owner.Dash is DashState dash)
            {
                var source = dash.AbilityIndex >= 0 && dash.AbilityIndex < owner.abilities.Count ? owner.abilities[dash.AbilityIndex] : null;
                if (!(source is ValencinaD || source is ValencinaPass)) return default;
                var forwardEnd = Simulation.TryDirection(owner.Position, dash.Destination, out var dashDir, out double remaining)
                    ? owner.Position + dashDir * (float)Math.Min(remaining, DashCounterForwardReach)
                    : owner.Position;
                float dist = DistanceToSegment(at, owner.Position, forwardEnd);
                if (dash.Moved) dist = Math.Min(dist, DistanceToSegment(at, dash.From, owner.Position));
                if (dist > dash.HitRadius + Simulation.HullRadius) return default;
                return new ActiveStrike
                {
                    Found = true, Pending = true, Level = dash.Params.Level, ClampDelta = dash.Params.LevelClampDelta,
                    Unbreakable = source is IUnbreakableAttack attack && attack.IsUnbreakable(owner, dash),
                };
            }
            if (owner.Casting is ValencinaQ q)
                return owner.CastRemaining <= CounterBefore + TimeEps
                    ? PendingArc(owner, at, Simulation.SafeForward(owner), q.Radius + q.Step, q.Angle, q.CombatLevel, golden: false) : default;
            if (Stage == ValencinaCervoStage.Windup)
                return StageRemaining <= CounterBefore + TimeEps
                    ? PendingArc(owner, at, CervoDirection, HitRadius + HitStep, HitAngle, HitLevel(CervoHit), PressGolden) : default;
            if (arcRemaining > 0f && InArc(owner.Position, arcDirection, at, arcRadius + Simulation.HullRadius, arcAngle, MathF.Cos(arcAngle * MathF.PI / 360f)))
                return new ActiveStrike { Found = true, Level = arcLevel, ClampDelta = arcClampDelta };
            return default;
        }

        ActiveStrike PendingArc(Unit owner, Vector2 at, Vector2 dir, float radius, float angle, int baseLevel, bool golden)
        {
            if (!InArc(owner.Position, dir, at, radius + Simulation.HullRadius, angle, MathF.Cos(angle * MathF.PI / 360f))) return default;
            int level = StrikeLevel(owner, baseLevel, golden, out int clampDelta);
            return new ActiveStrike { Found = true, Pending = true, Level = level, ClampDelta = clampDelta, Unbreakable = Overheated };
        }

        static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float ls = ab.LengthSquared();
            float t = ls <= 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - a, ab) / ls, 0f, 1f);
            return Vector2.Distance(point, a + ab * t);
        }

        // Only this strike is lost; the rest of the chain stays open, unless its press was a miss.
        void CancelStrike(Simulation sim, Unit owner)
        {
            if (owner.Dash != null)
            {
                sim.EndDash(owner, DashEnd.Collide);
                return;
            }
            if (owner.Casting is ValencinaQ q)
            {
                sim.CancelCast(owner, startCooldown: true);
                q.OpenRecast(sim, owner, this);
                return;
            }
            if (Stage != ValencinaCervoStage.Windup) return;
            AdvanceCervo(sim, owner);
            PayMiss(sim, owner);
        }

        /// <summary>What a lost clash leaves to an unbreakable strike. Overheat has already cut all of them, so it takes nothing more.</summary>
        internal float LostClashScale => Overheated ? 1f : 1f - UnbreakableLossDamagePct * 0.01f;

        void WeakenStrike(Unit owner)
        {
            if (owner.Dash != null) owner.Dash.ClashDamageScale = Math.Min(owner.Dash.ClashDamageScale, LostClashScale);
            else WeakenNextStrike();
        }

        internal void WeakenNextStrike() => PendingScale = Math.Min(PendingScale, LostClashScale);

        void StepCombat(Simulation sim, Unit owner, float dt)
        {
            if (arcRemaining > 0f) arcRemaining = Math.Max(0f, arcRemaining - dt);
            StepBursts(sim, owner, dt);
        }

        void ResetCombat()
        {
            judged.Clear();
            bursts.Clear();
            arcRemaining = 0f;
            performingLevel = 0;
            lastReadableHitTick = -1;
            PendingScale = 1f;
            critRoll = CritRoll.None;
            futureGiven = MissPending = CutPending = false;
            EndStreak();
            ClearTalents();
        }
    }
}
