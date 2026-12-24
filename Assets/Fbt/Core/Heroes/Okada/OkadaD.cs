using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Okada D — Manslayer &amp; Blade Deflect («Убийца людей / Отвод клинка»).
    /// Active: instant Manslayer empowerment plus a stationary 0.60 s LVL-2 deflect parry stance (+0.15 s with Hitokiri of Tosa).
    /// Parrying or blocking an enemy ability during the stance steals its technique into Okada R (<see cref="OkadaShimatsuken"/>),
    /// resets R cooldown, sets D cooldown to 3 s (vs 10 s on whiff), unlocks movement immediately, and extends Manslayer.
    /// Passive (<see cref="IHeroKillListener"/>): triggers Manslayer on enemy hero kills/nearby deaths, hosts passive talent stats,
    /// Sky on that Day resets/heal/reveal, and Money-maker Dream bonus gold &amp; item CDR.
    /// </summary>
    public sealed class OkadaD : Ability, IPassiveStatsAbility, IHeroKillListener, ISlotHighlightAbility
    {
        public const string Name = "okada_manslayer";

        public float ActiveDuration { get; private set; } = 4.5f;
        public float PassiveDuration { get; private set; } = 7.0f;
        public float PassiveRadius { get; private set; } = 350f;
        public float ParryDuration { get; private set; } = 0.60f;
        public int ParryLevel { get; private set; } = 2;
        public float ParryGraceDuration { get; private set; } = 0.15f;
        public float ParrySuccessCooldown { get; private set; } = 3.0f;
        public float ParryManslayerBonus { get; private set; } = 2.0f;
        public const float ParryInterruptRange = 480f;
        public const float ParryStaggerDuration = 0.35f;

        // Serialized runtime parry window state
        public float ParryRemaining { get; private set; }
        public float ParryTotalDuration { get; private set; } = 0.60f;
        public bool ParryStoleThisCast { get; private set; }

        public bool IsParryActive => ParryRemaining > 1e-4f;

        public override DamageKind DamageKind => DamageKind.None;
        public override bool HasCombatLevel => true;
        public override int BaseCombatLevel => ParryLevel;
        internal override bool HasSnapshotState => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool BlocksActions(Unit caster) => IsParryActive && !ParryStoleThisCast;
        internal override bool BlocksOrder(Unit caster, Order order) => IsParryActive && !ParryStoleThisCast;

        public static OkadaD FromData() => new OkadaD
        {
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            ActiveDuration = HeroData.Value(Name, "active_duration"),
            PassiveDuration = HeroData.Value(Name, "passive_duration"),
            PassiveRadius = HeroData.Value(Name, "passive_radius"),
            ParryDuration = HeroData.Value(Name, "parry_duration"),
            ParryLevel = Math.Clamp((int)HeroData.Value(Name, "parry_level"), 1, 6),
            ParryGraceDuration = HeroData.Value(Name, "parry_grace"),
            ParrySuccessCooldown = HeroData.Value(Name, "parry_success_cooldown"),
            ParryManslayerBonus = HeroData.Value(Name, "parry_manslayer_bonus"),
        };

        public static OkadaD Of(Unit u) => u?.FindAbility<OkadaD>();

        public override float EffectiveCooldown(Unit caster) =>
            MathF.Max(1f, Cooldown - (OkadaTalents.HasBloodInstinct(caster) ? OkadaTalents.BloodInstinctDCooldownReduction : 0f));

        public float EffectiveActiveDuration(Unit caster) =>
            ActiveDuration + (OkadaTalents.HasContractor(caster) ? OkadaTalents.ContractorActiveDurationBonus : 0f);

        public float EffectivePassiveDuration(Unit caster) =>
            PassiveDuration + (OkadaTalents.HasBloodInstinct(caster) ? OkadaTalents.BloodInstinctPassiveDurationBonus : 0f);

        public float EffectivePassiveRadius(Unit caster) =>
            PassiveRadius + (OkadaTalents.HasContractor(caster) ? OkadaTalents.ContractorPassiveRadiusBonus : 0f);

        public float EffectiveParryDuration(Unit caster) =>
            ParryDuration + (OkadaTalents.HasHitokiriOfTosa(caster) ? OkadaTalents.HitokiriParryDurationBonus : 0f);

        public int EffectiveParryLevel(Unit caster) => ParryLevel;

        public override int EffectiveCombatLevel(Unit caster) => EffectiveParryLevel(caster);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => IsParryActive;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsParryActive && ParryTotalDuration > 1e-4f)
            {
                remainingSeconds = ParryRemaining;
                return Math.Clamp(ParryRemaining / ParryTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        // IPassiveStatsAbility (White 0, White 1, Yellow 11 SA4)
        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            OkadaTalents.HasKeenBlade(owner) ? OkadaTalents.KeenBladeBonusAgi : 0f;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            OkadaTalents.HasKillersStride(owner) ? OkadaTalents.KillersStrideBonusHp : 0f;

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            OkadaTalents.HasKillersStride(owner) ? OkadaTalents.KillersStrideBonusMs : 0f;

        float IPassiveStatsAbility.ItemCooldownPercent(Unit owner) =>
            OkadaTalents.HasMoneyMakerDream(owner) ? OkadaTalents.MoneyMakerItemCdrPercent : 0f;

        internal void GrantManslayer(Simulation sim, Unit owner, float duration)
        {
            if (sim == null || owner == null || !owner.IsAlive || duration <= 0f) return;
            var existing = owner.FindModifier<OkadaManslayerModifier>();
            float finalDur = existing != null ? MathF.Max(existing.Remaining, duration) : duration;
            var mod = sim.ApplyModifier<OkadaManslayerModifier>(owner, owner, finalDur, isDirect: true);
            if (mod != null)
            {
                mod.TotalDuration = MathF.Max(mod.TotalDuration, finalDur);
                mod.EmpoweredHitokiri = OkadaTalents.HasHitokiriOfTosa(owner);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // Lock movement and clear buffered orders so Okada plants cleanly into the parry stance.
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();

            GrantManslayer(sim, caster, EffectiveActiveDuration(caster));

            float parryDur = EffectiveParryDuration(caster);
            ParryRemaining = parryDur;
            ParryTotalDuration = parryDur;
            ParryStoleThisCast = false;

            // ReflectProjectiles: reflects projectiles back (firing OnProjectileParried) while blocking/stopping
            // enemy dashes via EndDash(DashEnd.Blocked) instead of bouncing them aside via ParryDash, and still
            // passes dm.Parry != ParryKind.None for TryInterceptUnitTargetedCast.
            sim.ApplyDefense(caster, caster, EffectiveParryLevel(caster), parryDur, angle: 360f,
                ParryKind.ReflectProjectiles, source: this, persistent: false, projectilesOnly: false, bypassedByUnitTarget: false,
                interceptsUnitTargetCasts: true);

            EmitCue(sim, caster, OkadaCues.DActivate, caster.Position);
            EmitCue(sim, caster, OkadaCues.DParryStart, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ParryRemaining > 0f)
            {
                if (caster.IsStunned)
                {
                    ParryRemaining = 0f;
                    ParryStoleThisCast = false;
                    return;
                }
                if (!ParryStoleThisCast)
                    caster.MoveTarget = null;
                ParryRemaining = MathF.Max(0f, ParryRemaining - dt);
                if (ParryRemaining <= 1e-4f)
                {
                    ParryRemaining = 0f;
                    ParryStoleThisCast = false;
                }
            }
        }

        protected internal override void OnDefenseBlockedAttack(
            Simulation sim, Unit caster, Unit attacker, Unit attackerAbilityOwner,
            Ability attackerAbility, int attackerAbilityIndex, bool parried,
            bool isProjectile, bool isDash, int attackLevel)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (ParryStoleThisCast) return;
            if (attacker == null || attacker.Team == caster.Team) return;

            ParryStoleThisCast = true;

            // Face the attacker immediately for crisp deflect presentation.
            var dir = OkadaCommon.SafeDir(attacker.Position - caster.Position, caster.Facing);
            Simulation.Face(caster, dir, instant: true);

            // Keep brief grace defense against multi-hit frames, then close the parry stance cleanly.
            float grace = MathF.Min(ParryRemaining, ParryGraceDuration);
            ParryRemaining = grace;
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
            {
                if (caster.modifiers[i] is DefenseModifier dm && dm.SourceAbility >= 0
                    && dm.SourceAbility < caster.abilities.Count && caster.abilities[dm.SourceAbility] == this)
                {
                    if (dm.Remaining > grace) dm.Remaining = grace;
                }
            }

            // Reward successful parry: set D cooldown to 3 s (vs 10 s whiff) and extend Manslayer.
            if (CooldownRemaining > ParrySuccessCooldown)
                CooldownRemaining = ParrySuccessCooldown;
            var existingMs = OkadaManslayerModifier.Of(caster);
            float bonusMs = (existingMs != null ? existingMs.Remaining : 0f) + ParryManslayerBonus;
            GrantManslayer(sim, caster, MathF.Max(EffectiveActiveDuration(caster), bonusMs));

            // Directional real parry animation cue: high deflect (projectile), side evade (dash), or low deflect (melee/AoE).
            int parryCue = isProjectile ? OkadaCues.DParryHigh
                : isDash ? OkadaCues.DParryEvade
                : OkadaCues.DParryLow;
            EmitCue(sim, caster, parryCue, caster.Position);

            // Steal enemy skill into Shimatsuken (R) when an actual enemy ability was parried/blocked.
            var owner = attackerAbilityOwner ?? attacker;
            if (attackerAbility != null && owner != null && !attackerAbility.IsPassiveFor(owner))
            {
                OkadaShimatsuken.Of(caster)?.StealFromParry(sim, caster, attacker, owner,
                    attackerAbility, attackerAbilityIndex, isProjectile, isDash, attackLevel);
            }

            // Interrupt close-range non-dash melee/channeling/multi-hit attackers (e.g. MetalBat F Tornado, LeiHeng E)
            // with a brief dispellable parry stagger, strictly obeying the Core interrupt-safety checklist.
            if (!isProjectile && !isDash)
                TryInterruptParriedMeleeAttacker(sim, caster, attacker, owner, attackerAbility, dir);
        }

        void TryInterruptParriedMeleeAttacker(
            Simulation sim, Unit caster, Unit attacker, Unit abilityOwner, Ability attackerAbility, Vector2 dirToAttacker)
        {
            if (attacker == null || !attacker.IsAlive || attacker.Team == caster.Team || attacker.IsHiddenFromMap)
                return;
            if (attackerAbility != null && abilityOwner != null && attackerAbility.IsComboFor(abilityOwner))
                return;
            if (attacker.IsComboProtected || attacker.IsComboAnchored || attacker.IsAnchored)
                return;
            if (Simulation.IgnoresActiveStun(attacker) || ReactionCharmModifier.IsStunGuarded(attacker))
                return;
            if (sim.IsKnockbackBlocked(attacker, caster))
                return;

            float maxReach = ParryInterruptRange + attacker.HullRadius;
            if (Vector2.DistanceSquared(caster.Position, attacker.Position) > maxReach * maxReach)
                return;

            if (Simulation.HasBlockingDefense(attacker, caster, EffectiveParryLevel(caster), dirToAttacker,
                isProjectile: false, isUnitTargeted: true))
                return;

            sim.ApplyModifier<StunModifier>(attacker, caster, ParryStaggerDuration, isDirect: true);
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
            if (sim != null && caster != null && caster.IsAlive)
                EmitCue(sim, caster, OkadaCues.DParryPierced, caster.Position);
        }

        protected internal override void OnDefenseEnded(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ParryRemaining);
            w.Write(ParryTotalDuration);
            w.Write(ParryStoleThisCast);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ParryRemaining = r.ReadSingle();
            ParryTotalDuration = r.ReadSingle();
            ParryStoleThisCast = r.ReadBoolean();
            if (!(ParryRemaining >= 0f && ParryRemaining <= 15f)
                || !(ParryTotalDuration > 0f && ParryTotalDuration <= 15f))
                throw new InvalidDataException("Bad OkadaD parry state.");
        }

        internal override void ResetSnapshotState()
        {
            ParryRemaining = 0f;
            ParryTotalDuration = ParryDuration;
            ParryStoleThisCast = false;
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (victim.Kind != UnitKind.Hero || victim.Team == owner.Team) return;

            bool isKiller = killer != null && killer.Id == owner.Id;
            bool isAssister = false;
            if (!isKiller && assisterIds != null)
            {
                for (int i = 0; i < assisterIds.Count; i++)
                {
                    if (assisterIds[i] == owner.Id) { isAssister = true; break; }
                }
            }

            // Yellow 11 (SA4) — Money-maker Dream bonus kill/assist gold (+50% bounty bonus)
            if (!owner.ArePassivesDisabled && OkadaTalents.HasMoneyMakerDream(owner) && (isKiller || isAssister))
            {
                int bonus = isKiller
                    ? (int)MathF.Round(OkadaTalents.MoneyMakerKillBaseGold * OkadaTalents.MoneyMakerGoldBonusFraction)
                    : (int)MathF.Round(OkadaTalents.MoneyMakerAssistBaseGold * OkadaTalents.MoneyMakerGoldBonusFraction);
                if (bonus > 0)
                    owner.Gold = Math.Min(10_000_000, owner.Gold + sim.ComputeGoldGain(owner, bonus));
            }

            if (!owner.IsAlive || owner.ArePassivesDisabled) return;

            float radius = EffectivePassiveRadius(owner);
            bool nearby = Vector2.DistanceSquared(owner.Position, victim.Position) <= radius * radius;
            if (!isKiller && !nearby) return;

            GrantManslayer(sim, owner, EffectivePassiveDuration(owner));
            EmitCue(sim, owner, OkadaCues.DActivate, owner.Position);

            // Yellow 9 (SA2) — The Sky on that Day: refresh D/Q/W CDs, heal 25% Max HP, reveal enemies in 2000 u for 5 s
            if (OkadaTalents.HasSkyOnThatDay(owner))
            {
                CooldownRemaining = 0f;
                var q = OkadaQ.Of(owner);
                if (q != null) q.CooldownRemaining = 0f;
                var w = OkadaW.Of(owner);
                if (w != null) w.CooldownRemaining = 0f;

                float heal = owner.MaxHealth * OkadaTalents.SkyHealMaxHpFraction;
                if (heal > 0f) sim.Heal(owner, heal);

                float visRadSq = OkadaTalents.SkyVisionRadius * OkadaTalents.SkyVisionRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!u.IsAlive || u.Kind != UnitKind.Hero || u.Team == owner.Team) continue;
                    if (Vector2.DistanceSquared(owner.Position, u.Position) > visRadSq) continue;
                    var vis = sim.ApplyModifier<OkadaSkyVisionModifier>(u, owner, OkadaTalents.SkyVisionDuration, isDirect: false);
                    if (vis != null) vis.TotalDuration = OkadaTalents.SkyVisionDuration;
                }
                EmitCue(sim, owner, OkadaCues.DSkyProc, owner.Position);
            }
        }
    }
}
