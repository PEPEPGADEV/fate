using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki D (<c>tohno_shiki_d</c>): active instant stance toggle swapping Q/W/E/R between
    /// the Tohno skillset (Q/W/E/R) and the Nanaya skillset (Q/W/E, hiding R).
    /// Cooldowns on both skillsets continue ticking independently while swapped out.
    /// </summary>
    public sealed class TohnoShikiD : Ability
    {
        public const string Name = "tohno_shiki_d";
        public const int CueSwapToNanaya = 1;
        public const int CueSwapToTohno = 2;

        public bool NanayaStance { get; internal set; }

        internal Ability[] NanayaSkills { get; set; }
        internal Ability TohnoR { get; set; }

        public static TohnoShikiD Of(Unit caster) => caster?.FindAbility<TohnoShikiD>();

        public static bool IsNanayaStance(Unit caster) => Of(caster)?.NanayaStance == true;

        public static TohnoShikiD FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new TohnoShikiD
            {
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, Kv1.Float(values, "custom_cooldown", 0.5f)),
            };
        }

        public override bool IsInstantToggle => true;
        public override bool CanUseWhileStunned => true;
        public override bool UsableInBuyPhase => true;
        internal override bool BypassesOrderBuffer => true;
        internal override bool BreaksInvisibilityOnCast => false;

        public override bool IsToggleOn(Unit caster) => NanayaStance;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !caster.HasModifierActionBlocker
            && (sim == null || !sim.IsAbilityBlockedByDuelIntrusion(caster, this))
            && IsReadyFor(sim, caster) && CanCast(sim, caster);

        internal bool Toggle(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.HasModifierActionBlocker)
                return false;
            if (!IsReadyFor(sim, caster) || !CanCast(sim, caster))
                return false;

            NanayaStance = !NanayaStance;
            ApplyCompleteCooldown(sim, caster);

            if (sim != null)
            {
                int selfIdx = caster.abilities.IndexOf(this);
                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx,
                        position: caster.Position,
                        secondaryId: NanayaStance ? CueSwapToNanaya : CueSwapToTohno);
            }
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Toggle(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Toggle(sim, caster);
            return true;
        }

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (!NanayaStance || NanayaSkills == null || slot == null)
                return null;
            for (int i = 0; i < NanayaSkills.Length; i++)
            {
                if (NanayaSkills[i] != null && NanayaSkills[i].CastFrom == slot)
                    return NanayaSkills[i];
            }
            return null;
        }

        public override bool HidesOtherSlots(Unit caster, int slotAbilityIndex)
        {
            if (!NanayaStance || TohnoR == null || caster == null)
                return false;
            return slotAbilityIndex >= 0 && slotAbilityIndex < caster.abilities.Count
                && caster.abilities[slotAbilityIndex] == TohnoR;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            NanayaStance = false;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            NanayaStance = false;
        }

        internal override bool HasSnapshotState => NanayaStance;

        internal override void WriteState(BinaryWriter w) => w.Write(NanayaStance);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) => NanayaStance = r.ReadBoolean();

        internal override void ResetSnapshotState() => NanayaStance = false;
    }
}
