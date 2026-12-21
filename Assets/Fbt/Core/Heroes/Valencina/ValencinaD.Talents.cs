using System;
using System.IO;

namespace Fbt.Core
{
    // What the talents keep on D. The whites and yellows first, then the two reds. Contrappunto: E inside a series makes its next strike and reads meanwhile. Candela: full AF for a burning eye.
    public sealed partial class ValencinaD
    {
        // ---- In Step ----

        public float InStepRemaining { get; internal set; }

        // ---- La Spada di Palermo ----

        public int SpadaStacks { get; internal set; }
        public float SpadaRemaining { get; internal set; }

        void GainSpada(Unit owner)
        {
            if (!ValencinaTalents.Has(owner, ValencinaTalents.Spada)) return;
            SpadaStacks = Math.Min(ValencinaTalents.SpadaMax, SpadaStacks + 1);
            SpadaRemaining = ValencinaTalents.SpadaDuration;
        }

        /// <summary>What La Spada and Red Line add to a skill strike.</summary>
        float TalentDamage(Unit owner) => owner == null || owner.ArePassivesDisabled ? 1f
            : 1f + SpadaStacks * ValencinaTalents.SpadaDamagePct * 0.01f
            + (AtPeak && ValencinaTalents.Has(owner, ValencinaTalents.RedLine) ? ValencinaTalents.RedLineDamagePct * 0.01f : 0f);

        // ---- Fuoco a Volonta ----

        /// <summary>Golden hits on heroes since the last empowered attack it gave.</summary>
        public int FuocoHits { get; internal set; }

        void CountFuoco(Unit owner)
        {
            if (!ValencinaTalents.Has(owner, ValencinaTalents.Fuoco) || ++FuocoHits < ValencinaTalents.FuocoHits) return;
            FuocoHits = 0;
            owner.FindAbility<ValencinaE>()?.Empower();
        }

        // ---- Duelist ----

        /// <summary>The hero she has just beaten in a clash, -1 = nobody.</summary>
        public int DuelTargetId { get; internal set; } = -1;
        public float DuelRemaining { get; internal set; }

        void OpenDuel(Simulation sim, Unit owner, Unit opponent)
        {
            var loser = sim.HealthPoolUnit(opponent);
            if (loser == null || loser.Kind != UnitKind.Hero || !ValencinaTalents.Has(owner, ValencinaTalents.Duelist)) return;
            DuelTargetId = loser.Id;
            DuelRemaining = ValencinaTalents.DuelistDuration;
        }

        bool IsDuelHit(Simulation sim, Unit target, in Strike strike) => strike.Golden && DuelTargetId >= 0 && sim.HealthPoolUnit(target)?.Id == DuelTargetId;

        void CloseDuel()
        {
            DuelTargetId = -1;
            DuelRemaining = 0f;
        }

        // ---- Contrattempo ----

        /// <summary>The needle of the running scale goes backwards. Time still runs forward: only the picture is mirrored and the zone is late.</summary>
        public bool RhythmReversed { get; internal set; }
        /// <summary>The strike being made was pressed on the beat of such a scale.</summary>
        internal bool PressDoubled { get; set; }

        // Every fourth scale of an unbroken streak.
        bool TurnsScale(Unit owner) => Streak < StreakMax && Streak % (ValencinaTalents.ContrattempoStreak + 1) == ValencinaTalents.ContrattempoStreak
            && ValencinaTalents.Has(owner, ValencinaTalents.Contrattempo);

        float ZoneStartOf(float ordinary) => Math.Clamp(RhythmReversed ? ValencinaTalents.ContrattempoZoneStart : ordinary, 0f, RhythmLength);

        // The second hit is bare damage: no statuses, AF or cuts of its own. Same tick, so a kill still belongs to the strike.
        void StrikeAgain(Simulation sim, Unit caster, Unit target, float raw, in Strike strike)
        {
            float dealt = sim.ApplyMagicalDamage(caster, target, AgainstBarrier(sim, caster, target, raw * ValencinaTalents.ContrattempoDamagePct * 0.01f, strike));
            if (!sim.WasHitCountered(caster, target, dealt)) Cue(sim, caster, ValencinaCue.Again, at: target.Position);
        }

        // ---- All of them ----

        void StepTalents(float dt)
        {
            if (InStepRemaining > 0f) InStepRemaining = Math.Max(0f, InStepRemaining - dt);
            if (SpadaStacks > 0 && (SpadaRemaining -= dt) <= TimeEps) DropSpada();
            if (DuelTargetId >= 0 && (DuelRemaining -= dt) <= TimeEps) CloseDuel();
        }

        void DropSpada()
        {
            SpadaStacks = 0;
            SpadaRemaining = 0f;
        }

        void ClearTalents()
        {
            InStepRemaining = 0f;
            FuocoHits = 0;
            DropSpada();
            CloseDuel();
            PressDoubled = false;
            CandleShade = 0f;
        }

        internal void DropLostTalents(Unit owner)
        {
            if (!ValencinaTalents.Has(owner, ValencinaTalents.InStep)) InStepRemaining = 0f;
            if (!ValencinaTalents.Has(owner, ValencinaTalents.Fuoco)) FuocoHits = 0;
            if (!ValencinaTalents.Has(owner, ValencinaTalents.Spada)) DropSpada();
            if (!ValencinaTalents.Has(owner, ValencinaTalents.Duelist)) CloseDuel();
        }

        bool HasTalentState => InStepRemaining != 0f || SpadaStacks != 0 || FuocoHits != 0 || DuelTargetId >= 0 || RhythmReversed || PressDoubled || candle || CandleShade != 0f;

        void WriteTalents(BinaryWriter w)
        {
            w.Write((byte)((RhythmReversed ? 1 : 0) | (PressDoubled ? 2 : 0) | (candle ? 4 : 0)));
            w.Write(InStepRemaining);
            w.Write((byte)SpadaStacks);
            w.Write(SpadaRemaining);
            w.Write((byte)FuocoHits);
            w.Write(DuelTargetId);
            w.Write(DuelRemaining);
            w.Write(CandleShade);
        }

        void ReadTalents(BinaryReader r)
        {
            byte flags = r.ReadByte();
            float inStep = r.ReadSingle();
            byte spada = r.ReadByte();
            float spadaLeft = r.ReadSingle();
            byte fuoco = r.ReadByte();
            int duel = r.ReadInt32();
            float duelLeft = r.ReadSingle();
            float shade = r.ReadSingle();
            if (flags > 7 || !InRange(inStep, ValencinaTalents.InStepDuration) || spada > ValencinaTalents.SpadaMax || !InRange(spadaLeft, ValencinaTalents.SpadaDuration)
                || fuoco >= ValencinaTalents.FuocoHits || duel < -1 || !InRange(duelLeft, ValencinaTalents.DuelistDuration)
                || !InRange(shade, ValencinaTalents.CandelaShadeMax))
                throw new InvalidDataException("Bad Valencina talent snapshot state.");
            RhythmReversed = (flags & 1) != 0;
            PressDoubled = (flags & 2) != 0;
            candle = (flags & 4) != 0;
            InStepRemaining = inStep;
            SpadaStacks = spada;
            SpadaRemaining = spadaLeft;
            FuocoHits = fuoco;
            DuelTargetId = duel;
            DuelRemaining = duelLeft;
            CandleShade = shade;
        }

        // ---- Candela ----

        bool candle; // the talent, looked up every step: GainFromHit and the HUD have no unit at hand
        /// <summary>Candela: her strike has hit a hero, so the eye burns until overheat.</summary>
        public bool Lit { get; internal set; }
        /// <summary>Candela holds her AF at the full.</summary>
        public bool HasCandle => candle;

        internal void SyncCandle(Unit owner)
        {
            candle = ValencinaTalents.HasCandela(owner);
            if (!candle)
            {
                Lit = false;
                CandleShade = 0f;
            }
            else if (!Overheated && !owner.ArePassivesDisabled)
            {
                Future = FutureMax;
                FutureDecayRemaining = FutureDecayDelay;
            }
        }

        void LightCandle(Unit target)
        {
            if (candle && !Overheated && target.Kind == UnitKind.Hero) Lit = true;
        }

        /// <summary>Candela on the hunt: seconds the lit candle does not burn the eye.</summary>
        public float CandleShade { get; internal set; }

        /// <summary>The prey of her T was pressed (a won or tied clash, a golden hit): the candle stops burning a while.</summary>
        void ShadeCandle(Unit owner, Unit target)
        {
            if (!candle || !Lit || Overheated || target == null || ValencinaT.Of(owner)?.PreyId != target.Id) return;
            CandleShade = Math.Min(ValencinaTalents.CandelaShadeMax, CandleShade + ValencinaTalents.CandelaShadeSeconds);
        }

        // ---- Contrappunto ----

        /// <summary>Nothing was read: the strike being made is the last of its series.</summary>
        internal bool CutPending { get; set; }

        /// <summary>The chain an E pressed now would continue. G is not one of them: there E stays what it is.</summary>
        internal ValencinaRhythmChain CounterpointChain(Unit owner) =>
            !Overheated && Rhythm != ValencinaRhythmChain.G && ValencinaTalents.HasContrappunto(owner) ? Rhythm : ValencinaRhythmChain.None;

        /// <summary>Makes the next strike of the open chain in place of its own key. Golden = pressed in the zone; false when there was no strike to make.</summary>
        internal bool StrikeFromRead(Simulation sim, Unit owner, ValencinaRhythmChain chain, CastTarget target, out bool golden)
        {
            golden = false;
            var slot = SlotOf(owner, chain);
            if (slot == null) return false;
            var strike = slot.ActiveForm(sim, owner);
            if (strike == slot && !(strike == this && Stage == ValencinaCervoStage.Open)) return false; // its window is already shut
            if (!sim.IssueCast(owner, strike, CastTarget.At(target.Point))) return false;
            golden = !MissPending;
            return true;
        }

        /// <summary>Ends the open series of <paramref name="chain"/>: at once while it waits for a press, else after the strike being made.</summary>
        internal void CutChain(Simulation sim, Unit owner, ValencinaRhythmChain chain)
        {
            switch (SlotOf(owner, chain))
            {
                case ValencinaD _:
                    if (Stage == ValencinaCervoStage.Open) EndCervo(sim, owner);
                    else CutPending = Stage == ValencinaCervoStage.Windup;
                    break;
                case ValencinaQ q when q.RecastRemaining > 0f:
                    q.RecastRemaining = 0f;
                    DropRhythm(chain);
                    break;
                case ValencinaW w when w.RecastRemaining > 0f:
                    w.CloseRecast();
                    DropRhythm(chain);
                    break;
                case ValencinaSeries series:
                    if (series.RecastRemaining > 0f)
                    {
                        series.DropSeries(sim, owner);
                        DropRhythm(chain);
                    }
                    else CutPending = series.IsStriking(owner);
                    break;
            }
        }

        internal bool TakeCut()
        {
            bool cut = CutPending;
            CutPending = false;
            return cut;
        }

        // A clash of two dashes is decided before either hits: a read made during her own strike must be asked here too.
        bool ReadsClash(Simulation sim, Unit owner, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentLevel)
        {
            if (opponent == null || opponent.Kind == UnitKind.Master || IsComboAttack(opponent, opponentAbility)) return false;
            if (!ValencinaTalents.HasContrappunto(owner) || owner.FindAbility<ValencinaE>()?.Chain == ValencinaRhythmChain.None
                || !TryRead(sim, owner, opponent, opponentLevel)) return false;
            Remember(sim, opponent.Id, opponentAbility, opponentCast, Verdict.Read);
            return true;
        }
    }
}