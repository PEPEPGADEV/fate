using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Kishibe Rohan W («За шкирку», rohan_w): unit-targeted vector throw (LVL 1, Magical).
    /// Heaven's Door darts to Rohan, an allied hero, or an enemy, grabs them by the scruff, and hurls them
    /// in the chosen vector direction up to 500 u. All enemies at the landing zone take magical damage
    /// and a 50% movement speed slow for 1.5 s.
    /// </summary>
    public sealed class RohanW : Ability, IUnitVectorTargetAbility
    {
        public const string Name = "rohan_w";
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;

        public const int CueGrab = 0;
        public const int CueLaunch = 1;
        public const int CueImpact = 2;
        public const int CueAbort = 3;

        const float GrabLiftHeight = 46f;
        const float MinFlightDuration = 0.24f;
        const float MaxFlightDuration = 0.42f;
        const float MinArcPeakHeight = 96f;
        const float MaxArcPeakHeight = 158f;

        public static int EncodeCue(int targetUnitId, int cueKind) => (targetUnitId << 4) | (cueKind & 0xF);

        public static void DecodeCue(int secondaryId, out int targetUnitId, out int cueKind)
        {
            targetUnitId = secondaryId >> 4;
            cueKind = secondaryId & 0xF;
        }

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; private set; } = 450f;
        public float LeashRange { get; private set; } = 600f;
        public float MinThrowDistance { get; private set; } = 80f;
        public float MaxThrowDistance { get; private set; } = 500f;
        public float GrabHoldDuration { get; private set; } = 0.16f;
        public float ImpactRadius { get; private set; } = 260f;
        public float DamageMultiplier { get; private set; } = 1.65f;
        public float SlowPercent { get; private set; } = 50f;
        public float SlowDuration { get; private set; } = 1.5f;

        Vector2 lockedThrowDir = Vector2.UnitX;
        float lockedThrowDist;

        public static RohanW Of(Unit u) => u?.FindAbility<RohanW>();

        public static RohanW FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new RohanW
            {
                CombatLevel = Math.Max(0, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.16f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 11.0f),
                CastRange = Kv1.Float(values, "cast_range", 450f),
                LeashRange = Kv1.Float(values, "leash_range", 600f),
                MinThrowDistance = Kv1.Float(values, "min_throw_distance", 80f),
                MaxThrowDistance = Kv1.Float(values, "max_throw_distance", 500f),
                GrabHoldDuration = Kv1.Float(values, "grab_hold_duration", 0.16f),
                ImpactRadius = Kv1.Float(values, "impact_radius", 260f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.65f),
                SlowPercent = Kv1.Float(values, "slow_percent", 50f),
                SlowDuration = Kv1.Float(values, "slow_duration", 1.5f),
            };
        }

        public float EffectiveCastRange(Unit caster) => CastRange + RohanTalents.RangeBonusRW(caster);
        public float EffectiveLeashRange(Unit caster) => LeashRange + RohanTalents.RangeBonusRW(caster);

        public override bool RequiresUnitTarget => true;
        public override bool AllowsSelfTarget(Unit caster) => true;
        public override float UnitCastRange => CastRange;
        public override float UnitCastRangeFor(Unit caster) => EffectiveCastRange(caster);
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool AimOnHudClick => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override DamageKind DamageKindFor(Unit caster) => RohanCombo.RohanDamageKindFor(caster);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);

        public bool CanUnitVectorCast(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && IsReady && CanCast(sim, caster);

        public bool ComputeUnitVectorRoute(Simulation sim, Unit caster, Unit anchorUnit, Vector2 aimPoint, bool hasDrag,
            out Vector2 startPoint, out Vector2 endPoint, out float impactRadius)
        {
            startPoint = default;
            endPoint = default;
            impactRadius = ImpactRadius;
            if (sim == null || caster == null || anchorUnit == null || !IsValidGrabUnit(sim, caster, anchorUnit))
                return false;

            startPoint = sim.AreAllies(caster, anchorUnit) ? anchorUnit.Position : sim.SeenPosition(caster, anchorUnit);
            Vector2 dir;
            float dist;
            if (hasDrag && Simulation.TryDirection(startPoint, aimPoint, out var dragDir, out double dragDist))
            {
                dir = dragDir;
                dist = Math.Clamp((float)dragDist, MinThrowDistance, MaxThrowDistance);
            }
            else
            {
                dir = DefaultThrowDirection(caster, anchorUnit, startPoint);
                dist = MaxThrowDistance;
            }

            endPoint = sim.ClampBlink(startPoint, startPoint + dir * dist);
            return Vector2.DistanceSquared(startPoint, endPoint) >= 1f;
        }

        public bool ComputeLockedUnitVectorRoute(Simulation sim, Unit caster, CastTarget target,
            out Vector2 startPoint, out Vector2 endPoint, out float impactRadius)
        {
            startPoint = default;
            endPoint = default;
            impactRadius = ImpactRadius;
            if (sim == null || caster == null || target.Unit == null || !target.Unit.IsAlive)
                return false;

            startPoint = sim.AreAllies(caster, target.Unit) ? target.Unit.Position : sim.SeenPosition(caster, target.Unit);
            var dir = lockedThrowDist > 0f
                ? Simulation.SafeForwardOr(lockedThrowDir, caster.Facing)
                : ResolveThrowDirection(caster, target.Unit, startPoint, target);
            float dist = lockedThrowDist > 0f
                ? lockedThrowDist
                : ResolveThrowDistance(startPoint, target, dir);
            endPoint = sim.ClampBlink(startPoint, startPoint + dir * dist);
            return Vector2.DistanceSquared(startPoint, endPoint) >= 1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            RohanStandController.Of(caster)?.IsStandStunned(sim) != true;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            RohanStandController.Of(caster)?.IsStandStunned(sim) != true
            && !(target.Unit == caster && caster.IsRooted)
            && IsValidGrabUnit(sim, caster, target.Unit);

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (RohanStandController.Of(caster)?.IsStandStunned(sim) == true) return false;
            var u = target.Unit;
            if (u == caster && caster.IsRooted) return false;
            if (!IsValidGrabUnit(sim, caster, u)) return false;
            var seen = sim.AreAllies(caster, u) ? u.Position : sim.SeenPosition(caster, u);
            float leash = EffectiveLeashRange(caster);
            return Vector2.DistanceSquared(caster.Position, seen) <= leash * leash;
        }

        bool IsValidGrabUnit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null || !target.IsAlive || target.IsHiddenFromMap)
                return false;
            if (target == caster)
                return true;
            if (sim.AreAllies(caster, target))
                return target.Kind == UnitKind.Hero;
            return target.Kind != UnitKind.Ward
                && sim.CanHitEnemy(caster, target, isDirect: true)
                && sim.IsVisibleTo(target, caster)
                && !sim.IsCamouflagedFrom(target, caster);
        }

        static Vector2 DefaultThrowDirection(Unit caster, Unit target, Vector2 targetPos)
        {
            if (target == caster)
                return Simulation.SafeForward(caster);
            return Simulation.SafeDirection(caster.Position, targetPos, Simulation.SafeForward(caster), out _);
        }

        Vector2 ResolveThrowDirection(Unit caster, Unit target, Vector2 targetPos, CastTarget castTarget)
        {
            if (castTarget.IsVector && float.IsFinite(castTarget.Angle))
                return Simulation.SafeForwardOr(new Vector2(MathF.Cos(castTarget.Angle), MathF.Sin(castTarget.Angle)), DefaultThrowDirection(caster, target, targetPos));
            return DefaultThrowDirection(caster, target, targetPos);
        }

        float ResolveThrowDistance(Vector2 targetPos, CastTarget castTarget, Vector2 throwDir)
        {
            if (!castTarget.IsVector || !Simulation.IsFinite(castTarget.Point))
                return MaxThrowDistance;
            var delta = castTarget.Point - targetPos;
            if (delta.LengthSquared() < 1f)
                return MaxThrowDistance;
            float along = Vector2.Dot(delta, throwDir);
            if (!(along > 0f))
                return MinThrowDistance;
            return Math.Clamp(along, MinThrowDistance, MaxThrowDistance);
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            var u = target.Unit;
            if (u == null)
            {
                lockedThrowDir = Simulation.SafeForward(caster);
                lockedThrowDist = MaxThrowDistance;
                return;
            }
            var seen = sim.AreAllies(caster, u) ? u.Position : sim.SeenPosition(caster, u);
            lockedThrowDir = ResolveThrowDirection(caster, u, seen, target);
            lockedThrowDist = ResolveThrowDistance(seen, target, lockedThrowDir);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget.Unit;
            if (target == null) return;
            var seen = sim.AreAllies(caster, target) ? target.Position : sim.SeenPosition(caster, target);
            var faceDir = target == caster
                ? lockedThrowDir
                : Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            Simulation.Face(caster, faceDir, instant: true);

            // Heaven's Door darts directly to the target's collar during the windup!
            var standCtrl = RohanStandController.Of(caster);
            if (standCtrl != null && !standCtrl.IsStandStunned(sim))
            {
                var approachPos = seen - lockedThrowDir * 36f;
                standCtrl.SummonOrCommandStand(
                    sim, caster, approachPos, lockedThrowDir,
                    RohanStandAction.RushToTarget,
                    actionDuration: CastTime + 0.06f, holdDuration: CastTime + 0.12f,
                    respectLeash: true, spawnAtOwner: true);
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            lockedThrowDist = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var grabbed = target.Unit;
            Vector2 throwDir = lockedThrowDist > 0f
                ? Simulation.SafeForwardOr(lockedThrowDir, caster.Facing)
                : (grabbed != null ? ResolveThrowDirection(caster, grabbed, grabbed.Position, target) : Simulation.SafeForward(caster));
            float throwDist = lockedThrowDist > 0f
                ? lockedThrowDist
                : (grabbed != null ? ResolveThrowDistance(grabbed.Position, target, throwDir) : MaxThrowDistance);
            lockedThrowDist = 0f;

            if (!IsValidGrabUnit(sim, caster, grabbed)) return;
            var standCtrl = RohanStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return;

            var seen = sim.AreAllies(caster, grabbed) ? grabbed.Position : sim.SeenPosition(caster, grabbed);
            float leash = EffectiveLeashRange(caster);
            if (Vector2.DistanceSquared(caster.Position, seen) > leash * leash) return;

            bool isEnemy = sim.AreHostile(caster, grabbed);
            int effLevel = EffectiveCombatLevel(caster);

            if (isEnemy)
            {
                if (!Simulation.CanGrabEnemy(sim, caster, grabbed, effLevel))
                    return;

                float estDmg = sim.EstimateHitDamage(caster, grabbed, caster.Intelligence * DamageMultiplier, magical: !RohanCombo.IsAwakened(caster));
                var grabDir = Simulation.SafeDirection(caster.Position, seen, throwDir, out _);
                var standPos = standCtrl?.GetActiveStand(sim)?.Position ?? caster.Position;
                var defense = sim.ResolveDefense(
                    grabbed, effLevel, grabDir, standPos,
                    canParry: false, out _, seen, blockedDamage: estDmg,
                    attackerAbility: this, attacker: caster, isUnitTargeted: true);
                if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried)
                {
                    standCtrl?.SummonOrCommandStand(
                        sim, caster, seen - grabDir * 60f, grabDir,
                        RohanStandAction.ThrowRelease, actionDuration: 0.20f, holdDuration: 0.20f, respectLeash: true);
                    return;
                }
            }
            else
            {
                if (!CanGrabFriendly(sim, caster, grabbed))
                    return;

                if (grabbed != caster && RohanTalents.HasBeneficialArt(caster))
                {
                    if (!sim.Wtf && CooldownRemaining > 0f)
                        CooldownRemaining = Math.Max(0f, CooldownRemaining - RohanTalents.BeneficialArtWAllyCooldownRefund);
                    if (sim.IsAuthority)
                    {
                        float barrier = caster.Intelligence * RohanTalents.BeneficialArtWAllyBarrierIntMult;
                        var shield = sim.ApplyModifier<RohanWAllyBarrierModifier>(
                            grabbed, caster, RohanTalents.BeneficialArtWAllyBarrierDuration,
                            isDirect: true, bypassInvulnerability: true);
                        if (shield != null)
                        {
                            shield.Barrier = barrier;
                            shield.MaxBarrier = barrier;
                            shield.TotalDuration = RohanTalents.BeneficialArtWAllyBarrierDuration;
                        }
                    }
                }
            }

            // The carry owns the enemy stun. An aborted throw must not leave a separate
            // stun behind or shorten another stun already applied by the same Rohan.
            RohanThrowCarryModifier carry = null;
            if (sim.IsAuthority)
            {
                carry = sim.ApplyModifier<RohanThrowCarryModifier>(
                    grabbed, caster, GrabHoldDuration + MaxFlightDuration,
                    isDirect: true, bypassInvulnerability: !isEnemy);
                if (carry == null || !grabbed.modifiers.Contains(carry)) return;
                sim.DisplaceUnit(grabbed, this);
                if (!grabbed.IsAlive || !grabbed.modifiers.Contains(carry)) return;
                grabbed.Knockback = null;
                grabbed.MoveTarget = null;
                grabbed.AttackWardId = -1;
                grabbed.ClearPendingCast();
                grabbed.ClearPendingItem();
                Simulation.Face(grabbed, throwDir, instant: true);
            }

            Vector2 startPos = grabbed.Position;
            Vector2 endPos = sim.ClampBlink(startPos, startPos + throwDir * throwDist);
            float actualDist = Vector2.Distance(startPos, endPos);
            float distRatio = MaxThrowDistance > 1e-3f ? Math.Clamp(actualDist / MaxThrowDistance, 0f, 1f) : 0f;
            float flightDuration = MinFlightDuration + (MaxFlightDuration - MinFlightDuration) * distRatio;
            float arcPeak = MinArcPeakHeight + (MaxArcPeakHeight - MinArcPeakHeight) * distRatio;
            float totalDuration = GrabHoldDuration + flightDuration;

            if (standCtrl != null)
            {
                var collarPos = startPos - throwDir * 34f;
                standCtrl.SummonOrCommandStand(
                    sim, caster, collarPos, throwDir,
                    RohanStandAction.GrabScruff,
                    actionDuration: GrabHoldDuration + 0.04f,
                    holdDuration: GrabHoldDuration + 0.08f,
                    respectLeash: true);
            }

            int abIdx = caster.abilities.IndexOf(this);
            if (carry != null)
            {
                carry.Remaining = totalDuration;
                carry.Phase = RohanThrowCarryModifier.ThrowPhase.GrabHold;
                carry.IsEnemyGrab = isEnemy;
                carry.SourceAbilityIndex = abIdx;
                carry.StartPos = startPos;
                carry.EndPos = endPos;
                carry.ThrowDir = throwDir;
                carry.PhaseElapsed = 0f;
                carry.GrabDuration = GrabHoldDuration;
                carry.FlightDuration = flightDuration;
                carry.GrabLiftHeight = GrabLiftHeight;
                carry.ArcPeakHeight = arcPeak;
                carry.StartTeleportTick = grabbed.LastTeleportTick;
                carry.StartBlinkTick = grabbed.LastBlinkTick;
            }

            EmitCue(sim, caster, abIdx, grabbed.Id, startPos, CueGrab);
        }

        static bool CanGrabFriendly(Simulation sim, Unit caster, Unit target)
        {
            if (target == null || !target.IsAlive || target.IsHiddenFromMap) return false;
            if (target == caster && caster.IsRooted) return false;
            if (target.IsAnchored || target.IsComboAnchored || target.IsComboProtected)
                return false;
            if (target.Casting != null && (target != caster || target.Casting.IsCombo))
                return false;
            if (target != caster && (target.Dash != null || Simulation.IgnoresActiveStun(target)))
                return false;
            if (sim.IsKnockbackBlocked(target, caster))
                return false;
            return true;
        }

        internal static void ResolveLandingImpact(Simulation sim, Unit caster, int abilityIndex, Unit thrownUnit, Vector2 impactPos, Vector2 throwDir)
        {
            if (sim == null || caster == null) return;
            var ability = abilityIndex >= 0 && abilityIndex < caster.abilities.Count
                ? caster.abilities[abilityIndex] as RohanW
                : Of(caster);
            if (ability == null) return;

            int resolvedIdx = abilityIndex >= 0 && abilityIndex < caster.abilities.Count
                ? abilityIndex
                : caster.abilities.IndexOf(ability);

            if (sim.IsAuthority)
            {
                float radiusSq = ability.ImpactRadius * ability.ImpactRadius;
                float rawDmg = caster.Intelligence * ability.DamageMultiplier;
                int effLevel = ability.EffectiveCombatLevel(caster);

                using (sim.BeginAbilityDamageScope(caster, resolvedIdx))
                {
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var u = sim.Units[i];
                        if (u == null || !u.IsAlive || u.Kind == UnitKind.Ward) continue;
                        if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                        if (Vector2.DistanceSquared(impactPos, u.Position) > radiusSq) continue;

                        var hitDir = Simulation.SafeDirection(impactPos, u.Position, throwDir, out _);
                        float estDmg = sim.EstimateHitDamage(caster, u, rawDmg, magical: !RohanCombo.IsAwakened(caster));
                        // The grab targets a unit but its landing is an area hit: leave attackerAbility null so
                        // ResolveDefense keeps isUnitTargeted = false (area-only shields still apply) while the
                        // enclosing BeginAbilityDamageScope(caster, resolvedIdx) still attributes block/clash cues to W.
                        var defense = sim.ResolveDefense(
                            u, effLevel, hitDir, impactPos,
                            canParry: false, out _, u.Position, isProjectile: false,
                            blockedDamage: estDmg, attackerAbility: null, attacker: caster,
                            zeroLevelBlocked: effLevel == 0 && ability.HasCombatLevel,
                            isUnitTargeted: false);
                        if (defense == DefenseResult.Blocked || defense == DefenseResult.Parried)
                            continue;

                        float dealt = rawDmg > 0f ? RohanCombo.ApplyRohanDamage(sim, caster, u, rawDmg, isDirect: false) : 0f;
                        if (u.IsAlive && !sim.WasHitCountered(caster, u, dealt) && ability.SlowDuration > 0f && ability.SlowPercent > 0f)
                        {
                            var slow = sim.ApplyModifier<RohanThrowSlowModifier>(u, caster, ability.SlowDuration, isDirect: false);
                            if (slow != null)
                            {
                                slow.SlowPercent = ability.SlowPercent;
                                slow.TotalDuration = ability.SlowDuration;
                            }
                        }
                    }
                }
            }

            EmitCue(sim, caster, resolvedIdx, thrownUnit?.Id ?? -1, impactPos, CueImpact);
        }

        internal static void EmitCueFromModifier(Simulation sim, Unit caster, int abilityIndex, int targetUnitId, Vector2 pos, int cueKind)
        {
            if (sim == null || caster == null) return;
            int idx = abilityIndex >= 0 && abilityIndex < caster.abilities.Count
                ? abilityIndex
                : (Of(caster) is RohanW w ? caster.abilities.IndexOf(w) : -1);
            if (idx < 0) return;
            EmitCue(sim, caster, idx, targetUnitId, pos, cueKind);
        }

        static void EmitCue(Simulation sim, Unit caster, int abilityIndex, int targetUnitId, Vector2 pos, int cueKind)
        {
            if (sim == null || caster == null || abilityIndex < 0) return;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex, position: pos,
                secondaryId: EncodeCue(targetUnitId, cueKind));
        }

        internal override bool HasSnapshotState => lockedThrowDist > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(lockedThrowDir.X);
            w.Write(lockedThrowDir.Y);
            w.Write(lockedThrowDist);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float dx = r.ReadSingle();
            float dy = r.ReadSingle();
            float dist = r.ReadSingle();
            if (!float.IsFinite(dx) || !float.IsFinite(dy) || !(dist >= 0f && dist <= 2000f))
                throw new InvalidDataException("Bad RohanW state.");
            lockedThrowDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
            lockedThrowDist = dist;
        }

        internal override void ResetSnapshotState()
        {
            lockedThrowDir = Vector2.UnitX;
            lockedThrowDist = 0f;
        }
    }
}
