using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Valencina T, Time to Hunt: marks one enemy hero as her Game Target. Her team sees the prey through fog, clashes with
    /// it give more AF, and her dashes run through everyone else untouched. A clash with any other hero is a distraction: no
    /// AF, less eye. The mark lives here, not in a modifier, so the owner predicts it together with her dashes.
    /// </summary>
    public sealed class ValencinaT : Ability
    {
        public const string Name = "valencina_t";
        const float MaxMark = 60f;

        public float CastRange { get; private set; } = 1400f;
        public float MarkDuration { get; private set; } = 10f;
        /// <summary>AF that a clash with the prey gives on top of the usual.</summary>
        public int PreyFutureBonus { get; private set; } = 1;

        /// <summary>Unit id of the Game Target, or -1.</summary>
        public int PreyId { get; internal set; } = -1;
        public float MarkRemaining { get; internal set; }

        public static ValencinaT Of(Unit unit) => unit?.FindAbility<ValencinaT>();

        public static ValencinaT FromData()
        {
            var v = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new ValencinaT
            {
                Cooldown = Kv1.Float(v, "custom_cooldown", 30f),
                CastRange = Math.Max(1f, Kv1.Float(v, "cast_range", 1400f)),
                MarkDuration = Math.Clamp(Kv1.Float(v, "duration", 10f), 0.1f, MaxMark),
                PreyFutureBonus = Math.Clamp((int)Kv1.Float(v, "prey_future_bonus", 1f), 0, 10),
            };
        }

        public override bool RequiresUnitTarget => true;
        public override float UnitCastRange => CastRange;
        public override float RangeHint => CastRange;
        internal override bool PreservesMoveOnCast => true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit != null && target.Unit.Kind == UnitKind.Hero
            && sim.CanHitEnemy(caster, target.Unit, isDirect: true) && sim.IsVisibleToTeam(target.Unit, caster.Team);

        // Overheat takes the mark away, so it does not give a new one either; on an empty eye it is about to begin.
        protected internal override bool CanCast(Simulation sim, Unit caster) => !(ValencinaD.Of(caster) is ValencinaD d) || (!d.Overheated && d.Eye > 0);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = MarkRemaining;
            return PreyId >= 0 ? Math.Clamp(MarkRemaining / MarkDuration, 0f, 1f) : -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (target.Unit == null || !sim.CanHitEnemy(caster, target.Unit, isDirect: true)) return;
            Mark(target.Unit, MarkDuration);
            ValencinaD.Of(caster)?.Cue(sim, caster, ValencinaCue.Hunt, at: target.Unit.Position);
        }

        /// <summary>One prey at a time: a new mark replaces the old one.</summary>
        internal void Mark(Unit prey, float duration)
        {
            PreyId = prey.Id;
            MarkRemaining = Math.Min(MaxMark, duration);
        }

        internal void DropMark()
        {
            PreyId = -1;
            MarkRemaining = 0f;
        }

        // ---- Rules of the hunt ----

        /// <summary>While hunting, her dashes and auto-aim know only the prey; without a mark everyone is fair game.</summary>
        internal static bool CanPursue(Unit caster, Unit target) =>
            !(Of(caster) is ValencinaT hunt) || hunt.PreyId < 0 || hunt.PreyId == target.Id;

        internal int FutureBonus(Unit opponent) => PreyId >= 0 && opponent.Id == PreyId ? PreyFutureBonus : 0;

        internal bool IsDistraction(Unit opponent) => PreyId >= 0 && opponent.Id != PreyId && opponent.Kind == UnitKind.Hero;

        public override bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            bool marked = PreyId >= 0 && PreyId == targetId;
            remainingSeconds = marked ? MarkRemaining : 0f;
            return marked;
        }

        internal override bool RevealsTargetWithTrueSight(Unit owner, Unit target) => target != null && PreyId >= 0 && PreyId == target.Id;

        internal override void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (dispelledTarget != null && dispelledTarget.Id == PreyId) DropMark();
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (PreyId < 0) return;
            MarkRemaining -= dt;
            if (MarkRemaining <= 1e-4f || !(sim.GetUnit(PreyId) is Unit prey) || !prey.IsAlive) DropMark();
        }

        internal override void CancelActive(Simulation sim, Unit caster) => DropMark();
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => DropMark();
        internal override void OnRoundReset(Simulation sim, Unit caster) => DropMark();

        internal override bool HasSnapshotState => PreyId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PreyId);
            w.Write(MarkRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int prey = r.ReadInt32();
            float remaining = r.ReadSingle();
            if (prey < 0 || sim.GetUnit(prey) == null || !(remaining >= 0f && remaining <= MaxMark))
                throw new InvalidDataException("Bad ValencinaT snapshot state.");
            PreyId = prey;
            MarkRemaining = remaining;
        }

        internal override void ResetSnapshotState() => DropMark();
    }
}