using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Dedicated hidden ability for Yoshikage Kira's Yellow 8 talent (<see cref="KiraTalents.SeveredHand"/> — "Отрезать руку!"),
    /// bound to its own keybind (<c>ActionBinding.SeveredHand</c>, default <c>Z</c>) so it never overlaps with
    /// <see cref="KiraF"/> (<c>F</c> / <c>Alt+F</c>).
    /// Usable once per round even under normal dispellable stuns (never inside undispellable combo locks):
    /// cuts max HP by 25% until round end (clamping current HP only if above the new max), dispels normal debuffs,
    /// leaps away into 2.2 s invisibility + 30% haste, drops a crawling severed-hand bomb mine, and enrages active SHA.
    /// </summary>
    public sealed class KiraSeveredHand : Ability, ISpecialActionAbility
    {
        public const string Name = "kira_severed_hand";

        public bool UsedThisRound { get; internal set; }

        public static KiraSeveredHand Of(Unit owner) => owner?.FindAbility<KiraSeveredHand>();

        public override bool IsPassive => false;
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override bool AllowsOptionalUnitTarget(Unit caster) => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool AllowsSelfTarget(Unit caster) => true;
        public override bool CanUseWhileStunned => true;
        public override bool CanBypassCooldown(Unit caster) => CanUseSeveredHand(caster?.ownerSim, caster);

        public bool HasSpecialAction(Unit owner) =>
            owner != null && owner.HasTalent(KiraTalents.SeveredHand);

        public bool CanTriggerSpecialAction(Simulation sim, Unit owner) =>
            CanUseSeveredHand(sim, owner);

        public string SpecialActionRejectReason(Simulation sim, Unit owner)
        {
            if (owner == null || !owner.IsAlive) return "ГЕРОЙ ПОГИБ";
            if (!owner.HasTalent(KiraTalents.SeveredHand)) return "ТАЛАНТ НЕ ИЗУЧЕН";
            if (sim != null)
            {
                if (sim.Rounds.Duel.IsPreFight) return "ДО НАЧАЛА ДУЭЛИ";
                if (sim.IsBenchedInDuel(owner)) return "ДУЭЛЬ 1×1";
                if (sim.Rounds.InBuyPhase) return "ФАЗА ЗАКУПКИ";
            }
            if (UsedThisRound && !(sim != null && sim.Wtf)) return "УЖЕ ИСПОЛЬЗОВАНО В РАУНДЕ";
            if (Simulation.HasUndispellableStun(owner) || owner.IsComboProtected || owner.IsComboAnchored
                || KiraCombo.Of(owner)?.Stage == KiraBtdStage.Cinematic)
                return "НЕЛЬЗЯ В КОМБО";
            if (owner.IsSilenced) return "БЕЗМОЛВИЕ";
            return "НЕ ГОТОВО";
        }

        public bool CanUseSeveredHand(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || !caster.HasTalent(KiraTalents.SeveredHand))
                return false;
            if (sim != null && (sim.Rounds.Duel.IsPreFight || sim.IsBenchedInDuel(caster) || sim.Rounds.InBuyPhase))
                return false;
            if (UsedThisRound && !(sim != null && sim.Wtf))
                return false;
            if (caster.IsSilenced || caster.HasModifierActionBlocker || caster.IsComboProtected || caster.IsComboAnchored)
                return false;
            if (Simulation.HasUndispellableStun(caster))
                return false;
            if (KiraCombo.Of(caster)?.Stage == KiraBtdStage.Cinematic)
                return false;
            if (sim != null && sim.IsAbilityBlockedInDuel(caster, this))
                return false;
            return true;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null || target.Unit == caster;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            CanUseSeveredHand(sim, caster);

        public override bool IsReadyFor(Unit caster) =>
            CanUseSeveredHand(caster?.ownerSim, caster);

        public override bool IsReadyFor(Simulation sim, Unit caster) =>
            CanUseSeveredHand(sim ?? caster?.ownerSim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            CanUseSeveredHand(sim, caster);

        internal override bool CanInterceptCast(Simulation sim, Unit caster) =>
            CanUseSeveredHand(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (!CanUseSeveredHand(sim, caster))
                return false;
            TriggerEscape(sim, caster);
            handled = true;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (CanUseSeveredHand(sim, caster))
                TriggerEscape(sim, caster);
        }

        void TriggerEscape(Simulation sim, Unit caster)
        {
            UsedThisRound = true;
            // MaxHealth immediately reflects the -25% penalty via KiraStandController.MaxHealthBonus;
            // clamp current Health ONLY if it exceeds the new reduced maximum.
            float newMaxHp = caster.MaxHealth;
            if (caster.Health > newMaxHp)
                caster.Health = newMaxHp;

            if (caster.Casting != null && !caster.Casting.IsComboFor(caster))
                sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null && !caster.IsComboAnchored)
                sim.EndDash(caster, DashEnd.Interrupted);

            var dropPos = caster.Position;
            if (sim.IsAuthority)
            {
                sim.Dispel(caster, strong: false, buffs: false, debuffs: true);
                KiraF.RemoveLeftHandWeight(caster);
                KiraD.Of(caster)?.TryAddSeveredHandMine(sim, caster, dropPos);
                sim.ApplyModifier<InvisibleModifier>(caster, caster, KiraTalents.SeveredHandStealthDuration, isDirect: true);
                var haste = sim.ApplyModifier<KiraSeveredHandStealthModifier>(caster, caster, KiraTalents.SeveredHandStealthDuration, isDirect: true);
                if (haste != null)
                    haste.BonusPercent = KiraTalents.SeveredHandHastePercent;
            }

            // Escape leap away from the closest visible enemy hero (or backward).
            Vector2 escapeDir = -Simulation.SafeForward(caster);
            float nearestSq = 900f * 900f;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero || !sim.CanHitEnemy(caster, u, isDirect: false) || !sim.IsVisibleTo(u, caster)) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq > 1f && dSq < nearestSq)
                {
                    nearestSq = dSq;
                    escapeDir = Simulation.SafeDirection(u.Position, caster.Position, escapeDir, out _);
                }
            }

            if (!caster.IsAnchored && !caster.IsComboAnchored && !sim.IsKnockbackBlocked(caster, caster))
            {
                sim.ApplyKnockback(
                    caster,
                    caster,
                    escapeDir,
                    KiraTalents.SeveredHandEscapeDistance,
                    KiraTalents.SeveredHandEscapeDuration,
                    KiraTalents.SeveredHandEscapeHeight,
                    isDirect: true,
                    source: this);
            }

            KiraF.Of(caster)?.EnrageActiveSha(sim, caster);
            EmitCue(sim, caster, KiraCue.SeveredHandEscape, dropPos);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            UsedThisRound = false;
            CooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState => UsedThisRound;

        internal override void WriteState(BinaryWriter w) => w.Write(UsedThisRound);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster) =>
            UsedThisRound = r.ReadBoolean();

        internal override void ResetSnapshotState() => UsedThisRound = false;
    }
}
