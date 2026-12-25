using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoArrivederciPhase : byte
    {
        None = 0,
        Dive = 1,
        Barrage = 2,
        FinisherWindup = 3,
    }

    /// <summary>
    /// Normal dispellable stun hold applied while Sticky Fingers punches an enemy from below out of a floor zipper (Bruno T — Arrivederci).
    /// Respects all non-combo interrupt-safety rules: dispellable by debuff dispels and released cleanly on displace/interrupt.
    /// </summary>
    public sealed class BrunoArrivederciHoldModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;
        internal override bool RemovedOnDisplace(Ability source) => !(source is BrunoTArrivederci);
        internal override int DamageRecapAbilityIndex(Unit caster) =>
            caster != null && caster.FindAbility<BrunoTArrivederci>() is Ability ab ? caster.abilities.IndexOf(ab) : -1;

        public static BrunoArrivederciHoldModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoArrivederciHoldModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void OnDispelled(Simulation sim, Unit target) =>
            BrunoD.SettleDispelledTarget(sim, target);
    }

    /// <summary>
    /// Bruno Bucciarati T (3-stack form) — Arrivederci:
    /// Replaces T once Bruno reaches 3 stacks. Targets the nearest airborne enemy in range:
    /// Bruno opens a zipper under himself and dives underground, while a zipper opens under the enemy.
    /// Sticky Fingers erupts from beneath and delivers a 3-second upward barrage while Bruno slowly rises out of the zipper.
    /// At the climax Bruno calls "Arrivederci!" and Sticky Fingers launches the victim 500 u with a devastating blow
    /// (if lethal, triggers the 7-piece zipper shatter disassembly finisher).
    /// </summary>
    public sealed class BrunoTArrivederci : Ability, ISameTickStunGuardAbility, INonComboKnockbackGuardAbility
    {
        public const string Name = "bruno_t_arrivederci";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;

        public const int CueDiveStart = 1;
        public const int CueBarrageStart = 2;
        public const int CueBarrageHit = 3;
        public const int CueArrivederciVoice = 4;
        public const int CueFinisherImpact = 5;
        public const int CueFinisherKillShatter = 6;

        public BrunoT Source { get; internal set; }

        public int CombatLevel { get; set; } = 3;
        public int ShieldLevel { get; set; } = 1;
        public float CastRadius { get; set; } = 600f;
        public float DiveDuration { get; set; } = 0.28f;
        public float BarrageDuration { get; set; } = 1.50f;
        public int BarrageHitCount { get; set; } = 18;
        public float BarrageHitDamageMultiplier { get; set; } = 0.225f;
        public float FinisherWindupDuration { get; set; } = 0.28f;
        public float FinisherDamageMultiplier { get; set; } = 3.60f;
        public float FinisherKnockbackDistance { get; set; } = 500f;
        public float FinisherKnockbackDuration { get; set; } = 0.34f;
        public float FinisherKnockbackHeight { get; set; } = 145f;
        public float FinisherPostStunDuration { get; set; } = 0.35f;

        public BrunoArrivederciPhase Phase { get; internal set; }
        public int VictimId { get; internal set; } = -1;
        public int PendingTargetId { get; internal set; } = -1;
        public float PhaseElapsed { get; internal set; }
        public int BarrageHitsDone { get; internal set; }
        public float StartHeight { get; internal set; }
        public Vector2 DiveOrigin { get; internal set; }
        public Vector2 VictimPos { get; internal set; }
        public Vector2 EmergePos { get; internal set; }
        public Vector2 LaunchDir { get; internal set; } = Vector2.UnitX;

        public static BrunoTArrivederci Of(Unit unit) => unit?.FindAbility<BrunoTArrivederci>();

        public static BrunoTArrivederci FromData()
        {
            var raw = HeroData.Ability(Name);
            var v = Kv1.Block(raw, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new BrunoTArrivederci
            {
                CombatLevel = Math.Clamp((int)Kv1.Float(raw, "CombatLevel", F("combat_level", 3f)), 0, 5),
                ShieldLevel = Math.Clamp((int)F("shield_level", 1f), 0, 5),
                CastTime = Math.Max(0f, F("custom_cast_time", 0f)),
                Cooldown = Math.Max(1.0f, F("custom_cooldown", 14.0f)),
                CastRadius = Math.Max(150f, F("cast_radius", 600f)),
                DiveDuration = Math.Clamp(F("dive_duration", 0.28f), 0.15f, 1.20f),
                BarrageDuration = Math.Clamp(F("barrage_duration", 1.50f), 0.50f, 6.00f),
                BarrageHitCount = Math.Clamp((int)F("barrage_hit_count", 18f), 1, 40),
                BarrageHitDamageMultiplier = Math.Max(0f, F("barrage_hit_damage_multiplier", 0.225f)),
                FinisherWindupDuration = Math.Clamp(F("finisher_windup_duration", 0.28f), 0.10f, 1.20f),
                FinisherDamageMultiplier = Math.Max(0f, F("finisher_damage_multiplier", 3.60f)),
                FinisherKnockbackDistance = Math.Max(50f, F("finisher_knockback_distance", 500f)),
                FinisherKnockbackDuration = Math.Clamp(F("finisher_knockback_duration", 0.34f), 0.12f, 1.50f),
                FinisherKnockbackHeight = Math.Max(0f, F("finisher_knockback_height", 145f)),
                FinisherPostStunDuration = Math.Max(0f, F("finisher_post_stun_duration", 0.35f)),
            };
        }

        public float EffectiveCastRadius(Unit caster) =>
            CastRadius + (BrunoTalents.HasRelentlessAri(caster) ? BrunoTalents.RelentlessAriTSearchRadiusBonus : 0f);

        public float EffectiveFinisherDamageMultiplier(Unit caster) =>
            FinisherDamageMultiplier + (BrunoTalents.HasRelentlessAri(caster) ? BrunoTalents.RelentlessAriTDamageAgiBonus : 0f);

        public int EffectiveShieldLevel(Unit caster) => Simulation.BoostDefenseLevel(caster, ShieldLevel);

        bool HasActiveCastDefense(Unit caster)
        {
            if (caster == null) return false;
            int idx = caster.abilities.IndexOf(this);
            if (idx < 0) return false;
            for (int i = 0; i < caster.modifiers.Count; i++)
                if (caster.modifiers[i] is DefenseModifier d && !d.Persistent && d.SourceAbility == idx)
                    return true;
            return false;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRadius;
        public override float RangeHintFor(Unit caster) => EffectiveCastRadius(caster);
        public override bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
        {
            if (caster == null) { origin = default; return false; }
            origin = BrunoT.SearchOrigin(sim, caster);
            return true;
        }
        internal override bool WouldThreatenProtectedUnit(Simulation sim, Unit caster, CastTarget target, Unit protectedUnit)
        {
            if (sim == null || caster == null || protectedUnit == null || !protectedUnit.IsAlive) return false;
            float r = EffectiveCastRadius(caster) + Simulation.HullRadius;
            return Vector2.DistanceSquared(BrunoT.SearchOrigin(sim, caster), protectedUnit.Position) <= r * r;
        }
        public override bool AimOnHudClick => false;
        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;
        internal override bool PreservesAirArcOnWallHit => true;
        internal override bool IgnoresStunDuringCast(Unit caster) => HasActiveCastDefense(caster);
        internal override bool IgnoresStunDuringActive(Unit caster) => Phase != BrunoArrivederciPhase.None;

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            Phase != BrunoArrivederciPhase.None && (sim == null || !sim.IsComboStun(stun?.Caster, stun));

        bool INonComboKnockbackGuardAbility.BlocksNonComboKnockback(Simulation sim, Unit owner, Unit target) =>
            Phase != BrunoArrivederciPhase.None
            && (target == owner
                || (Phase != BrunoArrivederciPhase.Dive && target != null && target == BrunoStandController.Of(owner)?.GetActiveStand(sim)));

        public override (int current, int max) SlotCounter(Unit caster)
        {
            if (Phase != BrunoArrivederciPhase.None || Source == null) return (0, 0);
            return (Source.Stacks, Source.MaxStacks);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Phase == BrunoArrivederciPhase.None)
            {
                remainingSeconds = 0f;
                return -1f;
            }
            float total = DiveDuration + BarrageDuration + FinisherWindupDuration;
            float elapsed = Phase switch
            {
                BrunoArrivederciPhase.Dive => PhaseElapsed,
                BrunoArrivederciPhase.Barrage => DiveDuration + PhaseElapsed,
                _ => DiveDuration + BarrageDuration + PhaseElapsed,
            };
            remainingSeconds = Math.Max(0f, total - elapsed);
            return total > 0f ? Math.Clamp(remainingSeconds / total, 0f, 1f) : -1f;
        }

        internal override bool BlocksActions(Unit caster) => Phase != BrunoArrivederciPhase.None;

        internal override bool BlocksOrder(Unit caster, Order order) =>
            Phase != BrunoArrivederciPhase.None && order.Kind != OrderKind.Aim;

        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            Phase != BrunoArrivederciPhase.None && target != null && target.Id == VictimId;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (Phase == BrunoArrivederciPhase.None || unit == null || unit.Id != VictimId) return 0f;
            float lowH = 105f;
            const float peakH = 175f;
            switch (Phase)
            {
                case BrunoArrivederciPhase.Dive:
                {
                    float u = Math.Clamp(PhaseElapsed / Math.Max(0.05f, DiveDuration), 0f, 1f);
                    float startH = Math.Clamp(StartHeight > 10f ? StartHeight : 140f, 95f, 220f);
                    return startH + (lowH - startH) * u;
                }
                case BrunoArrivederciPhase.Barrage:
                {
                    float u = Math.Clamp(PhaseElapsed / Math.Max(0.1f, BarrageDuration), 0f, 1f);
                    float baseH = lowH + (peakH - lowH) * u;
                    // Snappy upward punch jolt synchronized to each barrage strike!
                    float hitPhase = (PhaseElapsed / Math.Max(0.1f, BarrageDuration)) * BarrageHitCount;
                    float frac = hitPhase - MathF.Floor(hitPhase);
                    float jolt = MathF.Sin(frac * MathF.PI) * 16f;
                    return baseH + jolt;
                }
                default:
                    return peakH;
            }
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Phase != BrunoArrivederciPhase.None) return false;
            var src = Source ?? BrunoT.Of(caster);
            if (src == null || src.Phase != BrunoTPhase.None || src.Stacks < src.MaxStacks) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            return BrunoT.FindNearestAirborneEnemy(sim, caster, EffectiveCastRadius(caster), lvl, clampDelta) != null;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return ResolveExecutionTarget(sim, caster) != null;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var victim = BrunoT.FindNearestAirborneEnemy(sim, caster, EffectiveCastRadius(caster), lvl, clampDelta);
            PendingTargetId = victim != null ? victim.Id : -1;
            if (victim == null) return;
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            float castTime = CastTimeFor(caster);
            if (sim.IsAuthority && castTime > 0f)
            {
                int shieldLvl = EffectiveShieldLevel(caster);
                float castShieldDur = castTime + 0.08f;
                if (shieldLvl > 0)
                {
                    sim.ApplyDefense(caster, caster, shieldLvl, castShieldDur, 360f, ParryKind.None, source: this);
                    var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
                    if (stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand)
                        && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                        sim.ApplyDefense(stand, caster, shieldLvl, castShieldDur, 360f, ParryKind.None, source: standCore);
                }
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) =>
            ClearShields(sim, caster);

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // Post-Arrivederci cooldown lives on the base BrunoT slot once stacks reset to 0.
            CooldownRemaining = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var victim = ResolveExecutionTarget(sim, caster);
            PendingTargetId = -1;
            if (victim == null)
            {
                ClearShields(sim, caster);
                CooldownRemaining = 0f;
                return;
            }

            var src = Source ?? BrunoT.Of(caster);
            var dir = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float estTotal = caster.Agility * (BarrageHitDamageMultiplier * BarrageHitCount + EffectiveFinisherDamageMultiplier(caster));
            var seen = sim.SeenPosition(caster, victim);
            var def = sim.ResolveDefense(victim, lvl, dir, caster.Position,
                canParry: false, out _, seen,
                blockedDamage: sim.EstimateHitDamage(caster, victim, estTotal, magical: true),
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
            {
                ClearShields(sim, caster);
                if (src != null)
                {
                    src.Stacks = 0;
                    src.CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                }
                return;
            }

            if (src != null)
                src.Stacks = 0;

            float currentH = sim.UnitHeight(victim);
            StartHeight = Math.Clamp(currentH > 10f ? currentH : 180f, 120f, 320f);
            DiveOrigin = caster.Position;
            VictimPos = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(victim.Position) : victim.Position;
            LaunchDir = dir;

            // Bruno emerges directly behind Sticky Fingers out of the linear zipper under the victim, facing LaunchDir.
            var rawEmerge = VictimPos - LaunchDir * 145f;
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (!sim.Nav.TraceDashSegment(VictimPos, rawEmerge, out var clampedEmerge))
                    rawEmerge = clampedEmerge;
                EmergePos = sim.FindClearSpace(caster, sim.SettleOnNav(rawEmerge));
            }
            else
            {
                EmergePos = sim.FindClearSpace(caster, rawEmerge);
            }

            if (sim.IsAuthority)
            {
                float holdDur = DiveDuration + BarrageDuration + FinisherWindupDuration + 0.35f;
                var hold = sim.ApplyModifier<BrunoArrivederciHoldModifier>(victim, caster, holdDur, isDirect: true);
                if (hold == null)
                {
                    ClearShields(sim, caster);
                    if (src != null)
                        src.CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                    return;
                }
                sim.DisplaceUnit(victim, this);
                victim.Position = VictimPos;
                victim.MoveTarget = null;
                victim.Knockback = null;
                victim.AttackWardId = -1;
                victim.AttackSwingRemaining = 0f;
            }
            else
            {
                victim.MoveTarget = null;
                victim.Knockback = null;
            }

            // Dismiss Stand cleanly during underground transit so it erupts fresh from the zipper beneath the victim!
            BrunoStandController.Of(caster)?.NotifyOwnerHidInZipper(sim, caster);

            if (sim.IsAuthority)
            {
                int shieldLvl = EffectiveShieldLevel(caster);
                if (shieldLvl > 0)
                {
                    float shieldDur = DiveDuration + BarrageDuration + FinisherWindupDuration + 0.25f;
                    sim.ApplyDefense(caster, caster, shieldLvl, shieldDur, 360f, ParryKind.None, source: this);
                }
            }

            VictimId = victim.Id;
            Phase = BrunoArrivederciPhase.Dive;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;
            CooldownRemaining = 0f;

            EmitCue(sim, caster, CueDiveStart, DiveOrigin, victim.Id);
        }

        Unit ResolveExecutionTarget(Simulation sim, Unit caster)
        {
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float radius = EffectiveCastRadius(caster);
            if (PendingTargetId >= 0)
            {
                var pending = sim.GetUnit(PendingTargetId);
                var origin = BrunoT.SearchOrigin(sim, caster);
                if (pending != null
                    && Vector2.DistanceSquared(origin, pending.Position) <= (radius + 160f) * (radius + 160f)
                    && BrunoT.IsValidAirborneVictim(sim, caster, pending, lvl, clampDelta))
                    return pending;
            }
            return BrunoT.FindNearestAirborneEnemy(sim, caster, radius + 100f, lvl, clampDelta);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == BrunoArrivederciPhase.None)
            {
                if (caster != null && caster.Casting == this && caster.IsAlive && sim.IsAuthority)
                    SyncActiveShields(sim, caster);
                return;
            }

            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap || Simulation.IsEffectivelyStunned(caster))
            {
                Abort(sim, caster, settleVictim: true);
                return;
            }

            var victim = VictimId >= 0 ? sim.GetUnit(VictimId) : null;
            bool victimValid = victim != null && victim.IsAlive
                && !victim.IsProtected && !victim.IsComboProtected && !victim.IsAnchored
                && (!sim.IsAuthority || BrunoArrivederciHoldModifier.Of(victim, caster) != null);

            if (!victimValid)
            {
                Abort(sim, caster, settleVictim: true);
                return;
            }

            var standCtrl = BrunoStandController.Of(caster);
            if (Phase != BrunoArrivederciPhase.Dive && standCtrl != null)
            {
                var stand = standCtrl.GetActiveStand(sim);
                bool standBroken = (sim.IsAuthority && stand == null)
                    || (stand != null && (Simulation.IsEffectivelyStunned(stand) || stand.Knockback != null));
                if (standBroken)
                {
                    Abort(sim, caster, settleVictim: true);
                    return;
                }
            }

            if (sim.IsAuthority)
                SyncActiveShields(sim, caster);

            victim.Position = VictimPos;
            victim.MoveTarget = null;
            victim.Knockback = null;

            PhaseElapsed += dt;

            switch (Phase)
            {
                case BrunoArrivederciPhase.Dive:
                    if (PhaseElapsed >= DiveDuration)
                        EnterBarrage(sim, caster, victim, standCtrl);
                    break;

                case BrunoArrivederciPhase.Barrage:
                    StepBarrage(sim, caster, victim, standCtrl);
                    break;

                case BrunoArrivederciPhase.FinisherWindup:
                    KeepStandAnchored(sim, caster, standCtrl, BrunoStandAction.ArrivederciFinish);
                    if (PhaseElapsed >= FinisherWindupDuration)
                        ExecuteFinisher(sim, caster, victim);
                    break;
            }
        }

        void EnterBarrage(Simulation sim, Unit caster, Unit victim, BrunoStandController standCtrl)
        {
            caster.Position = EmergePos;
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            Simulation.Face(caster, LaunchDir, instant: true);
            // Prevent BrunoStandController.FollowAfterDashes from overwriting our exact victim-adjacent Stand placement on this tick.
            if (standCtrl != null)
                standCtrl.SeenOwnerTeleportTick = Math.Max(standCtrl.SeenOwnerTeleportTick, sim.Tick);

            Phase = BrunoArrivederciPhase.Barrage;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;

            Unit stand = null;
            if (standCtrl != null)
            {
                var standSpot = ComputeStandBarrageSpot(sim, caster, standCtrl);
                stand = standCtrl.SummonOrCommandStand(sim, caster, standSpot, LaunchDir,
                    BrunoStandAction.ArrivederciBarrage,
                    actionDuration: BarrageDuration + 0.25f,
                    holdDuration: BarrageDuration + FinisherWindupDuration + 0.35f);
                if (stand != null)
                {
                    stand.Position = standSpot;
                    for (int h = 0; h < stand.history.Length; h++) stand.history[h] = standSpot;
                    stand.LastTeleportTick = sim.Tick;
                }
            }

            if (sim.IsAuthority)
            {
                int shieldLvl = EffectiveShieldLevel(caster);
                sim.SyncAbilityDefense(caster, this, shieldLvl, 360f);
                if (shieldLvl > 0 && stand != null && stand.IsAlive && !Simulation.IsEffectivelyStunned(stand)
                    && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                {
                    float standShieldDur = BarrageDuration + FinisherWindupDuration + 0.25f;
                    sim.ApplyDefense(stand, caster, shieldLvl, standShieldDur, 360f, ParryKind.None, source: standCore);
                }
            }

            EmitCue(sim, caster, CueBarrageStart, VictimPos, victim.Id);
        }

        void StepBarrage(Simulation sim, Unit caster, Unit victim, BrunoStandController standCtrl)
        {
            Simulation.Face(caster, LaunchDir, instant: true);
            KeepStandAnchored(sim, caster, standCtrl, BrunoStandAction.ArrivederciBarrage);

            int totalHits = Math.Max(1, BarrageHitCount);
            while (BarrageHitsDone < totalHits)
            {
                float hitTime = ((BarrageHitsDone + 0.5f) / totalHits) * BarrageDuration;
                if (PhaseElapsed < hitTime) break;
                BarrageHitsDone++;

                if (sim.IsAuthority && victim.IsAlive && BarrageHitDamageMultiplier > 0f)
                    ApplyNonLethalBarrageDamage(sim, caster, victim, caster.Agility * BarrageHitDamageMultiplier);

                if (sim.IsAuthority && victim.IsAlive
                    && (BarrageHitsDone == 2 || BarrageHitsDone == 6 || BarrageHitsDone == 10 || BarrageHitsDone == 14))
                    BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);

                EmitCue(sim, caster, CueBarrageHit, VictimPos, victim.Id);
                if (!victim.IsAlive)
                {
                    Abort(sim, caster, settleVictim: false);
                    return;
                }
            }

            if (PhaseElapsed >= BarrageDuration)
            {
                Phase = BrunoArrivederciPhase.FinisherWindup;
                PhaseElapsed = 0f;

                var stand = standCtrl?.GetActiveStand(sim);
                if (stand != null && !Simulation.IsEffectivelyStunned(stand))
                {
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, FinisherWindupDuration + 0.45f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, FinisherWindupDuration + 1.2f);
                    BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.ArrivederciFinish, FinisherWindupDuration + 0.55f, VictimPos);
                }

                EmitCue(sim, caster, CueArrivederciVoice, EmergePos, victim.Id);
            }
        }

        void ExecuteFinisher(Simulation sim, Unit caster, Unit victim)
        {
            RemoveHoldModifier(victim, caster);
            int vid = victim.Id;
            var hitPos = VictimPos;
            var launchDir = LaunchDir;

            // Release our own knockback block BEFORE applying the 500 u finisher knockback!
            Finish(sim, caster, applyPostCooldown: true);

            bool killed = false;
            if (sim.IsAuthority)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(victim, sim.SettleOnNav(hitPos))
                    : sim.FindClearSpace(victim, hitPos);
                victim.Position = settled;
                victim.MoveTarget = null;
                victim.Knockback = null;

                float finDmg = caster.Agility * EffectiveFinisherDamageMultiplier(caster);
                float dealt = finDmg > 0f ? sim.ApplyMagicalDamage(caster, victim, finDmg, isDirect: true) : 0f;
                killed = !victim.IsAlive;

                if (!killed && (finDmg <= 0f || !sim.WasHitCountered(caster, victim, dealt)))
                {
                    BrunoZipperMarkModifier.ApplyMarks(sim, caster, victim, 1);
                    if (!sim.IsKnockbackBlocked(victim, caster) && !victim.IsComboProtected && !victim.IsComboAnchored)
                    {
                        sim.ApplyKnockback(victim, caster, launchDir,
                            FinisherKnockbackDistance, FinisherKnockbackDuration,
                            height: FinisherKnockbackHeight, isDirect: true, source: this);
                    }
                    if (FinisherPostStunDuration > 0f && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                        sim.ApplyModifier<StunModifier>(victim, caster, FinisherPostStunDuration, isDirect: true);
                }
            }

            if (killed)
                EmitCue(sim, caster, CueFinisherKillShatter, hitPos, vid);
            else
                EmitCue(sim, caster, CueFinisherImpact, hitPos, vid);
        }

        static void ApplyNonLethalBarrageDamage(Simulation sim, Unit caster, Unit victim, float rawDmg)
        {
            if (rawDmg <= 0f || victim.Health <= 1.5f) return;
            float est = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
            float maxSafe = Math.Max(0f, victim.Health - 2f);
            if (est > maxSafe && est > 1e-4f)
                rawDmg *= (maxSafe / est) * 0.95f;
            if (rawDmg > 1e-3f)
                sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true);
        }

        void KeepStandAnchored(Simulation sim, Unit caster, BrunoStandController standCtrl, BrunoStandAction action)
        {
            if (standCtrl == null) return;
            var stand = standCtrl.GetActiveStand(sim);
            if (stand == null || Simulation.IsEffectivelyStunned(stand)) return;
            standCtrl.AnchorPosition = ComputeStandBarrageSpot(sim, caster, standCtrl);
            standCtrl.AnchorFacing = LaunchDir;
            standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.22f);
            standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.2f);
            Simulation.Face(stand, LaunchDir, instant: true);
            var core = BrunoStandCore.Of(stand);
            if (core != null && core.Action != action)
                core.SetAction(action, 0.50f, VictimPos);
        }

        Vector2 ComputeStandBarrageSpot(Simulation sim, Unit caster, BrunoStandController ctrl)
        {
            // Place Sticky Fingers tightly right beneath/in front of the floating enemy at exact melee fist-contact range!
            var desired = VictimPos - LaunchDir * 52f;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(VictimPos, desired);
            return desired;
        }

        internal void Abort(Simulation sim, Unit caster, bool settleVictim)
        {
            if (VictimId >= 0)
            {
                var victim = sim.GetUnit(VictimId);
                if (victim != null)
                {
                    RemoveHoldModifier(victim, caster);
                    if (settleVictim && sim.IsAuthority && victim.IsAlive)
                    {
                        var settled = sim.Nav != null && sim.Nav.IsLoaded
                            ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                            : sim.FindClearSpace(victim, victim.Position);
                        victim.Position = settled;
                    }
                }
            }
            if (caster != null && caster.IsAlive && sim.IsAuthority && sim.Nav != null && sim.Nav.IsLoaded)
                caster.Position = sim.FindClearSpace(caster, sim.SettleOnNav(caster.Position));

            if (sim != null && caster != null)
            {
                var standCtrl = BrunoStandController.Of(caster);
                if (standCtrl != null)
                {
                    var stand = standCtrl.GetActiveStand(sim);
                    var core = BrunoStandCore.Of(stand);
                    bool wasArrStandAction = core != null
                        && (core.Action == BrunoStandAction.ArrivederciBarrage
                            || core.Action == BrunoStandAction.ArrivederciFinish);
                    if (wasArrStandAction)
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                    if (Phase != BrunoArrivederciPhase.None || wasArrStandAction)
                        standCtrl.AnchorOverrideRemaining = 0f;
                }
            }

            Finish(sim, caster, applyPostCooldown: true);
        }

        void SyncActiveShields(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            int shieldLvl = EffectiveShieldLevel(caster);
            sim.SyncAbilityDefense(caster, this, shieldLvl, 360f);
            var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
            if (stand != null && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                sim.SyncAbilityDefense(stand, standCore, shieldLvl, 360f);
        }

        void ClearShields(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            sim.RemoveDefense(caster, this);
            if (!BrunoStandBarrier.IsHolding(caster))
            {
                var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
                if (stand != null && BrunoStandCore.Of(stand) is BrunoStandCore standCore)
                    sim.RemoveDefense(stand, standCore);
            }
        }

        void Finish(Simulation sim, Unit caster, bool applyPostCooldown)
        {
            ClearShields(sim, caster);
            if (applyPostCooldown && caster != null)
            {
                var src = Source ?? BrunoT.Of(caster);
                if (src != null)
                    src.CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            }
            Phase = BrunoArrivederciPhase.None;
            VictimId = -1;
            PendingTargetId = -1;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;
            StartHeight = 0f;
        }

        static void RemoveHoldModifier(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is BrunoArrivederciHoldModifier m && (caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos, int victimId) =>
            base.EmitCue(sim, caster, (cue << 12) | (Math.Max(0, victimId) & 0xFFF), position: pos);

        public static void UnpackCue(int secondaryId, out int cue, out int victimId)
        {
            cue = (secondaryId >> 12) & 0x1F;
            victimId = secondaryId & 0xFFF;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase != BrunoArrivederciPhase.None) Abort(sim, caster, settleVictim: true);
            else ClearShields(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (Phase == BrunoArrivederciPhase.None || source == this) return;
            if (displaced != null && displaced.Id == VictimId)
            {
                Abort(sim, owner, settleVictim: true);
                return;
            }
            var stand = Phase != BrunoArrivederciPhase.Dive ? BrunoStandController.Of(owner)?.GetActiveStand(sim) : null;
            bool displacedStand = stand != null && displaced == stand && source != BrunoStandCore.Of(stand);
            if ((displaced == owner || displacedStand)
                && (sim == null || sim.IsCurrentActionCombo || (source != null && source.IsCombo)))
                Abort(sim, owner, settleVictim: true);
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (Phase != BrunoArrivederciPhase.None) Abort(sim, caster, settleVictim: true);
            else ClearShields(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (Phase != BrunoArrivederciPhase.None) Abort(sim, caster, settleVictim: true);
            else ClearShields(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (Phase != BrunoArrivederciPhase.None) Abort(sim, caster, settleVictim: true);
            else ClearShields(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            if (Phase != BrunoArrivederciPhase.None)
                Abort(sim, caster, settleVictim: false);
            else
                ClearShields(sim, caster);
            CooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState =>
            Phase != BrunoArrivederciPhase.None || VictimId >= 0 || PendingTargetId >= 0;

        internal override void ResetSnapshotState()
        {
            Phase = BrunoArrivederciPhase.None;
            VictimId = -1;
            PendingTargetId = -1;
            PhaseElapsed = 0f;
            BarrageHitsDone = 0;
            StartHeight = 0f;
            DiveOrigin = VictimPos = EmergePos = default;
            LaunchDir = Vector2.UnitX;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(VictimId);
            w.Write(PendingTargetId);
            if (Phase != BrunoArrivederciPhase.None)
            {
                w.Write(PhaseElapsed);
                w.Write((byte)BarrageHitsDone);
                w.Write(StartHeight);
                w.Write(DiveOrigin.X); w.Write(DiveOrigin.Y);
                w.Write(VictimPos.X); w.Write(VictimPos.Y);
                w.Write(EmergePos.X); w.Write(EmergePos.Y);
                w.Write(LaunchDir.X); w.Write(LaunchDir.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            int vid = r.ReadInt32();
            int pid = r.ReadInt32();
            if (phase > (byte)BrunoArrivederciPhase.FinisherWindup
                || vid < -1 || vid >= sim.Units.Count
                || pid < -1 || pid >= sim.Units.Count)
                throw new InvalidDataException("Bad BrunoTArrivederci state.");

            float elapsed = 0f, startH = 0f;
            int hits = 0;
            Vector2 dive = default, vpos = default, emerge = default, dir = Vector2.UnitX;
            if (phase != (byte)BrunoArrivederciPhase.None)
            {
                elapsed = r.ReadSingle();
                hits = r.ReadByte();
                startH = r.ReadSingle();
                dive = new Vector2(r.ReadSingle(), r.ReadSingle());
                vpos = new Vector2(r.ReadSingle(), r.ReadSingle());
                emerge = new Vector2(r.ReadSingle(), r.ReadSingle());
                dir = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!(elapsed >= 0f && elapsed <= 15f)
                    || hits > 64
                    || !(startH >= 0f && startH <= 1500f)
                    || !Simulation.IsFinite(dive)
                    || !Simulation.IsFinite(vpos)
                    || !Simulation.IsFinite(emerge)
                    || !Simulation.IsFinite(dir))
                    throw new InvalidDataException("Bad BrunoTArrivederci active state.");
                dir = Simulation.SafeForwardOr(dir, Vector2.UnitX);
            }

            Phase = (BrunoArrivederciPhase)phase;
            VictimId = vid;
            PendingTargetId = pid;
            PhaseElapsed = elapsed;
            BarrageHitsDone = hits;
            StartHeight = startH;
            DiveOrigin = dive;
            VictimPos = vpos;
            EmergePos = emerge;
            LaunchDir = phase != (byte)BrunoArrivederciPhase.None ? dir : Vector2.UnitX;
        }
    }
}
