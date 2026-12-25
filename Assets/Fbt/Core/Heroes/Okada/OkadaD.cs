using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Okada D — Manslayer &amp; Blade Deflect («Убийца людей / Отвод клинка»).
    /// Active: instant Manslayer empowerment plus a stationary 0.60 s LVL-2 deflect parry stance.
    /// Parrying or blocking an enemy ability steals its technique into Okada R (<see cref="OkadaShimatsuken"/>),
    /// resets R cooldown, sets D cooldown to 3 s (vs 10 s on whiff), unlocks movement immediately, and extends Manslayer.
    /// With Red 13 (<see cref="OkadaTalents.SteelRhythm"/>): Sekiro deflect mastery — instant 0 s D reset on deflect,
    /// parry-cancel out of own dashes/casts, narrowing deflect window per consecutive deflect (0.60 -> 0.26 s),
    /// 0.10 s Perfect Parry window deflecting up to LVL 3 (and upgrading stolen R up to LVL 3), enemy Posture buildup,
    /// Mikiri dash root, melee counter-slash, and Posture-break Deathblow window (zero healing).
    /// </summary>
    public sealed class OkadaD : Ability, IPassiveStatsAbility, IHeroKillListener, ISlotHighlightAbility, IParryProjectileHook, ITargetPostureBarAbility, IOwnerHeroDamageListener, IUniqueResourceRefillAbility, IRewindableResourceAbility
    {
        public const string Name = "okada_manslayer";

        public float ActiveDuration { get; private set; } = 4.5f;
        public float PassiveDuration { get; private set; } = 10.0f;
        public float PassiveRadius { get; private set; } = 350f;
        public float ParryDuration { get; private set; } = 0.60f;
        public int ParryLevel { get; private set; } = 2;
        public float ParryGraceDuration { get; private set; } = 0.15f;
        public float ParrySuccessCooldown { get; private set; } = 3.0f;
        public float ParryManslayerBonus { get; private set; } = 2.0f;
        public const float ParryInterruptRange = 480f;
        public const float ParryStaggerDuration = 0.35f;
        public const float PerfectParryWindow = OkadaTalents.SteelRhythmPerfectParryWindow;
        public const float ParryChipDamageFraction = 0.50f;

        // Serialized runtime parry window & Red 13 Sekiro deflect chain state
        public float ParryRemaining { get; private set; }
        public float ParryTotalDuration { get; private set; } = 0.60f;
        public bool ParryStoleThisCast { get; private set; }
        public bool LastParryWasPerfect { get; private set; }
        public byte ParryStreak { get; private set; }
        public float ParryStreakRemaining { get; private set; }
        public float ManslayerExtendCooldown { get; private set; }

        public bool IsParryActive => ParryRemaining > 1e-4f;
        // Transient guard so Deathblow's own Pure burst never re-applies Posture right after consuming it.
        internal bool SuppressDamagePosture;
        // Transient same-tick chip-damage handoff from OnDefenseBlockedAttack -> OnDefenseBlockedDamage.
        bool pendingParryChip;
        long pendingParryChipTick = -1;
        Unit pendingChipAbilityOwner;
        Ability pendingChipAbility;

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

        public override float EffectiveCooldown(Unit caster) => MathF.Max(1f, Cooldown);

        public float EffectiveActiveDuration(Unit caster) =>
            ActiveDuration + (OkadaTalents.HasDuelistNerves(caster) ? OkadaTalents.DuelistNervesActiveDurationBonus : 0f);

        public float EffectivePassiveDuration(Unit caster) => PassiveDuration;

        public float ManslayerResourceMaxDuration(Unit caster) =>
            MathF.Max(EffectivePassiveDuration(caster), EffectiveActiveDuration(caster));

        public float EffectivePassiveRadius(Unit caster) =>
            PassiveRadius + (OkadaTalents.HasSkyOnThatDay(caster) ? OkadaTalents.SkyPassiveRadiusBonus : 0f);

        public float EffectiveParryDuration(Unit caster)
        {
            if (!OkadaTalents.HasSteelRhythm(caster) || ParryStreak == 0)
                return ParryDuration;
            float shrunk = ParryDuration - ParryStreak * OkadaTalents.SteelRhythmWindowShrinkPerParry;
            return MathF.Max(OkadaTalents.SteelRhythmMinParryDuration, shrunk);
        }

        public bool IsInPerfectParryWindow(Unit caster) =>
            IsParryActive
            && !ParryStoleThisCast
            && (ParryTotalDuration - ParryRemaining) <= PerfectParryWindow + 1e-4f;

        public int EffectiveParryLevel(Unit caster)
        {
            int lvl = Simulation.BoostDefenseLevel(caster, ParryLevel);
            if (OkadaTalents.HasSteelRhythm(caster) && IsParryActive
                && (IsInPerfectParryWindow(caster) || (ParryStoleThisCast && LastParryWasPerfect)))
                lvl = Math.Min(3, Math.Max(lvl + 1, ParryLevel + 1));
            return lvl;
        }

        public override int EffectiveCombatLevel(Unit caster) => EffectiveParryLevel(caster);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            IsParryActive || (OkadaTalents.HasSteelRhythm(caster) && ParryStreak > 0);

        public override string SlotBadgeText(Unit caster) =>
            OkadaTalents.HasSteelRhythm(caster) && ParryStreak > 0 ? $"×{ParryStreak}" : null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsParryActive && ParryTotalDuration > 1e-4f)
            {
                remainingSeconds = ParryRemaining;
                return Math.Clamp(ParryRemaining / ParryTotalDuration, 0f, 1f);
            }
            if (OkadaTalents.HasSteelRhythm(caster) && ParryStreak > 0 && ParryStreakRemaining > 1e-4f)
            {
                remainingSeconds = ParryStreakRemaining;
                return Math.Clamp(ParryStreakRemaining / OkadaTalents.SteelRhythmStreakDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        static bool CanParryCancelCurrentAction(Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.IsStunned || caster.IsSilenced
                || caster.HasModifierActionBlocker || caster.IsComboAnchored)
                return false;
            bool cancellableCast = caster.Casting != null && !caster.Casting.IsComboFor(caster);
            bool cancellableDash = caster.Dash != null
                && (caster.Dash.AbilityIndex < 0
                    || (caster.Dash.AbilityIndex < caster.abilities.Count
                        && !caster.abilities[caster.Dash.AbilityIndex].IsComboFor(caster)));
            return cancellableCast || cancellableDash;
        }

        internal override bool CanInterceptCast(Simulation sim, Unit caster) =>
            OkadaTalents.HasSteelRhythm(caster)
            && IsReadyFor(sim, caster) && CanCast(sim, caster)
            && CanParryCancelCurrentAction(caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (!OkadaTalents.HasSteelRhythm(caster)) return false;
            if (!IsReadyFor(sim, caster) || !CanCast(sim, caster) || !CanParryCancelCurrentAction(caster))
                return false;

            if (caster.Casting != null && !caster.Casting.IsComboFor(caster))
            {
                caster.ClearBufferedOrders();
                sim.CancelCast(caster, startCooldown: true);
            }
            if (caster.Dash != null
                && (caster.Dash.AbilityIndex < 0
                    || (caster.Dash.AbilityIndex < caster.abilities.Count
                        && !caster.abilities[caster.Dash.AbilityIndex].IsComboFor(caster))))
            {
                caster.ClearBufferedOrders();
                sim.EndDash(caster, DashEnd.Interrupted);
            }
            // Fall through so SimulationOrders immediately executes OkadaD on the exact same tick!
            return false;
        }

        bool ITargetPostureBarAbility.TryGetTargetPostureBar(Simulation sim, Unit owner, Unit target, out TargetPostureBarState state)
        {
            state = default;
            if (owner == null || target == null || !target.IsAlive) return false;
            var mod = OkadaPostureModifier.Of(target, owner);
            if (mod == null || (mod.Posture <= 0.01f && !mod.IsBroken)) return false;
            state = new TargetPostureBarState(Math.Clamp(mod.Posture / 100f, 0f, 1f), mod.IsBroken, "КАЗНЬ!");
            return true;
        }

        void IOwnerHeroDamageListener.OnOwnerDealtHeroDamage(Simulation sim, Unit owner, Unit victimHero, float dealtDamage)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victimHero == null) return;
            if (!owner.IsAlive || !victimHero.IsAlive || dealtDamage <= 0f || owner.ArePassivesDisabled) return;
            // Zero talents buff G combo.
            if (OkadaCombo.Of(owner)?.Stage == OkadaComboStage.Executing) return;

            // Yellow 11 (SkyOnThatDay): dealing damage to enemy heroes sustains active Manslayer!
            if (OkadaTalents.HasSkyOnThatDay(owner) && ManslayerExtendCooldown <= 1e-4f)
            {
                var ms = OkadaManslayerModifier.Of(owner);
                if (ms != null)
                {
                    ExtendManslayer(sim, owner, OkadaTalents.SkyManslayerExtendPerHit,
                        maxCapDuration: OkadaTalents.SkyManslayerExtendCap);
                    ManslayerExtendCooldown = OkadaTalents.SkyManslayerExtendInternalCd;
                }
            }

            if (SuppressDamagePosture || !OkadaTalents.HasSteelRhythm(owner)) return;

            float postureGain = MathF.Min(
                OkadaTalents.SteelRhythmPostureDamageHitCap,
                dealtDamage * (OkadaTalents.SteelRhythmPosturePer100Damage / 100f));
            if (postureGain <= 0.01f) return;

            var dir = OkadaCommon.SafeDir(victimHero.Position - owner.Position, owner.Facing);
            AddPosture(sim, owner, victimHero, null, null, postureGain, dir);
        }

        // IPassiveStatsAbility (White 0: HitokiriBlood — +8 AGI & +20 MS, doubled while Manslayer is active)
        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            OkadaTalents.HasHitokiriBlood(owner)
                ? (OkadaCommon.HasManslayer(owner) ? OkadaTalents.HitokiriBloodBaseAgi * 2f : OkadaTalents.HitokiriBloodBaseAgi)
                : 0f;

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            OkadaTalents.HasHitokiriBlood(owner)
                ? (OkadaCommon.HasManslayer(owner) ? OkadaTalents.HitokiriBloodBaseMs * 2f : OkadaTalents.HitokiriBloodBaseMs)
                : 0f;

        internal void GrantManslayer(Simulation sim, Unit owner, float duration, bool scaleByResourceGain = true)
        {
            if (sim == null || owner == null || !owner.IsAlive || duration <= 0f) return;
            float scaled = scaleByResourceGain ? duration * owner.ResourceGainMultiplier : duration;
            if (scaled <= 0f) return;
            var existing = owner.FindModifier<OkadaManslayerModifier>();
            float finalDur = MathF.Min(60f, existing != null ? MathF.Max(existing.Remaining, scaled) : scaled);
            var mod = sim.ApplyModifier<OkadaManslayerModifier>(owner, owner, finalDur, isDirect: true);
            if (mod != null)
                mod.TotalDuration = MathF.Min(60f, MathF.Max(mod.TotalDuration, finalDur));
        }

        internal void ExtendManslayer(
            Simulation sim, Unit owner, float bonusDuration,
            float minFloorDuration = 0f, float maxCapDuration = 0f, bool scaleByResourceGain = true)
        {
            if (sim == null || owner == null || !owner.IsAlive) return;
            float mult = scaleByResourceGain ? owner.ResourceGainMultiplier : 1f;
            float scaledBonus = MathF.Max(0f, bonusDuration * mult);
            float scaledFloor = MathF.Max(0f, minFloorDuration * mult);
            var existing = owner.FindModifier<OkadaManslayerModifier>();
            float existingRem = existing != null ? existing.Remaining : 0f;
            float extended = existingRem + scaledBonus;
            if (maxCapDuration > 0f)
            {
                float scaledCap = maxCapDuration * mult;
                extended = MathF.Max(existingRem, MathF.Min(scaledCap, extended));
            }
            float finalDur = MathF.Min(60f, MathF.Max(scaledFloor, extended));
            if (finalDur <= 1e-4f) return;
            var mod = sim.ApplyModifier<OkadaManslayerModifier>(owner, owner, finalDur, isDirect: true);
            if (mod != null)
                mod.TotalDuration = MathF.Min(60f, MathF.Max(mod.TotalDuration, finalDur));
        }

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (sim == null || owner == null || !owner.IsAlive || !(fraction > 0f)) return false;
            float addDur = ManslayerResourceMaxDuration(owner) * Math.Clamp(fraction, 0f, 1f);
            if (!(addDur > 0f)) return false;
            if (sim.IsAuthority)
            {
                ExtendManslayer(sim, owner, addDur, scaleByResourceGain: false);
                EmitCue(sim, owner, OkadaCues.DActivate, owner.Position);
            }
            return true;
        }

        float IRewindableResourceAbility.CaptureClockResource() => 0f;

        void IRewindableResourceAbility.RestoreClockResource(float saved) { }

        float IRewindableResourceAbility.CaptureClockResource(Simulation sim, Unit owner) =>
            OkadaManslayerModifier.Of(owner)?.Remaining ?? 0f;

        void IRewindableResourceAbility.RestoreClockResource(Simulation sim, Unit owner, float saved)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive) return;
            float clamped = Math.Clamp(saved, 0f, 60f);
            if (clamped <= 1e-4f)
            {
                OkadaCommon.RemoveModifiers<OkadaManslayerModifier>(owner);
                return;
            }
            var existing = owner.FindModifier<OkadaManslayerModifier>();
            if (existing != null)
            {
                existing.Remaining = clamped;
                existing.TotalDuration = MathF.Min(60f, MathF.Max(existing.TotalDuration, clamped));
                return;
            }
            var mod = sim.ApplyModifier<OkadaManslayerModifier>(owner, owner, clamped, isDirect: true);
            if (mod != null)
                mod.TotalDuration = MathF.Min(60f, MathF.Max(EffectiveActiveDuration(owner), clamped));
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // Lock movement and clear buffered orders so Okada plants cleanly into the parry stance.
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();

            // Remove any lingering grace-frame DefenseModifier from a chained previous deflect before opening a fresh one.
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
            {
                if (caster.modifiers[i] is DefenseModifier dm && dm.SourceAbility >= 0
                    && dm.SourceAbility < caster.abilities.Count && caster.abilities[dm.SourceAbility] == this)
                    caster.modifiers.RemoveAt(i);
            }

            GrantManslayer(sim, caster, EffectiveActiveDuration(caster));

            float parryDur = EffectiveParryDuration(caster);
            ParryRemaining = parryDur;
            ParryTotalDuration = parryDur;
            ParryStoleThisCast = false;
            LastParryWasPerfect = false;
            ClearPendingParryChip();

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
            if (ManslayerExtendCooldown > 0f)
                ManslayerExtendCooldown = MathF.Max(0f, ManslayerExtendCooldown - dt);

            var activeMs = OkadaManslayerModifier.Of(caster);
            if (activeMs != null && activeMs.HasteRemaining > 0f)
            {
                activeMs.HasteRemaining = MathF.Max(0f, activeMs.HasteRemaining - dt);
                if (activeMs.HasteRemaining <= 1e-4f)
                {
                    activeMs.HasteRemaining = 0f;
                    activeMs.HastePercent = 0f;
                }
            }

            if (ParryStreakRemaining > 0f)
            {
                ParryStreakRemaining = MathF.Max(0f, ParryStreakRemaining - dt);
                if (ParryStreakRemaining <= 1e-4f)
                {
                    ParryStreak = 0;
                    ParryStreakRemaining = 0f;
                }
            }

            if (ParryRemaining > 0f)
            {
                if (caster.IsStunned)
                {
                    ParryRemaining = 0f;
                    ParryStoleThisCast = false;
                    LastParryWasPerfect = false;
                    ResetStreak();
                    return;
                }
                if (!ParryStoleThisCast)
                    caster.MoveTarget = null;
                ParryRemaining = MathF.Max(0f, ParryRemaining - dt);
                if (ParryRemaining <= 1e-4f)
                {
                    bool whiffed = !ParryStoleThisCast;
                    ParryRemaining = 0f;
                    ParryStoleThisCast = false;
                    LastParryWasPerfect = false;
                    if (whiffed) ResetStreak();
                }
                else if (!ParryStoleThisCast)
                {
                    // Drop Red 13 Perfect Parry LVL 3 back to base LVL 2 once the 0.10 s impact window elapses.
                    sim.SyncAbilityDefense(caster, this, EffectiveParryLevel(caster), 360f);
                }
            }
        }

        void ClearPendingParryChip()
        {
            pendingParryChip = false;
            pendingParryChipTick = -1;
            pendingChipAbilityOwner = null;
            pendingChipAbility = null;
        }

        void ResetStreak()
        {
            ParryStreak = 0;
            ParryStreakRemaining = 0f;
        }

        void IParryProjectileHook.OnDefenseParriedProjectile(Simulation sim, Unit parrier, Projectile projectile)
        {
            if (sim == null || !sim.IsAuthority || parrier == null || projectile == null) return;
            if (!OkadaTalents.HasSteelRhythm(parrier)) return;

            projectile.Speed *= OkadaTalents.SteelRhythmReflectedSpeedMult;
            projectile.Distance = MathF.Min(1e9f, projectile.Distance * 1.25f);
            var pp = projectile.Params;
            if (!pp.LevelLocked && pp.Level < 3)
            {
                pp.Level = Math.Min(3, pp.Level + 1);
                projectile.Params = pp;
            }
        }

        protected internal override void OnDefenseBlockedAttack(
            Simulation sim, Unit caster, Unit attacker, Unit attackerAbilityOwner,
            Ability attackerAbility, int attackerAbilityIndex, bool parried,
            bool isProjectile, bool isDash, int attackLevel)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (ParryStoleThisCast) return;
            if (attacker == null || !caster.IsSkillOpponent(attacker)) return;

            bool steelRhythm = OkadaTalents.HasSteelRhythm(caster);
            bool isPerfect = IsInPerfectParryWindow(caster);
            ParryStoleThisCast = true;
            LastParryWasPerfect = isPerfect;

            var owner = attackerAbilityOwner ?? attacker;
            if (!isPerfect)
            {
                pendingParryChip = true;
                pendingParryChipTick = sim.Tick;
                pendingChipAbilityOwner = owner;
                pendingChipAbility = attackerAbility;
            }
            else
            {
                ClearPendingParryChip();
            }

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

            // Reward successful parry: with Steel Rhythm -> instant 0 s reset + streak (no healing);
            // base kit -> 3 s cooldown (vs 10 s whiff).
            if (steelRhythm)
            {
                CooldownRemaining = 0f;
                ParryStreak = (byte)Math.Min(25, ParryStreak + 1);
                ParryStreakRemaining = OkadaTalents.SteelRhythmStreakDuration;
            }
            else if (CooldownRemaining > ParrySuccessCooldown)
            {
                CooldownRemaining = ParrySuccessCooldown;
            }

            ExtendManslayer(sim, caster, ParryManslayerBonus, minFloorDuration: EffectiveActiveDuration(caster));

            // White 5 (DuelistNerves): successful parry trims current cooldowns of Q, W, E, and F by 1.5 s.
            if (OkadaTalents.HasDuelistNerves(caster))
                OkadaCommon.ReduceBasicCooldowns(caster, OkadaTalents.DuelistNervesParryCdr,
                    includeQ: true, includeW: true, includeE: true, includeF: true);

            // Directional real parry animation cue: high deflect (projectile), side evade (dash), or low deflect (melee/AoE).
            int parryCue = isProjectile ? OkadaCues.DParryHigh
                : isDash ? OkadaCues.DParryEvade
                : OkadaCues.DParryLow;
            EmitCue(sim, caster, parryCue, caster.Position);
            if (isPerfect)
                EmitCue(sim, caster, OkadaCues.DParryPerfect, caster.Position);

            // Steal enemy skill into Shimatsuken (R) when an actual enemy ability was parried/blocked.
            if (attackerAbility != null && owner != null && !attackerAbility.IsPassiveFor(owner))
            {
                OkadaShimatsuken.Of(caster)?.StealFromParry(sim, caster, attacker, owner,
                    attackerAbility, attackerAbilityIndex, isProjectile, isDash, attackLevel);
            }

            // Interrupt close-range non-dash melee/channeling/multi-hit attackers (e.g. MetalBat F Tornado, LeiHeng E)
            // with a brief dispellable parry stagger, strictly obeying the Core interrupt-safety checklist.
            if (!isProjectile && !isDash)
                TryInterruptParriedMeleeAttacker(sim, caster, attacker, owner, attackerAbility, dir);

            // Red 13 (Steel Rhythm) — Sekiro Posture buildup, Mikiri dash root, melee counter-slash, and Posture-Break stun!
            if (steelRhythm)
            {
                float postureMult = isPerfect ? OkadaTalents.SteelRhythmPerfectPostureMult : 1f;
                var postureTarget = attacker.Kind == UnitKind.Hero ? attacker : (owner != null && owner.Kind == UnitKind.Hero ? owner : null);
                if (isDash)
                {
                    EmitCue(sim, caster, OkadaCues.DMikiri, attacker.Position);
                    TryApplyMikiriRoot(sim, caster, attacker, owner, attackerAbility, dir);
                    if (postureTarget != null)
                        AddPosture(sim, caster, postureTarget, owner, attackerAbility, OkadaTalents.SteelRhythmPostureMikiri * postureMult, dir);
                }
                else if (isProjectile)
                {
                    if (postureTarget != null)
                        AddPosture(sim, caster, postureTarget, owner, attackerAbility, OkadaTalents.SteelRhythmPostureProjectile * postureMult, dir);
                }
                else
                {
                    TryFireMeleeDeflectCounter(sim, caster, attacker, dir);
                    if (postureTarget != null)
                        AddPosture(sim, caster, postureTarget, owner, attackerAbility, OkadaTalents.SteelRhythmPostureMelee * postureMult, dir);
                }
            }
        }

        protected internal override void OnDefenseBlockedDamage(
            Simulation sim, Unit caster, float blockedDamage, bool parried, Unit attacker)
        {
            bool applyChip = pendingParryChip && sim != null && pendingParryChipTick == sim.Tick;
            var chipOwner = pendingChipAbilityOwner;
            var chipAbility = pendingChipAbility;
            ClearPendingParryChip();

            if (!applyChip || LastParryWasPerfect || sim == null || !sim.IsAuthority
                || caster == null || !caster.IsAlive || !(blockedDamage > 0f))
                return;

            float chip = blockedDamage * ParryChipDamageFraction;
            if (!(chip > 0f)) return;

            if (chipOwner != null && chipAbility != null)
            {
                using (sim.BeginAbilityDamageScope(chipOwner, chipAbility))
                    sim.ApplyStoredDamage(attacker ?? chipOwner, caster, chip, isDirect: false, breaksInvisibility: false);
            }
            else
            {
                sim.ApplyStoredDamage(attacker, caster, chip, isDirect: false, breaksInvisibility: false);
            }
        }

        bool CanSafelyControlParriedTarget(
            Simulation sim, Unit caster, Unit target, Unit abilityOwner, Ability attackerAbility, Vector2 dirToTarget, float maxReach)
        {
            if (target == null || !target.IsAlive || !caster.IsSkillOpponent(target) || target.IsHiddenFromMap)
                return false;
            if (attackerAbility != null && abilityOwner != null && attackerAbility.IsComboFor(abilityOwner))
                return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored)
                return false;
            if (Simulation.IgnoresActiveStun(target) || ReactionCharmModifier.IsStunGuarded(target))
                return false;
            if (sim.IsKnockbackBlocked(target, caster))
                return false;

            if (maxReach > 0f)
            {
                float reach = maxReach + target.HullRadius;
                if (Vector2.DistanceSquared(caster.Position, target.Position) > reach * reach)
                    return false;
            }

            if (Simulation.HasBlockingDefense(target, caster, EffectiveParryLevel(caster), dirToTarget,
                isProjectile: false, isUnitTargeted: true))
                return false;

            return true;
        }

        void TryInterruptParriedMeleeAttacker(
            Simulation sim, Unit caster, Unit attacker, Unit abilityOwner, Ability attackerAbility, Vector2 dirToAttacker)
        {
            if (!CanSafelyControlParriedTarget(sim, caster, attacker, abilityOwner, attackerAbility, dirToAttacker, ParryInterruptRange))
                return;
            sim.ApplyModifier<StunModifier>(attacker, caster, ParryStaggerDuration, isDirect: true);
        }

        void TryApplyMikiriRoot(
            Simulation sim, Unit caster, Unit attacker, Unit abilityOwner, Ability attackerAbility, Vector2 dirToAttacker)
        {
            if (!CanSafelyControlParriedTarget(sim, caster, attacker, abilityOwner, attackerAbility, dirToAttacker, ParryInterruptRange + 140f))
                return;
            sim.ApplyModifier<RootModifier>(attacker, caster, OkadaTalents.SteelRhythmMikiriRootDuration, isDirect: true);
        }

        void TryFireMeleeDeflectCounter(Simulation sim, Unit caster, Unit attacker, Vector2 dirToAttacker)
        {
            if (attacker == null || !sim.CanHitEnemy(caster, attacker, isDirect: false)) return;
            float reach = OkadaTalents.SteelRhythmMeleeCounterRange + attacker.HullRadius;
            if (Vector2.DistanceSquared(caster.Position, attacker.Position) > reach * reach) return;

            int lvl = EffectiveParryLevel(caster);
            float raw = caster.Agility * OkadaTalents.SteelRhythmMeleeCounterAgiMult;
            var def = sim.ResolveDefense(attacker, lvl, dirToAttacker, caster.Position, canParry: false, out _,
                blockedDamage: raw, attackerAbility: this, attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, attacker, raw, isDirect: false);
            if (dealt > 0f)
            {
                EmitCue(sim, caster, OkadaCues.DParryCounter, attacker.Position);
                OkadaCommon.TryConsumeDeathblowProc(sim, caster, attacker, this);
            }
        }

        void AddPosture(
            Simulation sim, Unit caster, Unit target, Unit abilityOwner, Ability attackerAbility, float amount, Vector2 dirToTarget)
        {
            if (target == null || !target.IsAlive || !caster.IsSkillOpponent(target) || amount <= 0f) return;

            var mod = OkadaPostureModifier.Of(target, caster);
            if (mod != null && mod.IsBroken) return;

            float newPosture = MathF.Min(100f, (mod != null ? mod.Posture : 0f) + amount);
            if (mod == null)
                mod = sim.ApplyModifier<OkadaPostureModifier>(target, caster, OkadaTalents.SteelRhythmPostureDuration, isDirect: false);
            if (mod == null) return;

            mod.Posture = newPosture;
            if (newPosture >= 100f - 1e-3f)
            {
                mod.Posture = 100f;
                mod.IsBroken = true;
                mod.Remaining = OkadaTalents.SteelRhythmDeathblowWindow;
                mod.TotalDuration = OkadaTalents.SteelRhythmDeathblowWindow;

                if (CanSafelyControlParriedTarget(sim, caster, target, abilityOwner, attackerAbility, dirToTarget, maxReach: 0f))
                    sim.ApplyModifier<StunModifier>(target, caster, OkadaTalents.SteelRhythmPostureBreakStun, isDirect: true);

                EmitCue(sim, caster, OkadaCues.DPostureBreak, target.Position);
            }
            else
            {
                mod.Remaining = OkadaTalents.SteelRhythmPostureDuration;
                mod.TotalDuration = OkadaTalents.SteelRhythmPostureDuration;
            }
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
            LastParryWasPerfect = false;
            ClearPendingParryChip();
            ResetStreak();
            if (sim != null && caster != null && caster.IsAlive)
                EmitCue(sim, caster, OkadaCues.DParryPierced, caster.Position);
        }

        protected internal override void OnDefenseEnded(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
            LastParryWasPerfect = false;
            ClearPendingParryChip();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
            LastParryWasPerfect = false;
            ClearPendingParryChip();
            ResetStreak();
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ParryRemaining = 0f;
            ParryStoleThisCast = false;
            LastParryWasPerfect = false;
            ClearPendingParryChip();
            ResetStreak();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ParryRemaining);
            w.Write(ParryTotalDuration);
            w.Write(ParryStoleThisCast);
            w.Write(LastParryWasPerfect);
            w.Write(ParryStreak);
            w.Write(ParryStreakRemaining);
            w.Write(ManslayerExtendCooldown);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ParryRemaining = r.ReadSingle();
            ParryTotalDuration = r.ReadSingle();
            ParryStoleThisCast = r.ReadBoolean();
            LastParryWasPerfect = r.ReadBoolean();
            ParryStreak = r.ReadByte();
            ParryStreakRemaining = r.ReadSingle();
            ManslayerExtendCooldown = r.ReadSingle();
            if (!(ParryRemaining >= 0f && ParryRemaining <= 15f)
                || !(ParryTotalDuration > 0f && ParryTotalDuration <= 15f)
                || ParryStreak > 25
                || !(ParryStreakRemaining >= 0f && ParryStreakRemaining <= 15f)
                || !(ManslayerExtendCooldown >= 0f && ManslayerExtendCooldown <= 10f))
                throw new InvalidDataException("Bad OkadaD parry state.");
        }

        internal override void ResetSnapshotState()
        {
            ParryRemaining = 0f;
            ParryTotalDuration = ParryDuration;
            ParryStoleThisCast = false;
            LastParryWasPerfect = false;
            ManslayerExtendCooldown = 0f;
            ClearPendingParryChip();
            ResetStreak();
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (victim.Kind != UnitKind.Hero || !sim.AreHostile(owner, victim)) return;
            if (!owner.IsAlive || owner.ArePassivesDisabled) return;

            bool isKiller = killer != null && killer.Id == owner.Id;
            float radius = EffectivePassiveRadius(owner);
            bool nearby = Vector2.DistanceSquared(owner.Position, victim.Position) <= radius * radius;
            if (!isKiller && !nearby) return;

            GrantManslayer(sim, owner, EffectivePassiveDuration(owner));
            EmitCue(sim, owner, OkadaCues.DActivate, owner.Position);

            // Yellow 11 (SkyOnThatDay): +25% move speed burst for 4 s and reveal enemy heroes in 2000 u for 5 s (no CD reset, no healing).
            if (OkadaTalents.HasSkyOnThatDay(owner))
            {
                var ms = OkadaManslayerModifier.Of(owner);
                if (ms != null)
                {
                    ms.HasteRemaining = MathF.Max(ms.HasteRemaining, OkadaTalents.SkyHasteDuration);
                    ms.HastePercent = OkadaTalents.SkyHastePercent;
                }

                float visRadSq = OkadaTalents.SkyVisionRadius * OkadaTalents.SkyVisionRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!u.IsAlive || u.Kind != UnitKind.Hero || !sim.AreHostile(owner, u)) continue;
                    if (Vector2.DistanceSquared(owner.Position, u.Position) > visRadSq) continue;
                    var vis = sim.ApplyModifier<OkadaSkyVisionModifier>(u, owner, OkadaTalents.SkyVisionDuration, isDirect: false);
                    if (vis != null) vis.TotalDuration = OkadaTalents.SkyVisionDuration;
                }
                EmitCue(sim, owner, OkadaCues.DSkyProc, owner.Position);
            }
        }
    }
}
