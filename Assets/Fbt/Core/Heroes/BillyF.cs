using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>Billy F — Reload!: instant 10 s cooldown cylinder refill preserving movement (2 s CD with Red 1 <see cref="BillyTalents.FirstPerson"/>). With Yellow 1 (<see cref="BillyTalents.Stash"/>), reduces remaining cooldown of all other abilities by 6 s and grants 600 move speed with slow immunity for 2 s (10 s internal CD under Red 1).</summary>
    public sealed class BillyF : Ability
    {
        public const string Name = "billy_reload";
        public const short CueReload = 1;

        public float StashCooldownRemaining { get; private set; }

        internal override bool PreservesMoveOnCast => true;

        public override float EffectiveCooldown(Unit caster) =>
            (BillyTalents.HasFirstPerson(caster) ? BillyTalents.FirstPersonReloadCooldown : Cooldown)
            * (caster != null ? caster.CooldownMultiplier : 1f);

        public static BillyF FromData() => new BillyF
        {
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
        };

        public static BillyF Of(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Loadouts.Billy)
                return list.Count > 4 ? list[4] as BillyF : null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is BillyF f) return f;
            return null;
        }

        internal void ClearStashCooldown() => StashCooldownRemaining = 0f;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            BillyD.Of(caster)?.Refill(sim, caster, animate: true);
            bool fp = BillyTalents.HasFirstPerson(caster);
            if (BillyTalents.HasStash(caster) && (!fp || StashCooldownRemaining <= 0f))
            {
                for (int i = 0; i < caster.abilities.Count; i++)
                {
                    var ab = caster.abilities[i];
                    if (ab == this || !(ab.CooldownRemaining > 0f)) continue;
                    ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - BillyTalents.StashCooldownReduction);
                }
                var haste = sim.ApplyModifier<BillyStashHasteModifier>(caster, caster, BillyTalents.StashHasteDuration);
                if (haste != null)
                {
                    haste.MoveSpeed = BillyTalents.StashHasteMoveSpeed;
                    haste.TotalDuration = BillyTalents.StashHasteDuration;
                }
                if (fp)
                    StashCooldownRemaining = sim.Wtf ? 0f : BillyTalents.FirstPersonStashInternalCooldown;
            }
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueReload);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (sim.Wtf && StashCooldownRemaining > 0f)
                StashCooldownRemaining = 0f;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (StashCooldownRemaining > 0f)
                StashCooldownRemaining = StashCooldownRemaining - cdDt <= 1e-4f ? 0f : StashCooldownRemaining - cdDt;
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (StashCooldownRemaining > 0f)
                StashCooldownRemaining = StashCooldownRemaining - dt <= 1e-4f ? 0f : StashCooldownRemaining - dt;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => StashCooldownRemaining = 0f;
        internal override void ResetRoundUsage() => StashCooldownRemaining = 0f;

        internal override bool HasSnapshotState => StashCooldownRemaining > 0f;
        internal override void ResetSnapshotState() => StashCooldownRemaining = 0f;
        internal override void WriteState(BinaryWriter w) => w.Write(StashCooldownRemaining);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float cd = r.ReadSingle();
            if (!(cd >= 0f && cd <= 60f))
                throw new InvalidDataException("Bad BillyF stash cooldown.");
            StashCooldownRemaining = cd;
        }
    }
}
