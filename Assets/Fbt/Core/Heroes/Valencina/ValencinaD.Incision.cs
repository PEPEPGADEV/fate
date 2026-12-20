using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    // Incision: golden hits on one hero leave cuts, enough of them open a mark that both sides see, and the last hit of D
    // or R tears it in one blow. It asks for her own rhythm only: the shared Tremor and Burn of a team neither help nor harm it.
    public sealed partial class ValencinaD
    {
        public int IncisionCuts { get; private set; } = 3;
        /// <summary>Seconds an unfinished row of cuts waits for the next golden hit.</summary>
        public float IncisionCutDuration { get; private set; } = 8f;
        /// <summary>Seconds an open mark stands.</summary>
        public float IncisionDuration { get; private set; } = 6f;
        /// <summary>Added to the multiplier of the strike that tears the mark, so gold, crit and slips count for it too.</summary>
        public float IncisionDamageMultiplier { get; private set; } = 1.4f;

        void LoadIncision(Dictionary<string, object> v)
        {
            IncisionCuts = Math.Clamp((int)Kv1.Float(v, "incision_cuts", 3f), 1, ValencinaIncisionModifier.MaxCuts);
            IncisionCutDuration = Math.Clamp(Kv1.Float(v, "incision_cut_duration", 8f), 0.1f, ValencinaIncisionModifier.MaxDuration);
            IncisionDuration = Math.Clamp(Kv1.Float(v, "incision_duration", 6f), 0.1f, ValencinaIncisionModifier.MaxDuration);
            IncisionDamageMultiplier = Math.Max(0f, Kv1.Float(v, "incision_damage_multiplier", 1.4f));
        }

        /// <summary>The open mark this strike would tear on the target, or null. A lost clash and overheat leave it in place.</summary>
        ValencinaIncisionModifier TearableIncision(Simulation sim, Unit caster, Unit target, in Strike strike) =>
            strike.Tears && strike.Scale >= 1f && !Overheated
            && ValencinaIncisionModifier.Of(sim.HealthPoolUnit(target), caster) is { IsOpen: true } mark ? mark : null;

        internal float WithTear(Simulation sim, Unit caster, Unit target, float multiplier, in Strike strike) =>
            TearableIncision(sim, caster, target, strike) != null ? multiplier + IncisionDamageMultiplier : multiplier;

        void TearIncision(Simulation sim, Unit caster, ValencinaIncisionModifier mark)
        {
            var wounded = mark.Parent;
            if (sim.IsAuthority) wounded.modifiers.Remove(mark);
            if (sim.IsAuthority && wounded.IsAlive && ValencinaTalents.Has(caster, ValencinaTalents.DeepCut))
                StatusEffects.ApplyBurn(sim, caster, wounded, ValencinaTalents.DeepCutBurn, Burn, source: this);
            Cue(sim, caster, ValencinaCue.Tear, at: wounded.Position);
        }

        /// <summary>Cuts that open the mark on this hero; Preda Segnata splits them between the prey of T and the rest.</summary>
        int CutsNeeded(Unit caster, Unit host) => !ValencinaTalents.Has(caster, ValencinaTalents.Preda) ? IncisionCuts
            : ValencinaT.Of(caster)?.PreyId == host.Id ? ValencinaTalents.PredaCuts : ValencinaTalents.PredaOtherCuts;

        // The last hits of D and R only tear. An open mark is not renewed: its end stays readable for the one who carries it.
        void CutIncision(Simulation sim, Unit caster, Unit target, in Strike strike)
        {
            var host = sim.HealthPoolUnit(target);
            if (!sim.IsAuthority || caster.ArePassivesDisabled || !strike.Golden || strike.Tears || strike.Scale < 1f || host == null || host.Kind != UnitKind.Hero || !host.IsAlive) return;
            var mark = ValencinaIncisionModifier.Of(host, caster);
            if (mark is { IsOpen: true } || (mark != null && mark.LastCutTick == sim.Tick)) return; // a hero and his Stand are one body
            mark = sim.ApplyModifier<ValencinaIncisionModifier>(host, caster, IncisionCutDuration);
            if (mark == null) return;
            mark.Needed = CutsNeeded(caster, host);
            mark.Cuts = Math.Min(mark.Needed, mark.Cuts + 1); // a hero may become prey with more cuts than that takes
            mark.LastCutTick = sim.Tick;
            mark.TotalDuration = mark.Remaining = mark.IsOpen ? IncisionDuration : IncisionCutDuration;
            if (mark.IsOpen) Cue(sim, caster, ValencinaCue.Incision, at: host.Position);
        }
    }

    /// <summary>
    /// Valencina's Incision on an enemy hero: cuts of her golden hits, then an open mark that the last hit of her D or R tears.
    /// One per Valencina, a dispel closes it.
    /// </summary>
    public sealed class ValencinaIncisionModifier : Modifier
    {
        internal const float MaxDuration = 60f;
        internal const int MaxCuts = 10;

        public float TotalDuration { get; internal set; } = 6f;
        public int Cuts { get; internal set; }
        public int Needed { get; internal set; } = 3;
        public bool IsOpen => Cuts >= Needed;
        // Authority only.
        internal long LastCutTick = -1;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnCasterLoadoutChange => true;

        public static ValencinaIncisionModifier Of(Unit unit, Unit caster)
        {
            if (unit != null && caster != null)
                foreach (var m in unit.modifiers) if (m is ValencinaIncisionModifier mark && mark.Caster?.Id == caster.Id) return mark;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(TotalDuration);
            w.Write((byte)Cuts);
            w.Write((byte)Needed);
        }

        internal override void Read(BinaryReader r)
        {
            TotalDuration = r.ReadSingle();
            Cuts = r.ReadByte();
            Needed = r.ReadByte();
            if (!(TotalDuration > 0f && TotalDuration <= MaxDuration) || Needed < 1 || Needed > MaxCuts || Cuts > Needed)
                throw new InvalidDataException("Bad Valencina incision modifier.");
        }
    }
}