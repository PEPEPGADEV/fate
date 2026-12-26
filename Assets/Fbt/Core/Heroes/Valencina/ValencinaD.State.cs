using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Snapshot state and resets. Clash bookkeeping and the pending half of a double Burst are authority-only and stay out.
    public sealed partial class ValencinaD
    {
        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            arcRemaining = 0f;
            EndCervo(sim, caster);
            StopRhythm();
            MissPending = CutPending = PressDoubled = false;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            EndCervo(sim, caster);
            StopRhythm();
            ResetCombat();
        }

        /// <summary>The only full refill of the eye besides leaving overheat.</summary>
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            // An eye burnt out at the round end is refilled here: no overheat for it.
            EndCervo(sim, caster, overheats: false);
            ResetSnapshotState();
            if (caster != null) SyncCandle(caster);
        }

        internal override bool HasSnapshotState =>
            Eye != EyeMax || Future != 0 || FutureDecayRemaining != 0f || Overheated || ExitProgress != 0f
            || Rhythm != ValencinaRhythmChain.None || Stage != ValencinaCervoStage.None || PendingScale != 1f || BeatRemaining != 0f
            || Poise != 0 || PoiseDecayRemaining != 0f || Streak != 0 || MissPending || futureGiven || RhythmGrace != 0f || CutPending || Lit || HasTalentState;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Eye);
            w.Write((byte)Future);
            w.Write(FutureDecayRemaining);
            w.Write(PeakElapsed);
            w.Write((byte)((Overheated ? 1 : 0) | (PressGolden ? 2 : 0) | (LungeUnbreakable ? 8 : 0) | (MissPending ? 16 : 0) | (futureGiven ? 32 : 0) | (CutPending ? 64 : 0) | (Lit ? 128 : 0)));
            w.Write(ExitProgress);
            w.Write(PendingScale);
            w.Write((byte)Rhythm);
            w.Write(RhythmElapsed);
            w.Write(RhythmZoneStart);
            w.Write((byte)RhythmSecond);
            w.Write(RhythmSecondStart);
            w.Write(BeatRemaining);
            w.Write((byte)Stage);
            w.Write((byte)CervoHit);
            w.Write(StageRemaining);
            w.Write(CervoElapsed);
            w.Write(CervoDirection.X);
            w.Write(CervoDirection.Y);
            w.Write((byte)Poise);
            w.Write(PoiseDecayRemaining);
            w.Write((byte)Streak);
            w.Write(StreakRemaining);
            w.Write(RhythmGrace);
            WriteTalents(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte eye = r.ReadByte(), future = r.ReadByte();
            float decay = r.ReadSingle(), peak = r.ReadSingle();
            byte flags = r.ReadByte();
            float exit = r.ReadSingle(), scale = r.ReadSingle();
            byte rhythm = r.ReadByte();
            float elapsed = r.ReadSingle(), zone = r.ReadSingle();
            byte second = r.ReadByte();
            float secondZone = r.ReadSingle(), beat = r.ReadSingle();
            byte stage = r.ReadByte(), hit = r.ReadByte();
            float remaining = r.ReadSingle(), cervoElapsed = r.ReadSingle();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            byte poise = r.ReadByte();
            float poiseDecay = r.ReadSingle();
            byte streak = r.ReadByte();
            float streakLeft = r.ReadSingle(), grace = r.ReadSingle();
            if (eye > EyeMax || future > FutureMax || (flags & 4) != 0
                || !InRange(decay, 60f) || !InRange(peak, Math.Max(PeakEyeInterval, ValencinaTalents.CandelaEyeInterval)) || !InRange(exit, OverheatExit) || !InRange(scale, 1f)
                || rhythm > (byte)ValencinaRhythmChain.G || !InRange(elapsed, RhythmLength + MaxGrace) || !InRange(grace, MaxGrace) || !InRange(zone, RhythmLength) || !InRange(beat, SkillBeat)
                || second > (byte)ValencinaRhythmChain.G || (second != 0 && (rhythm == 0 || second == rhythm)) || !InRange(secondZone, RhythmLength)
                || stage > (byte)ValencinaCervoStage.Stance || hit > CervoHits || !InRange(remaining, 30f) || !InRange(cervoElapsed, 60f)
                || !Simulation.IsFinite(dir) || poise > PoiseMax || !InRange(poiseDecay, 60f) || streak > StreakMax || !InRange(streakLeft, 60f))
                throw new InvalidDataException("Bad ValencinaD snapshot state.");
            Eye = eye;
            Future = future;
            FutureDecayRemaining = decay;
            PeakElapsed = peak;
            Overheated = (flags & 1) != 0;
            PressGolden = (flags & 2) != 0;
            LungeUnbreakable = (flags & 8) != 0;
            MissPending = (flags & 16) != 0;
            futureGiven = (flags & 32) != 0;
            CutPending = (flags & 64) != 0;
            Lit = (flags & 128) != 0;
            ExitProgress = exit;
            PendingScale = scale;
            Rhythm = (ValencinaRhythmChain)rhythm;
            RhythmElapsed = elapsed;
            RhythmZoneStart = zone;
            RhythmSecond = (ValencinaRhythmChain)second;
            RhythmSecondStart = secondZone;
            BeatRemaining = beat;
            Stage = (ValencinaCervoStage)stage;
            CervoHit = hit;
            StageRemaining = remaining;
            CervoElapsed = cervoElapsed;
            CervoDirection = dir;
            Poise = poise;
            PoiseDecayRemaining = poiseDecay;
            Streak = streak;
            StreakRemaining = streakLeft;
            RhythmGrace = grace;
            ClearRhythmHistory();
            ReadTalents(r);
        }

        static bool InRange(float value, float max) => value >= 0f && value <= max + 1e-3f;

        internal override void ResetSnapshotState()
        {
            Eye = EyeMax;
            DropFuture();
            Overheated = Lit = candle = false;
            ExitProgress = 0f;
            BeatRemaining = 0f;
            Poise = 0;
            PoiseDecayRemaining = 0f;
            StopRhythm();
            RhythmGrace = 0f;
            ClearCervo();
            ResetCombat();
        }
    }
}
